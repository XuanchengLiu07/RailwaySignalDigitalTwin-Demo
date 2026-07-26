using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace RailTwin.EditorTools
{
    /// <summary>
    /// 一键搭建「路网场景」（Network.unity）：
    /// 按 LineNetworkData 二维坐标+折线路径生成带弯道的线网（道床+双钢轨）、
    /// 4 站站场与城市地物、列车池、NetworkRunner，以及 2D 调度相机（DispatcherMap）。
    /// 菜单：Tools → 轨道交通数字孪生 → 一键搭建路网场景
    /// </summary>
    public static class NetworkSceneBuilder
    {
        const string ScenePath = "Assets/Scenes/Network.unity";
        const string MatDir = "Assets/Art/Materials";

        static Material M_Ground, M_Ballast, M_Rail, M_Platform, M_PlatformEdge, M_CanopyWhite, M_Pole, M_SignalBox;
        static Material LampRedOn, LampRedOff, LampYellowOff, LampGreenOff;

        [MenuItem("Tools/轨道交通数字孪生/一键搭建路网场景")]
        public static void Build()
        {
            var net = LineNetworkLoader.Load();
            var problems = LineNetworkLoader.Validate(net);
            if (problems.Count > 0)
            {
                EditorUtility.DisplayDialog("路网数据错误", string.Join("\n", problems), "确定");
                return;
            }

            LoadMaterials();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildEnvironment(net);
            var trackRoot = new GameObject("Tracks").transform;
            var signalRoot = new GameObject("Signals").transform;
            var stationRoot = new GameObject("Stations").transform;

            // 按折线路径铺轨道（下行/上行各一条，带弯道）
            CreateTrackFromPath(trackRoot, net.downPath);
            CreateTrackFromPath(trackRoot, net.upPath);

            // 4 站站场 + 城市地物
            foreach (var st in net.stations)
                BuildStation(stationRoot, signalRoot, st);
            BuildCityScape(net);

            // 列车池（3列，对应3条交路）
            var trainRoot = new GameObject("Trains").transform;
            var trains = new List<NetworkTrain>();
            for (int i = 0; i < 3; i++)
            {
                var go = FuxingTrainBuilder.Build($"NetTrain_{i + 1}", 2, false);
                go.transform.SetParent(trainRoot, false);
                var nt = go.AddComponent<NetworkTrain>();
                go.SetActive(false);
                trains.Add(nt);
            }

            // 管理器
            var sys = new GameObject("NetworkSystem");
            sys.AddComponent<DeviceManager>();
            var runner = sys.AddComponent<NetworkRunner>();
            runner.trains = trains;

            // 2D 调度视图（高德风俯视图，主视图）
            var mapGo = new GameObject("DispatcherMap");
            var map = mapGo.AddComponent<DispatcherMap>();
            map.runner = runner;

            BuildCameraAndLight(net);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("搭建完成",
                $"路网场景搭建完成！\n{net.lineName}\n{net.stations.Count}站/{net.blocks.Count}区间/{net.timetable.Count}条交路\n\n按 Play 自动运行。\nM 键切换 2D调度图 / 3D跟线视角。", "确定");
        }

        static void LoadMaterials()
        {
            M_Ground = LoadMat("M_Ground", new Color(0.22f, 0.26f, 0.24f));
            M_Ballast = LoadMat("M_Ballast", new Color(0.30f, 0.30f, 0.33f));
            M_Rail = LoadMat("M_Rail", new Color(0.75f, 0.77f, 0.80f));
            M_Platform = LoadMat("M_Platform", new Color(0.55f, 0.56f, 0.58f));
            M_PlatformEdge = LoadMat("M_PlatformEdge", new Color(0.92f, 0.92f, 0.90f));
            M_CanopyWhite = LoadMat("M_CanopyWhite", new Color(0.88f, 0.89f, 0.91f));
            M_Pole = LoadMat("M_Pole", new Color(0.26f, 0.26f, 0.29f));
            M_SignalBox = LoadMat("M_SignalBox", new Color(0.07f, 0.07f, 0.09f));
            LampRedOn = LoadMat("M_LampRedOn", Color.red);
            LampRedOff = LoadMat("M_LampRedOff", Color.gray);
            LampYellowOff = LoadMat("M_LampYellowOff", Color.gray);
            LampGreenOff = LoadMat("M_LampGreenOff", Color.gray);
        }

        static Material LoadMat(string name, Color fallback)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{name}.mat");
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.SetColor("_BaseColor", fallback);
                AssetDatabase.CreateAsset(m, $"{MatDir}/{name}.mat");
            }
            return m;
        }

        /// <summary>计算线网包围盒（相机/地面用）</summary>
        static void NetBounds(LineNetworkData net, out Vector3 center, out Vector2 size)
        {
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            void Eat(List<Vec2XZ> path)
            {
                if (path == null) return;
                foreach (var p in path)
                {
                    if (p.x < minX) minX = p.x; if (p.x > maxX) maxX = p.x;
                    if (p.z < minZ) minZ = p.z; if (p.z > maxZ) maxZ = p.z;
                }
            }
            Eat(net.downPath); Eat(net.upPath);
            foreach (var s in net.stations)
            {
                var v = NetworkRunner.StationPos(s);
                if (v.x < minX) minX = v.x; if (v.x > maxX) maxX = v.x;
                if (v.z < minZ) minZ = v.z; if (v.z > maxZ) maxZ = v.z;
            }
            center = new Vector3((minX + maxX) * 0.5f, 0f, (minZ + maxZ) * 0.5f);
            size = new Vector2(maxX - minX, maxZ - minZ);
        }

        static void BuildEnvironment(LineNetworkData net)
        {
            NetBounds(net, out var center, out var size);
            Cube("Ground", new Vector3(center.x, -0.5f, center.z), new Vector3(size.x + 300f, 1f, size.y + 300f), M_Ground, null);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.70f, 0.76f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.52f, 0.54f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.30f, 0.28f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.55f, 0.62f, 0.70f);
            RenderSettings.fogStartDistance = 500f;
            RenderSettings.fogEndDistance = 2200f;
        }

        /// <summary>按折线路径铺轨道（每段=道床+双钢轨，带弯道）</summary>
        static void CreateTrackFromPath(Transform parent, List<Vec2XZ> path)
        {
            if (path == null || path.Count < 2) return;
            for (int i = 0; i < path.Count - 1; i++)
            {
                var a = new Vector3(path[i].x, 0f, path[i].z);
                var b = new Vector3(path[i + 1].x, 0f, path[i + 1].z);
                CreateRailSegment(parent, a, b);
            }
        }

        static void CreateRailSegment(Transform parent, Vector3 from, Vector3 to)
        {
            float len = Vector3.Distance(from, to);
            if (len < 0.1f) return;
            Vector3 mid = (from + to) * 0.5f;
            float ang = Mathf.Atan2(-(to.z - from.z), to.x - from.x) * Mathf.Rad2Deg;
            var rot = Quaternion.Euler(0f, ang, 0f);
            Vector3 perp = rot * Vector3.forward;

            var go = new GameObject("Rail");
            go.transform.SetParent(parent, false);
            go.transform.position = mid;
            go.transform.rotation = rot;

            var ballast = Cube("Ballast", mid + Vector3.up * 0.075f, new Vector3(len, 0.15f, 3.0f), M_Ballast, go.transform);
            ballast.transform.rotation = rot;
            Object.DestroyImmediate(ballast.GetComponent<Collider>());
            var r1 = Cube("RailL", mid + perp * 0.75f + Vector3.up * 0.24f, new Vector3(len, 0.18f, 0.12f), M_Rail, go.transform);
            r1.transform.rotation = rot;
            Object.DestroyImmediate(r1.GetComponent<Collider>());
            var r2 = Cube("RailR", mid - perp * 0.75f + Vector3.up * 0.24f, new Vector3(len, 0.18f, 0.12f), M_Rail, go.transform);
            r2.transform.rotation = rot;
            Object.DestroyImmediate(r2.GetComponent<Collider>());
        }

        static void BuildStation(Transform stationRoot, Transform signalRoot, StationNode st)
        {
            Vector3 c = NetworkRunner.StationPos(st);
            var sRoot = new GameObject($"Station_{st.stationId}").transform;
            sRoot.SetParent(stationRoot, false);
            sRoot.position = c;

            // 站台（沿线路切线方向，简化为沿X轴）
            CreatePlatform(sRoot, new Vector3(c.x, 0.625f, c.z + 6f), st.stationName + " 1站台");
            CreatePlatform(sRoot, new Vector3(c.x, 0.625f, c.z - 14f), st.stationName + " 2站台");
            CreateCanopy(sRoot, new Vector3(c.x, 4.2f, c.z + 6f));
            CreateCanopy(sRoot, new Vector3(c.x, 4.2f, c.z - 14f));

            // 信号机（站中心两侧）
            CreateSignal(signalRoot, $"{st.stationId}_X", st.stationName + " 进站X", c + new Vector3(-52, 0, 2.5f));
            CreateSignal(signalRoot, $"{st.stationId}_S", st.stationName + " 出站S", c + new Vector3(52, 0, 2.5f));

            // 站名牌
            var board = Cube("NameBoard", c + new Vector3(0, 6.5f, 6f), new Vector3(10f, 1.4f, 0.3f), M_CanopyWhite, sRoot);
            Object.DestroyImmediate(board.GetComponent<Collider>());
        }

        static void CreatePlatform(Transform parent, Vector3 pos, string name)
        {
            var go = Cube(name, pos, new Vector3(120f, 1.25f, 4f), M_Platform, parent);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var edge = Cube("Edge", pos + new Vector3(0, 0.63f, pos.z > 0 ? -1.9f : 1.9f), new Vector3(120f, 0.04f, 0.3f), M_PlatformEdge, parent);
            Object.DestroyImmediate(edge.GetComponent<Collider>());
        }

        static void CreateCanopy(Transform parent, Vector3 pos)
        {
            var roof = Cube("Canopy", pos, new Vector3(100f, 0.15f, 5f), M_CanopyWhite, parent);
            Object.DestroyImmediate(roof.GetComponent<Collider>());
            for (int i = -2; i <= 2; i++)
            {
                var col = Cylinder("Col", pos + new Vector3(i * 22f, -2f, 0), new Vector3(0.3f, 2f, 0.3f), M_CanopyWhite, parent);
                Object.DestroyImmediate(col.GetComponent<Collider>());
            }
        }

        static void CreateSignal(Transform parent, string id, string name, Vector3 pos, float rotY = 270f)
        {
            var go = new GameObject($"Signal_{id}");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, rotY, 0);

            var pole = Cylinder("Pole", pos + Vector3.up * 3f, new Vector3(0.18f, 2.75f, 0.18f), M_Pole, go.transform);
            Object.DestroyImmediate(pole.GetComponent<Collider>());
            var box = Cube("Box", pos + Vector3.up * 5.6f, new Vector3(0.9f, 1.5f, 0.5f), M_SignalBox, go.transform);
            Object.DestroyImmediate(box.GetComponent<Collider>());

            Vector3 off = go.transform.rotation * (Vector3.forward * 0.3f);
            var lampR = Sphere("LampR", pos + new Vector3(0, 5.25f, 0) + off, 0.36f, LampRedOn, go.transform);
            var lampY = Sphere("LampY", pos + new Vector3(0, 5.6f, 0) + off, 0.36f, LampYellowOff, go.transform);
            var lampG = Sphere("LampG", pos + new Vector3(0, 5.95f, 0) + off, 0.36f, LampGreenOff, go.transform);
            foreach (var l in new[] { lampR, lampY, lampG }) Object.DestroyImmediate(l.GetComponent<Collider>());

            var sig = go.AddComponent<SignalLight>();
            sig.deviceId = id;
            sig.deviceName = name;
            sig.lamps = new[] { lampR.GetComponent<Renderer>(), lampY.GetComponent<Renderer>(), lampG.GetComponent<Renderer>() };
            sig.aspect = SignalAspect.Red;
        }

        /// <summary>沿线城市建筑群与地物：按4站分布铺开，区间点缀树木厂房</summary>
        static void BuildCityScape(LineNetworkData net)
        {
            var root = new GameObject("City").transform;
            var rng = new System.Random(20260726);

            Material M_BuildA = LoadMat("M_BuildA", new Color(0.62f, 0.65f, 0.70f));
            Material M_BuildB = LoadMat("M_BuildB", new Color(0.55f, 0.58f, 0.64f));
            Material M_BuildC = LoadMat("M_BuildC", new Color(0.70f, 0.68f, 0.62f));
            Material M_Tree = LoadMat("M_Tree", new Color(0.25f, 0.45f, 0.28f));
            Material M_Road = LoadMat("M_Road", new Color(0.35f, 0.35f, 0.37f));
            var mats = new[] { M_BuildA, M_BuildB, M_BuildC };

            foreach (var st in net.stations)
            {
                Vector3 c = NetworkRunner.StationPos(st);
                for (int i = 0; i < 16; i++)
                {
                    float bx = c.x + Range(rng, -100f, 100f);
                    float bz = c.z + (rng.Next(2) == 0 ? Range(rng, 18f, 52f) : Range(rng, -58f, -26f));
                    float h = Range(rng, 6f, 28f);
                    var b = Cube("B", new Vector3(bx, h * 0.5f, bz),
                        new Vector3(Range(rng, 6f, 15f), h, Range(rng, 6f, 15f)), mats[rng.Next(3)], root);
                    Object.DestroyImmediate(b.GetComponent<Collider>());
                }
                var road = Cube("Road", new Vector3(c.x, 0.02f, c.z + 16f), new Vector3(150f, 0.04f, 5f), M_Road, root);
                Object.DestroyImmediate(road.GetComponent<Collider>());
            }

            // 区间树木/厂房沿路径分布
            foreach (var path in new[] { net.downPath, net.upPath })
            {
                if (path == null) continue;
                for (int i = 0; i < path.Count - 1; i++)
                {
                    var a = path[i]; var b = path[i + 1];
                    int trees = (int)(Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z)) / 30f);
                    for (int k = 0; k < trees; k++)
                    {
                        float t = k / (float)trees;
                        float tx = Mathf.Lerp(a.x, b.x, t) + Range(rng, -8f, 8f);
                        float tz = Mathf.Lerp(a.z, b.z, t) + (rng.Next(2) == 0 ? Range(rng, 10f, 16f) : Range(rng, -20f, -14f));
                        var tr = Cylinder("Tree", new Vector3(tx, 2f, tz), new Vector3(1.6f, 2f, 1.6f), M_Tree, root);
                        Object.DestroyImmediate(tr.GetComponent<Collider>());
                    }
                }
            }
        }

        static float Range(System.Random r, float min, float max) => min + (float)r.NextDouble() * (max - min);

        static void BuildCameraAndLight(LineNetworkData net)
        {
            // 3D 跟线相机（第三视角，斜俯视）
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.62f, 0.70f);
            cam.farClipPlane = 4000f;
            camGo.AddComponent<AudioListener>();
            NetBounds(net, out var center, out var size);
            float dist = Mathf.Max(size.x, size.y) * 0.55f + 150f;
            camGo.transform.SetPositionAndRotation(
                center + new Vector3(0, dist * 0.85f, -dist * 0.7f), Quaternion.Euler(50f, 0f, 0f));

            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.96f, 0.88f);
            light.intensity = 1.6f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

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
