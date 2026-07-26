using UnityEngine;
using UnityEngine.UI;

namespace RailTwin
{
    /// <summary>
    /// 菜单按钮绑定器：运行时绑定按钮点击到 PanelManager.SwitchPanel，
    /// 避免场景序列化委托丢失问题。
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class UIButtonBinder : MonoBehaviour
    {
        public int panelIndex;

        void Start()
        {
            GetComponent<Button>().onClick.AddListener(
                () => PanelManager.Instance?.SwitchPanel(panelIndex));
        }
    }
}
