using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RailTwin.EditorTools
{
    /// <summary>
    /// 自动验证「多车追踪与敌对进路防护」（站场）：
    /// 列车A沿I道运行期间办理1G进路→应被敌对防护拒绝；A到达后B经1G侧线运行；
    /// 最后由 AutoDispatcher 固定交路自动发车。全程截图与日志证据链。
    /// </summary>
    public static class MultiTrainPlayVerifier
    {
        const string ScenePath = "Assets/Scenes/Demo.unity";
        const string ActiveKey = "MultiTrainVerify.Active";
        const string BatchKey = "MultiTrainVerify.Batch";
        const string PhaseKey = "MultiTrainVerify.Phase";
        const string T0Key = "MultiTrainVerify.T0";
        const string PhaseTKey = "MultiTrainVerify.PhaseT";
        const string LastLogKey = "MultiTrainVerify.LastLog";
        const string ConflictKey = "MultiTrainVerify.Conflict";
        const float Timeout = 150f;

        [MenuItem("Tools/轨道交通数字孪生/自动验证多车追踪与敌对防护")]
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
            SessionState.SetBool(ConflictKey, false);
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Resume()
        {
            if (SessionState.GetBool(ActiveKey, false))
                EditorApplication.update += Tick;
        }

        static void OnLogLine(string line)
        {
            if (line.Contains("敌对进路防护")) SessionState.SetBool(ConflictKey, true);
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
                    Debug.Log("[Verify] ===== VERIFY PASS：多车追踪与敌对进路防护验证通过 =====");
                    if (SessionState.GetBool(BatchKey, false)) EditorApplication.Exit(0);
                }
                return;
            }

            if (!EditorApplication.isPlaying) return;

            float t0 = SessionState.GetFloat(T0Key, 0f);
            if (t0 <= 0f)
            {
                SessionState.SetFloat(T0Key, (float)EditorApplication.timeSinceStartup);
                LogManager.OnLog += OnLogLine;
                return;
            }
            float t = (float)EditorApplication.timeSinceStartup - t0;
            if (t > Timeout) { Fail("超时（150s未完成闭环）"); return; }

            var rm = RouteManager.Instance;
            if (rm == null)
            {
                if (t > 8f) Fail("场景中缺少 RouteManager");
                return;
            }

            // 证据链：每1s打印活动进路状态
            float lastLog = SessionState.GetFloat(LastLogKey, -1f);
            if (t - lastLog >= 1f)
            {
                SessionState.SetFloat(LastLogKey, t);
                string arDesc = rm.activeRoutes.Count == 0 ? "无" : "";
                foreach (var a in rm.activeRoutes)
                    arDesc += $"[{a.route.routeId} {(a.established ? "已建立" : "办理中")}{(a.running ? "/运行" : "")} 车={(a.train != null ? a.train.name : "-")} x={(a.running ? a.train.transform.position.x.ToString("F0") : "-")}] ";
                Debug.Log($"[Verify] t={t,5:F1}s  活动进路={rm.activeRoutes.Count}  {arDesc}");
            }

            float phaseT = SessionState.GetFloat(PhaseTKey, 0f);

            switch (phase)
            {
                case 0: // 检查列车池 + 办理R_I并发车（列车A）
                    if (t >= 2f)
                    {
                        if (rm.trains == null || rm.trains.Count < 2 || rm.trains[1] == null)
                        { Fail("列车池不足2列（需主车+备车 Train_2）"); return; }
                        rm.EstablishRoute(0);
                        var ar = rm.activeRoutes.Count > 0 ? rm.activeRoutes[0] : null;
                        if (ar == null || !ar.established) { Fail("R_I 进路未同步建立（道岔应已在定位）"); return; }
                        rm.DispatchTrain();
                        if (!ar.running || ar.train != rm.trains[0])
                        { Fail("列车A（主车）未沿 R_I 发车"); return; }
                        Debug.Log("[Verify] >>> 列车A已沿I道发车");
                        SessionState.SetInt(PhaseKey, 1);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 1: // A运行期间办理R_1G → 应被敌对防护拒绝
                    if (t - phaseT >= 2f)
                    {
                        rm.EstablishRoute(1);
                        if (!SessionState.GetBool(ConflictKey, false))
                        { Fail("未捕获「敌对进路防护」日志"); return; }
                        if (rm.activeRoutes.Count != 1)
                        { Fail($"敌对进路未被拦截（活动进路数={rm.activeRoutes.Count}）"); return; }
                        Debug.Log("[Verify] >>> 敌对防护正确：A运行期间R_1G被拒绝，活动进路仍=1");
                        Shot("MultiTrain_1_列车A运行_敌对防护");
                        SessionState.SetInt(PhaseKey, 2);
                    }
                    break;

                case 2: // 等A到达（活动进路清空），然后B经1G侧线发车
                    if (rm.activeRoutes.Count == 0)
                    {
                        Debug.Log("[Verify] >>> 列车A已到达，进路已释放；办理B车1G进路");
                        rm.EstablishRoute(1);
                        SessionState.SetInt(PhaseKey, 3);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 3: // 等B建立完成（道岔转反位）并发车
                    {
                        var ar = rm.activeRoutes.Count > 0 ? rm.activeRoutes[0] : null;
                        if (ar != null && ar.established && !ar.running)
                        {
                            var t1 = DeviceManager.Instance.Get<Turnout>("T1");
                            var t2 = DeviceManager.Instance.Get<Turnout>("T2");
                            if (t1 == null || t1.position != TurnoutPosition.Reverse ||
                                t2 == null || t2.position != TurnoutPosition.Reverse)
                            { Fail("R_1G 建立后道岔未转至反位"); return; }
                            rm.DispatchTrain(rm.trains[1]);   // 指定备车，验证 Train_2 可用性
                            if (!ar.running || ar.train != rm.trains[1])
                            { Fail("列车B（备车 Train_2）未沿 R_1G 发车"); return; }
                            Debug.Log("[Verify] >>> 列车B（Train_2）已沿1G侧线发车，道岔反位正确");
                            SessionState.SetInt(PhaseKey, 4);
                            SessionState.SetFloat(PhaseTKey, t);
                        }
                        else if (t - phaseT > 15f) { Fail("R_1G 进路建立超时"); return; }
                    }
                    break;

                case 4: // B行至侧线中段时截图
                    {
                        var ar = rm.activeRoutes.Count > 0 ? rm.activeRoutes[0] : null;
                        if (ar != null && ar.running && ar.train.transform.position.x > -12f)
                        {
                            Shot("MultiTrain_2_列车B_1G侧线运行");
                            SessionState.SetInt(PhaseKey, 5);
                        }
                        else if (ar == null) { Fail("列车B提前到达，错过侧线截图窗口"); return; }
                    }
                    break;

                case 5: // 等B到达，启动 AutoDispatcher 固定交路
                    if (rm.activeRoutes.Count == 0)
                    {
                        Debug.Log("[Verify] >>> 列车B已到达；启动固定交路自动发车（G测试1，1s后R_I）");
                        var disp = Object.FindFirstObjectByType<AutoDispatcher>();
                        if (disp == null) { Fail("场景缺少 AutoDispatcher 组件"); return; }
                        disp.schedule = new List<AutoDispatcher.ScheduleItem>
                        {
                            new AutoDispatcher.ScheduleItem { departTime = 1f, routeIndex = 0, label = "G测试1" },
                        };
                        disp.StartDispatch();
                        SessionState.SetInt(PhaseKey, 6);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 6: // 等自动发车生效（A车再次运行）
                    if (rm.TrainRunning)
                    {
                        Debug.Log("[Verify] >>> AutoDispatcher 自动办理+发车成功");
                        Shot("MultiTrain_3_自动调度发车");
                        SessionState.SetInt(PhaseKey, 7);
                    }
                    else if (t - phaseT > 20f) { Fail("自动调度发车超时"); return; }
                    break;

                case 7: // 等自动交路列车到达，收尾
                    if (!rm.TrainRunning && rm.activeRoutes.Count == 0)
                    {
                        Debug.Log("[Verify] >>> 自动交路列车到达，全部进路已释放");
                        SessionState.SetInt(PhaseKey, 99);
                        EditorApplication.ExitPlaymode();
                    }
                    break;
            }
        }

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
