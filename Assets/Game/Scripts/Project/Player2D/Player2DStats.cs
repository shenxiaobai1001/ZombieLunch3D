using System;
using System.Collections;
using Game.Scripts.Main;
using UnityEngine;

namespace Game.Player2D
{
    /// <summary>玩家数值：血量 / 饥饿 / 子弹 / 汽油 / 阳光。</summary>
    public sealed class Player2DStats : MonoBehaviour
    {
        public static Player2DStats Instance { get; private set; }

        public static event Action Changed;
        public static event Action Died;

        [Header("血量")]
        public float MaxHp = 100f;
        public float Hp = 100f;

        [Header("饥饿")]
        public float MaxFood = 100f;
        public float Food = 100f;
        [Tooltip("静止时每秒消耗")]
        public float FoodDrainIdle = 0.175f;
        [Tooltip("移动时额外每秒消耗")]
        public float FoodDrainMove = 0.45f;
        [Tooltip("饥饿为 0 时的移速倍率")]
        public float MinMoveSpeedMul = 0.25f;

        [Header("子弹")]
        public int MaxAmmo = 120;
        public int Ammo = 60;

        [Header("汽油")]
        public float MaxGasoline = 100f;
        public float Gasoline = 80f;
        [Tooltip("开车时每秒耗油（按输入幅度缩放）")]
        public float GasolineDrainDrive = 2.5f;

        [Header("阳光")]
        public int MaxSun = 9999;
        public int Sun = 150;

        [Header("死亡")]
        public float RestartDelay = 0.8f;

        bool _dead;
        bool _restarting;
        bool _wasMoving;

        public float Hp01 => MaxHp > 0.01f ? Mathf.Clamp01(Hp / MaxHp) : 0f;
        public float Food01 => MaxFood > 0.01f ? Mathf.Clamp01(Food / MaxFood) : 0f;
        public float Ammo01 => MaxAmmo > 0 ? Mathf.Clamp01(Ammo / (float)MaxAmmo) : 0f;
        public float Gasoline01 => MaxGasoline > 0.01f ? Mathf.Clamp01(Gasoline / MaxGasoline) : 0f;
        public bool IsDead => _dead;

        /// <summary>饥饿影响步行速度：满饥饿=1，空饥饿=MinMoveSpeedMul。</summary>
        public float MoveSpeedMul
        {
            get
            {
                if (Food <= 0.01f) return MinMoveSpeedMul;
                return Mathf.Lerp(MinMoveSpeedMul, 1f, Food01);
            }
        }

        public bool HasGasoline => Gasoline > 0.01f;

        void Awake()
        {
            Instance = this;
            Hp = Mathf.Clamp(Hp, 0f, MaxHp);
            Food = Mathf.Clamp(Food, 0f, MaxFood);
            Ammo = Mathf.Clamp(Ammo, 0, MaxAmmo);
            Gasoline = Mathf.Clamp(Gasoline, 0f, MaxGasoline);
            Sun = Mathf.Clamp(Sun, 0, MaxSun);
            _dead = false;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (_dead) return;
            TickFoodDrain(Time.deltaTime);
        }

        public void NotifyMoving(bool moving)
        {
            _wasMoving = moving;
        }

        void TickFoodDrain(float dt)
        {
            if (dt <= 0f) return;
            float drain = FoodDrainIdle;
            if (_wasMoving) drain += FoodDrainMove;
            if (drain <= 0f) return;
            float next = Mathf.Max(0f, Food - drain * dt);
            if (Mathf.Abs(next - Food) < 0.0001f) return;
            Food = next;
            Changed?.Invoke();
        }

        public static Player2DStats EnsureOn(GameObject player)
        {
            if (Instance != null) return Instance;
            if (player == null) return null;
            var s = player.GetComponent<Player2DStats>();
            if (s == null) s = player.AddComponent<Player2DStats>();
            return s;
        }

        public void TakeDamage(float amount)
        {
            if (_dead || amount <= 0f) return;
            Hp = Mathf.Max(0f, Hp - amount);
            Changed?.Invoke();
            if (Hp <= 0f)
                Kill();
        }

        public void Heal(float amount)
        {
            if (_dead || amount <= 0f) return;
            float next = Mathf.Min(MaxHp, Hp + amount);
            if (Mathf.Abs(next - Hp) < 0.0001f) return;
            Hp = next;
            Changed?.Invoke();
        }

        public bool TryConsumeAmmo(int amount = 1)
        {
            if (amount <= 0) return true;
            if (Ammo < amount) return false;
            Ammo -= amount;
            Changed?.Invoke();
            return true;
        }

        public void AddAmmo(int amount)
        {
            if (amount == 0) return;
            Ammo = Mathf.Clamp(Ammo + amount, 0, MaxAmmo);
            Changed?.Invoke();
        }

        public void SetFood(float value)
        {
            Food = Mathf.Clamp(value, 0f, MaxFood);
            Changed?.Invoke();
        }

        public void AddFood(float amount)
        {
            if (amount == 0f) return;
            Food = Mathf.Clamp(Food + amount, 0f, MaxFood);
            Changed?.Invoke();
        }

        public void AddGasoline(float amount)
        {
            if (amount == 0f) return;
            Gasoline = Mathf.Clamp(Gasoline + amount, 0f, MaxGasoline);
            Changed?.Invoke();
        }

        public bool TryConsumeGasoline(float amount)
        {
            if (amount <= 0f) return true;
            if (Gasoline <= 0f) return false;
            Gasoline = Mathf.Max(0f, Gasoline - amount);
            Changed?.Invoke();
            return Gasoline > 0f;
        }

        public bool TrySpendSun(int amount)
        {
            if (amount <= 0) return true;
            if (Sun < amount) return false;
            Sun -= amount;
            Changed?.Invoke();
            return true;
        }

        public void AddSun(int amount)
        {
            if (amount == 0) return;
            Sun = Mathf.Clamp(Sun + amount, 0, MaxSun);
            Changed?.Invoke();
        }

        void Kill()
        {
            if (_dead) return;
            _dead = true;
            Died?.Invoke();
            Changed?.Invoke();

            var body = GetComponent<Rigidbody2D>();
            if (body != null) body.velocity = Vector2.zero;

            var combat = GetComponent<Player2DCombat>();
            if (combat != null) combat.enabled = false;
            var ctrl = GetComponent<Player2DController>();
            if (ctrl != null) ctrl.enabled = false;

            if (!_restarting)
                StartCoroutine(RestartGame());
        }

        IEnumerator RestartGame()
        {
            _restarting = true;
            yield return new WaitForSeconds(RestartDelay);
            yield return YooUpdateManager.OnStartLoadMainScene();
        }
    }
}
