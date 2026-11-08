# 第 3 章机制契约：FOLD、双轴旋转、光束供电、剪（lead，2026-11-08 用户确认后冻结；改动需经 lead）

依据：`Ch3_Mechanics_Design.md` §1、§2、§5（用户 2026-11-08 确认的排布：教学 = FOLD；翼 A 双轴旋转；翼 B 光束供电；翼 C 剪；终章串联；完成任意 2 条翼解锁终章）。§3 折面行走**不在本契约内**（排布里没有它，留到之后的章节）。

总原则：
- **全部加法式**：新字段都有缺省值，现有 16 个关卡的场景指纹逐字节不变；`abilities` 新增的 `fold` / `cut` 缺省 **false**。
- **复用"未连接的 Socket"**：FOLD 板和剪口都是 Socket（新 `kind`），开门 = 建立连接；穿越、出口盒、重力优先、膜、扫描器、Reset 快照全部沿用。不另起一套门系统。
- 纯逻辑（规则、24 姿态、光线追踪）放在无 GameObject 的类里，EditMode 可测；运行时组件只做编排与表现。
- 每个机制先交付一个**沙盒关卡**给用户试玩手感，再做第 3 章关卡设计。

---

## 1. FOLD（折叠接缝）— 教学关主题

### 1.1 规则（玩家视角）
1. 墙 / 地 / 天花板上的**折痕板**：2.2 m 方形，画橙色虚线折痕，平时是实心纸墙（不是门、没有门框）。
2. `F` 进入 FOLD 模式 → 准星对准当前房间的折痕板，确认（R / 左键 / E）选为第一块 → 滚轮或 A/D 在**已发现**的折痕板里切换第二块（也可直接准星对准）→ 再确认：两块板折开，各变成一个门洞，彼此相连。Esc / 右键退一步，再按 F 退出。（操作与 CONNECT 完全同构，降低学习成本。）
3. 第二块可以在别的房间，也可以在**同一房间**（自己连自己 = 递归 / 捷径，沿用 SYS-22 的递归膜）。同一块不能折自己。
4. **同时最多 `maxActiveFolds` 道**（关卡级，缺省 1）。新折痕的处理顺序：① 先展开所有**涉及这两块板之一**的旧折痕（替换语义，同 CONNECT）；② 若仍超过上限，展开最早的一道。
5. **展开被占住就拒绝**：将要合上的门洞（板的碰撞体积，四周各扩 0.05 m）里有玩家胶囊或箱子 → 整个折叠请求拒绝，图不变；HUD 提示"门洞被占"，被占的板闪烁。
6. 折痕门洞的类别由位置和当前姿态决定（`DoorFrame` 实时算：低墙 / 高墙 / 地面舱口 / 天花板舱口），旋转房里的折痕板转到别的面就变成别的类别。
7. 折痕门洞**永远供电**、两种物体都能过、不限尺寸（关卡里 `objectTraversal: true` 时箱子可以穿）。
8. 与 CONNECT 互不相干：折痕板不能被 CONNECT，红框门不能被 FOLD。

### 1.2 数据（关卡 JSON）
```json
{"socketId":"Socket_A_03","wall":"East","offset":1.5,"kind":"Fold"}           // 房间 doors 里，位置字段同普通门
"maxActiveFolds": 1,                                                          // 关卡级，缺省 1，范围 1..4
"connections": [{"a":"Socket_A_03","b":"Socket_B_02"}]                        // 可选：开局就折好的折痕（计入上限）
"abilities": {"fold": true}
```
校验（`LevelLayout.Validate`，消息点名关卡 id / socketId）：`kind` 取值扩为 `Fixed | Reconfigurable | Fold | Cut`；Fold 板的 `width/height` 必须是 2.2，`powered` 必须 true，`passes` 必须 Both、`maxObjectSize` 必须 0，`type` 忽略；没有任何压板 / 感光板 `powers` 指向它；初始 `connections` 里 Fold 只能连 Fold，且初始折痕数 ≤ `maxActiveFolds`；放置限制同普通门（不与门 / 窗 / 固定装置重叠，可旋转房同样可放）。

### 1.3 API（冻结）
```csharp
// Rooms/LevelLayout.cs
public static class DoorKinds { ...; public const string Fold = "Fold"; public const string Cut = "Cut"; }
public class DoorLayout { ...; public bool IsFold { get; } public bool IsCut { get; } }
public partial class LevelLayout { public int maxActiveFolds = 1; }
// Core/LevelInfo.cs
public enum PlayerVerb { Scan, Rotate, Connect, Fold, Cut }
public class LevelAbilities { ...; public bool fold; public bool cut; }        // 缺省 false
public enum HintTrigger { ...; FoldPanelSpotted, CutLineSpotted }
public enum HintVerb { ...; Fold, Cut }

// Rooms/RoomGraph.cs
public enum SocketKind { Fixed, Reconfigurable, Fold, Cut }
public sealed class DoorSocketInfo { ...; public SocketKind Kind { get; } }   // IsReconfigurable 保持 == (Kind == Reconfigurable)
public enum FoldRejection { None, UnknownSocket, SameSocket, NotFoldPanel, NotDiscovered, AlreadyFolded, Occupied }
public sealed class FoldResult { FoldRejection Rejection; DoorConnection Added; IReadOnlyList<DoorConnection> Unfolded; bool Succeeded; }
public sealed class RoomGraph {
  public int MaxActiveFolds { get; }                                // FromLayout 读关卡值
  public IReadOnlyList<DoorConnection> ActiveFolds { get; }         // 按建立顺序，最早在前
  public FoldRejection CheckFold(string a, string b, Func<string, bool> isOccupied);
  public FoldResult Fold(string a, string b, Func<string, bool> isOccupied);   // 先验证（含要合上的每块板 isOccupied==false）再整体应用
  public IReadOnlyList<DoorConnection> PlanFold(string a, string b);           // 将被展开的折痕（预览 / 占用检查用）
  public event Action<FoldResult> FoldsChanged;                     // 成功后触发；同时触发 ConnectionsChanged（膜刷新复用）
}
// Snapshot 追加：折痕顺序、已剪的剪口（Restore 恢复）
// CheckConnect：任一端 Kind ∉ {Reconfigurable} → NotReconfigurable（现状如此，补测试）

// Rooms/FoldController.cs（新，场景对象 "Fold"，生成器在关卡有 Fold 板时创建）
public enum FoldMode { Idle, SelectSource, SelectTarget, Folding }
public class FoldController : MonoBehaviour {
  public FoldMode Mode; public string AimedPanel, Source, Target; public IReadOnlyList<string> Targets;
  public bool Enter(); public void Exit(); public void Back(); public void Cycle(int step);
  public bool SelectTarget(string socketId); public void Confirm();
  public FoldResult LastResult;
  public event Action<FoldMode> ModeChanged; public event Action<FoldRejection> Rejected; public event Action<FoldResult> Folded;
  public const float FoldSeconds = 0.5f;                            // 减少运动档 = 0
}
// Rooms/SocketAim.cs（新，从 ConnectController.FindAimedSocket 抽出：射线与门洞平面求交 + 遮挡），Connect / Fold / Cut 共用
public static class SocketAim { public static string FindAimed(Camera cam, RoomShell room, Func<string,bool> filter, float maxDistance); }
```
运行时时序：确认 → `RoomGraph.Fold`（图立即改变）→ `Folding` 0.5 s：**要合上的膜在第 0 帧就变实心**（安全），新门洞的膜在动画结束时才打开并武装穿越 → 回 `Idle`（FOLD 模式自动退出）。Folding 期间玩家可走动、不能再发动词。状态优先级：Transitioning > ROTATE > CONNECT / FOLD（两者互斥）> Idle。

### 1.4 表现契约（美术线实现，玩法线先给灰盒）
- 零件名：未折 = `FoldPanel_<socketId>`（实心板渲染器 + 折痕线）；折开 = 门框 `FoldFrame_<socketId>`（橙色折纸框，visual only，碰撞与墙齐平，Issue #33 规则）。灰盒版：Peach 板 + 深色虚线，折开后 Peach 框。
- 动画接口：`IFoldAnimator { void Play(string socketId, bool opening, float seconds); }`，缺省实现 = 瞬切。
- 音效：合成占位（纸张折叠声），`SpatialFeedbackAudio` 加 `PlayFold / PlayUnfold`。

---

## 2. 双轴旋转 — 翼 A

### 2.1 规则
1. 可旋转房间可有 **1 或 2 根轴**；两根轴都 ⟂ 重力、互相垂直（重力 −Y 时就是 X 和 Z）。
2. ROTATE 预览（Q）里按 **`V` / 手柄十字键下** 切换当前轴；预览同时画两根轴线（当前轴亮、另一根淡），落点轮廓和弧形箭头只画当前轴的 ±90°。滚轮 / A、D 切方向、R 确认，不变。单轴房间按 V 无反应。
3. 安全带判定只看**当前轴**（规则同现有 §1.5）。
4. 姿态空间：单轴 4 个，双轴 24 个。Reset 回初始姿态。
5. 涂装：双轴房间每个面都画**十字安全带**（三个中心大圆的并集），这样任何姿态下地面都是十字、包络不变；单轴房间涂装不变（指纹不变）。

### 2.2 数据
```json
"rotation": {"allowedAxes":["X","Z"], "initialTurns":["X+","Z-"], "safetyMargin":0.4}
```
`allowedAxes` 1–2 根（校验改：`Count` 为 1 或 2、不重复、都 ⟂ 重力、互相垂直）。`initialTurns`（新，可选）：按顺序施加的 90° 步，每项 `"<轴><+|->"`，轴必须在 `allowedAxes` 里；与 `initialQuarterTurns`（非 0）互斥。单轴房间旧写法不变。

### 2.3 API（冻结）
```csharp
// Spatial/RoomPose.cs（新，纯数学）：24 个轴对齐姿态之一
public readonly struct RoomPose : IEquatable<RoomPose> {
  public static readonly RoomPose Identity; public static IReadOnlyList<RoomPose> All24 { get; }
  public Quaternion Rotation { get; } public int Index { get; }      // 0..23，稳定编号（Identity = 0）
  public RoomPose Turn(RotationAxis axis, int direction);            // 左乘世界轴的 ±90°
  public static RoomPose FromRotation(Quaternion q);                 // 吸附到最近的 24 姿态
  public static RoomPose FromTurns(IEnumerable<(RotationAxis, int)> turns);
}
// Rooms/RotationLayout
public IReadOnlyList<RotationAxis> Axes { get; }                     // Axis 保留 = Axes[0]（旧调用方不动）
public List<string> initialTurns = new List<string>();
public RoomPose InitialPose { get; }
// Rooms/RoomShell
public IReadOnlyList<RotationAxis> Axes { get; } public RoomPose Pose { get; } public RoomPose InitialPose { get; }
// QuarterTurns 保留：单轴房间同现在；双轴房间 = -1（调用方必须改用 Pose），有测试守住
// Rooms/RoomRotationController
public RotationAxis SelectedAxis { get; } public void CycleAxis(); public event Action<RotationAxis> AxisChanged;
// RoomRotationTransaction.Begin / Check / Predict 已带 axis 参数，不改签名；内部改用 RoomPose
// Rooms/RoomRotationPreview：SetAxes(IReadOnlyList<RotationAxis> axes, RotationAxis selected)
```
输入：动作表新增 `RotateAxis`（`<Keyboard>/v`、`<Gamepad>/dpad/down`）。日志 `rotate` 事件追加 `axis=X|Z pose=<index>`。

### 2.4 必查清单（测试覆盖）
24 姿态下：门类别（低墙 / 高墙 / 舱口）与 `DoorFrame` 一致；箱子乘客；目标姿态重叠检查；`ResetPose`；`Commit` 后由 Pivot 反算根位置无累积误差（任意 100 步随机序列后误差 < 1e-4）；涂装包络不变；`PlaceAtPose` 与逐步旋转结果相同。

---

## 3. 光束供电 — 翼 B

### 3.1 规则（推荐方案 a：太阳在世界里不动，天窗在房间壳上）
1. 关卡有一个**太阳方向**（世界系，缺省竖直向下，可斜射）。房间壳上开**天窗**（2.2 m 以内的方形开口，可在任意面）。只有天窗**朝向太阳**时（外法线 · (−太阳方向) > 0.2）才有一束光射入：起点 = 天窗中心，方向 = 太阳方向，宽度 = 0.3 m 的光柱（判定用中心射线）。
2. 所以旋转房间 = 换一扇天窗朝天 / 改变光落点；不旋转的房间光束固定，只能用箱子挡。
3. **感光板**（固定装置，贴在面上，0.8 m 圆形，橙色纸花）：被光束中心射线命中、且正面朝光（法线 · (−射线方向) > 0.2）→ 点亮 → 给 `powers` 里的 Socket 供电（与压板 OR 合并）。
4. 挡光：墙 / 地 / 天花板、门框、固定装置、箱子、**未连接（实心）的膜**。**不挡光**：窗玻璃、**玩家**（避免走路时门忽开忽关）。
5. **光穿门**（推荐）：光线射到**已连接**的门洞（不论是否供电，避免"光给门供电 → 门让光通过"的反馈振荡）就按穿门的刚性映射从对面门出来继续走，最多 4 次；折痕门洞、剪开的口同样可过（剪口是真开口，光自然穿过）。
6. 旋转进行中不判定（保持旋转前的供电状态），提交后重算；穿门的黑帧里照常判定。每个物理步重算一次（光线数 ≤ 每关天窗数 × 5 段，开销可忽略）。
7. 扫描器：当前房间的感光板 `LIGHT ●/○` 和它供电的门。

### 3.2 数据
```json
"sun": {"direction": [0.3, -1, 0.2]},                                          // 关卡级，可选；缺省 (0,-1,0)；不得水平
"rooms":[{"apertures":[{"id":"Sky_B_1","wall":"Ceiling","offset":0,"offsetZ":1.5,"size":1.2}],
          "fixtures":[{"id":"Sensor_C_1","type":"Sensor","face":"Floor","center":[1,0,2],"powers":["Socket_C_02"]}]}]
```
校验：天窗不与门 / 窗 / 折痕板 / 剪口重叠、`size` ∈ [0.6, 2.2]；感光板贴在面上（`center` 在该面内表面上，误差 1e-3）、不与门 / 天窗重叠、`powers` 指向存在且非 Fold 的 Socket；一个 Socket 可被多个电源控制。可旋转房间允许天窗（与窗不同：天窗是开口无玻璃，没有"看到外面"的问题；**仍禁止普通窗**）。

### 3.3 API（冻结）
```csharp
// Spatial/LightBeamSolver.cs（新，纯函数）
public interface IBeamWorld {
  bool Raycast(Vector3 origin, Vector3 dir, float maxDistance, out BeamHit hit);   // 已按 §3.1.4 过滤
  bool TryPassDoor(string socketId, Vector3 point, Vector3 dir, out Vector3 outPoint, out Vector3 outDir);
}
public enum BeamHitKind { Blocker, Sensor, Door }
public struct BeamHit { BeamHitKind Kind; Vector3 Point; Vector3 Normal; string Id; float Distance; }
public struct BeamSegment { Vector3 From, To; string RoomId; }
public sealed class BeamTrace { IReadOnlyList<BeamSegment> Segments; string LitSensor; }   // LitSensor 可为 null
public static class LightBeamSolver {
  public const int MaxDoorHops = 4; public const float FacingThreshold = 0.2f; public const float MaxLength = 60f;
  public static bool ApertureAdmits(Vector3 apertureOutwardNormal, Vector3 sunDirection);
  public static BeamTrace Trace(Vector3 origin, Vector3 dir, IBeamWorld world);
}
// Puzzles/IPowerSource.cs（新）：PressurePlate 和 LightSensor 都实现；RoomGraphManager.RecomputePowered 改用它（行为对压板不变）
public interface IPowerSource { string Id { get; } IReadOnlyList<string> Powers { get; } bool IsActive { get; } event Action<IPowerSource, bool> ActiveChanged; }
// Puzzles/LightSensor.cs（新）、Puzzles/LightBeamSystem.cs（新，场景对象 "LightBeams"：持有天窗列表、每物理步 Trace、驱动传感器和光柱表现）
public class LightBeamSystem : MonoBehaviour { public IReadOnlyList<BeamTrace> Traces { get; } public event Action Recomputed; }
// Rooms/RoomLayout：public List<ApertureLayout> apertures;  FixtureLayout.type 新增 "Sensor"（public const SensorType）
// Rooms/LevelLayout：public SunLayout sun = new SunLayout();   // direction 缺省 (0,-1,0)；JsonUtility 全默认实例 = 缺省
```
日志：`[Playtest] beam sensor=<id> lit=1|0`（只记变化）。

### 3.4 表现契约
- 光柱 `LightBeam_<apertureId>_<n>`：运行时网格（每段一个四棱柱 / 圆柱），手写 `SHD_LightBeam`（加法、边缘渐隐、灰盒版 = Peach 半透明）；落点光斑；感光板点亮动画（花瓣张开 + 自发光，Unlit，见已知坑）。
- **折纸烘焙房间**：有天窗的房间烘焙时不烘太阳光柱（光柱只用实时版，免得箱子挡住光柱后地上还有烘焙的光斑）。美术线负责在 `compile_room.py` 里加这个开关。

---

## 4. 剪 — 翼 C

### 4.1 规则（推荐：真开口，不传送）
1. **剪口**：墙 / 地 / 天花板上画**虚线**的 2.2 m 方形，总是**成对**出现在两个**物理上紧贴**的房间之间（背靠背的两面墙，或上下叠放的天花板 / 地板）。
2. 准星对准剪口（任一侧，≤ 3 m）**按住交互键 0.8 s**（HUD 显示进度环和"剪开（不可撤销）"）→ 两侧的纸板同时被剪掉，成为一个永久的真实开口；直接走过去，**没有穿门淡出**，看得见对面房间（因为它真的就在那里）。松手中断不算。
3. 不可逆：剪开后无法合上，FOLD / CONNECT 都碰不到它；**只有 Reset Puzzle 能恢复**（Reset 永远可用）。
4. 光、箱子、玩家都能过剪口（它就是个洞）。
5. 能力开关 `abilities.cut`；没开时按住交互显示锁形图标。

### 4.2 数据
```json
{"socketId":"Socket_A_04","wall":"East","offset":0,"kind":"Cut"}               // A 房东墙
{"socketId":"Socket_B_01","wall":"West","offset":0,"kind":"Cut"}               // B 房西墙，与 A 背靠背
"cuts": [{"a":"Socket_A_04","b":"Socket_B_01"}]                                 // 关卡级，声明成对
```
校验：每个 Cut Socket 恰好在一个 `cuts` 对里；两房间都**不可旋转**、重力相同；两门洞世界位置重合（法向相反；沿法向的距离 = 两墙厚之和的一半 ±1e-3；门洞矩形中心与朝上方向一致 ±1e-3）；两墙外表面之间没有缝（房间紧贴：A 外表面 = B 外表面，±1e-3）；尺寸 2.2；不在 `connections` 里出现。

### 4.3 API（冻结）
```csharp
// Rooms/LevelLayout：public List<ConnectionLayout> cuts = new List<ConnectionLayout>();
// Rooms/RoomGraph
public enum CutRejection { None, UnknownSocket, NotCutPanel, AlreadyCut }
public bool IsCut(string socketId); public string CutPartnerOf(string socketId);
public CutRejection Cut(string socketId);                       // 两端一起；事件 CutsChanged(string a, string b)
// 剪开的边以"物理边"存在：PartnerOf 返回对方（扫描器 / 求解器 / 发现规则可用），但 DoorTraversalController 跳过
// 物理边（不传送）；IsPhysical(socketId) 区分。Snapshot 包含已剪集合。
// Rooms/CutInteraction.cs（新，挂在 Player 上或场景对象 "Cut"）
public class CutInteraction : MonoBehaviour { public const float HoldSeconds = 0.8f, MaxDistance = 3f;
  public string AimedCut { get; } public float HoldProgress { get; } public event Action<string,string> CutDone; }
```
运行时：剪 = 两侧纸板渲染器播放动画后隐藏 + 两侧碰撞体（板）关闭；房间外墙之间的缝隙不存在（紧贴），所以开口自然连通。房间归属由 `FindRoomContaining` 按位置自然切换，`DiscoverRoom` 照常。交互优先级：准星对准剪口时，交互键给剪；不和 `IInteractable` 冲突（剪口不是 IInteractable，单独判定，若同时命中取更近者）。
日志：`[Playtest] cut a=<id> b=<id>`。

### 4.4 表现契约
未剪 = `CutPanel_<socketId>`（纸板 + 虚线 + 小剪刀图标）；剪开动画：沿虚线出现切口、纸片向内卷起掉落淡出（0.6 s，减少运动档 = 瞬切）；开口四周留纸的毛边 `CutEdge_<socketId>`（visual only）。合成音效占位（剪纸声）。

---

## 5. 机制之间的交互（都要有测试）
| 组合 | 规则 |
|---|---|
| FOLD × 旋转 | 折痕板可放在可旋转房；旋转前置检查"不在门触发区"同样适用于折开的门洞；转完类别重算。有折痕的房间可以旋转。 |
| FOLD × 箱子 | `objectTraversal: true` 时箱子可穿折痕门洞；展开时箱子在门洞里 → 拒绝（§1.1.5）。 |
| FOLD × 光 | 光可穿已折开的门洞（§3.1.5）。 |
| 双轴 × 光 | 天窗随壳转，太阳不动：24 姿态各自决定哪扇天窗朝天（翼 B 后段 / 终章用）。 |
| 剪 × 旋转 | 剪口只能在不可旋转房间之间（校验）。 |
| 剪 × FOLD / CONNECT | 互不相干；剪口不能被折 / 连。 |
| Reset | 一次恢复：所有壳回初始姿态、连接 + 折痕顺序 + 剪口 + 发现 + 供电快照、光束重算。 |

## 6. 输入与文案
| 动作 | 键盘 / 鼠标 | 手柄 |
|---|---|---|
| `FoldMode`（新） | F | R3（右摇杆按下） |
| `RotateAxis`（新） | V | 十字键下 |
| 剪 | 按住 E（Interact）0.8 s | 按住 X |
UI 文案全部走 `UiText`（中英），按键名从绑定取；新增中文后重建字体子集（`Tools/subset_ui_font.py`），`NoHardcodedUiTextTests` / `FontCoverageTests` 不回归。提示：`hints` 支持 `{on:"FoldPanelSpotted", show:"Fold"}`、`{on:"CutLineSpotted", show:"Cut"}`。

## 7. 求解器（`Tools/LevelSolver/`）
- FOLD 动作（含上限、替换、最早展开；占用检查在抽象层忽略，人工复核）；剪动作（不可逆）；双轴 24 姿态（门类别随姿态变化）；光束（离散化：每个姿态 × 箱子位置集合下哪些感光板亮，按 §3.1 规则在纯几何上追踪，含穿门）。
- 输出每关最短解与死局列表，写进关卡设计说明。

## 8. 分阶段与分工（确认后执行）
| 阶段 | 内容 | 谁 | 验收 |
|---|---|---|---|
| P1 纯逻辑 | 数据字段与校验（§1.2/2.2/3.2/4.2）、`RoomGraph` 的 Fold / Cut / Kind / Snapshot、`RoomPose`、`LightBeamSolver`、`IPowerSource` 接口 + EditMode 测试 | codex | lead 跑 `verify.sh`；现有指纹不变 |
| P2a FOLD 运行时 | `SocketAim` 抽取、`FoldController`、生成器挂接、灰盒零件、输入、HUD / 扫描器 / 文案、日志、`Sandbox_Fold_01` | codex 写 → Claude subagent 调 PlayMode 与手感 | `verify.sh play` 全绿；沙盒交用户试玩 |
| P2b 双轴 | `RoomShell` / 控制器 / 预览 / 涂装 / 乘客按 `RoomPose`、`Sandbox_DualAxis_01` | codex → subagent | 同上 |
| P2c 光束 | `LightSensor` / `LightBeamSystem` / 天窗几何 / 灰盒光柱、`Sandbox_Beam_01` | codex → subagent | 同上 |
| P2d 剪 | Cut 几何与紧贴校验、`CutInteraction`、`Sandbox_Cut_01` | codex（或 kimi 小任务）→ subagent | 同上 |
| 美术线 | 折纸版折痕板 / 折叠动画 / 光柱 shader / 感光板 / 剪口动画 / 双轴十字安全带 | Claude subagent（与折纸精致度任务同线） | 用户看图 |
| 求解器 | §7 | Claude subagent | 每个沙盒有解 |

P2a–P2d 按顺序给 codex（同一工作区，避免互相堵编译）；每段完成后先给用户试沙盒，再做下一段的手感细调。第 3 章关卡设计（教学 3–4 关 → 3 条翼 → 终章）在 P2a 沙盒被用户认可后开始写，用求解器验证后落地。

### 文件归属（P1 / P2 期间）
| 线 | 可写 |
|---|---|
| codex（玩法） | `Scripts/{Core,Spatial,Rooms,Puzzles,UI}/**`、`Editor/LevelGameplayBuilder.cs`、`Editor/GreyboxRoom*`、`Data/Levels/Sandbox_{Fold,DualAxis,Beam,Cut}_01.json`、`Settings/NullSpaceControls.inputactions`、`UI/*.uxml`、`Resources/UiStrings.json`、`Tests/**` |
| Claude subagent（美术） | `Art/**`、`Scripts/Rendering/**`、`Editor/LevelPresentationBuilder.cs`、`Editor/PaperLevelStyle.cs`、`Editor/CompiledPaperStyle.cs`、`Tools/Blender/**`、`Data/Styles/**` |
| 只读 | 现有关卡 JSON（16 个场景指纹必须逐字节不变）、`Resources/Chapters.json`（第 3 章关卡落地时再改） |

## 9. 验收（lead，每阶段）
`Tools/verify.sh play` 全绿；现有场景指纹逐字节不变（`LevelSceneFingerprint`）；macOS Release 构建 0 错误；构建内 `-autoplay` 九关仍 PASS；新沙盒在构建里 `-level` 能打开并由 PlayMode 测试走通一次真实操作；截图给用户看外观。

## 用户确认记录
- 2026-11-08：契约整体确认，四个开放点均选推荐方案：① 光束 = 太阳世界系不动、天窗随壳转（§3.1，替代原设计"光束固定在房间上"）；② 光可穿已连接的门，最多 4 次，与供电无关（§3.1.5）；③ 剪 = 对准剪口按住交互键 0.8 s（§4.1，不加 X 动词）；④ 剪开 = 紧贴房间之间的真开口，不走穿门传送（§4.1）。
