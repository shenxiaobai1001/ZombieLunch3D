using System.Collections.Generic;
using Game.Plant;
using Game.Player2D;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 底部植物卡槽：数字键 1-6 选卡，右键种植，长按右键连续种植。
    /// Center/tx_price 显示阳光，小太阳飞向该位置。
    /// </summary>
    public sealed class UINack : MonoBehaviour
    {
        public static UINack Instance { get; private set; }

        static readonly PlantType[] SlotPlants =
        {
            PlantType.SunFlower,
            PlantType.PeaShooter,
            PlantType.IcePeaShooter,
            PlantType.Nut,
            PlantType.Papper,
            PlantType.Cherry,
        };

        public float PlantInterval = 0.14f;

        [Header("卡牌描边（Inspector 可调）")]
        [Tooltip("选中卡牌边缘发光宽度，越大越粗")]
        public float CardOutlineWidth = 10f;
        public Color CardOutlineColor = new Color(1f, 0.92f, 0.25f, 1f);

        public Text SunText;
        public RectTransform SunFlyTarget;

        struct Slot
        {
            public RectTransform Rt;
            public Image Di;
            public Image Icon;
            public Text Price;
            public PlantType Type;
        }

        readonly Slot[] _slots = new Slot[6];
        int _selected = -1;
        float _nextPlantTime;
        bool _plantingHeld;

        public bool HasSelection => _selected >= 0 && _selected < SlotPlants.Length;
        public PlantType SelectedPlant => HasSelection ? SlotPlants[_selected] : PlantType.SunFlower;

        void Awake()
        {
            Instance = this;
            ResolveRefs();
            RefreshPrices();
            RefreshSun();
            ApplyCardHighlight();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable()
        {
            Player2DStats.Changed += RefreshSun;
            RefreshSun();
            RefreshPrices();
        }

        void OnDisable()
        {
            Player2DStats.Changed -= RefreshSun;
        }

        public static UINack Ensure()
        {
            if (Instance != null) return Instance;
            var existing = Object.FindObjectOfType<UINack>(true);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            var go = GameObject.Find("UINack");
            if (go != null)
            {
                var ui = go.GetComponent<UINack>() ?? go.AddComponent<UINack>();
                Instance = ui;
                return ui;
            }

            GameObject prefab = null;
            try { prefab = Loaded.Load<GameObject>("UI/UINack"); } catch { /* ignore */ }
#if UNITY_EDITOR
            if (prefab == null)
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Game/Resources_moved/Prefabs/UI/UINack.prefab");
#endif
            var canvas = Object.FindObjectOfType<Canvas>();
            if (prefab != null && canvas != null)
            {
                var inst = Object.Instantiate(prefab, canvas.transform, false);
                inst.name = "UINack";
                var ui = inst.GetComponent<UINack>() ?? inst.AddComponent<UINack>();
                Instance = ui;
                return ui;
            }
            return null;
        }

        void ResolveRefs()
        {
            if (SunText == null)
            {
                var t = transform.Find("Center/tx_price");
                if (t != null) SunText = t.GetComponent<Text>();
            }
            if (SunFlyTarget == null && SunText != null)
                SunFlyTarget = SunText.rectTransform;

            var grid = transform.Find("Center/Grid");
            if (grid == null) return;
            for (int i = 0; i < 6; i++)
            {
                var card = grid.Find((i + 1).ToString());
                if (card == null) continue;
                var di = card.Find("di");
                var icon = card.Find("icon");
                var price = card.Find("tx_price");
                _slots[i] = new Slot
                {
                    Rt = card as RectTransform,
                    Di = di != null ? di.GetComponent<Image>() : null,
                    Icon = icon != null ? icon.GetComponent<Image>() : null,
                    Price = price != null ? price.GetComponent<Text>() : null,
                    Type = SlotPlants[i],
                };
                if (_slots[i].Icon != null)
                {
                    var sp = PlantUiIcons.Get(SlotPlants[i]);
                    if (sp != null) _slots[i].Icon.sprite = sp;
                }
            }
        }

        void Update()
        {
            if (Player2DStats.Instance != null && Player2DStats.Instance.IsDead)
            {
                ClearCardSelection();
                return;
            }
            if (Player2DVehicle.Instance != null && Player2DVehicle.Instance.IsDriving)
            {
                ClearCardSelection();
                return;
            }

            // 数字键 1-6 选卡；再按一次取消
            for (int i = 0; i < 6; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
                {
                    if (_selected == i) ClearCardSelection();
                    else SelectCard(i);
                }
            }

            if (Input.GetKeyDown(KeyCode.Escape))
                ClearCardSelection();

            TickPlanting();
        }

        void TickPlanting()
        {
            if (!HasSelection)
            {
                _plantingHeld = false;
                return;
            }

            // Alt 框选时不种植
            if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt))
                return;

            if (Input.GetMouseButtonDown(1))
            {
                _plantingHeld = true;
                _nextPlantTime = 0f;
            }
            if (Input.GetMouseButtonUp(1))
                _plantingHeld = false;

            if (!_plantingHeld || !Input.GetMouseButton(1))
                return;

            if (Time.unscaledTime < _nextPlantTime)
                return;

            if (TryPlantAtCursor(SelectedPlant))
                _nextPlantTime = Time.unscaledTime + Mathf.Max(0.05f, PlantInterval);
            else
                _nextPlantTime = Time.unscaledTime + 0.05f;
        }

        void SelectCard(int index)
        {
            _selected = index;
            ApplyCardHighlight();
        }

        public void ClearCardSelection()
        {
            _selected = -1;
            _plantingHeld = false;
            ApplyCardHighlight();
        }

        void ApplyCardHighlight()
        {
            OutlineHighlight.UiWidth = CardOutlineWidth;
            OutlineHighlight.DefaultColor = CardOutlineColor;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].Di == null) continue;
                OutlineHighlight.SetUiImage(_slots[i].Di, i == _selected, CardOutlineColor, CardOutlineWidth);
            }
        }

        void RefreshPrices()
        {
            ResolveRefs();
            var mgr = PlantManager.Instance ?? PlantManager.Ensure();
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].Price == null) continue;
                var tune = mgr != null ? mgr.GetTune(SlotPlants[i]) : null;
                int cost = tune != null ? tune.SunCost : 0;
                _slots[i].Price.text = cost.ToString();
            }
        }

        void RefreshSun()
        {
            ResolveRefs();
            if (SunText == null) return;
            var stats = Player2DStats.Instance;
            int sun = stats != null ? stats.Sun : 0;
            SunText.text = sun.ToString();
        }

        bool TryPlantAtCursor(PlantType type)
        {
            Vector2 worldPos = ScreenToWorld(Input.mousePosition);
            var mgr = PlantManager.Ensure();
            if (mgr != null && mgr.HasPlantAt(worldPos))
                return false;

            var tune = mgr != null ? mgr.GetTune(type) : null;
            int cost = tune != null ? Mathf.Max(0, tune.SunCost) : 0;
            var stats = Player2DStats.Instance;
            if (stats == null || !stats.TrySpendSun(cost))
                return false;

            int id = PlantSpawnApi.SpawnAt(type, worldPos);
            if (id < 0)
            {
                stats.AddSun(cost);
                return false;
            }
            return true;
        }

        /// <summary>小太阳飞向目标的屏幕坐标。</summary>
        public bool TryGetSunTargetScreenPos(out Vector3 screenPos)
        {
            ResolveRefs();
            var target = SunFlyTarget != null ? SunFlyTarget : (SunText != null ? SunText.rectTransform : null);
            if (target == null)
            {
                screenPos = default;
                return false;
            }
            screenPos = RectTransformUtility.WorldToScreenPoint(null, target.position);
            var canvas = target.GetComponentInParent<Canvas>();
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay && canvas.worldCamera != null)
                screenPos = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, target.position);
            return true;
        }

        static Vector2 ScreenToWorld(Vector2 screen)
        {
            var cam = Camera.main;
            if (cam == null) return screen;
            float z = Mathf.Abs(cam.transform.position.z);
            var w = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, z));
            return new Vector2(w.x, w.y);
        }
    }
}
