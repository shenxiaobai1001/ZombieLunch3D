using Game.CityMap;
using UnityEngine;

namespace Game.Common
{
    /// <summary>
    /// 头顶观众名 + 圆形遮罩头像。请用预制体编辑效果，运行时挂到弹幕召唤的僵尸/植物上。
    /// 文字用 TextMesh（非 TMP），方便换 Font。
    /// </summary>
    public sealed class FanBadge : MonoBehaviour
    {
        public TextMesh NameLabel;
        public SpriteRenderer Avatar;
        public SpriteMask AvatarMask;
        public Vector3 LocalOffset = new Vector3(0f, 1.35f, 0f);
        public bool FaceCamera = true;
        public Font Font;

        static GameObject _runtimePrefab;
        static Sprite _circleSprite;
        static Sprite _defaultAvatar;

        Transform _cam;
        Transform _host;

        void Awake()
        {
            ResolveRefs();
            ApplyFont();
        }

        public void ResolveRefs()
        {
            if (NameLabel == null)
            {
                var t = transform.Find("Name");
                if (t != null) NameLabel = t.GetComponent<TextMesh>();
            }
            if (AvatarMask == null)
            {
                var t = transform.Find("AvatarMask");
                if (t != null) AvatarMask = t.GetComponent<SpriteMask>();
            }
            if (Avatar == null)
            {
                var t = transform.Find("Avatar");
                if (t != null) Avatar = t.GetComponent<SpriteRenderer>();
            }
        }

        public void AttachTo(Transform host, Vector3 localOffset)
        {
            _host = host;
            LocalOffset = localOffset;
            transform.SetParent(host, false);
            transform.localPosition = localOffset;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;
            gameObject.SetActive(true);
            ResolveRefs();
            ApplyFont();
        }

        public void DetachAndDespawn()
        {
            _host = null;
            transform.SetParent(null, true);
            SimplePool.Despawn(gameObject);
        }

        void LateUpdate()
        {
            if (!FaceCamera) return;
            if (_cam == null && Camera.main != null)
                _cam = Camera.main.transform;
            if (_cam != null)
                transform.rotation = _cam.rotation;
        }

        public void SetVisible(bool on)
        {
            if (gameObject.activeSelf != on)
                gameObject.SetActive(on);
        }

        public void SetFan(string displayName, Sprite avatar)
        {
            ResolveRefs();
            ApplyFont();
            if (NameLabel != null)
                NameLabel.text = string.IsNullOrEmpty(displayName) ? "" : displayName;
            if (Avatar != null && avatar != null)
                Avatar.sprite = avatar;
        }

        public void ApplyFont()
        {
            if (NameLabel == null) return;
            if (Font == null)
                Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (Font == null) return;
            NameLabel.font = Font;
            var mr = NameLabel.GetComponent<MeshRenderer>();
            if (mr != null && Font.material != null)
                mr.sharedMaterial = Font.material;
        }

        /// <summary>
        /// 若场景未指定 / Loaded 未找到预制体，运行时生成一份可池化的默认模板。
        /// 正式项目请用菜单 Game/Common/Build FanBadge Prefab 生成可编辑资源。
        /// </summary>
        public static GameObject EnsureRuntimePrefab()
        {
            if (_runtimePrefab != null) return _runtimePrefab;

            var root = new GameObject("FanBadge");
            var badge = root.AddComponent<FanBadge>();
            badge.LocalOffset = new Vector3(0f, 1.35f, 0f);
            badge.FaceCamera = true;
            badge.Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var nameGo = new GameObject("Name");
            nameGo.transform.SetParent(root.transform, false);
            nameGo.transform.localPosition = new Vector3(0f, 0.84f, 0f);
            var tm = nameGo.AddComponent<TextMesh>();
            tm.anchor = TextAnchor.LowerCenter;
            tm.alignment = TextAlignment.Center;
            tm.characterSize = 0.24f;
            tm.fontSize = 32;
            tm.color = Color.white;
            tm.text = "";
            badge.NameLabel = tm;
            badge.ApplyFont();
            var nameMr = nameGo.GetComponent<MeshRenderer>();
            if (nameMr != null)
            {
                nameMr.sortingLayerName = CityMapSorting.LayerCharacter;
                nameMr.sortingOrder = CityMapSorting.OrderFx + 2;
            }

            var maskGo = new GameObject("AvatarMask");
            maskGo.transform.SetParent(root.transform, false);
            maskGo.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            maskGo.transform.localScale = Vector3.one * 1.1f;
            var mask = maskGo.AddComponent<SpriteMask>();
            mask.sprite = GetCircleSprite();
            mask.isCustomRangeActive = true;
            int layerId = SortingLayer.NameToID(CityMapSorting.LayerCharacter);
            mask.frontSortingLayerID = layerId;
            mask.backSortingLayerID = layerId;
            mask.frontSortingOrder = CityMapSorting.OrderFx + 1;
            mask.backSortingOrder = CityMapSorting.OrderFx - 1;
            badge.AvatarMask = mask;

            var avGo = new GameObject("Avatar");
            avGo.transform.SetParent(root.transform, false);
            avGo.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            avGo.transform.localScale = Vector3.one * 1.1f;
            var sr = avGo.AddComponent<SpriteRenderer>();
            sr.sprite = GetDefaultAvatarSprite();
            sr.sortingLayerName = CityMapSorting.LayerCharacter;
            sr.sortingOrder = CityMapSorting.OrderFx;
            sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            badge.Avatar = sr;

            root.SetActive(false);
            Object.DontDestroyOnLoad(root);
            _runtimePrefab = root;
            return _runtimePrefab;
        }

        static Sprite GetCircleSprite()
        {
            if (_circleSprite != null) return _circleSprite;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            float r = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(r, r));
                float a = Mathf.Clamp01(1f - (d - (r - 1.2f)) / 1.2f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply(false, false);
            _circleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return _circleSprite;
        }

        static Sprite GetDefaultAvatarSprite()
        {
            if (_defaultAvatar != null) return _defaultAvatar;
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool head = (x - 16) * (x - 16) + (y - 20) * (y - 20) < 36;
                bool body = y < 14 && Mathf.Abs(x - 16) < 8;
                tex.SetPixel(x, y, head || body
                    ? new Color(0.85f, 0.85f, 0.9f, 1f)
                    : new Color(0.35f, 0.38f, 0.45f, 1f));
            }
            tex.Apply(false, false);
            _defaultAvatar = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return _defaultAvatar;
        }
    }
}
