using UnityEngine;

namespace RailTwin.Basic
{
    /// <summary>
    /// 基础教学·信号与列车联动（联锁逻辑雏形，本场景最有含金量的一块）：
    /// 列车实时"感知"前方信号状态——
    ///   绿灯 → 正常速度运行；
    ///   红灯 → 按"目标-距离制动曲线"平滑减速，停在停车线前
    ///          （真实 ATP/CTCS 列控系统的核心思想：v = √(2·a·d)）；
    ///   变绿 → 重新加速启动。
    /// 另有硬性防护：任何情况下不允许越过停车线（联锁的本质——故障导向安全）。
    /// </summary>
    public class BasicSignalTrainLink : MonoBehaviour
    {
        [Header("联动对象（由搭建器接线）")]
        public BasicTrain train;
        public BasicSignal signal;
        public Transform stopLine;      // 停车线（信号机前方）

        [Header("安全余量（m）")]
        public float margin = 0.5f;

        /// <summary>列车到停车线的有向距离（负值=已越过），HUD与验证用</summary>
        public float CurrentDistance { get; private set; }

        void Update()
        {
            if (train == null || signal == null || stopLine == null) return;

            Vector3 dir = train.direction.normalized;
            // 有向距离：列车在停车线"后方"为正，越过为负
            float dist = Vector3.Dot(stopLine.position - train.transform.position, dir);
            CurrentDistance = dist;

            if (signal.IsGreen || dist <= 0f)
            {
                // 绿灯，或已越过信号机 → 全速运行
                train.TargetSpeed = train.maxSpeed;
            }
            else
            {
                // 红灯：目标-距离制动曲线——距离越近允许速度越低，到线前自然停稳
                float d = Mathf.Max(0f, dist - margin);
                float vAllowed = Mathf.Sqrt(2f * train.accel * d);
                train.TargetSpeed = Mathf.Min(train.maxSpeed, vAllowed);

                // 硬性防护：绝不允许冒进信号（故障导向安全）
                if (dist <= margin)
                {
                    train.HardStop();
                    float over = margin - dist;                 // 已越过余量的距离
                    if (over > 0f) train.transform.position -= dir * over;  // 压回停车线
                }
            }
        }

        /// <summary>给HUD用的列车状态描述</summary>
        public string StateText
        {
            get
            {
                if (train == null || signal == null) return "-";
                if (CurrentDistance <= 0f || signal.IsGreen)
                    return train.CurrentSpeed > 0.1f ? "正常运行" : "启动加速";
                if (train.CurrentSpeed < 0.05f) return "红灯停车";
                if (train.TargetSpeed < train.maxSpeed - 0.01f) return "制动减速";
                return "正常运行";
            }
        }
    }
}
