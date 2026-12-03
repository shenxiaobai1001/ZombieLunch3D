using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Game.Car
{
    /// <summary>
    /// 编辑器下若预制体尚未烘焙序列帧，从 Assets/Model/Sprites/Car 即时加载。
    /// </summary>
    public static class CarSpriteLoader
    {
        public const string SpriteRoot = "Assets/Model/Sprites/Car";

        public static void TryFillClips(CarVehicle car)
        {
            if (car == null) return;
            if (car.AngleClips != null && car.AngleClips.Length > 0) return;

#if UNITY_EDITOR
            EnsureTexturesAsSprites();
            var clips = LoadClipsEditor();
            if (clips.Count == 0)
            {
                Debug.LogWarning("[Car] 编辑器加载序列帧失败：" + SpriteRoot);
                return;
            }
            car.AngleClips = clips.ToArray();
            car.RebuildAngleFramesFromClips();
            if (car.Renderer != null && car.AngleFrames != null && car.AngleFrames[0] != null && car.AngleFrames[0].Length > 0)
                car.Renderer.sprite = car.AngleFrames[0][0];
#else
            Debug.LogWarning("[Car] 运行时缺少烘焙序列帧，请先在编辑器执行 Game → Car → Build Car Prefab");
#endif
        }

#if UNITY_EDITOR
        static List<CarAngleClip> LoadClipsEditor()
        {
            var list = new List<CarAngleClip>();
            if (!UnityEditor.AssetDatabase.IsValidFolder(SpriteRoot)) return list;

            var subs = UnityEditor.AssetDatabase.GetSubFolders(SpriteRoot);
            var ordered = new List<(int angle, string path)>();
            for (int i = 0; i < subs.Length; i++)
            {
                string name = Path.GetFileName(subs[i]);
                if (!int.TryParse(name, out int ang)) continue;
                ordered.Add((ang, subs[i]));
            }
            ordered.Sort((a, b) => a.angle.CompareTo(b.angle));

            foreach (var sub in ordered)
            {
                var frames = LoadSortedSprites(sub.path);
                if (frames.Count == 0) continue;
                list.Add(new CarAngleClip { AngleDeg = sub.angle, Frames = frames.ToArray() });
            }
            return list;
        }

        static List<Sprite> LoadSortedSprites(string folder)
        {
            var list = new List<Sprite>();
            folder = folder.Replace('\\', '/');
            var guids = UnityEditor.AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
            var paths = new List<string>();
            for (int i = 0; i < guids.Length; i++)
            {
                string p = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]).Replace('\\', '/');
                if (!p.StartsWith(folder + "/")) continue;
                if (p.Substring(folder.Length + 1).Contains("/")) continue;
                paths.Add(p);
            }
            paths.Sort((a, b) => FrameKey(a).CompareTo(FrameKey(b)));

            for (int i = 0; i < paths.Count; i++)
            {
                var sprites = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(paths[i]);
                Sprite best = null;
                for (int s = 0; s < sprites.Length; s++)
                {
                    if (sprites[s] is Sprite sp)
                    {
                        best = sp;
                        break;
                    }
                }
                if (best == null)
                    best = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(paths[i]);
                if (best != null)
                    list.Add(best);
            }
            return list;
        }

        static string FrameKey(string path)
        {
            string name = Path.GetFileNameWithoutExtension(path);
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

        static void EnsureTexturesAsSprites()
        {
            // Play Mode 禁止 SaveAndReimport，避免卡死；请用菜单 Build Car Prefab
            if (Application.isPlaying) return;
            if (!UnityEditor.AssetDatabase.IsValidFolder(SpriteRoot)) return;
            var guids = UnityEditor.AssetDatabase.FindAssets("t:Texture2D", new[] { SpriteRoot });
            UnityEditor.AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
                    var importer = UnityEditor.AssetImporter.GetAtPath(path) as UnityEditor.TextureImporter;
                    if (importer == null) continue;
                    bool dirty = false;
                    if (importer.textureType != UnityEditor.TextureImporterType.Sprite)
                    {
                        importer.textureType = UnityEditor.TextureImporterType.Sprite;
                        dirty = true;
                    }
                    if (importer.spriteImportMode != UnityEditor.SpriteImportMode.Single)
                    {
                        importer.spriteImportMode = UnityEditor.SpriteImportMode.Single;
                        dirty = true;
                    }
                    if (Mathf.Abs(importer.spritePixelsPerUnit - 75f) > 0.01f)
                    {
                        importer.spritePixelsPerUnit = 75f;
                        dirty = true;
                    }
                    if (importer.mipmapEnabled)
                    {
                        importer.mipmapEnabled = false;
                        dirty = true;
                    }
                    if (dirty)
                        importer.SaveAndReimport();
                }
            }
            finally
            {
                UnityEditor.AssetDatabase.StopAssetEditing();
            }
        }
#endif
    }
}
