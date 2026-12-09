using UnityEngine;

namespace Game.CityMap
{
    /// <summary>
    /// 加载并实例化 CityMap/Lots、Roads、Buildings 下的图块预制体。
    /// 默认只用这三目录；AllowScaleRefFallback=true（纯色模式）才回退 ScaleRefs / 染色。
    /// </summary>
    public static class CityMapTiles
    {
        public const string RootKey = "Game/CityMap";
        public const string AssetRoot = "Assets/Game/Resources_moved/Prefabs/Game/CityMap";

        /// <summary>false=只用 Lots/Roads/Buildings 原样；true=缺美术时可回退 ScaleRefs 并染色。</summary>
        public static bool AllowScaleRefFallback = false;

        static GameObject _lot1x1, _lot2x1, _lot1x2, _lot2x2, _lot3x1, _lot1x3;
        static GameObject _b1x1, _b2x1, _b1x2, _b2x2, _b3x1, _b1x3;
        static GameObject _roadH, _roadV, _roadX;
        static bool _loaded;
        static bool _loadedWithScaleFallback;

        public static void EnsureLoaded()
        {
            if (_loaded && _loadedWithScaleFallback == AllowScaleRefFallback) return;
            _loaded = true;
            _loadedWithScaleFallback = AllowScaleRefFallback;

            // 支持 Lot_1x1 / Lot1x1 / Lot1×1 等命名；有美术底图时优先用美术
            _lot1x1 = ResolveLot("1x1") ?? ScaleOrNull("Lots/Ref_LotPad_1x1");
            _lot2x1 = ResolveLot("2x1") ?? ScaleOrNull("Lots/Ref_LotPad_2x1");
            _lot1x2 = ResolveLot("1x2") ?? ScaleOrNull("Lots/Ref_LotPad_1x2");
            _lot2x2 = ResolveLot("2x2") ?? ScaleOrNull("Lots/Ref_LotPad_2x2");
            _lot3x1 = ResolveLot("3x1") ?? ScaleOrNull("Lots/Ref_LotPad_3x1");
            _lot1x3 = ResolveLot("1x3") ?? ScaleOrNull("Lots/Ref_LotPad_1x3");

            _b1x1 = Load("Buildings/Building_B1x1") ?? ScaleOrNull("Buildings/Ref_Building_B1x1");
            _b2x1 = Load("Buildings/Building_B2x1") ?? ScaleOrNull("Buildings/Ref_Building_B2x1");
            _b1x2 = Load("Buildings/Building_B1x2") ?? ScaleOrNull("Buildings/Ref_Building_B1x2");
            _b2x2 = Load("Buildings/Building_B2x2") ?? ScaleOrNull("Buildings/Ref_Building_B2x2");
            _b3x1 = Load("Buildings/Building_B3x1") ?? ScaleOrNull("Buildings/Ref_Building_B3x1");
            _b1x3 = Load("Buildings/Building_B1x3") ?? ScaleOrNull("Buildings/Ref_Building_B1x3");

            // Roads 目录现为 Road_H1/Road_V2/Road_X1 等变体，勿再硬加载 Road_H/V/X（Yoo 会报 location invalid）
            _roadH = ResolveRoad("H") ?? ScaleOrNull("Roads/Ref_Road_H_AlongLot1x1");
            _roadV = ResolveRoad("V") ?? ScaleOrNull("Roads/Ref_Road_V_AlongLot1x1");
            _roadX = ResolveRoad("X") ?? ScaleOrNull("Roads/Ref_Road_Intersection_12x12");
        }

        public static void InvalidateCache()
        {
            _loaded = false;
        }

        static GameObject ScaleOrNull(string relativeUnderScaleRefs)
        {
            return AllowScaleRefFallback ? LoadScale(relativeUnderScaleRefs) : null;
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

            // 美术模式：Lots/Roads 预制体一律原样实例化，不染色、不改尺寸
            if (!AllowScaleRefFallback || LooksLikeArtPrefab(prefab))
            {
                return InstantiateArtPrefab(
                    prefab, parent, localOrWorldPos, worldSpace,
                    enableCollider, size, colliderScale);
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
            bool enableCollider,
            Vector2 sizeHint,
            float colliderScale)
        {
            var go = InstantiatePrefabLinked(prefab, parent);
            if (worldSpace) go.transform.position = localOrWorldPos;
            else go.transform.localPosition = localOrWorldPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            var label = go.transform.Find("SizeLabel");
            if (label != null) label.gameObject.SetActive(false);

            // 不改 sortingLayer / sortingOrder，保留 Lots/Roads 预制体自身层级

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

        /// <summary>
        /// 解析地块：优先带美术的 Lot 预制体。
        /// 认 Lot_1x1、Lot1x1、Lot1×1（乘号）等同尺寸命名。
        /// </summary>
        static GameObject ResolveLot(string sizeKey)
        {
            GameObject canonical = Load($"Lots/Lot_{sizeKey}");
            GameObject bestArt = null;
            GameObject bestAny = canonical;

            void Consider(GameObject go)
            {
                if (go == null) return;
                if (bestAny == null) bestAny = go;
                if (LooksLikeArtPrefab(go))
                {
                    if (bestArt == null) bestArt = go;
                }
            }

            Consider(canonical);

#if UNITY_EDITOR
            string lotsDir = $"{AssetRoot}/Lots";
            if (UnityEditor.AssetDatabase.IsValidFolder(lotsDir))
            {
                string want = NormalizeLotSizeKey(sizeKey);
                var guids = UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { lotsDir });
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
                    if (path.IndexOf("/ScaleRefs/", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;
                    string file = System.IO.Path.GetFileNameWithoutExtension(path);
                    if (!LotFileMatchesSize(file, want)) continue;
                    Consider(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path));
                }
            }
#endif

            return bestArt != null ? bestArt : bestAny;
        }

        static string NormalizeLotSizeKey(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            // × ✕ ＊ * 等乘号 → x；去掉下划线/空格
            var sb = new System.Text.StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '_' || c == ' ' || c == '-') continue;
                if (c == '×' || c == '✕' || c == '＊' || c == '*') c = 'x';
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        static bool LotFileMatchesSize(string fileName, string wantSizeKey)
        {
            string n = NormalizeLotSizeKey(fileName);
            // Lot1x1 / Lot1×1_1 / lot_1x1_2 → lot + size，后面可跟变体数字
            string want = "lot" + wantSizeKey;
            if (n == want) return true;
            if (!n.StartsWith(want)) return false;
            string rest = n.Substring(want.Length);
            if (rest.Length == 0) return true;
            for (int i = 0; i < rest.Length; i++)
            {
                if (!char.IsDigit(rest[i])) return false;
            }
            return true;
        }

        /// <summary>
        /// 放入地图时用断开的副本，不嵌套预制体链接。
        /// CityMap_Fixed 体积很大，若保持链接，改任意 Building 子物体都会触发整图重写，编辑器极卡。
        /// 需要把最新建筑推进地图时，用菜单「刷新建筑」。
        /// </summary>
        public static GameObject InstantiatePrefabLinked(GameObject prefab, Transform parent)
        {
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, parent, false);
            if (go != null) go.name = prefab.name;
            return go;
        }

        /// <summary>解析 Road_H / Road_H1.. 等同轴向变体，避免加载不存在的 Road_V/Road_X。</summary>
        static GameObject ResolveRoad(string axisKey)
        {
            axisKey = (axisKey ?? "").Trim().ToUpperInvariant();
            if (axisKey.Length == 0) return null;

            GameObject bestArt = null;
            GameObject bestAny = null;

            void Consider(GameObject go)
            {
                if (go == null) return;
                if (bestAny == null) bestAny = go;
                if (LooksLikeArtPrefab(go) && bestArt == null)
                    bestArt = go;
            }

#if UNITY_EDITOR
            string roadsDir = $"{AssetRoot}/Roads";
            if (UnityEditor.AssetDatabase.IsValidFolder(roadsDir))
            {
                string prefix = "road" + axisKey.ToLowerInvariant();
                var guids = UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { roadsDir });
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
                    string file = System.IO.Path.GetFileNameWithoutExtension(path);
                    string n = NormalizeLotSizeKey(file); // 去下划线并小写 → roadh1
                    if (n != prefix && !n.StartsWith(prefix)) continue;
                    string rest = n.Length > prefix.Length ? n.Substring(prefix.Length) : "";
                    bool ok = rest.Length == 0;
                    if (!ok)
                    {
                        ok = true;
                        for (int c = 0; c < rest.Length; c++)
                        {
                            if (!char.IsDigit(rest[c])) { ok = false; break; }
                        }
                    }
                    if (!ok) continue;
                    Consider(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path));
                }
            }
#endif

            if (bestArt != null || bestAny != null)
                return bestArt != null ? bestArt : bestAny;

            // 运行时：只试编号变体，不碰已删除的 Road_H/V/X
            for (int v = 1; v <= 8; v++)
                Consider(TryLoadExisting($"Roads/Road_{axisKey}{v}"));
            Consider(TryLoadExisting($"Roads/Road_{axisKey}"));
            return bestArt != null ? bestArt : bestAny;
        }

        /// <summary>仅当资源存在时加载；编辑器先查 AssetDatabase，避免 Yoo 对无效 location 报错。</summary>
        static GameObject TryLoadExisting(string relativeUnderCityMap)
        {
#if UNITY_EDITOR
            string path = $"{AssetRoot}/{relativeUnderCityMap}.prefab";
            var fromEditor = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (fromEditor != null) return fromEditor;
            // 编辑器生成地图时不要盲打 Yoo，否则缺 Road_V 会刷红字
            if (!Application.isPlaying) return null;
#endif
            return Load(relativeUnderCityMap);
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
