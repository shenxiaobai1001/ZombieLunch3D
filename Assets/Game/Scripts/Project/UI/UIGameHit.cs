using DG.Tweening;
using Game.Scripts.Main;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 全局事件提示（如僵王来袭）：tx_hit 呼吸闪烁，默认 3 秒后关闭。
    /// </summary>
    public sealed class UIGameHit : MonoBehaviour
    {
        public static UIGameHit Instance { get; private set; }

        public Text HitText;
        public float DefaultDuration = 3f;
        public float BreathPeriod = 0.7f;
        public float BreathMinAlpha = 0.35f;

        Tween _breath;
        Tween _hide;
        Color _baseColor = Color.white;

        void Awake()
        {
            Instance = this;
            ResolveText();
            if (HitText != null)
            {
                _baseColor = HitText.color;
                HitText.gameObject.SetActive(false);
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            _breath?.Kill();
            _hide?.Kill();
        }

        void ResolveText()
        {
            if (HitText != null) return;
            var t = transform.Find("tx_hit");
            if (t != null) HitText = t.GetComponent<Text>();
            if (HitText == null)
                HitText = GetComponentInChildren<Text>(true);
        }

        public static void Show(string message, float duration = -1f)
        {
            Ensure();
            if (Instance != null)
                Instance.Play(message, duration);
        }

        public void Play(string message, float duration = -1f)
        {
            ResolveText();
            if (HitText == null) return;

            float dur = duration > 0f ? duration : DefaultDuration;
            _breath?.Kill();
            _hide?.Kill();

            HitText.gameObject.SetActive(true);
            HitText.text = message ?? string.Empty;
            var c = _baseColor;
            c.a = 1f;
            HitText.color = c;

            float minA = Mathf.Clamp01(BreathMinAlpha);
            float period = Mathf.Max(0.15f, BreathPeriod);
            _breath = HitText.DOFade(minA, period * 0.5f)
                .SetLoops(-1, LoopType.Yoyo)
                .SetEase(Ease.InOutSine)
                .SetUpdate(true);

            _hide = DOVirtual.DelayedCall(Mathf.Max(0.1f, dur), Hide, ignoreTimeScale: true);
        }

        void Hide()
        {
            _breath?.Kill();
            _breath = null;
            if (HitText != null)
            {
                var c = _baseColor;
                c.a = 1f;
                HitText.color = c;
                HitText.gameObject.SetActive(false);
            }
        }

        public static UIGameHit Ensure()
        {
            if (Instance != null) return Instance;

            var existing = Object.FindObjectOfType<UIGameHit>(true);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            var go = GameObject.Find("UIGameHit");
            if (go != null)
            {
                var ui = go.GetComponent<UIGameHit>() ?? go.AddComponent<UIGameHit>();
                Instance = ui;
                return ui;
            }

            GameObject prefab = null;
            try { prefab = Loaded.Load<GameObject>("UI/UIGameHit"); } catch { /* ignore */ }
#if UNITY_EDITOR
            if (prefab == null)
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Game/Resources_moved/Prefabs/UI/UIGameHit.prefab");
#endif
            var canvas = Object.FindObjectOfType<Canvas>();
            if (canvas == null) return null;

            if (prefab != null)
            {
                var inst = Object.Instantiate(prefab, canvas.transform, false);
                inst.name = "UIGameHit";
                var ui = inst.GetComponent<UIGameHit>() ?? inst.AddComponent<UIGameHit>();
                Instance = ui;
                return ui;
            }

            return null;
        }
    }
}
