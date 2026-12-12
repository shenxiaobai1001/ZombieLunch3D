using System;
using System.Collections.Generic;
using Game.BarrageFunc;
using Game.CityMap;
using Game.Plant;
using Game.UI;
using Game.Zombie;
using UnityEngine;

namespace Game.Player2D
{
    public enum Player2DStance
    {
        Gun = 0,
        Melee = 1,
    }

    /// <summary>远程武器：1=手枪 2=霰弹 3=冲锋枪。</summary>
    public enum Player2DRangedWeapon
    {
        Shoot1 = 1,
        Shoot2 = 2,
        Shoot3 = 3,
    }

    /// <summary>
    /// 持枪 / 近战：R 切换姿态；远程模式滚轮循环切枪。
    /// 右键留给 UINack 种植；Alt 留给框选。开火参数统一走 PlayerBulletManager。
    /// </summary>
    public sealed class Player2DCombat : MonoBehaviour
    {
        public static event Action<Player2DStance, Player2DRangedWeapon> WeaponDisplayChanged;

        static readonly string[] DirNames =
        {
            "Right", "UP_Right", "Up", "UP_Left", "Left", "Under_Left", "Under", "Under_Right"
        };

        [Header("引用")]
        public Player2DController Controller;
        [Tooltip("枪口点根节点：下挂 pistol / shotgun / submachinegun，各含八方向子节点")]
        public Transform ShotPos;
        [Tooltip("兼容旧字段；无 ShotPos 时回退")]
        public Transform FirePoint;
        public GameObject BulletPrefab;
        public GameObject ShotFirePrefab;
        [Tooltip("近战判定体：Prefab 里摆好基准位置，运行时按朝向偏移并旋转")]
        public Collider2D MeleeHitbox;
        public SpriteRenderer MeleeVisual;

        [Header("姿态")]
        public Player2DStance Stance = Player2DStance.Gun;
        public Player2DRangedWeapon RangedWeapon = Player2DRangedWeapon.Shoot1;

        [Header("音效（Loaded Media 相对路径）")]
        public string SfxEquipPistol = "Game/拿出手枪";
        public string SfxEquipLongGun = "Game/拿出长枪";
        public string SfxFirePistol = "Game/手枪";
        public string SfxFireShotgun = "Game/霰弹枪";
        public string SfxFireSubmachinegun = "Game/冲锋枪";
        public string SfxMeleeSwing = "Game/挥舞";
        public string SfxMeleeHit = "Game/击中";

        [Header("近战")]
        public float MeleeActiveTime = 0.12f;
        public float MeleeCooldown = 0.35f;
        [Tooltip("朝向偏移距离：右=+X、左=-X、上=+Y、下=-Y")]
        public float MeleeFacingOffset = 2f;
        public Color MeleeIdleColor = new Color(1f, 0.3f, 0.1f, 0.25f);
        public Color MeleeActiveColor = new Color(1f, 0.2f, 0.05f, 0.65f);

        Transform _pistolRoot;
        Transform _shotgunRoot;
        Transform _smgRoot;
        Vector3 _meleeBaseLocal;
        float _nextFireTime;
        float _nextMeleeTime;
        float _meleeDisableAt;
        bool _meleeActive;
        bool _meleeHitSfxPlayed;

        readonly HashSet<int> _meleeHitIds = new HashSet<int>();
        readonly Collider2D[] _meleeOverlaps = new Collider2D[48];
        ContactFilter2D _meleeFilter;

        void Awake()
        {
            if (Controller == null)
                Controller = GetComponent<Player2DController>();

            var bullets = PlayerBulletManager.Ensure();
            if (BulletPrefab == null) BulletPrefab = bullets.BulletPrefab;
            if (ShotFirePrefab == null) ShotFirePrefab = bullets.ShotFirePrefab;

            ResolveShotPos();

            if (FirePoint == null)
            {
                var t = transform.Find("FirePoint");
                if (t != null) FirePoint = t;
            }

            if (MeleeHitbox == null)
            {
                var t = transform.Find("MeleeHitbox");
                if (t != null) MeleeHitbox = t.GetComponent<Collider2D>();
            }

            if (MeleeHitbox != null)
            {
                _meleeBaseLocal = MeleeHitbox.transform.localPosition;
                MeleeHitbox.enabled = false;
                MeleeHitbox.isTrigger = true;

                if (MeleeVisual == null)
                    MeleeVisual = MeleeHitbox.GetComponent<SpriteRenderer>();
                HideMeleeVisual();
                AlignMeleeHitbox(GetFacing());
            }

            _meleeFilter = new ContactFilter2D
            {
                useTriggers = true,
                useLayerMask = false
            };

            SyncWeaponAnim();
        }

        void ResolveShotPos()
        {
            if (ShotPos == null)
            {
                var t = transform.Find("ShotPos");
                if (t != null) ShotPos = t;
            }

            if (ShotPos == null) return;

            _pistolRoot = ShotPos.Find("pistol");
            _shotgunRoot = ShotPos.Find("shotgun");
            _smgRoot = ShotPos.Find("submachinegun");
        }

        void Update()
        {
            if (Player2DStats.Instance != null && Player2DStats.Instance.IsDead)
                return;

            // 开车时不射击/近战
            if (Player2DVehicle.Instance != null && Player2DVehicle.Instance.IsDriving)
            {
                if (_meleeActive)
                    SetMeleeHitbox(false);
                return;
            }

            if (Input.GetKeyDown(KeyCode.R))
            {
                var next = Stance == Player2DStance.Gun ? Player2DStance.Melee : Player2DStance.Gun;
                ApplyStance(next, playEquipSfx: next == Player2DStance.Gun);
            }

            if (Stance == Player2DStance.Gun)
            {
                float scroll = Input.mouseScrollDelta.y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    int cur = (int)RangedWeapon; // 1..3
                    if (scroll > 0f)
                        cur = cur >= 3 ? 1 : cur + 1;
                    else
                        cur = cur <= 1 ? 3 : cur - 1;
                    SelectRangedWeapon((Player2DRangedWeapon)cur);
                }
            }

            if (_meleeActive && Time.time >= _meleeDisableAt)
                SetMeleeHitbox(false);

            AlignMeleeHitbox(GetFacing());

            if (_meleeActive)
                ResolveMeleeHits();

            // Alt 框选 / 旧种植环打开时不射击、不近战
            if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)) return;
            if (PlantBoxSelect.Instance != null && PlantBoxSelect.Instance.BlocksFiring) return;
            if (UICard.IsOpen) return;

            if (Stance == Player2DStance.Gun)
            {
                if (Input.GetMouseButton(0))
                    TryFire();
            }
            else if (Input.GetMouseButton(0))
            {
                // 按住左键按 MeleeCooldown 连续挥砍，无需连点
                TryMelee();
            }
        }

        void SelectRangedWeapon(Player2DRangedWeapon weapon)
        {
            bool changed = Stance != Player2DStance.Gun || RangedWeapon != weapon;
            Stance = Player2DStance.Gun;
            RangedWeapon = weapon;
            SyncWeaponAnim();
            if (changed) PlayEquipSound();
        }

        void ApplyStance(Player2DStance stance, bool playEquipSfx)
        {
            Stance = stance;
            SyncWeaponAnim();
            if (playEquipSfx && stance == Player2DStance.Gun)
                PlayEquipSound();
        }

        void SyncWeaponAnim()
        {
            if (Controller != null)
            {
                if (Stance == Player2DStance.Melee)
                    Controller.SetWeaponMode(0);
                else
                    Controller.SetWeaponMode((int)RangedWeapon);
            }

            WeaponDisplayChanged?.Invoke(Stance, RangedWeapon);
        }

        void PlayEquipSound()
        {
            if (RangedWeapon == Player2DRangedWeapon.Shoot1)
                Sound.PlaySound(SfxEquipPistol);
            else
                Sound.PlaySound(SfxEquipLongGun);
        }

        void PlayFireSound()
        {
            switch (RangedWeapon)
            {
                case Player2DRangedWeapon.Shoot2:
                    Sound.PlaySound(SfxFireShotgun);
                    break;
                case Player2DRangedWeapon.Shoot3:
                    Sound.PlaySound(SfxFireSubmachinegun);
                    break;
                default:
                    Sound.PlaySound(SfxFirePistol);
                    break;
            }
        }

        void TryFire()
        {
            var cfg = PlayerBulletManager.Ensure();
            if (BulletPrefab == null) BulletPrefab = cfg.BulletPrefab;
            if (Time.time < _nextFireTime) return;
            if (BulletPrefab == null)
            {
                Debug.LogWarning("[Player2DCombat] 未指定 BulletPrefab", this);
                return;
            }

            var stats = Player2DStats.Instance ?? Player2DStats.EnsureOn(gameObject);
            if (stats != null && !stats.TryConsumeAmmo(1))
            {
                _nextFireTime = Time.time + 0.15f;
                return;
            }

            float speed = cfg.GetSpeed(RangedWeapon);
            float damage = cfg.GetDamage(RangedWeapon);
            float interval = cfg.GetFireInterval(RangedWeapon);

            if (Controller != null)
                Controller.PlayShootAttack((int)RangedWeapon, interval);

            PlayFireSound();

            // 枪口挂点仍按八方向身体朝向选；子弹朝准星自由方向
            var facing = GetFacing();
            var origin = GetShotWorldPosition(facing);
            var shootDir = GetShootDir(origin);
            var rot = FacingToRotation(shootDir);

            SpawnShotFire(origin, rot);

            switch (RangedWeapon)
            {
                case Player2DRangedWeapon.Shoot2:
                    FireShotgun(origin, shootDir, speed, damage, cfg);
                    break;
                default:
                    SpawnBullet(origin, shootDir, speed, damage);
                    break;
            }

            _nextFireTime = Time.time + interval;
        }

        void FireShotgun(Vector3 origin, Vector2 facing, float speed, float damage, PlayerBulletManager cfg)
        {
            // 场景里若把弹丸数/散布序列化成 0/1，会表现为“不散布”
            int count = cfg != null ? cfg.ShotgunPelletCount : 5;
            if (count < 2) count = 5;
            float spread = cfg != null ? cfg.ShotgunSpreadDegrees : 28f;
            if (spread < 1f) spread = 28f;

            var baseDir = facing.sqrMagnitude > 0.0001f ? facing.normalized : Vector2.right;
            float baseAng = Mathf.Atan2(baseDir.y, baseDir.x) * Mathf.Rad2Deg;
            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0.5f : i / (float)(count - 1);
                float ang = baseAng + Mathf.Lerp(-spread * 0.5f, spread * 0.5f, t);
                float rad = ang * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                SpawnBullet(origin, dir, speed, damage);
            }
        }

        void SpawnShotFire(Vector3 origin, Quaternion rotation)
        {
            var prefab = ShotFirePrefab;
            if (prefab == null && PlayerBulletManager.Instance != null)
                prefab = PlayerBulletManager.Instance.ShotFirePrefab;
            if (prefab == null) return;
            SimplePool.Spawn(prefab, origin, rotation);
        }

        void SpawnBullet(Vector3 origin, Vector2 dir, float speed, float damage)
        {
            var rot = FacingToRotation(dir);
            var go = SimplePool.Spawn(BulletPrefab, origin, rot);
            var bullet = go.GetComponent<Player2DBullet>();
            if (bullet == null) bullet = go.AddComponent<Player2DBullet>();
            bullet.Launch(dir, speed, damage);
        }

        Vector3 GetShotWorldPosition(Vector2 facing)
        {
            var point = FindShotPoint(facing);
            if (point != null) return point.position;
            if (FirePoint != null) return FirePoint.position;
            return transform.position;
        }

        Transform FindShotPoint(Vector2 facing)
        {
            var weaponRoot = GetWeaponShotRoot();
            if (weaponRoot == null) return FirePoint;

            string dirName = FacingToDirName(facing);
            var child = weaponRoot.Find(dirName);
            return child != null ? child : weaponRoot;
        }

        Transform GetWeaponShotRoot()
        {
            if (ShotPos == null) ResolveShotPos();

            switch (RangedWeapon)
            {
                case Player2DRangedWeapon.Shoot2:
                    return _shotgunRoot != null ? _shotgunRoot : ShotPos;
                case Player2DRangedWeapon.Shoot3:
                    return _smgRoot != null ? _smgRoot : ShotPos;
                default:
                    return _pistolRoot != null ? _pistolRoot : ShotPos;
            }
        }

        public static string FacingToDirName(Vector2 facing)
        {
            var f = Player2DController.SnapToEightDir(facing);
            float angle = Mathf.Atan2(f.y, f.x);
            int index = Mathf.RoundToInt(angle / (Mathf.PI * 0.25f));
            if (index < 0) index += 8;
            return DirNames[index & 7];
        }

        public static Quaternion FacingToRotation(Vector2 dir)
        {
            var d = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
            float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            return Quaternion.Euler(0f, 0f, angle);
        }

        void TryMelee()
        {
            if (Time.time < _nextMeleeTime) return;
            if (MeleeHitbox == null)
            {
                Debug.LogWarning("[Player2DCombat] 未指定 MeleeHitbox", this);
                return;
            }

            AlignMeleeHitbox(GetFacing());

            if (Controller != null)
                Controller.PlayMeleeAttack();

            if (!string.IsNullOrEmpty(SfxMeleeSwing))
                Sound.PlaySound(SfxMeleeSwing, show_warn_log: false);

            _meleeHitIds.Clear();
            _meleeHitSfxPlayed = false;
            SetMeleeHitbox(true);
            _meleeActive = true;
            _meleeDisableAt = Time.time + MeleeActiveTime;
            _nextMeleeTime = Time.time + MeleeCooldown;
            ResolveMeleeHits();
        }

        void ResolveMeleeHits()
        {
            if (MeleeHitbox == null || !MeleeHitbox.enabled) return;

            var cfg = PlayerBulletManager.Instance;
            float damage = cfg != null ? cfg.MeleeDamage : 10f;
            Vector2 facing = GetFacing();
            Vector2 knock = facing.sqrMagnitude > 0.0001f ? facing.normalized : Vector2.right;
            int hitCountBefore = _meleeHitIds.Count;

            // 物理重叠：严格按红色 BoxCollider 形状
            int n = Physics2D.OverlapCollider(MeleeHitbox, _meleeFilter, _meleeOverlaps);
            for (int i = 0; i < n; i++)
            {
                var col = _meleeOverlaps[i];
                if (col == null) continue;

                var bjProxy = col.GetComponent<BjStealHurtProxy>()
                              ?? col.GetComponentInParent<BjStealHurtProxy>();
                if (bjProxy != null && bjProxy.Owner != null)
                {
                    int bjId = bjProxy.Owner.GetInstanceID();
                    if (_meleeHitIds.Add(bjId))
                    {
                        Vector2 bjHit = col.ClosestPoint(MeleeHitbox.bounds.center);
                        bjProxy.ApplyBullet(damage, bjHit, knock);
                    }
                    continue;
                }

                var proxy = col.GetComponent<ZombieHurtProxy>()
                            ?? col.GetComponentInParent<ZombieHurtProxy>();
                if (proxy == null || proxy.Owner == null) continue;
                int idx = proxy.Owner.Index;
                if (idx < 0 || !_meleeHitIds.Add(idx)) continue;
                Vector2 hitPt = col.ClosestPoint(MeleeHitbox.bounds.center);
                proxy.ApplyBullet(damage, hitPt, knock);
            }

            BjStealZombie.TryMeleeHit(MeleeHitbox, damage, _meleeHitIds);

            // 逻辑命中：同样贴合判定框，不再用放大圆扫
            if (ZombieManager.Instance != null)
                ZombieManager.Instance.ApplyMeleeBox(MeleeHitbox, damage, knock, _meleeHitIds);

            // 本刀首次命中任意僵尸时播一次击中（多只也只播一个）
            if (!_meleeHitSfxPlayed && _meleeHitIds.Count > hitCountBefore)
            {
                _meleeHitSfxPlayed = true;
                if (!string.IsNullOrEmpty(SfxMeleeHit))
                    Sound.PlaySound(SfxMeleeHit, show_warn_log: false);
            }
        }

        void AlignMeleeHitbox(Vector2 facing)
        {
            if (MeleeHitbox == null) return;
            var f = facing.sqrMagnitude > 0.0001f ? facing.normalized : Vector2.down;
            var t = MeleeHitbox.transform;
            t.localPosition = _meleeBaseLocal + (Vector3)(f * MeleeFacingOffset);
            t.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(f.y, f.x) * Mathf.Rad2Deg - 90f);
        }

        void SetMeleeHitbox(bool on)
        {
            _meleeActive = on;
            if (MeleeHitbox != null)
                MeleeHitbox.enabled = on;
            HideMeleeVisual();
        }

        void HideMeleeVisual()
        {
            if (MeleeVisual == null && MeleeHitbox != null)
                MeleeVisual = MeleeHitbox.GetComponent<SpriteRenderer>();
            if (MeleeVisual != null)
                MeleeVisual.enabled = false;
        }

        /// <summary>从射击点指向 Sight 的自由方向（非八向锁定）。</summary>
        Vector2 GetShootDir(Vector3 origin)
        {
            if (UISight.Instance != null)
            {
                var d = UISight.Instance.AimDirFrom(origin);
                if (d.sqrMagnitude > 0.0001f) return d;
            }
            return GetFacing();
        }

        Vector2 GetFacing()
        {
            return Controller != null ? Controller.Facing : Vector2.down;
        }
    }
}
