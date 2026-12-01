# ④ 移动平台与雪斗代码审查 · 2026-12-01

以 `git diff 4c1d3ff3 73d45ea7` 和 `Ch6_P2_Mechanics_Contract.md` §8.0 / §8 为准。first-parent 上的实现是 `15cee914`，`723d3c0d` 调整 ④ 的主解终点和自动通关，`73d45ea7` 补雪粒的接斗平面。`670a7472`、`b15890ce` 是 main 合并，范围内混入的 SnowInn 美术、透视膜、第 5 章章末等改动未归给 ④。共享脚本按实际改动的 hunk 归属。审查限于 ④ 和配套的 `Sandbox_Platform_01`，未排查其他关卡。以下路径相对 `Assets/_Project/`。

## 已证实

| 编号 | 严重程度 | 触发、后果与证据 |
|---|---|---|
| 1 | 高 | 平台上行过半时，玩家或箱子正在直接承载，做一个可 Undo 的操作，例如 ④ 满斗后的上行期间拉绳。撤销点只保存平台**目标**停靠位，却用双方当前**世界**坐标记录乘客。Undo 先把台面瞬移到目标，再把乘客放回半程的坐标。上行的恢复点可能把乘客放在台面下方或与其重叠，下行的恢复点会把乘客留在空中。承载引用也被清空，普通下一帧承载无法补这段差值。保留目标停靠位是契约，乘客坐标还需一起处理。见 `Scripts/Puzzles/SnowSystem.cs:232–244`、`Scripts/Puzzles/PuzzleDirector.cs:302–314,711–752`、`Scripts/Puzzles/UndoHistory.cs:68–87`、`Scripts/Puzzles/PlatformSystem.cs:125–137`、`Scripts/Puzzles/MovingPlatform.cs:184–196`。 |
| 2 | 高 | 用合法的 4 m/s 水平台、轴向厚 0.10 m 和 0.20 m 非乘客箱子。箱子在平台前沿前方 0.01 m。满速遇到 0.1 s 的更新，平台一步 0.40 m，起点与终点都不重叠，路径中却整块经过箱子（0.01 + 0.20 + 0.10 = 0.31 m）。`CrushCheck` 只在终点做 overlap，随后直接提交变换，根本没查扫过体积。这是共享平台支持的配置反例，实际 ④ 资产的速度与几何应另用 PlayMode 测。见 `Scripts/Puzzles/MovingPlatform.cs:25,122–163,207–250`、`Scripts/Puzzles/PlatformMotion.cs:84–96`、`Scripts/Rooms/LevelLayoutCh6Platforms.cs:15–17,117–137`、`Scripts/Rooms/LevelLayout.cs:1664–1682`。 |
| 3 | 中 | 防夹已经等待时按暂停。零步长 `Plan(0)` 返回零位移，`Step` 跳过防夹却清除 `BlockedBy` 并 Commit，丢掉等待状态。恢复时同一阻挡会再次计数、广播。在起点第一次尝试就被挡且此时把目标改回起点，反过来会一直走 `AtTarget` 的早退，留着旧的 `IsBlocked/BlockedBy`，即使灰盒已停机仍可保持阻挡提示。见 `Scripts/Puzzles/MovingPlatform.cs:122–165,174–181`、`Scripts/Puzzles/PlatformMotion.cs:48–50,62–67,84–106`、`Scripts/Puzzles/GreyboxPlatformPresenter.cs:60–75`。 |
| 4 | 中 | 玩家和箱子同时站在水平移动的平台。平台 −100 提交位移并同步，玩家 0 先按 `Travel` 移到新位置，随后检测和推箱时查询到的还是箱子的旧坐标。箱子 10 才处理同一份 `Travel`。因此防夹里排除的同台乘客，在玩家自己的碰撞查询中没有处在同一个坐标系。两者贴近且台面朝箱子方向移动时，最早一轮去穿透／滑动读取的是一个本不该存在的相对位置。见 `Scripts/Puzzles/MovingPlatform.cs:214–235,254–259`、`Scripts/Player/PlayerMotor.cs:188–204,264–269`、`Scripts/Puzzles/MovableBody.cs:21,233–247,346–390`。 |
| 5 | 中 | 用 1 m/s 平台从 0 到 1.4 m，分别按固定 15、60、240 fps 驱动。用 Python 重算代码公式，第一步分别为 17.78、1.11、0.069 mm，到站约 1.533、1.600、1.621 s。平台每帧只用更新后的瞬时速度乘这一帧的 dt，玩家把该帧增量在第一个子步用尽，随后起跳读的也是平台帧末速度。到站那帧位移可能仍为正，但继承速度已经是 0。超过 100 ms 的慢帧，台面和玩家丢掉超出的时间，雪斗使用原始缩放 dt，两个时钟在长帧下分叉。见 `Scripts/Puzzles/PlatformMotion.cs:84–106`、`Scripts/Puzzles/MovingPlatform.cs:122–165`、`Scripts/Player/PlayerMotor.cs:96–102,188–197,236–253`、`Scripts/Puzzles/SnowSystem.cs:186–216`。 |
| 6 | 低 | ④ 装满或倒空后平台推进。雪斗在 −110 读平台旧 Offset 并调用 `SetBucket`，平台在 −100 才移动；Presenter 也在 `SetBucket` 当场重排斗和绳。该帧的斗与绳依据上一个平台姿态，到站后再补齐。压板驱动也有相邻帧差，台面驱动 −110 读压板上一轮结果，压板在 40 更新。见 `Scripts/Puzzles/SnowSystem.cs:33,186–216`、`Scripts/Puzzles/GreyboxSnowPresenter.cs:229–256`、`Scripts/Puzzles/PlatformSystem.cs:28,105–110`、`Scripts/Puzzles/PressurePlate.cs:16,65–80`。 |
| 7 | 低 | 有雪系统时，即使连接、流向和装填状态静止，`Update` 每帧仍重做流向集合、两次 LINQ 差集排序与 ToList，以及 Tick 的空结果 List。它是稳定的分配来源。`Refresh` 读实时门类别和供电有必要，结果容器的分配与排序不随变化门数归零。见 `Scripts/Puzzles/SnowSystem.cs:148–172,186–198`、`Scripts/Puzzles/SnowRules.cs:55–64,87–101` 和 `Scripts/Puzzles/ConnectionFlow.cs`。 |

## 运动不变量和状态边界

| 检查项 | 静态结果 |
|---|---|
| 关卡无平台／站在固定地面 | `MovingSurfaces.Of` 在空注册表时短路，平移和跳跃注入只走非空 `m_Surface`。原地面探测的布尔结果和 contact point 未改。站上固定地面后引用在本步末清空。变化重力等发生在两个步之间时，上一表面仍可短暂保留，见下节。 |
| 地面接触只改位置 | 承载将 Travel 的差加到 `start`，并不写 Velocity。向上的速度只在明确进入跳跃分支时加入。静止/下降承载自身查过，没发现凭空加竖速的路径。 |
| 上升中的身体不算着地 | 起、末两处探地仍限制沿 up 的速度 ≤0.01 m/s，跳出本步由 `!jumped` 拦截。上升台面的位置平移不经过这个速度变量。 |
| 穿透修正只改位置 | `Depenetrate(start)` 仍只返回位置。发现 4 是它读到旧箱子位置的顺序问题。 |
| 判定着地的同一步贴地 | 末次探地后仍在同一步向下 settle，支撑 Collider 来自末次探地。当已贴稳并只有一个直接支撑时，下降先承载再探地。 |
| 空中接触不能加上升速度 | 没改原 `CollideAndSlide` 的速度裁剪；普通离边走下无速度继承。跳跃明确允许台面水平和正向上分量，已走出台面的下一步引用应为空。当前上表面是否仍支持玩家没有在跳跃注入处验证。 |
| 穿门、Stasis、变重力 | 门穿越在 50，玩家和箱子已消费当帧增量。过渡调用 `EnterStasis/ExitStasis`，最终 `Place`，箱子过门的 `ArriveAt`，都清旧表面。平台自身的扫掠体积禁止伸进门触发区。单独直接改重力不会清承载，要等下一次探地。Reset/Undo 走的 Place/Teleport 路径会清掉。见 `Scripts/Rooms/DoorTraversalController.cs:37,278–347`、`Scripts/Player/PlayerMotor.cs:134–178`、`Scripts/Puzzles/MovableBody.cs:438–477,528–547`。 |
| Reset、读档、正常 Undo | 全局和区域重置，以及读档，按平台、雪、箱子、玩家顺序恢复。Snap 不增加 Travel。v4 旧档缺数组时回到初始停靠位及空斗，平台/雪斗 id、归属、范围和重复项都在写场景前校验。雪调用 SyncBuckets 按恢复的满斗状态重申目标。常规检查点和卡死判定都把未到目标的平台算 Busy。中途 Undo 有发现 1 的坐标问题。见 `Scripts/Puzzles/PuzzleDirector.cs:711–752,793–819,859–881`、`Scripts/Puzzles/WorldSnapshot.cs:483–505,579–584`、`Scripts/Puzzles/CheckpointDirector.cs:272–296,326–347`、`Scripts/Puzzles/StuckDetector.cs:285–318`。 |
| 房间旋转和预览 | 平台静止后转房间，平台是壳的子物件，本地零位、轴、停靠偏移不变，`WorldAxis` 实时跟随父物件，Commit 后会同步碰撞。查过，没发现旋转后把平台拉回旧世界轴的路径。仅打开预览不锁壳，平台此时能开动。预览缓存的方向提示暂时仍按旧结果，确认会重做 `Check` 并拒绝仍在移动或等待的台面；确认后获得 shell 锁才从 `Update` 冻结步进。见 `Scripts/Rooms/RoomRotationController.cs:132–217`、`Scripts/Rooms/RoomRotationTransaction.cs:177–232,248–267`、`Scripts/Puzzles/MovingPlatform.cs:67–69,120–125,194–198`。 |
| 雪的规则 | 查过，没发现断流清斗。方向按实时 DoorFrame 类别，断流后保留 fill，满斗锁存，倒斗推动 Undo 并重设平台目标。同帧平台已按 −110 → −100 看到雪驱动的新目标，发现 6 影响外观而非目标。 |

运动不变量用 `CLAUDE.md:103–121` 对照 `Scripts/Player/PlayerMotor.cs:181–328`。上升台面主动给起跳加速是 §8.0.5 明确允许的分支。

## 推断

| 严重程度 | 触发、可能后果与待验条件 |
|---|---|
| 中 | 把箱子叠放，或站在台面箱子上，只有底层箱子登记为台面乘客。平台预测底层箱子移入顶层障碍时等待，若顶层不移动便可能一直挡住。玩家站在箱子上属于 §8.0.10 已知限制。两个箱子叠放、再加一个头顶箱子时，是否能移开并恢复取决于实际接触与推箱路径。见 `MovingPlatform.cs:214–235`、`MovableBody.cs:260–306`。 |
| 中 | 两个扫掠体积只贴面时，合法但乘客可能伸到邻台。两者同属 −100，先步进的一台看见的是另一台和其乘客的旧位置。本帧的结果是否随注册顺序变化、两台会否互等，需按两种顺序排列、在边缘和不同高度重复。证据是校验允许贴面、query 会把其他台及其乘客当外物。见 `Scripts/Rooms/LevelLayoutCh6Platforms.cs:106–112,158–165`、`Scripts/Puzzles/MovingPlatform.cs:207–259`。 |
| 中 | 调试直接改重力，或从非传送类 Stasis 恢复时，第一子步仍可能按上一帧表面移一次，或由于引用刚清掉而少算下降的首步。改变重力后若探地失败但仍在 coyote window，跳跃分支只看旧 `m_Surface`，也可能继承旧表面的速度。门过渡自身有清理，沙盒中的实际复现条件、接触和 coyote 时序待测。 |
| 低 | `Physics.Overlap*NonAlloc` 的容量固定 32，回满时仍正常执行过滤。若空间中有效阻挡被其他命中挤出，可能漏检。没有证明当前两个沙盒会塞满这组查询。见 `Scripts/Puzzles/MovingPlatform.cs:47,224–249`。 |

## 按优先级补测试

1. **P0 · 半程 Undo 双乘客。** 上升到约一半时让玩家与箱子同站台面，拉 ④ 的雪斗绳或执行等价的可撤销动作。Undo 后断言台面瞬移到记录目的地，两个乘客相对台面原有位置保持、无重叠、无悬空额外落地事件；再测从下降半程恢复。断言扣除台面目标位移后的坐标，不只查停靠号。
2. **P0 · 长帧防夹扫掠。** 让 4 m/s、厚 0.10 m 的水平台先达巡航速度，再在前沿外 0.01 m 放入 0.20 m 非乘客箱，注入 0.10 s 步长。断言 `BlockedBy == "box:<id>"`、位移与 Travel 都为零。移除箱后推进；两种方向各做一次，并用固定 60 fps 作对照。
3. **P1 · 同台玩家、箱子及邻台顺序。** 把玩家放在箱子后方，稳定落地，水平台朝箱子移动。静止输入下记录同帧三个坐标，断言相对距离、着地和速度稳定，没有 `TryPush` 误触；随后加入叠箱、头顶箱和贴面邻台，用两种组件初始化顺序，阻挡后移除上层障碍并断言能恢复。
4. **P1 · 防夹暂停与反向。** 在起点和半程分别阻挡。进入暂停后逐帧断言位置、Travel、`IsBlocked`、`BlockedBy`、`BlockCount` 保持。恢复后阻挡不重复报，移除后立即继续。另在起点尚未移动时改回当前停靠位，断言不再阻挡、外观清理、没有迟到的额外位移。
5. **P1 · 预览期间收到驱动。** 在可转房间让台面停住，打开 ROTATE 预览之后令它开动。确认必须报 `PlatformMoving` 且 shell 位姿和锁不动。到站后确认，转到一半再改目标，断言本地 Offset 在壳锁定期间不变，Commit 后第一步方向等于新世界轴，两个停靠位都能精确到达。

后续补两组矩阵。其一在 15/60/240 fps 和单帧 100 ms 下分别单步上行、下行、水平起跳、离边、反向、穿门、直接改重力及 Stasis 恢复，按 frame 记录平台 Travel 增量、玩家和箱子相对位置、速度与落地事件。其二覆盖已满/半满雪斗、台面忙时阻止写档、到站后写档、区域重置、旧 v4 缺字段和重进恢复，断言填充与停靠位一致且首帧无额外承载。现有 `PlatformMotionTests` 测单一 dt 下的推进、反向和等待，`SandboxPlatformPlayTests` 测单个乘客、单个障碍和停靠位恢复，`SandboxSnowInnSnowPlayTests` 测 ④ 的主解、倒雪及恢复，缺上述交叉条件。两个现有“检查点”测试直接调用 CaptureSaved/ApplySaved，只测停靠位和雪斗状态，没有走实际存档文件和重载。见 `Tests/PlayMode/SandboxPlatformPlayTests.cs:236–269` 和 `Tests/PlayMode/SandboxSnowInnSnowPlayTests.cs:196–219`。本次没有运行 Unity。

本任务只新增本报告。
