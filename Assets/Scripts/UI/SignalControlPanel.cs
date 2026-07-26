using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace RailTwin
{
    /// <summary>
    /// 信号控制面板：进路办理、发车、复位、物联模拟开关与运行日志。
    /// 按钮事件在运行时绑定，避免序列化委托丢失。
    /// </summary>
    public class SignalControlPanel : MonoBehaviour
    {
        [Header("操作按钮")]
        public Button route1Button;    // I道接车进路
        public Button route2Button;    // 1G接车进路
        public Button dispatchButton;  // 发车
        public Button resetButton;     // 复位
        public Toggle iotToggle;       // 物联模拟开关

        [Header("日志显示")]
        public Text logText;
        public ScrollRect logScroll;

        readonly StringBuilder logBuffer = new StringBuilder();
        int lineCount;

        void Start()
        {
            route1Button.onClick.AddListener(() => RouteManager.Instance.EstablishRoute(0));
            route2Button.onClick.AddListener(() => RouteManager.Instance.EstablishRoute(1));
            dispatchButton.onClick.AddListener(() => RouteManager.Instance.DispatchTrain());
            resetButton.onClick.AddListener(() => RouteManager.Instance.ResetAll());

            iotToggle.isOn = MockIoTManager.Instance.simulationEnabled;
            iotToggle.onValueChanged.AddListener(v => MockIoTManager.Instance.simulationEnabled = v);

            LogManager.OnLog += AppendLog;
            LogManager.Log("[系统] 轨道交通信号数字孪生Demo已就绪，请办理进路开始演示");
        }

        void OnDestroy() => LogManager.OnLog -= AppendLog;

        void AppendLog(string line)
        {
            logBuffer.AppendLine(line);
            lineCount++;
            if (lineCount > LogManager.MaxLines)
            {
                logBuffer.Remove(0, logBuffer.Length / 2);
                lineCount /= 2;
            }
            logText.text = logBuffer.ToString();
            Canvas.ForceUpdateCanvases();
            if (logScroll != null) logScroll.verticalNormalizedPosition = 0f;
        }
    }
}
