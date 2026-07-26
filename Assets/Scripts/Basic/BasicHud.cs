using UnityEngine;

namespace RailTwin.Basic
{
    /// <summary>
    /// 基础教学·状态条UI（OnGUI 极简实现，便于对照第7章知识讲解）：
    /// 顶部标题 + 实时状态（信号/车速/距离/列车状态/自动模式），底部操作说明。
    /// 深蓝科技风配色，与完整站场Demo风格一致。
    /// </summary>
    public class BasicHud : MonoBehaviour
    {
        BasicSignal signal;
        BasicTrain train;
        BasicSignalTrainLink link;
        Texture2D barTex, chipTex;

        void Start()
        {
            signal = FindFirstObjectByType<BasicSignal>();
            train = FindFirstObjectByType<BasicTrain>();
            link = FindFirstObjectByType<BasicSignalTrainLink>();
            barTex = Solid(new Color(0.03f, 0.07f, 0.13f, 0.88f));
            chipTex = Solid(new Color(0.10f, 0.20f, 0.36f, 0.85f));
        }

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        void OnGUI()
        {
            float w = Screen.width;

            // ===== 顶栏 =====
            GUI.DrawTexture(new Rect(0, 0, w, 64), barTex);
            var title = new GUIStyle(GUI.skin.label)
            { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            title.normal.textColor = new Color(0.92f, 0.96f, 1f);
            GUI.Label(new Rect(20, 4, w - 40, 34), "基础教学场景 · 信号—列车联动（联锁逻辑雏形）", title);
            var sub = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleLeft };
            sub.normal.textColor = new Color(0.35f, 0.90f, 1f);
            GUI.Label(new Rect(20, 36, w - 40, 22),
                "绿灯通行 / 红灯按目标-距离制动曲线平滑停车 / 变绿重新启动", sub);

            if (signal == null || train == null || link == null) return;

            // ===== 实时状态条 =====
            float y = 74f;
            DrawChip(20, y, 180, signal.IsGreen ? "信号：绿灯" : "信号：红灯",
                signal.IsGreen ? new Color(0.2f, 1f, 0.4f) : new Color(1f, 0.30f, 0.25f));
            DrawChip(212, y, 190, $"车速：{train.CurrentSpeed:F1} m/s", Color.white);
            DrawChip(414, y, 220, $"距信号机：{Mathf.Max(0f, link.CurrentDistance):F1} m", Color.white);
            DrawChip(646, y, 190, $"状态：{link.StateText}", new Color(1f, 0.85f, 0.3f));
            DrawChip(848, y, 210, $"自动交替：{(signal.autoMode ? "开" : "关")}",
                new Color(0.55f, 0.75f, 0.90f));

            // ===== 底栏操作说明 =====
            GUI.DrawTexture(new Rect(0, Screen.height - 40, w, 40), barTex);
            var hint = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleCenter };
            hint.normal.textColor = new Color(0.75f, 0.85f, 0.95f);
            GUI.Label(new Rect(0, Screen.height - 40, w, 40),
                "空格  切换信号        A  自动交替开关        R  复位列车        右键旋转 / 滚轮缩放视角", hint);
        }

        void DrawChip(float x, float y, float w, string text, Color c)
        {
            GUI.DrawTexture(new Rect(x, y, w, 34), chipTex);
            var s = new GUIStyle(GUI.skin.label)
            { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            s.normal.textColor = c;
            GUI.Label(new Rect(x, y, w, 34), text, s);
        }
    }
}
