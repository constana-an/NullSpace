# 章节系统 v2：翼、解锁与显示 — 实现契约（lead 冻结，改动需经 lead）

依据：`Architecture/ChallengeLevels_Plan.md` §1、§7、§9（用户 2026-11-07 决定：每章 = 教学关 → 2–3 条并行翼 → 终章，完成任意 2 条翼解锁终章；第 1 章也有翼，06 作第 1 章终章）。在 v1（`Chapters_Design.md`，已实现）之上**加法式**扩展：没有 `structure` 的章节行为与 v1 完全相同。

## 1. 数据（`Resources/Chapters.json`，每章可选 `structure`）
```json
{"id":"ch1", ..., "levels":["Level_01_Entry", ..., "Level_06_Outside"],
 "structure":{
   "teaching":["Level_01_Entry","Level_02_Rotation","Level_03_Connection","Level_04_Gravity","Level_05_Recursion"],
   "wings":[ {"id":"w_b","letter":"B","titleKey":"wing.ch1.b.title","subtitleKey":"wing.ch1.b.subtitle",
              "levels":["Level_C1_B1_BurnTheBridge","Level_C1_B2_TheRelay"]} ],
   "wingsRequired":1,
   "finale":"Level_06_Outside" }}
```
- `levels`（v1 字段）仍是**全部关卡**的展平列表，顺序 = 教学 → 各翼（按声明顺序）→ 终章；v1 的所有消费者（`LevelSequence`、`Of`、`NextLevelInChapter` 的旧语义）继续可用。解析时校验 `levels` 与 `structure` 里出现的关卡**集合相同**。
- `wings` 可以为空；`wingsRequired` 取值 0..wings.Count。**开发期间第 1 章先只有 `w_b` 一条翼（`wingsRequired: 1`）**；最终目标是 3 条翼、`wingsRequired: 2`，只改数据，不改代码。`letter` 为 "A"/"B"/"C"（唯一，决定显示编号，与是否已建好无关）。
- 校验（`Chapters.ParseTable`，抛 `FormatException`，**消息点名章 id 和翼 id / 键**）：`finale` 属于 `levels` 且不在教学 / 翼里；同一关卡只属一处；翼 id、letter 唯一且非空；每条翼至少 1 关；`wingsRequired ≤ wings.Count`；`wings` 非空时 `teaching` 至少 1 关；标题 / 副标题键在 `UiStrings.json` 里有中英。未知键报错（沿用 v1 的 JSON 键遍历器，扩展到 `structure` / `wings` 的嵌套对象）。

## 2. API（`NullSpace.Core`，在 v1 上追加，旧签名不变）
```csharp
public sealed class WingInfo { string Id; string Letter; string TitleKey; string SubtitleKey; IReadOnlyList<string> Levels; }
public sealed class ChapterInfo { ... + bool HasStructure; IReadOnlyList<string> Teaching; IReadOnlyList<WingInfo> Wings;
                                   int WingsRequired; string Finale; }
public enum LevelRole { Teaching, Wing, Finale }          // 无 structure 的章里一律 Teaching，最后一关不是 Finale
public static class Chapters {
  public static LevelRole RoleOf(string levelId);
  public static WingInfo WingOf(string levelId);            // 不在翼里 = null
  public static string NextLevel(string levelId);           // v2 的"下一关"：教学末 → null（交给翼选择画面）；翼内线性；翼末 → null；终章后 null
  public static bool NeedsWingSelect(string levelId);       // 当前关刚好是教学末或翼末（且本章有翼）
}
public static class LevelSequence { + string DisplayNumber(string levelId); }   // 教学 "1-03"，翼 "1-B2"，终章 "1-F"；无 structure 沿用 "1-03"
public sealed class GameProgress { + bool IsWingCompleted(string chapterId, string wingId);
                                   + int CompletedWingCount(string chapterId);
                                   + bool IsFinaleUnlocked(string chapterId);
                                   + bool IsLevelUnlocked(string levelId); }       // 全部解锁规则的唯一入口（菜单与流程都走它）
```
`LevelSequence.Number(levelId)`（全局序号 "01"…）保持不变，仍给日志和测试用；展平顺序与 `levels` 一致。

## 3. 解锁与流程规则（`GameProgress.IsLevelUnlocked` 实现，纯逻辑，可单测）
- 教学关：线性，第 1 关随章解锁（章解锁规则同 v1）。
- 翼内关卡：**最后一个教学关完成后，所有翼同时解锁**；翼内第 1 关随翼解锁，翼内后一关在前一关完成后解锁。已完成的翼可随时重玩。
- **终章**：`CompletedWingCount ≥ WingsRequired` 时解锁（一条翼"完成" = 它的所有关卡都已完成）。`WingsRequired == 0` 或章内没有翼时，终章在最后一个教学关完成后直接解锁（即 v1 线性）。
- **旧存档迁移（必须无损）**：如果 `completed` 里已有该章终章（如 `Level_06_Outside`），视为终章已解锁且本章已完成；各翼显示为未玩的可选内容，不影响章节完成状态。旧存档读新代码、新存档读旧 schema 都不得崩（存档只做加法）。
- **章节完成** = 终章完成（有 `goal.ending` 的终章先放结尾演出，再标记；v1 已有）。翼不影响章节完成状态，但在章节完成画面里列出翼的完成度（`wings 1/1`）。
- **流程**：
  - 教学关完成后：若 `NeedsWingSelect` → **翼选择画面**（见 §4）；否则载入下一关（v1 行为）。
  - 翼内关卡完成后：翼内有下一关 → 直接载入；翼末 → 翼选择画面。
  - 翼选择画面选翼 → 载入该翼第 1 个未完成的关（全完成则第 1 关）；选终章（已解锁时）→ 载入终章。
  - 无 `structure` 的章节：行为与 v1 完全相同。

## 4. UI（UI Toolkit；不碰 HUD.uss / Theme*.uss 现有规则；样式写在 `LevelFlow.uss` 或新 `Wings.uss`）
- **翼选择画面**（新：`UI/WingSelect.uxml` + `WingSelectView.cs`，由 `GameMenuView` / `LevelFlowDirector` 挂载，像 v1 的章节完成画面那样运行时加载，不改生成场景）：标题 `CHAPTER 1 / CHOOSE YOUR PATH`；每条翼一张卡（letter、标题、副标题、`n/m` 完成度、已完成打勾）；翼数达到 `WingsRequired` 后出现 **FINALE 卡**（未解锁时灰显并写 `COMPLETE n MORE WING(S)`）；底部 MAIN MENU；键盘 / 手柄焦点可达；减少运动档无淡入。
- **主菜单 CHAPTERS → 章 → 选关**：按结构分组显示：TEACHING（1-01…）、WING B（1-B1…）、FINALE（1-F），锁定态用 `IsLevelUnlocked`。
- **HUD / 暂停 / 完成画面**里的关卡编号用 `DisplayNumber`（教学 `1-03`、翼 `1-B2`、终章 `1-F`）。
- 新文案全部中英入 `UiStrings.json`，**新增中文后必须重建字体子集**（`Tools/subset_ui_font.py`）；`NoHardcodedUiTextTests`、`FontCoverageTests` 不得回归。

## 5. `-autoplay`、日志与测试注入
- `-autoplay` 不带 `-level`：**最短必经路径** = 教学全部 → 前 `WingsRequired` 条翼（按声明顺序）→ 终章；`-autoplay -allwings` 跑所有翼。翼选择画面与翼关卡不得卡住自动通关；**路径上的每个关卡都必须有注册的 autoplay**，没有就明确报错失败（目前第 1 章的翼关卡还没建，所以当前数据下 `w_b` 的两关没有 autoplay 时，只要翼关卡在 `Data/Levels` 里不存在，就不得出现在 `Chapters.json` 里——**kimi 写完后第 1 章的 `structure.wings` 保持为空数组**，翼数据由关卡落地时再加）。
- `[Playtest]` 追加：`wing_select chapter=<id>`、`wing_start wing=<id>`、`wing_complete wing=<id> time=<s> levels=<n>`；现有事件不变。
- 测试注入：`Chapters.OverrideForTests(json)` 已支持 `structure`；`GameProgress` 可用 `FilePathOverride` 指向临时存档。

## 6. 文件归属
| 谁 | 可写 |
|---|---|
| kimi（实现） | `Scripts/Core/{Chapters,LevelSequence,GameProgress,LevelFlow}.cs`、`Scripts/Puzzles/{LevelFlowDirector,AutoplaySession}.cs`、`Scripts/UI/{MainMenuView,GameMenuView}.cs`、新 `Scripts/UI/WingSelectView.cs`、`UI/{MainMenu.uxml,HUD.uxml,LevelFlow.uss}`、新 `UI/WingSelect.uxml`、新 `UI/Wings.uss`、`Resources/Chapters.json`（只加 `structure` 字段支持；ch1 的 `wings` 保持 `[]`，`teaching` 与 `finale` 填好）、`Resources/UiStrings.json`、`Scripts/Editor/ChaptersValidation.cs`、`Tools/subset_ui_font.py` 的运行 |
| codex（测试） | `Tests/**`，实现后写 |
| 只读 | 关卡 JSON、美术、音频、玩法代码、其他线正在改的文件 |

## 7. 测试（codex，实现后）
EditMode：`Chapters.ParseTable` 的 structure 各类错误（点名章 / 翼 / 键）、`levels` 与 structure 集合一致、`wingsRequired` 越界、letter 重复、`RoleOf` / `WingOf` / `NextLevel` / `NeedsWingSelect`、`DisplayNumber`（"1-03" / "1-B2" / "1-F"）、`IsLevelUnlocked` 真值表（0 / 1 / 2 / 3 条翼完成 × `WingsRequired` 0 / 1 / 2 × 终章是否可进）、旧存档迁移（06 已完成 → 终章已解锁且章已完成；新存档被旧 schema 读取不崩）、无 structure 的章与 v1 行为完全相同（回归）。PlayMode：翼选择画面（教学末出现、选翼载入第 1 个未完成关、翼末返回、终章卡灰显 / 可进、焦点可达）、主菜单分组显示与锁定、`-autoplay` 路径选择（用 `OverrideForTests` 构造一个带 2 条翼的临时章节，验证只跑必经翼，`-allwings` 跑全部）。

## 8. 验收（lead）
`Tools/verify.sh play` 全绿；现有关卡场景指纹逐字节不变；现有 `Chapters.json`（ch1 `wings: []`）行为与 v1 一致；macOS 构建 0 错误；构建内 `-autoplay` 全序列 PASS；旧存档（备份的 `progress.json`）启动不丢进度；翼选择画面和分组选关的截图（用 `OverrideForTests` 构造）我来看。

## 9. v2.1 multi-level finale（多关终章）

- `structure.finale` 接受原有字符串，或按游玩顺序排列的 1–4 个关卡 id 数组。空字符串、空数组、空 id、重复 id、与教学或翼重叠的 id 均报错，消息包含章 id。第 1 章仍用 `"finale":"Level_06_Outside"`，不改现有章节数据，也不新增第 3 章关卡。
- `ChapterInfo.FinaleLevels` 返回终章关卡列表；字符串对应单元素列表。`Finale` 保留为第 1 关入口，`LastFinale` 为最后一关，`IsFinaleLevel(id)` 判断是否属于终章；列表非空即 `HasStructure`。`Levels` 按教学 → 各翼声明顺序 → 终章顺序展平。
- 终章共用原有翼完成门槛；门槛满足后，第 1 关可选，后续关卡在前一关完成后可选。终章内完成一关便直接进入下一关，只有最后一关完成才结束本章、解锁下一章；带 ending 的章末仍等演出结束后标记完成。第 1 章 06 的演出流程不变。
- 翼选择画面保留一张 FINALE 卡，进入第 1 个未完成的终章关卡，全完成后从第 1 关重玩。继续游戏在保存位置属于终章时也选择第 1 个未完成关卡；全完成后保留保存位置。选关列表逐关显示，单关编号仍为 `1-F`，多关为 `1-F1`、`1-F2` 等。`-autoplay` 按顺序跑完全部终章关卡。
- 存档版本和字段不变；加载时以最后一个终章关卡的完成记录推导章节完成，原有单关终章存档含义不变。EditMode 使用内存章节 JSON 和临时存档覆盖解析、解锁、流程回调、继续位置与 autoplay 路径；实际场景切换和演出仍由 lead 在 Unity 验证。
