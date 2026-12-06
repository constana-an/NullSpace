# C6-L1 交接：第 6 章整章室内光照 + 分幕观感

分支 `art/c6-l1`，基于 main `ae2e8557`。没有合并，没有推送。经过两轮试点，lead 批准后全量重烘。

## 1. 改了什么

### 烘焙（`compile_inn_room.py`，只改灯光部分）

带假高窗的房间（C6_KEYS：reception / ice_gallery / upper_gallery / bath_entry / service_gallery / guest_corridor，共 25 间）：
- **高窗就是光源**：窗格改成自发光的冷色玻璃 `moon_glass`（#B2C2F4，emit 1.3），深木框加两根竖棂，没有纸格，不会被当成障子。窗格尺寸 1.62 × 0.64 m。
  `moon_glass` 在模块里动态加进调色板，没有改 `ipal.py`，所以 dot 的外景 hash 不受影响。
- **月光斑**：平行光矩形面光源（Area、spread 1.2°、#7E97FF），在地上落一块与窗格同形状、边缘清楚的平行四边形冷光斑；同一扇窗再向对面墙打一块约 0.42 倍亮的光斑，光有了来去的路径。
- **填充光**：原来 84–100 W 的中性顶部填充是天花和墙跟地板一样亮的主因，改成 34–40 W 的近中性弱填充（#FFEFE0）。reception 侧补光 132 → 36 W，service 侧补光 48 → 18 W。门缝透进的天空 0.19 → 0.10。

冰槽两端的光池（所有不可旋转、有长冰槽的房间，现在包括 C6_KEYS 房间）：
- 每端由两盏聚光叠成：外圈 30°、blend 0.06、80 W，边缘干净；内核 24°、blend 0.85、150 W。
- 效果是灯下最亮、向边缘渐暗，读成"光"，不像贴在地上的圆片。
- 颜色 #FFD6A8，暖白琥珀色，比灯本身的橙色淡。

其他房间：
- BATH：两盏中性填充减半（180 → 100 W、75 → 45 W）；池上吊灯点光半径 0.3 → 0.1，阴影更硬。
- 无高窗的 "" 类房间：行灯点光半径 0.3 → 0.08，顶部填充 260 → 120 W。
  本关里这一支实际上没有房间走到：SIDE、BYARD、BFRONT 是雪院，走 yard 分支；POND、FLIP 走 C6-04b 选项编译器，灯光照原样。所以这些房间前后亮度一样，见第 2 节。
- FLIP 保留壳上的灯；C6-04b 的房间选项（openSky / axisWallPanels / lampPanels / courtyardWindows / lanternGeometry / windowShoji）都照常生效。

### 分幕观感（运行时，只改外观，不加碰撞体）

`Scripts/Rendering/SnowInnActLook.cs`：
- 由 `SnowInnLevelStyle.Atmosphere` 安装，挂在新建的场景对象 `SnowInnActLook` 上。
- 订阅 `ActDirector.Changed`，同时每帧对一次 `ActDirector.CurrentActId`，所以开局、切幕、读档继续、重开都对得上。

`SHD_SnowInn_Compiled` 按烘焙光的 (r − b) / 亮度分三档，每档一个增益：
- 冷：约 −2，月光 / 窗光。
- 中性：0.2–0.45，房间填充。
- 暖：0.7–1.1，灯和光池。

三档之间留有很宽的间隔，烘焙噪声不会让像素在两档之间跳。另外：
- 冷色自发光玻璃跟着冷档的亮度变化，灯的辉光不受影响。
- 还有一个 lift 项（albedo × lift）。
- `SHD_SnowInn_Sky` 加了 tint / add。
- 同时调环境光、雾色、Moon 光源。

所有全局变量都存成"增益 − 1"，所以没设置时就是原样。

三幕：
- **黄昏** = 烘焙原样（恒等）。没有分幕的关卡和沙盒也停在黄昏。
- **夜**：中性档 ×(0.22, 0.26, 0.44)；冷档 ×(0.40, 0.36, 0.20)，月光斑变成约 1/3 亮的灰蓝；暖档 ×(0.90, 0.82, 0.74)。天空、环境光、雾、月光都压暗偏蓝。整体大约只有黄昏的一半以下亮度，暖灯、行灯、障子成为主光。
- **晨**：冷档提亮偏粉，中性档 ×(1.12, 1.04, 1.14)，暖档减弱，阴影略抬。保持柔和。

组件禁用时全部还原，所以菜单背景、门膜采集和别的关卡都不会继承夜晚。

### 共享工具（小的加法）

`Editor/ArtCapture.cs`：机位 JSON 的 ShotSpec 加了可选字段 `"act"`（dusk / night / dawn）。截这一张前在编辑态套用该幕观感，截完还原；场景里没有 SnowInnActLook 时报错。

## 2. 亮度实测（Light.exr 的线性亮度，只采室内面）

读法：
- 光斑 = 地板 p99，暗侧 = 地板 p25，天花 = 天花中位。
- p99 对光斑是保守估计：光斑只占地板很小一块面积，p99 不一定落在光斑上，光斑本身更亮。
- ATTIC、EAVES、STORE 的地板 p25 被大件陈设挡成 0，比值没有意义，只看光斑 / 天花那一列。

| 房间 | 光斑 前→后 | 暗侧 前→后 | 天花 前→后 | 光斑/暗侧 前→后 | 光斑/天花 前→后 |
|---|---|---|---|---|---|
| HALL | 1.41→1.40 | 0.245→0.104 | 0.129→0.056 | 5.7→13.5 | 10.9→25.1 |
| LANE | 0.71→0.95 | 0.088→0.044 | 0.031→0.020 | 8.1→21.6 | 22.9→47.6 |
| GUESTC | 0.58→0.70 | 0.211→0.089 | 0.086→0.042 | 2.7→7.9 | 6.7→16.6 |
| GUESTD | 0.58→0.70 | 0.210→0.087 | 0.087→0.042 | 2.8→8.0 | 6.7→16.6 |
| GUESTE | 0.58→0.70 | 0.217→0.093 | 0.089→0.047 | 2.7→7.6 | 6.5→15.0 |
| HIDE | 0.83→1.09 | 0.330→0.148 | 0.132→0.076 | 2.5→7.4 | 6.3→14.4 |
| UP | 0.90→1.07 | 0.195→0.086 | 0.083→0.046 | 4.6→12.4 | 10.8→23.3 |
| UPPER | 0.79→1.23 | 0.134→0.057 | 0.035→0.019 | 5.9→21.6 | 22.5→64.7 |
| BATHG | 0.81→1.14 | 0.164→0.074 | 0.041→0.026 | 4.9→15.4 | 19.7→44.0 |
| BHUT | 1.21→1.42 | 0.313→0.131 | 0.080→0.046 | 3.8→10.8 | 15.1→30.8 |
| BVEST | 1.46→1.51 | 0.619→0.260 | 0.159→0.094 | 2.4→5.8 | 9.2→16.1 |
| CLOSET | 1.01→1.09 | 0.322→0.136 | 0.079→0.046 | 3.1→8.0 | 12.8→23.7 |
| SVC | 1.07→1.07 | 0.203→0.083 | 0.065→0.038 | 5.3→12.8 | 16.4→28.1 |
| SHED | 1.27→1.13 | 0.361→0.151 | 0.113→0.058 | 3.5→7.5 | 11.2→19.5 |
| NOMON | 1.31→1.13 | 0.435→0.180 | 0.124→0.064 | 3.0→6.3 | 10.6→17.7 |
| NOOK | 1.31→1.19 | 0.416→0.178 | 0.047→0.021 | 3.1→6.7 | 27.9→56.7 |
| STOREF | 1.33→1.21 | 0.476→0.206 | 0.124→0.067 | 2.8→5.9 | 10.7→18.0 |
| STOREIN | 0.73→0.89 | 0.097→0.056 | 0.045→0.029 | 7.5→15.8 | 16.2→30.6 |
| STOREK | 1.09→1.35 | 0.347→0.151 | 0.082→0.052 | 3.1→8.9 | 13.3→25.9 |
| STORE | 0.73→0.89 | — | 0.065→0.038 | — | 11.3→23.5 |
| LOFT | 0.39→0.76 | 0.086→0.037 | 0.021→0.012 | 4.6→20.6 | 18.7→63.4 |
| ATTIC | 0.39→0.63 | — | 0.024→0.013 | — | 16.3→48.2 |
| EAVES | 0.99→1.04 | — | 0.000→0.000 | — | — |
| BATH | 1.74→1.55 | 0.213→0.172 | 0.136→0.108 | 8.1→9.0 | 12.8→14.4 |
| BFRONT / BYARD / SIDE（雪院） | 未变 | | | 2.8 / 11.0 / 20.1 | |
| POND / FLIP（C6-04b 选项编译器） | 未变 | | | | |

结论：
- 有高窗的房间，光斑 / 暗侧全部 ≥ 5.8:1，大部分在 8–20:1；光斑 / 天花 ≥ 14:1，都超过 3:1 的目标。
- BATH 只提到 9:1，因为改得比较保守：那里的主光是池上吊灯和 C6-04b 定好的高窗。
- 雪院和 POND / FLIP 不在本次范围内。

## 3. 截图

前后对比图在 `Screenshots/art_shots/c6_l1/`（不入库）：

全量（`full/*_compare.jpg`，三联图 = 前 / 后 / 第 5 章参照 ch5_B_1）。机位文件 `Tools/ArtShots/c6_l1_full.json`：
- 每间房取一个机位，复用 c6_l1 / c6_02 / c6_04 / c6_b1 / c6_b2 / c6_bath_guestc 里的已有机位。
- "前" = main 的旧烘焙。夜 / 晨的"前"也是旧烘焙，但已经套了新的分幕观感，因为截图时着色器和 SnowInnActLook 是新的。

| 图 | 看什么 |
|---|---|
| `hall_dusk` | 高窗是发光玻璃；冰槽端的光池；墙上部和天花暗下去 |
| `hall_night` | 暗、冷；红框、冰、箱子仍清楚 |
| `hall_dawn` | 浅粉冷色，柔和 |
| `lane_dusk` | 冰槽两端的渐变光池；右墙上的窗光斑 |
| `lane_night` | 墙上的光斑变成暗灰蓝，不再是电蓝色；冰面和压板最亮 |
| `guestc_dusk` | 地上的窗形光斑；行灯更显眼 |
| `guestc_night` | 行灯、障子成为主光 |
| `guestd_dusk`、`gueste_dusk`、`hide_dusk` | 同 GUESTC 规则；HIDE 的冰槽和红框不受影响 |
| `up_dusk`、`upper_dusk`、`bathg_dusk`、`bhut_dusk`、`bvest_dusk` | 地上的光斑；BVEST 房间小，光斑落在木地板上，略显零碎 |
| `closet_dusk`、`eaves_dusk`、`loft_dusk` | 光斑和墙上光斑；EAVES 的冰槽光池 |
| `svc_dusk`、`shed_dusk`、`nomon_dusk`、`nook_dusk` | 窄长走廊和小间：一块地光斑加一块墙光斑 |
| `store_dusk`、`storef_dusk`、`storein_dusk`、`storek_dusk` | 有真窗的仓库：真窗原有的光加高窗光斑；STOREK 的冰槽光池 |
| `attic_dusk`、`attic_night` | 阁楼更暗，高窗为主光；夜里更冷 |
| `bath_dusk`、`bath_night`、`bath_dawn` | 浴室填充减半，池水和石台仍清楚 |
| `pond_dusk`、`pond_night` | 未重烘（C6-04b），只看分幕观感：夜里天空和环境光压暗 |
| `side_dusk`、`side_night`、`bfront_dusk`、`byard_dusk` | 雪院，未变；SIDE 夜景看分幕观感 |
| `flip_dusk` | 可旋转房间，灯在壳上，未变 |

两轮试点（三间 + 分幕），lead 已看过：
- `pilot/*_compare.jpg`：第一轮。
- `pilot2/*_compare.jpg`：第二轮，含 `hall_act_night / hall_act_dawn / lane_act_night / guestc_act_night`。
- 试点的机位文件是 `Tools/ArtShots/c6_l1.json`。

## 4. 检查结果

- **碰撞指纹**：`LevelSceneFingerprint.GenerateAndDumpBatch` 前后各跑一次。"前"是把本分支的改动 stash 掉后跑的，即 main 的状态。91 个场景的 `Collision/` 行全部相同。
  Level_C6_SnowInn 只多了一行 `SnowInnActLook`（无碰撞体）。SnowInn 沙盒场景当时有渲染器差异，原因是那时沙盒编译件过期、回落灰盒；随后已全部重编，见下一条。
- **编译件 FRESH**：Level_C6_SnowInn 29 间全部 FRESH。SnowInn 沙盒 7 关的 21 间也已重编，FRESH；沙盒的两个 Exterior 本来就是 FRESH，没有动。
  全量编译时 `compile_level.sh` 顺带生成了 `Level_C6_SnowInn/Exterior`：main 上没有这个目录，它属于 dot 的 C6-E1。我已经删掉，没有提交。
- **art_check --staged**：通过（215 处摆放，254 个文件已暂存）。
- **EditMode**（`SHARDS=1 SOLVER=0 Tools/verify.sh`）：4497 / 4497 通过。
- **PlayMode**（`FILTER='LevelC6|IceLoopBusyPlayTests|SnowInn|Stuck|ZoneCheckpoint' SHARDS=1 SOLVER=0 Tools/verify.sh play-only`）：134 项，132 通过、0 失败、2 跳过。跳过的两项是慢档 `[Exhaustive]`：`IceLoopBusyPlayTests.IceLoop_…`、`LevelC6YardE2PlayTests.WrongRouteE2_…`。
- 没跑求解器（SOLVER=0）：本次没有改关卡 JSON 和求解器。

`SnowInnActLookPlayTests.Look_FollowsTheAct_AndACheckpointContinue` 通过，用时 3.5 s。这么快是因为两次切幕走的是 PuzzleDirector 的切幕重置，测试时钟下淡入淡出很短。lead 要求确认它真的在等，所以加强了断言：
- 每次切幕后断言 `ActSwitchCount` 确实 +1（不是等待超时）、`State == Playing`，并且 `SnowInnActLook.ApplyCount` 增加了。
- 重载前断言 checkpoint 文件存在，且其中的幕是 dawn。
- 重载后断言旧的 SnowInnActLook 已销毁（是新场景），`SwitchCount == 0`（不是开门切幕），并且观感仍是晨。

## 5. 留给 dot / lead

- **dot**：太阳 / 月光的方向、颜色、强度，环境光和雾的常量都没改（`SnowInnLevelStyle.Atmosphere` 原样），只是在运行时按幕乘增益。
  外景用的是同一个 `SHD_SnowInn_Compiled`，所以 Exterior 编译件也会跟着分幕：夜里冷光变成灰蓝、中性光压暗、暖光（障子、灯笼）保留。dot 做外景时可以截 `"act": "night"` 的图看效果。
  外景 hash 不含 `compile_inn_room.py`，本次的改动不会让外景过期。
- **光柱**：没做。烘焙里做不出体积光，贴片光柱在 AgX 下容易发灰。想试的话建议单独开一项。
- `compile_inn_room.py` 里冰槽光池那行注释还写着"hard-edged warm pool (spot)"，实际已经是双层聚光。改注释会让 50 间房再次过期，所以留到下次真改灯时一起改。
- 门膜视图（`MembraneThroughView`）和菜单背景：观感只改全局变量和 RenderSettings，组件禁用时还原。菜单背景场景即使保留了 SnowInnActLook，没有 ActDirector 时 `CurrentActId` 为空，按黄昏处理，等于原样；这一点我没有专门截图验证。
- `Tools/Blender/ch6/inn/props/qa/` 是之前 C6-B2 留下的未跟踪目录，没有提交。
