using System.Collections.Generic;
using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// [DEPRECATED 留档] Network.unity 专用 2D 调度图初版实验：
    /// 因在独立场景中关闭主相机导致 Game 视图黑屏，已废弃。
    /// 第六板块「高铁站控制室」由 DispatchRoomPanel（主场景 OnGUI 路线）取代，
    /// 路网模拟由 NetworkSimulator（纯数据）承担，本类不再参与任何场景。
    /// </summary>
    [System.Obsolete("已废弃：第六板块改用 DispatchRoomPanel（主场景 OnGUI 路线），本类仅留档")]
    public class DispatcherMap : MonoBehaviour
    {
        [Header("数据源")]
        public NetworkRunner runner;

        [Header("视角")]
        public float padding = 0.12f;         // 线网四周留白（占视野比例）
        public float minScale = 0.2f;         // 最小缩放（米/像素）
        public float maxScale = 4f;           // 最大缩放
        public float zoomSpeed = 1.15f;

        Camera mainCam;
        bool mapMode = true;

        Vector2 panCenter;                    // 平移中心（世界XZ）
        float metersPerPixel;                 // 当前缩放
        Vector2 boundsCenter;
        Vector2 boundsSize;
        bool boundsReady;

        // 高德风配色
        static readonly Color BgColor = new Color(0.07f, 0.09f, 0.13f);
        static readonly Color DownLineColor = new Color(0.16f, 0.75f, 0.95f);
        static readonly Color UpLineColor = new Color(0.35f, 0.90f, 0.55f);
        static readonly Color OccupiedColor = new Color(0.95f, 0.25f, 0.22f);
        static readonly Color StationColor = new Color(0.95f, 0.95f, 0.95f);
        static readonly Color TrainColor = new Color(1f, 0.80f, 0.15f);
        static readonly Color BarColor = new Color(0.95f, 0.96f, 0.98f);

        Texture2D solid;
        GUIStyle stationStyle, trainStyle, titleStyle, hintStyle;
        bool stylesReady;

        void Start()
        {
            if (runner == null) runner = NetworkRunner.Instance;
            mainCam = Camera.main;
            solid = Solid(Color.white);
            CalcBounds();
            ApplyView();
        }

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        void CalcBounds()
        {
            if (runner == null || runner.Net == null) return;
            NetworkSceneBounds(runner.Net, out var c, out var s);
            boundsCenter = new Vector2(c.x, c.z);
            boundsSize = s;
            panCenter = boundsCenter;
            // 让线网铺满视野（取横纵较大者）
            float scaleX = (s.x * (1f + padding * 2f)) / Screen.width;
            float scaleY = (s.y * (1f + padding * 2f)) / Screen.height;
            metersPerPixel = Mathf.Clamp(Mathf.Max(scaleX, scaleY), minScale, maxScale);
            boundsReady = true;
        }

        public static void NetworkSceneBounds(LineNetworkData net, out Vector3 center, out Vector2 size)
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
            foreach (var st in net.stations)
            {
                var v = NetworkRunner.StationPos(st);
                if (v.x < minX) minX = v.x; if (v.x > maxX) maxX = v.x;
                if (v.z < minZ) minZ = v.z; if (v.z > maxZ) maxZ = v.z;
            }
            center = new Vector3((minX + maxX) * 0.5f, 0f, (minZ + maxZ) * 0.5f);
            size = new Vector2(maxX - minX, maxZ - minZ);
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.M))
            {
                mapMode = !mapMode;
                ApplyView();
            }
            if (!mapMode || !boundsReady) return;
            HandleInput();
        }

        void ApplyView()
        {
            // 2D 模式下隐藏 3D 主相机（用黑底+屏幕绘制替代）
            if (mainCam != null) mainCam.gameObject.SetActive(!mapMode);
        }

        void HandleInput()
        {
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.001f)
            {
                float f = scroll > 0 ? 1f / zoomSpeed : zoomSpeed;
                metersPerPixel = Mathf.Clamp(metersPerPixel * f, minScale, maxScale);
            }
            if (Input.GetMouseButton(0))
            {
                panCenter.x -= Input.GetAxis("Mouse X") * metersPerPixel;
                panCenter.y += Input.GetAxis("Mouse Y") * metersPerPixel;
            }
        }

        /// <summary>世界坐标 → 屏幕坐标（屏幕中心=panCenter）</summary>
        Vector2 WorldToScreen(float wx, float wz)
        {
            float sx = Screen.width * 0.5f + (wx - panCenter.x) / metersPerPixel;
            float sy = Screen.height * 0.5f - (wz - panCenter.y) / metersPerPixel;
            return new Vector2(sx, sy);
        }

        void EnsureStyles()
        {
            if (stylesReady) return;
            stationStyle = new GUIStyle(GUI.skin.label)
            { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            stationStyle.normal.textColor = Color.white;
            trainStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleCenter };
            trainStyle.normal.textColor = new Color(1f, 0.85f, 0.4f);
            titleStyle = new GUIStyle(GUI.skin.label)
            { fontSize = 17, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            titleStyle.normal.textColor = new Color(0.15f, 0.20f, 0.28f);
            hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleRight };
            hintStyle.normal.textColor = new Color(0.4f, 0.5f, 0.6f);
            stylesReady = true;
        }

        void OnGUI()
        {
            if (!mapMode || !boundsReady || runner == null || runner.Net == null) return;
            EnsureStyles();
            var net = runner.Net;

            // 深色底
            GUI.color = BgColor;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), solid);
            GUI.color = Color.white;

            // 线路（下行/上行）
            DrawPath(net.downPath, DownLineColor, 4f);
            DrawPath(net.upPath, UpLineColor, 4f);

            // 区间（占/闲着色）
            foreach (var b in net.blocks)
            {
                bool occ = runner.IsBlockOccupied(b.blockId);
                DrawBlock(b, occ ? OccupiedColor : DownLineColor, 5f);
            }

            // 车站节点 + 站名
            foreach (var st in net.stations)
            {
                var v = NetworkRunner.StationPos(st);
                var sp = WorldToScreen(v.x, v.z);
                DrawDot(sp, 9f, StationColor);
                GUI.Label(new Rect(sp.x - 60, sp.y - 32, 120, 20), st.stationName, stationStyle);
            }

            // 列车光点 + 车次
            foreach (var tr in runner.trains)
            {
                if (tr == null || !tr.gameObject.activeSelf) continue;
                var p = tr.transform.position;
                var sp = WorldToScreen(p.x, p.z);
                DrawDot(sp, 7f, TrainColor);
                GUI.Label(new Rect(sp.x - 40, sp.y + 8, 80, 16), tr.trainNo, trainStyle);
            }

            // 顶部标题栏
            GUI.color = BarColor;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, 44), solid);
            GUI.color = Color.white;
            GUI.Label(new Rect(16, 0, Screen.width - 260, 44), $"{net.lineName} · 运行示意图", titleStyle);
            GUI.Label(new Rect(Screen.width - 300, 0, 288, 44),
                $"仿真 {runner.SimTime:F0}s   在途 {runner.ActiveTrainCount} 列   M 切换 3D", hintStyle);
        }

        void DrawPath(List<Vec2XZ> path, Color color, float width)
        {
            if (path == null || path.Count < 2) return;
            for (int i = 0; i < path.Count - 1; i++)
            {
                var a = WorldToScreen(path[i].x, path[i].z);
                var b = WorldToScreen(path[i + 1].x, path[i + 1].z);
                DrawLine(a, b, color, width);
            }
        }

        void DrawBlock(BlockData blk, Color color, float width)
        {
            var a = NetworkRunner.StationPos(net_station(blk.fromStation));
            var c = NetworkRunner.StationPos(net_station(blk.toStation));
            var pts = new List<Vector2> { WorldToScreen(a.x, a.z) };
            if (blk.path != null && blk.path.Count >= 2)
                foreach (var p in blk.path) pts.Add(WorldToScreen(p.x, p.z));
            else
            {
                // 用下行走向中介于两站之间的点贴合弯道
                var net = runner.Net;
                if (net.downPath != null)
                {
                    var mid = new List<Vector3>();
                    foreach (var p in net.downPath)
                    {
                        var v = new Vector3(p.x, 0f, p.z);
                        if (Vector3.Distance(v, a) > 1f && Vector3.Distance(v, c) > 1f &&
                            Vector3.Distance(a, v) + Vector3.Distance(v, c) < Vector3.Distance(a, c) * 1.6f)
                            mid.Add(v);
                    }
                    mid.Sort((p1, p2) => Vector3.Distance(p1, a).CompareTo(Vector3.Distance(p2, a)));
                    foreach (var v in mid) pts.Add(WorldToScreen(v.x, v.z));
                }
            }
            pts.Add(WorldToScreen(c.x, c.z));
            for (int i = 0; i < pts.Count - 1; i++)
                DrawLine(pts[i], pts[i + 1], color, width);
        }

        StationNode net_station(string id) => runner.Net.stations.Find(s => s.stationId == id);

        /// <summary>屏幕空间画线（旋转贴图）</summary>
        void DrawLine(Vector2 a, Vector2 b, Color color, float width)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.5f) return;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            var prev = GUI.matrix;
            GUI.color = color;
            GUIUtility.RotateAroundPivot(ang, a);
            GUI.DrawTexture(new Rect(a.x, a.y - width * 0.5f, len, width), solid);
            GUI.matrix = prev;
            GUI.color = Color.white;
        }

        void DrawDot(Vector2 center, float radius, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, radius * 2, radius * 2), solid);
            GUI.color = Color.white;
        }
    }
}
