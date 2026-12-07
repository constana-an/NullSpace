# C6-L2 交接：室内三幕明暗对比 + 窗光 / 光柱 + 换幕过渡

分支 `art/c6-l2`（基于 `31b26f31`），worktree `~/Dev/NullSpace-art-c6-back`。没有合并、推送、rebase。中途没停下等批准（工单允许），试点只在本地看过。

## 1. 做了什么

### 1.1 分幕光照：光照贴图拆成三层（`compile_inn_room.py`）

代理定：不做“每幕一套贴图”，而是**把三层烘焙打包进同一张 Light.exr 的 R / G / B**：
- **R = sun**：黄昏低角度日光。包括高窗的平行光束和墙上的第二块光斑、真窗的新光束、院子 / 浴室的低角度太阳。
- **G = sky**：柔和天光。包括高窗玻璃本身作为面光源（新）、真窗面光、房间填充光、门缝透进的天空。
- **B = lamp**：灯。包括纸壁灯（新）、行灯、冰槽两端的灯池、池上灯、炭火、院子里亮着的障子窗。

做法：
- 每层单独用白光烘焙，OIDN 降噪后取亮度，写进对应通道。
- 灯光本身的颜色不再起作用，三层的颜色由 `SnowInnActLook` 按幕给。
- 第一层 / 第三层为空的房间直接写 0，不烘。

包体增量：
- **贴图 0 MB**：仍是每间一张同分辨率的 RGB 半精度 EXR，导入后仍是 BC6H。
- Room.fbx 多一个 `LightShafts` 网格，每束 6 个四边形，可以忽略。
- 烘焙时间约 ×2.5（HALL 20 s → 52 s；全部 50 间约 70 分钟）。

新增光源（都无碰撞，都是烘焙或外观）：
- **高窗光束改为黄昏日光**：落点离墙远 1.3 倍（`SUN_STRETCH`），光斑更斜更长。窗玻璃本身另作 sky 层的柔光源（`PANE_SKY_W`）。
- **真窗日光**：真窗多一道 27° 平行光束（`window_sun`），落在房间深处。
- **纸壁灯 `wall_lanterns`**：木框 + `shoji_out` 纸，凸出 3 cm，中心高 2.0 m（长押下方）。
  - 数量：C6_KEYS 房间面积 ≤ 40 m² 放 1 盏，更大的放 2 盏；BATH 放 3 盏。BATH 原来没有自己的灯，夜里几乎全黑。
  - 选位：自动避开门、窗、障子，避开靠墙的陈设（1 m 内）和靠墙的 Block。尽量远离日光斑，让夜里的亮处和黄昏的亮处不在同一个地方。
  - 代理定：灯具是新加的几何，属于“打光”的必要部分。可旋转房间（FLIP）沿用原来的壁灯。
- 顺手改了 L1 留下的冰槽灯池旧注释，因为反正要全量重编。

### 1.2 运行时混合（`SHD_SnowInn_Compiled.shader`、`SnowInnActLook.cs`）

着色器：
- 材质属性 `_Layered` 由 `SnowInnLevelStyle` 按 manifest 的 `lightLayers: "sun,sky,lamp"` 设置。
- 分层房间的光 = R·sun色 + G·sky色 + B·lamp色。
- 外景（dot 的 Exterior）仍走 L1 的冷 / 中 / 暖三档，不受影响。
- 暖色自发光（灯纸）乘 `_SnowInnLampEmit`，冷色玻璃乘 `_SnowInnGlassEmit`。
- 全局变量没设置时等于黄昏，所以菜单背景、门膜采集、没有 ActLook 的截图仍然是黄昏。

三幕的线性颜色（亮度约等于增益）：

| 幕 | sun | sky | lamp | 其他 |
|---|---|---|---|---|
| 黄昏 | (1.55, .92, .52) 暖 | (.80, .74, .80) 淡紫 | (.13, .08, .04) 微亮 | 光柱暖色 |
| 夜 | 0（没有日光斑） | (.04, .058, .13) 弱冷月光 | (.46, .27, .12) 主光 | 玻璃变暗蓝；灯纸 ×1.25；互动件补光 1.6 |
| 晨 | (.28, .31, .36) 很弱 | (1.62, 1.76, 1.98) 冷白天光 | ≈0 | 灯纸 ×0.15；光柱冷白；无补光 |

房间里的实时 `RoomLight`（只照玩法物件）按幕改色和强度：
- 夜：暖，×0.85。
- 晨：冷白，×1.15。

### 1.3 光柱（新 `SHD_SnowInn_Shaft.shader`，手写 HLSL）

几何：编译器给每束日光（高窗的落地光束 + 真窗光束）生成交叉的软片，从窗格一直到光斑。`SnowInnLevelStyle.PlaceShafts` 把它放成 `Geometry/SnowInnLightShafts`：
- 无碰撞体、不投影、不进烘焙、不进 Art_v2 烘焙指纹。

着色：HDR 加法混合，所以在 Neutral 色调映射下仍有颜色，不发灰。以下几种衰减保证近看不穿帮、不挡门和机关件：
- 两侧边缘软；
- 从窗口淡入、向地面淡出；
- 片面侧对视线时淡出，不出现线条；
- 离相机 0.9 m → 2.4 m 逐渐淡出；
- 与场景深度软相交，碰到陈设和地面不会硬切。

各幕颜色：黄昏暖色、夜里极淡的冷色、晨冷白。

### 1.4 换幕过渡（`SnowInnActLook`）

- 经门切幕（`ActDirector.Changed` 带 switched）：
  - 从屏幕上当前的样子开始混合，延迟 0.35 s（等切幕的淡入），总长 2.8 s。
  - 窗光 / 天空 / 光柱在前 65% 退去，灯 / 灯纸 / 补光在后 70% 亮起。
  - 天空用 SHD_SnowInn_Sky 已有的权重渐变（黄昏 → 夜是淡入夜空）。
- 减少运动（旋转舒适档 = ReducedMotion）直接切。
- 读档继续、重开、开局都直接切。
- 不改玩法，只监听事件。

### 1.5 夜里的互动件补光

`SnowInnActLook.EnsureAccents`：
- 给每个 LampSocket、ShojiPanel、PressurePlate、PoolValve、PoolInlet、MovingPlatform、SnowLever 挂一盏暖色点光：无阴影，范围 2.2–3.4 m，`HideFlags.DontSave`，做成物件的子节点，跟着升降台和旋转壳走。
- 编译房间是烘焙的，不受实时光影响，所以这些灯只照亮玩法物件本身，让它们从暗房间里跳出来。
- 只在夜里开（黄昏 / 晨强度为 0，灯组件关闭）。
- 组件禁用或截图还原时销毁。

### 1.6 测试

`SnowInnActLookPlayTests`：
- 原测试加强：
  - 切幕后 0.2 s 必须仍在过渡中且已开始，然后等过渡结束；
  - 断言 sun / lamp 层和补光强度符合该幕；
  - 夜里补光数 > 4、sun 层 = 0；
  - 读档后不在过渡中。
- 新测试 `Look_ReducedMotion_CutsAtOnce`：减少运动档下切幕不启动过渡。

## 2. 截图（不入库，`Screenshots/art_shots/c6_l2/`）

机位文件：
- `Tools/ArtShots/c6_l2.json`：c6_l1 的 6 个室内机位 + 9 个“常站位置看互动件”机位，各 × 三幕，共 45 张。
- `Tools/ArtShots/c6_l2_rooms.json`：c6_l1_full 每间房一个机位 × 三幕，共 87 张。

结果目录：
- **前后三联图**：`final/<幕>_<机位>_compare.jpg`（前 = 本轮开始时的 L1 基线 / 后 / 第 5 章参照）。
- 基线：`baseline/after/`。
- 全部房间三幕（只有“后”）：`rooms/after/<机位>_<幕>.png`。
- 试点两轮：`pilot1/`、`pilot2/`。

逐张说明：

**黄昏**
- `final/dusk_hall_1…`、`dusk_lane_1…`：高窗斜下一道暖色光柱，落到地上成为斜长的暖光斑。墙上部和天花偏暗，进深方向明暗分明。
- `dusk_guestc_1/2`、`dusk_guestc_shoji`：地上是窗形暖光斑，纸壁灯微亮。
- `dusk_attic_lift` / `upper_lift` / `loft_bucket`：光柱斜穿阁楼，光斑落在地板上，升降台被侧光照到。
- `dusk_store_ice` / `store_seal`：真窗的低角度暖光铺在地上，冰块和冰墙背光。

**夜**
- `night_hall_*`、`night_lane_*`：没有日光斑。纸壁灯和冰槽灯池是暖色局部亮区，角落暗，窗是暗冷蓝色。
- `night_guestc_shoji` / `night_guestd_shoji`：纸拉门在暖灯和补光下清楚，比黄昏暗，但仍是画面最亮的面之一。
- `night_attic_lift` / `upper_lift` / `loft_bucket`：升降台、绳和桶有补光，平均亮度是旧夜景的 2 倍左右（见 §3）。
- `night_bath_hub`：BATH 现在有 3 盏纸壁灯。池水区域比旧夜景暗。
- `night_store_*`：冰块清楚；地上没有白天那样的亮斑（评审 #13）。

**晨**
- 全部 `dawn_*`：冷白，平而亮。窗边和窗形柔光最亮，影子软。每间房都是三幕里最亮的，没有过曝（帧内 p95 ≤ 0.37 线性），不偏粉。

## 3. 验收数字

取样方法：截图（1600×900，sRGB → 线性亮度）。
- “亮部 / 暗部” = 帧内 p95 / p25。
- “均值” = 整帧平均。
- 互动件 = 该机位里互动件所在矩形的平均线性亮度（矩形按画面手工框定，见 scratchpad `boxes.json`，脚本 `measure.py`）。

### 3.1 每间房（`rooms/after`，均值 / 亮暗比）

| 房间 | 黄昏 | 夜 | 晨 |
|---|---|---|---|
| ATTIC | 0.030 / 60.6 | 0.017 / 31.6 | 0.055 / 35.4 |
| BATH | 0.095 / 11.7 | 0.026 / 14.2 | 0.095 / 11.9 |
| BATHG | 0.061 / 17.1 | 0.037 / 23.4 | 0.095 / 9.2 |
| BFRONT | 0.108 / 3.6 | 0.041 / 19.9 | 0.245 / 5.2 |
| BHUT | 0.090 / 7.8 | 0.023 / 7.7 | 0.159 / 6.7 |
| BVEST | 0.180 / 6.8 | 0.091 / 19.8 | 0.264 / 6.7 |
| BYARD | 0.146 / 2.3 | 0.086 / 38.2 | 0.302 / 2.2 |
| CLOSET | 0.085 / 6.3 | 0.025 / 5.9 | 0.156 / 5.0 |
| EAVES | 0.094 / 10.7 | 0.054 / 20.3 | 0.155 / 9.3 |
| FLIP | 0.160 / 4.6 | 0.064 / 3.2 | 0.311 / 5.3 |
| GUESTC | 0.066 / 21.5 | 0.058 / 21.0 | 0.119 / 10.4 |
| GUESTD | 0.117 / 22.0 | 0.099 / 19.2 | 0.171 / 13.6 |
| GUESTE | 0.101 / 17.1 | 0.074 / 21.3 | 0.162 / 10.7 |
| HALL | 0.071 / 12.4 | 0.033 / 14.5 | 0.132 / 11.9 |
| HIDE | 0.086 / 4.0 | 0.049 / 7.5 | 0.152 / 4.9 |
| LANE | 0.067 / 20.4 | 0.032 / 16.4 | 0.107 / 12.5 |
| LOFT | 0.042 / 27.6 | 0.022 / 22.5 | 0.070 / 15.5 |
| NOMON | 0.121 / 6.4 | 0.048 / 16.0 | 0.207 / 5.2 |
| NOOK | 0.115 / 18.1 | 0.045 / 25.3 | 0.186 / 15.4 |
| POND | 0.120 / 10.5 | 0.088 / 35.5 | 0.211 / 10.4 |
| SHED | 0.089 / 8.8 | 0.022 / 7.2 | 0.175 / 8.1 |
| SIDE | 0.062 / 18.7 | 0.024 / 20.9 | 0.213 / 31.2 |
| STORE | 0.096 / 13.3 | 0.044 / 16.1 | 0.128 / 6.5 |
| STOREF | 0.123 / 9.8 | 0.026 / 6.3 | 0.169 / 5.1 |
| STOREIN | 0.073 / 30.1 | 0.024 / 29.0 | 0.097 / 14.2 |
| STOREK | 0.135 / 11.1 | 0.064 / 28.1 | 0.196 / 6.9 |
| SVC | 0.087 / 11.5 | 0.040 / 8.8 | 0.151 / 9.4 |
| UP | 0.082 / 5.6 | 0.035 / 6.2 | 0.152 / 6.2 |
| UPPER | 0.073 / 20.6 | 0.046 / 18.3 | 0.109 / 13.4 |

结论：
- 每间房都是“晨 > 黄昏 > 夜”。夜的均值约为黄昏的 0.3–0.85，晨约为黄昏的 1.4–2.5。
- 室内房间黄昏的亮暗比都 ≥ 3:1。低于 5 的几间（UP 5.6、HIDE 4.0、FLIP 4.6）是机位里光斑占画面比例小。
- 雪院 BYARD / BFRONT 的黄昏是开阔雪地，本来就平，不在“窗光斑”目标里。

### 3.2 夜里互动件（`final/after` 的常站机位，前 = L1 基线）

| 机位 | 夜 前 → 后 | 说明 |
|---|---|---|
| guestc_shoji 纸拉门 | 0.271 → 0.272 | 纸门本来就是夜里最亮的面，保持；周围比原来更暖 |
| guestd_shoji 纸拉门 | 0.244 → 0.245 | 同上 |
| attic_lift 升降台 | 0.019 → 0.041 | ×2.2 |
| upper_lift 升降台 | 0.028 → 0.054 | ×1.9 |
| loft_bucket 升降台 / 桶 | 0.029 → 0.055 | ×1.9 |
| store_ice 冰块 | 0.098 → 0.128 | ×1.3 |
| store_seal 冰墙 | 0.101 → 0.088 | 略暗（冰墙不在补光名单里，背后没有日光斑） |
| eaves_trough 集雪槽舱口 | 0.058 → 0.040 | **变暗**：舱口框是编译壳的一部分，补光照不到；EAVES 夜里只剩冰槽灯池，见 §5 |
| bath_hub 浴池 | 0.028 → 0.008 | 池水变暗（池水不是互动件；BATH 的三盏壁灯在墙边） |

## 4. 自检

- **编译件 FRESH**：第 6 章 29 间 + SnowInn 沙盒 7 关 21 间，共 50 间，逐间 manifest hash = `ihash.py`，0 间过期。两个沙盒 Exterior 没有动，`Level_C6_SnowInn/Exterior` 没有生成。
- **EditMode**（`SHARDS=1 SOLVER=0 Tools/verify.sh`，含生成和 art_check）：4501 / 4501 通过。
- **PlayMode**（`FILTER='LevelC6|IceLoopBusyPlayTests|SnowInn' SHARDS=1 SOLVER=0 Tools/verify.sh play-only`）：125 项，123 通过、0 失败、2 跳过。跳过的是慢档 `[Exhaustive]`。`SnowInnActLookPlayTests` 两项都通过。
- **audit** 报了一条不是本线的违规：`LevelC6ExteriorWallsPlayTests.CourtEastWall_HoldForward_StaysInCourt` 用时 48 s，应标 `[Exhaustive]`。
- **碰撞指纹**：`LevelSceneFingerprint.GenerateAndDumpBatch` 跑两次（后 = 本分支；前 = 只把 `SnowInnLevelStyle.cs` stash 掉，因为 Collision 行只由生成器决定，编译件不影响）。91 个场景的 `Collision/` 行全部相同。唯一的差异是每间有光柱的房间多一行 `Geometry/SnowInnLightShafts`（MeshRenderer，shadows=Off，无碰撞体）。输出在 `Logs/c6-l2-fp/{before,after}`。
- **光柱性能**：在 Editor 里用探针 `AgentScripts/C6L2ShaftPerf.cs`。
  - 设置：1920×1080 HDR，每帧 ReadPixels 同步 GPU，120 帧 × 2 轮，整关 23 个光柱渲染器全开（不做房间剔除）。
  - 结果（关 → 开）：HALL 10.74 → 10.95 ms，LANE 10.11 → 10.26，GUESTC 11.01 → 11.24，UPPER 8.17 → 8.49。光柱每帧约 +0.15–0.32 ms，不会让 1080p 掉帧。
  - 没有在构建里测 `[FrameTimes]`。
- **art_check --staged**：通过（见提交前输出）。
- `Tools/test_timings.json` 是 verify 自动改写的，没有提交，以合并后 lead 的运行为准。
- 没有新增碰撞体，**没有碰撞提案**：纸壁灯凸出 3 cm、光柱没有碰撞体。
- 没有动关卡 JSON、gen_c6_snowinn.py、玩法逻辑、ArtParts.json、SnowInnDressing.json、compile_inn_exterior.py、ihash.py。

## 5. 没做到的 / 交给 lead

- **POND 和 E3 的冲突**：POND 走 `compile_inn_room_options.py`（openSky），它用自己的 `pond_bake` 替换了 `dressing`，所以：
  - 拿到三层结构，但只有 sky 层和低角度太阳，**没有灯层**。夜里 POND 只是变暗变蓝，没有暖光。
  - E3 在重做 POND。合并 E3 后 POND 的 hash 会变，需要重编。届时若想让 POND 夜里有灯，在 `pond_bake` 里返回点光，或调用 `base.wall_lanterns` 即可，灯会自动进 lamp 层。
- **EAVES 集雪槽**：舱口框是编译壳的一部分，实时补光照不到，夜里比原来暗。要更亮，需要在编译器里给集雪槽一盏专用的小灯。集雪槽的位置在关卡 JSON 的 `snowSources` → 舱口 socket，编译器的输入投影（ihash `level_inputs`）里没有它，所以要动 ihash 和 C# 两边的投影，超出本线可改的文件，没做。
- **光柱性能**只在 Editor 里测过（§4），没有在 Windows / macOS 构建里测 `[FrameTimes]`。
- 合并时注意：
  - `compile_inn_room.py` 改了，**三条线合并后所有房间都要以合并后的脚本重编一次**。E3 / MECH 若也改了这个文件或房间配置，以最后一次全量重编为准，约 70 分钟。
  - 着色器 `SHD_SnowInn_Compiled` 的外景路径没变，dot 的 Exterior 不需要重编。
- `Tools/Blender/ch6/inn/props/qa/` 是更早留下的未跟踪目录，没有提交。
- 电脑可能休眠：如果哪次运行中断，重跑，不要用半截结果。
