#!/usr/bin/env python3
"""Generates Assets/_Project/Data/Levels/Level_C5_Monument.json, the chapter-5 skeleton (stage 3 part 1).
Design: Documentation/GDD/c5/Level_C5_Monument_v0.2_Master.md (concept: c5/Level_C5_Concept_v0.1.md).
Deterministic: same output bytes on every run.

This file owns the **interface**: room boxes, cross-zone doors and connections, sun, zones, checkpoints, spawn, goal,
and the ×2 envelopes of scalable rooms. Zone content (mirrors, shadow surfaces, figures, scale ledges, boxes, red
doors, plates...) replaces the *stubs* written here (see `STUBS` and the master doc §8): every stub is written in its
**solved** state so the skeleton is walkable end to end (like the ch4 skeleton).

Usage (repo root, numpy interpreter):
  /opt/miniconda3/bin/python3 Tools/LevelSolver/gen_c5_monument.py          # self-check, then write the JSON
  /opt/miniconda3/bin/python3 Tools/LevelSolver/gen_c5_monument.py --check  # exit 1 if the JSON differs

Coordinates (CLAUDE.md): x = east, z = north, y = up; a room's position is its floor-top centre; wall thickness 0.25.
The hub ring / gallery level is y = 0. Rooms are separated by >= GAP metres of air (portal clearance, Issue #43);
all cross-room doors are connected Fixed doors (seamless traversal), not shared walls.
"""
import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
LEVEL_ID = 'Level_C5_Monument'
LEVEL_PATH = ROOT / f'Assets/_Project/Data/Levels/{LEVEL_ID}.json'

T = 0.25
GAP = 1.5
SUN = {'x': -0.05, 'y': -1.0, 'z': 0.18}      # same as the art sample Sandbox_Boullee_02 (noon, user 2026-11-22)
SCALE3 = ['Half', 'One', 'Double']


def V(x, y, z):
    return {'x': float(x), 'y': float(y), 'z': float(z)}


def door(sid, wall, offset=0.0, elevation=0.0, **kw):
    d = {'socketId': f'Socket_{sid}', 'wall': wall, 'offset': float(offset)}
    if elevation:
        d['elevation'] = float(elevation)
    d.update(kw)
    return d


def block(bid, cx, cy, cz, sx, sy, sz):
    return {'id': bid, 'type': 'Block', 'center': V(cx, cy, cz), 'size': V(sx, sy, sz)}


def room(rid, pos, size, doors, ceiling=True, fixtures=None, **kw):
    r = {'roomId': f'Room_{rid}', 'position': V(*pos), 'size': V(*size), 'wallThickness': T, 'ceiling': ceiling,
         'doors': doors}
    if fixtures:
        r['fixtures'] = fixtures
    r.update(kw)
    return r


# ---------------------------------------------------------------- rooms (interface: boxes + cross-zone doors)

# Level-level chapter-5 data collected from the zone functions (world coordinates, contract §2.2 / §3.2).
EXTRA = {'figures': [], 'pits': [], 'mirrors': [], 'shadowSurfaces': [], 'casters': [], 'hints': []}


def zone_s():
    """S entrance (Zone_S_v0.1.md): anamorph teaching.
    S1 yard: the first door is concealed; standing on the emblem at (-4, -6, -90) the carved lines on the north wall,
    the left pier and the low stone line up into its frame (F_S1). S3 stair: the mid landing is cut by a 5 m well
    (not jumpable); from a step lower down the stair the lines on the well walls close into a bridge (F_S2)."""
    yard = [block('S1_PierL', -1.55, 3, 11, 0.8, 6, 0.8),     # painted objects for F_S1 (rays to the frame's left edge)
            block('S1_StoneR', 0.6, 0.5, 12, 0.6, 1, 0.6)]    # catches the frame's bottom-right corner
    stair = []
    for k in range(1, 13):                       # lower flight: 12 x 0.25 m, 0.55 m treads, z -10.5 .. -3.9 (local)
        z0 = -10.5 + 0.55 * (k - 1)
        stair.append(block(f'S3_Step{k:02d}', 0, 0.125 * k, z0 + 0.275, 4, 0.25 * k, 0.55))
    stair.append(block('S3_LandingNear', 0, 1.5, -3.2, 4, 3, 1.4))   # z -3.9 .. -2.5, top 3
    stair.append(block('S3_LandingFar', 0, 1.5, 2.9, 4, 3, 0.8))     # z 2.5 .. 3.3 (the well is z -2.5 .. 2.5)
    for k in range(13, 25):                      # upper flight z 3.3 .. 9.9
        z0 = 3.3 + 0.55 * (k - 13)
        stair.append(block(f'S3_Step{k:02d}', 0, 0.125 * k, z0 + 0.275, 4, 0.25 * k, 0.55))
    stair.append(block('S3_Top', 0, 3, 10.95, 4, 6, 2.1))            # top landing z 9.9 .. 12, y 6
    EXTRA['figures'] += [
        {'id': 'F_S1', 'shape': 'Door', 'socket': 'Socket_S1_1',
         'eye': V(-4, -4.35, -90), 'lookAt': V(0, -4.9, -69.9)},
        {'id': 'F_S2', 'shape': 'Bridge', 'from': V(0, -3, -44.5), 'to': V(0, -3, -39.5), 'width': 1.6,
         'pit': 'Pit_S3', 'eye': V(0.8, -2.85, -49.4), 'lookAt': V(0, -3, -42)},
    ]
    EXTRA['pits'].append({'id': 'Pit_S3', 'roomId': 'Room_S3', 'center': V(0, -4.6, -42), 'size': V(4, 2.8, 5),
                          'returnTo': V(0, -3, -45.3)})
    return [
        room('S1', (0, -6, -84), (14, 16, 28), [door('S1_1', 'North', concealed=True)], ceiling=False, fixtures=yard),
        room('S2', (0, -6, -62), (12, 6, 12), [door('S2_1', 'South'), door('S2_2', 'North')]),
        room('S3', (0, -6, -42), (4, 9, 24), [door('S3_1', 'South'), door('S3_2', 'North', elevation=6)],
             fixtures=stair),
        room('S4', (0, 0, -23), (9, 7, 10), [door('S4_1', 'South'), door('S4_2', 'North')]),
    ]


H_TILT = 30.0
H_YAWS = [180.0, -90.0, 0.0, 90.0]               # rest (light south, no bridge), west, north, east


def zone_h():
    """H dome hall (Zone_H_v0.1.md): shadow-bridge teaching and hub. Pit floor y = -9 (world), ring level y = 0.
    One 10 m obelisk stands in the middle of the island; the mirror picks the hour: each step throws the obelisk's
    shadow across exactly one of the three moat strips (W / N / E). The initial step lays it on the fixed south bridge."""
    fx = [block('H1_PlatformS', 0, 4.5, -13.5, 32, 9, 5),
          block('H1_BridgeS', 0, 4.5, -8, 3, 9, 6),
          block('H1_Island', 0, 4.5, 0, 10, 9, 10),
          block('H1_LandingW', -13.5, 4.5, 0, 5, 9, 8),
          block('H1_LandingE', 13.5, 4.5, 0, 5, 9, 8),
          block('H1_LandingN', 0, 4.5, 13.5, 8, 9, 5),
          block('H1_Obelisk', 0, 14, 0, 1.8, 10, 1.8),
          block('H1_MirrorPost', 0, 10.6, -3.5, 0.6, 3.2, 0.6)]
    EXTRA['casters'].append({'id': 'C_H_Obelisk', 'roomId': 'Room_H1', 'center': V(0, 5, 0), 'size': V(1.8, 10, 1.8)})
    EXTRA['mirrors'].append({'id': 'M_H', 'roomId': 'Room_H1', 'position': V(0, 4.2, -3.5), 'tilt': H_TILT,
                             'yawSteps': H_YAWS, 'initial': 0, 'cranks': [
                                 {'id': 'Crank_H_Island', 'position': V(2.5, 0, -3)},
                                 {'id': 'Crank_H_W', 'position': V(-13.5, 0, 2.5)},
                                 {'id': 'Crank_H_E', 'position': V(13.5, 0, -2.5)},
                                 {'id': 'Crank_H_N', 'position': V(2.5, 0, 13.5)}]})
    for sid, (x0, x1, z0, z1) in (('S_HW', (-11, -5, -4, 4)), ('S_HN', (-4, 4, 5, 11)), ('S_HE', (5, 11, -4, 4))):
        EXTRA['shadowSurfaces'].append({'id': sid, 'roomId': 'Room_H1', 'rule': 'Shadow', 'y': 0.0,
                                        'area': {'xMin': float(x0), 'xMax': float(x1), 'zMin': float(z0), 'zMax': float(z1)},
                                        'pitReturn': 'Pit_H', 'mirror': 'M_H'})
    EXTRA['pits'].append({'id': 'Pit_H', 'roomId': 'Room_H1', 'center': V(0, -4.6, 0), 'size': V(32, 8.8, 32),
                          'returnTo': V(-2.5, 0, 2.5)})
    return [room('H1', (0, -9, 0), (32, 26, 32), [
        door('H1_S', 'South', elevation=9),
        door('H1_W', 'West', elevation=9),
        door('H1_E', 'East', elevation=9),
        door('H1_N', 'North', elevation=9),
        door('H1_D', 'South', offset=11, elevation=9),
    ], fixtures=fx)]


def zone_w():
    """W library: gallery -> long hall (stub stair to the 12 m terrace) -> rotatable reading cube -> end room."""
    fx = [block('W2_StubLanding', -38, 6, 0, 4, 12, 4)]
    for k in range(1, 12):                       # 1 m steps westwards, x -36+2(11-k) .. +2
        x0 = -36 + 2 * (11 - k)
        fx.append(block(f'W2_StubStep{k:02d}', x0 + 1, k / 2, 0, 2, k, 4))
    return [
        room('W1', (-28, 0, 0), (20, 7, 9), [door('W1_E', 'East'), door('W1_W', 'West'), door('W1_S', 'South')]),
        room('W2', (-80, 0, 0), (80, 16, 30), [door('W2_E', 'East'), door('W2_W', 'West', elevation=12)],
             fixtures=fx),
        room('W3', (-126, 12, 0), (8, 8, 8), [door('W3_E', 'East'), door('W3_S', 'South')],
             rotation={'allowedAxes': ['X'], 'initialQuarterTurns': 0}),
        room('W4', (-126, 12, -9), (6, 4, 6), [door('W4_N', 'North'), door('W4_E', 'East')]),
    ]


def zone_e():
    """E pyramid court: gallery -> three free-standing scalable pavilions -> pyramid inner chamber."""
    sc = {'levels': SCALE3, 'initial': 'One'}
    return [
        room('E1', (28, 0, 0), (20, 7, 9), [door('E1_W', 'West'), door('E1_E', 'East')]),
        room('E2', (56, 0, 0), (8, 6, 8), [door('E2_W', 'West'), door('E2_N', 'North'), door('E2_S', 'South')],
             scale=dict(sc)),
        room('E3', (56, 0, 24), (8, 6, 8), [door('E3_S', 'South')], scale=dict(sc)),
        room('E4', (56, 0, -24), (8, 6, 8), [door('E4_N', 'North'), door('E4_E', 'East')], scale=dict(sc)),
        room('E5', (80, 0, -24), (10, 6, 10), [door('E5_W', 'West')]),
    ]


D_TILT = 33.5
D_YAWS = [135.0, -135.0, 177.5]                 # light SE (initial), SW, S (the slit hour; 177.5 cancels the sun's x drift)
D_BANK = 4.0                                    # crypt bank top above the crypt floor (world y -16)
D_SLIT = (-5.0, -3.6)                           # the one gap in the screen of piers (x, world), 1.4 m wide
D_BOX = 1.4                                     # the crypt stone: taller than a jump (no riding), wider than the slit
D_SENSOR = (2.45, 0.5)                          # D3-local floor point the D3 sun ray lands on (under the stone)


def zone_d():
    """D crypt (Zone_D_v0.1.md): light-rule bridge x box. Crypt floor y = -20 (world), banks y = -16.
    D2: a screen of stone piers stands in the 14 m chasm along the far bank, with one 1.4 m slit. The mirror (far side,
    high) throws a low, raking light; only in its third hour (light due south) does the light pass the slit and paint a
    walkable strip across the light-rule surface. D3: the end room's sun ray lands on a stone (1.4 m box) standing on
    the sensor in a niche; the stone only moves east, through an object-only chute that drops it from the crypt ceiling
    onto the head of the light strip, where its long shadow cuts the way back. Push it aside behind the piers."""
    ring = [(-3, -3), (-1, -3), (1, -3), (3, -3), (3, -1), (3, 1), (3, 3), (1, 3), (-1, 3), (-3, 3), (-3, 1), (-3, -1)]
    well = []
    for k in range(1, 21):                       # slab k: top at y = k, cycling the 12 ring cells
        cx, cz = ring[k % 12]            # step 20 = ring[8] = (-1, 3), right under the top door
        well.append(block(f'D1_Step{k:02d}', cx, k - 0.25, cz, 2, 0.5, 2))

    # ---- D2 crypt (room-local = world + (0, 20, 0)); chasm z -7..7 between the near (south) and far (north) banks.
    b = D_BANK
    crypt = [block('D2_NearLanding', -7.5, b / 2, -12.5, 15, b, 5),    # x -15..0, z -15..-10 (stair head)
             block('D2_NearBank', 0, b / 2, -8.5, 30, b, 3),            # x -15..15, z -10..-7 (south lip of the chasm)
             block('D2_FarBank', 0, b / 2, 11, 30, b, 8)]               # x -15..15, z 7..15
    for k in range(1, 17):                       # entry floor (x 8..15, z -15..-10) -> stair west, 16 x 0.25 m
        crypt.append(block(f'D2_Step{k:02d}', 8.25 - 0.5 * k, 0.125 * k, -12.5, 0.5, 0.25 * k, 5))
    s0, s1 = D_SLIT
    piers = []
    for x0, x1 in ((-15.0, s0), (s1, 15.0)):     # the screen: contiguous ~2 m piers, floor -> 4 m above the bank
        n = max(1, round((x1 - x0) / 2))
        w = (x1 - x0) / n
        piers += [(x0 + w * i, x0 + w * (i + 1)) for i in range(n)]
    for i, (x0, x1) in enumerate(piers, 1):
        cx = round((x0 + x1) / 2, 6)
        crypt.append(block(f'D2_Pier{i:02d}', cx, b, 6.5, round(x1 - x0, 6), 2 * b, 1))
        EXTRA['casters'].append({'id': f'C_D_Pier{i:02d}', 'roomId': 'Room_D2', 'center': V(cx, -14, 6.5),
                                 'size': V(round(x1 - x0, 6), 4, 1)})
    slit = (s0 + s1) / 2
    crypt.append(block('D2_MirrorPost', slit, b + 1.55, 13.5, 0.6, 3.1, 0.6))
    EXTRA['mirrors'].append({'id': 'M_D', 'roomId': 'Room_D2', 'position': V(slit, -12.6, 13.5), 'tilt': D_TILT,
                             'yawSteps': D_YAWS, 'initial': 0, 'cranks': [
                                 {'id': 'Crank_D_Near', 'position': V(slit + 2.2, -16, -8.6)},
                                 {'id': 'Crank_D_Far', 'position': V(slit + 3.0, -16, 10)}]})
    EXTRA['shadowSurfaces'].append({'id': 'S_D', 'roomId': 'Room_D2', 'rule': 'Light', 'y': -16.0,
                                    'area': {'xMin': -15.0, 'xMax': 15.0, 'zMin': -7.0, 'zMax': 7.0},
                                    'pitReturn': 'Pit_D', 'mirror': 'M_D'})
    EXTRA['pits'].append({'id': 'Pit_D', 'roomId': 'Room_D2', 'center': V(0, -18.1, 0), 'size': V(30, 3.8, 14),
                          'returnTo': V(slit, -16, -8.5)})

    # ---- D3 end room (room-local = world - (0, -20, 22)): the stone in its niche against the east wall, on the sensor.
    sx, sz = D_SENSOR
    sun = [SUN['x'], SUN['y'], SUN['z']]
    norm = sum(c * c for c in sun) ** 0.5
    t = (4 + T / 2) / (-sun[1] / norm)          # ceiling mid-plane -> floor along the sun
    ap_x, ap_z = round(sx - sun[0] / norm * t, 4), round(sz - sun[2] / norm * t, 4)
    end = [block('D3_NicheN', 1.6, 0.75, sz + 1.25, 1.2, 1.5, 1.0),    # flank the stone's west half: it slides east only
           block('D3_NicheS', 1.6, 0.75, sz - 1.25, 1.2, 1.5, 1.0),
           {'id': 'D3_Sensor', 'type': 'Sensor', 'face': 'Floor', 'center': V(sx, 0, sz), 'powers': ['Socket_N3_N']}]
    EXTRA.setdefault('objects', []).append(     # zone-owned boxes (EXTRA has no 'objects' list of its own)
        {'id': 'Box_D', 'type': 'Box', 'roomId': 'Room_D3', 'position': V(3 - D_BOX / 2, 0, sz), 'size': D_BOX})
    if ('D3_E', 'D2_H') not in CONNECTIONS:      # in-zone chute link; lead: move into CONNECTIONS (see Zone_D doc §6)
        CONNECTIONS.append(('D3_E', 'D2_H'))
    # The stone crosses D3_E 0.4 m below the door centre; the ceiling hatch's up (North) maps that to -0.4 m in z, so
    # the hatch centre sits 0.4 m north of the landing (z 7.75: the stone's south face 5 cm behind the chasm edge).
    return [
        room('D1', (11, -20, -24), (8, 23, 8),
             [door('D1_N', 'North', offset=-1, elevation=20), door('D1_C', 'North', offset=2.6)], fixtures=well),
        room('D2', (0, -20, 0), (30, 9, 30), [
            door('D2_S', 'South', offset=11),
            door('D2_N', 'North', elevation=b, passes='PlayerOnly'),
            door('D2_H', 'Ceiling', offset=slit, offsetZ=8.15, up='North', passes='ObjectOnly'),
        ], fixtures=crypt),
        room('D3', (0, -20, 22), (6, 4, 6), [
            door('D3_S', 'South', passes='PlayerOnly'),
            door('D3_E', 'East', offset=sz, passes='ObjectOnly'),
        ], fixtures=end, apertures=[{'id': 'Sky_D3', 'wall': 'Ceiling', 'offset': ap_x, 'offsetZ': ap_z, 'size': 0.6}]),
    ]


def zone_n():
    """N: three lock galleries (each lock powered by one wing; stub = powered) -> scalable antechamber -> sphere -> out."""
    sphere_fx = [block('N5_StubFloor', 0, 6, 0, 40, 12, 40)]
    for k in range(1, 9):                        # stub: 1 m steps up the north wall to the y = 20 (local) exit
        sphere_fx.append(block(f'N5_StubStep{k:02d}', -8 + 2 * k - 1, 12 + k / 2, 18, 2, k, 4))
    return [
        room('N1', (0, 0, 22), (9, 7, 8), [door('N1_S', 'South'), door('N1_N', 'North')]),
        room('N2', (0, 0, 32.5), (9, 7, 8), [door('N2_S', 'South'), door('N2_N', 'North')]),
        room('N3', (0, 0, 43), (9, 7, 8), [door('N3_S', 'South'), door('N3_N', 'North')]),
        room('N4', (0, 0, 62), (8, 6, 8), [door('N4_S', 'South'), door('N4_N', 'North')],
             scale={'levels': SCALE3, 'initial': 'One'}),
        room('N5', (0, -12, 100), (40, 40, 40), [door('N5_S', 'South', elevation=12),
                                                door('N5_N', 'North', offset=6, elevation=20)], fixtures=sphere_fx),
        room('N6', (0, 8, 126), (6, 4, 6), [door('N6_S', 'South')]),
    ]


CONNECTIONS = [
    ('S1_1', 'S2_1'), ('S2_2', 'S3_1'), ('S3_2', 'S4_1'), ('S4_2', 'H1_S'),
    ('H1_W', 'W1_E'), ('W1_W', 'W2_E'), ('W2_W', 'W3_E'), ('W3_S', 'W4_N'), ('W4_E', 'W1_S'),
    ('H1_E', 'E1_W'), ('E1_E', 'E2_W'), ('E2_N', 'E3_S'), ('E2_S', 'E4_N'), ('E4_E', 'E5_W'),
    ('H1_D', 'D1_N'), ('D1_C', 'D2_S'), ('D2_N', 'D3_S'),
    ('H1_N', 'N1_S'), ('N1_N', 'N2_S'), ('N2_N', 'N3_S'), ('N3_N', 'N4_S'), ('N4_N', 'N5_S'), ('N5_N', 'N6_S'),
]

ZONES = [  # (id, rooms, checkpoint room, local centre)
    ('S', ['S1', 'S2', 'S3', 'S4'], 'S2', (0, 0, -3)),
    ('H', ['H1'], 'H1', (0, 9, -12)),
    ('W', ['W1', 'W2', 'W3', 'W4'], 'W2', (36, 0, 0)),
    ('E', ['E1', 'E2', 'E3', 'E4', 'E5'], 'E1', (6, 0, 0)),
    ('D', ['D1', 'D2', 'D3'], 'D2', (11, 0, -12)),
    ('N', ['N1', 'N2', 'N3', 'N4', 'N5', 'N6'], 'N5', (0, 12, -16)),
]

STUBS = {  # stub id -> what the zone design replaces it with (master doc section 8)
    'W2_Stub*': 'W: terraces (3 m) + bridge figures + timed bridge; W3 pose figure; W4 sensor -> powers N1_N',
    'E2..E4 empty': 'E: ledges, red doors, box, size-lock route; E5 plate -> powers N2_N',
    'N1_N/N2_N/N3_N powered': 'N: locks powered:false, powered by W4 / E5 / D3',
    'N5_Stub*': 'N: light bridge + shadow bridge + star-hole door figure on N5_N (concealed); N4 scale puzzle',
}


def build():
    for v in EXTRA.values():
        v.clear()
    rooms = zone_s() + zone_h() + zone_w() + zone_e() + zone_d() + zone_n()
    zone_of = {f'Room_{r}': zid for zid, rids, _, _ in ZONES for r in rids}
    room_of = {d['socketId']: r['roomId'] for r in rooms for d in r['doors']}
    door_of = {d['socketId']: d for r in rooms for d in r['doors']}
    for a, b in CONNECTIONS:                     # boxes never cross zones (zone reset must stay local)
        sa, sb = f'Socket_{a}', f'Socket_{b}'
        if zone_of[room_of[sa]] != zone_of[room_of[sb]]:
            door_of[sa]['passes'] = door_of[sb]['passes'] = 'PlayerOnly'
    zones = []
    for zid, rids, cp_room, (cx, cy, cz) in ZONES:
        zones.append({'id': zid, 'rooms': [f'Room_{r}' for r in rids], 'checkpoints': [{
            'id': f'cp_{zid.lower()}', 'roomId': f'Room_{cp_room}', 'center': V(cx, cy, cz), 'size': V(3, 2.5, 3),
            'spawn': V(cx, cy, cz), 'yaw': 0}]})
    return {
        'levelId': LEVEL_ID,
        'sun': {'direction': SUN},
        'playerSpawn': {'position': V(0, -6, -96), 'yawDegrees': 0},
        'abilities': {'scan': True, 'rotate': True, 'connect': True, 'fold': False, 'cut': False, 'scale': True},
        'objectTraversal': True,
        'culling': True,
        'hints': [{'on': 'LevelStart', 'show': 'Move'}, {'on': 'FigureSpotted', 'show': 'Figure'},
                  {'on': 'MirrorSpotted', 'show': 'Mirror'}],
        'rooms': rooms,
        'connections': [{'a': f'Socket_{a}', 'b': f'Socket_{b}'} for a, b in CONNECTIONS],
        'goal': {'roomId': 'Room_N6', 'center': V(0, 0, 0), 'size': V(2, 1, 2)},
        'zones': zones,
        **{k: v for k, v in EXTRA.items() if v},
    }


# ---------------------------------------------------------------- self-check

def outer_box(r, factor=1.0):
    p, s = r['position'], r['size']
    hx, hz, h = s['x'] * factor / 2 + T * factor, s['z'] * factor / 2 + T * factor, s['y'] * factor + T * factor
    return (p['x'] - hx, p['y'] - T * factor, p['z'] - hz), (p['x'] + hx, p['y'] + h, p['z'] + hz)


def gap(a, b):
    """Largest axis separation between two boxes (negative = they intersect)."""
    return max(max(a[0][i] - b[1][i], b[0][i] - a[1][i]) for i in range(3))


def self_check(level):
    errors = []
    rooms = level['rooms']
    for i, a in enumerate(rooms):
        fa = 2.0 if 'Double' in a.get('scale', {}).get('levels', []) else 1.0
        for b in rooms[i + 1:]:
            fb = 2.0 if 'Double' in b.get('scale', {}).get('levels', []) else 1.0
            g = gap(outer_box(a, fa), outer_box(b, fb))
            need = GAP if fa == fb == 1.0 else 0.5
            if g < need:
                errors.append(f"{a['roomId']} / {b['roomId']}: gap {g:.2f} m < {need} (x2 envelopes counted)")
    socket_rooms = {d['socketId']: r['roomId'] for r in rooms for d in r['doors']}
    used = set()
    for c in level['connections']:
        for s in (c['a'], c['b']):
            if s not in socket_rooms:
                errors.append(f'connection to unknown socket {s}')
            if s in used:
                errors.append(f'socket {s} connected twice')
            used.add(s)
    zoned = [r for z in level['zones'] for r in z['rooms']]
    if sorted(zoned) != sorted(r['roomId'] for r in rooms) or len(set(zoned)) != len(zoned):
        errors.append('every room must be in exactly one zone')
    return errors


def main():
    level = build()
    errors = self_check(level)
    if errors:
        print('\n'.join('ERROR ' + e for e in errors))
        return 1
    text = json.dumps(level, indent=2, ensure_ascii=False) + '\n'
    if '--check' in sys.argv:
        same = LEVEL_PATH.exists() and LEVEL_PATH.read_text(encoding='utf-8') == text
        print('OK' if same else f'DIFF {LEVEL_PATH}')
        return 0 if same else 1
    LEVEL_PATH.write_text(text, encoding='utf-8')
    print(f"wrote {LEVEL_PATH.relative_to(ROOT)}: {len(level['rooms'])} rooms, {len(level['connections'])} connections")
    return 0


if __name__ == '__main__':
    sys.exit(main())
