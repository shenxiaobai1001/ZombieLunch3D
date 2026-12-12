using System.Collections.Generic;
using Game.Car;
using Game.CityMap;
using Game.Common;
using Game.Plant;
using Game.Player2D;
using UnityEngine;

namespace Game.Zombie
{
    /// <summary>
    /// 海量僵尸集中模拟：追击、分离、集中换帧、生成接口。
    /// </summary>
    public sealed class ZombieManager : MonoBehaviour
    {
        public static ZombieManager Instance { get; private set; }

        [Header("引用")]
        public Transform Player;
        [Header("头顶观众牌（仅弹幕召唤；预制体可编辑）")]
        public GameObject PrefabFanBadge;
        public Font FanBadgeFont;
        public Camera WorldCamera;

        [Header("预制体（编辑器工具生成后拖入，或运行时 Loaded 加载）")]
        public GameObject PrefabNormal;
        public GameObject PrefabAllstar;
        public GameObject PrefabBall;
        public GameObject PrefabGiant;
        public GameObject PrefabIcecar;
        public GameObject PrefabBoss;

        [Header("容量")]
        public int MaxZombies = 8192;
        public int PoolPreloadPerType = 256;

        [Header("开局散落 / 人口（探索向：全图待机，靠近才追）")]
        public bool ScatterOnStart = true;
        [Tooltip("开局在全图马路散落数量（不含僵王）；实际会按群生成，可能略超")]
        public int ScatterCount = 4800;
        public float ScatterRoadSampleRadius = 9999f;
        [Tooltip("全图僵尸下限；不足时只在远离玩家处补，绝不围着玩家刷")]
        public int TargetPopulation = 4400;
        [Tooltip("生成时距玩家的最小距离，避免开局就踩进追击圈")]
        public float SpawnMinPlayerDistance = 28f;
        [Tooltip("补散落时距玩家更远的最小距离")]
        public float RefillMinPlayerDistance = 55f;
        public float PopulationMaintainInterval = 2.5f;
        [Tooltip("每次全图补散落最多几只（按群补，仍遵守每群下限）")]
        public int MaintainSpawnPerTick = 80;
        [Tooltip("兼容旧逻辑；配额改为按格数：两格 2~4，每多一格 +2~3")]
        public int PackSizeMin = 2;
        [Tooltip("单段街配额上限，防止异常超长")]
        public int PackSizeMax = 64;
        [Tooltip("成员相对路点的小抖动")]
        public float PackSpreadX = 2.2f;
        [Tooltip("成员相对路点的小抖动")]
        public float PackSpreadY = 2.6f;
        [Tooltip("街道分段格子边长；默认约一格地块间距")]
        public float StreetCellSize = 37f;
        [Tooltip("兼容旧字段，配额已改按格数")]
        public float ShortStreetLength = 18f;
        [Tooltip("兼容旧字段，配额已改按格数")]
        public float LongStreetLength = 96f;
        [Tooltip("两格基准最少只数")]
        public int QuotaAtTwoGridsMin = 2;
        [Tooltip("两格基准最多只数")]
        public int QuotaAtTwoGridsMax = 4;
        [Tooltip("每多一格最少增加")]
        public int QuotaPerExtraGridMin = 2;
        [Tooltip("每多一格最多增加")]
        public int QuotaPerExtraGridMax = 3;
        [Tooltip("开局仅普通僵尸的秒数")]
        public float EarlyNormalOnlySeconds = 180f;
        [Tooltip("后期普通僵尸权重占比（约 80%）")]
        [Range(0.5f, 0.95f)]
        public float LateNormalWeightFrac = 0.8f;

        [Header("僵王博士定时刷新")]
        public bool EnableBossTimer = true;
        [Tooltip("间隔秒数，默认 10 分钟")]
        public float BossIntervalSeconds = 600f;
        public float BossSpawnPreferRadius = 36f;

        [Header("AI / 间距（对标尸潮：能看见身子）")]
        [Tooltip("重叠推开强度（速度分离）")]
        public float SeparationStrength = 28f;
        [Tooltip("硬分离迭代次数（仅近距）")]
        public int SeparationIterations = 4;
        [Tooltip("仅作兜底：当 SpacingX/Y 未设时，用 (rA+rB)×倍率")]
        public float SeparationRadiusMul = 1.2f;
        [Tooltip("兼容旧字段；SpacingX/Y > 0 时不再生效")]
        public float MinSeparationDistance = 1.85f;
        [Tooltip("僵尸左右最小中心距（调这个才改运行时间距）")]
        public float SeparationSpacingX = 2.6f;
        [Tooltip("僵尸上下最小中心距（调这个才改运行时间距）")]
        public float SeparationSpacingY = 3.2f;
        [Tooltip("仅影响新生成占位；已刷出来的怪不改这个")]
        public float SpawnSpacingX = 3.4f;
        [Tooltip("仅影响新生成占位；已刷出来的怪不改这个")]
        public float SpawnSpacingY = 4.0f;
        [Tooltip("贴近玩家时围成的环半径上限（实际环半径不会超过 AttackRange，且不会小于玩家占位）")]
        public float SurroundRingRadius = 2.6f;
        public float ObstacleProbe = 1.6f;
        public LayerMask BuildingMask = ~0;
        [Tooltip("击退速度高于此值时，本帧暂停追击位移，避免抵消击退")]
        public float KnockPauseChaseSpeed = 1.2f;

        [Header("玩家/植物占位（像建筑一样不重叠）")]
        [Tooltip("玩家身体半径；僵尸中心不得进入占位圈（开车时由车体挡）")]
        public float PlayerBodyRadius = 1.5f;
        [Tooltip("僵尸半径参与占位的倍率")]
        public float PlayerZombieRadiusScale = 0.85f;
        [Tooltip("玩家额外外壳，避免精灵被僵尸吞没")]
        public float PlayerContactPadding = 1.0f;
        [Tooltip("玩家-僵尸占位最小中心距（精灵远大于逻辑半径）")]
        public float PlayerMinKeepOut = 2.9f;
        [Tooltip("植物额外外壳，避免精灵被僵尸吞没")]
        public float PlantContactPadding = 0.85f;
        [Tooltip("植物逻辑半径 → 占位半径倍率（精灵远大于 HurtRadius）")]
        public float PlantContactRadiusScale = 4.8f;
        [Tooltip("植物占位最小半径")]
        public float PlantMinContactRadius = 2.325f;
        [Tooltip("玩家朝僵尸挤时的额外推开系数（乘玩家速度）")]
        public float PlayerPushMul = 0.85f;
        [Tooltip("硬分离迭代次数（玩家-僵尸）")]
        public int PlayerSeparationIterations = 4;
        [Tooltip("植物硬占位迭代次数")]
        public int PlantSeparationIterations = 3;

        [Header("性能 LOD")]
        [Tooltip("此距离内：Steer 绕障 + 强分离")]
        public float NearPhysicsRange = 32f;
        [Tooltip("此距离内会追击；移动一律挡建筑。更远则休眠")]
        public float ActiveSimRange = 56f;
        [Tooltip("中/远距每隔几帧更新一次（摊销 CPU）")]
        public int FarUpdateStride = 3;
        [Tooltip("超出 ActiveSimRange 时是否解除仇恨（省追击）")]
        public bool DropAggroWhenFar = true;

        [Header("动画（全局总倍速，再乘各类型 Tune 里的倍速）")]
        [Tooltip("全局总倍速；一般保持 1，细节在下方各类型 Tune 里改")]
        public float AnimSpeedScale = 1f;

        [Header("视野裁剪")]
        [Tooltip("屏幕外额外边距；超出则隐藏精灵并跳过换帧")]
        public float CullMargin = 1.5f;

        [Header("—— 普通僵尸 ——")]
        public ZombieTune TuneNormal = ZombieTune.Create(ZombieType.Normal);
        [Header("—— 橄榄球僵尸 ——")]
        public ZombieTune TuneAllstar = ZombieTune.Create(ZombieType.Allstar);
        [Header("—— 气球僵尸 ——")]
        public ZombieTune TuneBall = ZombieTune.Create(ZombieType.Ball);
        [Header("—— 巨人僵尸 ——")]
        public ZombieTune TuneGiant = ZombieTune.Create(ZombieType.Giant);
        [Header("—— 冰车僵尸 ——")]
        public ZombieTune TuneIcecar = ZombieTune.Create(ZombieType.Icecar);
        [Header("—— 僵王博士 ——")]
        public ZombieTune TuneBoss = ZombieTune.Create(ZombieType.Boss);

        [HideInInspector] public ZombieTypeStats StatsNormal;
        [HideInInspector] public ZombieTypeStats StatsAllstar;
        [HideInInspector] public ZombieTypeStats StatsBall;
        [HideInInspector] public ZombieTypeStats StatsGiant;
        [HideInInspector] public ZombieTypeStats StatsIcecar;
        [HideInInspector] public ZombieTypeStats StatsBoss;
        [HideInInspector] public ZombieAttackRangeEntry[] AttackRanges;
        [HideInInspector] public ZombieAnimFpsEntry[] AnimFpsByType;
        [HideInInspector] public float AttackAnimSpeedScale = 3f;
        [SerializeField, HideInInspector] bool _legacyTuneMerged;

        [Header("寒冰减速")]
        [Tooltip("寒冰减速倍率（0.5=速度减半）")]
        public float IceSlowMul = 0.5f;
        [Tooltip("寒冰减速持续时间（秒）")]
        public float IceSlowDuration = 3f;
        [Tooltip("显示僵尸占位半径环（红）。场景里 ZombieManager 勾选即可开关")]
        public bool ShowContactDebug = false;

        [Header("冰车碾压")]
        [Tooltip("接触判定 = 冰车 Radius + 该值；碰到玩家即持续掉血")]
        public float CrushPlayerRadius = 0.4f;

        [Header("Boss 技能")]
        public float BossSkillCooldown = 3.2f;
        [Tooltip("Atk / Atk2 随机权重，0=只吐球 1=只召唤")]
        [Range(0f, 1f)]
        public float BossAtk2Chance = 0.45f;
        public float BossBallSpeed = 8f;
        public float BossBallLifetime = 5f;
        public float BossBallDamage = 2f;
        public float BossBallHitRadius = 0.45f;
        public GameObject PrefabBossIceBall;
        public GameObject PrefabBossFireBall;
        public GameObject PrefabBossIceHitFx;
        public GameObject PrefabBossFireHitFx;
        [Tooltip("冰/火球消失特效缩放")]
        public float BossBallHitFxScale = 1f;
        [Tooltip("吐冰/火球：沿用僵王投石音")]
        public string SfxBossBall = "Game/Zombie/bossboulderattack";
        [Tooltip("冰/火球爆炸：火爆辣椒音")]
        public string SfxBossBallHit = "Game/Plant/jalapeno";
        public string SfxBossSpawn = "Game/Zombie/gargantuar_thump";
        [Tooltip("小怪落地/弹出时")]
        public string SfxBossSpawnPop = "Game/Zombie/imp";
        public string SfxBossDeath = "Game/Zombie/bossexplosion";
        [Tooltip("死亡额外一声（可空）")]
        public string SfxBossDeathExtra = "Game/Zombie/gargantudeath";
        [Tooltip("僵王开技能/移动时的怒吼池")]
        public string[] SfxBossVoices =
        {
            "Game/Zombie/newspaper_rarrgh",
            "Game/Zombie/newspaper_rarrgh2",
            "Game/Zombie/gargantuar_thump",
        };

        [Header("音效（Loaded Media 路径，无扩展名；可在 Inspector 改）")]
        public bool EnableSfx = true;
        [Tooltip("同帧多怪出手时的全局最小间隔，防爆音")]
        public float AttackSfxMinInterval = 0.06f;
        public string SfxAttackNormal = "Game/Zombie/chomp";
        public string SfxAttackAllstar = "Game/Zombie/chomp2";
        public string SfxAttackBall = "Game/Zombie/气球僵尸攻击";
        public string SfxAttackGiant = "Game/Zombie/bigchomp";
        public string SfxAttackIcecar = "Game/Zombie/zamboni";
        [Tooltip("移动时随机抽的呻吟/叫声池")]
        public string[] SfxGroans =
        {
            "Game/Zombie/groan",
            "Game/Zombie/groan2",
            "Game/Zombie/groan3",
            "Game/Zombie/groan4",
            "Game/Zombie/groan5",
            "Game/Zombie/groan6",
            "Game/Zombie/lowgroan",
            "Game/Zombie/lowgroan2",
            "Game/Zombie/sukhbir",
            "Game/Zombie/sukhbir2",
            "Game/Zombie/sukhbir3",
        };
        [Tooltip("两次全局呻吟之间的最短间隔")]
        public float GroanMinInterval = 0.9f;
        [Tooltip("两次全局呻吟之间的最长间隔（随机）")]
        public float GroanMaxInterval = 2.8f;
        [Tooltip("超过此距离不播移动叫声")]
        public float GroanMaxDistance = 26f;
        [Tooltip("每秒最多播几条呻吟（全场合计）")]
        public int GroanMaxPerSecond = 5;

        struct Slot
        {
            public bool Active;
            public bool Aggroed;
            public ZombieType Type;
            public ZombieState State;
            public float Hp;
            public Vector2 Pos;
            public Vector2 Vel;
            public Vector2 KnockVel;
            public float FlashUntil;
            public float SlowUntil;
            public int Dir;
            public float AnimTime;
            public float AtkCd;
            public float SkillElapsed;
            public bool SkillEventDone;
            /// <summary>僵王技能循环：false=吐球，true=放小怪。</summary>
            public bool BossNextAtk2;
            public float Radius;
            public ZombieAgent Agent;
            public string FanName;
            public Sprite FanAvatar;
            /// <summary>爆炸致死：停动作 → 渐黑 → 回池。</summary>
            public bool Exploding;
            public float ExplodeT;
        }

        const float ExplosionDeathDuration = 0.45f;

        Slot[] _slots;
        readonly List<int> _active = new List<int>(1024);
        readonly Stack<int> _free = new Stack<int>(1024);
        readonly ZombieSpatialHash _hash = new ZombieSpatialHash(2f);
        readonly List<int> _scratch = new List<int>(128);
        readonly RaycastHit2D[] _castHits = new RaycastHit2D[8];
        readonly Collider2D[] _overlapCols = new Collider2D[64];
        bool _pooled;
        float _nearPhysicsRangeSq;
        float _activeSimRangeSq;
        float _nextAttackSfxTime;
        float _nextMaintainTime;
        float _nextBossTime;
        float _runStartTime;
        List<Vector2> _cachedAllRoads;
        float _nextGroanTime;
        float _groanBudgetWindow;
        int _groansThisSecond;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            EnsureTunes();

            _slots = new Slot[Mathf.Max(16, MaxZombies)];
            for (int i = MaxZombies - 1; i >= 0; i--)
                _free.Push(i);
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            EnsureTunes();
            CrushPlayerRadius = Mathf.Max(0f, CrushPlayerRadius);
        }
#endif

        void EnsureTunes()
        {
            if (TuneNormal == null) TuneNormal = ZombieTune.Create(ZombieType.Normal);
            if (TuneAllstar == null) TuneAllstar = ZombieTune.Create(ZombieType.Allstar);
            if (TuneBall == null) TuneBall = ZombieTune.Create(ZombieType.Ball);
            if (TuneGiant == null) TuneGiant = ZombieTune.Create(ZombieType.Giant);
            if (TuneIcecar == null) TuneIcecar = ZombieTune.Create(ZombieType.Icecar);
            if (TuneBoss == null) TuneBoss = ZombieTune.Create(ZombieType.Boss);

            TuneNormal.Type = ZombieType.Normal;
            TuneAllstar.Type = ZombieType.Allstar;
            TuneBall.Type = ZombieType.Ball;
            TuneGiant.Type = ZombieType.Giant;
            TuneIcecar.Type = ZombieType.Icecar;
            TuneBoss.Type = ZombieType.Boss;

            // 兼容旧场景：只合并一次，避免覆盖你在 Tune 里的手调
            if (_legacyTuneMerged) return;
            MergeLegacyIntoTune(TuneNormal, StatsNormal, ZombieType.Normal);
            MergeLegacyIntoTune(TuneAllstar, StatsAllstar, ZombieType.Allstar);
            MergeLegacyIntoTune(TuneBall, StatsBall, ZombieType.Ball);
            MergeLegacyIntoTune(TuneGiant, StatsGiant, ZombieType.Giant);
            MergeLegacyIntoTune(TuneIcecar, StatsIcecar, ZombieType.Icecar);
            MergeLegacyIntoTune(TuneBoss, StatsBoss, ZombieType.Boss);
            _legacyTuneMerged = true;
        }

        void MergeLegacyIntoTune(ZombieTune tune, ZombieTypeStats legacy, ZombieType type)
        {
            if (tune == null) return;
            if (legacy.MaxHp > 0.01f || legacy.MoveSpeed > 0.01f)
                tune.CopyFromStats(legacy);
            if (AttackRanges != null)
            {
                for (int i = 0; i < AttackRanges.Length; i++)
                {
                    if (AttackRanges[i].Type == type)
                    {
                        tune.AttackRange = AttackRanges[i].Range;
                        break;
                    }
                }
            }
            if (AnimFpsByType != null)
            {
                for (int i = 0; i < AnimFpsByType.Length; i++)
                {
                    if (AnimFpsByType[i].Type != type) continue;
                    float fps = Mathf.Max(0.1f, AnimFpsByType[i].AnimFps);
                    // 只同步待机/移动；攻击帧率由 Tune.AttackAnimFps 单独控制
                    tune.IdleAnimFps = fps;
                    tune.MoveAnimFps = fps;
                    break;
                }
            }
        }

        public ZombieTune GetTune(ZombieType type)
        {
            EnsureTunes();
            switch (type)
            {
                case ZombieType.Allstar: return TuneAllstar;
                case ZombieType.Ball: return TuneBall;
                case ZombieType.Giant: return TuneGiant;
                case ZombieType.Icecar: return TuneIcecar;
                case ZombieType.Boss: return TuneBoss;
                default: return TuneNormal;
            }
        }

        public float GetAnimFps(ZombieType type, ZombieState state = ZombieState.Move)
        {
            return GetTune(type).GetAnimFps(state);
        }

        public float GetAttackRange(ZombieType type)
        {
            return Mathf.Max(0f, GetTune(type).AttackRange);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            ResolvePlayer();
            EnsurePrefabs();
            PreloadPools();
            _runStartTime = Time.time;
            _nextMaintainTime = Time.time + 1f;
            _nextBossTime = Time.time + Mathf.Max(30f, BossIntervalSeconds);

            if (ScatterOnStart)
                StartCoroutine(ScatterWhenReady());
        }

        System.Collections.IEnumerator ScatterWhenReady()
        {
            // 等城市马路生成
            yield return null;
            yield return null;
            ScatterAmbientOnRoads(ScatterCount, ScatterRoadSampleRadius, SpawnMinPlayerDistance);
        }

        void Update()
        {
            if (Player == null) ResolvePlayer();
            TickBossTimer();
            TickPopulationMaintain();

            if (Player == null || _active.Count == 0) return;

            float dt = Time.deltaTime;
            Vector2 playerPos = Player.position;
            _nearPhysicsRangeSq = NearPhysicsRange * NearPhysicsRange;
            _activeSimRangeSq = ActiveSimRange * ActiveSimRange;

            EnsureHash();
            Simulate(playerPos, dt);
            InvalidateHash();
            // 只对玩家附近做硬分离，避免全图 O(n) 推挤
            ResolveOverlapsNear(playerPos);
            // 玩家/植物占位：像建筑一样硬推出，禁止吞没重叠
            ResolvePlayerSeparation(playerPos, dt);
            ResolvePlantSeparationNear(playerPos);
            // 分离可能把怪推进建筑/车，近距再推出（含显式车辆）
            ResolveBuildingsNear(playerPos);
            ResolveParkedCarsNear(playerPos);
            // 建筑/车推出后再保证不盖住玩家（否则会被挤回中心）
            ResolvePlayerSeparation(playerPos, dt);
            SyncAgents();
        }

        void TickBossTimer()
        {
            if (!EnableBossTimer || Player == null) return;
            if (Time.time < _nextBossTime) return;
            _nextBossTime = Time.time + Mathf.Max(60f, BossIntervalSeconds);

            EnsurePrefabs();
            PreloadPools();
            // 先提示，再保证刷在玩家附近（勿用 ScatterRoadSampleRadius=9999 落到全图）
            Game.UI.UIGameHit.Show("僵王博士来袭", 3f);

            int idx = SpawnOneNearPlayer(ZombieType.Boss, Mathf.Max(24f, BossSpawnPreferRadius));
            if (idx < 0)
            {
                for (float r = 48f; r <= 160f && idx < 0; r += 40f)
                {
                    var roads = CollectRoadPoints(Player.position, r);
                    if (roads.Count == 0) continue;
                    // 多试几个路点，Boss 体型大容易刷失败
                    for (int t = 0; t < Mathf.Min(12, roads.Count) && idx < 0; t++)
                    {
                        var pos = roads[Random.Range(0, roads.Count)];
                        idx = SpawnAt(ZombieType.Boss, pos);
                    }
                }
            }

            if (idx >= 0)
            {
                ref var s = ref _slots[idx];
                s.Aggroed = true;
                // 若仍偏远，拉到玩家附近可用路点
                float d2 = (s.Pos - (Vector2)Player.position).sqrMagnitude;
                if (d2 > 70f * 70f)
                {
                    var near = CollectRoadPoints(Player.position, 48f);
                    if (near.Count > 0)
                    {
                        var p = near[Random.Range(0, near.Count)];
                        if (TryResolveSpawnClearOfBuildings(ref p, s.Radius))
                        {
                            s.Pos = p;
                            if (s.Agent != null) s.Agent.transform.position = new Vector3(p.x, p.y, 0f);
                        }
                    }
                }
            }
            else
                Debug.LogWarning("[Zombie] 定时僵王生成失败：附近路点放不下");
        }

        void TickPopulationMaintain()
        {
            // 探索向：不在玩家身边刷怪；只在全图偏少时，到远处马路补待机僵尸群
            if (Player == null) return;
            if (Time.time < _nextMaintainTime) return;
            _nextMaintainTime = Time.time + Mathf.Max(1f, PopulationMaintainInterval);
            if (_active.Count >= TargetPopulation) return;

            EnsurePrefabs();
            PreloadPools();
            int deficit = TargetPopulation - _active.Count;
            int floor = Mathf.Max(1, QuotaAtTwoGridsMin);
            int need = Mathf.Max(floor, Mathf.Min(Mathf.Max(floor, MaintainSpawnPerTick), deficit));
            if (deficit > 0 && deficit < floor)
                need = floor;
            ScatterAmbientOnRoads(need, ScatterRoadSampleRadius, Mathf.Max(SpawnMinPlayerDistance, RefillMinPlayerDistance));
        }

        List<Vector2> GetAllRoadPointsCached()
        {
            if (_cachedAllRoads != null && _cachedAllRoads.Count > 0)
                return _cachedAllRoads;
            _cachedAllRoads = CollectRoadPoints(Vector3.zero, 99999f);
            return _cachedAllRoads;
        }

        sealed class StreetSpawnSite
        {
            public Vector2 Anchor;
            public List<Vector2> Samples;
            public float Length;
            public int Grids;
            public int Quota;
            public int Spawned;
        }

        /// <summary>全图马路按街道长度配额散落：短街少、长街多，沿路点散开。</summary>
        public int ScatterAmbientOnRoads(int count, float sampleRadius, float minPlayerDist = -1f)
        {
            ResolvePlayer();
            EnsurePrefabs();
            PreloadPools();
            if (count <= 0) return 0;

            Vector2 playerPos = Player != null ? (Vector2)Player.position : Vector2.zero;
            float avoidR = minPlayerDist >= 0f ? minPlayerDist : SpawnMinPlayerDistance;
            float avoidR2 = avoidR * avoidR;

            List<Vector2> roads;
            if (sampleRadius >= 2000f)
                roads = GetAllRoadPointsCached();
            else
            {
                roads = CollectRoadPoints(playerPos, Mathf.Max(40f, sampleRadius));
                if (roads.Count == 0)
                    roads = GetAllRoadPointsCached();
            }
            if (roads.Count == 0) return 0;

            var sites = BuildStreetSpawnSites(roads, playerPos, avoidR2);
            if (sites.Count == 0) return 0;

            // 先按长度配额刷一遍；短街只刷一次配额，不会叠成尸山
            ShuffleSites(sites);
            float jitterX = Mathf.Max(0.6f, PackSpreadX);
            float jitterY = Mathf.Max(0.6f, PackSpreadY);
            float memberSx = Mathf.Max(1.0f, Mathf.Min(SpawnSpacingX, SeparationSpacingX + 0.2f));
            float memberSy = Mathf.Max(1.0f, Mathf.Min(SpawnSpacingY, SeparationSpacingY + 0.25f));

            int spawned = 0;
            for (int i = 0; i < sites.Count && spawned < count && _free.Count > 0; i++)
            {
                var site = sites[i];
                int want = Mathf.Min(site.Quota, Mathf.Max(0, count - spawned));
                if (want <= 0) continue;

                int got = SpawnAlongStreet(site, want, playerPos, avoidR2, jitterX, jitterY, memberSx, memberSy);
                site.Spawned += got;
                spawned += got;
            }

            // 预算还有剩：优先补给更长的街（再按格数加一小节）
            if (spawned < count && _free.Count > 0)
            {
                sites.Sort((a, b) => b.Length.CompareTo(a.Length));
                int extraFloor = Mathf.Max(1, QuotaPerExtraGridMin);
                for (int pass = 0; pass < 2 && spawned < count && _free.Count > 0; pass++)
                {
                    for (int i = 0; i < sites.Count && spawned < count && _free.Count > 0; i++)
                    {
                        var site = sites[i];
                        if (site.Grids < 3) continue;
                        if (site.Spawned >= site.Quota + extraFloor * 2) continue;
                        int extra = Mathf.Min(
                            Random.Range(QuotaPerExtraGridMin, QuotaPerExtraGridMax + 1),
                            count - spawned);
                        if (extra <= 0) break;
                        int got = SpawnAlongStreet(site, extra, playerPos, avoidR2, jitterX, jitterY, memberSx, memberSy);
                        site.Spawned += got;
                        spawned += got;
                    }
                }
            }

            return spawned;
        }

        static void ShuffleSites(List<StreetSpawnSite> sites)
        {
            for (int i = sites.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (sites[i], sites[j]) = (sites[j], sites[i]);
            }
        }

        List<StreetSpawnSite> BuildStreetSpawnSites(List<Vector2> roads, Vector2 playerPos, float avoidR2)
        {
            float cell = Mathf.Max(16f, StreetCellSize);
            var buckets = new Dictionary<long, List<Vector2>>(256);
            for (int i = 0; i < roads.Count; i++)
            {
                var p = roads[i];
                if (Player != null && (p - playerPos).sqrMagnitude < avoidR2)
                    continue;
                int cx = Mathf.FloorToInt(p.x / cell);
                int cy = Mathf.FloorToInt(p.y / cell);
                long key = ((long)cx << 32) ^ (uint)cy;
                if (!buckets.TryGetValue(key, out var list))
                {
                    list = new List<Vector2>(8);
                    buckets[key] = list;
                }
                list.Add(p);
            }

            float pitch = Mathf.Max(1f, CityMapMetrics.CellPitch);
            int cap = Mathf.Max(1, PackSizeMax);

            var sites = new List<StreetSpawnSite>(buckets.Count);
            foreach (var kv in buckets)
            {
                var samples = kv.Value;
                if (samples == null || samples.Count == 0) continue;

                float minX = samples[0].x, maxX = samples[0].x;
                float minY = samples[0].y, maxY = samples[0].y;
                Vector2 sum = Vector2.zero;
                for (int i = 0; i < samples.Count; i++)
                {
                    var p = samples[i];
                    sum += p;
                    if (p.x < minX) minX = p.x;
                    if (p.x > maxX) maxX = p.x;
                    if (p.y < minY) minY = p.y;
                    if (p.y > maxY) maxY = p.y;
                }

                float length = Mathf.Max(maxX - minX, maxY - minY);
                float byCount = samples.Count * (CityMapMetrics.RoadWidth * 0.85f);
                length = Mathf.Max(length, Mathf.Min(byCount, cell));

                // 两格 → 2~4；每多一格 → +2~3
                int grids = Mathf.Max(1, Mathf.RoundToInt(length / pitch));
                int quota = CalcQuotaByGrids(grids);
                quota = Mathf.Clamp(quota, 1, cap);

                sites.Add(new StreetSpawnSite
                {
                    Anchor = sum / samples.Count,
                    Samples = samples,
                    Length = length,
                    Grids = grids,
                    Quota = quota,
                    Spawned = 0
                });
            }

            if (sites.Count == 0 && roads.Count > 0)
            {
                var fallback = new List<Vector2>(8);
                int take = Mathf.Min(roads.Count, 8);
                for (int i = 0; i < take; i++)
                    fallback.Add(roads[Random.Range(0, roads.Count)]);
                sites.Add(new StreetSpawnSite
                {
                    Anchor = fallback[0],
                    Samples = fallback,
                    Length = pitch,
                    Grids = 1,
                    Quota = CalcQuotaByGrids(2),
                    Spawned = 0
                });
            }
            return sites;
        }

        int CalcQuotaByGrids(int grids)
        {
            int g = Mathf.Max(1, grids);
            int qMin = Mathf.Max(1, QuotaAtTwoGridsMin);
            int qMax = Mathf.Max(qMin, QuotaAtTwoGridsMax);
            int eMin = Mathf.Max(0, QuotaPerExtraGridMin);
            int eMax = Mathf.Max(eMin, QuotaPerExtraGridMax);

            // 不足两格也按两格基准给，避免空街
            int quota = Random.Range(qMin, qMax + 1);
            int extraGrids = Mathf.Max(0, g - 2);
            for (int i = 0; i < extraGrids; i++)
                quota += Random.Range(eMin, eMax + 1);
            return quota;
        }

        int SpawnAlongStreet(
            StreetSpawnSite site, int packSize, Vector2 playerPos, float avoidR2,
            float jitterX, float jitterY, float memberSx, float memberSy)
        {
            if (site == null || packSize <= 0 || _free.Count == 0) return 0;
            var samples = site.Samples;
            if (samples == null || samples.Count == 0) return 0;

            int spawned = 0;
            // 沿路点均匀取位，长街自然拉开，短街也不会叠尸山
            for (int n = 0; n < packSize; n++)
            {
                if (_free.Count == 0) break;
                var type = PickAmbientType();
                if (GetPrefab(type) == null) continue;
                float body = GetStats(type).Radius;
                float clearR = SpawnClearRadius(body);

                int sampleIndex = samples.Count == 1
                    ? 0
                    : Mathf.Clamp(Mathf.RoundToInt((n + 0.5f) * (samples.Count - 1) / (float)packSize), 0, samples.Count - 1);

                bool placed = false;
                for (int attempt = 0; attempt < 24; attempt++)
                {
                    var basePos = samples[(sampleIndex + attempt) % samples.Count];
                    float jMul = attempt < 6 ? 0.35f : 0.7f;
                    var pos = basePos + new Vector2(
                        Random.Range(-jitterX, jitterX),
                        Random.Range(-jitterY, jitterY)) * jMul;
                    if (Player != null && (pos - playerPos).sqrMagnitude < avoidR2) continue;
                    if (IsOccupiedRect(pos, memberSx * 0.8f, memberSy * 0.8f)) continue;
                    if (OverlapsBuilding(pos, clearR)) continue;
                    if (SpawnAt(type, pos) < 0) continue;
                    spawned++;
                    placed = true;
                    break;
                }
                // 占位失败就跳过，绝不强行堆回锚点
                if (!placed) continue;
            }
            return spawned;
        }

        ZombieType PickAmbientType()
        {
            float elapsed = Time.time - _runStartTime;
            // 前 N 分钟：只刷普通
            if (elapsed < Mathf.Max(0f, EarlyNormalOnlySeconds))
                return ZombieType.Normal;

            // 之后：普通约占 80%，其余分给高级（巨人/冰车更稀）
            float normalFrac = Mathf.Clamp(LateNormalWeightFrac, 0.5f, 0.95f);
            int normalW = Mathf.RoundToInt(normalFrac * 100f);
            int rest = 100 - normalW;
            // Allstar : Ball : Giant : Icecar ≈ 40:30:15:15 of remainder
            int wAllstar = Mathf.Max(1, Mathf.RoundToInt(rest * 0.40f));
            int wBall = Mathf.Max(1, Mathf.RoundToInt(rest * 0.30f));
            int wGiant = Mathf.Max(1, Mathf.RoundToInt(rest * 0.15f));
            int wIcecar = Mathf.Max(1, rest - wAllstar - wBall - wGiant);

            int roll = Random.Range(0, normalW + wAllstar + wBall + wGiant + wIcecar);
            if ((roll -= normalW) < 0) return ZombieType.Normal;
            if ((roll -= wAllstar) < 0) return ZombieType.Allstar;
            if ((roll -= wBall) < 0) return ZombieType.Ball;
            if ((roll -= wGiant) < 0) return ZombieType.Giant;
            return ZombieType.Icecar;
        }

        void ResolvePlayer()
        {
            if (Player != null) return;
            var p = FindObjectOfType<Player2DController>();
            if (p != null) Player = p.transform;
            if (WorldCamera == null) WorldCamera = Camera.main;
        }

        void EnsurePrefabs()
        {
            if (PrefabNormal == null) PrefabNormal = TryLoadPrefab("Game/Zombie/Zombie_Normal");
            if (PrefabAllstar == null) PrefabAllstar = TryLoadPrefab("Game/Zombie/Zombie_Allstar");
            if (PrefabBall == null) PrefabBall = TryLoadPrefab("Game/Zombie/Zombie_Ball");
            if (PrefabGiant == null) PrefabGiant = TryLoadPrefab("Game/Zombie/Zombie_Giant");
            if (PrefabIcecar == null) PrefabIcecar = TryLoadPrefab("Game/Zombie/Zombie_Icecar");
            if (PrefabBoss == null) PrefabBoss = TryLoadPrefab("Game/Zombie/Zombie_Boss");
            if (PrefabBossIceBall == null) PrefabBossIceBall = TryLoadPrefab("Game/Zombie/BossIceBall");
            if (PrefabBossFireBall == null) PrefabBossFireBall = TryLoadPrefab("Game/Zombie/BossFireBall");
            if (PrefabBossIceHitFx == null) PrefabBossIceHitFx = TryLoadPrefab("Game/Zombie/BossFx_IceBall");
            if (PrefabBossFireHitFx == null) PrefabBossFireHitFx = TryLoadPrefab("Game/Zombie/BossFx_FireBall");
            if (PrefabFanBadge == null) PrefabFanBadge = TryLoadPrefab("Game/Common/FanBadge");
#if UNITY_EDITOR
            if (PrefabFanBadge == null)
                PrefabFanBadge = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Game/Resources_moved/Prefabs/Game/Common/FanBadge.prefab");
#endif
            if (PrefabFanBadge == null) PrefabFanBadge = FanBadge.EnsureRuntimePrefab();
        }

        static GameObject TryLoadPrefab(string key)
        {
            try { return Loaded.Load<GameObject>(key); }
            catch { return null; }
        }

        void PreloadPools()
        {
            if (_pooled) return;
            _pooled = true;
            PreloadOne(PrefabNormal);
            PreloadOne(PrefabAllstar);
            PreloadOne(PrefabBall);
            PreloadOne(PrefabGiant);
            PreloadOne(PrefabIcecar);
            PreloadOne(PrefabBoss);
            PreloadOne(PrefabBossIceBall);
            PreloadOne(PrefabBossFireBall);
            PreloadOne(PrefabBossIceHitFx);
            PreloadOne(PrefabBossFireHitFx);
            if (PrefabFanBadge != null)
                SimplePool.Preload(PrefabFanBadge, 32);
        }

        void PreloadOne(GameObject prefab)
        {
            if (prefab == null) return;
            SimplePool.Preload(prefab, Mathf.Max(1, PoolPreloadPerType));
        }

        public ZombieTypeStats GetStats(ZombieType type)
        {
            return GetTune(type).ToStats();
        }

        public GameObject GetPrefab(ZombieType type)
        {
            switch (type)
            {
                case ZombieType.Allstar: return PrefabAllstar;
                case ZombieType.Ball: return PrefabBall;
                case ZombieType.Giant: return PrefabGiant;
                case ZombieType.Icecar: return PrefabIcecar;
                case ZombieType.Boss: return PrefabBoss;
                default: return PrefabNormal;
            }
        }

        public int ActiveCount => _active.Count;

        /// <summary>
        /// 在玩家周围环形区域生成僵尸（默认半径约 20，约为旧值两倍）。
        /// 不强制刷在屏幕内，避免远距点被视野裁掉导致「请求数 ≠ 实际数」。
        /// </summary>
        public int SpawnNearPlayer(ZombieType type, int count, float preferRadius = 20f)
        {
            if (count <= 0) return 0;
            ResolvePlayer();
            if (Player == null) return 0;
            EnsurePrefabs();
            PreloadPools();

            var prefab = GetPrefab(type);
            if (prefab == null)
            {
                Debug.LogWarning($"[Zombie] 缺少预制体: {type}，请先执行 Game → Zombie → Build Prefabs & Anim");
                return 0;
            }

            float radius = Mathf.Max(10f, preferRadius);
            Vector2 center = Player.position;
            float bodyR = GetStats(type).Radius;
            int spawned = 0;

            var roads = CollectRoadPoints(center, radius * 1.6f);
            for (int n = 0; n < count; n++)
            {
                if (_free.Count == 0) break;

                Vector2 pos;
                if (!TryFindSpawnSlot(center, radius, bodyR, roads, out pos))
                    continue;

                if (SpawnAt(type, pos) >= 0)
                    spawned++;
            }

            return spawned;
        }

        /// <summary>在道路附近散落生成（开局用）。</summary>
        public int ScatterOnRoads(int count, ZombieType type, float sampleRadius)
        {
            ResolvePlayer();
            if (Player == null) return 0;
            EnsurePrefabs();
            PreloadPools();
            if (GetPrefab(type) == null) return 0;

            var roads = CollectRoadPoints(Player.position, sampleRadius);
            float body = GetStats(type).Radius;
            // 生成占位：只听 SpawnSpacing；不再被 Radius/Separation 盖掉
            float sx = Mathf.Max(0.4f, SpawnSpacingX, body * 1.2f);
            float sy = Mathf.Max(0.4f, SpawnSpacingY, body * 1.2f);
            float spacingAvg = (sx + sy) * 0.5f;
            if (roads.Count == 0)
            {
                // 没有马路标记时，在玩家周围环形散落
                int fallback = 0;
                for (int i = 0; i < count; i++)
                {
                    float ang = (i / (float)count) * Mathf.PI * 2f;
                    float r = 8f + (i % 12) * spacingAvg;
                    var p = (Vector2)Player.position + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                    if (SpawnAt(type, p) >= 0) fallback++;
                }
                return fallback;
            }

            int spawned = 0;
            float clearR = SpawnClearRadius(body);
            for (int i = 0; i < count; i++)
            {
                Vector2 pos = default;
                bool found = false;
                for (int attempt = 0; attempt < 28; attempt++)
                {
                    var basePos = roads[Random.Range(0, roads.Count)];
                    // 抖动收小，避免弹到路边建筑上；优先贴路心
                    float jMul = attempt < 10 ? 0.25f : (0.35f + attempt * 0.04f);
                    var jitter = new Vector2(
                        Random.Range(-sx, sx) * jMul,
                        Random.Range(-sy, sy) * jMul);
                    pos = basePos + jitter;
                    if (IsOccupiedRect(pos, sx * 0.9f, sy * 0.9f)) continue;
                    if (OverlapsBuilding(pos, clearR)) continue;
                    found = true;
                    break;
                }
                if (!found)
                {
                    // 最后仍用路心，不再乱弹到建筑
                    pos = roads[i % roads.Count];
                    if (OverlapsBuilding(pos, clearR) || IsOccupiedRect(pos, sx * 0.9f, sy * 0.9f))
                        continue;
                }
                if (SpawnAt(type, pos) >= 0)
                    spawned++;
            }
            return spawned;
        }

        public int SpawnAt(ZombieType type, Vector2 pos)
        {
            if (_free.Count == 0) return -1;
            var prefab = GetPrefab(type);
            if (prefab == null) return -1;

            var stats = GetStats(type);
            // 博士等大体型：生成前尽量挪到路上/推出建筑
            if (!TryResolveSpawnClearOfBuildings(ref pos, stats.Radius))
            {
                var roads = CollectRoadPoints(pos, 36f);
                if (roads.Count > 0)
                {
                    pos = roads[Random.Range(0, roads.Count)];
                    if (!TryResolveSpawnClearOfBuildings(ref pos, stats.Radius) && type == ZombieType.Boss)
                        return -1;
                }
                else if (type == ZombieType.Boss)
                    return -1;
            }

            int idx = _free.Pop();
            var go = SimplePool.Spawn(prefab, new Vector3(pos.x, pos.y, 0f), Quaternion.identity);
            var agent = go.GetComponent<ZombieAgent>();
            if (agent == null) agent = go.AddComponent<ZombieAgent>();
            agent.ResolveRefs();
            if (agent.AnimSet != null)
                agent.AnimSet.AnimFps = GetAnimFps(type, ZombieState.Move);
            float vScale = stats.VisualScale > 0.01f ? stats.VisualScale : 1f;
            agent.transform.localScale = Vector3.one * vScale;

            // 建筑挡路半径：优先用你在僵尸预制体上调的碰撞体（缩放后）
            float bodyR = ResolveBodyRadius(agent, stats.Radius);

            float hurtScale = PlayerBulletManager.Instance != null
                ? PlayerBulletManager.Instance.ZombieHurtRadiusScale
                : 2.2f;
            // 受击圈可放大，但不再拿它覆盖建筑挡路半径
            agent.ApplyHurtRadius(stats.Radius * hurtScale);
            agent.Bind(idx);

            _slots[idx] = new Slot
            {
                Active = true,
                Aggroed = false,
                Type = type,
                State = ZombieState.Idle,
                Hp = stats.MaxHp,
                Pos = pos,
                Vel = Vector2.zero,
                KnockVel = Vector2.zero,
                FlashUntil = 0f,
                SlowUntil = 0f, // 寒冰减速截止时间
                Dir = 6,
                AnimTime = Random.Range(0f, 1f),
                AtkCd = 0f,
                SkillElapsed = 0f,
                SkillEventDone = false,
                BossNextAtk2 = false,
                Radius = bodyR,
                Exploding = false,
                ExplodeT = 0f,
                Agent = agent,
                FanName = "",
                FanAvatar = null
            };
            _active.Add(idx);
            InvalidateHash();
            return idx;
        }

        /// <summary>玩家附近生成 1 只并返回槽位索引（弹幕用）。</summary>
        public int SpawnOneNearPlayer(ZombieType type, float preferRadius = 20f)
        {
            ResolvePlayer();
            if (Player == null) return -1;
            EnsurePrefabs();
            PreloadPools();
            if (GetPrefab(type) == null) return -1;
            if (_free.Count == 0) return -1;

            float radius = Mathf.Max(10f, preferRadius);
            Vector2 center = Player.position;
            float bodyR = GetStats(type).Radius;
            var roads = CollectRoadPoints(center, radius * 1.6f);
            if (!TryFindSpawnSlot(center, radius, bodyR, roads, out Vector2 pos))
                return -1;
            return SpawnAt(type, pos);
        }

        static Vector3 BadgeOffsetFor(ZombieType type)
        {
            switch (type)
            {
                case ZombieType.Giant: return new Vector3(0f, 2.4f, 0f);
                case ZombieType.Icecar: return new Vector3(0f, 2.1f, 0f);
                case ZombieType.Boss: return new Vector3(0f, 2.8f, 0f);
                default: return new Vector3(0f, 1.45f, 0f);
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
            EnsurePrefabs();
            if (s.Agent != null && PrefabFanBadge != null)
                s.Agent.AttachFanBadge(PrefabFanBadge, BadgeOffsetFor(s.Type), FanBadgeFont, s.FanName, s.FanAvatar);
        }

        public void ApplyDamage(int index, float damage, ZombieHitPart part)
        {
            if (index < 0 || index >= _slots.Length) return;
            ApplyDamage(index, damage, part, _slots[index].Pos, Vector2.zero, -1f);
        }

        public bool TryGetZombiePos(int index, out Vector2 pos)
        {
            pos = default;
            if (index < 0 || index >= _slots.Length) return false;
            ref var s = ref _slots[index];
            if (!s.Active) return false;
            pos = s.Pos;
            return true;
        }

        /// <summary>
        /// 在给定矩形视野内找僵尸最密集点（网格投票）。
        /// 无僵尸时返回 false。
        /// </summary>
        public bool TryGetDensestPointInBounds(Vector2 min, Vector2 max, out Vector2 densest, float cellSize = 2.2f)
        {
            densest = (min + max) * 0.5f;
            if (_slots == null || _active.Count == 0) return false;

            float cell = Mathf.Max(0.8f, cellSize);
            int bestCount = 0;
            Vector2 bestSum = Vector2.zero;
            int bestCx = 0, bestCy = 0;
            bool any = false;

            for (int i = 0; i < _active.Count; i++)
            {
                int idx = _active[i];
                ref var s = ref _slots[idx];
                if (!s.Active || s.Exploding) continue;
                if (s.Pos.x < min.x || s.Pos.x > max.x || s.Pos.y < min.y || s.Pos.y > max.y)
                    continue;
                any = true;
                int cx = Mathf.FloorToInt(s.Pos.x / cell);
                int cy = Mathf.FloorToInt(s.Pos.y / cell);

                // 局部再扫同格数量（active 规模可控时够用）
                int count = 0;
                Vector2 sum = Vector2.zero;
                for (int j = 0; j < _active.Count; j++)
                {
                    ref var o = ref _slots[_active[j]];
                    if (!o.Active || o.Exploding) continue;
                    if (o.Pos.x < min.x || o.Pos.x > max.x || o.Pos.y < min.y || o.Pos.y > max.y)
                        continue;
                    int ox = Mathf.FloorToInt(o.Pos.x / cell);
                    int oy = Mathf.FloorToInt(o.Pos.y / cell);
                    if (ox != cx || oy != cy) continue;
                    count++;
                    sum += o.Pos;
                }
                if (count > bestCount)
                {
                    bestCount = count;
                    bestSum = sum;
                    bestCx = cx;
                    bestCy = cy;
                }
            }

            if (!any || bestCount <= 0) return false;
            densest = bestSum / bestCount;
            // 若并列，bestSum 已是该格质心
            _ = bestCx;
            _ = bestCy;
            return true;
        }

        /// <summary>最近活跃僵尸（任意类型）。</summary>
        public bool TryGetNearestZombie(Vector2 from, float maxRange, out int index, out Vector2 pos)
        {
            index = -1;
            pos = default;
            if (_slots == null || _active.Count == 0) return false;
            EnsureHash();
            float best = maxRange * maxRange;
            var list = _hash.QueryRadius(from, maxRange);
            for (int i = 0; i < list.Count; i++)
            {
                int idx = list[i];
                if (idx < 0 || idx >= _slots.Length) continue;
                ref var s = ref _slots[idx];
                if (!s.Active) continue;
                float d = (s.Pos - from).sqrMagnitude;
                if (d > best) continue;
                best = d;
                index = idx;
                pos = s.Pos;
            }
            return index >= 0;
        }

        /// <summary>把附近僵尸从中心挤到 clearRadius 外（樱桃/辣椒安放用）。</summary>
        public int PushAwayFromPoint(Vector2 center, float clearRadius)
        {
            if (_slots == null || clearRadius <= 0.01f) return 0;
            float r2 = clearRadius * clearRadius;
            int n = 0;
            for (int i = 0; i < _active.Count; i++)
            {
                int idx = _active[i];
                ref var s = ref _slots[idx];
                if (!s.Active || s.Exploding) continue;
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
                s.KnockVel = Vector2.zero;
                if (s.Agent != null)
                    s.Agent.transform.position = new Vector3(s.Pos.x, s.Pos.y, 0f);
                n++;
            }
            if (n > 0) InvalidateHash();
            return n;
        }

        /// <summary>收集中心附近的僵尸索引（用于登记走过门）。minY 有值时必须不低于该高度。</summary>
        public void CollectIndicesNear(Vector2 center, float radius, HashSet<int> dst, float? minY = null)
        {
            if (dst == null || _slots == null || radius <= 0f) return;
            float r2 = radius * radius;
            for (int i = 0; i < _active.Count; i++)
            {
                int idx = _active[i];
                ref var s = ref _slots[idx];
                if (!s.Active || s.Exploding) continue;
                if (minY.HasValue && s.Pos.y < minY.Value) continue;
                if ((s.Pos - center).sqrMagnitude <= r2)
                    dst.Add(idx);
            }
        }

        /// <summary>只挪「碰过门」且仍在门上方的僵尸；围在屋外的不碰。</summary>
        public int EvictIds(HashSet<int> ids, float stillInsideMinY, Vector2 exitPos, float scatter = 0.8f)
        {
            if (ids == null || ids.Count == 0 || _slots == null) return 0;
            int n = 0;
            float scatterX = Mathf.Max(0.05f, scatter);
            foreach (int idx in ids)
            {
                if (idx < 0 || idx >= _slots.Length) continue;
                ref var s = ref _slots[idx];
                if (!s.Active || s.Exploding) continue;
                Vector2 pos = s.Agent != null ? (Vector2)s.Agent.transform.position : s.Pos;
                if (pos.y < stillInsideMinY && s.Pos.y < stillInsideMinY) continue;

                float dx = Random.Range(-scatterX, scatterX);
                s.Pos = new Vector2(exitPos.x + dx, exitPos.y);
                s.Vel = Vector2.zero;
                s.KnockVel = Vector2.zero;
                if (s.Agent != null)
                    s.Agent.transform.position = new Vector3(s.Pos.x, s.Pos.y, 0f);
                n++;
            }
            if (n > 0) InvalidateHash();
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
                if (!s.Active || s.Exploding) continue;
                if (!OverlapsBuilding(s.Pos, s.Radius)) continue;

                for (int k = 0; k < maxSteps; k++)
                {
                    s.Pos += dir * step;
                    if (!OverlapsBuilding(s.Pos, s.Radius)) break;
                }
                s.Vel = Vector2.zero;
                s.KnockVel = Vector2.zero;
                if (s.Agent != null)
                    s.Agent.transform.position = new Vector3(s.Pos.x, s.Pos.y, 0f);
                n++;
            }
            if (n > 0) InvalidateHash();
            return n;
        }

        static float ResolveBodyRadius(ZombieAgent agent, float fallback)
        {
            float r = Mathf.Max(0.15f, fallback);
            if (agent == null) return r;
            var col = agent.HurtCollider != null
                ? (Collider2D)agent.HurtCollider
                : agent.GetComponent<Collider2D>();
            if (col == null) return r;

            if (col is CircleCollider2D circle)
            {
                float scale = Mathf.Max(
                    Mathf.Abs(agent.transform.lossyScale.x),
                    Mathf.Abs(agent.transform.lossyScale.y));
                return Mathf.Max(r, circle.radius * scale);
            }

            var ext = col.bounds.extents;
            return Mathf.Max(r, Mathf.Max(ext.x, ext.y));
        }

        /// <summary>对范围内普通僵尸造成伤害（排除 Boss）。</summary>
        public int ApplyDamageToNormalInRadius(Vector2 center, float radius, float damage)
        {
            return ApplyDamageToNormalInRadius(center, radius, damage, null);
        }

        /// <summary>圆形范围伤；若传入 alreadyHit，则同一僵尸只结算一次（辣椒多格特效用）。</summary>
        public int ApplyDamageToNormalInRadius(Vector2 center, float radius, float damage, HashSet<int> alreadyHit)
        {
            if (_slots == null || damage <= 0f) return 0;
            float r2 = radius * radius;
            int hits = 0;
            for (int i = 0; i < _active.Count; i++)
            {
                int idx = _active[i];
                ref var s = ref _slots[idx];
                if (!s.Active || s.Exploding || s.Type == ZombieType.Boss) continue;
                if ((s.Pos - center).sqrMagnitude > r2) continue;
                if (alreadyHit != null && !alreadyHit.Add(idx)) continue;
                ApplyDamage(idx, damage, ZombieHitPart.Default, s.Pos, s.Pos - center);
                hits++;
            }
            return hits;
        }

        /// <summary>植物爆炸：范围内非 Boss 受伤；致死则停动作并渐黑消散（非瞬间回池）。</summary>
        public int ApplyExplosionToNormalInRadius(Vector2 center, float radius, float damage, HashSet<int> alreadyHit = null)
        {
            if (_slots == null || damage <= 0f) return 0;
            float r2 = radius * radius;
            int hits = 0;
            for (int i = 0; i < _active.Count; i++)
            {
                int idx = _active[i];
                ref var s = ref _slots[idx];
                if (!s.Active || s.Exploding || s.Type == ZombieType.Boss) continue;
                if ((s.Pos - center).sqrMagnitude > r2) continue;
                if (alreadyHit != null && !alreadyHit.Add(idx)) continue;

                var stats = GetStats(s.Type);
                float mul = 1f;
                if (s.Type == ZombieType.Icecar)
                    mul = stats.BodyDamageMul;

                s.Hp -= damage * mul;
                s.Vel = Vector2.zero;
                s.KnockVel = Vector2.zero;
                s.FlashUntil = 0f;
                hits++;
                if (s.Hp <= 0f)
                    BeginExplosionDeath(idx);
            }
            return hits;
        }

        /// <summary>辣椒：横竖十字条带内普通僵尸受伤（排除 Boss）。命中含僵尸半径。</summary>
        public int ApplyDamageToNormalInCross(Vector2 center, float halfWidth, float halfLength, float damage)
        {
            if (_slots == null || damage <= 0f) return 0;
            float hw = Mathf.Max(0.05f, halfWidth);
            float hl = Mathf.Max(0.05f, halfLength);
            int hits = 0;
            for (int i = 0; i < _active.Count; i++)
            {
                int idx = _active[i];
                ref var s = ref _slots[idx];
                if (!s.Active || s.Type == ZombieType.Boss) continue;
                Vector2 d = s.Pos - center;
                float body = Mathf.Max(0.2f, s.Radius);
                bool onH = Mathf.Abs(d.y) <= hw + body && Mathf.Abs(d.x) <= hl + body;
                bool onV = Mathf.Abs(d.x) <= hw + body && Mathf.Abs(d.y) <= hl + body;
                if (!onH && !onV) continue;
                ApplyDamage(idx, damage, ZombieHitPart.Default, s.Pos, d);
                hits++;
            }
            return hits;
        }

        /// <summary>辣椒爆炸：十字条带内非 Boss 受伤；致死则渐黑消散。命中判定含僵尸半径，避免擦边漏杀。</summary>
        public int ApplyExplosionToNormalInCross(Vector2 center, float halfWidth, float halfLength, float damage)
        {
            if (_slots == null || damage <= 0f) return 0;
            float hw = Mathf.Max(0.05f, halfWidth);
            float hl = Mathf.Max(0.05f, halfLength);
            int hits = 0;
            for (int i = 0; i < _active.Count; i++)
            {
                int idx = _active[i];
                ref var s = ref _slots[idx];
                if (!s.Active || s.Exploding || s.Type == ZombieType.Boss) continue;
                Vector2 d = s.Pos - center;
                float body = Mathf.Max(0.2f, s.Radius);
                // 条带外扩僵尸半径：中心略偏出十字也会吃到伤害
                bool onH = Mathf.Abs(d.y) <= hw + body && Mathf.Abs(d.x) <= hl + body;
                bool onV = Mathf.Abs(d.x) <= hw + body && Mathf.Abs(d.y) <= hl + body;
                if (!onH && !onV) continue;

                var stats = GetStats(s.Type);
                float mul = 1f;
                if (s.Type == ZombieType.Icecar)
                    mul = stats.BodyDamageMul;

                s.Hp -= damage * mul;
                s.Vel = Vector2.zero;
                s.KnockVel = Vector2.zero;
                s.FlashUntil = 0f;
                hits++;
                if (s.Hp <= 0f)
                    BeginExplosionDeath(idx);
            }
            return hits;
        }

        public void ApplyDamage(int index, float damage, ZombieHitPart part, Vector2 hitPoint, Vector2 knockDir, float knockbackOverride = -1f)
        {
            if (index < 0 || index >= _slots.Length) return;
            ref var s = ref _slots[index];
            if (!s.Active || s.Exploding) return;

            var stats = GetStats(s.Type);
            float mul = 1f;
            if (s.Type == ZombieType.Icecar)
                mul = part == ZombieHitPart.IcecarDriver ? stats.DriverDamageMul : stats.BodyDamageMul;

            var cfg = PlayerBulletManager.Instance;
            float kb = knockbackOverride >= 0f
                ? knockbackOverride
                : (cfg != null ? cfg.KnockbackForce : 2.8f);
            // 巨人/冰车等按类型放大击退，避免体型大+移速高把击退立刻吃掉
            float kbScale = GetTune(s.Type).KnockbackScale;
            if (kbScale < 0.01f)
            {
                if (s.Type == ZombieType.Giant) kbScale = 2.2f;
                else if (s.Type == ZombieType.Icecar) kbScale = 2.6f;
                else kbScale = 1f;
            }
            kb *= kbScale;
            float flash = cfg != null ? cfg.FlashDuration : 0.09f;

            if (knockDir.sqrMagnitude < 0.0001f && Player != null)
                knockDir = s.Pos - (Vector2)Player.position;
            if (knockDir.sqrMagnitude < 0.0001f)
                knockDir = Vector2.up;
            // 覆盖式击退（连续命中也能明显弹开）
            s.KnockVel = knockDir.normalized * kb;
            s.Vel = Vector2.zero;

            s.FlashUntil = Time.time + flash;
            s.Aggroed = true;

            Vector3 bloodPos = hitPoint.sqrMagnitude > 0.0001f
                ? new Vector3(hitPoint.x, hitPoint.y, 0f)
                : new Vector3(s.Pos.x, s.Pos.y, 0f);
            if (cfg != null)
                cfg.SpawnBlood(bloodPos);

            s.Hp -= damage * mul;
            if (s.Hp <= 0f)
                Kill(index);
        }

        /// <summary>子弹扫掠命中：线段附近最近僵尸。</summary>
        public bool TryHitBulletSweep(Vector2 from, Vector2 to, float hitRadius, float damage, Vector2 knockDir, bool ice = false)
        {
            EnsureHash();
            Vector2 mid = (from + to) * 0.5f;
            float halfLen = Vector2.Distance(from, to) * 0.5f;
            float hurtScale = PlayerBulletManager.Instance != null
                ? PlayerBulletManager.Instance.ZombieHurtRadiusScale
                : 2.2f;
            float queryR = hitRadius + halfLen + 2.5f * hurtScale;
            var near = _hash.QueryRadius(mid, queryR);

            int best = -1;
            float bestAlong = float.MaxValue;
            Vector2 bestHit = to;
            ZombieHitPart bestPart = ZombieHitPart.Default;

            for (int i = 0; i < near.Count; i++)
            {
                int idx = near[i];
                ref var s = ref _slots[idx];
                if (!s.Active) continue;

                float hurtR = s.Radius * hurtScale;
                float dist = DistancePointToSegment(s.Pos, from, to);
                if (dist > hurtR + hitRadius) continue;

                // 只取飞行段上「最先碰到」的僵尸（沿 from→to 的参数 t∈[0,1]）
                float along = ProjectAlongSegment(s.Pos, from, to);
                if (along < -0.05f || along > 1.05f) continue;
                along = Mathf.Clamp01(along);
                if (along >= bestAlong) continue;

                bestAlong = along;
                best = idx;
                bestHit = ClosestPointOnSegment(s.Pos, from, to);
                bestPart = s.Type == ZombieType.Icecar ? ZombieHitPart.IcecarBody : ZombieHitPart.Default;
            }

            if (best < 0) return false;
            if (knockDir.sqrMagnitude < 0.0001f)
                knockDir = (to - from).sqrMagnitude > 0.0001f ? (to - from).normalized : Vector2.right;
            ApplyDamage(best, damage, bestPart, bestHit, knockDir);
            if (ice)
                ApplyIceSlow(best, IceSlowDuration);
            return true;
        }

        public void ApplyIceSlow(int index, float duration)
        {
            if (_slots == null || index < 0 || index >= _slots.Length) return;
            ref var s = ref _slots[index];
            if (!s.Active) return;
            float until = Time.time + Mathf.Max(0.05f, duration);
            if (until > s.SlowUntil)
                s.SlowUntil = until;
        }

        float GetSlowMul(in Slot s)
        {
            if (Time.time >= s.SlowUntil) return 1f;
            return Mathf.Clamp(IceSlowMul, 0.05f, 1f);
        }

        /// <summary>近战：与红色判定框（Collider2D）形状一致的命中检测。</summary>
        public void ApplyMeleeBox(Collider2D hitbox, float damage, Vector2 knockDir, HashSet<int> alreadyHit)
        {
            if (hitbox == null) return;
            EnsureHash();

            var b = hitbox.bounds;
            float queryR = Mathf.Max(b.extents.x, b.extents.y) + 2.5f;
            var near = _hash.QueryRadius((Vector2)b.center, queryR);
            float meleeKb = PlayerBulletManager.Instance != null
                ? PlayerBulletManager.Instance.MeleeKnockback
                : 8.5f;

            for (int i = 0; i < near.Count; i++)
            {
                int idx = near[i];
                ref var s = ref _slots[idx];
                if (!s.Active) continue;
                if (alreadyHit != null && alreadyHit.Contains(idx)) continue;

                // 僵尸逻辑半径碰到判定框表面即命中（框外不扩成大圆）
                Vector2 closest = hitbox.ClosestPoint(s.Pos);
                float touchR = s.Radius * 0.9f;
                if ((closest - s.Pos).sqrMagnitude > touchR * touchR) continue;

                if (alreadyHit != null) alreadyHit.Add(idx);
                Vector2 dir = knockDir.sqrMagnitude > 0.0001f ? knockDir : (s.Pos - (Vector2)b.center);
                ApplyDamage(idx, damage, ZombieHitPart.Default, closest, dir, meleeKb);
            }
        }

        /// <summary>兼容旧调用：按圆扫（近战请改用 ApplyMeleeBox）。</summary>
        public void ApplyMeleeSweep(Vector2 center, float radius, float damage, Vector2 knockDir, HashSet<int> alreadyHit)
        {
            EnsureHash();
            var near = _hash.QueryRadius(center, radius + 2f);
            float meleeKb = PlayerBulletManager.Instance != null
                ? PlayerBulletManager.Instance.MeleeKnockback
                : 8.5f;

            for (int i = 0; i < near.Count; i++)
            {
                int idx = near[i];
                ref var s = ref _slots[idx];
                if (!s.Active) continue;
                if (alreadyHit != null && !alreadyHit.Add(idx)) continue;
                float touchR = s.Radius * 0.9f;
                if ((s.Pos - center).sqrMagnitude > (radius + touchR) * (radius + touchR)) continue;
                Vector2 dir = knockDir.sqrMagnitude > 0.0001f ? knockDir : (s.Pos - center);
                ApplyDamage(idx, damage, ZombieHitPart.Default, s.Pos, dir, meleeKb);
            }
        }

        static float DistancePointToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;
            if (len2 < 0.0000001f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
            Vector2 proj = a + ab * t;
            return Vector2.Distance(p, proj);
        }

        static float ProjectAlongSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;
            if (len2 < 0.0000001f) return 0f;
            return Vector2.Dot(p - a, ab) / len2;
        }

        static Vector2 ClosestPointOnSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;
            if (len2 < 0.0000001f) return a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
            return a + ab * t;
        }

        /// <summary>任意来源击杀僵尸时触发（玩家子弹/近战/植物爆炸等）。</summary>
        public static event System.Action ZombieKilled;

        public void Kill(int index)
        {
            if (index < 0 || index >= _slots.Length) return;
            ref var s = ref _slots[index];
            if (!s.Active) return;
            if (s.Type == ZombieType.Boss && EnableSfx)
            {
                if (!string.IsNullOrEmpty(SfxBossDeath))
                    Sound.PlaySound(SfxBossDeath, show_warn_log: false);
                if (!string.IsNullOrEmpty(SfxBossDeathExtra))
                    Sound.PlaySound(SfxBossDeathExtra, show_warn_log: false);
            }
            s.Exploding = false;
            s.ExplodeT = 0f;
            s.Active = false;
            s.State = ZombieState.Dead;
            if (s.Agent != null) s.Agent.Unbind();
            s.Agent = null;
            _active.Remove(index);
            _free.Push(index);
            InvalidateHash();
            NotifyZombieKilled();
        }

        void BeginExplosionDeath(int index)
        {
            if (index < 0 || index >= _slots.Length) return;
            ref var s = ref _slots[index];
            if (!s.Active || s.Exploding) return;
            s.Exploding = true;
            s.ExplodeT = 0f;
            s.Hp = 0f;
            s.Vel = Vector2.zero;
            s.KnockVel = Vector2.zero;
            s.FlashUntil = 0f;
            s.State = ZombieState.Dead;
            if (s.Agent != null)
                s.Agent.BeginExplosionDeath();
            NotifyZombieKilled();
        }

        static void NotifyZombieKilled()
        {
            try { ZombieKilled?.Invoke(); }
            catch (System.Exception e) { Debug.LogException(e); }
        }

        void FinishExplosionDeath(int index)
        {
            if (index < 0 || index >= _slots.Length) return;
            ref var s = ref _slots[index];
            if (!s.Active) return;
            s.Exploding = false;
            s.ExplodeT = 0f;
            s.Active = false;
            s.State = ZombieState.Dead;
            if (s.Agent != null) s.Agent.Unbind();
            s.Agent = null;
            _active.Remove(index);
            _free.Push(index);
            InvalidateHash();
        }

        bool _hashDirty = true;

        /// <summary>位置变动后标记；下一次查询才重建，避免每颗子弹/每棵植物整表重建。</summary>
        void InvalidateHash() => _hashDirty = true;

        void EnsureHash()
        {
            if (!_hashDirty) return;
            _hash.Clear();
            for (int i = 0; i < _active.Count; i++)
            {
                int idx = _active[i];
                ref var s = ref _slots[idx];
                if (s.Active) _hash.Insert(idx, s.Pos);
            }
            _hashDirty = false;
        }

        void Simulate(Vector2 playerPos, float dt)
        {
            int frame = Time.frameCount;
            int stride = Mathf.Max(1, FarUpdateStride);
            float animScale = Mathf.Max(0.01f, AnimSpeedScale);
            // 与 SyncAgents 同一套视野：进屏就该能动
            GetViewBounds(out var viewMin, out var viewMax, -CullMargin);

            for (int ai = _active.Count - 1; ai >= 0; ai--)
            {
                int idx = _active[ai];
                ref var s = ref _slots[idx];
                if (!s.Active) continue;

                // 爆炸死亡：停一切动作，只推进渐黑计时
                if (s.Exploding)
                {
                    s.Vel = Vector2.zero;
                    s.KnockVel = Vector2.zero;
                    s.ExplodeT += dt;
                    float u = Mathf.Clamp01(s.ExplodeT / ExplosionDeathDuration);
                    if (s.Agent != null)
                        s.Agent.SetExplosionFade(u);
                    if (s.ExplodeT >= ExplosionDeathDuration)
                        FinishExplosionDeath(idx);
                    continue;
                }

                var stats = GetStats(s.Type);
                float distSq = (playerPos - s.Pos).sqrMagnitude;
                float chaseSq = stats.ChaseRange * stats.ChaseRange;
                bool onScreen = InView(s.Pos, viewMin, viewMax);
                bool nearPhys = distSq <= _nearPhysicsRangeSq || onScreen;
                // 进屏强制进入模拟，避免「看得见却休眠」
                bool inActive = distSq <= _activeSimRangeSq || onScreen;

                if (s.AtkCd > 0f) s.AtkCd -= dt;

                // 击退：一律挡建筑，避免穿墙
                bool hardKnock = false;
                if (s.KnockVel.sqrMagnitude > 0.0001f)
                {
                    float damp = PlayerBulletManager.Instance != null
                        ? PlayerBulletManager.Instance.KnockbackDamping
                        : 5.5f;
                    s.Pos = MoveWithBuildings(s.Pos, s.KnockVel * dt, s.Radius);
                    s.KnockVel *= Mathf.Exp(-damp * dt);
                    if (s.KnockVel.sqrMagnitude < 0.04f)
                        s.KnockVel = Vector2.zero;
                    // 巨人/冰车：只要还有明显击退就暂停追击，否则移速会立刻盖掉弹开
                    float pauseSpd = KnockPauseChaseSpeed;
                    if (s.Type == ZombieType.Giant || s.Type == ZombieType.Icecar)
                        pauseSpd = Mathf.Min(pauseSpd, 0.35f);
                    hardKnock = s.KnockVel.sqrMagnitude >= pauseSpd * pauseSpd;
                }

                // 超远：休眠（可解除仇恨），跳过追击与 Physics
                if (!inActive)
                {
                    if (DropAggroWhenFar) s.Aggroed = false;
                    s.State = ZombieState.Idle;
                    s.Vel = Vector2.zero;
                    s.AnimTime += dt * animScale * AnimScaleForState(s.Type, s.State);
                    continue;
                }

                // 中距：降频更新
                if (!nearPhys && ((idx + frame) % stride) != 0)
                {
                    s.AnimTime += dt * animScale * AnimScaleForState(s.Type, s.State);
                    continue;
                }

                float stepDt = nearPhys ? dt : dt * stride;

                // 追击目标：坚果嘲讽优先 → 否则玩家与可攻击植物里更近的
                Vector2 chasePos = playerPos;
                int targetPlant = -1;
                bool chasePlant = false;
                if (PlantManager.Instance != null)
                {
                    if (PlantManager.Instance.TryGetTauntTarget(s.Pos, stats.ChaseRange, out var tauntPos, out int plantIdx))
                    {
                        chasePos = tauntPos;
                        targetPlant = plantIdx;
                        chasePlant = true;
                        s.Aggroed = true;
                    }
                    else if (PlantManager.Instance.TryGetNearestAttackablePlant(s.Pos, stats.ChaseRange, out var pPos, out int pIdx))
                    {
                        float pDistSq = (pPos - s.Pos).sqrMagnitude;
                        // 植物更近（或差不多）则优先打植物
                        if (pDistSq <= distSq * 1.05f)
                        {
                            chasePos = pPos;
                            targetPlant = pIdx;
                            chasePlant = true;
                            s.Aggroed = true;
                        }
                    }
                }

                float chaseDistSq = chasePlant ? (chasePos - s.Pos).sqrMagnitude : distSq;

                if (!s.Aggroed)
                {
                    // 探索向：只有玩家进入该怪追击范围才开战；屏内远处也待机
                    if (distSq > chaseSq)
                    {
                        s.State = ZombieState.Idle;
                        s.Vel = Vector2.zero;
                        s.AnimTime += stepDt * animScale * AnimScaleForState(s.Type, s.State);
                        continue;
                    }
                    s.Aggroed = true;
                }

                Vector2 toChase = chasePos - s.Pos;
                float dist = Mathf.Sqrt(Mathf.Max(0.0001f, chaseDistSq));
                bool playerDriving = !chasePlant && IsPlayerDriving();
                float keepOut = chasePlant
                    ? (PlantManager.Instance != null && PlantManager.Instance.TryGetPlantPos(targetPlant, out _, out float plantContact)
                        ? GetPlantKeepOut(plantContact, s.Radius)
                        : GetPlantKeepOut(GetPlantContactRadius(0.45f), s.Radius))
                    : GetPlayerKeepOut(s.Radius);
                float atkRange = GetAttackRange(s.Type);
                Vector2 desired;
                if (playerDriving)
                {
                    // 开车时禁止围环：围环中心在车内，会把怪吸到玩家位置粘在车上
                    desired = dist > 0.001f ? toChase / dist : Vector2.down;
                    if (CarRegistry.OverlapsParked(s.Pos, s.Radius * 1.05f))
                    {
                        s.Pos = CarRegistry.PushOutOfParked(s.Pos, s.Radius * 0.95f);
                        // 贴着车时改为切向滑开，不再朝车心挤
                        Vector2 away = s.Pos - chasePos;
                        if (away.sqrMagnitude > 0.0001f)
                        {
                            away.Normalize();
                            desired = new Vector2(-away.y, away.x);
                            if (Vector2.Dot(desired, toChase) < 0f)
                                desired = -desired;
                        }
                    }
                }
                else
                {
                    // 已侵入占位：先弹出，再切向滑，禁止往目标心里挤（像围建筑/车）
                    if (dist < keepOut * 0.98f)
                    {
                        Vector2 away = dist > 0.001f ? toChase / dist : Vector2.up;
                        s.Pos = MoveWithBuildings(s.Pos, -away * (keepOut - dist + 0.02f), s.Radius);
                        toChase = chasePos - s.Pos;
                        dist = Mathf.Sqrt(Mathf.Max(0.0001f, toChase.sqrMagnitude));
                        Vector2 tangent = dist > 0.001f
                            ? new Vector2(-toChase.y, toChase.x).normalized
                            : Vector2.right;
                        if (((idx * 3) & 1) == 0) tangent = -tangent;
                        desired = tangent;
                    }
                    else
                    {
                        // 围环贴在占位外缘，绝不小于 keepOut
                        float ringR = Mathf.Max(keepOut * 1.02f, SurroundRingRadius);
                        if (atkRange > 0.01f)
                            ringR = Mathf.Max(keepOut * 1.02f, Mathf.Min(ringR, Mathf.Max(atkRange, keepOut)));
                        if (dist < ringR * 2.2f)
                        {
                            float ang = idx * 2.3999632f;
                            Vector2 slot = chasePos + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * ringR;
                            Vector2 toSlot = slot - s.Pos;
                            desired = toSlot.sqrMagnitude > 0.0001f ? toSlot.normalized : Vector2.down;
                        }
                        else
                        {
                            desired = dist > 0.001f ? toChase / dist : Vector2.down;
                        }
                    }
                }

                if (toChase.sqrMagnitude > 0.01f)
                    s.Dir = DirIndex(toChase);

                if (s.Type == ZombieType.Boss)
                {
                    // 须在真实镜头内且已显示，才停追放技能；否则继续追
                    float distPlayer = Mathf.Sqrt(distSq);
                    bool bossVisible = IsBossVisibleForCombat(in s);
                    TickBoss(ref s, idx, playerPos, distPlayer, desired, stats, stepDt, nearPhys, hardKnock, bossVisible);
                }
                else
                {
                    // 冰车碾压：玩家 / 正在追的植物
                    float distPlayer = Mathf.Sqrt(distSq);
                    if (stats.CrushDamage)
                    {
                        if (!chasePlant && distPlayer <= s.Radius + CrushPlayerRadius)
                        {
                            if (Player2DStats.Instance != null)
                                Player2DStats.Instance.TakeZombieDamage(stats.CrushDps * stepDt);
                        }
                        else if (chasePlant && dist <= s.Radius + keepOut + CrushPlayerRadius &&
                                 PlantManager.Instance != null && targetPlant >= 0)
                        {
                            PlantManager.Instance.ApplyDamage(targetPlant, stats.CrushDps * stepDt, idx);
                        }
                    }

                    bool wasAttack = s.State == ZombieState.Attack;
                    float atkAnimLen = EstimateAttackAnimLen(s);
                    bool attacking = wasAttack && s.AnimTime < atkAnimLen;

                    // 占位推开后仍可贴边出手：判定至少覆盖 keepOut
                    // 冰车 AttackRange 常为 0：追植物时给一个贴身啃咬距离
                    float hitRange = atkRange > 0.01f
                        ? Mathf.Max(atkRange, keepOut * 1.02f)
                        : (chasePlant ? keepOut * 1.15f : 0f);
                    if (hitRange > 0.01f && dist <= hitRange)
                    {
                        if (s.AtkCd <= 0f)
                        {
                            s.AtkCd = Mathf.Max(0.35f, stats.AttackCooldown);
                            s.AnimTime = 0f;
                            s.State = ZombieState.Attack;
                            attacking = true;
                            PlayAttackSfx(s.Type);
                            float dmg = stats.AttackDamage;
                            // 冰车对植物至少造成一点啃咬伤害（碾压是持续的，这里是出手瞬间）
                            if (chasePlant && dmg <= 0.01f && s.Type == ZombieType.Icecar)
                                dmg = Mathf.Max(0.5f, stats.CrushDps * 0.35f);
                            if (dmg > 0f)
                            {
                                if (chasePlant && PlantManager.Instance != null)
                                    PlantManager.Instance.ApplyDamage(targetPlant, dmg, idx);
                                else if (Player2DStats.Instance != null)
                                    Player2DStats.Instance.TakeZombieDamage(dmg);
                            }
                        }
                        else if (attacking)
                        {
                            s.State = ZombieState.Attack;
                        }
                    }
                    else if (attacking)
                    {
                        s.State = ZombieState.Attack;
                    }

                    if (hardKnock)
                    {
                        s.Vel = Vector2.zero;
                    }
                    else if (attacking)
                    {
                        s.Vel = Vector2.zero;
                        if (nearPhys)
                            s.Vel += ComputeSeparationVelocity(idx, s.Pos, s.Radius) * 0.35f;
                    }
                    else
                    {
                        s.State = ZombieState.Move;
                        float slowMul = GetSlowMul(in s);
                        float moveSpd = stats.MoveSpeed * slowMul;
                        if (nearPhys)
                            s.Vel = Steer(s.Pos, desired, moveSpd, s.Radius);
                        else
                            s.Vel = desired * moveSpd;

                        if (nearPhys)
                        {
                            s.Vel += ComputeSeparationVelocity(idx, s.Pos, s.Radius);
                            float toward = Vector2.Dot(s.Vel, desired);
                            if (toward < moveSpd * 0.25f)
                                s.Vel += desired * (moveSpd * 0.25f - toward);
                        }

                        if (s.Vel.sqrMagnitude > 0.25f)
                            TryPlayMoveGroan(dist);
                    }
                }

                if (!hardKnock)
                {
                    float slowMul = GetSlowMul(in s);
                    float maxSpd = stats.MoveSpeed * slowMul * (nearPhys ? 1.15f : 1f);
                    float sp2 = s.Vel.sqrMagnitude;
                    if (sp2 > maxSpd * maxSpd)
                        s.Vel *= maxSpd / Mathf.Sqrt(sp2);

                    // 近距/中距追击都挡建筑（以前中距直接 += 会穿墙）
                    s.Pos = MoveWithBuildings(s.Pos, s.Vel * stepDt, s.Radius);
                    if (nearPhys)
                        ResolveBuildingPenetration(ref s);
                }
                else
                {
                    ResolveBuildingPenetration(ref s);
                }

                s.AnimTime += stepDt * animScale * AnimScaleForState(s.Type, s.State);
            }
        }

        float AnimScaleForState(ZombieType type, ZombieState state)
        {
            return GetTune(type).GetAnimSpeed(state);
        }

        float EstimateAttackAnimLen(in Slot s)
        {
            float fps = GetAnimFps(s.Type, s.State);
            int frames = 4;
            var set = s.Agent != null ? s.Agent.AnimSet : null;
            if (set != null)
            {
                int dir = ((s.Dir % 8) + 8) % 8;
                int n = set.GetAttackFrameCount(s.State, dir);
                if (n > 0) frames = n;
            }
            return frames / Mathf.Max(0.1f, fps);
        }

        void TickBoss(
            ref Slot s, int idx, Vector2 playerPos, float dist, Vector2 desired,
            ZombieTypeStats stats, float stepDt, bool nearPhys, bool hardKnock, bool onScreen)
        {
            // 技能进行中：站桩播动作、到点吐球/放小怪
            bool inSkill = (s.State == ZombieState.Attack || s.State == ZombieState.Attack2)
                           && s.AnimTime < EstimateAttackAnimLen(s);

            if (inSkill)
            {
                s.SkillElapsed += stepDt;
                if (!s.SkillEventDone)
                {
                    var hooks = s.Agent != null ? s.Agent.GetComponent<ZombieBossHooks>() : null;
                    float eventT = s.State == ZombieState.Attack2
                        ? (hooks != null ? hooks.Atk2EventTime : 0.7f)
                        : (hooks != null ? hooks.AtkBallEventTime : 0.9f);
                    if (s.SkillElapsed >= eventT)
                    {
                        s.SkillEventDone = true;
                        if (s.State == ZombieState.Attack2)
                        {
                            BossSpawnMinions(ref s, hooks);
                            PlayBossSfx(SfxBossSpawn);
                            PlayBossSfx(SfxBossSpawnPop);
                        }
                        else
                        {
                            BossSpitBall(ref s, playerPos, hooks);
                        }
                    }
                }

                BossStandVel(ref s, idx, nearPhys, hardKnock);
                return;
            }

            Vector2 toPlayer = playerPos - s.Pos;

            // 镜头内且已显示：停止追击，循环 吐球 ↔ 放僵尸
            if (onScreen)
            {
                if (toPlayer.sqrMagnitude > 0.01f)
                    s.Dir = DirIndex(toPlayer);

                if (s.AtkCd <= 0f)
                {
                    bool useAtk2 = s.BossNextAtk2;
                    s.BossNextAtk2 = !useAtk2;
                    s.State = useAtk2 ? ZombieState.Attack2 : ZombieState.Attack;
                    s.AnimTime = 0f;
                    s.SkillElapsed = 0f;
                    s.SkillEventDone = false;
                    s.AtkCd = Mathf.Max(0.2f, BossSkillCooldown > 0.01f ? BossSkillCooldown : stats.AttackCooldown);
                    PlayRandomBossVoice();
                }
                else
                {
                    s.State = ZombieState.Idle;
                }

                BossStandVel(ref s, idx, nearPhys, hardKnock);
                return;
            }

            // 未显示/出屏：只追玩家，真正露脸后再站桩放技能
            s.State = ZombieState.Move;
            if (hardKnock)
            {
                s.Vel = Vector2.zero;
                return;
            }

            Vector2 chaseDir = toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized : Vector2.down;
            s.Dir = DirIndex(chaseDir);
            float slowMul = GetSlowMul(in s);
            float moveSpd = stats.MoveSpeed * slowMul;
            if (nearPhys)
                s.Vel = Steer(s.Pos, chaseDir, moveSpd, s.Radius);
            else
                s.Vel = chaseDir * moveSpd;

            if (nearPhys)
            {
                s.Vel += ComputeSeparationVelocity(idx, s.Pos, s.Radius);
                float toward = Vector2.Dot(s.Vel, chaseDir);
                if (toward < moveSpd * 0.25f)
                    s.Vel += chaseDir * (moveSpd * 0.25f - toward);
            }

            if (s.Vel.sqrMagnitude > 0.25f)
                TryPlayBossMoveVoice(dist);
        }

        void BossStandVel(ref Slot s, int idx, bool nearPhys, bool hardKnock)
        {
            if (hardKnock)
            {
                s.Vel = Vector2.zero;
                return;
            }
            s.Vel = Vector2.zero;
            if (nearPhys)
                s.Vel += ComputeSeparationVelocity(idx, s.Pos, s.Radius) * 0.3f;
        }

        /// <summary>
        /// 僵王可开战：落在镜头内（略内缩，排除裁剪边）且 Agent 已解除裁剪在显示。
        /// </summary>
        bool IsBossVisibleForCombat(in Slot s)
        {
            // 正 pad = 内缩，避免「逻辑进屏但画面外/未 Sync 显示」就放技能
            GetViewBounds(out var min, out var max, 1.25f);
            if (!InView(s.Pos, min, max)) return false;
            if (s.Agent == null || s.Agent.IsCulled) return false;
            return true;
        }

        void BossSpitBall(ref Slot s, Vector2 playerPos, ZombieBossHooks hooks)
        {
            bool fire = Random.value > 0.5f;
            var prefab = fire ? PrefabBossFireBall : PrefabBossIceBall;
            if (prefab == null)
            {
                Debug.LogWarning("[Zombie] Boss 球预制体缺失，请执行 Game → Zombie → Build Boss Ball Prefabs");
                return;
            }

            Vector3 origin = hooks != null
                ? hooks.GetBallWorldPos(s.Dir)
                : (Vector3)(s.Pos + Vector2.up * 1.2f);
            Vector2 dir = playerPos - (Vector2)origin;
            if (dir.sqrMagnitude < 0.0001f) dir = DirToVector(s.Dir);

            var go = SimplePool.Spawn(prefab, origin, Quaternion.identity);
            var ball = go.GetComponent<BossBallProjectile>();
            if (ball == null) ball = go.AddComponent<BossBallProjectile>();
            var hitFx = fire ? PrefabBossFireHitFx : PrefabBossIceHitFx;
            ball.Launch(
                dir,
                BossBallSpeed,
                BossBallDamage,
                BossBallLifetime,
                BossBallHitRadius,
                BuildingMask,
                fire,
                hitFx,
                BossBallHitFxScale,
                16f,
                SfxBossBallHit);
            PlayBossSfx(SfxBossBall);
        }

        static readonly ZombieType[] BossMinionPool =
        {
            ZombieType.Normal,
            ZombieType.Allstar,
            ZombieType.Ball,
            ZombieType.Giant,
            ZombieType.Icecar,
        };

        void BossSpawnMinions(ref Slot s, ZombieBossHooks hooks)
        {
            // 一次只放一种；数量 2–4；种类从非 Boss 池随机
            var type = BossMinionPool[Random.Range(0, BossMinionPool.Length)];
            int min = hooks != null ? hooks.SpawnCountMin : 2;
            int max = hooks != null ? hooks.SpawnCountMax : 4;
            if (max < min) { int t = min; min = max; max = t; }
            min = Mathf.Max(1, min);
            max = Mathf.Max(min, max);
            int count = Random.Range(min, max + 1);
            float jitter = hooks != null ? hooks.SpawnJitter : 0.6f;
            Vector2 basePos = hooks != null
                ? (Vector2)hooks.GetSpawnWorldPos(s.Dir)
                : s.Pos + DirToVector(s.Dir) * 1.2f;

            float bodyR = GetStats(type).Radius;
            var roads = CollectRoadPoints(basePos, Mathf.Max(18f, jitter * 12f + 12f));
            for (int i = 0; i < count; i++)
            {
                Vector2 p;
                if (!TryFindSpawnSlot(basePos, Mathf.Max(6f, jitter * 8f + 4f), bodyR, roads, out p))
                {
                    // 路点不够时：贴路心或推离建筑
                    if (roads.Count > 0)
                        p = roads[Random.Range(0, roads.Count)];
                    else
                        p = basePos + Random.insideUnitCircle * jitter;
                    if (!TryResolveSpawnClearOfBuildings(ref p, bodyR))
                        continue;
                }
                SpawnAt(type, p);
            }
        }

        void PlayBossSfx(string url)
        {
            if (!EnableSfx || string.IsNullOrEmpty(url)) return;
            Sound.PlaySound(url, show_warn_log: false);
        }

        void PlayRandomBossVoice()
        {
            if (!EnableSfx) return;
            if (SfxBossVoices == null || SfxBossVoices.Length == 0) return;
            string url = SfxBossVoices[Random.Range(0, SfxBossVoices.Length)];
            PlayBossSfx(url);
        }

        void TryPlayBossMoveVoice(float distToPlayer)
        {
            if (!EnableSfx) return;
            var pool = (SfxBossVoices != null && SfxBossVoices.Length > 0) ? SfxBossVoices : SfxGroans;
            if (pool == null || pool.Length == 0) return;
            if (distToPlayer > GroanMaxDistance) return;

            float now = Time.time;
            if (now >= _groanBudgetWindow + 1f)
            {
                _groanBudgetWindow = now;
                _groansThisSecond = 0;
            }
            if (_groansThisSecond >= Mathf.Max(1, GroanMaxPerSecond)) return;
            if (now < _nextGroanTime) return;

            float chance = Mathf.Lerp(0.28f, 0.05f, Mathf.Clamp01(distToPlayer / Mathf.Max(1f, GroanMaxDistance)));
            if (Random.value > chance) return;

            string url = pool[Random.Range(0, pool.Length)];
            if (string.IsNullOrEmpty(url)) return;
            Sound.PlaySound(url, show_warn_log: false);
            _groansThisSecond++;
            _nextGroanTime = now + Random.Range(
                Mathf.Max(0.35f, GroanMinInterval),
                Mathf.Max(GroanMinInterval, GroanMaxInterval));
        }

        static Vector2 DirToVector(int dir)
        {
            float ang = (dir & 7) * (Mathf.PI * 0.25f);
            return new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
        }

        string GetAttackSfx(ZombieType type)
        {
            switch (type)
            {
                case ZombieType.Allstar: return SfxAttackAllstar;
                case ZombieType.Ball: return SfxAttackBall;
                case ZombieType.Giant: return SfxAttackGiant;
                case ZombieType.Icecar: return SfxAttackIcecar;
                case ZombieType.Boss: return SfxBossBall;
                default: return SfxAttackNormal;
            }
        }

        void PlayAttackSfx(ZombieType type)
        {
            if (!EnableSfx) return;
            float now = Time.time;
            if (now < _nextAttackSfxTime) return;
            string url = GetAttackSfx(type);
            if (string.IsNullOrEmpty(url)) return;
            _nextAttackSfxTime = now + Mathf.Max(0.02f, AttackSfxMinInterval);
            Sound.PlaySound(url, show_warn_log: false);
        }

        void TryPlayMoveGroan(float distToPlayer)
        {
            if (!EnableSfx) return;
            if (SfxGroans == null || SfxGroans.Length == 0) return;
            if (distToPlayer > GroanMaxDistance) return;

            float now = Time.time;
            if (now >= _groanBudgetWindow + 1f)
            {
                _groanBudgetWindow = now;
                _groansThisSecond = 0;
            }
            if (_groansThisSecond >= Mathf.Max(1, GroanMaxPerSecond)) return;
            if (now < _nextGroanTime) return;

            // 距离越近越容易叫；远了几乎不叫
            float chance = Mathf.Lerp(0.35f, 0.04f, Mathf.Clamp01(distToPlayer / Mathf.Max(1f, GroanMaxDistance)));
            if (Random.value > chance) return;

            string url = SfxGroans[Random.Range(0, SfxGroans.Length)];
            if (string.IsNullOrEmpty(url)) return;

            Sound.PlaySound(url, show_warn_log: false);
            _groansThisSecond++;
            _nextGroanTime = now + Random.Range(
                Mathf.Max(0.2f, GroanMinInterval),
                Mathf.Max(GroanMinInterval, GroanMaxInterval));
        }

        float PairMinDist(float radiusA, float radiusB)
        {
            return (EffectiveSepX(radiusA, radiusB) + EffectiveSepY(radiusA, radiusB)) * 0.5f;
        }

        /// <summary>面板 Spacing 优先；未设时才回退 Radius 倍率 / MinSeparation。</summary>
        float EffectiveSepX(float radiusA = 0.6f, float radiusB = 0.6f)
        {
            if (SeparationSpacingX > 0.01f)
                return SeparationSpacingX;
            float fromRadius = (radiusA + radiusB) * Mathf.Max(0.1f, SeparationRadiusMul);
            return Mathf.Max(0.2f, MinSeparationDistance, fromRadius);
        }

        float EffectiveSepY(float radiusA = 0.6f, float radiusB = 0.6f)
        {
            if (SeparationSpacingY > 0.01f)
                return SeparationSpacingY;
            float fromRadius = (radiusA + radiusB) * Mathf.Max(0.1f, SeparationRadiusMul);
            return Mathf.Max(0.2f, MinSeparationDistance, fromRadius);
        }

        /// <summary>AABB 间距：完全按 SeparationSpacingX/Y；返回半量修正。</summary>
        bool TrySepCorrection(Vector2 a, Vector2 b, float radiusA, float radiusB, out Vector2 halfCorr)
        {
            halfCorr = default;
            float needX = EffectiveSepX(radiusA, radiusB);
            float needY = EffectiveSepY(radiusA, radiusB);
            float dx = a.x - b.x;
            float dy = a.y - b.y;
            float adx = Mathf.Abs(dx);
            float ady = Mathf.Abs(dy);
            if (adx >= needX || ady >= needY) return false;

            float penX = needX - adx;
            float penY = needY - ady;
            if (penX < penY)
            {
                float sx = dx >= 0f ? 1f : -1f;
                if (adx < 0.00001f) sx = 1f;
                halfCorr = new Vector2(sx * penX * 0.5f, 0f);
            }
            else
            {
                float sy = dy >= 0f ? 1f : -1f;
                if (ady < 0.00001f) sy = 1f;
                halfCorr = new Vector2(0f, sy * penY * 0.5f);
            }
            return true;
        }

        Vector2 ComputeSeparationVelocity(int selfIdx, Vector2 pos, float radius)
        {
            float needX = EffectiveSepX(radius, radius);
            float needY = EffectiveSepY(radius, radius);
            float queryR = Mathf.Max(needX, needY) * 2.5f;
            var near = _hash.QueryRadius(pos, queryR);
            Vector2 sep = Vector2.zero;
            for (int k = 0; k < near.Count; k++)
            {
                int j = near[k];
                if (j == selfIdx) continue;
                ref var o = ref _slots[j];
                if (!o.Active) continue;

                if (!TrySepCorrection(pos, o.Pos, radius, o.Radius, out var half))
                    continue;
                // 按穿透距离推开（不再平方衰减到几乎看不见）
                float mag = half.magnitude;
                if (mag < 0.0001f) continue;
                float norm = Mathf.Max(0.01f, Mathf.Max(needX, needY) * 0.5f);
                float push = Mathf.Clamp01(mag / norm);
                sep += half.normalized * (push * mag * 2f);
            }
            // 场景里 Strength 若被调得很低，至少保证有基础推力
            float strength = Mathf.Max(8f, SeparationStrength);
            return sep * strength;
        }

        float GetPlayerKeepOut(float zombieRadius)
        {
            float keep = PlayerBodyRadius
                + zombieRadius * Mathf.Max(0f, PlayerZombieRadiusScale)
                + Mathf.Max(0f, PlayerContactPadding);
            return Mathf.Max(0.35f, PlayerMinKeepOut, keep);
        }

        float GetPlantContactRadius(float plantLogicRadius)
        {
            if (PlantManager.Instance != null)
                return PlantManager.Instance.GetPlantContactRadius(plantLogicRadius);
            return Mathf.Max(PlantMinContactRadius, plantLogicRadius * Mathf.Max(1f, PlantContactRadiusScale));
        }

        /// <summary>
        /// plantContactRadius：已是接触半径（PlantManager.TryGetPlantPos / ForEachPlantBody 已换算），勿再乘 Scale。
        /// </summary>
        float GetPlantKeepOut(float plantContactRadius, float zombieRadius)
        {
            return Mathf.Max(0.85f,
                plantContactRadius
                + zombieRadius * Mathf.Max(0f, PlayerZombieRadiusScale)
                + Mathf.Max(0f, PlantContactPadding));
        }

        static bool IsPlayerDriving()
        {
            return Player2DVehicle.Instance != null && Player2DVehicle.Instance.IsDriving;
        }

        /// <summary>
        /// 车辆撞怪：用车体 Collider2D；首次接触造成伤害；持续接触只向两侧挤开（不顶着往前推）。
        /// </summary>
        public void ApplyVehicleContacts(
            Collider2D carCol,
            float damage,
            float hitKnockback,
            float pushKnockback,
            float hitLaunchDistance,
            float pushSeparateSpeed,
            Vector2 moveDir,
            HashSet<int> touching,
            HashSet<int> scratch)
        {
            if (carCol == null || touching == null || scratch == null) return;
            EnsureHash();
            scratch.Clear();

            Vector2 center = carCol.bounds.center;
            float queryR = Mathf.Max(carCol.bounds.extents.x, carCol.bounds.extents.y) + 3f;
            var near = _hash.QueryRadius(center, queryR);
            bool moving = moveDir.sqrMagnitude > 0.0001f;
            Vector2 moveN = moving ? moveDir.normalized : Vector2.zero;
            Vector2 sideAxis = moving ? new Vector2(-moveN.y, moveN.x) : Vector2.right;
            float dt = Time.fixedDeltaTime > 0.0001f ? Time.fixedDeltaTime : 0.02f;
            // 略放大接触壳，避免被同帧弹出后判定不到、打不出伤害
            const float hitSkin = 0.35f;

            for (int i = 0; i < near.Count; i++)
            {
                int idx = near[i];
                ref var s = ref _slots[idx];
                if (!s.Active || s.Exploding) continue;

                float zR = s.Radius * 0.95f;
                if (!CarRegistry.CircleHitsCollider(s.Pos, zR + hitSkin, carCol))
                    continue;

                scratch.Add(idx);

                Vector2 closest = carCol.enabled
                    ? carCol.ClosestPoint(s.Pos)
                    : ClosestPointOnAabb(s.Pos, carCol.bounds);
                Vector2 delta = s.Pos - closest;
                float distSq = delta.sqrMagnitude;

                Vector2 away;
                if (distSq < 0.00001f)
                {
                    away = s.Pos - center;
                    if (away.sqrMagnitude < 0.0001f)
                        away = moving ? sideAxis : Vector2.up;
                    away.Normalize();
                }
                else
                {
                    away = delta / Mathf.Sqrt(distSq);
                }

                // 往两侧挤：按相对车身左右选侧向，而不是沿行进方向顶开
                Vector2 side = sideAxis;
                if (Vector2.Dot(away, side) < 0f)
                    side = -side;
                Vector2 knockDir = moving
                    ? (side * 1.15f + away * 0.55f).normalized
                    : away;

                bool firstHit = !touching.Contains(idx);
                // 只有车在动时才造成撞击伤害；停着被僵尸撞上来只挤开、不扣血
                if (firstHit && moving && damage > 0.01f)
                {
                    ApplyDamage(idx, damage, ZombieHitPart.Default, s.Pos, knockDir, hitKnockback);
                    float launch = Mathf.Max(0.5f, hitLaunchDistance);
                    s.Pos = MoveWithBuildings(s.Pos, knockDir * launch, s.Radius);
                }
                else
                {
                    ApplyKnockback(idx, knockDir, pushKnockback);
                }

                // 硬挤出车体外缘，额外侧向推开（不沿车头方向顶着走）
                Vector2 ejected = CarRegistry.EjectFromCollider(s.Pos, zR, carCol);
                Vector2 move = ejected - s.Pos;
                if (moving)
                    move += side * (pushSeparateSpeed * dt);
                else if (pushSeparateSpeed > 0.01f)
                    move += away * (pushSeparateSpeed * 0.35f * dt);
                s.Pos = MoveWithBuildings(s.Pos, move, s.Radius);
            }

            touching.Clear();
            foreach (var id in scratch)
                touching.Add(id);
            InvalidateHash();
        }

        static Vector2 ClosestPointOnAabb(Vector2 pos, Bounds b)
        {
            return new Vector2(
                Mathf.Clamp(pos.x, b.min.x, b.max.x),
                Mathf.Clamp(pos.y, b.min.y, b.max.y));
        }

        public void ApplyKnockback(int index, Vector2 knockDir, float knockForce)
        {
            if (index < 0 || index >= _slots.Length) return;
            ref var s = ref _slots[index];
            if (!s.Active || s.Exploding) return;
            if (knockDir.sqrMagnitude < 0.0001f)
                knockDir = Vector2.up;
            float kb = Mathf.Max(0f, knockForce);
            float kbScale = GetTune(s.Type).KnockbackScale;
            if (kbScale < 0.01f)
            {
                if (s.Type == ZombieType.Giant) kbScale = 2.2f;
                else if (s.Type == ZombieType.Icecar) kbScale = 2.6f;
                else kbScale = 1f;
            }
            s.KnockVel = knockDir.normalized * (kb * kbScale);
            s.Vel = Vector2.zero;
        }

        /// <summary>
        /// 玩家与僵尸距离占位：像挡障碍一样不让重叠；玩家可把僵尸挤开（只推僵尸）。
        /// </summary>
        void ResolvePlayerSeparation(Vector2 playerPos, float dt)
        {
            // 开车时占位目标仍在车体内，会把怪硬吸到玩家位置；挡怪交给车体碰撞
            if (IsPlayerDriving())
                return;

            Vector2 playerVel = Vector2.zero;
            var rb = Player != null ? Player.GetComponent<Rigidbody2D>() : null;
            if (rb != null) playerVel = rb.velocity;
            float playerSpd = playerVel.magnitude;
            bool playerMoving = playerSpd > 0.15f;
            Vector2 playerDir = playerMoving ? playerVel / playerSpd : Vector2.zero;

            int iters = Mathf.Max(1, PlayerSeparationIterations);
            for (int it = 0; it < iters; it++)
            {
                for (int ai = 0; ai < _active.Count; ai++)
                {
                    int idx = _active[ai];
                    ref var s = ref _slots[idx];
                    if (!s.Active) continue;

                    Vector2 delta = s.Pos - playerPos;
                    float distSq = delta.sqrMagnitude;
                    float keepOut = GetPlayerKeepOut(s.Radius);
                    float keepOutSq = keepOut * keepOut;
                    // 稍远也做软推查询范围
                    if (distSq > keepOutSq * 4f && distSq > 4f) continue;

                    Vector2 away;
                    float dist;
                    if (distSq < 0.00001f)
                    {
                        float ang = idx * 2.399963f;
                        away = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                        dist = 0f;
                    }
                    else
                    {
                        dist = Mathf.Sqrt(distSq);
                        away = delta / dist;
                    }

                    if (dist < keepOut)
                    {
                        // 硬推出到占位边缘（玩家不动）
                        Vector2 target = playerPos + away * keepOut;
                        // 玩家朝僵尸挤：额外沿挤出方向推开
                        if (playerMoving && Vector2.Dot(playerDir, away) < -0.05f)
                        {
                            float into = -Vector2.Dot(playerDir, away); // 0~1 挤入程度
                            target += away * (playerSpd * PlayerPushMul * into * dt);
                        }

                        Vector2 move = target - s.Pos;
                        s.Pos = MoveWithBuildings(s.Pos, move, s.Radius);
                        // 清掉朝玩家内部的速度，避免下帧又挤进去
                        float vn = Vector2.Dot(s.Vel, away);
                        if (vn < 0f) s.Vel -= away * vn;
                    }
                    else if (playerMoving && dist < keepOut * 1.35f
                             && Vector2.Dot(playerDir, away) < -0.15f)
                    {
                        // 未重叠但玩家迎面挤：软推
                        float t = 1f - (dist - keepOut) / Mathf.Max(0.01f, keepOut * 0.35f);
                        float shove = playerSpd * PlayerPushMul * t * dt;
                        s.Pos = MoveWithBuildings(s.Pos, away * shove, s.Radius);
                    }
                }
            }
        }

        /// <summary>植物硬占位：僵尸不得叠进植物精灵（可啃边，不可吞没）。</summary>
        void ResolvePlantSeparationNear(Vector2 playerPos)
        {
            var pm = PlantManager.Instance;
            if (pm == null || pm.ActiveCount <= 0) return;

            EnsureHash();
            int iters = Mathf.Max(1, PlantSeparationIterations);
            for (int it = 0; it < iters; it++)
            {
                if (it > 0) InvalidateHash();
                EnsureHash();
                pm.ForEachPlantBody((plantPos, plantRadius) =>
                {
                    // 以植物为中心查附近僵尸，不依赖是否靠近玩家
                    float queryR = GetPlantKeepOut(plantRadius, 1.2f) + 2.5f;
                    var near = _hash.QueryRadius(plantPos, queryR);
                    for (int k = 0; k < near.Count; k++)
                    {
                        int idx = near[k];
                        ref var s = ref _slots[idx];
                        if (!s.Active || s.Exploding) continue;

                        float keepOut = GetPlantKeepOut(plantRadius, s.Radius);
                        Vector2 delta = s.Pos - plantPos;
                        float distSq = delta.sqrMagnitude;
                        if (distSq >= keepOut * keepOut) continue;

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

                        Vector2 target = plantPos + away * keepOut;
                        s.Pos = MoveWithBuildings(s.Pos, target - s.Pos, s.Radius);
                        float vn = Vector2.Dot(s.Vel, away);
                        if (vn < 0f) s.Vel -= away * vn;
                    }
                });
            }
        }

        /// <summary>仅玩家附近硬分离：强制中心距 ≥ MinSeparationDistance。</summary>
        void ResolveOverlapsNear(Vector2 playerPos)
        {
            int iters = Mathf.Max(1, SeparationIterations);
            for (int it = 0; it < iters; it++)
            {
                if (it > 0) InvalidateHash();
                EnsureHash();
                for (int ai = 0; ai < _active.Count; ai++)
                {
                    int idx = _active[ai];
                    ref var s = ref _slots[idx];
                    if (!s.Active) continue;
                    if ((s.Pos - playerPos).sqrMagnitude > _nearPhysicsRangeSq) continue;

                    float queryR = Mathf.Max(EffectiveSepX(s.Radius, s.Radius), EffectiveSepY(s.Radius, s.Radius)) * 2.2f;
                    var near = _hash.QueryRadius(s.Pos, queryR);
                    for (int k = 0; k < near.Count; k++)
                    {
                        int j = near[k];
                        if (j <= idx) continue;
                        ref var o = ref _slots[j];
                        if (!o.Active) continue;

                        if (!TrySepCorrection(s.Pos, o.Pos, s.Radius, o.Radius, out var corr))
                            continue;
                        s.Pos += corr;
                        o.Pos -= corr;
                    }
                }
            }
        }

        Vector2 Steer(Vector2 pos, Vector2 desiredDir, float speed, float radius)
        {
            Vector2 vel = desiredDir * speed;
            float probe = Mathf.Max(ObstacleProbe, speed * 0.12f);

            // 先看停放车辆（不走 Physics 缓冲，避免漏检）
            if (SteerAwayFromParkedCars(pos, desiredDir, speed, radius, probe, ref vel))
                return vel;

            int count = Physics2D.CircleCastNonAlloc(
                pos, radius * 0.9f, desiredDir, _castHits, probe, BuildingMask);
            for (int i = 0; i < count; i++)
            {
                var col = _castHits[i].collider;
                if (col == null || col.isTrigger) continue;
                if (!IsBuildingCollider(col)) continue;

                Vector2 n = _castHits[i].normal;
                Vector2 slide = desiredDir - n * Vector2.Dot(desiredDir, n);
                if (slide.sqrMagnitude < 0.01f)
                    slide = new Vector2(-desiredDir.y, desiredDir.x);
                // 贴墙时减速，避免硬挤进
                float hitFrac = Mathf.Clamp01(_castHits[i].fraction);
                float keep = Mathf.Lerp(0.15f, 1f, hitFrac);
                vel = slide.normalized * (speed * keep);
                break;
            }
            return vel;
        }

        bool SteerAwayFromParkedCars(Vector2 pos, Vector2 desiredDir, float speed, float radius, float probe, ref Vector2 vel)
        {
            Vector2 probeEnd = pos + desiredDir * probe;
            bool hit = false;
            Vector2 hitNormal = Vector2.zero;
            float bestT = 2f;

            for (int i = 0; i < CarRegistry.Count; i++)
            {
                var car = CarRegistry.GetAt(i);
                if (!CarRegistry.BlocksZombies(car)) continue;
                var col = car.GetBodyCollider();

                // 终点或中点已撞上 → 按车体碰撞体绕行（含正在驾驶的车）
                if (CarRegistry.CircleHitsCollider(probeEnd, radius * 0.9f, col)
                    || CarRegistry.CircleHitsCollider(pos + desiredDir * (probe * 0.5f), radius * 0.9f, col)
                    || CarRegistry.CircleHitsCollider(pos, radius * 0.9f, col))
                {
                    Vector2 closest = col.ClosestPoint(pos);
                    Vector2 n = pos - closest;
                    if (n.sqrMagnitude < 0.0001f)
                        n = pos - (Vector2)col.bounds.center;
                    if (n.sqrMagnitude < 0.0001f)
                        n = Vector2.up;
                    n.Normalize();
                    float t = Vector2.Distance(pos, closest) / Mathf.Max(0.01f, probe);
                    if (t < bestT)
                    {
                        bestT = t;
                        hitNormal = n;
                        hit = true;
                    }
                }
            }

            if (!hit) return false;

            Vector2 slide = desiredDir - hitNormal * Vector2.Dot(desiredDir, hitNormal);
            if (slide.sqrMagnitude < 0.01f)
                slide = new Vector2(-desiredDir.y, desiredDir.x);
            float keep = Mathf.Lerp(0.12f, 1f, Mathf.Clamp01(bestT));
            vel = slide.normalized * (speed * keep);
            return true;
        }

        /// <summary>大步长细分移动，防止一帧跨过薄墙。</summary>
        Vector2 MoveWithBuildings(Vector2 from, Vector2 delta, float radius)
        {
            float len = delta.magnitude;
            if (len < 0.0000001f) return from;

            // 步长收紧，减少穿薄墙
            float maxStep = Mathf.Max(0.08f, radius * 0.28f);
            if (len <= maxStep)
                return TryMove(from, delta, radius);

            int steps = Mathf.Clamp(Mathf.CeilToInt(len / maxStep), 1, 12);
            Vector2 step = delta / steps;
            Vector2 pos = from;
            for (int i = 0; i < steps; i++)
            {
                Vector2 next = TryMove(pos, step, radius);
                if ((next - pos).sqrMagnitude < 0.00000001f)
                    break;
                pos = next;
            }
            return pos;
        }

        /// <summary>尝试移动；撞建筑则拆轴滑动，仍撞则停。</summary>
        Vector2 TryMove(Vector2 from, Vector2 delta, float radius)
        {
            if (delta.sqrMagnitude < 0.0000001f) return from;

            Vector2 full = from + delta;
            if (!OverlapsBuilding(full, radius)) return full;

            Vector2 xOnly = from + new Vector2(delta.x, 0f);
            bool xOk = !OverlapsBuilding(xOnly, radius);
            Vector2 yOnly = from + new Vector2(0f, delta.y);
            bool yOk = !OverlapsBuilding(yOnly, radius);

            if (xOk && yOk)
            {
                // 两边单独都行但斜向不行：优先位移更大的轴
                return Mathf.Abs(delta.x) >= Mathf.Abs(delta.y) ? xOnly : yOnly;
            }
            if (xOk) return xOnly;
            if (yOk) return yOnly;
            return from;
        }

        void ResolveBuildingsNear(Vector2 playerPos)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                int idx = _active[i];
                ref var s = ref _slots[idx];
                if (!s.Active) continue;
                if ((s.Pos - playerPos).sqrMagnitude > _nearPhysicsRangeSq) continue;
                ResolveBuildingPenetration(ref s);
            }
        }

        /// <summary>落点/寻路用：是否与建筑或停放车辆重叠。</summary>
        public bool IsBlockedByBuilding(Vector2 pos, float radius) => OverlapsBuilding(pos, radius);

        bool OverlapsBuilding(Vector2 pos, float radius)
        {
            if (CarRegistry.OverlapsParked(pos, radius * 0.85f))
                return true;

            // 用完整逻辑半径检测，避免踩进墙缘 / 穿薄墙（门 isTrigger 仍会放过）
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

        void ResolveParkedCarsNear(Vector2 playerPos)
        {
            if (CarRegistry.Count <= 0) return;
            for (int i = 0; i < _active.Count; i++)
            {
                int idx = _active[i];
                ref var s = ref _slots[idx];
                if (!s.Active) continue;
                if ((s.Pos - playerPos).sqrMagnitude > _nearPhysicsRangeSq) continue;

                Vector2 before = s.Pos;
                s.Pos = CarRegistry.PushOutOfParked(s.Pos, s.Radius * 0.95f);
                if ((s.Pos - before).sqrMagnitude < 0.0001f) continue;

                Vector2 nrm = (s.Pos - before).normalized;
                float vn = Vector2.Dot(s.Vel, nrm);
                if (vn < 0f) s.Vel -= nrm * vn;
                float kn = Vector2.Dot(s.KnockVel, nrm);
                if (kn < 0f) s.KnockVel -= nrm * kn;
            }
        }

        void ResolveBuildingPenetration(ref Slot s)
        {
            float r = Mathf.Max(0.12f, s.Radius);

            // 车辆：直接弹到外缘（避免卡在车内部只挪半步）
            Vector2 ejected = CarRegistry.PushOutOfParked(s.Pos, r);
            if ((ejected - s.Pos).sqrMagnitude > 0.0001f)
            {
                Vector2 nrm = (ejected - s.Pos).normalized;
                s.Pos = ejected;
                float vn = Vector2.Dot(s.Vel, nrm);
                if (vn < 0f) s.Vel -= nrm * vn;
                float kn = Vector2.Dot(s.KnockVel, nrm);
                if (kn < 0f) s.KnockVel -= nrm * kn;
            }

            int n = Physics2D.OverlapCircleNonAlloc(s.Pos, r, _overlapCols, BuildingMask);
            for (int i = 0; i < n; i++)
            {
                var col = _overlapCols[i];
                if (col == null || col.isTrigger) continue;
                // 车辆已在上面处理
                if (col.GetComponentInParent<CarVehicle>() != null) continue;
                if (!IsBuildingCollider(col)) continue;

                // 深入内部时硬弹出，而不是只挪 Radius
                if (col.OverlapPoint(s.Pos))
                {
                    Vector2 outPos = CarRegistry.EjectFromCollider(s.Pos, r, col);
                    Vector2 nrm = (outPos - s.Pos).normalized;
                    if (nrm.sqrMagnitude < 0.0001f) nrm = Vector2.up;
                    s.Pos = outPos;
                    float vn = Vector2.Dot(s.Vel, nrm);
                    if (vn < 0f) s.Vel -= nrm * vn;
                    float kn = Vector2.Dot(s.KnockVel, nrm);
                    if (kn < 0f) s.KnockVel -= nrm * kn;
                    continue;
                }

                Vector2 closest = col.ClosestPoint(s.Pos);
                Vector2 delta = s.Pos - closest;
                float d = delta.magnitude;
                if (d < 0.0001f || d >= r) continue;

                Vector2 push = delta / d * (r - d + 0.02f);
                s.Pos += push;
                Vector2 edgeN = delta / d;
                float v2 = Vector2.Dot(s.Vel, edgeN);
                if (v2 < 0f) s.Vel -= edgeN * v2;
                float k2 = Vector2.Dot(s.KnockVel, edgeN);
                if (k2 < 0f) s.KnockVel -= edgeN * k2;
            }
        }

        static bool IsBuildingCollider(Collider2D col)
        {
            if (!col.TryGetComponent(out CityBlockMarker marker))
                marker = col.GetComponentInParent<CityBlockMarker>();
            if (marker != null && marker.Kind == CityBlockKind.Building)
                return true;

            // 停放车辆：与建筑一样挡路 / 绕行（驾驶中碰撞体已关）
            var car = col.GetComponentInParent<CarVehicle>();
            if (car != null && !car.IsOccupied && !col.isTrigger && col.enabled)
                return true;

            return false;
        }

        void SyncAgents()
        {
            GetViewBounds(out var viewMin, out var viewMax, -CullMargin);
            for (int i = 0; i < _active.Count; i++)
            {
                int idx = _active[i];
                ref var s = ref _slots[idx];
                if (!s.Active || s.Agent == null) continue;

                // 爆炸渐黑过程保持可见，不走裁剪/闪白，避免冲掉纯黑
                if (s.Exploding)
                {
                    s.Agent.SetCulled(false);
                    s.Agent.transform.position = new Vector3(s.Pos.x, s.Pos.y, 0f);
                    s.Agent.SetExplosionFade(Mathf.Clamp01(s.ExplodeT / ExplosionDeathDuration));
                    s.Agent.SyncFanBadgeVisible(false);
                    continue;
                }

                bool onScreen = InView(s.Pos, viewMin, viewMax);
                if (!onScreen)
                {
                    // 屏外：关渲染，且不同步 Transform（回屏再写）
                    s.Agent.SetCulled(true);
                    continue;
                }

                s.Agent.SetCulled(false);
                s.Agent.transform.position = new Vector3(s.Pos.x, s.Pos.y, 0f);
                bool flashing = Time.time < s.FlashUntil;
                bool iced = Time.time < s.SlowUntil;
                float fps = GetAnimFps(s.Type, s.State);
                if (s.Agent.AnimSet != null)
                    s.Agent.AnimSet.AnimFps = fps;
                s.Agent.SetIced(iced);
                s.Agent.ApplyVisual(s.State, s.Dir, s.AnimTime, s.Pos.y, flashing, fps);
                // 调试环显示与玩家占位一致的半径，避免「有碰撞环但仍被盖住」的错觉
                s.Agent.SetContactDebug(GetPlayerKeepOut(s.Radius), ShowContactDebug);
                s.Agent.SyncFanBadgeVisible(true);
            }
        }

        static float SpawnClearRadius(float bodyRadius)
        {
            // 博士体积大，用脚底半径测路，避免整圆永远压到路边建筑
            return Mathf.Clamp(bodyRadius * 0.55f, 0.4f, 1.1f);
        }

        /// <summary>优先落在道路上，且不与建筑重叠；外环 [0.55R, R]。</summary>
        bool TryFindSpawnSlot(Vector2 center, float preferRadius, float bodyRadius, out Vector2 pos)
        {
            var roads = CollectRoadPoints(center, preferRadius * 1.6f);
            return TryFindSpawnSlot(center, preferRadius, bodyRadius, roads, out pos);
        }

        bool TryFindSpawnSlot(
            Vector2 center, float preferRadius, float bodyRadius, List<Vector2> roads, out Vector2 pos)
        {
            float minR = preferRadius * 0.55f;
            float maxR = Mathf.Max(minR + 0.5f, preferRadius);
            float clearR = SpawnClearRadius(bodyRadius);
            float hx = SpawnSpacingX * 0.9f;
            float hy = SpawnSpacingY * 0.9f;
            float minR2 = minR * minR;
            float maxR2 = maxR * maxR;

            // 1) 优先：环带内的路点
            if (roads != null && roads.Count > 0)
            {
                for (int attempt = 0; attempt < 40; attempt++)
                {
                    var basePos = roads[Random.Range(0, roads.Count)];
                    float d2 = (basePos - center).sqrMagnitude;
                    if (d2 < minR2 || d2 > maxR2)
                    {
                        // 不在环带：沿路心朝环带拉一把
                        Vector2 dir = basePos - center;
                        if (dir.sqrMagnitude < 0.0001f) dir = Random.insideUnitCircle;
                        dir.Normalize();
                        float r = Random.Range(minR, maxR);
                        basePos = center + dir * r;
                    }
                    var jitter = Random.insideUnitCircle * (attempt < 16 ? 0.8f : 1.6f);
                    pos = basePos + jitter;
                    if (IsOccupiedRect(pos, hx, hy)) continue;
                    if (OverlapsBuilding(pos, clearR)) continue;
                    return true;
                }
            }

            // 2) 无路点：环形采样，仍必须避开建筑
            for (int attempt = 0; attempt < 40; attempt++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float r = Random.Range(minR, maxR);
                pos = center + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                if (IsOccupiedRect(pos, hx, hy)) continue;
                if (OverlapsBuilding(pos, clearR)) continue;
                return true;
            }

            pos = default;
            return false;
        }

        /// <summary>把候选点推出建筑；失败则 false。</summary>
        bool TryResolveSpawnClearOfBuildings(ref Vector2 pos, float bodyRadius)
        {
            float clearR = SpawnClearRadius(bodyRadius);
            if (!OverlapsBuilding(pos, clearR)) return true;

            for (int i = 0; i < 16; i++)
            {
                float ang = i * (Mathf.PI * 0.25f) + Random.Range(0f, 0.2f);
                float dist = 1.2f + i * 0.55f;
                Vector2 cand = pos + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist;
                if (!OverlapsBuilding(cand, clearR))
                {
                    pos = cand;
                    return true;
                }
            }
            return false;
        }

        bool IsOccupied(Vector2 pos, float radius)
        {
            return IsOccupiedRect(pos, radius, radius);
        }

        bool IsOccupiedRect(Vector2 pos, float halfX, float halfY)
        {
            float hx = Mathf.Max(0.2f, halfX);
            float hy = Mathf.Max(0.2f, halfY);
            float queryR = Mathf.Max(hx, hy);
            EnsureHash();
            var near = _hash.QueryRadius(pos, queryR);
            if (_active.Count > 0 && near.Count == 0)
            {
                for (int i = 0; i < _active.Count; i++)
                {
                    ref var s = ref _slots[_active[i]];
                    if (!s.Active) continue;
                    if (Mathf.Abs(s.Pos.x - pos.x) < hx && Mathf.Abs(s.Pos.y - pos.y) < hy)
                        return true;
                }
                return false;
            }
            for (int i = 0; i < near.Count; i++)
            {
                ref var s = ref _slots[near[i]];
                if (!s.Active) continue;
                float mx = hx + s.Radius * 0.35f;
                float my = hy + s.Radius * 0.35f;
                if (Mathf.Abs(s.Pos.x - pos.x) < mx && Mathf.Abs(s.Pos.y - pos.y) < my)
                    return true;
            }
            return false;
        }

        void PushFarthestInViewOutside(Vector2 center, Vector2 viewMin, Vector2 viewMax, int count)
        {
            _scratch.Clear();
            for (int i = 0; i < _active.Count; i++)
            {
                int idx = _active[i];
                ref var s = ref _slots[idx];
                if (s.Active && InView(s.Pos, viewMin, viewMax))
                    _scratch.Add(idx);
            }
            _scratch.Sort((a, b) =>
            {
                float da = (_slots[a].Pos - center).sqrMagnitude;
                float db = (_slots[b].Pos - center).sqrMagnitude;
                return db.CompareTo(da);
            });

            int pushed = 0;
            for (int i = 0; i < _scratch.Count && pushed < count; i++)
            {
                ref var s = ref _slots[_scratch[i]];
                Vector2 away = s.Pos - center;
                if (away.sqrMagnitude < 0.01f) away = Random.insideUnitCircle;
                away.Normalize();
                // 推到视野外一截
                float margin = 2.5f;
                Vector2 target = s.Pos + away * 20f;
                // 贴视野边界外侧
                if (Mathf.Abs(away.x) > Mathf.Abs(away.y))
                    target.x = away.x > 0 ? viewMax.x + margin : viewMin.x - margin;
                else
                    target.y = away.y > 0 ? viewMax.y + margin : viewMin.y - margin;
                s.Pos = target;
                s.State = ZombieState.Idle;
                s.Vel = Vector2.zero;
                if (s.Agent != null)
                    s.Agent.transform.position = new Vector3(s.Pos.x, s.Pos.y, 0f);
                pushed++;
            }
        }

        void GetViewBounds(out Vector2 min, out Vector2 max, float pad)
        {
            if (WorldCamera == null) WorldCamera = Camera.main;
            if (WorldCamera != null && WorldCamera.orthographic)
            {
                float h = WorldCamera.orthographicSize;
                float w = h * WorldCamera.aspect;
                Vector3 c = WorldCamera.transform.position;
                min = new Vector2(c.x - w + pad, c.y - h + pad);
                max = new Vector2(c.x + w - pad, c.y + h - pad);
            }
            else if (Player != null)
            {
                Vector2 c = Player.position;
                min = c - new Vector2(12f, 8f);
                max = c + new Vector2(12f, 8f);
            }
            else
            {
                min = Vector2.zero;
                max = Vector2.one * 10f;
            }
        }

        static bool InView(Vector2 p, Vector2 min, Vector2 max)
        {
            return p.x >= min.x && p.x <= max.x && p.y >= min.y && p.y <= max.y;
        }

        static void ClampToView(ref Vector2 p, Vector2 min, Vector2 max)
        {
            p.x = Mathf.Clamp(p.x, min.x, max.x);
            p.y = Mathf.Clamp(p.y, min.y, max.y);
        }

        static List<Vector2> CollectRoadPoints(Vector3 center, float radius)
        {
            var list = new List<Vector2>(64);
            float r2 = radius * radius;
            var markers = Object.FindObjectsOfType<CityBlockMarker>();
            for (int i = 0; i < markers.Length; i++)
            {
                var m = markers[i];
                if (m == null || m.Kind != CityBlockKind.Road) continue;
                Vector2 p = m.transform.position;
                if ((p - (Vector2)center).sqrMagnitude > r2) continue;
                list.Add(p);
            }
            return list;
        }

        /// <summary>与 Player2D 八向一致。</summary>
        public static int DirIndex(Vector2 v)
        {
            if (v.sqrMagnitude < 0.0001f) return 6;
            float angle = Mathf.Atan2(v.y, v.x);
            int index = Mathf.RoundToInt(angle / (Mathf.PI * 0.25f));
            if (index < 0) index += 8;
            return index & 7;
        }

        /// <summary>运行时确保场景里有 Manager（供外部调用）。</summary>
        public static ZombieManager Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("ZombieManager");
            return go.AddComponent<ZombieManager>();
        }
    }
}
