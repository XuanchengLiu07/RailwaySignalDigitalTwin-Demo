using System.Collections;
using UnityEngine;

namespace RailTwin
{
    /// <summary>相机预设机位（对应书中按按钮飞相机的效果）</summary>
    [System.Serializable]
    public class CameraPose
    {
        public string name;
        public Vector3 target;
        public float yaw;
        public float pitch;
        public float distance;
    }

    /// <summary>
    /// 轨道相机：右键拖动旋转视角、滚轮缩放、中键拖动平移。
    /// 支持预设机位飞行（SmoothStep缓动，等效书中DOTween相机切换，零外部依赖），
    /// 用户手动操作时自动打断飞行。
    /// </summary>
    public class CameraController : MonoBehaviour
    {
        [Header("观察目标（站场中心）")]
        public Vector3 target = new Vector3(0f, 0f, -4f);

        [Header("视角参数")]
        public float distance = 55f;
        public float yaw = 0f;       // 水平角：0=从南向北看
        public float pitch = 38f;    // 俯仰角

        [Header("操作速度")]
        public float minDist = 12f, maxDist = 140f;
        public float rotateSpeed = 4f;
        public float panSpeed = 3f;
        public float zoomSpeed = 40f;

        [Header("预设机位（对应四大面板，切面板自动飞行）")]
        public CameraPose[] poses;
        public float flyDuration = 1.6f;

        Coroutine flying;

        /// <summary>飞行到预设机位（PanelManager切面板时调用）</summary>
        public void FlyTo(int poseIndex)
        {
            if (poses == null || poseIndex < 0 || poseIndex >= poses.Length || poses[poseIndex] == null) return;
            if (flying != null) StopCoroutine(flying);
            flying = StartCoroutine(FlyRoutine(poses[poseIndex]));
        }

        /// <summary>
        /// 飞行定位到任意世界坐标（第六板块「高铁站控制室」2D下钻联动调用）。
        /// 保持当前水平角，以指定距离/俯角观察目标；纯增量方法，不影响预设机位与手动控制。
        /// </summary>
        public void FocusOn(Vector3 worldPos, float dist = 28f, float pitchAngle = 42f)
        {
            var pose = new CameraPose
            {
                name = "下钻定位",
                target = worldPos,
                yaw = yaw,
                pitch = Mathf.Clamp(pitchAngle, 8f, 85f),
                distance = Mathf.Clamp(dist, minDist, maxDist),
            };
            if (flying != null) StopCoroutine(flying);
            flying = StartCoroutine(FlyRoutine(pose));
        }

        IEnumerator FlyRoutine(CameraPose pose)
        {
            Vector3 fromTarget = target;
            float fromYaw = yaw, fromPitch = pitch, fromDist = distance;
            float t = 0f;
            while (t < flyDuration)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / flyDuration));
                target = Vector3.Lerp(fromTarget, pose.target, k);
                yaw = Mathf.LerpAngle(fromYaw, pose.yaw, k);
                pitch = Mathf.Lerp(fromPitch, pose.pitch, k);
                distance = Mathf.Lerp(fromDist, pose.distance, k);
                yield return null;
            }
            flying = null;
        }

        void LateUpdate()
        {
            bool userInput = false;

            // 右键拖动：旋转
            if (Input.GetMouseButton(1))
            {
                yaw += Input.GetAxis("Mouse X") * rotateSpeed;
                pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * rotateSpeed, 8f, 85f);
                userInput = true;
            }

            // 中键拖动：平移
            if (Input.GetMouseButton(2))
            {
                var yawRot = Quaternion.Euler(0f, yaw, 0f);
                Vector3 right = yawRot * Vector3.right;
                Vector3 fwd = yawRot * Vector3.forward;
                float scale = panSpeed * distance * 0.01f;
                target -= right * Input.GetAxis("Mouse X") * scale;
                target -= fwd * Input.GetAxis("Mouse Y") * scale;
                userInput = true;
            }

            // 滚轮：缩放
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.001f)
            {
                distance = Mathf.Clamp(distance - scroll * zoomSpeed, minDist, maxDist);
                userInput = true;
            }

            // 用户手动操作时打断飞行
            if (userInput && flying != null)
            {
                StopCoroutine(flying);
                flying = null;
            }

            var rot = Quaternion.Euler(pitch, yaw, 0f);
            transform.SetPositionAndRotation(target - rot * Vector3.forward * distance, rot);
        }
    }
}
