using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// 物联数据模拟器（对应书中第9章物联控制，纯软件实现）：
    /// 定时刷新各设备的箱盒温度、灯丝电流、道岔缺口等模拟数据，
    /// 超阈值时向日志推送报警。
    /// </summary>
    public class MockIoTManager : MonoBehaviour
    {
        public static MockIoTManager Instance { get; private set; }

        [Header("模拟开关与刷新间隔")]
        public bool simulationEnabled = true;
        public float interval = 2f;

        [Header("温度范围 ℃")]
        public float tempMin = 22f, tempMax = 42f;

        [Header("信号机灯丝电流 mA")]
        public float lampCurrentMin = 105f, lampCurrentMax = 145f;

        [Header("报警阈值")]
        public float tempAlarm = 40f;
        public float gapAlarm = 3.2f;

        float timer;
        readonly System.Collections.Generic.Dictionary<SignalDevice, bool> tempAlarmed = new System.Collections.Generic.Dictionary<SignalDevice, bool>();
        readonly System.Collections.Generic.Dictionary<SignalDevice, bool> gapAlarmed = new System.Collections.Generic.Dictionary<SignalDevice, bool>();

        void Awake() => Instance = this;

        void Update()
        {
            if (!simulationEnabled || DeviceManager.Instance == null) return;
            timer += Time.deltaTime;
            if (timer < interval) return;
            timer = 0f;
            Simulate();
        }

        void Simulate()
        {
            foreach (var d in DeviceManager.Instance.All)
            {
                // 温度缓慢漂移
                d.temperature = Mathf.Clamp(d.temperature + Random.Range(-0.8f, 0.8f), tempMin, tempMax);

                if (d is SignalLight sig)
                {
                    // 亮灯时有工作电流，灭灯接近零
                    sig.current = Random.Range(lampCurrentMin, lampCurrentMax);
                }
                else if (d is Turnout t)
                {
                    t.current = Random.Range(1.5f, 3f);
                    t.gapValue = Mathf.Clamp(t.gapValue + Random.Range(-0.15f, 0.15f), 0.5f, 4f);
                    bool gapOver = t.gapValue > gapAlarm;
                    gapAlarmed.TryGetValue(t, out bool gapWas);
                    if (gapOver && !gapWas)
                        LogManager.Log($"[报警] 道岔 {t.deviceName} 缺口 {t.gapValue:F1}mm 超限，请安排检修");
                    gapAlarmed[t] = gapOver;
                }
                else if (d is TrackSection sec)
                {
                    sec.current = sec.state == SectionState.Occupied
                        ? Random.Range(20f, 35f)
                        : Random.Range(0.2f, 1f);
                }

                bool tempOver = d.temperature > tempAlarm;
                tempAlarmed.TryGetValue(d, out bool tempWas);
                if (tempOver && !tempWas)
                    LogManager.Log($"[报警] {d.deviceName} 箱盒温度 {d.temperature:F1}℃ 偏高");
                tempAlarmed[d] = tempOver;
            }
        }
    }
}
