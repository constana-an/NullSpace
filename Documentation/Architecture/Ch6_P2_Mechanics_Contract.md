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
