using System.Collections.Generic;
using UnityEngine;

namespace Game.CityMap
{
    /// <summary>
    /// 扫描子节点上的 CityBuildingSlot，用 ScaleRefs / Catalog 填充 2D 建筑。
    /// </summary>
    public sealed class CityLotFiller : MonoBehaviour
    {
        public CityBuildingCatalog Catalog;
        public int Seed = 1;
        public bool FillOnAwake = true;
        public bool ClearExistingFilled = true;
        [Tooltip("Catalog 无对应预制体时，才回退用纯色 ScaleRef/色块占位")]
        public bool UseScaleRefPrefabs = true;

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
                    ? Catalog.Pick(slot.RequiredFootprint, slot.IsOpenFacility, rng, slot.ForceTypeId)
                    : null;
                if (variant == null)
                    variant = FallbackVariant(slot.RequiredFootprint, slot.IsOpenFacility);
                if (variant == null)
                {
                    Debug.LogWarning($"[CityMap] 无可用变体 footprint={slot.RequiredFootprint} facility={slot.IsOpenFacility}", slot);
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

            string layer = slot.IsOpenFacility ? CityMapSorting.LayerFacility : CityMapSorting.LayerBuilding;
            int order = slot.IsOpenFacility
                ? CityMapSorting.OrderFacility
                : CityMapSorting.BuildingOrder(slot.transform.position.y);

            bool solid = !slot.IsOpenFacility;
            GameObject go = null;

            // 1) 优先：Catalog 里登记的真实建筑预制体（你放到 Buildings/B1x1 等目录的）
            if (IsCatalogPrefabVariant(variant))
            {
                go = Object.Instantiate(variant.gameObject, slot.transform);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                ApplyBuildingSorting(go, layer, order);
            }

            // 2) 回退：纯色 Building_B* / ScaleRef 占位
            if (go == null && UseScaleRefPrefabs && !slot.IsOpenFacility)
            {
                go = CityMapTiles.InstantiateVisual(
                    CityMapTiles.GetBuilding(slot.RequiredFootprint),
                    slot.transform, Vector3.zero, false,
                    size, color, layer, order,
                    enableCollider: true, colliderScale: 0.86f);
            }

            if (go == null)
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

        static bool IsCatalogPrefabVariant(CityBuildingVariant variant)
        {
            if (variant == null) return false;
            var go = variant.gameObject;
            if (go == null) return false;
            // 运行时临时 fallback（HideAndDontSave）不算
            if ((go.hideFlags & HideFlags.HideAndDontSave) != 0) return false;
            // Catalog 引用的是预制体资源：不在任何场景里
            return !go.scene.IsValid();
        }

        static void ApplyBuildingSorting(GameObject go, string layer, int order)
        {
            if (go == null) return;
            float y = go.transform.position.y;
            var srs = go.GetComponentsInChildren<SpriteRenderer>(true);
            for (int i = 0; i < srs.Length; i++)
            {
                var sr = srs[i];
                if (sr == null) continue;
                if (!string.IsNullOrEmpty(layer))
                    sr.sortingLayerName = layer;
                CityMapSorting.ApplySprite(sr, order, y, i);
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
