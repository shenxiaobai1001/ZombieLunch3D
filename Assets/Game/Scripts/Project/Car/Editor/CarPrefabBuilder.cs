using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.CityMap;
using Game.Player2D;
using UnityEditor;
using UnityEngine;

namespace Game.Car.Editor
{
    /// <summary>把 Car 序列帧转成 Sprite，并生成车辆预制体；给玩家加上 CarPos。</summary>
    [InitializeOnLoad]
    public static class CarPrefabBuilder
    {
        public const string SpriteRoot = "Assets/Model/Sprites/Car";
        const string PrefabDir = "Assets/Game/Resources_moved/Prefabs/Game/Car";
        const string PrefabPath = PrefabDir + "/Car.prefab";
        const string PlayerPrefabPath = "Assets/Game/Resources_moved/Prefabs/Game/Player/Player2D.prefab";
        const float DefaultPpu = 75f;

        [MenuItem("Game/Car/Set Sprite PPU…")]
        public static void OpenPpuWindow() => CarSpritePpuWindow.Open();

        static CarPrefabBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isPlaying) return;
                if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null) return;
                BuildAll(showDialog: false);
            };
        }

        [MenuItem("Game/Car/Build Car Prefab")]
        public static void BuildAllMenu() => BuildAll(showDialog: true);

        /// <summary>供命令行 -executeMethod 调用（无对话框）。</summary>
        public static void BuildAllQuiet() => BuildAll(showDialog: false);

        public static void BuildAll(bool showDialog = true)
        {
            float ppu = ReadCurrentPpu(DefaultPpu);
            EnsureAllCarTexturesAsSprites(ppu);
            EnsureFolder(PrefabDir);

            var clips = LoadAllAngleClips();
            if (clips.Count == 0)
            {
                Debug.LogError("[Car] 未找到序列帧：" + SpriteRoot);
                if (showDialog)
                    EditorUtility.DisplayDialog("Car", "未找到 Cars 序列帧。", "OK");
                return;
            }

            var root = new GameObject("Car");
            try
            {
                var car = root.AddComponent<CarVehicle>();
                car.AngleClips = clips.ToArray();
                car.RebuildAngleFramesFromClips();

                var visual = new GameObject("Visual");
                visual.transform.SetParent(root.transform, false);
                var sr = visual.AddComponent<SpriteRenderer>();
                sr.sortingLayerName = CityMapSorting.LayerCharacter;
                sr.sortingOrder = CityMapSorting.OrderPlayer + 5;
                if (clips[0].Frames != null && clips[0].Frames.Length > 0)
                    sr.sprite = clips[0].Frames[0];

                car.VisualRoot = visual.transform;
                car.Renderer = sr;
                car.DriveSpeed = 26f;
                car.HitDamage = 3f;
                car.HitKnockback = 32f;
                car.PushKnockback = 18f;
                car.HitLaunchDistance = 2.4f;
                car.PushSeparateSpeed = 14f;
                car.BobAmplitude = 0.08f;
                car.BobFrequency = 9f;
                car.TurnStepInterval = 0.035f;
                car.EnterRange = 2.2f;
                car.PromptText = "按F上车";
                car.PromptOffset = new Vector3(0f, 2.4f, 0f);

                var prompt = new GameObject("Prompt");
                prompt.transform.SetParent(root.transform, false);
                prompt.transform.localPosition = car.PromptOffset;
                var tm = prompt.AddComponent<TextMesh>();
                tm.text = car.PromptText;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.characterSize = 0.18f;
                tm.fontSize = 48;
                tm.color = new Color(1f, 0.95f, 0.55f, 1f);
                tm.fontStyle = FontStyle.Bold;
                var mr = prompt.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sortingLayerName = CityMapSorting.LayerCharacter;
                    mr.sortingOrder = CityMapSorting.OrderPlayer + 25;
                }
                car.PromptRoot = prompt.transform;
                car.PromptLabel = tm;
                prompt.SetActive(false);

                // 碰撞放在 Collision 子物体；大小/偏移请在预制体里调，运行时只旋转该子物体
                var colGo = new GameObject("Collision");
                colGo.transform.SetParent(root.transform, false);
                colGo.transform.localPosition = Vector3.zero;
                colGo.transform.localRotation = Quaternion.identity;
                var box = colGo.AddComponent<BoxCollider2D>();
                box.size = new Vector2(2.4f, 3.6f);
                box.offset = Vector2.zero;
                box.isTrigger = false;
                car.CollisionRoot = colGo.transform;

                var rb = root.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Kinematic;
                rb.gravityScale = 0f;
                rb.freezeRotation = true;
                rb.useFullKinematicContacts = true;
                rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

                Game.Common.Editor.AnimShadowPrefabBuilder.AttachTo(root, sr);

                EnsureFolder(PrefabDir);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            WirePlayerPrefab();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (showDialog)
            {
                EditorUtility.DisplayDialog("Car",
                    $"已生成车辆预制体：\n{PrefabPath}\n角度数：{clips.Count}\n并已确保 Player2D 含 CarPos / Player2DVehicle。",
                    "OK");
            }

            Debug.Log($"[Car] Prefab ready: {PrefabPath}, angles={clips.Count}");
        }

        static void WirePlayerPrefab()
        {
            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (playerPrefab == null)
            {
                Debug.LogWarning("[Car] 未找到玩家预制体：" + PlayerPrefabPath);
                return;
            }

            string path = AssetDatabase.GetAssetPath(playerPrefab);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var vehicle = root.GetComponent<Player2DVehicle>();
                if (vehicle == null)
                    vehicle = root.AddComponent<Player2DVehicle>();

                var carPos = root.transform.Find("CarPos");
                if (carPos == null)
                {
                    var go = new GameObject("CarPos");
                    go.transform.SetParent(root.transform, false);
                    go.transform.localPosition = Vector3.zero;
                    carPos = go.transform;
                }
                vehicle.CarPos = carPos;
                vehicle.EnterSearchRange = 2.2f;

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static List<CarAngleClip> LoadAllAngleClips()
        {
            var list = new List<CarAngleClip>();
            if (!AssetDatabase.IsValidFolder(SpriteRoot)) return list;

            var subs = AssetDatabase.GetSubFolders(SpriteRoot)
                .Select(p => new { path = p, name = Path.GetFileName(p) })
                .Where(x => int.TryParse(x.name, out _))
                .OrderBy(x => int.Parse(x.name))
                .ToList();

            foreach (var sub in subs)
            {
                int angle = int.Parse(sub.name);
                var frames = LoadSortedSprites(sub.path);
                if (frames.Count == 0) continue;
                list.Add(new CarAngleClip
                {
                    AngleDeg = angle,
                    Frames = frames.ToArray()
                });
            }
            return list;
        }

        /// <summary>读取 Car 目录下第一张精灵的 PPU。</summary>
        public static float ReadCurrentPpu(float fallback = DefaultPpu)
        {
            if (!AssetDatabase.IsValidFolder(SpriteRoot)) return fallback;
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { SpriteRoot });
            for (int i = 0; i < guids.Length; i++)
            {
                var path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                if (importer.textureType != TextureImporterType.Sprite) continue;
                return importer.spritePixelsPerUnit;
            }
            return fallback;
        }

        /// <summary>一键把 Assets/Model/Sprites/Car 下全部贴图设为同一 PPU。返回改动数量。</summary>
        public static int ApplyPpu(float ppu)
        {
            return EnsureAllCarTexturesAsSprites(Mathf.Max(1f, ppu));
        }

        public static int EnsureAllCarTexturesAsSprites(float ppu)
        {
            if (!AssetDatabase.IsValidFolder(SpriteRoot)) return 0;
            ppu = Mathf.Max(1f, ppu);
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { SpriteRoot });
            int changed = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (importer == null) continue;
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
                    if (Mathf.Abs(importer.spritePixelsPerUnit - ppu) > 0.01f)
                    {
                        importer.spritePixelsPerUnit = ppu;
                        dirty = true;
                    }
                    if (importer.mipmapEnabled)
                    {
                        importer.mipmapEnabled = false;
                        dirty = true;
                    }
                    if (importer.filterMode != FilterMode.Bilinear)
                    {
                        importer.filterMode = FilterMode.Bilinear;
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

        static List<Sprite> LoadSortedSprites(string folder)
        {
            var list = new List<Sprite>();
            if (!AssetDatabase.IsValidFolder(folder)) return list;
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
            var paths = guids
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.StartsWith(folder.Replace('\\', '/') + "/") &&
                            !p.Substring(folder.Length + 1).Contains("/"))
                .OrderBy(NaturalOrder)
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
                    list.AddRange(sprites.OrderBy(s => NaturalOrder(s.name)));
            }
            return list;
        }

        static string NaturalOrder(string path)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            // move0000 / move0001
            int digits = 0;
            for (int i = name.Length - 1; i >= 0; i--)
            {
                if (!char.IsDigit(name[i])) break;
                digits++;
            }
            if (digits > 0 && int.TryParse(name.Substring(name.Length - digits), out int n))
                return n.ToString("D6");
            return name;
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
