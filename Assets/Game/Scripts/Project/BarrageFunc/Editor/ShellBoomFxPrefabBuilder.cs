using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.CityMap;
using Game.Plant;
using UnityEditor;
using UnityEngine;

namespace Game.BarrageFunc.Editor
{
    /// <summary>从 Effect/ShellBoom 序列帧生成 ShellBoom 预制体。</summary>
    [InitializeOnLoad]
    public static class ShellBoomFxPrefabBuilder
    {
        const string EffectRoot = "Assets/Model/Sprites/Effect/ShellBoom";
        const string PrefabDir = "Assets/Game/Resources_moved/Prefabs/Game/Item";
        const string PrefabName = "ShellBoom";

        static ShellBoomFxPrefabBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isPlaying) return;
                if (AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{PrefabName}.prefab") != null)
                    return;
                Build(showDialog: false);
            };
        }

        [MenuItem("Game/Barrage/Build ShellBoom FX Prefab")]
        public static void BuildMenu() => Build(showDialog: true);

        public static bool Build(bool showDialog = true)
        {
            EnsureTexturesAsSprites(EffectRoot);
            EnsureFolder(PrefabDir);

            var frames = LoadSortedSprites(EffectRoot);
            if (frames.Count == 0)
            {
                Debug.LogWarning($"[ShellBoom] 无序列帧: {EffectRoot}");
                if (showDialog)
                    EditorUtility.DisplayDialog("ShellBoom FX", "未找到 Effect/ShellBoom 序列帧。", "OK");
                return false;
            }

            var go = new GameObject(PrefabName);
            try
            {
                go.transform.localScale = Vector3.one;
                var fx = go.AddComponent<PlantBoomFx>();
                fx.AnimFps = 16f;
                fx.Frames = frames.ToArray();

                var animGo = new GameObject("Anim");
                animGo.transform.SetParent(go.transform, false);
                var sr = animGo.AddComponent<SpriteRenderer>();
                sr.sprite = frames[0];
                sr.sortingLayerName = CityMapSorting.LayerCharacter;
                sr.sortingOrder = CityMapSorting.OrderFx;

                fx.AnimRoot = animGo.transform;
                fx.Renderer = sr;

                string path = $"{PrefabDir}/{PrefabName}.prefab";
                PrefabUtility.SaveAsPrefabAsset(go, path);
                Debug.Log($"[ShellBoom] 已写入 {path} frames={frames.Count}");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            if (showDialog)
                EditorUtility.DisplayDialog("ShellBoom FX", $"已生成 {PrefabDir}/{PrefabName}.prefab", "OK");
            return true;
        }

        static void EnsureTexturesAsSprites(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return;
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
            try
            {
                AssetDatabase.StartAssetEditing();
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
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
                    if (!importer.alphaIsTransparency)
                    {
                        importer.alphaIsTransparency = true;
                        dirty = true;
                    }
                    if (dirty) importer.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        static List<Sprite> LoadSortedSprites(string folder)
        {
            var list = new List<Sprite>();
            if (!AssetDatabase.IsValidFolder(folder)) return list;
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
            var paths = guids
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.StartsWith(folder + "/") && !p.Substring(folder.Length + 1).Contains("/"))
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
                    list.AddRange(sprites);
            }
            return list;
        }

        static string NaturalOrder(string path)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            if (int.TryParse(name, out int n))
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
