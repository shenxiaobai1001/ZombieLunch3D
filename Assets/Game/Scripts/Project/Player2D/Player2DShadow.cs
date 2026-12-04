using Game.CityMap;
using UnityEngine;

namespace Game.Player2D
{
    /// <summary>
    /// 脚下假影子：只同步 Body/Leg 精灵与层级，不改 Shadow 本地变换（位置请在预制体手调）。
    /// </summary>
    public sealed class Player2DShadow : MonoBehaviour
    {
        [Header("角色本体")]
        public SpriteRenderer SourceBody;
        public SpriteRenderer SourceLeg;

        [Header("影子（Shadow 子节点）")]
        public SpriteRenderer ShadowBody;
        public SpriteRenderer ShadowLeg;
        public Transform ShadowRoot;

        [Tooltip("兼容旧字段：若未指定 SourceBody 则回退用它")]
        public SpriteRenderer Source;
        [Tooltip("兼容旧字段：若未指定 ShadowBody 则回退用它")]
        public SpriteRenderer ShadowRenderer;

        public Color ShadowColor = new Color(0f, 0f, 0f, 0.55f);

        void Awake()
        {
            ResolveRefs();
        }

        void OnEnable()
        {
            ResolveRefs();
            if (ShadowRoot != null)
                ShadowRoot.gameObject.SetActive(true);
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

            if (ShadowRoot == null)
            {
                var t = transform.Find("Shadow");
                if (t != null) ShadowRoot = t;
            }

            if (ShadowBody == null && ShadowRoot != null)
            {
                var t = ShadowRoot.Find("Body");
                if (t != null) ShadowBody = t.GetComponent<SpriteRenderer>();
            }
            if (ShadowLeg == null && ShadowRoot != null)
            {
                var t = ShadowRoot.Find("Leg");
                if (t != null) ShadowLeg = t.GetComponent<SpriteRenderer>();
            }

            if (ShadowBody == null && ShadowRenderer != null)
                ShadowBody = ShadowRenderer;
            if (ShadowBody == null && ShadowRoot != null)
                ShadowBody = ShadowRoot.GetComponent<SpriteRenderer>();

            DisableShadowAnimators();
        }

        void DisableShadowAnimators()
        {
            if (ShadowRoot == null) return;
            var anims = ShadowRoot.GetComponentsInChildren<Animator>(true);
            for (int i = 0; i < anims.Length; i++)
                anims[i].enabled = false;
        }

        void LateUpdate()
        {
            if (SourceBody == null || ShadowBody == null)
                ResolveRefs();

            SyncOne(SourceBody, ShadowBody);
            SyncOne(SourceLeg, ShadowLeg);
        }

        void SyncOne(SpriteRenderer src, SpriteRenderer dst)
        {
            if (src == null || dst == null) return;

            dst.enabled = src.enabled && src.sprite != null && src.gameObject.activeInHierarchy;
            if (!dst.enabled) return;

            dst.sprite = src.sprite;
            dst.flipX = src.flipX;
            dst.flipY = src.flipY;
            dst.color = ShadowColor;
            CityMapSorting.ApplySprite(dst, CityMapSorting.OrderShadow, transform.position.y, 0);
        }
    }
}
