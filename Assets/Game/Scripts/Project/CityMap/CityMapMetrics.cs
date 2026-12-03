using UnityEngine;

namespace Game.CityMap
{
    /// <summary>
    /// 2D 城市比例尺（XY 平面，Z 仅用于排序偏移）。
    /// 设计单位 1 = 25 世界单位；地块之间隔马路。
    /// </summary>
    public static class CityMapMetrics
    {
        public const float UnitMeters = 25f;
        public const float RoadWidth = 12f;
        public const float CorridorWidth = 3f;

        /// <summary>相邻 1x1 地块原点间距 = 地块宽 + 马路宽。</summary>
        public static float CellPitch => UnitMeters + RoadWidth;

        public static Vector2Int LotCells(CityLotSize size)
        {
            switch (size)
            {
                case CityLotSize.Lot1x1: return new Vector2Int(1, 1);
                case CityLotSize.Lot2x1: return new Vector2Int(2, 1);
                case CityLotSize.Lot1x2: return new Vector2Int(1, 2);
                case CityLotSize.Lot2x2: return new Vector2Int(2, 2);
                case CityLotSize.Lot3x1: return new Vector2Int(3, 1);
                case CityLotSize.Lot1x3: return new Vector2Int(1, 3);
                default: return new Vector2Int(1, 1);
            }
        }

        public static CityLotSize LotSizeFromCells(int w, int h)
        {
            if (w == 3 && h == 1) return CityLotSize.Lot3x1;
            if (w == 1 && h == 3) return CityLotSize.Lot1x3;
            if (w == 2 && h == 2) return CityLotSize.Lot2x2;
            if (w == 2 && h == 1) return CityLotSize.Lot2x1;
            if (w == 1 && h == 2) return CityLotSize.Lot1x2;
            return CityLotSize.Lot1x1;
        }

        /// <summary>地块世界尺寸（多格时内部路缝并入地块）。x=宽，y=高（原 3D 的 z）。</summary>
        public static Vector2 LotWorldSize(int cellsX, int cellsY)
        {
            float x = cellsX * UnitMeters + Mathf.Max(0, cellsX - 1) * RoadWidth;
            float y = cellsY * UnitMeters + Mathf.Max(0, cellsY - 1) * RoadWidth;
            return new Vector2(x, y);
        }

        public static Vector2 LotSize(CityLotSize size)
        {
            var c = LotCells(size);
            return LotWorldSize(c.x, c.y);
        }

        /// <summary>格子 (gx,gy) 的西南角世界坐标。</summary>
        public static Vector3 CellOrigin(int gx, int gy)
        {
            return new Vector3(gx * CellPitch, gy * CellPitch, 0f);
        }

        /// <summary>地块中心世界坐标。</summary>
        public static Vector3 LotCenter(int gx, int gy, int cellsX, int cellsY)
        {
            var origin = CellOrigin(gx, gy);
            var size = LotWorldSize(cellsX, cellsY);
            return origin + new Vector3(size.x * 0.5f, size.y * 0.5f, 0f);
        }

        public static Vector2Int WorldToCell(Vector3 world)
        {
            return new Vector2Int(
                Mathf.FloorToInt(world.x / CellPitch),
                Mathf.FloorToInt(world.y / CellPitch));
        }

        /// <summary>玩家在某地块内的归一化进度 (0~1)。</summary>
        public static Vector2 LotLocal01(Vector3 world, int gx, int gy, int cellsX, int cellsY)
        {
            var origin = CellOrigin(gx, gy);
            var size = LotWorldSize(cellsX, cellsY);
            float lx = size.x > 0.01f ? (world.x - origin.x) / size.x : 0f;
            float ly = size.y > 0.01f ? (world.y - origin.y) / size.y : 0f;
            return new Vector2(Mathf.Clamp01(lx), Mathf.Clamp01(ly));
        }

        public static Vector2 BuildingSize(CityBuildingFootprint footprint)
        {
            switch (footprint)
            {
                case CityBuildingFootprint.B1x1:
                    return new Vector2(UnitMeters - CorridorWidth, UnitMeters - CorridorWidth);
                case CityBuildingFootprint.B2x1:
                    return new Vector2(UnitMeters * 2f - CorridorWidth, UnitMeters - CorridorWidth);
                case CityBuildingFootprint.B1x2:
                    return new Vector2(UnitMeters - CorridorWidth, UnitMeters * 2f - CorridorWidth);
                case CityBuildingFootprint.B2x2:
                    return new Vector2(UnitMeters * 2f - CorridorWidth, UnitMeters * 2f - CorridorWidth);
                case CityBuildingFootprint.B3x1:
                    return new Vector2(UnitMeters * 3f - CorridorWidth, UnitMeters - CorridorWidth);
                case CityBuildingFootprint.B1x3:
                    return new Vector2(UnitMeters - CorridorWidth, UnitMeters * 3f - CorridorWidth);
                default:
                    return new Vector2(UnitMeters - CorridorWidth, UnitMeters - CorridorWidth);
            }
        }

        public static Vector2 TwinBuildingSizeOn2x1()
        {
            float usable = UnitMeters * 2f - CorridorWidth;
            float each = (usable - CorridorWidth) * 0.5f;
            return new Vector2(each, UnitMeters - CorridorWidth);
        }

        public static Vector2 TwinBuildingSizeOn1x2()
        {
            float usable = UnitMeters * 2f - CorridorWidth;
            float each = (usable - CorridorWidth) * 0.5f;
            return new Vector2(UnitMeters - CorridorWidth, each);
        }
    }

    public enum CityLotSize
    {
        Lot1x1 = 0,
        Lot2x1 = 1,
        Lot1x2 = 2,
        Lot2x2 = 3,
        Lot3x1 = 4,
        Lot1x3 = 5,
    }

    public enum CityBuildingFootprint
    {
        B1x1 = 0,
        B2x1 = 1,
        B1x2 = 2,
        B2x2 = 3,
        B3x1 = 4,
        B1x3 = 5,
    }

    public enum CityLot2x2Layout
    {
        Four1x1 = 0,
        Three1x1PlusFacility = 1,
        Two2x1 = 2,
        Two1x2 = 3,
        OneLarge2x2 = 4,
    }

    public enum CityBlockKind
    {
        LotPad = 0,
        Road = 1,
        Corridor = 2,
        Building = 3,
        OpenFacility = 4,
    }
}
