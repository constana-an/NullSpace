# C7-03c · 歌剧院三处 Blender 返修

这轮只改池座、挂衣和 01／02／08 区栏杆。包厢栏板、原剧院地图和碰撞不动。不运行 Unity，也不提交；由 lead 用接入流程复查。

## 1. 池座椅背红绒

单椅和双椅的背面改成连成一块的红绒软包，周边留约 2.5 cm 胡桃木边和原胡桃木扶手、铸铁侧板。原上沿铜牌保留在软包上。(不加几何文字。)
`T_C7M_StallVelvet` 沿用原名；纤维明暗、压边和铜牌处压痕写入 BaseColor，粗糙度仍独立，不靠 Sheen。前后审图均把 AO 顶点色乘进颜色，关闭椅背 Sheen；不是 Unity 实机。

见池座进场 [改前](review/c7m_stalls_before_03c.jpg)｜[改后](review/c7m_stalls_after_03c.jpg)，舞台回望 [改前](review/c7m_stalls_stage_before_03c.jpg)｜[改后](review/c7m_stalls_stage_after_03c.jpg)，铜牌和木边 [改前](review/c7m_stalls_rear_close_before_03c.jpg)｜[改后](review/c7m_stalls_rear_close_after_03c.jpg)。

| 资产 | LOD0 / LOD1 三角面 |
| --- | ---: |
| StallSeat | 878 / 264 |
| StallSeat_Double | 1,188 / 388 |

四个 FBX 名、材质槽、ROOT 以及 `Seat_1_Pivot`／双椅 `Seat_2_Pivot` 的父节点和轴心均不变；两种 LOD 均未超过 1,200 面。

## 2. 挂衣下摆

三个原因叠在一起。原衣摆里折没有共用深色布：披风落在图集蓝色区 (1,1)，大衣落在 (3,2) 的 Cork 位置，礼服落在 (3,0) 的 Boxwood 位置，浅色／偏冷的回折靠边可见。原衣摆使用 5 次和 3 次波形，LOD1 只有 12 个环点，边线把高频褶读成锯齿。实际导出源中，样本的里折 AO 高到 1.0（参见[逐件诊断](CoatDiagnosis_03c.json)）；顶点色几乎没有给内折压暗。确证的是 Blender/FBX 内的几何、UV 与 AO，Unity 最终显示仍由 lead 复查。

改后用低幅连续起伏，内折加深到 29 mm，并把里衬 UV 移到深色图块内部，保留原槽名。内折 AO 上限 .24，外沿交界上限 .54。审图仍按原表每实例 sRGB × Fabric 基础色贴图和原歪斜角；9 件 × 2 LOD 原名、ROOT、`Fabric` 槽和变体数据全部保留。

- 衣帽间 [改前](review/c7m_cloak_before_03c.jpg)｜[改后](review/c7m_cloak_after_03c.jpg)
- 下摆近景 [改前](review/c7m_cloak_hem_before_03c.jpg)｜[改后](review/c7m_cloak_hem_after_03c.jpg)

| 款式 | A / 原名副本 LOD0, LOD1 | B LOD0, LOD1 |
| --- | ---: | ---: |
| Overcoat | 1,258, 480 | 1,258, 480 |
| Cloak | 1,008, 410 | 1,008, 490 |
| Dress | 1,468, 514 | 1,468, 514 |

## 3. 栏杆沿原路径整段交付

每条扶手从第一截面到最后一截面是一张连续网格：使用同一顶点环跨过转弯和坡道，侧院两个 L 形转角用共享斜接截面。LOD1 简化边截面和车削柱，不减掉实际控制路径，不再靠 Unity 缩放多个直段。12 条 × 2 档，使用 Blender 世界坐标，米制，ROOT = 原点／无旋转／缩放 1。

`placements.json` **唯一新增顶层字段** `栏杆整段`，每条有 `LOD`（文件、三角面）、`区`、`旧渲染器`、`路径米` 和 ROOT 变换。现有字段和直段条目完全不动。lead 使用整段时忽略相同区域的旧 `Balustrade_*` 模块，把各条 `旧渲染器` 求并集后仅隐藏渲染器、不删节点或碰撞。某些原渲染器合并了数段栏杆，因此对应多条新整段。01 和 08 的条目核对主剧院 FBX，02 逐项核对 Landings FBX。地下正面及包厢（04）没有加入替换。 连续性检查以每条原路径为单位；平台内栏与外栏的原有独立端头、楼梯口及侧院通行开口保留，不把分开的原路径跨空连起来。

- 前厅 [改前](review/c7m_foyer_before_03c.jpg)｜[改后](review/c7m_foyer_after_03c.jpg)
- 平台 [改前](review/c7m_landing_rail_before_03c.jpg)｜[改后](review/c7m_landing_rail_after_03c.jpg)
- 侧院台阶 [改前](review/c7m_court_steps_before_03c.jpg)｜[改后](review/c7m_court_steps_after_03c.jpg)
- 栏杆改前以旧位置表重现直段缩放，不把 Blender 图冒称 Unity 截图。

| 整段（省略 `SM_C7_BalustradeRun_` 和 `_LOD0/1.fbx`） | LOD0 / LOD1 | 近景前后 |
| --- | ---: | --- |
| 01_WestOuter | 9,944 / 2,708 | 起点 [前](review/01_WestOuter_start_before_03c.jpg) / [后](review/01_WestOuter_start_after_03c.jpg) · 终点 [前](review/01_WestOuter_end_before_03c.jpg) / [后](review/01_WestOuter_end_after_03c.jpg) · 转弯 [前](review/01_WestOuter_turn_before_03c.jpg) / [后](review/01_WestOuter_turn_after_03c.jpg) |
| 01_WestInner | 6,640 / 1,924 | 起点 [前](review/01_WestInner_start_before_03c.jpg) / [后](review/01_WestInner_start_after_03c.jpg) · 终点 [前](review/01_WestInner_end_before_03c.jpg) / [后](review/01_WestInner_end_after_03c.jpg) · 转弯 [前](review/01_WestInner_turn_before_03c.jpg) / [后](review/01_WestInner_turn_after_03c.jpg) |
| 02_WestInner | 2,432 / 600 | 起点 [前](review/02_WestInner_start_before_03c.jpg) / [后](review/02_WestInner_start_after_03c.jpg) · 终点 [前](review/02_WestInner_end_before_03c.jpg) / [后](review/02_WestInner_end_after_03c.jpg) |
| 02_WestOuterNear | 924 / 292 | 起点 [前](review/02_WestOuterNear_start_before_03c.jpg) / [后](review/02_WestOuterNear_start_after_03c.jpg) · 终点 [前](review/02_WestOuterNear_end_before_03c.jpg) / [后](review/02_WestOuterNear_end_after_03c.jpg) |
| 02_WestOuterFar | 1,160 / 348 | 起点 [前](review/02_WestOuterFar_start_before_03c.jpg) / [后](review/02_WestOuterFar_start_after_03c.jpg) · 终点 [前](review/02_WestOuterFar_end_before_03c.jpg) / [后](review/02_WestOuterFar_end_after_03c.jpg) |
| 01_EastInner | 6,640 / 1,924 | 起点 [前](review/01_EastInner_start_before_03c.jpg) / [后](review/01_EastInner_start_after_03c.jpg) · 终点 [前](review/01_EastInner_end_before_03c.jpg) / [后](review/01_EastInner_end_after_03c.jpg) · 转弯 [前](review/01_EastInner_turn_before_03c.jpg) / [后](review/01_EastInner_turn_after_03c.jpg) |
| 01_EastOuter | 9,944 / 2,708 | 起点 [前](review/01_EastOuter_start_before_03c.jpg) / [后](review/01_EastOuter_start_after_03c.jpg) · 终点 [前](review/01_EastOuter_end_before_03c.jpg) / [后](review/01_EastOuter_end_after_03c.jpg) · 转弯 [前](review/01_EastOuter_turn_before_03c.jpg) / [后](review/01_EastOuter_turn_after_03c.jpg) |
| 02_EastInner | 2,432 / 600 | 起点 [前](review/02_EastInner_start_before_03c.jpg) / [后](review/02_EastInner_start_after_03c.jpg) · 终点 [前](review/02_EastInner_end_before_03c.jpg) / [后](review/02_EastInner_end_after_03c.jpg) |
| 02_EastOuterNear | 924 / 292 | 起点 [前](review/02_EastOuterNear_start_before_03c.jpg) / [后](review/02_EastOuterNear_start_after_03c.jpg) · 终点 [前](review/02_EastOuterNear_end_before_03c.jpg) / [后](review/02_EastOuterNear_end_after_03c.jpg) |
| 02_EastOuterFar | 1,160 / 348 | 起点 [前](review/02_EastOuterFar_start_before_03c.jpg) / [后](review/02_EastOuterFar_start_after_03c.jpg) · 终点 [前](review/02_EastOuterFar_end_before_03c.jpg) / [后](review/02_EastOuterFar_end_after_03c.jpg) |
| 08_StreetSouth | 3,180 / 792 | 起点 [前](review/08_StreetSouth_start_before_03c.jpg) / [后](review/08_StreetSouth_start_after_03c.jpg) · 终点 [前](review/08_StreetSouth_end_before_03c.jpg) / [后](review/08_StreetSouth_end_after_03c.jpg) · 转弯 [前](review/08_StreetSouth_turn_before_03c.jpg) / [后](review/08_StreetSouth_turn_after_03c.jpg) |
| 08_StreetNorth | 3,180 / 792 | 起点 [前](review/08_StreetNorth_start_before_03c.jpg) / [后](review/08_StreetNorth_start_after_03c.jpg) · 终点 [前](review/08_StreetNorth_end_before_03c.jpg) / [后](review/08_StreetNorth_end_after_03c.jpg) · 转弯 [前](review/08_StreetNorth_turn_before_03c.jpg) / [后](review/08_StreetNorth_turn_after_03c.jpg) |

整段 FBX 与原渲染器名逐项映射（同名原渲染器只隐藏一次）：

- **SM_C7_BalustradeRun_01_WestOuter**：`SM_01_GrandStair-1RailCap_Wood`、`SM_01_GrandStair-1RailBase_Ivory`、`SM_01_GrandStair-1RailBead_Gold`、`SM_01_GrandStair-1RailSpindles_Ivory`、`SM_01_GrandStair-1Newels_StairStone`、`SM_01_GrandStair-1NewelCollars_Brass`
- **SM_C7_BalustradeRun_01_WestInner**：`SM_01_GrandStair-1RailCap_Wood`、`SM_01_GrandStair-1RailBase_Ivory`、`SM_01_GrandStair-1RailBead_Gold`、`SM_01_GrandStair-1RailSpindles_Ivory`、`SM_01_GrandStair-1Newels_StairStone`、`SM_01_GrandStair-1NewelCollars_Brass`
- **SM_C7_BalustradeRun_02_WestInner**：`SM_02_LandingWest_MezzInnerCap_LandingGilt`、`SM_02_LandingWest_MezzInnerBase_LandingPlaster`、`SM_02_LandingWest_MezzInnerBead_LandingGilt`、`SM_02_LandingWest_MezzInnerSpindles_LandingPlaster`、`SM_02_LandingWest_MezzInnerSockets_LandingLimestone`、`SM_02_LandingWest_MezzInnerTerminals_LandingGilt`
- **SM_C7_BalustradeRun_02_WestOuterNear**：`SM_02_LandingWest_MezzBalustradeCap_LandingGilt`、`SM_02_LandingWest_MezzBalustradeBase_LandingPlaster`、`SM_02_LandingWest_MezzBalustradeBead_LandingGilt`、`SM_02_LandingWest_MezzBalustradeSpindles_LandingPlaster`、`SM_02_LandingWest_MezzBalustradeSockets_LandingLimestone`、`SM_02_LandingWest_MezzBalustradeTerminals_LandingGilt`、`SM_02_LandingWest_StairNewel_LandingMarble`
- **SM_C7_BalustradeRun_02_WestOuterFar**：`SM_02_LandingWest_MezzBalustradeCap_LandingGilt`、`SM_02_LandingWest_MezzBalustradeBase_LandingPlaster`、`SM_02_LandingWest_MezzBalustradeBead_LandingGilt`、`SM_02_LandingWest_MezzBalustradeSpindles_LandingPlaster`、`SM_02_LandingWest_MezzBalustradeSockets_LandingLimestone`、`SM_02_LandingWest_MezzBalustradeTerminals_LandingGilt`、`SM_02_LandingWest_StairNewel_LandingMarble`
- **SM_C7_BalustradeRun_01_EastInner**：`SM_01_GrandStair1RailCap_Wood`、`SM_01_GrandStair1RailBase_Ivory`、`SM_01_GrandStair1RailBead_Gold`、`SM_01_GrandStair1RailSpindles_Ivory`、`SM_01_GrandStair1Newels_StairStone`、`SM_01_GrandStair1NewelCollars_Brass`
- **SM_C7_BalustradeRun_01_EastOuter**：`SM_01_GrandStair1RailCap_Wood`、`SM_01_GrandStair1RailBase_Ivory`、`SM_01_GrandStair1RailBead_Gold`、`SM_01_GrandStair1RailSpindles_Ivory`、`SM_01_GrandStair1Newels_StairStone`、`SM_01_GrandStair1NewelCollars_Brass`
- **SM_C7_BalustradeRun_02_EastInner**：`SM_02_LandingEast_MezzInnerCap_LandingGilt`、`SM_02_LandingEast_MezzInnerBase_LandingPlaster`、`SM_02_LandingEast_MezzInnerBead_LandingGilt`、`SM_02_LandingEast_MezzInnerSpindles_LandingPlaster`、`SM_02_LandingEast_MezzInnerSockets_LandingLimestone`、`SM_02_LandingEast_MezzInnerTerminals_LandingGilt`
- **SM_C7_BalustradeRun_02_EastOuterNear**：`SM_02_LandingEast_MezzBalustradeCap_LandingGilt`、`SM_02_LandingEast_MezzBalustradeBase_LandingPlaster`、`SM_02_LandingEast_MezzBalustradeBead_LandingGilt`、`SM_02_LandingEast_MezzBalustradeSpindles_LandingPlaster`、`SM_02_LandingEast_MezzBalustradeSockets_LandingLimestone`、`SM_02_LandingEast_MezzBalustradeTerminals_LandingGilt`、`SM_02_LandingEast_StairNewel_LandingMarble`
- **SM_C7_BalustradeRun_02_EastOuterFar**：`SM_02_LandingEast_MezzBalustradeCap_LandingGilt`、`SM_02_LandingEast_MezzBalustradeBase_LandingPlaster`、`SM_02_LandingEast_MezzBalustradeBead_LandingGilt`、`SM_02_LandingEast_MezzBalustradeSpindles_LandingPlaster`、`SM_02_LandingEast_MezzBalustradeSockets_LandingLimestone`、`SM_02_LandingEast_MezzBalustradeTerminals_LandingGilt`、`SM_02_LandingEast_StairNewel_LandingMarble`
- **SM_C7_BalustradeRun_08_StreetSouth**：`SM_08_StreetSideBalustradeCap_ScenicIron`、`SM_08_StreetSideBalustradeBase_Ivory`、`SM_08_StreetSideBalustradeBead_Gold`、`SM_08_StreetSideBalustradeSpindles_Ivory`
- **SM_C7_BalustradeRun_08_StreetNorth**：`SM_08_StreetSideBalustradeCap_ScenicIron`、`SM_08_StreetSideBalustradeBase_Ivory`、`SM_08_StreetSideBalustradeBead_Gold`、`SM_08_StreetSideBalustradeSpindles_Ivory`

## 自检与交接

- [正式资产 QA](AssetQA_03c.json) 检查 46 个 FBX 和 Blender 源，0 错误；[FBX 回读](FBX_RoundTrip_03c.json) 核对轴向、尺寸、三角面数和槽；[逐件接口、UV2 与 AO](Interfaces_UV2_AO_03c.json) 核对原节点矩阵以及回读 UV2 的越界、重叠、退化和 AO 顶点色。UV1 的 trim / 面料复用预期重叠，不将其作为烘焙 UV。
- 挂衣的负最低点来自挂钩 ROOT；02 区栏杆的世界最低点约 3.2 m 为平台标高；部分池座 LOD1 离地 4 cm 为原简化结构座脚。装配件隐藏的背对背面保留，详见 QA。没有导出碰撞网格或改动原防跌落碰撞。
- [SHA-256](SHA256_03c.json) 核对本轮范围外的原模块 FBX，逐个相同。完成 38 组前后对照；出图只来自 Blender 的只读剧院链接；源模型为 `C7_Modules.blend`。
