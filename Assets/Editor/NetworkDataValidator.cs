using UnityEditor;
using UnityEngine;

namespace RailTwin.EditorTools
{
    /// <summary>路网数据校验：加载 Line_JingJin.json 并做完整性检查（菜单/命令行双入口）。</summary>
    public static class NetworkDataValidator
    {
        [MenuItem("Tools/轨道交通数字孪生/校验路网数据")]
        public static void RunMenu() => Run(false);

        /// <summary>命令行入口：batchmode 可用，退出码 0=PASS / 1=FAIL</summary>
        public static void RunBatch() => Run(true);

        static void Run(bool batch)
        {
            var net = LineNetworkLoader.Load();
            var problems = LineNetworkLoader.Validate(net);
            if (problems.Count == 0)
            {
                Debug.Log($"[NetValidate] PASS：{net.lineName}，{net.stations.Count}站/{net.blocks.Count}区间/{net.timetable.Count}条交路");
                if (batch) EditorApplication.Exit(0);
            }
            else
            {
                foreach (var p in problems) Debug.LogError("[NetValidate] " + p);
                if (batch) EditorApplication.Exit(1);
            }
        }
    }
}
