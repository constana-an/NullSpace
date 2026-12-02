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
| 声音素材 | **CC0** 素材库为主（来源、作者、许可记录到 `Documentation/ThirdPartyLicenses/`；**下载前先列清单请用户确认**），程序合成作为缺省回退 |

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
- 门 `wall` 可取 `Ceiling` / `Floor`（舱口，每块板最多一个）：`offset` 沿 +X、`offsetZ` 沿 +Z、`up` 用墙名给门的"上"（如 `"South"` = −Z）。门还有 `kind`（`Fixed` 缺省，Navy 框 / `Reconfigurable`，Signal Red 框）、`type`（SocketType，缺省 `Standard`）、`enabled`、`discovered`。关卡级 `connections: [{a, b}]` 是初始连接。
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

`Tools/verify.sh`（生成 + EditMode）、`Tools/verify.sh play`（再加 PlayMode）、`FILTER=NullSpace.Tests.PlayMode.XxxTests Tools/verify.sh play-only`。带锁（多个 agent 可同时调用，自动排队），只输出失败摘要；退出码 0 全绿 / 1 编译或生成失败 / 2 测试失败。

**分级测试（2026-11-09 用户要求）**：全量 `Tools/verify.sh play` 现在约 5 分钟（2026-11-10，Issue #35：`NULLSPACE_TEST_FPS=60` 固定步长 + 3 个并行分片 `../NullSpace-shardN`；`SHARDS=1` 单进程约 6 分钟 PlayMode）。测试里要"真实时间"用 `Core/GameClock`，强制步长后用 `TestRunClock.Restore()` 复原。新内容仍先跑小集合：

| 改动 | 跑什么 |
|---|---|
| 只加关卡 JSON / 该关自己的机器人测试 | `PLAY=LevelC3A Tools/verify.sh smoke`（EditMode 全部 + 冒烟集 + 名字以该前缀开头的 PlayMode 类，约 5 分钟） |
| 改了某个机制的代码 | 上面 + 该机制的测试类（`PLAY=` 或 `FILTER=… play-only`） |
| 改了共享运行时（PlayerMotor、穿门、RoomGraph、关卡流程、生成器） | `Tools/verify.sh play`（全量） |
| 里程碑（打包给用户试玩、阶段结束） | 全量 + 构建 + 构建内 `-autoplay` |

冒烟集写在 `verify.sh` 的 `SMOKE=`；PlayMode 过滤用正则（`;` 分隔的列表会跑出 0 项）。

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
- **屏幕锁定 / 显示器休眠时带窗口的 `-autoplay` 会永远卡在 `level_start` 之后**（PC 档 `vSyncCount = 1` 之后，窗口不出帧 = vsync 挂起，Prototype_01 也一样；根因是显示器休眠，不是游戏代码）。跑构建内 autoplay 时用 `caffeinate -u`（或 `-batchmode -nographics -logFile <file>`）；Editor 里的 `verify.sh` 不受影响。
- **Unity 6000.3 `JsonUtility` 会给缺省的嵌套对象字段一个"全默认实例"**（永远不是 null）：可选的嵌套结构（如 `Chapters.json` 的 `structure`）要按"全默认 = 缺省"防御；要区分"缺省"和"值为 0"就别用 JsonUtility（`LevelAudioMoods` 用的是小型手写解析器）。
- **UI Toolkit `<ui:Instance>`**：实例的 host 是一个独立的 relative 元素，默认高度 0，模板根里的 absolute 定位会解析到它身上，整个画面看起来被压扁 / 高度为 0。必须在实例上写内联 `position: absolute; left: 0; top: 0; right: 0; bottom: 0`（Settings 和 WingSelect 都这样做）。UXML 改动在 Play 模式里不会热重载；改了 UXML 后要强制重导入再重进 Play。
- **macOS 构建的可执行文件叫 `NULL SPACE`**（productName）：命令行跑构建内 autoplay 用 `"Builds/macOS/NullSpace.app/Contents/MacOS/NULL SPACE" -batchmode -nographics -autoplay -logFile <绝对路径>`；写错名字时 `perl … exec` 静默失败、退出码 0、没有日志。`unity build` 不接受 `--` 之后的自定义参数，要传 `-buildOutput` 之类时用 `unity run … -- -executeMethod … -buildTarget OSXUniversal -buildOutput …`。
- **`verify.sh` 的求解器测试**只在关卡数据 / 求解器有改动或 `SOLVER=1` 时跑；全量 play **不会**自动跑（以前文档这么写，但条件从没成立过，见 Issues #53）。全套 486 项约 86 分钟（2026-11-27），里程碑验收要带 `SOLVER=1` 或单独跑 `cd Tools/LevelSolver && /opt/miniconda3/bin/python3 -m unittest discover -s tests -q`。
- **外部试玩包发到公开仓库**时，提交作者用 GitHub noreply 邮箱（`<id>+<login>@users.noreply.github.com`），不要带出用户的真实邮箱。
- **数据解析器的报错要点名容器**：未知键 / 重复键的异常消息必须带上所在的关卡 id / 章 id / 翼 id（先定位条目再校验键，不要先全文扫描）。
- 生成器给 URP Lit 材质 `EnableKeyword("_EMISSION")` 在运行时不生效；需要"发光"的东西（已连接的膜、灯）用 `Universal Render Pipeline/Unlit`。

## 关卡流程、能力开关、试玩日志（Sprint 6B，SYS-01~03）

- **序列** `Core/LevelSequence`：`Level_01_Entry` → … → `Level_06_Outside`（共 6 关；06 结尾由 `EndingDirector` 接管，回主菜单）。Build Settings 由生成器写成：`MainMenu`（生成物，无 JSON）→ 序列关卡 → 其余场景（Prototype_01、沙盒，只用于测试和 `-level`）。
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

- `Prototype_01.json`：A 6×4×12（出生 (0,0,−4.5)，东窗）、B 8 m 立方体（z = 20，轴 X，B_01 南墙固定、B_02 天花板红框 offsetZ 2.75）、C 8×4×8（x = 9，西窗、东墙 C_01、EXIT 垫）。初始连接 A_01↔B_01。Build Settings 按字母序，构建默认打开它。
- **PuzzleDirector**（场景 `PuzzleDirector`，每个关卡都有）：只验证目标状态（脚在 `GoalZone` 内即完成，不管操作顺序，GDD 3.7）。Reset Puzzle = 所有壳 `ResetPose()` + `RoomGraphManager.RestoreSnapshot`（关卡开始时 Start 里拍的快照：连接 + 已发现）+ 穿门状态清空 + 出生点，0.2 s 淡出/淡入，旋转或穿门进行中会等它结束。完成：提示音 → 1.5 s 淡黑 → `GameMenuView` 显示 PROTOTYPE COMPLETE（用时 / 旋转 / 连接数，再玩 = Reset）。日志行 `[PuzzleDirector] PuzzleComplete ...` 供试玩统计。
- **注视发现** `SocketGazeDiscovery`：别的房间的门在准星下 0.3 s，且视线**穿过窗玻璃**、没有其他遮挡 → 已发现（隔着打开的门洞不算）。HUD 提示：开局"移动/视角"，看到门后"[Tab] SCAN"。
- 扫描器是固定列宽的 UI Toolkit 表格（`scanner-col-*`），`ScannerView.Text` 保留纯文本供测试。
- **构建内巡检** `-tour menu|outro|ending`（`Puzzles/BuildTour`，2026-11-18）：在构建里自己截图（`-tourOut <dir>`）、记分段帧时（`[Tour] frames`）、经 Input System 发鼠标 / 键盘事件，不碰桌面和真键鼠；用独立存档 `progress-tour.json`。`menu -tourChapter N` 看第 N 章菜单背景；`outro -level X [-tourReduced]` 传送到终点看章末镜头；`ending -tourInput mouse|key` 点 06 片尾的「继续第 2 章」。窗口用 `open -W -g -n … --args -screen-fullscreen 0 …` 放后台跑，加 `caffeinate -u`。开垂直同步时 `unscaledDeltaTime` 被量化成 16.67 ms，看掉帧要看 `[FrameTimes] sec=` 的每秒帧数。
- **构建自动通关** `-autoplay`（`PrototypeAutoplay`）：在构建里按 §4.7 主解驱动游戏组件走完全程并 Reset，Player.log 写 `[Autoplay] PASS/FAIL`，退出码 0/1。
- v0.1 试玩包与验收（已归档）：`Documentation/Archive/v0.1/Playtest/Playtest_Kit_v0.1.md`、`Documentation/Archive/v0.1/Prototype_v0.1_Acceptance.md`；已知问题：`Documentation/Issues.md`（Issue 记在这里；仓库有 `origin`，但 Issue 不走远端）。

## 当前状态（快照，2026-11-19；每次里程碑覆盖重写，不要往下追加流水账）

- **交接（2026-12-01 晚，最新，以它为准）**：先读 `Documentation/Handoff/Handoff_2026-12-01_Main.md`。main `bb77b69e` 已含第 4 章第二批、第 6 章 ③ 水 + ④ 修复 + 平台修复、第 6 章概念；全量 PlayMode 779/782（3 跳过）；用户已看过 ③ ④ 灰盒截图并通过。下一步：第 6 章三幕细设（用户确认）+ 大关小系统（换时段 / 彩蛋 id / 走下山）+ 美术。
- **交接（2026-11-29，已被上一条取代）**：先读 `Documentation/Handoff/Handoff_2026-11-29_Main.md`。主要几件事：
  - 集成分支 `int-all` `d57ef3f`（全量 PlayMode 663/663）**待合进 main**：它含第 5 章评审修复、第 5 章美术收口，以及第 6 章 P1 的冰滑、双面门、#59 夹具修复。
  - 主工作区有用户新会话未提交的第 5 章评审修复（117 个文件，含关卡 JSON 和编译房间），和 `int-all` 的同一批修复大面积重叠；合并前先问用户每项要哪版（交接 §2）。
  - 第 5 章视频留到 bug 修完后再录。
  - 第 6 章三个灰盒沙盒等用户试玩。
- **交接（2026-11-27 晚）**：主线新会话先读 `Documentation/Handoff/Handoff_2026-11-27b_Main.md`（试玩反馈修复、删拼图提示圆圈、录像工具 `-record`、待合并的美术石柱 / 门框、**大厅穹顶合拢过场没接进第 5 章**；用户要求新会话多用 subagent 省 token）。
- **交接（2026-11-27）**：主线下一个会话从 `Documentation/Handoff/Handoff_2026-11-27_Main.md` 开始（第 5 章夜线 P3 六区 + P4 夜间自动通关 `-autoplay -night` 已合进 main `51834e2`；规则 C：三道锁都锁存才入夜；美术线 Boullée 已合进 main `4693fa2`，**第 5 章风格 = `Boullee_v1`**（E2/E3/E4/N4/W3 仍灰盒）；里程碑：EditMode 3771、PlayMode 572/575（#54 偶发）、求解器 486、Release 292 MB、构建内整链 30/30 + 夜线 PASS；试玩说明 `Documentation/Testing/Playtest_Ch5_v0.1.md`）。
- **交接（2026-11-25）**：下一个会话从 `Documentation/Handoff/Handoff_2026-11-25.md` 开始（第 5 章整关阶段完成；美术线 `ch5-art` A1–A15 `1162f50` **已合并进 main**（2026-11-24，`--no-ff`），跨线改动和迁移见该文 §6，删除 `yawSteps` 的验收见 §7；美术线冻结，之后的美术改动在 main 上做）。`Handoff_2026-11-19.md` 仍有规矩与加章清单。
- **第 5 章（2026-11-24）**：`Level_C5_Monument`（致牛顿，一整关 6 区）已进 `Chapters.json`（ch5，**风格暂 Greybox**）；自动通关 `Puzzles/LevelC5MonumentAutoplay`（基类 `NavAutoplay`，主解 19 步）、机器人 `LevelC5MonumentPlayTests`；计步：缩放、转镜各 1 步（`PuzzleDirector.Moves`）。第二轮（用户定）：×½ 门口区进深随缩放、F_N 碎片移到门楣石 / 檐口（视觉对齐 3080 → 0）、副标题「白昼里的星空」。镜子**连续转动**已做（`Architecture/Ch5_Mirror_Continuous_Amendment.md`：按住曲柄转、角度窗口；影面支撑 0.34 m + 跳跃 2 m 模型，C# `ShadowStuckMap` 同规则；H / D / N 三面镜子的窗口见各区文档）；F_W1（书架）/ F_S1（两块立石）把碎片分到不同纵深。Boullée 样本 `Sandbox_Boullee_02` 已迁到连续转镜（`yawRange [-60, 52]`）；改它的 JSON 会让编译房间 STALE，要跑 `Tools/Blender/ch5/boullee/compile_level.sh Sandbox_Boullee_02`。旧 `yawSteps` 离散路径已删除（`4239583`，`Sandbox_Shadow_01` 改成连续，关卡 JSON 再写 `yawSteps` 直接报错；2026-11-25 验收）。

- **阶段**：章节化 + 第 3 章（12 关与结构化章节已完成，2026-11-14）。已提交：章节系统 v2、第 1 章 B 翼、第 2 章机制（箱子穿门）、折纸线 S16 细节轮（`3a71351`）、**第 3 章四个机制的运行时**（契约 `Architecture/Ch3_Mechanics_Contract.md` 已冻结，P1 `9b345fc` 纯逻辑 → P2a FOLD `7c2c54a` → P2b 双轴 `b961195` → P2c 光束 `3a82998` → P2d 剪 `015f150`）。
- **第 3 章机制（灰盒，可玩）**：FOLD（F / R3，折痕板 `kind:"Fold"`，`maxActiveFolds`，同房间可折，展开被占即拒绝）；双轴旋转（`allowedAxes` 1–2 根，预览里 V / 十字键下切轴，`RoomPose` 24 姿态，十字安全带）；光束（关卡 `sun` 世界系不动、壳上 `apertures` 随房间转、`Sensor` 固定装置经 `IPowerSource` 与压板 OR 供电、光穿已连接的门最多 4 次、玩家不挡光、开局无防抖）；剪（`kind:"Cut"` + 关卡 `cuts` 成对、紧贴不可旋转房间、按住交互 0.8 s、真开口不传送、Reset 恢复）。能力开关 `abilities.fold / cut` 缺省 false。沙盒：`Sandbox_{Fold,DualAxis,Beam,Cut}_01`（不在 Chapters.json）；`Sandbox_DualAxis_01` 不强制两轴（单靠门位做不到，翼 A 关卡要加约束 + 求解器）。
- **内容现状**：第 1 章 = 教学 01–05 + B 翼 2 关 + 终章 06；第 2 章 11 关已在章节表（另一会话负责）；第 3 章（2026-11-14 结构化）= `Resources/Chapters.json` 里的 12 关：teaching T1–T3、wings A（A1–A2）/ B（B1–B2）/ C（C1–C2）、`wingsRequired: 2`、finale F1–F3；章节风格 **`Comic_v2`**（Comic_v1 + Blender 编译房间；房间资产缺失或过期时该房间回落 Comic_v1 并警告；`NULLSPACE_STYLE_OVERRIDE` 仍可按关强制）。构建内整链 `-autoplay` 对结构化章节只跑教学 + 前 2 条翼 + 终章（`-allwings` 跑全部）。
- **第 3 章关卡（12 关全部完成，2026-11-14）**：教学 T1–T3（FOLD）+ 翼 A 双轴 / B 光束 / C 剪各 2 关 + 终章 F1 SUN TUMBLER（双轴 × 光束，含 A / B 翼引入房）、F2 LIGHT CUT（剪 × 光束 × FOLD，含剪 / 推箱引入房）、F3 ORIGAMI（一束光经立方体天窗 → 折痕 → 红门 → 剪口落进大厅，含侦察房）。概念 `GDD/Levels_C3_v0.1.md`，细设 `GDD/c3/Levels_C3_{T,A,B,C,F}_v0.2.md`（终章的 Unity 复核结论在 F 稿 §6）。全部在 `Data/Levels/Level_C3_*`（求解器 v2 证明 + 机器人 `LevelC3{T,A,B,C,F}PlayTests`，终章驱动 `LevelC3FAutoplays` 带 `Route` 可走每一族致命路线），`Tools/playtest_c3.sh <n>` 开关（1–12）。美术 = 连环画 G（`ArtBible/Chapter3_Comic_Direction.md`，Comic_v4：`Tools/Blender/comic/compile_level.sh <levelId>` 编译到 `Art/CompiledComic/`，改了关卡 JSON 或编译脚本要重编该关）；终章截图 `Screenshots/c3_finale/overview.jpg`（F3 奇观：剪开大厅墙洞后光柱射到花上）。终章验收（2026-11-14，#39 修复后）：Release 构建 0 错误 301 MB；构建内整链 `-batchmode -nographics -autoplay` 28 次运行全部 PASS（第 3 章跑教学 + 翼 A、B + 终章）、0 异常；F3 窗口模式实时帧率 2/2 PASS。第 2 章由另一会话做（11 关已入库，`Tools/playtest_c2.sh`）。
- **用户的规划（权威）**：每章 6–12 关，首发至少 3 章；第 1、2 章共用 Art_v2，第 3 章连环画 G（`ArtBible/Chapter3_Comic_Direction.md`，2026-11-13 定，折纸 D2 放弃）；02 与 03 之间不加过渡关；每章 = 教学关 → 2–3 条翼 → 终章，完成任意 2 条翼解锁终章；第 1 章 A、C 翼做完后 `wingsRequired` 改 2；第 2 章不做可选目标。第 3 章：教学 = FOLD；翼 A 双轴；翼 B 光束；翼 C 剪；终章串联。
- **折纸风格线**：编译器 v2（4–16 m 任意长宽、4 m 层高、多窗、地面舱口；不支持可旋转房、天花板舱口）；S16 对比图 `ArtBible/img/s16/S16_unity_vs_hero.jpg`（光柱边缘光、折纸箱、小标签、白膜、无窗棂重影已做）；剩余差距：大面墙 / 拱顶轻微斑驳、墙顶黑缝偏重、近景立方体偏平、托盘 / 灯 / 线缆 / EXIT 仍是 Paper_v1。帧时（M3）：720p 2.7 ms，原生 2880×1864 15.0 ms（填充率受限）。第 3 章机制的折纸外观（折痕板、折叠动画、光柱、感光板、剪口动画）尚未做。不用百分比自评。
- **精修轮（2026-11-19，用户试玩反馈的长清单，全部完成）**：#49 贴门框斜走穿过已连接的膜掉出地图（`DoorTraversalSolver.OpeningTolerance` 5 cm）；#50 注视发现把 #46 的 `ApertureGrate` 当遮挡（C3 A2 整链停住）。第 3 章：折痕打开后保留卷角 / 折线、光束照到闪亮边（`Rendering/ComicFoldGlow`），对折痕 / 剪口用 CONNECT 有专门提示；剪口从红剪刀处逐段变缝（`Rendering/ComicCutProgress`）；回访房间各一幅画（`Data/Styles/ComicPictures.json` + `cpictures.py`，普通房间不再挂画，用户定）。第 4 章（都是生成时叠加的渲染器，不改关卡 JSON、不重编房间）：室内陈设 `Editor/SchoolDressing.cs`（使用痕迹、301 地图册、503 作品展、G3 围挡、T5 洗手区 + 平面反射镜 `Rendering/PlanarMirror` 只在看得见时半分辨率渲染、阶梯教室按轴配色 `SchoolAxisMarkings`、403 玻璃）；外景 `Editor/SchoolExterior.cs`（树影、门洞背面贴片、风化、球网、能踢的足球、旗绳、竖井楼层号、大厅百叶 / 光柱随 `Sensor_LOBBY`）；可交互道具 `Scripts/Props/` + `Editor/SchoolProps.cs`（501 粉笔 / 板擦分层、N302 标本柜、BR3 窗、504 录音机、T5 龙头，声音全程序合成）；`SHD_School_Compiled` 的 `_CLIPBOX` 可按房间藏掉编译壳里的一个盒子；`Editor/SchoolMeshCompression.cs` 导入时压缩顶点格式（网格运行时内存 −24%，安装包几乎不变，用户决定不再继续压）。第 1 章 04 入口冷暗 / 出口暖格栅（`ArtWayLights`、`DoorLightSpill`）；第 2 章 F1 投递口示意牌（`ArtDoorDiagram`，被替换的标牌在烘焙前隐藏）。UI：拒绝提示可读（CONNECT 点名固定门、列出本房红门，重复时解释），HUD 字号加大 + 设置里 UI 缩放。
- **验证状态**（2026-11-19）：EditMode **3448/3448**；PlayMode 全量 495/501，6 项全是 #50（修后相关类全过）；Release 构建 0 错误 234 MB；构建内整链 `-autoplay` **29/29** PASS、0 异常、0 stuck。Windows x64 包（`BuildScript.BuildWindows` → `Builds/Windows/NullSpace/NullSpace.exe`，217 MB）已发到公开仓库 `constana-an/NullSpace-playtest` 的 Release 给外部试玩（#9 首次实测，等反馈）。
- **质量线第二步（2026-11-11，`31fe729`、`4e60000`，未推送）**：Art_v2 烘焙光照已铺开到 9 关 33 间房（路线 b：`Editor/ArtBake.cs` + `Tools/Blender/art_bake/bake_all.sh`，资产在 `Art/Baked/`，每米 ≥ 12 纹素的最小图集，EXR 26 MB，构建 149 → 169 MB；**改了关卡 JSON / 外观几何 / 风格参数后房间会报 `[ArtBake] … STALE` 并回落到未烘焙外观，要重跑 `bake_all.sh`**；`NULLSPACE_ART_BAKE_OFF=1` 生成不套烘焙）。可旋转立方体内部重做**取消**（用户：六面相同不是问题）。06 结尾城市 `Editor/ArtEndingCity.cs`（只在 06，带远景雾 `_DISTANCE_HAZE`）。无缝穿门的膜：CONNECT 当帧整张拍（那一帧原生分辨率约 58 ms）、对面箱子移动时按面刷新（每帧 ≤ 2 面）。详见 ArtBible §17.7、§18。验证：EditMode 3195，PlayMode 428，构建内 autoplay 9 关 PASS。未做：第 2 章关卡登记风格并烘焙（要先和第 2 章会话对）；箱子在膜后移动的画面没人亲眼看过。给用户看的概念图必须是引擎内或带光影的渲染，平涂示意图无法判断。
- **质量线 2D（2026-11-11，`2ff07fa`，未推送）**：穿门膜在箱子移动的当帧重拍它覆盖的全部立方体面（原来每帧 2 面，跨面处箱子被切开）；线缆供电脉动已做（`SHD_CablePulse` + `Rendering/CablePulse`，压板压下时显示）；膜流动、灰尘、头顶管廊不做；墙面关卡号（D1）已做，方案 A（`Editor/ArtLevelNumeral.cs`，位置在 `Data/Styles/LevelNumerals.json`，不进烘焙输入；新 Art 关卡要加一行）。第 2 章 49 间房已烘焙（EXR 37 MB）但**只在本地、未入库**（用户：等第 2 章定稿再入库；关卡一改对应房间就过期，重跑 `bake_all.sh`）。Art 标牌遇到字形库没有的字符改用灰盒 TextMesh（警告）。**注意**：`c9fe19d`（第 2 章接入 Chapters.json，WIP）之后第 2 章 11 关经章节表走 Art_v2（未烘焙、标牌多为灰盒字），EditMode 14 项、`Level06PlayTests` 2 项失败都来自那次提交，等第 2 章会话收口。推箱子时原生分辨率帧时未量。音频（第三步）用户说先不做。**里程碑验收（2026-11-11，`8dec38a` + 烘焙排序修复）**：EditMode 3198/3198；PlayMode 全量 424/429（5 项失败都来自第 2 章走 Art_v2 / 已发布：`Level06PlayTests` 2 项的 GameCompleted 断言、`LevelFlowPlayTests` autoplay 期望最后一关是 06、`LevelC2A1/A2PlayTests` 各 1 项要求标牌是 TextMesh，而 Art 把字形库支持的标牌做成网格；归关卡线）；Release 构建 0 错误 202 MB（含本地的第 2 章烘焙）；构建内 autoplay 18 关 PASS、0 异常。`ArtBake` 修了同名对象排序不稳导致哈希跳变的问题（`Level_C2_A2` 的烘焙时套时不套）。帧时（M3，原生 2880×1864 全屏，构建内 autoplay）：开垂直同步时 03 关稳定 60 帧，只有两次 CONNECT 各一帧 67 ms / 34 ms；第 2 章 T1（箱子穿门、在膜后移动）稳定 60 帧、最长帧 17.7 ms、无尖峰；01 关关垂直同步 11.6 ms（p95 12.2）。关垂直同步时 03 关和 C2 T1 的帧间隔呈双峰（中位 5 ms、p95 46 ms，平均仍约 11 ms），01 关没有，原因未查，开垂直同步时不出现。
- **质量线第五步·设置项（2026-11-11）**：设置界面改成四个分页 GAME / DISPLAY / AUDIO / CONTROLS（`UI/Settings.uxml`、`SettingsView`）。`Core/DisplaySettings`：显示模式、分辨率、垂直同步、帧率上限，PlayerPrefs，**只在构建里应用**（Editor / batchmode 不动窗口；启动带 `-screen-*` 或 `-novsync` 时让位）。`Player/InputBindings`：15 个键鼠动作可改键，存 Input System 的 override JSON，`PlayerInputController` 在 Awake 和 `InputBindings.Changed` 时加载；**抢键互换**（用户定），Esc / 鼠标左右键 / 滚轮保留，手柄不可改。主菜单没有玩家，按键表由生成器塞给 `MainMenuView.Actions`。`SettingsView.cs` 里带引号的 `settings-xxx` 字面量会被 `GameSettingsTests` 当成 UXML 元素名检查，类名要拼接。未验：构建里真实切换分辨率 / 全屏（读的是用户自己的偏好设置）。测试里动过改键要 `InputBindings.ResetToDefaults()`。
- **构建体积（2026-11-14）**：Release 构建 300.9 → **150.4 MB**。① Release 用 `BuildOptions.CompressWithLz4HC`（Development 不压缩），300.9 → 165.4 MB，关卡加载时间不变（约 0.1 s）；② 第 3 章连环画光照遮罩 `CompiledComic/**/Light.png`：导入器 `ComicCompiledImport` 把 R（主光）/ G（吊灯）按阈值折成一个通道（0.5 = 亮暗分界）存成 **BC4**，着色器只读 `.r`、阈值 0.5（原 `_KeyThreshold` / `_LampThreshold` 属性已删）；纹理未压缩体积 138 → 97 MB，盘上 −4.9 MB，硬边对比 `Screenshots/build_size/lightmask_compare.jpg` 无可见差异；③ **Release 不含 `Sandbox_*` 场景**（`BuildScript.PlayerScenes`；Build Settings、Editor、测试和 `-developmentBuild` 仍含全部，`-level Sandbox_X` 只在 Development 构建可用），Sandbox_Paper_01 的编译美术随之不进包；Prototype_01 保留（整链 `-autoplay` 最后跑它）。`BuildMacOS` 支持 `--output-path`（`-buildOutput`），比较体积 / 不想覆盖正在试玩的 `Builds/macOS` 时用。
- **困死提示（2026-11-14）**：`Puzzles/StuckDetector`（`PuzzleDirector` 运行时挂上，不进场景数据）+ 纯逻辑 `StuckSolver`：只在事件后（穿门、连接 / 折 / 剪、供电变化、旋转提交、箱子穿门、换房间、Reset / Undo、开局）延迟 0.3 s、站稳时判一次；可达性是**上估**（可旋转房所有门可走、可达范围有箱子则所有门可走、红门可连任何同型红门、折痕可折任何折痕、剪口两侧都可剪、忽略发现与能力开关；光束只对不经过“可变房间”的光束精确，否则按房间连通上估，可变房间有窗 / 天窗即视为任意传感器可亮）；室外 / 无顶 / 侧向重力房间、玩家重力与房间不符时永不报。困住 3 s 后 HUD 显示 `hud.stuck`（按键名取自 ResetPuzzle 绑定），日志 `[Playtest] stuck level= room= after= held=`。**护栏**：`AutoplayRunner` 在主解里一旦判困就 FAIL（`AllowStuck` 只给致命路线）；`LevelRobotFixture` 的 TearDown 对没标 `[AllowStuck("原因")]` 的测试判困即失败。只判玩家被困，不判“箱子永久丢失”（第 2 章式死局）。验证：EditMode 3294/3294；PlayMode 全量只剩已知 4 项失败；构建内整链 autoplay 28/28 PASS、0 条 stuck；截图 `Screenshots/stuck_hint/prompt.png`。
- **工作方式**：lead 写契约与验收、本地提交（逐个写路径，**不要 `git add -A`**：同一工作区有多个会话，曾把别人未测的改动扫进自己的提交）；不推送远端（用户点头才推）。外部代理：**codex 额度已用完（2026-11-10）**；**Antigravity CLI `agy` 可用**（`agy -p "<prompt>" --mode accept-edits`，在临时 worktree 里用，按 codex 的补丁流程合回，是否能跑 Unity 未验证，先当不能）；kimi 只做小任务；Claude subagent 做美术、难题和改测试。不改系统设置。
- **已知问题**：`Documentation/Issues.md`。开放：#9 Windows 实测（试玩包已发出）、#22、#25 真机鼠标灵敏度、#28 06 箱子站位（可降级）。
- **下一步**：① 第 3 章用户试玩（终章 F1–F3）；② #37 推轴随帧率变化（低优先）；③ 第 3 章机制的连环画外观收尾（Q 的吊灯碰天花板舱口框等）；④ 第 1 章 A / C 翼；⑤ 检查点与扫描器规模；⑥ 外部试玩。门牌（`DoorNameplate`，名字 `<房间>-<序号>`，`DoorLabels`）已做，扫描器 / 提示同名；新关卡的 socketId 可以随便起，玩家看不到。
- **第 4 章（教学楼，一整关大谜题；2026-11-15 阶段 2 系统完成，阶段 3 关卡细设完成、待用户确认）**：契约 `Architecture/Ch4_BigLevel_Systems_Design.md`（含文末澄清），概念 `GDD/c4/Level_C4_Concept_v0.1.md`。已有：关卡 `zones`（红门 / 折痕只能同区互连，折叠上限按区）、区域存档点（`CheckpointDirector` + `WorldSnapshot` → `checkpoint.json`，只在站稳到达存档点时写）、区域重置（`PuzzleDirector.RequestZoneReset`，Reset 键在分区关卡里重置本区域；“从头开始本关”要按两次）、扫描器分区列表 + 平面图页（Tab 循环）、区域横幅、阳光进度（`ZoneProgress`、`ProgressLamp`）、常开门洞（`cuts` 对 `"open": true`）、`sun.occlusion`（`Spatial/SunOcclusion`）、分区关卡掉出后回本区域存档点、房间剔除（只对 `"culling": true` 的关卡，`-noroomcull` 关闭；测量见 `GDD/c4/Scale_Measurement.md`，只有 Editor 数字）。求解器按区求解（`--zone` 等，见 `Tools/LevelSolver/README.md`）。沙盒：`Sandbox_Zones_01`、`Sandbox_Scale_01`（60 间房）、`Sandbox_Shaft_01`。验证（`7c0e317`）：EditMode 3391；PlayMode 全量只剩 4 项已知失败（另见 Issues #41 偶发）；Release 构建 0 错误 150.5 MB；构建内整链 autoplay 28/28 PASS。房间 id 要大写字母数字，不含 bad / good / exit / box / entry / goal / return。 **阶段 3**：`Level_C4_School`（5 层 41 间房 6 区，未进 Chapters.json）定稿 `GDD/c4/Level_C4_School_v0.3.md`（各区细设 `GDD/c4/zones/`，总图 v0.2 是历史）；数据 = `Tools/LevelSolver/gen_c4_school.py` 输出，各区内容在 `c4_school/zone_<区>.py`，改完重跑生成器（`--check` 比对）、`trace_c4_school.py`（`RESULT OK`）、`draw_c4_school.py`、求解器测试 `tests/test_c4_*.py`（每区命令见 `Tools/LevelSolver/README.md`「Zone exit conditions — final」）。**门洞背后空间规则（Issue #43，已修）**：传送门背后紧贴别的房间时人出不去（触发面在墙中心面，胶囊要伸出墙外 0.225 m）；`Tools/LevelSolver/portal_clearance.py`，`check_level_json` 对带分区的 `Level_*` 报错（`PORTAL_CLEARANCE_PENDING` 必须为空，只给光用的门进 `PORTAL_CLEARANCE_ACCEPTED`），`solve.py --physical-doors` 按状态过滤。审计修了三处：E 连廊北端缩短 0.5 m、A 低处折痕移到南外墙、B 在 404 加第二只箱子作无光出口（`403_rF` 只给光用）。只给光用的地面舱口（正下方紧贴别的房间外壳）生成时自动铺一块与地面齐平的玻璃（挡人和箱子、不挡光和准星），踩上去提示“只透光”（`Rooms/LightOnlyHatch`，#47；新出现一扇要改 `LightOnlyHatchTests`）。
- **第 4 章阶段 4–5（2026-11-17，`cf226b4`）**：`Level_C4_School` 已进 `Chapters.json`（ch4「止于至善」，单关，风格 `School_v1` = Greybox + Blender 编译壳，`Tools/Blender/school/compile_level.sh`，改编译脚本 = 41 间房全量重编 36–40 分钟）。自动通关 `Puzzles/LevelC4SchoolAutoplay`（`Nav` 网格寻路绕家具；`StopAfter` / 三个变体开关），机器人 `LevelC4SchoolPlayTests` 5 项；机器人全程 120 s 游戏时间。阶段 5 修了两处共享运行时：旋转中的壳不再认领外面的箱子（#44）、被挡在门平面后 1.5 cm 的身体按上一帧速度判穿门（#45）。验证：EditMode 3407；PlayMode 全量 = 已知 4 项 + #41 偶发；Release 225.2 MB；构建内整链 autoplay 29/29 PASS。交接与未验清单：`ArtBible/Chapter4_School_Handover.md` §11–§13。待做：真人试玩、§13 表里“没验”的项。
- **第 4 章操场（2026-11-17，用户选方案 A）**：出口之后接可自由走的室外 `Room_YARD`（`type: Exterior`），门廊南墙开常开门洞（`open` 剪口对），终点移到足球场中圈。边界是 `Yard_*` Block：三面 2.2 m 围墙 + 楼前 1.8 m 栏杆（1.3 m 绿篱会被跳过）。`sun.occlusion` 现在允许重力 −Y 的室外房间并跳过它（C# / Python 同步）；`solve.py` 只在分区关卡里把室外房间当普通房间；两个 school 编译器都跳过室外房间（房间编译器曾把它当成 8 m 邻居盒子，挡阳光、吞掉门廊外立面）。机器人 `ProbeYardEdges` 会四边跑跳。细节见 `GDD/c4/zones/Zone_L_v0.2.md` §7、交接 §14。
- **工程位置**：只在 `~/Dev/NullSpace` 工作；旧 iCloud 副本已废弃（Issue #14）。
