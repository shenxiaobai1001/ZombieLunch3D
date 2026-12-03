using UnityEngine;

namespace Game.Zombie
{
    /// <summary>
    /// 旧版 F1~F5 刷怪已废弃；刷怪请走弹幕 BarrageController → GameBarrageBridge。
    /// 保留空组件以免场景里已挂载时报 Missing Script。
    /// </summary>
    public sealed class ZombieDebugHotkeys : MonoBehaviour
    {
        void Awake()
        {
            enabled = false;
        }
    }
}
