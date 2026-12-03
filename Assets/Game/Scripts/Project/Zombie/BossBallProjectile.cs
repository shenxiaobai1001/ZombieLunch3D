using Game.CityMap;
using Game.Player2D;
using UnityEngine;

namespace Game.Zombie
{
    /// <summary>Boss 冰/火球：朝初始方向滚动，撞建筑台球式反弹。</summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class BossBallProjectile : MonoBehaviour
    {
        public float Speed = 8f;
        public float Damage = 2f;
        public float Lifetime = 5f;
        public float HitRadius = 0.45f;
        public LayerMask BuildingMask = ~0;
        public Vector2 Velocity;

        Rigidbody2D _body;
        float _spawnTime;
        bool _dead;
        readonly RaycastHit2D[] _hits = new RaycastHit2D[4];

        SpriteRenderer[] _sprites;
        int[] _spriteRelOrders;

        void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _body.gravityScale = 0f;
            _body.freezeRotation = true;
            _body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            _body.interpolation = RigidbodyInterpolation2D.Interpolate;
            CacheSprites();
        }

        void CacheSprites()
        {
            _sprites = GetComponentsInChildren<SpriteRenderer>(true);
            CityMapSorting.CaptureRelativeOrders(_sprites, out _spriteRelOrders);
        }

        public void Launch(Vector2 dir, float speed, float damage, float lifetime, float hitRadius, LayerMask buildingMask)
        {
            Velocity = dir.sqrMagnitude > 0.0001f ? dir.normalized * speed : Vector2.right * speed;
            Speed = speed;
            Damage = damage;
            Lifetime = lifetime;
            HitRadius = hitRadius;
            BuildingMask = buildingMask;
            _spawnTime = Time.time;
            _dead = false;
            if (_body == null) _body = GetComponent<Rigidbody2D>();
            _body.velocity = Velocity;
            ApplySorting();
        }

        void OnEnable()
        {
            _dead = false;
            _spawnTime = Time.time;
            if (_sprites == null || _sprites.Length == 0)
                CacheSprites();
            ApplySorting();
        }

        void ApplySorting()
        {
            if (_sprites == null || _sprites.Length == 0)
                CacheSprites();
            CityMapSorting.ApplySprites(
                _sprites,
                CityMapSorting.OrderBullet,
                transform.position.y,
                _spriteRelOrders);
        }

        void FixedUpdate()
        {
            if (_dead) return;
            if (Time.time - _spawnTime >= Lifetime)
            {
                Despawn();
                return;
            }

            float dt = Time.fixedDeltaTime;
            Vector2 pos = _body.position;
            Vector2 vel = Velocity;
            float dist = vel.magnitude * dt;
            if (dist > 0.0001f)
            {
                Vector2 dir = vel.normalized;
                int n = Physics2D.CircleCastNonAlloc(pos, HitRadius * 0.9f, dir, _hits, dist + 0.02f, BuildingMask);
                for (int i = 0; i < n; i++)
                {
                    var col = _hits[i].collider;
                    if (col == null || col.isTrigger) continue;
                    if (!IsBuilding(col)) continue;

                    Vector2 normal = _hits[i].normal;
                    vel = Vector2.Reflect(vel, normal);
                    // 贴边推出，避免卡墙
                    pos = _hits[i].point + normal * (HitRadius + 0.02f);
                    Velocity = vel;
                    break;
                }
            }

            _body.velocity = Velocity;
            ApplySorting();

            Transform pt = ZombieManager.Instance != null ? ZombieManager.Instance.Player : null;
            if (pt == null)
            {
                var c = Object.FindObjectOfType<Player2DController>();
                if (c != null) pt = c.transform;
            }
            if (pt != null)
            {
                float d2 = ((Vector2)pt.position - (Vector2)transform.position).sqrMagnitude;
                float r = HitRadius + 0.45f;
                if (d2 <= r * r)
                {
                    if (Player2DStats.Instance != null)
                        Player2DStats.Instance.TakeDamage(Damage);
                    Despawn();
                }
            }
        }

        static bool IsBuilding(Collider2D col)
        {
            if (!col.TryGetComponent(out CityBlockMarker marker))
                marker = col.GetComponentInParent<CityBlockMarker>();
            return marker != null && marker.Kind == CityBlockKind.Building;
        }

        void Despawn()
        {
            if (_dead) return;
            _dead = true;
            if (_body != null) _body.velocity = Vector2.zero;
            SimplePool.Despawn(gameObject);
        }
    }
}
