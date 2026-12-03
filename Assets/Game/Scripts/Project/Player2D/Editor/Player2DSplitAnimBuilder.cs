#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using Game.CityMap;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.Player2D.Editor
{
    /// <summary>
    /// 从 Sprites/Body、Sprites/Leg 生成上下半身分离动画，并写入玩家预制体 Body/Leg。
    /// </summary>
    public static class Player2DSplitAnimBuilder
    {
        const string BodyRoot = "Assets/Model/Sprites/Body";
        const string LegRoot = "Assets/Model/Sprites/Leg";
        const string OutRoot = "Assets/Game/Animation/Player2D";
        const string BodyOut = OutRoot + "/Body";
        const string LegOut = OutRoot + "/Leg";

        public const string BodyControllerPath = BodyOut + "/Player2D_Body.controller";
        public const string LegControllerPath = LegOut + "/Player2D_Leg.controller";

        struct DirDef
        {
            public string Folder;
            public string Suffix;
            public Vector2 Blend;
        }

        static readonly DirDef[] Dirs =
        {
            new DirDef { Folder = "Up", Suffix = "Up", Blend = new Vector2(0f, 1f) },
            new DirDef { Folder = "Under", Suffix = "Down", Blend = new Vector2(0f, -1f) },
            new DirDef { Folder = "Left", Suffix = "Left", Blend = new Vector2(-1f, 0f) },
            new DirDef { Folder = "Right", Suffix = "Right", Blend = new Vector2(1f, 0f) },
            new DirDef { Folder = "UP_Left", Suffix = "UpLeft", Blend = new Vector2(-0.7071f, 0.7071f) },
            new DirDef { Folder = "UP_Right", Suffix = "UpRight", Blend = new Vector2(0.7071f, 0.7071f) },
            new DirDef { Folder = "Under_Left", Suffix = "DownLeft", Blend = new Vector2(-0.7071f, -0.7071f) },
            new DirDef { Folder = "Under_Right", Suffix = "DownRight", Blend = new Vector2(0.7071f, -0.7071f) },
        };

        [MenuItem("Game/Player 2D/Set Player Sprites PPU 75")]
        public static void SetAllPlayerSpritesPpu75()
        {
            SetPixelsPerUnit(new[]
            {
                "Assets/Model/Sprites/Body",
                "Assets/Model/Sprites/Leg",
                "Assets/Model/Sprites/Normal_Move",
            }, 75f);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("Player 2D", "已将玩家精灵 Pixels Per Unit 设为 75。", "OK");
        }

        static void SetPixelsPerUnit(string[] roots, float ppu)
        {
            try
            {
                AssetDatabase.StartAssetEditing();
                for (int r = 0; r < roots.Length; r++)
                {
                    if (!AssetDatabase.IsValidFolder(roots[r])) continue;
                    var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { roots[r] });
                    for (int i = 0; i < guids.Length; i++)
                    {
                        var path = AssetDatabase.GUIDToAssetPath(guids[i]);
                        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                        if (importer == null) continue;
                        if (Mathf.Abs(importer.spritePixelsPerUnit - ppu) < 0.01f) continue;
                        importer.spritePixelsPerUnit = ppu;
                        importer.SaveAndReimport();
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        [MenuItem("Game/Player 2D/Build Split Body & Leg Anims")]
        public static void BuildAll()
        {
            EnsureFolder(BodyOut + "/Melee");
            EnsureFolder(BodyOut + "/Melee_atk");
            EnsureFolder(BodyOut + "/Shoot1_run");
            EnsureFolder(BodyOut + "/Shoot1_atk");
            EnsureFolder(BodyOut + "/Shoot2_run");
            EnsureFolder(BodyOut + "/Shoot2_atk");
            EnsureFolder(BodyOut + "/Shoot3_run");
            EnsureFolder(BodyOut + "/Shoot3_atk");
            EnsureFolder(BodyOut + "/Run");
            EnsureFolder(LegOut + "/Run");

            ConvertTexturesToSprites(BodyRoot);
            ConvertTexturesToSprites(LegRoot);
            AssetDatabase.Refresh();

            var bodyMelee = BuildDirClips($"{BodyRoot}/Melee", $"{BodyOut}/Melee", "Body_Melee", 12f, loop: true);
            var bodyMeleeAtk = BuildDirClips($"{BodyRoot}/Melee_atk", $"{BodyOut}/Melee_atk", "Body_MeleeAtk", 12f, loop: false);
            var shoot1Run = BuildDirClips($"{BodyRoot}/Shoot1_run", $"{BodyOut}/Shoot1_run", "Body_Shoot1Run", 12f, loop: true);
            var shoot1Atk = BuildDirClips($"{BodyRoot}/Shoot1_atk", $"{BodyOut}/Shoot1_atk", "Body_Shoot1Atk", 12f, loop: false);
            var shoot2Run = BuildDirClips($"{BodyRoot}/Shoot2_run", $"{BodyOut}/Shoot2_run", "Body_Shoot2Run", 12f, loop: true);
            // 资源多包了一层 Shoot2_atk/Shoot2_atk/{Dir}
            var shoot2AtkRoot = AssetDatabase.IsValidFolder($"{BodyRoot}/Shoot2_atk/Shoot2_atk")
                ? $"{BodyRoot}/Shoot2_atk/Shoot2_atk"
                : $"{BodyRoot}/Shoot2_atk";
            var shoot2Atk = BuildDirClips(shoot2AtkRoot, $"{BodyOut}/Shoot2_atk", "Body_Shoot2Atk", 12f, loop: false);
            var shoot3Run = BuildDirClips($"{BodyRoot}/Shoot3_run", $"{BodyOut}/Shoot3_run", "Body_Shoot3Run", 12f, loop: true);
            var shoot3Atk = BuildDirClips($"{BodyRoot}/Shoot3_atk", $"{BodyOut}/Shoot3_atk", "Body_Shoot3Atk", 14f, loop: false);
            BuildDirClips($"{BodyRoot}/Run", $"{BodyOut}/Run", "Body_Run", 12f, loop: true);
            var legRun = BuildDirClips($"{LegRoot}/Run", $"{LegOut}/Run", "Leg_Run", 12f, loop: true);
            var legRunBack = BuildReversedDirClips(legRun, $"{LegOut}/RunBack", "Leg_RunBack");

            CreateBodyController(
                bodyMelee, bodyMeleeAtk,
                shoot1Run, shoot1Atk,
                shoot2Run, shoot2Atk,
                shoot3Run, shoot3Atk);
            CreateLegController(legRun, legRunBack);
            WireOntoPlayerPrefab();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorUtility.DisplayDialog("Player 2D",
                "已完成上下半身动画：\n" +
                "- Body：Melee / Shoot1 / Shoot2 / Shoot3\n" +
                "- Leg：Run + RunBack（倒走）\n" +
                "- 远程模式数字键 1/2/3 切枪\n\n" +
                BodyControllerPath + "\n" + LegControllerPath,
                "OK");
        }

        [MenuItem("Game/Player 2D/Build Leg Reverse Run Anims")]
        public static void BuildLegReverseOnly()
        {
            EnsureFolder(LegOut + "/Run");
            EnsureFolder(LegOut + "/RunBack");

            var legRun = LoadExistingDirClips($"{LegOut}/Run", "Leg_Run");
            if (legRun.Count == 0)
            {
                // 没有现成 Run 时从精灵重建
                ConvertTexturesToSprites(LegRoot);
                AssetDatabase.Refresh();
                legRun = BuildDirClips($"{LegRoot}/Run", $"{LegOut}/Run", "Leg_Run", 12f, loop: true);
            }

            if (legRun.Count == 0)
            {
                EditorUtility.DisplayDialog("Player 2D", "找不到 Leg_Run 八向动画，请先执行 Build Split Body & Leg Anims。", "OK");
                return;
            }

            var legRunBack = BuildReversedDirClips(legRun, $"{LegOut}/RunBack", "Leg_RunBack");
            CreateLegController(legRun, legRunBack);
            WireOntoPlayerPrefab();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("Player 2D",
                $"已生成腿部倒走动画 {legRunBack.Count} 个，并写入 controller（参数 Backwards）。\n\n" +
                $"{LegOut}/RunBack\n{LegControllerPath}",
                "OK");
        }

        static List<(AnimationClip clip, Vector2 blend)> BuildDirClips(
            string sourceFolder, string outFolder, string prefix, float fps, bool loop)
        {
            EnsureFolder(outFolder);
            var result = new List<(AnimationClip, Vector2)>();
            for (int i = 0; i < Dirs.Length; i++)
            {
                var def = Dirs[i];
                var sprites = LoadSortedSprites($"{sourceFolder}/{def.Folder}");
                if (sprites.Count == 0)
                {
                    Debug.LogWarning($"[Player2D] 无帧：{sourceFolder}/{def.Folder}");
                    continue;
                }

                string clipName = $"{prefix}_{def.Suffix}";
                var clip = CreateSpriteClip(clipName, sprites, fps, loop);
                string clipPath = $"{outFolder}/{clipName}.anim";
                WriteOrReplaceClip(clipPath, clip);
                result.Add((AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath), def.Blend));
                Debug.Log($"[Player2D] {clipName} ({sprites.Count} 帧, loop={loop})");
            }
            return result;
        }

        static void CreateBodyController(
            List<(AnimationClip clip, Vector2 blend)> meleeMove,
            List<(AnimationClip clip, Vector2 blend)> meleeAtk,
            List<(AnimationClip clip, Vector2 blend)> shoot1Move,
            List<(AnimationClip clip, Vector2 blend)> shoot1Atk,
            List<(AnimationClip clip, Vector2 blend)> shoot2Move,
            List<(AnimationClip clip, Vector2 blend)> shoot2Atk,
            List<(AnimationClip clip, Vector2 blend)> shoot3Move,
            List<(AnimationClip clip, Vector2 blend)> shoot3Atk)
        {
            if (File.Exists(BodyControllerPath))
                AssetDatabase.DeleteAsset(BodyControllerPath);

            var controller = AnimatorController.CreateAnimatorControllerAtPath(BodyControllerPath);
            controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveY", AnimatorControllerParameterType.Float);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            // 0=Melee 1=Shoot1 2=Shoot2 3=Shoot3
            controller.AddParameter("Weapon", AnimatorControllerParameterType.Int);

            var sm = controller.layers[0].stateMachine;
            var meleeMoveState = sm.AddState("MeleeMove", new Vector3(280, 0, 0));
            var meleeAtkState = sm.AddState("MeleeAtk", new Vector3(520, 0, 0));
            var shoot1MoveState = sm.AddState("Shoot1Move", new Vector3(280, 120, 0));
            var shoot1AtkState = sm.AddState("Shoot1Atk", new Vector3(520, 120, 0));
            var shoot2MoveState = sm.AddState("Shoot2Move", new Vector3(280, 240, 0));
            var shoot2AtkState = sm.AddState("Shoot2Atk", new Vector3(520, 240, 0));
            var shoot3MoveState = sm.AddState("Shoot3Move", new Vector3(280, 360, 0));
            var shoot3AtkState = sm.AddState("Shoot3Atk", new Vector3(520, 360, 0));
            sm.defaultState = meleeMoveState;

            meleeMoveState.motion = CreateBlendTree(controller, "MeleeMove8", meleeMove);
            meleeAtkState.motion = CreateBlendTree(controller, "MeleeAtk8", meleeAtk);
            shoot1MoveState.motion = CreateBlendTree(controller, "Shoot1Move8", shoot1Move);
            shoot1AtkState.motion = CreateBlendTree(controller, "Shoot1Atk8", shoot1Atk);
            shoot2MoveState.motion = CreateBlendTree(controller, "Shoot2Move8", shoot2Move);
            shoot2AtkState.motion = CreateBlendTree(controller, "Shoot2Atk8", shoot2Atk);
            shoot3MoveState.motion = CreateBlendTree(controller, "Shoot3Move8", shoot3Move);
            shoot3AtkState.motion = CreateBlendTree(controller, "Shoot3Atk8", shoot3Atk);

            AddAnyAttack(sm, meleeAtkState, weapon: 0);
            AddAnyAttack(sm, shoot1AtkState, weapon: 1);
            AddAnyAttack(sm, shoot2AtkState, weapon: 2);
            AddAnyAttack(sm, shoot3AtkState, weapon: 3);

            AddAtkReturn(meleeAtkState, meleeMoveState);
            AddAtkReturn(shoot1AtkState, shoot1MoveState);
            AddAtkReturn(shoot2AtkState, shoot2MoveState);
            AddAtkReturn(shoot3AtkState, shoot3MoveState);

            // 武器切换：立即切（duration=0），静止时也能立刻换精灵
            var moves = new[] { meleeMoveState, shoot1MoveState, shoot2MoveState, shoot3MoveState };
            for (int from = 0; from < moves.Length; from++)
            {
                for (int to = 0; to < moves.Length; to++)
                {
                    if (from == to) continue;
                    var tr = moves[from].AddTransition(moves[to]);
                    tr.hasExitTime = false;
                    tr.duration = 0f;
                    tr.AddCondition(AnimatorConditionMode.Equals, to, "Weapon");
                }
            }

            EditorUtility.SetDirty(controller);
        }

        static void AddAnyAttack(AnimatorStateMachine sm, AnimatorState atk, int weapon)
        {
            var toAtk = sm.AddAnyStateTransition(atk);
            toAtk.hasExitTime = false;
            toAtk.duration = 0f;
            toAtk.canTransitionToSelf = false;
            toAtk.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
            toAtk.AddCondition(AnimatorConditionMode.Equals, weapon, "Weapon");
        }

        static void AddAtkReturn(AnimatorState atk, AnimatorState move)
        {
            var toMove = atk.AddTransition(move);
            toMove.hasExitTime = true;
            toMove.exitTime = 0.95f;
            toMove.duration = 0.05f;
            toMove.hasFixedDuration = true;
        }

        static void CreateLegController(
            List<(AnimationClip clip, Vector2 blend)> run,
            List<(AnimationClip clip, Vector2 blend)> runBack = null)
        {
            if (File.Exists(LegControllerPath))
                AssetDatabase.DeleteAsset(LegControllerPath);

            var controller = AnimatorController.CreateAnimatorControllerAtPath(LegControllerPath);
            controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveY", AnimatorControllerParameterType.Float);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Backwards", AnimatorControllerParameterType.Bool);

            var sm = controller.layers[0].stateMachine;
            var runState = sm.AddState("Run", new Vector3(280, 40, 0));
            sm.defaultState = runState;
            runState.motion = CreateBlendTree(controller, "LegRun8", run);

            if (runBack != null && runBack.Count > 0)
            {
                var backState = sm.AddState("RunBack", new Vector3(280, 160, 0));
                backState.motion = CreateBlendTree(controller, "LegRunBack8", runBack);

                var toBack = runState.AddTransition(backState);
                toBack.hasExitTime = false;
                toBack.duration = 0f;
                toBack.AddCondition(AnimatorConditionMode.If, 0f, "Backwards");

                var toFwd = backState.AddTransition(runState);
                toFwd.hasExitTime = false;
                toFwd.duration = 0f;
                toFwd.AddCondition(AnimatorConditionMode.IfNot, 0f, "Backwards");
            }

            EditorUtility.SetDirty(controller);
        }

        static List<(AnimationClip clip, Vector2 blend)> LoadExistingDirClips(string folder, string prefix)
        {
            var result = new List<(AnimationClip, Vector2)>();
            for (int i = 0; i < Dirs.Length; i++)
            {
                var def = Dirs[i];
                string path = $"{folder}/{prefix}_{def.Suffix}.anim";
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (clip == null) continue;
                result.Add((clip, def.Blend));
            }
            return result;
        }

        /// <summary>把已有 Run 片段的精灵关键帧倒序，生成 RunBack。</summary>
        static List<(AnimationClip clip, Vector2 blend)> BuildReversedDirClips(
            List<(AnimationClip clip, Vector2 blend)> source,
            string outFolder,
            string prefix)
        {
            EnsureFolder(outFolder);
            var result = new List<(AnimationClip, Vector2)>();
            var binding = new EditorCurveBinding
            {
                type = typeof(SpriteRenderer),
                path = "",
                propertyName = "m_Sprite"
            };

            for (int i = 0; i < source.Count; i++)
            {
                var src = source[i].clip;
                if (src == null) continue;

                var keys = AnimationUtility.GetObjectReferenceCurve(src, binding);
                if (keys == null || keys.Length == 0)
                {
                    Debug.LogWarning($"[Player2D] 无法倒序（无精灵曲线）：{src.name}");
                    continue;
                }

                string suffix = src.name;
                int us = suffix.LastIndexOf('_');
                if (us >= 0 && us < suffix.Length - 1)
                    suffix = suffix.Substring(us + 1);
                else
                    suffix = Dirs[Mathf.Clamp(i, 0, Dirs.Length - 1)].Suffix;

                string clipName = $"{prefix}_{suffix}";
                var sprites = new List<Sprite>(keys.Length);
                for (int k = keys.Length - 1; k >= 0; k--)
                {
                    if (keys[k].value is Sprite sp)
                        sprites.Add(sp);
                }

                float fps = src.frameRate > 0.01f ? src.frameRate : 12f;
                var settings = AnimationUtility.GetAnimationClipSettings(src);
                var clip = CreateSpriteClip(clipName, sprites, fps, settings.loopTime);
                string clipPath = $"{outFolder}/{clipName}.anim";
                WriteOrReplaceClip(clipPath, clip);
                result.Add((AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath), source[i].blend));
                Debug.Log($"[Player2D] {clipName}（倒序 {sprites.Count} 帧）");
            }

            return result;
        }

        static BlendTree CreateBlendTree(
            AnimatorController controller,
            string name,
            List<(AnimationClip clip, Vector2 blend)> entries)
        {
            var tree = new BlendTree
            {
                name = name,
                blendType = BlendTreeType.FreeformDirectional2D,
                blendParameter = "MoveX",
                blendParameterY = "MoveY",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(tree, controller);
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].clip == null) continue;
                tree.AddChild(entries[i].clip, entries[i].blend);
            }
            return tree;
        }

        public static void WireOntoPlayerPrefab()
        {
            var prefabPath = Player2DPrefabBuilder.PrefabPath;
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null)
            {
                Debug.LogError("[Player2D] 找不到预制体：" + prefabPath);
                return;
            }

            try
            {
                var bodyCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(BodyControllerPath);
                var legCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(LegControllerPath);

                // 真正角色在 PlayerSprite/Body|Leg；根下 Body/Leg 是多余的
                var spriteRoot = root.transform.Find("PlayerSprite");
                if (spriteRoot == null)
                {
                    var go = new GameObject("PlayerSprite");
                    spriteRoot = go.transform;
                    spriteRoot.SetParent(root.transform, false);
                    go.layer = root.layer;
                }
                spriteRoot.gameObject.SetActive(true);

                var body = EnsurePart(spriteRoot, "Body", CityMapSorting.OrderPlayer + 2, bodyCtrl);
                var leg = EnsurePart(spriteRoot, "Leg", CityMapSorting.OrderPlayer + 1, legCtrl);

                for (int i = 0; i < root.transform.childCount; i++)
                {
                    var c = root.transform.GetChild(i);
                    if (c.name == "Body" || c.name == "Leg")
                        c.gameObject.SetActive(false);
                }

                var rootSr = root.GetComponent<SpriteRenderer>();
                if (rootSr != null) rootSr.enabled = false;
                var rootAnim = root.GetComponent<Animator>();
                if (rootAnim != null) rootAnim.enabled = false;

                var ctrl = root.GetComponent<Player2DController>();
                if (ctrl != null)
                {
                    ctrl.BodyAnimator = body.animator;
                    ctrl.LegAnimator = leg.animator;
                    ctrl.Animator = body.animator;
                }

                var shadow = root.GetComponent<Player2DShadow>();
                if (shadow != null)
                {
                    shadow.SourceBody = body.renderer;
                    shadow.SourceLeg = leg.renderer;
                    shadow.Source = body.renderer;
                }

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                EditorGUIUtility.PingObject(Selection.activeObject);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        struct PartRefs
        {
            public SpriteRenderer renderer;
            public Animator animator;
        }

        static PartRefs EnsurePart(Transform root, string name, int sortingOrder, RuntimeAnimatorController controller)
        {
            var t = root.Find(name);
            GameObject go;
            if (t == null)
            {
                go = new GameObject(name);
                go.transform.SetParent(root, false);
                go.layer = root.gameObject.layer;
            }
            else go = t.gameObject;

            var sr = go.GetComponent<SpriteRenderer>();
            if (sr == null) sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = CityMapSorting.LayerCharacter;
            sr.sortingOrder = sortingOrder;
            sr.color = Color.white;

            var anim = go.GetComponent<Animator>();
            if (anim == null) anim = go.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.updateMode = AnimatorUpdateMode.Normal;

            // 默认朝下第一帧
            if (controller != null)
            {
                anim.SetFloat("MoveX", 0f);
                anim.SetFloat("MoveY", -1f);
                anim.SetFloat("Speed", 0f);
            }

            return new PartRefs { renderer = sr, animator = anim };
        }

        static void ConvertTexturesToSprites(string root)
        {
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { root });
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

                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.mipmapEnabled = false;
                    importer.filterMode = FilterMode.Point;
                    importer.spritePixelsPerUnit = 75f;
                    importer.alphaIsTransparency = true;
                    importer.npotScale = TextureImporterNPOTScale.None;

                    var settings = new TextureImporterSettings();
                    importer.ReadTextureSettings(settings);
                    settings.spriteMeshType = SpriteMeshType.FullRect;
                    settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
                    importer.SetTextureSettings(settings);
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
            var list = new List<Sprite>();
            if (!AssetDatabase.IsValidFolder(folder)) return list;
            var guids = AssetDatabase.FindAssets("t:Sprite", new[] { folder });
            for (int i = 0; i < guids.Length; i++)
            {
                var path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sp != null) list.Add(sp);
            }
            list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return list;
        }

        static AnimationClip CreateSpriteClip(string name, List<Sprite> sprites, float fps, bool loop)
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
            settings.loopTime = loop;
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
            else AssetDatabase.CreateAsset(clip, path);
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
