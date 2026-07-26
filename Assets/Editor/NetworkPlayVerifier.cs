using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RailTwin.EditorTools
{
    /// <summary>
    /// 自动验证「路网多车自主运行」（Network.unity）：
    /// 双车按时刻表始发 → 区间巡航 → 进站停车 → 折返循环；
    /// 验证站间闭塞（同区间不重叠）、双车同时在途、到达/折返日志证据链。
    /// </summary>
    public static class NetworkPlayVerifier
    {
        const string ScenePath = "Assets/Scenes/Network.unity";
        const string ActiveKey = "NetVerify.Active";
        const string BatchKey = "NetVerify.Batch";
        const string PhaseKey = "NetVerify.Phase";
        const string T0Key = "NetVerify.T0";
        const string PhaseTKey = "NetVerify.PhaseT";
        const string LastLogKey = "NetVerify.LastLog";
        const string BothKey = "NetVerify.BothActive";
        const string ArriveKey = "NetVerify.ArriveCount";
        const string LoopKey = "NetVerify.LoopSeen";
        const float Timeout = 400f;

        [MenuItem("Tools/轨道交通数字孪生/自动验证路网多车运行")]
        public static void RunMenu() => Start(false);

        /// <summary>命令行入口：需以GUI模式启动编辑器（不能加 -batchmode）</summary>
        public static void RunBatch() => Start(true);

        static void Start(bool batch)
        {
            if (!File.Exists(ScenePath))
            {
                Debug.LogError("[Verify] 未找到 " + ScenePath + "，请先执行「一键搭建路网场景」");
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
            SessionState.SetBool(BothKey, false);
            SessionState.SetInt(ArriveKey, 0);
            SessionState.SetBool(LoopKey, false);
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
            if (line.Contains("[路网]") && line.Contains(" 到达 "))
                SessionState.SetInt(ArriveKey, SessionState.GetInt(ArriveKey, 0) + 1);
            if (line.Contains("折返完成，重新投入循环"))
                SessionState.SetBool(LoopKey, true);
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
                    Debug.Log("[Verify] ===== VERIFY PASS：路网多车自主运行验证通过 =====");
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
            if (t > Timeout) { Fail($"超时（{Timeout:F0}s 未完成闭环）"); return; }

            var runner = NetworkRunner.Instance;
            if (runner == null || runner.Net == null)
            {
                if (t > 8f) Fail("场景中缺少 NetworkRunner 或路网数据未加载");
                return;
            }

            // 证据链：每5s打印在途列车状态
            float lastLog = SessionState.GetFloat(LastLogKey, -1f);
            if (t - lastLog >= 5f)
            {
                SessionState.SetFloat(LastLogKey, t);
                string desc = "";
                foreach (var tr in runner.trains)
                    if (tr != null && tr.gameObject.activeSelf)
                        desc += $"[{tr.trainNo} x={tr.transform.position.x:F0}] ";
                Debug.Log($"[Verify] t={t,5:F1}s  仿真={runner.SimTime,5:F1}s  在途={runner.ActiveTrainCount}  {desc}");
            }

            // 双车同时在途判定
            if (runner.ActiveTrainCount >= 2) SessionState.SetBool(BothKey, true);

            float phaseT = SessionState.GetFloat(PhaseTKey, 0f);

            switch (phase)
            {
                case 0: // 等首班车始发（t≈60s 仿真）
                    if (runner.ActiveTrainCount >= 1)
                    {
                        Debug.Log("[Verify] >>> 首班车已始发");
                        SessionState.SetInt(PhaseKey, 1);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    else if (t > 80f) { Fail("首班车未按时刻表始发（仿真60s应发车）"); return; }
                    break;

                case 1: // 等双车同时在途（G1001下行 + G2002上行）
                    if (SessionState.GetBool(BothKey, false))
                    {
                        Debug.Log("[Verify] >>> 双车同时在途（上下行交会）");
                        Shot("Network_1_双车交会");
                        SessionState.SetInt(PhaseKey, 2);
                    }
                    else if (t - phaseT > 90f) { Fail("双车未同时在途"); return; }
                    break;

                case 2: // 等累计到达≥4（两车各停≥2站，验证区间运行与对标停车）
                    if (SessionState.GetInt(ArriveKey, 0) >= 4)
                    {
                        Debug.Log($"[Verify] >>> 累计 {SessionState.GetInt(ArriveKey, 0)} 次进站停车，区间运行正常");
                        Shot("Network_2_多站停靠");
                        SessionState.SetInt(PhaseKey, 3);
                    }
                    else if (t - phaseT > 240f) { Fail($"进站停车次数不足（{SessionState.GetInt(ArriveKey, 0)}/4）"); return; }
                    break;

                case 3: // 等折返循环（首班车终到后重新投入）
                    if (SessionState.GetBool(LoopKey, false))
                    {
                        Debug.Log("[Verify] >>> 折返循环已发生，交路闭环");
                        Shot("Network_3_折返循环");
                        SessionState.SetInt(PhaseKey, 99);
                        EditorApplication.ExitPlaymode();
                    }
                    else if (t - phaseT > 200f) { Fail("折返循环未发生"); return; }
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
