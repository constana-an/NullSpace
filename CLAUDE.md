# NULL SPACE — 项目说明（给每个 AI 会话）

第一人称空间解谜游戏（ROTATE + CONNECT，FOLD 延后）。设计基线：`Documentation/GDD/NULL_SPACE_GDD_v1.0.pdf`（必读第 3、7、8、9 章）+ **`Documentation/GDD/GDD_v1.1_amendments.md`（与 v1.0 冲突时以它为准）**。

v1.1 已拍板（2026-11-03）：**Q1 = B** ROTATE 时世界与重力不动，房间壳绕玩家转；**Q2 = b** 玩家支持 6 轴 Up，但内容只在 06 结尾用侧向重力；**Q3** 门洞统一 2.2 m 正方形；**Q4** CONNECT 为替换语义。Q5–Q7 按默认推进。

**分工**：所有开发由 AI 完成；用户负责指挥、试玩、做决策。需要登录账号、接受许可协议、或做取舍时，停下来问用户。

## 已确定的决策（覆盖 GDD 中不一致之处）

| 项 | 决策 |
|---|---|
| 引擎 | Unity **6000.3.28f1**（6.3 LTS），`/Applications/Unity/Hub/Editor/6000.3.28f1` |
| 渲染 | URP（`Assets/Settings/PC_RPAsset.asset`） |
| 着色器 | **手写 HLSL + URP Renderer Feature（Render Graph API）**，**不用 Shader Graph**（覆盖 GDD 7.1） |
| 输入 | 新版 Input System（Active Input Handling = Input System only）；动作表 `Assets/Settings/NullSpaceControls.inputactions`（也是 project-wide actions），按 GDD 6.1 绑定。暂无手柄绑定（GDD 附录 B 待定） |
| 角色控制器 | **自研 Kinematic Motor**，不用 KCC 或其他第三方控制器（见 `Documentation/Architecture/ADR-001-Character-Controller.md`） |
| UI | **UI Toolkit**（UXML/USS），**不用 uGUI**（ugui 包仅作为其他包的传递依赖存在，不要在项目代码中使用） |
| 脚本后端 | **Mono**；暂不用 IL2CPP |
| 建模 | Blender 5.2.3（`/Applications/Blender.app`），用 bpy 脚本无界面建模，导出 FBX 到 `Assets/_Project/Art/Models/` |
| 关卡 | **数据驱动**：房间、Socket、连接写在 JSON（`Assets/_Project/Data/Levels/`）或 ScriptableObject，由编辑器脚本生成场景；**不手改 .unity / .prefab** |
| 平台 | macOS 优先（Universal：Intel + Apple Silicon）；Windows 构建模块已装，需在 Windows 机器实测 |
| 版本控制 | Git + Git LFS（规则见 `.gitattributes`） |

## 目录约定（GDD 8.1 + 补充）

```
Assets/
  _Project/
    Art/{Models,Materials,Textures,Shaders}/
    Audio/
    Data/Levels/          # 关卡 JSON（补充）— 场景的唯一数据源
    Prefabs/{Rooms,Doors,Player,Interactables}/   # PF_Player 是生成物
    UI/                   # UXML / USS / 主题 / PanelSettings（补充）
    Scenes/               # 生成物；MainMenu.unity / Prototype_01.unity 也将由生成器产出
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

## 关卡数据与房间坐标约定

- `Assets/_Project/Data/Levels/*.json` → `LevelSceneGenerator` → `Assets/_Project/Scenes/<levelId>.unity`，并重写 Build Settings 场景列表。
- 改关卡 = 改 JSON + 重新生成。生成的场景是构建产物，禁止手改。
- Room 局部坐标：原点 = 地板顶面中心（Pivot）；`size` = 室内宽(x)×墙高(y)×进深(z)。North=+Z，South=−Z，East=+X，West=−X。
- 门 `offset` 沿墙测量：North/South 沿 +X，East/West 沿 +Z；`width/height` 为门框内净尺寸，默认 `DoorLayout.StandardOpening` = 2.2（v1.1 Q3，所有门都是 2.2 m 正方形）。
- 层级（GDD 7.5）：`RoomRoot/{Geometry, Collision, DoorSockets/Socket_*, GravityFrame, RotationPivot, InteractionPoints}`。Geometry 只有渲染器，Collision 只有简化 BoxCollider（GDD 8.2）。Socket 的 forward 指向房间外。
- 纯几何计算在 `GreyboxRoomSolver`（无 GameObject，可单测）；实例化在 `GreyboxRoomBuilder`。
- JSON 还支持 `"ceiling": true`（封顶，重力可变时必需，生成器会加一盏房间点光源）和关卡级 `interactables`（目前只有 `DebugToggle`）。

## 玩家（Sprint 1）

- 层级（由 `PlayerRigBuilder` 代码生成 → `PF_Player.prefab`）：`Player`（CapsuleCollider、kinematic Rigidbody、PlayerGravity、PlayerMotor、PlayerRespawn、PlayerFootstepAudio、InteractionController、PlayerInputController）/ `ViewRoot`（眼高，PlayerViewMotion）/ `PlayerCamera`（Camera、AudioListener、PlayerCamera：俯仰）。
- **"走路而不是平移"的手感层**：`PlayerViewMotion` 只动镜头，在身体空间里叠加步伐起伏（落脚最低）、左右摆、跟随横滚、侧移横滚、起跳下蹲、落地弹簧下沉加点头（随冲击速度）、上下台阶平滑。步频按行走距离推进（`stepLength`），并发出 `Footstep` 事件；`PlayerFootstepAudio` 用它播放程序合成的脚步声和落地声（占位，以后换录音）。`viewBobScale` = 0 关闭全部晃动（GDD 6.2 舒适性）。碰撞、交互射线方向和运动状态都不受影响。
- `PlayerMotor` 事件：`Jumped`、`Landed(impactSpeed)`。
- **Player 的 transform 原点 = 胶囊中心**，胶囊轴 = `transform.up`；`FeetPosition` 换算脚底。改重力时绕中心转身，不会把头甩进墙里。
- `PlayerGravity` 只存方向（总是吸附到 6 个轴向），`PlayerMotor` 每步把身体 up 以 `upAlignSpeed` 转向它。所有移动、地面检测、跳跃都相对当前 up，不准写死 `Vector3.up`。
- 运动：skin 收缩胶囊做 CapsuleCast 滑动碰撞 + 穿透修正 + 地面吸附 + 上台阶（≤ `stepHeight` 0.3 m，按接触点高度判定）；静止时离表面半个 skin（0.01 m）。碰撞查询靠引用跳过自身碰撞体，**不依赖 Layer**。
- 运动不变量（都有测试覆盖，改动前先跑 PlayMode）：地面接触只改位移、**不产生竖直速度**；上升中的身体不算着地；穿透修正只改位置不改速度；判定着地的同一步就贴到地面（探针有几厘米余量，否则会"悬空落地"）。违反任意一条都会出现"台阶/斜坡把人弹飞""跳不起来"或落地镜头异常。
- 测试注意：协程的 `yield return null` 在 Update 之后、LateUpdate 之前恢复，所以要被测试读取的表现逻辑放在晚序 `Update`（`DefaultExecutionOrder(100)`）而不是 LateUpdate；batch 模式帧极短，按时间等待，不要按帧数等待。
- 默认手感参数取 v1.1 §4.1 原型基准：走 4.0 m/s、重力 9.81、终端 20 m/s、跳跃顶点 1.1 m（可登 ≤ 1.0 m 的台面，有测试）、台阶 0.3 m。关卡尺寸按这些值设计。加速 20 / 减速 26 m/s²（约 0.2 s 起步、0.15 s 停下，避免"瞬间滑动"）。
- 交互：相机中心射线，最近的非 trigger 碰撞体挡住射线；目标实现 `NullSpace.Core.IInteractable`（`Verb` 目前用 ASCII，等 CJK 字体就绪后再改）。
- 输入：`PlayerInputController` 用 actions 资产的运行时副本；Debug 动作表只在 `Debug.isDebugBuild` 时启用。手柄绑定已预留（v1.1 B7，不是发布要求）；**UI 文案不写死按键**，用 `PlayerInputController.InteractLabel` 这类按当前设备方案取的绑定显示名。
- 试玩按键：WASD 移动、鼠标视角、Space 跳、E 交互、Esc 释放鼠标（左键点击 Game 视图重新捕获）；手柄：左摇杆 / 右摇杆 / A 跳 / X 交互。调试：G 循环 6 个重力方向（只是调试工具，v1.1 B4 不把改重力做成玩家动词）、Backspace 回出生点。
- 手感参数全部在 `SO_Player_Default`（`PlayerTuning`）。Play 模式下改 ScriptableObject 会保留，这是调手感的主要方式。

## 命令（全部在仓库根目录执行）

Shell 前置（每个 Bash 调用都要带上；macOS 没有 `timeout`，用 perl alarm 代替）：

```bash
export PATH="$HOME/.unity/bin:$PATH" UNITY_NON_INTERACTIVE=1 UNITY_NO_BANNER=1 UNITY_NO_CONSENT_PROMPT=1
t(){ perl -e 'alarm shift; exec @ARGV' "$@" </dev/null; }   # 用法：t 60 unity status
```

> zsh 不做变量分词：不要把 `"editors --installed"` 这样的整串放进变量再展开。

### 批处理（Editor 必须关闭；CI/验收以此为准）

```bash
# 从 JSON 生成场景
t 1500 unity run "$PWD" --editor-version 6000.3.28f1 -- -executeMethod NullSpace.EditorTools.LevelSceneGenerator.GenerateAllBatch -logFile Logs/generate.log
# 测试（退出码 0 = 全过，6 = 有失败）
# --filter NullSpace：manifest 的 testables 引入了 Input System 自带测试，过滤掉
t 900 unity test "$PWD" --mode EditMode --filter NullSpace --output TestResults/EditMode.xml
t 900 unity test "$PWD" --mode PlayMode --filter NullSpace --output TestResults/PlayMode.xml
# macOS 构建（会先重新生成场景）→ Builds/macOS/NullSpace.app
t 1700 unity build "$PWD" --target StandaloneOSX --execute-method NullSpace.EditorTools.BuildScript.BuildMacOS --log-file Logs/build-macos.log
# 运行构建；日志在 ~/Library/Logs/NullSpace/NULL SPACE/Player.log
open -n Builds/macOS/NullSpace.app --args -screen-fullscreen 0 -screen-width 1280 -screen-height 720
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
- `unity test` / `unity build` / `unity run` 会启动独立 Editor 进程，同一工程的 Editor 必须先关闭。
- `capture game_view` 只能截 Editor；独立构建的窗口截图需要系统"屏幕录制"权限，目前通过 Player.log 验证。
- `unity projects create` 会默认加入 Cinemachine 等包；本项目已移除 cinemachine / visualscripting / collab-proxy / multiplayer.center。
- **胶囊"刚好接触"会被 Unity 当作 initial overlap**（distance 0，各方向都报），导致完全走不动。`PlayerMotor.CastCapsule` 用缩小半个 skin 的胶囊规避；改运动代码时别去掉。
- PlayMode 输入测试继承 `InputTestFixture`（需要 manifest `testables: ["com.unity.inputsystem"]`）。鼠标 delta 要用 `Set(..., queueEventOnly: true)`，否则会在下一帧被清零。

## 每个 Sprint 的完成标准（GDD 9.4）

- 目标 Mac 上可运行，不依赖 Editor 特殊状态（跑一次 macOS 构建）。
- 核心空间数学有 EditMode 单测；PlayMode 测试覆盖一次真实操作流程。
- 提交前：`console status` 无错误，EditMode + PlayMode 全绿。
- 每次提交信息说明改动目的；已知问题记录为 Issue，不用临时 workaround 掩盖。
- GDD 范围边界（11.1）：不做 FOLD、实时 Portal 渲染、战斗、NPC 等。

## 当前状态

- Sprint 0 完成：工程骨架、JSON → 灰盒房间生成器、macOS 构建。
- Sprint 1 完成：自研 Kinematic PlayerMotor（6 轴 Up、上台阶）、PlayerCamera、Input System 映射（含预留手柄）、交互射线 + UI Toolkit HUD、步伐与跳跃手感层（PlayerViewMotion + 程序脚步声）、Sandbox 扩为 Room_A + Room_B，门改为 2.2 m 正方形。测试：18 个 EditMode + 18 个 PlayMode 全绿。
- 待用户反馈：手感参数（`SO_Player_Default`，View motion / Footstep audio 分组）。已知：上台阶仍有约 0.18 m 的前向跳变（竖直方向已被镜头平滑掉）。
- 下一步 Sprint 2：按 v1.1 §1 实现 ROTATE（方案 B）：Room 增加 `CellGravity`、`rotation`；RotationPivot 在体心；可旋转房间截面为正方形；旋转期间玩家 Stasis（`PlayerMotor` 需要一个"冻结"开关）；玩家和重力**不参与**旋转变换。
