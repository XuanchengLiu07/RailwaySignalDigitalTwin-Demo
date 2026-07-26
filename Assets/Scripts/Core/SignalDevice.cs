using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// 信号设备基类：信号机/道岔/轨道区段共同父类。
    /// 携带设备标识与模拟物联数据（箱盒温度、工作电流）。
    /// </summary>
    public abstract class SignalDevice : MonoBehaviour
    {
        [Header("设备标识")]
        public string deviceId;
        public string deviceName;

        [Header("模拟物联数据（由 MockIoTManager 驱动）")]
        [Range(15f, 60f)] public float temperature = 28f;  // 箱盒温度 ℃
        [Range(0f, 300f)] public float current = 0f;       // 工作电流 mA

        public abstract DeviceType Type { get; }

        public virtual string GetTypeName()
        {
            return Type switch
            {
                DeviceType.Signal => "信号机",
                DeviceType.Turnout => "转辙机/道岔",
                _ => "轨道区段",
            };
        }

        /// <summary>属性面板显示文本（子类扩展追加状态）</summary>
        public virtual string GetPropertyText()
        {
            return $"编号：{deviceId}\n类型：{GetTypeName()}";
        }

        /// <summary>物联数据显示文本</summary>
        public string GetIoTText()
        {
            return $"箱盒温度：{temperature:F1} ℃\n工作电流：{current:F0} mA";
        }
    }
}
