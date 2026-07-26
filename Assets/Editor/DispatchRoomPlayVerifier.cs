using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace RailTwin.EditorTools
{
    /// <summary>
    /// 第六板块「高铁站控制室」自动验证（GUI模式，勿加 -batchmode）：
    /// 进Play → 开启控制室（本站示意图截图）→ 办理R_I进路（断言区段锁闭+白光带截图）
    /// → 发车（断言占用红光带+列车光点移动截图）→ 切全线运行图（断言仿真列车在途+截图）
    /// → 模拟点击列车热区下钻（断言切回第五板块+相机定位列车附近）→ 4张截图证据链。
    /// 批处理：-executeMethod RailTwin.EditorTools.DispatchRoomPlayVerifier.RunBatch
    /// </summary>
    public static class DispatchRoomPlayVerifier
    {
        const string ScenePath = "Assets/Scenes/Demo.unity";

        const string ActiveKey  = "RailTwin.DispatchVerify.Active";
        const string BatchKey   = "RailTwin.DispatchVerify.Batch";
        const string PhaseKey   = "RailTwin.DispatchVerify.Phase";
        const string T0Key      = "RailTwin.DispatchVerify.T0";
        const string PhaseTKey  = "RailTwin.DispatchVerify.PhaseT";
        const string LastLogKey = "RailTwin.DispatchVerify.LastLog";
        const string TrainXKey  = "RailTwin.DispatchVerify.TrainX";
        const float Timeout = 120f;

        [MenuItem("Tools/轨道交通数字孪生/自动验证高铁站控制室（第六板块）")]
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
            SessionState.SetFloat(TrainXKey, float.NaN);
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
                    Debug.Log("[Verify] ===== VERIFY PASS：第六板块「高铁站控制室」验证通过 =====");
                    if (SessionState.GetBool(BatchKey, false)) EditorApplication.Exit(0);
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

            var panel = DispatchRoomPanel.Instance;
            var rm = RouteManager.Instance;
            if (panel == null || rm == null)
            {
                if (t > 8f) Fail("场景中缺少 DispatchRoomPanel/RouteManager");
                return;
            }

            // 证据链：每0.5s打印一次状态
            float lastLog = SessionState.GetFloat(LastLogKey, -1f);
            if (t - lastLog >= 0.5f)
            {
                SessionState.SetFloat(LastLogKey, t);
                var train = ActiveTrain();
                string pos = train != null ? $"x={train.transform.position.x:F1}" : "无在场列车";
                Debug.Log($"[Verify] t={t,4:F1}s  控制室={(panel.IsOpen ? (panel.View == 0 ? "本站图" : "全线图") : "关闭")}  {pos}  活动进路={rm.activeRoutes.Count}");
            }

            float phaseT = SessionState.GetFloat(PhaseTKey, 0f);

            switch (phase)
            {
                case 0: // 开启控制室（本站示意图）
                    if (t >= 2f)
                    {
                        panel.Open();
                        if (!panel.IsOpen) { Fail("控制室开启失败"); return; }
                        Debug.Log("[Verify] >>> 第六板块已开启：本站示意图");
                        SessionState.SetInt(PhaseKey, 1);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 1: // 等热区建立后截图，办理 R_I 进路
                    if (t - phaseT >= 1.0f)
                    {
                        if (panel.Hotspots.Count < 5) { Fail("本站示意图热区未生成（区段/信号机缺失）"); return; }
                        ScreenCapture.CaptureScreenshot("Screenshots/Dispatch_0_本站示意图.png");
                        if (!rm.TryEstablish(rm.routes[0])) { Fail("R_I 进路办理被拒绝"); return; }
                        Debug.Log("[Verify] >>> 已办理 R_I 进路，等待锁闭");
                        SessionState.SetInt(PhaseKey, 2);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 2: // 等进路锁闭，断言白光带状态
                    {
                        var iig = DeviceManager.Instance.Get<TrackSection>("IIG");
                        if (iig != null && iig.state == SectionState.Locked)
                        {
                            Debug.Log("[Verify] >>> 区段 IIG 已锁闭（2D图应显示白光带）");
                            ScreenCapture.CaptureScreenshot("Screenshots/Dispatch_1_进路锁闭白光带.png");
                            rm.DispatchTrain();
                            Debug.Log("[Verify] >>> 已发车，等待占用红光带");
                            SessionState.SetInt(PhaseKey, 3);
                            SessionState.SetFloat(PhaseTKey, t);
                        }
                        else if (t - phaseT > 8f) { Fail("进路 8s 内未锁闭"); return; }
                    }
                    break;

                case 3: // 等占用红光带 + 列车光点移动
                    {
                        var iig = DeviceManager.Instance.Get<TrackSection>("IIG");
                        var train = ActiveTrain();
                        float prevX = SessionState.GetFloat(TrainXKey, float.NaN);
                        if (train != null && iig != null && iig.state == SectionState.Occupied)
                        {
                            if (float.IsNaN(prevX))
                            {
                                SessionState.SetFloat(TrainXKey, train.transform.position.x);
                                SessionState.SetFloat(PhaseTKey, t);   // 记录采样时刻
                                return;
                            }
                            if (t - phaseT < 0.4f) return;   // 编辑器 update 频率远高于游戏帧，按时间间隔二次采样
                            float dx = Mathf.Abs(train.transform.position.x - prevX);
                            if (dx < 0.5f) { Fail($"列车光点未移动（Δx={dx:F2}）"); return; }
                            Debug.Log($"[Verify] >>> 区段 IIG 占用红光带，列车移动 Δx={dx:F1}m");
                            ScreenCapture.CaptureScreenshot("Screenshots/Dispatch_2_列车占用红光带.png");
                            panel.SetView(1);
                            Debug.Log("[Verify] >>> 切换全线运行图");
                            SessionState.SetInt(PhaseKey, 4);
                            SessionState.SetFloat(PhaseTKey, t);
                        }
                        else if (t - phaseT > 15f) { Fail("15s 内列车未占用 IIG"); return; }
                    }
                    break;

                case 4: // 全线图：等仿真列车在途（首班车 SimTime=10s 始发）
                    {
                        var sim = GetSim(panel);
                        if (sim == null) { Fail("路网模拟器未就绪"); return; }
                        int running = 0;
                        foreach (var tr in sim.Trains) if (tr.Running) running++;
                        if (running < 1)
                        {
                            if (t - phaseT > 30f) { Fail($"全线图 30s 内无在途仿真列车（SimTime={sim.SimTime:F0}s）"); return; }
                            return;   // 等待首班车始发
                        }
                        if (sim.Trains.Count < 3) { Fail($"仿真列车数异常（{sim.Trains.Count}）"); return; }
                        Debug.Log($"[Verify] >>> 全线运行图在途列车 {running} 列（共 {sim.Trains.Count} 列，SimTime={sim.SimTime:F0}s）");
                        ScreenCapture.CaptureScreenshot("Screenshots/Dispatch_3_全线运行图.png");
                        panel.SetView(0);
                        Debug.Log("[Verify] >>> 切回本站示意图，准备下钻");
                        SessionState.SetInt(PhaseKey, 5);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 5: // 模拟点击列车热区 → 下钻
                    if (t - phaseT >= 0.8f)
                    {
                        var train = ActiveTrain();
                        if (train == null) { Fail("下钻前列车已不在场（运行窗口错过）"); return; }
                        if (!panel.TryGetTrainHotspotCenter(out var guiPos)) { Fail("本站示意图无列车热区"); return; }
                        if (!panel.SimulateClickAt(guiPos)) { Fail("模拟点击未命中列车热区"); return; }
                        Debug.Log("[Verify] >>> 已点击 2D 列车光点，执行下钻");
                        if (panel.IsOpen) { Fail("下钻后控制室未关闭"); return; }
                        var pm = PanelManager.Instance;
                        if (pm == null || pm.panels == null || pm.panels.Length < 5 || !pm.panels[4].activeSelf)
                        { Fail("下钻后未切回第五板块「信号与列车联动」"); return; }
                        Debug.Log("[Verify] >>> 已切回第五板块，等待相机飞行定位");
                        SessionState.SetInt(PhaseKey, 6);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 6: // 相机定位断言（飞行 1.6s，等 2.2s）
                    if (t - phaseT >= 2.2f)
                    {
                        var cc = Object.FindFirstObjectByType<CameraController>();
                        var train = ActiveTrain();
                        if (cc == null) { Fail("找不到 CameraController"); return; }
                        if (!panel.LastDrillTarget.HasValue) { Fail("无下钻目标记录"); return; }
                        float dTarget = Vector3.Distance(cc.target, panel.LastDrillTarget.Value);
                        if (dTarget > 2f) { Fail($"相机未飞到下钻目标（偏差 {dTarget:F1}m）"); return; }
                        if (train != null)
                        {
                            float dTrain = Vector3.Distance(cc.target, train.transform.position);
                            if (dTrain > 30f) { Fail($"相机定位偏离列车（{dTrain:F1}m）"); return; }
                            Debug.Log($"[Verify] >>> 相机已定位列车附近（偏差 {dTrain:F1}m，列车运行中属正常）");
                        }
                        ScreenCapture.CaptureScreenshot("Screenshots/Dispatch_4_下钻联动定位.png");
                        Debug.Log("[Verify] >>> 下钻联动闭环完成：2D点击 → 第五板块 → 相机定位");
                        SessionState.SetInt(PhaseKey, 99);
                        EditorApplication.ExitPlaymode();
                    }
                    break;
            }
        }

        static TrainController ActiveTrain()
        {
            var rm = RouteManager.Instance;
            if (rm == null) return null;
            foreach (var tr in rm.trains)
                if (tr != null && tr.gameObject.activeSelf) return tr;
            return null;
        }

        static NetworkSimulator GetSim(DispatchRoomPanel panel)
        {
            var f = typeof(DispatchRoomPanel).GetField("sim",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return f?.GetValue(panel) as NetworkSimulator;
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
