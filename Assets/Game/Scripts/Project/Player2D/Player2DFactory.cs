using UnityEngine;

namespace Game.Player2D
{
    /// <summary>
    /// 加载玩家预制体。正式路径：Resources_moved/Prefabs/Game/Player/Player2D
    /// （对应 Loaded.Load&lt;GameObject&gt;("Game/Player/Player2D")）
    /// </summary>
    public static class Player2DFactory
    {
        public const string PrefabLoadKey = "Game/Player/Player2D";
        public const string PrefabAssetPath = "Assets/Game/Resources_moved/Prefabs/Game/Player/Player2D.prefab";

        public static GameObject Create(Vector3 position, float unusedScale = 1f)
        {
            var prefab = LoadPrefab();
            if (prefab == null)
            {
                Debug.LogError(
                    "[Player2D] 未找到预制体：" + PrefabAssetPath +
                    "\n请执行：Game → Player 2D → Build Animations And Player Prefab");
                return CreateMinimalFallback(position);
            }

            var go = Object.Instantiate(prefab);
            go.name = "Player2D";
            go.transform.position = position;
            if (!go.CompareTag("Player"))
                go.tag = "Player";

            // 关掉根下多余 Body/Leg；真正角色在 PlayerSprite
            var spriteRoot = go.transform.Find("PlayerSprite");
            if (spriteRoot != null)
                spriteRoot.gameObject.SetActive(true);
            for (int i = 0; i < go.transform.childCount; i++)
            {
                var c = go.transform.GetChild(i);
                if (c.name == "Body" || c.name == "Leg")
                    c.gameObject.SetActive(false);
            }

            var ctrl = go.GetComponent<Player2DController>();
            if (ctrl != null)
            {
                if (ctrl.BodyAnimator == null && spriteRoot != null)
                {
                    var body = spriteRoot.Find("Body");
                    if (body != null) ctrl.BodyAnimator = body.GetComponent<Animator>();
                }
                if (ctrl.LegAnimator == null && spriteRoot != null)
                {
                    var leg = spriteRoot.Find("Leg");
                    if (leg != null) ctrl.LegAnimator = leg.GetComponent<Animator>();
                }
                if (ctrl.Animator == null)
                    ctrl.Animator = ctrl.BodyAnimator;
            }

            var vehicle = go.GetComponent<Player2DVehicle>();
            if (vehicle == null)
                vehicle = go.AddComponent<Player2DVehicle>();
            vehicle.EnsureCarPos();

            return go;
        }

        static GameObject LoadPrefab()
        {
#if UNITY_EDITOR
            var editorPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PrefabAssetPath);
            if (editorPrefab != null)
                return editorPrefab;
#endif
            // 运行时走 Yoo / Loaded（Resources_moved）
            try
            {
                return Loaded.Load<GameObject>(PrefabLoadKey);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Player2D] Loaded.Load 失败：" + e.Message);
                return null;
            }
        }

        static GameObject CreateMinimalFallback(Vector3 position)
        {
            var go = new GameObject("Player2D_Fallback");
            go.transform.position = position;
            go.tag = "Player";
            var sr = go.AddComponent<SpriteRenderer>();
            sr.color = Color.magenta;
            go.AddComponent<CircleCollider2D>().radius = 0.3f;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            go.AddComponent<Player2DController>();
            return go;
        }
    }
}
