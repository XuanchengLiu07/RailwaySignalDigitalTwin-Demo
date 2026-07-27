using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// 列车控制器：沿进路路径点自动运行，
    /// 根据所在轨道区段范围实时触发占用(红光带)/出清(恢复空闲)。
    /// </summary>
    public class TrainController : MonoBehaviour
    {
        [Header("运行参数")]
        public float speed = 10f;        // m/s
        public float turnSpeed = 6f;     // 转向平滑

        RouteDef route;
        TrackSection currentSection;
        System.Action onArrived;

        // 弦向贴轨：车体朝向 = 车头点到车尾点的弦方向（消除过岔折角横甩出轨）
        ChordFollower chord;
        float bodyLength = -1f;   // 延迟测量（激活后渲染包围盒才有效）

        /// <summary>列车当前所在区段（供第5栏目联动遥测显示）</summary>
        public TrackSection CurrentSection => currentSection;

        public void RunRoute(RouteDef r, System.Action arrived)
        {
            route = r;
            onArrived = arrived;
            gameObject.SetActive(true);
            transform.position = r.trainPath[0];
            if (r.trainPath.Count > 1)
            {
                Vector3 dir = r.trainPath[1] - r.trainPath[0];
                if (dir.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.LookRotation(dir);
            }
            // 重置弦向轨迹，从起点重新记录
            if (chord == null) chord = new ChordFollower();
            chord.Reset();
            chord.Push(transform.position);
            if (bodyLength < 0f) bodyLength = ChordFollower.MeasureBodyLength(gameObject);
            StartCoroutine(RunRoutine());
        }

        IEnumerator RunRoutine()
        {
            var path = route.trainPath;
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 target = path[i];
                while (Vector3.Distance(transform.position, target) > 0.1f)
                {
                    transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
                    // 弦向贴轨：记录车头轨迹，车体朝向 = 车头到车尾（回退一个车长）的弦方向。
                    // 位置推进逻辑不变，仅替换原来的 Slerp 滞后转向（过岔折角横甩出轨的根因）
                    if (chord != null)
                    {
                        chord.Push(transform.position);
                        var tail = chord.BackPoint(bodyLength * 0.5f);
                        var rot = ChordFollower.ChordRotation(transform.position, tail);
                        if (rot != Quaternion.identity)
                            transform.rotation = rot;
                    }
                    RefreshSection(route.sectionIds);
                    yield return null;
                }
            }

            // 到达终点：出清最后区段，隐藏列车
            LeaveSection();
            gameObject.SetActive(false);
            onArrived?.Invoke();
        }

        /// <summary>
        /// 区段占用/出清检测（联锁自动走行与第5栏目手动驾驶共用）：
        /// 出清旧区段恢复空闲，占用新区段点亮红光带。
        /// </summary>
        public void RefreshSection(List<string> sectionIds)
        {
            var found = FindSectionAt(transform.position, sectionIds);
            if (found == currentSection) return;

            if (currentSection != null)
            {
                // 出清：进路逐段解锁，恢复空闲
                currentSection.SetState(SectionState.Free);
                LogManager.Log($"[行车] 区段 {currentSection.deviceName} 出清");
            }
            currentSection = found;
            if (currentSection != null)
            {
                currentSection.SetState(SectionState.Occupied);
                LogManager.Log($"[行车] 列车占用区段 {currentSection.deviceName}");
            }
        }

        /// <summary>出清当前区段（到达终点/折返/退出手动模式时调用）</summary>
        public void LeaveSection()
        {
            if (currentSection != null)
            {
                currentSection.SetState(SectionState.Free);
                LogManager.Log($"[行车] 区段 {currentSection.deviceName} 出清");
                currentSection = null;
            }
        }

        TrackSection FindSectionAt(Vector3 pos, List<string> sectionIds)
        {
            if (sectionIds == null) return null;
            foreach (var sid in sectionIds)
            {
                var sec = DeviceManager.Instance.Get<TrackSection>(sid);
                if (sec != null && sec.Contains(pos)) return sec;
            }
            return null;
        }
    }
}
