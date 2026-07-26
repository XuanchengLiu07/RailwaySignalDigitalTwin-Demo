using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// 轨道区段：空闲(暗灰)/进路锁闭(白光带)/占用(红光带)。
    /// 通过状态光带材质切换显示，提供XZ矩形范围检测列车位置。
    /// </summary>
    public class TrackSection : SignalDevice
    {
        [Header("状态光带渲染器")]
        public Renderer stateBelt;

        [Header("状态材质：空闲/锁闭/占用")]
        public Material freeMat, lockedMat, occupiedMat;

        [Header("区段范围（世界坐标XZ矩形）")]
        public Vector2 center;   // x=世界X, y=世界Z
        public Vector2 size;     // x=长度, y=宽度

        [Header("状态")]
        public SectionState state = SectionState.Free;

        public override DeviceType Type => DeviceType.Section;

        void Start() => ApplyState();

        public void SetState(SectionState s)
        {
            state = s;
            ApplyState();
        }

        void ApplyState()
        {
            if (stateBelt == null) return;
            stateBelt.sharedMaterial = state switch
            {
                SectionState.Locked => lockedMat,
                SectionState.Occupied => occupiedMat,
                _ => freeMat,
            };
        }

        /// <summary>判断世界坐标点是否落在本区段范围内</summary>
        public bool Contains(Vector3 worldPos)
        {
            return Mathf.Abs(worldPos.x - center.x) <= size.x * 0.5f
                && Mathf.Abs(worldPos.z - center.y) <= size.y * 0.5f;
        }

        public override string GetPropertyText()
        {
            string stateName = state switch
            {
                SectionState.Locked => "进路锁闭（白光带）",
                SectionState.Occupied => "占用（红光带）",
                _ => "空闲",
            };
            return base.GetPropertyText() + $"\n区段状态：{stateName}";
        }
    }
}
