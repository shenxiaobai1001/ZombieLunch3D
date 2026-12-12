using System.Collections;
using System.Collections.Generic;
using Game.Car;
using Game.CityMap;
using Game.Common;
using Game.Player2D;
using Game.Zombie;
using UnityEngine;

namespace Game.Plant
{
    /// <summary>植物槽位管理：池化生成、坐地/站立、射击、爆炸、嘲讽、治疗。</summary>
    public sealed class PlantManager : MonoBehaviour
    {
        public static PlantManager Instance { get; private set; }

        [Header("引用")]
        public Transform Player;
        public Camera WorldCamera;
        [Header("头顶观众牌（仅弹幕召唤；预制体可编辑）")]
        public GameObject PrefabFanBadge;
        public Font FanBadgeFont;

        [Header("容量（仅槽位数组大小，弹幕可堆到卡死）")]
        public int MaxPlants = 4096;

        [Header("预制体")]
        public GameObject PrefabPeaShooter;
        public GameObject PrefabIcePeaShooter;
        public GameObject PrefabCherry;
        public GameObject PrefabPapper;
        public GameObject PrefabNut;
        public GameObject PrefabSunFlower;
        public GameObject PrefabSoil;
        public GameObject PrefabPeaBullet;
        public GameObject PrefabIcePeaBullet;
        [Header("爆炸特效预制体（父子：根定位 / Anim 播帧）")]
        public GameObject PrefabCherryFx;
        public GameObject PrefabPapperFx;
        [Header("小太阳（向日葵掉落）")]
        public GameObject PrefabSunPickup;

        [Header("—— 豌豆射手 ——")]
        public PlantTune TunePea = PlantTune.Create(PlantType.PeaShooter);
        [Header("—— 寒冰射手 ——")]
        public PlantTune TuneIcePea = PlantTune.Create(PlantType.IcePeaShooter);
        [Header("—— 樱桃炸弹 ——")]
        public PlantTune TuneCherry = PlantTune.Create(PlantType.Cherry);
        [Header("—— 火爆辣椒 ——")]
        public PlantTune TunePapper = PlantTune.Create(PlantType.Papper);
        [Header("—— 坚果 ——")]
        public PlantTune TuneNut = PlantTune.Create(PlantType.Nut);
        [Header("—— 太阳花 ——")]
        public PlantTune TuneSun = PlantTune.Create(PlantType.SunFlower);

        [Header("姿态切换（整屏射手）")]
        public KeyCode SitKey = KeyCode.Q;
        public KeyCode StandKey = KeyCode.E;
        [HideInInspector] public KeyCode TogglePoseKey = KeyCode.Q;
        [Tooltip("已改为整屏切换；保留字段仅兼容旧场景")]
        [HideInInspector] public float TogglePoseRadius = 5.5f;
        [Tooltip("屏幕边界外扩（世界单位），避免贴边漏切")]
        public float ToggleViewMargin = 0.5f;

        [Header("召唤落点（弹幕/接口）")]
        [Tooltip("相对玩家的最小生成环半径")]
        public float SpawnRingMin = 3.5f;
        [Tooltip("相对玩家的最大生成环半径")]
        public float SpawnRingMax = 8.5f;
        [Tooltip("兼容旧字段；优先用左右/上下")]
        public float SpawnMinSpacing = 2.4f;
        [Tooltip("生成时左右占位（只影响落点，不持续硬推开）")]
        public float SpawnSpacingX = 2.6f;
        [Tooltip("生成时上下占位")]
        public float SpawnSpacingY = 3.0f;
        [Tooltip("与玩家中心的最小距离")]
        public float SpawnKeepPlayerClear = 2.2f;

        [Header("跟随（群聚，非围圈）")]
        [Tooltip("跟随时相对玩家的群聚半宽")]
        public float CrowdHalfWidth = 4.5f;
        [Tooltip("跟随时相对玩家的群聚半深")]
        public float CrowdHalfDepth = 3.2f;
        [Tooltip("群内朝槽位时的微调（硬间距才是最终间隔）")]
        public float CrowdSeparation = 2f;
        [Tooltip("跟随与停下始终保持的最小左右间距（硬约束，像僵尸一样）")]
        public float FollowSepX = 2.4f;
        [Tooltip("跟随与停下始终保持的最小上下间距（硬约束）")]
        public float FollowSepY = 2.8f;
        [Tooltip("硬间距迭代次数")]
        public int FollowSepIterations = 3;
        [Tooltip("植物相对玩家的最小中心距（玩家半边，绿色环会显示合成半径）")]
        public float PlayerKeepOut = 2.2f;
        [Tooltip("玩家占位额外外壳")]
        public float PlayerContactPadding = 0.55f;
        [Header("植物占位（与僵尸侧一致，可看绿色调试环）")]
        [Tooltip("植物逻辑半径 → 接触半径倍率（射手等）")]
        public float PlantContactRadiusScale = 4.8f;
        [Tooltip("植物占位最小半径（射手等）")]
        public float PlantMinContactRadius = 2.325f;
        [Tooltip("坚果逻辑半径 → 接触半径倍率（单独调；大会在坚果之间卡僵尸）")]
        public float NutContactRadiusScale = 2.0f;
        [Tooltip("坚果占位最小半径")]
        public float NutMinContactRadius = 1.15f;
        [Tooltip("樱桃/辣椒安放时挤开周围僵尸、植物的半径（自身无碰撞）")]
        public float BoomPlaceClearRadius = 2.8f;
        [Tooltip("显示模拟碰撞半径环（人物蓝/植物绿）。场景里 PlantManager 勾选即可开关")]
        public bool ShowContactDebug = false;
        [Tooltip("建筑层（挡植物移动，避免挤进房子）")]
        public LayerMask BuildingMask = ~0;
        [HideInInspector] public float FollowSlotSpacing = 6.6f;

        [Header("向日葵产阳光闪")]
        [Tooltip("由暗变亮的时长（秒），亮到峰值时弹出小太阳")]
        public float SunHealPulseDuration = 0.7f;

        [Header("音效（Loaded Media 路径，无扩展名）")]
        public bool EnableSfx = true;
        [Tooltip("同帧多发音效最小间隔")]
        public float SfxMinInterval = 0.04f;
        public string SfxPlantSpawn = "Game/种植";
        public string SfxPlantSpawnAlt = "Game/种植";
        public string SfxPoseToggle = "Game/Plant/seedlift";
        public string SfxPeaThrow = "Game/Plant/throw";
        public string SfxPeaThrowAlt = "Game/Plant/throw2";
        public string SfxIceThrow = "Game/Plant/snow_pea_sparkles";
        public string[] SfxPeaHit =
        {
            "Game/Plant/splat",
            "Game/Plant/splat2",
            "Game/Plant/splat3",
        };
        [Tooltip("寒冰豆命中；为空则回落到 splat 池")]
        public string SfxIceHit = "Game/Plant/snow_pea_sparkles";
        public string SfxCherry = "Game/Plant/cherrybomb";
        public string SfxCherryBoom = "Game/Plant/explosion";
        public string SfxPapper = "Game/Plant/jalapeno";
        public string SfxNutPlace = "Game/Plant/potato_mine";
        public string SfxSunHeal = "Game/Plant/points";
        public string SfxSunChime = "Game/Plant/chime";

        float _nextSfxTime;

        struct Slot
        {
            public bool Active;
            public PlantType Type;
            public PlantPose Pose;
            public PlantState State;
            public float Hp;
            public float MaxHp;
            public Vector2 Pos;
            public Vector2 Vel;
            public int Dir;
            public float AnimTime;
            public float AtkCd;
            public float SkillElapsed;
            public bool SkillEventDone;
            public float FlashUntil;
            public float HealCd;
            public float Radius;
            public bool Follow;
            public bool HasTaunt;
            public int LastAttackerZombie;
            public Vector2 AimDir;
            public int AimTargetIndex;
            public Vector2 CrowdOffset;
            public bool Healing;
            public float HealPulse;
            /// <summary>贴墙/挤不动时忽略植物间隔，允许重叠。</summary>
            public bool CrowdBlocked;
            public PlantAgent Agent;
            public PlantSoilVisual Soil;
            public string FanName;
            public Sprite FanAvatar;
        }

        Slot[] _slots;
        readonly Stack<int> _free = new Stack<int>(256);
        readonly List<int> _active = new List<int>(128);
        readonly List<int> _toggleBuffer = new List<int>(32);
        readonly Collider2D[] _overlapCols = new Collider2D[24];
        readonly RaycastHit2D[] _castHits = new RaycastHit2D[8];

        Sprite[] _peaFrames;
        Sprite[] _iceFrames;
        Sprite[] _sunFrames;
        bool _pooled;
        bool _fxPreloaded;

        void Awake()
        {
            Instance = this;
            EnsureReady();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnValidate() => EnsureTunes();

        public static PlantManager Ensure()
        {
            if (Instance != null)
            {
                Instance.EnsureReady();
                return Instance;
            }
            var existing = FindObjectOfType<PlantManager>();
            if (existing != null)
            {
                Instance = existing;
                existing.EnsureReady();
                return existing;
            }
            var go = new GameObject("PlantManager");
            var mgr = go.AddComponent<PlantManager>();
            mgr.EnsureReady();
            return mgr;
        }

        /// <summary>保证槽位/预制体已就绪（弹幕面板可能在 Awake 前调用）。</summary>
        public void EnsureReady()
        {
            EnsureTunes();
            if (_slots == null || _slots.Length == 0)
                InitSlots();
            ResolvePlayer();
            if (WorldCamera == null) WorldCamera = Camera.main;
            TryAutoBindPrefabs();
            PreloadPools();
        }

        void EnsureTunes()
        {
            if (TunePea == null) TunePea = PlantTune.Create(PlantType.PeaShooter);
            if (TuneIcePea == null) TuneIcePea = PlantTune.Create(PlantType.IcePeaShooter);
            if (TuneCherry == null) TuneCherry = PlantTune.Create(PlantType.Cherry);
            if (TunePapper == null) TunePapper = PlantTune.Create(PlantType.Papper);
            if (TuneNut == null) TuneNut = PlantTune.Create(PlantType.Nut);
            if (TuneSun == null) TuneSun = PlantTune.Create(PlantType.SunFlower);
            TunePea.Type = PlantType.PeaShooter;
            TuneIcePea.Type = PlantType.IcePeaShooter;
            TuneCherry.Type = PlantType.Cherry;
            TunePapper.Type = PlantType.Papper;
            TuneNut.Type = PlantType.Nut;
            TuneSun.Type = PlantType.SunFlower;

            if (TuneCherry.CherryFxScale < 0.85f) TuneCherry.CherryFxScale = 1.35f;
            if (TuneCherry.BoomFxAnimFps < 1f) TuneCherry.BoomFxAnimFps = 16f;
            if (TuneCherry.TriggerAnimFps < 1f) TuneCherry.TriggerAnimFps = 10f;
            if (TuneCherry.MaxHp < 10f) TuneCherry.MaxHp = 99f;
            if (TunePapper.PapperFxScale < 0.7f) TunePapper.PapperFxScale = 1.1f;
            if (TunePapper.BoomFxAnimFps < 1f) TunePapper.BoomFxAnimFps = 14f;
            if (TunePapper.TriggerAnimFps < 1f) TunePapper.TriggerAnimFps = 10f;
            if (TunePapper.MaxHp < 10f) TunePapper.MaxHp = 99f;
            if (TunePapper.BoomDamage < 5f) TunePapper.BoomDamage = 5f;
            // 旧场景半宽/半长过窄，十字会漏杀
            if (TunePapper.PapperHalfWidth < 2f) TunePapper.PapperHalfWidth = 2.5f;
            if (TunePapper.PapperHalfLength < 24f) TunePapper.PapperHalfLength = 48f;
            if (TunePapper.PapperFxCount < 9) TunePapper.PapperFxCount = 11;

            // 跟随速度：略快于玩家默认 18
            if (TunePea.MoveSpeed < 18f) TunePea.MoveSpeed = 20f;
            if (TuneIcePea.MoveSpeed < 18f) TuneIcePea.MoveSpeed = 20f;
            if (TuneSun.MoveSpeed > 0.01f && TuneSun.MoveSpeed < 18f) TuneSun.MoveSpeed = 20f;

            // 兼容旧场景里向日葵间隔
            if (Mathf.Approximately(TuneSun.HealInterval, 2.5f) ||
                Mathf.Approximately(TuneSun.HealInterval, 5f) ||
                Mathf.Approximately(TuneSun.HealInterval, 7.5f))
                TuneSun.HealInterval = 10f;
        }

        void InitSlots()
        {
            int n = Mathf.Max(8, MaxPlants);
            _slots = new Slot[n];
            _free.Clear();
            _active.Clear();
            for (int i = n - 1; i >= 0; i--)
                _free.Push(i);
        }

        void ResolvePlayer()
        {
            if (Player != null) return;
            var p = FindObjectOfType<Player2DController>();
            if (p != null) Player = p.transform;
        }

        void TryAutoBindPrefabs()
        {
            if (PrefabPeaShooter == null) PrefabPeaShooter = TryLoad("Game/Plant/Plant_PeaShooter");
            if (PrefabIcePeaShooter == null) PrefabIcePeaShooter = TryLoad("Game/Plant/Plant_IcePeaShooter");
            if (PrefabCherry == null) PrefabCherry = TryLoad("Game/Plant/Plant_Cherry");
            if (PrefabPapper == null) PrefabPapper = TryLoad("Game/Plant/Plant_Papper");
            if (PrefabNut == null) PrefabNut = TryLoad("Game/Plant/Plant_Nut");
            if (PrefabSunFlower == null) PrefabSunFlower = TryLoad("Game/Plant/Plant_SunFlower");
            if (PrefabSoil == null) PrefabSoil = TryLoad("Game/Plant/Plant_Soil");
            if (PrefabPeaBullet == null) PrefabPeaBullet = TryLoad("Game/Plant/Plant_PeaBullet");
            if (PrefabIcePeaBullet == null) PrefabIcePeaBullet = TryLoad("Game/Plant/Plant_IcePeaBullet");
            if (PrefabCherryFx == null) PrefabCherryFx = TryLoad("Game/Plant/PlantFx_Cherry");
            if (PrefabPapperFx == null) PrefabPapperFx = TryLoad("Game/Plant/PlantFx_Papper");
            if (PrefabSunPickup == null) PrefabSunPickup = TryLoad("Game/Plant/Plant_SunPickup");
            if (PrefabFanBadge == null) PrefabFanBadge = TryLoad("Game/Common/FanBadge");
#if UNITY_EDITOR
            PrefabPeaShooter = PrefabPeaShooter ?? EditorLoadPlant("Plant_PeaShooter");
            PrefabIcePeaShooter = PrefabIcePeaShooter ?? EditorLoadPlant("Plant_IcePeaShooter");
            PrefabCherry = PrefabCherry ?? EditorLoadPlant("Plant_Cherry");
            PrefabPapper = PrefabPapper ?? EditorLoadPlant("Plant_Papper");
            PrefabNut = PrefabNut ?? EditorLoadPlant("Plant_Nut");
            PrefabSunFlower = PrefabSunFlower ?? EditorLoadPlant("Plant_SunFlower");
            PrefabSoil = PrefabSoil ?? EditorLoadPlant("Plant_Soil");
            PrefabPeaBullet = PrefabPeaBullet ?? EditorLoadPlant("Plant_PeaBullet");
            PrefabIcePeaBullet = PrefabIcePeaBullet ?? EditorLoadPlant("Plant_IcePeaBullet");
            PrefabCherryFx = PrefabCherryFx ?? EditorLoadPlant("PlantFx_Cherry");
            PrefabPapperFx = PrefabPapperFx ?? EditorLoadPlant("PlantFx_Papper");
            PrefabSunPickup = PrefabSunPickup ?? EditorLoadPlant("Plant_SunPickup");
            if (PrefabFanBadge == null)
                PrefabFanBadge = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Game/Resources_moved/Prefabs/Game/Common/FanBadge.prefab");
#endif
            if (PrefabFanBadge == null) PrefabFanBadge = FanBadge.EnsureRuntimePrefab();
        }

#if UNITY_EDITOR
        static GameObject EditorLoadPlant(string prefabName)
        {
            return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                $"Assets/Game/Resources_moved/Prefabs/Game/Plant/{prefabName}.prefab");
        }
#endif

        static GameObject TryLoad(string key)
        {
            try { return Loaded.Load<GameObject>(key); }
            catch { return null; }
        }

        void PreloadPools()
        {
            if (!_pooled)
            {
                _pooled = true;
                PreloadOne(PrefabPeaShooter, 8);
                PreloadOne(PrefabIcePeaShooter, 8);
                PreloadOne(PrefabCherry, 4);
                PreloadOne(PrefabPapper, 4);
                PreloadOne(PrefabNut, 4);
                PreloadOne(PrefabSunFlower, 4);
                PreloadOne(PrefabSoil, 16);
                PreloadOne(PrefabPeaBullet, 512);
                PreloadOne(PrefabIcePeaBullet, 512);
                PreloadOne(PrefabSunPickup, 32);
                PreloadOne(PrefabFanBadge, 16);
                CacheBulletFrames();
                CacheSunFrames();
            }

            if (!_fxPreloaded && (PrefabCherryFx != null || PrefabPapperFx != null))
            {
                PreloadOne(PrefabCherryFx, 4);
                PreloadOne(PrefabPapperFx, 24);
                _fxPreloaded = true;
            }
        }

        static void PreloadOne(GameObject prefab, int count)
        {
            if (prefab != null) SimplePool.Preload(prefab, count);
        }

        void CacheBulletFrames()
        {
            _peaFrames = ExtractBulletFrames(PrefabPeaBullet);
            _iceFrames = ExtractBulletFrames(PrefabIcePeaBullet);
        }

        void CacheSunFrames()
        {
            _sunFrames = ExtractSunFrames(PrefabSunPickup);
        }

        static Sprite[] ExtractBulletFrames(GameObject prefab)
        {
            if (prefab == null) return System.Array.Empty<Sprite>();
            var b = prefab.GetComponent<PlantBullet>();
            if (b != null && b.Frames != null && b.Frames.Length > 0)
                return b.Frames;
            return System.Array.Empty<Sprite>();
        }

        static Sprite[] ExtractSunFrames(GameObject prefab)
        {
            if (prefab == null) return System.Array.Empty<Sprite>();
            var s = prefab.GetComponent<PlantSunPickup>();
            if (s != null && s.Frames != null && s.Frames.Length > 0)
                return s.Frames;
            return System.Array.Empty<Sprite>();
        }

        public void PlaySunCollectSfx()
        {
            PlaySfx(Pick(SfxSunHeal, SfxSunChime), throttle: true);
        }

        public void SpawnSunPickup(Vector2 origin, int amount)
        {
            EnsureReady();
            if (PrefabSunPickup == null)
            {
                Debug.LogWarning("[Plant] 缺少 Plant_SunPickup 预制体，请执行 Game/Plant/Build Sun Pickup Prefab");
                // 无预制体时直接加阳光兜底
                if (Player2DStats.Instance != null)
                    Player2DStats.Instance.AddSun(Mathf.Max(1, amount));
                return;
            }

            var go = SimplePool.Spawn(PrefabSunPickup, new Vector3(origin.x, origin.y, 0f), Quaternion.identity);
            var pickup = go.GetComponent<PlantSunPickup>();
            if (pickup == null) pickup = go.AddComponent<PlantSunPickup>();
            var frames = _sunFrames != null && _sunFrames.Length > 0 ? _sunFrames : pickup.Frames;
            pickup.Launch(origin, amount, frames, pickup.AnimFps);
        }

        public PlantTune GetTune(PlantType type)
        {
            switch (type)
            {
                case PlantType.IcePeaShooter: return TuneIcePea;
                case PlantType.Cherry: return TuneCherry;
                case PlantType.Papper: return TunePapper;
                case PlantType.Nut: return TuneNut;
                case PlantType.SunFlower: return TuneSun;
                default: return TunePea;
            }
        }

        GameObject GetPrefab(PlantType type)
        {
            switch (type)
            {
                case PlantType.IcePeaShooter: return PrefabIcePeaShooter;
                case PlantType.Cherry: return PrefabCherry;
                case PlantType.Papper: return PrefabPapper;
                case PlantType.Nut: return PrefabNut;
                case PlantType.SunFlower: return PrefabSunFlower;
                default: return PrefabPeaShooter;
            }
        }

        public int ActiveCount => _active.Count;

        /// <summary>
        /// 生成一株植物。樱桃/辣椒：屏幕内僵尸最密集处（找不到再退到玩家附近）。
        /// </summary>
        public int SpawnNearPlayer(PlantType type, float preferRadius = -1f)
        {
            EnsureReady();

            if (type == PlantType.Cherry || type == PlantType.Papper)
                return SpawnAt(type, PickBoomSpawnPos());

            ResolvePlayer();
            if (Player == null)
            {
                Debug.LogWarning("[Plant] SpawnNearPlayer 失败：找不到玩家");
                return -1;
            }

            Vector2 center = Player.position;
            float bodyR = Mathf.Max(0.3f, GetTune(type).Radius);
            float spread = preferRadius > 0.01f ? preferRadius : Mathf.Max(SpawnRingMax, CrowdHalfWidth);
            Vector2 pos;
            if (!TryFindCrowdSpawnSlot(center, spread, bodyR, out pos, type))
            {
                Vector2 jitter = new Vector2(
                    Random.Range(-CrowdHalfWidth, CrowdHalfWidth),
                    Random.Range(-CrowdHalfDepth, CrowdHalfDepth));
                pos = center + jitter;
                if (jitter.sqrMagnitude < SpawnKeepPlayerClear * SpawnKeepPlayerClear)
                    pos = center + jitter.normalized * SpawnKeepPlayerClear;
            }

            return SpawnAt(type, pos);
        }

        /// <summary>屏幕内尸群最密点；没有则玩家附近 / 摄像机位置。</summary>
        Vector2 PickBoomSpawnPos()
        {
            GetViewBounds(out var min, out var max, 1f);
            if (ZombieManager.Instance != null &&
                ZombieManager.Instance.TryGetDensestPointInBounds(min, max, out var densest))
                return densest;

            ResolvePlayer();
            if (Player != null)
                return (Vector2)Player.position + Random.insideUnitCircle * 2.5f;

            if (WorldCamera == null) WorldCamera = Camera.main;
            if (WorldCamera != null)
                return WorldCamera.transform.position;

            return (min + max) * 0.5f;
        }

        static Vector2 ClampToBounds(Vector2 p, Vector2 min, Vector2 max)
        {
            if (max.x < min.x || max.y < min.y) return p;
            return new Vector2(Mathf.Clamp(p.x, min.x, max.x), Mathf.Clamp(p.y, min.y, max.y));
        }

        float EffectiveSpawnX(float bodyRadius = 0f, PlantType type = PlantType.PeaShooter)
        {
            float x = SpawnSpacingX > 0.01f ? SpawnSpacingX : SpawnMinSpacing;
            float contact = GetPlantContactRadius(type, Mathf.Max(0.25f, bodyRadius));
            return Mathf.Max(0.6f, x, contact * 1.15f);
        }

        float EffectiveSpawnY(float bodyRadius = 0f, PlantType type = PlantType.PeaShooter)
        {
            float y = SpawnSpacingY > 0.01f ? SpawnSpacingY : SpawnMinSpacing;
            float contact = GetPlantContactRadius(type, Mathf.Max(0.25f, bodyRadius));
            return Mathf.Max(0.6f, y, contact * 1.15f);
        }

        bool TryFindCrowdSpawnSlot(Vector2 center, float spread, float bodyRadius, out Vector2 pos,
            PlantType type = PlantType.PeaShooter)
        {
            float sx = EffectiveSpawnX(bodyRadius, type);
            float sy = EffectiveSpawnY(bodyRadius, type);
            float hw = Mathf.Max(spread * 0.55f, CrowdHalfWidth);
            float hd = Mathf.Max(spread * 0.4f, CrowdHalfDepth);
            for (int attempt = 0; attempt < 64; attempt++)
            {
                // 群聚矩形落点，不是均匀圆环
                pos = center + new Vector2(
                    Random.Range(-hw, hw),
                    Random.Range(-hd, hd));
                if ((pos - center).sqrMagnitude < SpawnKeepPlayerClear * SpawnKeepPlayerClear)
                    continue;
                if (OverlapsBuilding(pos, bodyRadius * 0.9f))
                    continue;
                // 后半段尝试：放宽间隔，避免落点失败后挤成一团空洞
                float relax = attempt < 32 ? 1f : 0.55f;
                if (IsPlantOccupiedRect(pos, sx * relax, sy * relax))
                    continue;
                return true;
            }
            pos = default;
            return false;
        }

        bool IsPlantOccupied(Vector2 pos, float minDist)
        {
            return IsPlantOccupiedRect(pos, minDist, minDist);
        }

        /// <summary>目标点是否已有植物（按生成占位间隔）。</summary>
        public bool HasPlantAt(Vector2 pos)
        {
            EnsureReady();
            float x = SpawnSpacingX > 0.01f ? SpawnSpacingX : SpawnMinSpacing;
            float y = SpawnSpacingY > 0.01f ? SpawnSpacingY : SpawnMinSpacing;
            return IsPlantOccupiedRect(pos, x * 0.5f, y * 0.5f);
        }

        public bool IsPlantActive(int index)
        {
            if (_slots == null || index < 0 || index >= _slots.Length) return false;
            return _slots[index].Active;
        }

        public bool TryGetPlantIndexAt(Vector2 world, out int index)
        {
            index = -1;
            if (_slots == null) return false;
            float best = 1.2f * 1.2f;
            for (int i = 0; i < _active.Count; i++)
            {
                int idx = _active[i];
                ref var s = ref _slots[idx];
                if (!s.Active) continue;
                if (s.Type == PlantType.Cherry || s.Type == PlantType.Papper) continue;
                float r = GetPlantContactRadius(s.Type, s.Radius);
                float d = (s.Pos - world).sqrMagnitude;
                float lim = Mathf.Max(0.6f, r + 0.35f);
                if (d > lim * lim) continue;
                if (d > best) continue;
                best = d;
                index = idx;
            }
            return index >= 0;
        }

        public void CollectPlantIndicesInBounds(float xMin, float xMax, float yMin, float yMax, List<int> dst)
        {
            dst?.Clear();
            if (_slots == null || dst == null) return;
            for (int i = 0; i < _active.Count; i++)
            {
                int idx = _active[i];
                ref var s = ref _slots[idx];
                if (!s.Active) continue;
                if (s.Type == PlantType.Cherry || s.Type == PlantType.Papper) continue;
                if (s.Pos.x < xMin || s.Pos.x > xMax || s.Pos.y < yMin || s.Pos.y > yMax) continue;
                dst.Add(idx);
            }
        }

        public bool TryGetPlantBodyRenderer(int index, out SpriteRenderer sr)
        {
            sr = null;
            if (_slots == null || index < 0 || index >= _slots.Length) return false;
            ref var s = ref _slots[index];
            if (!s.Active || s.Agent == null) return false;
            sr = s.Agent.BodyRenderer;
            if (sr == null) s.Agent.ResolveRefs();
            sr = s.Agent.BodyRenderer;
            return sr != null;
        }

        public void SetSelectedPose(HashSet<int> selected, PlantPose pose)
        {
            if (selected == null || selected.Count == 0) return;
            bool any = false;
            foreach (int idx in selected)
            {
                if (idx < 0 || idx >= _slots.Length) continue;
                ref var s = ref _slots[idx];
                if (!s.Active) continue;
                if (!CanTogglePose(s.Type)) continue;
                if (s.State == PlantState.Appear) continue;
                if (s.Pose == pose) continue;
                SetPlantPose(idx, pose);
                any = true;
            }
            if (any) PlaySfx(SfxPoseToggle);
        }

        static bool CanTogglePose(PlantType type)
        {
            return type == PlantType.PeaShooter
                || type == PlantType.IcePeaShooter
                || type == PlantType.SunFlower;
        }

        bool IsPlantOccupiedRect(Vector2 pos, float spacingX, float spacingY)
        {
            float hx = Mathf.Max(0.2f, spacingX);
            float hy = Mathf.Max(0.2f, spacingY);
            for (int i = 0; i < _active.Count; i++)
            {
                int idx = _active[i];
                ref var s = ref _slots[idx];
                if (!s.Active) continue;
                // 樱桃/辣椒无占位，不挡其它植物落点
                if (s.Type == PlantType.Cherry || s.Type == PlantType.Papper) continue;
                // 坚果等用接触半径占位，避免种得太近把僵尸卡在虚拟圈缝里
                float other = GetPlantContactRadius(s.Type, s.Radius);
                float needX = hx + other * 0.55f;
                float needY = hy + other * 0.55f;
                if (Mathf.Abs(s.Pos.x - pos.x) < needX && Mathf.Abs(s.Pos.y - pos.y) < needY)
                    return true;
            }
            return false;
        }

        public int SpawnAt(PlantType type, Vector2 pos)
        {
            EnsureReady();
            if (_free.Count == 0)
            {
                Debug.LogWarning($"[Plant] 槽位已满 MaxPlants={MaxPlants}，无法生成 {type}");
                return -1;
            }
            var prefab = GetPrefab(type);
            if (prefab == null)
            {
                Debug.LogWarning($"[Plant] 缺少预制体: {type}，请执行 Game → Plant → Build Prefabs & Anim / Build Boom FX Prefabs，并 Setup Manager");
                return -1;
            }

            var tune = GetTune(type);
            int idx = _free.Pop();
            var go = SimplePool.Spawn(prefab, new Vector3(pos.x, pos.y, 0f), Quaternion.identity);
            var agent = go.GetComponent<PlantAgent>();
            if (agent == null) agent = go.AddComponent<PlantAgent>();
            agent.ResolveRefs();
            if (agent.AnimSet == null)
                agent.AnimSet = go.GetComponent<PlantAnimSet>();
            float scale = tune.VisualScale > 0.01f ? tune.VisualScale : 1f;
            agent.transform.localScale = Vector3.one * scale;
            agent.ApplyHurtRadius(tune.Radius);
            agent.Bind(idx);

            bool shooter = type == PlantType.PeaShooter || type == PlantType.IcePeaShooter;
            bool boom = type == PlantType.Cherry || type == PlantType.Papper;
            bool sunflower = type == PlantType.SunFlower;
            bool canFollow = shooter || sunflower;

            if (boom && (agent.AnimSet == null || agent.AnimSet.BoomFrames == null || agent.AnimSet.BoomFrames.Length == 0))
                Debug.LogWarning($"[Plant] {type} 植物预制体缺少 BoomFrames，请确认 Prefab 指向 Plant_Cherry/Plant_Papper 而非特效预制体");

            // 樱桃/辣椒：关闭碰撞体，安放时挤开周围单位
            if (boom)
            {
                if (agent.HurtCollider != null)
                    agent.HurtCollider.enabled = false;
                agent.SetContactDebug(0f, false);
            }

            _slots[idx] = new Slot
            {
                Active = true,
                Type = type,
                Pose = canFollow ? PlantPose.Stand : PlantPose.Sit,
                State = shooter ? PlantState.Appear : (boom ? PlantState.Trigger : PlantState.Idle),
                Hp = tune.MaxHp,
                MaxHp = tune.MaxHp,
                Pos = pos,
                Vel = Vector2.zero,
                Dir = shooter ? Random.Range(0, 8) : (type == PlantType.Nut ? RandomCardinalDir8() : 6),
                AnimTime = 0f,
                AtkCd = 0.15f,
                SkillElapsed = 0f,
                SkillEventDone = false,
                FlashUntil = 0f,
                HealCd = sunflower ? 0.8f : 0.5f,
                Radius = boom ? 0.05f : tune.Radius,
                Follow = canFollow,
                HasTaunt = type == PlantType.Nut,
                LastAttackerZombie = -1,
                AimDir = Vector2.right,
                AimTargetIndex = -1,
                CrowdOffset = MakeCrowdOffset(idx),
                Healing = false,
                HealPulse = 1f,
                Agent = agent,
                Soil = null,
                FanName = "",
                FanAvatar = null
            };
            // 坚果 / 向日葵 / 爆炸植物不要土堆；射手坐下时再埋

            // 立刻刷第一帧，避免首帧空白
            if (agent != null)
            {
                float fps = FpsFor(tune, _slots[idx].State);
                agent.ApplyVisual(_slots[idx].Pose, _slots[idx].State, _slots[idx].Dir, 0f, pos.y, false, fps, 1f);
            }

            _active.Add(idx);
            if (boom)
                ClearSpaceForBoom(pos, idx);
            // 樱桃/辣椒音效改到特效生成时再播
            if (!boom)
                PlaySpawnSfx(type);
            if (boom)
                Debug.Log($"[Plant] 生成 {type} idx={idx} pos={pos} prefab={prefab.name} boomFrames={(agent.AnimSet != null && agent.AnimSet.BoomFrames != null ? agent.AnimSet.BoomFrames.Length : 0)} fx={(type == PlantType.Cherry ? PrefabCherryFx : PrefabPapperFx)}");
            return idx;
        }

        /// <summary>樱桃/辣椒落地：挤开周围僵尸与其它植物，自身不占碰撞。</summary>
        void ClearSpaceForBoom(Vector2 center, int selfIdx)
        {
            float clearR = Mathf.Max(1.2f, BoomPlaceClearRadius);
            if (ZombieManager.Instance != null)
                ZombieManager.Instance.PushAwayFromPoint(center, clearR);
            PushPlantsAwayFromPoint(center, clearR, selfIdx);
        }

        void PushPlantsAwayFromPoint(Vector2 center, float clearRadius, int ignoreIdx)
        {
            if (_slots == null || clearRadius <= 0.01f) return;
            float r2 = clearRadius * clearRadius;
            for (int i = 0; i < _active.Count; i++)
            {
                int idx = _active[i];
                if (idx == ignoreIdx) continue;
                ref var s = ref _slots[idx];
                if (!s.Active) continue;
                if (s.Type == PlantType.Cherry || s.Type == PlantType.Papper) continue;

                Vector2 delta = s.Pos - center;
                float distSq = delta.sqrMagnitude;
                if (distSq > r2) continue;

                Vector2 away;
                if (distSq < 0.0001f)
                {
                    float ang = idx * 2.399963f;
                    away = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                }
                else away = delta / Mathf.Sqrt(distSq);

                Vector2 target = center + away * clearRadius;
                s.Pos = MoveWithBuildings(s.Pos, target - s.Pos, s.Radius);
                s.Vel = Vector2.zero;
                if (s.Agent != null)
                    s.Agent.transform.position = new Vector3(s.Pos.x, s.Pos.y, 0f);
            }
        }

        static Vector3 PlantBadgeOffset(PlantType type)
        {
            switch (type)
            {
                case PlantType.Nut: return new Vector3(0f, 1.5f, 0f);
                case PlantType.Cherry:
                case PlantType.Papper: return new Vector3(0f, 1.3f, 0f);
                default: return new Vector3(0f, 1.2f, 0f);
            }
        }

        /// <summary>挂头顶观众名/头像（仅弹幕召唤调用）。</summary>
        public void SetFanInfo(int index, string displayName, Sprite avatar)
        {
            if (index < 0 || index >= _slots.Length) return;
            ref var s = ref _slots[index];
            if (!s.Active) return;
            s.FanName = displayName ?? "";
            s.FanAvatar = avatar;
            TryAutoBindPrefabs();
            if (s.Agent != null && PrefabFanBadge != null)
                s.Agent.AttachFanBadge(PrefabFanBadge, PlantBadgeOffset(s.Type), FanBadgeFont, s.FanName, s.FanAvatar);
        }

        Vector2 MakeCrowdOffset(int salt)
        {
            // 稳定伪随机落在矩形群内，避免围成一圈
            float u = Mathf.Abs((salt * 12.9898f + 78.233f) % 1f);
            float v = Mathf.Abs((salt * 39.346f + 11.135f) % 1f);
            // 再混一点真随机，群感更自然
            u = Mathf.Repeat(u + Random.value * 0.35f, 1f);
            v = Mathf.Repeat(v + Random.value * 0.35f, 1f);
            var o = new Vector2(
                (u - 0.5f) * 2f * CrowdHalfWidth,
                (v - 0.5f) * 2f * CrowdHalfDepth);
            // 槽位不得落在玩家占位圈内，否则会一直往玩家身上挤
            float minR = Mathf.Max(SpawnKeepPlayerClear, PlayerKeepOut + PlayerContactPadding);
            if (o.sqrMagnitude < minR * minR)
            {
                Vector2 dir = o.sqrMagnitude > 0.0001f ? o.normalized : Vector2.right;
                o = dir * minR;
            }
            return o;
        }

        public float GetPlantContactRadius(float plantLogicRadius)
            => GetPlantContactRadius(PlantType.PeaShooter, plantLogicRadius);

        public float GetPlantContactRadius(PlantType type, float plantLogicRadius)
        {
            if (type == PlantType.Nut)
            {
                return Mathf.Max(NutMinContactRadius,
                    plantLogicRadius * Mathf.Max(1f, NutContactRadiusScale));
            }
            return Mathf.Max(PlantMinContactRadius,
                plantLogicRadius * Mathf.Max(1f, PlantContactRadiusScale));
        }

        float GetPlayerKeepOutForPlant(float plantRadius)
        {
            // 植物视觉占位 + 玩家半边，避免植物踩到身上
            float plantR = GetPlantContactRadius(plantRadius);
            return Mathf.Max(1.2f,
                plantR
                + Mathf.Max(0.4f, PlayerKeepOut) * 0.5f
                + Mathf.Max(0f, PlayerContactPadding));
        }

        bool IsPlayerStill()
        {
            if (Player2DVehicle.Instance != null && Player2DVehicle.Instance.IsDriving)
                return true;
            if (Player == null) return true;
            var rb = Player.GetComponent<Rigidbody2D>();
            return rb == null || rb.velocity.sqrMagnitude < 0.04f;
        }

        void PlaySpawnSfx(PlantType type)
        {
            // 统一播放种植音效（爆炸/点火等仍走各自技能音效）
            PlaySfx(string.IsNullOrEmpty(SfxPlantSpawn) ? "Game/种植" : SfxPlantSpawn);
        }

        public void PlayPeaHitSfx(bool ice)
        {
            // 寒冰额外一层冰晶；豆子打中僵尸一律 splat
            if (ice && !string.IsNullOrEmpty(SfxIceHit))
                PlaySfx(SfxIceHit, throttle: false);
            if (SfxPeaHit != null && SfxPeaHit.Length > 0)
                PlaySfx(SfxPeaHit[Random.Range(0, SfxPeaHit.Length)], throttle: true);
            else
                PlaySfx("Game/Plant/splat", throttle: true);
        }

        void PlaySfx(string url, bool throttle = false)
        {
            if (!EnableSfx || string.IsNullOrEmpty(url)) return;
            if (throttle)
            {
                float now = Time.time;
                if (now < _nextSfxTime) return;
                _nextSfxTime = now + Mathf.Max(0.02f, SfxMinInterval);
            }
            Sound.PlaySound(url, show_warn_log: false);
        }

        static string Pick(string a, string b)
        {
            if (string.IsNullOrEmpty(b)) return a;
            if (string.IsNullOrEmpty(a)) return b;
            return Random.value < 0.5f ? a : b;
        }

        static int RandomCardinalDir8()
        {
            int[] d = { 0, 2, 4, 6 };
            return d[Random.Range(0, d.Length)];
        }

        public void Kill(int index)
        {
            if (index < 0 || index >= _slots.Length) return;
            ref var s = ref _slots[index];
            if (!s.Active) return;
            DespawnSoil(ref s);
            s.Active = false;
            s.State = PlantState.Dead;
            if (s.Agent != null) s.Agent.Unbind();
            s.Agent = null;
            _active.Remove(index);
            _free.Push(index);
        }

        /// <summary>偷偷僵尸可偷：向日葵 / 豌豆 / 寒冰 / 坚果（不含辣椒、樱桃）。</summary>
        public static bool IsStealablePlant(PlantType type)
        {
            return type == PlantType.SunFlower
                   || type == PlantType.PeaShooter
                   || type == PlantType.IcePeaShooter
                   || type == PlantType.Nut;
        }

        /// <summary>随机挑一株可偷植物（优先屏内）。</summary>
        public bool TryPickRandomStealablePlant(out int index, out Vector2 pos)
        {
            index = -1;
            pos = default;
            if (_slots == null || _active.Count == 0) return false;

            GetViewBounds(out var vmin, out var vmax, 0.5f);
            var onScreen = new List<int>(16);
            var any = new List<int>(16);
            for (int i = 0; i < _active.Count; i++)
            {
                int idx = _active[i];
                ref var s = ref _slots[idx];
                if (!s.Active || !IsStealablePlant(s.Type)) continue;
                any.Add(idx);
                if (s.Pos.x >= vmin.x && s.Pos.x <= vmax.x && s.Pos.y >= vmin.y && s.Pos.y <= vmax.y)
                    onScreen.Add(idx);
            }
            var pool = onScreen.Count > 0 ? onScreen : any;
            if (pool.Count == 0) return false;
            index = pool[Random.Range(0, pool.Count)];
            pos = _slots[index].Pos;
            return true;
        }

        /// <summary>
        /// 从管理器拆走植物表现体（不回池），槽位释放。用于偷偷僵尸抓取。
        /// </summary>
        public bool TryDetachForSteal(int index, out PlantAgent agent, out PlantType type)
        {
            agent = null;
            type = default;
            if (index < 0 || index >= _slots.Length) return false;
            ref var s = ref _slots[index];
            if (!s.Active || s.Agent == null) return false;
            if (!IsStealablePlant(s.Type)) return false;

            agent = s.Agent;
            type = s.Type;
            DespawnSoil(ref s);
            s.Active = false;
            s.State = PlantState.Dead;
            s.Agent = null;
            agent.Index = -1;
            agent.Alive = false;
            _active.Remove(index);
            _free.Push(index);

            // 清掉其它植物对它的瞄准
            for (int i = 0; i < _active.Count; i++)
            {
                int j = _active[i];
                if (_slots[j].AimTargetIndex == index)
                    _slots[j].AimTargetIndex = -1;
            }
            return true;
        }

        public void ApplyDamage(int index, float damage, int attackerZombie = -1)
        {
            if (index < 0 || index >= _slots.Length) return;
            ref var s = ref _slots[index];
            if (!s.Active || damage <= 0f) return;
            // 一次性爆炸植物免疫伤害，否则落在尸堆里会被立刻打回对象池
            if (s.Type == PlantType.Cherry || s.Type == PlantType.Papper)
                return;
            s.Hp -= damage;
            s.FlashUntil = Time.time + 0.08f;
            if (attackerZombie >= 0)
                s.LastAttackerZombie = attackerZombie;
            if (s.Hp <= 0f)
                Kill(index);
        }

        /// <summary>范围内植物全部直接杀死（Boss 球等）。radius 为弹体半径，会再加植物占位半径。</summary>
        public int KillPlantsInRadius(Vector2 center, float radius)
        {
            if (_slots == null || radius <= 0f) return 0;
            float ballR = Mathf.Max(0.15f, radius);
            int killed = 0;
            // 倒序，避免 Kill 改 _active
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                int idx = _active[i];
                if (idx < 0 || idx >= _slots.Length) continue;
                ref var s = ref _slots[idx];
                if (!s.Active) continue;
                float plantR = GetPlantContactRadius(s.Type, s.Radius);
                float need = ballR + plantR;
                if ((s.Pos - center).sqrMagnitude > need * need) continue;
                Kill(idx);
                killed++;
            }
            return killed;
        }

        /// <summary>供僵尸嘲讽：在坚果嘲讽半径内取最近嘲讽植物。</summary>
        public bool TryGetTauntTarget(Vector2 from, float zombieChaseRange, out Vector2 targetPos, out int plantIndex)
        {
            targetPos = default;
            plantIndex = -1;
            float best = float.MaxValue;
            float chaseCap = zombieChaseRange > 0.01f ? zombieChaseRange : 99f;
            for (int i = 0; i < _active.Count; i++)
            {
                int idx = _active[i];
                ref var s = ref _slots[idx];
                if (!s.Active || !s.HasTaunt) continue;
                float tauntR = GetTune(s.Type).TauntRadius;
                float lim = Mathf.Min(chaseCap, Mathf.Max(0.5f, tauntR));
                float d = (s.Pos - from).sqrMagnitude;
                if (d > lim * lim) continue;
                if (d > best) continue;
                best = d;
                targetPos = s.Pos;
                plantIndex = idx;
            }
            return plantIndex >= 0;
        }

        /// <summary>最近可被僵尸攻击的植物（排除已爆炸结算完的一次性植物）。</summary>
        public bool TryGetNearestAttackablePlant(Vector2 from, float maxRange, out Vector2 targetPos, out int plantIndex)
        {
            targetPos = default;
            plantIndex = -1;
            float best = maxRange > 0.01f ? maxRange * maxRange : float.MaxValue;
            for (int i = 0; i < _active.Count; i++)
            {
                int idx = _active[i];
                ref var s = ref _slots[idx];
                if (!s.Active) continue;
                if (!IsAttackablePlant(s.Type, s.State)) continue;
                float d = (s.Pos - from).sqrMagnitude;
                if (d > best) continue;
                best = d;
                targetPos = s.Pos;
                plantIndex = idx;
            }
            return plantIndex >= 0;
        }

        static bool IsAttackablePlant(PlantType type, PlantState state)
        {
            // 樱桃/辣椒只走自身动画引爆，不被僵尸锁定/秒杀
            if (type == PlantType.Cherry || type == PlantType.Papper)
                return false;
            if (state == PlantState.Dead) return false;
            return type == PlantType.PeaShooter
                   || type == PlantType.IcePeaShooter
                   || type == PlantType.Nut
                   || type == PlantType.SunFlower;
        }

        public bool TryGetPlantPos(int index, out Vector2 pos, out float radius)
        {
            pos = default;
            radius = 0.4f;
            if (index < 0 || index >= _slots.Length) return false;
            ref var s = ref _slots[index];
            if (!s.Active) return false;
            pos = s.Pos;
            // 返回接触半径，供僵尸 keepOut / 出手距离使用（避免再二次放大）
            radius = GetPlantContactRadius(s.Type, s.Radius);
            return true;
        }

        /// <summary>供僵尸占位：枚举有体积的植物。radius 为接触半径（已按类型换算）。樱桃/辣椒不占位。</summary>
        public void ForEachPlantBody(System.Action<Vector2, float> fn)
        {
            if (fn == null || _slots == null) return;
            for (int i = 0; i < _active.Count; i++)
            {
                int idx = _active[i];
                ref var s = ref _slots[idx];
                if (!s.Active) continue;
                if (s.Type == PlantType.Cherry || s.Type == PlantType.Papper) continue;
                float r = GetPlantContactRadius(s.Type, Mathf.Max(0.25f, s.Radius));
                fn(s.Pos, r);
            }
        }

        /// <summary>收集中心附近的植物索引（用于登记走过门）。minY 有值时必须不低于该高度。</summary>
        public void CollectIndicesNear(Vector2 center, float radius, HashSet<int> dst, float? minY = null)
        {
            if (dst == null || _slots == null || radius <= 0f) return;
            float r2 = radius * radius;
            for (int i = 0; i < _active.Count; i++)
            {
                int idx = _active[i];
                ref var s = ref _slots[idx];
                if (!s.Active) continue;
                if (minY.HasValue && s.Pos.y < minY.Value) continue;
                if ((s.Pos - center).sqrMagnitude <= r2)
                    dst.Add(idx);
            }
        }

        /// <summary>只挪「碰过门」且仍在门上方的植物；围在屋外的不碰。</summary>
        public int EvictIds(HashSet<int> ids, float stillInsideMinY, Vector2 exitPos, float scatter = 0.8f)
        {
            if (ids == null || ids.Count == 0 || _slots == null) return 0;
            int n = 0;
            float scatterX = Mathf.Max(0.05f, scatter);
            foreach (int idx in ids)
            {
                if (idx < 0 || idx >= _slots.Length) continue;
                ref var s = ref _slots[idx];
                if (!s.Active) continue;
                Vector2 pos = s.Agent != null ? (Vector2)s.Agent.transform.position : s.Pos;
                if (pos.y < stillInsideMinY && s.Pos.y < stillInsideMinY) continue;

                float dx = Random.Range(-scatterX, scatterX);
                s.Pos = new Vector2(exitPos.x + dx, exitPos.y);
                s.Vel = Vector2.zero;
                if (s.Agent != null)
                    s.Agent.transform.position = new Vector3(s.Pos.x, s.Pos.y, 0f);
                if (s.Soil != null)
                    s.Soil.transform.position = SoilWorldPos(ref s);
                n++;
            }
            return n;
        }

        /// <summary>仅对指定索引：叠墙则沿方向顶出。</summary>
        public int PushClearIdsOfBuildings(HashSet<int> ids, Vector2 dir, int maxSteps = 6)
        {
            if (ids == null || ids.Count == 0 || _slots == null) return 0;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector2.down;
            dir.Normalize();
            float step = 0.55f;
            int n = 0;
            foreach (int idx in ids)
            {
                if (idx < 0 || idx >= _slots.Length) continue;
                ref var s = ref _slots[idx];
                if (!s.Active) continue;
                if (!OverlapsBuilding(s.Pos, s.Radius)) continue;

                for (int k = 0; k < maxSteps; k++)
                {
                    s.Pos += dir * step;
                    if (!OverlapsBuilding(s.Pos, s.Radius)) break;
                }
                s.Vel = Vector2.zero;
                if (s.Agent != null)
                    s.Agent.transform.position = new Vector3(s.Pos.x, s.Pos.y, 0f);
                n++;
            }
            return n;
        }

        void Update()
        {
            if (_slots == null) return;
            ResolvePlayer();
            // 有框选时由 PlantBoxSelect 处理 Q/E；否则仍切换附近射手
            bool boxSelecting = PlantBoxSelect.Instance != null && PlantBoxSelect.Instance.HasSelection;
            if (!boxSelecting)
            {
                if (Input.GetKeyDown(SitKey))
                    SetNearbyShooterPose(PlantPose.Sit);
                if (Input.GetKeyDown(StandKey))
                    SetNearbyShooterPose(PlantPose.Stand);
            }

            float dt = Time.deltaTime;
            Vector2 playerPos = Player != null ? (Vector2)Player.position : Vector2.zero;

            for (int ai = _active.Count - 1; ai >= 0; ai--)
            {
                int idx = _active[ai];
                if (idx < 0 || idx >= _slots.Length) continue;
                ref var s = ref _slots[idx];
                if (!s.Active) continue;

                var tune = GetTune(s.Type);
                if (s.AtkCd > 0f) s.AtkCd -= dt;
                if (s.HealCd > 0f) s.HealCd -= dt;

                switch (s.Type)
                {
                    case PlantType.PeaShooter:
                    case PlantType.IcePeaShooter:
                        TickShooter(ref s, idx, tune, playerPos, dt);
                        break;
                    case PlantType.Cherry:
                    case PlantType.Papper:
                        TickBoom(ref s, idx, tune, dt);
                        break;
                    case PlantType.Nut:
                        TickNut(ref s, tune, dt);
                        break;
                    case PlantType.SunFlower:
                        TickSun(ref s, idx, tune, playerPos, dt);
                        break;
                }

                // TickBoom 可能已 Kill，勿再改已回收槽位
                if (!s.Active || s.Agent == null) continue;

                Vector2 before = s.Pos;
                Vector2 delta = s.Vel * dt;
                s.Pos = MoveWithBuildings(s.Pos, delta, s.Radius);
                // 几乎挪不动（贴墙/卡死）→ 下帧忽略植物间隔，允许重叠挤过
                if (delta.sqrMagnitude > 0.0004f)
                {
                    float moved2 = (s.Pos - before).sqrMagnitude;
                    s.CrowdBlocked = moved2 < delta.sqrMagnitude * 0.2f;
                }
                else if (OverlapsBuilding(s.Pos, s.Radius * 0.85f))
                {
                    s.CrowdBlocked = true;
                    s.Pos = PushOutOfBuilding(s.Pos, s.Radius);
                }
                else
                {
                    s.CrowdBlocked = false;
                }

                if (s.Agent != null)
                    s.Agent.transform.position = new Vector3(s.Pos.x, s.Pos.y, 0f);

                if (s.Soil != null)
                {
                    var soilPos = SoilWorldPos(ref s);
                    s.Soil.transform.position = soilPos;
                    s.Soil.Tick(dt, soilPos.y);
                }

                float fps = FpsFor(tune, s.State);
                float hp01 = s.MaxHp > 0.01f ? Mathf.Clamp01(s.Hp / s.MaxHp) : 1f;
                bool flash = Time.time < s.FlashUntil;
                if (s.Agent != null)
                {
                    if (s.Type == PlantType.SunFlower)
                        ApplySunTint(ref s);
                    else
                        s.Agent.SetTintMul(Color.white);
                    // 向日葵移动也用待机帧
                    var visState = s.Type == PlantType.SunFlower ? PlantState.Idle : s.State;
                    s.Agent.ApplyVisual(s.Pose, visState, s.Dir, s.AnimTime, s.Pos.y, flash, fps, hp01);
                    if (s.Type == PlantType.Cherry || s.Type == PlantType.Papper)
                        s.Agent.SetContactDebug(0f, false);
                    else
                        s.Agent.SetContactDebug(GetPlantContactRadius(s.Type, s.Radius), ShowContactDebug);
                }

                s.AnimTime += dt;
            }

            // 跟随/停下统一硬间距（最终以 FollowSepX/Y 为准）
            ResolvePlantHardSpacing();
            // 硬间距可能把植物推进玩家，最后再挡一次
            if (Player != null)
                ResolvePlayerPlantSeparation(playerPos);
        }

        void ApplySunTint(ref Slot s)
        {
            if (s.Agent == null) return;
            // HealPulse: 0=暗 1=亮；平时保持偏亮
            float p = s.Healing ? Mathf.Clamp01(s.HealPulse) : 1f;
            float b = Mathf.Lerp(0.28f, 1.15f, p);
            s.Agent.SetTintMul(new Color(b, b * 0.95f, b * 0.55f, 1f));
        }

        float FpsFor(PlantTune tune, PlantState state)
        {
            switch (state)
            {
                case PlantState.Move: return tune.MoveAnimFps;
                case PlantState.Attack: return tune.AttackAnimFps;
                case PlantState.Appear: return tune.AppearAnimFps;
                case PlantState.Trigger: return tune.TriggerAnimFps;
                default: return tune.IdleAnimFps;
            }
        }

        void TickShooter(ref Slot s, int idx, PlantTune tune, Vector2 playerPos, float dt)
        {
            // Appear → Stand Idle
            if (s.State == PlantState.Appear)
            {
                s.Vel = Vector2.zero;
                s.Follow = true;
                s.Pose = PlantPose.Stand;
                int frames = s.Agent != null && s.Agent.AnimSet != null
                    ? s.Agent.AnimSet.GetFrameCount(s.Pose, PlantState.Appear, s.Dir)
                    : 8;
                float len = frames / Mathf.Max(0.1f, tune.AppearAnimFps);
                if (s.AnimTime >= len)
                {
                    s.State = PlantState.Idle;
                    s.AnimTime = 0f;
                }
                return;
            }

            bool canFollow = s.Pose == PlantPose.Stand && s.Follow && s.State != PlantState.Attack;
            bool hasTarget = false;
            Vector2 targetPos = default;

            // 旧场景 AttackRange 若仍是 9，按至少 18 索敌；锁定目标防等距乱转
            float atkRange = Mathf.Max(18f, tune.AttackRange);
            hasTarget = TryPickShooterTarget(ref s, atkRange, out targetPos);
            if (hasTarget)
            {
                Vector2 d = targetPos - s.Pos;
                if (d.sqrMagnitude > 0.0001f)
                {
                    s.AimDir = d.normalized;
                    s.Dir = DirIndex(s.AimDir);
                }
            }
            else
            {
                s.AimTargetIndex = -1;
            }

            // 攻击中：不移动，到事件点吐豆
            if (s.State == PlantState.Attack)
            {
                s.Vel = Vector2.zero;
                s.SkillElapsed += dt;
                if (!s.SkillEventDone && s.SkillElapsed >= Mathf.Max(0.02f, tune.ShootEventTime))
                {
                    s.SkillEventDone = true;
                    FirePea(ref s, tune, s.AimDir.sqrMagnitude > 0.0001f ? s.AimDir : Vector2.right);
                }

                int frames = s.Agent != null && s.Agent.AnimSet != null
                    ? s.Agent.AnimSet.GetFrameCount(s.Pose, PlantState.Attack, s.Dir)
                    : 8;
                float len = frames / Mathf.Max(0.1f, tune.AttackAnimFps);
                if (s.AnimTime >= len)
                {
                    s.State = PlantState.Idle;
                    s.AnimTime = 0f;
                }
                return;
            }

            // 开火
            if (hasTarget && s.AtkCd <= 0f)
            {
                s.State = PlantState.Attack;
                s.AnimTime = 0f;
                s.SkillElapsed = 0f;
                s.SkillEventDone = false;
                s.AtkCd = tune.AttackCooldownForPose(s.Pose);
                s.Vel = Vector2.zero;
                return;
            }

            // 跟随玩家：群聚偏移，不围圈
            if (canFollow && Player != null)
                ApplyCrowdFollow(ref s, idx, tune, playerPos, faceMoveDir: !hasTarget);
            else
            {
                s.State = PlantState.Idle;
                s.Vel = Vector2.zero;
            }
        }

        bool TryPickShooterTarget(ref Slot s, float atkRange, out Vector2 targetPos)
        {
            targetPos = default;
            if (ZombieManager.Instance == null) return false;

            // 朝向取最近僵尸；子弹直线飞行，命中沿途最先碰到的单位（不锁死固定目标）
            if (!ZombieManager.Instance.TryGetNearestZombie(s.Pos, atkRange, out int idx, out targetPos))
            {
                s.AimTargetIndex = -1;
                return false;
            }
            s.AimTargetIndex = idx;
            return true;
        }

        void ApplyCrowdFollow(ref Slot s, int selfIdx, PlantTune tune, Vector2 playerPos, bool faceMoveDir)
        {
            float keep = GetPlayerKeepOutForPlant(s.Radius);
            Vector2 slot = playerPos + s.CrowdOffset;
            // 槽位钳在玩家外壳外
            Vector2 slotOff = slot - playerPos;
            if (slotOff.sqrMagnitude < keep * keep)
            {
                Vector2 dir = slotOff.sqrMagnitude > 0.0001f ? slotOff.normalized : Vector2.up;
                slot = playerPos + dir * keep;
            }

            Vector2 to = slot - s.Pos;
            float stop = Mathf.Max(0.45f, tune.FollowStopDistance);
            bool nearSlot = to.sqrMagnitude <= stop * stop;

            Vector2 fromPlayer = s.Pos - playerPos;
            float dPlayerSq = fromPlayer.sqrMagnitude;
            bool outsidePlayer = dPlayerSq >= keep * keep * 0.96f;
            bool playerStill = IsPlayerStill();

            // 玩家不动：已到槽位附近、或已贴在占位外缘却还想往里走 → 直接待机
            if (nearSlot || (playerStill && outsidePlayer && dPlayerSq <= (keep + stop) * (keep + stop)
                             && to.sqrMagnitude <= (stop * 2.5f) * (stop * 2.5f)))
            {
                s.State = PlantState.Idle;
                s.Vel = Vector2.zero;
                return;
            }

            // 已在玩家外壳上，追槽方向若继续往玩家心里挤 → 停
            if (dPlayerSq <= keep * keep * 1.05f && to.sqrMagnitude > 0.0001f
                && Vector2.Dot(to, fromPlayer) < 0f)
            {
                s.State = PlantState.Idle;
                s.Vel = Vector2.zero;
                return;
            }

            s.State = s.Type == PlantType.SunFlower ? PlantState.Idle : PlantState.Move;
            Vector2 desired = to.normalized;
            float spd = tune.MoveSpeed;
            if (s.Type == PlantType.SunFlower && spd < 0.5f) spd = 20f;
            if (s.CrowdBlocked)
                spd *= 0.75f;
            s.Vel = desired * Mathf.Max(0.5f, spd);
            if (faceMoveDir)
                s.Dir = DirIndex(to);
        }

        /// <summary>植物不得叠进玩家（只推植物）。</summary>
        void ResolvePlayerPlantSeparation(Vector2 playerPos)
        {
            // 开车时玩家逻辑点在车内，植物占位交给车体
            if (Player2DVehicle.Instance != null && Player2DVehicle.Instance.IsDriving)
                return;

            RefreshPlayerContactDebug(playerPos);

            const int iters = 3;
            for (int it = 0; it < iters; it++)
            {
                for (int i = 0; i < _active.Count; i++)
                {
                    int idx = _active[i];
                    ref var s = ref _slots[idx];
                    if (!s.Active) continue;
                    // 坐地植物也别压玩家
                    float keep = GetPlayerKeepOutForPlant(s.Radius);
                    Vector2 delta = s.Pos - playerPos;
                    float distSq = delta.sqrMagnitude;
                    if (distSq >= keep * keep) continue;

                    Vector2 away;
                    if (distSq < 0.00001f)
                    {
                        float ang = idx * 2.399963f;
                        away = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                    }
                    else
                    {
                        away = delta / Mathf.Sqrt(distSq);
                    }

                    Vector2 target = playerPos + away * keep;
                    s.Pos = MoveWithBuildings(s.Pos, target - s.Pos, s.Radius);
                    // 清掉朝玩家内的速度
                    float vn = Vector2.Dot(s.Vel, away);
                    if (vn < 0f) s.Vel -= away * vn;
                    if (s.Agent != null)
                        s.Agent.transform.position = new Vector3(s.Pos.x, s.Pos.y, 0f);
                }
            }
        }

        void RefreshPlayerContactDebug(Vector2 playerPos)
        {
            if (Player == null) return;
            var ring = Player.GetComponent<Game.Common.SimContactRing>();
            if (!ShowContactDebug)
            {
                if (ring != null) ring.SetVisible(false);
                return;
            }
            // 玩家环 = 相对普通植物逻辑半径的 keep，调 PlayerKeepOut / Padding / 植物倍率时会变
            float sampleKeep = GetPlayerKeepOutForPlant(0.45f);
            ring = Game.Common.SimContactRing.EnsureOn(Player, new Color(0.3f, 0.75f, 1f, 0.3f), sampleKeep);
            ring.SetRadius(sampleKeep);
            ring.SetVisible(true);
        }

        /// <summary>跟随植物用 FollowSep；坚果用接触半径互相推开（否则种太近会卡僵尸）。</summary>
        void ResolvePlantHardSpacing()
        {
            float needX = Mathf.Max(0.4f, FollowSepX);
            float needY = Mathf.Max(0.4f, FollowSepY);
            int iters = Mathf.Max(1, FollowSepIterations);
            for (int it = 0; it < iters; it++)
            {
                for (int i = 0; i < _active.Count; i++)
                {
                    int ia = _active[i];
                    ref var a = ref _slots[ia];
                    if (!a.Active) continue;
                    bool aFollow = a.Pose == PlantPose.Stand && a.Follow;
                    bool aNut = a.Type == PlantType.Nut;
                    if (!aFollow && !aNut) continue;

                    for (int j = i + 1; j < _active.Count; j++)
                    {
                        int ib = _active[j];
                        ref var b = ref _slots[ib];
                        if (!b.Active) continue;
                        bool bFollow = b.Pose == PlantPose.Stand && b.Follow;
                        bool bNut = b.Type == PlantType.Nut;
                        if (!bFollow && !bNut) continue;
                        // 跟随只和跟随挤；坚果和坚果/跟随都挤开
                        if (!aNut && !bNut && !(aFollow && bFollow)) continue;

                        float pairX = needX;
                        float pairY = needY;
                        if (aNut || bNut)
                        {
                            float ra = GetPlantContactRadius(a.Type, a.Radius);
                            float rb = GetPlantContactRadius(b.Type, b.Radius);
                            float minDist = (ra + rb) * 0.95f;
                            pairX = Mathf.Max(pairX, minDist);
                            pairY = Mathf.Max(pairY, minDist);
                        }

                        float dx = a.Pos.x - b.Pos.x;
                        float dy = a.Pos.y - b.Pos.y;
                        float adx = Mathf.Abs(dx);
                        float ady = Mathf.Abs(dy);
                        if (adx >= pairX || ady >= pairY) continue;

                        float penX = pairX - adx;
                        float penY = pairY - ady;
                        Vector2 corr;
                        if (penX < penY)
                        {
                            float sx = dx >= 0f ? 1f : -1f;
                            if (adx < 0.00001f) sx = (ia > ib) ? 1f : -1f;
                            corr = new Vector2(sx * penX * 0.5f, 0f);
                        }
                        else
                        {
                            float sy = dy >= 0f ? 1f : -1f;
                            if (ady < 0.00001f) sy = (ia > ib) ? 1f : -1f;
                            corr = new Vector2(0f, sy * penY * 0.5f);
                        }

                        // 坚果不移动：只推开可跟随的一方；两坚果都固定则跳过（生成时已拉间隔）
                        if (aNut && bNut) continue;
                        if (aNut)
                        {
                            Vector2 bNext = MoveWithBuildings(b.Pos, -corr * 2f, b.Radius);
                            if ((bNext - b.Pos).sqrMagnitude > 0.00001f)
                            {
                                b.Pos = bNext;
                                if (b.Agent != null)
                                    b.Agent.transform.position = new Vector3(b.Pos.x, b.Pos.y, 0f);
                            }
                            continue;
                        }
                        if (bNut)
                        {
                            Vector2 aNext = MoveWithBuildings(a.Pos, corr * 2f, a.Radius);
                            if ((aNext - a.Pos).sqrMagnitude > 0.00001f)
                            {
                                a.Pos = aNext;
                                if (a.Agent != null)
                                    a.Agent.transform.position = new Vector3(a.Pos.x, a.Pos.y, 0f);
                            }
                            continue;
                        }

                        Vector2 aMove = MoveWithBuildings(a.Pos, corr, a.Radius);
                        Vector2 bMove = MoveWithBuildings(b.Pos, -corr, b.Radius);
                        bool aMoved = (aMove - a.Pos).sqrMagnitude > 0.00001f;
                        bool bMoved = (bMove - b.Pos).sqrMagnitude > 0.00001f;
                        if (!aMoved && !bMoved) continue;
                        if (aMoved) a.Pos = aMove;
                        if (bMoved) b.Pos = bMove;
                        if (a.Agent != null)
                            a.Agent.transform.position = new Vector3(a.Pos.x, a.Pos.y, 0f);
                        if (b.Agent != null)
                            b.Agent.transform.position = new Vector3(b.Pos.x, b.Pos.y, 0f);
                    }
                }
            }
        }

        Vector2 MoveWithBuildings(Vector2 from, Vector2 delta, float radius)
        {
            float len = delta.magnitude;
            if (len < 0.0000001f) return from;

            float maxStep = Mathf.Max(0.15f, radius * 0.45f);
            if (len <= maxStep)
                return TryMovePlant(from, delta, radius);

            int steps = Mathf.Clamp(Mathf.CeilToInt(len / maxStep), 1, 8);
            Vector2 step = delta / steps;
            Vector2 pos = from;
            for (int i = 0; i < steps; i++)
            {
                Vector2 next = TryMovePlant(pos, step, radius);
                if ((next - pos).sqrMagnitude < 0.00000001f)
                    break;
                pos = next;
            }
            return pos;
        }

        Vector2 TryMovePlant(Vector2 from, Vector2 delta, float radius)
        {
            if (delta.sqrMagnitude < 0.0000001f) return from;

            Vector2 full = from + delta;
            if (!OverlapsBuildingOrPlayer(full, radius)) return full;

            Vector2 xOnly = from + new Vector2(delta.x, 0f);
            bool xOk = !OverlapsBuildingOrPlayer(xOnly, radius);
            Vector2 yOnly = from + new Vector2(0f, delta.y);
            bool yOk = !OverlapsBuildingOrPlayer(yOnly, radius);

            if (xOk && yOk)
                return Mathf.Abs(delta.x) >= Mathf.Abs(delta.y) ? xOnly : yOnly;
            if (xOk) return xOnly;
            if (yOk) return yOnly;
            return from;
        }

        bool OverlapsBuildingOrPlayer(Vector2 pos, float radius)
        {
            if (OverlapsPlayer(pos, radius)) return true;
            return OverlapsBuilding(pos, radius);
        }

        bool OverlapsPlayer(Vector2 pos, float radius)
        {
            if (Player == null) return false;
            if (Player2DVehicle.Instance != null && Player2DVehicle.Instance.IsDriving)
                return false;
            float keep = GetPlayerKeepOutForPlant(radius);
            return ((Vector2)Player.position - pos).sqrMagnitude < keep * keep;
        }

        bool OverlapsBuilding(Vector2 pos, float radius)
        {
            if (CarRegistry.OverlapsParked(pos, radius * 0.85f))
                return true;

            float r = Mathf.Max(0.12f, radius);
            int n = Physics2D.OverlapCircleNonAlloc(pos, r, _overlapCols, BuildingMask);
            for (int i = 0; i < n; i++)
            {
                var col = _overlapCols[i];
                if (col == null || col.isTrigger) continue;
                if (IsBuildingCollider(col)) return true;
            }
            return false;
        }

        Vector2 PushOutOfBuilding(Vector2 pos, float radius)
        {
            Vector2 ejected = CarRegistry.PushOutOfParked(pos, radius * 0.95f);
            if ((ejected - pos).sqrMagnitude > 0.0001f)
                pos = ejected;

            float r = radius * 0.9f;
            int n = Physics2D.OverlapCircleNonAlloc(pos, r, _overlapCols, BuildingMask);
            for (int i = 0; i < n; i++)
            {
                var col = _overlapCols[i];
                if (col == null || col.isTrigger) continue;
                if (!IsBuildingCollider(col)) continue;
                if (col.GetComponentInParent<CarVehicle>() != null) continue;

                Vector2 closest = col.ClosestPoint(pos);
                Vector2 away = pos - closest;
                if (away.sqrMagnitude < 0.0001f)
                {
                    var b = col.bounds;
                    away = (Vector2)pos - (Vector2)b.center;
                    if (away.sqrMagnitude < 0.0001f) away = Vector2.up;
                }
                away.Normalize();
                pos = closest + away * (r + 0.02f);
            }
            return pos;
        }

        static bool IsBuildingCollider(Collider2D col)
        {
            if (!col.TryGetComponent(out CityBlockMarker marker))
                marker = col.GetComponentInParent<CityBlockMarker>();
            if (marker != null && marker.Kind == CityBlockKind.Building)
                return true;

            var car = col.GetComponentInParent<CarVehicle>();
            return car != null && !car.IsOccupied && !col.isTrigger && col.enabled;
        }

        void FirePea(ref Slot s, PlantTune tune, Vector2 dir)
        {
            bool ice = s.Type == PlantType.IcePeaShooter;
            var prefab = ice ? PrefabIcePeaBullet : PrefabPeaBullet;
            if (prefab == null) return;
            Vector3 origin = new Vector3(s.Pos.x, s.Pos.y + 0.35f, 0f);
            var go = SimplePool.Spawn(prefab, origin, Quaternion.identity);
            var bullet = go.GetComponent<PlantBullet>();
            if (bullet == null) bullet = go.AddComponent<PlantBullet>();
            var frames = ice
                ? (_iceFrames != null && _iceFrames.Length > 0 ? _iceFrames : bullet.Frames)
                : (_peaFrames != null && _peaFrames.Length > 0 ? _peaFrames : bullet.Frames);
            float bulletScale = tune.BulletVisualScale > 0.01f ? tune.BulletVisualScale : 8f;
            // 命中半径随视觉缩放略放大，避免看起来打中却没伤
            float hitR = Mathf.Max(0.2f, tune.BulletHitRadius * Mathf.Lerp(1f, bulletScale / 8f, 0.35f));
            bullet.Launch(dir, frames, tune.BulletSpeed, tune.BulletDamage, tune.BulletLifetime, hitR, 12f, bulletScale, ice);
            PlaySfx(ice ? Pick(SfxIceThrow, SfxPeaThrow) : Pick(SfxPeaThrow, SfxPeaThrowAlt), throttle: true);
        }

        void TickBoom(ref Slot s, int idx, PlantTune tune, float dt)
        {
            s.Vel = Vector2.zero;
            s.State = PlantState.Trigger;
            s.SkillElapsed += dt;

            int frames = s.Agent != null && s.Agent.AnimSet != null
                ? s.Agent.AnimSet.GetFrameCount(s.Pose, PlantState.Trigger, s.Dir)
                : 6;
            frames = Mathf.Max(1, frames);
            float fps = Mathf.Max(0.1f, tune.TriggerAnimFps);
            float animLen = frames / fps;

            // 植物自身动画播完后再生成特效并结算伤害
            if (s.AnimTime < animLen) return;
            if (!s.SkillEventDone)
                FireBoom(ref s, tune);
            Kill(idx);
        }

        void FireBoom(ref Slot s, PlantTune tune)
        {
            s.SkillEventDone = true;
            if (s.Type == PlantType.Cherry)
                BoomCherry(s.Pos, tune);
            else
                BoomPapper(s.Pos, tune);
        }

        void BoomCherry(Vector2 pos, PlantTune tune)
        {
            if (PrefabCherryFx == null) TryAutoBindPrefabs();
            if (PrefabCherryFx == null)
            {
                Debug.LogError("[Plant] PrefabCherryFx 未绑定，樱桃爆炸特效无法生成");
                return;
            }
            PlaySfx(SfxCherryBoom);
            SpawnBoomFx(PrefabCherryFx, pos, tune.CherryFxScale, tune.BoomFxAnimFps);
            if (ZombieManager.Instance != null)
                ZombieManager.Instance.ApplyExplosionToNormalInRadius(pos, tune.CherryRadius, tune.BoomDamage);
        }

        void BoomPapper(Vector2 pos, PlantTune tune)
        {
            if (PrefabPapperFx == null) TryAutoBindPrefabs();
            if (PrefabPapperFx == null)
            {
                Debug.LogError("[Plant] PrefabPapperFx 未绑定，辣椒爆炸特效无法生成");
                return;
            }
            PlaySfx(Pick(SfxPapper, "Game/Plant/ignite"));

            // 整段十字一次结算，避免按小火球半径漏伤
            float dmg = Mathf.Max(5f, tune.BoomDamage);
            if (ZombieManager.Instance != null)
            {
                ZombieManager.Instance.ApplyExplosionToNormalInCross(
                    pos,
                    tune.PapperHalfWidth,
                    tune.PapperHalfLength,
                    dmg);
            }

            StartCoroutine(SpawnPapperFxSpread(pos, tune));
        }

        /// <summary>辣椒火焰：从中心往两端，每隔 0.04 秒出现一个。</summary>
        IEnumerator SpawnPapperFxSpread(Vector2 pos, PlantTune tune)
        {
            int n = Mathf.Max(1, tune.PapperFxCount);
            float halfLen = Mathf.Max(0.5f, tune.PapperHalfLength);
            float spacing = tune.PapperFxSpacing > 0.01f
                ? tune.PapperFxSpacing
                : (n <= 1 ? 0f : (halfLen * 2f) / (n - 1));
            float scale = tune.PapperFxScale;
            float fps = tune.BoomFxAnimFps;

            var points = new List<(Vector2 p, float dist)>(n * 2);
            for (int i = 0; i < n; i++)
            {
                float x = n == 1 ? 0f : -halfLen + spacing * i;
                points.Add((pos + new Vector2(x, 0f), Mathf.Abs(x)));
            }
            for (int i = 0; i < n; i++)
            {
                float y = n == 1 ? 0f : -halfLen + spacing * i;
                if (n > 1 && Mathf.Abs(y) < spacing * 0.25f) continue; // 中心只播一次
                points.Add((pos + new Vector2(0f, y), Mathf.Abs(y)));
            }

            points.Sort((a, b) => a.dist.CompareTo(b.dist));

            const float stepDelay = 0.04f;
            int count = points.Count;
            for (int i = 0; i < count; i++)
            {
                SpawnBoomFx(PrefabPapperFx, points[i].p, scale, fps);
                if (i < count - 1)
                    yield return new WaitForSeconds(stepDelay);
            }
        }

        void SpawnBoomFx(GameObject prefab, Vector2 pos, float visualScale, float animFps)
        {
            if (prefab == null) return;
            var go = SimplePool.Spawn(prefab, new Vector3(pos.x, pos.y, 0f), Quaternion.identity);
            if (go == null) return;
            var fx = go.GetComponent<PlantBoomFx>();
            if (fx == null) fx = go.AddComponent<PlantBoomFx>();

            Sprite[] frames = null;
            var src = prefab.GetComponent<PlantBoomFx>();
            if (src != null && src.Frames != null && src.Frames.Length > 0)
                frames = src.Frames;
            else if (fx.Frames != null && fx.Frames.Length > 0)
                frames = fx.Frames;

            if (frames == null || frames.Length == 0)
                Debug.LogError($"[Plant] 特效无序列帧: {prefab.name}");

            fx.Play(pos, frames, animFps, visualScale > 0.01f ? visualScale : 1f);
        }

        void TickNut(ref Slot s, PlantTune tune, float dt)
        {
            s.Vel = Vector2.zero;
            s.Pose = PlantPose.Sit;
            s.Follow = false;
            s.HasTaunt = true;
            s.State = PlantState.Idle;

            // 面朝正在攻击它的僵尸
            if (s.LastAttackerZombie >= 0 && ZombieManager.Instance != null &&
                ZombieManager.Instance.TryGetZombiePos(s.LastAttackerZombie, out var zpos))
            {
                Vector2 d = zpos - s.Pos;
                if (d.sqrMagnitude > 0.01f)
                    s.Dir = DirIndex(d);
            }
        }

        void TickSun(ref Slot s, int selfIdx, PlantTune tune, Vector2 playerPos, float dt)
        {
            s.HasTaunt = false;
            // 站立跟随，坐下种地（仍用待机帧 + 土堆）
            s.Follow = s.Pose == PlantPose.Stand;

            // 始终面朝玩家
            Vector2 toPlayer = playerPos - s.Pos;
            if (toPlayer.sqrMagnitude > 0.01f)
                s.Dir = DirIndex(toPlayer);

            // 仅站立时跟随（表现仍用待机帧）
            if (Player != null && s.Pose == PlantPose.Stand && s.Follow && !s.Healing)
                ApplyCrowdFollow(ref s, selfIdx, tune, playerPos, faceMoveDir: false);
            else
                s.Vel = Vector2.zero;

            s.State = PlantState.Idle;

            // 产阳光脉冲：由暗变亮，峰值弹出小太阳
            float pulseLen = Mathf.Max(0.25f, SunHealPulseDuration);
            if (s.Healing)
            {
                s.Vel = Vector2.zero;
                s.SkillElapsed += dt;
                s.HealPulse = Mathf.Clamp01(s.SkillElapsed / pulseLen);
                if (!s.SkillEventDone && s.HealPulse >= 0.92f)
                {
                    s.SkillEventDone = true;
                    int amount = Mathf.Max(1, tune.SunProduceAmount);
                    SpawnSunPickup(s.Pos + Vector2.up * 0.35f, amount);
                    PlaySfx(Pick(SfxSunChime, SfxSunHeal), throttle: true);
                }
                if (s.SkillElapsed >= pulseLen)
                {
                    s.Healing = false;
                    s.HealPulse = 1f;
                    s.HealCd = Mathf.Max(0.2f, tune.HealInterval);
                }
                return;
            }

            s.HealPulse = 1f;
            if (s.HealCd > 0f) return;

            s.Healing = true;
            s.SkillElapsed = 0f;
            s.SkillEventDone = false;
            s.HealPulse = 0f;
            s.Vel = Vector2.zero;
        }

        void SetNearbyShooterPose(PlantPose pose)
        {
            GetViewBounds(out var min, out var max, -ToggleViewMargin);
            _toggleBuffer.Clear();
            for (int i = 0; i < _active.Count; i++)
            {
                int idx = _active[i];
                ref var s = ref _slots[idx];
                if (!s.Active) continue;
                if (!CanTogglePose(s.Type)) continue;
                if (s.State == PlantState.Appear) continue;
                if (s.Pose == pose) continue;
                if (s.Pos.x < min.x || s.Pos.x > max.x || s.Pos.y < min.y || s.Pos.y > max.y) continue;
                _toggleBuffer.Add(idx);
            }

            if (_toggleBuffer.Count == 0) return;
            PlaySfx(SfxPoseToggle);
            for (int i = 0; i < _toggleBuffer.Count; i++)
                SetPlantPose(_toggleBuffer[i], pose);
        }

        void GetViewBounds(out Vector2 min, out Vector2 max, float pad)
        {
            if (WorldCamera == null) WorldCamera = Camera.main;
            Camera cam = WorldCamera != null ? WorldCamera : Camera.main;
            if (cam != null && cam.orthographic)
            {
                float h = cam.orthographicSize;
                float w = h * cam.aspect;
                // pad 向内收缩，保证点落在可见区
                float insetX = Mathf.Min(pad, w * 0.45f);
                float insetY = Mathf.Min(pad, h * 0.45f);
                Vector3 c = cam.transform.position;
                min = new Vector2(c.x - w + insetX, c.y - h + insetY);
                max = new Vector2(c.x + w - insetX, c.y + h - insetY);
                return;
            }

            ResolvePlayer();
            if (Player != null)
            {
                Vector2 c = Player.position;
                min = c - new Vector2(12f, 8f);
                max = c + new Vector2(12f, 8f);
            }
            else
            {
                min = Vector2.one * -20f;
                max = Vector2.one * 20f;
            }
        }

        void SetPlantPose(int index, PlantPose pose)
        {
            ref var s = ref _slots[index];
            if (!s.Active) return;
            if (s.Pose == pose) return;
            s.Pose = pose;
            s.State = PlantState.Idle;
            s.AnimTime = 0f;
            s.Vel = Vector2.zero;

            if (pose == PlantPose.Sit)
            {
                s.Follow = false;
                EnsureSoil(ref s);
            }
            else
            {
                s.Follow = true;
                DespawnSoil(ref s);
            }
        }

        Vector3 SoilWorldPos(ref Slot s)
        {
            var tune = GetTune(s.Type);
            Vector2 o = tune != null ? tune.SoilOffset : new Vector2(0f, 1f);
            return new Vector3(s.Pos.x + o.x, s.Pos.y + o.y, 0f);
        }

        void EnsureSoil(ref Slot s)
        {
            if (s.Soil != null) return;
            if (PrefabSoil == null) return;
            var go = SimplePool.Spawn(PrefabSoil, SoilWorldPos(ref s), Quaternion.identity);
            var soil = go.GetComponent<PlantSoilVisual>();
            if (soil == null) soil = go.AddComponent<PlantSoilVisual>();
            if (soil.Renderer == null) soil.Renderer = go.GetComponentInChildren<SpriteRenderer>();
            soil.PlayAppear();
            s.Soil = soil;
        }

        void DespawnSoil(ref Slot s)
        {
            if (s.Soil == null) return;
            s.Soil.HideAndDespawn();
            s.Soil = null;
        }

        static int DirIndex(Vector2 v)
        {
            if (v.sqrMagnitude < 0.0001f) return 6;
            float ang = Mathf.Atan2(v.y, v.x);
            if (ang < 0f) ang += Mathf.PI * 2f;
            int idx = Mathf.RoundToInt(ang / (Mathf.PI * 0.25f)) & 7;
            return idx;
        }
    }
}
