using Game.CityMap;
using UnityEngine;

namespace Game.BarrageFunc
{
    /// <summary>炮弹：从屏幕外飞向落点，落地后回池并回调爆炸。</summary>
    public sealed class ShellMissile : MonoBehaviour
    {
        SpriteRenderer _sr;
        Vector2 _start;
        Vector2 _target;
        float _duration;
        float _elapsed;
        bool _flying;
        System.Action<Vector2> _onLand;

        void Awake() => ResolveRefs();

        void ResolveRefs()
        {
            if (_sr == null)
                _sr = GetComponentInChildren<SpriteRenderer>(true);
        }

        public void Launch(Vector2 start, Vector2 target, float flightSeconds, System.Action<Vector2> onLand)
        {
            ResolveRefs();
            _start = start;
            _target = target;
            _duration = Mathf.Max(0.12f, flightSeconds);
            _elapsed = 0f;
            _onLand = onLand;
            _flying = true;

            transform.SetParent(null, false);
            transform.position = new Vector3(start.x, start.y, 0f);
            // 只转根节点；子物体 Square 的本地旋转 / Flip 完全沿用预制体，运行时不改
            FaceRootToward(target - start);
            ApplySorting(start.y);
            gameObject.SetActive(true);
        }

        void Update()
        {
            if (!_flying) return;

            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);
            float ease = t * t;
            Vector2 pos = Vector2.Lerp(_start, _target, ease);
            transform.position = new Vector3(pos.x, pos.y, 0f);
            FaceRootToward(_target - _start);
            ApplySorting(pos.y);

            if (t >= 1f)
                Land();
        }

        /// <summary>根节点 +Y 对齐飞行方向；子精灵朝向请在预制体里调本地旋转。</summary>
        void FaceRootToward(Vector2 dir)
        {
            if (dir.sqrMagnitude < 0.0001f) return;
            float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, ang - 90f);
        }

        void ApplySorting(float worldY)
        {
            if (_sr == null) return;
            CityMapSorting.ApplySprite(_sr, CityMapSorting.OrderBullet + 20, worldY);
        }

        void Land()
        {
            if (!_flying) return;
            _flying = false;
            var cb = _onLand;
            var land = _target;
            _onLand = null;
            SimplePool.Despawn(gameObject);
            cb?.Invoke(land);
        }
    }
}
