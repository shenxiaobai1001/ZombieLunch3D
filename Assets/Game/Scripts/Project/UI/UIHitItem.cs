using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using Game.Scripts.Main;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 拾取提示：克隆预制体 tx_count（不改字号/初始坐标），
    /// 从 Y 初值上移 RiseDistance；排队显示——上一条走到一半才出下一条。
    /// </summary>
    public sealed class UIHitItem : MonoBehaviour
    {
        public static UIHitItem Instance { get; private set; }

        [Tooltip("模板文本（预制体里的 tx_count），只读其样式与初始坐标，运行时保持隐藏")]
        public Text TipText;

        [Header("上浮")]
        public float RiseDistance = 200f;
        public float FadeStartDistance = 100f;
        public float RiseDuration = 1.1f;

        struct TipRequest
        {
            public string Message;
            public Color? Color;
        }

        readonly Queue<TipRequest> _queue = new Queue<TipRequest>(16);
        readonly List<Sequence> _activeSeqs = new List<Sequence>(8);
        Vector2 _templatePos;
        Color _templateColor = Color.white;
        bool _templateCached;
        bool _playing;
        float _lastPlayUnscaledTime = -999f;
        Coroutine _queueCo;

        void Awake()
        {
            Instance = this;
            ResolveTemplate();
            CacheTemplate();
            if (TipText != null)
                TipText.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_queueCo != null) StopCoroutine(_queueCo);
            for (int i = 0; i < _activeSeqs.Count; i++)
                _activeSeqs[i]?.Kill();
            _activeSeqs.Clear();
            _queue.Clear();
        }

        void ResolveTemplate()
        {
            if (TipText != null) return;
            var t = transform.Find("tx_count");
            if (t != null) TipText = t.GetComponent<Text>();
            if (TipText == null)
                TipText = GetComponentInChildren<Text>(true);
        }

        void CacheTemplate()
        {
            if (TipText == null || _templateCached) return;
            _templatePos = TipText.rectTransform.anchoredPosition;
            _templateColor = TipText.color;
            _templateCached = true;
        }

        public static void Show(string message)
        {
            Show(message, null);
        }

        public static void Show(string message, Color? color)
        {
            Ensure();
            if (Instance != null)
                Instance.Enqueue(message, color);
        }

        public void Enqueue(string message, Color? color)
        {
            _queue.Enqueue(new TipRequest { Message = message ?? string.Empty, Color = color });
            if (_queueCo == null)
                _queueCo = StartCoroutine(ProcessQueue());
        }

        IEnumerator ProcessQueue()
        {
            while (_queue.Count > 0)
            {
                // 上一条走到一半（RiseDuration 的一半）才出下一条
                float half = Mathf.Max(0.05f, RiseDuration) * 0.5f;
                float wait = half - (Time.unscaledTime - _lastPlayUnscaledTime);
                if (_playing && wait > 0f)
                    yield return new WaitForSecondsRealtime(wait);

                var req = _queue.Dequeue();
                PlayNow(req.Message, req.Color);
            }
            _queueCo = null;
        }

        void PlayNow(string message, Color? color)
        {
            ResolveTemplate();
            if (TipText == null) return;
            CacheTemplate();

            var go = Instantiate(TipText.gameObject, transform, false);
            go.name = "tx_count_tip";
            go.SetActive(true);

            var text = go.GetComponent<Text>();
            var rect = go.GetComponent<RectTransform>();
            if (text == null || rect == null)
            {
                Destroy(go);
                return;
            }

            text.text = message ?? string.Empty;
            text.color = color ?? _templateColor;
            rect.anchoredPosition = _templatePos;

            var cg = go.GetComponent<CanvasGroup>();
            if (cg == null) cg = go.AddComponent<CanvasGroup>();
            cg.alpha = 1f;

            float rise = RiseDistance;
            float fadeStart = Mathf.Clamp(FadeStartDistance, 0f, rise);
            float duration = Mathf.Max(0.05f, RiseDuration);
            float fadeStartT = rise > 0.01f ? fadeStart / rise : 0.5f;
            float fadeDuration = Mathf.Max(0.01f, duration * (1f - fadeStartT));
            Vector2 end = _templatePos + Vector2.up * rise;

            _playing = true;
            _lastPlayUnscaledTime = Time.unscaledTime;

            Sequence seq = null;
            seq = DOTween.Sequence().SetUpdate(true);
            seq.Append(rect.DOAnchorPos(end, duration).SetEase(Ease.OutQuad));
            seq.Insert(duration * fadeStartT, cg.DOFade(0f, fadeDuration).SetEase(Ease.InQuad));
            seq.OnComplete(() =>
            {
                _activeSeqs.Remove(seq);
                if (go != null) Destroy(go);
                if (_activeSeqs.Count == 0) _playing = false;
            });
            seq.OnKill(() =>
            {
                _activeSeqs.Remove(seq);
                if (go != null) Destroy(go);
                if (_activeSeqs.Count == 0) _playing = false;
            });
            _activeSeqs.Add(seq);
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
            if (prefab != null && prefab.name != "UIHitItem")
            {
                Debug.LogWarning($"[UIHitItem] 期望预制体 UIHitItem，实际拿到 {prefab.name}，已忽略");
                prefab = null;
#if UNITY_EDITOR
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Game/Resources_moved/Prefabs/UI/UIHitItem.prefab");
#endif
            }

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
