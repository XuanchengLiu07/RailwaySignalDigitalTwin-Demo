using System;

namespace RailTwin
{
    /// <summary>
    /// 全局运行日志：各系统调用 Log()，大屏日志面板订阅 OnLog 显示。
    /// </summary>
    public static class LogManager
    {
        public const int MaxLines = 200;

        public static event Action<string> OnLog;

        public static void Log(string msg)
        {
            string line = $"[{DateTime.Now:HH:mm:ss}] {msg}";
            OnLog?.Invoke(line);
            UnityEngine.Debug.Log(line);
        }
    }
}
