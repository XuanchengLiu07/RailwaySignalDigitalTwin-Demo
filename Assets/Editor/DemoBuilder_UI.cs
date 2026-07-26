using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEditor;

namespace RailTwin.EditorTools
{
    /// <summary>场景搭建分部：数字孪生大屏UI（顶栏/菜单/底栏/面板容器与UI工厂）。</summary>
    public static partial class DemoBuilder
    {
        // 大屏配色
        static readonly Color C_Panel = new Color(0.03f, 0.07f, 0.13f, 0.78f);
        static readonly Color C_Btn = new Color(0.10f, 0.20f, 0.36f, 0.95f);
        static readonly Color C_Accent = new Color(0.00f, 0.66f, 0.86f, 0.98f);
        static readonly Color C_TextMain = new Color(0.92f, 0.96f, 1f);
        static readonly Color C_TextSub = new Color(0.55f, 0.70f, 0.85f);
        static readonly Color C_TitleCyan = new Color(0.35f, 0.90f, 1f);

        static Font _font;
        static Font UIFont
        {
            get
            {
                if (_font == null)
                {
                    _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
                return _font;
            }
        }

        static void BuildUI(WeatherService weatherService)
        {
            // EventSystem
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();

            // Canvas（创建时即带RectTransform）
            var canvasGo = new GameObject("Canvas", typeof(RectTransform));
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            var root = (RectTransform)canvasGo.transform;

            BuildTopBar(root);
            var menuButtons = BuildMenu(root);
            BuildStatusBar(root);

            // 中央面板容器（左留菜单，上留顶栏，下留底栏）
            var panelRoot = MakeRect("PanelRoot", root,
                new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(252f, 60f), new Vector2(-16f, -100f));

            // 五个功能面板（第5个为「信号与列车联动」）
            var p0 = BuildIntroPanel(panelRoot);
            var p1 = BuildWeatherPanel(panelRoot, weatherService);
            var p2 = BuildInteractPanel(panelRoot);
            var p3 = BuildSignalControlPanel(panelRoot);
            var p4 = BuildLinkagePanel(panelRoot);

            // 驾驶室仪表台（Cab视角下替代面板）
            var cabDash = BuildCabDashboard(root, panelRoot.gameObject);

            // 面板显隐浮动按钮（右上角，顶栏下方）
            var toggleBtn = MakeButton("Btn_TogglePanels", root, "◀ 面板",
                new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-140f, -96f), new Vector2(-16f, -60f),
                new Color(0.10f, 0.20f, 0.36f, 0.70f));
            var toggleBtnText = toggleBtn.GetComponentInChildren<Text>();

            // PanelManager
            var pmGo = new GameObject("PanelManager");
            var pm = pmGo.AddComponent<PanelManager>();
            pm.panels = new[] { p0, p1, p2, p3, p4 };
            pm.menuButtons = menuButtons;
            pm.normalColor = C_Btn;
            pm.selectedColor = C_Accent;
            pm.interactPanel = p2.GetComponent<InteractPanel>();
            pm.panelRoot = panelRoot.gameObject;
            pm.toggleButton = toggleBtn;
            pm.toggleButtonText = toggleBtnText;
        }

        static void BuildTopBar(RectTransform root)
        {
            var bar = MakeRect("TopBar", root,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -80f), Vector2.zero);
            var bg = bar.gameObject.AddComponent<Image>();

            // 尝试使用生成的科技风横幅
            const string bannerPath = "Assets/Art/UI/banner.png";
            var sprite = LoadSprite(bannerPath);
            if (sprite != null)
            {
                bg.sprite = sprite;
                bg.type = Image.Type.Simple;
                bg.preserveAspect = false;
                bg.color = new Color(1f, 1f, 1f, 0.95f);
                // 深色叠加保证文字可读
                var overlay = MakeRect("Overlay", bar, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var ov = overlay.gameObject.AddComponent<Image>();
                ov.color = new Color(0.02f, 0.05f, 0.10f, 0.55f);
            }
            else
            {
                bg.color = new Color(0.04f, 0.10f, 0.18f, 0.98f);
            }

            // 标题（左侧）
            var titleRt = MakeRect("Title", bar,
                new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(28f, 8f), new Vector2(760f, -8f));
            var title = titleRt.gameObject.AddComponent<Text>();
            title.font = UIFont;
            title.text = "轨道交通信号数字孪生系统";
            title.fontSize = 30;
            title.fontStyle = FontStyle.Bold;
            title.alignment = TextAnchor.MiddleLeft;
            title.color = C_TextMain;
            title.horizontalOverflow = HorizontalWrapMode.Overflow;

            var subRt = MakeRect("SubTitle", bar,
                new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(30f, 6f), new Vector2(760f, -34f));
            var sub = subRt.gameObject.AddComponent<Text>();
            sub.font = UIFont;
            sub.text = "RAILWAY SIGNAL DIGITAL TWIN";
            sub.fontSize = 13;
            sub.alignment = TextAnchor.MiddleLeft;
            sub.color = C_TextSub;
            sub.horizontalOverflow = HorizontalWrapMode.Overflow;

            // 时钟（右侧）
            var clockRt = MakeRect("Clock", bar,
                new Vector2(1f, 0f), new Vector2(1f, 1f),
                new Vector2(-330f, 8f), new Vector2(-28f, -8f));
            var clock = clockRt.gameObject.AddComponent<Text>();
            clock.font = UIFont;
            clock.text = "";
            clock.fontSize = 20;
            clock.alignment = TextAnchor.MiddleRight;
            clock.color = C_TitleCyan;
            var clockComp = clockRt.gameObject.AddComponent<Clock>();
            clockComp.text = clock;
        }

        static Button[] BuildMenu(RectTransform root)
        {
            var menu = MakeRect("Menu", root,
                new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(16f, 60f), new Vector2(236f, -100f));
            var bg = menu.gameObject.AddComponent<Image>();
            bg.color = new Color(0.03f, 0.07f, 0.13f, 0.80f);

            string[] names = { "项目介绍", "今日天气", "设备交互", "信号控制", "信号与列车联动" };
            var buttons = new Button[5];
            for (int i = 0; i < 5; i++)
            {
                var btn = MakeButton($"Btn_{names[i]}", menu, names[i],
                    new Vector2(0f, 1f), new Vector2(1f, 1f),
                    new Vector2(14f, -(i * 74f + 68f)), new Vector2(-14f, -(i * 74f + 14f)),
                    C_Btn);
                var binder = btn.gameObject.AddComponent<UIButtonBinder>();
                binder.panelIndex = i;
                buttons[i] = btn;
            }
            return buttons;
        }

        static void BuildStatusBar(RectTransform root)
        {
            var bar = MakeRect("StatusBar", root,
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                Vector2.zero, new Vector2(0f, 44f));
            var bg = bar.gameObject.AddComponent<Image>();
            bg.color = new Color(0.03f, 0.07f, 0.13f, 0.90f);

            var left = MakeText("Hint", bar,
                "轨道交通信号数字孪生Demo  ·  Unity 2022.3 + URP  ·  《Unity数字孪生开发入门与实战》学习项目",
                14, TextAnchor.MiddleLeft, C_TextSub);
            var lrt = (RectTransform)left.transform;
            lrt.offsetMin = new Vector2(20f, 0f);
            lrt.offsetMax = new Vector2(-20f, 0f);

            var right = MakeText("Ver", bar, "v1.0", 14, TextAnchor.MiddleRight, C_TextSub);
            var rrt = (RectTransform)right.transform;
            rrt.offsetMin = new Vector2(-120f, 0f);
            rrt.offsetMax = new Vector2(-20f, 0f);
        }

        // ================= UI 工厂 =================

        static RectTransform MakeRect(string name, Transform parent,
            Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = oMin;
            rt.offsetMax = oMax;
            return go.GetComponent<RectTransform>();
        }

        static Text MakeText(string name, Transform parent, string content,
            int size, TextAnchor anchor, Color color, bool bold = false)
        {
            var rt = MakeRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = UIFont;
            t.text = content;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = color;
            if (bold) t.fontStyle = FontStyle.Bold;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        static Button MakeButton(string name, Transform parent, string label,
            Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color bg)
        {
            var rt = MakeRect(name, parent, aMin, aMax, oMin, oMax);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = bg;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var cb = btn.colors;
            cb.normalColor = bg;
            cb.highlightedColor = Color.Lerp(bg, Color.white, 0.18f);
            cb.pressedColor = Color.Lerp(bg, Color.black, 0.2f);
            cb.selectedColor = cb.highlightedColor;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
            MakeText("Label", rt, label, 17, TextAnchor.MiddleCenter, C_TextMain, true);
            return btn;
        }

        static Sprite LoadSprite(string path)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null) return null;
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null && imp.textureType != TextureImporterType.Sprite)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>创建带标题的面板底板，返回内容区RectTransform</summary>
        static RectTransform MakePanel(string name, Transform parent, string title, out GameObject panelGo)
        {
            var rt = MakeRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            panelGo = rt.gameObject;
            var bg = panelGo.AddComponent<Image>();
            bg.color = C_Panel;

            var titleRt = MakeRect("PanelTitle", rt,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -52f), Vector2.zero);
            var tbg = titleRt.gameObject.AddComponent<Image>();
            tbg.color = new Color(0f, 0.9f, 1f, 0.10f);
            var t = MakeText("Text", titleRt, "  " + title, 20, TextAnchor.MiddleLeft, C_TitleCyan, true);

            var content = MakeRect("Content", rt,
                new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(24f, 16f), new Vector2(-24f, -64f));
            return content;
        }
    }
}
