using UnityEngine;

namespace Game.CityMap
{
    /// <summary>
    /// 2D 地图 Sorting Layer / Order 约定。
    /// 运行时动画统一：Y 越大（越靠上）order 越低，Y 越小（越靠下）order 越高。
    /// </summary>
    public static class CityMapSorting
    {
        public const string LayerGround = "Ground";
        public const string LayerRoad = "Road";
        public const string LayerCorridor = "Corridor";
        public const string LayerBuilding = "Building";
        public const string LayerFacility = "Facility";
        public const string LayerCharacter = "Character";

        public const int OrderLotPad = 0;
        public const int OrderRoad = 10;
        public const int OrderCorridor = 20;
        public const int OrderFacility = 30;
        public const int OrderBuilding = 40;
        /// <summary>所有角色影子统一层：低于玩家/植物/僵尸/车。</summary>
        public const int OrderShadow = 55;
        public const int OrderPlayer = 100;
        /// <summary>植物基准：介于玩家与僵尸之间。</summary>
        public const int OrderPlant = 150;
        /// <summary>土堆：相对植物固定低一截（同 Y 时始终在植物之下）。</summary>
        public const int OrderSoil = OrderPlant - 20;
        /// <summary>土堆相对同株植物的 sorting 偏移。</summary>
        public const int SoilUnderPlantBias = -20;
        /// <summary>僵尸基准。</summary>
        public const int OrderZombie = 200;
        /// <summary>车辆基准（略高于玩家）。</summary>
        public const int OrderCar = 105;
        /// <summary>子弹/枪口火光：始终盖过角色与僵尸。</summary>
        public const int OrderBullet = 500;
        /// <summary>受击流血等特效：盖过子弹与建筑。</summary>
        public const int OrderFx = 800;

        /// <summary>世界 Y → sortingOrder 缩放；越大前后分层越细。</summary>
        public const float YSortScale = 10f;

        static int _characterLayerId = int.MinValue;

        public static int CharacterLayerId
        {
            get
            {
                if (_characterLayerId == int.MinValue)
                    _characterLayerId = SortingLayer.NameToID(LayerCharacter);
                return _characterLayerId;
            }
        }

        /// <summary>Y 越大 order 越低，Y 越小 order 越高。</summary>
        public static int YOrder(int baseOrder, float worldY)
        {
            return baseOrder + (int)(-worldY * YSortScale);
        }

        public static int BuildingOrder(float worldY) => YOrder(OrderBuilding, worldY);

        public static void ApplySprite(SpriteRenderer sr, int baseOrder, float worldY, int localBias = 0)
        {
            if (sr == null) return;
            int order = YOrder(baseOrder, worldY) + localBias;
            if (sr.sortingLayerID != CharacterLayerId)
                sr.sortingLayerID = CharacterLayerId;
            if (sr.sortingOrder != order)
                sr.sortingOrder = order;
        }

        /// <summary>固定 order，不做 Y 分层（子弹等密集物体用）。</summary>
        public static void ApplySpriteFixed(SpriteRenderer sr, int order)
        {
            if (sr == null) return;
            if (sr.sortingLayerID != CharacterLayerId)
                sr.sortingLayerID = CharacterLayerId;
            if (sr.sortingOrder != order)
                sr.sortingOrder = order;
        }

        public static void ApplyRenderer(Renderer r, int baseOrder, float worldY, int localBias = 0)
        {
            if (r == null) return;
            int order = YOrder(baseOrder, worldY) + localBias;
            if (r.sortingLayerID != CharacterLayerId)
                r.sortingLayerID = CharacterLayerId;
            if (r.sortingOrder != order)
                r.sortingOrder = order;
        }

        /// <summary>
        /// 对一组子精灵按同一 Y 基准排序，并用 relativeBias[i] 保留层内相对前后。
        /// relativeBias 为空时全部同 order。
        /// </summary>
        public static void ApplySprites(SpriteRenderer[] srs, int baseOrder, float worldY, int[] relativeBias = null)
        {
            if (srs == null || srs.Length == 0) return;
            int yBase = YOrder(baseOrder, worldY);
            int layerId = CharacterLayerId;
            for (int i = 0; i < srs.Length; i++)
            {
                var sr = srs[i];
                if (sr == null) continue;
                int bias = relativeBias != null && i < relativeBias.Length ? relativeBias[i] : 0;
                int order = yBase + bias;
                if (sr.sortingLayerID != layerId)
                    sr.sortingLayerID = layerId;
                if (sr.sortingOrder != order)
                    sr.sortingOrder = order;
            }
        }

        /// <summary>首次缓存子精灵相对 order（相对最小值），之后可反复用 ApplySprites。</summary>
        public static void CaptureRelativeOrders(SpriteRenderer[] srs, out int[] relativeBias)
        {
            relativeBias = null;
            if (srs == null || srs.Length == 0) return;
            relativeBias = new int[srs.Length];
            int min = int.MaxValue;
            for (int i = 0; i < srs.Length; i++)
            {
                if (srs[i] == null) continue;
                if (srs[i].sortingOrder < min) min = srs[i].sortingOrder;
            }
            if (min == int.MaxValue) min = 0;
            for (int i = 0; i < srs.Length; i++)
                relativeBias[i] = srs[i] != null ? srs[i].sortingOrder - min : 0;
        }
    }
}
