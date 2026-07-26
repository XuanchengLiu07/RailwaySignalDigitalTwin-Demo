using UnityEngine;
using UnityEngine.UI;

namespace RailTwin
{
    /// <summary>
    /// 今日天气面板（对应书中第7章）：
    /// 输入城市名查询聚合数据天气，显示实时天气与未来三天预报。
    /// </summary>
    public class WeatherPanel : MonoBehaviour
    {
        public InputField cityInput;
        public Button queryButton;
        public Text resultText;
        public WeatherService weatherService;

        void Start()
        {
            queryButton.onClick.AddListener(Query);
            resultText.text = "输入城市名（如：北京），点击「查询天气」或按 F9 获取实时天气。";
        }

        /// <summary>执行天气查询（按钮/F9快捷键共用）</summary>
        public void Query()
        {
            string city = string.IsNullOrWhiteSpace(cityInput.text) ? "北京" : cityInput.text.Trim();
            resultText.text = $"正在查询 {city} 的天气...";
            weatherService.Query(city, OnResult);
        }

        void OnResult(WeatherData data, string error)
        {
            if (error != null)
            {
                resultText.text = error;
                return;
            }
            var rt = data.result.realtime;
            string txt = $"城市：{data.result.city}\n"
                + $"天气：{rt.info}\n"
                + $"温度：{rt.temperature} ℃\n"
                + $"湿度：{rt.humidity} %\n"
                + $"风向：{rt.direct}    风力：{rt.power}\n"
                + $"空气质量 AQI：{rt.aqi}\n\n—— 未来三天预报 ——\n";
            int n = Mathf.Min(3, data.result.future.Count);
            for (int i = 0; i < n; i++)
            {
                var f = data.result.future[i];
                txt += $"{f.date}    {f.weather}    {f.temperature}\n";
            }
            resultText.text = txt;
        }
    }
}
