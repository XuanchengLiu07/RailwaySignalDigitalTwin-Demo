using UnityEngine;

namespace RailTwin
{
    /// <summary>驾驶模式：联锁自动（原有联锁进路演示）/ 手动驾驶（第5栏目）</summary>
    public enum ControlMode { Interlocking, Manual }

    /// <summary>
    /// 驾驶模式管理器（第5栏目「信号与列车联动」核心）：
    /// 联锁自动 ↔ 手动驾驶 一键切换。
    /// 切手动：联锁状态清空复位，复兴号激活至西端起点，信号机由面板人工变灯；
    /// 切自动：列车出清隐藏，信号复位全红并清除人工标记，联锁闭环照旧。
    /// 手动模式下 RouteManager 的进路办理/发车被入口守卫拦截。
    /// </summary>
    public class DriveModeManager : MonoBehaviour
    {
        public static DriveModeManager Instance { get; private set; }

        [Header("手动驾驶列车")]
        public TrainDriver driver;

        public ControlMode Mode { get; private set; } = ControlMode.Interlocking;
        public int SelectedRouteIndex { get; private set; }   // 0=I道直股 1=1G侧线

        public event System.Action<ControlMode> OnModeChanged;
        public event System.Action<int> OnRouteSelected;

        void Awake() => Instance = this;

        public bool IsManual => Mode == ControlMode.Manual;

        /// <summary>切换驾驶模式（面板两枚互斥按钮调用）</summary>
        public void SetMode(ControlMode m)
        {
            if (m == Mode) return;
            var rm = RouteManager.Instance;
            if (rm != null && rm.TrainRunning)
            {
                LogManager.Log("[模式] 列车运行中，无法切换模式");
                return;
            }
            Mode = m;
            if (m == ControlMode.Manual)
            {
                rm?.ResetAll();   // 联锁状态清空：区段空闲/道岔解锁/信号全红
                if (driver != null) driver.SelectRoute(SelectedRouteIndex);
                LogManager.Log("[模式] 已切换至手动驾驶：选岔路 → 人工变灯 → 推手柄发车");
            }
            else
            {
                if (driver != null) driver.ExitManual();
                rm?.ResetAll();   // 信号复位全红并清除人工标记
                LogManager.Log("[模式] 已切换至联锁自动：请办理进路后发车");
            }
            OnModeChanged?.Invoke(Mode);
        }

        /// <summary>岔路选择（面板调用）：0=I道直股 1=1G侧线</summary>
        public void SelectRoute(int index)
        {
            if (IsManual && driver != null && !driver.SelectRoute(index))
                return;   // 走行中拒绝
            SelectedRouteIndex = index;
            OnRouteSelected?.Invoke(index);
        }
    }
}
