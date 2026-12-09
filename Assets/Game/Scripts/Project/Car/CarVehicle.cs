using System.Collections.Generic;
using Game.CityMap;
using Game.Common;
using Game.Player2D;
using Game.Zombie;
using UnityEngine;

namespace Game.Car
{
    /// <summary>
    /// 顶视车辆：停放时按 F 上车；驾驶时 WASD 移动并按最短路径切换朝向序列帧。
    /// 角度约定：文件夹 0=车头朝下；角度增大为逆时针（15=右下偏 15°，与素材一致）。
    /// </summary>
    public sealed class CarVehicle : MonoBehaviour
    {
        public const int AngleCount = 24;
        public const float AngleStep = 15f;

        [Header("视觉")]
        public SpriteRenderer Renderer;
        public Transform VisualRoot;
        [System.NonSerialized] public Sprite[][] AngleFrames;
        [Tooltip("序列化用：Awake 时灌入 AngleFrames")]
        public CarAngleClip[] AngleClips;
        public float AnimFps = 12f;
        public int SortingOrder = CityMapSorting.OrderCar;

        [Header("驾驶")]
        public float DriveSpeed = 26f;
        public float TurnStepInterval = 0.035f;
        public float BobAmplitude = 0.08f;
        public float BobFrequency = 9f;

        [Header("交互")]
        [Tooltip("玩家中心到车体碰撞体表面的最大距离（贴着车即可上车）")]
        public float EnterRange = 2.2f;
        public KeyCode InteractKey = KeyCode.F;
        public Transform PromptRoot;
        public TextMesh PromptLabel;
        public string PromptText = "按F上车";
        public Vector3 PromptOffset = new Vector3(0f, 2.4f, 0f);

        [Header("撞击僵尸（范围直接用车上 BoxCollider2D）")]
        public float HitDamage = 3f;
        public float HitKnockback = 32f;
        public float PushKnockback = 18f;
        [Tooltip("首次命中额外瞬间位移（世界单位）")]
        public float HitLaunchDistance = 2.4f;
        [Tooltip("持续重叠时每秒硬挤开距离")]
        public float PushSeparateSpeed = 14f;

        [Header("音效")]
        public bool EnableSfx = true;
        [Tooltip("上车时播放（一次性）")]
        public string SfxEngineStart = "Game/发动引擎";
        [Tooltip("车上静止时循环")]
        public string SfxIdle = "Game/汽车空转";
        [Tooltip("行驶时循环")]
        public string SfxDrive = "Game/行驶";

        [Header("碰撞（子物体 Collision，只负责跟车头旋转；大小/偏移请在子物体上调）")]
        public Transform CollisionRoot;

        public bool IsOccupied { get; private set; }
        public Player2DVehicle Driver { get; private set; }

        /// <summary>车体碰撞体（在 Collision 子物体上）。</summary>
        public Collider2D BodyCollider { get; private set; }

        int _displayIndex;
        int _targetIndex;
        float _turnTimer;
        float _animTime;
        int _animFrame;
        Vector2 _lastMoveDir = Vector2.down;
        readonly HashSet<int> _touchingZombies = new HashSet<int>();
        readonly HashSet<int> _scratchTouch = new HashSet<int>();
        Transform _cam;
        bool _promptVisible;
        Rigidbody2D _rb;
        bool _driveLoopPlaying;

        void Awake()
        {
            EnsureVisual();
            EnsurePrompt();
            EnsureBodyCollision();
            if (AngleClips == null || AngleClips.Length == 0)
                CarSpriteLoader.TryFillClips(this);
            RebuildAngleFramesFromClips();
            ApplyFrame(force: true);
            SetPromptVisible(false);
            SetParkedCollision(true);
        }

        void OnEnable()
        {
            CarRegistry.Register(this);
        }

        void OnDisable()
        {
            CarRegistry.Unregister(this);
            StopDriveAudio();
            // 父节点 CarPos 正在 Activate/Deactivate 时不能 SetParent，改走软脱离
            if (!IsOccupied) return;
            var driver = Driver;
            IsOccupied = false;
            Driver = null;
            _touchingZombies.Clear();
            if (driver != null)
                driver.NotifyCarDisabled(this);
        }

        public void RebuildAngleFramesFromClips()
        {
            if (AngleClips == null || AngleClips.Length == 0) return;
            AngleFrames = new Sprite[AngleCount][];
            for (int i = 0; i < AngleClips.Length; i++)
            {
                var clip = AngleClips[i];
                if (clip == null || clip.Frames == null || clip.Frames.Length == 0) continue;
                int ang = ((clip.AngleDeg % 360) + 360) % 360;
                int idx = ang / 15;
                if (idx < 0 || idx >= AngleCount) continue;
                AngleFrames[idx] = clip.Frames;
            }
        }

        void EnsureVisual()
        {
            if (VisualRoot == null)
            {
                var t = transform.Find("Visual");
                if (t == null)
                {
                    var go = new GameObject("Visual");
                    go.transform.SetParent(transform, false);
                    t = go.transform;
                }
                VisualRoot = t;
            }

            if (Renderer == null)
                Renderer = VisualRoot.GetComponent<SpriteRenderer>();
            if (Renderer == null)
                Renderer = VisualRoot.gameObject.AddComponent<SpriteRenderer>();

            SpriteAnimShadow.EnsureOn(transform, Renderer);
            ApplyYSorting();
        }

        void ApplyYSorting()
        {
            float y = transform.position.y;
            if (Renderer != null)
                CityMapSorting.ApplySprite(Renderer, SortingOrder, y);
            if (PromptRoot != null)
            {
                var mesh = PromptRoot.GetComponent<MeshRenderer>();
                if (mesh != null)
                    CityMapSorting.ApplyRenderer(mesh, SortingOrder, y, 20);
            }
        }

        void EnsurePrompt()
        {
            if (PromptRoot == null)
            {
                var t = transform.Find("Prompt");
                if (t == null)
                {
                    var go = new GameObject("Prompt");
                    go.transform.SetParent(transform, false);
                    go.transform.localPosition = PromptOffset;
                    t = go.transform;
                }
                PromptRoot = t;
            }

            if (PromptLabel == null)
                PromptLabel = PromptRoot.GetComponent<TextMesh>();
            if (PromptLabel == null)
                PromptLabel = PromptRoot.gameObject.AddComponent<TextMesh>();

            PromptLabel.text = PromptText;
            PromptLabel.anchor = TextAnchor.MiddleCenter;
            PromptLabel.alignment = TextAlignment.Center;
            PromptLabel.characterSize = 0.18f;
            PromptLabel.fontSize = 48;
            PromptLabel.color = new Color(1f, 0.95f, 0.55f, 1f);
            PromptLabel.fontStyle = FontStyle.Bold;

            ApplyYSorting();
        }

        void Update()
        {
            UpdatePromptFacing();
            ApplyYSorting();
            if (IsOccupied) return;

            var player = Player2DVehicle.Instance;
            if (player == null)
            {
                SetPromptVisible(false);
                return;
            }

            bool near = !player.IsDriving && IsInEnterRange(player.transform.position);
            SetPromptVisible(near);
        }

        void FixedUpdate()
        {
            if (!IsOccupied || Driver == null) return;
            TickDrive(Time.fixedDeltaTime);
        }

        void TickDrive(float dt)
        {
            var rb = Driver.Body;
            if (rb == null) return;

            float x = Input.GetAxisRaw(Driver.HorizontalAxis);
            float y = Input.GetAxisRaw(Driver.VerticalAxis);
            var input = new Vector2(x, y);
            if (input.sqrMagnitude > 1f)
                input.Normalize();

            bool moving = input.sqrMagnitude > 0.01f;
            var stats = Player2DStats.Instance;
            bool hasGas = stats == null || stats.HasGasoline;
            if (!hasGas)
            {
                moving = false;
                input = Vector2.zero;
            }

            if (stats != null)
                stats.NotifyMoving(moving);

            if (moving)
            {
                _lastMoveDir = input.normalized;
                _targetIndex = DirToAngleIndex(_lastMoveDir);
                if (stats != null)
                    stats.TryConsumeGasoline(stats.GasolineDrainDrive * input.magnitude * dt);
            }

            TickTurn(dt);
            // 驾驶位移按车身碰撞盒滑动。玩家圆碰撞半径约 1.2，车身约 5.5×12，
            // 只推玩家刚体时车会先叠进建筑一半，圆碰到墙才停。
            Vector2 delta = input * (DriveSpeed * dt);
            Vector2 drivePos = ResolveDrivePosition(rb.position, delta);
            rb.velocity = Vector2.zero;
            rb.MovePosition(drivePos);

            if (moving)
            {
                _animTime += dt * AnimFps;
                var frames = GetFrames(_displayIndex);
                if (frames != null && frames.Length > 0)
                {
                    int next = ((int)_animTime) % frames.Length;
                    if (next != _animFrame)
                    {
                        _animFrame = next;
                        ApplyFrame(force: true);
                    }
                }
            }
            else
            {
                _animTime = 0f;
                _animFrame = 0;
                ApplyFrame(force: true);
            }

            ApplyBob(moving);
            UpdateDriveLoopAudio(moving);
            TickZombieHits(rb.position, moving ? input : Vector2.zero);
        }

        void PlayEngineStartSfx()
        {
            if (!EnableSfx || string.IsNullOrEmpty(SfxEngineStart)) return;
            Sound.PlaySound(SfxEngineStart, show_warn_log: false);
        }

        void UpdateDriveLoopAudio(bool moving)
        {
            if (!EnableSfx)
            {
                StopDriveAudio();
                return;
            }

            string url = moving ? SfxDrive : SfxIdle;
            if (string.IsNullOrEmpty(url))
            {
                StopDriveAudio();
                return;
            }

            Sound.PlayLoopSound(url, show_warn_log: false);
            _driveLoopPlaying = true;
        }

        void StopDriveAudio()
        {
            if (!_driveLoopPlaying) return;
            // 停掉当前空转/行驶循环（项目里循环通道当前只给车用）
            if (!string.IsNullOrEmpty(SfxDrive))
                Sound.StopLoopSound(SfxDrive);
            if (!string.IsNullOrEmpty(SfxIdle))
                Sound.StopLoopSound(SfxIdle);
            _driveLoopPlaying = false;
        }

        static readonly RaycastHit2D[] DriveHits = new RaycastHit2D[24];
        static readonly Collider2D[] DriveOverlaps = new Collider2D[24];
        const float DriveSkin = 0.06f;

        Vector2 ResolveDrivePosition(Vector2 origin, Vector2 delta)
        {
            var box = GetBodyCollider() as BoxCollider2D;
            if (box == null || !box.enabled)
                return origin + delta;

            GetCarBoxWorld(box, out var size, out var angle);
            Vector2 pos = origin + ComputeDepenetration(box);
            Vector2 remain = delta;
            for (int iter = 0; iter < 2; iter++)
            {
                float dist = remain.magnitude;
                if (dist < 0.0001f) break;
                Vector2 dir = remain / dist;
                int n = Physics2D.BoxCastNonAlloc(pos, size, angle, dir, DriveHits, dist);
                float best = dist;
                Vector2 normal = Vector2.zero;
                bool blocked = false;
                for (int i = 0; i < n; i++)
                {
                    var h = DriveHits[i];
                    if (!IsDriveBlocking(h.collider)) continue;
                    if (h.distance < best)
                    {
                        best = h.distance;
                        normal = h.normal;
                        blocked = true;
                    }
                }

                float allowed = blocked ? Mathf.Max(0f, best - DriveSkin) : dist;
                pos += dir * Mathf.Min(allowed, dist);
                if (!blocked || allowed >= dist - 0.0001f) break;

                Vector2 leftover = dir * (dist - allowed);
                remain = leftover - normal * Vector2.Dot(leftover, normal);
            }

            return pos;
        }

        Vector2 ComputeDepenetration(BoxCollider2D box)
        {
            var filter = new ContactFilter2D();
            filter.useTriggers = false;
            filter.useLayerMask = false;
            int n = box.OverlapCollider(filter, DriveOverlaps);
            Vector2 push = Vector2.zero;
            for (int i = 0; i < n; i++)
            {
                var other = DriveOverlaps[i];
                if (!IsDriveBlocking(other)) continue;
                var dist = box.Distance(other);
                if (!dist.isOverlapped) continue;
                float depth = -dist.distance + DriveSkin;
                if (depth > 0f)
                    push += -dist.normal * depth;
            }
            return push;
        }

        static void GetCarBoxWorld(BoxCollider2D box, out Vector2 size, out float angle)
        {
            var s = box.transform.lossyScale;
            size = new Vector2(Mathf.Abs(box.size.x * s.x), Mathf.Abs(box.size.y * s.y));
            angle = box.transform.eulerAngles.z;
        }

        bool IsDriveBlocking(Collider2D c)
        {
            if (c == null || !c.enabled || c.isTrigger) return false;
            if (c == BodyCollider) return false;
            if (c.transform == transform || c.transform.IsChildOf(transform)) return false;
            if (Driver != null)
            {
                var dt = Driver.transform;
                if (c.transform == dt || c.transform.IsChildOf(dt)) return false;
            }
            if (c.GetComponentInParent<ZombieAgent>() != null) return false;
            if (c.GetComponentInParent<CarVehicle>() != null) return false;
            return true;
        }

        void TickTurn(float dt)
        {
            if (_displayIndex == _targetIndex)
            {
                _turnTimer = 0f;
                return;
            }

            _turnTimer += dt;
            while (_turnTimer >= TurnStepInterval && _displayIndex != _targetIndex)
            {
                _turnTimer -= TurnStepInterval;
                int cw = (_targetIndex - _displayIndex + AngleCount) % AngleCount;
                int ccw = (_displayIndex - _targetIndex + AngleCount) % AngleCount;
                if (cw <= ccw)
                    _displayIndex = (_displayIndex + 1) % AngleCount;
                else
                    _displayIndex = (_displayIndex + AngleCount - 1) % AngleCount;
                _animFrame = 0;
                ApplyFrame(force: true);
            }
        }

        void ApplyBob(bool moving)
        {
            if (VisualRoot == null) return;
            if (!moving || BobAmplitude <= 0.0001f)
            {
                VisualRoot.localPosition = Vector3.zero;
                return;
            }

            Vector2 dir = _lastMoveDir.sqrMagnitude > 0.0001f
                ? _lastMoveDir.normalized
                : AngleIndexToDir(_displayIndex);
            Vector2 perp = new Vector2(-dir.y, dir.x);
            float bob = Mathf.Sin(Time.time * BobFrequency * Mathf.PI * 2f) * BobAmplitude;
            VisualRoot.localPosition = new Vector3(perp.x * bob, perp.y * bob, 0f);
        }

        void TickZombieHits(Vector2 center, Vector2 moveDir)
        {
            var zm = ZombieManager.Instance;
            if (zm == null) return;
            var col = GetBodyCollider();
            if (col == null) return;

            zm.ApplyVehicleContacts(
                col,
                Mathf.Max(0.01f, HitDamage),
                HitKnockback,
                PushKnockback,
                HitLaunchDistance,
                PushSeparateSpeed,
                moveDir,
                _touchingZombies,
                _scratchTouch);
        }

        /// <summary>车体碰撞半对角线，供开车时玩家占位等粗略半径用。</summary>
        public float GetHitRadius()
        {
            var col = GetBodyCollider();
            if (col != null)
            {
                var e = col.bounds.extents;
                return Mathf.Max(0.5f, Mathf.Max(e.x, e.y));
            }
            return 2.4f;
        }

        /// <summary>对僵尸用的障碍包围盒 = 车上碰撞体本身。</summary>
        public Bounds GetZombieObstacleBounds()
        {
            var col = GetBodyCollider();
            if (col == null)
                return new Bounds(transform.position, Vector3.one * 2f);
            return col.bounds;
        }

        public Collider2D GetBodyCollider()
        {
            if (BodyCollider != null) return BodyCollider;
            EnsureCollisionRoot();
            if (CollisionRoot != null)
                BodyCollider = CollisionRoot.GetComponent<Collider2D>();
            if (BodyCollider == null)
                BodyCollider = GetComponentInChildren<Collider2D>();
            return BodyCollider;
        }

        /// <summary>到车体碰撞表面的距离；贴着车时约为玩家碰撞半径。</summary>
        public float DistanceToSurface(Vector2 worldPos)
        {
            var col = GetBodyCollider();
            if (col != null && col.enabled)
                return Vector2.Distance(worldPos, col.ClosestPoint(worldPos));
            return Vector2.Distance(worldPos, (Vector2)transform.position);
        }

        public bool IsInEnterRange(Vector2 worldPos)
        {
            return DistanceToSurface(worldPos) <= Mathf.Max(0.2f, EnterRange);
        }

        void EnsureCollisionRoot()
        {
            if (CollisionRoot != null) return;
            var t = transform.Find("Collision");
            if (t == null)
            {
                var go = new GameObject("Collision");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                t = go.transform;
            }
            CollisionRoot = t;
        }

        void EnsureBodyCollision()
        {
            EnsureCollisionRoot();

            // 根节点上若还有旧碰撞体，挪到 Collision 子物体（只保留 size，不要 offset）
            var rootCol = GetComponent<Collider2D>();
            BodyCollider = CollisionRoot.GetComponent<Collider2D>();
            if (BodyCollider == null && rootCol != null)
            {
                var srcBox = rootCol as BoxCollider2D;
                var dstBox = CollisionRoot.gameObject.AddComponent<BoxCollider2D>();
                if (srcBox != null)
                {
                    dstBox.size = srcBox.size;
                    dstBox.edgeRadius = srcBox.edgeRadius;
                }
                else
                {
                    dstBox.size = new Vector2(2.4f, 3.6f);
                }
                dstBox.offset = Vector2.zero;
                dstBox.isTrigger = rootCol.isTrigger;
                BodyCollider = dstBox;
                Destroy(rootCol);
            }

            if (BodyCollider == null)
            {
                var box = CollisionRoot.gameObject.AddComponent<BoxCollider2D>();
                box.size = new Vector2(2.4f, 3.6f);
                box.offset = Vector2.zero;
                box.isTrigger = false;
                BodyCollider = box;
            }
            else
            {
                BodyCollider.isTrigger = false;
                if (BodyCollider is BoxCollider2D boxCol)
                    boxCol.offset = Vector2.zero;
            }

            _rb = GetComponent<Rigidbody2D>();
            if (_rb == null)
                _rb = gameObject.AddComponent<Rigidbody2D>();
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _rb.simulated = true;
            _rb.gravityScale = 0f;
            _rb.freezeRotation = true;
            _rb.useFullKinematicContacts = true;
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            SyncCollisionRotation();
        }

        /// <summary>
        /// 只旋转 Collision 子物体适配车头角度；位置固定在车辆中心，碰撞体无 offset。
        /// 约定：角度 0（车头朝下）时摆好 size；之后 Z 轴逆时针转 displayAngle。
        /// </summary>
        void SyncCollisionRotation()
        {
            if (CollisionRoot == null)
                EnsureCollisionRoot();
            if (CollisionRoot == null) return;

            CollisionRoot.localPosition = Vector3.zero;
            CollisionRoot.localScale = Vector3.one;

            if (BodyCollider is BoxCollider2D box && box.offset.sqrMagnitude > 0.0001f)
                box.offset = Vector2.zero;

            float deg = ((_displayIndex % AngleCount + AngleCount) % AngleCount) * AngleStep;
            CollisionRoot.localRotation = Quaternion.Euler(0f, 0f, deg);
        }

        void SetParkedCollision(bool enabled)
        {
            if (BodyCollider != null)
                BodyCollider.enabled = enabled;
            if (_rb != null)
                _rb.simulated = true;
        }

        /// <summary>
        /// 上车后不关碰撞体（关掉会导致 ClosestPoint 失效、全图僵尸被误判吸上车），
        /// 只忽略与玩家之间的物理碰撞。
        /// </summary>
        void SetIgnoreCollisionWithDriver(Player2DVehicle driver, bool ignore)
        {
            var carCol = GetBodyCollider();
            if (carCol == null || driver == null) return;
            var cols = driver.GetComponentsInChildren<Collider2D>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                var c = cols[i];
                if (c == null || c == carCol) continue;
                Physics2D.IgnoreCollision(carCol, c, ignore);
            }
        }

        public bool TryEnter(Player2DVehicle driver)
        {
            if (IsOccupied || driver == null || driver.IsDriving) return false;
            if (!IsInEnterRange(driver.transform.position)) return false;

            IsOccupied = true;
            Driver = driver;
            SetPromptVisible(false);
            _touchingZombies.Clear();

            // 人挪到车的世界坐标，避免车瞬移到人旁边
            Vector3 carWorld = transform.position;
            if (driver.Body != null)
            {
                driver.Body.velocity = Vector2.zero;
                driver.Body.position = carWorld;
            }
            driver.transform.position = carWorld;

            // 保持车体碰撞开启（供挡怪/撞怪），只忽略对人碰撞
            SetParkedCollision(true);
            SetIgnoreCollisionWithDriver(driver, true);

            var carPos = driver.EnsureCarPos();
            // worldPositionStays：车留在原处，再对齐本地坐标
            transform.SetParent(carPos, true);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            // 保持当前朝向，目标对齐当前帧
            _targetIndex = _displayIndex;
            ApplyFrame(force: true);

            PlayEngineStartSfx();
            UpdateDriveLoopAudio(moving: false);
            return true;
        }

        public void Exit(bool leaveInPlace)
        {
            if (!IsOccupied) return;
            StopDriveAudio();
            var driver = Driver;
            IsOccupied = false;
            Driver = null;
            _touchingZombies.Clear();

            Vector3 world = transform.position;
            // 禁用链路中改父节点会抛 UnityException
            if (CanChangeParentSafe())
            {
                transform.SetParent(null, true);
                if (leaveInPlace)
                    transform.position = world;
            }
            else if (leaveInPlace)
            {
                // 暂留在 CarPos 下，保持世界坐标；下帧由 DetachFromDriverHierarchy 拆开
                transform.position = world;
            }

            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;
            if (VisualRoot != null)
                VisualRoot.localPosition = Vector3.zero;

            if (driver != null)
                SetIgnoreCollisionWithDriver(driver, false);
            SetParkedCollision(true);
            if (driver != null)
                NudgeDriverOutside(driver);

            var rb = driver != null ? driver.Body : null;
            if (rb != null)
                rb.velocity = Vector2.zero;
        }

        bool CanChangeParentSafe()
        {
            // 自身或父链正在 Activate/Deactivate 时 activeInHierarchy 为 false
            if (!isActiveAndEnabled && !gameObject.activeInHierarchy)
                return false;
            if (transform.parent == null)
                return true;
            return transform.parent.gameObject.activeInHierarchy && gameObject.activeInHierarchy;
        }

        /// <summary>安全时把车从玩家 CarPos 拆到场景根（供禁用后补救）。</summary>
        public void DetachFromDriverHierarchy()
        {
            if (transform.parent == null) return;
            if (!CanChangeParentSafe()) return;
            Vector3 world = transform.position;
            transform.SetParent(null, true);
            transform.position = world;
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;
        }

        void NudgeDriverOutside(Player2DVehicle driver)
        {
            if (driver == null || driver.Body == null) return;
            var col = GetBodyCollider();
            if (col == null || !col.enabled) return;

            Vector2 p = driver.Body.position;
            if (!col.OverlapPoint(p) && DistanceToSurface(p) > 0.15f)
                return;

            Vector2 away = p - (Vector2)col.bounds.center;
            if (away.sqrMagnitude < 0.0001f)
                away = Vector2.down;
            away.Normalize();
            var ext = col.bounds.extents;
            float push = Mathf.Max(ext.x, ext.y) + 1.4f;
            driver.Body.position = (Vector2)col.bounds.center + away * push;
            driver.transform.position = driver.Body.position;
        }

        void ApplyFrame(bool force = false)
        {
            SyncCollisionRotation();
            ApplyYSorting();
            if (Renderer == null) return;
            var frames = GetFrames(_displayIndex);
            if (frames == null || frames.Length == 0) return;
            int i = Mathf.Clamp(_animFrame, 0, frames.Length - 1);
            var sp = frames[i];
            if (sp == null) return;
            if (!force && Renderer.sprite == sp) return;
            Renderer.sprite = sp;
        }

        Sprite[] GetFrames(int angleIndex)
        {
            if (AngleFrames == null || angleIndex < 0 || angleIndex >= AngleFrames.Length)
                return null;
            return AngleFrames[angleIndex];
        }

        void SetPromptVisible(bool on)
        {
            _promptVisible = on;
            if (PromptRoot != null && PromptRoot.gameObject.activeSelf != on)
                PromptRoot.gameObject.SetActive(on);
        }

        void UpdatePromptFacing()
        {
            if (!_promptVisible || PromptRoot == null) return;
            if (_cam == null && Camera.main != null)
                _cam = Camera.main.transform;
            if (_cam != null)
                PromptRoot.rotation = _cam.rotation;
        }

        /// <summary>方向 → 角度下标。0=朝下，逆时针增大（15≈右下）。</summary>
        public static int DirToAngleIndex(Vector2 dir)
        {
            if (dir.sqrMagnitude < 0.0001f)
                return 0;
            dir.Normalize();
            // 素材左右与旧顺时针映射相反：用 +x 与朝下夹角
            float deg = Mathf.Atan2(dir.x, -dir.y) * Mathf.Rad2Deg;
            if (deg < 0f) deg += 360f;
            int idx = Mathf.RoundToInt(deg / AngleStep) % AngleCount;
            if (idx < 0) idx += AngleCount;
            return idx;
        }

        public static Vector2 AngleIndexToDir(int index)
        {
            float deg = ((index % AngleCount + AngleCount) % AngleCount) * AngleStep;
            float rad = deg * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad));
        }

        public void SetAngleIndex(int index)
        {
            _displayIndex = ((index % AngleCount) + AngleCount) % AngleCount;
            _targetIndex = _displayIndex;
            _animFrame = 0;
            ApplyFrame(force: true);
            SyncCollisionRotation();
        }
    }

    [System.Serializable]
    public sealed class CarAngleClip
    {
        public int AngleDeg;
        public Sprite[] Frames;
    }

    /// <summary>场景内车辆列表，供玩家就近上车。</summary>
    public static class CarRegistry
    {
        static readonly List<CarVehicle> _cars = new List<CarVehicle>(8);

        public static void Register(CarVehicle car)
        {
            if (car == null || _cars.Contains(car)) return;
            _cars.Add(car);
        }

        public static void Unregister(CarVehicle car)
        {
            if (car == null) return;
            _cars.Remove(car);
        }

        /// <summary>按到车体表面的距离找最近可上车的车。</summary>
        public static CarVehicle FindNearest(Vector2 pos, float maxSurfaceRange)
        {
            CarVehicle best = null;
            float bestDist = maxSurfaceRange;
            for (int i = _cars.Count - 1; i >= 0; i--)
            {
                var c = _cars[i];
                if (c == null)
                {
                    _cars.RemoveAt(i);
                    continue;
                }
                if (c.IsOccupied) continue;
                float d = c.DistanceToSurface(pos);
                if (d > bestDist) continue;
                bestDist = d;
                best = c;
            }
            return best;
        }

        public static int Count => _cars.Count;

        public static CarVehicle GetAt(int index)
        {
            if (index < 0 || index >= _cars.Count) return null;
            return _cars[index];
        }

        /// <summary>该车是否应对僵尸形成障碍（停放或正在驾驶都挡）。</summary>
        public static bool BlocksZombies(CarVehicle c)
        {
            if (c == null) return false;
            var col = c.GetBodyCollider();
            if (col == null || col.isTrigger) return false;
            // 驾驶中碰撞体保持开启（只 Ignore 玩家），正常挡怪
            return col.enabled || c.IsOccupied;
        }

        /// <summary>
        /// 点是否落在车辆碰撞体内（含停放与驾驶中）。
        /// 不依赖 Physics 查询缓冲，避免城里碰撞体太多时漏检。
        /// </summary>
        public static bool OverlapsParked(Vector2 pos, float radius)
        {
            for (int i = _cars.Count - 1; i >= 0; i--)
            {
                var c = _cars[i];
                if (c == null)
                {
                    _cars.RemoveAt(i);
                    continue;
                }
                if (!BlocksZombies(c)) continue;
                var col = c.GetBodyCollider();
                if (CircleHitsCollider(pos, radius, col))
                    return true;
            }
            return false;
        }

        /// <summary>把点硬推出所有挡僵尸的车辆；返回推出后的位置。</summary>
        public static Vector2 PushOutOfParked(Vector2 pos, float radius)
        {
            Vector2 p = pos;
            for (int pass = 0; pass < 3; pass++)
            {
                bool any = false;
                for (int i = _cars.Count - 1; i >= 0; i--)
                {
                    var c = _cars[i];
                    if (c == null)
                    {
                        _cars.RemoveAt(i);
                        continue;
                    }
                    if (!BlocksZombies(c)) continue;
                    var col = c.GetBodyCollider();
                    if (!CircleHitsCollider(p, radius, col)) continue;
                    p = EjectFromCollider(p, radius, col);
                    any = true;
                }
                if (!any) break;
            }
            return p;
        }

        public static bool CircleHitsCollider(Vector2 pos, float radius, Collider2D col)
        {
            if (col == null) return false;
            // 禁用碰撞体上 OverlapPoint/ClosestPoint 不可靠（会把任意点当成命中，进而把全图怪吸到车边）
            if (!col.enabled)
                return CircleHitsBounds(pos, radius, col.bounds);
            if (col.OverlapPoint(pos)) return true;
            Vector2 closest = col.ClosestPoint(pos);
            float r = Mathf.Max(0.05f, radius);
            return (closest - pos).sqrMagnitude <= r * r;
        }

        public static bool CircleHitsBounds(Vector2 pos, float radius, Bounds b)
        {
            float r = Mathf.Max(0.05f, radius);
            Vector2 closest = ClosestPointOnBounds(pos, b);
            if (b.Contains(pos)) return true;
            return (closest - pos).sqrMagnitude <= r * r;
        }

        static Vector2 ClosestPointOnBounds(Vector2 pos, Bounds b)
        {
            return new Vector2(
                Mathf.Clamp(pos.x, b.min.x, b.max.x),
                Mathf.Clamp(pos.y, b.min.y, b.max.y));
        }

        /// <summary>将圆硬推到碰撞体外（车内会直接弹到最近外缘）。</summary>
        public static Vector2 EjectFromCollider(Vector2 pos, float radius, Collider2D col)
        {
            if (col == null) return pos;
            return EjectFromBounds(pos, radius, col.bounds);
        }

        public static Vector2 EjectFromBounds(Vector2 pos, float radius, Bounds b)
        {
            float pad = Mathf.Max(0.05f, radius) + 0.08f;
            Vector2 min = (Vector2)b.min - Vector2.one * pad;
            Vector2 max = (Vector2)b.max + Vector2.one * pad;

            bool inside = pos.x > min.x && pos.x < max.x && pos.y > min.y && pos.y < max.y;
            if (!inside)
            {
                Vector2 closest = ClosestPointOnBounds(pos, b);
                Vector2 away = pos - closest;
                if (away.sqrMagnitude < 0.0001f)
                    away = pos - (Vector2)b.center;
                if (away.sqrMagnitude < 0.0001f)
                    away = Vector2.up;
                return closest + away.normalized * pad;
            }

            float dxMin = pos.x - min.x;
            float dxMax = max.x - pos.x;
            float dyMin = pos.y - min.y;
            float dyMax = max.y - pos.y;
            float m = dxMin;
            Vector2 outPos = new Vector2(min.x, pos.y);
            if (dxMax < m) { m = dxMax; outPos = new Vector2(max.x, pos.y); }
            if (dyMin < m) { m = dyMin; outPos = new Vector2(pos.x, min.y); }
            if (dyMax < m) { outPos = new Vector2(pos.x, max.y); }
            return outPos;
        }
    }
}
