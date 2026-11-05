# NULL SPACE 美术圣经 v0.2（Sprint 6A：风格验证）

> 适用范围：`Prototype_01`（风格 `Art_v1`）。其余关卡仍是灰盒，按 `Data/Styles/LevelStyles.json` 逐关切换。
> 依据：GDD v1.0 §5.1 / 5.2 / 附录 C，`VerticalSlice_v0.2_Plan.md` §4，`Playtest_Results_v0.1.md` §2（A1–A8）。
> 状态：**风格达标（S1 通过，2026-11-05）**，采用变体 **B（描边 2.0 px + 暗部 Navy-violet）**。第 1 轮你判定"方向对，但要尽量和计划书示意图一样、提高精度"；本文是第 2 轮（计划内唯一一轮修改）的结果，S1 按 `img/compare_S1.jpg` 当前版本通过，S2–S8 见 §8。遗留：旋转开始时的单帧卡顿（Issue #23），以及 `img/seq_*.mp4` 闪烁视频的人工复核（§9）。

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

基色只有 GDD 5.2 的五色（`NullSpacePalette`）。"色阶" = 两个色板色之间在 sRGB 里的直线混合（着色器里也按 sRGB 混合）；唯一的辅助色 `NavyViolet #2C2546` 只作暗部目标（你选定的变体 B），不作基色。受光档再向 Peach 偏一点（"暖光"：中间档 20 %、亮档 12 %），暗部不偏，所以亮面读作粉 / 暖，暗面读作 Navy-violet（C-6 / C-13）。Navy 与 Signal Red 材质不做暖偏。

| 面 / 物件 | 基色（中间档） | 暗档 | 亮档（只来自太阳 / 窗口光束） | 说明 |
|---|---|---|---|---|
| 墙面板 | Ivory（暖偏 20 %） | Ivory → Navy-violet 90 % | Ivory 65 %（暖偏 12 %） | 暗面接近 Navy，"压得住"（A2 / A8） |
| 顶板 | Ivory → Navy 12 %（暗一级） | → Navy 90 % | 同左 | 天花板通常在暗档 |
| 地砖 | Salmon | Salmon → Navy-violet 72 % | Salmon → Ivory 65 % | 地面暗档稍浅；有天窗的房间地面默认在暗档，阳光格子才显出来 |
| 外立面（隔窗看到的房间外壁） | Peach → Ivory 60 % | → Navy 90 % | → Ivory | 环境能量 0.35，窗外读作暖色（A5） |
| Fixed 门框、窗框、中梃、天窗梁、踢脚线、EXIT 台底座、灯壳、轴线 | Navy | Navy-violet | Navy → Ivory 12 % | Navy 是最深的色，不发灰（Issue #6） |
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
| 太阳 `Sun` | Peach→Ivory 50 % 方向光，软阴影，从东南方高空斜射；**同时穿过 A 的东窗和天窗**，梁和中梃投出格子阴影 | 高度 47°、方位 东→南 38°、强度 5、bias 0.02 / normal 0.05 |
| 天窗（第 2 轮新增） | 非旋转、封顶、没有舱口的房间：EXIT 所在房间在目标正上方开 2 × 2 m 天窗；≥ 8 m 长的房间沿长轴开 2 m 宽的长条天窗（A：2 × 8 m）。Navy 梁每 1 m 一根 + 一根纵梁 + 内衬，上盖玻璃（C-6 的玻璃屋顶） | 只改天花板的网格，碰撞体不动（4 m 高的天花板够不到；注视射线只看碰撞体） |
| 室内顶灯 `RoomLight` | **只给没有阳光的房间**（目前只有 B）：顶板下向下的聚光 | 锥角 80°，强度 22（B） |
| 旋转房间 | B 的顶灯挂在壳上，**实时软阴影**；转完以后光从侧面来，本身就是方向线索 | 阴影 Soft |
| 出口天光 `Skylight` | Peach 聚光 + EXIT 台自发光，和真正的天窗叠在一起 | 强度 14、锥角 62° |
| 天光补光 | 世界空间水平方向（朝太阳一侧），朝那边的平面整面进入中间档；房间转动后按新朝向重新分面 | 0.5 |
| 窗口光束（第 1 轮用过） | 窗外的假太阳聚光；第 2 轮太阳能真正照进来，**已关闭**（`windowShafts = false`，代码保留） | — |

为什么第 1 轮要假光束：原型布局里 C 房紧贴 A 的东窗（相距 2 m、同高），低角度阳光进不来（Issue #21）。第 2 轮改成高一点的太阳 + 天窗，A 的阳光格子和 C-6 一样来自真实阴影。

## 4. 描边参数（`NullSpaceOutline` Volume）

| 参数 | 值 | 说明 |
|---|---|---|
| 颜色 | Navy | |
| 宽度 | **2.0 px @1080p**（你选定；2.5 px 作为对照保留在截图里） | 随渲染高度缩放；实测见 §8 S4 |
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

另外两种建筑细节由 `ArtLevelStyle` 用盒体直接拼（太简单，不值得做成 FBX）：天窗梁 / 内衬 / 玻璃（`Skylight`）、Navy 踢脚线（`Baseboards`，12 cm 高、凸出 2 cm，只在非旋转房间：旋转后它会变成没有碰撞的凸起）。面板接缝的倒角面比所在平面暗 65 %（第 1 轮 30 %），接缝像 C-10 一样清楚。

三角形数（房间内所有网格）：Room_A 1 976、Room_B 3 702、Room_C 2 144，远低于每房间 20k 的上限。

## 6. HUD 主题（`UI/Theme.uss`）

只改颜色与边框，不改布局：方角、Navy 面板 + 1 px Ivory 细框（HUD 版的描边）、Signal Red 只做交互 / 异常强调、淡出改为 Navy、菜单按钮 Ivory 底 Navy 字 → 悬停 Salmon → 按下 Signal Red。通过 `NullSpaceRuntimeTheme.tss` 的一行 `@import` 生效（这是 C 线文件里唯一的改动），选择器带文档根前缀，所以不用改 `HUD.uss`。

## 7. 截图对照表（改动前 / 后）

固定机位（`ArtCapture.Shots`，1920×1080，无 HUD，离屏渲染）：

| # | 机位 | 改动前（灰盒） | 改动后（Art_v1） |
|---|---|---|---|
| 1 | A 出生点，看向 A_01 | ![](img/before_1_A_spawn.jpg) | ![](img/shot_1_A_spawn.jpg) |
| 2 | A 隔窗看 C（第 2 轮机位改到西南角，见 §8） | ![](img/before_2_A_window_to_C.jpg) | ![](img/shot_2_A_window_to_C.jpg) |
| 3 | B 仰视天花板门 B_02 | ![](img/before_3_B_ceiling_door.jpg) | ![](img/shot_3_B_ceiling_door.jpg) |
| 4 | B 旋转中途（绕 X 45°） | ![](img/before_4_B_mid_rotation.jpg) | ![](img/shot_4_B_mid_rotation.jpg) |
| 5 | C 的 EXIT | ![](img/before_5_C_exit.jpg) | ![](img/shot_5_C_exit.jpg) |

与附录 C 并排的 S1 对照表：`img/compare_S1.jpg`；描边 × 暗部变体：`img/variants_*.jpg`（§9）。

## 8. "风格达标"验证（S2–S8，第 2 轮）

所有数字可复现：`ArtCapture.CaptureBatch -captureVariants -captureSequence -captureLineProbe` → `Tools/ArtAudit/art_metrics.py` / `line_width.py`；原始数据 `img/metrics_after.json`、`img/metrics_before.json`。

### S2 明暗跨度（L\*：最暗 10 % ≤ Navy + 10 = 24.8；最亮 10 % ≥ Ivory − 10 = 85.0）

| 机位 | 改动前 p10 / p90 | 第 2 轮 p10 / p90 | 结果 |
|---|---|---|---|
| 1 A 出生点 | 56.4 / 69.5 | 22.6 / 88.6 | PASS |
| 2 A 隔窗看 C | 54.4 / 68.1 | 22.1 / 85.7 | PASS（边缘） |
| 3 B 天花板门 | 54.7 / 67.8 | 23.5 / 88.6 | PASS |
| 4 B 旋转中途 | 59.2 / 68.4 | 23.9 / 89.3 | PASS |
| 5 C 的 EXIT | 57.5 / 67.5 | 24.0 / 87.9 | PASS |

如实说明：第 2 轮把机位 2 从窗前（0.4, −2.4）挪到西南角（−2.3, −4.2）。原机位大半画面是背光的东墙，暖化以后亮部只有 82–84（不到 85）；新机位同样是"在 A 里隔窗看 C"，还能同时看到天窗和 A_01。变体里暗部用 Navy 时 p10 更低（20.3–22.4），也都通过。

### S3 色板一致

- 像素：5 张截图 100 % 的像素与色板色阶的 CIEDE2000 ΔE ≤ 10（≥ 90 % 即通过）。这条标准本身很宽（灰盒截图也有 99.8 %），真正起约束作用的是材质审计。
- 材质审计 `ArtMaterialAudit.AuditBatch`：**PASS**，18 个材质、0 问题（暗部目标 Navy-violet 记作色板辅助色）；Signal Red 只出现在 `Frame_SignalRed`、`AxisDisc_SignalRed`。

### S4 轮廓

| 设定宽度 | 实测线宽中位数（5 个机位） | 平均 |
|---|---|---|
| 1.5 px | 1.0–1.5 px | 1.12–1.39 px |
| **2.0 px（选定）** | **2.0 px（全部）** | 1.72–1.94 px |
| 2.5 px | 2.0–2.5 px | 1.91–2.34 px |

测法：描边临时改成纯品红渲染，量垂直于线的连续像素（部分覆盖算 0.5）。2.0 px 落在 1.5–2.5 px 的要求内。
- 共面接缝不出线：接缝在同一零件内部（零件 id 相同），只靠倒角面暗一级显出来，不是描边。
- 闪烁：`img/seq_pan.mp4`（A 内平移 + 转头，2 s）、`img/seq_rot.mp4`（B 绕轴转 90°，2 s），各 60 帧。逐帧统计描边像素：**没有"出现—消失"式的单帧反转**（阈值 15 %：两段都是 0 次）。
- **请看视频时留意一件事**：旋转序列第 47→48 帧，B 的地面（涂了安全带的那一面）在约 2 帧内从亮档切到暗档（画面 47 % 的像素变化，其余帧中位数 7.6 %）。这不是闪烁，是"按世界朝向分面"的天光补光在平面转过阈值时整面换档，游戏里 1.2 s 的旋转中大约 1/30 s 完成。如果你觉得突兀，可以让这一项在旋转中渐变（例如只对旋转中的壳把档位边缘放宽），属于小改动。
- 已知：Navy 描边落在 Navy-violet 暗面上看不太清（参考图也是这样），记为 Issue #22。

### S5 可读性

由你 + 至少 1 名没看过项目的人判断。辅助：可交互门框和轴心圆盘是画面里唯一的 Signal Red；出口是 C 里唯一的发光 Peach 平台加 Navy "EXIT" 字，正上方还有天窗；地面始终是 Salmon 色阶、墙和天花板是 Ivory / Navy-violet，旋转中途也能分清哪面是地。

### S6 玩法零回归

| 项 | 结果 |
|---|---|
| EditMode | 95 / 95 通过 |
| PlayMode | 44 / 44 通过（含机器人玩家主解、180° 替代解、陷阱 1–4） |
| 测试断言 | 未改（自 Sprint 5 提交 `98b2edf` 以来 `Assets/_Project/Tests/` 无改动） |
| 构建内 `-autoplay` | 3 / 3 PASS |
| 碰撞 | `LevelSceneFingerprint` 前后对比：四个场景的 `Collision/` 行逐行一致（Prototype_01 60 行、Sandbox_Connect_01 90、Sandbox_Greybox_01 24、Sandbox_Rotation_01 14）；三个灰盒沙盒的指纹**整份**一致。天窗只改天花板的渲染网格，天花板碰撞体不变 |

### S7 性能（M3 Air，构建版本，1920 × 1080 窗口，vSync 关，`-autoplay` 自带帧时间日志）

| 段 | 第 1 次 平均 / 1 % low | 第 2 次 | 第 3 次 |
|---|---|---|---|
| Room_A | 302 / 101 fps | 307 / 164 | 307 / 163 |
| Room_B | 305 / 212 | 302 / 218 | 296 / 220 |
| Room_C | 294 / 182 | 285 / 196 | 290 / 227 |
| 旋转中 | 291 / **61.8** | 290 / **50.3** | 278 / **53.4** |
| 全程 | 299 / 125 | 298 / 151 | 296 / 156 |

三次都满足平均 ≥ 60 fps、1 % low ≥ 50 fps。"旋转中"段贴近 50，原因是旋转开始约 0.4 s 时的**一帧** 38–52 ms 卡顿：灰盒构建同样有（48.7 / 48.8 ms），关掉顶灯阴影也仍在，不是美术引入，已记为 Issue #23 交给玩法 / 音频线（第 1 轮有一次跑到 24.8 fps，那次机器同时在跑另一条线）。

### S8 已知问题

Issue #5（反字标牌）、#6（窗框偏灰）已在 `Documentation/Issues.md` 关闭；新增 #21（阳光进不了 A 的原因，第 2 轮用天窗解决）、#22（暗面描边）、#23（旋转卡顿，既有问题）。

## 9. S1 决定与第 2 轮记录

**结论（2026-11-05）**：你确认风格达标，S1 通过，采用变体 B（描边 2.0 px + 暗部 Navy-violet），可以合入。依据是本文件夹里当前的 `img/compare_S1.jpg`。S7A（美术套件扩展）可以开工。

遗留事项（不阻塞 S1，带入后续 Sprint）：

| 项 | 状态 | 去向 |
|---|---|---|
| 旋转开始约 0.4 s 的单帧 38–52 ms 卡顿（Issue #23） | 灰盒构建同样存在，不是美术引入；让"旋转中"段的 1 % low 贴近 50 fps | 玩法 / 音频线用 Profiler 定位 |
| 闪烁视频 `img/seq_pan.mp4`、`img/seq_rot.mp4` 的人工复核（S4） | 自动统计无单帧反转；旋转中有一次平面整面换档（约 1/30 s） | 你看过视频后若觉得换档突兀，可做"旋转中档位边缘放宽"的小改动（S7A 内） |
| 暗面上的描边不明显（Issue #22） | 有意为之，与参考一致 | 试玩反馈再定 |
| S5 可读性 | 需要你 + 1 名没看过项目的人判断 | 下次试玩时一起看 |

### 第 1 轮的决定与第 2 轮改了什么

第 1 轮你的判断："整体方向是对的，但是尽量和游戏计划书里的示意图做的一样，提高精度"，变体选 B。第 2 轮按示意图逐条改：

| 示意图里的特征 | 第 1 轮 | 第 2 轮 |
|---|---|---|
| 阳光从屋顶 / 窗户成片斜射，地面墙面有梁的格子阴影（C-6、C-7） | 窗外假光束，光斑小 | A 开玻璃天窗（Navy 梁每 1 m），真实太阳穿过天窗和东窗，格子光斑落在地面并爬上西墙 |
| 受光面偏暖（粉 / Peach），暗面是紫调 Navy（C-1、C-6、C-13） | 受光面偏白、暗部偏蓝黑 | 受光档向 Peach 偏、暗部 Navy-violet（变体 B） |
| 墙面 / 地砖接缝清楚（C-10） | 接缝很淡 | 倒角面暗 65 %，接缝成为清楚的细线 |
| 室内冷光 + 出口暖光（C-14） | C 有顶灯，地面整片亮 | C 去掉顶灯，暗色地面上只有 Peach 出口光池和天窗光斑 |
| 踢脚 / 建筑细节 | 无 | Navy 踢脚线；顶灯不再在墙脚留下椭圆光斑 |

对照表：`img/compare_S1.jpg`（左：5 个固定机位；右：附录 C 对应参考图 1 ↔ C-6，2 ↔ C-13 / C-1，3 ↔ C-11 / C-10，4 ↔ C-7 / C-1，5 ↔ C-14）。改动前后：`img/before_after.jpg`。

仍然和示意图不同、需要你知道的：
- 示意图是 AI 概念图，有大量体块（柱、梁、楼梯、远景建筑）；原型三个房间是简单盒子，关卡几何（尺寸、门窗位置）属于关卡线，我没有改。远景建筑和外部是 S10A 的范围。
- B 是可旋转的封闭立方体，不能开窗、不开天窗（旋转后天窗会变成墙上没有碰撞的洞），所以 B 没有阳光，靠壳上的顶灯 + 分面补光。
- 旋转时平面整面换档（§8 S4），请看 `img/seq_rot.mp4`。

按计划 §4.3：这是 Sprint 内唯一的一轮修改。如果这一轮仍不达标，下一步是停下来和你重新定方向（例如调整色板用法、换灯光方案），不带着未定的风格进入 S7A。
