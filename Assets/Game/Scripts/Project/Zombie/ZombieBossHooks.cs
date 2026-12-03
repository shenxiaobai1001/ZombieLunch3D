using UnityEngine;

namespace Game.Zombie
{
    /// <summary>
    /// 挂在 Boss 预制体上：吐球/召唤的时机与挂点（八方向子节点可调）。
    /// </summary>
    public sealed class ZombieBossHooks : MonoBehaviour
    {
        [Header("吐球 Atk")]
        [Tooltip("攻击开始后多少秒吐球（真实时间，与动画倍速无关）")]
        public float AtkBallEventTime = 0.9f;
        [Tooltip("八方向吐球点根节点，子物体名与玩家 ShotPos 一致：Right/UP_Right/Up/...")]
        public Transform BallPos;

        [Header("召唤 Atk2")]
        [Tooltip("攻击开始后多少秒生成小怪（真实时间）")]
        public float Atk2EventTime = 0.7f;
        [Tooltip("召唤点根节点；可挂八方向子节点，否则用本节点位置")]
        public Transform SpawnPos;
        [Tooltip("一次召唤数量下限（含）")]
        public int SpawnCountMin = 2;
        [Tooltip("一次召唤数量上限（含）")]
        public int SpawnCountMax = 4;
        [Tooltip("召唤点相对偏移抖动")]
        public float SpawnJitter = 0.6f;

        static readonly string[] DirNames =
        {
            "Right", "UP_Right", "Up", "UP_Left", "Left", "Under_Left", "Under", "Under_Right"
        };

        public Vector3 GetBallWorldPos(int dirIndex)
        {
            var t = FindDirChild(BallPos, dirIndex);
            return t != null ? t.position : transform.position + Vector3.up * 1.2f;
        }

        public Vector3 GetSpawnWorldPos(int dirIndex)
        {
            var t = FindDirChild(SpawnPos, dirIndex);
            if (t != null) return t.position;
            if (SpawnPos != null) return SpawnPos.position;
            return transform.position + Vector3.down * 0.5f;
        }

        static Transform FindDirChild(Transform root, int dirIndex)
        {
            if (root == null) return null;
            dirIndex = ((dirIndex % 8) + 8) % 8;
            string name = DirNames[dirIndex];
            var child = root.Find(name);
            return child != null ? child : root;
        }
    }
}
