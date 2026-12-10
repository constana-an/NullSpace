# 第 7 章 · 舞台机械契约 v0.1（精简版：切片用）

| 字段 | 内容 |
|---|---|
| 范围 | 声明式舞台提示本（cue）、只由提示本改连接的换景门 `SocketKind.Stage`、追光 + 色片 + 有颜色要求的传感器、包厢栏板的注视开口、幕表扩展（道具与提示本状态） |
| 依据 | `GDD/c7/Level_C7_Concept_v0.2.md` §5（用户 2026-12-07「全部同意」）；`Ch7_Carry_Contract.md`（插槽、提示页是 `kind: "score"` 的道具）；第 3 章光束（`LightBeamSolver.Trace`）；第 6 章升降台（`MovingPlatform`）与幕表（`Ch6_Phase2_Systems_Contract.md` §1） |
| 状态 | v0.1 2026-12-07 lead 写。切片 `Sandbox_Opera_Slice_01`（概念 §7 P2a）只用到 §1–§4；§5、§6 在 P2b 前实现。标「lead 定」的条目试玩后可改 |
| 不做 | 吊杆自带按钮（搭乘）、吊灯、前厅钟等支线机关：试玩切片后另行补充 |

不带本契约新键的关卡行为不变。

---

## 1. 舞台提示本（声明式）

### 1.1 规则（玩家视角）

1. 监督台上有 N 个**提示槽**（就是只收 `score` 的道具插槽），玩家把提示页插进去。
2. 拉 **GO**（监督台上的拉杆，交互键）：舞台变成「缺省状态 + 插着的每一页声明的状态」。拔掉一页再拉 GO，那一页管的东西回到缺省状态。
3. 两页改同一个目标时，**槽位靠后的覆盖靠前的**。监督台上被覆盖的那一页亮黄色图标。
4. 一页有**前置条件**（例如「幕」要求绞盘已解锁）时，条件不满足的页亮红色图标，并写明卡在哪一步（图标 + 目标的名字）。
5. **GO 是原子的**：先整体校验（前置条件、会不会夹到玩家或箱子、要动的东西是否正在动），全部通过才执行；任何一条不通过就**整体拒绝，什么都不改**，HUD 提示原因，日志写 `rejected reason=`。
6. 执行时按槽位顺序动画，每一项**到位才算完成**（升降台到达停靠位）；全部完成前算 Busy：不能写存档点、不能 Undo、不能再拉 GO（拉杆提示「换景中」）。
7. 换景改到的门膜，在 GO 完成后重新采集（静态采集，不是实时 Portal）。

### 1.2 数据（关卡级）

```json
"cueDesk": {
  "slots": [ "CueSlot_1", "CueSlot_2", "CueSlot_3" ],
  "go": [ { "id": "Go_Desk", "roomId": "Room_WINGR", "position": { "x": 1.2, "y": 0, "z": 2.0 }, "yaw": 180 } ]
},
"cues": [
  { "code": "moon", "nameKey": "c7.cue.moon",
    "effects": [ { "platform": "Fly_Moon", "stop": 1 } ] },
  { "code": "door", "nameKey": "c7.cue.door", "requires": [ { "powered": "Socket_STAGE_Paint" } ],
    "effects": [ { "connect": [ "Socket_STAGE_Paint", "Socket_FOYER_Main" ] } ] },
  { "code": "curtain", "nameKey": "c7.cue.curtain", "requires": [ { "active": "Sensor_Winch" } ],
    "effects": [ { "platform": "Curtain_Main", "stop": 1 } ] }
]
```

| 键 | 说明 |
|---|---|
| `cueDesk.slots` | 提示槽的插槽 id，按槽位顺序。必须是本关的插槽，`accepts.kind` 必须是 `score`，不能 `lock` |
| `cueDesk.go` | GO 拉杆（至少一个）。`InteractionPoints/CueGo_<id>`（BoxCollider + `CueGo`）。可以有多个（遥控 GO），作用相同 |
| `cues[].code` | 与提示页道具的 `code` 对应。插着的页没有对应的 cue = 空页（无效果，不报错，给干扰页用） |
| `cues[].effects` | 每项是下列之一：`{ platform, stop }` 升降台到某停靠位；`{ enable: <socketId> }` / `{ disable: <socketId> }` 门洞启用 / 封死（禁用的一端不能穿，`RoomGraph.IsTraversable`）；`{ reveal: a }` / `{ conceal: a }` 藏起的门显形 / 藏起；`{ connect: [a, b] }` 两扇 Stage 门相连（替换语义）；`{ seal: a }` Stage 门断开 |
| `cues[].requires` | 前置条件，每项是 `{ powered: <socketId> }`、`{ active: <源 id> }`（压板 / 传感器 / 插槽）或 `{ revealed: <socketId> }`（门已显形），都可带 `nameKey` 给被拒 toast 用 |

**缺省状态**：升降台 = `initialStop`；门洞 = 关卡 JSON 的 `enabled`；Stage 门 = 关卡 JSON `connections` 里写的连接（没写就断开）。被 cue 管的升降台不能再写 `drivenBy`（校验）。

### 1.3 运行时

| 文件 | 内容 |
|---|---|
| `Puzzles/CueRules.cs`（纯逻辑） | `Resolve(slots 里的页, cues, 缺省)` → 目标状态 + 每页的状态（生效 / 被覆盖 / 前置条件不满足 / 空页）。EditMode 测试全覆盖 |
| `Puzzles/CueSystem.cs`（场景对象 `Cue`） | GO：解析 → 校验（前置条件、升降台 `CrushCheck` 预检、门洞上有没有人）→ 执行（按槽位顺序调 `MovingPlatform.SetTarget`、`RoomGraph.SetStageLink`、`SetEnabled`）→ 等到位 → 重新采集门膜。四个状态出口同其他系统；状态 = 「上次 GO 执行的页（按槽位）」，读档 / Undo 时瞬间套用 |
| `Puzzles/CueGo.cs` | 拉杆，`IInteractable`。手里拿着东西时不能拉（一只手，同拿取契约 §2.5） |
| `UI`：监督台图标 | 每个提示槽上方一个世界空间小图标（生效 / 被覆盖 / 卡住）；灰盒用 Unlit 方块 + 符号 |

日志：`[Playtest] cue level= event=go slots=moon,door,- result=ok|rejected reason=Requires:<code>|Crush:<id>|Busy`、`event=done seconds=`。

## 2. 换景门 `SocketKind.Stage`

- 门的 `kind` 新增 `"Stage"`。框色**黄铜色**（不是红色，也不是 Navy）。
- CONNECT 不能选它当源或目标（准星对着它时提示「换景门，由提示本控制」）；`RoomGraph.Connect` 对它返回新的拒绝原因 `StageOnly`。
- 只有 `RoomGraph.SetStageLink(a, b)` / `ClearStageLink(a)` 能改它，两端都必须是 Stage 门。替换语义同 CONNECT：两端的旧连接断开，旧伙伴变密封。
- 关卡 `connections` 可以写 Stage 门之间的初始连接（= 缺省状态）。
- 扫描器里标「换景」。区域规则同红门（同区才能相连）。
- 供电（`powers`）照常：没电的 Stage 门即使相连也是密封的。画中门 = 一扇 Stage 门 + 月亮传感器给它供电。

## 3. 追光 + 色片

### 3.1 规则

1. 追光是原地机关：交互键在若干**瞄准位**之间依次切换（只能转，不能拿）。手里拿着东西时不能转。
2. 追光上有一个**色片插口**（只收 `gel` 的插槽）。插口空 = 白光；插着色片 = 色片的颜色。
3. 光束从灯头沿瞄准方向出发，走第 3 章的光路（`LightBeamSolver.Trace`：能穿已连接的门，最多 4 跳，墙挡光）。
4. 传感器加 `color`：空 = 任何光都行（旧行为）；`amber` / `moonblue` = 只认这种颜色。颜色不对时传感器上的形状闪一下（失败反馈），不通电。
5. 色片颜色：`amber`（琥珀，日芒形状）、`moonblue`（月蓝，明显偏青，月牙形状）。**不用红色**。

### 3.2 数据（房间级）

```json
"followSpots": [
  { "id": "Spot_Gallery", "position": { "x": 0, "y": 2.4, "z": -3 },
    "aims": [ { "id": "rest", "yaw": 0, "pitch": -30 }, { "id": "badge", "yaw": 12, "pitch": -8 } ],
    "initialAim": 0, "gelSlot": "GelPort_Gallery" }
]
```
传感器沿用 `fixtures` 里的 `Sensor`，新增可选键 `color`。

### 3.3 运行时

- `Puzzles/FollowSpot.cs`（灯头随瞄准位转，`IInteractable`）+ `FollowSpotSystem`：每次瞄准位、色片、房间姿态、连接变化时重算光路；结果并入 `LightBeamSystem` 的传感器采样（同一套去抖），颜色不对的命中不算。
- 状态：瞄准位存档、Reset、Undo、幕表都要管（四个出口）。
- 求解器：瞄准位是离散状态；颜色由插口里的色片决定。

## 4. 包厢栏板的注视开口

- 房间级 `gazeOpenings: [{ wall, offset, elevation, width, height }]`：墙上的开敞面（没有玻璃），注视发现把穿过它当作「穿过窗玻璃」。
- 只对写明的开口生效，不整章放开（`SocketGazeDiscovery` 的 `IsClear` 加一种「开口」命中）。

## 5. 幕表扩展（P2b 前实现）

幕表（`Ch6_Phase2_Systems_Contract.md` §1）新增两个可选键：
- `items: [{ id, slot }]`：这一幕开局时道具在哪个插槽（没写的道具在关卡 JSON 的初始插槽）。
- `cue: { slots: { <插槽 id>: <道具 id> }, applied: [code…] }`：提示槽里插着什么、舞台处于哪组页的状态。

换幕时手里的道具放到它在本幕表里的插槽（没写就回初始插槽）。

## 6. 求解器（P2b 前实现）

- `Tools/LevelSolver/ch7_model.py`：状态 = 玩家房间 + 每件道具的位置（手里 / 插槽）+ 锁 + 提示本已执行的页 + 每台追光的瞄准位。动作：`item-take`、`item-place`、`cue-go`、`spot-aim`，加上已有的走、CONNECT、ROTATE。
- `check_ch7.py`：镜像拿取契约 §3 和本契约 §1.2 / §2 / §3.2 的校验，报错文本与 C# 相同。
- 每关检查：主解、`--forbid item` / `--forbid cue` 无解、错误插槽、干扰页。

## 7. 测试

- EditMode：`CueRulesTests`（声明式解析、覆盖、前置条件、空页）、`Ch7StageValidationTests`（每条校验一正一反）、`StageSocketGraphTests`（`StageOnly`、`SetStageLink` 替换语义、Snapshot）。
- PlayMode：切片 `Sandbox_Opera_Slice_01` 的主解（按键）、拔页复原、GO 被拒（前置条件 / 有人站在门洞）、Busy 时拉 GO、颜色不对的光、Undo / Reset / 读档、机器人主解。

## 8. 实现修订（lead，2026-12-07，分支 `c7-carry`）

| 条目 | v0.1 | 实际做法 | 理由 |
|---|---|---|---|
| 提示本状态 | 存「上次 GO 执行的页」 | `CueSystem` 不存状态。舞台本身就在房间图（Stage 连接、门洞启用）和升降台里，Reset / Undo / 存档都通过它们恢复；监督台指示灯按当前插着的页实时显示 | 少一份要同步的状态 |
| 门洞启用的恢复 | — | 房间图快照新增「禁用的门」（`Snapshot.Disabled`，存档里 `graph.hasEnabled` + `graph.disabled`）。旧存档没有这两项 = 不动启用状态，行为同前；幕开局快照也不动它 | cue 的 `enable` / `disable` 要能被 Undo 和 Reset 还原 |
| GO 的夹人预检 | GO 前预检 | 没有单独预检：升降台自带防夹（被挡就原地等，挡的东西走开后继续）；GO 期间 Busy | 升降台底座已有这条规则 |
| 拒绝原因 | Requires / Crush / Busy | `Busy`（舞台还在动）、`Requires`（有页的前置条件不满足）、`NoChange`（舞台已经是这样）。HUD 各有一句提示 | — |
| 门膜重新采集 | GO 后重采 | 灰盒没有门膜透视，暂不做；美术阶段接 `MembraneThroughView` 时补 | — |
| §4 注视开口 | `gazeOpenings` | **不做**。包厢前沿用窗：玻璃 = 栏板上方的隐形挡板（防止掉进吊杆区），注视发现和光束本来就能穿过玻璃 | 少一个新机制；美术可以把玻璃做成看不见 |
| 追光 | `FollowSpotSystem` | `FollowSpot` 组件自己注册成 `LightBeamSystem` 的光源（`IBeamSource`），关卡没有太阳时生成器补一个 `LightBeamSystem`。颜色不对的命中记在 `LightBeamSystem.WrongColour`（给表现层闪烁用） | 复用第 3 章光路和传感器去抖 |
| 追光状态 | 四个出口 | Reset / 区域重置 / Undo / 存档（`WorldSnapshot.spots`）都接上；幕开局回初始瞄准位 | — |
| 换景门框色 | 黄铜 | 灰盒里在生成器把 `DoorFrame_<id>_*` 换成黄铜材质；其他风格（Art_v2 等）暂沿用 Navy，第 7 章风格定下来时再做 | — |
| 幕表扩展（§5）（2026-12-08） | `items` + `cue: { slots, applied }` | 幕表新增四项：`items: [{ id, slot }]`（必须写插槽；插槽要收这件；和没写的道具的关卡插槽合起来，一个插槽开局只能有一件）、`platforms: [{ id, stop }]`（`stop` = `stops` 下标；被 `drivenBy` / 雪斗 / 浮台驱动的升降台不能写）、`spots: [{ id, aim }]`（`aim` = 瞄准位 id）、`sockets[].revealed`（可空布尔；只能写 `concealed` 且不由变形画显形的门）。**不做 `cue` 项**：提示本本来不存状态，提示槽里插什么用 `items` 写，舞台状态用 `platforms` / `revealed` / 已有的 `connections` / `sockets.enabled` 写。语义同其他幕表项：套用幕开局时先改「初始值」（`CarrySystem.ApplyAct`、`MovingPlatform.SetActInitialStop`、`FollowSpot.SetActInitialAim`，`null` = 关卡值），再照常 `ResetAll`；所以幕内整关重置 / 区域重置 / 撤销 / 读档都回到这一幕的开局，手里的道具换幕时放进它这一幕的插槽（没写 = 关卡插槽）。`CueSystem` 的缺省舞台（空提示本 GO 回到的状态）也换成这一幕的开局（`CueSystem.ApplyAct`）。没写 `revealed` 时幕开局快照与以前完全相同；写了的门开局被藏起时同时清掉「已发现」。报错带关卡 id 和幕 id（未知键 / 重复键 `Level '<id>': act '<act>' item / platform / spot '<id>' …`）。沙盒 `Sandbox_Opera_Acts_01`，测试 `Ch7ActsTests`（EditMode）、`SandboxOperaActsPlayTests` | 提示本 = 插槽里的道具 + 舞台，两样都已有幕表项，`cue` 项会是重复的状态 |
| 求解器（§6）（2026-12-08 做完） | P2b 前 | `Tools/LevelSolver/ch7_model.py` 接进 `solve.Level`（同 ch6）：状态加每件道具的位置（手里 / 插槽，锁由「锁槽且有道具」推出）、每台追光的瞄准位、升降台停靠位、禁用的门、被藏的门、当前幕。动作 `item-take` / `item-place` / `item-swap`、`spot-aim`（依次转，手里有东西不能转）、`cue-go`（`CueRules.Resolve` 的 Python 版：原子、Requires / NoChange / Empty 不出边，显形的门同时被发现）、原有的走 / ROTATE / CONNECT（CONNECT 跳过禁用和被藏的门，被藏的门不能穿）；从下一幕的 `startVia` 进门 = 套用该幕开局（道具 / 停靠位 / 瞄准位 / 显形 / 连接 / 启用 / 电钉）。插槽有道具 = 供电源；追光光束用第 3 章光路（`beam_model.trace`）实算，挡光的有插槽盒、插槽里的道具、追光本体、GO 拉杆、升降台，颜色规则同 `LightBeamSystem`（与 PlayMode `SpotAims_EachLandsOnItsMark` 的四个落点核对）。交互范围按房间抽象：盒子离本房间地面 ≤ 4.1 m（眼高 + 交互距离）。CLI：`--forbid item[:ID]` / `cue[:CODE]` / `go` / `spot[:ID[:AIM]]`、`--act ID`（从某幕开局解）。`check_ch7.py` 镜像拿取 §3、本契约 §1.2 / §2 / §3.2 / §5 的校验和 LevelJsonKeys（报错文本相同），接进 `check_level_json.py`；`check_ch5` 的「被藏的门要有变形画」随 C# 加了「或被 cue 显形」。测试 `tests/test_ch7_solver.py`、`tests/test_ch7_check.py`；`test_impact.py --solver` 对 `Sandbox_Opera_*` / `Level_C7*` 选 `test_ch7_*`。沙盒结论：Carry 3 步；Slice 17 步（28 条最短解），禁掉月蓝色片 / 「月」页 / 「门」页 / `cue:moon` / 月亮瞄准位任一都无解，琥珀色片不必要；Acts 1 步（进 B_01 换到第二幕） | 按计划 |
| 门牌 | — | 门新增可选 `label`（门牌、扫描器、HUD 用它代替自动的「房间-序号」，可以故意重名）；切片同时开 `hideFixedDoorLinks` | 自动门牌会写出 `LCORR → LCORRX`，说破「第二圈」（切片 debug，2026-12-08） |
| 空提示本（第一批，切片试玩 2026-12-08） | — | 所有提示槽都空、舞台也已是缺省状态时 GO 被拒，原因 `Empty`，toast「提示本是空的：先插一页」。提示槽都空但舞台不是缺省状态时 GO 照常执行（拔光页再 GO = 复原，§1.1.2） | 原来的「舞台已经是这样了」让人以为 GO 坏了 |
| `NoChange` 文案（第一批） | 「舞台已经是这样了」 | 「插着的页没有带来新变化」 | 不误导 |
| 前置条件 `revealed`（第一批） | `powered` / `active` | 新增 `{ "revealed": <socketId>, "nameKey" }`：门已显形。判定看本次 GO 里排在前面的页已声明的状态（含缺省），被 cue 管的门总有这一项；不被 cue 管的门看当前实际状态。`CueRules.Resolve` 的回调改为 `(require, 到目前为止的 CueStage)`；`CueResolution.BlockedRequire` 给出第一条不满足的条件。被拒 toast「GO 被拒：<名字>还没出现」。校验：socket 必须是 `concealed` 门。切片的「门」页 = `revealed` + `powered` | 单插「门」页不会白白连上一扇看不见的门 |
| 提示槽外观（第一批） | — | 提示槽有编号（平放在槽面的 TextMesh，插页后被盖住）和一页纸的轮廓（Unlit 细条）；切片用 `c7.slot.cue1` / `cue2` 显示「提示槽 1 / 2」 | 看得见、分得清 |
| 被 cue 显形的门的暗示（第一批） | — | 墙面上画门的轮廓（暗色 Unlit 细条，凸出墙面几毫米）+ 从给它供电的同墙传感器到轮廓顶部的细线（`CueDoorHint`，只有渲染器）。通电变亮（暖象牙色，不用红），显形后轮廓隐藏、线保留 | 北墙原来什么都不提示 |
| 追光瞄准位（第二批，切片试玩 2026-12-08） | 切片 2 档（rest / moon） | `Spot_13` 4 档，按 JSON 顺序 `rest`（搁板上的页）→ `badge`（舞台南墙台口徽章 `Sensor_Badge`，`color: "amber"`，`powers: []`）→ `floor`（舞台地板中央，不触发）→ `moon`。每档的 yaw / pitch 按灯头到目标的直线算，穿过包厢窗和舞台窗（`SpotAims_EachLandsOnItsMark` 用 `LightBeamSystem.Traces` 核对落点）。传感器 `powers` 本来允许为空，校验不改；徽章在切片里只亮不供电，给 M13 埋伏笔 | 转追光要选，不是按一下就对；月亮排最后，玩家先看到光落在别处 |
| 色片插口贴灯（第二批） | 插口在搁板上 | `GelPort_13` 在灯身后下方（插口放置点 1.45 m、交互盒顶 1.75 m，灯身盒底 1.95 m，站着略低于眼高），灰盒加只有渲染器的黄铜托架 `FollowSpot_<id>_PortArm / _PortArmTop / _PortRim_*` 和吊杆 `_Hanger`。新校验：追光的灯身盒不得与本房间任何插槽交互盒重叠（`follow spot '<id>': its body overlaps item slot '<slot>'`） | 「色片插进灯里」一眼看得出；两个交互盒分开，准星不会选错 |
| 色片架进包厢（第二批） | 色片架在侧台 `WINGR` | 色片架 `GelRack_1/2`（月蓝、琥珀）移到 13 号包厢北墙 `RACK13` 上；包厢放大到 3.6×3.7×3.6（西墙仍在 x = 7.5，窗、灯的世界位置不变）。主解只从包厢下到舞台一趟：色片 → 插灯 → 转到月亮 → 拿「月」页 → 隔窗发现红门 → CONNECT → 侧台插 1、2 槽 → GO → 画中门 | 去掉一次往返；包厢里站一个点就够得着色片架、插口和追光 |
| 门膜透视 + 换景时重采（切片修复，用户 2026-12-08 第 1 条） | GO 后重采；灰盒暂不做 | 切片列入 `Data/Styles/GreyboxThroughView.json`：灰盒里所有已连接的门膜都用 `MembraneThroughView`（PartnerDoor，Peach 薄纱、5 m 内渐清，同不可能空间沙盒），不新增按门开关。`MembraneThroughView` 新增：房间里有 `MovingPlatform` 在动时，每帧把采集该房间的立方体标脏，停下时再标一次（`PlatformStaleMarks` 计数，供测试），所以门膜里能看到吊杆景片一路降下来（一帧一个面，约每 6 帧换一次整张）；没有升降台的房间行为不变。画中门 = 已连接的 Stage 门，GO 一接上就显示前厅；换景（月景落下、门显形）改变了舞台上的门膜材质 → 旧逻辑本来就会把采集舞台的立方体重采 | 拉 GO 时看不到换景、回台上门还像墙 |
| GO 拉杆移位（切片修复） | `WINGR` 局部 (-1.2, 0, -2.8)、yaw 0（在西侧桌边，背对舞台门） | 局部 (2.2, 0, -1.9)、yaw 225：立在侧台通舞台的门 `Socket_WR_E` 南侧 0.8 m，站在拉杆西南 (1.3, -2.7) 看拉杆时门就在正前方（夹角 < 30°，有测试），GO 时透过门膜看见月景景片落下。只动了拉杆的位置和朝向；插槽、提示页、cue、连接都没动（求解器按房间抽象交互，`WINGR` 里没有光路，结论不变） | 拉 GO 的位置要看得到换景 |
| 前厅可辨认（切片修复） | — | 灰盒 ch7 关卡（有 cue 或追光）的 `Room_FOYER` 加只有渲染器 / 灯光的陈设（`Editor/C7GreyboxDressing.cs`）：1.25 m 象牙 / 深蓝棋盘地砖、从南门（舞台来的门）到北墙的红色走道、一盏低挂的黄铜吊灯（8 个暖色灯泡，环高 2.5 m，自带点光）、北墙两盏壁灯。从舞台离画中门 4–6 m 透过门膜能看到地砖、走道、壁灯和吊灯。cue 移动的薄景片（`Fly_Moon*`）朝舞台的一面画夜空（深蓝 + 浅蓝山丘 + 星点，是景片的子物体，随它移动）。不写「门已开启」类文字（门牌照旧） | 门后要像前厅 |
| 月亮目标与落点（切片修复，用户 2026-12-08 第 2 条） | 方形传感器、0.38 m 落点、颜色不对时方块闪深蓝 | 要月蓝的传感器画成 2 m 宽的月牙（`SensorEmblem`，传感器中心在月牙厚处中间；方块渲染器隐藏，碰撞 / 判定不变）。三态：**Idle**（没有对的光在上面，包括照歪了）= 深色月牙 + 月蓝描边，从包厢和舞台都看得清；**Wrong**（光在月亮上但色片不对）= 整个月牙在 Idle 和月蓝之间 3 Hz 硬闪，琥珀色的落点光斑叠在月牙里；**Lit** = 月蓝整片发亮 + 白描边。追光的落点改成 1 m 的光斑、色片颜色、alpha 0.9（`LightBeamSystem.SpotPoolSize` / `PoolColour`；太阳光的落点不变），照歪时光斑落在别处（地面 / 南墙徽章），月牙保持 Idle。不加色片、不加瞄准位、不加文字 | 照错时分得出是颜色不对还是照歪了 |
| 禁用即封门 + 太阳光不点亮有色传感器（求解器复核，用户 2026-12-08 同意） | `disable` 只拦 CONNECT，连着且有电的禁用门照样能穿；太阳光照到有 `color` 的传感器也算亮 | `RoomGraph.IsTraversable` 要求两端都启用（`SetEnabled` 的注释一直这么写；EditMode `Ch5GraphTests.IsOpen_AlsoNeedsEnabledAndPoweredEnds` 改断言）。`LightBeamSystem` 把太阳光当白光走同一条颜色规则：有色传感器被太阳照到算颜色不对。求解器 `solve.py` / `ch7_model.py` 同步 | 终幕「拔掉哪张页」不能留后门；正式关卡有天窗时颜色规则不失效 |
| P2b 序曲灰盒（2026-12-08） | — | `Level_C7_Opera` 第 0 幕（概念 §4.0.1）。求解器两条新规则，只影响第 7 章：①**被挡住的插槽**：某个升降台在当前停靠位离插槽交互盒 ≤ 0.15 m（每个轴）时插槽够不着（`Ch7Model.covered`；运行时靠交互射线被升降台碰撞体挡住，关卡要用 Block 把插槽其余几面围住）。只有关卡里真有升降台经过插槽附近时才启用（`covering`）。②**高门槛墙门**：门槛高于 1.0 m 的墙门（前厅大楼梯顶通夹层的门，门槛 3.2 m）可以离开，条件同第 6 章：一串 Block 顶面、每级高差 ≤ 1.0 m，能从地面一直踩到门洞内沿（`Ch7Model.departable`，复用 `physical_model.supported_departure`）；以前第 7 章一律只认 LowWall。`Editor/C7GreyboxDressing.cs` 的前厅陈设改为「有 cue、追光或道具」的灰盒关卡都做（序曲还没有 cue / 追光）。`Level_C7_Opera` 列入 `GreyboxThroughView.json`。测试 `tests/test_c7_opera.py`、PlayMode `LevelC7OperaPlayTests`，机器人 `LevelC7OperaAutoplay` | 序曲的「开格得票」和大楼梯 |
| P2b 第一幕灰盒（2026-12-09） | — | `Level_C7_Opera` 第一幕（概念 §4.0.2）。①**求解器站上升降台离开高门槛门**：`Ch7Model.departable` 把本房间升降台在当前停靠位的顶面也算作可站的面（最低停靠位的顶面够得着、或当前顶面在已到达高度 + 1.0 m 内，同第 6 章 `reach`），乐池升降台升到门 108 门槛下 1 mm。②**求解器只记红门 / 换景门的「已发现」**（第 7 章）：固定门是否发现不影响任何动作，去掉后状态不再记走过哪些房间（30 间房）。③**注视的精确剪枝**（第 7 章开启，`physical_model.opening_cull`）：视线必须穿过本房间的某扇窗或门洞才可能看到别的房间的门，先按窗 / 门洞矩形筛掉射线，再做盒子测试；门在本房间某面开窗的墙外、且在 40 m 内才算（结果与不剪枝相同，切片核对过；第一幕注视预计算从约 800 s 降到约 100 s）。④**`StuckDetector` 上估**：关卡里有追光时每个传感器都算「可能被照亮」（追光随时能转；只按当前光束会把乐池判为到不了，机器人在楼座追光转动前就弹出困死提示）。⑤寄存格号牌插槽改 `lock`。灰盒：`C7GreyboxDressing` 新增「格门」：由带编号插槽驱动的升降台被当作一排格子中的一格，同房间收同种带编号道具的插槽各得一块同尺寸的只渲染格门和号码，格间竖隔条；动的那扇门自带号码（子物体）；前厅吊灯底边约 4 m、移到入口轴线右侧近北墙 | 第一幕的乐池升降台、包厢绕行和 13 号包厢 |
| P2b 第一幕收尾 + 幕间灰盒（2026-12-09） | — | `Level_C7_Opera` 幕间（概念 §4.0.3）。①**第 7 章开放 `latch`**（用户 2026-12-09 决定 2）：`LevelLayout.IsCh7Level`（有道具 / 插槽、追光、提示本或 Stage 门；= `check_ch7.has_ch7_data`）的关卡可以给供电源写 `latch: true`，不需要 `sun.night`。没有夜晚时：整关重置和幕开局先按当前状态读压板，再释放全部锁存（`PuzzleDirector.ReleaseLatches`，同 `NightDirector.FinishRestart`），之后开局世界里亮着的源重新锁存；撤销点记 `RestorePoint.Latched`；存档写 `WorldSnapshot.latched`（`RecordLatched`），读档在光束重算之后 `RestoreLatches`，旧存档没有这一项就只锁存当前亮着的源。求解器 `Ch7Model` 状态加 `latched`，`settle` 把当前亮着的锁存源加进去，幕开局清空。②**页座 / 页夹**：不上锁、只收指定 `code` 的插槽给门供电（工作门 110、门 406 两端），幕表 `sockets[].powered` 钉住第一幕之后的工作门。③**提示本先建空的**：`cueDesk` 有 3 个提示槽和 GO，没有 `cues`；卷帘（只渲染、静止的升降台）挡住提示槽，GO 被拒（`Empty`）。④**符号标牌**：`ItemMarks` 加节目单 `programme:mss` = ◐★★ 和符号 ★；`C7GreyboxDressing.SymbolSigns` 给含道具符号的灰盒标牌换 UI 字体（`LegacyRuntime` 没有 ◐ ★），字体子集加 U+2605。⑤求解器注视缓存按房间相关的可旋转房间取键（`Level._gaze_poses`，只对第 7 章）。测试：`tests/test_c7_opera.py`（三幕 28 项）、PlayMode `LevelC7OperaPlayTests`（主解跑到幕间终点，加页座、锁存、立方库舱口、暗门四个专项） | 第一幕的必做 P3 和幕间 P5 / P6 |
