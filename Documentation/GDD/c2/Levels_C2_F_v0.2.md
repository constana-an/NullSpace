# NULL SPACE — 第 2 章终章 F 详细设计 v0.2

| 字段 | 内容 |
|---|---|
| 关卡 | 2-F1 TIPPING / 翻卸；2-F2 SORTING OFFICE / 分拣站，顺序进行 |
| 日期与状态 | 2026-11-09；游戏 JSON 草案与 ch2 sidecar 已完成，离线完整穷举；未运行 Unity、未生成场景、未计时试玩 |
| 基线 | `CLAUDE.md`、`Levels_C2_v0.1.md` 已确认骨架、`Ch2_ObjectTraversal_Design.md`、`LevelLayout.cs`、求解器 README 与 `test_ch2.py` |
| 文件 | 本目录两份同名游戏 JSON；`Tools/LevelSolver/levels/` 两份同名 `.solver.json`；无运行时代码、Assets、其他组或章节注册改动 |
| 写作与证明范围 | 中文按 shuorenhua 审校。统计精确对应本文声明的点位图，不等于连续物理和可玩性认证 |

## 0. 共用规则与验证口径

### 0.1 尺寸、动词与发现

两关均启用 `objectTraversal:true`，`abilities={scan:true,rotate:true,connect:true,fold:false,cut:false}`。没有 FOLD、剪、光束、感光板、非标准重力或尺寸门；全部箱子边长 1 m。终章可以使用 `passes`，但本稿不额外要求玩家掌握大小箱分配。

普通房间 8×4×8 m，可旋转房间 8×8×8 m，只绕世界 X 轴转；全部封顶，重力 `(0,-1,0)`，墙厚 0.25 m，门净宽高 2.2 m、框厚 0.15 m。地板顶面中心是房间原点。North/South 的 offset 沿 +X，East/West 沿 +Z；舱口的 offset/offsetZ 分别沿 +X/+Z。下表省略的门 offset、elevation 均为 0，kind 为 Fixed，passes 为 Both，powered 为 true，type 为 Standard。

`q0/q1/q2/q3` 表示绕 X 的 0/90/180/270°，对应 pose24 索引 **0/1/4/11**。房间旋转，重力与散放箱子的世界位置不跟转。sidecar 的 center 全是箱心相对房间 JSON 原点的世界轴坐标，不能当作壳的旋转局部坐标。

玩家走 4 m/s，跳跃顶点 1.1 m，可登 ≤1.0 m 台面，普通台阶 0.3 m。不要求站箱够高门。房内转身、观察、走到推行侧、离开门槛与旋转安全带的准备不计求解器动作，但属于机器人验收内容。推箱按房间轴向分段，不能用一条斜线边省略对齐。

门的 `[BOX]` / `[MAN]` 标记必须同时有字形与扫描器通行规则，不能只用红色。红框表示可重连。风格不写进 JSON；本稿只写允许的关卡标牌。

### 0.2 引入段和任意两翼覆盖

| 已完成的两翼 | F1 补齐 | F2 补齐 |
|---|---|---|
| A+B | A、B 引入作为短复习 | I：自环送箱 |
| A+C | B：箱子已在投影点，转一下就掉 | I 作为短复习 |
| B+C | A：箱子替人进入封闭压板室 | I 作为短复习 |

A、B、I 都在唯一主线上，各只有一项能推进的局部任务：A 推箱过固定 `[BOX]` 门；B 旋转已对准的箱子；I 推箱过固定东→西自环。没有目标选择、错误接收室或致命落口。保留正常的反向旋转、走动和扫描，不新增输入锁；“一种操作”指一种局部解题动作，并非禁用其他按键。做错旋转方向可原路转回。

F1 的引入用两只箱子：`Box_Intro` 留在 PA；`Box_Parcel` 从 B 落入 R，继续完成主谜题。F2 的 `Box_Intro` 留在 I；另一只 `Box_Parcel` 单独走完三站。没有第三只箱子，也不用回收引入用箱。

### 0.3 出口盒、压板与玩家占用

出口盒为门内 2.2×2.2×1.0 m。游戏数据校验禁止 fixture 的完整包围盒与门前 0.8 m 触发区重叠。因此不能把常规 1.6 m Tray 直接塞进贴地墙门的出口位置。

本稿采用两种合法落点：

- F1 PA/P：箱子从天花板出口盒下落，板在同一 x/z 投影的地面。PA 板心 `(0,0,-0.6)`、inner 1.6；P 板心 `(0,0,0)`、inner **2.22**；两者 rim 0.1、depth 0.02。PA 居中落箱两侧各有 0.3 m 余量。P 的整箱容许偏心为每轴 ±0.61 m，覆盖2.2 m门洞映射保留的 ±0.6 m偏移，并留每侧0.01 m余量；先转后推也须落在 inner 内，不能靠压框通过验收。
- F2 I/L：西门门槛为 0.3 m，地面小盘在出口盒下方，板心 `(-3.49,0,0)`；inner 0.8、rim 0.1、depth 0.02。盘框完整范围 x=`[-3.99,-2.99]`、z=`[-0.5,0.5]`、y=`[0,0.02]`；门触发区最低 y=0.15，净隔 0.13 m。1 m 箱子压在盘框上，落稳箱心 y=0.52，箱心投影在板内；箱子外沿超出 inner 0.1 m，但与压板感应体仍有 0.38 m 高度重叠。此处**不是整只箱子都在 inner 内**，须由机器人确认接触稳定性。

接收室 PA/P 无玩家入口。F2 人走 `[MAN]` 旁路，不能跟进主箱的两个投递门。L/I 的西门也为 `[BOX]`，避免玩家走自环时挤开已落板的箱子。L_E 保持 Both，改连 X 后才作为玩家出口。

两份 sidecar 为**每个 Socket**登记 `playerArrivals`，每间房各有一个安全锚点；没有 room-only 到达。锚点表示落稳并走离出口后的检查站位，房内走路仍按原房间抽象免费，不宣称这些坐标是刚性穿门的瞬间位置。旋转前、推箱前须先站到安全地面；不把长距离走动藏成跨房间动作。

| 房间 | F1 玩家锚点 | F2 玩家锚点 |
|---|---|---|
| A / I（出生） | A `(1.5,0.9,-1.5)` | I `(1.5,0.9,-2.5)` |
| PA / E | PA `(2,0.9,-2)`，不可进入 | E `(1.5,0.9,-1.5)` |
| B / R | B `(1.5,0.9,-1.5)` | R `(1.5,0.9,-1.5)` |
| R / S | R `(1.5,0.9,-1.5)` | S `(1.5,0.9,-2)` |
| P / V | P `(2,0.9,-2)`，不可进入 | V `(1.5,0.9,-1.5)` |
| X / L | X `(1.5,0.9,-1.5)` | L `(1,0.9,-2.75)` |
| X | — | X `(1.5,0.9,-1.5)` |

所有坐标均为房间相对坐标、胶囊包围盒心，默认 half `(0.35,0.9,0.35)`。I/L 的玩家落点在东半，和西出口盒、板以及北侧箱子接收点分开。没有利用堵出口迫使玩家解题。

### 0.4 相对 v0.1 的偏离与具体化

| 编号 | 关卡 | v0.1 / 本次要求 | v0.2 处理 | 原因与影响 |
|---|---|---|---|---|
| F-D1 | F1 A 引入 | `[BOX]` 门 + 出口盒里的板 | 固定墙门送到 PA 天花板出口盒，箱子再落到地面投影的板 | **偏离“板直接在三维出口盒内”的字面要求**。避开 `FixtureLayout.Validate` 的门触发区禁放规则；仍是一推即亮，玩家不能进入。需 lead 向用户说明此项 |
| F-D2 | F2 C 引入及终站 | 东门推出、西门回来；未定门槛和板尺寸 | I_W/L_W 门槛 0.3 m；使用 inner 0.8 的浅盘，箱子落在框上压板 | 保持西墙落点，同时通过 fixture/触发区校验。接触方式需机器人验收，不按“整箱落在盘内”描述 |
| F-D3 | F2 三站 | 各站分别对应 B、A、C | 第一站 R_drop 也标 `[BOX]`；S_box 是第二次 `[BOX]` 投递，且单独 forbid 必需 | 防止玩家跟箱跳入 S、跳过服务路线和旋转复位。F1 已教过此标记，没有新增教学依赖 |
| F-D4 | F2 C 引入 | 原 C 翼的自环可供人走 | I 两端均 `[BOX]`；L_W 为 `[BOX]`，L_E 改连 X 后允许玩家 | 引入只留下送箱动作，避免无意跟门触发 nudge、挪走压板箱；普通自环和 CONNECT 的原机制不变 |
| F-D5 | F1 P 接收盘；机器人第2轮 | 原 inner1.6，整箱只容许 ±0.3 m偏心 | 仅将 Tray_P/Plate_P 的 inner 扩为2.22；中心、rim、depth、门和命名点位不变 | Unity 已测先转后推落在世界 `(23.97,0.53,12.60)`，z偏心0.6 m，箱沿距盘心1.1 m而原inner半宽仅0.8 m。`ObjectTraversal.ExitPosition` 保留偏心，不吸附到spot；扩盘覆盖真实落点，仍要求整箱在inner内、持续供电 |

其余是骨架允许范围内的细化：F1 六房、F2 七房，各两只 1 m 箱；不采用可选限尺寸门；终章死局上限 ≤2，本稿两关均为 0，没有新增惩罚室。关名、顺序、A×B / A+B+C 签名、主线引入和三站先后均保留。

### 0.5 求解、步数与复现

从仓库根目录运行；`solve.py` **按游戏 JSON 的 levelId** 读取自身目录下 `levels/<levelId>.solver.json`，与游戏 JSON 所在目录无关。这里直接读取 `Documentation/GDD/c2/`，没有复制、软链接或修改工具。

```sh
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 Tools/LevelSolver/solve.py Documentation/GDD/c2/Level_C2_F1_Tipping.json --forbid rotate --forbid box-via:R_box --forbid rotate:R:X --cap 100000 --max-solutions 12 --json /tmp/c2f-f1-final.json
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 Tools/LevelSolver/solve.py Documentation/GDD/c2/Level_C2_F2_SortingOffice.json --forbid rotate:R:X --forbid box-via:S_box --forbid box-via:L_E --forbid connect:L_E:L_W --cap 100000 --max-solutions 3 --json /tmp/c2f-f2.json
```

每个 `--forbid` 是独立实验，不叠加。命令预期退出码 **3**，因为所要求的禁用实验不可解；不是输入错误。所有结果 `model:ch2`、`complete:true`，未触及 cap。`--max-solutions` 只限打印，不限制穷举和精确解数。

每次穿房、旋转、连接、同房间 spot 推行或 `box-via` 各计 1。自动落箱、注视、推行距离、等待落稳和房内步行不另计步。Goal-room 是搜索终点；实际还需走到中央 2×2×2 m Goal。死状态指不使用 Reset 已无到达 Goal 的路径；Reset 不参与 BFS，也没有用它抹掉死局。

## 1. 2-F1 — TIPPING（翻卸）

> 签名转折：只许箱子的高墙门推不上去；先把箱子对准它的地面投影，再转房间，让门来到箱子脚下。送完箱子还得把房间转回，给自己恢复出口。

### 1.1 世界布局 ASCII

```text
俯视：+Z 向上，间距按房间原点 12 m；连线表示传送连接，并非物理走廊。

z=24                 +------------+
                     | X  Goal    |
                     +-----^------+
                           | R_exit↔X_in，Plate_P 供电
z=12 +------------+  +-----+------+  +------------+
     | B [R]      |  | R [R]      |  | P 密封板室 |
     | 箱已对准   | => 天花板接箱 | => 天花板落箱 |
     | 转一下就掉 |  | 对齐→转→回 |  | Plate_P    |
     +-----^------+  +------------+  +------------+
           | A_next↔B_in，Plate_A 供电
z=0  +-----+------+  +------------+
     | A 出生     |窗| PA 密封板室|
     | 固定 [BOX] |=>| 天花板→板  |
     +------------+  +------------+
       x=0             x=12            x=24

箱子：Box_Intro A→PA（留下）；Box_Parcel B→R→P（留下）。
玩家：A→B→R→X；PA/P 永远进不去。
```

含墙外包围盒约 32.5×8.5×32.5 m。各房间外壳不相交；本关连接均为传送门，不要求外墙贴合。

### 1.2 房间表

| 房间 | 尺寸 | 原点 | 窗 | 用途 |
|---|---|---|---|---|
| A | 8×4×8 | `(0,0,0)` | East / offset0 / 台0.3 / 3.6×3，框0.1 | A 引入；出生 `(1.5,0,-1.5)` 朝北；BOX 投递、出口供电反馈 |
| PA | 8×4×8 | `(12,0,0)` | West，同 A | 封闭引入接收室；Tray_A 心 `(0,0,-0.6)`，Plate_A 供 A_next/B_in |
| B | 8×8×8 | `(0,0,12)` | 无 | B 引入；Box_Parcel 在投影中心；X 轴旋转 |
| R | 8×8×8 | `(12,0,12)` | 无 | 主翻斗；接箱、两段对齐、连接、翻卸、复位 |
| P | 8×4×8 | `(24,0,12)` | 无 | 封闭终点压板；Tray_P 心 `(0,0,0)`，Plate_P 供 R_exit/X_in |
| X | 8×4×8 | `(12,0,24)` | 无 | Goal 心 `(0,0,0)`、size `(2,2,2)` |

PA 的盘参数为 inner1.6 / rim0.1 / depth0.02；P 为 inner2.22 / rim0.1 / depth0.02（F-D5）。PA 与 P 没有玩家旁门，不存在人代替箱子踩板抢门的路线。

### 1.3 Socket 表

下表省略 `Socket_`。全部初始连接见“连接”，只有 R_box/P_in 待 CONNECT。

| Socket | 面、位置 | 通行 / kind | q0 类别与门槛 | q1 类别与门槛 | 初始连接、供电与发现 |
|---|---|---|---|---|---|
| A_box | North | BOX / Fixed | LowWall 0 | 不旋转 | ↔PA_in；出生发现 |
| A_next | South | Both / Fixed | LowWall 0 | 不旋转 | ↔B_in；初始断电，Plate_A 控制；出生发现 |
| PA_in | Ceiling，up North | BOX / Fixed | CeilingHatch 4.125 | 不旋转 | ↔A_box；不需要远端发现即可用固定连接 |
| B_in | South | Both / Fixed | LowWall 0 | CeilingHatch 8.125 | ↔A_next；Plate_A 控制；入 B 发现 |
| B_drop | North，elevation2.9 | Both / Fixed | HighWall 2.9 | FloorHatch −0.125 | ↔R_recv；入 B 发现 |
| R_recv | Ceiling，offset−2、offsetZ0.8、up North | Both / Fixed | CeilingHatch 8.125 | HighWall 2.1 | ↔B_drop；入 R 发现 |
| R_box | North，elevation2.9 | BOX / Reconfigurable | HighWall 2.9 | FloorHatch −0.125 | 初始未连；入 R 发现 |
| R_exit | West | Both / Fixed | LowWall 0 | HighWall 2.9 | ↔X_in；初始断电，Plate_P 控制；入 R 发现 |
| P_in | Ceiling，up North | BOX / Reconfigurable | CeilingHatch 4.125 | 不旋转 | 初始未连；`discovered:true`，见视线表 |
| X_in | South | Both / Fixed | LowWall 0 | 不旋转 | ↔R_exit；Plate_P 控制；不用远看发现 |

R 的 q2：R_recv 是地面口，中心 `(-2,-0.125,-0.8)`，与原接箱点 `(-2,0.5,+0.8)` 错开 1.6 m，箱子不完整适配 2.2 m 洞口，不能意外退回 B。R_exit 在 q2/q3 分别为门槛5.8/2.9的 HighWall，**只有 q0 能去 X**。q1 卸箱时，R_recv 与 R_exit 两个人可用门均为 HighWall，必须再转。

### 1.4 视线表

| 观察或发现 | 证明口径 | 对主线的作用 |
|---|---|---|
| A→PA 地面板 | 站立眼位 `(3.36,1.65,0)` 看 `(12,0.025,-0.6)`；同 CLAIM 的密封膜、实体与玻璃规则，`solid=False, membrane=False, glass=True` | 推之前看到盒下的板；A 箱在北侧，不挡这条射线 |
| B_drop、R_recv/R_box/R_exit | 进入所属房间即发现 | 不依赖远端窗或跳跃视线 |
| P_in | 游戏 JSON `discovered:true` | P 是无玩家入口的已登记投递室；A 的预置标牌 `P / [BOX] / PLATE` 对应扫描器目标名。明确是作者预先登记，**不声称从 R 看得到 P 内部** |
| A→R_exit | 不要求从 A 远看；最终求解器 warnings=[] | 这是 Fixed 门，且入 R 后本地必发现，不把它当远端连接目标 |

R 是可旋转房间，严格无窗。本关只有一个可重连目标 P_in，不做看不见的好坏接收室选择。预置发现与标牌在 Reset 后仍须恢复，不能只在首次加载有效。

### 1.5 初始状态与 spot

A/B/R 均 q0；R_box/P_in 未连。A_next/B_in、R_exit/X_in 为 `powered:false`；其余门有电。Box_Intro 箱底 `(0,0,2)` 在 A；Box_Parcel 箱底 `(0,0,0)` 在 B，恰在 B_drop 转成地面后的投影点。

| 箱子 / spot | 房间 | 相对箱心 | 压板 |
|---|---|---|---|
| Box_Intro / A_start（start） | A | `(0,0.5,2)` | 无 |
| Box_Intro / PA_plate | PA | `(0,0.5,-0.6)` | Plate_A |
| Box_Parcel / B_mark（start） | B | `(0,0.5,0)` | 无 |
| Box_Parcel / R_recv | R | `(-2,0.5,0.8)` | 无 |
| Box_Parcel / R_align | R | `(0,0.5,0.8)` | 无 |
| Box_Parcel / R_mark | R | `(0,0.5,0)` | 无 |
| Box_Parcel / P_plate | P | `(0,0.5,0)` | Plate_P |

A_start→A_box 的 +Z 路径无 fixture；两端 BOX，玩家留在 A。R_recv↔R_align 是长2 m 的 X 轴推行；R_align↔R_mark 是长0.8 m 的 Z 轴推行，各方向均有站立推行侧，室内无障碍。四个同房间有向边都显式声明；没有把两个对齐动作合为斜推。B→R、R→P 由舱口自动结算，无虚构的跨房间 `to` 边。

### 1.6 主解：10 步

选用“先摆正、再旋转”的最短解，避开边推边落的连续时序差异。

| 步 | 求解器动作 | 玩家看到和要做的事 |
|---|---|---|
| 1 | `box-via Box_Intro A_box->PA_in` | 看 PA 的板，向北推箱；它从 PA 顶口落板，A_next/B_in 亮 |
| 2 | `traverse A_next->B_in` | 走南侧已供电门，进入 B |
| 3 | `rotate B X+` | 站开箱子，转一次；B_drop 变地面口，箱子自动到 R_recv，玩家仍在 B |
| 4 | `traverse B_drop->R_recv` | 自己下到 R；落稳后离开箱顶/门槛，走到安全锚点 |
| 5 | `box Box_Parcel R_recv->R_align` | 从箱西侧沿 +X 推2 m |
| 6 | `box Box_Parcel R_align->R_mark` | 换到箱北侧沿 −Z 推0.8 m，箱子正对地面投影 |
| 7 | `connect R_box P_in` | 高处 BOX 红框接到已登记的 P 顶口 |
| 8 | `rotate R X+` | R_box 变地面口；箱子自动落 P_plate，R_exit/X_in 通电；R_exit 同时升成高墙门 |
| 9 | `rotate R X-` | 复位到 q0，给自己恢复 West 低墙出口 |
| 10 | `traverse R_exit->X_in` | 到 X，再走到中央 Goal |

目标熟手3–4分钟，首次4–6分钟。预算：两个引入45–70秒，主房间辨认出口/落点和对齐60–90秒，连接、卸箱、恢复与反馈35–60秒。已知答案的纯执行可能低于目标；不能把此预算当计时验收，也不加空等补时长。

### 1.7 替代解、错误路线与死局边界

最短解的差异来自 R 内的安全准备顺序：连接可提前；可先转 q1，再把箱子推向已接通的地面口；也可先把箱子推到封闭口上，再 CONNECT 触发落箱。完整最短解数见下表。它们都要经历 R 的 q1 卸箱和 q0 出门，不存在只转引入 B 就通关的解。

先转后推的替代解只在理想 spot 模型中保证同落点；连续推进时箱子一旦失去支撑就不再接受水平推力，可能在距孔中心约0.6 m处下坠。`ObjectTraversal.ExitPosition` 将此偏移保留到P，入场为约 `(0,3.49,0.6)`，不会吸附到P_plate。P盘按每轴 ±0.6 m的出口映射范围扩为inner2.22，仍须按机器人项验收整箱入盘与持续供电。主解先对准后转，落箱时没有水平推进。

| 错误或边界 | 能否恢复 | 画面预判与处理 |
|---|---|---|
| B 转错方向、R 未对齐就转 | 可恢复 | 预览显示门去天花板或投影未覆盖箱；转回继续摆正 |
| R 没接 P 就转 | 可恢复 | 地面膜仍实心，箱子暂留；接通即落，或先复位 |
| R 卸箱后不复位 | 可恢复 | West 门亮了，但门槛2.9 m，扫描器显示 HighWall；不要求站箱够门 |
| 从 R 的 q2 接收口回 B、再回主路 | 可恢复，绕路 | 入 B 后可以旋转找回 A/B 路；不是主解 |
| 求解器 live→dead frontier | **空；0 条，0 死状态** | 本关不布置致命入口，符合终章 ≤2。引入 A/B 也没有死亡入口 |

Reset 一直可用，但不是上述恢复路线的依据。任意推偏、墙角卡箱、动画中途接触不在命名点位图内；若机器人发现新的实际死局，要调整几何或如实补边界，不能把离散零死局当成全连续空间保证。

### 1.8 forbid 证明

| 实验 | 最短 / 最短解数 | 可达状态 | 死状态 | 结论 |
|---|---|---|---|---|
| 基线 | **10 / 12** | 83 | 0 | 主解存在，frontier=[] |
| `--forbid rotate` | 无 / 0 | 4 | 4 | 不可解，不能把引入和主翻斗都略过 |
| `--forbid box-via:R_box` | 无 / 0 | 72 | 72 | 不可解，主箱必须穿 BOX 高墙/舱口；覆盖自动落箱，不只禁手动 `box-via` |
| `--forbid rotate:R:X` | 无 / 0 | 19 | 19 | 不可解；补强证明主房间 R 的旋转必需，避免全局 rotate 只证明 B 引入 |

第2轮 F-D5 修改前后，均以 Assets 中的游戏JSON及 `--max-solutions 0` 重跑基线和上述三个独立forbid；两轮均完整穷举（`complete:true`），表中统计逐项相同，基线 `frontier=[]`。扩盘未改命名点位或解法要求；连续偏心落箱仍待Unity复测。

### 1.9 教学要点与所需系统

A 的栅条门、玻璃后的板和玩家被挡的反馈教“箱子替我去”；B 把箱子预摆好，只教“门变地面口就会掉”；R 要玩家把这两件事合用。高墙门、旋转预览和地面投影承担提示，不用提箱、吸箱或隐藏开关。

只需已有 ObjectTraversal、双端通行规则、自动舱口落箱、ROTATE、CONNECT 替换语义、Floor Tray/PressurePlate、发现快照、Goal 和 Reset；没有新增系统。远端 P 的初始发现是数据行为，不需要改发现代码。

### 1.10 机器人测试要点

1. 按1.6逐步跑主解；每次落箱先等接触和压板 debounce 稳定。核对 PA 入场箱心 `(0,3.49,-0.6)` 后落到 `(0,0.5,-0.6)`；B→R 入场 `(-2,7.49,0.8)` 后落到 `(-2,0.5,0.8)`；R→P 入场 `(0,3.49,0)` 后落到 `(0,0.5,0)`。三者均由出口盒落地，不是任意选 spot。
2. 核对2 m、0.8 m 两段对齐路线和双方推行侧均无障碍。R q0 高墙门的门槛2.9 m，不能把箱子从地上直接推出；R q1 投影中心才可落箱。
3. R q1 的 R_recv/出口分别为门槛2.1/2.9 m；q2 的接收口 z=−0.8，与箱子原位 z=+0.8 不重合。按实际姿态算地面，不能仍用 JSON 的初始 y。
4. 玩家经高处/顶口到达后可能站在箱顶或门槛上。先走落地、离开触发区，再 ROTATE；用真实 FeetPosition 确认安全带，不把求解器锚点当瞬间传送坐标。
5. 故意在 R_mark、PA/P 出口投影处布置占用做拒绝验证；主解安全锚点不能挡落箱。PA/P 对玩家必须为 TypeBlocked，不能借隔壁板代踩抢门。
6. 分别在箱子已到 PA、R、P 时 Reset；壳先复位，箱子再回 A/B，门恢复初始连接/电源，P_in 仍在开局已发现集合。暂停/Reset 不保留旧位移输入。
7. 先转后推的替代解另测连续下坠偏移：一旦完整进入孔，落箱时可能尚未到 R_mark。按实际Tray_P的inner2.22核对整箱入盘，位置skin容差0.01 m；箱心y应为约0.505 m，而非框顶约0.525 m。确认玩家留在R时Plate_P持续亮至少2秒；偏移若使箱子压框、板不亮或归属错误，不得把它当作已验收替代解。主解不依赖该时序。

## 2. 2-F2 — SORTING OFFICE（分拣站）

> 签名转折：箱子依次走翻斗、BOX 投递口和东→西自环；我走服务旁路。最后把同一扇红框门从送箱路线改成自己的出口，箱子留下供电。

### 2.1 世界布局 ASCII

```text
俯视：+Z 向上。==> 为箱子，-- 为玩家固定连接。

z=24 +------------+  +------------+  +------------+
     | R [R]      |==> S 分拣站   |  | X  Goal    |
     | 对齐→翻卸  |  | 顶口接箱   |  +-----^------+
     | 再复位出门 |  | 东 [BOX] ==|==╗      | L_E 改连 X_in
     +-----+------+  +-----+------+  ║      | Plate_L 供电
           |               | MAN     ║      |
z=12 +-----+------+  +-----+------+  ║+-----+------+
     | E 门厅     |--| V 服务廊   |-->| L 回环站   |
     | 两条人路   |  | MAN 旁路   |  ╚>东半顶口   |
     +-----+------+  +------------+   | 东 E→西 W  |
           | Plate_I 供电             | 坎西压板   |
           |                          +------------+
z=0  +-----+------+
     | I C 引入   |   x=0             x=12            x=24
     | E→W 自环   |
     | 坎西压板   |
     +------------+

主箱：R --转成地面口--> S --[BOX]墙门--> L东半 --自环--> L西板。
玩家：I→E→R→E→V→S→V→L→X，必须与箱子分路。
```

含墙包围盒约 32.5×8.5×32.5 m。L 与 I 的坎都是 Block：中心 `(0,0.125,0)`，size `(0.25,0.25,8)`，从南墙封到北墙。玩家可跨0.25 m；箱子只能越≤0.1 m 沿，不能从缝隙绕到西半。

### 2.2 房间表

| 房间 | 尺寸 | 原点 | 窗 | 用途 |
|---|---|---|---|---|
| I | 8×4×8 | `(0,0,0)` | 无 | 唯一 C 引入；出生 `(1.5,0,-2.5)`；固定 BOX 东→西自环、矮坎、Tray_I/Plate_I |
| E | 8×4×8 | `(0,0,12)` | 无 | 主线门厅；北去 R，东去 V；标牌列三站顺序 |
| R | 8×8×8 | `(0,0,24)` | 无 | 第一站；X 单轴翻斗，Box_Parcel 初始在东侧 |
| S | 8×4×8 | `(12,0,24)` | 无 | 第二站；顶口接箱，东墙 BOX 投递；南门只许人 |
| V | 8×4×8 | `(12,0,12)` | 无 | 人的服务廊，通 E/S/L；不承载箱子路线 |
| L | 8×4×8 | `(24,0,12)` | North / offset0 / 台0.3 / 3.6×3，框0.1 | 第三站；顶口在东半、坎、西出口板、两扇红框 |
| X | 8×4×8 | `(24,0,24)` | 无 | 南墙红框入口；中央 Goal 心0、size2×2×2 |

Tray_I/Tray_L 均为0.3所述小浅盘，板分别给 I_next/E_in、X_in 供电。R/S/L 中没有中继压板，也不需要多只箱子接力。

### 2.3 Socket 表

| Socket | 面、位置 | 通行 / kind | 类别、门槛 | 初始连接、供电与发现 |
|---|---|---|---|---|
| I_E | East | BOX / Fixed | LowWall 0 | ↔I_W，固定同房间自环；出生发现 |
| I_W | West，elevation0.3 | BOX / Fixed | LowWall 0.3 | ↔I_E；出生发现；盘在下面，玩家不能跟进 |
| I_next | North，offset2 | Both / Fixed | LowWall 0 | ↔E_in；初始断电，Plate_I 控制；不与全深矮坎重叠 |
| E_in | South | Both / Fixed | LowWall 0 | ↔I_next；Plate_I 控制 |
| E_R | North | Both / Fixed | LowWall 0 | ↔R_in |
| E_V | East | Both / Fixed | LowWall 0 | ↔V_E |
| R_in | South | Both / Fixed | q0 LowWall0；q1 CeilingHatch8.125 | ↔E_R；入 R 发现 |
| R_drop | North，elevation2.9 | BOX / Fixed | q0 HighWall2.9；q1 FloorHatch−0.125 | ↔S_recv；玩家不能跟箱走 |
| S_recv | Ceiling，offsetZ1.5、up North | Both / Fixed | CeilingHatch4.125 | ↔R_drop；箱子下落到室内北侧 |
| S_box | East | BOX / Fixed | LowWall0 | ↔L_recv；玩家不能跟箱走 |
| S_man | South | MAN / Fixed | LowWall0 | ↔V_S |
| V_E | West | Both / Fixed | LowWall0 | ↔E_V |
| V_S | North | MAN / Fixed | LowWall0 | ↔S_man |
| V_L | East | MAN / Fixed | LowWall0 | ↔L_man |
| L_recv | Ceiling，offset2、offsetZ−1.2、up North | Both / Fixed | CeilingHatch4.125 | ↔S_box；落在东半，不压板 |
| L_man | South，offset2 | MAN / Fixed | LowWall0 | ↔V_L；东半到达，不堵顶口落点 |
| L_E | East | Both / Reconfigurable | LowWall0 | 初始未连；入 L 发现；先连 L_W 后改 X_in |
| L_W | West，elevation0.3 | BOX / Reconfigurable | LowWall0.3 | 初始未连；入 L 发现；下方 Plate_L |
| X_in | South | Both / Reconfigurable | LowWall0 | 初始未连且断电，Plate_L 控制；不是预置发现，必须从 L 北窗 CLAIM 发现 |

所有需要远端发现的红框只有 X_in；L_E/L_W 都在本房。前两站使用固定连接，不能把源门直接接到西板或 X 绕过后续站。

### 2.4 视线表

| 必需信息 | 证据 | 设计用途 |
|---|---|---|
| I 东、西门及西板 | 同房间可见，矮坎仅0.25 m，不挡站立视线 | 唯一引入任务；门固定，不需要寻找远端目标 |
| R 高门和箱子的投影点 | 入 R 自动发现；旋转预览 | 箱子初始偏东2 m，不能只照抄 F1 引入的立即旋转 |
| S 箱子、东 BOX 门和南 MAN 门 | 入 S 自动发现、同房间无障碍 | 箱子走东、人走南返回 V |
| L 两扇红框、矮坎与西板 | 入 L 自动发现，站立可跨坎观察 | 先形成同房间连接，送箱后再换目标 |
| **L→X_in** | CLAIM `visible`；眼位 **`(20.36,1.65,8.36)`**，方向 **`(0.367596,-0.120129,0.922194)`**，可见样本比例 **0.803125** | 密封膜条件仍能发现，不能靠 AMBIGUOUS 或开门后透视 |

见证眼位在 L 西南地面，玩家从东半跨坎可达；与西侧箱子落点 z=0 错开3.64 m，不被落板箱挡住。可以先跨坎看 X，再回东半送箱；这段走路不消耗箱子，也不增加死局。初始 X_in 的 `discovered:false`，Reset 后须重新按窗中视线发现。

可复现关键视线与 F1 板面射线，不需要改求解器：

```sh
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 - <<'PY'
import sys, numpy as np
sys.path.insert(0,'Tools/LevelSolver')
from physical_model import LevelModel
m=LevelModel('Documentation/GDD/c2/Level_C2_F1_Tipping.json')
o=np.array([[3.36,1.65,0]]); t=np.array([[12,.025,-.6]])
v=t-o; n=np.linalg.norm(v,axis=1)
a,b,c=m.ray_hits(o,v/n[:,None],n-.025)
print('F1 plate',bool(a[0]),bool(b[0]),bool(c[0]))
assert not a[0] and not b[0] and c[0]
m=LevelModel('Documentation/GDD/c2/Level_C2_F2_SortingOffice.json')
visible,witness=m.visible(m.by_id['Room_L'],m.doors['Socket_X_in'],False,True)
print('F2 X CLAIM',visible,witness)
assert visible
PY
```

### 2.5 初始状态、spot 和三站顺序

R 为 q0；I 自环固定接好，其他固定连接见表。L_E/L_W/X_in 均未连接。Plate_I、Plate_L 均未压。Box_Intro 箱底在 I `(2,0,0)`；Box_Parcel 箱底在 R `(2,0,0)`。

| 箱子 / spot | 房间 | 相对箱心 | 压板 / 后续 |
|---|---|---|---|
| Box_Intro / I_east（start） | I | `(2,0.5,0)` | 只能经 I_E 投递 |
| Box_Intro / I_plate | I | `(-3.49,0.52,0)` | Plate_I；留在西半 |
| Box_Parcel / R_store（start） | R | `(2,0.5,0)` | 第一站先沿 −X 对齐 |
| Box_Parcel / R_mark | R | `(0,0.5,0)` | q1 时自动过 R_drop |
| Box_Parcel / S_recv | S | `(0,0.5,1.5)` | 顶口落稳，先沿 −Z 对齐 |
| Box_Parcel / S_align | S | `(0,0.5,0)` | 与东门 z=0 同轴 |
| Box_Parcel / L_recv | L | `(2,0.5,-1.8)` | 顶口落在东半，尚未对齐自环 |
| Box_Parcel / L_align | L | `(2,0.5,0)` | 沿 +Z 移1.8 m，随后经 L_E |
| Box_Parcel / L_plate | L | `(-3.49,0.52,0)` | Plate_L；箱子保持在西门下方 |

同房间推行边全部双向显式列出：R_store↔R_mark 长2 m、S_recv↔S_align 长1.5 m、L_recv↔L_align 长1.8 m；分别沿 X/Z/Z。三处都没有障碍，R 有各姿态实际地板支撑；L 两个 spot 与推行侧均在坎东。S_align→S_box、L_align→L_E 各为对齐墙门的直线 via，I_east→I_E 同理。没有一条普通 `to` 跨坎或跨房间。

主箱的跨房间路线是 R→S→L；R/S 的目的端都是不可从地面返回的天花板口。箱子没有 ROTATE 能力，不能自己回 R，也不能经 MAN 服务门倒流。L 的东西两半没有箱子能越过的地面路，只有 E→W 自环；改连 E→X 之后，箱子仍在西板。因此三站顺序由箱路锁定，玩家先去任一站看一圈也不能改变顺序。

第一站的误转只改变 R 姿态，箱子仍可对齐；第三站的提前改连也能改回。难度目标高于翼第二关，来自同时维护箱路/人路、不同落点的再次对齐和同门分时使用，而不是增加输入时限或诱饵箱。该难度判断仍待试玩。

### 2.6 主解：18 步

| 步 | 求解器动作 | 目的与反馈 |
|---|---|---|
| 1 | `box-via Box_Intro I_E->I_W` | 唯一 C 引入；箱子从东消失、西门下落盘，Plate_I 点亮主路 |
| 2 | `traverse I_next->E_in` | 进入门厅 E |
| 3 | `traverse E_R->R_in` | 先去主箱所在翻斗 R |
| 4 | `box Box_Parcel R_store->R_mark` | 从东侧沿 −X 对齐2 m；箱子不再偏离投影 |
| 5 | `rotate R X+` | 高 BOX 门变地面口；自动落到 S_recv，玩家不能跟门 |
| 6 | `rotate R X-` | 恢复 R_in 的低门，箱子留在 S |
| 7 | `traverse R_in->E_R` | 回 E |
| 8 | `traverse E_V->V_E` | 进入服务廊 V |
| 9 | `traverse V_S->S_man` | 人走 MAN 门进入 S，与箱子会合 |
| 10 | `box Box_Parcel S_recv->S_align` | 沿 −Z 推1.5 m，与东门同轴后再投递 |
| 11 | `box-via Box_Parcel S_box->L_recv` | 箱子单独到 L 东半顶口下；玩家留 S |
| 12 | `traverse S_man->V_S` | 人回服务廊 |
| 13 | `traverse V_L->L_man` | 人走另一扇 MAN 门到 L 东半；箱子出口落点在北侧，不被人堵住 |
| 14 | `connect L_E L_W` | 经北窗先发现 X；此时给箱子接东→西自环 |
| 15 | `box Box_Parcel L_recv->L_align` | 沿 +Z 再对齐1.8 m，不能偏着推入门框 |
| 16 | `box-via Box_Parcel L_E->L_W` | 箱子越过矮坎到西板，X_in 亮；玩家仍在 L |
| 17 | `connect L_E X_in` | 替换自环，L_W 断连，箱子仍留在 Plate_L；这扇门现在供人用 |
| 18 | `traverse L_E->X_in` | 人与箱路在终站完成会合，进入 X 的 Goal |

目标熟手4–5分钟，首次4–6分钟。预算：C 引入20–35秒，三站识路与规划75–110秒，分路接箱/对齐75–100秒，自环、改连与核对35–55秒。E/V 不加等候或额外开关；已知解的纯执行可能更短，尚未实测。

### 2.7 替代解、错误路线与死局边界

精确8条最短解由两类交换组成：R 先对齐后转 / 先转后推落，各2种；L 的“连接自环”和“对齐箱子”可交换，而且同房间 CONNECT 可从 E 或 W 发起，共4种。两者组合为2×4。第17步必须从可供玩家通行的 L_E 改连 X，不能把 BOX 的 L_W 当人的出口。

可以先游览 V/S/L、发现 X，再回 R 送箱；可以先把 L_E 接 X，发现门还没电，再改回自环。这些都更长且可恢复。不能把“先连出口”误写成永久死局。

| 错误或边界 | 后果、恢复 | 画面预判 |
|---|---|---|
| R 箱偏东就旋转 | 箱子不在口上，转回再推；也能在 q1 对齐后落箱 | 预览孔在中心，箱子明显偏2 m |
| 箱已到 S，却想从 R 的 BOX 口跟下去 | TypeBlocked；复位走 E/V | 门楣箱形字与扫描器 BOX ONLY；普通回门此刻在天花板 |
| 在 V/S 尝试让箱子走 MAN 门 | TypeBlocked，不生成移动 | 人形标记；箱路与人路分开 |
| L 未对齐就推向东门 | z 偏1.8 m，超出1 m箱的±0.6 m适配范围；先对齐到刻线 | 门前完整箱心引导线；不把擦框动作当精确落点证明 |
| L_E 提前改连 X | 无电；随时改回 L_W 送箱 | 窗内入口 OFFLINE，西板仍空 |
| 箱子落 L_W 后试图再投回 | 目标门对该箱未武装；箱子也已承担持续供电 | 西板亮、门边箱子保持；主解应改连 E |
| 求解器 live→dead frontier | **空；0 条，0 死状态** | 本关没有致命入口；引入 I 也无死亡入口，符合终章 ≤2 |

边推边落的 R 替代顺序与 F1 同样需要接触/横向偏移验收；主解采用静止居中后旋转。连续偏推、墙角卡住仍属于机器人范围，不能用0死状态掩盖未建模的实际错误。

### 2.8 forbid 证明

| 实验 | 最短 / 最短解数 | 可达状态 | 死状态 | 结论 |
|---|---|---|---|---|
| 基线 | **18 / 8** | **674** | **0** | 主解存在，frontier=[] |
| `--forbid rotate:R:X` | 无 / 0 | 159 | 159 | 第一站必需，不能以引入自环代替旋转 |
| `--forbid box-via:S_box` | 无 / 0 | 506 | 506 | 第二站必需，箱子不能走人的服务路去 L |
| `--forbid box-via:L_E` | 无 / 0 | 630 | 630 | 第三站主箱自环必需；不是只证明开局 I 的自环 |
| `--forbid connect:L_E:L_W` | 无 / 0 | 503 | 503 | 补强自环连接本身必需，提前直连 X 不能绕过它 |

基线与每个独立实验均完整穷举。forbid 下初态已经死，所以 frontier=[]；这些全死状态不是基线中的致命入口，不应加到关卡死局数。

### 2.9 教学要点与所需系统

I 固定东→西投递只复习一个 C 新点。主线随后把 F1 已教过的翻斗和 BOX 路串起来，服务路上的 MAN 标记使玩家能看懂为什么自己要绕路。L 把“自环送箱”和“改连后箱子留下”合成一次收尾，出口是否达成只检查箱子/板/连接的当前状态，不检查玩家执行过的步骤。

只需已有机制：单轴旋转、地面舱口结算、ObjectOnly/PlayerOnly、固定自环、红框自环和 CONNECT 替换、再武装、压板、玻璃发现、Goal/Reset。小盘只调整现有 Tray 参数，不新增触发器或锁。

### 2.10 机器人测试要点

1. 先测 I 的唯一操作与零死局：Box_Intro 从 I_E 经 I_W 的入场箱心 `(-3.49,0.8,0)`，实际落在浅框后为 `(-3.49,0.52,0)`。板须持续亮；不能用玩家先踩板再跑门取代箱子。
2. I/L 矮坎全深封边，0.25 m 高、0.25 m 厚；玩家双向跨越，1 m 箱子不能越过、绕边或被持续推力挤上去。门 I_next/L_man 均 offset2，不与矮坎/0.8 m 触发区重叠。
3. 三条普通推行边及反向边按2 m / 1.5 m / 1.8 m 逐段验证，全部在可达平地、没有 fixture；每次换轴先走到推行侧。箱子主解的落点严格对应：S 入场 `(0,3.49,1.5)`→S_recv；L 入场 `(2,3.49,-1.8)`→L_recv。不可把落点随意吸到 L_align。
4. R_drop 和 S_box 都应只移动箱子，玩家留在源房；确认 R 复位后从 R_in 回 E，V 的两条 MAN 路都不能带箱。L_man 的人到达 x=2、南侧，不能无意站在顶口落点 `(2,0.5,-1.8)` 下。
5. 终站 L_E→L_W 入场 `(-3.49,0.8,0)`、落稳 `(-3.49,0.52,0)`；确认盘框支撑、plate sensing、debounce 和持续电源。1 m 箱跨在0.8 m inner 上是本稿最不确定的物理点，重点测是否晃动、穿地、压不到板或出口占用误拒绝。
6. 自环到达后 `L_W` 只对该箱解除武装，不能来回无限触发；改连 L_E→X 后箱子不能随连接消失。玩家不能从 BOX 的 L_W 走进 X；L_E→X 正常允许人。
7. 求解器中 L_recv 的 z=−1.8 不适配 L_E 门洞：机器人应按主解先推到 z=0，测偏心推门、门框擦碰与落点是否仍落在有效板区。推过门槛离地一两帧时不要提前断言失败，必须等归属、支撑与板稳定。
8. 北窗在全部膜密封时可发现 X_in；从文档 CLAIM 眼位及东半可达眼位都测一次，确认移动箱子不会挡住必要视线。Reset 后 X_in 恢复未发现，重新注视后再出现，不能沿用上次缓存。
9. 在主箱位于 R/S/L、L 的自环接好/已改连时分别 Reset：两只箱子回 I/R，R 回 q0，I 固定自环还在，L 三红框未连，X 灭灯，发现快照恢复。
10. 排除玩家临时踩 Plate_L 抢门：板有效边缘到 L_E 至少7.09 m，按4 m/s需≥1.77秒，远大于0.1秒断电 debounce；也不能站板上远程推东半箱子。I 板到 I_next 同样相隔数米。

## 3. 校验、求解器问题与验收边界

### 3.1 数据校验

```sh
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 Tools/LevelSolver/check_level_json.py Documentation/GDD/c2/Level_C2_F1_Tipping.json Documentation/GDD/c2/Level_C2_F2_SortingOffice.json
```

两份均为 OK。工具沿用旧 C1B 文案，会提示“有箱子 / rotate 应为 false”；这是旧组适用范围提醒，不是第2章的数据错误。没有为消除提醒改动游戏规则。

另逐项对照 `LevelLayout.Validate` 并用现有 `physical_model` 几何补查：

| 检查 | 结果与范围 |
|---|---|
| levelId、roomId、socketId、objectId、fixtureId、plateId | 均非空，要求范围内唯一；两关前缀独立 |
| 正尺寸、墙厚、六轴重力、旋转规则 | 通过；只用 −Y、8 m封顶单轴立方体，安全边0.4，无旋转窗、initialTurns 或非默认重力 |
| 门窗/舱口适配、同面互斥 | 通过；2.2 m 门、每块板至多一个舱口；所有窗只在固定房间，门/窗完整框不相交 |
| 初始连接 | 两端存在、不同Socket、每端只占一次；无 Fold/Cut、cuts、初始折痕或未知type |
| 通行与供电 | objectTraversal开启；passes只用合法枚举，无maxObjectSize；每个压板目标均存在。受控门显式powered:false |
| Fixture 完整内包围盒、全部门触发区 | F1两件、F2四件均通过；含Tray完整框而不只是plate面；I/L全深坎与门错开 |
| 初始箱子 | 全在所属室内，箱底y=0；不与任何Fixture完整包围盒相交 |
| Goal、出生 | 唯一出生室；Goal为固定室，尺寸为正且完整在室内；房间含墙外包围盒不相交 |
| abilities/hints | 非空显式hints；LevelStart→Scan、EnterRotatableRoom→Rotate、RedDoorSpotted→Connect，全部对应已启用动词；fold/cut均false |
| ch2 sidecar | 所有箱子有start；普通push同房间、via源属于该房；落点唯一匹配；每个Socket有玩家到达锚点；无额外供电覆盖 |
| 离线主解重放 / Reset | 10步、18步均逐动作accepted，Goal可达；Reset后的完整离散状态等于initial，含连接、姿态、箱子、武装、发现和玩家锚点 |

没有执行 C# `Validate` 或 Unity JsonUtility；lead 生成场景时仍需调用权威校验，并跑机器人。上述几何检查不替代这一项。

### 3.2 求解器问题：旋转后静止箱子的再武装

发现一个可独立复现的问题，**没有修改工具**：箱子从墙门到达后该目标门未武装；玩家从另一门进入目标房间并旋转它，门已远离箱子，但箱子世界位置未变时，模型没有刷新它的未武装集合。按距离再武装契约，门应重新武装。

复现命令只在内存建立测试布局，不写仓库文件：

```sh
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 - <<'PY'
import sys
sys.path[:0]=['Tools/LevelSolver','Tools/LevelSolver/tests']
from test_ch2 import wall_case
from test_solver import door
from solve import Level
from physical_model import distance_to_opening
raw,side=wall_case()
b=raw['rooms'][1]; b['size']=[8,8,8]
b['rotation']={'allowedAxes':['X']}; b['ceiling']=True
raw['rooms'][0]['doors'].append(door('aw','East'))
b['doors'].append(door('bw','East'))
raw['connections'].append({'a':'aw','b':'bw'})
l=Level(raw,side); s=l.initial()
for move in [('box-via','box','a','b'),('traverse','aw','bw'),('rotate','B','X+')]:
    r=l.replay(s,move); assert r.accepted
    s=r.state
c=l.ch2.position('box',s.boxes[0])
print('disarmed',s.disarmed)
print('distance-minus-half',distance_to_opening(l.frame(s,'b'),c)-.5)
PY
```

实际：`disarmed (frozenset({'b'}),)`，`distance-minus-half 7.125`。期望：距离已严格大于0.5 m，应为 `frozenset()`。问题位置在静止箱子未触发位移时的再武装刷新；不据此推断运行时也有同一问题。

**本稿证明不经过该情形**：F1 所有跨门目标都是顶口，箱子落地时已远离开口而重新武装；F2 的 S/L 顶口同理，I_W/L_W 的目标房间不旋转，且主线不再穿回该门。F1 接收舱口错位还避免箱子意外退回 B。以上统计保留原工具，不用手工修正数值。

### 3.3 物理与节奏验收

最优先的物理项是 F2 两个0.8 m浅盘：离线几何证明箱子会停在框上，运行时 PressurePlate 用重叠体感应，仍需确认 PhysX 接触、皮肤宽度与短暂离地不会造成灯闪或掉箱。其次是 F1 的8 m接箱、实际落稳后的玩家站位，以及两关“先转后推”替代解的偏心落箱。每关机器人要点已给出坐标、路径与预期反馈。

模型没有连续推行、玩家临时踩板、任意墙角卡箱、逐帧旋转/下坠/再武装竞争，也不保证强推到任意位置都能恢复。两关的零死状态是**命名点位、允许边和锚点内的完整穷举结果**；时长、比翼第二关更难、入口可读性和所有点位外操作必须实测。没有为了提高搜索步数增加新机制或不可见惩罚。
