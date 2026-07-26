using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace RailTwin
{
    /// <summary>
    /// 天气服务（对应书中第7章，聚合数据「简单天气」API）。
    /// 复用书籍配套数据类 WeatherData/Result/Realtime/Future/Wid 解析JSON。
    /// API Key 申请：https://www.juhe.cn （书中第7章有申请流程）
    /// </summary>
    public class WeatherService : MonoBehaviour
    {
        [Header("聚合数据-简单天气 API Key（默认使用书中配套Key，可换成自己申请的）")]
        public string apiKey = "f4ca8263e4aa57926bd6ebfc043bf0ac";

        const string Url = "https://apis.juhe.cn/simpleWeather/query";

        public void Query(string city, System.Action<WeatherData, string> callback)
        {
            if (string.IsNullOrWhiteSpace(apiKey) || apiKey.Contains("填写"))
            {
                callback?.Invoke(null, "未配置 API Key：\n请选中场景中的 WeatherService 对象，\n在 Api Key 字段填入聚合数据「简单天气」密钥。");
                return;
            }
            StartCoroutine(QueryRoutine(city, callback));
        }

        IEnumerator QueryRoutine(string city, System.Action<WeatherData, string> callback)
        {
            string url = $"{Url}?city={UnityWebRequest.EscapeURL(city)}&key={apiKey}";
            using (var req = UnityWebRequest.Get(url))
            {
                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    callback?.Invoke(null, $"网络请求失败：{req.error}");
                    yield break;
                }

                WeatherData data = null;
                try
                {
                    data = JsonUtility.FromJson<WeatherData>(req.downloadHandler.text);
                }
                catch (System.Exception e)
                {
                    callback?.Invoke(null, $"数据解析失败：{e.Message}");
                    yield break;
                }

                if (data == null)
                    callback?.Invoke(null, "数据解析失败：返回为空");
                else if (data.error_code != 0)
                    callback?.Invoke(null, $"查询失败：{data.reason}（错误码 {data.error_code}）");
                else
                    callback?.Invoke(data, null);
            }
        }
    }
}
