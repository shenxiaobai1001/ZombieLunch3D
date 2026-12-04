using Game.CityMap;
using UnityEngine;

namespace Game.Player2D
{
    /// <summary>
    /// 子弹/受击相关可调参数（速度、伤害、击退、流血特效等）。
    /// </summary>
    public sealed class PlayerBulletManager : MonoBehaviour
    {
        public static PlayerBulletManager Instance { get; private set; }

        [Header("预制体")]
        public GameObject BulletPrefab;
        public GameObject ShotFirePrefab;
        public GameObject Blood1Prefab;
        public GameObject Blood2Prefab;

        [Header("手枪")]
        public float PistolSpeed = 24f;
        public float PistolDamage = 1f;
        public float PistolFireInterval = 0.5f;

        [Header("霰弹")]
        public float ShotgunSpeed = 20f;
        public float ShotgunDamage = 1f;
        public float ShotgunFireInterval = 0.5f;
        [Tooltip("霰弹弹丸数，至少 2 才会看出散布")]
        public int ShotgunPelletCount = 5;
        [Tooltip("霰弹总散布角（度）")]
        public float ShotgunSpreadDegrees = 28f;

        [Header("冲锋枪")]
        public float SmgSpeed = 26f;
        public float SmgDamage = 1f;
        public float SmgFireInterval = 0.25f;

        [Header("通用子弹")]
        public float BulletLifetime = 2f;
        [Tooltip("逻辑判定半径（解决高速穿透/视觉重叠却未命中）")]
        public float BulletHitRadius = 0.85f;
        public int BulletPoolPreload = 24;
        public int ShotFirePoolPreload = 8;
        public int BloodPoolPreload = 16;

        [Header("近战")]
        public float MeleeDamage = 10f;
        public float MeleeKnockback = 8.5f;

        [Header("受击反馈")]
        public float KnockbackForce = 7.5f;
        public float KnockbackDamping = 5.5f;
        [Tooltip("受击闪白时长（秒）")]
        public float FlashDuration = 0.22f;
        public float BloodLifetime = 1.0f;
        [Tooltip("Blood 特效随机旋转（度）")]
        public float BloodRandomAngle = 360f;

        [Header("僵尸受击盒")]
        [Tooltip("相对逻辑 Radius 放大受击碰撞")]
        public float ZombieHurtRadiusScale = 2.2f;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            TryLoadDefaults();
            Preload();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static PlayerBulletManager Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("PlayerBulletManager");
            return go.AddComponent<PlayerBulletManager>();
        }

        void TryLoadDefaults()
        {
            if (BulletPrefab == null)
                BulletPrefab = TryLoad("Game/Item/Bullet") ?? TryLoad("Game/Player/Player2DBullet");
            if (ShotFirePrefab == null)
                ShotFirePrefab = TryLoad("Game/Item/ShotFire");
            if (Blood1Prefab == null)
                Blood1Prefab = TryLoad("Game/Item/Blood1");
            if (Blood2Prefab == null)
                Blood2Prefab = TryLoad("Game/Item/Blood2");
        }

        static GameObject TryLoad(string key)
        {
            try { return Loaded.Load<GameObject>(key); }
            catch { return null; }
        }

        void Preload()
        {
            if (BulletPrefab != null) SimplePool.Preload(BulletPrefab, BulletPoolPreload);
            if (ShotFirePrefab != null) SimplePool.Preload(ShotFirePrefab, ShotFirePoolPreload);
            if (Blood1Prefab != null) SimplePool.Preload(Blood1Prefab, BloodPoolPreload);
            if (Blood2Prefab != null) SimplePool.Preload(Blood2Prefab, BloodPoolPreload);
        }

        public float GetSpeed(Player2DRangedWeapon weapon)
        {
            switch (weapon)
            {
                case Player2DRangedWeapon.Shoot2: return ShotgunSpeed;
                case Player2DRangedWeapon.Shoot3: return SmgSpeed;
                default: return PistolSpeed;
            }
        }

        public float GetDamage(Player2DRangedWeapon weapon)
        {
            switch (weapon)
            {
                case Player2DRangedWeapon.Shoot2: return ShotgunDamage;
                case Player2DRangedWeapon.Shoot3: return SmgDamage;
                default: return PistolDamage;
            }
        }

        public float GetFireInterval(Player2DRangedWeapon weapon)
        {
            switch (weapon)
            {
                case Player2DRangedWeapon.Shoot2: return ShotgunFireInterval;
                case Player2DRangedWeapon.Shoot3: return SmgFireInterval;
                default: return PistolFireInterval;
            }
        }

        public void SpawnBlood(Vector3 worldPos)
        {
            var prefab = Random.value < 0.5f ? Blood1Prefab : Blood2Prefab;
            if (prefab == null) prefab = Blood1Prefab != null ? Blood1Prefab : Blood2Prefab;
            if (prefab == null) return;

            // 略抬高，避免与地面精灵同深；排序由 PooledFx 提到 Character/OrderFx
            var pos = new Vector3(worldPos.x, worldPos.y + 0.15f, worldPos.z);
            float ang = Random.Range(0f, BloodRandomAngle);
            var rot = Quaternion.Euler(0f, 0f, ang);
            var go = SimplePool.Spawn(prefab, pos, rot);
            var fx = go.GetComponent<PooledFx>();
            if (fx == null) fx = go.AddComponent<PooledFx>();
            fx.SortingOrder = CityMapSorting.OrderFx;
            fx.Play(BloodLifetime);
        }
    }
}
