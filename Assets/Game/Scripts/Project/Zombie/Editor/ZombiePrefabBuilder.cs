using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.CityMap;
using UnityEditor;
using UnityEngine;

namespace Game.Zombie.Editor
{
    /// <summary>
    /// 从 Assets/Model/Sprites/Zombie 序列帧生成预制体与动画表。请在菜单手动执行。
    /// </summary>
    public static class ZombiePrefabBuilder
    {
        const string SpriteRoot = "Assets/Model/Sprites/Zombie";
        const string PrefabDir = "Assets/Game/Resources_moved/Prefabs/Game/Zombie";

        static readonly string[] DirFolders =
        {
            "Right", "UP_Right", "Up", "UP_Left", "Left", "Under_Left", "Under", "Under_Right"
        };

        struct TypeDef
        {
            public ZombieType Type;
            public string Folder;
            public string PrefabName;
            public bool HasLegs;
            public bool HasIdle;
            public bool HasAttack;
            public bool HasAttack2;
            public string BodyIdle;
            public string BodyMove;
            public string BodyAtk;
            public string BodyAtk2;
            public string LegIdle;
            public string LegMove;
            public bool SingleLayer; // Ball / Icecar / Boss
            public bool Icecar;
            public bool Boss;
        }

        static readonly TypeDef[] Types =
        {
            new TypeDef
            {
                Type = ZombieType.Normal, Folder = "NormalZmobie", PrefabName = "Zombie_Normal",
                HasLegs = true, HasIdle = true, HasAttack = true,
                BodyIdle = "Body/Idle", BodyMove = "Body/Move", BodyAtk = "Body/Atk",
                LegIdle = "Leg/Move", LegMove = "Leg/Move"
            },
            new TypeDef
            {
                Type = ZombieType.Allstar, Folder = "AllstarOutPut", PrefabName = "Zombie_Allstar",
                HasLegs = true, HasIdle = true, HasAttack = true,
                BodyIdle = "Body/Idle", BodyMove = "Body/move", BodyAtk = "Body/atk",
                LegIdle = "Leg/Idle", LegMove = "Leg/move"
            },
            new TypeDef
            {
                Type = ZombieType.Giant, Folder = "Giant", PrefabName = "Zombie_Giant",
                HasLegs = true, HasIdle = false, HasAttack = true,
                BodyIdle = "Body/move", BodyMove = "Body/move", BodyAtk = "Body/atk",
                LegIdle = "Leg/move", LegMove = "Leg/move"
            },
            new TypeDef
            {
                Type = ZombieType.Ball, Folder = "Ballzombie", PrefabName = "Zombie_Ball",
                HasLegs = false, HasIdle = false, HasAttack = true, SingleLayer = true,
                BodyIdle = "move", BodyMove = "move", BodyAtk = "atk"
            },
            new TypeDef
            {
                Type = ZombieType.Icecar, Folder = "Icecar", PrefabName = "Zombie_Icecar",
                HasLegs = false, HasIdle = false, HasAttack = false, SingleLayer = true, Icecar = true,
                BodyIdle = "move", BodyMove = "move", BodyAtk = "move"
            },
            new TypeDef
            {
                Type = ZombieType.Boss, Folder = "Boss", PrefabName = "Zombie_Boss",
                HasLegs = false, HasIdle = true, HasAttack = true, HasAttack2 = true, SingleLayer = true, Boss = true,
                BodyIdle = "idle", BodyMove = "move", BodyAtk = "atk", BodyAtk2 = "atk2"
            },
        };

        [MenuItem("Game/Zombie/Build Prefabs & Anim")]
        public static void BuildAll()
        {
            // 贴图若仍是 Default 而非 Sprite，动画表会全空 → 运行时看不见（不改已有 PPU）
            EnsureZombieTexturesAsSprites(ppu: -1f);
            EnsureFolder(PrefabDir);
            int ok = 0;
            foreach (var def in Types)
            {
                if (BuildOne(def)) ok++;
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("Zombie Prefabs",
                $"已生成/更新 {ok}/{Types.Length} 个预制体到：\n{PrefabDir}\n\n" +
                "含 Boss。请再执行：\n" +
                "• Game → Zombie → Build Boss Ball Prefabs（冰/火球占位）\n" +
                "• Game → Zombie → Setup Manager In Open Scene\n" +
                "Boss 预制体下 BallPos / SpawnPos 八向子节点可调吐球与召唤位置。",
                "OK");
        }

        [MenuItem("Game/Zombie/Build Boss Ball Prefabs")]
        public static void BuildBossBallPrefabs()
        {
            EnsureFolder(PrefabDir);
            CreateCircleBallPrefab("BossIceBall", new Color(0.45f, 0.85f, 1f, 1f));
            CreateCircleBallPrefab("BossFireBall", new Color(1f, 0.35f, 0.15f, 1f));
            BossBallHitFxPrefabBuilder.BuildAll(showDialog: false);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("Boss Balls",
                $"已生成球预制体与消失特效：\n{PrefabDir}/BossIceBall.prefab\n{PrefabDir}/BossFireBall.prefab\n" +
                $"{PrefabDir}/BossFx_IceBall.prefab\n{PrefabDir}/BossFx_FireBall.prefab",
                "OK");
        }

        static void CreateCircleBallPrefab(string name, Color color)
        {
            var go = new GameObject(name);
            try
            {
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = CreateCircleSprite(name + "_Sprite", color);
                sr.sortingLayerName = CityMapSorting.LayerCharacter;
                sr.sortingOrder = CityMapSorting.OrderBullet;

                var rb = go.AddComponent<Rigidbody2D>();
                rb.gravityScale = 0f;
                rb.freezeRotation = true;
                rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

                var col = go.AddComponent<CircleCollider2D>();
                col.isTrigger = true;
                col.radius = 0.35f;

                go.AddComponent<BossBallProjectile>();

                string path = $"{PrefabDir}/{name}.prefab";
                PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        static Sprite CreateCircleSprite(string assetName, Color color)
        {
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            float r = (size - 1) * 0.5f;
            var center = new Vector2(r, r);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), center);
                float a = Mathf.Clamp01(1f - (d - (r - 1.5f)) / 1.5f);
                tex.SetPixel(x, y, new Color(color.r, color.g, color.b, color.a * a));
            }
            tex.Apply(false, false);

            string texPath = $"{PrefabDir}/{assetName}.png";
            System.IO.File.WriteAllBytes(texPath, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(texPath);
            var importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = 32f;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(texPath);
        }

        [MenuItem("Game/Zombie/Set Sprite PPU…")]
        public static void OpenPpuWindow()
        {
            ZombieSpritePpuWindow.Open();
        }

        /// <summary>
        /// 把僵尸贴图改成 Sprite。
        /// ppu &gt; 0 时写入目标 Pixels Per Unit；ppu &lt;= 0 时保留现有 PPU。
        /// relativeFolder 为空则处理整个 Zombie 根目录；否则只处理子目录（如 NormalZmobie）。
        /// </summary>
        public static int EnsureZombieTexturesAsSprites(float ppu = -1f, string relativeFolder = null)
        {
            string root = string.IsNullOrEmpty(relativeFolder)
                ? SpriteRoot
                : $"{SpriteRoot}/{relativeFolder}";
            if (!AssetDatabase.IsValidFolder(root)) return 0;
            int changed = 0;
            try
            {
                AssetDatabase.StartAssetEditing();
                var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { root });
                for (int i = 0; i < guids.Length; i++)
                {
                    var path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (importer == null) continue;

                    bool alreadySprite = importer.textureType == TextureImporterType.Sprite
                                         && importer.spriteImportMode == SpriteImportMode.Single;
                    bool ppuSame = ppu <= 0f
                                   || Mathf.Abs(importer.spritePixelsPerUnit - ppu) <= 0.01f;
                    // 目标 PPU 与当前一致，且已是可用 Sprite：整张跳过
                    if (alreadySprite && ppuSame
                        && !importer.mipmapEnabled
                        && importer.npotScale == TextureImporterNPOTScale.None
                        && importer.alphaIsTransparency)
                        continue;

                    bool dirty = false;
                    if (importer.textureType != TextureImporterType.Sprite)
                    {
                        importer.textureType = TextureImporterType.Sprite;
                        dirty = true;
                    }
                    if (importer.spriteImportMode != SpriteImportMode.Single)
                    {
                        importer.spriteImportMode = SpriteImportMode.Single;
                        dirty = true;
                    }
                    if (importer.npotScale != TextureImporterNPOTScale.None)
                    {
                        importer.npotScale = TextureImporterNPOTScale.None;
                        dirty = true;
                    }
                    if (importer.mipmapEnabled)
                    {
                        importer.mipmapEnabled = false;
                        dirty = true;
                    }
                    if (ppu > 0f && Mathf.Abs(importer.spritePixelsPerUnit - ppu) > 0.01f)
                    {
                        importer.spritePixelsPerUnit = ppu;
                        dirty = true;
                    }
                    // 首次从 Default 转 Sprite 且未指定 PPU 时给默认 75
                    if (dirty && ppu <= 0f && importer.textureType == TextureImporterType.Sprite
                        && Mathf.Abs(importer.spritePixelsPerUnit - 100f) < 0.01f)
                    {
                        importer.spritePixelsPerUnit = 75f;
                    }
                    if (!importer.alphaIsTransparency)
                    {
                        importer.alphaIsTransparency = true;
                        dirty = true;
                    }

                    if (dirty)
                    {
                        importer.SaveAndReimport();
                        changed++;
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            return changed;
        }

        [MenuItem("Game/Zombie/Setup Manager In Open Scene")]
        public static void SetupManagerInScene()
        {
            var mgr = Object.FindObjectOfType<ZombieManager>();
            if (mgr == null)
            {
                var go = new GameObject("ZombieManager");
                mgr = go.AddComponent<ZombieManager>();
                Undo.RegisterCreatedObjectUndo(go, "Create ZombieManager");
            }

            mgr.PrefabNormal = LoadPrefab("Zombie_Normal");
            mgr.PrefabAllstar = LoadPrefab("Zombie_Allstar");
            mgr.PrefabBall = LoadPrefab("Zombie_Ball");
            mgr.PrefabGiant = LoadPrefab("Zombie_Giant");
            mgr.PrefabIcecar = LoadPrefab("Zombie_Icecar");
            mgr.PrefabBoss = LoadPrefab("Zombie_Boss");
            mgr.PrefabBossIceBall = LoadPrefab("BossIceBall");
            mgr.PrefabBossFireBall = LoadPrefab("BossFireBall");
            mgr.PrefabBossIceHitFx = LoadPrefab("BossFx_IceBall");
            mgr.PrefabBossFireHitFx = LoadPrefab("BossFx_FireBall");

            var player = Object.FindObjectOfType<Game.Player2D.Player2DController>();
            if (player != null) mgr.Player = player.transform;
            if (Camera.main != null) mgr.WorldCamera = Camera.main;

            EditorUtility.SetDirty(mgr);
            Selection.activeObject = mgr.gameObject;
            EditorUtility.DisplayDialog("Zombie Manager", "已在当前场景配置 ZombieManager（含 Boss/冰火球，记得保存场景）。", "OK");
        }

        static GameObject LoadPrefab(string name)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{name}.prefab");
        }

        static bool BuildOne(TypeDef def)
        {
            string root = $"{SpriteRoot}/{def.Folder}";
            if (!AssetDatabase.IsValidFolder(root))
            {
                Debug.LogWarning($"[Zombie] 缺少精灵目录: {root}");
                return false;
            }

            var go = new GameObject(def.PrefabName);
            try
            {
                var agent = go.AddComponent<ZombieAgent>();
                var anim = go.AddComponent<ZombieAnimSet>();
                anim.Type = def.Type;
                anim.HasLegs = def.HasLegs;
                anim.HasIdle = def.HasIdle;
                anim.HasAttack = def.HasAttack;
                anim.HasAttack2 = def.HasAttack2;
                anim.AnimFps = def.Type == ZombieType.Boss ? 12f
                    : def.Type == ZombieType.Giant ? 1.25f : 3f;

                FillDirs(anim.BodyIdle, $"{root}/{def.BodyIdle}");
                FillDirs(anim.BodyMove, $"{root}/{def.BodyMove}");
                FillDirs(anim.BodyAtk, $"{root}/{def.BodyAtk}");
                if (def.HasAttack2 && !string.IsNullOrEmpty(def.BodyAtk2))
                    FillDirs(anim.BodyAtk2, $"{root}/{def.BodyAtk2}");
                if (def.HasLegs)
                {
                    if (!string.IsNullOrEmpty(def.LegIdle))
                        FillDirs(anim.LegIdle, $"{root}/{def.LegIdle}");
                    FillDirs(anim.LegMove, $"{root}/{def.LegMove}");
                }

                // Leg
                var legGo = new GameObject("Leg");
                legGo.transform.SetParent(go.transform, false);
                var legSr = legGo.AddComponent<SpriteRenderer>();
                legSr.sortingLayerName = CityMapSorting.LayerCharacter;
                legSr.sortingOrder = CityMapSorting.OrderZombie - 1;
                legSr.enabled = def.HasLegs;
                if (def.HasLegs)
                {
                    var first = FirstSprite(anim.LegMove) ?? FirstSprite(anim.LegIdle);
                    if (first != null) legSr.sprite = first;
                }

                // Body
                var bodyGo = new GameObject("Body");
                bodyGo.transform.SetParent(go.transform, false);
                var bodySr = bodyGo.AddComponent<SpriteRenderer>();
                bodySr.sortingLayerName = CityMapSorting.LayerCharacter;
                bodySr.sortingOrder = CityMapSorting.OrderZombie;
                var bodyFirst = FirstSprite(anim.BodyMove) ?? FirstSprite(anim.BodyIdle) ?? FirstSprite(anim.BodyAtk);
                if (bodyFirst != null) bodySr.sprite = bodyFirst;

                var col = go.AddComponent<CircleCollider2D>();
                col.isTrigger = true;
                col.radius = def.Type == ZombieType.Boss ? 1.4f
                    : def.Type == ZombieType.Giant ? 1.0f
                    : def.Type == ZombieType.Icecar ? 1.1f
                    : def.Type == ZombieType.Allstar ? 0.55f
                    : 0.45f;

                var proxy = go.AddComponent<ZombieHurtProxy>();
                proxy.Owner = agent;
                proxy.Part = def.Icecar ? ZombieHitPart.IcecarBody : ZombieHitPart.Default;

                if (def.Icecar)
                {
                    var driver = new GameObject("DriverHurt");
                    driver.transform.SetParent(go.transform, false);
                    driver.transform.localPosition = new Vector3(0f, 0.55f, 0f);
                    var dcol = driver.AddComponent<CircleCollider2D>();
                    dcol.isTrigger = true;
                    dcol.radius = 0.4f;
                    var dproxy = driver.AddComponent<ZombieHurtProxy>();
                    dproxy.Owner = agent;
                    dproxy.Part = ZombieHitPart.IcecarDriver;
                }

                if (def.Boss)
                    AddBossHooks(go.transform);

                agent.AnimSet = anim;
                agent.BodyRenderer = bodySr;
                agent.LegRenderer = legSr;
                agent.HurtCollider = col;
                agent.BodyProxy = proxy;
                Game.Common.Editor.AnimShadowPrefabBuilder.AttachTo(go, bodySr, def.HasLegs ? legSr : null);

                string path = $"{PrefabDir}/{def.PrefabName}.prefab";
                PrefabUtility.SaveAsPrefabAsset(go, path);
                Debug.Log($"[Zombie] 预制体已写入 {path}");
                return true;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        static void FillDirs(ZombieDirClip[] dirs, string stateFolder)
        {
            if (dirs == null || dirs.Length < 8) return;
            // 容错大小写路径
            string resolved = ResolveFolder(stateFolder);
            for (int i = 0; i < 8; i++)
            {
                if (dirs[i] == null) dirs[i] = new ZombieDirClip();
                string dirPath = ResolveFolder($"{resolved}/{DirFolders[i]}");
                dirs[i].Frames = LoadSortedSprites(dirPath).ToArray();
                if (dirs[i].Frames.Length == 0)
                    Debug.LogWarning($"[Zombie] 无帧: {dirPath}");
            }
        }

        static void AddBossHooks(Transform root)
        {
            var hooks = root.gameObject.GetComponent<ZombieBossHooks>();
            if (hooks == null) hooks = root.gameObject.AddComponent<ZombieBossHooks>();

            hooks.BallPos = EnsureDirRoot(root, "BallPos", new Vector3(0f, 1.4f, 0f));
            hooks.SpawnPos = EnsureDirRoot(root, "SpawnPos", new Vector3(0f, -0.4f, 0f));
            hooks.AtkBallEventTime = 0.9f;
            hooks.Atk2EventTime = 0.7f;
            hooks.SpawnCountMin = 2;
            hooks.SpawnCountMax = 4;
        }

        static Transform EnsureDirRoot(Transform parent, string name, Vector3 localPos)
        {
            var t = parent.Find(name);
            if (t == null)
            {
                var go = new GameObject(name);
                t = go.transform;
                t.SetParent(parent, false);
            }
            t.localPosition = localPos;
            for (int i = 0; i < DirFolders.Length; i++)
            {
                var child = t.Find(DirFolders[i]);
                if (child == null)
                {
                    var cgo = new GameObject(DirFolders[i]);
                    child = cgo.transform;
                    child.SetParent(t, false);
                }
                // 默认沿八向略微外推，方便在 Scene 里再调
                float ang = i * (Mathf.PI * 0.25f);
                child.localPosition = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f) * 0.8f;
            }
            return t;
        }

        static string ResolveFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return path;
            // 尝试替换常见大小写
            string alt = path.Replace("/Move", "/move").Replace("/Idle", "/idle").Replace("/Atk", "/atk");
            if (AssetDatabase.IsValidFolder(alt)) return alt;
            alt = path.Replace("/move", "/Move").Replace("/idle", "/Idle").Replace("/atk", "/Atk");
            if (AssetDatabase.IsValidFolder(alt)) return alt;
            return path;
        }

        static List<Sprite> LoadSortedSprites(string folder)
        {
            var list = new List<Sprite>();
            if (!AssetDatabase.IsValidFolder(folder)) return list;
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
            var paths = guids
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.StartsWith(folder + "/") && !p.Substring(folder.Length + 1).Contains("/"))
                .OrderBy(p => p)
                .ToList();
            foreach (var p in paths)
            {
                var sprites = AssetDatabase.LoadAllAssetsAtPath(p).OfType<Sprite>().ToList();
                if (sprites.Count == 0)
                {
                    var s = AssetDatabase.LoadAssetAtPath<Sprite>(p);
                    if (s != null) list.Add(s);
                }
                else
                {
                    list.AddRange(sprites.OrderBy(s => s.name));
                }
            }
            return list;
        }

        static Sprite FirstSprite(ZombieDirClip[] dirs)
        {
            if (dirs == null) return null;
            for (int i = 0; i < dirs.Length; i++)
            {
                if (dirs[i]?.Frames != null && dirs[i].Frames.Length > 0)
                    return dirs[i].Frames[0];
            }
            return null;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string[] parts = path.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }
    }
}
