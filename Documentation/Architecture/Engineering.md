# 工程约定与机制索引

按改动查对应章节。下文路径相对仓库根或 `Assets/_Project/`。版本和 Sprint 标记表示约定的来源。查现状以本工作树的生成源、章节表、代码和测试为准。发行前另看[测试分级](../Testing/Verification.md)和[已知问题](../Issues.md)。

设计基线见 [v1.0 第 3、7、8、9 章](../GDD/NULL_SPACE_GDD_v1.0.pdf)、[v1.1 修订](../GDD/GDD_v1.1_amendments.md)及各章已批准的机制契约。按 [v0.2 §0.3](../GDD/Levels_v0.2.md)，WALL 出口速度上限为 8 m/s，空中转向只加速不刹车，箱子沿房间轴向推。原版 03 为瞭望间，05 为空中重连，06 有箱子供电。

## 技术栈与资源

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
| 平台 | macOS 优先（Universal：Intel + Apple Silicon）；Windows 包须在 Windows 机器实测 |
| 版本控制 | Git + Git LFS（规则见 `.gitattributes`） |
| UI 语言 | Vertical Slice 起**中英双语**（自有 `UiText` + `Resources/UiStrings.json` 字符串表（不用 Unity Localization）+ CJK 字体子集，设置里切换） |
| 外部素材 | **可以直接下载**声音、模型、贴图、字体等，不必先问用户（2026-12-04 用户定，覆盖原「下载前先列清单请用户确认」）。条件：许可允许商用和修改（CC0 优先；CC-BY 要署名）；不用从其他游戏 / 影视里扒出来的、或没有明示许可的素材；下载当时就在 `Documentation/ThirdPartyLicenses/README.md` 登记（来源 URL、作者、许可、SHA-256、修改、使用范围）。模型原件放 `Tools/Blender/third_party/<名称>/`（LFS 入库），经 Blender 改成本章风格后再按资产流程进 Parts。声音仍可用程序合成作缺省回退 |

## 目录约定（GDD 8.1 + 补充）

```
Assets/
  _Project/
    Art/{Models,Materials,Textures,Shaders}/
    Audio/
    Data/Levels/          # 关卡 JSON（有生成脚本时以上游为准）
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

## 并行开发时的文件归属

| 线 | 可以修改 | 只读 |
|---|---|---|
| A 美术 | `Art/**`、`Scripts/Rendering/**`、`Editor/LevelPresentationBuilder.cs`（及新的风格类）、`Editor/ModuleImport*`、`Tools/Blender/**`、`ScriptableObjects/SO_LevelStyle_*`、`Data/Styles/**`、`UI/Theme*.uss`、`Settings/PC_Renderer.asset`、`Settings/*Volume*`、`NullSpacePalette.cs`、`Rooms/IRoomPartRenderer.cs` | 关卡 JSON、玩法代码 |
| B 关卡 | `Data/Levels/**`、`Scripts/{Core,Player,Spatial,Rooms,Puzzles}/**`、`Editor/LevelGameplayBuilder.cs`、`LevelLayout.cs`、`UI/*.uxml`、`Tests/**` | `Art/**`、外观层 |
| C UI / 音频 | `UI/**`（除 `Theme*.uss`）、`Audio/**`、`Scripts/UI/**`、`Scripts/Audio/**`、Localization 资产 | 其他 |

并行时各用独立工作树和 Library，首次导入先跑生成器，测试和构建错峰。上表是分工基线。交叉文件（如 UXML）由本轮指定的负责人合入，其他人交明确的差异。合并前后按[验证手册](../Testing/Verification.md)核对影响范围。

## 关卡数据与房间坐标约定

- `Assets/_Project/Data/Levels/*.json` → `LevelSceneGenerator` → `Assets/_Project/Scenes/<levelId>.unity`，并重写 Build Settings 场景列表。
- 手写关卡改 JSON 后重新生成。有生成脚本时改脚本，重建 JSON 并核对差异，再生成场景。生成的场景是构建产物，禁止手改。**以下生成物不入库**：场景、`ProjectSettings/EditorBuildSettings.asset`、`Art/Materials/MAT_Greybox_*` / `MAT_Preview_Line` 都在 `.gitignore` 里；`PF_Player.prefab` 仍入库。`BuildScript` 构建前会生成；PlayMode 测试用 `[PrebuildSetup(typeof(GeneratedScenesSetup))]` 在进 Play 模式前生成（新的加载关卡场景的测试 fixture 都要加这个属性）。
- **生成器分两层**（Sprint 5，`VerticalSlice_v0.2_Plan.md` §3）：`LevelSceneGenerator` 只编排；`LevelGameplayBuilder` 建房间壳、碰撞、Socket、目标触发区、设备、玩家和所有运行时对象，产出 `LevelBuildContext`；关卡的 `ILevelStyle`（见 `LevelPresentationBuilder.cs`）负责外观：每个房间零件经 `IRoomPartRenderer` 渲染，`Decorate` 再加灯光、标牌、EXIT 垫、膜材质、相机背景、环境光。
- 外观层契约：零件渲染器为每个 `BoxSpec` 建一个**同名** GameObject，带 Renderer（膜、门框、安全带在运行时按名字查找并改色），**不得加碰撞体**（`GreyboxRoomBuilder` 和 `LevelPresentationBuilder.Decorate` 都会检查并抛异常；`PresentationContractTests` 覆盖）。哪个关卡用哪个风格写在 `Data/Styles/LevelStyles.json`（缺省 Greybox），不进关卡 JSON。
- 生成器重构后用 `LevelSceneFingerprint.GenerateAndDumpBatch -fingerprintOut <dir>` 导出每个场景的逐对象文本指纹，前后 diff 证明场景不变；美术改动可以只 diff `Collision/` 行，证明碰撞没动。
- Room 局部坐标：原点 = 地板顶面中心（Pivot）；`size` = 室内宽(x)×墙高(y)×进深(z)。North=+Z，South=−Z，East=+X，West=−X。
- 门 `offset` 沿墙测量：North/South 沿 +X，East/West 沿 +Z；`width/height` 为门框内净尺寸，默认 `DoorLayout.StandardOpening` = 2.2（v1.1 Q3，所有门都是 2.2 m 正方形）。
- 层级（GDD 7.5）：`RoomRoot/{Geometry, Collision, DoorSockets/Socket_*, GravityFrame, RotationPivot, InteractionPoints}`。Geometry 只有渲染器，Collision 只有简化 BoxCollider（GDD 8.2）。Socket 的 forward 指向房间外。
- 纯几何计算在 `GreyboxRoomSolver`（无 GameObject，可单测）；实例化在 `GreyboxRoomBuilder`。
- JSON 还支持 `"ceiling": true`（封顶，重力可变时必需，生成器会加一盏房间点光源）和关卡级 `interactables`（例如  `DebugToggle`）。
- 房间级 `windows: [{wall, offset, elevation, width, height}]`（v1.1 Q7）：墙上开口 + Navy 框 + 玻璃（手写 `SHD_Glass`；碰撞体挂 `WindowGlass`，挡人不挡视线）。可旋转房间禁止开窗（§1.3.4），与门重叠会报错。
- 关卡级 `goal: {roomId, center, size}`（center = 房间局部的底面中心，房间不可旋转）→ `InteractionPoints/Goal_<房间>`：`GoalZone` + 发光 EXIT 垫 + Peach 天窗聚光灯。关卡级 `signs`（TextMesh 灰盒标牌）。
- 房间级 `gravity`（CellGravity，世界系，默认 (0,−1,0)）和 `rotation: { allowedAxes: ["X"], initialQuarterTurns, safetyMargin }`。可旋转房间按原型约定为封顶立方体，原型单轴垂直于重力。双轴、折叠等按[第三章机制契约](Ch3_Mechanics_Contract.md)和当前校验器判断，不把原型单轴限制套到所有关卡。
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
- 交互：相机中心射线，最近的非 trigger 碰撞体挡住射线；目标实现 `NullSpace.Core.IInteractable`。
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

## 关卡流程、能力开关、试玩日志（Sprint 6B，SYS-01~03）

- `Core/LevelSequence` 按 [Chapters.json](../../Assets/_Project/Resources/Chapters.json) 的顺序读取关卡。生成器写 Build Settings，`MainMenu` 无关卡 JSON。关卡文件存在不代表已进入正式章节，Release 另按 `BuildScript.PlayerScenes` 过滤。
- **主菜单** `UI/MainMenuView` + `UI/MainMenu.uxml`：继续（存档里的关卡）/ 新游戏 / 选关（已到达或前一关已完成）/ 退出。样式在 `UI/LevelFlow.uss`（不改 HUD.uss / Theme）。
- **全局门面（2026-11-18）**：标志 `UI/LogoMark`（Painter2D，两个错位方框）；主菜单开场动画（减少运动时跳过）；章节卡 / 章节通关画面是同一种横贯深蓝带，强调色按章（`ChapterView.Accent`）；`UI/LevelCardView` 每个章节关卡开场左下角显示“编号 | 关名 / 章”。**主菜单背景按存档所在章节**：第 1、2 章 = `ArtMenuBackdrop` 大厅；第 3、4 章 = 生成物 `Scenes/MenuBackdrop_ch<n>.unity`（`Editor/MenuBackdropScenes`：用该章一关照常生成再剥掉玩法，只留渲染 / 灯光 / 体积 / 光照设置 + `MenuBackdropAnchor` 机位），`Rendering/MenuBackdropSelector` 叠加加载并设为活动场景。改机位改 `MenuBackdropScenes.Variants`；新章节要背景就加一行。运行时才生成的视觉（光柱、门膜视图）不在背景里。**章末镜头** `Puzzles/ChapterOutroDirector`（PuzzleDirector 运行时挂上）：章节最后一关（无 ending 目标，即 06 以外）到达终点时，镜头从眼睛升起俯视玩家、穿出屋顶、拉远到整关俯瞰（所有 `RoomShell` 渲染器的包围球，仰角 32°、FOV 38）并缓慢环绕，`UI/ChapterOutroView` 上下黑边；`MoveSeconds` 4.5 s 后直接进 Complete（不黑屏），章节通关带叠在环绕画面上。期间关闭房间剔除；减少运动时仍走原来的黑屏淡出；Reset 在黑屏时把相机还给玩家。等章节通关画面的测试超时要加 `ChapterOutroDirector.MoveSeconds`。
- **关间流程** `Puzzles/LevelFlowDirector`（每个关卡场景都有）：序列关卡开始时存为"继续"关卡；完成（PuzzleDirector 已淡黑）→ 存档 → `LevelFlow.LoadLevel(next)`，下一关 `PuzzleDirector.FadeIn` 0.6 s。06 通关后由 `EndingDirector` 接管（后拉 + 标题）；**有下一章已发布时标题下出「继续第 N 章 / 主菜单」按钮，不再超时回主菜单**（Confirm / 跳跃 = 继续下一章；`EndingView.ChoiceVisible`，自动通关在计划的下一关是该章第一关时点继续）。任何章节完成时存档的“继续”指向下一章第一关（`LevelFlowDirector.CompleteChapter`）。暂停菜单和完成画面都有 MAIN MENU。不在序列里的关卡行为与以前完全相同。
- **存档** `Core/GameProgress`：`persistentDataPath/progress.json`（Editor 用 `progress-editor.json`），原子写入；测试用 `GameProgress.FilePathOverride` 指到临时文件（`LevelRobotFixture` 已处理）。
- **能力开关** 关卡 JSON `abilities: {scan, rotate, connect}`（缺省全开）→ 场景对象 `LevelInfo`。`PlayerInputController` 拦截关闭的动词，发 `VerbLocked` → HUD 锁形图标（无文字，`HUDController.LockIconVisible`）。
- **首次提示** 关卡 JSON `hints: [{on, show}]`，`on` ∈ LevelStart / DoorSpotted / RedDoorSpotted / FirstTraversal / EnterRotatableRoom，`show` ∈ Move / Scan / Rotate / Connect；每个触发一关一次，用过该动词即消失；不能提示被关闭的动词（校验报错）。缺省 = 原型行为（开局移动 + 隔窗看到门后提示扫描）。
- **UI 文案** 新文案走 `Core/UiText` 字符串键（`Resources/UiStrings.json`，中英都要；新增中文后重建字体子集），按键名仍从绑定取。
- **试玩日志** `Puzzles/PlaytestLog`：Player.log 里 `[Playtest] <event> level=<id> key=value…`，事件 level_start / rotate（dir、comfort、ok 或 rejected+reason）/ connect（source、target、ok+sealed 或 rejected+reason）/ traverse（entry 类别、exit 类别、compatible、exitSpeed，或 blocked）/ reset / level_complete（time、total、计数）；锁定动词 `[Playtest] locked verb=…`。
- 构建内 `-autoplay` 的执行计划、存档、选翼与证据见[验证手册](../Testing/Verification.md)。
- 关卡测试：`Level01/02/03PlayTests`（主解 + Levels_v0.2 每条错误路线 + Reset；03 视线约束用 `SocketGazeDiscovery.FindGazedSocket` 网格扫描）、`LevelFlowPlayTests`（主菜单 → 01→03 → 重启后继续；中途退出后继续）、EditMode `LevelFlowDataTests`。

## 跨章节机制
- 第 3 章机制：FOLD（`kind:"Fold"`、`maxActiveFolds`）、双轴旋转（`allowedAxes` 1–2 根，预览里 V 切轴）、光束（关卡 `sun` + 壳上 `apertures`，`Sensor` 经 `IPowerSource` 供电）、剪（`kind:"Cut"` + 关卡 `cuts` 成对，按住 0.8 s）。能力开关 `abilities.fold / cut` 缺省 false。契约 `Architecture/Ch3_Mechanics_Contract.md`。
- 大关系统（第 4 章起）：关卡 `zones`（红门 / 折痕只能同区互连）、区域存档点 `CheckpointDirector` → `checkpoint.json`、区域重置（重置键要按住 0.6 s，可按 Z 撤销；分区关卡里只重置本区，整关重来走暂停菜单 Restart，两次确认）、扫描器平面图页、`ZoneProgress` 阳光进度、`"open": true` 常开门洞、`sun.occlusion`、房间剔除（`"culling": true`，`-noroomcull` 关闭）。契约 `Architecture/Ch4_BigLevel_Systems_Design.md`。房间 id 要大写字母数字，不含 bad / good / exit / box / entry / goal / return。
- 门洞背后空间（Issue #43）：传送门背后紧贴别的房间时人出不去；`Tools/LevelSolver/portal_clearance.py`，`check_level_json` 对带分区的 `Level_*` 报错。只给光用的地面舱口自动铺透光玻璃（`Rooms/LightOnlyHatch`）。
- 穿模 / 空气墙（2026-12-15）：审计工具 `Editor/WalkClipAudit.cs`（`-executeMethod NullSpace.EditorTools.WalkClipAudit.AuditBatch -clipScenes <id,…> -clipOut <dir> -clipShots N`：从可站立点泛洪，报 CLIP = 身体穿进可见几何、WALL = 碰撞外看不到东西、FLOOR = 脚下没有可见地面；`LookBatch -clipLook "eye;target"` 出指定机位图）。第 7 章编译房间的家具只在 Shell 网格里，`OperaPropCollision`（生成器，OperaBackstage 之后）按三角形栅格化成 `Collision/ArtProps` 盒子（软材质除外、门洞出口盒保持空，`NULLSPACE_OPERA_PROPS_OFF=1` 关掉做对照）；第 8 章 `C8PropCollision`（DressCampaign 之后）；剧院夜街 `ParadoxWalkFinish.SolidDetails/SolidArt`（已存场景用 `ParadoxCampaignScene.AddSolidDetails` 补）。机器人路线要绕开家具和栏杆。
- 困死提示：`Puzzles/StuckDetector` + `StuckSolver`（可达性上估，只在事件后判）。「箱子丢了」只认关卡数据里写明的卡死区 `boxTraps`（Issue #73，第 6 章 E2）：箱子静止在里面即判困死。`AutoplayRunner` 主解里判困即 FAIL；`LevelRobotFixture` 对没标 `[AllowStuck("原因")]` 的测试判困即失败。
- 设置四个分页（`UI/Settings.uxml`、`SettingsView`）：`Core/DisplaySettings` 只在构建里应用（启动带 `-screen-*` / `-novsync` 时让位）；`Player/InputBindings` 改键（抢键互换，Esc / 鼠标键 / 滚轮保留，手柄不可改），测试里动过改键要 `InputBindings.ResetToDefaults()`；`SettingsView.cs` 里带引号的 `settings-xxx` 字面量会被 `GameSettingsTests` 当成 UXML 元素名检查，类名要拼接。
- Release 使用 LZ4HC，不含 `Sandbox_*` 场景。需要沙盒使用 Development 构建。`BuildMacOS` 支持 `-buildOutput`。Windows 试玩包发布须明确授权，见[发布说明](../Testing/Itch_Release.md)。

## 雪宿

第六章 `Level_C6_SnowInn` 由 `Tools/LevelSolver/gen_c6_snowinn.py` 生成。改脚本、重新生成，再用 `--check` 比对，不手改生成的 JSON。查[系统契约](Ch6_Phase2_Systems_Contract.md)及 `Documentation/GDD/c6/zones/` 中各幕细设，核对 `acts`、满池结冰、`sideQuests` 和 `outro: "walk"`。主解见 `LevelC6SnowInnAutoplay` 与 `MainSolution_DuskNightDawn_WalkDown`，支线另测。

部件通过 `ArtParts.json` 按局部 Y 0 挂接。房间陈设见 `Data/Styles/SnowInnDressing.json` 和 `Tools/Blender/ch6/inn/props/`。哈希只含本房间数据和引用的 props。按受影响的房间用 `Tools/Blender/ch6/inn/compile_level.sh <level> <rooms>` 编译，不以候选库推断入关状态。

## 美术资产与过期检查

关卡数据、外观几何或风格参数变化后，复核受影响的房间。资源过期会回落并报警。
- Art_v2 烘焙光照：`Editor/ArtBake.cs` + `Tools/Blender/art_bake/bake_all.sh`，资产 `Art/Baked/`，过期报 `[ArtBake] … STALE`；`NULLSPACE_ART_BAKE_OFF=1` 生成不套烘焙。烘焙在 Art 风格的 Decorate 里做，之后才加的外观（如 ArtParts）不进烘焙输入。
- 第 3 章编译房间：`Tools/Blender/comic/compile_level.sh <levelId>` → `Art/CompiledComic/`。第 4 章编译壳：`Tools/Blender/school/compile_level.sh`（改编译脚本会影响全章，核查受影响的房间）。第 5 章：`Tools/Blender/ch5/boullee/compile_level.sh <levelId>`。
- 手工部件（2026-12-01）：Blender 做的成品件 `Art/Models/Parts/*.fbx`（源 `Tools/Blender/parts/*.blend`）由 `Data/Styles/ArtParts.json` 摆进关卡（`Editor/ArtParts.cs`，在风格 Decorate 之后，不进 Art_v2 烘焙）：`hide` 关掉被替换的生成零件、`blank` 处理运行时按名字改色的零件、`colors` 改槽位色 / unlit、`rename` / `nudge` 调子网格、`plateLight` 接压板灯条（`Rendering/PartPlateLight`）。第 4 章竖井灯箱 `LightBarDiffuser_<n>F`、304 高窗 `HighWindowCueRim` 由玩法代码按名字查找。`drop` 去掉模型里的指定子网格（多个包合成一关后穿进别的房间的远景山脊）。`swaps` 按风格整体替换：Art_v2（第 1、2 章）所有可旋转房间的 `AxisDisc_*` 换成轴座 `SM_Art_RotationAxisSeat_120`（2026-12-02 用户批准）。
- 墙面关卡号位置在 `Data/Styles/LevelNumerals.json` 或对应章节的编号表（新 Art 关卡加一行）；第 3 章回访房间的画在 `Data/Styles/ComicPictures.json`。
- 给用户看的概念图必须是引擎内或带光影的渲染；美术评审只拿第 5 章 Boullée 作基准。
- [Blender 资产流程](../ArtBible/Blender_Asset_Pipeline.md)规定灰盒审批和交付。提交前检查 `python3 Tools/art_check.py --staged`。只报警的 `ART_CHECK=warn` 不作为验收。

## 原型关卡与谜题（Sprint 4，v1.1 §4）

- `Prototype_01.json`：A 6×4×12（出生 (0,0,−4.5)，东窗）、B 8 m 立方体（z = 20，轴 X，B_01 南墙固定、B_02 天花板红框 offsetZ 2.75）、C 8×4×8（x = 9，西窗、东墙 C_01、EXIT 垫）。初始连接 A_01↔B_01。整链 `-autoplay` 最后跑它。
- **PuzzleDirector**（场景 `PuzzleDirector`，每个关卡都有）：只验证目标状态（脚在 `GoalZone` 内即完成，不管操作顺序，GDD 3.7）。Reset Puzzle = 所有壳 `ResetPose()` + `RoomGraphManager.RestoreSnapshot`（关卡开始时 Start 里拍的快照：连接 + 已发现）+ 穿门状态清空 + 出生点，0.2 s 淡出/淡入，旋转或穿门进行中会等它结束。完成：提示音 → 1.5 s 淡黑 → `GameMenuView` 显示 PROTOTYPE COMPLETE（用时 / 旋转 / 连接数，再玩 = Reset）。日志行 `[PuzzleDirector] PuzzleComplete ...` 供试玩统计。
- **注视发现** `SocketGazeDiscovery`：别的房间的门在准星下 0.3 s，且视线**穿过窗玻璃**、没有其他遮挡 → 已发现（隔着打开的门洞不算）。HUD 提示：开局"移动/视角"，看到门后"[Tab] SCAN"。
- 扫描器是固定列宽的 UI Toolkit 表格（`scanner-col-*`），`ScannerView.Text` 保留纯文本供测试。
- **构建内巡检** `-tour menu|outro|ending`（`Puzzles/BuildTour`，2026-11-18）：在构建里自己截图（`-tourOut <dir>`）、记分段帧时（`[Tour] frames`）、经 Input System 发鼠标 / 键盘事件，不碰桌面和真键鼠；用独立存档 `progress-tour.json`。`menu -tourChapter N` 看第 N 章菜单背景；`outro -level X [-tourReduced]` 传送到终点看章末镜头；`ending -tourInput mouse|key` 点 06 片尾的「继续第 2 章」。窗口用 `open -W -g -n … --args -screen-fullscreen 0 …` 放后台跑，加 `caffeinate -u`。开垂直同步时 `unscaledDeltaTime` 被量化成 16.67 ms，看掉帧要看 `[FrameTimes] sec=` 的每秒帧数。
- **原型单关自动通关** `-autoplay -level Prototype_01`（`PrototypeAutoplay`）：在构建里按 §4.7 主解驱动游戏组件走完全程并 Reset，Player.log 写 `[Autoplay] PASS/FAIL`，退出码 0/1。
- v0.1 试玩包与验收（已归档）：`Documentation/Archive/v0.1/Playtest/Playtest_Kit_v0.1.md`、`Documentation/Archive/v0.1/Prototype_v0.1_Acceptance.md`；已知问题：`Documentation/Issues.md`（Issue 记在这里；仓库有 `origin`，但 Issue 不走远端）。

## 已知坑

- 首次导入稳定前不要触发 `script recompile`。若 URP / Core.Runtime 程序集缺失、Lit 查找返回 null 或出现 `UniversalMetadata` 报错，先查导入和编译日志。确认 Library 损坏后关闭 Editor，保留可恢复的缓存副本再重新导入。
- 若见 `[Licensing::Client] Error: HandshakeResponse`，先查其他授权通道和最终退出状态，仅在有成功证据时按噪声处理。
- **构建"Succeeded"但 `totalErrors` 上万**（全是 `TypeDB: Class '…' was already registered`）：`Library` 缓存脏了（根因：工程在 iCloud 同步的 Documents 里，iCloud 生成了 `X 2.pdb` 这类冲突副本，见 Issues #14），产出的 `level0` 损坏，构建版本一启动就崩溃（Player.log：`level0 is corrupted … Position out of bounds`）。清 `Library/Bee` 没用，要整个 Library 重新导入。`BuildScript` 现在把 `totalErrors > 0` 当失败；每次构建后都要实际启动（`-autoplay`）看 Player.log。
- 重新导入 Library 时，**第一次批处理先跑生成器**（`GenerateAllBatch`），不要第一次就跑 `unity build` 或 `unity test`：Sprint 4 第一次直接用 build 导入，之后的 test 出现 URP / ShaderGraph 编辑器程序集丢失（`UnityEditor.Graphing` 找不到），和上面那条 Library 损坏是同一类问题。
- `unity test` / `unity build` / `unity run` 会启动独立 Editor 进程，同一工程的 Editor 必须先关闭。
- `capture game_view` 只截 Editor。独立构建需用构建内捕获或系统录屏权限。Player.log 只能说明执行情况，不能证明画面效果。
- `unity projects create` 会默认加入 Cinemachine 等包；本项目已移除 cinemachine / visualscripting / collab-proxy / multiplayer.center。
- **胶囊"刚好接触"会被 Unity 当作 initial overlap**（distance 0，各方向都报），导致完全走不动。`PlayerMotor.CastCapsule` 用缩小半个 skin 的胶囊规避；改运动代码时别去掉。
- PlayMode 输入测试继承 `InputTestFixture`（需要 manifest `testables: ["com.unity.inputsystem"]`）。鼠标 delta 要用 `Set(..., queueEventOnly: true)`，否则会在下一帧被清零。
- 在 `InputTestFixture` 里用测试设备按 Esc 或滚轮，Input System 的 UI Toolkit 提供者（`InputSystemProvider`，UI 动作表的 Cancel/ScrollWheel）会抛 NullReferenceException。这是测试环境噪声，相关测试用 `LogAssert.ignoreFailingMessages`。
- `capture game_view` 有时截不到 UI Toolkit HUD（Sprint 2 没截到，Sprint 3 截到了）；HUD 文本主要靠测试（`HUDController.ToastText`、`ScannerView.Text`）验证。
- **PlayMode 测试进入 Play 模式后永远不动**（CPU 一直忙、日志停在 domain reload）：测试前置步骤里用 `NewSceneMode.Single` 开了新场景，把 Test Runner 自己的引导场景 `Assets/InitTestScene<guid>.unity` 换掉了，驱动测试的对象没了。生成器现在在已有已保存场景时用 Additive 生成并关闭；任何 `IPrebuildSetup` 都不要替换当前场景。批处理日志只在进程退出时才刷进 `~/Library/Logs/Unity/Editor.log`，所以 `unity test` 一律加 `--timeout`。被杀掉的运行会留下 `Assets/InitTestScene*`（已在 .gitignore），删掉即可。
- **`pgrep -f "Unity -batchmode"` 会匹配到自己这条 shell 命令**（命令行里含这串字），误以为有 Unity 在跑。用 `pgrep -f "^/Applications/Unity/Hub/Editor/.*Unity "`（只输出 PID），再用 `lsof -a -p <pid> -d cwd -Fn` 看是哪个工作区。**不要用 `pgrep -fl`、`ps … command` 或任何打印完整命令行的方式**：Unity 的命令行里带账号 accessToken，会泄露到会话记录里（2026-11-29 发生过）。也不要 `pkill` / `killall`。
- `-level` 进入序列关卡会改写 `progress.json`，部分玩法还写 `checkpoint.json`。优先用独立测试存档或 `-autoplay`。确需共用存档先保存原件，结束核对恢复，不覆盖并发的真实进度。
- 系统级键鼠探针只可在目标构建处于前台时发送事件。失去焦点立即停止，避免把输入送到其他应用。
- `InputTestFixture.runtime` 是 internal：测试里模拟失焦用 `ScheduleFocusChangedEvent(false/true)`。测试运行时里失焦**不会**复位键盘状态（S6C A/B 实测：旧逻辑下失焦期间 MoveInput 仍是 (0,−1)），所以游戏侧必须自己清输入。
- **屏幕锁定 / 显示器休眠时带窗口的 `-autoplay` 会永远卡在 `level_start` 之后**（PC 档 `vSyncCount = 1` 之后，窗口不出帧 = vsync 挂起，Prototype_01 也一样；根因是显示器休眠，不是游戏代码）。跑构建内 autoplay 时用 `caffeinate -dimsu`（**`-u` 只保持 5 秒，不防休眠**；2026-12-04 实测 `-batchmode -nographics` 在显示器休眠时也会整帧停住，第 6 章两次超时都发生在熄屏期间）；Editor 里的 `verify.sh` 不受影响。
- **Unity 6000.3 `JsonUtility` 会给缺省的嵌套对象字段一个"全默认实例"**（永远不是 null）：可选的嵌套结构（如 `Chapters.json` 的 `structure`）要按"全默认 = 缺省"防御；要区分"缺省"和"值为 0"就别用 JsonUtility（`LevelAudioMoods` 用的是小型手写解析器）。
- **UI Toolkit `<ui:Instance>`**：实例的 host 是一个独立的 relative 元素，默认高度 0，模板根里的 absolute 定位会解析到它身上，整个画面看起来被压扁 / 高度为 0。必须在实例上写内联 `position: absolute; left: 0; top: 0; right: 0; bottom: 0`（Settings 和 WingSelect 都这样做）。UXML 改动在 Play 模式里不会热重载；改了 UXML 后要强制重导入再重进 Play。
- **macOS 构建的可执行文件叫 `NULL SPACE`**（productName）：命令行跑构建内 autoplay 用 `"Builds/macOS/NullSpace.app/Contents/MacOS/NULL SPACE" -batchmode -nographics -autoplay -logFile <绝对路径>`；写错名字时 `perl … exec` 静默失败、退出码 0、没有日志。`unity build` 不接受 `--` 之后的自定义参数，要传 `-buildOutput` 之类时用 `unity run … -- -executeMethod … -buildTarget OSXUniversal -buildOutput …`。

- **外部试玩包发到公开仓库**时，提交作者用 GitHub noreply 邮箱（`<id>+<login>@users.noreply.github.com`），不要带出用户的真实邮箱。
- **数据解析器的报错要点名容器**：未知键 / 重复键的异常消息必须带上所在的关卡 id / 章 id / 翼 id（先定位条目再校验键，不要先全文扫描）。
- 生成器给 URP Lit 材质 `EnableKeyword("_EMISSION")` 在运行时不生效；需要"发光"的东西（已连接的膜、灯）用 `Universal Render Pipeline/Unlit`。
