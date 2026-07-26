using UnityEngine;
using UnityEngine.UI;
using UnityEditor;

namespace RailTwin.EditorTools
{
    /// <summary>场景搭建分部：五个功能面板内容（介绍/天气/交互/信号控制/信号与列车联动）。</summary>
    public static partial class DemoBuilder
    {
        // ================= 面板1：项目介绍 =================

        static GameObject BuildIntroPanel(RectTransform parent)
        {
            var content = MakePanel("Panel_Intro", parent, "项目介绍", out var panel);
            var body = MakeText("Body", content,
                "本Demo为《Unity数字孪生开发入门与实战》学习项目，基于 Unity 2022.3 + URP 构建。\n\n"
                + "【站场场景】\n"
                + "侧式站台小站：I道正线 + 1G侧线，1# / 2#道岔，进站信号机 X、出站信号机 S1 / S2，\n"
                + "接近区段 JG、道岔区段 1DG / 2DG、股道 IIG / 1G 共五个轨道区段。\n\n"
                + "【四大功能】\n"
                + "· 项目介绍：本面板，说明Demo构成与操作方式\n"
                + "· 今日天气：聚合数据API实时天气查询（书中第7章）\n"
                + "· 设备交互：点击信号机 / 道岔 / 轨道区段，查看属性与模拟物联数据（第8、9章）\n"
                + "· 信号控制：办理进路 → 道岔转换 → 信号开放 → 列车运行 → 区段占用/出清，完整联锁闭环\n\n"
                + "【联动演示区】（站场北侧直股，按 F10 飞至该机位）\n"
                + "红绿信号机每5秒自动交替：列车绿灯通行、红灯按目标-距离制动曲线平滑停车、\n"
                + "变绿重新启动——联锁逻辑雏形，与南站场的完整联锁进路形成入门→进阶对照。\n"
                + "空格：手动切换信号    A：自动交替开关    R：复位演示列车\n\n"
                + "【视角操作】\n"
                + "鼠标左键：点击设备查看属性    右键拖动：旋转视角\n"
                + "滚轮：缩放    中键拖动：平移视角",
                17, TextAnchor.UpperLeft, C_TextMain);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;
            body.lineSpacing = 1.25f;
            return panel;
        }

        // ================= 面板2：今日天气 =================

        static GameObject BuildWeatherPanel(RectTransform parent, WeatherService service)
        {
            var content = MakePanel("Panel_Weather", parent, "今日天气（聚合数据 API · 第7章）", out var panel);

            var input = MakeInput(content, "输入城市名，如：北京",
                new Vector2(0f, 1f), new Vector2(0.55f, 1f),
                new Vector2(0f, -58f), new Vector2(0f, -8f));
            var queryBtn = MakeButton("Btn_Query", content, "查询天气",
                new Vector2(0.58f, 1f), new Vector2(0.80f, 1f),
                new Vector2(0f, -58f), new Vector2(0f, -8f), C_Accent);

            var result = MakeText("Result", content, "", 18, TextAnchor.UpperLeft, C_TextMain);
            var rrt = (RectTransform)result.transform;
            rrt.offsetMin = new Vector2(4f, 0f);
            rrt.offsetMax = new Vector2(-4f, -76f);
            result.horizontalOverflow = HorizontalWrapMode.Wrap;
            result.verticalOverflow = VerticalWrapMode.Overflow;
            result.lineSpacing = 1.3f;

            var wp = panel.AddComponent<WeatherPanel>();
            wp.cityInput = input;
            wp.queryButton = queryBtn;
            wp.resultText = result;
            wp.weatherService = service;
            return panel;
        }

        // ================= 面板3：设备交互 =================

        static GameObject BuildInteractPanel(RectTransform parent)
        {
            var content = MakePanel("Panel_Interact", parent, "设备交互（射线点击 · 第8章 / 物联模拟 · 第9章）", out var panel);

            var title = MakeText("DevTitle", content, "设备属性", 24, TextAnchor.UpperLeft, C_TitleCyan, true);
            var trt = (RectTransform)title.transform;
            trt.offsetMin = new Vector2(4f, -60f);
            trt.offsetMax = new Vector2(-4f, -8f);

            var prop = MakeText("DevProp", content, "", 17, TextAnchor.UpperLeft, C_TextMain);
            var prt = (RectTransform)prop.transform;
            prt.offsetMin = new Vector2(4f, -300f);
            prt.offsetMax = new Vector2(-4f, -76f);
            prop.horizontalOverflow = HorizontalWrapMode.Wrap;
            prop.verticalOverflow = VerticalWrapMode.Overflow;
            prop.lineSpacing = 1.35f;

            var iot = MakeText("DevIoT", content, "", 17, TextAnchor.UpperLeft, new Color(0.55f, 0.95f, 0.70f));
            var irt = (RectTransform)iot.transform;
            irt.offsetMin = new Vector2(4f, -500f);
            irt.offsetMax = new Vector2(-4f, -316f);
            iot.horizontalOverflow = HorizontalWrapMode.Wrap;
            iot.verticalOverflow = VerticalWrapMode.Overflow;
            iot.lineSpacing = 1.35f;

            var ip = panel.AddComponent<InteractPanel>();
            ip.titleText = title;
            ip.propertyText = prop;
            ip.iotText = iot;
            return panel;
        }

        // ================= 面板4：信号控制 =================

        static GameObject BuildSignalControlPanel(RectTransform parent)
        {
            var content = MakePanel("Panel_Signal", parent, "信号控制（联锁进路 · Demo核心）", out var panel);

            var btnRoute1 = MakeButton("Btn_Route1", content, "办理 I道接车进路",
                new Vector2(0f, 1f), new Vector2(0.48f, 1f),
                new Vector2(0f, -56f), new Vector2(0f, -8f), C_Btn);
            var btnRoute2 = MakeButton("Btn_Route2", content, "办理 1G接车进路",
                new Vector2(0.52f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -56f), new Vector2(0f, -8f), C_Btn);
            var btnDispatch = MakeButton("Btn_Dispatch", content, "发 车",
                new Vector2(0f, 1f), new Vector2(0.48f, 1f),
                new Vector2(0f, -120f), new Vector2(0f, -72f),
                new Color(0.08f, 0.45f, 0.22f, 0.95f));
            var btnReset = MakeButton("Btn_Reset", content, "复 位",
                new Vector2(0.52f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -120f), new Vector2(0f, -72f),
                new Color(0.45f, 0.16f, 0.13f, 0.95f));

            var toggle = MakeToggle(content, "物联数据模拟（温度 / 电流 / 缺口）", true,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(4f, -166f), new Vector2(0f, -134f));

            var logLabel = MakeText("LogLabel", content, "—— 运行日志 ——",
                15, TextAnchor.MiddleCenter, C_TextSub);
            var lrt = (RectTransform)logLabel.transform;
            lrt.offsetMin = new Vector2(0f, -204f);
            lrt.offsetMax = new Vector2(0f, -174f);

            // 日志滚动区
            var logArea = MakeRect("LogArea", content,
                new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, -212f));
            var areaImg = logArea.gameObject.AddComponent<Image>();
            areaImg.color = new Color(0.02f, 0.05f, 0.09f, 0.95f);

            var viewport = MakeRect("Viewport", logArea,
                Vector2.zero, Vector2.one,
                new Vector2(10f, 10f), new Vector2(-10f, -10f));
            var vpImg = viewport.gameObject.AddComponent<Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0.01f);
            viewport.gameObject.AddComponent<RectMask2D>();

            var logContent = MakeRect("LogContent", viewport,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero);
            logContent.pivot = new Vector2(0.5f, 1f);
            var logText = logContent.gameObject.AddComponent<Text>();
            logText.font = UIFont;
            logText.fontSize = 15;
            logText.color = new Color(0.60f, 0.95f, 0.70f);
            logText.alignment = TextAnchor.UpperLeft;
            logText.horizontalOverflow = HorizontalWrapMode.Wrap;
            logText.verticalOverflow = VerticalWrapMode.Overflow;
            logText.lineSpacing = 1.2f;
            var fitter = logContent.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = logArea.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = logContent;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 30f;

            var scp = panel.AddComponent<SignalControlPanel>();
            scp.route1Button = btnRoute1;
            scp.route2Button = btnRoute2;
            scp.dispatchButton = btnDispatch;
            scp.resetButton = btnReset;
            scp.iotToggle = toggle;
            scp.logText = logText;
            scp.logScroll = scroll;
            return panel;
        }

        // ================= 面板5：信号与列车联动 =================

        static GameObject BuildLinkagePanel(RectTransform parent)
        {
            var content = MakePanel("Panel_Linkage", parent, "信号与列车联动（复兴号 CR400AF · 手动驾驶 · ATP防护 · 信号人工控制）", out var panel);

            // 三列布局（驾驶与信号块挂 CanvasGroup，联锁自动模式下淡灰锁定）
            var colL = MakeColumn(content, "ColL", 0f, 0.31f);
            var colM = MakeColumn(content, "ColM", 0.345f, 0.655f);
            var colR = MakeColumn(content, "ColR", 0.69f, 1f);
            var driveGroup = colM.gameObject.AddComponent<CanvasGroup>();
            var signalGroup = colR.gameObject.AddComponent<CanvasGroup>();

            // ---------- 左列：驾驶模式 / 岔路选择 / 视角切换 ----------
            MakeLabel(colL, "ModeLabel", "【驾驶模式】", 17, TextAnchor.MiddleLeft, C_TitleCyan, 0.05f, 0.95f, -10f, 28f, true);
            var btnInterlock = MakeButton("Btn_Interlock", colL, "联锁自动",
                new Vector2(0.05f, 1f), new Vector2(0.47f, 1f),
                new Vector2(0f, -92f), new Vector2(0f, -46f), C_Btn);
            var btnManual = MakeButton("Btn_Manual", colL, "手动驾驶",
                new Vector2(0.53f, 1f), new Vector2(0.95f, 1f),
                new Vector2(0f, -92f), new Vector2(0f, -46f),
                new Color(0.08f, 0.45f, 0.22f, 0.95f));

            MakeLabel(colL, "RouteLabel", "【岔路选择】", 17, TextAnchor.MiddleLeft, C_TitleCyan, 0.05f, 0.95f, -116f, 28f, true);
            var btnRouteI = MakeButton("Btn_RouteI", colL, "I道直股",
                new Vector2(0.05f, 1f), new Vector2(0.47f, 1f),
                new Vector2(0f, -198f), new Vector2(0f, -152f), C_Btn);
            var btnRoute1G = MakeButton("Btn_Route1G", colL, "1G侧线",
                new Vector2(0.53f, 1f), new Vector2(0.95f, 1f),
                new Vector2(0f, -198f), new Vector2(0f, -152f), C_Btn);

            MakeLabel(colL, "ViewLabel", "【视角切换】（C键循环）", 17, TextAnchor.MiddleLeft, C_TitleCyan, 0.05f, 0.95f, -222f, 28f, true);
            var btnViewOrbit = MakeButton("Btn_ViewOrbit", colL, "外部机位",
                new Vector2(0.05f, 1f), new Vector2(0.95f, 1f),
                new Vector2(0f, -300f), new Vector2(0f, -258f), C_Btn);
            var btnViewChase = MakeButton("Btn_ViewChase", colL, "列车跟随（第三视角）",
                new Vector2(0.05f, 1f), new Vector2(0.95f, 1f),
                new Vector2(0f, -350f), new Vector2(0f, -308f), C_Btn);
            var btnViewCab = MakeButton("Btn_ViewCab", colL, "驾驶室（第一视角）",
                new Vector2(0.05f, 1f), new Vector2(0.95f, 1f),
                new Vector2(0f, -400f), new Vector2(0f, -358f), C_Btn);

            // ---------- 左列下部：演示案例 ----------
            MakeLabel(colL, "CaseLabel", "【演示案例】", 17, TextAnchor.MiddleLeft, C_TitleCyan, 0.05f, 0.95f, -424f, 28f, true);
            string[] caseNames = {
                "● 1.绿灯通行",
                "● 2.ATP红灯停车",
                "● 3.黄灯限速",
                "● 4.冒进信号(错误)",
                "● 5.道岔防护(错误)"
            };
            var demoCaseButtons = new Button[5];
            for (int i = 0; i < 5; i++)
            {
                float yTop = -458f - i * 40f;
                Color caseColor = i < 3
                    ? new Color(0.08f, 0.30f, 0.45f, 0.95f)   // 正确案例深蓝
                    : new Color(0.40f, 0.12f, 0.12f, 0.95f);   // 错误案例深红
                demoCaseButtons[i] = MakeButton($"Btn_Case{i}", colL, caseNames[i],
                    new Vector2(0.05f, 1f), new Vector2(0.95f, 1f),
                    new Vector2(0f, yTop - 36f), new Vector2(0f, yTop), caseColor);
            }

            // 道岔状态指示
            var turnoutStatus = MakeLabel(colL, "TurnoutStatus", "道岔 ——",
                16, TextAnchor.MiddleLeft, C_TextSub, 0.05f, 0.95f, -672f, 28f, true);

            var hint = MakeLabel(colL, "Hint",
                "W/S调速 · B制动 · H隐藏面板 · C切视角 · 1~5演示案例",
                14, TextAnchor.UpperLeft, C_TextSub, 0.05f, 0.95f, -704f, 30f);
            hint.lineSpacing = 1.3f;

            // ---------- 中列：驾驶台 ----------
            MakeLabel(colM, "SpeedLabel", "【驾驶台】当前速度", 17, TextAnchor.MiddleLeft, C_TitleCyan, 0.05f, 0.95f, -10f, 26f, true);
            var speedText = MakeLabel(colM, "Speed", "0.0", 60, TextAnchor.MiddleCenter,
                new Color(0.35f, 0.95f, 0.70f), 0.05f, 0.55f, -44f, 96f, true);
            var kmhText = MakeLabel(colM, "KmH", "0 km/h", 20, TextAnchor.MiddleCenter, C_TextSub, 0.58f, 0.95f, -84f, 40f);

            MakeLabel(colM, "ThrottleLabel", "牵引手柄（目标速度 m/s）", 16, TextAnchor.MiddleLeft, C_TextMain, 0.05f, 0.95f, -158f, 26f);
            var throttle = MakeSlider(colM, 0f, 15f,
                new Vector2(0.08f, 1f), new Vector2(0.92f, 1f),
                new Vector2(0f, -226f), new Vector2(0f, -192f));

            var btnService = MakeButton("Btn_Service", colM, "常用制动",
                new Vector2(0.05f, 1f), new Vector2(0.32f, 1f),
                new Vector2(0f, -292f), new Vector2(0f, -244f), C_Btn);
            var btnEmergency = MakeButton("Btn_Emergency", colM, "紧急制动",
                new Vector2(0.36f, 1f), new Vector2(0.64f, 1f),
                new Vector2(0f, -292f), new Vector2(0f, -244f),
                new Color(0.45f, 0.16f, 0.13f, 0.95f));
            var btnReset = MakeButton("Btn_Reset", colM, "折返复位",
                new Vector2(0.68f, 1f), new Vector2(0.95f, 1f),
                new Vector2(0f, -292f), new Vector2(0f, -244f),
                new Color(0.08f, 0.45f, 0.22f, 0.95f));
            var atpToggle = MakeToggle(colM, "ATP 列车自动防护（红灯前自动停车）", true,
                new Vector2(0.05f, 1f), new Vector2(0.95f, 1f),
                new Vector2(0f, -344f), new Vector2(0f, -310f));

            // 联动遥测条
            var teleBg = MakeRect("TelemetryBg", colM,
                new Vector2(0.05f, 1f), new Vector2(0.95f, 1f),
                new Vector2(0f, -460f), new Vector2(0f, -364f));
            var tb = teleBg.gameObject.AddComponent<Image>();
            tb.color = new Color(0f, 0.9f, 1f, 0.08f);
            var telemetry = MakeText("Telemetry", teleBg, "", 16, TextAnchor.UpperLeft, new Color(0.60f, 0.95f, 0.70f));
            var trt = (RectTransform)telemetry.transform;
            trt.offsetMin = new Vector2(12f, 8f);
            trt.offsetMax = new Vector2(-12f, -8f);
            telemetry.horizontalOverflow = HorizontalWrapMode.Wrap;
            telemetry.lineSpacing = 1.3f;

            // ---------- 右列：信号人工控制 ----------
            MakeLabel(colR, "SigLabel", "【信号人工控制】（手动模式）", 17, TextAnchor.MiddleLeft, C_TitleCyan, 0.05f, 0.95f, -10f, 30f, true);
            string[] sigNames = { "进站信号机 X", "出站信号机 S1", "出站信号机 S2" };
            var sigDots = new Image[3];
            var sigButtons = new Button[3];
            for (int i = 0; i < 3; i++)
            {
                float yTop = -50f - i * 56f;
                MakeLabel(colR, $"SigName{i}", sigNames[i], 16, TextAnchor.MiddleLeft, C_TextMain, 0.05f, 0.42f, yTop, 46f);
                sigDots[i] = MakeDot(colR, $"Dot{i}",
                    new Vector2(0.47f, 1f), new Vector2(0.55f, 1f),
                    new Vector2(0f, yTop - 34f), new Vector2(0f, yTop - 12f));
                sigButtons[i] = MakeButton($"Btn_Sig{i}", colR, "变灯",
                    new Vector2(0.62f, 1f), new Vector2(0.95f, 1f),
                    new Vector2(0f, yTop - 46f), new Vector2(0f, yTop), C_Btn);
            }
            var note = MakeLabel(colR, "SigNote",
                "变灯循环：红 → 绿 → 黄 → 红\n切回联锁自动后全部复位红灯",
                15, TextAnchor.UpperLeft, C_TextSub, 0.05f, 0.95f, -232f, 76f);
            note.lineSpacing = 1.5f;

            // ---------- 接线 ----------
            var lp = panel.AddComponent<LinkagePanel>();
            lp.interlockBtn = btnInterlock;
            lp.manualBtn = btnManual;
            lp.routeIBtn = btnRouteI;
            lp.route1GBtn = btnRoute1G;
            lp.speedText = speedText;
            lp.kmhText = kmhText;
            lp.throttle = throttle;
            lp.serviceBrakeBtn = btnService;
            lp.emergencyBtn = btnEmergency;
            lp.resetBtn = btnReset;
            lp.atpToggle = atpToggle;
            lp.sigDots = sigDots;
            lp.sigButtons = sigButtons;
            lp.viewOrbitBtn = btnViewOrbit;
            lp.viewChaseBtn = btnViewChase;
            lp.viewCabBtn = btnViewCab;
            lp.telemetryText = telemetry;
            lp.driveGroup = driveGroup;
            lp.signalGroup = signalGroup;
            lp.demoCaseButtons = demoCaseButtons;
            lp.turnoutStatusText = turnoutStatus;
            lp.normalColor = C_Btn;
            lp.selectedColor = C_Accent;
            return panel;
        }

        // ================= 驾驶室仪表台 =================

        /// <summary>
        /// Cab视角下的驾驶仪表台（屏幕底部，双行）：
        /// 上行=控制行（岔路选择 + 信号人工变灯），下行=驾驶行（速度/手柄/制动/遥测）。
        /// 第一视角下无需切回面板即可完成 选岔路 → 变灯 → 驾驶 全流程。
        /// </summary>
        static GameObject BuildCabDashboard(RectTransform canvasRoot, GameObject panelRootGo)
        {
            var dashRoot = MakeRect("CabDashboard", canvasRoot,
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(16f, 48f), new Vector2(-16f, 268f));
            var dashBg = dashRoot.gameObject.AddComponent<Image>();
            dashBg.color = new Color(0.02f, 0.05f, 0.09f, 0.88f);

            // 顶部青色分隔线
            var topLine = MakeRect("TopLine", dashRoot,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                Vector2.zero, new Vector2(0f, -1f));
            var tlImg = topLine.gameObject.AddComponent<Image>();
            tlImg.color = new Color(0f, 0.9f, 1f, 0.35f);

            // ========== 上行：控制行 ==========
            var topRow = MakeRect("TopRow", dashRoot,
                new Vector2(0f, 0.5f), new Vector2(1f, 1f),
                new Vector2(12f, 2f), new Vector2(-12f, -4f));

            // ---- 岔路选择区 ----
            var zoneRoute = MakeRect("ZoneRoute", topRow,
                new Vector2(0f, 0f), new Vector2(0.33f, 1f),
                new Vector2(4f, 0f), new Vector2(-4f, 0f));
            MakeLabel(zoneRoute, "RouteLabel", "【岔路选择】 G键循环 · 1~5演示案例", 15,
                TextAnchor.MiddleLeft, C_TitleCyan, 0.02f, 0.98f, -4f, 24f, true);
            var cabBtnI = MakeButton("Btn_CabRouteI", zoneRoute, "I道直股",
                new Vector2(0.02f, 1f), new Vector2(0.49f, 1f),
                new Vector2(0f, -66f), new Vector2(0f, -34f), C_Btn);
            var cabBtn1G = MakeButton("Btn_CabRoute1G", zoneRoute, "1G侧线",
                new Vector2(0.51f, 1f), new Vector2(0.98f, 1f),
                new Vector2(0f, -66f), new Vector2(0f, -34f), C_Btn);
            var routeState = MakeLabel(zoneRoute, "RouteState", "当前进路：——", 14,
                TextAnchor.MiddleLeft, C_TextSub, 0.02f, 0.98f, -72f, 28f);

            // ---- 信号人工控制区 ----
            var zoneSig = MakeRect("ZoneSig", topRow,
                new Vector2(0.34f, 0f), new Vector2(1f, 1f),
                new Vector2(4f, 0f), new Vector2(-4f, 0f));
            MakeLabel(zoneSig, "SigLabel", "【信号人工控制】 点击变灯（红 → 绿 → 黄 → 红）", 15,
                TextAnchor.MiddleLeft, C_TitleCyan, 0.01f, 0.99f, -4f, 24f, true);
            string[] cabSigNames = { "X 进站", "S1 出站", "S2 出站" };
            var cabSigDots = new Image[3];
            var cabSigBtns = new Button[3];
            for (int i = 0; i < 3; i++)
            {
                float gx = 0.03f + i * 0.33f;
                MakeLabel(zoneSig, $"SigName{i}", cabSigNames[i], 14,
                    TextAnchor.MiddleLeft, C_TextMain, gx, gx + 0.19f, -36f, 26f);
                cabSigDots[i] = MakeDot(zoneSig, $"SigDot{i}",
                    new Vector2(gx + 0.20f, 1f), new Vector2(gx + 0.27f, 1f),
                    new Vector2(0f, -58f), new Vector2(0f, -38f));
                cabSigBtns[i] = MakeButton($"Btn_CabSig{i}", zoneSig, "变灯",
                    new Vector2(gx, 1f), new Vector2(gx + 0.29f, 1f),
                    new Vector2(0f, -100f), new Vector2(0f, -68f), C_Btn);
            }

            // ========== 下行：驾驶行 ==========
            var bottomRow = MakeRect("BottomRow", dashRoot,
                new Vector2(0f, 0f), new Vector2(1f, 0.5f),
                new Vector2(12f, 4f), new Vector2(-12f, -2f));

            // ---- 左区：速度 + ATP + 制动状态 ----
            var leftZone = MakeRect("LeftZone", bottomRow,
                new Vector2(0f, 0f), new Vector2(0.28f, 1f),
                new Vector2(4f, 2f), new Vector2(-4f, -2f));

            var spdText = MakeText("Speed", leftZone, "0.0", 48, TextAnchor.MiddleCenter,
                Color.white, true);
            var spdRt = (RectTransform)spdText.transform;
            spdRt.anchorMin = new Vector2(0f, 0.35f);
            spdRt.anchorMax = new Vector2(0.55f, 1f);
            spdRt.offsetMin = Vector2.zero;
            spdRt.offsetMax = Vector2.zero;

            var unitLabel = MakeText("Unit", leftZone, "m/s", 14, TextAnchor.MiddleLeft, C_TextSub);
            var ulRt = (RectTransform)unitLabel.transform;
            ulRt.anchorMin = new Vector2(0.55f, 0.55f);
            ulRt.anchorMax = new Vector2(1f, 0.85f);
            ulRt.offsetMin = Vector2.zero;
            ulRt.offsetMax = Vector2.zero;

            var kmhLabel = MakeText("KmH", leftZone, "0 km/h", 14, TextAnchor.MiddleLeft, C_TextSub);
            var khRt = (RectTransform)kmhLabel.transform;
            khRt.anchorMin = new Vector2(0.55f, 0.25f);
            khRt.anchorMax = new Vector2(1f, 0.55f);
            khRt.offsetMin = Vector2.zero;
            khRt.offsetMax = Vector2.zero;

            var atpText = MakeText("AtpLimit", leftZone, "ATP 防护中", 16, TextAnchor.MiddleLeft,
                new Color(0.13f, 0.77f, 0.37f));
            var atpRt = (RectTransform)atpText.transform;
            atpRt.anchorMin = new Vector2(0f, 0f);
            atpRt.anchorMax = new Vector2(0.55f, 0.35f);
            atpRt.offsetMin = Vector2.zero;
            atpRt.offsetMax = Vector2.zero;

            var brakeText = MakeText("BrakeStatus", leftZone, "停车", 14, TextAnchor.MiddleLeft, C_TextSub);
            var brkRt = (RectTransform)brakeText.transform;
            brkRt.anchorMin = new Vector2(0.55f, 0f);
            brkRt.anchorMax = new Vector2(1f, 0.28f);
            brkRt.offsetMin = Vector2.zero;
            brkRt.offsetMax = Vector2.zero;

            // ---- 中区：手柄 + 制动按钮 ----
            var midZone = MakeRect("MidZone", bottomRow,
                new Vector2(0.29f, 0f), new Vector2(0.68f, 1f),
                new Vector2(4f, 2f), new Vector2(-4f, -2f));

            var cabThrottle = MakeSlider(midZone, 0f, 15f,
                new Vector2(0.02f, 1f), new Vector2(0.98f, 1f),
                new Vector2(0f, -52f), new Vector2(0f, -14f));

            var svcBtn = MakeButton("Btn_Svc", midZone, "常用制动",
                new Vector2(0.02f, 0f), new Vector2(0.30f, 0f),
                new Vector2(0f, 4f), new Vector2(0f, 38f), C_Btn);
            var emgBtn = MakeButton("Btn_Emg", midZone, "紧急制动",
                new Vector2(0.35f, 0f), new Vector2(0.63f, 0f),
                new Vector2(0f, 4f), new Vector2(0f, 38f),
                new Color(0.45f, 0.16f, 0.13f, 0.95f));
            var rstBtn = MakeButton("Btn_Rst", midZone, "折返复位",
                new Vector2(0.68f, 0f), new Vector2(0.98f, 0f),
                new Vector2(0f, 4f), new Vector2(0f, 38f),
                new Color(0.08f, 0.45f, 0.22f, 0.95f));

            // ---- 右区：信号信息 + 区段 + ATP ----
            var rightZone = MakeRect("RightZone", bottomRow,
                new Vector2(0.69f, 0f), new Vector2(1f, 1f),
                new Vector2(4f, 2f), new Vector2(-4f, -2f));

            var sigInfo = MakeText("SigInfo", rightZone, "前方无信号机", 16, TextAnchor.MiddleLeft, C_TextMain);
            var siRt = (RectTransform)sigInfo.transform;
            siRt.anchorMin = new Vector2(0f, 0.55f);
            siRt.anchorMax = new Vector2(0.65f, 1f);
            siRt.offsetMin = Vector2.zero;
            siRt.offsetMax = Vector2.zero;

            var sigDot = MakeDot(rightZone, "SigDot",
                new Vector2(0.68f, 0.55f), new Vector2(0.76f, 0.55f),
                new Vector2(0f, 0f), new Vector2(0f, 32f));

            var secText = MakeText("Section", rightZone, "区段 ——", 14, TextAnchor.MiddleLeft, C_TextSub);
            var secRt = (RectTransform)secText.transform;
            secRt.anchorMin = new Vector2(0f, 0.15f);
            secRt.anchorMax = new Vector2(0.45f, 0.5f);
            secRt.offsetMin = Vector2.zero;
            secRt.offsetMax = Vector2.zero;

            var turnoutText = MakeText("Turnout", rightZone, "道岔 ✓", 14, TextAnchor.MiddleLeft,
                new Color(0.13f, 0.77f, 0.37f));
            var toRt = (RectTransform)turnoutText.transform;
            toRt.anchorMin = new Vector2(0.48f, 0.15f);
            toRt.anchorMax = new Vector2(0.80f, 0.5f);
            toRt.offsetMin = Vector2.zero;
            toRt.offsetMax = Vector2.zero;

            var cabAtpToggle = MakeToggle(rightZone, "ATP", true,
                new Vector2(0.80f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 8f), new Vector2(0f, 36f));

            // 接线 CabDashboard 组件
            var cd = dashRoot.gameObject.AddComponent<CabDashboard>();
            cd.dashboardRoot = dashRoot;
            cd.speedText = spdText;
            cd.kmhText = kmhLabel;
            cd.atpLimitText = atpText;
            cd.brakeStatusText = brakeText;
            cd.throttleSlider = cabThrottle;
            cd.signalInfoText = sigInfo;
            cd.signalDot = sigDot;
            cd.sectionText = secText;
            cd.turnoutStatusText = turnoutText;
            cd.atpToggle = cabAtpToggle;
            cd.serviceBrakeBtn = svcBtn;
            cd.emergencyBtn = emgBtn;
            cd.resetBtn = rstBtn;
            cd.routeIBtn = cabBtnI;
            cd.route1GBtn = cabBtn1G;
            cd.routeStateText = routeState;
            cd.sigDots = cabSigDots;
            cd.sigButtons = cabSigBtns;
            cd.normalColor = C_Btn;
            cd.selectedColor = C_Accent;
            cd.panelRoot = panelRootGo;

            return dashRoot.gameObject;
        }

        /// <summary>三列底板（半透明深蓝分组底）</summary>
        static RectTransform MakeColumn(Transform parent, string name, float xMin, float xMax)
        {
            var c = MakeRect(name, parent, new Vector2(xMin, 0f), new Vector2(xMax, 1f),
                new Vector2(4f, 0f), new Vector2(-4f, 0f));
            var img = c.gameObject.AddComponent<Image>();
            img.color = new Color(0.02f, 0.05f, 0.09f, 0.45f);
            return c;
        }

        /// <summary>顶对齐标签（yTop/height 为相对父顶部的负偏移）</summary>
        static Text MakeLabel(Transform parent, string name, string content, int size, TextAnchor anchor, Color color,
            float xMin, float xMax, float yTop, float height, bool bold = false)
        {
            var t = MakeText(name, parent, content, size, anchor, color, bold);
            var rt = (RectTransform)t.transform;
            rt.anchorMin = new Vector2(xMin, 1f);
            rt.anchorMax = new Vector2(xMax, 1f);
            rt.offsetMin = new Vector2(0f, yTop - height);
            rt.offsetMax = new Vector2(0f, yTop);
            return t;
        }

        /// <summary>信号灯位圆点（内置 Knob 圆点精灵，着色显示红/黄/绿）</summary>
        static Image MakeDot(Transform parent, string name,
            Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var rt = MakeRect(name, parent, aMin, aMax, oMin, oMax);
            var img = rt.gameObject.AddComponent<Image>();
            var knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            if (knob != null) img.sprite = knob;
            img.color = new Color(0.94f, 0.27f, 0.27f);
            return img;
        }

        /// <summary>牵引手柄滑条（深蓝轨道 + 青色填充 + 亮青手柄）</summary>
        static Slider MakeSlider(Transform parent, float min, float max,
            Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var rt = MakeRect("Slider", parent, aMin, aMax, oMin, oMax);
            var slider = rt.gameObject.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = min;

            var bg = MakeRect("Background", rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var bgImg = bg.gameObject.AddComponent<Image>();
            bgImg.color = new Color(0.08f, 0.14f, 0.24f, 0.95f);

            var fillArea = MakeRect("Fill Area", rt, Vector2.zero, Vector2.one, new Vector2(4f, 8f), new Vector2(-4f, -8f));
            var fill = MakeRect("Fill", fillArea, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            var fillImg = fill.gameObject.AddComponent<Image>();
            fillImg.color = C_Accent;

            var handleArea = MakeRect("Handle Slide Area", rt, Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, 0f));
            var handle = MakeRect("Handle", handleArea, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(-9f, -4f), new Vector2(9f, 4f));
            var handleImg = handle.gameObject.AddComponent<Image>();
            handleImg.color = C_TitleCyan;

            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImg;
            slider.direction = Slider.Direction.LeftToRight;
            return slider;
        }

        // ================= 输入框 / 开关 工厂 =================

        static InputField MakeInput(Transform parent, string placeholder,
            Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var rt = MakeRect("Input", parent, aMin, aMax, oMin, oMax);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(0.08f, 0.14f, 0.24f, 0.95f);
            var input = rt.gameObject.AddComponent<InputField>();

            var ph = MakeText("Placeholder", rt, placeholder, 16, TextAnchor.MiddleLeft, C_TextSub);
            ((RectTransform)ph.transform).offsetMin = new Vector2(12f, 0f);
            ((RectTransform)ph.transform).offsetMax = new Vector2(-12f, 0f);

            var txt = MakeText("Text", rt, "", 16, TextAnchor.MiddleLeft, C_TextMain);
            ((RectTransform)txt.transform).offsetMin = new Vector2(12f, 0f);
            ((RectTransform)txt.transform).offsetMax = new Vector2(-12f, 0f);
            txt.supportRichText = false;

            input.placeholder = ph;
            input.textComponent = txt;
            return input;
        }

        static Toggle MakeToggle(Transform parent, string label, bool isOn,
            Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var rt = MakeRect("Toggle", parent, aMin, aMax, oMin, oMax);
            var toggle = rt.gameObject.AddComponent<Toggle>();

            var boxRt = MakeRect("Box", rt,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, -12f), new Vector2(24f, 12f));
            var boxImg = boxRt.gameObject.AddComponent<Image>();
            boxImg.color = new Color(0.08f, 0.14f, 0.24f, 0.95f);

            var checkRt = MakeRect("Checkmark", boxRt,
                Vector2.zero, Vector2.one,
                new Vector2(4f, 4f), new Vector2(-4f, -4f));
            var checkImg = checkRt.gameObject.AddComponent<Image>();
            checkImg.color = C_Accent;

            var lbl = MakeText("Label", rt, label, 16, TextAnchor.MiddleLeft, C_TextMain);
            ((RectTransform)lbl.transform).offsetMin = new Vector2(34f, 0f);
            ((RectTransform)lbl.transform).offsetMax = new Vector2(0f, 0f);

            toggle.targetGraphic = boxImg;
            toggle.graphic = checkImg;
            toggle.isOn = isOn;
            return toggle;
        }
    }
}
