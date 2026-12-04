# #18 互为里外 · 小屋大厅整合样板

样板使用 Sandbox_Impossible_06.json 的房间、门和固定物位置。以 ShedHall.blend 为底，保留院子、小屋和大厅的视觉关系。新版大厅移除 #1 隔墙后侧的出口装饰，南门改成 #18 的抬高门槛，增加中空柱、入门台面、院门、矮墙和出口台座。

## FBX 挂载

FBX 使用房间局部坐标。挂到各房间的 Geometry，局部位置与旋转为零，比例为 1。Unity 导入沿用 #1 的米制、坐标轴换算与导入法线，关闭 Generate Colliders。按 UnityHandoff.json 的材质槽名映射三张 sRGB 平铺贴图。UV0 用作材质平铺，需要烘 Unity 光照时生成 Lightmap UV2。

| FBX | 房间 | 内容与旧渲染 |
| --- | --- | --- |
| SM_IO_Courtyard.fbx | Room_Y | 院地与外墙，替换 Floor 和 Fixture_Yard_Wall_* |
| SM_IO_Shed.fbx | Room_Y | 小屋外壳，替换 Fixture_Shed_* |
| SM_IO_ShedFrames.fbx | Room_Y | 小屋两套门框，可选。挂载时替换 Socket_Y_01 至 _04 的门框渲染 |
| SM_IO_Gate.fbx | Room_Y | 院门和两段矮墙，替换 Fixture_Gate_Wall_* 和 Socket_Y_05/06 的门框渲染 |
| SM_IO_Pedestal.fbx | Room_Y | 1.50 米出口台座，替换 Fixture_Pedestal |
| SM_IO_Hall.fbx | Room_HALL | 大厅墙、地面、顶棚、隔墙和普通柱列。南墙由下一件补齐 |
| SM_IO_HallFrames.fbx | Room_HALL | 北门门框，可选。挂载时替换 Socket_HALL_02 的门框渲染 |
| SM_IO_SouthPortal.fbx | Room_HALL | 南侧墙、0.65 米门槛及门框，替换南墙和 Socket_HALL_01 的门框渲染 |
| SM_IO_Dais.fbx | Room_HALL | 0.50 米入口平台，替换 Fixture_Dais_S |
| SM_IO_Pillar.fbx | Room_HALL | 中空柱、柱脚与柱门框，替换 Fixture_Pillar_* 和 Socket_HALL_03/04 的门框渲染 |

新版 Hall 与 SouthPortal 一起挂载。替换时只关旧美术 Renderer，保留已有碰撞、Socket、门牌、门膜、箱子和 EXIT。图里的箱子和出口文字是预览件，FBX 中留出运行时箱体和出口垫的位置。

## 门位与试玩验收

坐标是 Unity XYZ，单位为米，均为房间局部坐标。

| 项目 | 原位 |
| --- | --- |
| PILLAR | Room_HALL (6, 0, -6)，正面向西 |
| GATE | Room_Y (5.5, 0, 6)，正面向东 |
| 大厅南门门槛 | Room_HALL (0, 0.65, -16.125) |
| 大厅南平台 | 顶面 0.50 |
| 出口台座 | Room_Y (8.79, 1.50, 6) 顶面中心 |

柱门正面连院门正面。站在柱门外时朝东看见院墙、冷色铺地和台座，出院门后仍朝东。小屋在西南侧，沿矮墙东侧走到南端再回头能认出小屋。院门另一侧的密封膜由 Unity 绘制。从院门正面看回大厅时，确认能见到暖色柱列和箱子。箱子应从柱门穿到院门，靠到台座前，供玩家垫脚上 1.50 米台座。

预览门膜用 Blender 相机映射合成。整合文件保留了一张固定机位的柱门画面，放在预览集合。Unity 接入后以运行时透视和穿越为准。检查数据在 ClearanceQA.json、MeshQA.json 和 FBXRoundtrip.json。平铺 UV 有意重叠，基础板低于地表，接缝处保留隐藏面。渲染图在 Screenshots/impossible/each_inside_the_other/。
