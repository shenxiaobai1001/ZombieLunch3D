using System;
using UnityEngine;

namespace Game.Plant
{
    /// <summary>按植物类型平铺的可调参数（挂在 PlantManager 上）。</summary>
    [Serializable]
    public sealed class PlantTune
    {
        public PlantType Type;

        [Header("生存")]
        public float MaxHp = 10f;
        public float Radius = 0.45f;
        public float VisualScale = 1f;

        [Header("移动（仅站立可跟随）")]
        [Tooltip("默认略快于玩家 MoveSpeed(18)")]
        public float MoveSpeed = 20f;
        public float FollowStopDistance = 1.6f;

        [Header("射击（豌豆/寒冰）")]
        [Tooltip("坐地攻击间隔（秒），越小越快")]
        public float SitAttackCooldown = 0.55f;
        [Tooltip("站立攻速 = 坐地的 2/3 → 间隔 = 坐地间隔 / (2/3)")]
        public float AttackRange = 18f;
        public float BulletSpeed = 14f;
        public float BulletDamage = 1f;
        public float BulletLifetime = 2.5f;
        public float BulletHitRadius = 0.55f;
        [Tooltip("子弹世界缩放（Shoot 原图约 30px，植物约 600px，默认放大到可见）")]
        public float BulletVisualScale = 8f;
        [Tooltip("攻击动画开始后多少秒吐豆（真实时间）")]
        public float ShootEventTime = 0.25f;

        [Header("爆炸（樱桃 / 辣椒）")]
        public float BoomDamage = 5f;
        public float CherryRadius = 3.2f;
        [Tooltip("辣椒横竖条带半宽")]
        public float PapperHalfWidth = 0.85f;
        [Tooltip("辣椒条带半长")]
        public float PapperHalfLength = 12f;
        [Tooltip("已废弃：特效改在植物自身动画播完后再生成。保留字段仅兼容旧场景序列化。")]
        public int BoomFxFrame = 0;
        [Tooltip("已废弃：特效改在植物自身动画播完后再生成。")]
        public float BoomEventTime = 0.25f;
        [Tooltip("辣椒横排/竖列特效个数 N")]
        public int PapperFxCount = 7;
        [Tooltip("辣椒相邻特效间距；≤0 时按半长自动均分")]
        public float PapperFxSpacing = 0f;
        [Tooltip("每个辣椒特效造成伤害的半径")]
        public float PapperFxHitRadius = 1.1f;
        [Tooltip("樱桃爆炸特效缩放（Effect/Cherry 约 8 世界单位）")]
        public float CherryFxScale = 1.35f;
        [Tooltip("辣椒火焰特效缩放")]
        public float PapperFxScale = 1.1f;
        [Tooltip("爆炸特效帧率")]
        public float BoomFxAnimFps = 16f;

        [Header("坚果嘲讽")]
        public float TauntRadius = 7f;

        [Header("花费（阳光）")]
        [Tooltip("种植消耗的阳光，经典 PvZ 数值")]
        public int SunCost = 100;

        [Header("太阳花产阳光")]
        public float HealRadius = 4.5f;
        public float HealAmount = 2f;
        [Tooltip("产阳光间隔（秒）")]
        public float HealInterval = 2.5f;
        [Tooltip("每次掉落增加的阳光")]
        public int SunProduceAmount = 25;

        [Header("土堆（坐下时相对植物的偏移）")]
        [Tooltip("土堆世界坐标 = 植物位置 + SoilOffset；默认 (0,1)")]
        public Vector2 SoilOffset = new Vector2(0f, 1f);

        [Header("动画帧率")]
        public float IdleAnimFps = 10f;
        public float MoveAnimFps = 12f;
        public float AttackAnimFps = 14f;
        public float AppearAnimFps = 12f;
        public float TriggerAnimFps = 14f;

        public static PlantTune Create(PlantType type)
        {
            var t = new PlantTune { Type = type };
            switch (type)
            {
                case PlantType.PeaShooter:
                    t.MaxHp = 12f;
                    t.MoveSpeed = 20f;
                    t.SitAttackCooldown = 0.55f;
                    t.AttackRange = 18f;
                    t.BulletDamage = 1f;
                    t.BulletVisualScale = 8f;
                    t.BulletHitRadius = 0.55f;
                    t.SunCost = 100;
                    break;
                case PlantType.IcePeaShooter:
                    t.MaxHp = 12f;
                    t.MoveSpeed = 20f;
                    t.SitAttackCooldown = 0.6f;
                    t.AttackRange = 18f;
                    t.BulletDamage = 1f;
                    t.BulletVisualScale = 8f;
                    t.BulletHitRadius = 0.55f;
                    t.SunCost = 175;
                    break;
                case PlantType.Cherry:
                    // 血量占位；实际免疫伤害，动画播完再引爆
                    t.MaxHp = 99f;
                    t.BoomDamage = 5f; // 与普通僵尸满血一致
                    t.CherryRadius = 3.2f;
                    t.CherryFxScale = 1.35f;
                    t.BoomFxAnimFps = 16f;
                    t.TriggerAnimFps = 10f;
                    t.SunCost = 150;
                    break;
                case PlantType.Papper:
                    t.MaxHp = 99f;
                    t.BoomDamage = 5f; // 正好秒杀满血普通僵尸
                    t.PapperHalfWidth = 2.5f;
                    t.PapperHalfLength = 48f;
                    t.PapperFxCount = 11;
                    t.PapperFxHitRadius = 1.1f;
                    t.PapperFxScale = 1.1f;
                    t.BoomFxAnimFps = 14f;
                    t.TriggerAnimFps = 10f;
                    t.SunCost = 125;
                    break;
                case PlantType.Nut:
                    t.MaxHp = 40f;
                    t.Radius = 0.7f;
                    t.TauntRadius = 7f;
                    t.MoveSpeed = 0f;
                    t.SunCost = 50;
                    break;
                case PlantType.SunFlower:
                    t.MaxHp = 10f;
                    t.HealRadius = 4.5f;
                    t.HealAmount = 2f;
                    t.HealInterval = 10f;
                    t.SunProduceAmount = 25;
                    t.MoveSpeed = 20f;
                    t.FollowStopDistance = 1.8f;
                    t.SunCost = 50;
                    break;
            }
            return t;
        }

        /// <summary>站立攻速为坐地的 2/3 → 冷却更长。</summary>
        public float AttackCooldownForPose(PlantPose pose)
        {
            float sit = Mathf.Max(0.05f, SitAttackCooldown);
            if (pose == PlantPose.Sit) return sit;
            return sit / (2f / 3f);
        }
    }
}
