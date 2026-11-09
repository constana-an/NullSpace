# NULL SPACE — 第 2 章翼 A 详细设计 v0.2

| 字段 | 内容 |
|---|---|
| 分组 | A 分拣：2-A1 BOX ONLY（只许箱子）、2-A2 TWO SIZES（大小） |
| 日期与状态 | 2026-11-09；游戏 JSON 草案与 ch2 sidecar；离线完整穷举通过，物理与时长待机器人/试玩验收 |
| 基线 | `CLAUDE.md`、`Levels_C2_v0.1.md`（用户已确认）、`Ch2_ObjectTraversal_Design.md`、`LevelLayout.cs`、求解器 README 与 `test_ch2.py` |
| 文件 | 本目录两份 `Level_C2_A*.json`；`Tools/LevelSolver/levels/` 两份同 levelId 的 `.solver.json` |
| 依赖 | 教学三关、第一章推箱/压板/CONNECT/注视发现、本翼的 passes、maxObjectSize、小箱；不要求翼 B/C |

## 0. 共用规则与验证口径

### 0.1 能力、坐标与完成条件

两关均为 `objectTraversal:true`、`abilities:{scan:true,rotate:false,connect:true,fold:false,cut:false}`。没有 FOLD、剪、光束、旋转或自环送箱。风格不进 JSON；沿用第一章风格，由 lead 配置。所有房间固定、封顶，重力 `(0,-1,0)`，墙厚 0.25 m，门洞 2.2×2.2 m，框厚 0.15 m，SocketType 均为 Standard、enabled 均为 true。

房间原点为世界地板顶面中心。North=+Z、East=+X；North/South 的 offset 沿 +X，East/West 沿 +Z。表中位置无特别说明时为房间局部坐标。对象 JSON 的 position 为底面中心，sidecar center 为箱心；signs.position 为世界坐标。两关出生点 JSON 为脚底坐标；玩家占用锚点是胶囊包围盒中心，高 0.9 m。

玩家走 4 m/s、跳跃顶点 1.1 m、可登 ≤1.0 m 台面、台阶 0.3 m；箱子大 1 m、小 0.5 m。主解只在平地推行和经现有墙门/天花板出口落箱，不需要站箱够门。Goal 均在 X 中央，底面中心 `(0,0,0)`、尺寸 `(2,2,2)`；进入 X 后还需走到 EXIT 垫。

### 0.2 出口盒、托盘与供电

`LevelLayout.Validate` 禁止 fixture 与门洞及其内侧 0.8 m 触发区重叠。直接把 Floor Tray 放在普通地面墙门出口会违反此条。两关的封闭投递间因此把目标墙门门槛提高到 **0.3 m**；玩家仍受 ObjectOnly 限制。托盘高 0.02 m，在触发区下方，箱子出门后自然落下约 0.28 m。

托盘统一 `inner:1.6 / rim:0.1 / depth:0.02`。托盘整体宽 1.8 m；近墙边贴室内边界。箱子出口深度按运行时夹取：大箱中心距墙 0.51 m、小箱 0.26 m。近墙侧箱底会搭上 0.02 m 盘沿，故落稳箱心为大箱 **y=0.52**、小箱 **y=0.27**，不是 0.5/0.25。盘内感应区仍有大面积与箱体重叠；`PressurePlate.SenseDepth=0.4 m` 能覆盖它。此结论已由求解器几何结算复核，接触与 debounce 仍需机器人验证。

“瞄准”在本稿中指**出口盒沿重力的落点覆盖压板感应面**：托盘并非整个都塞进原来的 3D 出口盒。大箱有约 0.91×1 m 的底面投影覆盖盘内，小箱约 0.41×0.5 m；边沿仅高 2 cm。封闭间玩家进不去，不能自己踩板抢门。每块板给相应连接的两端同时供电；两块板控制同门时是 OR，A2 的两个关卡门则串联，必须同时持续供电。

### 0.3 求解口径与复现

从仓库根目录执行，解释器为已有 numpy 的 `/opt/miniconda3/bin/python3`，统一设 `PYTHONDONTWRITEBYTECODE=1`。`solve.py` 按游戏 JSON 的 **levelId** 自动找 `Tools/LevelSolver/levels/<levelId>.solver.json`，不按游戏文件所在目录找；本稿无需复制、软链或改工具。

每条 `connect`、`traverse`、同房 `box` 推行边、独立 `box-via` 均计 1 步。注视、房内步行、推行距离和落地不单独计步。最短步数/解数是**本 sidecar 离散图**的精确结果；更细的停推点、任意摆放、绕箱路线与连续物理没有穷举。Goal-room 为终止状态，Reset 不入 BFS，不用 Reset 消除死状态。

`pushes` 明列有向边；本文标为双向的路径在 JSON 中各写两条，未把普通 to 当作穿门。`via` 只送箱，人留在源房间；落点按刚性映射、出口盒夹取和重力结算，唯一匹配已声明 spot。没有为解题任意指定一个远端落点。

sidecar 登记全部 Socket 的 playerArrivals 和 playerStart；每房有一个安全地面锚点，默认 half `(0.35,0.9,0.35)`。可进入房间的锚点位于接门后的平地；把到达后退离门口的短步行合并在 traverse 中，不将它宣称为逐帧穿门位姿。封闭间锚点不可达。两关所有箱子目标房在投递时都没有玩家：A1 是封闭间；A2 的 R 收件时玩家必须仍在 H，P1/P2 是封闭间。主解不靠玩家恰好让开出口，也不触发 nudge。

CLAIM 采用站立眼高 1.65 m、膜全密封的视线。仅 GUARD 可见的 AMBIGUOUS 不用于发现。两关没有 `discovered:true`；自己的门在出生/进入房间时发现。另对压板表面取独立无遮挡站立射线，它只证明可观察落点，不冒充 Socket 发现。

### 0.4 相对 v0.1 的偏离

| 关卡 | v0.1 | 本稿 v0.2 | 原因、保留的意图 |
|---|---|---|---|
| 两关 | 压板在出口盒里 | 封闭投递门门槛提高 0.3 m，板覆盖出口盒的重力落点投影，箱子落到 0.02 m 盘沿 | 避开 Validate 的 fixture/0.8 m 触发区禁重叠；仍须先看投递落点，不能进房补推 |
| A1 | D2 较近、板更显眼 | D2 设在 x=12，D1 在 x=−14；两块板均给同一出口供电，D2 板在中央，门在远端东墙 | 近处的板并非假电源；失败原因确实是落点未命中且人进不去 |
| A2 | 预计 5–6 房、远路中段人先过 MAN 改连 | 定为 H/R/P1/P2/G/X 六房；人经 MAN 进入 R 发现接收端，再连 H 的投递门；大箱从 R 天花板落到平地，另由人推向 P2 | 保留“人先走维护路、回去送大箱”；使用教学已有的天花板出箱，不引入旋转掉箱 |
| A2 | 两板各开一扇必经门 | 独立门厅 G 串联两道 Fixed 供电门，P1 控第一道，P2 控第二道 | 求解器与画面均能确认两块板不可互代 |
| A2 | 可能有“大箱误入限尺寸死房”、小箱占大箱板后死亡 | 只保留一个致命入口：小箱从 H_far 进入 R 时就已失去 P1；大箱在近门仅 TooLarge 拒绝 | ≤2 处死亡边界；如实按 frontier 定死亡时刻，不等到压错板才报死 |
| A2 | 旋转可选 | 不启用旋转；H 的开阔东侧可错身，R 增列两箱误投后的叠落/推离点位 | 解题只用分拣；求解器不会因第二箱落在第一箱上而漏算状态 |
| 两关 | 熟手 2–3 分钟、首次 4–6 分钟 | 保留目标，尚无计时结果；A1 的操作量偏小 | 不用增加无关机关拖时长；A1 尤须试玩确认是否过短，未视为时长验收通过 |

## 1. 2-A1 — BOX ONLY（只许箱子）

> 签名转折：门不让我过，箱子却能替我按板；要选出口落点压着板的那间，不能只选更近的板。

### 1.1 世界布局 ASCII 图

```text
俯视，+Z 向上；所有地板 y=0，图不按比例。

                         H_r [BOX 红框，初始未连]
                                      ↑ 推箱
 +--D1_r[BOX]---+    +-----------------+----------------+    +----D2_r[BOX]--+
 |  板在门下   |窗 ←窗    H：箱→turn→launch           窗→ 窗   板在中央   |
 | 正确落点 ●  |    |      spawn；南门由任一板供电      |    | 出口落点在东墙|
 +-------------+    +----------------H_exit------------+    +--------------+
 D1 (-14,0,0)                         ⇅ Fixed                 D2 (12,0,0)
                                +---X_entry---+
                                |   X / EXIT  |
                                +-------------+
 H_r 可选连 D1_r 或 D2_r；这两间永远不让玩家进入。
```

### 1.2 房间、装置与标牌

窗格式为“面 / offset / 窗台 / 净宽×高”；均带 0.1 m 框。

| 房间 | 原点 | 尺寸 x×y×z | 窗 | 用途 |
|---|---|---|---|---|
| H | (0,0,0) | 10×4×10 | 东、西各 0 / 0.3 / 6×3 | 出生、分拣；北红框送箱，南固定出口 |
| D1 | (−14,0,0) | 8×4×8 | 东 / 0 / 0.3 / 6.4×3 | 正确封闭投递间 |
| D2 | (12,0,0) | 8×4×8 | 西 / 0 / 0.3 / 6.4×3 | 较近的错误投递间 |
| X | (0,0,−14) | 8×4×8 | 无 | Goal、EXIT 垫 |

D1 Floor Tray 中心 `(−3.1,0,0)`，D2 中心 `(0,0,0)`；Plate_D1/Plate_D2 都 powers `[H_exit,X_entry]`。D2 的真实板与其落点有 2.19 m 以上的投影空隙，不能擦边感应。

| 标牌原文 | 世界中心 | yawDegrees | 读牌目的 |
|---|---|---|---|
| BOX ONLY | (0,2.8,4.8) | 0 | 源门上方，先告知类型 |
| 01 / BOX ONLY | (−4.8,3.55,0) | 270 | H 西窗上方，对应 D1 |
| 02 / BOX ONLY | (4.8,3.55,0) | 90 | H 东窗上方，对应 D2 |
| 01 | (−17.8,2.9,0) | 270 | D1 目标门上方，隔窗核对编号 |
| 02 | (15.8,2.9,0) | 90 | D2 目标门上方 |
| EXIT / 01 OR 02 | (0,2.8,−4.8) | 180 | 两板都接出口，排除“第二块是假板”的误读 |

所有字高 0.16 m。灰盒标牌与扫描器 `BOX ONLY` 必须同时可读；红框仍只表示可重连，不能拿红色代替通行类型。

### 1.3 Socket 表

省略 Socket_；没有列出的 offset=0、elevation=0、maxObjectSize=0、powered=true。所有墙门 up 为 +Y。

| Socket | 面 / 门槛 | kind | passes | 初始连接、供电 | 发现 |
|---|---|---|---|---|---|
| H_r | 北 / 0 | Reconfigurable | ObjectOnly | 未连 | 出生 |
| H_exit | 南 / 0 | Fixed | Both | ↔X_entry；初始双方 false | 出生 |
| D1_r | 西 / 0.3 | Reconfigurable | ObjectOnly | 未连 | H 的 CLAIM 视线 |
| D2_r | 东 / 0.3 | Reconfigurable | ObjectOnly | 未连 | H 的 CLAIM 视线 |
| X_entry | 北 / 0 | Fixed | Both | ↔H_exit；受任一板供电 | 入 X |

门槛都 ≤1.0 m，几何分类均为 LowWall；D1/D2 不可进入的原因是通行规则，不是跳跃高度。

### 1.4 视线表

```sh
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 Tools/LevelSolver/physical_model.py Documentation/GDD/c2/Level_C2_A1_BoxOnly.json
```

| 观察房 | CLAIM visible（他房 Socket） | AMBIGUOUS |
|---|---|---|
| H | **D1_r、D2_r** | 无 |
| D1（玩家不可达） | H_r、H_exit、D2_r、X_entry | 无 |
| D2（玩家不可达） | H_r、H_exit、D1_r、X_entry | 无 |
| X | 无 | 无 |

必需发现的站立证人：H→D1_r 眼位 `(−4.64,1.65,−2.64)`、方向 `(−0.99,−0.09,0.12)`，82% 采样射线通过；H→D2_r 眼位 `(−4.64,1.65,−4.64)`、方向 `(0.96,−0.06,0.26)`，84% 通过。都是可步行地板，不用箱顶或跳跃。

同两眼位分别能直视 Plate_D1 世界 `(−17.1,0.03,0)` 与 Plate_D2 `(12,0.03,0)`，射线穿玻璃且不穿实墙/膜。玩家能在送箱前比较“板紧靠门下”与“板在中央”。

### 1.5 初始状态与完整箱位图

出生 `(0,0,−3.5)`，朝北。Box_A 为 1 m，JSON 底面中心 `(−2,0,0)`。所有红框未连；出口已连接但未供电；远端 Socket 不预发现。

| spot | 房间 | 箱心 | 是否压板 |
|---|---|---|---|
| store（start） | H | (−2,0.5,0) | 否 |
| turn | H | (0,0.5,0) | 否 |
| launch | H | (0,0.5,2) | 否 |
| D1_plate | D1 | (−3.49,0.52,0) | Plate_D1 |
| D2_miss | D2 | (3.49,0.5,0) | 否 |

全部推行边：`store↔turn↔launch`；`launch via H_r`。没有 D1/D2 的主动推行边，因为人根本进不去。到 D1 的 arrival 箱心是局部 `(−3.49,0.8,0)`，之后落到 0.52；到 D2 为 `(3.49,0.8,0)`，落到普通地面 0.5。箱子到达后目标门对它解除武装，不会立即倒送。

玩家锚点：H `(0,0.9,−3.5)`、X `(0,0.9,3.5)`；不可达 D1/D2 各 `(0,0.9,0)`。全部与实际箱子落点错开。

### 1.6 主解（最短 5 步）

| 步 | 求解器动作 | 画面与操作 |
|---|---|---|
| 1 | `connect H_r D1_r` | 先从两侧窗发现两个门；对照 01 的板在落点下，选 01 |
| 2 | `box Box_A store->turn` | 从西侧沿 +X 推 2 m，对齐北门 |
| 3 | `box Box_A turn->launch` | 换到南侧沿 +Z 推 2 m |
| 4 | `box-via Box_A H_r->D1_r` | 继续沿 +Z 到门平面；人留 H；隔窗确认箱落盘沿、01 灯亮 |
| 5 | `traverse H_exit->X_entry` | 南门通电，穿门，再走到 X 中央 EXIT |

目标节奏：观察两间投递室 45–75 s，试读类型/连接与推箱 45–75 s，确认供电和出门 15–30 s；熟手约 2–3 分钟、首次 4–6 分钟作为试玩目标。已知答案后的操作明显短于此，不能拿这些预算当实测。

### 1.7 替代解、错误路线与死局边界

三条最短解只区别 CONNECT 插在两段推行的哪个间隙，都是 5 步。先把 H_r 连 D2 看膜、再改回 D1，或把箱子推回 store，都可恢复。连错门本身不死亡；真正的代价发生在箱子穿出去时。

| 全部 live→dead frontier | 最早步 | 转移数；示例 BFS 状态 | 后果 | 事前可预判的画面 |
|---|---:|---|---|---|
| H：`box-via Box_A H_r->D2_r` | 4 | 1；8→10 | 箱留东墙落点，D2 中央板不亮；人被 ObjectOnly 挡住，无法补推；Reset | 02 标牌与扫描器 BOX ONLY；从低窗能同时看见东墙出口和远离它的中央板 |

完整图 15 状态，其中 2 死状态。2 个死状态是送错后连接指向不同目标的结果，不是两处致命入口。D2 的板确实接出口，失败不依赖假电线或隐藏判定。

### 1.8 forbid 证明与求解证据

```sh
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 Tools/LevelSolver/solve.py Documentation/GDD/c2/Level_C2_A1_BoxOnly.json --forbid box-via:H_r --forbid box-via:Box_A:D1_r --forbid connect:H_r:D1_r --max-solutions 3 --json /tmp/c2-a1-proof.json
```

| 实验 | 可解 | 最短步 / 最短解数 | 状态 / 死状态 |
|---|---|---|---|
| baseline，complete=true | 是 | **5 / 3** | **15 / 2** |
| 禁止任意箱穿 H_r | 否 | 无 / 0 | 9 / 9 |
| 禁止 Box_A 穿 D1_r 任一端 | 否 | 无 / 0 | 11 / 11 |
| 禁止 H_r↔D1_r 的 CONNECT | 否 | 无 / 0 | 7 / 7 |

因此必须用箱子独立穿 ObjectOnly 门，玩家不能代箱去踩板。CLI 返回 3 表示所要求的 forbid 实验不可解，是此处的预期成功结果。

### 1.9 教学要点、所需系统与机器人测试要点

教学只落在一个判断上：**箱子可以替人去，但出门后不能再替它补推**。01/02 两个真实供电盘让玩家比较落点，不靠提示直接告诉答案。门洞一样大、类型不同，扫描器补全类型文字；不把小洞几何当作 ObjectOnly。

所需系统均已有：ObjectTraversal、ObjectOnly 双端判定、跨房压板、Floor Tray、CONNECT 替换、玻璃注视发现、Reset、灰盒 signs 与扫描器类型文案。无新动词、无脚本事件。

| 机器人核对项 | 路径/预期与失败判据 |
|---|---|
| 两窗发现与读牌 | 从 §1.4 眼位看 D1_r/D2_r；必须 CLAIM 路径能发现，框上 01/02、BOX ONLY 可辨，托盘不被窗台遮住 |
| H 推行路径 | store→turn 沿 X、turn→launch 沿 Z，均无 fixtures/台阶/洞口；四周有 ≥1 m 换边空间。launch 到北墙门平面继续 +Z，无障碍 |
| D1 瞄准 | arrival 在 2.2×2.2×1 出口盒；沿重力落到 `(−3.49,0.52,0)`，箱底搭 2 cm 盘沿，91% 底面投影覆盖盘内；停稳后板持续亮，不能被盘沿弹到盘外 |
| D2 错投 | 落点 `(3.49,0.5,0)` 与中央板相离，不得误供电；玩家从任意站箱/跳跃尝试都受 TypeBlocked |
| 出口与再武装 | 推箱时膜应允许箱子、拒绝玩家；到 D1 的门对该箱解除武装，落地后不自动倒送。不能依靠推过门槛时离地一两帧判定到达或供电 |
| CONNECT / Reset | 正确送箱后改连仍留箱、仍亮板；错误送箱后 Reset 箱回 store、连接回初始、供电熄灭，发现恢复开局快照（D1/D2 要重新注视） |
| 连续推箱边界 | 故意偏推、贴墙和推至角落；当前 spot 图不证明任意卡角都可恢复。若实测产生额外 live→dead 入口，要调整几何/补模型后重算，不能计入已列的一处送错入口 |

## 2. 2-A2 — TWO SIZES（大小）

> 签名转折：大箱虽在近门旁，却过不了 0.5 m 限制；把小箱留给 P1，大箱走中转远路，人则先过 PLAYER ONLY 门开路。

### 2.1 世界布局 ASCII 图

```text
俯视，+Z 向上；所有地板 y=0，门连接为传送关系，不代表物理贴合。

 +----------P2------------+                       +----------------P1------------+
 | 北墙 P2_receive [BOX]  |                       | 东墙 P1_receive [BOX, MAX .5] |
 |     板在北墙门下       |                       | 板在门下，给第一关卡门供电      |
 +----------南窗----------+                       +-------------西窗---------------+
             ↕ 观察                                                   ↕ 观察
 +----------北窗---------+       +---------H_far [BOX 红框]------------------------+
 | R                    |       |       小箱 far          bypass                 |
 | 接收天花板 R_receive |←箱────|       hub                                     |
 |      ↓ 平地 R_drop   |       |       turn             大箱 near──H_near[MAX .5]→P1
 |          → R_send[BOX]────→P2| H_walk[MAN]                东窗                 |
 | R_walk[MAN]          |⇄人────|                       H_gate（P1 供电）        |
 +----------------------+       +--------------------------⇅--------------------+
  R (−16,0,0)                                             G_entry
                                                     +-------G-------+
                                                     | G_exit P2供电 |
                                                     +-------⇅-------+
                                                     |    X EXIT     |
                                                     +---------------+
 R_receive 初始未连、H 内不可见；先入 R，才能发现并连接它。
```

### 2.2 房间、压板与标牌

| 房间 | 世界原点 | 尺寸 | 窗：面 / offset / 窗台 / 宽×高 | 用途 |
|---|---|---|---|---|
| H | (0,0,0) | 12×4×12 | 东 / 2.5 / 0.3 / 3.4×3 | 两箱交换路线；近门在东墙 −2.5，避开窗口 |
| R | (−16,0,0) | 8×4×8 | 北 / 0 / 0.3 / 6.4×3 | 维护/中转间：人走东墙 −2.5 的 MAN；箱走天花板到地面，再到东墙 +1.5 的 BOX |
| P1 | (16,0,0) | 8×4×8 | 西 / 0 / 0.3 / 6.4×3 | 封闭近板间，只能投 0.5 m 箱 |
| P2 | (−16,0,14) | 8×4×8 | 南 / 0 / 0.3 / 6.4×3 | 封闭远板间，接受大/小箱，但小箱送来会失去 P1 |
| G | (0,0,−16) | 8×4×8 | 无 | 两道供电门串联，无绕路 |
| X | (0,0,−28) | 8×4×8 | 无 | Goal、EXIT 垫 |

Plate_P1 所在 Floor Tray 中心 `(3.1,0,−2.5)`，powers `[H_gate,G_entry]`。Plate_P2 托盘中心 `(0,0,3.1)`，powers `[G_exit,X_entry]`。两道门开局都连接、双方都断电。H/R 没有固定障碍；R 天花板洞口正下方是空地，不是压板，必须再推一次到投递门。

| 标牌原文 | 世界中心 | yawDegrees |
|---|---|---:|
| MAX 0.5 m | (5.8,2.8,−2.5) | 90 |
| BOX ONLY | (−2.5,2.8,5.8) | 0 |
| PLAYER ONLY | (−5.8,2.8,0) | 270 |
| PLAYER ONLY | (−12.2,2.8,−2.5) | 90 |
| R / BOX ONLY | (−16,3.2,0) | 0 |
| BOX ONLY | (−12.2,2.8,1.5) | 90 |
| P1 / BOX ONLY；第二行 MAX 0.5 m | (5.8,3.6,2.5) | 90 |
| P1 / BOX ONLY | (19.8,2.9,−2.5) | 90 |
| P2 / BOX ONLY | (−16,3.55,3.8) | 0 |
| P2 | (−16,2.9,17.8) | 0 |
| GATE 1 / P1 | (0,2.8,−5.8) | 180 |
| GATE 2 / P2 | (0,2.8,−19.8) | 180 |

所有字高 0.16 m。H_near 的本端是 Both/MAX 0.5，远端 P1 是 ObjectOnly/MAX 0.5；两端取严，人不能跟进 P1。标牌表达本端限制，玩家隔窗扫描 P1 补全远端 BOX ONLY。不得将 Both 误读为不看目标端。R 的头顶红框门需抬头看；扫描器会显示其 BOX ONLY。

### 2.3 Socket 表

省略 Socket_；未列 offset/elevation 为 0。墙门 up=+Y；R_receive 在 Ceiling，offsetX=0、offsetZ=0、up=North。所有供电门开局 powered:false，其余 true。

| Socket | 面 / offset / elevation | kind | passes；maxObjectSize | 初始连接 | 发现 |
|---|---|---|---|---|---|
| H_near | 东 / −2.5 / 0 | Fixed | Both；0.5 | ↔P1_receive | 出生 |
| H_far | 北 / −2.5 / 0 | Reconfigurable | ObjectOnly；0 | 未连 | 出生 |
| H_walk | 西 / 0 / 0 | Fixed | PlayerOnly；0 | ↔R_walk | 出生 |
| H_gate | 南 / 0 / 0 | Fixed | Both；0 | ↔G_entry；P1 供电 | 出生 |
| R_walk | 东 / −2.5 / 0 | Fixed | PlayerOnly；0 | ↔H_walk | 入 R |
| R_receive | 天花板 / (0,0) | Reconfigurable | ObjectOnly；0 | 未连 | **入 R 后本地发现；H 隐藏** |
| R_send | 东 / +1.5 / 0 | Fixed | ObjectOnly；0 | ↔P2_receive | 入 R |
| P1_receive | 东 / −2.5 / 0.3 | Fixed | ObjectOnly；0.5 | ↔H_near | H 的 CLAIM |
| P2_receive | 北 / 0 / 0.3 | Fixed | ObjectOnly；0 | ↔R_send | R 的 CLAIM |
| G_entry | 北 / 0 / 0 | Fixed | Both；0 | ↔H_gate；P1 供电 | 入 G |
| G_exit | 南 / 0 / 0 | Fixed | Both；0 | ↔X_entry；P2 供电 | 入 G |
| X_entry | 北 / 0 / 0 | Fixed | Both；0 | ↔G_exit；P2 供电 | 入 X |

R_receive 为 CeilingHatch，不能在地面主动出发；其他门均为 LowWall。R 两扇东门 offset 差 4 m，框不重叠。R_receive 只有 H_far 这一个红框候选，不需要扫描器越过未知房间直接发现。

### 2.4 视线表

```sh
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 Tools/LevelSolver/physical_model.py Documentation/GDD/c2/Level_C2_A2_TwoSizes.json
```

| 观察房 | CLAIM visible（他房 Socket） | AMBIGUOUS，不用于解题 |
|---|---|---|
| H | **P1_receive** | 无 |
| R | **P2_receive** | P1_receive（已在 H 发现，且为 Fixed） |
| G、X | 无 | 无 |
| P1（玩家不可达） | H_near、H_far、H_walk、G_entry | H_gate、R_walk、R_send |
| P2（玩家不可达） | H_far、H_walk、R_walk、R_receive、R_send | H_gate、P1_receive |

H→P1_receive：眼位 `(−5.64,1.65,2.86)`，方向 `(0.98,−0.05,−0.17)`，29% 采样通过。R→P2_receive：眼位 `(−19.64,1.65,−3.64)`，方向 `(0.12,−0.05,0.99)`，96% 通过。关键 CONNECT 目标 R_receive 通过进入 R 本地发现，完全不依赖 AMBIGUOUS 或预发现。

Plate_P1 的站立观察证人是 H 眼位 `(−5.64,1.65,4.36)`，目标世界 `(19.1,0.03,−2.5)`；Plate_P2 为 R 眼位 `(−19.64,1.65,−3.64)`，目标 `(−16,0.03,17.1)`。两条都是穿玻璃、无实墙/膜遮挡的射线。P1/P2 电源编号标牌与门灯让两道串联门的归属可核对。

### 2.5 初始状态与完整 spot / 推行边

出生世界 `(−5.5,0,0)`，朝东。Box_Big 为 1 m，底面 `(3,0,−2.5)`，离近门只有 3 m；Box_Small 为 0.5 m，底面 `(−2.5,0,3)`，反而靠远路投递门。近门尝试大箱只得到 TooLarge；没有隐形的宽窄门洞。

下表 h 表示箱子半边长：大箱 0.5、小箱 0.25。两箱在 H 共用几何点，但 start 不同。

| spot | 房间 | 箱心（x,y,z） | 说明 |
|---|---|---|---|
| near | H | (3,h,−2.5) | 大箱 start；小箱近路发射点 |
| turn | H | (−2.5,h,−2.5) | 轴向转角 |
| hub | H | (−2.5,h,0) | 转角与远路之间的中间点 |
| far | H | (−2.5,h,3) | 小箱 start；远路发射点 |
| bypass | H | (3,h,3) | 东侧空地，允许两箱错身 |
| man | H | (−4,h,0) | 两箱都能推到这里；via H_walk 必被 TypeBlocked 拒绝 |
| R_drop | R | (0,h,h−1.1) | 大箱 (0,0.5,−0.6)，小箱 (0,0.25,−0.85) |
| R_turn | R | (0,h,1.5) | 对齐东墙 R_send |
| R_launch | R | (2,h,1.5) | R_send 发射点 |
| P1_plate，仅小箱 | P1 | (3.74,0.27,−2.5) | Plate_P1；大箱没有此点，因为门先以 TooLarge 拒绝 |
| P2_plate | P2 | (0,h+0.02,4−h−0.01) | 大箱 (0,0.52,3.49)，小箱 (0,0.27,3.74)；Plate_P2 |
| R_drop_stack / R_turn_stack / R_launch_stack | R | 对应 R 点的 y 增加“另一箱边长” | 穷举误投后两箱堆叠：大箱高点 y=1.0、小箱 y=1.25；不在正确主解中 |

全部普通推行边：H 为 `near↔turn↔hub↔far`、`hub↔man`、`near↔bypass↔far`；R 为 `R_drop↔R_turn↔R_launch`，以及对应的三点 stack 水平路径。每条均沿一个房间水平轴，H/R 内无阻挡 fixture。`R_drop` 与 `R_turn` 的 z 距离随箱尺寸分别为 2.1/2.35 m。高点推行到没有另一箱支撑的地方后会自动落回对应地面点；没有从地面把箱子抬上高点的边。

全部 via：`near via H_near`、`far via H_far`、`man via H_walk`、`R_launch via R_send`、`R_launch_stack via R_send`。R_send 的 stack 路径也适配 2.2 m 门洞；只用于完整计算错误状态。其他未声明点之间不能任意搬箱。

到 R_receive 的 arrival 大箱为局部 `(0,3.49,−0.6)`，小箱为 `(0,3.74,−0.85)`；之后落地，若下方已有另一箱，则落在上述 stack 点。两箱并非凭空穿过彼此。到 P1 小箱 arrival `(3.74,0.55,−2.5)`，到 P2 大箱 `(0,0.8,3.49)`，随后落到盘沿；高点送箱也会落到相同的 P2 盘点。

玩家安全锚点：H `(−5.5,0.9,0)`、R `(3.5,0.9,−2.5)`、G/X `(0,0.9,3.5)`；不可达 P1/P2 `(0,0.9,0)`。R 收件区在中央，维护门出口在东南侧，不会下门就踩进落箱区。两箱落到 R 后门已远在头顶，按距门洞矩形的严格 >0.5 m 条件重新武装；没有自环。

### 2.6 主解（最短 17 步）

以下选一条便于讲清“先开人路、再分箱”的最短解。求解器默认列出的第一条可能把 CONNECT 放在回 H 之后，或把小箱送 P1 的时刻延后；长度相同。

| 步 | 求解器动作 | 目的 |
|---|---|---|
| 1 | `traverse H_walk->R_walk` | 人先过 PLAYER ONLY 维护门，抬头发现 R_receive；看窗里 P2 |
| 2 | `connect R_receive H_far` | 在 R 接通大箱的投递路 |
| 3 | `traverse R_walk->H_walk` | 人回 H，不能沿头顶舱口回去 |
| 4 | `box Box_Small far->hub` | 小箱沿 −Z 离开大箱远路的发射点 |
| 5 | `box Box_Small hub->turn` | 继续沿 −Z 暂停，为两箱错身留空间 |
| 6 | `box Box_Big near->bypass` | 大箱沿 +Z 走东侧空地，放弃身边的近门 |
| 7 | `box Box_Big bypass->far` | 大箱沿 −X 到远路发射点 |
| 8 | `box-via Box_Big H_far->R_receive` | 大箱经天花板到 R 平地，人仍在 H |
| 9 | `box Box_Small turn->near` | 小箱沿 +X 到 MAX 0.5 m 门前 |
| 10 | `box-via Box_Small H_near->P1_receive` | 小箱压住近板；第一道关卡门通电 |
| 11 | `traverse H_walk->R_walk` | 人再走维护门到 R，落脚远离收件区 |
| 12 | `box Box_Big R_drop->R_turn` | 沿 +Z 推至 R_send 的 offset=1.5 轴线 |
| 13 | `box Box_Big R_turn->R_launch` | 沿 +X 推向 BOX ONLY 门 |
| 14 | `box-via Box_Big R_send->P2_receive` | 大箱压远板；第二道门也通电 |
| 15 | `traverse R_walk->H_walk` | 人回 H；两箱分别留在两块板上 |
| 16 | `traverse H_gate->G_entry` | 经 P1 控制的第一道门 |
| 17 | `traverse G_exit->X_entry` | 经 P2 控制的第二道门，再走上 EXIT |

目标节奏：检查两尺寸/近板与维护路 45–75 s，探 R 与开投递路 25–40 s，分箱与中转 45–65 s，供电核对和出口 15–25 s；熟手目标 2–3 分钟，首次 4–6 分钟。没有计时机关；这些仍是预算。

### 2.7 替代解、错误路线与死局边界

- 先发现 R_receive，回 H 再从 H_far 发起 CONNECT，与在 R 发起等价；先后移动箱子、两板先后通电也可交换。最短解数多来自安全操作的交错，不是有几千种概念答案。
- 可以先把大箱送 R、压 P2，再回 H 送小箱压 P1；也可以先压 P1。G 中第二门未通电时可退回 H，不会困人。
- 大箱顶近门是 TooLarge；两箱顶维护门是 TypeBlocked。拒绝不产生边，也不算已经丢箱。H_far/R_receive 未连时推箱只撞实心膜。
- 把连接改掉而箱子已经在 R，不会把它拉回；人仍有固定 MAN 维护路，可以推大箱去 P2。错误拆连可恢复。

| 全部 live→dead frontier | 最早步 | 转移数；示例 BFS 状态 | 后果 | 事前可预判的画面 |
|---|---:|---|---|---|
| H：`box-via Box_Small H_far->R_receive` | 4 | 9；18→44 | 小箱一进 R 就回不来：上面是天花板入口，通 H 的维护门只许人；剩余大箱又过不了 P1 的 MAX 0.5。即使之后小箱压 P2，P1 仍永远没电 | H 近门 MAX 0.5 m、小箱尺寸；R 往返门两面 PLAYER ONLY、头顶收件口、窗里 P2 的落点与 BOX ONLY |

完整图 373 状态、76 死状态；上述 9 条 live→dead 转移全部属于同一处致命入口。主解送大箱进 R 不死亡，因为小箱仍能到 P1。错误路线中两箱都进 R 的叠落属于上述死区之后的变化，不另算一个致命入口。到 P2 才发现小箱用错已经太迟；死亡归因必须指回它第一次离开 H 的投递。

### 2.8 forbid 证明与求解证据

```sh
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 Tools/LevelSolver/solve.py Documentation/GDD/c2/Level_C2_A2_TwoSizes.json --forbid box-via:Box_Small:H_near --forbid box-via:Box_Big:R_send --forbid connect:H_far:R_receive --forbid traverse:H_walk:R_walk --max-solutions 1 --json /tmp/c2-a2-proof.json
```

| 实验 | 可解 | 最短步 / 精确最短解数 | 状态 / 死状态 |
|---|---|---|---|
| baseline，complete=true | 是 | **17 / 2366** | **373 / 76** |
| 禁止小箱穿近门 H_near | 否 | 无 / 0 | 274 / 274 |
| 禁止大箱穿 R_send 去 P2 | 否 | 无 / 0 | 349 / 349 |
| 禁止 H_far↔R_receive 的 CONNECT | 否 | 无 / 0 | 138 / 138 |
| 禁止人过 H_walk↔R_walk | 否 | 无 / 0 | 48 / 48 |

文档中的另一条 17 步主解已逐步 replay 通过，终态箱位为 `(P2_plate,P1_plate)`（box_ids 顺序为 Big、Small），Reset 后与 initial 完全相等。补充的内存反事实检查只移除两个 maxObjectSize 限制、增加大箱对应的实际 P1 落点：再禁止小箱走 H_near 后，互换分配可解（最短 12 步）；游戏 JSON 未作该改动。这确认阻止互换的是尺寸规则。

前两项分别证明小箱去 P1、大箱去 P2 的分工是必需的：禁止任意一个正确分配，图中都没有互换后可解的路线。大箱近门的 TooLarge 与 MAN 的 TypeBlocked 还在 rejections 中逐条记录。forbid 按箱 ID 和门检查两端，覆盖直接穿越与自动结算；没有拿“禁推所有箱子”代替本关新点证明。

补充反事实检查可按下列命令复现；只改内存数据，不写游戏文件。它不能代替上面的正式 forbid 证明。

```sh
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 - <<'PYTHON'
import json, sys
sys.path.insert(0, 'Tools/LevelSolver')
from solve import Level, analyze
raw = json.load(open('Documentation/GDD/c2/Level_C2_A2_TwoSizes.json'))
side = json.load(open('Tools/LevelSolver/levels/Level_C2_A2_TwoSizes.solver.json'))
for room in raw['rooms']:
    for door in room['doors']:
        door['maxObjectSize'] = 0
side['boxSpots']['Box_Big']['spots']['P1_plate'] = {
    'room': 'Room_P1', 'center': [3.49, 0.52, -2.5], 'plates': ['Plate_P1']}
r = analyze(Level(raw, side), max_solutions=0, forbid='box-via:Box_Small:H_near')
assert r['complete'] and r['solvable'] and r['shortest_length'] == 12
print('size-limit counterfactual: solvable=True shortest=12')
PYTHON
```

### 2.9 教学要点、所需系统与机器人测试要点

本关先让大箱与近门在画面里挨着，再用门楣 MAX 0.5 m 推翻“近就给它”的分配。小箱需要被保留给近板；维护门只让人去，箱子的远路必须另接。两道关卡门分别标 P1/P2，确保玩家知道只亮一块板还不够。

所需系统均已有：小箱 objects.size、双端 passes/maxObjectSize、ObjectOnly、PlayerOnly、墙门→天花板箱子映射、Floor Tray、跨房供电、CONNECT、注视发现、Reset、扫描器/灰盒 signs。R 没有 rotation 字段，不可能要求旋转掉箱。天花板接收是教学既有的到达方式。

| 机器人核对项 | 路径/预期与失败判据 |
|---|---|
| 限制与读牌 | 大箱走 H_near 返回 TooLarge，小箱可过；H_walk/R_walk 对两箱 TypeBlocked、对人可过。H_near 还须受远端 P1 的 ObjectOnly 限制。膜与扫描器、MAX 0.5 m/PLAYER ONLY/BOX ONLY 标牌一致 |
| H 全部普通边 | near↔turn 沿 X；turn↔hub↔far 沿 Z；hub↔man 沿 X；near↔bypass 沿 Z；bypass↔far 沿 X。无障碍，停推点四周可换边；东侧旁路不可被误做成窄缝。两箱交错时检查扫掠而非仅目标占用 |
| 独立穿门路径 | near→东墙、far→北墙、man→西墙均对齐 offset；man 被类型拒绝。R_drop→R_turn 沿 Z、R_turn→R_launch 及到东墙沿 X，箱宽 1 m 不蹭门框 |
| R_receive 落地 | 大箱 arrival `(0,3.49,−0.6)`→floor `(0,0.5,−0.6)`，小箱 `(0,3.74,−0.85)`→floor `(0,0.25,−0.85)`；x/z 不漂。到达后自动重新武装但不会从天花板反穿；接门动画期间不误落两次 |
| 错投叠箱 | 两箱都送 R 时，后到大箱在小箱上 y=1.0，后到小箱在大箱上 y=1.25；从高点水平推离支撑后能落到对应 floor 点。高点只用于统计已死分支，若运行时出现不同接触结果/卡死，需补点重算状态数 |
| 两盘落点 | P1 小箱 `(3.74,0.27,−2.5)`，P2 大箱 `(0,0.52,3.49)`；arrival 先在出口盒，再落 0.28 m 到 2 cm 盘沿；盘内感应覆盖分别约 82%/91% 的底面。停稳后读两门灯，勿用门槛离地一两帧或临时亮灯判定完成 |
| 玩家占用与门槛 | R_walk 出口锚点在东南，离 R_drop 与 R_send 分开；禁止测试机器人走近中央收件区再远程替 H 推箱。两关无 HighWall 玩家必经门；以后若调高门槛，入场先查 FeetPosition 是否仍在门槛，不能沿旧 y=0 假设发移动指令 |
| 死亡边界与 Reset | 重放小箱先走 H_far；应立刻失去通关可能，Reset 前两道门不可同时通电。Reset 恢复箱尺寸/初始房间/位置、两红框未连、两板断电；R_receive 恢复未发现，需要再入 R。发现快照不应保留上轮探索 |
| 姿态与通用夹具 | 本稿无旋转；通用机器人仍应按实际姿态算地面高度，不把此稿的 y=0 写死在共用到达逻辑中。不能用旋转掉箱或站箱替代主解 |
| 连续物理与节奏 | 侧推贴墙、角落回收、叠箱推离、压板持续接触、标牌远读、完整主解计时均待实测。离散图的 1 处致命入口不等于所有连续推法无额外卡箱 |

## 3. 数据检查与交接边界

### 3.1 已做的离线检查

```sh
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 Tools/LevelSolver/check_level_json.py Documentation/GDD/c2/Level_C2_A1_BoxOnly.json Documentation/GDD/c2/Level_C2_A2_TwoSizes.json
```

两份均为 OK；检查器的 “Level has objects (boxes): not part of wing B” 是旧 C1B 提示，与本组 Chapter 2 无关。另逐条对照 `LevelLayout.Validate` 并用离线 AABB 复核四个托盘的室内边界、门洞/0.8 m 触发区互斥、初始箱子/fixture 分离和所有电源目标，均通过。

| Validate 类别 | 本稿处理 |
|---|---|
| level/room/socket/object/fixture/plate 标识 | 非空且在要求的作用域唯一；房间、箱型、门 kind、SocketType、passes 均有效 |
| 数值与重力 | 房间、墙厚、箱子、托盘、Goal 均正尺寸；轴向 −Y；门洞适配；maxObjectSize 只用 0/0.5；无 NaN/Infinity |
| 门窗 | 窗台 0.3、顶 3.3、框顶 3.4 <4；窗框/门框不重叠；A2 R 东墙两门分开；各房 Ceiling Hatch 不超过一个 |
| 固定装置与开局箱 | 四个 Floor Tray 整体在室内；所有门触发区与托盘不相交；开局箱不与 fixture 叠放；初始双箱彼此不重叠 |
| 连接与供电 | 无同 Socket 自连、无一端多连；目标均存在且非 Fold/Cut；受控两端 false；供电按板重算 |
| FOLD/Cut/旋转/光束 | 无相关面板、cuts、apertures、Sensor 或旋转姿态；maxActiveFolds 缺省 1 有效；sun 缺省向下有效 |
| 出生、Goal、signs、hints | 出生唯一落在 H，Goal 在不可旋转 X 内；所有牌有 text；LevelStart→Scan、RedDoorSpotted→Connect 均启用；禁用动词无提示 |
| objectTraversal | 两关均 true；出生房另有人用出口，不触发“只有 ObjectOnly 出口”警告 |

未执行 Unity 或 C# `Validate`；仍需 lead 用实际 JsonUtility 与场景生成器确认浮点、盘沿碰撞和运行时供电。没有改 Assets、求解器代码、章节注册或其他组文件，没有 commit。

### 3.2 证明范围与尚需机器人确认的物理点

主解、分配必要性、全部离散死亡入口与关键发现均有可复现命令。`--max-solutions` 只限制列举，不限制 BFS 或精确解数；forbid 实验均完整搜索。压板 membership 是作者声明，已用实际感应体积与落稳点核对，仍不等于真实接触试验。

最不确定的是**贴墙出口落箱在 2 cm 盘沿上的稳定感应**，其次是 A2 两箱误投 R 后的叠落/推离接触。它们都没有加入新机制；若 Unity 给出不同落稳点，先调整 JSON 几何或 sidecar 并重算，不改求解器来迎合主解。连续角落卡箱与实测时长也未被本稿证明。

求解器本次未发现需要修改的 bug 或缺功能。点位表包含第二箱落在第一箱上的 stack spot，以及水平推离后自动落地；最终命令无 undeclared settled spot，也无需绕过该检查。A2 可达房 R→P1 的 AMBIGUOUS 警告被按 hidden 处理；P1 已在 H 由 CLAIM 发现且近门为 Fixed，不影响解题。
