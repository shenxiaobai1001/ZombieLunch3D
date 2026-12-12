using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 给 UI Image / SpriteRenderer 套边缘发光材质。
    /// 宽度可在 UINack / PlantBoxSelect Inspector 调，也会同步到这里的静态默认值。
    /// </summary>
    public static class OutlineHighlight
    {
        const string SpriteShaderName = "Game/SpriteOutline";
        const string UiShaderName = "Game/UIOutline";

        static Material _spriteShared;
        static Material _uiShared;
        static readonly Dictionary<int, Material> _spriteOrig = new Dictionary<int, Material>(64);
        static readonly Dictionary<int, Material> _uiOrig = new Dictionary<int, Material>(32);

        /// <summary>植物描边默认宽度（像素/纹素，越大越粗）。可在 PlantBoxSelect 上改。</summary>
        public static float SpriteWidth = 8f;
        /// <summary>卡牌描边默认宽度。可在 UINack 上改。</summary>
        public static float UiWidth = 10f;
        public static Color DefaultColor = new Color(1f, 0.92f, 0.25f, 1f);

        static Material SpriteMat
        {
            get
            {
                if (_spriteShared == null)
                {
                    var sh = Shader.Find(SpriteShaderName);
                    if (sh != null) _spriteShared = new Material(sh) { name = "SpriteOutline_Runtime" };
                }
                return _spriteShared;
            }
        }

        static Material UiMat
        {
            get
            {
                if (_uiShared == null)
                {
                    var sh = Shader.Find(UiShaderName);
                    if (sh != null) _uiShared = new Material(sh) { name = "UIOutline_Runtime" };
                }
                return _uiShared;
            }
        }

        public static void SetSprite(SpriteRenderer sr, bool on, Color? color = null, float? width = null)
        {
            if (sr == null) return;
            int id = sr.GetInstanceID();
            if (on)
            {
                var mat = SpriteMat;
                if (mat == null) return;
                if (!_spriteOrig.ContainsKey(id))
                    _spriteOrig[id] = sr.sharedMaterial;
                if (sr.material == null || sr.material.shader != mat.shader)
                    sr.material = new Material(mat);
                var inst = sr.material;
                inst.SetColor("_OutlineColor", color ?? DefaultColor);
                inst.SetFloat("_OutlineWidth", width ?? SpriteWidth);
            }
            else
            {
                if (_spriteOrig.TryGetValue(id, out var orig))
                {
                    sr.sharedMaterial = orig;
                    _spriteOrig.Remove(id);
                }
            }
        }

        public static void SetUiImage(Image img, bool on, Color? color = null, float? width = null)
        {
            if (img == null) return;
            int id = img.GetInstanceID();
            var col = color ?? DefaultColor;
            float w = width ?? UiWidth;
            if (on)
            {
                var mat = UiMat;
                if (mat != null)
                {
                    if (!_uiOrig.ContainsKey(id))
                        _uiOrig[id] = img.material;
                    if (img.material == null || img.material.shader != mat.shader)
                        img.material = new Material(mat);
                    img.material.SetColor("_OutlineColor", col);
                    img.material.SetFloat("_OutlineWidth", w);
                }

                var ol = img.GetComponent<Outline>();
                if (ol == null) ol = img.gameObject.AddComponent<Outline>();
                ol.effectColor = col;
                float dist = Mathf.Max(4f, w * 0.85f);
                ol.effectDistance = new Vector2(dist, -dist);
                ol.useGraphicAlpha = true;
                ol.enabled = true;
            }
            else
            {
                if (_uiOrig.TryGetValue(id, out var orig))
                {
                    img.material = orig;
                    _uiOrig.Remove(id);
                }
                else
                {
                    img.material = null;
                }
                var ol = img.GetComponent<Outline>();
                if (ol != null) ol.enabled = false;
            }
        }
    }
}
