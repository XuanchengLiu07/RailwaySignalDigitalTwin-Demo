using UnityEngine;
using UnityEngine.UI;

namespace RailTwin
{
    /// <summary>
    /// 大屏面板管理器：四个功能按钮切换四个面板（对应书中第6章大屏模式）。
    /// 0=项目介绍 1=今日天气 2=设备交互 3=信号控制
    /// 支持面板整体显隐切换（H键或浮动按钮）。
    /// </summary>
    public class PanelManager : MonoBehaviour
    {
        public static PanelManager Instance { get; private set; }

        [Header("四个功能面板")]
        public GameObject[] panels;
        public Button[] menuButtons;

        [Header("按钮配色")]
        public Color normalColor = new Color(0.10f, 0.20f, 0.36f, 0.95f);
        public Color selectedColor = new Color(0.00f, 0.66f, 0.86f, 0.98f);

        [Header("设备交互面板引用")]
        public InteractPanel interactPanel;

        [Header("相机（切面板时飞行到对应机位，留空自动查找）")]
        public CameraController camController;

        [Header("面板显隐控制")]
        public GameObject panelRoot;          // 面板容器（用于整体显隐）
        public Button toggleButton;           // 显隐切换浮动按钮
        public Text toggleButtonText;         // 按钮文字引用

        public bool PanelsVisible { get; private set; } = true;

        void Awake() => Instance = this;

        void Start()
        {
            if (camController == null)
                camController = FindFirstObjectByType<CameraController>();
            if (toggleButton != null)
                toggleButton.onClick.AddListener(TogglePanels);
            SwitchPanel(0);
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.H))
                TogglePanels();
        }

        /// <summary>切换面板显隐（H键/浮动按钮）</summary>
        public void TogglePanels()
        {
            PanelsVisible = !PanelsVisible;
            if (panelRoot != null)
                panelRoot.SetActive(PanelsVisible);
            // 隐藏面板时菜单栏仍保留，方便切换回来
            UpdateToggleButtonText();
        }

        void UpdateToggleButtonText()
        {
            if (toggleButtonText != null)
                toggleButtonText.text = PanelsVisible ? "◀ 面板" : "▶ 面板";
        }

        public void SwitchPanel(int index)
        {
            for (int i = 0; i < panels.Length; i++)
                if (panels[i] != null) panels[i].SetActive(i == index);

            // 相机飞行到对应机位（书中DOTween按钮切机位效果）
            if (camController != null) camController.FlyTo(index);

            for (int i = 0; i < menuButtons.Length; i++)
            {
                var btn = menuButtons[i];
                if (btn == null) continue;
                var cb = btn.colors;
                cb.normalColor = i == index ? selectedColor : normalColor;
                cb.highlightedColor = i == index ? selectedColor : Color.Lerp(normalColor, Color.white, 0.15f);
                cb.selectedColor = cb.highlightedColor;
                btn.colors = cb;
            }

            RaisePanelSwitched(index);   // 通知外部板块（第七板块切走时自动关闭）
        }

        /// <summary>点击场景设备后：切到设备交互面板并显示属性</summary>
        public void ShowDevice(SignalDevice device)
        {
            SwitchPanel(2);
            if (interactPanel != null) interactPanel.ShowDevice(device);
        }

        // ================= 增量 API（第七板块等外部板块接入，既有逻辑零改动） =================

        /// <summary>面板切换事件：SwitchPanel 末尾触发，参数为面板下标。供外部板块（如第七板块）在用户切走时自动关闭</summary>
        public event System.Action<int> OnPanelSwitched;

        /// <summary>
        /// 运行时注册外部菜单项（克隆 menuButtons[0] 样式实例化到菜单容器，排在既有菜单之后）。
        /// 纯增量：不改 panels/menuButtons 序列化数组，既有五板块零行为变化。
        /// 返回新按钮（供外部板块高亮管理）。
        /// </summary>
        public Button RegisterExternalMenu(string label, UnityEngine.Events.UnityAction onClick)
        {
            if (menuButtons == null || menuButtons.Length == 0 || menuButtons[0] == null)
            {
                Debug.LogWarning("[PanelManager] RegisterExternalMenu 失败：menuButtons 为空");
                return null;
            }
            var template = menuButtons[0];
            var go = Instantiate(template.gameObject, template.transform.parent);
            go.name = "MenuBtn_" + label;
            go.transform.SetAsLastSibling();
            var btn = go.GetComponent<Button>();
            var txt = go.GetComponentInChildren<Text>();
            if (txt != null) txt.text = label;
            btn.onClick.RemoveAllListeners();
            if (onClick != null) btn.onClick.AddListener(onClick);
            // 外部菜单项默认非选中色
            var cb = btn.colors;
            cb.normalColor = normalColor;
            btn.colors = cb;
            return btn;
        }

        /// <summary>供外部板块调用：触发面板切换事件（内部 SwitchPanel 末尾统一调用）</summary>
        void RaisePanelSwitched(int index) => OnPanelSwitched?.Invoke(index);
    }
}
