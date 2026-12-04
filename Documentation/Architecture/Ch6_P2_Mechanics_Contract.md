# 第 6 章机制契约（P2）：雪里的脚印（⑥）、暖光障子（⑦）、升降台 + 积雪配重（④）、水位与倒影（③）（v0.1，2026-12-01）

依据：`ArtBible/Chapter6_SnowInn_Direction.md` §5.6、§5.8；P1 契约 `Ch6_Mechanics_Contract.md`（格式、严格度、总原则、附录 ⑥ 的风险说明）。P2 按原定顺序做四项：**⑥ 脚印 → ⑦ 暖光障子 → ④ 积雪配重 → ③ 水位与倒影**。本文先写 ⑥，后三项做时接着往下写。

用户授权 lead 过夜推进、不再询问（2026-12-01）。凡标 **「lead 定（2026-12-01，用户授权）」** 的都是本文作者按"最稳妥 / 最好读"定下的，试玩后可改。

总原则（同 P1）：
- **全部加法式**：新字段都有缺省值，旧场景指纹逐字节不变；新键只在关卡写了才生效。
- **复用而不另起**：木闸 = 现有的 `powered: false` 门 + 压板供电（`IPowerSource` → `RoomGraphManager` 的 OR）；铜压板 = 现有地面托盘压板（`fixtures[].plate`）。只新增"幽灵按住压板"的一条输入。
- 纯逻辑（录制采样 / 落点 / 重放时间轴 / 状态机）放在无 GameObject 的类里，EditMode 可测；运行时组件只做编排与表现。
- 数据放 `Rooms/LevelLayoutCh6.cs`（partial），未知键检查扩 `Rooms/LevelJsonKeys.cs`。报错消息点名**关卡 id + 房间 id + 条目 id**。
- 表现走接口（比照 `ISteamPresenter`），灰盒缺省实现由玩法线给，美术线之后按接口换皮。
- 不改 `PlayerMotor`：只读它的 `FeetPosition` / `IsGrounded`。（例外：§8.0.5 升降台承载，lead 授权，只加不改。）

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
| 冰面 | **冰上不留脚印**：房间的地面冰（`iceFloors`，face Floor）在 `snow` 矩形里也算雪外，踩上去 = 中断（`LeftSnow`）；石灯、压板不能放在冰上（校验，C# 与 `check_ch6_footprints.py` 同文）。lead 定（2026-12-04，用户授权；第 6 章支线「石灯之铃（下）」第 1 题要用） | 概念 v0.2 §3.4「脚印不能留在冰上，所以录脚印的路线要绕开冰面」；雪矩形只有一个，冰要在里面挖洞 |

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

## 7. 暖光障子（⑦）

依据：`ArtBible/Chapter6_SnowInn_Direction.md` §5.7、§5.8；P1 契约附录 ⑦ 一行（"拾取 / 携带是新系统"，"灯座 = 又一条发现路径"）；本文 §6.8 的扩展点。凡标 **「lead 定（2026-12-01，用户授权）」** 的是 lead 在派工单里定的；标 **「本文定」** 的是实现者按同一授权补定的，试玩后都可改。

### 7.1 规则（玩家视角）
客房里有一盏可以拿走的**行灯**、几个**灯座**和墙上的**障子**（纸糊的墙板）。

1. **拿灯**：准星对准行灯、在交互距离内（`PlayerTuning.interactDistance`，2.5 m）按交互键 → 拿在手里，挂在镜头右前下方（只是表现：没有碰撞，不挡交互射线、注视射线和光）。同时只能拿一盏。
2. **放灯**：拿着灯时，交互键对准**空灯座** = 放上（提示「放上灯座」）；对准**地面** = 放在脚前（提示「放下行灯」，见 §7.4.2）。地面放不下（对着墙、对着箱子顶、落点被占、在可旋转 / 可缩放房间里）→ 不放、HUD 提示「这里放不下行灯」。
3. **点亮障子**：灯座上有灯 → 它列出的障子亮起（暖色发光纸面），纸上显出障子背后 `depth`（缺省 4 m）以内的**门框轮廓**（空心框）和**箱子轮廓**（实心剪影）。轮廓每帧按实时状态投影：箱子被推、房间转动都会跟着变。灯被拿走 → 障子熄灭、轮廓消失。
4. **发现**：亮着的障子上某扇门的轮廓在准星下停留 0.3 s → 那扇门「已发现」（扫描器里标「障子」，日志 `source=shoji`），之后就能 CONNECT 过去。这是与隔窗注视并列的第二条发现来源。
5. 拿着灯可以走、跳、穿门（无缝穿门和要重定向的 Transitioning 穿门都行，灯跟着镜头走）、ROTATE、CONNECT。**拿着灯不能推箱子**：箱子像墙一样挡住，每次拿起后第一次推不动时 HUD 提示一次「拿着行灯推不动箱子」。

| 规则 | 定案 | 理由 |
|---|---|---|
| 地面放灯的位置 | 「对准地面 = 放在脚前」：准星射线在交互距离内打到**可站立的面**（法线与玩家 up 夹角 ≤ 30°）时，落点 = 命中点；命中点离身体轴不到 0.6 m 时沿视线水平方向推到 0.6 m 再向下找地面。落点要求：同一房间、不在箱子顶上、灯的体积（0.32 × 0.5 × 0.32 m）不与任何实体碰撞体（含玩家胶囊）重叠。lead 定 + 本文定（0.6 m、30°） | 放在准星处玩家看得见放到哪；推到 0.6 m 保证灯不会嵌进自己的胶囊 |
| 可旋转房间里的地面 | **这一版禁止**：可旋转 / 可缩放房间里只能放灯座（关卡数据里初始也不能放地上）。lead 定（2026-12-01，用户授权，派工单允许的降级） | 地上的灯要像箱子一样参与"旋转时认领 / 落下 / 停在新地板上"（`MovableBody` 那套：Stasis、认领、落地、出口盒挪动），等于再写一个箱子；灯座是壳的子物体，随壳转是免费的、确定的 |
| 灯座上的灯随壳转 | 灯座是房间壳（`InteractionPoints`）的子物体，灯放上后挂在灯座下，**跟壳一起转**；转完后灯仍在灯座上（可能在墙上），照常可拿 | §5.8「ROTATE 时行灯跟着房间壳转」 |
| 拿着灯时其他可交互物 | **只认灯座和地面**：拉铃、曲柄、开关等都不提示，要先放下灯（"一只手拿灯"）。本文定 | 交互键在拿灯时只有"放"这一个意思，不会误触别的机关；目前第 6 章没有需要边拿灯边操作的机关 |
| 灯本身的碰撞 | 放在灯座 / 地上的灯有一个小 BoxCollider（0.32 × 0.5 × 0.32 m）：挡人（高于台阶 0.3 m）、挡箱子、挡准星（这样才能对准它拿起）、**挡光束**（同任何实体小物件）。拿在手里时关掉。本文定 | 交互射线只认非 trigger 碰撞体；挡光只在灯恰好放在光路上时发生，和箱子一样可读 |
| 同一障子被多个灯座列出 | 允许，任一灯座有灯就亮 | 数据更灵活，无额外规则 |
| 存档点时手里拿着灯 | **允许写**，读档时灯回到手里。lead 建议、本文采纳 | 存档点只在站稳时写；不允许写会让"拿着灯路过存档点"静默丢档，玩家看不出原因 |
| 拿起 / 放下与 Undo | 各压一个 Undo 点（`PushRestorePoint("lamp")`，不计步数）。lead 定 | 和 ⑥ 拉铃一样：世界状态变了，但不是"一步" |
| 轮廓的深度判定 | 目标（门洞矩形 / 箱子包围盒）沿障子法线方向在障子纸面之外的部分与 `(0, depth]` 相交，且正投影与纸面矩形相交 → 显示（裁到纸面内）；**不做遮挡**（隔着别的墙也照出来）；障子所在房间自己的门不显示。本文定 | 纸上的剪影是"灯把背后的东西投到纸上"的写意表现，不是真实透视；深度上限就是设计者控制"照多远"的唯一旋钮，求解器可以精确镜像 |
| 轮廓的形状 | 门 = 门洞矩形的正投影（空心框，线宽 0.08 m；侧对障子的门投成一条至少 0.08 m 宽的竖条 / 横条）；箱子 = 包围盒正投影（实心）。本文定 | 门框和箱子一眼区分（§5.7「哪边有门、哪边有箱子」） |
| 发现的瞄准 | 准星射线（≤ 12 m）的最近实体命中是**亮着的**障子纸面，命中点落在某个门轮廓矩形内（外扩 0.15 m），且该门未发现、未隐藏（ch5 concealed）→ 计时 0.3 s；准星移开清零。本文定（0.3 s 同 `SocketGazeDiscovery.DwellSeconds`） | 和隔窗注视同一手感 |

### 7.2 最小沙盒 `Sandbox_SnowInn_Shoji_01`（不进 `Chapters.json`；风格见 §7.9）
- **A 客房**（8×4×8，封顶，重力 −Y）：出生点 (0, 0, −1) 朝北。地上一盏行灯 `Lamp_1`（(−1.5, 0, −2)）和一只箱子 `Box_A_1`（(−2, 0, 1.5)，测“拿着灯推不动”）。东墙障子 `Shoji_A_E`（宽 3、高 2.6、`behind: Room_B`）+ 灯座 `LS_A_E`（(2.9, 0, −2.4)）；北墙障子 `Shoji_A_N`（`offset 1`、`behind: Room_C`）+ 灯座 `LS_A_N`（(−1.6, 0, 2.9)）。南墙红门 `Socket_A_01`；西墙 Fixed 门 `Socket_A_02` 通 R。**没有窗**。
- **B 隔间**（6×4×6，在 A 东边、两墙外表面之间留 1 m 缝）：西墙红门 `Socket_B_01`（门框在 B 西墙中心面，正对 `Shoji_A_E` 背后 1.125 m）；EXIT 垫在 B。B 没有别的门。
- **C 储藏间**（6×4×6，在 A 北边、同样留 1 m 缝）：靠南墙一只箱子 `Box_C_1`，没有门（只用来被照）。
- **R 转间**（8 m 立方体，轴 Z，远处）：东墙 Fixed 门 `Socket_R_01` ↔ `Socket_A_02`；灯座 `LS_R_1`（不点亮任何障子，只是托架），用来测"灯座上的灯随壳转"和"拿着灯 ROTATE / 拿着灯走 Transitioning 穿门"（R 绕 Z 转 −90° 后 `R_01` 变成地板舱口，从它掉回 A 的墙门 = 不兼容穿越）。
- **主解**：拿起行灯 → 放上 `LS_A_E` → `Shoji_A_E` 亮起、显出 `B_01` 的门框 → 准星对准门框轮廓 0.3 s → `B_01` 已发现 → CONNECT `A_01 → B_01` → 穿过 `A_01` 到 B → EXIT。
- **错误灯座**：放上 `LS_A_N` → `Shoji_A_N` 亮起，照出的是 `Box_C_1` 的剪影，不是门；CONNECT 找不到目标（`B_01` 未发现）。
- **对照**：不用灯 → `B_01` 永远发现不了（没有窗、进不去 B），关卡无解（求解器 `--forbid lamp`、`--forbid lamp:LS_A_E` 都无解）。

### 7.3 数据（关卡 JSON，全部是房间级数组）
```json
"lamps": [ { "id": "Lamp_1", "position": { "x": -1.5, "y": 0, "z": -2 }, "yaw": 0 } ],   // 或 "socket": "LS_A_E"
"lampSockets": [ { "id": "LS_A_E", "position": { "x": 2.9, "y": 0, "z": -2.4 }, "shoji": [ "Shoji_A_E" ] } ],
"shoji": [ { "id": "Shoji_A_E", "wall": "East", "offset": 0, "elevation": 0, "width": 3, "height": 2.6,
             "depth": 4, "behind": "Room_B" } ]
```
| 字段 | 缺省 | 说明 |
|---|---|---|
| `lamps[].id` | 必填 | 全关唯一（与灯座、障子 id 也不能重名） |
| `lamps[].socket` | 空 | 初始放在这个灯座上（任何房间的灯座）；与 `position` 二选一 |
| `lamps[].position` | — | 初始放在本房间地面（房间局部，`y` 必须为 0） |
| `lamps[].yaw` | 0 | 地面上的朝向（度，绕 +Y） |
| `lampSockets[].id` | 必填 | 全关唯一 |
| `lampSockets[].position` | 必填 | 房间局部的地面点（`y` = 0），灯座台面 0.5 × 0.5 m、高 0.15 m |
| `lampSockets[].shoji` | 空 | 灯座有灯时点亮的障子 id，必须是**本房间**的障子；空 = 只是托架 |
| `shoji[].id` | 必填 | 全关唯一 |
| `shoji[].wall` | 必填 | `North` / `South` / `East` / `West`（贴在这面墙的**内表面**，向室内凸 0.04 m） |
| `offset` | 0 | 沿墙测量，同门：North/South 沿 +X，East/West 沿 +Z（纸面中心） |
| `elevation` | 0 | 纸面下沿离地高度 |
| `width` / `height` | 3 / 2.6 | 纸面尺寸，各 ≥ 0.5 |
| `depth` | 4 | 照多深（m，从纸面向墙外量），范围 [0.5, 12] |
| `behind` | 必填 | 障子背后那间房（写明它和隔壁的关系；校验它确实在照射范围里） |

校验（`LevelLayout.ValidateShoji`，`LevelLayoutCh6Shoji.cs`；消息形如 `Level 'Sandbox_SnowInn_Shoji_01' room 'Room_A' shoji 'Shoji_A_E': …`，灯座 / 灯分别写 `lamp socket '…'` / `lamp '…'`）：
- id 必填；灯、灯座、障子三类 id 合起来全关唯一。
- **障子**：房间不可旋转、不可缩放；`wall` 只能是四面墙；`width`、`height` ≥ 0.5；纸面完全在墙面内（`|offset| + width/2 ≤ 墙长/2`，`elevation ≥ 0`，`elevation + height ≤ 墙高`）；不与同墙的门（门洞外扩门框 0.15 m）、窗、别的障子重叠；`depth` ∈ [0.5, 12]；`behind` 是另一间存在的房间，且它的室内盒与照射体（纸面矩形沿墙外法线拉伸 `depth`，**起点是纸面**，即墙的内表面；所以 `depth` 要算上墙厚和两房之间的缝）相交。
- **灯座**：房间不可缩放、重力 −Y；`position.y` = 0；台面离墙 ≥ 0.1 m；不与 Block / 托盘 / 传感器、门触发区、石灯（⑥）、别的灯座重叠；`shoji` 里的每个 id 都是本房间的障子（不可重复）；可旋转房间里的灯座 `shoji` 必须为空（障子不能在可旋转房间里）。
- **灯**：`socket` 与 `position` 恰好一个；`socket` 必须存在，且每个灯座最多一盏初始灯；`position` 的房间不可旋转、不可缩放、重力 −Y，`y` = 0，灯的底面（0.32 m 见方）离墙 ≥ 0.2 m，不与 Block / 托盘 / 传感器、门触发区、石灯、灯座重叠。
- 不加 `abilities` 字段（拿灯是交互，不是新动词）。
- `JsonUtility` 分不清“没写 `position`”和“写了 (0, 0, 0)”，所以 `LevelJsonKeys.MarkLampPositions` 先按原文标记每盏灯有没有写 `position`（`LampLayout.positionWritten`），再做“二选一”校验。

### 7.4 运行时
| 文件 | 新 / 改 | 内容 |
|---|---|---|
| `Rooms/LevelLayoutCh6Shoji.cs` | 新 | `LampLayout`、`LampSocketLayout`、`ShojiLayout`、`ValidateShoji`、几何辅助（纸面位姿、照射体）、`HasShoji` |
| `Rooms/LevelLayout.cs` / `LevelLayoutCh6.cs` / `LevelJsonKeys.cs` | 改（各几行） | `RoomLayout.lamps / lampSockets / shoji`；`HasCh6Data`；`MarkLampPositions`（§7.3）；键表（`lamps`：`id / socket / position / yaw`；`lampSockets`：`id / position / shoji`；`shoji`：`id / wall / offset / elevation / width / height / depth / behind`） |
| `Puzzles/ShojiRules.cs` | 新，纯逻辑 | `LampLocation`（手里 / 灯座 / 地面 + 房间局部位姿）；`ShojiOutlineMath`（门洞矩形 / 箱子包围盒 → 纸面矩形，深度判定，裁剪，命中哪个门轮廓）；`LampPlacementMath`（法线判定、推到 0.6 m、拒绝原因） |
| `Puzzles/ShojiSystem.cs` | 新，场景对象 `Shoji` | 所有灯 / 灯座 / 障子的状态；拿起 / 放下（实现 `IInteractionOverride`，挂到玩家的 `InteractionController.Override`）；每帧给亮着的障子算轮廓；障子注视发现；拿灯时 `MovableBody.PlayerPushBlocked`；四个状态出口；日志 §7.4.1 |
| `Puzzles/ShojiLamp.cs`、`Puzzles/LampSocket.cs`、`Puzzles/ShojiPanel.cs` | 新（MonoBehaviour 各占一个同名文件，否则场景里序列化成丢失脚本） | 行灯（`IInteractable`：「拿起行灯」）；灯座（`IInteractable`：拿灯时「放上灯座」，空手且有灯时「拿起行灯」）；障子纸面碰撞体上的标记（id） |
| `Puzzles/GreyboxShojiPresenter.cs` | 新 | 灰盒：亮 = 暖色 Unlit 纸面 + 背光点光源；轮廓 = 纸面前 1 mm 的深色四条边（门）/ 深色实心片（箱子）；发现时轮廓闪一下 |
| `Player/InteractionController.cs` | 改（共享，**小风险**） | 新属性 `Override`（`IInteractionOverride`，缺省 null）：非 null 时 Probe 把"最近命中 + 它上面的 IInteractable"交给它决定目标。null 时代码路径不变 |
| `Puzzles/MovableBody.cs` | 改（共享，**小风险**） | 静态 `PlayerPushBlocked`（缺省 false）+ 静态事件 `PlayerPushRefused`：为 true 时 `TryPush` 直接返回 0（`PlayerMotor` 照常把位移截到 0 → 箱子像墙）。**不改 `PlayerMotor`**。场景卸载时由 `ShojiSystem.OnDisable` 复位 |
| `Rooms/RoomGraphManager.cs` | 改（共享，小） | 发现来源：`DiscoverFrom(socketId, DiscoverySource)`、`SourceOf(socketId)`、事件 `DiscoveredFrom`；非 `Visit` 来源写日志 `[Playtest] discover level= socket= source=` |
| `Rooms/DiscoverySource.cs` | 新 | `enum DiscoverySource { Visit, Window, Shoji }`（③ 加 `Reflection`） |
| `Rooms/SocketGazeDiscovery.cs` | 改（一行） | `graph.Graph.Discover(id)` → `graph.DiscoverFrom(id, DiscoverySource.Window)`（返回值、事件、日志 `[Discovery] Saw` 都不变） |
| `UI/ScannerView.cs` | 改（小） | "其他已发现"列表里，来源是障子的门后面加「(障子)」；来源是房间 / 窗时与原来逐字相同 |
| `UI/HUDController.cs` | 改（小） | 障子发现走原来的"已发现"提示（`toast.discovered` + DoorSpotted / RedDoorSpotted 提示）；灯的两种拒绝提示 |
| `Puzzles/PuzzleDirector.cs` | 改（共享，**风险**） | Reset → `ShojiSystem.ResetAll()`；区域重置 → 家在本区的灯回初始位置；Undo → `RestoreState(point.Lamps)`；读档 → `ApplySaved` |
| `Puzzles/UndoHistory.cs` | 改（一行） | `RestorePoint.Lamps`（null = 关卡没有灯） |
| `Puzzles/WorldSnapshot.cs` | 改（共享，**风险**） | 加法字段 `lamps`（每盏：`id`、`at` = `hand / socket / floor`、`socket`、`roomId`、`position`、`yaw`），**版本仍是 4**；旧档没有这个字段 = 关卡初始位置；`ValidateMechanics` 检查 id、灯座、房间 |
| `Puzzles/CheckpointDirector.cs` | 改（一行） | 写档时 `RecordLamps`；**`Busy` 不改**（拿着灯也可以写，§7.1） |
| `Puzzles/StuckSolver.cs` / `StuckDetector.cs` | **不改** | `StuckSolver` 本来就忽略发现（上估：红门可连任何同型红门）；灯只影响发现，所以"灯可以去任何可达灯座"已被覆盖 |
| `Editor/LevelGameplayBuilder.Ch6Shoji.cs` | 新 partial | 障子（`InteractionPoints/Shoji_<id>`：BoxCollider + `ShojiPanel` + 子渲染器 `_Paper` / `_Frame*`）、灯座（`InteractionPoints/LampSocket_<id>`：BoxCollider + `LampSocket` + `_Stand`）、行灯（`Lamp_<id>`：BoxCollider + `ShojiLamp` + `_Base` / `_Paper` / `_Top` / `_Handle` + 点光源）、场景对象 `Shoji`；只在关卡有这些数据时，旧场景字节不变 |
| `Editor/LevelGameplayBuilder.cs` | 改（一行） | 调用 `BuildCh6Shoji` |
| `Resources/UiStrings.json` | 改 | `verb.lampPickUp`「拿起行灯 / PICK UP LANTERN」、`verb.lampPutDown`「放下行灯 / PUT DOWN LANTERN」、`verb.lampSocket`「放上灯座 / SET ON STAND」、`toast.lampNoPush`、`toast.lampNoRoom`、`scanner.source.shoji`（新字已重建字体子集） |
| `Puzzles/SandboxSnowInnShojiAutoplay.cs`、`LevelAutoplays.cs` | 新 / 改（一行） | 自动通关 |

#### 7.4.1 试玩日志
`[Playtest] shoji level= lamp= event=pickup from=socket:LS|floor:Room` / `event=place to=socket:LS|floor:Room` / `event=place_rejected reason=NoFloor|OnBox|Blocked|RotatableRoom|OtherRoom` / `event=push_refused` / `shoji= event=lit|dark outlines=N` / `shoji= event=discover socket=`；发现本身另有 `[Playtest] discover level= socket= source=shoji`。

#### 7.4.2 表现接口
```csharp
public interface IShojiPresenter
{
    void SetLit(string shojiId, bool lit);                                     // 灯座放上 / 拿走（以及 Reset、Undo、读档）
    void SetOutlines(string shojiId, IReadOnlyList<ShojiOutline> outlines);    // 轮廓变了才调（纸面局部坐标，米）
    void Discovered(string shojiId, string socketId);                          // 某个门轮廓刚被注视发现
}
```
`ShojiOutline`：`Kind`（`Door` / `Box`）、`TargetId`（socketId / 箱子 id）、`Rect`（纸面局部：原点 = 纸面中心，u 向右（从室内看）、v 向上）、`Distance`（离纸面最近的深度，美术可按它做浓淡）。纸面在世界里的位姿由 `ShojiSystem.PanelTransform(id)` 给。`ShojiSystem.Presenter` 可替换，缺省 `GreyboxShojiPresenter`（运行时找不到别的就用它）。行灯、灯座的外观是生成器建的普通渲染器（同名规则同 §6 的石灯），美术线可以直接换网格。

### 7.5 与其他机制、边界情况
| 情况 | 规则 |
|---|---|
| ROTATE | 拿着灯照常转；灯座上的灯随壳转；障子所在房间不可旋转（校验）；**背后**的房间可以转，轮廓实时跟着变；可旋转房间里不能把灯放地上 |
| CONNECT | 拿着灯照常；障子只负责"发现"，连接规则不变 |
| 穿门 | 拿着灯照常穿（灯是镜头的子物体，无缝穿门和 Transitioning 都只是挪玩家）；出口盒占用判定不变（手里的灯没有碰撞体） |
| 箱子 | 拿着灯推不动（§7.1）；地上 / 灯座上的灯挡箱子；箱子不能压在灯上（灯有碰撞体） |
| 光束 | 放着的灯挡光（同小物件）；手里的不挡；障子在墙面上，墙本来就挡光 |
| 掉出地图重生 | 灯留在手里 |
| Reset Puzzle | 所有灯回初始位置（手里的也回去），障子按初始灯座重新亮 / 灭 |
| 区域重置 | 初始位置在本区（灯座所在房间 / 地面房间属于本区）的灯回初始位置，**即使它此刻在别的区或在手里**（同箱子的"家"规则） |
| Undo | 拿起、放下各压一个 Undo 点；别的 Undo 点按当时的灯位恢复 |
| 存档点 | 允许在手里拿灯时写；读档时灯位（手里 / 灯座 / 地面）原样恢复；旧档没有 `lamps` = 初始位置 |
| 区域 | 灯不受区域限制，可以带到别的区 |
| 发现被 Undo / Reset 撤销 | 发现状态随 RoomGraph 快照恢复；障子来源记录只在门"当前已发现"时读出 |
| 求解器 | §7.6 |
| 困死判定 | 不改（§7.4 表） |

### 7.6 求解器（`Tools/LevelSolver/ch6_model.py`）
`Ch6Model` 在关卡有 `lamps` / `lampSockets` / `shoji` 时也启用；状态加 `lamps`（按灯 id 排序的位置元组：`'hand'` / `'socket:<灯座>'` / `'floor:<房间>'`）。动作（房间抽象）：`('lamp-take', 灯)`：灯在当前房间的灯座或地上、手里没灯；`('lamp-set', 灯, 灯座)`：手里有灯、灯座在当前房间且空；`('lamp-drop', 灯, 房间)`：手里有灯、当前房间不可旋转 / 缩放、重力 −Y。每步之后"照明"：玩家所在房间里有灯的灯座 → 它的障子照出的门（与 C# 同一几何：当前位姿下的门洞矩形、深度、投影相交）全部加入 `discovered`。`check_ch6_shoji.py` 镜像 §7.3 的校验（报错文本相同）。`--forbid lamp`（禁止所有灯动作）/ `--forbid lamp:<灯座或灯>`（禁止涉及这个灯座 / 这盏灯的动作）。沙盒：最短 4 步 `lamp-take Lamp_1 | lamp-set Lamp_1 LS_A_E | connect A_01 B_01 | traverse A_01->B_01`；`--forbid lamp`、`lamp:LS_A_E`、`lamp:Lamp_1` 都无解；`lamp:LS_A_N` 仍有解。

### 7.7 测试
- EditMode `ShojiRulesTests`：门 / 箱子投影（正对、左右方向、侧对成竖条、裁剪、深度上下限、在纸面内侧不算）、命中门轮廓（外扩 0.15、只认门、最小的赢）、轮廓相同判定、地面放置（法线 ≤ 30°、推到 0.6 m）、`LampLocation` 相等与日志形式（自房间的门不算、各拒绝原因在 PlayMode 里测）；`Ch6ShojiValidationTests`：每条校验一正一反（消息含关卡 id + 房间 id + 条目 id），未知键点名；旧关卡 JSON 全部仍能解析；`Ch6ShojiSnapshotTests`：`lamps` 往返、旧档无字段、坏数据报错。
- PlayMode `SandboxSnowInnShojiPlayTests`：主解（按键拿灯 → 放灯座 → 注视轮廓发现 → CONNECT → EXIT）；错误灯座照出箱子且不发现、CONNECT 不给目标；箱子移动后轮廓跟着动；拿走灯后障子熄灭；拿着灯无缝穿门；拿着灯 ROTATE；灯在灯座上随壳转；拿着灯走 Transitioning 穿门；Reset；Undo（拿起 / 放下）；读档（手里 / 灯座）；拿灯推箱子被拒 + 提示；地面放灯与拒绝；隔窗注视原有行为（`Level_03_Connection` 隔窗发现，来源 = Window，扫描器没有「(障子)」；原有 `SocketGazeDiscovery` 相关测试保持绿）；自动通关。
- 自动通关：`SandboxSnowInnShojiAutoplay`（`-level Sandbox_SnowInn_Shoji_01 -autoplay`，Development 构建）。
- 求解器：`tests/test_ch6_shoji.py`（主解、`--forbid lamp` / `lamp:LS_A_E` 无解、`lamp:LS_A_N` 仍有解、照明几何、校验镜像）。

### 7.8 给 ④ / ③ 的扩展点
- **发现来源**：新的发现路径调用 `RoomGraphManager.DiscoverFrom(socketId, DiscoverySource.X)`，在 `DiscoverySource` 里加一个值（③ 倒影 = `Reflection`），扫描器在 `ScannerView.SourceNote` 里加一行文案键即可；日志自动带 `source=`。不要直接调 `RoomGraph.Discover`。
- **"玩法代按 / 代拿"**：拿着东西时禁止推箱子走 `MovableBody.PlayerPushBlocked`（静态，谁设谁复位）；④ 的雪斗如果也能拿，应复用 `ShojiSystem` 的携带模式（`InteractionController.Override` + 镜头子物体 + 关碰撞体），但先把"手里只能有一件东西"提成共享的 `PlayerHands`（现在只有灯一种，所以没提）。
- **交互覆盖**：`InteractionController.Override` 同一时间只有一个持有者（`ShojiSystem` 拿灯时设、放下时清）；第二个机制要用时改成栈，不要互相覆盖。
- **presenter**：`IShojiPresenter` 与 `IFootprintPresenter` 同一模式；③ 的水面倒影要"在某个面上显示别处的门"，可以参考 `ShojiOutlineMath` 的"门洞矩形 → 面上矩形"投影和 `FindDoorAt` 的命中，但写自己的接口。
- **状态的四个出口**：`ShojiSystem` 同 Steam / Footprints 实现了 `ResetAll / ResetZone / CaptureState+RestoreState / CaptureSaved+ApplySaved`，`PuzzleDirector` 按 Steam → Footprints → Shoji 的顺序调用（灯在房间壳恢复之后，灯座上的灯随壳的姿态）。

### 7.9 风格
`SnowInn_v1` 风格类在 ch6-art 线上，main 上还没有；本沙盒和 ⑥ 沙盒一样**不登记** `LevelStyles.json`（走缺省 Greybox），等 ch6-art 合并后与 ⑥ 沙盒一起登记。灰盒外观全部在 `IShojiPresenter` 和生成器的同名渲染器后面，不碰 `Art/**`、`Scripts/Rendering/**`。

## 8.0 升降台（共享底座，④ 用、③ 复用）

④ 雪斗配重和 ③ 水位都要"能站上去、会动的面"。先单独做底座，②④ 的机制只负责**驱动它**。

### 8.0.1 规则（玩家视角）
- 升降台是一块实心的箱形台面，沿**一根房间轴**在若干**停靠位**之间匀速移动（缺省 1.0 m/s，起停各 0.25 s 缓动）。
- 站在上面的人、箱子跟着走，不打滑；上升时不会被弹起，下降时不会悬空。
- 在上升的台面上起跳，会继承台面的水平速度和**向上**速度（跳得更高）；从边上走下去不继承任何速度。
- **防夹**：再走一步就会把人或箱子夹在固定几何（天花板、梁、地面）和台面之间时，台面**原地等待**（灰盒：台面红色闪动；日志 `[Playtest] platform … event=blocked by=…`），障碍离开后自动继续。
- 台面属于房间壳，随 ROTATE 一起转；**台面移动中 ROTATE 被拒绝**（新拒绝原因，HUD「等升降台停下 / WAIT FOR THE PLATFORM TO STOP」）。站在台面上穿门照常（台面路径不能与门触发区重叠，台面本身永远不会穿门）。

### 8.0.2 「lead 定（2026-12-01，用户授权）」
- 由外部驱动：`MovingPlatform.SetTarget(stop)`。关卡数据里可以写 `drivenBy`（压板 / 感光板 id：激活 = 最后一个停靠位，未激活 = 停靠位 0，每帧按电平驱动）；④ 的雪斗用同一个电平规则（满 = 最后一停）。③ 自己决定怎么驱动。
- 只平移，不旋转台面。
- 防夹只看**玩家胶囊**和**箱子**（`MovableBody`）；台面对其他固定几何本来就由校验保证不会撞上。
- Undo 记录的是**当前偏移 + 目标停靠位**（2026-12-01 改，代码审查发现 1；lead 定（2026-12-01，用户授权））：恢复时台面回到撤销点那一刻的偏移、速度为 0，再继续驶向当时的目标；恢复本身不增加 `Travel`。乘客和台面来自同一时刻，所以半程撤销后乘客仍站在台面上原来的位置。（原来只记目标停靠位：台面瞬移到目的地，乘客却按半程的世界坐标回来，上行会嵌进台面，下行会悬空。）Reset、区域重置、读档仍然**瞬移**到对应停靠位，`WorldSnapshot` 格式不变。移动中算 Busy：不写检查点，不判困死。

### 8.0.3 数据（房间级 `platforms` 数组）
```json
"platforms": [
  { "id": "Plat_A_1", "center": { "x": -2.5, "y": 0, "z": 2.75 }, "size": { "x": 2.5, "y": 0.2, "z": 2.5 },
    "axis": "Y", "stops": [ 0, 1.4 ], "initialStop": 0, "speed": 1.0, "drivenBy": "Plate_P_1" }
]
```
- `center` 是偏移 0 时箱体**底面中心**（房间局部）；`size` 箱体尺寸；`axis` ∈ X / Y / Z（缺省 Y）；`stops` 沿 +轴的偏移，至少 2 个、严格递增（间隔 ≥ 0.05 m）；`initialStop` 缺省 0；`speed` ∈ [0.25, 4] m/s；`drivenBy` 可选。
- 校验（`Rooms/LevelLayoutCh6Platforms.cs`，Python 镜像 `check_ch6_snow.py`，报错点名关卡 / 房间 / 台面）：id 唯一；房间不可缩放；整条扫掠体积在房间内、不与任何 fixture、门触发区、同房间其他台面的扫掠体积"深度 > 1 mm"重叠（贴面允许）；`drivenBy` 必须是本关的压板或感光板，被驱动的台面恰好 2 个停靠位、从 0 开始，一个源只驱动一个台面；箱子初始位置不得与台面初始位置重叠。

### 8.0.4 运行时
- `Puzzles/MovingPlatform`（`[DefaultExecutionOrder(-100)]`，在玩家 0、箱子 10 之前）：`BoxCollider` + 运动学 `Rigidbody`，挂在 `RoomRoot/InteractionPoints/Platform_<id>`，随壳转。纯逻辑 `Puzzles/PlatformMotion`（速度 = `min(巡航, √(2a·剩余距离))`，每步变化 ≤ a·dt，到达或越过目标的那一步精确落在停靠位、速度 0）。壳在转（`IsBusy`）时不步进。
- 承载接口 `Puzzles/IMovingSurface`（`Travel`：世界系累计位移，单调；`Velocity`）+ 注册表 `MovingSurfaces`（没有任何台面时 `Of(collider)` 直接返回 null）。
- `Puzzles/PlatformSystem`（场景对象 `Platforms`，`[DefaultExecutionOrder(-110)]`）：接 `drivenBy`、Presenter、四个状态出口。外观接口 `IPlatformPresenter`（Attach / SetMoving / SetBlocked），灰盒 `GreyboxPlatformPresenter`（程序合成的低频嗡声；被挡时台面红闪）。
- **防夹**（`MovingPlatform.CrushSweep` → `CrushCheck`）：一步的位移按 `SweepStep` = 0.04 m 细分，每一小段的终点都查一次（2026-12-01，代码审查发现 2：原来只查终点，4 m/s、0.1 s 的长帧一步 0.4 m，会整个越过 0.2 m 的箱子）；0.04 m 小于最薄台面（0.1 m）的一半，所以任何台面 / 箱子 / 胶囊都不会被跳过。对每一小段位移 d，① 站在台面上的玩家（`PlayerMotor.GroundSurface == 台面`）把胶囊平移 d 后做 OverlapCapsule（半径减 2 mm），② 台面上的箱子同样做 OverlapBox，③ 台面本身平移 d 后与**不在台面上**的玩家胶囊 / 箱子求交；任何一项命中就 `Block()`（速度归零、原地等，这一帧一点也不动），每次进入被挡状态记一行日志，清除后恢复。
- **暂停与改目标**（2026-12-01，代码审查发现 3）：步长为 0（暂停、`timeScale` 0）的一步什么都不改，等待状态原样保留，恢复后不会重复计数、重复广播。在停靠位上第一步就被挡、随后目标被改回这个停靠位时，等待状态清除（`event=unblocked`、`BlockedChanged(false)`，外观停止红闪）。

### 8.0.5 `PlayerMotor` 的改动（共享运行时；P2 总原则"不改 PlayerMotor"在这里**有意破例**，lead 授权）
只加不改；关卡里没有台面时行为逐帧相同（`MovingSurfaces.Count == 0` → 承载路径整段跳过；没有新的序列化字段，所以旧场景、`PF_Player.prefab` 不变）：
1. `Simulate` 开头（转身对齐之后、穿透修正之前）：若上一步着地在一个 `IMovingSurface` 上，就把身体按 `Travel − 上次记录` 平移（只平移）。台面先于玩家步进，所以同一帧内跟上。
2. 起跳：若站在台面上，水平速度加上台面速度的水平分量，竖直速度加上台面向上分量（只取正值）。
3. 着地探测多返回一个碰撞体；本步结束时若着地，`GroundSurface = MovingSurfaces.Of(那个碰撞体)`，换表面时重置记录。`EnterStasis / ExitStasis / Teleport / Place` 清空承载。
4. 五条运动不变量都保持：承载是位置平移，不产生竖直速度（"地面接触不产生竖直速度"）；上升中的身体仍不算着地；穿透修正只改位置；判定着地的同一步贴地；空中接触不加上升速度。PlayMode 各加一项：站着不滑、上升不被弹起、下降每一步都着地、到站不抖。
`MovableBody` 同样加了 `GroundSurface` 和每步开头的承载平移（箱子随台面走）。

### 8.0.6 ROTATE
`RoomRotationTransaction` 的拒绝枚举末尾加 `PlatformMoving`（只追加，原顺序不变）：在占用者检查之后判断"本房间（壳的子物体）里有台面正在移动"，房间里没人时也判一次。HUD 文案键 `rotate.reject.platformMoving`（+ `.more`）。

### 8.0.7 Reset / Undo / 检查点
`PuzzleDirector` 的调用顺序：Steam → Footprints → Shoji → **Platforms → Snow**，都在箱子之前（箱子恢复时台面已经就位）。`UndoHistory.RestorePoint.Platforms`（id → `PlatformSystem.Pose`：偏移 + 目标停靠位，见 §8.0.2）；`SnowSystem.RestoreState` 之后的 `SyncBuckets` 和 `WaterSystem` 的浮台按恢复的状态重设目标，与撤销点记下的目标一致；`WorldSnapshot.platforms`（`{id, roomId, stop}`，仍是 v4，旧档 = 初始停靠位）；`CheckpointDirector.Busy` 与 `StuckDetector.Busy` 加 `PlatformSystem.AnyMoving`。

### 8.0.8 沙盒 `Sandbox_Platform_01`（不进 `Chapters.json`，灰盒）
房间 P（12×5×12）：北边 1.6 m 台阶（高于 1.0 m 跳跃上限）上是 EXIT；`Plat_P_1`（3×0.2×3.5，0 → 1.4 m，由西南的压板 `Plate_P_1` 驱动）；它南边一块 0.9 m 的踏步；0.4 m 箱子 `Box_P_1`（小到不能当台阶：放在地上或台面上都够不到 1.6 m）。主解：把箱子推上压板 → 台面升起 → 上踏步 → 跳上升起的台面 → 往北走上台阶。另有不受驱动的 `Plat_P_2`（0 → 1.6 m）在一根底面 3.2 m 的横梁下，测"人被夹"和"箱子被压"；西侧可旋转立方体 R 里有 `Plat_R_1`，测 ROTATE 拒绝。

### 8.0.9 测试
- EditMode `PlatformMotionTests`（缓动、精确到站、不超速、到站不抖、大步长、半路反向、被挡等待后继续、瞬移）；校验与快照见 §8.8。
- PlayMode `SandboxPlatformPlayTests`：上升（每帧着地、不滑、不弹、到站不抖）、箱子随台面上下、下降（每帧着地）后走下来不再承载、从上升台面起跳继承速度、梁下夹人等待并恢复、下降压箱等待并恢复、ROTATE 拒绝后随壳转、Reset / Undo / 检查点、自动通关 `SandboxPlatformAutoplay`。

### 8.0.10 已知限制
- 站在"台面上的箱子"上的玩家**不被承载**（玩家的表面是箱子，不是台面；箱子的防夹会把上升挡住）。③ 如需叠放，要让 `MovableBody` 也实现 `IMovingSurface`。
- 防夹只防"台面把人 / 箱子压进固定几何"；台面侧面把人推开（水平轴台面）目前也按"挡住就等"处理，不推人。
- 以下来自 2026-12-01 代码审查（`Documentation/Reports/Review_Ch6_Platforms_2026-12-01.md`），**只做了代码阅读，没有实测**，这次没有修：
  - 发现 4（中）：玩家和箱子同站一块水平移动的台面时，台面（−100）先动，玩家（0）先跟上，箱子（10）后跟上；玩家这一步的碰撞查询看到的是箱子的旧位置。两者贴近、台面朝箱子方向移动时，可能出现一帧错误的去穿透 / 推箱。
  - 发现 5（中）：到站时间和起跳继承的速度随帧率变化（同一台面 15 / 60 / 240 fps 到站约 1.53 / 1.60 / 1.62 s，起跳读的是帧末速度）；超过 0.1 s 的帧，台面和玩家丢掉多出的时间，雪斗却按原始 dt 装雪。
  - 发现 6（低）：雪斗和压板读的是台面 / 压板上一帧的状态，斗和绳的外观比台面晚一帧。
  - 发现 7（低）：雪系统在什么都没变时每帧仍重新分配流向集合和列表。
  - 不为这些改 `PlayerMotor` 或执行顺序。
- 被挡后会**往前挪几下**（2026-12-01 写暂停测试时实测，`Sandbox_Platform_01` 的 `Plat_P_2` 下降压到 0.4 m 箱子：被挡于偏移 0.42 → 恢复 → 0.41 → 恢复 → 0.40 → 停住）：被挡时速度归零，下一帧从 0 缓起的第一小步还塞得进剩下的间隙，于是"恢复 / 被挡"交替几次，每次都记一次 `BlockCount`、广播一次 `BlockedChanged`，外观红闪会断续几帧，约 0.5 s 内停稳。与暂停无关，没有修；要修可以给"恢复"加一点余量（只有前方空出 ≥ 2 cm 才恢复）。

## 8. 积雪配重（④）

### 8.1 规则（玩家视角）
- 屋檐的**积雪口**挂在一扇门上（雪源）。雪源门连到别处时，雪从对面那扇门"落出来"，进入那个房间。
- 雪**只往下落**（见 §8.2 的表）。
- 吊在天花板滑轮上的**木雪斗**接住从它头顶（指定的门）落下的雪，匀速装满（缺省 3 s 到红色刻度线）。到线时雪斗下沉，绳子另一头把同房间的**升降台**拉到上停靠位。
- **雪停了**（连接断开 / 改连别处）：斗里的雪留着，升起的台面也留在上面。
- **拉绳**（悬挂的把手，交互）：倒空雪斗，台面下降（带着站在上面的人；防夹照常）。只有斗里有雪时才能拉。若雪还在落，雪斗会重新装满、台面再升。
- Reset 恢复初始（空斗、台面在下）。

### 8.2 流动规则（与 ① 蒸汽对照）
| | ① 蒸汽 | ④ 雪 |
|---|---|---|
| 源 | 门上的 `steam: true` | 房间级 `snowSources[{id, socket}]` |
| 一跳 | 源门的**开着的**伙伴门（已连接、两端启用、两端供电），不再往下传 | 同左 |
| 方向 | 不限 | **墙门 → 墙门**，或**地面舱口 → 天花板舱口**（按实时 `DoorFrame.Category` 判，房间转了也对） |
| 不允许 | — | 源门是天花板舱口（雪会往上走）；出口是地面舱口 |
| 作用 | 出口门在某块冰的 `meltFrom` 里 → 持续 meltSeconds 后融化（断了清零） | 出口门在某个雪斗的 `from` 里 → 斗按 fillSeconds 匀速装（断了**保留**） |

「lead 定」简化：只做"同层墙门之间"和"地面舱口 → 下方房间的天花板舱口"两种，不做斜向、不做连续多跳。
**泛化**：一跳流动抽成纯逻辑 `Puzzles/ConnectionFlow.Exits(sources, openPartnerOf, admits)`；`SteamMeltRules.Refresh` 改为调用它（`admits = null`），语义与原来逐行相同（`SteamMeltRulesTests` 全绿），所以没有另写一份。

### 8.3 数据
```json
"snowSources": [ { "id": "Snow_E_1", "socket": "Socket_E_01" } ],
"snowBuckets": [ { "id": "Bucket_A_1", "position": { "x": -2.5, "y": 3.6, "z": -2.5 }, "from": [ "Socket_A_01" ],
                   "fillSeconds": 3, "platform": "Plat_A_1", "lever": { "x": -4.4, "y": 2.9, "z": 2.75 } } ]
```
- `snowSources`：`socket` 是本房间的门（Fixed 或 Reconfigurable，不是剪口 / 折痕，不是蒸汽门，不隐藏，不是天花板舱口，一扇门只挂一个雪源）；房间不可旋转 / 缩放、重力 −Y。
- `snowBuckets`：`position` 是空斗的**底面中心**（房间局部；斗 0.8×0.7×0.8，满了再低 0.8 m，最低底面必须 ≥ 2.0 m，斗没有碰撞体）；`from` 是本房间的门，每扇都必须**可能**得到雪（某个雪源经初始连接、或两端都是同型 Reconfigurable 红门且同区，并满足 §8.2 的方向）；`fillSeconds` ∈ [0.5, 30]；`platform` 是**同房间**、不受 `drivenBy` 驱动、恰好 2 个停靠位且从 0 开始的台面，一个台面只挂一个斗；`lever` 是拉绳把手中心（0.24 m 立方，底 ≥ 2.2 m，离墙 ≥ 0.2 m，不与 fixture 重叠，不在任何台面扫掠体积水平外扩 0.4 m、向上加 2 m 的范围内：永远不能当落脚点，从地面和升起的台面都够得到）。房间不可旋转 / 缩放、重力 −Y。
- 未知键报错点名关卡 id（`LevelJsonKeys` 的 `snowSources` / `snowBuckets` / `platforms`）。

### 8.4 运行时
- 纯逻辑 `Puzzles/SnowRules`：`Refresh(openPartnerOf, falls)`、`Tick(dt)`（被喂的斗 `fill += dt/fillSeconds`，到 1 锁存为满，满了不再装）、`Dump`、`Empty(filter)`、`Snapshot/Restore`。
- `Puzzles/SnowSystem`（场景对象 `Snow`，`[DefaultExecutionOrder(-110)]`）：每帧按实时图刷新落雪；只在 Playing 且没有房间在转时装雪；每帧按电平驱动台面（满 = 上停，否则停 0）。日志：`[Playtest] snow level= event=flow from= to= on=0|1`、`event=full bucket=`、`event=dump bucket= fill=`。
- `Puzzles/SnowLever`（`IInteractable`，`verb.dumpSnow`「拉绳倒雪 / PULL: DUMP THE SNOW」）：有雪时才可交互；拉一次 = 推一个 Undo 点 "dump"（不计步）+ 倒空。
- 外观接口 `ISnowPresenter`（SetFalling / SetBucket(fill, full, sink) / Dumped），灰盒 `GreyboxSnowPresenter`：雪源上空一直飘的细雪；出口门落雪粒子（天花板舱口整口落、墙门从门楣往里撒）；雪斗里的雪面随 fill 升到红线、到线红线变暖色 + 闷响；斗身随台面位置下沉（sink = 台面行程比例）；两根滑轮、横梁、三段绳（滑轮→斗、滑轮间、滑轮→台面挂钩）每帧跟随；倒雪时一团雪 + 呼声。音效全部程序合成。

### 8.5 与其他机制、边界情况
- 雪斗房间不可旋转，所以斗和台面不会被 ROTATE 打乱；雪源房间不可旋转。出口门所在的其他房间可以转：按实时类别判，转到不合规的方向雪就停。
- CONNECT 替换语义下，把雪源门改连别处 = 雪停，斗里的雪和升起的台面保留（这是"雪停了台面还在"的唯一方式）。
- 拉绳时有人在台面上：台面带人下降；有人 / 箱子在台面下方：防夹等待。
- 台面到上停的同时可以站上去离开；台面下降途中跳起来照常。

### 8.6 求解器
`Ch6Model` 在关卡有 `platforms` / `snowSources` / `snowBuckets` 时启用。状态加 `buckets`（已满的斗）。每步之后结算：雪源的开着的伙伴门满足方向表 → 对应 `from` 的斗满（不模拟 3 s）。动作 `('dump', 斗)`（玩家在斗的房间、斗满）→ 倒空，若雪还在落会在同一结算里重新满。台面位置：斗满或 `drivenBy` 激活 → 最后一停，否则 `initialStop`。

**高度的两套界线**（2026-12-01 改，Issue #69）：**≤ 1.0 m 是保证能上的高度，不是上不去的界线**。实测 1.40 m 能上、1.45 m 上不去（PlayMode，60 步/秒，4 种起跑距离；为什么能上 1.4 m 没有跟踪确认，其他帧率没测）。所以**要挡人的高差至少 1.6 m**。求解器按用途分开（`Ch6Model.set_bound`，`solve.analyze` 带 `--forbid` 时自动用宽界）：
- **保证界（求主解，缺省）**：终点底面高于 1.0 m 时，只有当终点房间有 Y 轴台面在当前停靠位的顶面 ≥ 终点高度 − 1.0 m 时才算到达（与原来相同）；`reach()` 每级最多爬 1.0 m，把手只用站立视点。
- **宽界（证明“禁掉就无解”）**：终点高度 ≤ `reach()` 才算到达。`reach()` 按可站立面的真实高度（地面、fixture 顶、台面在各停靠位的顶）逐级往上，每级 ≤ 1.45 m；台面最低一停够得到就算也能站到它当前那一停（可能是骑上去的）；房间里所有箱子的边长加进每级高度；天花板舱口正下方（开口外扩 1 m）的面算能落上去。忽略水平间隙，所以是高估。

旧的“只用 1.0 m”一套在 ④ 沙盒上证明不了任何东西：旧数据（台阶 1.6、低位台面顶 0.2）禁掉关键连接，宽界现在报**有解**；`tests/test_ch6_snow.py::test_old_ledge_is_no_proof_new_one_is` 锁住这一点。`--forbid dump[:BUCKET]`。`check_ch6_snow.py` 镜像 §8.0.3 / §8.3。
沙盒：最短 3 步（三条），例如 `traverse A_02->E_02 | traverse E_02->A_02 | connect A_01 E_01`；`--forbid connect:Socket_A_01:Socket_E_01`、`connect:Socket_E_01` 都无解。

### 8.7 沙盒 `Sandbox_SnowInn_Snow_01`（不进 `Chapters.json`，不登记 SnowInn 风格）
A（10×5×12）：北边 **2.0 m** 台阶上是 EXIT；台面 `Plat_A_1`（0 → **1.8 m**，顶面 0.2 → 2.0）。低位台面顶到台阶差 1.8 m，地面到台阶 2.0 m，都 ≥ 1.6 m（Issue #69：原来是 1.6 m 台阶、0 → 1.4 m，低位台面顶到台阶只差 1.4 m，按住前进连跳能直接上去）。房间里没有别的可站面（没有箱子，拉绳把手底 2.78 m，雪斗没有碰撞体；天花板舱口 `A_01` 的正下方是地面）。天花板红色舱口 `A_01` 正下方吊着 `Bucket_A_1`，拉绳在台面西侧。西门进屋檐 E（地面红色舱口 `E_01` = 积雪口），东门进储藏 D（天花板红色舱口 `D_01`，没有雪斗）。主解：去 E（发现 E_01）→ 回 A 站上台面 → CONNECT `A_01 → E_01` → 雪落进斗、3 s 到线 → 台面带人升到 2.0 m → EXIT。错误连接 `E_01 → D_01`：雪落进 D，什么都不发生。

### 8.8 测试
- EditMode `Ch6SnowTests`：一跳流动、方向表、装满速率与锁存、雪停保留、错误连接不装、倒空、快照往返与夹取、坏参数；两个沙盒解析；其他关卡都没有台面 / 雪；未知键点名关卡；雪源 / 雪斗 / 台面每条规则的反例；`WorldSnapshot.platforms / snowBuckets` 往返（仍 v4）与坏数据报错。
- PlayMode `SandboxSnowInnSnowPlayTests`：按键主解；不靠台面跳不上台阶；错误连接；断雪后台面留在上面 → 在台面上拉绳、带人下降（每帧着地）→ Undo 倒雪恢复；拉绳只在有雪时可用、从地面够得到；Reset 与检查点；自动通关 `SandboxSnowInnSnowAutoplay`。
- Python `tests/test_ch6_snow.py`。

### 8.9 给 ③（水位与倒影）的扩展点
- **台面**：直接用 `platforms` 数据 + `MovingPlatform`。③ 的水位驱动可以像雪斗一样每帧调用 `SetTarget(满 ? 上 : 下)`，或者多停靠位按水位选。不要另写承载：`IMovingSurface` 已接好玩家与箱子。若水面本身要能站（浮台），给它的碰撞体挂一个实现 `IMovingSurface` 的组件并 `MovingSurfaces.Register`。
- **流动**：水若也"沿连接流一跳"，调 `ConnectionFlow.Exits(sources, openPartnerOf, admits)`，自己给方向规则（例如水和雪一样只往下）。若要多跳（水往下一直流），在 `ConnectionFlow` 里加一个多跳版本，不要改 `Exits` 的一跳语义（① 和 ④ 依赖它）。
- **驱动台面的模式**：`drivenBy`（压板 / 感光板）和雪斗都是"每帧按电平设目标"；③ 照做即可，Reset / Undo / 读档时台面由 `PlatformSystem` 先恢复，驱动方再按自己的状态设目标（`PuzzleDirector` 顺序 Platforms → Snow，③ 接在 Snow 之后）。
- **求解器**：`ch6_model.platform_stop(state, pid)` 与 `goal_ok` 是唯一的"台面高度"入口；③ 加一种驱动只要在 `platform_stop` 里加分支。
- **presenter**：`IPlatformPresenter` 可选；③ 的水面另写 `IWaterPresenter`，不要并进 `ISnowPresenter`。
- **防夹**：`MovingPlatform.CrushCheck` 返回原因字符串（`rider:player` / `rider:box:<id>` / `player` / `box:<id>`）；③ 若有"水推人"之类的力，不走台面，另写。

---

## 9. 水位调拨与水面倒影（③）

标 **「lead 定（2026-12-01，用户授权）」** 的是 lead 给的规则；标 **「lead 定（用户授权）」** 的是做 ③ 时补定、lead 初审同意保留的（2026-12-01）。试玩后都可以改。

### 9.1 规则（玩家视角）
1. **调拨**（lead 定（2026-12-01，用户授权））：一个阀门管两个浴池的同一池水，两档「A 满 B 空 / A 空 B 满」。拧一次，水面匀速移动，缺省 4 s（`seconds`）。移动中再拧被拒绝，提示「水还在流，等它停下」。没有阀门管的池子永远是满的（lead 定（用户授权））。
2. **浮台**（lead 定（2026-12-01，用户授权））：浮台是 §8.0 的 `MovingPlatform`，水往这池来时 `SetTarget(1)`，离开时 `SetTarget(0)`。
3. **深水**（lead 定（2026-12-01，用户授权））：水深 > 0.6 m 时不可进入。两种做法里选**实体水体**：顶面在水面下 0.05 m 的碰撞体，只挡玩家和箱子，跟着水位走；≤ 0.6 m 时没有实体，可以涉水。
   - **为什么不选池边挡板**：挡板会挡住上下浮台的路，浮台正是要从池边跳上去的。
   - **“水面能站”的漏洞怎么堵**（lead 定（用户授权））：踩到水就在 0.4 s 内滑回最后一处干燥落脚点（Stasis + `Hold("deep_water")`，提示「水太深」），水面从来不能当地板。判定用 `GroundSurface`，再加 `Landed` / `Jumped` 事件，所以“落水同一帧又起跳”也抓得到。
   - **落脚点的条件**：着地；不在会被淹的高度；**脚心正下方有非水的实体**（胶囊圆底挂在池沿上不算，否则会把人送回池沿外）。在移动台面上的落脚点随台面走。没有落脚点就回出生点。
   - **箱子**：回到最后一次干燥、不在滑动、不在移动台面上、离边至少 2 cm 处有非水支撑的快照；没有快照就回初始位置。
4. **水位上升不淹人**（lead 定（用户授权））：下一步的实体水会碰到池里的玩家或箱子时，**整次调拨停住等待**，离开后继续。和 §8.0 防夹同一思路，但检查的是水的体积，没有复用 `CrushCheck`。浮台可能先到位，水还在等。
   - **等待中再拧阀门 = 把水退回去**（移动中仍然拒绝）。否则一只丢在池底的箱子会让阀门永远卡住。
5. **池底的门**（lead 定（2026-12-01，用户授权））：水深 > 0.05 m 时地面舱口被淹：可以发现，可以 CONNECT，但**两端都不能穿**（玩家和箱子都一样）；放干后正常。
6. **倒影发现**（lead 定（2026-12-01，用户授权））：进水口（开关）开着时水面有波纹，不能看倒影。池子满、静止、没有进水口在放水，持续 1.5 s 后水面平静。平静时准星对准水面，视线按镜面反射后继续，命中一扇未发现的门，持续 0.3 s → `DiscoverySource.Reflection`，扫描器显示「(倒影)」。只看玩家所在房间的池子（lead 定（用户授权））。
   - **遮挡与隔窗注视同一套规则**：整条折线至少穿过一块窗玻璃，碰到其他实体就不算。反射段从水面出发向上，水面以下的东西不参与。

### 9.2 数据（房间级数组，未知键报错点名关卡 id）
```json
"pools": [ { "id": "Pool_A", "center": {…}, "size": {…}, "fullLevel": 0.8, "floats": [ "Float_B" ] } ],
"poolValves": [ { "id": "Valve_H", "position": {…}, "pools": [ "Pool_A", "Pool_B" ], "full": "Pool_A", "seconds": 4 } ],
"poolInlets": [ { "id": "Inlet_A", "pool": "Pool_A", "position": {…}, "spout": {…}, "open": true } ]
```
- 三类 id 共用一个命名空间。房间不可旋转 / 缩放，重力 −Y。
- `pools`：`center` 是池底中心；每边 ≥ 1 m；0.6 < `fullLevel` ≤ 池深；在房间内，不与 fixture / 箱子 / 另一个池子 / 墙门触发区重叠。池里的地面舱口必须整个在池底，不能是折痕 / 剪口。出生点不能在水下。
- `floats`：同房间的 `platforms`，Y 轴、恰好 2 停且从 0 开始，不被 `drivenBy` 或雪斗驱动，一个浮台只属于一个池子，池子必须有阀门；起始停靠位与池子起始状态一致；停 0 时台面也要高出满水面 ≥ 0.1 m；停 1 时台底不高于满水面；速度 ≥ 行程 / `seconds`。
- `poolValves`：恰好 2 个不同的同房间池子，一个池子只归一个阀门；`seconds` ∈ [1, 30]，缺省 4。
- `poolInlets`：`spout` 在池子正上方、满水面以上；`open` 缺省 true。
- 阀门和开关的把手（0.36 m 立方）要在房间内，不与 fixture、池子、台面行程重叠。

### 9.3 运行时
- 纯逻辑 `Puzzles/WaterRules`（调拨状态机、等待 / 退回、平静计时、快照）、`Spatial/WaterReflection`（反射射线、虚拟眼睛）。
- `Puzzles/WaterSystem`（场景对象 `Water`，−110）：每帧移动实体水、给浮台设目标、标记被淹的门、送回玩家和箱子、找倒影。`PoolWater`（实体水，实现 `IMovingSurface`）、`PoolValve`、`PoolInlet`（`IInteractable`）。
- **实体水不挡视线、准星和光**：`PoolWater.Raycast` / `PoolWater.Is`。场景里没有实体水时，`PoolWater.Raycast` 就是原来的 `Physics.Raycast`。
- 表现 `IWaterPresenter`：`SetPool(id, level, fullLevel, rippling, calm)`、`SetInlet(id, open, level)`、`SetValve(id, progress)`。灰盒 `GreyboxWaterPresenter`：水面、池壁水线、波纹、水下深色；平静时用只读的 `PlanarMirror` + `NullSpace/SHD_School_Mirror` 做镜面。没有声音。
- 日志 `[Playtest] water level= event=valve|inlet|wait|resume|deep …`。

### 9.4 共享运行时的改动（`PlayerMotor` 没改）
- `RoomGraphManager`：`SetSubmerged` / `IsSubmerged`；`IsTraversable` 另外要求两端都没被淹。两端的膜都是实心，外观和没供电的门一样。图的恢复和 Reset 不清这个标志，它只归 `WaterSystem` 管。没有水池的关卡从不设置它。
- `SocketGazeDiscovery` 拆出 `FindOnRay` / `IsClear`，新增 `FindReflectedSocket`。隔窗规则的判定条件没变（至少一块玻璃、没有其他实体）。
- `DiscoverySource.Reflection` 及扫描器、HUD 的显示。
- **跳过实体水**：`SocketAim`、`InteractionController`、`PhysicsBeamWorld`、`SocketGazeDiscovery`、`ShojiSystem` 的视线、`HUDController` 的门提示。⑦ 的灯不能直接放在水面上（`NoFloor`）。
- 生成器 `LevelGameplayBuilder.Ch6Water.cs` 接在 Snow 之后，只有带水的关卡才建。

### 9.5 Reset / Undo / 存档点
- `WorldSnapshot` 加 `poolValves`（目标池、是否在移动、进度）和 `poolInlets`，**仍是 v4**，旧档读入为空 = 关卡初始状态。浮台位置在 §8.0 的 `platforms` 里。
- 拧阀门、开关进水口各压一个回退点，**不计步数**。`PuzzleDirector` 里水接在 Snow 之后、箱子之前。
- 恢复时保留真实的调拨进度，没走完的继续走；恢复后满水且没有进水的池子直接算平静。浮台：Undo 按 §8.0.8 回到回退点当时的位置（静止，继续驶向原目标），水位、浮台、乘客都来自同一时刻（`Undo_HalfwayTransfer_…` 测试）；Reset 和存档点仍瞬移到停靠位。
- 水在移动、在等待、或正在送回玩家，都算 `CheckpointDirector.Busy` / `StuckDetector.Busy`。Undo 不受 Busy 限制。

### 9.6 求解器（`Tools/LevelSolver/ch6_water.py`，校验镜像 `check_ch6_water.py`）
- 状态加 `valves` / `inlets`（偏离初始状态的集合），动作 `('valve', id)` / `('inlet', id)`，一次调拨 = 一步。`--forbid valve[:ID]`、`--forbid inlet[:ID]`。`platform_stop` 多一条“浮台跟着池子走”；被淹的门走 `is_sealed`（两端都不能过，仍可连接）；每次结算做一次倒影发现。
- **高度与把手**用 §8.6 的两套界线（与 ④ 同一个 `Ch6Model.reach`）：**≤ 1.0 m 是保证能上的高度，不是上不去的界线；挡人的高差至少 1.6 m**。主解用保证界：每级 ≤ 1.0 m，视点只在够得到的面上站立的眼高。证明无解用宽界：每级 ≤ `CLIMB` = **1.45 m**，视点可以在房间任何位置、最高到够得到的面 + 眼高 + 跳 1.15 m。1.45 是实测上不去的高度（PlayMode 探针，60 步/秒、4 种起跑距离：1.40 m 都上得去，1.45 m 都上不去；探针没留在仓库里，没测其他帧率）。
- 近似：忽略台面之间的水平间隙（高估），不记得在旧水位下到过哪里（低估），把手和倒影都是网格采样。所以**“没找到”只是证据，不是证明**，不能叫上估。

### 9.7 沙盒 `Sandbox_SnowInn_Water_01`（不进 `Chapters.json`，不登记风格）
房间 H（16×6×14）甲板高 0.9；西边 A 池，池底有红色舱口 `H_01`；东边 B 池里是 `Float_B`（顶面 0.9 → 1.6）；东北是 2.5 m 高的回廊，进水口开关 (7.4, 3.8, 6.6) 在回廊上，被 `Screen` 挡住。房间 U 在西墙外，门 `U_01` 只能隔着西墙低窗（高 0.85–1.35 m）从 A 池的倒影里看见。EXIT 在 U。

两条线串成一道题：**进水口在回廊上**（要 B 满才上得去）→ 关掉它以后 **A 要满且平静**才看得到倒影 → 连上以后 **A 要空**才能进舱口。

- **主解**：拧阀门（B 满，浮台升起）→ 甲板 → 浮台 → 回廊，关进水口 → 拧回（A 满）→ 1.5 s 后在倒影里发现 `U_01` → CONNECT `H_01 ↔ U_01`（门还在水下）→ 再拧阀门放空 A → 从舱口进 U。求解器输出 `valve | inlet | valve | connect | valve | traverse`；另一条解在连接前多拧一次阀门。禁掉 `valve`、`inlet` 或 `connect:Socket_H_01` 都无解。
- **错误路线**：① 不关进水口就看水面：有波纹，什么也看不到。② 先放空 A 再去看：池子空了，没有倒影。③ 连上以后不放水就想下去：门在水下，两端都不通，人踩到水被送回池边。三条都能继续玩下去，不会卡死。
- **两个旁路已堵**：
  - 回廊比甲板和**低位浮台**都高 1.6 m（> 1.45）。原来的低位浮台只差 1.4 m，玩家能直接跳上回廊。
  - 开关原来在 (7.4, 3.4, 6.6)、没有 `Screen`，求解器发现跳起来就能隔空够到，所以升高并加了挡板。
- **为什么用低窗，不用屋檐**：放空 A 后可以站到池底，从屋檐下面直接看到门；低窗挡得住。
- **灰盒可读性**（lead 初审）：有水池的房间里，每个 Block 的顶边加一圈 Navy 边线（`FixtureEdge_<id>`，只有渲染器、没有碰撞体，不改几何），回廊、甲板、池沿和象牙色墙面分得开。倒影好不好找等用户试玩。
- 自动通关 `SandboxSnowInnWaterAutoplay`。

### 9.8 测试
- EditMode `Ch6WaterTests`（12 项）：匀速、移动中拒绝、等待 / 恢复 / 退回、水深界线、平静 1.5 s、快照往返（含移动到一半）、反射数学、其他关卡都没有水、未知键点名关卡、数据反例、存档点往返（v4）与坏数据。
- PlayMode `SandboxSnowInnWaterPlayTests`（15 项）：按键拧阀门与拒绝；浮台载人升降；从甲板和低位浮台都跳不上回廊；从池底或低位浮台都操作不到进水口；深水送回（含连跳、落水同帧起跳）；箱子送回；水位上升等玩家、等箱子再退回；被淹的门能连不能穿；有波纹时不发现、平静后发现；`U_01` 只在平静的 A 池里看得见；Reset / Undo / 存档点；调拨到一半时的 Undo（水位、浮台、乘客同一时刻，旧代码上浮台跳到目标位 0.70 而不是 0.304，失败）；自动通关（主解）。隔窗和障子两种来源由各自原有的测试覆盖。
- Python `tests/test_ch6_water.py`（16 项），含两个旁路的回归。

### 9.9 已知限制
- 水面移动时，扫描器平面图仍按连接图画，被淹的连接可能显示成通的（只影响显示）。
- `StuckSolver` 不知道门被淹，只会少报、不会误报卡住。
- 倒影只认玩家所在房间的池子，不追踪多次反射。
- 灰盒没有水声，也没做水花。
- 求解器的高度界线已和 ④ 统一（§8.6 两套界线，Issue #69）。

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


**⑦ 暖光障子（2026-12-01，分支 `ch6-p2-shoji`，worktree `~/Dev/NullSpace-ch6-p2`）**

- 数据 + 校验：`Rooms/LevelLayoutCh6Shoji.cs`（`lamps`、`lampSockets`、`shoji`，三类 id 共用一个命名空间）；`LevelJsonKeys` 负责未知键报错，报错点名关卡、房间和条目，并提供 `MarkLampPositions`；Python 镜像在 `Tools/LevelSolver/check_ch6_shoji.py`，报错文本与 C# 一致。
- 纯逻辑：`Puzzles/ShojiRules.cs`，包括轮廓投影、命中哪个门轮廓、地面落点和 `LampLocation`。
- 运行时：
  - `ShojiSystem`（场景对象 `Shoji`）、`ShojiLamp`、`LampSocket`、`ShojiPanel`。MonoBehaviour 各占一个同名文件；最初三个类写在同一个文件里，灯座在场景里序列化成了丢失脚本，PlayMode 才暴露出来。
  - 外观接口 `IShojiPresenter`，灰盒实现 `GreyboxShojiPresenter`。
- 共享运行时（都是加开关或新路径，旧路径不变）：
  - `InteractionController.Override`：为 null 时逻辑与原来相同。
  - `MovableBody.PlayerPushBlocked` / `PlayerPushRefused`：`PlayerMotor` 没改。
  - `DiscoverySource` + `RoomGraphManager.DiscoverFrom / SourceOf`。`SocketGazeDiscovery` 改成调用 `DiscoverFrom(..., Window)`，行为不变，但多了一行 `[Playtest] discover … source=window` 日志。
  - `ScannerView` 对障子来源显示「(障子)」；`HUDController` 增加障子发现和两条拒绝提示。
  - `WorldSnapshot.lamps`（仍是 v4）、`UndoHistory.RestorePoint.Lamps`。
  - `PuzzleDirector` 的 Reset / 区域重置 / Undo / 读档，以及 `CheckpointDirector` 写档，都已接上灯。`CheckpointDirector.Busy` 和 `StuckSolver` 没改。
- 生成器：`Editor/LevelGameplayBuilder.Ch6Shoji.cs`。指纹：63 个旧场景前后逐字节相同，唯一的差异是新增的 `Sandbox_SnowInn_Shoji_01`。
- 求解器：
  - `ch6_model` 新增动作 `lamp-take / lamp-set / lamp-drop`，照明发现用与 C# 相同的投影；`--forbid lamp[:ID]`。
  - 沙盒最短 4 步：`lamp-take Lamp_1 | lamp-set Lamp_1 LS_A_E | connect A_01 B_01 | traverse A_01->B_01`。
  - `lamp`、`lamp:LS_A_E`、`lamp:Lamp_1` 都无解；`lamp:LS_A_N` 有解。
- 测试：
  - EditMode `ShojiRulesTests`、`Ch6ShojiValidationTests`、`Ch6ShojiSnapshotTests`：52 项。
  - PlayMode `SandboxSnowInnShojiPlayTests`：12 项。
  - Python `tests/test_ch6_shoji.py`：`test_ch6*` 合计 79 项。
  - 全量 `SHARDS=1 Tools/verify.sh play`：EditMode 4074/4074；PlayMode 734 过、0 失败、3 跳过。
- 截图：`Screenshots/ch6_p2_shoji/01_holding_lantern.png`、`02_lit_shoji_door_frame.png`、`03_wrong_stand_box.png`、`04_discovered.png`（在 Editor 里用探针摆状态后截取）。
- 已知：
  - 灰盒行灯拿在手里时占画面右下较大一块。
  - 灰盒障子的轮廓是纯色线框，美术线接 `IShojiPresenter` 时再做浓淡（`ShojiOutline.Distance`）。
  - “重定向穿门”的测试走的是 R 转 −90° 后从地板舱口掉回 A 墙门，这是 Transitioning 穿越，但重力始终是 −Y；真正改变玩家重力的穿越，这个沙盒造不出来。
  - 全套求解器测试（约 90 分钟）这次没跑，只跑了 `test_ch6*`。


**④ 雪配重 + 共享移动平台底座（2026-12-01，分支 `ch6-p2-snow`，worktree `~/Dev/NullSpace-ch6-p2`）**

- 平台底座（§8.0，③ 复用）：纯逻辑 `Puzzles/PlatformMotion.cs`（缓起缓停、精确停靠、中途反向、阻挡、Snap）；接口 `IMovingSurface`（单调的世界系 `Travel` + `Velocity`）+ `MovingSurfaces.Of(collider)`；运行时 `MovingPlatform`（−100）、`PlatformSystem`（场景对象 `Platforms`，−110，`drivenBy` 压板 / 感光板电平驱动）；外观 `GreyboxPlatformPresenter`。防夹 `CrushCheck`：结果 `rider:player` / `rider:box:ID` / `player` / `box:ID`，被挡就原地等，挡的东西离开后继续。
- 雪（§8.1–8.8）：`ConnectionFlow.Exits`（单跳流动，和蒸汽共用，`SteamMeltRules` 改为调用它，行为不变）；`SnowRules`（只允许墙→墙、地板舱口→天花板舱口；满了锁存为 1，断雪保持，拉绳倒掉清零）；`SnowSystem`（场景对象 `Snow`，−110）+ `ISnowPresenter`；`SnowLever`（`IInteractable`，`verb.dumpSnow`「拉绳倒雪 / PULL: DUMP THE SNOW」）；灰盒 `GreyboxSnowPresenter`（出口落雪粒子，粒子在桶口平面被吃掉；桶、横梁、绳子）。
- 共享运行时（都是只加不改）：
  - `PlayerMotor`（+47 / −5）：着地探针多输出命中的碰撞体；着地在 `IMovingSurface` 上时，每步开头先把身体平移 `Travel − 上次标记`，再走原来的穿透修正和滑动碰撞；起跳时继承平台的水平速度和向上速度（不继承向下速度）。不在平台上时代码路径与原来逐行一致；运动不变量（地面接触不产生竖直速度等）的测试全过。
  - `MovableBody`：箱子同样按 `Travel` 增量被平台带着走（执行序 10，在平台之后）。
  - `RoomRotationTransaction`：房间里有平台在动时拒绝旋转（`PlatformMoving`，`rotate.reject.platformMoving`），`HUDController` 显示提示。
  - `WorldSnapshot.platforms` / `buckets`（仍是 v4，旧档读入为空）；`UndoHistory.RestorePoint`；`PuzzleDirector` 的 Reset / 区域重置 / Undo / 读档按 Steam → Footprints → Shoji → Platforms → Snow 调用；`CheckpointDirector.Busy`、`StuckDetector.Busy` 加了平台在动。
- 生成器：`Editor/LevelGameplayBuilder.Ch6Platforms.cs`、`LevelGameplayBuilder.Ch6Snow.cs`（在 Shoji 之后，只有关卡带数据才建）；数据 + 校验 `Rooms/LevelLayoutCh6Platforms.cs`、`LevelLayoutCh6Snow.cs`，Python 镜像 `Tools/LevelSolver/check_ch6_snow.py`。指纹：64 个旧场景前后逐字节相同，唯一的差异是两个新沙盒。
- 求解器：`ch6_model` 加 `buckets` 状态、`dump` 动作、`platform_stop`；`--forbid dump`。雪沙盒最短 3 步（如 `traverse A_02->E_02 | traverse E_02->A_02 | connect A_01 E_01`），禁止 `connect:Socket_A_01:Socket_E_01` 或 `connect:Socket_E_01` 则无解。平台沙盒的解靠推箱子，求解器里没有 sidecar 的箱子不动，所以由 PlayMode 机器人证明。
- 沙盒：`Sandbox_Platform_01`（压板驱动升降台 + 0.9 m 台阶、横梁下防夹、可旋转房间内的平台）、`Sandbox_SnowInn_Snow_01`（A 天花板舱口接 E 的雪，桶满抬起升降台）；都不进 Chapters.json；自动通关 `SandboxPlatformAutoplay`、`SandboxSnowInnSnowAutoplay`，已登记 `LevelAutoplays`。
- 测试：EditMode `PlatformMotionTests` 8、`Ch6SnowTests` 16；PlayMode `SandboxPlatformPlayTests` 9、`SandboxSnowInnSnowPlayTests` 7；Python `tests/test_ch6_snow.py` 12（`test_ch6*` 合计 91）。全量 `SHARDS=1 SOLVER=0 Tools/verify.sh play`（合 main a99df507 后）：EditMode 4109/4109；PlayMode 753 项，749 过、1 败（雪主解停在台沿，已改成 `WalkOntoGoal`，复跑过）、3 跳过（截图类）。合 main ff961c17 后 `PLAY=SandboxSnowInn smoke`：EditMode 4114/4114、PlayMode 185/185。
- 截图（Editor 里用探针摆状态后截取）：`Screenshots/ch6_p2_snow/01_snow_falling_into_bucket.png`、`02_bucket_full_platform_raised.png`、`03_standing_on_platform.png`、`04_anticrush_wait.png`（相机临时压低到 0.35 m，好看到台下的箱子）。
- 已知：
  - 站在“被平台带着的箱子”上的玩家不随动（只认直接接触的表面）。
  - 水平移动的平台遇到人 / 箱子是停下等，不推。
  - 求解器不模拟雪随时间装满（连上即视为能装满）。
  - 两个沙盒没登记 SnowInn 风格（走 Greybox）。
  - 平台和雪互相引用，所以没拆成两个提交。
  - 全套求解器测试（约 90 分钟）没跑，只跑了 `test_ch6*`。
- ③ 扩展点见 §8.9：水位驱动照雪斗的模式每帧 `SetTarget`；承载只用 `IMovingSurface`（浮台注册 `MovingSurfaces.Register`）；流动用 `ConnectionFlow.Exits`，多跳另加函数、不改一跳语义；求解器只在 `platform_stop` 加分支；水面外观另写 `IWaterPresenter`；`PuzzleDirector` 里 ③ 接在 Snow 之后。


**③ 水位调拨 + 水面倒影（2026-12-01，分支 `ch6-p2-water`，起点 `73d45ea7`，worktree `~/Dev/NullSpace-ch6-p2`）**

- 规则、数据、运行时、共享改动见 §9；代码提交 `8618c351`。`PlayerMotor` 没改。
- 指纹：同一工作区先后在 `73d45ea7` 和 `8618c351` 上导出，67 份旧指纹逐字节相同，唯一新增 `Sandbox_SnowInn_Water_01`。
- 测试：
  - 全量 `SOLVER=0 SHARDS=3 Tools/verify.sh play`（跑一次，在 `8618c351` 的代码上，不含 `[Exhaustive]`）：EditMode 4131/4131；PlayMode 767 项，764 过、0 失败、3 跳过（都是第 5 章截图类 `C5Look3ShotsPlayTests`、`C5LookR3Shots`、`C5P0OutroShots`）。隔窗注视用例（第 1–3 章、Prototype）和障子 12 项都在其中。
  - Python `test_ch6*` 107/107，之后只改过 `test_ch6_water.py` 一条校验反例，复跑了它所在的校验类，6/6。全套求解器测试没跑。
  - `check_ui_strings.py` 0 错误；UI 字体子集已重建，`FontCoverageTests` 通过。
- 做的过程中测试查出并修掉的 bug：
  - 胶囊挂在池沿上时被记成干燥落脚点，玩家会被送回池沿外 → `IsFirm`。
  - 箱子快照用到上一帧的着地状态，箱子反复落水 → `IsSupported`。
  - 低位浮台能直接跳上回廊、`Screen` 加上之前能隔空操作进水口 → 改关卡几何（§9.7）。
- 截图（Editor 里用探针摆状态后截取）：`Screenshots/ch6_p2_water/01_pool_a_full.png`（满水、有波纹）、`02_pool_a_drained.png`、`03_float_raised.png`、`04_calm_reflection.png`（窗里是墙，倒影里是 `U_01` 的红框）、`05_discovered.png`（扫描器显示「(倒影)」）。
- 已知（另见 §9.9）：
  - 沙盒走灰盒，回廊和墙同色，`03` 里几乎认不出来；真人试玩可能看不出要往那里跳。倒影只在低窗对应的一窄条水面里，也需要试玩确认好不好找。
  - 没做构建，没在构建里跑过自动通关；没测 60 步/秒以外的攀爬上限。
