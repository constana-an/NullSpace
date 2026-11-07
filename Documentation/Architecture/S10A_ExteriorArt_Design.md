# S10A 外部建筑美术 + UI 主题 — 实现契约（lead 冻结，改动需经 lead）

需求来源：`Documentation/GDD/Levels_v0.2.md` §6.8（结尾段）、SYS-32；风格基线 `Documentation/ArtBible/ArtBible_v0.2.md`（§10 Art_v2、§11 S7A 部件）。
S10B 的外部 Cell 仍是灰盒几何：`Room_O` 只有一块立面板（世界 x = 2，朝 +X）+ 门房 + 方砖小路。本 Sprint 给它**外观**，不碰玩法。

## 0. 硬约束（违反即返工）
1. **美术不加碰撞体**。`Exterior*` 根下不得有 Collider；`Collision/` 逐对象指纹与 HEAD 逐字节一致（`LevelSceneFingerprint`，只 diff `Collision/` 行）。
2. **玩法零改动**：关卡 JSON、`Scripts/{Core,Player,Spatial,Rooms,Puzzles}/**`、`LevelGameplayBuilder.cs`、`LevelLayout.cs` 只读。01–05、Prototype、沙盒的场景指纹逐字节不变；06 只允许出现 `Vista`/`ExteriorVista` 之下和已有零件外观的变化。
3. **不得出现 Signal Red 或类似门的开口**（沿用 ArtVista 规则），不得与 Socket 混淆；Peach 发光只留给方砖小路。
4. 立面内侧（x < 2）可以有建筑体积，但**不得穿入 x ≥ 2 的玩家可达空间**，不得遮挡立面板、门房、方砖小路、触发区（世界 y 20..22）；立面板上沿之外要看得见天空与远景。
5. 不用 Cinemachine、不引入新包；着色器手写 HLSL（覆盖 GDD 7.1）。

## 1. 建筑（SYS-32）
- 生成入口：`ArtLevelStyle.Decorate`（风格装饰阶段）里，当关卡存在 `IsExterior` 房间时调用新类 `ArtExteriorBuilding.Build(LevelLayout, ArtMaterials)`；其他关卡不生成。
- 根节点 `ExteriorVista`（顶层，与 `Vista` 并列），子节点：
  - `ExteriorBuilding`：**带凹口的大立方体**（约 48 m），凹口位置让 `Socket_O_01` 的门房落在凹口西侧外立面上；立面朝 +X 与 `Room_O` 的地面板对齐（立面板就是建筑外表面的一部分，板本身不动）。
    - `LODGroup`，**恰好 2 级**：LOD0（细节：窗带、檐口、凹口内壁、层带，≤ 20 000 三角）、LOD1（简体：外形 + 凹口 + 层带色，≤ 2 000 三角）。常量：`ArtExteriorBuilding.Lod0Transition = 0.40f`（lead 裁定 2026-11-06：PC 质量档 lodBias = 2，FOV 60 下 K3 的 relativeHeight×bias = 0.277，0.20 会误判为 LOD0；测试按 `relativeHeight × QualitySettings.lodBias` 计算）（LOD0→LOD1 的 screenRelativeTransitionHeight）、`Lod1Cull = 0.01f`、fadeMode = None。
    - 结尾拉远 300 m 时 48 m 的建筑屏占约 0.14，必须落在 LOD1；玩家在立面上时必须是 LOD0（有测试）。
  - `FloatingCubes`：远景漂浮小立方体群，`FloatingCube_00..N`，N ≥ 24，大小 1–6 m，位置在建筑外 40–200 m 的半球内，按关卡 id 种子确定（同 `ArtVista`）；使用一个合并网格或 ≤ 3 个子 mesh，不得每个一个材质实例。
  - `CloudSlabs`：平面云片，`CloudSlab_00..M`，M ≥ 8，水平薄片（Unlit/半透明皆可，用现有 Sky 云色 Ivory / Salmon 倾向），在建筑上方与外侧，阴影关闭。
- 所有 Renderer：`shadowCastingMode = Off`（建筑不改变各房间的阳光图案，沿用 ArtVista 做法）。
- 与现有 `Vista`（远景街区环）不得互相穿插：`ArtVista` 的避让范围要把外部建筑包进去（`LevelBounds` 包含 `Room_O` 与建筑包围盒）。

## 2. 立面与门房外观
- `Room_O` 的 `Floor` 部件（立面板，按最薄轴确定法线）：换成外立面材质（面板缝、层带；Ivory / Peach 受光面，Navy 缝），仍是**同名单一 Renderer**，契约不变。
- `Gatehouse_<socketId>`：同名 GameObject、仍是 `GreyboxPart.Gatehouse` 的 BoxSpec 渲染；可在其下加子装饰（檐口 / 门楣线），不得加碰撞体、不得改变 BoxSpec 尺寸、不得遮住膜 `Membrane_Socket_O_01`。
- 方砖小路 `Path_O_01_*` 外观保持 `Exit_Glow`，只允许微调自发光强度。

## 3. 结尾 3 个关键帧（用于你和 lead 对照 C-5 / C-19）
`ArtCapture` 增加（或沿用）对 `Level_06_Outside` 的 3 个固定机位截图，输出 `Screenshots/S10A_*.png`：
- K1：站在门房前，向上看小路与天空（t = 0）。
- K2：结尾拉远中段（约 100 m，已转到一半横滚）。
- K3：终点（300 m，世界正立，建筑为带凹口立方体 + 漂浮立方体 + 云片）。
截图脚本放 `AgentScripts/`（被忽略），固定机位用 `EndingDirector` 的公开常量与 `FocusPoint` 公式，**不改 EndingDirector**。

## 4. 性能
06 在构建里全程 ≥ 60 fps（`FrameTimeProbe` 日志，M3 Air 基线）；K3 机位下 SetPass / 三角数记录到 ArtBible 新增 §12。

## 5. UI 主题（A 线；不动布局）
- 只改 `Theme*.uss`（可新增 `ThemeScanner.uss`、`ThemeMenu.uss`，并在 `NullSpaceRuntimeTheme.tss` 里引用）：扫描器（固定列宽表格 `scanner-col-*` 的行色、表头、OFFLINE / BLOCKED 标记色）、主菜单、暂停菜单、完成画面按钮的颜色 / 边框 / 悬停 / 焦点态。Navy 面板、Ivory 文字、Signal Red 仅用于强调与可操作项，Peach 用于状态正常。
- **禁止**：改 `*.uxml`、`HUD.uss`、`LevelFlow.uss`、`Settings.*`、`Scripts/UI/**`（归 kimi / C 线）。需要新 class 时在报告里提出，由 lead 转给 kimi。
- 字体：只用 `Null Space Sans SC`；`FontCoverageTests` 必须保持绿。
- 截图：主菜单、暂停菜单、扫描器（含 OFFLINE 行）、完成画面各一张 → `Screenshots/S10A_UI_*.png`（`capture game_view` 截不到时用构建 + 日志验证，并如实说明）。

## 6. 文件归属
| 谁 | 可写 |
|---|---|
| Claude subagent（美术线） | `Assets/_Project/Art/**`、`Tools/Blender/**`、新 `Scripts/Editor/ArtExteriorBuilding.cs`、`ArtLevelStyle.cs`、`ArtVista.cs`、`ArtArchitecture.cs`、`ArtKit.cs`、`ArtCapture.cs`、`ArtMaterialAudit.cs`、`ModuleImport*`、`Scripts/Rendering/**`、`Data/Styles/**`、`ScriptableObjects/SO_LevelStyle_*`、`UI/Theme*.uss`、`UI/NullSpaceRuntimeTheme.tss`、`Documentation/ArtBible/ArtBible_v0.2.md`（只追加 §12）|
| codex（测试，只写不跑） | `Assets/_Project/Tests/**` |
| kimi（音频，并行） | `Scripts/Audio/**` 与 `Scripts/{Rooms,Player,Puzzles,Core,UI}/**` 里的音频相关文件、`UI/Settings.uxml`；**不碰** `Art/**`、`Scripts/Editor/Art*`、`Theme*.uss` |
| lead | 本文档、验收、`Tools/verify.sh` |

只用单工作区，不开 worktree。同一时刻只有一个 Unity 进程：**一律通过 `Tools/verify.sh`（带锁）**；需要 Editor 的截图 / 生成也要排队，不要自己 `unity open`。

## 7. 测试（codex，实现完成后写）
| 测试 | 断言 |
|---|---|
| EditMode / 场景 | `ExteriorBuilding` 的 `LODGroup.lodCount == 2`，`Lod0Transition` = 0.20；LOD0 三角 ≤ 20 000，LOD1 ≤ 2 000 |
| PlayMode | 相机在立面（玩家位置）时 `LODGroup.GetLODs` 当前级 = 0；在终点（FocusPoint + Up·300 m）时 = 1（用 `LODGroup.ForceLOD` 以外的真实相机距离判定，或按 screenRelativeHeight 计算） |
| EditMode | `ArtMaterialAudit.AuditScenes` 零灰盒回退（新增部件 / 材质包含在内） |
| 场景 | `ExteriorVista` 下无任何 Collider；Level_06 的 `Collision/` 指纹与基线一致（由 lead 在验收里跑 diff，测试里断言 `GetComponentsInChildren<Collider>().Length == 0`） |
| PlayMode | 结尾拉远终点帧：`FloatingCube_*` ≥ 24 个、`CloudSlab_*` ≥ 8 个且至少 N 个在相机视锥内（`GeometryUtility.TestPlanesAABB`），建筑 Renderer 在视锥内 |
| EditMode | `FontCoverageTests` 不回归；`PresentationContractTests` 不回归；其余关卡 Vista 数量不变 |

## 8. 验收（lead）
`Tools/verify.sh play` 全绿；`LevelSceneFingerprint` 对 01–05 / Prototype / 沙盒逐字节一致、06 仅 `Collision/` 不变；macOS 构建 0 错误；构建内 `-autoplay` 七关 PASS；K1–K3 截图与 UI 截图由 lead 看、你拍板。

## 9. 变更记录（lead，2026-11-06）
- **Lod0Transition = 0.40**（原 0.20，见 §1 与 §7）：PC 质量档 lodBias = 2。
- **结尾镜头改为"吊臂镜头"（用户选方案 A，同意改 `EndingDirector`）**：终点相机在 300 m 拉远之上再升高 125 m、侧移 130 m，朝建筑中部俯看，FOV 由玩家设置值平滑收窄到 27°（`EndingDirector.CranePose` / `CraneFieldOfView`，`ArtCapture.EndingPose` 调用同一函数）。终点画面立方体约占屏高 39%，凹口读成切口；**用户接受俯瞰、天空基本不入画**。因此终点镜头下建筑选 **LOD0**（relativeHeight≈0.55 × lodBias），不再是 LOD1；§1 / §7 中"K3 必须是 LOD1"作废，测试已改为：近景 LOD0；宽 FOV（60–100°）下的远景检查仍是 LOD1；真实终点镜头 27° 下是 LOD0。美术线被授权修改 `EndingDirector` 的**相机位姿部分**（不含音频与状态机）。`CranePose` 只支持六轴 Up（水平 Up 才加升高 / 侧移），斜向 Up 行为未定义。
- **漂浮立方体**：实现为共享单位立方体网格 + 每个立方体一个 Renderer（32 个，共享材质，无逐对象材质实例），未合并为 ≤ 3 个网格。06 在 1080p 下平均 ≥ 286 fps，**lead 接受此实现**，§1 "合并网格" 要求放宽为"共享网格 + 共享材质"。
- UI 主题：`HUD.uss` 删除 6 条 `.menu-button` 声明（颜色 / 边框）是被批准的唯一例外（UI Toolkit 里 UXML 挂载的样式表优先于面板主题）。
