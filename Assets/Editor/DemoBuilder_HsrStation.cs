using UnityEngine;

namespace RailTwin.EditorTools
{
    /// <summary>
    /// 场景搭建分部：全套现代化高铁站（站场主站，z=-13 站台 / z=-22 站房）。
    /// 加高站台 + 白色安全线/黄色盲道 + 46m大跨度雨棚（5组Y形柱+三板弧面顶棚+前缘上挑）
    /// + 玻璃幕墙站房（白色竖梃+大挑檐+入口雨棚）+ 站名题字「数字孪生站」
    /// + 站台设施（长椅/灯箱/「1站台」吊牌）。全部 Cube/Cylinder/TextMesh 程序建模。
    /// </summary>
    public static partial class DemoBuilder
    {
        static void BuildStation()
        {
            var root = new GameObject("Station").transform;

            // ===== 高站台（1G侧线旁，加高1.25m） =====
            Cube("Platform", new Vector3(0f, 0.625f, -13f), new Vector3(50f, 1.25f, 6f), M_Platform, root);
            Cube("PlatformEdge", new Vector3(0f, 1.28f, -10.3f), new Vector3(50f, 0.06f, 0.4f), M_PlatformEdge, root);
            Cube("SafetyLine", new Vector3(0f, 1.26f, -11f), new Vector3(48f, 0.02f, 0.16f), M_PlatformEdge, root);
            Cube("TactilePaving", new Vector3(0f, 1.26f, -12.2f), new Vector3(48f, 0.02f, 0.35f), M_TactileYellow, root);

            // ===== 大跨度雨棚（46m：5组Y形柱 + 三板弧面顶棚 + 前缘上挑） =====
            for (int i = -2; i <= 2; i++)
            {
                float x = i * 10f;
                // Y形柱：主干（立于站台面）+ 双臂斜撑
                Cylinder($"CanopyTrunk{i}", new Vector3(x, 2.75f, -13.5f), new Vector3(0.36f, 1.5f, 0.36f), M_CanopyWhite, root);
                var armF = Cube($"CanopyArmF{i}", new Vector3(x, 4.75f, -11.9f), new Vector3(0.16f, 0.14f, 3.4f), M_CanopyWhite, root);
                armF.transform.rotation = Quaternion.Euler(-16f, 0f, 0f);
                var armB = Cube($"CanopyArmB{i}", new Vector3(x, 4.75f, -15.1f), new Vector3(0.16f, 0.14f, 3.4f), M_CanopyWhite, root);
                armB.transform.rotation = Quaternion.Euler(16f, 0f, 0f);
            }
            var roofF = Cube("CanopyRoofF", new Vector3(0f, 5.6f, -11f), new Vector3(46f, 0.12f, 3.4f), M_Roof, root);
            roofF.transform.rotation = Quaternion.Euler(10f, 0f, 0f);
            Cube("CanopyRoofM", new Vector3(0f, 5.45f, -13.8f), new Vector3(46f, 0.12f, 3.2f), M_Roof, root);
            var roofB = Cube("CanopyRoofB", new Vector3(0f, 5.6f, -16.6f), new Vector3(46f, 0.12f, 3.4f), M_Roof, root);
            roofB.transform.rotation = Quaternion.Euler(-10f, 0f, 0f);
            var eave = Cube("CanopyEave", new Vector3(0f, 5.95f, -9.5f), new Vector3(46f, 0.1f, 0.8f), M_Roof, root);
            eave.transform.rotation = Quaternion.Euler(28f, 0f, 0f);

            // ===== 玻璃幕墙站房（z=-22，面向站台） =====
            Cube("StationHouse", new Vector3(0f, 3f, -22f), new Vector3(14f, 6f, 8f), M_Station, root);
            Cube("GlassCurtain", new Vector3(0f, 3f, -17.85f), new Vector3(13.4f, 5.2f, 0.15f), M_GlassCurtain, root);
            for (int i = -2; i <= 2; i++)
                Cube($"Mullion{i}", new Vector3(i * 2.6f, 3f, -17.75f), new Vector3(0.25f, 5.4f, 0.22f), M_CanopyWhite, root);
            Cube("EntranceDoor", new Vector3(0f, 1.7f, -17.68f), new Vector3(3.2f, 3.2f, 0.14f), M_TrainWindow, root);
            Cube("StationRoof", new Vector3(0f, 6.25f, -22f), new Vector3(16.5f, 0.35f, 10.5f), M_Roof, root);
            Cube("RoofEave", new Vector3(0f, 6.5f, -18.2f), new Vector3(17f, 0.14f, 2.2f), M_CanopyWhite, root);
            // 入口雨棚 + 双细柱
            Cube("EntranceCanopy", new Vector3(0f, 3.6f, -16.6f), new Vector3(6f, 0.15f, 2.6f), M_CanopyWhite, root);
            Cylinder("EntrPoleL", new Vector3(-2.6f, 1.8f, -15.6f), new Vector3(0.12f, 1.8f, 0.12f), M_CanopyWhite, root);
            Cylinder("EntrPoleR", new Vector3(2.6f, 1.8f, -15.6f), new Vector3(0.12f, 1.8f, 0.12f), M_CanopyWhite, root);
            // 站名题字
            Cube("StationSignBoard", new Vector3(0f, 7.4f, -21.4f), new Vector3(8.5f, 1.5f, 0.35f), M_SignalBox, root);
            MakeText3D("StationName", "数字孪生站", new Vector3(0f, 7.42f, -21.1f), 0.62f,
                new Color(0.55f, 0.95f, 1f), root);

            // ===== 站台设施：长椅×2 / 灯箱×4 / 「1站台」吊牌×2 =====
            BuildBench(root, -12f);
            BuildBench(root, 8f);
            foreach (float x in new[] { -18f, -6f, 6f, 18f })
            {
                Cylinder($"LampPole{x}", new Vector3(x, 2.85f, -15f), new Vector3(0.09f, 1.6f, 0.09f), M_Pole, root);
                Sphere($"LampHead{x}", new Vector3(x, 4.55f, -15f), 0.35f, M_Headlight, root);
            }
            BuildPlatformSign(root, -8f);
            BuildPlatformSign(root, 8f);
        }

        /// <summary>站台长椅（木面 + 靠背 + 双钢腿，立于站台面）</summary>
        static void BuildBench(Transform root, float x)
        {
            Cube($"BenchSeat{x}", new Vector3(x, 1.7f, -14.2f), new Vector3(1.8f, 0.1f, 0.55f), M_BenchWood, root);
            var back = Cube($"BenchBack{x}", new Vector3(x, 2.0f, -14.5f), new Vector3(1.8f, 0.55f, 0.08f), M_BenchWood, root);
            back.transform.rotation = Quaternion.Euler(-10f, 0f, 0f);
            Cube($"BenchLegL{x}", new Vector3(x - 0.7f, 1.475f, -14.2f), new Vector3(0.12f, 0.45f, 0.45f), M_TrainBogie, root);
            Cube($"BenchLegR{x}", new Vector3(x + 0.7f, 1.475f, -14.2f), new Vector3(0.12f, 0.45f, 0.45f), M_TrainBogie, root);
        }

        /// <summary>「1站台」吊牌（双吊杆悬挂于雨棚下，面向股道）</summary>
        static void BuildPlatformSign(Transform root, float x)
        {
            Cube($"SignRodL{x}", new Vector3(x - 0.8f, 5.05f, -11.3f), new Vector3(0.05f, 0.6f, 0.05f), M_Pole, root);
            Cube($"SignRodR{x}", new Vector3(x + 0.8f, 5.05f, -11.3f), new Vector3(0.05f, 0.6f, 0.05f), M_Pole, root);
            Cube($"SignBoard{x}", new Vector3(x, 4.35f, -11.3f), new Vector3(2.4f, 1.0f, 0.12f), M_SignalBox, root);
            MakeText3D($"SignText{x}", "1站台", new Vector3(x, 4.35f, -11.22f), 0.32f,
                new Color(0.55f, 0.95f, 1f), root);
        }

        /// <summary>3D文字（TextMesh，默认面向+Z即站台/股道方向；yaw 可转向）</summary>
        static TextMesh MakeText3D(string name, string content, Vector3 pos, float charSize, Color color,
            Transform parent, float yaw = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var tm = go.AddComponent<TextMesh>();
            tm.text = content;
            tm.fontSize = 72;
            tm.characterSize = charSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            return tm;
        }
    }
}
