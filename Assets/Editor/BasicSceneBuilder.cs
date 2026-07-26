using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using RailTwin.Basic;

namespace RailTwin.EditorTools
{
    /// <summary>
    /// 一键搭建「基础教学场景」：一段直轨道 + 简化列车 + 红绿双色信号机，
    /// 演示 列车匀速运动 → 信号定时/手动切换 → 红灯制动停车/绿灯重启 的联动闭环。
    /// 与完整站场Demo（Demo.unity）并存，形成 入门 → 进阶 梯度。
    /// 菜单：Tools → 轨道交通数字孪生 → 一键搭建基础教学场景
    /// 批处理：-executeMethod RailTwin.EditorTools.BasicSceneBuilder.Build
    /// </summary>
    public static class BasicSceneBuilder
    {
        const string MatDir = "Assets/Art/Materials";
        const string SettingsDir = "Assets/Settings";
        const string SceneDir = "Assets/Scenes";
        const string ScenePath = SceneDir + "/Basic.unity";

        [MenuItem("Tools/轨道交通数字孪生/一键搭建基础教学场景")]
        public static void Build()
        {
            EnsureFolders();
            SetupURP();

            // ===== 材质（与完整Demo同名资产复用，风格统一） =====
            var mGround  = Mat("M_Ground",      new Color(0.22f, 0.26f, 0.24f), 0f, 0.25f);
            var mBallast = Mat("M_Ballast",     new Color(0.30f, 0.30f, 0.33f), 0f, 0.3f);
            var mRail    = Mat("M_Rail",        new Color(0.75f, 0.77f, 0.80f), 0.9f, 0.8f);
            var mSleeper = Mat("M_Sleeper",     new Color(0.25f, 0.19f, 0.13f), 0f, 0.2f);
            var mPole    = Mat("M_Pole",        new Color(0.26f, 0.26f, 0.29f), 0.6f, 0.5f);
            var mBox     = Mat("M_SignalBox",   new Color(0.07f, 0.07f, 0.09f), 0.3f, 0.6f);
            var mPlatform= Mat("M_Platform",    new Color(0.55f, 0.56f, 0.58f), 0f, 0.4f);
            var mPlatEdge= Mat("M_PlatformEdge",new Color(0.92f, 0.92f, 0.90f), 0f, 0.5f);
            var mRoof2   = Mat("M_Roof",        new Color(0.25f, 0.35f, 0.45f), 0.2f, 0.6f);
            var mWhite   = Mat("M_CanopyWhite", new Color(0.88f, 0.89f, 0.91f), 0.3f, 0.6f);
            var mStop    = Mat("M_StopLine",    new Color(0.90f, 0.90f, 0.90f), 0f, 0.6f, new Color(1.5f, 1.5f, 1.5f));
            var redOn    = Mat("M_LampRedOn",   new Color(0.5f, 0.05f, 0.05f),  0f, 0.6f, new Color(4f, 0.1f, 0.1f));
            var redOff   = Mat("M_LampRedOff",  new Color(0.16f, 0.05f, 0.05f), 0f, 0.5f);
            var greenOn  = Mat("M_LampGreenOn", new Color(0.05f, 0.5f, 0.1f),   0f, 0.6f, new Color(0.1f, 4f, 0.6f));
            var greenOff = Mat("M_LampGreenOff",new Color(0.05f, 0.16f, 0.07f), 0f, 0.5f);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildEnvironment(mGround);
            BuildTrack(mBallast, mRail, mSleeper);
            var signal = BuildSignal(mPole, mBox, redOn, redOff, greenOn, greenOff);
            var stopLine = BuildStopLine(mStop);
            var train = BuildTrain();
            BuildMiniStation(mPlatform, mPlatEdge, mRoof2, mWhite, mBox, mPole);
            BuildCameraAndLight();

            // ===== 联动接线（本场景的核心） =====
            var link = train.gameObject.AddComponent<BasicSignalTrainLink>();
            link.train = train;
            link.signal = signal;
            link.stopLine = stopLine;
            link.margin = 0.5f;

            new GameObject("HUD").AddComponent<BasicHud>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();

            EditorUtility.DisplayDialog("搭建完成",
                "基础教学场景搭建完成！\n\n" +
                "演示步骤：\n" +
                "1. 点击 Play 运行\n" +
                "2. 空格键 手动切换信号 / A键 开关自动交替（默认5秒红绿交替）\n" +
                "3. 观察联动：绿灯列车通行 → 红灯列车平滑减速停在信号机前 → 变绿重新启动\n" +
                "4. R键 复位列车位置\n" +
                "5. 右键旋转 / 滚轮缩放 视角", "开始演示");

            var sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            if (sceneAsset != null) EditorGUIUtility.PingObject(sceneAsset);
        }

        // ================= 基础设置 =================

        static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Art")) AssetDatabase.CreateFolder("Assets", "Art");
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Art", "Materials");
            if (!AssetDatabase.IsValidFolder(SettingsDir)) AssetDatabase.CreateFolder("Assets", "Settings");
            if (!AssetDatabase.IsValidFolder(SceneDir)) AssetDatabase.CreateFolder("Assets", "Scenes");
        }

        static void SetupURP()
        {
            const string assetPath = SettingsDir + "/URP-Asset.asset";
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
            if (urp == null)
            {
                var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, SettingsDir + "/URP-Renderer.asset");
                urp = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(urp, assetPath);
            }
            GraphicsSettings.defaultRenderPipeline = urp;
            QualitySettings.renderPipeline = urp;
        }

        static Material Mat(string name, Color c, float metallic = 0f, float smooth = 0.5f, Color? emission = null)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smooth);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                m.DisableKeyword("_EMISSION");
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        // ================= 场景搭建 =================

        static void BuildEnvironment(Material mGround)
        {
            Cube("Ground", new Vector3(0f, -0.5f, 0f), new Vector3(150f, 1f, 36f), mGround, null);

            // 天空盒（复用完整Demo的HDR，没有则用三色环境光兜底）
            const string hdrPath = "Assets/Art/Skybox/sky.hdr";
            var hdr = AssetDatabase.LoadAssetAtPath<Texture2D>(hdrPath);
            if (hdr != null)
            {
                var sky = Mat("M_Skybox", Color.white);
                sky.shader = Shader.Find("Skybox/Panoramic");
                sky.SetTexture("_MainTex", hdr);
                sky.SetFloat("_Mapping", 1f);
                sky.SetFloat("_ImageType", 0f);
                sky.SetFloat("_Exposure", 1.6f);
                RenderSettings.skybox = sky;
                RenderSettings.ambientMode = AmbientMode.Skybox;
                RenderSettings.ambientIntensity = 1.3f;
            }
            else
            {
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.70f, 0.76f, 0.82f);
                RenderSettings.ambientEquatorColor = new Color(0.52f, 0.54f, 0.56f);
                RenderSettings.ambientGroundColor = new Color(0.32f, 0.30f, 0.28f);
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.55f, 0.62f, 0.70f);
            RenderSettings.fogStartDistance = 150f;
            RenderSettings.fogEndDistance = 500f;
        }

        /// <summary>一段直轨道：道床 + 两根钢轨 + 一排枕木（沿X轴，-65 ~ +65）</summary>
        static void BuildTrack(Material mBallast, Material mRail, Material mSleeper)
        {
            var root = new GameObject("Track").transform;

            Cube("Ballast", new Vector3(0f, 0.075f, 0f), new Vector3(130f, 0.15f, 3.0f), mBallast, root);
            Cube("RailL", new Vector3(0f, 0.24f, 0.75f), new Vector3(130f, 0.18f, 0.12f), mRail, root);
            Cube("RailR", new Vector3(0f, 0.24f, -0.75f), new Vector3(130f, 0.18f, 0.12f), mRail, root);

            var sleepers = new GameObject("Sleepers").transform;
            sleepers.SetParent(root, false);
            for (float x = -64f; x <= 64f; x += 1.1f)
            {
                var s = Cube("Sleeper", new Vector3(x, 0.19f, 0f), new Vector3(0.22f, 0.08f, 2.2f), mSleeper, sleepers);
                Object.DestroyImmediate(s.GetComponent<Collider>());
            }
        }

        /// <summary>红绿双色信号机：基础 + 机柱 + 灯箱 + 两个发光球（上红下绿）</summary>
        static BasicSignal BuildSignal(Material mPole, Material mBox,
            Material redOn, Material redOff, Material greenOn, Material greenOff)
        {
            Vector3 pos = new Vector3(20f, 0f, 2.2f);
            var go = new GameObject("Signal");
            go.transform.position = pos;

            Cube("Base", pos + Vector3.up * 0.2f, new Vector3(0.8f, 0.4f, 0.8f), mPole, go.transform);
            Cylinder("Pole", pos + Vector3.up * 2.6f, new Vector3(0.16f, 2.4f, 0.16f), mPole, go.transform);
            Cube("SignalBox", pos + Vector3.up * 4.6f, new Vector3(0.7f, 1.3f, 0.45f), mBox, go.transform);

            // 两个发光球（一红一绿），朝向轨道一侧突出
            var lampR = Sphere("LampRed", pos + new Vector3(0f, 4.9f, -0.3f), 0.36f, redOff, go.transform);
            var lampG = Sphere("LampGreen", pos + new Vector3(0f, 4.3f, -0.3f), 0.36f, greenOn, go.transform);
            Object.DestroyImmediate(lampR.GetComponent<Collider>());
            Object.DestroyImmediate(lampG.GetComponent<Collider>());

            var sig = go.AddComponent<BasicSignal>();
            sig.aspect = BasicSignalAspect.Green;   // 初始绿灯
            sig.autoMode = true;
            sig.interval = 5f;
            sig.redLamp = lampR.GetComponent<Renderer>();
            sig.greenLamp = lampG.GetComponent<Renderer>();
            sig.redOn = redOn; sig.redOff = redOff;
            sig.greenOn = greenOn; sig.greenOff = greenOff;
            return sig;
        }

        /// <summary>停车线（信号机前方2.5m处，横跨轨道的发光白条）</summary>
        static Transform BuildStopLine(Material mStop)
        {
            var go = Cube("StopLine", new Vector3(17.5f, 0.34f, 0f), new Vector3(0.35f, 0.04f, 2.6f), mStop, null);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go.transform;
        }

        /// <summary>复兴号 CR400AF 短编组（头车+1中间车，车头前端=根节点，朝+X运行方向）</summary>
        static BasicTrain BuildTrain()
        {
            var go = FuxingTrainBuilder.Build("Train", 1, false);
            go.transform.position = new Vector3(-40f, 0f, 0f);
            go.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            var train = go.AddComponent<BasicTrain>();
            train.maxSpeed = 8f;
            train.accel = 4f;
            train.direction = Vector3.right;
            train.startX = -40f;   // 长编组循环起点：车尾-63.85 保持在轨（轨道-65~+65）
            return train;
        }

        /// <summary>迷你高铁站：40m站台 + 安全线 + Y形双柱雨棚 + 站名牌「基础教学站」+ 长椅</summary>
        static void BuildMiniStation(Material mPlatform, Material mEdge, Material mRoof,
            Material mWhite, Material mBoard, Material mPole)
        {
            var root = new GameObject("MiniStation").transform;

            Cube("Platform", new Vector3(0f, 0.45f, -5.6f), new Vector3(40f, 0.9f, 3.2f), mPlatform, root);
            Cube("PlatformEdge", new Vector3(0f, 0.92f, -4.15f), new Vector3(40f, 0.05f, 0.3f), mEdge, root);
            Cube("SafetyLine", new Vector3(0f, 0.915f, -4.75f), new Vector3(38f, 0.02f, 0.14f), mEdge, root);

            // Y形双柱 + 雨棚（24m）
            for (int i = -1; i <= 1; i += 2)
            {
                float x = i * 9f;
                Cylinder($"Trunk{x}", new Vector3(x, 2.3f, -6.2f), new Vector3(0.28f, 1.4f, 0.28f), mWhite, root);
                var armF = Cube($"ArmF{x}", new Vector3(x, 3.9f, -4.9f), new Vector3(0.14f, 0.12f, 2.6f), mWhite, root);
                armF.transform.rotation = Quaternion.Euler(-14f, 0f, 0f);
                var armB = Cube($"ArmB{x}", new Vector3(x, 3.9f, -7.5f), new Vector3(0.14f, 0.12f, 2.6f), mWhite, root);
                armB.transform.rotation = Quaternion.Euler(14f, 0f, 0f);
            }
            Cube("Canopy", new Vector3(0f, 4.35f, -5.9f), new Vector3(24f, 0.12f, 4.4f), mRoof, root);

            // 站名牌（面向股道）
            Cube("SignBoard", new Vector3(0f, 3.1f, -6.9f), new Vector3(5.2f, 1.0f, 0.25f), mBoard, root);
            MakeText3D("StationName", "基础教学站", new Vector3(0f, 3.12f, -6.72f), 0.5f,
                new Color(0.55f, 0.95f, 1f), root);

            // 长椅一张
            Cube("BenchSeat", new Vector3(5f, 1.3f, -6.2f), new Vector3(1.6f, 0.08f, 0.45f), mWhite, root);
            Cube("BenchLegL", new Vector3(4.4f, 1.1f, -6.2f), new Vector3(0.1f, 0.4f, 0.35f), mPole, root);
            Cube("BenchLegR", new Vector3(5.6f, 1.1f, -6.2f), new Vector3(0.1f, 0.4f, 0.35f), mPole, root);
        }

        /// <summary>3D文字（TextMesh，面向+Z即股道方向）</summary>
        static TextMesh MakeText3D(string name, string content, Vector3 pos, float charSize, Color color, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var tm = go.AddComponent<TextMesh>();
            tm.text = content;
            tm.fontSize = 72;
            tm.characterSize = charSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            return tm;
        }

        static void BuildCameraAndLight()
        {
            // 相机（复用轨道相机：右键旋转/滚轮缩放/中键平移）
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.AddComponent<Camera>().clearFlags = CameraClearFlags.Skybox;
            camGo.AddComponent<AudioListener>();
            var cc = camGo.AddComponent<CameraController>();
            cc.target = new Vector3(0f, 1f, 0f);
            cc.distance = 55f;
            cc.yaw = 0f;
            cc.pitch = 24f;
            camGo.AddComponent<UniversalAdditionalCameraData>();

            // 主平行光
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.96f, 0.88f);
            light.intensity = 1.8f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // 补光
            var fillGo = new GameObject("Fill Light");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.75f, 0.85f, 1f);
            fill.intensity = 0.6f;
            fill.shadows = LightShadows.None;
            fillGo.transform.rotation = Quaternion.Euler(35f, 150f, 0f);
        }

        // ================= 通用辅助 =================

        static GameObject Cube(string name, Vector3 pos, Vector3 size, Material mat, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = size;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        static GameObject Cylinder(string name, Vector3 pos, Vector3 size, Material mat, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = size;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        static GameObject Sphere(string name, Vector3 pos, float size, Material mat, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * size;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }
    }
}
