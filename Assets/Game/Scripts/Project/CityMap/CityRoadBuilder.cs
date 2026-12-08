using UnityEngine;

namespace Game.CityMap
{
    /// <summary>
    /// 用 Assets/Model/Sprites/Build/road 精灵代码拼马路（弃用 Roads/ 预制体）。
    /// zebra：路口尽头；往右走尽头旋转 180。centerLine：部分长路中段。road1~3：路口与无中线路段。
    /// </summary>
    public static class CityRoadBuilder
    {
        public const string SpriteDir = "Assets/Model/Sprites/Build/road";

        public enum Axis
        {
            Horizontal,
            Vertical,
            Intersection,
        }

        static Sprite _centerLine, _zebra, _road1, _road2, _road3;
        static bool _loaded;

        public static void InvalidateCache()
        {
            _loaded = false;
            _centerLine = _zebra = _road1 = _road2 = _road3 = null;
        }

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            _centerLine = LoadSprite("centerLine.png");
            _zebra = LoadSprite("zebra crossing.png");
            _road1 = LoadSprite("road1.png");
            _road2 = LoadSprite("road2.png");
            _road3 = LoadSprite("road3.png");
        }

        static Sprite LoadSprite(string fileName)
        {
#if UNITY_EDITOR
            var fromEditor = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteDir}/{fileName}");
            if (fromEditor != null) return fromEditor;
#endif
            try
            {
                // 若打进 Yoo：Textures 下相对路径（可选）
                var fromYoo = Loaded.Load<Sprite>($"Build/road/{System.IO.Path.GetFileNameWithoutExtension(fileName)}");
                if (fromYoo != null) return fromYoo;
            }
            catch { /* Yoo 未就绪 */ }

            return null;
        }

        /// <summary>
        /// 在 worldCenter 生成一整段马路根节点（内部按 12m 格拼 tile）。
        /// </summary>
        public static GameObject Build(
            Transform parent,
            string name,
            Vector3 worldCenter,
            Vector2 size,
            Axis axis,
            System.Random rng,
            bool solidColorFallback,
            Color fallbackColor)
        {
            EnsureLoaded();

            if (!HasAnySprite())
            {
                if (!solidColorFallback) return null;
                var quad = CityMapSpriteUtil.CreateSpriteQuad(
                    parent, name, size, fallbackColor, worldCenter,
                    CityMapSorting.LayerRoad, CityMapSorting.OrderRoad,
                    worldSpace: true, addCollider: false);
                TagRoad(quad);
                return quad;
            }

            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = worldCenter;
            TagRoad(root);

            float road = CityMapMetrics.RoadWidth;

            if (axis == Axis.Intersection
                || (Mathf.Abs(size.x - road) < 0.5f && Mathf.Abs(size.y - road) < 0.5f))
            {
                AddTile(root.transform, Vector3.zero, road, road, PickPlain(rng), 0f, CityMapSorting.OrderRoad);
                return root;
            }

            bool horiz = axis == Axis.Horizontal || size.x >= size.y * 1.2f;
            float length = horiz ? Mathf.Max(0.01f, size.x) : Mathf.Max(0.01f, size.y);
            int count = Mathf.Max(1, Mathf.RoundToInt(length / road));
            // 够长时至少两端斑马
            if (length > road * 1.25f) count = Mathf.Max(2, count);
            float tileLen = length / count;

            // 不必每条都带中线；长路中段约一半用 centerLine
            bool useCenterLine = count >= 3 && rng != null && rng.NextDouble() < 0.5;

            for (int i = 0; i < count; i++)
            {
                float along = -length * 0.5f + tileLen * (i + 0.5f);
                Vector3 local = horiz ? new Vector3(along, 0f, 0f) : new Vector3(0f, along, 0f);
                float worldW = horiz ? tileLen : road;
                float worldH = horiz ? road : tileLen;

                Sprite sp;
                float rotZ;
                int order = CityMapSorting.OrderRoad;

                // 不足 3 块相连时不用斑马线，避免短路段斑马过密
                bool useZebra = count >= 3;
                bool isStart = useZebra && i == 0;
                bool isEnd = useZebra && i == count - 1;
                if (isStart || isEnd)
                {
                    sp = _zebra != null ? _zebra : PickPlain(rng);
                    // 默认朝左（西）；往右走尽头转 180。竖路：南端 90、北端 -90
                    if (horiz)
                        rotZ = isStart ? 0f : 180f;
                    else
                        rotZ = isStart ? 90f : -90f;
                    order = CityMapSorting.OrderRoad + 1;
                }
                else if (useCenterLine && _centerLine != null)
                {
                    sp = _centerLine;
                    // centerLine 默认横向；竖向马路旋转 90°
                    rotZ = horiz ? 0f : 90f;
                }
                else
                {
                    sp = PickPlain(rng);
                    rotZ = 0f;
                }

                AddTile(root.transform, local, worldW, worldH, sp, rotZ, order);
            }

            return root;
        }

        /// <summary>根据 size 推断轴向（路口 / 横 / 竖）。</summary>
        public static Axis AxisFromSize(Vector2 size)
        {
            float road = CityMapMetrics.RoadWidth;
            if (Mathf.Abs(size.x - road) < 0.5f && Mathf.Abs(size.y - road) < 0.5f)
                return Axis.Intersection;
            if (size.x >= size.y * 1.2f) return Axis.Horizontal;
            if (size.y >= size.x * 1.2f) return Axis.Vertical;
            return Axis.Intersection;
        }

        static bool HasAnySprite()
        {
            return _centerLine != null || _zebra != null
                   || _road1 != null || _road2 != null || _road3 != null;
        }

        static Sprite PickPlain(System.Random rng)
        {
            Sprite[] pool = { _road1, _road2, _road3 };
            int available = 0;
            for (int i = 0; i < pool.Length; i++)
                if (pool[i] != null) available++;
            if (available == 0)
                return _centerLine != null ? _centerLine : _zebra;

            int pick = rng != null ? rng.Next(available) : 0;
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] == null) continue;
                if (pick-- == 0) return pool[i];
            }
            return pool[0];
        }

        static void AddTile(
            Transform parent, Vector3 localPos, float worldW, float worldH,
            Sprite sp, float rotZ, int sortingOrder)
        {
            if (sp == null) return;

            var go = new GameObject(sp.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, 0f, rotZ);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.drawMode = SpriteDrawMode.Simple;
            sr.sortingLayerName = CityMapSorting.LayerRoad;
            sr.sortingOrder = sortingOrder;
            sr.allowOcclusionWhenDynamic = false;

            float sx = Mathf.Max(0.01f, sp.bounds.size.x);
            float sy = Mathf.Max(0.01f, sp.bounds.size.y);
            // 90/270° 时本地 X→世界 Y，缩放对调以保持目标宽高
            float absZ = Mathf.Abs(Mathf.Repeat(rotZ, 180f));
            bool swapAxes = Mathf.Abs(absZ - 90f) < 1f;
            if (swapAxes)
                go.transform.localScale = new Vector3(worldH / sx, worldW / sy, 1f);
            else
                go.transform.localScale = new Vector3(worldW / sx, worldH / sy, 1f);
        }

        static void TagRoad(GameObject go)
        {
            if (go == null) return;
            var marker = go.GetComponent<CityBlockMarker>();
            if (marker == null) marker = go.AddComponent<CityBlockMarker>();
            marker.Kind = CityBlockKind.Road;
        }
    }
}
