# 开放 Issue 核查（2026-12-01）

核查基线为 `a9e21ab5`。状态列含「开放」「未修」「未验证」的条目共 9 条。结论依据当前代码和提交记录，本次未运行 Unity。[Issues.md](../Issues.md)

## #54（c）道具音频断言偶发失败，需复测

`92d84ef7` 记录了三分片全量中的 3 项失败和单独运行的 5/5 通过。窗的 `Air.isPlaying`、录音机的 `Tape.isPlaying` 和水龙头的 `WaterSound.isPlaying` 断言自 `ad1c087f` 保留至今。`PropAudio.LoopGain` 在音源尚未播放时会请求 `Play()`。当前代码无法确认音源为何偶尔没进入播放状态。[SchoolPropsPlayTests.cs](../../Assets/_Project/Tests/PlayMode/SchoolPropsPlayTests.cs#L197) · [PropAudio.cs](../../Assets/_Project/Scripts/Props/PropAudio.cs#L43)

在有音频设备的同一机器上重复运行三分片全量和单独夹具，记录三种音源的播放请求、`isPlaying` 和 DSP 时间，核对失败是否只出现在全量分片里。

## #55（b）D1 螺旋井的 30 fps 自动通关问题仍在

`a69f0e60` 记录录制时的失败。`716df16c` 记录了 30 fps 复现和三种试修的回退。机器人仍在 D1 逐级调用 `DropTo`，朝向对齐时允许满幅输入，仍可能冲过有落差的窄台阶。真人在低帧率下是否会遇到同样的落点问题，需另行实测。[D1 逐级下降](../../Assets/_Project/Scripts/Puzzles/LevelC5MonumentAutoplay.cs#L490) · [DropTo](../../Assets/_Project/Scripts/Puzzles/LevelC5MonumentAutoplay.cs#L758)

## #60（c）带 `-frametimes` 的章末巡检需复测

`c1c64875` 记录有探针时 3/3 次没播章末镜头，无探针时 2/2 次正常，其中一次有 233 ms 尖峰。`BuildTour.Outro` 用 `FindAnyObjectByType<GoalZone>()` 选传送目标。N5 是夜线目标所在房间，`PuzzleDirector.CheckGoals` 会在白天跳过夜线目标。这能解释传到 N5 后关卡未完成的现象，仍需日志确认实际选中的目标，以及选择为何与 `-frametimes` 同时出现。[BuildTour.cs](../../Assets/_Project/Scripts/Puzzles/BuildTour.cs#L148) · [PuzzleDirector.cs](../../Assets/_Project/Scripts/Puzzles/PuzzleDirector.cs#L549) · [关卡数据](../../Assets/_Project/Data/Levels/Level_C5_Monument.json#L4890)

用同一个当前 Release 包交替运行 `-tour outro -level Level_C5_Monument`，分别加和不加 `-frametimes`。记录选中的 `GoalId`、时段、传送后玩家位置、完成事件和镜头状态。若 233 ms 尖峰再现，用 Profiler 对齐 `outro_move` 开始帧。[FrameTimeProbe.cs](../../Assets/_Project/Scripts/Rendering/FrameTimeProbe.cs#L46)

## #61（b）BuildTour 仍没有第 5 章夜线入口

`c1c64875` 记录了缺口。`BuildTour` 的菜单初始化仍会清进度并只标记章节第一关，未设置选择夜菜单所需的 `C5NightEnding`。`outro` 仍以任意 `GoalZone` 为传送目标，`shots` 没有直接切换时段的步骤。[BuildTour 菜单初始化](../../Assets/_Project/Scripts/Puzzles/BuildTour.cs#L64) · [MenuBackdropSelector.cs](../../Assets/_Project/Scripts/Rendering/MenuBackdropSelector.cs#L34) · [Outro](../../Assets/_Project/Scripts/Puzzles/BuildTour.cs#L148) · [BuildTourShots.cs](../../Assets/_Project/Scripts/Puzzles/BuildTourShots.cs#L61)

## #62（a）夜版菜单偶发无月光已被 #64 的修复覆盖

`999e282e` 记录的夜菜单异常与 `f453520d` 复现的是同一条路径。夜版背景先调用 `Decorate`，再通过 `BoulleeNightLight.mainLight` 取灯并写入月光，最后保存场景。旧查找可能选中同时打开的 `Level_01_Entry` 的 `Sun`，于是夜景场景自己的灯仍是日光。`BoulleeLevelStyle.MainLight(scene)` 现在只接受当前生成场景里唯一的根级方向光。`f453520d` 经 `3ac1a856` 进入集成，最终由 `f4265a96` 合入 main。[MenuBackdropScenes.cs](../../Assets/_Project/Scripts/Editor/MenuBackdropScenes.cs#L86) · [MenuBackdropNightLook.cs](../../Assets/_Project/Scripts/Editor/MenuBackdropNightLook.cs#L86) · [BoulleeLevelStyle.cs](../../Assets/_Project/Scripts/Editor/BoulleeLevelStyle.cs#L1215)

`f453520d` 的提交记录显示，修复前 6 次生成有 5 次夜版背景仍是日光。修复后连续生成 5 次，45/45 次均选中本场景的灯，62 个场景指纹一致。`BoulleeMainLightTests` 验证夜景的颜色、强度和方向，`BuildSceneGuard` 在打包前检查保存的夜景主光。[BoulleeMainLightTests.cs](../../Assets/_Project/Tests/EditMode/BoulleeMainLightTests.cs#L52) · [BuildSceneGuard.cs](../../Assets/_Project/Scripts/Editor/BuildSceneGuard.cs#L280)

## #64（a）跨场景主光引用已修，另两处夜光问题仍在

`f453520d` 与 `f4265a96` 已覆盖原报的 `BoulleeNightLight.mainLight` 丢失。`Relight`、`NightRig`、`TimeRig` 都使用本场景主光，`TimeRig` 也只从本场景取已有的夜光组件。`2e95b90c` 加了保存后校验，`60c368c1`、`040d8a41` 加了夜菜单检查。`f4265a96` 记录合并树的 Release 构建成功且夜线自动通关通过。旧包的序列化值仍无直接核验记录。[BoulleeLevelStyle.cs](../../Assets/_Project/Scripts/Editor/BoulleeLevelStyle.cs#L1215) · [BuildSceneGuard.cs](../../Assets/_Project/Scripts/Editor/BuildSceneGuard.cs#L58)

S1、W1、W2、E1、D3 这类带静态夜间外观、没有镜光的房间仍可能只切环境光。`ConfigureAmbientOnly` 按夜版网格是否动态设置，`EvaluateFor` 在仅环境光状态跳过主光。门膜视图仍只接收一盏 `BoulleeMirrorLight`。实测时应逐房核对月光值，并分别向三个镜厅取样核对门膜光照。[ConfigureAmbientOnly 调用处](../../Assets/_Project/Scripts/Editor/BoulleeLevelStyle.cs#L223) · [EvaluateFor](../../Assets/_Project/Scripts/Rendering/BoulleeNightLight.cs#L139) · [BoulleeThroughViewSetup.cs](../../Assets/_Project/Scripts/Editor/BoulleeThroughViewSetup.cs#L46)

## #65（a）无图形设备构建的标记补光已有入库数据和构建检查

`e799e7cd` 引入补光存储，`d66dd2eb` 实测并提交了 `GlyphFills.json`。`GlyphFillBake` 会按当前 key 读取数据，`158e85d0` 让 `BuildSceneGuard` 和生成器共用包含夜间星图的标记名单。`c3bcb08a` 让构建只接受齐全且有 hash/key 的 `Stored` 条目，避免带 `Fallback` 的场景进入构建。[GlyphFills.json](../../Assets/_Project/Data/Styles/GlyphFills.json) · [GlyphFillBake.cs](../../Assets/_Project/Scripts/Editor/GlyphFillBake.cs#L134) · [BuildSceneGuard.cs](../../Assets/_Project/Scripts/Editor/BuildSceneGuard.cs#L141)

`d66dd2eb` 记录了 EditMode 3955/3955（含 `GeneratedTable_IsTheStoredFile`），`f4265a96` 记录随后 Release 构建通过。旧包里标记的实际画面仍无核验记录。

## #66（a）已知误跑路径已修，真实 Unity 过滤对照待跑

`f517ae88` 把跨套件语言夹具改名为 `ZzSuiteWideHook`，`Language` 已不再匹配该父节点。`357cf62c` 加了启动前拦截和结果 XML 校验，`verify.sh` 会将结果范围不符报为失败。此次运行了过滤脚本的 9 个单元测试，全部通过。以 `ZzSuiteWideHook` 做 preflight，脚本按预期以 64 拒绝。[ZzSuiteWideHook.cs](../../Assets/_Project/Tests/PlayMode/ZzSuiteWideHook.cs#L13) · [test_filter.py](../../Tools/test_filter.py#L89) · [verify.sh](../../Tools/verify.sh#L224)

用真实 Unity 对照运行，确认匹配父节点的过滤在启动前被拦截，再用锚定的单夹具过滤核对结果 XML 中每条用例的完整名。

## #68（c）融冰过程的单帧尖峰需 Profiler 定位

`e69b6b0d` 记录了出汽约 1 秒后的 49–66 ms 尖峰，以及美术线对着色器预画和合成音预热的对照。当前基线的 `SteamSystem` 仍逐帧更新融化进度，`IceBlock` 据此驱动外观和效果。沙盒配置的融化时间是 4 秒，实测时需确认约 1 秒的尖峰落在进度更新、粒子首次处理、音频或其他工作中的哪一项。[SteamSystem.cs](../../Assets/_Project/Scripts/Puzzles/SteamSystem.cs#L167) · [IceBlock.cs](../../Assets/_Project/Scripts/Puzzles/IceBlock.cs#L143) · [沙盒数据](../../Assets/_Project/Data/Levels/Sandbox_SnowInn_Melt_01.json#L5)

使用 Development 构建打开 `Sandbox_SnowInn_Melt_01`，捕获开始出汽到融完的 CPU Timeline、渲染和粒子事件，并按帧号区分连接时的门膜采集、出汽约 1 秒的尖峰和最终融化爆发。
