# 章节系统 — 实现契约（lead 冻结，改动需经 lead）

背景：用户规划（2026-11-07）：每章 6–12 关；首个公开版本至少 3 章；第 1 章（新手教程）= 现有 6 关（01–06）；第 1、2 章共用一种风格，第 3 章换另一种，之后每个大章换风格；**不在 02 与 03 之间加过渡关**。本 Sprint 只做**章节机制本身**（数据、流程、菜单、存档、风格按章节解析），不做新关卡内容。

## 1. 数据：`Assets/_Project/Resources/Chapters.json`（运行时读取，Editor 生成器也读）
```json
{"chapters":[
  {"id":"ch1","titleKey":"chapter.ch1.title","subtitleKey":"chapter.ch1.subtitle","style":"Art_v2",
   "levels":["Level_01_Entry","Level_02_Rotation","Level_03_Connection","Level_04_Gravity","Level_05_Recursion","Level_06_Outside"]},
  {"id":"ch2","titleKey":"chapter.ch2.title","subtitleKey":"chapter.ch2.subtitle","style":"Art_v2","levels":[]},
  {"id":"ch3","titleKey":"chapter.ch3.title","subtitleKey":"chapter.ch3.subtitle","style":"Art_v2","levels":[]}
]}
```
- `levels` 为空 = 章节**尚未发布**：菜单里显示为 COMING SOON 且不可进入（`IsPlayable == false`）。ch2 / ch3 先占位，风格先写 `Art_v2`（后续由风格线改）。
- 校验（EditMode 可测的纯函数 `Chapters.Parse(string json)`，抛 `FormatException` 点名章节与键）：id 唯一非空；`levels` 里的关卡必须存在于 `Data/Levels/*.json`（Editor 校验，运行时不查）；一个关卡只能属于一章；`titleKey` / `subtitleKey` 必须在 `UiStrings.json` 里有中英；`style` 必须是 `LevelStyles` 支持的风格名。未知键报错。

## 2. API（`NullSpace.Core`，冻结）
```csharp
public sealed class ChapterInfo { string Id; string TitleKey; string SubtitleKey; string Style; IReadOnlyList<string> Levels; bool IsPlayable => Levels.Count > 0; }
public static class Chapters {
  public static IReadOnlyList<ChapterInfo> All;           // 文件顺序
  public static ChapterInfo Of(string levelId);            // null = 不在任何章节
  public static ChapterInfo ById(string id);
  public static int IndexInChapter(string levelId);        // 0-based，不在章内 = -1
  public static string NextLevelInChapter(string levelId); // 章内下一关，章末 = null
  public static ChapterInfo NextChapter(ChapterInfo c);    // 下一个 IsPlayable 的章；没有 = null
  public static Dictionary<string, ChapterInfo> Parse(string json) / static ParseTable(...)  // 纯函数，供测试
}
```
- **`LevelSequence` 保持现有 API 不变**（`Levels`、`First`、`IndexOf`、`Contains`、`Next`、`IsLast`、`Number`、`DisplayName`），改为从 `Chapters` 展平（所有可玩章的关卡按章 / 章内顺序）。`Number` 仍是全局序号（"01"…），另加 `LevelSequence.NumberInChapter(levelId)`（"1-01"形式的显示串：`章号-章内序号`，例如 `1-03`）；HUD / 菜单显示用哪一种由本契约 §4 决定。现有所有调用方和测试不得需要改动（若必须改，列在汇报里由 lead 批准）。
- 数据来源缺失 / 非法时：记录错误并回落到原硬编码的六关（保证构建不会因为配置坏掉而起不来）。

## 3. 流程（`LevelFlowDirector` / `LevelFlow` / `GameProgress`）
- 章内关卡完成 → 存档 → 载入下一关（行为同今天）。
- **章末**（`NextLevelInChapter == null`）：
  - 如果关卡有 `goal.ending`（目前只有 06）：照常放结尾演出（`EndingDirector`），**但演出结束后不再标记"全游戏通关"，而是标记本章完成**（`GameProgress.MarkChapterCompleted(chapterId)`），回主菜单；主菜单高亮下一章。
  - 否则（非 ending 关）：显示**章节完成画面**（新 UI：`CHAPTER n COMPLETE` + 章标题 + 用时 / 旋转 / 连接合计，按确认返回主菜单；下一章可玩时多一个 CONTINUE TO CHAPTER n+1 按钮）。
- `GameProgress.GameCompleted`：语义改为"所有**已发布**章节都完成"（派生值）。旧存档（只有 `completed` 的关卡列表 / `gameCompleted`）必须无损迁移：第 1 章 6 关都在 completed 里（或旧 `gameCompleted == true`）→ ch1 视为完成。**存档文件格式只做加法**（新增 `chaptersCompleted` 数组，缺省按 completed 关卡推导），旧文件读新代码、新文件读旧代码都不得崩。
- 章节解锁：章内第 1 关随上一章完成解锁；第 1 章始终解锁；章内逐关解锁规则与今天的选关一致。

## 4. UI（UI Toolkit，只加 UXML/USS 与 `UiText` 键，不碰 HUD.uss / Theme*.uss 现有规则；`Theme*.uss` 归美术线）
- **主菜单**：CONTINUE / NEW GAME / CHAPTERS / SETTINGS / QUIT。CHAPTERS → 章节列表（每章：标题、副标题、`n/m` 完成度；未发布章显示 COMING SOON 且不可点）→ 点进去 = 该章选关（沿用今天的选关规则）。
- **关卡标题 / HUD / 暂停 / 完成画面**里的关卡编号用 `章号-章内序号`（`1-03`），名称仍是 `level.<id>`。全局序号 `Number()` 保留给日志和测试。
- 章节完成画面与章节标题卡（进入每章第 1 关时淡入 2 s 的 `CHAPTER 1 / THE TUTORIAL` 卡，可被任意键跳过，减少运动档直接淡入）。
- 新增文案全部中英双语入 `Resources/UiStrings.json`；**新增中文后必须重建字体子集**（`Tools/subset_ui_font.py`），`FontCoverageTests` 会拦。`NoHardcodedUiTextTests` 不得回归。

## 5. 风格按章节解析（生成器侧，与美术线对齐）
- `Data/Styles/LevelStyles.json` 现状是"关卡 → 风格"。新规则：**关卡所属章节的 `style` 优先；不在任何章节的关卡（Prototype、沙盒）仍用 `LevelStyles.json`（缺省 Greybox）**。`LevelStyles.json` 里写了某个序列关卡的条目 = 对章节风格的**逐关覆盖**（允许，用于试验）。
- 解析函数：`LevelStyleResolver.StyleNameFor(levelId)`（纯函数，EditMode 可测；放 `Scripts/Editor/`）。`ArtLevelStyle` / 生成器通过它取风格名，其余逻辑不变。**现有 6 关输出的场景必须逐字节不变**（`LevelSceneFingerprint` 证明）。
- 每章的"情绪档"表继续按关卡 id 键（S11 契约），不随章节改。

## 6. 工具与 autoplay
- `-autoplay`：不带 `-level` 时从主菜单 New Game 起按**所有已发布章**顺序跑（现在 = ch1 六关 + Prototype_01）；日志里 `[Autoplay] PASS <level>` 不变；章末完成画面 / 章节标题卡不得卡住自动通关（autoplay 需识别并确认）。
- `-level X` 行为不变（沙盒、原型、序列关卡）。
- `[Playtest]` 日志追加：`chapter_start chapter=<id>`、`chapter_complete chapter=<id> time=<s> levels=<n>`；现有事件的字段不变。

## 7. 文件归属
| 谁 | 可写 |
|---|---|
| kimi（实现） | `Scripts/Core/{Chapters,LevelSequence,GameProgress,LevelFlow,LevelInfo}.cs`、`Scripts/Puzzles/{LevelFlowDirector,AutoplaySession}.cs`、`Scripts/UI/{MainMenuView,GameMenuView,HUDController}.cs`（仅编号 / 章节相关）、新 `Scripts/UI/ChapterView.cs`、`UI/MainMenu.uxml`、`UI/LevelFlow.uss`（新章节样式可加在这里，**不改 HUD.uss 现有规则**）、新 `UI/Chapter*.uxml/uss`、`Resources/Chapters.json`、`Resources/UiStrings.json`（新键）、新 `Scripts/Editor/LevelStyleResolver.cs`、`LevelSceneGenerator.cs`（仅风格解析一行）、`Tools/subset_ui_font.py` 的运行 |
| codex（测试） | `Tests/**` |
| 美术线 | 读 `Chapters.json`；`Theme*.uss` 与新风格；章节标题卡的美术（后续） |
| 只读 | 关卡 JSON、`Art/**`、`Scripts/Editor/Art*`、`Resources/LevelAudioMoods.json`、`Data/Styles/LevelMoods.json`、玩法 / 音频代码 |

## 8. 测试（codex，实现后写）
EditMode：`Chapters.Parse`（各类错误、空章、重复关卡、缺文案键）、`LevelSequence` 展平后与旧六关逐项相同（回归）、`LevelStyleResolver` 优先级（章节 > LevelStyles > 缺省；沙盒不受章节影响）、旧存档迁移（只有 completed / gameCompleted 的旧 JSON → ch1 完成；新文件读旧代码用旧 schema 样例不崩）、`UiStrings` 章节键完整性。PlayMode：主菜单章节列表（ch1 可进、ch2 / ch3 COMING SOON 不可进）、章内选关解锁、06 结尾后回主菜单且 ch1 标记完成（`GameCompleted` 因 ch2/ch3 未发布而为 true 的语义要有测试）、章节标题卡出现并可跳过、章节完成画面（用一个临时测试用章节配置覆盖 `Chapters` 数据源的注入点——实现要提供只读注入口 `Chapters.OverrideForTests(json)`）、`-autoplay` 全序列仍 PASS。

## 9. 验收（lead）
`Tools/verify.sh play` 全绿；`LevelSceneFingerprint` 对全部现有关卡逐字节不变；macOS 构建 0 错误；构建内 `-autoplay` 全序列 PASS；用旧存档（备份的 `progress.json`）启动不丢进度；我在构建里看主菜单章节列表 / 章标题卡 / 章末画面的截图。
