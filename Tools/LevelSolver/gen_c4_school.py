#!/usr/bin/env python3
"""Generates Assets/_Project/Data/Levels/Level_C4_School.json, the chapter-4 skeleton (stage 3 part 1).
Design: Documentation/GDD/c4/Level_C4_School_v0.2_Master.md. Deterministic: same output bytes on every run.

The JSON is exactly this script's output. Zone designers change the parameters below (or add their zone's interior in
`zone_interiors`), re-run, and re-check with `trace_c4_school.py`. Positions on the light trunk are *derived* from a few
parameters by following the sun ray (function `trunk`), so moving one trunk opening moves every opening below it.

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

# ------------------------------------------------------------------ building constants
T = 0.25                    # wall / slab thickness
PITCH = 4.0                 # storey pitch
H = 3.5                     # interior height, storeys 1-4
H5 = 4.0                    # interior height, storey 5 (top floor: room for the one-way ledge door and a longer beam)
BAY = 8.5                   # classroom pitch (8 m interior + 2 walls)
CLASS = 8.0                 # classroom interior width / depth
BAYS = [0.0, 8.5, 17.0, 25.5]   # classroom centres x (bay 0 .. bay 3)
BLOCK_W, BLOCK_E = -4.25, 29.75  # outer x extent of the south block (bays 0-3)
GAL_Z, GAL_D = 6.0, 3.0     # gallery (外廊) centre z and interior depth: outer z [4.25, 7.75]
CORE_X = -6.5               # west core (shaft + anterooms) centre x: outer x [-8.75, -4.25]
SUN = (0.5, -1.0, 0.5)      # afternoon sun: per metre of drop the light goes 0.5 m east and 0.5 m north


def Y(storey):
    return PITCH * (storey - 1)


def HT(storey):
    return H5 if storey == 5 else H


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


# ------------------------------------------------------------------ JSON helpers
def V(x=0.0, y=0.0, z=0.0):
    return {'x': round(float(x), 6), 'y': round(float(y), 6), 'z': round(float(z), 6)}


def R(v):
    return round(float(v), 6)


def door(sid, wall, offset=0.0, kind='Fixed', **extra):
    d = {'socketId': sid, 'wall': wall}
    if offset:
        d['offset'] = R(offset)
    d['kind'] = kind
    for k, v in extra.items():
        d[k] = R(v) if isinstance(v, float) else v
    return d


def window(wall, offset, elevation, width, height):
    return {'wall': wall, 'offset': R(offset), 'elevation': R(elevation), 'width': R(width), 'height': R(height)}


def S(room, tag):
    return f'Socket_{room}_{tag}'


ROOM_PREFIX = 'Room_'


def RID(short):
    return ROOM_PREFIX + short


class Level:
    def __init__(self):
        self.rooms = {}
        self.order = []
        self.connections = []
        self.cuts = []

    def room(self, short, pos, size, *, t=T, ceiling=True, gravity=None, rotation=None):
        r = {'roomId': RID(short), 'position': V(*pos), 'size': V(*size), 'wallThickness': t, 'ceiling': ceiling}
        if gravity:
            r['gravity'] = V(*gravity)
        if rotation:
            r['rotation'] = rotation
        r['doors'] = []
        r['windows'] = []
        r['apertures'] = []
        r['fixtures'] = []
        self.rooms[short] = r
        self.order.append(short)
        return r

    def add_door(self, short, d):
        self.rooms[short]['doors'].append(d)
        return d['socketId']

    def link(self, a, b):
        self.connections.append({'a': a, 'b': b})

    def doorway(self, ra, wa, oa, rb, wb, ob, tag_a='o', tag_b='o', **extra):
        """X1 always-open doorway between two touching rooms of one zone (a cuts pair with open:true)."""
        a = self.add_door(ra, door(S(ra, tag_a), wa, oa, 'Cut', **extra))
        b = self.add_door(rb, door(S(rb, tag_b), wb, ob, 'Cut', **extra))
        self.cuts.append({'a': a, 'b': b, 'open': True})

    def fixed_pair(self, ra, wa, oa, rb, wb, ob, tag_a, tag_b, connect=True, extra_a=None, extra_b=None):
        a = self.add_door(ra, door(S(ra, tag_a), wa, oa, 'Fixed', **(extra_a or {})))
        b = self.add_door(rb, door(S(rb, tag_b), wb, ob, 'Fixed', **(extra_b or {})))
        if connect:
            self.link(a, b)
        return a, b

    def dump(self):
        out = []
        for short in self.order:
            r = dict(self.rooms[short])
            for k in ('windows', 'apertures', 'fixtures'):
                if not r[k]:
                    del r[k]
            out.append(r)
        return out


def split_window(wall_len, center, width, avoid, gap=0.25):
    """Pieces of a window (centre, width) on a wall, cut around door spans `avoid` [(lo, hi)] (frames included)."""
    lo, hi = center - width / 2, center + width / 2
    pieces = [(lo, hi)]
    for a, b in avoid:
        nxt = []
        for p, q in pieces:
            if b + gap <= p or a - gap >= q:
                nxt.append((p, q))
                continue
            if a - gap - 0.1 > p + 0.6:
                nxt.append((p, a - gap - 0.1))
            if b + gap + 0.1 < q - 0.6:
                nxt.append((b + gap + 0.1, q))
        pieces = nxt
    return [((p + q) / 2, q - p) for p, q in pieces]


# ------------------------------------------------------------------ the building
ZONES = [  # JSON order = progress-lamp order (light order first; D never receives light)
    ('A', ['501', '502', '503', '504', 'G5', 'T5']),
    ('B', ['401', '402', '403', '404', 'G4', 'T4']),
    ('E', ['301', '302', '303', '304', 'G3', 'T3', 'BR3', 'N3G', 'N301', 'N302']),
    ('C', ['LT', 'LT1', 'LT2', '201', '202', '203', 'G2']),
    ('L', ['LOBBY', '101', '102', '103', 'G1', 'GATE']),
    ('D', ['SHAFT', 'Q1', 'Q2', 'Q3', 'Q4', 'Q5']),
]

# Display names (Chinese / English) for the master doc, the diagrams and later nameKeys (not written to the JSON yet:
# nameKeys must exist in Resources/UiStrings.json with CJK font coverage, which is the UI line's job).
DISPLAY = {
    '501': ('五(1)班', 'Class 5-1'), '502': ('五(2)班', 'Class 5-2'), '503': ('五(3)班', 'Class 5-3'),
    '504': ('杂物间', 'Storeroom'), 'G5': ('五楼外廊', '5F Gallery'), 'T5': ('五楼卫生间', '5F Washroom'),
    '401': ('准备室', 'Prep Room'), '402': ('化学实验室', 'Chemistry Lab'), '403': ('落点间', 'Landing Room'),
    '404': ('仪器室', 'Instrument Room'), 'G4': ('四楼外廊', '4F Gallery'), 'T4': ('四楼卫生间', '4F Washroom'),
    '301': ('三(1)班', 'Class 3-1'), '302': ('三(2)班', 'Class 3-2'), '303': ('三(3)班', 'Class 3-3'),
    '304': ('锁着的教室', 'Locked Classroom'), 'G3': ('三楼外廊', '3F Gallery'), 'T3': ('三楼卫生间', '3F Washroom'),
    'BR3': ('连廊', 'Skybridge'), 'N3G': ('北楼外廊', 'North Gallery'), 'N301': ('生物实验室', 'Biology Lab'),
    'N302': ('标本室', 'Specimen Room'),
    'LT': ('阶梯教室', 'Lecture Theatre'), 'LT1': ('器材室', 'Equipment Room'), 'LT2': ('放映室', 'Projection Room'),
    '201': ('二(1)班', 'Class 2-1'), '202': ('二(2)班', 'Class 2-2'), '203': ('二(3)班', 'Class 2-3'),
    'G2': ('二楼外廊', '2F Gallery'),
    'LOBBY': ('大厅', 'Main Hall'), '101': ('传达室', 'Porter\'s Room'), '102': ('一(1)班', 'Class 1-1'),
    '103': ('一(2)班', 'Class 1-2'), 'G1': ('一楼外廊', '1F Gallery'), 'GATE': ('门廊', 'Porch'),
    'SHAFT': ('竖井', 'Shaft'), 'Q1': ('一楼前室', '1F Landing'), 'Q2': ('二楼前室', '2F Landing'),
    'Q3': ('三楼前室', '3F Landing'), 'Q4': ('四楼前室', '4F Landing'), 'Q5': ('五楼前室', '5F Landing'),
}
ZONE_NAMES = {
    'A': ('五楼', '5th Floor'), 'B': ('四楼实验室', '4th Floor Labs'), 'E': ('三楼与北楼', '3rd Floor & North Wing'),
    'C': ('阶梯教室', 'Lecture Theatre'), 'L': ('大厅', 'Main Hall'), 'D': ('竖井', 'Shaft'),
}

CLASS_DOOR_X = -2.5         # classroom north-wall doorway (local x): front door by the blackboard
HIGH_WIN = (2.0, 2.4)       # classroom corridor-side high window (offset, width); sill 2.2


def build():
    L = Level()
    tr = trunk()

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
        gx = (BLOCK_W + BLOCK_E) / 2
        glen = BLOCK_E - BLOCK_W - 2 * T
        g = L.room(f'G{k}', (gx, y, GAL_Z), (glen, h, GAL_D))
        # classroom doorways (open) - per-zone exceptions are the zone designers' (see zone_interiors)
        for i in range(n_bays):
            short = f'{k}0{i + 1}'
            if short in LOCKED:
                L.fixed_pair(short, 'North', CLASS_DOOR_X, f'G{k}', 'South', BAYS[i] + CLASS_DOOR_X - gx,
                             'n', f's{i + 1}', connect=False)
            else:
                L.doorway(short, 'North', CLASS_DOOR_X, f'G{k}', 'South', BAYS[i] + CLASS_DOOR_X - gx,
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
        # Shaft door: north wall, lying on its side ('up' East) so its sill is 0.2 m above the shaft's floor (west wall).
        a = L.add_door('SHAFT', door(S('SHAFT', f'q{k}'), 'North', -0.7, 'Fixed', elevation=qy + 0.15, up='East'))
        b = L.add_door(f'Q{k}', door(S(f'Q{k}', 's'), 'South', -0.75, 'Fixed'))
        L.link(a, b)
        # Cross-zone link to the storey's gallery (Fixed: the only legal kind across zones).
        ga = {'elevation': 1.5} if k == 5 else None
        L.fixed_pair(f'Q{k}', 'East', 0.0, f'G{k}', 'West', 0.0, 'e', 'w', extra_b=ga)

    # ---------------- trunk openings
    sky = tr['sky']
    L.rooms['502']['apertures'].append({'id': 'Sky_502', 'wall': 'Ceiling', 'offset': R(sky[0] - BAYS[1]),
                                        'offsetZ': R(sky[2]), 'size': GRILLE})
    L.add_door('502', door(S('502', 'fH'), 'East', FOLD_Z, 'Fold', elevation=FOLD_E))
    L.add_door('503', door(S('503', 'fH'), 'West', FOLD_Z, 'Fold', elevation=FOLD_E))
    L.link(S('502', 'fH'), S('503', 'fH'))          # STUB A1: the trunk fold, pre-folded (A's cap = 1)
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
    L.link(S('403', 'rF'), S('404', 'rC'))          # STUB B1: the trunk link, pre-connected
    for rid, key, wall, base in (('404', 'gap404', 'Floor', BAYS[3]), ('304', 'gap304t', 'Ceiling', BAYS[3]),
                                 ('304', 'gap304b', 'Floor', BAYS[3])):
        p = tr[key]
        L.rooms[rid]['apertures'].append({'id': f'Gap_{rid}{"T" if wall == "Ceiling" else "B"}', 'wall': wall,
                                          'offset': R(p[0] - base), 'offsetZ': R(p[2]), 'size': GRILLE})

    # ---------------- the cube (lecture theatre, zone C) + its projection bay
    cube = L.room('LT', (CUBE_X, CUBE_Y, CUBE_Z), (CUBE_S, CUBE_S, CUBE_S), t=CUBE_T,
                  rotation={'allowedAxes': ['X', 'Z'], 'safetyMargin': 0.4})        # STUB C1: starts threading (pose 0)
    ct, ce = tr['cube_top'], tr['cube_exit']
    cube['apertures'].append({'id': 'Hole_LTT', 'wall': 'Ceiling', 'offset': R(ct[0] - CUBE_X), 'offsetZ': R(ct[2] - CUBE_Z),
                              'size': GRILLE})
    cube['apertures'].append({'id': 'Hole_LTE', 'wall': 'East', 'offset': R(ce[2] - CUBE_Z), 'elevation': R(ce[1] - CUBE_Y),
                              'size': GRILLE})
    # Stub door: north wall at the 2F level, to the 2F gallery (a high door in pose 0; C designs the real set).
    L.fixed_pair('LT', 'North', 0.0, 'G2', 'South', CUBE_X - (BLOCK_W + BLOCK_E) / 2, 'n', 'lt',
                 extra_a={'elevation': 4.1})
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
                            'powers': [S('LOBBY', 'x'), S('GATE', 'n')]})
    gate = L.room('GATE', (lx, 0.0, -6.5), (8.0, H, 4.0))
    gate['windows'].append(window('South', 0.0, 0.9, 5.0, 2.0))
    L.fixed_pair('LOBBY', 'South', 0.0, 'GATE', 'North', 0.0, 'x', 'n', extra_a={'powered': False},
                 extra_b={'powered': False})

    # ---------------- gallery outer windows (外廊 parapet + openings), cut around doors on the same wall
    for k in range(1, 6):
        g = L.rooms[f'G{k}']
        h = HT(k)
        glen = g['size']['x']
        avoid = [(d.get('offset', 0) - 1.25, d.get('offset', 0) + 1.25) for d in g['doors'] if d['wall'] == 'North']
        for bx in BAYS:
            c0 = bx - (BLOCK_W + BLOCK_E) / 2
            for c, w in split_window(glen, c0, 7.0, avoid):
                g['windows'].append(window('North', c, 1.1, w, h - 1.4))

    # ---------------- bridge (连廊) and the north block's third floor (zone E)
    y3 = Y(3)
    br_x = 6.5
    br = L.room('BR3', (br_x, y3, 13.75), (3.0, H, 11.5))
    br['windows'].append(window('West', 0.0, 1.0, 10.0, 1.9))
    br['windows'].append(window('East', 0.0, 1.0, 10.0, 1.9))
    ngx = (4.25 + 29.75) / 2
    ng = L.room('N3G', (ngx, y3, 21.5), (25.0, H, 3.0))
    n1 = L.room('N301', (17.0, y3, 27.5), (8.0, H, 8.0))
    n2 = L.room('N302', (25.5, y3, 27.5), (8.0, H, 8.0))
    for n in (n1, n2):
        n['windows'].append(window('North', 0.0, 0.9, 5.0, 2.0))
        n['windows'].append(window('South', HIGH_WIN[0], 2.2, HIGH_WIN[1], 0.9))
    L.doorway('G3', 'North', br_x - (BLOCK_W + BLOCK_E) / 2, 'BR3', 'South', 0.0, tag_a='br', tag_b='s')
    L.doorway('BR3', 'North', 0.0, 'N3G', 'South', br_x - ngx, tag_a='n', tag_b='br')
    L.doorway('N301', 'South', CLASS_DOOR_X, 'N3G', 'North', 17.0 + CLASS_DOOR_X - ngx, tag_a='s', tag_b='n1')
    L.doorway('N302', 'South', CLASS_DOOR_X, 'N3G', 'North', 25.5 + CLASS_DOOR_X - ngx, tag_a='s', tag_b='n2')
    avoid = [(d.get('offset', 0) - 1.25, d.get('offset', 0) + 1.25) for d in ng['doors'] if d['wall'] == 'South']
    for c0 in (8.5 - ngx, 17.0 - ngx, 25.5 - ngx):
        for c, w in split_window(25.0, c0, 7.0, avoid):
            ng['windows'].append(window('South', c, 1.1, w, 2.1))

    # ---------------- G3 now has its bridge doorway: re-cut its windows
    g3 = L.rooms['G3']
    g3['windows'] = [w for w in g3['windows'] if w['wall'] != 'North']
    avoid = [(d.get('offset', 0) - 1.25, d.get('offset', 0) + 1.25) for d in g3['doors'] if d['wall'] == 'North']
    for bx in BAYS:
        for c, w in split_window(33.5, bx - (BLOCK_W + BLOCK_E) / 2, 7.0, avoid):
            g3['windows'].append(window('North', c, 1.1, w, H - 1.4))

    # ---------------- zones, checkpoints, lamps, goal, spawn
    def cp(cid, room, cx, cz, sx=3.0, sz=2.5, yaw=0):
        return {'id': cid, 'roomId': RID(room), 'center': V(cx, 0, cz), 'size': V(sx, 2.5, sz), 'spawn': V(cx, 0, cz),
                'yaw': yaw}
    gx = (BLOCK_W + BLOCK_E) / 2
    land = (cut_x, cut_z)                                   # where a player dropping through the 503 cut lands in 403
    checkpoints = {
        'A': [cp('cp_a', '501', 0.0, -2.0)],
        'B': [cp('cp_b', '403', land[0], land[1], 2.4, 2.2)],
        'E': [cp('cp_e', 'G3', -1.75 - gx, 0.0)],
        'C': [cp('cp_c', 'G2', 26.75 - gx, 0.0, yaw=180)],
        'L': [cp('cp_l', 'LOBBY', -4.0, 5.5, yaw=90)],
        'D': [cp('cp_d', 'Q4', 0.5, 0.0, 2.5, 2.0, yaw=90)],
    }
    zones = [{'id': z, 'rooms': [RID(r) for r in rooms], 'maxActiveFolds': 1, 'checkpoints': checkpoints[z]}
             for z, rooms in ZONES]
    lamps = [{'roomId': RID(f'Q{k}'), 'face': 'West', 'center': V(-2.0, 2.6, 0.0)} for k in range(1, 6)]
    lamps.append({'roomId': RID('LOBBY'), 'face': 'South', 'center': V(0.0, 3.2, -ld / 2)})

    level = {
        'levelId': LEVEL_ID,
        'sun': {'direction': V(*SUN), 'occlusion': True},
        'playerSpawn': {'position': V(0.0, Y(5), -2.0), 'yawDegrees': 0},
        'abilities': {'scan': True, 'rotate': True, 'connect': True, 'fold': True, 'cut': True},
        'hints': [{'on': 'LevelStart', 'show': 'Scan'}],
        'objectTraversal': False,
        'culling': True,
        'maxActiveFolds': 1,
        'objects': [],
        'signs': [],
        'rooms': L.dump(),
        'connections': L.connections,
        'cuts': L.cuts,
        'goal': {'roomId': RID('GATE'), 'center': V(0, 0, 0), 'size': V(2.0, 2.0, 2.0)},
        'zones': zones,
        'progressLamps': lamps,
    }
    return level, tr


# Rooms whose corridor door is locked in the skeleton (a sealed Fixed pair). Zone designers own this list.
LOCKED = {'503', '304'}


def main():
    import gen_c4_scale_sandbox as G
    level, tr = build()
    # The scale sandbox's self-check adds two rules of its own design that LevelLayout does not have: cross-zone fixed
    # links PlayerOnly even without objectTraversal (C# requires it only with objectTraversal, which is off here), and
    # no Fold in the initial connections (C# allows initial folds up to the zone cap; the trunk fold is a stub).
    stricter = ('is not PlayerOnly on both ends', 'Cut/Fold in initial connections')
    errs = [e for e in G.self_check(level, LEVEL_ID, quiet='--check' in sys.argv)
            if not (e.endswith(stricter[0]) or (e.endswith(stricter[1]) and '_fH' in e))]
    n = len(level['rooms'])
    if not 40 <= n <= 50:
        errs.append(f'room count {n} is outside 40..50')
    text = json.dumps(level, indent=2, ensure_ascii=False) + '\n'
    if errs:
        print('SELF-CHECK FAILED:')
        for e in errs:
            print('  -', e)
        sys.exit(1)
    if '--check' in sys.argv:
        same = LEVEL_PATH.exists() and LEVEL_PATH.read_text(encoding='utf-8') == text
        print(f'{LEVEL_PATH.relative_to(ROOT)} {"matches" if same else "DIFFERS from"} the generator output')
        sys.exit(0 if same else 1)
    G.print_summary(level)
    print(f'rooms {n}, connections {len(level["connections"])}, cuts {len(level["cuts"])}, zones {len(level["zones"])}')
    LEVEL_PATH.write_text(text, encoding='utf-8')
    print(f'wrote {LEVEL_PATH.relative_to(ROOT)}')


if __name__ == '__main__':
    main()
