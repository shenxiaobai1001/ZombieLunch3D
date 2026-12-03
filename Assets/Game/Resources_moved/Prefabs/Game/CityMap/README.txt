City Map 2D（ScaleRefs 运行时地图）
================================

输出目录：
Assets/Game/Resources_moved/Prefabs/Game/CityMap/

比例尺：Unit=25｜Road=12｜Corridor=3
运行时：CityLotManager 实例化 ScaleRefs 作为地块/马路/建筑。

子目录
------
ScaleRefs/   比例参考（=当前地图视觉源）
  Lots/      Ref_LotPad_1x1…2x2、3x1、1x3
  Buildings/ Ref_Building_B1x1…B2x2、B3x1、B1x3
  Roads/     横/竖路、路口、走廊
Buildings/   Catalog 变体（颜色/权重；填充时套 ScaleRefs 尺寸）
Facilities/  开放设施

使用步骤
--------
1. Game → City Map → Generate Scale Reference Prefabs（可选重建）
2. Game → City Map → Generate 2D Placeholder Prefabs（刷新 Catalog）
3. 场景需有 CityLotManager（UseScaleRefPrefabs=true）后 Play

新增地块：Lot3x1(99x25)、Lot1x3(25x99)
新增建筑：B3x1(72x22)、B1x3(22x72)
