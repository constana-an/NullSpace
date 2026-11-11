# 第 3 章教学关详细设计 v0.2 — T

| 字段 | 内容 |
|---|---|
| 基线 | `CLAUDE.md`、`Levels_C3_v0.1.md` 教学关、`Ch3_Mechanics_Contract.md`、`Levels_C1B_v0.1.md` |
| 状态 | 2026-11-08；JSON 草案和离线证明，未运行 Unity、未生成场景 |
| 文件 | 本目录三份 `Level_C3_T*.json`；T3 的箱子侧车在 `Tools/LevelSolver/levels/Level_C3_T3_TwoTickets.solver.json` |
| 实现范围 | 没有修改运行时代码、求解器、章节注册或正式关卡目录；没有提交 |
| 证明边界 | T1、T3 使用原版 `solve.py`；T2 原版模型不能表达高台，另以本文可复现的临时区域适配检查；后者不是原版 CLI 的通过结果 |

## 0. 共用规则与概念变更

所有房间封顶、重力 −Y、不可旋转，墙厚 0.25 m。房间原点是室内地面中心；North = +Z。表中坐标和长度单位均为米。所有门洞净宽、净高均为 2.2。墙板 offset：N/S 沿 X，E/W 沿 Z；elevation 为门槛高度。窗表为 `面 / offset / 窗台 / 宽×高`。窗只看其他房间和天空，未使用 Exterior。

三关 `maxActiveFolds = 1`；`objectTraversal` 均不写，保持 false。T3 的箱子只在 K 内移动。Fold 板均使用默认 `powered=true, passes=Both, maxObjectSize=0`，没有电源指向 Fold。

| 关卡 | abilities（五项均显式写出） | hints |
|---|---|---|
| T1 | scan、fold true；rotate、connect、cut false | `LevelStart→Move`、`FoldPanelSpotted→Fold` |
| T2 | 同 T1 | 仅 `LevelStart→Move` |
| T3 | scan、connect、fold true；rotate、cut false | 仅 `LevelStart→Move` |

T2、T3 不重复 FOLD 首次提示。不能写空 hints：空列表会触发运行时默认提示。表里的教学说明是设计说明，不是新增的屏幕文字。

### 0.1 相对 v0.1 的变更

| 关卡 | v0.1 | v0.2 | 原因、保留的转折 |
|---|---|---|---|
| T1 | H→P→X；大窗；P 高板到达、另一低板离开 | 房间和两次折叠不变；P 西窗缩为 0.6 m，X 南窗也是 0.6 m | 宽窗会提前暴露 P 的低板，或让 H 直接发现 X。收窄后 H 只发现 P 高板，最短解必须经历 P；第二次折叠关闭 H↔P |
| T1 | 第二次折时在眼前看见旧板合上 | P 高板放东墙 offset 0，低板放北墙 offset 2；提供西南观察位 | 两块板能落在同一视野内，避免只有声音提示关门 |
| T2 | 一圈台地，独立的到达高板和台地低板 | 东侧整条 3.2 m 台地；同一块高板兼作台地出口，门槛 3.4 m | 维持同房间电梯，减少重复板；高板相对台地仅高 0.2 m，能跳出。`DoorFrame.Class` 仍为 HighWall，不能把分类误当运行时禁令 |
| T2 | S 高板入、低 Fold 板“只能回 L 地面” | S 只有高 Fold 入板；另有低 Fixed 出口，初始连接 L 西墙高 Fixed 门 | 冻结规则没有“Fold 低板只许选一个目标”。给 S 低 Fold 板会让它折向 L 高板，绕过同房间电梯；Fixed 回程可以准确限制落点且不新增能力 |
| T2 | 台地窗高，地面看不见 X | 窗台 4.8 m；X 原点高 3.2 m | 由地面 CLAIM、GUARD 均 hidden，高台 CLAIM visible；保留“换高度才发现出口” |
| T3 | H 同时有红门和 Fold | H 只保留 Fold | H 红门没有独立用途；移除后不增加可随意改连的分支 |
| T3 | K 同一空间内有可回 R 的红门和 Fold 入口；用 Fold 到 K 就死局 | K 分成下层钥匙室 `Room_K` 和上层封闭隔舱 `Room_T`；`Socket_K_f1` 属于上层，且是无落脚台的高板 | 原设定在冻结规则下不成立：K 有可达红门就能 CONNECT 回 R；K 有低 Fold 板也能重建回程，容量 1 不会禁止再次折叠。用 Fold 到 K 的上层隔舱才会失去可达回程。保留一类致命错误，**将“票数导致回不去”改为“选错 K 的入口、落下高板后回不去”**，需 lead 审阅此处教学含义 |
| T3 | X 入口要供电，R 最后 Fold 到 X 旁的板 | 增加门前室 V：Fold 到 V，再走固定供电门进入 X | Fold 永远供电，不能直接锁 Fold。V→X 的 Fixed 连接承接压板供电；CONNECT 往返 K 的路线一直保留 |
| T3 | 压板、箱子位置待细化 | 地面 Tray，框高 0.06 m，箱子边长 1 m | 压板必须朝上；竖墙压板在此重力下不会激活。0.06 m 框低于箱子的 `MaxStepOver=0.1`，推路不需旋转或搬箱 |

### 0.2 时长与验收用法

暂定体验预算：T1 熟手 1.5–2 分钟、首次 3–4 分钟；T2 熟手 1.5–3 分钟、首次 4–6 分钟；T3 熟手 2–3 分钟、首次 4–6 分钟。它们是试玩目标，离线 BFS 不含走路、注视、选目标和思考时间，不能证明分钟数。T1 可能短于预算，应先试玩，不用增加往返来凑时长。

下文“致命”指无需 Reset 已不存在解；“恢复”指重建路线继续玩。求解器不会枚举 Reset。Reset 应恢复出生点、发现列表、初始连接、折痕顺序、箱子位置和供电。

## 1. T1 — FIRST CREASE / 第一道折痕

> 想明白的瞬间：第二次折到前方时，第一道折痕在身后重新变成纸墙。落下高板不等于被困。

### 1.1 布局

```text
                         北 +Z
                     ┌───────X_f1───────┐
                     │ X (12,0,12)      │
                     └──窄南窗──────────┘
                              :
                     ┌─北窗──────P_f2───┐
┌────H────┐          │ P (12,0,0)        │
H_f1     东窗  ... 西窄窗              P_f1 高 1.6
└─────────┘          └───────────────────┘
  (0,0,0)             P 的东、北两板可同时入镜
```

外包围约 20.5×4.5×20.5；H 与 P 外墙间 3.5 m，P 与 X 同为 3.5 m。

### 1.2 房间

| 房间 | 原点 | 尺寸 | 窗 | 用途 |
|---|---|---|---|---|
| H | (0,0,0) | 8×4×8 | E / 0 / 0.8 / 3×2.4 | 出生，只看见 P 高板 |
| P | (12,0,0) | 8×4×8 | W / 0 / 0.8 / 0.6×2.4；N / −2 / 0.8 / 2×2.4 | 高板落地、发现 X、换折痕 |
| X | (12,0,12) | 8×4×8 | S / −2 / 0.8 / 0.6×2.4 | 出口；远墙板隔玻璃可见 |

### 1.3 Socket 与初始状态

| Socket | 面 / offset / elevation | 类别、出发 | 初始发现 | 初始连接 |
|---|---|---|---|---|
| H_f1 | W / 0 / 0 | LowWall，是 | 进入 H | 无 |
| P_f1 | E / 0 / 1.6 | HighWall，否 | H 东窗注视 | 无 |
| P_f2 | N / 2 / 0 | LowWall，是 | 进入 P | 无 |
| X_f1 | N / 0 / 0 | LowWall，是 | P 北窗注视 | 无 |

本节及后文 Socket 表省略 `Socket_` 前缀。出生脚位 (0,0,−1.5)，朝东；EXIT 底面中心 X 局部 (0,0,0)，尺寸 2×1.5×2。所有板初始密封，无箱子和固定装置。

### 1.4 视线表

`V` = CLAIM visible；`—` = GUARD hidden；`·` = 进入本房间即发现；`A` = AMBIGUOUS。

| 所在房间 | H_f1 | P_f1 | P_f2 | X_f1 |
|---|---|---|---|---|
| H | · | V | — | — |
| P | V | · | · | V |
| X | — | A | V | · |

依赖的两条发现均为 V。X→P_f1 的 A 只在到达终点后出现，P_f1 此时早已发现；任何解都不依赖它。没有用 A 允许开局抄近路。

| 关键发现 | 世界眼位 | 方向 | CLAIM 清晰射线占比 |
|---|---|---|---|
| H→P_f1 | (−3.64,1.65,−1.64) | (0.99,0.01,0.13) | 14% |
| P→X_f1 | (8.36,1.65,−3.64) | (0.13,−0.05,0.99) | 5% |

比例是网格中通过的眼位与目标点组合，不是玩家成功率。窄窗需要靠近观察，正对另一房的纸墙，不露外部场景。

### 1.5 主解

1. H 从东窗发现 P_f1。先看见才进入目标列表。
2. `fold H_f1 P_f1`，穿过 H_f1，从 P_f1 出来并落地。门槛 1.6 m，高于 1.1 m 跳跃顶点，不能从地面跳回。
3. P 北窗发现 X_f1。移到 P 西南侧，建议世界脚位 (8.75,0,−3)。从该点对准北板 P_f2 时，东侧旧板 P_f1 与它约相差 32°，默认 80° 视野可容纳两者。
4. `fold P_f2 X_f1`。P_f1 与 H_f1 合上；P_f2 打开。玩家已经远离旧门洞，不会占住关门体积。走 P_f2 到 X，上 EXIT。

“关上”可在源板瞄准方向的右侧看到，也由折纸声和扫描器只剩一条折痕确认。运行时图在确认时关闭旧膜，新膜经过 0.5 s 才开放；不依赖旧门保持通行。

### 1.6 替代解、错误与恢复

| 行为 | 结果 | 恢复 |
|---|---|---|
| P 将 P_f2 折到 H_f1 | 可以回出生房；多绕路 | X 已发现，在 H 折到 X；相对主解 +2 动作 |
| P 将 P_f1 与 P_f2 自折 | 低板可以把人送回本房间高板 | 落地后重建 P_f2↔X_f1 |
| 折错目标但未穿越 | 当前折痕被替换 | 重新选 X，不需 Reset |
| 占住要合上的门洞 | 运行时拒绝，图不变；求解器忽略此占用 | 走离门洞再确认 |

**全部致命入口：空。** 基线 12 状态、0 死状态、death frontier `[]`。所有绕路都能重建低板出口。禁止最后一对折痕仍可绕回 H，说明本关教“容量”，没有强制固定操作顺序。

### 1.7 无文字教学、系统与 lead 验收

| 教学点 | 场景手段 |
|---|---|
| 先看见，才能折过去 | H 仅有一块已发现的本地板，东窗框出 P 高板 |
| 高板只进不出 | 到达后落地，旧板在跳跃范围之外；另一低板仍在 |
| 同时只有一道 | 第二次确认时同屏看到旧板合上、低板打开 |

所需系统：FOLD、注视发现、四类门、容量替换、占用拒绝、Reset。lead 需生成后验证主解 2 次 fold、2 次 traverse，确认观察位能看见合板；从地面连续跳跃不能回到 P_f1；Reset 清除所有折痕。

## 2. T2 — SELF-FOLD / 自折

> 想明白的瞬间：脚下和高墙上的板属于同一房间，折在一起就能升到窗边。

### 2.1 布局、房间与固定装置

```text
俯视（L 东侧整条实心台地）             剖面（沿 X）
                  X (3.5,3.2,13)        y=8  ┌────────────────┐
                  南窗 → 北板                │             高窗│
                    :                   5.6  │          ┌高板┐│
        ┌────────北高窗─┐               3.4  │          └────┘│
 S      │ L 地面  │台地 │               3.2  │        ┌───────┤
(-12,0,0) 西窗    │     高板                 │        │台地实心│
        │地舱口   │     │               0    └─地舱口─┴───────┘
        └─────────┴─────┘                  x=-5     2        5
```

| 房间 | 原点 | 尺寸 | 窗 | 用途 |
|---|---|---|---|---|
| L | (0,0,0) | 10×8×10 | N / 3.5 / 4.8 / 2×1.6；W / 2 / 1 / 2×2 | 地面找电梯；东台地发现出口 |
| S | (−12,0,0) | 8×4×8 | 无 | 可恢复旁室；L 西窗看的是 S 外侧板 |
| X | (3.5,3.2,13) | 6×4×6 | S / 0 / 0.8 / 3×2.4 | 高位出口房 |

唯一固定装置 `Ledge_L`：Block，L 局部中心 (2.75,1.6,0)，尺寸 4.5×3.2×10。占据 x∈[0.5,5]、y∈[0,3.2]、z∈[−5,5]（2026-11-10 由 3 m 加宽，见 §2.4），没有可从地面逐级跳上的台阶。整关外包围约 23×8.5×21.5。

### 2.2 Socket 与初始状态

| Socket | 面 / offset / elevation（舱口另列 offsetZ、up） | 类别、物理出发条件 | 初始连接 |
|---|---|---|---|
| L_f1 | Floor / −2；offsetZ=−2，up=South | FloorHatch，从地面跌入 | 无 |
| L_f2 | E / −2 / 3.4 | HighWall；地面不能到，台地上仅高 0.2 m | 无 |
| L_01 | W / −3.6 / 1.6，Fixed | HighWall，回程只到达，无台地 | ↔S_01 |
| S_f1 | E / 2 / 1.6 | HighWall，S 地面不能返回 | 无 |
| S_01 | S / 0 / 0，Fixed | LowWall | ↔L_01 |
| X_f1 | N / 0 / 0 | LowWall | 无 |

出生脚位 (0,0,−3)，朝北。进入 L 发现三块本地 Socket；西窗能发现 S_f1；X_f1 初始未发现。没有 authored `discovered=true`。EXIT 为 X 局部 (0,0,0)，尺寸 2×1.5×2。

### 2.3 视线与高台检查

| 位置 | S_f1 | X_f1 | 结论 |
|---|---|---|---|
| L 地面 CLAIM / GUARD | visible | hidden / hidden | 地面、跳跃、高门回落眼位不能提前发现 X |
| L 东台地，眼高 4.85 | 已可发现 | **visible** | 唯一非终点的出口发现区域 |
| S | 本地 | hidden | 不能从旁室绕过高窗 |
| X | hidden | 本地 | 终点 |

地面复用原版眼位网格：CLAIM y=1.65；GUARD y=1.65/2.2/2.75/3.3，包含开门凹槽及所有膜打开的保守情况。X 最高瞄准点世界 y=5.6；从最远地面眼位到 X 北板的直线，在 L 北墙处仍低于 4.8 m 窗台。高台用 x=2.36…4.64、z=−4.64…4.64 的可站立网格、站立眼高 4.85 复算。

```text
floor X claim/guard: False False
ledge X claim/guard: True True
CLAIM witness eye=(2.36,4.85,-4.64)
direction=(0.03200842,-0.00360997,0.99948108)
clear-ray share=0.37613053613053615
```

西窗→S_f1 的见证为眼位 (−4.64,1.65,0.86)，方向 (−0.84,0.03,0.54)，清晰组合 28%。所有主解发现均有 CLAIM 见证，不借用 AMBIGUOUS。独立 `physical_model.py` 会列 S→L_f1、S→L_f2 为 A：GUARD 可以经打开的 S 固定门看到 L 的窗；两块板在开局 L 已发现，因此不参与任何新发现，也不影响恢复证明。`solve.py` 对无窗的 S 不采样远端发现。

### 2.4 高板到达与台地的运行时一致性

已阅读 `DoorTraversalSolver.cs` 的 `DoorFrame`、`Solve`、`GetExitBox`，以及 `DoorTraversalController.TryTriggerRoom`：

- 类别按**房间地面**算，因此 L_f2 仍是 HighWall；运行时触发只检查实际越过门洞、连接、供电、武装和身体通过规则，没有用 HighWall 枚举禁止离开。站上台地后可以跳过相对 0.2 m 的门槛。
- 地舱口→墙板不保持重力，走 gravity-first。以胶囊高 1.8、半径 0.35 代入，东墙内表面 x=5，墙出口把胶囊中心放 x=4.5，脚底至少 y=3.41。台地顶 y=3.2，落差仅 0.21。
- 门槛下方留 0.2 m，Block 不进入 DoorTriggerZone；出口盒缩小后最低 y=3.45，和台地顶仍差 0.25 m，不会被判 `ExitBlocked`。
- ~~0.21 m 自由落下约 0.207 s。即按 WALL 出口最大 8 m/s，水平位移约 1.66 m，从 x=4.5 落到 x≈2.84；距台地内沿 x=2 仍 0.84 m，大于胶囊半径。正常走入舱口速度更低。~~
- **2026-11-10 修正（逐帧实测）**：上面低估了两项。①舱口横向位置经刚性映射变成墙出口的**高度**（"头在门洞内"夹紧），脚底在 3.41–3.8 之间，最坏落差 0.6 m、空中 0.35 s、水平 2.7 m；②落地时仍是 8 m/s，地面减速 40 m/s² 还要滑约 0.75 m。原 x∈[2,5] 时 8 m/s 到达会落在边沿后滑下台地（实时和 60 fps 都会；旧测试只检查落地那一帧）。台地向西加宽到 x=0.5：最坏情况（60 fps）停在 x≈1.0。8 m/s 只在从台地跳进 L_f1 时出现。
- 到达后沿台地向西移到 x≈3.5 再发动第二次 FOLD，清出旧板的占用体积；重新打开后跳 0.2 m 过门。另一可行做法是看见 X 后下台地，用 L_f1 去 X。

这些是静态几何与运动上界检查，尚未做逐帧胶囊扫掠。lead 必测：不按移动键落脚成功、最大出门速度仍留在台地、离开门洞后可关板、台地向外跳能穿越 L_f2。

### 2.5 主解

1. 地面看到高窗和台地，普通跳跃够不到；自折 `L_f1↔L_f2`。
2. 从地板舱口跌入，从本房间的东墙板出来，落在台地。没有离开 L。
3. 沿台地走到北窗，注视 X_f1，首次发现出口。
4. 离开旧洞占用区，`fold L_f2 X_f1`，自折电梯关闭。跳上相对台地 0.2 m 的门槛，到 X。

### 2.6 替代解、全部错误与恢复

| 行为 | 结果 | 恢复 |
|---|---|---|
| 用 L_f1 折到 S_f1 并进入 S | 落地后不能跳回 S 高板，但有低 Fixed 出口 | 走 S_01→L_01，落回 L 地面，重建自折；无 Reset |
| 在 S 里改折它的高板 | 可以改图，无法从高板离开 | Fixed 回程不受 FOLD 影响，仍可回 L |
| 上台地前只折高板到 S | 地面没有可用通路 | 重建 L_f1↔L_f2 |
| 上台地后掉回地面，未看见 X | 失去高度 | 重建电梯再上去 |
| 发现 X 后掉回地面 | 发现信息保留 | 直接折 L_f1→X_f1；不必再乘电梯 |
| 占住高板时想改折它 | 请求拒绝，图不变 | 走到 x≈3.5 后再确认 |

**全部致命入口：空。** 区域模型 37 状态、0 死状态、death frontier `[]`。L_01 回落线 z=−3.6，避开地舱口 z∈[−3.1,−0.9]，不会刚回 L 就再次落入通向 S 的折痕。S 的固定出口不被 FOLD 容量清掉；禁止电梯对时无解，证明 S 不能替代同房间电梯。

### 2.7 求解器限制与补充证明

原版 `solve.py` 把整个 L 当成一个地面区域，不采高台眼位，而且一律将 L_f2 判不可出发。因此其真实输出是 **9 状态、不可解**；不能将这个数字写成通过。

§4.3 的临时适配只在 Python 进程内给状态增加 `zone`（0 地面、1 台地），复用同一份游戏 JSON、几何遮挡、图规则、出口盒、BFS 和 forbid。只有穿越到 L_f2 才获得台地视线；只在台地允许从 L_f2 离开。它没有修改求解器文件。台地走下地面按房间抽象视为免费，所以“台地发现后从地板折走”和“台地板直接折走”同为 4 动作。这项简化不会允许玩家在第一次登台前看见 X。

补充模型最短 4 动作，共 4 条：自折可以从任一块本地板发起，最后可从台地板走或下楼从地板走。四条都必须完成一次 `traverse L_f1→L_f2`。此处为**区域补充证明和手算落脚**，不是 Unity 通关证书。

### 2.8 无文字教学与系统

| 教学点 | 场景手段 |
|---|---|
| 同房间 Fold 可以换高度 | 地板板、高板和台地在同一大厅内可见 |
| 高度改变发现范围 | 地面只有高窗的下方纸墙，登台后窗框正对出口板 |
| 绕路能回来 | S 到达后，低 Fixed 门就在可走地面；高板在头顶 |

无新运行时系统。依赖同房间 Fold、gravity-first 墙出口、Block 台地、Fixed 回程和高窗发现。lead 的重点是台地穿越与脚底落点，而不是修改 HighWall 分类规则。

## 3. T3 — TWO TICKETS / 两张票

> 想明白的瞬间：先把往返钥匙室的红门连好，回程不用花掉折痕；再把唯一折痕换到出口门前。K 的高位隔舱不是取钥匙的入口。

### 3.1 布局

```text
                                  +Z 北
                           ┌──V_f1──┐       ┌──────────┐
                           │ V       V_01===X_01      │
                           └─南窗────┘       │    X     │
                                :            └──────────┘
┌──H───┐      ┌──────R──────┐  ┌──北窗─────┐
H_f1  东窗 ...西窗          东窗 西窗    K_01
└──────┘      │          R_f1│  │ K 箱→压板 │
              └─R_01────────┘  └───────────┘
H (0,0,0)      R (12,0,0)      K (24,0,0)

K 上方另有封闭隔舱 T，原点 (24,5,0)，只有西墙 K_f1 高板。
R 高窗看见 K 红门，也看见上层 K_f1；二者颜色、门槛高度不同。
V (24,0,12)；X (36,0,12)。=== 是固定传送连接，不是物理连廊。
```

### 3.2 房间、装置、箱子

| 房间 | 原点 | 尺寸 | 窗 | 用途 |
|---|---|---|---|---|
| H | (0,0,0) | 8×4×8 | E / 0 / 0.8 / 3×2.4 | Fold 入 R |
| R | (12,0,0) | 8×8×8 | W / 0 / 0.8 / 3×1.6；E / 2 / 0.8 / 1.6×6.4 | 红门往返 K；保留 Fold 作末段 |
| K | (24,0,0) | 8×4×8 | W / 0 / 0.8 / 3×2.4；N / 0 / 0.8 / 3×2.4 | 箱子压板；唯一非终点的 V_f1 发现房 |
| T（K 上层隔舱） | (24,5,0) | 8×4×8 | 无 | Fold 错入口，落地后无出口 |
| V | (24,0,12) | 8×4×8 | S / 0 / 0.8 / 3×2.4 | Fold 到达，走供电门 |
| X | (36,0,12) | 8×4×8 | 无 | EXIT |

外包围约 44.5×9.5×20.5；K 顶外面与 T 地板外面之间留 0.5 m，房间碰撞壳不重叠。

`Tray_K`：Floor，中心 (0,0,2)，inner=1.6、rim=0.1、depth=0.06；`Plate_K.powers=[Socket_X_01]`。Box_K 边长 1，初始底面中心 K 局部 (0,0,−1)。沿 +Z 推 3 m 到中心 (0,0.5,2)，覆盖地面压板；最高只需越过 0.06 m 框边，低于箱子 0.1 m 越槛上限。托盘四边在 x∈[−0.9,0.9]、z∈[1.1,2.9]，离红门出口盒很远。箱子不随玩家过门，初始位置不与托盘包围盒重叠。

压板朝向 +Y，符合 `PressurePlateMath.IsFloorFacing`。玩家站压板不能替代箱子：离开检测区后 0.1 s 断电，到 K 东门还有数米路，再经过 R、Fold、V 才到出口；不会靠防抖时间抢过去。

### 3.3 Socket 与初始状态

| Socket | 房间、面 / offset / elevation | kind；类别 | 初始连接 / 电 |
|---|---|---|---|
| H_f1 | H，S / 0 / 0 | Fold；LowWall | 密封；常供电 |
| R_f1 | R，E / −2 / 0 | Fold；LowWall | 密封；常供电 |
| R_01 | R，S / −2 / 0 | Reconfigurable；LowWall | 未连；有电 |
| K_01 | K，E / 0 / 0 | Reconfigurable；LowWall | 未连；有电 |
| K_f1 | **T**，W / 0 / 1.6（世界门槛 6.6） | Fold；HighWall | 密封；常供电 |
| V_f1 | V，N / 0 / 0 | Fold；LowWall | 密封；常供电 |
| V_01 | V，E / 0 / 0 | Fixed；LowWall | ↔X_01；有电 |
| X_01 | X，E / 0 / 0 | Fixed；LowWall | ↔V_01；**powered=false**，由 Plate_K 控制 |

出生脚位 (0,0,−1.5)，朝北；开局只发现 H 本地板及通过 H 窗注视的 R_f1。初始无折痕。EXIT 为 X 局部 (0,0,0)，尺寸 2×1.5×2。没有给目标预设 discovered。

### 3.4 视线表

以下为最终 JSON 的 CLAIM / GUARD 分类；所有没列入 V 或 A 的远端 Socket 均为 hidden。

| 所在房间 | visible | AMBIGUOUS | 对解的影响 |
|---|---|---|---|
| H | R_f1 | K_01 | H 没有红门，无法用 K_01 的条件视线跳过 R；R 中 K_01 有无条件见证 |
| R | H_f1、K_01、K_f1、V_01 | 无 | V_01 是 Fixed，不能连；V_f1 仍 hidden |
| K | R_f1、V_f1、V_01 | R_01 | R_01 在进入 R 时已发现；不依赖这条 A |
| T | 无 | 无 | 无可出发板，也无新发现 |
| V | R_01、K_01 | 无 | 均早已发现 |
| X | 无 | 无 | 终点 |

| 主解所需发现 | 世界眼位 | 方向 | CLAIM 清晰组合 |
|---|---|---|---|
| H→R_f1 | (−3.64,1.65,−1.64) | (1.00,−0.05,0.03) | 42% |
| R→K_01 | (8.36,1.65,1.86) | (1.00,−0.05,−0.05) | 15% |
| R→K_f1（诱饵可读性） | (8.36,1.65,1.86) | (0.91,0.40,−0.07) | 18% |
| K→V_f1 | (21.36,1.65,−3.64) | (0.16,−0.05,0.99) | 47% |

H→K_f1、H→V_f1、R→V_f1 均 hidden；不存在跳过 K 直接看见最后 Fold 入口的最短捷径。两个 A 不负责解锁任何必要目标；§4.4 还把它们全部视为 visible 再解，核对保守处理没有掩盖捷径或第二类死局。

### 3.5 主解

1. H 窗发现 R_f1，`fold H_f1 R_f1`，穿入 R。
2. R 东窗看见 K 的低红门 K_01 和高 Fold 板 K_f1。选择红门路线：`connect R_01 K_01`。
3. 经 R_01 到 K_01；在 K 将 Box_K 推上 Plate_K，X_01 供电。K 北窗发现 V_f1。
4. **直接沿仍然相连的 K_01 回 R_01**，不用重新连接。
5. 清出 R_f1 洞口占用区，`fold R_f1 V_f1`，H↔R 合上，红门 K↔R 不变。穿到 V，再走初始连接 V_01→X_01，上 EXIT。

唯一最短解为 9 动作：2 fold、1 connect、1 box、5 traverse。所有主解墙门映射重力兼容。几何中没有高位 EXIT 平台，进入 X 后可以在平地走到目标垫。

### 3.6 替代解与完整致命入口

| 分类 | 行为 | 结果 / 恢复 |
|---|---|---|
| **唯一致命家族** | 从任意可出发 Fold 板折入 **K_f1 并穿越** | 落入 K 上层 T。T 没有红门和低 Fold 板，唯一板门槛 1.6 m；跳不回。只能 Reset |
| 同一家族，R | `traverse R_f1→K_f1` | 最早第 4 动作；4 个 live→dead 转移 |
| 同一家族，绕回 H | `traverse H_f1→K_f1` | 最早第 5 动作；4 个转移 |
| 同一家族，V | `traverse V_f1→K_f1` | 最早第 9 动作；2 个转移 |
| 可恢复 | 折向 K_f1，但尚未穿入 | 改折回已发现的 R/H/V，不致命 |
| 可恢复 | 在 K 前后改连 R_01、K_01，或先回 H | 红门都已发现；在有红门的房间重建 R↔K，再继续；没有隐藏桥被永久烧掉 |
| 可恢复 | 未压板就回 R、到 V | X 离线；V 的低 Fold 板能折回 R，红门回 K 推箱 |
| 可恢复 | 把箱子推离 Plate_K | 供电关闭，但 K 红门不受它控制；返回 K 重新推上 |
| 可恢复 | 从 R 折回 H，或重复进入 K | 已发现信息保留，重新建立下一段即可；增加动作 |

所有 10 个死状态都在 `Room_T`；frontier 恰为上表 3 行，共 10 个转移。没有“改红门烧桥”“到 V 没电被困”等第二类死亡。`--forbid fold:K_f1` 后 24 状态、0 死状态、同一条最短 9 动作解，直接隔离出唯一致命家族。Reset 恢复 H、箱子初位、V_01↔X_01、X 离线、无折痕。

### 3.7 无文字教学、系统与 lead 验收

| 教学点 | 场景手段 |
|---|---|
| CONNECT 留住回程 | 回到 K 门前时红膜仍亮；原路即可回 R |
| Fold 容量与红门连接独立 | R 第二次 Fold 合掉 H 的纸板，K 的红膜仍开着 |
| 选入口也要看落点 | R 高窗同时框出低红门与无台地的高橙板；进入高隔舱后旧板留在头顶 |
| 箱子持续供电 | 推上地面板，扫描器 X_01 由离线变为有电；玩家离开后仍保持 |

所需系统：已有 CONNECT/FOLD 分离、箱子 0.1 m 越槛、地面压板跨房供电、Fixed 连接、Reset；不需新规则。lead 必测主解日志 2 fold / 1 connect / 5 traverse；箱子越过 0.06 m 框后稳定压板；T 内无法跳回高板；对 3 类起点逐一走致命路线再 Reset。

**待 lead 决策**：是否接受 K 分舱后的教学含义。当前 JSON 严格满足“一类 Fold 误入 K 的致命路线”和持久回程主解；它不能证明原概念中“只有因为折痕容量 1 所以回不来”，该叙述与冻结规则相矛盾。

## 4. 可复现命令与输出

全部在仓库根目录执行。系统 `python3` 缺 numpy，本机实际使用 `/opt/miniconda3/bin/python3`；其他机器换成带 numpy 的 Python。`PYTHONDONTWRITEBYTECODE=1` 只避免生成缓存。未使用搜索 cap。CLI 带不可解 forbid 时退出码 **3 是预期结果**。

### 4.1 原版 CLI

```bash
export PYTHONDONTWRITEBYTECODE=1
PY=/opt/miniconda3/bin/python3
$PY Tools/LevelSolver/solve.py Documentation/GDD/c3/Level_C3_T1_FirstCrease.json --forbid fold --forbid fold:H_f1:P_f1 --forbid fold:P_f2:X_f1 --json /tmp/c3t1.json
$PY Tools/LevelSolver/solve.py Documentation/GDD/c3/Level_C3_T2_SelfFold.json --forbid fold --json /tmp/c3t2.json
$PY Tools/LevelSolver/solve.py Documentation/GDD/c3/Level_C3_T3_TwoTickets.json --forbid connect --forbid fold --forbid box --forbid fold:K_f1 --json /tmp/c3t3.json
$PY Tools/LevelSolver/physical_model.py Documentation/GDD/c3/Level_C3_T1_FirstCrease.json
$PY Tools/LevelSolver/physical_model.py Documentation/GDD/c3/Level_C3_T2_SelfFold.json
$PY Tools/LevelSolver/physical_model.py Documentation/GDD/c3/Level_C3_T3_TwoTickets.json
```

T1 输出摘要（省略重复的人工复核提示）：

```text
start=Room_H goal=Room_X states=12
solvable=True shortest=4 shortest-solutions=1
  #1: fold H_f1 P_f1 | traverse H_f1->P_f1 | fold P_f2 X_f1 | traverse P_f2->X_f1
dead-states=0
death_frontier=[]
--forbid fold: states=1 solvable=False shortest=None shortest-solutions=0 dead-states=1
--forbid fold:H_f1:P_f1: states=1 solvable=False shortest=None shortest-solutions=0 dead-states=1
--forbid fold:P_f2:X_f1: states=10 solvable=True shortest=6 shortest-solutions=1 dead-states=0
  #1: fold H_f1 P_f1 | traverse H_f1->P_f1 | fold P_f2 H_f1 | traverse P_f2->H_f1 | fold H_f1 X_f1 | traverse H_f1->X_f1
```

T2 **原版**输出摘要：

```text
start=Room_L goal=Room_X states=9
solvable=False shortest=None shortest-solutions=0
dead-states=9
death_frontier=[]
--forbid fold:
start=Room_L goal=Room_X states=1
solvable=False shortest=None shortest-solutions=0
dead-states=1
```

原版没有出口眼位，初始即为“死状态”，所以空 frontier 在这里不代表关卡没有错误。无致命错误结论来自区域模型与几何恢复检查。

T3 输出摘要（省略重复的占用复核提示，未省略 frontier）：

```text
start=Room_H goal=Room_X states=47
solvable=True shortest=9 shortest-solutions=1
  #1: fold H_f1 R_f1 | traverse H_f1->R_f1 | connect R_01 K_01 | traverse R_01->K_01 | box Box_K start->plate | traverse K_01->R_01 | fold R_f1 V_f1 | traverse R_f1->V_f1 | traverse V_01->X_01
dead-states=10
  death frontier: step 4 in Room_R: traverse R_f1->K_f1 (4 transitions; state 5->10)
  death frontier: step 5 in Room_H: traverse H_f1->K_f1 (4 transitions; state 6->11)
  death frontier: step 9 in Room_V: traverse V_f1->K_f1 (2 transitions; state 35->33)
--forbid connect: states=8 solvable=False shortest=None shortest-solutions=0 dead-states=8
--forbid fold: states=1 solvable=False shortest=None shortest-solutions=0 dead-states=1
--forbid box: states=29 solvable=False shortest=None shortest-solutions=0 dead-states=29
--forbid fold:K_f1: states=24 solvable=True shortest=9 shortest-solutions=1 dead-states=0
```

三个不可解实验的 frontier 都是空（初始不可解）；禁 K_f1 实验的 frontier 也是空（所有可达状态均可解）。原版的两个视线警告已完整解释于 §3.4。所有 Fold 都有“occupancy ignored”人工复核标记；T1 第二次折叠额外标记关闭到达板。T2 还标记 gravity-first 落脚，见 §2.4。

### 4.2 旧 JSON 检查器的范围

```bash
/opt/miniconda3/bin/python3 Tools/LevelSolver/check_level_json.py Documentation/GDD/c3/Level_C3_T*.json
```

原样结果三关均为 `unknown kind`，分别在 H_f1、L_f1、H_f1 停止。该检查器仅接受 Fixed/Reconfigurable，也不认识 FoldPanelSpotted/Fold，README 已说明不是第 3 章 schema validator。没有为使旧检查器变绿而破坏游戏 JSON，也没有改检查器。

下面只在内存中把 Fold 映为旧检查器认识的 Fixed、去掉它不认识的提示，检查它确实覆盖的房间/门/窗/出生点/目标/初始连接几何；不是 FOLD 规则验收。

```bash
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 - <<'PY'
import copy, glob, json, sys
sys.path.insert(0, 'Tools/LevelSolver')
import check_level_json as c
for p in sorted(glob.glob('Documentation/GDD/c3/Level_C3_T*.json')):
    a = copy.deepcopy(json.load(open(p)))
    for r in a['rooms']:
        for d in r['doors']:
            if d['kind'] == 'Fold': d['kind'] = 'Fixed'
    a['hints'] = [h for h in a['hints'] if h['on'] != 'FoldPanelSpotted']
    print(p, c.check(a))
PY
```

```text
Level_C3_T1_FirstCrease: Room_H, warnings=[]
Level_C3_T2_SelfFold: Room_L, warnings=[]
Level_C3_T3_TwoTickets: Room_H, warning=Level has objects (boxes): not part of wing B.
```

最后一条是旧 B 翼要求，不是本工单错误。另逐项按 `LevelLayout.Validate` 检查了：唯一 ID；Fold 尺寸/电/通过规则；能力与提示；初始 Fold 数和端点；Block/Tray 整体在室内；fixture 不碰 DoorTriggerZone；箱子初位与 fixture 不重叠；电源只指向真实且非 Fold/Cut 的 Socket。以 `physical_model` 的门框坐标和 numpy 严格 AABB 交叠复算三关均 PASS。未调用 C# `Validate`，最终仍需 lead 在 Unity 用原始 JSON 验证。

### 4.3 T2 区域适配与高台视线的完整复现

以下代码仅存在于命令和本文中，不写入求解器或游戏 JSON。`zone` 不进入游戏 schema。静态视线先由同一 `physical_model` 计算；高台点均处于实际 Block 顶面之上。

```bash
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 - <<'PY'
import sys, numpy as np
from collections import namedtuple
sys.path.insert(0, 'Tools/LevelSolver')
from solve import Level, State, analyze, report
P = 'Documentation/GDD/c3/Level_C3_T2_SelfFold.json'
base = Level(P)
hall = base.rooms['Room_L']; panel = base.doors['Socket_X_f1']
m = base.physical
print('floor X claim/guard:', m.visible(hall,panel,False), m.visible(hall,panel,True))
original = hall.eye_points
xs = np.unique(np.r_[np.arange(2.36,4.65,.25),4.64])
zs = np.unique(np.r_[np.arange(-4.64,4.65,.25),4.64])
hall.eye_points = lambda guard: np.array([(x,y,z) for x in xs for z in zs
    for y in ([4.85,5.4,5.95] if guard else [4.85])])
print('ledge X claim/guard:', m.visible(hall,panel,False,True), m.visible(hall,panel,True))
hall.eye_points = original
RegionalState = namedtuple('RegionalState', State._fields+('zone',))
class Regional(Level):
    def enter(self, st):
        if not hasattr(st,'zone'): st = RegionalState(*st,0)
        return super().enter(st)
    def traversable(self, st, a, b, body='player', size=0, moving_box=None):
        door = self.doors[a]
        if st.room == 'Room_L' and st.zone == 1 and a == 'Socket_L_f2':
            original = door.departable
            door.departable = lambda pose=None: True
            try: return super().traversable(st,a,b,body,size,moving_box)
            finally: door.departable = original
        return super().traversable(st,a,b,body,size,moving_box)
    def moves(self, st):
        for mv, ns in super().moves(st):
            zone = st.zone
            if mv[0] == 'traverse':
                zone = int(ns.room == 'Room_L' and mv[2] == 'Socket_L_f2')
            if ns.room != 'Room_L': zone = 0
            ns = ns._replace(zone=zone)
            if zone: ns = ns._replace(discovered=ns.discovered|{'Socket_X_f1'})
            yield mv, ns
r = Regional(P)
for spec in (None, 'fold', 'fold:L_f1:L_f2'):
    print('REGIONAL', spec or 'baseline')
    report(analyze(r, forbid=spec))
PY
```

实际输出摘要：

```text
REGIONAL baseline
start=Room_L goal=Room_X states=37
solvable=True shortest=4 shortest-solutions=4
  #1: fold L_f1 L_f2 | traverse L_f1->L_f2 | fold L_f1 X_f1 | traverse L_f1->X_f1
  #2: fold L_f1 L_f2 | traverse L_f1->L_f2 | fold L_f2 X_f1 | traverse L_f2->X_f1
  #3: fold L_f2 L_f1 | traverse L_f1->L_f2 | fold L_f1 X_f1 | traverse L_f1->X_f1
  #4: fold L_f2 L_f1 | traverse L_f1->L_f2 | fold L_f2 X_f1 | traverse L_f2->X_f1
dead-states=0
death_frontier=[]
REGIONAL fold
start=Room_L goal=Room_X states=1
solvable=False shortest=None shortest-solutions=0
dead-states=1
REGIONAL fold:L_f1:L_f2
start=Room_L goal=Room_X states=7
solvable=False shortest=None shortest-solutions=0
dead-states=7
```

两个 forbid 的初始都不可解，因此 frontier 为空。四条最短解都包含电梯穿越，没有旁室替代路线；37 个基线状态全部存活，S 绕路不致命。

### 4.4 T3 非关键 AMBIGUOUS 的保守性检查

```bash
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 - <<'PY'
import sys
sys.path.insert(0, 'Tools/LevelSolver')
from solve import Level, analyze, report
p = 'Documentation/GDD/c3/Level_C3_T3_TwoTickets.json'
class Permissive(Level):
    def visible(self, rid, poses):
        v = super().visible(rid, poses)
        extra = {'Room_H': {'Socket_K_01'}, 'Room_K': {'Socket_R_01'}}
        return v | extra.get(rid, set())
report(analyze(Permissive(p)))
PY
```

```text
start=Room_H goal=Room_X states=47
solvable=True shortest=9 shortest-solutions=1
  #1: fold H_f1 R_f1 | traverse H_f1->R_f1 | connect R_01 K_01 | traverse R_01->K_01 | box Box_K start->plate | traverse K_01->R_01 | fold R_f1 V_f1 | traverse R_f1->V_f1 | traverse V_01->X_01
dead-states=10
  death frontier: step 4 in Room_R: traverse R_f1->K_f1 (4 transitions; state 5->10)
  death frontier: step 5 in Room_H: traverse H_f1->K_f1 (4 transitions; state 6->11)
  death frontier: step 9 in Room_V: traverse V_f1->K_f1 (2 transitions; state 35->33)
```

## 5. 交接给 lead

| 关卡 | 转折保留情况 | 可达状态 / 最短 | 致命家族 | forbid |
|---|---|---|---|---|
| T1 | 保留高板落下和旧折痕合上 | 12 / 4，唯一最短 | 0 | fold、首段折痕不可解；禁末段仍可绕路，6 动作 |
| T2 | 保留同房间电梯与高窗发现 | 区域补充 37 / 4，4 条；原版 9 / 不可解 | 0（区域模型） | fold、自折对均不可解 |
| T3 | 保留持久红门往返和末段 Fold；致命因果改为 K 分舱高板 | 47 / 9，唯一最短 | 1（3 行 frontier） | connect、fold、box 均不可解；禁诱饵板仍 9 动作且无死局 |

验收前未决项：T2 逐帧落脚、武装和台地起跳；T3 接受分舱后的教学含义及箱子越槛接触；三关原始 JSON 的 Unity Validate、实际视觉发现和时长。不能把静态几何检查或区域模型写成已通过 Unity。
