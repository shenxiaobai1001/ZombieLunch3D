using Game.CityMap;
using UnityEngine;

namespace Game.Common
{
    /// <summary>
    /// 模拟碰撞半径可视化环：半径随参数变化，方便在场景里手动调占位。
    /// </summary>
    [ExecuteAlways]
    public sealed class SimContactRing : MonoBehaviour
    {
        public SpriteRenderer Ring;
        [Tooltip("世界单位半径（中心到边缘）")]
        public float Radius = 1f;
        public Color RingColor = new Color(0.2f, 1f, 0.35f, 0.28f);
        public bool Visible = true;
        [Tooltip("环线粗细相对半径比例")]
        [Range(0.02f, 0.25f)]
        public float Thickness = 0.08f;

        static Sprite _ringSprite;

        public static SimContactRing EnsureOn(Transform host, Color color, float radius)
        {
            if (host == null) return null;
            var ring = host.GetComponent<SimContactRing>();
            if (ring == null) ring = host.gameObject.AddComponent<SimContactRing>();
            ring.RingColor = color;
            ring.SetRadius(radius);
            ring.Visible = true;
            return ring;
        }

        public void SetRadius(float radius)
        {
            Radius = Mathf.Max(0.05f, radius);
            Apply();
        }

        public void SetVisible(bool on)
        {
            Visible = on;
            Apply();
        }

        void OnEnable() => Apply();
        void OnValidate() => Apply();
        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            ApplySorting();
        }

        void Apply()
        {
            EnsureRing();
            if (Ring == null) return;
            Ring.enabled = Visible && Radius > 0.01f;
            if (!Ring.enabled) return;

            // 精灵半径按 0.5 世界单位设计，缩放到目标半径
            float scale = Radius / 0.5f;
            Ring.transform.localPosition = Vector3.zero;
            Ring.transform.localRotation = Quaternion.identity;
            Ring.transform.localScale = Vector3.one * scale;
            Ring.color = RingColor;
            ApplySorting();
        }

        void ApplySorting()
        {
            if (Ring == null) return;
            CityMapSorting.ApplySprite(Ring, CityMapSorting.OrderShadow + 5, transform.position.y, 0);
        }

        void EnsureRing()
        {
            if (Ring != null) return;
            var t = transform.Find("SimContactRing");
            if (t == null)
            {
                var go = new GameObject("SimContactRing");
                t = go.transform;
                t.SetParent(transform, false);
            }
            Ring = t.GetComponent<SpriteRenderer>();
            if (Ring == null) Ring = t.gameObject.AddComponent<SpriteRenderer>();
            Ring.sprite = GetRingSprite();
            Ring.sortingLayerID = CityMapSorting.CharacterLayerId;
        }

        static Sprite GetRingSprite()
        {
            if (_ringSprite != null) return _ringSprite;
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            float outer = c * 0.96f;
            float inner = outer * 0.82f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - c;
                    float dy = y - c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    byte a = 0;
                    if (d <= outer && d >= inner)
                    {
                        float edge = 1f - Mathf.Abs(((d - inner) / (outer - inner)) * 2f - 1f);
                        a = (byte)Mathf.Clamp(Mathf.RoundToInt(edge * 220f), 0, 220);
                    }
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            // PPU=size → 半径 0.5 世界单位
            _ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            _ringSprite.name = "SimContactRingSprite";
            return _ringSprite;
        }
    }
}
