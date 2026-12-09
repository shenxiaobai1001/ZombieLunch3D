#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.CityMap.Editor
{
    /// <summary>
    /// 空场景一键生成可调尺寸的随机正方形地图，可存成预制体供 FixedWrapMap 使用。
    /// </summary>
    public sealed class CitySquareMapGenerator : EditorWindow
    {
        const string TileRoot = "Assets/Game/Resources_moved/Prefabs/Game/CityMap";
        const string GeneratedDir = TileRoot + "/GeneratedMaps";

        float _mapSize = 1000f;
        int _seed;
        bool _randomSeed = true;
        bool _solidColorMode;
        Color _lotColor = new Color(0.75f, 0.72f, 0.65f);
        Color _roadColor = new Color(0.22f, 0.22f, 0.24f);
        string _prefabName = "CityMap_Fixed";
        Vector2 _scroll;

        GameObject _previewRoot;

        [MenuItem("Game/City Map/Square Map Generator")]
        public static void Open()
        {
            var w = GetWindow<CitySquareMapGenerator>("Square Map");
            w.minSize = new Vector2(360, 420);
        }

        void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.LabelField("程序化正方形地图", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "默认美术来源：\n" +
                "• Lots/（Lot1×1_1 等，含变体后缀）\n" +
                "• 马路：代码拼 Assets/Model/Sprites/Build/road（centerLine / zebra / road1~3）\n" +
                "• Buildings/B1x1…（生成时自动刷新 Catalog）\n\n" +
                "地图正中固定唯一 Lot1x3 + Building_1x3_2；随机铺装含 Lot1x3/Lot3x1。\n\n" +
                "勾选「纯色模式」才会用 ScaleRefs / 染色占位。\n\n" +
                "生成后：存为预制体 → 赋给 CityLotManager (FixedWrap) → Play",
                MessageType.Info);

            _mapSize = EditorGUILayout.FloatField("地图边长 (米)", _mapSize);
            _mapSize = Mathf.Clamp(_mapSize, CityMapMetrics.CellPitch * 2f, 5000f);

            _randomSeed = EditorGUILayout.Toggle("每次随机种子", _randomSeed);
            using (new EditorGUI.DisabledScope(_randomSeed))
                _seed = EditorGUILayout.IntField("固定种子", _seed);

            _solidColorMode = EditorGUILayout.Toggle(
                new GUIContent("纯色模式", "勾选后才回退 ScaleRefs / 纯色马路；默认关闭，用 Lots + Build/road 精灵"),
                _solidColorMode);

            using (new EditorGUI.DisabledScope(!_solidColorMode))
            {
                _lotColor = EditorGUILayout.ColorField("地块色", _lotColor);
                _roadColor = EditorGUILayout.ColorField("马路色", _roadColor);
            }

            _prefabName = EditorGUILayout.TextField("预制体名", _prefabName);

            int cells = Mathf.Max(2, Mathf.FloorToInt(_mapSize / CityMapMetrics.CellPitch));
            float actual = cells * CityMapMetrics.CellPitch;
            EditorGUILayout.LabelField($"格子: {cells}×{cells}  实际边长: {actual:0.#}  (pitch={CityMapMetrics.CellPitch})");

            EditorGUILayout.Space(8);
            EditorGUILayout.HelpBox(
                "改完 Buildings / Lots 预制体后，点下面「刷新建筑」即可同步到当前场景地图，不用整图重生成。",
                MessageType.None);

            var prev = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.45f, 0.85f, 0.55f);
            if (GUILayout.Button("刷新建筑（同步最新预制体，不重生成地图）", GUILayout.Height(40)))
            {
                CityMapPrefabBuilder.RefreshBuildingsOnOpenMapSilent(out int b, out int lots);
                ShowNotification(new GUIContent($"已刷新 建筑{b} / 地块{lots}"));
                Debug.Log($"[CityMap] 刷新完成：建筑 {b}，地块 {lots}");
            }
            GUI.backgroundColor = prev;

            EditorGUILayout.Space(6);
            if (_solidColorMode)
            {
                if (GUILayout.Button("确保纯色图块 / ScaleRefs", GUILayout.Height(28)))
                    CityMapPrefabBuilder.GenerateColorTilePrefabs();
            }

            if (GUILayout.Button("在当前场景生成地图", GUILayout.Height(36)))
                GenerateInScene();

            using (new EditorGUI.DisabledScope(_previewRoot == null))
            {
                if (GUILayout.Button("存为预制体", GUILayout.Height(28)))
                    SavePrefab();
                if (GUILayout.Button("清除场景中的预览地图", GUILayout.Height(24)))
                    ClearPreview();
            }

            EditorGUILayout.Space(8);
            if (GUILayout.Button("把预览地图赋给场景里 CityLotManager (FixedWrap)"))
                AssignToLotManager();

            EditorGUILayout.EndScrollView();
        }

        void GenerateInScene()
        {
            // 生成前自动扫 Buildings/B* 写入 Catalog，保证能用上美术建筑
            if (!_solidColorMode)
                CityMapPrefabBuilder.RefreshCatalogFromBuildingFoldersSilent(allowSolidFallback: false);

            CityMapTiles.AllowScaleRefFallback = _solidColorMode;
            CityMapTiles.InvalidateCache();
            CityRoadBuilder.InvalidateCache();
            SetupCityMap2D.EnsureSortingLayers();

            ClearPreview();

            int seed = _randomSeed ? Random.Range(1, int.MaxValue) : _seed;
            int cells = Mathf.Max(2, Mathf.FloorToInt(_mapSize / CityMapMetrics.CellPitch));
            float actual = cells * CityMapMetrics.CellPitch;

            var root = new GameObject($"CitySquareMap_{cells}x{cells}_{seed}");
            Undo.RegisterCreatedObjectUndo(root, "Generate Square Map");
            root.transform.position = Vector3.zero;

            var info = root.AddComponent<CityFixedMapInfo>();
            info.MapSize = new Vector2(actual, actual);
            info.LocalOrigin = Vector2.zero;
            info.Seed = seed;
            info.CellsX = cells;
            info.CellsY = cells;
            info.SourceNote = _solidColorMode
                ? "CitySquareMapGenerator/SolidColor"
                : "CitySquareMapGenerator/ArtPrefabs";

            var wrap = root.AddComponent<CityMapWrapDriver>();
            wrap.MapRoot = root.transform;
            wrap.MapSize = info.MapSize;
            wrap.LocalOrigin = info.LocalOrigin;

            var lotsRoot = new GameObject("Lots").transform;
            lotsRoot.SetParent(root.transform, false);
            var roadsRoot = new GameObject("Roads").transform;
            roadsRoot.SetParent(root.transform, false);

            var builder = new SquareMapBuilder(
                lotsRoot, roadsRoot, seed, cells,
                _lotColor, _roadColor, _solidColorMode);
            builder.Build();

            _previewRoot = root;
            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log($"[CityMap] 正方形地图已生成 seed={seed} cells={cells} size={actual} solid={_solidColorMode}");
        }

        void SavePrefab()
        {
            if (_previewRoot == null) return;
            if (!AssetDatabase.IsValidFolder(GeneratedDir))
            {
                if (!AssetDatabase.IsValidFolder(TileRoot))
                    AssetDatabase.CreateFolder("Assets/Game/Resources_moved/Prefabs/Game", "CityMap");
                AssetDatabase.CreateFolder(TileRoot, "GeneratedMaps");
            }

            string name = string.IsNullOrWhiteSpace(_prefabName) ? "CityMap_Fixed" : _prefabName.Trim();
            string path = $"{GeneratedDir}/{name}.prefab";
            path = AssetDatabase.GenerateUniqueAssetPath(path);

            var prefab = PrefabUtility.SaveAsPrefabAsset(_previewRoot, path);
            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(prefab);
            EditorUtility.DisplayDialog("City Map", $"已保存：\n{path}\n\n在 CityLotManager 上：\nPlayMode = FixedWrapMap\nFixedMapPrefab = 该预制体", "OK");
        }

        void ClearPreview()
        {
            if (_previewRoot != null)
            {
                Undo.DestroyObjectImmediate(_previewRoot);
                _previewRoot = null;
            }

            // 清理同名残留
            var found = GameObject.FindObjectsOfType<CityFixedMapInfo>();
            for (int i = 0; i < found.Length; i++)
            {
                if (found[i] != null && found[i].SourceNote == "CitySquareMapGenerator")
                    Undo.DestroyObjectImmediate(found[i].gameObject);
            }
        }

        void AssignToLotManager()
        {
            if (_previewRoot == null)
            {
                EditorUtility.DisplayDialog("City Map", "请先生成地图并保存为预制体。", "OK");
                return;
            }

            // 若尚未存盘，先存
            string name = string.IsNullOrWhiteSpace(_prefabName) ? "CityMap_Fixed" : _prefabName.Trim();
            string path = $"{GeneratedDir}/{name}.prefab";
            if (!AssetDatabase.IsValidFolder(GeneratedDir))
            {
                AssetDatabase.CreateFolder(TileRoot, "GeneratedMaps");
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(_previewRoot, path);

            var mgr = Object.FindObjectOfType<CityLotManager>();
            if (mgr == null)
            {
                var go = new GameObject("CityLotManager");
                mgr = go.AddComponent<CityLotManager>();
                Undo.RegisterCreatedObjectUndo(go, "Create CityLotManager");
            }

            Undo.RecordObject(mgr, "Assign Fixed Map");
            mgr.PlayMode = CityMapPlayMode.FixedWrapMap;
            mgr.FixedMapPrefab = prefab;
            mgr.EnableCityGeneration = true;
            EditorUtility.SetDirty(mgr);
            Selection.activeObject = mgr;
            EditorUtility.DisplayDialog("City Map", "已切换 CityLotManager → FixedWrapMap 并指定地图预制体。", "OK");
        }

        /// <summary>有界正方形地图铺装（与 CityLotManager 流式逻辑同构）。</summary>
        sealed class SquareMapBuilder
        {
            readonly Transform _lotsRoot;
            readonly Transform _roadsRoot;
            readonly System.Random _rng;
            readonly int _cells;
            readonly Color _lotColor, _roadColor;
            readonly bool _solidColor;
            readonly int _seed;
            readonly Dictionary<long, CityLotInstance> _cellToLot = new Dictionary<long, CityLotInstance>();
            readonly Dictionary<long, GameObject> _roads = new Dictionary<long, GameObject>();
            readonly List<CityLotSize> _sizeScratch = new List<CityLotSize>(6);
            int _b3x1Budget;
            int _b3x1Placed;

            static long CellKey(int x, int y) => ((long)x << 32) ^ (uint)y;
            static long RoadKey(int x, int y, int tag) => (((long)x << 32) ^ (uint)y) ^ ((long)tag << 56);

            public SquareMapBuilder(
                Transform lotsRoot, Transform roadsRoot, int seed, int cells,
                Color lot, Color road, bool solidColor)
            {
                _lotsRoot = lotsRoot;
                _roadsRoot = roadsRoot;
                _seed = seed;
                _rng = new System.Random(seed);
                _cells = cells;
                _lotColor = lot;
                _roadColor = road;
                _solidColor = solidColor;
            }

            /// <summary>全图唯一，仅中心允许 ForceTypeId 放置。</summary>
            const string CenterLandmarkTypeId = "Building_1x3_2";
            const string RareB3x1TypeId = "Building_3x1_1";

            public void Build()
            {
                // Building_3x1_1 全图只放 2~3 座
                _b3x1Placed = 0;
                _b3x1Budget = 2 + (_seed & 1); // 2 或 3

                // 地图正中先放 Lot1x3 + Building_1x3_2（全图仅此一处）
                PlaceCenterLot1x3();

                for (int y = 0; y < _cells; y++)
                for (int x = 0; x < _cells; x++)
                {
                    if (_cellToLot.ContainsKey(CellKey(x, y))) continue;
                    TryPlace(x, y);
                }

                // 确保外圈马路完整，环绕时接缝可走
                for (int y = 0; y < _cells; y++)
                for (int x = 0; x < _cells; x++)
                {
                    if (!_cellToLot.TryGetValue(CellKey(x, y), out var lot) || lot == null) continue;
                    if (lot.GridX != x || lot.GridZ != y) continue;
                    EnsureRoads(lot);
                }
            }

            void PlaceCenterLot1x3()
            {
                if (_cells < 3) return;
                int w = 1, h = 3;
                int gx = (_cells - w) / 2;
                int gy = (_cells - h) / 2;
                if (!CanPlace(gx, gy, w, h)) return;
                var rng = new System.Random(Hash(_seed, gx, gy, 7));
                SpawnLot(gx, gy, w, h, CityLotSize.Lot1x3, rng, forceBuildingTypeId: CenterLandmarkTypeId);
            }

            void TryPlace(int gx, int gy)
            {
                var rng = new System.Random(Hash(_seed, gx, gy, 7));
                BuildCandidates(rng);
                for (int i = 0; i < _sizeScratch.Count; i++)
                {
                    var size = _sizeScratch[i];
                    var c = CityMapMetrics.LotCells(size);
                    if (gx + c.x > _cells || gy + c.y > _cells) continue;
                    if (!CanPlace(gx, gy, c.x, c.y)) continue;
                    SpawnLot(gx, gy, c.x, c.y, size, rng);
                    return;
                }

                if (CanPlace(gx, gy, 1, 1))
                    SpawnLot(gx, gy, 1, 1, CityLotSize.Lot1x1, rng);
            }

            void BuildCandidates(System.Random rng)
            {
                _sizeScratch.Clear();
                var scored = new List<(CityLotSize s, float score)>(6)
                {
                    // 提高 1x3 / 3x1 出现率，保证地图里能见到长条地块
                    (CityLotSize.Lot3x1, 0.95f * (0.25f + (float)rng.NextDouble())),
                    (CityLotSize.Lot1x3, 0.95f * (0.25f + (float)rng.NextDouble())),
                    (CityLotSize.Lot2x2, 0.85f * (0.25f + (float)rng.NextDouble())),
                    (CityLotSize.Lot2x1, 1.0f * (0.25f + (float)rng.NextDouble())),
                    (CityLotSize.Lot1x2, 1.0f * (0.25f + (float)rng.NextDouble())),
                    (CityLotSize.Lot1x1, 1.2f * (0.25f + (float)rng.NextDouble())),
                };
                scored.Sort((a, b) => b.score.CompareTo(a.score));
                for (int i = 0; i < scored.Count; i++)
                    _sizeScratch.Add(scored[i].s);
            }

            bool CanPlace(int gx, int gy, int w, int h)
            {
                for (int y = gy; y < gy + h; y++)
                for (int x = gx; x < gx + w; x++)
                    if (_cellToLot.ContainsKey(CellKey(x, y))) return false;
                return true;
            }

            void SpawnLot(int gx, int gy, int w, int h, CityLotSize size, System.Random rng,
                string forceBuildingTypeId = null)
            {
                var center = CityMapMetrics.LotCenter(gx, gy, w, h);
                var go = new GameObject($"Lot_{size}_{gx}_{gy}");
                go.transform.SetParent(_lotsRoot, false);
                go.transform.position = center;

                var padSize = CityMapMetrics.LotWorldSize(w, h);
                var pad = CityMapTiles.InstantiateVisual(
                    CityMapTiles.GetLot(size), go.transform, Vector3.zero, false,
                    padSize, _lotColor,
                    CityMapSorting.LayerGround, CityMapSorting.OrderLotPad,
                    enableCollider: false);
                if (pad == null && _solidColor)
                {
                    pad = CityMapSpriteUtil.CreateSpriteQuad(
                        go.transform, "LotPad", padSize, _lotColor, Vector3.zero,
                        CityMapSorting.LayerGround, CityMapSorting.OrderLotPad, false, false);
                }
                else if (pad != null) pad.name = "LotPad";

                AddSlots(go.transform, size, rng, forceBuildingTypeId);

                var filler = go.AddComponent<CityLotFiller>();
                filler.Catalog = CityBuildingCatalog.Load();
                filler.Seed = Hash(_seed, gx, gy, 11);
                filler.FillOnAwake = false;
                // 默认只用 Buildings 目录 Catalog；纯色模式才回退 ScaleRef 占位
                filler.UseScaleRefPrefabs = _solidColor;
                // 中心地标唯一；B3x1 达到预算后也排除
                if (_b3x1Placed >= _b3x1Budget)
                    filler.ExcludeTypeIds = new[] { CenterLandmarkTypeId, RareB3x1TypeId };
                else
                    filler.ExcludeTypeIds = new[] { CenterLandmarkTypeId };
                filler.Fill();

                var inst = go.AddComponent<CityLotInstance>();
                inst.LotSize = size;
                inst.GridX = gx;
                inst.GridZ = gy;
                inst.CellsX = w;
                inst.CellsZ = h;

                for (int y = gy; y < gy + h; y++)
                for (int x = gx; x < gx + w; x++)
                    _cellToLot[CellKey(x, y)] = inst;
            }

            void AddSlots(Transform root, CityLotSize size, System.Random rng,
                string forceBuildingTypeId = null)
            {
                float u = CityMapMetrics.UnitMeters;
                // 中心地标：强制整座 B1x3 = Building_1x3_2
                if (!string.IsNullOrEmpty(forceBuildingTypeId) && size == CityLotSize.Lot1x3)
                {
                    AddSlot(root, CityBuildingFootprint.B1x3,
                        CityMapMetrics.BuildingSize(CityBuildingFootprint.B1x3), Vector3.zero,
                        forceBuildingTypeId);
                    return;
                }

                switch (size)
                {
                    case CityLotSize.Lot1x1:
                        AddSlot(root, CityBuildingFootprint.B1x1, CityMapMetrics.BuildingSize(CityBuildingFootprint.B1x1), Vector3.zero);
                        break;
                    case CityLotSize.Lot2x1:
                        if (rng.NextDouble() < 0.5)
                        {
                            var b = CityMapMetrics.TwinBuildingSizeOn2x1();
                            AddSlot(root, CityBuildingFootprint.B1x1, b, new Vector3(-u * 0.5f, 0f, 0f));
                            AddSlot(root, CityBuildingFootprint.B1x1, b, new Vector3(u * 0.5f, 0f, 0f));
                        }
                        else
                            AddSlot(root, CityBuildingFootprint.B2x1, CityMapMetrics.BuildingSize(CityBuildingFootprint.B2x1), Vector3.zero);
                        break;
                    case CityLotSize.Lot1x2:
                        if (rng.NextDouble() < 0.5)
                        {
                            var b = CityMapMetrics.TwinBuildingSizeOn1x2();
                            AddSlot(root, CityBuildingFootprint.B1x1, b, new Vector3(0f, -u * 0.5f, 0f));
                            AddSlot(root, CityBuildingFootprint.B1x1, b, new Vector3(0f, u * 0.5f, 0f));
                        }
                        else
                            AddSlot(root, CityBuildingFootprint.B1x2, CityMapMetrics.BuildingSize(CityBuildingFootprint.B1x2), Vector3.zero);
                        break;
                    case CityLotSize.Lot3x1:
                        // Building_3x1_1 全图限 2~3 座；超额后 Lot3x1 改三座 1x1
                        if (_b3x1Placed < _b3x1Budget && rng.NextDouble() < 0.55)
                        {
                            AddSlot(root, CityBuildingFootprint.B3x1,
                                CityMapMetrics.BuildingSize(CityBuildingFootprint.B3x1), Vector3.zero,
                                RareB3x1TypeId);
                            _b3x1Placed++;
                        }
                        else
                        {
                            var b = CityMapMetrics.BuildingSize(CityBuildingFootprint.B1x1);
                            AddSlot(root, CityBuildingFootprint.B1x1, b, new Vector3(-u, 0f, 0f));
                            AddSlot(root, CityBuildingFootprint.B1x1, b, Vector3.zero);
                            AddSlot(root, CityBuildingFootprint.B1x1, b, new Vector3(u, 0f, 0f));
                        }
                        break;
                    case CityLotSize.Lot1x3:
                        // Building_1x3_2 仅中心；其余 Lot1x3 可用 Building_1x3_1（Exclude 拦住 _2）或三座 1x1
                        if (rng.NextDouble() < 0.7)
                            AddSlot(root, CityBuildingFootprint.B1x3, CityMapMetrics.BuildingSize(CityBuildingFootprint.B1x3), Vector3.zero);
                        else
                        {
                            var b = CityMapMetrics.BuildingSize(CityBuildingFootprint.B1x1);
                            AddSlot(root, CityBuildingFootprint.B1x1, b, new Vector3(0f, -u, 0f));
                            AddSlot(root, CityBuildingFootprint.B1x1, b, Vector3.zero);
                            AddSlot(root, CityBuildingFootprint.B1x1, b, new Vector3(0f, u, 0f));
                        }
                        break;
                    case CityLotSize.Lot2x2:
                        Add2x2Slots(root, rng);
                        break;
                    default:
                        AddSlot(root, CityBuildingFootprint.B2x2, CityMapMetrics.BuildingSize(CityBuildingFootprint.B2x2), Vector3.zero);
                        break;
                }
            }

            void Add2x2Slots(Transform root, System.Random rng)
            {
                float u = CityMapMetrics.UnitMeters;
                float gap = CityMapMetrics.CorridorWidth;
                int mode = rng.Next(0, 4);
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
                    case 0: // 四座 1x1
                        for (int i = 0; i < 4; i++)
                            AddSlot(root, CityBuildingFootprint.B1x1, cell, centers[i]);
                        break;
                    case 1: // 两座 2x1
                        AddSlot(root, CityBuildingFootprint.B2x1, CityMapMetrics.BuildingSize(CityBuildingFootprint.B2x1), new Vector3(0f, -u * 0.5f, 0f));
                        AddSlot(root, CityBuildingFootprint.B2x1, CityMapMetrics.BuildingSize(CityBuildingFootprint.B2x1), new Vector3(0f, u * 0.5f, 0f));
                        break;
                    case 2: // 两座 1x2
                        AddSlot(root, CityBuildingFootprint.B1x2, CityMapMetrics.BuildingSize(CityBuildingFootprint.B1x2), new Vector3(-u * 0.5f, 0f, 0f));
                        AddSlot(root, CityBuildingFootprint.B1x2, CityMapMetrics.BuildingSize(CityBuildingFootprint.B1x2), new Vector3(u * 0.5f, 0f, 0f));
                        break;
                    default: // 一座 2x2
                        AddSlot(root, CityBuildingFootprint.B2x2, CityMapMetrics.BuildingSize(CityBuildingFootprint.B2x2), Vector3.zero);
                        break;
                }
            }

            void AddSlot(Transform root, CityBuildingFootprint fp, Vector2 size, Vector3 localPos,
                string forceTypeId = null)
            {
                var go = new GameObject("Slot");
                go.transform.SetParent(root, false);
                go.transform.localPosition = localPos;
                var slot = go.AddComponent<CityBuildingSlot>();
                slot.RequiredFootprint = fp;
                slot.SlotSize = size;
                slot.ForceTypeId = forceTypeId;
            }

            void EnsureRoads(CityLotInstance lot)
            {
                float road = CityMapMetrics.RoadWidth;
                var lotSize = CityMapMetrics.LotWorldSize(lot.CellsX, lot.CellsZ);
                var origin = CityMapMetrics.CellOrigin(lot.GridX, lot.GridZ);

                // 环绕方图：每个地块只拥有东/北马路（+东北路口）。
                // 不铺西/南外圈——接缝时由对侧的东/北路补上，避免双边路叠成双宽。
                PlaceRoad(RoadKey(lot.GridX + lot.CellsX, lot.GridZ, 1),
                    new Vector2(road, lotSize.y),
                    new Vector3(origin.x + lotSize.x + road * 0.5f, origin.y + lotSize.y * 0.5f, 0f));
                PlaceRoad(RoadKey(lot.GridX, lot.GridZ + lot.CellsZ, 2),
                    new Vector2(lotSize.x, road),
                    new Vector3(origin.x + lotSize.x * 0.5f, origin.y + lotSize.y + road * 0.5f, 0f));
                PlaceRoad(RoadKey(lot.GridX + lot.CellsX, lot.GridZ + lot.CellsZ, 3),
                    new Vector2(road, road),
                    new Vector3(origin.x + lotSize.x + road * 0.5f, origin.y + lotSize.y + road * 0.5f, 0f));
            }

            void PlaceRoad(long key, Vector2 size, Vector3 worldPos)
            {
                if (_roads.ContainsKey(key)) return;
                var axis = CityRoadBuilder.AxisFromSize(size);
                var go = CityRoadBuilder.Build(
                    _roadsRoot, "Road", worldPos, size, axis, _rng,
                    solidColorFallback: _solidColor, fallbackColor: _roadColor);
                if (go != null) _roads[key] = go;
            }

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
        }
    }
}
#endif
