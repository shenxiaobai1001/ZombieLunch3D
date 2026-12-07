using Game.CityMap;
using Game.Zombie;
using UnityEngine;

namespace Game.Plant
{
    /// <summary>豌豆 / 寒冰豆：朝固定方向飞行，命中僵尸后消失。</summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class PlantBullet : MonoBehaviour
    {
        public SpriteRenderer Renderer;
        public Sprite[] Frames = System.Array.Empty<Sprite>();
        public float AnimFps = 12f;
        public float Speed = 14f;
        public float Damage = 1f;
        public float Lifetime = 2.5f;
        public float HitRadius = 0.4f;
        public Vector2 Direction = Vector2.right;
        [Tooltip("精灵子物体本地 Z 旋转（寒冰豆 21°）；飞行朝向只转根节点")]
        public float SpriteTiltZ;

        Rigidbody2D _body;
        Transform _spriteTf;
        float _spawnTime;
        float _animTime;
        bool _dead;
        bool _ice;
        Vector2 _prevPos;
        int _lastAnimIdx = -1;
        bool _sortingApplied;

        void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _body.gravityScale = 0f;
            _body.freezeRotation = true;
            // 命中走逻辑扫掠，不需要 Continuous（弹幕密度下极贵）
            _body.collisionDetectionMode = CollisionDetectionMode2D.Discrete;
            _body.bodyType = RigidbodyType2D.Kinematic;
            _body.interpolation = RigidbodyInterpolation2D.None;
            EnsureSpriteChild();
        }

        void EnsureSpriteChild()
        {
            if (Renderer == null)
                Renderer = GetComponentInChildren<SpriteRenderer>();

            // 寒冰豆：精灵必须在子物体上，避免 transform.right 覆盖倾斜角
            if (_ice || Mathf.Abs(SpriteTiltZ) > 0.01f)
            {
                if (Renderer != null && Renderer.transform == transform)
                {
                    var child = new GameObject("Sprite");
                    child.transform.SetParent(transform, false);
                    var newSr = child.AddComponent<SpriteRenderer>();
                    newSr.sprite = Renderer.sprite;
                    newSr.sortingLayerID = Renderer.sortingLayerID;
                    newSr.sortingOrder = Renderer.sortingOrder;
                    newSr.color = Renderer.color;
                    var old = Renderer;
                    Renderer = newSr;
                    if (Application.isPlaying) Destroy(old);
                    else DestroyImmediate(old);
                }

                if (Renderer == null)
                {
                    var child = transform.Find("Sprite");
                    if (child == null)
                    {
                        var go = new GameObject("Sprite");
                        child = go.transform;
                        child.SetParent(transform, false);
                    }
                    Renderer = child.GetComponent<SpriteRenderer>();
                    if (Renderer == null) Renderer = child.gameObject.AddComponent<SpriteRenderer>();
                }

                _spriteTf = Renderer != null ? Renderer.transform : null;
                if (_spriteTf != null)
                {
                    _spriteTf.localPosition = Vector3.zero;
                    _spriteTf.localScale = Vector3.one;
                    float z = Mathf.Abs(SpriteTiltZ) > 0.01f ? SpriteTiltZ : 21f;
                    SpriteTiltZ = z;
                    _spriteTf.localRotation = Quaternion.Euler(0f, 0f, z);
                }
            }
            else if (Renderer == null)
            {
                Renderer = GetComponent<SpriteRenderer>();
            }
        }

        public void Launch(Vector2 direction, Sprite[] frames, float speed, float damage, float lifetime, float hitRadius, float animFps, float visualScale = 1f, bool ice = false)
        {
            Frames = frames ?? System.Array.Empty<Sprite>();
            Direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            Speed = speed;
            Damage = damage;
            Lifetime = lifetime;
            HitRadius = hitRadius;
            AnimFps = Mathf.Max(0.1f, animFps);
            _ice = ice;
            if (_ice && Mathf.Abs(SpriteTiltZ) < 0.01f)
                SpriteTiltZ = 21f;
            EnsureSpriteChild();
            float scale = visualScale > 0.01f ? visualScale : 1f;
            transform.localScale = Vector3.one * scale;
            _spawnTime = Time.time;
            _animTime = 0f;
            _dead = false;
            _lastAnimIdx = -1;
            _sortingApplied = false;
            _prevPos = transform.position;
            // 只转根节点朝向；子物体保留本地 Z 倾斜
            if (Direction.sqrMagnitude > 0.0001f)
                transform.right = Direction;
            if (_spriteTf != null && Mathf.Abs(SpriteTiltZ) > 0.01f)
                _spriteTf.localRotation = Quaternion.Euler(0f, 0f, SpriteTiltZ);
            ApplySortingOnce();
            if (_body == null) _body = GetComponent<Rigidbody2D>();
            _body.velocity = Direction * Speed;
            SampleAnim();
        }

        void OnEnable()
        {
            _dead = false;
            _spawnTime = Time.time;
            _prevPos = transform.position;
            _lastAnimIdx = -1;
            _sortingApplied = false;
        }

        void FixedUpdate()
        {
            if (_dead) return;
            Vector2 cur = transform.position;
            if (BossBallProjectile.TryHitByBulletSweep(_prevPos, cur, HitRadius))
            {
                if (PlantManager.Instance != null)
                    PlantManager.Instance.PlayPeaHitSfx(_ice);
                Despawn();
                return;
            }
            if (ZombieManager.Instance != null)
            {
                if (ZombieManager.Instance.TryHitBulletSweep(_prevPos, cur, HitRadius, Damage, Direction, _ice))
                {
                    if (PlantManager.Instance != null)
                        PlantManager.Instance.PlayPeaHitSfx(_ice);
                    Despawn();
                    return;
                }
            }
            _prevPos = cur;
        }

        void Update()
        {
            if (_dead) return;
            _animTime += Time.deltaTime;
            SampleAnim();
            if (Time.time - _spawnTime >= Lifetime)
                Despawn();
        }

        void SampleAnim()
        {
            if (Renderer == null || Frames == null || Frames.Length == 0) return;
            int n = Frames.Length;
            int idx = Mathf.Clamp(Mathf.FloorToInt((_animTime * AnimFps) % n), 0, n - 1);
            if (idx == _lastAnimIdx) return;
            _lastAnimIdx = idx;
            Renderer.sprite = Frames[idx];
        }

        void ApplySortingOnce()
        {
            if (Renderer == null || _sortingApplied) return;
            // 子弹统一高层，不做每帧 Y 排序（弹幕密度下 sorting 写入成本远高于收益）
            CityMapSorting.ApplySpriteFixed(Renderer, CityMapSorting.OrderBullet + 50);
            _sortingApplied = true;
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
