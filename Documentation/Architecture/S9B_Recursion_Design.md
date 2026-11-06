# S9B 递归系统 + 关卡 05 — 实现契约（lead 冻结，改动需经 lead）

需求：`Documentation/GDD/Levels_v0.2.md` §5（THE RECURSION）与 SYS-20~26。SYS-24（墙门 elevation / up）与 SYS-27（静态平台 Block）已在 S7B 完成，直接用。

## 分工与文件归属
| 谁 | 内容 | 可写文件 |
|---|---|---|
| kimi-build | SYS-20、SYS-25、SYS-26、关卡 05 数据 + 序列 + autoplay | `Scripts/Player/**`、`Scripts/Spatial/DoorTraversalSolver.cs`（只改常量）、`Scripts/UI/**`（速度线）、新 `Scripts/Rooms/FallFeedback.cs`、`Scripts/Core/LevelSequence.cs`、`Scripts/Core/UiText.cs`、`Scripts/Puzzles/LevelAutoplays.cs` 及新 autoplay 文件、`Scripts/Editor/LevelGameplayBuilder.cs`（只加 FallFeedback 的场景对象）、`Data/**` |
| Claude subagent | SYS-21、SYS-22、SYS-23 | `Scripts/Rooms/DoorTraversalController.cs`、`ConnectController.cs`、`RoomGraphManager.cs`、`Scripts/Rendering/**`、`Art/Shaders/**`、`Scripts/Editor/LevelPresentationBuilder.cs`、`ArtLevelStyle.cs`（只为递归膜材质） |
| codex-test | 测试 | `Tests/**` |

两边不碰对方的文件；确需改对方文件 → 报告给 lead。

## SYS-20 空中不刹车（kimi）
纯函数（EditMode 可测，名字冻结）：
```csharp
namespace NullSpace.Player
public static class AirControl {
  // horizontal：当前水平速度（⟂ up）；wishDir：输入方向（⟂ up，单位或零）。
  // along = dot(h, wish)。along < walkSpeed → along 以 airAcceleration*dt 朝 walkSpeed 增加（不超过）；≥ walkSpeed → 不变。
  // 垂直于 wish 的分量以 airAcceleration*dt 朝 0 收敛。wishDir 为零 → 原样返回（空中无输入不减速）。
  public static Vector3 Step(Vector3 horizontal, Vector3 wishDir, float walkSpeed, float airAcceleration, float dt);
}
```
`PlayerMotor` 空中分支改用它。着地分支不变。

## SYS-25（kimi）
`DoorTraversalSolver.WallExitMaxSpeed` 6 → 8。

## SYS-26 下落表现（kimi）
`NullSpace.Rooms.FallFeedback`（场景对象 `FallFeedback`，所有关卡都有）：读玩家沿重力方向的下落速度 v。
- `public float WindVolume`（0..1）、`public float WindPitch`：v ≤ 4 m/s 为 0；4..20 线性到 1；程序合成风声（占位，与现有合成音频同风格）。
- `public float SpeedLineIntensity`（0..1）：v ≤ 8 为 0，8..20 线性到 1；**ComfortSettings 选“减少运动”时恒为 0**。速度线是 UI Toolkit 全屏叠加（屏幕边缘放射线条），不改 FOV。
- 穿门 Stasis / 暂停时淡出。

## SYS-21 自环无缝穿越（subagent）
条件：穿越 `Compatible`，且源与目标 Socket 在**同一房间**，且两者世界 `up` 相同（点积 > 0.99）。此时：
- 同一帧内应用映射（位置 / 速度 / 朝向），**不进入 `Transitioning`、不进 Stasis、不淡黑**；
- **不退出 CONNECT 模式**（ConnectController 保持当前步骤）；
- 仍触发 `Traversed` 事件（统计照常），出口仍按原规则解除武装 / 再武装，不能每帧反复触发。
公开：`DoorTraversalController.LastTraversalSeamless`（bool）、`SeamlessCount`（int）。其他穿越行为不变。

## SYS-22 递归膜（subagent）
手写 HLSL `SHD_RecursiveShaft`（URP Unlit 风格，不用 Shader Graph），视差假景深 + 重复门框环，画出“向下 / 向上延伸的竖井”。不是实时 Portal 渲染。
- 当两个已连接 Socket 构成自环（同房间、SYS-21 条件成立）时，两张膜用 `MembraneRecursive` 材质；否则照旧。
- 公开：`RoomGraphManager.IsRecursiveMembrane(string socketId)`。
- Greybox 与 Art_v2 风格都要有该材质。

## SYS-23 改连后重新武装（subagent）
`RoomGraphManager.TryConnect` 成功后，`Added` 两端以及所有 `Removed` 涉及的 Socket 清除“已解除武装”与 `ForcedSolid`，膜按新状态立即刷新。站在刚出来的地舱口上改连，膜立即打开。CONNECT 在空中可用（确认无着地限制）。

## 关卡 05 `Level_05_Recursion`（kimi）
按 Levels_v0.2 §5.1–5.5（坐标、尺寸、Socket、Ledge_P_01、EXIT 在平台上 (5, 3, 0)、abilities scan + connect，rotate = false）。房间 / Socket / fixture id 与文档表格**完全一致**（`Room_E` `Room_T` `Room_P`；`Socket_E_01` `Socket_E_02` `Socket_T_01` `Socket_T_02` `Socket_T_03` `Socket_P_01` `Socket_P_02`；`Ledge_P_01`）。序列：05 接在 04 之后，是最后一关。hints 按 §5.8。构建内 `-autoplay` 跑 §5.6 主解（自环 → 空中改连 T_02→P_02 → 落上平台 → EXIT）。

## 验收（lead）
`Tools/verify.sh play` 全绿；构建 0 错误；构建内 `-autoplay` 六关 PASS；§5.4 速度表三行各有 PlayMode 测试（落在坑 / 平台）；循环 10 圈无淡黑、CONNECT 不被打断；空中改连后下一次穿越去 P_02；按住 W 不改变 8 m/s 落点；Sprint 3 的 ≤ 6 m/s 断言改为 8。

## S9B implementation notes (SYS-21/22/23)

Implementer: Claude subagent. Files: `Scripts/Rooms/DoorTraversalController.cs`, `RoomGraphManager.cs`, `ConnectController.cs`,
`Art/Shaders/SHD_RecursiveShaft.shader`, `Scripts/Editor/LevelPresentationBuilder.cs` (GreyboxLevelStyle), `Scripts/Editor/ArtLevelStyle.cs`,
sandbox `Data/Levels/Sandbox_Recursion_01.json`.

### SYS-21 seamless self-loop
- Condition (single source of truth): `RoomGraphManager.IsSeamlessLink(sourceId, targetId)` = both sockets in the same `RoomShell`,
  `Dot(frameA.Up, frameB.Up) > DoorTraversalSolver.CompatibleDot (0.99)`, and `DoorTraversalSolver.IsCompatible(frameA, frameB)`.
  Pure pose test on the *current* world frames (follows ROTATE); does not look at connections/power.
- `DoorTraversalController` public API: `bool LastTraversalSeamless`, `int SeamlessCount` (seamless jumps are **also** counted in
  `TraversalCount`), `void Rearm(ICollection<string> socketIds)` (SYS-23 hook). `Traversed(source, target, result)` still fires;
  `result.Compatible == true`.
- **Trigger point**: a seamless link triggers on the **eye point** = capsule centre + `Up * (tuning.eyeHeight − tuning.height/2)`
  (0.75 m with defaults; constant, not the bobbing camera), not on the capsule centre. Reason: with the centre, the mapped eye would be
  ~0.75 m above the target ceiling-hatch plane (outside the roof) for 2–3 frames. With the eye, the camera is inside the room on both
  sides of the jump. The mapping itself is still rigid on the centre (`TrySolve` with `Position = centre`). For T_02 (floor, up South)
  ↔ T_03 (ceiling, up South) the rigid rotation is the identity: a pure translation of `+(H + t)` (14.25 m for a 14 m shaft, t = 0.25).
  Consequence for tests: the jump happens when the body centre is ≈ `t/2 + 0.75` m below the floor top (y ≈ −0.875 in the sandbox), and
  right after it the centre is ≈ 0.75–1.1 m under the ceiling-hatch plane (y ≈ 13.0–13.4) — still inside `Room_T`.
  Rooms are pre-filtered by the body (margin 0.6) as before; a room matched **only** by the eye considers only seamless doors.
  All non-seamless traversals still trigger on the centre and behave exactly as before.
- Crossing detection is the existing segment test (`HasCrossed(previous, now)`), so 0.33 m/frame (20 m/s @ 60 fps) or a hitch cannot
  skip the plane. No re-trigger: the target (T_03) is disarmed as before (re-arms once the body segment is > 1 m from its opening, ~2
  frames at terminal speed), and the mapped body moves *away* from T_03 (`Dot(v, n) < 0`), so it can never count as entering it.
  T_02 itself is never disarmed, which is what lets the loop repeat.
- What it does **not** do: no `Transitioning`, no `EnterStasis/ExitStasis`, no fade (`FadeAlpha` untouched), no `SpatialCue.Traverse`
  sound (wind is FallFeedback's job), gravity untouched (same cell). Calls `PlayerMotor.Place(pos, rot, vel)` (which also clears the jump
  buffer and `IsGrounded`, harmless mid-fall) and `PlayerCamera.SetPitch` (same pitch for an identity map). Exit-blocked handling is
  the same as for other doors (put back, `Blocked` event).
- **Timing**: everything happens inside `DoorTraversalController.Update` (`[DefaultExecutionOrder(50)]`): after `PlayerMotor.Update` (0)
  moved the body this frame, before `PlayerViewMotion` (100) and rendering. `Traversed` is raised synchronously from that Update, after
  pose/velocity are applied and `SeamlessCount`/`TraversalCount` incremented. A test coroutine resuming after `yield return null` sees the
  new pose in the same frame. `State` stays `Idle` throughout; `IsTransitioning` is never true for a seamless jump; `player.InStasis`
  stays false. Velocity is preserved exactly (identity map), so speed at terminal stays 20 m/s across 10+ loops.
- CONNECT: nothing in either traversal path ever exited CONNECT mode (searched: only `ConfirmTarget`, Esc/C input, Reset Puzzle, and
  `OnDisable` call `Exit`). The real gap was the room lookup: falling through a floor hatch puts the body centre under the floor (outside
  `Room_T`'s interior) for ~3 frames per loop, so `RoomGraphManager.PlayerRoom` is null then. New `ConnectController.CurrentRoom` =
  `graph.PlayerRoom`, else the room containing the **camera** (margin 0.3 m). `Enter()` and `FindAimedSocket()` use it, so entering
  CONNECT / aiming at T_02 mid-fall never fails with "NOT INSIDE A ROOM". `PlayerRoom` semantics are unchanged.

### SYS-22 recursive membrane
- Shader `NullSpace/SHD_RecursiveShaft` (`Assets/_Project/Art/Shaders/SHD_RecursiveShaft.shader`): unlit, opaque, Cull Back, passes
  `UniversalForward` + `DepthOnly` + `DepthNormals` (same ObjectId as SHD_Stylized_Flat). World-space per-pixel ray cast into an endless
  square tube of half size `_HalfSize` (1.1) centred on the renderer origin, running along −faceNormal (away from the viewer behind
  whichever face is drawn, so the floor hatch shows a shaft going down and the ceiling hatch one going up). Navy door-frame ring every
  `_Period` (2.2 m), thin Peach strip between rings, four wall tones (Ivory / Salmon), exponential depth fog into Navy (`_FogDistance`
  9 m), Peach light at the vanishing point, faint film tint + Ivory/Peach rim at the opening edge; rings drift away at `_ScrollSpeed`
  0.6 m/s. Thin edge faces of the film box are flat ring colour. Not portal rendering; no render textures, no extra cameras.
- Materials: greybox `Assets/_Project/Art/Materials/MAT_Greybox_MembraneRecursive.mat`, Art `MAT_Art_Membrane_Recursive.mat`
  (Art_v2 uses Salmon→Peach shade and NavyViolet fog). Colours are rewritten from `NullSpacePalette` on every generate
  (`GreyboxLevelStyle.ConfigureRecursiveShaft`), geometry values keep asset tweaks. Wired as `RoomGraphManager.MembraneRecursive` by
  both styles in **every** generated scene, so the shader is in builds via the scene reference (no Always Included entry needed).
- `RoomGraphManager.IsRecursiveMembrane(socketId)` = socket connected and traversable (both ends powered) **and**
  `IsSeamlessLink(socketId, partner)`. When true the membrane renderer's `sharedMaterial == MembraneRecursive` (falls back to
  `MembraneOpen` if unassigned). Sealed → `MembraneSealed`, unpowered → `MembraneOffline` as before. Collider rules unchanged (open =
  no collider unless ForcedSolid; ForcedSolid keeps the recursive look like it kept the open look).
- Switching: `ApplyMembrane` decides on every refresh (Awake, `TryConnect`, `RestoreSnapshot`, power change, ForcedSolid change). Also
  `RoomGraphManager.Update` re-checks sockets whose partner is in the same room (or that currently show recursive) every frame, so a
  ROTATE that breaks/creates the up-alignment updates the look. Scene files still bake the open film for initially-connected sockets;
  the recursive material is applied at runtime in `Awake`.

### SYS-23 re-arm on connect
- `RoomGraphManager.TryConnect` on success: collects `Added` (both ends), every `Removed` connection (both ends) and `NewlySealed`;
  clears `ForcedSolid` on all of them, calls `DoorTraversalController.Rearm(those ids)` (controller from the new serialized field
  `RoomGraphManager.Traversal`, else `FindAnyObjectByType` once), then `RefreshMembranes()` (+ `Physics.SyncTransforms`) and only then
  raises `Connected`. So standing on the floor hatch you just came out of and relinking it removes its collider in the same call; the
  motor falls through on its next step and the (armed) hatch triggers a traversal when the centre crosses its plane.
- Airborne: no grounded check exists anywhere in the CONNECT path (`PlayerInputController` gates CONNECT on modes/transitioning only;
  `ConnectController`/`TryConnect` never look at `IsGrounded`). Mid-fall connect T_02→P_02: replace semantics remove T_02↔T_03, T_03 is
  sealed (its film turns solid grey, recursive look gone on both), T_02 shows the normal open film; the next T_02 crossing is a normal
  (non-seamless, Transitioning) traversal to P_02.

### Sandbox `Sandbox_Recursion_01`
Single `Room_T` 6×14×6 at the origin, ceiling, wall 0.25. `Socket_T_01` East wall (Reconfigurable, sealed), `Socket_T_02` Floor hatch
centre (up South), `Socket_T_03` Ceiling hatch centre (up South); initial link T_02↔T_03. Spawn (−1.9, 0, 0) yaw 90 (facing +X, beside
T_02). Abilities scan + connect. Useful flows: walk east onto T_02 → endless loop; mid-fall CONNECT T_02→T_01 → next crossing is a
normal traversal out of T_01 (wall exit) and T_03 becomes sealed. Not part of `LevelSequence`.

### Known limits
- `RoomGraphManager.PlayerRoom` is null for ~3 frames per loop (body centre below the floor top before the eye-triggered jump);
  `ScannerView`'s "current room" rows can flicker during a fast loop. CONNECT itself is unaffected (`CurrentRoom`).
- The shader's tube is the opening's size, not the room's: it reads as an endless shaft of door frames, not a true view of the room.
  It assumes axis-aligned membranes (rooms turn in 90° steps) and 2.2 m square openings (`_HalfSize`).
- Only a seamless pair is eye-triggered; a non-seamless door shares nothing with this path.
