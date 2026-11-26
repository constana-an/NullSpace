# 交接 2026-11-26（主线：关卡 / 玩法 / main）

给接手主线的新会话。原来的主线会话 nullspace-73 已不在线，由你接手它的工作：**main 分支、关卡 JSON、生成器、运行时玩法代码、求解器、测试**。美术线由另一个会话负责（nullspace-76，工作区 `~/Dev/NullSpace-c5-monument-art`）。

先读：`CLAUDE.md`（规矩、命令、已知坑）→ `Documentation/Handoff/Handoff_2026-11-25.md`（第 5 章整关阶段、验证数字、yawSteps 验收）→ 本文 → 下面 §3 的两份文档。用户用中文交流；用户指挥、试玩、拍板，AI 开发并自验。

## 1. 用户的长期规矩（原话，一直有效）

"不改关卡 JSON 和碰撞（用指纹证明）；不能遮挡视角对齐碎片的视线，也不能造成意外对齐；Blender 优先；给我看的图必须是引擎内带光影的渲染；占屏测帧时、跑全量 PlayMode（会放声音）之前先问我；逐个路径提交，不推送。"

- 第一句约束的是**美术改动**；主线改关卡 JSON 是本职，但每次改都要有求解器证明，并说明对碰撞 / 对齐的影响。
- 提交：`git add` 逐个写路径，不要 `git add -A`（多个会话共用仓库）。推送要用户点头。
- 测试分级（`CLAUDE.md`「分级测试」）：只改关卡数据 → `PLAY=LevelC5 Tools/verify.sh smoke`；改共享运行时 → 全量 `Tools/verify.sh play`（**会放声音，先问用户**）。

## 2. 仓库状态（都只在本地）

| 位置 | 分支 | HEAD | 说明 |
|---|---|---|---|
| `~/Dev/NullSpace` | `main` | `0d062ef` | 你的工作区。第 5 章 `Level_C5_Monument` 在 `Chapters.json` 里风格仍是 **Greybox**；`origin/main` = `4239583`；`0d062ef`（文档）领先 1 个、未推送 |
| `~/Dev/NullSpace-c5-monument-art` | `c5-monument-art` | `babd23e`（之后美术会话还会提交） | 美术线：第 5 章正式关卡的 Boullée 美术（`Boullee_v1`），比 main 多约 30 个提交，**未合并**。合并进 main 由用户决定时间；合并时美术会话负责美术文件，你负责玩法文件 |
| `~/Dev/NullSpace-c5m-library` | `c5m-library` | `971cf11` | 已合回美术线，等美术会话清理 |
| 其他 `NullSpace-*` worktree、`.claude/worktrees/agent-*` | 各种 | — | 大多是旧原型 / 外部代理的临时区。**不要删**，先列清单问用户 |

## 3. 你要做的事（按顺序）

### 3.1 审美术线带过来的一处玩法代码：`AnamorphPaintBaker` 三角形 BVH

详情和证据在美术分支的 `Documentation/Handoff/C5M_ArtLine_to_Main_2026-11-26.md` §1（用 `git -C ~/Dev/NullSpace-c5-monument-art show babd23e:Documentation/Handoff/C5M_ArtLine_to_Main_2026-11-26.md` 读）。

- 提交 `4126603`（`c5-monument-art`）：`Scripts/Spatial/AnamorphPaintBaker.cs` +130 行，新测试 `Tests/EditMode/AnamorphPaintBakerTreeTests.cs`。
- 目的：生成全部场景 1356 s → 262 s，结果逐位不变（指纹逐字节相同、4000 条射线逐位比对）。
- 你要看：平局语义（重合三角形取最小索引）、树的懒构建、64 深的遍历栈。
- 审完告诉用户结论；同意的话它随美术线一起进 main（也可以先 cherry-pick 到 main）。有问题直接给美术会话发消息（见 §5）。

### 3.2 夜线：契约修订 → 实现

- **契约**：美术分支 `Documentation/Architecture/Ch5_Night_Amendment.md`（`babd23e`，lead 起草，用户已定方向）。
- **设计稿**：美术分支 `Documentation/GDD/c5/Level_C5_Night_v0.1.md`（各区夜间任务、月亮方向、工作计划 §8）。
- 两份文档目前只在美术分支上。开工前先把它们拿到 main：`git checkout c5-monument-art -- <两个路径>`，单独提交。

用户已定的决定（契约 §0）：
- 进 H1 的门决定日夜：从墓室门 `Socket_H1_D` 进 = 整关变夜，其他门 = 白天。
- 月光换方向，加夜光碎片，部分机关只在夜里有电。
- 夜线可选，通向隐藏结局，夜结局算通关。
- Q1：保留“做完 D 回大厅必然是夜”，加首次入夜提示。
- Q2：三道锁锁存（通电一次就保持）。
- Q4：保留 E 区月食，五颗夜星。
- 美术：夜里不全黑，要点灯；灯只是外观，不算玩法光源。

你的第一步：
1. 读契约 §8 的 T1–T5，给出判断：
   - D 区夜桥只有 0.8 m 宽；
   - W 区夜星的点积离阈值只差 0.02；
   - E 区月食只有 1–2 m 余量；
   - H 区 1.75° 窗口；
   - 求解状态数翻倍。
2. 有要用户拍板的就问；字段名 / 类名可以改，规则和不变量不改。
3. 然后按契约 §9 的顺序做：
   - P1：纯逻辑 + 求解器；
   - P2：运行时，先修白天主解，在 D 之后插“出南门再进来”，然后全量回归；
   - P3：各区几何和证明；
   - P4：机器人和自动通关。

估时是玩法约 8.5 天。

### 3.3 其他候选（`Handoff_2026-11-25.md` §5 里还开着的）
- 用户真人试玩第 5 章（还没做）。
- 第 5 章正式套 Boullée 风格：**等美术线做完大部分区域**，由美术会话提出；在那之前 `Chapters.json` 里 ch5 保持 Greybox。

## 4. 文件归属（`CLAUDE.md`「并行开发的文件归属」）

| 你（主线）改 | 美术会话改 | 你只读 |
|---|---|---|
| `Data/Levels/**`、`Scripts/{Core,Player,Spatial,Rooms,Puzzles}/**`、`Editor/LevelGameplayBuilder.cs`、`LevelLayout.cs`、`Tests/**`、`Tools/LevelSolver/**`、`Resources/Chapters.json`、`UI/*.uxml`、`UiStrings.json` | `Art/**`、`Scripts/Rendering/**`、`Editor/*Style*.cs`（含 `BoulleeLevelStyle.cs`）、`Tools/Blender/**`、`Data/Styles/**`（含 `BoulleeRooms.json`） | 美术文件 |

- 夜线里的美术接口（契约 §7）：
  - 你提供全局时间状态和 `Changed` 事件；
  - 美术会话让 `BoulleeHallVariant` / `BoulleeNightLight` 订阅它，并做夜版烘焙、夜光碎片 / 雾面外观。
- **改关卡 JSON 会让美术线的编译房间过期。** 美术线的过期判断覆盖整份关卡 JSON，任何一处改动都会让第 5 章全部房间重编，约 20 分钟。所以改 `Level_C5_Monument.json` 之前，先告诉美术会话改了什么、什么时候改，让它安排重编。

## 5. 和美术会话协作

- 美术会话名 `nullspace-76`（用 `ListAgents` 确认在线，`SendMessage` 发消息）。
- 另有用户的桌面会话 `nullspace-6a`，它会替用户转达决定。
- **Unity 并发**：
  - 每个 worktree 是独立的 Unity 工程，可以各开一个 Editor。
  - 但同时开着两个 Editor 时，`unity command …` 不带 `--port` 可能发到别人的 Editor。先 `unity status` 看端口，命令一律带 `--port <你的端口>`。
  - 批处理（`unity run/test`）要求本工程的 Editor 关着。
- **Blender**：美术线的编译用全局锁 `$TMPDIR/nullspace-blender.lock` 排队，你一般用不到 Blender。
- **CPU**：美术线全量重编约 20 分钟、占满 CPU。你跑全量测试前可以先问一下美术会话在不在编。

## 6. 美术线现状（供参考，不归你做）

- 第 5 章各区的 Boullée 美术在推进中：
  - W2 图书馆第 4b 轮已完成；
  - N5 衣冠冢的球壳实时光调到 30%；
  - 下一步是 W2 夜版（点灯 + 月窗）。
- 美术会话刚把“编译房间过期判断”改成每间房只看自己在 `BoulleeRooms.json` 里的条目，并加了一键检查 `Tools/Blender/ch5/boullee/art_check.sh`。这一套正在验证，提交在美术分支上。
