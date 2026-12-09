using Game.CityMap;
using UnityEngine;

namespace Game.Player2D
{
    /// <summary>头顶名字：世界空间 TextMesh，始终朝向相机（方便改字体）。</summary>
    public sealed class PlayerNameLabel : MonoBehaviour
    {
        public TextMesh Label;
        public string DisplayName = "Player";
        public Vector3 Offset = new Vector3(0f, 3.88f, 0f);
        public bool FaceCamera = true;
        public float CharacterSize = 0.12f;
        public int FontSize = 48;
        public Color TextColor = Color.white;
        [Tooltip("拖入 Legacy Font（.ttf/.otf 导入为 Font），留空用默认 Arial")]
        public Font Font;

        Transform _cam;
        Transform _labelRoot;

        void Awake()
        {
            EnsureLabel();
            ApplyName(DisplayName);
        }

        void LateUpdate()
        {
            if (!FaceCamera || _labelRoot == null) return;
            if (_cam == null && Camera.main != null)
                _cam = Camera.main.transform;
            if (_cam != null)
                _labelRoot.rotation = _cam.rotation;
        }

        public void ApplyName(string name)
        {
            DisplayName = string.IsNullOrEmpty(name) ? "Player" : name;
            EnsureLabel();
            if (Label != null)
                Label.text = DisplayName;
        }

        void EnsureLabel()
        {
            // 已是 TextMesh 且节点还在
            if (Label != null)
            {
                _labelRoot = Label.transform;
                ApplyStyle();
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
                    return;
                }

                // 仍是 TextMeshPro：当场拆掉再建 TextMesh（不用等 Destroy 延后）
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
                mr.sortingOrder = CityMapSorting.OrderPlayer + 10;
            }

            _labelRoot = go.transform;
        }

        static void DestroyImmediateSafe(GameObject go)
        {
            if (go == null) return;
            // Play 模式下 Destroy 延后：先改名/隐藏，避免同帧还能看见 TMP
            go.name = "NameLabel_TMP_Obsolete";
            go.SetActive(false);
            if (Application.isPlaying)
                Object.Destroy(go);
            else
                Object.DestroyImmediate(go);
        }

        void ApplyStyle()
        {
            if (Label == null) return;
            Label.characterSize = Mathf.Max(0.01f, CharacterSize);
            Label.fontSize = Mathf.Max(1, FontSize);
            Label.color = TextColor;
            if (Font != null)
                Label.font = Font;
            else if (Label.font == null)
                Label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (_labelRoot != null)
                _labelRoot.localPosition = Offset;
        }
    }
}
