using Game.Player2D;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 显示玩家血量 / 食物 / 子弹 / 阳光。
    /// 节点约定：Hp、Food、Bullet 下各有 Slider；SunState/tx_price 显示 X数量。
    /// </summary>
    public sealed class UIPlayerState : MonoBehaviour
    {
        public static UIPlayerState Instance { get; private set; }

        [Header("滑条（可空，自动查找）")]
        public Slider HpSlider;
        public Slider FoodSlider;
        public Slider BulletSlider;

        [Header("阳光")]
        public Text SunText;
        public RectTransform SunIcon;

        [Header("可选绑定")]
        public Player2DStats Stats;

        void Awake()
        {
            Instance = this;
            ResolveRefs();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable()
        {
            Player2DStats.Changed += Refresh;
            Refresh();
        }

        void OnDisable()
        {
            Player2DStats.Changed -= Refresh;
        }

        void Start()
        {
            if (Stats == null)
                Stats = Player2DStats.Instance ?? FindObjectOfType<Player2DStats>();
            Refresh();
        }

        void ResolveRefs()
        {
            if (HpSlider == null)
                HpSlider = FindSlider("Hp");
            if (FoodSlider == null)
                FoodSlider = FindSlider("Food");
            if (BulletSlider == null)
                BulletSlider = FindSlider("Bullet");

            if (SunText == null)
            {
                var t = transform.Find("SunState/tx_price")
                        ?? transform.Find("V_Group/SunState/tx_price");
                if (t != null) SunText = t.GetComponent<Text>();
            }

            if (SunIcon == null)
            {
                var t = transform.Find("SunState/icon")
                        ?? transform.Find("V_Group/SunState/icon")
                        ?? transform.Find("SunState/IconBox/icon")
                        ?? transform.Find("V_Group/SunState/IconBox/icon")
                        ?? transform.Find("SunState/IconBox")
                        ?? transform.Find("V_Group/SunState/IconBox");
                if (t != null) SunIcon = t as RectTransform;
            }
        }

        Slider FindSlider(string rootName)
        {
            var root = transform.Find(rootName);
            if (root == null)
            {
                var vg = transform.Find("V_Group");
                if (vg != null) root = vg.Find(rootName);
            }
            if (root == null) return null;
            return root.GetComponentInChildren<Slider>(true);
        }

        public void Refresh()
        {
            ResolveRefs();
            if (Stats == null)
                Stats = Player2DStats.Instance ?? FindObjectOfType<Player2DStats>();
            if (Stats == null) return;

            // Mini UI Slider 默认 min=1 max=100；Stats 给的是 0~1，需映射到滑条区间
            SetSliderNormalized(HpSlider, Stats.Hp01);
            SetSliderNormalized(FoodSlider, Stats.Food01);
            SetSliderNormalized(BulletSlider, Stats.Ammo01);
            if (SunText != null) SunText.text = $"X{Stats.Sun}";
        }

        static void SetSliderNormalized(Slider slider, float t01)
        {
            if (slider == null) return;
            t01 = Mathf.Clamp01(t01);
            float v = Mathf.Lerp(slider.minValue, slider.maxValue, t01);
            slider.SetValueWithoutNotify(v);
        }

        /// <summary>小太阳归位目标：SunState/icon 的屏幕坐标。</summary>
        public bool TryGetSunIconScreenPos(out Vector3 screenPos)
        {
            ResolveRefs();
            if (SunIcon == null)
            {
                screenPos = default;
                return false;
            }

            screenPos = RectTransformUtility.WorldToScreenPoint(null, SunIcon.position);
            var canvas = SunIcon.GetComponentInParent<Canvas>();
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay && canvas.worldCamera != null)
                screenPos = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, SunIcon.position);
            return true;
        }
    }
}
