using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using RailTwin.Basic;

namespace RailTwin.EditorTools
{
    /// <summary>
    /// 信号-列车联动闭环自动验证（支持 基础教学场景 与 完整站场的联动演示区）：
    /// 进Play → 1s后强制红灯 → 列车按制动曲线停稳（截图）→ 开放绿灯（截图）
    /// → 列车恢复全速（截图）→ 通过信号机（截图）→ 退出Play。
    /// 全程每0.5s输出 [Verify] 速度/距离日志，形成可复查的证据链。
    /// 批处理（GUI模式，勿加-batchmode）：
    ///   基础教学场景  -executeMethod RailTwin.EditorTools.BasicPlayVerifier.RunBatch
    ///   站场演示区    -executeMethod RailTwin.EditorTools.BasicPlayVerifier.RunDemoBatch
    /// </summary>
    public static class BasicPlayVerifier
    {
        const string BasicScenePath = "Assets/Scenes/Basic.unity";
        const string DemoScenePath  = "Assets/Scenes/Demo.unity";

        const string ActiveKey = "RailTwin.BasicVerify.Active";
        const string BatchKey  = "RailTwin.BasicVerify.Batch";
        const string PhaseKey  = "RailTwin.BasicVerify.Phase";
        const string T0Key     = "RailTwin.BasicVerify.T0";
        const string LastLogKey = "RailTwin.BasicVerify.LastLog";
        const string PhaseTKey = "RailTwin.BasicVerify.PhaseT";
        const string PrefixKey = "RailTwin.BasicVerify.Prefix";
        const string CamKey    = "RailTwin.BasicVerify.CamDone";
        const float Timeout = 40f;

        [MenuItem("Tools/轨道交通数字孪生/自动验证基础教学场景")]
        public static void RunMenu() => Start(false, BasicScenePath, "Basic");

        [MenuItem("Tools/轨道交通数字孪生/自动验证联动演示区（站场）")]
        public static void RunDemoMenu() => Start(false, DemoScenePath, "Demo_Zone");

        /// <summary>命令行入口（基础教学场景）：需以GUI模式启动编辑器（不能加 -batchmode）</summary>
        public static void RunBatch() => Start(true, BasicScenePath, "Basic");

        /// <summary>命令行入口（站场联动演示区）</summary>
        public static void RunDemoBatch() => Start(true, DemoScenePath, "Demo_Zone");

        static void Start(bool batch, string scenePath, string shotPrefix)
        {
            if (!File.Exists(scenePath))
            {
                Debug.LogError("[Verify] 未找到 " + scenePath + "，请先执行对应的一键搭建菜单");
                if (batch) EditorApplication.Exit(1);
                return;
            }
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(BatchKey, batch);
            SessionState.SetInt(PhaseKey, 0);
            SessionState.SetFloat(T0Key, 0f);
            SessionState.SetFloat(LastLogKey, -1f);
            SessionState.SetFloat(PhaseTKey, 0f);
            SessionState.SetString(PrefixKey, shotPrefix);
            SessionState.SetBool(CamKey, false);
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

            // 收尾：等退出Play完成后清理并按需退出编辑器
            if (phase == 99)
            {
                if (!EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    SessionState.SetBool(ActiveKey, false);
                    EditorApplication.update -= Tick;
                    Debug.Log("[Verify] ===== VERIFY PASS：联动闭环验证通过 =====");
                    if (SessionState.GetBool(BatchKey, false)) EditorApplication.Exit(0);
                }
                return;
            }

            if (!EditorApplication.isPlaying) return;   // 仍在进Play

            float t0 = SessionState.GetFloat(T0Key, 0f);
            if (t0 <= 0f)
            {
                SessionState.SetFloat(T0Key, (float)EditorApplication.timeSinceStartup);
                return;
            }
            float t = (float)EditorApplication.timeSinceStartup - t0;
            if (t > Timeout) { Fail("超时（40s未完成闭环）"); return; }

            var sig   = Object.FindFirstObjectByType<BasicSignal>();
            var train = Object.FindFirstObjectByType<BasicTrain>();
            var link  = Object.FindFirstObjectByType<BasicSignalTrainLink>();
            if (sig == null || train == null || link == null)
            {
                if (t > 5f) Fail("场景中缺少 Basic 组件");
                return;
            }

            // 站场场景：先把相机对准「联动演示区」机位（仅一次，直接落位不飞行）
            if (!SessionState.GetBool(CamKey, false))
            {
                SessionState.SetBool(CamKey, true);
                var cc = Object.FindFirstObjectByType<CameraController>();
                if (cc != null && cc.poses != null)
                {
                    foreach (var p in cc.poses)
                    {
                        if (p != null && p.name == "联动演示")
                        {
                            cc.target = p.target;
                            cc.yaw = p.yaw;
                            cc.pitch = p.pitch;
                            cc.distance = p.distance;
                            break;
                        }
                    }
                }
            }

            // 证据链：每0.5s打印一次状态
            float lastLog = SessionState.GetFloat(LastLogKey, -1f);
            if (t - lastLog >= 0.5f)
            {
                SessionState.SetFloat(LastLogKey, t);
                Debug.Log($"[Verify] t={t,4:F1}s  信号={(sig.IsGreen ? "绿" : "红")}  距离={link.CurrentDistance,6:F2}m  车速={train.CurrentSpeed,4:F2}m/s  状态={link.StateText}");
            }

            string prefix = SessionState.GetString(PrefixKey, "Basic");

            switch (phase)
            {
                case 0: // 起步1s后强制红灯（关闭自动交替，确保确定性）
                    if (t >= 1f)
                    {
                        sig.autoMode = false;
                        sig.SetAspect(BasicSignalAspect.Red);
                        Debug.Log("[Verify] >>> 强制红灯，列车巡航接近中……");
                        SessionState.SetInt(PhaseKey, 1);
                    }
                    break;

                case 1: // 等待列车在红灯前停稳
                    if (train.CurrentSpeed < 0.01f && link.CurrentDistance < 2f)
                    {
                        Debug.Log($"[Verify] >>> 列车已于红灯前停稳（距停车线 {link.CurrentDistance:F2}m）");
                        Shot(prefix + "_1_红灯停车");
                        SessionState.SetInt(PhaseKey, 2);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 2: // 停车保持1.5s后开放绿灯
                    if (t - SessionState.GetFloat(PhaseTKey, 0f) >= 1.5f)
                    {
                        sig.SetAspect(BasicSignalAspect.Green);
                        Debug.Log("[Verify] >>> 开放绿灯，列车重新启动");
                        Shot(prefix + "_2_绿灯开放");
                        SessionState.SetInt(PhaseKey, 3);
                    }
                    break;

                case 3: // 等待恢复全速
                    if (train.CurrentSpeed >= train.maxSpeed * 0.95f)
                    {
                        Debug.Log("[Verify] >>> 列车已恢复全速");
                        Shot(prefix + "_3_重启运行");
                        SessionState.SetInt(PhaseKey, 4);
                        SessionState.SetFloat(PhaseTKey, t);
                    }
                    break;

                case 4: // 再跑2s通过信号机后收尾
                    if (t - SessionState.GetFloat(PhaseTKey, 0f) >= 2f)
                    {
                        Shot(prefix + "_4_通过信号机");
                        SessionState.SetInt(PhaseKey, 99);
                        EditorApplication.ExitPlaymode();
                    }
                    break;
            }
        }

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
