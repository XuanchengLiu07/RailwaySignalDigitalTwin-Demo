using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;

namespace RailTwin.EditorTools
{
    /// <summary>
    /// 共享复兴号 CR400AF「红神龙」程序建模器（站场主列车 / 北侧演示区 / Basic教学场景 三处共用）。
    /// 约定：根节点 = 车头前端（鼻尖），车身沿局部 -Z 延伸，前部朝局部 +Z；
    /// 需要朝 +X 运行时由调用方给根节点加 rotation (0,90,0)。
    /// 根节点即车头前端 → 联动停车语义精确（车头正好停在安全余量前，不冒进信号机）。
    /// 材质与 DemoBuilder 同名资产幂等复用（Assets/Art/Materials）。
    /// </summary>
    public static class FuxingTrainBuilder
    {
        const string MatDir = "Assets/Art/Materials";

        static Material M_TrainBody, M_TrainWindow, M_TrainBogie;
        static Material M_FuxingRed, M_FuxingGlass, M_Headlight, M_TrainRoof, M_CabConsole, M_CabScreen;

        /// <summary>
        /// 建造一列复兴号。
        /// </summary>
        /// <param name="name">根节点名称</param>
        /// <param name="middleCars">中间车节数（2=站场3节编组≈34m；1=演示区/Basic 2节编组≈24m）</param>
        /// <param name="cabInterior">是否带驾驶室简化内饰与 CabAnchor（仅站场主列车需要）</param>
        public static GameObject Build(string name, int middleCars, bool cabInterior)
        {
            EnsureMaterials();

            var go = new GameObject(name);
            var t = go.transform;

            BuildHeadCar(t);

            for (int i = 0; i < middleCars; i++)
            {
                // 车间风挡
                Part($"Gangway{i + 1}", new Vector3(0f, 2.2f, -13.2f - i * 10.5f),
                    new Vector3(2.3f, 2.2f, 0.5f), M_TrainBogie, t);
                // 中间车（末节带受电弓）
                BuildMiddleCar(t, $"Car{i + 1}", -18.45f - i * 10.5f, i == middleCars - 1);
            }

            // 车尾端盖 + 红色饰带
            float tailZ = -18.45f - (middleCars - 1) * 10.5f - 5f;
            Part("TailCap", new Vector3(0f, 2.2f, tailZ - 0.15f), new Vector3(2.9f, 2.5f, 0.4f), M_TrainBody, t);
            Part("TailStripe", new Vector3(0f, 2.42f, tailZ - 0.38f), new Vector3(2.5f, 0.26f, 0.06f), M_FuxingRed, t);

            if (cabInterior)
            {
                // 驾驶室简化内饰（操纵台 + 显示屏）：布置在前鼻顶面(2.7)之上、
                // 距司机眼位约1m处——过近会撑满画面，低于鼻顶会被实心块遮住
                Part("CabConsole", new Vector3(0f, 2.67f, -1.75f), new Vector3(2.4f, 0.22f, 0.4f), M_CabConsole, t);
                Part("CabScreen", new Vector3(0f, 2.86f, -1.55f), new Vector3(1.4f, 0.18f, 0.05f), M_CabScreen, t, -15f);

                // 驾驶室相机锚点（司机位，略偏右侧；眼位3.0：鼻顶2.7之上、斜额底3.17之下、
                // 前挡玻璃之后；自带5°俯角使视线落在前方轨面）
                var anchor = new GameObject("CabAnchor");
                anchor.transform.SetParent(t, false);
                anchor.transform.localPosition = new Vector3(0.55f, 3.0f, -2.7f);
                anchor.transform.localRotation = Quaternion.Euler(5f, 0f, 0f);
            }

            foreach (var c in go.GetComponentsInChildren<Collider>())
                Object.DestroyImmediate(c);
            return go;
        }

        // ================= 头车（流线车头，鼻尖 z=0，车身沿 -Z） =================

        static void BuildHeadCar(Transform t)
        {
            // 主车体 z -3.75 ~ -12.95
            Part("HeadBody", new Vector3(0f, 2.2f, -8.35f), new Vector3(3f, 2.6f, 9.2f), M_TrainBody, t);
            Part("HeadSkirt", new Vector3(0f, 1.05f, -8.35f), new Vector3(2.9f, 0.5f, 9.0f), M_TrainBogie, t);
            Part("HeadRoof", new Vector3(0f, 3.6f, -8.35f), new Vector3(2.8f, 0.22f, 9.0f), M_TrainRoof, t);
            // 黑色车窗带 + 红色腰线（AF红神龙标志）
            Part("HeadWinL", new Vector3(-1.52f, 2.95f, -8.35f), new Vector3(0.05f, 0.7f, 8.4f), M_TrainWindow, t);
            Part("HeadWinR", new Vector3(1.52f, 2.95f, -8.35f), new Vector3(0.05f, 0.7f, 8.4f), M_TrainWindow, t);
            Part("HeadStripeL", new Vector3(-1.53f, 2.42f, -8.35f), new Vector3(0.05f, 0.26f, 9.0f), M_FuxingRed, t);
            Part("HeadStripeR", new Vector3(1.53f, 2.42f, -8.35f), new Vector3(0.05f, 0.26f, 9.0f), M_FuxingRed, t);
            // 司机室侧门
            Part("CabDoorL", new Vector3(-1.52f, 2.1f, -11.75f), new Vector3(0.04f, 1.9f, 1.0f), M_TrainRoof, t);
            Part("CabDoorR", new Vector3(1.52f, 2.1f, -11.75f), new Vector3(0.04f, 1.9f, 1.0f), M_TrainRoof, t);

            // 流线车头：三级递减前鼻（鼻尖 z=0）
            Part("NoseLow1", new Vector3(0f, 1.9f, -2.75f), new Vector3(2.85f, 1.6f, 2.2f), M_TrainBody, t);
            Part("NoseLow2", new Vector3(0f, 1.7f, -1.4f), new Vector3(2.5f, 1.2f, 1.5f), M_TrainBody, t);
            Part("NoseTip", new Vector3(0f, 1.55f, -0.45f), new Vector3(2.1f, 0.9f, 0.9f), M_TrainBody, t);
            // 斜额（车顶坡度）与前挡风玻璃（透明深色）
            Part("ForeHead", new Vector3(0f, 3.32f, -3.0f), new Vector3(2.75f, 0.3f, 1.7f), M_TrainBody, t, 24f);
            Part("Windshield", new Vector3(0f, 2.72f, -1.9f), new Vector3(2.4f, 0.06f, 1.2f), M_FuxingGlass, t, 40f);
            Part("GlassFrameL", new Vector3(-1.17f, 2.72f, -1.9f), new Vector3(0.14f, 0.1f, 1.24f), M_TrainWindow, t, 40f);
            Part("GlassFrameR", new Vector3(1.17f, 2.72f, -1.9f), new Vector3(0.14f, 0.1f, 1.24f), M_TrainWindow, t, 40f);
            // 红色龙须飘带（前鼻两侧上扬红条）
            Part("WhiskerL", new Vector3(-1.31f, 2.35f, -2.4f), new Vector3(0.06f, 0.22f, 2.3f), M_FuxingRed, t, 10f);
            Part("WhiskerR", new Vector3(1.31f, 2.35f, -2.4f), new Vector3(0.06f, 0.22f, 2.3f), M_FuxingRed, t, 10f);
            // 前照灯 + 车头红色饰带
            Part("HeadlightL", new Vector3(-0.75f, 1.95f, -0.03f), new Vector3(0.5f, 0.22f, 0.12f), M_Headlight, t);
            Part("HeadlightR", new Vector3(0.75f, 1.95f, -0.03f), new Vector3(0.5f, 0.22f, 0.12f), M_Headlight, t);
            Part("NoseBand", new Vector3(0f, 1.32f, -0.05f), new Vector3(1.9f, 0.18f, 0.1f), M_FuxingRed, t);

            Bogie(t, "HeadBogie1", -11.45f);
            Bogie(t, "HeadBogie2", -5.45f);
        }

        // ================= 中间车 =================

        static void BuildMiddleCar(Transform t, string p, float zc, bool pantograph)
        {
            Part(p + "Body", new Vector3(0f, 2.2f, zc), new Vector3(3f, 2.6f, 10f), M_TrainBody, t);
            Part(p + "Skirt", new Vector3(0f, 1.05f, zc), new Vector3(2.9f, 0.5f, 9.8f), M_TrainBogie, t);
            Part(p + "Roof", new Vector3(0f, 3.6f, zc), new Vector3(2.8f, 0.22f, 9.6f), M_TrainRoof, t);
            Part(p + "WinL", new Vector3(-1.52f, 2.95f, zc), new Vector3(0.05f, 0.7f, 9.2f), M_TrainWindow, t);
            Part(p + "WinR", new Vector3(1.52f, 2.95f, zc), new Vector3(0.05f, 0.7f, 9.2f), M_TrainWindow, t);
            Part(p + "StripeL", new Vector3(-1.53f, 2.42f, zc), new Vector3(0.05f, 0.26f, 9.6f), M_FuxingRed, t);
            Part(p + "StripeR", new Vector3(1.53f, 2.42f, zc), new Vector3(0.05f, 0.26f, 9.6f), M_FuxingRed, t);
            // 空调机组
            Part(p + "AC1", new Vector3(0f, 3.8f, zc - 2.5f), new Vector3(1.6f, 0.25f, 2f), M_TrainRoof, t);
            Part(p + "AC2", new Vector3(0f, 3.8f, zc + 2.5f), new Vector3(1.6f, 0.25f, 2f), M_TrainRoof, t);
            // 客室车门（两端两侧）
            Part(p + "DoorL1", new Vector3(-1.52f, 2.1f, zc - 3.6f), new Vector3(0.04f, 1.9f, 0.9f), M_TrainRoof, t);
            Part(p + "DoorL2", new Vector3(-1.52f, 2.1f, zc + 3.6f), new Vector3(0.04f, 1.9f, 0.9f), M_TrainRoof, t);
            Part(p + "DoorR1", new Vector3(1.52f, 2.1f, zc - 3.6f), new Vector3(0.04f, 1.9f, 0.9f), M_TrainRoof, t);
            Part(p + "DoorR2", new Vector3(1.52f, 2.1f, zc + 3.6f), new Vector3(0.04f, 1.9f, 0.9f), M_TrainRoof, t);

            Bogie(t, p + "Bogie1", zc - 3.4f);
            Bogie(t, p + "Bogie2", zc + 3.4f);

            if (pantograph)
            {
                // 受电弓（底座 + 双臂 + 碳滑条）
                Part("PantoBase", new Vector3(0f, 3.75f, zc), new Vector3(1.8f, 0.12f, 1.2f), M_TrainBogie, t);
                Part("PantoArmL", new Vector3(-0.5f, 4.15f, zc), new Vector3(0.08f, 0.85f, 0.08f), M_TrainBogie, t, 30f);
                Part("PantoArmR", new Vector3(0.5f, 4.15f, zc), new Vector3(0.08f, 0.85f, 0.08f), M_TrainBogie, t, -30f);
                Part("PantoBar", new Vector3(0f, 4.55f, zc), new Vector3(1.7f, 0.06f, 0.35f), M_TrainBogie, t);
            }
        }

        // ================= 装配辅助 =================

        /// <summary>转向架：构架箱体 + 两轴轮对</summary>
        static void Bogie(Transform t, string name, float z)
        {
            Part(name, new Vector3(0f, 0.72f, z), new Vector3(2.4f, 0.8f, 2.2f), M_TrainBogie, t);
            WheelPair(t, name + "_W1", z - 0.65f);
            WheelPair(t, name + "_W2", z + 0.65f);
        }

        /// <summary>轮对：车轴沿X的圆柱</summary>
        static void WheelPair(Transform t, string name, float z)
        {
            var w = Cylinder(name, new Vector3(0f, 0.45f, z), new Vector3(0.8f, 0.75f, 0.8f), M_TrainBogie, t);
            w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        /// <summary>在列车局部坐标系装配立方体；pitch 为绕X轴倾角（斜额/前挡/飘带等楔形件）</summary>
        static GameObject Part(string name, Vector3 localPos, Vector3 size, Material mat, Transform parent, float pitch = 0f)
        {
            var go = Cube(name, localPos, size, mat, parent);
            go.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            return go;
        }

        static GameObject Cube(string name, Vector3 localPos, Vector3 size, Material mat, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        static GameObject Cylinder(string name, Vector3 localPos, Vector3 size, Material mat, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        // ================= 材质（与 DemoBuilder 同名资产幂等复用） =================

        static void EnsureMaterials()
        {
            if (M_TrainBody != null) return;
            M_TrainBody = Mat("M_TrainBody", new Color(0.92f, 0.93f, 0.95f), 0.3f, 0.75f);
            M_TrainWindow = Mat("M_TrainWindow", new Color(0.05f, 0.08f, 0.12f), 0.4f, 0.9f);
            M_TrainBogie = Mat("M_TrainBogie", new Color(0.14f, 0.14f, 0.16f), 0.5f, 0.4f);
            M_FuxingRed = Mat("M_FuxingRed", new Color(0.72f, 0.08f, 0.10f), 0.35f, 0.7f);
            M_FuxingGlass = Mat("M_FuxingGlass", new Color(0.07f, 0.10f, 0.14f, 0.45f), 0.55f, 0.95f);
            SetupTransparent(M_FuxingGlass);
            M_Headlight = Mat("M_Headlight", new Color(0.95f, 0.95f, 0.92f), 0f, 0.8f, new Color(3.5f, 3.5f, 3.2f));
            M_TrainRoof = Mat("M_TrainRoof", new Color(0.45f, 0.47f, 0.50f), 0.3f, 0.5f);
            M_CabConsole = Mat("M_CabConsole", new Color(0.10f, 0.11f, 0.14f), 0.2f, 0.4f);
            M_CabScreen = Mat("M_CabScreen", new Color(0.02f, 0.10f, 0.12f), 0f, 0.6f, new Color(0.1f, 1.6f, 1.8f));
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
    }
}
