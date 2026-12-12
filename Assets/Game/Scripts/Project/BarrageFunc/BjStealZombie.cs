using System.Collections;
using System.Collections.Generic;
using Game.Plant;
using UnityEngine;

namespace Game.BarrageFunc
{
    /// <summary>
    /// 偷偷僵尸：从屏顶落到可偷植物上，抓起后带走。
    /// 独立于 ZombieManager，植物不会锁定；可被玩家子弹/近战打死。
    /// </summary>
    public sealed class BjStealZombie : MonoBehaviour
    {
        public const string PrefabKey = "Game/Zombie/BJZombie";
        public const string SfxAppear = "Mod/偷偷僵尸";
        public const string SfxDeath = "Game/Zombie/气球僵尸死亡";

        public float MaxHp = 5f;
        public float FallDuration = 1.5f;
        public float RiseDuration = 1f;
        public float ShakeAmp = 0.35f;
        public float ShakeHalfPeriod = 0.12f;
        public float ArmTween = 0.22f;
        public float HurtRadius = 1.1f;

        static readonly List<BjStealZombie> Alive = new List<BjStealZombie>(8);

        Transform _rightArm;
        Transform _leftArm;
        Transform _plantPos;
        readonly List<GameObject> _openHands = new List<GameObject>(4);
        readonly List<GameObject> _closeHands = new List<GameObject>(4);
        SpriteRenderer[] _srs;
        Collider2D _hurtCol;

        float _hp;
        bool _dead;
        bool _carrying;
        PlantAgent _carried;
        PlantType _carriedType;
        Coroutine _routine;

        public bool IsAlive => !_dead && isActiveAndEnabled;

        void OnEnable()
        {
            if (!Alive.Contains(this))
                Alive.Add(this);
        }

        void OnDisable()
        {
            Alive.Remove(this);
        }

        public static bool TrySpawnOne()
        {
            var pm = PlantManager.Instance ?? PlantManager.Ensure();
            if (pm == null) return false;
            if (!pm.TryPickRandomStealablePlant(out int plantIdx, out Vector2 plantPos))
            {
                Debug.LogWarning("[偷偷僵尸] 场上没有可偷植物（向日葵/射手/坚果）");
                return false;
            }

            GameObject prefab = null;
            try { prefab = Loaded.Load<GameObject>(PrefabKey); }
            catch (System.Exception e)
            {
                Debug.LogError($"[偷偷僵尸] 加载失败 {PrefabKey}: {e.Message}");
                return false;
            }
            if (prefab == null) return false;

            Vector2 spawn = plantPos;
            var cam = Camera.main;
            if (cam != null && cam.orthographic)
                spawn.y = cam.transform.position.y + cam.orthographicSize + Random.Range(2f, 5f);
            else
                spawn.y = plantPos.y + 18f;

            var go = Object.Instantiate(prefab, new Vector3(spawn.x, spawn.y, 0f), Quaternion.identity);
            go.name = "BJZombie_Steal";
            var bj = go.GetComponent<BjStealZombie>();
            if (bj == null) bj = go.AddComponent<BjStealZombie>();
            bj.Begin(plantIdx, plantPos, spawn);
            return true;
        }

        public static bool TryHitBulletSweep(Vector2 from, Vector2 to, float radius, float damage)
        {
            if (Alive.Count == 0 || damage <= 0f) return false;
            float r = Mathf.Max(0.2f, radius);
            float r2 = r * r;
            bool hit = false;
            for (int i = Alive.Count - 1; i >= 0; i--)
            {
                var z = Alive[i];
                if (z == null || !z.IsAlive) continue;
                Vector2 p = z.transform.position;
                if (DistPointToSegmentSq(p, from, to) > r2) continue;
                z.TakeDamage(damage);
                hit = true;
            }
            return hit;
        }

        public static bool TryMeleeHit(Collider2D hitbox, float damage, HashSet<int> alreadyHitIds)
        {
            if (hitbox == null || !hitbox.enabled || Alive.Count == 0) return false;
            bool any = false;
            for (int i = Alive.Count - 1; i >= 0; i--)
            {
                var z = Alive[i];
                if (z == null || !z.IsAlive || z._hurtCol == null) continue;
                int id = z.GetInstanceID();
                if (alreadyHitIds != null && alreadyHitIds.Contains(id)) continue;
                Vector2 closest = hitbox.ClosestPoint(z.transform.position);
                float lim = z.HurtRadius + 0.15f;
                if ((closest - (Vector2)z.transform.position).sqrMagnitude > lim * lim
                    && !hitbox.bounds.Intersects(z._hurtCol.bounds))
                    continue;
                if (alreadyHitIds != null) alreadyHitIds.Add(id);
                z.TakeDamage(damage);
                any = true;
            }
            return any;
        }

        void Begin(int plantIndex, Vector2 plantWorldPos, Vector2 spawnPos)
        {
            ResolveParts();
            EnsureHurtCollider();
            SetHandsOpen(true);
            ResetArmAngles();
            _hp = MaxHp;
            _dead = false;
            _carrying = false;
            _carried = null;
            transform.position = new Vector3(spawnPos.x, spawnPos.y, 0f);
            Sound.PlaySound(SfxAppear, show_warn_log: false);
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(CoSteal(plantIndex, plantWorldPos, spawnPos));
        }

        void ResolveParts()
        {
            _rightArm = transform.Find("RightArm");
            _leftArm = transform.Find("LeftArm");
            _plantPos = transform.Find("plantPos");
            _openHands.Clear();
            _closeHands.Clear();
            CollectNamed(transform, "OpenHand", _openHands);
            CollectNamed(transform, "CloseHand", _closeHands);
            // 兼容用户说的 openarm/closearm
            CollectNamed(transform, "OpenArm", _openHands);
            CollectNamed(transform, "CloseArm", _closeHands);
            _srs = GetComponentsInChildren<SpriteRenderer>(true);
        }

        static void CollectNamed(Transform root, string name, List<GameObject> dst)
        {
            var all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == name)
                    dst.Add(all[i].gameObject);
            }
        }

        void EnsureHurtCollider()
        {
            _hurtCol = GetComponent<Collider2D>();
            if (_hurtCol == null)
            {
                var box = gameObject.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(HurtRadius * 1.6f, HurtRadius * 2.4f);
                box.offset = new Vector2(0f, 0.2f);
                _hurtCol = box;
            }
            else
            {
                _hurtCol.isTrigger = true;
            }

            // 子弹 OnTrigger / 近战 Overlap 用
            if (GetComponent<BjStealHurtProxy>() == null)
                gameObject.AddComponent<BjStealHurtProxy>();
        }

        IEnumerator CoSteal(int plantIndex, Vector2 plantPos, Vector2 spawnPos)
        {
            // 1) 下落
            float t = 0f;
            while (t < FallDuration && !_dead)
            {
                // 植物可能已被毁，尽量追当前位置
                if (PlantManager.Instance != null &&
                    PlantManager.Instance.TryGetPlantPos(plantIndex, out var live, out _))
                    plantPos = live;

                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / FallDuration);
                float ease = u * u;
                Vector2 p = Vector2.Lerp(spawnPos, plantPos, ease);
                // 保持垂直对齐植物 X（轻微跟随）
                p.x = Mathf.Lerp(spawnPos.x, plantPos.x, ease);
                transform.position = new Vector3(p.x, p.y, 0f);
                yield return null;
            }
            if (_dead) yield break;

            transform.position = new Vector3(plantPos.x, plantPos.y, 0f);

            // 2) 上下摇两下
            Vector2 basePos = transform.position;
            for (int i = 0; i < 2 && !_dead; i++)
            {
                yield return CoShakeOnce(basePos);
            }
            if (_dead) yield break;
            transform.position = new Vector3(basePos.x, basePos.y, 0f);

            // 3) 张臂抓取
            yield return CoGrabPose();
            if (_dead) yield break;

            // 4) 挂上植物
            if (PlantManager.Instance == null ||
                !PlantManager.Instance.TryDetachForSteal(plantIndex, out _carried, out _carriedType))
            {
                Debug.LogWarning("[偷偷僵尸] 抓取失败，植物已不在");
                Die(dropPlant: false);
                yield break;
            }

            _carrying = true;
            var attach = _plantPos != null ? _plantPos : transform;
            _carried.transform.SetParent(attach, true);
            _carried.transform.localPosition = Vector3.zero;
            _carried.transform.localRotation = Quaternion.identity;
            if (_carried.HurtCollider != null)
                _carried.HurtCollider.enabled = false;

            // 5) 带离屏幕
            Vector2 riseStart = transform.position;
            float riseTargetY = riseStart.y + 20f;
            var cam = Camera.main;
            if (cam != null && cam.orthographic)
                riseTargetY = cam.transform.position.y + cam.orthographicSize + 4f;

            t = 0f;
            while (t < RiseDuration && !_dead)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / RiseDuration);
                float y = Mathf.Lerp(riseStart.y, riseTargetY, u * u);
                transform.position = new Vector3(riseStart.x, y, 0f);
                yield return null;
            }

            if (_dead) yield break;

            // 成功带走：销毁植物与自身
            DiscardCarriedPlant();
            DestroySelf();
        }

        IEnumerator CoShakeOnce(Vector2 basePos)
        {
            float half = Mathf.Max(0.05f, ShakeHalfPeriod);
            float amp = ShakeAmp;
            float t = 0f;
            while (t < half && !_dead)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / half);
                transform.position = new Vector3(basePos.x, basePos.y + amp * u, 0f);
                yield return null;
            }
            t = 0f;
            while (t < half && !_dead)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / half);
                transform.position = new Vector3(basePos.x, basePos.y + amp * (1f - u), 0f);
                yield return null;
            }
            t = 0f;
            while (t < half && !_dead)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / half);
                transform.position = new Vector3(basePos.x, basePos.y - amp * u, 0f);
                yield return null;
            }
            t = 0f;
            while (t < half && !_dead)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / half);
                transform.position = new Vector3(basePos.x, basePos.y - amp * (1f - u), 0f);
                yield return null;
            }
        }

        IEnumerator CoGrabPose()
        {
            Quaternion rightFrom = _rightArm != null ? _rightArm.localRotation : Quaternion.identity;
            Quaternion leftFrom = _leftArm != null ? _leftArm.localRotation : Quaternion.identity;
            Quaternion rightTo = Quaternion.Euler(0f, 0f, -77f);
            Quaternion leftTo = Quaternion.Euler(0f, 0f, 77f);

            float t = 0f;
            float dur = Mathf.Max(0.05f, ArmTween);
            while (t < dur && !_dead)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                if (_rightArm != null)
                    _rightArm.localRotation = Quaternion.Slerp(rightFrom, rightTo, u);
                if (_leftArm != null)
                    _leftArm.localRotation = Quaternion.Slerp(leftFrom, leftTo, u);
                yield return null;
            }
            if (_rightArm != null) _rightArm.localRotation = rightTo;
            if (_leftArm != null) _leftArm.localRotation = leftTo;
            SetHandsOpen(false);
        }

        void SetHandsOpen(bool open)
        {
            for (int i = 0; i < _openHands.Count; i++)
                if (_openHands[i] != null) _openHands[i].SetActive(open);
            for (int i = 0; i < _closeHands.Count; i++)
                if (_closeHands[i] != null) _closeHands[i].SetActive(!open);
        }

        void ResetArmAngles()
        {
            if (_rightArm != null) _rightArm.localRotation = Quaternion.identity;
            if (_leftArm != null) _leftArm.localRotation = Quaternion.identity;
        }

        public void TakeDamage(float damage)
        {
            if (_dead || damage <= 0f) return;
            _hp -= damage;
            Flash();
            if (_hp <= 0f)
                Die(dropPlant: true);
        }

        void Flash()
        {
            if (_srs == null) return;
            StopCoroutine(nameof(CoFlash));
            StartCoroutine(CoFlash());
        }

        IEnumerator CoFlash()
        {
            SetTint(new Color(1f, 0.55f, 0.55f, 1f));
            yield return new WaitForSeconds(0.08f);
            SetTint(Color.white);
        }

        void SetTint(Color c)
        {
            if (_srs == null) return;
            for (int i = 0; i < _srs.Length; i++)
                if (_srs[i] != null) _srs[i].color = c;
        }

        void Die(bool dropPlant)
        {
            if (_dead) return;
            _dead = true;
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }

            Sound.PlaySound(SfxDeath, show_warn_log: false);

            if (_carrying && dropPlant)
                DropCarriedPlant();
            else if (_carrying)
                DiscardCarriedPlant();

            DestroySelf();
        }

        void DropCarriedPlant()
        {
            if (_carried == null) return;
            Vector2 pos = _carried.transform.position;
            var type = _carriedType;
            // 先回池被偷的表现体，再在落点重生一只同类型
            _carried.transform.SetParent(null, true);
            _carried.Unbind();
            _carried = null;
            _carrying = false;
            if (PlantManager.Instance != null)
                PlantManager.Instance.SpawnAt(type, pos);
        }

        void DiscardCarriedPlant()
        {
            if (_carried == null) return;
            _carried.transform.SetParent(null, true);
            _carried.Unbind();
            _carried = null;
            _carrying = false;
        }

        void DestroySelf()
        {
            Alive.Remove(this);
            Destroy(gameObject);
        }

        static float DistPointToSegmentSq(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float ab2 = ab.sqrMagnitude;
            if (ab2 < 1e-8f) return (p - a).sqrMagnitude;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab2);
            Vector2 proj = a + ab * t;
            return (p - proj).sqrMagnitude;
        }
    }

    /// <summary>供子弹 Trigger / 近战 Overlap 命中偷偷僵尸。</summary>
    public sealed class BjStealHurtProxy : MonoBehaviour
    {
        public BjStealZombie Owner;

        void Awake()
        {
            if (Owner == null)
                Owner = GetComponent<BjStealZombie>() ?? GetComponentInParent<BjStealZombie>();
        }

        public void ApplyBullet(float damage, Vector2 hitPoint, Vector2 knockDir)
        {
            if (Owner != null)
                Owner.TakeDamage(damage);
        }
    }
}
