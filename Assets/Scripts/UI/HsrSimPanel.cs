using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RailTwin
{
    /// <summary>
    /// 第七板块「仿真高铁模拟」：纯观看的真实高铁运行体验。
    /// 3D 全线场景为主（两列 CR400AF 对开、真实高铁站、接触网与沿线风景），
    /// 2D 全线图为辅助视图（M 键切换）。三个观看视角：全线纵览 / 列车跟随 / 车头展望。
    /// 班次向导：发车前列出沿途各站到发倒计时，选站后相机飞至站台等待并标注预计进站时间。
    /// 数据与第六板块控制室同源（NetworkSimHub），2D 光点与 3D 列车逐帧一致。
    /// 自举挂载 + 菜单注册（PanelManager 增量 API），前五板块零改动。F12 开关，ESC 退出。
    /// </summary>
    public class HsrSimPanel : MonoBehaviour
    {
        public static HsrSimPanel Instance { get; private set; }

        /// <summary>板块是否开启</summary>
        public bool IsOpen { get; private set; }

        /// <summary>视角模式：0=2D全线图 1=3D列车跟随 2=3D车头展望</summary>
        public int ViewMode { get; private set; }

        // ===== 引用 =====
        GameObject worldRoot;
        LineSimDriver[] simTrains;
        CameraController camCtl;
        TrainCamera trainCam;
        Canvas canvas;
        Camera mainCam;
        Button menuBtn;

        // ===== 相机状态备份（关闭时恢复） =====
        float savedMaxDist;
        bool savedCamCtlEnabled;
        // 雾效备份
        bool savedFog;
        Color savedFogColor;
        FogMode savedFogMode;
        float savedFogDensity;
        float savedFogStart, savedFogEnd;
        // 灯光备份
        Light sunLight;
        float savedSunIntensity = -1f;
        float savedAmbient;
        Light savedFillLight;
        bool savedFillLightEnabled;

        // ===== 班次向导状态 =====
        int waitingStation = -1;        // 正在等待的站点下标（-1=全程跟随）
        Vector3 waitStationPos;         // 等待站台的 3D 世界坐标

        // ===== 旧站场隐藏状态备份 =====
        Dictionary<GameObject, bool> savedLegacyActive;

        // ===== 绘制资源 =====
        Texture2D circleTex, glowTex;
        bool stylesReady;
        GUIStyle stTitle, stSub, stBtn, stName, stDim, stHint, stTrainNo, stGuide, stWait;

        // 配色（沿用控制室全线图风格）
        static readonly Color C_Bg       = new Color(0.015f, 0.030f, 0.060f, 0.92f);
        static readonly Color C_Bar      = new Color(0.030f, 0.070f, 0.130f, 0.95f);
        static readonly Color C_Occupied = new Color(0.94f, 0.25f, 0.25f);
        static readonly Color C_Train    = new Color(1.00f, 0.72f, 0.15f);
        static readonly Color C_Down     = new Color(0.10f, 0.75f, 0.90f);
        static readonly Color C_Up       = new Color(0.07f, 0.42f, 0.58f);
        static readonly Color C_TextMain = new Color(0.92f, 0.96f, 1.00f);
        static readonly Color C_TextSub  = new Color(0.55f, 0.70f, 0.85f);
        static readonly Color C_Cyan     = new Color(0.35f, 0.90f, 1.00f);
        static readonly Color C_BtnOn    = new Color(0.00f, 0.66f, 0.86f, 0.98f);
        static readonly Color C_Guide    = new Color(0.05f, 0.12f, 0.22f, 0.96f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoSpawn()
        {
            if (Instance == null)
                new GameObject("HsrSimPanel").AddComponent<HsrSimPanel>();
        }

        void Awake()
        {
            Instance = this;
            circleTex = MakeCircle(64, 10f);
            glowTex = MakeCircle(64, 2.2f);
        }

        void Start()
        {
            // 延迟注册菜单（等 PanelManager.Start 完成）
            Invoke(nameof(RegisterMenu), 0.1f);
        }

        void RegisterMenu()
        {
            var pm = PanelManager.Instance;
            if (pm == null) return;

            // 查找场景中预搭建的菜单按钮（Editor「搭建第七板块菜单按钮（增量）」生成，
            // 实打实存在于菜单栏第 6 位，编辑模式/运行模式都看得见）
            if (pm.menuButtons != null && pm.menuButtons.Length > 0 && pm.menuButtons[0] != null)
            {
                var parent = pm.menuButtons[0].transform.parent;
                var tr = parent.Find("MenuBtn_HsrSim");
                if (tr != null) menuBtn = tr.GetComponent<Button>();
            }
            if (menuBtn == null)
            {
                Debug.LogWarning("[仿真高铁] 菜单栏缺少「高铁仿真模拟」按钮，请执行 Tools→轨道交通数字孪生→搭建第七板块菜单按钮（增量）");
                return;
            }
            menuBtn.onClick.RemoveAllListeners();
            menuBtn.onClick.AddListener(() => { if (IsOpen) Close(); else Open(); });
            pm.OnPanelSwitched += OnMainPanelSwitched;
        }

        void OnMainPanelSwitched(int index)
        {
            // 用户切到既有面板时，第七板块自动关闭
            if (IsOpen) Close();
        }

        NetworkSimulator Sim => NetworkSimHub.Instance != null ? NetworkSimHub.Instance.Sim : null;

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F12))
            {
                if (IsOpen) Close(); else Open();
            }
            if (!IsOpen) return;

            if (Input.GetKeyDown(KeyCode.Escape)) Close();

            // 视角快捷键
            if (Input.GetKeyDown(KeyCode.Alpha1)) SetViewMode(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) { waitingStation = -1; SetViewMode(1); }
            if (Input.GetKeyDown(KeyCode.Alpha3)) { waitingStation = -1; SetViewMode(2); }

            // 3D 视角：每帧驱动相机
            if (ViewMode == 1) UpdateFollowCam();
            else if (ViewMode == 2) UpdateCabCam();
        }

        void LateUpdate()
        {
            // 车头展望在 LateUpdate 驱动（在 CameraController 之后，确保覆盖）
            if (IsOpen && ViewMode == 2) UpdateCabCam();
        }

        // ================= 开关 =================

        public void Open()
        {
            if (IsOpen) return;
            var sim = Sim;
            if (sim == null)
            {
                LogManager.Log("[仿真高铁] 路网数据未就绪，无法开启");
                return;
            }

            IsOpen = true;
            ViewMode = 1;   // 默认 3D 列车跟随（全程模式）
            waitingStation = -1;

            // 找世界与列车（根节点初始隐藏，GameObject.Find 找不到未激活对象，用 Include 变体）
            if (worldRoot == null)
            {
                var all = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var tr in all)
                    if (tr.name == "LineSimWorld" && tr.parent == null) { worldRoot = tr.gameObject; break; }
            }
            if (worldRoot == null)
            {
                LogManager.Log("[仿真高铁] LineSimWorld 未生成，请先执行「Tools→轨道交通数字孪生→搭建全线仿真世界（增量）」");
                IsOpen = false;
                return;
            }
            worldRoot.SetActive(true);
            simTrains = FindObjectsByType<LineSimDriver>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            // 隐藏旧站场（联动模型），备份状态供关闭时恢复
            HideLegacyStation(true);

            // 相机与控制互斥
            if (camCtl == null) camCtl = FindFirstObjectByType<CameraController>();
            if (trainCam == null) trainCam = FindFirstObjectByType<TrainCamera>();
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (mainCam == null) mainCam = Camera.main;

            if (trainCam != null && trainCam.Mode != TrainCamera.ViewMode.Orbit)
                trainCam.SetView(TrainCamera.ViewMode.Orbit);

            // 备份相机状态
            if (camCtl != null)
            {
                savedMaxDist = camCtl.maxDist;
                savedCamCtlEnabled = camCtl.enabled;
            }

            // 备份并启用雾效：压暗过曝天空、增加远景层次（用户反馈"太亮"）
            savedFog = RenderSettings.fog;
            savedFogColor = RenderSettings.fogColor;
            savedFogMode = RenderSettings.fogMode;
            savedFogDensity = RenderSettings.fogDensity;
            savedFogStart = RenderSettings.fogStartDistance;
            savedFogEnd = RenderSettings.fogEndDistance;
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.55f, 0.62f, 0.70f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 120f;   // 放宽雾效：60→120 避免远景全糊成白
            RenderSettings.fogEndDistance = 600f;     // 380→600

            // 禁用 Fill Light（补光），只保留主 Directional Light，避免双灯叠加过曝
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional && l.name.Contains("Fill"))
                {
                    savedFillLight = l;
                    savedFillLightEnabled = l.enabled;
                    l.enabled = false;
                    break;
                }
            }
            // 调暗主光与环境光（主光 1.8×0.5=0.9，关掉补光后总强度 0.9 vs 原 2.4，彻底压过曝）
            if (sunLight == null)
            {
                sunLight = RenderSettings.sun;
                if (sunLight == null)
                    foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        if (l.type == LightType.Directional && l.enabled) { sunLight = l; break; }
            }
            if (sunLight != null)
            {
                if (savedSunIntensity < 0f) savedSunIntensity = sunLight.intensity;
                sunLight.intensity = savedSunIntensity * 0.5f;
            }
            savedAmbient = RenderSettings.ambientIntensity;
            RenderSettings.ambientIntensity = savedAmbient * 0.75f;

            // 重置仿真时钟：打开第七板块时 G1001 从起点重新发车，避免 SimTime 已跑很久导致列车"提前"到达中间站
            if (NetworkSimHub.Instance != null && NetworkSimHub.Instance.Ready)
                NetworkSimHub.Instance.Sim.Reset();

            // 隐藏 uGUI 大屏（同控制室手法）
            if (canvas != null) canvas.enabled = false;

            // 菜单高亮
            TintMenu(true);

            // 默认 3D 列车跟随（全程模式）
            SetViewMode(1);

            LogManager.Log("[仿真高铁] 第七板块「仿真高铁模拟」已开启：G1001 北京南→天津，G2002 对向运行。1全线图 2跟随 3车头 F12/ESC退出");
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            waitingStation = -1;

            // 恢复雾效（备份原值）
            RenderSettings.fog = savedFog;
            RenderSettings.fogColor = savedFogColor;
            RenderSettings.fogMode = savedFogMode;
            RenderSettings.fogDensity = savedFogDensity;
            RenderSettings.fogStartDistance = savedFogStart;
            RenderSettings.fogEndDistance = savedFogEnd;

            // 恢复灯光
            if (sunLight != null && savedSunIntensity >= 0f) sunLight.intensity = savedSunIntensity;
            if (savedFillLight != null) savedFillLight.enabled = savedFillLightEnabled;
            RenderSettings.ambientIntensity = savedAmbient;

            // 恢复相机
            if (camCtl != null)
            {
                camCtl.maxDist = savedMaxDist;
                camCtl.enabled = true;
            }

            // 恢复大屏
            if (canvas != null) canvas.enabled = true;

            // 隐藏世界
            if (worldRoot != null) worldRoot.SetActive(false);

            // 恢复旧站场
            HideLegacyStation(false);

            TintMenu(false);
            LogManager.Log("[仿真高铁] 已退出仿真高铁模拟");
        }

        // 隐藏/恢复旧站场（联动模型）：开启时隐藏避免与 LineSimWorld 重叠，关闭时恢复
        void HideLegacyStation(bool hide)
        {
            if (hide)
            {
                savedLegacyActive = new Dictionary<GameObject, bool>();
                // 旧场景根节点列表（实打实存在于 Demo.unity）
                string[] legacyRoots = { "Tracks", "Turnouts", "Signals", "Station", "BasicZone", "Ground", "Train", "Train_2" };
                var all = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var tr in all)
                {
                    if (tr.parent != null) continue;   // 只处理根节点
                    foreach (var name in legacyRoots)
                    {
                        if (tr.name == name)
                        {
                            savedLegacyActive[tr.gameObject] = tr.gameObject.activeSelf;
                            tr.gameObject.SetActive(false);
                            break;
                        }
                    }
                }
            }
            else if (savedLegacyActive != null)
            {
                foreach (var kv in savedLegacyActive)
                    if (kv.Key != null) kv.Key.SetActive(kv.Value);
                savedLegacyActive = null;
            }
        }

        void TintMenu(bool on)
        {
            if (menuBtn == null || PanelManager.Instance == null) return;
            var cb = menuBtn.colors;
            cb.normalColor = on ? PanelManager.Instance.selectedColor : PanelManager.Instance.normalColor;
            cb.highlightedColor = cb.normalColor;
            cb.selectedColor = cb.normalColor;
            menuBtn.colors = cb;
        }

        // ================= 三视角 =================

        public void SetViewMode(int mode)
        {
            mode = Mathf.Clamp(mode, 0, 2);
            ViewMode = mode;
            if (camCtl == null) return;

            if (mode == 0)   // 2D 全线图
            {
                camCtl.enabled = true;
                camCtl.maxDist = savedMaxDist > 0 ? savedMaxDist : 140f;
            }
            else if (mode == 1)   // 3D 列车跟随
            {
                camCtl.enabled = true;
                camCtl.maxDist = 200f;
                // 立即聚焦到主角车（35m 距离，pitch 18°，确保列车在画面中足够大）
                var t = MainTrain();
                if (t != null)
                    camCtl.FocusOn(t.WorldPos + Vector3.up * 2f, 35f, 18f);
                // target 每帧在 UpdateFollowCam 写
            }
            else   // 3D 车头展望
            {
                camCtl.enabled = false;   // 直接驱动相机
            }
            // 雾效保持场景默认（之前验证过的有雾画面效果正常，关雾会过曝发白）
        }

        LineSimDriver MainTrain()
        {
            if (simTrains == null) return null;
            foreach (var t in simTrains)
                if (t != null && t.trainIndex == 0) return t;   // G1001 主角
            return null;
        }

        void UpdateFollowCam()
        {
            if (camCtl == null) return;
            // 站台等待状态：镜头锁定站台（等车进站）；否则锁定主角列车
            if (waitingStation >= 0)
            {
                camCtl.target = waitStationPos + Vector3.up * 2f;
                return;
            }
            var t = MainTrain();
            if (t == null) return;
            camCtl.target = t.WorldPos + Vector3.up * 2f;
            // 相机 yaw 对齐列车前进方向（相机在车尾后方，车头正对前方），平滑过渡
            var fwd = t.transform.forward;
            if (fwd.sqrMagnitude > 0.001f)
            {
                float trainYaw = Quaternion.LookRotation(fwd).eulerAngles.y;
                camCtl.yaw = Mathf.LerpAngle(camCtl.yaw, trainYaw, Time.deltaTime * 3f);
            }
        }

        void UpdateCabCam()
        {
            var sim = Sim;
            if (sim == null || camCtl == null) return;
            // 车头展望（司机室视角）：车头后方 2m、高 3m，俯角 5°，朝运行方向看。
            // 位置与朝向全部取自轨道折线（切线×运动方向），不读车体 transform——
            // 实体朝向一旦抖动/翻转，相机不会被带歪到反方向；后移避开 ForeHead 与接触网支柱
            int dir = sim.TrainDirection(0);
            float s = sim.TrainS(0);
            var fwd = sim.DirAt(s, dir) * sim.MotionSign(0);
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) return;
            fwd.Normalize();
            var head = sim.PosAt(s, dir);
            var pos = head - fwd * 2f + Vector3.up * 3.0f;
            var lookDir = fwd + Vector3.down * 0.087f;   // 俯角 5°
            camCtl.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(lookDir, Vector3.up));
        }

        // ================= 班次向导 =================

        // ================= OnGUI =================

        void OnGUI()
        {
            if (!IsOpen) return;
            EnsureStyles();

            float w = Screen.width, h = Screen.height;

            if (ViewMode == 0)
            {
                Draw2DMap(w, h);
            }
            else
            {
                Draw3DOverlay(w, h);
            }
        }

        void Draw3DOverlay(float w, float h)
        {
            // 顶部标题栏
            if (Event.current.type == EventType.Repaint)
            {
                GUI.color = C_Bar;
                GUI.DrawTexture(new Rect(0, 0, w, 56), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(20, 4, 600, 28), "仿真高铁模拟 · 京津城际", stTitle);
                var snap = MainTrain() != null ? MainTrain().Snapshot : null;
                string info = snap != null ? $"G1001 {snap.stateText} {snap.locationText}" : "";
                GUI.Label(new Rect(20, 32, 700, 20), info + "    1全线图 2跟随 3车头 F12/ESC退出", stSub);
            }

            // 视角切换按钮（全事件创建）
            if (ViewMode == 0) DrawBtnHighlight(w - 468, 14, 100, 28);
            if (ViewMode == 1) DrawBtnHighlight(w - 360, 14, 100, 28);
            if (ViewMode == 2) DrawBtnHighlight(w - 252, 14, 100, 28);
            if (GUI.Button(new Rect(w - 468, 14, 100, 28), "全线图", stBtn)) SetViewMode(0);
            if (GUI.Button(new Rect(w - 360, 14, 100, 28), "列车跟随", stBtn)) { waitingStation = -1; SetViewMode(1); }
            if (GUI.Button(new Rect(w - 252, 14, 100, 28), "车头展望", stBtn)) { waitingStation = -1; SetViewMode(2); }
            if (GUI.Button(new Rect(w - 144, 14, 100, 28), "退出", stBtn)) Close();

            // 班次向导常显：任何时刻都能选站、看到站倒计时（运行中选站=飞往站台等车）
            DrawGuide(w, h);
        }

        void DrawBtnHighlight(float x, float y, float bw, float bh)
        {
            if (Event.current.type != EventType.Repaint) return;
            GUI.color = C_BtnOn;
            GUI.DrawTexture(new Rect(x, y, bw, bh), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void DrawGuide(float w, float h)
        {
            var sim = Sim;
            if (sim == null) return;
            var schedule = sim.GetSchedule(0);
            if (schedule == null || schedule.Count == 0) return;

            float gw = 300f, gh = 96f + schedule.Count * 34f + 40f;
            float gx = 20f, gy = h - gh - 20f;

            if (Event.current.type == EventType.Repaint)
            {
                GUI.color = C_Guide;
                GUI.DrawTexture(new Rect(gx, gy, gw, gh), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(gx + 14, gy + 8, gw - 28, 24), "班次向导 · G1001 北京南→天津", stName);
                GUI.Label(new Rect(gx + 14, gy + 32, gw - 28, 18), "全程跟随 或 选站等待（点击飞往该站台）", stDim);
            }

            // 全程跟随按钮（顶部）
            float fy = gy + 56f;
            if (waitingStation < 0) DrawBtnHighlight(gx + 10, fy, gw - 20, 30);
            if (GUI.Button(new Rect(gx + 10, fy, gw - 20, 30), "全程跟随 G1001", stBtn))
            { waitingStation = -1; SetViewMode(1); }

            float now = sim.SimTime;
            for (int i = 0; i < schedule.Count; i++)
            {
                var st = schedule[i];
                float iy = gy + 92f + i * 34f;
                float arriveIn = st.arrive - now;
                bool passed = arriveIn <= 0f && waitingStation != i;
                string timeTxt = arriveIn > 0f ? $"到达 {FmtTime(arriveIn)} 后" : (waitingStation == i ? "即将进站" : "已过");
                string label = $"{st.stationName}    {timeTxt}";

                if (waitingStation == i) DrawBtnHighlight(gx + 10, iy, gw - 20, 30);
                var oldEnabled = GUI.enabled;
                GUI.enabled = !passed;   // 已过站点不可选
                if (GUI.Button(new Rect(gx + 10, iy, gw - 20, 30), label, stBtn))
                    FlyToStation(i, st);
                GUI.enabled = oldEnabled;
            }

            // 等待标注
            if (waitingStation >= 0 && waitingStation < schedule.Count)
            {
                var st = schedule[waitingStation];
                float arriveIn = st.arrive - now;
                if (arriveIn > 0f)
                {
                    if (Event.current.type == EventType.Repaint)
                        GUI.Label(new Rect(w / 2 - 220, 70, 440, 30),
                            $"正在等待 G1001 进站 · {st.stationName} · 预计 {FmtTime(arriveIn)} 后", stWait);
                }
                else
                {
                    // 车已到站，提示跟车
                    if (GUI.Button(new Rect(w / 2 - 110, 70, 220, 32), "跟车出发（跟随视角）", stBtn))
                    { waitingStation = -1; SetViewMode(1); }
                }
            }
        }

        void FlyToStation(int index, NetworkSimulator.StopInfo st)
        {
            var sim = Sim;
            var stn = sim != null ? sim.Net.stations.Find(s => s.stationId == st.stationId) : null;
            if (stn == null) return;

            waitingStation = index;
            waitStationPos = new Vector3(stn.pos.x, 0f, stn.pos.z);

            // 切 3D 站台等待视角：跟随框架（每帧锁站台），近距离看台
            SetViewMode(1);
            if (camCtl != null)
            {
                camCtl.maxDist = 300f;
                camCtl.FocusOn(waitStationPos + Vector3.up * 2f, 55f, 30f);
            }
            LogManager.Log($"[仿真高铁] 飞往 {st.stationName} 站台等待 G1001 进站");
        }

        static string FmtTime(float sec)
        {
            int s = Mathf.Max(0, Mathf.RoundToInt(sec));
            return $"{s / 60:D2}:{s % 60:D2}";
        }

        // ================= 2D 全线图（复用控制室样式） =================

        void Draw2DMap(float w, float h)
        {
            var sim = Sim;
            if (sim == null) return;
            var net = sim.Net;

            if (Event.current.type == EventType.Repaint)
            {
                GUI.color = C_Bg;
                GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            var r = new Rect(28, 82, w - 56, h - 82 - 48);
            float SX(float x) => r.x + (x + 120f) / 1620f * r.width;
            float SY(float z) => r.y + (95f - z) / 210f * r.height;

            if (Event.current.type == EventType.Repaint)
            {
                // 标题
                GUI.Label(new Rect(24, 6, 700, 32), "仿真高铁模拟 · 全线运行图", stTitle);
                GUI.Label(new Rect(24, 38, 700, 20), $"{net.lineName} · 仿真时钟 {sim.SimTime:F0}s    1全线图 2跟随 3车头 F12/ESC退出", stSub);

                // 上下行线
                for (int i = 0; i < net.upPath.Count - 1; i++)
                    DrawLine(new Vector2(SX(net.upPath[i].x), SY(net.upPath[i].z)),
                             new Vector2(SX(net.upPath[i + 1].x), SY(net.upPath[i + 1].z)), C_Up, 3f);
                for (int i = 0; i < net.downPath.Count - 1; i++)
                    DrawLine(new Vector2(SX(net.downPath[i].x), SY(net.downPath[i].z)),
                             new Vector2(SX(net.downPath[i + 1].x), SY(net.downPath[i + 1].z)), C_Down, 3f);

                // 占用区间红光带
                foreach (var b in net.blocks)
                {
                    if (!sim.BlockOccupied(b.blockId)) continue;
                    var pts = sim.BlockPolyline(b.blockId, 24);
                    for (int i = 0; i < pts.Count - 1; i++)
                        DrawLine(new Vector2(SX(pts[i].x), SY(pts[i].y)),
                                 new Vector2(SX(pts[i + 1].x), SY(pts[i + 1].y)), C_Occupied, 4f);
                }

                // 车站节点
                foreach (var s in net.stations)
                {
                    var p = new Vector2(SX(s.pos.x), SY(s.pos.z));
                    bool isHome = s.stationId == "BJN";
                    GUI.color = isHome ? C_Cyan : new Color(0.75f, 0.82f, 0.90f);
                    GUI.DrawTexture(new Rect(p.x - 7, p.y - 7, 14, 14), circleTex);
                    GUI.color = Color.white;
                    GUI.Label(new Rect(p.x - 60, p.y - 30, 120, 18), isHome ? $"{s.stationName}（起点）" : s.stationName, isHome ? stName : stDim);
                }

                // 列车光点
                foreach (var t in sim.Trains)
                {
                    var p = new Vector2(SX(t.pos.x), SY(t.pos.y));
                    var c = t.Running ? C_Train : new Color(0.65f, 0.70f, 0.78f);
                    GUI.color = new Color(c.r, c.g, c.b, 0.35f);
                    GUI.DrawTexture(new Rect(p.x - 15, p.y - 15, 30, 30), glowTex);
                    GUI.color = c;
                    GUI.DrawTexture(new Rect(p.x - 8, p.y - 8, 16, 16), circleTex);
                    GUI.color = Color.white;
                    GUI.Label(new Rect(p.x + 11, p.y - 10, 200, 18), $"{t.trainNo} {t.stateText} {t.locationText}", stTrainNo);
                }

                // 图例
                float lx = r.xMax - 430, ly = r.yMax - 22;
                Legend(lx, ly, C_Down, "下行线"); Legend(lx + 90, ly, C_Up, "上行线");
                Legend(lx + 180, ly, C_Occupied, "区间占用"); Legend(lx + 280, ly, C_Train, "在途列车");
                Legend(lx + 370, ly, C_Cyan, "起点站");
            }

            // 视角切换按钮（全事件）
            if (ViewMode == 0) DrawBtnHighlight(w - 468, 14, 100, 28);
            if (ViewMode == 1) DrawBtnHighlight(w - 360, 14, 100, 28);
            if (ViewMode == 2) DrawBtnHighlight(w - 252, 14, 100, 28);
            if (GUI.Button(new Rect(w - 468, 14, 100, 28), "全线图", stBtn)) SetViewMode(0);
            if (GUI.Button(new Rect(w - 360, 14, 100, 28), "列车跟随", stBtn)) { waitingStation = -1; SetViewMode(1); }
            if (GUI.Button(new Rect(w - 252, 14, 100, 28), "车头展望", stBtn)) { waitingStation = -1; SetViewMode(2); }
            if (GUI.Button(new Rect(w - 144, 14, 100, 28), "退出", stBtn)) Close();

            // 班次向导常显（2D 主视图同样可选站、看到站倒计时）
            DrawGuide(w, h);
        }

        void Legend(float x, float y, Color c, string text)
        {
            GUI.color = c;
            GUI.DrawTexture(new Rect(x, y + 3, 12, 12), circleTex);
            GUI.color = Color.white;
            GUI.Label(new Rect(x + 16, y, 60, 18), text, stDim);
        }

        // ================= 绘制工具 =================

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

        void EnsureStyles()
        {
            if (stylesReady) return;
            stylesReady = true;
            stTitle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            stTitle.normal.textColor = C_TextMain;
            stSub = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleLeft };
            stSub.normal.textColor = C_Cyan;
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
            stGuide = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleLeft };
            stGuide.normal.textColor = C_TextMain;
            stWait = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            stWait.normal.textColor = C_Train;
        }
    }
}
