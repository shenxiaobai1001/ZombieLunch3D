using System.Collections;
using System.Collections.Generic;
using Game.CityMap;
using Game.Plant;
using Game.Player2D;
using Game.Zombie;
using UnityEngine;

namespace Game.BarrageFunc
{
    /// <summary>
    /// 弹幕「随机轰炸」：连续发射 Shell，落地生成 ShellBoom，只炸僵尸。
    /// </summary>
    public sealed class BarrageShellBombardment : MonoBehaviour
    {
        public const string ShellPrefabKey = "Game/Item/Shell";
        public const string BoomPrefabKey = "Game/Item/ShellBoom";
        public const string SfxFly = "Mod/daodan";
        public const string SfxBoom = "Game/Plant/explosion";

        public static BarrageShellBombardment Instance { get; private set; }

        public int ShellCount = 15;
        public float Interval = 0.25f;
        public float Damage = 4f;
        public float BlastRadius = 2.6f;
        public float FlightMin = 0.55f;
        public float FlightMax = 0.95f;
        public float BoomFxScale = 1.15f;
        public float BoomAnimFps = 16f;
        public float LandClearRadius = 0.45f;

        GameObject _shellPrefab;
        GameObject _boomPrefab;
        readonly List<Vector2> _landCandidates = new List<Vector2>(256);
        readonly List<Vector2> _recentLands = new List<Vector2>(16);
        readonly Collider2D[] _overlapBuf = new Collider2D[24];
        int _burstIndex;
        int _burstTotal;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static BarrageShellBombardment Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("BarrageShellBombardment");
            return go.AddComponent<BarrageShellBombardment>();
        }

        /// <summary>触发一轮随机轰炸（不等待结束即返回）。</summary>
        public void StartBombardment(int count = -1, float interval = -1f)
        {
            if (!EnsurePrefabs())
            {
                Debug.LogError("[ShellBomb] 预制体缺失，无法轰炸");
                return;
            }
            int n = count > 0 ? count : ShellCount;
            float gap = interval > 0f ? interval : Interval;
            StartCoroutine(CoBombard(n, gap));
        }

        IEnumerator CoBombard(int count, float interval)
        {
            _recentLands.Clear();
            _burstTotal = Mathf.Max(1, count);
            for (int i = 0; i < count; i++)
            {
                _burstIndex = i;
                FireOne();
                if (i < count - 1)
                    yield return new WaitForSeconds(interval);
            }
        }

        void FireOne()
        {
            if (!TryPickLanding(out Vector2 land))
            {
                Debug.LogWarning("[ShellBomb] 未找到合法落点（道路/空地块）");
                return;
            }

            _recentLands.Add(land);
            if (_recentLands.Count > 12)
                _recentLands.RemoveAt(0);

            if (!TryPickSpawn(land, out Vector2 spawn))
                spawn = land + new Vector2(Random.Range(-6f, 6f), Random.Range(14f, 22f));

            float flight = Random.Range(FlightMin, FlightMax);
            var go = SimplePool.Spawn(_shellPrefab, new Vector3(spawn.x, spawn.y, 0f), Quaternion.identity);
            if (go == null) return;

            var missile = go.GetComponent<ShellMissile>();
            if (missile == null) missile = go.AddComponent<ShellMissile>();

            Sound.PlaySound(SfxFly, show_warn_log: false);
            missile.Launch(spawn, land, flight, OnShellLand);
        }

        void OnShellLand(Vector2 land)
        {
            SpawnBoomFx(land);
            Sound.PlaySound(SfxBoom, show_warn_log: false);

            if (ZombieManager.Instance != null)
                ZombieManager.Instance.ApplyDamageToNormalInRadius(land, BlastRadius, Damage);
        }

        void SpawnBoomFx(Vector2 pos)
        {
            if (_boomPrefab == null) return;
            var go = SimplePool.Spawn(_boomPrefab, new Vector3(pos.x, pos.y, 0f), Quaternion.identity);
            if (go == null) return;

            var fx = go.GetComponent<PlantBoomFx>();
            if (fx == null) fx = go.AddComponent<PlantBoomFx>();

            Sprite[] frames = null;
            var src = _boomPrefab.GetComponent<PlantBoomFx>();
            if (src != null && src.Frames != null && src.Frames.Length > 0)
                frames = src.Frames;
            else if (fx.Frames != null && fx.Frames.Length > 0)
                frames = fx.Frames;

            fx.Play(pos, frames, BoomAnimFps, BoomFxScale);
        }

        bool EnsurePrefabs()
        {
            if (_shellPrefab == null)
                _shellPrefab = TryLoad(ShellPrefabKey);
            if (_boomPrefab == null)
                _boomPrefab = TryLoad(BoomPrefabKey);

            if (_shellPrefab != null)
                SimplePool.Preload(_shellPrefab, 16);
            if (_boomPrefab != null)
                SimplePool.Preload(_boomPrefab, 16);

            return _shellPrefab != null && _boomPrefab != null;
        }

        static GameObject TryLoad(string key)
        {
            try { return Loaded.Load<GameObject>(key); }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[ShellBomb] Loaded 失败 {key}: {e.Message}");
                return null;
            }
        }

        bool TryPickLanding(out Vector2 land)
        {
            land = default;
            GetCameraBounds(out Vector2 min, out Vector2 max, inset: 0.8f);
            CollectLandingCandidates(min, max);
            if (_landCandidates.Count == 0) return false;

            // 按发序把屏幕均分成竖条，强制左右铺开，避免全堆左侧
            int total = Mathf.Max(1, _burstTotal);
            int idx = Mathf.Clamp(_burstIndex, 0, total - 1);
            float bandW = (max.x - min.x) / total;
            float bandMinX = min.x + bandW * idx;
            float bandMaxX = bandMinX + bandW;
            // 条带略放宽，避免条内无路可落
            float softMinX = bandMinX - bandW * 0.35f;
            float softMaxX = bandMaxX + bandW * 0.35f;

            if (TryPickInXRange(softMinX, softMaxX, min.y, max.y, out land))
                return true;
            if (TryPickInXRange(min.x, max.x, min.y, max.y, out land))
                return true;

            // 最后兜底：任意未挡建筑候选
            for (int i = 0; i < _landCandidates.Count; i++)
            {
                Vector2 cand = _landCandidates[i];
                if (IsBlocked(cand, LandClearRadius)) continue;
                land = cand;
                return true;
            }
            return false;
        }

        bool TryPickInXRange(float x0, float x1, float y0, float y1, out Vector2 land)
        {
            land = default;
            const float minSep = 2.2f;
            const float minSepSq = minSep * minSep;

            for (int attempt = 0; attempt < 40; attempt++)
            {
                Vector2 cand = _landCandidates[Random.Range(0, _landCandidates.Count)];
                if (cand.x < x0 || cand.x > x1 || cand.y < y0 || cand.y > y1) continue;
                if (IsBlocked(cand, LandClearRadius)) continue;
                if (TooCloseToRecent(cand, minSepSq)) continue;
                land = cand;
                return true;
            }

            // 在目标竖条内对候选做微抖再试
            for (int i = 0; i < _landCandidates.Count; i++)
            {
                Vector2 baseP = _landCandidates[i];
                if (baseP.x < x0 - 4f || baseP.x > x1 + 4f) continue;
                for (int j = 0; j < 4; j++)
                {
                    Vector2 cand = new Vector2(
                        Mathf.Clamp(baseP.x + Random.Range(-3f, 3f), x0, x1),
                        Mathf.Clamp(baseP.y + Random.Range(-3f, 3f), y0, y1));
                    if (IsBlocked(cand, LandClearRadius)) continue;
                    if (TooCloseToRecent(cand, minSepSq)) continue;
                    land = cand;
                    return true;
                }
            }
            return false;
        }

        bool TooCloseToRecent(Vector2 p, float minSepSq)
        {
            for (int i = 0; i < _recentLands.Count; i++)
            {
                if ((p - _recentLands[i]).sqrMagnitude < minSepSq)
                    return true;
            }
            return false;
        }

        void CollectLandingCandidates(Vector2 min, Vector2 max)
        {
            _landCandidates.Clear();
            var markers = Object.FindObjectsOfType<CityBlockMarker>();
            for (int i = 0; i < markers.Length; i++)
            {
                var m = markers[i];
                if (m == null) continue;

                if (m.Kind == CityBlockKind.Road)
                {
                    // 用渲染包围盒在整条路上撒点，避免只取中心导致偏一侧
                    if (!TryGetMarkerBounds(m, out Bounds b))
                    {
                        Vector2 p = m.transform.position;
                        if (!InBounds(p, min, max)) continue;
                        _landCandidates.Add(p);
                        continue;
                    }
                    if (b.max.x < min.x || b.min.x > max.x || b.max.y < min.y || b.min.y > max.y)
                        continue;

                    float x0 = Mathf.Max(b.min.x, min.x);
                    float x1 = Mathf.Min(b.max.x, max.x);
                    float y0 = Mathf.Max(b.min.y, min.y);
                    float y1 = Mathf.Min(b.max.y, max.y);
                    int samples = Mathf.Clamp(Mathf.RoundToInt((x1 - x0) * (y1 - y0) / 8f), 4, 18);
                    for (int k = 0; k < samples; k++)
                    {
                        _landCandidates.Add(new Vector2(
                            Random.Range(x0, x1),
                            Random.Range(y0, y1)));
                    }
                }
                else if (m.Kind == CityBlockKind.LotPad)
                {
                    Vector2 p = m.transform.position;
                    Vector2 size = CityMapMetrics.LotSize(m.LotSize);
                    float halfX = size.x * 0.5f;
                    float halfY = size.y * 0.5f;
                    if (p.x + halfX < min.x || p.x - halfX > max.x) continue;
                    if (p.y + halfY < min.y || p.y - halfY > max.y) continue;

                    // 地块内均匀撒点（建筑检测在选取时做）
                    float insetX = Mathf.Max(0.8f, halfX * 0.85f);
                    float insetY = Mathf.Max(0.8f, halfY * 0.85f);
                    int samples = Mathf.Clamp(Mathf.RoundToInt(size.x * size.y / 40f), 6, 24);
                    for (int k = 0; k < samples; k++)
                    {
                        Vector2 j = p + new Vector2(
                            Random.Range(-insetX, insetX),
                            Random.Range(-insetY, insetY));
                        if (!InBounds(j, min, max)) continue;
                        _landCandidates.Add(j);
                    }
                }
            }

            if (_landCandidates.Count > 400)
                _landCandidates.RemoveRange(400, _landCandidates.Count - 400);
        }

        static bool TryGetMarkerBounds(CityBlockMarker m, out Bounds b)
        {
            b = default;
            if (m == null) return false;
            var sr = m.GetComponentInChildren<SpriteRenderer>();
            if (sr != null && sr.sprite != null)
            {
                b = sr.bounds;
                return b.size.sqrMagnitude > 0.01f;
            }
            var col = m.GetComponentInChildren<Collider2D>();
            if (col != null)
            {
                b = col.bounds;
                return b.size.sqrMagnitude > 0.01f;
            }
            return false;
        }

        bool TryPickSpawn(Vector2 land, out Vector2 spawn)
        {
            spawn = default;
            var cam = Camera.main;
            if (cam == null || !cam.orthographic) return false;

            float halfH = cam.orthographicSize;
            float halfW = halfH * Mathf.Max(0.1f, cam.aspect);
            Vector3 c = cam.transform.position;
            float top = c.y + halfH;

            // 屏幕顶边全宽随机生成，再带一点侧向偏移，飞向落点
            float spawnX = Random.Range(c.x - halfW * 0.95f, c.x + halfW * 0.95f);
            // 按落点条带略偏，保证轨迹斜切入屏
            spawnX = Mathf.Lerp(spawnX, land.x + Random.Range(-8f, 8f), 0.45f);
            spawnX = Mathf.Clamp(spawnX, c.x - halfW * 1.15f, c.x + halfW * 1.15f);
            spawn = new Vector2(spawnX, top + Random.Range(2.5f, 9f));
            return true;
        }

        bool IsBlocked(Vector2 pos, float radius)
        {
            if (ZombieManager.Instance != null && ZombieManager.Instance.IsBlockedByBuilding(pos, radius))
                return true;
            // ZombieManager 未就绪时用本地检测
            float r = Mathf.Max(0.12f, radius);
            int n = Physics2D.OverlapCircleNonAlloc(pos, r, _overlapBuf);
            for (int i = 0; i < n; i++)
            {
                var col = _overlapBuf[i];
                if (col == null || !col.enabled || col.isTrigger) continue;
                if (!col.TryGetComponent(out CityBlockMarker marker))
                    marker = col.GetComponentInParent<CityBlockMarker>();
                if (marker != null && marker.Kind == CityBlockKind.Building)
                    return true;
            }
            return false;
        }

        static void GetCameraBounds(out Vector2 min, out Vector2 max, float inset)
        {
            var cam = Camera.main;
            if (cam == null || !cam.orthographic)
            {
                Vector2 p = Vector2.zero;
                var player = Object.FindObjectOfType<Player2DController>();
                if (player != null) p = player.transform.position;
                min = p - new Vector2(16f, 10f);
                max = p + new Vector2(16f, 10f);
                return;
            }
            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;
            Vector3 c = cam.transform.position;
            min = new Vector2(c.x - halfW + inset, c.y - halfH + inset);
            max = new Vector2(c.x + halfW - inset, c.y + halfH - inset);
        }

        static bool InBounds(Vector2 p, Vector2 min, Vector2 max)
        {
            return p.x >= min.x && p.x <= max.x && p.y >= min.y && p.y <= max.y;
        }
    }
}
