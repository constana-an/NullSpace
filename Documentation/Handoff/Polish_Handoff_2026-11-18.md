# 精修与游玩质量 lead 交接（2026-11-18）

本文件取代之前所有交接文档（`Handoff_2026-11-08.md`、`Handoff/Ch3_Lead_Handoff_2026-11-10.md`、`Handoff/Step2_Art_Lead_Handoff_2026-11-11.md` 已删除）。第 4 章的内容资料仍在 `ArtBible/Chapter4_School_Handover.md`，它是参考资料，不是交接。

## 0. 你的角色和规矩

- 你是 lead：精修已经完成的内容，提高整体游玩质量。用中文向用户汇报。用户负责拍板、看图、试玩。
- **美术只凭图判断**：给用户看的图必须是引擎内或带光影的渲染，平涂示意图没法判断。
- **先读**：`CLAUDE.md`（全部，尤其“当前状态”快照和“已知坑”）、memory、`Documentation/Issues.md`。
- **提交**：本地提交，`git add` 逐个写路径，**不要 `git add -A`**（同一工作区可能有别的会话）；**不推送**，用户点头才推。现在本地领先 `origin/main` 97 个提交。
- **Unity**：批处理 / `Tools/verify.sh` 前必须关 Editor；生成的场景禁止手改；新加的 `[UxmlElement]` 编译后要强制重导入 UXML。
- **测试分级**（用户要求）：新内容先跑小集合，改了共享运行时才跑全量 `Tools/verify.sh play`（约 5 分钟 + 求解器测试约 9 分钟）。不要在 `verify.sh` 运行中修改它（bash 边读边执行，会报假的语法错误）。
- **存档**：在 Editor 里试玩序列关卡会改写 `~/Library/Application Support/NullSpace/NULL SPACE/progress-editor.json` 的 `currentLevel`。探针前先备份，事后恢复。构建里用 `-level Level_0x` 会改写正式存档。
- **不要动** `Tools/Blender/school/labels/Level_C4_School.json` 的本地改动，除非用户明确同意（见 §5）。
- 不改系统设置；下载素材前先列清单请用户确认；音乐等全部内容做完再做（用户 2026-11-11）；第 1 章不加隐藏内容。

## 1. 内容现状

| 章 | 关卡 | 风格 | 结尾 |
|---|---|---|---|
| 1 | 教学 01–05 + B 翼 2 关 + 终章 06 | Art_v2（烘焙） | 06 升空镜头 + NULL SPACE 标题 + **「继续第 2 章 / 主菜单」**按钮 |
| 2 | 11 关（教学 + 翼 + 终章 F2） | Art_v2（烘焙已入库） | 章末镜头 → 章节通关带 |
| 3 | 12 关（T1–T3、翼 A/B/C、F1–F3） | 连环画 Comic_v2（Blender 编译） | 章末镜头 → 章节通关带 |
| 4 | `Level_C4_School` 一整关（5 层 41 间房 6 区 + 操场） | School_v1 | 章末镜头 → 章节通关带（最后一章，只有主菜单按钮） |

第 1 章 A、C 翼没做（`wingsRequired` 仍是 1）。

## 2. 本轮（2026-11-18）做了什么

| 提交 | 内容 |
|---|---|
| `186c822` | 第 3 章每关出生房墙面关卡号；每关开局 LevelStart 提示 |
| `0d08f5f` | 全局门面：标志 `LogoMark`、主菜单开场动画、章节卡横带、每关左下角关卡卡片 `LevelCardView` |
| `bac9c2e` | 主菜单背景跟随存档章节（第 3、4 章用生成的 `MenuBackdrop_ch<n>` 场景，第 1、2 章大厅）；章节通关画面改成横带 |
| `7a05d57` | 章末镜头 `ChapterOutroDirector`：从眼睛升起、穿出屋顶、拉远到整关俯瞰并环绕，上下黑边；通关带叠在俯瞰上，不黑屏 |
| `b3a6cf6` | 审查修复：旧存档误判第 4 章已完成、原子写存档（`SafeFile`）、检查点写失败不再记成功、暂停设置里 Backspace/Z 不再重置、章节合计只算一轮、#41 测试修复、`verify.sh` 零用例不再报绿 |
| `edce8d5` | 第 1→2 章衔接：06 片尾按钮；任何章节完成后存档的「继续」指向下一章第一关 |

截图：`Screenshots/front/`（`menus_by_chapter.jpg`、`ending_choice.png` 等）、`Screenshots/outro/all_seq.jpg`。

## 3. 验证状态与没验的

- EditMode 3418 项（`edce8d5` 前全量通过，之后改动的类单独重跑通过）。
- PlayMode：`b3a6cf6` 时全量只剩第 06 关两项旧断言（已修）；`edce8d5` 跑了 06 / 章节 / 章节结构 / 关卡流程 26 项全过，**之后没再跑全量**。
- **没验**（建议第一件事做）：
  - Release 构建 + 构建内整链 `-autoplay`（上次构建是 11-14，之后加了主菜单背景场景、章末镜头、片尾按钮）。确认 `MenuBackdrop_ch3/4` 进了 Release、`totalErrors` 为 0、整链 PASS。
  - 构建里亲眼看：主菜单（按存档章节换背景）、06 片尾按钮（鼠标能点、键盘确认能选）、章末镜头、章节通关带。
  - 帧时：第 4 章菜单背景（约 3000 个渲染器）和第 4 章章末俯瞰（整个校园）在原生分辨率下的帧时；关垂直同步时 03 / C2 T1 帧间隔双峰（原因未查）。
  - 章末镜头在“减少运动”下走旧的黑屏淡出：只有 EditMode 测试，没在构建里看过。

## 4. 开放问题（`Documentation/Issues.md`）

| # | 内容 | 备注 |
|---|---|---|
| 9 | Windows 构建没在 Windows 上实测 | 需要 Windows 机器 |
| 22 | 暗面描边几乎看不见 | 等试玩反馈 |
| 25 | 真机鼠标灵敏度 | 只能在构建里用 F3 面板确认 |
| 28 | 06 箱子站位只剩 0.9 m 缝 | 可行但别扭，可降级 |
| 37 | 斜顶箱子“推不推”随帧率变化 | 低优先 |
| 42 | 机器人测试结束不释放机器人，错误日志落到下一个测试 | 候选：`LevelRobotFixture.TearDown` 统一释放 |
| 46 | 第 4 章 304 跟着箱子走会停在地面格栅上 | 低，不影响通关 |

## 5. 等用户决定的小事

1. 章末镜头穿出屋顶时约 0.3 s 画面被屋顶占满。保留，还是改成“揭开屋顶看着房间往外拉”？
2. 第 3 章章末俯瞰偏远（房间显小），要不要单独拉近？
3. `Tools/Blender/school/labels/Level_C4_School.json` 的本地改动只是三块同名“安全出口”标牌换了行顺序（重新生成带出的噪声，对编译无影响）。建议：在 `SchoolObjects.ExportLabels` 排序里加坐标作次序并重排文件提交。改这个文件被权限检查拦过，需要用户明确同意。

## 6. 精修候选（建议顺序，开工前和用户确认范围）

1. **构建验收**：§3 的“没验”全部做掉，有问题先修。
2. **按章“第一次玩”的走查**：每章从章节卡开始，看提示出现时机、关卡卡片、困死提示、扫描器文字、标牌与门牌是否清楚；用构建 + `Player.log`（`[Playtest]` 行）找卡点。CLAUDE.md 里“全局门面”“章末镜头”两条描述了新的流程。
3. **第 3 章机制的连环画外观收尾**（CLAUDE.md 下一步 ③：吊灯碰天花板舱口框等）。
4. **性能**：第 4 章整体帧时、菜单背景、章末俯瞰；必要时给背景 / 俯瞰做简化（只留壳、远处不画家具）。
5. **小毛病**：#42、#46、#28、#37 里用户觉得值得的。
6. **音效（第三步）**：用户之前说先不做，要做先问；素材先列清单确认。
7. 第 1 章 A / C 翼、外部试玩：属于新内容，不在本线范围，除非用户指定。

## 7. 工具备忘

- 验证：`Tools/verify.sh`（生成 + EditMode + 求解器）、`Tools/verify.sh play`（全量）、`FILTER='NullSpace.Tests.PlayMode.(A|B)' Tools/verify.sh play-only`、`PLAY=LevelC3 Tools/verify.sh smoke`。退出码 0 全绿 / 1 编译或生成失败 / 2 测试失败 / 64 模式名错。
- Editor 截图：`unity command capture game_view`。探针脚本放 `AgentScripts/`（gitignored），本轮留下的：`OutroProbe.cs`（从外面拍整关）、`outro_live.sh <levelId> <tag>`（Play 模式里跳到终点、按时间截章末镜头）、`PoseProbe.cs`（菜单背景机位）、`EndingShot.cs`（直接触发 06 片尾）。
- 构建：`unity build ... BuildScript.BuildMacOS`，之后必须实际启动看 `Player.log`；构建内整链 `open -n Builds/macOS/NullSpace.app --args -batchmode -nographics -autoplay`（窗口模式要 `caffeinate -u`，否则显示器休眠会卡住）。
- 关卡开关：`Tools/playtest_c2.sh <n>`、`Tools/playtest_c3.sh <n>`。
