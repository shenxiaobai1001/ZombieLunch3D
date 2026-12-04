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
        Color _lotColor = new Color(0.75f, 0.72f, 0.65f);
        Color _roadColor = new Color(0.22f, 0.22f, 0.24f);
        Color _corridorColor = new Color(0.95f, 0.85f, 0.35f);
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
                "素材目录（直接替换预制体即可换皮）：\n" +
                "• Lots/Lot_1x1…Lot_1x3\n" +
                "• Roads/Road_H·Road_V·Road_X，以及名字含 Corridor 的走廊（随机挑一种）\n" +
                "• Buildings/B1x1… → 先 Refresh Catalog From Building Folders\n\n" +
                "生成后怎么用：\n" +
                "1) 「存为预制体」→ GeneratedMaps/\n" +
                "2) 点「赋给 CityLotManager」或手动：PlayMode=FixedWrapMap，拖入 FixedMapPrefab\n" +
                "3) 进 Play，地图会实例化并按边界环绕",
                MessageType.Info);

            _mapSize = EditorGUILayout.FloatField("地图边长 (米)", _mapSize);
            _mapSize = Mathf.Clamp(_mapSize, CityMapMetrics.CellPitch * 2f, 5000f);

            _randomSeed = EditorGUILayout.Toggle("每次随机种子", _randomSeed);
            using (new EditorGUI.DisabledScope(_randomSeed))
                _seed = EditorGUILayout.IntField("固定种子", _seed);

            _lotColor = EditorGUILayout.ColorField("地块色", _lotColor);
            _roadColor = EditorGUILayout.ColorField("马路色", _roadColor);
            _corridorColor = EditorGUILayout.ColorField("走廊色", _corridorColor);
            _prefabName = EditorGUILayout.TextField("预制体名", _prefabName);

            int cells = Mathf.Max(2, Mathf.FloorToInt(_mapSize / CityMapMetrics.CellPitch));
            float actual = cells * CityMapMetrics.CellPitch;
            EditorGUILayout.LabelField($"格子: {cells}×{cells}  实际边长: {actual:0.#}  (pitch={CityMapMetrics.CellPitch})");

            EditorGUILayout.Space(8);
            if (GUILayout.Button("1. 确保纯色图块预制体", GUILayout.Height(28)))
            {
                CityMapPrefabBuilder.GenerateColorTilePrefabs();
            }

            if (GUILayout.Button("2. 在当前场景生成地图", GUILayout.Height(36)))
            {
                GenerateInScene();
            }

            using (new EditorGUI.DisabledScope(_previewRoot == null))
            {
                if (GUILayout.Button("3. 存为预制体", GUILayout.Height(28)))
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
            // 不再每次重写 Lots/Roads 纯色预制体，方便你直接替换美术后生成
            CityMapTiles.InvalidateCache();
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
            info.SourceNote = "CitySquareMapGenerator";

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
                _lotColor, _roadColor, _corridorColor);
            builder.Build();

            _previewRoot = root;
            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log($"[CityMap] 正方形地图已生成 seed={seed} cells={cells} size={actual}");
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
            readonly Color _lotColor, _roadColor, _corridorColor;
            readonly int _seed;
            readonly Dictionary<long, CityLotInstance> _cellToLot = new Dictionary<long, CityLotInstance>();
            readonly Dictionary<long, GameObject> _roads = new Dictionary<long, GameObject>();
            readonly List<CityLotSize> _sizeScratch = new List<CityLotSize>(6);

            static long CellKey(int x, int y) => ((long)x << 32) ^ (uint)y;
            static long RoadKey(int x, int y, int tag) => (((long)x << 32) ^ (uint)y) ^ ((long)tag << 56);

            public SquareMapBuilder(
                Transform lotsRoot, Transform roadsRoot, int seed, int cells,
                Color lot, Color road, Color corridor)
            {
                _lotsRoot = lotsRoot;
                _roadsRoot = roadsRoot;
                _seed = seed;
                _rng = new System.Random(seed);
                _cells = cells;
                _lotColor = lot;
                _roadColor = road;
                _corridorColor = corridor;
            }

            public void Build()
            {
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
                    (CityLotSize.Lot3x1, 0.55f * (0.25f + (float)rng.NextDouble())),
                    (CityLotSize.Lot1x3, 0.55f * (0.25f + (float)rng.NextDouble())),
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

            void SpawnLot(int gx, int gy, int w, int h, CityLotSize size, System.Random rng)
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
                if (pad == null)
                {
                    pad = CityMapSpriteUtil.CreateSpriteQuad(
                        go.transform, "LotPad", padSize, _lotColor, Vector3.zero,
                        CityMapSorting.LayerGround, CityMapSorting.OrderLotPad, false, false);
                }
                else pad.name = "LotPad";

                AddSlots(go.transform, size, rng);

                var filler = go.AddComponent<CityLotFiller>();
                filler.Catalog = CityBuildingCatalog.Load();
                filler.Seed = Hash(_seed, gx, gy, 11);
                filler.FillOnAwake = false;
                // Catalog 有真实建筑时用预制体；没有才回退纯色
                filler.UseScaleRefPrefabs = true;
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

            void AddSlots(Transform root, CityLotSize size, System.Random rng)
            {
                float u = CityMapMetrics.UnitMeters;
                float c = CityMapMetrics.CorridorWidth;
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
                            AddCorridor(root, new Vector2(c, u - c), Vector3.zero);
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
                            AddCorridor(root, new Vector2(u - c, c), Vector3.zero);
                        }
                        else
                            AddSlot(root, CityBuildingFootprint.B1x2, CityMapMetrics.BuildingSize(CityBuildingFootprint.B1x2), Vector3.zero);
                        break;
                    case CityLotSize.Lot3x1:
                        if (rng.NextDouble() < 0.45)
                            AddSlot(root, CityBuildingFootprint.B3x1, CityMapMetrics.BuildingSize(CityBuildingFootprint.B3x1), Vector3.zero);
                        else
                        {
                            var b = CityMapMetrics.BuildingSize(CityBuildingFootprint.B1x1);
                            AddSlot(root, CityBuildingFootprint.B1x1, b, new Vector3(-u, 0f, 0f));
                            AddSlot(root, CityBuildingFootprint.B1x1, b, Vector3.zero);
                            AddSlot(root, CityBuildingFootprint.B1x1, b, new Vector3(u, 0f, 0f));
                            AddCorridor(root, new Vector2(c, u - c), new Vector3(-u * 0.5f, 0f, 0f));
                            AddCorridor(root, new Vector2(c, u - c), new Vector3(u * 0.5f, 0f, 0f));
                        }
                        break;
                    case CityLotSize.Lot1x3:
                        if (rng.NextDouble() < 0.45)
                            AddSlot(root, CityBuildingFootprint.B1x3, CityMapMetrics.BuildingSize(CityBuildingFootprint.B1x3), Vector3.zero);
                        else
                        {
                            var b = CityMapMetrics.BuildingSize(CityBuildingFootprint.B1x1);
                            AddSlot(root, CityBuildingFootprint.B1x1, b, new Vector3(0f, -u, 0f));
                            AddSlot(root, CityBuildingFootprint.B1x1, b, Vector3.zero);
                            AddSlot(root, CityBuildingFootprint.B1x1, b, new Vector3(0f, u, 0f));
                            AddCorridor(root, new Vector2(u - c, c), new Vector3(0f, -u * 0.5f, 0f));
                            AddCorridor(root, new Vector2(u - c, c), new Vector3(0f, u * 0.5f, 0f));
                        }
                        break;
                    default:
                        AddSlot(root, CityBuildingFootprint.B2x2, CityMapMetrics.BuildingSize(CityBuildingFootprint.B2x2), Vector3.zero);
                        break;
                }
            }

            void AddSlot(Transform root, CityBuildingFootprint fp, Vector2 size, Vector3 localPos)
            {
                var go = new GameObject("Slot");
                go.transform.SetParent(root, false);
                go.transform.localPosition = localPos;
                var slot = go.AddComponent<CityBuildingSlot>();
                slot.RequiredFootprint = fp;
                slot.SlotSize = size;
            }

            void AddCorridor(Transform root, Vector2 size, Vector3 localPos)
            {
                // 名字含 Corridor 的预制体随机一种（可放多个 Corridor_A / CorridorWood…）
                var go = CityMapTiles.InstantiateVisual(
                    CityMapTiles.GetCorridor(_rng), root, localPos, false,
                    size, _corridorColor,
                    CityMapSorting.LayerCorridor, CityMapSorting.OrderCorridor, false);
                if (go == null)
                {
                    CityMapSpriteUtil.CreateSpriteQuad(
                        root, "Corridor", size, _corridorColor, localPos,
                        CityMapSorting.LayerCorridor, CityMapSorting.OrderCorridor, false, false);
                }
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
                var go = CityMapTiles.InstantiateVisual(
                    CityMapTiles.GetRoad(size), _roadsRoot, worldPos, true,
                    size, _roadColor,
                    CityMapSorting.LayerRoad, CityMapSorting.OrderRoad, false);
                if (go == null)
                {
                    go = CityMapSpriteUtil.CreateSpriteQuad(
                        _roadsRoot, "Road", size, _roadColor, worldPos,
                        CityMapSorting.LayerRoad, CityMapSorting.OrderRoad, true, false);
                }
                _roads[key] = go;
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
