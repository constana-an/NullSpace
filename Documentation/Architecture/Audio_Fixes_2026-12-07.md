# 任务单：音乐审阅后的修复（2026-12-07）

来源：lead 开的只读子代理对整个游戏音乐部分的审阅（基线 main，音乐最后一次提交 `0082750c`）。第 2、3 条 lead 已经对照代码核实；其余条目里标「可能」的，要先确认再修。

**谁做**：音乐线（`Scripts/Audio/**`、`Audio/**`、音频相关测试）。可以交给音乐会话，或者由 lead 开 subagent 执行。
**怎么交付**：按下面的顺序做，每完成一组就跑 `Tools/verify.sh auto`，全绿后本地提交（逐个 `git add` 明确路径，暂存后立刻提交）。不推送。最后把每条的结果写在本文件末尾的「完成记录」里：改了什么、测试名、没做的原因。

## 规则

- 在 `~/Dev/NullSpace` 工作；别的会话也在这个工作区里，只改本单涉及的文件。
- 不改玩法、关卡 JSON、生成器。Unity 进程查看规则见 CLAUDE.md「已知坑」：不要用 `pgrep -fl`，也不要 `pkill`。
- 每条修复都要有测试（EditMode 优先），或者写清楚为什么测不了。新测试单项 ≥ 20 s 要标 `[Exhaustive]`。
- 听感上的改动（淡出时长、收束段）在构建里实际听一遍，并在完成记录里说明听的是哪一关、哪个状态。

## P1：试玩里听得到的问题

### 1. 换区 / 换幕时现场合成铺底，导致卡帧（可能）
- **现象**：每条 16 s 立体声铺底在第一次需要时，才在主线程同步合成。按 EditMode 实测估算，第 1–3 章每条约 0.3 s，第 5 章每条约 0.6 s。合成发生在这几处：
  - 第 1–3 章第一次进可旋转房间，生成 Suspended 铺底：`ChamberMusicDirector.cs:193-198, 405-415`；
  - 第 4 章：`SchoolMusicDirector.cs:311, 456`；
  - 第 5 章：`MonumentMusicDirector.cs:254, 266, 938`，Bloom 在 945；
  - 第 6 章第一次换区或换幕：`SnowInnMusicDirector.cs:521, 1066`。
- **先确认**：在构建里（Development + Profiler，或 `-devtools` 的 F3 面板）走一次第 5 章换区，记下卡帧时长。
- **修法**（二选一，写明选了哪个和理由）：
  - (a) 关卡开始时分帧预合成：浮点运算放到 `Task`，只把 `AudioClip.Create` / `SetData` 放回主线程，每帧最多做一条；
  - (b) 离线把铺底烘成 WAV 放进 `Audio/`，Director 直接加载（要进许可登记：自有作品，生成脚本入库）。
- **验收**：换区 / 换幕那一帧的主线程音频开销 < 5 ms（构建里测）；首次进入关卡的加载时间不能明显变长（写出前后数字）。

### 2. `ChamberDecks.Crossfade` 被打断时音量跳变（已确认）
- **位置**：`ChamberEngine.cs:372-379`。交叉淡化做到一半再调用一次时，`m_Blend = 0f`：正在淡出的那层音量瞬间跳回 1，正在淡入的那层跳到 0。
- **触发**：在可旋转房间和普通房间之间、或在区域边界来回走。第 1–4 章和第 6 章都会触发；第 5 章用 `1-m_Blend` 承接，没有这个问题。
- **修法**：
  - 回到原来那一层时，用 `m_Blend = 1 - m_Blend` 承接；
  - 换成第三个 clip 时，从两层当前的权重开始淡，不能有一帧跳变。
  - 最好让第 5 章也改用共享的 `ChamberDecks`，去掉重复实现。
- **测试**（EditMode）：反复调用 `Crossfade` / `Tick`，断言 A、B 两层的音量在相邻两次 Tick 之间的变化不超过 `dt / crossfadeSeconds` 对应的量。要覆盖「回到原层」和「换第三个 clip」两种情况。

### 3. 实际发声数上限 32，没有优先级（已确认上限；超限是估算）
- **位置**：`ProjectSettings/AudioManager.asset` 里 `m_RealVoiceCount: 32`。全项目没有任何地方设置 `AudioSource.priority`。
- **估算**：第 6 章峰值可能超过 32（14 个音符声部、2 层铺底、动机、3 条环境循环、底噪 2 条、SFX 池 16、循环音效，再加章末 9 个声部）。
- **修法**：`m_RealVoiceCount` 改成 64。设置优先级：
  - 铺底和底噪 0–32（最高）；
  - 旋律音符 64–96；
  - 交互 SFX 128；
  - 远处 / 装饰性循环 160+。
- **先测**：在第 6 章峰值场景下（三幕高潮、章末）用 `AudioSettings` / Profiler 记录 playing voices 的峰值，写进完成记录。
- **注意**：`ProjectSettings` 属于共享运行时，改了会让 `auto` 跑 `play`，这是预期的。

### 4. 音乐层的 dt 不封顶（可能）
- **位置**：`GameClock.cs:22` 直接返回 `Time.unscaledDeltaTime`。场景加载帧或卡帧后的下一帧：
  - `AmbientDirector.cs:334` 的淡入一步跳满；
  - 各 Director 的 `TickQueue` 把积压的音符在同一帧一起放出。
- **修法**：只在音乐 / 环境声层把 dt 封顶为 0.1 s，例如加一个 `AudioClock.Delta`。不要改 `GameClock`，玩法也依赖它。
- **测试**：EditMode 喂一个 2 s 的 dt，断言淡入只前进 0.1 s 的量、同一 Tick 最多放出预定数量的音符。

### 5. Reset 时声部硬停
- **位置**：
  - `ChamberMusicDirector.cs:135`
  - `SchoolMusicDirector.cs:176`
  - `MonumentMusicDirector.cs:208`
  - `SnowInnMusicDirector.cs:354, 374`（第 6 章读档）
- **修法**：`StopAll` 改成 0.15 s 线性释放后再 Stop，和 PuzzleDirector 的 0.2 s 淡出对齐。读档和区域重置也走同一条路径。
- **测试**：PlayMode 或 EditMode 模拟：Reset 后 0.05 s 时声部音量 > 0，0.2 s 时 = 0 并已停止；Reset 之后不会把旧音符重新放出来。

### 6. 第 3 章章末没有收束音乐（已确认）
- **位置**：`ChapterOutroDirector.cs:140-141` 只为第 4、5 章的 staged shot 配了章末音乐。第 3 章 F3 俯瞰环绕时，室内乐只是被压到 0.14（`ChamberMusicDirector.cs:166-167`）。
- **修法**：给第 3 章做一段 6–10 s 的收束：
  - 用第 3 章自己的调式和乐器（钟琴 / 五声音阶），落在主和弦；
  - 在镜头开始上升时进入，和章节通关带对齐。
  - 第 1 章由 06 片尾接管（那里按设计只剩风声），不在本单范围；如果你觉得也需要，写进完成记录，由 lead 决定。
- **验收**：构建里 `-tour outro -level <第 3 章最后一关>` 听一遍，记录收束开始和结束的时刻。

## P2：测试和许可

### 7. 补测试
- `ChamberMusicDirector`：
  - 暂停（timeScale = 0、`GamePause`）时声部挂起，恢复后继续；
  - Music 音量为 0 时所有音乐声部静音（包括铺底和动机）；
  - Reset 后队列清空。
- 第 4、5、6 章 Director 至少各有一条「Music 音量 0 → 全静」的断言。
- 第 6 章雪声、温泉、蒸汽三条循环：设成静音后要在 0.3 s 内静下来。现在 `SnowInnMusicDirector.cs:940-1000` 是按 0.04–0.15/s 慢慢变的，要 1.7–2.5 s，需要改成「目标音量 × 设置音量」立即生效，缓变只作用于目标音量。

### 8. 许可登记补全（`Documentation/ThirdPartyLicenses/README.md`）
- VSCO 20 个文件补 SHA-256（README.md:13）。
- 取样对照表补上第 1–3 章新增 10 个采样（glock / marimba / flute / clarinet / pizz）的上游路径（README.md:26-39）。
- Kenney Impact 镜像那批和 Kenney RPG 补 SHA-256（README.md:11-12）。
- 只登记，不换素材。`art_check` 不管音频，自己逐个核对文件确实在 git 里。

## P3：小问题（时间够就做）

9. **每帧 GC**：
   - `AmbientDirector.cs:335` 每帧调 `GetActiveScene().name`，改成在场景加载事件里缓存；
   - `SnowInnMusicDirector.cs:561` 每帧 `RemoveWhere` lambda，改成缓存的委托或手写循环；
   - 有 `IReadOnlyCollection` foreach 装箱的地方，改成具体类型。
10. **暂停时底噪和风声继续响**，其他音乐都暂停：统一成暂停时把底噪和风压低到 ×0.4，不要完全停（暂停菜单里有一点空气感）。在 `S8C_Audio_Design.md` 里写一句规则。
11. **风声规律**：`AmbientDirector.cs:628-629` 的风是 8 s 循环、固定种子，阵风周期严格 4 s。改成：
    - 周期在 5–11 s 之间随机；
    - 阵风强度随机；
    - 循环加长到 ≥ 30 s，或者改成实时调制。
    目标是在 20 分钟的大关里听不出固定节拍。
12. **命名**：
    - `ChamberBed` 移到 `ChamberBed.cs`，`ChamberDecks` 移到 `ChamberDecks.cs`（类名 = 文件名）；
    - 共用的 `SoundId.MonumentPianoA3` 这类名字，如果改名牵涉太广，就在 SoundId 里加注释说明是共用的，不强制改。
13. **孤立数据**：`LevelAudioMoods.json` 里 11 行指向不在章节表里的关卡（`Level_C2_*`、`C1_B2_TheRelay`）。先确认这些关卡文件是否还存在、是否还被测试引用：
    - 关卡已删的，删掉对应行；
    - 关卡还在、只是不在章节表里的，保留并加注释。
    - 删之前在完成记录里列清单。
14. **范围外的音效**：`GreyboxPlatformPresenter.cs:49` 的平台嗡声固定 0.22，不受主音量和音效音量控制。改成走 `AudioBus` 的 SFX 音量。

## 不在本单范围

- 四个 Director 合并成基类：先修 bug。重复逻辑的清单（ResolveReferences、静止检测、暂停、开场动机、outro 压低、PadVoice ×2、HasChamberBank、样本参考频率 ×3）留作下一轮的重构依据；本单只在第 2 条顺手让第 5 章改用共享的 `ChamberDecks`。
- 新作曲、换乐器、调响度平衡。

## 完成记录

### 阶段提交与全局回归
- **P1**：`a64ed2b9`（`Tools/verify.sh auto` 全绿：EditMode 4515/4515、PlayMode 793/793 可运行项 0 失败）
- **P2**：`c6932e8c`（`Tools/verify.sh auto` 全绿：EditMode 4515/4515、PlayMode 797/797 可运行项 0 失败）
- **P3**：`b015c3da`（`Tools/verify.sh auto` 全绿：EditMode 4518/4518、PlayMode 800/800 可运行项 0 失败）

### 逐条结果（1–14）
1. **异步分帧预合成铺底（选方案 a：`Task` 后台合成 + 主线程每帧最多 1 条 `AudioClip.Create/SetData`）**
   - 改动：新增 `Assets/_Project/Scripts/Audio/AudioAsyncSynth.cs`（`AsyncClipPool<TKey>`），接入 `ChamberMusicDirector.cs`、`SchoolMusicDirector.cs`、`MonumentMusicDirector.cs`、`SnowInnMusicDirector.cs`（PlayMode 加速时钟下 `GameClock.FixedStep` 同步兜底以保确定性）；选 (a) 而非烘 WAV 以保持代码化音景与热调参数能力、且避免仓库膨胀。
   - 构建实测（`Builds/macOS-dev/NullSpace.app`，`Level_C5_Monument` `-tour`）：
     - 基线 `0082750c`（`Logs/tour-c5-base.log`）：`Room_S1` 首帧尖峰 `maxMs=2014.7`（`sec=2 636.7`）；换区帧尖峰 `sec=12 1429.0 ms`、`sec=15 807.3 ms`、`sec=18 804.8 ms`、`sec=20 824.7 ms`。
     - P1 `a64ed2b9`（`Logs/tour-c5-p1.log`）：`Room_S1` 首帧尖峰降为 `472.7 ms`（未变慢反降）；主线程 `[AudioPerf] upload` 全在 `0.45–1.88 ms`（< 5 ms，Bloom 0.45–1.02 ms、Monument 9 套铺底 1.31–1.88 ms、C3 铺底 1.29–1.32 ms）；换区时 `sec=8/10/12/14` 尖峰降为 `31.8 / 39.4 / 18.5 / 18.9 ms`。
2. **`ChamberDecks.Crossfade` 防跳变 + 第 5 章迁移**
   - 改动：`ChamberDecks` 改为返回正在淡出的原层时按 `1 - m_Blend` 承接，切向第 3 个 clip 时先等较轻层平稳归零后再替换（兼容 EditMode `!isPlaying`）；`MonumentMusicDirector.cs` 已迁移到共享 `ChamberDecks`。
   - 测试：`AudioP1Tests.ChamberDecks_InterruptedCrossfade_ReturnAndThirdClip_NeverJump`（EditMode）。
3. **64 真实发声上限 + 优先级分层**
   - 改动：`ProjectSettings/AudioManager.asset` `m_RealVoiceCount: 32 -> 64`；优先级设定：底噪/铺底 8–24（`AmbientDirector` 8/10、`BedPriority=12`、`EndingDirector` 16、`SnowInn` 次级层 20–24），动机 64–70，音符声部 `VoicePriority=72`，交互音效 `SfxPriority=128`，远景/装饰循环 `DecorLoopPriority=168`（含 `PropAudio` / 平台嗡鸣）。
   - 实测与测试：`AudioP2SnowInnPlayTests.MusicVolumeZero_SilencesAllLoopsIncludingSteamSnowfallAndOnsen_AndVerify64Voices` 在 `Level_C6_SnowInn`（Dusk/Night/Dawn + Bath）实测 `numRealVoices=64`、`peakPlayingVoices=13`（远低于 64 上限，不会触发抢道）；`AudioP1Tests.AudioPriorityTiers_MatchHierarchy`（EditMode）。
4. **音频专用 `AudioClock.Delta` 封顶 0.1 s**
   - 改动：新增 `Assets/_Project/Scripts/Audio/AudioClock.cs`（保持玩法 `GameClock` 不变），接入 `AmbientDirector`、`SoundPlayer`、`ChamberEngine` 与四章音乐 Director。
   - 测试：`AudioP1Tests.AudioClock_TwoSecondDelta_CapsAmbientFadeAndQueuedNotes`（EditMode）。
5. **Reset / 读档 / 区域重置 0.15 s 软停**
   - 改动：`ChamberEngine.SoftStopAll(0.15f)` 与 `BeginSourceFade` / `TickSourceFade`，接入四章 Director 的 `PuzzleReset`、`ZoneReset` 与 `SnowInnMusicDirector.OnActChanged(..., switched:false)`。
   - 测试：`AudioP1Tests.ChamberEngine_SoftStopAll_ReleasesLinearlyOver150ms_AndDropsQueuedNotes`（EditMode）、`AudioP2ChamberPlayTests.Pause_SuspendsPlaybackAndQueue_ResumeRestores_AndResetClearsQueue`（PlayMode）。
6. **第 3 章（Comic）章末 8.5 s 收束乐段**
   - 改动：`Assets/_Project/Scripts/Puzzles/ChapterOutroDirector.cs` 新增 C Lydian / 五声音阶 8.5 s 收束垫底与钟琴/竖琴/长笛落主音乐句（无采样时自动回退合成钟琴垫底）。第 1 章结束由 `Level_06_Outside` 独立结局接管（设计只留风声），按范围说明保持不变；若 lead 希望第 1 章前几关也加轻收束可单列新单。
   - 构建与测试：`Builds/macOS-dev/NullSpace.app` `-tour outro -level Level_C3_F3_Origami`（`Logs/tour-c3-outro.log`：`[Tour] PASS`，`[ChapterOutro] Begin` 同步 `comic_outro` 垫底 + `comic_outro_start` 启奏，在 `MoveSeconds = 4.5f` 与通关条同步落回 C 主音，`comic_outro_end` 于 `+8.50 s` 收尾）；`AudioP1Tests.ComicOutroPadAndChime_AreSeamlessAndFinite`（EditMode）。
7. **PlayMode 暂停 / 静音与第 6 章循环 0.3 s 静音**
   - 改动：`SnowInnMusicDirector.cs`（SteamAir / Snowfall / Onsen）将 `m_SteamAirGain` / `m_SnowfallGain` / `m_OnsenGain` 与 `AudioBus.Effective` 解耦，设置音量每帧立即生效（≤ 1 帧）；`MonumentMusicDirector.cs` 修复 `UpdateBlooms` 在 `bus <= 0.001f` 时提前 return 导致活跃 Bloom 未静音的问题。
   - 测试：`AudioP2PlayTests.cs` 5 个类共 6 条 PlayMode 用例全通过（`AudioP2ChamberPlayTests`、`AudioP2SchoolPlayTests`、`AudioP2MonumentPlayTests`、`AudioP2SnowInnPlayTests`、`AudioP2SnowInnSteamPlayTests`）。
8. **许可登记补全**
   - 改动：`Documentation/ThirdPartyLicenses/README.md` 补齐 20 个 `Vsco2Ce/*.wav`、5 个 `KenneyRpgAudio/*.ogg`、31 个镜像 `KenneyImpactSounds/*.ogg` 的 SHA-256 校验值，以及第 1–3 章新增 10 个 VSCO-2-CE 采样的精确上游路径（经音频互相关/FFT 与上游对齐确认）。
   - 测试：`LicenseRegisterTests`（2/2 EditMode 通过）。
9. **消除热路径每帧 GC**
   - 改动：`AmbientDirector.cs` 在 `Awake`/`OnSceneLoaded` 缓存 `m_IsMainMenu` 替代每帧 `GetActiveScene().name`；`SnowSystem.cs` 公开具体 `HashSet<string> FallingExitsSet` 并重写 `SnowInnMusicDirector.UpdateSnowState`，移除 `IReadOnlyCollection` 装箱与 `RemoveWhere` lambda 闭包。
   - 测试：`AudioP3Tests.SnowSystem_ExposesConcreteHashSet_ForZeroGcEnumeration`（EditMode）。
10. **暂停时底噪和风声压低至 `×0.4`**
    - 改动：`AmbientDirector.cs` 在暂停时（`GamePause.IsPaused || Time.timeScale <= 0f`）平滑过渡 `m_PauseScale -> 0.4f`，保留暂停菜单空气感；并在 `Documentation/Architecture/S8C_Audio_Design.md` §4 补录暂停与风声规则。
    - 测试：`AudioP3AmbientPlayTests.Pause_DucksAmbientToPointFour_NotZeroOrOne_AndResumeRestores`（PlayMode）。
11. **非周期风声（去除 4 s 固定节拍）**
    - 改动：`AmbientDirector.SynthesizeWindBedAt` 改为平稳低通噪声底层（保留 8 s 采样契约），在 `UpdateWindGust` 实现 `5–11 s` 随机周期、随机强度的实时阵风包络与低通微调。
    - 测试：`AudioP3Tests.WindBed_IsStationaryAirWithoutFixed4SecondPeriod`（EditMode）、`AudioP3AmbientPlayTests.WindGust_RandomizesPeriodBetween5And11Seconds_AndModulatesLevel`（PlayMode）。
12. **文件拆类与共享 `SoundId` 注释**
    - 改动：拆出 `Assets/_Project/Scripts/Audio/ChamberBed.cs`、`Assets/_Project/Scripts/Audio/ChamberDecks.cs`；在 `SoundId.cs` 为 `MonumentPianoA3` 等 10 个跨 1–6 章共用的 VSCO ID 添加注释说明（保留枚举名兼容已序列化资源）。
    - 测试：`AudioP3Tests.SplitFiles_ChamberBedAndChamberDecks_ExistInOwnSourceFiles`（EditMode）。
13. **孤立心情配置核查（`LevelAudioMoods.json`）**
    - 核查结果：逐一核对 11 个不在章节表的条目（`Level_C1_B2_TheRelay`、`Level_C2_T1_Parcel`、`Level_C2_T2_Chute`、`Level_C2_T3_Handoff`、`Level_C2_A1_BoxOnly`、`Level_C2_A2_TwoSizes`、`Level_C2_B1_Dump`、`Level_C2_C1_Conveyor`、`Level_C2_C2_DoubleBack`、`Level_C2_F1_Tipping`、`Level_C2_F2_SortingOffice`），对应关卡 JSON 文件目前均仍存在于 `Assets/_Project/Data/Levels/` 且由 `LevelAudioMoodTests.ExpectedIds` 断言维护；按任务单「关卡还在，保留并注明」规则全部保留未删（`LevelAudioMoods.Parse` 禁止未知键且 JSON 不支持行注释，保留理由见本记录及 `LevelAudioMoodTests.cs:18`）。
14. **移动平台嗡鸣纳入 SFX 总线**
    - 改动：`Assets/_Project/Scripts/Puzzles/GreyboxPlatformPresenter.cs` 将平台嗡鸣 `AudioSource` 改为 `AudioBus.Register(hum, AudioBusId.Sfx, 0.22f)` 并设 `DecorLoopPriority`，于 `OnDestroy` 时 `AudioBus.Unregister`。
    - 测试：`AudioP3PlatformHumPlayTests.PlatformHum_FollowsEffectsVolume_AndUsesDecorLoopPriority`（PlayMode）。
