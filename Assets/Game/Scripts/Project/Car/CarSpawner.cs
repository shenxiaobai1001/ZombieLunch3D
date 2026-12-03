using UnityEngine;

namespace Game.Car
{
    /// <summary>在玩家附近道路生成车辆。</summary>
    public static class CarSpawner
    {
        public const string PrefabLoadKey = "Game/Car/Car";
        public const string PrefabAssetPath = "Assets/Game/Resources_moved/Prefabs/Game/Car/Car.prefab";

        public static CarVehicle SpawnNear(Vector3 playerPos, float offsetAlongRoad = 5.5f)
        {
            // 玩家默认落在地块东侧竖向马路：车放在同条马路偏南一点
            var pos = playerPos + new Vector3(0f, -offsetAlongRoad, 0f);
            return SpawnAt(pos);
        }

        public static CarVehicle SpawnAt(Vector3 worldPos)
        {
            var prefab = LoadPrefab();
            GameObject go;
            if (prefab != null)
            {
                go = Object.Instantiate(prefab);
                go.name = "Car";
            }
            else
            {
                Debug.LogWarning("[Car] 未找到车辆预制体，使用运行时占位。请执行 Game → Car → Build Car Prefab");
                go = CreateRuntimeStub();
            }

            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            var car = go.GetComponent<CarVehicle>();
            if (car == null)
                car = go.AddComponent<CarVehicle>();
            car.SetAngleIndex(0);
            return car;
        }

        static GameObject LoadPrefab()
        {
#if UNITY_EDITOR
            var editorPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PrefabAssetPath);
            if (editorPrefab != null)
                return editorPrefab;
#endif
            try
            {
                return Loaded.Load<GameObject>(PrefabLoadKey);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Car] Loaded.Load 失败：" + e.Message);
                return null;
            }
        }

        static GameObject CreateRuntimeStub()
        {
            var go = new GameObject("Car");
            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            var sr = visual.AddComponent<SpriteRenderer>();
            var car = go.AddComponent<CarVehicle>();
            car.Renderer = sr;
            car.VisualRoot = visual.transform;
            CarSpriteLoader.TryFillClips(car);
            return go;
        }
    }
}
