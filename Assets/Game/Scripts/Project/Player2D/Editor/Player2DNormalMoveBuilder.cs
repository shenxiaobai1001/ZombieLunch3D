#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.Player2D.Editor
{
    /// <summary>
    /// 把 Normal_Move 八方向序列帧设为 Sprite，并生成 Walk 动画 + AnimatorController。
    /// </summary>
    public static class Player2DNormalMoveBuilder
    {
        const string SourceRoot = "Assets/Model/Sprites/Normal_Move";
        const string OutRoot = "Assets/Game/Animation/Player2D";
        public const string ControllerAssetPath = OutRoot + "/Player2D_NormalMove.controller";

        struct DirDef
        {
            public string Folder;
            public string ClipName;
            public Vector2 Blend;
        }

        // Blend：对应输入 MoveX / MoveY（Y 向上）
        static readonly DirDef[] Dirs =
        {
            new DirDef { Folder = "Up", ClipName = "Walk_Up", Blend = new Vector2(0f, 1f) },
            new DirDef { Folder = "Under", ClipName = "Walk_Down", Blend = new Vector2(0f, -1f) },
            new DirDef { Folder = "Left", ClipName = "Walk_Left", Blend = new Vector2(-1f, 0f) },
            new DirDef { Folder = "Right", ClipName = "Walk_Right", Blend = new Vector2(1f, 0f) },
            new DirDef { Folder = "UP_Left", ClipName = "Walk_UpLeft", Blend = new Vector2(-0.7071f, 0.7071f) },
            new DirDef { Folder = "UP_Right", ClipName = "Walk_UpRight", Blend = new Vector2(0.7071f, 0.7071f) },
            new DirDef { Folder = "Under_Left", ClipName = "Walk_DownLeft", Blend = new Vector2(-0.7071f, -0.7071f) },
            new DirDef { Folder = "Under_Right", ClipName = "Walk_DownRight", Blend = new Vector2(0.7071f, -0.7071f) },
        };

        [MenuItem("Game/Player 2D/Build Normal Move Sprites & Animations")]
        public static void Build()
        {
            EnsureFolder(OutRoot);
            ConvertAllTexturesToSprites();
            AssetDatabase.Refresh();

            var clips = new List<AnimationClip>();
            var blends = new List<Vector2>();

            for (int i = 0; i < Dirs.Length; i++)
            {
                var def = Dirs[i];
                var sprites = LoadSortedSprites($"{SourceRoot}/{def.Folder}");
                if (sprites.Count == 0)
                {
                    Debug.LogError($"[Player2D] 方向 {def.Folder} 没有 Sprite，请确认 PNG 已导入。");
                    continue;
                }

                var clip = CreateSpriteClip(def.ClipName, sprites, 12f);
                var clipPath = $"{OutRoot}/{def.ClipName}.anim";
                WriteOrReplaceClip(clipPath, clip);
                clips.Add(AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath));
                blends.Add(def.Blend);
                Debug.Log($"[Player2D] 已生成 {def.ClipName} ({sprites.Count} 帧)");
            }

            CreateAnimatorController(clips, blends);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorUtility.DisplayDialog("Player 2D",
                "已完成：\n1) Normal_Move 贴图 → Sprite\n2) 八方向 Walk 动画\n3) AnimatorController\n\n路径：\n" + OutRoot,
                "OK");
        }

        public static RuntimeAnimatorController LoadController()
        {
            return AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerAssetPath);
        }

        static void ConvertAllTexturesToSprites()
        {
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { SourceRoot });
            try
            {
                AssetDatabase.StartAssetEditing();
                for (int i = 0; i < guids.Length; i++)
                {
                    var path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    if (!path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase))
                        continue;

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
                    if (importer.filterMode != FilterMode.Point)
                    {
                        importer.filterMode = FilterMode.Point;
                        dirty = true;
                    }
                    if (importer.spritePixelsPerUnit != 75f)
                    {
                        importer.spritePixelsPerUnit = 75f;
                        dirty = true;
                    }
                    if (!importer.alphaIsTransparency)
                    {
                        importer.alphaIsTransparency = true;
                        dirty = true;
                    }
                    if (importer.npotScale != TextureImporterNPOTScale.None)
                    {
                        importer.npotScale = TextureImporterNPOTScale.None;
                        dirty = true;
                    }

                    var settings = new TextureImporterSettings();
                    importer.ReadTextureSettings(settings);
                    settings.spriteMeshType = SpriteMeshType.FullRect;
                    settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
                    importer.SetTextureSettings(settings);

                    if (dirty || true)
                        importer.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        static List<Sprite> LoadSortedSprites(string folder)
        {
            var guids = AssetDatabase.FindAssets("t:Sprite", new[] { folder });
            var list = new List<Sprite>();
            for (int i = 0; i < guids.Length; i++)
            {
                var path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sp != null) list.Add(sp);
            }

            // Under0000, Under0001...
            list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return list;
        }

        static AnimationClip CreateSpriteClip(string name, List<Sprite> sprites, float fps)
        {
            var clip = new AnimationClip { name = name, frameRate = fps };
            var binding = new EditorCurveBinding
            {
                type = typeof(SpriteRenderer),
                path = "",
                propertyName = "m_Sprite"
            };

            var keys = new ObjectReferenceKeyframe[sprites.Count];
            for (int i = 0; i < sprites.Count; i++)
            {
                keys[i] = new ObjectReferenceKeyframe
                {
                    time = i / fps,
                    value = sprites[i]
                };
            }

            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            return clip;
        }

        static void WriteOrReplaceClip(string path, AnimationClip clip)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(clip, existing);
                EditorUtility.SetDirty(existing);
            }
            else
            {
                AssetDatabase.CreateAsset(clip, path);
            }
        }

        static void CreateAnimatorController(List<AnimationClip> clips, List<Vector2> blends)
        {
            if (File.Exists(ControllerAssetPath))
                AssetDatabase.DeleteAsset(ControllerAssetPath);

            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerAssetPath);
            controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveY", AnimatorControllerParameterType.Float);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);

            var root = controller.layers[0].stateMachine;
            var walk = root.AddState("Walk", new Vector3(300, 0, 0));
            root.defaultState = walk;

            // 单一 8 向 BlendTree；静止时由脚本把 animator.speed=0 冻在当前朝向
            var tree = new BlendTree
            {
                name = "Walk8Dir",
                blendType = BlendTreeType.FreeformDirectional2D,
                blendParameter = "MoveX",
                blendParameterY = "MoveY",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(tree, controller);

            for (int i = 0; i < clips.Count; i++)
            {
                if (clips[i] == null) continue;
                tree.AddChild(clips[i], blends[i]);
            }

            walk.motion = tree;
            EditorUtility.SetDirty(controller);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parts = path.Split('/');
            var cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                var next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }
    }
}
#endif
