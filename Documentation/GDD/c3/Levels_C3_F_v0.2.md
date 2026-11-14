# NULL SPACE — 第 3 章终章详细设计 v0.2（F-1 / F-2 / F-3）

| 字段 | 内容 |
|---|---|
| 关卡 | F-1 SUN TUMBLER（日晷翻转）、F-2 LIGHT CUT（光剪）、F-3 ORIGAMI（折纸，美术改为连环画 G） |
| 基线 | `../Levels_C3_v0.1.md` §终章（用户已确认方向：12 关、终章 3 关、任意 2 翼解锁）；`../../Architecture/Ch3_Mechanics_Contract.md`（冻结）；格式与质量线参照 `Levels_C3_{T,A,B,C}_v0.2.md`；美术 `../../ArtBible/Chapter3_Comic_Direction.md` |
| 状态 | 2026-11-13 阶段 1 设计，用户 2026-11-14 确认（含 4 处概念改动），并要求给 F-3 加侦察房（§3.10）。阶段 2 已落地：JSON 在 `Data/Levels`、机器人 `LevelC3FPlayTests`、自动通关 `LevelC3FAutoplays`、`Chapters.json` 第 3 章改为结构化章节；Unity 复核结论见 §6 |
| 交付 | `Level_C3_F1_SunTumbler.json`、`Level_C3_F2_LightCut.json`、`Level_C3_F3_Origami.json`；`img/C3_F{1,2,3}_*_topdown.png`；求解器 sidecar `Tools/LevelSolver/levels/Level_C3_F2_LightCut.solver.json`；辅助脚本 `Tools/LevelSolver/check_c3_extra.py`（第 3 章字段的离线检查）、`Tools/LevelSolver/draw_c3_finale.py`（出图） |
| 时长目标 | F-1、F-2：约等于翼第二关，熟手 2–3 分钟、首次 4–6 分钟；F-3：熟手约 4–5 分钟。**都是设计预算，没有实测** |

---

## 0. 公共规则

### 0.1 约定
- 太阳方向统一 **(0.5, −1, 0.5)**（与翼 B 相同）：光柱每下降 1 m，向东、向北各走 0.5 m。只有朝上、朝西、朝南的面（外法线 · (−太阳) > 0.2）上的天窗进光。
- 房间原点 = 地板顶面中心；North = +Z、East = +X；墙厚 0.25；全部封顶、重力 −Y。门、折痕板、剪口都是 2.2 m 方形。天窗一律 0.6 m（小于玩家胶囊直径 0.7，转到地上也掉不出去）。
- 下文省略 `Room_` / `Socket_` 前缀。姿态编号沿用 `pose24.py`（0 = 初始）。"致命路线"= 求解器里从可通关状态进入不可通关状态的动作（不算 Reset），即 death frontier。
- 求解器每个动作计 1 步（穿门 / 走剪口 / 旋转 / 连接 / 折 / 剪 / 推箱），不含走路、注视、0.8 s 剪切按住和落地时间，**不能直接换算成秒**。

### 0.2 "没玩过的翼"的引入（概念 §终章公共规则）
任意 2 条翼就能进终章，所以 F-1、F-2 里每种"某条翼独有"的机制第一次出现时，先有一个**不会失败**的引入房间（只有一种操作、整关 dead-states 里不包含它）。F-3 不再放引入房间。

| 机制（来自哪条翼） | 第一次出现 | 引入房间 |
|---|---|---|
| 双轴、V 切轴（翼 A） | F-1 | F-1 的 IA：东墙正中的门只有绕 Z 才落到地上 |
| 天窗 → 感光板、光穿门（翼 B） | F-1 | F-1 的 IB：转一下天窗，光穿过出口舱口点亮隔壁暗房的花，花打开下一扇门 |
| 剪（翼 C） | F-2 | F-2 的出生房 H：唯一出口是一道剪口 |
| 箱子挡光（翼 B 的箱子用法） | F-2 | F-2 的日光厅 G：箱子压在花上，推开 → 花亮 → 红门通电 |

FOLD 是教学关内容，所有玩家都会；CONNECT、旋转是第 1 章内容。

### 0.3 相对 v0.1 的改动（汇总）

| 关卡 | v0.1 概念 | v0.2 | 原因 |
|---|---|---|---|
| F-1 | 能力含 FOLD | **关闭 FOLD**（`fold:false`），本关没有折痕板 | F-1 的主题是双轴 × 光束；有 FOLD 就要另证它不构成捷径，主题被稀释。FOLD 在 F-2、F-3 用 |
| F-1 | "光束落在立方体内的感光板上" + "再穿过一道 CONNECT 门" | 立方体里的光柱要落在**红框门 T_red** 上，经 CONNECT 进暗房 D，落在 D 的花上 | 光柱碰到第一块感光板就停（冻结规则），同一束光不能"先点亮立方体里的花，再穿门"。把"立方体内的目标"改成红门，一束光同时完成两件事 |
| F-1 | 光束引入房"转一下天窗，门就亮" | 引入房 IB 的光**穿过 IB 的出口舱口**落到 D 的花上，花给 D→T 的门供电 | 只会转天窗的玩家到了 T 还不知道"光会走门"。让 IB 先演示一次（固定连接，不会失败），T 里的 CONNECT 才是自然的下一步 |
| F-2 | "剪错了，光从别的剪口漏进没有感光板的房间"（光是剪的代价） | **改**：光的代价来自 FOLD 的去向 + 剪开后的单向跌落。光照到哪块剪口由你把光折到哪间房决定；剪开后往下看，光落在花上才跳 | 冻结规则下**剪只会让光走得更远**：剪口 = 移走一块挡板；光停在第一块花上；供电是 OR。所以剪不可能让本来亮着的花熄灭，"剪错让光漏走"做不出来。保留"光从剪口掉进一间没有花的房间"这个画面（诱饵房 A2），代价改成跳下去就回不来 |
| F-2 | 光进这排房间前先过折痕；你只能靠剪口和 CONNECT 移动 | 保留。所有折痕板都在高墙上（门槛 1.6），只给光用；玩家靠红门和剪口走 | — |
| F-2 | 引入：剪墙房、推箱房 | 保留，箱子房兼日光厅（花给红门供电） | 少一间纯过道 |
| F-3 | 三段：双轴 → 折痕 → 剪 | **一束光从天窗一路往下传**：立方体天窗 → 折痕 → 红门（CONNECT）→ 剪口 → 大厅的花；玩家跟着光一层层往下走 | 四个动词都必须用，而且都在同一条光路上；"串成一条路"按字面实现。CONNECT 在 v0.1 的三段里没有位置，这里成为光路的一环 |
| F-3 | 8–10 间房 | **8 间**（含侦察房 S；K 只在失误时进入） | 用户 2026-11-14 要求加侦察房：R 的屋顶从瞭望台看不到，必须先 CONNECT 到 S 看一眼再回来（CONNECT 的第二个用途，§3.10） |
| F-3 | 奇观：白色纸立方体，光从剪口射进来照亮 EXIT | 改为连环画大厅（§3.9） | 第 3 章美术 2026-11-13 改为 G 连环画，折纸 D2 放弃 |

### 0.4 验证口径与命令
- `check_level_json.py` 是第 1 章 B 翼时代的检查器，不认识 `Fold` / `Cut` kind 和第 3 章的新提示触发器（README 已说明）。原样运行时 F-2、F-3 会报 `unknown kind`，与 A、B、C 翼的 v0.2 结论相同。做法同翼 A：在内存副本里把 Fold / Cut 投影成 Fixed 再跑一遍；再用新脚本 `check_c3_extra.py` 检查第 3 章字段（按 `LevelLayout.cs` 的规则移植：天窗尺寸 / 贴面 / 不与门窗重叠；感光板贴在内表面、不与门和天窗重叠；家具在房内、不进门触发区、可旋转房不放家具）。这个脚本对已入库的 9 关全部 OK，没有误报。
- 求解器：`solve.py`（完整 BFS，无 `--cap`、无 `--max-solutions` 限制，最短解全部列出）。每关的光路另用 `beam_model.trace` 打出落点与感光板的偏差（"miss"，感光板半径 0.4）。

```sh
export PATH="/opt/miniconda3/bin:$PATH" PYTHONDONTWRITEBYTECODE=1
python3 Tools/LevelSolver/check_c3_extra.py Documentation/GDD/c3/Level_C3_F{1_SunTumbler,2_LightCut,3_Origami}.json
python3 Tools/LevelSolver/solve.py Documentation/GDD/c3/Level_C3_F1_SunTumbler.json --forbid rotate:T:X --forbid rotate:T:Z --forbid connect --forbid rotate:IA:Z --forbid rotate:IB:X
python3 Tools/LevelSolver/solve.py Documentation/GDD/c3/Level_C3_F2_LightCut.json --forbid fold --forbid cut --forbid connect --forbid box --forbid cut:A_w
python3 Tools/LevelSolver/solve.py Documentation/GDD/c3/Level_C3_F3_Origami.json --forbid rotate:T:X --forbid rotate:T:Z --forbid fold --forbid connect --forbid cut --forbid connect:E_r:S_r
python3 Tools/LevelSolver/physical_model.py Documentation/GDD/c3/Level_C3_F3_Origami.json   # 视线表
python3 Tools/LevelSolver/draw_c3_finale.py                                                  # 重新出图
```
三条 `solve.py` 的退出码都是 **3（预期）**：基线可解，每个 forbid 实验都不可解。

`check_c3_extra.py` 原样输出：
```text
Level_C3_F1_SunTumbler.json
  check_level_json (raw): OK   Documentation/GDD/c3/Level_C3_F1_SunTumbler.json  (spawn room Room_H)
     warning: rotate is enabled (wing B levels should set rotate=false).
  check_level_json (Fold/Cut->Fixed projection): OK   <projected>  (spawn room Room_H)
     warning: rotate is enabled (wing B levels should set rotate=false).
  ch3 extra checks: OK
Level_C3_F2_LightCut.json
  check_level_json (raw): FAIL Documentation/GDD/c3/Level_C3_F2_LightCut.json: Door 'Socket_H_c' has unknown kind.
  check_level_json (Fold/Cut->Fixed projection): OK   <projected>  (spawn room Room_H)
     warning: Level has objects (boxes): not part of wing B.
  ch3 extra checks: OK
Level_C3_F3_Origami.json
  check_level_json (raw): FAIL Documentation/GDD/c3/Level_C3_F3_Origami.json: Door 'Socket_E_f' has unknown kind.
  check_level_json (Fold/Cut->Fixed projection): OK   <projected>  (spawn room Room_E)
     warning: rotate is enabled (wing B levels should set rotate=false).
  ch3 extra checks: OK
```
两条 warning 是 B 翼专用的提示（"翼 B 应关旋转 / 不放箱子"），对终章不适用。

---

## 1. F-1 SUN TUMBLER（日晷翻转）：双轴 × 光束

> 签名转折：**X+ 一转，光柱正好打在红门上，可回家的门却翻到了头顶；要让光照着红门、同时回家的门落在脚下，只有 Z− 再 X− 这一个姿态。**

游戏数据：`Level_C3_F1_SunTumbler.json`。图：`img/C3_F1_SunTumbler_topdown.png`（按主解完成时的姿态画）。
能力：`scan / rotate / connect` 开，`fold / cut` 关。提示：`EnterRotatableRoom → Rotate`。

### 1.1 房间

| 房间 | 原点 / 尺寸 | 作用 |
|---|---|---|
| H | (−28,0,−14) / 8×4×8 | 出生 (−28,0,−15)，朝北；北墙 H_01 → IA |
| IA | (−28,0,0) / 8 m 双轴立方体（X、Z） | **双轴引入**：南墙 IA_01（来自 H），东墙正中 IA_02（洞底 2.9） |
| IB | (−14,0,0) / 8 m 单轴立方体（X） | **光束引入**：西墙 IB_01（来自 IA），南墙 IB_02（洞底 1.6，高墙），北墙天窗 Sky_IB（offset −2，洞心高 7） |
| D | (0,0,0) / 8×4×8 | 暗房 = 中枢：西墙 D_01（来自 IB）、北墙 D_02 → T（**由花 D_W 供电**）、南墙 D_03 → X（**由花 D_E 供电**）、东墙 **D_red**（红框，洞底 1.6，**侧放** `up:"North"`）；地面两朵花 Sensor_D_W (−1.55,0,1.4)、Sensor_D_E (2.85,0,1.4) |
| T | (0,0,14) / 8 m 双轴立方体（X、Z） | 主谜题：南墙 T_01（低门，固定连 D_02）、东墙正中 **T_red**（红框，洞底 2.9）；天窗 Sky_T_N（北墙 offset 2，洞心高 2）、Sky_T_S（南墙 offset 2，洞心高 2） |
| X | (0,0,−14) / 8×4×8 | 出口：北墙 X_01；EXIT 垫 (0,0,0) 2×1×2 |

初始连接（全部固定）：H_01↔IA_01、IA_02↔IB_01、IB_02↔D_01、D_02↔T_01、D_03↔X_01。红门只有 T_red、D_red 两扇。
家具（连环画 `look`，都在不可旋转房里、避开光路和门触发区）：H 植物 / 长椅 / 木箱；D 植物（西北）、木箱（西南）、长椅（东南，(2.6,−3.7)）；X 植物 / 木箱 / 长椅。三个立方体不放家具（规则禁止）。

**D_red 为什么侧放**：T 在目标姿态 21 时 T_red 被转成"侧躺"的门，光从它出来时，竖直分量（0.82）落在门的"左右"方向上。D_red 也侧放，光出来才是往下斜照（方向 (−0.41,−0.82,0.41)），落在 D_red 下方 1.4 m 处的花上；D_red 正立的话光会斜着往上打到天花板（已算过 12 种墙位 × 4 种洞底高度，全部打到天花板）。侧放墙门是 SYS-24 已有的写法（`Level_06_Outside` 的 O_01）。洞底 1.6，玩家从 D 这边出不去，只能到达。

### 1.2 关键姿态表（T，T_red↔D_red 已连接）

`physical_model` / `beam_model` 枚举 24 姿态的原样结果（摘取有意义的行；"墙"= 光柱落在壳上）：

| 姿态 | 从 0 的转法 | T_01 | T_red | 光柱落点 | 点亮 |
|---|---|---|---|---|---|
| 0 | — | LowWall | HighWall | Sky_T_S → 地板 | — |
| 1 | X+ | **CeilingHatch** | HighWall | **Sky_T_S → T_red** | （光进 D 后打在天花板） |
| 11 | X− | FloorHatch | HighWall | Sky_T_N → 墙 | — |
| 19 | Z− | HighWall | FloorHatch | Sky_T_S → 地板 | — |
| 3 | Z+ | HighWall | CeilingHatch | Sky_T_S → 墙 | — |
| **21** | **Z− X−** | **FloorHatch** | HighWall | **Sky_T_N → T_red** | **Sensor_D_E** |
| 22 | X− Z− | HighWall | FloorHatch | Sky_T_S → 墙 | — |
| 8 / 16 | Z+ X− / X+ Z+ Z+ | FloorHatch | HighWall | Sky_T_N → 墙 | — |

- 24 姿态里光柱打中 T_red 的只有 1 和 21；能从 T 出去（T_01 或 T_red 可出发）又有光的只有 **21**。
- 姿态 1 在 X 轴单轴轨道上（默认选中轴就是 X），是本关的"诱惑"：光正中红门（门内偏差 0.98 m 余量），但 T_01 在天花板。姿态 21 需要先 Z− 再 X−；**反过来 X− 再 Z− 是姿态 22，不对**——顺序也要想。
- 光路（姿态 21）：Sky_T_N → T_red 中心 → D_red → 落在 D 地面 (2.84,0,1.41)，距 Sensor_D_E 中心 **0.01 m**。姿态 1 进 D 的光打在 D 的天花板 (3.54,4.0,0.71)。
- IB（单轴）：只有 X−（姿态 11）进光；光柱穿过 IB_02（此时是地面舱口）从 D_01 出来，落在 D 地面 (−1.59,0,1.39)，距 Sensor_D_W **0.04 m**。其他 X 姿态天窗不进光或打在壳上。

### 1.3 视线表
本关**没有窗**（三个立方体按规则不能开窗；固定房也不需要）。所有 Socket 都在进入所在房间时发现，不依赖注视，不用 `discovered:true`。`physical_model` 结果：所有房间 `sees: -`，没有 AMBIGUOUS。

| 所在房间 | 进入时发现 | 隔房可见 |
|---|---|---|
| H | H_01 | 无 |
| IA | IA_01、IA_02 | 无 |
| IB | IB_01、IB_02 | 无 |
| D | D_01、D_02、D_03、D_red | 无 |
| T | T_01、T_red | 无 |
| X | X_01 | 无 |

### 1.4 主解（11 步）

| 步 | 动作 | 玩家读到的变化 |
|---|---|---|
| 1 | H_01 → IA_01 | 立方体，东墙正中一扇门，2.9 m 高 |
| 2 | IA 绕 **Z−**（预览里按 V 从 X 切到 Z） | 东墙落到地上，门变成脚下的舱口。只绕 X 的话这扇门永远在墙中间 |
| 3 | IA_02 → IB_01 | 从舱口掉进单轴立方体（重力优先到达） |
| 4 | IB 绕 **X−** | 北墙天窗转到头顶，光柱斜落在南墙那扇高门上——南墙此时已是地面，高门成了舱口，光从舱口漏下去 |
| 5 | IB_02 → D_01 | 跟着光下去：D 里光从你进来的门射出，落在西边那朵花上，北门 D_02 亮了 |
| 6 | D_02 → T_01 | 主立方体：两扇小天窗，红门在东墙正中，回家的门在南墙底 |
| 7–8 | T 绕 **Z−**，再绕 **X−**（姿态 21） | 北墙天窗的光柱正中红门；T_01 在脚下 |
| 9–10 | CONNECT T_red ↔ D_red；从 T_01 落回 D | 光从侧放的红门斜照到东边那朵花，南门 D_03 亮 |
| 11 | D_03 → X_01 | 走到 EXIT 垫 |

求解器给出 4 条等长最短解，区别只是 CONNECT 在第 7、8、9 步之前或之后。重力优先到达在第 3、5、9 步（需要 Unity 复核落地）。

### 1.5 致命路线：**0**
完整图 1369 个状态全部可通关（`dead-states=0`）。任何错误都能自己改回来：
| 错误 | 后果 | 恢复 |
|---|---|---|
| IA 只绕 X | 门始终在墙中间 | 按 V 换 Z |
| 不转 IB 就想出去 | IB_02 是 1.6 m 高门 | 转 X− |
| 回 IB 把它转走 | D_02 熄灭，进不了 T | 再转回 X− |
| T 停在姿态 1（光已打在红门） | 回家的门在头顶 | 继续转；Z− 后 T_red 在地上，若已连接可直接从 T_red 掉回 D（是条合法的回程，但此时没光） |
| 从 T_red 掉回 D 再看 | D_E 不亮 | D_02 → T 回去继续转 |

### 1.6 Reset
Reset Puzzle 恢复：三个立方体回姿态 0；连接只剩 5 条初始固定连接（T_red↔D_red 断开）；发现集合回到只有 H_01；出生点。没有任何状态必须靠 Reset 才能继续。

### 1.7 forbid 证明（求解器原样输出，已去掉逐步复核标注）
```text
start=Room_H goal=Room_X states=1369
solvable=True shortest=11 shortest-solutions=4
  #1: traverse H_01->IA_01 | rotate IA Z- | traverse IA_02->IB_01 | rotate IB X- | traverse IB_02->D_01 | traverse D_02->T_01 | rotate T Z- | rotate T X- | traverse T_01->D_02 | connect D_red T_red | traverse D_03->X_01
  #2: traverse H_01->IA_01 | rotate IA Z- | traverse IA_02->IB_01 | rotate IB X- | traverse IB_02->D_01 | traverse D_02->T_01 | rotate T Z- | rotate T X- | connect T_red D_red | traverse T_01->D_02 | traverse D_03->X_01
  #3: traverse H_01->IA_01 | rotate IA Z- | traverse IA_02->IB_01 | rotate IB X- | traverse IB_02->D_01 | traverse D_02->T_01 | rotate T Z- | connect T_red D_red | rotate T X- | traverse T_01->D_02 | traverse D_03->X_01
  #4: traverse H_01->IA_01 | rotate IA Z- | traverse IA_02->IB_01 | rotate IB X- | traverse IB_02->D_01 | traverse D_02->T_01 | connect T_red D_red | rotate T Z- | rotate T X- | traverse T_01->D_02 | traverse D_03->X_01
dead-states=0
--forbid rotate:T:X:
start=Room_H goal=Room_X states=321
solvable=False shortest=None shortest-solutions=0
dead-states=321
--forbid rotate:T:Z:
start=Room_H goal=Room_X states=373
solvable=False shortest=None shortest-solutions=0
dead-states=373
--forbid connect:
start=Room_H goal=Room_X states=645
solvable=False shortest=None shortest-solutions=0
dead-states=645
--forbid rotate:IA:Z:
start=Room_H goal=Room_X states=7
solvable=False shortest=None shortest-solutions=0
dead-states=7
--forbid rotate:IB:X:
start=Room_H goal=Room_X states=69
solvable=False shortest=None shortest-solutions=0
dead-states=69
```
- T 的两根轴都必需；CONNECT 必需（光只有经 T_red↔D_red 才到得了 D_E；IB 的光进不了 D_E，T_01↔D_02 也不会把光送到花上）。
- 引入房也被证明"必须做那一个操作"：IA 必须绕 Z，IB 必须转。另外 `--forbid rotate:IA:X` 仍可解（11 步），说明 IA 只需要 Z，教的就是"换轴"。

### 1.8 需要 Unity 复核
重力优先到达 3 处（IA 舱口 → IB 西墙门；IB 舱口 → D 西墙门；T 舱口 → D 北墙门）的落地；侧放红门 D_red 的门框与膜表现；两束光的光柱在连环画里的可读性（IB 的光穿过 0.6 m 天窗后落在舱口上）。

---

## 2. F-2 LIGHT CUT（光剪）：剪 × 光束 × FOLD

> 签名转折：**剪口是真的洞，光会从你剪开的地方掉下去。光走折痕、你走红门和剪口；把光折进哪间房，它就照在哪块剪口上——剪开先往下看，光落在花上再跳。**

游戏数据：`Level_C3_F2_LightCut.json`；箱子点位 `Tools/LevelSolver/levels/Level_C3_F2_LightCut.solver.json`。图：`img/C3_F2_LightCut_topdown.png`（左：上层，右：下层）。
能力：`scan / connect / fold / cut` 开，`rotate` 关；`maxActiveFolds 1`；`objectTraversal false`。提示：`CutLineSpotted → Cut`（给没玩过翼 C 的玩家）。

### 2.1 房间

| 房间 | 原点 / 尺寸 | 作用 |
|---|---|---|
| H | (−8.5,0,0) / 8×4×8 | 出生 (−9.5,0,0) 朝东。**剪的引入**：唯一出口是东墙剪口 H_c（与 G 背靠背） |
| G | (0,0,0) / **8×8×8 不可旋转高厅** | 日光厅。西墙剪口 G_c；北墙红门 G_r（offset −2，**由花 G 供电**）；北墙窗（offset 2，3×2.8，洞底 0.6）；东墙折痕板 **G_f**（洞底 1.6，只到达）。天窗 Sky_G_1 (−3.06,−3.06) → 花 Sensor_G (1,0,1)，开局被箱子压住；天窗 Sky_G_2 (1.41,−2.71) → 光柱斜落在 G_f 正中 |
| A | (0,0,14) / 8×4×8 | 诱饵上层房：南墙红门 A_r（offset −1，从 G 的窗看得见）、北墙高折痕板 A_f（offset −1，洞底 1.6）、东墙剪口 A_w（offset −2，通 B）、地面剪口 A_c (0.35,2.75) → A2 |
| B | (8.5,0,14) / 8×4×8 | 正确上层房：西墙剪口 B_w、北墙高折痕板 B_f（同 A 的位置）、地面剪口 B_c (0.35,2.75) → B2 |
| A2 | (0,−4,14) / 8×3.5×8 | **坑**：只有天花板剪口 A2_c，没有出口、没有花 |
| B2 | (8.5,−4,14) / 8×3.5×8 | 天花板剪口 B2_c；花 Sensor_B2 (2.35,0,0.8) 给东墙出口门 B2_x 供电 |
| X | (8.5,−4,28) / 8×4×8 | 西墙 X_01（固定连 B2_x）；EXIT 垫 (0,0,0) |

上下层紧贴的尺寸规则同 C-1：上层地板 y=0，下层地板 y=−4、净高 3.5，外表面在 y=−0.25 相接。A|B、H|G 墙面紧贴。剪口对：H_c↔G_c、A_w↔B_w、A_c↔A2_c、B_c↔B2_c。初始连接只有 B2_x↔X_01。
家具：H 植物 / 长椅 / 木箱；X 植物 / 木箱 / 长椅。G、A、B、A2、B2 不放（G 有两道光柱和推箱路线；上层房地面有剪口和光的落点；下层房要让"往下看"一眼看清有没有花）。

**A、B 是一模一样的两间房**：折痕板、地面剪口的位置完全相同，所以把光折进 A 或 B，光柱都落在各自地面剪口的同一点上。区别只在楼下：B2 有花和出口，A2 是空坑。

### 2.2 光路（`beam_model.trace` 原样）

| 状态 | Sky_G_1 | Sky_G_2 |
|---|---|---|
| 开局（箱子在花上） | 打在箱顶 (0.5,1.0,0.5) | 打在 G_f (4.1,2.5,0.1)（未折，挡光） |
| 箱子推开 | **Sensor_G**，偏差 0.01 | 同上 |
| 折 B_f↔G_f，未剪 | — | 从 B_f 出来，落在 B 地面 (8.85,0,16.78) = B_c 中心旁 0.03 m |
| 折 B_f↔G_f，剪 B_c | — | 穿过剪口落进 B2 → **Sensor_B2**，偏差 0.02 |
| 折 A_f↔G_f，剪 A_c | — | 落进 A2 地面 (2.35,−4,14.78)，**没有花** |

光的跳数：折痕 1 次、剪口 1 次，共 2 ≤ 4。

### 2.3 视线表
`physical_model.py` 原样：
```text
  Room_G   sees: Socket_A_r   AMBIGUOUS: Socket_A_f, Socket_A_c, Socket_A2_c
      Socket_A_r: witness eye (0.86, 1.65, 0.86) dir (-0.10, -0.16, 0.98); 31% of tested (eye, target) rays clear
  Room_A   sees: -   AMBIGUOUS: Socket_G_f
  其他房间 sees: -
```
| 必需发现 | 怎么发现 |
|---|---|
| A_r | 在 G 隔北窗注视（CLAIM visible） |
| G_f | 进入 G |
| A_f、A_c、A_w | 进入 A |
| B_f、B_c、B_w | 进入 B |

四条 AMBIGUOUS 都是"透过已打开的门洞斜看"才成立的边缘视线（GUARD），求解器按 hidden 处理；它们指向的 Socket 在玩家进入对应房间时本来就会发现，不影响任何必需发现。

### 2.4 主解（11 步）

| 步 | 动作 | 玩家读到的变化 |
|---|---|---|
| 1–2 | 剪 H_c（按住交互 0.8 s），走进 G | 唯一出口是剪口；剪开看得见隔壁就是真的房间 |
| 3 | 把箱子推离花（沿 −Z 推 2 m） | 光柱落在花上，北墙红门 G_r 亮起 |
| 4 | CONNECT G_r ↔ A_r（A_r 在窗外看得见） | 第二道光柱打在东墙高处的折痕板 G_f 上——够不着，那是光的门 |
| 5 | G_r → A_r | 进 A：北墙高处一块折痕板，地上一块虚线剪口 |
| 6–7 | 剪 A_w，走进 B | B 和 A 长得一样 |
| 8 | FOLD B_f ↔ G_f（在 B 里对准 B_f，目标选 G_f） | 光从 B_f 斜落下来，正好照在地上的虚线剪口上 |
| 9 | 剪 B_c | 光柱继续往下掉；从洞口往下看：花亮了，出口门亮了 |
| 10 | B_c → B2_c（跳下 4 m） | 单程 |
| 11 | B2_x → X_01 | 走到 EXIT 垫 |

4 条等长最短解：推箱与 CONNECT 的先后、FOLD 与剪 B_c 的先后可交换。

### 2.5 致命路线（death frontier，求解器原样两族）

| # | 动作 | 为什么死 | 玩家能提前看出来吗 |
|---|---|---|---|
| 1 | 在 A 剪开 A_c 并跳进 A2（第 7 步起可能，12 条转移） | A2 是封闭坑，天花板剪口 3.5 m 高，回不去 | 能：剪开后往下看是空房间；若先把光折进 A，光柱落在 A2 空地上，没有花 |
| 2 | 在 B 剪开 B_c，光还没折进来就跳进 B2（6 条转移） | B2 的花不亮、出口门不亮，没有任何回程 | 能：往下看，花和门都是暗的 |

这正是概念里"剪开就合不上"的代价，只是代价落在"你跳下去之后回不来"上，而不是"光漏走了"（原因见 §0.3）。完整图 168 个状态，dead-states 18。
**不致命**的错误：把光折进 A（再折一次到 B 即可，FOLD 可以反复改）；剪了 A_c 不跳（无害）；把箱子推回花上（再推开）；箱子推进剪口另一侧的 H（只要不压着花就行）。

### 2.6 Reset
恢复：箱子回到花上；所有剪口合上（H_c、A_w、A_c、B_c）；连接只剩 B2_x↔X_01；无折痕；发现集合回到出生房；出生点。两族致命路线都靠 Reset 恢复。

### 2.7 forbid 证明（原样）
```text
start=Room_H goal=Room_X states=168
solvable=True shortest=11 shortest-solutions=4
  #1: cut H_c | traverse H_c->G_c | connect G_r A_r | box Box_G on_sensor->aside | traverse G_r->A_r | cut A_w | traverse A_w->B_w | fold B_f G_f | cut B_c | traverse B_c->B2_c | traverse B2_x->X_01
  #2: cut H_c | traverse H_c->G_c | connect G_r A_r | box Box_G on_sensor->aside | traverse G_r->A_r | cut A_w | traverse A_w->B_w | cut B_c | fold B_f G_f | traverse B_c->B2_c | traverse B2_x->X_01
  #3: cut H_c | traverse H_c->G_c | box Box_G on_sensor->aside | connect G_r A_r | traverse G_r->A_r | cut A_w | traverse A_w->B_w | fold B_f G_f | cut B_c | traverse B_c->B2_c | traverse B2_x->X_01
  #4: cut H_c | traverse H_c->G_c | box Box_G on_sensor->aside | connect G_r A_r | traverse G_r->A_r | cut A_w | traverse A_w->B_w | cut B_c | fold B_f G_f | traverse B_c->B2_c | traverse B2_x->X_01
dead-states=18
  death frontier: step 7 in Room_A: traverse A_c->A2_c (12 transitions; state 14->23)
  death frontier: step 9 in Room_B: traverse B_c->B2_c (6 transitions; state 38->61)
  model note: AMBIGUOUS gaze Room_G->Socket_A_f at poses (0, 0, 0, 0, 0, 0, 0): treated as hidden
  model note: AMBIGUOUS gaze Room_G->Socket_A_c at poses (0, 0, 0, 0, 0, 0, 0): treated as hidden
  model note: AMBIGUOUS gaze Room_G->Socket_A2_c at poses (0, 0, 0, 0, 0, 0, 0): treated as hidden
--forbid fold:
start=Room_H goal=Room_X states=60
solvable=False shortest=None shortest-solutions=0
dead-states=60
--forbid cut:
start=Room_H goal=Room_X states=1
solvable=False shortest=None shortest-solutions=0
dead-states=1
--forbid connect:
start=Room_H goal=Room_X states=6
solvable=False shortest=None shortest-solutions=0
dead-states=6
--forbid box:
start=Room_H goal=Room_X states=6
solvable=False shortest=None shortest-solutions=0
dead-states=6
--forbid cut:A_w:
start=Room_H goal=Room_X states=32
solvable=False shortest=None shortest-solutions=0
dead-states=32
```
（每个 forbid 实验后面重复的三条 AMBIGUOUS 注记已省略。）FOLD、剪、CONNECT、箱子都必需；`cut:A_w` 不可解说明必须从诱饵房 A 剪墙进 B，玩家没有别的路去 B。

### 2.8 需要 Unity 复核
- 推箱路线：箱子 1 m，从花上沿 −Z 推 2 m，玩家站在 +Z 侧；推开后不能挡住两道光柱（已按 sidecar 点位核过光路，连续推行未验）。
- 剪口按住距离 ≤ 3 m：地面剪口要站在边上低头剪；G_f / A_f / B_f 是 FOLD 目标和源，FOLD 瞄准距离未卡。
- 4 m 跳落（同 C-1）；G 是 8 m 高的**不可旋转**房间，连环画编译器对 8 m 高固定房、0.6 m 天窗的支持需美术线确认。
- FOLD 占用：B 里折 B_f↔G_f 时玩家不能站在 B_f 前（求解器忽略占用）。

---

## 3. F-3 ORIGAMI（折纸）：全部

> 签名转折：**一束光从天上一路往下传：立方体的天窗 → 折痕 → 红门 → 剪口 → 大厅里的花。每一环都要你亲手接上，然后你跟着光，一层层往下跳。**

游戏数据：`Level_C3_F3_Origami.json`。图：`img/C3_F3_Origami_topdown.png`（右侧小图是 Q 正下方的坑 K）。
能力：全开（`scan / rotate / connect / fold / cut`）；`maxActiveFolds 1`。提示：`LevelStart → Scan`（显式写一条，避免回落到原型的默认提示；不重复任何动词教学）。没有引入房间。

### 3.1 房间

| 房间 | 原点 / 尺寸 | 作用 |
|---|---|---|
| E | (−16,20,0) / 8×4×8 | **瞭望台**，出生 (−18,20,0) 朝东。东墙大窗（6×3.4，洞底 0.2）俯瞰其他房顶；西墙折痕板 E_f（低）；南墙红门 E_r（低，先连侦察房，失误时也是 R 的回程） |
| S | (−2,12,−16) / 8×4×8 | **侦察房**：北墙红门 S_r（低，从 E 的窗看得见）；东墙大窗（6×3.4，洞底 0.2）看得见 R 的屋顶。家具：植物（西南角）、木箱（西北角） |
| T | (0,8,0) / 8 m 双轴立方体 | 顶面折痕板 T_f（ceiling (0,1.5)，up South）；天窗 Sky_T_N（北墙 offset 2.5，洞心高 3）、Sky_T_W（西墙 offset −0.5，洞心高 6）。**没有别的门**：进出都靠 T_f |
| R | (14,0,−2) / 8×4×8 | 中继房（地板 y=0，**躲在 T 后面，E 看不到它的屋顶**）：天花板折痕板 R_f (−1.5,−1.5)，up East；地面红门 R_r (0.5,0.5)，up East |
| Q | (12,8,10) / 8×4×8 | 剪口房：天花板红门 Q_r (2.5,−1)，up East；东墙剪口 Q_c（offset 0.5，低）→ 大厅 X；地面剪口 Q_k (−1.5,−1.5) → 坑 K |
| K | (12,4,10) / 8×3.5×8 | 坑：只有天花板剪口 K_k |
| X | (22.5,4,10) / **12×8×12 大厅** | 西墙剪口 X_c（洞底 4，与 Q_c 背靠背）；花 Sensor_X (−3.85,0,3.25) 给东墙 X_g 供电 |
| Z | (36,4,10) / 6×4×6 | EXIT 小间：西墙 Z_01（固定连 X_g）；EXIT 垫 (0,0,0)；两株植物（东侧两角） |

剪口对：Q_c↔X_c（Q 地板比 X 地板高 4 m，Q 东墙外表面 = X 西墙外表面 x=16.25）、Q_k↔K_k（上下紧贴，规则同 C-1）。初始连接只有 X_g↔Z_01。红门 E_r、S_r、R_r、Q_r；折痕板 E_f、T_f、R_f。
家具：E 植物、长椅；X 两株植物、两条长椅、一摞木箱（四角和南北墙边，避开光柱和落脚点，见 §3.9）。S 植物、木箱；Z 两株植物。T 不放（可旋转）；R、Q、K 不放（R、Q 的地面都是谜题面）。

### 3.2 光路（主解完成时，`beam_model.trace` 原样）
```text
Sky_T_N (−4.12,13.0,−2.5) → T_f (−1.56,7.88,0.06) → [折痕] R_f → R 地面的 R_r (14.56,−0.12,−1.31)
→ [红门] Q_r → Q 东墙的 Q_c，离地 1.0 m (16.12,9.0,10.75) → [剪口] 大厅 X → (18.62,4.01,13.25) = Sensor_X，偏差 0.03
```
跳数 3（折痕、红门、剪口）≤ 4。为了让光每过一环都像"继续往下掉"，T_f（姿态 12 时朝上方向 = 东）、R_f、R_r、Q_r 的 `up` 都写成 East，刚性映射是恒等，光的方向始终是太阳方向。
未剪 Q_c 时光停在 Q 东墙的剪口板上（16.0,9.25,10.62）——玩家在 Q 里看到光柱打在虚线方块上。

### 3.3 立方体 T 的姿态表（T_f↔R_f、R_r↔Q_r 已连，Q_c 已剪）

| 姿态 | 转法 | T_f 类别 | 光柱 | 点亮 |
|---|---|---|---|---|
| 0 | — | CeilingHatch | Sky_T_W → 壳 | — |
| **19** | **Z−** | HighWall | **Sky_T_W → T_f** | —（板在墙上，人下不去；光经 R 打在 R 西墙） |
| 4 | X+ X+ | **FloorHatch** | 两束都落在壳上 | —（Unity 复核见 §6.3） |
| 10 | Z+ Z+ | **FloorHatch** | 不进光 | — |
| 15 | X+ Z+ X+ | **FloorHatch** | Sky_T_W → 壳 | — |
| **12** | **X+ Z− X+** | **FloorHatch** | **Sky_T_N → T_f** | **Sensor_X** |

- T_f 落在地上的姿态只有 4、10、12、15。单轴能到的是 4（X+ X+）和 10（Z+ Z+），光都不在板上；12 和 15 都要两根轴，只有 12 让光落在板上。
- 姿态 19 是诱惑：一次 Z−，西墙天窗的光柱正中折痕板，但板竖在墙上，你跟不下去。
- 到 12 的最短转法有 4 种，都是 3 转（X+ Z− X+、X− Z+ X−、Z+ X− Z+、Z− X+ Z−）。

### 3.4 视线表（`physical_model.py` 原样）
```text
Gaze visibility (room -> door in another room):
  Room_E   sees: Socket_S_r, Socket_T_f, Socket_Q_r
      Socket_S_r: witness eye (-14.14, 21.65, -0.64) dir (0.69, -0.40, -0.60); 17% of tested (eye, target) rays clear
      Socket_T_f: witness eye (-16.14, 21.65, -3.64) dir (0.90, -0.29, 0.32); 37% of tested (eye, target) rays clear
      Socket_Q_r: witness eye (-16.14, 21.65, -3.14) dir (0.88, -0.28, 0.38); 25% of tested (eye, target) rays clear
  Room_S   sees: Socket_R_f   AMBIGUOUS: Socket_R_r, Socket_Q_r
      Socket_R_f: witness eye (0.36, 13.65, -19.64) dir (0.59, -0.43, 0.68); 14% of tested (eye, target) rays clear
  Room_T   sees: -
  Room_R   sees: -
  Room_Q   sees: -
  Room_K   sees: -
  Room_X   sees: -
  Room_Z   sees: -
```
| 必需发现 | 怎么发现 |
|---|---|
| T_f、Q_r、S_r | 在 E 窗前注视（CLAIM visible） |
| R_f | **只能**在 S 的窗前注视；E 的视线被立方体 T 挡住（CLAIM、GUARD 都看不到） |
| R_r、Q_c、Q_k | 进入所在房间时发现 |

S 看 Q_r、R_r 的两条 AMBIGUOUS（透过打开的膜斜看）按 hidden 处理；Q_r 早在 E 已发现，R_r 进 R 时发现，不影响任何必需发现。E 的窗仍是"地图"：T 的顶面（虚线折痕板）、Q 的屋顶（红框舱口）、S 的红门一开局都在视野里；R 被 T 挡住，要去 S 看。

### 3.5 主解（15 步）

| 步 | 动作 | 玩家读到的变化 |
|---|---|---|
| 0 | 在 E 窗前看：T 顶上一块虚线板、Q 顶上一扇红框舱口、远处侦察房的红门 | R 的屋顶被立方体挡住 |
| 1–3 | CONNECT E_r ↔ S_r，走进 S，在东窗看到 R 顶上的虚线板，走回 E | 侦察：光的第二站在立方体后面 |
| 4–5 | FOLD E_f ↔ T_f，走进去（从 T 顶板落进 8 m 立方体） | 两束天窗光柱；头顶是进来的板 |
| 6–8 | T 转 X+、Z−、X+（姿态 12） | 北墙天窗的光柱正落在脚下的折痕板上 |
| 9 | FOLD T_f ↔ R_f（替换掉 E_f↔T_f；回瞭望台的路关上） | 板打开，光柱穿过去 |
| 10 | T_f → R_f（跟光一起掉进 R） | R 里光从天花板落下，正打在地面的红框舱口 R_r 上 |
| 11 | CONNECT R_r ↔ Q_r（Q_r 在 E 时已看到；替换 E_r↔S_r 不影响） | 光穿过红门进 Q |
| 12 | R_r → Q_r（掉进 Q） | Q 里光柱打在东墙的虚线剪口上；地上还有一块虚线剪口（诱饵） |
| 13 | 剪 Q_c | 墙开了，外面是 8 m 高的大厅，光柱斜射进去落在花上，远处出口门亮 |
| 14 | Q_c → X_c（从 4 m 高的墙洞跳进大厅） | 单程 |
| 15 | X_g → Z_01 | 走到 EXIT 垫 |

48 条等长最短解：4 种三转法 × FOLD T_f↔R_f 插在三次转动前后的 4 个位置 × 侦察与进立方体的若干等长顺序。

### 3.6 致命路线（death frontier，求解器原样五条 = 四族）

| # | 动作 | 为什么死 |
|---|---|---|
| 1 | 把 Q_r 连到 E_r（在 E，第 2 步，31 条转移）或 S_r（在 S，第 4 步，25 条转移）就走进去 | Q_r 在 Q 的天花板，只进不出；Q 只能往下走（剪进大厅或坑），光链没接上，大厅出口门不亮。侦察房没有带来新的死法，只是同一族多了一个起点 |
| 2 | 光还没流到 R_r 就从 R_r 掉进 Q（第 7 步起，23 条转移；例如 T 停在 4、10、15 这些"板在脚下但没光"的姿态） | 同上：Q 和下面的房间都回不了上层 |
| 3 | 在 Q 剪开地面 Q_k 跳进坑 K（8 条转移） | K 封闭；"剪地板往下走"是翼 C 的直觉，这里是错的——光打的是东墙 |
| 4 | 光没进大厅就剪开 Q_c 跳进 X（4 条转移） | X 只有通向 EXIT 的门，花不亮门就不开 |

完整图 1275 个状态，dead-states 692（多数是这四族之后的后续状态）。
**不致命**：在 R 里发现没有光（T 姿态不对）——R_r 可以连回 E_r，从舱口掉回瞭望台，再 FOLD E_f↔T_f 进立方体重来；T 里转错——随便转；侦察完不回 E——S_r 连着 E_r，随时可回。

### 3.7 Reset
恢复：T 回姿态 0；连接只剩 X_g↔Z_01；无折痕；剪口全合上（Q_c、Q_k）；发现集合回到出生房（E 窗前会重新发现 T_f、Q_r、S_r，R_f 要重新去 S 看）；出生点 E。四族致命路线都靠 Reset 恢复。

### 3.8 forbid 证明（原样，已去掉逐步复核标注和重复的 AMBIGUOUS 注记）
```text
start=Room_E goal=Room_Z states=1275
solvable=True shortest=15 shortest-solutions=48
  #1: connect E_r S_r | traverse E_r->S_r | traverse S_r->E_r | fold E_f T_f | traverse E_f->T_f | rotate T X+ | rotate T Z- | rotate T X+ | fold T_f R_f | traverse T_f->R_f | connect R_r Q_r | traverse R_r->Q_r | cut Q_c | traverse Q_c->X_c | traverse X_g->Z_01
  #2: connect E_r S_r | traverse E_r->S_r | traverse S_r->E_r | fold E_f T_f | traverse E_f->T_f | rotate T X+ | rotate T Z- | fold T_f R_f | rotate T X+ | traverse T_f->R_f | connect R_r Q_r | traverse R_r->Q_r | cut Q_c | traverse Q_c->X_c | traverse X_g->Z_01
  #3: connect E_r S_r | traverse E_r->S_r | traverse S_r->E_r | fold E_f T_f | traverse E_f->T_f | rotate T X+ | fold T_f R_f | rotate T Z- | rotate T X+ | traverse T_f->R_f | connect R_r Q_r | traverse R_r->Q_r | cut Q_c | traverse Q_c->X_c | traverse X_g->Z_01
  #4: connect E_r S_r | traverse E_r->S_r | traverse S_r->E_r | fold E_f T_f | traverse E_f->T_f | rotate T X- | rotate T Z+ | rotate T X- | fold T_f R_f | traverse T_f->R_f | connect R_r Q_r | traverse R_r->Q_r | cut Q_c | traverse Q_c->X_c | traverse X_g->Z_01
  solution listing truncated by --max-solutions (count is exact)
dead-states=692
  death frontier: step 2 in Room_E: traverse E_r->Q_r (31 transitions; state 1->4)
  death frontier: step 4 in Room_S: traverse S_r->Q_r (25 transitions; state 15->37)
  death frontier: step 7 in Room_R: traverse R_r->Q_r (23 transitions; state 126->178)
  death frontier: step 14 in Room_Q: traverse Q_k->K_k (8 transitions; state 850->995)
  death frontier: step 15 in Room_Q: traverse Q_c->X_c (4 transitions; state 989->1101)
--forbid rotate:T:X:
start=Room_E goal=Room_Z states=459
solvable=False shortest=None shortest-solutions=0
dead-states=459
--forbid rotate:T:Z:
start=Room_E goal=Room_Z states=459
solvable=False shortest=None shortest-solutions=0
dead-states=459
--forbid fold:
start=Room_E goal=Room_Z states=39
solvable=False shortest=None shortest-solutions=0
dead-states=39
--forbid connect:
start=Room_E goal=Room_Z states=30
solvable=False shortest=None shortest-solutions=0
dead-states=30
--forbid cut:
start=Room_E goal=Room_Z states=648
solvable=False shortest=None shortest-solutions=0
dead-states=648
--forbid connect:E_r:S_r:
start=Room_E goal=Room_Z states=156
solvable=False shortest=None shortest-solutions=0
dead-states=156
```
旋转两根轴、FOLD、CONNECT、剪全部必需；`connect:E_r:S_r` 不可解证明侦察是必需的（不侦察就发现不了 R_f，没法把光折进 R）。

### 3.9 奇观（连环画版，替换 v0.1 的"白色纸立方体"）
大厅 X（12×8×12）是本章最后一个画面，按 `Chapter3_Comic_Direction.md` 的规则：
- **光柱是画面主角**：你剪开 Q_c 的瞬间，大厅西墙离地 4 m 处出现一个方洞，一道带墨线轮廓的淡黄色楔形光柱（`#FFF09A`）斜穿 5 m 落到地面，地上是一块平涂黄色光斑和亮起的黄色感光环（`#F2C53D` / `#FFF3B8`）。大厅**不加装饰天光**（同 B 翼房间：游戏光柱是唯一的光柱，也符合 ff6ac91 的视线规则）。
- 大厅本身：奶油色北墙、天蓝侧墙、青色墙裙、赭黄棋盘地面、无梁奶油色天花板（规则 8）；两株植物、两条长椅、一摞木箱沿墙放，留出从西墙洞口到光斑、再到东墙出口门的整条空地。
- 东墙 X_g 是唯一的门，花亮后门框点亮；门后 Z 是青色 EXIT 小间。玩家从光柱旁边跳下来，沿着光斑走向出口——镜头天然对着光。
- 瞭望台 E 的窗景同样重要：编译后的连环画房顶要画出 T、R 的虚线折痕板和 Q 的红框舱口（A-2 的 E 看 T 顶板已有先例），否则开局规划不了。
- 外景（窗外的平涂沙漠台地）只在 E 的窗里出现；X 没有窗，免得分走对光柱的注意。

### 3.10 规模与侦察房（2026-11-14 用户要求）
8 间房（K 只在失误时进入）。侦察房 S 的做法：把 R 挪到立方体 T 后面（地板 y=0），E 的视线被 T 挡住，R 屋顶的折痕板 R_f 只能从 S 的窗看到；S 由 CONNECT E_r↔S_r 到达。效果：
- CONNECT 有了第二个用途（侦察），并且 `--forbid connect:E_r:S_r` 不可解，侦察是必需的；
- 没有新的捷径：S 里没有折痕板、只有一扇红门；最短解从 12 步变 15 步，多出来的正是"连过去、看、走回来"；
- 没有新的死法：唯一新增的 death frontier 是"从 S 把 S_r 连到 Q_r 走进去"，与第 1 族（过早进 Q）相同，已并入 §3.6。

### 3.11 需要 Unity 复核
- 从 T 顶板落进 8 m 立方体（A-2 同款）；从 T_f 掉进 R（4 m）、从 R_r 掉进 Q（4 m）、从 Q_c 跳进 X（4 m）的落地。
- FOLD T_f↔R_f 会合上进来时的 T_f↔E_f；在姿态 12 时 T_f 在脚下，**玩家必须先走离板面再折**，否则按规则被"门洞被占"拒绝（求解器忽略占用，已标注）。
- 天花板 / 地面红门（R_r、Q_r）作为光的通道：光照到红框舱口、穿过后从天花板落下的表现。
- E 的窗：从 y=20 俯视 25–37% 的采样射线可见，需在引擎里确认三块屋顶足够醒目。

---

## 4. 汇总

| 关卡 | 房间 | 最短步数 | 最短解条数 | 状态数 / dead | 致命路线族 | forbid 均不可解 |
|---|---|---|---|---|---|---|
| F-1 | 6（含 2 间引入立方体） | 11 | 4 | 1369 / 0 | 0 | rotate:T:X、rotate:T:Z、connect、rotate:IA:Z、rotate:IB:X |
| F-2 | 7（含引入 H、G；A2 只在失误时进入） | 11 | 4 | 168 / 18 | 2 | fold、cut、connect、box、cut:A_w |
| F-3 | 8（含侦察房 S；K 只在失误时进入） | 15 | 48 | 1275 / 692 | 4 | rotate:T:X、rotate:T:Z、fold、connect、cut、connect:E_r:S_r |

## 5. 阶段 2 落地（2026-11-14）
1. 三关 JSON 进 `Data/Levels`，生成器与 `LevelLayout.Validate` 实跑通过（离线检查覆盖不到的规则以此为准）。
2. 自动通关 `Scripts/Puzzles/LevelC3FAutoplays.cs`（已登记到 `LevelAutoplays`，构建内 `-autoplay` 会跑）：每个驱动有 `Route`，`Main` 是主解，其余是文档里的致命族，走到死局后由 `VerifyDeadState` 检查"所有能出发的门都只通向死区、死区里没有能出发的红门 / 折痕板"再判通过。
3. PlayMode 机器人 `Tests/PlayMode/LevelC3FPlayTests.cs`（9 项）：F-1 主解 + 姿态 1 诱惑后 Reset 再主解；F-2 主解 + 两族致命 + Reset（再主解）；F-3 主解 + 四族致命（暗姿态那一条同时覆盖第 2、4 族）+ Reset（再主解）。
4. `Chapters.json` 第 3 章改为 teaching T1–T3 / wings A、B、C / `wingsRequired: 2` / finale F1–F3；`UiStrings` 加三关名与翼标题；UI 字体子集重建。
5. 连环画编译：三关所有房间 + 外景（`Art/CompiledComic/Level_C3_F*`）。

## 6. Unity 复核结论（阶段 1 的"需要 Unity 复核"清单）
| 项 | 结论 |
|---|---|
| 重力优先到达（F-1 三处；F-3 E_f→T_f 墙门到天花板舱口） | 机器人全部落地成功；F-1 主解 4 次旋转 + 1 次连接，F-3 从 T 顶板落进 8 m 立方体（同 A-2）正常 |
| 4–8 m 跳落（F-2 B_c；F-3 T_f→R、R_r→Q、Q_c→X） | 全部是物理落地，落稳后能继续操作；剪口跳落不产生穿门、不淡黑 |
| FOLD 占用 | 机器人在折之前先离开板面，没有出现"门洞被占"拒绝；F-3 在姿态 12 折 T_f↔R_f 时站在 (1.9,1.9)，离板面 > 1 m |
| 推箱（F-2） | 从花上沿 −Z 推 2 m 一次成功，推开后两道光柱都不被挡，Sensor_G 亮、G_r 通电 |
| F-2 的 8 m 高固定厅 G | 编译器正常支持（`Room_G` 8×8×8，非旋转），两道光柱在连环画里清楚 |
| F-3 瞭望台可读性 | 见 `Screenshots/c3_finale/overview.jpg`：T 顶面的折痕板（奶油色虚线方块）清楚；Q 屋顶的红框舱口小但可辨；S 的红门在窗下方 |
| **新发现并已修复（Issues #39）** | 全速跑进地面舱口时，下落中的胶囊顶部会滑到远端洞沿下面；无缝穿越由眼睛触发（比中心晚约 0.75 m），那一刻中心已偏出 W/2 − 半径，开口检测不成立，人掉出关卡并被送回出生点。不只终章：任何地面舱口都会这样，只是机器人一直减速走到舱口中心才没暴露。修复：舱口的开口检测改为胶囊轴线落在净开口内（墙门不变），回归测试 `FloorHatchFastEntryPlayTests`；终章机器人恢复全速进舱口，并新增 F-3 姿态 4 全速的关卡级用例。文档的"暗姿态"致命路线仍用姿态 10 |
| 美术小问题 | Q 的装饰吊灯与天花板红框舱口 Q_r 的边框有接触（连环画编译器放吊灯时没避开天花板舱口），不影响玩法 |

## 7. 原阶段 2 清单（已完成，见 §5）
1. JSON 进 `Data/Levels`、生成场景、`LevelLayout.Validate` 实跑（离线检查覆盖不到的规则以 Unity 为准）。
2. `LevelAutoplays` 主解 + PlayMode 机器人：每关主解 + 每族致命路线 + Reset。
3. `Chapters.json` 第 3 章改为 teaching / wings / `wingsRequired: 2` / `finale` 三关。
4. 美术线：连环画编译三关；F-3 大厅奇观；E 窗景的屋顶标记；F-2 的 8 m 高固定厅。
