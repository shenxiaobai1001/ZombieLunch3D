#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.CityMap.Editor
{
    /// <summary>
    /// 生成 2D 纯色图块（Lots/Buildings/Roads + ScaleRefs）与建筑 Catalog。
    /// </summary>
    public static class CityMapPrefabBuilder
    {
        const string Root = "Assets/Game/Resources_moved/Prefabs/Game/CityMap";
        const string BuildingDir = Root + "/Buildings";
        const string LotDir = Root + "/Lots";
        const string RoadDir = Root + "/Roads";
        const string TextureDir = Root + "/Textures";
        const string FacilityDir = Root + "/Facilities";
        const string ScaleRefDir = Root + "/ScaleRefs";
        const string CatalogPath = "Assets/Game/Resources/CityBuildingCatalog.asset";
        const string LayoutLibraryPath = "Assets/Game/Resources/CityLotLayoutLibrary.asset";

        struct BuildingDef
        {
            public string TypeId;
            public CityBuildingFootprint Footprint;
            public Color Color;
            public float Weight;
            public bool Facility;
        }

        static readonly BuildingDef[] BuildingDefs =
        {
            new BuildingDef { TypeId = "House", Footprint = CityBuildingFootprint.B1x1, Color = new Color(0.35f, 0.55f, 0.95f), Weight = 1.2f },
            new BuildingDef { TypeId = "Shop", Footprint = CityBuildingFootprint.B1x1, Color = new Color(0.20f, 0.70f, 0.95f), Weight = 1.0f },
            new BuildingDef { TypeId = "Garage", Footprint = CityBuildingFootprint.B1x1, Color = new Color(0.45f, 0.50f, 0.70f), Weight = 0.7f },
            new BuildingDef { TypeId = "Clinic", Footprint = CityBuildingFootprint.B1x1, Color = new Color(0.55f, 0.75f, 1.0f), Weight = 0.5f },
            new BuildingDef { TypeId = "Kiosk", Footprint = CityBuildingFootprint.B1x1, Color = new Color(0.30f, 0.85f, 0.90f), Weight = 0.6f },
            new BuildingDef { TypeId = "StripMall", Footprint = CityBuildingFootprint.B2x1, Color = new Color(0.20f, 0.80f, 0.85f), Weight = 1.0f },
            new BuildingDef { TypeId = "Warehouse", Footprint = CityBuildingFootprint.B2x1, Color = new Color(0.35f, 0.65f, 0.70f), Weight = 0.9f },
            new BuildingDef { TypeId = "Barracks", Footprint = CityBuildingFootprint.B2x1, Color = new Color(0.15f, 0.55f, 0.65f), Weight = 0.6f },
            new BuildingDef { TypeId = "TownhouseRow", Footprint = CityBuildingFootprint.B1x2, Color = new Color(0.20f, 0.70f, 0.55f), Weight = 1.0f },
            new BuildingDef { TypeId = "FactoryWing", Footprint = CityBuildingFootprint.B1x2, Color = new Color(0.25f, 0.55f, 0.45f), Weight = 0.8f },
            new BuildingDef { TypeId = "SchoolWing", Footprint = CityBuildingFootprint.B1x2, Color = new Color(0.40f, 0.75f, 0.60f), Weight = 0.5f },
            new BuildingDef { TypeId = "Apartment", Footprint = CityBuildingFootprint.B2x2, Color = new Color(0.65f, 0.35f, 0.90f), Weight = 1.0f },
            new BuildingDef { TypeId = "Mall", Footprint = CityBuildingFootprint.B2x2, Color = new Color(0.55f, 0.30f, 0.75f), Weight = 0.7f },
            new BuildingDef { TypeId = "Hospital", Footprint = CityBuildingFootprint.B2x2, Color = new Color(0.75f, 0.45f, 0.95f), Weight = 0.4f },
            new BuildingDef { TypeId = "LongBlock", Footprint = CityBuildingFootprint.B3x1, Color = new Color(0.55f, 0.40f, 0.25f), Weight = 1.0f },
            new BuildingDef { TypeId = "MarketHall", Footprint = CityBuildingFootprint.B3x1, Color = new Color(0.70f, 0.50f, 0.30f), Weight = 0.7f },
            new BuildingDef { TypeId = "TowerStrip", Footprint = CityBuildingFootprint.B1x3, Color = new Color(0.40f, 0.30f, 0.55f), Weight = 1.0f },
            new BuildingDef { TypeId = "OfficeStack", Footprint = CityBuildingFootprint.B1x3, Color = new Color(0.50f, 0.45f, 0.70f), Weight = 0.7f },
            new BuildingDef { TypeId = "Parking", Footprint = CityBuildingFootprint.B1x1, Color = new Color(0.35f, 0.75f, 0.45f), Weight = 1.0f, Facility = true },
            new BuildingDef { TypeId = "Plaza", Footprint = CityBuildingFootprint.B1x1, Color = new Color(0.45f, 0.85f, 0.50f), Weight = 0.8f, Facility = true },
            new BuildingDef { TypeId = "Playground", Footprint = CityBuildingFootprint.B1x1, Color = new Color(0.30f, 0.80f, 0.40f), Weight = 0.6f, Facility = true },
            new BuildingDef { TypeId = "Garden", Footprint = CityBuildingFootprint.B1x1, Color = new Color(0.25f, 0.70f, 0.35f), Weight = 0.7f, Facility = true },
        };

        [MenuItem("Game/City Map/Generate 2D Placeholder Prefabs")]
        public static void GenerateAll()
        {
            SetupCityMap2D.EnsureSortingLayers();
            EnsureFolders();
            CreateBuildingLibraryAndCatalog();
            EnsureLayoutLibraryStub();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("City Map 2D",
                "已生成 2D 精灵建筑库并刷新 Catalog。\n" +
                "接着执行：Game → City Map → Convert Open Scene To 2D",
                "OK");
        }

        /// <summary>
        /// 扫描 Buildings/B1x1…B1x3、Facilities 目录，重建 CityBuildingCatalog。
        /// 不会覆盖你已有的美术预制体；只更新 Catalog 引用。
        /// </summary>
        [MenuItem("Game/City Map/Refresh Catalog From Building Folders")]
        public static void RefreshCatalogFromBuildingFolders()
        {
            int n = RefreshCatalogFromBuildingFoldersSilent(allowSolidFallback: true);
            string msg = n < 0
                ? "尺寸文件夹为空，已写入纯色占位 Catalog。"
                : $"已从文件夹收录 {n} 个建筑/设施预制体到 CityBuildingCatalog。\n" +
                  "请再打开 Square Map Generator →「在当前场景生成地图」。";
            EditorUtility.DisplayDialog("City Map Catalog", msg, "OK");
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<CityBuildingCatalog>(CatalogPath);
        }

        /// <summary>
        /// 快速刷新：用最新 Buildings/Lots 预制体替换场景实例，不重铺路网、不随机重抽建筑。
        /// </summary>
        [MenuItem("Game/City Map/Refresh Buildings On Open Map")]
        public static void RefreshBuildingsOnOpenMap()
        {
            int buildings = 0, lots = 0;
            RefreshBuildingsOnOpenMapSilent(out buildings, out lots);
            EditorUtility.DisplayDialog(
                "刷新建筑/地块",
                $"已用最新预制体替换（已断开嵌套链接）：\n建筑 {buildings} 个\n地块 {lots} 个\n\n" +
                "布局与类型保持不变。请保存场景/地图预制体一次，之后改 Building 子物体就不会再卡很久。",
                "OK");
        }

        public static void RefreshBuildingsOnOpenMapSilent(out int buildings, out int lots)
        {
            RefreshCatalogFromBuildingFoldersSilent(allowSolidFallback: false);
            CityMapTiles.InvalidateCache();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            buildings = ReplaceScenePrefabsByKind(CityBlockKind.Building, FindBuildingPrefabPath);
            buildings += ReplaceScenePrefabsByKind(CityBlockKind.OpenFacility, FindBuildingPrefabPath);
            lots = ReplaceScenePrefabsByKind(CityBlockKind.LotPad, FindLotPrefabPath);

            EditorSceneManager.MarkAllScenesDirty();
        }

        static int ReplaceScenePrefabsByKind(CityBlockKind kind, System.Func<string, string> findPath)
        {
            int n = 0;
            var markers = Object.FindObjectsOfType<CityBlockMarker>(true);
            // 先收集再替换，避免遍历中改层级
            var list = new System.Collections.Generic.List<CityBlockMarker>(markers.Length);
            for (int i = 0; i < markers.Length; i++)
            {
                var m = markers[i];
                if (m != null && m.Kind == kind)
                    list.Add(m);
            }

            for (int i = 0; i < list.Count; i++)
            {
                var m = list[i];
                if (m == null) continue;
                var go = m.gameObject;
                if (go == null) continue;

                string typeId = ResolveTypeId(m, go);
                string path = null;
                if (kind == CityBlockKind.LotPad)
                    path = FindLotPrefabPathBySize(m.LotSize, typeId);
                else
                    path = findPath(typeId);
                if (string.IsNullOrEmpty(path)) continue;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;

                var parent = go.transform.parent;
                int sibling = go.transform.GetSiblingIndex();
                var localPos = go.transform.localPosition;
                var localRot = go.transform.localRotation;
                var localScale = go.transform.localScale;
                var footprint = m.BuildingFootprint;
                var lotSize = m.LotSize;
                var layoutId = m.LayoutId;

                // 断开嵌套预制体链接，避免改 Building 资源时重写整张 CityMap_Fixed
                var copy = (GameObject)Object.Instantiate(prefab, parent);
                if (copy == null) continue;
                copy.name = prefab.name;
                copy.transform.SetSiblingIndex(sibling);
                copy.transform.localPosition = localPos;
                copy.transform.localRotation = localRot;
                copy.transform.localScale = localScale;

                var marker = copy.GetComponent<CityBlockMarker>();
                if (marker == null) marker = copy.AddComponent<CityBlockMarker>();
                marker.Kind = kind;
                marker.BuildingFootprint = footprint;
                marker.LotSize = lotSize;
                marker.LayoutId = string.IsNullOrEmpty(layoutId) ? typeId : layoutId;

                var variant = copy.GetComponent<CityBuildingVariant>();
                if (variant != null && string.IsNullOrEmpty(variant.TypeId))
                    variant.TypeId = typeId;

                Undo.RegisterCreatedObjectUndo(copy, "Refresh Map Prefab");
                Undo.DestroyObjectImmediate(go);
                n++;
            }
            return n;
        }

        static string ResolveTypeId(CityBlockMarker m, GameObject go)
        {
            string typeId = !string.IsNullOrEmpty(m.LayoutId) ? m.LayoutId : go.name;
            int cut = typeId.IndexOf("(Clone)", System.StringComparison.Ordinal);
            if (cut > 0) typeId = typeId.Substring(0, cut).Trim();
            return typeId;
        }

        static string FindBuildingPrefabPath(string typeId)
        {
            if (string.IsNullOrEmpty(typeId)) return null;
            string[] folders =
            {
                $"{BuildingDir}/B1x1", $"{BuildingDir}/B2x1", $"{BuildingDir}/B1x2",
                $"{BuildingDir}/B2x2", $"{BuildingDir}/B3x1", $"{BuildingDir}/B1x3", FacilityDir,
            };
            for (int f = 0; f < folders.Length; f++)
            {
                if (!AssetDatabase.IsValidFolder(folders[f])) continue;
                var guids = AssetDatabase.FindAssets($"{typeId} t:Prefab", new[] { folders[f] });
                for (int i = 0; i < guids.Length; i++)
                {
                    string p = AssetDatabase.GUIDToAssetPath(guids[i]);
                    if (System.IO.Path.GetFileNameWithoutExtension(p) == typeId)
                        return p;
                }
            }
            return null;
        }

        static string FindLotPrefabPath(string typeId) => FindLotPrefabPathBySize(default, typeId);

        static string FindLotPrefabPathBySize(CityLotSize lotSize, string typeId)
        {
            if (!AssetDatabase.IsValidFolder(LotDir)) return null;
            var guids = AssetDatabase.FindAssets("t:Prefab", new[] { LotDir });

            if (!string.IsNullOrEmpty(typeId) && typeId != "LotPad")
            {
                for (int i = 0; i < guids.Length; i++)
                {
                    string p = AssetDatabase.GUIDToAssetPath(guids[i]);
                    if (Path.GetFileNameWithoutExtension(p) == typeId)
                        return p;
                }
            }

            string sizeKey = LotSizeKey(lotSize);
            if (string.IsNullOrEmpty(sizeKey)) return null;

            // 优先 Lot1x1 / Lot_1x1 / Lot1×1_1 等同尺寸（有子节点的美术优先）
            string bestPath = null;
            string artPath = null;
            for (int i = 0; i < guids.Length; i++)
            {
                string p = AssetDatabase.GUIDToAssetPath(guids[i]);
                string file = Path.GetFileNameWithoutExtension(p);
                if (!CityMapTilesLotMatch(file, sizeKey)) continue;
                if (bestPath == null) bestPath = p;
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go != null && go.transform.childCount > 0)
                {
                    artPath = p;
                    break;
                }
            }
            return artPath != null ? artPath : bestPath;
        }

        static string LotSizeKey(CityLotSize size)
        {
            switch (size)
            {
                case CityLotSize.Lot2x1: return "2x1";
                case CityLotSize.Lot1x2: return "1x2";
                case CityLotSize.Lot2x2: return "2x2";
                case CityLotSize.Lot3x1: return "3x1";
                case CityLotSize.Lot1x3: return "1x3";
                case CityLotSize.Lot1x1: return "1x1";
                default: return "1x1";
            }
        }

        static bool CityMapTilesLotMatch(string fileName, string sizeKey)
        {
            if (string.IsNullOrEmpty(fileName)) return false;
            // 复用 CityMapTiles 的命名规则太重，这里简易匹配
            string n = fileName.ToLowerInvariant()
                .Replace("_", "").Replace("-", "").Replace(" ", "")
                .Replace("×", "x").Replace("✕", "x");
            string want = "lot" + sizeKey.ToLowerInvariant();
            if (n == want) return true;
            if (!n.StartsWith(want)) return false;
            for (int i = want.Length; i < n.Length; i++)
            {
                if (!char.IsDigit(n[i])) return false;
            }
            return true;
        }

        /// <summary>无弹窗刷新 Catalog；返回收录数量，空目录且写了纯色占位时返回 -1。</summary>
        public static int RefreshCatalogFromBuildingFoldersSilent(bool allowSolidFallback = false)
        {
            EnsureFolders();
            var catalog = AssetDatabase.LoadAssetAtPath<CityBuildingCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<CityBuildingCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            catalog.Buildings1x1.Clear();
            catalog.Buildings2x1.Clear();
            catalog.Buildings1x2.Clear();
            catalog.Buildings2x2.Clear();
            catalog.Buildings3x1.Clear();
            catalog.Buildings1x3.Clear();
            catalog.OpenFacilities.Clear();

            int n = 0;
            n += ScanFolderInto(catalog, $"{BuildingDir}/B1x1", CityBuildingFootprint.B1x1, false);
            n += ScanFolderInto(catalog, $"{BuildingDir}/B2x1", CityBuildingFootprint.B2x1, false);
            n += ScanFolderInto(catalog, $"{BuildingDir}/B1x2", CityBuildingFootprint.B1x2, false);
            n += ScanFolderInto(catalog, $"{BuildingDir}/B2x2", CityBuildingFootprint.B2x2, false);
            n += ScanFolderInto(catalog, $"{BuildingDir}/B3x1", CityBuildingFootprint.B3x1, false);
            n += ScanFolderInto(catalog, $"{BuildingDir}/B1x3", CityBuildingFootprint.B1x3, false);
            n += ScanFolderInto(catalog, FacilityDir, CityBuildingFootprint.B1x1, true);

            if (n == 0 && allowSolidFallback)
            {
                Debug.LogWarning("[CityMap] Buildings/B* 与 Facilities 下没有预制体，回退生成纯色占位库。");
                CreateBuildingLibraryAndCatalog();
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                return -1;
            }

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[CityMap] Catalog 已刷新，收录 {n} 个 Buildings/Facilities 预制体。");
            return n;
        }

        static int ScanFolderInto(
            CityBuildingCatalog catalog, string folder, CityBuildingFootprint footprint, bool facility)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return 0;
            var guids = AssetDatabase.FindAssets("t:Prefab", new[] { folder });
            int added = 0;
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                // 只收本层，不递归进子目录误伤
                string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
                if (!string.Equals(parent, folder, System.StringComparison.OrdinalIgnoreCase))
                    continue;

                var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (root == null) continue;

                // 跳过纯色尺标 Building_B1x1 这种根级占位（在 Buildings/ 不在 B1x1/）
                var variant = root.GetComponent<CityBuildingVariant>();
                if (variant == null)
                {
                    // 给美术预制体自动补组件，方便直接拖进文件夹就能用
                    var so = PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        variant = so.GetComponent<CityBuildingVariant>();
                        if (variant == null) variant = so.AddComponent<CityBuildingVariant>();
                        variant.Footprint = footprint;
                        if (string.IsNullOrEmpty(variant.TypeId) || variant.TypeId == "Default")
                            variant.TypeId = so.name;
                        variant.IsOpenFacility = facility;
                        if (variant.Weight < 0.01f) variant.Weight = 1f;

                        var marker = so.GetComponent<CityBlockMarker>();
                        if (marker == null) marker = so.AddComponent<CityBlockMarker>();
                        marker.Kind = facility ? CityBlockKind.OpenFacility : CityBlockKind.Building;
                        marker.BuildingFootprint = footprint;
                        marker.LayoutId = variant.TypeId;

                        PrefabUtility.SaveAsPrefabAsset(so, path);
                    }
                    finally
                    {
                        PrefabUtility.UnloadPrefabContents(so);
                    }
                    variant = AssetDatabase.LoadAssetAtPath<GameObject>(path)
                        ?.GetComponent<CityBuildingVariant>();
                }

                if (variant == null) continue;
                variant.Footprint = footprint;
                variant.IsOpenFacility = facility;
                // 始终用预制体名同步 TypeId，避免复制错位导致 ForceTypeId 匹配失败
                if (variant.gameObject != null && !string.IsNullOrEmpty(variant.gameObject.name))
                    variant.TypeId = variant.gameObject.name;
                EditorUtility.SetDirty(variant);

                if (facility) catalog.OpenFacilities.Add(variant);
                else
                {
                    switch (footprint)
                    {
                        case CityBuildingFootprint.B1x1: catalog.Buildings1x1.Add(variant); break;
                        case CityBuildingFootprint.B2x1: catalog.Buildings2x1.Add(variant); break;
                        case CityBuildingFootprint.B1x2: catalog.Buildings1x2.Add(variant); break;
                        case CityBuildingFootprint.B2x2: catalog.Buildings2x2.Add(variant); break;
                        case CityBuildingFootprint.B3x1: catalog.Buildings3x1.Add(variant); break;
                        case CityBuildingFootprint.B1x3: catalog.Buildings1x3.Add(variant); break;
                    }
                }
                added++;
            }
            return added;
        }

        [MenuItem("Game/City Map/Create Lot Manager In Scene")]
        public static void CreateLotManagerInScene()
        {
            var existing = Object.FindObjectOfType<CityLotManager>();
            if (existing != null)
            {
                Selection.activeObject = existing.gameObject;
                EditorUtility.DisplayDialog("City Map", "场景里已有 CityLotManager。", "OK");
                return;
            }

            var go = new GameObject("CityLotManager");
            var mgr = go.AddComponent<CityLotManager>();
            mgr.PlayMode = CityMapPlayMode.StreamingRandom;
            mgr.UseScaleRefPrefabs = true;
            mgr.LayoutLibrary = AssetDatabase.LoadAssetAtPath<CityLotLayoutLibrary>(LayoutLibraryPath);
            mgr.BuildingCatalog = AssetDatabase.LoadAssetAtPath<CityBuildingCatalog>(CatalogPath);
            Undo.RegisterCreatedObjectUndo(go, "Create CityLotManager");
            Selection.activeObject = go;
        }

        [MenuItem("Game/City Map/Select Prefab Folder")]
        public static void SelectFolder()
        {
            EnsureFolders();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<Object>(Root);
        }

        [MenuItem("Game/City Map/Generate Color Tile Prefabs")]
        public static void GenerateColorTilePrefabs()
        {
            SetupCityMap2D.EnsureSortingLayers();
            EnsureFolders();

            // 白底贴图 + 预制体上的纯色 tint（Scene 里直接能看见色块，不只是数字）
            var sprWhite = EnsureSolidSprite("Tile_White", Color.white);
            var cLot = new Color(0.78f, 0.74f, 0.66f);
            var cRoad = new Color(0.22f, 0.22f, 0.24f);
            var cRoadX = new Color(0.18f, 0.18f, 0.20f);
            var cB1 = new Color(0.35f, 0.55f, 0.95f);
            var cB2x1 = new Color(0.20f, 0.80f, 0.85f);
            var cB1x2 = new Color(0.20f, 0.70f, 0.55f);
            var cB2x2 = new Color(0.65f, 0.35f, 0.90f);
            var cB3x1 = new Color(0.55f, 0.40f, 0.25f);
            var cB1x3 = new Color(0.40f, 0.30f, 0.55f);

            float road = CityMapMetrics.RoadWidth;
            var lot1 = CityMapMetrics.LotSize(CityLotSize.Lot1x1);

            // —— Lots ——
            SaveColorTile($"{LotDir}/Lot_1x1.prefab", "Lot_1x1", CityMapMetrics.LotSize(CityLotSize.Lot1x1), sprWhite, cLot, CityMapSorting.LayerGround, CityMapSorting.OrderLotPad, CityBlockKind.LotPad, CityLotSize.Lot1x1, default, false);
            SaveColorTile($"{LotDir}/Lot_2x1.prefab", "Lot_2x1", CityMapMetrics.LotSize(CityLotSize.Lot2x1), sprWhite, cLot, CityMapSorting.LayerGround, CityMapSorting.OrderLotPad, CityBlockKind.LotPad, CityLotSize.Lot2x1, default, false);
            SaveColorTile($"{LotDir}/Lot_1x2.prefab", "Lot_1x2", CityMapMetrics.LotSize(CityLotSize.Lot1x2), sprWhite, cLot, CityMapSorting.LayerGround, CityMapSorting.OrderLotPad, CityBlockKind.LotPad, CityLotSize.Lot1x2, default, false);
            SaveColorTile($"{LotDir}/Lot_2x2.prefab", "Lot_2x2", CityMapMetrics.LotSize(CityLotSize.Lot2x2), sprWhite, cLot, CityMapSorting.LayerGround, CityMapSorting.OrderLotPad, CityBlockKind.LotPad, CityLotSize.Lot2x2, default, false);
            SaveColorTile($"{LotDir}/Lot_3x1.prefab", "Lot_3x1", CityMapMetrics.LotSize(CityLotSize.Lot3x1), sprWhite, cLot, CityMapSorting.LayerGround, CityMapSorting.OrderLotPad, CityBlockKind.LotPad, CityLotSize.Lot3x1, default, false);
            SaveColorTile($"{LotDir}/Lot_1x3.prefab", "Lot_1x3", CityMapMetrics.LotSize(CityLotSize.Lot1x3), sprWhite, cLot, CityMapSorting.LayerGround, CityMapSorting.OrderLotPad, CityBlockKind.LotPad, CityLotSize.Lot1x3, default, false);

            // —— Buildings ——
            SaveColorBuilding($"{BuildingDir}/Building_B1x1.prefab", "Building_B1x1", CityBuildingFootprint.B1x1, sprWhite, cB1);
            SaveColorBuilding($"{BuildingDir}/Building_B2x1.prefab", "Building_B2x1", CityBuildingFootprint.B2x1, sprWhite, cB2x1);
            SaveColorBuilding($"{BuildingDir}/Building_B1x2.prefab", "Building_B1x2", CityBuildingFootprint.B1x2, sprWhite, cB1x2);
            SaveColorBuilding($"{BuildingDir}/Building_B2x2.prefab", "Building_B2x2", CityBuildingFootprint.B2x2, sprWhite, cB2x2);
            SaveColorBuilding($"{BuildingDir}/Building_B3x1.prefab", "Building_B3x1", CityBuildingFootprint.B3x1, sprWhite, cB3x1);
            SaveColorBuilding($"{BuildingDir}/Building_B1x3.prefab", "Building_B1x3", CityBuildingFootprint.B1x3, sprWhite, cB1x3);

            // —— Roads ——
            SaveColorTile($"{RoadDir}/Road_H.prefab", "Road_H", new Vector2(lot1.x, road), sprWhite, cRoad, CityMapSorting.LayerRoad, CityMapSorting.OrderRoad, CityBlockKind.Road, default, default, false);
            SaveColorTile($"{RoadDir}/Road_V.prefab", "Road_V", new Vector2(road, lot1.y), sprWhite, cRoad, CityMapSorting.LayerRoad, CityMapSorting.OrderRoad, CityBlockKind.Road, default, default, false);
            SaveColorTile($"{RoadDir}/Road_X.prefab", "Road_X", new Vector2(road, road), sprWhite, cRoadX, CityMapSorting.LayerRoad, CityMapSorting.OrderRoad, CityBlockKind.Road, default, default, false);

            // —— ScaleRefs 同步（方便对照）——
            CreateFolderRecursive(ScaleRefDir + "/Lots");
            CreateFolderRecursive(ScaleRefDir + "/Buildings");
            CreateFolderRecursive(ScaleRefDir + "/Roads");
            SaveColorTile($"{ScaleRefDir}/Lots/Ref_LotPad_1x1.prefab", "Ref_LotPad_1x1", CityMapMetrics.LotSize(CityLotSize.Lot1x1), sprWhite, cLot, CityMapSorting.LayerGround, CityMapSorting.OrderLotPad, CityBlockKind.LotPad, CityLotSize.Lot1x1, default, false);
            SaveColorTile($"{ScaleRefDir}/Lots/Ref_LotPad_2x1.prefab", "Ref_LotPad_2x1", CityMapMetrics.LotSize(CityLotSize.Lot2x1), sprWhite, cLot, CityMapSorting.LayerGround, CityMapSorting.OrderLotPad, CityBlockKind.LotPad, CityLotSize.Lot2x1, default, false);
            SaveColorTile($"{ScaleRefDir}/Lots/Ref_LotPad_1x2.prefab", "Ref_LotPad_1x2", CityMapMetrics.LotSize(CityLotSize.Lot1x2), sprWhite, cLot, CityMapSorting.LayerGround, CityMapSorting.OrderLotPad, CityBlockKind.LotPad, CityLotSize.Lot1x2, default, false);
            SaveColorTile($"{ScaleRefDir}/Lots/Ref_LotPad_2x2.prefab", "Ref_LotPad_2x2", CityMapMetrics.LotSize(CityLotSize.Lot2x2), sprWhite, cLot, CityMapSorting.LayerGround, CityMapSorting.OrderLotPad, CityBlockKind.LotPad, CityLotSize.Lot2x2, default, false);
            SaveColorTile($"{ScaleRefDir}/Lots/Ref_LotPad_3x1.prefab", "Ref_LotPad_3x1", CityMapMetrics.LotSize(CityLotSize.Lot3x1), sprWhite, cLot, CityMapSorting.LayerGround, CityMapSorting.OrderLotPad, CityBlockKind.LotPad, CityLotSize.Lot3x1, default, false);
            SaveColorTile($"{ScaleRefDir}/Lots/Ref_LotPad_1x3.prefab", "Ref_LotPad_1x3", CityMapMetrics.LotSize(CityLotSize.Lot1x3), sprWhite, cLot, CityMapSorting.LayerGround, CityMapSorting.OrderLotPad, CityBlockKind.LotPad, CityLotSize.Lot1x3, default, false);
            SaveColorBuilding($"{ScaleRefDir}/Buildings/Ref_Building_B1x1.prefab", "Ref_Building_B1x1", CityBuildingFootprint.B1x1, sprWhite, cB1);
            SaveColorBuilding($"{ScaleRefDir}/Buildings/Ref_Building_B2x1.prefab", "Ref_Building_B2x1", CityBuildingFootprint.B2x1, sprWhite, cB2x1);
            SaveColorBuilding($"{ScaleRefDir}/Buildings/Ref_Building_B1x2.prefab", "Ref_Building_B1x2", CityBuildingFootprint.B1x2, sprWhite, cB1x2);
            SaveColorBuilding($"{ScaleRefDir}/Buildings/Ref_Building_B2x2.prefab", "Ref_Building_B2x2", CityBuildingFootprint.B2x2, sprWhite, cB2x2);
            SaveColorBuilding($"{ScaleRefDir}/Buildings/Ref_Building_B3x1.prefab", "Ref_Building_B3x1", CityBuildingFootprint.B3x1, sprWhite, cB3x1);
            SaveColorBuilding($"{ScaleRefDir}/Buildings/Ref_Building_B1x3.prefab", "Ref_Building_B1x3", CityBuildingFootprint.B1x3, sprWhite, cB1x3);
            SaveColorTile($"{ScaleRefDir}/Roads/Ref_Road_H_AlongLot1x1.prefab", "Ref_Road_H_AlongLot1x1", new Vector2(lot1.x, road), sprWhite, cRoad, CityMapSorting.LayerRoad, CityMapSorting.OrderRoad, CityBlockKind.Road, default, default, false);
            SaveColorTile($"{ScaleRefDir}/Roads/Ref_Road_V_AlongLot1x1.prefab", "Ref_Road_V_AlongLot1x1", new Vector2(road, lot1.y), sprWhite, cRoad, CityMapSorting.LayerRoad, CityMapSorting.OrderRoad, CityBlockKind.Road, default, default, false);
            SaveColorTile($"{ScaleRefDir}/Roads/Ref_Road_Intersection_12x12.prefab", "Ref_Road_Intersection_12x12", new Vector2(road, road), sprWhite, cRoadX, CityMapSorting.LayerRoad, CityMapSorting.OrderRoad, CityBlockKind.Road, default, default, false);

            CityMapTiles.InvalidateCache();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[CityMap] 纯色图块已写入 {LotDir} / {BuildingDir} / {RoadDir} 与 ScaleRefs");
        }

        /// <summary>
        /// 按当前程序化比例生成地块/建筑/道路参考预制体，方便对照改美术尺寸。
        /// 尺寸来源：CityMapMetrics（Unit=25, Road=12, Corridor=3）。
        /// </summary>
        const string ScaleRefStamp = ScaleRefDir + "/_GENERATED.txt";

        [InitializeOnLoadMethod]
        static void AutoGenerateScaleRefsOnce()
        {
            // Unity 已打开项目时无法 batchmode；脚本编译后自动补一份比例参考
            EditorApplication.delayCall += () =>
            {
                if (Application.isPlaying) return;
                if (AssetDatabase.IsValidFolder(ScaleRefDir)
                    && AssetDatabase.LoadAssetAtPath<TextAsset>(ScaleRefStamp) != null)
                    return;
                try
                {
                    GenerateScaleReferencePrefabs();
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning($"[CityMap] Auto scale-ref generate skipped: {e.Message}");
                }
            };
        }

        [MenuItem("Game/City Map/Generate Scale Reference Prefabs")]
        public static void GenerateScaleReferencePrefabs()
        {
            GenerateColorTilePrefabs();
            if (!Application.isBatchMode)
            {
                EditorUtility.DisplayDialog(
                    "City Map Scale Refs",
                    "已生成纯色图块与 ScaleRefs：\n" +
                    $"{LotDir}\n{BuildingDir}\n{RoadDir}\n{ScaleRefDir}",
                    "OK");
            }
        }

        static void EnsureFolders()
        {
            CreateFolderRecursive(Root);
            CreateFolderRecursive(BuildingDir);
            CreateFolderRecursive(LotDir);
            CreateFolderRecursive(RoadDir);
            CreateFolderRecursive(TextureDir);
            CreateFolderRecursive(FacilityDir);
            CreateFolderRecursive(ScaleRefDir);
            CreateFolderRecursive("Assets/Game/Resources");
            CreateFolderRecursive(BuildingDir + "/B1x1");
            CreateFolderRecursive(BuildingDir + "/B2x1");
            CreateFolderRecursive(BuildingDir + "/B1x2");
            CreateFolderRecursive(BuildingDir + "/B2x2");
            CreateFolderRecursive(BuildingDir + "/B3x1");
            CreateFolderRecursive(BuildingDir + "/B1x3");
        }

        static Sprite EnsureSolidSprite(string name, Color color)
        {
            CreateFolderRecursive(TextureDir);
            string path = $"{TextureDir}/{name}.png";
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            var c32 = (Color32)color;
            for (int i = 0; i < pixels.Length; i++) pixels[i] = c32;
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = size;
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.spriteBorder = new Vector4(1f, 1f, 1f, 1f);
                EditorUtility.SetDirty(importer);
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static void SaveColorTile(
            string path,
            string name,
            Vector2 size,
            Sprite sprite,
            Color tint,
            string layer,
            int order,
            CityBlockKind kind,
            CityLotSize lotSize,
            CityBuildingFootprint footprint,
            bool addCollider)
        {
            var go = new GameObject(name);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite != null ? sprite : CityMapSpriteUtil.WhiteSprite;
            sr.color = tint;
            sr.drawMode = SpriteDrawMode.Sliced;
            sr.size = size;
            sr.sortingLayerName = layer;
            sr.sortingOrder = order;

            if (addCollider)
            {
                var box = go.AddComponent<BoxCollider2D>();
                box.size = size;
            }

            var marker = go.AddComponent<CityBlockMarker>();
            marker.Kind = kind;
            marker.LotSize = lotSize;
            marker.BuildingFootprint = footprint;
            marker.LayoutId = $"{name}|{size.x:0.##}x{size.y:0.##}";

            var labelGo = new GameObject("SizeLabel");
            labelGo.transform.SetParent(go.transform, false);
            var tm = labelGo.AddComponent<TextMesh>();
            tm.text = $"{name}\n{size.x:0.#}×{size.y:0.#}";
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.characterSize = Mathf.Clamp(Mathf.Min(size.x, size.y) * 0.035f, 0.3f, 1.1f);
            tm.fontSize = 42;
            tm.color = Color.white;
            var mr = labelGo.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sortingLayerName = CityMapSorting.LayerCharacter;
                mr.sortingOrder = CityMapSorting.OrderFx;
            }

            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
        }

        static void SaveColorBuilding(string path, string name, CityBuildingFootprint footprint, Sprite sprite, Color tint)
        {
            var size = CityMapMetrics.BuildingSize(footprint);
            var go = new GameObject(name);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite != null ? sprite : CityMapSpriteUtil.WhiteSprite;
            sr.color = tint;
            sr.drawMode = SpriteDrawMode.Sliced;
            sr.size = size;
            sr.sortingLayerName = CityMapSorting.LayerBuilding;
            sr.sortingOrder = CityMapSorting.OrderBuilding;

            var box = go.AddComponent<BoxCollider2D>();
            box.size = size * 0.86f;

            var variant = go.AddComponent<CityBuildingVariant>();
            variant.Footprint = footprint;
            variant.TypeId = name;
            variant.Weight = 1f;
            variant.DisplayColor = tint;

            var marker = go.AddComponent<CityBlockMarker>();
            marker.Kind = CityBlockKind.Building;
            marker.BuildingFootprint = footprint;
            marker.LayoutId = $"{name}|{size.x:0.##}x{size.y:0.##}";

            var labelGo = new GameObject("SizeLabel");
            labelGo.transform.SetParent(go.transform, false);
            var tm = labelGo.AddComponent<TextMesh>();
            tm.text = $"{footprint}\n{size.x:0.#}×{size.y:0.#}";
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.characterSize = Mathf.Clamp(Mathf.Min(size.x, size.y) * 0.03f, 0.28f, 1f);
            tm.fontSize = 40;
            tm.color = Color.white;
            var mr = labelGo.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sortingLayerName = CityMapSorting.LayerCharacter;
                mr.sortingOrder = CityMapSorting.OrderFx;
            }

            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
        }

        static void SaveScaleQuad(
            string path,
            string name,
            Vector2 size,
            Color color,
            string layer,
            int order,
            CityBlockKind kind,
            CityLotSize lotSize,
            CityBuildingFootprint footprint,
            bool addCollider)
        {
            var go = CityMapSpriteUtil.CreateSpriteQuad(
                null, name, size, color, Vector3.zero,
                layer, order, worldSpace: true, addCollider: addCollider);

            var marker = go.AddComponent<CityBlockMarker>();
            marker.Kind = kind;
            marker.LotSize = lotSize;
            marker.BuildingFootprint = footprint;
            marker.LayoutId = $"{name}|{size.x:0.##}x{size.y:0.##}";

            // 尺寸标注（方便 Scene 里直接看见）
            var labelGo = new GameObject("SizeLabel");
            labelGo.transform.SetParent(go.transform, false);
            labelGo.transform.localPosition = new Vector3(0f, 0f, -0.1f);
            var tm = labelGo.AddComponent<TextMesh>();
            tm.text = $"{size.x:0.#} x {size.y:0.#}";
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.characterSize = Mathf.Clamp(Mathf.Min(size.x, size.y) * 0.04f, 0.35f, 1.2f);
            tm.fontSize = 48;
            tm.color = Color.white;
            var mr = labelGo.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sortingLayerName = CityMapSorting.LayerCharacter;
                mr.sortingOrder = CityMapSorting.OrderFx;
            }

            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
        }

        static void SaveScaleBuilding(string path, string name, CityBuildingFootprint footprint, Color color)
        {
            var size = CityMapMetrics.BuildingSize(footprint);
            var go = CityMapSpriteUtil.CreateSpriteQuad(
                null, name, size, color, Vector3.zero,
                CityMapSorting.LayerBuilding, CityMapSorting.OrderBuilding,
                worldSpace: true, addCollider: true);

            var box = go.GetComponent<BoxCollider2D>();
            if (box != null) box.size = size * 0.86f;

            var variant = go.AddComponent<CityBuildingVariant>();
            variant.Footprint = footprint;
            variant.TypeId = name;
            variant.Weight = 1f;
            variant.DisplayColor = color;

            var marker = go.AddComponent<CityBlockMarker>();
            marker.Kind = CityBlockKind.Building;
            marker.BuildingFootprint = footprint;
            marker.LayoutId = $"{name}|{size.x:0.##}x{size.y:0.##}";

            var labelGo = new GameObject("SizeLabel");
            labelGo.transform.SetParent(go.transform, false);
            var tm = labelGo.AddComponent<TextMesh>();
            tm.text = $"{footprint}\n{size.x:0.#} x {size.y:0.#}";
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.characterSize = Mathf.Clamp(Mathf.Min(size.x, size.y) * 0.035f, 0.3f, 1f);
            tm.fontSize = 42;
            tm.color = Color.white;
            var mr = labelGo.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sortingLayerName = CityMapSorting.LayerCharacter;
                mr.sortingOrder = CityMapSorting.OrderFx;
            }

            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
        }

        static void CreateScaleDemoComposition()
        {
            float road = CityMapMetrics.RoadWidth;
            var lotSize = CityMapMetrics.LotSize(CityLotSize.Lot1x1);
            var bSize = CityMapMetrics.BuildingSize(CityBuildingFootprint.B1x1);

            var root = new GameObject("Ref_Demo_Lot1x1_WithRoads_AndBuilding");

            // 地块中心在原点
            var pad = CityMapSpriteUtil.CreateSpriteQuad(
                root.transform, "LotPad", lotSize, new Color(0.75f, 0.72f, 0.65f), Vector3.zero,
                CityMapSorting.LayerGround, CityMapSorting.OrderLotPad,
                worldSpace: false, addCollider: false);
            var padMarker = pad.AddComponent<CityBlockMarker>();
            padMarker.Kind = CityBlockKind.LotPad;
            padMarker.LotSize = CityLotSize.Lot1x1;

            // 南侧横路（贴地块下边）
            CityMapSpriteUtil.CreateSpriteQuad(
                root.transform, "Road_S",
                new Vector2(lotSize.x, road),
                new Color(0.22f, 0.22f, 0.24f),
                new Vector3(0f, -lotSize.y * 0.5f - road * 0.5f, 0f),
                CityMapSorting.LayerRoad, CityMapSorting.OrderRoad,
                worldSpace: false, addCollider: false);

            // 西侧竖路
            CityMapSpriteUtil.CreateSpriteQuad(
                root.transform, "Road_W",
                new Vector2(road, lotSize.y),
                new Color(0.24f, 0.24f, 0.26f),
                new Vector3(-lotSize.x * 0.5f - road * 0.5f, 0f, 0f),
                CityMapSorting.LayerRoad, CityMapSorting.OrderRoad,
                worldSpace: false, addCollider: false);

            // 西南路口
            CityMapSpriteUtil.CreateSpriteQuad(
                root.transform, "Road_SW",
                new Vector2(road, road),
                new Color(0.18f, 0.18f, 0.20f),
                new Vector3(-lotSize.x * 0.5f - road * 0.5f, -lotSize.y * 0.5f - road * 0.5f, 0f),
                CityMapSorting.LayerRoad, CityMapSorting.OrderRoad,
                worldSpace: false, addCollider: false);

            // 中央建筑
            var building = CityMapSpriteUtil.CreateSpriteQuad(
                root.transform, "Building_B1x1", bSize, new Color(0.35f, 0.55f, 0.95f), Vector3.zero,
                CityMapSorting.LayerBuilding, CityMapSorting.OrderBuilding,
                worldSpace: false, addCollider: true);
            var box = building.GetComponent<BoxCollider2D>();
            if (box != null) box.size = bSize * 0.86f;
            var bv = building.AddComponent<CityBuildingVariant>();
            bv.Footprint = CityBuildingFootprint.B1x1;
            bv.TypeId = "ScaleDemo_House";
            bv.DisplayColor = new Color(0.35f, 0.55f, 0.95f);
            var bm = building.AddComponent<CityBlockMarker>();
            bm.Kind = CityBlockKind.Building;
            bm.BuildingFootprint = CityBuildingFootprint.B1x1;

            var labelGo = new GameObject("SizeLabel");
            labelGo.transform.SetParent(root.transform, false);
            labelGo.transform.localPosition = new Vector3(0f, lotSize.y * 0.5f + 2f, 0f);
            var tm = labelGo.AddComponent<TextMesh>();
            tm.text = $"Demo Lot1x1\nLot {lotSize.x:0}x{lotSize.y:0}  RoadW={road:0}  B1x1 {bSize.x:0}x{bSize.y:0}";
            tm.anchor = TextAnchor.LowerCenter;
            tm.alignment = TextAlignment.Center;
            tm.characterSize = 0.55f;
            tm.fontSize = 48;
            tm.color = new Color(1f, 0.95f, 0.4f);
            var mr = labelGo.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sortingLayerName = CityMapSorting.LayerCharacter;
                mr.sortingOrder = CityMapSorting.OrderFx;
            }

            PrefabUtility.SaveAsPrefabAsset(root, $"{ScaleRefDir}/Ref_Demo_Lot1x1_WithRoads_AndBuilding.prefab");
            Object.DestroyImmediate(root);

            var stamp =
                "CityMap Scale Reference Prefabs\n" +
                $"Unit={CityMapMetrics.UnitMeters}, Road={CityMapMetrics.RoadWidth}, Corridor={CityMapMetrics.CorridorWidth}\n" +
                $"Lot1x1={CityMapMetrics.LotSize(CityLotSize.Lot1x1)}\n" +
                $"Lot2x1={CityMapMetrics.LotSize(CityLotSize.Lot2x1)}\n" +
                $"Lot1x2={CityMapMetrics.LotSize(CityLotSize.Lot1x2)}\n" +
                $"Lot2x2={CityMapMetrics.LotSize(CityLotSize.Lot2x2)}\n" +
                $"B1x1={CityMapMetrics.BuildingSize(CityBuildingFootprint.B1x1)}\n" +
                $"B2x1={CityMapMetrics.BuildingSize(CityBuildingFootprint.B2x1)}\n" +
                $"B1x2={CityMapMetrics.BuildingSize(CityBuildingFootprint.B1x2)}\n" +
                $"B2x2={CityMapMetrics.BuildingSize(CityBuildingFootprint.B2x2)}\n" +
                $"RoadAlongLot1x1 H=({CityMapMetrics.LotSize(CityLotSize.Lot1x1).x}x{CityMapMetrics.RoadWidth})\n" +
                $"RoadAlongLot1x1 V=({CityMapMetrics.RoadWidth}x{CityMapMetrics.LotSize(CityLotSize.Lot1x1).y})\n" +
                $"Intersection=({CityMapMetrics.RoadWidth}x{CityMapMetrics.RoadWidth})\n";
            string absStamp = System.IO.Path.GetFullPath(ScaleRefStamp);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(absStamp));
            System.IO.File.WriteAllText(absStamp, stamp);
            AssetDatabase.ImportAsset(ScaleRefStamp);
        }

        static void CreateFolderRecursive(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parts = path.Split('/');
            var cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                var next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        static CityBuildingCatalog CreateBuildingLibraryAndCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CityBuildingCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<CityBuildingCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            catalog.Buildings1x1.Clear();
            catalog.Buildings2x1.Clear();
            catalog.Buildings1x2.Clear();
            catalog.Buildings2x2.Clear();
            catalog.Buildings3x1.Clear();
            catalog.Buildings1x3.Clear();
            catalog.OpenFacilities.Clear();

            foreach (var def in BuildingDefs)
            {
                string folder = def.Facility ? FacilityDir : $"{BuildingDir}/{def.Footprint}";
                CreateFolderRecursive(folder);
                var prefabName = def.Facility ? $"Facility_{def.TypeId}" : $"Building_{def.Footprint}_{def.TypeId}";
                var size = CityMapMetrics.BuildingSize(def.Footprint);

                string layer = def.Facility ? CityMapSorting.LayerFacility : CityMapSorting.LayerBuilding;
                int order = def.Facility ? CityMapSorting.OrderFacility : CityMapSorting.OrderBuilding;

                var go = CityMapSpriteUtil.CreateSpriteQuad(
                    null, prefabName, size, def.Color, Vector3.zero,
                    layer, order, worldSpace: true, addCollider: !def.Facility);

                var variant = go.AddComponent<CityBuildingVariant>();
                variant.Footprint = def.Footprint;
                variant.TypeId = def.TypeId;
                variant.IsOpenFacility = def.Facility;
                variant.Weight = def.Weight;
                variant.DisplayColor = def.Color;

                var marker = go.AddComponent<CityBlockMarker>();
                marker.Kind = def.Facility ? CityBlockKind.OpenFacility : CityBlockKind.Building;
                marker.BuildingFootprint = def.Footprint;
                marker.LayoutId = def.TypeId;

                var path = $"{folder}/{prefabName}.prefab";
                var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
                Object.DestroyImmediate(go);

                var prefabVariant = prefab.GetComponent<CityBuildingVariant>();
                if (def.Facility) catalog.OpenFacilities.Add(prefabVariant);
                else
                {
                    switch (def.Footprint)
                    {
                        case CityBuildingFootprint.B1x1: catalog.Buildings1x1.Add(prefabVariant); break;
                        case CityBuildingFootprint.B2x1: catalog.Buildings2x1.Add(prefabVariant); break;
                        case CityBuildingFootprint.B1x2: catalog.Buildings1x2.Add(prefabVariant); break;
                        case CityBuildingFootprint.B2x2: catalog.Buildings2x2.Add(prefabVariant); break;
                        case CityBuildingFootprint.B3x1: catalog.Buildings3x1.Add(prefabVariant); break;
                        case CityBuildingFootprint.B1x3: catalog.Buildings1x3.Add(prefabVariant); break;
                    }
                }
            }

            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        static void EnsureLayoutLibraryStub()
        {
            var lib = AssetDatabase.LoadAssetAtPath<CityLotLayoutLibrary>(LayoutLibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<CityLotLayoutLibrary>();
                AssetDatabase.CreateAsset(lib, LayoutLibraryPath);
            }

            // 旧 3D Layout 已删除；只保留尺寸权重，地图走 ScaleRefs
            lib.Entries.Clear();
            lib.Weight1x1 = 1.2f;
            lib.Weight2x1 = 1.0f;
            lib.Weight1x2 = 1.0f;
            lib.Weight2x2 = 0.85f;
            lib.Weight3x1 = 0.55f;
            lib.Weight1x3 = 0.55f;
            EditorUtility.SetDirty(lib);
        }
    }
}
#endif
