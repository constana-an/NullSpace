# NULL SPACE level solver v2

Offline Python + numpy solver for `Ch3_Mechanics_Contract.md` §7. No Unity,
network, or game JSON changes are needed. The C# runtime is the reference.

```sh
python3 -m unittest discover -s Tools/LevelSolver/tests -v
python3 Tools/LevelSolver/solve.py Assets/_Project/Data/Levels/Sandbox_Beam_01.json
python3 Tools/LevelSolver/solve.py Assets/_Project/Data/Levels/Sandbox_DualAxis_01.json --forbid rotate:B:Z
python3 Tools/LevelSolver/solve.py Assets/_Project/Data/Levels/Sandbox_Cut_01.json --forbid cut --json /tmp/cut.json
```

Use a Python interpreter with numpy already installed. On this workstation that
is `/opt/miniconda3/bin/python3`; the Homebrew `python3` has no numpy. To run the
commands above unchanged in a shell:

```sh
export PATH="/opt/miniconda3/bin:$PATH"
```

## CLI and results

```text
solve.py LEVEL.json [--forbid SPEC ...] [--max-solutions N] [--cap STATES] [--json OUTPUT.json]
```

The baseline and **each independent** `--forbid` experiment report start/goal,
reachable states, shortest length, exact number of shortest solutions, solution
steps, dead-state count, and death frontier. Each frontier row groups the first
transition from a live state into a dead region by source room and action. It
includes the earliest action number, number of such transitions, and an example.
An unsolvable initial state has no live-to-dead frontier: it is already dead.

Every shortest solution is listed by default. `--max-solutions N` limits listing
and per-solution review flags, never exploration or the exact solution count.
`--max-solutions 0` gives counts without listing. Equal-cost actions that merge
into the same state remain distinct solutions. Same-room CONNECT/FOLD can be
initiated from either local panel, so those are distinct action sequences.

Forbid forms accept full ids or omit `Room_` / `Socket_`:

| Spec | Meaning |
| --- | --- |
| `rotate`, `fold`, `cut`, `connect`, `traverse`, `box` | Never use that verb |
| `rotate:B:Z` | Never turn B about world Z, in either direction |
| `fold:A_03`, `connect:A_01` | Never use that socket at either end |
| `fold:A_03:B_02`, `connect:A_01:B_01` | Never make that unordered pair |
| `cut:A_E` | Never cut the pair containing A_E, from either side |
| `traverse:A_01` or `traverse:A_01:B_01` | Never traverse that socket/pair |
| `box:Box_A` | Never move that box |

Exit status: **0** if baseline and every requested experiment are solvable;
**3** if any is unsolvable; **2** for bad input or a reached state cap. A cap
aborts the analysis with `complete: false` and unknown solvability; incomplete
exploration never reports dead-state counts. Forbidding `traverse` does not ban
an atomic `box ... via ...` carry; use `--forbid box` to exclude carries.

JSON includes every dead state's full state, frontier examples, initial state,
review flags, and complete per-forbid results. `pose_rooms` and `box_ids` give
the ordering of the `poses` and `boxes` arrays. State ids are BFS discovery ids.
The default search has no cap. Window visibility sampling can take about a
minute per C1B fixture; graph exploration itself is much cheaper.

## Exact rules within the room abstraction

State is `(room, CONNECT links, discovered sockets, poses, ordered folds,
cut pairs, box spots)`. Every action has cost 1, including walking through an
opened Cut pair. Goal-room states terminate play. Thus Cut's documented **two
cuts and zero teleport traversals** are **four abstract actions** here: two cuts
and two walks through physical openings. `traverse` is the CLI's common label
for either kind of room crossing; Cut crossings do not teleport in the game.

* `pose24.py` mirrors `RoomPose`: identity 0, BFS world +X/+Y/+Z, left
  multiplication, X+ = 1 and X+ then Z+ = 6. Rotations use the room's allowed
  axes, ±90°, and authored initial turns. Geometry rotates about local
  `(0, size.y/2, 0)` while cell gravity and loose boxes stay in world space.
* `physical_model.py` computes world opening centre, up/right/normal, floor
  plane, threshold and four door classes from pose and cell gravity, matching
  `DoorFrame`/`RoomShell`. LowWall (sill ≤ 1 m) and FloorHatch permit departure.
  All four destination classes permit arrival. The rigid gravity compatibility
  test is ported; incompatible gravity invokes runtime gravity-first arrival,
  rather than rejecting the link. Such solution steps receive review flags.
* Both ends must be powered and permit the body class. Object size limits use
  the strictest nonzero limit and the runtime's 0.0001 m tolerance. Arrival
  checks the destination's current collision boxes with the runtime's 5 cm
  exit-box shrink. A box occupying the exit is conservatively rejected.
* CONNECT mirrors enabled/type/discovery checks, same-room links, replacement,
  and the prohibition on disconnecting a Fixed partner. FOLD is separate,
  permits same-room pairs, rejects self/existing pairs, removes endpoint
  conflicts **before** oldest-first capacity eviction, and preserves fold
  creation order. Cut pairs open irreversibly. Fold/Cut openings always power.
* Entering a room discovers all its sockets; authored `discovered` is honored.
  Fixed rooms with windows reuse the existing CLAIM/GUARD gaze sampler with
  pose-transformed shells and targets. CLAIM discoveries are automatic, without
  adding a separate action for looking. Ambiguous lines are treated as hidden
  and reported, including C1B-2's W→N_02 case. Rotatable rooms have no windows.
* Power sources combine with OR. **Runtime detail:** `RecomputePowered`
  overrides an authored `powered` value when any plate/sensor controls that
  socket. Only uncontrolled sockets retain JSON power. Treating authored true
  as an unconditional OR would incorrectly bypass the Beam sandbox gate.

`beam_model.py` ports `LightBeamSolver` / `PhysicsBeamWorld` as pure geometry:
world normalized sun, strict facing dot > 0.2, one centre ray per admitting
aperture, first sensor disc (radius 0.4 m, surface offset 0.008 m), 60 m total
ray length, four door hops, rigid door mapping with 1 mm outgoing offset.
Cut openings keep the point/direction and step 1 mm forward instead of mapping.
Connected openings pass light regardless of power. Fifth hops stop the trace.
Player bodies and glass are ignored. Walls, slabs, colliding door/window frames,
Block/Tray fixtures, unconnected membranes/Cut panels and spot boxes block.
Aperture rims and Fold frames have no collider in `BoxSpec.HasCollider` and
therefore do not block. Collision frame depth uses `CollisionSize`, flush with
the wall, rather than its deeper visual mesh. Aperture rectangles subtract
shell boxes before pose transformation. Light sets are cached by poses,
unordered edges, physical Cut pairs, and box spots; fold creation order does
not affect light. Shell geometry is cached separately by poses.

Search reuses `solver_analysis.explore`: complete forward BFS, reverse goal
reachability, then a shortest-path DAG for exact counting and enumeration.
A dead state means no remaining path to a goal **in this model**, without Reset.
Goal states are terminal, as in the older tools.

## Abstractions requiring designer review

* Player position, walking distance, jump paths, speed, falling time, collision
  sweeps, landings, ledges and in-room connected regions are absent. Reaching
  the goal room is the goal, not standing on its exact goal box. ROTATE ignores
  safety bands, trigger occupancy and overlap rejection. Gravity-first arrival
  is accepted only with a clear exit box; its later landing remains unverified.
* FOLD occupancy is ignored. Every listed fold is flagged for manual review;
  unfolding the most recent arrival panel gets an additional explicit flag.
  Moving clear before folding is free at room scale. Box or player panel
  occupancy, including the Fold sandbox's demonstration crate, needs play review.
* Boxes move freely between declared same-room spots; no pushing paths,
  settling, tray capture, passenger motion, swept-volume or spot occupancy
  checks are made. A carry requires both a player-passable and box-passable
  connected departure and atomically moves player + box to the destination
  spot. Object-only autonomous transfer and runtime automatic box nudges are
  absent. Declared spots and their connecting paths must be checked by hand.
* Player-held plates are ignored. Spot→plate membership is designer input,
  not a contact/force simulation. Membership applies at every pose; rotating
  trays require review and cannot establish Level 04's physical shortest proof.
* Gaze is sampled, not continuous. It assumes the player can reach each sampled
  eye position and ignores movable boxes for gaze. CLAIM seals every membrane;
  graph-dependent discoveries through newly opened membranes may be omitted.
  Ambiguous/omitted discoveries can produce conservative false unsolvability.
* Light evaluates settled snapshots: no debounce, animation holds, disarmed
  hatches, temporary forced-solid membranes, rotation or crossing transients.
  AABB geometry uses float64 rather than Unity float32. Near-edge contacts need
  runtime review. Exterior cells are rejected. The loader validates supported
  structural fields, not every `LevelLayout.Validate` geometry constraint;
  use runtime validation before shipping authored levels.

These choices can change reachable/dead counts and shortest lengths compared
with a continuous physical playthrough. Reported counts are exact for this
explicit discrete model, rather than a Unity playability certificate.

## Adding a level / box spots

1. Author and validate the normal game JSON; no solver fields go in that file.
2. Run the CLI. Inspect gaze warnings, dead frontier and review flags.
3. If boxes must move, add `levels/<levelId>.solver.json`. Without it each box
   stays at its JSON position (bottom centre plus half its size on local +Y).
4. Verify spot geometry and movements in the game, then add a regression test.

Sidecar centres are **box centres**, in metres relative to the named room's
JSON position, in cell/world axes; they do **not** follow shell pose. Each box
has its own named spots. `start` is required. Optional `plates` on a spot lists
active plate ids. Alternatively, the sidecar's top-level `plates` mapping can
list `boxId:spotId` memberships and optional power targets:

```json
{
  "boxSpots": {
    "b1": {"start": "s0", "spots": {
      "s0": {"room": "Room_A", "center": [0, 0.5, 0]},
      "s1": {"room": "Room_A", "center": [2, 0.5, 0], "plates": ["Plate_A"]},
      "s2": {"room": "Room_B", "center": [0, 0.5, 0]}
    }}
  },
  "plates": {"Plate_A": {"spots": ["b1:s1"], "powers": ["Socket_B_02"]}},
  "notes": "Verify the push path and carrying route."
}
```

Plate power targets normally come from JSON fixtures. Top-level sidecar
`powers` supplies or replaces a plate's mapping when needed. Source membership
uses OR across boxes. The Beam sandbox sidecar supplies start/blocking/clear
spots from its solution document; the shortest route leaves its box alone.

## Fixture checks and legacy tools

| Fixture | Shortest abstract actions | Shortest sequences |
| --- | ---: | ---: |
| Sandbox_Fold_01 | 4 | 2 |
| Sandbox_DualAxis_01 | 3 | 2 (X+ or Z+ alone) |
| Sandbox_Beam_01 | 4 | 1 (X+, three crossings) |
| Sandbox_Cut_01 | 4 | 1 (east cut, north cut) |
| Level_01_Entry | 1 | 1 |
| Level_02_Rotation | 3 | 1 |
| Level_03_Connection | 4 | 1 |
| Level_C1_B1_BurnTheBridge | 7 | 1 |
| Level_C1_B2_TheRelay | 8 | 1 |

Level 04's physical proof needs pose-dependent push paths and tray capture;
Level 05's elevated goal needs recursive falling speed and ballistic landing.
Their physical regression tests are explicitly skipped with these reasons.
Under the requested room-goal abstraction, Level 05 trivially reaches its goal
room in one crossing; that result must not be presented as its gameplay solution.

`physical_model.py`, `connect_solver.py`, `solver_analysis.py`, and
`check_level_json.py` retain their existing interfaces. The latter is the old
C1B checker, not a chapter-3 schema validator. `connect_solver.py` and
`solver_analysis.py` are importable analysis modules with no argument parser.
The documented physical CLI continues to work, including `--solve`,
`--ambiguous`, and `--table-cache`:

```sh
python3 Tools/LevelSolver/physical_model.py Assets/_Project/Data/Levels/Level_C1_B1_BurnTheBridge.json --solve
python3 Tools/LevelSolver/physical_model.py Assets/_Project/Data/Levels/Level_C1_B2_TheRelay.json --solve --ambiguous hidden
```

Tests cover the four sandboxes, pose and door tables, beam obstruction/hops,
wrong-pose power, box blocking/carrying, FOLD order, irreversible cuts, OR power,
forbids, death frontiers, exact counts versus listing limits, caps, CLI exits,
legacy entrypoints, and the supported old-level shortest lengths.
