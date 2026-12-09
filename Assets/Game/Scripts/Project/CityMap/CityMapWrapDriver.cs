using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.CityMap
{
    /// <summary>
    /// 固定地图环绕：
    /// 1) 接近边界时，把对侧地块临时平移到镜头外侧衔接（不挪整图，避免闪烁）；
    /// 2) 真正越过 0 / MapSize 时再硬环绕整图，并用滞后防止来回抖。
    /// </summary>
    public sealed class CityMapWrapDriver : MonoBehaviour
    {
        public Transform Player;
        public Transform MapRoot;
        public Vector2 MapSize = new Vector2(1000f, 1000f);
        [Tooltip("地图内容西南角相对 MapRoot 的本地坐标")]
        public Vector2 LocalOrigin;

        [Tooltip("衔接带额外缓冲（加在半屏之外）")]
        public float LeadPadding = 36f;

        [Tooltip("硬环绕后，回到中间区域才允许再次环绕（相对地图边长比例）")]
        [Range(0.15f, 0.45f)]
        public float StableCenterFrac = 0.28f;

        /// <summary>地图发生硬环绕后回调（刷新裁剪）。</summary>
        public Action OnWrapped;

        struct SeamTarget
        {
            public Transform T;
            public Vector3 LocalFromRoot;
            public float Half;
        }

        readonly List<SeamTarget> _seams = new List<SeamTarget>(256);
        bool _stableX = true;
        bool _stableY = true;

        // 兼容旧字段（不再用于提前整图挪移）
        public float EdgeMargin;
        public float LeadCellPads = 1.25f;

        public void Configure(Transform player, Transform mapRoot, CityFixedMapInfo info)
        {
            Player = player;
            MapRoot = mapRoot;
            if (info != null)
            {
                MapSize = info.MapSize;
                LocalOrigin = info.LocalOrigin;
            }
            _stableX = true;
            _stableY = true;
        }

        public void SetSeamTargets(List<Transform> targets)
        {
            _seams.Clear();
            if (MapRoot == null || targets == null) return;
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                if (t == null) continue;
                float half = CityMapMetrics.UnitMeters * 1.6f;
                var lot = t.GetComponent<CityLotInstance>();
                if (lot != null)
                {
                    var size = CityMapMetrics.LotWorldSize(Mathf.Max(1, lot.CellsX), Mathf.Max(1, lot.CellsZ));
                    half = Mathf.Max(size.x, size.y) * 0.5f + CityMapMetrics.RoadWidth;
                }
                _seams.Add(new SeamTarget
                {
                    T = t,
                    LocalFromRoot = MapRoot.InverseTransformPoint(t.position),
                    Half = half
                });
            }
        }

        void LateUpdate()
        {
            if (Player == null || MapRoot == null) return;
            if (MapSize.x < 1f || MapSize.y < 1f) return;

            Vector3 worldOrigin = MapRoot.TransformPoint(new Vector3(LocalOrigin.x, LocalOrigin.y, 0f));
            Vector3 local = Player.position - worldOrigin;
            float w = MapSize.x;
            float h = MapSize.y;

            float leadX = ResolveLead(true);
            float leadY = ResolveLead(false);

            // 先做对侧衔接偏移（视觉），再硬环绕
            ApplySeamOffsets(local, w, h, leadX, leadY);

            float shiftX = 0f;
            float shiftY = 0f;

            // 硬环绕：真正越界才挪整图；滞后避免边界来回抖
            float stableBand = Mathf.Clamp(StableCenterFrac, 0.15f, 0.45f);
            if (local.x > w * stableBand && local.x < w * (1f - stableBand))
                _stableX = true;
            if (local.y > h * stableBand && local.y < h * (1f - stableBand))
                _stableY = true;

            if (_stableX)
            {
                if (local.x >= w) { shiftX = w; _stableX = false; }
                else if (local.x < 0f) { shiftX = -w; _stableX = false; }
            }
            if (_stableY)
            {
                if (local.y >= h) { shiftY = h; _stableY = false; }
                else if (local.y < 0f) { shiftY = -h; _stableY = false; }
            }

            if (shiftX == 0f && shiftY == 0f) return;

            MapRoot.position += new Vector3(shiftX, shiftY, 0f);
            // 硬环绕后清掉临时衔接偏移，恢复相对 MapRoot 的本地坐标
            ClearSeamOffsets();
            OnWrapped?.Invoke();
        }

        float ResolveLead(bool horizontal)
        {
            float halfView = 20f;
            var cam = Camera.main;
            if (cam != null && cam.orthographic)
            {
                halfView = horizontal
                    ? cam.orthographicSize * cam.aspect
                    : cam.orthographicSize;
            }
            float cellPad = Mathf.Max(0f, LeadCellPads) * CityMapMetrics.CellPitch;
            return halfView + Mathf.Max(0f, LeadPadding) + cellPad;
        }

        void ApplySeamOffsets(Vector3 playerLocal, float w, float h, float leadX, float leadY)
        {
            if (_seams.Count == 0 || MapRoot == null) return;

            bool nearRight = playerLocal.x > w - leadX;
            bool nearLeft = playerLocal.x < leadX;
            bool nearUp = playerLocal.y > h - leadY;
            bool nearDown = playerLocal.y < leadY;

            for (int i = 0; i < _seams.Count; i++)
            {
                var s = _seams[i];
                if (s.T == null) continue;

                Vector3 offset = Vector3.zero;
                float lx = s.LocalFromRoot.x - LocalOrigin.x;
                float ly = s.LocalFromRoot.y - LocalOrigin.y;

                // 玩家靠右：把左侧条带接到地图右侧外
                if (nearRight && lx < leadX + s.Half)
                    offset.x += w;
                // 玩家靠左：把右侧条带接到地图左侧外
                else if (nearLeft && lx > w - leadX - s.Half)
                    offset.x -= w;

                if (nearUp && ly < leadY + s.Half)
                    offset.y += h;
                else if (nearDown && ly > h - leadY - s.Half)
                    offset.y -= h;

                s.T.position = MapRoot.TransformPoint(s.LocalFromRoot + offset);
            }
        }

        void ClearSeamOffsets()
        {
            if (MapRoot == null) return;
            for (int i = 0; i < _seams.Count; i++)
            {
                var s = _seams[i];
                if (s.T == null) continue;
                s.T.position = MapRoot.TransformPoint(s.LocalFromRoot);
            }
        }
    }
}
