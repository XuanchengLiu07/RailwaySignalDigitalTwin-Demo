using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace RailTwin.EditorTools
{
    /// <summary>
    /// 驾驶室控制 + 道岔防护 自动验证（GUI模式，勿加 -batchmode）：
    /// 进Play → 切驾驶室视角验证仪表台出现 → 点击仪表台「1G侧线」验证岔路选择+道岔反位
    /// → 点击仪表台「X变灯」验证信号人工控制 → 点回「I道直股」验证道岔回定位
    /// → 强制T1反位（与直股进路不符）推手柄：验证列车在T1前自动停车、绝不冲过（ATP开/关各一次）
    /// → 切回联锁自动收尾。全程每0.5s输出 [Verify] 证据链日志 + 关键节点截图。
    /// 批处理：-executeMethod RailTwin.EditorTools.CabControlPlayVerifier.RunBatch
    /// </summary>
    public static class CabControlPlayVerifier
    {
        const string ScenePath = "Assets/Scenes/Demo.unity";

        const string ActiveKey  = "RailTwin.CabVerify.Active";
        const string BatchKey   = "RailTwin.CabVerify.Batch";
        const string PhaseKey   = "RailTwin.CabVerify.Phase";
        const string T0Key      = "RailTwin.CabVerify.T0";
        const string PhaseTKey  = "RailTwin.CabVerify.PhaseT";
        const string LastLogKey = "RailTwin.CabVerify.LastLog";
        const float Timeout = 120f;

        const float T1X = -30f;            // 1#道岔里程
        const float CrossLimitX = -31f;    // 冲过道岔判据（越过即FAIL）

        [MenuItem("Tools/轨道交通数字孪生/自动验证驾驶室控制与道岔防护")]
        public static void RunMenu() => Start(false);

        /// <summary>命令行入口：需以GUI模式启动编辑器（不能加 -batchmode）</summary>
        public static void RunBatch() => Start(true);

        static void Start(bool batch)
        {
            if (!File.Exists(ScenePath))
            {
                Debug.LogError("[Verify] 未找到 " + ScenePath + "，请先执行「一键搭建场景」");
                if (batch) EditorApplication.Exit(1);
                return;
            }
            if (!Directory.Exists("Screenshots")) Directory.CreateDirectory("Screenshots");
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(BatchKey, batch);
            SessionState.SetInt(PhaseKey, 0);
            SessionState.SetFloat(T0Key, 0f);
            SessionState.SetFloat(PhaseTKey, 0f);
            SessionState.SetFloat(LastLogKey, -1f);
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Resume()
        {
            if (SessionState.GetBool(ActiveKey, false))
                EditorApplication.update += Tick;
        }

        static void Tick()
        {
            if (!SessionState.GetBool(ActiveKey, false))
            {
                EditorApplication.update -= Tick;
                return;
            }

            int phase = SessionState.GetInt(PhaseKey, 0);

            if (phase == 99)
            {
                if (!EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    SessionState.SetBool(ActiveKey, false);
                    EditorApplication.update -= Tick;
                    Debug.Log("[Verify] ===== VERIFY PASS：驾驶室控制与道岔防护验证通过 =====");
                    QuitEditor(0);
                }
                return;
            }

            if (!EditorApplication.isPlaying) return;

            float t0 = SessionState.GetFloat(T0Key, 0f);
            if (t0 <= 0f)
            {
                SessionState.SetFloat(T0Key, (float)EditorApplication.timeSinceStartup);
                return;
            }
            float t = (float)EditorApplication.timeSinceStartup - t0;
            if (t > Timeout) { Fail("超时（120s未完成闭环）"); return; }

            var mgr    = DriveModeManager.Instance;
            var driver = Object.FindFirstObjectByType<TrainDriver>(FindObjectsInactive.Include);
            var tcam   = Object.FindFirstObjectByType<TrainCamera>();
            var dash   = Object.FindFirstObjectByType<CabDashboard>(FindObjectsInactive.Include);
            if (mgr == null || driver == null || tcam == null || dash == null)
            {
                if (t > 8f) Fail("场景中缺少组件（DriveModeManager/TrainDriver/TrainCamera/CabDashboard）");
                return;
            }

            // 道岔防护全程监控：任何时刻越过T1即判失败（阶段5/6生效，此前列车未动车）
            if (phase >= 10 && phase <= 19 && driver.transform.position.x > CrossLimitX)
            {
                Fail($"列车冲过未开通道岔T1！x={driver.transform.position.x:F1}");
                return;
            }

            // 证据链：每0.5s打印一次状态
            float lastLog = SessionState.GetFloat(LastLogKey, -1f);
            if (t - lastLog >= 0.5f)
            {
                SessionState.SetFloat(LastLogKey, t);
                string blk = driver.BlockedTurnout != null
                    ? $"  防护={driver.BlockedTurnout.deviceId}@{driver.BlockedTurnoutDistance:F0}m" : "";
                Debug.Log($"[Verify] t={t,4:F1}s  x={driver.transform.position.x,7:F1}  v={driver.CurrentSpeed,5:F2}m/s  " +
                          $"模式={(mgr.IsManual ? "手动" : "联锁")}  进路={(mgr.SelectedRouteIndex == 0 ? "I道" : "1G")}  " +
                          $"状态={driver.BrakeStatus}  ATP={(driver.atpEnabled ? "开" : "关")}{blk}");
            }

            float phaseT = SessionState.GetFloat(PhaseTKey, 0f);

            switch (phase)
            {
                case 0: // 切手动 + 检查仪表台控件接线
                    if (t >= 2f)
                    {
                        if (dash.routeIBtn == null || dash.route1GBtn == null ||
                            dash.sigButtons == null || dash.sigButtons.Length < 3 || dash.sigButtons[0] == null)
                        { Fail("驾驶室仪表台控件未接线（岔路/信号按钮缺失），请重新「一键搭建场景」"); return; }
                        mgr.SetMode(ControlMode.Manual);
                        Debug.Log("[Verify] >>> 已切手动驾驶，仪表台控件接线确认");
                        SessionState.SetInt(PhaseKey, 1);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 1: // 切驾驶室视角，验证仪表台显示
                    if (t - phaseT >= 1.5f)
                    {
                        tcam.SetView(TrainCamera.ViewMode.Cab);
                        SessionState.SetInt(PhaseKey, 2);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 2: // 验证仪表台激活 + 截图
                    if (t - phaseT >= 1.2f)
                    {
                        if (dash.dashboardRoot == null || !dash.dashboardRoot.gameObject.activeSelf)
                        { Fail("驾驶室视角下仪表台未显示"); return; }
                        Shot("Cab_0_驾驶室仪表台");
                        Debug.Log("[Verify] >>> 驾驶室仪表台已显示");
                        SessionState.SetInt(PhaseKey, 3);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 3: // 点击仪表台「1G侧线」
                    dash.route1GBtn.onClick.Invoke();
                    Debug.Log("[Verify] >>> 驾驶室点击「1G侧线」");
                    SessionState.SetInt(PhaseKey, 4);
                    SessionState.SetFloat(PhaseTKey, t);
                    break;

                case 4: // 验证道岔转反位
                    if (t - phaseT >= 2f)
                    {
                        var t1 = DeviceManager.Instance.Get<Turnout>("T1");
                        var t2 = DeviceManager.Instance.Get<Turnout>("T2");
                        if (mgr.SelectedRouteIndex != 1) { Fail("驾驶室岔路选择未生效（SelectedRouteIndex≠1）"); return; }
                        if (t1 == null || t1.position != TurnoutPosition.Reverse ||
                            t2 == null || t2.position != TurnoutPosition.Reverse)
                        { Fail("驾驶室选1G侧线后道岔未转反位"); return; }
                        Debug.Log("[Verify] >>> 驾驶室岔路选择生效：1G侧线，T1/T2已反位");
                        SessionState.SetInt(PhaseKey, 5);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 5: // 点击仪表台「X变灯」验证信号人工控制
                    dash.sigButtons[0].onClick.Invoke();
                    {
                        var x = DeviceManager.Instance.Get<SignalLight>("X");
                        if (x == null || x.aspect != SignalAspect.Green)
                        { Fail("驾驶室X变灯未生效（应为绿灯）"); return; }
                        Debug.Log("[Verify] >>> 驾驶室信号变灯生效：X 红→绿");
                        Shot("Cab_1_驾驶室控制生效");
                        SessionState.SetInt(PhaseKey, 6);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 6: // 点回「I道直股」
                    dash.routeIBtn.onClick.Invoke();
                    Debug.Log("[Verify] >>> 驾驶室点击「I道直股」");
                    SessionState.SetInt(PhaseKey, 7);
                    SessionState.SetFloat(PhaseTKey, t);
                    break;

                case 7: // 验证道岔回定位
                    if (t - phaseT >= 2f)
                    {
                        var t1 = DeviceManager.Instance.Get<Turnout>("T1");
                        if (mgr.SelectedRouteIndex != 0 || t1 == null || t1.position != TurnoutPosition.Normal)
                        { Fail("驾驶室切回I道直股后道岔未回定位"); return; }
                        Debug.Log("[Verify] >>> 驾驶室切回I道直股，T1/T2已定位");
                        SessionState.SetInt(PhaseKey, 10);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                // ================= 道岔防护（ATP开启） =================
                case 10: // 强制T1反位（与直股进路不符），等待转换完成
                    {
                        var t1 = DeviceManager.Instance.Get<Turnout>("T1");
                        if (t1 == null) { Fail("找不到T1"); return; }
                        if (t1.position != TurnoutPosition.Reverse && !t1.IsSwitching)
                        {
                            t1.locked = false;
                            t1.SwitchTo(TurnoutPosition.Reverse);
                            Debug.Log("[Verify] >>> 强制T1转反位（与I道直股进路不符）");
                        }
                        if (t1.position == TurnoutPosition.Reverse)
                        {
                            driver.atpEnabled = true;
                            driver.SetThrottle(12f);
                            Debug.Log("[Verify] >>> T1已反位，ATP开启，手柄12m/s —— 列车应自动制动停在T1前");
                            SessionState.SetInt(PhaseKey, 11);
                            SessionState.SetFloat(PhaseTKey, 0f);   // 0=未巡航
                        }
                    }
                    break;

                case 11: // 等待停车，验证停在T1前
                    if (SessionState.GetFloat(PhaseTKey, 0f) <= 0f && driver.CurrentSpeed >= 3f)
                    {
                        SessionState.SetFloat(PhaseTKey, 1f);   // 1=已巡航
                        Debug.Log("[Verify] >>> 列车已巡航，道岔防护应介入");
                    }
                    if (SessionState.GetFloat(PhaseTKey, 0f) > 0f && driver.CurrentSpeed < 0.05f)
                    {
                        float x = driver.transform.position.x;
                        var t1 = DeviceManager.Instance.Get<Turnout>("T1");
                        if (t1.position != TurnoutPosition.Reverse) { Fail("验证期间T1被意外恢复"); return; }
                        if (x > CrossLimitX) { Fail($"列车冲过未开通道岔！x={x:F1}"); return; }
                        if (x < -48f) { Fail($"停车点异常偏远（x={x:F1}），防护制动曲线异常"); return; }
                        Debug.Log($"[Verify] >>> 道岔防护停车确认：x={x:F1}m（T1@-30，余量12m），列车未冲过道岔");
                        Shot("Cab_2_道岔防护停车_ATP开");
                        SessionState.SetInt(PhaseKey, 12);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                // ================= 道岔防护（ATP关闭，仍须防护） =================
                case 12: // 折返复位，关ATP再试
                    if (t - phaseT >= 1f)
                    {
                        driver.ResetToOrigin();
                        driver.atpEnabled = false;
                        driver.SetThrottle(12f);
                        Debug.Log("[Verify] >>> 已折返复位，ATP关闭，手柄12m/s —— 道岔防护应仍生效");
                        SessionState.SetInt(PhaseKey, 13);
                        SessionState.SetFloat(PhaseTKey, 0f);
                    }
                    break;

                case 13: // 等待停车，验证ATP关闭时仍不冲岔
                    if (driver.CurrentSpeed >= 3f && SessionState.GetFloat(PhaseTKey, 0f) <= 0f)
                        SessionState.SetFloat(PhaseTKey, 1f);
                    if (driver.CurrentSpeed < 0.05f && SessionState.GetFloat(PhaseTKey, 0f) > 0f)
                    {
                        float x = driver.transform.position.x;
                        if (x > CrossLimitX) { Fail($"ATP关闭时列车冲过未开通道岔！x={x:F1}"); return; }
                        if (x < -48f) { Fail($"ATP关闭时停车点异常偏远（x={x:F1}）"); return; }
                        Debug.Log($"[Verify] >>> ATP关闭下道岔防护仍停车：x={x:F1}m，冲出轨道不可能");
                        Shot("Cab_3_道岔防护停车_ATP关");
                        SessionState.SetInt(PhaseKey, 14);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 14: // 收尾：恢复ATP、切回联锁自动
                    if (t - phaseT >= 1f)
                    {
                        driver.atpEnabled = true;
                        mgr.SetMode(ControlMode.Interlocking);
                        Debug.Log("[Verify] >>> 切回联锁自动模式");
                        SessionState.SetInt(PhaseKey, 15);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 15: // 验证复位并结束
                    if (t - phaseT >= 1.5f)
                    {
                        if (driver.gameObject.activeSelf) { Fail("切回联锁自动后列车未隐藏"); return; }
                        var x = DeviceManager.Instance.Get<SignalLight>("X");
                        if (x == null || x.aspect != SignalAspect.Red || x.manualOverride)
                        { Fail("X信号机未复位"); return; }
                        Debug.Log("[Verify] >>> 联锁自动复位确认");
                        SessionState.SetInt(PhaseKey, 99);
                        EditorApplication.ExitPlaymode();
                    }
                    break;
            }
        }

        /// <summary>Game视图截屏（含UI仪表台）+ 主相机RT渲染（纯场景）各存一份</summary>
        static void Shot(string name)
        {
            // Game视图截屏：ScreenSpaceOverlay 的驾驶室仪表台UI只有这种方式能拍到
            ScreenCapture.CaptureScreenshot($"Screenshots/{name}_UI.png");

            var cam = Camera.main;
            if (cam == null) { Debug.LogWarning("[Verify] 找不到主相机，跳过截图"); return; }
            const int W = 1600, H = 900;
            var rt = new RenderTexture(W, H, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            cam.targetTexture = null;
            RenderTexture.active = null;
            rt.Release();

            const string dir = "Screenshots";
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string path = $"{dir}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Debug.Log("[Verify] 截图保存：" + path);
        }

        static void Fail(string msg)
        {
            Debug.LogError("[Verify] ===== VERIFY FAIL：" + msg + " =====");
            SessionState.SetBool(ActiveKey, false);
            EditorApplication.update -= Tick;
            if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
            QuitEditor(1);
        }

        /// <summary>
        /// 稳健退出编辑器：等 Play 模式完全退出 + 2s 宽限（ScreenCapture 异步写盘收尾），
        /// 再 Exit。避免在播放态/截图写入中直接 Exit 导致 Shutdown.CleanupEngine 卡死。
        /// </summary>
        static void QuitEditor(int code)
        {
            if (!SessionState.GetBool(BatchKey, false)) return;
            double start = EditorApplication.timeSinceStartup;
            EditorApplication.CallbackFunction wait = null;
            wait = () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
                if (EditorApplication.timeSinceStartup - start < 2.0) return;
                EditorApplication.update -= wait;
                Debug.Log("[Verify] 退出编辑器，code=" + code);
                // 用 delayCall 把 Exit 挪到 update 回调链之外，避免清理引擎时重入死锁
                EditorApplication.delayCall += () => EditorApplication.Exit(code);
            };
            EditorApplication.update += wait;
        }
    }
}
