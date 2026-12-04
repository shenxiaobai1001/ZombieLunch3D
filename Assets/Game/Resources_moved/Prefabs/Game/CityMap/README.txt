City Map 2D
===========

路径：Assets/Game/Resources_moved/Prefabs/Game/CityMap/

目录
----
Lots/          地块纯色垫
Roads/         马路 / 走廊纯色垫
Buildings/     建筑
  Building_B*.prefab   ← 纯色占位（自动生成，可忽略）
  B1x1/ B2x1/ B1x2/ B2x2/ B3x1/ B1x3/   ← 把你的建筑预制体放这里！
Facilities/    开放设施（停车场、广场等）
ScaleRefs/     尺寸对照色块
GeneratedMaps/ 生成好的整图预制体
Textures/      纯色贴图

正确用法（换美术建筑）
--------------------
1. 把做好的建筑 .prefab 按占地放进对应尺寸夹：
     Buildings/B1x1  Buildings/B2x1  Buildings/B1x2
     Buildings/B2x2  Buildings/B3x1  Buildings/B1x3
   （根上最好有 CityBuildingVariant；没有的话刷新 Catalog 时会自动补）

2. Unity 菜单：
     Game → City Map → Refresh Catalog From Building Folders
   会扫描上述文件夹，写入 Assets/Game/Resources/CityBuildingCatalog.asset

3. 打开地图生成器：
     Game → City Map → Square Map Generator
   - 「2. 在当前场景生成地图」
   - 「3. 存为预制体」
   - 「把预览地图赋给场景里 CityLotManager (FixedWrap)」

4. CityLotManager：
     PlayMode = FixedWrapMap
     FixedMapPrefab = 刚存的 GeneratedMaps/xxx.prefab

为什么之前还是纯色？
--------------------
旧填充逻辑强制用 ScaleRef 纯色块，忽略 Catalog 预制体；现已改为：
  Catalog 有预制体 → 实例化你的建筑
  没有 → 才回退纯色占位

另外请确认本机 Buildings/B1x1 等夹里真有 .prefab（从另一台电脑拷过来后要让 Unity 重新导入）。

环绕接缝
--------
方图只铺东/北马路，西/南边不铺路，左右上下对接时不会双倍路宽。

其它菜单
--------
Game → City Map → Generate Color Tile Prefabs   （只生成纯色 Lots/Roads/占位）
Game → City Map → Generate 2D Placeholder Prefabs（会生成纯色建筑库并覆盖 Catalog，慎用）
Game → City Map → Ensure 2D Sorting Layers
