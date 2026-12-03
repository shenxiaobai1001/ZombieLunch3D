using UnityEditor;
using UnityEngine;

namespace Game.Car.Editor
{
    /// <summary>车辆精灵 PPU：一键统一修改 Assets/Model/Sprites/Car 全部序列帧大小。</summary>
    public sealed class CarSpritePpuWindow : EditorWindow
    {
        float _ppu = 75f;
        float _current = 75f;
        bool _rebuildPrefab = true;
        bool _loaded;
        int _textureCount;

        public static void Open()
        {
            var win = GetWindow<CarSpritePpuWindow>(true, "Car Sprite PPU", true);
            win.minSize = new Vector2(420, 220);
            win.Reload();
            win.Show();
        }

        void OnEnable() => Reload();

        void Reload()
        {
            _current = CarPrefabBuilder.ReadCurrentPpu(75f);
            _ppu = _current;
            _textureCount = CountTextures();
            _loaded = true;
        }

        static int CountTextures()
        {
            if (!AssetDatabase.IsValidFolder(CarPrefabBuilder.SpriteRoot)) return 0;
            return AssetDatabase.FindAssets("t:Texture2D", new[] { CarPrefabBuilder.SpriteRoot }).Length;
        }

        void OnGUI()
        {
            if (!_loaded) Reload();

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("车辆精灵尺寸（Pixels Per Unit）", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "统一修改 Assets/Model/Sprites/Car 下全部朝向序列帧。\n" +
                "数值越大，世界中显示越小（与植物 PPU 工具相同）。",
                MessageType.Info);

            EditorGUILayout.LabelField($"贴图数量：{_textureCount}", EditorStyles.miniLabel);
            EditorGUILayout.LabelField($"当前 PPU：{_current:0.##}", EditorStyles.miniLabel);

            EditorGUILayout.Space(6);
            EditorGUILayout.BeginHorizontal();
            _ppu = Mathf.Max(1f, EditorGUILayout.FloatField("目标 PPU", _ppu));
            if (GUILayout.Button("复位", GUILayout.Width(48)))
                _ppu = _current;
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("50", GUILayout.Height(22))) _ppu = 50f;
            if (GUILayout.Button("75", GUILayout.Height(22))) _ppu = 75f;
            if (GUILayout.Button("100", GUILayout.Height(22))) _ppu = 100f;
            if (GUILayout.Button("150", GUILayout.Height(22))) _ppu = 150f;
            if (GUILayout.Button("200", GUILayout.Height(22))) _ppu = 200f;
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6);
            _rebuildPrefab = EditorGUILayout.Toggle("完成后重建车辆预制体", _rebuildPrefab);

            EditorGUILayout.Space(10);
            if (GUILayout.Button("重新读取当前大小", GUILayout.Height(24)))
                Reload();

            EditorGUILayout.Space(4);
            using (new EditorGUI.DisabledScope(_textureCount <= 0))
            {
                if (GUILayout.Button("一键应用到全部车辆精灵", GUILayout.Height(34)))
                    Apply();
            }
        }

        void Apply()
        {
            float target = Mathf.Max(1f, _ppu);
            if (Mathf.Abs(target - _current) <= 0.01f && !_rebuildPrefab)
            {
                EditorUtility.DisplayDialog("Car PPU",
                    $"已是 {_current:0.##}，无需修改。",
                    "OK");
                return;
            }

            int changed = CarPrefabBuilder.ApplyPpu(target);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Reload();

            if (_rebuildPrefab)
            {
                CarPrefabBuilder.BuildAll(showDialog: false);
                EditorUtility.DisplayDialog("Car PPU",
                    $"已将全部车辆精灵设为 PPU {target:0.##}（改动 {changed} 张）。\n车辆预制体已重建。",
                    "OK");
            }
            else
            {
                EditorUtility.DisplayDialog("Car PPU",
                    $"已将全部车辆精灵设为 PPU {target:0.##}（改动 {changed} 张）。\n可再执行 Game → Car → Build Car Prefab。",
                    "OK");
            }
        }
    }
}
