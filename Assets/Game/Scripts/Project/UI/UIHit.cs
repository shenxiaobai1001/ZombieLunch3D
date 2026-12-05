using DG.Tweening;
using Game.Scripts.Main;
using Game.Zombie;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 连杀提示：显示「N连杀」。10 秒内连续击杀累加，超时清零并隐藏。
    /// 玩家与植物击杀都计入。默认关闭，开始击杀后才显示。
    /// </summary>
    public sealed class UIHit : MonoBehaviour
    {
        public static UIHit Instance { get; private set; }

        [Tooltip("连杀数量文本，默认找 tx_count")]
        public Text CountText;

        [Tooltip("连杀超时（秒），超时未再击杀则清零隐藏")]
        public float StreakTimeout = 10f;

        [Header("缩放动效")]
        public float PunchScale = 1.35f;
        public float PunchUpDuration = 0.08f;
        public float PunchDownDuration = 0.14f;

        int _streak;
        float _lastKillTime = -999f;
        Tween _scaleTween;
        Vector3 _baseScale = Vector3.one;

        void Awake()
        {
            Instance = this;
            if (CountText == null)
            {
                var t = transform.Find("tx_count");
                if (t != null) CountText = t.GetComponent<Text>();
            }
            if (CountText != null)
                _baseScale = CountText.transform.localScale;

            _streak = 0;
            SetVisible(false);
        }

        void OnEnable()
        {
            ZombieManager.ZombieKilled += OnZombieKilled;
        }

        void OnDisable()
        {
            ZombieManager.ZombieKilled -= OnZombieKilled;
            _scaleTween?.Kill();
            _scaleTween = null;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            ZombieManager.ZombieKilled -= OnZombieKilled;
            _scaleTween?.Kill();
        }

        void Update()
        {
            if (_streak <= 0) return;
            if (Time.time - _lastKillTime < Mathf.Max(0.1f, StreakTimeout)) return;
            ResetStreak();
        }

        void OnZombieKilled()
        {
            float now = Time.time;
            float timeout = Mathf.Max(0.1f, StreakTimeout);
            if (_streak <= 0 || now - _lastKillTime > timeout)
                _streak = 1;
            else
                _streak++;

            _lastKillTime = now;
            RefreshText();
            SetVisible(true);
            PlayScalePunch();
        }

        void RefreshText()
        {
            if (CountText == null) return;
            CountText.text = $"{_streak}连杀";
        }

        void PlayScalePunch()
        {
            if (CountText == null) return;
            var tf = CountText.transform;
            _scaleTween?.Kill();
            tf.localScale = _baseScale;
            float peak = Mathf.Max(1.05f, PunchScale);
            _scaleTween = DOTween.Sequence()
                .Append(tf.DOScale(_baseScale * peak, Mathf.Max(0.02f, PunchUpDuration)).SetEase(Ease.OutQuad))
                .Append(tf.DOScale(_baseScale, Mathf.Max(0.02f, PunchDownDuration)).SetEase(Ease.OutBack))
                .SetUpdate(true);
        }

        void ResetStreak()
        {
            _streak = 0;
            _lastKillTime = -999f;
            if (CountText != null)
                CountText.text = string.Empty;
            _scaleTween?.Kill();
            _scaleTween = null;
            if (CountText != null)
                CountText.transform.localScale = _baseScale;
            SetVisible(false);
        }

        void SetVisible(bool on)
        {
            if (CountText != null)
                CountText.gameObject.SetActive(on);
        }

        public static UIHit Ensure()
        {
            if (Instance != null) return Instance;

            var existing = Object.FindObjectOfType<UIHit>(true);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            // 场景里已有 UIHit 节点但未挂脚本
            var go = GameObject.Find("UIHit");
            if (go != null)
            {
                var ui = go.GetComponent<UIHit>() ?? go.AddComponent<UIHit>();
                Instance = ui;
                return ui;
            }

            // 尝试加载预制体
            GameObject prefab = null;
            try { prefab = Loaded.Load<GameObject>("UI/UIHit"); } catch { /* ignore */ }
#if UNITY_EDITOR
            if (prefab == null)
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Game/Resources_moved/Prefabs/UI/UIHit.prefab");
#endif
            var canvas = Object.FindObjectOfType<Canvas>();
            if (canvas == null) return null;

            if (prefab != null)
            {
                var inst = Object.Instantiate(prefab, canvas.transform, false);
                inst.name = "UIHit";
                var ui = inst.GetComponent<UIHit>() ?? inst.AddComponent<UIHit>();
                Instance = ui;
                return ui;
            }

            return null;
        }
    }
}
