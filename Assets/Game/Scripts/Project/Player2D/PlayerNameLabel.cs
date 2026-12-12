using Game.CityMap;
using Game.UI;
using UnityEngine;

namespace Game.Player2D
{
    /// <summary>
    /// 头顶名字：世界空间 TextMesh。
    /// 随正交相机缩放保持可读；点过滤字体贴图，避免远距糊成乱码。
    /// </summary>
    public sealed class PlayerNameLabel : MonoBehaviour
    {
        public static PlayerNameLabel Instance { get; private set; }

        public TextMesh Label;
        public string DisplayName = "Player";
        public Vector3 Offset = new Vector3(0f, 3.88f, 0f);
        public bool FaceCamera = true;
        [Tooltip("在参考正交尺寸下的 characterSize")]
        public float CharacterSize = 0.22f;
        public int FontSize = 64;
        public Color TextColor = Color.white;
        public Color OutlineColor = new Color(0f, 0f, 0f, 0.92f);
        [Tooltip("拖入 Legacy Font；留空用预制体/内置字体")]
        public Font Font;
        [Tooltip("名字按此正交尺寸设计；相机拉远时等比放大")]
        public float ReferenceOrthoSize = 12f;
        [Tooltip("缩放下限/上限，防止极端镜头")]
        public float MinScale = 0.85f;
        public float MaxScale = 2.8f;

        Transform _cam;
        Transform _labelRoot;
        TextMesh _outline;
        float _appliedScale = -1f;

        void Awake()
        {
            Instance = this;
            EnsureLabel();
            // 优先用设置面板本地保存的名字
            string saved = GameSettingsStore.GetPlayerName(DisplayName);
            ApplyName(saved);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void LateUpdate()
        {
            if (_labelRoot == null) return;

            if (FaceCamera)
            {
                if (_cam == null && Camera.main != null)
                    _cam = Camera.main.transform;
                if (_cam != null)
                    _labelRoot.rotation = _cam.rotation;
            }

            UpdateCameraScale();
        }

        public void ApplyName(string name)
        {
            DisplayName = string.IsNullOrWhiteSpace(name) ? "Player" : name.Trim();
            EnsureLabel();
            if (Label != null)
                Label.text = DisplayName;
            if (_outline != null)
                _outline.text = DisplayName;
        }

        void EnsureLabel()
        {
            if (Label != null)
            {
                _labelRoot = Label.transform;
                ApplyStyle();
                EnsureOutline();
                return;
            }

            var old = transform.Find("NameLabel");
            if (old != null)
            {
                Label = old.GetComponent<TextMesh>();
                if (Label != null)
                {
                    _labelRoot = old;
                    ApplyStyle();
                    EnsureOutline();
                    return;
                }
                DestroyImmediateSafe(old.gameObject);
            }

            var go = new GameObject("NameLabel");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Offset;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            Label = go.AddComponent<TextMesh>();
            Label.anchor = TextAnchor.MiddleCenter;
            Label.alignment = TextAlignment.Center;
            Label.text = DisplayName;
            ApplyStyle();

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sortingLayerName = CityMapSorting.LayerCharacter;
                mr.sortingOrder = CityMapSorting.OrderPlayer + 12;
            }

            _labelRoot = go.transform;
            EnsureOutline();
        }

        void EnsureOutline()
        {
            if (Label == null) return;
            if (_outline != null) return;

            var existing = Label.transform.Find("Outline");
            if (existing != null)
            {
                _outline = existing.GetComponent<TextMesh>();
                if (_outline != null)
                {
                    SyncOutlineStyle();
                    return;
                }
            }

            var go = new GameObject("Outline");
            go.transform.SetParent(Label.transform, false);
            go.transform.localPosition = new Vector3(0.04f, -0.04f, 0.02f);
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            _outline = go.AddComponent<TextMesh>();
            _outline.anchor = TextAnchor.MiddleCenter;
            _outline.alignment = TextAlignment.Center;
            SyncOutlineStyle();

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sortingLayerName = CityMapSorting.LayerCharacter;
                mr.sortingOrder = CityMapSorting.OrderPlayer + 11;
            }
        }

        void SyncOutlineStyle()
        {
            if (_outline == null || Label == null) return;
            _outline.text = Label.text;
            _outline.characterSize = Label.characterSize;
            _outline.fontSize = Label.fontSize;
            _outline.font = Label.font;
            _outline.color = OutlineColor;
            if (_outline.font != null && Label.GetComponent<MeshRenderer>() != null)
            {
                var src = Label.GetComponent<MeshRenderer>();
                var dst = _outline.GetComponent<MeshRenderer>();
                if (src != null && dst != null && src.sharedMaterial != null)
                    dst.sharedMaterial = src.sharedMaterial;
            }
        }

        static void DestroyImmediateSafe(GameObject go)
        {
            if (go == null) return;
            go.name = "NameLabel_Obsolete";
            go.SetActive(false);
            if (Application.isPlaying)
                Object.Destroy(go);
            else
                Object.DestroyImmediate(go);
        }

        void ApplyStyle()
        {
            if (Label == null) return;
            Label.characterSize = Mathf.Max(0.05f, CharacterSize);
            Label.fontSize = Mathf.Max(24, FontSize);
            Label.color = TextColor;
            // 有显式 Font 才覆盖；否则保留 TextMesh 上已配好的中文字体
            if (Font != null)
                Label.font = Font;
            else if (Label.font == null)
                Label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            // 字体贴图改点过滤，远距离不再糊成「乱码」
            FixFontFiltering(Label);

            var mr = Label.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sortingLayerName = CityMapSorting.LayerCharacter;
                mr.sortingOrder = CityMapSorting.OrderPlayer + 12;
            }

            if (_labelRoot != null)
                _labelRoot.localPosition = Offset;

            SyncOutlineStyle();
        }

        static void FixFontFiltering(TextMesh tm)
        {
            if (tm == null || tm.font == null) return;
            var mat = tm.font.material;
            if (mat == null) return;
            var tex = mat.mainTexture;
            if (tex == null) return;
            tex.filterMode = FilterMode.Point;
            tex.anisoLevel = 0;
            // 尽量关掉 mip，减少缩小时采样花屏（部分内置字体只读则忽略）
            try
            {
                if (tex is Texture2D t2d && t2d.mipmapCount > 1)
                {
                    // 运行时不能随意 Rebuild；点过滤通常已足够
                }
            }
            catch { /* ignore */ }
        }

        void UpdateCameraScale()
        {
            var cam = Camera.main;
            if (cam == null || !cam.orthographic || _labelRoot == null) return;

            float refOrtho = Mathf.Max(1f, ReferenceOrthoSize);
            float scale = Mathf.Clamp(cam.orthographicSize / refOrtho, MinScale, MaxScale);
            if (Mathf.Abs(scale - _appliedScale) < 0.01f) return;
            _appliedScale = scale;
            _labelRoot.localScale = new Vector3(scale, scale, scale);
        }
    }
}
