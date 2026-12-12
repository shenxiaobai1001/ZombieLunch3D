using Game.CityMap;
using Game.Player2D;
using Game.UI;
using UnityEngine;

namespace Game.Plant
{
    /// <summary>
    /// 向日葵掉落的小太阳：弹出 → 落地 → 静止 1 秒 → 飞向 UINack/tx_price 并加阳光。
    /// </summary>
    public sealed class PlantSunPickup : MonoBehaviour
    {
        public SpriteRenderer Renderer;
        public Sprite[] Frames = System.Array.Empty<Sprite>();
        public float AnimFps = 12f;
        public int SunValue = 25;

        [Header("弹出")]
        public float PopSpeedMin = 5.5f;
        public float PopSpeedMax = 8.5f;
        public float Gravity = 18f;
        public float StartScale = 0.25f;
        public float EndScale = 1f;
        public float GrowDuration = 0.35f;

        [Header("归位")]
        public float GroundWait = 1f;
        public float FlyDuration = 0.55f;

        enum Phase : byte { Launch, Wait, Fly, Done }

        Phase _phase;
        Vector2 _vel;
        float _groundY;
        float _animTime;
        float _phaseT;
        float _growT;
        int _lastFrame = -1;
        bool _dead;
        Vector3 _flyFrom;
        Vector3 _flyTo;

        public void Launch(Vector2 origin, int sunValue, Sprite[] frames, float animFps = 12f)
        {
            SunValue = Mathf.Max(1, sunValue);
            Frames = frames ?? System.Array.Empty<Sprite>();
            AnimFps = Mathf.Max(1f, animFps);
            EnsureRenderer();

            transform.position = origin;
            float ang = Random.Range(50f, 130f) * Mathf.Deg2Rad;
            float spd = Random.Range(PopSpeedMin, PopSpeedMax);
            _vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * spd;
            _groundY = origin.y + Random.Range(-0.15f, 0.35f);
            _phase = Phase.Launch;
            _phaseT = 0f;
            _growT = 0f;
            _animTime = 0f;
            _lastFrame = -1;
            _dead = false;
            transform.localScale = Vector3.one * StartScale;
            SampleFrame();
            ApplySorting();
        }

        void OnEnable()
        {
            _dead = false;
        }

        void EnsureRenderer()
        {
            if (Renderer == null)
                Renderer = GetComponentInChildren<SpriteRenderer>();
            if (Renderer == null)
                Renderer = gameObject.AddComponent<SpriteRenderer>();
        }

        void Update()
        {
            if (_dead) return;
            float dt = Time.deltaTime;
            _animTime += dt;
            SampleFrame();

            switch (_phase)
            {
                case Phase.Launch:
                    TickLaunch(dt);
                    break;
                case Phase.Wait:
                    _phaseT += dt;
                    if (_phaseT >= GroundWait)
                        BeginFly();
                    break;
                case Phase.Fly:
                    TickFly(dt);
                    break;
            }
        }

        void TickLaunch(float dt)
        {
            _growT += dt;
            float g = Mathf.Clamp01(_growT / Mathf.Max(0.01f, GrowDuration));
            float scale = Mathf.Lerp(StartScale, EndScale, g);
            transform.localScale = Vector3.one * scale;

            _vel.y -= Gravity * dt;
            var p = (Vector2)transform.position + _vel * dt;
            if (p.y <= _groundY && _vel.y <= 0f)
            {
                p.y = _groundY;
                _vel = Vector2.zero;
                transform.position = p;
                transform.localScale = Vector3.one * EndScale;
                _phase = Phase.Wait;
                _phaseT = 0f;
                ApplySorting();
                return;
            }

            transform.position = p;
            ApplySorting();
        }

        void BeginFly()
        {
            _phase = Phase.Fly;
            _phaseT = 0f;
            _flyFrom = transform.position;
            _flyTo = ResolveUiWorldTarget(_flyFrom);
        }

        void TickFly(float dt)
        {
            _phaseT += dt;
            float u = Mathf.Clamp01(_phaseT / Mathf.Max(0.01f, FlyDuration));
            float e = 1f - Mathf.Pow(1f - u, 3f);
            transform.position = Vector3.LerpUnclamped(_flyFrom, _flyTo, e);
            float s = Mathf.Lerp(EndScale, EndScale * 0.35f, e);
            transform.localScale = Vector3.one * s;
            ApplySorting();
            if (u < 1f) return;
            Collect();
        }

        void Collect()
        {
            if (_dead) return;
            _dead = true;
            if (Player2DStats.Instance != null)
                Player2DStats.Instance.AddSun(SunValue);
            if (PlantManager.Instance != null)
                PlantManager.Instance.PlaySunCollectSfx();
            SimplePool.Despawn(gameObject);
        }

        static Vector3 ResolveUiWorldTarget(Vector3 fallback)
        {
            Vector3 screen = default;
            bool ok = false;
            if (UINack.Instance != null)
                ok = UINack.Instance.TryGetSunTargetScreenPos(out screen);
            if (!ok && UIPlayerState.Instance != null)
                ok = UIPlayerState.Instance.TryGetSunIconScreenPos(out screen);
            if (ok)
            {
                var cam = Camera.main;
                if (cam != null)
                {
                    float z = Mathf.Abs(cam.transform.position.z);
                    var w = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, z));
                    return new Vector3(w.x, w.y, 0f);
                }
            }
            return fallback + Vector3.up * 2f;
        }

        void SampleFrame()
        {
            if (Renderer == null || Frames == null || Frames.Length == 0) return;
            int n = Frames.Length;
            int idx = Mathf.Clamp(Mathf.FloorToInt((_animTime * AnimFps) % n), 0, n - 1);
            if (idx == _lastFrame) return;
            _lastFrame = idx;
            Renderer.sprite = Frames[idx];
        }

        void ApplySorting()
        {
            if (Renderer == null) return;
            CityMapSorting.ApplySprite(Renderer, CityMapSorting.OrderFx, transform.position.y);
        }
    }
}
