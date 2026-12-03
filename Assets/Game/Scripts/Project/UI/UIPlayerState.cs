using Game.Player2D;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 显示玩家血量 / 食物 / 子弹。
    /// 节点约定：Hp、Food、Bullet 下各有 Slider。
    /// </summary>
    public sealed class UIPlayerState : MonoBehaviour
    {
        [Header("滑条（可空，自动查找）")]
        public Slider HpSlider;
        public Slider FoodSlider;
        public Slider BulletSlider;

        [Header("可选绑定")]
        public Player2DStats Stats;

        void Awake()
        {
            ResolveRefs();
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
        }

        Slider FindSlider(string rootName)
        {
            var root = transform.Find(rootName);
            if (root == null) return null;
            return root.GetComponentInChildren<Slider>(true);
        }

        public void Refresh()
        {
            ResolveRefs();
            if (Stats == null)
                Stats = Player2DStats.Instance ?? FindObjectOfType<Player2DStats>();
            if (Stats == null) return;

            if (HpSlider != null) HpSlider.value = Stats.Hp01;
            if (FoodSlider != null) FoodSlider.value = Stats.Food01;
            if (BulletSlider != null) BulletSlider.value = Stats.Ammo01;
        }
    }
}
