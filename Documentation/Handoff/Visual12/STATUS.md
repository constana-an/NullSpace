# V12 进度与接手记录

**V12 稳定版**　2026 年 12 月 12 日。最终试玩包仍为 [v12.0-r8](../../../Builds/Visual12/v12.0-r8/00-从主菜单继续试玩.command)，见 [V12 对照页](../../../Builds/Visual12/Review/index.html)和[复测报告](../../Testing/Visual12.md)。[r10b 冰面候选](../../../Builds/Visual12/v12.1-r10b/08-雪宿冰面候选.command)的右段跳变率下降 40.1%，远端内缩约 0.05 px。近端闪动仍在，默认关闭补偿。[查看对照](../../../Builds/Visual12/Evidence/03-ice/r10b-67340c4f/Review/index.html)。

**V13 候选**　[从歌剧院试玩](../../../Builds/Visual13/v13.0-r3/03-歌剧院.command) · [实机对照](../../../Builds/Visual13/Evidence/street-af7059ed/Review/index.html) · [复测报告](../../Testing/Visual13.md)。r3 已接入右侧票窗和水庭双灯。夜街、水庭的复跑 P95 中位数分别为 17.11 和 16.94 ms。过门仍有约 83 ms 的长帧。V12 稳定包保持原样。

**V14 候选**　2026 年 12 月 13 日。[小屋与大厅](../../../Builds/Visual14/v14.0-r1/01-小屋与大厅.command) · [阶梯教室](../../../Builds/Visual14/v14.0-r1/02-阶梯教室.command) · [实机对照](../../../Builds/Visual14/Evidence/hall-school-fcc78c11/Review/index.html) · [复测报告](../../Testing/Visual14.md)。r1 调整东墙两根柱子的受光、后排桌面和 LT-1 门牌，保留 V13 与 V12 的试玩入口。

**V15 候选**　2026 年 12 月 13 日。[双票](../../../Builds/Visual15/v15.0-r2/04-双票.command) · [光路剪切](../../../Builds/Visual15/v15.0-r2/05-光路剪切.command) · [实机对照](../../../Builds/Visual15/Evidence/paper-75775e1c/Review/index.html) · [复测报告](../../Testing/Visual15.md)。r2 保留纸背与连续裁口，改善远处票面虚线的闪动。剪开和穿门仍有长帧。

**V16 候选**　2026 年 12 月 13 日。[致牛顿](../../../Builds/Visual16/v16.0-r2/06-致牛顿.command) · [实机对照](../../../Builds/Visual16/Evidence/dome-fb42d44b/Review/index.html) · [复测报告](../../Testing/Visual16.md)。r2 修复夜厅抬头时的白天亮闪，提亮南桥刻度和石缝。回到白天仍有长帧。旧版穹顶录像含强光闪烁，默认不播放。

**V17 候选**　2026 年 12 月 13 日。[从雪宿试玩](../../../Builds/Visual17/v17.0-r2/07-雪宿.command) · [实机对照](../../../Builds/Visual17/Evidence/inn-080fcb2e/Review/index.html) · [复测报告](../../Testing/Visual17.md)。r2 把庭院的深色斑块改成左右交替的旧脚印，让浴池的金色光斑跟随南窗倒影。支路脚印和机关蒸汽保留。庭院、浴池转身的复跑 P95 中位数分别为 16.72 和 17.44 毫秒。切入雪宿仍有约 200 毫秒的长帧。调暗木框霜条会损失近端对比度，冰面保持原样。

**V18 候选**　2026 年 12 月 13 日。[致牛顿白天结局](../../../Builds/Visual18/v18.0-r3/06-致牛顿.command) · [直接进雪宿](../../../Builds/Visual18/v18.0-r3/07-雪宿.command) · [六轮实测与画面对照](../../../Builds/Visual18/Evidence/handoff-da3d5dc0/Review/index.html) · [复测报告](../../Testing/Visual18.md)。r3 在选择继续后提前建立房间图，分帧创建融冰特效，构建时生成蒸汽图集。与同轮 V17 r2 相比，点击到首帧结束的复跑中位数从 673.1 降到 619.0 毫秒，入口最长帧从 183.24 降到 166.67 毫秒。入口 P95 从 17.13 升到 17.63 毫秒，仍有停顿。

**V18 交接**　[给新 agent 的提示词、实测基线和清理记录](../Handoff_2026-12-13_V18.md)。两条 V12 旧分支历史已在本地 main 合并，游戏文件保持原样。V19 从 V18 r3 开始。

**V19 已初查**　2026 年 12 月 13 日。[32 个入口与操作录像](../../../Builds/Visual19/Evidence/baseline-f1121728/index.html) · [实测报告](../../Testing/Visual19.md) · [逐关检查表](Coverage_V19-V26.csv)。六条 90 秒路线各跑三次，最差 P95 为 17.53 毫秒，最差 P99 为 17.76 毫秒。歌剧院 113 过门三次峰值均超过 83 毫秒。《两张票》18 次换房后第 20–22 帧都有停顿。雪宿先合成黄昏配乐，入口峰值从 166.697 降至 150.005 毫秒，音乐提前约 101 毫秒，但首秒 P95 从 17.64 升到 33.29 毫秒。错开门内景捕获也未达标。两项实验均已撤下，继续用 [V18 r3](../../../Builds/Visual18/v18.0-r3/00-从主菜单继续试玩.command) 试玩，稳定包仍为 V12 r8。

**V26 章节接入**　2026 年 12 月 14 日。[章节与历史分支核对](../../Testing/Visual26-Chapters.md) · [拉幕](../../../Builds/Visual26/Evidence/chapters-19410e5c/views2/shots/02-pulling.png) · [从街上回望](../../../Builds/Visual26/Evidence/chapters-19410e5c/views2/shots/04-return.png)。第六章歌剧院在穿过 113 号画门时结算。第七章悖论圣殿从剧院门厅开始，玩家按交互键拉开大幕，登顶后解锁第八章借景。18 项章节专项通过。逐关表从 V19 的 32 个入口增至 34 个，新增两行单独记录。全游戏试玩包未换。

**V25 阶梯教室 r9**　2026 年 12 月 14 日。[从二楼门外开始](../../../Builds/Visual25/v25.0-r9/阶梯教室.command) · [实机对照和录像](../../../Builds/Visual25/Evidence/lecture-f5c44277/review9.html) · [碰撞与帧时报告](../../Testing/Visual25-Lecture-Unity.md)。学校单关试玩包。中央八级台阶通到第四排，修复了转动时外墙穿过座席和门洞的问题。二楼进门后能转正、上下楼、从一楼离开，也能折返并重置。M3 在后台编译时的第一组配对计时中，教室段帧时 P95 中位数从 17.38 变为 17.47 毫秒。复测从 17.55 变为 17.45 毫秒。两组都受后台编译影响，首次按 Q 仍有停顿。Unity full 回归通过。全游戏试玩包未换。

**V25 并行精修与 M3 实测**　2026 年 12 月 13 日。[《折纸》新镜头](../../../Builds/Visual25/v25.0-r2/01-折纸拉远.command) · [同帧对照与帧时](../../../Builds/Visual25/Evidence/pass-8cb01e5e/index.html) · [报告](../../Testing/Visual25.md)。章末遮住九成以上画面的帧从 7 帧降到 0 帧。学校、回昼和客房试验保留原流程。M3 六条路线各跑三次。85% 缩放未稳定改善 113 过门，保留可选入口。Windows 和低配置设备待复测。

**V21–V24 并行实测**　2026 年 12 月 13 日。[四轮实机对照](../../../Builds/Visual22/Evidence/parallel-fb8b2cd2/index.html) · [逐关表](Coverage_V19-V26.csv)。正式包未变。优先试玩[《量两次》](../../../Builds/Visual22/v22.0-parallel2/22-量两次.command)的剪裁提示、[《两张票》](../../../Builds/Visual22/v22.0-parallel2/22-两张票.command)的反复穿门。学校和雪宿各保留一处独立样板。夜厅门牌、探针缓存和霜条都未采用。

**V20 第三轮与歌剧院复测**　2026 年 12 月 13 日。[八组机位和歌剧院实拍](../../../Builds/Visual20/Evidence/ridge-2dc46e1a/index.html) · [113 到水庭连续 45 秒](../../../Builds/Visual20/Evidence/ridge-2dc46e1a/long/ridge/walk.mp4) · [神殿自由走动](../../../Builds/Visual20/v20.0-study7/01-神殿外景自由走动.command) · [从歌剧院开始](../../../Builds/Visual20/v20.0-study7/02-从歌剧院开始.command) · [报告](../../Testing/Visual20.md)。study7 调整了西崖、树冠、沿街拱廊和楼梯上半段。走过普通包厢，复查两次换幕、快速连按、斜向过门、减少动态和读档。四段走动最差 P95 均为 17.52 毫秒，水庭超过 33.3 毫秒的帧从 0 增至 4。113 过门峰值中位数仍为 100.05 毫秒，交接至首帧结束从 549.4 增至 564.2 毫秒。保留同步加载。正式场景、碰撞与谜题未改。

**V20 神殿外景第二轮**　2026 年 12 月 13 日。[七组机位和四段录像](../../../Builds/Visual20/Evidence/terraces-bded0f20/index.html) · [从 113 到水庭再走回上层](../../../Builds/Visual20/Evidence/terraces-bded0f20/long/terraces/walk.mp4) · [自由走动](../../../Builds/Visual20/v20.0-study5/01-神殿外景自由走动.command) · [试拍报告](../../Testing/Visual20.md)。本轮接通西侧水闸和瀑布，补了沿街柱廊、窗台和扶壁，提亮下层回程台阶。水庭、高渠和塔顶两版各测三次。最差 P95 从 17.58 变为 17.48 毫秒。水庭仍有 7 帧超过 33.3 毫秒。study4 同步加载过门峰值中位数从 83.32 增至 100.02 毫秒。study5 复测为 83.33 和 83.37 毫秒，新外景仍有一次达到 100.13 毫秒。提前准备的中位数为 83.35 毫秒，切场前慢帧增加，试玩入口保留同步加载。正式场景、碰撞与谜题未改。

**V20 神殿外景第一轮**　2026 年 12 月 13 日。[七个机位与三段录像](../../../Builds/Visual20/Evidence/sanctuary-8a4d6581/index.html) · [自由走动](../../../Builds/Visual20/v20.0-study3/01-神殿外景自由走动.command) · [试拍报告](../../Testing/Visual20.md)。v20.0-study3 在水庭外试做了峡谷、渡槽和沿山街区。三段走动与转身最差 P95 从 17.63 变为 17.67 毫秒。水庭有一次连续三帧约 33 毫秒。试拍三次过门最长帧都在 83 毫秒左右。原景有一次预热长帧超过 1 秒。正式场景和历史试玩包未改。

**下一步**　按[全游戏开发方案](Plan_V19-V26.md)继续 V26。把确认采用的外景和阶梯教室接进同一候选，从主菜单走完八章。重点重测 113 过门和拉幕、首次旋转、塔顶进借景、暂停恢复和旧档。连续运行至少 20 分钟。V25 的 Windows、低配设备、低亮度外屏和陌生玩家首玩仍待测。雪宿切章排查止于 V19。

- [完整计划](README.md) · [直接复制的提示词](PROMPTS.md) · [关键文件散列](V11.3.sha256)
- [V11.3 试玩入口](../../../Builds/Visual11/00-从主菜单继续试玩.command) · [实机画面对照页](../../../Builds/Visual11/Review/NullSpace-V11.html) · [上轮报告](../../Testing/Visual11.md)
- [V11.3 逐次计时](../../../Builds/Visual11/Review/timing.csv) · [慢转原始表](../../../Builds/Visual11/Review/detail.csv) · [水管和镜框](../../../Builds/Visual11/Review/glare.csv) · [墙缝](../../../Builds/Visual11/Review/seam.csv) · [步行](../../../Builds/Visual11/Review/walk.csv)

## 待办与完成条件

| 步骤 | 当前状态 | 下一项可复查的交付物 |
| --- | --- | --- |
| 00 接管 | **完成**（2026-12-12） | 见下方「00 记录」；证据 `Builds/Visual12/Evidence/00-takeover`、`00-baseline` |
| 01 雪宿切章 | **V12.0 交付**（r3）：首帧 712→655 ms；最长帧未降到目标（剩脚本初始化） | 默认与禁用门内景的配对结果、分段耗时、已有预热队列的实际行为 |
| 02 夜街过门 | **V12.0 交付**（r3）：过门最长帧 100→67 ms，inputMs 646→626 | 直行过门、斜进、停步三种路径，材质准备与实际落地时间 |
| 03 移动闪烁 | r10b 远端慢转达标，默认关闭 | 近端木框霜条与裂纹位移，复测时保留两侧独立读数 |
| 04 夜街水庭 | V12 灰盒已撤回，V13 r3 已完成内部实测 | 两种票窗轮廓、八个固定街景机位、两次换幕与下层回望录像。待新玩家试玩 |
| 05 小屋开场 | Spire 已验收 | 四个同机位、净空和网格预算、低档和高分辨率复测 |
| 06 动态与光照 | 尘粒与水雾已验收 | 单项开关、代价、保留或撤回的依据 |
| 07 最终交付 | r8 已交付 | 试玩包、测试、性能和画面对照、风险清单、下轮建议 |

## 上轮最值得复查的五个数字

| 观察对象 | V11 记录 | 新 agent 要问的问题 |
| --- | --- | --- |
| 雪宿第一次门内景捕获 | 662.79 ms，另两次约 21 ms | 额外耗时发生在分配、渲染提交还是等待？ |
| 三组音频每次切章合计等待 | 最高 0.18 ms | 继续优化声音能否改变这次长帧？先看新证据。 |
| 从剧院过门的最长帧 | 367.52、83.39、100.13 ms | 首次和复跑差异能否重现？ |
| 冰渠三帧跳变率 | 旧 0.1141%，新 0.1140% | 跳点是否真的落在冰面上？ |
| 大厅 5,427 帧 | 59.8 FPS，10 帧超过约 33 ms | 平均帧率以外，哪些动作仍触发长帧？ |

## 每次交接时追加一条

```text
日期、任务编号、负责人、当前状态
工程路径、分支、起点哈希、当前包版本与存档位置
本轮改了哪些文件，哪些共享文件仍有人占用
玩家能看到什么变化，哪个机位最容易复现
A/B 设置、样本数、首次与复跑成绩、失效样本原因
原始日志、截图、视频、测试 XML 的可访问位置
确认的原因、排除的假设、没有测到的内容
已知回归、触发条件、可回退版本和回退范围
正在运行的作业、日志位置和查看状态的方法
下一步最小动作、完整命令、预期反馈
```

填写时区分“实现完成”“实机已验收”“未复现”“未通过”“已撤回”。外部临时目录可能被清理，关键结果要随项目或本轮 Review 保存。不要把带有访问令牌的控制台输出、个人存档或无关的本机信息写进交接包。

## 交接记录

### 2026-12-12 · 00 接管 · 主 agent（Claude）· 完成

- 工程 `~/Dev/NullSpace`，`main` @ `632911a2`（含 `2087afa9`），Unity 6000.3.28f1，Apple M3 / macOS 26.7.2，24 GB，磁盘余 15 GiB。`V11.3.sha256` 全部 OK。`Builds/Visual11/version.txt` = `2026.12.12.v11.3`。
- 工作区原有 89 个 `.fbx.meta` 的空白差异（Unity 重导入噪声）+ 1 个 `.mat`，未动；完整差异存 `Builds/Visual12/Evidence/00-takeover/worktree.diff`。
- 新工具（仓库内）：`Tools/Visual12/ns12_tour.sh`（RUNBOOK C 节的 `ns12_tour`，自动 caffeinate、900 s 超时、失效判定写 `meta.txt`）、`baseline_reruns.sh`（transition / opera straight 交替）、`summarize.py`（逐轮 CSV + 复跑中位数）。
- V11.3 基线（不录屏，1920×1080，vSync=1，每路线首跑 1 + 复跑 5，全部有效，无失焦/暂停）：`Builds/Visual12/Evidence/00-baseline/summary.csv`

| 路线 | 首跑 | 复跑中位数 |
| --- | --- | --- |
| C5→C6 点继续到首帧 | 892.3 ms | 676.1 ms |
| C5→C6 advance 段最长帧 | 416.7 ms | 233.4 ms |
| 门内景 `through=initial` | 210.1 ms | 19.0 ms |
| loadedToCamera | 303.8 ms | 115.1 ms |
| 113→夜街 crossing 最长帧 | 333.3 ms | 100.0 ms |
| sceneMs / inputMs | 827.2 / 889.5 | 581.8 / 650.2 |
| 夜街 / 水庭 P95 | 17.34 / 17.51 | 17.2 / 17.2 |

- **事实**：复跑时门内景只要 19 ms，长帧（183–233 ms）仍在 C6 第一帧（frame 404→405 的间隔）；过门长帧同样落在夜街第一帧。首跑时门内景捕获本身变慢（210 ms，V11 记录 662.79 ms），且后一帧仍有长帧。**假设**：新场景首次绘制时 Metal 创建着色器变体 × 渲染状态（PSO）；首跑还要从 MSL 源码编译（系统 Metal 缓存未命中）。项目里原本没有任何着色器 / PSO 预热。
- 下一步：Development 包 + Profiler 拆首帧；`PsoWarmup`（`GraphicsStateCollection` 追踪 `-psotrace <dir>`、按关预热、`-nopsowarm` 关闭）做 A/B。

### 2026-12-12 · 01/02 定位 · 主 agent · 原因已确认，修复候选构建中

- 包：`Builds/Visual12/v12.0-r1`（Release，含诊断，行为同 V11.3）、`v12.0-r1dev`（Development，录 PSO 追踪用）。
- **r1 首跑夜街（新包 = 系统 Metal 缓存未命中）**：`[V12Opera] firstFrame` 中湿路面反射镜 `Night_street_damp_reflections` 的相机首渲染 **930.5 ms**，主相机 95.6 ms；`OperaStreetLight.Apply` 合计 12.1 ms（克隆 27 个材质 0.41 ms，`Resources.Load` shader 9.6 ms）。材质准备不是瓶颈（性能代理结论，计时在 `ParadoxStreetArrival.cs` / `OperaStreetLight.cs`，仅 `-frametimes` 时生效）。
- **dev 包 `-logshadercompile`**（`GraphicsSettings.logWhenShaderIsCompiled`）：C6 载入到首帧之间着色器首次上传 42 次、合计 **337.7 ms**（单个 0.1–17 ms：ShojiPaper、Inn/Air、Particles/Unlit、SnowInn_Water 等），首帧长帧 700 ms。证据 `Builds/Visual12/Evidence/01-pso-trace/dev-transition/run.log`。
- **`GraphicsStateCollection` 追踪只在 Development 包里有效**（Release：`BeginTrace` 返回 true 但记录 0 项，`-force-gfx-jobs native/split` 也一样；dev：`parallelPSO=True`，C6 40 变体 / 60 状态，夜街 38 / 75）。做法：dev 包录追踪 → `Assets/_Project/Resources/PSO/<level>_Metal.graphicsstate` → Release 包预热。
- 修复候选 `PsoWarmup`（`Scripts/Rendering/PsoWarmup.cs`）：`LevelFlowDirector` 在 Completing 时（结算 / 章末镜头 / 113 换景期间）`Resources.LoadAsync` 下一关集合并 `WarmUp()` 放到工作线程，不占主线程；持有集合引用防止 `UnloadUnusedAssets` 卸掉着色器。`-nopsowarm` 关闭（A/B、回退）。编辑器内不预热。
- 重录追踪：`ns12_tour.sh <dev包> <dir> Level_C5_Monument transition -psotrace <psodir>`，opera 用 `-tourInput straight|angle|stop`；同目录多次运行自动取并集。

### 2026-12-12 · 01/02 配对计时（r3）· 主 agent

- 包：`v12.0-r3` = r1 诊断 + `Resources/PSO/{Level_C6_SnowInn,Level_ParadoxSanctuary}_Metal.graphicsstate`（dev 包追踪）+ 夜街预热排在场景加载之前 + `SpatialFeedbackAudio` 六个合成提示音进程内只算一次。
- 配对：`Tools/Visual12/paired.sh`，A = V11.3、C = r3、N = r3 `-nopsowarm`，5 轮交替顺序（偶数轮反序）。29/30 有效；A-opera-03 无效（V11.3 巡检 `did not cross Socket_FS_N`，与改动无关）。数据 `Builds/Visual12/Evidence/01-paired-r3/{summary.csv,medians.txt}`。**全部是 Metal 缓存已热的复跑**（r1/r1dev/r2/r3 着色器相同），不是首次观察。

| 中位数 | V11.3 | r3 | r3 -nopsowarm |
| --- | --- | --- | --- |
| 过门 crossing 最长帧 | 100.1 | 66.8 | 100.1 |
| sceneMs / inputMs | 583.1 / 645.5 | 547.4 / 625.8 | 574.6 / 636.7 |
| 切章首帧 firstFrameMs | 712.3 | 655.1 | 661.5 |
| 切章 advance 最长帧 | 183.3 | 199.0 | 183.2 |
| through=initial | 19.4 | 9.5 | 18.2 |

- 结论：预热让过门长帧降约 33 ms（C 对 N，同一包）。缓存热时切章长帧不在 PSO，而在脚本初始化（dev Profiler：场景激活 107 ms、各系统 Start 63 ms、Mono.JIT 约 37 ms、门内景 27 ms，`Builds/Visual12/Evidence/01-profile/transition-spikes.txt`）；vSync 把长帧量化为 16.7 ms 的倍数，差异要用 `-novsync` 诊断看。
- 冷启动（新包首次运行）的编译成本 338 ms 由预热覆盖，但本机已无法再造冷缓存（不删系统缓存），**冷启动收益未实测**。
- 下一步：r4 加 `Core/JitWarmup.cs`（后台线程 `RuntimeHelpers.PrepareMethod` 预编译 NullSpace.Runtime + URP 方法，`-nojitwarm` 关闭），`-novsync` 诊断比较 A / r3 / r4。

### 2026-12-12 · JitWarmup · **已撤回**

- 想法：后台线程预编译 Mono 方法，省掉首帧约 37 ms `Mono.JIT`。r4 用 `RuntimeHelpers.PrepareMethod`：Mono 下基本是空操作（18,786 个方法 29 ms）。r5 改用 `MethodHandle.GetFunctionPointer()`：会触发类型的静态构造函数，URP `ShaderDebugPrintManager..cctor` 在后台线程创建 GraphicsBuffer，崩溃（SIGTRAP，`Evidence/01-novsync/smoke-r5/run.log`）。r6 跳过有静态构造函数的类型：编译 12,030 个方法 445 ms，但游戏随后卡死（主线程与后台 JIT 疑似死锁，`smoke-r6-transition/run.log`）。
- 处理：源码移出工程（存 `Builds/Visual12/Evidence/01-withdrawn/JitWarmup.cs.txt`），r4/r5/r6 包已删。Mono 下首用 JIT 的成本留给 IL2CPP 评估（CLAUDE.md 暂定 Mono，需用户决定）。

### 2026-12-12 · V12.0 交付 · 主 agent

- 试玩包 `Builds/Visual12/v12.0-r3`（8 个启动器，`Tools/Visual12/package.py` 生成，存档 `~/Library/Application Support/NullSpace-Visual12`）。结果与回退写在 `Documentation/Testing/Visual12.md`。
- 测试：EditMode 4682/4682；PlayMode 快档 868/997 通过 + 1 项按新行为更新后通过（`AudioFixesPlayTests`），128 跳过为慢档；RUNBOOK F 节相关慢档 63/65 通过、2 跳过。
- 外部代理：GPT（codex）已按用户要求停用到 2026-12-16（memory `feedback-no-gpt-until-1215`）；接手的 Claude 子代理交付了 G1 夜街街角（分支 `v12/04-street` @ ab0f088b，worktree `~/Dev/NullSpace-gpt04`）、G2 工具（`Tools/Visual12/{package,review_page,collect_timing}.py`）、G3 小屋天际线（分支 `v12/05-shed` @ 8f0c5f9e，worktree `~/Dev/NullSpace-gpt05`）。Kimi K1：`PsoWarmupTests.cs`、`Tools/Visual12/pso_check.py`。Gemini A1：`orders/A1_art_notes.md`。工单在 `Documentation/Handoff/Visual12/orders/`。
- 下一步：V12.1 冰面录像（r3 `-iceDiag 0/32/512/64` 各 3 轮 + 隔离位各 1 轮，`Tools/Visual12/ice_ab.sh`），再合 05/04 分支、生成、指纹对比、截图。

### 2026-12-12 · 03 冰面录像（r3，glaze）· 定位完成，候选未达标

- 录像：`Builds/Visual12/Evidence/03-ice/r3-<mask>-0N`（mask 0/32/512/64 各 3 轮，隔离位 1/2/4/8/16/128/256/nopm 各 1 轮），全部有效。窗口放第二块屏（`ICE_EXTRA="-monitor 2"`）；放主屏被终端遮住时曾卡死一次。
- 同一 mask 三轮结果完全相同（路线和渲染是确定的），所以波动≈0，差异都是真的。
- 分析 `analysis/main/`（`Tools/Visual12/ice_peaks.py`）。全区 isolated_20：0 = 0.1140%；A(32) 0.1106%（−3%）；C(512) 0.1071%（−6%）；B(64) 0.1132%（−1%）。主问题区 `ice_right` 0.376%：A −4%，C −7%，B 0%。都不到 −20%。
- 热图 `heat_r3-0-01.png`：跳变几乎全在冰板四周的灰白霜边（远端右侧最重），呈放射状细纹 = 远处只有几像素高的多边形边沿在转动时爬动。中间的裂纹基本不跳。隔离位 8（关霜色）`ice_right` −19% 但木沿下方翻倍，不是可用方案。
- 判断：主要是几何走样（发售资产 MSAA 关，只有 SMAA）。下一步：`FrameTimeProbe` 加了诊断参数 `-msaa 2|4`，用 r7 录 `-msaa 4` 与 mask 544（A+C）对比；同时记 GPU 时间。

### 2026-12-12 · 05 小屋天际线合入 · 04 街角灰盒撤回

- 05：`v12/05-shed`（8f0c5f9e）的 ArtVista / FirstLight / ExteriorArtTests 以补丁三方合并进 main 工作区。缺省方案 Spire，`NULLSPACE_SHED_SKYLINE=Spire|Cornices|Bridge` 切换。生成后 `MAT_Art_Opening_ShedStreet_Enamel` 顶点 4344 → 3560（与子代理离线重放一致）。98 个场景指纹（`Builds/Visual12/Evidence/fp/before` vs `after`，工具 `Editor/V12SceneTools.FingerprintBatch`）**逐行相同**：只有网格内容变，碰撞和对象都没动。
- 04 街角灰盒：**已撤回**。`V12StreetCorner` 按碰撞量墙找位置：右侧路缘在台阶旁被 31 cm 的台座挡住；左墙沿整条街都有 13–21 cm 的盲框、壁柱和门楣浮雕，扫描 61 个位置（20 cm 步长）全部碰到。灰盒按平墙设计，放进现有墙面需要按浮雕重做（Blender），超出本轮。代码和日志存 `Evidence/04-street/withdrawn/`，场景未改。保留的只有运行时试验 `-v12StreetIndirect`（反射 ×1.35、石材光泽 ×0.78，缺省关）。

### 2026-12-12 · V12 收尾 · 主 agent

- 最终包 `Builds/Visual12/v12.0-r8`（8 个启动器）。对比页 `Builds/Visual12/Review/index.html`。报告 `Documentation/Testing/Visual12.md`（含「仍未解决」）。
- 03：MSAA 4× / 2× 反而 +26% / +31%，几何走样假设不成立；A+C 最好 −10%，未采用。`ice_ab.sh` 在 zsh 下要用 `${=ICE_EXTRA}` 才会按空格拆参数（此前 `-monitor 2` 实际没生效）。
- 06：r8 调了水雾（淡出 38 m、alpha 0.15），截图可见；夜街 +0.23 ms、水庭 +0.26 ms（无垂直同步均值）。
- 测试：EditMode 4693/4693；PlayMode 选中 371 项 0 失败。r8 构建内两条路线 PASS。
- 接手要点：GPT 停用到 2026-12-16；04 街角要重做先看 `Evidence/04-street/withdrawn/` 的量墙日志。

### 2026-12-12 · 03 冰面度量校准 · Codex · 校准完成，画面未验收

- 工程 `~/Dev/NullSpace`，本地 `main` 起点 `e286a8d4`。使用现有 `Builds/Visual12/v12.0-r8`，每轮存档隔离在各自的 `glaze/profile`。只改录制、分析、测试和文档。玩家看到的画面不变，回退工具即可恢复旧流程。
- 本机证据在 [cal-e286a8d4](../../../Builds/Visual12/Evidence/03-ice/cal-e286a8d4/)。`before/` 保存初始状态、工具备份、散列和旧版分析。`r8-pan-A-0N` 和 `fixed-control-A-0N` 各三轮，含路线、JPG、PNG 和日志。`rim/` 保存逐帧计数、边缘偏差、标记图和 r3、r7 复算结果。`verify/` 保存交叉检查、[局部对照图](../../../Builds/Visual12/Evidence/03-ice/cal-e286a8d4/verify/rim85.png)和测试记录。
- 首批 `r8-control-A-0N` 虽然巡检通过，但 `wait` 按现实时间计时，只录到 82、80、79 帧静止画面，全部排除。改为连续 96 步固定视角后重录。前三轮慢转的游戏进程都正常退出。我在录制脚本退出前更新了文件，导致脚本在打印 DONE 后报解析错误。另跑 `check-pan-A-01` 确认脚本正常结束，路线及逐帧结果一致。
- 三轮慢转全区均为 0.114050%，右段均为 0.376013%。静止为零。右段横移为 0.001686%，用一张静帧模拟慢转也达到 0.094508%。第 85 帧右段 501 个实录跳点中，333 个与模拟同位置、同方向。[复测报告](../../Testing/Visual12.md)列出方法和限制。
- `Tools/Visual12/ice_ab.sh` 新增 `ICE_ROUTE=control`，拒绝覆盖已有目录。`ice_control.py` 生成路线，`ice_calibrate.py` 与 `ice_peaks.py` 共用原判据。`Tools/BuildTour/measure-detail.py` 会拒绝把对照录像当慢转，和 V11.3 清单相比多这一处散列差异。原入口重算三轮，CSV 与热图等文件逐字节一致。
- Python 单测 4/4。`SHARDS=1 Tools/verify.sh auto` 通过，Unity 生成 97 个场景，EditMode 4,693 项全过，PlayMode 106 项通过、4 项慢档跳过、0 失败。测试 XML 见 `verify/`。`Tools/test_timings.json` 由验证脚本更新。未跑每日全量 `full`，仍超期。所有作业已结束。

从工程根目录运行以下命令。录制时保持窗口可见，单屏时去掉 `-monitor 2`。复算已有录像时，把 `O` 设为已有证据目录，跳过两条录制命令，给分析结果换一个新目录名。

```zsh
P="$PWD/Builds/Visual12/v12.0-r8/NullSpace.app/Contents/MacOS/NULL SPACE"
O="$PWD/Builds/Visual12/Evidence/03-ice/cal-$(date +%Y%m%d-%H%M%S)"
py="$HOME/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/bin/python3"
"$py" -B -m unittest discover -s Tools/Visual12 -p test_ice_calibrate.py -v
ICE_EXTRA="-monitor 2" Tools/Visual12/ice_ab.sh "$P" "$O" r8-pan 3 A
ICE_EXTRA="-monitor 2" ICE_ROUTE=control Tools/Visual12/ice_ab.sh "$P" "$O" fixed-control 3 A
"$py" -B Tools/Visual12/ice_calibrate.py "$O/result" "$O"/r8-pan-A-*/glaze "$O"/fixed-control-A-*/glaze
```

校准后先看雪宿大厅远端木框与霜边交界处。对比 `summary.csv` 的全区和右段、`rim.csv` 中 `offset=all` 的 P95 以及慢放录像。边缘对比度不足时 P95 留空。不要把静帧模拟的数值当作固定误差扣掉。

### 2026-12-12 · 03 雪宿冰板外沿 · Codex · 慢转达标，默认关闭

- 从 `main` 的 `5a969b52` 构建 macOS Release 试玩包 `Builds/Visual12/v12.1-r9`。构建报告 0 错误、0 警告，签名检查通过。生成阶段仍提示两处旧沙盒外景过期。r8 保留。r9 的 [07 雪宿](../../../Builds/Visual12/v12.1-r9/07-雪宿.command)沿用原画面，[08 雪宿冰面候选](../../../Builds/Visual12/v12.1-r9/08-雪宿冰面候选.command)给 07 加上 `-iceDiag 2048`。两个入口各用独立存档。08 是本机附加入口，重新打包后可用下面的命令启动同一设置。
- `SHD_SnowInn_Ice.shader` 新增两个独立开关。1024 按屏幕像素覆盖的范围对霜粒取平均，2048 在冰板顶面外沿向内做透明度过渡，保留顶面与可见侧面之间的接缝。两项都排除池面、冰块和封条。3072 同时开启两项。不传参数即可恢复默认。未改网格、反射分辨率或谜题逻辑。分析脚本会核对请求的开关和玩家日志，拒绝不匹配的样本。
- [本机证据](../../../Builds/Visual12/Evidence/03-ice/r9-5a969b52/)中，`before/` 为改动前备份，`diagnostics.patch` 为构建时的着色器、开关和测试改动。首次启动窗口失焦，第一道门超时，录像保存在 `invalid/cold/`，已排除。有效慢转在 `pan-开关-轮次/glaze`，共 12 组。`A` 表示不传参数。脚本从 `round轮次-开关-01` 移到对应目录，日志仍记原路径。`measure-*` 有逐帧数据，`peaks/` 有默认与 2048 首轮热图，`controls/` 有静止、横移与静帧模拟。原脚本 `ice_peaks.py` 与 `measure-detail.py` 复算一致。
- 2048 的右段跳变率从 0.376013% 降到 0.258608%，全区从 0.114050% 降到 0.085368%。远端位置偏差 P95 从 0.175 降到 0.066 px，白边向内收约 1.15 px。近端跳点没有减少。见[复测报告](../../Testing/Visual12.md)和[对照页](../../../Builds/Visual12/Evidence/03-ice/r9-5a969b52/Review/index.html)。
- `walk-*` 四组各一轮，通过输入系统按 W 走近、按 D 横移，转身再转回，检查仍在大厅且没有跌落。各取对齐的 126 帧，保留五个机位 PNG。页面 33 个本机引用均有效。用无头 Chrome 通过本机回环地址检查了 2048 的分屏、慢转和走动双视频，原速、半速都能播放。截图与日志在 `output/playwright/`。
- `bench-*` 是关闭垂直同步、不录制的独立计时。默认组和 2048 轮流先跑，第一对单列，其余五对取中位数。日志中 `vSync=0` 的启动提示符合预期。`cross-*` 另存其他场景的画面回归。两组共 8 次，都通过了路线检查。
- Python 单测 5/5。Unity 生成检查通过，EditMode 4,694 项全过，PlayMode 150 项通过、0 失败。雪宿冰面 26 项（含慢档）、水面 17 项、镜面 1 项和显示设置 2 项全过。另有两项章节菜单慢档跳过。日志与 XML 在 `verify/`。未跑每日全量 `full`，仍超期。
- 雪宿大厅尺寸为 10 × 8 m，在这条路线里无法跨过平面反射的 12 m 启停距离。下轮先试更窄的外沿过渡，按同一机位同时复测跳点、位置偏差和内缩量。另选足够长的冰面视线，补测反射启停、低档与高分辨率，再决定是否默认开启。

从工程根目录执行以下命令。录制前关闭其他 Unity 作业，单屏去掉 `-monitor 2`。最后一条命令供单独试玩。

```zsh
P="$PWD/Builds/Visual12/v12.1-r9/NullSpace.app/Contents/MacOS/NULL SPACE"
O="$PWD/Builds/Visual12/Evidence/03-ice/recheck-$(date +%Y%m%d-%H%M%S)"
py="$HOME/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/bin/python3"
ICE_EXTRA="-monitor 2" Tools/Visual12/ice_ab.sh "$P" "$O" pan 3 A 1024 2048 3072
ICE_EXTRA="-monitor 2" ICE_ROUTE=control Tools/Visual12/ice_ab.sh "$P" "$O" control 1 A 2048 3072
"$py" -B Tools/Visual12/ice_calibrate.py "$O/result" "$O"/pan-*/glaze "$O"/control-*/glaze
Builds/Visual12/v12.1-r9/07-雪宿.command -iceDiag 2048
```

本机证据目录还保留了 `walk.json`、`bench.json` 和实际执行的 `capture.zsh`、`check.zsh`、`regress.zsh`。这些脚本按本轮目录命名，复测时请使用新目录。下面是本轮的 Unity 验证命令。

```zsh
SHARDS=1 EXHAUSTIVE=SandboxSnowInnIcePlayTests \
PLAY='SandboxSnowInnIcePlayTests|SandboxSnowInnWaterPlayTests|LevelC4MirrorPlayTests|SettingsDisplayPlayTests' \
Tools/verify.sh smoke
```

### 2026-12-12 · 03 雪宿冰渠两侧 · Codex · r10b 候选

- 起点为本地 `main` 的 `67340c4f`。r8、r9 和原有工作区改动保留。新包均为本机 macOS Release，52 个场景，构建报告各为 0 错误、0 警告，签名检查通过。生成时仍有两处旧沙盒外景过期提示。
- [r10 证据](../../../Builds/Visual12/Evidence/03-ice/r10-67340c4f/)保留改动前文件、首批试验补丁、7 组录像和淘汰依据。4096、8192、16384 及其组合仅供首包复现。r10b 拒绝这些位，避免同一命令静默变成另一种试验。
- [r10b 证据](../../../Builds/Visual12/Evidence/03-ice/r10b-67340c4f/)中，`changes.patch` 是构建时的改动，`pan-*` 是逐轮原始帧，`measure-*` 是分区和边缘数据。近端偏差写在 `near.csv`，逐帧垂直残差在 `positions.csv`。内缩量按对应帧、对应列相减，每帧取中位数，再对 90 帧取中位数。对比度低于 60 时不报告偏差。新增分析前后，r9 默认和 2048 首轮原有三张 CSV 逐字节一致。
- 默认与 65536 各三轮，右段跳变率从 0.376013% 降到 0.225161%，远端偏差 P95 从 0.175 降到 0.061 px。65536 的远端内缩为 0.048 px。近端偏差仍为 0.299 px。巡检开关 `-tourDimRailFrost` 只压暗木框上的霜条，不写回材质。该组对比度偏低，仅用于定位。详见[复测报告](../../Testing/Visual12.md)。
- 两次直接从入口定位庭院，都被 `ExteriorBounds` 送回门口。改成先走过两道门进入大厅，再定位庭院。性能档另排除了失焦和过门超时各一次，还有一次探针未到达大厅。失败样本和首版路线在 `invalid/`。有效路线以证据目录的 `gate.json` 为准，`routes.py` 生成的是最初的直达版本。
- 默认和 65536 各补一轮性能档、1440p、庭院往返、走近回头、静止和横移。性能档的反射贴图实测为 490 × 275。庭院采样 9.049–13.004 m，两组都在 12 m 外停绘，回到近处恢复。参见[探针记录](../../../Builds/Visual12/Evidence/03-ice/r10b-67340c4f/gate.csv)。原始采集日志在 `first.log`、`next.log` 和 `resume.log`。
- 大厅同一机位轮换测试默认、2048 和 65536，每组 4 轮，每轮 12 秒。2048 首次过门超时，重跑后计入。最长一帧为 43.31 ms，未复现上轮的 84.83 ms。65536 超过 1/30 秒的帧占 0.95%，默认占 0.25%。第四轮平均帧时分别为 10.71 和 7.53 ms。启用前还需排查长帧。见[逐轮计时](../../../Builds/Visual12/Evidence/03-ice/r10b-67340c4f/timing.csv)。
- [对照页](../../../Builds/Visual12/Evidence/03-ice/r10b-67340c4f/Review/index.html)的 41 个本地引用均可用。已在 Chrome 检查分屏、原速、半速和走近回头录像，见 `output/playwright/`。清理磁盘时用 APFS 独立克隆保存相同帧，去重后复核 39,477 份 JPG，SHA-256 全部一致。清单在 `verify/frames.sha256`，从工程根目录校验。
- 测试记录与逐项复核在 `verify/`。Python 单测 6/6。`SHARDS=1 Tools/verify.sh full` 返回 0，EditMode 4,694 项全部通过，PlayMode 983 项通过、14 项跳过、0 失败。跳过的有 13 项按需截图和 1 项灰盒关卡画板检查。冰面诊断 4 项、雪宿冰面 26 项、水面 17 项、显示设置 2 项和第四章镜面 1 项均通过。脚本更新了 `Tools/test_timings.json`，本轮未单跑求解器。测试审计另报第五章落井用例耗时 40 秒，建议转入慢档。两处测试引用了缺少 JSON 的 `Level_ParadoxSanctuary`，这次未改。
- PlayMode 结束时 Unity 重新导入了第七章玻璃材质，`Props2_M_C7Puzzle_Glass.mat` 的 `_SrcBlend` 从开工时的 5 变成 1。已按开工快照恢复为 5，逐字节核对原有资产差异，材质未暂存。

从工程根目录复测时，先关闭同工程的其他 Unity 作业。单屏去掉 `-monitor 2`。重录要用新目录。最后一条命令可在没有 08 入口时单独启动候选。

```zsh
P="$PWD/Builds/Visual12/v12.1-r10b/NullSpace.app/Contents/MacOS/NULL SPACE"
O="$PWD/Builds/Visual12/Evidence/03-ice/recheck-$(date +%Y%m%d-%H%M%S)"
py="$HOME/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/bin/python3"
ICE_EXTRA="-monitor 2" Tools/Visual12/ice_ab.sh "$P" "$O" pan 3 A 65536
ICE_EXTRA="-monitor 2" Tools/Visual12/ice_ab.sh "$P" "$O" screen 1 2048 32768
ICE_EXTRA="-monitor 2 -tourPerformance" Tools/Visual12/ice_ab.sh "$P" "$O" low 1 A 65536
ICE_EXTRA="-monitor 2 -tourDimRailFrost" Tools/Visual12/ice_ab.sh "$P" "$O" dim 1 A
ICE_EXTRA="-monitor 2" ICE_ROUTE=control Tools/Visual12/ice_ab.sh "$P" "$O" control 1 A 65536
"$py" -B Tools/Visual12/ice_calibrate.py "$O/result" "$O"/*/glaze
Builds/Visual12/v12.1-r10b/07-雪宿.command -iceDiag 65536
```

本机的 `walk.json`、`gate.json`、`shot.json` 和 `bench.json` 分别用于走动、反射距离、反射贴图尺寸和计时。用 `common.zsh` 中的 `ice_run` 复测，1440p 单独用 `hi.zsh` 和 `native.py`，不要把高分辨率帧送给 1080p 分析脚本。

## V13 · 从 113 号门到水庭（2026-12-12）

- 从 `af7059ed` 起做独立候选。r1 在正式场景比较[弧棚和琴徽](../../../Builds/Visual13/Evidence/street-af7059ed/Review/trial.html)。弧棚遮住石线，保留琴徽。r2 调整票窗、铜管与路缘的衔接，在瀑布两侧加灯。r3 用 r2 实拍图更新门内五面投影。共增加 4,696 个三角形、两个渲染器、一个材质。没有新增实时灯、阴影投射、反射相机或碰撞体。
- [两次换幕](../../../Builds/Visual13/Evidence/street-af7059ed/Review/full-run.mp4)依次通向 101 和 114。[穿门到下层回望](../../../Builds/Visual13/Evidence/street-af7059ed/Review/passage.mp4)保留原来的切镜和淡黑。自动走位在桥前相差 6 cm，滑动对照改用同坐标补拍。门前用两段原始录像中门框对齐的帧。票窗在门槛附近才露出，贴近门框斜看仍会看到静态投影的视差。
- r8 与 r3 各六次直行，首轮单列。五次复跑的夜街 P95 中位数从 16.87 增至 17.11 ms，水庭从 17.08 降至 16.94 ms。恢复移动从 627 增至 629 ms，过门最长帧从 83.34 增至 83.37 ms。[逐次数据](../../../Builds/Visual13/Evidence/street-af7059ed/timing.csv)无有效 GPU 计时。r3 斜进和停步再走均通过。r8 前两次录制失焦，使用第三次有效录像。
- 两场景共 1,189 行碰撞记录与 V12 一致。构建和签名校验通过。EditMode 4,695 项全部通过。PlayMode 872 项通过，125 项按配置跳过，0 失败。歌剧院和水庭相关的 40 项全部通过。审计提示 C5 一项测试用时 39 秒，另有两条关于生成场景缺少 JSON 的提示。详见[验证记录](../../../Builds/Visual13/Evidence/street-af7059ed/verify/auto.log)。

## V14 · 大厅与阶梯教室（2026-12-13）

- 从 `fcc78c11` 开始。大厅让东墙高窗的光止于柱脚，保留两侧光带。学校在三排桌面加斜光，LT-1 沿墙右移 32 cm、上移 11 cm，轴盘离灯条再远 22 cm。两处合计增加 84 个三角形。两场景的渲染器数不变，2,146 行碰撞记录一致。
- [大厅步行](../../../Builds/Visual14/Evidence/hall-school-fcc78c11/Review/r1-film.mp4)与[两轴旋转](../../../Builds/Visual14/Evidence/hall-school-fcc78c11/Review/r1-lesson.mp4)均来自正式包。两版东墙慢转 49 次相邻帧比较均无超过 60 级的变化。柱脚近景左边仍有细亮线。学校从栏杆下能读清 LT-1，实际两次旋转依次到达姿态 11 和 0。另测英文、高对比度和减少运动。新玩家和 Windows 尚未验证。
- [24 次交替计时](../../../Builds/Visual14/Evidence/hall-school-fcc78c11/timing.csv)每版每场景各六次。五次复跑的 P95 中位数，大厅从 17.61 增至 17.65 ms，教室保持 16.72 ms，旋转从 16.71 增至 16.72 ms。第一次按 Q 后，12 次中有 11 次记录到约 50 ms 的长帧。第二次均未记录到，见[预览日志行](../../../Builds/Visual14/Evidence/hall-school-fcc78c11/preview.csv)。没有有效 GPU 计时。
- 构建、签名和两个章节的实际启动通过。自动回归中 EditMode 4,695 项、PlayMode 117 项通过，4 项其他章节和菜单的慢速测试按配置跳过。另跑大厅和学校的 PlayMode 测试 14 项，全部通过。录像、图片和测试报告保留在本机 `Builds/Visual14/Evidence/hall-school-fcc78c11`。

## V15 · 《折痕》的票角与裁口（2026-12-13）

- 从 `75775e1c` 开始。[《双票》](../../../Builds/Visual15/Evidence/paper-75775e1c/Review/r2-film.mp4)加厚票边，抬起折角，补纸背和窄投影。三版六个机位均能数清两侧的票孔。远处慢转 88 组三帧中，两条虚线区域孤立亮暗变化的像素占比，V14 为 4.78%，r1 为 4.21%，r2 为 1.04%。r1 的平均亮度误差上升，最终采用边缘渐变的 r2。
- [《光路剪切》](../../../Builds/Visual15/Evidence/paper-75775e1c/Review/r2-motion.mp4)在两道墙面开口的正反面加连续裁口。首次剪切时中心显示按键、时长和进度，底部提醒不可撤销。提醒到期后，中心保留警告。低头剪地板时文字会短暂遮住一小段虚线。四关 476 行碰撞记录与 V14 一致。
- [24 次交替计时](../../../Builds/Visual15/Evidence/paper-75775e1c/timing.csv)中，五次复跑的 P95 中位数，《双票》保持 6.15 ms，《光路剪切》从 5.67 增至 5.71 ms。两版每次折开、剪开和穿门都出现超过 1/30 秒的帧。r2 剪开后最长 66.72 ms。下次查动画结束、门内画面更新和穿门各占多少时间。
- 自动回归通过 EditMode 4,695 项、PlayMode 149 项，4 项按配置跳过。折门和剪切专项 34 项全部通过。试玩包已验证签名和两个分章入口。保留 [17 组实机截图和两段同步录像](../../../Builds/Visual15/Evidence/paper-75775e1c/Review/index.html)。全部证据在本机 `Builds/Visual15/Evidence/paper-75775e1c`。

## V16 · 《致牛顿》夜厅与穹顶（2026-12-13）

- 从 main `fb42d44b` 接手。[基线和 r2 实机对照](../../../Builds/Visual16/Evidence/dome-fb42d44b/Review/index.html)共 13 组截图、两段同步录像。回望南门，桥沿亮度中位数从 42.38 升到 80.12，黄铜从 82.84 升到 145.16，暗坑保持 1。低亮度只做了 35% 线性亮度模拟。
- 基线和 r1 的夜空会在南门更新预览时跳成白天。r2 先还原大厅，再恢复穹顶。相同的 294 帧里，三版分别有 23、24、0 帧大面积亮闪。[逐帧记录](../../../Builds/Visual16/Evidence/dome-fb42d44b/verify2/flash.log)保留了具体帧号。重测的 23 处墙面标记只更新了校验键，日夜颜色没变。
- [12 次交替计时](../../../Builds/Visual16/Evidence/dome-fb42d44b/timing.csv)中，回到白天时每帧镜面渲染从 2.00 次降到 1.74 次，六次最慢帧从 50.03 增至 66.71 ms。连接段没有镜面提交，但最长帧的复跑中位数从 17.87 增至 33.30 ms。没有证据表明整体更流畅。
- [r2 复测](../../Testing/Visual16.md)通过 EditMode 4,698 项、PlayMode 185 项，6 项按配置跳过。完整日夜路线五颗星、零跌落。《致牛顿》和《双票》共 901 行碰撞记录与 V15 一致。试玩包签名、06 入口及英文、高对比度和减少运动模式通过。证据保存在本机 `Builds/Visual16/Evidence/dome-fb42d44b`。

## 2026-12-13 · V21–V24 并行首轮 · Codex 与三个子代理

- 在 `~/Dev/NullSpace` 的 main 上从 `fb8b2cd2` 取副本，V21、V23、V24 用 `Builds/Visual22/v22.0-parallel1`。V22 用该包做排查，再用 `v22.0-parallel2` 交错计时。运行同级启动文件会在各自的 `profiles` 目录新建存档。C8 开发与本轮同时进行，独立包没有纳入后续 C8 提交。
- [V21](../../Testing/Visual21.md) 教程 16 关复核旧图，另复测 4 关。[学校](../../../Builds/Visual22/v22.0-parallel1/21-学校走廊.command)从章节入口进，四楼 401-2 门牌对比提高。走廊两帧超过 33.3 ms。首次选轴仍需跟踪。
- [V22](../../Testing/Visual22.md) 12 关主解通过，7 关的 88,779 条视线结果一致。两版各跑三趟 90 秒，过门峰值中位数 49.86→33.18 ms。整段 P95 为 17.52→17.53 ms。《光剪》确认后峰值中位数 66.50→33.34 ms。《折纸》拉远时仍有两段米色遮屏。
- [V23](../../Testing/Visual23.md) 共 14 份有效计时。探针缓存没有稳定收益。门牌提亮组回昼峰值中位数 33.38→49.96 ms，未查明时钟回调变慢的原因。两种结局、返回大厅和继续存档均通过默认回归。
- [V24](../../Testing/Visual24.md) [雪宿门槛](../../../Builds/Visual22/v22.0-parallel1/24-雪宿门槛.command)在夜间照亮客房来路，天亮关闭的东门不变。客房转身仍有约 33 ms 的长帧。另测的霜条慢转右段跳变率从 0.376% 增至 0.577%，未改原冰面。
- 代码在 `Tools/Visual21` 至 `Tools/Visual24`，正式 Assets 无本轮修改。各轮报告附原帧、失败试验和复测命令。失焦与其他工程任务重叠的计时单列保留。[联合回归](../../../Builds/Visual22/Evidence/parallel-fb8b2cd2/verify/auto.log)和[测试 XML](../../../Builds/Visual22/Evidence/parallel-fb8b2cd2/verify/TestResults/)记录 EditMode 4,699 项通过，PlayMode 952 项通过、45 项跳过，零失败。审计提示 C5 落井测试耗时 102 秒。两个签名包均保留，已清理本轮三个临时工程。

## 2026-12-13 · V25 并行精修与 M3 复测

- 基底 `8cb01e5e`。两版签名包在 `Builds/Visual25`。正式 Assets 未改。r2 走六个编号入口，01 和 02 对照《折纸》，03 和 04 对照歌剧院，05 和 06 对照《两张票》。每次独立存档，直接启动 app 不会打开试验。
- 计时和录像分开。r1 四档用 `checked/action`，性能档已替换一份时钟异常样本。r2 两组完整记录在 `recheck/action` 和 `quiet/action`。不要把 `repeat` 的两对算成完整三次。《折纸》章末第三次候选计时用 `ArcFix`。所有原始结果保留在 [pass-8cb01e5e](../../../Builds/Visual25/Evidence/pass-8cb01e5e/)。
- Unity 隔离回归通过 4,701 项 EditMode 和 977 项 PlayMode，跳过 46 项，零失败。纪念碑落井测试有一条 54 秒耗时告警。日志已归档，本轮临时工程已清理。
- 下轮优先查《折纸》章末首秒及 113 过门，分别记录实际帧间隔。用 [Mac 入口](../../../Builds/Visual25/v25.0-r2/retest.command)和 [Windows 脚本](../../../Builds/Visual25/v25.0-r2/retest.cmd)复测其他设备。Windows 需另构建匹配的 exe。待授权后再安排陌生玩家首玩。
