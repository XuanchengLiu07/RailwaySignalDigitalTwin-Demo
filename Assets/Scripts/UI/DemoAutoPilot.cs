using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// 演示快捷键（演讲/验收辅助）：
    /// F1~F4 切换面板（介绍/天气/交互/信号控制）  F5 办理I道接车进路  F6 办理1G接车进路
    /// F7 发车  F8 复位  F9 查询天气（北京）  F10 飞至北侧「联动演示区」机位
    /// C 循环列车视角（外部机位/列车跟随/驾驶室，第5栏目）
    /// Play时自动创建，无需手动挂载。
    /// </summary>
    public class DemoAutoPilot : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoCreate()
        {
            var go = new GameObject("DemoAutoPilot");
            go.AddComponent<DemoAutoPilot>();
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F1)) PanelManager.Instance?.SwitchPanel(0);
            else if (Input.GetKeyDown(KeyCode.F2)) PanelManager.Instance?.SwitchPanel(1);
            else if (Input.GetKeyDown(KeyCode.F3)) PanelManager.Instance?.SwitchPanel(2);
            else if (Input.GetKeyDown(KeyCode.F4)) PanelManager.Instance?.SwitchPanel(3);
            else if (Input.GetKeyDown(KeyCode.F5)) RouteManager.Instance?.EstablishRoute(0);
            else if (Input.GetKeyDown(KeyCode.F6)) RouteManager.Instance?.EstablishRoute(1);
            else if (Input.GetKeyDown(KeyCode.F7)) RouteManager.Instance?.DispatchTrain();
            else if (Input.GetKeyDown(KeyCode.F8)) RouteManager.Instance?.ResetAll();
            else if (Input.GetKeyDown(KeyCode.F9)) FindFirstObjectByType<WeatherPanel>()?.Query();
            else if (Input.GetKeyDown(KeyCode.F10)) FindFirstObjectByType<CameraController>()?.FlyTo(5); // 联动演示区机位（poses[5]）
            else if (Input.GetKeyDown(KeyCode.C)) FindFirstObjectByType<TrainCamera>()?.CycleView();      // 列车三视角循环
        }
    }
}
