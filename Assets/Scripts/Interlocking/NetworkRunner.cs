using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// 路网运行器（P2 多站多车自主运行核心）：
    /// 读取 LineNetworkData 时刻表，到点自动为空闲列车分配交路；
    /// 列车区间巡航（限速+平滑加减速）→ 进站对标停车 → 停时到点再发车 → 终点折返循环。
    /// 站间闭塞简化：同一区间同一时刻只允许一列车进入（前车出清后后车才放行）。
    /// </summary>
    public class NetworkRunner : MonoBehaviour
    {
        public static NetworkRunner Instance { get; private set; }

        [Header("路网数据（Resources 路径，不含扩展名）")]
        public string networkResource = LineNetworkLoader.DefaultResourcePath;

        [Header("列车池")]
        public List<NetworkTrain> trains = new List<NetworkTrain>();

        [Header("运行参数")]
        public float accel = 2.5f;          // 加/减速度 m/s²
        public float stationDwellScale = 1f; // 停时倍率（演示可加速）

        public LineNetworkData Net { get; private set; }
        public bool Running { get; private set; }
        public float SimTime { get; private set; }   // 仿真时钟（秒）

        readonly Dictionary<string, NetworkTrain> blockOccupant = new Dictionary<string, NetworkTrain>();
        readonly List<TrainRun> runs = new List<TrainRun>();
        int nextEntry;

        /// <summary>一列车的交路执行状态</summary>
        class TrainRun
        {
            public TimetableEntry entry;
            public NetworkTrain train;
            public int legIndex;        // 当前执行到 stops[legIndex]→stops[legIndex+1] 区间
            public bool waitingBlock;   // 区间被占用，排队等待
        }

        void Awake() => Instance = this;

        void Start()
        {
            Net = LineNetworkLoader.Load(networkResource);
            var problems = LineNetworkLoader.Validate(Net);
            foreach (var p in problems) Debug.LogError("[路网] 数据问题: " + p);
            if (problems.Count > 0) { enabled = false; return; }
            StartDispatch();
        }

        /// <summary>启动/重启路网运行（仿真时钟归零，时刻表从头执行）</summary>
        public void StartDispatch()
        {
            SimTime = 0f;
            nextEntry = 0;
            Running = true;
            LogManager.Log($"[路网] 开始运行：{Net.lineName}，{Net.stations.Count}站/{Net.timetable.Count}条交路");
        }

        void Update()
        {
            if (!Running) return;
            SimTime += Time.deltaTime;

            // 到点发车：为时刻表下一条交路分配空闲列车
            if (nextEntry < Net.timetable.Count)
            {
                var e = Net.timetable[nextEntry];
                if (SimTime >= e.stops[0].depart)
                {
                    var idle = FindIdleTrain();
                    if (idle != null)
                    {
                        StartRun(e, idle);
                        nextEntry++;
                    }
                    // 无空闲车→等待下帧（排队）
                }
            }
        }

        NetworkTrain FindIdleTrain()
        {
            foreach (var t in trains)
                if (t != null && !t.gameObject.activeSelf) return t;
            return null;
        }

        void StartRun(TimetableEntry e, NetworkTrain train)
        {
            var run = new TrainRun { entry = e, train = train, legIndex = 0 };
            runs.Add(run);
            var st = StationOf(e.stops[0].stationId);
            train.gameObject.SetActive(true);
            train.InitAt(StationPos(st), e.direction, e.trainNo);
            LogManager.Log($"[路网] {e.trainNo} 次由 {st.stationName} 始发");
            StartCoroutine(RunLegs(run));
        }

        IEnumerator RunLegs(TrainRun run)
        {
            var e = run.entry;
            while (run.legIndex < e.stops.Count - 1)
            {
                var from = e.stops[run.legIndex];
                var to = e.stops[run.legIndex + 1];
                var block = BlockBetween(from.stationId, to.stationId);
                if (block == null) { LogManager.Log($"[路网] {e.trainNo} 找不到区间 {from.stationId}→{to.stationId}，交路终止"); break; }

                // 站间闭塞：等区间空闲
                if (blockOccupant.TryGetValue(block.blockId, out var occ) && occ != null)
                {
                    if (!run.waitingBlock)
                    {
                        run.waitingBlock = true;
                        LogManager.Log($"[路网] {e.trainNo} 在 {StationOf(from.stationId).stationName} 等待：区间 {block.blockId} 占用中");
                    }
                    yield return null;
                    continue;
                }
                if (run.waitingBlock)
                {
                    run.waitingBlock = false;
                    LogManager.Log($"[路网] {e.trainNo} 获准进入区间 {block.blockId}");
                }
                blockOccupant[block.blockId] = run.train;

                // 区间运行：沿折线路径巡航 → 进站对标停车
                var legPath = BuildLegPath(StationOf(from.stationId), StationOf(to.stationId), e.direction, block);
                yield return run.train.RunPath(legPath, block.maxSpeed, accel);

                blockOccupant.Remove(block.blockId);
                run.legIndex++;
                LogManager.Log($"[路网] {e.trainNo} 到达 {StationOf(to.stationId).stationName}");

                // 停时（终点站由折返逻辑处理）
                if (run.legIndex < e.stops.Count - 1)
                {
                    float dwell = Mathf.Max(0f, (to.depart - to.arrive) * stationDwellScale);
                    yield return new WaitForSeconds(dwell);
                }
            }

            // 终点折返
            LogManager.Log($"[路网] {e.trainNo} 终到 {StationOf(e.endStation).stationName}，折返停时 {e.turnaround:F0}s");
            yield return new WaitForSeconds(e.turnaround * stationDwellScale);
            run.train.gameObject.SetActive(false);
            runs.Remove(run);

            if (e.loop)
            {
                // 循环：同一时刻表重新排队（交路循环运行）
                LogManager.Log($"[路网] {e.trainNo} 折返完成，重新投入循环");
                StartRun(e, run.train);
            }
        }

        StationNode StationOf(string id) => Net.stations.Find(s => s.stationId == id);

        /// <summary>站中心二维坐标（优先 pos，兼容 chainage）</summary>
        public static Vector3 StationPos(StationNode st)
        {
            if (st.pos != null) return new Vector3(st.pos.x, 0f, st.pos.z);
            return new Vector3(st.chainage, 0f, 0f);
        }

        BlockData BlockBetween(string a, string b)
        {
            foreach (var blk in Net.blocks)
                if ((blk.fromStation == a && blk.toStation == b) ||
                    (blk.fromStation == b && blk.toStation == a)) return blk;
            return null;
        }

        /// <summary>
        /// 构建一个区间的运行折线：区间自定义 path 优先，否则从线路 downPath/upPath
        /// 截取两站之间的点，首尾精确落在两站站中心。
        /// </summary>
        List<Vector3> BuildLegPath(StationNode from, StationNode to, int direction, BlockData block)
        {
            if (block != null && block.path != null && block.path.Count >= 2)
            {
                var list = new List<Vector3>();
                foreach (var p in block.path) list.Add(new Vector3(p.x, 0f, p.z));
                return list;
            }

            var linePath = direction == 0 ? Net.downPath : Net.upPath;
            var a = StationPos(from);
            var b = StationPos(to);
            var pts = new List<Vector3> { a };
            if (linePath != null && linePath.Count >= 2)
            {
                // 收集严格位于两站之间的走向点（按与两站距离判定）
                foreach (var p in linePath)
                {
                    var v = new Vector3(p.x, 0f, p.z);
                    bool between = direction == 0
                        ? IsBetween(v, a, b)
                        : IsBetween(v, b, a);
                    if (between && !pts.Contains(v)) pts.Add(v);
                }
                // 沿运行方向排序
                pts.Sort((p1, p2) => Vector3.Distance(p1, a).CompareTo(Vector3.Distance(p2, a)));
            }
            if (!pts.Contains(b)) pts.Add(b);
            return pts;
        }

        static bool IsBetween(Vector3 v, Vector3 a, Vector3 b)
        {
            // v 是否在线段 a→b 的行进范围内（点积判定）
            var ab = b - a;
            var av = v - a;
            float dot = Vector3.Dot(av, ab);
            return dot > 0.01f && dot < ab.sqrMagnitude - 0.01f;
        }

        /// <summary>区间占用查询（调度台/验证用）</summary>
        public bool IsBlockOccupied(string blockId) => blockOccupant.ContainsKey(blockId);

        /// <summary>当前在途列车数（验证用）</summary>
        public int ActiveTrainCount => runs.Count;
    }
}
