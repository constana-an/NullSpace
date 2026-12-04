# 小屋大厅 Blender 样板

关卡源是 `Assets/_Project/Data/Levels/Sandbox_Impossible_01.json`。`ShedHall.blend` 按关卡位置组装，院子和小屋共用 `Room_Y` 原点，大厅在 `Room_HALL` 原点（Unity 世界坐标 `38, 0, 0`）。单位是米。Blender 的 X、Y、Z 分别对应 Unity 的 X、Z、Y，导出沿用第五、六章的 FBX 轴向设置。

## 分件挂载

FBX 都用房间局部坐标。挂到对应房间的 `Geometry`，局部位置和欧拉角都设为 `(0, 0, 0)`，比例为 1。大厅的 38 米偏移已由 Unity 房间根节点提供。

| FBX | 挂载房间 | 替换的旧渲染 |
| --- | --- | --- |
| `SM_SH_Courtyard.fbx` | `Room_Y` | `Floor`、`Fixture_Yard_Wall_*` |
| `SM_SH_Shed.fbx` | `Room_Y` | `Fixture_Shed_*` |
| `SM_SH_Hall.fbx` | `Room_HALL` | `Floor`、`Ceiling`、`Wall_*`、`Fixture_Hall_Barrier`、`Fixture_Hall_Col_*` |
| `SM_SH_ShedFrames.fbx`（可选） | `Room_Y` | 四个 `Socket_Y_01` 至 `Socket_Y_04` 的 `DoorFrame_<socket>_*` 渲染器 |
| `SM_SH_HallFrames.fbx`（可选） | `Room_HALL` | `Socket_HALL_01/02` 的 `DoorFrame_<socket>_*` 渲染器 |

先挂前三件，沿用游戏门框。要换成渲染图里的海军蓝门框，再挂对应的可选 FBX。旧结构只关表里的 Renderer，保留原有碰撞、门框状态、Socket、透视膜、门牌和 EXIT 触发区。四个门的门槛维持齐平。导入设置沿用第五、六章的房间 FBX，保持单位换算、导入法线，关闭 Generate Colliders。若烘 Unity 光照，给分件生成 Lightmap UV，UV0 用来平铺材质。

| 门洞 | 房间局部门槛中心（Unity XYZ，米） | 净宽 × 净高 |
| --- | --- | --- |
| `SHED_S` | `(0, 0, -1.700)` | 2.20 × 2.20 米 |
| `SHED_N` | `(0, 0, +1.700)` | 2.20 × 2.20 米 |
| `Socket_HALL_01` | `(0, 0, -16.125)` | 2.20 × 2.20 米 |
| `Socket_HALL_02` | `(0, 0, +16.125)` | 2.20 × 2.20 米 |

## 材质和复核

按 `UnityHandoff.json` 的 `materialRecipes` 用 URP Lit 重建材质。将 `Textures/` 的三张 PNG 按 sRGB 导入，保留 Repeat。带 Base Map 的材质用 JSON 里的颜色乘贴图。通过材质槽名绑定这些材质。现有 `ArtParts.MaterialFor` 走颜色映射，若接入时需要这套纹理，参照已编译房间的材质绑定方式保留 Base Map。灯管使用发光材质，实际照明在 Unity 配置。预览用偏冷的天光照院子，大厅的暖光沿顶棚灯带布置。

`Screenshots/impossible/shed_hall/` 里的门内画面和 EXIT 地标是 Blender 预览用的合成。实机先看正门前的高柱和顶棚，再进大厅看到隔墙，最后绕小屋从后门进到 EXIT 一侧。回头检查能否一眼认出刚才的院子。前门连大厅南门，后门连大厅北门，两套连接已录在 JSON。

`MeshQA.json` 含 Blender 网格检查。平铺 UV 有意重叠，墙、地板、门框之间有隐藏接合面。基础板延伸至地表以下 0.20 米（院子）和 0.25 米（大厅）。`FBXRoundtrip.json` 记录重新导入 Blender 后的对象数、三角面数和边界尺寸误差。
