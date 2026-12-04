using UnityEngine;

namespace Game.CityMap
{
    /// <summary>挂在固定地图根上：世界尺寸、种子、环绕信息。</summary>
    public sealed class CityFixedMapInfo : MonoBehaviour
    {
        [Tooltip("地图世界尺寸（宽×高，米）")]
        public Vector2 MapSize = new Vector2(1000f, 1000f);

        [Tooltip("西南角相对本节点的本地偏移（内容从该点铺开）")]
        public Vector2 LocalOrigin;

        public int Seed;
        public int CellsX;
        public int CellsY;
        public string SourceNote;
    }
}
