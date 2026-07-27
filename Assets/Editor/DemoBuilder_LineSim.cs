using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace RailTwin.EditorTools
{
    /// <summary>
    /// 增量搭建「全线仿真世界」（第七板块 3D 场景）：
    /// 读 Line_JingJin.json，在当前 Demo.unity 中增量生成 LineSimWorld 根节点——
    /// 上下行轨道（站场段跳过复用既有轨道）、沿线地面、接触网支柱、树木田野、
    /// 亦庄/武清/天津三站（天津终点站重点建：双站台+雨棚+站房站名大字）、
    /// 2 列 CR400AF 复兴号（挂 LineSimDriver，初始隐藏）。
    /// 幂等重建：重跑仅删除 LineSimWorld 自身再建，既有物体零触碰。
    /// </summary>
    public static partial class DemoBuilder
    {
        const string LineSimRootName = "LineSimWorld";

        [MenuItem("Tools/轨道交通数字孪生/搭建全线仿真世界（增量）")]
        public static void BuildLineSimWorld()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                // 批处理模式无交互：自动打开目标场景继续搭建；Editor 手动执行则提示
                if (Application.isBatchMode && System.IO.File.Exists(ScenePath))
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                else
                {
                    EditorUtility.DisplayDialog("全线仿真世界", $"请先打开 {ScenePath} 再执行增量搭建", "OK");
                    return;
                }
            }

            // 幂等：删除所有旧的 LineSimWorld（含未激活的，GameObject.Find 找不到未激活对象）
            // 先收集再销毁，避免遍历时访问已销毁对象
            var toDelete = new System.Collections.Generic.List<GameObject>();
            var allRoots = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var tr in allRoots)
                if (tr != null && tr.name == LineSimRootName && tr.parent == null)
                    toDelete.Add(tr.gameObject);
            foreach (var go in toDelete)
                Object.DestroyImmediate(go);

            LineNetworkData net;
            try { net = LineNetworkLoader.Load(); }
            catch (System.Exception e)
            {
                EditorUtility.DisplayDialog("全线仿真世界", "路网数据加载失败：" + e.Message, "OK");
                return;
            }

            LoadLineSimMaterials();

            var root = new GameObject(LineSimRootName);
            var rt = root.transform;

            BuildLineGround(rt, net);
            BuildLineTrack(rt, net.downPath, "Down");
            BuildLineTrack(rt, net.upPath, "Up");
            BuildCatenary(rt, net);
            BuildLineScenery(rt, net);
            BuildLineStations(rt, net);
            BuildLineTrains(rt, net);

            root.SetActive(false);   // 初始隐藏，第七板块开启时显示

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[搭建] 全线仿真世界已生成（LineSimWorld，初始隐藏）：轨道/地面/接触网/三站/2列复兴号");
        }

        // ================= 第七板块菜单按钮（场景内实打实存在） =================

        const string HsrMenuBtnName = "MenuBtn_HsrSim";

        /// <summary>
        /// 在左侧菜单栏增量搭建「高铁仿真模拟」按钮：克隆 menuButtons 最后一个按钮，
        /// 按既有间距摆到其正下方，文本改为「高铁仿真模拟」，移除 UIButtonBinder
        /// （避免误触 SwitchPanel，点击事件由 HsrSimPanel 运行时绑定）。
        /// 幂等：重跑先删旧按钮再建，既有 5 个按钮零触碰。
        /// </summary>
        [MenuItem("Tools/轨道交通数字孪生/搭建第七板块菜单按钮（增量）")]
        public static void BuildHsrSimMenuButton()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                EditorUtility.DisplayDialog("第七板块菜单按钮", $"请先打开 {ScenePath} 再执行增量搭建", "OK");
                return;
            }

            var pm = Object.FindFirstObjectByType<PanelManager>();
            if (pm == null || pm.menuButtons == null || pm.menuButtons.Length == 0)
            {
                EditorUtility.DisplayDialog("第七板块菜单按钮", "找不到 PanelManager 或 menuButtons", "OK");
                return;
            }

            var parent = pm.menuButtons[0].transform.parent;

            // 幂等：删除旧按钮
            var oldTr = parent.Find(HsrMenuBtnName);
            if (oldTr != null) Object.DestroyImmediate(oldTr.gameObject);

            // 间距 = 第1个与第2个按钮的 y 差（手工锚定等距摆位）
            var btns = pm.menuButtons;
            float spacing = 74f;
            if (btns.Length >= 2 && btns[0] != null && btns[1] != null)
            {
                var r0 = btns[0].transform as RectTransform;
                var r1 = btns[1].transform as RectTransform;
                if (r0 != null && r1 != null)
                    spacing = r0.anchoredPosition.y - r1.anchoredPosition.y;
            }

            var last = btns[btns.Length - 1];
            var lastRt = last.transform as RectTransform;

            // 克隆最后一个按钮，摆到其正下方一个间距处
            var go = Object.Instantiate(last.gameObject, parent);
            go.name = HsrMenuBtnName;
            go.transform.SetAsLastSibling();
            var rt = go.transform as RectTransform;
            rt.anchoredPosition = new Vector2(lastRt.anchoredPosition.x, lastRt.anchoredPosition.y - spacing);

            // 移除 UIButtonBinder（克隆自既有按钮会带 panelIndex=4，点击会误切第五板块）
            var binder = go.GetComponent<UIButtonBinder>();
            if (binder != null) Object.DestroyImmediate(binder);

            // 清掉持久化点击监听（克隆会带原按钮的，虽然本项目是运行时绑定，保险起见清空）
            var btn = go.GetComponent<UnityEngine.UI.Button>();
            btn.onClick.RemoveAllListeners();

            // 改文本
            var txt = go.GetComponentInChildren<UnityEngine.UI.Text>();
            if (txt != null) txt.text = "高铁仿真模拟";

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[搭建] 第七板块菜单按钮已生成：{HsrMenuBtnName}（菜单栏第 6 位，y={rt.anchoredPosition.y:F0}）");
            EditorUtility.DisplayDialog("全线仿真世界", "LineSimWorld 已增量生成并保存（初始隐藏）。\n既有场景物体未触碰。", "OK");
        }

        // ===== 材质 =====
        static Material M_LsRail, M_LsBallast, M_LsSleeper, M_LsGroundA, M_LsGroundB,
            M_LsPlatform, M_LsPlatformEdge, M_LsCanopy, M_LsPillar, M_LsBuilding,
            M_LsGlass, M_LsTree, M_LsTrunk, M_LsCity, M_LsCatenary, M_LsLamp;

        static void LoadLineSimMaterials()
        {
            M_LsRail = Mat("Rail", new Color(0.55f, 0.57f, 0.60f), 0.9f, 0.7f);
            M_LsBallast = Mat("Ballast", new Color(0.35f, 0.34f, 0.33f), 0f, 0.3f);
            M_LsSleeper = Mat("Sleeper", new Color(0.30f, 0.27f, 0.24f), 0f, 0.3f);
            M_LsGroundA = Mat("LsGroundA", new Color(0.32f, 0.45f, 0.26f), 0f, 0.25f);
            M_LsGroundB = Mat("LsGroundB", new Color(0.38f, 0.50f, 0.30f), 0f, 0.25f);
            M_LsPlatform = Mat("Platform", new Color(0.62f, 0.62f, 0.64f), 0f, 0.4f);
            M_LsPlatformEdge = Mat("PlatformEdge", new Color(0.92f, 0.92f, 0.92f), 0f, 0.5f);
            M_LsCanopy = Mat("Canopy", new Color(0.75f, 0.78f, 0.82f), 0.3f, 0.5f);
            M_LsPillar = Mat("Pillar", new Color(0.50f, 0.52f, 0.55f), 0.6f, 0.5f);
            M_LsBuilding = Mat("LsBuilding", new Color(0.70f, 0.72f, 0.76f), 0.1f, 0.5f);
            M_LsGlass = Mat("LsGlass", new Color(0.45f, 0.65f, 0.80f), 0.8f, 0.9f);
            M_LsTree = Mat("Tree", new Color(0.20f, 0.42f, 0.18f), 0f, 0.3f);
            M_LsTrunk = Mat("Trunk", new Color(0.32f, 0.24f, 0.16f), 0f, 0.3f);
            M_LsCity = Mat("City", new Color(0.55f, 0.58f, 0.62f), 0.1f, 0.4f);
            M_LsCatenary = Mat("Catenary", new Color(0.40f, 0.40f, 0.42f), 0.7f, 0.5f);
            M_LsLamp = Mat("LsLamp", new Color(0.95f, 0.93f, 0.88f), 0f, 0.6f);   // 普通白色灯罩，非自发光
        }

        // ===== 地面（田野分块） =====
        static void BuildLineGround(Transform parent, LineNetworkData net)
        {
            var g = new GameObject("Ground").transform;
            g.SetParent(parent, false);
            // 沿线路 x∈[-200,1600] 分块，z∈[-260,260]，深浅绿交替
            float x0 = -200f, x1 = 1600f, z0 = -260f, z1 = 260f;
            int nx = 9, nz = 3;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    float cx = Mathf.Lerp(x0, x1, (i + 0.5f) / nx);
                    float cz = Mathf.Lerp(z0, z1, (j + 0.5f) / nz);
                    float sx = (x1 - x0) / nx, sz = (z1 - z0) / nz;
                    var mat = (i + j) % 2 == 0 ? M_LsGroundA : M_LsGroundB;
                    KillCol(Cube($"G{i}_{j}", new Vector3(cx, -0.06f, cz), new Vector3(sx + 0.5f, 0.1f, sz + 0.5f), mat, g));
                }
        }

        // ===== 轨道（折线按弧长细分采样：上下行双线全程贯通，含站场段） =====
        static void BuildLineTrack(Transform parent, List<Vec2XZ> path, string tag)
        {
            var t = new GameObject("Track_" + tag).transform;
            t.SetParent(parent, false);
            // 折线按弧长细分（每 8m 一段），双线全程贯通（含站场段 x∈[-140,140]），
            // 不再复用联动旧站场股道，避免下行断开/上行重叠/旧信号机撞杆
            const float step = 8f;
            int idx = 0;
            for (int i = 0; i < path.Count - 1; i++)
            {
                var a = new Vector3(path[i].x, 0f, path[i].z);
                var b = new Vector3(path[i + 1].x, 0f, path[i + 1].z);
                float seg = Vector3.Distance(a, b);
                int n = Mathf.Max(1, Mathf.CeilToInt(seg / step));
                for (int k = 0; k < n; k++)
                {
                    var p0 = Vector3.Lerp(a, b, k / (float)n);
                    var p1 = Vector3.Lerp(a, b, (k + 1) / (float)n);
                    CreateRailSeg(t, p0, p1, idx++);
                }
            }
        }

        static void CreateRailSeg(Transform parent, Vector3 from, Vector3 to, int idx)
        {
            float len = Vector3.Distance(from, to);
            if (len < 0.5f) return;
            Vector3 mid = (from + to) * 0.5f;
            float ang = Mathf.Atan2(-(to.z - from.z), to.x - from.x) * Mathf.Rad2Deg;
            var rot = Quaternion.Euler(0f, ang, 0f);
            Vector3 perp = rot * Vector3.forward;

            var go = new GameObject($"Rail{idx}");
            go.transform.SetParent(parent, false);
            go.transform.position = mid;

            var ballast = Cube("Ballast", mid + Vector3.up * 0.075f, new Vector3(len + 0.3f, 0.15f, 3.0f), M_LsBallast, go.transform);
            ballast.transform.rotation = rot;
            var r1 = Cube("RailL", mid + perp * 0.75f + Vector3.up * 0.24f, new Vector3(len + 0.3f, 0.18f, 0.12f), M_LsRail, go.transform);
            r1.transform.rotation = rot;
            var r2 = Cube("RailR", mid - perp * 0.75f + Vector3.up * 0.24f, new Vector3(len + 0.3f, 0.18f, 0.12f), M_LsRail, go.transform);
            r2.transform.rotation = rot;
            // 轨枕
            int sleepers = Mathf.Max(2, Mathf.RoundToInt(len / 1.1f));
            for (int k = 0; k <= sleepers; k++)
            {
                var p = Vector3.Lerp(from, to, k / (float)sleepers) + Vector3.up * 0.12f;
                var s = Cube("Sleeper", p, new Vector3(0.22f, 0.08f, 2.2f), M_LsSleeper, go.transform);
                s.transform.rotation = rot;
            }
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        }

        // ===== 接触网（支柱+横臂，沿双线每 50m） =====
        static void BuildCatenary(Transform parent, LineNetworkData net)
        {
            var c = new GameObject("Catenary").transform;
            c.SetParent(parent, false);
            BuildCatenaryLine(c, net.downPath, "D");
            BuildCatenaryLine(c, net.upPath, "U");
        }

        static void BuildCatenaryLine(Transform parent, List<Vec2XZ> path, string tag)
        {
            // 沿折线按弧长每 50m 布一根支柱，跳过所有车站站台区（|x-站x|<50）避免立杆穿雨棚
            float acc = 0f, next = 25f;
            for (int i = 0; i < path.Count - 1; i++)
            {
                var a = new Vector3(path[i].x, 0f, path[i].z);
                var b = new Vector3(path[i + 1].x, 0f, path[i + 1].z);
                float seg = Vector3.Distance(a, b);
                while (acc + seg >= next)
                {
                    float t = (next - acc) / seg;
                    var p = Vector3.Lerp(a, b, t);
                    if (!NearAnyStation(p.x))
                        CreateCatenaryPole(parent, p, a, b, $"{tag}{Mathf.RoundToInt(next)}");
                    next += 50f;
                }
                acc += seg;
            }
        }

        // 检查 x 是否在任何车站站台区（|x-站x|<50）
        static bool NearAnyStation(float x)
        {
            var net = LineNetworkLoader.Load();
            foreach (var s in net.stations)
                if (Mathf.Abs(x - s.pos.x) < 50f) return true;
            return false;
        }

        static void CreateCatenaryPole(Transform parent, Vector3 pos, Vector3 a, Vector3 b, string name)
        {
            var dir = (b - a).normalized;
            var side = Vector3.Cross(Vector3.up, dir);   // 线路外侧
            var basePos = pos + side * 3.2f;
            var go = new GameObject("Pole" + name);
            go.transform.SetParent(parent, false);
            go.transform.position = basePos;
            // 支柱
            KillCol(Cylinder("Post", basePos + Vector3.up * 3.5f, new Vector3(0.24f, 3.5f, 0.24f), M_LsCatenary, go.transform));
            // 横臂（伸向线路上方）
            var armPos = basePos - side * 1.6f + Vector3.up * 6.6f;
            var arm = Cube("Arm", armPos, new Vector3(0.12f, 0.12f, 3.4f), M_LsCatenary, go.transform);
            arm.transform.rotation = Quaternion.LookRotation(side);
            // 接触线吊弦（简化短柱）
            KillCol(Cylinder("Drop", pos + Vector3.up * 5.8f, new Vector3(0.05f, 0.8f, 0.05f), M_LsCatenary, go.transform));
        }

        // ===== 风景（树木+城市剪影） =====
        static void BuildLineScenery(Transform parent, LineNetworkData net)
        {
            var s = new GameObject("Scenery").transform;
            s.SetParent(parent, false);

            // 沿线树木（伪随机，线路两侧 20-60m）
            var rng = new System.Random(20260727);
            for (int i = 0; i < 110; i++)
            {
                float x = Mathf.Lerp(-180f, 1580f, (float)rng.NextDouble());
                // 沿线路大致 z 向两侧偏移
                float zBase = ApproxLineZ(net, x);
                float side = rng.Next(2) == 0 ? 1f : -1f;
                float z = zBase + side * Mathf.Lerp(18f, 70f, (float)rng.NextDouble());
                CreateTree(s, new Vector3(x, 0f, z), (float)rng.NextDouble());
            }

            // 端部城市剪影（北京端 x<0 与天津端 x>1400 的远处灰块）
            for (int i = 0; i < 8; i++)
            {
                float h = Mathf.Lerp(15f, 45f, (float)rng.NextDouble());
                KillCol(Cube($"CityB{i}", new Vector3(-260f - i * 30f, h * 0.5f, -120f + i * 25f),
                    new Vector3(22f, h, 20f), M_LsCity, s));
                float h2 = Mathf.Lerp(15f, 50f, (float)rng.NextDouble());
                KillCol(Cube($"CityT{i}", new Vector3(1660f + i * 28f, h2 * 0.5f, 100f - i * 22f),
                    new Vector3(24f, h2, 22f), M_LsCity, s));
            }
        }

        // 粗略估计某 x 处线路 z（取下行线最近点）
        static float ApproxLineZ(LineNetworkData net, float x)
        {
            float bestZ = 0f, bestD = float.MaxValue;
            foreach (var p in net.downPath)
            {
                float d = Mathf.Abs(p.x - x);
                if (d < bestD) { bestD = d; bestZ = p.z; }
            }
            return bestZ;
        }

        static void CreateTree(Transform parent, Vector3 pos, double seed)
        {
            var go = new GameObject("Tree");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            float trunkH = Mathf.Lerp(1.2f, 2.2f, (float)seed);
            float crownR = Mathf.Lerp(1.6f, 3.0f, (float)(seed * 7 % 1.0));
            KillCol(Cylinder("Trunk", pos + Vector3.up * trunkH * 0.5f, new Vector3(0.3f, trunkH * 0.5f, 0.3f), M_LsTrunk, go.transform));
            var crown = Sphere("Crown", pos + Vector3.up * (trunkH + crownR * 0.6f), crownR, M_LsTree, go.transform);
            crown.transform.localScale = new Vector3(crownR, crownR * 0.85f, crownR);
            KillCol(crown);
        }

        // ===== 车站 =====
        static void BuildLineStations(Transform parent, LineNetworkData net)
        {
            var st = new GameObject("Stations").transform;
            st.SetParent(parent, false);
            foreach (var s in net.stations)
            {
                var pos = new Vector3(s.pos.x, 0f, s.pos.z);
                if (s.stationId == "BJN" || s.stationId == "TJ")
                    BuildTerminusStation(st, pos, s.stationName, s.stationId);   // 起终点站重点建
                else
                    BuildMidStation(st, pos, s.stationName);        // 中间站简化
            }
        }

        // 中间站：双侧式站台（上下行两侧，净距≥2m）+雨棚+站名牌
        static void BuildMidStation(Transform parent, Vector3 pos, string name)
        {
            var go = new GameObject("Station_" + name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            // 双侧式站台：下行侧中心 z=+5（跨2~8，边缘距下行轨中心2m），上行侧中心 z=-13（跨-16~-10，边缘距上行轨中心2m）
            foreach (var side in new[] { -1f, 1f })
            {
                float z = side > 0 ? 5f : -13f;
                KillCol(Cube($"Platform{side}", pos + new Vector3(0f, 0.6f, z), new Vector3(70f, 1.2f, 6f), M_LsPlatform, go.transform));
                // 白安全线（靠轨道侧边缘）
                KillCol(Cube($"Edge{side}", pos + new Vector3(0f, 1.23f, z - side * 2.6f), new Vector3(70f, 0.05f, 0.4f), M_LsPlatformEdge, go.transform));
                // 雨棚柱（立于站台面中央）
                for (int i = -2; i <= 2; i++)
                    KillCol(Cylinder($"Col{side}_{i}", pos + new Vector3(i * 14f, 3.2f, z), new Vector3(0.3f, 3.2f, 0.3f), M_LsPillar, go.transform));
            }
            // 雨棚（覆盖双站台与股道，宽 ~28）
            KillCol(Cube("Canopy", pos + new Vector3(0f, 6.6f, -4f), new Vector3(66f, 0.25f, 28f), M_LsCanopy, go.transform));
            // 站名牌
            MakeText3D("Name", name + "站", pos + new Vector3(0f, 8.2f, -4f), 0.9f, new Color(0.2f, 0.5f, 0.9f), go.transform);
        }

        // 起终点站（北京南/天津）：全包式高站房（覆盖站台+股道）+ 内部照明 + 站名大字
        static void BuildTerminusStation(Transform parent, Vector3 pos, string name, string stationId)
        {
            var go = new GameObject("Station_" + name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            // 双侧式站台：下行侧中心 z=+5（跨2~8），上行侧中心 z=-13（跨-16~-10）
            foreach (var side in new[] { -1f, 1f })
            {
                float z = side > 0 ? 5f : -13f;
                KillCol(Cube($"Platform{side}", pos + new Vector3(0f, 0.6f, z), new Vector3(90f, 1.2f, 6f), M_LsPlatform, go.transform));
                // 白安全线（靠轨道侧边缘）
                KillCol(Cube($"Edge{side}", pos + new Vector3(0f, 1.23f, z - side * 2.6f), new Vector3(90f, 0.05f, 0.4f), M_LsPlatformEdge, go.transform));
            }
            // 全包式高站房：高 15m，覆盖双站台与股道（x∈[-46,46]，z∈[-18,10]）
            // 外墙四面（前后左右），顶部开口采光
            float hallH = 15f, hallX = 92f, hallZ = 28f;
            // 前后墙（x 方向两端）
            KillCol(Cube("HallWallX0", pos + new Vector3(-hallX / 2, hallH / 2, -4f), new Vector3(0.5f, hallH, hallZ), M_LsBuilding, go.transform));
            KillCol(Cube("HallWallX1", pos + new Vector3(hallX / 2, hallH / 2, -4f), new Vector3(0.5f, hallH, hallZ), M_LsBuilding, go.transform));
            // 左右墙（z 方向两侧，中间留列车通行口）
            KillCol(Cube("HallWallZ0", pos + new Vector3(0f, hallH / 2, -4f - hallZ / 2), new Vector3(hallX, hallH, 0.5f), M_LsBuilding, go.transform));
            KillCol(Cube("HallWallZ1", pos + new Vector3(0f, hallH / 2, -4f + hallZ / 2), new Vector3(hallX, hallH, 0.5f), M_LsBuilding, go.transform));
            // 屋顶（中间留采光带）
            KillCol(Cube("HallRoofL", pos + new Vector3(-20f, hallH, -4f), new Vector3(50f, 0.3f, hallZ), M_LsBuilding, go.transform));
            KillCol(Cube("HallRoofR", pos + new Vector3(20f, hallH, -4f), new Vector3(50f, 0.3f, hallZ), M_LsBuilding, go.transform));
            // 内部照明（沿 x 方向每 15m 一盏，挂在屋顶下，照亮站台与股道；高强度确保亮如真实车站）
            for (int i = -2; i <= 2; i++)
            {
                var lightPos = pos + new Vector3(i * 15f, hallH - 2f, -4f);
                var lamp = Sphere($"Lamp{i}", lightPos, 0.5f, M_LsLamp, go.transform);
                KillCol(lamp);
                // 点光源（高强度大范围，真实高铁站房亮度）
                var lightGo = new GameObject($"Light{i}");
                lightGo.transform.SetParent(go.transform, false);
                lightGo.transform.position = lightPos;
                var pl = lightGo.AddComponent<Light>();
                pl.type = LightType.Point;
                pl.color = new Color(1f, 0.97f, 0.90f);
                pl.intensity = 1.2f;
                pl.range = 20f;
                pl.shadows = LightShadows.None;
            }
            // 站名大字（站房正面外侧，yaw=180° 面向 -Z 朝外可见）
            MakeText3D("Name", name + "站", pos + new Vector3(0f, 8f, -4f - hallZ / 2 - 1f), 1.4f, new Color(0.85f, 0.15f, 0.15f), go.transform, 180f);
        }

        // ===== 列车 =====
        static void BuildLineTrains(Transform parent, LineNetworkData net)
        {
            var t = new GameObject("Trains").transform;
            t.SetParent(parent, false);
            for (int i = 0; i < net.timetable.Count && i < 2; i++)
            {
                var e = net.timetable[i];
                var go = FuxingTrainBuilder.Build("SimTrain_" + e.trainNo, 2, false);
                go.transform.SetParent(t, false);
                // 初始位置：起点站
                var st0 = net.stations.Find(s => s.stationId == e.startStation);
                go.transform.position = new Vector3(st0.pos.x, 0f, st0.pos.z);
                var drv = go.AddComponent<LineSimDriver>();
                drv.trainIndex = i;
                go.SetActive(true);   // 激活但随根节点隐藏（LineSimWorld SetActive(false)）
            }
        }
    }
}
