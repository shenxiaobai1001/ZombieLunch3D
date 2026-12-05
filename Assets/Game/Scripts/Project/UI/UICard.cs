using System.Collections.Generic;
using Game.Plant;
using Game.Player2D;
using Game.Scripts.Main;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 按住右键 0.6 秒唤起植物环形选单；选中后不立即种植。
    /// 已选中时：点一下右键种一株；目标已有植物则跳过。
    /// </summary>
    public sealed class UICard : MonoBehaviour
    {
        public static UICard Instance { get; private set; }
        public static bool IsOpen { get; private set; }

        [Header("预制体")]
        public GameObject CardPrefab;

        [Header("布局")]
        [Tooltip("卡片环半径（UI 像素）")]
        public float Radius = 180f;
        public float CardScale = 0.55f;
        public float OpenDuration = 0.18f;
        public float CloseDuration = 0.14f;
        [Tooltip("指针判定半径（相对卡片中心）")]
        public float HoverRadius = 78f;

        [Header("输入")]
        [Tooltip("按住右键多久后唤起选单")]
        public float OpenHoldSeconds = 0.6f;

        [Header("植物列表（空则用全部六种）")]
        public List<PlantType> Plants = new List<PlantType>();

        [Header("图标覆盖（编辑器工具写入；运行时优先）")]
        public List<PlantIconEntry> IconEntries = new List<PlantIconEntry>();

        Canvas _canvas;
        RectTransform _root;
        readonly List<CardSlot> _cards = new List<CardSlot>(8);

        bool _rbHeld;
        float _rbDownTime;
        bool _animating;
        float _animT;
        bool _opening;
        Vector2 _anchorScreen;
        int _hover = -1;

        bool _hasSelection;
        PlantType _selectedPlant;
        bool _openedThisHold;

        [System.Serializable]
        public struct PlantIconEntry
        {
            public PlantType Type;
            public Sprite Icon;
        }

        struct CardSlot
        {
            public RectTransform Rt;
            public Image Icon;
            public Text Price;
            public PlantType Type;
            public Vector2 TargetLocal;
            public CanvasGroup Group;
        }

        void Awake()
        {
            Instance = this;
            _root = transform as RectTransform;
            _canvas = GetComponentInParent<Canvas>();
            if (_canvas == null) _canvas = FindObjectOfType<Canvas>();
            EnsureEventSystem();
            if (Plants == null || Plants.Count == 0)
                Plants = DefaultPlants();
            IsOpen = false;
            SetCardsVisible(false);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            IsOpen = false;
        }

        public static UICard Ensure()
        {
            if (Instance != null) return Instance;
            var existing = FindObjectOfType<UICard>(true);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject prefab = null;
            try { prefab = Loaded.Load<GameObject>("UI/UICard"); } catch { /* ignore */ }
#if UNITY_EDITOR
            if (prefab == null)
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Game/Resources_moved/Prefabs/UI/UICard.prefab");
#endif
            var canvas = FindObjectOfType<Canvas>();
            if (canvas == null)
            {
                var canvasGo = new GameObject("Canvas");
                canvas = canvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvasGo.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                canvasGo.AddComponent<GraphicRaycaster>();
            }

            if (prefab != null)
            {
                var inst = Object.Instantiate(prefab, canvas.transform, false);
                inst.name = "UICard";
                var ui = inst.GetComponent<UICard>() ?? inst.AddComponent<UICard>();
                Instance = ui;
                return ui;
            }

            var go = new GameObject("UICard", typeof(RectTransform));
            go.transform.SetParent(canvas.transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;
            var created = go.AddComponent<UICard>();
            created.CardPrefab = created.LoadCardPrefab();
            return created;
        }

        static List<PlantType> DefaultPlants()
        {
            return new List<PlantType>
            {
                PlantType.PeaShooter,
                PlantType.IcePeaShooter,
                PlantType.Cherry,
                PlantType.Papper,
                PlantType.Nut,
                PlantType.SunFlower,
            };
        }

        void EnsureEventSystem()
        {
            if (FindObjectOfType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }
        }

        GameObject LoadCardPrefab()
        {
            if (CardPrefab != null) return CardPrefab;
            try
            {
                var go = Loaded.Load<GameObject>("UI/Card");
                if (go != null) return go;
            }
            catch { /* ignore */ }
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Game/Resources_moved/Prefabs/UI/Card.prefab");
#else
            return null;
#endif
        }

        public Sprite GetIcon(PlantType type)
        {
            if (IconEntries != null)
            {
                for (int i = 0; i < IconEntries.Count; i++)
                {
                    if (IconEntries[i].Type == type && IconEntries[i].Icon != null)
                        return IconEntries[i].Icon;
                }
            }
            return PlantUiIcons.Get(type);
        }

        void Update()
        {
            if (Player2DStats.Instance != null && Player2DStats.Instance.IsDead)
            {
                if (_rbHeld || IsOpen) ForceClose();
                return;
            }

            if (Player2DVehicle.Instance != null && Player2DVehicle.Instance.IsDriving)
            {
                if (_rbHeld || IsOpen) ForceClose();
                return;
            }

            float now = Time.unscaledTime;
            float openHold = Mathf.Max(0.05f, OpenHoldSeconds);

            // Escape 清除当前选中，之后可再按住唤起选单换植物
            if (Input.GetKeyDown(KeyCode.Escape) && !IsOpen)
                _hasSelection = false;

            if (Input.GetMouseButtonDown(1))
            {
                _rbHeld = true;
                _rbDownTime = now;
                _openedThisHold = false;
            }

            if (_rbHeld && Input.GetMouseButton(1))
            {
                if (IsOpen)
                {
                    UpdateHover();
                }
                else if (!_openedThisHold && now - _rbDownTime >= openHold)
                {
                    // 按住满 0.6 秒唤起选单（可换植物）
                    BeginOpen();
                    _openedThisHold = true;
                }
            }

            if (_rbHeld && Input.GetMouseButtonUp(1))
            {
                if (IsOpen)
                {
                    BeginClose(commit: true);
                }
                else if (_hasSelection && !_openedThisHold)
                {
                    // 短按：种一株（未触发选单）
                    TryPlantAtCursor(_selectedPlant);
                }
                _rbHeld = false;
            }

            if (_animating)
                TickAnim();
        }

        void BeginOpen()
        {
            EnsureBuilt();
            if (_cards.Count == 0) return;

            _opening = true;
            _animating = true;
            _animT = 0f;
            _hover = -1;
            _anchorScreen = Input.mousePosition;
            PlaceRootAtScreen(_anchorScreen);

            IsOpen = true;
            SetCardsVisible(true);
            RefreshCardData();
            for (int i = 0; i < _cards.Count; i++)
            {
                var c = _cards[i];
                c.Rt.anchoredPosition = Vector2.zero;
                c.Rt.localScale = Vector3.one * (CardScale * 0.35f);
                if (c.Group != null) c.Group.alpha = 1f;
                _cards[i] = c;
            }
        }

        void BeginClose(bool commit)
        {
            if (commit && _hover >= 0 && _hover < _cards.Count)
            {
                // 只选中，不立即种植
                _selectedPlant = _cards[_hover].Type;
                _hasSelection = true;
            }

            _opening = false;
            _animating = true;
            _animT = 0f;
        }

        void ForceClose()
        {
            _rbHeld = false;
            _animating = false;
            IsOpen = false;
            SetCardsVisible(false);
        }

        void SetCardsVisible(bool on)
        {
            for (int i = 0; i < _cards.Count; i++)
            {
                if (_cards[i].Rt != null)
                    _cards[i].Rt.gameObject.SetActive(on);
            }
        }

        void TickAnim()
        {
            float dur = _opening ? Mathf.Max(0.01f, OpenDuration) : Mathf.Max(0.01f, CloseDuration);
            _animT += Time.unscaledDeltaTime / dur;
            float u = Mathf.Clamp01(_animT);
            float e = _opening ? EaseOutBack(u) : EaseInCubic(u);

            for (int i = 0; i < _cards.Count; i++)
            {
                var c = _cards[i];
                Vector2 from = _opening ? Vector2.zero : c.TargetLocal;
                Vector2 to = _opening ? c.TargetLocal : Vector2.zero;
                c.Rt.anchoredPosition = Vector2.LerpUnclamped(from, to, e);
                float baseScale = CardScale * ((_hover == i && _opening) ? 1.12f : 1f);
                float scale = _opening
                    ? Mathf.Lerp(CardScale * 0.35f, baseScale, e)
                    : Mathf.Lerp(baseScale, CardScale * 0.2f, e);
                c.Rt.localScale = Vector3.one * scale;
            }

            if (u < 1f) return;

            _animating = false;
            if (!_opening)
            {
                IsOpen = false;
                SetCardsVisible(false);
            }
        }

        void UpdateHover()
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _root, Input.mousePosition, UiCamera(), out var local))
            {
                _hover = -1;
                return;
            }

            int best = -1;
            float bestDist = HoverRadius * HoverRadius;
            for (int i = 0; i < _cards.Count; i++)
            {
                float d = (local - _cards[i].Rt.anchoredPosition).sqrMagnitude;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = i;
                }
            }

            if (best == _hover) return;
            _hover = best;
            for (int i = 0; i < _cards.Count; i++)
            {
                float s = CardScale * ((i == _hover) ? 1.12f : 1f);
                if (!_animating || _opening)
                    _cards[i].Rt.localScale = Vector3.one * s;
            }
        }

        void TryPlantAtCursor(PlantType type)
        {
            Vector2 worldPos = ScreenToWorld(Input.mousePosition);
            var mgr = PlantManager.Ensure();
            if (mgr != null && mgr.HasPlantAt(worldPos))
                return;

            var tune = mgr != null ? mgr.GetTune(type) : null;
            int cost = tune != null ? Mathf.Max(0, tune.SunCost) : 0;
            var stats = Player2DStats.Instance;
            if (stats == null || !stats.TrySpendSun(cost))
                return;

            int id = PlantSpawnApi.SpawnAt(type, worldPos);
            if (id < 0)
                stats.AddSun(cost);
        }

        void EnsureBuilt()
        {
            if (CardPrefab == null) CardPrefab = LoadCardPrefab();
            if (CardPrefab == null)
            {
                Debug.LogWarning("[UICard] 缺少 Card 预制体");
                return;
            }

            if (Plants == null || Plants.Count == 0)
                Plants = DefaultPlants();

            while (_cards.Count > Plants.Count)
            {
                int last = _cards.Count - 1;
                if (_cards[last].Rt != null) Destroy(_cards[last].Rt.gameObject);
                _cards.RemoveAt(last);
            }

            while (_cards.Count < Plants.Count)
            {
                var go = Instantiate(CardPrefab, transform);
                go.name = "Card_" + _cards.Count;
                var rt = go.transform as RectTransform;
                if (rt == null) rt = go.AddComponent<RectTransform>();
                rt.sizeDelta = new Vector2(160f, 220f);
                var iconTf = go.transform.Find("icon");
                var priceTf = go.transform.Find("tx_price");
                var slot = new CardSlot
                {
                    Rt = rt,
                    Icon = iconTf != null ? iconTf.GetComponent<Image>() : null,
                    Price = priceTf != null ? priceTf.GetComponent<Text>() : null,
                    Group = go.GetComponent<CanvasGroup>() ?? go.AddComponent<CanvasGroup>(),
                };

                var imgs = go.GetComponentsInChildren<Image>(true);
                for (int i = 0; i < imgs.Length; i++)
                    imgs[i].raycastTarget = false;
                var texts = go.GetComponentsInChildren<Text>(true);
                for (int i = 0; i < texts.Length; i++)
                    texts[i].raycastTarget = false;

                var rootImg = go.GetComponent<Image>();
                if (rootImg == null)
                {
                    rootImg = go.AddComponent<Image>();
                    rootImg.color = new Color(1f, 1f, 1f, 0.01f);
                }
                rootImg.raycastTarget = true;
                _cards.Add(slot);
            }

            LayoutTargets();
        }

        void LayoutTargets()
        {
            int n = _cards.Count;
            if (n <= 0) return;
            for (int i = 0; i < n; i++)
            {
                float ang = (Mathf.PI * 2f * i / n) - Mathf.PI * 0.5f;
                var c = _cards[i];
                c.Type = Plants[i];
                c.TargetLocal = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Radius;
                _cards[i] = c;
            }
        }

        void RefreshCardData()
        {
            var mgr = PlantManager.Instance ?? PlantManager.Ensure();
            for (int i = 0; i < _cards.Count; i++)
            {
                var c = _cards[i];
                c.Type = Plants[i];
                var tune = mgr != null ? mgr.GetTune(c.Type) : null;
                int cost = tune != null ? tune.SunCost : 0;
                if (c.Price != null) c.Price.text = cost.ToString();
                if (c.Icon != null)
                {
                    var sp = GetIcon(c.Type);
                    if (sp != null) c.Icon.sprite = sp;
                }
                _cards[i] = c;
            }
            LayoutTargets();
        }

        void PlaceRootAtScreen(Vector2 screen)
        {
            if (_root == null) _root = transform as RectTransform;
            var parent = _root.parent as RectTransform;
            if (parent != null &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, UiCamera(), out var local))
            {
                _root.anchoredPosition = local;
            }
        }

        Vector2 ScreenToWorld(Vector2 screen)
        {
            var cam = Camera.main;
            if (cam == null) return screen;
            float z = Mathf.Abs(cam.transform.position.z);
            var w = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, z));
            return new Vector2(w.x, w.y);
        }

        Camera UiCamera()
        {
            if (_canvas == null) _canvas = GetComponentInParent<Canvas>();
            if (_canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                return _canvas.worldCamera != null ? _canvas.worldCamera : Camera.main;
            return null;
        }

        static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }

        static float EaseInCubic(float t) => t * t * t;
    }

    /// <summary>植物卡片图标加载。</summary>
    public static class PlantUiIcons
    {
        static readonly Dictionary<PlantType, Sprite> Cache = new Dictionary<PlantType, Sprite>();

        public static Sprite Get(PlantType type)
        {
            if (Cache.TryGetValue(type, out var sp) && sp != null) return sp;
            string path = PathFor(type);

            if (YooUpdateManager.MainPackage != null)
            {
                try
                {
                    var handle = YooUpdateManager.MainPackage.LoadAssetSync<Sprite>(path);
                    if (handle != null && handle.AssetObject is Sprite s)
                    {
                        Cache[type] = s;
                        return s;
                    }
                }
                catch { /* ignore */ }
            }

#if UNITY_EDITOR
            sp = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sp == null)
            {
                var tex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (tex != null)
                    sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            if (sp != null) Cache[type] = sp;
#endif
            return sp;
        }

        static string PathFor(PlantType type)
        {
            const string root = "Assets/Model/UI/Icon/Plant/";
            switch (type)
            {
                case PlantType.IcePeaShooter: return root + "Plant_IcePeaShooter.png";
                case PlantType.Cherry: return root + "Plant_Cherry.png";
                case PlantType.Papper: return root + "Plant_Papper.png";
                case PlantType.Nut: return root + "Plant_Nut.png";
                case PlantType.SunFlower: return root + "Sunflower2009HD.Sunflower2009HD.png";
                default: return root + "Plant_PeaShooter.png";
            }
        }
    }
}
