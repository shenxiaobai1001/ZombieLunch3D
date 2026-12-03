using Game.CityMap;
using UnityEditor;
using UnityEngine;

namespace Game.Common.Editor
{
    /// <summary>生成可编辑的 FanBadge 预制体（名字 TextMesh + 圆形遮罩头像）。</summary>
    [InitializeOnLoad]
    public static class FanBadgePrefabBuilder
    {
        const string PrefabDir = "Assets/Game/Resources_moved/Prefabs/Game/Common";
        const string PrefabPath = PrefabDir + "/FanBadge.prefab";
        const string SpriteDir = PrefabDir + "/FanBadgeSprites";

        static FanBadgePrefabBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isPlaying) return;
                if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null) return;
                Build(silent: true);
            };
        }

        [MenuItem("Game/Common/Build FanBadge Prefab")]
        public static void BuildMenu() => Build(silent: false);

        public static void Build() => Build(silent: Application.isBatchMode);

        public static void Build(bool silent)
        {
            EnsureFolder(PrefabDir);
            EnsureFolder(SpriteDir);

            var circle = EnsureCircleSprite($"{SpriteDir}/FanBadge_CircleMask.png");
            var avatar = EnsureDefaultAvatar($"{SpriteDir}/FanBadge_DefaultAvatar.png");

            var go = new GameObject("FanBadge");
            try
            {
                var badge = go.AddComponent<FanBadge>();
                badge.LocalOffset = new Vector3(0f, 1.35f, 0f);
                badge.FaceCamera = true;
                badge.Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

                // Name
                var nameGo = new GameObject("Name");
                nameGo.transform.SetParent(go.transform, false);
                nameGo.transform.localPosition = new Vector3(0f, 0.84f, 0f);
                var tm = nameGo.AddComponent<TextMesh>();
                tm.anchor = TextAnchor.LowerCenter;
                tm.alignment = TextAlignment.Center;
                tm.characterSize = 0.24f;
                tm.fontSize = 32;
                tm.color = Color.white;
                tm.text = "观众名";
                if (badge.Font != null)
                {
                    tm.font = badge.Font;
                    var mr = nameGo.GetComponent<MeshRenderer>();
                    if (mr != null && badge.Font.material != null)
                    {
                        mr.sharedMaterial = badge.Font.material;
                        mr.sortingLayerName = CityMapSorting.LayerCharacter;
                        mr.sortingOrder = CityMapSorting.OrderFx + 2;
                    }
                }
                badge.NameLabel = tm;

                // Mask
                var maskGo = new GameObject("AvatarMask");
                maskGo.transform.SetParent(go.transform, false);
                maskGo.transform.localPosition = new Vector3(0f, 0.05f, 0f);
                maskGo.transform.localScale = Vector3.one * 1.1f;
                var mask = maskGo.AddComponent<SpriteMask>();
                mask.sprite = circle;
                mask.isCustomRangeActive = true;
                int layerId = SortingLayer.NameToID(CityMapSorting.LayerCharacter);
                mask.frontSortingLayerID = layerId;
                mask.backSortingLayerID = layerId;
                mask.frontSortingOrder = CityMapSorting.OrderFx + 1;
                mask.backSortingOrder = CityMapSorting.OrderFx - 1;
                badge.AvatarMask = mask;

                // Avatar
                var avGo = new GameObject("Avatar");
                avGo.transform.SetParent(go.transform, false);
                avGo.transform.localPosition = new Vector3(0f, 0.05f, 0f);
                avGo.transform.localScale = Vector3.one * 1.1f;
                var sr = avGo.AddComponent<SpriteRenderer>();
                sr.sprite = avatar;
                sr.sortingLayerName = CityMapSorting.LayerCharacter;
                sr.sortingOrder = CityMapSorting.OrderFx;
                sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                badge.Avatar = sr;

                PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                if (!silent)
                    Selection.activeObject = asset;
                Debug.Log($"[FanBadge] 已生成预制体：{PrefabPath}");
                if (!silent && !Application.isBatchMode)
                {
                    EditorUtility.DisplayDialog("FanBadge",
                        $"已生成预制体：\n{PrefabPath}\n\n可直接改层级/偏移/字体/头像框样式。\n弹幕召唤时会自动挂到僵尸/植物上。",
                        "OK");
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        static Sprite EnsureCircleSprite(string path)
        {
            return WriteSprite(path, 64, (x, y, size) =>
            {
                float r = (size - 1) * 0.5f;
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(r, r));
                float a = Mathf.Clamp01(1f - (d - (r - 1.2f)) / 1.2f);
                return new Color(1f, 1f, 1f, a);
            });
        }

        static Sprite EnsureDefaultAvatar(string path)
        {
            return WriteSprite(path, 32, (x, y, size) =>
            {
                bool head = (x - 16) * (x - 16) + (y - 20) * (y - 20) < 36;
                bool body = y < 14 && Mathf.Abs(x - 16) < 8;
                return head || body
                    ? new Color(0.85f, 0.85f, 0.9f, 1f)
                    : new Color(0.35f, 0.38f, 0.45f, 1f);
            });
        }

        static Sprite WriteSprite(string path, int size, System.Func<int, int, int, Color> pixel)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                tex.SetPixel(x, y, pixel(x, y, size));
            tex.Apply(false, false);
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = size;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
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
