# NULL SPACE — 第 3 章翼 C 详细设计 v0.2

| 字段 | 内容 |
|---|---|
| 分组 | C：SCISSORS，C-1 MEASURE TWICE / C-2 PAPER WEIGHT |
| 日期与状态 | 2026-11-08；JSON 草案、离线求解完成；未运行 Unity、未生成场景、未计时试玩 |
| 基线 | `CLAUDE.md`、`Levels_C3_v0.1.md` §翼 C、`Ch3_Mechanics_Contract.md` 冻结规则；详设结构参照 `Levels_C1B_v0.1.md` |
| 交付 | 本目录两份游戏 JSON、本文件；`Tools/LevelSolver/levels/` 两份同名 `.solver.json` 箱子点位表 |
| 证明范围 | 常规求解器完整穷举；关键发现视线为 CLAIM `visible`；C-2 自动坠箱按本文手工转移表复核。均不等于 Unity 碰撞与可玩性认证 |

## 0. 共用规则与验证口径

### 0.1 动词、尺寸与代价

两关均为 `abilities = {scan:true, rotate:false, connect:false, fold:true, cut:true}`。箱子推行沿用已有移动交互，不增加能力字段。全部房间封顶、不可旋转、重力 `(0,-1,0)`，墙厚 0.25 m，门洞净宽高均为 2.2 m；没有光束、感光板或天窗。窗只面向本关其他房间，未安排外部场景揭示。

`maxActiveFolds = 1`，两关各只有两块折痕板。C-1 的箱子留在上层，`objectTraversal:false`；C-2 的箱子必须穿折痕，`objectTraversal:true`。Cut 是真实物理开口，即使 `objectTraversal:false`，剪口仍允许箱子穿过；C-1 用实体矮坎挡箱，不能靠该开关保护箱子。

地板顶面为房间原点。上层地板世界 y=4，下层地板 y=0。上下紧贴的下层净高必须为 **3.5 m**：上层地板中面 y=3.875，下层天花板中面 y=3.625，沿法向相隔 0.25 m；两者外表面同在 y=3.75。不能给上下两间都填 4 m 净高。

玩家走速 4 m/s、跳跃顶点 1.1 m、可登台面 ≤1.0 m；箱子边长 1 m，推速 2 m/s。下层即使站上箱子，脚底最高约 y=2.1，仍到不了 y=4 的上层地板。下层无折痕板，不能用 FOLD 脱困。

C-1 仅放 `CutLineSpotted → Cut`，首次引入剪。C-2 显式放 `LevelStart → Scan`，避免空 hints 回退旧默认提示；不重复首次剪或折叠教学。不加文字路标，门、压板与既有供电图牌承担提示。

### 0.2 求解与视线

使用 `/opt/miniconda3/bin/python3`（有 numpy）；本机默认 `python3` 缺 numpy。以下命令从仓库根目录运行。`PYTHONDONTWRITEBYTECODE=1` 防止写入工具目录中的字节码。

求解器每个动作计 1：`traverse` 同时表示传送门穿越和走过 Cut 真开口。最短步数不包含房内走路、推箱距离、注视、0.8 s 剪切按住、动画或落地等待。Goal-room 到达即终止；两份 JSON 的实际 Goal 都在平整、无障碍的房间中央，需要在 Unity 里再走到垫上。

`physical_model.py` 的 CLAIM：站立眼高 1.65 m、膜全部密封仍可见；GUARD 还取跳跃眼位及开放膜。仅 GUARD 能看到的配对记为 AMBIGUOUS，本文不拿它解锁任何必需折痕板。局部房间自己的门在进入房间时发现，未用 `discovered:true` 绕过视线。

### 0.3 相对 v0.1 的偏离

| 关卡 | v0.1 | v0.2 | 原因与保留的意图 |
|---|---|---|---|
| C-1 | 四间阶梯房 | H/U 两间上层、L/T 两间下层，另加 D 落井与 X 出口，共六间 | 首轮五间方案中，压板设置后返回 H 跳下可绕过下层墙剪口；分离 D 后，主解必须走 U→L→T→X。仍是“上层准备、单向落下” |
| C-1 | 上层相邻墙也有剪口 | H/U 相贴墙只开观察窗，通行必须折叠 | 增加墙剪口会让 FOLD 成为等价选项，不能证明本关使用 fold 的必要性 |
| C-1 | 诱路下层只有高墙门 | D 只有头顶剪口，四壁封闭 | 两扇高墙门若与主路接通，还需额外台阶或重力差解释出入；独立落井能直接归因。**H 诱路始终是死路**，不是压好板后的捷径 |
| C-1 | “先压板，再剪地板” | 必须先压板再**下落**；允许提前剪开 U 地板但留在上层 | 剪本身只加边。求解器找到两条等长正确解，不能把安全的提前开口写成死局 |
| C-1 | 未定箱子保护 | 加一条 0.25 m 矮坎，把箱子与主落口分在两侧 | 箱子最大越沿 0.1 m，玩家台阶 0.3 m；防止本关过早引入“箱子掉下去”的第二课 |
| C-2 | 上层两间，间距未定 | A/B 原点相距 14 m；各自与下层严格紧贴，另设 X 门厅 | 5.5 m 的侧面空隙允许从上层斜看对面下层。让玩家剪之前能区分压板间与封闭储藏室 |
| C-2 | 只列箱子落入储藏室的死局 | 同时列出玩家空手跳入 S、把箱子留在上层却下到 P | 完整死亡边界中存在这两种单向弃箱/弃路；不隐去非主解错误 |
| 两关 | 时长目标 | 保留熟手 2–3 分钟、首次 4–6 分钟目标；C-1 可按教学关 1.5–3 分钟 | 尚无 Unity 计时。已知答案后只执行操作可能显著短于目标，见 §3，不能把目标写成实测值 |

## 1. C-1 — MEASURE TWICE（量两次）

> 签名转折：上层地板可以剪开，但跳下去之前，必须把留在上层的箱子放上压板。永久开口不保证能原路返回。

文件：`Level_C3_C1_MeasureTwice.json`；箱子表：`Level_C3_C1_MeasureTwice.solver.json`。

### 1.1 世界布局

```text
俯视：+Z 向上；上下层分别画。图示非比例。

上层 y=4                      下层 y=0
 +--H_f--+ +--U_f--+                        +---------+    +---------+
 |   H   |窗|   U   |                        |    T    |gate| X  EXIT |
 | spawn |窗|箱→板  |                        +--T_wall-+    +---------+
 | H_c ↓ | |--矮坎--|                             ↑ 真开口
 +-------+ | U_c ↓ |               +---------+  +-L_wall--+
           +-------+               | D 落井  |  |    L    |
                                   | H_c↓此处|  | U_c↓此处|
 H/U 外墙相贴；H_f↔U_f 由玩家折叠。 +---------+  +---------+
 D 在 H 正下方，L 在 U 正下方；T 在 L 正北方。D 与主路不连通。
```

全关含外墙的包围盒约 `(29,8.5,17)` m，最长方向 29 m。

### 1.2 房间表

坐标为世界地板顶面中心；窗字段为“面 / offset / 窗台 / 净宽×高”。

| 房间 | 尺寸 x×y×z | 原点 | 窗 | 用途 |
|---|---|---|---|---|
| H | 8×4×8 | (0,4,0) | 东 / 0 / 0.6 / 3×2.8 | 出生；看见 U 折痕板；地板有诱人的近路 |
| U | 8×4×8 | (8.5,4,0) | 西 / 0 / 0.6 / 3×2.8 | 箱子、压板、主落口 |
| L | 8×3.5×8 | (8.5,0,0) | 无 | 主落点；北墙剪口通 T |
| T | 8×3.5×8 | (8.5,0,8.5) | 无 | 接已连接但未供电的出口门 |
| D | 8×3.5×8 | (0,0,0) | 无 | 诱路封闭落井，无折返装置 |
| X | 8×3.5×8 | (20.5,0,8.5) | 无 | 目标，局部中心 (0,0,0)，尺寸 2×2×2 |

U 固定装置：`Ridge_U` 中心 `(0,0.125,0)`、尺寸 `(8,0.25,0.3)`，横贯全宽；箱子与压板在北侧，落口在南侧。`Tray_U` 在地面，中心 `(2,0,1.5)`、内边 1.6、rim 0.1、depth 0.02；`Plate_U` 同时给 `T_exit`、`X_entry` 供电。0.02 m 压板边沿低于箱子 0.1 m 越沿上限。

### 1.3 Socket 表

下表省略 `Socket_` 前缀；offsetZ 仅用于舱口。未标出的 offset、elevation 都为 0。Fold/Cut 使用默认 `powered:true / passes:Both / maxObjectSize:0`。

| Socket | 面与位置 | kind | 门槛 / 类别 | 可出发 | 配对或初始连接 | 发现 |
|---|---|---|---|---|---|---|
| H_f | H 北墙 | Fold | 0 / LowWall | 是 | 初始未折 | 出生 |
| H_c | H 地面，offsetZ −2，up North | Cut | −0.125 / FloorHatch | 是 | cuts：D_c | 出生 |
| U_f | U 北墙 | Fold | 0 / LowWall | 是 | 初始未折 | H 隔窗可见 |
| U_c | U 地面，offsetZ −2，up North | Cut | −0.125 / FloorHatch | 是 | cuts：L_c | 入 U |
| L_c | L 天花板，offsetZ −2，up North | Cut | 3.625 / CeilingHatch | 否 | cuts：U_c | 入 L |
| L_wall | L 北墙 | Cut | 0 / LowWall | 是 | cuts：T_wall | 入 L |
| T_wall | T 南墙 | Cut | 0 / LowWall | 是 | cuts：L_wall | 入 T |
| T_exit | T 东墙 | Fixed | 0 / LowWall | 是，需供电 | 初始 ↔X_entry；双方 powered:false | 入 T |
| D_c | D 天花板，offsetZ −2，up North | Cut | 3.625 / CeilingHatch | 否 | cuts：H_c | 入 D |
| X_entry | X 西墙 | Fixed | 0 / LowWall | 是，需供电 | 初始 ↔T_exit | 入 X |

两组地板剪口中面中心为 `(0,3.875,−2) ↔ (0,3.625,−2)`、`(8.5,3.875,−2) ↔ (8.5,3.625,−2)`。L/T 墙剪口为 `(8.5,1.1,4.125) ↔ (8.5,1.1,4.375)`。相对法向、相同 up、中心差与外表面残差均检查为 0，低于 1e−3 容差。

### 1.4 视线表

完整计算命令：

```sh
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 Tools/LevelSolver/physical_model.py Documentation/GDD/c3/Level_C3_C1_MeasureTwice.json
```

| 所在房间 | CLAIM visible（他房门） | AMBIGUOUS（不用于解题） |
|---|---|---|
| H | **U_f** | U_c、L_c、X_entry |
| U | H_f | H_c、D_c |
| L | 无 | H_f |
| T | 无 | 无 |
| D | 无 | U_f |
| X | 无 | 无 |

唯一必需的远端发现 H→U_f 明确为 `visible`：眼位 `(-3.64,5.65,-3.64)`，方向 `(0.85,-0.10,0.52)`，26% 测试射线通过。U→H_f 的眼位 `(4.86,5.65,-1.64)`、方向 `(-0.70,-0.18,0.69)`，25% 通过。眼位均在可步行地板上，不需跳或站箱子。

主路所有后续门都在玩家当前房间内；供电门初始已连接，不需要远程发现。U 里的既有门形供电图牌说明压板控制门，压上后灯亮；未假设扫描器会在 U 列出尚未发现的 T 门。

### 1.5 初始状态

出生世界 `(0,4,1)`，朝东看 H/U 观察窗。H_f、U_f 均未折；三个 cuts 都未开。T_exit↔X_entry 已连接，未供电。箱子 `Box_U` 在 U 局部底面中心 `(-2,0,1.5)`，1 m 方箱。sidecar 中心点为 `start=(-2,0.5,1.5)`，`plate=(2,0.5,1.5)`；只有 plate 点激活 `Plate_U`。

### 1.6 主解

1. 在 H 看向 U 的北墙，发现 U_f。用 H_f 折到 U_f，离开源板进入 U。
2. 看到上层箱子、地面压板和门形供电图牌。站到箱子西侧，沿 +X 推 4 m，把箱子送到 `(2,0,1.5)`。停推并等供电灯亮。
3. 迈过 0.25 m 矮坎，到 U_c 边缘，按住交互剪开。看见下层真实空间和落差，再跳下；L_c 在头顶，不能返回。
4. 剪开 L 北墙 L_wall，直走到 T，不发生传送淡出。
5. T 的 Fixed 门因上层箱子持续供电。走到 X，再上中央 EXIT 垫。

设计节奏目标：观察折痕与压板 30–50 s，摆箱及确认 20–35 s，检查落差和下层行进 30–50 s；合计约 1.5–2.5 分钟熟手认知流程。首次目标 4–6 分钟。以上为待试玩验证的预算；纯操作路线短，不能据此声称实测达标。

### 1.7 替代解与全部致命入口

- **等长正确解**：先剪 U_c、暂不跳，再回北侧压好箱子，最后跳下。永久开口没有倒计时。这是正确理解机制，保留。
- 在 H 剪开 H_c 但不跳，可继续正常通关；已准备好压板后跳入 D 仍然失败。
- 压板未设置时在 H/U 之间往返可恢复；继续把箱子压好即可。没有“剪过一次就失败”的隐藏条件。

| 致命入口 | 条件与后果 | 归因和恢复 |
|---|---|---|
| H_c→D_c（最早第 2 动作） | 不论压板是否已设置，跳入独立 D；唯一开口在天花板 | 抬头能看见来路，四壁没有出口或折痕。Reset；开局只损失剪与下落两步 |
| U_c→L_c（最早第 4 动作） | `Box_U=start`，上层压板未压住；玩家下落后再无上层入口，T 门一直 OFFLINE | T 扫描器显示 `Plate_U` 电源归属；来路高 4 m，原因明确。Reset |

这两行是常规离散模型的全部死亡边界：8 条 live→dead 转移，分为 6 条诱路与 2 条未准备下落。箱子压好后的 U→L 不致命。连续推箱若把箱子顶死在压板外的墙角，可能产生点位模型未覆盖的卡箱；应 Reset，需 Unity 验证可恢复性，未混入这两个已证入口的数量。

### 1.8 不靠文字的教学与所需系统

| 教学点 | 场景手段 |
|---|---|
| 真开口不会自动提供回程 | 脚下剪口直见四米落差；落地回看，来路就在头顶 |
| 开口与下落是两件事 | 剪后仍可停在边缘、返回压板；没有限时机关 |
| 先留下持续电源 | 上层箱子、压板、门形供电灯在同一视野；低坎让人过、箱子留 |
| 诱路要能归因 | D 全封闭，无假出口；Reset 一次恢复剪口和箱子 |

所需系统均已存在：FOLD、CUT 及真实房间归属切换、跨房压板供电、Floor Tray、箱子沿轴推行、固定连接、Cut 提示、Reset。人工已复核：首次折叠时两块板无玩家/箱子占用；同一对折叠始终保留，不发生展开；箱子路线从 `(-2,1.5)` 沿 X 到 `(2,1.5)`，与矮坎、落口、门触发区均分离。玩家不能靠自己踩板后冲门：Plate debounce 仅 0.1 s，上层到下层门的路程与落地远长于此。

### 1.9 求解证据

```sh
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 Tools/LevelSolver/solve.py Documentation/GDD/c3/Level_C3_C1_MeasureTwice.json --forbid cut --forbid fold --json /tmp/c3c-c1.json
```

粘贴输出摘要（省略重复 model note，保留全部最短解与死亡边界）：

```text
start=Room_H goal=Room_X states=44
solvable=True shortest=8 shortest-solutions=2
  #1: fold H_f U_f | traverse H_f->U_f | cut U_c | box Box_U start->plate | traverse U_c->L_c | cut L_wall | traverse L_wall->T_wall | traverse T_exit->X_entry
    step 1: fold occupancy ignored: manual review
  #2: fold H_f U_f | traverse H_f->U_f | box Box_U start->plate | cut U_c | traverse U_c->L_c | cut L_wall | traverse L_wall->T_wall | traverse T_exit->X_entry
    step 1: fold occupancy ignored: manual review
dead-states=14
  death frontier: step 2 in Room_H: traverse H_c->D_c (6 transitions; state 2->5)
  death frontier: step 4 in Room_U: traverse U_c->L_c (2 transitions; state 7->12)
--forbid cut:
start=Room_H goal=Room_X states=6
solvable=False shortest=None shortest-solutions=0
dead-states=6
--forbid fold:
start=Room_H goal=Room_X states=3
solvable=False shortest=None shortest-solutions=0
dead-states=3
```

完整穷举，无 cap，`complete:true`。命令退出码 3 是 forbid 无解的预期结果。禁用 cut 切断全部通向下层的路径；禁用 fold 到不了 U，无法布置上层电源。两条最短解均保留准备→下落→剪墙，未出现跳过签名转折的捷径。

## 2. C-2 — PAPER WEIGHT（压纸）

> 签名转折：箱子初始站在错误地板剪口上。先把唯一的折叠通道给箱子，送去正确落口；剪开后，箱子先落上压板，玩家再走真开口下去。

文件：`Level_C3_C2_PaperWeight.json`；箱子表：`Level_C3_C2_PaperWeight.solver.json`。

### 2.1 世界布局

```text
剖面示意（看向北；折痕实际在两房北墙）：

 y=8  +---A_f---+                  +---B_f---+
      |    A    |窗   5.5 m 空隙  窗|    B    |
 y=4  | Box在乙 |                  | 推到甲  |
      +---乙----+                  +---甲----+
          ↓ 错                         ↓ 对
 y=3.5+---------+                  +---------+
      | S 储藏室|窗              窗| P 压板间| Fixed ↔ X
 y=0  | 无出口  |                  |   压板  |            EXIT
      +---------+                  +---------+

平面原点：A/S=(0,*,0)，B/P=(14,*,0)，X=(26,0,0)。
从 A 东窗斜向下看见 P 的压板；从 B 西窗斜向下看见 S 的空地面。
```

全关含外墙包围盒约 `(34.5,8.5,8.5)` m。

### 2.2 房间表

| 房间 | 尺寸 x×y×z | 原点 | 窗 | 用途 |
|---|---|---|---|---|
| A | 8×4×8 | (0,4,0) | 东 / 0 / 0.3 / 3.6×3 | 出生；箱子在错误落口正上方 |
| B | 8×4×8 | (14,4,0) | 西 / 0 / 0.3 / 3.6×3 | 接箱；正确落口 |
| S | 8×3.5×8 | (0,0,0) | 东 / 0 / 0.3 / 3.6×2.8 | 封闭储藏室，只有顶剪口和玻璃窗，不能把箱子取回 |
| P | 8×3.5×8 | (14,0,0) | 西 / 0 / 0.3 / 3.6×2.8 | 正确落点、压板、出口门 |
| X | 8×3.5×8 | (26,0,0) | 无 | 中央 Goal，尺寸 2×2×2 |

P 地面 `Tray_P` 中心 `(0,0,0)`、inner 1.6、rim 0.1、depth 0.02，带 `Plate_P`，同时供电 `P_exit` 与 `X_entry`。S 无压板、无 Fixed 出口、无折痕。玻璃挡玩家和箱子，不能用相邻房间的折痕板从 S 发起 FOLD。

### 2.3 Socket 表

| Socket | 面与位置 | kind | 类别 / 门槛 | 可出发 | 配对或初始连接 | 发现 |
|---|---|---|---|---|---|---|
| A_f | A 北墙，offset 0 | Fold | LowWall / 0 | 是 | 未折 | 出生 |
| A_bad（乙） | A 地板中心，up North | Cut | FloorHatch / −0.125 | 是 | cuts：S_bad | 出生；箱子遮中间，周边仍可瞄准 |
| B_f | B 北墙，offset 0 | Fold | LowWall / 0 | 是 | 未折 | 从 A 东窗可见 |
| B_good（甲） | B 地板中心，up North | Cut | FloorHatch / −0.125 | 是 | cuts：P_good | 入 B |
| S_bad | S 天花板中心，up North | Cut | CeilingHatch / 3.625 | 否 | cuts：A_bad | 入 S |
| P_good | P 天花板中心，up North | Cut | CeilingHatch / 3.625 | 否 | cuts：B_good | 入 P |
| P_exit | P 东墙，offset 0 | Fixed | LowWall / 0 | 是，需供电 | 初始 ↔X_entry；双方 powered:false | 从 A 可见或入 P |
| X_entry | X 西墙，offset 0 | Fixed | LowWall / 0 | 是，需供电 | 初始 ↔P_exit | 入 X |

A/S 中面中心 `(0,3.875,0) ↔ (0,3.625,0)`；B/P 为 `(14,3.875,0) ↔ (14,3.625,0)`。两对法向相反、up 同为 North；中心对齐与外表面贴合残差均为 0。

### 2.4 视线表

```sh
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 Tools/LevelSolver/physical_model.py Documentation/GDD/c3/Level_C3_C2_PaperWeight.json
```

| 所在房间 | CLAIM visible | AMBIGUOUS（不用于解题） |
|---|---|---|
| A | **B_f、P_exit** | B_good、P_good、X_entry |
| B | A_f | A_bad、S_bad |
| S | B_f、P_exit | B_good、P_good、X_entry |
| P | A_f | A_bad、S_bad |
| X | 无 | 无 |

关键见证点：

| 观察 | 世界眼位 | 方向 | 结果 |
|---|---|---|---|
| A→B_f | (−1.14,5.65,−3.64) | (0.90,−0.08,0.43) | visible，2% 测试射线清晰；不是 AMBIGUOUS |
| A→P_exit | (−1.14,5.65,−2.64) | (0.96,−0.23,0.18) | visible，8% |
| B→A_f | (10.36,5.65,−1.64) | (−0.88,−0.12,0.45) | visible，2% |
| A→P 压板表面 | (3.36,5.65,0) | (0.884061,−0.467372,0) | 下述物理射线核验：有玻璃，无实体或膜遮挡 |
| B→S 空地面 | (10.36,5.65,0) | (−0.878818,−0.477157,0) | 同上 |

压板和空地面不是 Socket，`visibility_table` 不给它们生成行；另外用同一 `LevelModel.ray_hits` 检查，不把 GUARD 当可见：

```sh
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 - <<'PY'
import sys, numpy as np
sys.path.insert(0, 'Tools/LevelSolver')
from physical_model import LevelModel
m = LevelModel('Documentation/GDD/c3/Level_C3_C2_PaperWeight.json')
for name, eye, target in [
    ('plate', [3.36,5.65,0], [14,.025,0]),
    ('store', [10.36,5.65,0], [0,.025,0])]:
    o = np.array([eye]); v = np.array([target]) - o
    length = np.linalg.norm(v, axis=1)
    solid, membrane, glass = m.ray_hits(o, v/length[:,None], length-.025)
    print(name, bool(solid[0]), bool(membrane[0]), bool(glass[0]))
    assert not solid[0] and not membrane[0] and glass[0]
PY
```

```text
plate False False True
store False False True
```

A 的箱子在眼位西侧，不挡观察压板的射线；B 的箱子在眼位东侧，不挡观察 S。两处眼位均有平整地板。S/P 虽然能看见上层折痕，当前房间没有 Fold 源，故不增加回程。主解不依赖远看任何地板/天花板剪口，进入上层房间即可发现自己的剪口。

### 2.5 初始状态与箱子点位

出生 `(2,4,−2)`，朝东看下层 P。箱子 `Box_A` 在 A 局部底面 `(0,0,0)`，正压着乙的实心纸板；两条 cut 未开；两块 Fold 未折；P/X 固定连接未供电。

sidecar 的 center 全是**箱心**相对对应房间原点的坐标，不是箱底坐标。

| spot | 房间 | 箱心局部坐标 | 世界坐标 | 压板 |
|---|---|---|---|---|
| above_bad（start） | A | (0,0.5,0) | (0,4.5,0) | 无 |
| above_good | B | (0,0.5,0) | (14,4.5,0) | 无 |
| plate | P | (0,0.5,0) | (14,0.5,0) | Plate_P |
| store | S | (0,0.5,0) | (0,0.5,0) | 无 |

### 2.6 主解

1. A 东窗下视：对面下层 P 有压板和 OFFLINE 门；上层是 B。注视 B_f 后折 A_f↔B_f。暂不剪脚边乙。
2. 从箱子南侧沿 +Z 推向 A 北墙折痕。箱子穿折痕，沿目标 B 北墙向南进入；玩家跟过，继续把箱子推到 B 中心甲上方。全过程只有这一条物体跨折痕路线。
3. 从 B 西窗向下看 S，确认原来箱子下方是没有出口的储藏室。结合在 A 看到的 P 压板位置和上下房间关系，确认 B 中心剪口通向压板间；此时不能透过未剪开的 B 地板直接看 P。
4. 从箱子外圈瞄准甲并剪开。松开推动，等待箱子先落到 P 的压板，观察电源灯亮。
5. 玩家从同一个真开口下落到 P，再走已供电的 P_exit 到 X 的 Goal。可落在箱顶后走下，不要求在 2.2 m 洞里与 1 m 箱子并排下落。

目标节奏：两次上下观察及来回确认 45–70 s，折叠与沿轴送箱 25–45 s，辨认落点、剪切和下行 30–50 s。熟手目标 2–3 分钟，首次目标 4–6 分钟。已知答案直接送箱的执行下限约几十秒；视线引导和思考时长需实测，不以空走路或强制等待补时长。

### 2.7 替代解、致命路线与恢复

可恢复的替代顺序：玩家先独自折到 B、剪开空甲，再回 A 送箱。箱子进入 B 后推到已经打开的甲时自然下落到 P，仍正确；比最短解多两次上层穿越。箱子已在 B 时先剪空乙也可继续解题，但此后不能再把箱子送回 A 的乙上。

物理规则下的全部**命名点位模型**致命入口如下；连续推箱的墙角卡死另属未建模物理范围。

| 编号 | 动作与条件 | 后果、归因 | 恢复 |
|---|---|---|---|
| C2-F1 | 在 A 剪乙，箱子仍为 above_bad；最早第 1 步 | 箱子立即落进 S。即使玩家留在 A，也已失去唯一持续电源；可从窗看见箱子在储藏室 | Reset，恢复箱子与纸板 |
| C2-F2 | 乙已开，把 B 的箱子经 Fold 送回 A，并推到 above_bad；最早第 6 步 | 箱子落入同一个 S；不能因“之前剪时没有箱子”判安全 | Reset |
| C2-F3 | 箱子已安全送到 B 后，玩家自己跳乙进 S；最早第 5 步 | 玩家被困，S 只有顶口、玻璃窗；看到远端折痕也没有本地源板 | Reset |
| C2-F4 | 箱子留在 A，玩家先到 B 剪空甲并跳到 P；最早第 4 步 | P 门无持续供电，箱子在上层拿不到；自己踩板后离开，0.1 s 后即断电 | Reset |

只剪空乙但不跳、不把箱子移上去可恢复；只剪空甲可恢复；把箱子留在 B、自己暂时回 A 也可恢复。剪口两侧同一房间关系不会因 Fold 而改变。

常规求解器缺少“剪后自动落箱”，所以把 C2-F1 延后成“箱子经剪口进入 S”才记为死亡，还会把“箱子在甲上、玩家随后下落”错判为弃箱。§2.10 给出补正，不能直接拿常规 14 个 dead state 当物理死局全集。

### 2.8 不靠文字的教学与所需系统

| 教学点 | 场景手段 |
|---|---|
| 别先剪箱子脚下 | 箱子站在乙中央，纸板外圈露出；剪后箱子在玩家面前落下 |
| 相同剪口可以有相反结果 | 两房结构相近，一边下方有压板与供电门，另一边只有封闭储藏室 |
| 折痕票可以给箱子用 | 上层之间没有门或墙剪口；唯一可搬运路线是 A_f↔B_f |
| 先让箱子承担单程代价 | 送对地方后箱子先落、灯亮、玩家才下去；同样是不可逆下落，这次创造通路 |

需已有箱子物体穿折痕、Cut 物理开口下落、Floor Tray、跨门双端供电、Goal、Reset。没有新机制。首次 Fold 时玩家和箱子均不占板；本关不换票、不展开旧门，不依赖占用忽略。

### 2.9 常规求解器证据

```sh
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 Tools/LevelSolver/solve.py Documentation/GDD/c3/Level_C3_C2_PaperWeight.json --forbid cut --forbid fold --json /tmp/c3c-c2.json
```

粘贴输出摘要（完整最短解与死亡边界；重复 AMBIGUOUS note 见 §2.4）：

```text
start=Room_A goal=Room_X states=38
solvable=True shortest=5 shortest-solutions=1
  #1: fold A_f B_f | box Box_A above_bad->above_good via A_f->B_f | cut B_good | box Box_A above_good->plate via B_good->P_good | traverse P_exit->X_entry
    step 1: fold occupancy ignored: manual review
dead-states=14
  death frontier: step 2 in Room_A: traverse A_bad->S_bad (6 transitions; state 2->6)
  death frontier: step 2 in Room_A: box Box_A above_bad->store via A_bad->S_bad (4 transitions; state 2->7)
  death frontier: step 4 in Room_B: traverse B_good->P_good (4 transitions; state 9->18)
--forbid cut:
start=Room_A goal=Room_X states=6
solvable=False shortest=None shortest-solutions=0
dead-states=6
--forbid fold:
start=Room_A goal=Room_X states=4
solvable=False shortest=None shortest-solutions=0
dead-states=4
```

无 cap，`complete:true`，预期退出码 3。唯一最短解的意图正确：送箱→剪正确落口→下层供电。第 4 动作在常规模型中把玩家与箱子一起送下；实际玩法必须按“剪后箱子自动落，玩家再走下”解释。禁用 cut 无法抵达下层；禁用 fold 无法把箱子送往 B，两个结果在下述手工规则中也成立。

### 2.10 自动坠箱：手工转移表与交叉穷举

不修改 `solve.py`。按冻结契约，给命名点位加入以下强制结算；结算不额外计动作。

| 触发 | 箱子位置 | 强制结果 | 玩家位置 |
|---|---|---|---|
| 剪乙 | above_bad | store，无压板，立刻死局 | 保持当前房间 |
| 剪甲 | above_good | plate，持续供电 | 保持当前房间 |
| 把箱子推到已开的乙 | above_bad | store，死局 | 保持 A |
| 把箱子推到已开的甲 | above_good | plate | 保持 B |
| 任一空剪口打开 | 箱子在其他房间 | 箱子不变 | 玩家不变 |

手算依据：每组上下洞 x/z 中心完全相同，法向为 ±Y，开洞后没有实体承托。1 m 箱子在 2.2 m 洞中心两侧各有 0.6 m 净余量；下落不施加水平推力，世界 y 从 4.5 到 0.5，重力 9.81 下约 0.90 s，落速约 8.86 m/s，小于 20 m/s 终端。P 压板内边 1.6 m，中心落箱每侧余量 0.3 m；0.02 m 盘沿不会托住居中箱子。S 不存在任何低位出口或折痕；1 m 箱子无法成为爬回 4 m 地板的台阶。

剪切瞄准也不能被箱子完全挡住：站在上层局部 `(2,0,−2)`，眼高 1.65，对准纸板点 `(0.85,−0.125,−0.85)`，距离约 2.41 m < 3 m，射线避开箱子的 ±0.5 m 平面范围。两处剪口都可从外圈切，不需要先让箱子悬空。

以下是按上表手工定义的离散规则检查，使用标准库；与游戏 JSON 及 sidecar 对应，不调用或替换求解器的动作函数。它只覆盖同一组命名点位和可行轴向路线，仍不模拟连续碰撞。完整命令：

```sh
PYTHONDONTWRITEBYTECODE=1 python3 - <<'PY'
from collections import deque, defaultdict
# state: player room, box room, folded, bad open, good open
start = ('A', 'A', False, False, False)
def settle(box, bad, good):
    return 'S' if box == 'A' and bad else 'P' if box == 'B' and good else box
def moves(s, forbid=''):
    p,b,f,c,d = s
    if p == 'X': return
    if p in ('A','B'):
        if not f and forbid != 'fold':
            yield 'fold A_f B_f', (p,b,True,c,d)
        if f:
            q = 'B' if p == 'A' else 'A'
            yield 'walk fold '+p+'->'+q, (q,b,f,c,d)
            if b == p:
                yield 'box fold '+p+'->'+q, (q,settle(q,c,d),f,c,d)
    if p in ('A','S') and not c and forbid != 'cut':
        yield 'cut bad', (p,settle(b,True,d),f,True,d)
    if p in ('B','P') and not d and forbid != 'cut':
        yield 'cut good', (p,settle(b,c,True),f,c,True)
    if p == 'A' and c: yield 'drop A->S', ('S',b,f,c,d)
    if p == 'B' and d: yield 'drop B->P', ('P',b,f,c,d)
    if p == 'P' and b == 'P': yield 'exit P->X', ('X',b,f,c,d)
def run(forbid=''):
    dist={start:0}; succ={}; rev=defaultdict(list); queue=deque([start])
    while queue:
        s=queue.popleft(); succ[s]=list(moves(s,forbid))
        for a,t in succ[s]:
            rev[t].append(s)
            if t not in dist: dist[t]=dist[s]+1; queue.append(t)
    goals=[s for s in dist if s[0]=='X']
    back={s:0 for s in goals}; queue=deque(goals)
    while queue:
        s=queue.popleft()
        for p in rev[s]:
            if p not in back: back[p]=back[s]+1; queue.append(p)
    front=defaultdict(lambda:[0,100])
    for s in back:
        for a,t in succ[s]:
            if t not in back:
                row=front[(s[0],a)]; row[0]+=1
                row[1]=min(row[1],dist[s]+1)
    print('hand-table',forbid or 'baseline','states='+str(len(dist)),
          'shortest='+str(back.get(start)),'dead='+str(len(dist)-len(back)))
    for (p,a),(n,first) in sorted(front.items()):
        print(' frontier',p,a,'transitions='+str(n),'earliest='+str(first))
    if start in back:
        def paths(s,path):
            if s[0]=='X': print(' shortest:', ' | '.join(path)); return
            for a,t in succ[s]:
                if back.get(t)==back[s]-1: paths(t,path+[a])
        paths(start,[])
for forbid in ('','cut','fold'): run(forbid)
PY
```

粘贴输出：

```text
hand-table baseline states=29 shortest=5 dead=12
 frontier A cut bad transitions=3 earliest=1
 frontier A drop A->S transitions=2 earliest=5
 frontier B box fold B->A transitions=1 earliest=6
 frontier B drop B->P transitions=1 earliest=4
 shortest: fold A_f B_f | box fold A->B | cut good | drop B->P | exit P->X
hand-table cut states=5 shortest=None dead=5
hand-table fold states=3 shortest=None dead=3
```

29 状态、12 个死状态、4 类致命动作、7 条 live→dead 转移；§2.7 四行逐一覆盖。唯一最短路线仍为 5 步，剪甲后箱子已在 P，玩家单独下落不会误报死亡。这个数字单独标作手工规则检查，不冒充原求解器输出。

## 3. 数据校验、物理边界与 lead 验收项

### 3.1 原检查器的覆盖缺口

按要求运行原工具：

```sh
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 Tools/LevelSolver/check_level_json.py Documentation/GDD/c3/Level_C3_C1_MeasureTwice.json Documentation/GDD/c3/Level_C3_C2_PaperWeight.json
```

```text
FAIL Documentation/GDD/c3/Level_C3_C1_MeasureTwice.json: Door 'Socket_H_f' has unknown kind.
FAIL Documentation/GDD/c3/Level_C3_C2_PaperWeight.json: Door 'Socket_A_f' has unknown kind.
```

这是 README 已说明的旧 C1B 白名单：只认识 Fixed/Reconfigurable，也不认识 CutLineSpotted/Cut 提示；不能据此把必需的 Fold/Cut 改成普通门。原检查器未改。另在内存中仅把 Fold/Cut 投影为 Fixed、提示投影为 LevelStart/Scan，复用它支持的房间、门、窗、重叠、出生点、Goal 几何检查；游戏 JSON 不变：

```sh
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 - <<'PY'
import sys, json, copy
from pathlib import Path
sys.path.insert(0, 'Tools/LevelSolver')
from check_level_json import check
from solve import Level
for p in sorted(Path('Documentation/GDD/c3').glob('Level_C3_C*.json')):
    data=json.loads(p.read_text()); projected=copy.deepcopy(data)
    for room in projected['rooms']:
        for door in room['doors']:
            if door['kind'] in ('Fold','Cut'): door['kind']='Fixed'
    projected['hints']=[dict(on='LevelStart',show='Scan')]
    home,_=check(projected)
    Level(data)
    print(p.stem, 'legacy geometry projection: PASS; C3 structural loader: PASS; spawn='+home)
PY
```

```text
Level_C3_C1_MeasureTwice legacy geometry projection: PASS; C3 structural loader: PASS; spawn=Room_H
Level_C3_C2_PaperWeight legacy geometry projection: PASS; C3 structural loader: PASS; spawn=Room_A
```

逐条对照 `LevelLayout.Validate` 追加复核：唯一房间/Socket/物体/压板 ID；正尺寸；重力；门窗完整边框适配与同面互斥；每块 Cut 恰好配对一次、未出现在 connections；非旋转、同重力、up 一致、中心差与贴合误差为零；Fold/Cut 永远供电且 Both；供电只指向存在的 Fixed；初始 Fold 数为零；提示对应已启用动词。另用 numpy AABB 对照 fixture 内包围盒、0.8 m 门触发区和初始箱子重叠规则检查，C-1 两个 fixture、C-2 一个 fixture 全通过。所有 Goal 盒位于平整内室，房间外包围盒无体积重叠。**未执行 C# Validate**，仍需 lead 生成时确认 JsonUtility 与浮点边界。

### 3.2 尚未由离线模型证明的内容

| 项目 | 已检查 | lead 的 Unity 验收 |
|---|---|---|
| C-1 矮坎与箱子 | 0.25 m > 箱子越沿 0.1 m，≤玩家台阶 0.3 m；全宽封边；物体穿折痕关闭 | 箱子确实不能越坎、不能穿折痕；玩家双向跨坎无卡顿 |
| C-1 压板摆箱 | 4 m 直线无 fixture/洞口阻挡；0.02 m 盘沿可越 | 推箱接触、盘沿、灯亮与 Reset；故意推偏/顶墙后能否侧推恢复 |
| C-2 穿 Fold | 两端低墙、净洞 2.2、箱子 1 m；B 北墙出口至中心为直线 | 箱子先过、玩家跟过，退出盒无持续阻挡或自动挪箱偏位；继续沿 −Z 推到中心 |
| C-2 坠箱 | 两孔中心对齐，落点为 P 压板或 S 空地面；箱子落后仍留在原 x/z | 真开口不触发传送、归属更新到 P/S；0.6 s 剪动画后的碰撞释放、箱子穿过两块紧贴板、稳定压板 |
| 下落安全与回程 | 四米落差，箱子最高不能提供返回高度；玩家可落箱顶再走下 | 玩家扫掠、落地与镜头；确认既不能卡回上层，也不会落穿地面 |
| 防自己踩板抢门 | debounce 0.1 s，P 盘有效边缘到东门至少 3.325 m，走速 4 m/s 需 ≥0.83 s；C-1 更远且需下落/剪墙 | 离板后门确实断电；没有异常供电保持绕过箱子 |
| 视线可读性 | 必需远端 Fold 均 CLAIM visible；P 压板与 S 地面有无遮挡站立射线 | C-2 Fold 可见样本仅 2%，实际引导需看清；保留矩形窗和无文字供电牌，不靠额外说明补盲区 |
| 连续推箱点位外状态 | sidecar 只声明实际可行主路线；未证明所有任意推法可恢复 | 墙角卡箱、偏心落箱、盘沿落点需实测；若产生新致命路线，应补文档或调整几何，不能算作现有死亡边界已覆盖 |
| 节奏 | 认知与操作预算已列，房间最长跨度 <35 m | 两关熟手/首次分别计时；C-2 若低于 2 分钟，需再评估谜题深度，不能声称本稿已达时长验收 |

本稿没有引入额外推箱、提举或牵引能力，也没有修改求解器、运行时代码、章节注册或已有游戏数据。C-2 自动坠箱是本次最重要的 Unity 验收项；在完成该项前，保留“离线通过、物理待验”的状态。
