using UnityEngine;
using UnityEngine.EventSystems;

namespace RailTwin
{
    /// <summary>
    /// 设备点击交互（对应书中第8章构件交互）：
    /// 左键射线拾取场景中的信号设备，高亮显示并打开属性面板。
    /// 点击UI或空白处取消选中。
    /// </summary>
    public class DeviceRaycaster : MonoBehaviour
    {
        public Camera cam;
        Highlightable current;

        void Update()
        {
            if (!Input.GetMouseButtonDown(0)) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;

            var ray = cam.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out var hit, 500f))
            {
                var h = hit.collider.GetComponentInParent<Highlightable>();
                if (h != null)
                {
                    Select(h);
                    return;
                }
            }
            Select(null);
        }

        void Select(Highlightable h)
        {
            if (current == h) return;
            if (current != null) current.SetHighlight(false);
            current = h;
            if (current != null)
            {
                current.SetHighlight(true);
                var device = current.GetComponent<SignalDevice>();
                if (device != null) PanelManager.Instance?.ShowDevice(device);
            }
        }
    }
}
