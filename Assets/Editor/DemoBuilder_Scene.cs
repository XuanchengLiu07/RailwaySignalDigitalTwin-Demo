using UnityEngine;

namespace RailTwin.EditorTools
{
    /// <summary>场景搭建分部：站场轨道、区段、道岔、信号机、站台站房、列车。</summary>
    public static partial class DemoBuilder
    {
        // ================= 轨道布局 =================

        static void BuildTrackLayout()
        {
            var root = new GameObject("Tracks").transform;
            // 站场布局数据外置：改 Assets/Resources/Data/Station_DigitalTwin.json 即可调整站形
            var layout = StationLayoutLoader.Load();

            // 视觉轨道（非区段）：两端延伸 + 道岔斜线
            foreach (var rv in layout.railVisuals)
                CreateRailVisual(root, V(rv.from.x, rv.from.z), V(rv.to.x, rv.to.z));

            // 轨道区段（含状态光带与点击碰撞体）
            foreach (var s in layout.sections)
                CreateSection(root, s.id, s.name, V(s.from.x, s.from.z), V(s.to.x, s.to.z));
        }

        static void CreateRailVisual(Transform parent, Vector3 from, Vector3 to)
        {
            float len = Vector3.Distance(from, to);
            Vector3 mid = (from + to) * 0.5f;
            float ang = Mathf.Atan2(-(to.z - from.z), to.x - from.x) * Mathf.Rad2Deg;
            var rot = Quaternion.Euler(0f, ang, 0f);
            Vector3 perp = rot * Vector3.forward;   // 轨道横向

            var go = new GameObject("Rail");
            go.transform.SetParent(parent, false);
            go.transform.position = mid;

            var ballast = Cube("Ballast", mid + Vector3.up * 0.075f, new Vector3(len, 0.15f, 3.0f), M_Ballast, go.transform);
            ballast.transform.rotation = rot;
            var r1 = Cube("RailL", mid + perp * 0.75f + Vector3.up * 0.24f, new Vector3(len, 0.18f, 0.12f), M_Rail, go.transform);
            r1.transform.rotation = rot;
            var r2 = Cube("RailR", mid - perp * 0.75f + Vector3.up * 0.24f, new Vector3(len, 0.18f, 0.12f), M_Rail, go.transform);
            r2.transform.rotation = rot;
            foreach (var r in go.GetComponentsInChildren<Collider>())
                Object.DestroyImmediate(r);
        }

        static void CreateSection(Transform parent, string id, string name, Vector3 from, Vector3 to)
        {
            float len = Vector3.Distance(from, to);
            Vector3 mid = (from + to) * 0.5f;
            float ang = Mathf.Atan2(-(to.z - from.z), to.x - from.x) * Mathf.Rad2Deg;
            var rot = Quaternion.Euler(0f, ang, 0f);
            Vector3 perp = rot * Vector3.forward;

            var go = new GameObject($"Section_{id}");
            go.transform.SetParent(parent, false);
            go.transform.position = mid;

            // 道床与钢轨
            var ballast = Cube("Ballast", mid + Vector3.up * 0.075f, new Vector3(len, 0.15f, 3.0f), M_Ballast, go.transform);
            ballast.transform.rotation = rot;
            var r1 = Cube("RailL", mid + perp * 0.75f + Vector3.up * 0.24f, new Vector3(len, 0.18f, 0.12f), M_Rail, go.transform);
            r1.transform.rotation = rot;
            var r2 = Cube("RailR", mid - perp * 0.75f + Vector3.up * 0.24f, new Vector3(len, 0.18f, 0.12f), M_Rail, go.transform);
            r2.transform.rotation = rot;

            // 状态光带（区段中间发光条）
            var belt = Cube("StateBelt", mid + Vector3.up * 0.16f, new Vector3(len - 0.5f, 0.05f, 0.6f), BeltFree, go.transform);
            belt.transform.rotation = rot;
            Object.DestroyImmediate(belt.GetComponent<Collider>());

            // 点击碰撞体（覆盖全区段，区段均沿X轴方向）
            var col = go.AddComponent<BoxCollider>();
            col.center = Vector3.up * 0.3f;
            col.size = new Vector3(len, 0.8f, 3.0f);

            // 区段组件
            var sec = go.AddComponent<TrackSection>();
            sec.deviceId = id;
            sec.deviceName = name;
            sec.stateBelt = belt.GetComponent<Renderer>();
            sec.freeMat = BeltFree;
            sec.lockedMat = BeltLocked;
            sec.occupiedMat = BeltOccupied;
            sec.center = new Vector2(mid.x, mid.z);
            sec.size = new Vector2(len, 4f);

            // 点击高亮（道床+钢轨，不含状态光带）
            var hl = go.AddComponent<Highlightable>();
            hl.targets = new[]
            {
                ballast.GetComponent<Renderer>(),
                r1.GetComponent<Renderer>(),
                r2.GetComponent<Renderer>(),
            };
            hl.highlightMat = M_Highlight;
        }

        // ================= 道岔 =================

        static void BuildTurnouts()
        {
            var root = new GameObject("Turnouts").transform;
            var layout = StationLayoutLoader.Load();
            foreach (var t in layout.turnouts)
                CreateTurnout(root, t.id, t.name, new Vector3(t.pos.x, 0f, t.pos.z), t.reverseAngle);
        }

        static void CreateTurnout(Transform parent, string id, string name, Vector3 pos, float reverseAngle = 7f)
        {
            var go = new GameObject($"Turnout_{id}");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            // 岔心台座
            var bed = Cube("Bed", pos + Vector3.up * 0.2f, new Vector3(4.5f, 0.25f, 3.6f), M_Ballast, go.transform);

            // 尖轨转动节点（反位时绕Y旋转指向侧线）
            var pivot = new GameObject("PointRailPivot");
            pivot.transform.SetParent(go.transform, false);
            pivot.transform.position = pos + new Vector3(-1.8f, 0.3f, 0.75f);
            var rail = Cube("PointRail", pivot.transform.position + new Vector3(2f, 0f, 0f),
                new Vector3(4f, 0.16f, 0.12f), M_Rail, pivot.transform);
            Object.DestroyImmediate(rail.GetComponent<Collider>());

            var col = go.AddComponent<BoxCollider>();
            col.center = Vector3.up * 0.4f;
            col.size = new Vector3(5f, 1f, 4f);

            var t = go.AddComponent<Turnout>();
            t.deviceId = id;
            t.deviceName = name;
            t.pointRail = pivot.transform;
            t.reverseAngle = reverseAngle;

            var hl = go.AddComponent<Highlightable>();
            hl.targets = new[] { bed.GetComponent<Renderer>() };
            hl.highlightMat = M_Highlight;
        }

        // ================= 信号机 =================

        static void BuildSignals()
        {
            var root = new GameObject("Signals").transform;
            var layout = StationLayoutLoader.Load();
            foreach (var s in layout.signals)
                CreateSignal(root, s.id, s.name, new Vector3(s.pos.x, s.pos.y, s.pos.z), s.rotationY);
        }

        static void CreateSignal(Transform parent, string id, string name, Vector3 pos, float rotationY = 270f)
        {
            var go = new GameObject($"Signal_{id}");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, rotationY, 0f); // 面向来车方向(-X)

            // 基础 + 机柱 + 灯箱
            var baseGo = Cube("Base", pos + Vector3.up * 0.25f, new Vector3(0.9f, 0.5f, 0.9f), M_Platform, go.transform);
            var pole = Cylinder("Pole", pos + Vector3.up * 3f, new Vector3(0.18f, 2.75f, 0.18f), M_Pole, go.transform);
            var box = Cube("SignalBox", pos + Vector3.up * 5.6f, new Vector3(0.9f, 1.5f, 0.5f), M_SignalBox, go.transform);

            // 三个灯泡（机构从上至下：黄、绿、红）
            Vector3 lampOff = go.transform.rotation * (Vector3.forward * 0.3f);
            var lampY = Sphere("LampYellow", pos + new Vector3(0f, 5.95f, 0f) + lampOff, 0.36f, LampYellowOff, go.transform);
            var lampG = Sphere("LampGreen", pos + new Vector3(0f, 5.6f, 0f) + lampOff, 0.36f, LampGreenOff, go.transform);
            var lampR = Sphere("LampRed", pos + new Vector3(0f, 5.25f, 0f) + lampOff, 0.36f, LampRedOn, go.transform);
            foreach (var l in new[] { lampY, lampG, lampR })
                Object.DestroyImmediate(l.GetComponent<Collider>());

            var col = go.AddComponent<BoxCollider>();
            col.center = Vector3.up * 3f;
            col.size = new Vector3(1.2f, 6.5f, 1.2f);

            var sig = go.AddComponent<SignalLight>();
            sig.deviceId = id;
            sig.deviceName = name;
            sig.lamps = new[]
            {
                lampR.GetComponent<Renderer>(),   // 0=红
                lampY.GetComponent<Renderer>(),   // 1=黄
                lampG.GetComponent<Renderer>(),   // 2=绿
            };
            sig.redOn = LampRedOn; sig.redOff = LampRedOff;
            sig.yellowOn = LampYellowOn; sig.yellowOff = LampYellowOff;
            sig.greenOn = LampGreenOn; sig.greenOff = LampGreenOff;
            sig.aspect = SignalAspect.Red;

            var hl = go.AddComponent<Highlightable>();
            hl.targets = new[]
            {
                baseGo.GetComponent<Renderer>(),
                pole.GetComponent<Renderer>(),
                box.GetComponent<Renderer>(),
            };
            hl.highlightMat = M_Highlight;
        }

        // ================= 站台与站房 =================
        // BuildStation() 已迁移至 DemoBuilder_HsrStation.cs（全套现代化高铁站）

        // ================= 列车 =================
        // BuildTrain() 已迁移至 DemoBuilder_FuxingTrain.cs（CR400AF 复兴号程序建模）
    }
}
