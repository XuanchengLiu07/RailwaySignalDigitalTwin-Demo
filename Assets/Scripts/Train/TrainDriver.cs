using System.Collections.Generic;
using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// 手动驾驶控制器（第5栏目「信号与列车联动」核心）：
    /// 沿所选岔路的进路路径手动走行，手柄给目标速度；
    /// ATP防护按 目标-距离制动曲线 v=√(2·a·d) 在红灯前自动停车（故障导向安全，
    /// 与北侧演示区 BasicSignalTrainLink 同一公式），黄灯限速，可关闭试验冒进报警。
    /// 与 TrainController（联锁自动走行）天然互斥：本组件仅在手动驾驶模式激活。
    /// 键盘：W/S 或 ↑/↓ 调速，B 紧急制动。
    /// </summary>
    public class TrainDriver : MonoBehaviour
    {
        [Header("驾驶手柄")]
        public float targetSpeed;            // 目标速度 m/s（面板滑条/键盘）
        public float maxSpeed = 15f;
        public float accel = 1.2f;           // 牵引加速度 m/s²
        public float serviceBrake = 2.2f;    // 常用制动减速度
        public float emergencyDecel = 4.5f;  // 紧急制动减速度

        [Header("ATP防护")]
        public bool atpEnabled = true;
        public float atpDecel = 1.6f;        // 制动曲线减速度（≤常用制动，留舒适余量）
        public float stopMargin = 8f;        // 红灯前停车余量 m
        public float yellowLimit = 8f;       // 黄灯限速 m/s

        [Header("道岔防护")]
        public float turnoutMargin = 12f;    // 未开通道岔前停车余量 m

        public float CurrentSpeed { get; private set; }
        public bool Driving { get; private set; }        // 已激活（手动模式已选岔路）
        public bool Finished { get; private set; }       // 到达东端终点
        public int RouteIndex { get; private set; }
        public SignalLight NextSignal { get; private set; }
        public float NextSignalDistance { get; private set; } = -1f;
        public TrackSection CurrentSection => tc != null ? tc.CurrentSection : null;

        /// <summary>当前ATP限速值（m/s），供UI显示</summary>
        public float AtpLimit { get; private set; } = -1f;

        /// <summary>制动状态描述（"正常"/"ATP制动"/"紧急制动"/"停车"），供UI显示</summary>
        public string BrakeStatus { get; private set; } = "停车";

        /// <summary>道岔方向是否与当前进路匹配（false=道岔防护介入）</summary>
        public bool TurnoutsReady { get; private set; } = true;

        /// <summary>前方最近一架未开通（位置不符或转换中）的道岔，供UI显示</summary>
        public Turnout BlockedTurnout { get; private set; }

        /// <summary>与未开通道岔的距离 m（-1=前方道岔均开通）</summary>
        public float BlockedTurnoutDistance { get; private set; } = -1f;

        TrainController tc;
        List<Vector3> path;
        List<string> sectionIds;
        List<TurnoutReq> turnoutReqs;                 // 当前进路的道岔位置要求
        int seg;                                       // 当前前往的路径点下标
        bool emergency;
        bool turnoutWarned;                            // 道岔报警只报一次
        readonly HashSet<string> overrunLogged = new HashSet<string>();

        void Awake() => tc = GetComponent<TrainController>();

        /// <summary>设置手柄目标速度（面板滑条/键盘）；给非零手柄即缓解紧急制动。
        /// 道岔未开通不再硬阻断，改由 Update 中的距离防护在道岔前自动制动停车</summary>
        public void SetThrottle(float v)
        {
            targetSpeed = Mathf.Clamp(v, 0f, maxSpeed);
            if (v > 0.01f) emergency = false;
        }

        /// <summary>选择岔路并激活列车（手动模式）。返回 false = 走行中拒绝</summary>
        public bool SelectRoute(int index)
        {
            if (Driving && CurrentSpeed > 0.1f)
            {
                LogManager.Log("[驾驶] 列车走行中，禁止变更岔路");
                return false;
            }
            var rm = RouteManager.Instance;
            if (rm == null || index < 0 || index >= rm.routes.Count) return false;
            var route = rm.routes[index];
            RouteIndex = index;
            path = route.trainPath;
            sectionIds = route.sectionIds;
            turnoutReqs = route.turnoutReqs;

            // 道岔转换到岔路要求位置（演示用，不锁闭）
            foreach (var req in route.turnoutReqs)
            {
                var t = DeviceManager.Instance.Get<Turnout>(req.turnoutId);
                if (t != null && t.position != req.position)
                {
                    t.locked = false;
                    t.SwitchTo(req.position);
                    LogManager.Log($"[驾驶] 道岔 {t.deviceName} 转换至{(req.position == TurnoutPosition.Normal ? "定位" : "反位")}");
                }
            }

            GuideSections();

            // 列车激活至西端起点
            gameObject.SetActive(true);
            transform.position = path[0];
            if (path.Count > 1)
            {
                Vector3 dir = path[1] - path[0];
                if (dir.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(dir);
            }
            seg = 1;
            CurrentSpeed = 0f; targetSpeed = 0f;
            emergency = false; Finished = false; Driving = true;
            turnoutWarned = false; TurnoutsReady = true;
            BlockedTurnout = null; BlockedTurnoutDistance = -1f;
            overrunLogged.Clear();
            NextSignal = null; NextSignalDistance = -1f;
            tc.LeaveSection();
            LogManager.Log($"[驾驶] 已选择{(index == 0 ? "I道直股" : "1G侧线")}，列车于西端起点待命");
            return true;
        }

        /// <summary>紧急制动</summary>
        public void EmergencyBrake()
        {
            if (!Driving || Finished) return;
            emergency = true;
            targetSpeed = 0f;
            LogManager.Log("[驾驶] 紧急制动！");
        }

        /// <summary>折返复位：回西端起点，进路区段重新亮白光带引导</summary>
        public void ResetToOrigin()
        {
            if (!Driving || path == null) return;
            if (CurrentSpeed > 0.1f)
            {
                LogManager.Log("[驾驶] 列车走行中，无法折返");
                return;
            }
            tc.LeaveSection();
            transform.position = path[0];
            if (path.Count > 1)
            {
                Vector3 dir = path[1] - path[0];
                if (dir.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(dir);
            }
            seg = 1;
            CurrentSpeed = 0f; targetSpeed = 0f;
            emergency = false; Finished = false;
            overrunLogged.Clear();
            GuideSections();
            LogManager.Log("[驾驶] 列车折返，回到西端始发端");
        }

        /// <summary>退出手动模式：出清区段、恢复空闲、隐藏列车</summary>
        public void ExitManual()
        {
            Driving = false; Finished = false; emergency = false;
            CurrentSpeed = 0f; targetSpeed = 0f;
            NextSignal = null; NextSignalDistance = -1f;
            BlockedTurnout = null; BlockedTurnoutDistance = -1f;
            if (tc != null) tc.LeaveSection();
            if (sectionIds != null)
            {
                foreach (var sid in sectionIds)
                {
                    var sec = DeviceManager.Instance.Get<TrackSection>(sid);
                    if (sec != null) sec.SetState(SectionState.Free);
                }
            }
            gameObject.SetActive(false);
        }

        /// <summary>进路区段亮白光带作走行引导</summary>
        void GuideSections()
        {
            if (sectionIds == null) return;
            foreach (var sid in sectionIds)
            {
                var sec = DeviceManager.Instance.Get<TrackSection>(sid);
                if (sec != null && sec.state != SectionState.Occupied) sec.SetState(SectionState.Locked);
            }
        }

        /// <summary>检查当前进路所有道岔位置是否与要求匹配</summary>
        bool CheckTurnouts()
        {
            if (turnoutReqs == null || turnoutReqs.Count == 0) return true;
            foreach (var req in turnoutReqs)
            {
                var t = DeviceManager.Instance.Get<Turnout>(req.turnoutId);
                if (t != null && t.position != req.position) return false;
            }
            return true;
        }

        void Update()
        {
            if (!Driving || Finished) return;

            // 键盘手柄：W/S 或 ↑/↓ 调速，B 紧急制动
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))
                SetThrottle(targetSpeed + 6f * Time.deltaTime);
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))
                targetSpeed = Mathf.Max(0f, targetSpeed - 8f * Time.deltaTime);
            if (Input.GetKeyDown(KeyCode.B)) EmergencyBrake();

            // 道岔方向验证 + 距离防护：前方道岔未开通时按制动曲线在岔前停车（故障导向安全）
            TurnoutsReady = CheckTurnouts();
            float turnoutLimit = ComputeTurnoutLimit();
            if (BlockedTurnout != null)
            {
                if (!turnoutWarned)
                {
                    turnoutWarned = true;
                    LogManager.Log($"[防护] 前方{BlockedTurnout.deviceName}未开通，已自动制动，将在道岔前停车（距{BlockedTurnoutDistance:F0}m）");
                }
            }
            else if (TurnoutsReady) turnoutWarned = false;

            float sigLimit = ComputeAtpLimit();
            float limit = Mathf.Min(sigLimit, turnoutLimit);
            AtpLimit = limit;
            float desired = emergency ? 0f : Mathf.Min(targetSpeed, limit);
            // 已压在未开通道岔上（距离≤余量）：按紧急制动率尽快停下，绝不滑过
            bool hardStop = BlockedTurnout != null &&
                BlockedTurnout.transform.position.x - turnoutMargin - transform.position.x <= 0f;
            float rate = desired > CurrentSpeed ? accel
                : (emergency || hardStop ? emergencyDecel : serviceBrake);
            CurrentSpeed = Mathf.MoveTowards(CurrentSpeed, desired, rate * Time.deltaTime);
            if (CurrentSpeed < 0.01f && desired <= 0f) CurrentSpeed = 0f;

            // 更新制动状态描述
            if (emergency) BrakeStatus = "紧急制动";
            else if (CurrentSpeed < 0.01f && targetSpeed <= 0.01f) BrakeStatus = "停车";
            else if (BlockedTurnout != null && turnoutLimit < targetSpeed - 0.1f) BrakeStatus = "道岔防护";
            else if (sigLimit < targetSpeed - 0.1f && atpEnabled) BrakeStatus = "ATP制动";
            else if (CurrentSpeed > 0.01f) BrakeStatus = "正常";
            else BrakeStatus = "停车";

            if (CurrentSpeed > 0f) Move(CurrentSpeed * Time.deltaTime);
            UpdateTelemetry();
        }

        /// <summary>
        /// ATP限速：前方红灯 → 目标-距离制动曲线 v=√(2·a·d)（d≤0 停车）；
        /// 黄灯 → 限速；绿灯 → 不限。ATP关闭时仅做冒进检测并报警。
        /// </summary>
        float ComputeAtpLimit()
        {
            // ATP关闭：不限速，仅做冒进检测（必须在前方信号检索之前——越过后信号不再"前方"）
            if (!atpEnabled)
            {
                CheckOverrun();
                return maxSpeed;
            }

            var sig = FindNextSignal();
            if (sig == null) return maxSpeed;
            float d = sig.transform.position.x - stopMargin - transform.position.x;

            switch (sig.aspect)
            {
                case SignalAspect.Red:
                    if (d <= 0f) return 0f;
                    return Mathf.Min(maxSpeed, Mathf.Sqrt(2f * atpDecel * d));
                case SignalAspect.Yellow:
                    return Mathf.Min(maxSpeed, yellowLimit);
                default:
                    return maxSpeed;
            }
        }

        /// <summary>
        /// 道岔防护限速：前方最近一架未开通道岔（位置与进路不符或转换中）→
        /// 目标-距离制动曲线 v=√(2·a·d)，保证在岔前 turnoutMargin 米停稳；
        /// 已压在岔上（d≤0）限速0。与信号ATP同构，冲不出错误道岔。
        /// </summary>
        float ComputeTurnoutLimit()
        {
            var bt = FindBlockedTurnout();
            BlockedTurnout = bt;
            BlockedTurnoutDistance = bt != null
                ? Mathf.Max(0f, bt.transform.position.x - transform.position.x)
                : -1f;
            if (bt == null) return maxSpeed;
            float d = bt.transform.position.x - turnoutMargin - transform.position.x;
            if (d <= 0f) return 0f;
            return Mathf.Min(maxSpeed, Mathf.Sqrt(2f * atpDecel * d));
        }

        /// <summary>前方最近一架未开通道岔（位置不符/转换中，含车底2m容差）；均开通返回null</summary>
        Turnout FindBlockedTurnout()
        {
            if (turnoutReqs == null) return null;
            float x = transform.position.x;
            Turnout best = null;
            float bestX = float.MaxValue;
            foreach (var req in turnoutReqs)
            {
                var t = DeviceManager.Instance.Get<Turnout>(req.turnoutId);
                if (t == null) continue;
                if (!t.IsSwitching && t.position == req.position) continue;   // 已开通
                float sx = t.transform.position.x;
                if (sx > x - 2f && sx < bestX) { best = t; bestX = sx; }
            }
            return best;
        }

        /// <summary>ATP关闭时的冒进检测：列车越过任一红灯信号机即报警（每架只报一次）</summary>
        void CheckOverrun()
        {
            string exitId = RouteIndex == 0 ? "S1" : "S2";
            float x = transform.position.x;
            foreach (var id in new[] { "X", exitId })
            {
                var s = DeviceManager.Instance.Get<SignalLight>(id);
                if (s == null || s.aspect != SignalAspect.Red || overrunLogged.Contains(id)) continue;
                if (x >= s.transform.position.x)
                {
                    overrunLogged.Add(id);
                    LogManager.Log($"[ATP] 警告：列车冒进信号 {s.deviceName}！（ATP已关闭）");
                }
            }
        }

        /// <summary>前方信号机表：X@-48（进站）、S1/S2@+46（出站，按所选股道），取运行方向最近一架</summary>
        SignalLight FindNextSignal()
        {
            string exitId = RouteIndex == 0 ? "S1" : "S2";
            float x = transform.position.x;
            SignalLight best = null;
            float bestX = float.MaxValue;
            foreach (var id in new[] { "X", exitId })
            {
                var s = DeviceManager.Instance.Get<SignalLight>(id);
                if (s == null) continue;
                float sx = s.transform.position.x;
                if (sx > x + 0.5f && sx < bestX) { best = s; bestX = sx; }
            }
            return best;
        }

        void UpdateTelemetry()
        {
            NextSignal = FindNextSignal();
            NextSignalDistance = NextSignal != null
                ? Mathf.Max(0f, NextSignal.transform.position.x - transform.position.x)
                : -1f;
        }

        /// <summary>沿路径推进 dist 米，逐段平滑转向，同步区段占用</summary>
        void Move(float dist)
        {
            while (dist > 0f && seg < path.Count)
            {
                Vector3 target = path[seg];
                Vector3 to = target - transform.position;
                float remain = to.magnitude;
                if (remain <= dist)
                {
                    transform.position = target;
                    dist -= remain;
                    seg++;
                }
                else
                {
                    transform.position += to / remain * dist;
                    dist = 0f;
                }
                if (seg < path.Count)
                {
                    Vector3 dir = path[seg] - transform.position;
                    if (dir.sqrMagnitude > 0.001f)
                        transform.rotation = Quaternion.Slerp(transform.rotation,
                            Quaternion.LookRotation(dir), 6f * Time.deltaTime);
                }
            }
            tc.RefreshSection(sectionIds);

            if (seg >= path.Count)
            {
                Finished = true;
                CurrentSpeed = 0f; targetSpeed = 0f;
                tc.LeaveSection();
                LogManager.Log("[驾驶] 列车到达东端终点，可点击「折返复位」回始发端");
            }
        }
    }
}
