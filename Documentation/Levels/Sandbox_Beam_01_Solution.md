# Sandbox_Beam_01

P2c greybox sandbox. Generate scenes normally, then open `Sandbox_Beam_01`, or launch a regenerated build with `-level Sandbox_Beam_01`. It is intentionally absent from Chapters.json. SCAN and ROTATE are enabled; CONNECT and FOLD are disabled.

## Route

1. Start in A. `A_Floor` is lit after the 0.1 s debounce and powers A's exit, `Socket_A_01`. Leave the box where it starts for the shortest solution.
2. Walk north through A_01 → B_01. Walk into the cube's centre, near world feet `(0,0,-0.5)`.
3. Q opens ROTATE. Choose **X+ / +90°** with A/D if necessary, then R to confirm. The shell turns around the stationary player and world sun. `B_Pose` now lies on the world floor and receives the beam from the original south-face aperture.
4. After the sensor's 0.1 s debounce, B_02 is powered. It is now a low north-wall door, centred at world `(0,1.25,4.125)`, with a 0.15 m threshold. Walk north through B_02 → C_01.
5. Walk east across C. Its ceiling aperture sends light through C_02 → D_01. `D_Far` powers C_02, so this gate is already open. Light traverses the connected pair even while it is unpowered; power therefore cannot create a feedback deadlock.
6. Walk through C_02 → D_01 and onto D's central EXIT pad.

The shortest route uses one rotation and three door traversals. Wrong cube poses cannot bypass the sensor gate: B_02 is unpowered even when its opening is otherwise reachable.

## Box demonstration

In A, stand west of the box, near world feet `(-3.4,0,-14.3)`, face east and walk into it. Pushing it across the Peach beam extinguishes `A_Floor` and closes A_01 within 0.3 s. Keep pushing until the box passes the beam (centre x > 0); the sensor relights and the gate opens. The player's own body never blocks light.

Tests also place the box at world centre `(-0.8,0.51,-14.3)` to block the ray deterministically, then move it to `(1,0.51,-14.3)` to clear it.

## Authored light geometry

The sun direction is world `(0.35,-1,0.2)`, normalized by the runtime. Coordinates below are room-local, before shell rotation.

| Room | Aperture | Sensor | Powers |
|---|---|---|---|
| A, fixed | Sky_A: ceiling centre `(-2,4.125,-1)` | A_Floor: floor `(-0.55625,0,-0.175)` | Socket_A_01 |
| B, 8 m cube, X axis | Sky_B_Top: ceiling `(-2.5,8.125,-1.5)`; Sky_B_South: south `(-2.5,4,-4.125)` | B_Pose: north `(0.34375,5.625,4)` | Socket_B_02 |
| C, fixed | Sky_C_Link: ceiling `(3.1,4.125,0)` | — | — |
| D, fixed | Light arrives through D_01 | D_Far: floor `(-3.58,0,0.825)` | Socket_C_02 |

| B quarter turns | A_Floor | B_Pose | D_Far |
|---|---|---|---|
| 0 | lit | dark | lit |
| 1, X+ | lit | lit | lit |
| 2 | lit | dark | lit |
| 3 | lit | dark | lit |

A's box can independently extinguish A_Floor in any cube pose. All sensors and traces hold during any open rotation transaction; evaluation resumes at commit. Backspace resets shell pose, box, graph and player, then recomputes sensor power on the black frame. Scanner rows show each local sensor's state and target sockets.

## Verification status

C# assemblies compile against the installed Unity DLLs. Standalone checks confirm all four pose light states, the box obstruction and the two-segment C → D ray. The generated-scene PlayMode robot covers the route and interactions but has not run in Unity. Physics timing, rendering and the playable build still require the lead's Unity validation.
