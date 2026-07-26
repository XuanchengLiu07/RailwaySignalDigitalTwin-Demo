using System;
using UnityEngine;
using UnityEngine.UI;

namespace RailTwin
{
    /// <summary>大屏时钟：每秒刷新当前时间。</summary>
    public class Clock : MonoBehaviour
    {
        public Text text;
        float timer;

        void Update()
        {
            timer += Time.deltaTime;
            if (timer < 1f) return;
            timer = 0f;
            if (text != null) text.text = DateTime.Now.ToString("yyyy-MM-dd  HH:mm:ss");
        }
    }
}
