#!/usr/bin/env python3
"""Generates Assets/_Project/Data/Levels/Level_C6_SnowInn.json, chapter 6 (雪宿) phase 4, first cut.

Design: Documentation/GDD/c6/zones/Act{1_Dusk,2_Night,3_Dawn}_v0.1.md (all approved), systems contract
Documentation/Architecture/Ch6_Phase2_Systems_Contract.md (acts, frozen pools, side quests, walk-down outro).

The numbers are NOT retyped here: rooms, doors and fixtures are imported from the three solver drafts
(Tools/LevelSolver/c6_snowinn/act{1_dusk,2_night,3_dawn}.py), which the design docs name as the source of truth.
This file only merges them into one level (act 0 = the level JSON itself = dusk) and writes the act tables (night,
dawn), zones, checkpoints, side quests, hints and the goal.

Merge rules (the drafts disagree in two places; the later act wins, as its doc says):
  * Room_LEDGE: act 3 §0.1 #3 moves it behind the pond's low window (act 1's spot at z = -120 is void).
  * Room_BATH : act 3 §2 size 12 x 4 x 10 (act 2's 6 x 4 x 6 was a placeholder).
  * Room_POND : act 3's POND_ALL (the static extras exist in every act; the tables switch them).
Zones (contract §1.4): the whole main line is one zone MAIN; each side quest is its own zone. Where the docs used a
zone to stop a link (act 3's END zone for LEDGE) the act tables use `enabled: false` instead.

First cut scope: every side quest has its puzzle 1 (act 3 bell: puzzle 2, its draft); later puzzles of the side quests
(act 2 §5.3/§5.4, act 3 §5.3/§5.4) are not built yet.

Usage (repo root):
  /opt/miniconda3/bin/python3 Tools/LevelSolver/gen_c6_snowinn.py          # write the JSON
  /opt/miniconda3/bin/python3 Tools/LevelSolver/gen_c6_snowinn.py --check  # exit 1 if the JSON differs
"""
import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE / 'c6_snowinn'))

import act1_dusk as a1  # noqa: E402
import act2_night as a2  # noqa: E402
import act3_dawn as a3  # noqa: E402

LEVEL_ID = 'Level_C6_SnowInn'
LEVEL_PATH = ROOT / f'Assets/_Project/Data/Levels/{LEVEL_ID}.json'
V = a1.V
TRAY_TOP = 0.025  # a box resting on a plate sits on the tray (depth 0.02); y 0 overlaps the tray fixture


def clone(x):
    return json.loads(json.dumps(x))


def find_room(rooms, rid):
    for r in rooms:
        if r['roomId'] == rid:
            return r
    raise KeyError(rid)


def sock(rooms, sid):
    for r in rooms:
        for d in r.get('doors', []):
            if d['socketId'] == sid:
                return d
        for sd in r.get('standingDoors', []):
            for k in ('front', 'back'):
                if sd[k]['socketId'] == sid:
                    return sd[k]
    raise KeyError(sid)


# ---------------------------------------------------------------------------------------------------------------------
# Rooms
# ---------------------------------------------------------------------------------------------------------------------
# Back-mountain stairs (Tools/Blender/ch6/MountainGateDescent/CollisionGuide.json): three flights of six 0.18 m steps
# from the entry landing (art origin, y 0) down to the bottom landing (y -3.06). The room's floor is the bottom landing,
# so the room sits 3.06 m lower and its door is raised by as much; treads / landings are Blocks, and two banks keep the
# walk on the 2.4 m stair (the art's snow banks and pines stand on them).
DESCENT_DROP = 3.06
DESCENT_STEPS = [  # (z0, z1, top y in art space)
    (7.8, 10.0, 0.0), (7.42, 7.8, 0.0)] + [(7.42 - 0.38 * (k + 1), 7.42 - 0.38 * k, -0.18 * (k + 1)) for k in range(5)] + [
    (3.12, 5.52, -0.9)] + [(3.12 - 0.38 * (k + 1), 3.12 - 0.38 * k, -0.9 - 0.18 * (k + 1)) for k in range(6)] + [
    (-1.56, 0.84, -1.98)] + [(-1.56 - 0.38 * (k + 1), -1.56 - 0.38 * k, -1.98 - 0.18 * (k + 1)) for k in range(5)]


def descent_stairs(room):
    d = DESCENT_DROP
    room['position'] = V(room['position']['x'], room['position']['y'] - d, room['position']['z'])
    room['size'] = V(room['size']['x'], room['size']['y'] + d, room['size']['z'])
    room['doors'][0]['elevation'] = d
    fx = []
    for i, (z0, z1, top) in enumerate(DESCENT_STEPS):
        h = round(top + d - 0.001, 4)  # 1 mm under the sill: float32 top == sill counts as overlapping the trigger zone
        w = 6.0 if i == 0 else 2.4  # the entry landing spans the room: the banks stop short of the door's trigger zone
        fx.append({'id': f'DescentStep_{i:02d}', 'type': 'Block', 'center': V(0, round(h / 2, 4), round((z0 + z1) / 2, 4)),
                   'size': V(w, h, round(z1 - z0, 4))})
    bank_h, z0, z1 = round(d + 1.4, 4), -6.42, 7.8
    for side, x in (('W', -2.1), ('E', 2.1)):
        fx.append({'id': f'DescentBank_{side}', 'type': 'Block', 'center': V(x, round(bank_h / 2, 4), round((z0 + z1) / 2, 4)),
                   'size': V(1.8, bank_h, round(z1 - z0, 4))})
    room['fixtures'] = fx


def rooms():
    main = [clone(a1.GATE), clone(a1.YARD), clone(a1.HALL), clone(a2.LANE), clone(a3.POND_ALL), clone(a2.UP),
            clone(a3.LEDGE3), clone(a2.COURT), clone(a2.FLIP), clone(a2.BATHG), clone(a3.BATH), clone(a3.SVC),
            clone(a3.DESCENT)]
    descent_stairs(find_room(main, 'Room_DESCENT'))
    # The ledge's two stratified rock screens and the egg plinth are solid (Tools/Blender/ch6/PondToMountainGate and
    # MountainGateDescent art, room-local): the screens flank the walk from the gate (south one stops short of LEDGE_02's
    # trigger zone), the plinth stands 0.38 m (more than a step).
    find_room(main, 'Room_LEDGE').setdefault('fixtures', []).extend([
        {'id': 'LedgeRock_N', 'type': 'Block', 'center': V(1.05, 1.05, 2.72), 'size': V(0.85, 2.1, 2.56)},
        # playtest 2026-12-07: the south screen moved 1.35 m east (ArtParts nudge) out of the line from LEDGE_01 to
        # LEDGE_02 (it was the rock "in your face" on arrival), against the gate's south post; collider to the south wall.
        {'id': 'LedgeRock_S', 'type': 'Block', 'center': V(2.4, 1.05, -2.825), 'size': V(0.85, 2.1, 2.35)},
        {'id': 'LedgePlinth', 'type': 'Block', 'center': V(-2.015, 0.19, -1.915), 'size': V(1.19, 0.38, 0.61)}])
    # Act-1 exit doors are plate-powered at dusk (act 1 §2.1); the night / dawn tables pin them on.
    sock(main, 'Socket_POND_UP')['powered'] = False
    sock(main, 'Socket_UP_01')['powered'] = False
    # Plate_LANE powers the act-1 exit (act 2's LANE copy cleared the list for its night-only proof).
    find_room(main, 'Room_LANE')['fixtures'][0]['plate']['powers'] = ['Socket_POND_UP', 'Socket_UP_01']
    # Act-2 exit doors: plate-powered at night; dawn pins them on.
    sock(main, 'Socket_BATH_01')['powered'] = False
    # FLIP_H (act 2 §2.1): offsetZ 2.9 puts the sill flush with the floor at pose 1 (a 0.05 m sill stops the box,
    # act 2 §6.4 #2). The C# fit check adds the frame ring (2.9 + 1.1 + 0.15 > 4), so this hatch has no frame ring.
    sock(main, 'Socket_FLIP_H')['frameThickness'] = 0.0
    sock(main, 'Socket_FLIP_H')['offsetZ'] = 2.8999  # float32: 2.9 + 1.1 > 4.0 in the C# check
    # POND_E (act 2 §2.1) had its sill at the ice level 0.8; the C# pool check forbids a wall door's trigger zone
    # inside the pool box (y 0..0.9). Sill at the pool rim 0.9 instead: a 0.1 m step up from the ice (Issue: the
    # Codex art review hit the same rejection).
    sock(main, 'Socket_POND_E')['elevation'] = 0.9
    # Room_POND: an Exterior room may have neither windows nor hatches (C# ValidateExterior), and the bath needs the
    # low west window and the A floor hatch (act 3 §0.1 #2). Make it a walled room open to the sky, as the Codex art
    # review scene did ("无顶室内壳"); the sandbox Water_01 room is a walled room too.
    pond = find_room(main, 'Room_POND')
    pond.pop('type', None)
    pond['ceiling'] = False
    # Red doors that belong to later acts start sealed (enabled: false); their act's table switches them on.
    for sid in ('Socket_COURT_TFF', 'Socket_COURT_W', 'Socket_COURT_N', 'Socket_BATHG_01',
                'Socket_POND_H', 'Socket_POND_R', 'Socket_LEDGE_01'):
        sock(main, sid)['enabled'] = False

    side = [clone(a1.SIDE), clone(a1.SHED),                                     # A1S 石灯之铃（上）
            *[clone(r) for r in (a2.GUESTC, a2.GUESTD, a2.CLOSET, a2.GUESTE, a2.HIDE, a2.NOMON)],  # A2S7 无门之间
            *[clone(r) for r in (a2.LOFT, a2.EAVES, a2.ATTIC, a2.UPPER, a2.NOOK)]]   # A2S4 屋根裏
    steam = a3.steam_level()
    side += [clone(find_room(steam['rooms'], r)) for r in ('Room_STOREF', 'Room_STORE', 'Room_STOREIN', 'Room_STOREK')]  # A3S1
    bell = a3.bell_level()
    side += [clone(find_room(bell['rooms'], r)) for r in ('Room_BFRONT', 'Room_BYARD', 'Room_BVEST', 'Room_BHUT')]  # A3S6
    # Exterior cells are walked out of as well as into (yard hub, court, gate steps, ledge): their gatehouses are
    # render-only (RoomLayout.departableDoors). Without it every exterior door is SYS-30 arrival-only and the robot
    # could not leave the gate steps (2026-12-04).
    for r in main + side:
        if r.get('type') == 'Exterior':
            r['departableDoors'] = True
    dress_blocks(main + side)
    bound_blocks(main + side)
    return main, side


# Exterior edges that the art draws as a wall (expert review v1 §2-1, 2026-12-06): an Exterior room gets only a floor
# (GreyboxRoomSolver.SolveExterior), so the yard / courtyard plaster walls, the gate's boulder row and the wings of the
# ledge's mountain gate had no collision and the player walked through them (and fell off the facade).
# Audit (Editor probe: art-mesh height along each edge + eye-level shots, Screenshots/c6_walls/): YARD and COURT have a
# 3.5 m wall on all four sides; GATE's north edge is the boulder row either side of the gate (2.3-3.2 m); LEDGE's east
# edge either side of the mountain gate drops into the gap in front of the pond building. Left open on purpose (open
# snow, cliff drops, the trail; ExteriorBounds catches the player): GATE E / S / W, LEDGE N / S / W, all of DESCENT
# (its stair banks are DescentBank_*). Each wall is a thin Block on the inner face (fixtures must lie inside the room),
# split around every door's cut (opening + frame) with BOUND_DOOR_MARGIN to spare, so no door trigger zone is touched
# and boxes / ice lanes pass through the openings as before; a box stops BOUND_T short of the old room bound.
BOUND_T = 0.05
BOUND_DOOR_MARGIN = 0.3
BOUND_WALLS = [  # (room, wall, height)
    ('Room_YARD', 'North', 3.5), ('Room_YARD', 'South', 3.5), ('Room_YARD', 'East', 3.5), ('Room_YARD', 'West', 3.5),
    ('Room_COURT', 'North', 3.5), ('Room_COURT', 'South', 3.5), ('Room_COURT', 'East', 3.5), ('Room_COURT', 'West', 3.5),
    ('Room_GATE', 'North', 3.2),
    ('Room_LEDGE', 'East', 3.1),
]


def bound_blocks(rooms_):
    for room_id, wall, height in BOUND_WALLS:
        room = find_room(rooms_, room_id)
        hx, hz = room['size']['x'] / 2, room['size']['z'] / 2
        along_x = wall in ('North', 'South')
        # North / South run the full width; East / West stop at their faces so the corners do not overlap.
        lo, hi = (-hx, hx) if along_x else (-hz + BOUND_T, hz - BOUND_T)
        cuts = []
        for d in room.get('doors', []):
            if d.get('wall') == wall:
                half = d.get('width', 2.2) / 2 + d.get('frameThickness', 0.15) + BOUND_DOOR_MARGIN
                cuts.append((d.get('offset', 0) - half, d.get('offset', 0) + half))
        segs, a = [], lo
        for c0, c1 in sorted(cuts):
            if c0 > a:
                segs.append((a, min(c0, hi)))
            a = max(a, c1)
        if a < hi:
            segs.append((a, hi))
        side = {'North': hz, 'South': -hz, 'East': hx, 'West': -hx}[wall]
        n = round(side - BOUND_T / 2 if side > 0 else side + BOUND_T / 2, 4)
        for i, (s0, s1) in enumerate(s for s in segs if s[1] - s[0] >= 0.1):
            m, length = round((s0 + s1) / 2, 4), round(s1 - s0, 4)
            c = V(m, round(height / 2, 4), n) if along_x else V(n, round(height / 2, 4), m)
            size = V(length, height, BOUND_T) if along_x else V(BOUND_T, height, length)
            room.setdefault('fixtures', []).append(
                {'id': f'Bound_{room_id[5:]}_{wall[0]}_{i + 1}', 'type': 'Block', 'center': c, 'size': size})


# Solid dressing in the compiled inn rooms (art proposals Tools/Blender/ch6/inn/briefs/c6_bath_guestc_collision.json,
# c6_02_collision.json and c6_b1_collision.json, room-local box centre / size): pieces taller than 0.3 m and wider than 0.4 x 0.4 m that the
# player can reach. The props are baked into Room.fbx and carry no collider, so without these the player walks through
# the bath, the desk and the cabinets. Re-sync when the art moves (the proposals are rewritten with every art pass).
DRESSING_BLOCKS = [
    ('Room_BATH', 'Dressing_SouthBath', (-2.4, 0.32, -3.57), (4.4, 0.64, 2.54)),
    ('Room_BATH', 'Dressing_WashBench', (3.65, 0.24, 4.46), (3.25, 0.48, 0.58)),
    ('Room_BATH', 'Dressing_DressingRack', (-5.44, 0.725, 3.15), (0.63, 1.45, 1.38)),
    ('Room_BATH', 'Dressing_SoutheastSoakingTub', (2.0, 0.265, -3.69), (1.44, 0.53, 1.09)),
    ('Room_GUESTC', 'Dressing_SouthwestLuggage', (-3.12, 0.234, -3.31), (1.2162, 0.468, 0.7447)),
    ('Room_GUESTC', 'Dressing_NorthwestCabinet', (-3.48, 0.335, 2.85), (0.648, 0.67, 1.445)),
    ('Room_HALL', 'Dressing_Genkan_SugiShoeBench', (-4.62, 0.243, 2.57), (0.373, 0.485, 0.994)),
    ('Room_HALL', 'Dressing_Hall_AccountDesk', (-1.7, 0.43, 3.36), (1.86, 0.86, 0.65)),
    ('Room_HALL', 'Dressing_Service_NarrowCedarTeaConsole', (2.75, 0.35, 3.55), (0.89, 0.7, 0.362)),
    ('Room_UP', 'Dressing_Up_LowGameTable', (3.2, 0.201, 2.48), (0.86, 0.402, 0.58)),
    ('Room_UP', 'Dressing_Lounge_ColdCeramicHibachi', (4.23, 0.186, 2.48), (0.425, 0.372, 0.425)),
    ('Room_UP', 'Dressing_Guest_IndigoFutonFolded', (-3.5, 0.266, 2.48), (0.87, 0.533, 0.63)),
    ('Room_BATHG', 'Dressing_Bathg_OpenShoeRack', (-3.34, 0.643, 3.558), (1.47, 1.286, 0.405)),
    ('Room_BATHG', 'Dressing_Bathg_ChangingBench', (-0.98, 0.216, 3.4), (1.72, 0.432, 0.44)),
    ('Room_SVC', 'Dressing_Svc_PrepShelf', (-1.67, 0.371, -3.47), (0.53, 0.742, 1.21)),
    ('Room_SVC', 'Dressing_Service_PicklingCaskClosed', (-1.68, 0.237, -2.42), (0.431, 0.474, 0.431)),
    # C6-03 second pass (c6_02_collision.json on art/c6-03, Dressing_Pass2_*: wall stock, rails, ledge).
    ('Room_HALL', 'Dressing_Pass2_ReceptionStock_01', (-0.75, 1.63, 3.83), (1.58, 1.32, 0.285)),
    ('Room_HALL', 'Dressing_Pass2_ClothRail_06', (4.805, 1.526, 2.48), (0.183, 0.649, 1.06)),
    ('Room_LANE', 'Dressing_Pass2_ToolRail_01', (-3.43, 1.605, 2.79), (1.15, 0.65, 0.214)),
    ('Room_LANE', 'Dressing_Pass2_ClothRail_02', (0.24, 1.615, -2.795), (1.06, 0.649, 0.183)),
    ('Room_LANE', 'Dressing_Pass2_ServiceStock_03', (1.65, 1.48, -2.82), (1.11, 1.22, 0.265)),
    ('Room_UP', 'Dressing_Pass2_LinenStock_01', (3.18, 1.59, 2.83), (1.23, 1.04, 0.28)),
    ('Room_UP', 'Dressing_Pass2_ClothRail_04', (4.805, 1.635, -2.2), (0.183, 0.649, 1.06)),
    ('Room_BATHG', 'Dressing_Pass2_LinenStock_01', (-1.02, 1.68, 3.82), (1.23, 1.04, 0.28)),
    ('Room_BATHG', 'Dressing_Pass2_ClothRail_03', (4.28, 1.595, -3.835), (1.06, 0.649, 0.183)),
    ('Room_SVC', 'Dressing_Pass2_ServiceStock_01', (-1.82, 1.52, -3.46), (0.265, 1.22, 1.11)),
    ('Room_SVC', 'Dressing_Pass2_ToolRail_02', (1.78, 1.705, -0.96), (0.214, 0.65, 1.15)),
    ('Room_SVC', 'Dressing_Pass2_ClothRail_03', (1.805, 1.605, 5.27), (0.183, 0.649, 1.06)),
    ('Room_GUESTC', 'Dressing_Pass2_GuestLedge_03', (2.91, 0.737, 3.81), (1.37, 0.274, 0.29)),
    # C6-B1 act-3 side-quest rooms (briefs/c6_b1_collision.json).
    ('Room_STOREF', 'Dressing_B1_STOREF_TallWoodpile_01', (2.73, 0.922, 0.45), (0.524, 1.843, 1.724)),
    ('Room_STOREF', 'Dressing_B1_STOREF_BootsBench_03', (2.18, 0.24, -2.79), (1.302, 0.48, 0.342)),
    ('Room_STOREF', 'Dressing_B1_STOREF_MatRollStand_04', (2.62, 0.962, 2.62), (0.491, 1.924, 0.491)),
    ('Room_STOREF', 'Dressing_B1_STOREF_ShelfCrocks_05', (1.2, 0.382, 2.79), (1.302, 0.765, 0.362)),
    ('Room_STORE', 'Dressing_B1_STORE_TubRack_02', (3.148, 0.874, -3.741), (1.503, 1.748, 0.465)),
    ('Room_STORE', 'Dressing_B1_STORE_SakeBarrels_03', (3.62, 0.451, -2.25), (0.661, 0.901, 1.364)),
    ('Room_STORE', 'Dressing_B1_STORE_TawaraStack_04', (1.199, 0.364, -3.77), (1.581, 0.735, 0.407)),
    ('Room_STORE', 'Dressing_B1_STORE_MatRollStand_05', (-3.68, 0.962, -3.68), (0.491, 1.924, 0.491)),
    ('Room_STOREIN', 'Dressing_B1_STOREIN_ShelfCrocks_06', (-3.82, 0.382, -0.25), (0.362, 0.765, 1.302)),
    ('Room_STOREK', 'Dressing_B1_STOREK_IronCauldron_01', (2.2, 0.436, 2.2), (1.009, 0.872, 1.043)),
    ('Room_STOREK', 'Dressing_B1_STOREK_TubRack_02', (-0.298, 0.874, 2.741), (1.503, 1.748, 0.465)),
    ('Room_STOREK', 'Dressing_B1_STOREK_ShelfCrocks_05', (-0.62, 0.382, -2.79), (1.302, 0.765, 0.362)),
    ('Room_BVEST', 'Dressing_B1_BVEST_BootsBench_02', (-1.8, 0.24, 0.0), (0.342, 0.48, 1.302)),
    ('Room_BHUT', 'Dressing_B1_BHUT_Up_LowGameTable_02', (1.85, 0.201, -2.35), (0.86, 0.402, 0.58)),
    ('Room_BHUT', 'Dressing_B1_BHUT_TallWoodpile_04', (-2.73, 0.922, -0.5), (0.524, 1.843, 1.724)),
    ('Room_BHUT', 'Dressing_B1_BHUT_BootsBench_06', (2.79, 0.24, 0.35), (0.342, 0.48, 1.302)),
    ('Room_BHUT', 'Dressing_B1_BHUT_Guest_IndigoFutonFolded_07', (-2.2, 0.266, -2.35), (0.87, 0.533, 0.63)),
    ('Room_BHUT', 'Dressing_B1_BHUT_MatRollStand_08', (-2.62, 0.962, 2.62), (0.491, 1.924, 0.491)),
    ('Room_BHUT', 'Dressing_B1_BHUT_MatRollStand_09', (2.62, 0.962, 2.62), (0.491, 1.924, 0.491)),
    ('Room_BHUT', 'Dressing_B1_BHUT_ShelfCrocks_10', (0.0, 0.382, -2.79), (1.302, 0.765, 0.362)),
    # C6-B2 attic / upper / guest rooms (briefs/c6_b2_collision.json; raised pieces on ATTIC ShelfW / UPPER HighShelf carry the deck height in y).
    ('Room_LOFT', 'Dressing_B2_LOFT_Ikou_04', (3.551, 0.893, 3.78), (1.8, 1.787, 0.427)),
    ('Room_LOFT', 'Dressing_B2_LOFT_IndigoFutonFolded_05', (1.95, 0.266, 3.66), (0.87, 0.533, 0.63)),
    ('Room_LOFT', 'Dressing_B2_LOFT_Tsuzura_06', (0.75, 0.402, 3.76), (0.624, 0.817, 0.444)),
    ('Room_LOFT', 'Dressing_B2_LOFT_UmbrellaStand_07', (4.632, 0.646, 2.539), (0.461, 1.291, 0.419)),
    ('Room_LOFT', 'Dressing_B2_LOFT_BeddingBundle_08', (1.607, 0.329, 2.743), (1.126, 0.663, 0.862)),
    ('Room_LOFT', 'Dressing_B2_LOFT_AtticShelf_09', (4.786, 0.997, 0.549), (0.423, 1.993, 1.402)),
    ('Room_LOFT', 'Dressing_B2_LOFT_AtticShelf_10', (2.399, 0.997, -5.786), (1.402, 1.993, 0.423)),
    ('Room_LOFT', 'Dressing_B2_LOFT_BeddingBundle_11', (4.192, 0.329, -5.675), (0.999, 0.663, 0.625)),
    ('Room_LOFT', 'Dressing_B2_LOFT_MatRollStand_12', (-4.62, 0.962, -5.62), (0.491, 1.924, 0.491)),
    ('Room_EAVES', 'Dressing_B2_EAVES_SnowTools_04', (1.493, 0.927, 2.864), (1.458, 1.854, 0.276)),
    ('Room_EAVES', 'Dressing_B2_EAVES_BootsBench_05', (-1.05, 0.24, 2.79), (1.302, 0.48, 0.342)),
    ('Room_ATTIC', 'Dressing_B2_ATTIC_AtticShelf_02', (3.399, 0.997, -4.786), (1.402, 1.993, 0.423)),
    ('Room_ATTIC', 'Dressing_B2_ATTIC_Ikou_03', (4.785, 0.893, -1.601), (0.427, 1.787, 1.8)),
    ('Room_ATTIC', 'Dressing_B2_ATTIC_IndigoFutonFolded_04', (4.45, 0.266, 0.3), (0.63, 0.533, 0.87)),
    ('Room_ATTIC', 'Dressing_B2_ATTIC_Tsuzura_05', (4.55, 0.402, -3.65), (0.444, 0.817, 0.624)),
    ('Room_ATTIC', 'Dressing_B2_ATTIC_UmbrellaStand_06', (2.782, 0.646, 0.539), (0.461, 1.291, 0.419)),
    ('Room_ATTIC', 'Dressing_B2_ATTIC_BeddingBundle_09', (-4.292, 2.929, 4.595), (0.998, 0.663, 0.625)),
    ('Room_ATTIC', 'Dressing_B2_ATTIC_Tsuzura_10', (-3.15, 3.002, 4.7), (0.624, 0.817, 0.444)),
    ('Room_UPPER', 'Dressing_B2_UPPER_AtticShelf_03', (2.349, 0.997, -3.786), (1.402, 1.993, 0.423)),
    ('Room_UPPER', 'Dressing_B2_UPPER_IndigoFutonFolded_04', (3.62, 0.266, -2.3), (0.63, 0.533, 0.87)),
    ('Room_UPPER', 'Dressing_B2_UPPER_Tsuzura_05', (0.85, 0.402, -3.62), (0.624, 0.817, 0.444)),
    ('Room_UPPER', 'Dressing_B2_UPPER_Ikou_06', (-2.849, 0.893, 3.785), (1.8, 1.787, 0.427)),
    ('Room_UPPER', 'Dressing_B2_UPPER_BeddingBundle_07', (-3.615, 0.329, 2.608), (0.625, 0.663, 0.998)),
    ('Room_UPPER', 'Dressing_B2_UPPER_UmbrellaStand_08', (-1.808, 0.646, 3.609), (0.461, 1.291, 0.419)),
    ('Room_UPPER', 'Dressing_B2_UPPER_IndigoFutonFolded_09', (3.35, 2.266, 3.5), (0.87, 0.533, 0.63)),
    ('Room_UPPER', 'Dressing_B2_UPPER_MatRollStand_13', (-3.65, 0.962, -3.65), (0.491, 1.924, 0.491)),
    ('Room_NOOK', 'Dressing_B2_NOOK_AtticShelf_03', (-1.549, 0.997, 2.786), (1.402, 1.993, 0.423)),
    ('Room_NOOK', 'Dressing_B2_NOOK_BeddingBundle_04', (0.558, 0.329, 2.675), (0.998, 0.663, 0.625)),
    ('Room_NOOK', 'Dressing_B2_NOOK_UmbrellaStand_05', (2.082, 0.646, 2.689), (0.461, 1.291, 0.419)),
    ('Room_NOOK', 'Dressing_B2_NOOK_IkouChild_06', (0.999, 0.643, -2.79), (1.39, 1.287, 0.427)),
    ('Room_NOOK', 'Dressing_B2_NOOK_LowGameTable_07', (0.85, 0.201, -2.0), (0.86, 0.402, 0.58)),
    ('Room_GUESTD', 'Dressing_B2_GUESTD_TokoCorner_01', (2.991, 1.188, 3.687), (1.93, 2.376, 0.628)),
    ('Room_GUESTD', 'Dressing_B2_GUESTD_Ikou_03', (-3.785, 0.893, 2.851), (0.427, 1.787, 1.8)),
    ('Room_GUESTD', 'Dressing_B2_GUESTD_IndigoFutonFolded_04', (-3.42, 0.266, -3.6), (0.87, 0.533, 0.63)),
    ('Room_GUESTD', 'Dressing_B2_GUESTD_SouthwestLuggage_05', (-2.2, 0.234, -3.56), (1.216, 0.468, 0.745)),
    ('Room_GUESTD', 'Dressing_B2_GUESTD_LowGameTable_06', (-3.4, 0.201, -2.15), (0.58, 0.402, 0.86)),
    ('Room_GUESTE', 'Dressing_B2_GUESTE_Ikou_01', (-3.001, 0.893, -3.785), (1.8, 1.787, 0.427)),
    ('Room_GUESTE', 'Dressing_B2_GUESTE_SouthwestLuggage_02', (-1.2, 0.234, -3.6), (1.216, 0.468, 0.745)),
    ('Room_GUESTE', 'Dressing_B2_GUESTE_IndigoFutonFolded_03', (-3.65, 0.266, -2.4), (0.63, 0.533, 0.87)),
    ('Room_HIDE', 'Dressing_B2_HIDE_LowDesk_01', (-2.78, 0.168, -1.601), (0.427, 0.335, 0.937)),
    ('Room_HIDE', 'Dressing_B2_HIDE_IndigoFutonFolded_04', (-2.3, 0.266, -2.62), (0.87, 0.533, 0.63)),
    ('Room_HIDE', 'Dressing_B2_HIDE_Tsuzura_06', (-0.85, 0.402, -2.72), (0.624, 0.817, 0.444)),
    # C6-04 / C6-04b SHED / NOMON / POND (briefs/c6_04_collision.json; POND garden + rail on the deck corners carry the deck height in y; CLOSET has no player door).
    ('Room_SHED', 'Dressing_C604_SHED_ShedRack', (0.12, 0.957, -2.767), (2.141, 1.914, 0.511)),
    ('Room_SHED', 'Dressing_C604_SHED_Hamper', (-1.756, 0.246, -2.395), (0.855, 0.491, 0.463)),
    ('Room_SHED', 'Dressing_C604_SHED_EastLongBins', (2.455, 0.496, -1.417), (0.687, 0.993, 1.404)),
    ('Room_SHED', 'Dressing_C604_SHED_WestGrainSacks', (-2.474, 0.447, -0.24), (0.777, 0.893, 1.107)),
    ('Room_SHED', 'Dressing_C604_SHED_SouthReedBales', (1.861, 0.363, -2.405), (1.451, 0.74, 0.502)),
    ('Room_NOMON', 'Dressing_C604_NOMON_QuietBench', (2.615, 0.191, -0.62), (0.477, 0.382, 1.447)),
    ('Room_POND', 'Dressing_C604_POND_NorthGarden', (-5.775, 1.784, 6.306), (1.726, 1.767, 0.702)),
    ('Room_POND', 'Dressing_C604_POND_NorthRail', (-5.821, 1.402, 6.81), (2.016, 1.004, 0.279)),
    ('Room_POND', 'Dressing_C604_POND_SouthGarden', (5.975, 1.784, -6.316), (1.726, 1.767, 0.702)),
    ('Room_POND', 'Dressing_C604_POND_SouthRail', (6.12, 1.402, -6.8), (2.016, 1.004, 0.279)),
    # C6-E1 exterior stone lanterns (briefs/c6_e1_collision.json).
    ('Room_COURT', 'Dressing_E1_CourtNorth', (-7.1, 0.54, 7.6), (0.75, 1.08, 0.7)),
    ('Room_COURT', 'Dressing_E1_CourtNortheast', (5.8, 0.54, 5.75), (0.75, 1.08, 0.7)),
    ('Room_COURT', 'Dressing_E1_CourtSoutheast', (7.9, 0.54, -8.8), (0.75, 1.08, 0.7)),
    ('Room_YARD', 'Dressing_E1_YardSoutheast', (8.1, 0.54, -7.8), (0.75, 1.08, 0.7)),
    # C6-E3 (dot, briefs/c6_e3_collision.json): SIDE lantern gallery stand, BYARD firewood rack.
    ('Room_SIDE', 'Dressing_E3_SideLanternGalleryStand', (-2.16, 1.29, 5.52), (4.92, 2.38, 0.31)),
    ('Room_BYARD', 'Dressing_E3_ByardFirewoodRack', (-0.53, 1.24, 5.3), (4.63, 2.28, 0.81)),
]


def dress_blocks(rooms_):
    # Clamp each box to the interior with 1 mm to spare (the proposals round to 1 mm; a bottom at y -0.0005 failed the C# float32 inside check).
    for room_id, block_id, c, size in DRESSING_BLOCKS:
        room = find_room(rooms_, room_id)
        half = {'x': room['size']['x'] / 2, 'z': room['size']['z'] / 2}
        lo, hi = [], []
        for k, ax in enumerate('xyz'):
            a, b = c[k] - size[k] / 2, c[k] + size[k] / 2
            if ax == 'y':
                a, b = max(a, 0.001), min(b, room["size"]["y"] - 0.001)
            else:
                a, b = max(a, -half[ax] + 0.001), min(b, half[ax] - 0.001)
            lo.append(a)
            hi.append(b)
        room.setdefault('fixtures', []).append(
            {'id': block_id, 'type': 'Block', 'center': V(*[round((a + b) / 2, 4) for a, b in zip(lo, hi)]),
             'size': V(*[round(b - a, 4) for a, b in zip(lo, hi)])})


MAIN_ROOMS = ['Room_GATE', 'Room_YARD', 'Room_HALL', 'Room_LANE', 'Room_POND', 'Room_UP', 'Room_LEDGE', 'Room_COURT',
              'Room_FLIP', 'Room_BATHG', 'Room_BATH', 'Room_SVC', 'Room_DESCENT']
SIDE_ZONES = {
    'A1S': ['Room_SIDE', 'Room_SHED'],
    'A2S7': list(a2.SHOJI_ROOMS),
    'A2S4': list(a2.SNOW_ROOMS),
    'A3S1': ['Room_STOREF', 'Room_STORE', 'Room_STOREIN', 'Room_STOREK'],
    'A3S6': ['Room_BFRONT', 'Room_BYARD', 'Room_BVEST', 'Room_BHUT'],
}

# ---------------------------------------------------------------------------------------------------------------------
# Connections. FIXED = links that are the same in every act where they exist; each act lists which it uses.
# ---------------------------------------------------------------------------------------------------------------------
ACT1_LINKS = [  # act 1 §2.1
    ('GATE_01', 'YARD_S'), ('YARD_TFF', 'HALL_01'), ('YARD_TFB', 'LANE_01'), ('YARD_N', 'POND_S'),
    ('POND_UP', 'UP_01'),
]
ACT2_LINKS = [  # act 2 §0.2 (fixed links new at night)
    ('UP_02', 'COURT_S'), ('LANE_02', 'FLIP_01'), ('FLIP_02', 'COURT_FL'), ('FLIP_H', 'COURT_SB'),
    ('POND_E', 'BATHG_02'), ('BATHG_X', 'BATH_01'),
    ('COURT_STAFF', 'BATHG_STAFF'),  # playtest 2026-12-07: staff door, lit by Plate_BATHG; night only
]
ACT3_LINKS = [  # act 3 §0.2 (dawn); POND_E <-> BATHG_02 is cut (deep water behind it)
    ('BATH_02', 'SVC_01'), ('SVC_02', 'POND_W'), ('LEDGE_02', 'DESCENT_01'),
]
SIDE_LINKS = {
    'dusk': [('YARD_SW', 'SIDE_01'), ('SIDE_02', 'SHED_01')],
    'night': [('UP_03', 'GUESTC_02')] + a2.SNOW_LINKS + a2.SHOJI_LINKS,
    'dawn': [('BATH_03', 'STOREF_03'), ('STOREF_02', 'STORE_04'), ('STORE_02', 'STOREIN_01'), ('STOREIN_04', 'STOREK_02'),
             ('SVC_03', 'BFRONT_01'), ('BFRONT_02', 'BYARD_01'), ('BYARD_02', 'BVEST_01'), ('BVEST_02', 'BHUT_01')],
}
# Side-quest entrances outside their act are snowed in (the side quest belongs to one act: contract §3.1 `act`).
SIDE_ENTRANCES = {'dusk': ['YARD_SW'], 'night': ['UP_03', 'UP_04'], 'dawn': ['BATH_03', 'SVC_03']}


def links(pairs):
    return [{'a': f'Socket_{a}', 'b': f'Socket_{b}'} for a, b in pairs]


def act_links(act):
    if act == 'dusk':
        return links(ACT1_LINKS + SIDE_LINKS['dusk'])
    if act == 'night':
        return links(ACT1_LINKS + ACT2_LINKS + SIDE_LINKS['night'])
    pairs = ACT1_LINKS + [p for p in ACT2_LINKS if p not in (('POND_E', 'BATHG_02'), ('COURT_STAFF', 'BATHG_STAFF'))] \
        + ACT3_LINKS + SIDE_LINKS['dawn']
    return links(pairs)


def sealed_entrances(act):
    return [{'id': f'Socket_{s}', 'enabled': False}
            for a, ss in SIDE_ENTRANCES.items() if a != act for s in ss]


def act_tables():
    act1_red = ['YARD_W', 'YARD_E', 'HALL_02']
    act2_red = ['COURT_TFF', 'COURT_W', 'COURT_N', 'BATHG_01']
    night = {
        'id': 'night', 'nameKey': 'c6.act.night', 'startVia': 'Socket_UP_01',
        'connections': act_links('night'),
        'sockets': ([{'id': f'Socket_{s}', 'enabled': False} for s in act1_red]
                    + [{'id': f'Socket_{s}', 'enabled': True} for s in act2_red]
                    + [{'id': 'Socket_POND_UP', 'powered': True}, {'id': 'Socket_UP_01', 'powered': True}]
                    + sealed_entrances('night')),
        'bodies': [{'id': 'Box_1', 'roomId': 'Room_LANE', 'position': V(4.0, TRAY_TOP, 0), 'yaw': 0}],
        'valves': [{'id': 'Valve_POND', 'full': 'Pool_B', 'locked': True}],
        'inlets': [{'id': 'Inlet_A', 'open': False}],   # the eaves are frozen at night
        'frozen': ['Pool_B'],
    }
    dawn = {
        'id': 'dawn', 'nameKey': 'c6.act.dawn', 'startVia': 'Socket_BATH_01',
        'connections': act_links('dawn'),
        'sockets': ([{'id': f'Socket_{s}', 'enabled': False} for s in act1_red + ['COURT_TFF', 'COURT_W', 'COURT_N']]
                    + [{'id': f'Socket_{s}', 'enabled': True} for s in ('BATHG_01', 'POND_H', 'POND_R')]
                    + [{'id': 'Socket_LEDGE_01', 'enabled': True, 'discovered': False}]
                    + [{'id': f'Socket_{s}', 'powered': True} for s in ('POND_UP', 'UP_01', 'BATHG_X', 'BATH_01')]
                    + sealed_entrances('dawn')),
        'bodies': [{'id': 'Box_1', 'roomId': 'Room_BATHG', 'position': V(2.0, TRAY_TOP, -2.0), 'yaw': 0}],
        'valves': [{'id': 'Valve_POND', 'full': 'Pool_B', 'locked': False}],
        'inlets': [{'id': 'Inlet_A', 'open': True}],    # the eaves thaw: melt water ripples A
    }
    return [{'id': 'dusk', 'nameKey': 'c6.act.dusk'}, night, dawn]


# ---------------------------------------------------------------------------------------------------------------------
# Zones and checkpoints (act 1 §5.1, act 2 §5.1, act 3 §5.1)
# ---------------------------------------------------------------------------------------------------------------------
def cp(cid, room, act, x, y, z, yaw, size=(2, 2, 2)):
    return {'id': cid, 'roomId': room, 'act': act, 'center': V(x, y, z), 'size': V(*size), 'spawn': V(x, y, z),
            'yaw': yaw}


def zones():
    main_cps = [
        cp('cp_a1', 'Room_GATE', 'dusk', 0, 0, -3, 0),              # the stone steps, facing the gate front
        cp('cp_a1b', 'Room_POND', 'dusk', -2.0, 0.9, -5.5, 0),       # south deck by the valve
        cp('cp_a2', 'Room_UP', 'night', 0, 0, -1.5, 0),             # just inside UP_01 (startVia room)
        cp('cp_a2b', 'Room_COURT', 'night', 4, 0, -8.0, 0),          # courtyard S half, inside COURT_S
        cp('cp_a3', 'Room_BATH', 'dawn', -4.5, 0, 0, 90),            # just inside BATH_01 (startVia room)
        cp('cp_a3b', 'Room_POND', 'dawn', -2.0, 0.9, -5.5, 0),       # south deck (act 3 §5.1)
    ]
    side_cps = {
        'A1S': [cp('cp_a1s', 'Room_SIDE', 'dusk', -5.5, 0, 0, 90)],
        'A2S7': [cp('cp_a2s7', 'Room_GUESTC', 'night', -2.5, 0, 0, 90)],
        'A2S4': [cp('cp_a2s4', 'Room_LOFT', 'night', -3.5, 0, 0, 90),
                 cp('cp_a2s4b', 'Room_ATTIC', 'night', -3.0, 0, -3.5, 0)],   # just inside ATTIC_01 (puzzles 2-3)
        'A3S1': [cp('cp_a3s1', 'Room_STOREF', 'dawn', 0, 0, -1.5, 0)],
        'A3S6': [cp('cp_a3s6', 'Room_BFRONT', 'dawn', 5.0, 0, -3.0, 270)],   # just inside the entrance BFRONT_01
    }
    z = [{'id': 'MAIN', 'rooms': MAIN_ROOMS, 'checkpoints': main_cps}]
    z += [{'id': zid, 'rooms': rs, 'checkpoints': side_cps[zid]} for zid, rs in SIDE_ZONES.items()]
    return z


# ---------------------------------------------------------------------------------------------------------------------
# Side quests (concept v0.2 §3.4; act docs §5.3 / §5.4). Eggs at the puzzle's end room; displays on the ledge.
# ---------------------------------------------------------------------------------------------------------------------
# The ledge plinth's display spots (Tools/Blender/ch6/FinishDetails/UnityHandoff.json, ledgePositionUnityLocal).
PLINTH_Y, PLINTH_Z = 0.378, -1.91


def egg(room, x, y, z):
    return {'roomId': room, 'center': V(x, y, z), 'size': V(1.2, 2, 1.2)}


def side_quests():
    return [
        {'id': 'c6.side.footprints.a', 'nameKey': 'c6.side.footprints.a', 'act': 'dusk', 'zone': 'A1S',
         'egg': egg('Room_SHED', 0, 0, -1.5), 'display': {'roomId': 'Room_LEDGE', 'center': V(-2.486, PLINTH_Y, PLINTH_Z)}},
        {'id': 'c6.side.shoji', 'nameKey': 'c6.side.shoji', 'act': 'night', 'zone': 'A2S7',
         'egg': egg('Room_NOMON', 1.5, 0, 0), 'display': {'roomId': 'Room_LEDGE', 'center': V(-2.248, PLINTH_Y, PLINTH_Z)}},
        {'id': 'c6.side.snow', 'nameKey': 'c6.side.snow', 'act': 'night', 'zone': 'A2S4',
         # puzzles 2-3 (lead 定（用户授权）): the egg moved off LOFT's ledge into the nook
         'egg': egg('Room_NOOK', -1.5, 0, -1.5), 'display': {'roomId': 'Room_LEDGE', 'center': V(-2.01, PLINTH_Y, PLINTH_Z)}},
        {'id': 'c6.side.steam', 'nameKey': 'c6.side.steam', 'act': 'dawn', 'zone': 'A3S1',
         'egg': egg('Room_STOREK', 1.6, 0, -2.0), 'display': {'roomId': 'Room_LEDGE', 'center': V(-1.772, PLINTH_Y, PLINTH_Z)}},
        {'id': 'c6.side.footprints.b', 'nameKey': 'c6.side.footprints.b', 'act': 'dawn', 'zone': 'A3S6',
         'egg': egg('Room_BHUT', 0, 0, 0), 'display': {'roomId': 'Room_LEDGE', 'center': V(-1.534, PLINTH_Y, PLINTH_Z)}},
    ]


def level():
    main, side = rooms()
    objects = [{'id': 'Box_1', 'type': 'Box', 'roomId': 'Room_HALL', 'position': V(-3.0, 0, -2.0), 'size': 1.0}]
    objects += clone(a2.SHOJI_OBJECTS)              # 无门之间's closet box, the box to send, the old box in HIDE (A2S7)
    objects += clone(a3.steam_level()['objects'])   # 汤之仓库's two boxes on their ice seats (zone A3S1)
    return {
        'levelId': LEVEL_ID,
        'playerSpawn': {'position': V(0, 0, -43), 'yawDegrees': 0},   # Room_GATE landing, facing the gate front
        'abilities': {'scan': True, 'rotate': True, 'connect': True},
        'objectTraversal': True,
        'culling': True,  # big level (ch4 §4); also keeps each exterior room's vista (room-local art far beyond its walls) out of the others
        'slideSpeed': 3.0,
        'footprintSpeed': 3.0,
        'meltSeconds': 4.0,
        'remoteGlimpse': True,  # review v1 §2-2: show a box delivered out of sight (act 1 lane plate, act 2 bath gate)
        'hints': [{'on': 'LevelStart', 'show': 'Move'}, {'on': 'RedDoorSpotted', 'show': 'Connect'},
                  {'on': 'DoorSpotted', 'show': 'Scan'}, {'on': 'EnterRotatableRoom', 'show': 'Rotate'}],
        'rooms': main + side,
        'objects': objects,
        'connections': act_links('dusk'),
        'zones': zones(),
        'acts': act_tables(),
        'sideQuests': side_quests(),
        # Issue #73 (user, 2026-12-06): wrong route E2 parks Box_1 against TF_YARD's front (x ~0.53) with its west edge
        # inside the door frame, held between the posts at z 0.9 / 3.1; no push frees it (LevelC6YardE2PlayTests).
        # A box at rest in this box is lost -> the stuck hint ("reset this area"). Main line: the box only slides
        # through here (back face -> LANE), never rests.
        'boxTraps': [{'id': 'E2_TF_YARD_FRONT', 'roomId': 'Room_YARD',
                      'center': V(0.6, 0, a1.YARD_ZC), 'size': V(0.6, 1.2, 2.0)}],
        'goal': {'roomId': 'Room_DESCENT', 'center': V(0, 0, -7.5), 'size': V(4, 2, 3), 'outro': 'walk'},
    }


def render():
    return json.dumps(level(), indent=2, ensure_ascii=False) + '\n'


def main(argv):
    text = render()
    if '--check' in argv:
        same = LEVEL_PATH.exists() and LEVEL_PATH.read_text() == text
        print('up to date' if same else f'{LEVEL_PATH.name} differs from the generator')
        return 0 if same else 1
    LEVEL_PATH.write_text(text)
    print(f'wrote {LEVEL_PATH.relative_to(ROOT)}')
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
