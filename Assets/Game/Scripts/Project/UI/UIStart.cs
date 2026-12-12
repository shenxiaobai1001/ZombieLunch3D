using System.Collections;
using Game.Scripts.Main;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// StartScence 开始界面：开始游戏 / 设置（预留）/ 退出。
    /// </summary>
    public sealed class UIStart : MonoBehaviour
    {
        [Header("按钮")]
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

        bool _loading;

        void Awake()
        {
            ResolveButtons();
            BindButtons();
            // 入场前先合拢黑幕，避免闪一下画面
            SceneCurtainTransition.Ensure(startClosed: true);
        }

        void Start()
        {
            StartCoroutine(PlayEnterOpen());
        }

        IEnumerator PlayEnterOpen()
        {
            // 等一帧，保证 Canvas 布局完成后再拉开
            yield return null;
            var curtains = SceneCurtainTransition.Ensure(startClosed: true);
            if (curtains == null) yield break;
            // 无论标记如何，强制播开场拉开（避免 busy/双层导致一直黑屏）
            yield return curtains.PlayOpen();
        }

        void ResolveButtons()
        {
            if (btnStart == null)
                btnStart = FindChildButton("btn_start");
            if (btnsystem == null)
                btnsystem = FindChildButton("btn_system");
            if (btnExit == null)
                btnExit = FindChildButton("btn_quit");
        }

        Button FindChildButton(string childName)
        {
            var t = transform.Find(childName);
            return t != null ? t.GetComponent<Button>() : null;
        }

        void BindButtons()
        {
            if (btnStart != null)
            {
                btnStart.onClick.RemoveListener(OnClickStart);
                btnStart.onClick.AddListener(OnClickStart);
            }

            if (btnsystem != null)
            {
                btnsystem.onClick.RemoveListener(OnClickSettings);
                btnsystem.onClick.AddListener(OnClickSettings);
            }

            if (btnExit != null)
            {
                btnExit.onClick.RemoveListener(OnClickExit);
                btnExit.onClick.AddListener(OnClickExit);
            }
        }

        void OnClickStart()
        {
            if (_loading) return;
            StartCoroutine(EnterMain());
        }

        void OnClickSettings()
        {
            var panel = UIGameSettings.Ensure();
            if (panel != null) panel.Open();
            else Debug.LogWarning("[UIStart] 缺少 UI/UIGameSettings 预制体");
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

            var curtains = SceneCurtainTransition.Ensure(startClosed: false);
            // 先播合拢动画；合上后的加载/关提示/拉开改由 DDOL 黑幕跑，避免 Start 场景销毁打断
            if (curtains != null)
                yield return curtains.PlayClose();

            SceneCurtainTransition.StartLoadMainAfterClosed();
            // 此后本协程可能随 Start 场景销毁，不再在这里继续
            _loading = false;
        }
    }
}
