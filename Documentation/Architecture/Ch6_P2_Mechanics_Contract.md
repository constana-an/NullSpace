# 第 6 章机制契约（P2）：雪里的脚印（⑥）……（v0.1，2026-12-01）

依据：`ArtBible/Chapter6_SnowInn_Direction.md` §5.6、§5.8；P1 契约 `Ch6_Mechanics_Contract.md`（格式、严格度、总原则、附录 ⑥ 的风险说明）。P2 按原定顺序做四项：**⑥ 脚印 → ⑦ 暖光障子 → ④ 积雪配重 → ③ 水位与倒影**。本文先写 ⑥，后三项做时接着往下写。

用户授权 lead 过夜推进、不再询问（2026-12-01）。凡标 **「lead 定（2026-12-01，用户授权）」** 的都是本文作者按"最稳妥 / 最好读"定下的，试玩后可改。

总原则（同 P1）：
- **全部加法式**：新字段都有缺省值，旧场景指纹逐字节不变；新键只在关卡写了才生效。
- **复用而不另起**：木闸 = 现有的 `powered: false` 门 + 压板供电（`IPowerSource` → `RoomGraphManager` 的 OR）；铜压板 = 现有地面托盘压板（`fixtures[].plate`）。只新增"幽灵按住压板"的一条输入。
- 纯逻辑（录制采样 / 落点 / 重放时间轴 / 状态机）放在无 GameObject 的类里，EditMode 可测；运行时组件只做编排与表现。
- 数据放 `Rooms/LevelLayoutCh6.cs`（partial），未知键检查扩 `Rooms/LevelJsonKeys.cs`。报错消息点名**关卡 id + 房间 id + 条目 id**。
- 表现走接口（比照 `ISteamPresenter`），灰盒缺省实现由玩法线给，美术线之后按接口换皮。
- 不改 `PlayerMotor`：只读它的 `FeetPosition` / `IsGrounded`。

---

## 6. 雪里的脚印（⑥）

### 6.1 规则（玩家视角）
庭院里有一盏**石灯**（带铃），石灯周围的雪地上画着一个**起步圈**（半径 1.5 m）；院子里有一块**铜压板**（地面托盘压板），压板供电给别处的**木闸**（一扇 `powered: false` 的门）。

1. **录制**：玩家从起步圈里走出去，雪上开始留下脚印（每 0.7 m 一个，左右交替、朝向随行走方向）。踩上这条脚印指定的铜压板时，最后一个脚印落在压板上，**录制完成**。
2. **重放**：回到起步圈里，对石灯按交互（"拉铃"）。铃响后，脚印从石灯边开始**沿原路逐个陷下去**（每个陷下时有踩雪声），走到末尾停在压板上——**压板被幽灵按住**，木闸通电打开。
3. 玩家自己可以经另一条路（不踩压板）走到木闸，穿过去。

录制中断（脚印**不完整**）的情况：脚落到雪地以外（木回廊、台阶等不在 `snow` 矩形里的地面）、离开庭院（穿门、掉出、重生）、走回起步圈、脚印超过 200 个。不完整的脚印也能拉铃重放：脚印陷到最后一个就停下，**不按压板**——玩家看得出"它走到了哪里"。走出起步圈会重新开始录制（旧的不完整脚印被抹平）。

| 规则 | 定案 | 理由 |
|---|---|---|
| 重放速度 | **不按原速**：铃响 0.6 s 后，幽灵以恒定 `footprintSpeed`（缺省 3 m/s，比走路 4 m/s 稍慢）沿脚印中心线走；停顿、绕圈的时间都去掉。lead 定（2026-12-01，用户授权） | 原速会把玩家的犹豫、停顿也重放出来（录制时站着想 30 s，重放就要等 30 s）；恒速好读（"一步一陷"的节奏固定），求解器、测试、自动通关都确定 |
| 压板保持多久 | 重放结束后**一直按着**，直到 Reset Puzzle / 区域重置 / Undo 到拉铃之前 / 读档恢复成别的状态。lead 定（2026-12-01，用户授权） | 这是"幽灵替你站在那里"——题目要的是"人去另一条路开闸"，如果压板过几秒就松开，就退化成计时题（跑得快才过得去）；一直按着也和"脚印陷下去了不会自己弹回来"的物理直觉一致 |
| 幽灵挡不挡东西 | **都不挡**：不挡人、不挡箱子、不挡光束、不挡准星 / 注视发现；**只按它自己那条脚印的压板**（途经别的压板不按）。lead 定（2026-12-01，用户授权） | 幽灵没有身体；不挡任何东西就不用改 `PlayerMotor` / `MovableBody` / 光束；"一条脚印一块压板"让玩家一眼看出它要去哪 |
| 完成的脚印能否重录 | 不能（只有 Reset / 区域重置 / Undo 能清掉）；不完整的脚印走出起步圈就重录。lead 定 | 幽灵不挡东西，所以任何一条完整脚印的效果都一样（按住同一块压板），重录没有玩法意义；而"回石灯拉铃、再走开去开闸"会第二次走出起步圈——如果那一下就重录，会把刚按住的压板放掉 |
| 拉铃的条件 | 人站在起步圈里、准星对着石灯（交互提示 "拉铃 / RING THE BELL"）；重放中、已按住时不能拉（没有提示） | 起步圈就是"石灯旁"，录制也从这里开始，玩家只要记住一个地方 |
| 拉铃时没有脚印 | 铃发出一声闷响，什么都不发生（日志 `rejected reason=NoTrail`） | 让玩家知道铃是能拉的，只是还没有东西可放 |
| 跳跃 / 掉落 | 空中不留脚印；落地在雪上就在落点补一个脚印接着录（重放时幽灵直线走过空缺）；落地在雪外 = 中断 | 和"雪上才有脚印"一致 |

### 6.2 最小沙盒 `Sandbox_SnowInn_Footprints_01`（不进 `Chapters.json`）
- **Y 雪院**（14×4×12，封顶，重力 −Y，**不是**室外房间，保证困死判定可用）：出生点在西南角石灯旁。整个院子是雪，只有北侧一条 2 m 宽的**木回廊**（高 0.1 m 的 Block，不在 `snow` 矩形内）。石灯 `FP_Y_1` 在 (−5, 0, −4)；铜压板 `Plate_Y_1`（地面托盘）在 (5, 0, 3.5)，靠着木回廊的东头；木闸 = 南墙东段的 Fixed 门 `Socket_Y_02`（`powered: false`，由 `Plate_Y_1` 供电），通到 **E 出口间**（EXIT 垫）。压板到木闸 7 m 以上，站在压板上够不着闸。
- **主解**：从起步圈走出去，经雪地斜穿院子踩上压板（录完）→ 走回石灯（经任意路线）→ 拉铃 → 脚印陷到压板、木闸开 → 自己走到南墙的木闸，穿过去 → EXIT。
- **错误路线**：从石灯先上木回廊再走到压板 → 脚印在回廊边上断了 → 拉铃后幽灵停在回廊边，木闸不开。重新从起步圈走雪地即可（证明不困死）。
- **对照**：自己站在压板上，木闸开；一离开压板就关（证明需要幽灵）。

### 6.3 数据（关卡 JSON）
```json
// 房间上：rooms[].footprints[]
"footprints": [{
  "id": "FP_Y_1",
  "lantern": { "x": -5, "y": 0, "z": -4 },      // 石灯（起步圈圆心），房间局部的地面点
  "plate": "Plate_Y_1",                        // 本房间一块 Floor 托盘压板的 id：录制终点
  "snow": { "center": { "x": 0, "y": 0, "z": -1 }, "size": { "x": 14, "y": 0, "z": 10 } }  // 可选：会留脚印的地面矩形
}],
// 关卡级（可选）
"footprintSpeed": 3.0
```
| 字段 | 缺省 | 说明 |
|---|---|---|
| `rooms[].footprints[].id` | 必填 | 全关唯一 |
| `lantern` | 必填 | 房间局部地面点（`y` 必须为 0），石灯和起步圈（半径 `FootprintRules.StartRadius` = 1.5 m）的圆心 |
| `plate` | 必填 | 本房间 `fixtures` 里某个 `face: "Floor"` 托盘的 `plate.id` |
| `snow` | 整个房间地面 | 地面矩形：`center` 的 x / z、`size` 的 x / z（y 忽略）；脚印只在这里面记录 |
| `footprintSpeed`（关卡级） | 3.0 | 重放速度，范围 [1.5, 6] m/s |

校验（`LevelLayout.ValidateFootprints`，消息形如 `Level 'Sandbox_SnowInn_Footprints_01' room 'Room_Y' footprints 'FP_Y_1': …`）：
- id 必填、全关唯一；`footprintSpeed` ∈ [1.5, 6]。
- 所在房间：不可旋转、不可缩放、重力 −Y（脚印记录在地面平面上，房间不能动）。
- `lantern.y` = 0（±1e-3）；石灯底座（0.6 × 0.6 m）完全在房间里，到墙至少 0.3 m；不与 Block / 托盘 / 传感器、门触发区重叠；在 `snow` 矩形内。
- `snow`：`size.x`、`size.z` > 0，完全在房间地面内（±1e-3）。
- `plate`：必须是本房间 `face: "Floor"` 托盘的压板；压板的内框完全在 `snow` 里；压板中心到石灯 ≥ 起步圈半径 + 内框半边长 + 0.5 m（压板不在起步圈里）；一块压板最多是一条脚印的终点。
- 同一房间的两条脚印起步圈不能相交（圆心距 ≥ 2 × 半径）。
- 不加 `abilities` 字段（世界规则，不是新动词）。

### 6.4 运行时
| 文件 | 新 / 改 | 内容 |
|---|---|---|
| `Rooms/LevelLayoutCh6.cs` | 改 | `FootprintLayout`、`FootprintSnowLayout`、`footprintSpeed`、`ValidateFootprints`；`HasCh6Data` / `HasFootprints` |
| `Rooms/LevelLayout.cs` | 改（一行） | `RoomLayout.footprints` |
| `Rooms/LevelJsonKeys.cs` | 改（小） | `"footprints"` 的键表（`id / lantern / plate / snow`，`snow` 内 `center / size`） |
| `Puzzles/FootprintRules.cs` | 新，纯逻辑 | 每条脚印一个状态机：`Empty / Recording / Recorded / Broken / Replaying / Held`；`Sample(feet, grounded, onPlate, inStart, inSnow)` 按弧长 0.7 m 落脚印（落地补一个）；`Ring()` → `RingResult`；`Tick(dt)` → 新陷下的脚印、到达压板；`ReplayTimeline`（第 i 个脚印陷下的时刻 = 0.6 s + 中心线弧长 / 速度）；`Snapshot / Restore` |
| `Puzzles/FootprintSystem.cs` | 新，场景对象 `Footprints` | 每帧读玩家脚位（`PlayerMotor` 只读）驱动录制；重放推进（`PuzzleDirector` 不在 Playing 或 Reset 挂起时暂停）；到达压板 → `PressurePlate.GhostPressed = true`；`IFootprintPresenter`；Reset / 区域重置 / Undo / 读档接口；日志见 §6.4.1 |
| `Puzzles/FootprintBell.cs` | 新 | 石灯上的 `IInteractable`（`Verb` = `UiText "verb.ringBell"`，`CanInteract` = 人在起步圈里且不在重放 / 已按住）→ `FootprintSystem.Ring(id)` |
| `Puzzles/GreyboxFootprintPresenter.cs` | 新 | 灰盒：每个脚印一个贴地小片（程序生成的脚形纹理，左右镜像，Navy-violet 半透明，浅印 α 0.35 → 陷下 α 0.9 + 0.12 s 下沉缩放）；程序合成的踩雪声（3D，在脚印处）、铃声（清亮的钟声 / 没有脚印时的闷响） |
| `Puzzles/PressurePlate.cs` | 改（共享，**小风险**） | 新属性 `GhostPressed`（缺省 false）：为 true 且压板朝上时原始状态 = 按下（仍走 0.1 s 去抖）；`InnerSize`、`IsFeetAbove(feet)` 公开。没有脚印的关卡永远不设它 → 行为不变 |
| `Puzzles/PuzzleDirector.cs` | 改（共享，**风险**） | Reset → `FootprintSystem.ResetAll()`；区域重置 → 只清本区房间的脚印；Undo → `RestoreState(point.Footprints)`；读档 → `ApplySaved`；新 `PushRestorePoint(kind)`（拉铃前压一个 Undo 点 `"ring"`，不计步数） |
| `Puzzles/UndoHistory.cs` | 改（小） | `RestorePoint.Footprints`（null = 关卡没有脚印） |
| `Puzzles/WorldSnapshot.cs` | 改（共享，**风险**） | 加法字段 `footprints`（每条：`id`、`phase`、`points`= 脚印中心的房间局部 x / z），**版本仍是 4**（同第 5 章夜线的加法字段做法；旧文件读成"没有脚印"）；`ValidateMechanics` 检查 id |
| `Puzzles/CheckpointDirector.cs`、`StuckDetector.cs` | 改（一行） | `Busy` 加 `FootprintSystem.AnyActive`（录制中 / 重放中不写存档、不判困） |
| `Puzzles/StuckSolver.cs` | **不改** | 现有上估"压板所在房间可达 = 压板可按"已覆盖幽灵（录制本来就要人到过压板） |
| `Editor/LevelGameplayBuilder.Ch6Footprints.cs` | 新 partial | 石灯（`InteractionPoints/Lantern_<id>`：BoxCollider + `FootprintBell` + 子渲染器 `Lantern_<id>_Base` / `_Cap`）、起步圈（`Geometry/FootprintStart_<id>`，无碰撞体）、场景对象 `Footprints`；只在关卡有 `footprints` 时，旧场景字节不变 |
| `Editor/LevelGameplayBuilder.cs` | 改（一行） | 调用 `BuildCh6Footprints` |
| `Resources/UiStrings.json` | 改 | `verb.ringBell`：`RING THE BELL` / `拉铃`（新字"铃"，已重建字体子集） |
| `Puzzles/SandboxSnowInnFootprintsAutoplay.cs`、`LevelAutoplays.cs` | 新 / 改（一行） | 自动通关 |

**表现接口**（美术线按它换皮）：
```csharp
public interface IFootprintPresenter
{
    void Rebuild(string trailId, IReadOnlyList<FootprintMark> marks);   // 整条重画（清空、Reset、Undo、读档、新录制）
    void Added(string trailId, int index, FootprintMark mark);         // 录制中新落一个脚印
    void Sunk(string trailId, int index, FootprintMark mark);          // 重放中一个脚印陷下（踩雪声）
    void Rang(string trailId, Vector3 bellPosition, bool replays);     // 拉铃（replays = 开始重放；否则闷响）
}
```
`FootprintMark`：世界位置、朝向（沿行走方向）、左 / 右、是否已陷下。`FootprintSystem.Presenter` 可替换，缺省 `GreyboxFootprintPresenter`。

#### 6.4.1 试玩日志
`[Playtest] footprints level= trail= event=record_start|record_end|broken reason=…|ring ok|ring rejected reason=NoTrail|replay_end pressed=1|0 prints=N`。

### 6.5 与其他机制、边界情况
| 情况 | 规则 |
|---|---|
| ROTATE | 脚印所在房间不可旋转（校验）；别的房间照常 |
| CONNECT / 改接 | 与脚印无关；压板按住的是它 `powers` 里的门，替换语义照旧 |
| 穿门 | 录制中穿门 = 离开庭院 → 中断（不完整）。重放中玩家去哪都行，重放照常走完（这就是"自己走另一条路"）|
| 跳跃 / 掉落 | 见 §6.1；掉出地图重生 = 中断 |
| 箱子 | 幽灵不挡箱子；箱子压在压板上与幽灵按住是 OR；箱子不留脚印 |
| 光束 | 幽灵不挡光 |
| 重放中玩家站在脚印路径上 | 不受影响，脚印照样在他脚下陷下去 |
| 重放中再拉铃 | 不能拉（`CanInteract` = false，没有提示）；直接调 `Ring` 返回 `Busy` |
| 已按住时拉铃 | 同上（`Held`） |
| 录制被打断后再录 | 走出起步圈重新开始，旧的不完整脚印抹平 |
| Reset Puzzle | 所有脚印清空、压板松开（去抖 0.1 s，在淡入期间完成）|
| 区域重置 | 只清本区房间里的脚印 |
| Undo | 拉铃本身压一个 Undo 点（`"ring"`，不计步数），撤销拉铃 = 回到"脚印已录好、压板松开"；别的 Undo 点按当时的状态恢复，其中**重放中**按它的结果恢复（完整 → 已按住，不完整 → 不完整），**录制中**按"不完整"恢复 |
| 存档点 | 录制中 / 重放中不写盘（`Busy`）；写的是每条脚印的阶段（`Recorded / Held / Broken`）和脚印位置；读档时直接显示（已按住的都是陷下的）|
| 区域 | 脚印属于所在房间的区域；压板跨区供电照第 4 章规则 |
| 求解器 | §6.6 |
| 困死判定 | `StuckSolver` 不改（上估已覆盖）；录制 / 重放中不判 |

### 6.6 求解器（`Tools/LevelSolver/ch6_model.py`）
`Ch6Model` 在关卡有 `ice` **或** `footprints` 时启用；状态加 `held`（已被幽灵按住的脚印 id，单调）。新动作 `('ring', 脚印 id)`：玩家在脚印所在房间、该脚印未按住时可用 → `held` 加入（房间抽象：人能到这间房 = 能走到压板录完再回石灯）。`pressed_plates` 加上已按住脚印的压板；供电缓存键加 `held`。`check_ch6.py` 镜像 §6.3 的校验；`--forbid ring` 可禁止。

### 6.7 测试
- EditMode `FootprintRulesTests`：按弧长落脚印、左右交替、朝向、落地补印、雪外中断、回起步圈中断、过长中断、终点压板完成、重放时间轴（第 i 个的时刻、到达）、Busy / Held 不能再拉、不完整重放不按压板、Snapshot / Restore（重放中 → 结果）；`Ch6FootprintsValidationTests`：每条校验一正一反（消息含关卡 id + 房间 id + 脚印 id），旧关卡 JSON 全部仍能解析。
- PlayMode 机器人 `SandboxSnowInnFootprintsPlayTests`（`[PrebuildSetup(typeof(GeneratedScenesSetup))]`）：主解；错误路线（经木回廊 → 不完整 → 不开闸）后重录成功；自己站压板开闸、离开就关；重放中拉铃被拒；Reset 清空；Undo 拉铃；穿门中断录制。
- 自动通关：`SandboxSnowInnFootprintsAutoplay`（`-level Sandbox_SnowInn_Footprints_01 -autoplay`，Development 构建）。
- 求解器：`tests/test_ch6_footprints.py`（沙盒可解、`--forbid ring` 不可解、校验镜像）。

### 6.8 给后三项的扩展点
- **发现路径（⑦ 灯座、③ 倒影）**：⑥ 没碰 `SocketGazeDiscovery`。
- **供电**：幽灵按压板走的是 `PressurePlate.GhostPressed`（只给"由玩法规则代按"的情况）；④ 积雪配重若要"雪斗压下 = 供电"，建议新写 `IPowerSource`（如 `SnowBucket`）交给 `RoomGraphManager`（它现在只收集场景里的 `PressurePlate` 和 `LightSensor`，第 187 行，要加一类时改那里），而不是复用 `GhostPressed`。
- **presenter**：`IFootprintPresenter` 与 `ISteamPresenter` 同一模式（系统持有、缺省灰盒、`Presenter` 可替换）；⑦ 的障子剪影、④ 的雪斗、③ 的水面都照这个模式各写一个接口，不要合并成一个大接口。
- **状态的四个出口**：`ResetAll / ResetZone / CaptureState+RestoreState / CaptureSaved+ApplySaved` 是每个 P2 机制都要实现的一组（`PuzzleDirector` 已按这个顺序调用 Steam 和 Footprints），WorldSnapshot 用加法字段。

## 实施记录

**⑥ 雪地脚印（2026-12-01，分支 `ch6-p2-footprints`，worktree `~/Dev/NullSpace-ch6-p2`）**

- 数据 + 校验：`Rooms/LevelLayoutCh6Footprints.cs`（`footprints`、`footprintSpeed`）、`LevelJsonKeys`（未知键点名关卡 / 房间 / 脚印）；Python 镜像 `Tools/LevelSolver/check_ch6_footprints.py`（报错文本与 C# 一致）。
- 纯逻辑 `Puzzles/FootprintRules.cs`：录制、断线、重放时间轴、拉铃结果、快照。运行时 `FootprintSystem`（场景对象 `Footprints`，只读 `PlayerMotor`）、`FootprintBell`（`IInteractable`，`verb.ringBell`「拉铃 / RING THE BELL」）。外观接口 `IFootprintPresenter`，灰盒实现 `GreyboxFootprintPresenter`：左右交替脚印朝行进方向，重放时逐个变深并下沉，脚步嘎吱声、清亮铃声 / 闷响都用程序合成。
- 共享运行时（都是只加不改）：`PressurePlate.GhostPressed` / `IsFeetAbove` / `InnerSize`；`PuzzleDirector.PushRestorePoint`，Reset / 区域重置 / Undo / 读档都调用脚印；`UndoHistory.RestorePoint.Footprints`；`WorldSnapshot.footprints`（仍是 v4，旧档读入为空）；`CheckpointDirector.Busy` 和 `StuckDetector.Busy` 都加了 `FootprintSystem.AnyActive`。
- 生成器：`Editor/LevelGameplayBuilder.Ch6Footprints.cs`，只有关卡带 `footprints` 时才建（石灯笼 + 铃 + 起点圈 + `Footprints` 对象）。指纹：62 个旧场景前后逐字节相同，唯一的差异是新增的沙盒。
- 求解器：`ch6_model` 的 `ring` 动作（在该房间、脚印未锁定 → 压板锁定），`--forbid ring[:TRAIL]`。沙盒最短 2 步：`ring FP_Y_1 | traverse Y_02->E_01`；禁止 ring 则无解。
- 沙盒 `Sandbox_SnowInn_Footprints_01`（不进 Chapters.json）；自动通关 `Puzzles/SandboxSnowInnFootprintsAutoplay`。
- 测试：EditMode `FootprintRulesTests`、`Ch6FootprintsValidationTests`、`Ch6FootprintsSnapshotTests`；PlayMode `SandboxSnowInnFootprintsPlayTests`（主解、阳台错误路线后重录、自己站压板、无脚印拉铃、重放中再拉铃、Reset、重放中 Reset、Undo 拉铃、自动通关）；Python `tests/test_ch6_footprints.py`。
- 截图：`Screenshots/ch6_p2_footprints/01_recording.png`、`02_replaying.png`、`03_gate_open.png`（Editor 里用探针恢复状态后截取）。
- 已知：灰盒脚印在远处偏淡（只用了透明度，没做法线 / 凹陷），美术线接 `IFootprintPresenter` 时再处理。

