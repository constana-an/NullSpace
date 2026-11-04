# NULL SPACE — Vertical Slice v0.2 计划

| 字段 | 内容 |
|---|---|
| 目标 | GDD 11.2 Vertical Slice v0.2：完整约 15 分钟 Demo，六个关卡，基础美术和音效 |
| 进入条件 | 原型 v0.1 已通过验收和试玩（`Documentation/Playtest/Playtest_Results_v0.1.md`） |
| 关卡设计 | `Documentation/GDD/Levels_v0.2.md`（系统能力编号 SYS-xx 出自那里） |
| 日期 | 2026-11-04 起草 |
| Sprint 编号 | 接着原型的 Sprint 0–4，从 Sprint 5 开始 |

## 1. 已拍板的输入（2026-11-04）

| 项 | 决定 |
|---|---|
| 试玩反馈 | 核心玩法通过；**美术太粗糙**是首要问题 |
| 03 设计 | 瞭望间版（不需要新系统） |
| 05 设计 | 下落循环中空中重连 + 抛射（不用横向漂移） |
| 06 设计 | 加箱子 + 压力板给出口供电 |
| WALL 出口速度上限 | 6 → **8 m/s** |
| 推箱 | 沿房间轴向推动 |
| 美术与关卡 | **两个会话并行**，先做一个小的"风格接口" Sprint 把生成器拆成数据层和外观层 |
| UI 语言 | **中英双语**（设置里切换） |
| 声音 | 引入 **CC0** 素材库（来源记录到 `Documentation/ThirdPartyLicenses/`，下载前由你确认） |

## 2. 里程碑与依赖

```mermaid
flowchart LR
  S5[S5 风格接口<br/>生成器拆层] --> S6A[S6A 美术风格验证<br/>Prototype_01]
  S5 --> S6B[S6B 关卡流程 + 01–03]
  S6A -->|你拍板：风格达标| S7A[S7A 美术套件扩展<br/>舱口/装置/天空/UI 主题]
  S6B --> S7B[S7B 物体与供电系统<br/>SYS-10~17, 24, 27]
  S6B --> S7C[S7C 设置 + 中英双语<br/>SYS-04, 05]
  S7B --> S8B[S8B 关卡 04]
  S7C --> S8C[S8C 音频 CC0<br/>SYS-06]
  S8B --> S9B[S9B 递归系统 + 关卡 05<br/>SYS-20~26]
  S9B --> S10B[S10B 外部 + 结尾 + 关卡 06<br/>SYS-30~35]
  S7A --> S10A[S10A 外部建筑与结尾美术]
  S10A --> S11
  S10B --> S11[S11 整合：六关上美术 + 音频 + 打磨]
  S8C --> S11
  S11 --> S12[S12 VS 验收 + 外部试玩 + Windows]
```

| 里程碑 | 包含 | 完成的标志 |
|---|---|---|
| **M0 风格接口** | S5 | 生成器分成数据层 / 外观层，两条线可以同时开工 |
| **M1 风格达标 + 前三关** | S6A、S6B | 你确认 Prototype_01 的美术达标；01–03 灰盒可从主菜单连续玩通 |
| **M2 系统齐备** | S7A、S7B、S7C、S8B、S8C、S9B | 04、05 可玩；双语、设置、音频就位；美术套件覆盖全部部件 |
| **M3 内容完整** | S10A、S10B | 06 和结尾可玩；01 → 06 → 结尾全程灰盒或半美术可通关 |
| **M4 Vertical Slice** | S11、S12 | 六关全部上美术；外部试玩；验收清单（§6）全部通过 |

规模：S = 约 1 个工作会话，M = 2 个，L = 3 个（按 Sprint 0–4 的节奏估计，不是日历承诺）。

| Sprint | 线 | 规模 | 依赖 | 可以和谁并行 |
|---|---|---|---|---|
| S5 风格接口 | 共用 | S | — | 无（两条线都要等它） |
| S6A 美术风格验证 | A 美术 | L | S5 | S6B |
| S6B 关卡流程 + 01–03 | B 关卡 | M | S5 | S6A |
| S7A 美术套件扩展 | A | M | S6A 达标 | S7B、S7C、S8B |
| S7B 物体与供电系统 | B | L | S6B | S7A、S7C |
| S7C 设置 + 中英双语 | C UI/音频 | M | S6B（主菜单、暂停菜单已存在） | S7A、S7B |
| S8B 关卡 04 | B | S | S7B | S7A、S8C |
| S8C 音频 | C | M | S7C；你确认素材来源 | S8B、S9B |
| S9B 递归系统 + 关卡 05 | B | M | S8B（共用 `fixtures`、墙门 elevation） | S7A、S8C |
| S10A 外部建筑与结尾美术 | A | M | S7A | S10B（接口：`Room_O` 的几何零件表） |
| S10B 外部 + 结尾 + 关卡 06 | B | L | S9B；S7B 的箱子 / 供电 | S10A |
| S11 整合 | 共用 | L | S10A、S10B、S8C | — |
| S12 验收 + 试玩 | 共用 | M | S11 | — |

关键路径：S5 → S6B → S7B → S8B → S9B → S10B → S11 → S12。美术线（S6A → S7A → S10A）比关卡线短，有余量吸收一次风格返工。

## 3. 并行方案：美术风格验证与关卡 01–03 同时做

**结论：可以同时做**，前提是先用 S5 把场景生成器切成两层，并约定文件归属。

### 3.1 冲突点（现状）

| 冲突点 | 现状 | 为什么会冲突 |
|---|---|---|
| `Scripts/Editor/LevelSceneGenerator.cs` | 一个 441 行的类，同时负责房间、Socket、图运行时、灯光、材质、标牌、玩家 | 美术要改材质 / 灯光 / 模块件摆放，关卡要加 `abilities`、关卡流程对象，会改到同一批方法 |
| `Scripts/Rooms/GreyboxRoomBuilder.cs` | 直接为每个零件建 Cube 渲染器并挂材质 | 美术要把零件换成模块件网格 |
| `Scripts/Rooms/LevelLayout.cs` | JSON schema | 两边都可能加字段 |
| 生成物：`Scenes/*.unity`、`ProjectSettings/EditorBuildSettings.asset`、`Art/Materials/MAT_Greybox_*.mat`、`PF_Player.prefab` | 已入库，每次生成都会重写 | 两个分支各自重新生成，必然产生无法手工合并的 YAML 冲突 |
| `NullSpacePalette`、HUD 的 UXML / USS | 共用 | 美术改主题，关卡线加菜单 |

### 3.2 S5 风格接口（M0）要做的事

1. **生成器拆层**：
   - `LevelSceneGenerator`：只做编排（读 JSON → 调用两层 → 存场景 → Build Settings）。
   - `LevelGameplayBuilder`（关卡线所有）：房间壳层级、碰撞体、Socket、膜、RoomGraph / 旋转 / 穿门 / PuzzleDirector 运行时对象、`abilities`、目标、固定装置的碰撞。
   - `LevelPresentationBuilder`（美术线所有）：渲染器、材质、模块件网格、灯光、天空、后处理 Volume、标牌外观。
   - `GreyboxRoomBuilder` 改为只产出**零件表**（`GreyboxPart` 类型 + 位姿 + 尺寸 + 所属房间壳），碰撞体由零件表直接生成；渲染交给外观层的 `IPartRenderer`。默认实现 `GreyboxPartRenderer` 保持现在的外观，美术线新增 `ModulePartRenderer`。
   - **硬约束**：外观层不得创建、修改、删除碰撞体。所以美术改动不会影响任何玩法测试。
2. **风格选择不进关卡 JSON**：新增 `ScriptableObjects/SO_LevelStyle_*`（零件 → 渲染器 / 材质 / 灯光预设），由美术线维护的 `Data/Styles/LevelStyles.json`（levelId → style）指定，缺省 Greybox。关卡 JSON 只归关卡线。
   - *S5 实际实现*：风格是代码里注册的 `ILevelStyle`（`LevelPresentationBuilder.Create`，目前只有 `GreyboxLevelStyle`），`LevelStyles.json` 按 levelId 选名字。`SO_LevelStyle_*` 等美术线需要可调参数时再加。
3. **生成物不入库**：`Assets/_Project/Scenes/*.unity`（除 `.gitkeep`）、`EditorBuildSettings.asset`、生成的 `MAT_Greybox_*` 加入 `.gitignore`；`unity test` / `unity build` 之前固定先跑 `GenerateAllBatch`（BuildScript 已经会先生成）。`PF_Player` 和 `SO_Player_Default` 仍入库（后者是手调参数）。如果 PlayMode 测试对场景入库有硬依赖、改造风险过高，退路是"冲突一律以任一侧为准，合并提交里重新生成"。
4. **文件归属表**写进 CLAUDE.md（下表）。
5. 验收：重构后所有 EditMode / PlayMode 测试不改一行断言全部通过；`Prototype_01` 生成结果与重构前逐对象一致（对比零件数、碰撞体包围盒、材质名）；`-autoplay` PASS。

| 线 | 可以修改 | 只读 |
|---|---|---|
| A 美术 | `Art/**`、`Scripts/Rendering/**`（新建：Renderer Feature、天空、相位 / 递归膜着色）、`Editor/LevelPresentationBuilder.cs`、`Editor/ModuleImport*`、`Tools/Blender/**`、`ScriptableObjects/SO_LevelStyle_*`、`Data/Styles/**`、`UI/Theme*.uss`、`Settings/PC_Renderer.asset`、`Settings/*Volume*`、`NullSpacePalette.cs` | 关卡 JSON、玩法代码 |
| B 关卡 | `Data/Levels/**`（`Prototype_01.json` 在 S6 期间冻结）、`Scripts/{Core,Player,Spatial,Rooms,Puzzles}/**`、`Editor/LevelGameplayBuilder.cs`、`LevelLayout.cs`、`UI/*.uxml`、`Tests/**` | `Art/**`、外观层 |
| C UI / 音频 | `UI/**`（除 `Theme*.uss`）、`Audio/**`、`Scripts/UI/**`、`Scripts/Audio/**`（新建）、Localization 资产 | 其他 |

### 3.3 并行期间的工作方式

- 两个会话各用一个 git worktree（各自一份 `Library`，第一次导入先跑生成器，见 CLAUDE.md 已知坑）。同一台 M3 Air 上两个批处理 Unity 同时导入 / 构建会很慢：**测试和构建错峰**，长时间的导入放到另一条线写代码的时候。
- 每个 Sprint 结束：rebase 到 main → 本线测试全绿 → 合入 main；另一条线在下个 Sprint 开始时 rebase。合并冲突只可能出现在 CLAUDE.md、`Issues.md` 这类文档里。
- `LevelLayout.cs`（schema）只归关卡线；美术线需要的数据（例如某个零件要用特殊模块）通过 `SO_LevelStyle` 按零件类型 / 房间 ID 配置，不加 JSON 字段。
- 美术线在 S6A 只在 `Prototype_01` 上验证；关卡线在 S6B 只用默认 Greybox 风格。M1 合并后，01–03 自动获得新风格（风格表里加三行），这本身就是对"外观层与关卡数据解耦"的验证。

## 4. Sprint 6A — 美术风格验证（范围与"风格达标"标准）

### 4.1 目标

在**不改动任何玩法数据和碰撞**的前提下，把 `Prototype_01` 的三个房间做到 GDD 5.1 / 5.2 和附录 C 的方向，解决试玩结果 §2 列出的 A1–A8，并给出可以复用到六关的渲染管线、色板规则、灯光预设和 Blender 模块件。

### 4.2 范围

**渲染（手写 HLSL + URP Renderer Feature / Render Graph，不用 Shader Graph）**

| 资产 | 内容 |
|---|---|
| `SHD_Stylized_Flat` | URP Forward 不透明着色器：主光 + 附加光的 Lambert 量化为 2–3 级色阶，亮部 / 暗部颜色由材质指定（从色板取，暗部偏 Navy 蓝紫而不是变灰）；接收实时阴影（可旋转房间不能烘焙，v1.1 §1.7）；世界空间低频色差（C-10 "轻微色差"，幅度 ≤ 3 %）；支持 SRP Batcher；自发光通道给膜和灯 |
| `SHD_Stylized_Outline` + `OutlineRendererFeature` | 屏幕空间描边：深度 + 法线边缘检测，Navy 色；只描轮廓和折角（法线夹角阈值），共面接缝不描；按 Rendering Layer 排除（玻璃、HUD、膜）；1080p 下 1.5–2 px，随分辨率缩放，远处变细 |
| `SHD_Glass` 更新 | 窗外天空可见；玻璃加一道 Ivory 斜向高光，避免"灰框"感（A5） |
| `SHD_Sky` | 天空盒：Peach → Salmon → 低处 Navy 的垂直渐变、平涂太阳、两层平涂云。所有窗外和 06 共用（SYS-31 的第一版） |
| 后处理 Volume | 色调映射保持色板不偏（Neutral 或关闭，以截图验收为准）、轻暗角；不用大范围 Bloom |

**色板与灯光**

| 项 | 规则 |
|---|---|
| 面的配色 | 墙 Ivory、地 Salmon、天花板 Ivory 暗一级、门框 / 窗框 / 踢脚 Navy、可交互（红框门、轴心圆盘、托盘）Signal Red、目标与天光 Peach；全部来自 `NullSpacePalette`，材质审计脚本保证没有色板外的基色 |
| 室内主光 | 有窗的房间：一盏 Peach 方向光从窗外斜射进来，投下清晰的长条阴影（C-6、C-13）；环境光改为平涂的 Navy 蓝紫（不用天空盒环境光），暗部才压得下去（A2、A8） |
| 旋转房间 | 壳上固定的灯（实时，带阴影）+ 同样的平涂环境光；旋转时阴影跟着灯走，本身就是线索 |
| 出口 | Peach 天窗聚光 + EXIT 垫自发光（保留原型的引导作用） |

**Blender 模块件**（`Tools/Blender/build_kit.py`，`blender -b -P` 无界面运行，脚本入库，FBX 输出到 `Art/Models/`）

| 模块 | 说明 |
|---|---|
| 墙板 / 地砖 / 顶板 | 2 × 2 m 基础板（另有 1 m、0.5 m 补边件），板间 2 cm 倒角缝（C-10）；外观层把零件表里的每块墙面铺满，铺不整的尺寸用拉伸补边件 |
| 门框 | 2.2 m 正方形门洞：门楣、门槛条、内倒角、框厚 0.15 m（假设 4 的补偿，A4）；Fixed / Red 同一网格不同材质；舱口版是与板齐平的四边环（保持立方体外包围盒不变，已有测试约束） |
| 窗框 | 带中梃的厚窗框 |
| 装置 | 轴心圆盘、轴带地贴、壳上灯具、EXIT 平台（凸起的基座 + 内嵌发光字形）、房间编号牌（网格字形，单面，解决 Issue #5） |
| 约束 | 0.25 m 网格对齐；只替换渲染器，碰撞体仍是生成器的 BoxCollider；单房间 ≤ 20k 三角形；`AssetPostprocessor` 统一导入设置（比例、不导入材质、不生成光照贴图 UV） |

**HUD 主题**：`Theme.uss` 只改颜色与边框（Navy 面板、Ivory 文字、Signal Red 强调、几何图标），不改布局。

**不在范围内**：其他关卡、音频、可移动物体 / 托盘的美术（S7A）、外部建筑（S10A）、角色或手部模型。

### 4.3 "风格达标"标准

全部满足才算达标；第 1 条由你判断，其余由 AI 自动验证并在验收文档里给出证据。

| # | 标准 | 怎么判定 |
|---|---|---|
| S1 | **与参考板同一方向** | 5 个固定机位截图（A 出生点、A 隔窗看 C、B 仰视天花板门、B 旋转中途、C 的 EXIT）和附录 C 对应参考图（C-1、C-6/7、C-10/11、C-13/14）并排成一张对照表；**由你拍板**"达标 / 需要改哪几条"。同时提供 2 个描边粗细 × 2 种暗部颜色的对照，让你选定参数 |
| S2 | 明暗跨度 | 每张截图（不含 HUD）最暗 10 % 像素的亮度 ≤ Navy 亮度 + 10 %，最亮 10 % ≥ Ivory 亮度 − 10 %：画面从 Navy 跨到 Ivory，不再是一片粉（A2） |
| S3 | 色板一致 | ≥ 90 % 的像素与色板 5 色及其色阶在 CIEDE2000 ΔE ≤ 10 以内；材质审计：Signal Red 只出现在标记为可交互 / 异常的材质上 |
| S4 | 轮廓 | 所有墙、门框、窗框、装置的外轮廓都有 Navy 描边，1080p 下 1.5–2.5 px；共面接缝不出线；相机平移和房间旋转时没有闪烁（录 2 s 视频人工复核） |
| S5 | 可读性 | 每个机位 5 秒内能指出：哪扇门可交互、出口在哪、哪面是地面。由你 + 至少 1 名未看过项目的人判断 |
| S6 | 玩法零回归 | EditMode / PlayMode 全部通过且**断言未改**；构建内 `-autoplay` PASS；碰撞体与重构前一致 |
| S7 | 性能 | 开发机（M3 Air）构建版本 1920 × 1080：三个房间及旋转过程中平均 ≥ 60 fps、1 % low ≥ 50 fps（`-autoplay` 加帧时间日志） |
| S8 | 已知问题 | Issues #5（反字标牌）、#6（窗框偏灰）关闭 |

S1 不通过时：Sprint 内最多做一轮修改；再不通过就停下来，和你重新定方向（例如换描边方案或调整色板用法），不带着未定的风格进入 S7A。

### 4.4 交付物

`Documentation/ArtBible/ArtBible_v0.2.md`（色板用法、灯光预设、描边参数、模块件清单与命名、截图对照表）、渲染与着色器代码、Blender 脚本、模块件 FBX、`SO_LevelStyle_Art_v1`、更新后的构建。

## 5. 各 Sprint 内容与验收标准

所有 Sprint 都遵守 CLAUDE.md 的完成标准（GDD 9.4）：macOS 构建能跑、核心数学有 EditMode 测试、PlayMode 覆盖真实操作流程、`console status` 无错误、已知问题记 Issue。下表只写各自额外的验收。

| Sprint | 内容 | 验收标准 |
|---|---|---|
| **S5 风格接口** | §3.2 全部 | 测试断言零改动全绿；Prototype_01 生成结果与重构前一致；生成物不入库后从干净 clone 能"生成 → 测试 → 构建"；CLAUDE.md 写入文件归属表 |
| **S6A 美术风格验证** | §4 | §4.3 S1–S8 |
| **S6B 关卡流程 + 01–03** | SYS-01 主菜单、关卡序列、关卡间过渡、进度存档、选关；SYS-02 `abilities` 与首次提示；SYS-03 `[Playtest]` 日志；01、02、03 关卡 JSON（按 Levels_v0.2 §1–3）；`-autoplay` 扩展为按关卡跑主解 | 每关的机器人测试：主解 + 每条错误路线（可恢复 + Reset）；03 的视线约束测试（X_01 在 H 不可发现）；从主菜单连续玩通 01 → 03，存档后重启能继续；构建内 `-autoplay` 三关全 PASS |
| **S7A 美术套件扩展** | 可移动物体 / 托盘 / 压力板 / 指示灯 / 电缆涂装、相位表现着色器（SYS-12 的外观）、递归膜着色器（SYS-22）、断电膜、扫描器与菜单的主题、六关需要的其余模块件 | 每个新部件有一张截图并通过 S2–S4 同样的检查；`SO_LevelStyle_Art_v1` 覆盖 `GreyboxPart` 全部类型（审计脚本：无回退到灰盒的零件） |
| **S7B 物体与供电系统** | SYS-10~17、SYS-24（墙门 elevation / up）、SYS-27；沙盒 `Sandbox_Objects_01` | EditMode：推箱轴向判定、托盘落点（四姿态）、固定装置重叠拒绝、供电状态机；PlayMode：推、落、旋转相位、压板供电与断电、Reset 恢复；墙门 elevation / up 的类别与门槛计算（含侧躺门）；原型与 01–03 测试不回归 |
| **S7C 设置 + 中英双语** | SYS-04 设置菜单（存 PlayerPrefs）；SYS-05 Unity Localization、CJK 字体、全部现有 UI 文案入表 | 所有 HUD / 菜单 / 扫描器文案在两种语言下无缺字、无溢出（截图 + 字符串表完整性测试）；按键名仍从绑定读取；设置项即时生效且重启保留 |
| **S8B 关卡 04** | Levels_v0.2 §4 | 主解（−90 路线）、替代解（180 路线）、陷阱 1–4 的机器人测试；§4.6 四姿态表的 EditMode 测试 |
| **S8C 音频** | SYS-06：选定 CC0 素材并记录许可；AudioMixer（环境 / 音乐 / 效果 / UI）；环境音、旋转、连接、穿门、推箱、压板、下落风声；替换程序合成占位（保留合成作为缺省回退） | `ThirdPartyLicenses` 每个文件有来源、作者、许可、修改记录；每个空间操作有开始 / 过程 / 完成三段反馈（GDD 5.5）；音量设置生效 |
| **S9B 递归系统 + 关卡 05** | SYS-20~26；Levels_v0.2 §5 | §5.4 速度表三行各有 PlayMode 测试（落点在坑 / 平台）；循环 10 圈无淡黑、CONNECT 模式不被打断；空中改连后下一次穿越去 P_02；按住 W 不改变 8 m/s 落点；Sprint 3 的 ≤ 6 m/s 断言更新为 8 |
| **S10A 外部建筑与结尾美术** | 带凹口的建筑立方体（两级 LOD）、远景漂浮立方体、云片、外立面材质、门房 | 结尾拉远镜头的 3 个关键帧截图与 C-5、C-19 对照，由你确认；远景 LOD 下 60 fps |
| **S10B 外部 + 结尾 + 关卡 06** | SYS-30、33、34、35；Levels_v0.2 §6 | 06 主解 + 两条替代解 + 陷阱 1、2、4；O_01 视线约束（H 不可发现、V 可发现）；到达外部后 Up = +X；结尾触发 → 回主菜单；"减少运动"档走淡出分支 |
| **S11 整合** | 六关全部上美术风格；关卡间节奏（灯光 / 构图变化，C.10 "避免每个房间同一构图"）；音乐层与 06 结尾停止；全部 Issue 复查；性能 | 01 → 06 → 结尾在构建里连续通关（`-autoplay` 全程 PASS）；每关 S2–S4 截图检查；全程 ≥ 60 fps；无新增 error |
| **S12 VS 验收 + 试玩** | 按 §6 清单验收；试玩包 v0.2；3–5 人外部试玩；Windows 构建在 Windows 机器实测（Issue #9） | §6 全部通过；`Playtest_Results_v0.2.md` |

## 6. Vertical Slice 验收清单（S12）

| # | 项 | 标准 |
|---|---|---|
| 1 | 完整流程 | 主菜单 → 01 → … → 06 → 结尾 → 主菜单，构建内无 Editor 依赖 |
| 2 | 时长 | 外部试玩中位用时 13–20 分钟（目标 16.5） |
| 3 | 教学 | ≥ 3/5 试玩者无提示通关 01–03；GDD 1.6 第 1、2 条按访谈判定 |
| 4 | 每关一个新概念 | 访谈中能说出每关学到的规则（04：箱子不随房间转；05：下落循环给速度 / 时间） |
| 5 | 修订案 §7 假设 | 1、2、5 用 `[Playtest]` 日志 + 晕动分给出量化结论；3 由 05 给出结论；4 由访谈给出 |
| 6 | 美术 | 六关都通过 §4.3 的 S2–S4；你对整体观感确认 |
| 7 | 稳定性 | 0 卡墙、0 掉出地图、0 无法恢复（Reset 永远可用） |
| 8 | 性能 | 开发机 1080p 平均 ≥ 60 fps |
| 9 | 双语 | 中英文全流程无缺字 |
| 10 | 平台 | macOS 构建通过；Windows 构建在 Windows 机器上能通关一次 |
| 11 | 许可 | 所有第三方素材在 `ThirdPartyLicenses` 有记录 |

## 7. 需要你参与的地方

| 时间点 | 类型 | 内容 |
|---|---|---|
| S6A 结束 | **拍板（关卡门）** | 风格达标与否（§4.3 S1）；选定描边粗细和暗部颜色。没有你的确认，S7A 不开工 |
| S6B 结束 | 试玩（10 分钟） | 01–03 灰盒连续玩一遍：教学顺序和难度是否合适 |
| S8B 结束 | 试玩（5 分钟） | 04 推箱和"托盘扣箱子"的手感 |
| S8C 开始前 | **确认** | AI 列出拟用的 CC0 素材（文件名、来源、大小、许可），你确认后才下载 |
| S9B 结束 | 试玩（5 分钟） | 05 的无尽下落是否晕（修订案 §7 假设 3），8 m/s 抛射是否好理解 |
| S10A / S10B 结束 | **拍板** + 试玩 | 结尾镜头关键帧；06 全关 |
| S12 | 组织外部试玩 | 找 3–5 人（至少 2 人没看过项目）；准备一台 Windows 机器 |

## 8. 风险

| 风险 | 影响 | 缓解 |
|---|---|---|
| 风格验证反复不达标 | 美术线卡住，S11 无法整合 | S1 限一轮修改后升级给你决策；关卡线不受影响（灰盒可独立推进） |
| 屏幕空间描边在旋转、远处、玻璃后闪烁 | 晕动、观感差 | 远处衰减；玻璃 / 膜排除；必要时模块件改用法线外扩描边作为补充 |
| 两个 worktree 各一份 Library，开发机负载高 | 批处理很慢 | 测试 / 构建错峰；生成物不入库减少导入量 |
| 可移动物体与旋转、穿门的组合边角（S7B） | 卡住、穿模 | 物体不穿门（SYS-15）；旋转前做目标重叠检查；物体只能留在原处或下落 |
| 05 无尽下落晕动 | 05 无法保留 | 降低自环终端速度、"减少运动"档去速度线（Levels_v0.2 §5.10） |
| 中英双语引入 CJK 字体后包体和 UI 溢出 | 构建变大、排版问题 | 只打包用到的字形子集；字符串表完整性测试 |
| 06 偏难（3.5 分钟估计偏乐观） | 总时长超 20 分钟 | S10B 试玩后若中位 > 5 分钟，在 V 里加一个视觉提示（托盘指示牌和 O_01 指示灯同形）而不是加文字 |
