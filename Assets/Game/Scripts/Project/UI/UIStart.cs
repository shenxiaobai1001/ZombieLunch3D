using System.Collections;
using Game.Scripts.Main;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// StartScence 开始界面。目前无完整 UI 逻辑：进入后自动进 Main；
    /// 以后可在此做选关/设置，再由 btnStart 进主场景。
    /// </summary>
    public sealed class UIStart : MonoBehaviour
    {
        [Header("按钮（可选）")]
        public Button btnStart;
        public Button btnsystem;
        public Button btnExit;

        [Header("其它（预留）")]
        public Transform shop;
        public float shopScaleTo = 1.4f;
        public float shopScaleDuration = 1f;
        public GameObject uISystem;

        [Header("场景")]
        [Tooltip("显示名；实际通过 Yoo 加载 MainSceneLocation")]
        public string mainSceneName = "Main";

        [Tooltip("当前无开始界面内容时，进 Start 后自动进 Main")]
        public bool AutoEnterMain = true;

        [Tooltip("自动进入前短暂等待（秒），方便以后加 Logo/过场")]
        public float AutoEnterDelay = 0.05f;

        bool _loading;

        void Awake()
        {
            if (btnStart != null)
            {
                btnStart.onClick.RemoveListener(OnClickStart);
                btnStart.onClick.AddListener(OnClickStart);
            }

            if (btnExit != null)
            {
                btnExit.onClick.RemoveListener(OnClickExit);
                btnExit.onClick.AddListener(OnClickExit);
            }
        }

        void Start()
        {
            if (AutoEnterMain)
                StartCoroutine(AutoEnterRoutine());
        }

        IEnumerator AutoEnterRoutine()
        {
            if (AutoEnterDelay > 0f)
                yield return new WaitForSeconds(AutoEnterDelay);
            yield return EnterMain();
        }

        void OnClickStart()
        {
            if (_loading) return;
            StartCoroutine(EnterMain());
        }

        void OnClickExit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>供外部/开始按钮调用：进入主玩法场景。</summary>
        public IEnumerator EnterMain()
        {
            if (_loading) yield break;
            _loading = true;
            Debug.Log("[UIStart] 进入 Main");
            yield return YooUpdateManager.OnStartLoadMainScene();
            _loading = false;
        }
    }
}
