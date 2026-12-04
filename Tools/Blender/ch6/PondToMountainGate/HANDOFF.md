# 第六章雪宿 · 庭池到山门

样板按《Act3_Dawn》定稿放置。当前分支以 `Sandbox_SnowInn_Water_01.json` 提供低窗、甲板、A / B 池和浮台的几何。以第三幕方案放置庭池和平台，墙门保留第一、三幕列出的洞口，进水挡板采用第三幕的 1.50 × 2.20 × 0.20 米。

## FBX 挂载

沿用第五、六章编译资产的 FBX 轴向和单位。Blender X、Y、Z 对应 Unity X、Z、Y。导入按米，导入法线，关闭 Generate Colliders。静态 FBX 挂到下列房间的 `Geometry`，局部位置设为零，Y 轴旋转设为 180°，比例设为 1。浮台跟随现有运动节点。

| FBX | 节点 | 内容 |
| --- | --- | --- |
| `SM_PG_PondBasin.fbx` | `Room_POND` | 石池、木甲板、平台底座、池沿和池底舱口装饰 |
| `SM_PG_PondWalls.fbx` | `Room_POND` | 围墙、低窗、窗洞内侧及外侧的石墙回折 |
| `SM_PG_PondGallery.fbx` | `Room_POND` | 回廊屋檐、行灯、进水口挡板 |
| `SM_PG_Ledge.fbx` | `Room_LEDGE` | 山门后平台、挡住直视的石墙、侧岩和积雪 |
| `SM_PG_MountainGate.fbx` | `Room_LEDGE` | 红框木山门、积雪和背匾，门洞留空 |
| `SM_PG_FloatB.fbx`（可选） | `Float_B` | 浮台的静态美术皮肤，原点在浮台底部中心。放在既有浮台节点下，跟随水位升降 |

| 校对项 | Unity 坐标为 XYZ，单位米 |
| --- | --- |
| 庭池根节点 | 世界 `(0, 0, 40)`，房间 16 × 6 × 14 |
| 山门平台根节点 | 世界 `(-13.5, 1.6, 40.5)`，房间 6 × 4 × 8 |
| 低窗 | 庭池局部门槛 `(-8.125, 0.85, 0.5)`，净宽 3.00、净高 0.50 |
| A 池满水 | 庭池局部水面中心 `(-5.5, 0.80, 0.5)`，X/Z 尺寸 5 × 7 |
| 山门背面 | 平台局部门槛 `(3.125, 0, 0)`，2.20 × 2.20 净开口 |
| 约定观察点 | 玩家视点世界 `(-2.5, 2.55, 40.5)`，和沙盒 Lookout 同一局部站位 |

纹理目录是三张 sRGB 平铺贴图。按 `UnityHandoff.json` 的 `materialRecipes` 把 Base Map 和色值绑定到 URP Lit 材质。UV0 用于平铺。需要烘焙 Unity 光照时生成 Lightmap UV2。

## 实机验证

保留水位、进水口、浮台、舱口和门膜。阀轮和进水口把手可沿用 Water_01 的 ArtParts 绑定。实时水面由 `SnowInnWaterPresenter` 绘制。Blender 中的水和门膜在 Preview 集合。预览倒影由 Cycles 光线追踪生成。低窗只露出山门下部的木板和红色门柱，完整屋檐和背匾在门后平台单独查看。

当前 Unity 生成器的 `Exterior` 分支有两个要核对的地方。它不会为 `windows[]` 调用 `AddWindow`，所以庭池低窗需要确实生成带 `WindowGlass` 标记的窗体供发现射线识别。它还会在墙门外创建 `Gatehouse_*` 抵靠体。若按当前默认逻辑生成 `Gatehouse_Socket_LEDGE_01`，它会横过低窗到山门的反射光路。接入时沿用 Water_01 核验过的门、窗和碰撞配置，或把这个挡体移出光路。只隐藏它的 Renderer 仍会挡住发现射线。

同一个观察点先看低窗，再看 A 池。确认窗里是石墙，平静水面能认出红色门柱并触发倒影发现，进水时倒影不可读，放空后直接站在池底也看不见山门。低窗和相邻西门的斜视路线一并复测。

预览图放在 `Screenshots/ch6_art/pond_to_mountain_gate/`。网格与回读结果在 `MeshQA.json`、`OpticsQA.json`、`FBXRoundtrip.json`。平铺 UV 有意重叠，建筑与饰面保留隐藏接合面，基础低于行走表面。
