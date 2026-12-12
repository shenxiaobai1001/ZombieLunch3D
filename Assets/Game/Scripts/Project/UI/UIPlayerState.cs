using Game.Player2D;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 显示玩家血量 / 饥饿 / 弹药 / 汽油（数字，无上限显示）。
    /// 阳光改到 UINack/Center/tx_price。
    /// </summary>
    public sealed class UIPlayerState : MonoBehaviour
    {
        public static UIPlayerState Instance { get; private set; }

        [Header("数量文本")]
        public Text HpText;
        public Text FoodText;
        public Text AmmoText;
        public Text GasolineText;

        [Header("兼容旧滑条（自动隐藏）")]
        public Slider HpSlider;
        public Slider FoodSlider;
        public Slider BulletSlider;
        public Slider GasolineSlider;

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
            if (HpText == null) HpText = FindText("tx_Hp");
            if (FoodText == null) FoodText = FindText("tx_Food");
            if (AmmoText == null) AmmoText = FindText("tx_ammo");
            if (GasolineText == null) GasolineText = FindText("tx_gasoline");

            if (HpSlider == null)
                HpSlider = FindSlider("Hp") ?? FindSlider("food");
            if (FoodSlider == null)
                FoodSlider = FindSlider("Food") ?? FindSlider("food (1)");
            if (BulletSlider == null)
                BulletSlider = FindSlider("Bullet") ?? FindSlider("food (2)");
            if (GasolineSlider == null)
                GasolineSlider = FindSlider("Gasoline")
                                ?? FindSlider("Gas")
                                ?? FindSlider("food (3)");

            HideSliderVisual(HpSlider);
            HideSliderVisual(FoodSlider);
            HideSliderVisual(BulletSlider);
            HideSliderVisual(GasolineSlider);

            // 旧阳光节点若还在，隐藏
            var oldSun = transform.Find("SunState") ?? transform.Find("V_Group/SunState");
            if (oldSun != null)
                oldSun.gameObject.SetActive(false);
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

        static void HideSliderVisual(Slider slider)
        {
            if (slider == null) return;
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

            if (HpText != null)
                HpText.text = Mathf.CeilToInt(Stats.Hp).ToString();
            if (FoodText != null)
                FoodText.text = Mathf.CeilToInt(Stats.Food).ToString();
            if (AmmoText != null)
                AmmoText.text = Stats.Ammo.ToString();
            if (GasolineText != null)
                GasolineText.text = Mathf.CeilToInt(Stats.Gasoline).ToString();
        }

        /// <summary>兼容旧调用：转发到 UINack 阳光目标。</summary>
        public bool TryGetSunIconScreenPos(out Vector3 screenPos)
        {
            if (UINack.Instance != null && UINack.Instance.TryGetSunTargetScreenPos(out screenPos))
                return true;
            screenPos = default;
            return false;
        }
    }
}
