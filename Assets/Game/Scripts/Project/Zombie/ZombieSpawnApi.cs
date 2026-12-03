using UnityEngine;

namespace Game.Zombie
{
    /// <summary>
    /// 对外生成接口（静态门面）。可从关卡脚本 / 作弊键 / 调试面板调用。
    /// </summary>
    public static class ZombieSpawnApi
    {
        /// <summary>在玩家附近生成 count 只 type 僵尸；必要时挤开屏内旧怪。</summary>
        public static int SpawnNearPlayer(ZombieType type, int count, float preferRadius = 20f)
        {
            var mgr = ZombieManager.Ensure();
            return mgr.SpawnNearPlayer(type, count, preferRadius);
        }

        /// <summary>弹幕用：生成 1 只并返回槽位索引（失败 -1）。</summary>
        public static int SpawnOneNearPlayer(ZombieType type, float preferRadius = 20f)
        {
            var mgr = ZombieManager.Ensure();
            return mgr.SpawnOneNearPlayer(type, preferRadius);
        }

        /// <summary>在道路上散落。</summary>
        public static int ScatterOnRoads(int count, ZombieType type = ZombieType.Normal, float radius = 80f)
        {
            var mgr = ZombieManager.Ensure();
            return mgr.ScatterOnRoads(count, type, radius);
        }

        public static int ActiveCount => ZombieManager.Instance != null ? ZombieManager.Instance.ActiveCount : 0;
    }
}
