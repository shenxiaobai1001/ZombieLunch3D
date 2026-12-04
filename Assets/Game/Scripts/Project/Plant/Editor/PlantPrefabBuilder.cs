using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.CityMap;
using UnityEditor;
using UnityEngine;

namespace Game.Plant.Editor
{
    /// <summary>
    /// 从 Assets/Model/Sprites/Plant（及子弹贴图）生成预制体与动画表。请在菜单手动执行。
    /// </summary>
    public static class PlantPrefabBuilder
    {
        const string SpriteRoot = "Assets/Model/Sprites/Plant";
        const string PrefabDir = "Assets/Game/Resources_moved/Prefabs/Game/Plant";
        const string ShootDir = "Assets/Model/Item/Shoot";
        const string ShootIceDir = "Assets/Model/Item/Shoot_ice";

        static readonly string[] DirFolders =
        {
            "Right", "UP_Right", "Up", "UP_Left", "Left", "Under_Left", "Under", "Under_Right"
        };

        /// <summary>坚果四向：0 Right, 1 Up, 2 Left, 3 Under。</summary>
        static readonly string[] NutDirFolders = { "Right", "Up", "Left", "Under" };

        [MenuItem("Game/Plant/Build Prefabs & Anim")]
        public static void BuildAll()
        {
            // 贴图若仍是 Default 而非 Sprite，动画表会全空 → 运行时看不见（不改已有 PPU）
            EnsureTexturesAsSprites(ppu: -1f);
            EnsureTexturesAsSprites(ppu: -1f, relativeFolder: ShootDir);
            EnsureTexturesAsSprites(ppu: -1f, relativeFolder: ShootIceDir);
            EnsureFolder(PrefabDir);

            int ok = 0;
            int total = 9;
            if (BuildShooter("Plant_PeaShooter", PlantType.PeaShooter, "PeaShooter")) ok++;
            if (BuildShooter("Plant_IcePeaShooter", PlantType.IcePeaShooter, "IcePeaShooter")) ok++;
            if (BuildBoom("Plant_Cherry", PlantType.Cherry, "Cherry")) ok++;
            if (BuildBoom("Plant_Papper", PlantType.Papper, "Papper")) ok++;
            if (BuildNut()) ok++;
            if (BuildSunFlower()) ok++;
            if (BuildSoil()) ok++;
            if (BuildBullet("Plant_PeaBullet", ShootDir, spriteTiltZ: 0f)) ok++;
            if (BuildBullet("Plant_IcePeaBullet", ShootIceDir, spriteTiltZ: 21f)) ok++;

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            int fxOk = PlantBoomFxPrefabBuilder.BuildAll(showDialog: false);
            EditorUtility.DisplayDialog("Plant Prefabs",
                $"已生成/更新 {ok}/{total} 个植物预制体，{fxOk}/2 个爆炸特效到：\n{PrefabDir}\n\n" +
                "请再执行：\n" +
                "• Game → Plant → Setup Manager In Open Scene",
                "OK");
        }

        [MenuItem("Game/Plant/Set Sprite PPU…")]
        public static void OpenPpuWindow()
        {
            PlantSpritePpuWindow.Open();
        }

        /// <summary>
        /// 把植物/子弹贴图改成 Sprite。
        /// ppu &gt; 0 时写入目标 Pixels Per Unit；ppu &lt;= 0 时保留现有 PPU。
        /// relativeFolder 为空则处理整个 Plant 根目录；
        /// 以 Assets/ 开头则当作绝对资源路径（如 Item/Shoot）；
        /// 否则相对 SpriteRoot（如 PeaShooter）。
        /// </summary>
        public static int EnsureTexturesAsSprites(float ppu = -1f, string relativeFolder = null)
        {
            string root;
            if (string.IsNullOrEmpty(relativeFolder))
                root = SpriteRoot;
            else if (relativeFolder.StartsWith("Assets/") || relativeFolder.StartsWith("Assets\\"))
                root = relativeFolder.Replace('\\', '/');
            else
                root = $"{SpriteRoot}/{relativeFolder}";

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

        [MenuItem("Game/Plant/Setup Manager In Open Scene")]
        public static void SetupManagerInScene()
        {
            var mgr = Object.FindObjectOfType<PlantManager>();
            if (mgr == null)
            {
                var go = new GameObject("PlantManager");
                mgr = go.AddComponent<PlantManager>();
                Undo.RegisterCreatedObjectUndo(go, "Create PlantManager");
            }

            mgr.PrefabPeaShooter = LoadPrefab("Plant_PeaShooter");
            mgr.PrefabIcePeaShooter = LoadPrefab("Plant_IcePeaShooter");
            mgr.PrefabCherry = LoadPrefab("Plant_Cherry");
            mgr.PrefabPapper = LoadPrefab("Plant_Papper");
            mgr.PrefabNut = LoadPrefab("Plant_Nut");
            mgr.PrefabSunFlower = LoadPrefab("Plant_SunFlower");
            mgr.PrefabSoil = LoadPrefab("Plant_Soil");
            mgr.PrefabPeaBullet = LoadPrefab("Plant_PeaBullet");
            mgr.PrefabIcePeaBullet = LoadPrefab("Plant_IcePeaBullet");
            if (mgr.PrefabCherryFx == null) mgr.PrefabCherryFx = LoadPrefab("PlantFx_Cherry");
            if (mgr.PrefabPapperFx == null) mgr.PrefabPapperFx = LoadPrefab("PlantFx_Papper");
            // 强制写回，避免场景里仍是 None
            mgr.PrefabCherryFx = LoadPrefab("PlantFx_Cherry");
            mgr.PrefabPapperFx = LoadPrefab("PlantFx_Papper");
            mgr.PrefabSunPickup = LoadPrefab("Plant_SunPickup");

            var player = Object.FindObjectOfType<Game.Player2D.Player2DController>();
            if (player != null) mgr.Player = player.transform;
            if (Camera.main != null) mgr.WorldCamera = Camera.main;

            EditorUtility.SetDirty(mgr);
            Selection.activeObject = mgr.gameObject;
            EditorUtility.DisplayDialog("Plant Manager", "已在当前场景配置 PlantManager（记得保存场景）。", "OK");
        }

        static GameObject LoadPrefab(string name)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{name}.prefab");
        }

        static bool BuildShooter(string prefabName, PlantType type, string folder)
        {
            string root = $"{SpriteRoot}/{folder}";
            if (!AssetDatabase.IsValidFolder(root))
            {
                Debug.LogWarning($"[Plant] 缺少精灵目录: {root}");
                return false;
            }

            var go = new GameObject(prefabName);
            try
            {
                go.transform.localScale = Vector3.one;
                var agent = go.AddComponent<PlantAgent>();
                var anim = go.AddComponent<PlantAnimSet>();
                anim.Type = type;
                anim.AnimFps = 12f;

                FillDirs(anim.SitAppear, $"{root}/Sit/appear");
                FillDirs(anim.SitIdle, $"{root}/Sit/idle");
                FillDirs(anim.SitAtk, $"{root}/Sit/atk");
                FillDirs(anim.StandIdle, $"{root}/Stand/Idle");
                FillDirs(anim.StandMove, $"{root}/Stand/move");
                FillDirs(anim.StandAtk, $"{root}/Stand/atk");

                var bodySr = AddBodyRenderer(go.transform);
                var first = FirstSprite(anim.StandIdle)
                            ?? FirstSprite(anim.SitIdle)
                            ?? FirstSprite(anim.SitAppear)
                            ?? FirstSprite(anim.StandAtk);
                if (first != null) bodySr.sprite = first;

                var col = go.AddComponent<CircleCollider2D>();
                col.isTrigger = true;
                col.radius = 0.45f;

                agent.AnimSet = anim;
                agent.BodyRenderer = bodySr;
                agent.HurtCollider = col;
                Game.Common.Editor.AnimShadowPrefabBuilder.AttachTo(go, bodySr);

                string path = $"{PrefabDir}/{prefabName}.prefab";
                PrefabUtility.SaveAsPrefabAsset(go, path);
                Debug.Log($"[Plant] 预制体已写入 {path}");
                return true;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        static bool BuildBoom(string prefabName, PlantType type, string folder)
        {
            string root = $"{SpriteRoot}/{folder}";
            if (!AssetDatabase.IsValidFolder(root))
            {
                Debug.LogWarning($"[Plant] 缺少精灵目录: {root}");
                return false;
            }

            var go = new GameObject(prefabName);
            try
            {
                go.transform.localScale = Vector3.one;
                var agent = go.AddComponent<PlantAgent>();
                var anim = go.AddComponent<PlantAnimSet>();
                anim.Type = type;
                anim.AnimFps = 12f;
                anim.BoomFrames = LoadSortedSprites(ResolveFolder(root)).ToArray();

                var bodySr = AddBodyRenderer(go.transform);
                if (anim.BoomFrames != null && anim.BoomFrames.Length > 0)
                    bodySr.sprite = anim.BoomFrames[0];

                var col = go.AddComponent<CircleCollider2D>();
                col.isTrigger = true;
                col.radius = 0.5f;

                agent.AnimSet = anim;
                agent.BodyRenderer = bodySr;
                agent.HurtCollider = col;
                Game.Common.Editor.AnimShadowPrefabBuilder.AttachTo(go, bodySr);

                string path = $"{PrefabDir}/{prefabName}.prefab";
                PrefabUtility.SaveAsPrefabAsset(go, path);
                Debug.Log($"[Plant] 预制体已写入 {path}");
                return true;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        static bool BuildNut()
        {
            string root = $"{SpriteRoot}/Nut";
            if (!AssetDatabase.IsValidFolder(root))
            {
                Debug.LogWarning($"[Plant] 缺少精灵目录: {root}");
                return false;
            }

            var go = new GameObject("Plant_Nut");
            try
            {
                go.transform.localScale = Vector3.one;
                var agent = go.AddComponent<PlantAgent>();
                var anim = go.AddComponent<PlantAnimSet>();
                anim.Type = PlantType.Nut;
                anim.AnimFps = 12f;

                FillNutDirs(anim.NutIdle1, $"{root}/idle1");
                FillNutDirs(anim.NutIdle2, $"{root}/idle2");
                FillNutDirs(anim.NutIdle3, $"{root}/idle3");

                var bodySr = AddBodyRenderer(go.transform);
                var first = FirstSprite(anim.NutIdle1)
                            ?? FirstSprite(anim.NutIdle2)
                            ?? FirstSprite(anim.NutIdle3);
                if (first != null) bodySr.sprite = first;

                var col = go.AddComponent<CircleCollider2D>();
                col.isTrigger = true;
                col.radius = 0.55f;

                agent.AnimSet = anim;
                agent.BodyRenderer = bodySr;
                agent.HurtCollider = col;
                Game.Common.Editor.AnimShadowPrefabBuilder.AttachTo(go, bodySr);

                string path = $"{PrefabDir}/Plant_Nut.prefab";
                PrefabUtility.SaveAsPrefabAsset(go, path);
                Debug.Log($"[Plant] 预制体已写入 {path}");
                return true;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        static bool BuildSunFlower()
        {
            string root = $"{SpriteRoot}/SunFlower";
            if (!AssetDatabase.IsValidFolder(root))
            {
                Debug.LogWarning($"[Plant] 缺少精灵目录: {root}");
                return false;
            }

            var go = new GameObject("Plant_SunFlower");
            try
            {
                go.transform.localScale = Vector3.one;
                var agent = go.AddComponent<PlantAgent>();
                var anim = go.AddComponent<PlantAnimSet>();
                anim.Type = PlantType.SunFlower;
                anim.AnimFps = 12f;

                FillDirs(anim.SunIdle, $"{root}/Idle");

                var bodySr = AddBodyRenderer(go.transform);
                var first = FirstSprite(anim.SunIdle);
                if (first != null) bodySr.sprite = first;

                var col = go.AddComponent<CircleCollider2D>();
                col.isTrigger = true;
                col.radius = 0.45f;

                agent.AnimSet = anim;
                agent.BodyRenderer = bodySr;
                agent.HurtCollider = col;
                Game.Common.Editor.AnimShadowPrefabBuilder.AttachTo(go, bodySr);

                string path = $"{PrefabDir}/Plant_SunFlower.prefab";
                PrefabUtility.SaveAsPrefabAsset(go, path);
                Debug.Log($"[Plant] 预制体已写入 {path}");
                return true;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        static bool BuildSoil()
        {
            string root = $"{SpriteRoot}/Soil";
            if (!AssetDatabase.IsValidFolder(root))
            {
                Debug.LogWarning($"[Plant] 缺少精灵目录: {root}");
                return false;
            }

            var go = new GameObject("Plant_Soil");
            try
            {
                go.transform.localScale = Vector3.one;
                var soil = go.AddComponent<PlantSoilVisual>();
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingLayerName = CityMapSorting.LayerCharacter;
                sr.sortingOrder = CityMapSorting.OrderSoil;

                soil.Renderer = sr;
                soil.AnimFps = 12f;
                soil.AppearFrames = LoadSortedSprites(ResolveFolder(root)).ToArray();
                if (soil.AppearFrames != null && soil.AppearFrames.Length > 0)
                    sr.sprite = soil.AppearFrames[0];

                string path = $"{PrefabDir}/Plant_Soil.prefab";
                PrefabUtility.SaveAsPrefabAsset(go, path);
                Debug.Log($"[Plant] 预制体已写入 {path}");
                return true;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        static bool BuildBullet(string prefabName, string spriteFolder, float spriteTiltZ = 0f)
        {
            string resolved = ResolveFolder(spriteFolder);
            if (!AssetDatabase.IsValidFolder(resolved))
            {
                Debug.LogWarning($"[Plant] 缺少子弹精灵目录: {spriteFolder}");
                return false;
            }

            var go = new GameObject(prefabName);
            try
            {
                go.transform.localScale = Vector3.one;
                go.transform.localRotation = Quaternion.identity;

                // PlantBullet 带 RequireComponent(Rigidbody2D)，先加刚体再加脚本，避免重复 Add 返回 null
                var rb = go.GetComponent<Rigidbody2D>();
                if (rb == null) rb = go.AddComponent<Rigidbody2D>();
                rb.gravityScale = 0f;
                rb.freezeRotation = true;
                rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

                var bullet = go.GetComponent<PlantBullet>();
                if (bullet == null) bullet = go.AddComponent<PlantBullet>();

                // 根节点不挂 Sprite：寒冰豆等需要子物体承载倾斜角，飞行朝向只改根节点
                var rootSr = go.GetComponent<SpriteRenderer>();
                if (rootSr != null)
                    Object.DestroyImmediate(rootSr);

                var spriteTf = go.transform.Find("Sprite");
                GameObject spriteGo;
                if (spriteTf == null)
                {
                    spriteGo = new GameObject("Sprite");
                    spriteGo.transform.SetParent(go.transform, false);
                }
                else
                {
                    spriteGo = spriteTf.gameObject;
                }
                spriteGo.transform.localPosition = Vector3.zero;
                spriteGo.transform.localScale = Vector3.one;
                spriteGo.transform.localRotation = Quaternion.Euler(0f, 0f, spriteTiltZ);

                var sr = spriteGo.GetComponent<SpriteRenderer>();
                if (sr == null) sr = spriteGo.AddComponent<SpriteRenderer>();
                sr.sortingLayerName = CityMapSorting.LayerCharacter;
                sr.sortingOrder = CityMapSorting.OrderBullet;

                var col = go.GetComponent<CircleCollider2D>();
                if (col == null) col = go.AddComponent<CircleCollider2D>();
                col.isTrigger = true;
                col.radius = 0.25f;

                bullet.Renderer = sr;
                bullet.SpriteTiltZ = spriteTiltZ;
                bullet.Frames = LoadSortedSprites(resolved).ToArray();
                if (bullet.Frames != null && bullet.Frames.Length > 0)
                    sr.sprite = bullet.Frames[0];

                string path = $"{PrefabDir}/{prefabName}.prefab";
                PrefabUtility.SaveAsPrefabAsset(go, path);
                Debug.Log($"[Plant] 预制体已写入 {path}");
                return true;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        static SpriteRenderer AddBodyRenderer(Transform root)
        {
            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(root, false);
            var bodySr = bodyGo.AddComponent<SpriteRenderer>();
            bodySr.sortingLayerName = CityMapSorting.LayerCharacter;
            bodySr.sortingOrder = CityMapSorting.OrderPlant;
            return bodySr;
        }

        static void FillDirs(PlantDirClip[] dirs, string stateFolder)
        {
            if (dirs == null || dirs.Length < 8) return;
            string resolved = ResolveFolder(stateFolder);
            for (int i = 0; i < 8; i++)
            {
                if (dirs[i] == null) dirs[i] = new PlantDirClip();
                string dirPath = ResolveFolder($"{resolved}/{DirFolders[i]}");
                dirs[i].Frames = LoadSortedSprites(dirPath).ToArray();
                if (dirs[i].Frames.Length == 0)
                    Debug.LogWarning($"[Plant] 无帧: {dirPath}");
            }
        }

        static void FillNutDirs(PlantDirClip[] dirs, string stateFolder)
        {
            if (dirs == null || dirs.Length < 4) return;
            string resolved = ResolveFolder(stateFolder);
            for (int i = 0; i < 4; i++)
            {
                if (dirs[i] == null) dirs[i] = new PlantDirClip();
                string dirPath = ResolveFolder($"{resolved}/{NutDirFolders[i]}");
                dirs[i].Frames = LoadSortedSprites(dirPath).ToArray();
                if (dirs[i].Frames.Length == 0)
                    Debug.LogWarning($"[Plant] 无帧: {dirPath}");
            }
        }

        /// <summary>按路径段大小写不敏感解析文件夹。</summary>
        static string ResolveFolder(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            path = path.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(path)) return path;

            string[] parts = path.Split('/');
            if (parts.Length == 0) return path;
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string exact = cur + "/" + parts[i];
                if (AssetDatabase.IsValidFolder(exact))
                {
                    cur = exact;
                    continue;
                }
                if (!AssetDatabase.IsValidFolder(cur)) return path;
                string[] subs = AssetDatabase.GetSubFolders(cur);
                string match = null;
                for (int s = 0; s < subs.Length; s++)
                {
                    string name = Path.GetFileName(subs[s]);
                    if (string.Equals(name, parts[i], System.StringComparison.OrdinalIgnoreCase))
                    {
                        match = subs[s];
                        break;
                    }
                }
                if (match == null) return path;
                cur = match;
            }
            return cur;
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

        static Sprite FirstSprite(PlantDirClip[] dirs)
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
