using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.CityMap;
using UnityEditor;
using UnityEngine;

namespace Game.Zombie.Editor
{
    /// <summary>
    /// 从 Bullet/火焰爆炸、Bullet/电球爆炸 序列帧生成 Boss 球消失特效预制体。
    /// </summary>
    public static class BossBallHitFxPrefabBuilder
    {
        const string BulletRoot = "Assets/Model/Sprites/Bullet";
        const string PrefabDir = "Assets/Game/Resources_moved/Prefabs/Game/Zombie";

        [MenuItem("Game/Zombie/Build Boss Ball Hit FX Prefabs")]
        public static void BuildMenu() => BuildAll(showDialog: true);

        public static int BuildAll(bool showDialog = true)
        {
            string fireFolder = ResolveFolder($"{BulletRoot}/火焰爆炸");
            string iceFolder = ResolveFolder($"{BulletRoot}/电球爆炸");
            EnsureTexturesAsSprites(fireFolder);
            EnsureTexturesAsSprites(iceFolder);
            EnsureFolder(PrefabDir);

            int ok = 0;
            if (BuildOne("BossFx_FireBall", fireFolder, animFps: 16f)) ok++;
            if (BuildOne("BossFx_IceBall", iceFolder, animFps: 16f)) ok++;

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var mgr = Object.FindObjectOfType<ZombieManager>();
            if (mgr != null)
            {
                mgr.PrefabBossFireHitFx = LoadPrefab("BossFx_FireBall");
                mgr.PrefabBossIceHitFx = LoadPrefab("BossFx_IceBall");
                EditorUtility.SetDirty(mgr);
            }

            if (showDialog)
            {
                EditorUtility.DisplayDialog("Boss Ball Hit FX",
                    $"已生成 {ok}/2 个特效预制体到：\n{PrefabDir}\n\n" +
                    "火球 → 火焰爆炸；冰球 → 电球爆炸。\n" +
                    (mgr != null ? "已写入当前场景 ZombieManager。" : "请再 Setup Manager 或手动拖 Prefab。"),
                    "OK");
            }
            return ok;
        }

        static bool BuildOne(string prefabName, string spriteFolder, float animFps)
        {
            if (!AssetDatabase.IsValidFolder(spriteFolder))
            {
                Debug.LogWarning($"[BossBallFx] 缺少目录: {spriteFolder}");
                return false;
            }

            var frames = LoadSortedSprites(spriteFolder);
            if (frames.Count == 0)
            {
                Debug.LogWarning($"[BossBallFx] 无序列帧: {spriteFolder}");
                return false;
            }

            var go = new GameObject(prefabName);
            try
            {
                var fx = go.AddComponent<BossBallHitFx>();
                fx.AnimFps = animFps;
                fx.Frames = frames.ToArray();

                var animGo = new GameObject("Anim");
                animGo.transform.SetParent(go.transform, false);
                var sr = animGo.AddComponent<SpriteRenderer>();
                sr.sprite = frames[0];
                sr.sortingLayerName = CityMapSorting.LayerCharacter;
                sr.sortingOrder = CityMapSorting.OrderFx;

                fx.AnimRoot = animGo.transform;
                fx.Renderer = sr;

                string path = $"{PrefabDir}/{prefabName}.prefab";
                PrefabUtility.SaveAsPrefabAsset(go, path);
                Debug.Log($"[BossBallFx] 已写入 {path} frames={frames.Count}");
                return true;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        static GameObject LoadPrefab(string name)
            => AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{name}.prefab");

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
            string name = Path.GetFileNameWithoutExtension(path);
            // frame_30_000007 → 按末尾数字
            int us = name.LastIndexOf('_');
            if (us >= 0 && int.TryParse(name.Substring(us + 1), out int n))
                return n.ToString("D6");
            if (int.TryParse(name, out int plain))
                return plain.ToString("D6");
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
