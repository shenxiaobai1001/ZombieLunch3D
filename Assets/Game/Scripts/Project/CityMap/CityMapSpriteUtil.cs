using UnityEngine;

namespace Game.CityMap
{
    /// <summary>运行时/编辑器生成纯色 Sprite 地块与建筑。</summary>
    public static class CityMapSpriteUtil
    {
        static Sprite _whiteSprite;
        static Texture2D _whiteTex;

        public static Sprite WhiteSprite
        {
            get
            {
                if (_whiteSprite != null) return _whiteSprite;
                _whiteTex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                _whiteTex.filterMode = FilterMode.Point;
                _whiteTex.wrapMode = TextureWrapMode.Clamp;
                var pixels = new Color32[16];
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = new Color32(255, 255, 255, 255);
                _whiteTex.SetPixels32(pixels);
                _whiteTex.Apply(false, false);
                // 带 border，配合 Sliced + size，避免用超大 localScale（会导致 Game 相机视锥裁剪错误）
                _whiteSprite = Sprite.Create(
                    _whiteTex,
                    new Rect(0, 0, 4, 4),
                    new Vector2(0.5f, 0.5f),
                    4f,
                    0,
                    SpriteMeshType.FullRect,
                    new Vector4(1f, 1f, 1f, 1f));
                _whiteSprite.name = "CityMapWhite";
                return _whiteSprite;
            }
        }

        public static GameObject CreateSpriteQuad(
            Transform parent,
            string name,
            Vector2 size,
            Color color,
            Vector3 localOrWorldPos,
            string sortingLayer,
            int sortingOrder,
            bool worldSpace,
            bool addCollider)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (worldSpace) go.transform.position = localOrWorldPos;
            else go.transform.localPosition = localOrWorldPos;
            go.transform.localScale = Vector3.one;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = WhiteSprite;
            sr.color = color;
            sr.drawMode = SpriteDrawMode.Sliced;
            sr.size = new Vector2(Mathf.Max(0.01f, size.x), Mathf.Max(0.01f, size.y));
            sr.sortingLayerName = sortingLayer;
            sr.sortingOrder = sortingOrder;
            sr.allowOcclusionWhenDynamic = false;

            if (addCollider)
            {
                var box = go.AddComponent<BoxCollider2D>();
                box.size = sr.size;
            }

            return go;
        }

        public static void ApplySorting(SpriteRenderer sr, string layer, int order)
        {
            if (sr == null) return;
            sr.sortingLayerName = layer;
            sr.sortingOrder = order;
        }
    }
}
