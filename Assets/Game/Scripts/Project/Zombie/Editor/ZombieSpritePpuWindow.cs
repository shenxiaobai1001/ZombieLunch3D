using UnityEditor;
using UnityEngine;

namespace Game.Zombie.Editor
{
    /// <summary>按僵尸类型分别设置精灵 Pixels Per Unit，打开时读取当前值方便对比修改。</summary>
    public sealed class ZombieSpritePpuWindow : EditorWindow
    {
        const string SpriteRoot = "Assets/Model/Sprites/Zombie";

        float _ppuNormal = 75f;
        float _ppuAllstar = 75f;
        float _ppuBall = 75f;
        float _ppuGiant = 55f;
        float _ppuIcecar = 60f;
        float _ppuBoss = 45f;

        float _curNormal;
        float _curAllstar;
        float _curBall;
        float _curGiant;
        float _curIcecar;
        float _curBoss;

        bool _rebuildPrefabs = true;
        bool _loaded;

        public static void Open()
        {
            var win = GetWindow<ZombieSpritePpuWindow>(true, "Zombie Sprite PPU", true);
            win.minSize = new Vector2(460, 360);
            win.ReloadCurrentPpu();
            win.Show();
        }

        void OnEnable()
        {
            ReloadCurrentPpu();
        }

        void ReloadCurrentPpu()
        {
            _curNormal = ReadFolderPpu("NormalZmobie", 75f);
            _curAllstar = ReadFolderPpu("AllstarOutPut", 75f);
            _curBall = ReadFolderPpu("Ballzombie", 75f);
            _curGiant = ReadFolderPpu("Giant", 55f);
            _curIcecar = ReadFolderPpu("Icecar", 60f);
            _curBoss = ReadFolderPpu("Boss", 45f);

            // 编辑值默认填成当前值，方便在现有基础上微调
            _ppuNormal = _curNormal;
            _ppuAllstar = _curAllstar;
            _ppuBall = _curBall;
            _ppuGiant = _curGiant;
            _ppuIcecar = _curIcecar;
            _ppuBoss = _curBoss;
            _loaded = true;
        }

        static float ReadFolderPpu(string relativeFolder, float fallback)
        {
            string root = $"{SpriteRoot}/{relativeFolder}";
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

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("各类型僵尸精灵尺寸（Pixels Per Unit）", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "打开时已读取各目录当前 PPU。数值越大，世界中显示越小。\n" +
                "「复位」可恢复为当前磁盘值。",
                MessageType.Info);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("重新读取当前大小", GUILayout.Height(24)))
                ReloadCurrentPpu();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6);
            DrawTypeRow("Normal", _curNormal, ref _ppuNormal);
            DrawTypeRow("Allstar", _curAllstar, ref _ppuAllstar);
            DrawTypeRow("Ball", _curBall, ref _ppuBall);
            DrawTypeRow("Giant", _curGiant, ref _ppuGiant);
            DrawTypeRow("Icecar", _curIcecar, ref _ppuIcecar);
            DrawTypeRow("Boss", _curBoss, ref _ppuBoss);

            _rebuildPrefabs = EditorGUILayout.Toggle("完成后重建预制体动画", _rebuildPrefabs);

            EditorGUILayout.Space(8);
            if (GUILayout.Button("应用到各类型目录", GUILayout.Height(32)))
            {
                int n = 0;
                int skipped = 0;
                n += ApplyIfChanged(ref skipped, _ppuNormal, _curNormal, "NormalZmobie");
                n += ApplyIfChanged(ref skipped, _ppuAllstar, _curAllstar, "AllstarOutPut");
                n += ApplyIfChanged(ref skipped, _ppuBall, _curBall, "Ballzombie");
                n += ApplyIfChanged(ref skipped, _ppuGiant, _curGiant, "Giant");
                n += ApplyIfChanged(ref skipped, _ppuIcecar, _curIcecar, "Icecar");
                n += ApplyIfChanged(ref skipped, _ppuBoss, _curBoss, "Boss");

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                ReloadCurrentPpu();

                if (n == 0 && skipped > 0 && !_rebuildPrefabs)
                {
                    EditorUtility.DisplayDialog("Zombie PPU",
                        $"全部与当前大小一致，已跳过（{skipped} 类）。",
                        "OK");
                    return;
                }

                if (_rebuildPrefabs)
                {
                    ZombiePrefabBuilder.BuildAll();
                }
                else
                {
                    EditorUtility.DisplayDialog("Zombie PPU",
                        $"贴图变更 {n} 个，跳过未改类 {skipped}。\n" +
                        $"Normal={_ppuNormal}, Allstar={_ppuAllstar}, Ball={_ppuBall}, Giant={_ppuGiant}, Icecar={_ppuIcecar}, Boss={_ppuBoss}\n" +
                        "请再执行 Build Prefabs & Anim。",
                        "OK");
                }
            }
        }

        static int ApplyIfChanged(ref int skipped, float edit, float current, string folder)
        {
            if (Mathf.Abs(edit - current) <= 0.01f)
            {
                skipped++;
                return 0;
            }
            return ZombiePrefabBuilder.EnsureZombieTexturesAsSprites(edit, folder);
        }
    }
}
