using System.Collections.Generic;
using UnityEngine;

namespace Game.CityMap
{
    /// <summary>
    /// 加载并实例化 CityMap/Lots、Roads、Buildings 下的图块预制体。
    /// 有美术精灵时原样使用；纯色占位才套尺寸/染色。
    /// </summary>
    public static class CityMapTiles
    {
        public const string RootKey = "Game/CityMap";
        public const string AssetRoot = "Assets/Game/Resources_moved/Prefabs/Game/CityMap";

        static GameObject _lot1x1, _lot2x1, _lot1x2, _lot2x2, _lot3x1, _lot1x3;
        static GameObject _b1x1, _b2x1, _b1x2, _b2x2, _b3x1, _b1x3;
        static GameObject _roadH, _roadV, _roadX;
        static GameObject[] _corridors = System.Array.Empty<GameObject>();
        static bool _loaded;

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;

            _lot1x1 = Load("Lots/Lot_1x1") ?? LoadScale("Lots/Ref_LotPad_1x1");
            _lot2x1 = Load("Lots/Lot_2x1") ?? LoadScale("Lots/Ref_LotPad_2x1");
            _lot1x2 = Load("Lots/Lot_1x2") ?? LoadScale("Lots/Ref_LotPad_1x2");
            _lot2x2 = Load("Lots/Lot_2x2") ?? LoadScale("Lots/Ref_LotPad_2x2");
            _lot3x1 = Load("Lots/Lot_3x1") ?? LoadScale("Lots/Ref_LotPad_3x1");
            _lot1x3 = Load("Lots/Lot_1x3") ?? LoadScale("Lots/Ref_LotPad_1x3");

            _b1x1 = Load("Buildings/Building_B1x1") ?? LoadScale("Buildings/Ref_Building_B1x1");
            _b2x1 = Load("Buildings/Building_B2x1") ?? LoadScale("Buildings/Ref_Building_B2x1");
            _b1x2 = Load("Buildings/Building_B1x2") ?? LoadScale("Buildings/Ref_Building_B1x2");
            _b2x2 = Load("Buildings/Building_B2x2") ?? LoadScale("Buildings/Ref_Building_B2x2");
            _b3x1 = Load("Buildings/Building_B3x1") ?? LoadScale("Buildings/Ref_Building_B3x1");
            _b1x3 = Load("Buildings/Building_B1x3") ?? LoadScale("Buildings/Ref_Building_B1x3");

            _roadH = Load("Roads/Road_H") ?? LoadScale("Roads/Ref_Road_H_AlongLot1x1");
            _roadV = Load("Roads/Road_V") ?? LoadScale("Roads/Ref_Road_V_AlongLot1x1");
            _roadX = Load("Roads/Road_X") ?? LoadScale("Roads/Ref_Road_Intersection_12x12");
            _corridors = LoadCorridorVariants();
        }

        public static void InvalidateCache()
        {
            _loaded = false;
            _corridors = System.Array.Empty<GameObject>();
        }

        public static GameObject GetLot(CityLotSize size)
        {
            EnsureLoaded();
            switch (size)
            {
                case CityLotSize.Lot2x1: return _lot2x1;
                case CityLotSize.Lot1x2: return _lot1x2;
                case CityLotSize.Lot2x2: return _lot2x2;
                case CityLotSize.Lot3x1: return _lot3x1;
                case CityLotSize.Lot1x3: return _lot1x3;
                default: return _lot1x1;
            }
        }

        public static GameObject GetBuilding(CityBuildingFootprint footprint)
        {
            EnsureLoaded();
            switch (footprint)
            {
                case CityBuildingFootprint.B2x1: return _b2x1;
                case CityBuildingFootprint.B1x2: return _b1x2;
                case CityBuildingFootprint.B2x2: return _b2x2;
                case CityBuildingFootprint.B3x1: return _b3x1;
                case CityBuildingFootprint.B1x3: return _b1x3;
                default: return _b1x1;
            }
        }

        public static GameObject GetRoad(Vector2 size)
        {
            EnsureLoaded();
            float road = CityMapMetrics.RoadWidth;
            bool wide = size.x >= size.y * 1.2f;
            bool tall = size.y >= size.x * 1.2f;
            if (Mathf.Abs(size.x - road) < 0.5f && Mathf.Abs(size.y - road) < 0.5f)
                return _roadX != null ? _roadX : _roadH;
            if (wide) return _roadH != null ? _roadH : _roadV;
            if (tall) return _roadV != null ? _roadV : _roadH;
            return _roadX != null ? _roadX : _roadH;
        }

        public static GameObject GetCorridor()
        {
            return GetCorridor(null);
        }

        /// <summary>名称含 Corridor 的马路预制体随机一种；没有则回退 ScaleRef。</summary>
        public static GameObject GetCorridor(System.Random rng)
        {
            EnsureLoaded();
            if (_corridors == null || _corridors.Length == 0)
                return LoadScale("Roads/Ref_Corridor_Strip");
            int i = rng != null
                ? rng.Next(_corridors.Length)
                : Random.Range(0, _corridors.Length);
            return _corridors[i];
        }

        public static int CorridorVariantCount
        {
            get
            {
                EnsureLoaded();
                return _corridors != null ? _corridors.Length : 0;
            }
        }

        /// <summary>
        /// 实例化 Lots/Roads/占位建筑：
        /// - 有美术精灵 → 原样用预制体（方便你直接替换 Lots/Roads 内容）
        /// - 纯白占位 → 套尺寸与染色
        /// </summary>
        public static GameObject InstantiateVisual(
            GameObject prefab,
            Transform parent,
            Vector3 localOrWorldPos,
            bool worldSpace,
            Vector2 size,
            Color color,
            string sortingLayer,
            int sortingOrder,
            bool enableCollider,
            float colliderScale = 1f)
        {
            if (prefab == null) return null;

            if (LooksLikeArtPrefab(prefab))
            {
                return InstantiateArtPrefab(
                    prefab, parent, localOrWorldPos, worldSpace,
                    sortingLayer, sortingOrder, enableCollider, size, colliderScale);
            }

            return CityMapScaleRefs.InstantiateVisual(
                prefab, parent, localOrWorldPos, worldSpace,
                size, color, sortingLayer, sortingOrder, enableCollider, colliderScale);
        }

        static GameObject InstantiateArtPrefab(
            GameObject prefab,
            Transform parent,
            Vector3 localOrWorldPos,
            bool worldSpace,
            string sortingLayer,
            int sortingOrder,
            bool enableCollider,
            Vector2 sizeHint,
            float colliderScale)
        {
            var go = Object.Instantiate(prefab, parent, false);
            if (worldSpace) go.transform.position = localOrWorldPos;
            else go.transform.localPosition = localOrWorldPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            var label = go.transform.Find("SizeLabel");
            if (label != null) label.gameObject.SetActive(false);

            float y = go.transform.position.y;
            var srs = go.GetComponentsInChildren<SpriteRenderer>(true);
            for (int i = 0; i < srs.Length; i++)
            {
                var sr = srs[i];
                if (sr == null) continue;
                if (!string.IsNullOrEmpty(sortingLayer))
                    sr.sortingLayerName = sortingLayer;
                // 保持相对层级，只抬到约定层
                if (sr.sortingOrder < sortingOrder)
                    sr.sortingOrder = sortingOrder + i;
                CityMapSorting.ApplySprite(sr, sortingOrder, y, i);
            }

            var box = go.GetComponent<BoxCollider2D>();
            if (enableCollider)
            {
                if (box == null) box = go.AddComponent<BoxCollider2D>();
                box.enabled = true;
                box.isTrigger = false;
                if (box.size.sqrMagnitude < 0.01f && sizeHint.sqrMagnitude > 0.01f)
                    box.size = sizeHint * Mathf.Clamp(colliderScale, 0.1f, 1f);
            }
            else if (box != null)
            {
                box.enabled = false;
            }

            return go;
        }

        static bool LooksLikeArtPrefab(GameObject prefab)
        {
            if (prefab == null) return false;
            var srs = prefab.GetComponentsInChildren<SpriteRenderer>(true);
            if (srs == null || srs.Length == 0) return false;

            // 多精灵 / 子节点 → 当美术预制体
            if (srs.Length > 1 || prefab.transform.childCount > 0)
            {
                // 仅 SizeLabel 子节点的纯色块不算美术
                if (srs.Length == 1 && prefab.transform.childCount == 1)
                {
                    var only = prefab.transform.GetChild(0);
                    if (only != null && only.name == "SizeLabel")
                        return !IsPlaceholderSprite(srs[0]);
                }
                else
                    return true;
            }

            return !IsPlaceholderSprite(srs[0]);
        }

        static bool IsPlaceholderSprite(SpriteRenderer sr)
        {
            if (sr == null) return true;
            if (sr.sprite == null) return true;
            var white = CityMapSpriteUtil.WhiteSprite;
            if (white != null && sr.sprite == white) return true;
            // Tile_White 等纯色贴图名
            string n = sr.sprite.name ?? "";
            if (n.IndexOf("Tile_White", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("White", System.StringComparison.OrdinalIgnoreCase) >= 0 && sr.drawMode == SpriteDrawMode.Sliced)
                return true;
            return false;
        }

        static GameObject[] LoadCorridorVariants()
        {
            var list = new List<GameObject>(8);
            var seen = new HashSet<string>();

            void Add(GameObject go)
            {
                if (go == null) return;
                if (!seen.Add(go.name)) return;
                list.Add(go);
            }

            // 固定名优先
            Add(Load("Roads/Corridor"));

#if UNITY_EDITOR
            // 扫描 Roads 下文件名含 Corridor 的预制体（Corridor_A / CorridorWood 等）
            string roadsDir = $"{AssetRoot}/Roads";
            if (UnityEditor.AssetDatabase.IsValidFolder(roadsDir))
            {
                var guids = UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { roadsDir });
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
                    string file = System.IO.Path.GetFileNameWithoutExtension(path);
                    if (file.IndexOf("Corridor", System.StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    // 不要 ScaleRefs 里的对照
                    if (path.IndexOf("/ScaleRefs/", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;
                    Add(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path));
                }
            }
#endif

            if (list.Count == 0)
                Add(LoadScale("Roads/Ref_Corridor_Strip"));

            return list.ToArray();
        }

        static GameObject Load(string relativeUnderCityMap)
        {
            string key = $"{RootKey}/{relativeUnderCityMap}";
            try
            {
                var go = Loaded.Load<GameObject>(key);
                if (go != null) return go;
            }
            catch { /* Yoo 未就绪 */ }

#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                $"{AssetRoot}/{relativeUnderCityMap}.prefab");
#else
            return null;
#endif
        }

        static GameObject LoadScale(string relativeUnderScaleRefs)
        {
            string key = $"Game/CityMap/ScaleRefs/{relativeUnderScaleRefs}";
            try
            {
                var go = Loaded.Load<GameObject>(key);
                if (go != null) return go;
            }
            catch { }

#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                $"{AssetRoot}/ScaleRefs/{relativeUnderScaleRefs}.prefab");
#else
            return null;
#endif
        }
    }
}
