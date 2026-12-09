using System.Collections.Generic;
using Game.Car;
using Game.Player2D;
using Game.Zombie;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.CityMap
{
    public enum CityMapPlayMode
    {
        [Tooltip("开发默认：随玩家流式随机铺地块")]
        StreamingRandom = 0,
        [Tooltip("正式/定稿：使用固定地图预制体，边界环绕拼接")]
        FixedWrapMap = 1,
    }

    /// <summary>
    /// 2D 地块管理器：流式随机 或 固定环绕地图。
    /// </summary>
    public sealed class CityLotManager : MonoBehaviour
    {
        [Header("引用")]
        public Transform Player;
        public CityLotLayoutLibrary LayoutLibrary;
        public CityBuildingCatalog BuildingCatalog;
        [Tooltip("场景根节点 PlayerStartPos；空则按名字自动找")]
        public Transform PlayerStartPos;
        [Tooltip("场景根节点 CarPos（车辆出生点）；空则按名字自动找。勿与玩家子物体 CarPos 混淆")]
        public Transform CarStartPos;

        [Header("模式")]
        [Tooltip("StreamingRandom=开发随机流式；FixedWrapMap=固定地图环绕")]
        public CityMapPlayMode PlayMode = CityMapPlayMode.StreamingRandom;
        [Tooltip("FixedWrapMap 模式下使用的整图预制体（含 CityFixedMapInfo）")]
        public GameObject FixedMapPrefab;

        [Header("开关")]
        [Tooltip("是否开启城市生成。关闭则不铺地。")]
        public bool EnableCityGeneration = true;
        [Tooltip("若场景没有 Player2D / 正交跟随相机，启动时自动创建")]
        public bool AutoBootstrap2DScene = true;

        [Header("2D 外观")]
        public Color LotPadColor = new Color(0.75f, 0.72f, 0.65f);
        public Color RoadColor = new Color(0.22f, 0.22f, 0.24f);
        [Tooltip("用 CityMap/Buildings·Lots·Roads（或 ScaleRefs）纯色图块预制体")]
        public bool UseScaleRefPrefabs = true;

        [Header("生成")]
        public int WorldSeed = 12345;
        public int InitialRadiusCells = 2;
        public int KeepRadiusCells = 3;
        [Range(0.05f, 0.9f)]
        public float PregenFraction = 1f / 3f;
        public int PregenAheadCells = 2;
        public int UnloadRadiusCells = 6;

        [Header("FixedWrap 可视裁剪 / 环绕")]
        [Tooltip("固定大地图只激活玩家视野附近的地块/马路，避免整图常驻渲染")]
        public bool CullFixedMapByProximity = true;
        [Tooltip("相对相机视野额外保留的边距（世界单位），防露边")]
        public float FixedCullPadding = 28f;
        [Tooltip("玩家移动超过该距离才重算一次裁剪")]
        public float FixedCullMoveThreshold = 4f;
        [Tooltip("接近边界时，对侧衔接条带的额外缓冲（传给 WrapDriver.LeadPadding）")]
        public float WrapLeadPadding = 40f;

        [Header("尺寸权重覆盖（小于 0 则用 Library）")]
        public float OverrideWeight1x1 = -1f;
        public float OverrideWeight2x1 = -1f;
        public float OverrideWeight1x2 = -1f;
        public float OverrideWeight2x2 = -1f;
        public float OverrideWeight3x1 = -1f;
        public float OverrideWeight1x3 = -1f;

        readonly Dictionary<long, CityLotInstance> _cellToLot = new Dictionary<long, CityLotInstance>();
        readonly Dictionary<long, GameObject> _roads = new Dictionary<long, GameObject>();
        readonly List<CityLotInstance> _lots = new List<CityLotInstance>();
        readonly List<CityLotSize> _sizeScratch = new List<CityLotSize>(4);

        Vector3 _lastPlayerPos;
        Transform _lotsRoot;
        Transform _roadsRoot;
        Transform _fixedMapRoot;
        CityMapWrapDriver _wrapDriver;
        readonly List<Transform> _fixedCullTargets = new List<Transform>(256);
        Vector3 _lastFixedCullPos;
        bool _fixedCullReady;

        static long CellKey(int x, int y) => ((long)x << 32) ^ (uint)y;
        static long RoadKey(int x, int y, bool east) => (((long)x << 32) ^ (uint)y) ^ (east ? 1L << 62 : 1L << 61);

        bool IsStreaming => PlayMode == CityMapPlayMode.StreamingRandom;
        bool IsFixedWrap => PlayMode == CityMapPlayMode.FixedWrapMap;

        void Awake()
        {
            if (LayoutLibrary == null) LayoutLibrary = CityLotLayoutLibrary.Load();
            if (BuildingCatalog == null) BuildingCatalog = CityBuildingCatalog.Load();

            if (EnableCityGeneration && IsStreaming)
            {
                _lotsRoot = new GameObject("Lots").transform;
                _lotsRoot.SetParent(transform, false);
                _roadsRoot = new GameObject("Roads").transform;
                _roadsRoot.SetParent(transform, false);
            }
        }

        void Start()
        {
            if (AutoBootstrap2DScene)
                Bootstrap2DRuntime();

            ResolvePlayer();
            if (Player == null) return;

            ResolveStartMarkers();
            bool usedPlayerMarker = TryPlacePlayerAtStartMarker();

            if (EnableCityGeneration && IsFixedWrap)
            {
                BootstrapFixedWrapMap(placePlayerIfNoMarker: !usedPlayerMarker);
            }
            else if (EnableCityGeneration && IsStreaming)
            {
                if (!usedPlayerMarker)
                    PlacePlayerOnOpenRoad();
                BootstrapAroundPlayer();
            }

            // 子弹参数管理器（速度/伤害/受击特效）
            PlayerBulletManager.Ensure();

            // 城市就绪后挂上海量僵尸管理器（开局散落马路）
            var zombieMgr = ZombieManager.Ensure();
            if (zombieMgr.Player == null)
                zombieMgr.Player = Player;
            if (zombieMgr.WorldCamera == null)
                zombieMgr.WorldCamera = Camera.main;
            _lastPlayerPos = Player.position;

            // 车辆：优先场景 CarPos；否则玩家附近
            if (Player != null)
            {
                if (Player.GetComponent<Player2DVehicle>() == null)
                    Player.gameObject.AddComponent<Player2DVehicle>();
                SpawnCarAtStart();
            }

            // 出生点定好后再把相机瞬移过去，避免开局平滑飞入
            SnapCameraToPlayer();
        }

        void SnapCameraToPlayer()
        {
            if (Player == null) return;
            var cam = Camera.main;
            if (cam == null) return;
            var follow = cam.GetComponent<Camera2DFollow>();
            if (follow != null)
            {
                follow.Target = Player;
                follow.SnapToTarget();
            }
            else
            {
                cam.transform.position = new Vector3(Player.position.x, Player.position.y, -10f);
            }
        }

        void ResolveStartMarkers()
        {
            if (PlayerStartPos == null)
                PlayerStartPos = FindSceneRootNamed("PlayerStartPos");
            if (CarStartPos == null)
                CarStartPos = FindSceneRootNamed("CarPos");
        }

        /// <summary>只找场景根物体，避免命中玩家子节点 CarPos。</summary>
        static Transform FindSceneRootNamed(string objectName)
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()) return null;
            var roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null && roots[i].name == objectName)
                    return roots[i].transform;
            }
            return null;
        }

        bool TryPlacePlayerAtStartMarker()
        {
            if (Player == null || PlayerStartPos == null) return false;
            ApplyTransformPose(Player, PlayerStartPos);
            return true;
        }

        void SpawnCarAtStart()
        {
            if (CarStartPos != null)
                CarSpawner.SpawnAt(CarStartPos.position);
            else if (Player != null)
                CarSpawner.SpawnNear(Player.position);
        }

        static void ApplyTransformPose(Transform target, Transform marker)
        {
            if (target == null || marker == null) return;
            var p = marker.position;
            p.z = 0f;
            var rb = target.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.velocity = Vector2.zero;
                rb.angularVelocity = 0f;
                rb.position = p;
            }
            target.position = p;
            // 2D 顶视：只同步 Z 旋转
            target.rotation = Quaternion.Euler(0f, 0f, marker.eulerAngles.z);
        }

        /// <summary>把玩家放到当前格子东北侧马路中央，避免出生在建筑碰撞里。</summary>
        void PlacePlayerOnOpenRoad()
        {
            if (Player == null) return;

            var cell = CityMapMetrics.WorldToCell(Player.position);
            // 优先用 (0,0) 地块的东侧马路；没有则用路口估算位置
            float road = CityMapMetrics.RoadWidth;
            var origin = CityMapMetrics.CellOrigin(0, 0);
            var lotSize = CityMapMetrics.LotWorldSize(1, 1);
            var spawn = new Vector3(
                origin.x + lotSize.x + road * 0.5f,
                origin.y + lotSize.y * 0.5f,
                0f);

            // 若 (0,0) 是多格地块，改用地块实际东侧马路
            if (_cellToLot.TryGetValue(CellKey(0, 0), out var lot) && lot != null)
            {
                var o = CityMapMetrics.CellOrigin(lot.GridX, lot.GridZ);
                var s = CityMapMetrics.LotWorldSize(lot.CellsX, lot.CellsZ);
                spawn = new Vector3(o.x + s.x + road * 0.5f, o.y + s.y * 0.5f, 0f);
            }
            else if (_cellToLot.TryGetValue(CellKey(cell.x, cell.y), out lot) && lot != null)
            {
                var o = CityMapMetrics.CellOrigin(lot.GridX, lot.GridZ);
                var s = CityMapMetrics.LotWorldSize(lot.CellsX, lot.CellsZ);
                spawn = new Vector3(o.x + s.x + road * 0.5f, o.y + s.y * 0.5f, 0f);
            }

            var rb = Player.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.velocity = Vector2.zero;
                rb.position = spawn;
            }
            Player.position = spawn;
        }

        void Bootstrap2DRuntime()
        {
            // 禁用旧 3D 辅助
            DisableByName("TopDownCameraController");
            DisableByName("OcclusionLeanManager");
            DisableByName("ShooterUI");
            DisableByNameContains("DaiFu");
            DisableByNameContains("WorkMan");
            DisableByNameContains("Swat");

            var player2d = Object.FindObjectOfType<Player2DController>();
            if (player2d == null)
            {
                var go = Player2DFactory.Create(Vector3.zero, 1.4f);
                player2d = go.GetComponent<Player2DController>();
            }

            Player = player2d.transform;

            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                cam = camGo.AddComponent<Camera>();
                cam.tag = "MainCamera";
                camGo.AddComponent<AudioListener>();
            }

            cam.orthographic = true;
            cam.orthographicSize = 18f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            cam.useOcclusionCulling = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.13f, 0.15f);
            cam.transform.rotation = Quaternion.identity;
            cam.transform.position = new Vector3(Player.position.x, Player.position.y, -10f);

            var brain = cam.GetComponent("CinemachineBrain") as Behaviour;
            if (brain != null) brain.enabled = false;

            var follow = cam.GetComponent<Camera2DFollow>();
            if (follow == null) follow = cam.gameObject.AddComponent<Camera2DFollow>();
            follow.Target = Player;
            follow.OrthographicSize = 18f;
            follow.CameraZ = -10f;
        }

        static void DisableByName(string name)
        {
            var go = GameObject.Find(name);
            if (go != null) go.SetActive(false);
        }

        static void DisableByNameContains(string part)
        {
            var all = Object.FindObjectsOfType<Transform>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].parent == null
                    && all[i].name.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    all[i].gameObject.SetActive(false);
            }
        }

        void Update()
        {
            if (!EnableCityGeneration) return;

            ResolvePlayer();
            if (Player == null) return;

            if (IsFixedWrap)
            {
                UpdateFixedMapCulling(force: false);
                _lastPlayerPos = Player.position;
                return;
            }

            if (!IsStreaming) return;

            var pos = Player.position;
            var delta = pos - _lastPlayerPos;
            UpdateStreaming(pos, delta);
            _lastPlayerPos = pos;
        }

        void BootstrapFixedWrapMap(bool placePlayerIfNoMarker)
        {
            if (FixedMapPrefab == null)
            {
                Debug.LogWarning("[CityMap] FixedWrapMap 模式但未指定 FixedMapPrefab，回退 StreamingRandom。", this);
                PlayMode = CityMapPlayMode.StreamingRandom;
                if (_lotsRoot == null)
                {
                    _lotsRoot = new GameObject("Lots").transform;
                    _lotsRoot.SetParent(transform, false);
                    _roadsRoot = new GameObject("Roads").transform;
                    _roadsRoot.SetParent(transform, false);
                }
                if (placePlayerIfNoMarker)
                    PlacePlayerOnOpenRoad();
                BootstrapAroundPlayer();
                return;
            }

            var go = Instantiate(FixedMapPrefab, transform);
            go.name = FixedMapPrefab.name;
            _fixedMapRoot = go.transform;

            var info = go.GetComponent<CityFixedMapInfo>();
            if (info == null) info = go.GetComponentInChildren<CityFixedMapInfo>();

            _wrapDriver = go.GetComponent<CityMapWrapDriver>();
            if (_wrapDriver == null) _wrapDriver = go.AddComponent<CityMapWrapDriver>();
            _wrapDriver.Configure(Player, _fixedMapRoot, info);
            _wrapDriver.LeadPadding = Mathf.Max(FixedCullPadding, WrapLeadPadding);
            _wrapDriver.OnWrapped = () =>
            {
                // 硬环绕后刷新裁剪，并重绑衔接目标本地坐标
                CacheFixedCullTargets();
                UpdateFixedMapCulling(force: true);
            };

            // 未指定 PlayerStartPos 时，落到地图中心附近马路
            if (placePlayerIfNoMarker && info != null)
            {
                var spawn = _fixedMapRoot.TransformPoint(new Vector3(
                    info.LocalOrigin.x + info.MapSize.x * 0.5f,
                    info.LocalOrigin.y + CityMapMetrics.RoadWidth * 0.5f,
                    0f));
                var rb = Player.GetComponent<Rigidbody2D>();
                if (rb != null)
                {
                    rb.velocity = Vector2.zero;
                    rb.position = spawn;
                }
                Player.position = spawn;
            }

            CacheFixedCullTargets();
            UpdateFixedMapCulling(force: true);
        }

        void CacheFixedCullTargets()
        {
            _fixedCullTargets.Clear();
            _fixedCullReady = false;
            if (_fixedMapRoot == null) return;

            // Lots / Roads 下的直接子物体（每个地块、每段马路）
            for (int c = 0; c < _fixedMapRoot.childCount; c++)
            {
                var group = _fixedMapRoot.GetChild(c);
                if (group == null) continue;
                string n = group.name;
                bool isGroup = n.Equals("Lots", System.StringComparison.OrdinalIgnoreCase)
                               || n.Equals("Roads", System.StringComparison.OrdinalIgnoreCase);
                if (!isGroup) continue;
                for (int i = 0; i < group.childCount; i++)
                {
                    var child = group.GetChild(i);
                    if (child != null) _fixedCullTargets.Add(child);
                }
            }

            // 兼容：地块不在 Lots 分组下、直接挂 CityLotInstance
            if (_fixedCullTargets.Count == 0)
            {
                var lots = _fixedMapRoot.GetComponentsInChildren<CityLotInstance>(true);
                for (int i = 0; i < lots.Length; i++)
                {
                    if (lots[i] != null) _fixedCullTargets.Add(lots[i].transform);
                }
            }

            _fixedCullReady = _fixedCullTargets.Count > 0;
            if (_wrapDriver != null)
                _wrapDriver.SetSeamTargets(_fixedCullTargets);
        }

        void UpdateFixedMapCulling(bool force = false)
        {
            if (!CullFixedMapByProximity || !IsFixedWrap || !_fixedCullReady) return;
            if (Player == null) return;

            Vector3 pos = Player.position;
            if (!force && (pos - _lastFixedCullPos).sqrMagnitude < FixedCullMoveThreshold * FixedCullMoveThreshold)
                return;
            _lastFixedCullPos = pos;

            GetViewRect(pos, out float minX, out float maxX, out float minY, out float maxY);

            // 环形：接近边界时对侧地块按 ±MapSize 别名也算可见（衔接偏移前就能点亮）
            float mapW = 0f, mapH = 0f;
            bool wrapCull = _wrapDriver != null;
            if (wrapCull)
            {
                mapW = _wrapDriver.MapSize.x;
                mapH = _wrapDriver.MapSize.y;
                if (mapW < 1f || mapH < 1f) wrapCull = false;
            }

            for (int i = 0; i < _fixedCullTargets.Count; i++)
            {
                var t = _fixedCullTargets[i];
                if (t == null) continue;

                float half = CityMapMetrics.UnitMeters * 1.6f;
                var lot = t.GetComponent<CityLotInstance>();
                if (lot != null)
                {
                    var size = CityMapMetrics.LotWorldSize(Mathf.Max(1, lot.CellsX), Mathf.Max(1, lot.CellsZ));
                    half = Mathf.Max(size.x, size.y) * 0.5f + CityMapMetrics.RoadWidth;
                }

                Vector3 p = t.position;
                bool visible = IntersectsView(p, half, minX, maxX, minY, maxY);
                if (!visible && wrapCull)
                {
                    for (int ox = -1; ox <= 1 && !visible; ox++)
                    for (int oy = -1; oy <= 1; oy++)
                    {
                        if (ox == 0 && oy == 0) continue;
                        var alias = p + new Vector3(ox * mapW, oy * mapH, 0f);
                        if (IntersectsView(alias, half, minX, maxX, minY, maxY))
                        {
                            visible = true;
                            break;
                        }
                    }
                }

                if (t.gameObject.activeSelf != visible)
                    t.gameObject.SetActive(visible);
            }
        }

        static bool IntersectsView(Vector3 p, float half, float minX, float maxX, float minY, float maxY)
        {
            return p.x + half >= minX && p.x - half <= maxX
                   && p.y + half >= minY && p.y - half <= maxY;
        }

        void GetViewRect(Vector3 center, out float minX, out float maxX, out float minY, out float maxY)
        {
            float pad = Mathf.Max(0f, FixedCullPadding);
            float halfH = 20f;
            float halfW = 36f;
            var cam = Camera.main;
            if (cam != null && cam.orthographic)
            {
                halfH = cam.orthographicSize;
                halfW = halfH * cam.aspect;
            }
            minX = center.x - halfW - pad;
            maxX = center.x + halfW + pad;
            minY = center.y - halfH - pad;
            maxY = center.y + halfH + pad;
        }

        void ResolvePlayer()
        {
            if (Player != null) return;
            var tagged = GameObject.FindGameObjectWithTag("Player");
            if (tagged != null) Player = tagged.transform;
        }

        void BootstrapAroundPlayer()
        {
            var cell = CityMapMetrics.WorldToCell(Player.position);
            EnsureRectFilled(cell.x - InitialRadiusCells, cell.x + InitialRadiusCells,
                cell.y - InitialRadiusCells, cell.y + InitialRadiusCells);
        }

        void UpdateStreaming(Vector3 pos, Vector3 delta)
        {
            var cell = CityMapMetrics.WorldToCell(pos);

            EnsureRectFilled(cell.x - KeepRadiusCells, cell.x + KeepRadiusCells,
                cell.y - KeepRadiusCells, cell.y + KeepRadiusCells);

            var lot = FindLotAtWorld(pos);
            if (lot != null)
            {
                var local = CityMapMetrics.LotLocal01(pos, lot.GridX, lot.GridZ, lot.CellsX, lot.CellsZ);
                int ahead = PregenAheadCells;

                if (delta.x > 0.01f && local.x >= PregenFraction)
                {
                    int start = lot.GridX + lot.CellsX;
                    EnsureRectFilled(start, start + ahead, lot.GridZ - 1, lot.GridZ + lot.CellsZ);
                }
                else if (delta.x < -0.01f && local.x <= 1f - PregenFraction)
                {
                    int end = lot.GridX - 1;
                    EnsureRectFilled(end - ahead, end, lot.GridZ - 1, lot.GridZ + lot.CellsZ);
                }

                if (delta.y > 0.01f && local.y >= PregenFraction)
                {
                    int start = lot.GridZ + lot.CellsZ;
                    EnsureRectFilled(lot.GridX - 1, lot.GridX + lot.CellsX, start, start + ahead);
                }
                else if (delta.y < -0.01f && local.y <= 1f - PregenFraction)
                {
                    int end = lot.GridZ - 1;
                    EnsureRectFilled(lot.GridX - 1, lot.GridX + lot.CellsX, end - ahead, end);
                }
            }
            else
            {
                if (Mathf.Abs(delta.x) > Mathf.Abs(delta.y))
                {
                    int dir = delta.x >= 0f ? 1 : -1;
                    EnsureRectFilled(cell.x + dir, cell.x + dir * (1 + PregenAheadCells), cell.y - 1, cell.y + 1);
                }
                else if (Mathf.Abs(delta.y) > 0.01f)
                {
                    int dir = delta.y >= 0f ? 1 : -1;
                    EnsureRectFilled(cell.x - 1, cell.x + 1, cell.y + dir, cell.y + dir * (1 + PregenAheadCells));
                }
            }

            UnloadFarLots(cell);
        }

        CityLotInstance FindLotAtWorld(Vector3 world)
        {
            var cell = CityMapMetrics.WorldToCell(world);
            if (_cellToLot.TryGetValue(CellKey(cell.x, cell.y), out var lot) && lot != null)
                return lot;

            for (int i = 0; i < _lots.Count; i++)
            {
                if (_lots[i] != null && _lots[i].ContainsWorldPoint(world))
                    return _lots[i];
            }
            return null;
        }

        void EnsureRectFilled(int minX, int maxX, int minY, int maxY)
        {
            if (minX > maxX) { int t = minX; minX = maxX; maxX = t; }
            if (minY > maxY) { int t = minY; minY = maxY; maxY = t; }

            for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                if (_cellToLot.ContainsKey(CellKey(x, y))) continue;
                TryPlaceLotAt(x, y);
            }
        }

        bool TryPlaceLotAt(int gx, int gy)
        {
            if (_cellToLot.ContainsKey(CellKey(gx, gy))) return false;

            var rng = RngForCell(gx, gy);
            BuildSizeCandidates(rng);

            for (int i = 0; i < _sizeScratch.Count; i++)
            {
                var size = _sizeScratch[i];
                var cells = CityMapMetrics.LotCells(size);
                if (!CanPlace(gx, gy, cells.x, cells.y)) continue;
                SpawnLot(gx, gy, cells.x, cells.y, size, rng);
                return true;
            }

            if (CanPlace(gx, gy, 1, 1))
            {
                SpawnLot(gx, gy, 1, 1, CityLotSize.Lot1x1, rng);
                return true;
            }
            return false;
        }

        void BuildSizeCandidates(System.Random rng)
        {
            _sizeScratch.Clear();
            var scored = new List<(CityLotSize size, float score)>(6);
            scored.Add((CityLotSize.Lot3x1, SizeWeight(CityLotSize.Lot3x1) * (0.25f + (float)rng.NextDouble())));
            scored.Add((CityLotSize.Lot1x3, SizeWeight(CityLotSize.Lot1x3) * (0.25f + (float)rng.NextDouble())));
            scored.Add((CityLotSize.Lot2x2, SizeWeight(CityLotSize.Lot2x2) * (0.25f + (float)rng.NextDouble())));
            scored.Add((CityLotSize.Lot2x1, SizeWeight(CityLotSize.Lot2x1) * (0.25f + (float)rng.NextDouble())));
            scored.Add((CityLotSize.Lot1x2, SizeWeight(CityLotSize.Lot1x2) * (0.25f + (float)rng.NextDouble())));
            scored.Add((CityLotSize.Lot1x1, SizeWeight(CityLotSize.Lot1x1) * (0.25f + (float)rng.NextDouble())));
            scored.Sort((a, b) => b.score.CompareTo(a.score));
            for (int i = 0; i < scored.Count; i++)
                _sizeScratch.Add(scored[i].size);
        }

        float SizeWeight(CityLotSize size)
        {
            float o = -1f;
            switch (size)
            {
                case CityLotSize.Lot1x1: o = OverrideWeight1x1; break;
                case CityLotSize.Lot2x1: o = OverrideWeight2x1; break;
                case CityLotSize.Lot1x2: o = OverrideWeight1x2; break;
                case CityLotSize.Lot2x2: o = OverrideWeight2x2; break;
                case CityLotSize.Lot3x1: o = OverrideWeight3x1; break;
                case CityLotSize.Lot1x3: o = OverrideWeight1x3; break;
            }
            if (o >= 0f) return o;
            return LayoutLibrary != null ? LayoutLibrary.GetSizeWeight(size) : 1f;
        }

        bool CanPlace(int gx, int gy, int w, int h)
        {
            for (int y = gy; y < gy + h; y++)
            for (int x = gx; x < gx + w; x++)
            {
                if (_cellToLot.ContainsKey(CellKey(x, y))) return false;
            }
            return true;
        }

        void SpawnLot(int gx, int gy, int w, int h, CityLotSize size, System.Random rng)
        {
            var center = CityMapMetrics.LotCenter(gx, gy, w, h);
            var root = BuildScaleRefLot(size, center, rng);
            root.name = $"Lot_{size}_{gx}_{gy}";
            root.transform.position = center;

            var inst = root.GetComponent<CityLotInstance>();
            if (inst == null) inst = root.AddComponent<CityLotInstance>();
            inst.LotSize = size;
            inst.GridX = gx;
            inst.GridZ = gy;
            inst.CellsX = w;
            inst.CellsZ = h;

            var filler = root.GetComponent<CityLotFiller>();
            if (filler != null)
            {
                filler.Catalog = BuildingCatalog;
                filler.Seed = Hash(WorldSeed, gx, gy, 11);
                filler.FillOnAwake = false;
                filler.UseScaleRefPrefabs = UseScaleRefPrefabs;
                // Building_1x3_2 仅正方形地图中心放一座，流式生成不复制
                filler.ExcludeTypeIds = new[] { "Building_1x3_2" };
                filler.Fill();
            }

            for (int y = gy; y < gy + h; y++)
            for (int x = gx; x < gx + w; x++)
                _cellToLot[CellKey(x, y)] = inst;

            _lots.Add(inst);
            SpawnOwnedRoads(inst);
            SpawnMissingPerimeterRoads(inst);
        }

        GameObject BuildScaleRefLot(CityLotSize size, Vector3 center, System.Random rng)
        {
            var go = new GameObject("ScaleRefLot");
            go.transform.SetParent(_lotsRoot, false);
            go.transform.position = center;

            var cells = CityMapMetrics.LotCells(size);
            var padSize = CityMapMetrics.LotWorldSize(cells.x, cells.y);
            GameObject pad = null;

            if (UseScaleRefPrefabs)
            {
                pad = CityMapTiles.InstantiateVisual(
                    CityMapTiles.GetLot(size),
                    go.transform, Vector3.zero, false,
                    padSize, LotPadColor,
                    CityMapSorting.LayerGround, CityMapSorting.OrderLotPad,
                    enableCollider: false);
            }

            if (pad == null)
            {
                pad = CityMapSpriteUtil.CreateSpriteQuad(
                    go.transform, "LotPad", padSize, LotPadColor, Vector3.zero,
                    CityMapSorting.LayerGround, CityMapSorting.OrderLotPad,
                    worldSpace: false, addCollider: false);
            }
            else
            {
                pad.name = "LotPad";
            }

            var padMarker = pad.GetComponent<CityBlockMarker>();
            if (padMarker == null) padMarker = pad.AddComponent<CityBlockMarker>();
            padMarker.Kind = CityBlockKind.LotPad;
            padMarker.LotSize = size;

            AddProceduralSlots(go.transform, size, rng);

            var filler = go.AddComponent<CityLotFiller>();
            filler.Catalog = BuildingCatalog;
            filler.FillOnAwake = false;
            filler.UseScaleRefPrefabs = UseScaleRefPrefabs;
            filler.ExcludeTypeIds = new[] { "Building_1x3_2" };
            return go;
        }

        void AddProceduralSlots(Transform root, CityLotSize size, System.Random rng)
        {
            float u = CityMapMetrics.UnitMeters;

            switch (size)
            {
                case CityLotSize.Lot1x1:
                    AddSlot(root, "Slot_0", CityBuildingFootprint.B1x1, false,
                        CityMapMetrics.BuildingSize(CityBuildingFootprint.B1x1), Vector3.zero);
                    break;

                case CityLotSize.Lot2x1:
                    if (rng.NextDouble() < 0.5)
                    {
                        var b = CityMapMetrics.TwinBuildingSizeOn2x1();
                        AddSlot(root, "Slot_L", CityBuildingFootprint.B1x1, false, b, new Vector3(-u * 0.5f, 0f, 0f));
                        AddSlot(root, "Slot_R", CityBuildingFootprint.B1x1, false, b, new Vector3(u * 0.5f, 0f, 0f));
                    }
                    else
                    {
                        AddSlot(root, "Slot_0", CityBuildingFootprint.B2x1, false,
                            CityMapMetrics.BuildingSize(CityBuildingFootprint.B2x1), Vector3.zero);
                    }
                    break;

                case CityLotSize.Lot1x2:
                    if (rng.NextDouble() < 0.5)
                    {
                        var b = CityMapMetrics.TwinBuildingSizeOn1x2();
                        AddSlot(root, "Slot_S", CityBuildingFootprint.B1x1, false, b, new Vector3(0f, -u * 0.5f, 0f));
                        AddSlot(root, "Slot_N", CityBuildingFootprint.B1x1, false, b, new Vector3(0f, u * 0.5f, 0f));
                    }
                    else
                    {
                        AddSlot(root, "Slot_0", CityBuildingFootprint.B1x2, false,
                            CityMapMetrics.BuildingSize(CityBuildingFootprint.B1x2), Vector3.zero);
                    }
                    break;

                case CityLotSize.Lot3x1:
                    if (rng.NextDouble() < 0.7)
                    {
                        AddSlot(root, "Slot_0", CityBuildingFootprint.B3x1, false,
                            CityMapMetrics.BuildingSize(CityBuildingFootprint.B3x1), Vector3.zero);
                    }
                    else
                    {
                        var b = CityMapMetrics.BuildingSize(CityBuildingFootprint.B1x1);
                        AddSlot(root, "Slot_L", CityBuildingFootprint.B1x1, false, b, new Vector3(-u, 0f, 0f));
                        AddSlot(root, "Slot_M", CityBuildingFootprint.B1x1, false, b, Vector3.zero);
                        AddSlot(root, "Slot_R", CityBuildingFootprint.B1x1, false, b, new Vector3(u, 0f, 0f));
                    }
                    break;

                case CityLotSize.Lot1x3:
                    if (rng.NextDouble() < 0.7)
                    {
                        AddSlot(root, "Slot_0", CityBuildingFootprint.B1x3, false,
                            CityMapMetrics.BuildingSize(CityBuildingFootprint.B1x3), Vector3.zero);
                    }
                    else
                    {
                        var b = CityMapMetrics.BuildingSize(CityBuildingFootprint.B1x1);
                        AddSlot(root, "Slot_S", CityBuildingFootprint.B1x1, false, b, new Vector3(0f, -u, 0f));
                        AddSlot(root, "Slot_M", CityBuildingFootprint.B1x1, false, b, Vector3.zero);
                        AddSlot(root, "Slot_N", CityBuildingFootprint.B1x1, false, b, new Vector3(0f, u, 0f));
                    }
                    break;

                case CityLotSize.Lot2x2:
                default:
                    Add2x2Slots(root, rng);
                    break;
            }
        }

        void Add2x2Slots(Transform root, System.Random rng)
        {
            float u = CityMapMetrics.UnitMeters;
            float gap = CityMapMetrics.CorridorWidth;
            int mode = rng.Next(0, 5);
            Vector3[] centers =
            {
                new Vector3(-u * 0.5f, -u * 0.5f, 0f),
                new Vector3(u * 0.5f, -u * 0.5f, 0f),
                new Vector3(-u * 0.5f, u * 0.5f, 0f),
                new Vector3(u * 0.5f, u * 0.5f, 0f),
            };
            var cell = new Vector2(u - gap, u - gap);

            switch (mode)
            {
                case 0: // four 1x1
                    for (int i = 0; i < 4; i++)
                        AddSlot(root, "Slot_" + i, CityBuildingFootprint.B1x1, false, cell, centers[i]);
                    break;
                case 1: // three + facility
                    for (int i = 0; i < 4; i++)
                        AddSlot(root, i == 3 ? "FacilitySlot" : "Slot_" + i,
                            CityBuildingFootprint.B1x1, i == 3, cell, centers[i]);
                    break;
                case 2: // two 2x1
                    AddSlot(root, "Slot_S", CityBuildingFootprint.B2x1, false,
                        CityMapMetrics.BuildingSize(CityBuildingFootprint.B2x1), new Vector3(0f, -u * 0.5f, 0f));
                    AddSlot(root, "Slot_N", CityBuildingFootprint.B2x1, false,
                        CityMapMetrics.BuildingSize(CityBuildingFootprint.B2x1), new Vector3(0f, u * 0.5f, 0f));
                    break;
                case 3: // two 1x2
                    AddSlot(root, "Slot_W", CityBuildingFootprint.B1x2, false,
                        CityMapMetrics.BuildingSize(CityBuildingFootprint.B1x2), new Vector3(-u * 0.5f, 0f, 0f));
                    AddSlot(root, "Slot_E", CityBuildingFootprint.B1x2, false,
                        CityMapMetrics.BuildingSize(CityBuildingFootprint.B1x2), new Vector3(u * 0.5f, 0f, 0f));
                    break;
                default: // one large
                    AddSlot(root, "Slot_0", CityBuildingFootprint.B2x2, false,
                        CityMapMetrics.BuildingSize(CityBuildingFootprint.B2x2), Vector3.zero);
                    break;
            }
        }

        void AddSlot(Transform root, string name, CityBuildingFootprint footprint, bool facility, Vector2 slotSize, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = localPos;
            var slot = go.AddComponent<CityBuildingSlot>();
            slot.RequiredFootprint = footprint;
            slot.IsOpenFacility = facility;
            slot.SlotSize = slotSize;
        }

        void SpawnOwnedRoads(CityLotInstance lot)
        {
            float road = CityMapMetrics.RoadWidth;
            var lotSize = CityMapMetrics.LotWorldSize(lot.CellsX, lot.CellsZ);
            var origin = CityMapMetrics.CellOrigin(lot.GridX, lot.GridZ);

            // East
            {
                long key = RoadKey(lot.GridX + lot.CellsX, lot.GridZ, true) ^ (1L << 60);
                if (!_roads.ContainsKey(key))
                {
                    float x = origin.x + lotSize.x + road * 0.5f;
                    float y = origin.y + lotSize.y * 0.5f;
                    _roads[key] = CreateRoad($"Road_E_{lot.GridX}_{lot.GridZ}",
                        new Vector2(road, lotSize.y), new Vector3(x, y, 0f));
                }
            }

            // North
            {
                long key = RoadKey(lot.GridX, lot.GridZ + lot.CellsZ, false) ^ (1L << 59);
                if (!_roads.ContainsKey(key))
                {
                    float x = origin.x + lotSize.x * 0.5f;
                    float y = origin.y + lotSize.y + road * 0.5f;
                    _roads[key] = CreateRoad($"Road_N_{lot.GridX}_{lot.GridZ}",
                        new Vector2(lotSize.x, road), new Vector3(x, y, 0f));
                }
            }

            // NE corner
            {
                long key = RoadKey(lot.GridX + lot.CellsX, lot.GridZ + lot.CellsZ, true) ^ (1L << 58);
                if (!_roads.ContainsKey(key))
                {
                    float x = origin.x + lotSize.x + road * 0.5f;
                    float y = origin.y + lotSize.y + road * 0.5f;
                    _roads[key] = CreateRoad($"Road_NE_{lot.GridX}_{lot.GridZ}",
                        new Vector2(road, road), new Vector3(x, y, 0f));
                }
            }
        }

        void SpawnMissingPerimeterRoads(CityLotInstance lot)
        {
            float road = CityMapMetrics.RoadWidth;
            var lotSize = CityMapMetrics.LotWorldSize(lot.CellsX, lot.CellsZ);
            var origin = CityMapMetrics.CellOrigin(lot.GridX, lot.GridZ);

            bool hasWest = false;
            for (int y = lot.GridZ; y < lot.GridZ + lot.CellsZ; y++)
            {
                if (_cellToLot.ContainsKey(CellKey(lot.GridX - 1, y))) { hasWest = true; break; }
            }
            if (!hasWest)
            {
                long key = RoadKey(lot.GridX, lot.GridZ, false) ^ (1L << 57);
                if (!_roads.ContainsKey(key))
                {
                    float x = origin.x - road * 0.5f;
                    float y = origin.y + lotSize.y * 0.5f;
                    _roads[key] = CreateRoad($"Road_W_{lot.GridX}_{lot.GridZ}",
                        new Vector2(road, lotSize.y), new Vector3(x, y, 0f));
                }
            }

            bool hasSouth = false;
            for (int x = lot.GridX; x < lot.GridX + lot.CellsX; x++)
            {
                if (_cellToLot.ContainsKey(CellKey(x, lot.GridZ - 1))) { hasSouth = true; break; }
            }
            if (!hasSouth)
            {
                long key = RoadKey(lot.GridX, lot.GridZ, true) ^ (1L << 56);
                if (!_roads.ContainsKey(key))
                {
                    float x = origin.x + lotSize.x * 0.5f;
                    float y = origin.y - road * 0.5f;
                    _roads[key] = CreateRoad($"Road_S_{lot.GridX}_{lot.GridZ}",
                        new Vector2(lotSize.x, road), new Vector3(x, y, 0f));
                }
            }
        }

        GameObject CreateRoad(string name, Vector2 size, Vector3 worldPos)
        {
            var axis = CityRoadBuilder.AxisFromSize(size);
            var rng = new System.Random(Hash(
                WorldSeed,
                Mathf.RoundToInt(worldPos.x * 10f),
                Mathf.RoundToInt(worldPos.y * 10f),
                19));
            var go = CityRoadBuilder.Build(
                _roadsRoot, name, worldPos, size, axis, rng,
                solidColorFallback: UseScaleRefPrefabs, fallbackColor: RoadColor);
            if (go == null)
            {
                go = CityMapSpriteUtil.CreateSpriteQuad(
                    _roadsRoot, name, size, RoadColor, worldPos,
                    CityMapSorting.LayerRoad, CityMapSorting.OrderRoad,
                    worldSpace: true, addCollider: false);
                var marker = go.GetComponent<CityBlockMarker>();
                if (marker == null) marker = go.AddComponent<CityBlockMarker>();
                marker.Kind = CityBlockKind.Road;
            }
            go.name = name;
            return go;
        }

        void UnloadFarLots(Vector2Int playerCell)
        {
            for (int i = _lots.Count - 1; i >= 0; i--)
            {
                var lot = _lots[i];
                if (lot == null)
                {
                    _lots.RemoveAt(i);
                    continue;
                }

                int cx = lot.GridX + lot.CellsX / 2;
                int cy = lot.GridZ + lot.CellsZ / 2;
                if (Mathf.Abs(cx - playerCell.x) <= UnloadRadiusCells
                    && Mathf.Abs(cy - playerCell.y) <= UnloadRadiusCells)
                    continue;

                for (int y = lot.GridZ; y < lot.GridZ + lot.CellsZ; y++)
                for (int x = lot.GridX; x < lot.GridX + lot.CellsX; x++)
                    _cellToLot.Remove(CellKey(x, y));

                _lots.RemoveAt(i);
                Destroy(lot.gameObject);
            }
        }

        System.Random RngForCell(int gx, int gy) => new System.Random(Hash(WorldSeed, gx, gy, 7));

        static int Hash(int a, int b, int c, int d)
        {
            unchecked
            {
                int h = 17;
                h = h * 31 + a;
                h = h * 31 + b;
                h = h * 31 + c;
                h = h * 31 + d;
                return h;
            }
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            if (Player == null) return;
            var cell = CityMapMetrics.WorldToCell(Player.position);
            Gizmos.color = Color.cyan;
            var origin = CityMapMetrics.CellOrigin(cell.x, cell.y);
            Gizmos.DrawWireCube(origin + new Vector3(CityMapMetrics.UnitMeters, CityMapMetrics.UnitMeters, 0f) * 0.5f,
                new Vector3(CityMapMetrics.UnitMeters, CityMapMetrics.UnitMeters, 0.1f));
        }
#endif
    }
}
