# NULL SPACE — 项目说明（给每个 AI 会话）

第一人称空间解谜游戏（ROTATE + CONNECT，FOLD 延后）。设计基线：`Documentation/GDD/NULL_SPACE_GDD_v1.0.pdf`（必读第 3、7、8、9 章）+ **`Documentation/GDD/GDD_v1.1_amendments.md`（与 v1.0 冲突时以它为准）**。

v1.1 已拍板（2026-11-03）：**Q1 = B** ROTATE 时世界与重力不动，房间壳绕玩家转；**Q2 = b** 玩家支持 6 轴 Up，但内容只在 06 结尾用侧向重力；**Q3** 门洞统一 2.2 m 正方形；**Q4** CONNECT 为替换语义。Q5–Q7 按默认推进。

v0.2 已拍板（2026-11-04，见 `GDD_v1.1_amendments.md` §8、`Documentation/GDD/Levels_v0.2.md` §0.3）：WALL 出口速度上限 **8 m/s**（原 6）；空中转向只加速不刹车；箱子沿房间轴向推；03 瞭望间版、05 空中重连版、06 加箱子供电；美术与关卡**两个会话并行**（先做 S5 风格接口）。

**工程位置**：`~/Dev/NullSpace`（2026-11-04 从 iCloud 同步的 `~/Documents/Claude/Projects/Null Space` 迁出，见 Issues #14）。**不要把工程放回任何 iCloud / Dropbox 等同步目录**；出现 `X 2.asset` 这类文件名就是同步冲突副本，要删。

**分工**：所有开发由 AI 完成；用户负责指挥、试玩、做决策。需要登录账号、接受许可协议、或做取舍时，停下来问用户。

## 已确定的决策（覆盖 GDD 中不一致之处）

| 项 | 决策 |
|---|---|
| 引擎 | Unity **6000.3.28f1**（6.3 LTS），`/Applications/Unity/Hub/Editor/6000.3.28f1` |
| 渲染 | URP（`Assets/Settings/PC_RPAsset.asset`） |
| 着色器 | **手写 HLSL + URP Renderer Feature（Render Graph API）**，**不用 Shader Graph**（覆盖 GDD 7.1） |
| 输入 | 新版 Input System（Active Input Handling = Input System only）；动作表 `Assets/Settings/NullSpaceControls.inputactions`（也是 project-wide actions），按 GDD 6.1 绑定。已含手柄绑定（见下文试玩按键；手柄不是发布要求，GDD v1.1 B7） |
| 角色控制器 | **自研 Kinematic Motor**，不用 KCC 或其他第三方控制器（见 `Documentation/Architecture/ADR-001-Character-Controller.md`） |
| UI | **UI Toolkit**（UXML/USS），**不用 uGUI**（ugui 包仅作为其他包的传递依赖存在，不要在项目代码中使用） |
| 脚本后端 | **Mono**；暂不用 IL2CPP |
| 建模 | Blender 5.2.3（`/Applications/Blender.app`），用 bpy 脚本无界面建模，导出 FBX 到 `Assets/_Project/Art/Models/` |
| 关卡 | **数据驱动**：房间、Socket、连接写在 JSON（`Assets/_Project/Data/Levels/`）或 ScriptableObject，由编辑器脚本生成场景；**不手改 .unity / .prefab** |
| 平台 | macOS 优先（Universal：Intel + Apple Silicon）；Windows 构建模块已装，需在 Windows 机器实测 |
| 版本控制 | Git + Git LFS（规则见 `.gitattributes`） |
| UI 语言 | Vertical Slice 起**中英双语**（自有 `UiText` + `Resources/UiStrings.json` 字符串表（不用 Unity Localization）+ CJK 字体子集，设置里切换） |
| 外部素材 | **可以直接下载**声音、模型、贴图、字体等，不必先问用户（2026-12-04 用户定，覆盖原「下载前先列清单请用户确认」）。条件：许可允许商用和修改（CC0 优先；CC-BY 要署名）；不用从其他游戏 / 影视里扒出来的、或没有明示许可的素材；下载当时就在 `Documentation/ThirdPartyLicenses/README.md` 登记（来源 URL、作者、许可、SHA-256、修改、使用范围）。模型原件放 `Tools/Blender/third_party/<名称>/`（LFS 入库），经 Blender 改成本章风格后再按资产流程进 Parts。声音仍可用程序合成作缺省回退 |

## 目录约定（GDD 8.1 + 补充）

```
Assets/
  _Project/
    Art/{Models,Materials,Textures,Shaders}/
    Audio/
    Data/Levels/          # 关卡 JSON（补充）— 场景的唯一数据源
    Prefabs/{Rooms,Doors,Player,Interactables}/   # PF_Player 是生成物
    UI/                   # UXML / USS / 主题 / PanelSettings（补充）
    Scenes/               # 生成物，不入库（.gitignore）；MainMenu.unity 也将由生成器产出
    Scripts/              # asmdef: NullSpace.Runtime（根命名空间 NullSpace）
      Core/ Player/ Spatial/ Rooms/ Puzzles/ UI/
      Editor/             # asmdef: NullSpace.Editor（命名空间 NullSpace.EditorTools，仅编辑器）
    ScriptableObjects/    # SO_Player_Default = 手感参数（生成器只在缺失时创建，不覆盖）
    Tests/
      EditMode/           # asmdef: NullSpace.Tests.EditMode
      PlayMode/           # asmdef: NullSpace.Tests.PlayMode
  Settings/               # URP 资产、Volume、InputSystem_Actions（引擎级设置，非 _Project）
  ThirdParty/             # 第三方依赖隔离于此（GDD 8.4）
Documentation/{GDD,Architecture,ArtBible,ThirdPartyLicenses}/
Builds/ TestResults/ Screenshots/ Logs/ AgentScripts/   # 均被 .gitignore 忽略；AgentScripts 放 `script run` 用的临时探针
```

- 编辑器专用代码放 `Scripts/Editor/`；命名空间用 `NullSpace.EditorTools`（避免 `NullSpace.Editor` 与 `UnityEditor.Editor` 冲突）。
- 运行时命名空间按目录：`NullSpace.Core`、`NullSpace.Rooms`、`NullSpace.Spatial`、`NullSpace.Player`……
- 空文件夹用 `.gitkeep` 占位（Unity 会忽略点文件）。

## 命名规范（GDD 8.3）

| 对象 | 示例 |
|---|---|
| 场景 | `Prototype_01`、`Level_01_Entry`、`Sandbox_Greybox_01` |
| 房间 Prefab | `PF_Room_Entry`、`PF_Room_Rotation` |
| 门接口 Socket | `Socket_A_01`、`Socket_B_02`（字母 = 房间，数字 = 序号） |
| 脚本 | `RoomGraphManager.cs`、`PlayerGravity.cs`（类名 = 文件名，PascalCase） |
| 材质 | `MAT_Concrete_Navy`、`MAT_Greybox_Ivory` |
| Shader | `SHD_Stylized_Outline`、`SHD_Spatial_Glow` |
| ScriptableObject | `SO_Room_RotationChamber` |
| 关卡 JSON | `<levelId>.json`，生成同名场景 `<levelId>.unity` |

颜色统一用 `NullSpace.Core.NullSpacePalette`（GDD 5.2：Navy / Peach / Salmon / Ivory / SignalRed）。

## 并行开发的文件归属（VerticalSlice_v0.2_Plan §3.2）

| 线 | 可以修改 | 只读 |
|---|---|---|
| A 美术 | `Art/**`、`Scripts/Rendering/**`、`Editor/LevelPresentationBuilder.cs`（及新的风格类）、`Editor/ModuleImport*`、`Tools/Blender/**`、`ScriptableObjects/SO_LevelStyle_*`、`Data/Styles/**`、`UI/Theme*.uss`、`Settings/PC_Renderer.asset`、`Settings/*Volume*`、`NullSpacePalette.cs`、`Rooms/IRoomPartRenderer.cs` | 关卡 JSON、玩法代码 |
| B 关卡 | `Data/Levels/**`（S6 期间 `Prototype_01.json` 冻结）、`Scripts/{Core,Player,Spatial,Rooms,Puzzles}/**`、`Editor/LevelGameplayBuilder.cs`、`LevelLayout.cs`、`UI/*.uxml`、`Tests/**` | `Art/**`、外观层 |
| C UI / 音频 | `UI/**`（除 `Theme*.uss`）、`Audio/**`、`Scripts/UI/**`、`Scripts/Audio/**`、Localization 资产 | 其他 |

两条线各用一个 git worktree（各自一份 Library，第一次导入先跑生成器）；测试和构建错峰。每个 Sprint 结束 rebase 到 main、本线测试全绿后合入。

## 关卡数据与房间坐标约定

- `Assets/_Project/Data/Levels/*.json` → `LevelSceneGenerator` → `Assets/_Project/Scenes/<levelId>.unity`，并重写 Build Settings 场景列表。
- 改关卡 = 改 JSON + 重新生成。生成的场景是构建产物，禁止手改。**生成物不入库**：场景、`ProjectSettings/EditorBuildSettings.asset`、`Art/Materials/MAT_Greybox_*` / `MAT_Preview_Line` 都在 `.gitignore` 里；`PF_Player.prefab` 仍入库。`BuildScript` 构建前会生成；PlayMode 测试用 `[PrebuildSetup(typeof(GeneratedScenesSetup))]` 在进 Play 模式前生成（新的加载关卡场景的测试 fixture 都要加这个属性）。
- **生成器分两层**（Sprint 5，`VerticalSlice_v0.2_Plan.md` §3）：`LevelSceneGenerator` 只编排；`LevelGameplayBuilder` 建房间壳、碰撞、Socket、目标触发区、设备、玩家和所有运行时对象，产出 `LevelBuildContext`；关卡的 `ILevelStyle`（`LevelPresentationBuilder.cs`，目前只有 `GreyboxLevelStyle`）负责外观：每个房间零件经 `IRoomPartRenderer` 渲染，`Decorate` 再加灯光、标牌、EXIT 垫、膜材质、相机背景、环境光。
- 外观层契约：零件渲染器为每个 `BoxSpec` 建一个**同名** GameObject，带 Renderer（膜、门框、安全带在运行时按名字查找并改色），**不得加碰撞体**（`GreyboxRoomBuilder` 和 `LevelPresentationBuilder.Decorate` 都会检查并抛异常；`PresentationContractTests` 覆盖）。哪个关卡用哪个风格写在 `Data/Styles/LevelStyles.json`（缺省 Greybox），不进关卡 JSON。
- 生成器重构后用 `LevelSceneFingerprint.GenerateAndDumpBatch -fingerprintOut <dir>` 导出每个场景的逐对象文本指纹，前后 diff 证明场景不变；美术改动可以只 diff `Collision/` 行，证明碰撞没动。
- Room 局部坐标：原点 = 地板顶面中心（Pivot）；`size` = 室内宽(x)×墙高(y)×进深(z)。North=+Z，South=−Z，East=+X，West=−X。
- 门 `offset` 沿墙测量：North/South 沿 +X，East/West 沿 +Z；`width/height` 为门框内净尺寸，默认 `DoorLayout.StandardOpening` = 2.2（v1.1 Q3，所有门都是 2.2 m 正方形）。
- 层级（GDD 7.5）：`RoomRoot/{Geometry, Collision, DoorSockets/Socket_*, GravityFrame, RotationPivot, InteractionPoints}`。Geometry 只有渲染器，Collision 只有简化 BoxCollider（GDD 8.2）。Socket 的 forward 指向房间外。
- 纯几何计算在 `GreyboxRoomSolver`（无 GameObject，可单测）；实例化在 `GreyboxRoomBuilder`。
- JSON 还支持 `"ceiling": true`（封顶，重力可变时必需，生成器会加一盏房间点光源）和关卡级 `interactables`（目前只有 `DebugToggle`）。
- 房间级 `windows: [{wall, offset, elevation, width, height}]`（v1.1 Q7）：墙上开口 + Navy 框 + 玻璃（手写 `SHD_Glass`；碰撞体挂 `WindowGlass`，挡人不挡视线）。可旋转房间禁止开窗（§1.3.4），与门重叠会报错。
- 关卡级 `goal: {roomId, center, size}`（center = 房间局部的底面中心，房间不可旋转）→ `InteractionPoints/Goal_<房间>`：`GoalZone` + 发光 EXIT 垫 + Peach 天窗聚光灯。关卡级 `signs`（TextMesh 灰盒标牌）。
- 房间级 `gravity`（CellGravity，世界系，缺省 (0,−1,0)）和 `rotation: { allowedAxes: ["X"], initialQuarterTurns, safetyMargin }`（`allowedAxes` 非空 = 可旋转；校验 §1.3：只一根轴、轴 ⟂ 重力、立方体、必须封顶）。
- 门 `wall` 可取 `Ceiling` / `Floor`（舱口，每块板最多一个）：`offset` 沿 +X、`offsetZ` 沿 +Z、`up` 用墙名给门的"上"（如 `"South"` = −Z）。门还有 `kind`（`Fixed` 缺省，Navy 框 / `Reconfigurable`，Signal Red 框 / `Stage`，第 7 章换景门，只由提示本连接）、`label`（可选，门牌 / 扫描器显示的名字，替代自动的「房间-序号」，可以故意重名，第 7 章切片用来不暴露「第二圈」）、`type`（SocketType，缺省 `Standard`）、`enabled`、`discovered`。关卡级 `connections: [{a, b}]` 是初始连接。
- 每个 Socket 都有一层膜 `Membrane_<socketId>`（Geometry 里的渲染器 + Collision 里的碰撞体），状态由 RoomGraph 决定：已连接 = 亮色 Unlit 膜、无碰撞（穿过它就是穿门）；未连接 = 灰色实心。舱口框是四边环形，厚度与板齐平（内外都不凸出，保证立方体旋转后外包围盒不变，有测试）。
- Socket 原点 = 门洞**门槛边中点**（在墙/板中心面上），forward 指向房间外，up 从门槛指向门楣；门洞中心 = 原点 + up·h/2。墙门的门槛在 y=0。

## 玩家（Sprint 1）

- 层级（由 `PlayerRigBuilder` 代码生成 → `PF_Player.prefab`）：`Player`（CapsuleCollider、kinematic Rigidbody、PlayerGravity、PlayerMotor、PlayerRespawn、PlayerFootstepAudio、InteractionController、PlayerInputController）/ `ViewRoot`（眼高，PlayerViewMotion）/ `PlayerCamera`（Camera、AudioListener、PlayerCamera：俯仰）。
- **"走路而不是平移"的手感层**：`PlayerViewMotion` 只动镜头，在身体空间里叠加步伐起伏（落脚最低）、左右摆、跟随横滚、侧移横滚、起跳下蹲、落地弹簧下沉加点头（随冲击速度）、上下台阶平滑。步频按行走距离推进（`stepLength`），并发出 `Footstep` 事件；`PlayerFootstepAudio` 用它播放程序合成的脚步声和落地声（占位，以后换录音）。`viewBobScale` = 0 关闭全部晃动（GDD 6.2 舒适性）。碰撞、交互射线方向和运动状态都不受影响。
- `PlayerMotor` 事件：`Jumped`、`Landed(impactSpeed)`、`SteppedUp(extraForward)`（上台阶时超出本步的前推，镜头层吃掉它）。
- **Player 的 transform 原点 = 胶囊中心**，胶囊轴 = `transform.up`；`FeetPosition` 换算脚底。改重力时绕中心转身，不会把头甩进墙里。
- `PlayerGravity` 只存方向（总是吸附到 6 个轴向），`PlayerMotor` 每步把身体 up 以 `upAlignSpeed` 转向它。所有移动、地面检测、跳跃都相对当前 up，不准写死 `Vector3.up`。
- 运动：skin 收缩胶囊做 CapsuleCast 滑动碰撞 + 穿透修正 + 地面吸附 + 上台阶（≤ `stepHeight` 0.3 m，按接触点高度判定）；静止时离表面半个 skin（0.01 m）。碰撞查询靠引用跳过自身碰撞体，**不依赖 Layer**。
- 运动不变量（都有测试覆盖，改动前先跑 PlayMode）：地面接触只改位移、**不产生竖直速度**；上升中的身体不算着地；穿透修正只改位置不改速度；判定着地的同一步就贴到地面（探针有几厘米余量，否则会"悬空落地"）；空中接触只能减速、**不能增加上升速度**（否则箱沿 / 台沿把人抛起，按住前进能爬上比跳跃更高的箱堆，#34）。违反任意一条都会出现"台阶/斜坡把人弹飞""跳不起来"或落地镜头异常。
- 测试注意：协程的 `yield return null` 在 Update 之后、LateUpdate 之前恢复，所以要被测试读取的表现逻辑放在晚序 `Update`（`DefaultExecutionOrder(100)`）而不是 LateUpdate；batch 模式帧极短，按时间等待，不要按帧数等待。
- 默认手感参数取 v1.1 §4.1 原型基准：走 4.0 m/s、重力 9.81、终端 20 m/s、跳跃顶点 1.1 m（可登 ≤ 1.0 m 的台面，有测试）、台阶 0.3 m。关卡尺寸按这些值设计。加速 20 / 减速 40 m/s²（约 0.2 s 起步、0.1 s / 0.2 m 停下；S6C 前是 26，试玩读成"滑行"）。
- 交互：相机中心射线，最近的非 trigger 碰撞体挡住射线；目标实现 `NullSpace.Core.IInteractable`（`Verb` 目前用 ASCII，等 CJK 字体就绪后再改）。
- **输入卫生（S6C，Issues #24，有测试 `InputHygienePlayTests`）**：任何"不读输入"的状态（暂停、完成 / 重置、穿门、ROTATE / CONNECT 模式、失焦、`PlayerInputController` 被禁用）每帧都调 `PlayerMotor.ClearInput()`（移动 = 0 + 清跳跃缓冲），原因在 `PlayerInputController.BlockReason`。新增"暂停 / 菜单 / 过场"类状态时，必须走 `Suspend(reason)`，不能只 `return`。失焦 / 回焦时复位键盘、鼠标和所有动作；构建里 `Keyboard.SetIMEEnabled(false)`（`-keepIME` 关掉）。`OnApplicationFocus` 只在构建里生效（Editor 由 Input System 按 Game 视图焦点处理），测试用 `NotifyFocusChanged` + `ScheduleFocusChangedEvent`。
- 输入日志：Player.log 里 `[Playtest] input …`：`start`（分辨率、dpi、设置）、`key=S press/release`（带位置、朝向、速度）、`move=`、`force move=0 reason=…`、`resume after=…`、`focus=…`、`reset reason=…`、`drift`（无输入仍滑动 0.3 s 的症状探测）。
- **F3 调试面板**（`DebugOverlayView`，HUD.uxml 的 `debug-overlay`）：原始 Move、motor 收到的 Move、水平速度、着地、阻断原因、焦点、鼠标 counts/帧与 counts/s、deg/帧与 deg/s、灵敏度。默认关；只在 Development / Debug 构建或带 `-devtools` 启动时可用（Debug 动作表：F3 / G / F8）。macOS 发布构建是 Release，试玩要看面板就 `open -n NullSpace.app --args -devtools`。
- **设置（SYS-04，S6C 从 S7C 提前）**：`Core/GameSettings`（PlayerPrefs，改了立即生效、重启保留；没动过的项回落到 `PlayerTuning`，所以 `SO_Player_Default` 仍是设计默认值，`GameSettings.Default*` 常量必须与它一致，有 EditMode 测试）+ `UI/SettingsView`（`UI/Settings.uxml` 模板，被 MainMenu.uxml 和 HUD.uxml 实例化）：鼠标灵敏度（1–10 指数档，5 = 0.22°/count，每 2 档翻倍）、反转 Y、视野 60–100、镜头晃动 0–1、旋转舒适档、恢复默认。主菜单 SETTINGS / 暂停菜单 SETTINGS 打开；Esc 先关设置再恢复游戏（`GamePause.BackHandler`）。文案全走 `UiText`。读取方：`PlayerCamera.MouseSensitivity / InvertY / FieldOfView`、`PlayerViewMotion`（`GameSettings.ViewBobScale`）。测试夹具在 Setup 里 `GameSettings.ResetToDefaults(includeComfort: false)`，避免 Editor 里的 PlayerPrefs 影响断言。
- 输入：`PlayerInputController` 用 actions 资产的运行时副本；Debug 动作表只在 `Debug.isDebugBuild` 或 `-devtools` 时启用。手柄绑定已预留（v1.1 B7，不是发布要求）；**UI 文案不写死按键**，用 `PlayerInputController.InteractLabel` 这类按当前设备方案取的绑定显示名。
- 试玩按键：WASD 移动、鼠标视角、Space 跳、E 交互、Esc 暂停菜单（继续 / Reset Puzzle / 设置 / 主菜单 / 退出，`GamePause` 让 timeScale = 0；设置里 Esc 先回暂停菜单）、Backspace = Reset Puzzle、F3 调试面板（仅 dev 构建或 `-devtools`）；手柄：左摇杆 / 右摇杆 / A 跳 / X 交互 / Start 暂停 / L3 重置。
- ROTATE：Q 进入/退出预览，滚轮或 A/D 切换 ±90°，R 或左键确认，Esc 或右键取消；T 循环舒适档（平滑/快速/减少运动）。手柄：LB / 十字键左右 / RB / B，十字键上 = 舒适档。
- CONNECT：C 进入，准星对准红框门按 R / 左键 / E 选源，滚轮或 A/D 选目标，再按 R 连接；Esc / 右键退一步，再按 C 退出。Tab 开关扫描器。手柄：Y / 十字键左右 / RB / B，Select = 扫描器。调试：G 循环 6 个重力方向（只是调试工具，v1.1 B4 不把改重力做成玩家动词）、F8 回出生点。
- 手感参数全部在 `SO_Player_Default`（`PlayerTuning`）。Play 模式下改 ScriptableObject 会保留，这是调手感的主要方式。
- 鼠标（S6C 实测，Issues #25）：Input System 对 `Mouse.delta` 在 Editor 与构建里处理相同、与帧率无关；但 macOS 原生层给的 delta 是带加速的"点"，合成 CGEvent 增量进构建只剩约 0.245 倍。PlayMode 测试直接设 delta（1:1），所以测试里的灵敏度数字不代表真机手感，真机手感只能在构建里用 F3 面板确认。默认 0.22°/count（原 0.11）。

## ROTATE（Sprint 2，v1.1 §1 方案 B）

- **壳与格**：每个房间根节点有 `RoomShell`：世界系的格中心（= 旋转 Pivot，`RotationPivot` 子节点在体心 `(0, s/2, 0)`）、CellGravity、门洞列表、`QuarterTurns`。旋转只改壳的 transform；格数据存世界系，不跟壳转。玩家、重力不参与变换。
- **事务** `RoomRotationTransaction`：`Begin` 按 §1.5 顺序验证（在房间内 → 不在门触发区/舱口上 → 安全带 → 目标姿态无重叠），什么都不动；通过后锁定房间。目标姿态检查 = 把玩家胶囊反向旋转后与房间**当前**碰撞体做 OverlapCapsule。`SetProgress` 只做动画；`Commit` 吸附到精确姿态（由 Pivot 反算根位置，不累积误差）+ `Physics.SyncTransforms`；`Rollback` 恢复原姿态。应用失败自动回滚；监听者异常不撤销已提交的旋转。纯数学在 `Spatial/RoomRotationMath`（+90° 绕 +X = 天花板滚向北 = Unity `AngleAxis(+90, right)`）。
- **玩家侧** `RoomRotationController`（场景对象 `RoomRotation`，生成器在有可旋转房间时创建）：Idle → Preview → Rotating。Preview 冻结移动（A/D 用来切方向），Rotating 时 `PlayerMotor.EnterStasis()`（无速度/重力/碰撞，可转视角），提交后 `ExitStasis()` 重新探地。控制器被禁用时回滚。拒绝时安全带闪红 + HUD 图标与文字。
- **舒适性**：`ComfortSettings.Rotation`（PlayerPrefs）：平滑 1.2 s / 快速 0.6 s / 减少运动（0.25 s 淡黑 + 瞬切 + 0.25 s 淡入）。
- **表现**：`RoomRotationPreview`（LineRenderer + 手写 `SHD_PreviewLine`，ZTest Always）画轴线和每扇门在 ±90° 的落点轮廓及弧形箭头；`RoomRotationAudio` 程序合成低频机械声（占位）。可旋转房间有安全带涂装（绕轴四个面，避开门洞）、轴心圆盘、固定在壳上的灯。

## CONNECT 与穿门（Sprint 3，v1.1 §2 / B2 / Q4）

- **RoomGraph**（纯 C#，`Rooms/RoomGraph.cs`）：节点、Socket（kind/type/enabled/discovered）、双向连接。`Connect` 先验证（启用、两端都是 Reconfigurable、类型相同、都已发现、未相连、被切断的旧伙伴不能是 Fixed）再整体应用**替换语义**：两端旧连接断开，旧伙伴变密封。拒绝时图不变。Snapshot/Restore 给 Reset Puzzle 用。
- **RoomGraphManager**（场景 `RoomGraph`）：从生成场景用的同一份关卡 JSON（TextAsset）建图；维护膜状态；玩家所在房间的 Socket 自动"已发现"。所有改连接都走 `TryConnect`，UI 不直接改图。
- **DoorTraversalSolver**（纯数学，`Spatial/`）：刚性映射 + 180° Flip、重力兼容判定、"重力优先"重定向、出口盒、穿越判定、再武装。`DoorFrame` 从 Socket 当前世界位姿 + CellGravity 实时算类别（LowWall / HighWall / FloorHatch / CeilingHatch）和门槛高度，所以 ROTATE 之后自动正确。
- **DoorTraversalController**：玩家胶囊中心越过已连接、已武装 Socket 的门洞平面（墙中心面）→ **重力兼容的穿越是无缝的**（2026-11-10）：同一帧内应用刚性映射，没有淡黑、没有 Stasis、不进 Transitioning，速度 / 朝向 / 俯仰 / 输入原样带过去（日志 `seamless=true`，`SeamlessPassCount`）；Art_v2、第 3 章 Comic_v2、第 4 章 School_v1 的膜用立方体贴图显示对面房间（`SHD_MembraneView`、`MembraneThroughView` PartnerDoor；第 3、4 章在 `Editor/ThroughViewSetup.cs`：远处是本章膜色的薄纱 + 门边（第 3 章浅青边带 `_EdgeMode 1`、第 4 章暖白辉光），离门 5 m→1.6 m 逐渐变清；采集相机用玩家相机的 renderer（第 3 章描边），房间剔除关卡里采集时临时显示被采房间的可见集 `RoomVisibility.ShowForCapture`）。**要改重力的穿越**仍走 Transitioning：Stasis + 0.15 s 遮罩（`SHD_TraversalVeil`）→ 遮罩里一次性设重力、位姿、俯仰、速度 → 淡入（淡入期间已可操作）。出口再武装：**舱口出口**解除武装，直到玩家身体离开**门洞矩形** 1 m（不是离中心 1 m，否则 2.2 m 舱口会在脚下重新打开），FLOOR 出口期间舱口膜强制实心；**墙门出口保持武装**（膜没有碰撞，解除武装会让转身走回的玩家掉进房间之间的缝，#38；到达时身体在平面内侧且向内运动，不会来回弹）。出口盒被占时拒绝并把玩家放回。房间查找带 0.6 m 余量（触发面在墙中心，内表面外 t/2）。
- **ConnectController**：C 进入；准星对准当前房间的门（射线与门洞平面求交 + 遮挡检测）→ 确认选源（必须红框）→ 在"已发现"的红框门里切换目标 → 确认后交给 `TryConnect`。被选中的门框红/Navy 闪烁；连接成功两端闪烁 + 合成提示音。
- **扫描器** `ScannerView`（Tab，CONNECT 时自动打开）：当前房间的 Socket（类型、实时类别、连接）、其他已发现 Socket、两端都已发现的连接（B5 部分图）。
- **状态优先级**（`PlayerInputController`，GDD 7.10）：Transitioning（全冻结）> ROTATE 预览/旋转 > CONNECT 选择 > Idle。

## 命令（全部在仓库根目录执行）

Shell 前置（每个 Bash 调用都要带上；macOS 没有 `timeout`，用 perl alarm 代替）：

```bash
export PATH="$HOME/.unity/bin:$PATH" UNITY_NON_INTERACTIVE=1 UNITY_NO_BANNER=1 UNITY_NO_CONSENT_PROMPT=1
t(){ perl -e 'alarm shift; exec @ARGV' "$@" </dev/null; }   # 用法：t 60 unity status
```

> zsh 不做变量分词：不要把 `"editors --installed"` 这样的整串放进变量再展开。

### 一键验证（agent 首选）

**`Tools/verify.sh auto`** 是缺省命令：它按上次绿灯以来的改动，自己决定跑什么。另有 `Tools/verify.sh`（生成 + EditMode）、`play`（快档全量）、`full`（含慢档的全量）、`FILTER=… play-only`。带锁（多个 agent 可同时调用，自动排队），只输出失败摘要；退出码 0 全绿 / 1 编译或生成失败 / 2 测试失败 / 4 跑的范围不对 / 64 参数被拒。

### 测试分级（2026-12-03 用户定，覆盖 2026-11-09 的旧表）

**1. 两档测试。** PlayMode 分快档和慢档 `[Exhaustive]`。慢档只在 `full`、或手动设 `EXHAUSTIVE=<类名正则>` 时跑。
- **规则：单项 ≥ 20 s 的测试必须标 `[Exhaustive]`**（写成 `[Exhaustive] // 45 s (日期)`）。走错路线、死路、全组合矩阵这类求解器已经证明的断言也标。
- **例外**：每关保留一个主解（方法名以 `MainSolution` 或 `Autoplay_Main` 开头），让每次 `play` 都把每关走通一遍。
- 2026-12-03 首批打标 85 项；快档 PlayMode 合计从约 4550 s 降到约 1500 s。
- `Tools/test_shards.py audit <xml…>` 检查这条规则，每次绿灯的 `play` / `full` 跑完会自动报告。审计按 25 s 报（和求解器、别的分片同时跑时测出的时间会偏高约 30%）；规则本身仍是 20 s。

**2. 探针 / 截图类不进全量。** 不是测试的工具类，要么在**类上**标 `[Explicit]`，要么在开头用环境变量 `Assert.Ignore`。**禁止方法级 `[Explicit]`**：分片过滤器按类名点名，方法级的会每次都跑（`ZzC5IntegrationProbe` 曾每次多花 58 s）。分片计划会自动排除类级 `[Explicit]`，`audit` 会查出方法级的。

**3. 分片耗时表自动更新。** `Tools/test_timings.json` 按档（`play` / `full`）分开记录，**每次绿灯运行后都会更新**（以前只在 `full` 时记，结果三周没更新，分片计划写 268 s，实际要 1300–1600 s）。不要手改这个文件。

**4. 按改动选测试：`auto`。** 规则在 `Tools/test_impact.py`（文件头有说明）：
- 改动基准：上次绿灯（`Logs/verify-last-green`），没有就用与 main 的 merge-base；可用 `BASE=` 覆盖。
- 文档、Blender 源、求解器：不跑。
- 只改 EditMode 测试：只跑 EditMode。
- 改关卡 JSON / 机制代码 / 数据：EditMode + 冒烟集 + 源码里点名了它的 PlayMode 类（找不到就借一跳 Scripts 里引用它的脚本）。选中的类计划耗时超过 300 s 时，自动在这些类里分片。
- 共享运行时（Core / Player / Spatial / Rooms、关卡流程与 Puzzle 导演、生成器、测试基础设施、asmdef、包、ProjectSettings、输入表、Chapters.json），或选中的类超过快档总时长的 60%：跑 `play`。
- `auto` 不跑慢档。做完一章 / 一关、交给用户前，先跑一次 `EXHAUSTIVE=<该章类名正则> Tools/verify.sh auto`。
- 新的共享运行时文件要加进 `test_impact.py` 的 `SHARED` 列表。

**5. 场景生成有缓存。** `Editor/GenerateCache.cs`：输入没变时，`GenerateAll()` 直接复用上次的场景，只重写 Build Settings。以前一次 verify 要把 76 个场景生成 5 遍（verify 自己 1 遍、EditMode 预构建 1 遍、3 个分片各 1 遍）。
- 输入：Assets 中除测试代码外的文件、ProjectSettings、包清单、Unity 版本、图形设备、`NULLSPACE_*` 环境变量。
- **按文件内容（SHA-256）比较，不按修改时间**：EditMode 测试会原样重存约 50 个资产，按时间判断会让后面的分片全部未命中。
- 未命中时日志里有 `[GenerateCache] miss: … first changed: <文件>`，用来查为什么老是重新生成。
- 强制重新生成：`NULLSPACE_GENERATE_FORCE=1` 或 `-forceGenerate`。
- 菜单项、构建、`BuildSceneGuard`、`LevelSceneFingerprint`、`verify.sh generate` 总是真生成。
- 生成器新读了 Assets 以外的输入，要把它加进指纹。

**5b. 求解器测试按改动选模块。** 以前只要有关卡 JSON 改动就跑整套（2026-12-03 实测 4.5 小时，`test_c5_night_zone_d` 一个就 62 分钟），verify 结束时还要等它。现在 `test_impact.py --solver` 这样选：
- 任意关卡 JSON：便宜的全关检查（`test_solver / zones / portal_clearance / ch2 / ch*_check …`）。
- 第 4 / 5 / 6 章关卡：再加该章的模块。
- 改了某个测试模块：只跑它。改了求解器代码：全部。
- `test_c5_night_zone_d`、`test_c5_night_crosstime`、`test_c4_sixth_floor_light`（六楼光照，约 400–650 s，2026-12-05 拆出）三个巨型模块只在 `SOLVER=1` 时跑（`test_impact.py` 的 `GIANT`）。`SOLVER=0` 一个也不跑。
- 手动跑一部分：`cd Tools/LevelSolver && python3 run_tests.py -m '<模块正则>'`。

**6. 何时跑什么。**

| 时机 | 跑什么 |
|---|---|
| 开发中每一轮、提交前、分支合 main 后 | `Tools/verify.sh auto` |
| 每天一次 | `Tools/verify.sh full`。`auto` / `play` 发现 24 h 内没有绿灯 `full`（`Logs/verify-last-full`）就打印 `DAILY FULL DUE`，看到的会话在手头工作告一段落时跑；用户也可以晚上自己跑 |
| 一章 / 一关完成、交给用户试玩前 | `EXHAUSTIVE=<该章正则> Tools/verify.sh auto` |
| 里程碑（打包给用户、阶段结束） | `SOLVER=1 Tools/verify.sh full` + 构建 + 构建内 `-autoplay`（求解器全套约 4.5 h，可以过夜跑） |

- **不再「每次合 main 都跑全量」**。单纯 rebase、只改文档 / 着色器参数 / 截图后，已经绿的组不重跑。
- 并行 subagent 各自只跑 `auto`，最后由 lead 合并后跑一次。

**7. 测试淘汰。**
- 删掉一关时，它的测试一起删（`audit` 会提示点名了不存在的关卡 JSON 的测试）。
- 移出 `Chapters.json`、但文件保留的关卡：测试降到 `[Exhaustive]`。
- 冻结内容的重复断言（求解器已证明、构建内 `-autoplay` 已覆盖的整链流程）：降档或删除。
- 每个里程碑看一次 `test_shards.py slowest 20 <xml…>` 和 `audit`，处理新冒出的慢测试。
- **删测试前列清单给用户确认**；降档不用问。

**其他：**
- 分片：`SHARDS` 缺省 3（并行分片 `../NullSpace-shardN`）；**磁盘空闲 < 15 GB 时 verify 会自动降到 1**。
- 测试里要"真实时间"用 `Core/GameClock`；强制步长（`NULLSPACE_TEST_FPS=60`）后用 `TestRunClock.Restore()` 复原。
- 冒烟集写在 `verify.sh` 的 `SMOKE=`；手动收窄仍可用 `PLAY=LevelC3A Tools/verify.sh smoke`。PlayMode 过滤用正则（`;` 分隔的列表会跑出 0 项）。
- **不要在 `verify.sh` 运行时改它**：bash 是边读边执行的。

### 批处理（Editor 必须关闭；CI/验收以此为准）

```bash
# 从 JSON 生成场景
t 1500 unity run "$PWD" --editor-version 6000.3.28f1 -- -executeMethod NullSpace.EditorTools.LevelSceneGenerator.GenerateAllBatch -logFile Logs/generate.log
# 测试（退出码 0 = 全过，6 = 有失败）
# --filter NullSpace：manifest 的 testables 引入了 Input System 自带测试，过滤掉
t 900 unity test "$PWD" --mode EditMode --filter NullSpace --output TestResults/EditMode.xml
t 900 unity test "$PWD" --mode PlayMode --filter NullSpace --output TestResults/PlayMode.xml --timeout 900
# macOS 构建（会先重新生成场景）→ Builds/macOS/NullSpace.app
t 1700 unity build "$PWD" --target StandaloneOSX --execute-method NullSpace.EditorTools.BuildScript.BuildMacOS --log-file Logs/build-macos.log
# Windows 试玩包发 itch（构建 + butler 增量推送；游戏内主菜单有更新提示）：Documentation/Testing/Itch_Release.md
Tools/publish_itch.sh
# 运行构建；日志在 ~/Library/Logs/NullSpace/NULL SPACE/Player.log；-level <levelId> 直接打开指定关卡
open -n Builds/macOS/NullSpace.app --args -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -level Sandbox_Rotation_01
```

### 驱动正在运行的 Editor（Pipeline 包 com.unity.pipeline，端口 7800）

PlayMode 测试在 live Editor 里必须异步：`test run --mode playmode --filter NullSpace --async-tests true`，然后轮询 `test status` 直到 `status: completed`（同步调用会因进入 Play 模式的 domain reload 而断开）。

```bash
t 60  unity open "$PWD"                       # 启动 Editor
t 600 unity status --until-ready              # 等待 state=ready
t 30  unity command editor set_auto_tick --enabled true   # 注意是 --enabled（skill 文档写的 --enable 是错的）
t 60  unity command script recompile ; t 20 unity command script recompile_status   # 轮询到 completed
t 30  unity command console status            # groundTruth.consoleErrors 必须为 0
t 120 unity command script eval --code 'NullSpace.EditorTools.LevelSceneGenerator.GenerateAllMenu(); return 0;'
t 600 unity command test run --mode editor    # editor | playmode | all
t 60  unity command scene open --path Assets/_Project/Scenes/Sandbox_Greybox_01.unity
t 30  unity command editor.playmode start
t 60  unity command capture game_view --width 1280 --height 720 --output-path Screenshots/<name>.png   # 然后用 Read 看图
t 30  unity command editor.playmode stop
t 120 unity projects close "$PWD" --timeout 90   # 关闭 Editor（约 30 秒）
```

批量构建内容或 Play 模式探针用 `unity command script run --file AgentScripts/X.cs --entry X.Main`（文件放在 Assets 之外，避免触发导入）。例如 Play 模式下 `Teleport` 玩家、`SetPitch`、改重力，再截图验证。

## 已知坑

- **Library 损坏**：首次打开新工程时，若在导入未稳定时触发 `script recompile`，曾出现 URP / Core.Runtime 程序集从编译列表消失（`Shader.Find("Universal Render Pipeline/Lit")` 返回 null，ShaderGraph 报 `UniversalMetadata`）。修复：关闭 Editor → `rm -rf Library` → 批处理重新导入。
- 批处理日志里的 `[Licensing::Client] Error: HandshakeResponse` 是无害噪声（另一个通道已成功）。
- **构建"Succeeded"但 `totalErrors` 上万**（全是 `TypeDB: Class '…' was already registered`）：`Library` 缓存脏了（根因：工程在 iCloud 同步的 Documents 里，iCloud 生成了 `X 2.pdb` 这类冲突副本，见 Issues #14），产出的 `level0` 损坏，构建版本一启动就崩溃（Player.log：`level0 is corrupted … Position out of bounds`）。清 `Library/Bee` 没用，要整个 Library 重新导入。`BuildScript` 现在把 `totalErrors > 0` 当失败；每次构建后都要实际启动（`-autoplay`）看 Player.log。
- 重新导入 Library 时，**第一次批处理先跑生成器**（`GenerateAllBatch`），不要第一次就跑 `unity build` 或 `unity test`：Sprint 4 第一次直接用 build 导入，之后的 test 出现 URP / ShaderGraph 编辑器程序集丢失（`UnityEditor.Graphing` 找不到），和上面那条 Library 损坏是同一类问题。
- `unity test` / `unity build` / `unity run` 会启动独立 Editor 进程，同一工程的 Editor 必须先关闭。
- `capture game_view` 只能截 Editor；独立构建的窗口截图需要系统"屏幕录制"权限，目前通过 Player.log 验证。
- `unity projects create` 会默认加入 Cinemachine 等包；本项目已移除 cinemachine / visualscripting / collab-proxy / multiplayer.center。
- **胶囊"刚好接触"会被 Unity 当作 initial overlap**（distance 0，各方向都报），导致完全走不动。`PlayerMotor.CastCapsule` 用缩小半个 skin 的胶囊规避；改运动代码时别去掉。
- PlayMode 输入测试继承 `InputTestFixture`（需要 manifest `testables: ["com.unity.inputsystem"]`）。鼠标 delta 要用 `Set(..., queueEventOnly: true)`，否则会在下一帧被清零。
- 在 `InputTestFixture` 里用测试设备按 Esc 或滚轮，Input System 的 UI Toolkit 提供者（`InputSystemProvider`，UI 动作表的 Cancel/ScrollWheel）会抛 NullReferenceException。这是测试环境噪声，相关测试用 `LogAssert.ignoreFailingMessages`。
- `capture game_view` 有时截不到 UI Toolkit HUD（Sprint 2 没截到，Sprint 3 截到了）；HUD 文本主要靠测试（`HUDController.ToastText`、`ScannerView.Text`）验证。
- **PlayMode 测试进入 Play 模式后永远不动**（CPU 一直忙、日志停在 domain reload）：测试前置步骤里用 `NewSceneMode.Single` 开了新场景，把 Test Runner 自己的引导场景 `Assets/InitTestScene<guid>.unity` 换掉了，驱动测试的对象没了。生成器现在在已有已保存场景时用 Additive 生成并关闭；任何 `IPrebuildSetup` 都不要替换当前场景。批处理日志只在进程退出时才刷进 `~/Library/Logs/Unity/Editor.log`，所以 `unity test` 一律加 `--timeout`。被杀掉的运行会留下 `Assets/InitTestScene*`（已在 .gitignore），删掉即可。
- **`pgrep -f "Unity -batchmode"` 会匹配到自己这条 shell 命令**（命令行里含这串字），误以为有 Unity 在跑。用 `pgrep -f "^/Applications/Unity/Hub/Editor/.*Unity "`（只输出 PID），再用 `lsof -a -p <pid> -d cwd -Fn` 看是哪个工作区。**不要用 `pgrep -fl`、`ps … command` 或任何打印完整命令行的方式**：Unity 的命令行里带账号 accessToken，会泄露到会话记录里（2026-11-29 发生过）。也不要 `pkill` / `killall`。
- **在构建里用 `-level Level_0x` 试玩 / 探针会改写用户存档**（`LevelFlowDirector` 开局 `MarkReached` 写 `progress.json` 的 `currentLevel`）。探针优先用沙盒 / Prototype_01；用了序列关卡要事后恢复 `currentLevel`。
- 合成系统键鼠事件（Swift `CGEvent.post(tap: .cghidEventTap)`，本机已有辅助功能权限）可以驱动构建做输入探针；`postToPid` 发的键盘事件 Unity 收不到。只在构建是前台应用时发（否则会打进别的应用）；切到别的应用用 `open -a Finder`（`NSRunningApplication.activate` 在后台进程里不生效）。
- `InputTestFixture.runtime` 是 internal：测试里模拟失焦用 `ScheduleFocusChangedEvent(false/true)`。测试运行时里失焦**不会**复位键盘状态（S6C A/B 实测：旧逻辑下失焦期间 MoveInput 仍是 (0,−1)），所以游戏侧必须自己清输入。
- **屏幕锁定 / 显示器休眠时带窗口的 `-autoplay` 会永远卡在 `level_start` 之后**（PC 档 `vSyncCount = 1` 之后，窗口不出帧 = vsync 挂起，Prototype_01 也一样；根因是显示器休眠，不是游戏代码）。跑构建内 autoplay 时用 `caffeinate -dimsu`（**`-u` 只保持 5 秒，不防休眠**；2026-12-04 实测 `-batchmode -nographics` 在显示器休眠时也会整帧停住，第 6 章两次超时都发生在熄屏期间）；Editor 里的 `verify.sh` 不受影响。
- **Unity 6000.3 `JsonUtility` 会给缺省的嵌套对象字段一个"全默认实例"**（永远不是 null）：可选的嵌套结构（如 `Chapters.json` 的 `structure`）要按"全默认 = 缺省"防御；要区分"缺省"和"值为 0"就别用 JsonUtility（`LevelAudioMoods` 用的是小型手写解析器）。
- **UI Toolkit `<ui:Instance>`**：实例的 host 是一个独立的 relative 元素，默认高度 0，模板根里的 absolute 定位会解析到它身上，整个画面看起来被压扁 / 高度为 0。必须在实例上写内联 `position: absolute; left: 0; top: 0; right: 0; bottom: 0`（Settings 和 WingSelect 都这样做）。UXML 改动在 Play 模式里不会热重载；改了 UXML 后要强制重导入再重进 Play。
- **macOS 构建的可执行文件叫 `NULL SPACE`**（productName）：命令行跑构建内 autoplay 用 `"Builds/macOS/NullSpace.app/Contents/MacOS/NULL SPACE" -batchmode -nographics -autoplay -logFile <绝对路径>`；写错名字时 `perl … exec` 静默失败、退出码 0、没有日志。`unity build` 不接受 `--` 之后的自定义参数，要传 `-buildOutput` 之类时用 `unity run … -- -executeMethod … -buildTarget OSXUniversal -buildOutput …`。
- **`verify.sh` 的求解器测试**只在关卡数据 / 求解器有改动或 `SOLVER=1` 时跑；`play` / `full` **不会**自动跑（Issues #53）。全套 486 项约 86 分钟（2026-11-27），里程碑验收要带 `SOLVER=1` 或单独跑 `cd Tools/LevelSolver && /opt/miniconda3/bin/python3 -m unittest discover -s tests -q`。
- **外部试玩包发到公开仓库**时，提交作者用 GitHub noreply 邮箱（`<id>+<login>@users.noreply.github.com`），不要带出用户的真实邮箱。
- **数据解析器的报错要点名容器**：未知键 / 重复键的异常消息必须带上所在的关卡 id / 章 id / 翼 id（先定位条目再校验键，不要先全文扫描）。
- 生成器给 URP Lit 材质 `EnableKeyword("_EMISSION")` 在运行时不生效；需要"发光"的东西（已连接的膜、灯）用 `Universal Render Pipeline/Unlit`。

## 关卡流程、能力开关、试玩日志（Sprint 6B，SYS-01~03）

- **序列** `Core/LevelSequence`：按 `Resources/Chapters.json` 各章关卡顺序展开（第 1 章 01–06 + B 翼，之后各章）；06 结尾由 `EndingDirector` 接管。Build Settings 由生成器写成：`MainMenu`（生成物，无 JSON）→ 序列关卡 → 其余场景（Prototype_01、沙盒，只用于测试和 `-level`）。
- **主菜单** `UI/MainMenuView` + `UI/MainMenu.uxml`：继续（存档里的关卡）/ 新游戏 / 选关（已到达或前一关已完成）/ 退出。样式在 `UI/LevelFlow.uss`（不改 HUD.uss / Theme）。
- **全局门面（2026-11-18）**：标志 `UI/LogoMark`（Painter2D，两个错位方框）；主菜单开场动画（减少运动时跳过）；章节卡 / 章节通关画面是同一种横贯深蓝带，强调色按章（`ChapterView.Accent`）；`UI/LevelCardView` 每个章节关卡开场左下角显示“编号 | 关名 / 章”。**主菜单背景按存档所在章节**：第 1、2 章 = `ArtMenuBackdrop` 大厅；第 3、4 章 = 生成物 `Scenes/MenuBackdrop_ch<n>.unity`（`Editor/MenuBackdropScenes`：用该章一关照常生成再剥掉玩法，只留渲染 / 灯光 / 体积 / 光照设置 + `MenuBackdropAnchor` 机位），`Rendering/MenuBackdropSelector` 叠加加载并设为活动场景。改机位改 `MenuBackdropScenes.Variants`；新章节要背景就加一行。运行时才生成的视觉（光柱、门膜视图）不在背景里。**章末镜头** `Puzzles/ChapterOutroDirector`（PuzzleDirector 运行时挂上）：章节最后一关（无 ending 目标，即 06 以外）到达终点时，镜头从眼睛升起俯视玩家、穿出屋顶、拉远到整关俯瞰（所有 `RoomShell` 渲染器的包围球，仰角 32°、FOV 38）并缓慢环绕，`UI/ChapterOutroView` 上下黑边；`MoveSeconds` 4.5 s 后直接进 Complete（不黑屏），章节通关带叠在环绕画面上。期间关闭房间剔除；减少运动时仍走原来的黑屏淡出；Reset 在黑屏时把相机还给玩家。等章节通关画面的测试超时要加 `ChapterOutroDirector.MoveSeconds`。
- **关间流程** `Puzzles/LevelFlowDirector`（每个关卡场景都有）：序列关卡开始时存为"继续"关卡；完成（PuzzleDirector 已淡黑）→ 存档 → `LevelFlow.LoadLevel(next)`，下一关 `PuzzleDirector.FadeIn` 0.6 s。06 通关后由 `EndingDirector` 接管（后拉 + 标题）；**有下一章已发布时标题下出「继续第 N 章 / 主菜单」按钮，不再超时回主菜单**（Confirm / 跳跃 = 继续下一章；`EndingView.ChoiceVisible`，自动通关在计划的下一关是该章第一关时点继续）。任何章节完成时存档的“继续”指向下一章第一关（`LevelFlowDirector.CompleteChapter`）。暂停菜单和完成画面都有 MAIN MENU。不在序列里的关卡行为与以前完全相同。
- **存档** `Core/GameProgress`：`persistentDataPath/progress.json`（Editor 用 `progress-editor.json`），原子写入；测试用 `GameProgress.FilePathOverride` 指到临时文件（`LevelRobotFixture` 已处理）。
- **能力开关** 关卡 JSON `abilities: {scan, rotate, connect}`（缺省全开）→ 场景对象 `LevelInfo`。`PlayerInputController` 拦截关闭的动词，发 `VerbLocked` → HUD 锁形图标（无文字，`HUDController.LockIconVisible`）。
- **首次提示** 关卡 JSON `hints: [{on, show}]`，`on` ∈ LevelStart / DoorSpotted / RedDoorSpotted / FirstTraversal / EnterRotatableRoom，`show` ∈ Move / Scan / Rotate / Connect；每个触发一关一次，用过该动词即消失；不能提示被关闭的动词（校验报错）。缺省 = 原型行为（开局移动 + 隔窗看到门后提示扫描）。
- **UI 文案** 新文案走 `Core/UiText` 字符串键（`Resources/UiStrings.json`，中英都要；新增中文后重建字体子集），按键名仍从绑定取。
- **试玩日志** `Puzzles/PlaytestLog`：Player.log 里 `[Playtest] <event> level=<id> key=value…`，事件 level_start / rotate（dir、comfort、ok 或 rejected+reason）/ connect（source、target、ok+sealed 或 rejected+reason）/ traverse（entry 类别、exit 类别、compatible、exitSpeed，或 blocked）/ reset / level_complete（time、total、计数）；锁定动词 `[Playtest] locked verb=…`。
- **`-autoplay`** `Puzzles/AutoplaySession`：不带 `-level` 时从主菜单 New Game 起，01 → 06 由关间流程自动衔接（06 跑到结尾回主菜单），各关跑主解（`LevelAutoplays.cs`，基类 `AutoplayRunner`），检查存档，再跑 Prototype_01；带 `-level X` 只跑 X。用独立存档 `progress-autoplay.json`。Player.log：每关 `[Autoplay] PASS <level>`，最后 `[Autoplay] PASS all N level run(s)`，退出码 0/1。
- 关卡测试：`Level01/02/03PlayTests`（主解 + Levels_v0.2 每条错误路线 + Reset；03 视线约束用 `SocketGazeDiscovery.FindGazedSocket` 网格扫描）、`LevelFlowPlayTests`（主菜单 → 01→03 → 重启后继续；中途退出后继续）、EditMode `LevelFlowDataTests`。

## 每个 Sprint 的完成标准（GDD 9.4）

- 目标 Mac 上可运行，不依赖 Editor 特殊状态（跑一次 macOS 构建）。
- 核心空间数学有 EditMode 单测；PlayMode 测试覆盖一次真实操作流程。
- 提交前：`console status` 无错误，EditMode + PlayMode 全绿。
- 每次提交信息说明改动目的；已知问题记录为 Issue，不用临时 workaround 掩盖。
- GDD 范围边界（11.1）：不做 FOLD、实时 Portal 渲染、战斗、NPC 等。

## 原型关卡与谜题（Sprint 4，v1.1 §4）

- `Prototype_01.json`：A 6×4×12（出生 (0,0,−4.5)，东窗）、B 8 m 立方体（z = 20，轴 X，B_01 南墙固定、B_02 天花板红框 offsetZ 2.75）、C 8×4×8（x = 9，西窗、东墙 C_01、EXIT 垫）。初始连接 A_01↔B_01。整链 `-autoplay` 最后跑它。
- **PuzzleDirector**（场景 `PuzzleDirector`，每个关卡都有）：只验证目标状态（脚在 `GoalZone` 内即完成，不管操作顺序，GDD 3.7）。Reset Puzzle = 所有壳 `ResetPose()` + `RoomGraphManager.RestoreSnapshot`（关卡开始时 Start 里拍的快照：连接 + 已发现）+ 穿门状态清空 + 出生点，0.2 s 淡出/淡入，旋转或穿门进行中会等它结束。完成：提示音 → 1.5 s 淡黑 → `GameMenuView` 显示 PROTOTYPE COMPLETE（用时 / 旋转 / 连接数，再玩 = Reset）。日志行 `[PuzzleDirector] PuzzleComplete ...` 供试玩统计。
- **注视发现** `SocketGazeDiscovery`：别的房间的门在准星下 0.3 s，且视线**穿过窗玻璃**、没有其他遮挡 → 已发现（隔着打开的门洞不算）。HUD 提示：开局"移动/视角"，看到门后"[Tab] SCAN"。
- 扫描器是固定列宽的 UI Toolkit 表格（`scanner-col-*`），`ScannerView.Text` 保留纯文本供测试。
- **构建内巡检** `-tour menu|outro|ending`（`Puzzles/BuildTour`，2026-11-18）：在构建里自己截图（`-tourOut <dir>`）、记分段帧时（`[Tour] frames`）、经 Input System 发鼠标 / 键盘事件，不碰桌面和真键鼠；用独立存档 `progress-tour.json`。`menu -tourChapter N` 看第 N 章菜单背景；`outro -level X [-tourReduced]` 传送到终点看章末镜头；`ending -tourInput mouse|key` 点 06 片尾的「继续第 2 章」。窗口用 `open -W -g -n … --args -screen-fullscreen 0 …` 放后台跑，加 `caffeinate -u`。开垂直同步时 `unscaledDeltaTime` 被量化成 16.67 ms，看掉帧要看 `[FrameTimes] sec=` 的每秒帧数。
- **构建自动通关** `-autoplay`（`PrototypeAutoplay`）：在构建里按 §4.7 主解驱动游戏组件走完全程并 Reset，Player.log 写 `[Autoplay] PASS/FAIL`，退出码 0/1。
- v0.1 试玩包与验收（已归档）：`Documentation/Archive/v0.1/Playtest/Playtest_Kit_v0.1.md`、`Documentation/Archive/v0.1/Prototype_v0.1_Acceptance.md`；已知问题：`Documentation/Issues.md`（Issue 记在这里；仓库有 `origin`，但 Issue 不走远端）。

## 当前状态（快照，2026-12-04；每次里程碑覆盖重写，不要往下追加流水账）

- **交接（以它为准）**：先读 `Documentation/Handoff/Handoff_2026-12-01_Main.md`（main `bb77b69e`：第 4 章第二批、第 6 章 ③ 水 + ④ 修复 + 平台修复、第 6 章概念；EditMode 4155、PlayMode 全量 779 通过 / 3 跳过；审阅构建 `Builds/macOS-review-1201`）。更早的交接已移到 `Documentation/Archive/Handoff/`（只作历史）。
- **第 6 章（2026-12-04）**：三幕细设已定（`GDD/c6/zones/Act{1,2,3}_*.md`），阶段 2 大关小系统已合 main（契约 `Architecture/Ch6_Phase2_Systems_Contract.md`：`acts` 幕表、满池结冰、`sideQuests` 彩蛋、出口支线提示、`outro: "walk"`）。正式关卡 `Level_C6_SnowInn` 由 `Tools/LevelSolver/gen_c6_snowinn.py` 生成（改关卡改脚本再重跑，不手改 JSON；`--check` 比对；与细设的偏差写在脚本注释里）。**已上章节表**（ch6 雪宿 SNOW INN / 从傍晚到清晨，par 6，`SnowInn_v1`）：机器人主解 `LevelC6SnowInnAutoplay`（构建内约 205 s）+ PlayMode `MainSolution_DuskNightDawn_WalkDown`；四条支线 ①②③ 全部做完（石灯之铃、汤之仓库、无门之间、屋根裏），支线机器人在快档。美术：Codex 五个包经 `ArtParts.json` 挂入（**本工程按局部 Y 0 挂**）；室内编译房间目前只有 `Room_BATH`、`Room_GUESTC`（C6-01，陈设和房间一起烘光，源 `Tools/Blender/ch6/inn/props/*.blend`，位置在 `Data/Styles/SnowInnDressing.json`，hash 只含本房间那段 + 引用的 props），其余室内仍是灰盒，按 `Tools/Blender/ch6/inn/compile_level.sh <level> <rooms>` 逐批编译。Codex 另有 32 件候选（`Tools/Blender/ch6/inn/overnight_candidates/`，见其 SELECTION.md）未入关。未决：GUESTC 北墙空白、#87、#72。审阅构建（`~/Dev/NullSpace-c6merge`）已于 2026-12-09 清理磁盘时删除，需要时从分支 `playtest-1207` 重新构建。
- **章节表**（`Resources/Chapters.json`）：ch1 Art_v2 8 关（教学 01–05 + B 翼 2 关 + 终章 06）；ch2 Art_v2 11 关；ch3 Comic_v2 12 关（教学 T1–T3 FOLD、翼 A 双轴 / B 光束 / C 剪、终章 F1–F3，`wingsRequired: 2`）；ch4 School_v1 单关 `Level_C4_School`（5 层 41 间房 6 区 + 操场 `Room_YARD`）；ch5 Boullee_v1 单关 `Level_C5_Monument`（6 区 + 夜线）；第 6 章（雪宿，一关三幕）`Level_C6_SnowInn` 已生成但未上章节表（见上）。第 7 章：五个美术方向概念图（`Tools/Blender/ch7/ch7_directions.py`，温室 / 江南庭院 / 阶梯井 / 海岸 / 站台，不做档案馆），推荐温室与阶梯井，待用户定。用户规划：每章 6–12 关或一整关大谜题，首发至少 3 章；每章 = 教学 → 2–3 条翼 → 终章，完成任意 2 条翼解锁终章。
- **美术资产与过期规则**（改了关卡 JSON / 外观几何 / 风格参数后要重编，否则该房间回落并报警告）：
  - Art_v2 烘焙光照：`Editor/ArtBake.cs` + `Tools/Blender/art_bake/bake_all.sh`，资产 `Art/Baked/`，过期报 `[ArtBake] … STALE`；`NULLSPACE_ART_BAKE_OFF=1` 生成不套烘焙。第 2 章的烘焙只在本地、未入库（用户：等第 2 章定稿）。烘焙在 Art 风格的 Decorate 里做，之后才加的外观（如 ArtParts）不进烘焙输入。
  - 第 3 章编译房间：`Tools/Blender/comic/compile_level.sh <levelId>` → `Art/CompiledComic/`。第 4 章编译壳：`Tools/Blender/school/compile_level.sh`（改编译脚本 = 41 间房全量重编约 40 分钟）。第 5 章：`Tools/Blender/ch5/boullee/compile_level.sh <levelId>`。
  - 手工部件（2026-12-01）：Blender 做的成品件 `Art/Models/Parts/*.fbx`（源 `Tools/Blender/parts/*.blend`）由 `Data/Styles/ArtParts.json` 摆进关卡（`Editor/ArtParts.cs`，在风格 Decorate 之后，不进 Art_v2 烘焙）：`hide` 关掉被替换的生成零件、`blank` 处理运行时按名字改色的零件、`colors` 改槽位色 / unlit、`rename` / `nudge` 调子网格、`plateLight` 接压板灯条（`Rendering/PartPlateLight`）。第 4 章竖井灯箱 `LightBarDiffuser_<n>F`、304 高窗 `HighWindowCueRim` 由玩法代码按名字查找。`drop` 去掉模型里的指定子网格（多个包合成一关后穿进别的房间的远景山脊）。`swaps` 按风格整体替换：Art_v2（第 1、2 章）所有可旋转房间的 `AxisDisc_*` 换成轴座 `SM_Art_RotationAxisSeat_120`（2026-12-02 用户批准）。
  - 墙面关卡号位置在 `Data/Styles/LevelNumerals.json`（新 Art 关卡加一行）；第 3 章回访房间的画在 `Data/Styles/ComicPictures.json`。
  - 给用户看的概念图必须是引擎内或带光影的渲染；美术评审只拿第 5 章 Boullée 作基准。
  - **Blender 资产流程（2026-12-04）**：`Documentation/ArtBible/Blender_Asset_Pipeline.md`：brief + 机位 → 引擎内灰盒构图（lead 批准）→ 制作 → 自检（`Tools/Blender/qa/nullspace_asset_qa.py`、`Tools/art_check.py`、碰撞指纹、`Tools/art_shots.sh` 前后 / 参照三联图）→ 代理在自己的 worktree 交付。派活用 `Codex_Blender_Prompt.md`。`verify.sh` 每次先跑 `art_check.py`：ArtParts 引用的 FBX / .meta / 配方 / 贴图必须在 git 里（`ART_CHECK=warn` 只报不拦）；提交 ArtParts 前跑 `art_check.py --staged`。
- **共享系统要点**（细节见各自契约 / 代码注释）：
  - 第 3 章机制：FOLD（`kind:"Fold"`、`maxActiveFolds`）、双轴旋转（`allowedAxes` 1–2 根，预览里 V 切轴）、光束（关卡 `sun` + 壳上 `apertures`，`Sensor` 经 `IPowerSource` 供电）、剪（`kind:"Cut"` + 关卡 `cuts` 成对，按住 0.8 s）。能力开关 `abilities.fold / cut` 缺省 false。契约 `Architecture/Ch3_Mechanics_Contract.md`。
  - 大关系统（第 4 章起）：关卡 `zones`（红门 / 折痕只能同区互连）、区域存档点 `CheckpointDirector` → `checkpoint.json`、区域重置（重置键要按住 0.6 s，可按 Z 撤销；分区关卡里只重置本区，整关重来走暂停菜单 Restart，两次确认）、扫描器平面图页、`ZoneProgress` 阳光进度、`"open": true` 常开门洞、`sun.occlusion`、房间剔除（`"culling": true`，`-noroomcull` 关闭）。契约 `Architecture/Ch4_BigLevel_Systems_Design.md`。房间 id 要大写字母数字，不含 bad / good / exit / box / entry / goal / return。
  - 门洞背后空间（Issue #43）：传送门背后紧贴别的房间时人出不去；`Tools/LevelSolver/portal_clearance.py`，`check_level_json` 对带分区的 `Level_*` 报错。只给光用的地面舱口自动铺透光玻璃（`Rooms/LightOnlyHatch`）。
  - 穿模 / 空气墙（2026-12-15）：审计工具 `Editor/WalkClipAudit.cs`（`-executeMethod NullSpace.EditorTools.WalkClipAudit.AuditBatch -clipScenes <id,…> -clipOut <dir> -clipShots N`：从可站立点泛洪，报 CLIP = 身体穿进可见几何、WALL = 碰撞外看不到东西、FLOOR = 脚下没有可见地面；`LookBatch -clipLook "eye;target"` 出指定机位图）。第 7 章编译房间的家具只在 Shell 网格里，`OperaPropCollision`（生成器，OperaBackstage 之后）按三角形栅格化成 `Collision/ArtProps` 盒子（软材质除外、门洞出口盒保持空，`NULLSPACE_OPERA_PROPS_OFF=1` 关掉做对照）；第 8 章 `C8PropCollision`（DressCampaign 之后）；剧院夜街 `ParadoxWalkFinish.SolidDetails/SolidArt`（已存场景用 `ParadoxCampaignScene.AddSolidDetails` 补）。机器人路线要绕开家具和栏杆。
  - 困死提示：`Puzzles/StuckDetector` + `StuckSolver`（可达性上估，只在事件后判）。「箱子丢了」只认关卡数据里写明的卡死区 `boxTraps`（Issue #73，第 6 章 E2）：箱子静止在里面即判困死。`AutoplayRunner` 主解里判困即 FAIL；`LevelRobotFixture` 对没标 `[AllowStuck("原因")]` 的测试判困即失败。
  - 设置四个分页（`UI/Settings.uxml`、`SettingsView`）：`Core/DisplaySettings` 只在构建里应用（启动带 `-screen-*` / `-novsync` 时让位）；`Player/InputBindings` 改键（抢键互换，Esc / 鼠标键 / 滚轮保留，手柄不可改），测试里动过改键要 `InputBindings.ResetToDefaults()`；`SettingsView.cs` 里带引号的 `settings-xxx` 字面量会被 `GameSettingsTests` 当成 UXML 元素名检查，类名要拼接。
  - 构建：Release 用 LZ4HC、**不含 `Sandbox_*` 场景**（`-level Sandbox_X` 只在 Development 构建可用；`BuildScript.PlayerScenes`）；`BuildMacOS` 支持 `-buildOutput`。构建内整链 `-autoplay` 对结构化章节只跑教学 + 前 2 条翼 + 终章（`-allwings` 跑全部）。Windows 试玩发 itch（`Tools/publish_itch.sh`，见 `Documentation/Testing/Itch_Release.md`）。
- **工作方式**：lead 写契约与验收，本地提交，**逐个 `git add` 明确路径、暂存后立刻提交**（main 工作区和 itch 会话共用，曾把别人未测的改动扫进自己的提交）；不推送远端（用户点头才推）。`verify.sh` / `publish_itch.sh` 共用锁 `Logs/.verify.lock`；`unity build` / `unity run` 不走锁，先自己 `mkdir` 拿锁、跑完删。只在用户要求时开 subagent；外部代理（codex / agy / kimi）的可用性看 memory 与最新交接。
- **已知问题**：`Documentation/Issues.md`。
- **工程位置**：只在 `~/Dev/NullSpace` 工作；旧 iCloud 副本已废弃（Issue #14）。
