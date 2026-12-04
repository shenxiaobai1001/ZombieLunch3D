City Map 2D
===========

路径：Assets/Game/Resources_moved/Prefabs/Game/CityMap/

目录（直接替换预制体即可换皮）
--------------------------------
Lots/
  Lot_1x1.prefab … Lot_1x3.prefab     ← 地块垫，生成器会直接实例化
Roads/
  Road_H.prefab / Road_V.prefab / Road_X.prefab
  Corridor.prefab                     ← 走廊；也可再放 Corridor_A、CorridorWood…
                                        凡文件名含 “Corridor” 的都会进随机池
Buildings/
  B1x1/ B2x1/ B1x2/ B2x2/ B3x1/ B1x3/ ← 建筑美术放这里
Facilities/                           ← 开放设施
GeneratedMaps/                        ← 生成好的整图预制体输出目录
ScaleRefs/                            ← 尺寸对照，可忽略

生成地图
--------
1. （可选）替换 Lots / Roads 预制体内容
2. 建筑：放进 Buildings/B* 后执行
     Game → City Map → Refresh Catalog From Building Folders
3. Game → City Map → Square Map Generator
   - 设边长 →「在当前场景生成地图」
   -「存为预制体」→ 写入 GeneratedMaps/

生成好的地图怎么用
------------------
方式 A（推荐）
  生成器窗口点「把预览地图赋给场景里 CityLotManager (FixedWrap)」

方式 B（手动）
  1. 打开主场景，选中 CityLotManager
  2. PlayMode = FixedWrapMap
  3. FixedMapPrefab = GeneratedMaps 里刚存的预制体
  4. Enable City Generation = 勾选
  5. Play：会实例化整图，并由 CityMapWrapDriver 在边界环绕

注意
----
- 生成时不会再覆盖你改过的 Lots/Roads（「确保纯色图块」按钮才会重写占位）
- 纯白占位图块仍可被工具染色/改尺寸；换成带美术精灵的预制体后会原样使用
- StreamingRandom 模式仍是随玩家流式铺地，正式玩法用 FixedWrapMap
