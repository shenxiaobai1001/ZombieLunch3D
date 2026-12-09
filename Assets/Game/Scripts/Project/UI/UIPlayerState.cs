using Game.Player2D;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 显示玩家血量 / 饥饿 / 子弹 / 汽油 / 阳光。
    /// 血量、饥饿仍用 Slider；弹药、汽油用数量文本（tx_ammo / tx_gasoline）。
    /// </summary>
    public sealed class UIPlayerState : MonoBehaviour
    {
        public static UIPlayerState Instance { get; private set; }

        [Header("滑条（血量/饥饿）")]
        public Slider HpSlider;
        public Slider FoodSlider;

        [Header("数量文本（弹药/汽油）")]
        public Text AmmoText;
        public Text GasolineText;

        [Header("兼容旧绑定（可空）")]
        public Slider BulletSlider;
        public Slider GasolineSlider;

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
                HpSlider = FindSlider("Hp") ?? FindSlider("food");
            if (FoodSlider == null)
                FoodSlider = FindSlider("Food") ?? FindSlider("food (1)");

            if (AmmoText == null)
                AmmoText = FindText("tx_ammo");
            if (GasolineText == null)
                GasolineText = FindText("tx_gasoline");

            // 旧滑条若还在，关掉以免挡数量文本
            if (BulletSlider == null)
                BulletSlider = FindSlider("Bullet") ?? FindSlider("food (2)");
            if (GasolineSlider == null)
                GasolineSlider = FindSlider("Gasoline")
                                ?? FindSlider("Gas")
                                ?? FindSlider("food (3)")
                                ?? FindNthPlayerStateSlider(3);
            HideSliderVisual(BulletSlider);
            HideSliderVisual(GasolineSlider);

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

        Text FindText(string rootName)
        {
            var root = transform.Find(rootName);
            if (root == null)
            {
                var ps = transform.Find("PlayerState");
                if (ps != null) root = ps.Find(rootName);
            }
            if (root == null)
            {
                var all = GetComponentsInChildren<Text>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null && all[i].name == rootName)
                        return all[i];
                }
                return null;
            }
            return root.GetComponent<Text>() ?? root.GetComponentInChildren<Text>(true);
        }

        Slider FindSlider(string rootName)
        {
            var root = transform.Find(rootName);
            if (root == null)
            {
                var vg = transform.Find("V_Group");
                if (vg != null) root = vg.Find(rootName);
            }
            if (root == null)
            {
                var ps = transform.Find("PlayerState");
                if (ps != null) root = ps.Find(rootName);
            }
            if (root == null) return null;
            return root.GetComponentInChildren<Slider>(true);
        }

        Slider FindNthPlayerStateSlider(int index)
        {
            var ps = transform.Find("PlayerState");
            if (ps == null) return null;
            var sliders = ps.GetComponentsInChildren<Slider>(true);
            if (sliders == null || index < 0 || index >= sliders.Length) return null;
            return sliders[index];
        }

        static void HideSliderVisual(Slider slider)
        {
            if (slider == null) return;
            // 保留节点（布局），只关显示
            var cg = slider.GetComponent<CanvasGroup>();
            if (cg == null) cg = slider.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.blocksRaycasts = false;
            cg.interactable = false;
        }

        public void Refresh()
        {
            ResolveRefs();
            if (Stats == null)
                Stats = Player2DStats.Instance ?? FindObjectOfType<Player2DStats>();
            if (Stats == null) return;

            SetSliderNormalized(HpSlider, Stats.Hp01);
            SetSliderNormalized(FoodSlider, Stats.Food01);

            if (AmmoText != null)
                AmmoText.text = Stats.Ammo.ToString();
            if (GasolineText != null)
                GasolineText.text = Mathf.CeilToInt(Stats.Gasoline).ToString();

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
