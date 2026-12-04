City Map 2D
===========

路径：Assets/Game/Resources_moved/Prefabs/Game/CityMap/

图块（纯色精灵，开发占位）
--------------------------
Lots/        Lot_1x1 … Lot_1x3
Buildings/   Building_B1x1 … Building_B1x3
Roads/       Road_H / Road_V / Road_X / Corridor
Textures/    Tile_White.png
ScaleRefs/   同上尺寸对照（带 SizeLabel）

菜单
----
Game → City Map → Generate Color Tile Prefabs
Game → City Map → Square Map Generator
  1) 确保纯色图块
  2) 空场景生成可调边长（如 1000）随机方图（可环绕）
  3) 存为预制体 → GeneratedMaps/
  4) 赋给 CityLotManager（FixedWrapMap）

环绕接缝
--------
方图只铺东/北马路，西/南边不铺路，左右上下对接时不会双倍路宽。

CityLotManager 模式
-------------------
PlayMode = StreamingRandom  → 开发：随玩家流式随机（默认）
PlayMode = FixedWrapMap     → 正式：固定预制体 + 边界挪图环绕

说明
----
旧 3D 复杂建筑（如 1Build1x2）已删除；若 Hierarchy 仍见残留，
清掉场景里的 Missing Prefab / 重开 Unity。123Guan 里的 SM_* 是别的关卡道具，不是 CityMap。
