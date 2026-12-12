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

        [Header("子弹（无上限，拾取累计）")]
        public int Ammo = 60;

        [Header("汽油（无上限，拾取累计）")]
        public float Gasoline = 80f;
        [Tooltip("开车时每秒耗油（按输入幅度缩放）")]
        public float GasolineDrainDrive = 2.5f;

        [Header("阳光")]
        public int MaxSun = 9999;
        public int Sun = 150;

        [Header("死亡")]
        public float RestartDelay = 0.8f;
        [Tooltip("Loaded 音效键：Assets/Game/Resources_moved/Media/ 下相对路径")]
        public string SfxDeath = "Game/玩家死亡";

        bool _dead;
        bool _restarting;
        bool _wasMoving;

        public float Hp01 => MaxHp > 0.01f ? Mathf.Clamp01(Hp / MaxHp) : 0f;
        public float Food01 => MaxFood > 0.01f ? Mathf.Clamp01(Food / MaxFood) : 0f;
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
            Hp = Mathf.Max(0f, Hp);
            Food = Mathf.Max(0f, Food);
            Gasoline = Mathf.Max(0f, Gasoline);
            // 开局阳光/弹药：优先用设置面板持久化的初始值
            Ammo = Mathf.Max(0, Game.UI.GameSettingsStore.GetStartAmmo(Ammo));
            Sun = Mathf.Clamp(Game.UI.GameSettingsStore.GetStartSun(Sun), 0, MaxSun);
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

        /// <summary>僵尸对玩家伤害（统一 ×3）。</summary>
        public void TakeZombieDamage(float amount)
        {
            TakeDamage(amount * 3f);
        }

        /// <summary>僵王冰/火球：固定扣除血量上限的 1/3。</summary>
        public void TakeBossBallHit()
        {
            TakeDamage(MaxHp / 3f);
        }

        public void Heal(float amount)
        {
            if (_dead || amount <= 0f) return;
            // 血量不设上限（UI 显示数字）
            float next = Mathf.Max(0f, Hp + amount);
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
            Ammo = Mathf.Max(0, Ammo + amount);
            Changed?.Invoke();
        }

        public void SetFood(float value)
        {
            Food = Mathf.Max(0f, value);
            Changed?.Invoke();
        }

        public void AddFood(float amount)
        {
            if (amount == 0f) return;
            // 食物不设上限（UI 显示数字）
            Food = Mathf.Max(0f, Food + amount);
            Changed?.Invoke();
        }

        public void AddGasoline(float amount)
        {
            if (amount == 0f) return;
            Gasoline = Mathf.Max(0f, Gasoline + amount);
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

            if (!string.IsNullOrEmpty(SfxDeath))
                Sound.PlaySound(SfxDeath, show_warn_log: false);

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
