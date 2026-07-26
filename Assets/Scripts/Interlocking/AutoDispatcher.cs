using System.Collections.Generic;
using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// 固定交路自动发车（调度自动化的最小形态）：
    /// 按时刻表自动办理进路并发车；与活动进路敌对时自动排队等待（追踪运行）。
    /// P2 单站双车验证用；P3 路网版将由 TimetableRunner 读取 LineNetworkData 替代。
    /// </summary>
    public class AutoDispatcher : MonoBehaviour
    {
        [System.Serializable]
        public class ScheduleItem
        {
            public float departTime;    // 自调度启动的仿真秒
            public int routeIndex;      // RouteManager.routes 下标
            public string label;        // 车次名（日志用）
        }

        [Header("时刻表（按发车时间升序）")]
        public List<ScheduleItem> schedule = new List<ScheduleItem>();

        [Header("运行开关")]
        public bool autoStart = false;
        public float retryInterval = 2f;    // 排队重试间隔（秒）

        float t0 = -1f;
        int next;
        float lastTry = -99f;

        /// <summary>启动调度（可由验证器/面板调用，重置时钟与进度）</summary>
        public void StartDispatch()
        {
            t0 = Time.time;
            next = 0;
            lastTry = -99f;
            autoStart = true;
            LogManager.Log($"[调度] 自动调度开始，时刻表共 {schedule.Count} 班");
        }

        void Update()
        {
            if (!autoStart || t0 < 0f) return;
            var rm = RouteManager.Instance;
            if (rm == null || next >= schedule.Count) return;

            float t = Time.time - t0;
            var item = schedule[next];
            if (t < item.departTime || t - lastTry < retryInterval) return;
            lastTry = t;

            if (item.routeIndex < 0 || item.routeIndex >= rm.routes.Count)
            { LogManager.Log($"[调度] {item.label} 进路下标越界({item.routeIndex})，跳过"); next++; return; }

            var route = rm.routes[item.routeIndex];
            var ar = rm.activeRoutes.Find(a => a.route == route);

            if (ar == null)
            {
                // 未办理：尝试办理（敌对→拒绝，下轮重试即排队）
                if (rm.TryEstablish(route))
                    LogManager.Log($"[调度] {item.label} 到点（{item.departTime:F0}s），办理进路「{route.routeName}」");
                else
                    LogManager.Log($"[调度] {item.label} 排队等待：「{route.routeName}」与活动进路敌对");
                return;
            }
            if (!ar.established) return;    // 道岔转换中，等待
            if (ar.running) { next++; return; }

            rm.DispatchTrain();
            if (ar.running)
            {
                float delay = t - item.departTime;
                LogManager.Log(delay > 1f
                    ? $"[调度] {item.label} 已发车（排队 {delay:F0}s）"
                    : $"[调度] {item.label} 正点发车");
                next++;
            }
            // 无空闲列车→下轮重试
        }
    }
}
