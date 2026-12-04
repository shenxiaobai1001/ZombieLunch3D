using Game.CityMap;
using Game.Common;
using UnityEngine;

namespace Game.Plant
{
    /// <summary>池化植物表现体；逻辑由 PlantManager 驱动。</summary>
    public sealed class PlantAgent : MonoBehaviour
    {
        public PlantAnimSet AnimSet;
        public SpriteRenderer BodyRenderer;
        public CircleCollider2D HurtCollider;
        public FanBadge FanBadge;

        [HideInInspector] public int Index = -1;
        [HideInInspector] public bool Alive;

        static readonly Color NormalTint = Color.white;
        static readonly Color FlashTint = new Color(1f, 0.55f, 0.55f, 1f);

        Color _tintMul = Color.white;
        Sprite _lastSprite;
        int _lastSortOrder = int.MinValue;
        bool _lastFlash;
        SpriteAnimShadow _shadow;
        SimContactRing _contactRing;

        public void ResolveRefs()
        {
            if (AnimSet == null) AnimSet = GetComponent<PlantAnimSet>();
            if (BodyRenderer == null)
            {
                var t = transform.Find("Body");
                if (t != null) BodyRenderer = t.GetComponent<SpriteRenderer>();
                if (BodyRenderer == null) BodyRenderer = GetComponentInChildren<SpriteRenderer>();
            }
            if (HurtCollider == null) HurtCollider = GetComponent<CircleCollider2D>();
            CityMapSorting.ApplySprite(BodyRenderer, CityMapSorting.OrderPlant, transform.position.y);
        }

        public void Bind(int index)
        {
            Index = index;
            Alive = true;
            _tintMul = Color.white;
            ResolveRefs();
            gameObject.SetActive(true);
            if (BodyRenderer != null)
            {
                if (!BodyRenderer.gameObject.activeSelf)
                    BodyRenderer.gameObject.SetActive(true);
                BodyRenderer.enabled = true;
                CityMapSorting.ApplySprite(BodyRenderer, CityMapSorting.OrderPlant, transform.position.y);
            }
            if (HurtCollider != null) HurtCollider.enabled = true;
            SetFlash(false);
            ResetSpriteToFirstFrame();
            _shadow = SpriteAnimShadow.EnsureOn(transform, BodyRenderer);
            if (_shadow != null) _shadow.SetVisible(true);
        }

        public void SetContactDebug(float radius, bool visible)
        {
            if (!visible)
            {
                if (_contactRing != null) _contactRing.SetVisible(false);
                return;
            }
            _contactRing = SimContactRing.EnsureOn(transform, new Color(0.25f, 1f, 0.4f, 0.32f), radius);
        }

        public void ResetSpriteToFirstFrame()
        {
            if (AnimSet == null || BodyRenderer == null) return;
            Sprite sp = null;
            if ((AnimSet.Type == PlantType.Cherry || AnimSet.Type == PlantType.Papper)
                && AnimSet.BoomFrames != null && AnimSet.BoomFrames.Length > 0)
                sp = AnimSet.BoomFrames[0];
            else
                sp = AnimSet.Sample(PlantPose.Sit, PlantState.Idle, 6, 0f, 1f);
            if (sp != null)
                BodyRenderer.sprite = sp;
        }

        public void Unbind()
        {
            Alive = false;
            Index = -1;
            _tintMul = Color.white;
            SetFlash(false);
            ReleaseFanBadge();
            SimplePool.Despawn(gameObject);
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

        public void SetFlash(bool on)
        {
            if (BodyRenderer == null) return;
            var baseCol = on ? FlashTint : NormalTint;
            BodyRenderer.color = new Color(
                baseCol.r * _tintMul.r,
                baseCol.g * _tintMul.g,
                baseCol.b * _tintMul.b,
                baseCol.a * _tintMul.a);
        }

        /// <summary>亮度/染色倍率（向日葵回血由暗变亮等）。</summary>
        public void SetTintMul(Color mul)
        {
            _tintMul = mul;
            SetFlash(false);
        }

        public void ApplyHurtRadius(float radius)
        {
            if (HurtCollider != null)
                HurtCollider.radius = Mathf.Max(0.15f, radius);
        }

        public void ApplyVisual(PlantPose pose, PlantState state, int dir, float animTime, float worldY, bool flashing, float fps, float hp01)
        {
            if (AnimSet == null || BodyRenderer == null) return;
            float f = Mathf.Max(0.1f, fps);
            if (flashing != _lastFlash)
            {
                SetFlash(flashing);
                _lastFlash = flashing;
            }
            var sp = AnimSet.Sample(pose, state, dir, animTime * f, hp01);
            if (sp != null && sp != _lastSprite)
            {
                BodyRenderer.sprite = sp;
                _lastSprite = sp;
            }
            int order = CityMapSorting.YOrder(CityMapSorting.OrderPlant, worldY);
            if (BodyRenderer.sortingLayerID != CityMapSorting.CharacterLayerId)
                BodyRenderer.sortingLayerID = CityMapSorting.CharacterLayerId;
            if (order != _lastSortOrder)
            {
                BodyRenderer.sortingOrder = order;
                _lastSortOrder = order;
            }
        }
    }
}
