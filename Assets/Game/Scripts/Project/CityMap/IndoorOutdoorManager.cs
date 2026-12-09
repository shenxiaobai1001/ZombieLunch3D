using System.Collections.Generic;
using Game.Item;
using Game.Plant;
using Game.Player2D;
using Game.Zombie;
using UnityEngine;

namespace Game.CityMap
{
    /// <summary>
    /// 室内外自动切换：踩到室外门进入；低于室内门 Y 离开。
    /// 僵尸/植物不走特殊通道：仅能从 isTrigger 的门自然走进。
    /// </summary>
    public sealed class IndoorOutdoorManager : MonoBehaviour
    {
        public static IndoorOutdoorManager Instance { get; private set; }

        public const string DoorTag = "Door";
        const string IndoorPrefabRoot = "Game/CityMap/Buildings_in";
        const string IndoorAssetDir = "Assets/Game/Resources_moved/Prefabs/Game/CityMap/Buildings_in";
        const string FoodPrefabRoot = "Game/Item";

        [Header("进出")]
        [Tooltip("门外额外判定半径；2x2 等大门洞偏小，需要更大一点才能踩到")]
        public float DoorOverlapPadding = 1.25f;
        [Tooltip("搜索附近门的半径")]
        public float DoorSearchRadius = 3.5f;
        public float PlayerEnterOffset = 1.2f;
        public float ExitBelowDoorPadding = 0.15f;
        public float SwitchCooldown = 0.35f;
        [Tooltip("移出室内时相对门外再往下的距离，避免卡回室外墙")]
        public float EvictDownOffset = 4.5f;
        [Tooltip("移出时左右散开半径")]
        public float EvictScatter = 0.8f;
        [Tooltip("登记「走过门」的检测半径（相对门外/室内门）")]
        public float DoorGuestMarkRadius = 1.75f;

        [Header("室内掉落")]
        public int MaxLootSpawns = 5;
        public float FoodRestore = 25f;
        public float GasolineRestore = 25f;
        public int AmmoRestore = 40;
        public float Medicine1Percent = 20f;
        public float Medicine2Percent = 40f;
        [Range(0f, 1f)] public float GasolineSlotChance = 0.22f;
        [Range(0f, 1f)] public float AmmoSlotChance = 0.22f;
        [Range(0f, 1f)] public float MedicineSlotChance = 0.22f;

        public bool IsIndoors { get; private set; }

        sealed class BoundRoom
        {
            public int DoorKey;
            public GameObject OutdoorBuilding;
            public Transform OutdoorDoor;
            public Vector3 OutdoorDoorWorld;
            public Vector3 SpawnAnchor;
            public GameObject Indoor;
            public Transform IndoorDoor;
            public bool LootSpawned;
        }

        BoundRoom _active;
        float _switchReadyTime;
        readonly Collider2D[] _overlapBuf = new Collider2D[24];
        readonly Collider2D[] _doorGuestBuf = new Collider2D[48];
        readonly List<Transform> _itemSlots = new List<Transform>(16);
        readonly Dictionary<int, BoundRoom> _boundRooms = new Dictionary<int, BoundRoom>(32);
        readonly Dictionary<string, string[]> _variantCache = new Dictionary<string, string[]>();
        /// <summary>碰过门才算进过屋；离开时只挪这些人。</summary>
        readonly HashSet<int> _doorZombies = new HashSet<int>(32);
        readonly HashSet<int> _doorPlants = new HashSet<int>(32);

        public static IndoorOutdoorManager Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject(nameof(IndoorOutdoorManager));
            return go.AddComponent<IndoorOutdoorManager>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (var kv in _boundRooms)
            {
                var room = kv.Value;
                if (room?.Indoor != null)
                    Destroy(room.Indoor);
            }
            _boundRooms.Clear();
        }

        void Update()
        {
            if (Player2DStats.Instance != null && Player2DStats.Instance.IsDead) return;
            if (Player2DVehicle.Instance != null && Player2DVehicle.Instance.IsDriving) return;
            if (Time.time < _switchReadyTime) return;

            if (IsIndoors)
            {
                TickMarkDoorGuests();
                TickAutoExit();
            }
            else
                TickAutoEnter();
        }

        void TickAutoEnter()
        {
            if (!TryFindOutdoorDoor(out var door)) return;
            EnterIndoor(door);
        }

        void TickAutoExit()
        {
            var player = ResolvePlayer();
            if (player == null || _active?.IndoorDoor == null) return;

            // 玩家低于室内门 → 离开
            if (player.position.y >= _active.IndoorDoor.position.y - ExitBelowDoorPadding)
                return;
            ExitIndoor();
        }

        /// <summary>已废弃按键进出；保留空实现避免旧调用报错。</summary>
        public bool TryInteract() => false;

        bool TryFindOutdoorDoor(out Transform door)
        {
            door = null;
            var player = ResolvePlayer();
            if (player == null) return false;

            float searchR = Mathf.Max(1.8f, DoorSearchRadius) + Mathf.Max(0f, DoorOverlapPadding);
            int n = Physics2D.OverlapCircleNonAlloc(player.position, searchR, _overlapBuf);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var col = _overlapBuf[i];
                if (col == null || !col.isTrigger) continue;
                if (!col.CompareTag(DoorTag)) continue;
                if (IsIndoorDoorCollider(col)) continue;
                if (!IsOverlapping(player.position, col)) continue;

                float d = ((Vector2)col.bounds.ClosestPoint(player.position) - (Vector2)player.position).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                door = col.transform;
            }
            return door != null;
        }

        static Transform ResolvePlayer()
        {
            if (Player2DVehicle.Instance != null)
                return Player2DVehicle.Instance.transform;
            var stats = Player2DStats.Instance;
            return stats != null ? stats.transform : null;
        }

        bool IsOverlapping(Vector2 playerPos, Collider2D doorCol)
        {
            if (doorCol == null) return false;
            if (doorCol.OverlapPoint(playerPos)) return true;
            var closest = (Vector2)doorCol.bounds.ClosestPoint(playerPos);
            float pad = DoorOverlapPadding;
            return (closest - playerPos).sqrMagnitude <= pad * pad;
        }

        bool IsIndoorDoorCollider(Collider2D col)
        {
            if (col == null) return false;
            foreach (var kv in _boundRooms)
            {
                var indoor = kv.Value?.Indoor;
                if (indoor != null && col.transform.IsChildOf(indoor.transform))
                    return true;
            }
            return false;
        }

        bool EnterIndoor(Transform outdoorDoor)
        {
            if (outdoorDoor == null || IsIndoors) return false;
            if (!TryParseBuildingId(outdoorDoor.name, out string id))
            {
                Debug.LogWarning($"[Indoor] 无法解析门编号: {outdoorDoor.name}");
                return false;
            }

            int key = outdoorDoor.GetInstanceID();
            BoundRoom room;
            if (_boundRooms.TryGetValue(key, out room) && room.Indoor != null)
            {
                // 已绑定：复用同一室内，不重刷道具
                ActivateBoundRoom(room);
            }
            else
            {
                var prefab = LoadRandomIndoorPrefab(id);
                if (prefab == null)
                {
                    Debug.LogWarning($"[Indoor] 未找到室内预制 Buildings_in{id}_*");
                    return false;
                }

                Transform anchor = outdoorDoor.childCount > 0 ? outdoorDoor.GetChild(0) : outdoorDoor;
                room = new BoundRoom
                {
                    DoorKey = key,
                    OutdoorDoor = outdoorDoor,
                    OutdoorDoorWorld = outdoorDoor.position,
                    SpawnAnchor = anchor.position,
                    OutdoorBuilding = FindOutdoorBuildingRoot(outdoorDoor),
                    LootSpawned = false,
                };

                room.Indoor = Instantiate(prefab, room.SpawnAnchor, Quaternion.identity);
                room.Indoor.name = prefab.name;
                EnsureIndoorMarker(room.Indoor);
                room.IndoorDoor = FindIndoorDoor(room.Indoor.transform);
                _boundRooms[key] = room;

                ActivateBoundRoom(room);

                // 仅首次进入刷一次道具，之后进出不再生成
                SpawnIndoorLoot(room.Indoor.transform);
                room.LootSpawned = true;
            }

            _doorZombies.Clear();
            _doorPlants.Clear();
            PlacePlayerNearDoor(room.IndoorDoor, room.SpawnAnchor, inward: true);
            IsIndoors = true;
            _switchReadyTime = Time.time + SwitchCooldown;
            return true;
        }

        void ActivateBoundRoom(BoundRoom room)
        {
            _active = room;
            if (room.OutdoorBuilding != null)
                room.OutdoorBuilding.SetActive(false);
            if (room.Indoor != null && !room.Indoor.activeSelf)
                room.Indoor.SetActive(true);
        }

        void ExitIndoor()
        {
            if (!IsIndoors || _active == null) return;

            var room = _active;
            // 玩家落点
            Vector3 playerExit = room.OutdoorDoorWorld + Vector3.down * PlayerEnterOffset;
            // 真正进过门的僵尸/植物再往下，躲开室外建筑恢复后的墙体
            Vector3 evictExit = room.OutdoorDoorWorld + Vector3.down * Mathf.Max(PlayerEnterOffset + 1.5f, EvictDownOffset);
            float stillInsideMinY = room.OutdoorDoorWorld.y + 0.1f;
            EvictDoorGuests(evictExit, stillInsideMinY);

            // 隐藏室内并保留绑定（含剩余未拾取道具），恢复室外建筑
            if (room.Indoor != null)
                room.Indoor.SetActive(false);
            if (room.OutdoorBuilding != null)
                room.OutdoorBuilding.SetActive(true);

            // 只把刚挪出来、仍叠墙的进门客人再顶开（不扫门口周围所有怪）
            if (ZombieManager.Instance != null)
                ZombieManager.Instance.PushClearIdsOfBuildings(_doorZombies, Vector2.down, 8);
            if (PlantManager.Instance != null)
                PlantManager.Instance.PushClearIdsOfBuildings(_doorPlants, Vector2.down, 8);

            _doorZombies.Clear();
            _doorPlants.Clear();
            PlacePlayerAt(playerExit);

            IsIndoors = false;
            _active = null;
            _switchReadyTime = Time.time + SwitchCooldown;
        }

        /// <summary>在室内时登记碰过门的僵尸/植物；围在屋外的不算。</summary>
        void TickMarkDoorGuests()
        {
            if (_active == null) return;
            float r = Mathf.Max(0.8f, DoorGuestMarkRadius);
            // 必须贴近门且已经高于门（走过门洞），门外贴着/围着的一律不算
            if (_active.IndoorDoor != null)
            {
                var doorPos = _active.IndoorDoor.position;
                MarkDoorGuestsAt(doorPos, r, minY: doorPos.y + 0.2f);
            }
            MarkDoorGuestsAt(_active.OutdoorDoorWorld, r, minY: _active.OutdoorDoorWorld.y + 0.2f);
        }

        void MarkDoorGuestsAt(Vector3 world, float radius, float? minY)
        {
            // 物理碰撞（HurtCollider 碰到门）
            int n = Physics2D.OverlapCircleNonAlloc(world, radius, _doorGuestBuf);
            for (int i = 0; i < n; i++)
            {
                var col = _doorGuestBuf[i];
                if (col == null) continue;
                var zh = col.GetComponent<ZombieHurtProxy>()
                         ?? col.GetComponentInParent<ZombieHurtProxy>();
                if (zh != null && zh.Owner != null && zh.Owner.Index >= 0)
                {
                    Vector2 p = zh.Owner.transform.position;
                    if (!minY.HasValue || p.y >= minY.Value)
                        _doorZombies.Add(zh.Owner.Index);
                }

                var pa = col.GetComponent<PlantAgent>()
                         ?? col.GetComponentInParent<PlantAgent>();
                if (pa != null && pa.Index >= 0)
                {
                    Vector2 p = pa.transform.position;
                    if (!minY.HasValue || p.y >= minY.Value)
                        _doorPlants.Add(pa.Index);
                }
            }

            // 逻辑坐标靠近门（部分单位碰撞体可能对不上门 trigger）
            if (ZombieManager.Instance != null)
                ZombieManager.Instance.CollectIndicesNear(world, radius, _doorZombies, minY);
            if (PlantManager.Instance != null)
                PlantManager.Instance.CollectIndicesNear(world, radius, _doorPlants, minY);
        }

        void EvictDoorGuests(Vector3 outdoorExit, float stillInsideMinY)
        {
            Vector2 exit = outdoorExit;
            if (ZombieManager.Instance != null)
                ZombieManager.Instance.EvictIds(_doorZombies, stillInsideMinY, exit, EvictScatter);
            if (PlantManager.Instance != null)
                PlantManager.Instance.EvictIds(_doorPlants, stillInsideMinY, exit, EvictScatter);
        }

        static bool TryGetIndoorBounds(GameObject indoor, out Bounds bounds)
        {
            bounds = default;
            if (indoor == null) return false;

            var renderers = indoor.GetComponentsInChildren<Renderer>(true);
            bool any = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                if (!any)
                {
                    bounds = r.bounds;
                    any = true;
                }
                else bounds.Encapsulate(r.bounds);
            }

            if (any) return true;

            var cols = indoor.GetComponentsInChildren<Collider2D>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                var c = cols[i];
                if (c == null) continue;
                if (!any)
                {
                    bounds = c.bounds;
                    any = true;
                }
                else bounds.Encapsulate(c.bounds);
            }
            return any;
        }

        void PlacePlayerNearDoor(Transform door, Vector3 spawnAnchor, bool inward)
        {
            if (door == null)
            {
                PlacePlayerAt(spawnAnchor);
                return;
            }

            Vector3 pos = door.position;
            Vector3 dir = spawnAnchor - door.position;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.up;
            if (inward)
                pos += dir.normalized * PlayerEnterOffset;
            else
                pos += Vector3.down * PlayerEnterOffset;
            PlacePlayerAt(pos);
        }

        static void PlacePlayerAt(Vector3 worldPos)
        {
            var player = ResolvePlayer();
            if (player == null) return;
            worldPos.z = player.position.z;
            player.position = worldPos;
            var rb = Player2DVehicle.Instance != null ? Player2DVehicle.Instance.Body : null;
            if (rb != null)
            {
                rb.velocity = Vector2.zero;
                rb.position = worldPos;
            }
        }

        static GameObject FindOutdoorBuildingRoot(Transform door)
        {
            var marker = door.GetComponentInParent<CityBlockMarker>();
            if (marker != null && marker.Kind == CityBlockKind.Building)
                return marker.gameObject;

            Transform t = door;
            while (t.parent != null)
            {
                if (t.name.StartsWith("Building_"))
                    return t.gameObject;
                t = t.parent;
            }
            return door.root != null ? door.root.gameObject : door.gameObject;
        }

        static Transform FindIndoorDoor(Transform indoorRoot)
        {
            if (indoorRoot == null) return null;
            var cols = indoorRoot.GetComponentsInChildren<Collider2D>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null && cols[i].CompareTag(DoorTag))
                    return cols[i].transform;
            }

            var all = indoorRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == "Door")
                    return all[i];
            }
            return null;
        }

        static void EnsureIndoorMarker(GameObject indoor)
        {
            if (indoor == null) return;
            var marker = indoor.GetComponent<CityBlockMarker>();
            if (marker == null) marker = indoor.AddComponent<CityBlockMarker>();
            marker.Kind = CityBlockKind.Building;
            marker.LayoutId = indoor.name;
        }

        void SpawnIndoorLoot(Transform indoorRoot)
        {
            CollectItemSlots(indoorRoot, _itemSlots);
            if (_itemSlots.Count == 0) return;

            Shuffle(_itemSlots);
            int lootCount = Mathf.Clamp(Random.Range(1, MaxLootSpawns + 1), 1, _itemSlots.Count);
            for (int i = 0; i < lootCount; i++)
                SpawnRandomLootAt(indoorRoot, _itemSlots[i].position);

            int extra = lootCount;
            if (extra < _itemSlots.Count && Random.value < 0.8f)
                SpawnLootAt(indoorRoot, _itemSlots[extra++].position, WorldItemKind.Gasoline, GasolineRestore);
            if (extra < _itemSlots.Count && Random.value < 0.8f)
                SpawnLootAt(indoorRoot, _itemSlots[extra++].position, WorldItemKind.Ammo, AmmoRestore);
            if (extra < _itemSlots.Count && Random.value < 0.8f)
                SpawnRandomMedicineAt(indoorRoot, _itemSlots[extra].position);
        }

        void SpawnRandomLootAt(Transform indoorRoot, Vector3 pos)
        {
            float roll = Random.value;
            float a = AmmoSlotChance;
            float g = a + GasolineSlotChance;
            float m = g + MedicineSlotChance;
            if (roll < a)
                SpawnLootAt(indoorRoot, pos, WorldItemKind.Ammo, AmmoRestore);
            else if (roll < g)
                SpawnLootAt(indoorRoot, pos, WorldItemKind.Gasoline, GasolineRestore);
            else if (roll < m)
                SpawnRandomMedicineAt(indoorRoot, pos);
            else
                SpawnRandomFoodAt(indoorRoot, pos);
        }

        void SpawnRandomMedicineAt(Transform indoorRoot, Vector3 pos)
        {
            bool strong = Random.value < 0.45f;
            string key = strong ? "medicine2" : "medicine1";
            float pct = strong ? Medicine2Percent : Medicine1Percent;
            var prefab = TryLoadPrefabExisting($"{FoodPrefabRoot}/{key}");
            if (prefab == null) return;
            var go = Instantiate(prefab, pos, Quaternion.identity, indoorRoot);
            go.name = key;
            WorldItemPickup.Ensure(go, WorldItemKind.Medicine, pct);
        }

        void SpawnRandomFoodAt(Transform indoorRoot, Vector3 pos)
        {
            string[] foods = { "Food1", "Food2", "Food3" };
            string name = foods[Random.Range(0, foods.Length)];
            var prefab = TryLoadPrefabExisting($"{FoodPrefabRoot}/{name}");
            if (prefab == null) return;
            var go = Instantiate(prefab, pos, Quaternion.identity, indoorRoot);
            go.name = name;
            WorldItemPickup.Ensure(go, WorldItemKind.Food, FoodRestore);
        }

        void SpawnLootAt(Transform indoorRoot, Vector3 pos, WorldItemKind kind, float amount)
        {
            string key = kind switch
            {
                WorldItemKind.Gasoline => "Gasoline",
                WorldItemKind.Ammo => "ammo",
                WorldItemKind.Medicine => "medicine1",
                _ => "Food1",
            };
            var prefab = TryLoadPrefabExisting($"{FoodPrefabRoot}/{key}");
            if (prefab == null) return;
            var go = Instantiate(prefab, pos, Quaternion.identity, indoorRoot);
            go.name = key;
            WorldItemPickup.Ensure(go, kind, amount);
        }

        static void CollectItemSlots(Transform root, List<Transform> dst)
        {
            dst.Clear();
            if (root == null) return;
            Transform itemRoot = null;
            var all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                var t = all[i];
                if (t == null || t == root) continue;
                if (!string.Equals(t.name, "item", System.StringComparison.OrdinalIgnoreCase))
                    continue;
                if (t.childCount > 0)
                {
                    itemRoot = t;
                    break;
                }
            }

            if (itemRoot == null) return;
            for (int i = 0; i < itemRoot.childCount; i++)
                dst.Add(itemRoot.GetChild(i));
        }

        static void Shuffle(List<Transform> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                var tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }

        public static bool TryParseBuildingId(string doorName, out string id)
        {
            id = null;
            if (string.IsNullOrEmpty(doorName)) return false;
            const string prefix = "Door_";
            int idx = doorName.IndexOf(prefix, System.StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return false;
            id = doorName.Substring(idx + prefix.Length).Trim();
            return !string.IsNullOrEmpty(id);
        }

        GameObject LoadRandomIndoorPrefab(string id)
        {
            if (!_variantCache.TryGetValue(id, out var variants))
            {
                variants = DiscoverIndoorVariants(id);
                _variantCache[id] = variants;
            }

            if (variants == null || variants.Length == 0) return null;
            string pick = variants[Random.Range(0, variants.Length)];
            return TryLoadPrefabExisting(pick);
        }

        static string[] DiscoverIndoorVariants(string id)
        {
            var found = new List<string>(4);
            string prefix = $"Buildings_in{id}_";

#if UNITY_EDITOR
            if (UnityEditor.AssetDatabase.IsValidFolder(IndoorAssetDir))
            {
                var guids = UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { IndoorAssetDir });
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
                    string file = System.IO.Path.GetFileNameWithoutExtension(path);
                    if (file == null || !file.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
                        continue;
                    found.Add($"{IndoorPrefabRoot}/{file}");
                }
            }
#endif

            if (found.Count == 0)
            {
                // 运行时：从 _1 连续试到第一个缺失为止，避免 DF_2/3/4 这类无效 location 刷屏
                for (int v = 1; v <= 8; v++)
                {
                    string key = $"{IndoorPrefabRoot}/{prefix}{v}";
                    if (TryLoadPrefabExisting(key) == null)
                        break;
                    found.Add(key);
                }
            }

            return found.ToArray();
        }

        static GameObject TryLoadPrefabExisting(string keyUnderPrefabs)
        {
#if UNITY_EDITOR
            string path = $"Assets/Game/Resources_moved/Prefabs/{keyUnderPrefabs}.prefab";
            var fromEditor = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (fromEditor != null) return fromEditor;
            // 编辑器下资源不存在就别打 Yoo
            return null;
#else
            try { return Loaded.Load<GameObject>(keyUnderPrefabs); }
            catch { return null; }
#endif
        }
    }
}
