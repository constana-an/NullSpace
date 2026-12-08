# NULL SPACE level solver v2

Offline Python + numpy solver for `Ch3_Mechanics_Contract.md` §7 and opt-in
Chapter 2 object traversal. No Unity,
network, or game JSON changes are needed. The C# runtime is the reference.

```sh
python3 Tools/LevelSolver/run_tests.py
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

The runner reports each module's result and duration, the ten slowest modules,
and the suite totals. It defaults to up to four workers. Use `-j N` to set the
worker count, `-k PATTERN` to match unittest names, or `--pattern 'test_*.py'`
to select test files. For a serial baseline, run
`python3 -m unittest discover -s tests -q` from `Tools/LevelSolver`.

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

Chapter 7 levels (items / item slots / follow spots / a prompt book / Stage doors) use `ch7_model.py` (see its
docstring): extra verbs `item-take` / `item-place` / `item-swap` / `spot-aim` / `cue-go`, forbid specs
`item[:ID]` (an item or a slot), `cue[:CODE]`, `go`, `spot[:ID[:AIM]]` (never turn the spot to that aim), and
`--act ID` to solve from the start of an act.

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
| `box:Box_A` | Never move that box, including Ch2 transfers, automatic falls and nudges |
| `box-via:A_01` | No box may cross A_01 at either end |
| `box-via:Box_A:A_01` | Box_A may not cross A_01 at either end |
| `scale`, `scale:S`, `scale:S:Half` | Chapter 5: never scale / never scale room S / never scale S to that level |
| `reveal`, `reveal:F_DOOR` | Chapter 5: never reveal any figure / that figure (also its timed `reveal-pass` / `reveal-cross`) |
| `mirror`, `mirror:M_1` | Chapter 5: never turn any mirror / that mirror |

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

The legacy state is `(room, CONNECT links, discovered sockets, poses, ordered folds,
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

* Except for optional Ch2 exit anchors below, player position, walking distance, jump paths, speed, falling time, collision
  sweeps, landings, ledges and in-room connected regions are absent. Reaching
  the goal room is the goal, not standing on its exact goal box. ROTATE ignores
  player safety bands and trigger occupancy; Ch2 adds box overlap rejection. Gravity-first arrival
  is accepted only with a clear exit box; its later landing remains unverified.
* FOLD occupancy is ignored. Every listed fold is flagged for manual review;
  unfolding the most recent arrival panel gets an additional explicit flag.
  Moving clear before folding is free at room scale. Box or player panel
  occupancy, including the Fold sandbox's demonstration crate, needs play review.
* In the legacy model, boxes move freely between declared same-room spots; no pushing paths,
  settling, tray capture, passenger motion, swept-volume or spot occupancy
  checks are made. A carry requires both a player-passable and box-passable
  connected departure and atomically moves player + box to the destination
  spot. Object-only autonomous transfer and runtime automatic box nudges are
  absent. Declared spots and their connecting paths must be checked by hand.
* Player-held plates are ignored. Spot→plate membership is designer input,
  not a contact/force simulation. Membership applies at every pose; rotating
  trays require review in the legacy model and cannot establish Level 04's physical shortest proof.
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

## 第 2 章：显式启用箱子穿门

sidecar 顶层写 `"model": "ch2"` 才启用本节规则。没有 sidecar，或 sidecar
没有这个标记，都沿用原模型：动作顺序、同行搬运、输出字段和统计不变。
第 3 章现有 sidecar 不迁移。关卡 JSON 的 `objectTraversal: true` 仍是箱子
穿门和玩家入场 nudge 的开关，单独写这个开关不会切换求解器模型。

新模型要求每只箱子都有 `boxSpots`。`center` 仍为相对房间 JSON 位置的
世界轴箱心坐标。以下例子假定两间房宽、深各 8 m，A_01 在北墙，B_01
在南墙，两端 offset 均为 0，箱子边长 1 m：

```json
{
  "model": "ch2",
  "boxSpots": {
    "Box_A": {
      "start": "store",
      "spots": {
        "store": {"room": "Room_A", "center": [1, 0.5, 2]},
        "approach": {"room": "Room_A", "center": [0, 0.5, 2]},
        "B_exit": {"room": "Room_B", "center": [0, 0.5, -3.49], "plates": ["Plate_B"]},
        "B_clear": {"room": "Room_B", "center": [0, 0.5, -2.49]}
      },
      "pushes": [
        {"from": "store", "to": "approach", "poses": {"Room_A": [0]}},
        {"from": "approach", "via": "Socket_A_01"},
        {"from": "B_exit", "to": "B_clear"}
      ]
    }
  },
  "plates": {
    "Plate_B": {"room": "Room_B", "normal": [0, 1, 0], "powers": ["Socket_A_02"]}
  }
}
```

`pushes` 是有向图，不自动补反向边。每条边必须指定 `from`，并在 `to`
和 `via` 中选一个：

* `to` 只连接同房间 spot，产生 `box BOX OLD->NEW`。未声明的 spot 之间
  不能推行。落点被固定物、箱子或已登记的玩家占用时拒绝。
* `via` 声明从该 spot 推向源门的路径，产生 `box-via BOX SOURCE->TARGET`。
  目标由当前连接决定。检查两端连接、供电、passes、尺寸、门洞适配、每箱
  武装状态及出口占用。**只移动箱子，玩家留在源房间**；玩家随后单独
  `traverse`。新模型不生成旧的同行搬运合并动作。
* `poses` 可把房间限制在指定 `pose24` 索引；可列出多个房间。可选
  `playerSpots` 列表限制玩家推行侧。不写时，路径声明承诺玩家在源房间内
  能到达推行侧。路径需要改变横向偏移时，先声明对齐门洞的中间 spot。
* 同房间的门对也必须走 `via`。普通 `to` 边只证明已验收的推行路径，
  不能拿它代替跨门搬运或跨越不可推行的坎。

`via` 将源 spot 的箱心沿门法线投到穿越平面，保留横向偏移；然后执行
`ObjectTraversal.ExitPosition` 刚性映射和夹取。横向各减 `size/2`，深度
下界为 `size/2 + 0.01 m`，上界为 `max(下界, 1 - size/2)`。之后沿目标
房间的固定重力落到第一个支撑面。落稳位置必须在 0.001 m 内唯一匹配
该箱子在目标房间的已声明 spot；缺少或存在多个匹配会报输入错误。
不允许从目标房间的任意 spot 中自由选落点。到达瞬间的世界坐标保存在
重放结果 `events[].arrival`，落稳位置保存在新状态的 `boxes`。

每个主动动作后都执行不计步数的落地结算，直到箱位和供电稳定。
箱子完整适配已连接、两端供电且允许它通过的地面舱口时自动穿越。
断连、断电、不允许箱子、尺寸不符、未武装或出口被占的舱口仍提供支撑。
旋转先用目标壳碰撞盒检查世界位置不变的箱子，按运行时每侧缩小
0.015 m；压箱则以 `ObjectBlocked` 拒绝。提交后重新落地，可能自动掉箱。
哪些 spot 能压住哪块板仍由 sidecar 声明，但只有板面法线与 `-gravity` 点积 > 0.99 时
才供电。法线默认来自 Tray fixture 的 face；自定义板必须在 sidecar 声明
`room` 和壳局部单位 `normal`。

状态在原字段后增加 `disarmed`（按 `box_ids` 排列的未武装门集合）和
`player`。箱子到达后目标门只对它解除武装。每次结算都按门的当前世界位姿
和箱心到门洞矩形的距离计算再武装，包括箱子移动、落地、nudge，以及旋转
提交后箱子世界位置不变的情况：

```text
DistanceToOpening(boxCenter) - size/2 > 0.5 m
```

严格大于才重新武装；侧向远离和法向远离都算，不以门心距离代替。
CONNECT 只改连接；箱位不被拉回，压板随当前姿态、当前箱位重算。

### 入场占用和 nudge

箱子入场遇到固定物、其他箱子或已登记的玩家，一律 `ExitBlocked`。
玩家入场在 `objectTraversal=true` 时才规划 nudge。墙门只向水平内侧推；
舱口依次尝试 up、−up、right、−right。选最小的 0.25 m 倍数位移，最多
1.5 m；检查扫掠路径、室内边界和落地后的支撑。候选位置必须精确匹配
已声明 spot；缺少 nudge spot 会拒绝，并在 JSON 的 `rejections[].detail`
说明位置。不会为凑到某个 spot 而跳过运行时首先选中的可行位置。
多箱按 box ID 顺序逐个规划；任一失败就撤销全部移动。实际 PhysX
重叠枚举顺序和连续接触仍需机器人验收。

玩家默认只有房间状态，此时不验证玩家是否堵住箱子出口，结果含明确
警告。需要证明这一点时，可登记有限的地面出口锚点：

```json
{
  "playerSpots": {
    "A_clear": {"room": "Room_A", "center": [0, 0.9, 0]},
    "A_exit": {"room": "Room_A", "center": [-3.5, 0.9, 0]},
    "B_clear": {"room": "Room_B", "center": [1.5, 0.9, -3]}
  },
  "playerStart": "A_clear",
  "playerArrivals": {"Socket_B_01": "B_clear"},
  "playerMoves": [
    {"from": "A_clear", "to": "A_exit"},
    {"from": "A_exit", "to": "A_clear"}
  ]
}
```

玩家锚点为世界轴包围盒，`center` 是盒心，默认 `half: [0.35, 0.9, 0.35]`，
可按重力方向设置。`playerArrivals` 按目标 socket 指定落稳后的锚点，
未指定的到达仍回到只有房间的状态。`playerMoves` 是验收过的步行边，
产生计 1 步的 `walk FROM->TO`，检查终点占用，也支持 `poses`。
这些锚点仅处理出口占用和推行侧，不支持箱顶、台面和跳跃区域。

### 拒绝、forbid、重放与死状态

新模型 JSON 增加 `model: "ch2"` 和 `rejections`，逐项包含源 BFS 状态 ID、
动作、原因及可选 detail。类型优先于尺寸拒绝；常见原因包括 `TypeBlocked`、
`TooLarge`、`ExitBlocked`、`ObjectBlocked`、`DoesNotFit`、`Disarmed`、
`NotConnected`、`Unpowered`。拒绝不生成 BFS 边，不计一次失败操作。
重放接口也返回相同原因：

```python
level = Level("Assets/_Project/Data/Levels/Sandbox_ObjectDoors_01.json")
state = level.initial()
result = level.replay(state, ("box-via", "Box_Gate", "Socket_A_03", "Socket_D_01"))
assert result.accepted and result.state.room == state.room
assert result.events[0]["target"] == "Socket_D_01"
reset = level.replay(result.state, ("reset",)).state
assert reset == level.initial()
```

解序列的 `manual_review` 标出已声明推行／步行路径、箱子落地或 nudge
的接触与时序，以及旋转时仍未模拟的玩家安全带和门口占用。

`--forbid box`、`box:BOX` 同时排除推行、独立穿门、自动落地／穿越和 nudge。
`box-via:SOCKET` / `box-via:BOX:SOCKET` 检查穿越任一端，既覆盖显式
`box-via`，也覆盖旋转、改连、推行后结算触发的自动穿越。若主动动作
包含被禁止的自动穿越，则整条动作边被过滤；不把门变成实心或人为生成
新的停留状态。旧模型的同行搬运同样支持新的 `box-via` forbid。

重放可在目标房间后继续，普通 BFS 仍到目标房就终止。`reset` 仅供重放，
不加入默认 BFS。死状态仍是完整可达图中无法再到达目标的状态，包含
每箱武装和可选玩家锚点；教学关应断言 `complete=true` 且
`dead_state_count=0`。测试同时检查零死局教学夹具和送错箱后的真实死局，
避免用 Reset 隐藏死状态。关卡概念稿中的 11 关还没有具体布局，本次
不声称已证明三关正式教学关零死局。

新版加载校验 `maxObjectSize`：0 表示不限，否则范围为 (0, 2.2]；未知
passes 报错；`objectTraversal=false` 时非缺省 passes / maxObjectSize 报错。
为保留旧 sidecar 的输入兼容性，新增的尺寸范围和开关组合校验只在
`model: "ch2"` 下执行；旧模型原有的 passes 校验保持原样。

### 沙盒验收和抽象边界

`levels/Sandbox_ObjectDoors_01.solver.json` 声明七只箱子的理想平地落点、
推行边、nudge spot 和自环再武装路径。`test_seven_box_autoplay_scene_replay`
按 C# autoplay 顺序检查 R_02 旋转掉箱、小箱过 0.5 m 门、Plug 堵出口、
ObjectOnly 送箱且人留 A、Big 送到 B 后玩家跟随触发 nudge、PlayerOnly
通人，以及进 E 后继续完成一次自环。拒绝和最终箱位逐步断言，不改沙盒
关卡 JSON。该 sidecar 是离线几何参考，还没有 Unity 机器人落点验收。

本模型仍不复制 PlayerMotor 或 PhysX：推行侧与连续推行路径由边声明；
跳跃、台阶、箱顶、逐帧碰撞、落地耗时、旋转提交当帧、1 秒重试、相位、
压板 debounce 和瞬态供电交给机器人测试。箱子按 ID 顺序结算到静态
快照，不能证明多箱同时运动的时序。静态落地按轴对齐支撑面理想接触
计算，不复现 PhysX skin/contact offset。玩家锚点也不是胶囊运动模拟。
仅能证明本离散模型内的解和死状态，不能替代运行时可玩性验收。

## Chapter 4: zones (`zones` in the level JSON)

A level with `zones` follows `LevelLayout.cs` / `RoomGraph.cs` (Ch4_BigLevel_Systems_Design.md section 0). Levels
without `zones` take exactly the old code paths (outputs are byte-identical; checked on C3 F1/F2/F3, C2 T1, C1 B1).

* **Same-zone only:** CONNECT needs both sockets in one zone (`OtherZone`), FOLD likewise. A socket's zone is its room's
  zone; both sockets of a cut pair belong to the pair's `zone` if given, else the zone of the room of the pair's `a`
  (not of the lexicographically smaller socket).
* **Fold cap per zone:** each zone's `maxActiveFolds` (default 1) counts only that zone's folds; replaced edges leave
  first, then the oldest fold of that zone is evicted. The level-wide `maxActiveFolds` is ignored (still range-checked).
  Initial folds above a zone's cap are an input error. Fold creation order is kept per zone (zones stay grouped in the
  state tuple so interleavings do not make duplicate states).

```text
solve.py LEVEL.json --zone-reset
solve.py LEVEL.json --zone Z2 [--zone-goal ROOM] [--zone-exit SOCKET ...] [--assume powered=S,S] [--assume unpowered=S,S]
          [--assume-link A:B] [--assume-cut PAIR] [--assume-beam ID@x,y,z] [--zone-goal-pose ROOM:POSE] [--zone-goal-light ID] [--zone-goal-plate ID]
```

**`--zone-reset`** (off by default; needs zones) adds the action `zone-reset ZONE`, available in any room of that zone
(cost 1, never a no-op edge). It mirrors `RoomGraph.ResetSockets` plus the zone's rooms: the zone's rotatable rooms go to
their initial pose; the zone's sockets (and cut pairs, by pair zone) return to their initial links / folds / cut state
(an initial partner outside the zone is re-linked and its current partner sealed, as in C#); boxes whose *initial* room is
in the zone return to their initial spot wherever they are; the player moves to the room of the zone's first
checkpoint; discovery is kept (the landing room's sockets are discovered on arrival). Dead means "no path to the
goal even with zone resets". The result adds `zone_reset`, `states_without_zone_reset` (reachable using no reset),
`solvable_without_zone_reset`, `shortest_length_without_zone_reset`, `dead_without_zone_reset_count` (states reachable
without any reset that cannot reach the goal without one) and `recoverable_by_zone_reset_count` (those of them that can
with resets). `--forbid zone-reset[:ZONE]` works as for the other verbs. Not available with `model: "ch2"` sidecars.

**`--zone ZONE`** solves one zone alone. Only its rooms move: start = room of the zone's first checkpoint (discovery
starts from the authored flags plus that room); goal = `--zone-goal` (must be in the zone) or the level goal if it is in
the zone; rotation, CONNECT, FOLD and boxes act inside the zone (boxes whose initial room is outside are frozen at their
spots, but still block / press plates); cut pairs are available only if the pair belongs to this zone. The rest of the
level stays as geometry at its initial pose, so light and gaze still see it. Leaving the zone: a door to another room is
a wall unless named by `--zone-exit SOCKET` (a socket of the zone whose fixed link / cut partner is outside); crossing
an exit door ends the search successfully, like reaching the goal. Power: plates / sensors outside the zone are ignored;
sockets they power must be set with `--assume powered=...` / `unpowered=...` (full ids or without `Socket_`; an assumed
socket is forced on / off, also against in-zone sources); an unnamed outside-controlled socket is unpowered and the run
prints a model note. Sockets outside the zone count as powered (so exit doors open) unless assumed unpowered. The result
adds `zone_scope` (rooms, goal, exits, assumptions, frozen boxes). With ch2 sidecars `--zone` is refused.

### Zone assumptions and state goals (Level_C4_School, master §11 Q6)

All need `--zone`. Goal conditions combine with AND; the location part is `--zone-goal ROOM`, else leaving through a
`--zone-exit`, else (when only state goals are given) anywhere in the zone.

| Flag | Meaning |
| --- | --- |
| `--assume-link A:B` | A CONNECT / FOLD pair outside the zone (both sockets outside) is present from the start, for light and play; it replaces the sockets' authored partners. Fold-kind pairs go to the folds. |
| `--assume-cut PAIR` | A cut pair of another zone (`A` or `A:B`; may touch the zone, e.g. 503 / 403) is open from the start. |
| `--assume-beam ID@x,y,z` / `@x,y,z` / `ID` | A sun-direction beam passes the world point (ID is a label); bare `ID` = the centre of that aperture / socket at its room's current pose. Fresh hop / length budget, no occlusion test, ignores colliders containing the point. Prefer the exact points `trace_c4_school.py` prints under "zone entry points": trunk openings are deliberately off-centre (the 503 cut is 0.6 m from the beam), so a centre ray can miss. |
| `--zone-goal-pose ROOM:POSE` | A rotatable room is in pose `POSE` (pose24 index 0-23, or turns from identity like `X+,Z+`). |
| `--zone-goal-light ID` | The light lights sensor `ID`, or passes aperture `ID` (crosses its mid-plane inside the square) or door socket `ID` (either side of a hop or cut). |
| `--zone-goal-plate ID` | A box holds plate `ID` down (sidecar spot membership, as for power). Combine with `--zone-goal ROOM` to also require the player's room (chapter 5 zone E: `--zone E --zone-goal Room_E1 --zone-goal-plate Plate_E5`). |

Zone exit conditions — final (stage 3, 2026-11-15; design doc `Documentation/GDD/c4/Level_C4_School_v0.3.md`). The
`@` points are the entry points `trace_c4_school.py` prints under "zone entry points"; re-read them after any trunk change.
Zones B and E need the box sidecar: `python3 Tools/LevelSolver/c4_school/sidecar.py` writes
`levels/Level_C4_School.solver.json` (generated; do not commit it), or pass `sidecar=c4_school.sidecar.merged()` in Python.
**Delete that file before running the test suite**: while it exists, `tests/test_c4_school.py` (`ZoneSolverTests`, which
build the level with zone B's content swapped out) fails with `Unknown sidecar boxes: ['Box_B401', 'Box_B404']`, because
`solve.Level` loads the file by default.
Add `--physical-doors` to any line to refuse departures through doors that `portal_clearance.py` finds blocked by a
neighbour room in that state (Issue #43; today it makes zone E unsolvable and B's no-light run dead, see v0.3 §6).

```sh
S="python3 Tools/LevelSolver/solve.py Assets/_Project/Data/Levels/Level_C4_School.json"
python3 Tools/LevelSolver/c4_school/zone_a_proof.py      # A, authoritative: aim rules + return route (solve.py has no aim
                                                        # model: `$S --zone A --zone-exit 503_cF --zone-goal-light 503_cF`
                                                        # finds a 7-step shortcut the 503 display board makes impossible)
$S --zone B --assume-beam @14.3316,15.4619,-0.7934 --zone-goal-light Gap_404B --zone-goal Room_G4 --zone-reset   # 11 moves
$S --zone B --zone-goal Room_G4 --zone-reset                                                                      # no light: 3 moves (hatch fall; blocked physically)
$S --zone E --assume-beam @26.1274,11.4953,-0.4351 --zone-goal-light Gap_304B --zone-goal Room_G3 --zone-reset   # 8 moves
$S --zone C --assume-beam @27.9874,7.7752,1.4249 --zone-goal-pose LT:0 --zone-exit Socket_LT_f --zone-reset       # 4 moves
$S --zone L --assume-beam @30.0110,3.7281,3.4485 --zone-reset                                                     # 1 move
$S --zone D --zone-goal Room_Q1 --zone-reset                                                                      # 3 moves
$S --zone D --zone-goal Room_Q2 --zone-reset                                                                      # 3 moves
```

Furniture (2026-11-15): `c4_school/furniture.py` adds 182 school furniture Blocks (kind = id prefix, e.g. `SchoolDesk_302_W07`; doc `Documentation/GDD/c4/Furniture_v0.1.md`) after the zone modules; items that meet a keep-out (door volumes, hatches / apertures + 0.5 m, checkpoints, windows, per-room plan boxes) are dropped. The solver sees them as solids for light and gaze but does not model standing on them: `tests/test_c4_furniture.py` checks floor walking, beam clearance (>= 0.3 m in every traced state) and the reach rules. All proofs above are unchanged by it. `gen_c4_school.py` also writes the art manifest `Documentation/GDD/c4/Furniture_v0.1.json` (`--check` compares it); `python3 Tools/LevelSolver/c4_school/furniture.py` prints per-room counts.

`--zone-reset` in zone mode offers only the scoped zone's reset. (Before 2026-11-15 it also offered the reset of whatever
zone the player stood in after leaving through a `--zone-exit` without meeting the goal; for zone C that was L's reset
from G1, which landed in the lobby outside the model and showed as 88 artefact dead states.) Zone D runs through
`solve.py` directly now that `physical_model.Room.eye_points` puts the eye grid on a sideways-gravity room's floor
(`c4_school/gravity_gaze.py` was the first version).

In `--zone` mode gaze samples only the zone's red / fold sockets (no other socket can be a CONNECT / FOLD target there),
and `LevelModel.visible` culls boxes outside the sight segments' bounding box (exact); a zone run of the school takes
seconds instead of minutes.

`check_level_json.py` knows the zone keys: it validates `zones` / `culling` / cut-pair `zone` (rules of
`LevelLayout.ValidateZones`, plus: each zone has at least one checkpoint, in a non-rotatable -Y room of that zone) and no
longer needs them stripped; Fold / Cut socket kinds are accepted without projection.

### Chapter 4 rule extensions X1 / X2 (Ch4_BigLevel_Systems_Design.md section 6)

* **X1 always-open doorway** — a `cuts` pair with `"open": true`. It is in `state.cuts` from the initial state, needs no
  `abilities.cut`, never yields a `cut` action, and `zone-reset` keeps it (the pair is re-added to the cuts of the reset
  state). Light, player and boxes treat it exactly like an opened cut pair. Errors (as in C#): `open` on a connection; an
  open pair whose rooms are in different zones. `check_level_json.py` checks the same two rules.
* **X2 `sun.occlusion: true`** — `beam_model.SunRoom` / `sun_occluded` port `Spatial/SunOcclusion.cs` line for line: an
  admitting aperture emits only if the line from its centre toward the sun crosses no other room's shell (outer box minus
  interior, in the room's own frame for its current pose) except entirely inside one opening prism: apertures, windows,
  opened cut pairs / open doorways (`open`), connected doors only where the line leaves the room (`in`, the reverse of the
  beam rule that maps departures), unconnected doors never. No ceiling = open top. The verdict depends on poses, edges and
  cuts, which are already the light cache key. `BeamModel.emitting(poses, edges, cuts)` lists the emitting apertures.
  Without the flag no shell model is built (results byte-identical). `check_level_json.py`: the flag must be a bool and
  exterior rooms are refused with it.
* `tests/test_ch4_extensions.py` mirrors the C# `Ch4ExtensionTests` geometry case by case and checks `Sandbox_Shaft_01`
  (open doorway lights SIDE, Sky_Under dark until OverW_c is cut, Sky_Above threads the cube in pose 0 only).

## 第 5 章：缩放、对齐图形、影子桥（`ch5_model.py`）

契约 `Documentation/Architecture/Ch5_Mechanics_Contract.md` §6；实现与差异报告 `Documentation/Architecture/Ch5_P3_Solver_Report.md`。
关卡里出现第 5 章数据（房间 `scale`、门 `concealed`、关卡 `figures` / `pits` / `mirrors` / `shadowSurfaces` / `casters`）
时 `solve.Level` 自动启用 `Ch5Model`；其他关卡完全不经过它（状态、结果与以前逐字节相同）。

**状态**：旧状态 + `anchor`（玩家在当前房间里站在哪个“台面块”）+ `scales`（每间可缩放房的档位）+ `revealed`（已永久揭示的图形）
+ `mirrors`（每面镜子的档位）。`state_json` 多出这四项。

**台面块（patch）**：第 5 章第一次需要“房间里的位置”。重力 −Y 的房间按 0.25 m 网格栅格化室内，每格保留头顶有 1.8 m 净空
（按当前倍率）的实体顶面（地板、Block / Tray、caster、曲柄、门框、舱口膜）；落脚点在 `pits` 盒里的格子作废（掉坑 = 回到
刚才的岸上，所以掉坑永远不是一步）。相邻格高差 ≤ 0.3 m 连成一块，按构成它的固定物命名（`floor`、`Ledge_S`、`Bank_Near`）。
块与块之间：爬升 ≤ 1.0 m（世界米，= 台面高 × 倍率）、走下边沿总可以；平跳 / 下跳 ≤ 2.0 m 水平间隙（2.0–4.5 m 记为复核
提示，不当作能跳）；尺寸 ≤ 1.0 m 的箱子顶面可以骑上去；影子面按当前镜子档位 + 房间里的箱子算出连通的平台；已揭示的桥图形连接
两端。每步之后锚点规约为所在强连通分量里编号最小的块，所以“走路”不单独占一步。

**门**：墙门从门内侧 1 m 以内、门宽范围内、门槛比块高不超过 1.0 m 且门楣下站得下 1.8 m 的块出发；地面舱口从舱口上方的块出发；
天花板舱口只能到达（同旧模型）。玩家要求两端世界门洞 ≥ 0.7 m 宽、≥ 1.8 m 高（所以 ×½ 的 1.1 m 门只过箱子）；连接要求两端
供电、都未封堵、世界门洞相差 ≤ 5 cm（尺寸锁，`RoomGraph.IsSizeLocked`）。光也不穿过封堵 / 尺寸锁的连接（`Level.light_edges`，
`RoomGraph.BlocksLight`），但供电不挡光（同 C#）。

**新动作**

| 动作 | 前提 → 结果 |
| --- | --- |
| `scale S ->Half @floor` | `abilities.scale`；在 S 里、站在可达块（或箱顶）上，目标倍率下头顶仍有 1.8 m；S 里每只箱子在目标尺寸下不出房间、不压固定物（BoxBlocked）→ 档位改变，玩家留在原块（按地板中心携带），骑箱者跟箱 |
| `reveal F` | 图形眼位可达（眼下 1.65 m、`posTolerance` 以内有可达块），绑定姿态满足 → 门图形解除封堵并“已发现”该门；桥图形永久连接两端 |
| `reveal-pass F a->b` | 限时门图形：揭示后立即穿过（保守：之后仍算封堵；门离眼位 ≤ 10 m） |
| `reveal-cross F ->FAR` | 限时桥图形：从能到的一端立即跑到另一端，眼位 → 近端 → 远端 ≤ 4 m/s × 2.5 s = 10 m；桥不进状态 |
| `mirror M 0->1 @Crank` | 曲柄在某个可达块水平 1.8 m 以内、高度在块面 −0.6…+1.2 m → 下一档（循环）。锚点只会是平台，不会是影子格，所以“站在桥上不能转”自然成立 |
| `rotate R X+ @Wall_North` | 旧动词，多了落点块：站在地面块上，转后落到同一格下的地面块 |
| `box` / `box-via` | 旧动词，多了：只能从箱子所在的可达块推；同块内滑动或向下掉，不爬升；单独穿门要从与门槛齐平的块出发、世界门洞 ≥ 箱子 |

**附表 sidecar**：可缩放房间里的箱位坐标写在房间“作者帧”（×1）里，底面中心随倍率携带、箱子尺寸不变；箱位可写
`"via": ["Socket_X"]` 指定从该门推进来时落在哪里。`levels/Sandbox_Scale_02.solver.json`、`levels/Sandbox_Shadow_01.solver.json`。

**分区**：区域重置同时恢复本区的档位、已揭示图形、镜子档位，玩家落到本区第一个存档点的 `spawn`；`--zone` 照常可用。
`--physical-doors` 对第 5 章关卡报错（门的出发判定已经按块做了）。

**沙盒结果**（`tests/test_ch5_solver.py`）

| 沙盒 | 状态数 | 最短 | 主解 | 证明必要性（都无解） |
| --- | ---: | ---: | --- | --- |
| Sandbox_Shadow_01 | 16 | 5 | 近岸曲柄转 3 次（0→3）→ 走影子到岛 → 岛上曲柄 3→0 → 走到远岸出门 | `mirror`、`mirror:M_1`（`box` 有解：箱子只是遮挡物） |
| Sandbox_Anamorph_02 | 49 | 12 | F_DOOR → F_BRIDGE → 限时 F_TIMED 跑过去 → ROT 转 X+ → F_ROT → F_RED → CONNECT X_02 E_01 | `reveal` 及每个 `reveal:F_*`、`rotate`、`connect` |
| Sandbox_Scale_02 | 73 | 9 | 缩到 ×½ → 箱子穿 1.1 m 门进 B → 上 0.95 m 台 → 在台上回 ×1 → S_02 → G → B → 箱上压板 → X | `scale`、`scale:S`、`scale:S:Half`、`box`、`box-via:S_03`（`scale:S:Double` 有解） |

三个沙盒在本模型下都**没有致命路线**（死状态 0）：掉坑回岸、缩放可逆、限时桥只通向前方。致命路线的检测由
`DeathFrontierTests` 的合成关卡覆盖（限时桥跑到死胡同 → 死亡前沿 `reveal-cross F_T ->FAR`）。

**C# ↔ Python 交叉验证**：`tests/gen_shadow_bridge_cases.py` 写 `tests/fixtures/shadow_bridge_cases.json`（期望值来自 Python），
`tests/test_ch5_geometry.py` 与 `Assets/_Project/Tests/EditMode/ShadowBridgeCrossValidationTests.cs` 读同一个文件。斜的影子边
会离个别网格角点非常近（大厅里最近 2e-5 m），float32 / float64 可能在那里分歧：离边 < 1e-4 m 的格子列为 `uncertain`，
两边跳过；其余格子逐格比较，合并矩形只在没有 uncertain 时比较，可达平台只在 `robust`（uncertain 全实 / 全空结果相同）时比较。
改了 `ch5_geometry.py` 或用例要重跑生成器（`--check` 只比较不写）。

**check_level_json.py**：`check_ch5.py` 逐条移植 `LevelJsonKeys`（未知 / 重复键）、`RoomScaleLayout.Validate`、门的
`concealed`、`LevelLayoutCh5.ValidateCh5`，以及新的提示触发 / 动词与 `abilities.scale`（缺省 false）。报错文字与 C# 相同，
只是 C# 会把消息再包一层 `Level '<id>': `（房间消息再包 `Room '<id>': `），Python 每个前缀只打一次。
`tests/test_ch5_check.py` 逐条对应 `Ch5LayoutTests.cs`。

## Chapter 6 standing doors

Chapter 6 adds free-standing two-faced doors (`rooms[].standingDoors[]` with `front` and `back` faces, 2.2 m x 2.2 m
openings in a 0.2 m thick panel). `physical_model.Room` exposes each face as an ordinary `LowWall` `Door` of that room
(with opposite forwards `-F` for `front` and `+F` for `back`, threshold 0, departable, and the two posts + lintel +
face membranes in `room.boxes()`), while `solve.py` allows `Exterior` rooms when standing doors are present and
forbids linking a standing door's front face to its back face. `portal_clearance.py` checks clearance on both sides of
each standing door (treating the same room's colliders on the far side of the panel as behind the portal), and
`check_ch6.check_standing_doors` validates id/room/facing/floor/clearance/socket/kind/objectTraversal/self-link/no-sun
rules (`tests/test_ch6_check.py`, `tests/test_ch6_standing.py`).

## Chapter 5 night (Ch5_Night_Amendment)

Levels that declare `sun.night` (and `timeSwitch`) enable the night model (`Ch5NightState` in `ch5_model.py`). In `--json` output, each state includes three additional fields:

* `time`: `"Day"` or `"Night"` (starts `"Day"` at level start; switches only in `time_after_arrival` upon arriving in `timeSwitch.roomId`, becoming `"Night"` only if the entry socket is in `timeSwitch.nightDoors` **and** every source in `timeSwitch.requires.latched` — §10 rule C — is already in `latched`, and `"Day"` otherwise). `zone-reset` preserves `time`, `stars`, and `latched`.
* `stars`: sorted list of lit `nightStars` ids.
* `latched`: sorted list of latched power source ids (`"latch": true`). `settle` latches active latch sources at `initial` and after every move; latched sources keep powering across time switches and resets and count as lit for `--zone-goal-light` in `solve.Level.is_goal`.

Night figures (`"time": "night"`) are shown, judged, and unconcealed/solid only at `"Night"` (returning to `"Day"` reconceals them; figures with `requires.nightStars` require all listed stars in `stars`). Time-gated `shadowSurfaces` (`"day"` / `"night"`) exist only at their time, and mirrors catching no moonlight (`light_at` returns `None`) join nothing.

Zone-scoped CLI flags (all require `--zone`, and require a level with `sun.night`):

* `--time day|night` — time of day at the zone start (`Day` if omitted).
* `--stars A,B` — comma-separated `nightStars` ids already lit at the zone start.
* `--latched A,B` — comma-separated latch sources (`"latch": true`) already latched at the zone start; e.g. a night start after the day wings (rule C: `timeSwitch.requires.latched`).
* `--zone-goal-star ID` — repeatable; requires night star `ID` to be lit at the goal.
* `--night-goal` — sets the goal to the level's `nightGoal.roomId` (unless `--zone-goal` overrides) reached at `"Night"` (requires `nightGoal.roomId`).

Moves and forbids:

* `star ID` — lights a trigger-based night star `ID` at `"Night"` when a reachable patch lies inside its `trigger` box. Sensor-based stars (`sensor`, `when: "lit"|"dark"`) are edge-triggered (§10 rule A): they light automatically on any non-`zone-reset` move with before/after `time == "Night"` whose edge transitions the sensor to its `when` state (`dark -> lit` or `lit -> dark`).
* `day-via DOOR` (`('day-via', door)`) — in `--zone` scopes that do not contain `timeSwitch.roomId`, if the player stands in `timeSwitch.roomId` at `"Night"` (after exiting the zone), this abstract move sets `time` to `"Day"` (standing in for walking out a day door and back in, proven separately by zone H, so early night exits do not produce artefact dead states).
* `--forbid star` / `--forbid star:ID` — forbids all `star` moves or the `star` move for `ID`.

Per-zone hooks (`Tools/LevelSolver/c5_night/`): `gen_c5_monument.py` invokes `c5_night.apply_all(rooms, extra, night)` across one module per zone (`zone_s.py`, `zone_h.py`, `zone_w.py`, `zone_e.py`, `zone_d.py`, `zone_n.py`). Each module defines `apply(rooms, extra, night)` to add only its own zone's night fixtures/apertures, level `figures`/`shadowSurfaces`, and at most one star in `night['nightStars']` without changing daytime content, geometry, or par (see each module for its zone's night content).

Validation (`check_ch5.py` and §10 rule B):

* `_validate_night` (and `check_keys`) rejects night fields when `sun.night` is absent and validates `sun.night.direction` (unit, `y < 0`), `timeSwitch` (non-rotatable/non-scalable `roomId`, non-empty unique own `nightDoors`), `timeSwitch.requires.latched` (rule C: non-empty unique list of existing `"latch": true` sources), `nightStars` (unique ids, at most one per zone, `trigger` or `sensor` + `when`), `figures[].time` / `requires.nightStars`, `shadowSurfaces[].time`, `latch` bool, `nightGoal`, and `apertures[].occlusion` (disallowed with `sun.occlusion`).
* `Ch5Model._check_boxes_off_timed_surfaces` (rule B) rejects any sidecar box spot resting on a time-gated `shadowSurfaces` area or a `"time": "night"` bridge figure.
* `check_ch5.check_aperture_margins` validates every aperture in every reachable pose under both `"Day"` and `"Night"` lights for levels with `sun.night`, raising `Ch5Error` if `abs(dot(-light, normal) - 0.2) < APERTURE_MARGIN` (`0.05`) unless `(levelId, aperture_id, pose, time)` is entered in `APERTURE_MARGIN_ACCEPTED` in `check_ch5.py` (currently `('Level_C5_Monument', 'Sky_W3', 4, 'Day')`).
* `check_ch5.check_windows` checks the `>= 5`° (`MIN_WINDOW`) rule separately for `"Day"` and `"Night"` (no exceptions; zone H fixed the T4 sliver by data).

Running a zone's night proof (for zone D's full night + return proof with pre-latched rule-C locks and `Box_D` at `aside_e`, run `tests/test_c5_night_zone_d.py`):

```sh
python3 Tools/LevelSolver/solve.py Assets/_Project/Data/Levels/Level_C5_Monument.json --zone E --zone-goal Room_E1 --time night --zone-goal-star Star_E
python3 Tools/LevelSolver/solve.py Assets/_Project/Data/Levels/Level_C5_Monument.json --zone W --time night --zone-goal-star Star_W
python3 Tools/LevelSolver/solve.py Assets/_Project/Data/Levels/Sandbox_Night_01.json --zone H --time night --zone-goal-star Star_H
python3 Tools/LevelSolver/solve.py Assets/_Project/Data/Levels/Sandbox_Night_01.json --zone H --night-goal
```

Running a specific night test module from the repository root:

```sh
python3 Tools/LevelSolver/run_tests.py --pattern '<file>'
```

Night test files:

* `tests/test_ch5_night.py`
* `tests/test_ch5_night_check.py`
* `tests/test_c5_night_base.py`
* `tests/test_c5_night_scope.py`
* `tests/test_c5_night_zone_w.py`
* `tests/test_c5_night_zone_e.py`
* `tests/test_c5_night_zone_d.py`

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

## Moves/par export

```sh
python3 Tools/LevelSolver/export_pars.py
python3 Tools/LevelSolver/export_pars.py --check
```

These commands use the interpreter with numpy described above. The exporter
includes every `Chapters.json` level plus every authored `Level_C2_*` and
`Level_C3_*` JSON. It writes `Assets/_Project/Resources/LevelPars.json` only
after every level succeeds. `--check` returns 1 for a missing/stale file and
never rewrites it; model/input errors return 2.

Par uses 0–1 BFS over `solve.Level` and its sidecars. Only `rotate`, `connect`,
`fold`, and `cut` cost one; walking, pushing, and traversals cost zero, matching
`PuzzleDirector`'s counters. This minimizes moves across all model routes,
rather than counting verbs along a shortest abstract-step route. A search cap
or an unexpected unsolvable level fails the export, rather than inventing par.

Explicit autoplay fallbacks cover Level 04 (pose-dependent tray capture),
Level 05 (ballistic ledge and reconnect), Level 06 (exterior), and C3 T2
(self-fold to an elevated ledge). The room model cannot establish their gameplay
minimum. Their values count successful verb commits in the handwritten main
autoplay routes, with `source: autoplay`; walking, retries, and rejected actions
do not count. The exporter prints solver vs autoplay counts and flags every
solver result below its authored main route. See [PARS.md](PARS.md) for the
shipped comparison and implementation/verification report. The underlying
solver's abstraction boundaries above still apply.

## 第 6 章：冰面滑箱（`ch6_slide.py`）

契约 `Documentation/Architecture/Ch6_Mechanics_Contract.md` §2.1 / §2.3 / §2.6。仅当关卡有 `rooms[].iceFloors[]` 且 sidecar 声明 `"model": "ch2"` 时启用（无 `iceFloors` 的关卡行为与之前完全一致）。

* **冰面几何**：每间房的 `iceFloors`（含可旋转房间按当前 `pose24` 旋转后的法向与位置，仅法向 · `−gravity` > 0.7 且在箱底 ±0.1 m 平面内有效）加上沿用 C# `IceFloorLayout.Thresholds` 的门槛条（半墙厚 × 门宽重叠）。
* **滑行规则**：接受 `box` 推箱边 `from → to` 后，若箱底在 `to` 与冰面矩形面积重叠（两轴均 > 1e−4 m），沿推箱方向（吸附到房间主轴）持续滑行，直到最先遇到：① 前方碰撞体（墙、固定物——高度 ≤ 0.1 m 的唇如托盘沿 `Tray_B` `depth=0.02` 跨过、其他箱子；关闭的门由房间夹取停在内表面，不是墙中的膜）；`box-via` 推过门后到达端有冰也继续滑（§2.6）；② 整个箱底离开冰面（停点 = 冰缘 + 箱长）；③ 箱心穿过对箱开放的门平面（按 `object_exit_position` 刚性映射位置与方向；`ExitBlocked` 时停在门平面处（运行时最多早一步）；到达端踩在冰上才继续，否则停在到达点）；④ 下方失去支撑（调用 `ch2` `settle_box` 下落并停止）。终点须唯一匹配已声明 `boxSpots`；`events` 记录 `slide`（`from` / `to` / `doors`）。P1 不把玩家建为滑行阻挡物。
* **校验**：`check_ch6.check_ice_floors` 镜像 C# `ValidateIceFloors`（`id` 唯一、`face`、面内范围、不与门洞 / 同面冰面重叠、非 `Floor` 仅限可旋转房间、`slideSpeed` ∈ [1, 6]）。
* **沙盒**：`levels/Sandbox_SnowInn_Ice_01.solver.json`（测试 `tests/test_ch6_slide.py`、`tests/test_ch6_check.py`）。主解（771 状态；死状态 0 只针对 sidecar 里声明的推法——每条都有测试确认玩家站得到箱子另一侧；把箱子推到普通墙边仍要 Reset）：

```text
start=Room_A goal=Room_E states=771
solvable=True shortest=3 shortest-solutions=1
  #1: connect A_01 B_01 | box Box_A start->A_on_ice | traverse A_02->E_01
dead-states=0
```
