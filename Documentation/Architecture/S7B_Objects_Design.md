# S7B 物体与供电 — 实现契约（lead 冻结，改动需经 lead）

需求来源：`Documentation/GDD/Levels_v0.2.md` §4.4–4.13（SYS-10~17）、§5.2–5.3 / SYS-24 / SYS-27。本文件只冻结**公共接口与数据格式**，kimi（Scripts/）与 codex（Tests/）都以此为准，互不读对方未完成的文件。

## 分工与文件归属
- kimi-build：只写 `Assets/_Project/Scripts/**`（含 `Scripts/Editor/`）和 `Assets/_Project/Data/Levels/*.json`。
- codex-test：只写 `Assets/_Project/Tests/**`。
- lead：本文件、`Documentation/`、验收。冲突 / 契约要改 → 找 lead。

## Phase 1：数据层（SYS-13、24、27）
命名空间 `NullSpace.Rooms`，都在 `LevelLayout.cs` 同文件（JsonUtility，字段名即 JSON 键）。

```csharp
[Serializable] public class RoomLayout { ... public List<FixtureLayout> fixtures = new(); }
[Serializable] public class LevelLayout { ... public List<ObjectLayout> objects = new(); }

[Serializable] public class FixtureLayout {
  public string id;
  public string type;          // "Block" | "Tray"
  // Block: 房间局部坐标（原点=地板顶面中心），center=体心，size=三边长
  public Vector3 center; public Vector3 size;
  // Tray: 贴在 face 墙的内表面。center.x = 沿墙偏移（North/South 沿 +X，East/West 沿 +Z）、
  // center.y = 内框中心离地高度（center.z 忽略）；inner = 内框边长（正方形）；rim = 框条厚；depth = 从墙内表面伸入房间的深度
  public string face;          // "North" | "South" | "East" | "West"
  public float inner = 1.6f, rim = 0.2f, depth = 0.6f;
  public PlateLayout plate;    // 可空。压力板在托盘内底，与墙内表面齐平
  public bool IsTray { get; } public WallSide FaceSide { get; }
  public void Validate(RoomLayout room);
}
[Serializable] public class PlateLayout { public string id; public List<string> powers = new(); }
[Serializable] public class ObjectLayout {
  public string id; public string type;   // 目前只有 "Box"
  public string roomId;                   // 初始所在房间
  public Vector3 position;                // 房间局部、底面中心（同 Goal.center 约定）
  public float size = 1f;                 // 立方体边长
}
```

`DoorLayout` 新增：
- `public float elevation;` 仅墙门：**开口外包围盒的下边缘**离地高度（直立门 = 门槛高）。默认 0。
- `up`（已存在，原本只给舱口）现在墙门也可用：`"Ceiling"`（缺省，直立）、`"Floor"`（倒立）、墙面内的水平方向（侧躺：North/South 墙用 East/West，East/West 墙用 North/South）。
  - 开口中心 C：沿墙坐标 = `offset`；高度 = `elevation + extentY/2`，`extentY` = `up` 竖直时取 `height`，水平时取 `width`。
  - Socket 原点 = 门槛边中点 = `C − LocalUp·height/2`；forward 仍指向房间外；up = LocalUp。
  - `LocalUp` 对墙门返回对应向量（不再恒为 +Y）；`up` 缺省/空串 = 直立，行为与现有关卡**逐字节一致**。
- `public bool powered = true;`（SYS-14 初始供电，Phase 2 用，Phase 1 只解析 + 校验）。
- 校验：墙门 `up` 必须在墙平面内；包围盒进出墙面范围报 FormatException；同墙两扇门包围盒重叠报错（**同 offset 不同 elevation 且不重叠 → 允许**）；窗与门重叠校验按新包围盒。

`RoomLayout.Validate` 追加：fixtures id 唯一（房间内）；Block/Tray 必须整体在室内；不与任何门洞（含框、含门前 0.8 m 触发区投影）重叠；**可旋转房间的 fixtures 不得使外包围盒变化**（固定装置只能在室内）；非旋转房间只允许 Block（SYS-27），Tray 只在可旋转房间也行但不强制；`plate.powers` 必须指向存在的 socket（跨房间在 `LevelLayout.Validate` 里查）；`objects.roomId` 存在、`size>0`、物体盒在室内且不与 fixtures 重叠。

`GreyboxRoomSolver` / `GreyboxPart`：
- 新增 `GreyboxPart.Fixture`（Block 与 Tray 的框条）与 `GreyboxPart.PlateSurface`（板面，无碰撞）。Fixture 有 BoxCollider，随壳转，放进 `Collision`；渲染器默认 `m_Materials.For` 走 Wall。板面是 Geometry 里的装饰（命名 `Plate_<plateId>`）。
- Tray = 4 根框条（上下条宽 `inner+2·rim`、高 `rim`；左右条高 `inner`、宽 `rim`），沿墙法线伸入 `depth`。命名 `Fixture_<id>_Top|Bottom|Left|Right`；Block 命名 `Fixture_<id>`。
- `GreyboxRoomBuilder` 额外在 `InteractionPoints` 下为每块 plate 建空物体 `Plate_<plateId>`（局部位姿 = 内框中心、forward = 墙内法线、`localScale` 不用），挂 `PlateMarker` 组件（Phase 2 定义，Phase 1 不建组件，只建物体；**不要**因此改指纹以外的对象）。
- 不改现有关卡生成结果：没有 fixtures / objects / elevation / up 的关卡，场景指纹必须与改动前一致（`LevelSceneFingerprint` 测试）。

`RoomShell`：新增 `public IReadOnlyList<RoomFixture> Fixtures`（`RoomFixture { string Id; bool IsTray; Transform Transform }`），由 builder 填，Phase 2 的旋转 × 物体用。

### Phase 1 澄清（lead，覆盖上文冲突处）
1. **板的物体名 = `plate.id` 原样**（JSON 里 id 已带 `Plate_` 前缀，如 `Plate_R_01`）。InteractionPoints 下物体名 `<plateId>`；Geometry 里板面 `<plateId>_Surface`（部件类型 PlateSurface）。不要再加一层 `Plate_` 前缀。
2. Tray 在任何房间都允许（可旋转或不可旋转），Block 同理；不另设限制。
3. 校验边界：重叠按**开口/装置包围盒严格相交**判定，恰好贴边（相接面）不算重叠。
4. **门重叠按含门框的盒子**（`DoorLayout.WallOpeningBox`：开口 + 框；无门槛条，框只在 +up 一侧）严格相交判定，相接不算重叠。
5. JsonUtility 会把缺省的 `plate` 实例化成非空空对象；判断“有板”一律用 `FixtureLayout.HasPlate`，测试里不要断言 `plate == null`。

## Phase 2：运行时（SYS-10/11/14/15/16/17）

### 分工
- **kimi-build（2A）**：下面除 SYS-12 外的全部运行时 + 生成器 + 沙盒内容。允许改 `DoorTraversalController`（仅：未供电不可穿越、出口盒把物体算作占用）和 `PlayerMotor`（仅：推箱钩子）。
- **Claude subagent（2B，2A 合入后）**：SYS-12 旋转事务 × 物体、预览固定装置落点、相位表现。改 `RoomRotationTransaction/Controller/Preview`。
- **codex-test**：先写下面"纯接口"的 EditMode 测试（与 2A 并行）；2A 通过后写 PlayMode；2B 通过后写旋转与主解机器人测试。

### 纯接口（EditMode 可测，名字冻结）
```csharp
namespace NullSpace.Puzzles
public static class MovableBodyMath {
  public const float PushSpeed = 2f, FallAcceleration = 9.81f, TerminalSpeed = 20f;
  // moveDir 在垂直于 gravity 的平面上的分量，吸附到该平面内 4 个世界轴向之一（单位向量）。
  // 平面分量长度 < 1e-4，或两轴分量绝对值之差 < 1e-3（平局）→ 返回 Vector3.zero。
  public static Vector3 PushAxis(Vector3 moveDir, Vector3 gravity);
  // 下落速度一步：min(speed + FallAcceleration*dt, TerminalSpeed)，speed>=0
  public static float StepFallSpeed(float speed, float dt);
}
public static class PressurePlateMath {
  public const float Debounce = 0.1f;
  // 板“在地上”：板的室内法线与 −gravity 的点积 > 0.99
  public static bool IsFloorFacing(Vector3 plateInwardNormal, Vector3 gravity);
  // 去抖：raw 持续与 current 不同满 Debounce 秒才翻转。返回新的 (state, timer)。
  public static (bool state, float timer) Debounced(bool current, bool raw, float timer, float dt);
}
```
`NullSpace.Rooms.RoomGraph` 新增：
```csharp
public bool IsPowered(string socketId);                 // 未知 id → false
public bool SetPowered(string socketId, bool powered);  // 未知 id → ArgumentException；值变化才返回 true 并触发 PoweredChanged
public event Action<string, bool> PoweredChanged;
public bool IsTraversable(string socketId);             // 已连接 且 本端与对端都供电
// DoorSocketInfo.IsPowered { get; internal set; } 初值 = DoorLayout.powered
// Snapshot/Restore 包含供电；Restore 对每个变化的 socket 触发 PoweredChanged
// 供电不影响 CheckConnect/Connect（连接本身不变）
```

### 运行时行为（kimi 2A）
- **MovableBody**（`NullSpace.Puzzles`，`Scripts/Puzzles/MovableBody.cs`）：场景根 `Objects/<id>`，BoxCollider（边长 size）+ kinematic Rigidbody + 渲染器（灰盒立方体）。所在房间 = `RoomGraphManager.FindRoomContaining(中心)`；沿该房间 CellGravity 下落（`StepFallSpeed`），box cast 碰撞，不旋转、不翻倒；着地即速度 0。**物体永远不离开所在房间的室内盒**（SYS-15：膜对物体总是实心，等价于把盒子夹在 `RoomShell` 室内范围内）。公开：`Id`、`Size`、`Room`、`IsGrounded`、`InStasis`、`EnterStasis()`、`ExitStasis()`（重新探地）、`ResetToInitial()`、`event Action<MovableBody> Landed`、`static IReadOnlyList<MovableBody> All`。
- **推箱**（SYS-11）：`PlayerMotor` 水平移动 cast 撞到 MovableBody 且玩家着地、箱子着地、移动方向与撞击法线反向时，调用 `MovableBody.TryPush(axis = PushAxis(移动方向, 重力), dt)`：箱子沿 axis 以 2 m/s 滑动（cast，撞到即停，**不爬台阶**），玩家速度在该轴上限制为 2 m/s。不能拉。玩家可站在箱子上（普通碰撞）。
- **PressurePlate**（`Scripts/Puzzles/PressurePlate.cs`）：挂在 `InteractionPoints/<plateId>`（随壳转），`Id`、`Powers`、`IsPressed`、`event Action<PressurePlate,bool> Changed`。raw = `IsFloorFacing(transform.forward, room.CellGravity)` 且 有 MovableBody 或玩家脚在板面上方的体积内（inner×inner × 沿法线 0.4 m）；`Debounced` 去抖。
- **供电接线**（RoomGraphManager）：被任何板 `powers` 的 socket 的供电 = 那些板中任一按下（OR）；不被任何板控制的 socket 保持 JSON 值。`IsMembraneSolid` 在未供电（`!IsTraversable` 且已连接）时为真；未供电膜用新增 `MembraneOffline` 材质（暗 Navy，Unlit）。
- **穿门**：`DoorTraversalController` 用 `IsTraversable` 代替"已连接"判断；`IsExitBlocked` 把 MovableBody 的碰撞体也算作占用。
- **Reset Puzzle**（SYS-16）：`PuzzleDirector` 重置时对所有 MovableBody 调 `ResetToInitial()`；供电随 Snapshot 恢复；板状态清零后自然重算。
- **扫描器**（SYS-17）：Socket 行未供电显示 `OFFLINE`，被板控制时显示来源 `PLATE R_01`（`ShortName` 去掉 `Plate_` 前缀）；`ScannerView.Text` 也包含。
- **生成器**：`LevelGameplayBuilder` 为 `objects` 生成 `Objects/<id>`（世界位置 = 房间 position + 局部 position + 半边长·up），为每个 plate 挂 `PressurePlate`；有 objects 或 plates 时场景里 RoomGraphManager 拿到它们。没有这些字段的关卡生成结果不变。
- **沙盒** `Sandbox_Objects_01`：按 Levels_v0.2 §4.1–4.7 的 E / R / X 布局（R 可旋转、Ridge、Tray+Plate_R_01→Socket_R_02 初始 OFFLINE、Box_01、X 有 Goal）。

## 验收（lead 执行）
`LevelSceneGenerator.GenerateAllBatch` → `unity test`（EditMode 再 PlayMode，`--filter NullSpace`）全绿；`console` 无错；既有测试**零改动**通过（除 SYS-24 明确要求改的断言）。

## SYS-12 implementation notes（2B，Claude subagent）

**分层**：`NullSpace.Rooms.IRotationPassenger`（`Scripts/Rooms/RotationPassenger.cs`）是旋转事务眼里的"物体"：`Room`、`Center`、`Orientation`、`HalfExtents`（世界系盒）、`InStasis`、`EnterStasis()`、`ExitStasis()`、`ShowRotationBlocked()`。`RotationPassengers.All / Register / Unregister / CollectIn(room, list)` 是注册表。`MovableBody` 实现该接口并在 OnEnable/OnDisable 注册，Rooms 代码不引用 Puzzles。

**事务**（`RoomRotationTransaction`）：
- 新拒绝原因 `RotationRejection.ObjectBlocked`（枚举末尾追加，旧值不变）。
- `Check(room, axis, dir, occupants, out IRotationPassenger blocker)` 新重载；旧重载转调它。顺序：房间规则 → 每个 occupant 的 §1.5 规则（不变）→ 所有 `Room == room` 的 passenger。`occupants == null` 时仍检查 passenger。
- 判定：passenger 的盒（每边收缩 `OverlapTolerance` = 0.015 m）绕 Pivot 反转 Δ⁻¹ 后 `OverlapBox`，与房间**当前**的全部壳碰撞体（`room.OwnsCollider`）比较。**选全部壳碰撞体而不是只选 Fixture 的理由**：可旋转房间是立方体、绕体心转 90°（轴与边平行），把室内立方体映射到自身、把墙/地/顶板所在的外层映射到外层；物体被夹在室内，所以墙板、膜（墙中心面）、舱口框（与板齐平）在数学上不可能落进物体里（贴面由容差吸收）。能落进物体的只有伸入室内的碰撞体：Fixture（托盘框条、矮墙，设计用例）和墙门门框伸入室内的 5 cm 唇边——后者若不算，转完门框会嵌进箱子里，所以也应拒绝。因此"全部壳碰撞体"与"会伸进室内的碰撞体"等价，不需要按名字过滤，且与玩家 §1.5.3 规则一致。
- `RoomRotationTransaction.BlockingPassenger`：拒绝时的那个物体（否则 null）。
- Begin 验证通过 → 锁定 + 对房间内每个未在 stasis 的 passenger 调 `EnterStasis()`（`Passengers` 列出它们）；`Commit`（成功或失败回滚）和 `Rollback` 都会 `ExitStasis()`。控制器被禁用 → Rollback → 释放。所以直接用事务（测试、脚本）也会正确进入/退出相位。
- `MovableBody` 里"`ActiveTransaction.IsOpen` 时不模拟"的兜底已删除（由 stasis 唯一负责，避免双重处理）。

**控制器**（`RoomRotationController`）：`LastBlocker`（`IRotationPassenger`，仅 `ObjectBlocked` 时非空）。预览打开时两个方向各自的拒绝原因和 blocker 都记下来；切到被挡的方向时报那个方向的真实原因（以前固定报 `TargetPoseBlocked`）。拒绝 = 安全带闪红（原有）+ `blocker.ShowRotationBlocked()`。两个方向都被挡时报 +90° 的原因（原有行为）。HUD：`HUDController.RejectionText(ObjectBlocked)` = `"BOX IN THE WAY"`。

**表现**（`Scripts/Puzzles/MovableBodyVisuals.cs`，`MovableBody.Visuals`，运行时自动加到 `Objects/<id>` 上）：MaterialPropertyBlock 改 `_BaseColor`。`FlashBlocked()`：0.9 s（`FlashDuration`）Signal Red / Navy 6 Hz 交替；`SetPhased(bool)`（由 Enter/ExitStasis/ResetToInitial 调用）：Navy↔Ivory 阶梯噪声闪烁。闪红优先。结束后恢复为原有 property block（通常为空，`SetPropertyBlock(null)`）。测试可读：`IsPhased`、`IsFlashing`、`IsTinted`、`CurrentTint`。碰撞体在 stasis 中保持启用（物体世界位姿不变，此时玩家也在 stasis，无需关）。

**预览**（`RoomRotationPreview`）：每个 fixture 的碰撞盒（Block 一个；Tray 四根 `Fixture_<id>_Top|Bottom|Left|Right`）在每个可行方向画 12 条边的轮廓（一根 LineRenderer，选中方向 Signal Red 粗线，另一方向淡 Ivory）。`FixtureOutlineCount`（每次 Show 计数，Hide 清零）；`RoomRotationPreview.CollectFixtureBoxes(room, list)` 公开。被挡的方向不画（与原有门轮廓一致）。

**测试可用的名字**：`RotationRejection.ObjectBlocked`；`RoomRotationTransaction.Begin(...).BlockingPassenger` / `.Passengers`；`RoomRotationTransaction.Check(..., out blocker)`；`RoomRotationController.LastRejection` / `LastBlocker`（可强转 `MovableBody`）/ `Rejected` 事件；`MovableBody.InStasis` / `IsGrounded` / `Visuals.IsPhased|IsFlashing`；`RoomRotationPreview.FixtureOutlineCount`；场景对象 `RoomRotation`（控制器 + 预览）、`Objects/Box_01`。
