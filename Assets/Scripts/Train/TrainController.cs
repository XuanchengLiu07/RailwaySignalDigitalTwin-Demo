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
                    Vector3 dir = target - transform.position;
                    if (dir.sqrMagnitude > 0.001f)
                    {
                        var rot = Quaternion.LookRotation(dir);
                        transform.rotation = Quaternion.Slerp(transform.rotation, rot, turnSpeed * Time.deltaTime);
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
