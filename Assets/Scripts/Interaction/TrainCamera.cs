using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// 列车视角控制器（第5栏目「信号与列车联动」）：
    /// Orbit 外部机位（既有轨道相机）/ Chase 列车跟随（第三视角）/ Cab 驾驶室（第一视角）。
    /// 与 CameraController 同挂主相机、enabled 互斥切换，CameraController 本体零改动。
    /// 视角与驾驶模式解耦：仅跟随 Train transform——联锁自动发车走行时同样可上车观察；
    /// 列车未激活（未发车/已隐藏）时自动优雅回退外部机位。
    /// 驾驶室视角下右键拖动可小幅转头（yaw±60° / pitch±25°）。
    /// </summary>
    public class TrainCamera : MonoBehaviour
    {
        public enum ViewMode { Orbit, Chase, Cab }

        [Header("引用（由场景搭建脚本接线）")]
        public CameraController orbit;   // 既有轨道相机
        public Transform train;          // 复兴号根节点
        public Transform cabAnchor;      // 驾驶室司机位锚点（列车子对象）

        [Header("跟随参数")]
        public float chaseBack = 17f;    // 第三视角后撤距离
        public float chaseUp = 7f;       // 第三视角抬升高度
        public float followSmooth = 5f;  // 跟随阻尼（越大越紧）

        public ViewMode Mode { get; private set; } = ViewMode.Orbit;

        /// <summary>视角切换事件（供CabDashboard等UI监听）</summary>
        public event System.Action<ViewMode> OnViewChanged;

        float lookYaw, lookPitch;        // 驾驶室内转头偏角

        void LateUpdate()
        {
            if (Mode == ViewMode.Orbit) return;   // 外部机位由 CameraController 全权负责

            // 列车未激活：自动回退外部机位
            if (train == null || !train.gameObject.activeInHierarchy)
            {
                SetView(ViewMode.Orbit);
                return;
            }

            if (Mode == ViewMode.Chase)
            {
                // 第三视角：列车后上方阻尼跟随，注视车头前方
                Vector3 desired = train.position - train.forward * chaseBack + Vector3.up * chaseUp;
                float k = 1f - Mathf.Exp(-followSmooth * Time.deltaTime);
                transform.position = Vector3.Lerp(transform.position, desired, k);
                Vector3 lookAt = train.position + train.forward * 8f + Vector3.up * 2f;
                var rot = Quaternion.LookRotation(lookAt - transform.position);
                transform.rotation = Quaternion.Slerp(transform.rotation, rot, k);
            }
            else // Cab 驾驶室第一视角
            {
                transform.position = cabAnchor != null ? cabAnchor.position : train.position + Vector3.up * 3f;
                if (Input.GetMouseButton(1))
                {
                    lookYaw = Mathf.Clamp(lookYaw + Input.GetAxis("Mouse X") * 3f, -60f, 60f);
                    lookPitch = Mathf.Clamp(lookPitch - Input.GetAxis("Mouse Y") * 3f, -25f, 25f);
                }
                var baseRot = cabAnchor != null ? cabAnchor.rotation : train.rotation;
                transform.rotation = baseRot * Quaternion.Euler(lookPitch, lookYaw, 0f);
            }
        }

        /// <summary>切换视角（面板按钮 / C键循环）</summary>
        public void SetView(ViewMode m)
        {
            // 目标视角需要列车在场；不在场则回退外部机位并提示
            if (m != ViewMode.Orbit && (train == null || !train.gameObject.activeInHierarchy))
            {
                if (Mode != ViewMode.Orbit || (orbit != null && !orbit.enabled))
                    LogManager.Log("[视角] 列车未激活，无法上车观察，已回退外部机位");
                m = ViewMode.Orbit;
            }
            Mode = m;
            lookYaw = 0f; lookPitch = 0f;
            if (orbit != null) orbit.enabled = (m == ViewMode.Orbit);
            OnViewChanged?.Invoke(m);
        }

        /// <summary>循环：外部机位 → 列车跟随 → 驾驶室 → 外部机位</summary>
        public void CycleView() => SetView((ViewMode)(((int)Mode + 1) % 3));
    }
}
