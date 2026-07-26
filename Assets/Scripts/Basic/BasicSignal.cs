using UnityEngine;

namespace RailTwin.Basic
{
    /// <summary>信号显示（二显示：红/绿）</summary>
    public enum BasicSignalAspect { Red, Green }

    /// <summary>
    /// 基础教学·信号灯逻辑：
    /// 两个发光球（一红一绿），红/绿二显示切换。
    /// 空格键 手动切换；A 键 开关自动模式（每隔 interval 秒红绿交替）。
    /// </summary>
    public class BasicSignal : MonoBehaviour
    {
        [Header("显示状态")]
        public BasicSignalAspect aspect = BasicSignalAspect.Green;

        [Header("自动交替")]
        public bool autoMode = true;
        public float interval = 5f;

        [Header("灯泡与材质（由搭建器接线）")]
        public Renderer redLamp;
        public Renderer greenLamp;
        public Material redOn, redOff, greenOn, greenOff;

        float timer;

        /// <summary>当前是否绿灯</summary>
        public bool IsGreen => aspect == BasicSignalAspect.Green;

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Space)) Toggle();          // 空格：手动切换
            if (Input.GetKeyDown(KeyCode.A)) autoMode = !autoMode;  // A：自动模式开关

            // 自动模式：定时红绿交替
            if (autoMode)
            {
                timer += Time.deltaTime;
                if (timer >= interval)
                {
                    timer = 0f;
                    Toggle();
                }
            }

            ApplyLamps();
        }

        /// <summary>切换红/绿显示</summary>
        public void Toggle() => SetAspect(IsGreen ? BasicSignalAspect.Red : BasicSignalAspect.Green);

        /// <summary>设置显示（同时重置自动计时，并立即刷新灯泡）</summary>
        public void SetAspect(BasicSignalAspect a)
        {
            aspect = a;
            timer = 0f;
            ApplyLamps();
        }

        /// <summary>把状态写到两个灯泡的材质上（发光球亮/灭）</summary>
        void ApplyLamps()
        {
            if (redLamp != null) redLamp.sharedMaterial = IsGreen ? redOff : redOn;
            if (greenLamp != null) greenLamp.sharedMaterial = IsGreen ? greenOn : greenOff;
        }
    }
}
