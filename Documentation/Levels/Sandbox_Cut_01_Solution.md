# Sandbox_Cut_01 solution

The shortest route uses **two cuts and zero door traversals**. The sandbox is outside Chapters.json. Generate the scenes, then open Sandbox_Cut_01, or launch a generated build with `-level Sandbox_Cut_01`.

1. From the spawn in A, face the east dashed panel, Socket_A_01. Hold the current Interact binding for 0.8 seconds. Its pair, Socket_B_01, opens at the same time. Both panel colliders turn off immediately; the panels fade for 0.6 seconds. Reduced motion hides them immediately.
2. Walk east through the real opening into B, toward world (8.5, 0, 0). There is no traversal fade or teleport.
3. Walk north to roughly (8.5, 0, 1.5). Aim at Socket_B_02 and hold Interact for 0.8 seconds. This opens Socket_C_01 too.
4. Walk north through the opening into C. Continue toward the EXIT pad at world (8.5, 0, 10.3).

The scanner lists intact panels as CUT and open panels as CUT ✓. Movement and jump input stop during the hold; looking remains available. Releasing early, looking away, pausing, losing focus or resetting cancels the hold. A cancelled hold needs a fresh press.

A's north panel, Socket_A_02, is the tempting detour. It opens Socket_D_01 into D, whose north window provides an outside view and whose east window overlooks C. D has no second exit: return through the same opening to A. Cutting it first adds a permanent opening and a return walk without shortening the goal route. It does not create a deadlock. Reset restores every panel, collider, discovery state and the spawn.

## Authored geometry

All four rooms have interior size (8, 4, 8), wall thickness 0.25 m, normal downward gravity and no rotation axes. Positions are floor-centre origins.

| Room | World position | Cut sockets |
|---|---|---|
| A | (0, 0, 0) | East A_01, North A_02 |
| B | (8.5, 0, 0) | West B_01, North B_02 |
| C | (8.5, 0, 8.5) | South C_01 |
| D | (0, 0, 8.5) | South D_01 |

For a horizontal pair, the origin separation is half the two interior widths plus **both wall thicknesses**: (8 + 8) / 2 + 0.25 + 0.25 = 8.5 m. This follows the existing solver convention: a wall extends outward from the interior face by its full thickness.

For A→B, the socket planes are x=4.125 and x=4.375. Their separation is (0.25 + 0.25) / 2 = 0.25 m. Both outer faces are x=4.25. B→C and A→D have the same values along z. Each opening is exactly 2.2 m square, from y=0 to y=2.2, through the combined 0.5 m of wall. Matching windows on both sides of A/B and B/C allow a view into the next room before cutting.

`CutGeometryTests` checks all three pairs against the union of every room's collision boxes. After excluding only the two named panel colliders, a full 2.2 m box through the wall pair is unobstructed. A separate stacked-room test covers the ceiling/floor case.

The authored sandbox passes the compiled C# LevelLayout.Validate check outside Unity. The keyboard robot solution is implemented in CutPlayTests and compiles; it has not been run in Unity.
