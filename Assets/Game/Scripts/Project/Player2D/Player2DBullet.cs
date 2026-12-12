using Game.BarrageFunc;
using Game.CityMap;
using Game.Zombie;
using UnityEngine;

namespace Game.Player2D
{
    /// <summary>玩家子弹：本地 +X 为朝向；逻辑半径命中 + 物理触发双保险。</summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class Player2DBullet : MonoBehaviour
    {
        public float Speed = 22f;
        public float Damage = 1f;
        public float Lifetime = 2f;
        public float HitRadius = 0.85f;
        public Vector2 Direction = Vector2.right;

        Rigidbody2D _body;
        SpriteRenderer[] _sprites;
        float _spawnTime;
        bool _dead;
        Vector2 _prevPos;
        bool _sortingApplied;

        void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _body.gravityScale = 0f;
            _body.collisionDetectionMode = CollisionDetectionMode2D.Discrete;
            _body.interpolation = RigidbodyInterpolation2D.None;
            _body.freezeRotation = true;
            _sprites = GetComponentsInChildren<SpriteRenderer>(true);

            var sr = GetComponent<SpriteRenderer>();
            if (sr != null && sr.sprite == null)
                sr.sprite = CreateFallbackSprite();
        }

        public void Launch(Vector2 direction, float speed, float damage = -1f, float lifetime = -1f, float hitRadius = -1f)
        {
            Direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            Speed = speed;
            var cfg = PlayerBulletManager.Instance;
            Damage = damage > 0f ? damage : (cfg != null ? cfg.PistolDamage : 1f);
            Lifetime = lifetime > 0f ? lifetime : (cfg != null ? cfg.BulletLifetime : 2f);
            HitRadius = hitRadius > 0f ? hitRadius : (cfg != null ? cfg.BulletHitRadius : 0.85f);

            _spawnTime = Time.time;
            _dead = false;
            _sortingApplied = false;
            _prevPos = transform.position;

            transform.rotation = Player2DCombat.FacingToRotation(Direction);
            ApplyBulletSortingOnce();

            if (_body == null) _body = GetComponent<Rigidbody2D>();
            _body.velocity = Direction * Speed;
        }

        void OnEnable()
        {
            _dead = false;
            _spawnTime = Time.time;
            _prevPos = transform.position;
            _sortingApplied = false;
            ApplyBulletSortingOnce();
        }

        void ApplyBulletSortingOnce()
        {
            if (_sortingApplied) return;
            if (_sprites == null || _sprites.Length == 0)
                _sprites = GetComponentsInChildren<SpriteRenderer>(true);
            int order = CityMapSorting.OrderBullet + 50;
            for (int i = 0; i < _sprites.Length; i++)
                CityMapSorting.ApplySpriteFixed(_sprites[i], order);
            _sortingApplied = true;
        }

        void FixedUpdate()
        {
            if (_dead) return;

            Vector2 cur = transform.position;
            // 先打 Boss 冰/火球，再打僵尸（扫掠防高速漏检）
            if (BossBallProjectile.TryHitByBulletSweep(_prevPos, cur, HitRadius))
            {
                Despawn();
                return;
            }
            if (BjStealZombie.TryHitBulletSweep(_prevPos, cur, HitRadius, Damage))
            {
                Despawn();
                return;
            }
            if (ZombieManager.Instance != null)
            {
                if (ZombieManager.Instance.TryHitBulletSweep(_prevPos, cur, HitRadius, Damage, Direction))
                {
                    Despawn();
                    return;
                }
            }
            _prevPos = cur;
        }

        void Update()
        {
            if (_dead) return;
            if (Time.time - _spawnTime >= Lifetime)
                Despawn();
        }

        void OnTriggerEnter2D(Collider2D other) => TryHit(other);
        void OnCollisionEnter2D(Collision2D collision) => TryHit(collision.collider);

        void TryHit(Collider2D other)
        {
            if (_dead || other == null) return;
            if (other.CompareTag("Player")) return;

            var ball = other.GetComponent<BossBallProjectile>();
            if (ball == null)
                ball = other.GetComponentInParent<BossBallProjectile>();
            if (ball != null)
            {
                ball.DestroyByBullet();
                Despawn();
                return;
            }

            var bjProxy = other.GetComponent<BjStealHurtProxy>();
            if (bjProxy == null)
                bjProxy = other.GetComponentInParent<BjStealHurtProxy>();
            if (bjProxy != null)
            {
                bjProxy.ApplyBullet(Damage, transform.position, Direction);
                Despawn();
                return;
            }

            var proxy = other.GetComponent<ZombieHurtProxy>();
            if (proxy == null)
                proxy = other.GetComponentInParent<ZombieHurtProxy>();
            if (proxy != null)
            {
                proxy.ApplyBullet(Damage, transform.position, Direction);
                Despawn();
                return;
            }

            var marker = other.GetComponent<CityBlockMarker>();
            if (marker == null)
                marker = other.GetComponentInParent<CityBlockMarker>();

            if (marker != null && marker.Kind == CityBlockKind.Building)
                Despawn();
        }

        void Despawn()
        {
            if (_dead) return;
            _dead = true;
            if (_body != null) _body.velocity = Vector2.zero;
            SimplePool.Despawn(gameObject);
        }

        static Sprite _fallback;

        static Sprite CreateFallbackSprite()
        {
            if (_fallback != null) return _fallback;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            var pixels = new Color32[16];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(255, 220, 64, 255);
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            _fallback = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            _fallback.name = "Player2DBulletFallback";
            return _fallback;
        }
    }
}
