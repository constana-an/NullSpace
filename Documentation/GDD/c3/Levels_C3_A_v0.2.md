# NULL SPACE — 第 3 章翼 A 详细设计 v0.2

| 字段 | 内容 |
|---|---|
| 关卡 | A-1 CROSSWISE（交叉）、A-2 GIMBAL（万向节） |
| 基线 | `../Levels_C3_v0.1.md` 翼 A；`../../Architecture/Ch3_Mechanics_Contract.md`；`../../../CLAUDE.md`；C1B 详细稿格式 |
| 状态 | 2026-11-08，离线设计与完整图搜索已完成；未运行 Unity，等待 lead 生成与试玩 |
| 目标时长 | A-1 为首次双轴教学：熟手 1.5–2.5 分钟；A-2 熟手 2–3 分钟；首次均以 4–6 分钟为目标。这里是设计预算，尚无实测用时 |
| 交付 | 两份游戏 JSON、一份 A-1 箱子 sidecar、本文、`Tools/LevelSolver/search_c3_gimbal.py` |

## 0. 公共规则与相对 v0.1 的改动

### 0.1 坐标、输入与证明范围

房间原点为未旋转姿态的地板顶面中心；North = +Z、East = +X。全部房间封顶、墙厚 0.25 m、世界重力 −Y。T 均为 8 × 8 × 8 m 空立方体，绕世界 X/Z 转动，`safetyMargin = 0.4`，没有窗和内部台地。所有门和折痕板净尺寸为 2.2 × 2.2 m，普通门为 Fixed，CONNECT 锁定。

两关均明确设置 `abilities = {scan:true, rotate:true, connect:false, fold:true, cut:false}`、`maxActiveFolds = 1`。不设置 `objectTraversal`：箱子不需要穿门或折痕。两关都不再提示 FOLD 或 CUT；它们不是这两个动词的首次引入。A-1 仅有开局 Move、进入 T 后 Rotate 提示；A-2 仅有开局 Move，避免空提示表触发旧的默认提示。

下文省略 `Room_` / `Socket_` 前缀。姿态编号沿用 `pose24.py`，0 为初始姿态；例如 A-1 的 `Z- → X+` 是姿态 `0 → 19 → 5`，不能把它当成分别对局部轴转动。

“致命错误”指求解器中一条从可通关状态进入不可通关状态的动作，不包含 Reset。完整 BFS 后求到终点的可达性，不只是检查主解附近。两关的 death frontier 都为空。连续推箱位置、落地轨迹与旋转碰撞不在图模型内，见 §4；本文不把这些内容算作已经穷举的物理证明。

### 0.2 deviations from v0.1

| 关卡 / 原概念 | v0.2 | 原因与保留的意图 |
|---|---|---|
| A-1：P 回 T 可另连南门，或 FOLD 回去 | P 的普通入口升至 1.6 m；P 低板折回 T 的顶板 | 每个 Socket 只能保留一条连接；T 南门已经连接 E。采用概念允许的 FOLD 回程，且最短解必须使用它 |
| A-1：X 入口由 P 压板供电 | 压板同时控制 T_03 与 X_01，开局两端断电 | 两端都要供电才能穿越；两端同时熄灭让电锁更容易读懂。`--forbid box:Box_P` 不可解 |
| A-1：未指定回程折痕板和箱子位置 | T_f1 位于顶面中心；箱子在 P 内沿 +X 推 2 m | T 中没有可借箱子或台地爬到的高门。箱子与压板均留在 P，双轴证明不依赖搬运 |
| A-2：一个立方体、三个固定房；门和板的具体放置待搜索 | E 为上方入口，O 为瞭望间，X 为出口；T 保留一扇普通门与一块折痕板，新增南北两只 0.6 m 视孔 | 只靠两个端口“轮流朝下”，容易得到两转或单轴路线。视孔为普通门的出发姿态再加一道可见性条件；保留“折入姿态与折出姿态不同”，最短解恰好三转、两轴都必需 |
| A-2：两扇门要同时对 | 到 O 时，T_02 必须在地板，且两孔必须与 O 的窗、X 的板对齐；回到 T 后另转一次，T_f1 才可出发 | 把“同时对”的条件落实为可直接检查的几何关系，没有新增门锁、旋转限制或动词 |
| A-2：错误姿态折入 T 会被高门困死 | 删除这类致命错误，改成可恢复的错误观察姿态；致命错误族为 0 | 冻结规则允许玩家在空 T 内继续旋转。高门不是永久死局；为了保留死局而禁转会违反规则 |
| A-2：X 只能通过 T 的板到达 | X 只有折痕板入口；全部最短解从 T_f1 去 X。发现 X 后，允许绕回 E，再从 E_f1 去 X，需 10 步 | FOLD 可以连接任意已发现板，不能凭房间名限制配对。这条长解仍需要 O 的发现链和三次旋转，不跳过转折 |
| A-2：未指定窗和视孔 | E 只有朝向 T 的东窗；O 有东窗；X 无窗，X_f1 在西墙近面 | 如果给 X 加玻璃，T 内的玩家也可能透过它发现 X，绕过 O。现在 T 到 X 的线段前没有任何玻璃，按运行时的发现规则不能直接发现 X |

## 1. A-1 — CROSSWISE（交叉）

> 签名转折：东墙正中的门绕 X 永远够不着，必须绕 Z 把它放到地板；回来后，北墙门又要求 X。

游戏数据：`Documentation/GDD/c3/Level_C3_A1_Crosswise.json`。

### 1.1 世界布局（俯视，+Z 向上）

```text
                  X (0,0,14) 8×4×8
                  X_01 南墙，电锁
                       ⋮ 固定连接
             ┌─────────T_03────────┐
             │ T (0,0,0) 8 m cube │
             │ 顶面 T_f1          T_02 ⋯ P_01 西墙高门
             │ X/Z 双轴           │      P (14,0,0) 8×4×8
             └─────────T_01────────┘      箱子 → 地板压板
                       ⋮ 固定连接          南墙 P_f1
                  E_01 北墙                  ╰─ FOLD → T_f1
                  E (0,0,-14) 8×4×8
```

图中虚线表示逻辑连接，不是实体走廊。外包围盒约 22.5 × 8.5 × 36.5 m。房间之间没有可步行的实体通路。

### 1.2 房间与装置

| 房间 | 尺寸 / 原点 | 窗 | 用途 |
|---|---|---|---|
| E | 8×4×8 / (0,0,−14) | 无 | 出生脚位 (0,0,−16)，朝北；普通门进入 T |
| T | 8×8×8 / (0,0,0) | 无 | X/Z 双轴、初始姿态 0；三个普通门与一块顶板 |
| P | 8×4×8 / (14,0,0) | 无 | 高门落入、推箱供电、低板折回 |
| X | 8×4×8 / (0,0,14) | 无 | EXIT 底面中心 (0,0,1.5)，尺寸 2×1.5×2 |

P 内装置均使用房间局部坐标：

| 项 | 数据 | 人工几何检查 |
|---|---|---|
| Box_P | 边长 0.8；初始底面中心 (−1,0,1) | 与所有 fixture 分离；初始可从 x < −1.4 一侧推 |
| Tray_P | Floor；中心平面 (1,0,1)；`inner=1.6, rim=0.2, depth=0.05` | 整体 AABB 为 x/z ∈ [0,2]、y ∈ [0,0.05]，不碰入口及其 0.8 m 触发区 |
| Plate_P | 托盘内平面，控制 T_03、X_01 | 0.05 m 托盘唇小于 `MovableBody.MaxStepOver=0.1`；不使用 0.2 m 高唇 |
| sidecar start | 箱心 (−1,0.4,1) | 不压板 |
| sidecar plate | 箱心 (1,0.4,1)，`plates:[Plate_P]` | 箱底落在地板，不悬在托盘框上；箱体 x ∈ [0.6,1.4]、z ∈ [0.6,1.4]，在 1.6 m 内框中 |

推箱主路径为直线 +X 2 m，玩家从箱子西侧推入。压板不是台地，不会把 1.6 m 高门降成可跳回的低门。箱子若被推到 P_01 下垫高，就不再压板，不能用这条回程完成通关。

### 1.3 Socket 表

| Socket | 未旋转面 / offset / elevation | 类型 | 初始类别 / 门槛 | 初始连接 | 发现时机 |
|---|---|---|---|---|---|
| E_01 | North / 0 / 0 | Fixed | LowWall / 0 | T_01 | 出生所在房间 |
| T_01 | South / 0 / 0 | Fixed | LowWall / 0 | E_01 | 进入 T |
| T_02 | East / 0 / **2.9** | Fixed | HighWall / 2.9 | P_01 | 进入 T |
| T_03 | North / 0 / **2.9** | Fixed，断电 | HighWall / 2.9 | X_01 | 进入 T |
| T_f1 | Ceiling / (0,0)，up South | Fold | CeilingHatch | 无 | 进入 T |
| P_01 | West / 0 / **1.6** | Fixed | HighWall / 1.6 | T_02 | 进入 P |
| P_f1 | South / −2 / 0 | Fold | LowWall / 0 | 无 | 进入 P |
| X_01 | South / 0 / 0 | Fixed，断电 | LowWall / 0 | T_03 | 进入 X |

T_02 与 T_03 的洞心高度都是 4 m，真正位于各自墙面正中。这里的 elevation 是洞底 2.9 m，不是洞心。

| T 姿态 | T_01 | T_02 | T_03 | T_f1 |
|---|---|---|---|---|
| 0 | LowWall，0 | HighWall，2.9 | HighWall，2.9，断电 | CeilingHatch |
| 19：Z− | HighWall，2.9 | **FloorHatch** | HighWall，2.9 | HighWall，2.9，可到达 |
| 5：Z−，X+ | CeilingHatch | HighWall，2.9 | **FloorHatch** | HighWall，2.9 |

### 1.4 视线表

`physical_model.py` 对初始布局逐对检查：E/T/P/X 到其他房间的 Socket 全为 **hidden**，没有 AMBIGUOUS；所有房间无玻璃。主解不依赖隔房注视，所需板都在进入所在房间时发现。P_f1 选 T_f1 时，后者已在进入 T 时发现，不使用 `discovered:true` 预填。

| 所在房间 | 本房发现 | 隔房 visible | 隔房 AMBIGUOUS |
|---|---|---|---|
| E | E_01 | 无 | 无 |
| T | T_01、T_02、T_03、T_f1 | 无 | 无 |
| P | P_01、P_f1 | 无 | 无 |
| X | X_01 | 无 | 无 |

### 1.5 初始状态

玩家在 E，T 为姿态 0；初始普通连接为 E_01↔T_01、T_02↔P_01、T_03↔X_01。没有活动折痕。仅 E_01 已发现。箱子在 `start`，Plate_P 未压下，T_03 与 X_01 均断电。

### 1.6 主解

| 步 | 动作 | 状态与玩家应读到的变化 |
|---|---|---|
| 1 | E_01 → T_01 | 发现 T 的全部端口；两个居中门都很高 |
| 2 | T 绕世界 Z− 转一次 | T_02 落到地板；T_f1 变为高墙板 |
| 3 | 从 T_02 跳下 → P_01 | 从 P 的高门落地；不能沿原门返回 |
| 4 | 将 Box_P 沿 +X 推 2 m 上 Plate_P | 两端电锁亮起；箱子留在 P |
| 5 | FOLD：P_f1 ↔ T_f1 | 高墙目标板允许到达，不要求目标能出发 |
| 6 | P_f1 → T_f1，落回 T | 离开板和门触发区，再走到安全位置 |
| 7 | T 绕世界 X+ 转一次 | 北墙 T_03 成为地板舱口 |
| 8 | T_03 → X_01 | 走到 X 内 EXIT 垫，完成 |

观门与选轴是本关的主要思考时间；不要靠加长走廊凑时长。第 4、5 步可以交换，所以有两条等长最短解，旋转与供电转折完全相同。

### 1.7 替代解

可以先绕 X 检查出口再回去，但门未供电，不能通过。可以在 P 先折回 T 而不压板，之后再把 T_02 放回地板重进 P。额外转动构成更长的合法解；两轴与箱子仍必需。

用箱子垫高门返回只在箱子离开压板时可尝试，出口随即断电。这不是跳过 FOLD 的通关替代解；`--forbid fold` 在声明的箱位模型中也不可解。

### 1.8 错误路线与恢复（全部致命入口：0）

| 错误 | 后果 | 恢复 |
|---|---|---|
| 只绕 X，试图走东门 | 东门保持 2.9 m 高墙门；P 不可达 | 回到姿态 0，再 Z− |
| 未供电就把北门转到地板 | 舱口膜仍实心 | 转回能到 P 的姿态，进入 P 推箱 |
| 到 P 后先折回，漏推箱 | 已回 T，但出口仍断电 | 在当前姿态 19 可再次从 T_02 去 P；压板后沿现有折痕回 T |
| 在 P 对着高入口尝试跳回 | 1.6 m 门槛超过 1.0 m 可达线 | 从低板 P_f1 发起 FOLD |
| 从 T 的高板返回后选错轴 / 方向 | 门位置不对 | 留在空 T 内继续旋转；没有限次或一次性旋转锁 |

完整图有 125 个可达状态，全部能到目标，`dead-states=0`、`death_frontier=[]`。E 总能进 T；T 总能重新定向；P 有低折痕源且 T_f1 已知。箱子停在非压板声明点时也能重新推回。Reset 仍可随时恢复所有初始状态，但这里没有必须使用 Reset 的逻辑错误。

### 1.9 无文字教学与所需系统

| 教什么 | 场景手段 |
|---|---|
| 选轴决定哪面墙落下 | 居中门、双轴十字安全带与现有落点预览；先让玩家看到 X 预览不改变东门高度 |
| 门亮了仍可能够不着 | 压板只改变电源；回 T 还必须把北门放到地板 |
| 目标板高也可以折过去 | P 高入口与低源板形成对照，T_f1 高墙到达后落地 |

所需系统均已存在：24 姿态、双轴选择、FOLD、固定连接、跨房压板 OR 供电、箱子推行、重力优先到达、Reset。视觉线需给 P 的压板与 T_03/X_01 使用同一电源标识；这是表现需求，不新增线路逻辑。

## 2. A-2 — GIMBAL（万向节）

> 签名转折：能出门的姿态还不够。先把普通门和观察孔一起摆对，去窗前发现出口；回到立方体，再把最初折入的顶板翻到地板。

游戏数据：`Documentation/GDD/c3/Level_C3_A2_Gimbal.json`。无箱子，不需要 sidecar。

### 2.1 世界布局

```text
侧视（+X 向右）
       E (−14,10,0) 8×4×8
       E_f1 西墙      东窗 ──俯视──► T 的顶板 T_f1（初始）
       ─────────── 地板 y=10
                                     ┌── T_f1 ──┐ y=8
       O (−14,0,0)                   │ T (0,0,0)│             X (14,0,0)
       O_01 西墙，东窗 ══════════════╪  两个孔  ╪═════════════ X_f1 西墙
       地板 y=0                       └──────────┘             X 无窗
                                       T_02 初始在东墙正中
逻辑：E_f1 ──FOLD── T_f1；T_02 ↔ O_01 固定；最后 T_f1 ──FOLD── X_f1。
```

O 和 E 的 x/z 投影重合，房间上下分离；O 顶板 y=4，E 地板 y=10，不能直接跳过去。实体外包围盒约 36.5 × 14.5 × 8.5 m。

### 2.2 房间、窗与视孔

| 房间 | 尺寸 / 原点 | 窗（面 / offset / elevation / 宽×高） | 用途 |
|---|---|---|---|
| E | 8×4×8 / (−14,10,0) | East / 0 / 0.2 / 6×3.4 | 出生脚位 (−16,10,0)，朝东；俯看 T 顶面，先发现板 |
| T | 8×8×8 / (0,0,0) | **无窗** | 双轴、初始姿态 0；没有 fixture、箱子或可爬高的物体 |
| O | 8×4×8 / (−14,0,0) | East / 0 / 0.6 / 3×2.8 | 只有普通回程门；从玻璃后看穿 T 的两孔 |
| X | 8×4×8 / (14,0,0) | **无窗** | 近面西墙板可从 O 发现；EXIT 中心 (0,0,0)，尺寸 2×1.5×2 |

| 视孔 | 未旋转面 | offset / 中心 elevation / 净尺寸 |
|---|---|---|
| Sight_T_N | North | 2.35 / 4 / **0.6×0.6** |
| Sight_T_S | South | 2.35 / 4 / **0.6×0.6** |

视孔是 `apertures`，不带玻璃，不是折痕板；它们不会给门供电，也没有感光板。0.6 m 小于玩家胶囊直径 0.7 m，避免转成地面孔后让玩家坠出房间。孔在各自墙面内完整放得下，与普通门和顶板分处不同面。

### 2.3 Socket 与关键姿态

| Socket | 未旋转面 / offset / elevation | 类型 | 初始类别 | 初始连接 | 发现时机 |
|---|---|---|---|---|---|
| E_f1 | West / 0 / 0 | Fold | LowWall | 无 | 出生所在房间 |
| T_02 | East / 0 / 2.9 | Fixed | HighWall，门槛 2.9 | O_01 | 进入 T |
| T_f1 | Ceiling / (0,0)，up South | Fold | CeilingHatch | 无 | E 东窗看见初始顶板 |
| O_01 | West / 0 / 0 | Fixed | LowWall | T_02 | 进入 O |
| X_f1 | West / 0 / 0 | Fold | LowWall | 无 | 只在 O 且两孔对齐时发现 |

| 姿态 / 从 0 的转法 | T_02 | T_f1 | 两孔世界位置（中心） | O→X_f1 |
|---|---|---|---|---|
| 0 | HighWall | CeilingHatch | (2.35,4,±4.125) | hidden |
| 19：Z− | FloorHatch | HighWall | (0,1.65,±4.125) | **hidden**：孔朝南北 |
| 18：X+，X+，Z− | FloorHatch | HighWall | (0,1.65,±4.125)，南北互换 | **hidden** |
| 23：X+，Z− | **FloorHatch** | HighWall，洞心 (0,4,4.125) | (±4.125,1.65,0)，朝东西 | **visible** |
| 22：X−，Z− | **FloorHatch** | HighWall，洞心 (0,4,−4.125) | (±4.125,1.65,0)，南北孔互换 | **visible** |
| 12：X+，Z−，X+ | HighWall | **FloorHatch** | 已不需要观察 | X 已发现 |
| 15：X−，Z−，X− | HighWall | **FloorHatch** | 已不需要观察 | X 已发现 |

脚本枚举 24 姿态，T_02 可出发的姿态只有 18、19、22、23；其中能发现出口的只有 22、23，两个组合均至少两转。此时 T_f1 仍是 2.9 m 高墙板，至少还要转一次。两条三转序列为 `X+ Z- X+` 与 `X- Z- X-`。完整求解器另行计算 FOLD、发现和穿越动作，得到 9 步，而非把三次旋转直接当成整关长度。

### 2.4 视线表与见证点

下表中的 visible 均通过 CLAIM：站立眼高 1.65 m、门膜全部按密封处理，目标瞄准范围缩小 0.15 m。hidden 还通过更宽松的 GUARD 检查；不需要靠跳跃或门洞打开后的边缘视线。

| 观察位置 / T 姿态 | T_f1 | X_f1 | 对解法的作用 |
|---|---|---|---|
| E / 0 | **visible** | hidden | 能开始 E_f1↔T_f1，不能从 E 直接折到 X |
| O / 18、19 | 不是新发现需求 | **hidden** | 只把东门转到地板会白跑一次 |
| O / 22、23 | 不是新发现需求 | **visible** | 普通门可出发，同时两孔对齐，是唯一的新目标发现 |
| T / 任意姿态 | 本房已知 | **hidden** | T→X 线段的 X 坐标在 [−4,9.875]，唯一玻璃在 x=−9.875；到达目标前不会穿玻璃 |

| 必需发现 | 世界眼位 → 方向 | CLAIM 有效射线占采样比例 |
|---|---|---|
| E→T_f1 / 0 | (−17.14,11.65,−3.64) → (0.952446,−0.185593,0.241665) | 64.36% |
| O→X_f1 / 22 或 23 | (−17.64,1.65,−0.64) → (0.999176,−0.002724,0.040490) | 1.36% |

第二条线依次穿过 O 的窗玻璃、T 的西孔、T 的东孔，终止于 X 西墙板；不需要进入 X 内部。比例低是整间 O 的眼位与整块目标的组合采样比例，不代表成功率。玩家可走到东窗中央，站立后沿两孔直线瞄准；lead 需确认孔口和目标板在实机上足够醒目。

最终完整搜索保留三条**非必需** AMBIGUOUS 报告：O→T_02（姿态 22、23），E→T_f1（姿态 10）。O 见到 T_02 以前已进入 T；E 再见姿态 10 的 T_f1 以前也早已发现初始顶板。它们不增加新的折痕目标，不决定能否穿普通固定门，也不用于任何必需发现。主解依赖的两条发现均为 visible，没有用 AMBIGUOUS 代替证明。

求解器仅为带窗的固定房计算隔房发现，未计算 T 从视孔向外看的情况。这里额外按运行时 `SocketGazeDiscovery.SeenThroughWindow` 的“至少穿一层玻璃”规则检查：T 看 X 前没有玻璃，不能发现 X；T 若看到 E_f1，它本来就已知；看到 O_01 不增加折痕目标。因此该省略不会让本布局藏起一个跳过 O 的捷径。

### 2.5 初始状态

玩家在 E；T 为姿态 0。仅有 T_02↔O_01 普通固定连接，没有预折。E_f1 所在房间直接发现，T_f1 由 E 东窗的 CLAIM 视线自动纳入离散初始发现集合；游戏里仍需实际注视 0.3 s。X_f1 未发现。没有 `discovered:true`，没有压板、箱子、电锁或剪口。

### 2.6 主解

| 步 | 动作 | 状态 / 目的 |
|---|---|---|
| 1 | 在 E 东窗发现 T_f1；FOLD E_f1↔T_f1 | 顶面板只能到达，但不妨碍选作目标 |
| 2 | E_f1 → T_f1 | 从 T 顶板进入，落到初始完整地板，走离到达区 |
| 3 | T 绕世界 X+ | 先改变两孔的朝向，不急着走门 |
| 4 | T 绕世界 Z− | 姿态 23：T_02 在地板，两孔在东西墙站立眼高 |
| 5 | T_02 → O_01；在 O 东窗注视 X_f1 | 透过两孔发现出口板；这是“门能走”和“视线能通”同时成立的一步 |
| 6 | O_01 → T_02 | O 低墙门可回；从 T 地板出口落稳并走离舱口 |
| 7 | T 绕世界 X+ | 姿态 12：T_f1 变为地板舱口 |
| 8 | FOLD T_f1↔X_f1 | 替换 E_f1↔T_f1，入口折痕自动展开；T_f1 两侧都无人占用 |
| 9 | T_f1 → X_f1 | 走到 EXIT，完成 |

扫描与注视在求解器中不单列动作，所以第 1、5 步各包含一次真实的 0.3 s 注视。两孔对齐、普通门落到地板、顶板最后翻下，是本关三段空间判断；熟手预算包含预览与观察，不能从 9 步直接推算秒数。

### 2.7 全部最短解与更长替代解

4 条最短解来自两个选择：整条旋转链用 X+ 或 X−；回 T 后，最后一次旋转与改折出口的先后可交换。每条均 9 步、3 转、2 次 FOLD、4 次穿越，都访问 O 并发现 X，没有跳过两孔条件的最短解。

若已到姿态 12/15，可以沿尚存的 T_f1↔E_f1 回 E，再从 E_f1 折到已知的 X_f1。这条 10 步路线合法；仍需完成 O 的观察和三次旋转。其他额外旋转、重复观察或折回 E 的路线更长。

### 2.8 错误路线与恢复（全部致命入口：0，满足最多 2 族）

| 错误 | 为什么没有进展 | 恢复 |
|---|---|---|
| 只做 Z− 就去 O（姿态 19） | 门能走，孔朝南北，X 仍未发现 | 从 O 低门回 T；Z+ 回 0，再 X+、Z−，重新到 O 看 |
| 只用 X 转 | 东墙门始终是 2.9 m 高墙门 | 在 T 内加 Z 轴，达到 22/23 |
| 看见 X 后回 T，没做第三转就试走 T_f1 | 板仍在高墙上 | 先或后建立 T_f1↔X_f1 均可，再沿同方向 X 转一次 |
| 从 T_f1 折回 E，或目标选成 E_f1 | 回到入口，没有抹掉已经发现的 X | E_f1 可直接折 X_f1；若尚未知 X，则折回 T 继续 |
| 转乱后以为顶板只能到达，选择 Reset | 单块板类别会变，T 内仍可旋转 | 可以继续调整；Reset 也会恢复初始顶板、初始连接与出生点 |

完整图 132 个状态全部可通关，`dead-states=0`、`death_frontier=[]`。在 E 有低折痕源；在 T 可遍历全部 24 姿态；在 O 有低固定门回 T；X 为终点。建立新折痕不会抹掉发现记录，也不会删除 T_02↔O_01 的固定连接。没有“错误姿态折入 T 必须 Reset”的规则。

### 2.9 无文字教学与所需系统

| 要读懂的关系 | 场景手段 |
|---|---|
| 普通门可走只是半个条件 | 姿态 19 的 O 窗正对实墙；姿态 22/23 两只孔重合，远处折痕颜色出现 |
| 旋转顺序影响结果 | X+/Z− 与 Z−/X+ 的预览不同；用两个孔的落点验证，不能只盯一扇门 |
| 进入用的板以后还能当出口 | E 东窗先展示顶板；最后同一块板落到脚下，建立去 X 的新折痕时入口展开 |

需要已有的双轴、aperture 几何、玻璃注视发现、固定门、FOLD 替换与 Reset；没有光束供电、箱子搬运或新锁型。两孔周围可画相同的窄色环，O 窗台画同色准线，X_f1 维持折痕板外观；这些只提示观察方向，不提供文字答案。孔口不能做成会被误读为普通门或可出发折痕板的外观。

## 3. 可重复的离线证明

### 3.1 命令

从仓库根目录执行；本机默认 `python3` 无 numpy，使用已有 miniconda Python，不安装依赖。`PYTHONDONTWRITEBYTECODE` 避免改动仓库中跟踪的缓存文件。`--json` 仅将复查结果放到临时目录，不是交付内容。

```sh
export PATH="/opt/miniconda3/bin:$PATH" PYTHONDONTWRITEBYTECODE=1
python3 Tools/LevelSolver/solve.py Documentation/GDD/c3/Level_C3_A1_Crosswise.json --forbid rotate:T:X --forbid rotate:T:Z --forbid box:Box_P --forbid fold --json /tmp/c3A1-proof.json
python3 Tools/LevelSolver/solve.py Documentation/GDD/c3/Level_C3_A2_Gimbal.json --forbid rotate:T:X --forbid rotate:T:Z --forbid fold --json /tmp/c3A2-proof.json
python3 Tools/LevelSolver/search_c3_gimbal.py
python3 Tools/LevelSolver/physical_model.py Documentation/GDD/c3/Level_C3_A1_Crosswise.json
python3 Tools/LevelSolver/physical_model.py Documentation/GDD/c3/Level_C3_A2_Gimbal.json
```

前两条退出码为 **3（预期）**：基线可解，但每个独立的 forbid 实验不可解。没有使用 `--cap` 或 `--max-solutions`，状态搜索完整，所有最短解均列出。forbid 实验的初始状态已不可解，所以没有 live→dead 死亡边界；不能把其 dead-states 计作基线致命错误数。

### 3.2 A-1 实际输出摘要

```text
start=Room_E goal=Room_X states=125
solvable=True shortest=8 shortest-solutions=2
  #1: traverse E_01->T_01 | rotate T Z- | traverse T_02->P_01 | fold P_f1 T_f1 | box Box_P start->plate | traverse P_f1->T_f1 | rotate T X+ | traverse T_03->X_01
  #2: traverse E_01->T_01 | rotate T Z- | traverse T_02->P_01 | box Box_P start->plate | fold P_f1 T_f1 | traverse P_f1->T_f1 | rotate T X+ | traverse T_03->X_01
dead-states=0
death_frontier=[]
--forbid rotate:T:X:
start=Room_E goal=Room_X states=22
solvable=False shortest=None shortest-solutions=0
dead-states=22
--forbid rotate:T:Z:
start=Room_E goal=Room_X states=7
solvable=False shortest=None shortest-solutions=0
dead-states=7
--forbid box:Box_P:
start=Room_E goal=Room_X states=77
solvable=False shortest=None shortest-solutions=0
dead-states=77
--forbid fold:
start=Room_E goal=Room_X states=41
solvable=False shortest=None shortest-solutions=0
dead-states=41
```

### 3.3 A-2 实际输出摘要

```text
start=Room_E goal=Room_X states=132
solvable=True shortest=9 shortest-solutions=4
  #1: fold E_f1 T_f1 | traverse E_f1->T_f1 | rotate T X+ | rotate T Z- | traverse T_02->O_01 | traverse O_01->T_02 | rotate T X+ | fold T_f1 X_f1 | traverse T_f1->X_f1
  #2: fold E_f1 T_f1 | traverse E_f1->T_f1 | rotate T X+ | rotate T Z- | traverse T_02->O_01 | traverse O_01->T_02 | fold T_f1 X_f1 | rotate T X+ | traverse T_f1->X_f1
  #3: fold E_f1 T_f1 | traverse E_f1->T_f1 | rotate T X- | rotate T Z- | traverse T_02->O_01 | traverse O_01->T_02 | rotate T X- | fold T_f1 X_f1 | traverse T_f1->X_f1
  #4: fold E_f1 T_f1 | traverse E_f1->T_f1 | rotate T X- | rotate T Z- | traverse T_02->O_01 | traverse O_01->T_02 | fold T_f1 X_f1 | rotate T X- | traverse T_f1->X_f1
dead-states=0
death_frontier=[]
--forbid rotate:T:X:
start=Room_E goal=Room_X states=13
solvable=False shortest=None shortest-solutions=0
dead-states=13
--forbid rotate:T:Z:
start=Room_E goal=Room_X states=7
solvable=False shortest=None shortest-solutions=0
dead-states=7
--forbid fold:
start=Room_E goal=Room_X states=1
solvable=False shortest=None shortest-solutions=0
dead-states=1
```

`manual_review` 的告警已逐项纳入 §4：A-1 两解的重力优先到达均在第 3、6、8 步，FOLD 占用检查在第 4 或 5 步；A-2 四解的重力优先到达在第 2、5、6、9 步，FOLD 检查在第 1 与第 7 或 8 步。没有把这些告警当成 Unity 验收通过。

### 3.4 24 姿态脚本实际输出

`search_c3_gimbal.py` 复用 `pose24.turn` 和 `physical_model.LevelModel`，不改求解器。它为每个可出门姿态重新构造真实碰撞几何，检查 O→X 的 CLAIM/GUARD，再以“已经在 O 发现出口”为状态搜索最少旋转。这里穿门、看见、返回不计旋转成本；全动作最短仍以 `solve.py` 为准。脚本中的断言检查 24 姿态、无关键 AMBIGUOUS、两条三转路线和两个单轴禁用结果。

```text
poses=24
E->T_f1 pose=0 visible; eye=[-17.14, 11.65, -3.64]
pose=18 T_02=FloorHatch T_f1=HighWall O->X_f1=hidden
pose=19 T_02=FloorHatch T_f1=HighWall O->X_f1=hidden
pose=22 T_02=FloorHatch T_f1=HighWall O->X_f1=visible
  eye=[-17.64, 1.65, -0.64] dir=[0.999176, -0.002724, 0.04049]
pose=23 T_02=FloorHatch T_f1=HighWall O->X_f1=visible
  eye=[-17.64, 1.65, -0.64] dir=[0.999176, -0.002724, 0.04049]
shortest-rotations=3 rotation-routes=2
  X+ Z- X+
  X- Z- X-
forbid rotate:T:X: UNSOLVABLE
forbid rotate:T:Z: UNSOLVABLE
```

### 3.5 JSON 验证结果

```sh
python3 Tools/LevelSolver/check_level_json.py Documentation/GDD/c3/Level_C3_A1_Crosswise.json Documentation/GDD/c3/Level_C3_A2_Gimbal.json
```

原样结果：

```text
FAIL Documentation/GDD/c3/Level_C3_A1_Crosswise.json: Door 'Socket_T_f1' has unknown kind.
FAIL Documentation/GDD/c3/Level_C3_A2_Gimbal.json: Door 'Socket_E_f1' has unknown kind.
```

这是 README 已注明的旧 C1B checker 限制：它只认 Fixed / Reconfigurable，未覆盖 Fold、双轴、aperture、fixture。**没有修改 checker 或求解器来消除报错，也没有宣称原 checker 通过。** 为检查它能覆盖的几何规则，另在内存副本里将 Fold 投影为 Fixed，原游戏 JSON 不变：

```sh
python3 - <<'PY'
import copy,json,sys
sys.path.insert(0,'Tools/LevelSolver')
from check_level_json import check
for name in ('Level_C3_A1_Crosswise','Level_C3_A2_Gimbal'):
    d=copy.deepcopy(json.load(open('Documentation/GDD/c3/'+name+'.json')))
    for r in d['rooms']:
        for s in r['doors']:
            if s.get('kind')=='Fold': s['kind']='Fixed'
    spawn,warnings=check(d)
    print(name,'legacy projection OK; spawn='+spawn,'warnings='+str(warnings))
PY
```

投影检查实际输出：

```text
Level_C3_A1_Crosswise legacy projection OK; spawn=Room_E warnings=['Level has objects (boxes): not part of wing B.', 'rotate is enabled (wing B levels should set rotate=false).']
Level_C3_A2_Gimbal legacy projection OK; spawn=Room_E warnings=['rotate is enabled (wing B levels should set rotate=false).']
```

警告仅为旧翼 B 的内容偏好：A-1 有箱子、两关打开 rotate。投影只是检查尺寸、门窗、外壳间距、出生点、目标和连接等旧规则，不能证明 FOLD 规则。

对 `LevelLayout.Validate` 另逐项核对：Fold 尺寸 2.2 m、powered=true 的缺省、passes=Both、maxObjectSize=0；初始连接端口唯一且种类匹配；双轴不重复、都垂直 −Y、立方体封顶；所有 aperture 在面内、无洞重叠；托盘完全在 P 内且避开门的触发区；箱子不与托盘重叠；电源目标均存在且为普通门；目标房不旋转；提示均与开启的能力一致。没有剪口、Sensor、外部 cell 或物体穿门字段。`solve.Level` 的加载检查也已通过。最终仍需 lead 在 Unity 中运行原 `LevelLayout.FromJson/Validate` 与场景生成器。

## 4. 求解器边界、人工检查与 lead 验收

### 4.1 已做的人工检查

| 求解器未模拟的事项 | 本稿如何检查 / 安排 |
|---|---|
| 旋转安全带、触发区与连续扫掠 | T 内无 fixture；每次旋转前走到世界脚位约 (1.8,0,1.8)。眼位相对体心为 (1.8,−2.35,1.8)，到 X 或 Z 轴距离约 2.96 m，小于允许的 3.6 m；远离中心舱口和外墙。这里只检查端点空间余量，动画扫掠留待 Unity |
| 重力优先到达与落地 | 两关所有目的房均为 −Y，T 没有内部台地。A-1 P 的高入口前和 T 高折痕下方为空；X 低门前为空。A-2 初次从顶板落到完整初始地板；O 低门出口前为空；回 T 的 FloorHatch 出口按契约临时封膜，走离后才重新武装。最终 X 西板前为空 |
| 展开占用拒绝 | A-1 折 P_f1→T_f1 时没有旧折痕；A-2 初折也无旧折痕。最终改折前，玩家从 O 回 T 后先走离中心舱口，到安全位置；T_f1 与空 E_f1 都无人占用。解法不需要站在将关闭的板上操作 |
| 箱子路径与板判定 | A-1 只要求两米直推；0.05 m 唇小于 0.1 m 跨坎能力，终点箱底为 y=0，与 SenseDepth=0.4 m 的地板板感应体积相交。两个声明点不挡出口盒，不需要搬箱、堆箱或旋转托盘 |
| 玩家踩板 | 玩家必须离开 P 才能去 X，P 板到 P_f1 约 5.8 m，走路就超过 1 s；没有持续踩住压板的通关路线。离板后供电不是永久锁存。箱子留板才维持两端供电 |
| 目标房代替目标触发体 | X 无障碍；到达低门后可以直接走到 EXIT。没有高台目标、跳跃距离或落地速度门槛被“进房即胜”省略 |
| 视孔的物理通行与发现 | 0.6 m < 胶囊直径 0.7 m；T 无窗，X 也无窗，T 看 X 前无玻璃。O 透过自身窗和两孔发现 X，运行时不需要把 aperture 当玻璃 |

箱子 sidecar 不模拟任意连续位置、推到墙角后的回收、扫掠和玩家借箱爬高。已检查主推路径，并用“箱子离板就失去出口供电”排除了借箱高门的通关捷径；不能据此声称所有连续推箱失误均无死局。若实机允许把箱子推到无法再压板的位置，那是模型外的箱子搁死族，Reset 可恢复，lead 应在接受“0 个逻辑致命错误”时一并确认这一范围。不要为离线数字增加隐藏回收机制。

### 4.2 lead 需要完成的验收与开放问题

| 关卡 | 验收 / 开放问题 | 通过条件 |
|---|---|---|
| 两关 | 将草案载入 Unity，原始 Validate 与生成 | 零校验错误；门、孔、托盘和窗口没有意外碰撞；不在本 worktree 运行 Unity |
| A-1 | 主解、漏推箱回访、错误轴恢复 | 两条 8 步逻辑主解都可按真实控制完成；不推箱始终不能进 X；箱子不离 P |
| A-1 | 托盘唇、持续供电、箱子搁死范围 | 推 2 m 可入板并落稳；人离开 P 后仍由箱子供电；确认是否接受模型外墙角搁死需 Reset |
| A-2 | 0.6 m 视孔是否清楚可读 | 站在 O 东窗中央可稳定注视 X_f1 满 0.3 s；姿态 18/19 不可发现；无需跳跃或边缘像素瞄准 |
| A-2 | 真实 gaze 的捷径检查 | E 初始看不到 X；T 内所有姿态不能直接发现 X；O 的两个正确姿态都可发现 |
| A-2 | 三转姿态与时长 | 正、负 X 两链均可玩；不能用两个旋转完成主链；首次 4–6 分钟、熟手 2–3 分钟目标须实测，若偏短先改善观察节奏，不补无意义走廊 |
| 两关 | 每个重力优先到达、FOLD 占用与 Reset | 无堵塞/抖动/落地重入；拒绝一次占用改折后图不变；Reset 恢复姿态、连接、发现与供电（A-1 还包括箱子） |

未修改冻结机制、求解器、现有关卡、章节注册或场景生成代码。没有运行 Unity、没有提交。已尝试 `git -c lfs.storage=/tmp/nullspace-c3A-lfs add -A`；沙盒拒绝创建主仓库 worktree 的 `index.lock`，五个交付文件仍未暂存。
