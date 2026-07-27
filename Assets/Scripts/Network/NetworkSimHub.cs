using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// 路网仿真全局枢纽：持有唯一的 NetworkSimulator 实例，Update 统一推进仿真时钟。
    /// 第六板块控制室（2D 全线图）与第七板块仿真高铁模拟（3D 实体）都从这里订阅数据，
    /// 保证 2D 光点与 3D 列车逐帧同源一致。
    /// 自举挂载（RuntimeInitializeOnLoadMethod），场景零改动。
    /// </summary>
    public class NetworkSimHub : MonoBehaviour
    {
        public static NetworkSimHub Instance { get; private set; }

        /// <summary>全局唯一路网模拟器（数据加载失败时为 null）</summary>
        public NetworkSimulator Sim { get; private set; }

        /// <summary>数据是否就绪</summary>
        public bool Ready => Sim != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoSpawn()
        {
            if (Instance == null)
                new GameObject("NetworkSimHub").AddComponent<NetworkSimHub>();
        }

        void Awake()
        {
            Instance = this;
            try
            {
                Sim = new NetworkSimulator(LineNetworkLoader.Load());
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[路网仿真] 数据加载失败：" + e.Message);
            }
        }

        void Update()
        {
            // 仿真时钟常走：任何时刻打开全线图/第七板块，列车都在正常周转
            Sim?.Tick(Time.deltaTime);
        }
    }
}
