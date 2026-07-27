using System.Collections.Generic;
using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// 路网运行模拟器（纯数据，无 GameObject 依赖）：
    /// 复用 Line_JingJin.json 时刻表与 downPath/upPath 折线，内置仿真时钟、
    /// 站间运行/停站/终点折返循环，列车位置为折线弧长插值的二维坐标。
    /// 供第六板块「高铁站控制室」全线运行图视图驱动；不依赖 Network.unity 3D 场景。
    /// </summary>
    public class NetworkSimulator
    {
        /// <summary>一列仿真列车的对外快照</summary>
        public class SimTrain
        {
            public string trainNo;
            public int direction;          // 0=下行 1=上行
            public Vector2 pos;            // 路网二维坐标（x=里程向, y=Z向）
            public string stateText = "";  // 待发车/运行中/停站中/折返中
            public string currentBlock;    // 运行中所占区间 blockId，否则 null
            public string locationText = ""; // 当前位置描述（XX站 / XX—XX区间）
            public bool Running => currentBlock != null;
        }

        /// <summary>一段行程计划（正向=时刻表原序，折返=反向重排的时刻）</summary>
        class Plan
        {
            public TimetableEntry entry;
            public List<StopTime> stops;   // 当前方向的停站序列
            public int direction;          // 本程方向（0=下行 1=上行）
        }

        class TrainState
        {
            public SimTrain snapshot = new SimTrain();
            public Plan plan;
            public int legIndex;           // 当前所在/刚离开的 stops 下标
            public float stateUntil;       // 当前状态截止时刻（停站=depart，折返=折返结束）
            public bool turnaround;        // 是否处于终点折返
        }

        readonly LineNetworkData net;
        readonly List<TrainState> trains = new List<TrainState>();

        // 折线弧长表（下行/上行）
        readonly float[] downCum, upCum;
        readonly Dictionary<string, float> downS = new Dictionary<string, float>();
        readonly Dictionary<string, float> upS = new Dictionary<string, float>();

        /// <summary>仿真时钟（秒，自创建起计）</summary>
        public float SimTime { get; private set; }

        /// <summary>全部仿真列车快照（供面板绘制）</summary>
        public List<SimTrain> Trains { get; } = new List<SimTrain>();

        /// <summary>路网数据（供面板取折线/车站绘制）</summary>
        public LineNetworkData Net => net;

        public NetworkSimulator(LineNetworkData data)
        {
            net = data;
            downCum = BuildCum(net.downPath);
            upCum = BuildCum(net.upPath);
            foreach (var s in net.stations)
            {
                var p = new Vector2(s.pos.x, s.pos.z);
                downS[s.stationId] = ProjectS(net.downPath, downCum, p);
                upS[s.stationId] = ProjectS(net.upPath, upCum, p);
            }
            foreach (var e in net.timetable)
            {
                var st = new TrainState
                {
                    plan = new Plan { entry = e, stops = e.stops, direction = e.direction },
                    legIndex = 0,
                    stateUntil = e.stops.Count > 0 ? e.stops[0].depart : 0f,
                };
                st.snapshot.trainNo = e.trainNo;
                st.snapshot.direction = e.direction;
                st.snapshot.stateText = "待发车";
                st.snapshot.locationText = StationName(e.stops.Count > 0 ? e.stops[0].stationId : "");
                st.snapshot.pos = StationPos(e.stops.Count > 0 ? e.stops[0].stationId : "", e.direction);
                trains.Add(st);
                Trains.Add(st.snapshot);
            }
        }

        /// <summary>推进仿真时钟（面板 Update 驱动）</summary>
        public void Tick(float dt)
        {
            SimTime += dt;
            foreach (var st in trains) TickTrain(st);
        }

        /// <summary>重置仿真时钟与所有列车到初始状态（打开第七板块时调用，确保 G1001 从起点重新发车）</summary>
        public void Reset()
        {
            SimTime = 0f;
            foreach (var st in trains)
            {
                st.legIndex = 0;
                st.stateUntil = st.plan.stops.Count > 0 ? st.plan.stops[0].depart : 0f;
                st.turnaround = false;
                st.snapshot.stateText = "待发车";
                st.snapshot.currentBlock = null;
                st.snapshot.locationText = StationName(st.plan.stops.Count > 0 ? st.plan.stops[0].stationId : "");
                st.snapshot.pos = StationPos(st.plan.stops.Count > 0 ? st.plan.stops[0].stationId : "", st.plan.direction);
            }
        }

        /// <summary>区间是否被占用（供全线图区间红光带着色）</summary>
        public bool BlockOccupied(string blockId)
        {
            foreach (var st in trains)
                if (st.snapshot.currentBlock == blockId) return true;
            return false;
        }

        /// <summary>站的弧长坐标（供面板把站/列车投到折线上，可选）</summary>
        public float StationS(string stationId, int direction)
        {
            var table = direction == 0 ? downS : upS;
            return table.TryGetValue(stationId, out var s) ? s : 0f;
        }

        /// <summary>区间折线采样点（供全线图占用段红光带着色）：沿线路折线在两站弧长间取样</summary>
        public List<Vector2> BlockPolyline(string blockId, int samples = 24)
        {
            var result = new List<Vector2>();
            BlockData blk = null;
            foreach (var bd in net.blocks)
                if (bd.blockId == blockId) { blk = bd; break; }
            if (blk == null) return result;

            float s0 = downS.TryGetValue(blk.fromStation, out var sa) ? sa : 0f;
            float s1 = downS.TryGetValue(blk.toStation, out var sb) ? sb : s0;
            for (int i = 0; i <= samples; i++)
                result.Add(EvalAt(net.downPath, downCum, Mathf.Lerp(s0, s1, i / (float)samples)));
            return result;
        }

        // ================= 3D 驱动与站点选择接口（增量） =================

        /// <summary>弧长→3D 世界点（y=0），供 3D 列车驱动定位</summary>
        public Vector3 PosAt(float s, int dir)
        {
            var path = dir == 0 ? net.downPath : net.upPath;
            var cum = dir == 0 ? downCum : upCum;
            var p = EvalAt(path, cum, s);
            return new Vector3(p.x, 0f, p.y);
        }

        /// <summary>弧长→切线方向（前后 0.5m 差分），供车头朝向参考</summary>
        public Vector3 DirAt(float s, int dir)
        {
            var a = PosAt(s - 0.5f, dir);
            var b = PosAt(s + 0.5f, dir);
            var d = b - a;
            d.y = 0f;
            return d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.right;
        }

        /// <summary>该方向折线总弧长</summary>
        public float Length(int dir)
        {
            var cum = dir == 0 ? downCum : upCum;
            return cum.Length > 0 ? cum[cum.Length - 1] : 0f;
        }

        /// <summary>第 i 列仿真车当前弧长（2D/3D 同源关键）：由快照 pos 反投影到对应方向折线</summary>
        public float TrainS(int trainIndex)
        {
            if (trainIndex < 0 || trainIndex >= trains.Count) return 0f;
            var st = trains[trainIndex];
            var path = st.plan.direction == 0 ? net.downPath : net.upPath;
            var cum = st.plan.direction == 0 ? downCum : upCum;
            return ProjectS(path, cum, st.snapshot.pos);
        }

        /// <summary>第 i 列仿真车当前方向（0=下行 1=上行）</summary>
        public int TrainDirection(int trainIndex)
        {
            if (trainIndex < 0 || trainIndex >= trains.Count) return 0;
            return trains[trainIndex].plan.direction;
        }

        /// <summary>
        /// 第 i 列仿真车沿弧长的运动方向符号：+1=s 递增（向下游），-1=s 递减。
        /// 上行列车（天津→北京南）stops 弧长递减，运行方向为弧长负方向——
        /// 供 3D 驱动首帧定向（车头朝向 = DirAt × MotionSign）。
        /// </summary>
        public float MotionSign(int trainIndex)
        {
            if (trainIndex < 0 || trainIndex >= trains.Count) return 1f;
            var st = trains[trainIndex];
            var stops = st.plan.stops;
            if (stops.Count < 2) return 1f;
            int li = Mathf.Min(st.legIndex, stops.Count - 2);
            var sTable = st.plan.direction == 0 ? downS : upS;
            float s0 = sTable.TryGetValue(stops[li].stationId, out var a) ? a : 0f;
            float s1 = sTable.TryGetValue(stops[li + 1].stationId, out var b) ? b : s0;
            return s1 >= s0 ? 1f : -1f;
        }

        /// <summary>站点选择数据源：一站的到发时刻快照</summary>
        public struct StopInfo
        {
            public string stationId;
            public string stationName;
            public float arrive;
            public float depart;
        }

        /// <summary>第 i 列仿真车当前行程的停站时刻表（供班次向导列出到发倒计时）</summary>
        public List<StopInfo> GetSchedule(int trainIndex)
        {
            var list = new List<StopInfo>();
            if (trainIndex < 0 || trainIndex >= trains.Count) return list;
            foreach (var st in trains[trainIndex].plan.stops)
                list.Add(new StopInfo
                {
                    stationId = st.stationId,
                    stationName = StationName(st.stationId),
                    arrive = st.arrive,
                    depart = st.depart,
                });
            return list;
        }

        // ================= 内部逻辑 =================

        void TickTrain(TrainState st)
        {
            var stops = st.plan.stops;
            if (stops.Count == 0) return;
            var snap = st.snapshot;
            var path = st.plan.direction == 0 ? net.downPath : net.upPath;
            var cum = st.plan.direction == 0 ? downCum : upCum;
            var sTable = st.plan.direction == 0 ? downS : upS;

            if (st.turnaround)
            {
                snap.stateText = "折返中";
                snap.currentBlock = null;
                snap.locationText = StationName(stops[st.legIndex].stationId) + "（折返）";
                snap.pos = StationPos(stops[st.legIndex].stationId, st.plan.direction);
                if (SimTime >= st.stateUntil) BeginNextLeg(st, true);
                return;
            }

            bool lastLeg = st.legIndex >= stops.Count - 1;
            if (lastLeg)
            {
                // 已在终点站：进入折返
                st.turnaround = true;
                st.stateUntil = SimTime + st.plan.entry.turnaround;
                return;
            }

            var cur = stops[st.legIndex];
            var nxt = stops[st.legIndex + 1];

            if (SimTime < cur.depart)
            {
                // 停站中
                snap.stateText = st.legIndex == 0 && SimTime < cur.depart ? "待发车" : "停站中";
                snap.currentBlock = null;
                snap.locationText = StationName(cur.stationId);
                snap.pos = StationPos(cur.stationId, st.plan.direction);
                return;
            }

            // 运行中：弧长插值
            float runDur = Mathf.Max(0.01f, nxt.arrive - cur.depart);
            float k = Mathf.Clamp01((SimTime - cur.depart) / runDur);
            float s0 = sTable.TryGetValue(cur.stationId, out var a) ? a : 0f;
            float s1 = sTable.TryGetValue(nxt.stationId, out var b) ? b : s0;
            snap.pos = EvalAt(path, cum, Mathf.Lerp(s0, s1, k));
            snap.stateText = "运行中";
            snap.currentBlock = FindBlock(cur.stationId, nxt.stationId);
            snap.locationText = $"{StationName(cur.stationId)}—{StationName(nxt.stationId)}";

            if (k >= 1f)
            {
                st.legIndex++;
                if (st.legIndex >= stops.Count - 1)
                {
                    // 到达终点
                    snap.currentBlock = null;
                    st.turnaround = true;
                    st.stateUntil = SimTime + st.plan.entry.turnaround;
                }
            }
        }

        /// <summary>开启下一程（折返后反向循环，时刻按原区间运行/停站时长重排）</summary>
        void BeginNextLeg(TrainState st, bool reverse)
        {
            st.turnaround = false;
            if (!st.plan.entry.loop)
            {
                st.snapshot.stateText = "终到";
                st.snapshot.currentBlock = null;
                return;
            }

            var old = st.plan.stops;
            int n = old.Count;
            // 原区间运行时长与站停时长（与方向无关）
            var runDur = new float[n - 1];
            var dwell = new float[n];
            for (int i = 0; i < n - 1; i++) runDur[i] = Mathf.Max(1f, old[i + 1].arrive - old[i].depart);
            for (int i = 1; i < n - 1; i++) dwell[i] = Mathf.Max(2f, old[i].depart - old[i].arrive);

            // 反向重排：首站 depart=现在，之后 到达=前站depart+runDur，发车=到达+dwell
            var stops = new List<StopTime>(n);
            float t = SimTime;
            for (int i = 0; i < n; i++)
            {
                var src = old[n - 1 - i];
                var stop = new StopTime { stationId = src.stationId, routeId = src.routeId };
                if (i == 0) { stop.arrive = t; stop.depart = t; }
                else
                {
                    stop.arrive = stops[i - 1].depart + runDur[n - 1 - (i - 1)];
                    stop.depart = i == n - 1 ? stop.arrive : stop.arrive + dwell[n - 1 - i];
                }
                stops.Add(stop);
            }

            st.plan = new Plan
            {
                entry = st.plan.entry,
                stops = stops,
                direction = st.plan.direction == 0 ? 1 : 0,
            };
            st.legIndex = 0;
            st.snapshot.direction = st.plan.direction;
            st.stateUntil = t;
        }

        string FindBlock(string fromStation, string toStation)
        {
            foreach (var b in net.blocks)
                if ((b.fromStation == fromStation && b.toStation == toStation)
                    || (b.fromStation == toStation && b.toStation == fromStation))
                    return b.blockId;
            return null;
        }

        string StationName(string stationId)
        {
            foreach (var s in net.stations)
                if (s.stationId == stationId) return s.stationName;
            return stationId;
        }

        Vector2 StationPos(string stationId, int direction)
        {
            var path = direction == 0 ? net.downPath : net.upPath;
            var cum = direction == 0 ? downCum : upCum;
            var sTable = direction == 0 ? downS : upS;
            float s = sTable.TryGetValue(stationId, out var v) ? v : 0f;
            return EvalAt(path, cum, s);
        }

        // ================= 折线弧长工具 =================

        static float[] BuildCum(List<Vec2XZ> pts)
        {
            var cum = new float[pts.Count];
            for (int i = 1; i < pts.Count; i++)
                cum[i] = cum[i - 1] + Vector2.Distance(P(pts[i - 1]), P(pts[i]));
            return cum;
        }

        /// <summary>点投影到折线的弧长坐标</summary>
        static float ProjectS(List<Vec2XZ> pts, float[] cum, Vector2 p)
        {
            float bestS = 0f, bestD = float.MaxValue;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector2 a = P(pts[i]), b = P(pts[i + 1]);
                Vector2 ab = b - a;
                float len2 = ab.sqrMagnitude;
                float t = len2 > 0.001f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2) : 0f;
                float d = Vector2.Distance(p, a + ab * t);
                if (d < bestD)
                {
                    bestD = d;
                    bestS = cum[i] + Mathf.Sqrt(len2) * t;
                }
            }
            return bestS;
        }

        /// <summary>弧长坐标反查折线位置</summary>
        static Vector2 EvalAt(List<Vec2XZ> pts, float[] cum, float s)
        {
            if (pts.Count == 0) return Vector2.zero;
            if (s <= 0f) return P(pts[0]);
            if (s >= cum[cum.Length - 1]) return P(pts[pts.Count - 1]);
            for (int i = 0; i < pts.Count - 1; i++)
            {
                if (s <= cum[i + 1])
                {
                    float seg = cum[i + 1] - cum[i];
                    float t = seg > 0.001f ? (s - cum[i]) / seg : 0f;
                    return Vector2.Lerp(P(pts[i]), P(pts[i + 1]), t);
                }
            }
            return P(pts[pts.Count - 1]);
        }

        static Vector2 P(Vec2XZ v) => new Vector2(v.x, v.z);
    }
}
