using System.Collections.Generic;
using DG.Tweening;
using Game.CityMap;
using Game.Plant;
using Game.Player2D;
using UnityEngine;

namespace Game.Zombie
{
    /// <summary>
    /// Boss 冰/火球：朝发射方向直线前进；撞建筑消失；碰玩家受伤；碰植物直接杀死。
    /// 可被豌豆 / 玩家子弹打掉。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class BossBallProjectile : MonoBehaviour
    {
        public float Speed = 8f;
        public float Damage = 2f;
        public float Lifetime = 5f;
        public float HitRadius = 0.45f;
        public LayerMask BuildingMask = ~0;
        public Vector2 Velocity;
        public float AppearScaleDuration = 1f;
        public bool IsFire;
        public GameObject HitFxPrefab;
        public float HitFxScale = 1f;
        public float HitFxAnimFps = 16f;
        [Tooltip("消失/爆炸音效；默认火爆辣椒 jalapeno")]
        public string HitSfx = "Game/Plant/jalapeno";

        static readonly List<BossBallProjectile> Active = new List<BossBallProjectile>(16);

        Rigidbody2D _body;
        float _spawnTime;
        bool _dead;
        bool _registered;
        Transform _flipRoot;
        Transform _fireRoot;
        Vector3 _flipBaseScale = Vector3.one;
        Tween _scaleTween;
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
            ResolveFlipRoot();
        }

        void CacheSprites()
        {
            _sprites = GetComponentsInChildren<SpriteRenderer>(true);
            CityMapSorting.CaptureRelativeOrders(_sprites, out _spriteRelOrders);
        }

        void ResolveFlipRoot()
        {
            _fireRoot = transform.Find("fire");
            // Fire: 用 fire 对齐朝向；Ice: 翻唯一子物体
            if (_fireRoot != null)
                _flipRoot = _fireRoot;
            else if (transform.childCount > 0)
                _flipRoot = transform.GetChild(0);
            else
                _flipRoot = transform;

            _flipBaseScale = _flipRoot.localScale;
            if (Mathf.Abs(_flipBaseScale.x) < 0.001f) _flipBaseScale.x = 1f;
            _flipBaseScale.x = Mathf.Abs(_flipBaseScale.x);
        }

        public void Launch(
            Vector2 dir,
            float speed,
            float damage,
            float lifetime,
            float hitRadius,
            LayerMask buildingMask,
            bool isFire = false,
            GameObject hitFxPrefab = null,
            float hitFxScale = 1f,
            float hitFxAnimFps = 16f,
            string hitSfx = null)
        {
            if (_flipRoot == null) ResolveFlipRoot();

            Velocity = dir.sqrMagnitude > 0.0001f ? dir.normalized * speed : Vector2.right * speed;
            Speed = speed;
            Damage = damage;
            Lifetime = lifetime;
            HitRadius = hitRadius;
            BuildingMask = buildingMask;
            IsFire = isFire;
            HitFxPrefab = hitFxPrefab;
            HitFxScale = hitFxScale > 0.01f ? hitFxScale : 1f;
            HitFxAnimFps = hitFxAnimFps > 0.01f ? hitFxAnimFps : 16f;
            if (!string.IsNullOrEmpty(hitSfx))
                HitSfx = hitSfx;
            _spawnTime = Time.time;
            _dead = false;

            if (_body == null) _body = GetComponent<Rigidbody2D>();
            _body.velocity = Velocity;

            ApplyFacing();
            PlayAppearScale();
            ApplySorting();
            RegisterActive();
        }

        void PlayAppearScale()
        {
            _scaleTween?.Kill();
            transform.localScale = Vector3.one * 0.1f;
            _scaleTween = transform.DOScale(1f, Mathf.Max(0.01f, AppearScaleDuration))
                .SetEase(Ease.OutBack)
                .SetUpdate(UpdateType.Normal, false);
        }

        void ApplyFacing()
        {
            if (_flipRoot == null) return;

            // 火球：美术默认朝左（-X）。让 local -X 对准飞行方向 → 角度 = Atan2 + 180
            // 子物体 FireBall 在 fire 本地 x 负向，转 fire 根即可带着火尖走
            if (_fireRoot != null && IsFire)
            {
                var s = _flipBaseScale;
                s.x = Mathf.Abs(s.x);
                _fireRoot.localScale = s;

                Vector2 dir = Velocity.sqrMagnitude > 0.0001f ? Velocity.normalized : Vector2.left;
                // 反过来：直接用 Atan2（让 +X 对准速度）。此前 +180 会把尖端拧到飞行反方向
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                _fireRoot.localRotation = Quaternion.Euler(0f, 0f, angle);
                return;
            }

            // 冰球等：左右翻转
            float sign = Velocity.x < -0.001f ? -1f : 1f;
            var scale = _flipBaseScale;
            scale.x = Mathf.Abs(scale.x) * sign;
            _flipRoot.localScale = scale;
        }

        void OnEnable()
        {
            _dead = false;
            _spawnTime = Time.time;
            if (_sprites == null || _sprites.Length == 0)
                CacheSprites();
            ApplySorting();
            RegisterActive();
        }

        void OnDisable()
        {
            UnregisterActive();
            _scaleTween?.Kill();
            _scaleTween = null;
        }

        void RegisterActive()
        {
            if (_registered) return;
            Active.Add(this);
            _registered = true;
        }

        void UnregisterActive()
        {
            if (!_registered) return;
            Active.Remove(this);
            _registered = false;
        }

        /// <summary>豌豆/玩家子弹扫掠：命中则打掉球并返回 true（子弹应消失）。</summary>
        public static bool TryHitByBulletSweep(Vector2 from, Vector2 to, float bulletRadius)
        {
            if (Active.Count == 0) return false;

            float bestAlong = float.MaxValue;
            BossBallProjectile best = null;
            for (int i = 0; i < Active.Count; i++)
            {
                var ball = Active[i];
                if (ball == null || ball._dead) continue;
                Vector2 pos = ball._body != null ? ball._body.position : (Vector2)ball.transform.position;
                float r = Mathf.Max(0.2f, ball.HitRadius) + Mathf.Max(0.05f, bulletRadius);
                if (DistancePointToSegment(pos, from, to) > r) continue;

                float along = ProjectAlongSegment(pos, from, to);
                if (along < -0.05f || along > 1.05f) continue;
                along = Mathf.Clamp01(along);
                if (along >= bestAlong) continue;
                bestAlong = along;
                best = ball;
            }

            if (best == null) return false;
            best.DestroyByBullet();
            return true;
        }

        /// <summary>物理触发命中（玩家子弹 Collider）。</summary>
        public void DestroyByBullet()
        {
            Despawn();
        }

        static float DistancePointToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;
            if (len2 < 1e-8f) return (p - a).magnitude;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
            return (p - (a + ab * t)).magnitude;
        }

        static float ProjectAlongSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;
            if (len2 < 1e-8f) return 0f;
            return Vector2.Dot(p - a, ab) / len2;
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

            // 直线前进；撞到建筑障碍 → 消失
            if (dist > 0.0001f)
            {
                Vector2 dir = vel.normalized;
                int n = Physics2D.CircleCastNonAlloc(pos, HitRadius * 0.9f, dir, _hits, dist + 0.02f, BuildingMask);
                for (int i = 0; i < n; i++)
                {
                    var col = _hits[i].collider;
                    if (col == null || col.isTrigger) continue;
                    if (!IsObstacle(col)) continue;
                    Despawn();
                    return;
                }
            }

            _body.velocity = Velocity;
            ApplyFacing();
            ApplySorting();

            // 碰植物：球半径 + 植物占位半径（KillPlantsInRadius 内叠加），重叠即杀
            if (PlantManager.Instance != null)
                PlantManager.Instance.KillPlantsInRadius(pos, Mathf.Max(0.75f, HitRadius));

            // 碰玩家
            Transform pt = ZombieManager.Instance != null ? ZombieManager.Instance.Player : null;
            if (pt == null)
            {
                var c = Object.FindObjectOfType<Player2DController>();
                if (c != null) pt = c.transform;
            }
            if (pt != null)
            {
                float d2 = ((Vector2)pt.position - pos).sqrMagnitude;
                float r = HitRadius + 0.45f;
                if (d2 <= r * r)
                {
                    if (Player2DStats.Instance != null)
                        Player2DStats.Instance.TakeDamage(Damage);
                    Despawn();
                }
            }
        }

        static bool IsObstacle(Collider2D col)
        {
            if (!col.TryGetComponent(out CityBlockMarker marker))
                marker = col.GetComponentInParent<CityBlockMarker>();
            if (marker != null && marker.Kind == CityBlockKind.Building)
                return true;

            // 停放车辆也算障碍
            var car = col.GetComponentInParent<Car.CarVehicle>();
            return car != null && !car.IsOccupied && !col.isTrigger && col.enabled;
        }

        void Despawn()
        {
            if (_dead) return;
            _dead = true;
            _scaleTween?.Kill();
            _scaleTween = null;
            if (_body != null) _body.velocity = Vector2.zero;
            PlayHitSfx();
            SpawnHitFx();
            SimplePool.Despawn(gameObject);
        }

        void PlayHitSfx()
        {
            if (string.IsNullOrEmpty(HitSfx)) return;
            Sound.PlaySound(HitSfx, show_warn_log: false);
        }

        void SpawnHitFx()
        {
            if (HitFxPrefab == null) return;
            Vector2 pos = _body != null ? _body.position : (Vector2)transform.position;
            var go = SimplePool.Spawn(HitFxPrefab, new Vector3(pos.x, pos.y, 0f), Quaternion.identity);
            if (go == null) return;
            var fx = go.GetComponent<BossBallHitFx>();
            if (fx == null) fx = go.AddComponent<BossBallHitFx>();
            fx.Play(pos, null, HitFxAnimFps, HitFxScale);
        }
    }
}
