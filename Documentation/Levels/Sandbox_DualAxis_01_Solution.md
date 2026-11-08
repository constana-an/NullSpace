# Sandbox_DualAxis_01 — solution and pose notes

Three rooms: fixed entry A, an 8 m dual-axis cube B, and fixed EXIT room C. B uses world X and Z axes, a ceiling, gravity −Y and a 0.4 m safety margin. SCAN and ROTATE are enabled; CONNECT is disabled. Both door connections exist at the start. The sandbox is not in Chapters.json.

## Intended walkthrough

1. From A, walk north through A_01 → B_01. Walk to the middle of B, approximately feet `(0, 0, -0.5)`. The exit B_02 starts high on the north wall.
2. Press Q. The selected axis starts at X. Keep +90° and confirm with R. Remain near the centre. B_02 is now a floor hatch west of the player.
3. Press Q again, then V to select world Z. Keep +90° and confirm with R. B_02 becomes a low door on the east wall.
4. Walk east through B_02 → C_01, stepping over the 0.15 m frame lip. Walk onto C's EXIT pad.

The HUD uses binding display names, so the controls above describe the default keyboard bindings. Gamepad equivalents are LB, D-pad down and RB.

| Visit | Turn | Pose index | B_02 class | B_02 world centre |
|---|---|---:|---|---|
| Entry | Initial | 0 | HighWall | `(-2.75, 4, 4.125)` |
| First turn | X+ | 1 | FloorHatch | `(-2.75, -0.125, 0)` |
| Second turn | Z+ | 6 | LowWall | `(4.125, 1.25, 0)` |
| Reset | Initial | 0 | HighWall | `(-2.75, 4, 4.125)` |

Indices use P1's frozen RoomPose numbering. Turns left-multiply world axes: the final rotation is `Rz(+90) * Rx(+90)`.

## One-axis shortcuts and the remaining design constraint

This sandbox demonstrates both axes; it does **not require** both to finish. X+ alone lets the player depart through B_02 as a floor hatch. Z+ alone makes B_02 a low wall door.

Door placement alone cannot enforce the requested two-axis necessity in this otherwise open cube under the frozen traversal rules. For any axis-aligned exit normal, at least one of X or Z is perpendicular to it. Repeated turns about that axis can point the exit down, and a connected floor hatch permits departure. More generally, door height and class depend on the six local gravity directions; the other orientations within the 24 poses differ by world yaw.

Requiring both axes needs an additional puzzle constraint that blocks these routes. That constraint has not been added to the frozen mechanics. The PlayMode walkthrough exercises the intended two-turn route without asserting that it is the unique or shortest solution.

## Verification status

An independent integer rotation model confirms the pose indices, door classes and centres above. The JSON checker accepts the layout. The end-to-end robot test is `DualAxisPlayTests.Sandbox_WalkFromEntry_RotateXThenZ_ExitToFarRoom_AndComplete`; it compiles but has not run in Unity.
