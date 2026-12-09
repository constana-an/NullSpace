#!/usr/bin/env python3
"""Generates Assets/_Project/Data/Levels/Level_C7_Opera.json, chapter 7 (歌剧院) P2b greybox, built act by act.

Design: Documentation/GDD/c7/Level_C7_Concept_v0.2.md (§4.0 P2b puzzle table is authoritative, §3 map, §4.4 path states,
§4.5 item flow, §4.6 acts / zones). Systems: Architecture/Ch7_Carry_Contract.md, Ch7_Stage_Machinery_Contract.md,
Ch6_Phase2_Systems_Contract.md (acts, zones, checkpoints). The generator owns the JSON: change the level here and re-run,
never edit the JSON by hand. Deviations from the design are written next to the code that makes them ("DEVIATION").

Map frame. Rooms follow the footprint of Tools/Blender/ch7/OperaReference/C7_OperaReference.blend (read only; another
line owns it): Unity x = Blender x (east +), Unity z = Blender y (toward the stage +), Unity y = Blender z (up). Interior
extents are taken from the 99_Collision meshes (inner wall faces) and rounded to 0.05 m; neighbouring rooms keep the
engine's 0.5 m between interiors (two 0.25 m walls). The art builder (C7OperaReferenceBuilder) may mirror x on import
(`lateralSign`); this file uses the .blend's own sign (cloakroom on the west, x < 0).

Acts (built so far):
  act 0 序曲 overture: P1 进池座 (tag 07 -> locker 07 -> ticket -> foyer ticket gate -> stalls door) and
                       P2 上包厢层 (mezzanine red door CONNECT -> box-level corridor LCORR1). Temporary goal in LCORR1.
Later acts are added as functions (act_tables() returns the list; each act appends its rooms in rooms()).

Usage (repo root):
  /opt/miniconda3/bin/python3 Tools/LevelSolver/gen_c7_opera.py          # write the JSON
  /opt/miniconda3/bin/python3 Tools/LevelSolver/gen_c7_opera.py --check  # exit 1 if the JSON differs
"""
import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent

LEVEL_ID = 'Level_C7_Opera'
LEVEL_PATH = ROOT / f'Assets/_Project/Data/Levels/{LEVEL_ID}.json'

MEZZ_Y = 3.2        # mezzanine / box-level floor (COL_99_02_MezzPlatforms, COL_99_04_DressCircle top 3.20)
STEP_RISE = 0.2     # foyer stair: 16 risers of 0.2 m (PlayerTuning.stepHeight 0.3)


def r4(x):
    return round(float(x), 4)


def V(x, y, z):
    return {'x': r4(x), 'y': r4(y), 'z': r4(z)}


def room(rid, x0, x1, z0, z1, y, h, name=None, **extra):
    """A room from its interior extents (world x0..x1, z0..z1), floor y and height."""
    r = {'roomId': rid}
    if name:
        r['nameKey'] = name
    r.update({'position': V((x0 + x1) / 2, y, (z0 + z1) / 2), 'size': V(x1 - x0, h, z1 - z0), 'ceiling': True})
    r.update(extra)
    r.setdefault('doors', [])
    return r


def door(sid, wall, offset, kind='Fixed', **extra):
    d = {'socketId': sid, 'wall': wall, 'offset': r4(offset), 'kind': kind}
    d.update(extra)
    return d


def block(fid, x0, x1, y0, y1, z0, z1):
    """A Block fixture from room-local extents."""
    return {'id': fid, 'type': 'Block', 'center': V((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2),
            'size': V(x1 - x0, y1 - y0, z1 - z0)}


def local_x(r, wx):
    return wx - r['position']['x']


def local_z(r, wz):
    return wz - r['position']['z']


# ---------------------------------------------------------------------------------------------------------------------
# Act 0 · 序曲 overture
# ---------------------------------------------------------------------------------------------------------------------
# FOYER (01_GrandFoyer): inner walls x ±10.25, front 0.23, clock wall 13.78, ceiling 9.92.
# DEVIATION: the foyer room stops at z 10.35, where the mezzanine platform starts (the .blend's mezzanine is a balcony
# inside the foyer volume, y 10.6–14.1; an engine room cannot hold a second floor). Under the mezzanine (z 10.6–14.1,
# y 0–3.2) is no room: the stalls door sits in the foyer's north wall and joins the stalls 4 m further on (a seamless
# Fixed link). Interior x ±10.35 so the walls end at ±10.6 like the .blend's.
FOYER_X, FOYER_Z0, FOYER_Z1, FOYER_H = 10.35, 0.25, 10.35, 9.9
STAIR_X = 6.5        # the two flights' centre lines (COL_99_01_GrandStair±1: x 4.21–8.84)
STAIR_W = 3.0
STAIR_Z0 = 4.25      # foot of the flights (GrandStair y 4.19)
STAIR_LANDING = 1.3  # top landing depth in front of the stair-top doors

# MEZZ (02_FoyerMezzanine, platforms y 10.6–14.13 at 3.2). It runs on past the foyer's side walls to the box-level
# corridors (x ±14.1) because the box level is reached from its two ends.
MEZZ_X, MEZZ_Z0, MEZZ_Z1, MEZZ_H = 14.1, 10.85, 13.85, 4.2
ROPE_X = 12.6        # the two rope-sealed passages to the box level (concept §4.4: overture = sealed)
GALLERY_X, GALLERY_W = 3.3, 2.8   # the glazed bays between foyer and mezzanine (one each side of the stalls door)
MEZZ_RED_X = -9.5    # P2's red door: north wall, clear of the stalls (x ±7.75) and of LCORR1 (x <= -10.85) behind it

# WCORR / CLOAK (08_PublicAmenities): west lobby x -20.74..-10.60, corridor y 1.29..4.85 (room fronts 4.85–5.07),
# cloakroom x -16.14..-10.60 behind the fronts (services divider at -16.2), north wall 10.5. Door line z 3.48 and the
# cloakroom door x -13.18 are the .blend's walk-check points (C7OperaReferenceBuilder "foyer to cloakroom counter").
WCORR = (-20.5, -10.85, 1.3, 4.85, 3.85)
CLOAK = (-15.95, -10.85, 5.35, 10.35, 3.7)
LOBBY_DOOR_Z = 3.48
CLOAK_DOOR_X = -13.18

# STALLS (03_Stalls: x ±12.47, y 14.08–42.12, roof 11.46).
# DEVIATION: the stalls room is 15 m wide (x ±7.5), not 25 m: the box level (boxes + corridor, act 1) needs its own
# rooms on both sides (the .blend's boxes and dress circle are balconies inside the auditorium volume). It ends at
# z 40.4, short of the pit / apron (act 1). Height 11.4 as in the .blend.
STALLS = (-7.5, 7.5, 14.4, 40.4, 11.4)
# LCORR1: the west box-level corridor (04_PrivateBoxes; the .blend's corridor behind the boxes is x -12.5..-10.6, 1.9 m).
# DEVIATION: 3 m wide at x -14.1..-11.1 (the slice's corridor width, concept §3 "包厢放宽"), 1.6 m outside the house
# shell; the strip x -10.85..-7.75 between it and the stalls is left for the boxes / dress circle of act 1.
LCORR1 = (-14.1, -11.1, 14.4, 26.4, 3.5)
SPY_Z = 16.9         # the stalls' high west window and LCORR1's east window line up here; LCORR1's red door faces them


def foyer():
    r = room('Room_FOYER', -FOYER_X, FOYER_X, FOYER_Z0, FOYER_Z1, 0.0, FOYER_H, name='c7.room.foyer')
    zc = r['position']['z']
    r['doors'] = [
        # the main entrance (street side). Stage kind already: in act 2 / the finale the prompt book links the painted
        # door to it (slice Socket_FOY_Main). Unlinked = sealed.
        door('Socket_FOY_Main', 'South', 0, 'Stage'),
        door('Socket_FOY_W', 'West', LOBBY_DOOR_Z - zc),
        door('Socket_FOY_E', 'East', LOBBY_DOOR_Z - zc),           # east annex (ECORR), not built yet: sealed
        door('Socket_FOY_N', 'North', 0, powered=False),            # the stalls door: P1's ticket gate powers it
        door('Socket_FOY_SW', 'North', -STAIR_X, elevation=MEZZ_Y),  # stair tops into the mezzanine
        door('Socket_FOY_SE', 'North', STAIR_X, elevation=MEZZ_Y),
    ]
    # the mezzanine above, seen through two glazed bays either side of the stalls door (a window may not share its span
    # along the wall with a door, even far above it)
    r['windows'] = [{'wall': 'North', 'offset': s * GALLERY_X, 'elevation': 4.2, 'width': GALLERY_W, 'height': 2.2} for s in (-1, 1)]
    fx = []
    hz = (FOYER_Z1 - FOYER_Z0) / 2
    z_top = hz - STAIR_LANDING        # local z where the landing starts
    z_foot = STAIR_Z0 - zc
    risers = int(round(MEZZ_Y / STEP_RISE))     # 16; the last riser is the landing
    tread = (z_top - z_foot) / (risers - 1)
    for side, sx in (('W', -STAIR_X), ('E', STAIR_X)):
        x0, x1 = sx - STAIR_W / 2, sx + STAIR_W / 2
        for k in range(1, risers):
            fx.append(block(f'Stair{side}_{k:02d}', x0, x1, 0, STEP_RISE * k, z_foot + tread * (k - 1), z_foot + tread * k))
        # 1 mm under the sill: float32 top == sill counts as overlapping the stair-top door's trigger zone (ch6 note)
        fx.append(block(f'Stair{side}_Landing', x0, x1, 0, MEZZ_Y - 0.001, z_top, hz - 0.001))
    # the ticket gate: a waist-high stand in front of the stalls door, between the flights
    gate_z = 7.6 - zc
    fx.append(block('TicketGate', -0.45, 0.45, 0, 0.95, gate_z - 0.3, gate_z + 0.3))
    r['fixtures'] = fx
    r['itemSlots'] = [
        {'id': 'Gate_Foyer', 'position': V(0, 0.95, gate_z), 'yaw': 180, 'accepts': {'kind': 'ticket'},
         'powers': ['Socket_FOY_N'], 'lock': True, 'nameKey': 'c7.slot.ticketGate', 'size': V(0.5, 0.3, 0.4)},
    ]
    return r


def mezz():
    r = room('Room_MEZZ', -MEZZ_X, MEZZ_X, MEZZ_Z0, MEZZ_Z1, MEZZ_Y, MEZZ_H, name='c7.room.mezzanine')
    r['doors'] = [
        door('Socket_MEZZ_SW', 'South', -STAIR_X),
        door('Socket_MEZZ_SE', 'South', STAIR_X),
        # concept §4.4: foyer double stair -> box level is sealed in the overture (rope + enabled:false); act 1 opens it.
        # DEVIATION: no rope fixture yet: fixtures cannot be switched per act, and a rope Block would still stand in
        # act 1. The rope is left to the art pass (or a per-act decoration later).
        door('Socket_MEZZ_NW', 'North', -ROPE_X, enabled=False),
        door('Socket_MEZZ_NE', 'North', ROPE_X, enabled=False),     # east box-level corridor (LCORR2), not built yet
        door('Socket_MEZZ_R', 'North', MEZZ_RED_X, 'Reconfigurable'),
    ]
    r['windows'] = [{'wall': 'South', 'offset': s * GALLERY_X, 'elevation': 1.0, 'width': GALLERY_W, 'height': 2.2} for s in (-1, 1)]
    return r


def wcorr():
    x0, x1, z0, z1, h = WCORR
    r = room('Room_WCORR', x0, x1, z0, z1, 0.0, h, name='c7.room.westLobby')
    r['doors'] = [
        door('Socket_WC_E', 'East', local_z(r, LOBBY_DOOR_Z)),
        door('Socket_WC_N', 'North', local_x(r, CLOAK_DOOR_X)),
        door('Socket_WC_W', 'West', local_z(r, LOBBY_DOOR_Z)),     # SIDE EXIT to the courtyard (YARD), not built: sealed
    ]
    return r


# Cloakroom (§4.0 P1, concept §4.5 / §6.3: the one "open a box, get an item" of the chapter).
# Counter across the front (COL_99_08_CloakroomCounter y 7.13–7.99), open at its east end; behind it, along the north
# wall, a ledge with twelve tag holders (Locker_01..12, each takes only its own number) under twelve lockers. Locker 07
# has a niche closed by a small door (a platform driven by Locker_07): tag 07 on its holder -> the door slides up ->
# the ticket in the niche. Numbers are signs above the lockers (info puzzle: numbers only, concept §0).
LOCKERS = 12
LOCKER_W = 0.42
LOCKER_FACE = 2.0     # local z of the lockers' front face (north wall at +2.5)
LEDGE_TOP = 0.9
NICHE = (1.3, 1.75)   # niche 07 bottom / top (local y)
TICKET_LOCKER = 7


def locker_x(i):
    return -LOCKER_W * LOCKERS / 2 + LOCKER_W * (i - 0.5)


def cloak():
    x0, x1, z0, z1, h = CLOAK
    r = room('Room_CLOAK', x0, x1, z0, z1, 0.0, h, name='c7.room.cloakroom')
    r['doors'] = [door('Socket_CLOAK_S', 'South', local_x(r, CLOAK_DOOR_X))]
    hx, hz = (x1 - x0) / 2 - 0.001, (z1 - z0) / 2 - 0.001   # 1 mm off the walls: float32 must stay inside the room
    xl, xr = locker_x(TICKET_LOCKER) - LOCKER_W / 2, locker_x(TICKET_LOCKER) + LOCKER_W / 2
    top = 2.2
    r['fixtures'] = [
        block('CloakCounter', -hx, 1.0, 0, 1.0, -0.72, 0.14),
        block('LockerLedge', -hx, hx, 0, LEDGE_TOP, 1.6, hz),
        block('Lockers_W', -hx, xl, LEDGE_TOP, top, LOCKER_FACE, hz),
        block('Lockers_E', xr, hx, LEDGE_TOP, top, LOCKER_FACE, hz),
        block('Locker07_Below', xl, xr, LEDGE_TOP, NICHE[0], LOCKER_FACE, hz),
        block('Locker07_Above', xl, xr, NICHE[1], top, LOCKER_FACE, hz),
        block('Locker07_Back', xl, xr, NICHE[0], NICHE[1], hz - 0.1, hz),
    ]
    slots = [{'id': 'Counter_C', 'position': V(-0.8, 1.0, -0.29), 'yaw': 180, 'accepts': {'kind': 'tag'},
              'nameKey': 'c7.slot.counter'}]
    for i in range(1, LOCKERS + 1):
        slots.append({'id': f'Locker_{i:02d}', 'position': V(locker_x(i), LEDGE_TOP, 1.8), 'yaw': 180,
                      'accepts': {'kind': 'tag', 'code': f'{i:02d}'}, 'nameKey': 'c7.slot.locker', 'size': V(0.3, 0.25, 0.3)})
    slots.append({'id': 'Locker07_Niche', 'position': V(locker_x(TICKET_LOCKER), NICHE[0] + 0.01, (LOCKER_FACE + hz - 0.1) / 2),
                  'yaw': 180, 'accepts': {'kind': 'ticket'}, 'nameKey': 'c7.slot.locker', 'size': V(0.3, 0.3, 0.3)})
    r['itemSlots'] = slots
    r['items'] = [
        {'id': 'Tag_07', 'kind': 'tag', 'code': '07', 'slot': 'Counter_C'},
        {'id': 'Ticket_07', 'kind': 'ticket', 'code': '07', 'slot': 'Locker07_Niche'},
    ]
    # the niche's door: in front of the lockers' face, slides up 0.5 m while tag 07 hangs on its holder
    r['platforms'] = [{'id': 'Locker07_Door', 'center': V(locker_x(TICKET_LOCKER), NICHE[0], LOCKER_FACE - 0.05),
                       'size': V(LOCKER_W, NICHE[1] - NICHE[0], 0.1), 'axis': 'Y', 'stops': [0, 0.5], 'initialStop': 0,
                       'speed': 1.0, 'drivenBy': f'Locker_{TICKET_LOCKER:02d}'}]
    return r


def cloak_signs(r):
    """Locker numbers above the lockers (world coordinates; yaw 0 faces south, into the room)."""
    px, pz = r['position']['x'], r['position']['z']
    return [{'text': f'{i:02d}', 'position': V(px + locker_x(i), 2.45, pz + LOCKER_FACE - 0.01), 'yawDegrees': 0,
             'letterHeight': 0.14} for i in range(1, LOCKERS + 1)]


def stalls():
    x0, x1, z0, z1, h = STALLS
    r = room('Room_STALLS', x0, x1, z0, z1, 0.0, h, name='c7.room.stalls')
    r['doors'] = [door('Socket_STALLS_S', 'South', 0)]
    # high on the west wall: look up through it and across into the box-level corridor (P2's target red door)
    r['windows'] = [{'wall': 'West', 'offset': local_z(r, SPY_Z), 'elevation': 2.8, 'width': 2.4, 'height': 2.8}]
    hz = (z1 - z0) / 2
    fx = []
    # seat rows either side of a 2.4 m centre aisle (greybox; 0.45 m: step-on height needs a jump, the aisle is clear)
    for k in range(10):
        zc = 20.0 + 1.6 * k - r['position']['z']
        fx.append(block(f'RowW_{k:02d}', -6.8, -1.2, 0, 0.45, zc - 0.3, zc + 0.3))
        fx.append(block(f'RowE_{k:02d}', 1.2, 6.8, 0, 0.45, zc - 0.3, zc + 0.3))
    # the stage front (overture: sealed by the rail, concept §4.4); the pit / apron come with act 1
    ax = (x1 - x0) / 2 - 0.001
    fx.append(block('ApronFront', -ax, ax, 0, 0.85, hz - 1.5, hz - 0.001))
    fx.append(block('ApronRail', -ax, ax, 0, 1.9, hz - 1.6, hz - 1.5))
    r['fixtures'] = fx
    return r


def lcorr1():
    x0, x1, z0, z1, h = LCORR1
    r = room('Room_LCORR1', x0, x1, z0, z1, MEZZ_Y, h, name='c7.room.logeCorridor')
    r['doors'] = [
        door('Socket_LC1_S', 'South', 0, enabled=False),             # to the mezzanine (rope-sealed in the overture)
        door('Socket_LC1_R', 'West', local_z(r, SPY_Z), 'Reconfigurable'),
        door('Socket_LC1_N', 'North', 0),                            # on along the box level (act 1): sealed for now
    ]
    r['windows'] = [{'wall': 'East', 'offset': local_z(r, SPY_Z), 'elevation': 0.2, 'width': 2.4, 'height': 2.4}]
    return r


def act0_rooms():
    rs = [foyer(), mezz(), wcorr(), cloak(), stalls(), lcorr1()]
    return rs


ACT0_LINKS = [('Socket_FOY_W', 'Socket_WC_E'), ('Socket_WC_N', 'Socket_CLOAK_S'), ('Socket_FOY_N', 'Socket_STALLS_S'),
              ('Socket_FOY_SW', 'Socket_MEZZ_SW'), ('Socket_FOY_SE', 'Socket_MEZZ_SE'), ('Socket_MEZZ_NW', 'Socket_LC1_S')]

SPAWN = (0.0, 1.8)   # foyer, just inside the main entrance, facing the stalls door


def act_tables():
    # act 0 is the level JSON itself (Ch6 phase 2 §1.1). Act 1 (第一幕, startVia TBD: concept §4.6 says the stalls door)
    # is added with its rooms.
    return [{'id': 'overture', 'nameKey': 'c7.act.overture'}]


def cp(cid, rooms_, rid, act, wx, wz, yaw):
    r = next(x for x in rooms_ if x['roomId'] == rid)
    lx, lz = local_x(r, wx), local_z(r, wz)
    return {'id': cid, 'roomId': rid, 'act': act, 'center': V(lx, 0, lz), 'size': V(2, 2, 2), 'spawn': V(lx, 0, lz), 'yaw': yaw}


def zones(rooms_):
    return [{'id': 'MAIN', 'rooms': [r['roomId'] for r in rooms_],
             'checkpoints': [cp('cp_overture', rooms_, 'Room_FOYER', 'overture', SPAWN[0], SPAWN[1], 0)]}]


def level():
    rooms_ = act0_rooms()
    cl = next(r for r in rooms_ if r['roomId'] == 'Room_CLOAK')
    return {
        'levelId': LEVEL_ID,
        'playerSpawn': {'position': V(SPAWN[0], 0, SPAWN[1]), 'yawDegrees': 0},
        'abilities': {'scan': True, 'rotate': True, 'connect': True},
        'hideFixedDoorLinks': True,
        'hints': [{'on': 'LevelStart', 'show': 'Move'}, {'on': 'RedDoorSpotted', 'show': 'Connect'},
                  {'on': 'DoorSpotted', 'show': 'Scan'}],
        'rooms': rooms_,
        'objects': [],
        'connections': [{'a': a, 'b': b} for a, b in ACT0_LINKS],
        'zones': zones(rooms_),
        'acts': act_tables(),
        # TEMPORARY (act 0 only): the act ends on the box level; act 1 replaces this with its own goal / startVia.
        'goal': {'roomId': 'Room_LCORR1', 'center': V(0, 0, 3.0), 'size': V(2, 2, 2)},
        'signs': cloak_signs(cl),
        'interactables': [],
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
