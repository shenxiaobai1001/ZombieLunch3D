using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// 准星：Sight 跟随鼠标；并提供世界瞄准点给射击逻辑。
    /// </summary>
    public sealed class UISight : MonoBehaviour
    {
        public static UISight Instance { get; private set; }

        [Tooltip("跟随鼠标的准星节点，默认找 Sight")]
        public RectTransform Sight;

        Canvas _canvas;
        Camera _uiCam;
        Camera _worldCam;

        /// <summary>准星对应的世界坐标（XY）。</summary>
        public Vector3 AimWorldPosition { get; private set; }

        void Awake()
        {
            Instance = this;
            if (Sight == null)
            {
                var t = transform.Find("Sight");
                if (t != null) Sight = t as RectTransform;
            }
            _canvas = GetComponentInParent<Canvas>();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void LateUpdate()
        {
            UpdateSightPosition();
            UpdateAimWorld();
        }

        void UpdateSightPosition()
        {
            if (Sight == null) return;

            var parent = Sight.parent as RectTransform;
            if (parent == null) parent = transform as RectTransform;

            Camera eventCam = null;
            if (_canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                if (_uiCam == null) _uiCam = _canvas.worldCamera;
                eventCam = _uiCam;
            }

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    parent, Input.mousePosition, eventCam, out var local))
            {
                Sight.anchoredPosition = local;
            }
        }

        void UpdateAimWorld()
        {
            if (_worldCam == null) _worldCam = Camera.main;
            if (_worldCam == null) return;

            var sp = Input.mousePosition;
            float z = Mathf.Abs(_worldCam.transform.position.z);
            var w = _worldCam.ScreenToWorldPoint(new Vector3(sp.x, sp.y, z));
            w.z = 0f;
            AimWorldPosition = w;
        }

        /// <summary>从世界原点指向准星的单位方向。</summary>
        public Vector2 AimDirFrom(Vector3 worldOrigin)
        {
            Vector2 d = (Vector2)(AimWorldPosition - worldOrigin);
            return d.sqrMagnitude > 0.0001f ? d.normalized : Vector2.right;
        }
    }
}
