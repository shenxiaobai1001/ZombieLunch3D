using System.Collections.Generic;
using UnityEngine;

namespace Game.CityMap
{
    /// <summary>
    /// 扫描子节点上的 CityBuildingSlot，用 Buildings Catalog（或文件夹）填充建筑；
    /// UseScaleRefPrefabs 时才回退纯色占位。
    /// </summary>
    public sealed class CityLotFiller : MonoBehaviour
    {
        public CityBuildingCatalog Catalog;
        public int Seed = 1;
        public bool FillOnAwake = true;
        public bool ClearExistingFilled = true;
        [Tooltip("Catalog 无对应预制体时，才回退用纯色 ScaleRef/色块占位")]
        public bool UseScaleRefPrefabs = true;
        [Tooltip("随机抽取时排除的 TypeId（ForceTypeId 仍可强制放置）")]
        public string[] ExcludeTypeIds;

        readonly List<GameObject> _spawned = new List<GameObject>();
        static CityBuildingVariant _fallback3x1;
        static CityBuildingVariant _fallback1x3;

        void Awake()
        {
            if (FillOnAwake) Fill();
        }

        [ContextMenu("Fill Slots Now")]
        public void Fill()
        {
            if (Catalog == null)
                Catalog = CityBuildingCatalog.Load();

            if (ClearExistingFilled)
                ClearSpawned();

            var rng = new System.Random(Seed);
            var slots = GetComponentsInChildren<CityBuildingSlot>(true);
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                if (slot == null) continue;

                var variant = Catalog != null
                    ? Catalog.Pick(slot.RequiredFootprint, slot.IsOpenFacility, rng, slot.ForceTypeId, ExcludeTypeIds)
                    : null;

                // 该尺寸 Catalog 为空时，尝试同族其它尺寸，再扫 Buildings 文件夹
                if (!IsUsableBuildingPrefab(variant))
                    variant = Catalog != null
                        ? Catalog.PickFallbackFootprint(slot.RequiredFootprint, slot.IsOpenFacility, rng, ExcludeTypeIds)
                        : null;
                if (!IsUsableBuildingPrefab(variant))
                    variant = TryLoadBuildingFromFolder(slot.RequiredFootprint, slot.IsOpenFacility, rng, ExcludeTypeIds);

                if (!IsUsableBuildingPrefab(variant) && UseScaleRefPrefabs)
                    variant = FallbackVariant(slot.RequiredFootprint, slot.IsOpenFacility);

                if (variant == null)
                {
                    if (UseScaleRefPrefabs)
                        Debug.LogWarning($"[CityMap] 无可用变体 footprint={slot.RequiredFootprint}", slot);
                    continue;
                }

                var go = SpawnScaleRefBuilding(slot, variant);
                if (go != null) _spawned.Add(go);
            }
        }

        GameObject SpawnScaleRefBuilding(CityBuildingSlot slot, CityBuildingVariant variant)
        {
            var size = slot.SlotSize;
            if (size.x < 0.01f || size.y < 0.01f)
                size = CityMapMetrics.BuildingSize(slot.RequiredFootprint);

            Color color = variant.DisplayColor;
            if (color.a < 0.01f || (color == Color.white && variant.TypeId != "Default"))
                color = ColorFromTypeId(variant.TypeId, slot.IsOpenFacility);

            // 纯色占位才用约定层；美术建筑保持预制体自身 sorting，不改层级
            string layer = slot.IsOpenFacility ? CityMapSorting.LayerFacility : CityMapSorting.LayerBuilding;
            int order = slot.IsOpenFacility
                ? CityMapSorting.OrderFacility
                : CityMapSorting.BuildingOrder(slot.transform.position.y);

            bool solid = !slot.IsOpenFacility;
            GameObject go = null;

            // 1) Buildings/ 预制体放入地图（断开链接；同步请用「刷新建筑」）
            if (IsUsableBuildingPrefab(variant))
            {
                var prefab = ResolvePrefabRoot(variant);
                go = CityMapTiles.InstantiatePrefabLinked(prefab, slot.transform);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
            }

            // 2) 仅纯色模式：Building_B* / ScaleRef / 色块占位
            if (go == null && UseScaleRefPrefabs && !slot.IsOpenFacility)
            {
                go = CityMapTiles.InstantiateVisual(
                    CityMapTiles.GetBuilding(slot.RequiredFootprint),
                    slot.transform, Vector3.zero, false,
                    size, color, layer, order,
                    enableCollider: true, colliderScale: 0.86f);
            }

            if (go == null && UseScaleRefPrefabs)
            {
                go = CityMapSpriteUtil.CreateSpriteQuad(
                    slot.transform, variant.TypeId, size, color, Vector3.zero,
                    layer, order, worldSpace: false, addCollider: solid);
                if (solid)
                {
                    var box = go.GetComponent<BoxCollider2D>();
                    if (box == null) box = go.AddComponent<BoxCollider2D>();
                    box.isTrigger = false;
                    box.size = size * 0.86f;
                }
            }

            // 美术模式且无预制体 → 空槽，不强行纯色
            if (go == null) return null;

            go.name = string.IsNullOrEmpty(variant.TypeId) ? go.name : variant.TypeId;

            var v = go.GetComponent<CityBuildingVariant>();
            if (v == null) v = go.AddComponent<CityBuildingVariant>();
            v.Footprint = variant.Footprint;
            v.TypeId = variant.TypeId;
            v.IsOpenFacility = variant.IsOpenFacility;
            v.Weight = variant.Weight;
            if (v.DisplayColor.a < 0.01f)
                v.DisplayColor = color;

            var marker = go.GetComponent<CityBlockMarker>();
            if (marker == null) marker = go.AddComponent<CityBlockMarker>();
            marker.Kind = slot.IsOpenFacility ? CityBlockKind.OpenFacility : CityBlockKind.Building;
            marker.BuildingFootprint = variant.Footprint;
            marker.LayoutId = variant.TypeId;
            return go;
        }

        /// <summary>临时色块 fallback 不算；Catalog / Buildings 文件夹预制体算。</summary>
        static bool IsUsableBuildingPrefab(CityBuildingVariant variant)
        {
            if (variant == null) return false;
            var go = variant.gameObject;
            if (go == null) return false;
            if ((go.hideFlags & HideFlags.HideAndDontSave) != 0) return false;
#if UNITY_EDITOR
            if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(go)) return true;
            if (UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(go) != null) return true;
#endif
            // 预制体资源不在场景；场景里已存在的实例不算「库资源」
            return !go.scene.IsValid();
        }

        static GameObject ResolvePrefabRoot(CityBuildingVariant variant)
        {
            var go = variant.gameObject;
#if UNITY_EDITOR
            if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(go))
                return go;
            var src = UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(go);
            if (src != null) return src;
#endif
            return go;
        }

        /// <summary>编辑器下直接从 Buildings/B* 或 Facilities 抽一个预制体。</summary>
        static CityBuildingVariant TryLoadBuildingFromFolder(
            CityBuildingFootprint footprint, bool facility, System.Random rng,
            string[] excludeTypeIds = null)
        {
#if UNITY_EDITOR
            string folder = facility
                ? $"{CityMapTiles.AssetRoot}/Facilities"
                : $"{CityMapTiles.AssetRoot}/Buildings/{FootprintFolderName(footprint)}";
            if (!UnityEditor.AssetDatabase.IsValidFolder(folder)) return null;

            var guids = UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { folder });
            if (guids == null || guids.Length == 0) return null;

            var list = new List<CityBuildingVariant>(guids.Length);
            for (int i = 0; i < guids.Length; i++)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
                string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
                if (!string.Equals(parent, folder, System.StringComparison.OrdinalIgnoreCase))
                    continue;
                var root = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (root == null) continue;
                var v = root.GetComponent<CityBuildingVariant>();
                if (v == null) continue; // 需已挂 CityBuildingVariant（Refresh Catalog 会自动补）
                if (IsExcludedType(v, excludeTypeIds)) continue;
                list.Add(v);
            }
            if (list.Count == 0) return null;
            return list[rng.Next(list.Count)];
#else
            return null;
#endif
        }

        static bool IsExcludedType(CityBuildingVariant v, string[] excludeTypeIds)
        {
            if (v == null || excludeTypeIds == null || excludeTypeIds.Length == 0) return false;
            for (int i = 0; i < excludeTypeIds.Length; i++)
            {
                var id = excludeTypeIds[i];
                if (string.IsNullOrEmpty(id)) continue;
                if (v.TypeId == id) return true;
                if (v.gameObject != null && v.gameObject.name == id) return true;
            }
            return false;
        }

        static string FootprintFolderName(CityBuildingFootprint footprint)
        {
            switch (footprint)
            {
                case CityBuildingFootprint.B2x1: return "B2x1";
                case CityBuildingFootprint.B1x2: return "B1x2";
                case CityBuildingFootprint.B2x2: return "B2x2";
                case CityBuildingFootprint.B3x1: return "B3x1";
                case CityBuildingFootprint.B1x3: return "B1x3";
                default: return "B1x1";
            }
        }

        static CityBuildingVariant FallbackVariant(CityBuildingFootprint footprint, bool facility)
        {
            if (facility)
            {
                return CreateTempVariant(CityBuildingFootprint.B1x1, "Plaza", true,
                    new Color(0.45f, 0.85f, 0.50f));
            }

            switch (footprint)
            {
                case CityBuildingFootprint.B3x1:
                    if (_fallback3x1 == null)
                        _fallback3x1 = CreateTempVariant(CityBuildingFootprint.B3x1, "LongBlock", false,
                            new Color(0.55f, 0.40f, 0.25f));
                    return _fallback3x1;
                case CityBuildingFootprint.B1x3:
                    if (_fallback1x3 == null)
                        _fallback1x3 = CreateTempVariant(CityBuildingFootprint.B1x3, "TowerStrip", false,
                            new Color(0.40f, 0.30f, 0.55f));
                    return _fallback1x3;
                case CityBuildingFootprint.B2x1:
                    return CreateTempVariant(footprint, "StripMall", false, new Color(0.20f, 0.80f, 0.85f));
                case CityBuildingFootprint.B1x2:
                    return CreateTempVariant(footprint, "TownhouseRow", false, new Color(0.20f, 0.70f, 0.55f));
                case CityBuildingFootprint.B2x2:
                    return CreateTempVariant(footprint, "Apartment", false, new Color(0.65f, 0.35f, 0.90f));
                default:
                    return CreateTempVariant(CityBuildingFootprint.B1x1, "House", false, new Color(0.35f, 0.55f, 0.95f));
            }
        }

        static CityBuildingVariant CreateTempVariant(
            CityBuildingFootprint footprint, string typeId, bool facility, Color color)
        {
            var host = new GameObject($"_FallbackVariant_{typeId}");
            host.hideFlags = HideFlags.HideAndDontSave;
            var v = host.AddComponent<CityBuildingVariant>();
            v.Footprint = footprint;
            v.TypeId = typeId;
            v.IsOpenFacility = facility;
            v.Weight = 1f;
            v.DisplayColor = color;
            return v;
        }

        public static Color ColorFromTypeId(string typeId, bool facility)
        {
            if (facility)
            {
                switch (typeId)
                {
                    case "Parking": return new Color(0.35f, 0.75f, 0.45f);
                    case "Plaza": return new Color(0.45f, 0.85f, 0.50f);
                    case "Playground": return new Color(0.30f, 0.80f, 0.40f);
                    case "Garden": return new Color(0.25f, 0.70f, 0.35f);
                    default: return new Color(0.4f, 0.8f, 0.4f);
                }
            }

            switch (typeId)
            {
                case "House": return new Color(0.35f, 0.55f, 0.95f);
                case "Shop": return new Color(0.20f, 0.70f, 0.95f);
                case "Garage": return new Color(0.45f, 0.50f, 0.70f);
                case "Clinic": return new Color(0.55f, 0.75f, 1.0f);
                case "Kiosk": return new Color(0.30f, 0.85f, 0.90f);
                case "StripMall": return new Color(0.20f, 0.80f, 0.85f);
                case "Warehouse": return new Color(0.35f, 0.65f, 0.70f);
                case "Barracks": return new Color(0.15f, 0.55f, 0.65f);
                case "TownhouseRow": return new Color(0.20f, 0.70f, 0.55f);
                case "FactoryWing": return new Color(0.25f, 0.55f, 0.45f);
                case "SchoolWing": return new Color(0.40f, 0.75f, 0.60f);
                case "Apartment": return new Color(0.65f, 0.35f, 0.90f);
                case "Mall": return new Color(0.55f, 0.30f, 0.75f);
                case "Hospital": return new Color(0.75f, 0.45f, 0.95f);
                case "LongBlock": return new Color(0.55f, 0.40f, 0.25f);
                case "TowerStrip": return new Color(0.40f, 0.30f, 0.55f);
                default:
                    unchecked
                    {
                        int h = typeId != null ? typeId.GetHashCode() : 0;
                        float r = ((h >> 16) & 255) / 255f;
                        float g = ((h >> 8) & 255) / 255f;
                        float b = (h & 255) / 255f;
                        return new Color(0.3f + r * 0.5f, 0.3f + g * 0.5f, 0.3f + b * 0.5f);
                    }
            }
        }

        public void ClearSpawned()
        {
            for (int i = 0; i < _spawned.Count; i++)
            {
                if (_spawned[i] != null)
                {
                    if (Application.isPlaying) Destroy(_spawned[i]);
                    else DestroyImmediate(_spawned[i]);
                }
            }
            _spawned.Clear();

            var slots = GetComponentsInChildren<CityBuildingSlot>(true);
            for (int i = 0; i < slots.Length; i++)
            {
                var t = slots[i].transform;
                for (int c = t.childCount - 1; c >= 0; c--)
                {
                    var child = t.GetChild(c).gameObject;
                    if (child.GetComponent<CityBuildingVariant>() != null)
                    {
                        if (Application.isPlaying) Destroy(child);
                        else DestroyImmediate(child);
                    }
                }
            }
        }
    }
}
