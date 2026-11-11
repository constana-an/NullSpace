# NULL SPACE 美术圣经 v0.2（Sprint 6A：风格验证；S6D：Art_v2"建筑感"）

> 适用范围：`Prototype_01` 与 `Level_01`–`03` 现在用风格 **`Art_v2`**（§10，S6D）；`Art_v1`（§1–§9，S6A 第 2 轮，已通过 S1）原样保留、可复现。沙盒关卡仍是灰盒。按 `Data/Styles/LevelStyles.json` 逐关切换。
> 依据：GDD v1.0 §5.1 / 5.2 / 附录 C，`VerticalSlice_v0.2_Plan.md` §0（S6D）/ §4，`Documentation/Archive/v0.1/Playtest/Playtest_Results_v0.1.md` §2（A1–A8）。
> 状态：Art_v1 **风格达标（S1 通过，2026-11-05）**，变体 **B（描边 2.0 px + 暗部 Navy-violet）**。之后 01–03 试玩反馈"美术仍然太简陋"，S6D 做了第 3 轮 `Art_v2`：建筑浮雕、窗外远景、整体提亮变暖（§10）。**Art_v2 的 S1 待你判断**（对照表 `img/v2/compare_v2.jpg`）；S2–S8 已重新验证（§10.7）。遗留：旋转开始时的单帧卡顿（Issue #23）。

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

## 10. 第 3 轮：Art_v2"建筑感"（S6D，2026-11-05）

### 10.0 为什么有第 3 轮、做成什么

01–03 试玩（当时是灰盒）后的反馈是"美术仍然太简陋"。拿第 2 轮的 `img/compare_S1.jpg` 对照参考图，差距有四条：① 整体太暗（整面背光墙、B 立方体整面都是平的 Navy-violet，读作"深紫 + 白"）；② 地面是暗紫褐色，不是 C-6 / C-7 的浅桃色 + 清楚的阳光格子；③ 窗里没有暖色天空和景深（C-13、C-1）；④ 房间是空盒子，参考图的丰富感来自建筑（壁柱、梁、顶棚格栅、深门窗洞口、一层层重复的框、远处的楼）。

**决定：新建风格 `Art_v2`，不原地改 `Art_v1`**。Art_v1 已经过 S1，保留原样（`SO_LevelStyle_Art_v1` 一个数没动，所有新参数的缺省值等于 Art_v1 的行为），想回看只要把 `LevelStyles.json` 里的 `Art_v2` 改回 `Art_v1` 再生成。两者是同一套代码（`ArtLevelStyle(v2: true)`）+ 各自的参数资产 `SO_LevelStyle_Art_v2`。它们共用生成出来的 `MAT_Art_*` 材质和 `ArtVolume_Profile`，所以一次生成只能用其中一个，`LevelPresentationBuilder` 发现混用会直接报错。`Prototype_01` 和 `Level_01`–`03` 现在都是 `Art_v2`。

| 问题 | Art_v2 的处理 |
|---|---|
| ① 太暗、大面积平 Navy-violet | 暗档不再推到 Navy 的 90 %：墙 62 %、顶 72 %、地 48 %，并且暗档也带一点 Peach（`_WarmShade`：墙 0.18、顶 0.15），背光墙读作暖灰紫（mauve），不是石板蓝；最深的 Navy 改由**建筑构件**（壁柱、梁、檐口、腰线、门窗框、立方体的边框）提供，它们是细长的图形元素而不是整面墙。暗角 0.18 → 0.10。中位亮度 L\* 从 24–42 升到 50–53（参考图 C-6 / C-7 为 52 / 53），L\* < 30 的像素占比平均 43 % → 23 %（C-6 32 %、C-7 43 %） |
| ② 地面暗 | 每个封顶、不旋转、没有舱口的房间都开**整片格栅玻璃顶**（C-6），太阳升到 58°、方位改为东偏南 60°，阳光格子大部分落在地面而不是西墙上；阳光下的地面 = Salmon → Ivory 60 %（再偏 6 % Peach），格栅和梁的影子是清楚的暖紫条 |
| ③ 窗里没有天空和景深 | 关卡外一圈远景（粗野主义楼块、Navy 楼板带、天桥、远处剪影、地面），窗玻璃改成暖色；见 §10.3 和"实话"一节 |
| ④ 空盒子 | 外观层浮雕：壁柱、檐口、腰线、窗台、加厚的门窗套、天花板梁 / 格栅、外立面带（§10.2）；可旋转立方体只做 2 cm 的边框和内框线 |

### 10.1 文件

| 文件 | 内容 |
|---|---|
| `Scripts/Editor/ArtArchitecture.cs`（新） | 浮雕布置：按每面墙的门、窗、标牌算可用区段，再放模块件；可旋转房间走另一条只有平浮雕的路径 |
| `Scripts/Editor/ArtVista.cs`（新） | 远景生成（按关卡 id 定种子，可复现） |
| `Scripts/Editor/ArtLevelStyle.cs` | `Art_v2` 入口、大天窗、暖色玻璃、新材质参数、远景与浮雕的挂接、三角形统计日志 |
| `Scripts/Editor/ArtCapture.cs` | 01–03 的固定机位（`-captureSet levels|all`）、两张远景机位、line probe 按场景分组 |
| `Scripts/Editor/LevelPresentationBuilder.cs` | 注册 `Art_v2`；禁止 Art_v1 / Art_v2 混用 |
| `Scripts/Rendering/LevelStyleSettings.cs` | Art_v2 参数段（缺省值 = Art_v1 行为） |
| `ScriptableObjects/SO_LevelStyle_Art_v2.asset`（新） | 本节所有数值的唯一来源 |
| `Art/Shaders/SHD_Stylized_Flat.shader` | 新属性 `_WarmShade`（暗档的暖偏，缺省 0 = Art_v1 不变） |
| `Tools/Blender/build_kit.py` → `Art/Models/SM_Arch_*.fbx` | 8 个浮雕模块件（§10.2）。其余 FBX 被 Blender 重写了时间戳但几何没变，已 git restore，没有提交 |
| `Tools/ArtAudit/make_sheets_v2.py`（新） | `compare_v2.jpg`、`before_after_v2.jpg`、每张截图的 960 px JPEG |
| `Data/Styles/LevelStyles.json` | 四关切到 `Art_v2` |

### 10.2 建筑浮雕（只在外观层，无碰撞体）

硬规则：凸进房间的东西离墙 / 地 / 顶面**不超过 0.10 m**（玩家胶囊半径 0.35 m，不需要碰撞）；**可旋转房间**每个面都可能变成地面，只做 ≤ 0.03 m 的平浮雕，而且所有面一样；不加任何碰撞体（生成器和 `PresentationContractTests` 都会检查），注视发现 / CONNECT 的射线只看碰撞体，不受影响。

| 构件 | 模块件 | 尺寸（凸出） | 布置规则 |
|---|---|---|---|
| 壁柱 + 柱础 | `SM_Arch_Pilaster`、`SM_Arch_PilasterBase` | 0.36 宽（0.08）；柱础 0.44 × 0.30（0.095） | 墙角两根；然后先放在两个开口之间（窗间柱，C-7），再按 2 m 面板网格从中间往外，间距 ≥ 3.5 m；离门窗套、标牌 ≥ 0.2 m |
| 檐口 | `SM_Arch_Cornice` | 0.30 高，三级 3 / 6 / 9 cm | 每面墙顶部通长，遇标牌断开（带端面） |
| 腰线 | `SM_Arch_Belt` | 0.12 高（0.045） | 顶面 = 房间最低窗台 − 5 cm（没窗的房间在 1.0 m）；在门套处断开、从窗下穿过 |
| 窗台 | `SM_Arch_Sill` | 0.05 厚（0.09），宽同窗套 | 坐在腰线上，C-7 的窗下线脚 |
| 门套 / 窗套 | `SM_Arch_Architrave`（墙面材质） | 门 0.30、窗 0.20 宽（0.06），开口一侧大倒角 | 在原有 Navy 门 / 窗框外再加一圈，洞口读作"深"（C-6、C-11）；门上的房间编号牌相应外移 6 cm 坐在门套上 |
| 天花板梁 / 格栅 | `SM_Arch_Beam` | 0.22 宽（0.10；纵向次梁 0.08） | 横梁沿长轴每 2 m；宽 ≥ 6 m 的房间再加纵梁成格；避开舱口 |
| 玻璃顶 | 盒体（`Skylight`） | 在顶板厚度内 | 房间内缩 1 m（宽于 6 m 的边再多 0.5 m）；主格栅每 2 m（0.16），玻璃条每 1 m（0.06），12 cm 深，不吃掉阳光格子；只改顶板网格，碰撞体不变 |
| 外立面 | 盒体（`Arch_Facade`） | 外侧 0.06 | Navy 女儿墙带、墙脚带、每 4 m 一根外壁柱，避开窗洞；隔窗看到的邻屋外墙不再是平板（C-1） |
| 可旋转立方体 | `SM_Arch_Trim` | 边框 0.34 宽、内框线 0.24 宽（都是 **0.02**） | 六个面的四边都有边框；四个旋转面上各两条与轴平行的内框线、两个轴面上一圈正方形内框，二者连成一圈，转 90° 后完全重合；内框线放在安全带边线和边框的正中，**绝不压在安全带上**（安全带线在拒绝旋转时要闪 Signal Red） |

三角形数（房间内全部网格，生成日志 `[ArtLevelStyle] … triangles`）：

| 关卡 | 房间（Art_v1 → Art_v2） | 远景 |
|---|---|---|
| Prototype_01 | A 1 976 → 3 284，B 3 702 → 4 582，C 2 144 → 3 380 | 3 722 |
| Level_01 | A 5 462，B 5 230 | 3 722 |
| Level_02 | A 2 504，R 4 576，X 3 066 | 3 398 |
| Level_03 | H 3 684，L 2 866，X 3 374，D 2 566 | 3 410 |

全部远低于每房间 20k 的上限。

### 10.3 窗外远景（`ArtVista`）

- 三圈楼块，围绕关卡包围盒、离任何房间至少 28 m：**近圈** 16 栋（10–22 m 见方、14–40 m 高、0–2 级退台、每 5–8 m 一条 Navy 楼板带、女儿墙、偶尔一座天桥），受太阳和天光补光分面（Salmon 基色，阳光面 → Ivory，背光面 → Navy-violet 62 %）；**中圈** 22 栋，暗档只到 36 %（空气透视，对比更低）；**远圈** 30 栋平涂剪影（Salmon → Navy-violet 32 %，自发光）；地面在 y = −14 m（Salmon → Navy-violet 62 %）。
- 不投影（房间里的阳光图案完全不变）、不接收阴影、没有碰撞体、没有 Signal Red、没有任何像门的开口，所以不会被误认成房间或 Socket。远景整体约 3.4–3.7k 三角形、4 个渲染器。
- 透过两层玻璃看邻屋时画面曾经发灰：窗玻璃在 Art_v2 里改成 Peach 底色（α 0.05）+ Peach → Ivory 边缘（α 0.28），隔窗看到的房间保持暖色。

### 10.4 光影与参数（`SO_LevelStyle_Art_v2`，只列与 Art_v1 不同的项）

| 参数 | Art_v1 | Art_v2 | 作用 |
|---|---|---|---|
| `sunElevation` / `sunAzimuthFromEast` | 47° / 38° | **58° / 60°** | 太阳更高、更偏南：玻璃顶的格子落在南北向房间的地面上 |
| `wallShadowAmount` / `ceilingShadowAmount` | 0.90 / 0.90 | **0.62 / 0.72** | 背光墙、天花板不再是整面 Navy-violet |
| `floorShadowAmount` | 0.72 | **0.48** | 地面影子是暖紫（C-6 地面影子 RGB ≈ 120–130 / 85 / 100） |
| `wallWarmShade` / `ceilingWarmShade` | 0 | **0.18 / 0.15** | 暗档也偏 Peach（mauve，不是石板蓝） |
| `wallWarmMid` | 0.20 | 0.20 | （受光墙保持暖 Ivory） |
| `floorHighlightAmount` / `floorWarmHigh` | 0.65 / 0.12 | **0.60 / 0.06** | 阳光格子更亮更干净（L\* ≈ 86–88） |
| `vignette` | 0.18 | **0.10** | 角上的阳光格子不再被压暗（S2 亮端的主要瓶颈） |
| `architecture` / `vista` / `largeSkylights` | false | **true** | §10.2 / §10.3 / 玻璃顶 |
| 描边 | 2.0 px | **2.0 px（不变）** | 变体 B 保持 |

只剩旋转房间有室内顶灯（玻璃顶房间的主光是太阳）。暗部目标仍是 Navy-violet（变体 B）。

### 10.5 截图与对照表

固定机位 `ArtCapture.Shots`（原型 5 张，机位与 §7 相同）+ `ArtCapture.LevelShots`（01：3 张，02：4 张，03：3 张，外加两张远景机位 `L03_4_L_window_vista`、`P6_A_skylight_vista`），1920 × 1080，无 HUD：

```
-executeMethod NullSpace.EditorTools.ArtCapture.CaptureBatch -captureOut Screenshots/v2_final -captureSet all -captureLineProbe -captureSequence
python3 Tools/ArtAudit/make_sheets_v2.py --shots Screenshots/v2_final --before Screenshots/v1_before --refs Documentation/ArtBible/img/refs --out Documentation/ArtBible/img/v2
```

- **与参考图对照（S1 用）**：`img/v2/compare_v2.jpg`（17 个机位，每个旁边是对应的附录 C 参考图）
- **改动前（Art_v1）/ 改动后（Art_v2）**：`img/v2/before_after_v2.jpg`（同机位；Art_v1 截图是把 `LevelStyles.json` 临时切回 Art_v1 生成的）
- 单张：`img/v2/v2_<机位>.jpg`；闪烁复核视频：`img/v2/seq_v2_pan.mp4`、`img/v2/seq_v2_rot.mp4`；指标原始数据：`img/v2/metrics_v2.json`、`img/v2/metrics_v1_before.json`

### 10.6 实话：和参考图还差什么

- **窗外景深受关卡布局限制**。四个关卡里**每一扇窗都正对另一个房间**（01 的两条走廊之间只有 0.5 m，03 的 H / L / D 之间 0.5 m，原型 A 的东窗对着 2 m 外的 C）。远景只能从玻璃顶、从窗户斜着看出去（`L03_4`：从 L 的北窗越过 X 的墙角）才看得到，正对窗户时看到的是邻屋的暖色外墙和室内。真正的 C-13"窗外一条街"需要关卡线给窗户留出朝外的视线（Issue #26）。
- **可旋转立方体仍然最朴素**：只能做 2 cm 的平浮雕，没有窗、没有天窗，大面依旧是平的（但现在是暖灰紫，不再是 Navy）。更多细节要等带碰撞的结构件或不同的房间设计。
- **体块感**：参考图里的柱子、楼梯、平台、箱子是真有体积、投大影子的东西；我们的浮雕最多凸出 10 cm，影子小。带碰撞的构件属于关卡线（S7B `fixtures`）。
- 远景是程序生成的盒子组合，远看可信，近看（天窗里）比较简单；如果要 C-1 那样的近景建筑，需要专门的模块件（S10A 外部场景）。
- 地面在没有阳光的地方仍是暖紫（这是 C-6 的做法：亮面浅桃、影子暖紫）；如果你希望地面整体更浅，可以把 `floorShadowAmount` 再降到 0.35 左右（S2 暗端仍有余量）。

### 10.7 "风格达标"验证（S2–S8，Art_v2，2026-11-05）

#### S2 明暗跨度（最暗 10 % ≤ 24.8，最亮 10 % ≥ 85.0；中位数是附加信息）

| 机位 | Art_v1 p10 / 中位 / p90 | Art_v2 p10 / 中位 / p90 | S2 | S3 像素 |
|---|---|---|---|---|
| 1_A_spawn | 22.6 / 33.4 / 88.6 | 16.2 / 52.4 / 89.4 | PASS | 100.0 % |
| 2_A_window_to_C | 22.1 / 25.4 / 85.7 | 16.3 / 50.9 / 85.9 | PASS | 100.0 % |
| 3_B_ceiling_door | 23.5 / 25.3 / 88.6 | 20.6 / 52.4 / 89.6 | PASS | 100.0 % |
| 4_B_mid_rotation | 23.9 / 85.2 / 89.3 | 16.3 / 88.2 / 90.2 | PASS | 100.0 % |
| 5_C_exit | 24.0 / 35.6 / 87.9 | 16.9 / 52.8 / 89.3 | PASS | 100.0 % |
| L01_1_A_spawn | 22.9 / 39.2 / 88.3 | 14.3 / 50.0 / 89.6 | PASS | 100.0 % |
| L01_2_A_window_to_B | 22.4 / 33.0 / 87.2 | 16.4 / 52.4 / 89.0 | PASS | 100.0 % |
| L01_3_B_exit | 22.7 / 25.9 / 88.2 | 15.7 / 50.3 / 87.4 | PASS | 100.0 % |
| L02_1_A_spawn | 22.9 / 33.4 / 88.6 | 16.2 / 52.5 / 89.6 | PASS | 100.0 % |
| L02_2_R_ceiling_door | 23.5 / 25.3 / 88.2 | 24.3 / 52.7 / 89.2 | PASS | 100.0 % |
| L02_3_R_mid_rotation | 23.6 / 85.0 / 89.0 | 16.3 / 88.2 / 89.7 | PASS | 100.0 % |
| L02_4_X_exit | 23.5 / 34.3 / 87.8 | 16.4 / 50.7 / 89.0 | PASS | 100.0 % |
| L03_1_H_window_to_L | 22.6 / 25.3 / 85.8 | 16.3 / 50.3 / 85.5 | PASS | 100.0 % |
| L03_2_L_window_to_X | 19.0 / 51.1 / 89.4 | 15.7 / 49.8 / 90.0 | PASS | 100.0 % |
| L03_3_X_exit | 23.5 / 33.4 / 86.0 | 16.6 / 52.4 / 88.6 | PASS | 100.0 % |
| L03_4_L_window_vista | 19.0 / 41.6 / 89.1 | 16.3 / 52.0 / 88.9 | PASS | 100.0 % |
| P6_A_skylight_vista | 22.1 / 24.3 / 85.4 | 16.2 / 50.4 / 88.2 | PASS | 100.0 % |

全部 17 个机位通过（Art_v1 在同一组机位上也全部通过；`L02_2` 的暗端 24.3 是最贴边的一张：立方体里最深的颜色只剩边框和门框）。明暗跨度保持 Navy → Ivory，但画面的"重心"整体上移：中位 L\* 24–42 → 50–53。附带对照（同一脚本，参考图原尺寸）：

| | 中位 L\* | L\* < 30 占比 | L\* > 70 占比 | p90 |
|---|---|---|---|---|
| Art_v1，17 个机位平均 | 38.6 | 43.3 % | 37.2 % | |
| **Art_v2，17 个机位平均** | **55.8** | **23.2 %** | 34.6 % | |
| C-6 / C-7 / C-13 / C-1 | 51.7 / 53.4 / 35.9 / 40.5 | 31.8 / 42.5 / 29.4 / 32.3 % | 30.1 / 26.0 / 22.6 / 34.7 % | 84.5 / 72.6 / 81.4 / 80.3 |

说明：S2 的亮端标准（≥ Ivory − 10 = 85）比参考图本身还严（C-6 为 84.5，C-7 为 72.6）。正对背光窗墙的机位（`2_A_window_to_C` 85.9、`L03_1` 85.5）只是刚过线；第 3 轮里把暗角从 0.18 降到 0.10、阳光地面提到 L\* ≈ 87，就是为了不让亮端被压到线下。

#### S3 色板一致

- 像素：17 张截图 **100 %** 的像素在色板色阶 ΔE ≤ 10 内（≥ 90 % 通过）。
- 材质审计 `ArtMaterialAudit.AuditBatch`：**PASS**，23 个材质（新增 5 个远景材质）、0 问题；远景基色用纯 Salmon，所以派生的暗 / 亮档都在色阶上；Signal Red 仍只在 `Frame_SignalRed`、`AxisDisc_SignalRed`。`_WarmShade` 是着色器里的混合，不是新颜色。

#### S4 轮廓

- 线宽（line probe：描边临时画成品红）：设定 2.0 px 时 **17 个机位的中位数全部 2.00 px**（平均 1.54–2.03 px，旋转房间偏低是因为大部分线落在近处的大面上）；对照 1.5 px → 1.50、2.5 px → 2.50（机位 1）。
- 共面接缝不出线（零件 id 规则不变）；新浮雕都是独立渲染器，所以壁柱、檐口、梁、门窗套的外轮廓都有 Navy 描边。
- 闪烁：`img/v2/seq_v2_pan.mp4`（A 内平移 + 转头）、`img/v2/seq_v2_rot.mp4`（B 转 90°），各 60 帧，**单帧反转 0 次**（阈值 15 %）。平移逐帧变化中位 13 %、最大 17 %；旋转中位 11 %，最大一次 37 %（第 51→52 帧）：仍是 §8 S4 说过的"按世界朝向分面"的天光补光在平面转过阈值时整面换档，Art_v2 里因为暗档更浅，换档幅度比 Art_v1（47 %）小。

#### S5 可读性

由你 + 至少 1 名没看过项目的人判断。辅助：Signal Red 仍只在可交互门框和轴心圆盘上；新加的 Navy 构件全是直线、没有红色；EXIT 仍是房间里唯一的发光 Peach 平台；地面始终是 Salmon 色阶，墙和天花板是 Ivory 色阶，旋转中途也能分清哪面是地。新风险：门套在墙面材质上是浅色凸起，门框本身颜色没变，但请留意 Fixed（Navy）门是否因为周围多了 Navy 壁柱而不那么显眼。

#### S6 玩法零回归

| 项 | 结果 |
|---|---|
| EditMode | **108 / 108** 通过 |
| PlayMode | **58 / 58** 通过 |
| 测试断言 | 未改（相对 `09526f6`，`Assets/_Project/Tests/`、关卡 JSON、玩法代码都无改动） |
| 构建 | macOS 构建成功，**0 errors** |
| 构建内 `-autoplay`（1280 × 720） | `[Autoplay] PASS all 4 level run(s)`（01、02、03、Prototype_01），Player.log 里 error / exception **0 行** |
| 碰撞 | `LevelSceneFingerprint` 前后对比：8 个场景的 `Collision/` + `DoorSockets/` 行**逐行一致**（Prototype_01 64 行、Level_01 97、Level_02 48、Level_03 100、Sandbox_Connect_01 100、Sandbox_Greybox_01 26、Sandbox_Rotation_01 15）；三个灰盒沙盒和 MainMenu 的指纹整份一致 |

#### S7 性能（M3 Air，构建版本，1920 × 1080 窗口，`-autoplay -novsync -level <关卡>`）

| 关卡 | 各房间 平均 / 1 % low（fps） | 旋转中 | 全程 |
|---|---|---|---|
| Prototype_01（第 1 / 4 次） | A 293 / 191，B 282 / 226，C 270 / 216 · A 294 / 155，B 295 / 206，C 292 / 189 | 273 / **49.8** · 277 / **43.5** | 281 / 161 · 292 / 139 |
| Level_01 | A 282 / 222，B 272 / 242 | — | 277 / 228 |
| Level_02（第 1 / 2 次） | A 302 / 192，R 274 / 185，X 292 / 221 | 261 / 58.4 · 229 / **49.0** | 282 / 147 |
| Level_03 | H 280 / 97，L 273 / 176，X 272 / 192 | — | 275 / 145 |

所有房间、所有关卡平均 ≥ 60 fps、1 % low ≥ 50 fps（最低 97）。Prototype_01 另有第 2、3 次运行：机器已连续跑了几个小时批处理、明显降频（全程平均只有 230 fps），房间段仍是 224–235 / 152–187，"旋转中" 1 % low 33.5 / 31.0。**"旋转中"段的 1 % low 在 43–58 之间，没有稳定过 50**，原因是 Issue #23 那一帧（旋转开始约 0.4 s）：这次测到 36–60 ms。为了确认不是 Art_v2 引入的，同一台机器、同一时间把关卡切回 **Art_v1 重新构建**测了两次：尖峰 60.1 / 64.5 ms、"旋转中" 1 % low 43.5 / 40.4 fps，和 Art_v2 一样（S6A 时 Art_v1 是 38–54 ms），所以这一帧和外观层无关，Issue #23 仍交给玩法 / 音频线。另外：1280 × 720 的全流程 `-autoplay` 有一次在 Prototype_01 打开 CONNECT（432 ms）和 Reset Puzzle（563 ms）时各卡了一帧，同样的流程上一次运行最大只有 59 ms，按单次偶发记在 Issue #27。

#### S8 已知问题

#5、#6 保持关闭；新增 #26（窗户全部正对邻屋，远景主要从天窗和斜视角看到）、#27（UI 事件的偶发长帧）；#23 更新了 Art_v1 / Art_v2 的 A/B 数据。

### 10.8 你要判断的（S1）

请看 `img/v2/compare_v2.jpg`（与参考图）和 `img/v2/before_after_v2.jpg`（与 Art_v1）。我自己的判断：原型 A、01 的走廊、02 / 03 的出口房间已经和 C-6 / C-7 是同一类画面（玻璃顶格栅、Navy 柱梁、地面阳光格子、暖色为主）；最弱的是 8 m 立方体（规则只允许平浮雕）和"窗外一条街"式的远景（关卡布局里窗户都对着邻屋）。如果方向对，下一步可以：把 `floorShadowAmount` 再降（地面更浅）、给立方体加更多平面图形（例如 Signal Red 以外的 Navy 编号 / 箭头涂装）、和关卡线商量给某几扇窗留出朝外的视线。

## 11. S7A parts：S7B–S10B 新部件的 Art_v2 外观（2026-11-06）

> 契约：`Documentation/Architecture/S7_Art_I18n_Design.md` §S7A。只动外观层：**不加碰撞体、不改任何玩法几何**（`LevelPresentationBuilder.Decorate` 的碰撞签名检查 + `LevelSceneFingerprint` 证明，见 §11.5）。相位表现（`MovableBodyVisuals`）与递归膜（`SHD_RecursiveShaft`）保持原实现，未调色。

### 11.1 文件

| 文件 | 内容 |
|---|---|
| `Scripts/Editor/ArtObjects.cs`（新） | 各部件的网格配方（箱子、Block、托盘框、压力板、门房、小路砖）、托盘框重建、外部立面、旋转门框修正；`ArtPowerLook`：供电灯 / 指示牌 / 电缆 |
| `Scripts/Editor/ArtPartRenderer.cs` | `Fixture` / `PlateSurface` / `Gatehouse` / `PathTile` 改用上面的配方；唯一的占位（托盘框，需要托盘朝向）网格名带 `_Fallback`，由 Decorate 替换并受审计 |
| `Scripts/Editor/ArtLevelStyle.cs` | 新材质；箱子网格；`DecorateTrays` / `FixRotatedDoorFrames` / `BuildFacade` 挂接；实现 `IPowerIndicatorStyle` |
| `Scripts/Editor/LevelPresentationBuilder.cs` | `PowerIndicatorDecor` 拆出 `IPowerIndicatorLook`：位置、命名、`PowerIndicator` 接线不变，风格只提供外观；没有外观时（灰盒）输出逐字节不变 |
| `Art/Shaders/SHD_MembraneOffline.shader`（新） | 离线膜：手写 HLSL，Unlit，物体空间斜纹 + 边框；DepthOnly / DepthNormals 与 `SHD_RecursiveShaft` 相同 |
| `Scripts/Editor/ArtMaterialAudit.cs` | 允许 `PowerCable_SignalRed` 用 Signal Red；审计 `_StripeColor`；新增 `AuditScenes`：扫描所有 Art 风格关卡场景的灰盒回退 |

### 11.2 部件表

截图：`Screenshots/S7A/*.png`（Editor `capture game_view`，1280 × 720，Play 模式下的独立机位，HUD 隐藏），文档内副本 `img/s7a/*.jpg`。

| 部件 | 外观（Art_v2） | 材质（子网格顺序） | 尺寸规则 | 截图 |
|---|---|---|---|---|
| 可推箱子 `Objects/<id>`（SYS-10） | Peach 箱体内凹 1.5 cm，Navy 棱框 11 cm + 腰带一圈；箱子转动时腰带指示朝向 | `Frame_Navy`, `Crate_Peach` | 不超出碰撞盒；闪红 / 相位仍由 `MovableBodyVisuals` 通过 `_BaseColor` 统一着色 | `S7A_01_box` |
| Block 固定装置（Ridge / Ledge） | 墙面灰泥体 + Navy 棱边（宽 = 最短边 / 5，6–12 cm，凸出 1 cm） | `Wall_Ivory`, `Frame_Navy` | 1 cm 浮雕，旋转房间也安全 | `S7A_01_box`（R 的 Ridge）、`S7A_07_block_ledge`（P 的 Ledge） |
| 托盘框 `Fixture_<id>_Top/Bottom/Left/Right` | 浅色框（门框模块件，大倒角朝板），前沿外缘只有 3.5 cm Navy 细边——**刻意不用整圈 Navy**，否则 2 m 方框会被读成 Fixed 门框 | `Ceiling_Ivory`, `Frame_Navy` | 与碰撞盒一致 | `S7A_03_tray_plate_closeup`、`S7A_08` |
| 压力板面 `<plateId>_Surface` | Peach 板 + Navy 1.04 m 方框（= 1 m 箱子的落点）+ 中心小方块："箱子放这里" | `Plate_Peach`（50 % 平涂，背光也保持 Peach）, `Frame_Navy` | 从托盘底面向房间凸出 1.9 cm：可旋转房间的安全带涂装 + 线（≤ 1.4 cm）铺满了托盘底，求解器不在托盘处裁剪安全带 | `S7A_03`、`S7A_08` |
| 供电灯 `PowerLamp_<socketId>` | 门框顶条室内面上的 Navy 灯座（0.52 × 0.10）+ 灯片（0.44 × 0.065）；墙门在顶条下半（上半是门楣压顶） | 灯座 `Frame_Navy`；灯片 `PowerLamp_On`（Peach 自发光）/ `PowerLamp_Off`（Navy→Ivory 35 % 自发光，"死玻璃"） | 灯片仍是物体本身的单材质渲染器，`PowerIndicator.SetLit` 照常换材质 | `S7A_04`、`S7A_10` |
| 指示牌 `PowerSign_<plateId>` | 房间编号牌的语言：Navy 牌（`SM_SignPlate`，单面）+ 门形图标（**被供电门的框色**：Fixed = Ivory、Reconfigurable = Signal Red）+ 同款灯片；子物体名 `Board`、`Glyph_JambL/JambR/Head`、`Lamp` 保持 S10B 契约 | `Sign_Navy`；`Sign_Letters` 或 `Frame_SignalRed`；灯片同上 | 牌背贴在托盘所在面上 | `S7A_02`、`S7A_05_power_lit_state`（强制全亮）、`S7A_08` |
| 供电电缆 `PowerCable_<plateId>`（新） | Signal Red 6 cm 细条，贴面直角走线：同房间时从托盘框沿墙 / 天花板走到被供电门框顶条中点（最后 0.2 m 垂直插入顶条，正好在灯后）；跨房间时（06：Z 的板 → O_01）画到托盘旁的指示牌下 | `PowerCable_SignalRed` | 厚 4 mm；离面 3 mm，可旋转房间 16 mm（压在安全带线之上，仍 ≤ 2 cm）；候选路线按长度排序，避开门窗洞（+ 框 + 0.3 m，墙门上方 1 m 给编号牌）、其他托盘、指示牌、旋转房间的顶灯和轴心圆盘；找不到路线时退回到指示牌并打警告 | `S7A_02`、`S7A_04`、`S7A_08` |
| 离线膜（`RoomGraphManager.MembraneOffline`） | 深 Navy + Navy→Ivory 16 % 斜纹（周期 0.32 m，静止：断电的门不动）+ 密封膜灰色（Navy→Ivory 45 %）6 cm 边框；物体空间，随壳转动不游移 | `Membrane_Offline`（`SHD_MembraneOffline`） | 仍在描边排除层 | `S7A_04`（舱口）、`S7A_06_offline_membrane_wall`（墙门） |
| 外部立面（外部房间的 `Floor`） | 面板改用外墙灰泥；平面浮雕（≤ 1.4 cm）：Navy 外框 0.4 m（女儿墙 / 墙角）、每 4 m 一条 Navy 楼层线、每层每 3 m 一扇涂装窗（Navy 框 + 两根中梃 + 暮色玻璃 Navy→Peach 45 %），避开小路和门 / 门房 | `Exterior_Peach`；`Facade`：`Exterior_Peach`, `Frame_Navy`, `Facade_Window` | 无碰撞体，玩家直接走在上面 | `S7A_09_facade_path`、`S7A_11_exterior_wide` |
| 门房 `Gatehouse_<socketId>` | 外墙灰泥方块 + 12 条 Navy 棱（14 cm 宽、凸出 3 cm），读作贴在立面上的门廊 | `Exterior_Peach`, `Frame_Navy` | 不需朝向信息；门框嵌入的那一面边距 0.35 m，棱不碰门框 | `S7A_10_gatehouse_door_lamp`、`S7A_11` |
| 小路 `Path_*_NN` | Peach 自发光砖嵌在 8 cm Navy 边框里，厚度同玩法砖（2 cm） | `Path_Glow`（纯 Peach，区别于 EXIT 的 Peach→Ivory 55 %）, `Frame_Navy` | | `S7A_09`、`S7A_10`、`S7A_11` |

**顺带修正（同属外观层）**：`ArtPartRenderer.Frame` 的门框配方假定门的 up = 世界 +Y。SYS-24 侧躺的墙门（06 `O_01` up = East、05 `P_02` up = North）因此把门楣压顶甩到顶条外 1.25 m、门槛条落到房间地面高度（第一版截图里 O_01 旁边那根悬空的红条）。`ArtObjects.FixRotatedDoorFrames` 按 Socket 自己的轴重建这三根框条；直立的门不经过它，01–03 / Prototype 输出不变。截图 `S7A_10`、`S7A_12_rotated_wall_door_P02`。

### 11.3 色板与 Signal Red

全部新材质都在色板色阶上（`ArtMaterialAudit` 报告）：`Crate_Peach` = Peach→Ivory 25 %；`Plate_Peach`、`Path_Glow`、`PowerLamp_On` = Peach；`PowerLamp_Off` = Navy→Ivory 35 %；`Facade_Window` = Navy→Peach 45 %；`Membrane_Offline` = Navy / Navy→Ivory 16 % / Navy→Ivory 45 %；`PowerCable_SignalRed` = Signal Red。

Signal Red 的用途从"可重组门框、轴心圆盘"扩到**供电电路**：电缆（新角色 `PowerCable_SignalRed`，审计白名单）和指向 Reconfigurable 门的指示牌门形（复用 `Frame_SignalRed`）。理由：契约要求电缆是 Signal Red；电缆的终点就是可交互的红框门（或它的指示牌），读作"这块板驱动那扇门"。Fixed 门（04 的 R_02）的指示牌门形用 Ivory，所以红色仍只出现在可交互 / 异常的东西上。

### 11.4 审计（`ArtMaterialAudit.AuditBatch`）

新增 `AuditScenes`：对 `LevelStyles.json` 里所有 Art 风格关卡的生成场景，检查每个渲染器只用 `MAT_Art_*`（例外：`MAT_Preview_Line`）、不用内置图元网格（Cube / Sphere / …）、没有 `_Fallback` 占位网格、没有 TextMesh；`RoomGraphManager` 的四种膜材质和每个 `PowerIndicator` 的亮 / 灭材质都是 `MAT_Art_*`。

| 代码 | 结果 |
|---|---|
| S7A 之前的美术代码（HEAD `10095ea`）+ 新审计 | **FAIL**：34 处灰盒回退（04 与 06 各 17：灯 / 牌是内置 Cube + `MAT_Greybox_*`，`PowerIndicator` 的亮灭材质是灰盒的，箱子是内置 Cube） |
| S7A 之后 | **PASS**：32 个材质 0 问题；7 个 Art 场景（Prototype、01–06）0 处灰盒回退 |

说明：旧代码里托盘 / 压力板 / 门房 / 小路是"墙面材质的普通方块"，按材质查不出来；现在 `ArtPartRenderer` 对每种部件都有明确外观，未知部件类型直接抛异常，唯一的占位网格带 `_Fallback` 标记并被审计。

### 11.5 生成结果对比（`LevelSceneFingerprint`，HEAD 隔离副本 vs HEAD + S7A）

| 场景 | 变化行数 | `Collision/` / Socket 行 |
|---|---|---|
| Level_01 / 02 / 03、Prototype_01、MainMenu、全部 5 个 Sandbox（含灰盒的 `Sandbox_Objects_01`，证明灰盒供电灯路径不变） | **0（逐字节一致）** | 0 |
| Level_04_Gravity | 28：箱子网格 + 材质；Ridge、托盘四框、板面材质；灯（+ `Housing` 子物体）、牌的子物体网格 / 材质；新增 `PowerCable_Plate_R_01` | 0（`Objects/Box_01` 行里的 BoxCollider 字段不变） |
| Level_05_Recursion | 2：Ledge 材质（P_02 门框只换网格，指纹按名字记录） | 0 |
| Level_06_Outside | 55：箱子、Z 的托盘 / 板 / 牌 / 灯、`PowerCable_Plate_Z_01`、门房、13 块小路砖、立面材质 + 新 `Facade` | 0 |

### 11.6 已知限制

- 立面是一块面板（S10B 的外部单元），从背面看是平的外墙；真正的楼体 / 近景建筑属于 S10A。
- 可旋转房间的安全带涂装不在托盘处裁剪（求解器行为），压力板因此抬高 1.9 cm 盖在上面；托盘框内侧能看到安全带被框截断。
- 电缆走线是两面以内的直角路线；托盘和门在相对两面时退回到"画到指示牌"（会打警告，现有关卡没有这种情况）。
- 门房没有朝向信息，12 条棱一视同仁；屋顶 / 檐口要等 S10A 的建筑件。

### 11.7 截图

| | |
|---|---|
| ![](img/s7a/S7A_01_box.jpg) 箱子 + Ridge（04 R） | ![](img/s7a/S7A_02_tray_plate_sign_cable.jpg) 托盘、指示牌、电缆走到 R_02（04 R） |
| ![](img/s7a/S7A_03_tray_plate_closeup.jpg) 托盘框 + 压力板 | ![](img/s7a/S7A_04_power_lamp_offline_membrane.jpg) 舱口供电灯（灭）+ 离线膜 + 电缆终点 |
| ![](img/s7a/S7A_05_power_lit_state.jpg) 亮灯状态（探针强制 `SetLit(true)`） | ![](img/s7a/S7A_06_offline_membrane_wall.jpg) 墙门离线膜（04 X_01） |
| ![](img/s7a/S7A_07_block_ledge.jpg) Ledge（05 P） | ![](img/s7a/S7A_08_ceiling_tray_sign_crossroom_cable.jpg) 天花板托盘 + 跨房间电缆到牌（06 Z） |
| ![](img/s7a/S7A_09_facade_path.jpg) 立面 + 小路 + O_01（玩家视角，重力 −X） | ![](img/s7a/S7A_10_gatehouse_door_lamp.jpg) 门房 + O_01 门框 + 供电灯 |
| ![](img/s7a/S7A_11_exterior_wide.jpg) 外部全景（立面、小路、门房、H / V） | ![](img/s7a/S7A_12_rotated_wall_door_P02.jpg) 侧躺墙门 P_02 的门框修正（05） |

自评（对照 §8 / §10.7 的 S3、S5 要点）：画面仍只有五色 + Navy-violet；新部件都有 Navy 描边轮廓；Signal Red 只出现在可交互门框、轴心圆盘和电缆 / 指向红门的牌上；EXIT 仍是唯一的 Peach→Ivory 发光平台（小路是纯 Peach、板是半平涂 Peach，都不发 EXIT 那种白光）；Fixed 门与托盘不再撞色（托盘只有 3.5 cm Navy 细边）。S2 指标没有为这些机位重算（它们不是 §10.5 的固定机位）。

## 12. S10A：外部建筑、结尾关键帧与 UI 主题（2026-11-06）

契约：`Documentation/Architecture/S10A_ExteriorArt_Design.md`。全部在外观层，无碰撞体、无阴影投射，只在有外部单元（`type: "Exterior"`）的关卡（目前只有 06）生成。

### 12.1 文件

| 文件 | 内容 |
|---|---|
| `Scripts/Editor/ArtExteriorBuilding.cs`（新） | `ExteriorVista` 根：`ExteriorBuilding`（2 级 LODGroup）、`FloatingCubes`、`CloudSlabs`；`TrimGatehouses`（门房檐口）；`TryPlan`（建筑位置，供远景避让） |
| `Scripts/Editor/ArtVista.cs` | `LevelBounds` 包含建筑立方体；`EndingAvenue`（结尾镜头通道免建街区）；`GroundHeight`（06 的地面降到建筑底） |
| `Scripts/Editor/ArtLevelStyle.cs` | 装饰阶段调用上面两者；云材质 `MAT_Art_Cloud_Ivory` / `MAT_Art_Cloud_Salmon`（平涂，色板内） |
| `Scripts/Editor/ArtCapture.cs` | `-captureSet ending`：K1–K3 + 窗景 2 张；`EndingPose` 按 `EndingDirector` 的公开常量和公式复算机位；每张记录 LOD 级别与画面开销 |
| `UI/ThemeScanner.uss`、`UI/ThemeMenu.uss`（新）、`UI/NullSpaceRuntimeTheme.tss` | 扫描器与菜单主题（见 12.6，有一处需要 C 线配合） |

### 12.2 建筑：带凹口的 48 m 立方体

- 立方体 x −34..14、y −25.75..22.25、z −8..40（48 m）。凹口 x 1.75..14、y −9..22.25、z 4.5..36，向 +X 与 +Y 开口：凹口后墙就是立面平面（立面板贴在它上面，板本身不动），门房立在后墙上，立面上沿之外是天空。
- 室内房间 H、V 在立方体内部；Z（x −44..−36）在立方体 −X 面外 1.75 m，所有外部机位都被立方体挡住。面是单面（Cull Back），所以从房间里看出去立方体不可见，窗景照旧（见 12.4 的两张窗景）。
- 无 z-fighting：凹口后墙（x = 1.75，法线 +X）与立面板背面（法线 −X）共面但方向相反；离房间外壳最近 0.25 m（凹口南墙 z = 4.5 对 H/V 北墙外表面 z ≤ 4.25）；立方体底面与 06 的远景地面同高，同样靠法线相反 + 背面剔除。
- 立面模块与立面板一致：4 m 层高（世界 y ≡ 0 mod 4 处 Navy 层带）、1.4 × 2.2 m 窗、3 m 开间；顶部 Navy 檐口；凹口两侧墙用竖向分缝代替窗。门房加 Navy 顶盖与檐带（`Gatehouse_<socket>/GatehouseTrim`），前沿只伸出 6 cm，不碰门框（门框外沿到 4.35，檐带从 4.43 起）和膜。

| | 三角形 | 内容 |
|---|---|---|
| LOD0 `ExteriorBuilding_LOD0` | **6 460**（预算 20 000） | 形体 + 层带（凸出 18 cm）+ 檐口 + 窗（玻璃 + 框）+ 凹口墙分缝；3 个子网格（Exterior / Navy / 窗） |
| LOD1 `ExteriorBuilding_LOD1` | **190**（预算 2 000） | 形体 + 凹口 + 贴面层带色 |

LOD 常量：`Lod0Transition = 0.40`、`Lod1Cull = 0.01`、`fadeMode = None`、`LODGroup.size` = 48.7 m（含凸出的层带）。

**为什么是 0.40 不是 0.20**（lead 2026-11-06 裁定）：PC 画质档 `lodBias = 2`，Unity 用"相对高度 × lodBias"比较阈值。K3 机位（离 LOD 参考点 314 m）相对高度 0.1009：FOV 75 时 × 2 = 0.202，FOV 60（设置下限）时 0.277，都高于 0.20，会停在 LOD0。0.40 时三种 FOV 都落在 LOD1；在立面上（K1）是 3.40，V 的北窗是 2.39，都是 LOD0。（这是原 300 m 正后方机位的推导；改成 12.4 的新构图后，终点镜头 27° 让建筑占屏 39 %，实际选 LOD0（0.55），lead 认可。LOD1 只在更远、更广角的情况下出现。）

### 12.3 漂浮立方体、云片与远景避让

- `FloatingCube_00..31`（32 个，1–6 m，偏大，保证 300 m 外看得见）：在建筑中心外 40–200 m 的上半球，高于建筑顶 10 m，且要么完全在远景的避让范围内，要么高于 112 m（最高街区之上）。一个共享网格 + 远景三档材质（近 / 中 / 远），没有逐个材质实例。
- `CloudSlab_00..09`（10 片，24–70 × 0.5–0.9 × 10–26 m）：顶面 Ivory、侧 / 底 Salmon→Ivory，平涂不受光。一半在建筑背后（立面平面之后）上空 44–70 m，从结尾镜头看在立方体上方，站在立面上的玩家看不到它们；另一半在 120–182 m 高的外圈。
- `ArtVista`：避让范围包含建筑立方体；另有"结尾通道"`EndingAvenue`：沿结尾视线、从立方体背后 150 m 到终点相机外 40 m 不放街区（半宽 60 → 150 m，见 12.4）。没有它，后拉镜头会从街区中间穿过去，K3 只能看到一栋楼的墙。其他关卡没有外部单元，`LevelBounds` / 地面高度 / 随机序列都不变（指纹逐字节一致，见 12.5）。

### 12.4 结尾关键帧与镜头构图（`ArtCapture -captureSet ending`，1920 × 1080）

**镜头（用户选方案 A，2026-11-06；只改了 `EndingDirector` 的镜头部分）**：原来终点机位沿 Up 正后方 300 m、与立方体顶面同高，建筑只占约 115 px，凹口看起来像"嵌进去的一块立面"。现在：
- 终点 = 起点 + Up·300 m（`PullDistance` 的定义和 300 m 都没变）+ 世界 +Y 抬高 `CraneRise` 125 m + 侧移 `CraneSide` 130 m（Cross(世界上, Up)，06 里是 −Z）。从高处、斜 3/4 角度俯视约 22°，凹口是立方体角上切掉的一块，能看到顶面、凹口两侧墙、后墙上的立面和门房。
- 看向脚底下方 `CraneAimDrop` 20 m（建筑中部）。镜头从 75° 收到 `CraneFinalFieldOfView` 27°。位置、视野、瞄准点都用同一条 smoothstep 一起缓动，没有跳变；相机沿直线运动。
- 横滚仍在 1.5–7.5 s 转到无横滚（相机 right·Y = 0）。因为有俯角，终点相机 up·Y = 0.915（原来 ≈ 1）。
- 减少运动档直接切到同一个终点位姿和同一个视野。视野只改相机，不改设置；`PlayerCamera` 每帧会写回设置 FOV，所以 `EndingDirector.LateUpdate`（顺序 200）在结尾期间一直保持镜头 FOV。
- 公式只有一份：`EndingDirector.CranePose(...)` / `CraneFieldOfView(...)`（public static，纯函数），`ArtCapture.EndingPose` / `EndingFieldOfView` 直接调用它们，所以截图、测试和游戏不会分叉。
- 远景通道 `ArtVista.EndingAvenue` 改为沿实际视线的条带：从立方体后 150 m 起，经过立方体中心，到终点相机外 40 m；半宽在建筑处 60 m，到相机处放宽到 150 m，画框边上不贴着巨楼。

焦点取 -autoplay 实测 `focus=(2.01, 19.95, 18.02)`，Up = +X，朝向 +Y。

| 帧 | 时刻 | FOV | 建筑在 1080p 中的包围框 | 建筑 LOD |
|---|---|---|---|---|
| K1 | 门房前顺小路向上看（玩家视角） | 75° | 充满画面 | LOD0（3.40） |
| K0 | t = 1.5 s，转向途中 | 71° | 充满画面 | LOD0 |
| K2 | 沿 Up 拉出 100 m（x = 0.387） | 59° | 471 × 515 px（48 %） | LOD0 |
| K2b | 拉出 200 m（中后段） | 43° | 353 × 382 px（35 %） | LOD0 |
| K3 | 终点（300 m + 抬高 + 侧移，距焦点 351.5 m） | 27° | **393 × 422 px（39 %）** | LOD0（0.55；建筑占屏 1/3，显示 6 460 三角的 LOD0，lead 认可） |

（包围框 = 立方体 8 个角的投影外接框。）`LogFrameCost` 视锥统计：K3 183 个 renderer、264 个子网格、29 种材质、27 194 个三角形（原机位 214 / 300 / 29 / 22 460；三角形变多是因为建筑现在显示 LOD0）。

| | |
|---|---|
| ![](img/s10a/S10A_K1_gatehouse_path.jpg) K1 门房前看小路与天空 | ![](img/s10a/S10A_K0_pullback_aim.jpg) K0 转向途中 |
| ![](img/s10a/S10A_K2_pullback_100m.jpg) K2 拉出 100 m | ![](img/s10a/S10A_K2b_pullback_200m.jpg) K2b 拉出 200 m |
| ![](img/s10a/S10A_K3_end_300m.jpg) K3 终点：带凹口的立方体 + 云片 + 漂浮立方体 | ![](img/s10a/S10A_V_north_window.jpg) V 北窗：凹口、立面、O_01（红框），天窗里是天空 |
| ![](img/s10a/S10A_H_east_window.jpg) H 东窗看 V | |

### 12.5 不变量

`LevelSceneFingerprint`（隔离副本：HEAD vs HEAD + S10A）：
- Level_01..05、Prototype_01、MainMenu、全部 5 个 Sandbox：**逐字节一致**。
- Level_06_Outside：+49 行，全部在 `ExteriorVista/**` 和 `Room_O/Geometry/Gatehouse_Socket_O_01/GatehouseTrim`；`Collision/` 行 0 变化；`ExteriorVista` 下没有 Collider。

### 12.6 UI 主题（扫描器、菜单）

- `ThemeScanner.uss`：Navy 面板 + Ivory 文字；Peach = 正常状态（分区标题、备注、连接列）；Signal Red = 可重配类型、选中行、`OFFLINE`（Ivory 字 Signal Red 底）、`BLOCKED`；离线行 id / 类别 / 连接变暗。新 class（`scanner-cell--offline` / `scanner-cell--blocked` / `scanner-row--offline`）由 lead 在 `ScannerView` 里加上。
- `ThemeMenu.uss`：按钮是 Navy 底、Ivory 细框、Ivory 字；悬停反相为 Ivory 底 Navy 字；键盘 / 手柄焦点是 Signal Red 框；按下是 Signal Red 底。完成画面左边条 Signal Red，统计 Peach。
- **UI Toolkit 优先级（以后做主题先看这条）**：UXML 上挂的样式表（`HUD.uss`、`LevelFlow.uss`）对它们设置过的属性总是压过面板主题（`.tss`），和选择器权重无关。用 `resolvedStyle` 探针确认过：主题能改按钮的 `border-color`，改不了 `background-color` / `color`。所以 S6A `Theme.uss` 里的按钮配色其实从来没生效过。
- **`HUD.uss` 例外（lead 2026-11-06 批准）**：美术线从 `HUD.uss` 删掉了 6 条声明：`.menu-button` 的 `background-color` / `color` / `border-width: 0`、`:hover` 的 `background-color`、`:active` 的 `background-color` / `color`。除此之外 `HUD.uss` / `LevelFlow.uss` 都没动。按钮配色从此只在 `ThemeMenu.uss` 里。布局唯一的变化是按钮多了 1 px 边框（每个按钮高 +2 px）。

| 改动前（只有主题，`HUD.uss` 未改） | 改动后（当前） |
|---|---|
| ![](img/s10a/S10A_UI_MainMenu.jpg) | ![](img/s10a/S10A_UI_MainMenu_preview.jpg) |
| ![](img/s10a/S10A_UI_PauseMenu.jpg) | ![](img/s10a/S10A_UI_PauseMenu_preview.jpg) |
| ![](img/s10a/S10A_UI_Scanner_Offline.jpg)（OFFLINE 标记已生效） | ![](img/s10a/S10A_UI_Scanner_Offline_preview.jpg) |
| ![](img/s10a/S10A_UI_Complete.jpg) | ![](img/s10a/S10A_UI_Complete_preview.jpg) |

UI 截图在 Editor Play 模式下用 `capture game_view` 拍（扫描器在 `Sandbox_Objects_01` 的 Room_R，R_02 未供电；完成画面在 Prototype_01）。

### 12.7 性能

构建内 `-autoplay -level Level_06_Outside`，1920 × 1080 窗口，vSync 关，M3（本机），`FrameTimeProbe`。构建来自隔离副本（HEAD + S10A），因为共享工作区当时有 C 线音频的崩溃（见 12.8）。`Outside` = 结尾相机脱离玩家之后，`Room_O` = 在立面上。

| 运行 | `Room_O` 平均 / 1% low / 最长帧 | `Outside`（结尾拉远）平均 / 1% low / 最长帧 | 全关最长帧 |
|---|---|---|---|
| 1 | 336 fps / 60 fps / 178.6 ms | 399 fps / 35 fps / 1166 ms | 1172 ms |
| 2 | 360 / 200 / 16.5 ms | 286 / 110 / 13.3 ms | 1171 ms（Room_H，开局 4 s） |
| 3 | 351 / 189 / 16.9 ms | 403 / 180 / 25.3 ms | 64.8 ms（ROTATE 起始，已知 Issue #23） |

- 外部和结尾段在第 2、3 次全程 ≥ 40 fps（最长帧 ≤ 25 ms），平均 285–400 fps，1% low ≥ 110 fps。
- 第 1 次里 `Outside` 那个 1166 ms 发生在 t = 54.3 s，也就是结尾结束、切回主菜单场景的一帧。`Room_O` 178 ms 只出现一次，第 2、3 次没有复现。
- 约 1.17 s 的单帧卡顿在三次里随机出现在不同房间（H / Z / 主菜单切换）。S10A 之前的构建也有（`Logs/autoplay-lead.log`，HEAD 时期：Room_A 1170 ms、Room_T 1171 ms），出现在 01–05 这些场景逐字节未变的关卡里，所以不是本 Sprint 的内容造成的。原因未查（疑似系统级卡顿或 GC），留给 S11 性能检查。
- **新结尾镜头（12.4，27° 收镜头，建筑显示 LOD0）**，同样条件：
  - 运行 1，机器空闲：`Outside` 平均 512 fps、1% low 328 fps、最长帧 7.1 ms；`Room_O` 363 / 214 fps / 15.6 ms。PASS。
  - 运行 2、3：同时有 whisper-cli 转写（约 370 % CPU）和另一个 NullSpace 进程在跑，load average 13 → 25，全程帧数只有运行 1 的约 1/3。结尾最后 1–3 s（标题 → 回主菜单）出现 27–268 ms 卡顿，`Outside` 平均 105–210 fps。两次都 PASS。这两次不作为性能结论，S11 在空闲机器上复测。
- 七关整套 `-autoplay`（同一构建）：`[Autoplay] PASS all 7 level run(s)`，06 用时 56.3 s，`EndingDirector Begin … focus=(2.01, 19.95, 18.03)`。

### 12.8 实话：已知限制

- K3 是俯视地面的构图，画面上方只剩一条天空；漂浮立方体和云片在建筑后上方。想要更多天空就得降低俯角，凹口就又看不清了，所以取了凹口。
- 立方体是空心的单面壳：从房间里看出去它不存在（窗外仍是远景街区和天空），和结尾"整栋楼是个立方体"在逻辑上不一致；要做实心内景需要给每个窗做"窗外是楼"的处理，超出本 Sprint。
- V 北窗正前方被凹口墙和立面填满，窗里看不到天空；天空在 V 的天窗里（Levels_v0.2 §6.6 第 5 步只要求看到 O_01，已满足）。
- 漂浮立方体在 300 m 外只有 5–15 px，读起来是"空中的小点"，近处几个比较清楚。
- 云片是硬边薄板，从立面上（重力 −X）看是竖着的板；已经全部挪到立面平面之后或很高的外圈，K1 里看不到。
- 凹口侧墙的层带从玩家（Up = +X）的视角看是一排竖向壁柱，属于有意为之，但在 K1 右侧比较重。
- 06 的远景地面降到 −25.75（为了让立方体落地），H / V 窗外的街区底部比其他关卡更深；结尾通道里没有街区，从 H / V 往 ±X 看远景稀了一些。
- 真实 SetPass 没测（见 12.4）。帧率只在本机（M3）测过；构建是隔离副本的构建，共享工作区的构建在本 Sprint 收尾时因 C 线音频代码栈溢出崩溃（FMOD `createSound`），等 C 线修复后由 lead 复跑。
- 偶发约 1.17 s 的单帧卡顿是 S10A 之前就有的（见 12.7），没有解决。

## 13. S11 W1：每关情绪档（视觉列）、Issue #26（2026-11-06）

契约：`Documentation/Architecture/S11_Integration_Plan.md` §6（视觉列 = 本节，音频列归 C 线 `Resources/LevelAudioMoods.json`）。只改外观层；关卡 JSON、碰撞、玩法都没动。

### 13.1 文件与机制

| 文件 | 内容 |
|---|---|
| `Data/Styles/LevelMoods.json`（新） | 每关覆盖值，见 13.2 |
| `Scripts/Editor/LevelMoods.cs`（新） | `LevelMoods.Parse(string json)` / `LevelMoods.Load(path = LevelMoods.DefaultPath)` → `Dictionary<string, LevelMood>`；`LevelMoods.Ranges`（允许的键与闭区间）；`LevelMood.Apply(LevelStyleSettings)`（返回带覆盖值的设置副本） |
| `Scripts/Editor/LevelPresentationBuilder.cs` | `LoadStyles` 读取情绪表；有情绪档的关卡各用一个 `ArtLevelStyle(v2, mood)` 实例 |
| `Scripts/Editor/ArtLevelStyle.cs` | 情绪档套在设置副本上；会进入着色器输入的覆盖值（太阳方向 → 补光 / 天空，暖色，环境光，描边）使用该关自己的 `MAT_Art_*_<levelId>` 材质和 `ArtVolume_Profile_<levelId>` 体积配置，所以关卡之间不会共用一份被改过的材质；`skylightScale` 按 √倍率缩放装饰天窗洞口（0.5 m 网格，离墙 ≥ 0.5 m），天花板碰撞不变 |
| `Scripts/Editor/ArtVista.cs` | `Build(level, mats, density)`：近 / 中 / 远三环的块数 × `vistaDensity`（= 1 时与之前逐字节相同） |
| `Scripts/Editor/ArtCapture.cs` | `-captureSet moods`：01–06 主房间第一眼（出生点，眼高 1.65 m，JSON 朝向，抬头 6°），Issue #26 窗景，06 结尾终点帧；每张同时出一张品红描边的 `lineprobe_*` |
| `Tools/ArtAudit/mood_metrics.py`（新） | 平均亮度 / 主色相 / 两两差，阈值见 13.3 |

**校验**（`LevelMoods.Parse`，生成器启动时调用，出错整次生成失败）：未知键、非数字、越界、缺 `levelId`、`levelId` 重复、顶层未知键、JSON 格式错误，都抛 `FormatException`，信息里带关卡和键名。范围：`vistaDensity` 0.3–1.2、`skylightScale` 0.8–1.5（契约）；其余为合理边界：`sunElevation` 5–85、`sunAzimuthFromEast` −180–360、`sunIntensity` 0–12、`warmMid` / `warmHigh` 0–0.6、`roomLampIntensity` 0–60、`skylightIntensity` 0–40、`outlineWidth` 0.5–4、`ambientUp` 0–1。

**暖色 / 环境光是整关的**：Art_v2 设置里有逐材质覆盖（墙 `wallWarmMid` 0.2、墙 / 天花板阴影暖色、地面 `floorWarmHigh`、`floorAmbient`），它们优先于全局值。第一次接上时 `warmMid` 对墙完全不起作用（墙材质仍是 0.2）。现在 `warmMid` / `warmHigh` / `ambientUp` 会把这些逐材质覆盖按同一比例缩放（`LevelMood.Apply`）。

### 13.2 取值（以 §6.4 为起点，按截图和指标调过）

| 关 | 意图 | 覆盖值 |
|---|---|---|
| 01 Entry | 清晨、安静（基线） | 不写（= `SO_LevelStyle_Art_v2`：太阳 47° / 38°，强度 5，暖 0.2 / 0.12） |
| 02 Rotation | 更中性、更亮 | 太阳 55° / 20°，强度 5.6，暖 0.14 / 0.08，ambientUp 0.2，天窗光 18，天窗面积 × 1.4，远景 1.0 |
| 03 Connection | 午后长影 | 太阳 35° / 60°（暖色回到基线，见下） |
| 04 Gravity | 冷、暗、失重 | 太阳强度 2.2，暖 0 / 0，ambientUp 0.05，房灯 28，远景 0.5，天窗 × 0.8 |
| 05 Recursion | 对比强、压抑 | 太阳 25° / 90°，强度 4，暖 0.08 / 0.05，ambientUp 0.05，远景 0.6，描边 2.4 px |
| 06 Outside | 全程高点：暖、开阔 | 太阳强度 6.5，暖 0.36 / 0.16，ambientUp 0.16，远景 1.1 |

调参记录（为什么不是 §6.4 原值）：
- 这个风格的着色是三档量化（阴影 / 中间 / 受光），太阳强度只要不跨过档位阈值，画面几乎不变。真正拉开差异的是暖色（色相）、环境光（未受光面落在哪一档）和太阳方向（光斑形状）。
- 06 的暖色和 S2 冲突：墙暖 0.6 时最亮 10 % 降到 L\* 81.6，受光档暖 0.4 时 83.1（都低于 85）。0.36 / 0.16 时 85.6，是在 S2 线以上最暖的一组。
- 03 的"暖色 ↑"去掉了：03 和 06 都加暖时两者色相只差 8.7°、平均色 ΔE 2.3，分不开。03 的午后感靠低角度长影（35°）来表达，06 独占"最暖"。

### 13.3 两两差异与阈值（`mood_metrics.py`，6 张出生点第一眼，1920 × 1080）

| 关 | 平均 L\* | a\* | b\* | 平均色度 C\* | 主色相 |
|---|---|---|---|---|---|
| 01 | 57.5 | 8.0 | −2.2 | 8.31 | 343.6° |
| 02 | 57.0 | 7.5 | −2.5 | 7.92 | 327.3° |
| 03 | 52.7 | 8.6 | −2.9 | 9.10 | 338.1° |
| 04 | 69.6 | 4.5 | −0.4 | 4.52 | 329.0° |
| 05 | 47.4 | 8.7 | −5.6 | 10.33 | 323.1° |
| 06 | 51.1 | 10.9 | −1.4 | 11.02 | 352.4° |

（主色相 = 色度 ≥ 8 的像素按色度加权的圆周平均；全部数据在 `img/s11/S11_mood_metrics.json`。）

**阈值（明确写出改动前后）**

| | 最初（看数据前写好） | 修订后（现用） | 为什么改 |
|---|---|---|---|
| T1 两两可分 | 平均色 ΔE00 ≥ 3.0 或 ΔL\* ≥ 3.0 | ΔL\* ≥ 3.0 **或 主色相差 ≥ 10°** 或 ΔE00 ≥ 3.0 | 契约写的是"平均亮度与主色相差"，最初只量了亮度 / 平均色。01–02 的平均色几乎一样（ΔE 0.79），但主色相差 16.3°，肉眼可见（02 偏冷偏中性） |
| T2 04 / 05 冷暗 | 04、05 的平均 L\* 都比 01–03 中最低者再低 ≥ 1.5 | 每关满足其一：更暗（同上）**或 平均色度 C\* 比 01–03 中最低者低 ≥ 2.0（更灰更冷）** | 04 的出生房间 Room_E 没有天花板（关卡 JSON），第一眼约一半是天空，无论灯光怎么调都是六关里最亮的一张。它的"冷"只能体现为去饱和；lead 确认这是 JSON 事实，不改 |
| T3 06 最暖 | 06 的平均 b\* 在六关里最高 | 在第一眼是封闭房间的关卡里最高（**排除 04**） | 同 T2：04 的大片 Peach / Ivory 天空让它的平均 b\* 高于任何房间内景 |

**结果**：T1 15 对全部通过（最小：01–02 色相 16.3°；03–06 色相 14.3°；02–04 ΔL 12.6）；T2：04 C\* 4.52 ≤ 7.92 − 2，05 L\* 47.4 ≤ 52.7 − 1.5；T3：06 b\* −1.35 是封闭房间里最高的。**PASS**。

### 13.4 S2–S4 重跑（六关第一眼 + 06 结尾终点帧）

| 帧 | S2 p10 / p90 | S2 | S3 色板 | S4 描边中位宽 |
|---|---|---|---|---|
| 01 | 16.3 / 90.1 | PASS | 100 % | 2.00 px |
| 02 | 15.9 / 91.4 | PASS | 100 % | 2.00 px |
| 03 | 15.8 / 90.3 | PASS | 100 % | 2.00 px |
| 04 | 17.7 / 94.3 | PASS | 100 % | 2.00 px |
| 05 | 16.1 / 91.3 | PASS | 100 % | 2.50 px（设定 2.4） |
| 06 | 15.9 / 85.6 | PASS | 100 % | 2.00 px |
| 06 结尾终点帧 | 41.1 / 82.7 | **豁免（见下）** | 100 % | 量不到（见下） |

**06 结尾终点帧的 S2 豁免**（lead 2026-11-06 同意优先豁免而不是压暗）：这是从约 350 m 外、27° 镜头俯视的空中透视帧，建筑占画面 39 %，没有深 Navy 区域，S2 的暗端标准不适用；亮端只有建筑、云片和受光的楼面，不到画面的 10 %。我试过把 06 的远景地面改成深 Navy：暗端过了（p10 15.4），亮端仍是 82.3，而且整个画面变成夜景，违背"06 暖、开阔"，所以回退，保留用户已认可的 mauve 地面。对照：`img/s11/S11_K3_ground_mauve_accepted.jpg`（采用）/ `S11_K3_ground_navy_rejected.jpg`（未采用）。S4：结尾帧距离远，描边按 `outlineFarStrength` 0.45 淡化，品红探针只检出 0.1 % 的线像素，宽度量不出来（线存在，但很淡）。

06 出生点暖色的取舍对照：`img/s11/S11_L06_spawn_warm050_040.jpg`（暖 0.5 / 0.4，p90 83.1）、`S11_L06_spawn_warm045_020.jpg`（0.45 / 0.2，p90 84.3），采用的是 0.36 / 0.16（p90 85.6）。

| | |
|---|---|
| ![](img/s11/S11_Level_01_Entry_spawn.jpg) 01 | ![](img/s11/S11_Level_02_Rotation_spawn.jpg) 02 |
| ![](img/s11/S11_Level_03_Connection_spawn.jpg) 03 | ![](img/s11/S11_Level_04_Gravity_spawn.jpg) 04 |
| ![](img/s11/S11_Level_05_Recursion_spawn.jpg) 05 | ![](img/s11/S11_Level_06_Outside_spawn.jpg) 06 |
| ![](img/s11/S11_Level_06_Outside_ending_final.jpg) 06 结尾终点帧 | |

### 13.5 Issue #26（窗都正对其他房间）：按设计接受

**Issue #26 按设计接受（第一次看到外面留给 06），用户可推翻。** Levels_v0.2 §6.6 第 1 步把 06 V 的北窗定为"整个游戏里玩家第一次看到外面"；01–03 的窗如果能看到街景 / 建筑，会提前把这个揭示用掉。所以：
- 01：A 东墙 / B 西墙的窗相隔 0.75 m 对着，保持房间对房间（`img/s11/S11_W26_L01_A_window.jpg`）。
- 02：没有墙窗，玻璃天窗能看到暖色天空（`S11_W26_L02_A_skylight.jpg`）。
- 03：L 北窗 / X 南窗相隔 5 m，窗的上部越过对方屋顶能看到一线天空，看不到远景楼块（`S11_W26_L03_L_north_window.jpg`、`S11_W26_L03_X_south_window.jpg`）；没有加"高楼对准视线"的偏置。
- 所有关卡的玻璃天窗本来就能看到天空（S6D，用户已认可）。
- 已知例外（不在本 Sprint 改）：04 的 Room_E 没有天花板（关卡 JSON），从出生点就能越过墙头看到远景楼块（`vistaDensity` 0.5 让它稀了一些）。

### 13.6 不变量

`LevelSceneFingerprint`（隔离副本：合并后的树 vs 加上 S11）：
- Prototype_01、MainMenu、全部 5 个 Sandbox、Level_01：**逐字节一致**。
- Level_02–06：只有外观行变化（材质名带关卡后缀、Sun / 灯光、远景、体积），**0 条 `Collision/` 变化**。`Objects/Box_01` 一行的变化只是材质名。

变化行数：02 182、03 254、04 208、05 184、06 432，其中 `Collision/` 行全部为 0。

## 14. 第 3 章风格方向样张（S12，2026-11-07）

用户计划：第 1 章（现有 6 关）和第 2 章沿用 Art_v2，第 3 章换一种风格，以后每章再换。这里给出 3 个方向的**样张**，由用户选。章节系统和 `LevelStyleResolver` 由 kimi 做，这里不碰。

### 14.0 怎么做的（不影响任何现有关卡）

- `Scripts/Editor/StyleSamples.cs`（新）：在编辑器里打开的场景上**只在内存里**换装：每个 `MAT_Art_*` 材质换成重新着色的克隆，天空、体积配置（描边）换成克隆，灯光换颜色 / 强度。不写盘、不改资产，用完场景直接丢弃，所以生成的场景和所有关卡的输出都不变（01–06 / 原型 / 沙盒逐字节一致，靠构造保证：生成器、`LevelStyles.json`、章节和关卡数据都没动）。
- 只能通过截图入口使用：`ArtCapture.CaptureBatch -captureSet styles [-sampleStyle 0ABC]`（0 = 现在的 Art_v2，作对照）。
- 4 个固定机位（三个方向和对照完全相同）：① 03 H 出生点；② 02 R 旋转到 45°；③ 06 Room_Z 南墙：Z_01（Fixed 门，与 H_01 相连，膜是打开的）上方 Z_04（Signal Red 门，膜封闭），四周是旋转房间的安全带；④ 06 V 北窗（窗外是凹口与立面）。1920 × 1080，每张另出一张品红描边探针（S4）。
- 每个方向都保留的玩法颜色语言：Signal Red（#E34E5B）= 可重配门框、旋转轴心圆盘、供电电缆；Fixed 门框 = 该方向最深的颜色；安全带 = 浅色带 + 深色线；打开的膜 = 除 EXIT 外最亮的发光；EXIT 有自己的发光色。扫描器 / 菜单的 UI 主题没换（UI 不在样张范围内，选定方向后另做）。

截图：`Screenshots/S12style_<0|A|B|C>_<1..4>_*.png`；每个方向一张总览 `img/s12/S12style_<X>_sheet.jpg`，四行对比 `img/s12/S12style_compare.jpg`。

![](img/s12/S12style_compare.jpg)

### 14.1 A「Night Works」夜间工场

| | |
|---|---|
| 色板 | Ink `#0E1B24` · Teal `#1E4B57` · Concrete `#6F8584` · Amber `#F2A541` · Warm white `#EADFC8`（+ Signal Red） |
| 光照 | 没有太阳：月光青色 `#8FB3BA` 强度 0.6；房灯 / 天窗聚光改成琥珀色、强度 × 1.6；环境光 Ink；阴影目标 `#0A151C`；暖色只用在受光档（0.28），混凝土保持青灰 |
| 材质 / 图案 | 墙为混凝土青灰，天花板 Teal，地面深混凝土；门框 / 踢脚 / 牌 Ink；远景是深青剪影，窗带亮琥珀（夜里亮着的窗）；天空 Ink → Teal 地平线，云为深青 |
| 只换色 + 光能做到 | 整体夜色、琥珀灯光、亮着的窗、Signal Red 在深底上非常醒目（约 60 %） |
| 需要新东西 | 光池：现在的灯只有房间中央一盏，地面几乎没有亮区，需要墙灯 / 灯带（新 kit 模块 + 灯光布置）；工业感的格栅、管线、混凝土接缝（Blender 模块）；夜空星点（`SHD_Sky` 小改） |
| 工作量 | **M** |
| S2 | **3 / 4 FAIL**：暗端很深（p10 6.5–7.5），但亮端 p90 只有 58.6–59.8（要求 ≥ 79.1 = Warm white − 10）。只有机位 ③ 因为有打开的膜（85.5）通过。夜景本来就没有大面积高光；**我会把夜景的 S2 改为"最亮 3 % ≥ 光源色 L\* − 10"**，但即使这样现在也是 60 对 63，要先加上 14.1 说的光池 |
| S3 | PASS（99.9–100 %，按本方向色板） |
| S4 | PASS（描边中位宽 2.00 px） |

### 14.2 B「Greenhouse」温室

| | |
|---|---|
| 色板 | Forest `#1F2E24` · Moss `#4F6B4A` · Sage `#9CB59A` · Mist `#E3ECE4` · Warm ivory `#F4EFE2`（+ Signal Red） |
| 光照 | 强日光：太阳暖白 `#FFF6E0` 强度 6；暖色降到 0.12 / 0.18（日光感，不是黄昏）；阴影目标 `#2A3D30`；玻璃偏绿、更不透明一点 |
| 材质 / 图案 | 墙象牙白，地面苔绿，天花板雾白；门框 / 踢脚 Forest；远景是 Sage / Moss 的低矮玻璃房剪影；天空淡青绿到雾白 |
| 只换色 + 光能做到 | 绿色调与日光（约 50 %）；现在看起来像"偏绿的 Art_v2" |
| 需要新东西 | "玻璃多"必须改建筑外观：整面玻璃墙 / 玻璃屋顶的模块（外观层，碰撞不变）；花槽、植物剪影（Blender 模块 + 带透明裁切的叶片着色器，新 shader）；叶影（cookie 光） |
| 工作量 | **L** |
| S2 | PASS（4 / 4：p10 18.6–22.5 ≤ 27.3，p90 93.4–94.1 ≥ 84.5） |
| S3 | PASS（99.9–100 %） |
| S4 | PASS（2.00 px） |

### 14.3 C「Gallery / Blueprint」画廊 / 蓝图

| | |
|---|---|
| 色板 | Graphite `#2B3038` · Steel `#8C939E` · Silver `#C9CED6` · Paper `#F7F8FA` · Cyan `#3FB6D9`（+ Signal Red 为唯一强调色） |
| 光照 | 高调：白色太阳 4.5；阴影量 × 0.45、环境光 0.3 / 0.2（三档几乎压成两档）；无暖色；阴影目标浅灰 `#A3AAB4` |
| 材质 / 图案 | 墙纸白，地面浅银灰，门框 Graphite；描边改成 Cyan、1.25 px（细蓝线）；安全带的线、EXIT、供电灯、小路改 Cyan；远景、天空、云全部是极浅的冷灰白 |
| 只换色 + 光能做到 | 大部分（约 80 %）：高调、细线、Signal Red 单一强调 |
| 需要新东西 | 表面的蓝图网格 / 尺寸标注线（着色器网格叠加或贴花网格，小）；"画廊"的展墙、基座（少量 kit 模块，可选） |
| 工作量 | **S** |
| S2 | **3 / 4 FAIL**：亮端 p90 96.5–97.9 远高于要求，暗端 p10 28.3–40.9（要求 ≤ 29.7 = Graphite + 10），只有窗景通过。高调风格本来就没有 10 % 的深色像素（深色只有门框和描边，p3 = 18.3–18.8）；**我会把高调的 S2 改为"最暗 3 % ≤ 最深色 + 10"**，这样 4 / 4 通过 |
| S3 | PASS（100 %） |
| S4 | PASS（设定 1.25 px，中位 1.00 px，四舍五入到整像素） |
| 风险 | EXIT 和描边、安全带线都是 Cyan，EXIT 不再是"唯一的发光色"（要给 EXIT 换一种处理，例如 Cyan 实心 + 白色字，或改用 Signal Red 以外的第二强调色）；打开的膜（浅青白）和封闭的膜（浅灰）在高调背景上对比变小，需要实测 |

### 14.4 我的建议（由用户决定）

**推荐 A「Night Works」**，C 作为低成本备选：
- 与第 1–2 章（暖色黄昏、Peach / Salmon）的反差最大，一眼就知道"换章了"；Signal Red 在深色底上比现在更醒目，Fixed / 可重配门、安全带、打开的膜都很清楚（机位 ③）。
- 代价是 M：要补光池（墙灯 / 灯带）才能有夜景的高光和 S2 亮端，另需几件工业风 kit 模块。
- C 只要 S（大部分靠换色 + 光就成立），但它离 Art_v2 的"平涂 + 描边"语言最近，章节反差不如 A；EXIT 与线条同为 Cyan 的问题要先解决。
- B 工作量最大（L），而只换色时最不像"新风格"（读起来是偏绿的 Art_v2）。

## 15. 第 3 章起的新视觉语言：三个概念方向（S13，2026-11-07）

**背景**：用户看过 §14 的 A / B / C 换色样张后的意见是"非常不喜欢换色，应该是完全自由的重构"。所以 §14 停止扩展（截图代码保留不动），这里是三套**新的建筑语法**：形体、轮廓、比例、装饰 / 结构、材质、光，以及线条 / 着色的语言都不同，而不是在现在的粗野主义方盒子上换色板。

**这些图是概念图，不是游戏画面**：用 Blender 5.2.3 无界面 bpy 脚本搭场景（`Tools/Blender/s13_concepts.py`），Cycles（Metal GPU，64 采样 + 降噪）出 1920 × 1080；没有走 Unity 管线，没有用到项目的着色器、描边特性或关卡生成器。房间尺寸、2.2 m 门洞、8 m 旋转立方体、3 cm 规则都按游戏的数据和契约来摆，所以形体比例是真实的；但材质、光照（尤其 Cycles 的全局光照和柔和阴影）、Freestyle 线条都是"目标效果"，进 Unity 要用手写 HLSL / URP 重新实现，效果会有差距（见各方向的"工程"一栏）。

**完成度**：这是"形体与语法"的白模级概念：方盒、拱环、圆盘、程序化纹理，没有雕刻细节、贴图、植物模型或人物尺度参照；每张图用来判断轮廓、比例、光的方向和功能语言是否一眼可读，不代表最终美术质量。Cloister 的室外、Archive 的中庭都是几分钟搭出来的布景。

**三个镜头都一样**：① 房间内景：北墙一扇 Fixed 门（已连接，膜打开）+ 一扇可重配门（膜封闭），东墙一扇可重配门处于离线（供电灯灭），电缆连到托盘 + 压力板，一个箱子，EXIT，门牌；② 8 m 旋转立方体转到 45°，镜头看着轴心盘，房间的面围绕它倾斜；③ 窗景 / 外部。

**所有方向都遵守的几何规则**（S13 简报）：玩家可接触的面（地 / 墙 / 天花板 / 门框）离碰撞平面 ≤ 3 cm，所以 3.0 m 以下的浮雕都 ≤ 3 cm，深的形体（拱券顶、拱心、檐口、书架廊、桁架、褶皱天花板）都在 3.0 m 以上、碰不到的地方；旋转立方体里一切都是 ≤ 3 cm 的平嵌（转过来以后天花板会变成墙或地）；门洞是 2.2 m 正方形，位置不变（拱、山墙等都只在门洞上方）；视觉件不加碰撞体。

图：`Screenshots/S13concept_<1|2|3>_<1..3>_*.png`；每个方向一张总览 `img/s13/S13concept_<1|2|3>_sheet.jpg`，三个方向并排 `img/s13/S13concept_overview.jpg`。

![](img/s13/S13concept_overview.jpg)

### 15.1 方向 1「CLOISTER 回廊」：承重石构、拱、穹顶、釉面砖

**建筑语法**（3 行）
- 结构是承重的：墙面是盲拱券廊（壁柱 2.5 cm 浮雕，柱头与拱在 3.3 m 以上才凸出），顶是筒拱加横向拱肋，门是"方门洞 + 半圆拱鼓座"的门廊。
- 比例偏高、偏厚：门廊比门洞宽 0.56 m，拱鼓座把门的视觉高度拉到 3.9 m；墙下部是砂岩护壁 + 一条釉面砖腰线。
- 装饰是几何的：钴蓝 / 奶白方砖、星形嵌饰、黄铜星盘；没有描边线，靠光和材质分面。

**材质 / 光**：砂岩 `#D8B88E`、石灰白 `#F1E8D8`、陶土地砖 `#B5603E`、钴蓝釉 `#1F4E8C`、朱红釉 `#D9472B`、金 `#C9A24A`；强烈的暖色斜阳 + 天光，柔和的反射光（目标是"光打在石头上"的质感）；无墨线。

**功能语言**
| 功能 | 样子 |
|---|---|
| Fixed 门 | 素砂岩门廊，深钴蓝鼓座 |
| 可重配门 | 朱红釉门廊，门框内侧一圈**发光的金色嵌线**，鼓座里一朵发光的金色玫瑰花窗（"可以操作"） |
| 膜：打开 / 封闭 / 离线 | 暖金色的光幕 / 带纹理的雪花石膏板 / 深色的格栅花窗（mashrabiya 斜格），离线时玫瑰花窗不亮 |
| 门牌 | 钴蓝釉砖牌、金字，放在拱顶上方 |
| 供电灯 / 电缆 | 门边的黄铜灯笼（亮 / 灭）/ 嵌在地上的铜线 |
| 箱子 / 托盘 / 压力板 | 带铜包角的木箱 / 石框 / 铜盘 + 金星 |
| EXIT | 地上一枚发光的八角星嵌饰，钴蓝外圈 |
| 安全带 / 轴心盘 | 朱红 / 奶白条纹釉砖带 / 黄铜星盘（钴蓝环、朱红轴心） |

**工程**：新 Blender kit：拱券、拱肋、筒拱、门廊鼓座、壁柱、柱头、星盘（**M**）；着色器：釉面高光 + 程序化砖纹（现有 `SHD_Stylized_Flat` 不够，需要新的"石材 / 釉面"着色器，**M**）；光照：暖色斜阳 + 反射光的近似（烘焙不行，壳会转；需要实时的天光 / 补光，**M**）；描边语言改为"无线"（可关掉现有描边特性）。三角形：房间约 6 千（拱肋、拱券各几百），远低于 6 万。
**工作量**：**M–L**。**风险**：筒拱和拱券最吃光照，Unity 里没有 GI 时容易变平；旋转立方体只能用平嵌（瓷砖 + 星盘），和"拱"的语言联系较弱。

### 15.2 方向 2「LANTERN 灯笼」：薄纸面、细木格、从内部发光

**建筑语法**（3 行）
- 墙不是实体，是一层**半透明纸**绷在细木格上（格子 0.9 × 0.6 m，木条 ≤ 3 cm），灯光在纸后，墙本身就是光源。
- 天花板是折叠的：手风琴式的纸褶（0.8 m 一折，深 0.45 m，在碰不到的高度），上方有一条连续的光带。
- 一切都轻、薄、可透：没有承重的感觉，阴影很淡，只有发丝细的灰色折线（Freestyle 0.8 px）。

**材质 / 光**：和纸 `#F2EBDD`（透光、自发光很弱的暖色）、木格 `#C9B79A`、深色地板 `#9C8A70`、墨灰 `#38363D`、柿色 `#E2643B`（唯一强调色）；光几乎全部来自纸面和光带，环境很暗；室外是夜里层叠的纸山和漂浮的灯笼。

**功能语言**
| 功能 | 样子 |
|---|---|
| Fixed 门 | 素纸厚框 + 墨色细线 |
| 可重配门 | 一圈**柿色折纸三角**（像折扇的边），自发光 |
| 膜：打开 / 封闭 / 离线 | 纯白强光 / 带对角折痕的纸 / 灰暗的纸 + 墨色虚线 |
| 门牌 | 挂在细线上的纸签 |
| 供电灯 / 电缆 | 门边的球形纸灯笼（亮 / 灭）/ 一根红线 |
| 箱子 / 托盘 / 压力板 | 带折痕的纸盒 / 木框 / 柿色折扇圆盘 |
| EXIT | 地上发光的纸灯圆盘 + 放射木条 |
| 安全带 / 轴心盘 | 一列柿色三角褶 / 柿色折扇圆盘 |

**工程**：着色器：半透明纸（背光透射 + 自发光的近似，**M**）、发丝线（现有描边改细、改灰，**S**）；kit：木格、纸褶天花板、纸灯笼、折扇（**S–M**，都是简单形体）；光照：几乎全靠自发光，最便宜。三角形：约 3 千。
**工作量**：**S–M**（三个里最便宜）。**风险**：画面整体很亮很白，S2 的暗端会不达标（和 §14 的 C 一样，需要用"最暗 3 %"的版本）；"打开的膜 = 白光"和"墙 = 发光的纸"亮度接近，需要靠形状（门框）和强度区分，要实测；纸的语言在旋转房间里最自然（灯笼本来就可以转）。

### 15.3 方向 3「ARCHIVE 档案馆」：机械图书馆、抽屉墙、铁桁架、黄铜机构

**建筑语法**（3 行）
- 墙是**家具**：3 m 以下是卡片目录抽屉格（每格 0.5 × 0.32 m，前面板、卡片、黄铜拉手都 ≤ 3 cm），3 m 以上是书架廊、黄铜栏杆和撑杆（碰不到的高度）。
- 顶是工业的：铁桁架（上下弦 + 斜杆）每 2.5 m 一榀，吊灯垂下来；地面是人字拼木。
- 机构外露：门、轴心盘、压力板都是看得懂的机械（齿轮、刻度盘、指针）；粗的墨线（Freestyle 1.6 px）+ 强明暗对比。

**材质 / 光**：胡桃木 `#3B2A20`、抽屉木 `#5A3E2B`、卡片 `#EDE3CC`、黄铜 `#C49A45`、铸铁 `#2E3236`、牛血红 `#6E2A2A`、琥珀灯 `#FFB347`；光来自一盏盏吊灯，暗角很深（明暗对照）；窗外是一个巨大的中庭，层层书架廊、铁桥、天光。

**功能语言**
| 功能 | 样子 |
|---|---|
| Fixed 门 | 带铆钉的铸铁门框 |
| 可重配门 | 黄铜门框，外沿一排**齿**，门楣上三个**亮着的琥珀刻度盘**，旁边一个齿轮（"一台可以操作的机器"） |
| 膜：打开 / 封闭 / 离线 | 暖光 / 铁卷帘 / 卷帘 + 黄黑警示条，刻度盘不亮 |
| 门牌 | 黄铜铭牌、牛血红字 |
| 供电灯 / 电缆 | 带铁笼的琥珀灯泡（亮 / 灭）/ 沿墙的黄铜导管 |
| 箱子 / 托盘 / 压力板 | 牛血红皮箱 + 黄铜箍 / 铁框 / 黄铜压力盘 + 刻度 + 指针 |
| EXIT | 地上发光的圆盘、黄铜外圈 + 放射刻度 |
| 安全带 / 轴心盘 | 牛血红 / 黄铜斜纹带 / 三圈同心黄铜齿轮环，中心是琥珀灯 |

**工程**：kit：抽屉格、书架廊、桁架、吊灯、齿轮、刻度盘、卷帘（**M–L**，件多，且抽屉格要做成实例化 / 合并网格，否则对象数爆掉：概念图里一个房间 1 747 个对象，约 2 万三角形，进引擎必须合并成每面一个网格）；着色器：金属（黄铜 / 铸铁）的简化高光 + 粗墨线（现有描边加粗、改深棕，**S**）；光照：多盏吊灯 + 明暗对比，要控制实时光数量（URP 前向每物体灯数有限，**M**）。
**工作量**：**M–L**。**风险**：暗——S2 的亮端可能不达标（需要用"最亮 3 %"的版本），在暗处读门的状态要靠琥珀刻度盘和膜的光；抽屉格是重复纹样，近看好看，远看可能噪（需要 LOD / 纹理化）。

### 15.4 比较与建议（由用户决定）

| | CLOISTER | LANTERN | ARCHIVE |
|---|---|---|---|
| 轮廓 | 拱、筒拱、门廊鼓座 | 平薄的纸面、手风琴褶顶 | 方格抽屉墙、桁架、齿轮 |
| 光 | 暖色斜阳、反射光 | 从墙里发光、几乎无影 | 吊灯、暗角、明暗对照 |
| 线 | 无线 | 发丝灰线 | 粗墨线 |
| 和第 1–2 章的反差 | 大（从"现代方盒子"到"古典石构"） | 大（从"实"到"虚"） | 大（从"空"到"满"） |
| 门状态在一眼内可读 | 好（朱红 + 发光金线 vs 素石） | 中（白光膜 vs 发光纸墙要实测） | 好（黄铜 + 琥珀刻度盘 vs 铸铁） |
| 工作量 | M–L | S–M | M–L |

我的倾向：**ARCHIVE** 的"墙是家具、门是机器"和这个游戏"操纵空间的装置"最贴，功能语言（齿轮、刻度盘、卷帘、警示条）几乎不用解释；**CLOISTER** 是最"漂亮"的一张，但旋转房间里拱的语言会断；**LANTERN** 最便宜，适合作为更后面的章节（例如"梦 / 纸"主题）。三者都可以做，选哪个由用户看图决定。

## 16. 第 3 章风格 Paper_v1「折纸」：引擎切片（S14，2026-11-07）

用户选定 D2 折纸（参考图 `img/ch3_paper/D2_paper_1.jpg` 内景、`D2_paper_2.jpg` 外景；任务书 `Chapter3_Paper_Direction.md`）。这里是**进了 Unity 的版本**：新风格 `Paper_v1`（`PaperLevelStyle`，一个新的 `ILevelStyle`），只由新沙盒 `Sandbox_Paper_01` 使用，不改任何现有关卡的输出。

### 16.1 切片内容与文件

- **沙盒** `Sandbox_Paper_01`：
  - H 房：Level 03 的 8 × 4 × 8 形状，有天花板，东窗；北墙 H_01 可重连（封闭）+ H_02 固定（连到 R）；西墙 H_03 可重连、断电，由西墙托盘里的压板供电；一个箱子，一个 EXIT。
  - R：8 m 旋转立方体（轴 X），R_01 固定 + R_02 可重连。
  - 关卡文件在本地 `AgentScripts/paper/` 验证通过，等共享工作区能编译后再放回 `Data/Levels/` 并在 `LevelStyles.json` 加一行（见 16.8）。
- **代码**：`Scripts/Editor/PaperLevelStyle.cs`（`PaperLevelStyle`、`PaperPartRenderer`、`PaperVista`）；`LevelPresentationBuilder.Create` 加一个分支；`PartMeshBuilder.Tri`（新增方法，不影响现有调用）；`ArtCapture -captureSet paper`。
- **着色器**（手写 HLSL / URP）：
  - `SHD_PaperFacet`：高调三档：冷蓝阴影 → 纸白 → 受光白。每个三角形按自己的法线受光，加纸纹和距离雾。
  - `SHD_PaperVellum`：半透明描图纸：边缘发光 + 菲涅尔，可选墨色点划线。
- **Blender kit**（`Tools/Blender/build_paper_kit.py` → `Art/Models/SM_Paper_*.fbx`）：橙色折纸门框条 `FoldBar`（两种橙色面，3 cm 折脊）、折角 `FoldFlap`、炭黑厚门框条 `SolidBar`、天花板折面砖 `Fold_A/B/C`（深 0.20–0.45 m）、墙顶折带 `WallFold`（深 0.25 m）、橙色褶皱轴盘 `Rosette`（2 cm）。原有 kit 模块一个都没动。
- **材质**：`MAT_Paper_*`，生成物，已在 .gitignore；体积配置 `ArtVolume_Profile_Paper_v1`（关掉描边）。

### 16.2 建筑语法

1. **一切是白色的薄折面**：墙、地、天花被切成随机的三角形面（约 1.15 m 一格，地面 1.4 m），几何上完全平（**0 cm 偏离碰撞面**），只是每个三角形的着色法线偏转 4–15°（地面 ≤ 9°），在三档光照里各落在不同的明暗上，读起来像折过的纸。
2. **真正的立体折面只在碰不到的地方**：天花板下挂折面砖（最低点 ≥ 3.55 m），墙顶 3.2–4.0 m 一圈锯齿折带，都只在不旋转的房间里；旋转立方体里只有平的面片和 ≤ 2 cm 的轴盘。
3. **门框是"折出来"的**：可重连门是一条折成三角的橙色纸带（两种橙色交替的面 + 门楣两端的折角），固定门是厚重的炭黑方板；门框带宽 0.34 / 0.44 m 平贴在墙面上，穿过墙的厚度正好等于碰撞框，折脊 ≤ 3 cm。

### 16.3 材质与光

| 角色 | 颜色 |
|---|---|
| 纸白（墙 / 外壳） | `#F2F1EE` |
| 地面 | `#E3E5E8`，略深，做出地面 / 墙面的图底 |
| 天花 / 折面 | `#F7F7F5` |
| 冷阴影 | `#9FB2CC` |
| 炭黑 | `#383A3F`：固定门、托盘、门牌、灯壳 |
| 橙 | `#F07A1E` / `#F7A564`：可重连门、轴盘、压板、电缆 |
| 描纸蓝 | `#7FAEEB`：已连接的膜 |
| EXIT 蓝 | `#86ABDD` |
| 箱子 | `#8C9DB6` |
| 封闭灰 | `#8E9298` |
| 天空 | `#86AADB` → `#D6E4F4` |

光：一个高、软、偏冷白的太阳（强度 1.6，软阴影 0.75）；每间封闭房间一盏顶灯 + 一盏低处的"地面反光"点光（让天花板折面一面一面地亮）；平的冷色环境光。**没有描边**：体积配置关掉描边特性，边靠明暗。外景：浮在淡蓝天空里的白色开口立方体房间（34 个，最先几个对准窗外 ±25°），其中三分之一墙上有炭黑的固定门形，三分之一有灰色封闭板；外面三层小立方体，按距离消失进天光雾。

### 16.4 玩法标识（白底上的可读性是这个方向最大的风险）

| 功能 | 样子 |
|---|---|
| 固定门 | 炭黑厚方框（宽 0.44 m） |
| 可重连门 | 橙色折纸框，两种橙色交替的三角面 + 门楣折角 |
| 膜：已连接 | 发光的蓝色描纸（半透明，边缘亮） |
| 膜：封闭 | 平的灰板 |
| 膜：断电（新设计） | 暗灰描纸 + 炭黑点划线墨迹 |
| EXIT | 炭黑底座 + 蓝色发光面 + 炭黑字 |
| 安全带 / 轴盘 | 灰蓝带 `#9AA9BE` + 炭黑线 / 橙色褶皱圆盘 |
| 门牌 | 炭黑牌白字 |
| 供电灯 / 电缆 | 炭黑灯壳，亮 = 蓝白发光、灭 = 深灰 / 橙色细线 |
| 箱子 / 托盘 / 压板 | 冷灰蓝面 + 炭黑棱 / 炭黑框 / 橙色板 |

**可读性实测**（`Tools/ArtAudit/legibility.py`，阈值在测之前定好：中位色 ΔE00 ≥ 20 = 一眼可见，10–20 = 弱，< 10 = 不行）。

方法：同一机位再渲染一张把该物体隐藏的图，变化的像素就是物体本身，隐藏图里同位置是它背后的东西。膜例外：隐藏膜以后看到的是门洞外的天空 / 隔壁房间，不是玩家拿来比较的东西，所以膜改为和**门洞外圈 24 px**（门框 + 墙）比。这个外圈包含门框颜色，会抬高橙框门的 ΔE，读数时请记住。

| 轮次 | PASS / WEAK / FAIL | 改了什么 |
|---|---|---|
| 1 | 18 / 1 / 7 | 失败项：箱子（浅蓝面 ΔE 7）、EXIT（白色发光在白底上 ΔE 6）、已连接的膜（白光 ΔE 6.5）、托盘（白框 ΔE 8）；安全带弱（12.9） |
| 2 | 22 / 3 / 1 | 箱子面压暗、EXIT 改中蓝发光、膜改蓝色描纸、托盘改炭黑、安全带压暗、橙框两色面 |
| 3 | 25 / 1 / 0 | 箱子再压一档、膜更不透明（只剩出生机位里的已连接膜 17.3 弱） |
| 4（最终） | **26 / 0 / 0** | 天空加深（膜按旧算法因此变弱）→ 膜改为和门洞外圈比；外景前几个房间对准窗外 |

结论：**白底白物体的问题靠"明度结构"解决了**：所有要读的东西要么是炭黑（深，ΔL 50–70），要么是橙（色相，ΔE 30–37），要么是比纸暗一档的冷蓝灰（箱子、安全带、EXIT，ΔL 25–27）；没有一样功能物体是纸白的。代价是"全白"的纯度：参考图里只有一个橙色框和一个炭黑框，切片里有更多炭黑和灰蓝的东西。

### 16.5 S2–S4（与 §14 一样如实记录）

| 机位 | S2 p10 / p90 | S2（标准） | S2（高调版：最暗 3 % ≤ 最深色 + 10） | S3 色板 | S4 |
|---|---|---|---|---|---|
| ① H 出生 | 24.0 / 95.1 | PASS | PASS（p3 22.6） | 100 % | 不适用（无描边） |
| ② R 45° | 67.6 / 94.4 | FAIL | FAIL（p3 59.9） | 100 % | 不适用 |
| ③ 门墙 | 56.6 / 95.4 | FAIL | PASS（p3 24.0） | 100 % | 不适用 |
| ④ 窗景 | 82.7 / 95.4 | FAIL | FAIL（p3 80.4） | 100 % | 不适用 |

（S2 阈值按本方向色板：最深 = 炭黑 L\* 24.4 → 暗端 ≤ 34.4；最浅 = 纸白 → 亮端 ≥ 87.2。）

- 高调风格本来就没有 10 % 的深色。旋转房间和窗景两个机位里几乎没有炭黑物体（只有门框一角、窗棂），连"最暗 3 %"也过不了。我的建议是：这个风格的 S2 改成"功能物体的可读性（16.4 的 ΔE ≥ 20）+ 亮端"，不再要求画面暗端。
- S4：这个风格不用描边（用户要求），线宽检查不适用；"边"由棱面明暗和 16.4 的对比度保证。

![](img/s14/S14paper_sheet.jpg)

截图：`Screenshots/S14paper_1_H_spawn.png`、`S14paper_2_R_mid_rotation.png`、`S14paper_3_door_wall.png`、`S14paper_4_window_vista.png`；联系图 `img/s14/S14paper_sheet.jpg`（下排是参考图）；可读性数据 `img/s14/S14paper_legibility.json`。

**不变量**：`LevelSceneFingerprint`（隔离副本，S11 定稿的输出 vs 加上 Paper_v1）：01–06、Prototype、MainMenu、5 个沙盒**逐字节一致**，只多出 `Sandbox_Paper_01` 一个新场景。

### 16.6 工作量与风险

- 本切片：kit 8 个模块、2 个着色器、1 个风格类，约 1 人日（AI）。做成一整章还需要：
  - 舱口（天花 / 地面门）的折纸门框：现在是平板占位；
  - 侧躺 / 倒立墙门的门框修正（沿用 `FixRotatedDoorFrames`，未测）；
  - 外部单元 / 门房 / 小路的折纸版；
  - 递归膜的折纸配色；
  - UI 主题；
  - 更多折面变体（避免重复感）。
  估 **M**。
- 风险：
  - (1) 高调画面里任何新加的功能物体都要按 16.4 的明度结构来，否则会"消失"。
  - (2) 墙面三角形的明暗来自法线偏转，旋转房间转动时各面会整体换档（和 Art_v2 的"按世界朝向分面"同类），需要看闪烁。
  - (3) 半透明的膜要排序；透过膜看另一个膜时可能有顺序问题，未测。
  - (4) 每间可见三角数：H 房 2 394、R 房 2 118，整个场景 16 644，远低于 6 万。

### 16.7 参考图里没有保留下来的东西（实话）

- **倾斜的折面地面**：参考图里地面是起伏的棱面；引擎里地面必须平（±3 cm 规则），只能用着色法线和颜色画出"折痕"，近看能看出是平的。
- **门框的大幅折出**：参考图里橙框向房间里折出几十厘米，炭黑框是很厚的立体框；切片里都在 3 cm 以内，厚度感来自宽度和颜色，不来自深度。
- **墙面的大三角折面**：参考图里墙也是深浅很大的立体折面；切片里墙只有 3 m 以上一圈折带是真的立体，下面是平的。
- **透过已连接门看到的另一个世界**（参考图左门里是另一组房间）：切片里已连接的膜是蓝色描纸，不是透明窗；这和游戏"门不是传送门渲染"的规则一致（GDD 11.1 不做实时 Portal）。
- **外景的密度**：参考图里浮空房间又大又近、成片；切片里窗外是几个对准窗的大房间（8–18 m，离房间 18–70 m）加远处三层小立方体，比参考图稀，而且房间都是简单的开口盒子，没有参考图那种层层嵌套的开口。
- **柔和的全局光**（参考图的阴影有反光、渐变）：切片是三档量化的平涂光，没有反射光。
- **纸的质感**（纤维、边缘的毛边）：只有很淡的程序噪声。

### 16.8 精致度提升 M1 / M2（S14 续，2026-11-07）

用户对切片的评价："方向对，精致度只有参考图的十分之一"。按里程碑推进，每步出图对照（`img/s14/m1/`、`img/s14/m2/`）：

| 里程碑 | 做了什么 | 可读性 |
|---|---|---|
| M1 光与材质 | 暖主光 + 冷天光补光（wrap）、平滑明暗过渡代替硬色阶；房间解析 AO（uv2/uv3）+ URP SSAO（独立渲染器 `PC_Renderer_Paper`，只有纸风格相机用）；柔和折痕线、纸纤维；天窗与暖色日斑；冷影暖高光调色 | 25 PASS / 1 WEAK |
| M2 浮雕与烘焙 | **墙面真实折面**：朝房间一面的顶点向墙内凹（≤ 9 cm，碰撞面之后），按真实法线受光；**天花拱顶**（`PaperVault`）：墙边 3.25 m 起斜向上收到抬高的天窗（屋面以上 0.95 m），双面、投影；**门洞折边**：三根门框条重建为一体的折叠门洞——门洞内侧贴面（消除原来橙框与门洞之间的白缝）、门框碰撞面上的唇（+5 cm，正好在碰撞面上）、向墙内 11 cm 的台阶、两段折面斜坡回到墙面（三色：底色 / 门洞亮面 / 斜坡暗面）；**逐顶点烘焙一次反弹光**（`PaperBake`，见下） | 26 / 26 PASS |

**烘焙间接光（M2 的 A/B，lead 要求评估）**：选了最便宜的方案——生成时在临时预览物理场景里（临时 MeshCollider，关卡场景不加任何碰撞体）对不旋转房间的每个纸面顶点打 160 条余弦分布射线：出房间 = 天空色，打到表面 = 该处反照率 × 到达的光（阳光带阴影射线、房间灯带遮挡射线、一点多次反弹底）。结果写进顶点色（uv2.w = 2 标记），整关归一到平均 0.3、白平衡（只保留局部色偏：暖色日斑反弹、门框旁的橙），再以 1.6 次幂拉开明暗。可旋转房间保持解析 AO（它们的光都在房间内部，转了也对）。
- 成本：Sandbox_Paper_01 4340 顶点（3596 个不重复），烘焙 < 1 s，内存 = 每顶点 16 字节（约 70 KB），零贴图、零项目设置改动、不占 uv1（折痕重心坐标在用）。对比：Unity 光照贴图 / APV 要改着色器、改光照 UV、每关烘焙分钟级、贴图几 MB，APV 还要改全工程的光照探针系统。
- 收益：中等，不是质变。值落在对的地方（拱顶变暗、逆光的窗墙变暗、日斑附近的地面更亮、墙角暗），整体从"乳白"变成中性浅灰；但面与面之间的明暗反差仍然远不如参考图——那主要是着色器明暗映射太软、环境光太满，下一步调。`NULLSPACE_PAPER_NOBAKE=1` 可生成不烘焙的版本做对照（`img/s14/m2/M2_bake_AB.jpg`，右侧是加对比度和改色之前的烘焙）。
- 局限：逐顶点，三角面大（墙 1.3 m、地 2.4 m），所以只有大尺度渐变；接缝处的接触阴影靠 SSAO + 解析 AO。

**为了可读性改的颜色**（M2 墙面变成中灰后，蓝 / 灰的玩法物件对比下降到 20/26）：封闭膜 62666E、箱子 667A99、EXIT 蓝 6E9BE0、已连接膜 4A8FEF（不透明度 0.88），电缆改成炭黑（橙色门洞斜坡上看不见橙线）。

**不变量**：现有场景指纹逐字节不变；Sandbox_Paper_01 只有 31 行外观变化、0 行 Collision；所有深浮雕要么在墙 / 板碰撞面之后，要么在 3 m 以上；门框唇正好在门框碰撞面上。

**实话：还差什么（M2 之后）**
1. 面与面的明暗反差：参考图的拱顶是大块白面和灰面交替，我们的仍然很淡。原因是着色器的软映射 + 过满的环境光，不是几何。
2. 门框仍是"规整的矩形折边"；参考图的橙框本身是斜着折、不对称、比门洞宽很多的一条厚纸带。
3. 墙面浮雕只有 9 cm、单元 1.3 m，远看几乎平；参考图的墙在墙角有大的竖向折面。
4. 窗景：稀疏、过曝（M3）；膜：不透明纯色（M4）；可旋转的立方体房间没有任何浮雕（只能 ≤ 3 cm，旋转后墙会变成地面）。

### 16.9 M2b：把深度和明暗放大（2026-11-07）

lead + 用户看 M2：“和 M1 几乎看不出区别；9 cm / 11 cm 的深度远看不见；参考图靠的是 1 m 量级的深度和面与面之间明显的明暗台阶”。M2b（`img/s14/m2b/M2b_compare.jpg`，列：M2 | M2b | 最接近的参考裁切；新增正上方仰视拱顶的镜头）：

- **拱顶**：可见天花不再贴 4 m 的碰撞天花。碰撞板保留，渲染器只留屋面和边（无底面）；拱顶从墙上 3.05 m 起，升到碰撞天花以上 2.6 m（受上方邻居间距限制），四圈：墙边、错开半格且高低交替、反相位、天窗口，再加 0.7 m 天窗竖井。8 m 房间每边 3 个大三角面。
- **墙**：竖向 V 形窄缝（开口 0.42 m，比 0.7 m 的胶囊窄；深 0.3–1.0 m，进墙里，可超出墙厚）和墙角斜向折袋（每面 0.55 m）。深度受邻居间距限制：一侧离别的房间不到 1 m 时，不超出自身墙厚（Level 01 那种紧挨的布局不会出现深凹）。门 / 窗 / 墙上固定物附近不开缝。
- **门框**：三根门框条重建成一条宽、不对称、斜靠进墙的厚纸带：一侧 0.6 m、另一侧 0.32 m、顶 0.5 m（每扇门按 id 镜像），进墙 0.15–0.42 m（宽的一侧和顶部更深），纸带在 42% 处折一次（再深 5 cm），外缘有一条暗色的纸厚边；唯一面向碰撞的部分仍是门框碰撞面上的唇（0 cm 偏差）。三种橙（底色 / 亮 / 暗）。
- **明暗结构**：明暗映射改为"典型室内光（≈ 0.3）落在冷影色到纸白的三分之一处"（_BandMid 0.45、_BandHigh 1.2），冷影色加深到 8A9BB6，墙的阴影量 0.92；方向性天光补光 0.95（几乎水平，面朝向不同明暗就不同）；烘焙对比度指数 2.0；地面阴影量 0.4（地面比墙亮）。实测（镜头 3）：墙中位 L* 70（10–90 分位 65–77），地面 81，拱顶 61（59–81，M2 是 74–82）。
- **可读性重新调色**（墙变中灰后又掉到 17/26）：封闭膜 3A3E45（接近炭黑）、已连接膜 3478F0（不透明度 0.94）、离线膜 63676F、安全带 5872A2（偏蓝）+ 浅色带线 EEF0F3、EXIT 5B8FE6、地面更亮。结果 26/26。
- **性能**（Release，1920×1080，Apple M3，出生点 Room_H 约 30 s）：vSync 开平均 60.0 fps、1% low 56.7、无尖峰；vSync 关平均 201 fps，20 个 26–40 ms 尖峰全部在开头 1.8–4.6 s（首次着色器编译），之后没有。三角形：Room_H 1726、Room_R 1810（预算每房间约 6 万）。旋转中的房间没测（沙盒没有 autoplay，玩法代码我不能改）。
- **不变量**：现有场景指纹逐字节不变，Sandbox_Paper_01 32 行外观变化、0 行 Collision；EditMode 2684/2684；PlayMode 191/192，唯一失败是 Level 05 主解（Issue #33 的偶发，Level 05 场景指纹未变）。

**实话：M2b 之后还差什么**
1. 拱顶有深度了，但除了被天窗阳光照到的几块，其余面仍是相近的灰蓝；参考图的大白面 / 灰面交替来自从天窗进来的柔和光照到朝向不同的面。我们的光源组合（小天窗 + 补光方向 + 逐顶点烘焙）给不出这么强的交替。下一步考虑：在天窗竖井里放一个面光源近似（几盏低强度无阴影点光，或烘焙时把天窗当面光源多采样）。
2. 墙上的深缝在这个沙盒里只开出 2 道（门、窗、门框带、托盘占掉了大部分墙），所以墙远看仍像带斜面的平板。需要更大的墙面或更少的开口才能体现。
3. 门框带是矩形外轮廓（只靠深度变化和不对称宽度显得"斜"）；参考图的橙带外轮廓本身是斜的梯形。
4. 整体色调偏冷偏蓝；参考图是暖白纸 + 冷影。冷影加深之后暖色只剩日斑。

## 17. Step 1 quick wins（第 1 章 Art_v2，2026-11-10）

三件事：抗锯齿、日斑阴影边、主菜单 3D 背景。图：`Screenshots/step1/`（主工程拷贝在 `Screenshots/step1_art/`），总表 `step1_art_before_after.jpg`，200% 裁切 `crop_*.png`。前后图来自 `ArtCapture -captureSet step1`（同一组固定机位，1920 × 1080）。

### 17.1 抗锯齿：SMAA High（相机后处理）

- 选择：**SMAA，质量 High**，设在 Art 风格的玩家相机（`ArtLevelStyle.ConfigureAntialiasing`，Decorate 里调用）和主菜单相机上。`PC_RPAsset` 不动（MSAA 仍关）。
- 为什么不是 MSAA：描边是全屏逐像素的后处理（深度 + 法线二阶差分，`step` 二值），MSAA 只对几何边缘多采样，描边本身仍是锯齿；而且描边遮罩目标是单采样，开 MSAA 还要改遮罩与深度附件。SMAA 在描边合成之后做，几何边和 2 px Navy 描边一起平滑；没有历史帧，旋转房间和穿门淡入淡出不拖影（所以不用 TAA）。FXAA 会把大面平涂的边缘糊掉，不选。
- 范围：只有 Art_v1 / Art_v2 关卡和主菜单。Greybox（目前第 2、3 章的关卡）与 Paper_v1（已认可的外观）不变：它们的相机不经过 Art 风格代码；Greybox 要开只需在 `GreyboxLevelStyle` 加同一行（`LevelPresentationBuilder.cs`，不在本线的修改范围）。
- `ArtCapture` 的离屏相机现在复制玩家相机的 AA 设置，截图与游戏一致。

### 17.2 日斑阴影边：去掉"鲑鱼色光晕"

- 根因：`SHD_Stylized_Flat` 把 PCF 软阴影的衰减（0→1 的半影斜坡，7×7 tent）直接乘进光能量，再量化成三档（暗 / 中 / 亮）。半影里的能量必然穿过"中档"阈值，于是每块日斑外面都围一圈中档颜色（地面上是深鲑鱼色）；这一圈的宽度等于半影里能量落在两个阈值之间的那段，半影尾部正是阴影贴图纹素台阶最明显的地方，所以边缘呈锯齿 / 波浪。
- 修复（只改着色器，不动阴影设置）：
  1. 每盏灯的阴影先做 **crisp cut**：`smoothstep(0.42, 0.58, shadowAttenuation)`。0.5 等值线最接近真实阴影边，也最稳定；斜坡约为半影的 1/6（近处 1–2 px，远处亚像素，交给 SMAA）。
  2. **按边缘分两次量化**：完全受光 / 完全在影的灯正常累加；阴影边正好穿过当前像素的灯只计入"高"能量，像素颜色 = `lerp(Band(低能量), Band(高能量), 覆盖率)`。边缘像素在两档颜色之间混合，不会再经过中间档，也就没有光晕。适用于太阳和所有附加灯（窗光聚光灯、旋转房间灯）。
  3. 试过但没采用：用 `fwidth` 求斜坡宽度（2×2 像素块的导数让长直边出现小锯齿）；只在半影里多做 4 次 URP 软阴影查找来放宽滤波（纹素级的毛边变成更大的软鼓包，更难看）。
- 稳定性：`seq/shadow_*.png`（24 帧慢速平移，1280 × 720）逐帧形状一致，没有爬行 / 闪烁（阴影级联本身是稳定拟合）。
- 附带变化：Level 01 走廊右侧地面原来那几道由窗光聚光灯半影形成的鲑鱼色短划线消失了（它们本身就是同一种光晕）。

### 17.3 主菜单 3D 背景

- `Editor/ArtMenuBackdrop.cs`（`GenerateMainMenu` 只加一行调用）：用关卡 JSON 语法写的两间房（不在 `Data/Levels`，生成时同样经过 `LevelLayout` 校验），用关卡同一套房间生成器 + Art 零件渲染器建出来：8 × 4 × 12 m 的大厅（Art_v2 格栅玻璃天窗，地面和墙上是天窗格的日光条纹；北墙一扇已连接的发光门 M-01；西墙 5 m 宽大窗），窗外 13 m 处悬着一个 4 m 可旋转立方体（红框门、安全带），绕水平 Z 轴 3°/s 慢慢翻转——ROTATE 这个动词本身做主题。之后删掉所有碰撞体和 NullSpace 组件，菜单场景里只有渲染器、一盏带阴影的太阳和 Art 体积（描边、无色调映射）。没有房间灯和窗光聚光灯（为了便宜）。外景 vista 关闭（近处的楼块会把窗外的立方体挡住）。
- `Rendering/MenuCameraDrift.cs`：相机位姿是时间的纯函数——48 s 一个来回的慢推轨（±0.45 m x、±0.7 m z），加上 23/29/31/37 s 周期互质的小幅位置 / 偏航（±2.5°）/ 俯仰（±0.8°）摆动，不会看出循环；用 unscaled time。设置里的"镜头晃动"（`GameSettings.ViewBobScale`）= 0 时相机静止（立方体仍转）。
- 文字可读性：`ThemeMenu.uss` 给菜单根节点加一张生成的椭圆 Navy 遮罩图（`Art/Textures/TEX_MenuScrim.png`，中心 60% 透明度），标题加 Navy 文字阴影。根节点原来的不透明 Navy 来自 `MainMenu.uxml` 里挂的 `LevelFlow.uss`——UXML 上挂的样式表无论选择器多具体都压过主题样式表，所以 16% 的 Navy 薄纱由 `Rendering/MenuBackdropVeil.cs`（在菜单相机上）以内联样式设置；没有背景的菜单仍是不透明 Navy。
- 开发副标题（"VERTICAL SLICE - GREYBOX"）用 `#menu-subtitle { display: none; }` 隐藏，没有替换文案（等用户定）。字符串表那行没改：`UiStringsTests` 要求每行中英都非空。

### 17.3b 菜单构图第二轮（menu2，lead 反馈：标题压在象牙色墙上读不清、按钮挡住立方体和发光门、椭圆遮罩像墙上的污渍）

- 去掉椭圆遮罩（`TEX_MenuScrim.png` 删除）。改成"建筑上的暗面"：大厅东墙刷成暗色的黄昏紫灰装饰墙（`MAT_Art_Wall_Feature_Dusk`，Navy 向 Salmon 拉 30%，照常分档着色；`ArtLevelStyle.FeatureWall`），菜单列放在它上面。
- 布局：标题 + 按钮列（以及章节列表 / 关卡列表）离开中心，左缘在宽度 63% 处、左对齐。`LevelFlow.uss` 挂在 `MainMenu.uxml` 上，压过主题样式表，所以由 `Rendering/MenuBackdropLayout.cs`（原 MenuBackdropVeil，在菜单相机上）用内联样式设置：根节点 align-items flex-start + padding-left 63% + 16% Navy 薄纱，标题文字左对齐。设置界面打开时把标题隐藏（设置面板是居中的遮罩层，标题会从旁边露出来）。没有背景的菜单仍是原来的居中不透明样式。没有改 LevelFlow.uss / MainMenu.uxml / MainMenuView。
- 镜头：眼睛 (3.3, 1.7, −5.2)、偏航 −8°、推轨 (−0.2, 0.04, 0.6)；西墙大窗移到 offset 3，立方体沿新视线放到 (−13, 0.4, 13.1)。整个 48 s 路径上，左边三分之二里始终能看到窗外翻转的立方体和发光门 M-01，菜单列始终落在暗墙上。
- 标题对比度（WCAG，象牙色 vs 标题框内非文字像素的 95 分位亮度，Play 模式 1920 × 1080，开局后 4 / 14 / 24 / 34 / 44 s 五帧）：7.8 / 6.5 / 5.5 / 6.5 / 7.3（背景中位亮度 0.024）。99 分位那一档恒为 0.438，是文字自身的抗锯齿边缘像素，不随帧变化。
- 子界面（`Screenshots/step1/menu2/`）：章节列表、关卡列表（两行行项在编辑器存档没有成绩时只显示一行）、设置都在背景上截了图，都可读。翼选择界面不在主菜单里（它是关卡 HUD 里的 WingSelect），所以没有背景问题，本轮没截。

### 17.4 帧时间

构建内 `FrameTimeProbe`（`-frametimes -novsync`，Release，Apple M3，2880 × 1864 原生全屏，每次 25 s，取第 5 s 起每秒平均的均值）。注意：测量时主工程和另一个 worktree 各有一个 Unity Editor 在运行并占用 GPU，同一配置重复测量的离散度约 ±1.5 ms，所以只信交替进行的多轮结果。"前" = 主工程里 dd4b6c6 的构建。

| 场景 | 前 | 后 |
|---|---|---|
| 主菜单，vSync 关 | 2.1 ms（纯 Navy 平面） | 13.1 ms（≈ 76 fps） |
| 主菜单，vSync 开 | — | 60 / 60 帧每秒，最长帧 17.6 ms，无尖峰 |
| Prototype_01 出生点，3 轮交替（前 / 后无 AA / 后 SMAA） | 14.8 / 15.6 / 15.0 | 14.9 / 16.1 / 15.6 ； 16.7 / 14.7 / 14.4 |

结论：SMAA + 着色器改动的开销在测量噪声以内（< ~1 ms）；菜单在原生分辨率下比 16.7 ms 预算还有约 3.6 ms 余量。新增 `-aa none|fxaa|smaa-low|smaa-medium|smaa-high`（FrameTimeProbe）可在同一构建里切换 AA 做对比。Editor 里的离屏计时（`-capturePerf`）在多 Editor 共用 GPU 时噪声太大，只作参考。

### 17.5 实话：还不够好的地方

1. 阴影边：光晕没了，但长直边上仍能看到阴影贴图纹素级的细小毛边（近处约 1 cm）。根治要提高主光阴影分辨率（4096）或减少级联，这是全局设置，会让 Paper_v1 的软阴影变硬，本轮没动。
2. 墙面浮雕 / 门框周边在远处或掠射角下的描边呈虚线状断续（深度二阶差分在浅浮雕上时有时无）。这是描边算法的问题，AA 解决不了；菜单画面右侧门框周围最明显。
3. 菜单：天花格栅占了画面上部近一半，标题压在格栅上，靠遮罩和文字阴影保证可读，构图上偏"忙"；立方体外表面颜色偏浅，远看和天空对比不够强。菜单 13 ms 的成本主要是全屏的平涂着色 + 4 级联阴影 + 描边 + SMAA，M3 Air 长时间被动散热降频后余量会变小，没有做长时间测试。
4. Greybox 关卡（第 2、3 章当前所有关卡）仍无抗锯齿。

### 17.6 不变量与测试

- 场景指纹（`LevelSceneFingerprint`，前后各 41 个场景）：所有场景的 `Collision/` 行逐字节不变；除 MainMenu（新背景，81 行）外所有场景的指纹完全不变（AA 和着色器改动不进指纹）。
- `Tools/verify.sh smoke`：EditMode 3068/3068（含新的 `MenuBackdropTests` 3 项、`PresentationContractTests`），PlayMode 冒烟 104/104；载入主菜单的 PlayMode 类（LevelFlow / ChaptersV2 / Chapters / Settings / Language / AmbientMood）22/22。
- Release 构建成功、0 错误；构建内主菜单与 Prototype_01 都跑过 `-frametimes`。

### 17.7 无缝穿门的透视膜：刷新策略（step 2，2026-11-11）

- 背景：Art_v2 的已连接膜显示对面房间，图像来自在对面门的中心面、眼高处拍的立方体贴图（`Rendering/MembraneThroughView.cs`，PartnerDoor 模式）。原来开局在淡入下一次拍全，之后**每帧只渲一个面**，六个面拍完才整张换上。由此有两个问题：① CONNECT 后新连上的膜在六帧里没有贴图，显示普通发光膜（前面若有别的立方体正在拍，要等更久）；② 对面房间的箱子只在**停下来**（两次相隔 0.25 s 的位置签名相同）之后才触发重拍，所以箱子移动时膜里的箱子不动，停下后再跳过去。
- ① 修复：玩家所在房间的膜在本帧变成"已连接 / 可通过"且还没有任何立方体时，**同一帧整张拍完**（六个面），每帧最多一张，这一帧不再推进逐面拍摄；穿门遮罩（Transitioning）期间不做。对面那一端的膜（邻接房间、半尺寸）仍走逐面拍摄。
- ② 修复：每帧比较所有 `MovableBody` 的位姿；有箱子在动时，在玩家房间里**主相机看得到的、最近的那张膜**对应的对面房间里，只重渲箱子（旧位置 + 新位置的包围球）覆盖到的立方体面，直接写进正在显示的立方体（再生成 mip）。箱子覆盖到的面在**它移动的那一帧全部重渲**（2026-11-11 改：原来每帧最多 2 个面，箱子跨 3 个面时第三个面晚一帧，箱子沿立方体面的交界被切开错位，见 `Screenshots/step2/box_film_BA_oblique.jpg`）；箱子停下后不再渲。若这张立方体正好在逐面重拍，就渲进那张拍摄中的临时贴图，换上时不会退回旧位置。其他膜（邻接房间、看不见的膜）仍在箱子停下后整张重拍。无图形设备（`-nographics`）时不做这一步。
- 成本：箱子移动期间每帧 1–3 次额外的单面渲染（箱子在拍摄点自身半径内时 6 次）；CONNECT 那一帧一次 6 面（与开局同一条路径）。原生分辨率下推箱子时的帧时尚未实测。单面 1024² 约是原生 2880 × 1864 主画面像素的 1/5。
- 测试：EditMode `ThroughViewFaceMaskTests`（包围球 → 立方体面，不会漏面）；PlayMode `SeamlessTraversalPlayTests.ArtThroughView_NewlyConnectedFilm_ShowsPartnerFromTheConnectFrame`（CONNECT 后下一次 LateUpdate 膜已有画面、只整拍一次）、`ArtThroughView_MovingBoxBehindTheFilm_IsRefreshedWithinBudget`（箱子移动时 A_01 的立方体被重渲、每帧不超预算、停下后不再渲）。

## 18. Step 2：Art_v2 烘焙光照与 06 结尾城市（2026-11-11）

### 18.1 烘焙光照（2A，用户在 G1 选了路线 b：Blender 光照贴图）

目标：建筑语言不变，只加柔和的间接光和遮蔽（墙角、门框窗框下变暗，靠近受光地面的墙带一点暖色）。太阳和灯的直接光仍是实时、分色阶的。

管线（`Editor/ArtBake.cs` + `Tools/Blender/art_bake/`）：

1. 生成场景时 `ArtBake.Apply`（`ArtLevelStyle.Decorate` 末尾）给每间非外景房的 Floor / Wall / Ceiling / FrameNavy 面做确定性的图块展开，写进网格的 uv2：按面的主轴平面投影、共享角点合并成块、稀疏块（环形、L 形、格栅）贪心重长成紧凑小块（`SparseFill` 0.75）、同一纹素密度的货架式排布（2 纹素留边）。被面板盖住的底板面（3 cm 内有同向表面遮住 ≥ 80 %）不进图集。图集取满足每米 ≥ 12 纹素的最小尺寸（512² → 1024² → 2048²）。
2. 烘焙输入（目标面 + UV、全关卡不透明三角形按反照率分组、太阳、天空渐变、灯）算 `Hash128`。可旋转房只用壳自己的灯和自己的面（太阳、天空为 0），所以结果跟着壳转仍然正确。06 的结尾城市（`EndingCity`）不进烘焙输入。
3. `Tools/Blender/art_bake/bake_all.sh`：带 `NULLSPACE_ART_BAKE_EXPORT=<目录>` 跑一次生成器，导出所有"没有匹配烘焙"的房间；`bake_room.py`（Cycles 512 采样，漫反射直接 + 间接 减去 关掉天空后的直接光，OIDN 降噪，按房间均值归一）写 `Assets/_Project/Art/Baked/<关卡>/<房间>/{Light.exr, manifest.json}`。
4. 之后正常生成：哈希匹配的房间拿到每房间的材质副本（`MAT_…_Baked_<关卡>_<房间>`，关键字 `_BAKED_LIGHTMAP`）；不匹配的房间保持未烘焙外观并打一条 `[ArtBake] … STALE` 警告。**改了关卡 JSON、外观层几何或风格参数后要重跑 `bake_all.sh`**（只重烘过期的房间）。
   烘焙输入里的渲染器、灯、目标面按层级路径排序，路径相同的（同一关里两块文字相同的标牌）再按兄弟序号排（2026-11-11 修：原来没有第二键，这类关卡的哈希每次生成可能不同，烘焙时套时不套）。
5. `NULLSPACE_ART_BAKE_OFF=1`：生成时不套烘焙（出前后对比图、指纹对比用）。

着色器（`SHD_Stylized_Flat`）：烘焙值是相对照度（1 = 房间平均）。低于 1 → 向 `_ShadeTarget` 混（`_BakeShade` 0.62）；高于 1 → 向高光色混（`_BakeLift` 0.1）；明显偏暖的反弹光（(R−B)/亮度 > 0.15）→ 向 Peach 混（`_BakeWarm` 0.5）。阈值是为了不把整面阴影侧的墙染暖（第一轮没有阈值，冷暖对比被冲淡）。

规模：33 间房（9 关，外景格不烘），30 间 512²、3 间 1024²（01 的两间长廊、05 的 P 房），每米 13–24 纹素，EXR 共 26 MB，构建 149 → 169 MB。单间烘焙约半分钟（Apple GPU）。

密度的取舍（用户 2026-11-11 看三联图后选了小图版）：第一版每米 24–49 纹素（30 间 1024²、3 间 2048²），EXR 77 MB、构建 +62 MB；正常距离下两版分不出来，而第 2 章会走同一条管线，体积按房间数线性增长。窄墙板上放大能看到的轻微明暗斑块两版都有，不是密度造成的（未处理）。

验证：烘焙关 / 开两套场景指纹，41 个场景的 `Collision/` 行逐字节相同；只有 9 个 Art_v2 关卡的指纹有差别（材质名和网格顶点数）。对比图在 `Screenshots/step2/rollout2/`（每关出生点 + 每间房两个对角机位）。

### 18.2 可旋转立方体内部（2B）：取消

用户 2026-11-11：六个面长得一样不是问题，玩家靠面上的门和装置分辨朝向。不做。

### 18.3 06 结尾城市（2C，用户确认了概念方向和第一版）

`Editor/ArtEndingCity.cs`，只在关卡有外景建筑方案时生成（`Level_06_Outside`），挂在 `Vista/EndingCity` 下，其他关卡的窗外景色不变：

- 建筑脚下的广场（两圈铺装线）和沿后拉方向的引道（带枕条）。
- 街区：44 m 网格、12 m 街道，每 6 列 / 7 行一条大街，一成是小广场，其余是 1 / 2 / 4 栋矮楼（4–17 m）。
- 天际线：64 个候选位上的三段退台塔楼（带楼板线、女儿墙、塔冠），避开广场、引道、镜头通道和已有的 vista 楼。06 的最外圈 vista 楼也加了楼板线。
- 投影：每个体块的平面轮廓沿背光方向按 高度 / tan(太阳高度角) 扫出，平铺在地面上（不用实时阴影）。太阳沿用关卡设置。
- 远景雾：`SHD_Stylized_Flat` 关键字 `_DISTANCE_HAZE`（`_HazeColor` = 天空的地平线色 Salmon，380 m 起、1500 m 满），只开在 06 的城市和 vista 材质（`MAT_Art_City_*`）上；地面延伸到远裁剪面之外，所以看不到地面的尽头。

只有渲染器，没有碰撞体；镜头路径和时长没动。概念稿脚本：`Tools/Blender/concepts/ending_exterior_concept.py`。

## 19. Step 2D：会动的东西与每关识别（2026-11-11）

引擎内样张与结论（图在 `Screenshots/step2/2d_motion/`、`2d_feature/`、`2d_cable/`，概念脚本在 `Screenshots/step2/2d_concept_src/`）：

| 项 | 结论 |
|---|---|
| 线缆供电脉动 | **已做**。`SHD_CablePulse`（加色叠加，uv.x = 沿线距离，亮划从压板走向它供电的门）+ `Rendering/CablePulse`（只读压板状态，压下时显示）；`ArtObjects.BuildCable` 在线缆下生成 `PowerCablePulse_<压板>`。不进烘焙输入（透明队列），烘焙没有过期 |
| 膜的流动 | 不做（用户：现在的膜已经足够） |
| 阳光里的灰尘 | 不做：高亮度色板上加亮的微粒只在阴影墙和 Navy 框前看得见 |
| D1 墙面关卡号 | **已做，方案 A**（用户 2026-11-11 选定：黄昏色数字直接刷在象牙色墙上，不加色块）。`Editor/ArtLevelNumeral.cs`：自带一套斜接笔画的大号数字（0–9、A B C F T；标牌字形库放大到 1.7 m 后接头是锯齿状的，不用）；位置写在 `Data/Styles/LevelNumerals.json`（房间、墙、沿墙偏移、文字、字高），不进关卡 JSON。物体 `Geometry/LevelNumeral`，离墙 3 cm，无碰撞、不投影、不进烘焙输入（所以不用重烘）。第 1 章 8 关已配：01 / 02 / 04 / 05 / B2 出生点第一眼可见；03 / 06 / B1 出生点视野里没有够宽的空墙，放在身后的墙上。总图 `Screenshots/step2/2d_d1_final/D1_final_sheet.jpg`。新关卡要加一行并避开壁柱（8 m 空墙的壁柱在正中，6 m 墙同理；20 m 墙每 4 m 一根） |
| D2 头顶管廊 | 不做：只有抬头才看得到 |

附带：Art 标牌遇到字形库没有的字符（标点、换行、中文）时改用灰盒 TextMesh 标牌并打警告，不再让整次生成失败（第 2 章关卡经章节表走 Art_v2 后暴露的问题）。

