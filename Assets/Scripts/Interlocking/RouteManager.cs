using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// 联锁进路管理器（多进路并发版）：
    /// 办理进路 → 敌对进路检查 → 区段空闲检查 → 道岔转换 → 进路锁闭 → 信号开放；
    /// 列车发车 → 逐区段占用/出清 → 到达后本进路信号关闭、道岔解锁。
    /// 敌对进路判定：共用任一区段，或共用道岔但要求位置不同。
    /// 同一进路同一时刻只允许一列车（站间闭塞简化模型），冲突的办理自动排队由 AutoDispatcher 负责。
    /// </summary>
    public class RouteManager : MonoBehaviour
    {
        public static RouteManager Instance { get; private set; }

        [Header("进路表（由场景搭建脚本配置）")]
        public List<RouteDef> routes = new List<RouteDef>();

        [Header("列车池（0=主列车，带手动驾驶）")]
        public List<TrainController> trains = new List<TrainController>();

        /// <summary>主列车（兼容字段：场景搭建/相机/验证器使用，约定=trains[0]）</summary>
        public TrainController train;

        /// <summary>一条活动进路：已办理（可能仍在转换道岔）/已建立/运行中</summary>
        public class ActiveRoute
        {
            public RouteDef route;
            public TrainController train;       // null=未发车
            public bool established;            // 进路建立完成（信号已开放）
            public bool running;                // 列车已发车
        }

        /// <summary>全部活动进路（按办理顺序）</summary>
        public readonly List<ActiveRoute> activeRoutes = new List<ActiveRoute>();

        // ===== 兼容属性（聚合语义，供 UI/验证器/模式管理器）=====
        public RouteDef CurrentRoute => activeRoutes.Count > 0 ? activeRoutes[0].route : null;
        public bool RouteEstablished => activeRoutes.Exists(a => a.established);
        public bool TrainRunning => activeRoutes.Exists(a => a.running);

        void Awake() => Instance = this;

        /// <summary>敌对进路判定：共用区段，或共用道岔但位置要求不同</summary>
        public static bool ConflictsWith(RouteDef a, RouteDef b)
        {
            foreach (var s in a.sectionIds)
                if (b.sectionIds.Contains(s)) return true;
            foreach (var ta in a.turnoutReqs)
                foreach (var tb in b.turnoutReqs)
                    if (ta.turnoutId == tb.turnoutId && ta.position != tb.position) return true;
            return false;
        }

        /// <summary>与全部活动进路的敌对检查</summary>
        public bool ConflictsWithActive(RouteDef route)
        {
            foreach (var ar in activeRoutes)
                if (ConflictsWith(ar.route, route)) return true;
            return false;
        }

        /// <summary>办理进路（UI按钮调用，index为进路表下标）</summary>
        public void EstablishRoute(int index)
        {
            if (DriveModeManager.Instance != null && DriveModeManager.Instance.IsManual)
            { LogManager.Log("[联锁] 手动驾驶模式下无法办理进路，请先在「信号与列车联动」切回联锁自动"); return; }
            if (index < 0 || index >= routes.Count) return;
            TryEstablish(routes[index]);
        }

        /// <summary>尝试办理进路（UI与自动调度共用）：敌对→拒绝并记录；受理→异步建立</summary>
        public bool TryEstablish(RouteDef route)
        {
            if (activeRoutes.Exists(a => a.route == route))
            { LogManager.Log($"[联锁] 进路「{route.routeName}」已在活动状态，请勿重复办理"); return false; }
            if (ConflictsWithActive(route))
            { LogManager.Log($"[联锁] 敌对进路防护：「{route.routeName}」与活动进路冲突，暂缓办理"); return false; }
            StartCoroutine(EstablishRoutine(route));
            return true;
        }

        IEnumerator EstablishRoutine(RouteDef route)
        {
            var ar = new ActiveRoute { route = route };
            activeRoutes.Add(ar);
            LogManager.Log($"[联锁] 开始办理进路：{route.routeName}");

            // 1. 检查进路内区段空闲
            foreach (var sid in route.sectionIds)
            {
                var sec = DeviceManager.Instance.Get<TrackSection>(sid);
                if (sec != null && sec.state == SectionState.Occupied)
                {
                    LogManager.Log($"[联锁] 办理失败：区段 {sec.deviceName} 占用中");
                    activeRoutes.Remove(ar);
                    yield break;
                }
            }

            // 2. 命令道岔转换到进路要求位置
            foreach (var req in route.turnoutReqs)
            {
                var t = DeviceManager.Instance.Get<Turnout>(req.turnoutId);
                if (t == null) continue;
                if (!t.CanSwitch)
                {
                    LogManager.Log($"[联锁] 办理失败：道岔 {t.deviceName} 被锁闭");
                    activeRoutes.Remove(ar);
                    yield break;
                }
                if (t.position != req.position)
                {
                    string posName = req.position == TurnoutPosition.Normal ? "定位" : "反位";
                    LogManager.Log($"[联锁] 道岔 {t.deviceName} 转换至{posName}...");
                    bool done = false, ok = false;
                    t.SwitchTo(req.position, r => { ok = r; done = true; });
                    yield return new WaitUntil(() => done);
                    if (!ok)
                    {
                        LogManager.Log($"[联锁] 办理失败：道岔 {t.deviceName} 转换失败");
                        activeRoutes.Remove(ar);
                        yield break;
                    }
                    LogManager.Log($"[联锁] 道岔 {t.deviceName} 已就位");
                }
            }

            // 3. 锁闭进路（道岔锁闭 + 区段白光带）
            foreach (var req in route.turnoutReqs)
            {
                var t = DeviceManager.Instance.Get<Turnout>(req.turnoutId);
                if (t != null) t.locked = true;
            }
            foreach (var sid in route.sectionIds)
            {
                var sec = DeviceManager.Instance.Get<TrackSection>(sid);
                if (sec != null) sec.SetState(SectionState.Locked);
            }

            // 4. 开放始端信号机
            var sig = DeviceManager.Instance.Get<SignalLight>(route.startSignalId);
            if (sig != null)
            {
                sig.SetAspect(route.aspect);
                sig.approachLocked = true;
            }

            ar.established = true;
            string aspectName = route.aspect == SignalAspect.Green ? "绿灯" : "黄灯";
            LogManager.Log($"[联锁] 进路「{route.routeName}」建立完成，{sig?.deviceName} 开放{aspectName}，可以发车");
        }

        /// <summary>发车（UI按钮调用）：取最早建立未发车的进路，分配空闲列车</summary>
        public void DispatchTrain() => DispatchTrain(null);

        /// <summary>发车（可指定用车）：preferred 空闲时优先使用，否则取首列空闲车</summary>
        public void DispatchTrain(TrainController preferred)
        {
            if (DriveModeManager.Instance != null && DriveModeManager.Instance.IsManual)
            { LogManager.Log("[联锁] 手动驾驶模式下无法发车，请先在「信号与列车联动」切回联锁自动"); return; }
            var ar = activeRoutes.Find(a => a.established && !a.running);
            if (ar == null) { LogManager.Log("[行车] 进路未建立，无法发车"); return; }
            var idle = preferred != null && !preferred.gameObject.activeSelf ? preferred : FindIdleTrain();
            if (idle == null) { LogManager.Log("[行车] 暂无空闲列车，请等待在途列车到达"); return; }
            StartCoroutine(DispatchRoutine(ar, idle));
        }

        /// <summary>找空闲列车（未激活即空闲）</summary>
        public TrainController FindIdleTrain()
        {
            foreach (var t in trains)
                if (t != null && !t.gameObject.activeSelf) return t;
            return null;
        }

        IEnumerator DispatchRoutine(ActiveRoute ar, TrainController tc)
        {
            ar.train = tc;
            ar.running = true;
            LogManager.Log($"[行车] 列车沿进路「{ar.route.routeName}」发车");

            bool arrived = false;
            tc.RunRoute(ar.route, () => arrived = true);
            yield return new WaitUntil(() => arrived);

            // 列车到达：关闭本进路信号、解锁本进路道岔（区段已由列车逐段出清）
            var sig = DeviceManager.Instance.Get<SignalLight>(ar.route.startSignalId);
            if (sig != null)
            {
                sig.SetAspect(SignalAspect.Red);
                sig.approachLocked = false;
            }
            foreach (var req in ar.route.turnoutReqs)
            {
                var t = DeviceManager.Instance.Get<Turnout>(req.turnoutId);
                if (t != null) t.locked = false;
            }

            LogManager.Log($"[行车] 列车到达，进路「{ar.route.routeName}」解锁，信号机关闭");
            activeRoutes.Remove(ar);
        }

        /// <summary>复位全部设备（UI按钮调用）</summary>
        public void ResetAll()
        {
            if (TrainRunning) { LogManager.Log("[系统] 列车运行中，无法复位"); return; }
            foreach (var d in DeviceManager.Instance.All)
            {
                if (d is TrackSection sec) sec.SetState(SectionState.Free);
                else if (d is Turnout t) t.locked = false;
                else if (d is SignalLight s)
                {
                    s.SetAspect(SignalAspect.Red);
                    s.approachLocked = false;
                    s.manualOverride = false;   // 清除人工变灯标记
                }
            }
            activeRoutes.Clear();
            LogManager.Log("[系统] 全部设备已复位");
        }
    }
}
