using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.CityMap;
using UnityEditor;
using UnityEngine;

namespace Game.Plant.Editor
{
    /// <summary>从 Assets/Model/Sprites/sunshine 序列帧生成小太阳预制体。</summary>
    [InitializeOnLoad]
    public static class PlantSunPickupPrefabBuilder
    {
        const string SpriteRoot = "Assets/Model/Sprites/sunshine";
        const string PrefabDir = "Assets/Game/Resources_moved/Prefabs/Game/Plant";
        const string PrefabName = "Plant_SunPickup";

        static PlantSunPickupPrefabBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isPlaying) return;
                string path = $"{PrefabDir}/{PrefabName}.prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;
                Build(showDialog: false);
            };
        }

        [MenuItem("Game/Plant/Build Sun Pickup Prefab")]
        public static void BuildMenu() => Build(showDialog: true);

        public static int Build(bool showDialog = true)
        {
            EnsureTexturesAsSprites(SpriteRoot);
            EnsureFolder(PrefabDir);

            var frames = LoadSortedSprites(SpriteRoot);
            if (frames.Count == 0)
            {
                if (showDialog)
                    EditorUtility.DisplayDialog("Sun Pickup", $"无序列帧：\n{SpriteRoot}", "OK");
                return 0;
            }

            var go = new GameObject(PrefabName);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = frames[0];
            CityMapSorting.ApplySpriteFixed(sr, CityMapSorting.OrderFx);
            var pickup = go.AddComponent<PlantSunPickup>();
            pickup.Renderer = sr;
            pickup.Frames = frames.ToArray();
            pickup.AnimFps = 12f;
            pickup.SunValue = 25;
            go.transform.localScale = Vector3.one;

            string prefabPath = $"{PrefabDir}/{PrefabName}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);

            var mgr = Object.FindObjectOfType<PlantManager>();
            if (mgr != null && prefab != null)
            {
                mgr.PrefabSunPickup = prefab;
                EditorUtility.SetDirty(mgr);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (showDialog)
            {
                EditorUtility.DisplayDialog("Sun Pickup",
                    prefab != null
                        ? $"已生成：\n{prefabPath}\n帧数 {frames.Count}"
                        : "生成失败",
                    "OK");
            }
            return prefab != null ? 1 : 0;
        }

        static List<Sprite> LoadSortedSprites(string folder)
        {
            var guids = AssetDatabase.FindAssets("t:Sprite", new[] { folder });
            var list = new List<Sprite>();
            foreach (var g in guids)
            {
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath(g));
                if (sp != null) list.Add(sp);
            }
            return list.OrderBy(s => s.name, System.StringComparer.Ordinal).ToList();
        }

        static void EnsureTexturesAsSprites(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return;
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
            foreach (var g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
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
                if (importer.mipmapEnabled)
                {
                    importer.mipmapEnabled = false;
                    dirty = true;
                }
                if (dirty)
                {
                    importer.SaveAndReimport();
                }
            }
        }

        static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            string name = Path.GetFileName(folder);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            if (!string.IsNullOrEmpty(parent))
                AssetDatabase.CreateFolder(parent, name);
        }
    }
}
