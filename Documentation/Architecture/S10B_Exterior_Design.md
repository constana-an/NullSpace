# S10B 外部 + 结尾 + 关卡 06 — 实现契约（lead 冻结，改动需经 lead）

需求：`Documentation/GDD/Levels_v0.2.md` §6（THE OUTSIDE）。本 Sprint 做 SYS-30（外部 Cell）、SYS-33（结尾序列）、SYS-35（跨房间供电的显示）与关卡 06。
- SYS-31 天空：`SHD_Sky` 已存在（S6A），直接用。SYS-32 建筑 / 远景模型属于 S10A 美术，本 Sprint 外部用灰盒。
- 计划表里的 "SYS-34" 在 Levels_v0.2 中没有定义，视为笔误，忽略。
- 门框供电指示灯原属 S7A 美术，但 06 的线索依赖它（"从 V 看到 O_01 的灯是灭的"），本 Sprint 做灰盒版。

## 分工与文件归属
| 谁 | 内容 | 可写文件 |
|---|---|---|
| subagent A（数据 / 生成） | SYS-30 外部 Cell、天花板 / 地面托盘、供电指示灯（SYS-35 显示）、关卡 06 数据、序列 | `Scripts/Rooms/LevelLayout.cs`、`GreyboxRoomSolver.cs`、`GreyboxRoomBuilder.cs`、`RoomShell.cs`、`RoomGraphManager.cs`（只接指示灯）、新 `Scripts/Rooms/PowerIndicator.cs`、`Scripts/Editor/LevelPresentationBuilder.cs`、`Scripts/Editor/Art*.cs`、`Scripts/UI/ScannerView.cs`、`Scripts/Core/LevelSequence.cs`、`Scripts/Core/UiText.cs`、`Data/**` |
| subagent B（结尾） | SYS-33 结尾序列、外部边界回门房、06 的 autoplay | 新 `Scripts/Puzzles/EndingDirector.cs`、新 `Scripts/Puzzles/ExteriorBounds.cs`、新 `Scripts/UI/EndingView.cs`（+ `UI/` 下新 UXML/USS）、`Scripts/Puzzles/PuzzleDirector.cs`、`LevelFlowDirector.cs`、`Scripts/Core/LevelFlow.cs`、`GameProgress.cs`、`Scripts/Puzzles/LevelAutoplays.cs`、新 `Level06Autoplay.cs`、`Scripts/Editor/LevelGameplayBuilder.cs` |
| codex-test | 测试 | `Tests/**` |

## 数据契约（A 实现；B、codex 按此使用）

### 外部房间（SYS-30）
`RoomLayout.type`：`"Room"`（缺省）| `"Exterior"`。`RoomLayout.IsExterior`。
- 外部房间在**世界轴**下描述（与其他房间相同：`position` = 局部原点，局部 y=0 为体积底面；`size` = 体积）。不可旋转、无天花板、无窗。
- `gravity` 必须是轴向。**地面板只生成在 gravity 指向的那一面**（如 gravity (−1,0,0) → 局部 −X 面的板），其余五面不生成墙 / 板。
- 门只能开在法线 ⟂ gravity 的面上（墙门规则 + SYS-24 的 `elevation` / `up`）。每扇门在体积外侧生成一个灰盒**门房**（`GreyboxPart.Gatehouse`，有碰撞，3.2 × 3.2 门面、沿外法线 3 m 深），门框 / 膜照常。
- 校验：外部房间不得 `ceiling` / `rotation` / `windows`；门不得开在 gravity 或 −gravity 那面。
- `RoomShell.IsExterior`。

### 托盘装在天花板 / 地面
`FixtureLayout.face` 增加 `"Ceiling"` | `"Floor"`：此时 `center.x` = 内框中心 x，`center.z` = 内框中心 z（`center.y` 忽略）；框条沿 ±Y 伸入房间 `depth`。框条命名同前（Top/Bottom = +Z/−Z 侧，Left/Right = −X/+X 侧）。

### 结尾触发
`GoalLayout.ending`（bool，缺省 false）。为 true 时 PuzzleDirector 完成后**不显示完成画面**，交给 `EndingDirector`。外部房间允许作 goal 房间。

### 供电指示灯（SYS-35 显示）
- 被任何压力板 `powers` 的 Socket：门框顶部中点一盏灯 `PowerLamp_<socketId>`（在 `DoorSockets` 下，随壳转），挂 `PowerIndicator`。
- 每块压力板旁一块指示牌 `PowerSign_<plateId>`（门的图形 + 一盏同形灯），在托盘所在面上，托盘外侧 0.3 m。
- `PowerIndicator.IsLit` = 被指示的 Socket 当前 `IsPowered`。灯：Unlit，亮 = Peach，灭 = 暗 Navy。
- 扫描器的供电来源已在 S7B 实现；跨房间（Z 的板 → O_01）照常显示 `PLATE Z_01`。

## 关卡 06 `Level_06_Outside`（A）
按 Levels_v0.2 §6.2–6.5，id 与文档表格完全一致：`Room_H` `Room_Z` `Room_V` `Room_O`；`Socket_H_01` `Socket_Z_01..04` `Socket_V_01` `Socket_O_01`；`Tray_Z_01` / `Plate_Z_01`（powers `Socket_O_01`）；`Box_01`。补充 lead 定的外部布局：
- `Room_O`：`type: "Exterior"`，`position (5, −8, 18)`，`size (6, 30, 24)`（世界 x 2..8、y −8..22、z 6..30），`gravity (−1, 0, 0)`。立面 = 世界 x = 2 的平面，朝 +X。
- `Socket_O_01`：北墙（世界 z = 30），`up: "East"`（侧躺，门槛贴立面），`offset: −1.9`，`elevation: 8.9`（开口中心世界 ≈ (3.1, 2.0, 30)），Reconfigurable，`powered: false`。从 V 的北窗可以看到它的室内一侧，从 H 看不到（§6.9 视线约束）。
- Peach 发光方砖小路：从 O_01 门前沿世界 +Y 铺到距上边缘 2 m 处（装饰，无碰撞）。
- 结尾触发：`goal`（`ending: true`），房间 `Room_O`，世界 y 20..22、整个立面宽（x 2..5、z 6..30）。
- Z 的托盘：`face: "Ceiling"`，`center: {x: −2.5, z: 2}`，规格同 04。Z_03 天花板舱口 `up: "South"`。
- `abilities` 全开；hints 按 §6 教学。序列：06 接在 05 之后，是最后一关。

## 结尾序列（SYS-33，B）
`NullSpace.Puzzles.EndingDirector`（场景对象 `EndingDirector`，所有关卡都有，只有 `goal.ending` 的关卡会用到）：
- `State`：`Idle → Detaching → PullingBack → Title → Done`。`Begin()` 由 PuzzleDirector 在 ending 关完成时调用。
- 锁定输入（玩家进入 Stasis），相机脱离玩家：0.5 s 缓动，然后 8 s 沿当前 Up（外部 = +X）后拉约 300 m，同时把横滚转到"世界正立"（世界 +Y 朝屏幕上方），始终看向立面 / 玩家所在点。不用 Cinemachine。
- 风声保留，其他音效淡出（音乐系统尚无，留接口）。
- `Title`：UI Toolkit 显示 `NULL SPACE` + 用时 / 旋转 / 连接数（取 PuzzleDirector 统计），约 4 s 或按确认键 → 回主菜单；进度记为全部通关。
- 舒适档"减少运动"：不做相机运动，淡黑 → 直接切到远景静止镜头 → `Title`。公开 `UsedReducedMotionPath`。
- 公开：`State`、`Progress`（0..1）、`event Action Finished`。

## 外部边界（B）
`NullSpace.Puzzles.ExteriorBounds`（生成器挂在每个外部房间根上）：玩家在该外部房间里时，若离开体积超过 1 m（结尾进行中除外）→ 淡黑后放回最后一次到达该房间时的落点（位姿、重力 = 房间 gravity），速度清零。公开 `RespawnCount`。

## 验收（lead）
`Tools/verify.sh play` 全绿；构建 0 错误；构建内 `-autoplay` 七关 PASS（06 跑到结尾并回到主菜单）；Levels_v0.2 §6.10 全部自动化验收项。

## S10B-B implementation notes（subagent B）

### 场景对象（`LevelGameplayBuilder`，所有关卡）
- `EndingDirector`（根节点，`NullSpace.Puzzles.EndingDirector`），`PuzzleDirector.Ending` 指向它。
- `HUD` 上加 `EndingView`（`NullSpace.UI.EndingView`）：把 `UI/Ending.uxml`（+ `Ending.uss`）实例化到 HUD 文档根下（`ending-root` / `ending-layer` / `ending-title-block` / `ending-title` / `ending-stats` / `ending-keys` / `ending-fade`）。没有 UXML 时用同名元素的代码兜底。
- 外部房间（`RoomLayout.IsExterior`）的根节点上加 `ExteriorBounds`（与 `RoomShell` 同一对象）。
- `GoalZone.IsEnding` = `goal.ending`。

### PuzzleDirector
- 新状态 `PuzzleState.Ending`（枚举末尾）。到达 `IsEnding` 的目标：`Completing`（照常触发 `StateChanged` / `Completed`，LevelFlowDirector 照常记完成）→ 同一帧 `Ending` + `EndingDirector.Begin()`。不淡黑、不进 `Complete`、不显示完成画面；`Ending` 中 `RequestReset` 被忽略，`BlocksInput` = true，`IsEnding` = true。
- 非 ending 目标、或场景里没有 EndingDirector：行为不变。

### EndingDirector API
- `State`（`EndingState`：`Idle → Detaching → PullingBack → Title → Done`；减少运动：`Idle → Detaching（淡黑）→ Title → Done`，跳过 `PullingBack`）、`IsActive`、`Progress`、`UsedReducedMotionPath`、`FadeAlpha`、`StateSeconds`、`PullDistance`、`PullDirection`（Begin 时玩家 Up）、`FocusPoint`（Begin 时脚底）、`EndingCamera`、`CompletionSeconds/Rotations/Connects/StatsText`、`OtherAudioVolume`（音乐接口：1→0）、`WindVolume`、`ContinueKeyLabel`。
- 事件：`StateChanged(EndingState)`、`Finished`（进入 Done 时一次，主菜单加载之前）。
- `Begin()`（返回 false = 已在运行 / 无相机）、`Confirm()`（Title 开始 1 s 后才生效）、`LoadMainMenuWhenDone`（缺省 true；测试可关掉以保留场景）。
- 常量（测试按时间等待用）：`DetachSeconds` 0.5、`PullBackSeconds` 8、`PullBackDistance` 300、`TitleSeconds` 4、`TitleConfirmDelay` 1、`ReducedFadeSeconds` 0.5（淡出；Title 开始后再 0.5 s 淡入）、`ExitFadeSeconds` 0.6（Done → 主菜单）。
  - 普通档：Begin → Title ≈ 8.5 s；Title → Done 4 s（或确认）；Done → `LevelFlow.LoadMainMenu()` 0.6 s。全程约 13.1 s。
  - 减少运动：Begin → Title 0.5 s；之后同上。
- 时间用 `Time.deltaTime`（结尾期间暂停菜单打不开）。
- 相机：Begin 时把玩家相机 `SetParent(null)` 脱离头部（farClip ≥ 2000），由 EndingDirector 的 `LateUpdate`（`DefaultExecutionOrder(200)`）写位姿：距离 = 300·smoothstep(t/8.5)（前 0.5 s 就是"脱离缓动"），看向 = FocusPoint（前 3 s 内从原朝向混合过去），横滚在 1.5–7.5 s 内从玩家朝向转到世界 +Y 朝上。外部（Up = +X）终点：相机在 FocusPoint 上方 +X 300 m，看向 −X，屏幕上方 = 世界 +Y。减少运动直接切到这个终点位姿。
- Begin 时 `PlayerMotor.ClearInput + EnterStasis`。进入 Title 时，若关卡在序列中：`GameProgress.MarkGameCompleted()`（新：`GameProgress.GameCompleted`，并把序列里每关记为 completed）。
- 音频：自己的程序合成风声（0.35，1.5 s 淡入，Done 时淡出）；场景里其他 AudioSource 在 2 s 内按 `OtherAudioVolume` 缩放到 0（每帧重写音量的源会被重新取基准）。
- 确认键：PlayerInputController 动作资产的私有副本里的 `Confirm` / `Jump` / `Interact`；提示文字 `[<Jump 绑定>] continue`。

### ExteriorBounds API
- `Margin` = 1、`FadeSeconds` = 0.25（淡出 + 淡入）。`RespawnCount`、`PlayerInside`、`Respawning`、`FadeAlpha`（EndingView 绘制）、`ArrivalFeet` / `ArrivalRotation` / `ArrivalPitch`、`Room`。
- 到达 = `DoorTraversalController.Traversed` 的目标 Socket 属于本房间（在玩家已放好之后记录），或开局 / Reset 后玩家在体积内。从本房间穿门去别的房间 → `PlayerInside = false`；`PuzzleReset` 清空。
- 判定：`PlayerInside` 且胶囊中心不在 `RoomShell.Contains(pos, 1)` 内，且不在 Stasis、不在结尾、PuzzleDirector 不阻塞、不在穿门 → Stasis + 淡黑 0.25 s → 黑帧里 `PlayerGravity.SetDown(房间 gravity)`、`ExitStasis`、`Teleport(ArrivalFeet, ArrivalRotation)`（速度清零）、恢复俯仰、`RespawnCount++` → 0.25 s 淡入。`DefaultExecutionOrder(55)`。

### Autoplay
- `Level06Autoplay`（`LevelAutoplays` 已注册）：§6.6 主解 + §6.9 视线（H 内 O_01 注视 1 s 不发现、V_01 发现；V 内 O_01 发现且 OFFLINE）→ 到 O 后断言 Up = +X → 走到结尾触发区 → `PuzzleState.Ending` → 等 `EndingState.Done`，断言舒适档分支、Progress = 1、普通档相机拉远 > 285 m → PASS。
- `AutoplaySession`：某关跑完后若 `EndingDirector.IsActive`，等待主菜单场景（MainMenuView）加载代替"完成画面"检查；最后的进度检查额外要求 `GameProgress.GameCompleted`。序列来自 `LevelSequence`，所以 06 加进序列后整套 `-autoplay` 自动覆盖 01→06 + Prototype_01。

## S10B-A implementation notes（subagent A）

**数据（`Scripts/Rooms/LevelLayout.cs`）**
- `RoomLayout.type`（缺省 `"Room"`，`RoomTypes.Room` / `RoomTypes.Exterior`）、`RoomLayout.IsExterior`、`RoomLayout.GravityAxisDirection`。未知 type → FormatException。
- 外部房间校验：不得 `ceiling` / `rotation` / `windows`；只允许墙门（舱口一律拒绝）；门所在面的法线与 gravity 平行（gravity 面或其对面）→ 拒绝。
- `RoomLayout.paths: [{id, from, to, width = 1.2, gap = 0.3}]`（**只限外部房间**，装饰）：房间局部、在 gravity 面的内表面上、沿一根房间轴。生成 `GreyboxPart.PathTile` 方砖 `<id>_00..`（Geometry，无碰撞，Greybox = Unlit Peach `MAT_Greybox_PathTile`，Art = `Exit_Glow`）。06 的小路：`Path_O_01`，12 块，世界 y 1.4..19.1（局部 9.4..27.1），世界 z 28.5，贴立面 x = 2。
- `FixtureLayout.face` 增加 `Ceiling` / `Floor`；`FixtureLayout.IsHorizontalTray`。天花板托盘要求房间有 `ceiling`。
- `GoalLayout.ending`（bool，缺省 false）。ending 目标在两种风格里都**不画** EXIT 垫 / 字 / 天窗光（结尾演出归 B）。

**求解 / 生成（`GreyboxRoomSolver` / `GreyboxRoomBuilder` / `RoomShell`）**
- `GreyboxPart` 末尾追加 `Gatehouse`（有碰撞）、`PathTile`（装饰），旧枚举值不变。`GreyboxRoomSolver.OutwardNormal(door)`、`OpeningCenter(room, door)`、常量 `GatehouseFace = 3.2`、`GatehouseDepth = 3` 公开。
- 外部房间：只生成一块 `Floor`（GreyboxPart.Floor）在 gravity 面外侧（中心 = 体心 + g·(半边长 + t/2)，覆盖整面 + 两侧各 t，厚 t）；每扇门：墙门框 + 膜**照常**（墙中心面 = 体积面外 t/2，所以 `DoorFrame.InnerCenter` 正好在体积面上），门房 `Gatehouse_<socketId>`：3.2 × 3.2 门面、以开口中心为中心，**从体积面外 t 处**开始沿外法线 3 m（门框 0.35 深，嵌入门房 5 cm；膜在门房正面前 0.125 m，可见、可被注视发现）。
  - **后果：外部门只能到达，不能出发**（胶囊半径 0.35 > 0.125，中心够不到膜平面）。06 不需要从 O_01 离开；回到建筑内部只能 Reset。
- `RoomShell.IsExterior`；外部房间的 `FloorPoint` = 立面（O：世界 x = 2）。
- 横向托盘：`TrayGeometry.Vertical`（新字段；墙托盘 = +Y，天花板 / 地面托盘 = +Z）。Top/Bottom = ±Vertical 侧。板锚点 `<plateId>` 的 rotation = `LookRotation(内法线, Vertical)`（墙托盘与原来逐字节相同）。
- Art_v2：外部房间跳过墙面浮雕 / 踢脚线 / 天窗 / 门牌；`Floor` 部件按最薄轴确定法线（普通地板仍是 y，输出不变）；`Gatehouse` = `Exterior` 材质方块。
- 既有关卡：用 `LevelSceneFingerprint` 在隔离副本里对比 HEAD 与 HEAD+A 的改动：01–05、Prototype、全部 Sandbox、MainMenu **逐字节一致**，仅 Level_04_Gravity 与 Sandbox_Objects_01 各多 7 行（下面的灯与牌，契约要求）。

**供电指示（SYS-35 显示）**
- 运行时 `NullSpace.Rooms.PowerIndicator`（`Scripts/Rooms/PowerIndicator.cs`）：`SocketId`、`IsLit`、`Lamps`、`SetLit(bool)`、`Configure(...)`；常量 `LampPrefix = "PowerLamp_"`、`SignPrefix = "PowerSign_"`；`LitColor` = Peach，`UnlitColor` = 暗 Navy。材质 Unlit：`MAT_Greybox_PowerLampOn/Off`。
- 由 `LevelPresentationBuilder.Decorate` 在风格装饰之后统一生成（`PowerIndicatorDecor`，所有风格一样，无碰撞体）：
  - `Level/<Room>/DoorSockets/PowerLamp_<socketId>`：组件在自身，0.5 × 0.1 × 0.04，门框顶条室内面中点。只为被任一板 `powers` 的 socket 生成（L04：`PowerLamp_Socket_R_02`；06：`PowerLamp_Socket_O_01`，在 Room_O 下）。
  - `Level/<Room>/InteractionPoints/PowerSign_<plateId>`：组件在牌的根物体上（`SocketId` = 该板 `powers[0]`），子物体 `Board`、`Glyph_JambL/JambR/Head`（Signal Red 门形）、`Lamp`（被驱动的渲染器）。位于托盘所在面上，沿托盘切向朝面中心一侧、托盘框外 0.3 m（L04：Room_R 局部 (−0.15, 2, 3.99)；06：Room_Z 天花板，局部 (−0.85, 8, 2)）。
- `RoomGraphManager.PowerIndicators`、`RefreshIndicators()`；Awake 找到所有指示器（含未激活），按 `Graph.IsPowered` 初始化；`PoweredChanged` → 对应指示器 `SetLit`；`RestoreSnapshot` 后整体刷新。**时序**：指示灯与膜在同一回调里切换，即压力板去抖翻转（`PressurePlateMath.Debounce` = 0.1 s）的同一帧；测试等 ≥ 0.15 s 再读 `IsLit`。

**关卡 06 / 序列**
- `Level_06_Outside.json` 按 §6 与上文；出生 H (−1.5, 0, −1.5) yaw 45（东窗与北门都在视野里）；H、V 有天花板；hints：LevelStart→Move、RedDoorSpotted→Connect、EnterRotatableRoom→Rotate。目标 `Goal_O`（InteractionPoints 下，局部中心 (−1.5, 28, 0)、尺寸 (3, 2, 24)，`ending: true`）。
- `LevelSequence` 加 `Level_06_Outside`（最后一关）；`UiText` `level.Level_06_Outside` = `"06  THE OUTSIDE"`；`LevelStyles.json` → Art_v2。

**§6 设计事实（用真实 builder + `RoomShell.GetDoorFrame` 实测）**

| Z 姿态 | Z_01 | Z_02 | Z_03 | Z_04 | 托盘内框中心（相对 Z 原点）/ 朝向 |
|---|---|---|---|---|---|
| 0° | **LowWall 0.00** | HighWall 2.90 | CeilingHatch | HighWall 2.90 | (−2.5, 8, 2) / −Y |
| +90° | CeilingHatch | **FloorHatch** | HighWall 2.90 | CeilingHatch | (−2.5, 2, 4) / −Z |
| 180° | HighWall 5.80 | HighWall 2.90 | **FloorHatch** | HighWall 2.90 | **(−2.5, 0, −2) / +Y（落地）** |
| −90° | **FloorHatch** | CeilingHatch | HighWall 2.90 | **FloorHatch** | (−2.5, 6, −4) / +Z |

（粗体 = 可出发。）O_01：`LowWall`、门槛 0.000、Up = +X、`InnerCenter` = 世界 (3.1, 2.0, 30.0)、开口中心 (3.1, 2.0, 30.125)；Room_O `FloorPoint` = (2, 7, 18)。

**给其他人的注意**
- codex：`LevelFlowDataTests` 里"05 是最后一关"的断言（`Next(05) == null`、Continue 停在 05、build-order 列表）需要随 06 加入序列而更新。
- B：`LevelGameplayBuilder.BuildGoal` 不需要改（GoalZone 用房间局部框，O 的目标框正好是世界 x 2..5、y 20..22、z 6..30）。外部门不能出发（见上），ExteriorBounds 的回落点应在门房前的立面上。
- 06 autoplay 时序实测（构建，普通档）：全程约 58 s（H→Z 3 s、首次旋转 7 s、推箱 18–32 s、180° 37 s、到 O 约 40 s、走上立面约 6 s、结尾 12.5 s），远低于 session 的 150 s 上限。
- 路线要点：从 V 回到 Z（落点在 Z_02 舱口附近，位置随穿越点变化）后先向西离开舱口再向南、向东，绕开重新武装后打开的 Z_02；走向结尾触发区时一直前进直到 `PuzzleState` 离开 Playing（`WalkTo` 的 0.3 m 容差会停在触发线 y = 19.95 之前）。
- **依赖 A 修复（RoomGraphManager）**：`OnPoweredChanged` 只重设"电源变化的那个 Socket"的膜；`IsTraversable` 要求两端都有电，所以对端（Z_03）的膜碰撞体不会打开（远程供电 SYS-35 第一次让"对端"成为被穿越的门）。修法：同时对 `Graph.PartnerOf(socketId)` 调 `ApplyMembrane`。autoplay 在第 13 步显式断言 `Z_03 membrane open once its partner O_01 is powered`。
