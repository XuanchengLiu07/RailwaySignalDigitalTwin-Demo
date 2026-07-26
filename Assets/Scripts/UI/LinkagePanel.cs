using UnityEngine;
using UnityEngine.UI;

namespace RailTwin
{
    /// <summary>
    /// 第5栏目「信号与列车联动」面板：运行时绑定六分区——
    /// 驾驶模式 / 岔路选择 / 驾驶台（速度表+手柄+制动+ATP+折返）/
    /// 信号人工控制（X/S1/S2 变灯）/ 视角切换 / 联动遥测。
    /// 按钮事件全部运行时绑定，避免序列化委托丢失（沿用 SignalControlPanel 手法）。
    /// 遥测与灯位 0.2s 节流刷新（沿用 BasicHud 手法）。
    /// </summary>
    public class LinkagePanel : MonoBehaviour
    {
        [Header("驾驶模式")]
        public Button interlockBtn;
        public Button manualBtn;

        [Header("岔路选择")]
        public Button routeIBtn;
        public Button route1GBtn;

        [Header("驾驶台")]
        public Text speedText;
        public Text kmhText;
        public Slider throttle;
        public Button serviceBrakeBtn;
        public Button emergencyBtn;
        public Button resetBtn;
        public Toggle atpToggle;

        [Header("信号人工控制")]
        public Image[] sigDots;       // X/S1/S2 灯位指示
        public Button[] sigButtons;   // 变灯按钮

        [Header("视角切换")]
        public Button viewOrbitBtn;
        public Button viewChaseBtn;
        public Button viewCabBtn;

        [Header("遥测与分组")]
        public Text telemetryText;
        public CanvasGroup driveGroup;    // 手动模式可用块（岔路+驾驶台+遥测）
        public CanvasGroup signalGroup;   // 信号人工控制块

        [Header("演示案例按钮")]
        public Button[] demoCaseButtons;  // 5个演示案例按钮

        [Header("道岔状态指示")]
        public Text turnoutStatusText;    // 道岔就绪/未就绪指示

        [Header("按钮配色（与PanelManager一致）")]
        public Color normalColor = new Color(0.10f, 0.20f, 0.36f, 0.95f);
        public Color selectedColor = new Color(0.00f, 0.66f, 0.86f, 0.98f);

        static readonly Color C_Green = new Color(0.13f, 0.77f, 0.37f);
        static readonly Color C_Yellow = new Color(0.98f, 0.80f, 0.08f);
        static readonly Color C_Red = new Color(0.94f, 0.27f, 0.27f);

        TrainDriver driver;
        TrainCamera trainCam;
        SignalLight[] sigs;
        float refreshT;

        void Start()
        {
            driver = FindFirstObjectByType<TrainDriver>(FindObjectsInactive.Include);
            trainCam = FindFirstObjectByType<TrainCamera>();
            sigs = new[] { GetSignal("X"), GetSignal("S1"), GetSignal("S2") };

            interlockBtn.onClick.AddListener(() => DriveModeManager.Instance?.SetMode(ControlMode.Interlocking));
            manualBtn.onClick.AddListener(() => DriveModeManager.Instance?.SetMode(ControlMode.Manual));
            routeIBtn.onClick.AddListener(() => DriveModeManager.Instance?.SelectRoute(0));
            route1GBtn.onClick.AddListener(() => DriveModeManager.Instance?.SelectRoute(1));

            throttle.onValueChanged.AddListener(v => driver?.SetThrottle(v));
            serviceBrakeBtn.onClick.AddListener(() =>
            {
                if (driver == null) return;
                driver.SetThrottle(0f);
                throttle.SetValueWithoutNotify(0f);
            });
            emergencyBtn.onClick.AddListener(() =>
            {
                if (driver == null) return;
                driver.EmergencyBrake();
                throttle.SetValueWithoutNotify(0f);
            });
            resetBtn.onClick.AddListener(() => driver?.ResetToOrigin());
            atpToggle.onValueChanged.AddListener(v =>
            {
                if (driver != null) driver.atpEnabled = v;
                LogManager.Log(v ? "[ATP] 防护已开启（红灯前自动停车）" : "[ATP] 防护已关闭（可冒进，仅演示用途）");
            });

            viewOrbitBtn.onClick.AddListener(() => trainCam?.SetView(TrainCamera.ViewMode.Orbit));
            viewChaseBtn.onClick.AddListener(() => trainCam?.SetView(TrainCamera.ViewMode.Chase));
            viewCabBtn.onClick.AddListener(() => trainCam?.SetView(TrainCamera.ViewMode.Cab));

            for (int i = 0; i < sigButtons.Length; i++)
            {
                int k = i;
                sigButtons[i].onClick.AddListener(() =>
                {
                    if (DriveModeManager.Instance != null && DriveModeManager.Instance.IsManual && sigs[k] != null)
                        sigs[k].CycleAspect();
                });
            }

            if (driver != null) atpToggle.isOn = driver.atpEnabled;

            // 演示案例按钮绑定
            if (demoCaseButtons != null)
            {
                for (int i = 0; i < demoCaseButtons.Length; i++)
                {
                    int caseIdx = i;
                    if (demoCaseButtons[i] != null)
                        demoCaseButtons[i].onClick.AddListener(() => SetupDemoCase(caseIdx));
                }
            }

            LogManager.Log("[系统] 「信号与列车联动」面板就绪：联锁自动 / 手动驾驶 随时切换");
        }

        static SignalLight GetSignal(string id)
        {
            return DeviceManager.Instance != null ? DeviceManager.Instance.Get<SignalLight>(id) : null;
        }

        void Update()
        {
            // 数字键1~5 快捷触发演示案例（面板激活时有效）
            if (Input.GetKeyDown(KeyCode.Alpha1)) SetupDemoCase(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) SetupDemoCase(1);
            if (Input.GetKeyDown(KeyCode.Alpha3)) SetupDemoCase(2);
            if (Input.GetKeyDown(KeyCode.Alpha4)) SetupDemoCase(3);
            if (Input.GetKeyDown(KeyCode.Alpha5)) SetupDemoCase(4);

            refreshT += Time.deltaTime;
            if (refreshT < 0.2f) return;
            refreshT = 0f;
            Refresh();
        }

        void Refresh()
        {
            var mgr = DriveModeManager.Instance;
            bool manual = mgr != null && mgr.IsManual;

            // 模式按钮互斥高亮
            Tint(interlockBtn, !manual);
            Tint(manualBtn, manual);

            // 手动块淡入淡出 + 交互开关
            SetGroup(driveGroup, manual);
            SetGroup(signalGroup, manual);

            // 岔路按钮：仅手动且停车时可选
            bool canSelect = manual && driver != null && driver.CurrentSpeed < 0.1f && !driver.Finished;
            routeIBtn.interactable = canSelect;
            route1GBtn.interactable = canSelect;
            Tint(routeIBtn, mgr != null && mgr.SelectedRouteIndex == 0 && canSelect);
            Tint(route1GBtn, mgr != null && mgr.SelectedRouteIndex == 1 && canSelect);

            // 速度表 + 手柄同步（键盘W/S调速时保持滑条一致）
            float v = driver != null ? driver.CurrentSpeed : 0f;
            speedText.text = v.ToString("F1");
            kmhText.text = (v * 3.6f).ToString("F0") + " km/h";
            if (driver != null) throttle.SetValueWithoutNotify(driver.targetSpeed);

            // 信号灯位指示
            for (int i = 0; i < sigs.Length; i++)
            {
                if (sigs[i] == null || sigDots[i] == null) continue;
                sigDots[i].color = sigs[i].aspect switch
                {
                    SignalAspect.Green => C_Green,
                    SignalAspect.Yellow => C_Yellow,
                    _ => C_Red,
                };
            }

            // 道岔状态指示：优先显示前方防护对象与距离
            if (turnoutStatusText != null && driver != null)
            {
                if (driver.BlockedTurnout != null)
                {
                    turnoutStatusText.text = $"道岔防护：{driver.BlockedTurnout.deviceName}前 {driver.BlockedTurnoutDistance:F0}m";
                    turnoutStatusText.color = C_Yellow;
                }
                else
                {
                    bool ready = driver.TurnoutsReady;
                    turnoutStatusText.text = ready ? "道岔 ✓ 就绪" : "道岔 ✗ 未开通";
                    turnoutStatusText.color = ready ? C_Green : C_Red;
                }
            }

            // 联动遥测：列车运行客观反映信号/区段状态
            if (manual && driver != null && driver.Driving)
            {
                string secName = driver.CurrentSection != null ? driver.CurrentSection.deviceName : "——";
                string sigInfo = driver.NextSignal != null
                    ? $"前方 {driver.NextSignal.deviceName} · {driver.NextSignalDistance:F0}m · {AspectName(driver.NextSignal.aspect)}"
                    : "前方无信号机";
                string atpInfo = driver.atpEnabled
                    ? $"ATP防护中 · 限速 {(driver.AtpLimit >= 0f ? $"{driver.AtpLimit:F1}" : "—")} m/s · {driver.BrakeStatus}"
                    : "ATP已关闭（可冒进）";
                string turnoutInfo = driver.BlockedTurnout != null
                    ? $"道岔防护：{driver.BlockedTurnout.deviceName}未开通 · 距{driver.BlockedTurnoutDistance:F0}m，将在岔前停车"
                    : (driver.TurnoutsReady ? "道岔就绪" : "道岔未开通！");
                telemetryText.text = $"当前区段：{secName}\n{sigInfo}\n{atpInfo}\n{turnoutInfo}";
            }
            else
            {
                telemetryText.text = manual
                    ? "列车待命：选岔路 → 人工变灯 → 推手柄"
                    : "联锁自动模式：「信号控制」面板办理进路后列车自动运行\n（C键可切 跟随/驾驶室 视角随车观察）";
            }

            // 视角按钮高亮
            if (trainCam != null)
            {
                Tint(viewOrbitBtn, trainCam.Mode == TrainCamera.ViewMode.Orbit);
                Tint(viewChaseBtn, trainCam.Mode == TrainCamera.ViewMode.Chase);
                Tint(viewCabBtn, trainCam.Mode == TrainCamera.ViewMode.Cab);
            }
        }

        /// <summary>一键设置演示案例（供面板按钮/数字键/驾驶室仪表台调用）</summary>
        public void RunDemoCase(int caseIndex) => SetupDemoCase(caseIndex);

        /// <summary>
        /// 一键设置演示案例：复位列车 → 配置信号/道岔/ATP → 日志引导。
        /// 案例0=绿灯全程通行 案例1=ATP红灯防护停车 案例2=黄灯限速通过
        /// 案例3=ATP关闭冒进信号 案例4=道岔方向错误防护
        /// </summary>
        void SetupDemoCase(int caseIndex)
        {
            if (driver == null) return;
            var mgr = DriveModeManager.Instance;

            // 确保手动模式
            if (mgr != null && !mgr.IsManual)
                mgr.SetMode(ControlMode.Manual);

            // 复位列车
            driver.ResetToOrigin();

            switch (caseIndex)
            {
                case 0: // 绿灯全程通行（正确）
                    mgr?.SelectRoute(0); // I道直股
                    SetSignal("X", SignalAspect.Green);
                    SetSignal("S1", SignalAspect.Green);
                    SetSignal("S2", SignalAspect.Red);
                    driver.atpEnabled = true;
                    if (atpToggle != null) atpToggle.SetIsOnWithoutNotify(true);
                    LogManager.Log("[案例1] 绿灯全程通行：I道直股 → X绿 → S1绿 → 推手柄发车，全程绿灯畅行");
                    break;

                case 1: // ATP红灯防护停车（正确）
                    mgr?.SelectRoute(0); // I道直股
                    SetSignal("X", SignalAspect.Green);
                    SetSignal("S1", SignalAspect.Red);
                    SetSignal("S2", SignalAspect.Red);
                    driver.atpEnabled = true;
                    if (atpToggle != null) atpToggle.SetIsOnWithoutNotify(true);
                    LogManager.Log("[案例2] ATP红灯防护停车：I道直股 → X绿 → S1红 → 推手柄 → 观察ATP自动制动停在S1前");
                    break;

                case 2: // 黄灯限速通过（正确）
                    mgr?.SelectRoute(0); // I道直股
                    SetSignal("X", SignalAspect.Yellow);
                    SetSignal("S1", SignalAspect.Green);
                    SetSignal("S2", SignalAspect.Red);
                    driver.atpEnabled = true;
                    if (atpToggle != null) atpToggle.SetIsOnWithoutNotify(true);
                    LogManager.Log("[案例3] 黄灯限速通过：I道直股 → X黄 → S1绿 → 推手柄 → 观察ATP限速8m/s通过X");
                    break;

                case 3: // ATP关闭冒进信号（错误）
                    mgr?.SelectRoute(0); // I道直股
                    SetSignal("X", SignalAspect.Red);
                    SetSignal("S1", SignalAspect.Red);
                    SetSignal("S2", SignalAspect.Red);
                    driver.atpEnabled = false;
                    if (atpToggle != null) atpToggle.SetIsOnWithoutNotify(false);
                    LogManager.Log("[案例4] ATP关闭冒进信号：I道直股 → X红 → ATP已关闭 → 推手柄试验冒进 → 观察报警日志");
                    break;

                case 4: // 道岔方向错误防护（错误）
                    mgr?.SelectRoute(0); // I道直股
                    // 故意将道岔T1转到反位（与直股进路不匹配）
                    var t1 = DeviceManager.Instance?.Get<Turnout>("T1");
                    if (t1 != null && t1.position != TurnoutPosition.Reverse)
                    {
                        t1.locked = false;
                        t1.SwitchTo(TurnoutPosition.Reverse);
                    }
                    SetSignal("X", SignalAspect.Green);
                    SetSignal("S1", SignalAspect.Green);
                    driver.atpEnabled = true;
                    if (atpToggle != null) atpToggle.SetIsOnWithoutNotify(true);
                    LogManager.Log("[案例5] 道岔方向错误防护：道岔T1正在转反位（与直股不匹配）→ 推手柄发车 → 观察列车自动制动、停在未开通道岔前，绝不冲过");
                    break;
            }
        }

        void SetSignal(string id, SignalAspect aspect)
        {
            var sig = DeviceManager.Instance?.Get<SignalLight>(id);
            if (sig != null)
            {
                sig.SetAspect(aspect);
                sig.manualOverride = true;
            }
        }

        static string AspectName(SignalAspect a) => a switch
        {
            SignalAspect.Green => "绿灯",
            SignalAspect.Yellow => "黄灯",
            _ => "红灯",
        };

        void SetGroup(CanvasGroup g, bool on)
        {
            if (g == null) return;
            g.interactable = on;
            g.blocksRaycasts = on;
            g.alpha = on ? 1f : 0.35f;
        }

        void Tint(Button b, bool on)
        {
            if (b == null) return;
            var cb = b.colors;
            cb.normalColor = on ? selectedColor : normalColor;
            cb.highlightedColor = on ? selectedColor : Color.Lerp(normalColor, Color.white, 0.15f);
            cb.selectedColor = cb.highlightedColor;
            b.colors = cb;
        }
    }
}
