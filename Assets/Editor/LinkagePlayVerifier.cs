using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace RailTwin.EditorTools
{
    /// <summary>
    /// 第5栏目「信号与列车联动」自动验证（GUI模式，勿加 -batchmode）：
    /// 进Play → 切手动驾驶 → 选1G侧线 → 人工开X绿灯 → 手柄12m/s巡航（验证道岔反位）
    /// → ATP在S2红灯前自动停车（驾驶室视角截图）→ 关ATP试验冒进（验证报警日志）
    /// → 切回联锁自动（验证列车隐藏、信号复位）。
    /// 全程每0.5s输出 [Verify] 位置/速度/前方信号日志，形成可复查证据链。
    /// 批处理：-executeMethod RailTwin.EditorTools.LinkagePlayVerifier.RunBatch
    /// </summary>
    public static class LinkagePlayVerifier
    {
        const string ScenePath = "Assets/Scenes/Demo.unity";

        const string ActiveKey  = "RailTwin.LinkVerify.Active";
        const string BatchKey   = "RailTwin.LinkVerify.Batch";
        const string PhaseKey   = "RailTwin.LinkVerify.Phase";
        const string T0Key      = "RailTwin.LinkVerify.T0";
        const string PhaseTKey  = "RailTwin.LinkVerify.PhaseT";
        const string LastLogKey = "RailTwin.LinkVerify.LastLog";
        const string AlarmKey   = "RailTwin.LinkVerify.Alarm";
        const float Timeout = 90f;

        [MenuItem("Tools/轨道交通数字孪生/自动验证信号与列车联动（站场）")]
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
            SessionState.SetBool(AlarmKey, false);
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        /// <summary>进Play触发域重载后，恢复挂接编辑器回调</summary>
        [InitializeOnLoadMethod]
        static void Resume()
        {
            if (SessionState.GetBool(ActiveKey, false))
                EditorApplication.update += Tick;
        }

        static void OnLogLine(string line)
        {
            if (line.Contains("冒进信号")) SessionState.SetBool(AlarmKey, true);
        }

        static void Tick()
        {
            if (!SessionState.GetBool(ActiveKey, false))
            {
                EditorApplication.update -= Tick;
                return;
            }

            int phase = SessionState.GetInt(PhaseKey, 0);

            // 收尾：等退出Play完成后清理并按需退出编辑器
            if (phase == 99)
            {
                if (!EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    SessionState.SetBool(ActiveKey, false);
                    EditorApplication.update -= Tick;
                    Debug.Log("[Verify] ===== VERIFY PASS：信号与列车联动验证通过 =====");
                    if (SessionState.GetBool(BatchKey, false)) EditorApplication.Exit(0);
                }
                return;
            }

            if (!EditorApplication.isPlaying) return;   // 仍在进Play

            float t0 = SessionState.GetFloat(T0Key, 0f);
            if (t0 <= 0f)
            {
                SessionState.SetFloat(T0Key, (float)EditorApplication.timeSinceStartup);
                LogManager.OnLog += OnLogLine;   // 订阅运行日志，捕获冒进报警
                return;
            }
            float t = (float)EditorApplication.timeSinceStartup - t0;
            if (t > Timeout) { Fail("超时（90s未完成闭环）"); return; }

            var mgr    = DriveModeManager.Instance;
            var driver = Object.FindFirstObjectByType<TrainDriver>(FindObjectsInactive.Include);
            var tcam   = Object.FindFirstObjectByType<TrainCamera>();
            var pm     = PanelManager.Instance;
            if (mgr == null || driver == null || tcam == null || pm == null)
            {
                if (t > 8f) Fail("场景中缺少联动组件（DriveModeManager/TrainDriver/TrainCamera/PanelManager）");
                return;
            }

            // 证据链：每0.5s打印一次状态
            float lastLog = SessionState.GetFloat(LastLogKey, -1f);
            if (t - lastLog >= 0.5f)
            {
                SessionState.SetFloat(LastLogKey, t);
                if (driver.Driving)
                {
                    string sig = driver.NextSignal != null
                        ? $"{driver.NextSignal.deviceId}({AspectName(driver.NextSignal.aspect)}){driver.NextSignalDistance:F0}m"
                        : "无";
                    Debug.Log($"[Verify] t={t,4:F1}s  x={driver.transform.position.x,7:F1}  v={driver.CurrentSpeed,5:F2}m/s  前方信号={sig}  ATP={(driver.atpEnabled ? "开" : "关")}");
                }
                else
                {
                    Debug.Log($"[Verify] t={t,4:F1}s  模式={(mgr.IsManual ? "手动驾驶" : "联锁自动")}  列车={(driver.gameObject.activeSelf ? "激活" : "隐藏")}");
                }
            }

            float phaseT = SessionState.GetFloat(PhaseTKey, 0f);

            switch (phase)
            {
                case 0: // 面板截图 + 切手动驾驶
                    if (t >= 2f)
                    {
                        pm.SwitchPanel(4);
                        ScreenCapture.CaptureScreenshot("Screenshots/Linkage_0_联动面板.png");
                        mgr.SetMode(ControlMode.Manual);
                        Debug.Log("[Verify] >>> 已切手动驾驶模式");
                        SessionState.SetInt(PhaseKey, 1);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 1: // 选1G侧线 + 人工开X绿灯 + 推手柄
                    if (t - phaseT >= 1.5f)
                    {
                        if (!driver.Driving || !driver.gameObject.activeSelf) { Fail("手动模式未激活列车"); return; }
                        mgr.SelectRoute(1);
                        var x = DeviceManager.Instance.Get<SignalLight>("X");
                        x.CycleAspect();   // 红→绿
                        if (x.aspect != SignalAspect.Green) { Fail("X信号机人工变灯失败"); return; }
                        driver.SetThrottle(12f);
                        Debug.Log("[Verify] >>> 已选1G侧线，人工开放X绿灯，手柄推至12m/s");
                        SessionState.SetInt(PhaseKey, 2);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 2: // 等巡航速度，验证道岔反位，切跟随视角
                    if (driver.CurrentSpeed >= 10f)
                    {
                        var t1 = DeviceManager.Instance.Get<Turnout>("T1");
                        var t2 = DeviceManager.Instance.Get<Turnout>("T2");
                        if (t1 == null || t1.position != TurnoutPosition.Reverse ||
                            t2 == null || t2.position != TurnoutPosition.Reverse)
                        { Fail("岔路选择后道岔未转换至反位"); return; }
                        Debug.Log("[Verify] >>> 道岔 T1/T2 已反位（1G侧线），列车巡航中");
                        tcam.SetView(TrainCamera.ViewMode.Chase);
                        SessionState.SetInt(PhaseKey, 3);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 3: // 跟随视角稳定后截图
                    if (t - phaseT >= 1.2f)
                    {
                        Shot("Linkage_1_手动驾驶巡航_跟随视角");
                        SessionState.SetInt(PhaseKey, 4);
                    }
                    break;

                case 4: // 等ATP在S2红灯前停车
                    if (driver.CurrentSpeed < 0.05f)
                    {
                        float x = driver.transform.position.x;
                        Debug.Log($"[Verify] >>> ATP制动停车 x={x:F1}m");
                        if (x > 44f) { Fail($"ATP未能在S2红灯前停车（x={x:F1}）"); return; }
                        if (x < 25f) { Fail($"停车点异常偏远（x={x:F1}）"); return; }
                        tcam.SetView(TrainCamera.ViewMode.Cab);
                        SessionState.SetInt(PhaseKey, 5);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 5: // 驾驶室视角截图，然后关ATP试验冒进
                    if (t - phaseT >= 1.2f)
                    {
                        Shot("Linkage_2_ATP红灯停车_驾驶室视角");
                        driver.atpEnabled = false;
                        driver.SetThrottle(12f);
                        Debug.Log("[Verify] >>> ATP已关闭，推手柄试验冒进S2红灯");
                        SessionState.SetInt(PhaseKey, 6);
                    }
                    break;

                case 6: // 等越过S2，验证冒进报警
                    if (driver.transform.position.x > 47f)
                    {
                        if (!SessionState.GetBool(AlarmKey, false)) { Fail("未捕获 [ATP] 冒进信号 报警日志"); return; }
                        Debug.Log("[Verify] >>> 列车冒进S2红灯，报警日志已捕获");
                        Shot("Linkage_3_冒进通过");
                        mgr.SetMode(ControlMode.Interlocking);
                        Debug.Log("[Verify] >>> 切回联锁自动模式");
                        SessionState.SetInt(PhaseKey, 7);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 7: // 验证联锁自动复位（列车隐藏、信号全红、人工标记清除）
                    if (t - phaseT >= 1.5f)
                    {
                        if (driver.gameObject.activeSelf) { Fail("切回联锁自动后列车未隐藏"); return; }
                        var x = DeviceManager.Instance.Get<SignalLight>("X");
                        var s2 = DeviceManager.Instance.Get<SignalLight>("S2");
                        if (x == null || x.aspect != SignalAspect.Red || x.manualOverride) { Fail("X信号机未复位"); return; }
                        if (s2 == null || s2.aspect != SignalAspect.Red || s2.manualOverride) { Fail("S2信号机未复位"); return; }
                        Debug.Log("[Verify] >>> 联锁自动复位确认：列车隐藏、信号全红、人工标记已清除");
                        Shot("Linkage_4_联锁自动复位");
                        SessionState.SetInt(PhaseKey, 99);
                        EditorApplication.ExitPlaymode();
                    }
                    break;
            }
        }

        static string AspectName(SignalAspect a) => a switch
        {
            SignalAspect.Green => "绿",
            SignalAspect.Yellow => "黄",
            _ => "红",
        };

        /// <summary>把主相机渲染到RenderTexture并保存PNG（无头可复查）</summary>
        static void Shot(string name)
        {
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
            if (SessionState.GetBool(BatchKey, false)) EditorApplication.Exit(1);
        }
    }
}
