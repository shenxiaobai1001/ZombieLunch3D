using Game.CityMap;
using Game.Common;
using Game.Player2D;
using UnityEngine;

namespace Game.Zombie
{
    /// <summary>
    /// 池化僵尸表现体。逻辑由 ZombieManager 驱动；本组件只持有渲染/碰撞引用。
    /// </summary>
    public sealed class ZombieAgent : MonoBehaviour
    {
        public ZombieAnimSet AnimSet;
        public SpriteRenderer BodyRenderer;
        public SpriteRenderer LegRenderer;
        public CircleCollider2D HurtCollider;
        public ZombieHurtProxy BodyProxy;
        public ZombieHurtProxy DriverProxy;
        public FanBadge FanBadge;

        [HideInInspector] public int Index = -1;
        [HideInInspector] public bool Alive;

        // 常态略压暗，闪白才明显
        static readonly Color NormalTint = new Color(0.72f, 0.72f, 0.72f, 1f);
        static readonly Color IceTint = new Color(0.25f, 0.55f, 1f, 1f);
        static readonly Color FlashTint = new Color(1f, 1f, 1f, 1f);
        static readonly Color ExplosionBlack = Color.black;

        bool _culled;
        bool _explosionDeath;
        bool _iced;
        SpriteAnimShadow _shadow;
        SimContactRing _contactRing;

        public ZombieType Type => AnimSet != null ? AnimSet.Type : ZombieType.Normal;

        void Awake()
        {
            ResolveRefs();
            EnsureShadow();
        }

        public void ResolveRefs()
        {
            if (AnimSet == null) AnimSet = GetComponent<ZombieAnimSet>();
            if (BodyRenderer == null)
            {
                var t = transform.Find("Body");
                if (t != null) BodyRenderer = t.GetComponent<SpriteRenderer>();
            }
            if (LegRenderer == null)
            {
                var t = transform.Find("Leg");
                if (t != null) LegRenderer = t.GetComponent<SpriteRenderer>();
            }
            if (HurtCollider == null)
                HurtCollider = GetComponent<CircleCollider2D>();

            if (BodyProxy == null)
            {
                BodyProxy = GetComponent<ZombieHurtProxy>();
                if (BodyProxy == null) BodyProxy = gameObject.AddComponent<ZombieHurtProxy>();
            }
            BodyProxy.Owner = this;
            BodyProxy.Part = Type == ZombieType.Icecar ? ZombieHitPart.IcecarBody : ZombieHitPart.Default;

            var driver = transform.Find("DriverHurt");
            if (driver != null)
            {
                DriverProxy = driver.GetComponent<ZombieHurtProxy>();
                if (DriverProxy == null) DriverProxy = driver.gameObject.AddComponent<ZombieHurtProxy>();
                DriverProxy.Owner = this;
                DriverProxy.Part = ZombieHitPart.IcecarDriver;
            }

            if (BodyRenderer != null)
            {
                CityMapSorting.ApplySprite(BodyRenderer, CityMapSorting.OrderZombie, transform.position.y);
                BodyRenderer.color = NormalTint;
            }
            if (LegRenderer != null)
            {
                CityMapSorting.ApplySprite(LegRenderer, CityMapSorting.OrderZombie, transform.position.y, -1);
                LegRenderer.color = NormalTint;
            }
        }

        public void Bind(int index)
        {
            Index = index;
            Alive = true;
            _culled = false;
            _iced = false;
            gameObject.SetActive(true);
            ResetExplosionDeathVisual();
            SetFlash(false);
            EnsureShadow();
            SetCulled(false);
        }

        void EnsureShadow()
        {
            var sources = new System.Collections.Generic.List<SpriteRenderer>(2);
            if (BodyRenderer != null) sources.Add(BodyRenderer);
            if (LegRenderer != null) sources.Add(LegRenderer);
            _shadow = SpriteAnimShadow.EnsureOn(transform, sources.ToArray());
            if (_shadow != null) _shadow.SetVisible(!_culled && Alive);
        }

        public void SetContactDebug(float radius, bool visible)
        {
            if (!visible)
            {
                if (_contactRing != null) _contactRing.SetVisible(false);
                return;
            }
            _contactRing = SimContactRing.EnsureOn(transform, new Color(1f, 0.35f, 0.2f, 0.3f), radius);
        }

        public void SetIced(bool iced)
        {
            if (_iced == iced) return;
            _iced = iced;
            if (!_explosionDeath)
                SetFlash(false);
        }

        public void Unbind()
        {
            Alive = false;
            Index = -1;
            ResetExplosionDeathVisual();
            SetFlash(false);
            SetCulled(false);
            ReleaseFanBadge();
            SimplePool.Despawn(gameObject);
        }

        /// <summary>爆炸致死：停受击，准备渐黑（动作由 Manager 停）。</summary>
        public void BeginExplosionDeath()
        {
            _explosionDeath = true;
            Alive = false;
            SetFlash(false);
            if (HurtCollider != null) HurtCollider.enabled = false;
            if (DriverProxy != null)
            {
                var col = DriverProxy.GetComponent<Collider2D>();
                if (col != null) col.enabled = false;
            }
            if (FanBadge != null) FanBadge.SetVisible(false);
            SetExplosionFade(0f);
        }

        /// <summary>t01=0 常态色 → 1 纯黑。</summary>
        public void SetExplosionFade(float t01)
        {
            t01 = Mathf.Clamp01(t01);
            var c = t01 >= 0.999f ? ExplosionBlack : Color.Lerp(NormalTint, ExplosionBlack, t01);
            if (BodyRenderer != null)
            {
                BodyRenderer.enabled = true;
                BodyRenderer.color = c;
            }
            if (LegRenderer != null && AnimSet != null && AnimSet.HasLegs)
            {
                LegRenderer.enabled = true;
                LegRenderer.color = c;
            }
        }

        void ResetExplosionDeathVisual()
        {
            _explosionDeath = false;
            if (BodyRenderer != null)
                BodyRenderer.color = NormalTint;
            if (LegRenderer != null)
                LegRenderer.color = NormalTint;
        }

        /// <summary>挂载观众牌预制体（仅弹幕召唤）。</summary>
        public void AttachFanBadge(GameObject prefab, Vector3 localOffset, Font font, string displayName, Sprite avatar)
        {
            if (FanBadge == null)
            {
                if (prefab == null) return;
                var go = SimplePool.Spawn(prefab, transform.position, Quaternion.identity);
                FanBadge = go.GetComponent<FanBadge>();
                if (FanBadge == null) FanBadge = go.AddComponent<FanBadge>();
            }
            FanBadge.AttachTo(transform, localOffset);
            if (font != null) FanBadge.Font = font;
            FanBadge.ApplyFont();
            FanBadge.SetFan(displayName, avatar);
            FanBadge.SetVisible(true);
        }

        public void ReleaseFanBadge()
        {
            if (FanBadge == null) return;
            FanBadge.DetachAndDespawn();
            FanBadge = null;
        }

        public void SyncFanBadgeVisible(bool onScreen)
        {
            if (FanBadge != null)
                FanBadge.SetVisible(onScreen && Alive && !_culled);
        }

        /// <summary>当前是否因屏外被裁掉（不渲染）。</summary>
        public bool IsCulled => _culled;

        /// <summary>屏外裁剪：关闭渲染与受击碰撞，避免海量精灵/Trigger 拖垮性能。</summary>
        public void SetCulled(bool culled)
        {
            if (_explosionDeath && culled) return;
            if (_culled == culled) return;
            _culled = culled;
            if (BodyRenderer != null)
                BodyRenderer.enabled = !culled;
            if (LegRenderer != null)
            {
                if (culled)
                    LegRenderer.enabled = false;
                else if (AnimSet != null && AnimSet.HasLegs)
                    LegRenderer.enabled = true;
            }
            if (HurtCollider != null)
                HurtCollider.enabled = !culled;
            if (DriverProxy != null)
            {
                var col = DriverProxy.GetComponent<Collider2D>();
                if (col != null) col.enabled = !culled;
            }
            if (_shadow != null)
                _shadow.SetVisible(!culled && Alive);
            SyncFanBadgeVisible(!culled);
        }

        public void ReceiveHit(float damage, Vector2 hitPoint, Vector2 knockDir, ZombieHitPart part = ZombieHitPart.Default)
        {
            if (_explosionDeath || !Alive || Index < 0) return;
            if (ZombieManager.Instance != null)
                ZombieManager.Instance.ApplyDamage(Index, damage, part, hitPoint, knockDir);
        }

        /// <summary>兼容旧调用。</summary>
        public void ReceiveBulletHit(float damage, Vector2 hitPoint, ZombieHitPart part = ZombieHitPart.Default)
        {
            ReceiveHit(damage, hitPoint, Vector2.zero, part);
        }

        public void SetFlash(bool on)
        {
            if (_explosionDeath) return;
            var baseTint = _iced ? IceTint : NormalTint;
            var c = on ? FlashTint : baseTint;
            if (BodyRenderer != null) BodyRenderer.color = c;
            if (LegRenderer != null && LegRenderer.enabled) LegRenderer.color = c;
        }

        public void ApplyHurtRadius(float radius)
        {
            if (HurtCollider != null)
                HurtCollider.radius = Mathf.Max(0.2f, radius);
        }

        public void ApplyVisual(ZombieState state, int dir, float animTime, float worldY, bool flashing, float fpsOverride = -1f)
        {
            if (AnimSet == null) return;
            // 爆炸渐黑期间不换帧、不闪白，避免冲掉纯黑
            if (_explosionDeath) return;
            float fps = fpsOverride > 0.01f ? fpsOverride : Mathf.Max(1f, AnimSet.AnimFps);
            float t = animTime * fps;

            SetFlash(flashing);

            if (BodyRenderer != null)
            {
                var sp = AnimSet.SampleBody(state, dir, t);
                if (sp != null) BodyRenderer.sprite = sp;
                CityMapSorting.ApplySprite(BodyRenderer, CityMapSorting.OrderZombie, worldY);
            }

            if (LegRenderer != null)
            {
                if (AnimSet.HasLegs)
                {
                    LegRenderer.enabled = true;
                    var sp = AnimSet.SampleLeg(state, dir, t);
                    if (sp != null) LegRenderer.sprite = sp;
                    CityMapSorting.ApplySprite(LegRenderer, CityMapSorting.OrderZombie, worldY, -1);
                }
                else
                {
                    LegRenderer.enabled = false;
                }
            }
        }
    }
}
