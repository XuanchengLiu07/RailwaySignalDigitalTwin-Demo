using System.Collections.Generic;
using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// 弦向贴轨工具：消除列车过弯时因转向滞后导致的车体横甩出轨视觉。
    /// 原理：真实列车车体由前后两个转向架支撑，车体方向 = 两转向架连线的弦方向。
    /// 本类维护车头位置的历史轨迹，按弧长回退一个车长取"车尾点"，
    /// 车体朝向 = LookRotation(车头点 - 车尾点)，车体即曲线之弦，过弯自然贴轨。
    /// 供 TrainController（站场联锁车）与 LineSimDriver（全线仿真车）共用。
    /// </summary>
    public sealed class ChordFollower
    {
        // 位置历史（循环队列），按帧记录车头世界坐标
        readonly Queue<Vector3> history = new Queue<Vector3>();
        readonly Queue<float> cumDist = new Queue<float>();   // 与 history 对齐的累计弧长
        float totalDist;
        readonly int capacity;

        /// <param name="capacity">历史容量（按 车长/速度/帧率 估算上限，默认 512 足够 60fps 下 8 秒轨迹）</param>
        public ChordFollower(int capacity = 512)
        {
            this.capacity = Mathf.Max(8, capacity);
        }

        Vector3 lastPos;
        bool hasLast;

        /// <summary>每帧记录车头位置（在 transform.position 更新后调用）</summary>
        public void Push(Vector3 pos)
        {
            if (hasLast)
                totalDist += Vector3.Distance(lastPos, pos);
            lastPos = pos;
            hasLast = true;

            history.Enqueue(pos);
            cumDist.Enqueue(totalDist);
            while (history.Count > capacity)
            {
                history.Dequeue();
                cumDist.Dequeue();
            }
        }

        /// <summary>沿历史轨迹按弧长回退 backDist 取车尾点（轨迹不足时取最早记录点）</summary>
        public Vector3 BackPoint(float backDist)
        {
            if (history.Count == 0) return lastPos;
            if (history.Count == 1) return history.Peek();

            float targetS = totalDist - backDist;
            var posArr = history.ToArray();
            var sArr = cumDist.ToArray();

            // 目标弧长早于最早记录 → 取最早点
            if (targetS <= sArr[0]) return posArr[0];

            // 二分/线性查找目标弧长所在段，线性插值
            for (int i = sArr.Length - 1; i > 0; i--)
            {
                if (sArr[i - 1] <= targetS)
                {
                    float seg = sArr[i] - sArr[i - 1];
                    float t = seg > 0.0001f ? (targetS - sArr[i - 1]) / seg : 0f;
                    return Vector3.Lerp(posArr[i - 1], posArr[i], t);
                }
            }
            return posArr[0];
        }

        /// <summary>弦向旋转：车头点 → 车尾点 的弦方向（y 压平，保持水平）</summary>
        public static Quaternion ChordRotation(Vector3 head, Vector3 tail)
        {
            Vector3 dir = head - tail;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return Quaternion.identity;
            return Quaternion.LookRotation(dir);
        }

        /// <summary>测量车体全长：遍历子渲染器包围盒，取世界 z 向（车长方向）跨度</summary>
        public static float MeasureBodyLength(GameObject trainRoot)
        {
            if (trainRoot == null) return 30f;
            var rends = trainRoot.GetComponentsInChildren<Renderer>();
            if (rends.Length == 0) return 30f;
            var b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);
            // 车长取包围盒最长水平轴（车体沿长轴延伸）
            return Mathf.Max(b.size.x, b.size.z);
        }

        /// <summary>清空历史（列车复位/重新发车时调用，避免旧轨迹污染）</summary>
        public void Reset()
        {
            history.Clear();
            cumDist.Clear();
            totalDist = 0f;
            hasLast = false;
        }
    }
}
