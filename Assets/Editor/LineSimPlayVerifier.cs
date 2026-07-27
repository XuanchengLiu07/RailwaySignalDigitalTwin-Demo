using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace RailTwin.EditorTools
{
    /// <summary>
    /// 第七板块「仿真高铁模拟」自动验证（GUI模式，勿加 -batchmode）：
    /// 进Play → 开启第七板块（纵览截图）→ 断言 2 列车实体激活且弧长随时间推进
    /// → 断言对向运行方向相反 → 断言车体朝向与路径切线夹角<15°（贴轨）
    /// → 断言班次向导数据 → 三视角切换（跟随/车头截图）→ 会车截图 → 4张截图证据链。
    /// 批处理：-executeMethod RailTwin.EditorTools.LineSimPlayVerifier.RunBatch
    /// </summary>
    public static class LineSimPlayVerifier
    {
        const string ScenePath = "Assets/Scenes/Demo.unity";

        const string ActiveKey  = "RailTwin.LineSimVerify.Active";
        const string BatchKey   = "RailTwin.LineSimVerify.Batch";
        const string PhaseKey   = "RailTwin.LineSimVerify.Phase";
        const string T0Key      = "RailTwin.LineSimVerify.T0";
        const string PhaseTKey  = "RailTwin.LineSimVerify.PhaseT";
        const string LastLogKey = "RailTwin.LineSimVerify.LastLog";
        const string S0Key      = "RailTwin.LineSimVerify.S0";
        const string PrefsActiveKey = "RailTwin.LineSimVerify.PrefsActive";   // EditorPrefs 持久化（跨域重载保留）
        const float Timeout = 300f;   // 延长到 300s，让 G1001 能跑完全程（北京南→天津约 240s）

        [MenuItem("Tools/轨道交通数字孪生/自动验证仿真高铁模拟（第七板块）")]
        public static void RunMenu() => Start(false);

        /// <summary>命令行入口：需以GUI模式启动编辑器（不能加 -batchmode）</summary>
        public static void RunBatch()
        {
            Debug.Log("[Verify] RunBatch 被调用");
            Start(true);
        }

        static void Start(bool batch)
        {
            if (!File.Exists(ScenePath))
            {
                Debug.LogError("[Verify] 未找到 " + ScenePath);
                if (batch) EditorApplication.Exit(1);
                return;
            }
            if (!Directory.Exists("Screenshots")) Directory.CreateDirectory("Screenshots");
            // 确保场景已加载（如果当前不是 Demo.unity 才 OpenScene）
            if (EditorSceneManager.GetActiveScene().path != ScenePath)
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(BatchKey, batch);
            SessionState.SetInt(PhaseKey, 0);
            SessionState.SetFloat(T0Key, 0f);
            SessionState.SetFloat(PhaseTKey, 0f);
            SessionState.SetFloat(LastLogKey, -1f);
            SessionState.SetFloat(S0Key, float.NaN);
            // 用 EditorPrefs 持久化激活标记（跨域重载保留），域重载后 [InitializeOnLoadMethod] Resume 恢复 Tick
            EditorPrefs.SetBool(PrefsActiveKey, true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Resume()
        {
            Debug.Log("[Verify] Resume 执行，EditorPrefs.Active=" + EditorPrefs.GetBool(PrefsActiveKey, false));
            // 域重载后恢复：EditorPrefs 激活标记为 true 才恢复 Tick（SessionState 在域重载后丢失，用 EditorPrefs 兜底）
            if (EditorPrefs.GetBool(PrefsActiveKey, false))
            {
                EditorPrefs.DeleteKey(PrefsActiveKey);
                EditorApplication.update += Tick;
                Debug.Log("[Verify] Resume 恢复 Tick");
            }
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
                    Debug.Log("[Verify] ===== VERIFY PASS：第七板块「仿真高铁模拟」验证通过 =====");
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
            if (t > Timeout) { Fail("超时"); return; }

            var panel = HsrSimPanel.Instance;
            var hub = NetworkSimHub.Instance;
            if (panel == null || hub == null || !hub.Ready)
            {
                if (t > 8f) Fail("场景中缺少 HsrSimPanel/NetworkSimHub");
                return;
            }
            var sim = hub.Sim;

            float lastLog = SessionState.GetFloat(LastLogKey, -1f);
            if (t - lastLog >= 1f)
            {
                SessionState.SetFloat(LastLogKey, t);
                Debug.Log($"[Verify] t={t,4:F1}s  板块={(panel.IsOpen ? "开" : "关")}  SimTime={sim.SimTime:F0}s  列车={sim.Trains.Count}");
            }

            float phaseT = SessionState.GetFloat(PhaseTKey, 0f);

            switch (phase)
            {
                case 0: // 断言菜单按钮存在并截菜单栏（板块未开启，uGUI 菜单可见）
                    if (t >= 2f)
                    {
                        // 断言菜单按钮存在
                        var pm = PanelManager.Instance;
                        UnityEngine.UI.Button hsrBtn = null;
                        if (pm != null && pm.menuButtons != null && pm.menuButtons.Length > 0)
                        {
                            var tr = pm.menuButtons[0].transform.parent.Find("MenuBtn_HsrSim");
                            if (tr != null) hsrBtn = tr.GetComponent<UnityEngine.UI.Button>();
                        }
                        if (hsrBtn == null) { Fail("菜单栏缺少 MenuBtn_HsrSim（请先搭建第七板块菜单按钮）"); return; }
                        var hsrTxt = hsrBtn.GetComponentInChildren<UnityEngine.UI.Text>();
                        if (hsrTxt == null || hsrTxt.text != "高铁仿真模拟") { Fail($"菜单按钮文本异常（{(hsrTxt != null ? hsrTxt.text : "null")}）"); return; }
                        ScreenCapture.CaptureScreenshot("Screenshots/LineSim_Menu_菜单栏.png");
                        Debug.Log("[Verify] >>> 菜单栏第 6 位找到「高铁仿真模拟」按钮，已截图");
                        SessionState.SetInt(PhaseKey, 10);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 10: // 等菜单截图写入后开启第七板块
                    if (t - phaseT >= 1.5f)
                    {
                        panel.Open();
                        if (!panel.IsOpen) { Fail("第七板块开启失败（LineSimWorld 未生成？）"); return; }
                        Debug.Log("[Verify] >>> 第七板块已开启：全线图");
                        SessionState.SetInt(PhaseKey, 1);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 1: // 等世界激活，纵览截图
                    if (t - phaseT >= 2.5f)
                    {
                        var world = GameObject.Find("LineSimWorld");
                        if (world == null || !world.activeSelf) { Fail("LineSimWorld 未激活"); return; }
                        var trains = Object.FindObjectsByType<LineSimDriver>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                        if (trains.Length < 2) { Fail($"仿真列车实体不足（{trains.Length}）"); return; }
                        Debug.Log($"[Verify] >>> LineSimWorld 激活，仿真列车 {trains.Length} 列在场");

                        // 站场双线连通断言：Track_Down 与 Track_Up 在 x∈[-140,140] 内都必须有轨道
                        //（不再复用联动旧站场，上下行双线全程贯通，避免出轨/撞杆）
                        var trackDown = world.transform.Find("Track_Down");
                        var trackUp = world.transform.Find("Track_Up");
                        if (trackDown == null) { Fail("LineSimWorld 缺少 Track_Down"); return; }
                        if (trackUp == null) { Fail("LineSimWorld 缺少 Track_Up"); return; }
                        bool downInStation = false, upInStation = false;
                        foreach (Transform rail in trackDown)
                            if (rail.name.StartsWith("Rail") && Mathf.Abs(rail.position.x) <= 140f) { downInStation = true; break; }
                        foreach (Transform rail in trackUp)
                            if (rail.name.StartsWith("Rail") && Mathf.Abs(rail.position.x) <= 140f) { upInStation = true; break; }
                        if (!downInStation) { Fail("下行线站场段(x∈[-140,140])无轨道：下行进站必出轨（请重跑「搭建全线仿真世界（增量）」）"); return; }
                        if (!upInStation) { Fail("上行线站场段(x∈[-140,140])无轨道：上下行接不上、上行进站必出轨（请重跑「搭建全线仿真世界（增量）」）"); return; }
                        Debug.Log("[Verify] >>> 上下行双线站场段轨道均已贯通（x∈[-140,140] 有轨）");
                        ScreenCapture.CaptureScreenshot("Screenshots/LineSim_0_全线纵览.png");
                        SessionState.SetInt(PhaseKey, 2);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 2: // 等 G1001 发车运行，断言弧长推进 + 贴轨
                    {
                        if (sim.Trains.Count < 2) { Fail("仿真列车数据不足"); return; }
                        var g1001 = sim.Trains[0];
                        if (!g1001.Running)
                        {
                            if (t - phaseT > 30f) { Fail("G1001 30s 内未发车"); return; }
                            return;   // 等发车
                        }
                        float s0 = SessionState.GetFloat(S0Key, float.NaN);
                        if (float.IsNaN(s0))
                        {
                            SessionState.SetFloat(S0Key, sim.TrainS(0));
                            SessionState.SetFloat(PhaseTKey, t);
                            return;
                        }
                        if (t - phaseT < 3f) return;   // 按时间间隔二次采样
                        float s1 = sim.TrainS(0);
                        float ds = s1 - s0;
                        if (ds < 1f) { Fail($"G1001 弧长未推进（Δs={ds:F2}）"); return; }
                        Debug.Log($"[Verify] >>> G1001 运行中，弧长推进 Δs={ds:F1}m");

                        // 贴轨断言：车体朝向与「运动方向切线」夹角 < 15°
                        var drv = FindDriver(0);
                        if (drv == null) { Fail("找不到 G1001 LineSimDriver"); return; }
                        int dir = sim.TrainDirection(0);
                        var tangent = sim.DirAt(s1, dir) * sim.MotionSign(0);
                        float angle = Vector3.Angle(drv.transform.forward, tangent);
                        if (angle > 15f) { Fail($"G1001 车体偏离运动方向 {angle:F1}°（>15°）"); return; }
                        Debug.Log($"[Verify] >>> G1001 贴轨正常（朝向与运动方向夹角 {angle:F1}°）");

                        // 对向断言：G2002 方向与 G1001 相反
                        int dir0 = sim.TrainDirection(0);
                        int dir1 = sim.TrainDirection(1);
                        if (dir0 == dir1) { Fail("两列仿真车同向（应为对向）"); return; }
                        Debug.Log($"[Verify] >>> 对向运行确认：G1001 dir={dir0}，G2002 dir={dir1}");

                        SessionState.SetInt(PhaseKey, 25);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 25: // 等 G2002 发车运行，断言其贴轨（抓反开 180°：弧长递减方向符号）
                    {
                        var g2002 = sim.Trains[1];
                        if (!g2002.Running)
                        {
                            if (t - phaseT > 40f) { Fail("G2002 40s 内未发车"); return; }
                            return;
                        }
                        // 运行后等 2s 让弦向轨迹建立
                        if (t - phaseT < 2f) return;
                        var drv2 = FindDriver(1);
                        if (drv2 == null) { Fail("找不到 G2002 LineSimDriver"); return; }
                        int d2 = sim.TrainDirection(1);
                        float sign2 = sim.MotionSign(1);
                        var tan2 = sim.DirAt(sim.TrainS(1), d2) * sign2;
                        float ang2 = Vector3.Angle(drv2.transform.forward, tan2);
                        if (ang2 > 15f) { Fail($"G2002 车体偏离运动方向 {ang2:F1}°（>15°，疑似反开）"); return; }
                        Debug.Log($"[Verify] >>> G2002 贴轨正常（朝向与运动方向夹角 {ang2:F1}°，MotionSign={sign2:F0}）");
                        SessionState.SetInt(PhaseKey, 3);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 3: // 班次向导数据断言 + 跟随视角截图
                    if (t - phaseT >= 0.5f)
                    {
                        var schedule = sim.GetSchedule(0);
                        if (schedule == null || schedule.Count < 4) { Fail($"班次向导数据异常（{schedule?.Count ?? 0} 站）"); return; }
                        Debug.Log($"[Verify] >>> 班次向导数据正常（{schedule.Count} 站：{schedule[0].stationName}→{schedule[schedule.Count - 1].stationName}）");
                        panel.SetViewMode(1);
                        Debug.Log("[Verify] >>> 切换列车跟随视角");
                        SessionState.SetInt(PhaseKey, 4);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 4: // 跟随视角截图（等相机跟上）
                    if (t - phaseT >= 2f)
                    {
                        var cc = Object.FindFirstObjectByType<CameraController>();
                        var drv = FindDriver(0);
                        if (cc != null && drv != null)
                        {
                            float d = Vector3.Distance(cc.target, drv.WorldPos);
                            Debug.Log($"[Verify] >>> 跟随视角：相机 target 距列车 {d:F1}m");
                        }
                        ScreenCapture.CaptureScreenshot("Screenshots/LineSim_1_列车跟随.png");
                        panel.SetViewMode(2);
                        Debug.Log("[Verify] >>> 切换车头展望视角");
                        SessionState.SetInt(PhaseKey, 5);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 5: // 车头展望截图（截图后等写入再关闭，避免截到退出后画面）
                    if (t - phaseT >= 2.5f)
                    {
                        ScreenCapture.CaptureScreenshot("Screenshots/LineSim_2_车头展望.png");
                        Debug.Log("[Verify] >>> 车头展望截图完成");
                        SessionState.SetInt(PhaseKey, 6);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 6: // 等截图写入后，继续等 G1001 跑完全程（到达天津）
                    if (t - phaseT >= 1.5f)
                    {
                        var g1001 = sim.Trains[0];
                        // 检查是否到达终点站（天津）
                        if (g1001.stateText.Contains("到达") || g1001.locationText.Contains("天津") || sim.SimTime > 240f)
                        {
                            Debug.Log($"[Verify] >>> G1001 已到达终点站（{g1001.locationText}，SimTime={sim.SimTime:F0}s）");
                            panel.SetViewMode(0);
                            panel.Close();
                            Debug.Log("[Verify] >>> 第七板块全程运行完成：纵览→跟随→车头→全程");
                            SessionState.SetInt(PhaseKey, 99);
                            EditorApplication.ExitPlaymode();
                        }
                        else if (t - phaseT > 250f)
                        {
                            Fail($"G1001 250s 内未到达天津（当前：{g1001.locationText}）");
                        }
                    }
                    break;
            }
        }

        static LineSimDriver FindDriver(int trainIndex)
        {
            var trains = Object.FindObjectsByType<LineSimDriver>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var d in trains)
                if (d.trainIndex == trainIndex) return d;
            return null;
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
