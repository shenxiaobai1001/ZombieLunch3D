#if UNITY_EDITOR
using Game.Player2D;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.CityMap.Editor
{
    /// <summary>
    /// 把当前场景改成 2D：清理 Shooter/倾斜/旧角色，挂正交相机与 Player2D，配置 CityLotManager。
    /// </summary>
    public static class SetupCityMap2D
    {
        static readonly string[] RemoveExactNames =
        {
            "TopDownCameraController",
            "OcclusionLeanManager",
            "ShooterUI",
            "Impact Controller",
            "Directional Light",
        };

        static readonly string[] RemoveNameContains =
        {
            "DaiFu",
            "WorkMan",
            "Swat",
            "Shooter Character",
            "Shooter Camera",
            "CM ",
            "Cinemachine",
            "FreeLook",
            "StateDriven",
        };

        [MenuItem("Game/City Map/Convert Open Scene To 2D")]
        public static void ConvertOpenSceneTo2D()
        {
            EnsureSortingLayers();

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                EditorUtility.DisplayDialog("City Map 2D", "没有打开的场景。", "OK");
                return;
            }

            // 删除无用对象
            var roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                var go = roots[i];
                if (go == null) continue;
                if (ShouldRemove(go.name))
                    Undo.DestroyObjectImmediate(go);
            }

            // 再扫一遍残留（可能是嵌套或后生成）
            foreach (var t in Object.FindObjectsOfType<Transform>())
            {
                if (t == null || t.parent != null) continue;
                if (ShouldRemove(t.name))
                    Undo.DestroyObjectImmediate(t.gameObject);
            }

            // Main Camera → 正交 + Camera2DFollow
            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                cam = camGo.AddComponent<Camera>();
                cam.tag = "MainCamera";
                Undo.RegisterCreatedObjectUndo(camGo, "Create Main Camera");
            }

            cam.orthographic = true;
            cam.orthographicSize = 18f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.transform.rotation = Quaternion.identity;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.13f, 0.15f);

            // 去掉可能挂着的 CinemachineBrain
            var brain = cam.GetComponent("CinemachineBrain");
            if (brain != null) Undo.DestroyObjectImmediate(brain);

            var follow = cam.GetComponent<Camera2DFollow>();
            if (follow == null) follow = Undo.AddComponent<Camera2DFollow>(cam.gameObject);
            follow.OrthographicSize = 18f;
            follow.CameraZ = -10f;

            // AudioListener
            if (cam.GetComponent<AudioListener>() == null)
                Undo.AddComponent<AudioListener>(cam.gameObject);

            // Player2D
            var existingPlayer = GameObject.FindGameObjectWithTag("Player");
            if (existingPlayer != null && existingPlayer.GetComponent<Player2DController>() == null)
                Undo.DestroyObjectImmediate(existingPlayer);

            existingPlayer = GameObject.FindGameObjectWithTag("Player");
            if (existingPlayer == null)
            {
                var player = Player2DFactory.Create(Vector3.zero, 1.4f);
                Undo.RegisterCreatedObjectUndo(player, "Create Player2D");
                follow.Target = player.transform;
                existingPlayer = player;
            }
            else
            {
                follow.Target = existingPlayer.transform;
            }

            // CityLotManager
            var mgr = Object.FindObjectOfType<CityLotManager>();
            if (mgr == null)
            {
                var go = new GameObject("CityLotManager");
                mgr = Undo.AddComponent<CityLotManager>(go);
            }

            mgr.Player = existingPlayer != null ? existingPlayer.transform : null;
            mgr.PlayMode = CityMapPlayMode.StreamingRandom;
            mgr.UseScaleRefPrefabs = true;
            mgr.LayoutLibrary = AssetDatabase.LoadAssetAtPath<CityLotLayoutLibrary>(
                "Assets/Game/Resources/CityLotLayoutLibrary.asset");
            mgr.BuildingCatalog = AssetDatabase.LoadAssetAtPath<CityBuildingCatalog>(
                "Assets/Game/Resources/CityBuildingCatalog.asset");

            var binder = mgr.GetComponent<ShooterCameraBinder>();
            if (binder != null) Undo.DestroyObjectImmediate(binder);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorUtility.DisplayDialog("City Map 2D",
                "场景已转为 2D：\n- 移除 Shooter/倾斜/旧角色\n- 正交相机 + Camera2DFollow\n- CityLotManager 使用精灵地块\n\n请再执行：\nGame → Player 2D → Build Animations And Player Prefab\n然后保存场景并 Play。",
                "OK");
        }

        [MenuItem("Game/City Map/Ensure 2D Sorting Layers")]
        public static void EnsureSortingLayersMenu()
        {
            EnsureSortingLayers();
            EditorUtility.DisplayDialog("City Map 2D", "Sorting Layers 已就绪：Ground / Road / Corridor / Facility / Building / Character", "OK");
        }

        static bool ShouldRemove(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            for (int i = 0; i < RemoveExactNames.Length; i++)
            {
                if (name == RemoveExactNames[i]) return true;
            }
            for (int i = 0; i < RemoveNameContains.Length; i++)
            {
                if (name.IndexOf(RemoveNameContains[i], System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        public static void EnsureSortingLayers()
        {
            var tagManager = new SerializedObject(
                AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var sortingLayers = tagManager.FindProperty("m_SortingLayers");
            AddSortingLayer(sortingLayers, CityMapSorting.LayerGround);
            AddSortingLayer(sortingLayers, CityMapSorting.LayerRoad);
            AddSortingLayer(sortingLayers, CityMapSorting.LayerCorridor);
            AddSortingLayer(sortingLayers, CityMapSorting.LayerFacility);
            AddSortingLayer(sortingLayers, CityMapSorting.LayerBuilding);
            AddSortingLayer(sortingLayers, CityMapSorting.LayerCharacter);
            tagManager.ApplyModifiedProperties();
        }

        static void AddSortingLayer(SerializedProperty layers, string name)
        {
            for (int i = 0; i < layers.arraySize; i++)
            {
                var sp = layers.GetArrayElementAtIndex(i);
                if (sp.FindPropertyRelative("name").stringValue == name)
                    return;
            }

            layers.InsertArrayElementAtIndex(layers.arraySize);
            var entry = layers.GetArrayElementAtIndex(layers.arraySize - 1);
            entry.FindPropertyRelative("name").stringValue = name;
            entry.FindPropertyRelative("uniqueID").intValue = unchecked((int)(uint)name.GetHashCode());
        }
    }
}
#endif
