using DG.Tweening;
using Game.Scripts.Main;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 全局事件提示（僵王来袭 / 加载中）：tx_hit 呼吸闪烁。
    /// duration &lt;= 0 表示常驻，需手动 Hide。
    /// 加载专用实例与玩法 Instance 分开，避免进主场景关不掉。
    /// </summary>
    public sealed class UIGameHit : MonoBehaviour
    {
        public static UIGameHit Instance { get; private set; }
        static UIGameHit _loadingInstance;
        static bool _spawnAsLoading;

        public Text HitText;
        public float DefaultDuration = 3f;
        public float BreathPeriod = 0.7f;
        public float BreathMinAlpha = 0.35f;

        Tween _breath;
        Tween _hide;
        Color _baseColor = Color.white;
        bool _isLoadingTip;

        void Awake()
        {
            if (_spawnAsLoading)
            {
                _isLoadingTip = true;
                _spawnAsLoading = false;
            }

            if (!_isLoadingTip)
                Instance = this;

            ResolveText();
            if (HitText == null) return;

            if (_isLoadingTip)
            {
                _baseColor = Color.white;
                HitText.color = Color.white;
            }
            else
            {
                _baseColor = HitText.color;
                HitText.gameObject.SetActive(false);
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_loadingInstance == this) _loadingInstance = null;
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

        /// <summary>常驻提示（如加载中），需再调 Hide / HideLoading。</summary>
        public static void ShowPersistent(string message)
        {
            Show(message, 0f);
        }

        public static void Hide()
        {
            if (Instance != null)
                Instance.HideNow();
        }

        /// <summary>关闭并销毁加载专用提示。</summary>
        public static void HideLoading()
        {
            if (_loadingInstance == null)
            {
                // 兜底：按名字找残留
                var go = GameObject.Find("UIGameHit_Loading");
                if (go != null) Object.Destroy(go);
                return;
            }

            var tip = _loadingInstance;
            _loadingInstance = null;
            tip.HideNow();
            if (tip.gameObject != null)
                Object.Destroy(tip.gameObject);
        }

        public void Play(string message, float duration = -1f)
        {
            PlayInternal(message, duration, forceWhite: false);
        }

        /// <summary>加载中：强制白色字，常驻直到 HideLoading。</summary>
        public void PlayLoading(string message)
        {
            _isLoadingTip = true;
            PlayInternal(message, 0f, forceWhite: true);
        }

        void PlayInternal(string message, float duration, bool forceWhite)
        {
            ResolveText();
            if (HitText == null) return;

            _breath?.Kill();
            _hide?.Kill();
            _hide = null;

            HitText.gameObject.SetActive(true);
            HitText.text = message ?? string.Empty;

            if (forceWhite)
                _baseColor = Color.white;
            else if (!_isLoadingTip)
                _baseColor = HitText.color.a > 0.01f ? new Color(HitText.color.r, HitText.color.g, HitText.color.b, 1f) : _baseColor;

            var c = forceWhite ? Color.white : _baseColor;
            c.a = 1f;
            HitText.color = c;
            _baseColor = c;

            float minA = Mathf.Clamp01(BreathMinAlpha);
            float period = Mathf.Max(0.15f, BreathPeriod);
            _breath = HitText.DOFade(minA, period * 0.5f)
                .SetLoops(-1, LoopType.Yoyo)
                .SetEase(Ease.InOutSine)
                .SetUpdate(true);

            if (duration == 0f)
                return;
            float dur = duration > 0f ? duration : DefaultDuration;
            _hide = DOVirtual.DelayedCall(Mathf.Max(0.1f, dur), HideNow, ignoreTimeScale: true);
        }

        public void HideNow()
        {
            _breath?.Kill();
            _breath = null;
            _hide?.Kill();
            _hide = null;
            if (HitText != null)
            {
                var c = _baseColor;
                c.a = 1f;
                HitText.color = c;
                HitText.gameObject.SetActive(false);
            }
        }

        /// <summary>挂到黑幕根下（DontDestroyOnLoad），加载过程盖在黑幕之上。</summary>
        public static UIGameHit EnsureForLoading()
        {
            if (_loadingInstance != null)
                return _loadingInstance;

            var curtains = SceneCurtainTransition.Ensure(startClosed: false);
            if (curtains == null)
                return null;

            GameObject prefab = null;
            try { prefab = Loaded.Load<GameObject>("UI/UIGameHit"); } catch { /* ignore */ }
#if UNITY_EDITOR
            if (prefab == null)
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Game/Resources_moved/Prefabs/UI/UIGameHit.prefab");
#endif

            Transform host = curtains.transform;
            var canvasGo = curtains.transform.Find("CurtainCanvas");
            if (canvasGo != null) host = canvasGo;

            UIGameHit ui;
            _spawnAsLoading = true;
            if (prefab != null)
            {
                var inst = Object.Instantiate(prefab, host, false);
                inst.name = "UIGameHit_Loading";
                ui = inst.GetComponent<UIGameHit>() ?? inst.AddComponent<UIGameHit>();
            }
            else
            {
                var go = new GameObject("UIGameHit_Loading", typeof(RectTransform));
                go.transform.SetParent(host, false);
                ui = go.AddComponent<UIGameHit>();
            }
            _spawnAsLoading = false;
            ui._isLoadingTip = true;

            var canvas = host.GetComponent<Canvas>();
            if (canvas != null)
                canvas.sortingOrder = Mathf.Max(canvas.sortingOrder, 5100);

            _loadingInstance = ui;
            return ui;
        }

        public static UIGameHit Ensure()
        {
            if (Instance != null) return Instance;

            // 不要把加载专用实例当成玩法 Instance
            var existing = Object.FindObjectsOfType<UIGameHit>(true);
            for (int i = 0; i < existing.Length; i++)
            {
                var e = existing[i];
                if (e == null || e == _loadingInstance || e._isLoadingTip) continue;
                if (e.name == "UIGameHit_Loading") continue;
                Instance = e;
                return e;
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
