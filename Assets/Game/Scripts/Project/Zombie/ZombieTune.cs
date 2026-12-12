using System;
using UnityEngine;

namespace Game.Zombie
{
    /// <summary>
    /// 单种僵尸的平铺调参：在 ZombieManager 上按类型各一份，方便改某一项。
    /// </summary>
    [Serializable]
    public class ZombieTune
    {
        [HideInInspector] public ZombieType Type;

        [Header("基础")]
        [Tooltip("血量")]
        public float MaxHp = 5f;
        [Tooltip("移动速度")]
        public float MoveSpeed = 7.2f;
        [Tooltip("索敌/追击距离")]
        public float ChaseRange = 18f;
        [Tooltip("攻击距离（中心距；冰车可 0）")]
        public float AttackRange = 0.45f;
        [Tooltip("近战伤害（Boss 吐球伤害在 Boss 技能里）")]
        public float AttackDamage = 1f;
        [Tooltip("攻击冷却（秒）")]
        public float AttackCooldown = 0.85f;
        [Tooltip("占位/碰撞半径")]
        public float Radius = 0.6f;
        [Tooltip("精灵缩放")]
        public float VisualScale = 1f;
        [Tooltip("受击击退倍率（巨人/冰车需 >1 才明显弹开）")]
        [Min(0f)] public float KnockbackScale = 1f;

        [Header("动画帧率（每秒播多少帧）")]
        [Min(0.1f)] public float IdleAnimFps = 3f;
        [Min(0.1f)] public float MoveAnimFps = 3f;
        [Min(0.1f)] public float AttackAnimFps = 3f;
        [Min(0.1f)] public float Attack2AnimFps = 3f;

        [Header("动画时间倍速")]
        [Tooltip("待机/移动 AnimTime 推进倍速")]
        [Min(0.01f)] public float MoveAnimSpeed = 1f;
        [Tooltip("攻击/攻击2 AnimTime 推进倍速（>1 更快播完）")]
        [Min(0.01f)] public float AttackAnimSpeed = 3f;

        [Header("冰车专用（其它类型可忽略）")]
        public float BodyDamageMul = 1f;
        public float DriverDamageMul = 1f;
        public bool CrushDamage;
        public float CrushDps;

        public float GetAnimFps(ZombieState state)
        {
            switch (state)
            {
                case ZombieState.Idle: return Mathf.Max(0.1f, IdleAnimFps);
                case ZombieState.Attack: return Mathf.Max(0.1f, AttackAnimFps);
                case ZombieState.Attack2: return Mathf.Max(0.1f, Attack2AnimFps);
                default: return Mathf.Max(0.1f, MoveAnimFps);
            }
        }

        public float GetAnimSpeed(ZombieState state)
        {
            if (state == ZombieState.Attack || state == ZombieState.Attack2)
                return Mathf.Max(0.01f, AttackAnimSpeed);
            return Mathf.Max(0.01f, MoveAnimSpeed);
        }

        public ZombieTypeStats ToStats()
        {
            return new ZombieTypeStats
            {
                Type = Type,
                MaxHp = MaxHp,
                MoveSpeed = MoveSpeed,
                ChaseRange = ChaseRange,
                AttackRange = AttackRange,
                AttackDamage = AttackDamage,
                AttackCooldown = AttackCooldown,
                Radius = Radius,
                VisualScale = VisualScale,
                BodyDamageMul = BodyDamageMul,
                DriverDamageMul = DriverDamageMul,
                CrushDamage = CrushDamage,
                CrushDps = CrushDps,
            };
        }

        public static ZombieTune Create(ZombieType type)
        {
            var s = ZombieTypeStats.DefaultFor(type);
            var t = new ZombieTune
            {
                Type = type,
                MaxHp = s.MaxHp,
                MoveSpeed = s.MoveSpeed,
                ChaseRange = s.ChaseRange,
                AttackRange = s.AttackRange,
                AttackDamage = s.AttackDamage,
                AttackCooldown = s.AttackCooldown,
                Radius = s.Radius,
                VisualScale = s.VisualScale,
                BodyDamageMul = s.BodyDamageMul,
                DriverDamageMul = s.DriverDamageMul,
                CrushDamage = s.CrushDamage,
                CrushDps = s.CrushDps,
                MoveAnimSpeed = 1f,
                AttackAnimSpeed = 3f,
            };

            switch (type)
            {
                case ZombieType.Giant:
                    t.IdleAnimFps = t.MoveAnimFps = t.AttackAnimFps = t.Attack2AnimFps = 1.25f;
                    t.KnockbackScale = 2.2f;
                    break;
                case ZombieType.Icecar:
                    t.KnockbackScale = 2.6f;
                    break;
                case ZombieType.Boss:
                    t.IdleAnimFps = t.MoveAnimFps = 12f;
                    t.AttackAnimFps = 12f;
                    t.Attack2AnimFps = 12f;
                    t.AttackAnimSpeed = 3f;
                    t.KnockbackScale = 0.35f;
                    break;
                default:
                    t.IdleAnimFps = t.MoveAnimFps = 3f;
                    // 普通/橄榄球等：攻击上半身比移动快一倍
                    t.AttackAnimFps = t.Attack2AnimFps = 6f;
                    t.KnockbackScale = 1f;
                    break;
            }
            return t;
        }

        public void CopyFromStats(ZombieTypeStats s)
        {
            if (s.MaxHp > 0.01f) MaxHp = s.MaxHp;
            if (s.MoveSpeed > 0.01f) MoveSpeed = s.MoveSpeed;
            if (s.ChaseRange > 0.01f) ChaseRange = s.ChaseRange;
            AttackRange = s.AttackRange;
            AttackDamage = s.AttackDamage;
            if (s.AttackCooldown > 0.01f) AttackCooldown = s.AttackCooldown;
            if (s.Radius > 0.01f) Radius = s.Radius;
            if (s.VisualScale > 0.01f) VisualScale = s.VisualScale;
            BodyDamageMul = s.BodyDamageMul;
            DriverDamageMul = s.DriverDamageMul;
            CrushDamage = s.CrushDamage;
            CrushDps = s.CrushDps;
        }
    }
}
