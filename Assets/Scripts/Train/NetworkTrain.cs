using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// 路网列车：沿折线路径巡航（平滑加减速、转向、限速、终点精准停车）。
    /// 由 NetworkRunner 驱动。支持带弯道的线网路径。
    /// </summary>
    public class NetworkTrain : MonoBehaviour
    {
        [Header("标识")]
        public string trainNo;

        [Header("运行参数")]
        public float turnSpeed = 6f;

        int direction;      // 0=下行 1=上行
        float speed;

        /// <summary>在指定位置初始化（车头朝向下一个路径点方向）</summary>
        public void InitAt(Vector3 pos, int dir, string no)
        {
            trainNo = no;
            direction = dir;
            speed = 0f;
            transform.position = pos;
        }

        /// <summary>
        /// 沿折线路径运行：从 path[0] 巡航至终点（梯形速度曲线，终点精准停车）。
        /// 当前位置即视为 path[0]（已 InitAt 对位）。
        /// </summary>
        public IEnumerator RunPath(List<Vector3> path, float maxSpeed, float accel)
        {
            if (path == null || path.Count < 2) yield break;

            int idx = 1;
            Vector3 target = path[idx];
            float totalRemain = PathRemain(path, idx - 1);

            while (true)
            {
                float remain = totalRemain;
                if (remain < 0.05f) break;

                // 目标速度：限速 与 制动曲线 v=√(2·a·d) 取小
                float brakeV = Mathf.Sqrt(2f * accel * remain);
                float targetV = Mathf.Min(maxSpeed, brakeV);
                speed = Mathf.MoveTowards(speed, targetV, accel * Time.deltaTime);

                float step = speed * Time.deltaTime;
                Vector3 pos = transform.position;
                Vector3 toT = target - pos;
                float dist = toT.magnitude;

                if (step >= dist)
                {
                    // 到达本路径点，推进到下一个
                    pos = target;
                    totalRemain -= dist;
                    idx++;
                    if (idx >= path.Count) { transform.position = pos; break; }
                    target = path[idx];
                }
                else
                {
                    pos += toT.normalized * step;
                    totalRemain -= step;
                }

                // 平滑转向（朝运行方向）
                Vector3 dir = target - pos;
                dir.y = 0;
                if (dir.sqrMagnitude > 0.001f)
                {
                    var rot = Quaternion.LookRotation(dir);
                    transform.rotation = Quaternion.Slerp(transform.rotation, rot, turnSpeed * Time.deltaTime);
                }

                transform.position = pos;
                yield return null;
            }
            speed = 0f;
        }

        /// <summary>从 path[fromIdx]（当前位置）到终点的剩余里程</summary>
        float PathRemain(List<Vector3> path, int fromIdx)
        {
            float d = 0f;
            Vector3 prev = transform.position;
            for (int i = fromIdx + 1; i < path.Count; i++)
            {
                d += Vector3.Distance(prev, path[i]);
                prev = path[i];
            }
            return d;
        }
    }
}
