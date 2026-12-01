# Issue #68 · 融冰关出汽后约 1 秒的单帧尖峰

`Documentation/Issues.md:74` 记录了 `Sandbox_SnowInn_Melt_01` 开发构建窗口模式的现象。出汽后约 1 s 出现 49–66 ms 单帧，帧号固定。四次材质预画 A/B 已排除首次着色器编译。`SnowInnMeltPrewarm` 已移走另两次合成音尖峰。连接帧 33–67 ms 是已知的整张透视膜拍摄。以下是基于 `93d5b5ae` 源码的时间线，原因尚未用 Profiler 确定。路径相对 `Assets/_Project/`。

## 时间线

以 `Socket_P_01 → Socket_R_01` 第一次持续、有效出汽为 t=0，时间按未暂停的游戏时间计算。关卡的两块冰都监听 `Socket_R_01`，`meltSeconds=4.0`，进度 p 约等于 t/4。每个阈值可能因 Update 顺序和帧长落在相邻一帧。关卡只安装 `SnowInnSteamPresenter`，灰盒列作对照。见 `Data/Levels/Sandbox_SnowInn_Melt_01.json:3–7,17–35,48–51`、`Data/Styles/LevelStyles.json:19`、`Scripts/Editor/SnowInnLevelStyle.cs:683–705`。

| 时间 | 代码位置、首次工作和持续工作 |
|---|---|
| 场景开始，早于 t=0 | `IceBlock.Awake` 为每块冰实例化渲染材质、碎片材质和 3D AudioSource。`SteamSystem.Start → EnsureReady → IceBlock.SetEffectsMaterial` 创建 puff 和 crack 材质、裂纹的 GameObject/LineRenderer、四套粒子系统（滴水、薄汽、融化白汽、碎片）。碎片引用内置 Cube 网格，其它三套是 billboard/stretch。首个 `SteamLook.Atlas` 建 192×192 RGBA32 纹理及 36,864 像素数组，用 4 层噪声遍历像素，再 `SetPixels32/Apply`。SnowInn 的门口大汽云用生成器已绑的汽云材质和导入贴图，冰面薄汽和崩开白汽仍经过 SteamLook。见 `Scripts/Puzzles/IceBlock.cs:94–124,260–307,433–455,471–590`、`Scripts/Puzzles/SteamSystem.cs:70–114`、`Scripts/Puzzles/SteamLook.cs:18–41,45–93`。 |
| 场景开始，早于 t=0 | `SnowInnMeltPrewarm.Start` 读取 Hiss、Creak、Drip、Crash、Crackle 的惰性属性，提前生成并缓存 5 个 AudioClip。除非用 `-nomeltprewarm`，后续第一次播放只用已缓存音频。透视膜开局也会同步拍完首批 wanted cubemap，并在第一次 Render 创建拍摄相机。见 `Scripts/Rendering/SnowInnMeltPrewarm.cs:18–25`、`Scripts/Puzzles/SteamMeltAudio.cs:14–33`、`Scripts/Rendering/MembraneThroughView.cs:357–369,607–611,874–896`。 |
| t=0，连接事件 | `SteamSystem.Refresh` 从开放的伙伴门计算一跳流向，分配流向集合和差集列表，调用 `SetFlowing(R_01,true)`。SnowInn 首次为这个出口创建 Clouds、Wisps 两个 GameObject/ParticleSystem 及 3D Hiss 源，创建每个粒子系统的渐变、曲线并设置已有贴图的材质，立即 Play。灰盒一次创建同样两套粒子和声源，首次还克隆 puff Material，需要时生成 SteamLook atlas。本关在 t=0 创建门口发射器。带 IceBlock 的灰盒关里，atlas 通常已在开局生成。见 `Scripts/Puzzles/SteamSystem.cs:125–158`、`Scripts/Puzzles/SteamMeltRules.cs:60–74`、`Scripts/Rendering/SnowInnSteamPresenter.cs:44–69,126–210`、`Scripts/Puzzles/GreyboxSteamPresenter.cs:43–69,133–162`。 |
| t=0 的 LateUpdate | 透视膜检测伙伴和膜材质变化。若玩家房间新开膜且伙伴没有可用 cube，`CaptureNewlyOpen` 拍一个整张 6 面 cube，本帧其余渲染延后。会申请临时 cubemap，必要时创建或重建目标 RenderTexture，复制 6 面并 GenerateMips。`SnowInnLevelStyle` 为本关装 PartnerDoor 透视，尺寸为本房间 512 / 邻房 256。见 `Scripts/Rendering/MembraneThroughView.cs:306–369,389–402,666–674,756–783`、`Scripts/Editor/SnowInnLevelStyle.cs:340–354`、`Scripts/Editor/StandingDoorThroughView.cs:17`。 |
| t=0 之后每帧 | SteamSystem 在顺序 55 的 Update 积分 p，并把 p 传给两个 IceBlock。`Tick` 每帧建一个 List（0–2 s 无融化 id）。IceBlock 的 Update 更新材质和渲染物的缩放/位置，跑全部裂纹和发射设置，BoxCollider 此时保留。`SnowInnSteamPresenter.LateUpdate` 每帧重放置粒子、更新上升力、分配一次两元素 ParticleSystem 数组，并在最初 0.6 s 把 Hiss 淡入到目标。门口汽云 38/s、细缕 16/s，名义首批约 0.026/0.063 s，持续积累；没有 1 s 首次建系统分支。灰盒淡入同为 0.6 s，汽云 30/s，配置的 1 s duration 只是连续循环周期。见 `Scripts/Puzzles/SteamSystem.cs:167–190`、`Scripts/Puzzles/SteamMeltRules.cs:88–115`、`Scripts/Puzzles/IceBlock.cs:184–255`、`Scripts/Rendering/SnowInnSteamPresenter.cs:35,71–116,153–163`、`Scripts/Puzzles/GreyboxSteamPresenter.cs:26,73–85,175–190,249–266`。 |
| t≈0.24–2.0 s，之后仍有 | 裂纹各自有 p 阈值 `0.06 + 0.64 × R()`，初次启用落在 0.24–2.80 s，具体每条由种子和随机数决定。跨阈值时首次启用对应 LineRenderer、将 positionCount 从 0 提到至少 2，接下来约 0.8 s 逐渐增到 6–10 个点。活跃的每条裂纹每帧 `m_Scratch.ToArray()`，共享 List 还可能首次扩容，Unity 内部的线几何/上传时机待测。C# 没有在此创建 GameObject 或 new Mesh。见 `Scripts/Puzzles/IceBlock.cs:96,260–330`。 |
| t>0.40 / 0.60 s | `IceBlock.SetRates` 在 p>0.10 开滴水（26p²/s），p>0.15 开薄汽（10p/s）。两个系统都已在场景开始时 Play，当时 rate=0。按连续发射常数积分到 1 粒，名义首粒薄汽 t≈1.077 s，公式为 `1.25(t²−0.60²)=1`。首滴 t≈1.241 s，公式为 `26(t³−0.40³)/48=1`。这是排序依据，既不能固定实际粒子帧，也不能证明 Unity 首次模拟/绘制分配。滴水参与 Medium 级 World Collision，薄汽用噪声、贴图 atlas 和 billboard。见 `Scripts/Puzzles/IceBlock.cs:359–375,458–518`。 |
| t≈1.10 / 1.32 s | 两块冰各自的第一次滴声，在 p>0.15 后累计 0.5 s；第一次冰裂声在 p>0.08 后累计 1 s。初值都一样，因此同一种声音可在同一帧给两个 AudioSource 播放。后续间隔有随机因子，2 s 内可能有第二次滴声。预热存在时这些调用只播放缓存 clip。断掉蒸汽会清未融化进度，若之前 p>0.08 会立即播放回冻 Crackle，时间取决于断线。见 `Scripts/Puzzles/IceBlock.cs:80,143–154,378–404`、`Scripts/Puzzles/SteamMeltAudio.cs:17–21`。 |
| t>0，随帧与场景状态 | 透视膜在剩余任务中每帧拍一面，第六面完成时可能建新 RT，复制 6 面并生成 mipmap。首次显示膜会把包括该膜的邻近 cube 标脏。箱子动时，若合适的透视膜在视野内，`RefreshMoving` 每帧最多拍 6 面，已有箱子静止检查每 0.25 s 采样，两个签名相同才将位置变化后的 room 标脏。进出房也会改变 wanted cube 和分辨率。没有 1 s 的固定重拍计时，也没找到冰面染色、裂纹或 SteamMeltAudio 直接要求重拍的调用。见 `Scripts/Rendering/MembraneThroughView.cs:344–369,419–530,595–620,698–736,791–844`。 |
| t≈4.0 s，超出本次窗口 | 两块冰才开始 `Melt`，已有系统直接 Emit 白汽（22 或减少运动时 6）和普通档碎片（每块 10–26），播放缓存 Crash。渲染物缩瘪并淡出，0.5 s 后关 Collider 和 Renderer，减少运动时 0.2 s。普通档冰颤从 p>0.8，即 3.2 s 后才开始。关卡中箱子 `Box_R` 放在冰块顶上，冰块消失后箱子移动还可能触发透视更新，但时间在本次窗口之外。见 `Scripts/Puzzles/SteamSystem.cs:176–184`、`Scripts/Puzzles/IceBlock.cs:32–34,159–168,184–214,246–251,407–429`。 |

## 原因排序和 Profiler 复核

下面三个是可用同一次捕获区分的假设。静态看不出来哪段需要 49–66 ms。

| 顺位 | 支持和反对的证据 | 标记位置和判据 |
|---|---|---|
| 1 · 冰面薄汽或水滴的首批模拟、碰撞或绘制 | 名义首粒在约 1.08 和 1.24 s，两块冰共享同一进度。滴水启用了世界碰撞，薄汽首次写入其粒子渲染资源的时机可能在首粒。反面证据是系统、材料、纹理早已创建，窗口内粒子数少，纯 C# 未见大分配，内部分配和渲染线程代价静态看不出来。 | 在 `IceBlock.SetRates` 加 `NS.Melt.Ice.SetRates`，在测试探针第一次观察到各自 particleCount>0 时记 `NS.Melt.Ice.FirstVapour` / `NS.Melt.Ice.FirstDrip`。同时看 CPU Timeline 的粒子调度、作业线程、物理碰撞和 Render Thread。尖峰紧跟首粒且关闭其中一套发射或仅关闭滴水碰撞后消失，才支持这一项。只有标记同帧、粒子工作量不涨，不能据此归因。 |
| 2 · 逐面透视重拍的提交帧，或局部多面重拍 | 代码确有同一帧拷贝 6 面、GenerateMips 和新 RT 的路径，尤其开发构建 GPU 同步可能把成本记在稍后帧。反面证据是连接帧整拍已单列，逐面残留任务一般跟若干帧、以帧数计。没有固定 1 s 的触发，0–2 s 两块冰也不会主动使膜变脏。需要相同房间/门与面掩码证据。 | `CaptureNewlyOpen → Capture` 用 `NS.Melt.Film.ImmediateCube`，`BeginJob` 用 `NS.Melt.Film.BeginCube`，`StepJob` 最后一面在拷贝/mip/换 RT 外套 `NS.Melt.Film.PublishCube`，`RefreshMoving` 的 Render 处用 `NS.Melt.Film.MotionFaces`，`RenderToCubemap` 外加 `NS.Melt.Film.RenderToCubemap`。记录房间、面数、尺寸与当前帧，不写逐帧文件。保留相同机位重复 CONNECT，并用现有 `-nothroughview` 做 A/B。只有尖峰与标记及 CPU/GPU 帧相符且 A/B 有差异，才归到透视膜。 |
| 3 · 裂纹首次启用后的线几何更新，或相关分配叠加 | 裂纹首次启用分布跨过 1 s，两块冰都执行，且每条活跃裂纹 `ToArray()`，可能和粒子/重拍同帧。反面证据是每条只有 6–10 个点、阈值分散、组件早建。逐帧的小数组无法单靠静态证据解释一次 49–66 ms。 | `IceBlock.UpdateCracks` 用 `NS.Melt.Ice.UpdateCracks`，只对从零变为至少两点的分支加 `NS.Melt.Ice.FirstCrack`，围住 `ToArray/SetPositions` 用 `NS.Melt.Ice.UploadCrack`。开 GC Alloc 调用栈，核对同一帧首次启用数量、`GC.Collect` 和渲染线程线几何工作。保持粒子/透视不变，临时关闭线条刷新做对照。 |

给一次捕获加时间基准即可。连接回调的 `SetFlowing` 加 `NS.Melt.Steam.FlowStarted`，`SteamSystem.Update` 的 Tick 加 `NS.Melt.Steam.Tick`，`IceBlock.Sounds` 中分别给 `PlayOneShot` 加 `NS.Melt.Ice.FirstDripSound` 和 `NS.Melt.Ice.FirstCreakSound`，并用 `NS.Melt.Audio.Prewarm` 确认 5 个 clip 在开局生成。保留 `NS.Melt.Ice.BeginMelt` 对照 4 s 的真实融化帧。

用同一开发构建、同一窗口尺寸、机位和输入分别采几次，预热默认开启，先用 CPU Timeline 和渲染线程/GPU 时间看尖峰。避免起手 Deep Profile。在连门、首粒和尖峰帧前后各看一帧，`FrameTimeProbe.Update` 读的是 Unity 提供的帧间隔，输出的 frameCount 不一定等于耗时工作的那帧（见 `Scripts/Rendering/FrameTimeProbe.cs:70–112`）。若三条路径都短，检查 `GC.Collect`、渲染线程等待/Present、`StuckDetector.Evaluate` 和探针秒级日志开销。`StuckDetector` 的连接触发是 0.3 s 后且玩家不 Busy 才执行，这不是代码里的固定 1 s 定时。

本任务只新增本报告。Profiler 和 A/B 都是待执行方案，未加 marker，未改运行时代码，未读日志或运行 Unity。
