using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// 全线仿真列车驱动器：每帧从 NetworkSimHub 读取本车的弧长与状态，
    /// 用 PosAt 取 3D 世界点，弦向贴轨（车头点与车尾点连弦）驱动复兴号实体。
    /// 停站/折返时弧长不变，列车自然停驻；与 2D 全线图光点逐帧同源。
    /// 由 Editor 搭建脚本挂到 LineSimWorld 下的列车上（运行时不可见 FuxingTrainBuilder）。
    /// </summary>
    public class LineSimDriver : MonoBehaviour
    {
        [Header("仿真绑定")]
        [Tooltip("对应 NetworkSimulator.Trains 的下标（0=G1001 主角，1=G2002 风景车）")]
        public int trainIndex = 0;

        ChordFollower chord;
        float bodyLength = -1f;
        bool initialized;
        int lastDir = -1;   // 上次方向（折返换向时重置轨迹）

        /// <summary>本车当前 3D 世界位置（供相机跟随/车头展望读取）</summary>
        public Vector3 WorldPos => transform.position;

        /// <summary>本车当前仿真快照（供面板读取车次号/状态/位置文本）</summary>
        public NetworkSimulator.SimTrain Snapshot =>
            NetworkSimHub.Instance != null && NetworkSimHub.Instance.Ready
            && trainIndex >= 0 && trainIndex < NetworkSimHub.Instance.Sim.Trains.Count
                ? NetworkSimHub.Instance.Sim.Trains[trainIndex]
                : null;

        void OnEnable()
        {
            initialized = false;
        }

        void Update()
        {
            var hub = NetworkSimHub.Instance;
            if (hub == null || !hub.Ready) return;
            var sim = hub.Sim;
            if (trainIndex < 0 || trainIndex >= sim.Trains.Count) return;

            if (chord == null) chord = new ChordFollower();
            if (bodyLength < 0f) bodyLength = ChordFollower.MeasureBodyLength(gameObject);

            int dir = sim.TrainDirection(trainIndex);
            float s = sim.TrainS(trainIndex);
            // 车头位置用 PosAt 精确取轨面点：snapshot.pos 经 TrainS 反投影有误差、可能偏离轨道中心线，
            // PosAt(TrainS) 闭环回到折线上，保证列车永远压在轨道正中（y 抬高 0.3m 到轨面）
            var p = sim.PosAt(s, dir);
            var head = new Vector3(p.x, 0.3f, p.z);

            // 折返换向：历史轨迹作废（否则车尾取到旧方向，车反开 180°）
            if (dir != lastDir)
            {
                lastDir = dir;
                initialized = false;
            }

            if (!initialized)
            {
                // 首帧直接对位：朝向 = 切线 × 运动方向符号（上行弧长递减，符号为 -1）
                transform.position = head;
                var fwd0 = sim.DirAt(s, dir) * sim.MotionSign(trainIndex);
                fwd0.y = 0f;
                if (fwd0.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.LookRotation(fwd0);
                chord.Reset();
                chord.Push(head);
                initialized = true;
                return;
            }

            // 弦向贴轨：车尾点沿历史轨迹回退半车长（=转向架中心距语义）。
            // 历史轨迹是真实走过的路，与弧长增减无关——上行车/折返后方向也正确
            transform.position = head;
            chord.Push(head);
            var tail = chord.BackPoint(bodyLength * 0.5f);
            var rot = ChordFollower.ChordRotation(head, tail);
            if (rot != Quaternion.identity) transform.rotation = rot;
        }
    }
}
