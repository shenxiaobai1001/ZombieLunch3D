using UnityEngine;

namespace Game.Plant
{
    /// <summary>植物生成门面（弹幕 / 调试 / 关卡脚本）。</summary>
    public static class PlantSpawnApi
    {
        /// <summary>在玩家附近生成 1 株；落点自动错开，不与已有植物重叠。</summary>
        public static int SpawnNearPlayer(PlantType type, float preferRadius = -1f)
        {
            var mgr = PlantManager.Ensure();
            return mgr.SpawnNearPlayer(type, preferRadius);
        }

        public static int SpawnAt(PlantType type, Vector2 pos)
        {
            var mgr = PlantManager.Ensure();
            return mgr.SpawnAt(type, pos);
        }

        public static int ActiveCount => PlantManager.Instance != null ? PlantManager.Instance.ActiveCount : 0;
    }
}
