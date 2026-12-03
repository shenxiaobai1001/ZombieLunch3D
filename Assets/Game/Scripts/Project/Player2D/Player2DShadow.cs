using UnityEngine;

namespace Game.Player2D
{
    /// <summary>
    /// 脚下假影子：同步 Body / Leg 精灵到 Shadow/Body、Shadow/Leg。
    /// Transform 请在 Prefab 的 Shadow 节点上调整。
    /// </summary>
    public sealed class Player2DShadow : MonoBehaviour
    {
        [Header("角色本体")]
        public SpriteRenderer SourceBody;
        public SpriteRenderer SourceLeg;

        [Header("影子（Shadow 子节点）")]
        public SpriteRenderer ShadowBody;
        public SpriteRenderer ShadowLeg;

        [Tooltip("兼容旧字段：若未指定 SourceBody 则回退用它")]
        public SpriteRenderer Source;
        [Tooltip("兼容旧字段：若未指定 ShadowBody 则回退用它")]
        public SpriteRenderer ShadowRenderer;

        public Color ShadowColor = new Color(0f, 0f, 0f, 0.45f);

        void Awake()
        {
            ResolveRefs();
        }

        void ResolveRefs()
        {
            var spriteRoot = transform.Find("PlayerSprite");
            if (SourceBody == null && spriteRoot != null)
            {
                var t = spriteRoot.Find("Body");
                if (t != null) SourceBody = t.GetComponent<SpriteRenderer>();
            }
            if (SourceBody == null)
            {
                var t = transform.Find("Body");
                if (t != null) SourceBody = t.GetComponent<SpriteRenderer>();
            }
            if (SourceBody == null && Source != null)
                SourceBody = Source;
            if (SourceBody == null)
                SourceBody = GetComponent<SpriteRenderer>();

            if (SourceLeg == null && spriteRoot != null)
            {
                var t = spriteRoot.Find("Leg");
                if (t != null) SourceLeg = t.GetComponent<SpriteRenderer>();
            }
            if (SourceLeg == null)
            {
                var t = transform.Find("Leg");
                if (t != null) SourceLeg = t.GetComponent<SpriteRenderer>();
            }

            var shadowRoot = transform.Find("Shadow");
            if (ShadowBody == null && shadowRoot != null)
            {
                var t = shadowRoot.Find("Body");
                if (t != null) ShadowBody = t.GetComponent<SpriteRenderer>();
            }
            if (ShadowLeg == null && shadowRoot != null)
            {
                var t = shadowRoot.Find("Leg");
                if (t != null) ShadowLeg = t.GetComponent<SpriteRenderer>();
            }

            // 旧结构：Shadow 自身挂 SpriteRenderer
            if (ShadowBody == null && ShadowRenderer != null)
                ShadowBody = ShadowRenderer;
            if (ShadowBody == null && shadowRoot != null)
                ShadowBody = shadowRoot.GetComponent<SpriteRenderer>();
        }

        void LateUpdate()
        {
            if (SourceBody == null) ResolveRefs();

            SyncOne(SourceBody, ShadowBody, orderBias: -10);
            SyncOne(SourceLeg, ShadowLeg, orderBias: -11);
        }

        void SyncOne(SpriteRenderer src, SpriteRenderer dst, int orderBias)
        {
            if (src == null || dst == null) return;

            dst.enabled = src.enabled && src.sprite != null;
            if (!dst.enabled) return;

            dst.sprite = src.sprite;
            dst.flipX = src.flipX;
            dst.flipY = src.flipY;
            dst.color = ShadowColor;
            dst.sortingLayerID = src.sortingLayerID;
            dst.sortingOrder = src.sortingOrder + orderBias;
        }
    }
}
