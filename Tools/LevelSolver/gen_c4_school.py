#!/usr/bin/env python3
"""Generates Assets/_Project/Data/Levels/Level_C4_School.json, the chapter-4 skeleton (stage 3 part 1).
Design: Documentation/GDD/c4/Level_C4_School_v0.2_Master.md. Deterministic: same output bytes on every run.

The JSON is exactly this script's output. This file owns the **interface** (room boxes, cross-zone doors, trunk openings,
sun, checkpoints, zone order) and the generic building (classroom doorways, shaft doors, toilets, bridge). Each zone's
free content lives in its own module `c4_school/zone_<z>.py` (API: `c4_school/context.py`); the modules run after the
building, in zone order, and `check_zone` rejects any change outside the module's zone or to an interface value. Zone
designers edit only their module, re-run, and re-check with `trace_c4_school.py`. Positions on the light trunk are
*derived* from a few parameters by following the sun ray (function `trunk`), so moving one trunk opening moves every
opening below it (lead only).

Usage (repo root, numpy interpreter):
  /opt/miniconda3/bin/python3 Tools/LevelSolver/gen_c4_school.py          # write the JSON (runs the self-check first)
  /opt/miniconda3/bin/python3 Tools/LevelSolver/gen_c4_school.py --check  # exit 1 if the JSON differs from the output

Coordinates (CLAUDE.md conventions): x = east along the block, z = north, y = up; a room's position is its floor-top
centre; wall thickness T = 0.25 except the cube (0.15, see CUBE_T). Storey k (1..5) has its floor top at 4 (k-1).
Rooms of storeys 1-4 are 3.5 m high (outer boxes stack exactly at the 4 m pitch); storey 5 is 4.0 m high.
"""
import json
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
sys.path.insert(0, str(HERE))

LEVEL_ID = 'Level_C4_School'
LEVEL_PATH = ROOT / f'Assets/_Project/Data/Levels/{LEVEL_ID}.json'

from c4_school.common import (T, PITCH, H, H5, BAY, CLASS, BAYS, BLOCK_W, BLOCK_E, GAL_Z, GAL_D, GAL_X, CORE_X,  # noqa: E402,F401
                              SUN, CLASS_DOOR_X, HIGH_WIN, ROOM_PREFIX, Y, HT, V, R, door, window, S, RID,
                              split_window, Level)
from c4_school import load_all  # noqa: E402
from c4_school import furniture  # noqa: E402
from c4_school import sixth_floor as SIX  # noqa: E402
from c4_school.context import ZoneContext, snapshot, check_zone  # noqa: E402


# ------------------------------------------------------------------ trunk parameters (see master doc section 5)
SKY_X = 3.25                # Sky_502: x in 502 (local). Distance to the east wall sets where the beam meets the fold panel
FOLD_E = 1.5                # elevation (sill) of the high fold panels 502 East / 503 West (light only: > 1 m jump)
FOLD_Z = -2.25              # their offset along the wall (z); the beam hits the panel centre in z
CUT_DZ = -0.6               # 503 floor cut centre = beam point + CUT_DZ in z (keeps the 403 landing clear of the red hatch)
HATCH_DZ = 0.6              # 403 floor red hatch centre = beam point + HATCH_DZ in z (and 404 ceiling hatch likewise)
CUBE_X, CUBE_Z = 25.75, 0.0  # cube (lecture theatre) centre; outer box x [21.75, 29.75], z [-4, 4], storeys 1-2
CUBE_S, CUBE_T, CUBE_Y = 7.7, 0.15, -0.1   # interior size, shell thickness, floor-top y: outer y [-0.25, 7.75]
EXIT_Y, EXIT_Z = 4.4, 3.1125  # where the beam crosses the cube's east wall centre plane (world y, z)
GRILLE = 0.6                # every grille / small hole on the trunk (< capsule diameter 0.7: nobody falls through)
LOBBY_X0, LOBBY_W, LOBBY_Z0, LOBBY_Z1 = 29.75, 12.0, -4.25, 10.25   # lobby outer west face, interior width, outer z range


def unit(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


D = unit(SUN)


def to_plane(p, axis, value):
    """Advance point p along the sun direction until coordinate `axis` equals value."""
    return p + D * ((value - p[axis]) / D[axis])


def trunk():
    """Every trunk opening position, derived from the parameters by following the sun ray (world coordinates).
    Fold and red-hatch passes map the point rigidly (back-to-back panels / equal hatch 'up' = identity rotation)."""
    r = {}
    x502, y5 = BAYS[1], Y(5)
    wall_c = x502 + CLASS / 2 + T / 2                    # 502 east wall centre plane
    sky_y = y5 + H5 + T / 2                              # 502 ceiling slab mid-plane
    # The beam meets the wall plane at z = FOLD_Z: back-solve the skylight z.
    drop = (wall_c - (x502 + SKY_X)) / D[0] * -D[1]
    sky = np.array([x502 + SKY_X, sky_y, FOLD_Z - drop * D[2] / -D[1]])
    r['sky'] = sky
    hit = to_plane(sky, 0, wall_c)
    r['fold_hit'] = hit
    r['fold_center_y'] = y5 + FOLD_E + 1.1
    # Fold 502 East -> 503 West: back-to-back, same elevation and offset -> translate by +T in x.
    p = hit + np.array([T, 0, 0])
    r['fold_out'] = p
    p = to_plane(p, 1, y5 - T / 2)                       # 503 floor slab mid-plane
    r['cut503'] = p
    # Physical cut: the ray continues straight through 503's floor and 403's ceiling.
    y4 = Y(4)
    p403 = to_plane(p, 1, y4 - T / 2)                    # 403 floor slab mid-plane (red hatch)
    r['hatch403'] = p403
    # 404 ceiling hatch: back-solve from the cube exit point.
    exit_x = CUBE_X + CUBE_S / 2 + CUBE_T / 2
    exit_p = np.array([exit_x, EXIT_Y, EXIT_Z])
    hatch_y = y4 + H + T / 2
    b404 = exit_p + D * ((hatch_y - EXIT_Y) / D[1])
    r['hatch404'] = b404
    r['gap404'] = to_plane(b404, 1, y4 - T / 2)
    r['gap304t'] = to_plane(b404, 1, Y(3) + H + T / 2)
    r['gap304b'] = to_plane(b404, 1, Y(3) - T / 2)
    r['cube_top'] = to_plane(b404, 1, CUBE_Y + CUBE_S + CUBE_T / 2)
    r['cube_exit'] = exit_p
    r['lobby_wall_in'] = to_plane(exit_p, 0, LOBBY_X0)
    r['lobby_wall_out'] = to_plane(exit_p, 0, LOBBY_X0 + T)
    r['sensor'] = to_plane(exit_p, 1, 0.0)
    return r


# ------------------------------------------------------------------ the building
ZONES = [  # JSON order = progress-lamp order (light order first; D never receives light)
    ('A', ['501', '502', '503', 'G5', 'T5']),
    ('B', ['401', '402', '403', '404', 'G4', 'T4']),
    ('E', ['301', '302', '303', '304', 'G3', 'T3', 'BR3', 'N3G', 'N301', 'N302']),
    ('C', ['LT', 'LT1', 'LT2', '201', '202', '203', 'G2']),
    ('L', ['LOBBY', '101', '102', '103', 'G1', 'GATE', 'YARD']),
    ('D', ['SHAFT', 'Q1', 'Q2', 'Q3', 'Q4', 'Q5']),
    ('R', ['504', '601']),                          # impossible spaces #12 + #8: the sixth floor (c4_school/sixth_floor.py)
    ('S', ['H6', '602', '603', '604']),             # impossible spaces #17: the sun disagrees
]
DARK_ZONES = ('D', 'R', 'S')    # no progress lamp: the shaft never receives light, R / S are not on the sun's route

# Display names (Chinese / English) for the master doc, the diagrams and later nameKeys (not written to the JSON yet:
# nameKeys must exist in Resources/UiStrings.json with CJK font coverage, which is the UI line's job).
DISPLAY = {
    '501': ('高三(1)班', 'Class 12-1'), '502': ('高三(2)班', 'Class 12-2'), '503': ('高三(3)班', 'Class 12-3'),
    '504': ('杂物间', 'Storeroom'), 'G5': ('五楼外廊', '5F Gallery'), 'T5': ('五楼卫生间', '5F Washroom'),
    '401': ('准备室', 'Prep Room'), '402': ('化学实验室', 'Chemistry Lab'), '403': ('物理实验室', 'Physics Lab'),
    '404': ('仪器室', 'Instrument Room'), 'G4': ('四楼外廊', '4F Gallery'), 'T4': ('四楼卫生间', '4F Washroom'),
    '301': ('高二(1)班', 'Class 11-1'), '302': ('高二(2)班', 'Class 11-2'), '303': ('高二(3)班', 'Class 11-3'),
    '304': ('锁着的教室', 'Locked Classroom'), 'G3': ('三楼外廊', '3F Gallery'), 'T3': ('三楼卫生间', '3F Washroom'),
    'BR3': ('连廊', 'Skybridge'), 'N3G': ('北楼外廊', 'North Gallery'), 'N301': ('生物实验室', 'Biology Lab'),
    'N302': ('标本室', 'Specimen Room'),
    'LT': ('阶梯教室', 'Lecture Theatre'), 'LT1': ('器材室', 'Equipment Room'), 'LT2': ('放映室', 'Projection Room'),
    '201': ('高一(1)班', 'Class 10-1'), '202': ('高一(2)班', 'Class 10-2'), '203': ('高一(3)班', 'Class 10-3'),
    'G2': ('二楼外廊', '2F Gallery'),
    'LOBBY': ('大厅', 'Main Hall'), '101': ('传达室', 'Porter\'s Room'), '102': ('高一(4)班', 'Class 10-4'),
    '103': ('高一(5)班', 'Class 10-5'), 'G1': ('一楼外廊', '1F Gallery'), 'GATE': ('门廊', 'Porch'),
    'YARD': ('操场', 'Playground'),
    '601': ('六楼', '6th Floor'), 'H6': ('六楼走廊', '6F Corridor'), '602': ('602', 'Room 602'),
    '603': ('603', 'Room 603'), '604': ('604', 'Room 604'),
    'SHAFT': ('竖井', 'Shaft'), 'Q1': ('一楼前室', '1F Landing'), 'Q2': ('二楼前室', '2F Landing'),
    'Q3': ('三楼前室', '3F Landing'), 'Q4': ('四楼前室', '4F Landing'), 'Q5': ('五楼前室', '5F Landing'),
}
ZONE_NAMES = {
    'A': ('五楼', '5th Floor'), 'B': ('四楼实验室', '4th Floor Labs'), 'E': ('三楼与北楼', '3rd Floor & North Wing'),
    'C': ('阶梯教室', 'Lecture Theatre'), 'L': ('大厅', 'Main Hall'), 'D': ('竖井', 'Shaft'),
    'R': ('六楼', '6th Floor'), 'S': ('六楼走廊', '6th Floor Corridor'),
}

# Trunk sockets: interface doors even though both ends lie in one zone (their links are zone content).
TRUNK_SOCKETS = ('Socket_502_fH', 'Socket_503_fH', 'Socket_503_cF', 'Socket_403_cC', 'Socket_403_rF', 'Socket_404_rC')
INTERFACE_FIXTURES = ('Sensor_LOBBY',)
EXIT_SOCKETS = ('Socket_LOBBY_x', 'Socket_GATE_n')     # powered by the sensor: interface


def build():
    L = Level()
    tr = trunk()
    zone_rooms = {z: list(rooms) for z, rooms in ZONES}

    # ---------------- classrooms + galleries, storeys 1-5
    for k in range(1, 6):
        y, h = Y(k), HT(k)
        n_bays = 4 if k >= 3 else 3          # storeys 1-2: bay 3 is the cube
        for i in range(n_bays):
            short = f'{k}0{i + 1}'
            r = L.room(short, (BAYS[i], y, 0.0), (CLASS, h, CLASS))
            r['windows'].append(window('South', -2.0, 0.9, 3.0, h - 1.5))
            r['windows'].append(window('South', 2.0, 0.9, 3.0, h - 1.5))
            r['windows'].append(window('North', HIGH_WIN[0], h - 1.3, HIGH_WIN[1], 0.9))
        glen = BLOCK_E - BLOCK_W - 2 * T
        L.room(f'G{k}', (GAL_X, y, GAL_Z), (glen, h, GAL_D))
        # generic classroom doorways (open); zones lock / change them in their modules (z.lock)
        for i in range(n_bays):
            if (k, i) == (5, 3):    # 504 is zone R: across zones the doorway becomes a linked Fixed pair
                L.fixed_pair('504', 'North', CLASS_DOOR_X, 'G5', 'South', BAYS[3] + CLASS_DOOR_X - GAL_X, 'n', 's4')
                continue
            L.doorway(f'{k}0{i + 1}', 'North', CLASS_DOOR_X, f'G{k}', 'South', BAYS[i] + CLASS_DOOR_X - GAL_X,
                      tag_a='n', tag_b=f's{i + 1}')

    # ---------------- east end: toilets (3F-5F) over the lobby
    for k in (3, 4, 5):
        y, h = Y(k), HT(k)
        t = L.room(f'T{k}', (BLOCK_E + 2.25, y, GAL_Z), (4.0, h, GAL_D))
        t['windows'].append(window('East', 0.0, 1.2, 1.6, 1.2))
        L.doorway(f'G{k}', 'East', 0.0, f'T{k}', 'West', 0.0, tag_a='e', tag_b='w')

    # ---------------- west core: shaft (zone D) + anterooms Q1..Q5
    shaft_h = 20.5
    L.room('SHAFT', (CORE_X, 0.0, 2.0), (4.0, shaft_h, 4.0), gravity=(-1, 0, 0))
    for k in range(1, 6):
        qy = Y(k) + (1.5 if k == 5 else 0.0)          # Q5 is raised: a 1.5 m ledge above G5 (one-way into zone A)
        q = L.room(f'Q{k}', (CORE_X, qy, GAL_Z), (4.0, H, GAL_D))
        q['windows'].append(window('West', 0.0, 1.0, 1.6, 1.6))
        # Generic shaft door (zone D's default = stub D1): north wall, lying on its side ('up' East) so its sill is
        # 0.2 m above the shaft's floor (west wall).
        a = L.add_door('SHAFT', door(S('SHAFT', f'q{k}'), 'North', -0.7, 'Fixed', elevation=qy + 0.15, up='East'))
        b = L.add_door(f'Q{k}', door(S(f'Q{k}', 's'), 'South', -0.75, 'Fixed'))
        L.link(a, b)
        # Cross-zone link to the storey's gallery (Fixed: the only legal kind across zones).
        # 1F / 2F (the way on to zones C and L) are powered by the sunny twin's sensor (zone S, impossible spaces #17).
        off = {'powered': False} if k in (1, 2) else None
        ga = {'elevation': 1.5} if k == 5 else off
        L.fixed_pair(f'Q{k}', 'East', 0.0, f'G{k}', 'West', 0.0, 'e', 'w', extra_a=off, extra_b=ga)
    # Q5 stands 1.5 m above the fifth storey: drawn on it (else the plan counts a storey of its own at y 17.5).
    L.rooms['Q5']['planOffset'] = V(0.0, -1.5, 0.0)

    # ---------------- the sixth floor (zones R, S): rooms in copy space, interface doors (c4_school/sixth_floor.py)
    sixth_floor(L)

    # ---------------- trunk openings (their initial links are zone content: stubs A1 / B1 in zone_a / zone_b)
    sky = tr['sky']
    L.rooms['502']['apertures'].append({'id': 'Sky_502', 'wall': 'Ceiling', 'offset': R(sky[0] - BAYS[1]),
                                        'offsetZ': R(sky[2]), 'size': GRILLE})
    L.add_door('502', door(S('502', 'fH'), 'East', FOLD_Z, 'Fold', elevation=FOLD_E))
    L.add_door('503', door(S('503', 'fH'), 'West', FOLD_Z, 'Fold', elevation=FOLD_E))
    c = tr['cut503']
    cut_x = float(np.clip(c[0] - BAYS[2], -2.75, 2.75))
    cut_z = c[2] + CUT_DZ
    L.add_door('503', door(S('503', 'cF'), 'Floor', cut_x, 'Cut', offsetZ=R(cut_z), up='North'))
    L.add_door('403', door(S('403', 'cC'), 'Ceiling', cut_x, 'Cut', offsetZ=R(cut_z), up='North'))
    L.cuts.append({'a': S('503', 'cF'), 'b': S('403', 'cC'), 'zone': 'A'})   # cross-zone cut: cannot be stubbed open
    h3 = tr['hatch403']
    hx = float(np.clip(h3[0] - BAYS[2], -2.75, 2.75))
    hz = h3[2] + HATCH_DZ
    L.add_door('403', door(S('403', 'rF'), 'Floor', hx, 'Reconfigurable', offsetZ=R(hz), up='North'))
    b4 = tr['hatch404']
    L.add_door('404', door(S('404', 'rC'), 'Ceiling', b4[0] - BAYS[3] - (h3[0] - BAYS[2] - hx), 'Reconfigurable',
                           offsetZ=R(b4[2] + HATCH_DZ), up='North'))
    for rid, key, wall, base in (('404', 'gap404', 'Floor', BAYS[3]), ('304', 'gap304t', 'Ceiling', BAYS[3]),
                                 ('304', 'gap304b', 'Floor', BAYS[3])):
        p = tr[key]
        L.rooms[rid]['apertures'].append({'id': f'Gap_{rid}{"T" if wall == "Ceiling" else "B"}', 'wall': wall,
                                          'offset': R(p[0] - base), 'offsetZ': R(p[2]), 'size': GRILLE})

    # ---------------- the cube (lecture theatre, zone C) + its projection bay (doors / initialTurns: zone_c)
    cube = L.room('LT', (CUBE_X, CUBE_Y, CUBE_Z), (CUBE_S, CUBE_S, CUBE_S), t=CUBE_T,
                  rotation={'allowedAxes': ['X', 'Z'], 'safetyMargin': 0.4})
    ct, ce = tr['cube_top'], tr['cube_exit']
    cube['apertures'].append({'id': 'Hole_LTT', 'wall': 'Ceiling', 'offset': R(ct[0] - CUBE_X), 'offsetZ': R(ct[2] - CUBE_Z),
                              'size': GRILLE})
    cube['apertures'].append({'id': 'Hole_LTE', 'wall': 'East', 'offset': R(ce[2] - CUBE_Z), 'elevation': R(ce[1] - CUBE_Y),
                              'size': GRILLE})
    for k, short in ((1, 'LT1'), (2, 'LT2')):
        bay = L.room(short, (CUBE_X, Y(k), -5.25), (7.5, H, 2.0))
        bay['windows'].append(window('South', 0.0, 1.0, 5.0, 1.6))

    # ---------------- lobby (zone L, 1F-2F) + gate
    lx = LOBBY_X0 + T + LOBBY_W / 2
    lz = (LOBBY_Z0 + LOBBY_Z1) / 2
    ld = LOBBY_Z1 - LOBBY_Z0 - 2 * T
    lob = L.room('LOBBY', (lx, 0.0, lz), (LOBBY_W, 7.5, ld))
    wi, wo = tr['lobby_wall_in'], tr['lobby_wall_out']
    ybot, ytop = min(wi[1], wo[1]), max(wi[1], wo[1])
    zmid = (wi[2] + wo[2]) / 2
    lob['windows'].append(window('West', zmid - lz, round(ybot - 0.5, 2), 1.6, round(ytop - ybot + 1.0, 2)))   # trunk window
    # (No 2F-gallery window into the hall: it would share the wall band of the 1F doorway, and LevelLayout compares a
    #  floor-level door with a window along the wall only.)
    lob['windows'].append(window('North', -3.0, 1.0, 4.0, 2.2))
    lob['windows'].append(window('North', 3.0, 4.6, 4.0, 2.2))
    lob['windows'].append(window('East', -4.0, 1.0, 3.0, 5.6))
    lob['windows'].append(window('East', 3.0, 1.0, 3.0, 5.6))
    lob['windows'].append(window('South', -3.5, 1.0, 3.0, 5.6))
    lob['windows'].append(window('South', 4.0, 1.0, 3.0, 5.6))
    L.doorway('G1', 'East', 0.0, 'LOBBY', 'West', GAL_Z - lz, tag_a='e', tag_b='w')
    s = tr['sensor']
    lob['fixtures'].append({'id': 'Sensor_LOBBY', 'type': 'Sensor', 'face': 'Floor', 'center': V(s[0] - lx, 0.0, s[2] - lz),
                            'powers': list(EXIT_SOCKETS)})
    gate = L.room('GATE', (lx, 0.0, -6.5), (8.0, H, 4.0))
    gate['windows'].append(window('South', -2.75, 0.9, 1.8, 2.0))
    gate['windows'].append(window('South', 2.75, 0.9, 1.8, 2.0))
    exit_pair = L.fixed_pair('LOBBY', 'South', 0.0, 'GATE', 'North', 0.0, 'x', 'n', connect=False,
                             extra_a={'powered': False}, extra_b={'powered': False})
    yard_room(L, lx)

    # ---------------- bridge (连廊) and the north block's third floor (zone E)
    y3 = Y(3)
    br_x = 6.5
    # Interior z 8.0-19.0: the bridge stops 0.5 m short of the north gallery (Issue #43, stage 3 audit). A teleport door
    # whose wall backs onto another room cannot be left (the capsule pokes 0.225 m past the outer face before its centre
    # reaches the trigger plane); zone E's red pair at this end is linked elsewhere half the time, and the sealed film of
    # the other door would block it. Windows keep their world place (z 8.75-18.75).
    br = L.room('BR3', (br_x, y3, 13.5), (3.0, H, 11.0))
    br['windows'].append(window('West', 0.25, 1.0, 10.0, 1.9))
    br['windows'].append(window('East', 0.25, 1.0, 10.0, 1.9))
    L.room('N3G', (NG_X, y3, 21.5), (25.0, H, 3.0))
    n1 = L.room('N301', (17.0, y3, 27.5), (8.0, H, 8.0))
    n2 = L.room('N302', (25.5, y3, 27.5), (8.0, H, 8.0))
    for n in (n1, n2):
        n['windows'].append(window('North', 0.0, 0.9, 5.0, 2.0))
        n['windows'].append(window('South', HIGH_WIN[0], 2.2, HIGH_WIN[1], 0.9))
    L.doorway('G3', 'North', br_x - GAL_X, 'BR3', 'South', 0.0, tag_a='br', tag_b='s')
    # across the 0.5 m gap: a linked Fixed pair (an open doorway must join touching walls); zone E replaces it
    L.fixed_pair('BR3', 'North', 0.0, 'N3G', 'South', br_x - NG_X, 'n', 'br')
    L.doorway('N301', 'South', CLASS_DOOR_X, 'N3G', 'North', 17.0 + CLASS_DOOR_X - NG_X, tag_a='s', tag_b='n1')
    L.doorway('N302', 'South', CLASS_DOOR_X, 'N3G', 'North', 25.5 + CLASS_DOOR_X - NG_X, tag_a='s', tag_b='n2')

    # ---------------- zone modules (free content), each checked against the interface
    apply_zones(L, zone_rooms, tr)
    # interface: the lecture theatre's front door (zone C cube <-> zone L 1F gallery), spec exported by zone_c
    from c4_school import zone_c as _zc
    if any(d['socketId'] == _zc.CROSS_LINK[0] for d in L.rooms['LT']['doors']):   # tests may swap zone C's content
        g = dict(_zc.G1_DOOR)
        L.add_door(g.pop('room'), door(g.pop('socketId'), g.pop('wall'), g.pop('offset'), g.pop('kind'), **g))
        L.link(*_zc.CROSS_LINK)
    L.link(*exit_pair)                               # the exit pair (interface), after the zones' links

    # ---------------- parapet openings (外廊 G1-G5 north, N3G south), cut around the doors on that wall
    for k in range(1, 6):
        g = L.rooms[f'G{k}']
        for c0 in (bx - GAL_X for bx in BAYS):
            for c, w in split_window(g['size']['x'], c0, 7.0, door_spans(g, 'North')):
                g['windows'].append(window('North', c, 1.1, w, HT(k) - 1.4))
    ng = L.rooms['N3G']
    for c0 in (8.5 - NG_X, 17.0 - NG_X, 25.5 - NG_X):
        for c, w in split_window(25.0, c0, 7.0, door_spans(ng, 'South')):
            ng['windows'].append(window('South', c, 1.1, w, 2.1))

    # NOTE (lead, 2026-11-15): a classroom's corridor-side high window faces the gallery's own solid south wall (two
    # separate 0.25 m walls), so it is blind unless a zone cuts the matching gallery window itself (A: 503, E: 304).
    # Cutting them all was tried and reverted: it lets 404's ceiling hatch and 503's high fold panel be gazed from the
    # galleries, which changes the proven solutions of zones A and B. Stage 4 renders the blind ones as frosted transoms.

    # ---------------- zones, checkpoints, lamps, goal, spawn
    def cp(cid, room, cx, cz, sx=3.0, sz=2.5, yaw=0):
        return {'id': cid, 'roomId': RID(room), 'center': V(cx, 0, cz), 'size': V(sx, 2.5, sz), 'spawn': V(cx, 0, cz),
                'yaw': yaw}
    land = (cut_x, cut_z)                                   # where a player dropping through the 503 cut lands in 403
    checkpoints = {
        'A': [cp('cp_a', '501', 0.0, -2.0)],
        'B': [cp('cp_b', '403', land[0], land[1], 2.4, 2.2)],
        'E': [cp('cp_e', 'G3', -1.75 - GAL_X, 0.0)],
        'C': [cp('cp_c', 'G2', 26.75 - GAL_X, 0.0, yaw=180)],
        'L': [cp('cp_l', 'LOBBY', -4.0, 5.5, yaw=90)],
        'D': [cp('cp_d', 'Q4', 0.5, 0.0, 2.5, 2.0, yaw=90)],
        'R': [cp('cp_r', '601', SIX.DOOR601, 1.75, 2.5, 2.0, yaw=180)],
        'S': [cp('cp_s', 'H6', -8.0, 0.0, 2.5, 2.0, yaw=90)],
    }
    # ---------------- school furniture (课桌椅, 讲台, 讲桌, lab benches, cabinets): c4_school/furniture.py, after every
    # door / window / fixture exists (its keep-outs are derived from them). Spawn = (room, room-local x, z).
    furniture.apply(L, checkpoints, ('501', 0.0, -2.0))

    zones = [{'id': z, 'rooms': [RID(r) for r in zone_rooms[z]], 'maxActiveFolds': 1, 'checkpoints': checkpoints[z]}
             for z, _ in ZONES]
    lit_zones = [z for z, _ in ZONES if z not in DARK_ZONES]   # the shaft never receives light: its lamp would never light
    lamps = [{'roomId': RID(f'Q{k}'), 'face': 'West', 'center': V(-2.0, 2.6, 0.0), 'zones': lit_zones} for k in range(1, 6)]
    lamps.append({'roomId': RID('LOBBY'), 'face': 'South', 'center': V(0.0, 3.2, -ld / 2), 'zones': lit_zones})

    level = {
        'levelId': LEVEL_ID,
        'sun': {'direction': V(*SUN), 'occlusion': True},
        'playerSpawn': {'position': V(0.0, Y(5), -2.0), 'yawDegrees': 0},
        'abilities': {'scan': True, 'rotate': True, 'connect': True, 'fold': True, 'cut': True},
        'hints': [{'on': 'LevelStart', 'show': 'Scan'}] + L.hints,
        'objectTraversal': False,
        'culling': True,
        'maxActiveFolds': 1,
        'objects': L.objects,
        'signs': L.signs,
        'rooms': L.dump(),
        'connections': L.connections,
        'cuts': L.cuts,
        # the graduation-photo stand on the centre circle (user 2026-12-08): the goal is its three tiers plus a 0.6 m
        # strip in front (stepping up / lining up for the photo), not the ground behind it
        'goal': {'roomId': RID('YARD'), 'center': V(FIELD[0] - YARD_C[0], 0, PHOTO_FRONT - 0.6 + (PHOTO_BACK - PHOTO_FRONT + 0.6) / 2 - YARD_C[1]),
                 'size': V(PHOTO_W, 2.0, PHOTO_BACK - PHOTO_FRONT + 0.6)},
        'zones': zones,
        'progressLamps': lamps,
    }
    return level, tr


# ------------------------------------------------------------------ the playground (操场), after the exit
# User decision 2026-11-17 ("A"): the level ends outside. The porch's south wall opens (an always-open doorway) onto an
# exterior cell covering the yard inside the perimeter wall south of the building: running track, football pitch, ball
# court. Reachable only through the porch, i.e. after the exit door is powered (every zone's light is through), so no
# zone proof changes. The goal moves from the porch to the pitch's centre circle. The yard's floor is the backdrop
# ground (y -0.15, compile_school_exterior.GROUND_Y): the doorway steps down 0.15 m. Its edges are solid: the perimeter
# wall (2.2 m, as drawn), a 1.8 m railing with a low hedge along the building front (a 1.3 m hedge alone was climbed by
# the robot: jump apex 1.1 m + 0.3 m step), tree trunks, goal posts, hoop poles (positions mirror
# compile_school_exterior.py: playground(), far_things(); keep them in step).
YARD_X0, YARD_X1, YARD_Z0, YARD_Z1 = -44.45, 74.45, -39.45, -9.0   # interior; outer box touches the porch at z -8.75
YARD_C = ((YARD_X0 + YARD_X1) / 2, (YARD_Z0 + YARD_Z1) / 2)
YARD_Y = -0.15
FIELD = (19.0, -22.5)                                     # centre circle of the pitch
# graduation-photo stand (user 2026-12-08; art: Documentation/ArtBible/briefs/C4_PhotoStand.md): three 0.3 m tiers,
# 0.6 m deep, 7.2 m wide, back to the school (north), front to the photographer's tripod in the south
PHOTO_W, PHOTO_FRONT, PHOTO_BACK, PHOTO_RISE = 7.2, FIELD[1] - 0.9, FIELD[1] + 0.9, 0.3
PHOTO_POLE_Z, PHOTO_POLE_X, PHOTO_TRIPOD_Z, PHOTO_POT_Z = FIELD[1] + 1.075, 3.4, FIELD[1] - 7.725, FIELD[1] - 0.525
GOAL_W = 17.5                                             # half the pitch length (goal lines)
COURT = (53.0, 68.0, -35.0, -11.0)                        # ball court x0, x1, z0, z1
HEDGE_GAP = (34.25, 37.75)                                # opening in the front railing in front of the porch doorway


def yard_trees():
    """Tree trunks inside the yard (world x, z), as far_things() plants them."""
    spots = [(x, -36.5) for x in range(-40, 72, 7)] + [(x, -9.5) for x in (-12, -4, 44, 52)] + \
            [(-41.5, z) for z in range(-30, 66, 8)] + [(71.5, z) for z in range(-30, 66, 8)]
    return [(x, z) for (x, z) in spots if YARD_X0 < x < YARD_X1 and YARD_Z0 < z < YARD_Z1]


def yard_room(L, gate_x):
    y = L.room('YARD', (YARD_C[0], YARD_Y, YARD_C[1]), (YARD_X1 - YARD_X0, 8.0, YARD_Z1 - YARD_Z0), ceiling=False)
    y['type'] = 'Exterior'
    a = L.add_door('GATE', door(S('GATE', 's'), 'South', 0.0, 'Cut'))
    b = L.add_door('YARD', door(S('YARD', 'n'), 'North', gate_x - YARD_C[0], 'Cut', elevation=-YARD_Y))
    L.cuts.append({'a': a, 'b': b, 'open': True})

    def blk(fid, x0, x1, z0, z1, h):
        y['fixtures'].append({'id': fid, 'type': 'Block',
                              'center': V((x0 + x1) / 2 - YARD_C[0], h / 2, (z0 + z1) / 2 - YARD_C[1]),
                              'size': V(x1 - x0, h, z1 - z0)})
    blk('Yard_Wall_S', YARD_X0 + 0.01, YARD_X1 - 0.01, YARD_Z0 + 0.01, YARD_Z0 + 0.3, 2.2)
    blk('Yard_Wall_W', YARD_X0 + 0.01, YARD_X0 + 0.3, YARD_Z0 + 0.3, YARD_Z1 - 0.01, 2.2)
    blk('Yard_Wall_E', YARD_X1 - 0.3, YARD_X1 - 0.01, YARD_Z0 + 0.3, YARD_Z1 - 0.01, 2.2)
    blk('Yard_Fence_W', YARD_X0 + 0.3, HEDGE_GAP[0], YARD_Z1 - 0.6, YARD_Z1 - 0.01, 1.8)
    blk('Yard_Fence_E', HEDGE_GAP[1], YARD_X1 - 0.3, YARD_Z1 - 0.6, YARD_Z1 - 0.01, 1.8)
    for i, (x, z) in enumerate(yard_trees()):
        if z > YARD_Z1 - 0.9 or x < YARD_X0 + 0.6 or x > YARD_X1 - 0.6:
            continue                                      # inside the hedge / wall already
        blk(f'Yard_Tree_{i:02d}', x - 0.2, x + 0.2, z - 0.2, z + 0.2, 2.4)
    for s_, gx in ((0, FIELD[0] - GOAL_W), (1, FIELD[0] + GOAL_W)):
        for p_, gz in ((0, FIELD[1] - 1.5), (1, FIELD[1] + 1.5)):
            blk(f'Yard_Goal_{s_}{p_}', gx - 0.06, gx + 0.06, gz - 0.06, gz + 0.06, 2.0)
    # the photo stand: tiers stacked as blocks (each to the back), banner poles, the tripod, the two flower pots
    for i in range(3):
        blk(f'Yard_Photo_Tier{i}', FIELD[0] - PHOTO_W / 2, FIELD[0] + PHOTO_W / 2, PHOTO_FRONT + 0.6 * i, PHOTO_BACK,
            PHOTO_RISE * (i + 1))
    for s_, sx in (('W', -1), ('E', 1)):
        px = FIELD[0] + sx * PHOTO_POLE_X
        blk(f'Yard_Photo_Pole{s_}', px - 0.06, px + 0.06, PHOTO_POLE_Z - 0.06, PHOTO_POLE_Z + 0.06, 3.6)
        ox = FIELD[0] + sx * (PHOTO_W / 2 + 0.5)
        blk(f'Yard_Photo_Pot{s_}', ox - 0.3, ox + 0.3, PHOTO_POT_Z - 0.3, PHOTO_POT_Z + 0.3, 1.0)
    blk('Yard_Photo_Tripod', FIELD[0] - 0.35, FIELD[0] + 0.35, PHOTO_TRIPOD_Z - 0.35, PHOTO_TRIPOD_Z + 0.35, 1.6)
    cx = (COURT[0] + COURT[1]) / 2
    for s_, hz in ((0, COURT[2] + 0.3), (1, COURT[3] - 0.3)):
        blk(f'Yard_Hoop_{s_}', cx - 0.08, cx + 0.08, hz - 0.08, hz + 0.08, 3.0)


NG_X = (4.25 + 29.75) / 2   # north gallery centre x


def sixth_floor(L):
    """Room boxes, apertures and cross-zone doors of zones R and S (their content: zone_r.py, zone_s.py)."""
    def drawn_offset(r, short):
        r['planOffset'] = V(*SIX.plan_offset(short))

    # 601: a classroom on the roof over 504. Windows south (the yard, one storey further down) and west (along the roof).
    r = L.room('601', SIX.P601, SIX.SIZE601)
    for off in (-2.0, 2.0):
        r['windows'].append(window('South', off, 0.9, 3.0, H - 1.5))
    r['windows'].append(window('West', 0.0, 0.9, 3.0, H - 1.5))
    r['apertures'].append({'id': 'Sky_601', 'wall': 'Ceiling', 'offset': SIX.SKY601[0], 'offsetZ': SIX.SKY601[1],
                           'size': 0.6})
    drawn_offset(r, '601')
    # the shaft's far end (its JSON ceiling, a wall for gravity -X) opens onto 601: the stair that goes one floor too far
    a = L.add_door('SHAFT', door(S('SHAFT', '6'), 'Ceiling', -0.7, 'Fixed', up='East'))
    b = L.add_door('601', door(S('601', 'n'), 'North', SIX.DOOR601, 'Fixed'))
    L.link(a, b)

    # H6: the sixth-floor corridor; three doors on its south side lead into the twins (zone S content)
    h = L.room('H6', SIX.PH6, SIX.SIZEH6)
    for off in (-6.0, 0.0, 6.0):
        h['windows'].append(window('North', off, 2.0, 3.0, 1.2))
    drawn_offset(h, 'H6')
    L.fixed_pair('504', 'East', SIX.DOOR504E, 'H6', 'West', 0.0, 'e', 'w',
                 extra_a={'powered': False}, extra_b={'powered': False})
    L.fixed_pair('H6', 'East', 0.0, 'Q5', 'North', 0.0, 'x', 'n',
                 extra_a={'powered': False}, extra_b={'powered': False})
    for short, (facing, _y) in SIX.TWINS.items():
        t = L.room(short, SIX.physical(short), SIX.TWIN_SIZE)
        t['apertures'].append({'id': f'Vent_{short}', 'wall': SIX.twin_wall(short, 'South'),
                               'offset': SIX.twin_offset(short, 'South', SIX.T_VENT[0]), 'elevation': SIX.T_VENT[1],
                               'size': SIX.VENT})
        drawn_offset(t, short)


def door_spans(room, wall):
    """Along-wall spans (frames included) of a room's doors on one wall."""
    return [(d.get('offset', 0) - 1.25, d.get('offset', 0) + 1.25) for d in room['doors'] if d['wall'] == wall]


def interface_sockets(L, zone_rooms):
    """Doors no zone module may change: the trunk, the exit pair, and both ends of every cross-zone link / cut."""
    zone_of = {r: z for z, rooms in zone_rooms.items() for r in rooms}
    out = set(TRUNK_SOCKETS) | set(EXIT_SOCKETS)
    for c in L.connections + L.cuts:
        if zone_of[L.room_of_socket(c['a'])] != zone_of[L.room_of_socket(c['b'])]:
            out.update((c['a'], c['b']))
    return sorted(out)


def apply_zones(L, zone_rooms, tr):
    """Run every zone module in zone order; raise SystemExit with all violations if one touched anything not its own."""
    modules = load_all()
    protected = interface_sockets(L, zone_rooms)
    errs = []
    for z, _ in ZONES:
        mod = modules[z]
        if getattr(mod, 'ZONE', None) != z:
            errs.append(f'{mod.__name__}: ZONE must be {z!r}')
            continue
        before = snapshot(L)
        mod.apply(ZoneContext(L, z, zone_rooms, tr))
        errs += check_zone(before, L, z, zone_rooms, protected, INTERFACE_FIXTURES)
    # Master §3 row D guarantee: Q3, Q4, Q5 keep a linked Fixed door to the shaft.
    kinds = {d['socketId']: (s, d['kind']) for s, r in L.rooms.items() for d in r['doors']}
    for k in (3, 4, 5):
        ok = any({kinds[c['a']][0], kinds[c['b']][0]} == {'SHAFT', f'Q{k}'}
                 and kinds[c['a']][1] == kinds[c['b']][1] == 'Fixed' for c in L.connections)
        if not ok:
            errs.append(f'zone D: Q{k} has no linked Fixed door to the shaft (master §3 row D guarantee)')
    if errs:
        print('ZONE MODULE CHECK FAILED:')
        for e in errs:
            print('  -', e)
        sys.exit(1)


def main():
    import gen_c4_scale_sandbox as G
    level, tr = build()
    # The scale sandbox's self-check adds two rules of its own design that LevelLayout does not have: cross-zone fixed
    # links PlayerOnly even without objectTraversal (C# requires it only with objectTraversal, which is off here), and
    # no Fold in the initial connections (C# allows initial folds up to the zone cap; the trunk fold is a stub).
    stricter = ('is not PlayerOnly on both ends', 'Cut/Fold in initial connections')
    errs = [e for e in G.self_check(level, LEVEL_ID, quiet='--check' in sys.argv)
            if not (e.endswith(stricter[0]) or (e.endswith(stricter[1]) and '_fH' in e))]
    errs += [f'furniture: {e}' for e in furniture.check(level)]
    n = len(level['rooms'])
    if not 40 <= n <= 50:
        errs.append(f'room count {n} is outside 40..50')
    text = json.dumps(level, indent=2, ensure_ascii=False) + '\n'
    if errs:
        print('SELF-CHECK FAILED:')
        for e in errs:
            print('  -', e)
        sys.exit(1)
    manifest = json.dumps(furniture.manifest(level), indent=2, ensure_ascii=False) + '\n'
    if '--check' in sys.argv:
        same = LEVEL_PATH.exists() and LEVEL_PATH.read_text(encoding='utf-8') == text
        print(f'{LEVEL_PATH.relative_to(ROOT)} {"matches" if same else "DIFFERS from"} the generator output')
        msame = furniture.MANIFEST.exists() and furniture.MANIFEST.read_text(encoding='utf-8') == manifest
        print(f'{furniture.MANIFEST.relative_to(ROOT)} {"matches" if msame else "DIFFERS from"} the generator output')
        sys.exit(0 if same and msame else 1)
    G.print_summary(level)
    print(f'rooms {n}, connections {len(level["connections"])}, cuts {len(level["cuts"])}, zones {len(level["zones"])}')
    LEVEL_PATH.write_text(text, encoding='utf-8')
    print(f'wrote {LEVEL_PATH.relative_to(ROOT)}')
    furniture.MANIFEST.write_text(manifest, encoding='utf-8')     # the art line's furniture manifest (never hand-edit)
    print(f'wrote {furniture.MANIFEST.relative_to(ROOT)}')


if __name__ == '__main__':
    main()
