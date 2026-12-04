using Game.CityMap;
using UnityEngine;

namespace Game.Common
{
    /// <summary>
    /// 黑色动画影子：只同步精灵帧与层级，不改 Shadow 本地变换（位置/旋转/缩放由你在预制体里手调）。
    /// </summary>
    public sealed class SpriteAnimShadow : MonoBehaviour
    {
        public Transform ShadowRoot;
        public SpriteRenderer[] Sources = System.Array.Empty<SpriteRenderer>();
        public SpriteRenderer[] Shadows = System.Array.Empty<SpriteRenderer>();
        public Color ShadowColor = new Color(0f, 0f, 0f, 0.55f);
        public bool Visible = true;

        /// <summary>仅新建 AnimShadow 节点时用的默认摆放（之后不再覆盖）。</summary>
        public static readonly Vector3 DefaultOffset = new Vector3(-0.525f, 0.675f, 0f);
        public static readonly Vector3 DefaultScale = new Vector3(1.05f, 0.52f, 1f);
        public const float DefaultZRotation = 30f;

        public static SpriteAnimShadow EnsureOn(Transform host, params SpriteRenderer[] sources)
        {
            if (host == null) return null;
            var sh = host.GetComponent<SpriteAnimShadow>();
            if (sh == null) sh = host.gameObject.AddComponent<SpriteAnimShadow>();
            sh.BindSources(sources);
            sh.Visible = true;
            return sh;
        }

        public static SpriteAnimShadow EnsureOn(Transform host, Vector3 offset, Vector3 scale, float zRot, params SpriteRenderer[] sources)
        {
            // 兼容旧签名：忽略传入偏移，不再运行时改位置
            return EnsureOn(host, sources);
        }

        public void BindSources(params SpriteRenderer[] sources)
        {
            Sources = sources ?? System.Array.Empty<SpriteRenderer>();
            EnsureShadowRenderers();
        }

        public void SetVisible(bool on)
        {
            Visible = on;
            if (ShadowRoot != null)
                ShadowRoot.gameObject.SetActive(on);
            if (!on) return;
            SyncSpritesOnly();
        }

        void Awake()
        {
            EnsureShadowRenderers();
        }

        void LateUpdate()
        {
            if (!Visible) return;
            SyncSpritesOnly();
        }

        void SyncSpritesOnly()
        {
            EnsureShadowRenderers();
            int n = Mathf.Min(Sources.Length, Shadows.Length);
            for (int i = 0; i < n; i++)
                SyncOne(Sources[i], Shadows[i], i);
        }

        void SyncOne(SpriteRenderer src, SpriteRenderer dst, int index)
        {
            if (dst == null) return;
            if (src == null || !src.enabled || src.sprite == null)
            {
                dst.enabled = false;
                return;
            }

            dst.enabled = true;
            dst.sprite = src.sprite;
            dst.flipX = src.flipX;
            dst.flipY = src.flipY;
            dst.color = ShadowColor;
            CityMapSorting.ApplySprite(dst, CityMapSorting.OrderShadow, transform.position.y, -index);
        }

        void EnsureShadowRenderers()
        {
            if (ShadowRoot == null)
            {
                var t = transform.Find("AnimShadow");
                if (t == null)
                {
                    var go = new GameObject("AnimShadow");
                    t = go.transform;
                    t.SetParent(transform, false);
                    // 仅首次创建写默认左上摆放，之后交给手调
                    t.localPosition = DefaultOffset;
                    t.localRotation = Quaternion.Euler(0f, 0f, DefaultZRotation);
                    t.localScale = DefaultScale;
                }
                ShadowRoot = t;
            }

            int need = Sources != null ? Sources.Length : 0;
            if (need <= 0) return;
            if (Shadows != null && Shadows.Length == need)
            {
                bool ok = true;
                for (int i = 0; i < need; i++)
                    if (Shadows[i] == null) { ok = false; break; }
                if (ok) return;
            }

            Shadows = new SpriteRenderer[need];
            for (int i = 0; i < need; i++)
            {
                string name = Sources[i] != null ? "Sh_" + Sources[i].name : "Sh_" + i;
                var child = ShadowRoot.Find(name);
                if (child == null)
                {
                    var go = new GameObject(name);
                    child = go.transform;
                    child.SetParent(ShadowRoot, false);
                    child.localPosition = Vector3.zero;
                    child.localRotation = Quaternion.identity;
                    child.localScale = Vector3.one;
                }
                var sr = child.GetComponent<SpriteRenderer>();
                if (sr == null) sr = child.gameObject.AddComponent<SpriteRenderer>();
                sr.sortingLayerID = CityMapSorting.CharacterLayerId;
                Shadows[i] = sr;
            }
        }
    }
}
