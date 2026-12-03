using UnityEngine;

namespace Game.CityMap
{
    /// <summary>
    /// 运行时加载 ScaleRefs 比例参考预制体，作为实际地图地块/道路/建筑视觉。
    /// 路径：Resources_moved/Prefabs/Game/CityMap/ScaleRefs/...
    /// </summary>
    public static class CityMapScaleRefs
    {
        public const string RootKey = "Game/CityMap/ScaleRefs";
        public const string AssetRoot = "Assets/Game/Resources_moved/Prefabs/Game/CityMap/ScaleRefs";

        static GameObject _lot1x1, _lot2x1, _lot1x2, _lot2x2, _lot3x1, _lot1x3;
        static GameObject _b1x1, _b2x1, _b1x2, _b2x2, _b3x1, _b1x3;
        static GameObject _roadH, _roadV, _roadX, _corridor;
        static bool _loaded;

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;

            _lot1x1 = Load("Lots/Ref_LotPad_1x1");
            _lot2x1 = Load("Lots/Ref_LotPad_2x1");
            _lot1x2 = Load("Lots/Ref_LotPad_1x2");
            _lot2x2 = Load("Lots/Ref_LotPad_2x2");
            _lot3x1 = Load("Lots/Ref_LotPad_3x1");
            _lot1x3 = Load("Lots/Ref_LotPad_1x3");

            _b1x1 = Load("Buildings/Ref_Building_B1x1");
            _b2x1 = Load("Buildings/Ref_Building_B2x1");
            _b1x2 = Load("Buildings/Ref_Building_B1x2");
            _b2x2 = Load("Buildings/Ref_Building_B2x2");
            _b3x1 = Load("Buildings/Ref_Building_B3x1");
            _b1x3 = Load("Buildings/Ref_Building_B1x3");

            _roadH = Load("Roads/Ref_Road_H_AlongLot1x1");
            _roadV = Load("Roads/Ref_Road_V_AlongLot1x1");
            _roadX = Load("Roads/Ref_Road_Intersection_12x12");
            _corridor = Load("Roads/Ref_Corridor_Strip");
        }

        public static GameObject GetLotPad(CityLotSize size)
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

        public static GameObject GetRoadPrefab(Vector2 size)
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

        /// <summary>
        /// 实例化 ScaleRef：补白精灵、改尺寸/颜色/排序、隐藏 SizeLabel、按需开关碰撞。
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

            var go = Object.Instantiate(prefab, parent, false);
            if (worldSpace) go.transform.position = localOrWorldPos;
            else go.transform.localPosition = localOrWorldPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            HideSizeLabel(go.transform);

            var sr = go.GetComponent<SpriteRenderer>();
            if (sr == null) sr = go.AddComponent<SpriteRenderer>();
            if (sr.sprite == null) sr.sprite = CityMapSpriteUtil.WhiteSprite;
            sr.drawMode = SpriteDrawMode.Sliced;
            sr.size = new Vector2(Mathf.Max(0.01f, size.x), Mathf.Max(0.01f, size.y));
            sr.color = color;
            sr.sortingLayerName = sortingLayer;
            sr.sortingOrder = sortingOrder;
            sr.allowOcclusionWhenDynamic = false;

            var box = go.GetComponent<BoxCollider2D>();
            if (enableCollider)
            {
                if (box == null) box = go.AddComponent<BoxCollider2D>();
                box.enabled = true;
                box.isTrigger = false;
                box.size = sr.size * Mathf.Clamp(colliderScale, 0.1f, 1f);
                box.offset = Vector2.zero;
            }
            else if (box != null)
            {
                box.enabled = false;
            }

            return go;
        }

        static void HideSizeLabel(Transform root)
        {
            if (root == null) return;
            var label = root.Find("SizeLabel");
            if (label != null) label.gameObject.SetActive(false);
        }

        static GameObject Load(string relativeUnderScaleRefs)
        {
            string key = $"{RootKey}/{relativeUnderScaleRefs}";
            try
            {
                var go = Loaded.Load<GameObject>(key);
                if (go != null) return go;
            }
            catch
            {
                // Yoo 未就绪时走编辑器路径
            }

#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                $"{AssetRoot}/{relativeUnderScaleRefs}.prefab");
#else
            return null;
#endif
        }
    }
}
