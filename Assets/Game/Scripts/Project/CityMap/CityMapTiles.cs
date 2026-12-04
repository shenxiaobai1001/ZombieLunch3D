using UnityEngine;

namespace Game.CityMap
{
    /// <summary>
    /// 加载 CityMap/Buildings、Lots、Roads 下的纯色图块预制体（开发占位）。
    /// </summary>
    public static class CityMapTiles
    {
        public const string RootKey = "Game/CityMap";
        public const string AssetRoot = "Assets/Game/Resources_moved/Prefabs/Game/CityMap";

        static GameObject _lot1x1, _lot2x1, _lot1x2, _lot2x2, _lot3x1, _lot1x3;
        static GameObject _b1x1, _b2x1, _b1x2, _b2x2, _b3x1, _b1x3;
        static GameObject _roadH, _roadV, _roadX, _corridor;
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
            _corridor = Load("Roads/Corridor") ?? LoadScale("Roads/Ref_Corridor_Strip");
        }

        public static void InvalidateCache() => _loaded = false;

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
            EnsureLoaded();
            return _corridor;
        }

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
            // 与 ScaleRefs 共用同一套实例化逻辑
            return CityMapScaleRefs.InstantiateVisual(
                prefab, parent, localOrWorldPos, worldSpace,
                size, color, sortingLayer, sortingOrder, enableCollider, colliderScale);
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
