# 已知问题（Issue 列表）

Issue 记在这里（GDD 9.4：已知问题要记录，不用临时 workaround 掩盖）。远端是私有仓库 `constana-an/NullSpace`（2026-11-04 起）；是否迁到 GitHub Issues 待定。

| # | 状态 | 模块 | 问题 | 原因 / 备注 |
|---|---|---|---|---|
| 1 | 已修复（视觉层，Sprint 4） | PlayerMotor / PlayerViewMotion | 上台阶时约 0.18 m 的前向跳变 | **原因**：`TryStepUp` 要一次把身体推进 `radius/2 = 0.175 m`，让台阶边角落到胶囊底部球面下方，否则会"落得比原来还低"。试过改成每帧只按本步距离推进、沿边角滚上去：60 fps 下可行，但在帧很短时（batch 模式）身体会挂在 0.3 m 台阶的边角上（只升到 0.2 m），太脆弱，已回退。**现在的修法**：物理上保留 0.175 m 推进（可靠落到台面），`PlayerMotor.SteppedUp` 报告超出本步的那段距离，`PlayerViewMotion` 让镜头先留在原处，再按 `stepSmoothTime` 指数追上（和台阶高度平滑同一机制）。测试 `Walking_UpAFullHeightStep_HasNoForwardPop`：身体仍有 > 0.05 m 的单帧推进（前置条件），镜头每帧超出步速 < 0.03 m。碰撞、交互射线都按真实位置，不受影响 |
| 2 | 待定 | Prototype_01 数据 | `Socket_B_02` 的 `offsetZ` 用 2.75，不是 §4.4 的 2.9 | 2.9 + 1.1 + 0.15（框）= 4.15，超过 4 m 的半边长，框放不下。2.75 让框外沿与北墙内面齐平。代价：+90° 后门槛高 0.15 m（低于 0.3 m 台阶，可直接走过），−90° 时高 5.65 m（§4.5 写的是 5.8 m）。若坚持 2.9，需要支持"框嵌进墙里"的舱口 |
| 3 | 设计偏差 | 扫描器 | §4.7 第 2 步写扫描器显示 `A_01 ↔ B_01（固定）`，实际在进入 B 之前只显示 `A_01 -> ?` | B5 规则是"两端都已发现才显示连接"，B_01 要进入 B 才会被发现。如果希望固定连接一开始就可见，可以给 B_01 加 `"discovered": true` |
| 4 | 有意为之 | 发现 | 注视发现只在**隔着窗户玻璃**时生效；隔着打开的门洞看到的东西不算 | 出生点面朝 A_01，打开的膜后面正好是物理上的 B_01，会被误判为"看到了"。门通向的是逻辑连接，不是门后的空间 |
| 5 | 已关闭（Sprint 6A，2026-11-04） | 美术 | A 房间窗边的标牌"EXIT > C-01"从 C 隔窗看是反字 | TextMesh 双面可见。**处理**：美术风格 Art_v1 的标牌改成网格字形（`Tools/Blender/build_kit.py` 生成的 `SM_Glyph_*`，单面，只朝读者）+ Navy 底板；房间编号牌（`A-01` 等）同样做法。背面只看到底板，不会出现反字。灰盒风格（其他关卡）仍是 TextMesh，换风格时一并解决。证据：`ArtBible_v0.2.md` §5、截图 `2_A_window_to_C` |
| 6 | 已关闭（Sprint 6A，2026-11-04） | 美术 | 窗框（Navy）在房间灯光下偏灰 | **处理**：Art_v1 用手写 `SHD_Stylized_Flat`，Navy 材质的亮 / 暗档都留在 Navy（暗档目标就是 Navy），不再被点光源提亮成灰；窗框加厚并带中梃，外加 Navy 描边。材质审计 `ArtMaterialAudit` 确认窗框 `_BaseColor` = Navy。证据：`ArtBible_v0.2.md` §2、§8 |
| 7 | 范围外 | 结尾 | 通关后直接淡出到"PROTOTYPE COMPLETE"，没有 B6 / Q6 的"可控外部段 + 拉远" | 属于 Demo 06，不在原型范围 |
| 8 | 范围外 | ROTATE × 物体 | 可移动物体（§1.2）未实现 | 原型关卡不需要；Demo 04 需要 |
| 9 | 待验证 | 平台 | Windows 构建未在 Windows 机器上实测 | 需要一台 Windows 机器 |
| 10 | 待定 | UI | 所有 UI 文案仍是 ASCII 英文 | 等 CJK 字体（Localization）就绪 |
| 11 | 待观察 | Reset | Reset Puzzle 单击 Backspace 立即生效，没有确认 | GDD 3.7 要求"快速、可预测"；试玩时观察是否有人误触 |
| 12 | 仅测试环境 | 测试 | `InputTestFixture` 里同一帧先 `Release(W)` 再 `Press(另一个键)`，W 会被当成仍按下 | 测试夹具按未处理的设备状态构造事件；真实设备不受影响。测试里松键后先等一会再按别的键 |
| 13 | 说明 | 构建验收 | `-autoplay` 驱动的是游戏组件（移动意图、视角、CONNECT/ROTATE 控制器），不经过键鼠设备 | 设备输入链路由 PlayMode 测试（InputTestFixture 模拟键盘）覆盖；真人键鼠试玩由试玩包覆盖 |
| 14 | 已解决（2026-11-04） | 工程位置 | 工程放在 iCloud 同步的 `~/Documents` 里，iCloud 会给频繁改写的文件生成 "名字 2" 冲突副本 | Sprint 4 构建损坏的根因：旧 `Library` 里有 264 个这类副本（如 `ScriptAssemblies/Unity.TextMeshPro 2.pdb`），导致程序集被重复登记（TypeDB 一万多条）和 `level0` 损坏。工程里还有：`Assets/_Project/ScriptableObjects/SO_Player_Default 2.asset`（Sprint 3 以前就已提交；是旧手感数值的副本，GUID 不同，无引用）、`ProjectSettings/* 2.asset`、`UserSettings/Layouts/* N.dwlt`、`Builds/macOS/NullSpace 2.app`。建议把工程移出 iCloud 同步目录（例如 `~/Dev/NullSpace`），再清理这些副本。**处理**：已迁到 `~/Dev/NullSpace`（复制时排除 Library、Builds 和所有 `* N.*` 副本），删除已提交的 `SO_Player_Default 2.asset`（确认无引用），全新导入 Library 后测试和构建重新验证 |
| 15 | 设计偏差（S6B） | Level 03 数据 | Levels_v0.2 §3.6 说储藏间 D "没有窗"，但 §3.2 / §3.3 要求 D 东墙有窗，且 D_01 要能从 H 隔两层窗被发现 | 按 §3.2 表实现（D 有东窗）；否则 D_01 无法被发现、§3.6 的"先连储藏间"错误路线也不成立。若要"死角感"，可以把 D 的窗改小或调暗 |
| 16 | 设计偏差（S6B） | Level 01 数据 | §1.1 图上两条走廊之间写"0.75 m 虚空"，按 §1.2 原点 ±2.5、宽 4 m、墙厚 0.25 m 实际是 0.5 m | 以 §1.2 的数值为准（玻璃隔断看起来更像一整面墙，教学意图不变） |
| 17 | 待定（S6B） | 关卡流程 | 01 / 02 通关后直接淡出进下一关，不显示用时 / 统计；只有 03（序列最后一关）停在完成画面 | 统计已写进 Player.log（`[Playtest] level_complete`）和存档（最佳用时）。如果试玩需要关间小结，再加一个关间画面 |
| 18 | 说明（S6B） | 存档 | 存档在 `~/Library/Application Support/<公司>/<产品>/progress.json`；Editor 用 `progress-editor.json`，`-autoplay` 用 `progress-autoplay.json`（每次清空），PlayMode / EditMode 测试用临时文件 | 构建里想"从头玩"：主菜单 New Game 即可（已完成关卡在选关里保留）。暂无"清除存档"按钮（SYS-04 设置菜单时再加） |
| 19 | 待定（S6B） | UI 文案 | 新加的菜单 / 提示 / 完成标题走 `UiText` 字符串键；原有 HUD 文案（toast、旋转/连接提示、扫描器）仍是代码里的英文常量 | S7C 接 Unity Localization 时一并迁入字符串表（键名约定见 `UiText.cs`） |
| 20 | 说明（S6B） | 场景指纹 | 每个关卡场景多了 `LevelInfo`、`LevelFlow`、`PlaytestLog` 三个对象，生成列表里多了 `MainMenu` | 美术线 rebase 后做指纹对比时，这三个对象和 MainMenu 是关卡线新增，不是外观层改动 |
| 21 | 说明（Sprint 6A） | 美术 / 灯光 | A 房的"阳光长条"不是真正的方向光阴影 | 原型布局里 C 房紧贴 A 的东窗（相距 2 m、同高），0.35 m 深的窗框又把低角度阳光切成一条缝，真实太阳（`Sun`）只能在 A 地面留下很窄的光斑。Art_v1 在每扇朝阳的窗外加一盏带阴影的 Peach 聚光（`WindowShaft_*`）沿"窗口视角的太阳方向"打进来，窗框和中梃投出长条阴影；真实太阳仍负责外立面和天空中太阳的位置。六关的窗户布局设计时应给阳光留出通道（`ArtBible_v0.2.md` §3） |
| 22 | 待观察（Sprint 6A） | 美术 / 描边 | 描边落在暗面（Navy 暗档）上几乎看不见 | 有意为之：参考图中暗部与轮廓同色。亮面、门框、窗框、天空剪影上的描边清楚。如果试玩反馈"暗处分不清形状"，可把暗档描边换成 Ivory 细线（`NullSpaceOutline` 加一个暗部颜色） |
| 23 | 待查（Sprint 6A 发现，玩法 / 音频线） | 性能 | ROTATE 开始后约 0.4 s 有一帧约 50 ms 的卡顿 | 构建内 `-autoplay -frametimes` 的尖峰日志（`FrameTimeProbe`）：Art_v1 与**灰盒**构建都有（灰盒 48.7 / 48.8 ms，Art_v1 50.4 / 54.1 ms），关掉旋转房间顶灯的阴影也仍在，所以不是美术引入。单帧尖峰把"旋转中"段（约 300 帧）的 1 % low 拉到 33–51 fps，S7 的 1 % low ≥ 50 只在这一段边缘。疑似旋转开始时的一次性工作（程序合成机械声 / 着色器 PSO 首次编译 / 事务），需要在 Editor Profiler 里抓一帧确认。**S6D 补充（2026-11-05）**：现在这一帧是 36–60 ms；同一时间把关卡切回 Art_v1 重新构建，尖峰 60.1 / 64.5 ms，与 Art_v2（43.5–49.8 fps 的 1 % low）一样，所以与外观层无关 |
| 24 | 说明（S6D） | 美术 / 关卡布局 | 01–03 和原型里**每一扇窗都正对另一个房间**（01 两条走廊之间 0.5 m，03 的 H / L / D 之间 0.5 m，原型 A 东窗对 2 m 外的 C），Art_v2 的远景（`ArtVista`）只能从玻璃顶和斜着看出去的角度看到（例如 03 从 L 的北窗越过 X 的墙角） | 正对窗户看到的是邻屋的暖色外墙和室内，读得出"景深"但不是 C-13 那种"窗外一条街"。要真正的外景需要关卡线给窗户留出朝外的视线（S7B 或 S10A）。证据：`ArtBible_v0.2.md` §10.6、截图 `img/v2/v2_L03_4_L_window_vista.jpg` |
| 25 | 待观察（S6D 发现，玩法 / UI 线） | 性能 | 1280 × 720 全流程 `-autoplay` 中有一次：Prototype_01 进入 CONNECT 时一帧 432 ms、Reset Puzzle 时一帧 563 ms | 同一构建的上一次全流程最大帧只有 59 ms，1920 × 1080 的分关运行也没有，所以按偶发记录（当时另一条线可能在同一台机器上跑 Unity）。如果试玩里出现"打开扫描器 / 重置时卡一下"，先查 UI Toolkit 首次构建面板和 `RestoreSnapshot` |
