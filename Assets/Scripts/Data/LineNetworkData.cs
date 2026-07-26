using System;
using System.Collections.Generic;
using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// 线路级路网数据（JSON 外置）：车站序列、区间、固定交路时刻表。
    /// 与 StationLayoutData（单站布局）配合：路网引用各站布局资源路径。
    /// 注意：站名参考真实线路但全部数据为教学简化虚构，不对应真实里程/时刻。
    /// </summary>
    [Serializable]
    public class LineNetworkData
    {
        public string lineId;
        public string lineName;
        public List<StationNode> stations = new List<StationNode>();
        public List<BlockData> blocks = new List<BlockData>();
        public List<TimetableEntry> timetable = new List<TimetableEntry>();
        // 线路走向（2D 调度图与 3D 场景共用）：带拐点的折线，上下行分线
        public List<Vec2XZ> downPath = new List<Vec2XZ>();   // 下行线（站1→站N）
        public List<Vec2XZ> upPath = new List<Vec2XZ>();     // 上行线（站N→站1）
    }

    /// <summary>线路上的车站节点（按下行方向排序）</summary>
    [Serializable]
    public class StationNode
    {
        public string stationId;
        public string stationName;
        public float chainage;          // 场景里程标（兼容旧字段：站中心 X 坐标）
        public Vec2XZ pos;              // 站中心二维坐标（线网图/3D 共用，优先于 chainage）
        public string layoutResource;   // 该站 StationLayoutData 的 Resources 路径（不含扩展名）
    }

    /// <summary>站间区间</summary>
    [Serializable]
    public class BlockData
    {
        public string blockId;
        public string fromStation;      // stationId
        public string toStation;        // stationId
        public float length;            // 场景长度（米）
        public float maxSpeed = 15f;    // 区间限速（m/s，场景尺度）
        // 区间走向（可选，为空则用线路 downPath/upPath 插值）
        public List<Vec2XZ> path;
    }

    /// <summary>固定交路时刻表条目：一列车的一次完整运行（到达终点后可折返循环）</summary>
    [Serializable]
    public class TimetableEntry
    {
        public string trainNo;              // 车次号，如 G1001
        public int direction;               // 0=下行 1=上行
        public string startStation;         // stationId
        public string endStation;           // stationId
        public List<StopTime> stops = new List<StopTime>();
        public float turnaround = 60f;      // 终点折返停时（仿真秒）
        public bool loop = true;            // 折返后是否循环运行
    }

    /// <summary>单个车站的到发时刻（仿真秒，自仿真启动 t=0 起计）</summary>
    [Serializable]
    public class StopTime
    {
        public string stationId;
        public float arrive;    // 到达时刻（起点站忽略）
        public float depart;    // 发车时刻（终点站忽略）
        public string routeId;  // 该站办理的进路（对应 StationLayoutData.routes[].routeId）
    }

    /// <summary>路网数据加载器（Resources/Data/*.json，Editor/运行时/WebGL 通用）。</summary>
    public static class LineNetworkLoader
    {
        public const string DefaultResourcePath = "Data/Line_JingJin";

        public static LineNetworkData Load(string resourcePath = DefaultResourcePath)
        {
            var ta = Resources.Load<TextAsset>(resourcePath);
            if (ta == null)
                throw new Exception($"路网数据缺失：Resources/{resourcePath}.json 未找到");
            var data = JsonUtility.FromJson<LineNetworkData>(ta.text);
            if (data == null)
                throw new Exception($"路网数据解析失败：Resources/{resourcePath}.json");
            return data;
        }

        /// <summary>数据完整性校验，返回问题清单（空=通过）。供 Editor 校验菜单与测试调用。</summary>
        public static List<string> Validate(LineNetworkData net)
        {
            var problems = new List<string>();
            var ids = new HashSet<string>();
            foreach (var s in net.stations)
            {
                if (!ids.Add(s.stationId)) problems.Add($"车站ID重复: {s.stationId}");
                if (string.IsNullOrEmpty(s.layoutResource)) problems.Add($"车站 {s.stationId} 缺 layoutResource");
                else if (Resources.Load<TextAsset>(s.layoutResource) == null)
                    problems.Add($"车站 {s.stationId} 布局资源不存在: Resources/{s.layoutResource}.json");
            }
            for (int i = 1; i < net.stations.Count; i++)
                if (net.stations[i].chainage <= net.stations[i - 1].chainage)
                    problems.Add($"车站里程标未递增: {net.stations[i - 1].stationId} → {net.stations[i].stationId}");
            foreach (var b in net.blocks)
            {
                if (!ids.Contains(b.fromStation)) problems.Add($"区间 {b.blockId} 起点站不存在: {b.fromStation}");
                if (!ids.Contains(b.toStation)) problems.Add($"区间 {b.blockId} 终点站不存在: {b.toStation}");
            }
            if (net.blocks.Count != Mathf.Max(0, net.stations.Count - 1))
                problems.Add($"区间数({net.blocks.Count})≠车站数-1({net.stations.Count - 1})");
            foreach (var t in net.timetable)
            {
                if (!ids.Contains(t.startStation)) problems.Add($"车次 {t.trainNo} 起点站不存在: {t.startStation}");
                if (!ids.Contains(t.endStation)) problems.Add($"车次 {t.trainNo} 终点站不存在: {t.endStation}");
                for (int i = 0; i < t.stops.Count; i++)
                {
                    if (!ids.Contains(t.stops[i].stationId))
                        problems.Add($"车次 {t.trainNo} 经停站不存在: {t.stops[i].stationId}");
                    if (i > 0 && t.stops[i].arrive <= t.stops[i - 1].depart)
                        problems.Add($"车次 {t.trainNo} 时刻非递增: {t.stops[i - 1].stationId} → {t.stops[i].stationId}");
                }
            }
            return problems;
        }
    }
}
