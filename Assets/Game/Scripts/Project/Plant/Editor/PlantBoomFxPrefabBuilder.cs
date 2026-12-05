using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.CityMap;
using UnityEditor;
using UnityEngine;

namespace Game.Plant.Editor
{
    /// <summary>从 Effect/Cherry、Effect/pepper 序列帧生成爆炸特效预制体。</summary>
    [InitializeOnLoad]
    public static class PlantBoomFxPrefabBuilder
    {
        const string EffectRoot = "Assets/Model/Sprites/Effect";
        const string PrefabDir = "Assets/Game/Resources_moved/Prefabs/Game/Plant";

        static PlantBoomFxPrefabBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isPlaying) return;
                bool needCherry = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/PlantFx_Cherry.prefab") == null;
                bool needPapper = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/PlantFx_Papper.prefab") == null;
                if (!needCherry && !needPapper) return;
                BuildAll(showDialog: false);
            };
        }

        [MenuItem("Game/Plant/Build Boom FX Prefabs")]
        public static void BuildAllMenu() => BuildAll(showDialog: true);

        public static int BuildAll(bool showDialog = true)
        {
            EnsureTexturesAsSprites($"{EffectRoot}/Cherry");
            EnsureTexturesAsSprites($"{EffectRoot}/pepper");
            EnsureFolder(PrefabDir);

            int ok = 0;
            // 根节点缩放保持 1，运行时用 PlantTune.CherryFxScale / PapperFxScale 控制大小
            if (BuildOne("PlantFx_Cherry", $"{EffectRoot}/Cherry", animFps: 16f, defaultScaleHint: 1f)) ok++;
            if (BuildOne("PlantFx_Papper", $"{EffectRoot}/pepper", animFps: 14f, defaultScaleHint: 1f)) ok++;

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var mgr = Object.FindObjectOfType<PlantManager>();
            if (mgr != null)
            {
                mgr.PrefabCherryFx = LoadPrefab("PlantFx_Cherry");
                mgr.PrefabPapperFx = LoadPrefab("PlantFx_Papper");
                EditorUtility.SetDirty(mgr);
            }

            if (showDialog)
            {
                EditorUtility.DisplayDialog("Plant Boom FX",
                    $"已生成 {ok}/2 个特效预制体到：\n{PrefabDir}\n\n" +
                    "结构：根节点定位 / 子物体 Anim 播帧（本地变换在预制体里调，运行时不覆盖）。\n" +
                    (mgr != null ? "已写入当前场景 PlantManager。" : "请再执行 Setup Manager 或手动拖入 Prefab。"),
                    "OK");
            }
            return ok;
        }

        static bool BuildOne(string prefabName, string spriteFolder, float animFps, float defaultScaleHint)
        {
            string folder = ResolveFolder(spriteFolder);
            if (!AssetDatabase.IsValidFolder(folder))
            {
                Debug.LogWarning($"[PlantFx] 缺少目录: {spriteFolder}");
                return false;
            }

            var frames = LoadSortedSprites(folder);
            if (frames.Count == 0)
            {
                Debug.LogWarning($"[PlantFx] 无序列帧: {folder}");
                return false;
            }

            var go = new GameObject(prefabName);
            try
            {
                go.transform.localScale = Vector3.one * defaultScaleHint;

                var fx = go.AddComponent<PlantBoomFx>();
                fx.AnimFps = animFps;
                fx.Frames = frames.ToArray();

                var animGo = new GameObject("Anim");
                animGo.transform.SetParent(go.transform, false);
                animGo.transform.localPosition = Vector3.zero;
                animGo.transform.localScale = Vector3.one;
                var sr = animGo.AddComponent<SpriteRenderer>();
                sr.sprite = frames[0];
                sr.sortingLayerName = CityMapSorting.LayerCharacter;
                sr.sortingOrder = CityMapSorting.OrderFx;

                fx.AnimRoot = animGo.transform;
                fx.Renderer = sr;

                string path = $"{PrefabDir}/{prefabName}.prefab";
                PrefabUtility.SaveAsPrefabAsset(go, path);
                Debug.Log($"[PlantFx] 已写入 {path} frames={frames.Count}");
                return true;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        static GameObject LoadPrefab(string name)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{name}.prefab");
        }

        static void EnsureTexturesAsSprites(string folder)
        {
            folder = ResolveFolder(folder);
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

        static string ResolveFolder(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            path = path.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(path)) return path;
            string[] parts = path.Split('/');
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
            // 6.png / 10.png / boom_11 等按数字升序，避免 "10","11","6" 字符串乱序
            string name = Path.GetFileNameWithoutExtension(path);
            if (int.TryParse(name, out int n))
                return n.ToString("D6");
            int start = -1, end = -1;
            for (int i = 0; i < name.Length; i++)
            {
                if (char.IsDigit(name[i]))
                {
                    if (start < 0) start = i;
                    end = i;
                }
                else if (start >= 0) break;
            }
            if (start >= 0 && int.TryParse(name.Substring(start, end - start + 1), out n))
                return n.ToString("D6") + "_" + name;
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
