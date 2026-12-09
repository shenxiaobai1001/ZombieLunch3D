using System.Collections.Generic;
using Game.CityMap;
using Game.Zombie;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// StartScence 动态氛围：镜头小范围漫游 + 多类型僵尸游荡/待机。
    /// 外观缩放与动画帧率用下方 Tune*（请与主场景 ZombieManager 保持一致）。
    /// </summary>
    public sealed class StartSceneAtmosphere : MonoBehaviour
    {
        [Header("镜头")]
        public Camera TargetCamera;
        [Tooltip("相对初始位置的漫游半宽/半高（世界单位）")]
        public Vector2 CameraWanderHalfExtents = new Vector2(16f, 10f);
        public float CameraMoveSpeed = 2.2f;
        public float CameraRetargetMin = 3.5f;
        public float CameraRetargetMax = 7.5f;

        [Header("僵尸氛围")]
        public int ZombieCount = 16;
        public float SpawnRadius = 38f;
        public float ZombieWanderRadius = 9f;
        public float ZombieMoveSpeedMin = 1.4f;
        public float ZombieMoveSpeedMax = 3.2f;
        public float IdleDurationMin = 1.2f;
        public float IdleDurationMax = 4.5f;
        public float WalkDurationMin = 2.5f;
        public float WalkDurationMax = 6.5f;
        public bool IncludeBoss = true;
        public int MaxBossCount = 1;
        public float ClearRadius = 0.7f;
        public int SpawnAttempts = 48;

        [Header("外观/动画（与 Main 场景 ZombieManager.Tune* 对齐）")]
        public float AnimSpeedScale = 1f;
        public ZombieTune TuneNormal = ZombieTune.Create(ZombieType.Normal);
        public ZombieTune TuneAllstar = ZombieTune.Create(ZombieType.Allstar);
        public ZombieTune TuneBall = ZombieTune.Create(ZombieType.Ball);
        public ZombieTune TuneGiant = ZombieTune.Create(ZombieType.Giant);
        public ZombieTune TuneIcecar = ZombieTune.Create(ZombieType.Icecar);
        public ZombieTune TuneBoss = ZombieTune.Create(ZombieType.Boss);

        static readonly string[] PrefabKeys =
        {
            "Game/Zombie/Zombie_Normal",
            "Game/Zombie/Zombie_Allstar",
            "Game/Zombie/Zombie_Ball",
            "Game/Zombie/Zombie_Giant",
            "Game/Zombie/Zombie_Icecar",
            "Game/Zombie/Zombie_Boss",
        };

        static readonly int[] TypeWeights = { 34, 18, 16, 12, 14, 3 };
        static readonly Collider2D[] OverlapBuf = new Collider2D[32];

        Vector3 _camHome;
        Vector3 _camTarget;
        float _camRetargetAt;
        readonly List<AmbientZombie> _zombies = new List<AmbientZombie>(32);
        List<Vector2> _roadPoints;

        void Awake()
        {
            if (TuneNormal != null) TuneNormal.Type = ZombieType.Normal;
            if (TuneAllstar != null) TuneAllstar.Type = ZombieType.Allstar;
            if (TuneBall != null) TuneBall.Type = ZombieType.Ball;
            if (TuneGiant != null) TuneGiant.Type = ZombieType.Giant;
            if (TuneIcecar != null) TuneIcecar.Type = ZombieType.Icecar;
            if (TuneBoss != null) TuneBoss.Type = ZombieType.Boss;

            if (TargetCamera == null)
                TargetCamera = Camera.main;
            if (TargetCamera != null)
            {
                _camHome = TargetCamera.transform.position;
                _camTarget = _camHome;
            }
        }

        void Start()
        {
            PickNextCameraTarget(immediate: false);
            SpawnAmbientZombies();
        }

        void Update()
        {
            TickCamera(Time.deltaTime);
            for (int i = 0; i < _zombies.Count; i++)
                _zombies[i].Tick(Time.deltaTime);
        }

        void OnDestroy()
        {
            for (int i = 0; i < _zombies.Count; i++)
                _zombies[i].Destroy();
            _zombies.Clear();
        }

        ZombieTune GetTune(ZombieType type)
        {
            switch (type)
            {
                case ZombieType.Allstar: return TuneAllstar ?? ZombieTune.Create(type);
                case ZombieType.Ball: return TuneBall ?? ZombieTune.Create(type);
                case ZombieType.Giant: return TuneGiant ?? ZombieTune.Create(type);
                case ZombieType.Icecar: return TuneIcecar ?? ZombieTune.Create(type);
                case ZombieType.Boss: return TuneBoss ?? ZombieTune.Create(type);
                default: return TuneNormal ?? ZombieTune.Create(ZombieType.Normal);
            }
        }

        void TickCamera(float dt)
        {
            if (TargetCamera == null) return;
            if (Time.time >= _camRetargetAt)
                PickNextCameraTarget(immediate: false);

            var t = TargetCamera.transform;
            Vector3 pos = t.position;
            pos.x = Mathf.MoveTowards(pos.x, _camTarget.x, CameraMoveSpeed * dt);
            pos.y = Mathf.MoveTowards(pos.y, _camTarget.y, CameraMoveSpeed * dt);
            t.position = pos;
        }

        void PickNextCameraTarget(bool immediate)
        {
            float hx = Mathf.Max(0.5f, CameraWanderHalfExtents.x);
            float hy = Mathf.Max(0.5f, CameraWanderHalfExtents.y);
            _camTarget = new Vector3(
                _camHome.x + Random.Range(-hx, hx),
                _camHome.y + Random.Range(-hy, hy),
                _camHome.z);
            if (immediate && TargetCamera != null)
                TargetCamera.transform.position = _camTarget;
            _camRetargetAt = Time.time + Random.Range(
                Mathf.Max(0.5f, CameraRetargetMin),
                Mathf.Max(CameraRetargetMin, CameraRetargetMax));
        }

        void SpawnAmbientZombies()
        {
            int count = Mathf.Max(0, ZombieCount);
            int bossLeft = IncludeBoss ? Mathf.Max(0, MaxBossCount) : 0;
            Vector2 center = new Vector2(_camHome.x, _camHome.y);
            float radius = Mathf.Max(4f, SpawnRadius);
            float clearR = Mathf.Max(0.35f, ClearRadius);
            _roadPoints = CollectRoadPoints(center, radius * 1.6f);

            for (int i = 0; i < count; i++)
            {
                int typeIdx = PickTypeIndex(ref bossLeft);
                var type = (ZombieType)typeIdx;
                var prefab = LoadPrefab(PrefabKeys[typeIdx]);
                if (prefab == null) continue;

                if (!TryFindClearSpawn(center, radius, clearR, out Vector2 spawn))
                    continue;

                Vector3 pos = new Vector3(spawn.x, spawn.y, 0f);
                var go = Instantiate(prefab, pos, Quaternion.identity);
                go.name = $"Ambient_{prefab.name}_{i}";

                var agent = go.GetComponent<ZombieAgent>();
                if (agent == null) agent = go.AddComponent<ZombieAgent>();
                agent.ResolveRefs();
                agent.Alive = true;
                agent.Index = -1;
                if (agent.HurtCollider != null)
                    agent.HurtCollider.enabled = false;
                if (agent.DriverProxy != null)
                {
                    var col = agent.DriverProxy.GetComponent<Collider2D>();
                    if (col != null) col.enabled = false;
                }

                var tune = GetTune(type);
                float vScale = tune.VisualScale > 0.01f ? tune.VisualScale : 1f;
                go.transform.localScale = Vector3.one * vScale;
                if (agent.AnimSet != null)
                    agent.AnimSet.AnimFps = Mathf.Max(0.1f, tune.MoveAnimFps);

                var amb = new AmbientZombie(
                    go.transform,
                    agent,
                    pos,
                    Mathf.Max(1f, ZombieWanderRadius),
                    Random.Range(ZombieMoveSpeedMin, ZombieMoveSpeedMax),
                    IdleDurationMin, IdleDurationMax,
                    WalkDurationMin, WalkDurationMax,
                    clearR,
                    Mathf.Max(0.1f, tune.IdleAnimFps),
                    Mathf.Max(0.1f, tune.MoveAnimFps),
                    Mathf.Max(0.01f, AnimSpeedScale) * Mathf.Max(0.01f, tune.MoveAnimSpeed));
                _zombies.Add(amb);
            }
        }

        bool TryFindClearSpawn(Vector2 center, float radius, float clearR, out Vector2 pos)
        {
            int attempts = Mathf.Max(8, SpawnAttempts);

            if (_roadPoints != null && _roadPoints.Count > 0)
            {
                for (int i = 0; i < attempts; i++)
                {
                    var basePos = _roadPoints[Random.Range(0, _roadPoints.Count)];
                    pos = basePos + Random.insideUnitCircle * (i < attempts / 2 ? 0.8f : 1.8f);
                    if (!OverlapsBuilding(pos, clearR))
                        return true;
                }
            }

            for (int i = 0; i < attempts; i++)
            {
                pos = center + Random.insideUnitCircle * radius;
                if (!OverlapsBuilding(pos, clearR))
                    return true;
            }

            pos = default;
            return false;
        }

        static List<Vector2> CollectRoadPoints(Vector2 center, float radius)
        {
            var list = new List<Vector2>(64);
            float r2 = radius * radius;
            var markers = Object.FindObjectsOfType<CityBlockMarker>();
            for (int i = 0; i < markers.Length; i++)
            {
                var m = markers[i];
                if (m == null || m.Kind != CityBlockKind.Road) continue;
                Vector2 p = m.transform.position;
                if ((p - center).sqrMagnitude > r2) continue;
                list.Add(p);
            }
            return list;
        }

        internal static bool OverlapsBuilding(Vector2 pos, float radius)
        {
            float r = Mathf.Max(0.12f, radius);
            int n = Physics2D.OverlapCircleNonAlloc(pos, r, OverlapBuf);
            for (int i = 0; i < n; i++)
            {
                var col = OverlapBuf[i];
                if (col == null || !col.enabled || col.isTrigger) continue;
                if (IsBuildingCollider(col)) return true;
            }
            return false;
        }

        static bool IsBuildingCollider(Collider2D col)
        {
            if (!col.TryGetComponent(out CityBlockMarker marker))
                marker = col.GetComponentInParent<CityBlockMarker>();
            return marker != null && marker.Kind == CityBlockKind.Building;
        }

        int PickTypeIndex(ref int bossLeft)
        {
            int total = 0;
            for (int i = 0; i < TypeWeights.Length; i++)
            {
                if (i == 5 && bossLeft <= 0) continue;
                total += TypeWeights[i];
            }
            if (total <= 0) return 0;

            int roll = Random.Range(0, total);
            for (int i = 0; i < TypeWeights.Length; i++)
            {
                if (i == 5 && bossLeft <= 0) continue;
                roll -= TypeWeights[i];
                if (roll < 0)
                {
                    if (i == 5) bossLeft--;
                    return i;
                }
            }
            return 0;
        }

        static GameObject LoadPrefab(string key)
        {
            try
            {
                var go = Loaded.Load<GameObject>(key);
                if (go != null) return go;
            }
            catch { /* Yoo 未就绪时走编辑器回退 */ }

#if UNITY_EDITOR
            string path = $"Assets/Game/Resources_moved/Prefabs/{key}.prefab";
            return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
#else
            return null;
#endif
        }

        sealed class AmbientZombie
        {
            readonly Transform _t;
            readonly ZombieAgent _agent;
            readonly Vector2 _home;
            readonly float _wanderR;
            readonly float _speed;
            readonly float _idleMin, _idleMax, _walkMin, _walkMax;
            readonly float _clearR;
            readonly float _idleFps;
            readonly float _moveFps;
            readonly float _animSpeed;

            bool _idle;
            float _stateUntil;
            Vector2 _walkTarget;
            int _dir = 6;
            float _animTime;

            public AmbientZombie(
                Transform t, ZombieAgent agent, Vector3 spawn,
                float wanderR, float speed,
                float idleMin, float idleMax, float walkMin, float walkMax,
                float clearR, float idleFps, float moveFps, float animSpeed)
            {
                _t = t;
                _agent = agent;
                _home = spawn;
                _wanderR = wanderR;
                _speed = speed;
                _idleMin = idleMin;
                _idleMax = idleMax;
                _walkMin = walkMin;
                _walkMax = walkMax;
                _clearR = Mathf.Max(0.2f, clearR);
                _idleFps = idleFps;
                _moveFps = moveFps;
                _animSpeed = Mathf.Max(0.01f, animSpeed);
                EnterIdle();
                ApplyVisual();
            }

            public void Tick(float dt)
            {
                if (_t == null) return;

                if (Time.time >= _stateUntil)
                {
                    if (_idle) EnterWalk();
                    else EnterIdle();
                }

                if (!_idle)
                {
                    Vector2 pos = _t.position;
                    Vector2 to = _walkTarget - pos;
                    float dist = to.magnitude;
                    if (dist < 0.15f)
                    {
                        EnterIdle();
                    }
                    else
                    {
                        Vector2 step = to / dist * (_speed * dt);
                        if (step.sqrMagnitude > dist * dist)
                            step = to;
                        Vector2 next = pos + step;
                        Vector2 fromHome = next - _home;
                        if (fromHome.sqrMagnitude > _wanderR * _wanderR)
                            next = _home + fromHome.normalized * _wanderR;

                        if (OverlapsBuilding(next, _clearR))
                        {
                            EnterIdle();
                        }
                        else
                        {
                            _t.position = new Vector3(next.x, next.y, 0f);
                            if (to.sqrMagnitude > 0.0001f)
                                _dir = ZombieManager.DirIndex(to);
                        }
                    }
                }

                _animTime += dt * _animSpeed;
                ApplyVisual();
            }

            void EnterIdle()
            {
                _idle = true;
                _stateUntil = Time.time + Random.Range(_idleMin, _idleMax);
            }

            void EnterWalk()
            {
                _idle = false;
                _stateUntil = Time.time + Random.Range(_walkMin, _walkMax);
                for (int i = 0; i < 12; i++)
                {
                    float ang = Random.Range(0f, Mathf.PI * 2f);
                    float r = Random.Range(0.4f, 1f) * _wanderR;
                    var cand = _home + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                    if (!OverlapsBuilding(cand, _clearR))
                    {
                        _walkTarget = cand;
                        return;
                    }
                }
                EnterIdle();
            }

            void ApplyVisual()
            {
                if (_agent == null) return;
                var state = _idle ? ZombieState.Idle : ZombieState.Move;
                float fps = _idle ? _idleFps : _moveFps;
                _agent.ApplyVisual(state, _dir, _animTime, _t.position.y, flashing: false, fpsOverride: fps);
            }

            public void Destroy()
            {
                if (_t != null)
                    Object.Destroy(_t.gameObject);
            }
        }
    }
}
