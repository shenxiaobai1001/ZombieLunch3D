using Game.CityMap;
using UnityEngine;

namespace Game.Plant
{
    /// <summary>坐地时埋住根部的土堆；层级低于植物。</summary>
    public sealed class PlantSoilVisual : MonoBehaviour
    {
        public SpriteRenderer Renderer;
        public Sprite[] AppearFrames = System.Array.Empty<Sprite>();
        public float AnimFps = 12f;

        float _time;
        bool _holdLast;

        public void PlayAppear()
        {
            _time = 0f;
            _holdLast = false;
            gameObject.SetActive(true);
            ApplyFrame();
            ApplySorting(transform.position.y);
        }

        public void Tick(float dt, float worldY)
        {
            if (!gameObject.activeSelf) return;
            if (!_holdLast)
            {
                _time += dt;
                int n = AppearFrames != null ? AppearFrames.Length : 0;
                if (n > 0 && _time * AnimFps >= n)
                    _holdLast = true;
            }
            ApplyFrame();
            ApplySorting(worldY);
        }

        void ApplySorting(float worldY)
        {
            // 与植物同 Y 分层，再减一截，保证画在该株植物之下
            CityMapSorting.ApplySprite(
                Renderer,
                CityMapSorting.OrderPlant,
                worldY,
                CityMapSorting.SoilUnderPlantBias);
        }

        void ApplyFrame()
        {
            if (Renderer == null || AppearFrames == null || AppearFrames.Length == 0) return;
            int n = AppearFrames.Length;
            int idx = _holdLast
                ? n - 1
                : Mathf.Clamp(Mathf.FloorToInt(_time * Mathf.Max(0.1f, AnimFps)), 0, n - 1);
            Renderer.sprite = AppearFrames[idx];
        }

        public void HideAndDespawn()
        {
            SimplePool.Despawn(gameObject);
        }
    }
}
