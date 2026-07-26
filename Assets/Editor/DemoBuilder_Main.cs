using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace RailTwin.EditorTools
{
    /// <summary>
    /// 一键搭建「轨道交通信号数字孪生Demo」完整场景（主流程+材质+环境）。
    /// 菜单：Tools → 轨道交通数字孪生 → 一键搭建场景
    /// </summary>
    public static partial class DemoBuilder
    {
        const string MatDir = "Assets/Art/Materials";
        const string SettingsDir = "Assets/Settings";
        const string SceneDir = "Assets/Scenes";
        const string ScenePath = SceneDir + "/Demo.unity";

        // ===== 场景共享材质 =====
        static Material M_Ground, M_Ballast, M_Rail, M_Platform, M_PlatformEdge, M_Station, M_Roof;
        static Material M_Pole, M_SignalBox, M_TrainBody, M_TrainStripe, M_TrainWindow, M_TrainBogie;
        // 复兴号 CR400AF 专用材质
        static Material M_FuxingRed, M_FuxingGlass, M_Headlight, M_TrainRoof, M_CabConsole, M_CabScreen;
        // 高铁站专用材质
        static Material M_CanopyWhite, M_GlassCurtain, M_TactileYellow, M_BenchWood;
        static Material LampRedOn, LampRedOff, LampYellowOn, LampYellowOff, LampGreenOn, LampGreenOff;
        static Material BeltFree, BeltLocked, BeltOccupied, M_Highlight;

        [MenuItem("Tools/轨道交通数字孪生/一键搭建场景")]
        public static void Build()
        {
            EnsureFolders();
            SetupURP();
            LoadMaterials();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildEnvironment();
            BuildTrackLayout();
            BuildTurnouts();
            BuildSignals();
            BuildStation();
            BuildBasicZone();   // 北侧联动演示区（入门版信号-列车联动，与站场联锁形成梯度）
            var train = BuildTrain();
            var spare = BuildSpareTrain();
            var managers = BuildManagers(train);
            var rmgr = managers.GetComponent<RouteManager>();
            rmgr.trains = new List<TrainController> { train, spare };   // 列车池（0=主车）
            BuildCameraAndLight(train);
            BuildUI(managers.GetComponent<WeatherService>());
            ConfigureRoutes(rmgr);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();

            EditorUtility.DisplayDialog("搭建完成",
                "轨道交通信号数字孪生Demo场景搭建完成！\n\n" +
                "演示步骤：\n" +
                "1. 点击 Play 运行\n" +
                "2. 左侧「信号控制」面板：办理进路 → 发车\n" +
                "3. 鼠标左键点击信号机/道岔/轨道区段查看属性与物联数据\n" +
                "4. 右键旋转 / 滚轮缩放 / 中键平移 视角", "开始演示");

            var sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            if (sceneAsset != null) EditorGUIUtility.PingObject(sceneAsset);
        }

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

        static void LoadMaterials()
        {
            M_Ground = Mat("M_Ground", new Color(0.22f, 0.26f, 0.24f), 0f, 0.25f);
            M_Ballast = Mat("M_Ballast", new Color(0.30f, 0.30f, 0.33f), 0f, 0.3f);
            M_Rail = Mat("M_Rail", new Color(0.75f, 0.77f, 0.80f), 0.9f, 0.8f);
            M_Platform = Mat("M_Platform", new Color(0.55f, 0.56f, 0.58f), 0f, 0.4f);
            M_PlatformEdge = Mat("M_PlatformEdge", new Color(0.92f, 0.92f, 0.90f), 0f, 0.5f);
            M_Station = Mat("M_Station", new Color(0.82f, 0.78f, 0.70f), 0f, 0.4f);
            M_Roof = Mat("M_Roof", new Color(0.25f, 0.35f, 0.45f), 0.2f, 0.6f);
            M_Pole = Mat("M_Pole", new Color(0.26f, 0.26f, 0.29f), 0.6f, 0.5f);
            M_SignalBox = Mat("M_SignalBox", new Color(0.07f, 0.07f, 0.09f), 0.3f, 0.6f);
            M_TrainBody = Mat("M_TrainBody", new Color(0.92f, 0.93f, 0.95f), 0.3f, 0.75f);
            M_TrainStripe = Mat("M_TrainStripe", new Color(0.10f, 0.35f, 0.75f), 0.3f, 0.7f);
            M_TrainWindow = Mat("M_TrainWindow", new Color(0.05f, 0.08f, 0.12f), 0.4f, 0.9f);
            M_TrainBogie = Mat("M_TrainBogie", new Color(0.14f, 0.14f, 0.16f), 0.5f, 0.4f);

            // 复兴号 CR400AF「红神龙」：中国红腰线/飘带、透明前挡、前照灯、车顶灰、驾驶室
            M_FuxingRed = Mat("M_FuxingRed", new Color(0.72f, 0.08f, 0.10f), 0.35f, 0.7f);
            M_FuxingGlass = Mat("M_FuxingGlass", new Color(0.07f, 0.10f, 0.14f, 0.45f), 0.55f, 0.95f);
            SetupTransparent(M_FuxingGlass);
            M_Headlight = Mat("M_Headlight", new Color(0.95f, 0.95f, 0.92f), 0f, 0.8f, new Color(3.5f, 3.5f, 3.2f));
            M_TrainRoof = Mat("M_TrainRoof", new Color(0.45f, 0.47f, 0.50f), 0.3f, 0.5f);
            M_CabConsole = Mat("M_CabConsole", new Color(0.10f, 0.11f, 0.14f), 0.2f, 0.4f);
            M_CabScreen = Mat("M_CabScreen", new Color(0.02f, 0.10f, 0.12f), 0f, 0.6f, new Color(0.1f, 1.6f, 1.8f));

            // 高铁站：Y形柱/竖梃白、玻璃幕墙（透明）、黄色盲道、长椅木面
            M_CanopyWhite = Mat("M_CanopyWhite", new Color(0.88f, 0.89f, 0.91f), 0.3f, 0.6f);
            M_GlassCurtain = Mat("M_GlassCurtain", new Color(0.30f, 0.50f, 0.56f, 0.35f), 0.4f, 0.9f);
            SetupTransparent(M_GlassCurtain);
            M_TactileYellow = Mat("M_TactileYellow", new Color(0.85f, 0.65f, 0.10f), 0f, 0.4f);
            M_BenchWood = Mat("M_BenchWood", new Color(0.42f, 0.28f, 0.16f), 0f, 0.35f);

            LampRedOn = Mat("M_LampRedOn", new Color(0.5f, 0.05f, 0.05f), 0f, 0.6f, new Color(4f, 0.1f, 0.1f));
            LampRedOff = Mat("M_LampRedOff", new Color(0.16f, 0.05f, 0.05f), 0f, 0.5f);
            LampYellowOn = Mat("M_LampYellowOn", new Color(0.5f, 0.4f, 0.05f), 0f, 0.6f, new Color(4f, 3.2f, 0.1f));
            LampYellowOff = Mat("M_LampYellowOff", new Color(0.16f, 0.13f, 0.05f), 0f, 0.5f);
            LampGreenOn = Mat("M_LampGreenOn", new Color(0.05f, 0.5f, 0.1f), 0f, 0.6f, new Color(0.1f, 4f, 0.6f));
            LampGreenOff = Mat("M_LampGreenOff", new Color(0.05f, 0.16f, 0.07f), 0f, 0.5f);

            BeltFree = Mat("M_BeltFree", new Color(0.16f, 0.16f, 0.18f), 0f, 0.4f);
            BeltLocked = Mat("M_BeltLocked", new Color(0.8f, 0.8f, 0.8f), 0f, 0.6f, new Color(1.6f, 1.6f, 1.6f));
            BeltOccupied = Mat("M_BeltOccupied", new Color(0.6f, 0.05f, 0.05f), 0f, 0.6f, new Color(3f, 0.1f, 0.1f));
            M_Highlight = Mat("M_Highlight", new Color(0.0f, 0.5f, 0.6f), 0f, 0.6f, new Color(0.0f, 2.5f, 3f));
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

        /// <summary>把 URP/Lit 材质设为透明（前挡风玻璃用）</summary>
        static void SetupTransparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
        }

        // ================= 环境 =================

        static void BuildEnvironment()
        {
            Cube("Ground", new Vector3(0f, -0.5f, -5f), new Vector3(270f, 1f, 70f), M_Ground, null);

            const string hdrPath = "Assets/Art/Skybox/sky.hdr";
            var hdr = AssetDatabase.LoadAssetAtPath<Texture2D>(hdrPath);
            if (hdr != null)
            {
                var sky = Mat("M_Skybox", Color.white);
                sky.shader = Shader.Find("Skybox/Panoramic");
                sky.SetTexture("_MainTex", hdr);
                sky.SetFloat("_Mapping", 1f);   // Latitude/Longitude
                sky.SetFloat("_ImageType", 0f); // 360°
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

        static Vector3 V(float x, float z) => new Vector3(x, 0f, z);
    }
}
