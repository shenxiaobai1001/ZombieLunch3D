using DG.Tweening;
using Game.Scripts.Main;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 拾取提示：文字从默认位置上移 200，后 100 开始渐隐。
    /// 预制体：UI/UIHitItem（子节点 tx_count）。
    /// </summary>
    public sealed class UIHitItem : MonoBehaviour
    {
        public static UIHitItem Instance { get; private set; }

        [Tooltip("提示文本，默认找 tx_count")]
        public Text TipText;

        [Header("上浮")]
        public float RiseDistance = 200f;
        public float FadeStartDistance = 100f;
        public float RiseDuration = 1.1f;

        RectTransform _textRect;
        Vector2 _baseAnchoredPos;
        Color _baseColor = Color.white;
        Sequence _seq;
        CanvasGroup _canvasGroup;

        void Awake()
        {
            Instance = this;
            ResolveText();
            CacheBase();
            if (TipText != null)
                TipText.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            _seq?.Kill();
        }

        void ResolveText()
        {
            if (TipText != null) return;
            var t = transform.Find("tx_count");
            if (t != null) TipText = t.GetComponent<Text>();
            if (TipText == null)
                TipText = GetComponentInChildren<Text>(true);
        }

        void CacheBase()
        {
            if (TipText == null) return;
            _textRect = TipText.rectTransform;
            _baseAnchoredPos = _textRect.anchoredPosition;
            _baseColor = TipText.color;

            _canvasGroup = TipText.GetComponent<CanvasGroup>();
            if (_canvasGroup == null)
                _canvasGroup = TipText.gameObject.AddComponent<CanvasGroup>();
            _canvasGroup.alpha = 1f;
        }

        public static void Show(string message)
        {
            Show(message, null);
        }

        public static void Show(string message, Color? color)
        {
            Ensure();
            if (Instance != null)
                Instance.Play(message, color);
        }

        public void Play(string message)
        {
            Play(message, null);
        }

        public void Play(string message, Color? color)
        {
            ResolveText();
            if (TipText == null) return;
            if (_textRect == null) CacheBase();

            _seq?.Kill();
            TipText.gameObject.SetActive(true);
            TipText.text = message ?? string.Empty;
            TipText.color = color ?? _baseColor;
            _textRect.anchoredPosition = _baseAnchoredPos;
            if (_canvasGroup != null) _canvasGroup.alpha = 1f;

            float rise = RiseDistance;
            float fadeStart = Mathf.Clamp(FadeStartDistance, 0f, rise);
            float duration = Mathf.Max(0.05f, RiseDuration);
            float fadeStartT = rise > 0.01f ? fadeStart / rise : 0.5f;
            float fadeDuration = Mathf.Max(0.01f, duration * (1f - fadeStartT));

            Vector2 end = _baseAnchoredPos + Vector2.up * rise;
            _seq = DOTween.Sequence().SetUpdate(true);
            _seq.Append(_textRect.DOAnchorPos(end, duration).SetEase(Ease.OutQuad));
            if (_canvasGroup != null)
            {
                _seq.Insert(duration * fadeStartT,
                    _canvasGroup.DOFade(0f, fadeDuration).SetEase(Ease.InQuad));
            }
            _seq.OnComplete(() =>
            {
                if (TipText != null)
                    TipText.gameObject.SetActive(false);
                if (_textRect != null)
                    _textRect.anchoredPosition = _baseAnchoredPos;
                if (_canvasGroup != null)
                    _canvasGroup.alpha = 1f;
            });
        }

        public static UIHitItem Ensure()
        {
            if (Instance != null) return Instance;

            var existing = Object.FindObjectOfType<UIHitItem>(true);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            var go = GameObject.Find("UIHitItem");
            if (go != null)
            {
                var ui = go.GetComponent<UIHitItem>() ?? go.AddComponent<UIHitItem>();
                Instance = ui;
                return ui;
            }

            GameObject prefab = null;
            try { prefab = Loaded.Load<GameObject>("UI/UIHitItem"); } catch { /* ignore */ }
#if UNITY_EDITOR
            if (prefab == null)
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Game/Resources_moved/Prefabs/UI/UIHitItem.prefab");
#endif
            var canvas = Object.FindObjectOfType<Canvas>();
            if (canvas == null) return null;

            if (prefab != null)
            {
                var inst = Object.Instantiate(prefab, canvas.transform, false);
                inst.name = "UIHitItem";
                var ui = inst.GetComponent<UIHitItem>() ?? inst.AddComponent<UIHitItem>();
                Instance = ui;
                return ui;
            }

            return null;
        }
    }
}
