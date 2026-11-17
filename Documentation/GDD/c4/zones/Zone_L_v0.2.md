# 第 4 章 · L 区「大厅 · 合上」v0.2（`Level_C4_School`）

| 字段 | 内容 |
|---|---|
| 区 | L · 大厅 / Main Hall：`LOBBY`（两层通高 12 × 7.5 × 14）、`101` 传达室、`102`–`103` 高一(4)、高一(5)班、`G1` 一楼外廊、`GATE` 门廊、`YARD` 操场（终点，2026-11-17 起，见 §7） |
| 依据 | 总图 `../Level_C4_School_v0.2_Master.md` §2.5、§3 L 行、§7；概念 `../Level_C4_Concept_v0.1.md` §4 L |
| 数据 | `Tools/LevelSolver/c4_school/zone_l.py`（`STUBBED = False`，`SOLVED = {}`） |
| 测试 | `Tools/LevelSolver/tests/test_c4_zone_l.py`（4 项，< 1 s） |
| 状态 | 2026-11-15 设计 + 离线证明；Unity 未跑 |

## 0. 摘要

不放新谜题（总图 §2.5）。光从立方体东孔穿出，过大厅西墙高处的内窗，斜落在水磨石地上的 `Sensor_LOBBY`，安全出口（大厅南门 + 门廊北门）通电，门廊里是终点。本区只加家具和标牌，全部离最后一段光柱 ≥ 5.4 m；**L 里没有任何能做错的操作**（§4）；**不加可选的最后一步**（§5）。和总图、概念稿没有偏差。

## 1. 布局

坐标：大厅局部原点 = 世界 (36, 0, 3)；室内 x −6…6，z −7…7。

### 1.1 接口（不可改，记在这里便于对照）

| 东西 | 位置 |
|---|---|
| G1 → 大厅的常开门洞 | 大厅西墙 z 1.9…4.1（世界 z 4.9…7.1），高 2.2 |
| 主干内窗 | 西墙 offset 0.3125，窗台 3.25，1.6 × 1.5；墙后紧贴立方体东壁，Hole_LTE 中心 (29.675, 4.4, 3.11) |
| 光柱最后一段 | 入口 (30.011, 3.728, 3.449) → 落点 (31.871, 0.008, 5.309)，长 4.56 m |
| `Sensor_LOBBY` | 局部 (−4.125, 0, 2.3125)，直径 0.8，供电 `Socket_LOBBY_x` + `Socket_GATE_n` |
| 出口门 | 南墙正中 x −1.1…1.1 |
| 进度灯排 | 南墙局部 (0, 3.2)，出口门正上方（灯 y 3.05…3.35，x −1.05…1.05） |
| 存档点 `cp_l` | 局部 (−4.0, 5.5)，3 × 2.5，朝东（门洞北侧，进门左手） |
| 终点 | 门廊正中 2 × 2 × 2 |

### 1.2 家具（`fixtures`，Block；`look` 只影响美术）

| id | 房间 | 中心（局部） | 尺寸 | look | 离光柱 |
|---|---|---|---|---|---|
| `Bench_LOBBY_1` | LOBBY | (5.55, 0.225, −0.5) | 0.7 × 0.45 × 2.4 | bench | 9.47 m |
| `Bench_LOBBY_2` | LOBBY | (5.55, 0.225, 5.9) | 0.7 × 0.45 × 1.8 | bench | 9.71 m |
| `Plant_LOBBY_SE` | LOBBY | (5.35, 0.6, −6.35) | 0.8 × 1.2 × 0.8 | plant | 12.27 m |
| `Plant_LOBBY_SW` | LOBBY | (−5.35, 0.6, −6.35) | 0.8 × 1.2 × 0.8 | plant | 6.88 m |
| `Shelf_LOBBY_N` | LOBBY | (1.0, 1.0, 6.65) | 3.0 × 2.0 × 0.6 | shelf（奖状柜） | 5.43 m |
| `Desk_101` | 101 | (2.0, 0.4, 3.2) | 2.4 × 0.8 × 0.9 | — | 26.97 m |
| `Shelf_101` | 101 | (−3.65, 1.0, −1.0) | 0.6 × 2.0 × 2.4 | shelf（钥匙柜） | 33.56 m |

长椅放在东墙两樘大窗之间与北端，窗台 1.0 以下；奖状柜在北墙低窗（x −5…−1）东侧、高窗（窗台 4.6）下方；西南角花盆离门洞和光柱都远。从门洞到出口门（西 → 东南）一路空着。102、103 不放东西（空教室，放学后桌椅叠在后面是美术阶段的事，不进碰撞）。

### 1.3 标牌（`signs`，世界坐标）

| 房间 | 位置 | yaw | 文字 | 用途 |
|---|---|---|---|---|
| G1 | (−1.0, 2.95, 6.0)、(12.75, 2.95, 6.0)、(26.0, 2.95, 6.0) | 90 | `安全出口 EXIT →` | 从 Q1 出来一路往东指向大厅（绿牌，美术阶段做成亮绿灯箱） |
| G1 | (−2.5, 2.65, 4.55) | 180 | `传达室 101` | 门牌 |
| LOBBY | (36.0, 2.7, −3.95) | 180 | `安全出口 EXIT` | 出口门上方、进度灯排下方 |
| LOBBY | (41.95, 2.4, 2.5) | 90 | 楼层索引（7 行：5F…1F 各层用途；"楼梯间放学后上锁 · 竖井在西端"） | 全楼地图，长椅上方 |

## 2. 玩家看到什么

**早到（光还没来）**——这是常态：1F 一打开（D 区第二步）就能来，通常在 E、C 之前。
- 从 Q1 出来，G1 里三块绿色"安全出口 →"一路指向东头；
- 进大厅：两层通高、三面大窗（操场、天井），出口门在南墙正中，**门是暗的**（未通电），门上一排五盏进度灯（亮的是已经让光通过的区）；
- 进门右前方 1.9 m，水磨石地上一块圆形感光板，暗着；
- 抬头看西墙：高处一樘小内窗，窗后紧贴着一面带一个小方孔的壳——立方体（阶梯教室）的东壁。小孔黑着。
- 读到的意思：**光要从那个孔、那扇窗进来，落到这块板上，门才开**。这是全关最直接的"终点长什么样"。

**最后（光到了）**
- 一束 4.6 m 长的光从内窗斜落到感光板，板亮，出口门亮、通电，门廊里终点；
- **抬头看光柱的站点**：光柱在眼高 1.65 m 处经过大厅局部 (−4.95, 1.48)（世界 (31.05, 4.48)），离西墙 1.05 m，在门洞南侧、感光板西北 1.2 m。站在这里顺着光往上看：内窗 → 立方体东孔 → 立方体内部 → 顶孔 → 304 的两道格栅 → 404 格栅 → 404 天花板的红舱口。主干上每个开口离光柱中心 ≥ 0.15 m，所以眼睛在光柱上下 ±0.15 m 以内都能一路看穿（与光同一条直线：光一路没被挡，视线也就没被挡；途中唯一的玻璃是大厅内窗，玻璃不挡视线。膜：404 红舱口的膜是连着的，看进去是 403 的透视）。建议美术阶段在这一点的地面嵌一块铜条 / 不同颜色的水磨石，不写字。
- 进度灯五盏全亮。

## 3. 各房间的角色

| 房间 | 角色 |
|---|---|
| 101 传达室 | 门卫室：桌子、钥匙柜（叙事：楼梯间的钥匙不在，所以走竖井）。北高窗看外廊。离 Q1 最近，是从竖井下来进入一楼的第一间 |
| 102、103 高一(4)、高一(5)班 | 空教室，南窗看操场和校门；不放谜题，给"走过一楼"一点节奏 |
| G1 一楼外廊 | 从 Q1 到大厅的 33 m 通道；北面开口看天井和北楼 |
| LOBBY 大厅 | 收束：感光板、光柱、出口、进度灯、楼层索引 |
| GATE 门廊 | 出口；南墙中间是通往操场的门洞，两侧各一扇窗 |
| YARD 操场 | 终点：足球场中圈（§7） |

存档点 `cp_l`（接口）在门洞北侧，朝东：重生时正对大厅，感光板在右前方，合适，不建议改。

## 4. L 里能不能做错：不能

- L 没有红门、折痕、剪口、可旋转房、压板；唯一的电源是 `Sensor_LOBBY`，只由光决定。
- 箱子到不了 L：`objectTraversal` 关，B / E 的箱子不能穿门，L 里没有箱子。
- 玩家身体不挡光（`LightBeamSolver` 忽略玩家）。
- 求解器：带上游光时可达状态 38 个，0 死局（加 / 不加区域重置都是 0）；不带光不可解（出口不通电）。
- L 的状态不影响任何别的区（电不跨区，L 不带出光）。

## 5. 可选的最后一步：建议不加

概念稿的候选是"推开挡在感光板上的讲台"。不加，理由：
1. 光到达感光板就是全关的终点画面；在它之后再要一个动作，等于让玩家在最想看结果的时候先做杂事。
2. 能挡光的东西放进大厅，就多一族风险：被推回光柱上（门又断电）、卡在门洞里。要证明它无害，还得给 L 加箱位 sidecar 和推箱路线，换来的是一个没有新想法的动作。
3. 早到的玩家看到"空着的感光板"比看到"被讲台盖着的感光板"更容易读懂目标。

替代：§2 的"抬头看光柱"站点是给熟手的奖励，不是必需动作。

## 6. 求解器与追踪器证据

（下面是加操场前的记录；加操场后的输出见 §7。）

```
$ python3 Tools/LevelSolver/solve.py Assets/_Project/Data/Levels/Level_C4_School.json --zone L --assume-beam @30.0110,3.7281,3.4485 --zone-reset --forbid traverse:LOBBY_x
start=Room_LOBBY goal=Room_GATE states=38
solvable=True shortest=1 shortest-solutions=1
  #1: traverse LOBBY_x->GATE_n
dead-states=0
zone-reset: states-without-reset=38 solvable-without-reset=True shortest-without-reset=1 dead-without-reset=0 recoverable-by-zone-reset=0
--forbid traverse:LOBBY_x:
start=Room_LOBBY goal=Room_GATE states=29
solvable=False ...

$ python3 Tools/LevelSolver/solve.py Assets/_Project/Data/Levels/Level_C4_School.json --zone L --zone-reset
start=Room_LOBBY goal=Room_GATE states=29
solvable=False shortest=None shortest-solutions=0
```

`trace_c4_school.py`（本区家具与标牌加入后）：
```
  seg 4: ( 24.063,  15.624,  -2.500) -> ( 31.871,   0.008,   5.309)  19.126 m  starts in Room_404
  hops 3 (limit 4), length 29.228 m (limit 60), lit Sensor_LOBBY
  sensor centre ( 31.875,   0.000,   5.312), beam lands ( 31.871,   0.008,   5.309), miss 0.006 m (radius 0.4)
  window West +0.31          Room_LOBBY   window    0.500 m
  other door planes the beam meets within 0.3 m of their opening: none
RESULT OK (pending: zones A, B, E, C still stubbed)
```
L 已解（`STUBBED = False`），按区检查不涉及 L（L 是光的终点）。

## 7. 证明 / 论证 / Unity 待查

- **工具证明**：家具离光柱 ≥ 5.4 m（测试要求 ≥ 2.0）；解后的主干照样点亮感光板；带光 1 步、不带光不可解、0 死局；标牌都在各自房间内。
- **只是论证**：早到时玩家读懂"光要从那里来"；抬头看光柱的视线（与光同线，故不被挡）。
- **Unity 待查**：内窗玻璃后紧贴立方体壳的观感（两层面之间 0 间隙，可能 Z-fighting，美术阶段可把窗框做深）；出口门未通电 / 通电两种外观是否一眼可辨；G1 里的标牌在 2.95 m 高是否被外廊北面开口的光照得看不清；`look` 家具在灰盒里只是方块。

## 8. 给 lead 的请求

| # | 请求 | 建议 |
|---|---|---|
| 1 | 标牌带 `roomId` 字段（`ZoneContext.sign` 要求），`SignLayout` 没有这个字段 | JsonUtility 会忽略多余字段，应无害；若 Unity 侧有"未知键"校验，改成生成器在写 JSON 前去掉 `roomId` |
| 2 | 中文标牌在灰盒 TextMesh 下的字形 | 已有关卡 JSON 里用过中文标牌，按现状应可；字形缺失时按 CLAUDE.md 回落灰盒字 |
| 3 | 无 | 大厅进度灯排位置合适（出口门正上方、两樘南窗之间），不建议改 |

## 7. 操场（2026-11-17，用户选定方案 A：出口之后可以自由走的室外）

**是什么**：门廊 `GATE` 南墙开一个常开门洞（`Socket_GATE_s` ↔ `Socket_YARD_n`，`open: true` 的剪口对），往下走 0.15 m 一级台阶就到操场 `Room_YARD`（`type: Exterior`，室内 x −44.45…74.45、z −39.45…−9.0、地面 y −0.15）。终点从门廊移到足球场中圈（3 × 2 × 3 的目标区）。操场里有跑道、足球场、篮球场和树；北面中庭不开放。

**为什么在出口之后**：操场只能从门廊进，门廊只能在大厅感光板亮了之后（=全部区域都解完）进，所以操场不影响任何谜题证明，也不会让玩家绕过谜题。室外房间没有墙也没有天花板，从操场能看到楼的大部分外立面；由于到达操场时整栋楼已经解完，"从外面看见房间触发发现"没有危害。

**边界**（都是 `Yard_*` 的 Block 固定物，碰撞和远景画的是同一处）：
| 边 | 做法 | 高度 |
|---|---|---|
| 南 / 西 / 东 | 围墙 `Yard_Wall_S/W/E`（远景画的 2.2 m 灰墙就落在这三块上） | 2.2 m |
| 北（楼前） | 路缘 + 矮绿篱 + 钢栏杆 `Yard_Fence_W/E`，只在门洞前留 3.5 m 缺口 | 1.8 m |
| 场内 | 树干 0.4 × 2.4、球门柱 0.12 × 2.0、篮架杆 0.16 × 3.0 | — |

北边原定 1.3 m 绿篱：机器人起跳最高 1.1 m，加上 0.3 m 台阶能翻过去，翻到楼外的地面上（不在任何房间里）。改成 1.8 m 栏杆后，四条边各跑跳 2.5 s 都留在操场上（`LevelC4SchoolPlayTests.MainSolution_AllSixZones_OutOnThePlayground_EdgesHold`）。

**引擎和工具的改动**
- `sun.occlusion` 原来不允许室外房间。现在允许重力 −Y 的室外房间并在遮挡计算里跳过它（它唯一的实体是地面，在所有天窗下面，挡不住往上去的光线）。C#（`LevelLayout`、`SunOcclusion`）和 Python（`check_level_json.py`、`beam_model.py`）同步改。光路追踪结果不变（`RESULT OK`）。
- `solve.py` 在有分区的关卡里把室外房间当普通房间建模（可达性精确；从室外的注视会少算，但操场在出口之后，没有证明依赖它）。没分区的关卡仍然拒绝。
- 远景（`compile_school_exterior.py`）：`boxes_of` 不再把室外房间当楼（不挖地面洞、不让树）；围墙的三条边对齐碰撞块；篮球场南移到 z −35…−11（避开栏杆）；去掉门洞正前方 x = 36 的那棵树；画楼前的路缘 + 绿篱 + 栏杆。
- `SchoolLevelStyle`：远景存在时，隐藏操场的灰盒地面和 `Fixture_Yard_*` 的渲染（碰撞保留），门框和膜照常。
- `compile_level.sh`：不再把室外房间当房间编译。

**证据**
```
$ python3 Tools/LevelSolver/solve.py Assets/_Project/Data/Levels/Level_C4_School.json --zone L --assume-beam @30.0110,3.7281,3.4485 --zone-reset
start=Room_LOBBY goal=Room_YARD states=76
solvable=True shortest=2 shortest-solutions=1
  #1: traverse LOBBY_x->GATE_n | traverse GATE_s->YARD_n
dead-states=0

$ python3 Tools/LevelSolver/solve.py Assets/_Project/Data/Levels/Level_C4_School.json --zone L --zone-reset
start=Room_LOBBY goal=Room_YARD states=29
solvable=False shortest=None shortest-solutions=0
```
`tests/test_c4_zone_l.py` 加了两项：操场只能从门廊进；边界块都 ≥ 1.5 m、北边缺口只在门洞前。
