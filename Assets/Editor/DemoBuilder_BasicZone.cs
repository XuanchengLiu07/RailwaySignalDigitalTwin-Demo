using UnityEngine;
using RailTwin.Basic;

namespace RailTwin.EditorTools
{
    /// <summary>
    /// 场景搭建分部：联动演示区——把「基础教学场景」融入完整站场。
    /// 在站场北侧（z=16，与正线平行）铺设一段直轨道，配红绿双色信号机与简化列车，
    /// 信号每5秒自动红绿交替，列车循环演示"绿灯通行→红灯制动停车→变绿重启"。
    /// 与南站场的完整联锁进路形成 入门 → 进阶 同场对照。机位：F10。
    /// </summary>
    public static partial class DemoBuilder
    {
        const float ZoneZ = 16f;    // 演示区股道中心线

        static void BuildBasicZone()
        {
            var root = new GameObject("BasicZone").transform;

            var mSleeper = Mat("M_Sleeper", new Color(0.25f, 0.19f, 0.13f), 0f, 0.2f);
            var mStop = Mat("M_StopLine", new Color(0.90f, 0.90f, 0.90f), 0f, 0.6f, new Color(1.5f, 1.5f, 1.5f));

            // ===== 直轨道（x -65 ~ +65） =====
            var track = new GameObject("Track").transform;
            track.SetParent(root, false);
            KillCol(Cube("Ballast", new Vector3(0f, 0.075f, ZoneZ), new Vector3(130f, 0.15f, 3.0f), M_Ballast, track));
            KillCol(Cube("RailL", new Vector3(0f, 0.24f, ZoneZ + 0.75f), new Vector3(130f, 0.18f, 0.12f), M_Rail, track));
            KillCol(Cube("RailR", new Vector3(0f, 0.24f, ZoneZ - 0.75f), new Vector3(130f, 0.18f, 0.12f), M_Rail, track));
            var sleepers = new GameObject("Sleepers").transform;
            sleepers.SetParent(track, false);
            for (float x = -64f; x <= 64f; x += 1.1f)
                KillCol(Cube("Sleeper", new Vector3(x, 0.19f, ZoneZ), new Vector3(0.22f, 0.08f, 2.2f), mSleeper, sleepers));

            // ===== 红绿双色信号机（x=20，股道北侧，面向来车） =====
            var sigGo = new GameObject("BasicSignal");
            sigGo.transform.SetParent(root, false);
            sigGo.transform.position = new Vector3(20f, 0f, ZoneZ + 2.2f);
            Vector3 sp = sigGo.transform.position;
            KillCol(Cube("Base", sp + Vector3.up * 0.2f, new Vector3(0.8f, 0.4f, 0.8f), M_Pole, sigGo.transform));
            KillCol(Cylinder("Pole", sp + Vector3.up * 2.6f, new Vector3(0.16f, 2.4f, 0.16f), M_Pole, sigGo.transform));
            KillCol(Cube("SignalBox", sp + Vector3.up * 4.6f, new Vector3(0.7f, 1.3f, 0.45f), M_SignalBox, sigGo.transform));
            var lampR = Sphere("LampRed", sp + new Vector3(0f, 4.9f, -0.3f), 0.36f, LampRedOff, sigGo.transform);
            var lampG = Sphere("LampGreen", sp + new Vector3(0f, 4.3f, -0.3f), 0.36f, LampGreenOn, sigGo.transform);
            KillCol(lampR);
            KillCol(lampG);

            var sig = sigGo.AddComponent<BasicSignal>();
            sig.aspect = BasicSignalAspect.Green;   // 初始绿灯，自动交替
            sig.autoMode = true;
            sig.interval = 5f;
            sig.redLamp = lampR.GetComponent<Renderer>();
            sig.greenLamp = lampG.GetComponent<Renderer>();
            sig.redOn = LampRedOn; sig.redOff = LampRedOff;
            sig.greenOn = LampGreenOn; sig.greenOff = LampGreenOff;

            // ===== 停车线（信号机前方2.5m） =====
            var stop = KillCol(Cube("BasicStopLine", new Vector3(17.5f, 0.34f, ZoneZ),
                new Vector3(0.35f, 0.04f, 2.6f), mStop, root));

            // ===== 复兴号 CR400AF 短编组（头车+1中间车，车头前端=根节点，朝+X） =====
            var trainGo = FuxingTrainBuilder.Build("BasicTrain", 1, false);
            trainGo.transform.SetParent(root, false);
            trainGo.transform.position = new Vector3(-40f, 0f, ZoneZ);
            trainGo.transform.rotation = Quaternion.Euler(0f, 90f, 0f);   // 前部朝+X运行方向

            var train = trainGo.AddComponent<BasicTrain>();
            train.maxSpeed = 8f;
            train.accel = 4f;
            train.direction = Vector3.right;
            train.startX = -40f;   // 长编组循环起点：车尾-63.85 保持在轨（轨道-65~+65）

            // ===== 信号-列车联动接线（联锁逻辑雏形；根节点=车头前端，停车语义精确） =====
            var link = trainGo.AddComponent<BasicSignalTrainLink>();
            link.train = train;
            link.signal = sig;
            link.stopLine = stop.transform;
            link.margin = 0.5f;

            // ===== 迷你站台（北侧从简：低矮站台条 + 双柱短棚 + 小牌，不遮挡主站） =====
            KillCol(Cube("ZonePlatform", new Vector3(0f, 0.3f, 20.5f), new Vector3(40f, 0.6f, 3f), M_Platform, root));
            KillCol(Cube("ZonePlatformEdge", new Vector3(0f, 0.62f, 19.15f), new Vector3(40f, 0.05f, 0.3f), M_PlatformEdge, root));
            KillCol(Cylinder("ZoneCanopyPole1", new Vector3(-8f, 2.1f, 21.4f), new Vector3(0.14f, 1.5f, 0.14f), M_Pole, root));
            KillCol(Cylinder("ZoneCanopyPole2", new Vector3(8f, 2.1f, 21.4f), new Vector3(0.14f, 1.5f, 0.14f), M_Pole, root));
            KillCol(Cube("ZoneCanopy", new Vector3(0f, 3.7f, 20.9f), new Vector3(20f, 0.12f, 3.2f), M_Roof, root));
            KillCol(Cylinder("ZoneSignPole", new Vector3(0f, 1.2f, 21.2f), new Vector3(0.06f, 1.2f, 0.06f), M_Pole, root));
            KillCol(Cube("ZoneSignBoard", new Vector3(0f, 2.4f, 21.2f), new Vector3(3.2f, 0.7f, 0.1f), M_SignalBox, root));
            MakeText3D("ZoneSignText", "联动演示线", new Vector3(0f, 2.4f, 21.12f), 0.28f,
                new Color(0.55f, 0.95f, 1f), root, 180f);   // 面向股道（-Z）
        }

        static GameObject KillCol(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c != null) Object.DestroyImmediate(c);
            return go;
        }
    }
}
