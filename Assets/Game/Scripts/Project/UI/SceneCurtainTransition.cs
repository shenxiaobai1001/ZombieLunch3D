using System.Collections;
using Game.Scripts.Main;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 四块黑幕开合过场（DontDestroyOnLoad）。
    /// Start 入场：合拢 → 向四向拉开；进 Main：合拢遮住 → 加载完再拉开。
    /// 进主场景的加载收尾必须跑在本对象上，避免 Start 场景销毁打断协程。
    /// </summary>
    public sealed class SceneCurtainTransition : MonoBehaviour
    {
        public static SceneCurtainTransition Instance { get; private set; }

        public float OpenDuration = 1f;
        public float CloseDuration = 1f;
        public Color CurtainColor = Color.black;
        [Tooltip("黑幕 Canvas 排序，需盖住普通 UI")]
        public int SortingOrder = 5000;

        RectTransform _top;
        RectTransform _bottom;
        RectTransform _left;
        RectTransform _right;
        CanvasGroup _group;
        bool _built;
        bool _closed;
        bool _busy;
        bool _loadingMain;

        public bool IsClosed => _closed;
        public bool IsBusy => _busy;

        /// <summary>获取单例。已存在时绝不强行 Snap，避免点开始时瞬间变黑。</summary>
        public static SceneCurtainTransition Ensure(bool startClosed = true)
        {
            if (Instance != null)
                return Instance;

            var go = new GameObject("SceneCurtainTransition");
            DontDestroyOnLoad(go);
            // AddComponent 会立刻跑 Awake → BuildUi 一次
            var ui = go.AddComponent<SceneCurtainTransition>();
            if (startClosed)
                ui.SnapClosed();
            else
                ui.SnapOpen();
            return ui;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            // 只构建一次，避免叠两层黑幕（第二层能动，第一层永远盖住）
            if (!_built)
                BuildUi();
            SnapClosed();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void BuildUi()
        {
            if (_built) return;
            _built = true;

            // 清掉可能残留的子节点
            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);

            var canvasGo = new GameObject("CurtainCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            canvasGo.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            // 不挡点击：开关过程用 CanvasGroup 控制
            // 不加 GraphicRaycaster，避免误挡 UI

            _group = canvasGo.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;

            _top = CreatePanel(canvasGo.transform, "Curtain_Top");
            _bottom = CreatePanel(canvasGo.transform, "Curtain_Bottom");
            _left = CreatePanel(canvasGo.transform, "Curtain_Left");
            _right = CreatePanel(canvasGo.transform, "Curtain_Right");
        }

        RectTransform CreatePanel(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = CurtainColor;
            img.raycastTarget = false;
            var rt = go.GetComponent<RectTransform>();
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        /// <summary>t=0 合拢遮满，t=1 完全移出屏幕。</summary>
        void SetCurtainByAnchorShift(float t01)
        {
            if (_top == null || _bottom == null || _left == null || _right == null)
                return;

            t01 = Mathf.Clamp01(t01);

            float up = t01 * 0.5f;
            _top.anchorMin = new Vector2(0f, 0.5f + up);
            _top.anchorMax = new Vector2(1f, 1f + up);
            _top.offsetMin = Vector2.zero;
            _top.offsetMax = Vector2.zero;

            float down = t01 * 0.5f;
            _bottom.anchorMin = new Vector2(0f, 0f - down);
            _bottom.anchorMax = new Vector2(1f, 0.5f - down);
            _bottom.offsetMin = Vector2.zero;
            _bottom.offsetMax = Vector2.zero;

            float left = t01 * 0.5f;
            _left.anchorMin = new Vector2(0f - left, 0f);
            _left.anchorMax = new Vector2(0.5f - left, 1f);
            _left.offsetMin = Vector2.zero;
            _left.offsetMax = Vector2.zero;

            float right = t01 * 0.5f;
            _right.anchorMin = new Vector2(0.5f + right, 0f);
            _right.anchorMax = new Vector2(1f + right, 1f);
            _right.offsetMin = Vector2.zero;
            _right.offsetMax = Vector2.zero;
        }

        public IEnumerator PlayOpen()
        {
            if (!_built) BuildUi();
            // 若卡住 busy，强制解锁
            _busy = false;
            _busy = true;
            if (_group != null) _group.blocksRaycasts = true;

            // 保证从合拢开始播
            SetCurtainByAnchorShift(0f);
            _closed = true;

            // 开合固定 1 秒
            const float dur = 1f;
            float t = 0f;
            while (t < dur)
            {
                // 场景加载后首帧 delta 可能很大，钳制避免一瞬间播完
                t += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
                SetCurtainByAnchorShift(Mathf.Clamp01(t / dur));
                yield return null;
            }
            SnapOpen();
            _busy = false;
        }

        public IEnumerator PlayClose()
        {
            if (!_built) BuildUi();
            _busy = false;
            _busy = true;
            if (_group != null) _group.blocksRaycasts = true;

            // 从当前打开态开始合拢（若已合拢则直接返回）
            if (_closed)
            {
                _busy = false;
                yield break;
            }

            SetCurtainByAnchorShift(1f);
            _closed = false;

            const float dur = 1f;
            float t = 0f;
            while (t < dur)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
                SetCurtainByAnchorShift(1f - Mathf.Clamp01(t / dur));
                yield return null;
            }
            SnapClosed();
            _busy = false;
        }

        public void SnapClosed()
        {
            if (!_built) BuildUi();
            SetCurtainByAnchorShift(0f);
            _closed = true;
            if (_group != null) _group.blocksRaycasts = true;
        }

        public void SnapOpen()
        {
            if (!_built) BuildUi();
            SetCurtainByAnchorShift(1f);
            _closed = false;
            if (_group != null) _group.blocksRaycasts = false;
        }

        /// <summary>
        /// 黑幕已合上后调用：显示「加载中」→ 加载 Main → 关闭加载提示 → 拉开黑幕。
        /// 必须由本 DDOL 对象跑协程，不能挂在 Start 场景的 UIStart 上。
        /// </summary>
        public static void StartLoadMainAfterClosed()
        {
            var ui = Ensure(startClosed: false);
            if (ui == null) return;
            if (ui._loadingMain) return;
            ui.StartCoroutine(ui.CoLoadMainAfterClosed());
        }

        IEnumerator CoLoadMainAfterClosed()
        {
            _loadingMain = true;

            var loading = UIGameHit.EnsureForLoading();
            if (loading != null)
                loading.PlayLoading("加载中");

            yield return YooUpdateManager.OnStartLoadMainScene();

            // 等主场景首帧，避免 Instance 被新 UI 顶掉后关错对象
            yield return null;
            UIGameHit.HideLoading();

            yield return PlayOpen();
            // 进入游戏后播背景 BGM（循环）
            Sound.PlayMusic("Game/背景bgm", show_warn_log: false, loop: true);
            _loadingMain = false;
        }
    }
}
