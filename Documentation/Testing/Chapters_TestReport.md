# 章节系统 v1 测试交接

范围：按 `Documentation/Architecture/Chapters_Design.md` §8 和本次裁决编写。只修改 `Assets/_Project/Tests/**`，未 commit。未启动 Unity，以下测试尚未执行。

## 文件

- 新增 `EditMode/ChaptersDataTests.cs` 及 `.meta`。
- 新增 `PlayMode/ChaptersPlayTests.cs` 及 `.meta`。
- 修改 `PlayMode/Level06PlayTests.cs`：复用原有私有机器人路线，增加结尾章节验收。
- 修改 `PlayMode/LevelFlowPlayTests.cs`：增加全序列 autoplay。当前文件原有测试只跑部分序列，没有可直接引用的全程测试。
- 新增本说明。

## EditMode 断言

以下名称均在 `ChaptersDataTests` 中；参数化用例各自运行。

| 测试 | 断言 |
|---|---|
| `Parse_RejectsInvalidStructure_WithContext` | `Parse` 和 `ParseTable` 都抛 `FormatException`；消息包含章节上下文和违规键/关卡。12 组：重复章节 id；空、空白、缺失 id；关卡跨章重复；缺 titleKey、subtitleKey、style；空关卡 id；章内重复关卡；未知章字段；未知根字段。未知章字段要求消息包含实际 `ch1`。 |
| `ParseAndParseTable_RejectBadJson` | 两入口都拒绝 null、空串、空白、非 JSON、两种截断对象/数组和根数组，共 7 组。 |
| `ParseTable_RejectsMissingExternalReferences_WithChapterAndKey` | 分别从已知集合移除 titleKey、subtitleKey、style、level；每次都抛 `FormatException`，消息包含 `ch1`、字段名及缺失值。 |
| `ParseAndParseTable_AcceptUnpublishedChapter_AndPreserveMetadata` | 两入口都保留单章 id、titleKey、subtitleKey、style；关卡为空、IsPlayable 为 false；公开构造的空章同样不可玩。 |
| `ShippedChapters_Validate_AndFlattenToExactlyTheOriginalSixLevels` | `ChaptersValidation.Validate` 不抛异常；文件只有 ch1/ch2/ch3，运行时顺序一致；ch1 六关与原始硬编码序列逐项相同，再与 `LevelSequence.Levels` 逐项比较；ch1 可玩，ch2/ch3 空且不可玩。 |
| `Sequence_AllLegacyApisAndChapterNumbers_KeepTheirContract` | 六关顺序、First、各关 IndexOf/Contains/Next/IsLast/全局 Number、英文 DisplayName 均固定；新编号逐项为 1-01…1-06；章归属、章内索引/下一关一致。Prototype、沙盒、unknown、空串、null 均不在序列/章内，索引 -1、Next 为 null、IsLast 为 false、两种编号为空。ch1 后没有可玩章。英文关卡名不带旧数字前缀。 |
| `Override_RebuildsSequence_SkipsEmptyChapters_AndNullRestoresShippedData` | 覆盖后按章展平两关；NextChapter 跳过空 ch2 到 ch3；ch3 章号 3、编号 3-01；跨章全局 Next 有值而章内 Next 为 null；末章/空参数无下一章，未知 id 无结果，空章对象编号为 0；传 null 后恢复原六关。 |
| `Styles_ChapterWinsOverTable_WhilePrototypeAndSandboxKeepTableRules` | Greybox、Art_v1、Art_v2 均受支持；每种章节风格都覆盖 01 的 Art_v2 表项；未入章的 02 和 Prototype 保留 Art_v2 表项；沙盒和未知关卡使用 Greybox 缺省；章节改成 Art_v1 后结果随之变化。测试不改 `LevelStyles.json`。 |
| `LegacySave_MigratesCompletedLevelsOrEndingFlag_WithoutLosingRecords` | 旧 schema JSON 不含 chaptersCompleted。6 关完成/flag=false、4 关完成/flag=true、0 关完成/flag=true 都迁移为仅 ch1 完成且 GameCompleted=true；仅 01–04 完成/flag=false 时完成章为空且 GameCompleted=false。四组均保留 currentLevel、原记录数量、completed、completions=2 和各关 bestSeconds；保存再读后章节结果不变。 |
| `NewSave_OldSchemaIgnoresChapterField_AndRetainsLegacyProgress` | 新文件含 chaptersCompleted；旧 schema 的 JsonUtility 读取不崩，版本、currentLevel、gameCompleted、六关记录顺序、completed 状态、01 完成次数和 42.5 秒最佳时间保留。旧 schema 直接写在测试中，不依赖旧生产代码。 |
| `GameCompleted_IsDerivedFromEveryPublishedChapter_EmptyChaptersDoNotBlockIt` | 新进度为 false；ch1 标记两次只有一条；未发布 ch2/ch3 不阻止 true；临时发布 ch2 后同一对象立即变 false，且已完成 ch1 解锁 ch2 首关；完成 ch2 后 true；Clear 后 false 且 ch2 锁定；旧 MarkGameCompleted 仍完成两章，落盘重读仍 true。 |
| `ChapterCopy_HasActualEnglishAndChineseRows_AndFormatsInBothLanguages` | menu.chapters、六个章节界面通用键、三章标题/副标题，每个键恰好一行，中英文都非空；UiText 分语言结果与原始 JSON 一致，避免中文回退掩盖缺文案；双语占位符格式化不抛错且无残留左花括号。 |

## PlayMode 断言

三个相关类均有 `[PrebuildSetup(typeof(GeneratedScenesSetup))]`。保存路径由 `LevelRobotFixture` 每测试指向临时文件；等待使用现有 `RobotClock` 按时间轮询，不用固定帧数等待。章节覆盖在重载关卡场景之前安装，结束恢复出厂数据。新类同时清理日志订阅。

| 测试 | 断言 |
|---|---|
| `Menu_PublishedChapterOpensLevels_UnpublishedChaptersShowComingSoon_AndCannotOpen` | 章节面板可打开；三章按钮存在、标题正确，可用性与 IsPlayable 一致；ch1 显示 0/6；ch2/ch3 显示英文 COMING SOON，ChooseChapter 无效且留在章节面板；未知章无效；ch1 进入后有六个关卡按钮；空章不能替换已打开的列表；BackFromLevels 回章节，关闭章节回主面板；场景始终为 MainMenu。 |
| `ChapterLevelSelect_KeepsFirstReachedCompletedAndNextUnlockRules_AfterReload` | 新存档只有 01 解锁；按钮 enabledSelf 与公开 IsUnlocked 一致；编号/名称组合逐关正确，锁定项有锁定文案；选择 02 无效且不离开菜单；完成 01 并重载后 02 解锁；直接 reached 03 后重载仍可选，04 仍锁定；选择 03 实际加载该场景。 |
| `FirstLevel_ShowsChapterCard_LogsStart_AndSkipDismissesItBeforeHoldEnds` | New Game 出现标题卡；CardText 含 CHAPTER 1 和 THE TUTORIAL；有 chapter_start/ch1 日志；章累计时间、旋转、连接均归零；Skip 在 0.8 秒内隐藏（短于正常 2 秒停留），关卡仍 Playing。 |
| `NonEndingChapterEnd_NextPublishedChapter_ContinueLoadsItsFirstLevel` | 临时单关 ch1 使用真实 01 autoplay runner 完成；章内下一关为空、runner PASS；显示章节完成层且普通完成层隐藏；标题 CHAPTER 1 COMPLETE、副标题 THE TUTORIAL、可见 class 正确；继续按钮可见且写 CONTINUE TO CHAPTER 2；累计时间大于 0，并与单关 CompletionSeconds/Rotations/Connects 一致，屏幕统计一致；恰好一条 chapter_complete 日志带 ch1/time/levels=1；重读存档 ch1 完成但 GameCompleted=false，停留在 01；ch2 首关解锁，点击继续加载 02，出现 CHAPTER 2 标题卡及 chapter_start/ch2。 |
| `NonEndingChapterEnd_OnlyUnpublishedChapterRemains_ContinueDoesNothing_MainMenuWorks` | 与上条共用单关完成断言；下一章为空时继续按钮隐藏、GameCompleted=true；直接调用 ChooseChapterContinue 后仍留在 01 的章节完成画面；ChooseMainMenu 实际回到菜单，ch1 完成标记保留。 |
| `Level06PlayTests.ChapterEnd_MarksCh1OnlyAfterEndingFinished_LogsCompletion_AndReturnsToMenu` | 复用 `MainRouteToOutside` 的真实键盘/鼠标路线及全部原路线断言；06 踩目标前、进入 Ending 后、Title 时，ch1 都未完成；Title 前无 chapter_complete；演出自然结束后回到实际 MainMenu，Finished 恰好一次；重读文件仅 ch1 完成，未发布 ch2/ch3 不阻止 GameCompleted=true；恰好一条 chapter_complete，带 chapter=ch1/time/levels=6。 |
| `LevelFlowPlayTests.Autoplay_FromNewGame_AllPublishedLevelsThenPrototype_PassesWithoutChapterUiStalling` | 从菜单 New Game 运行所有已发布关卡，再跑 Prototype；session PASS，PassedLevels 与计划逐项一致；重读文件 ch1 完成、GameCompleted=true、六关全部完成、Continue 仍指向 06。保留现有部分序列测试。 |

## 自查与交接限制

- 已用 Unity 6000.3.28f1 自带的 `NetCoreRuntime/dotnet` 和 `DotNetSdkRoslyn/csc.dll` 自查。以当前 Bee 的 `200b0aE.dag/*.rsp` 为引用和编译选项来源，重新枚举当前源码，依次编译 Runtime、Editor、EditMode、PlayMode，后者引用本次临时编译的 Runtime/Editor 引用程序集。输出仅写测试目录的临时子目录，结束删除；不覆盖 Library。
- 四个程序集均 0 编译错误。Runtime 有现存 `SpeedLinesView.cs:48` 的 CS0618 警告。csc 自查只能确认类型和语法，不能证明测试通过。
- 静态发现的契约差异：`Chapters.RejectUnknownKeys` 对章字段只报告 `chapter #1`，没有实际 id。`Parse_UnknownChapterKey` 按契约要求断言 `ch1`，预计运行时会失败；请实现方修正诊断，或由 lead 明确裁决。未修改生产文件。
- `LevelStyleResolver` 没有风格表注入接口；当前测试通过随包表和章节覆盖验证裁决所需的优先级与沙盒行为。表文件缺失/损坏、缺省名为空时回退 Greybox 未注入测试，因为本任务禁止写表文件。
- 未启动 Unity，尚不能确认 JsonUtility 的所有负例、场景/UXML 绑定、Input System 机器人路线、标题卡和章末画面的实际显示、完整 autoplay、日志及落盘断言的运行结果。需要 lead 跑 EditMode/PlayMode；构建内 `-autoplay`、场景指纹、截图和构建验证仍由 lead 执行。
