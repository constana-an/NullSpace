# 第 7 章 · 拿取与插槽契约 v0.1

| 字段 | 内容 |
|---|---|
| 范围 | 第 7 章歌剧院的**可拿道具**（号牌、节目单 / 乐谱页、道具面具 / 剑、戏票、色片、指挥棒）和接收它们的**插槽**；把第 6 章行灯的携带逻辑抽成共享的 `PlayerHands` |
| 依据 | 用户 2026-12-06：「有些可以拿，有些不行」，并同意 lead 列的能拿 / 不能拿清单（§1）；`Ch6_P2_Mechanics_Contract.md` §7（暖光障子：行灯、灯座）及 §7.8 扩展点；`IPowerSource`（压板 / 传感器供电门，`PlatformLayout.drivenBy` 驱动升降台） |
| 地图 | `Tools/Blender/ch7/OperaReference`（场景 `Level_C7_OperaReference`，目前只是检视用的美术场景，不是关卡 JSON） |
| 状态 | v0.2 2026-12-07 实现中（分支 `c7-carry`）。v0.1 2026-12-06 lead 写；实现时的修订见 §10。标「lead 定」的条目试玩后可改 |

不带本契约新键的关卡行为不变。第 6 章行灯迁到新底座后，玩家看到的行为和现有测试**一条都不变**（§6）。

---

## 1. 能拿 / 不能拿（用户 2026-12-06 同意）

| 类 | 物件 | 操作 |
|---|---|---|
| **能拿**（本契约） | 寄存号牌、节目单 / 乐谱页、道具（面具、剑……）、戏票、色片、指挥棒 | 拿起、带着走、放进插槽 |
| **能推**（现有 `MovableBody`） | 景片车、周转木箱 | 推，规则同箱子 |
| **原地操作**（另立契约） | 舞台监督台、拉绳栏、吊杆、追光灯本体（只能转）、大幕、吊灯（只能升降）、前厅中心钟（只能拨）、服务铃、活门 / 升降台、灯柜、化妆镜 | 转、拉、按，不能拿走 |

## 2. 规则（玩家视角）

1. **拿起**：准星对准道具、在交互距离内（`PlayerTuning.interactDistance`，2.5 m）按交互键，道具就拿到手里，显示在镜头右前下方。手里的道具只是表现：没有碰撞，不挡交互、注视和光。**一次只能拿一件**（第 6 章的行灯也算一件）。
2. **放进插槽**：拿着道具时，交互键只认**空的、而且收这件道具的插槽**，提示「放入」+ 插槽名。对准不收它的插槽：提示「放不进去」，同时用一个小图标显示这个插槽要什么种类。lead 定。
3. **第 7 章的道具不能放地上**（每件道具有 `floorDrop`，第 7 章缺省 false；第 6 章行灯为 true，行为不变）。要腾出手，就把它放回任一收它的插槽（拿起的地方本身就是插槽，§3.2）。lead 定，理由：道具不会丢在角落里找不到，求解器和困死判定也只需要考虑"手里 / 某个插槽"两种位置。
4. **查看**：拿着道具时按住鼠标右键，道具移到镜头正前方放大，可以读上面的编号或文字；松开就收回。手柄的绑定实现时从空闲键里挑。只在 Idle 状态可用：ROTATE 和 CONNECT 里右键是"取消"，不冲突。lead 定。
5. 拿着道具可以走、跳、穿门（无缝穿门和 Transitioning 都可以）、ROTATE、CONNECT、扫描。**不能推箱子**（复用 `MovableBody.PlayerPushBlocked`，提示文案通用化）。**不能操作别的机关**：交互键只认插槽，"一只手拿东西"，与第 6 章拿灯的规则相同。
6. **插槽生效**：插槽里放着它要的那件（或那类）道具时，它就是一个**有效的供电源**（`IPowerSource.IsActive = true`）。它能给门供电（`powers`），也能驱动升降台（`PlatformLayout.drivenBy` 写插槽 id）。拿走道具就断电，`lock: true` 的插槽除外（§3.2）。

## 3. 数据（关卡 JSON，房间级数组）

```json
"items": [
  { "id": "Tag_03", "kind": "tag", "code": "03", "slot": "Counter_A" }
],
"itemSlots": [
  { "id": "Counter_A", "position": { "x": 0, "y": 1.05, "z": 2.4 }, "yaw": 180, "accepts": { "kind": "tag" } },
  { "id": "Locker_03", "position": { "x": -2.0, "y": 1.2, "z": 3.6 }, "yaw": 180,
    "accepts": { "kind": "tag", "code": "03" }, "powers": [ "Socket_A_02" ], "lock": false }
]
```

### 3.1 `items`

| 字段 | 缺省 | 说明 |
|---|---|---|
| `id` | 必填 | 全关唯一（与插槽、灯、灯座 id 也不能重名） |
| `kind` | 必填 | `tag` / `programme` / `score` / `prop` / `ticket` / `gel` / `baton`。新加种类要同时加 `UiText` 名字键（`item.kind.<kind>`）和外观表的一行（§5） |
| `code` | 空 | 种类内的区分值：号牌号、色片颜色、道具名（`mask`、`sword`）、乐谱页码…… 运行时作为文字或图案显示在道具上，网格里不放字 |
| `slot` | 必填 | 初始放在哪个插槽（任何房间的都可以）。第 7 章道具不能初始放在地上 |
| `floorDrop` | false | true = 允许放地面，规则同第 6 章行灯 §7.1。第 7 章不用，留给以后 |

### 3.2 `itemSlots`

| 字段 | 缺省 | 说明 |
|---|---|---|
| `id` | 必填 | 全关唯一 |
| `position` / `yaw` | 必填 / 0 | 房间局部的**放置点**（道具底面中心），可以在柜台上、墙格里（`y` 不必为 0） |
| `accepts` | `{}` = 收任何道具 | `kind`：只收这一种；再写 `code`：只收这一件。"拿起的地方"一般写 `{ "kind": … }`，这样同类道具都能放回去 |
| `powers` | 空 | 生效时供电的 Socket id（可跨房间，同压板 SYS-35） |
| `lock` | false | true = 第一次生效后道具锁在里面拿不出来，电一直供着（直到 Reset / 区域重置 / Undo 回到放入之前）。用于"票交给检票口"这类一次性动作 |
| `nameKey` | 空 | HUD 提示里的插槽名（`UiText` 键，例 `c7.slot.locker`）；空 = 通用「插槽」 |
| `size` | (0.4, 0.3, 0.4) | 放置点上方的交互碰撞盒，用来被准星选中 |

校验写在 `LevelLayout.ValidateCarry`（新文件 `LevelLayoutCh7Carry.cs`）。报错消息要点名关卡 id、房间 id 和条目 id，例如 `Level 'X' room 'Room_A' item slot 'Locker_03': …`：
- id 必填，全关唯一；`kind` 在已知列表里；`accepts.code` 写了的话，`accepts.kind` 也必须写。
- 每件道具的 `slot` 存在，`accepts` 收它，每个插槽最多一件初始道具。
- 每件道具至少有一个**可达的**收它的插槽（这个只交给求解器查，`check_ch7_carry.py`），否则道具拿起后放不回去。
- 插槽的交互盒在房间室内，不与门触发区、窗、Block / 压板、灯座、别的插槽重叠。`powers` 里的 Socket 存在。
- 插槽可以放在可旋转房间里：它是壳的子物体，随壳转，里面的道具也一起转（同第 6 章灯座）。
- `floorDrop: true` 的道具走第 6 章 §7.3 的地面规则。

## 4. 运行时

| 文件 | 新 / 改 | 内容 |
|---|---|---|
| `Puzzles/PlayerHands.cs` | 新，共享 | "手里那一件"：`Held`（`ICarryable` 或 null）、`TryTake`、`Release`、事件 `Changed`；挂到镜头的手持锚点；拿东西时设 `MovableBody.PlayerPushBlocked`、占用 `InteractionController.Override`。查看（§2.4）也在这里 |
| `Puzzles/ICarryable.cs` | 新 | `Id`、`Kind`、`Code`、`FloorDrop`、`HandPose`（手持锚点里的偏移，由外观表给）、`OnTaken` / `OnPlaced` |
| `Player/InteractionController.cs` | 改（共享，**小风险**） | `Override` 改成栈（`Push/Pop`），§7.8 预告过；只有一个持有者时行为不变 |
| `Puzzles/ShojiSystem.cs`、`ShojiLamp.cs` | 改（**风险**） | 行灯实现 `ICarryable`，拿 / 放走 `PlayerHands`。地面放灯、灯座、障子、日志文本都不变 |
| `Puzzles/CarryItem.cs`、`ItemSlot.cs` | 新（MonoBehaviour 各一个同名文件） | 道具（`IInteractable`「拿起」+ `ICarryable`）；插槽（`IInteractable` + `IPowerSource`） |
| `Puzzles/CarrySystem.cs` | 新，场景对象 `Carry` | 所有道具和插槽的状态；接线到 `RoomGraphManager` 的供电和 `PlatformSystem` 的驱动；四个状态出口（`ResetAll / ResetZone / CaptureState+RestoreState / CaptureSaved+ApplySaved`），`PuzzleDirector` 的调用顺序是 Shoji 之后 |
| `Puzzles/CarryRules.cs` | 新，纯逻辑 | `ItemLocation`（手里 / 插槽 / 地面）、`Accepts(slot, item)`、拒绝原因、日志格式 |
| `Rooms/LevelLayoutCh7Carry.cs` | 新 | 布局类、校验、`HasCarry` |
| `Puzzles/WorldSnapshot.cs`、`UndoHistory.cs`、`CheckpointDirector.cs` | 改 | 加法字段 `items`（每件：`id`、`at` = `hand / slot / floor`、`slot`、`roomId`、`position`、`yaw`），版本不升；旧档没有这个字段 = 初始位置。拿起、放入各压一个 Undo 点（`"item"`，不计步数）。拿着道具可以写存档点 |
| `UI/HUDController.cs` | 改（小） | 手持图标（种类图标 + `code`），放入 / 放不进去的提示，查看模式 |
| `Editor/LevelGameplayBuilder.Ch7Carry.cs` | 新 partial | 插槽：`InteractionPoints/ItemSlot_<id>`（BoxCollider + `ItemSlot` + `_Base`）。道具：`Item_<id>`（BoxCollider + `CarryItem` + `_Body`）。灰盒外观，同名渲染器规则同第 6 章石灯 |
| `Resources/UiStrings.json` | 改 | `verb.itemTake`「拿起」/ TAKE、`verb.itemPlace`「放入」/ PLACE、`toast.itemNoFit`、`toast.itemNoPush`、`item.kind.*`、`c7.slot.*`（新字重建字体子集） |
| `Settings/NullSpaceControls.inputactions` | 改 | 新动作 `Inspect`（鼠标右键，按住）；`InputBindings` 改键页加一行 |
| `Tools/test_impact.py` | 改 | `PlayerHands.cs`、`CarrySystem.cs` 加进 `SHARED` |

试玩日志：`[Playtest] item level= item= event=take from=slot:<id>|floor:<room>`、`event=place to=slot:<id>`、`event=place_rejected slot= reason=WrongKind|WrongCode|Occupied|Locked`、`event=push_refused`、`slot= event=active|inactive`、`event=inspect`。

## 5. 外观接口（美术线 A）

- 灰盒：道具是种类色的小方块 + 运行时的 `code` 文字；插槽是一块薄底板，生效时底板边缘亮 Peach。
- `Data/Styles/CarryLooks.json`（风格层拥有，不进关卡 JSON）：`kind`（可细到 `kind:code`）→ FBX、手持偏移 / 旋转、查看时的偏移 / 缩放、`code` 文字落在模型上的位置和字号。插槽的外观（柜台、寄存格、检票口、谱架）由 ArtParts 摆，**插槽本身只负责交互盒和放置点**，所以美术件可以自由换。
- 网格里不放字（`Blender_Asset_Pipeline.md` §4 第 2 步）：号牌、票面、乐谱页只做空白，字由运行时按 `code` / `UiText` 写，中英双语。

## 6. 与其他机制、边界情况

| 情况 | 规则 |
|---|---|
| 第 6 章行灯 | 迁到 `PlayerHands` 后行为逐条不变；`SandboxSnowInnShojiPlayTests`、`LevelC6SnowInnAutoplay` 和支线机器人都必须保持绿灯。拿着行灯时不能拿第 7 章道具（一次一件），这种情况目前不会出现 |
| ROTATE | 拿着照常转；插槽和里面的道具随壳转 |
| 穿门 / CONNECT / 扫描 | 拿着照常（手里的道具没有碰撞，出口盒判定不变） |
| 箱子 | 拿着推不动；插槽里的道具有碰撞，箱子挡不到它（插槽交互盒不与 Block 重叠，见校验） |
| 光束 | 手里的不挡光；插槽里的道具挡不挡光由外观决定，第一版**不挡**（不加实体碰撞，只有交互盒）。lead 定 |
| Reset Puzzle | 所有道具回初始插槽（手里的也回去），所有锁解开 |
| 区域重置 | 初始插槽在本区的道具回初始插槽，即使它此刻在别区或在手里（同箱子的"家"规则） |
| 掉出地图重生 | 道具留在手里 |
| 存档 / 读档 | 位置原样恢复（手里 / 插槽 / 地面），锁状态从"插槽里有道具且 `lock`"推出，不单独存 |
| 困死判定 | `StuckSolver` 按上估处理：道具可以去任何可达的、收它的插槽。`lock` 只能锁进收它的插槽，所以不会凭空造成困死；关卡设计让某件道具锁错地方导致无解的，由求解器在关卡层面查 |

## 7. 最小沙盒 `Sandbox_Opera_Carry_01`（不进 `Chapters.json`）

- **A 衣帽间**（8×4×8，封顶）：出生点 (0, 0, −2) 朝北。北边柜台上有插槽 `Counter_A`（收 `tag`），初始放号牌 `Tag_03`。北墙一排寄存格插槽 `Locker_01`–`Locker_05`，各自只收同号的号牌；`Locker_03` 给 `Socket_A_02` 供电（东墙 Fixed 门，通 B，初始不通电）。西墙红门 `Socket_A_01`，通 R。
- **B 出口间**（6×4×6）：放 EXIT 垫。
- **R 转间**（8 m 立方体，轴 X）：南墙插槽 `Shelf_R`（收任何道具），用来测"插槽随壳转"和"拿着道具 ROTATE / 走 Transitioning 穿门"。
- **主解**：拿起 `Tag_03` → 放入 `Locker_03` → `A_02` 通电 → 穿门到 B → EXIT。
- **错误路线**：`Tag_03` 放进 `Locker_01` 被拒，提示放不进去；把号牌放回 `Counter_A`，`A_02` 断电。
- **对照**：求解器加 `--forbid item` 时无解。

## 8. 求解器与测试

- 求解器：`Tools/LevelSolver/ch7_model.py`，复用第 6 章 `ch6_model.py` 的行灯动作并推广。状态里记每件道具的位置（`'hand'` / `'slot:<id>'` / `'floor:<room>'`）和已锁的插槽。动作 `item-take`、`item-place`；插槽生效后给门供电，或驱动升降台。`check_ch7_carry.py` 镜像 §3 的校验，报错文本相同。`tests/test_ch7_carry.py` 覆盖主解、`--forbid item` 无解，以及错误插槽。
- EditMode：`CarryRulesTests`（`Accepts`、拒绝原因、日志格式）、`Ch7CarryValidationTests`（每条校验一正一反，消息里带关卡、房间、条目 id，未知键要点名）、`Ch7CarrySnapshotTests`（`items` 往返、旧档、坏数据）。
- PlayMode：`SandboxOperaCarryPlayTests`。按键跑通主解；放错格被拒；拿回后断电；拿着道具推箱子被拒；拿着无缝穿门；拿着 ROTATE；插槽随壳转；Reset；区域重置；Undo（拿起 / 放入）；读档（手里 / 插槽）；`lock`；查看；自动通关 `SandboxOperaCarryAutoplay`。第 6 章行灯的全部现有测试保持绿灯（§6 第一行）。

## 9. 不在本契约

- 原地操作的大件（舞台监督台、拉绳栏、吊杆、追光灯、大幕、吊灯、中心钟）：下一份契约 `Ch7_Stage_Machinery_Contract.md`。吊杆打算直接用第 6 章的升降台底座（`MovingPlatform`）；色片插进追光灯后改变光的颜色，这需要光束系统支持颜色，在那份契约里定。
- 背包、多件携带、组合道具：不做。

## 10. 实现修订（lead，2026-12-07）

| 条目 | v0.1 | 实际做法 | 理由 |
|---|---|---|---|
| `PlayerHands` | 把行灯改成 `ICarryable`，拿放都走 `PlayerHands` | `PlayerHands` 只记「谁手里有东西」（静态，`Set / FreeFor`）。`ShojiSystem` 拿灯前查它、拿放时登记，其余一行不改；`CarrySystem` 同样 | 第 6 章已上线，改动面越小越好；「一次只拿一件」照样成立。`ICarryable` 不做 |
| `InteractionController.Override` | 改成栈 | 不改 | 一次只拿一件，同一时刻只会有一个持有者 |
| `floorDrop` | 字段保留，第 7 章缺省 false | 不加这个字段（写了就报未知键） | 第 7 章不用；以后要用再加 |
| 查看（§2.4） | 新动作 `Inspect` | 复用 `Cancel` 的绑定（右键 / 手柄 B），只在 Idle 读（`PlayerInputController.InspectHeld`） | 不新增动作，改键页不用动；模式里右键仍是「取消」 |
| `lock` | 道具锁在里面 | 照做。锁不单独存档：插槽里有道具且 `lock` 即为锁住 | — |
| 主线门「锁存」（概念 v0.2 §0 第 9 条） | — | 用 `lock: true` 的插槽实现（道具拿不出来，电一直供着） | 已有的 `latch` 只有第 5 章夜线的存档路径，不接 |
| 升降台 `drivenBy` | 写插槽 id | 照做（`PlatformSystem` 和布局校验都认插槽） | — |
| 困死判定 | 上估 | 每个插槽都当作「一直有电」 | 上估不会误判困死；真实路线由求解器证明 |
| 插槽 id 命名空间 | 与道具共用 | 道具、插槽、行灯、灯座、障子共用一个命名空间 | 一关里混用也不会撞 id |
| 求解器 `ch7_model.py`、`check_ch7_carry.py` | 本契约 | 移到机械契约（提示本）一起做 | 沙盒主解由机器人和 PlayMode 覆盖；提示本加进来后状态空间才定型 |
| 幕表 `items`（2026-12-08） | — | 幕表可写道具这一幕的开局插槽（机械契约 §5 / §8）。`CarrySystem` 每件道具有「关卡插槽」和「本幕插槽」两份初始值，`ResetAll / ResetZone / RestoreState / ApplySaved` 缺省都回本幕插槽，区域重置按本幕插槽所在房间判区域；换幕时手里的道具放进本幕插槽 | 幕表其他项同一做法 |
| 空插槽（第一批，切片试玩 2026-12-08） | 空手对空插槽没有提示 | 空手对空插槽：提示「<插槽名>（空）」，按交互键只弹 toast「这里要的是：<种类>」，什么都不改（日志 `event=look`）。所有插槽通用 | 玩家找不到提示槽 |
| 交换（第一批） | 拿着道具对已占用的插槽：`Occupied` 被拒 | 插槽收手里这件、未锁：提示「与<种类>交换」，按交互键 = 手里的放进去、原来的拿到手里，一个 Undo 点，日志 `event=swap slot= took=`。插槽里的道具被准星选中时当作它的插槽 | 单手规则下来回倒手太烦 |
| 手里拿着东西（第一批） | 拿着道具时别的机关没有提示 | 准星对着别的可交互物（GO、追光……）：提示「手里拿着东西」，按交互键只弹 toast「先把手里的东西放下」（`event=hands_full`） | 不再是一片空白，玩家知道为什么不能用 |
| 页夹外观（第一批） | — | 收 `score`、不在 `cueDesk.slots` 里的插槽在灰盒里加一块竖板 + 黄铜夹（只有渲染器） | 与提示槽区分；不加新键 |
| 色片架位置（第二批，切片 2026-12-08） | 概念 §5.3：色片架在侧台 `WINGR` | 切片把色片架移进 13 号包厢，紧挨追光和它的插口（插口在灯身后下方，交互盒与灯身盒不重叠，有校验）。拿取规则不变 | 少跑一趟；「拿着东西不能转追光」时放下色片和转灯之间不用走动 |

## 11. 支线道具与支线完成条件（lead，2026-12-19，[支线计划](../GDD/c7/C7_SideQuests_Plan_v0.1.md) Q0）

**道具跨幕保留**：`items[]` 加两个可选键。

| 键 | 缺省 | 含义 |
|---|---|---|
| `keep` | `false` | 支线道具。换幕时幕表不摆它：它在插槽里、且这一幕没有别的道具从那格开始，就留在原处；在手里或那格被幕表占用，就去 `spare`。Reset、区域重置回到它在**本幕开始时**的位置。读档时，存档里的插槽就是它的本幕开始位置 |
| `spare` | 同 `slot` | 只配 `keep`：留不住时去的插槽 |

校验（C# 与 `check_ch7.py` 报错文本相同）：`spare` 没有 `keep`；`spare` 不是插槽、不收这件、已经是别的道具的起始格；幕表 `items` 列了 `keep` 道具；幕表把别的道具摆进 `keep` 道具的 `spare`。

**支线完成条件**（[第 6 章契约](Ch6_Phase2_Systems_Contract.md) §3.1 的扩展）：`sideQuests[]` 的 `zone` 改为可选；彩蛋三选一。

| 键 | 含义 |
|---|---|
| `egg` | 原有的触发盒（不能在可旋转房间里） |
| `eggSlot` | 这个插槽里有道具时算拿到（插槽本身只收对的那件） |
| `eggItem` | 这件道具第一次拿到手里时算拿到 |
| `items` / `cues` | 只属于这条支线的道具和提示页；求解器 `--forbid side` 禁掉它们（连同 `eggSlot` 插槽），用来证明主线不需要支线 |

没有 `zone` 的支线永远不算「已发现」，因此不触发出口前提示（第 6 章那句「时辰」的文案不适合歌剧院；歌剧院的支线都在主线房间里）。`eggSlot` / `eggItem` 支线不生成灰盒彩蛋方块，道具本身就是外观；`display` 照旧。

测试：`Ch7SideQuestsTests`（EditMode）、`SandboxOperaSidesPlayTests`（PlayMode，沙盒 `Sandbox_Opera_Sides_01`）、`test_ch7_solver.SidesSandboxTests`、`test_ch7_check.test_kept_side_items`；回归 `c7-side-keep`。
