using UnityEngine;

namespace Game.CityMap
{
    /// <summary>
    /// 固定地图环绕：玩家走出边界时平移地图根，使另一侧拼过来，形成无限循环。
    /// </summary>
    public sealed class CityMapWrapDriver : MonoBehaviour
    {
        public Transform Player;
        public Transform MapRoot;
        public Vector2 MapSize = new Vector2(1000f, 1000f);
        [Tooltip("地图内容西南角相对 MapRoot 的本地坐标")]
        public Vector2 LocalOrigin;

        [Tooltip("提前挪图的缓冲，避免贴边闪一下")]
        public float EdgeMargin;

        void LateUpdate()
        {
            if (Player == null || MapRoot == null) return;
            if (MapSize.x < 1f || MapSize.y < 1f) return;

            // 玩家相对地图内容西南角的局部坐标
            Vector3 worldOrigin = MapRoot.TransformPoint(new Vector3(LocalOrigin.x, LocalOrigin.y, 0f));
            Vector3 local = Player.position - worldOrigin;

            float w = MapSize.x;
            float h = MapSize.y;
            float margin = Mathf.Max(0f, EdgeMargin);

            float shiftX = 0f;
            float shiftY = 0f;

            if (local.x >= w - margin) shiftX = w;
            else if (local.x < margin) shiftX = -w;

            if (local.y >= h - margin) shiftY = h;
            else if (local.y < margin) shiftY = -h;

            if (shiftX == 0f && shiftY == 0f) return;

            MapRoot.position += new Vector3(shiftX, shiftY, 0f);
        }

        public void Configure(Transform player, Transform mapRoot, CityFixedMapInfo info)
        {
            Player = player;
            MapRoot = mapRoot;
            if (info != null)
            {
                MapSize = info.MapSize;
                LocalOrigin = info.LocalOrigin;
            }
        }
    }
}
