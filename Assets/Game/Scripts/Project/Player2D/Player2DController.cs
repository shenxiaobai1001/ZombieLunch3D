using Game.CityMap;
using Game.UI;
using UnityEngine;

namespace Game.Player2D
{
    /// <summary>
    /// 2D 玩家：上半身朝瞄准；下半身默认朝移动方向。
    /// 仅当移动与瞄准反向时，腿跟上半身同向并切到倒走动画（RunBack）。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class Player2DController : MonoBehaviour
    {
        public float MoveSpeed = 18f;
        public string HorizontalAxis = "Horizontal";
        public string VerticalAxis = "Vertical";

        [Header("动画（上下半身）")]
        public Animator BodyAnimator;
        public Animator LegAnimator;
        [Tooltip("兼容旧字段，优先用 BodyAnimator")]
        public Animator Animator;
        public float IdleAnimSpeed = 0f;
        public float MoveAnimSpeed = 1.5f;
        [Tooltip("射击动画基准时长（秒，speed=1 时）；用于按射速缩放")]
        public float ShootAtkBaseDuration = 0.42f;
        [Tooltip("移动与瞄准点积低于此值视为反向（八向约 -0.7 为斜对向，-1 为正对向）")]
        public float BackpedalDotThreshold = -0.5f;

        static readonly int MoveXHash = Animator.StringToHash("MoveX");
        static readonly int MoveYHash = Animator.StringToHash("MoveY");
        static readonly int SpeedHash = Animator.StringToHash("Speed");
        static readonly int AttackHash = Animator.StringToHash("Attack");
        static readonly int WeaponHash = Animator.StringToHash("Weapon");
        static readonly int BackwardsHash = Animator.StringToHash("Backwards");

        static readonly string[] MoveStateNames =
        {
            "MeleeMove", "Shoot1Move", "Shoot2Move", "Shoot3Move"
        };

        Rigidbody2D _body;
        Vector2 _aimDir = Vector2.down;
        Vector2 _moveDir = Vector2.down;
        Vector2 _legDir = Vector2.down;
        bool _legBackwards;
        int _weapon = 0;
        float _attackPlaySpeed = 1.5f;
        Camera _cam;
        SpriteRenderer _bodySr;
        SpriteRenderer _legSr;

        /// <summary>上半身朝向（瞄准八方向）——枪口挂点/近战用。</summary>
        public Vector2 Facing => _aimDir;

        /// <summary>下半身当前朝向（通常为移动向；倒走时与瞄准同向）。</summary>
        public Vector2 MoveFacing => _legDir;

        public int WeaponMode => _weapon;

        void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _body.gravityScale = 0f;
            _body.freezeRotation = true;
            _body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            _body.interpolation = RigidbodyInterpolation2D.Interpolate;

            Player2DStats.EnsureOn(gameObject);
            if (GetComponent<Player2DVehicle>() == null)
                gameObject.AddComponent<Player2DVehicle>();

            // 根下多余的 Body/Leg（SplitAnim 误加）关掉，真正角色在 PlayerSprite
            DisableRedundantRootParts();

            ResolveAnimators();
            ResolveSpriteRenderers();
            EnsurePlayerShadow();
            ApplyWeaponToAnimator(forcePose: true);
            PushBody(_aimDir, 0f, IdleAnimSpeed);
            PushLeg(_legDir, 0f, IdleAnimSpeed, _legBackwards);
            ApplyYSorting();
        }

        void EnsurePlayerShadow()
        {
            var shadow = GetComponent<Player2DShadow>();
            if (shadow == null)
                shadow = gameObject.AddComponent<Player2DShadow>();
            shadow.enabled = true;
            if (shadow.ShadowRoot == null)
            {
                var t = transform.Find("Shadow");
                if (t != null) shadow.ShadowRoot = t;
            }
            if (shadow.ShadowRoot != null)
                shadow.ShadowRoot.gameObject.SetActive(true);
        }

        void Start()
        {
            EnsureUiHooks();
        }

        static void EnsureUiHooks()
        {
            if (Object.FindObjectOfType<UIPlayerState>() == null)
            {
                var go = GameObject.Find("UIPlayerState");
                if (go != null) go.AddComponent<UIPlayerState>();
            }
            if (UISight.Instance == null && Object.FindObjectOfType<UISight>() == null)
            {
                var go = GameObject.Find("UISight");
                if (go != null) go.AddComponent<UISight>();
            }
            // 旧环形选卡停用，改用底部 UINack 卡槽
            UICard.DisableRingUi();
            UINack.Ensure();
            Plant.PlantBoxSelect.Ensure();
            UIHit.Ensure();
            UIHitItem.Ensure();
            UIGameHit.Ensure();
            UITime.Ensure();
            UIGameSettings.Ensure();
            CityMap.IndoorOutdoorManager.Ensure();

            // 死亡重开等路径若黑幕仍合拢，进 Main 后拉开
            var curtains = SceneCurtainTransition.Instance;
            if (curtains != null && curtains.IsClosed && !curtains.IsBusy)
                curtains.StartCoroutine(curtains.PlayOpen());

            // 兜底：已在主场景时确保 BGM 在播（死亡重开 / 直接进 Main）
            if (string.IsNullOrEmpty(Sound.PlayingMusicName) || !Sound.hasPlayMusic)
                Sound.PlayMusic("Game/背景bgm", show_warn_log: false, loop: true);
        }

        void DisableRedundantRootParts()
        {
            var spriteRoot = transform.Find("PlayerSprite");
            if (spriteRoot != null && !spriteRoot.gameObject.activeSelf)
                spriteRoot.gameObject.SetActive(true);

            // 仅禁用根节点直属 Body/Leg，不动 PlayerSprite / Shadow 下的
            for (int i = 0; i < transform.childCount; i++)
            {
                var c = transform.GetChild(i);
                if (c.name != "Body" && c.name != "Leg") continue;
                if (c.gameObject.activeSelf)
                    c.gameObject.SetActive(false);
            }
        }

        void ResolveAnimators()
        {
            var spriteRoot = transform.Find("PlayerSprite");
            if (BodyAnimator == null && spriteRoot != null)
            {
                var t = spriteRoot.Find("Body");
                if (t != null) BodyAnimator = t.GetComponent<Animator>();
            }
            if (LegAnimator == null && spriteRoot != null)
            {
                var t = spriteRoot.Find("Leg");
                if (t != null) LegAnimator = t.GetComponent<Animator>();
            }
            if (BodyAnimator == null)
            {
                var t = transform.Find("Body");
                if (t != null) BodyAnimator = t.GetComponent<Animator>();
            }
            if (LegAnimator == null)
            {
                var t = transform.Find("Leg");
                if (t != null) LegAnimator = t.GetComponent<Animator>();
            }
            if (BodyAnimator == null && Animator != null)
                BodyAnimator = Animator;
            if (Animator == null)
                Animator = BodyAnimator != null ? BodyAnimator : GetComponent<Animator>();
        }

        void Update()
        {
            if (IsDriving())
            {
                ApplyYSorting();
                return;
            }
            UpdateAimFromMouse();
            ApplyYSorting();
        }

        void FixedUpdate()
        {
            if (IsDriving())
            {
                // 驾驶时由 CarVehicle 写 velocity；这里只把腿/身动画压到静止
                PushBody(_aimDir, 0f, IdleAnimSpeed);
                PushLeg(_legDir, 0f, IdleAnimSpeed, _legBackwards);
                return;
            }

            float x = Input.GetAxisRaw(HorizontalAxis);
            float y = Input.GetAxisRaw(VerticalAxis);
            var input = new Vector2(x, y);
            if (input.sqrMagnitude > 1f)
                input.Normalize();

            float speedMul = 1f;
            var stats = Player2DStats.Instance;
            if (stats != null)
            {
                speedMul = stats.MoveSpeedMul;
                stats.NotifyMoving(input.sqrMagnitude > 0.01f);
            }

            _body.velocity = input * (MoveSpeed * speedMul);
            UpdateAnimation(input);
        }

        void ResolveSpriteRenderers()
        {
            if (_bodySr == null && BodyAnimator != null)
                _bodySr = BodyAnimator.GetComponent<SpriteRenderer>();
            if (_legSr == null && LegAnimator != null)
                _legSr = LegAnimator.GetComponent<SpriteRenderer>();
            if (_bodySr == null || _legSr == null)
            {
                var spriteRoot = transform.Find("PlayerSprite");
                if (_bodySr == null && spriteRoot != null)
                {
                    var t = spriteRoot.Find("Body");
                    if (t != null) _bodySr = t.GetComponent<SpriteRenderer>();
                }
                if (_legSr == null && spriteRoot != null)
                {
                    var t = spriteRoot.Find("Leg");
                    if (t != null) _legSr = t.GetComponent<SpriteRenderer>();
                }
            }
        }

        void ApplyYSorting()
        {
            if (_bodySr == null && _legSr == null)
                ResolveSpriteRenderers();
            float y = transform.position.y;
            CityMapSorting.ApplySprite(_legSr, CityMapSorting.OrderPlayer, y, 1);
            CityMapSorting.ApplySprite(_bodySr, CityMapSorting.OrderPlayer, y, 2);
        }

        static bool IsDriving()
        {
            return Player2DVehicle.Instance != null && Player2DVehicle.Instance.IsDriving;
        }

        void UpdateAimFromMouse()
        {
            Vector2 aim;
            if (UISight.Instance != null)
            {
                aim = UISight.Instance.AimDirFrom(transform.position);
            }
            else
            {
                if (_cam == null) _cam = Camera.main;
                if (_cam == null) return;
                var sp = Input.mousePosition;
                float z = Mathf.Abs(_cam.transform.position.z);
                var w = _cam.ScreenToWorldPoint(new Vector3(sp.x, sp.y, z));
                aim = ((Vector2)w - (Vector2)transform.position);
                if (aim.sqrMagnitude < 0.0001f) return;
                aim.Normalize();
            }

            _aimDir = SnapToEightDir(aim);
        }

        void UpdateAnimation(Vector2 input)
        {
            float moveSpeed = input.magnitude;
            if (moveSpeed > 0.01f)
                _moveDir = SnapToEightDir(input);

            bool bodyAttacking = IsBodyAttacking();
            float bodySpeed = bodyAttacking
                ? _attackPlaySpeed
                : (moveSpeed > 0.01f ? MoveAnimSpeed : IdleAnimSpeed);

            // 默认腿朝前进方向；仅与瞄准反向时腿跟上半身同向并播倒走
            // 停下时保持倒退时的腿朝向/倒走状态，不切回
            float legSpeed = IdleAnimSpeed;
            if (moveSpeed > 0.01f)
            {
                float align = Vector2.Dot(_moveDir, _aimDir);
                _legBackwards = align <= BackpedalDotThreshold;
                _legDir = _legBackwards ? _aimDir : _moveDir;
                legSpeed = MoveAnimSpeed;
            }

            PushBody(_aimDir, moveSpeed, bodySpeed);
            PushLeg(_legDir, moveSpeed, legSpeed, _legBackwards);
        }

        void PushBody(Vector2 dir, float speed, float playSpeed)
        {
            ApplyAnimator(BodyAnimator, dir, speed, playSpeed, backwards: false);
        }

        void PushLeg(Vector2 dir, float speed, float playSpeed, bool backwards)
        {
            ApplyAnimator(LegAnimator, dir, speed, playSpeed, backwards);
        }

        static void ApplyAnimator(Animator anim, Vector2 dir, float speed, float playSpeed, bool backwards)
        {
            if (anim == null || anim.runtimeAnimatorController == null) return;
            anim.SetFloat(MoveXHash, dir.x);
            anim.SetFloat(MoveYHash, dir.y);
            anim.SetFloat(SpeedHash, speed);
            // 倒走用独立 RunBack 片段，不用负 speed（精灵 BlendTree 会卡住）
            if (HasBool(anim, BackwardsHash))
                anim.SetBool(BackwardsHash, backwards);
            anim.speed = playSpeed;
        }

        static bool HasBool(Animator anim, int hash)
        {
            for (int i = 0; i < anim.parameterCount; i++)
            {
                var p = anim.GetParameter(i);
                if (p.nameHash == hash && p.type == AnimatorControllerParameterType.Bool)
                    return true;
            }
            return false;
        }

        bool IsBodyAttacking()
        {
            if (BodyAnimator == null || !BodyAnimator.isActiveAndEnabled) return false;
            var info = BodyAnimator.GetCurrentAnimatorStateInfo(0);
            if (IsAttackState(info)) return true;
            if (BodyAnimator.IsInTransition(0))
            {
                var next = BodyAnimator.GetNextAnimatorStateInfo(0);
                if (IsAttackState(next)) return true;
            }
            return false;
        }

        static bool IsAttackState(AnimatorStateInfo info)
        {
            return info.IsName("MeleeAtk")
                || info.IsName("Shoot1Atk")
                || info.IsName("Shoot2Atk")
                || info.IsName("Shoot3Atk");
        }

        public void SetWeaponMode(int weapon)
        {
            _weapon = Mathf.Clamp(weapon, 0, 3);
            ApplyWeaponToAnimator(forcePose: true);
        }

        void ApplyWeaponToAnimator(bool forcePose)
        {
            if (BodyAnimator == null || BodyAnimator.runtimeAnimatorController == null) return;
            BodyAnimator.SetInteger(WeaponHash, _weapon);
            BodyAnimator.SetFloat(MoveXHash, _aimDir.x);
            BodyAnimator.SetFloat(MoveYHash, _aimDir.y);

            if (!forcePose) return;
            if (IsBodyAttacking()) return;
            string state = MoveStateNames[Mathf.Clamp(_weapon, 0, MoveStateNames.Length - 1)];
            float prevSpeed = BodyAnimator.speed;
            BodyAnimator.speed = 1f;
            BodyAnimator.Play(state, 0, 0f);
            BodyAnimator.Update(0f);
            BodyAnimator.speed = prevSpeed > 0.01f ? prevSpeed : IdleAnimSpeed;
        }

        public void PlayAttack(float playSpeed = -1f)
        {
            if (BodyAnimator == null || BodyAnimator.runtimeAnimatorController == null)
            {
                Debug.LogWarning("[Player2D] BodyAnimator 未就绪，无法播攻击动画", this);
                return;
            }

            _attackPlaySpeed = playSpeed > 0.01f ? playSpeed : MoveAnimSpeed;

            ApplyWeaponToAnimator(forcePose: false);
            BodyAnimator.SetFloat(MoveXHash, _aimDir.x);
            BodyAnimator.SetFloat(MoveYHash, _aimDir.y);
            BodyAnimator.speed = _attackPlaySpeed;
            BodyAnimator.ResetTrigger(AttackHash);
            BodyAnimator.SetTrigger(AttackHash);
            BodyAnimator.Update(0f);
        }

        public void PlayMeleeAttack()
        {
            SetWeaponMode(0);
            PlayAttack(MoveAnimSpeed);
        }

        public void PlayShootAttack(int shootWeapon)
        {
            PlayShootAttack(shootWeapon, -1f);
        }

        public void PlayShootAttack(int shootWeapon, float fireInterval)
        {
            SetWeaponMode(shootWeapon);
            float speed = MoveAnimSpeed;
            if (fireInterval > 0.01f)
            {
                float baseDur = Mathf.Max(0.12f, ShootAtkBaseDuration);
                speed = Mathf.Clamp(baseDur / fireInterval, MoveAnimSpeed, 5f);
            }
            PlayAttack(speed);
        }

        public static Vector2 SnapToEightDir(Vector2 input)
        {
            if (input.sqrMagnitude < 0.0001f)
                return Vector2.down;

            float angle = Mathf.Atan2(input.y, input.x);
            float step = Mathf.PI / 4f;
            int index = Mathf.RoundToInt(angle / step);
            float snapped = index * step;
            return new Vector2(Mathf.Cos(snapped), Mathf.Sin(snapped)).normalized;
        }
    }
}
