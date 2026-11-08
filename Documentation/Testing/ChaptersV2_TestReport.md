# 章节系统 v2 测试交接

本次只写 `Assets/_Project/Tests/**`，未运行 Unity，未 commit。所有带翼用例均用 `Chapters.OverrideForTests` 注入临时章节，不假定随包 ch1 当前有几条翼。存档用例通过 `GameProgress.FilePathOverride` 指向唯一临时文件，结束后删除并恢复覆盖路径。

## 文件

- 新增 `EditMode/ChaptersV2Tests.cs` 及 `.meta`：55 个展开后的测试用例。
- 新增 `PlayMode/ChaptersV2PlayTests.cs` 及 `.meta`：5 个测试用例，带 `PrebuildSetup(typeof(GeneratedScenesSetup))`。
- 修改 `EditMode/ChaptersDataTests.cs`：旧六关回归使用无 structure 的临时表；随包数据仅检查验证通过、保留原关卡、展平一致和唯一性，不限定翼数量；文案检查纳入随包翼的中英标题和副标题。
- 修改 `PlayMode/ChaptersPlayTests.cs`：随包章卡进度分母及按钮数量取数据；旧线性选关回归改用无翼临时结构，终章编号明确断言 `1-F`。
- 新增本交接说明。

## EditMode 断言

`ParseTable_RejectsStructureErrors_WithChapterWingAndKey` 展开为以下 32 个反例。每例要求抛出 `FormatException`，消息包含 `ch1`，以及表中上下文与键。缺少或空白翼 id 无法点名有效 id，要求消息点名 `wing` 和 `id`。

| 用例后缀 | 输入错误 | 消息额外包含 |
| --- | --- | --- |
| FinaleOutsideLevels | 终章不属于 levels | finale、absent |
| FinaleInTeaching | 终章同时在教学中 | teaching、finale |
| FinaleInWing | 终章同时在翼中 | w_b、finale |
| TeachingRepeated | 教学关重复 | teaching、t3 |
| TeachingAlsoInWing | 同关属于教学和翼 | w_b、t3 |
| LevelInTwoWings | 同关属于两条翼 | w_c、b2 |
| LevelRepeatedInWing | 翼内同关重复 | w_b、b1 |
| DuplicateWingId | 翼 id 重复 | w_b、id |
| DuplicateLetter | 翼 letter 重复 | w_c、letter |
| EmptyWingId_0 / _2 | 翼 id 为空或空白 | wing、id |
| EmptyLetter_0 / _2 | 翼 letter 为空或空白 | w_b、letter |
| MissingWingId | 缺少翼 id | wing、id |
| MissingLetter | 缺少 letter | w_b、letter |
| InvalidLetter | letter 不在 A/B/C 中 | w_b、D |
| EmptyWing | 翼无关卡 | w_b、level |
| EmptyWingLevelId | 翼含空关卡 id | w_b、level |
| RequiredNegative | wingsRequired 为 -1 | wingsRequired、-1 |
| RequiredAboveCount | wingsRequired 大于翼数 | wingsRequired、4 |
| WingsWithoutTeaching | 有翼但教学为空 | structure、teaching |
| TeachingOutsideLevels | 教学包含 levels 外的关卡 | teaching、absent |
| WingOutsideLevels | 翼包含 levels 外的关卡 | w_b、absent |
| FlatLevelOutsideStructure | levels 有 structure 未收录的关卡 | levels、extra |
| MissingFinale | 使用 structure 却无 finale | structure、finale |
| MissingWing_titleKey / subtitleKey | 缺少翼标题或副标题字段 | w_b、对应字段 |
| UnknownCopy_titleKey / subtitleKey | 翼文案键不存在 | w_b、missing.copy |
| UnknownStructureKey | structure 嵌套对象有未知键 | structure、structureTypo |
| UnknownWingKey | wings 嵌套对象有未知键 | w_b、wingTypo |
| UnknownChapterKey | 章节对象有未知键 | ch1、chapterTypo |

其余测试如下；真值表展开为 12 例，无 structure 回归展开为 2 例。

| 测试 | 断言 |
| --- | --- |
| ParseTable_PreservesStructureMetadataAndFlattenedLevels | HasStructure、教学顺序、翼声明顺序、Id/Letter/TitleKey/SubtitleKey/Levels、WingsRequired、Finale、完整展平列表均保留。 |
| RolesSuccessorsAndDisplayNumbers_FollowEachPath_WithoutChangingFlatLegacyApis | 逐关检查 Teaching/Wing/Finale、所属翼实例、教学和翼内后继、教学末和翼末选择点、终章无后继；显示 `1-03` / `1-B2` / `1-F`；旧 Number、NumberInChapter 和展平后继不变；序列外显示空串、无翼/后继/选择点且不可进入。 |
| NoStructure_AndJsonUtilityDefaultStructure_KeepEveryV1Rule | 缺省 structure 和显式 `{}` 都按 v1 处理，结构属性为空；全部角色为 Teaching，末关不是 Finale；显示、后继、解锁委托一致；教学线性，章间门控，Continue 保留跨章行为；无翼完成度、无终章解锁语义。 |
| FinaleUnlock_TruthTable | 0/1/2/3 条完成翼 × wingsRequired 0/1/2；新存档在教学前始终锁终章；教学完成后，终章 API、关卡 API 和旧 IsUnlocked 委托与阈值一致；每翼完成状态和总数准确；翼完成不会完成章节或游戏。 |
| TeachingAndWings_UnlockLinearly_AndAllWingEntrancesOpenTogether | 教学逐关解锁；教学末完成后所有翼首关同时打开，翼内后一关仍锁定；首关完成不足以完成双关翼；完成末关才增加完成翼数；完成翼可重玩；教学末/翼末 Continue 暂留当前关，MarkReached 修正；存档重载保留状态；未知章/翼返回 false 或 0。 |
| StructuredChapterWithoutWings_AdvancesStraightToFinale | 有结构但无翼时，教学末 NextLevel 直接为终章，不触发选翼；教学末完成前终章锁定，完成后可进，Continue 指向终章。 |
| StructuredChapterTeaching_RespectsPreviousPublishedChapterGate | 前章未完成时后章教学首关锁定，前章关卡完成但演出未确认时仍锁定；MarkChapterCompleted 后打开后章首关，后续教学仍线性；第二章显示 `2-03` / `2-B2` / `2-F`。 |
| ChapterCompletion_PreservesOptionalWingCompletionCounts | 完成一条必经翼和终章，再由流程确认章节完成后，GameCompleted 为 true；完成翼数仍为 1，未玩翼仍未完成；重载后相同。 |
| LegacyFinaleCompleted_MigratesLosslessly_LeavesAllWingsUnplayed_AndOldSchemaReadsNewSave | 旧存档含终章时，终章可进、章和游戏完成；加载不改磁盘文件；所有翼无记录、未完成但可选；保存后旧 schema 可读取版本、Continue、完成标记、次数及最佳时间；再次重载不补造翼完成。 |
| LegacyMidTeaching_PreservesRecordsContinueAndLocks | 教学中途的旧存档保留 Continue、记录数、次数和最佳时间；仅下一教学关解锁，后续教学、翼和终章仍锁定，章和游戏未完成。 |
| GameCompleted_RemainsDerivedFromEveryPublishedChapter_RegardlessOfOptionalWings | 已完成终章的章不受未玩翼影响；新发布章立即使派生 GameCompleted 为 false，前章完成打开后章；完成所有已发布章后为 true，空章不阻塞；Clear 后未完成；没有已发布章也不算完成。 |

旧 `ChaptersDataTests` 已覆盖根未知键、章节基本字段和外部引用错误。其逐项 v1 API、旧 schema 及 GameCompleted 回归保留，改由固定临时 v1 表提供数据。

## PlayMode 断言

临时章：教学 `Level_01_Entry`；翼 B 为 `Level_03_Connection → Level_04_Gravity`；翼 C 为 `Level_05_Recursion`；终章 `Level_06_Outside`。文案复用已有键。完成帮助方法用 `PlayerMotor.Teleport` 把玩家移入真实 GoalZone，由 PuzzleDirector 检测完成，继续执行真实保存、淡出、流程和 UI 回调；不重测各关的解谜路线。

等待使用现有 `RobotClock` 的按时间等待，不依赖固定帧数。公共画面和场景条件均有超时及后置断言。

| 测试 | 断言 |
| --- | --- |
| TeachingEnd_ShowsBothWingsAndLockedFinale_FocusAndMainMenuWork_WithReducedMotion | 教学末 AdvanceTarget 为空且为选择点；完成后 WingSelectView.Visible 和 Chapter 正确；留在当前场景，Continue 暂存教学末；普通完成和章节完成层不显示；翼进度为 0/2、0/1；FINALE 总显示、禁用，并显示 FINALE / COMPLETE 2 MORE WING(S) / LOCKED；ChooseFinale、ChooseLevel(finale)、未知翼、教学关选择返回 false；ReducedMotion 下可见层透明度为 1；两翼及主菜单按钮可聚焦并实际持有焦点；记录 wing_select chapter=ch1；ChooseMainMenu 返回主菜单并保留教学完成。 |
| WingRunsLinearly_ReturnsToSelection_UnlocksFinale_AndLogsWholeWingTime | 教学末 ChooseWing(B) 进入 B1 并修正 Continue；B1 AdvanceTarget 为 B2，不显示选翼；B1 完成自动进入 B2，B2 未被提前标完成；B2 为选择点，完成后返回选翼并暂存 Continue；翼 B 完成但章未完成；卡片为 2/2 且带完成样式；FINALE 可见、启用且可聚焦；wing_start 点名翼，wing_complete 含翼 id/time/levels=2，两次 wing_select 点名章；ChooseFinale 进入终章，Continue 正确且选翼层隐藏；WingSeconds 等于两关完成用时之和。 |
| ChooseWing_ResumesFirstUnfinishedLevel_AndCompletedWingReplaysFromFirst | 预先完成 B1，ChooseLevel(B1) 经所属翼进入首个未完成关 B2；Continue 为 B2；B2 完成返回选翼后，ChooseWing(B) 从 B1 重玩，已有完成记录仍保留。 |
| MainMenu_GroupsTeachingWingsAndFinale_UsesDisplayNumbersAndCentralUnlockRules | 分组依次为 TEACHING、WING B、WING C、FINALE；关卡按钮按结构顺序；编号明确为 1-01 / 1-B1 / 1-B2 / 1-C1 / 1-F；新存档仅教学可选，锁定按钮显示 LOCKED，菜单解锁与 GameProgress 入口一致；教学完成后 B/C 首关同时启用，B2 和终章仍锁；完成单关翼 C 后终章启用并可从主菜单进入。 |
| AutoplayBuildPlan_UsesDeclarationOrderAndRequiredWings_OrAllWings | AllWingsArgument 为 -allwings；required=1 时默认计划为教学→B 全部→终章→Prototype，allWings 追加 C；required=0 默认跳过全部翼，allWings 仍跑全部；required=2 时两种计划相同，按声明顺序而非字母排序。 |

## 自查结果与实现缺口

使用 Unity 6000.3.28f1 自带的 `NetCoreRuntime/dotnet` 和 `DotNetSdkRoslyn/csc.dll`，复制 Bee 的 response 文件并重定向输出到测试目录下的临时目录，依次编译当前 Runtime、Editor、整个 EditMode 和整个 PlayMode 程序集。四个程序集均退出 0；Runtime 有一条现存 `SpeedLinesView.cs:48` 的 CS0618 弃用警告。最终测试代码修改后再次独立编译四个程序集，均退出 0。临时编译产物已删除。

所需公共接口均存在。测试隔离另用反射调用 `LevelFlowDirector.ResetStatics`：SubsystemRegistration 只在一轮 PlayMode 开始时执行，不能清理同一轮各测试之间的翼计时静态状态。

以下为静态阅读当前实现发现的问题，尚未通过 Unity 执行确认。测试保留契约断言，没有按实现现状放宽：

1. 重复教学关的诊断缺少 `teaching` 键；跨教学/翼、两翼及翼内重复关卡的诊断缺少翼 id。影响 TeachingRepeated、TeachingAlsoInWing、LevelInTwoWings、LevelRepeatedInWing。
2. 嵌套翼对象的未知键诊断只有 `wing #1`，没有 `w_b`。影响 UnknownWingKey。
3. `GameProgress.MarkChapterCompleted` 会把整章所有关卡标为完成，包含未玩的可选翼，导致实际翼完成度丢失。影响 ChapterCompletion_PreservesOptionalWingCompletionCounts。
4. `LevelFlowDirector.CompleteWingIfNeeded` 仅在翼末累加当关 CompletionSeconds；翼前面的关卡没有累计。影响 WingRunsLinearly 中整翼用时断言。

## 留给 lead 的运行验证

本次未运行 Unity，因此不声称任何 EditMode 或 PlayMode 用例执行通过。需要 lead 运行测试确认 JsonUtility 的缺省嵌套对象行为、生成场景加载、目标区域完成流程、UI Toolkit 样式与焦点、日志发出时机及实际自动通关行为。

焦点测试检查按钮可聚焦并实际持有焦点；没有模拟物理手柄的完整导航。BuildPlan 测试核对路径，不启动完整 AutoplaySession；全路径实际通关仍由 lead 的 autoplay 验收覆盖。没有生成 UI 截图，也没有运行字体覆盖及硬编码文案检查；两者的测试源文件已包含在本次编译的整个 EditMode 程序集中。
