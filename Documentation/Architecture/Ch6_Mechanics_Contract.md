# 第 6 章机制契约（P1）：热气融冰、冰面滑箱、双面门（草案 v0.2，2026-11-27，待 lead 审、用户确认后冻结）

依据：`ArtBible/Chapter6_SnowInn_Direction.md` §5（用户确认的主题 + 七项机制）；用户 2026-11-27 决定：第 6 章是**一整关大谜题**（同第 4、5 章：区域 + 存档点，复用 `Ch4_BigLevel_Systems_Design.md`）；**P1 只做 ①⑤② 三项机制**，各做一个沙盒交用户试玩，之后再做其余四项；跨房间操作继续用 CONNECT；P1 只做灰盒，美术之后再说。

格式与严格度沿用 `Ch3_Mechanics_Contract.md`。凡写「待确认」的都是本文作者的提议，**不是用户的决定**。

**v0.2 修订（2026-11-27，lead 回复）**：
- 用户定：**玩家也在冰上滑**（§2.4b，独立工作包 W2p）；P1 双面门**开透视膜**（§3.4，只改生成器接线）。
- lead 定：箱子 / 玩家在滑时 ROTATE **拒绝**（§2.5）；双面门不改 `PlayerMotor`、靠开关膜碰撞体（§3.4）；W3 只做玩家侧，箱子侧拆成 W3b，排在 W2 合并之后、由 W2 的 worker 做（§5）。
- 接受：有双面门的关卡 P1 禁止 `sun`；热气不融冰面。

总原则（同第 3、4、5 章）：
- **全部加法式**：新字段都有缺省值，现有场景指纹逐字节不变（`LevelSceneFingerprint` 前后 diff）。新键只在关卡写了才生效。
- **复用而不另起**：冰封的舱口复用"实体碰撞体挡路"；热气复用 RoomGraph 的连接；双面门 = 同一门洞上两个背靠背的普通 Socket。穿门、出口盒、膜、扫描器、Reset 快照、Undo、存档点全部沿用。
- 纯逻辑（融化计时、滑行落点、双面门侧别判定）放在无 GameObject 的类里，EditMode 可测；运行时组件只做编排与表现。
- 新数据放 partial 文件 `Rooms/LevelLayoutCh6.cs`（同 `LevelLayoutCh5.cs`）；未知键检查扩 `Rooms/LevelJsonKeys.cs`。所有报错消息都要点名所在的**关卡 id + 房间 id / 条目 id**（先定位条目再校验键）。
- 能力开关：三项都是"世界规则"，不是新动词，**不加 `abilities` 字段**（「待确认」）。没有新输入动作。

---

## 1. 热气穿门融冰（①）

### 1.1 规则（玩家视角）
温泉边有**集汽口**，装在某扇门（通常是红门）旁边。这扇门**已连接且连接是通的**（两端都供电，同 `RoomGraph.IsOpen`）时，白汽从对面那扇门里冒出来。对面房间里，被**指定**给那扇门的**冰块**在持续受汽 `meltSeconds`（缺省 **4.0 s**；原 1.5 s，2026-11-30 用户试玩嫌太快，看不到过程）后融化消失，**融化是永久的**（只有 Reset Puzzle / 区域重置 / 读档能让它重新冻上）。热气中途断了（改接、断电），未完成的融化进度清零（「待确认」：清零比"累积"更好读、对求解器也更简单）。冰块是实心碰撞体：挡人、挡箱子、挡光、挡准星（注视发现不透过冰，「待确认」）。冰块消失后上面的人或箱子照常下落。热气只走一跳（从对面门出来就停，不再继续穿门）。玩家走路不受热气影响。

冰块有两种写法，覆盖概念稿里的两个用例：
- **封门冰**（`seal`）：把一扇门 / 舱口的门洞整个填实（厚度与墙 / 板齐平）。"融开地板舱口，露出下层梯道"= 舱口本来就连着楼下，冰挡着；融了人就能走下去。
- **冰块**（`center/size`）：房间里任意轴对齐的冰块，例如"冻住箱子的底座"——箱子坐在冰上，冰化了箱子落进下面的接收槽。

### 1.2 最小沙盒 `Sandbox_SnowInn_Melt_01`
三间房，全部 Greybox、重力 −Y：
- **P 汤屋**（6×4×6）：出生点；西墙红门 `Socket_P_01`，旁边集汽口（`steam: true`）。北墙窗看得见 R。
- **R 客房**（6×4×6）：地板舱口 `Socket_R_02`（Fixed，连到下层 L 的天花板舱口），被封门冰 `Ice_R_1` 填实；东墙红门 `Socket_R_01`，`meltFrom` 只列它。另有一扇 Fixed 门回 P（让玩家能走过去看）。
- **L 下层梯道**（6×4×6）：EXIT 垫。
- 另放一扇诱饵红门 `Socket_R_03`（不在 `meltFrom` 里），证明"指定"而不是"任何门"。
- 主解：CONNECT `P_01↔R_01` → 隔窗看到 R 里冒白汽、冰化 → 走 Fixed 门到 R → 从舱口下到 L。错误路线：连到 `R_03` → 冰不化（有机器人测试）。
- 第二道小题（同一沙盒的第二间房，「待确认」是否放进 P1）：箱子坐在冰块上，冰下是接收槽 + 压板；融冰后箱子落槽供电开门。

### 1.3 数据（关卡 JSON）
```json
// 门上：集汽口（rooms[].doors[]）
{"socketId":"Socket_P_01","wall":"West","offset":0,"kind":"Reconfigurable","steam":true}
// 房间上：冰（rooms[].ice[]）
"ice": [
  {"id":"Ice_R_1","seal":"Socket_R_02","meltFrom":["Socket_R_01"]},
  {"id":"Ice_R_2","center":[1.5,0,0],"size":[1.2,0.6,1.2],"meltFrom":["Socket_R_01"]}
],
// 关卡级（可选）
"meltSeconds": 4.0
```
| 字段 | 缺省 | 说明 |
|---|---|---|
| `doors[].steam` | `false` | 这扇门是集汽口（热气源） |
| `rooms[].ice[].id` | 必填 | 全关唯一 |
| `seal` | 空 | 填实这扇门（必须是本房间的门）；与 `center/size` 二选一 |
| `center` / `size` | — | 房间局部坐标（底面中心约定同 `GoalLayout.center`），轴对齐 |
| `meltFrom` | 必填、非空 | 本房间的门；热气从其中任意一扇冒出即开始融化 |
| `meltSeconds`（关卡级） | 4.0（原 1.5，2026-11-30 改） | 范围 [0.25, 5] |

校验（`LevelLayout.Validate`，消息形如 `Level 'Sandbox_SnowInn_Melt_01' room 'Room_R' ice 'Ice_R_1': …`）：
- `steam` 只能用在 `kind` ∈ {Fixed, Reconfigurable} 的门上（「待确认」：Fold / Cut 不带汽）；`steam` 门不得 `concealed`。
- 冰 id 全关唯一；`seal` 与 `center/size` 恰好其一；`seal` 指向本房间存在的门，且该门不是 `steam` 门、不是 Cut；一扇门最多被一块冰封。
- `center/size` 冰块：完全在房间内部；不与门洞（除非用 `seal`）、窗、天窗、固定装置、箱子的**初始位置**重叠（箱子坐在冰**上面**可以，底面相接 ±1e-3）；尺寸每边 ∈ [0.2, 房间尺寸]。
- `meltFrom` 每项是本房间的门、非 Cut；且全关至少有一扇 `steam` 门**有可能**连到它（Fixed 初始连接，或两者都是同型 Reconfigurable）——否则报"冰永远化不了"。
- 分区关卡：冰属于所在房间的区域；`steam` 门与 `meltFrom` 门若通过 Fixed 跨区，按第 4 章 §0.2"跨区只允许单向输出"处理，计入"供电不成环"的同一张图（「待确认」）。
- 可旋转房间允许放冰（冰随壳转）；室外房间允许（「待确认」）。

### 1.4 运行时（新文件为主）
| 文件 | 新 / 改 | 内容 |
|---|---|---|
| `Rooms/LevelLayoutCh6.cs` | 新 | `IceLayout`、`DoorLayout.steam`（字段加在 `DoorLayout`，见下）、`meltSeconds`、校验 |
| `Rooms/LevelLayout.cs` | 改（小） | `DoorLayout` 加 `public bool steam;`；`RoomLayout` 加 `public List<IceLayout> ice`；`Validate` 调用 Ch6 校验 |
| `Rooms/LevelJsonKeys.cs` | 改（小） | Ch6 键表 |
| `Puzzles/SteamMeltRules.cs` | 新，纯逻辑 | 输入：连接表 + 供电 + steam 门集合 + 冰的 `meltFrom`；输出：每块冰"此刻是否受汽"。`Tick(dt)` 推进进度、返回新融化的冰 id。`Snapshot/Restore`（已融化集合 + 进度） |
| `Puzzles/SteamSystem.cs` | 新，场景对象 `Steam` | 订阅 `RoomGraph.ConnectionsChanged / PoweredChanged`；每帧（`GameClock`）推进；ROTATE 进行中暂停计时（「待确认」）；驱动 `IceBlock` 和蒸汽表现；日志 `[Playtest] steam from=<socket> to=<socket> on=1/0`、`[Playtest] melt ice=<id>` |
| `Puzzles/IceBlock.cs` | 新 | 冰的碰撞体（在房间 `Collision/`）+ 渲染器（`Geometry/Ice_<id>`，外观层契约同名规则）；`Melt()` 播 0.4 s 动画后关碰撞体（减少运动档 = 瞬切）、`Refreeze()` |
| `Editor/LevelGameplayBuilder.cs` | 改 | 生成冰、`Steam` 场景对象（只在关卡有 `ice` 时，所以旧指纹不变） |
| `Puzzles/PuzzleDirector.cs` | 改（共享，**风险**） | Reset 时 `SteamSystem.ResetAll()`；区域重置时只冻回本区的冰 |
| `Puzzles/UndoHistory.cs` / Undo 快照 | 改（共享，**风险**） | 快照带已融化集合；撤到融化之前 = 冰重新冻上 |
| `Puzzles/WorldSnapshot.cs` | 改（共享，**风险**） | `version` 3 → 4，加 `List<string> melted`；旧文件读成空集合 |
| `Puzzles/StuckSolver.cs` | 改（小） | 上估：所有冰视为**已融化**（永不误报） |
| `Puzzles/CheckpointDirector.cs` | 不改 | 进行中的融化不阻止写盘（写的是"已融化集合"，进度丢弃） |

蒸汽表现（灰盒；2026-11-30 重做，原来的竖直白粒子柱被试玩读成阳光）：从对面门洞**下半部 / 门槛**涌出的灰白云团，先水平冲出约 1 m 再向 `-CellGravity` 上升，边飘边胀、翻滚、横向漂移、变淡，不发光；门框边有少量水汽；门口有 3D 嘶声循环。命名 `Steam_<socketId>`；接口 `ISteamPresenter { void SetFlowing(string exitSocketId, bool on); }`，缺省实现由玩法线给（URP Unlit 粒子），美术线之后替换。冰的融化进度（灰盒，`IceBlock`）：由霜白变成湿亮、半透明的蓝，表面裂纹逐条长出，从边缘缩小（底座冰向下塌），底面滴水、顶面冒小股水汽，嘎吱声和滴水越来越密，最后 20 % 轻微颤动；融化瞬间一团蒸汽 + 冰碴 + 碎裂声，0.5 s 塌陷淡出后撤碰撞体（减少运动档：无冰碴 / 颤动，0.2 s）；中途断汽 = 0.8 s 内退回霜白 + 白霜闪一下 + 冻结的噼啪声。Reset / Undo / 读档无声瞬切。

**冰不是电**：考虑过把封门冰实现成"给门供电的源"（复用 `IPowerSource` + `PowerLatch`），放弃原因：① 供电是 OR 合并，压板会绕过冰；② 未供电的膜外观和冰不一样；③ 冰块用例（底座）根本不是门。实体碰撞体一套就覆盖两种用例，且 RoomGraph / 穿门零改动。

### 1.5 与其他机制
| 情况 | 规则 |
|---|---|
| ROTATE | 冰随壳转；集汽门 / `meltFrom` 门在可旋转房里照常（连接不随旋转改变）。旋转中计时暂停，提交后继续。冰在旋转房里化掉时玩家在 Stasis，无影响 |
| CONNECT 改接 | 改接 = 热气立刻改道；正在融化的冰进度清零 |
| 供电 | 连接两端任一断电 = 热气停（同 `IsOpen`） |
| FOLD / CUT | P1 不交互（steam 不能放在折痕 / 剪口上；冰可以封 Fold 板吗：不行，`seal` 只封 Fixed / Reconfigurable 门，「待确认」） |
| 箱子 | 箱子坐冰上，冰化后下落（`MovableBody` 每步重探地面，已有行为）；冰块不能被推 |
| 光束 | 冰挡光（它是实心碰撞体，`PhysicsBeamWorld` 零改动）；融冰可能打通光路——这是合法的组合 |
| Reset 正在融化 | 进度清零、冰回满、动画中止；`PuzzleDirector` 已在淡黑期间做 Reset，玩家看不到跳变 |
| 玩家站在封门冰上 | 冰化后掉进舱口，舱口是已连接的 → 走现有地面舱口穿门流程 |

### 1.6 求解器（`Tools/LevelSolver/ch6_model.py`，新）
状态加一个"已融化冰"位集（单调）。动作不新增：每次 CONNECT（或开局的 Fixed 连接）之后，若某个 steam 门与某块冰的 `meltFrom` 门连通且两端供电，就把冰置为已融化（假设玩家能等 `meltSeconds`）。封门冰 = 这扇门在 `physical_model` / 可走图里视为墙，直到融化；底座冰 = 箱子坐在它上面的离散格，融化后箱子下落到下面的格（沿用 `ch2_model.py` 的箱子下落）。`check_level_json.py` 加 §1.3 的校验镜像。

### 1.7 测试
- EditMode：`SteamMeltRules`（持续受汽 `meltSeconds` 才化、中途断开清零、改接改道、只认 `meltFrom`、Snapshot/Restore、单调性）；每条校验一正一反（消息含关卡 id + 房间 id + 冰 id）；旧关卡 JSON 全部仍能解析、指纹不变。
- PlayMode 机器人 `SandboxSnowInnMeltPlayTests`（带 `[PrebuildSetup(typeof(GeneratedScenesSetup))]`）：主解；诱饵门不化；融化中改接 → 不化；融化中 Reset → 冰回满、进度 0；Undo 回到融化前；站在封门冰上融化后穿舱口；箱子底座冰（若 P1 含）。
- 自动通关：`Puzzles/SandboxSnowInnAutoplays.cs`（基类 `AutoplayRunner` / `NavAutoplay`），构建内 `-autoplay -level Sandbox_SnowInn_Melt_01`（Development 构建；Release 不含 `Sandbox_*`）。

---

## 2. 冰面滑箱（②）

### 2.1 规则（玩家视角）
地面上画出**冰面**区域（视觉上是浅蓝冰槽，碰撞与原地面一致，平齐）。玩家照常沿房间轴向推箱子；箱子只要**脚下的支撑面里还有冰**，玩家松手 / 停下后它就沿推的方向以**恒定速度**（`slideSpeed`，缺省 3 m/s，「待确认」；推速是 2 m/s）继续滑，直到：
1. 撞上障碍（墙、固定装置、另一个箱子、**玩家**、实心的膜）→ 立即停（不反弹，不推动另一个箱子，「待确认」）；
2. 整个箱底都离开冰面（落到木地板上）→ 立即停，所以停点 = 冰面边缘再往前一个箱子边长（确定，好读也好算）；
3. 滑进已连接、允许箱子通过的门 → 穿门（沿用第 2 章箱子穿门），出来后速度按门的刚性映射转向，**出口那边脚下有冰就继续滑**，否则出门即停；
4. 滑出平台边缘（脚下没有支撑）→ 下落，**空中保留水平速度**，落地若在冰上继续滑，否则停（「待确认」）。

**玩家也会滑**（用户定）：在冰上起步慢、松手后要滑一段才停、转向要"绕弯"，但永远能控制（冰上仍有加速度，不会困在冰上）。模型见 §2.4b。玩家站定不动时不会自己滑，所以仍可以站在冰槽里当"止挡"。

### 2.2 最小沙盒 `Sandbox_SnowInn_Ice_01`
- **A 回廊**（8×4×6）：出生点；木地板上一只箱子，前方一条东西向冰槽（两侧 0.6 m 高 Block 当槽壁），槽东端是红门 `Socket_A_01`，北墙窗能看到 B、C。
- **B 储藏**（6×4×6）：西墙红门 `Socket_B_01`，门内接一段冰面，冰面尽头是压板托盘（压板开 C 的门）。
- **C 浴室**（6×4×6）：西墙红门 `Socket_C_01`，门内是木地板（箱子出门即停，什么都不发生）——证明"先接好去向再推"。
- 主解：CONNECT `A_01↔B_01` → 推箱上冰 → 箱子滑过门、在 B 继续滑到压板 → 门开 → 走到 EXIT。错误路线：接 C → 箱子停在 C 门口（不困死：C 有门回 A，箱子可再推回，验证 StuckSolver 不误报）。
- 另加一个"玩家挡路"检查点：站在冰槽中间，箱子撞到人即停。
- 玩家滑行检查区（W2p）：A 回廊南侧一块 4×4 m 冰面，冰面边上有 0.3 m 台阶、一扇无缝穿门的 Fixed 门（门两侧都是冰）、一面墙。用来试起步 / 松手滑停距离 / 撞墙 / 上台阶 / 跳跃 / 穿门带速度的手感。用玩家滑行设计的谜题放到 P2（「待确认」）。

### 2.3 数据
```json
// rooms[].iceFloors[]
"iceFloors": [{"id":"IceF_A_1","face":"Floor","center":[0,0,1.5],"size":[6,0,1.2]}],
// 关卡级（可选）
"slideSpeed": 3.0
```
| 字段 | 缺省 | 说明 |
|---|---|---|
| `id` | 必填 | 全关唯一 |
| `face` | `"Floor"` | 贴在哪块板上（`Floor` / `Ceiling` / 四面墙；可旋转房转过来后才可能成为地面，「待确认」P1 只允许 Floor 以外的面出现在可旋转房里） |
| `center` / `size` | 必填 | 面内矩形，房间局部坐标；`size` 在面法向上的分量忽略 |
| `slideSpeed`（关卡级） | 3.0 | 范围 [1, 6] m/s |

校验（消息点名关卡 id + 房间 id + 冰面 id）：矩形完全在该面内表面上；不与该面上的门洞 / 舱口重叠（冰面可以**紧贴**门槛，±1e-3，这正是"滑进门"的布置）；同一面上的冰面互不重叠；非 `Floor` 面只允许出现在可旋转房间里（否则永远不会是地面，报"冰面不会在脚下"）。关卡没有 `objects` 时有 `iceFloors` → 警告不报错（「待确认」）。

### 2.4 运行时
| 文件 | 新 / 改 | 内容 |
|---|---|---|
| `Spatial/IceSlideMath.cs` | 新，纯逻辑 | `bool FootprintTouchesIce(...)`（箱底矩形与冰面矩形相交，在壳局部系算，所以随 ROTATE 自动正确）；`Vector3 SnapAxis(...)`（速度吸附到房间轴向）；`float StopDistance(...)`（给求解器 / 测试的确定落点） |
| `Puzzles/IceSurface.cs` | 新（**P0**，W2 / W2p 共用） | 每块冰面一个组件（挂在壳上，`Geometry/IceFloor_<id>` 渲染器，无碰撞体）+ 静态登记表 `IceSurfaces.IsIceAt(Vector3 point, Vector3 up)` / `FootprintOnIce(...)` |
| `Puzzles/MovableBody.cs` | **改（共享运行时，高风险）** | 新状态 `SlideVelocity`（水平，世界系）。`TryPush` 结束时若脚下有冰 → 设 `SlideVelocity = axis * slideSpeed`；`Simulate` 里：着地且脚下有冰 → 沿速度扫掠（复用 `CastBox` + `ClampToRoom` + `Traversal.TryCross`），撞到 / 脚下无冰 → 清零；离地 → 保留水平分量并与下落合成；落地在非冰 → 清零。`EnterStasis` / `ResetToInitial` / `PlaceSaved` 清零。`Snapshot` 带 `SlideVelocity`。事件 `SlideStarted / SlideStopped` |
| `Puzzles/ObjectTraversal.cs` | **改（共享运行时，风险）** | `ArriveAt` 把 `SlideVelocity` 按 `DoorTraversalSolver` 的刚性映射转到出口系；出口被占被拒时速度清零 |
| `Player/PlayerMotor.cs` | W2 不改（玩家滑行在 W2p，§2.4b） | 推箱仍走 `movable.TryPush`（第 402 行）；箱子在前面滑走后推不到就自然停推 |
| `Puzzles/StuckDetector.cs` | 改（小） | `Busy` 加"有箱子在滑"——滑行中不判困、不写存档点 |
| `Puzzles/CheckpointDirector.cs` | 改（小） | 同上，有箱子在滑不写盘（`WorldSnapshot` 不存速度） |
| `Editor/LevelGameplayBuilder.cs` | 改 | 生成冰面（只在有 `iceFloors` 时） |
| `Rooms/LevelLayoutCh6.cs` / `LevelJsonKeys.cs` | 改 | 数据与校验 |

现有不变量要守住：箱子不上台阶（只跨 ≤ 0.1 m 的唇，`MaxStepOver`）、只沿房间轴向动、`autoSyncTransforms` 关着所以移动后 `Physics.SyncTransforms()`、旋转释放的那一帧不判穿门（`m_NoCrossingFrame`）。滑行复用同一套扫掠，不另写碰撞。

### 2.4b 玩家滑行模型（W2p，**共享运行时，高风险**）

**一句话**：冰只换掉地面上的两个水平加速度参数，别的都不动。现在着地时是 `horizontal = MoveTowards(horizontal, wish·walkSpeed, accel·dt)`，有输入时 `accel = groundAcceleration`(20)，没输入时 `accel = groundDeceleration`(40)（`PlayerMotor.Simulate`）。脚下是冰时换成：

| 参数（加进 `PlayerTuning`，`SO_Player_Default` 缺字段时取代码缺省） | 缺省（「待确认」，试玩调） | 含义 |
|---|---|---|
| `iceAcceleration` | 4 m/s² | 冰上有输入时的加速度，转向和反向刹车也用它。从静止到 4 m/s 约 1 s |
| `iceDeceleration` | 1.5 m/s² | 冰上没输入时的减速度。4 m/s 松手约 2.7 s、5.3 m 停下 |

| 情况 | 规则 |
|---|---|
| 判定"脚下是冰" | `ProbeGround` 的命中点落在某块 `IceSurface` 的矩形内，且该面法向 · 身体 up > 0.7（`IceSurfaces.IsIceAt(point, up)`，纯几何，在壳局部系算，ROTATE 之后自动正确）。地面碰撞体不变，冰面只是登记的矩形 |
| 速度上限 | 有输入时目标仍是 `wish·walkSpeed`，所以冰上**不能**比走路快；带着更高的速度进冰（WALL 出口最高 8 m/s、从高处落下）时，超出部分按 `iceAcceleration` 朝目标收敛（有输入）或按 `iceDeceleration` 衰减（没输入），**不会增加** |
| 空中 | 不变：`AirControl.Step`（只加速不刹车，SYS-20）。冰上起跳 = 带着当前水平速度离地 |
| 跳跃 | 不变：起跳速度、土狼时间、跳跃缓冲都照旧。跳跃顶点 1.1 m 不变 |
| 落地 | 落在冰上保留水平速度、之后按冰参数；落在非冰上照旧（下一步就是 `groundDeceleration`） |
| 上台阶 | 不变（`TryStepUp`，≤ 0.3 m）；台阶顶是冰就继续滑，否则下一步正常减速 |
| 撞墙 | 不变：`CollideAndSlide` 去掉朝墙的分量，沿墙的分量保留，不反弹 |
| 推箱 | 不变：着地 + 碰到箱子 + 沿房间轴向 → `TryPush`。冰上推箱时箱子在前方滑走，玩家按冰参数加速追上 |
| 穿门 | 重力兼容的无缝穿门本来就把速度原样带过去（`seamless=true`）；出口脚下是冰就继续滑。要改重力的穿门照旧（遮罩里一次性设速度） |
| `ClearInput` / 输入卫生 | **继续滑**：`ClearInput` 只清输入、从不碰速度（现有注释如此），所以暂停以外的"不读输入"状态（CONNECT 模式、失焦、穿门淡入）里玩家按 `iceDeceleration` 慢慢停下。暂停时 `timeScale = 0`，不动。理由：保持 `ClearInput` 的语义不变；在冰上"停在半空中"更怪 |
| 输入日志 `drift` 探测 | "无输入仍滑动 0.3 s"在冰上是正常的：脚下是冰时不报（改 `PlayerInputController` 的探测条件），日志改记 `[Playtest] input slide speed=…` 便于试玩统计 |
| 镜头 / 脚步 | 步频按行走距离推进（`PlayerViewMotion.stepLength`）——在冰上没输入地滑行时不推进步频、不发 `Footstep`（看起来是滑，不是原地踏步），改 `PlayerViewMotion` |
| Stasis / Reset / 重生 / 读档 | 不变：都把速度清零 |
| ROTATE | 见 §2.5：玩家在冰上且水平速度 > 0.2 m/s 时拒绝 |

与现有运动不变量的关系（CLAUDE.md「运动不变量」，全部保持）：冰只改着地时水平速度的 `MoveTowards` 步长，所以 ① 地面接触仍只改位移、不产生竖直速度；② 上升中的身体仍不算着地；③ 穿透修正仍只改位置；④ 判定着地的同一步仍贴地；⑤ 空中接触仍只能减速。**新增不变量**（各一个 PlayMode 测试）：
- N1 冰不改竖直速度：冰上走 / 跳 / 落地的竖直速度序列与同几何的木地板逐步相同。
- N2 冰上无输入时水平速度单调不增，每步降幅 = `iceDeceleration·dt`（容差 1e-4），直到 0。
- N3 冰上有输入时速度 ≤ max(进冰速度, walkSpeed)，且收敛到 `wish·walkSpeed`。
- N4 没有 `IceSurface` 的关卡：同一段输入序列下玩家轨迹与改动前**逐帧相同**（录一段固定步长 `NULLSPACE_TEST_FPS=60` 的轨迹作基线）。这条守住全部旧关卡。
- N5 冰上永远可控：从任意 ≤ 8 m/s 的初速度、按住反方向，能在有限时间内停下（`iceAcceleration > 0`；`PlayerTuning` 校验 `iceAcceleration ≥ 0.5`）。
- N6 冰上推箱、穿门带速度、上台阶各一条。

文件（W2p 独占）：`Player/PlayerMotor.cs`（着地分支选参数，约 10 行）、`Player/PlayerTuning.cs`（两个字段）、`Player/PlayerViewMotion.cs`（滑行不计步）、`Player/PlayerInputController.cs`（drift 探测）、`Rooms/RoomRotationTransaction.cs` + `RoomRotationController.cs`（§2.5 的两个拒绝原因）、测试 `Tests/PlayMode/PlayerIceMotionTests.cs`。`IceSurfaces.IsIceAt` 在 P0 里冻结签名（§5）。`GameSettings.Default*` 不涉及（冰参数不进设置界面）。

### 2.5 与其他机制、边界情况
| 情况 | 规则 |
|---|---|
| ROTATE 时有东西在滑（lead 定：拒绝） | `RotationRejection` 加两个值：`BodySliding`（本房间里有箱子 `SlideVelocity ≠ 0`，或有箱子正滑向本房间的门、出门后会进本房间）、`PlayerSliding`（玩家脚下是冰且水平速度 > 0.2 m/s）。在 `RoomRotationTransaction.Begin` 的 §1.5 顺序里放在"安全带"之后、"目标姿态"之前；按 Q 进预览时也先检查一次（预览会冻结输入，玩家却还在滑）。HUD 文案键（中英，走 `UiText`，加进 `UiStrings.json` 后重建字体子集）：`rotate.reject.sliding` "WAIT FOR THE BOX TO STOP" / "等箱子停下"，`rotate.reject.sliding.more` "…: a box is still sliding on the ice. Rotate once it stops" / "等箱子停下：冰上还有箱子在滑，停下后再旋转"；`rotate.reject.playerSliding` "STOP SLIDING FIRST" / "先站稳"，`rotate.reject.playerSliding.more` "…: you are sliding on the ice. Stand still, then rotate" / "先站稳：你还在冰上滑，停下后再旋转"。日志 `rotate … rejected reason=BodySliding|PlayerSliding`。拒绝时闪的是安全带（同现有） |
| 旋转后 | 冰面随壳转；只有当前法向 ≈ −重力的冰面才算"脚下有冰" |
| 滑行中改接目标门 | 箱子到达门平面那一刻按**当时**的图判定：连着 → 去新目的地；断开 → 膜实心 → 停在门前（`ClampToRoom` 已有） |
| 滑行中 Reset / 区域重置 | `ResetToInitial` 清速度；Undo 恢复快照里的速度（撤回到"刚推出去"会接着滑，「待确认」：或者 Undo 一律清速度更稳） |
| 压板 | 箱子滑过压板会瞬时压下 → 门可能闪一下。P1 接受（规则仍是"压板读当前压着的东西"），试玩看是否要给压板加 0.2 s 去抖（「待确认」） |
| 两只箱子 | 滑行的箱子撞到静止箱子 → 停，不传递动量 |
| 玩家 | 箱子 `CastBox` 的 mask 是 `~0`，本来就会撞到玩家胶囊 → 停；箱子**不推人** |
| 箱子穿门后进入可旋转房 | 照常；落地在冰上继续滑 |
| 光束 | 滑行的箱子挡光，光束每物理步重算（已有），供电随之变化 |
| CUT / FOLD | 剪口、折痕门洞对箱子开放时与普通门一样可滑过（剪口不传送，速度不变） |

### 2.6 求解器
`ch6_model.py` 扩展 `ch2_model.py` 的箱子离散位置：推一次 = 箱子沿轴移动到"推到的位置"，若停点在冰上则继续按 §2.1 计算确定的终点（含穿门映射、出口有冰继续）。玩家当止挡的位置作为额外动作（「待确认」：P1 求解器可以不建模"人当止挡"，人工复核）。**玩家滑行不进求解器**：玩家在冰上永远可控（N5），可达性与木地板相同；等 P2 有"靠滑行越过缺口"的设计时再建模。

### 2.7 测试
- EditMode：`IceSlideMath`（相交、停点 = 冰缘 + 边长、轴吸附、旋转后的面判定）；校验正反例。
- PlayMode 机器人 `SandboxSnowInnIcePlayTests`：主解；接 C 时停在门口；撞玩家即停；撞箱子即停；滑出平台落地停；滑行中改接；滑行中 Reset；箱子在滑时按 Q → `BodySliding`、停下后能转；
- PlayMode `PlayerIceMotionTests`（W2p）：§2.4b 的 N1–N6；玩家在滑时按 Q → `PlayerSliding`；CONNECT 模式 / 失焦时继续减速滑停；暂停时不动；`InputHygienePlayTests` 不回归（drift 探测在冰上静默）；**回归**：第 2 章箱子关卡全部机器人测试（因为改了 `MovableBody` / `ObjectTraversal`）→ 按 CLAUDE.md 跑全量 `Tools/verify.sh play`。
- 自动通关：`SandboxSnowInnAutoplays` 加一条。

---

## 3. 双面门（⑤）

### 3.1 规则（玩家视角）
院子里立着一扇**独立的门**（不在墙上，四周能绕着走）。它的**正面**和**背面**是两扇各自独立的门：各有自己的连接、门牌、膜。从正面走进去 = 走正面那扇的连接；绕到背面走进去 = 走背面那扇的连接。每一面的膜只从自己那一侧看得见，显示自己的目的地。从别处穿过来、从这扇门出来时，从哪一面连进来就从哪一面走出来（面向该面的外侧）。两面都可以是红门（各自 CONNECT），也可以一面 Fixed 一面红门。CONNECT / 注视 / 交互的准星只认**朝向自己的那一面**。

### 3.2 最小沙盒 `Sandbox_SnowInn_TwoFace_01`
- **Y 雪院**（室外 `type: "Exterior"`，16×16，围墙用 `Yard_*` Block，同第 4 章操场）：出生点；中央一扇双面门 `TF_Y_1`：正面 `Socket_Y_01`（Fixed，连 K），背面 `Socket_Y_02`（Fixed，连 G）。
- **K 客房**（6×4×6，暖）：门 `Socket_K_01`；房里一只箱子和一扇高处的红门 `Socket_K_02`（门槛 2 m，人上不去）。
- **G 二楼回廊**（8×4×4）：门 `Socket_G_01`；一扇红门 `Socket_G_02`；EXIT 在 K 高门的那一侧……（「待确认」：最小沙盒只证明"两面各去各处 + 透视正确 + 绕门换面"，可以不放谜题，只放 EXIT 在 G；第二版再加"从正面送箱、绕到背面"的题）。
- 必验：从正面走 → 到 K；从背面走 → 到 G；从 K 回来出现在正面外侧；从 G 回来出现在背面外侧；绕门一圈不触发穿门；箱子从正面穿过去到 K。

### 3.3 数据
```json
// rooms[].standingDoors[]
"standingDoors": [{
  "id":"TF_Y_1", "center":[0,0,0], "facing":"North",
  "front":{"socketId":"Socket_Y_01","kind":"Fixed"},
  "back": {"socketId":"Socket_Y_02","kind":"Reconfigurable","type":"Standard"}
}]
```
| 字段 | 缺省 | 说明 |
|---|---|---|
| `id` | 必填 | 全关唯一 |
| `center` | 必填 | 房间局部的**门槛中点**（地面上） |
| `facing` | 必填 | `North/South/East/West`：**正面**朝向（站在正面看门的人的那一侧）；正面 Socket 的 forward = −facing，背面 Socket 的 forward = +facing（forward 指"走进去的方向"，同现有约定） |
| `front` / `back` | 必填 | 每面是一个精简的 `DoorLayout`：`socketId`、`kind`（Fixed / Reconfigurable）、`type`、`enabled`、`discovered`、`powered`、`passes`、`maxObjectSize`。尺寸固定 2.2 m（v1.1 Q3） |
| 门板厚度 | 0.2 m（常量） | 两面的膜分别在中心面两侧 ±0.01 m |

校验（消息点名关卡 id + 房间 id + 双面门 id）：
- 所在房间不可旋转、不可缩放、重力 −Y（「待确认」：P1 只做最常见的情况）。
- 门框（2.2 + 框宽）完全在房间内；正反两侧各留 ≥ 1.5 m 净空（不与墙、Block、托盘、其他门、箱子初始位置重叠）——这就是 Issue #43"门洞背后空间"规则的双面版。
- `front.socketId ≠ back.socketId`，两者与全关其他 socketId 不重名；`kind` 不能是 Fold / Cut；不能 `concealed`。
- 一扇双面门的正面**不能连自己的背面**（`RoomGraph` 新拒绝原因 `SameStandingDoor`，初始 `connections` 同样校验，「待确认」：递归在这里没有意义且会让侧别判定退化）。
- **P1：有 `standingDoors` 的关卡不能有 `sun`**（光束遇到双面门要按入射侧选面，放到后面阶段做，见 §3.5），报错写明原因。

### 3.4 运行时
核心难点：现有门在墙上，胶囊中心越过墙中心面之前，身体前半已经伸到墙外 0.35 m（`#43`）；墙外是空的所以没事。双面门的"墙外"就是另一面——如果背面没连接，背面那层实心膜会在正面的穿越完成前挡住胶囊。所以**每个物体只和"自己这一侧"那一面的膜碰撞**：

| 文件 | 新 / 改 | 内容 |
|---|---|---|
| `Spatial/StandingDoorSide.cs` | 新，纯逻辑 | 侧别判定：`Side Update(Side previous, Vector3 center, frame, radius)`——只有当物体中心在门洞矩形**以外**（横向超出 w/2 + r，或高度超出）越过中心面时才换侧；从门洞里越过中心面不换侧（那一刻已经穿门传送走了）。带 0.05 m 迟滞 |
| `Rooms/StandingDoor.cs` | 新 | 每扇双面门一个组件：持有两面的 Socket id、门板碰撞体（两侧门柱 + 门楣，实体，始终开）、两面的膜碰撞体。`DefaultExecutionOrder(-50)`，**在 `PlayerMotor` 之前**：按玩家当前侧别，把"另一面"的膜碰撞体 `enabled` 设为：另一面实心 **且** 玩家这一面也实心时才开（即玩家这一面通的时候，另一面的膜不挡他）。所以**不改 `PlayerMotor`**（「待确认」：这是本契约最需要 lead 审的一处） |
| `Puzzles/MovableBody.cs` / `ObjectTraversal.cs` | 改（共享，**风险**；**W3b**，W2 合并后由 W2 的 worker 做） | 箱子不靠碰撞体开关（玩家和箱子可能在两侧）：`CastBox` 现有的 `IsOpenMembrane(hit.collider)` 跳过规则扩成"按箱子自己的侧别"判断双面门的膜；`ObjectTraversal.Clamp` 对双面门按侧别选面 |
| `Rooms/RoomShell.cs` / 生成器 | 改 | 双面门的两个 Socket 作为普通 `DoorOpening` 加进房间的门列表（放在 `DoorSockets/Socket_*`，原点在门槛中点、forward 按 §3.3）；`DoorFrame` 类别 = LowWall，自动 |
| `Rooms/DoorTraversalController.cs` | 核对、预计不改 | `HasCrossed` 已经要求 `velocity·n > 0` 且从负到正越过平面——两面法向相反，同一次越过只会触发一面。要补测试证明；出口盒在对应面外侧；墙门"出口保持武装"规则同样适用 |
| `Rooms/SocketAim.cs` | 改（小，共享） | `Intersects` 加"射线方向 · 门法向 > 0"（只认朝向自己的那一面）。对墙门行为不变（从房间内看门永远满足），有测试守住 |
| `Rooms/SocketGazeDiscovery.cs` | 改（小，共享） | 同上的朝向过滤；同房间的两面照常"进房即发现" |
| `Rooms/RoomGraph.cs` | 改（小，共享，**风险**） | `CheckConnect` 加 `SameStandingDoor`；`FromLayout` 读 `standingDoors` |
| `Rooms/DoorNameplate.cs` / `DoorLabels.cs` | 核对 | 两面各一块门牌，各自朝外；名字照常 `<房间>-<序号>` |
| `Puzzles/StuckSolver.cs` | 预计不改 | 两面都是本房间的门，按现有"房间内可达"上估即可（门四周能绕） |
| `Editor/LevelGameplayBuilder.cs`、`GreyboxRoom*` | 改 | 生成门框（Navy / Signal Red 按每面的 `kind`，**正反两面的框色可以不同**）、两层单面膜（背面剔除，只从自己一侧可见） |

**透视（用户定：P1 开）**：两层膜各自显示自己连着的房间。现有 `Rendering/MembraneThroughView`（PartnerDoor 模式）按 `room.Doors` 枚举 Socket，再用 `Geometry.Find("Membrane_" + socketId)` 找膜渲染器，所以只要双面门的两个 Socket 进了房间门列表、两层膜按约定命名，它**不用改**就能接上。`SHD_MembraneView` 是 `Cull Back`，两层膜做成背靠背的两个薄盒（各偏到自己一侧 0.01 m），从正面只看得见正面那层，反之亦然。只改生成器接线：

| 文件 | 改动 |
|---|---|
| `Editor/StandingDoorThroughView.cs`（新，`NullSpace.EditorTools`） | `public static void Apply(LevelBuildContext ctx)`：关卡有 `standingDoors` 且风格是 Greybox 时，建 `MembraneThroughView`（`PartnerDoor`，`CubeSize = 512`，「待确认」），把 `ctx.Graph.MembraneOpen` 换成 `ThroughViewSetup.Material("MAT_Greybox_MembraneView", GreyboxLook)`（`Look` 定义在本文件里，Peach/Ivory 膜色，远处薄纱、近处清楚，参数抄第 4 章 School 档）。材质名匹配已有的 `MAT_Greybox_*` 忽略规则，不入库 |
| `Editor/LevelPresentationBuilder.cs` | `GreyboxLevelStyle.Decorate` 在设好 `MembraneOpen`（现第 221 行）之后加一行 `StandingDoorThroughView.Apply(ctx)`。没有双面门的关卡什么都不做 → 指纹不变。这是美术线 A 的文件，只加这一行，合并前告知美术线 |
| 只读、不改 | `Rendering/MembraneThroughView.cs`、`Editor/ThroughViewSetup.cs`（只调用它公开的 `Material` / `Look`）、`Editor/ArtLevelStyle.cs`；**第 5 章美术线文件（`Boullee*`、`Rendering/BoulleeThroughViewRig.cs` 等）一律不碰** |

范围：在有双面门的关卡里，**所有**已连接的膜都会显示透视（同 Art_v2 的做法），不只双面门；这对沙盒是好事（对比得出双面门两面的区别）。要核对的风险：① 采集时临时显示被采房间（`RoomVisibility.ShowForCapture`）只在开了房间剔除的关卡用，沙盒不开；② 室外房间（雪院）做采集位置时立方体贴图的远景是灰盒天空，可接受；③ CONNECT 当帧整张拍的帧时（Art_v2 原生分辨率约 58 ms），沙盒里门少，可接受。

### 3.5 与其他机制、边界情况
| 情况 | 规则 |
|---|---|
| ROTATE | 双面门所在房间不可旋转（校验）；连到旋转房的门照常 |
| CONNECT | 每一面独立可连；替换语义照旧；正面连背面被拒 |
| 改接时玩家站在门板里（中心在 ±0.1 m 内） | 侧别不变；若新状态让玩家这一面变实心，`StandingDoor` 下一帧开回膜碰撞体，穿透修正把人推回本侧（`PlayerMotor` 已有穿透修正，只改位置不改速度） |
| 箱子穿门 | 每面各按自己的 `passes / maxObjectSize`；箱子侧别由 `MovableBody` 自己维护 |
| 光束 | P1 禁止同关有 `sun`（§3.3）。之后的阶段：`PhysicsBeamWorld` 命中双面门时按射线方向选面（与 `SocketAim` 同一条朝向规则） |
| FOLD / CUT | 双面门两面都不能是 Fold / Cut |
| Reset / Undo / 存档 | 两个 Socket 就是两个普通 Socket，`RoomGraph.Snapshot` 自动覆盖；侧别不存（读档 / Reset 后按出生位姿重算） |
| 区域 | 双面门属于所在房间的区域；两面的红门都只能连同区（第 4 章规则自动生效） |

### 3.6 求解器
两面 = 本房间的两个普通 Socket，房间内可达，**`connect_solver.py` / `solve.py` 不需要概念上的改动**；`check_level_json.py` 加 §3.3 校验；`portal_clearance.py` 对双面门检查两侧各自的净空（双面门的"门背后"在本房间里）。

### 3.7 测试
- EditMode：`StandingDoorSide`（从门洞里越过不换侧、从门框外绕过换侧、迟滞）；Socket 位姿（正反 forward、门槛中点）；`SocketAim` 朝向过滤（墙门不回归）；`RoomGraph` `SameStandingDoor`；校验正反例。
- PlayMode 机器人 `SandboxSnowInnTwoFacePlayTests`：§3.2 的六项必验；背面实心时从正面穿过（证明背面膜不挡）；正面实心时撞墙；绕门一圈 10 次零穿门；改接时站在门板里；扫描器两面分别列出。共享改动（`SocketAim`、`RoomGraph`、`MovableBody`）→ 全量 `Tools/verify.sh play`。
- 截图：两面各一张（透视若在 P1 内）。

---

## 4. 三项之间的交互（P1 沙盒不组合，后续整关要用，先定规则）
| 组合 | 规则 |
|---|---|
| ① × ② | 冰面（滑行）和冰块（融化）是两回事：热气**不**融化冰面（「待确认」；否则冰槽会被一次热气永久毁掉，求解变复杂）。底座冰化掉后箱子落到冰面上会继续滑（若有初速度则滑，无初速度不动） |
| ① × ⑤ | 集汽口可以装在双面门的某一面上；热气从对面门出来 |
| ② × ⑤ | 箱子可以滑进双面门的某一面（这就是概念稿"从通往客房的那一面送箱"） |
| 全部 × Reset | 一次恢复：冰回满、箱子回原位且速度 0、连接回初始 |

## 5. 分工与依赖（v0.2：6 个工作包，最多 3 个 worktree 同时跑，互不碰同一文件）

**P0 地基（lead / Opus，一个小提交，先合进 main）**——冻结共享入口，之后各包只改自己的文件块：
- `Rooms/LevelLayoutCh6.cs` 骨架（`IceLayout`、`IceFloorLayout`、`StandingDoorLayout` 数据类 + 空校验钩子）；`LevelLayout.cs` / `LevelJsonKeys.cs` 的挂接点；`DoorLayout.steam` 字段。
- `Puzzles/IceSurface.cs` + `IceSurfaces.IsIceAt / FootprintOnIce`（纯几何，W2 和 W2p 共用）；生成器建冰面渲染器（只视觉）。
- `MovableBody.SlideVelocity` 字段（只读属性 + Snapshot 位置，无行为）；`WorldSnapshot` v4 的 `melted` 字段。
- `RotationRejection.BodySliding / PlayerSliding` 两个枚举值（无检查逻辑）。
- **全部新 UI 文案键**一次加进 `UiStrings.json`（§2.5 的四个、§3.3 的 `SameStandingDoor` 拒绝提示等）并重建字体子集——避免多个包同时改这个 JSON。
- `Editor/LevelGameplayBuilder.cs` 拆出三个空的 partial 方法文件 `LevelGameplayBuilder.Ch6Ice.cs` / `.Ch6IceFloor.cs` / `.Ch6StandingDoor.cs`（「待确认」）。
- `Tools/LevelSolver/check_level_json.py` 的 ch6 入口。

| 包 | 内容 | 独占文件 | 谁 | 依赖 |
|---|---|---|---|---|
| **W1 融冰** | §1 | 新：`Puzzles/SteamMeltRules.cs`、`SteamSystem.cs`、`IceBlock.cs`、`Ch6Ice` partial、沙盒 JSON、测试；改：`LevelLayoutCh6.cs` 冰段、`StuckSolver`（一行上估）、`PuzzleDirector` / Undo 的冰快照 | 纯逻辑 + 校验 + EditMode：**agy（Gemini）或 kimi**；`PuzzleDirector` / Undo 接线 + PlayMode 机器人：Opus subagent | P0 |
| **W3 双面门·玩家侧** | §3 除箱子外 + §3.4 透视接线 | 新：`Spatial/StandingDoorSide.cs`、`Rooms/StandingDoor.cs`、`Editor/StandingDoorThroughView.cs`、`Ch6StandingDoor` partial、沙盒 JSON、测试；改：`SocketAim.cs`、`SocketGazeDiscovery.cs`、`RoomGraph.cs`（`SameStandingDoor`）、`RoomShell` 门列表、`GreyboxRoom*`、`LevelPresentationBuilder.cs`（一行） | **Opus** | P0 |
| **W2 箱子滑** | §2 箱子部分 | 新：`Spatial/IceSlideMath.cs`（落点）、`Ch6IceFloor` partial 的箱子部分、沙盒 JSON（含 §2.2 玩家检查区）、测试；改：`MovableBody.cs`、`ObjectTraversal.cs`、`StuckDetector.cs`、`CheckpointDirector.cs`、`RoomRotationTransaction.cs` 的 `BodySliding` 检查 | **Opus**；`IceSlideMath` + EditMode 可交 kimi | P0 |
| **W2p 玩家滑** | §2.4b | 改：`PlayerMotor.cs`、`PlayerTuning.cs`、`PlayerViewMotion.cs`、`PlayerInputController.cs`、`RoomRotationController.cs`（两个拒绝的 HUD 映射）、`RoomRotationTransaction.cs` 的 `PlayerSliding` 检查；新：`Tests/PlayMode/PlayerIceMotionTests.cs` | **Opus**（全项目风险最高的一包） | P0（用 P0 的 `IceSurface` 在测试里自建冰面，不等 W2） |
| **W3b 双面门·箱子侧** | §3.4 `MovableBody` / `ObjectTraversal` 的侧别跳过 | 改：`MovableBody.cs`、`ObjectTraversal.cs`；测试加"箱子从正面穿过去" | **W2 的同一个 worker** | W2 已合并 + W3 已合并 |
| 求解器 | §1.6 / §2.6 / §3.6 | `Tools/LevelSolver/ch6_model.py`、`check_level_json.py`、`portal_clearance.py` | kimi / agy（有 Python 测试兜底） | P0 |

文件冲突核对：
- `RoomRotationTransaction.cs` 被 W2（`BodySliding`）和 W2p（`PlayerSliding`）都改：两处检查各写成一个独立的私有方法，P0 先放好两个空方法和调用点，各包只填自己那个方法体。
- `MovableBody.cs` / `ObjectTraversal.cs`：W2 → W3b 串行，同一个 worker，不会并发。
- `PlayerMotor.cs` 只有 W2p 碰；W3 明确不碰（靠 `StandingDoor` 在它之前开关膜碰撞体）。
- `UiStrings.json` 只在 P0 改。

并行波次（同时最多 3 个 worktree）：
1. 第一波：W1、W3、W2p（三者文件不相交）。求解器包随时插空。
2. 第二波：W2（W1 合并后开）。
3. 第三波：W3b（W2、W3 都合并后）。

合并顺序：**P0 → W1 → W3 → W2p → W2 → W3b**。理由：W1 风险最低，先给用户试融冰沙盒；W3 第二个给用户试双面门（玩家侧已经够试，箱子穿双面门在 W3b 补）；W2p 和 W2 都是高风险共享运行时，各自合并前 lead 跑全量 `Tools/verify.sh play`，分开合以便定位回归；冰滑沙盒在 W2 合并后交用户试（此时人和箱子都会滑）；W3b 最后。

测试与构建错峰：`Tools/verify.sh` 带锁排队；每包自己跑 `PLAY=SandboxSnowInn<X> Tools/verify.sh smoke` + 本包测试类；W2p 还要跑 `FILTER='NullSpace.Tests.PlayMode.(PlayerMotor|InputHygiene|PlayerIce).*' Tools/verify.sh play-only`；W2p / W2 / W3 / W3b 合并前由 lead 跑全量。

## 6. 验收（lead，每条线）
`Tools/verify.sh play` 全绿（W1 可以只跑 smoke + 本类，若没碰 Undo / PuzzleDirector 以外的共享代码）；现有场景指纹逐字节不变；求解器对三个沙盒各给出一条主解；Development 构建 `-autoplay -level Sandbox_SnowInn_X_01` PASS；截图给用户看灰盒外观；沙盒交用户试玩，反馈写回本文件末尾。

---

## 附录：P2 的四项机制，P1 不要堵死它们

| 机制 | 主要架构风险 / 对 P1 的要求 |
|---|---|
| ③ 水位调拨与倒影 | 水位 = 一个随时间变化的"可走面高度 + 浮台"，要和 `PlayerMotor` 地面吸附、箱子落地、`ExteriorBounds` 共处；倒影发现 = 新的注视发现路径（镜像射线），会改 `SocketGazeDiscovery`——P1 给它加朝向过滤时把射线求交写成可注入"虚拟眼睛"的形式。浮台是移动地面，现有运动器**不支持站在移动平台上**，这是七项里风险最高的一项 |
| ④ 积雪配重 | 雪量 = 一个随热气 / 连接累积的标量，木斗下沉驱动格栅 / 平台：与 ① 的 `SteamSystem` 同一种"随连接流动的东西"——P1 的 `SteamMeltRules` 把"什么在流"抽象成 `IFlowSource`（热气 / 雪）会省事；抬升的平台同样是移动地面（同 ③ 的风险） |
| ⑥ 雪里的脚印 | 录制玩家路径 + 重放到压板：纯表现 + 一个"幽灵"触发压板（`IPowerSource`），风险中等；要定"重放期间幽灵算不算挡箱子 / 挡光"。需要 `PlayerMotor` 只读事件（已有 `Footstep`），不改运动器 |
| ⑦ 暖光障子 | 行灯放灯座 → 障子显示背后轮廓：本质是渲染（剪影投到纸上），玩法只有"可搬运的行灯"（新的可拾取物，现在只有推的箱子，**拾取 / 携带是新系统**）和"灯座 = 发现的另一种途径"（又一条发现路径，同 ③）。P1 的 `SocketGazeDiscovery` 改动保持"发现来源"可扩展 |

## 实施记录（lead）
- 2026-11-28 W2p `5c1296d`（ch6-w2p，待全量 PlayMode 后合并）：门槛那截地板（墙厚内）不算冰，滑过会按地面减速 40 m/s² 急刹 → **W2 生成器 / 关卡作者必须让冰面盖住门槛**（墙厚内那段也登记为冰）；HUD 拒绝映射实际在 `HUDController.RejectionKey`（已加 PlayerSliding / BodySliding）。冰参数 4 / 1.5 待试玩。
- 2026-11-30 融冰可读性（`ch6-melt-tune`）：`meltSeconds` 缺省 1.5 → **4.0 s**（C# / `check_ch6.py` / 沙盒 JSON / 本文 §1.1 §1.3）；灰盒白汽从"竖直光柱"改成门槛处涌出的云团（`GreyboxSteamPresenter`、共享的 `SteamLook` 云团贴图），冰块加湿亮 / 裂纹 / 缩小 / 滴水 / 碎裂 / 回冻表现（`IceBlock`），程序合成声音（`SteamMeltAudio`：嘶声、嘎吱、滴水、碎裂、回冻）。全在表现层，规则 / 求解器语义不变；美术线按 `ISteamPresenter` 换皮时可直接替换。扫描器"送汽中 / 融化中"未做（要动 `UiStrings.json` + 重建字体子集，归 C 线 / 美术线排期）。

## 用户试玩反馈（2026-11-30，Development 构建 `Builds/macOS-dev`，P1 三个沙盒）
- **融冰 `Sandbox_SnowInn_Melt_01`**：整体思路可以，**感官不大好**（具体哪里待用户补充；灰盒下白汽 / 冰块 / 融化表现是候选原因，正式外观在美术线第二阶段）。
- **冰滑 `Sandbox_SnowInn_Ice_01`**：非常好。冰参数（加速 4 / 减速 1.5 m/s²）保持。
- **双面门 `Sandbox_SnowInn_TwoFace_01`**：**透视显示错误**——从正面进到 K 后回看 K_01，膜里显示的是"出口"，再走进去却回到雪院出生点（穿门正确，画面错误）。已开分支 `ch6-twoface-fix` 修。
