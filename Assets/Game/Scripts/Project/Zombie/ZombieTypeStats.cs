using System;
using UnityEngine;

namespace Game.Zombie
{
    /// <summary>攻击距离条目：在 ZombieManager 的 AttackRanges 列表里按类型改。</summary>
    [Serializable]
    public struct ZombieAttackRangeEntry
    {
        public ZombieType Type;
        [Tooltip("与玩家中心距（世界单位）；越小越贴身才出手。冰车可填 0（用碾压接触）")]
        [Min(0f)]
        public float Range;
    }

    /// <summary>动画帧率：在 ZombieManager.AnimFpsByType 按类型改。</summary>
    [Serializable]
    public struct ZombieAnimFpsEntry
    {
        public ZombieType Type;
        [Tooltip("序列帧每秒播放帧数")]
        [Min(0.1f)]
        public float AnimFps;
    }

    [Serializable]
    public struct ZombieTypeStats
    {
        public ZombieType Type;
        [Tooltip("默认部位血量；普通僵尸 5 = 五枪倒下")]
        public float MaxHp;
        public float MoveSpeed;
        public float ChaseRange;
        [Tooltip("已改到 ZombieManager.AttackRanges；此处仅作缺省回退")]
        [HideInInspector]
        public float AttackRange;
        public float AttackDamage;
        public float AttackCooldown;
        public float Radius;
        [Tooltip("运行时精灵缩放（相对预制体）；各类型可单独调")]
        public float VisualScale;
        [Tooltip("冰车：打车身伤害倍率")]
        public float BodyDamageMul;
        [Tooltip("冰车：打驾驶员伤害倍率")]
        public float DriverDamageMul;
        public bool CrushDamage;
        public float CrushDps;

        public static ZombieTypeStats DefaultFor(ZombieType type)
        {
            switch (type)
            {
                case ZombieType.Allstar:
                    return new ZombieTypeStats
                    {
                        Type = type, MaxHp = 18f, MoveSpeed = 15f, ChaseRange = 22f,
                        AttackRange = 0.55f, AttackDamage = 2f, AttackCooldown = 0.7f,
                        Radius = 0.7f, VisualScale = 1f, BodyDamageMul = 1f, DriverDamageMul = 1f
                    };
                case ZombieType.Ball:
                    return new ZombieTypeStats
                    {
                        Type = type, MaxHp = 5f, MoveSpeed = 10f, ChaseRange = 20f,
                        AttackRange = 0.5f, AttackDamage = 1f, AttackCooldown = 0.8f,
                        Radius = 0.65f, VisualScale = 1f, BodyDamageMul = 1f, DriverDamageMul = 1f
                    };
                case ZombieType.Giant:
                    return new ZombieTypeStats
                    {
                        Type = type, MaxHp = 50f, MoveSpeed = 4.4f, ChaseRange = 18f,
                        AttackRange = 0.85f, AttackDamage = 4f, AttackCooldown = 1.2f,
                        Radius = 1.35f, VisualScale = 1f, BodyDamageMul = 1f, DriverDamageMul = 1f
                    };
                case ZombieType.Icecar:
                    return new ZombieTypeStats
                    {
                        Type = type, MaxHp = 28f, MoveSpeed = 12f, ChaseRange = 24f,
                        AttackRange = 0f, AttackDamage = 0f, AttackCooldown = 0f,
                        Radius = 1.4f, VisualScale = 1f, BodyDamageMul = 0.25f, DriverDamageMul = 1.5f,
                        CrushDamage = true, CrushDps = 8f
                    };
                case ZombieType.Boss:
                    return new ZombieTypeStats
                    {
                        Type = type, MaxHp = 200f, MoveSpeed = 3.2f, ChaseRange = 36f,
                        AttackRange = 10f, AttackDamage = 0f, AttackCooldown = 3.2f,
                        Radius = 1.8f, VisualScale = 1f, BodyDamageMul = 1f, DriverDamageMul = 1f
                    };
                default:
                    return new ZombieTypeStats
                    {
                        Type = ZombieType.Normal, MaxHp = 5f, MoveSpeed = 7.2f, ChaseRange = 18f,
                        AttackRange = 0.45f, AttackDamage = 1f, AttackCooldown = 0.85f,
                        Radius = 0.6f, VisualScale = 1f, BodyDamageMul = 1f, DriverDamageMul = 1f
                    };
            }
        }

        public static ZombieAttackRangeEntry[] DefaultAttackRanges()
        {
            return new[]
            {
                new ZombieAttackRangeEntry { Type = ZombieType.Normal, Range = 0.45f },
                new ZombieAttackRangeEntry { Type = ZombieType.Allstar, Range = 0.55f },
                new ZombieAttackRangeEntry { Type = ZombieType.Ball, Range = 0.5f },
                new ZombieAttackRangeEntry { Type = ZombieType.Giant, Range = 0.85f },
                new ZombieAttackRangeEntry { Type = ZombieType.Icecar, Range = 0f },
                new ZombieAttackRangeEntry { Type = ZombieType.Boss, Range = 10f },
            };
        }

        public static ZombieAnimFpsEntry[] DefaultAnimFps()
        {
            return new[]
            {
                new ZombieAnimFpsEntry { Type = ZombieType.Normal, AnimFps = 3f },
                new ZombieAnimFpsEntry { Type = ZombieType.Allstar, AnimFps = 3f },
                new ZombieAnimFpsEntry { Type = ZombieType.Ball, AnimFps = 3f },
                new ZombieAnimFpsEntry { Type = ZombieType.Giant, AnimFps = 1.25f },
                new ZombieAnimFpsEntry { Type = ZombieType.Icecar, AnimFps = 3f },
                new ZombieAnimFpsEntry { Type = ZombieType.Boss, AnimFps = 12f },
            };
        }
    }
}
