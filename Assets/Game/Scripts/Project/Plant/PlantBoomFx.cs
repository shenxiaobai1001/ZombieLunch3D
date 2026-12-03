using Game.CityMap;
using UnityEngine;

namespace Game.Plant
{
    /// <summary>
    /// 樱桃/辣椒爆炸特效（对象池）。
    /// 根节点只负责世界坐标；子物体 Anim 的本地位置/旋转/缩放由预制体自行调整，运行时不覆盖。
    /// </summary>
    public sealed class PlantBoomFx : MonoBehaviour
    {
        public Transform AnimRoot;
        public SpriteRenderer Renderer;
        public Sprite[] Frames = System.Array.Empty<Sprite>();
        public float AnimFps = 16f;

        float _animTime;
        bool _dead;

        void Awake()
        {
            ResolveRefs();
        }

        void OnEnable()
        {
            _dead = false;
        }

        public void ResolveRefs()
        {
            if (AnimRoot == null)
            {
                var t = transform.Find("Anim");
                if (t != null) AnimRoot = t;
            }
            if (Renderer == null && AnimRoot != null)
                Renderer = AnimRoot.GetComponent<SpriteRenderer>();
            if (Renderer == null)
                Renderer = GetComponentInChildren<SpriteRenderer>(true);
            if (AnimRoot == null && Renderer != null)
                AnimRoot = Renderer.transform;
        }

        /// <summary>播放一次序列帧后回池。不改动 Anim 子物体本地变换。</summary>
        public void Play(Vector2 worldPos, Sprite[] frames = null, float animFps = -1f, float visualScale = 1f)
        {
            ResolveRefs();
            if (frames != null && frames.Length > 0)
                Frames = frames;
            if (animFps > 0.01f)
                AnimFps = Mathf.Max(0.1f, animFps);

            transform.SetParent(null, false);
            transform.position = new Vector3(worldPos.x, worldPos.y, 0f);
            float s = visualScale > 0.01f ? visualScale : 1f;
            transform.localScale = Vector3.one * s;

            if (AnimRoot != null)
                AnimRoot.gameObject.SetActive(true);

            if (Renderer != null)
                Renderer.enabled = true;

            _dead = false;
            _animTime = 0f;
            SampleAnim();
            ApplySorting();
        }

        void Update()
        {
            if (_dead) return;
            _animTime += Time.deltaTime;
            SampleAnim();

            int n = Frames != null ? Frames.Length : 0;
            if (n <= 0)
            {
                Despawn();
                return;
            }
            if (_animTime * AnimFps >= n)
                Despawn();
        }

        void SampleAnim()
        {
            if (Renderer == null || Frames == null || Frames.Length == 0) return;
            int idx = Mathf.Clamp(Mathf.FloorToInt(_animTime * AnimFps), 0, Frames.Length - 1);
            if (Frames[idx] != null)
                Renderer.sprite = Frames[idx];
        }

        void ApplySorting()
        {
            CityMapSorting.ApplySprite(Renderer, CityMapSorting.OrderFx + 50, transform.position.y);
        }

        void Despawn()
        {
            if (_dead) return;
            _dead = true;
            SimplePool.Despawn(gameObject);
        }
    }
}
