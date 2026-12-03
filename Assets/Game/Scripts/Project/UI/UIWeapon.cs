using Game.Player2D;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 显示当前近战/枪械图标与名称。
    /// 监听 Player2DCombat.WeaponDisplayChanged。
    /// </summary>
    public sealed class UIWeapon : MonoBehaviour
    {
        [Header("节点")]
        public Image Icon_CurrentWeapon;
        public Text tx_name;

        [Header("图标（Assets/Model/UI/Icon）")]
        public Sprite IconMelee;
        public Sprite IconPistol;
        public Sprite IconShotgun;
        public Sprite IconSubmachinegun;

        [Header("名称")]
        public string NameMelee = "近战";
        public string NamePistol = "手枪";
        public string NameShotgun = "霰弹枪";
        public string NameSubmachinegun = "冲锋枪";

        [Header("可选绑定")]
        public Player2DCombat Combat;

        void Awake()
        {
            ResolveRefs();
        }

        void OnEnable()
        {
            Player2DCombat.WeaponDisplayChanged += OnWeaponDisplayChanged;
            RefreshFromCombat();
        }

        void OnDisable()
        {
            Player2DCombat.WeaponDisplayChanged -= OnWeaponDisplayChanged;
        }

        void Start()
        {
            RefreshFromCombat();
        }

        void ResolveRefs()
        {
            if (Icon_CurrentWeapon == null)
            {
                var t = transform.Find("Icon_CurrentWeapon");
                if (t != null) Icon_CurrentWeapon = t.GetComponent<Image>();
            }

            if (tx_name == null)
            {
                var t = transform.Find("Ammo/tx_name");
                if (t != null) tx_name = t.GetComponent<Text>();
            }
        }

        void RefreshFromCombat()
        {
            if (Combat == null)
                Combat = FindObjectOfType<Player2DCombat>();

            if (Combat != null)
                Apply(Combat.Stance, Combat.RangedWeapon);
        }

        void OnWeaponDisplayChanged(Player2DStance stance, Player2DRangedWeapon ranged)
        {
            Apply(stance, ranged);
        }

        public void Apply(Player2DStance stance, Player2DRangedWeapon ranged)
        {
            ResolveRefs();

            Sprite icon;
            string name;
            if (stance == Player2DStance.Melee)
            {
                icon = IconMelee;
                name = NameMelee;
            }
            else
            {
                switch (ranged)
                {
                    case Player2DRangedWeapon.Shoot2:
                        icon = IconShotgun;
                        name = NameShotgun;
                        break;
                    case Player2DRangedWeapon.Shoot3:
                        icon = IconSubmachinegun;
                        name = NameSubmachinegun;
                        break;
                    default:
                        icon = IconPistol;
                        name = NamePistol;
                        break;
                }
            }

            if (Icon_CurrentWeapon != null && icon != null)
                Icon_CurrentWeapon.sprite = icon;

            if (tx_name != null)
                tx_name.text = name;
        }
    }
}
