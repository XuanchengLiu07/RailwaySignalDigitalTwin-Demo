using System.Collections;
using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// 道岔（转辙机）：定位/反位两种位置，尖轨绕Y轴旋转动画。
    /// 进路锁闭后禁止转换，携带缺口监测模拟数据。
    /// </summary>
    public class Turnout : SignalDevice
    {
        [Header("尖轨转动节点（反位时绕Y旋转）")]
        public Transform pointRail;
        public float reverseAngle = 7f;

        [Header("状态")]
        public TurnoutPosition position = TurnoutPosition.Normal;
        public bool locked;                    // 进路锁闭
        public float gapValue = 2.0f;          // 缺口监测 mm（模拟）
        public float switchDuration = 1.2f;    // 转换时长 s

        Coroutine switching;

        public override DeviceType Type => DeviceType.Turnout;

        public bool CanSwitch => !locked && switching == null;

        /// <summary>是否正在转换中（此期间 position 仍为旧值，防护应按未开通处理）</summary>
        public bool IsSwitching => switching != null;

        /// <summary>转换到指定位置（带动画），完成回调ok表示是否成功</summary>
        public void SwitchTo(TurnoutPosition target, System.Action<bool> onDone = null)
        {
            if (position == target) { onDone?.Invoke(true); return; }
            if (!CanSwitch) { onDone?.Invoke(false); return; }
            switching = StartCoroutine(SwitchRoutine(target, onDone));
        }

        IEnumerator SwitchRoutine(TurnoutPosition target, System.Action<bool> onDone)
        {
            float from = position == TurnoutPosition.Normal ? 0f : reverseAngle;
            float to = target == TurnoutPosition.Normal ? 0f : reverseAngle;
            float t = 0f;
            while (t < switchDuration)
            {
                t += Time.deltaTime;
                float a = Mathf.Lerp(from, to, Mathf.Clamp01(t / switchDuration));
                if (pointRail != null) pointRail.localEulerAngles = new Vector3(0f, a, 0f);
                yield return null;
            }
            position = target;
            switching = null;
            onDone?.Invoke(true);
        }

        public override string GetPropertyText()
        {
            return base.GetPropertyText()
                + $"\n当前位置：{(position == TurnoutPosition.Normal ? "定位" : "反位")}"
                + $"\n锁闭状态：{(locked ? "已锁闭" : "未锁闭")}"
                + $"\n缺口监测：{gapValue:F1} mm";
        }
    }
}
