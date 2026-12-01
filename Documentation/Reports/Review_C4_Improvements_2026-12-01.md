# 第 4 章改进代码审查 · 2026-12-01

审查提交 `c30589c8`，在 `codex-misc-1201d`（基线 `93d5b5ae`）上追到生成器、场景初始化、设置、重置、读档和切关。下文的 `Scripts/`、`Tests/` 和 `UI/` 路径都相对 `Assets/_Project/`。行号指工作区，注明提交版本的行号除外。

已证实 **高 0、中 5、低 7**。推断另有 3 项。这里的「已证实」指能从代码走通触发路径，不代表已在游戏里重现。提交说明里的 EditMode 4086/4086、PlayMode smoke + LevelC4* 117/117 是原作者的结果。

## 已证实

| 编号 | 严重程度 | 触发、后果与证据 | 处理 |
|---|---|---|---|
| 1 | 中 | 完成学校，等章末音乐进入压低背景声的阶段，再从完成画面 Reset。学校用通用镜头，`Shot == null`，但 `UpdateOutroAudio` 仍把 Music 和 Ambient 的总线系数降到 0.22。原 `StopOutroAudio` 只在 `Shot != null` 时恢复，原场景留在压低后的音量。第 5 章的分镜有 `Shot`，当时能恢复。见提交版 `Scripts/Puzzles/ChapterOutroDirector.cs:82–129,343–370,484–495` 和 `Scripts/Puzzles/PuzzleDirector.cs:662–670`。 | 已修。实际写了压低系数的章末负责恢复。同场景重复清理只恢复一次。 |
| 2 | 中 | 画过粉笔或进过球后整关 Reset，下一次扫描即重新解锁这两项。Tracker 清空集合，却继续读累计的 `DabCount` 和 `Catches`。粉笔 Reset 只清纹理和笔划状态，足球 Reset 只归位，计数仍非零。见提交版 `Scripts/Puzzles/SchoolMemoryTracker.cs:56–95`、`Scripts/Props/SchoolChalkboard.cs:130–140,245–249`、`Scripts/Rendering/SchoolFootball.cs:85–96`、`Scripts/Rendering/SchoolGoalNet.cs:65–95`。 | 已修。整关 Reset 记录计数基线，新笔划和进球才计入新一轮。 |
| 3 | 中 | 在学校打开扫描器地图，切到另一个楼层。平面随选中楼层切换，玩家点有同楼层判断，但门点仍来自玩家房间的 `current.Doors`，既未按楼层过滤，也没有随楼层重建。绘制直接用当前平面的变换。结果是门点数据落在错误楼层，位置与实际门不对应。见 `Scripts/UI/ScannerView.cs:169–174,485–509`、`Scripts/UI/FloorPlanView.cs:205–215`。 | 仅报告。修复点在本次锁定的 `ScannerView`。 |
| 4 | 中 | 两次 0.2 s 扫描之间开关柜门、窗、水龙头或录音机，最终状态回到原值，Tracker 漏记已经发生的交互。进球走相反的代理误差。`SchoolGoalNet.Catch` 先增 `Catches`，再用 `speed > 1.5f` 返回给足球，低速碰网也会被 Tracker 当作进球。见 `Scripts/Puzzles/SchoolMemoryTracker.cs:73–102`、`Scripts/Props/SchoolTapeRecorder.cs:42–49`、`Scripts/Rendering/SchoolGoalNet.cs:65–95` 和 `Scripts/Rendering/SchoolFootball.cs:155–164`。 | 仅报告。确实发生的互动和有效进球需要道具或足球提供事件。范围超过 Tracker 的小修。 |
| 5 | 中 | 缺室内乐采样时启动学校合成动机，中途调低总音量或音乐音量，当前动机的源只保留起播时的设置。章末采样声部同理，修改设置后只有 pad 和后发声部更新。第 5 章章末声部已有同一问题。见提交版 `Scripts/Audio/SchoolMusicDirector.cs:478–481`、`Scripts/Puzzles/ChapterOutroDirector.cs:367–451,470–481` 和 `Scripts/Audio/AudioBus.cs:72–86,124–140`。 | 已修。学校动机注册 Music 总线。章末声部每帧用各自原始增益乘当前总音量和音乐音量，保留两章现有的音符、增益和时间。 |
| 6 | 低 | 进入学校生成 304 窗框，再切关或回主菜单。四条窗框共用一个运行时 `new Material`，原 `OnDestroy` 只释放合成 clip。销毁 cue 组件时，挂在 304 下的独立 rig 也没有被回收，正常卸载场景时它随房间销毁。见提交版 `Scripts/Puzzles/SchoolBridgeCue.cs:49–53,71–119`。 | 已修。组件释放材质及 rig，内置立方体网格仍由 Unity 管理。 |
| 7 | 低 | 播放桥段或记忆的提示音后立刻 Reset。Reset 原先只重置记忆集合、提示时钟和光效，源仍可播完。学校音乐 Reset 和章末 Stop 还以 `isPlaying` 为停止条件，已 Pause 的源会被跳过。见提交版 `Scripts/Puzzles/SchoolBridgeCue.cs:56–61,161–165`、`Scripts/Puzzles/SchoolMemoryTracker.cs:56–60,118–128`、`Scripts/Audio/SchoolMusicDirector.cs:194–211,334–345`、`Scripts/Puzzles/ChapterOutroDirector.cs:484–495`。 | 已修音频，Reset/Stop 直接停止对应音源。HUD 里的上一条记忆 toast 仍走原有到期时间，见 `Scripts/UI/HUDController.cs:403,909–917`。 |
| 8 | 低 | 学校音乐每帧调用 `ReachedZones().Count`，该方法每次新建 `List<string>`。没有 RoomGraphManager 时，0.5 s 冷却也被绕过，每帧重找图和仍未找到的引用。见提交版 `Scripts/Audio/SchoolMusicDirector.cs:244,305–314`、`Scripts/Puzzles/ZoneProgress.cs:38–46`。 | 已修。按已缓存的分区表计数，查找始终遵守 0.5 s 间隔。 |
| 9 | 低 | 第一次进每个音乐分区，在 `Update → StartCrossfade → GetPaletteClip → SynthesizePalette` 同步生成 PCM。每种素材先分配 5,997,600 B 的 17 s 原始双声道数组和 5,644,800 B 的 16 s 裁剪数组，再建 AudioClip、传 PCM。六种首次访问分别发生，clip 缓存到离开场景。章末 pad 也在首次开始镜头时同步生成。见 `Scripts/Audio/SchoolMusicDirector.cs:297–301,358–367,606–665`、`Scripts/Puzzles/ChapterOutroDirector.cs:295–300,510–536`。 | 仅报告。同步工作和分配确定，帧时影响需实测。预热时机、缓存和加载预算由 lead 决定。 |
| 10 | 低 | 阅读 `SynthesizeSchoolOutroPad` 会看到第 5 章 D 日间 / A 夜间的 XML 说明，真正的 Monument 方法没有这段。见提交版 `Scripts/Puzzles/ChapterOutroDirector.cs:498–531`。 | 已修。原说明移回 Monument，学校方法标注 F 大调。 |
| 11 | 低 | 清空 Volume 的 override，或破坏桥段的触发和收尾，现有新 PlayMode 用例依然只测 Volume 存在且完全没断言桥段。把 section 改成有标题但无有效线段也能过 PlayMode 断言。进入 LT 测到的是任意非空教学文字，录音机只测总数 ≥1，未测前后差值、重复和 Reset。见 `Tests/PlayMode/LevelC4ImprovementsPlayTests.cs:27–78`。 | 仅报告 PlayMode 缺口。允许修改的 EditMode 文件补了 Reset 计数、章末调音量和恢复总线的回归断言。 |
| 12 | 低 | 在桥段条件成立那帧暂停，或 Reset 已排队但还没到黑帧。原逻辑先设 `Spent` 和播 chime，之后才用 `Time.deltaTime` 更新视觉，暂停也能消费尚未播的提示。记忆第一次扫描的初值为零，原逻辑也可在零步长启动。见提交版 `Scripts/Puzzles/SchoolBridgeCue.cs:124–143`、`Scripts/Puzzles/SchoolMemoryTracker.cs:72–82`。 | 已修。零步长不启新提示，桥段开播还要求 Playing 且没有排队的 Reset。 |

## 推断

| 严重程度 | 触发和可见风险 | 证据与复核 |
|---|---|---|
| 中 | 在两段床轨的 4 s 淡化未结束时再换区，可能产生电平跳变。 | `StartCrossfade` 直接调换 A/B 并将 blend 归零，未从当前两条增益开始，再给入轨换 clip。需在跨区后立刻回头及快速 Undo 各试听一次，并记录两条源的增益。见 `Scripts/Audio/SchoolMusicDirector.cs:358–383`。 |
| 低 | 玩家在剖面排除的北翼、或光路超出已显示房间时，剖面线段可能被截断或画进上方楼层图。 | `Section.Bounds` 只含已见房间，所有 3D 光段与玩家仍投影，绘制未按剖面区域剪裁。平面与剖面是否重叠取决于 UI 实际布局。见 `Scripts/UI/SchoolSectionPlan.cs:75–118`、`Scripts/UI/FloorPlanView.cs:107–120,243–270`。 |
| 低 | 如果学校 Ambient 已启用而图对象暂缺，学校分支会每帧查找；找到空房间列表时也可能提前置 reverb 已完成。 | `Scripts/Audio/AmbientDirector.cs:391–402,431–442`。标准生成场景有图，未找到正常游玩持续缺图的路径，保留为非标准启动场景的风险。 |

## 状态、设置和共用代码

| 检查项 | 结果 |
|---|---|
| 整关 Reset、区域重置、Undo、读档 | 整关发 `PuzzleReset`，修后记忆清零且桥段重新可触发。区域重置发独立的 `ZoneReset`，Undo 发 `Undone`，两个学校脚本均未监听，因此维持本次会话的记忆和 `Spent`。区域重置会重置各学校道具，Tracker 已收集的集合仍在。读档建立新场景时两个集合从初始值开始，快照不存这些字段。当前返回探索只开放给第 5 章（`Scripts/Puzzles/PostGameReturn.cs:17`）。见 `Scripts/Puzzles/PuzzleDirector.cs:771–784,793–837,859–881`、`Scripts/Props/SchoolProp.cs:39–58`。 |
| 切关、回主菜单、重新开始 | 查过，修复表以外没发现重复注册或学校专属 clip 跨场景保留。`PuzzleDirector.Start` 按关卡 id 挂三个学校组件，各自退订 `PuzzleReset`。学校音乐、桥段、记忆、章末分别持有并销毁合成 clip，采样由 SoundBank 管。单场景加载也会在 `AmbientDirector.OnSceneLoaded` 重置总线。学校 wash/dust 仅在生成阶段建网格和材质，运行时用 MaterialPropertyBlock 更新。见 `Scripts/Puzzles/PuzzleDirector.cs:217–225`、`Scripts/Core/LevelFlow.cs:22–38`、`Scripts/Audio/AmbientDirector.cs:131–162`、`Scripts/Rendering/{SchoolLightWash,SchoolSunDust}.cs`。 |
| 暂停、音量、舒适档 | 学校音乐和章末源底层调用 Pause/UnPause，桥段和记忆 chime 走 Sfx 总线，已开始的两个 Sfx one-shot 仍继续，环境底声也走原有未缩放时钟。Reduce Motion 让桥段用单脉冲并跳过通用章末镜头，学校 pad 与镜头一起跳过。Fast/普通档都走通用章末时长。光洗/灰尘变化用缩放时间，灰尘 shader 本身用 `_Time` 漂移与闪动，无舒适档分支。见 `Scripts/Core/GamePause.cs:41–46`、`Scripts/Puzzles/ChapterOutroDirector.cs:67–76,343–371`、`Scripts/Rendering/SchoolLightWash.cs:43–68`、`Scripts/Rendering/SchoolSunDust.cs:38–54`、`Art/Shaders/SHD_Boullee_SunDust.shader:44,56`。 |
| 第 5 章章末 | 查过，没发现该提交改变第 5 章日/夜旋律、选段、阈值或镜头。分镜提前进入 `StartOutroAudio`，它明确关掉学校标志，原 8 s pad 合成未改。修复共用的实时音量与总线清理后，仍用原增益和原调度。见 `Scripts/Puzzles/ChapterOutroDirector.cs:97–108,304–325,406–474,541–590`。 |
| 影响其他章 | 查过，没发现新的跨章路径。Ambient 和 WorldFeedback 的新增分支有学校 id 条件。PropAudio 只改学校录音机使用的 `TapeProgram`。HUD 增加的提示有学校 id 条件，Scanner 只在学校附上剖面、门点和玩家点，FloorPlanView 普通 `Show` 会清除这三项。USS 仍给 Monument 同样的 440 px；学校用独立类名。LevelNames 的隐式键查找加了精确的关卡和房间 id，显式 nameKey 优先，提交只加了学校房间键。见 `Scripts/{Audio/AmbientDirector.cs:178–200,Audio/WorldFeedbackAudio.cs:120–125,Props/PropAudio.cs:245–269,UI/HUDController.cs:255–266,UI/ScannerView.cs:480–513,UI/FloorPlanView.cs:52–71,Rooms/LevelNames.cs:23–32}` 和 `UI/HUD.uss:257–262`。 |
| 外观契约 | 查过，没发现新碰撞体。学校新增网格、面片和建筑件走只加 MeshFilter/MeshRenderer 的工具，灯和 Volume 也无碰撞体。运行时桥段创建内置 Cube 后立即移除 Collider。`LevelPresentationBuilder` 在装饰前后比较 Collider 签名。见 `Scripts/Editor/SchoolDressing.cs:82–88,188–205,240–248,811–952`、`Scripts/Editor/SchoolLevelStyle.cs:138–181`、`Scripts/Editor/LevelPresentationBuilder.cs:98–105,129–150`、`Scripts/Puzzles/SchoolBridgeCue.cs:108–123`。 |
| 测试质量和音频表 | `LevelAudioMoodTests` 的更新合理。`ExpectedIds` 从 7 个加到 8 个，数量改为 `ExpectedIds.Length`，仍对解析表和 Resources 查询作精确集合比较。JSON 对比确认原 7 项字段和值完全相同。新 EditMode 用例真实读取 PCM 并检查长度、有限值、峰值和首尾差，也验证剖面房间选择和玩家投影。现有断言仍缺两条声道各自的分布基准、剖面线段位置和联动条件。见 `Tests/EditMode/LevelAudioMoodTests.cs:13–49` 和 `Tests/EditMode/SchoolImprovementsTests.cs`。 |

## 需要 lead 决定

- 记忆和桥段的范围。`PuzzleReset` 明确开始新一轮，但文档没有规定区域重置、Undo、从主菜单继续是否应撤销记忆或重新允许桥段。桥段说明「每轮一次」支持保留 `Spent`，仍需明确「一轮」是否跨检查点重启。当前工作遵守现有事件边界。
- 暂停与舒适策略。已开始的短 Sfx 是否随暂停冻结，以及减少运动是否还应停止灰尘动画、保留纯音频的学校章末，需要分别定规则。当前章末 pad 绑定镜头。
- 剖面如何画北翼光段和剖面外的玩家。同步合成是否移到载入淡入期间，需先定帧时与内存预算。

## 验证与文件

新增本报告。修改 `Scripts/Audio/SchoolMusicDirector.cs`、`Scripts/Puzzles/SchoolBridgeCue.cs`、`Scripts/Puzzles/SchoolMemoryTracker.cs`、`Scripts/Puzzles/ChapterOutroDirector.cs` 和 `Tests/EditMode/SchoolImprovementsTests.cs`。

用 Unity 6000.3.28f1 自带 Roslyn 离线编译工作区的 318 个 Runtime C# 文件和改动的 EditMode 测试文件。引用主工作区的 `Library/ScriptAssemblies` 及编辑器参考程序集，输出在 `/tmp/nullspace-d-offline`。Runtime 编译退出 0，23 条已有源码警告。EditMode 测试文件编译退出 0，无警告。没有运行 Unity、测试、构建或 Blender，也没有验证实际画面、听感、手感或帧时。
