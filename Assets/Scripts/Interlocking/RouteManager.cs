using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// 联锁进路管理器（Demo核心）：
    /// 办理进路 → 检查区段空闲 → 道岔转换 → 进路锁闭 → 信号开放；
    /// 列车发车 → 逐区段占用/出清 → 到达后信号关闭、道岔解锁。
    /// </summary>
    public class RouteManager : MonoBehaviour
    {
        public static RouteManager Instance { get; private set; }

        [Header("进路表（由场景搭建脚本配置）")]
        public List<RouteDef> routes = new List<RouteDef>();

        [Header("列车")]
        public TrainController train;

        public RouteDef CurrentRoute { get; private set; }
        public bool RouteEstablished { get; private set; }
        public bool TrainRunning { get; private set; }

        void Awake() => Instance = this;

        /// <summary>办理进路（UI按钮调用，index为进路表下标）</summary>
        public void EstablishRoute(int index)
        {
            if (DriveModeManager.Instance != null && DriveModeManager.Instance.IsManual)
            { LogManager.Log("[联锁] 手动驾驶模式下无法办理进路，请先在「信号与列车联动」切回联锁自动"); return; }
            if (TrainRunning) { LogManager.Log("[联锁] 列车运行中，禁止办理进路"); return; }
            if (RouteEstablished) { LogManager.Log("[联锁] 已有进路建立，请先复位再办理"); return; }
            if (index < 0 || index >= routes.Count) return;
            StartCoroutine(EstablishRoutine(routes[index]));
        }

        IEnumerator EstablishRoutine(RouteDef route)
        {
            LogManager.Log($"[联锁] 开始办理进路：{route.routeName}");

            // 1. 检查进路内区段空闲
            foreach (var sid in route.sectionIds)
            {
                var sec = DeviceManager.Instance.Get<TrackSection>(sid);
                if (sec != null && sec.state == SectionState.Occupied)
                {
                    LogManager.Log($"[联锁] 办理失败：区段 {sec.deviceName} 占用中");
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

            CurrentRoute = route;
            RouteEstablished = true;
            string aspectName = route.aspect == SignalAspect.Green ? "绿灯" : "黄灯";
            LogManager.Log($"[联锁] 进路「{route.routeName}」建立完成，{sig?.deviceName} 开放{aspectName}，可以发车");
        }

        /// <summary>发车（UI按钮调用）</summary>
        public void DispatchTrain()
        {
            if (DriveModeManager.Instance != null && DriveModeManager.Instance.IsManual)
            { LogManager.Log("[联锁] 手动驾驶模式下无法发车，请先在「信号与列车联动」切回联锁自动"); return; }
            if (!RouteEstablished) { LogManager.Log("[行车] 进路未建立，无法发车"); return; }
            if (TrainRunning) { LogManager.Log("[行车] 列车已在运行中"); return; }
            if (train == null) { LogManager.Log("[行车] 列车未配置"); return; }
            StartCoroutine(DispatchRoutine());
        }

        IEnumerator DispatchRoutine()
        {
            TrainRunning = true;
            LogManager.Log($"[行车] 列车沿进路「{CurrentRoute.routeName}」发车");

            bool arrived = false;
            train.RunRoute(CurrentRoute, () => arrived = true);
            yield return new WaitUntil(() => arrived);

            // 列车到达：关闭信号、解锁道岔（区段已由列车逐段出清）
            var sig = DeviceManager.Instance.Get<SignalLight>(CurrentRoute.startSignalId);
            if (sig != null)
            {
                sig.SetAspect(SignalAspect.Red);
                sig.approachLocked = false;
            }
            foreach (var req in CurrentRoute.turnoutReqs)
            {
                var t = DeviceManager.Instance.Get<Turnout>(req.turnoutId);
                if (t != null) t.locked = false;
            }

            LogManager.Log($"[行车] 列车到达，进路「{CurrentRoute.routeName}」解锁，信号机关闭");
            CurrentRoute = null;
            RouteEstablished = false;
            TrainRunning = false;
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
            CurrentRoute = null;
            RouteEstablished = false;
            LogManager.Log("[系统] 全部设备已复位");
        }
    }
}
