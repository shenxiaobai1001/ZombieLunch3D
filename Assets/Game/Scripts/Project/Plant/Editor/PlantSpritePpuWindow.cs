using UnityEditor;
using UnityEngine;

namespace Game.Plant.Editor
{
    /// <summary>植物精灵 PPU：射手按坐地 / 站立两大块分别调整。</summary>
    public sealed class PlantSpritePpuWindow : EditorWindow
    {
        const string SpriteRoot = "Assets/Model/Sprites/Plant";
        const string ShootDir = "Assets/Model/Item/Shoot";
        const string ShootIceDir = "Assets/Model/Item/Shoot_ice";

        // 坐地
        float _ppuPeaSit = 75f;
        float _ppuIcePeaSit = 75f;
        // 站立
        float _ppuPeaStand = 75f;
        float _ppuIcePeaStand = 75f;
        // 其它
        float _ppuCherry = 75f;
        float _ppuPapper = 75f;
        float _ppuNut = 75f;
        float _ppuSun = 75f;
        float _ppuSoil = 75f;
        float _ppuShoot = 75f;
        float _ppuShootIce = 75f;

        float _curPeaSit, _curIcePeaSit;
        float _curPeaStand, _curIcePeaStand;
        float _curCherry, _curPapper, _curNut, _curSun, _curSoil;
        float _curShoot, _curShootIce;

        bool _rebuildPrefabs = true;
        bool _loaded;
        Vector2 _scroll;

        public static void Open()
        {
            var win = GetWindow<PlantSpritePpuWindow>(true, "Plant Sprite PPU", true);
            win.minSize = new Vector2(480, 520);
            win.ReloadCurrentPpu();
            win.Show();
        }

        void OnEnable() => ReloadCurrentPpu();

        void ReloadCurrentPpu()
        {
            _curPeaSit = ReadFolderPpu("PeaShooter/Sit", 75f);
            _curIcePeaSit = ReadFolderPpu("IcePeaShooter/Sit", 75f);
            _curPeaStand = ReadFolderPpu("PeaShooter/Stand", 75f);
            _curIcePeaStand = ReadFolderPpu("IcePeaShooter/Stand", 75f);
            _curCherry = ReadFolderPpu("Cherry", 75f);
            _curPapper = ReadFolderPpu("Papper", 75f);
            _curNut = ReadFolderPpu("Nut", 75f);
            _curSun = ReadFolderPpu("SunFlower", 75f);
            _curSoil = ReadFolderPpu("Soil", 75f);
            _curShoot = ReadAbsoluteFolderPpu(ShootDir, 75f);
            _curShootIce = ReadAbsoluteFolderPpu(ShootIceDir, 75f);

            _ppuPeaSit = _curPeaSit;
            _ppuIcePeaSit = _curIcePeaSit;
            _ppuPeaStand = _curPeaStand;
            _ppuIcePeaStand = _curIcePeaStand;
            _ppuCherry = _curCherry;
            _ppuPapper = _curPapper;
            _ppuNut = _curNut;
            _ppuSun = _curSun;
            _ppuSoil = _curSoil;
            _ppuShoot = _curShoot;
            _ppuShootIce = _curShootIce;
            _loaded = true;
        }

        static float ReadFolderPpu(string relativeFolder, float fallback)
        {
            return ReadAbsoluteFolderPpu($"{SpriteRoot}/{relativeFolder}", fallback);
        }

        static float ReadAbsoluteFolderPpu(string root, float fallback)
        {
            if (!AssetDatabase.IsValidFolder(root)) return fallback;

            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { root });
            for (int i = 0; i < guids.Length; i++)
            {
                var path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                if (importer.textureType != TextureImporterType.Sprite) continue;
                return importer.spritePixelsPerUnit;
            }
            return fallback;
        }

        void DrawTypeRow(string label, float current, ref float edit)
        {
            EditorGUILayout.BeginHorizontal();
            edit = Mathf.Max(1f, EditorGUILayout.FloatField($"{label}（当前 {current:0.##}）", edit));
            if (GUILayout.Button("复位", GUILayout.Width(44)))
                edit = current;
            EditorGUILayout.EndHorizontal();
        }

        void OnGUI()
        {
            if (!_loaded) ReloadCurrentPpu();

            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("植物 / 子弹精灵尺寸（Pixels Per Unit）", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "射手按「坐地 / 站立」两大块分别调尺寸。数值越大，世界中显示越小。\n" +
                "子弹还可在 PlantManager 的 BulletVisualScale 再放大。",
                MessageType.Info);

            if (GUILayout.Button("重新读取当前大小", GUILayout.Height(24)))
                ReloadCurrentPpu();

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("—— 坐地姿态 ——", EditorStyles.boldLabel);
            DrawTypeRow("豌豆射手 Sit", _curPeaSit, ref _ppuPeaSit);
            DrawTypeRow("寒冰射手 Sit", _curIcePeaSit, ref _ppuIcePeaSit);

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("—— 站立姿态 ——", EditorStyles.boldLabel);
            DrawTypeRow("豌豆射手 Stand", _curPeaStand, ref _ppuPeaStand);
            DrawTypeRow("寒冰射手 Stand", _curIcePeaStand, ref _ppuIcePeaStand);

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("—— 其它植物 ——", EditorStyles.boldLabel);
            DrawTypeRow("Cherry", _curCherry, ref _ppuCherry);
            DrawTypeRow("Papper", _curPapper, ref _ppuPapper);
            DrawTypeRow("Nut", _curNut, ref _ppuNut);
            DrawTypeRow("SunFlower", _curSun, ref _ppuSun);
            DrawTypeRow("Soil", _curSoil, ref _ppuSoil);

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("—— 子弹（与射手配套）——", EditorStyles.boldLabel);
            DrawTypeRow("Shoot 豌豆弹", _curShoot, ref _ppuShoot);
            DrawTypeRow("Shoot_ice 寒冰弹", _curShootIce, ref _ppuShootIce);

            EditorGUILayout.Space(8);
            _rebuildPrefabs = EditorGUILayout.Toggle("完成后重建预制体动画", _rebuildPrefabs);

            EditorGUILayout.Space(8);
            if (GUILayout.Button("应用到各类型目录", GUILayout.Height(32)))
            {
                int n = 0;
                int skipped = 0;
                n += ApplyIfChanged(ref skipped, _ppuPeaSit, _curPeaSit, "PeaShooter/Sit");
                n += ApplyIfChanged(ref skipped, _ppuIcePeaSit, _curIcePeaSit, "IcePeaShooter/Sit");
                n += ApplyIfChanged(ref skipped, _ppuPeaStand, _curPeaStand, "PeaShooter/Stand");
                n += ApplyIfChanged(ref skipped, _ppuIcePeaStand, _curIcePeaStand, "IcePeaShooter/Stand");
                n += ApplyIfChanged(ref skipped, _ppuCherry, _curCherry, "Cherry");
                n += ApplyIfChanged(ref skipped, _ppuPapper, _curPapper, "Papper");
                n += ApplyIfChanged(ref skipped, _ppuNut, _curNut, "Nut");
                n += ApplyIfChanged(ref skipped, _ppuSun, _curSun, "SunFlower");
                n += ApplyIfChanged(ref skipped, _ppuSoil, _curSoil, "Soil");
                n += ApplyIfChanged(ref skipped, _ppuShoot, _curShoot, ShootDir);
                n += ApplyIfChanged(ref skipped, _ppuShootIce, _curShootIce, ShootIceDir);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                ReloadCurrentPpu();

                if (n == 0 && skipped > 0 && !_rebuildPrefabs)
                {
                    EditorUtility.DisplayDialog("Plant PPU",
                        $"全部与当前大小一致，已跳过（{skipped} 类）。",
                        "OK");
                    EditorGUILayout.EndScrollView();
                    return;
                }

                if (_rebuildPrefabs)
                {
                    PlantPrefabBuilder.BuildAll();
                }
                else
                {
                    EditorUtility.DisplayDialog("Plant PPU",
                        $"贴图变更 {n} 个，跳过未改类 {skipped}。\n请再执行 Build Prefabs & Anim。",
                        "OK");
                }
            }

            EditorGUILayout.EndScrollView();
        }

        static int ApplyIfChanged(ref int skipped, float edit, float current, string folder)
        {
            if (Mathf.Abs(edit - current) <= 0.01f)
            {
                skipped++;
                return 0;
            }
            return PlantPrefabBuilder.EnsureTexturesAsSprites(edit, folder);
        }
    }
}
