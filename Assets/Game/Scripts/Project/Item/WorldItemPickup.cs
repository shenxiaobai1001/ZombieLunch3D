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
            switch (Kind)
            {
                case WorldItemKind.Gasoline:
                    stats.AddGasoline(Amount);
                    tip = "拾取汽油";
                    break;
                case WorldItemKind.Ammo:
                    stats.AddAmmo(Mathf.Max(1, Mathf.RoundToInt(Amount)));
                    tip = "拾取弹药";
                    break;
                case WorldItemKind.Medicine:
                    // Amount = 恢复最大生命的百分比（20 / 40）
                    float heal = stats.MaxHp * (Mathf.Clamp(Amount, 0f, 100f) / 100f);
                    stats.Heal(heal);
                    tip = "拾取药品";
                    break;
                default:
                    stats.AddFood(Amount);
                    tip = "拾取食物";
                    break;
            }

            UIHitItem.Show(tip);
            Destroy(gameObject);
        }
    }
}
