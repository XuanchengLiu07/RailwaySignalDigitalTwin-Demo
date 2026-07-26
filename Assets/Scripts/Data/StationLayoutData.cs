using System;
using System.Collections.Generic;
using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// 站场布局数据（JSON 外置）：区段/道岔/信号机/进路表。
    /// Editor 搭建脚本与运行时统一经 <see cref="StationLayoutLoader"/> 加载，
    /// 扩站/改站只需改 Assets/Resources/Data/ 下的 JSON，不动代码。
    /// 注意：本数据为教学简化虚构数据，不对应任何真实铁路联锁表。
    /// </summary>
    [Serializable]
    public class StationLayoutData
    {
        public string stationId;
        public string stationName;
        public List<RailVisualData> railVisuals = new List<RailVisualData>();
        public List<SectionData> sections = new List<SectionData>();
        public List<TurnoutData> turnouts = new List<TurnoutData>();
        public List<SignalData> signals = new List<SignalData>();
        public List<RouteData> routes = new List<RouteData>();
    }

    [Serializable] public class Vec2XZ { public float x; public float z; }
    [Serializable] public class Vec3Data { public float x; public float y; public float z; }

    /// <summary>纯视觉轨道段（非区段，无联锁语义）</summary>
    [Serializable]
    public class RailVisualData
    {
        public Vec2XZ from;
        public Vec2XZ to;
        public string note;
    }

    [Serializable]
    public class SectionData
    {
        public string id;
        public string name;
        public Vec2XZ from;
        public Vec2XZ to;
    }

    [Serializable]
    public class TurnoutData
    {
        public string id;
        public string name;
        public Vec2XZ pos;
        public float reverseAngle = 7f;
    }

    [Serializable]
    public class SignalData
    {
        public string id;
        public string name;
        public Vec3Data pos;
        public float rotationY = 270f;
    }

    [Serializable]
    public class TurnoutReqData
    {
        public string turnoutId;
        public string position; // "Normal" / "Reverse"
    }

    [Serializable]
    public class RouteData
    {
        public string routeId;
        public string routeName;
        public string startSignalId;
        public string aspect;   // "Red" / "Yellow" / "Green"
        public List<string> sectionIds = new List<string>();
        public List<TurnoutReqData> turnoutReqs = new List<TurnoutReqData>();
        public List<Vec3Data> trainPath = new List<Vec3Data>();
    }

    /// <summary>站场数据加载器：从 Resources/Data/*.json 读取（Editor 与运行时、含 WebGL 均可用）。</summary>
    public static class StationLayoutLoader
    {
        public const string DefaultResourcePath = "Data/Station_DigitalTwin";

        public static StationLayoutData Load(string resourcePath = DefaultResourcePath)
        {
            var ta = Resources.Load<TextAsset>(resourcePath);
            if (ta == null)
                throw new Exception($"站场布局数据缺失：Resources/{resourcePath}.json 未找到");
            var data = JsonUtility.FromJson<StationLayoutData>(ta.text);
            if (data == null)
                throw new Exception($"站场布局数据解析失败：Resources/{resourcePath}.json");
            return data;
        }

        /// <summary>JSON 进路数据 → 运行时 RouteDef（枚举由字符串解析，保持 JSON 可读性）。</summary>
        public static RouteDef ToRouteDef(RouteData d)
        {
            return new RouteDef
            {
                routeId = d.routeId,
                routeName = d.routeName,
                startSignalId = d.startSignalId,
                aspect = (SignalAspect)Enum.Parse(typeof(SignalAspect), d.aspect),
                sectionIds = new List<string>(d.sectionIds),
                turnoutReqs = d.turnoutReqs.ConvertAll(t => new TurnoutReq
                {
                    turnoutId = t.turnoutId,
                    position = (TurnoutPosition)Enum.Parse(typeof(TurnoutPosition), t.position),
                }),
                trainPath = d.trainPath.ConvertAll(p => new Vector3(p.x, p.y, p.z)),
            };
        }
    }
}
