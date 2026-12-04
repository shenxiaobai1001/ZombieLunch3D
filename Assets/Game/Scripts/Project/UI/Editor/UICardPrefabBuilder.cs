using System.Collections.Generic;
using System.IO;
using Game.Plant;
using UnityEditor;
using UnityEngine;

namespace Game.UI.Editor
{
    /// <summary>生成 UICard 预制体，并把植物图标写入 IconEntries。</summary>
    public static class UICardPrefabBuilder
    {
        const string PrefabPath = "Assets/Game/Resources_moved/Prefabs/UI/UICard.prefab";
        const string CardPath = "Assets/Game/Resources_moved/Prefabs/UI/Card.prefab";
        const string IconRoot = "Assets/Model/UI/Icon/Plant/";

        [MenuItem("Game/UI/Build UICard Prefab")]
        public static void BuildMenu()
        {
            int n = Build(showDialog: true);
            Debug.Log($"[UICard] Build done: {n}");
        }

        public static int Build(bool showDialog = true)
        {
            EnsureFolder(Path.GetDirectoryName(PrefabPath).Replace('\\', '/'));

            var card = AssetDatabase.LoadAssetAtPath<GameObject>(CardPath);
            if (card == null)
            {
                if (showDialog)
                    EditorUtility.DisplayDialog("UICard", $"缺少 Card 蓝本：\n{CardPath}", "OK");
                return 0;
            }

            var root = new GameObject("UICard", typeof(RectTransform));
            var rt = root.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;

            var ui = root.AddComponent<UICard>();
            ui.CardPrefab = card;
            ui.Radius = 180f;
            ui.CardScale = 0.55f;
            ui.Plants = new List<PlantType>
            {
                PlantType.PeaShooter,
                PlantType.IcePeaShooter,
                PlantType.Cherry,
                PlantType.Papper,
                PlantType.Nut,
                PlantType.SunFlower,
            };
            ui.IconEntries = BuildIconEntries();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (showDialog)
            {
                EditorUtility.DisplayDialog("UICard",
                    prefab != null
                        ? $"已生成：\n{PrefabPath}\n运行时也会由 UICard.Ensure() 自动创建。"
                        : "生成失败",
                    "OK");
            }
            return prefab != null ? 1 : 0;
        }

        static List<UICard.PlantIconEntry> BuildIconEntries()
        {
            var list = new List<UICard.PlantIconEntry>();
            Add(list, PlantType.PeaShooter, "Plant_PeaShooter.png");
            Add(list, PlantType.IcePeaShooter, "Plant_IcePeaShooter.png");
            Add(list, PlantType.Cherry, "Plant_Cherry.png");
            Add(list, PlantType.Papper, "Plant_Papper.png");
            Add(list, PlantType.Nut, "Plant_Nut.png");
            Add(list, PlantType.SunFlower, "Sunflower2009HD.Sunflower2009HD.png");
            return list;
        }

        static void Add(List<UICard.PlantIconEntry> list, PlantType type, string file)
        {
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>(IconRoot + file);
            list.Add(new UICard.PlantIconEntry { Type = type, Icon = sp });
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
