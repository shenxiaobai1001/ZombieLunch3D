using Game.Car;
using UnityEngine;

namespace Game.Player2D
{
    /// <summary>
    /// 玩家上车/下车：车辆挂到 CarPos；隐藏玩家精灵；驾驶时接管移动。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class Player2DVehicle : MonoBehaviour
    {
        public static Player2DVehicle Instance { get; private set; }

        /// <summary>驾驶中时覆盖僵尸对玩家的占位半径；&lt;=0 表示未驾驶。</summary>
        public static float ActiveDrivingBodyRadius { get; private set; }

        public Transform CarPos;
        public string HorizontalAxis = "Horizontal";
        public string VerticalAxis = "Vertical";
        public KeyCode InteractKey = KeyCode.F;
        [Tooltip("到车体碰撞表面的最大距离；贴着车就能上车")]
        public float EnterSearchRange = 2.2f;

        public Rigidbody2D Body { get; private set; }
        public CarVehicle CurrentCar { get; private set; }
        public bool IsDriving => CurrentCar != null && CurrentCar.IsOccupied;

        Transform _playerSprite;
        Transform _shadow;
        bool _spriteWasActive = true;
        bool _shadowWasActive = true;

        void Awake()
        {
            Instance = this;
            Body = GetComponent<Rigidbody2D>();
            EnsureCarPos();
            CacheVisuals();
            ActiveDrivingBodyRadius = 0f;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            ActiveDrivingBodyRadius = 0f;
        }

        void Start()
        {
            var ctrl = GetComponent<Player2DController>();
            if (ctrl != null)
            {
                HorizontalAxis = ctrl.HorizontalAxis;
                VerticalAxis = ctrl.VerticalAxis;
            }
        }

        void Update()
        {
            if (Player2DStats.Instance != null && Player2DStats.Instance.IsDead)
                return;

            if (!Input.GetKeyDown(InteractKey))
                return;

            // 室内外进出已改为踩门自动切换，F 只负责上下车
            if (IsDriving)
                ExitVehicle();
            else
                TryEnterNearest();
        }

        public Transform EnsureCarPos()
        {
            if (CarPos != null) return CarPos;
            var t = transform.Find("CarPos");
            if (t == null)
            {
                var go = new GameObject("CarPos");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = Vector3.zero;
                t = go.transform;
            }
            CarPos = t;
            return CarPos;
        }

        void CacheVisuals()
        {
            _playerSprite = transform.Find("PlayerSprite");
            _shadow = transform.Find("Shadow");
        }

        public bool TryEnterNearest()
        {
            if (IsDriving) return false;
            // 按到车体表面的距离找车（贴着碰撞体即可，不要求走到车中心）
            float range = Mathf.Max(0.5f, EnterSearchRange);
            var car = CarRegistry.FindNearest(transform.position, range);
            if (car == null) return false;
            return EnterVehicle(car);
        }

        public bool EnterVehicle(CarVehicle car)
        {
            if (car == null || IsDriving) return false;
            if (!car.TryEnter(this)) return false;

            CurrentCar = car;
            // 开车时不放大玩家占位半径，否则僵尸会围在大圈上跟着车吸走；
            // 挡怪/撞怪改由车体碰撞几何处理。
            ActiveDrivingBodyRadius = 0f;
            SetPlayerVisualsVisible(false);

            if (Body != null)
                Body.velocity = Vector2.zero;
            return true;
        }

        public void ExitVehicle()
        {
            ForceExitVehicle(leaveCarHere: true);
        }

        public void ForceExitVehicle(bool leaveCarHere)
        {
            if (CurrentCar == null)
            {
                ActiveDrivingBodyRadius = 0f;
                SetPlayerVisualsVisible(true);
                return;
            }

            var car = CurrentCar;
            CurrentCar = null;
            ActiveDrivingBodyRadius = 0f;
            car.Exit(leaveCarHere);
            SetPlayerVisualsVisible(true);

            if (Body != null)
                Body.velocity = Vector2.zero;
        }

        /// <summary>
        /// 车 OnDisable（随 CarPos 禁用）时调用：只清驾驶状态，不 SetParent。
        /// </summary>
        public void NotifyCarDisabled(CarVehicle car)
        {
            if (car == null) return;
            if (CurrentCar == car)
                CurrentCar = null;
            ActiveDrivingBodyRadius = 0f;
            SetPlayerVisualsVisible(true);
            if (Body != null)
                Body.velocity = Vector2.zero;

            // 下一帧再拆父节点，避开 Activate/Deactivate 限制
            if (isActiveAndEnabled)
                StartCoroutine(DetachCarNextFrame(car));
        }

        System.Collections.IEnumerator DetachCarNextFrame(CarVehicle car)
        {
            yield return null;
            if (car != null)
                car.DetachFromDriverHierarchy();
        }

        void SetPlayerVisualsVisible(bool visible)
        {
            if (_playerSprite == null || _shadow == null)
                CacheVisuals();

            if (_playerSprite != null)
            {
                if (!visible)
                    _spriteWasActive = _playerSprite.gameObject.activeSelf;
                _playerSprite.gameObject.SetActive(visible && _spriteWasActive);
            }

            if (_shadow != null)
            {
                if (!visible)
                    _shadowWasActive = _shadow.gameObject.activeSelf;
                _shadow.gameObject.SetActive(visible && _shadowWasActive);
            }
        }
    }
}
