using System.Collections;
using Game.Player2D;
using Game.Scripts.Main;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 设置面板：游戏/弹幕音量、阳光弹药输入（增加并记为开局默认）、
    /// 关闭 / 重新开始 / 主界面 / 退出。
    /// 开始界面按钮唤起；局内 Esc 开关。
    /// </summary>
    public sealed class UIGameSettings : MonoBehaviour
    {
        public static UIGameSettings Instance { get; private set; }

        [Header("音量")]
        public Slider SliderGameVolume;
        public Slider SliderBarrageVolume;

        [Header("资源/名字输入（可先用旧节点名，美术后改）")]
        public InputField InputSun;
        public InputField InputAmmo;
        public InputField InputPlayerName;

        [Header("按钮")]
        public Button BtnClose;
        public Button BtnRestart;
        public Button BtnMainMenu;
        public Button BtnQuit;

        [Header("行为")]
        public bool PauseGameWhenOpen = true;

        bool _bound;
        bool _open;
        float _prevTimeScale = 1f;

        public bool IsOpen => _open;

        void Awake()
        {
            Instance = this;
            ResolveRefs();
            Bind();
            gameObject.SetActive(false);
            _open = false;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_open) ResumeTime();
        }

        void Update()
        {
            // 局内 Esc 开关；开始界面不抢按键（用按钮开）
            if (!IsInGameplay()) return;
            if (!Input.GetKeyDown(KeyCode.Escape)) return;

            if (_open) Close();
            else Open();
        }

        void ResolveRefs()
        {
            if (SliderGameVolume == null)
                SliderGameVolume = FindSlider("Slider_GameVolume");
            if (SliderBarrageVolume == null)
                SliderBarrageVolume = FindSlider("Slider_BarrageVolume");

            if (InputSun == null)
                InputSun = FindInput("Input_Sun", "Input_NpcInterval");
            if (InputAmmo == null)
                InputAmmo = FindInput("Input_Ammo", "Input_TargetOrder");
            if (InputPlayerName == null)
                InputPlayerName = FindInput("Input_PlayerName", "Input_Name", "Input_Player");

            if (BtnClose == null) BtnClose = FindButton("Btn_Close");
            if (BtnRestart == null) BtnRestart = FindButton("Btn_Restart");
            if (BtnQuit == null) BtnQuit = FindButton("Btn_Quit");
            if (BtnMainMenu == null)
                BtnMainMenu = FindButton("Btn_MainMenu", "Btn_Main", "Btn_Home", "Btn_Start");

            // 缺主界面按钮时，从 Restart 克隆一个占位（美术后可替换）
            if (BtnMainMenu == null && BtnRestart != null)
            {
                var clone = Instantiate(BtnRestart.gameObject, BtnRestart.transform.parent);
                clone.name = "Btn_MainMenu";
                var rt = clone.GetComponent<RectTransform>();
                if (rt != null) rt.anchoredPosition += new Vector2(0f, -70f);
                var label = clone.GetComponentInChildren<Text>(true);
                if (label != null) label.text = "主界面";
                BtnMainMenu = clone.GetComponent<Button>();
            }

            // 缺玩家名输入时，从弹药框克隆占位
            if (InputPlayerName == null && InputAmmo != null)
            {
                var clone = Instantiate(InputAmmo.gameObject, InputAmmo.transform.parent);
                clone.name = "Input_PlayerName";
                var rt = clone.GetComponent<RectTransform>();
                if (rt != null) rt.anchoredPosition += new Vector2(0f, -70f);
                InputPlayerName = clone.GetComponent<InputField>();
                if (InputPlayerName != null)
                {
                    InputPlayerName.contentType = InputField.ContentType.Standard;
                    InputPlayerName.characterLimit = 24;
                    InputPlayerName.text = GameSettingsStore.GetPlayerName("Player");
                }
            }

            SetLabelHint(InputSun, "阳光");
            SetLabelHint(InputAmmo, "子弹");
            SetLabelHint(InputPlayerName, "玩家名字");
        }

        static void SetLabelHint(InputField input, string title)
        {
            if (input == null) return;
            var ph = input.placeholder as Text;
            if (ph != null && string.IsNullOrEmpty(ph.text))
                ph.text = title;
        }

        Slider FindSlider(params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                var t = transform.Find(names[i]) ?? FindDeep(transform, names[i]);
                if (t != null)
                {
                    var s = t.GetComponent<Slider>();
                    if (s != null) return s;
                }
            }
            return GetComponentInChildren<Slider>(true);
        }

        InputField FindInput(params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                var t = transform.Find(names[i]) ?? FindDeep(transform, names[i]);
                if (t != null)
                {
                    var f = t.GetComponent<InputField>();
                    if (f != null) return f;
                }
            }
            return null;
        }

        Button FindButton(params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                var t = transform.Find(names[i]) ?? FindDeep(transform, names[i]);
                if (t != null)
                {
                    var b = t.GetComponent<Button>();
                    if (b != null) return b;
                }
            }
            return null;
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var f = FindDeep(root.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }

        void Bind()
        {
            if (_bound) return;
            _bound = true;

            if (SliderGameVolume != null)
            {
                SliderGameVolume.minValue = 0f;
                SliderGameVolume.maxValue = 1f;
                SliderGameVolume.onValueChanged.AddListener(OnGameVolumeChanged);
            }
            if (SliderBarrageVolume != null)
            {
                SliderBarrageVolume.minValue = 0f;
                SliderBarrageVolume.maxValue = 1f;
                SliderBarrageVolume.onValueChanged.AddListener(OnBarrageVolumeChanged);
            }

            if (InputSun != null)
            {
                InputSun.contentType = InputField.ContentType.IntegerNumber;
                InputSun.onEndEdit.AddListener(OnSunEndEdit);
            }
            if (InputAmmo != null)
            {
                InputAmmo.contentType = InputField.ContentType.IntegerNumber;
                InputAmmo.onEndEdit.AddListener(OnAmmoEndEdit);
            }
            if (InputPlayerName != null)
            {
                InputPlayerName.contentType = InputField.ContentType.Standard;
                InputPlayerName.characterLimit = 24;
                InputPlayerName.onEndEdit.AddListener(OnPlayerNameEndEdit);
            }

            if (BtnClose != null) BtnClose.onClick.AddListener(Close);
            if (BtnRestart != null) BtnRestart.onClick.AddListener(OnRestart);
            if (BtnMainMenu != null) BtnMainMenu.onClick.AddListener(OnMainMenu);
            if (BtnQuit != null) BtnQuit.onClick.AddListener(OnQuit);
        }

        void RefreshView()
        {
            GameSettingsStore.ApplySavedVolumes();
            if (SliderGameVolume != null)
                SliderGameVolume.SetValueWithoutNotify(GameSettingsStore.GetGameVolume());
            if (SliderBarrageVolume != null)
                SliderBarrageVolume.SetValueWithoutNotify(GameSettingsStore.GetBarrageVolume());

            if (InputSun != null)
                InputSun.SetTextWithoutNotify(GameSettingsStore.GetStartSun(150).ToString());
            if (InputAmmo != null)
                InputAmmo.SetTextWithoutNotify(GameSettingsStore.GetStartAmmo(60).ToString());
            if (InputPlayerName != null)
                InputPlayerName.SetTextWithoutNotify(GameSettingsStore.GetPlayerName("Player"));
        }

        void OnGameVolumeChanged(float v) => GameSettingsStore.SetGameVolume(v);
        void OnBarrageVolumeChanged(float v) => GameSettingsStore.SetBarrageVolume(v);

        void OnSunEndEdit(string text)
        {
            if (!int.TryParse(text, out int v) || v < 0) return;
            GameSettingsStore.SetStartSun(v);
            if (Player2DStats.Instance != null)
                Player2DStats.Instance.AddSun(v);
        }

        void OnAmmoEndEdit(string text)
        {
            if (!int.TryParse(text, out int v) || v < 0) return;
            GameSettingsStore.SetStartAmmo(v);
            if (Player2DStats.Instance != null)
                Player2DStats.Instance.AddAmmo(v);
        }

        void OnPlayerNameEndEdit(string text)
        {
            GameSettingsStore.SetPlayerName(text);
            string name = GameSettingsStore.GetPlayerName("Player");
            if (PlayerNameLabel.Instance != null)
                PlayerNameLabel.Instance.ApplyName(name);
            else
            {
                var label = Object.FindObjectOfType<PlayerNameLabel>();
                if (label != null) label.ApplyName(name);
            }
            if (InputPlayerName != null)
                InputPlayerName.SetTextWithoutNotify(name);
        }

        public void Open()
        {
            ResolveRefs();
            Bind();
            RefreshView();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            _open = true;
            if (PauseGameWhenOpen && IsInGameplay())
            {
                _prevTimeScale = Time.timeScale;
                if (_prevTimeScale <= 0.01f) _prevTimeScale = 1f;
                Time.timeScale = 0f;
            }
        }

        public void Close()
        {
            gameObject.SetActive(false);
            _open = false;
            ResumeTime();
        }

        void ResumeTime()
        {
            if (Time.timeScale <= 0.01f)
                Time.timeScale = _prevTimeScale > 0.01f ? _prevTimeScale : 1f;
        }

        void OnRestart()
        {
            Close();
            if (!IsInGameplay())
            {
                // 开始界面：等同开始游戏
                var start = Object.FindObjectOfType<UIStart>();
                if (start != null) start.StartCoroutine(start.EnterMain());
                return;
            }
            SceneCurtainTransition.Ensure(startClosed: false);
            SceneCurtainTransition.Instance?.StartCoroutine(CoRestartMain());
        }

        static IEnumerator CoRestartMain()
        {
            var curtains = SceneCurtainTransition.Ensure(startClosed: false);
            if (curtains != null)
                yield return curtains.PlayClose();
            SceneCurtainTransition.StartLoadMainAfterClosed();
        }

        void OnMainMenu()
        {
            Close();
            SceneCurtainTransition.Ensure(startClosed: false);
            SceneCurtainTransition.Instance?.StartCoroutine(CoLoadStart());
        }

        static IEnumerator CoLoadStart()
        {
            var curtains = SceneCurtainTransition.Ensure(startClosed: false);
            if (curtains != null)
                yield return curtains.PlayClose();
            yield return YooUpdateManager.OnStartLoadStartScene();
            UIGameHit.HideLoading();
            if (curtains != null)
                yield return curtains.PlayOpen();
        }

        void OnQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        static bool IsInGameplay()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            return scene != null && scene.IndexOf("Start", System.StringComparison.OrdinalIgnoreCase) < 0;
        }

        public static UIGameSettings Ensure()
        {
            if (Instance != null) return Instance;

            var existing = Object.FindObjectOfType<UIGameSettings>(true);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject prefab = null;
            try { prefab = Loaded.Load<GameObject>("UI/UIGameSettings"); } catch { /* ignore */ }
#if UNITY_EDITOR
            if (prefab == null)
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Game/Resources_moved/Prefabs/UI/UIGameSettings.prefab");
#endif
            var canvas = Object.FindObjectOfType<Canvas>();
            if (canvas == null) return null;

            if (prefab != null)
            {
                var inst = Object.Instantiate(prefab, canvas.transform, false);
                inst.name = "UIGameSettings";
                var ui = inst.GetComponent<UIGameSettings>() ?? inst.AddComponent<UIGameSettings>();
                Instance = ui;
                return ui;
            }

            return null;
        }
    }
}
