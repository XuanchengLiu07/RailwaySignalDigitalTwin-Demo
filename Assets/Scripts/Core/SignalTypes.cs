using System.Collections.Generic;
using UnityEngine;

namespace RailTwin
{
    /// <summary>设备类型</summary>
    public enum DeviceType { Signal, Turnout, Section }

    /// <summary>信号显示：红/黄/绿</summary>
    public enum SignalAspect { Red, Yellow, Green }

    /// <summary>道岔位置：定位/反位</summary>
    public enum TurnoutPosition { Normal, Reverse }

    /// <summary>轨道区段状态：空闲/进路锁闭/占用</summary>
    public enum SectionState { Free, Locked, Occupied }

    /// <summary>进路对道岔位置的要求</summary>
    [System.Serializable]
    public class TurnoutReq
    {
        public string turnoutId;
        public TurnoutPosition position;
    }

    /// <summary>进路定义（联锁数据）</summary>
    [System.Serializable]
    public class RouteDef
    {
        public string routeId;
        public string routeName;                    // 进路名称，如"X→S1 I道接车进路"
        public string startSignalId;                // 始端信号机
        public SignalAspect aspect = SignalAspect.Green; // 开放显示
        public List<string> sectionIds = new List<string>();  // 进路内区段（按列车运行顺序）
        public List<TurnoutReq> turnoutReqs = new List<TurnoutReq>(); // 道岔位置要求
        public List<Vector3> trainPath = new List<Vector3>();  // 列车运行路径点
    }
}
