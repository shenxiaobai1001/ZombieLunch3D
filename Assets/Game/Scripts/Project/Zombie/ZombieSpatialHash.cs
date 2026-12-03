using System.Collections.Generic;
using UnityEngine;

namespace Game.Zombie
{
    /// <summary>均匀网格空间哈希，用于分离与子弹邻域查询。</summary>
    public sealed class ZombieSpatialHash
    {
        readonly float _cellSize;
        readonly float _inv;
        readonly Dictionary<long, List<int>> _cells = new Dictionary<long, List<int>>(1024);
        readonly List<int> _query = new List<int>(64);

        public ZombieSpatialHash(float cellSize = 1.5f)
        {
            _cellSize = Mathf.Max(0.25f, cellSize);
            _inv = 1f / _cellSize;
        }

        public void Clear()
        {
            foreach (var kv in _cells)
                kv.Value.Clear();
        }

        public void Insert(int index, Vector2 pos)
        {
            long key = Key(pos);
            if (!_cells.TryGetValue(key, out var list))
            {
                list = new List<int>(8);
                _cells[key] = list;
            }
            list.Add(index);
        }

        public List<int> QueryRadius(Vector2 pos, float radius)
        {
            _query.Clear();
            int r = Mathf.CeilToInt(radius * _inv);
            int cx = Mathf.FloorToInt(pos.x * _inv);
            int cy = Mathf.FloorToInt(pos.y * _inv);
            for (int y = cy - r; y <= cy + r; y++)
            for (int x = cx - r; x <= cx + r; x++)
            {
                long key = ((long)x << 32) ^ (uint)y;
                if (!_cells.TryGetValue(key, out var list)) continue;
                for (int i = 0; i < list.Count; i++)
                    _query.Add(list[i]);
            }
            return _query;
        }

        long Key(Vector2 pos)
        {
            int x = Mathf.FloorToInt(pos.x * _inv);
            int y = Mathf.FloorToInt(pos.y * _inv);
            return ((long)x << 32) ^ (uint)y;
        }
    }
}
