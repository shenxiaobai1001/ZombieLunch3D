using System.Collections.Generic;
using Game.UI;
using UnityEngine;

namespace Game.Plant
{
    /// <summary>
    /// Alt + 左键拖拽框选植物；点空白取消。选中植物边缘高亮。
    /// </summary>
    public sealed class PlantBoxSelect : MonoBehaviour
    {
        public static PlantBoxSelect Instance { get; private set; }

        public Color BoxFill = new Color(0.2f, 0.85f, 1f, 0.12f);
        public Color BoxBorder = new Color(0.35f, 0.95f, 1f, 0.9f);
        public float ClickSlopPx = 6f;

        [Header("植物描边（Inspector 可调）")]
        [Tooltip("框选植物边缘发光宽度，越大越粗")]
        public float PlantOutlineWidth = 8f;
        public Color PlantOutlineColor = new Color(1f, 0.92f, 0.25f, 1f);

        readonly HashSet<int> _selected = new HashSet<int>();
        readonly Dictionary<int, SpriteRenderer> _highlightSr = new Dictionary<int, SpriteRenderer>(64);
        readonly List<int> _scratch = new List<int>(64);

        bool _dragging;
        Vector2 _startScreen;
        Vector2 _curScreen;
        Texture2D _white;

        public bool HasSelection => _selected.Count > 0;
        public bool IsAltHeld => Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
        public bool BlocksFiring => IsAltHeld;

        public static PlantBoxSelect Ensure()
        {
            if (Instance != null) return Instance;
            var existing = Object.FindObjectOfType<PlantBoxSelect>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }
            var go = new GameObject("PlantBoxSelect");
            return go.AddComponent<PlantBoxSelect>();
        }

        void Awake()
        {
            Instance = this;
            _white = Texture2D.whiteTexture;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            ClearSelection();
        }

        void Update()
        {
            var mgr = PlantManager.Instance;
            if (mgr == null) return;

            // 清理已死亡槽位
            if (_selected.Count > 0)
            {
                _scratch.Clear();
                foreach (int id in _selected)
                {
                    if (!mgr.IsPlantActive(id))
                        _scratch.Add(id);
                }
                for (int i = 0; i < _scratch.Count; i++)
                    RemoveOne(_scratch[i]);
            }

            // Q/E 不依赖 Alt：框选后松开 Alt 仍可坐下/起立
            if (HasSelection)
            {
                if (Input.GetKeyDown(KeyCode.Q))
                    mgr.SetSelectedPose(_selected, PlantPose.Sit);
                if (Input.GetKeyDown(KeyCode.E))
                    mgr.SetSelectedPose(_selected, PlantPose.Stand);
            }

            if (!IsAltHeld)
            {
                if (_dragging) _dragging = false;
                return;
            }

            if (Input.GetMouseButtonDown(0))
            {
                _dragging = true;
                _startScreen = Input.mousePosition;
                _curScreen = _startScreen;
            }

            if (_dragging && Input.GetMouseButton(0))
                _curScreen = Input.mousePosition;

            if (_dragging && Input.GetMouseButtonUp(0))
            {
                _curScreen = Input.mousePosition;
                _dragging = false;
                float dist = Vector2.Distance(_startScreen, _curScreen);
                if (dist <= ClickSlopPx)
                {
                    // 点空白：取消；点在植物上则单选该株
                    if (!TrySelectAtScreen(_curScreen))
                        ClearSelection();
                }
                else
                {
                    SelectInScreenRect(_startScreen, _curScreen);
                }
            }
        }

        void OnGUI()
        {
            if (!_dragging) return;
            var r = ScreenRect(_startScreen, _curScreen);
            // GUI 原点在左上，Input 在左下
            float guiY = Screen.height - r.yMax;
            var guiRect = new Rect(r.xMin, guiY, r.width, r.height);
            var prev = GUI.color;
            GUI.color = BoxFill;
            GUI.DrawTexture(guiRect, _white);
            GUI.color = BoxBorder;
            DrawBorder(guiRect, 2f);
            GUI.color = prev;
        }

        static void DrawBorder(Rect r, float t)
        {
            GUI.DrawTexture(new Rect(r.xMin, r.yMin, r.width, t), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.xMin, r.yMax - t, r.width, t), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.xMin, r.yMin, t, r.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.xMax - t, r.yMin, t, r.height), Texture2D.whiteTexture);
        }

        static Rect ScreenRect(Vector2 a, Vector2 b)
        {
            float xMin = Mathf.Min(a.x, b.x);
            float xMax = Mathf.Max(a.x, b.x);
            float yMin = Mathf.Min(a.y, b.y);
            float yMax = Mathf.Max(a.y, b.y);
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        bool TrySelectAtScreen(Vector2 screen)
        {
            var mgr = PlantManager.Instance;
            if (mgr == null) return false;
            Vector2 world = ScreenToWorld(screen);
            if (!mgr.TryGetPlantIndexAt(world, out int idx))
                return false;
            ClearSelection();
            AddOne(idx);
            return true;
        }

        void SelectInScreenRect(Vector2 a, Vector2 b)
        {
            var mgr = PlantManager.Instance;
            if (mgr == null) return;
            ClearSelection();
            Vector2 wa = ScreenToWorld(a);
            Vector2 wb = ScreenToWorld(b);
            float xMin = Mathf.Min(wa.x, wb.x);
            float xMax = Mathf.Max(wa.x, wb.x);
            float yMin = Mathf.Min(wa.y, wb.y);
            float yMax = Mathf.Max(wa.y, wb.y);
            mgr.CollectPlantIndicesInBounds(xMin, xMax, yMin, yMax, _scratch);
            for (int i = 0; i < _scratch.Count; i++)
                AddOne(_scratch[i]);
        }

        void AddOne(int index)
        {
            if (!_selected.Add(index)) return;
            var mgr = PlantManager.Instance;
            if (mgr != null && mgr.TryGetPlantBodyRenderer(index, out var sr) && sr != null)
            {
                _highlightSr[index] = sr;
                OutlineHighlight.SpriteWidth = PlantOutlineWidth;
                OutlineHighlight.DefaultColor = PlantOutlineColor;
                OutlineHighlight.SetSprite(sr, true, PlantOutlineColor, PlantOutlineWidth);
            }
        }

        void RemoveOne(int index)
        {
            if (!_selected.Remove(index)) return;
            if (_highlightSr.TryGetValue(index, out var sr))
            {
                OutlineHighlight.SetSprite(sr, false);
                _highlightSr.Remove(index);
            }
        }

        public void ClearSelection()
        {
            if (_selected.Count == 0 && _highlightSr.Count == 0) return;
            foreach (var kv in _highlightSr)
                OutlineHighlight.SetSprite(kv.Value, false);
            _highlightSr.Clear();
            _selected.Clear();
        }

        static Vector2 ScreenToWorld(Vector2 screen)
        {
            var cam = Camera.main;
            if (cam == null) return screen;
            float z = Mathf.Abs(cam.transform.position.z);
            var w = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, z));
            return new Vector2(w.x, w.y);
        }
    }
}
