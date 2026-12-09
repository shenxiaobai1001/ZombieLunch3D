using Game.Player2D;
using Game.UI;
using UnityEngine;

namespace Game.Item
{
    public enum WorldItemKind
    {
        Food = 0,
        Gasoline = 1,
        Ammo = 2,
        Medicine = 3,
    }

    /// <summary>地面可拾取：食物 / 汽油 / 弹药 / 药品。</summary>
    [RequireComponent(typeof(CircleCollider2D))]
    public sealed class WorldItemPickup : MonoBehaviour
    {
        public WorldItemKind Kind = WorldItemKind.Food;
        public float Amount = 25f;
        public float MagnetRadius = 1.4f;

        public static readonly Color ColorMedicine = new Color(1f, 0.25f, 0.25f, 1f);
        public static readonly Color ColorAmmo = new Color(0.3f, 0.95f, 0.35f, 1f);
        public static readonly Color ColorFood = new Color(1f, 0.9f, 0.2f, 1f);
        public static readonly Color ColorGasoline = new Color(0.3f, 0.65f, 1f, 1f);

        bool _taken;

        public static WorldItemPickup Ensure(GameObject go, WorldItemKind kind, float amount)
        {
            if (go == null) return null;
            var pickup = go.GetComponent<WorldItemPickup>();
            if (pickup == null) pickup = go.AddComponent<WorldItemPickup>();
            pickup.Kind = kind;
            pickup.Amount = amount;
            pickup.EnsureTrigger();
            return pickup;
        }

        void Awake()
        {
            EnsureTrigger();
        }

        void EnsureTrigger()
        {
            var col = GetComponent<CircleCollider2D>();
            if (col == null) col = gameObject.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            if (col.radius < 0.2f) col.radius = 0.55f;
        }

        void Update()
        {
            if (_taken) return;
            var player = Player2DVehicle.Instance;
            if (player == null || player.IsDriving) return;
            float r = MagnetRadius;
            if (((Vector2)player.transform.position - (Vector2)transform.position).sqrMagnitude > r * r)
                return;
            Collect();
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (_taken || other == null) return;
            if (other.GetComponentInParent<Player2DVehicle>() == null &&
                other.GetComponentInParent<Player2DController>() == null)
                return;
            Collect();
        }

        void Collect()
        {
            if (_taken) return;
            var stats = Player2DStats.Instance;
            if (stats == null || stats.IsDead) return;
            _taken = true;

            string tip;
            Color color;
            switch (Kind)
            {
                case WorldItemKind.Gasoline:
                {
                    float gas = Mathf.Max(0f, Amount);
                    stats.AddGasoline(gas);
                    tip = $"汽油+{Mathf.RoundToInt(gas)}";
                    color = ColorGasoline;
                    break;
                }
                case WorldItemKind.Ammo:
                {
                    // 随机数量；若生成时已写入 Amount 则以其为中心抖动，否则默认区间
                    int gained = Amount > 0.5f
                        ? Mathf.Max(1, Mathf.RoundToInt(Amount * Random.Range(0.7f, 1.35f)))
                        : Random.Range(12, 36);
                    stats.AddAmmo(gained);
                    tip = $"弹药+{gained}";
                    color = ColorAmmo;
                    break;
                }
                case WorldItemKind.Medicine:
                {
                    // Amount = 恢复最大生命的百分比（20 / 40）
                    float pct = Mathf.Clamp(Amount, 0f, 100f);
                    float heal = stats.MaxHp * (pct / 100f);
                    stats.Heal(heal);
                    tip = $"恢复{Mathf.RoundToInt(pct)}%生命";
                    color = ColorMedicine;
                    break;
                }
                default:
                {
                    float food = Mathf.Max(0f, Amount);
                    stats.AddFood(food);
                    tip = $"恢复{Mathf.RoundToInt(food)}饥饿";
                    color = ColorFood;
                    break;
                }
            }

            UIHitItem.Show(tip, color);
            Destroy(gameObject);
        }
    }
}
