using System.Collections.Generic;
using UnityEngine;

namespace Game.CityMap
{
    /// <summary>
    /// 按 footprint 分类的建筑/设施库。布局只放槽位，填充时从这里随机抽。
    /// </summary>
    [CreateAssetMenu(fileName = "CityBuildingCatalog", menuName = "Game/City Map/Building Catalog", order = 0)]
    public sealed class CityBuildingCatalog : ScriptableObject
    {
        public const string DefaultResourcesPath = "CityBuildingCatalog";

        public List<CityBuildingVariant> Buildings1x1 = new List<CityBuildingVariant>();
        public List<CityBuildingVariant> Buildings2x1 = new List<CityBuildingVariant>();
        public List<CityBuildingVariant> Buildings1x2 = new List<CityBuildingVariant>();
        public List<CityBuildingVariant> Buildings2x2 = new List<CityBuildingVariant>();
        public List<CityBuildingVariant> Buildings3x1 = new List<CityBuildingVariant>();
        public List<CityBuildingVariant> Buildings1x3 = new List<CityBuildingVariant>();
        public List<CityBuildingVariant> OpenFacilities = new List<CityBuildingVariant>();

        public static CityBuildingCatalog Load()
        {
#if UNITY_EDITOR
            var fromAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<CityBuildingCatalog>(
                "Assets/Game/Resources/CityBuildingCatalog.asset");
            if (fromAsset != null) return fromAsset;
#endif
            return Resources.Load<CityBuildingCatalog>(DefaultResourcesPath);
        }

        public IReadOnlyList<CityBuildingVariant> GetPool(CityBuildingFootprint footprint, bool openFacility)
        {
            if (openFacility) return OpenFacilities;
            switch (footprint)
            {
                case CityBuildingFootprint.B1x1: return Buildings1x1;
                case CityBuildingFootprint.B2x1: return Buildings2x1;
                case CityBuildingFootprint.B1x2: return Buildings1x2;
                case CityBuildingFootprint.B2x2: return Buildings2x2;
                case CityBuildingFootprint.B3x1: return Buildings3x1;
                case CityBuildingFootprint.B1x3: return Buildings1x3;
                default: return Buildings1x1;
            }
        }

        public CityBuildingVariant Pick(
            CityBuildingFootprint footprint, bool openFacility, System.Random rng,
            string forceTypeId = null, string[] excludeTypeIds = null)
        {
            var pool = GetPool(footprint, openFacility);
            if (pool == null || pool.Count == 0) return null;

            if (!string.IsNullOrEmpty(forceTypeId))
            {
                for (int i = 0; i < pool.Count; i++)
                {
                    var v = pool[i];
                    if (v == null) continue;
                    if (MatchesTypeId(v, forceTypeId)) return v;
                }
            }

            float total = 0f;
            for (int i = 0; i < pool.Count; i++)
            {
                var v = pool[i];
                if (v == null || IsExcluded(v, excludeTypeIds)) continue;
                total += Mathf.Max(0.01f, v.Weight);
            }
            if (total <= 0f) return null;

            float roll = (float)(rng.NextDouble() * total);
            float acc = 0f;
            for (int i = 0; i < pool.Count; i++)
            {
                var v = pool[i];
                if (v == null || IsExcluded(v, excludeTypeIds)) continue;
                acc += Mathf.Max(0.01f, v.Weight);
                if (roll <= acc) return v;
            }
            return null;
        }

        static bool MatchesTypeId(CityBuildingVariant v, string typeId)
        {
            if (v == null || string.IsNullOrEmpty(typeId)) return false;
            if (v.TypeId == typeId) return true;
            return v.gameObject != null && v.gameObject.name == typeId;
        }

        static bool IsExcluded(CityBuildingVariant v, string[] excludeTypeIds)
        {
            if (v == null || excludeTypeIds == null || excludeTypeIds.Length == 0) return false;
            for (int i = 0; i < excludeTypeIds.Length; i++)
            {
                var id = excludeTypeIds[i];
                if (string.IsNullOrEmpty(id)) continue;
                if (MatchesTypeId(v, id)) return true;
            }
            return false;
        }

        /// <summary>指定尺寸池为空时，按相近 footprint 再抽一次（例如 B3x1 → B2x1 → B1x1）。</summary>
        public CityBuildingVariant PickFallbackFootprint(
            CityBuildingFootprint footprint, bool openFacility, System.Random rng,
            string[] excludeTypeIds = null)
        {
            if (openFacility)
                return Pick(CityBuildingFootprint.B1x1, true, rng, null, excludeTypeIds);

            CityBuildingFootprint[] order;
            switch (footprint)
            {
                case CityBuildingFootprint.B3x1:
                    order = new[] { CityBuildingFootprint.B2x1, CityBuildingFootprint.B1x1 };
                    break;
                case CityBuildingFootprint.B1x3:
                    order = new[] { CityBuildingFootprint.B1x2, CityBuildingFootprint.B1x1 };
                    break;
                case CityBuildingFootprint.B2x2:
                    order = new[] { CityBuildingFootprint.B2x1, CityBuildingFootprint.B1x2, CityBuildingFootprint.B1x1 };
                    break;
                case CityBuildingFootprint.B2x1:
                case CityBuildingFootprint.B1x2:
                    order = new[] { CityBuildingFootprint.B1x1 };
                    break;
                default:
                    order = new[] { CityBuildingFootprint.B2x1, CityBuildingFootprint.B1x2, CityBuildingFootprint.B2x2 };
                    break;
            }

            for (int i = 0; i < order.Length; i++)
            {
                var v = Pick(order[i], false, rng, null, excludeTypeIds);
                if (v != null) return v;
            }
            return null;
        }
    }
}
