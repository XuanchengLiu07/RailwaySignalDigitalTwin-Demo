using UnityEngine;

namespace RailTwin.Basic
{
    /// <summary>
    /// 基础教学·列车运动（对应书中第7章 transform 位移）：
    /// 沿 direction 方向行驶，CurrentSpeed 平滑逼近 TargetSpeed（匀加速/匀减速）。
    /// TargetSpeed 由「信号-列车联动」模块写入；无联动时恒为 maxSpeed，即匀速运动。
    /// R 键复位到初始位置；驶过终点自动回到起点，循环演示。
    /// </summary>
    public class BasicTrain : MonoBehaviour
    {
        [Header("运行参数")]
        public float maxSpeed = 8f;                  // 最高速度（m/s）
        public float accel = 4f;                     // 加/减速度（m/s²）
        public Vector3 direction = Vector3.right;    // 运行方向（沿轨道）

        [Header("循环演示（轨道沿X轴）")]
        public float endX = 68f;                     // 驶过此X坐标回到起点
        public float startX = -58f;                  // 循环起点X坐标

        /// <summary>目标速度：联动模块写入（绿灯=满速，红灯=制动曲线）</summary>
        public float TargetSpeed { get; set; }

        /// <summary>当前速度（只读，HUD与验证用）</summary>
        public float CurrentSpeed { get; private set; }

        Vector3 startPos;

        void Awake()
        {
            startPos = transform.position;
            TargetSpeed = maxSpeed;
        }

        void Update()
        {
            // R 键复位列车位置
            if (Input.GetKeyDown(KeyCode.R))
            {
                transform.position = startPos;
                CurrentSpeed = 0f;
            }

            // 速度平滑逼近目标（匀加速/匀减速）
            CurrentSpeed = Mathf.MoveTowards(CurrentSpeed, TargetSpeed, accel * Time.deltaTime);

            // 最基础的 transform 位移
            transform.position += direction.normalized * (CurrentSpeed * Time.deltaTime);

            // 驶出终点 → 回到起点，循环演示
            if (transform.position.x > endX)
            {
                Vector3 p = transform.position;
                p.x = startX;
                transform.position = p;
            }
        }

        /// <summary>立即停车（联动模块的硬防护用：绝不允许冒进信号）</summary>
        public void HardStop()
        {
            CurrentSpeed = 0f;
            TargetSpeed = 0f;
        }
    }
}
