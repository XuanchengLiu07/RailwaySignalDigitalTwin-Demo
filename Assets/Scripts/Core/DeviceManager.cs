using System.Collections.Generic;
using UnityEngine;

namespace RailTwin
{
    /// <summary>
    /// 设备管理器：场景启动时自动注册全部 SignalDevice，按编号查询。
    /// </summary>
    public class DeviceManager : MonoBehaviour
    {
        public static DeviceManager Instance { get; private set; }

        readonly Dictionary<string, SignalDevice> devices = new Dictionary<string, SignalDevice>();

        void Awake()
        {
            Instance = this;
            foreach (var d in FindObjectsByType<SignalDevice>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Register(d);
        }

        public void Register(SignalDevice d)
        {
            if (d != null && !string.IsNullOrEmpty(d.deviceId))
                devices[d.deviceId] = d;
        }

        public T Get<T>(string id) where T : SignalDevice
        {
            return devices.TryGetValue(id, out var d) ? d as T : null;
        }

        public IEnumerable<SignalDevice> All => devices.Values;
    }
}
