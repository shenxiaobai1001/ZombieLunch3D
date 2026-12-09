using Game.Scripts.Main;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 存活计时：显示「时间：时:分:秒」。死亡重进 Main 后从 0 重新计。
    /// 子文本默认找 tx_time。
    /// </summary>
    public sealed class UITime : MonoBehaviour
    {
        public static UITime Instance { get; private set; }

        [Tooltip("时间文本，默认找子物体 tx_time")]
        public Text TimeText;

        [Tooltip("前缀")]
        public string Prefix = "时间：";

        float _elapsed;
        int _lastShownSec = -1;

        void Awake()
        {
            Instance = this;
            ResolveText();
            ResetTimer();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            _elapsed += Time.deltaTime;
            RefreshIfNeeded();
        }

        public void ResetTimer()
        {
            _elapsed = 0f;
            _lastShownSec = -1;
            RefreshIfNeeded(force: true);
        }

        void ResolveText()
        {
            if (TimeText != null) return;
            var t = transform.Find("tx_time");
            if (t != null) TimeText = t.GetComponent<Text>();
            if (TimeText == null)
                TimeText = GetComponentInChildren<Text>(true);
        }

        void RefreshIfNeeded(bool force = false)
        {
            ResolveText();
            if (TimeText == null) return;

            int total = Mathf.Max(0, Mathf.FloorToInt(_elapsed));
            if (!force && total == _lastShownSec) return;
            _lastShownSec = total;

            int h = total / 3600;
            int m = (total % 3600) / 60;
            int s = total % 60;
            TimeText.text = $"{Prefix}{h:00}:{m:00}:{s:00}";
        }

        public static UITime Ensure()
        {
            if (Instance != null) return Instance;

            var existing = Object.FindObjectOfType<UITime>(true);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            var go = GameObject.Find("UITime");
            if (go != null)
            {
                var ui = go.GetComponent<UITime>() ?? go.AddComponent<UITime>();
                Instance = ui;
                return ui;
            }

            GameObject prefab = null;
            try { prefab = Loaded.Load<GameObject>("UI/UITime"); } catch { /* ignore */ }
#if UNITY_EDITOR
            if (prefab == null)
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Game/Resources_moved/Prefabs/UI/UITime.prefab");
#endif
            var canvas = Object.FindObjectOfType<Canvas>();
            if (canvas == null) return null;

            if (prefab != null)
            {
                var inst = Object.Instantiate(prefab, canvas.transform, false);
                inst.name = "UITime";
                var ui = inst.GetComponent<UITime>() ?? inst.AddComponent<UITime>();
                Instance = ui;
                return ui;
            }

            return null;
        }
    }
}
