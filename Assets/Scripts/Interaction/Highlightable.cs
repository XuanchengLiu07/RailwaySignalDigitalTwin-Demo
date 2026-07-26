using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// 设备高亮器：点击选中时将主体材质切换为高亮发光材质，取消时恢复原材质。
    /// 只作用于配置的主体渲染器，不影响信号机灯泡/区段状态光带。
    /// </summary>
    public class Highlightable : MonoBehaviour
    {
        [Header("参与高亮的渲染器（设备主体）")]
        public Renderer[] targets;

        [Header("高亮材质")]
        public Material highlightMat;

        Material[][] originals;
        bool highlighted;

        void Awake()
        {
            if (targets == null) return;
            originals = new Material[targets.Length][];
            for (int i = 0; i < targets.Length; i++)
                if (targets[i] != null) originals[i] = targets[i].sharedMaterials;
        }

        public void SetHighlight(bool on)
        {
            if (highlighted == on || targets == null || highlightMat == null) return;
            highlighted = on;
            for (int i = 0; i < targets.Length; i++)
            {
                var r = targets[i];
                if (r == null || originals[i] == null) continue;
                if (on)
                {
                    var mats = new Material[originals[i].Length];
                    for (int j = 0; j < mats.Length; j++) mats[j] = highlightMat;
                    r.sharedMaterials = mats;
                }
                else
                {
                    r.sharedMaterials = originals[i];
                }
            }
        }
    }
}
