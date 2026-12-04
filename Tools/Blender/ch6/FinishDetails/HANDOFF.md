# 第六章雪宿 · 山门验收和细节分件

## 山门与孤门

Unity Play Mode 验收使用三幕草案里的房间和门位。三个已交付的 FBX 包在 Unity 中需要绕本地 Y 轴转 180°。零旋转会同时翻转 X、Z，导致开场山门、庭池低窗和雪院孤门偏离各自的门位。

- 开场正面和结尾平台都能看到同款山纹匾、横梁和雪檐。`SM_FD_LedgeCrest` 把同款匾加在平台回望的一侧，原来的匾仍朝庭池。静水倒影只能看到下部门柱，红边能提示门的位置，单看倒影较难认出是开场山门。下一轮先处理下段门柱的轮廓和亮度，以及回望门内的清晨雪院视图。
- `Socket_YARD_TFF` 东面走进大堂，玩家可过、箱体受阻。`Socket_YARD_TFB` 西面走进冰槽回廊，玩家和箱体规则都允许通过。验收场景试了暖色和冷色门膜，能从门外看出两边的差别。
- 从庭池观察位向目标门洞抽样 110 条直视射线，发现次数为 0。开进水口时水面不可发现山门。关进水口后，发现来源为 `Reflection`。水下舱口连通后仍不可穿，放空 A 池后实际穿到平台，再由固定门进入石阶起点。验收中由脚本标记舱口已发现，再测试连接和通行。

当前还没有正式的 `Level_C6_SnowInn` 场景。验收场景把庭池做成无顶室内壳，从生成器取得带 `WindowGlass` 标记的低窗和池底舱口，并移除了挡光路或挡出门的外侧 `Gatehouse_*`。草案中 `Socket_POND_E` 的触发区与 B 池重叠，验证器会拒绝生成，验收场景先省略这扇门。三幕流程、走下山淡出时机和五条支线的谜题留待正式场景验收。

## 雪地和水路分件

沿用原有 FBX 的导入轴向和米制单位。静态分件按 `UnityHandoff.json` 挂在对应房间，位置为零，Unity 本地 Y 轴转 180°，关闭 Generate Colliders。材质色值和光滑度见同一文件。

| 分件 | 房间 | 内容 |
| --- | --- | --- |
| `SM_FD_GateEdge` | `Room_GATE` | 开场踏石旁的压雪 |
| `SM_FD_YardEdge` | `Room_YARD` | 孤门雪檐下的冰柱，最低点离地约 2.56 米 |
| `SM_FD_PondEdge` | `Room_POND` | 低窗石沿湿边，顶面低于 0.85 米窗槛 |
| `SM_FD_PondWater` | `Room_POND` | 檐沟、落水管、A 池出水嘴和 A/B 池转水格栅 |
| `SM_FD_DescentEdge` | `Room_DESCENT` | 三跑石阶边上的压雪 |
| `SM_FD_LedgeCrest` | `Room_LEDGE` | 平台回望能看见的同款山纹匾 |

水路按雪水从檐沟入管、由石嘴流入 A 池来画。两池格栅隔着甲板成对出现，水由阀轮控制转入另一池。新石嘴盖住旧的方块出水嘴外观，`PoolInlet_Inlet_A_Stream` 仍绑定现有进水状态。舱口继续用于通行。

## 支线奖励

五件造型是这一轮做成的美术样板。依次复用 `Room_LEDGE` 的陈列石台，位置以 `UnityHandoff.json` 为准。拾取和陈列使用同一 FBX，分别挂到 `EggLook_<奖励 ID>` 和 `EggDisplayLook_<奖励 ID>`。对象名称要与 ID 完全一致，初始显隐由 `SideQuestDirector` 处理。

| 支线 | 样板 | 奖励 ID | 草案终点 |
| --- | --- | --- | --- |
| 石灯之铃（上） | 铜铃 | `c6.side.footprints.a` | `Room_SHED` |
| 无门之间 | 带菱格的行灯纸屏 | `c6.side.shoji` | `Room_NOMON` |
| 屋根裏 | 提梁小雪斗 | `c6.side.snow` | `Room_LOFT` |
| 汤之仓库 | 带盖青釉碗 | `c6.side.steam` | `Room_STOREIN` |
| 石灯之铃（下） | 红绳系的双铜牌，对应两块压板 | `c6.side.footprints.b` | `Room_BHUT` |

`SideQuestLayout` 接受多段小写奖励名，覆盖 v0.2 里原有的两个带 `.a`、`.b` 的脚印奖励 ID。验收脚本使用独立存档，在五个测试房里触发正式拾取逻辑，再回到平台查看陈列。

## 复测

`UnityReview/` 可重新布置验收场景。先用 `prepare_review.py <源仓库> <Unity 副本>` 生成数据和导入文件，再用 Unity Pipeline 的 `script run` 运行 `Review.cs` 的 `Ch6LandmarkReview.Build`。进入 Play Mode 后用同一命令运行 `Play.cs` 的 `Ch6LandmarkPlay.Run`，传入一项参数作为截图目录。`ReviewSave.cs` 只随副本导入。镜头用的清晨灯光、门膜配色、远景显隐和五个拾取房都由这组验收脚本设置。

Blender 5.2.3 导出 11 件 FBX。网格结果见 `MeshQA.json`。压雪、冰柱、湿边和水路有分别贴到原房间部件上的独立网格，报告保留了对应提示。UV0 用材质投影，平面端盖在 FBX 中三角化。实机截图和 Blender 奖励材质、线框图放在 `Screenshots/ch6_art/finish_details/`。
