using UnityEngine;

namespace RailTwin.EditorTools
{
    /// <summary>
    /// 场景搭建分部：站场主列车——复兴号 CR400AF 三节编组（第5栏目「信号与列车联动」用车）。
    /// 建模由共享建模器 FuxingTrainBuilder 完成（根节点=车头前端，前部朝局部+Z，带驾驶室内饰）；
    /// 本类仅负责摆放初始位置与挂接 TrainController（联锁自动）/ TrainDriver（手动驾驶+ATP）。
    /// </summary>
    public static partial class DemoBuilder
    {
        static TrainController BuildTrain()
        {
            var go = FuxingTrainBuilder.Build("Train", 2, true);
            go.transform.position = new Vector3(-85f, 0f, 0f);   // 车头于西端起点待命（进路 trainPath 起点）

            var tc = go.AddComponent<TrainController>();
            tc.speed = 10f;
            go.AddComponent<TrainDriver>();   // 手动驾驶（默认待命，切手动模式后启用）

            go.SetActive(false);
            return tc;
        }

        /// <summary>备车（列车池第2列）：同款 CR400AF，无手动驾驶组件，供多车追踪/自动调度使用。</summary>
        static TrainController BuildSpareTrain()
        {
            var go = FuxingTrainBuilder.Build("Train_2", 2, true);
            go.transform.position = new Vector3(-95f, 0f, 0f);   // 西端后方待命（隐藏）

            var tc = go.AddComponent<TrainController>();
            tc.speed = 10f;

            go.SetActive(false);
            return tc;
        }
    }
}
