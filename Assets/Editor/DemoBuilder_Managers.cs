using System.Collections.Generic;
using UnityEngine;

namespace RailTwin.EditorTools
{
    /// <summary>场景搭建分部：管理器、相机灯光、联锁进路表配置。</summary>
    public static partial class DemoBuilder
    {
        static GameObject BuildManagers(TrainController train)
        {
            var go = new GameObject("DemoSystem");
            go.AddComponent<DeviceManager>();
            go.AddComponent<MockIoTManager>();
            go.AddComponent<WeatherService>();
            go.AddComponent<DeviceRaycaster>();

            var rm = go.AddComponent<RouteManager>();
            rm.train = train;

            // 第5栏目：驾驶模式管理器（联锁自动 ↔ 手动驾驶）
            var dmm = go.AddComponent<DriveModeManager>();
            dmm.driver = train.GetComponent<TrainDriver>();
            return go;
        }

        static void BuildCameraAndLight(TrainController train)
        {
            // 相机
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            camGo.AddComponent<AudioListener>();
            var cc = camGo.AddComponent<CameraController>();
            cc.target = new Vector3(0f, 0f, -4f);
            cc.distance = 55f;
            cc.yaw = 0f;
            cc.pitch = 38f;
            // 预设机位：0~3对应四大面板（全景/站台/信号机特写/道岔咽喉），
            // 4=第5栏目「信号与列车联动」驾驶全景，5=北侧联动演示区（F10）
            cc.poses = new[]
            {
                new CameraPose { name = "全景",   target = new Vector3(0f, 0f, -4f),    yaw = 0f,   pitch = 38f, distance = 55f },
                new CameraPose { name = "站台",   target = new Vector3(0f, 1.5f, -13f), yaw = 170f, pitch = 14f, distance = 24f },
                new CameraPose { name = "信号机", target = new Vector3(-48f, 3f, 2.5f), yaw = 90f,  pitch = 12f, distance = 14f },
                new CameraPose { name = "道岔",   target = new Vector3(-30f, 0.5f, -2f), yaw = -25f, pitch = 32f, distance = 20f },
                new CameraPose { name = "联动驾驶", target = new Vector3(-20f, 1f, 2f), yaw = 0f,   pitch = 24f, distance = 45f },
                new CameraPose { name = "联动演示", target = new Vector3(5f, 1f, 16f),  yaw = 0f,   pitch = 20f, distance = 42f },
            };
            cc.flyDuration = 1.6f;

            // 第5栏目：列车三视角（与轨道相机 enabled 互斥）
            var tcam = camGo.AddComponent<TrainCamera>();
            tcam.orbit = cc;
            tcam.train = train.transform;
            tcam.cabAnchor = train.transform.Find("CabAnchor");
            camGo.transform.SetPositionAndRotation(
                new Vector3(0f, 32f, -48f), Quaternion.Euler(38f, 0f, 0f));

            // URP相机附加数据
            var urpCam = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = false;

            // 主平行光
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.96f, 0.88f);
            light.intensity = 1.8f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // 补光（反方向冷色低强度，避免背光面死黑）
            var fillGo = new GameObject("Fill Light");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.75f, 0.85f, 1f);
            fill.intensity = 0.6f;
            fill.shadows = LightShadows.None;
            fillGo.transform.rotation = Quaternion.Euler(35f, 150f, 0f);

            // 给射线拾取器赋相机引用
            Object.FindObjectOfType<DeviceRaycaster>().cam = cam;
        }

        static void ConfigureRoutes(RouteManager rm)
        {
            // 进路1：X→S1 I道接车进路（正线，绿灯）
            var r1 = new RouteDef
            {
                routeId = "R_I",
                routeName = "X→S1（I道接车进路）",
                startSignalId = "X",
                aspect = SignalAspect.Green,
                sectionIds = new List<string> { "JG", "1DG", "IIG", "2DG" },
                turnoutReqs = new List<TurnoutReq>
                {
                    new TurnoutReq { turnoutId = "T1", position = TurnoutPosition.Normal },
                    new TurnoutReq { turnoutId = "T2", position = TurnoutPosition.Normal },
                },
                trainPath = new List<Vector3>
                {
                    new Vector3(-85f, 0f, 0f),
                    new Vector3(-55f, 0f, 0f),
                    new Vector3(-25f, 0f, 0f),
                    new Vector3(25f, 0f, 0f),
                    new Vector3(55f, 0f, 0f),
                    new Vector3(85f, 0f, 0f),
                },
            };

            // 进路2：X→S2 1G接车进路（侧线，黄灯）
            var r2 = new RouteDef
            {
                routeId = "R_1G",
                routeName = "X→S2（1G接车进路）",
                startSignalId = "X",
                aspect = SignalAspect.Yellow,
                sectionIds = new List<string> { "JG", "1DG", "1G", "2DG" },
                turnoutReqs = new List<TurnoutReq>
                {
                    new TurnoutReq { turnoutId = "T1", position = TurnoutPosition.Reverse },
                    new TurnoutReq { turnoutId = "T2", position = TurnoutPosition.Reverse },
                },
                trainPath = new List<Vector3>
                {
                    new Vector3(-85f, 0f, 0f),
                    new Vector3(-55f, 0f, 0f),
                    new Vector3(-38f, 0f, 0f),
                    new Vector3(-20f, 0f, -8f),
                    new Vector3(20f, 0f, -8f),
                    new Vector3(38f, 0f, 0f),
                    new Vector3(55f, 0f, 0f),
                    new Vector3(85f, 0f, 0f),
                },
            };

            rm.routes = new List<RouteDef> { r1, r2 };
        }
    }
}
