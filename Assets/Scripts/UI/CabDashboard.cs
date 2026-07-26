using UnityEngine;
using UnityEngine.UI;

namespace RailTwin
{
    /// <summary>
    /// 驾驶室仪表台（CabDashboard）：Cab 第一视角下的驾驶信息仪表条。
    /// 监听 TrainCamera.OnViewChanged：Cab 模式时显示自身并隐藏 PanelRoot，
    /// 非 Cab 模式时隐藏自身并恢复 PanelRoot。
    /// 0.2s 节流刷新速度/ATP限速/制动状态/前方信号/道岔状态。
    /// </summary>
    public class CabDashboard : MonoBehaviour
    {
        [Header("UI引用（由场景搭建脚本接线）")]
        public RectTransform dashboardRoot;   // 仪表台容器（用于SetActive）
        public Text speedText;                // 大字速度 m/s
        public Text kmhText;                  // km/h 换算
        public Text atpLimitText;             // ATP限速值
        public Text brakeStatusText;          // 制动状态
        public Slider throttleSlider;         // 牵引手柄
        public Text signalInfoText;           // 前方信号机信息
        public Image signalDot;               // 前方信号灯位圆点
        public Text sectionText;              // 当前区段
        public Text turnoutStatusText;        // 道岔状态
        public Toggle atpToggle;              // ATP开关
        public Button serviceBrakeBtn;        // 常用制动
        public Button emergencyBtn;           // 紧急制动
        public Button resetBtn;               // 折返复位

        [Header("岔路选择（驾驶室内可控制）")]
        public Button routeIBtn;              // I道直股
        public Button route1GBtn;             // 1G侧线
        public Text routeStateText;           // 当前进路/模式指示

        [Header("信号人工控制（驾驶室内可控制）")]
        public Image[] sigDots;               // X/S1/S2 灯位圆点
        public Button[] sigButtons;           // X/S1/S2 变灯按钮

        [Header("引用")]
        public GameObject panelRoot;          // 主面板容器（Cab时隐藏）

        [Header("按钮配色（与LinkagePanel一致）")]
        public Color normalColor = new Color(0.10f, 0.20f, 0.36f, 0.95f);
        public Color selectedColor = new Color(0.00f, 0.66f, 0.86f, 0.98f);

        static readonly Color C_Green = new Color(0.13f, 0.77f, 0.37f);
        static readonly Color C_Yellow = new Color(0.98f, 0.80f, 0.08f);
        static readonly Color C_Red = new Color(0.94f, 0.27f, 0.27f);
        static readonly Color C_Cyan = new Color(0.35f, 0.90f, 1f);
        static readonly Color C_TextSub = new Color(0.55f, 0.70f, 0.85f);

        TrainDriver driver;
        TrainCamera trainCam;
        LinkagePanel linkage;              // 演示案例入口（Cab下共享数字键1~5）
        SignalLight[] sigs;                // X/S1/S2
        float refreshT;
        bool wasCab;

        void Start()
        {
            driver = FindFirstObjectByType<TrainDriver>(FindObjectsInactive.Include);
            trainCam = FindFirstObjectByType<TrainCamera>();
            linkage = FindFirstObjectByType<LinkagePanel>(FindObjectsInactive.Include);
            sigs = new[] { GetSignal("X"), GetSignal("S1"), GetSignal("S2") };

            if (trainCam != null)
                trainCam.OnViewChanged += OnViewModeChanged;

            // 绑定驾驶操作
            if (throttleSlider != null)
                throttleSlider.onValueChanged.AddListener(v => driver?.SetThrottle(v));
            if (serviceBrakeBtn != null)
                serviceBrakeBtn.onClick.AddListener(() =>
                {
                    if (driver == null) return;
                    driver.SetThrottle(0f);
                    throttleSlider.SetValueWithoutNotify(0f);
                });
            if (emergencyBtn != null)
                emergencyBtn.onClick.AddListener(() =>
                {
                    if (driver == null) return;
                    driver.EmergencyBrake();
                    throttleSlider.SetValueWithoutNotify(0f);
                });
            if (resetBtn != null)
                resetBtn.onClick.AddListener(() => driver?.ResetToOrigin());
            if (atpToggle != null)
                atpToggle.onValueChanged.AddListener(v =>
                {
                    if (driver != null) driver.atpEnabled = v;
                });

            // 岔路选择（驾驶室内直接控制，非手动模式自动切手动）
            if (routeIBtn != null)
                routeIBtn.onClick.AddListener(() => SelectRouteFromCab(0));
            if (route1GBtn != null)
                route1GBtn.onClick.AddListener(() => SelectRouteFromCab(1));

            // 信号变灯（虽不属于驾驶室设备，但驾驶时需要按钮可达）
            if (sigButtons != null)
            {
                for (int i = 0; i < sigButtons.Length; i++)
                {
                    int k = i;
                    if (sigButtons[i] != null)
                        sigButtons[i].onClick.AddListener(() => CycleSignalFromCab(k));
                }
            }

            // 初始隐藏
            if (dashboardRoot != null) dashboardRoot.gameObject.SetActive(false);
        }

        static SignalLight GetSignal(string id)
        {
            return DeviceManager.Instance != null ? DeviceManager.Instance.Get<SignalLight>(id) : null;
        }

        /// <summary>驾驶室岔路选择：非手动模式先切手动（联锁列车运行中会被管理器拒绝并提示）</summary>
        void SelectRouteFromCab(int index)
        {
            var mgr = DriveModeManager.Instance;
            if (mgr == null) return;
            if (!mgr.IsManual) mgr.SetMode(ControlMode.Manual);
            mgr.SelectRoute(index);
        }

        /// <summary>驾驶室信号变灯：非手动模式先切手动，再循环变灯</summary>
        void CycleSignalFromCab(int k)
        {
            var mgr = DriveModeManager.Instance;
            if (mgr == null || sigs == null || k < 0 || k >= sigs.Length || sigs[k] == null) return;
            if (!mgr.IsManual) mgr.SetMode(ControlMode.Manual);
            if (mgr.IsManual) sigs[k].CycleAspect();
        }

        void OnDestroy()
        {
            if (trainCam != null)
                trainCam.OnViewChanged -= OnViewModeChanged;
        }

        void OnViewModeChanged(TrainCamera.ViewMode mode)
        {
            bool isCab = mode == TrainCamera.ViewMode.Cab;
            if (dashboardRoot != null) dashboardRoot.gameObject.SetActive(isCab);

            // Cab 模式时隐藏主面板，非 Cab 恢复
            if (panelRoot != null)
            {
                if (isCab)
                {
                    wasCab = panelRoot.activeSelf;
                    panelRoot.SetActive(false);
                }
                else if (wasCab)
                {
                    panelRoot.SetActive(true);
                    wasCab = false;
                }
            }
        }

        void Update()
        {
            if (dashboardRoot == null || !dashboardRoot.gameObject.activeSelf) return;

            // 驾驶室快捷键：G 循环切换岔路（面板隐藏时 LinkagePanel 的数字键失效，这里接管1~5）
            if (Input.GetKeyDown(KeyCode.G))
            {
                var mgr = DriveModeManager.Instance;
                if (mgr != null) SelectRouteFromCab(mgr.SelectedRouteIndex == 0 ? 1 : 0);
            }
            if (linkage != null)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) linkage.RunDemoCase(0);
                if (Input.GetKeyDown(KeyCode.Alpha2)) linkage.RunDemoCase(1);
                if (Input.GetKeyDown(KeyCode.Alpha3)) linkage.RunDemoCase(2);
                if (Input.GetKeyDown(KeyCode.Alpha4)) linkage.RunDemoCase(3);
                if (Input.GetKeyDown(KeyCode.Alpha5)) linkage.RunDemoCase(4);
            }

            refreshT += Time.deltaTime;
            if (refreshT < 0.15f) return;
            refreshT = 0f;
            RefreshDashboard();
        }

        void RefreshDashboard()
        {
            if (driver == null) return;

            float v = driver.CurrentSpeed;
            float limit = driver.AtpLimit;

            // 速度
            if (speedText != null)
            {
                speedText.text = v.ToString("F1");
                // 颜色编码：绿=正常 黄=ATP制动 红=紧急制动/停车
                if (driver.BrakeStatus == "紧急制动") speedText.color = C_Red;
                else if (driver.BrakeStatus == "ATP制动") speedText.color = C_Yellow;
                else if (v > 0.01f) speedText.color = C_Green;
                else speedText.color = Color.white;
            }
            if (kmhText != null) kmhText.text = (v * 3.6f).ToString("F0") + " km/h";

            // ATP限速
            if (atpLimitText != null)
            {
                if (!driver.atpEnabled)
                {
                    atpLimitText.text = "ATP 已关闭";
                    atpLimitText.color = C_Red;
                }
                else if (limit >= 0f && limit < driver.maxSpeed - 0.1f)
                {
                    atpLimitText.text = $"ATP限速 {limit:F1} m/s";
                    atpLimitText.color = limit < 1f ? C_Red : (limit < driver.yellowLimit ? C_Yellow : C_Cyan);
                }
                else
                {
                    atpLimitText.text = "ATP 防护中";
                    atpLimitText.color = C_Green;
                }
            }

            // 制动状态
            if (brakeStatusText != null)
            {
                brakeStatusText.text = driver.BrakeStatus;
                brakeStatusText.color = driver.BrakeStatus switch
                {
                    "紧急制动" => C_Red,
                    "ATP制动" => C_Yellow,
                    "道岔防护" => C_Yellow,
                    "正常" => C_Green,
                    _ => Color.white,
                };
            }

            // 手柄同步
            if (throttleSlider != null)
                throttleSlider.SetValueWithoutNotify(driver.targetSpeed);

            // 前方信号
            if (signalInfoText != null)
            {
                if (driver.NextSignal != null)
                    signalInfoText.text = $"{driver.NextSignal.deviceName} · {driver.NextSignalDistance:F0}m";
                else
                    signalInfoText.text = "前方无信号机";
            }
            if (signalDot != null && driver.NextSignal != null)
            {
                signalDot.color = driver.NextSignal.aspect switch
                {
                    SignalAspect.Green => C_Green,
                    SignalAspect.Yellow => C_Yellow,
                    _ => C_Red,
                };
            }

            // 区段
            if (sectionText != null)
                sectionText.text = driver.CurrentSection != null ? driver.CurrentSection.deviceName : "——";

            // 道岔状态：优先显示前方未开通道岔的防护距离
            if (turnoutStatusText != null)
            {
                if (driver.BlockedTurnout != null)
                {
                    turnoutStatusText.text = $"道岔防护 {driver.BlockedTurnoutDistance:F0}m";
                    turnoutStatusText.color = C_Yellow;
                }
                else
                {
                    turnoutStatusText.text = driver.TurnoutsReady ? "道岔 ✓" : "道岔 ✗";
                    turnoutStatusText.color = driver.TurnoutsReady ? C_Green : C_Red;
                }
            }

            // 岔路选择按钮：手动模式且停车可选，高亮当前进路
            var mgr = DriveModeManager.Instance;
            bool manual = mgr != null && mgr.IsManual;
            bool canSelect = manual && driver.CurrentSpeed < 0.1f && !driver.Finished;
            if (routeIBtn != null)
            {
                routeIBtn.interactable = canSelect;
                Tint(routeIBtn, canSelect && mgr.SelectedRouteIndex == 0);
            }
            if (route1GBtn != null)
            {
                route1GBtn.interactable = canSelect;
                Tint(route1GBtn, canSelect && mgr.SelectedRouteIndex == 1);
            }
            if (routeStateText != null)
            {
                routeStateText.text = !manual ? "联锁自动模式"
                    : mgr.SelectedRouteIndex == 0 ? "当前进路：I道直股"
                    : "当前进路：1G侧线";
                routeStateText.color = manual ? C_Cyan : C_TextSub;
            }

            // 信号灯位圆点
            if (sigs != null && sigDots != null)
            {
                for (int i = 0; i < sigs.Length && i < sigDots.Length; i++)
                {
                    if (sigs[i] == null || sigDots[i] == null) continue;
                    sigDots[i].color = sigs[i].aspect switch
                    {
                        SignalAspect.Green => C_Green,
                        SignalAspect.Yellow => C_Yellow,
                        _ => C_Red,
                    };
                }
            }

            // ATP开关同步
            if (atpToggle != null)
                atpToggle.SetIsOnWithoutNotify(driver.atpEnabled);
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
