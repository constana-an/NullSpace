# NULL SPACE 美术圣经 v0.2（Sprint 6A：风格验证）

> 适用范围：`Prototype_01`（风格 `Art_v1`）。其余关卡仍是灰盒，按 `Data/Styles/LevelStyles.json` 逐关切换。
> 依据：GDD v1.0 §5.1 / 5.2 / 附录 C，`VerticalSlice_v0.2_Plan.md` §4，`Playtest_Results_v0.1.md` §2（A1–A8）。
> 状态：S2–S8 已由 AI 验证（见 §8）；**S1（是否与参考板同一方向）和描边 / 暗部参数待你拍板**（§9）。

## 1. 管线一览

| 层 | 文件 | 作用 |
|---|---|---|
| 风格选择 | `Data/Styles/LevelStyles.json` | `Prototype_01` → `Art_v1`，其余缺省 Greybox |
| 风格实现 | `Scripts/Editor/ArtLevelStyle.cs` | 材质、灯光、天空、Volume、标牌、EXIT 台、房间编号牌；注册在 `LevelPresentationBuilder.Create` |
| 零件渲染 | `Scripts/Editor/ArtPartRenderer.cs` | 每个 `BoxSpec` 一个同名 GameObject + MeshRenderer（契约不变，不加碰撞体），网格由模块件拼出 |
| 模块件 | `Tools/Blender/build_kit.py` → `Art/Models/SM_*.fbx`；`Scripts/Editor/ArtKit.cs` | Blender 5.2.3 无界面生成；`ArtKit` 按"切片拉伸"拼装：只拉伸平坦中段，倒角 / 接缝尺寸永远不变 |
| 导入 | `Scripts/Editor/ModuleImportPostprocessor.cs` | 比例 1、不导入材质、不生成光照贴图 UV、烘焙轴向转换、可读 |
| 参数 | `ScriptableObjects/SO_LevelStyle_Art_v1.asset`（`LevelStyleSettings`） | 本文所有数值的唯一来源；改它 + 重新生成即可 |
| 着色器 | `Art/Shaders/SHD_Stylized_Flat`、`SHD_Stylized_Outline`、`SHD_Sky`、`SHD_Glass` | 手写 HLSL，无 Shader Graph |
| 描边 | `Scripts/Rendering/OutlineRendererFeature.cs` + `NullSpaceOutline`（VolumeComponent） | Render Graph；挂在 `PC_Renderer`，只有 Volume 打开时才入队（灰盒关卡零开销、画面不变） |
| 后处理 | `ArtVolume`（场景）+ `Settings/ArtVolume_Profile.asset`（生成物） | Tonemapping 关、Vignette 0.18 Navy、Bloom 0、描边参数 |
| 审计 / 验收 | `ArtMaterialAudit.cs`、`ArtCapture.cs`、`Tools/ArtAudit/*.py` | 材质色板审计、固定机位截图、S2/S3 指标、描边线宽 |

生成物不入库：`MAT_Art_*`、`ArtVolume_Profile.asset`（`.gitignore`），场景照旧由生成器产出。

## 2. 色板用法

基色只有 GDD 5.2 的五色（`NullSpacePalette`）。"色阶" = 两个色板色之间在 sRGB 里的直线混合（着色器里也按 sRGB 混合）；唯一的辅助色 `NavyViolet #2C2546` 只作暗部目标（变体 B，见 §9），不作基色。

| 面 / 物件 | 基色（中间档） | 暗档 | 亮档（只来自太阳 / 窗口光束） | 说明 |
|---|---|---|---|---|
| 墙面板 | Ivory | Ivory → Navy 90 % | Ivory | 暗面接近 Navy，"压得住"（A2 / A8） |
| 顶板 | Ivory → Navy 12 %（暗一级） | → Navy 90 % | 同左 | 天花板通常在暗档 |
| 地砖 | Salmon | Salmon → Navy 72 % | Salmon → Ivory 45 % | 地面暗档稍浅（地面反光） |
| 外立面（隔窗看到的房间外壁） | Peach → Ivory 60 % | → Navy 90 % | → Ivory | 环境能量 0.35，窗外读作暖色（A5） |
| Fixed 门框、窗框、中梃、EXIT 台底座、灯壳、轴线 | Navy | Navy | Navy → Ivory 12 % | Navy 是最深的色，不发灰（Issue #6） |
| Reconfigurable 门框、轴心圆盘 | Signal Red | Red → Navy 30 %（保饱和） | Red → Ivory 20 % | **Signal Red 只用在这两类**（审计强制） |
| 已连接的膜 | Peach → Ivory 40 %（自发光） | — | — | 平涂发光，排除描边 |
| 未连接的膜 | Membrane（Navy → Ivory 45 %） | 正常分档 | | 排除描边 |
| EXIT 台发光面 | Peach → Ivory 55 %（自发光） | — | — | Navy 网格字形 "EXIT" |
| 标牌 / 房间编号牌 | 底板 Navy、字 Ivory（均自发光平涂） | — | — | 单面网格字形（Issue #5） |
| 安全带 | Ivory 涂装 + Navy 线 | 正常分档 | | 旋转被拒时按原逻辑闪 Signal Red |
| 天空 | 天顶 Peach → 地平 Salmon → 地平线下 Navy | | 太阳盘 Ivory | 两层平涂云：Ivory、Salmon → Navy 18 % |

材质审计（`ArtMaterialAudit.AuditBatch`）：每个 `MAT_Art_*` 的所有颜色属性都在某两色板色的连线上（容差 0.012），Signal Red 只出现在 `Frame_SignalRed`、`AxisDisc_SignalRed`。结果见 §8。

## 3. 灯光预设

着色器把"光能"量化成三档：`能量 < 0.22` 暗档，`0.22–0.85` 中间档（材质基色），`> 0.85` 亮档。能量 = 半球环境（朝上 0.12 / 墙 0.05 / 朝下 0）+ **天光补光**（朝向太阳一侧天空的平面整面 +0.5，世界空间）+ 太阳 + 室内灯（灯的总和封顶 1.1，只让灯池中心进入亮档）。环境光**不用天空盒**（`RenderSettings.ambientMode = Flat`，Navy），暗部才压得下去。

| 预设 | 内容 | 数值（`SO_LevelStyle_Art_v1`） |
|---|---|---|
| 太阳 `Sun` | Peach→Ivory 50 % 方向光，软阴影，从东南偏南低角度 | 高度 18°、方位 东→南 72°、强度 5、bias 0.02 / normal 0.05 |
| 窗口光束 `WindowShaft_*` | 每扇朝阳的窗外 1.5 m 一盏带阴影的 Peach 聚光，沿"窗口视角的太阳方向"打进来，窗框和中梃在地面、对墙投出长条阴影（C-6） | 仰角 30°、偏角 35°、强度 14、锥角 110° |
| 室内顶灯 `RoomLight` | 每个封顶房间：顶板下向下的宽聚光，地面和墙脚进中间档，天花板留在暗档 | 强度 20（有朝阳窗的房间 ×0.6）、锥角 110° |
| 旋转房间 | 同一盏顶灯挂在壳上（`Room_B` 的子物体），**实时软阴影**；转完以后光从侧面来，本身就是方向线索 | 强度 22，阴影 Soft |
| 出口天光 `Skylight` | 保留原型的 Peach 聚光 + EXIT 台自发光 | 强度 14、锥角 62° |
| 天光补光 | 世界空间，方向 = 太阳水平方向 + 0.2 上抬；房间转动后按新朝向重新分面 | 0.5 |

为什么 A 房要"窗口光束"而不只用太阳：原型布局里 C 房紧贴 A 的东窗（相距 2 m、同高），0.35 m 深的窗框又会把低角度阳光切成一条缝，真实太阳只能在 A 地面留下很窄的光斑（已记为 Issue #15）。六关的窗户朝向应给阳光留出通道。

## 4. 描边参数（`NullSpaceOutline` Volume）

| 参数 | 值 | 说明 |
|---|---|---|
| 颜色 | Navy | |
| 宽度 | **2.0 px @1080p**（变体 2.5） | 随渲染高度缩放；实测见 §8 S4 |
| 深度阈值 | 0.06 × 眼深 | 只在**近处物体一侧**画线（剪影），线宽 = 采样偏移 |
| 法线阈值 | 55° | 只在**不同零件之间**的折角画线：法线贴图的 alpha 存零件 id，同一零件内部（面板 2 cm 接缝的 35° 倒角）不出线 |
| 远处变细 | 12 m 开始，45 m 达到 45 % 不透明度 / 宽度 | |
| 排除 | Rendering Layer bit 1（膜）；玻璃本身不写深度 / 法线，自然不出线；HUD 在描边之后绘制 | |
| 时机 | BeforeRenderingTransparents | 玻璃在描边之后叠上去，窗后的线被玻璃轻微着色 |

小数宽度：先画满 `floor(w)` 像素，剩下的小数部分作为下一圈的覆盖率（所以 1.5 / 2.0 / 2.5 能区分开）。

## 5. 模块件清单（`Tools/Blender/build_kit.py`）

全部 0.25 m 网格对齐，米制，前方 = +Z（朝房间内）。运行：`/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -P Tools/Blender/build_kit.py`。

| 模块 | 尺寸 | 用途 / 说明 |
|---|---|---|
| `SM_Panel_{2,1,05}x{2,1,05}`（9 件） | 2×2 m 基础板 + 1 m / 0.5 m 补边件 | 1 cm 宽、35° 倒角：两块板之间形成 2 cm 接缝（C-10）。网格以房间中心为原点每 2 m 一格，所以被门窗切开的墙接缝仍然对齐；切剩的格子用最接近的补边件切片拉伸 |
| `SM_DoorFrame_Jamb` / `_Head` | 0.15 × 2.35 × 0.35 m / 2.2 × 0.15 × 0.35 m | 门洞一侧 3.5 cm 内倒角，其余 1 cm；Fixed 与 Red 同一网格、不同材质 |
| `SM_DoorFrame_HeadCap` | 2.5 × 0.07 × 0.40 m | 门楣压顶，盖过两侧门框、前后各凸出 2.5 cm（C-11） |
| `SM_DoorFrame_Sill` | 2.2 × 0.012 × 0.35 m | 门槛条，和门楣同一渲染器（随门框一起闪烁） |
| `SM_HatchRing_Bar` | 0.15 × 2.5 × 0.25 m | 舱口四边环，**与板齐平**（只有门洞一侧倒角），旋转后外包围盒不变 |
| `SM_WindowFrame_Bar` / `_Mullion` | 0.1 × 2 × 0.35 m / 0.06 × 1.6 × 0.08 m | 厚窗框 + 两根竖中梃（窗宽三等分），中梃投影形成长条阴影 |
| `SM_AxisDisc` | Ø1.2 × 0.02 m | 平盘 + 凸起外环 + 轴心 |
| `SM_Lamp` | 1.2 × 0.06 × 1.2 m | Navy 灯壳（子网格 0）+ 内凹发光面（子网格 1） |
| `SM_ExitPlinth` | 2 × 0.05 × 2 m | 凸起 5 cm 的 Navy 基座，顶面倒角，内嵌发光面（子网格 1）；无碰撞（目标仍是触发体） |
| `SM_SignPlate` | 1 × 1 × 0.02 m（拉伸） | 标牌底板 |
| `SM_Glyph_*`（21 件） | 字高 1 | 几何笔画字体 A B C D E I O T X 0–9 - > <，**单面**，自绘（无字体授权问题） |

三角形数（房间内所有网格）：Room_A 1 620、Room_B 3 702、Room_C 1 700，远低于每房间 20k 的上限。

## 6. HUD 主题（`UI/Theme.uss`）

只改颜色与边框，不改布局：方角、Navy 面板 + 1 px Ivory 细框（HUD 版的描边）、Signal Red 只做交互 / 异常强调、淡出改为 Navy、菜单按钮 Ivory 底 Navy 字 → 悬停 Salmon → 按下 Signal Red。通过 `NullSpaceRuntimeTheme.tss` 的一行 `@import` 生效（这是 C 线文件里唯一的改动），选择器带文档根前缀，所以不用改 `HUD.uss`。

## 7. 截图对照表（改动前 / 后）

固定机位（`ArtCapture.Shots`，1920×1080，无 HUD，离屏渲染）：

| # | 机位 | 改动前（灰盒） | 改动后（Art_v1） |
|---|---|---|---|
| 1 | A 出生点，看向 A_01 | ![](img/before_1_A_spawn.jpg) | ![](img/shot_1_A_spawn.jpg) |
| 2 | A 隔窗看 C | ![](img/before_2_A_window_to_C.jpg) | ![](img/shot_2_A_window_to_C.jpg) |
| 3 | B 仰视天花板门 B_02 | ![](img/before_3_B_ceiling_door.jpg) | ![](img/shot_3_B_ceiling_door.jpg) |
| 4 | B 旋转中途（绕 X 45°） | ![](img/before_4_B_mid_rotation.jpg) | ![](img/shot_4_B_mid_rotation.jpg) |
| 5 | C 的 EXIT | ![](img/before_5_C_exit.jpg) | ![](img/shot_5_C_exit.jpg) |

与附录 C 并排的 S1 对照表：`img/compare_S1.jpg`；描边 × 暗部变体：`img/variants_*.jpg`（§9）。

## 8. "风格达标"验证（S2–S8）

所有数字可复现：`ArtCapture.CaptureBatch -captureVariants -captureSequence -captureLineProbe` → `Tools/ArtAudit/art_metrics.py` / `line_width.py`；原始数据 `img/metrics_after.json`、`img/metrics_before.json`。

### S2 明暗跨度（L\*：最暗 10 % ≤ Navy + 10 = 24.8；最亮 10 % ≥ Ivory − 10 = 85.0）

| 机位 | 改动前 p10 / p90 | 改动后 p10 / p90 | 结果 |
|---|---|---|---|
| 1 A 出生点 | 56.4 / 69.5 | 20.9 / 92.1 | PASS |
| 2 A 隔窗看 C | 53.9 / 68.9 | 20.7 / 87.2 | PASS |
| 3 B 天花板门 | 54.7 / 67.8 | 21.7 / 92.5 | PASS |
| 4 B 旋转中途 | 59.2 / 68.4 | 22.1 / 93.9 | PASS |
| 5 C 的 EXIT | 57.5 / 67.5 | 22.1 / 90.4 | PASS |

改动前整张图挤在 L\* 54–70（"一片粉"，A2）；改动后从 Navy 跨到 Ivory。四个变体（§9）也全部通过（暗部 Navy-violet 时 p10 22.3–24.0）。

### S3 色板一致

- 像素：5 张截图 100 % 的像素与色板色阶的 CIEDE2000 ΔE ≤ 10（≥ 90 % 即通过）。说明：这条标准本身很宽，灰盒截图也有 99.8 %，所以真正起约束作用的是下面的材质审计。
- 材质审计 `ArtMaterialAudit.AuditBatch`：**PASS**，18 个材质、0 问题；Signal Red 只出现在 `Frame_SignalRed`、`AxisDisc_SignalRed`。

### S4 轮廓

| 设定宽度 | 实测线宽中位数（5 个机位） | 平均 |
|---|---|---|
| 1.5 px | 1.0–1.5 px | 1.14–1.30 px |
| **2.0 px（默认）** | **2.0 px（全部）** | 1.72–1.96 px |
| 2.5 px | 2.0–2.5 px | 1.93–2.24 px |

测法：描边临时改成纯品红渲染，量垂直于线的连续像素（部分覆盖算 0.5）。默认 2.0 px 落在 1.5–2.5 px 的要求内；1.5 px 的设定实测偏细，所以变体给的是 2.0 / 2.5。
- 共面接缝不出线：面板接缝在同一零件内部，零件 id 相同，不画线（截图里接缝是倒角的暗一级色阶，不是描边）。
- 闪烁：`img/seq_pan.mp4`（A 内平移 + 转头，2 s）、`img/seq_rot.mp4`（B 绕轴转 90°，2 s），60 帧/段。逐帧统计"描边像素数"：平移帧间最大变化 6.4 %，旋转 11.4 %（是几何本身在变化），**没有"出现—消失"式的单帧反转**（阈值 15 %：0 次）。我逐帧看过旋转序列，没看到闪线。**仍建议你看一眼这两段视频**（plan 写的是人工复核）。
- 已知：Navy 描边落在 Navy 暗面上几乎看不见（参考图也是这样），记为 Issue #16。

### S5 可读性

由你 + 至少 1 名没看过项目的人判断。辅助：可交互门框和轴心圆盘是画面里唯一的 Signal Red；出口是 C 里唯一的发光 Peach 平台加 Navy "EXIT" 字；地面始终是 Salmon 色阶（墙和天花板是 Ivory / Navy），旋转中途也能分清哪面是地。

### S6 玩法零回归

| 项 | 结果 |
|---|---|
| EditMode | 95 / 95 通过 |
| PlayMode | 44 / 44 通过（含机器人玩家主解、180° 替代解、陷阱 1–4） |
| 测试断言 | 未改（自 Sprint 5 提交 `98b2edf` 以来 `Assets/_Project/Tests/` 无改动） |
| 构建内 `-autoplay` | 3 / 3 PASS |
| 碰撞 | `LevelSceneFingerprint` 前后对比：四个场景的 `Collision/` 行逐行一致（Prototype_01 60 行、Sandbox_Connect_01 90、Sandbox_Greybox_01 24、Sandbox_Rotation_01 14）；三个灰盒沙盒的指纹**整份**一致；Prototype_01 除外观对象外唯一的差别是相机清屏方式改为天空盒（加了 URP 相机数据以开后处理） |

### S7 性能（M3 Air，构建版本，1920 × 1080 窗口，vSync 关，`-autoplay` 自带帧时间日志）

| 段 | 第 1 次 平均 / 1 % low | 第 2 次 | 第 3 次 |
|---|---|---|---|
| Room_A | 241 / 122 fps | 251 / 122 | 191 / 73 |
| Room_B | 302 / 213 | 289 / 160 | 225 / 111 |
| Room_C | 274 / 200 | 248 / 101 | 192 / 100 |
| 旋转中 | 291 / **50.2** | 268 / **46.9** | 211 / **24.8** |
| 全程 | 271 / 128 | 261 / 106 | 202 / 73 |

平均帧率远超 60 fps（第 3 次偏低是因为另一条线的会话同时在用这台机器）。**"旋转中"的 1 % low 卡在 50 上下**：原因是旋转开始约 0.4 s 时的**一帧** ~50 ms 卡顿；灰盒构建上同样存在（48.7 / 48.8 ms），关掉顶灯阴影也仍在，不是美术引入，已记为 Issue #17 交给玩法 / 音频线查。三个房间各自的 1 % low 都 ≥ 73 fps。

### S8 已知问题

Issue #5（反字标牌）、#6（窗框偏灰）已在 `Documentation/Issues.md` 关闭；新增 #15（窗口光束说明）、#16（暗面描边）、#17（旋转卡顿，既有问题）。

## 9. 需要你拍板（S1）

### 对照表

`img/compare_S1.jpg`：左边是 5 个固定机位，右边是对应的附录 C 参考图（1 ↔ C-6，2 ↔ C-13 / C-1，3 ↔ C-11 / C-10，4 ↔ C-7 / C-1，5 ↔ C-14）。

我自己的判断（供参考，拍板在你）：

- **已接近参考的**：Navy 暗部压住画面、Ivory / Salmon 亮面、按朝向分面的明暗、Navy 门框窗框与 Signal Red 交互件的语义、C 房的"室内冷光 + Peach 出口"（C-14）。
- **还差参考的**：参考里阳光是成片的斜向光柱、暖色更饱和（Peach / Salmon 占画面更多）；现在 A 房的窗口光束偏小，B 房完全靠顶灯和天光补光，整体比参考"冷"一些。描边只在亮面上看得见。顶灯在墙脚留下的椭圆光斑有点"舞台灯"的感觉。
- 这些都是参数或灯光预设能调的（`SO_LevelStyle_Art_v1`），不需要改管线。

### 变体：2 种描边粗细 × 2 种暗部颜色

`img/variants_1_A_spawn.jpg`、`variants_2_A_window_to_C.jpg`、`variants_5_C_exit.jpg`（中间区域放大，便于看线宽）：

| | 暗部 Navy（#20243A） | 暗部 Navy-violet（#2C2546） |
|---|---|---|
| 描边 2.0 px（当前默认） | A | B |
| 描边 2.5 px | C | D |

请选一个（A/B/C/D），以及对照表"达标 / 需要改哪几条"。按计划 §4.3，S1 不通过时 Sprint 内最多再改一轮，之后仍不行就停下来重新定方向。
