using System.Collections.Generic;
using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// 第六板块「高铁站控制室」：全屏 2D 调度图（OnGUI 屏幕空间绘制，不碰相机渲染路径）。
    /// 视图一「本站示意图」：区段三色光带/信号机灯位/道岔定反位/列车光点，
    /// 数据只读订阅 DeviceManager/RouteManager，与 3D 站场实时一致；
    /// 视图二「全线运行图」：NetworkSimulator 纯数据路网模拟，京津城际 4 站带弯道
    /// 上下行线网、多列车光点按时刻表移动、区间占/闲着色。
    /// 核心玩法「2D→3D 下钻联动」：点击图元自动切回第五板块 3D 联动视图并飞行定位，
    /// 用户接着用第五板块原有方式操作（办进路/发车/信号操控）。
    /// 自举挂载（RuntimeInitializeOnLoadMethod），Demo 场景与既有五面板零改动。
    /// F11 或右上角入口按钮开启，ESC/F11 退出。
    /// </summary>
    public class DispatchRoomPanel : MonoBehaviour
    {
        public static DispatchRoomPanel Instance { get; private set; }

        /// <summary>控制室是否开启</summary>
        public bool IsOpen { get; private set; }

        /// <summary>当前视图：0=本站示意图 1=全线运行图</summary>
        public int View { get; private set; }

        /// <summary>可点击图元热区（每帧 Repaint 重建，验证器可读取断言）</summary>
        public class Hotspot
        {
            public Rect rect;
            public int kind;            // 0=本站列车 1=区段/道岔 2=信号机 3=全线车站 4=全线列车
            public string id;
            public string label;
            public Vector3 worldPos;    // 下钻目标（本站元素为真实世界坐标，全线车站为站中心）
            public bool home;           // kind=3 时：是否为本站（有 3D 场景可下钻）
        }
        public readonly List<Hotspot> Hotspots = new List<Hotspot>();

        /// <summary>最近一次下钻目标（验证器断言用）</summary>
        public Vector3? LastDrillTarget { get; private set; }

        // ===== 数据与引用 =====
        StationLayoutData layout;
        Canvas canvas;
        CameraController camCtl;

        /// <summary>路网模拟器：从全局 Hub 订阅（与第七板块 3D 仿真同源）</summary>
        NetworkSimulator sim => NetworkSimHub.Instance != null ? NetworkSimHub.Instance.Sim : null;

        // ===== 绘制资源 =====
        Texture2D circleTex, glowTex;
        bool stylesReady;
        GUIStyle stTitle, stSub, stClock, stBtn, stName, stDim, stHint, stTrainNo, stToast;

        // 提示气泡（点击无 3D 对应的元素时）
        string toast;
        float toastUntil;

        // ===== 配色 =====
        static readonly Color C_Bg       = new Color(0.015f, 0.030f, 0.060f, 0.985f);
        static readonly Color C_Bar      = new Color(0.030f, 0.070f, 0.130f, 0.95f);
        static readonly Color C_Free     = new Color(0.30f, 0.34f, 0.38f);
        static readonly Color C_Locked   = new Color(0.95f, 0.96f, 0.97f);
        static readonly Color C_Occupied = new Color(0.94f, 0.25f, 0.25f);
        static readonly Color C_Green    = new Color(0.15f, 0.90f, 0.35f);
        static readonly Color C_Yellow   = new Color(0.98f, 0.80f, 0.10f);
        static readonly Color C_Red      = new Color(0.94f, 0.27f, 0.27f);
        static readonly Color C_Train    = new Color(1.00f, 0.72f, 0.15f);
        static readonly Color C_Down     = new Color(0.10f, 0.75f, 0.90f);
        static readonly Color C_Up       = new Color(0.07f, 0.42f, 0.58f);
        static readonly Color C_TextMain = new Color(0.92f, 0.96f, 1.00f);
        static readonly Color C_TextSub  = new Color(0.55f, 0.70f, 0.85f);
        static readonly Color C_Cyan     = new Color(0.35f, 0.90f, 1.00f);
        static readonly Color C_BtnOn    = new Color(0.00f, 0.66f, 0.86f, 0.98f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoSpawn()
        {
            if (Instance == null)
                new GameObject("DispatchRoom").AddComponent<DispatchRoomPanel>();
        }

        void Awake()
        {
            Instance = this;
            try { layout = StationLayoutLoader.Load(); }
            catch (System.Exception e) { Debug.LogWarning("[控制室] 站场数据加载失败：" + e.Message); }
            circleTex = MakeCircle(64, 10f);
            glowTex = MakeCircle(64, 2.2f);
        }

        void Update()
        {
            // 仿真时钟由 NetworkSimHub 统一推进（2D/3D 同源），此处不再 Tick

            if (Input.GetKeyDown(KeyCode.F11))
            {
                if (IsOpen) Close(); else Open();
            }
            if (IsOpen && Input.GetKeyDown(KeyCode.Escape)) Close();
        }

        /// <summary>开启控制室（隐藏 uGUI 大屏，全屏 2D 接管）</summary>
        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas != null) canvas.enabled = false;
            if (camCtl == null) camCtl = FindFirstObjectByType<CameraController>();
            LogManager.Log("[控制室] 第六板块「高铁站控制室」已开启：本站示意图/全线运行图，点击图元可下钻 3D 联动（F11/ESC 退出）");
        }

        /// <summary>关闭控制室（恢复 uGUI 大屏）</summary>
        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (canvas != null) canvas.enabled = true;
        }

        /// <summary>切换视图：0=本站示意图 1=全线运行图</summary>
        public void SetView(int v) => View = Mathf.Clamp(v, 0, 1);

        // ================= 下钻联动 =================

        /// <summary>
        /// 2D→3D 下钻：关闭控制室 → 切回第五板块「信号与列车联动」→ 相机飞行定位目标。
        /// 之后用户用第五板块原有方式继续操作（办进路/发车/信号操控）。
        /// </summary>
        public void DrillDown(Vector3 worldPos, string label)
        {
            Close();
            var pm = PanelManager.Instance;
            var tcam = FindFirstObjectByType<TrainCamera>();
            if (tcam != null && tcam.Mode != TrainCamera.ViewMode.Orbit)
                tcam.SetView(TrainCamera.ViewMode.Orbit);
            if (pm != null) pm.SwitchPanel(4);   // 第五板块（会触发预设机位飞行，随即被 FocusOn 接管）
            var cc = camCtl != null ? camCtl
                : (pm != null && pm.camController != null ? pm.camController : FindFirstObjectByType<CameraController>());
            if (cc != null) cc.FocusOn(worldPos, 30f);
            LastDrillTarget = worldPos;
            LogManager.Log($"[控制室] 下钻定位：{label} → 已切回「信号与列车联动」，可继续 3D 操作");
        }

        void OnHotspot(Hotspot hs)
        {
            switch (hs.kind)
            {
                case 0: // 本站列车
                case 1: // 区段
                case 2: // 信号机
                    DrillDown(hs.worldPos, hs.label);
                    break;
                case 3: // 全线车站：本站下钻，外站提示
                    if (hs.home)
                        DrillDown(hs.worldPos, hs.label + "（本站 3D 场景）");
                    else
                        ShowToast($"{hs.label}：3D 场景规划中，当前仅本站支持下钻");
                    break;
                case 4: // 全线仿真列车：无 3D 对应
                    ShowToast($"{hs.label}：路网仿真列车（纯数据），本站到发列车请点击本站示意图中的光点");
                    break;
            }
        }

        /// <summary>鼠标点击命中检测（使用上一帧 Repaint 记录的热区）</summary>
        void HandleClick()
        {
            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                for (int i = Hotspots.Count - 1; i >= 0; i--)
                    if (Hotspots[i].rect.Contains(e.mousePosition))
                    { OnHotspot(Hotspots[i]); e.Use(); return; }
            }
        }

        /// <summary>验证器用：模拟点击 GUI 屏幕坐标，命中热区则执行对应行为，返回是否命中</summary>
        public bool SimulateClickAt(Vector2 guiPos)
        {
            for (int i = Hotspots.Count - 1; i >= 0; i--)
                if (Hotspots[i].rect.Contains(guiPos)) { OnHotspot(Hotspots[i]); return true; }
            return false;
        }

        /// <summary>验证器用：取第一个本站列车热区的屏幕中心（无列车时返回 false）</summary>
        public bool TryGetTrainHotspotCenter(out Vector2 center)
        {
            foreach (var hs in Hotspots)
                if (hs.kind == 0) { center = hs.rect.center; return true; }
            center = default;
            return false;
        }

        void ShowToast(string msg)
        {
            toast = msg;
            toastUntil = Time.unscaledTime + 2.5f;
        }

        // ================= OnGUI 绘制 =================

        void OnGUI()
        {
            if (!IsOpen)
            {
                DrawEntry();
                return;
            }

            EnsureStyles();
            HandleClick();

            // 按钮控件必须全事件创建（IMGUI 按钮在 MouseDown 设 hotControl、MouseUp 才返回 true），
            // 否则点击判定失效——此前「全线运行图/退出」点不开即此因
            float w = Screen.width, h = Screen.height;
            DrawTopBar(w);

            if (Event.current.type != EventType.Repaint) return;

            Hotspots.Clear();

            // 全屏深色底
            var old = GUI.color;
            GUI.color = C_Bg;
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            GUI.color = old;

            var area = new Rect(28, 82, w - 56, h - 82 - 48);
            if (View == 0) DrawStation(area);
            else DrawNetwork(area);
            DrawBottomBar(w, h);
            DrawToast(w, h);
        }

        /// <summary>未开启时的浮动入口（右上角，现有「面板」按钮下方，不遮挡既有 UI）</summary>
        void DrawEntry()
        {
            if (PanelManager.Instance == null) return;   // 非主场景（无大屏）不显示入口
            if (HsrSimPanel.Instance != null && HsrSimPanel.Instance.IsOpen) return;   // 第七板块开启时不显示（模拟里不需要控制室入口）
            EnsureStyles();
            var r = new Rect(Screen.width - 152, 104, 136, 40);
            if (Event.current.type == EventType.Repaint)
            {
                GUI.color = new Color(0.00f, 0.55f, 0.75f, 0.92f);
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
            if (GUI.Button(r, "控制室 F11", stBtn))
                Open();
        }

        void DrawTopBar(float w)
        {
            // 纯绘制（DrawTexture/Label）限定 Repaint，避免非绘制事件报错
            if (Event.current.type == EventType.Repaint)
            {
                GUI.color = C_Bar;
                GUI.DrawTexture(new Rect(0, 0, w, 64), Texture2D.whiteTexture);
                GUI.color = Color.white;

                GUI.Label(new Rect(24, 6, 700, 32), "高铁站控制室 · 数字孪生站", stTitle);
                GUI.Label(new Rect(24, 38, 700, 20),
                    View == 0 ? "本站示意图：区段光带 / 信号机灯位 / 道岔位置 / 列车实时状态（与 3D 站场同步）"
                              : "全线运行图：京津城际（教学简化虚构版）· 上下行分线 · 列车按时刻表运行", stSub);
                GUI.Label(new Rect(w - 330, 8, 300, 26), System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), stClock);

                // 选中态垫高亮色块
                if (View == 0) { GUI.color = C_BtnOn; GUI.DrawTexture(new Rect(w - 470, 40, 110, 22), Texture2D.whiteTexture); GUI.color = Color.white; }
                if (View == 1) { GUI.color = C_BtnOn; GUI.DrawTexture(new Rect(w - 352, 40, 110, 22), Texture2D.whiteTexture); GUI.color = Color.white; }
            }

            // 按钮控件全事件创建（点击判定依赖 MouseDown/MouseUp）
            if (GUI.Button(new Rect(w - 470, 40, 110, 22), "本站示意图", stBtn)) View = 0;
            if (GUI.Button(new Rect(w - 352, 40, 110, 22), "全线运行图", stBtn)) View = 1;
            if (GUI.Button(new Rect(w - 126, 40, 100, 22), "退出 ESC", stBtn)) Close();
        }

        void DrawBottomBar(float w, float h)
        {
            GUI.color = C_Bar;
            GUI.DrawTexture(new Rect(0, h - 40, w, 40), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(0, h - 40, w, 40),
                "点击 列车 / 区段 / 信号机（全线图点 北京南站）→ 自动切回「信号与列车联动」3D 视图并飞行定位，可继续办进路/发车/信号操控      F11/ESC 退出",
                stHint);
        }

        void DrawToast(float w, float h)
        {
            if (string.IsNullOrEmpty(toast) || Time.unscaledTime > toastUntil) return;
            var r = new Rect(w / 2 - 260, h - 96, 520, 36);
            GUI.color = new Color(0.85f, 0.55f, 0.10f, 0.95f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(r, toast, stToast);
        }

        // ================= 视图一：本站示意图 =================

        void DrawStation(Rect r)
        {
            if (layout == null)
            {
                GUI.Label(r, "站场数据未加载", stTitle);
                return;
            }

            // 世界 X[-135,135] Z[+10,-18] → 屏幕（z 大者在上）
            float SX(float x) => r.x + (x + 135f) / 270f * r.width;
            float SY(float z) => r.y + (10f - z) / 28f * r.height;

            DrawGrid(r);

            // 站名标题
            GUI.Label(new Rect(r.x, r.y - 2, 400, 24), layout.stationName + " 站场示意", stName);

            // 纯视觉轨道（延伸线/斜股，暗灰细线）
            foreach (var rv in layout.railVisuals)
                DrawLine(new Vector2(SX(rv.from.x), SY(rv.from.z)),
                         new Vector2(SX(rv.to.x), SY(rv.to.z)), new Color(0.35f, 0.38f, 0.42f), 3f);

            // 区段光带（三色）+ 热区 + 名称
            foreach (var sd in layout.sections)
            {
                var sec = DeviceManager.Instance != null ? DeviceManager.Instance.Get<TrackSection>(sd.id) : null;
                var c = sec == null ? C_Free : sec.state switch
                {
                    SectionState.Locked => C_Locked,
                    SectionState.Occupied => C_Occupied,
                    _ => C_Free,
                };
                var a = new Vector2(SX(sd.from.x), SY(sd.from.z));
                var b = new Vector2(SX(sd.to.x), SY(sd.to.z));
                DrawLine(a, b, c, 9f);

                var mid = (a + b) * 0.5f;
                var nameRect = new Rect(mid.x - 70, mid.y - (sd.from.z >= -0.1f ? 30 : 12), 140, 18);
                GUI.Label(nameRect, sd.name, stDim);

                var hr = Rect.MinMaxRect(Mathf.Min(a.x, b.x) - 6, Mathf.Min(a.y, b.y) - 8,
                                         Mathf.Max(a.x, b.x) + 6, Mathf.Max(a.y, b.y) + 8);
                Hotspots.Add(new Hotspot
                {
                    rect = hr, kind = 1, id = sd.id, label = sd.name,
                    worldPos = new Vector3((sd.from.x + sd.to.x) * 0.5f, 0f, (sd.from.z + sd.to.z) * 0.5f),
                });
            }

            // 道岔（菱形 + 定/反位）+ 热区
            foreach (var td in layout.turnouts)
            {
                var t = DeviceManager.Instance != null ? DeviceManager.Instance.Get<Turnout>(td.id) : null;
                bool reverse = t != null && t.position == TurnoutPosition.Reverse;
                var p = new Vector2(SX(td.pos.x), SY(td.pos.z));
                DrawDiamond(p, 9f, reverse ? C_Yellow : C_Green);
                GUI.Label(new Rect(p.x - 50, p.y + 10, 100, 18),
                    $"{td.id} {(reverse ? "反位" : "定位")}", stDim);
                Hotspots.Add(new Hotspot
                {
                    rect = new Rect(p.x - 12, p.y - 12, 24, 24), kind = 1, id = td.id,
                    label = $"{td.name}（{(reverse ? "反位" : "定位")}）",
                    worldPos = new Vector3(td.pos.x, 0f, td.pos.z),
                });
            }

            // 信号机（圆点 + 灯位）+ 热区
            foreach (var sg in layout.signals)
            {
                var sig = DeviceManager.Instance != null ? DeviceManager.Instance.Get<SignalLight>(sg.id) : null;
                var c = sig == null ? C_Red : sig.aspect switch
                {
                    SignalAspect.Green => C_Green,
                    SignalAspect.Yellow => C_Yellow,
                    _ => C_Red,
                };
                var p = new Vector2(SX(sg.pos.x), SY(sg.pos.z));
                GUI.color = c;
                GUI.DrawTexture(new Rect(p.x - 8, p.y - 8, 16, 16), circleTex);
                GUI.color = Color.white;
                GUI.Label(new Rect(p.x - 40, p.y - 30, 80, 18), sg.id, stName);
                Hotspots.Add(new Hotspot
                {
                    rect = new Rect(p.x - 13, p.y - 13, 26, 26), kind = 2, id = sg.id,
                    label = $"{sg.name}（{AspectText(sig)}）",
                    worldPos = new Vector3(sg.pos.x, 1.5f, sg.pos.z),
                });
            }

            // 列车光点（琥珀 + 光晕）+ 热区：联锁自动与手动驾驶共用列车池
            if (RouteManager.Instance != null)
                foreach (var tr in RouteManager.Instance.trains)
                {
                    if (tr == null || !tr.gameObject.activeSelf) continue;
                    var wp = tr.transform.position;
                    var p = new Vector2(SX(wp.x), SY(wp.z));
                    GUI.color = new Color(C_Train.r, C_Train.g, C_Train.b, 0.35f);
                    GUI.DrawTexture(new Rect(p.x - 18, p.y - 18, 36, 36), glowTex);
                    GUI.color = C_Train;
                    GUI.DrawTexture(new Rect(p.x - 9, p.y - 9, 18, 18), circleTex);
                    GUI.color = Color.white;
                    GUI.Label(new Rect(p.x + 12, p.y - 10, 120, 18), "复兴号", stTrainNo);
                    Hotspots.Add(new Hotspot
                    {
                        rect = new Rect(p.x - 16, p.y - 16, 32, 32), kind = 0, id = "TRAIN",
                        label = $"复兴号列车（{wp.x:F0}m）", worldPos = wp,
                    });
                }

            // 图例
            float lx = r.xMax - 360, ly = r.yMax - 22;
            Legend(lx, ly, C_Free, "空闲"); Legend(lx + 70, ly, C_Locked, "锁闭");
            Legend(lx + 140, ly, C_Occupied, "占用"); Legend(lx + 210, ly, C_Train, "列车");
            Legend(lx + 280, ly, C_Green, "信号开放");
        }

        // ================= 视图二：全线运行图 =================

        void DrawNetwork(Rect r)
        {
            if (sim == null)
            {
                GUI.Label(r, "路网数据未加载", stTitle);
                return;
            }
            var net = sim.Net;

            // 路网 x[-120,1500] z[+95,-115] → 屏幕
            float SX(float x) => r.x + (x + 120f) / 1620f * r.width;
            float SY(float z) => r.y + (95f - z) / 210f * r.height;

            DrawGrid(r);
            GUI.Label(new Rect(r.x, r.y - 2, 500, 24),
                $"{net.lineName}  ·  仿真时钟 {sim.SimTime:F0}s", stName);

            // 上行线（底色）
            for (int i = 0; i < net.upPath.Count - 1; i++)
                DrawLine(new Vector2(SX(net.upPath[i].x), SY(net.upPath[i].z)),
                         new Vector2(SX(net.upPath[i + 1].x), SY(net.upPath[i + 1].z)), C_Up, 3f);
            // 下行线（底色）
            for (int i = 0; i < net.downPath.Count - 1; i++)
                DrawLine(new Vector2(SX(net.downPath[i].x), SY(net.downPath[i].z)),
                         new Vector2(SX(net.downPath[i + 1].x), SY(net.downPath[i + 1].z)), C_Down, 3f);

            // 占用区间红光带（沿下行线叠色，上下行方向各占其道——按列车方向分别叠加）
            foreach (var b in net.blocks)
            {
                if (!sim.BlockOccupied(b.blockId)) continue;
                var pts = sim.BlockPolyline(b.blockId, 24);
                for (int i = 0; i < pts.Count - 1; i++)
                    DrawLine(new Vector2(SX(pts[i].x), SY(pts[i].y)),
                             new Vector2(SX(pts[i + 1].x), SY(pts[i + 1].y)), C_Occupied, 4f);
            }

            // 车站节点（上下行之间）+ 站名 + 热区
            foreach (var s in net.stations)
            {
                var pd = EvalDown(s.stationId); var pu = EvalUp(s.stationId);
                var pmid = new Vector2((pd.x + pu.x) * 0.5f, (pd.y + pu.y) * 0.5f);
                var p = new Vector2(SX(pmid.x), SY(pmid.y));
                // 当前 3D 场景对应线网首站（教学简化：本站=下行起点站），其余站 3D 场景规划中
                bool isHome = ReferenceEquals(s, net.stations[0]);
                GUI.color = isHome ? C_Cyan : new Color(0.75f, 0.82f, 0.90f);
                GUI.DrawTexture(new Rect(p.x - 7, p.y - 7, 14, 14), circleTex);
                GUI.color = Color.white;
                var lbl = isHome ? $"{s.stationName}（本站）" : s.stationName;
                GUI.Label(new Rect(p.x - 60, p.y - 30, 120, 18), lbl, isHome ? stName : stDim);
                Hotspots.Add(new Hotspot
                {
                    rect = new Rect(p.x - 14, p.y - 14, 28, 28), kind = 3, id = s.stationId,
                    label = s.stationName + "站", home = isHome,
                    worldPos = new Vector3(0f, 0f, -4f),   // 本站 3D 场景中心
                });
            }

            // 列车光点 + 车次号 + 热区
            foreach (var t in sim.Trains)
            {
                var p = new Vector2(SX(t.pos.x), SY(t.pos.y));
                var c = t.Running ? C_Train : new Color(0.65f, 0.70f, 0.78f);
                GUI.color = new Color(c.r, c.g, c.b, 0.35f);
                GUI.DrawTexture(new Rect(p.x - 15, p.y - 15, 30, 30), glowTex);
                GUI.color = c;
                GUI.DrawTexture(new Rect(p.x - 8, p.y - 8, 16, 16), circleTex);
                GUI.color = Color.white;
                GUI.Label(new Rect(p.x + 11, p.y - 10, 200, 18),
                    $"{t.trainNo} {t.stateText} {t.locationText}", stTrainNo);
                Hotspots.Add(new Hotspot
                {
                    rect = new Rect(p.x - 14, p.y - 14, 28, 28), kind = 4, id = t.trainNo,
                    label = $"车次 {t.trainNo}", worldPos = Vector3.zero,
                });
            }

            // 图例
            float lx = r.xMax - 430, ly = r.yMax - 22;
            Legend(lx, ly, C_Down, "下行线"); Legend(lx + 90, ly, C_Up, "上行线");
            Legend(lx + 180, ly, C_Occupied, "区间占用"); Legend(lx + 280, ly, C_Train, "在途列车");
            Legend(lx + 370, ly, C_Cyan, "本站");
        }

        Vector2 EvalDown(string stationId) => EvalDir(stationId, 0);
        Vector2 EvalUp(string stationId) => EvalDir(stationId, 1);

        Vector2 EvalDir(string stationId, int dir)
        {
            foreach (var s in sim.Net.stations)
                if (s.stationId == stationId) return new Vector2(s.pos.x, s.pos.z + (dir == 0 ? 4f : -4f));
            return Vector2.zero;
        }

        // ================= 绘制工具 =================

        void DrawGrid(Rect r)
        {
            GUI.color = new Color(1f, 1f, 1f, 0.04f);
            for (int i = 1; i < 12; i++)
                GUI.DrawTexture(new Rect(r.x + r.width * i / 12f, r.y, 1, r.height), Texture2D.whiteTexture);
            for (int i = 1; i < 6; i++)
                GUI.DrawTexture(new Rect(r.x, r.y + r.height * i / 6f, r.width, 1), Texture2D.whiteTexture);
            GUI.color = Color.white;
            // 边框
            GUI.color = new Color(0.35f, 0.90f, 1f, 0.18f);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, 1), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.x, r.yMax - 1, r.width, 1), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.x, r.y, 1, r.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.xMax - 1, r.y, 1, r.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void Legend(float x, float y, Color c, string text)
        {
            GUI.color = c;
            GUI.DrawTexture(new Rect(x, y + 3, 12, 12), circleTex);
            GUI.color = Color.white;
            GUI.Label(new Rect(x + 16, y, 60, 18), text, stDim);
        }

        static void DrawLine(Vector2 a, Vector2 b, Color c, float width)
        {
            float len = Vector2.Distance(a, b);
            if (len < 0.5f) return;
            float angle = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, a);
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(a.x, a.y - width * 0.5f, len, width), Texture2D.whiteTexture);
            GUI.color = old;
            GUI.matrix = m;
        }

        static void DrawDiamond(Vector2 center, float half, Color c)
        {
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, center);
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(center.x - half * 0.72f, center.y - half * 0.72f, half * 1.44f, half * 1.44f), Texture2D.whiteTexture);
            GUI.color = old;
            GUI.matrix = m;
        }

        static Texture2D MakeCircle(int size, float hardness)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c)) / c;
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * hardness)));
                }
            t.Apply();
            return t;
        }

        static string AspectText(SignalLight sig)
        {
            if (sig == null) return "未知";
            return sig.aspect switch
            {
                SignalAspect.Green => "绿灯",
                SignalAspect.Yellow => "黄灯",
                _ => "红灯",
            };
        }

        void EnsureStyles()
        {
            if (stylesReady) return;
            stylesReady = true;
            stTitle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            stTitle.normal.textColor = C_TextMain;
            stSub = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleLeft };
            stSub.normal.textColor = C_Cyan;
            stClock = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleRight };
            stClock.normal.textColor = C_Cyan;
            stBtn = new GUIStyle(GUI.skin.button) { fontSize = 13, fontStyle = FontStyle.Bold };
            stBtn.normal.textColor = C_TextMain;
            stName = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            stName.normal.textColor = C_TextMain;
            stDim = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleCenter };
            stDim.normal.textColor = C_TextSub;
            stHint = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleCenter };
            stHint.normal.textColor = C_TextSub;
            stTrainNo = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            stTrainNo.normal.textColor = C_Train;
            stToast = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            stToast.normal.textColor = Color.white;
        }
    }
}
