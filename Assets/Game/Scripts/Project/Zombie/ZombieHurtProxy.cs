using UnityEngine;

namespace Game.Zombie
{
    /// <summary>挂在子碰撞体上，把子弹/近战命中转发到 ZombieAgent。</summary>
    public sealed class ZombieHurtProxy : MonoBehaviour
    {
        public ZombieAgent Owner;
        public ZombieHitPart Part = ZombieHitPart.Default;

        public void ApplyBullet(float damage, Vector2 hitPoint, Vector2 knockDir)
        {
            if (Owner != null)
                Owner.ReceiveHit(damage, hitPoint, knockDir, Part);
        }
    }
}
