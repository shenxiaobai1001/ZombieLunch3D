#if UNITY_EDITOR
using Game.CityMap;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Game.Player2D.Editor
{
    /// <summary>
    /// 生成玩家预制体到 Resources_moved（Yoo/Loaded 加载路径）。
    /// </summary>
    public static class Player2DPrefabBuilder
    {
        public const string PrefabDir = "Assets/Game/Resources_moved/Prefabs/Game/Player";
        public const string PrefabPath = PrefabDir + "/Player2D.prefab";
        /// <summary>传给 Loaded.Load&lt;GameObject&gt; 的相对路径（Prefabs/ 之后）。</summary>
        public const string PrefabLoadKey = "Game/Player/Player2D";

        [MenuItem("Game/Player 2D/Create Player Prefab")]
        public static void CreatePlayerPrefab()
        {
            if (Player2DNormalMoveBuilder.LoadController() == null)
            {
                if (!EditorUtility.DisplayDialog("Player 2D",
                        "尚未找到 AnimatorController。\n是否先生成八方向动画？",
                        "生成并继续", "取消"))
                    return;
                Player2DNormalMoveBuilder.Build();
            }

            EnsureFolder(PrefabDir);

            var root = new GameObject("Player2D");
            try
            {
                root.tag = "Player";
                int charLayer = LayerMask.NameToLayer("Character");
                if (charLayer >= 0) root.layer = charLayer;

                var sr = root.AddComponent<SpriteRenderer>();
                sr.sortingLayerName = CityMapSorting.LayerCharacter;
                sr.sortingOrder = CityMapSorting.OrderPlayer;
                sr.color = Color.white;

                const string DefaultSpritePath = "Assets/Model/Sprites/Normal_Move/Under/Under0000.png";
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(DefaultSpritePath);
                if (sprite == null)
                {
                    var objs = AssetDatabase.LoadAllAssetsAtPath(DefaultSpritePath);
                    for (int i = 0; i < objs.Length; i++)
                    {
                        if (objs[i] is Sprite s)
                        {
                            sprite = s;
                            break;
                        }
                    }
                }
                if (sprite != null) sr.sprite = sprite;
                else Debug.LogWarning("[Player2D] 默认精灵加载失败：" + DefaultSpritePath);

                root.transform.localScale = Vector3.one * 2.5f;

                var animator = root.AddComponent<Animator>();
                animator.runtimeAnimatorController = Player2DNormalMoveBuilder.LoadController();
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.updateMode = AnimatorUpdateMode.Normal;

                var rb = root.AddComponent<Rigidbody2D>();
                rb.gravityScale = 0f;
                rb.freezeRotation = true;
                rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                rb.interpolation = RigidbodyInterpolation2D.Interpolate;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;

                var col = root.AddComponent<CircleCollider2D>();
                col.radius = 0.28f;
                col.offset = new Vector2(0f, 0.28f);

                var ctrl = root.AddComponent<Player2DController>();
                ctrl.Animator = animator;
                ctrl.MoveSpeed = 15f;

                var shadowGo = new GameObject("Shadow");
                shadowGo.transform.SetParent(root.transform, false);
                shadowGo.transform.localPosition = new Vector3(0.22f, -0.38f, 0f);
                shadowGo.transform.localRotation = Quaternion.Euler(0f, 0f, -38f);
                shadowGo.transform.localScale = new Vector3(1.05f, 0.44f, 1f);
                if (charLayer >= 0) shadowGo.layer = charLayer;
                var shadowSr = shadowGo.AddComponent<SpriteRenderer>();
                shadowSr.color = new Color(0f, 0f, 0f, 0.45f);
                shadowSr.sortingLayerName = CityMapSorting.LayerCharacter;
                shadowSr.sortingOrder = CityMapSorting.OrderPlayer - 10;
                if (sprite != null) shadowSr.sprite = sprite;

                var shadow = root.AddComponent<Player2DShadow>();
                shadow.Source = sr;
                shadow.ShadowRenderer = shadowSr;

                var fireGo = new GameObject("FirePoint");
                fireGo.transform.SetParent(root.transform, false);
                fireGo.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                if (charLayer >= 0) fireGo.layer = charLayer;

                var meleeGo = new GameObject("MeleeHitbox");
                meleeGo.transform.SetParent(root.transform, false);
                meleeGo.transform.localPosition = new Vector3(0f, 0.85f, 0f);
                if (charLayer >= 0) meleeGo.layer = charLayer;
                var meleeBox = meleeGo.AddComponent<BoxCollider2D>();
                meleeBox.isTrigger = true;
                meleeBox.enabled = false;
                meleeBox.size = new Vector2(1.4f, 0.9f);

                var meleeSr = meleeGo.AddComponent<SpriteRenderer>();
                meleeSr.color = new Color(1f, 0.3f, 0.1f, 0.25f);
                meleeSr.drawMode = SpriteDrawMode.Sliced;
                meleeSr.size = meleeBox.size;
                meleeSr.sortingLayerName = CityMapSorting.LayerCharacter;
                meleeSr.sortingOrder = CityMapSorting.OrderPlayer + 20;

                var bulletPrefab = CreateOrUpdateBulletPrefab();
                var combat = root.AddComponent<Player2DCombat>();
                combat.Controller = ctrl;
                combat.FirePoint = fireGo.transform;
                combat.MeleeHitbox = meleeBox;
                combat.MeleeVisual = meleeSr;
                combat.BulletPrefab = bulletPrefab;
                combat.Stance = Player2DStance.Gun;

                var nameGo = new GameObject("NameLabel");
                nameGo.transform.SetParent(root.transform, false);
                nameGo.transform.localPosition = new Vector3(0f, 1.15f, 0f);
                nameGo.transform.localScale = new Vector3(0.4f, 0.4f, 0.4f);

                var tmp = nameGo.AddComponent<TextMeshPro>();
                tmp.text = "Player";
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.fontSize = 6f;
                tmp.color = Color.white;
                tmp.sortingOrder = CityMapSorting.OrderPlayer + 10;

                var tmpRenderer = nameGo.GetComponent<MeshRenderer>();
                if (tmpRenderer != null)
                {
                    tmpRenderer.sortingLayerName = CityMapSorting.LayerCharacter;
                    tmpRenderer.sortingOrder = CityMapSorting.OrderPlayer + 10;
                }

                var nameLabel = root.AddComponent<PlayerNameLabel>();
                nameLabel.Label = tmp;
                nameLabel.DisplayName = "Player";
                nameLabel.Offset = nameGo.transform.localPosition;
                nameLabel.FaceCamera = true;

                animator.SetFloat("MoveX", 0f);
                animator.SetFloat("MoveY", -1f);
                animator.SetFloat("Speed", 0f);

                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Selection.activeObject = prefab;
                EditorGUIUtility.PingObject(prefab);

                EditorUtility.DisplayDialog("Player 2D",
                    "已生成玩家预制体：\n" + PrefabPath +
                    "\n\n加载键（Loaded）：" + PrefabLoadKey,
                    "OK");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [MenuItem("Game/Player 2D/Build Animations And Player Prefab")]
        public static void BuildAll()
        {
            Player2DSplitAnimBuilder.BuildAll();
        }

        public const string BulletPrefabPath = "Assets/Game/Resources_moved/Prefabs/Game/Item/Bullet.prefab";
        public const string BulletLoadKey = "Game/Item/Bullet";

        [MenuItem("Game/Player 2D/Setup Combat Prefabs")]
        public static void SetupCombatPrefabs()
        {
            EnsureFolder(PrefabDir);
            var bulletPrefab = CreateOrUpdateBulletPrefab();
            WireCombatOntoPlayerPrefab(bulletPrefab);

            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            EditorGUIUtility.PingObject(Selection.activeObject);
            AssetDatabase.OpenAsset(Selection.activeObject);

            EditorUtility.DisplayDialog("Player 2D Combat",
                "已完成：\n" +
                "1) 子弹预制体：" + BulletPrefabPath + "\n" +
                "2) 玩家子物体 FirePoint / MeleeHitbox\n" +
                "3) Player2DCombat 已挂到玩家预制体\n\n" +
                "右键切换持枪/近战，左键攻击。\n" +
                "在 Prefab 里调 FirePoint、MeleeHitbox 位置即可。",
                "OK");
        }

        static GameObject CreateOrUpdateBulletPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(BulletPrefabPath);
            if (existing != null)
            {
                var root = PrefabUtility.LoadPrefabContents(BulletPrefabPath);
                try
                {
                    EnsureBulletComponents(root);
                    PrefabUtility.SaveAsPrefabAsset(root, BulletPrefabPath);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
                return AssetDatabase.LoadAssetAtPath<GameObject>(BulletPrefabPath);
            }

            var go = new GameObject("Bullet");
            try
            {
                EnsureBulletComponents(go);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.color = Color.white;
                sr.sortingLayerName = CityMapSorting.LayerCharacter;
                sr.sortingOrder = CityMapSorting.OrderPlayer + 10;
                return PrefabUtility.SaveAsPrefabAsset(go, BulletPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        static void EnsureBulletComponents(GameObject go)
        {
            var rb = go.GetComponent<Rigidbody2D>();
            if (rb == null) rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.freezeRotation = true;

            var col = go.GetComponent<CircleCollider2D>();
            if (col == null) col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            if (col.radius < 0.05f) col.radius = 0.35f;

            var bullet = go.GetComponent<Player2DBullet>();
            if (bullet == null) bullet = go.AddComponent<Player2DBullet>();
            bullet.Speed = 22f;
            bullet.Lifetime = 2f;
        }

        static void WireCombatOntoPlayerPrefab(GameObject bulletPrefab)
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            if (root == null)
            {
                Debug.LogError("[Player2D] 找不到玩家预制体：" + PrefabPath);
                return;
            }

            try
            {
                int charLayer = root.layer;

                // FirePoint
                var fireTf = root.transform.Find("FirePoint");
                if (fireTf == null)
                {
                    var fireGo = new GameObject("FirePoint");
                    fireTf = fireGo.transform;
                    fireTf.SetParent(root.transform, false);
                    fireTf.localPosition = new Vector3(0f, 0.45f, 0f);
                    fireGo.layer = charLayer;
                }

                // MeleeHitbox
                var meleeTf = root.transform.Find("MeleeHitbox");
                BoxCollider2D meleeBox;
                if (meleeTf == null)
                {
                    var meleeGo = new GameObject("MeleeHitbox");
                    meleeTf = meleeGo.transform;
                    meleeTf.SetParent(root.transform, false);
                    meleeTf.localPosition = new Vector3(0f, 0.85f, 0f);
                    meleeGo.layer = charLayer;
                    meleeBox = meleeGo.AddComponent<BoxCollider2D>();
                }
                else
                {
                    meleeBox = meleeTf.GetComponent<BoxCollider2D>();
                    if (meleeBox == null) meleeBox = meleeTf.gameObject.AddComponent<BoxCollider2D>();
                }

                meleeBox.isTrigger = true;
                meleeBox.enabled = false;
                meleeBox.size = new Vector2(1.4f, 0.9f);

                var meleeSr = meleeTf.GetComponent<SpriteRenderer>();
                if (meleeSr == null) meleeSr = meleeTf.gameObject.AddComponent<SpriteRenderer>();
                meleeSr.sprite = LoadDefaultPlayerSprite();
                meleeSr.color = new Color(1f, 0.3f, 0.1f, 0.25f);
                meleeSr.drawMode = SpriteDrawMode.Sliced;
                meleeSr.size = meleeBox.size;
                meleeSr.sortingLayerName = CityMapSorting.LayerCharacter;
                meleeSr.sortingOrder = CityMapSorting.OrderPlayer + 20;

                var shotPos = root.transform.Find("ShotPos");
                var shotFirePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Game/Resources_moved/Prefabs/Game/Item/ShotFire.prefab");

                var combat = root.GetComponent<Player2DCombat>();
                if (combat == null) combat = root.AddComponent<Player2DCombat>();
                combat.Controller = root.GetComponent<Player2DController>();
                combat.ShotPos = shotPos;
                combat.FirePoint = fireTf;
                combat.MeleeHitbox = meleeBox;
                combat.MeleeVisual = meleeSr;
                combat.BulletPrefab = bulletPrefab;
                combat.ShotFirePrefab = shotFirePrefab;
                combat.Stance = Player2DStance.Gun;

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static Sprite LoadDefaultPlayerSprite()
        {
            const string DefaultSpritePath = "Assets/Model/Sprites/Normal_Move/Under/Under0000.png";
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(DefaultSpritePath);
            if (sprite != null) return sprite;
            var objs = AssetDatabase.LoadAllAssetsAtPath(DefaultSpritePath);
            for (int i = 0; i < objs.Length; i++)
            {
                if (objs[i] is Sprite s) return s;
            }
            return null;
        }

        [MenuItem("Game/Player 2D/Add Shadow To Player Prefab")]
        public static void AddShadowToPlayerPrefab()
        {
            var prefabRoot = PrefabUtility.LoadPrefabContents(PrefabPath);
            if (prefabRoot == null)
            {
                EditorUtility.DisplayDialog("Player 2D",
                    "找不到预制体：\n" + PrefabPath + "\n请先执行 Create Player Prefab。",
                    "OK");
                return;
            }

            try
            {
                var sourceSr = prefabRoot.GetComponent<SpriteRenderer>();
                var shadowTf = prefabRoot.transform.Find("Shadow");
                GameObject shadowGo;
                SpriteRenderer shadowSr;

                if (shadowTf != null)
                {
                    shadowGo = shadowTf.gameObject;
                    shadowSr = shadowGo.GetComponent<SpriteRenderer>();
                    if (shadowSr == null)
                        shadowSr = shadowGo.AddComponent<SpriteRenderer>();
                }
                else
                {
                    shadowGo = new GameObject("Shadow");
                    Undo.RegisterCreatedObjectUndo(shadowGo, "Add Player Shadow");
                    shadowGo.transform.SetParent(prefabRoot.transform, false);
                    shadowGo.transform.SetAsFirstSibling();
                    shadowGo.transform.localPosition = new Vector3(0.22f, -0.38f, 0f);
                    shadowGo.transform.localRotation = Quaternion.Euler(0f, 0f, -38f);
                    shadowGo.transform.localScale = new Vector3(1.05f, 0.44f, 1f);
                    shadowGo.layer = prefabRoot.layer;
                    shadowSr = shadowGo.AddComponent<SpriteRenderer>();
                }

                shadowSr.color = new Color(0f, 0f, 0f, 0.45f);
                shadowSr.sortingLayerName = CityMapSorting.LayerCharacter;
                shadowSr.sortingOrder = CityMapSorting.OrderPlayer - 10;
                if (sourceSr != null && sourceSr.sprite != null)
                    shadowSr.sprite = sourceSr.sprite;

                var shadow = prefabRoot.GetComponent<Player2DShadow>();
                if (shadow == null)
                    shadow = prefabRoot.AddComponent<Player2DShadow>();
                shadow.Source = sourceSr;
                shadow.ShadowRenderer = shadowSr;
                shadow.ShadowColor = shadowSr.color;

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, PrefabPath);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                Selection.activeObject = asset;
                EditorGUIUtility.PingObject(asset);
                AssetDatabase.OpenAsset(asset);

                EditorUtility.DisplayDialog("Player 2D",
                    "已写入预制体子物体 Shadow。\n\n" +
                    "请在 Prefab 编辑模式里选中 Shadow，调整 Position / Rotation / Scale。\n" +
                    PrefabPath,
                    "OK");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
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
