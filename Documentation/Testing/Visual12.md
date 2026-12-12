# NULL SPACE V12 画面与性能复测

2026 年 12 月 12 日起，Apple M3 / macOS 26.7.2，Unity 6000.3.28f1，1920 × 1080 窗口，垂直同步开启（另注明的除外）。基线是 V11.3 独立包 `Builds/Visual11`（`2026.12.12.v11.3`）。进度和接手记录见 [STATUS](../Handoff/Visual12/STATUS.md)。

## V12.0：切章和过门的首帧

试玩包：`Builds/Visual12/v12.0-r3`，双击 `07-雪宿.command`（从第五章结尾切进雪宿）或 `03-歌剧院.command`（两次穿过 113 号门进夜街）。存档在 `~/Library/Application Support/NullSpace-Visual12`，与 V11 和正式存档分开。

### 长帧是什么

| 场景 | 证据 | 结论 |
| --- | --- | --- |
| 113 号门 → 夜街 | 新包首次运行时，湿路面反射镜的相机首渲染 930.5 ms，主相机 95.6 ms；夜街灯光和石材设置合计 12.1 ms | 长帧在新场景第一次绘制，材质准备不是瓶颈 |
| 致牛顿 → 雪宿 | Development 包记录：载入到首帧之间，42 次着色器首次上传，合计 337.7 ms | 首次运行时着色器编译和渲染管线状态（PSO）创建占大头 |
| 致牛顿 → 雪宿（复跑） | Profiler：首帧 251 ms 中，场景激活 107 ms、各系统 Start 63 ms、Mono JIT 约 37 ms、门内景 27 ms、主相机 8.5 ms | 着色器已缓存时，长帧主要是脚本初始化 |

原始记录：`Builds/Visual12/Evidence/01-pso-trace/`、`01-profile/transition-spikes.txt`。

### 改了什么

1. **渲染管线状态预热**（`Scripts/Rendering/PsoWarmup.cs`）。用 Development 包记录雪宿和夜街首帧用到的着色器变体与渲染状态，存为 `Resources/PSO/<关卡>_Metal.graphicsstate`。上一关进入完成阶段时（结算画面、章末镜头、113 换景期间），在工作线程上预热下一关的这些状态，主线程不等待。夜街的预热请求排在场景异步加载之前。启动参数 `-nopsowarm` 关闭。
2. **提示音只合成一次**（`Scripts/Rooms/SpatialFeedbackAudio.cs`）。六个程序合成的提示音以前每进一关重算一次，现在每个进程算一次，各关共用。
3. **诊断计时**（只在 `-frametimes` 时输出）：夜街到达的分段计时 `[V12Opera]`；预热日志 `[PsoWarmup]`；`-logshadercompile` 逐条记录着色器首次编译；`-psotrace <目录>` 在 Development 包里记录追踪数据。

### 结果

V11.3、V12.0 和 V12.0 关预热三组交替运行，各 5 轮。本机在这之前已经运行过相同着色器的包，以下全部是 Metal 缓存已热的复跑，单位毫秒，列中位数。

| 项目 | V11.3 | V12.0 | V12.0 `-nopsowarm` |
| --- | --- | --- | --- |
| 113 → 夜街：过门阶段最长帧 | 100.1 | **66.8** | 100.1 |
| 113 → 夜街：sceneMs / inputMs | 583.1 / 645.5 | **547.4 / 625.8** | 574.6 / 636.7 |
| 致牛顿 → 雪宿：点继续到首帧 | 712.3 | **655.1** | 661.5 |
| 致牛顿 → 雪宿：最长帧（垂直同步） | 183.3 | 199.0 | 183.2 |
| 门内景首次捕获 | 19.4 | **9.5** | 18.2 |
| 夜街 / 水庭 P95 | 17.3 / 17.4 | 17.1 / 17.5 | 17.6 / 17.4 |

垂直同步把长帧量化成 16.7 ms 的整数倍。关掉垂直同步另测三轮（诊断，不计入通过数据）：切雪宿最长帧中位数 276 → 242 ms，首帧 478 → 410 ms。

V11.3 基线首跑（本轮第一次运行 V11.3 包）：切雪宿首帧 892.3 ms、最长帧 416.7 ms；过门最长帧 333.3 ms、sceneMs 827.2、inputMs 889.5。

### 没有做到的

- 切雪宿的最长帧没有降到 150 ms。剩下的是脚本初始化（场景激活、各系统 Start、Mono JIT），不是渲染。
- **冷启动没有实测**。新包第一次运行时的着色器编译（约 338 ms）由预热覆盖，但本机系统 Metal 缓存已经热了，不删系统缓存就无法再造首次运行。
- 试过在后台线程预编译 Mono 方法（JitWarmup），r5 崩溃，r6 卡死，**已撤回**，过程见 STATUS。
- Release 包不能记录 PSO 追踪（`BeginTrace` 返回成功但记录为空），只能用 Development 包记录。新关卡需要预热时，按 STATUS 里的命令重录。

### 回退

- 不重新构建：启动加 `-nopsowarm`。
- 代码：删除 `Assets/_Project/Resources/PSO/` 即停用预热（没有数据的关卡会跳过）；提示音共用的改动在 `SpatialFeedbackAudio.cs` 的 `SharedCues`。

### 测试

- EditMode 4682/4682 通过（含新增 `PsoWarmupTests`、`IceDiagnosticsTests`）。
- PlayMode 快档全量 997 项：868 通过、1 失败、128 跳过（慢档）。唯一的失败是 `AudioFixesPlayTests.SceneAudioOwners_DestroyTheirGeneratedFallbackClips`，它要求提示音随场景销毁；已按新行为改成“共用的六个提示音留到下一关并被复用”，音频两组测试 30/30 通过。
- 本轮相关的 PlayMode（RUNBOOK F 节，含夜街过门、圣所、雪宿冰面的慢档；另加 `LevelFlowPlayTests`）：65 项，63 通过、0 失败、2 跳过。日志 `Logs/v12-verify-F.log`。
