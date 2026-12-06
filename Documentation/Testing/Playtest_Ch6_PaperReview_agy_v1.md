# NULL SPACE 第 6 章「雪宿」（`Level_C6_SnowInn`）纸面试玩评审报告

- **评审对象**：`Assets/_Project/Data/Levels/Level_C6_SnowInn.json` 及对应策划文档、求解器脚本、运行时系统与美术后处理截图（纯静态审阅，未改动工作区任何源码或关卡文件）。
- **评审视角**：第一人称空间解谜资深玩家兼关卡评审（Portal / The Witness / Superliminal / Antichamber / Manifold Garden）。
- **核心结论先行**：第 6 章的核心玩法骨肉很扎实——「满水→结冰→化水倒影」的三幕因果链、中庭冰环的「先推再接」、山门正面进与倒影背面出的首尾闭环，思路上非常有大师作质感。但在真人首次上手前，存在 **若干极易导致卡死重置、认知迷失或错误路线强抢风头的高危设计断层与实现缺口**：例如第三幕支线 `A3S1` 与第二幕支线 `A2S7` 都有「先推箱后接门」造成的物理必死局却无 `boxTraps` 卡死检测；第三幕出生镜头正对支线入口 `BATH-3` 且全幕 `ExitHint` 完全失效；`ScannerView` 24 行上限在单个 `MAIN` 巨区中必然截断底部连接表与房间列表；第一幕 `Plate_LANE` 缺少「二层」指示牌而 `Inlet_A` / 水下红框又提前亮着给玩家错误预期；外加全章缺失中文化地名与支线脚印/水静置反馈。

---

## 1. 各幕一句话概括与首次通关用时预估

### 各幕玩法一句话概括
- **第一幕 · 傍晚（`dusk`）**：学会双面门 `TF_YARD` 正反分流与冰道滑行，从 `Room_HALL` 经西红门 `YARD_W` 把箱子横穿院门背面滑进 `Room_LANE` 压板通电，再借 `Pool_B` 浮台上行至二层出口 `POND_UP`。
- **第二幕 · 深夜（`night`）**：发现冰封的 `Pool_B` 与二层 `Room_COURT` 雪墙后，先从二层回廊**倒回楼下**把第一幕留下的箱子推进 `Room_FLIP`（旋转 `+90°` 借北墙冰条送出），再在中庭直接或利用「冰环先推后接」把箱子穿过结冰水池送进 `Room_BATHG` 压板开启浴场门。
- **第三幕 · 清晨（`dawn`）**：绕进 `Room_POND` 高处回廊关闭 `Inlet_A`、拧阀注满 `Pool_A` 等水面平静后，从西低窗水面倒影里发现未曾到过的山门背面 `Socket_LEDGE_01`，水下预先 `CONNECT POND_H <-> LEDGE_01` 再放空池水钻出山门背面下山完结。

### 首次通关用时预估（章节目标：20–35 分钟）
> 注：策划文档 `Level_C6_Concept_v0.2.md` 与各幕 `Act*_v0.1.md` 的「21–25 分钟主线 + 17–22 分钟全支线（总计 38–47 分钟）」为**熟手设计预算**；`LevelPars.json` 中主线核心操作 `parMoves` 为 `6`。首次游玩（含试错、找路、等待读条与迷茫）预计明显更长：

| 游玩路径 | 幕次明细 | 首次预估用时 | 主要耗时构成与理由 |
|---|---|---|---|
| **仅主线（不含支线）** | 第一幕 `dusk` | **9–13 分钟** | 熟手 7–8 分；首次在 `Room_YARD` 对 `TF_YARD` 暖帘/背面判断容易触发至少 1 次 `E2` 死局，若未进过 `Room_LANE` 会对大堂推箱目的发愣；`Room_YARD` 的多盏装饰石灯会吸走早期交互试探时间。 |
| | 第二幕 `night` | **11–16 分钟** | 熟手 8–9 分；`Room_UP` 开局并无提示要下楼取箱，多数人先冲进 `Room_COURT` -> `Room_FLIP` 看到空房才意识到得原路返回一楼 `Room_LANE`；整幕跨越 `UP↔POND↔YARD↔LANE` 与 `COURT↔BATHG` 长廊往返 3–4 趟步行时间很硬；加上 `FLIP` 旋转试错或 `COURT` 误操作 `E3`/`E5`。 |
| | 第三幕 `dawn` | **8–13 分钟** | 熟手 6–8 分；出生直面支线 `BATH-3` 易先误踩几步再退回；回池边后必须串起「满 B 时上高台关 `Inlet_A` -> 拧满 A -> 等 1.5s 静止 -> 斜角找低窗水面倒影 -> 水下连门 -> 再放水」5 步冷启动反转，任一步顺序反了就得多等几轮 4s 阀门与重跳 `Float_B`。 |
| **纯主线首次合计** | 三幕总计 | **28–42 分钟** | **高概率落在 32–40 分钟区间，偏「20–35 分钟」上限或略超时**。核心原因不是主解步数多（`parMoves` 仅 6 步），而是第二幕折返长廊步行与第三幕倒影机制盲找。 |
| **全清（主线 + 5 支线）** | 5 条支线合计 | 额外 **22–35 分钟** | `A1S`（3–5 分）、`A2S7`（6–10 分）、`A2S4`（7–11 分）、`A3S1`（5–8 分）、`A3S6`（4–6 分）。第 2/3 幕共 4 条支线含大量多房间垂直跑图、等待融冰/充雪读条，以及 `A3S1` / `A2S7` / `A3S6` 极高概率的试错重置。 |
| **全清首次合计** | 主线 + 5 支线 | **50–77 分钟** | 远超 35 分钟（符合 `Concept_v0.2` §3.4 将 35 分钟仅约束为主线而非全章的调整，但对首次探索型玩家而言体量相当重）。 |

---

## 2. 卡点清单（按严重度排序）

### 【卡点 1】严重度 P0 · `A3S1 / Room_STOREIN` 与 `A2S7 / Room_HIDE`：「先推箱后接门」形成不可逆物理死局，且缺失 `boxTraps` 自动卡死提示
- **位置**：
  - 第三幕支线 `A3S1`「汤之仓库」/ `Room_STOREIN`（`Box_STOREIN` -> 矮通道末端的 `Socket_STOREIN_03`）
  - 第二幕支线 `A2S7`「无门之间」/ `Room_GUESTE -> Room_HIDE`（`Box_GUESTE` -> 初始直连的 `Socket_HIDE_01`）
- **玩家此时知道什么**：
  - 在 `Room_STOREIN`，玩家看到左侧冰座上的箱子 `Box_STOREIN`，刚在上一间学会「连热气融冰座放箱」，很自然把热气 `Socket_STOREF_01` 连到 `Socket_STOREIN_02` 融化冰座，箱子掉到冰道正前方、正对着东侧小矮洞。
  - 在 `Room_GUESTE`，`Socket_GUESTE_02` 在夜表开始就已直连 `Socket_HIDE_01`（`Open` 状态），箱子正摆在滑向它的冰条上；且第一幕大堂/冰槽玩家遇到未接通推箱（`E1`）时箱子撞实心膜停住后仍可自由改接重推，没有任何惩罚。
- **需要想到什么**：
  - 在 `Room_STOREIN` 必须**按捺住推箱冲动**，先走到东窗看进 `Room_STOREK`（`Socket_STOREK_01`）并提前完成 `Socket_STOREIN_03 <-> Socket_STOREK_01`（`ObjectOnly`），**然后**再推箱进矮隧道（`LevelC6SnowInnAutoplaySide.cs` L243–269）。
  - 在 `Room_GUESTE` 必须先把行灯放在北墙灯座 `LS_GUESTE_N` 照亮 `Shoji_GUESTE_N` 纸面，看清纸后有旧箱子 `Box_HIDE` 挡住 `HIDE_01` 轨道、改接 `Socket_GUESTE_02 <-> Socket_HIDE_02` 后才推箱。
- **为什么可能想不到**：**错误路线太像正确路线 + 无反馈（卡死检测缺失）**。
  - `Room_STOREIN` 隧道 `TunnelRoof_STOREIN` 高仅 `1.25 m`（`act3_dawn.py` L198、L243），`1.0 m` 的箱子滑进 `Socket_STOREIN_03` 实心膜前停在洞尾，但 `1.8 m` 玩家进不去，**箱子物理必死**；`Room_HIDE` 门全是 `ObjectOnly`，玩家进不去 `HIDE`，箱子推进去卡在 `Box_HIDE` 后方也是物理必死。
  - 最致命的是：`Level_C6_SnowInn.json` 的 `boxTraps` 数组（L5258–5273）**只配置了 `E2_TF_YARD_FRONT` 一处**，完全没有为 `Room_STOREIN` 与 `Room_HIDE` 配置卡死区。玩家箱子丢进死胡同后，`StuckDetector` 不会有任何提示；他们会在原地反复摸索、以为附近有办法跨过或收回，浪费数分钟，且担心按 `Backspace` 会重置整章而非本支线。
- **证据**：
  - `Tools/LevelSolver/c6_snowinn/act3_dawn.py` L198–202：`Link STOREIN_03 <-> STOREK_01 BEFORE pushing the box into the tunnel: pushed early it stops at the sealed membrane in the tunnel's tail, where nobody can reach it (zone reset).`
  - `Tools/LevelSolver/c6_snowinn/act2_night.py` L224–228、L285（`SHOJI_LINKS = [('GUESTE_02', 'HIDE_01')]`）。
  - `Assets/_Project/Data/Levels/Level_C6_SnowInn.json` L5258–5273（`boxTraps` 只有 `E2_TF_YARD_FRONT`）。
- **建议的最小改动**：
  1. 立即在 `Level_C6_SnowInn.json` 的 `boxTraps` 增补 `Room_STOREIN` 隧道尾端与 `Room_HIDE` `Box_HIDE` 西侧卡死区，确保 3 秒后能准确触发 `hud.stuckZone`（「这里已经出不去了 · 按住 [Backspace] 重置本区域」）。
  2. 在 `Room_STOREIN` 东窗旁亮一道暖光引导视线先看窗外 `Room_STOREK`；在 `Room_GUESTE` 增强北侧灯座 `LS_GUESTE_N` 轮廓光，暗示送箱前先看北纸。

---

### 【卡点 2】严重度 P0 · 第三幕主线 `Room_POND -> Room_LEDGE`：五步闭环核心反转（关进水口 + 等 `5.5s` 静水 + 斜角低窗找倒影 + 水下预连门 + 放水）零新提示且被第一幕遗留状态污染
- **位置**：第三幕（`dawn`）/ `Room_POND`（目标发现并穿过 `Socket_LEDGE_01`）。
- **玩家此时知道什么**：玩家经过温泉与检修通道重返熟悉的老庭池 `Room_POND`。如果他在第一幕逛过回廊或池底，他**已经见过**开着的 `Inlet_A` 流水、池底红框 `Socket_POND_H` 与北墙带 `BOX ONLY` 字样的红框 `Socket_POND_R`。`Act3_Dawn_v0.1.md` 第 198 行注明「不加新提示」。
- **需要想到什么**：
  1. 在 `Pool_B` 满水、浮台 `Float_B` 在高位时，**先**踏浮台上东北 `Gallery`（`2.5 m`），**绕到挡板 `Screen` 后面关掉 `Inlet_A`**；
  2. 再下到南甲板拧 `Valve_POND`（等 `4s` 灌满 `Pool_A`）并**再停待 `1.5s`** 让波纹完全静止；
  3. 站到 `Pool_A` 旁一个能同时借水面斜反射西墙矮小低窗的角度盯住倒影里的山门背面 `0.3s` 发现 `Socket_LEDGE_01`；
  4. **此时水下 `POND_H` 仍处于被淹状态**，需意识到「淹水红门虽穿不过但可以直接 `CONNECT`」，先连 `POND_H <-> LEDGE_01`，再回头拧第二遍阀门抽干 `Pool_A` 下井。
- **为什么可能想不到**：**机制首次出现却没教 + 视线看不到 + 错序惩罚 + 无反馈**。
  1. **第一幕提前「教坏」了玩家**：由于 `Room_POND` 静态复用 `POND_ALL`，第一幕（`dusk`）时 `Inlet_A` 就已经默认 `open: true` 流水（`Level_C6_SnowInn.json` L731–747），池底 `POND_H` 的大红门框也在截图 `int_pond.png` 清晰露出，却只是 `enabled: false`（一连就报 `connect.reject.disabled`「门未激活」）。玩家在前两幕形成「这间屋里的进水口是装饰、水底红框门是坏的/封死的」心智后，第三幕回到同一间屋极难立刻重审它们！甚至 `SocketGazeDiscovery.cs`（L88–90）没有检查 `IsEnabled`，玩家若在第一幕误打误撞关水灌满 `Pool_A` 还能在倒影提前弹出「已发现 LEDGE-1」却连不上，到第三幕又被晨表 `"discovered": false` 重置抹掉。
  2. **挡板遮挡与低窗夹角苛刻**：看 `Screenshots/art_shots/c6_overview/after/int_pond.png`，站在南甲板与浮台上时，挡板 `Screen`（宽 `1.5 m`、高 `2.2 m`）正好挡住了 `Gallery` 后角 `Inlet_A` 的开关本身；而西墙低窗高度仅 `0.5 m`（`elevation: 0.85`），如果玩家站在池正南/正北边直接俯视池心而不是按 `Autoplay` 站到 `(-2.5, 0.9, 0.5)` 斜瞄 `(-7.05, 0.8, 0.5)`，水面映出的可能只是池壁阴影。
  3. **倒影就绪与水下连门无提示/无音效**：「水满后且无进水后再等 1.5 秒平静才开始做倒影」没有任何听觉反馈；此外玩家前两幕从未接触过「水下红门也能 `CONNECT`」规则，很可能觉得要先放空池水再下去连（而放空站在池底透过高 `0.85` 起的低窗只能看墙外灰底，即 `E2`）。如果事先又错拧了阀门把 `Pool_B` 放空，回廊 `1.6 m` 上不去，还没送来可选箱子的话，要来回多等两轮阀门才够得着 `Inlet_A`。
- **证据**：
  - `Assets/_Project/Data/Levels/Level_C6_SnowInn.json` L479–482、L731–747、L5053–5064；
  - `Assets/_Project/Scripts/Rooms/SocketGazeDiscovery.cs` L88–90（未检 `info.IsEnabled`）；
  - `Documentation/Architecture/Ch6_P2_Mechanics_Contract.md` §9.1 / §9.4；`Documentation/GDD/c6/zones/Act3_Dawn_v0.1.md` L134–136、L176–182、L198–200；
  - `Screenshots/art_shots/c6_overview/after/int_pond.png`、`Assets/_Project/Scripts/Puzzles/LevelC6SnowInnAutoplay.cs` L344–375。
- **建议的最小改动**：
  1. 第一幕中把 `Inlet_A` 默认设为关闭或把 `POND_H`/`POND_R` 盖板视觉上遮成平地暗木板（仅第三幕开启时显现红框），避免前两幕把第三幕解谜要素当废案展示给玩家。
  2. `WaterSystem` 在 `Pool_A` 达到 `IsCalm == true` 那一帧播放清脆的水面静止声效（并让 `SocketGazeDiscovery` 仅在目标已 `IsEnabled` 时可触发）。
  3. 当第三幕玩家初次凑近水下 `POND_H` 或凝视涟漪 `Pool_A` 时，给出一句轻量环境提示或微弱水流/回廊风铃方向声引向 `Gallery` 挡板后方的 `Inlet_A`。

---

### 【卡点 3】严重度 P1 · 第三幕主线 `Room_BATH` & `Room_DESCENT`：开局直视支线门 `BATH-3` 喧宾夺主，且第三幕 `ExitHint` 逻辑完全失效
- **位置**：第三幕（`dawn`）/ `Room_BATH`（出生点 `cp_a3`）及 `Room_LEDGE` / `Room_DESCENT`。
- **玩家此时知道什么**：第二幕结束后切黑屏来到温暖浴堂 `Room_BATH`。玩家默认眼前的正门就是继续主线的道路；且信任第 6 章的「错过已发现支线在过幕前提醒」机制。
- **需要想到什么**：正前方的 `BATH-3`（`Socket_BATH_03`）只是可选支线 `A3S1`「汤之仓库」，左手北墙偏角落的 `BATH-2`（`Socket_BATH_02`）才是主线；另外全关临近结尾下山时不会有任何支线未完提醒。
- **为什么可能想不到**：**错误路线太像正确路线 + 信息不足 + 系统代码逻辑遗漏**。
  1. **开局机位误导极强**：看 `Screenshots/art_shots/c6_merge/after/bath_1_entry_east.png`，`cp_a3` 出生在 `Room_BATH (-4.5, 0, 0)`、朝向 `yaw = 90`（正东，`gen_c6_snowinn.py` L388）。玩家一睁眼正前方房间中轴线上的大门就是 `BATH-3`（连带着上方木牌 `BATH-3`、红字 `PLAYER ONLY` 与下方空旷砖道形成强引导轴线），而真正的主线入口 `BATH-2` 偏在北墙一侧（见 `int_bath.png` 左门）并不在正面第一眼中。加之 `UiStrings.json` 缺少 `zone.Level_C6_SnowInn.*` 与 `room.Level_C6_SnowInn.*` 翻译，玩家进了 `BATH-3` 只看到扫描器写着 `A3S1 · STOREF`，未必分辨得出自己其实拐进了支线而不是主线。
  2. **核心机制承诺未落地**：`Act3_Dawn_v0.1.md` 第 200 行写明「走出山门背面时，本幕有已发现未完成的支线，提示一次」。但核对 `ActDirector.cs` L117–125，`ExitDoor` 写成 `if (Layout == null || Current + 1 >= Count) return null;`。第三幕就是最后一幕（`Current = 2, Count = 3`），所以 `ExitDoor` 永远是 `null`，**`hud.side.unfinished` 在第三幕一次都不会触发**！探头看了一眼 `A3S1` 或 `A3S6` 打算先走主线的玩家，下山结局前永远收不到提醒。
- **证据**：
  - `Screenshots/art_shots/c6_merge/after/bath_1_entry_east.png`、`c6_overview/after/int_bath.png`；
  - `Tools/LevelSolver/gen_c6_snowinn.py` L388（`cp('cp_a3', 'Room_BATH', 'dawn', -4.5, 0, 0, 90)`）；
  - `Assets/_Project/Scripts/Puzzles/ActDirector.cs` L117–144；`Documentation/GDD/c6/zones/Act3_Dawn_v0.1.md` L200；
  - `Assets/_Project/Resources/UiStrings.json`（缺失 `zone.Level_C6_SnowInn.*`、`room.Level_C6_SnowInn.*`）。
- **建议的最小改动**：
  1. 把 `cp_a3` 出生 `yaw` 从 `90` 调到约 `40–55` 度，让 `BATH-2`（主线门）处于默认视角中心偏左、并用强暖光或水汽雾气标识出它是通往后续的通路；`BATH-3` 加一条储藏室门牌/草帘装饰区分。
  2. 修复 `ActDirector.ExitDoor`：最后一幕无下一幕时可回退锚定 `Socket_LEDGE_02`（或 `Room_DESCENT` 入口前 4 m 触发点），落实 `hud.side.unfinished` 在第三幕的提示。
  3. 在 `UiStrings.json` 补齐 `zone.Level_C6_SnowInn.*` 与 `room.Level_C6_SnowInn.*` 中文显示名称。

---

### 【卡点 4】严重度 P1 · 第一幕主线 `Room_YARD` / `Room_HALL` / `Room_LANE`：`TF_YARD` 正反区分模糊诱发 `E2` 硬件死局，且缺失规划书承诺的 `Plate_LANE`「二层」标牌
- **位置**：第一幕（`dusk`）/ `Room_YARD`、`Room_HALL`、`Room_LANE`。
- **玩家此时知道什么**：进了雪院一眼看见贯穿 `TF_YARD` 的水平冰道连接 `YARD_W` 与 `YARD_E` 两扇一模一样的红框门（`ext_yard_3_high.png`）；随后进大堂 `Room_HALL` 看见木箱 `Box_1` 摆在指向东墙红门 `HALL_02` 的冰带起点（`int_hall.png`）。
- **需要想到什么**：大堂必须把 `HALL_02` 连向**西墙红门 `YARD_W`**，而非更符合顺手逻辑的 `YARD_E`；使箱子由西向东滑出 `YARD_W`，从不被阻拦的 `TF_YARD` 背面（西面）穿过进 `Room_LANE`，最终压下 `Plate_LANE` 给远处的 `Room_POND` 高处门 `POND_UP` 供电。
- **为什么可能想不到**：**错误路线太像正确路线 + 视线对比微弱 + 无反馈**。
  1. 从大堂门口 `HALL_01` 出来后若还没绕去背面逛完 `Room_LANE`，又或是靠记忆连接时看到 `YARD_W` 和 `YARD_E` 长相完全对称（仅门牌文字差一个数字），而 `TF_YARD` 在雪院中距离稍远（见 `ext_yard_1.png` / `ext_yard_2.png`），背面和正面外观都是门框顶 + 亮杏色整块膜（正面仅上方有悬空红字 `PLAYER ONLY`，从大堂里面连门时根本看不见门外字样）。选错连到 `YARD_E` 后（`E2`），箱子一推进去就高速滑进 `TF_YARD` 正面门柱间隙里（`x ≈ 0.52`，卡在 `z = 0.9 / 3.1` 两柱间）无法推离，`LevelC6YardE2PlayTests` 验证此处唯一出路就是等 3 秒卡死提示然后按 `Backspace` 重置整个 `MAIN` 区（若尚未进过 `Room_POND` 拿到 `cp_a1b`，一按重置人直接退回 `Room_GATE` 山门台阶从零重来）。
  2. 如果玩家按解法一进大堂就直接解谜（尚未进过 `Room_LANE` 也没到过 `Room_POND`），把箱子推上冰槽送走后，`Plate_LANE` 位于 20 米外的 `Room_LANE`，且 **设计文档 `Act1_Dusk_v0.1.md` 第 162 行承诺的「压板旁的「二层」标牌」在 `Level_C6_SnowInn.json` 中完全不存在**（`rg "signs"` 零结果，`int_lane.png` 地面/墙面亦无任何供电去向标识），加之未踏入 `Room_POND` 时 `ScannerView` 不显示未发现的 `POND_UP`。玩家在大堂会困惑「箱子滑进别的屋子了，到底点亮了哪扇门？我还要不要追过去找箱子？」。
- **证据**：
  - `Assets/_Project/Data/Levels/Level_C6_SnowInn.json` L5258–5273（`E2_TF_YARD_FRONT`）；`Tools/LevelSolver/gen_c6_snowinn.py` L453–458；
  - `Documentation/GDD/c6/zones/Act1_Dusk_v0.1.md` L162、L267；
  - `Screenshots/art_shots/c6_overview/after/{ext_yard_1,ext_yard_2,ext_yard_3_high,int_hall,int_lane}.png`。
- **建议的最小改动**：
  1. 落实 `Act1_Dusk_v0.1.md` 标牌：在 `Room_LANE` 压板 `Plate_LANE` 前方墙面绘制或挂载「→ 二层高门 / 庭池上层」指示标牌；
  2. 把 `TF_YARD` 正面的 `PlayerOnly` 暖帘门膜改成显著垂布门帘纹样（与可穿物无阻的空膜做外观强区隔），让玩家站在雪院第一秒就能把「这面有布帘、箱子进不去」记在脑子里；
  3. 箱子压下 `Plate_LANE` 时配一句清晰 2D 提示（如「某处高处的门通电开启了」）或通过 `ScannerView` 标注供电方向。

---

### 【卡点 5】严重度 P1 · 第二幕全局 `Room_UP -> Room_COURT -> Room_FLIP`：切幕「回一楼取箱」毫无指引，全英文缩写地名增加导航障碍
- **位置**：第二幕（`night`）/ `Room_UP` -> `Room_COURT` -> `Room_FLIP` <-> `Room_LANE`。
- **玩家此时知道什么**：上一幕自己明明费尽心思把箱子留在 `Room_LANE` 压板上打开了 `POND_UP`，跨过门黑屏醒来已在深夜二层 `Room_UP`。如果直接往北进中庭 `Room_COURT`，通过 `COURT_TFF <-> COURT_N` 绕过 `2.6 m` 雪墙来到 `Room_FLIP`，会遇到一个旋转方屋，上面标着 `BOX ONLY` 的入口，但屋里根本没有箱子。
- **需要想到什么**：**原路折返一楼**：踩着结冰的 `Pool_B` 从二层走下 `Room_POND`（不再被淹死），再回到雪院 `Room_YARD` 绕去 `TF_YARD` 背面进 `Room_LANE`，把第一幕遗留的那个 `Box_1` 推过东侧已开启的 `LANE_02`（`BOX ONLY`）送进二层翻转客房。
- **为什么可能想不到**：**信息不足 + 视线与路网误导 + 材质沟通不完整**。
  1. 开局站在 `Room_UP` 没有半句交代「`POND_UP` 已经常通电、楼下 `Room_LANE` 压板不再有用且多开了一扇送货口」。如果玩家只在二层活动，只有走进 `Room_FLIP` 看 `DoorNameplate` 才能看到 `FLIP-1 -> LANE-2`；但在 `UiStrings.json` 没有任何房间中文化（`MAIN · LANE`、`MAIN · COURT`、`MAIN · BATHG` 全是英文代码缩写），许多玩家无法第一时间反应出 `LANE` 指的是「楼下那条藏在双面门背面的长冰槽走廊」。
  2. 此外在返回 `Room_POND` 踩冻住的 `Pool_B` 时，代码 `WaterSystem.cs` L649–664 直接复制灰盒半透明水面材质 `MAT_Greybox_Ch6_WaterSurface` 微调颜色做冻池面（未套用类似冰道 `IceF_*` 的高亮冰裂纹贴图），玩家看到 `Pool_B` 仍泛半透青蓝光（仅阀门提示 `toast.valveFrozen`），保守玩家可能不敢从高位 `Float_B` 跳下来试踩，转而绕远去 `YARD_N`；另外走 `Room_YARD` 绕向 `TF_YARD` 背面时路径非常窄（`|x| < 1.6`，`LevelC6SnowInnAutoplay.cs` L246），擦着正面就会被传送回已经断电弃用的 `Room_HALL`（且夜表禁用 `HALL_02`，容易白耗时间）。
- **证据**：
  - `Assets/_Project/Data/Levels/Level_C6_SnowInn.json` L4854–4931；
  - `Assets/_Project/Scripts/Puzzles/WaterSystem.cs` L649–664；`LevelC6SnowInnAutoplay.cs` L175–178、L239–269；
  - `Assets/_Project/Resources/UiStrings.json`（缺失 `room.Level_C6_SnowInn.*`、`zone.Level_C6_SnowInn.*`）。
- **建议的最小改动**：
  1. 补全 `Level_C6_SnowInn` 在 `UiStrings.json` 中的所有 `MAIN` 与支线房间中文名；
  2. 为 `FrozenLook_Pool_B` 换上和地面冰条一致的高对比冰裂纹反光质感，一眼认出「池水已冻成冰地」；
  3. 玩家在深夜首次走进 `Room_FLIP` 却不见箱子时，借助更明显的门框标牌（如「→ 冰槽走廊」）与 `LANE_02` 门侧引路灯引导回一楼取箱。

---

### 【卡点 6】严重度 P1 · 全章核心 UI 与第二幕中庭：`ScannerView` 24 行截断抹掉全部活跃连线，中庭 `E3`/`E5` 缺死局检测且冰环改接有 50% 误选率
- **位置**：全章后半程 `ScannerView`；第二幕（`night`）/ `Room_COURT`、`Room_FLIP`。
- **玩家此时知道什么**：玩家按 `Tab` 依赖扫描器确认自己已发现的所有红门和当前 `LINKS`；在中庭决定是先跑冰环再在 `Room_BATHG` 改门，还是在 `Room_FLIP` 旋转送箱。
- **需要想到什么**：
  1. 在 `Room_COURT` 用冰环先蓄箱再远端改门时（`Act2_Night_v0.1.md` §3.2 #12'），**必须改连孤门正面 `COURT_TFF`**（因为箱子始终向东撞正面），**不能改连西墙雪洞 `COURT_W`**（`E5` 有几率把刚向东出的箱子瞬间拍死在被密封的 `COURT_TFF` 门前）；且推箱进中庭前必须确定 `COURT_TFF` 至少连着某个目标（否则 `E3` 一样堵在正面门柱）；
  2. 在 `Room_FLIP` 转 `+90°` 把箱子推过 `FLIP_H`（`ObjectOnly`）后，自己无法跟穿 `FLIP_H`，需**再次按旋转 `-90°` 复原房间**从 `FLIP_02` 离开。
- **为什么可能想不到**：**UI 信息截断 + 50% 盲猜风险 + 无防呆提示**。
  1. **`ScannerView` 24 行上限强行截断（工程级信息缺失）**：因主线 13 个房间全放在同一个 `MAIN` 分区内，`ScannerView.cs`（L35 `MaxRows = 24`、L389–445 `CapRows()`）按「本房间 -> 本区已发现（每扇门与每间房各占一行）-> 其他区摘要 -> `LINKS` 当前连接表」顺序渲染。进入 Act 2 / Act 3 后，`MAIN` 发现门数量通常超过 25–35 扇，总行数轻松突破 50 行——**不仅后期发现的远端房间（`BATHG`、`POND`、`LEDGE`）全部被折叠进 `"…… 还有 N 行"`，连最关键的「`LINKS` 当前连接表」也总是排在最后而首先被切掉**！玩家甚至没法通过 `Tab` 查看 `COURT_TFF` 或 `FLIP` 此刻连着谁！
  2. **`E5` 冰环改接与 `E3` 缺陷阱检测**：玩家直觉里会把箱子「送往外部红门 `COURT_W`」和「经孤门 `COURT_TFF` 送出去」当成两个等价红门（就像同房间解 `§3.1` 第 10 步两条路都通一样），但在冰环转动中途如果错选 `COURT_W -> BATHG_01`（`E5`），有一半概率箱子正朝东飞向变成实心膜的 `COURT_TFF` 并紧贴门柱死卡。然而 `Level_C6_SnowInn.json` 没有为 `TF_COURT` 正面配任何 `boxTraps`，甚至在箱子滑行中 `StuckDetector` 也保持静默。
  3. **`Room_FLIP` 未设中心位标线**：如果玩家先在 `Room_FLIP` 轻碰了箱子让它偏离 `x = 0`，没有地标提示旋转后箱子会卡在普通塌塌米上。
- **证据**：
  - `Assets/_Project/Scripts/UI/ScannerView.cs` L35、L389–445；
  - `Documentation/GDD/c6/zones/Act2_Night_v0.1.md` L224–234、L248；`Assets/_Project/Data/Levels/Level_C6_SnowInn.json` L5258–5273；
  - `Assets/_Project/Scripts/Puzzles/LevelC6SnowInnAutoplay.cs` L291–324。
- **建议的最小改动**：
  1. 调高 `ScannerView.MaxRows` 或在多区大关将 `LINKS`（活跃连接）挪到 `DISCOVERED` 前方优先显示，并在夜间/清晨过滤或折叠已 `enabled: false` 的废弃红门（如 `YARD_W/E`、`HALL_02`、`COURT_TFF/W/N`）。
  2. 在 `Level_C6_SnowInn.json` 中为 `TF_COURT` 正面增补 `boxTraps` 捕获区（对齐 `E2_TF_YARD_FRONT` 标准）。
  3. 在 `Room_FLIP` 中心地面铺设一块清晰木垫/坐标纹路正对墙面冰带起点，暗示箱子停中再转。

---

### 【卡点 7】严重度 P1 · 支线 `A1S` / `A3S6`「石灯之铃」：冰面/雪外踩断脚印完全「零提示」，且雪院多盏装饰灯混淆交互语义
- **位置**：第一幕 `Room_YARD` & `A1S / Room_SIDE`；第三幕 `A3S6 / Room_BFRONT`、`Room_BYARD`。
- **玩家此时知道什么**：进 `A1S` / `A3S6` 看见石灯带起步圈、另一头有压板，需要走过去踩住压板然后回去拉铃。在 `A3S6 / Room_BFRONT` 中，起步圈到压板之间正横着一大块平整表面（`IceF_BFRONT_1`）。
- **需要想到什么**：离开雪地（包括踩上 `Room_BFRONT` 中央 `IceF_BFRONT_1` 滑冰或 `Room_SIDE` 北侧 `0.1 m` 木回廊）就会立刻抹断当前录制，必须**全程脚不离雪地贴南/东边绕远路**到压板。
- **为什么可能想不到**：**机制规则不透明 + 无反馈 + 装饰混淆 + 策划与实体偏差**。
  1. 搜索确认整个 `FootprintSystem.cs` 中 `FootprintEventKind.Broken` **没有任何 HUD 通知（Toast）**！玩家直线穿过 `Room_BFRONT` 中央去压板时脚印早已在刚踩上滑面第一帧断掉了，却毫无醒目文字警告，直到折返回去拉响铜铃才发现脚印重影半途落进雪坑不往前走（或只听到空响哑铃声）。
  2. 虽 `Act3_Dawn_v0.1.md` §9 第 4 条明确决策用「踏石代替冰面」，但**实际建出的 `Level_C6_SnowInn.json`（L3998–4013）与 `act3_dawn.py`（L329）仍保留了滑冰面 `IceF_BFRONT_1`（7×6 m）**，滑面甚至让玩家步幅收不住更容易切入断路。此外若玩家第一幕没去过 `A1S`，到了 `A3S6` 就是零教学第一次碰脚印机制直接吃断路坑。
  3. 外观污染：看 `ext_yard_2.png`、`ext_yard_3_high.png`，主线大院 `Room_YARD` 放置了多盏发光的装饰性小石灯（无交互、无铃铛），但玩家会误以为是机关先挨个走近狂按 `E`。
  4. **测试覆盖盲区**：`LevelC6SnowInnAutoplaySide.cs` L40–45 的 `switch` 中缺少 `A1S` 分支（直接报错 `Fail("no robot for side zone A1S")`），意味着 `A1S` 全流程通关暂缺自动化机器人验证。
- **证据**：
  - `Assets/_Project/Scripts/Puzzles/FootprintSystem.cs` 搜索结果（无 `Toast`/`Notice`）；
  - `Assets/_Project/Data/Levels/Level_C6_SnowInn.json` L3998–4045（`IceF_BFRONT_1`）；`Act3_Dawn_v0.1.md` L332；
  - `Assets/_Project/Scripts/Puzzles/LevelC6SnowInnAutoplaySide.cs` L38–45、L421–435；`ext_yard_2.png`、`ext_yard_3_high.png`。
- **建议的最小改动**：
  1. 在 `FootprintSystem` 发生 `Broken`（尤其 `LeftSnow`）的瞬间发出短提示 `toast.footprintBroken`（「脚印离雪中断了，回石灯圈重走」）与明确消散声效。
  2. 在 `Room_BFRONT` 中央铺明显区别于雪地的深色木板/青石踏步或用边缘积雪清晰勾勒「可走雪道」。
  3. 在 `Room_SIDE` 与 `Room_BFRONT` 把起步圈（`1.5 m` 半径）雪地圈边界加亮光晕、石灯挂醒目铜铃垂绳，同时调暗 `Room_YARD` 装饰石灯（或取消亮光源）消除混淆。
  4. 尽快补齐 `A1S` 的 `AutoplaySide` 测试分支并跑通 PlayMode 验证。

---

### 【卡点 8】严重度 P2 · 第二幕支线 `A2S4`「屋根裏」：`Room_ATTIC` 暗区高处雪绳不易被看见，「用完台子阻路要放雪」反转易引发盲寻
- **位置**：第二幕支线 `A2S4` / `Room_ATTIC`、`Room_UPPER`。
- **玩家此时知道什么**：玩家已经通过 `Room_LOFT` 学会「积雪口接红框舱口 -> 灌满斗让台子升起」，来到 `Room_ATTIC` 用相同方法升起 `Plat_ATTIC_A` 爬上 `2.6 m` 货架进 `Room_UPPER` 借 `Plat_UPPER_B` 通过高窗看到并发现 `NOOK_01`。
- **需要想到什么**：下回 `Room_ATTIC` 后发现原本升起的 `Plat_ATTIC_A` 刚好在矮道正中把通往 `ATTIC_04` 的路卡得死死的，必须找房间里挂在高梁下的雪绳机关（`Bucket_ATTIC_A` 的 `lever` 位于 `(-2.4, 2.6, -0.5)`）拉一下放空雪斗，让台子回落打开通路。
- **为什么可能想不到**：**视线盲区（照明与高度）+ 反直觉交互物件体积过小**。
  - 实看 `Screenshots/art_shots/c6_overview/after/int_attic.png`：房梁下阴影较暗，中间粉红色升降台极大，而左上方离地 `2.6 m` 处的放雪拉绳末端只是一个悬在空中的小粉红方条，如果玩家从右边高架摔回地面顺着矮通道走撞在升起的台面边时，平视视角（眼高约 `1.7 m`）完全扫不到左上方这根短绳。加上前面才刚特意强调「改接雪源后已满的斗依然保留雪不会掉」（Puzzle 2），玩家第一时间可能会怀疑「是不是要去 `Room_EAVES` 找什么关闭口」而跑一大段回头路。
- **证据**：
  - `Screenshots/art_shots/c6_overview/after/int_attic.png`；`act2_night.py` L345–373；`LevelC6SnowInnAutoplaySide.cs` L360–378。
- **建议的最小改动**：将 `Bucket_ATTIC_A` 的放雪拉绳末端下放至 `y ≈ 1.8–2.0 m` 的自然平视范围，并在绳尾挂反光/木握把与微弱悬灯照亮绳索区域。

---

### 【卡点 9】严重度 P2 · 第二幕支线 `A2S7`「无门之间」`Room_GUESTC`：行灯入口藏在侧身位、扁平灯座与榻榻米混色、持灯无声屏蔽一切交互
- **位置**：第二幕支线 `A2S7` / `Room_GUESTC`、`Room_GUESTD`、`Room_GUESTE`。
- **玩家此时知道什么**：玩家走进 `Room_UP` 东侧 `UP_03`，进入幽静日式客房 `Room_GUESTC`。
- **需要想到什么**：先转向左手找亮着的行灯拿起来放到东南地面的底座照亮东墙障子发现门影，每次想推箱前（`Room_GUESTE`）必须先把行灯安放到某处空灯座才能双手空出来推箱子。
- **为什么可能想不到**：**视线看不到 + 视觉混色 + 交互静默剥夺**。
  1. 看 `Screenshots/art_shots/c6_merge/after/guestc_1_spawn_east.png`，从 `UP_03` 迈进 `Room_GUESTC` 面向正东时，正前方只有素白大障子和地角一块深色小坐垫般的目标灯座 `LS_GUESTC_E`，而**唯一亮着的行灯 `LS_GUESTC_N` 在左后/左侧墙边**，刚进门很容易因为正前面什么亮灯都没看到而愣住；在 `int_guestc.png` 中右前角的深褐色底座 `LS_GUESTC_E` 紧贴榻榻米黑边，几乎隐身在暗处。
  2. `ShojiSystem.cs` 通过 `IInteractionOverride` 拦截持有行灯时的一切其他物品交互且不可随地乱丢（地板提示 `toast.lampNoRoom`「这里放不下行灯」），撞向箱子也得真走上去抵住才会弹一次 `toast.lampNoPush`，玩家拎灯绕房间找交互点时会有短暂的手感卡顿；另外章节外屋和正厅也有大量装饰格子障子（`ext_yard_1.png` 走廊上层等），需靠扫描/透光质感把解谜障子区分出来。
- **证据**：
  - `Screenshots/art_shots/c6_merge/after/guestc_1_spawn_east.png`、`c6_overview/after/int_guestc.png`；`ShojiSystem.cs` L236–240、L294、L387；`UiStrings.json` L401–402。
- **建议的最小改动**：在 `Room_GUESTC` 的行灯灯座底加醒目浅木托台与一圈微弱导引光圈，并在入场正前方视野带入至少一半 `LS_GUESTC_N` 暖光影；把 `toast.lampNoRoom` 文案改写为「这里放不下行灯，请放到房内木灯座上」。

---

### 【卡点 10】严重度 P2 · 全章视觉指引与环境可读性瑕疵（悬浮盒体、`Room_DESCENT` 黑暗阶梯、装饰汤池误导）
- **位置**：全章室外、`Room_DESCENT`、`Room_BATH`。
- **问题具体表现**：
  1. **天际线「悬浮未贴图盒子房间」外漏（`ext_gate_1.png`、`ext_yard_3_high.png`、`ext_court_2.png`、`ext_ledge_1.png`）**：多张室外后处理镜头中，远方山林或矮墙上方明显露出了悬空的其他方盒室体甚至红门外框（如 `Room_HALL`/`Room_LANE` 位于 `x=40` 与 `Room_YARD` 同海拔水平邻接）。由于 `RoomVisibilitySolver.cs`（L113、L145–150）对 `Exterior` 房全方向开放采可见集并穿透连接深度，即使开启 `culling: true` 这些远景壳体仍存在一定概率在运行时穿帮（具体以运行时实机为准），不仅毁坏沉浸感还会提前剧透空间结构。
  2. **终点阶梯 `Room_DESCENT` 过于漆黑**：`ext_descent_2.png` 中下山阶梯处整片陷入极低亮度暗调，玩家走出最终高潮后步向未知狭窄黑缝可能会误判为未加载完或要摔下去而止步观望。
  3. **`Room_BATH` 大汤池抢镜**：`int_bath.png` 与 `bath_1_entry_east.png` 中巨大的蓝色内汤池与满水圆木桶完全只是贴图刚体（`Dressing_SouthBath` / `Dressing_SoutheastSoakingTub`），第一幕刚玩过蓄水的玩家大概率会绕池找不存在的水阀。
  4. **门牌定位轻微重叠**：`int_bath.png` 右门木牌 `BATH-` 右侧贴近框线；`bath_1_entry_east.png` 中 `BATH-3` 木牌与下方悬空 `PLAYER ONLY` 竖直紧压对齐略显杂乱。
- **证据**：`Screenshots/art_shots/c6_overview/after/{ext_gate_1,ext_yard_3_high,ext_court_2,ext_ledge_1,ext_descent_2,int_bath}.png`；`Screenshots/art_shots/c6_merge/after/bath_1_entry_east.png`；`RoomVisibilitySolver.cs` L111–150；`gen_c6_snowinn.py` L160–163。
- **建议的最小改动**：调整室外周遭山石/松林遮挡体或收紧 `RoomVisibilitySolver` 对 `Exterior` 之间的远室裁剪；在 `Room_DESCENT` 阶梯每隔 4 级增设微暖雪灯照亮终点去路；微调 `GateSign` 本地高度偏移避开 `SnowInnTag` 木牌底边。

---

## 3. 机制教学检查

`Level_C6_SnowInn.json` 全局 `hints`（L21–38）**仅包含四条基础动词**：`LevelStart -> Move`、`DoorSpotted -> Scan`、`RedDoorSpotted -> Connect`、`EnterRotatableRoom -> Rotate`。**第 6 章没有为任何一个新机制配置额外 `hints` 条目**，全靠关卡几何与试错隐式教学。检查结果如下：

| 机制 | 首次出现位置 | 是否先在安全处单独教过？ | `hints` / 反馈覆盖情况 |
|---|---|---|---|
| **⑤ 双面门 (`StandingDoor`)** | Act 1 `Room_YARD` 中央 `TF_YARD` | **部分安全**：穿去 `HALL` 与 `LANE` 本身安全可逆；但「正面只过人挡箱子」直接绑定在首次箱谜中 | 无 `hints`，仅门顶小字 `PLAYER ONLY`；极易触发 `E2` 陷阱导致首次直接学会就是「卡死重置」。 |
| **② 冰面滑行（人 & 箱）** | Act 1 `Room_YARD`（人）、`Room_HALL`（箱） | **是**：先人踩冰道，再在安全大厅单独直线推箱测试滑出 | 无 `hints`；`Room_HALL` 推箱进红门前安全教学合格，唯「人当止挡（E4）」未在主线前置练习。 |
| **② × 旋转：墙面冰转地面** | Act 2 `Room_FLIP`（北墙 `IceF_FLIP_N` + 旋转 `+90°`） | **否**：首次出现直接与送箱上 `COURT_SB` 结合 | 仅有通用 `EnterRotatableRoom -> Rotate`；若玩家在冰条上没站稳触发 `rotate.reject.playerSliding` 有清楚报错，但旋转前应先停中间缺少地面提示。 |
| **② × ⑤：冰环先推后接** | Act 2 `Room_COURT`（`COURT_TFF <-> COURT_W`） | **否**（设计定为非必需高手解，可跳过直接送 `BATHG_01`） | 全无教学提示；若尝试并错改 `COURT_W` (`E5`) 无机制防呆。 |
| **③ 水位、浮台与结冰水面** | 满/放水：Act 1 `Room_POND`<br>结冰水面：Act 2 `Room_POND` | **是**：第一幕单阀切 A/B 无水深坑误触即重置且安全可逆；第二幕结冰直接平走 | 结冰时拧阀有 `toast.valveFrozen`（「阀门冻住了，拧不动」），但冰池外观延续灰盒水面着色不够像实冰。 |
| **③ 水面倒影找门 + 水下预连门** | Act 3 `Room_POND`（`Inlet_A` + 低窗倒影 + `POND_H`） | **否（严重断层）**：进水口开关、等 `1.5s` 平静照倒影、水下可连不能穿、放水钻井**全部首次集中在同一最终谜题** | `Act3_Dawn_v0.1.md` 主动写明「不加新提示」；`Inlet_A` 被 `Screen` 遮挡；水静置无音效；前两幕留着开着的 `Inlet_A` 和不可用红框 `POND_H` 反而造成反向先入为主。 |
| **⑥ 雪中脚印与铜铃** | 支线 `A1S / Room_SIDE`（或跳过直接到 `A3S6 / Room_BFRONT`） | `A1S` 是安全单独单题教学；但若跳过 `A1S`，Act 3 `A3S6` 直接上场就考中央大冰块绕路 | **最大疏漏：`FootprintSystem` 踩出雪地打断脚印完全没有任何 HUD Toast**；`Room_YARD` 多盏装饰灯混淆预期。 |
| **⑦ 便携行灯与障子纸影** | 支线 `A2S7 / Room_GUESTC` | **基本是**：首关 `GUESTC` 即教「移灯看影再连门」；第 2 题教区分假影；第 3 题叠加推箱 | 持灯禁推箱只有碰上才弹 `toast.lampNoPush`，禁乱放仅弹含糊的 `toast.lampNoRoom`；且开局灯位置与暗木垫底座欠明显。 |
| **④ 积雪配重与倒雪放绳** | 支线 `A2S4 / Room_LOFT` & `Room_ATTIC` | 第 1 题 `LOFT -> EAVES` 安全单题教学不错；但第 3 题「拉绳放空让台让路」在高暗处突袭 | 无明确绳索提示，高 `2.6 m` 小绳端藏在阴影里极易以为是装饰而忽略。 |
| **① 热气融冰** | 支线 `A3S1 / Room_STOREF` | 前两题（融门 `STORE_04`、融高冰座 `Ice_STORE_2`）安全单独教得极好；第 3 题直接混合「先接门再融推」陷阱 | 融冰中断立即归零读条仅凭视觉白雾停，尚可理解；但第 3 题缺少不先接门的误触兜底。 |

---

## 4. 支线可发现性评估

全章 5 条支线的结构全部真实做进了 `Level_C6_SnowInn.json`（尽管 `gen_c6_snowinn.py` 头部过时 docstring 还写着「后续谜题尚未建造」，实测 JSON 与 `LevelC6SnowInnAutoplaySide.cs` 中后 4 条支线均完整实装多房间流程）。然而**支线标识与玩家感知机制存在明显缺陷**：

1. **原计划的「平面图支线标记」并未实装**：`Level_C6_Concept_v0.2.md` §3.4 约定「入口门被发现后，扫描器平面图在该区域标小记号；完成后变实心」，经检查 `FloorPlanView.cs` 中无任何支线标点或完成态绘制代码。
2. **`ActDirector.ExitHint` 存在两个盲区**：该提示只在「玩家已经走进过支线内部房间（`RoomVisitLog` 记了房间）」且在上一幕出口 4 米内才会提示——**对擦肩而过没踏入门口的玩家从不触发**，并且如卡点 #3 所证，**在第三幕完全失效**。
3. **5 条支线逐条评估**：

| 支线（区域 / 幕） | 入口门与位置 | 玩家会注意到吗？ | 奖励（`c6.side.*`）与是否值得绕路 |
|---|---|---|---|
| **石灯之铃（上）**（`A1S` · 第一幕） | `Socket_YARD_SW`（`Room_YARD` 南墙西侧，`x=-6, z=-10`） | **低**。进门朝北时在身后左手，与正门 `YARD_S` 外观颜色完全一致（`ext_yard_2.png`），仅多一行细小红字 `PLAYER ONLY`。进入深夜即雪封永久关闭。 | `一只小铜铃`。体量轻（1 题 2–3 分钟），作为纯机制试玩不错；但过早藏身背后，且缺 `AutoplaySide` 测试用例保护。 |
| **无门之间**（`A2S7` · 第二幕） | `Socket_UP_03`（`Room_UP` 东墙） | **中**。二层走廊狭长，左右皆能见，但外观与走廊门同色毫无「此处是可选支线」区隔，易被当成主线房间走错或刻意绕开。 | `一扇菱格行灯纸屏`。3 题约 6–10 分钟，美术气氛与第 2/3 题设计质量很高，**过程精彩值得绕路**，但 `Room_HIDE` 陷阱与暗地板灯座略消磨乐趣。 |
| **屋根裏**（`A2S4` · 第二幕） | `Socket_UP_04`（`Room_UP` 西墙） | **中**。同上位于二层必经道旁，`UP_04` 内部需继续深入至 `EAVES` 才能看见屋檐雪口。 | `一只提梁小雪斗`。3 题垂直来回且第 3 题暗区寻绳耗时偏高（7–11 分钟），奖励仅为结局石台一件静物陈列，**对非全收集玩家性价比偏低**。 |
| **汤之仓库**（`A3S1` · 第三幕） | `Socket_BATH_03`（`Room_BATH` 东墙） | **过高（易被误当主线）**。`cp_a3` 出生面朝正东正对着 `BATH-3`（`bath_1_entry_east.png`），反而让真正主线门 `BATH-2` 偏在一侧。 | `一只带盖青釉碗`。3 题解构热气×冰面很巧妙，但因 `Room_STOREIN` 矮洞缺 `boxTraps` 极易卡死，加上误导主线动线，**实际体验摩擦极大**。 |
| **石灯之铃（下）**（`A3S6` · 第三幕） | `Socket_SVC_03`（`Room_SVC` 西墙） | **中高**。检修通道宽仅 `4 m` 长 `14 m`，经过时一定贴脸看见这扇朝西的 `PLAYER ONLY` 门。 | `一对红绳系的铜牌`。2 题约 4–6 分钟短小精悍、谜题反转清晰（中央冰阻路径 + 双人影协调），**值得一玩**，前提是修好断脚印提醒与第三幕漏出的 `ExitHint`。 |

- **奖励动机整体评价**：所有 5 个支线彩蛋目前都是单纯收集陈列在 `Room_LEDGE` 终点石台的小摆件（`SideQuestDirector.cs`），**前两幕全程没有暗示玩家后面会有收藏台、拿到后也仅弹出「找到了：{0}」而无任何旅店背景文字或功能解锁**。玩家如果不清楚第 6 章的传统，支线探索驱动力完全依赖「看到新机制门的好奇心」，一旦在某条长支线吃亏卡死重置，很容易选择放弃其他支线直奔主线。

---

## 5. 节奏评估（重复步行、滑行停顿与纯读条等待）

1. **第二幕跨区大长途折返跑图（最主要枯燥感来源）**：
   - 由于 `Room_UP` 开局没有任何「箱子在楼下旧区」的暗示，常规玩家极其大概率走一趟完整空探索：`Room_UP -> COURT_S -> 跨雪墙 -> FLIP（发现空无一物）`，再原路撤回：**`FLIP -> COURT -> UP -> POND（跳下冰面）-> YARD -> TF_YARD 背面 -> LANE`** 推箱，推完再反走 **`LANE -> TF_YARD 背面 -> YARD -> POND（爬上 `Float_B` 回二层）-> UP -> COURT -> FLIP`** 才真正开始旋转解谜；之后按 `Act2_Night_v0.1.md` §3.1 无环路线，甚至还要多往返一次 `COURT <-> UP <-> POND <-> BATHG` 提前踩点，最后再返程推箱、再跑一次进门。仅主线就在同一条 `UP ↔ POND ↔ YARD` 动线上反复横跳 **3 到 4 个来回**，全是纯奔跑（`4.0 m/s`）没有新操作。
2. **阀门、水静、融冰与积雪的纯站立读条累计**：
   - **阀门**：每次固定等待 `4.0 s`；第一幕最少 1 次（4s）；第三幕理想路径需开闭共 2 次 + `1.5s` 等水静止 = 至少 **`9.5 s`** 干等，若按错顺序先放空 `Pool_B` 再补关进水口、或没等 `1.5s` 就移开视线反复怀疑，需额外增加 `8–16s` 读条与上平台跑路时间。
   - **浮台 `Float_B`**：移动速度仅 `0.25 m/s`，升降 `0.7 m` 耗时 `2.8 s`。如果玩家习惯等它完全停死才敢跳上，加上上平台前的瞄准起跳节奏较慢。
   - **热气融冰（`A3S1`）与积雪灌斗（`A2S4`）**：`meltSeconds = 4.0s` 且断连瞬时清零重置（至少融 4 处 = `16s` 干看蒸汽冒白烟）；`fillSeconds = 3.0s` + 台面移动 `1.8s`（至少等 4 次升降交互 ≈ `19s` 站在原地等斗满台动）。当玩家解谜卡壳反复切换门连线时，每次 3–4 秒「重读条」会快速消耗耐心。
3. **冰面控制摩擦**：
   - 箱子 `slideSpeed = 3.0 m/s`（在长 `14 m` 中庭冰环跑一圈约 `4.7 s`；第一幕跨院门滑入 `Room_LANE` 约 `5 s`），滑行节奏感在初见时很好玩，但玩家站上冰面时的低减速加速度（`iceDeceleration = 1.5 m/s²`）会导致跨门前刹不住车或踩偏，以及在 `Room_FLIP` 想微调位置却因还在极慢漂移而被 ROTATE 拒之门外（`rotate.reject.playerSliding`）。
4. **切幕黑屏与跨门体验**：
   - `ActDirector` 切幕黑屏 `0.8 s`（减眩晕 `0.25 s`），流畅不拖沓。**主要打断感来自区域重置**：第一幕在拿 `cp_a1b` 前于庭院踩中 `E2` 重置会将 `MAIN` 全数清空、玩家退回 `Room_GATE` 门外重启；第二幕在 `cp_a2b`（箱落冰道）写下前任何失误都要从 `Room_UP` 重新跑 `UP <-> LANE <-> FLIP`。

---

## 6. 不确定点（需真人试玩或机器人跑法「待验证」）

1. **室外远景「悬空盒体建筑」在实机运行时是否真穿帮（待验证）**：
   - 依据：`Screenshots/art_shots/c6_overview/after/{ext_gate_1,ext_yard_3_high,ext_court_2,ext_ledge_1}.png` 明显可见远方漂浮未封边方盒与红门，但需确认这些截图是否与 Play Mode 的 `RoomVisibility` 最终开启状态一致；`RoomVisibilitySolver.cs`（L113、L145）将所有 `Exterior` 视为 `AllOpen` 且顺门拓展可视集，可能真让相邻的 `HALL`/`LANE`/`SHED` 在户外远景露出。
2. **`A1S`「石灯之铃（上）」尚未经过自动通关机器人全流程检验（待验证）**：
   - 依据：`LevelC6SnowInnAutoplaySide.cs` L40–45 对 `"A1S"` 直接失败返回（`"no robot for side zone A1S"`），实际运行时从 `Room_SIDE` 石灯绕过雪道录制后踩 `0.1 m` 木回廊 `Veranda_SIDE` 进入 `Room_SHED` 拿彩蛋是否存在隐性碰撞体（`Dressing_C604_SHED_*`）阻挡或门槛高度问题尚未被自动测试证明。
3. **第三幕 `Room_POND` 西侧 `0.5 m` 低窗的水面倒影「真人有效瞄准窗口」有多大（待验证）**：
   - 依据：虽然 `Autoplay` 从 `(-2.5, 0.9, 0.5)` 瞄 `(-7.05, 0.8, 0.5)` 必能触发 `DiscoverySource.Reflection`，但真人首次站在 `Pool_A` 边缘不同站位、低头俯角与水体镜面反光表现下，倒影里的山门门框是否一眼清晰可见、还是因为太矮太偏而长时间找不到，急需真人观察。
4. **第二幕 `Room_COURT` 中 `E3` / `E5` 贴中庭孤门正面停住后，玩家在自由雪地上能否靠手动从侧边推回救场（待验证）**：
   - 依据：`Act2_Night_v0.1.md` L226 明写 `E3`「只能在侧边靠雪地自由推回，待机器人证明推得回来」，且当前 `Level_C6_SnowInn.json` 无该处 `boxTraps`。考虑到 `TF_COURT` 同属含两侧门柱的标准双面门结构，它是否与 `E2_TF_YARD_FRONT` 一样其实死夹卡死，需补写 PlayMode 用例实测。
5. **第一幕玩家提前去 `Gallery` 关 `Inlet_A` 并把 `Pool_A` 灌满后照出 `LEDGE_01` 倒影的实际触发率（待验证）**：
   - 依据：`SocketGazeDiscovery.cs` L88–90 跳过 `IsEnabled` 校验；第一幕如果好奇玩家上去乱拧水、在倒影发现了不能连的门而进入第三幕后又「重新变回未发现」，真人是否会疑惑这是系统回档 Bug。
6. **在无 `planOffset` 且所有房间散布百米级离散孤岛坐标系下的 `FloorPlanView` 平面图可读性（待验证）**：
   - 依据：`Room_GATE (0,0,-40)`、`Room_HALL (40,0,0)`、`Room_COURT (80,0,40)`、`Room_BATH (80,0,-40)`、`Room_DESCENT (-40,-3.06,140)` 在世界空间中大跨度离散摆放（通过传送门虚接），且 `UiStrings.json` 无中文化标签、`FloorPlanView.cs` 无支线小图标——真人按下平面图后是能看懂还是会被这种“孤岛分散式拓扑”彻底搞晕，需真人测试确认。
7. **第三幕可选箱子路线（`BATHG_01 -> POND_R`）是否真有玩家主动尝试与误推卡角体验（待验证）**：
   - 依据：`Act3_Dawn_v0.1.md` §3.2 提到送来箱子放甲板东贴回廊当垫脚、且强调「贴北墙落地时不能往南推（`Issue #87`）」。普通玩家在不知情「这是垫脚箱」前是否会白白把箱子推离回廊反而增加挫败，需观察。
