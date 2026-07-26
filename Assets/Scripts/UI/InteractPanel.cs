using UnityEngine;
using UnityEngine.UI;

namespace RailTwin
{
    /// <summary>
    /// 设备交互面板：显示选中设备的属性与模拟物联数据，定时刷新。
    /// </summary>
    public class InteractPanel : MonoBehaviour
    {
        public Text titleText;
        public Text propertyText;
        public Text iotText;

        SignalDevice current;
        float timer;

        void Start() => Refresh();

        public void ShowDevice(SignalDevice device)
        {
            current = device;
            timer = 1f;
            Refresh();
        }

        void Update()
        {
            if (current == null) return;
            timer += Time.deltaTime;
            if (timer >= 0.5f)
            {
                timer = 0f;
                Refresh();
            }
        }

        void Refresh()
        {
            if (titleText == null) return;
            if (current == null)
            {
                titleText.text = "设备属性";
                propertyText.text = "点击场景中的信号机 / 道岔 / 轨道区段查看设备属性";
                iotText.text = "";
                return;
            }
            titleText.text = current.deviceName;
            propertyText.text = current.GetPropertyText();
            iotText.text = "—— 模拟物联监测 ——\n" + current.GetIoTText();
        }
    }
}
