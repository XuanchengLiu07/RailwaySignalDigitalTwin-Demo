using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// 三显示信号机：红/黄/绿三个灯泡，通过切换发光材质点灯。
    /// 灭灯为暗灰，亮灯为高发光颜色。
    /// </summary>
    public class SignalLight : SignalDevice
    {
        [Header("灯泡渲染器（0=红 1=黄 2=绿）")]
        public Renderer[] lamps = new Renderer[3];

        [Header("灯泡材质（亮/灭）")]
        public Material redOn, redOff;
        public Material yellowOn, yellowOff;
        public Material greenOn, greenOff;

        [Header("状态")]
        public SignalAspect aspect = SignalAspect.Red;
        public bool approachLocked;   // 是否处于进路锁闭（信号开放）状态
        public bool manualOverride;   // 手动模式下被人工变灯标记（复位时清除）

        public override DeviceType Type => DeviceType.Signal;

        void Start() => ApplyAspect();

        public void SetAspect(SignalAspect a)
        {
            aspect = a;
            ApplyAspect();
        }

        /// <summary>人工变灯：红→绿→黄→红 循环（第5栏目信号手动控制，仅手动模式由面板调用）</summary>
        public void CycleAspect()
        {
            SignalAspect next = aspect switch
            {
                SignalAspect.Red => SignalAspect.Green,
                SignalAspect.Green => SignalAspect.Yellow,
                _ => SignalAspect.Red,
            };
            SetAspect(next);
            manualOverride = true;
            string aspectName = next switch
            {
                SignalAspect.Green => "绿灯",
                SignalAspect.Yellow => "黄灯",
                _ => "红灯",
            };
            LogManager.Log($"[信号] {deviceName} 人工变更为{aspectName}");
        }

        void ApplyAspect()
        {
            if (lamps == null || lamps.Length < 3) return;
            SetLamp(0, aspect == SignalAspect.Red);
            SetLamp(1, aspect == SignalAspect.Yellow);
            SetLamp(2, aspect == SignalAspect.Green);
        }

        void SetLamp(int i, bool on)
        {
            var r = lamps[i];
            if (r == null) return;
            r.sharedMaterial = i switch
            {
                0 => on ? redOn : redOff,
                1 => on ? yellowOn : yellowOff,
                _ => on ? greenOn : greenOff,
            };
        }

        public override string GetPropertyText()
        {
            string aspectName = aspect switch
            {
                SignalAspect.Green => "绿灯（允许运行）",
                SignalAspect.Yellow => "黄灯（侧线进路）",
                _ => "红灯（停车）",
            };
            return base.GetPropertyText()
                + $"\n当前显示：{aspectName}"
                + $"\n进路状态：{(approachLocked ? "进路锁闭" : "未建立进路")}";
        }
    }
}
