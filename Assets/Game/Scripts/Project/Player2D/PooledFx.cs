using Game.CityMap;
using UnityEngine;

namespace Game.Player2D
{
    /// <summary>对象池特效：启用时重播粒子，到时回池；强制提到 Character 高层避免被地图挡住。</summary>
    public sealed class PooledFx : MonoBehaviour
    {
        public float DefaultLifetime = 1f;
        public int SortingOrder = CityMapSorting.OrderFx;

        ParticleSystem[] _particles;
        ParticleSystemRenderer[] _renderers;
        SpriteRenderer[] _sprites;

        void Awake()
        {
            Cache();
        }

        void Cache()
        {
            _particles = GetComponentsInChildren<ParticleSystem>(true);
            _renderers = GetComponentsInChildren<ParticleSystemRenderer>(true);
            _sprites = GetComponentsInChildren<SpriteRenderer>(true);
        }

        public void Play(float lifetime)
        {
            CancelInvoke(nameof(ReturnToPool));
            if (_particles == null || _particles.Length == 0)
                Cache();

            ApplySorting();

            for (int i = 0; i < _particles.Length; i++)
            {
                var ps = _particles[i];
                if (ps == null) continue;
                var main = ps.main;
                main.loop = false;
                // 2D 正交下保证按世界 XY 播
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.Play(true);
            }

            Invoke(nameof(ReturnToPool), Mathf.Max(0.05f, lifetime > 0f ? lifetime : DefaultLifetime));
        }

        void ApplySorting()
        {
            float y = transform.position.y;
            if (_renderers != null)
            {
                for (int i = 0; i < _renderers.Length; i++)
                {
                    var r = _renderers[i];
                    if (r == null) continue;
                    CityMapSorting.ApplyRenderer(r, SortingOrder, y);
                    r.sortingFudge = -10f;
                    // Billboard 在正交相机下仍可见
                    r.renderMode = ParticleSystemRenderMode.Billboard;
                }
            }

            CityMapSorting.ApplySprites(_sprites, SortingOrder, y);
        }

        void OnDisable()
        {
            CancelInvoke(nameof(ReturnToPool));
        }

        void ReturnToPool()
        {
            if (_particles != null)
            {
                for (int i = 0; i < _particles.Length; i++)
                {
                    if (_particles[i] != null)
                        _particles[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
            SimplePool.Despawn(gameObject);
        }
    }
}
