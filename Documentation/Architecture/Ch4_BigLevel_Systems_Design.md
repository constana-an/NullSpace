# 第 4 章大关卡系统：技术设计 v0.1（阶段 1，只有文档，未写代码）

| 字段 | 内容 |
|---|---|
| 目的 | 第 4 章是一整个连续的大谜题（约 26–30 间房，系统按 50 间房设计）。现有系统都按"一关 2–8 间房、Reset 回到关卡开头"写的，这里列出要补的五个系统和三处小的规则扩展 |
| 配套 | 概念稿 `Documentation/GDD/c4/Level_C4_Concept_v0.1.md` |
| 状态 | 2026-11-14 草案，用户 2026-11-14 已确认（见文末记录）。确认后本文件冻结为阶段 2 的契约（公开 API 名字在 §8） |
| 总原则 | 全部加法式：新字段都有缺省值，关卡 JSON 里不写 `zones` 就什么都不生成，现有 42 个场景的指纹逐字节不变；纯逻辑放在无 GameObject 的类里，EditMode 可测 |

现状核对（读代码得到，不是推测）：
- Reset Puzzle 只有"整关回到开头"一种（`PuzzleDirector.ApplyReset`：所有壳 `ResetPose`、`RoomGraphManager.RestoreSnapshot(m_Initial)`、箱子 `ResetToInitial`、出生点）。
- 已有整关快照的全部零件：`RoomGraph.Snapshot`（连接、已发现、供电、折痕顺序、已剪）、`RoomShell.Snapshot`（位姿）、`MovableBody.Snapshot`，Undo（`UndoHistory`，32 步）就是用它们拼的。但它们只在内存里，字段是 `internal`，按对象引用索引，不能写盘。
- 存档 `GameProgress` 只记"玩到哪一关、哪些关完成"，不记关内状态。
- 扫描器每 0.15 s 列出**所有**已发现的 Socket 和连接；CONNECT / FOLD 的目标表是全关已发现的门。现有最大的关 8 间房、19 扇门。
- 没有任何房间级的显隐：所有房间一直在渲染。渲染路径是 Forward+。
- 天窗只要朝向太阳就发出光束，**不检查它上方有没有别的房间挡着**（`LightBeamSystem` 第 57 行只调 `ApertureAdmits`）。
- 关卡校验没有"房间互相重叠"这一条。

---

## 0. 地基：区域（zone）

五个系统都建立在同一个概念上，所以先定它。

### 0.1 数据
```json
"zones": [
  {"id":"A", "nameKey":"zone.c4.a", "rooms":["Room_401","Room_402","Room_403","Room_404","Room_4F"],
   "maxActiveFolds": 1,
   "checkpoints":[{"id":"cp_a", "roomId":"Room_401", "center":[0,0,-2], "size":[3,2.5,3], "spawn":[0,0,-2], "yaw":0}]}
]
```
- 每间房恰好属于一个区域（校验）。区域是房间的集合，不要求连成一片。
- `checkpoints` 是存档点：一个触发体积加一个出生位姿。每个区域的第一个存档点同时是这个区域的**重置落点**。
- 没有 `zones` 的关卡 = 一个隐含区域，行为与现在完全相同。

### 0.2 规则："状态不跨区"
区域重置要能只动一个区域，前提是每一份谜题状态都只属于一个区域。所以：

| 状态 | 规则 | 怎么保证 |
|---|---|---|
| CONNECT 连接 | 红门只能连**同区**的红门 | `RoomGraph.CheckConnect` 新增拒绝原因 `OtherZone`；目标表只列同区的门 |
| FOLD 折痕 | 折痕板只能折**同区**的折痕板；`maxActiveFolds` 按区计数 | `RoomGraph.CheckFold` 新增 `OtherZone`；区域自己的上限 |
| 剪口对 | 一对剪口属于一个区域。两侧房间在不同区域时（打穿楼板），在 `cuts` 里写 `"zone":"A"` 指明归属 | 校验 |
| 房间姿态 | 可旋转房属于它所在的区域 | 天然满足 |
| 箱子 | 箱子属于它出生时所在的区域（"家"）。跨区的固定门必须 `passes: PlayerOnly`；常开门洞不能跨区 | 校验。兜底：区域重置时，家在本区的箱子不管在哪都回原位 |
| 已发现 | 不属于任何区域，重置时保留（见 §2.2） | — |

允许跨区的只有三样，都是单向的"输出"：电（甲区的感光板 / 压板给乙区的门供电）、光（光束穿过跨区的剪口或固定开口）、掉下去的箱子（穿过跨区剪口）。校验要求"谁给谁供电"在区域之间不成环。

### 0.3 要改的共享代码
`Rooms/LevelLayout.cs`（`zones` 字段与校验）、`Rooms/RoomGraph.cs`（Socket 带区域 id；两个 Check 加同区判断；折痕上限按区；按 Socket 子集恢复）、`Editor/LevelGameplayBuilder.cs`（生成存档点触发体积和 `ZoneMap`）、`Core/LevelInfo.cs`（运行时查"这间房在哪个区"）。

### 0.4 测试
EditMode：校验的每一条规则各一个正例一个反例（消息点名关卡 id 和 zone id）；`RoomGraph` 跨区 CONNECT / FOLD 被拒且图不变；按区计的折痕上限；没有 `zones` 的关卡所有旧测试不变。指纹：现有场景逐字节不变。

---

## 1. 分区存档点（a）

### 1.1 方案
**存什么**：整个关卡的谜题状态，一份可序列化的 `WorldSnapshot`：

| 内容 | 存的形式 |
|---|---|
| 连接、折痕（含先后顺序）、已剪的剪口、已发现的门 | Socket id 列表 |
| 每间可旋转房的姿态 | `RoomPose.Index`（0–23）；单轴房另存 `quarterTurns` |
| 每个箱子 | id、世界位置、旋转、所在房间 id |
| 元数据 | 关卡 id、**关卡 JSON 的哈希**、存档点 id、区域 id、用时和各动词计数 |

供电状态不存：读档后由压板和光束重算（同 Reset 之后的做法）。玩家位置不存：读档总是落在存档点的出生位姿上。

**什么时候存**：玩家走进存档点的触发体积，且此刻"站稳"（着地、不在穿门 / 旋转 / 重置中；与 `StuckDetector.Busy` 同一组条件），且这个存档点不是当前已存的那个。同一个存档点来回走不重复写盘。写盘是原子写入（先写临时文件再改名，同 `GameProgress`）。

**存在哪**：`progress.json` 旁边单独一个文件 `checkpoint.json`。不放进 `progress.json` 是因为 `GameProgress.Load` 用正则修补扁平记录，嵌套对象进去有风险。路径跟随 `GameProgress.FilePathOverride`，所以测试和 `-autoplay` 自动用各自的文件，不会碰用户存档。

**什么时候读**：主菜单"继续"进入这一关时，如果存在这一关的存档且哈希一致，在 `PuzzleDirector.Start` 拍完初始快照之后、淡入之前恢复。恢复顺序与 Reset 相同（壳 → 图 → 箱子 → 穿门状态 → 玩家 → `Physics.SyncTransforms` → 光束立即重算）。

**什么时候清**：通关；主菜单"新游戏"；暂停菜单"从头开始本关"。

**失效**：哈希不一致（关卡数据改过）或文件损坏 → 记一条警告，从关卡开头开始，不阻塞游戏。

**中途退出**：回到最近一次到达的存档点。不做"任意时刻存档"：任意时刻玩家可能在半空、在旋转中、在侧向重力房里，恢复位置的风险大，而一个区域只有 3–5 分钟。

### 1.2 为什么读档一定安全
存档是整关快照，存下的状态是玩家真实玩出来的。它可能是一个"某个区域里面已经做坏了"的状态，但不会因此坏档：任何区域都能用区域重置回到初始状态（§2），而存档点的出生位姿按设计规则总能走到每个区域的入口。阶段 3 用求解器检查这条设计规则（§7）。

### 1.3 要改的共享代码
- 新：`Puzzles/WorldSnapshot.cs`（数据 + 采集 + 应用）、`Core/CheckpointStore.cs`（读写文件）、`Puzzles/CheckpointDirector.cs`（场景对象，只在有 `zones` 的关卡生成）。
- 改：`RoomGraph.Snapshot`（加导出 / 导入为 id 列表）、`RoomShell`（按 `RoomPose` 精确摆位已有 `PlaceAtPose`，开放给快照用）、`MovableBody`（快照按房间 id 恢复）、`PuzzleDirector`（开局应用存档；Undo 历史在读档后清空）、`LevelFlowDirector` / `LevelFlow`（"继续"带上存档）、`GameProgress`（新游戏时清存档）、`GameMenuView`（"从头开始本关"）。

### 1.4 测试
- EditMode：`WorldSnapshot` 序列化往返（JSON → 对象 → JSON 逐字节相同）；哈希不符 / 文件损坏 / 空文件都回落到开头；折痕顺序保持。
- PlayMode（新沙盒 `Sandbox_Zones_01`：3 个区域，每种状态各有一份：转过的双轴立方体、改过的红门连接、一道折痕、一个剪开的剪口、推走的箱子、隔窗发现的门）：做一遍操作 → 走进存档点 → 重新加载场景并读档 → 把世界状态打成文本，与存档前逐行相同；玩家在出生位姿；光束和供电与存档前相同；旋转中 / 半空 / 穿门中走进触发体积不写盘；主菜单"继续"走通一次；通关后存档被清。
- 改了关卡流程和 `PuzzleDirector`，按 CLAUDE.md 跑全量 `Tools/verify.sh play`。

---

## 2. 分区重置（b）

### 2.1 方案
在有 `zones` 的关卡里，重置键（Backspace / L3）和暂停菜单的重置都变成**重置本区域**：

1. 本区域的可旋转房回初始姿态。
2. 本区域的 Socket 回关卡开头的连接、折痕、剪口状态（别的区域不动）。
3. 家在本区域的箱子回原位。
4. 玩家落到本区域的重置落点；穿门状态清空；Undo 历史清空；供电和光束重算。
5. 淡出淡入、等待进行中的旋转 / 穿门结束，都沿用现有 Reset 的流程。

"本区域"= 玩家当前所在房间的区域；不在任何房间里（掉出关卡）时用上一次所在的区域。

暂停菜单另有"从头开始本关"（要二次确认），等于现在的整关 Reset 加清存档。

### 2.2 为什么是"回到初始状态"而不是"回到进区时的存档"
两种都考虑过：

| | 回到本区初始状态（采用） | 回到进入本区时的存档 |
|---|---|---|
| 一定能恢复吗 | 能。初始状态永远可解 | 不一定。玩家出去再进来，存档里就可能是已经做坏的状态 |
| 会动到别的区域吗 | 不会 | 会（存档是整关的），别的区域之后做的事被撤掉 |
| 代价 | 需要"状态不跨区"的规则（§0.2） | 不需要 |

已发现的门在区域重置时**保留**。理由：发现是玩家的知识，重置后不该让他再跑一趟去看同一扇门；多知道几扇门不会让任何状态变成死局。（现有的整关 Reset 会清发现，保持不变。）

重置一个区域会让它的"输出"断掉（它点亮的感光板灭了，它供电的门关上），别的区域里依赖这份电的门随之关闭。这是对的：重新解一遍本区域，电就回来。阶段 3 用求解器逐区验证"任何区域从初始状态出发、不管别的区域是什么状态都可解"。

### 2.3 卡死提示
`StuckSolver` 的判定不变（上估可达性，只在确定困住时报）。变化只有两处：
- 提示文案在有区域的关卡里改成 `hud.stuckZone`："这里已经出不去了 · 按 [键] 重置本区域"。
- 护栏照旧：自动通关的主解里一旦判困就 FAIL；机器人测试没标 `[AllowStuck]` 的判困即失败。

要不要改判定范围，核对过：困住的典型情形是掉进封闭的坑，玩家就在出问题的区域里，重置本区域后落在入口，一定脱困。"玩家还能走回中枢、但本区域已经做死"的情形现有判定本来就报不出来（上估），这一点与第 3 章相同，不在这次范围里。

### 2.4 要改的共享代码
`RoomGraph`（`ResetSockets(ids, initial)`：只恢复给定 Socket 涉及的连接 / 折痕 / 剪口，触发与整体恢复相同的事件）、`RoomGraphManager`（按子集恢复剪口板和膜）、`PuzzleDirector`（`RequestZoneReset`，与 `RequestReset` 共用淡入淡出和等待逻辑）、`PlayerInputController`（重置键按关卡类型分流）、`GameMenuView`、`HUDController`、`StuckDetector`（只换文案键）、`UiStrings.json`（中英）。

### 2.5 测试
- EditMode：`RoomGraph.ResetSockets`（连接、折痕顺序、剪口各自恢复；别的区域的边一条不动；事件触发次数）。
- PlayMode（`Sandbox_Zones_01`）：把 2 区弄乱（转、连、折、剪、推箱、把 2 区的箱子推下跨区剪口掉进 3 区）→ 重置 → 2 区的状态文本与开局相同、1 区和 3 区的状态文本与重置前相同、玩家在落点、已发现的门还在、Undo 为空；旋转中按重置会等旋转结束；重置后本区的输出断电、依赖它的门关上；卡死提示显示的是区域版文案；没有 `zones` 的关卡重置行为不变（现有测试）。
- 全量 `Tools/verify.sh play`。

---

## 3. 扫描器和门牌命名（c）

### 3.1 命名
- 房间用门牌号：`Room_401`、`Room_302`。`DoorLabels` 现在的规则是"去掉 `Room_` 前缀 + 序号"，所以门自动叫 `401-1`、`401-2`，不用改代码。
- 没有号码的房间（走廊、竖井、大厅）用短代号做 id（`Room_4F`、`Room_H`、`Room_L`），另加可选字段 `"nameKey"`，给门牌和扫描器标题显示全名（"四楼走廊 / 4F Corridor"）。门名仍用短代号（`4F-3`），保证一行放得下。
- 门牌（`DoorNameplate`）已经显示"本门名 + → 对面门名"，在学校里正好是班级门牌的位置。50 间房、约 130 扇门时每帧 130 次字典查询，可忽略。
- 新增中文房间名要进两套字形：UI 字体子集（`Tools/subset_ui_font.py`）和场景里的门牌字形（阶段 4 的学校风格编译器）。

### 3.2 扫描器
问题只出在"列出全关"的三个地方，改成按区域收拢：

| 段 | 现在 | 改成 |
|---|---|---|
| 标题 | 房间 id | 位置行：`三楼 · 302 实验室`（区域名 + 房间名） |
| 本房间的门 | 全列 | 不变 |
| CONNECT / FOLD 目标表 | 全关已发现的门 | 只有同区的门（规则本来就只允许同区），一个区最多十来扇 |
| 其他已发现的门 | 全关逐扇列出 | 只列**本区域**的，按房间分组；别的区域每区一行汇总（`B 区 三楼：已发现 7 扇`） |
| 连接 | 全关 | 只列至少一端在本区域的 |
| 行数 | 无上限 | 上限 24 行，超出时末行显示"还有 N 行" |

`ScannerView.Text` 继续输出同样内容的纯文本供测试用。

### 3.3 要改的代码
`UI/ScannerView.cs`、`Rooms/LevelLayout.cs`（`nameKey`）、`UI/HUD.uxml`（位置行）、`UiStrings.json`。不动共享运行时。

### 3.4 测试
EditMode：`DoorLabels` 在 50 间房的合成关卡上无重名。PlayMode：合成的 48 间房关卡（见 §4.3）里，扫描器在任何房间都不超过 24 行；目标表只含同区的门；位置行随房间变化；中英两种语言。`NoHardcodedUiTextTests` / `FontCoverageTests` 不回归。跑冒烟集加扫描器相关的测试类即可。

---

## 4. 房间剔除（d）

### 4.1 先量再做
现在没有任何数据说明 30–50 间房会掉帧：第 3 章 8 间房的 F3 在原生分辨率下实时帧率通过，Art_v2 的瓶颈是填充率而不是房间数。所以阶段 2 的第一步是**量**，再决定剔除做到哪一步：
1. 用脚本生成一个合成压力关 `Sandbox_Scale_01`：60 间房按教学楼的网格摆（6 层 × 走廊 + 教室），带窗、6 个立方体、12 个箱子、8 束光。
2. 在构建里用 `FrameTimeProbe`，原生 2880×1864，沿固定路线走一圈，记平均、p95、最长帧，以及开关剔除的对比（启动参数 `-noroomcull`）。
3. 同时量与渲染无关的规模成本：场景加载时间、生成器时间、`StuckSolver` 一次判定的时间、`LightBeamSystem` 每物理步的时间、扫描器刷新一次的时间。

验收线：原生分辨率开垂直同步稳定 60 帧；关垂直同步 p95 ≤ 16.6 ms；进出区域、读档、区域重置时最长帧 ≤ 33 ms。

### 4.2 方案：按房间的可见集，只关渲染
**只动渲染器，不动碰撞体和脚本。** 箱子、光束、旋转、穿门在看不见的房间里照常运行，玩法不受影响。膜、门框、安全带这些"运行时按名字找到再改色"的对象不停用，只设 `Renderer.forceRenderingOff`，外观层契约不变。

可见集 = 以下几项的并集，在玩家换房间、连接或剪口变化、旋转提交时重算：
1. 玩家所在的房间。
2. 经**真实开口**（已剪开的剪口、常开门洞）连着的房间，沿开口往外最多 3 层。
3. 当前房间里每扇已连接的门的对面房间（无缝穿门那一帧必须已经在渲染）。
4. 隔窗能看到的房间：**生成场景时预先算好**的"房间 → 可能看见的房间"表。算法是保守的几何采样：从甲房的窗、天窗、开口上取点，向乙房的窗、天窗、开口上取点连线，中间不被别的房间的实体壳挡住就算可见。可旋转房按"每个面都可能有开口"处理。
5. 教学楼的外立面壳和远景是一个整体网格，始终渲染（隔着操场看对面楼时看到的是它；对面教室的室内只有在上表里才渲染）。

房间里的实时灯随房间一起关。

预计算表只在关卡写了 `"culling": true` 时生成，挂在关卡根节点的一个组件上，所以现有场景的指纹不变。

### 4.3 风险和对策
- **漏算会穿帮**（隔窗看到一间没渲染的房间）。对策：EditMode 做保守性测试：在合成关和真实关里随机取眼睛位置和视线，凡是视线能打进去的房间必须在可见集里；采样密度不够就加密，直到 10 万条随机视线零漏。
- **光束表现**：光柱网格属于它经过的房间，房间不可见时光柱也不画。光柱穿过好几层楼时，每层的那一段各归各的房间。
- **膜的对面画面**（`MembraneThroughView`，Art_v2 用）：第 3 章连环画没用它；学校风格要不要用在阶段 4 定。如果用，拍对面房间的那一帧临时把对面房间的可见集打开。
- 如果 §4.1 量出来不剔除也达标，仍然保留这套代码但缺省关闭，把省下的时间给别的系统。

### 4.4 要改的代码
新：`Rendering/RoomVisibility.cs`（运行时）、`Spatial/RoomVisibilitySolver.cs`（纯几何，可单测）、`Editor/RoomVisibilityBake.cs`（生成时调用）。改：`Editor/LevelSceneGenerator.cs`（编排里加一步，只对开了开关的关卡）、`Rooms/LevelLayout.cs`（`culling` 字段）。不改 `PlayerMotor`、穿门、`RoomGraph`。

### 4.5 测试
EditMode：可见性求解器的保守性测试（上面那条）；对称的简单布局有手算答案。PlayMode：沿路线每帧断言"当前房间和它的门对面的房间在渲染"；开关剔除时碰撞体数量相同、`LightBeamSystem.Traces` 逐段相同、`PresentationContractTests` 通过；无缝穿门那一帧对面房间已在渲染。构建内：§4.1 的帧时表。生成器加了一步，按规则跑全量并做指纹对比。

---

## 5. 指路（e）

分三层，先用场景里本来就该有的东西，再用界面。

### 5.1 场景里的（学校自带的标识）
| 手段 | 说明 | 实现 |
|---|---|---|
| 班级门牌 | 每扇门上方：本门号 + 现在通向哪扇门。已有 | 学校风格换成班级门牌的样子（阶段 4） |
| 楼层大字 | 走廊尽头和竖井每层门边的"4F / 四楼"大字 | 已有先例 `ArtLevelNumeral`，位置写在风格数据里 |
| 楼层颜色 | 每层的墙裙一种颜色（学校常见做法），远远一眼知道在几楼 | 风格参数按区域取色（阶段 4 给图再定） |
| 楼层索引牌 | 竖井每层门口一块牌子：这层有哪些房间 | 生成器按 `zones` 和房间名自动排版 |
| 安全出口牌 | 走廊里的绿色疏散指示，箭头指向大厅方向（终点固定，不剧透解法） | 关卡 `signs` |
| 光柱本身 | 主线是"把一束光送到一楼"。光停在哪一层，下一步就在哪一层 | 无需额外实现 |
| 进度灯 | 大厅出口旁和竖井每层门口一排灯：光已经到了几楼 | 新的小组件，读 `LightBeamSystem.Traces` 经过了哪些区域的房间 |

### 5.2 界面上的
- **区域名提示**：走进新区域时屏幕上方淡入 2 秒"三楼 · 实验室"。
- **扫描器位置行**（§3.2）和一行不剧透的目标："阳光：已到 3F"。
- **平面图页**（建议做简版）：扫描器里按 Tab 再切一页，画各层的房间方块（位置直接取关卡数据），去过的房间填色、当前房间闪烁、当前房间已连接的门画一条线到对面。只画去过的和隔窗看到过的房间，不提前暴露没见过的地方。

### 5.3 不做
任务箭头、小地图常驻、目标点高亮。它们会把"读懂空间"这件事替玩家做掉。

### 5.4 要改的代码
`UI/HUDController.cs` 和 `HUD.uxml`（区域名提示）、`UI/ScannerView.cs`（目标行、平面图页，用 UI Toolkit 的 `Painter2D`）、新 `Puzzles/ZoneProgress.cs`（光到了哪些区域）、新 `Rooms/ProgressLamp.cs`、外观层的楼层字和索引牌。不改共享运行时。

### 5.5 测试
EditMode：平面图的数据模型（房间按高度分层、矩形坐标）是纯函数，手算核对。PlayMode：换区域时提示文字正确且只出现一次；`ZoneProgress` 在光束被挡住 / 放开时变化；进度灯跟随；扫描器目标行。文案中英齐全、字体子集重建。

---

## 6. 三处小的规则扩展（概念稿需要，都是可选开关）

| # | 扩展 | 为什么需要 | 做法 | 对旧关卡 |
|---|---|---|---|---|
| X1 | **常开门洞** | 真实的教学楼里，走廊和教室之间是真的门洞，看得见里面，光和箱子直接过 | 复用剪口：`cuts` 里写 `"open": true` 的一对，开局就是剪开状态，不生成纸板，外观是普通门框；不计入"剪"的次数，区域重置不会把它合上 | 无影响（不写就没有） |
| X2 | **天窗遮挡** | 楼里面的天窗（上面还压着别的房间）现在也会凭空发光 | 关卡级 `sun.occlusion: true`：天窗发光前，先从天窗中心朝太阳方向打一条射线，被别的房间的壳挡住就不发光 | 无影响（缺省 false）|
| X3 | **房间重叠校验** | 以前房间散在空中、相隔很远；现在紧挨着摆，摆错会叠在一起 | `LevelLayout.Validate` 对写了 `zones` 的关卡检查任意两间房的外包围盒不相交（相贴允许）；可旋转房按外接立方体算 | 无影响（只查有 `zones` 的关卡）|

X1、X2 改 `RoomGraph` / `LightBeamSystem`，属于共享运行时，跑全量；各配 EditMode 和 PlayMode 测试；求解器（`physical_model.py` / `beam_model.py`）同步加这两条规则。

---

## 7. 求解器怎么应付这个规模（阶段 3 用，这里只说方法）

整关一起做 BFS 不可行：一个 F3 大小的区域约 1300 个状态，5 个区域相乘是 10^15 量级。做法是利用"状态不跨区"分开证：
1. **逐区求解**：每个区域单独跑 `solve.py`，把它依赖的外部输入（上游来的光、别的区域给的电）当作开关，开和关各跑一遍。输出：最短解、每个机制的 forbid 证明、全部致命路线。
2. **整体检查**：一张小图（区域为节点，光和电的依赖为边），检查依赖无环、每个区域的入口从任何存档点都走得到、每条致命路线都留在本区域内（区域重置能救）。
3. **光路**：贯穿全楼的光束用 `beam_model` 在完整的关卡数据上按主解状态逐段追踪，打出每一环的落点偏差。
4. **存档点安全**：对每个区域检查"玩家站在存档点上的所有可达状态，区域重置后都可解"。

`solve.py` 需要加：`zones`、X1、X2、按区的折痕上限、同区限制。

---

## 8. 阶段 2 的分工、顺序和验收

### 8.1 公开 API（确认后冻结）
```csharp
// Rooms/LevelLayout.cs
public class ZoneLayout { public string id, nameKey; public List<string> rooms; public int maxActiveFolds = 1; public List<CheckpointLayout> checkpoints; }
public class CheckpointLayout { public string id, roomId; public Vector3 center, size, spawn; public float yaw; }
public partial class LevelLayout { public List<ZoneLayout> zones; public bool culling; public bool HasZones { get; } public string ZoneOf(string roomId); }
// Rooms/RoomGraph.cs
public string ZoneOf(string socketId);
public enum ConnectRejection { ..., OtherZone }   public enum FoldRejection { ..., OtherZone }
public void ResetSockets(IEnumerable<string> socketIds, Snapshot initial);
public SnapshotData Export(Snapshot s);   public Snapshot Import(SnapshotData d);
// Puzzles/WorldSnapshot.cs
[Serializable] public sealed class WorldSnapshot { public static WorldSnapshot Capture(...); public void Apply(...); public string ToJson(); public static WorldSnapshot FromJson(string); public string StateText(string zoneId = null); }
// Core/CheckpointStore.cs
public static class CheckpointStore { public static string FilePath { get; } public static bool TryLoad(string levelId, string layoutHash, out string json); public static void Save(string json); public static void Clear(); }
// Puzzles/CheckpointDirector.cs
public class CheckpointDirector : MonoBehaviour { public string CurrentZone { get; } public string LastCheckpoint { get; } public event Action<string> Saved; public event Action<string> ZoneEntered; }
// Puzzles/PuzzleDirector.cs
public void RequestZoneReset();   public void RequestRestart();   public event Action<string> ZoneReset;
// Rendering/RoomVisibility.cs
public class RoomVisibility : MonoBehaviour { public IReadOnlyCollection<RoomShell> Visible { get; } public bool Enabled { get; set; } }
// Puzzles/ZoneProgress.cs
public class ZoneProgress : MonoBehaviour { public bool LightReached(string zoneId); public event Action Changed; }
```
`WorldSnapshot.StateText` 把状态打成稳定排序的文本，测试用它做"前后逐行相同"的断言，也方便排查。

### 8.2 顺序和谁做
| 步 | 内容 | 谁 | 验收 |
|---|---|---|---|
| S1 | §0 区域数据、校验、`RoomGraph` 同区规则与按子集恢复、X3；EditMode 测试 | Claude 子代理（共享代码） | `verify.sh` 绿；指纹不变 |
| S2 | `Sandbox_Zones_01` 和合成压力关 `Sandbox_Scale_01` 的生成脚本 | agy（照规格写数据和脚本，生成器能过就对） | 两关生成通过 |
| S3 | §1 存档点 + §2 区域重置 + PlayMode 测试 | Claude 子代理 | 全量 `verify.sh play` 绿 |
| S4 | §4.1 测量 → §4.2 剔除 | Claude 子代理；帧时表由 lead 复核 | §4.1 验收线 |
| S5 | §3 扫描器、§5 指路的界面部分、文案 | agy 写文案键和字体子集；扫描器和平面图 Claude 子代理 | 冒烟集 + 相关测试类 |
| S6 | X1、X2 及求解器同步 | Claude 子代理 | 全量绿；求解器单测绿 |
| 收尾 | 全量 + 指纹对比 + Release 构建 + 构建内整链 `-autoplay`（现有 28 次运行仍全部 PASS） | lead | 报告给用户 |

S1 先做，S2 与 S1 并行；S3–S6 都依赖 S1。同一时间只有一个 Unity 进程（`Tools/verify.sh` 的锁）。

### 8.3 文件归属
| 线 | 可写 |
|---|---|
| 玩法（Claude 子代理） | `Scripts/{Core,Rooms,Puzzles,Spatial}/**`、`Editor/LevelGameplayBuilder.cs`、`Editor/LevelSceneGenerator.cs`、`Tests/**` |
| 渲染（Claude 子代理） | `Scripts/Rendering/RoomVisibility.cs`、`Editor/RoomVisibilityBake.cs` |
| 界面（Claude 子代理 + agy） | `Scripts/UI/**`、`UI/*.uxml`、`UI/HUD.uss`、`Resources/UiStrings.json` |
| 数据与工具（agy） | `Data/Levels/Sandbox_{Zones,Scale}_01.json`、`Tools/LevelSolver/**` |
| 只读 | 现有关卡 JSON、`Resources/Chapters.json`（阶段 5 才接入）、第 3 章的一切外观 |

---

## 9. 没做和不确定的
- 帧率结论要等 §4.1 量出来。现在不知道 48 间房在原生分辨率下是多少毫秒。
- 侧向重力的房间作为"每层都有门的竖井"反复进出，现有内容里只有第 1 章 06 结尾用过一次侧向重力，阶段 2 要在沙盒里先验一遍（进、出、区域重置落点在侧向重力房里时的朝向）。
- 外部来的光束穿过可旋转房的 0.6 m 天窗（概念稿的"穿针"）依赖"天窗在碰撞上是真的洞"，读代码和 F3 的做法是这样，但没有专门的测试，阶段 2 的 X2 一起补。
- 存档格式没有做版本迁移：关卡数据一改，旧存档就作废（回到关卡开头）。发布后如果要改第 4 章的关卡数据，需要再考虑。

## 用户确认记录
- 2026-11-14：阶段 1 确认。① 教学楼做成真实连续的楼（含 §6 / 系统设计 §6 的三处扩展）；② 主线 = 一束阳光贯穿全楼；③ 区域重置 = 本区域回到初始状态（连接 / 折痕不跨区，已发现保留）；④ 存档只在到达存档点时写；⑤ 扫描器加一页平面图；⑥ 规模：5 个区域、26–30 间房可以，**可以加到 40–50 间房，可以再加一到两层楼**。据此：系统按 **60 间房**设计和压测（`Sandbox_Scale_01` 改为 60 间、6 层）；阶段 3 的详细设计以 5–6 层、40–50 间房、6–7 个区域为目标，新增楼层的区域与转折在阶段 3 提出。

## S1 落地后的澄清（2026-11-15，lead）
- 存档点的 `center` / `size` / `spawn` 写成 `{x,y,z}` 对象（JsonUtility），**房间局部坐标**，`center` = 底面中心（同 `goal`）；§0.1 例子里的数组写法作废。
- 有 `zones` 的关卡：**每个区域至少一个存档点**；存档点所在房间必须不可旋转、重力 −Y（概念稿的竖井存档点改放在竖井旁的前室）。S3 补这两条校验。
- 有 `zones` 时关卡级 `maxActiveFolds` 不生效，只看各区的上限。
- 跨区连接：至少一端是 Fixed 的连接可以跨区；红门↔红门、折痕↔折痕必须同区。剪口对跨区时两个 Socket 都算在 `zone` 指明的区域里。
- 门名规则放宽为 `[A-Z0-9]+-数字`（`401-1`、`4F-3`）；房间 id 去掉 `Room_` 后只能是大写字母和数字，且不含 bad / good / exit / box / entry / goal / return。
- 中文文案暂用"另一部分"代替"区域"：UI 字体子集里没有"区 / 域"，本机没有 Noto 源字体，重建子集要先下载源字体（需用户同意）。

## S6 落地后的澄清（2026-11-15，X1 / X2 / 掉出关卡）
- **X1 常开门洞** = `cuts` 里写 `"open": true` 的一对（两端仍是 `kind: "Cut"`，贴合规则同剪口）。`open` 写在 `connections` 上报错；有 `zones` 时两侧房间必须同区（常开门洞不能跨区，报错点名关卡和这一对）；不需要 `abilities.cut`。灰盒外观：没有纸板、虚线、毛边，开口四周一圈 Navy 细框（`OpenFrame_<socketId>_*`，BandLine，无碰撞体）；碰撞与"剪开后的剪口"逐项相同。没有门牌（同剪口）；扫描器一行写"门洞 / OPEN · 直通"；不是 CONNECT / FOLD / 剪的目标。`RoomGraph` 开局就把它记为已剪 + 相连（`IsOpenDoorway`），`Restore`、`ResetSockets`、`Import` 之后都保持打开（漏写它的旧快照照样打开；把它连到别处的快照判为损坏）。只有常开门洞、没有普通剪口的关卡不给玩家挂 `CutInteraction`。
- **X2 天窗遮挡**（`Spatial/SunOcclusion`，求解器 `beam_model.SunRoom` 逐行同算法）：从天窗中心朝太阳的直线（不限长度）对每间**别的**房间求交；房间 = 外包围盒（`OuterBounds`，房间自己的坐标系，可旋转房按当前姿态变换直线）减去室内；直线在壳内的每一段（外表面 → 室内，或直接穿过墙板 / 墙角）必须整段落在同一个开口棱柱里（净开口矩形 × 整个墙厚）。开口：天窗 / 小孔、窗（玻璃不挡光）、门按状态：剪开的剪口和常开门洞 = 两个方向都通；已连接的传送门（含折痕）= **只有直线从这间房出去的那一面才通**（光从外面进这扇门是穿过洞，光从这扇门出去会被映射到对面门，这是 Ch3 §3.1.5 的规则反过来看）；未连接 = 挡。无天花板的房间顶面敞开。门框、固定装置、箱子、玩家不算（它们不是壳）。不支持室外房间（`sun.occlusion` + 室外房间 = 校验错误）。缺省 false 时不建模型，行为与以前逐字节相同。
- **掉出关卡**（有 `zones` 的关卡）：判定改为"离全关房间外包围盒的并集超过 20 m"（`CheckpointDirector.FallOutMargin`，约 2 秒下落；原规则是离出生点 60 m，大楼本身就超过 60 m）。落点 = 当前区域最后"到过"的存档点（站稳时脚在体积里，或读档读到的），没有就用该区第一个存档点；只移动玩家（重力 −Y、俯仰 0），不重置任何世界状态，不清穿门状态，当场不写盘；重置或穿门过渡进行中先不处理。没有 `zones` 的关卡不变。
- §9 第 3 条（外来光束穿过可旋转房的 0.6 m 小孔）已有专门测试：`Sandbox_Shaft_01` 24 个姿态里只有一个让光穿过两个小孔。

## 阶段 3 设计工具落地后的澄清（2026-11-15，进度灯）
- **进度光按经过的每间房算**：`ZoneProgress` 不再只看光柱每段起点所在的房间（`BeamSegment.RoomId`）。光过地板格栅 / 小孔不分段，一段可以穿过好几层楼；现在沿每段每 ≤ 0.25 m 取一点，用光束世界同样的房间判定（壳 + 半个墙厚，`PhysicsBeamWorld.RoomAt`），经过的每间房所在的区都算"光已到"（纯逻辑 `ZoneProgress.AddZonesAlong`，EditMode 测试）。`LightBeamSystem` 的追踪本身不变。
- **`progressLamps` 可选 `zones: [id, ...]`**：这一排只显示列出的区，顺序仍按关卡区域顺序（与这里写的顺序无关）；不写或空 = 全部区（原行为，旧关卡场景不变）。校验：区 id 必须存在、不能重复，报错点名关卡和第几排灯（`progress lamp <i> (room '<roomId>')`）。`Level_C4_School` 的 6 排灯都写 `["A","B","E","C","L"]`：竖井 D 永远没有光。
