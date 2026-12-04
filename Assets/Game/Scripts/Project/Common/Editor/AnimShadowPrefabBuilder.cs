using System.Collections.Generic;
using System.IO;
using Game.CityMap;
using UnityEditor;
using UnityEngine;

namespace Game.Common.Editor
{
    /// <summary>
    /// 给植物/僵尸/车辆预制体写入 AnimShadow 子物体，方便在 Hierarchy 里手调位置。
    /// </summary>
    public static class AnimShadowPrefabBuilder
    {
        static readonly string[] PlantPrefabs =
        {
            "Plant_PeaShooter",
            "Plant_IcePeaShooter",
            "Plant_Cherry",
            "Plant_Papper",
            "Plant_Nut",
            "Plant_SunFlower",
        };

        static readonly string[] ZombiePrefabs =
        {
            "Zombie_Normal",
            "Zombie_Allstar",
            "Zombie_Ball",
            "Zombie_Giant",
            "Zombie_Icecar",
            "Zombie_Boss",
        };

        const string PlantDir = "Assets/Game/Resources_moved/Prefabs/Game/Plant";
        const string ZombieDir = "Assets/Game/Resources_moved/Prefabs/Game/Zombie";
        const string CarPath = "Assets/Game/Resources_moved/Prefabs/Game/Car/Car.prefab";

        [MenuItem("Game/Shadow/Add AnimShadow To Prefabs")]
        public static void BuildMenu()
        {
            int n = BuildAll(showDialog: true, onlyIfMissing: false);
            Debug.Log($"[AnimShadow] updated {n} prefabs");
        }

        /// <summary>供 Unity -executeMethod 批处理调用。</summary>
        public static void BuildBatch()
        {
            int n = BuildAll(showDialog: false, onlyIfMissing: false);
            Debug.Log($"[AnimShadow] batch updated {n} prefabs");
            EditorApplication.Exit(0);
        }

        public static int BuildAll(bool showDialog, bool onlyIfMissing)
        {
            int ok = 0;
            foreach (var name in PlantPrefabs)
            {
                if (PatchPrefab($"{PlantDir}/{name}.prefab", onlyIfMissing, plantLike: true)) ok++;
            }
            foreach (var name in ZombiePrefabs)
            {
                if (PatchPrefab($"{ZombieDir}/{name}.prefab", onlyIfMissing, plantLike: false)) ok++;
            }
            if (PatchPrefab(CarPath, onlyIfMissing, plantLike: false, visualName: "Visual")) ok++;

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (showDialog)
            {
                EditorUtility.DisplayDialog(
                    "AnimShadow",
                    $"已处理 {ok} 个预制体。\n在 Hierarchy/Prefab 里选中 AnimShadow 即可手调位置、旋转、缩放。",
                    "OK");
            }
            return ok;
        }

        static bool PatchPrefab(string path, bool onlyIfMissing, bool plantLike, string visualName = null)
        {
            if (!File.Exists(path)) return false;

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var existing = root.transform.Find("AnimShadow");
                if (existing != null && onlyIfMissing)
                    return false;

                var sources = CollectSources(root.transform, plantLike, visualName);
                if (sources.Count == 0)
                {
                    Debug.LogWarning($"[AnimShadow] 无源精灵: {path}");
                    return false;
                }

                Transform shadowRoot = existing;
                if (shadowRoot == null)
                {
                    var go = new GameObject("AnimShadow");
                    shadowRoot = go.transform;
                    shadowRoot.SetParent(root.transform, false);
                    shadowRoot.localPosition = SpriteAnimShadow.DefaultOffset;
                    shadowRoot.localRotation = Quaternion.Euler(0f, 0f, SpriteAnimShadow.DefaultZRotation);
                    shadowRoot.localScale = SpriteAnimShadow.DefaultScale;
                }

                var shadowRenderers = new List<SpriteRenderer>(sources.Count);
                for (int i = 0; i < sources.Count; i++)
                {
                    var src = sources[i];
                    string childName = "Sh_" + src.name;
                    var child = shadowRoot.Find(childName);
                    if (child == null)
                    {
                        var cgo = new GameObject(childName);
                        child = cgo.transform;
                        child.SetParent(shadowRoot, false);
                        child.localPosition = Vector3.zero;
                        child.localRotation = Quaternion.identity;
                        child.localScale = Vector3.one;
                    }

                    var sr = child.GetComponent<SpriteRenderer>();
                    if (sr == null) sr = child.gameObject.AddComponent<SpriteRenderer>();
                    sr.sprite = src.sprite;
                    sr.color = new Color(0f, 0f, 0f, 0.55f);
                    sr.sortingLayerName = CityMapSorting.LayerCharacter;
                    sr.sortingOrder = CityMapSorting.OrderShadow - i;
                    shadowRenderers.Add(sr);
                }

                var comp = root.GetComponent<SpriteAnimShadow>();
                if (comp == null) comp = root.AddComponent<SpriteAnimShadow>();
                comp.ShadowRoot = shadowRoot;
                comp.Sources = sources.ToArray();
                comp.Shadows = shadowRenderers.ToArray();
                comp.ShadowColor = new Color(0f, 0f, 0f, 0.55f);
                comp.Visible = true;

                PrefabUtility.SaveAsPrefabAsset(root, path);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static List<SpriteRenderer> CollectSources(Transform root, bool plantLike, string visualName)
        {
            var list = new List<SpriteRenderer>(2);
            if (!string.IsNullOrEmpty(visualName))
            {
                var v = root.Find(visualName);
                if (v != null)
                {
                    var sr = v.GetComponent<SpriteRenderer>();
                    if (sr != null) list.Add(sr);
                }
            }

            var body = root.Find("Body");
            if (body != null)
            {
                var sr = body.GetComponent<SpriteRenderer>();
                if (sr != null) list.Add(sr);
            }

            if (!plantLike)
            {
                var leg = root.Find("Leg");
                if (leg != null)
                {
                    var sr = leg.GetComponent<SpriteRenderer>();
                    if (sr != null && sr.enabled) list.Add(sr);
                }
            }

            // 回退：根下第一个非影子 SpriteRenderer
            if (list.Count == 0)
            {
                var animShadow = root.Find("AnimShadow");
                var all = root.GetComponentsInChildren<SpriteRenderer>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    var sr = all[i];
                    if (sr == null) continue;
                    if (sr.transform.name.Contains("Shadow") || sr.transform.name.Contains("AnimShadow")) continue;
                    if (animShadow != null && (sr.transform == animShadow || sr.transform.IsChildOf(animShadow))) continue;
                    list.Add(sr);
                    break;
                }
            }
            return list;
        }

        /// <summary>给正在构建的预制体根节点挂上 AnimShadow（供 Plant/Zombie Builder 调用）。</summary>
        public static void AttachTo(GameObject root, params SpriteRenderer[] sources)
        {
            if (root == null || sources == null || sources.Length == 0) return;
            var filtered = new List<SpriteRenderer>(sources.Length);
            for (int i = 0; i < sources.Length; i++)
                if (sources[i] != null) filtered.Add(sources[i]);
            if (filtered.Count == 0) return;

            var existing = root.transform.Find("AnimShadow");
            Transform shadowRoot = existing;
            if (shadowRoot == null)
            {
                var go = new GameObject("AnimShadow");
                shadowRoot = go.transform;
                shadowRoot.SetParent(root.transform, false);
                shadowRoot.localPosition = SpriteAnimShadow.DefaultOffset;
                shadowRoot.localRotation = Quaternion.Euler(0f, 0f, SpriteAnimShadow.DefaultZRotation);
                shadowRoot.localScale = SpriteAnimShadow.DefaultScale;
            }

            var shadowRenderers = new List<SpriteRenderer>(filtered.Count);
            for (int i = 0; i < filtered.Count; i++)
            {
                var src = filtered[i];
                string childName = "Sh_" + src.name;
                var child = shadowRoot.Find(childName);
                if (child == null)
                {
                    var cgo = new GameObject(childName);
                    child = cgo.transform;
                    child.SetParent(shadowRoot, false);
                    child.localPosition = Vector3.zero;
                    child.localRotation = Quaternion.identity;
                    child.localScale = Vector3.one;
                }
                var sr = child.GetComponent<SpriteRenderer>();
                if (sr == null) sr = child.gameObject.AddComponent<SpriteRenderer>();
                sr.sprite = src.sprite;
                sr.color = new Color(0f, 0f, 0f, 0.55f);
                sr.sortingLayerName = CityMapSorting.LayerCharacter;
                sr.sortingOrder = CityMapSorting.OrderShadow - i;
                shadowRenderers.Add(sr);
            }

            var comp = root.GetComponent<SpriteAnimShadow>();
            if (comp == null) comp = root.AddComponent<SpriteAnimShadow>();
            comp.ShadowRoot = shadowRoot;
            comp.Sources = filtered.ToArray();
            comp.Shadows = shadowRenderers.ToArray();
            comp.ShadowColor = new Color(0f, 0f, 0f, 0.55f);
            comp.Visible = true;
        }
    }
}
