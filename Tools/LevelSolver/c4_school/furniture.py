#!/usr/bin/env python3
"""School furniture of Level_C4_School (课桌椅 / 讲台 / 讲桌 / 实验桌 / 柜子): solid Block fixtures with a visual kind.

Design note: Documentation/GDD/c4/Furniture_v0.1.md (vocabulary, boxes, which face is the front, per-room plan, the
safety argument per puzzle room). Manifest for the art line: Documentation/GDD/c4/Furniture_v0.1.json, written by
gen_c4_school.py together with the level JSON (and compared by --check), so it cannot drift; per room: board wall,
back wall, motto, slogan, items (id, look, facing, centre, size).

Mechanism. `FixtureLayout.look` is a closed runtime list (bench / crates / plant / shelf) that this pass must not
extend (shared runtime code). So, like the school compiler's `Board_*` display boards, the furniture kind is the
**id prefix**: `<Look>_<room>_<F><nn>`, F = the facing letter (N / E / S / W, see FACING), nn = 01, 02, ... in
placement order. The Block is the gameplay collider (BoxCollider); the art line draws the look inside its box.

The generator (gen_c4_school.build) calls `apply(L, checkpoints, spawn)` after the zone modules and the interface
links, before the level dict is assembled. Placement is static (room plans below); every candidate item that meets a
keep-out volume is dropped, deterministically:
  * every wall door (any kind, any sill): its span along the wall +- DOOR_SIDE, DOOR_DEPTH into the room, full height
    (walk-through volume, arrival exit box, the step from the sill);
  * every floor / ceiling hatch and every aperture: its rectangle + HATCH_MARGIN, full height (beam column, landing);
  * every checkpoint box of the room (whole box, full height) and the player spawn +- 0.8 m;
  * items taller than a window's sill - 0.05: WINDOW_DEPTH in front of it (sight lines through glass stay open);
  * the per-room extra keep-outs of PLANS (box tracks, beam columns, panel approaches; reasons in the doc).
`check(level)` (run by gen_c4_school.main and tests/test_c4_furniture.py) re-checks on the final JSON: inside the room,
no keep-out hit, no overlap between items or with other fixtures / boxes, floor walking connects every floor-level
door, checkpoint spawn and the listed route targets of the room (capsule radius 0.35, steps <= 0.3 m), and the beam in
every traced state stays >= BEAM_CLEARANCE from every item (BEAM_CLEARANCE is checked in tests, where the tracer runs).
"""
import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent.parent
MANIFEST = ROOT / 'Documentation/GDD/c4/Furniture_v0.1.json'

DOOR_SIDE, DOOR_DEPTH = 0.35, 1.5
HATCH_MARGIN = 0.5
WINDOW_DEPTH = 0.8
SPAWN_CLEAR = 0.8
BEAM_CLEARANCE = 0.3
RADIUS, STEP = 0.35, 0.3          # player capsule radius, highest step walked onto without a jump
CAPSULE_H = 1.8

# Vocabulary: look -> (along the facing direction, height, across), metres. Front = the side the user faces / is faced
# from: desks and benches face the board (front = desk side, stools behind); the lectern's front faces the class;
# podium, cabinets and stacks: front = the open side, away from the wall they stand against.
LOOKS = {
    'SchoolDesk':    (0.8, 0.75, 1.2),   # 双人课桌 (1.2 x 0.5 top, 0.75) + two stools tucked half under it, one unit
    'SchoolPodium':  (1.2, 0.2, 4.0),    # 讲台: a 0.2 m step in front of the board (width per room)
    'SchoolLectern': (0.6, 0.9, 1.2),    # 讲桌: stands on the podium (y 0.2 .. 1.1)
    'LabBench':      (1.2, 0.85, 2.4),   # 实验桌: double-sided bench with a sink, stools tucked under
    'SchoolCabinet': (0.5, 2.0, 2.0),    # 器材柜 / 标本柜 / 书柜: tall, not climbable from the floor (width per item)
    'DeskStack':     (0.8, 1.5, 1.2),    # 叠放的课桌 (stools upside down on top): pushed aside, not climbable
}
FACING = {'West': 'W', 'East': 'E', 'North': 'N', 'South': 'S'}
OPPOSITE = {'West': 'East', 'East': 'West', 'North': 'South', 'South': 'North'}
MOTTO = '止于至善'

# Classroom rows (distance d from the board wall; v across the room, along the board wall).
DESK_ROWS = [(2.4 + i, 3.2 + i) for i in range(5)]
DESK_COLS = (-2.3, 0.0, 2.3)
LAB_ROWS = [(3.0, 4.2), (5.3, 6.5)]
LAB_COLS = (-2.0, 2.0)

# Per-room plans. kind: classroom | lab | storeroom | prep | specimen. board: front wall (blackboard + motto) or None;
# back: wall of the 黑板报 / banner (None = banner wherever the art line finds room, see the doc). slogan: the back
# board / banner text. keepout: extra room-local AABBs ((x0, x1), (z0, z1)), full height. targets: room-local floor
# points the walk check must connect to the doors (besides doors / spawns). Rooms not listed get no furniture.
PLANS = {
    '501': dict(kind='classroom', board='West', back='East', slogan='距离高考还有100天'),
    '502': dict(kind='classroom', board='West', back=None, slogan='好好学习 天天向上',
                keepout=[((1.9, 4.0), (-4.0, 4.0)),           # east strip: fold panel fH, partition cut, low fold
                         ((0.5, 4.0), (-4.0, 1.0))],          # no desk top within a 3.5 m jump of the high panel fH
                targets=[(3.0, 1.5), (2.0, -3.0)]),
    '503': dict(kind='exhibition', board='East', back='West', slogan='科技节作品展',
                keepout=[((-4.0, 2.8), (-4.0, 4.0))],         # all but the east strip: beam, cut, gaze from G5
                targets=[(-2.2, -1.0), (2.0, -3.0)]),
    '504': dict(kind='storeroom', board=None, back=None, slogan='请勿堆放杂物'),
    '102': dict(kind='classroom', board='West', back='East', slogan='讲文明 懂礼貌'),
    '103': dict(kind='classroom', board='West', back='East', slogan='我爱我班'),
    '201': dict(kind='classroom', board='West', back='East', slogan='团结 紧张 严肃 活泼'),
    '202': dict(kind='classroom', board='West', back='East', slogan='宝剑锋从磨砺出 梅花香自苦寒来'),
    '203': dict(kind='classroom', board='West', back='East', slogan='少年强则国强'),
    '301': dict(kind='classroom', board='West', back='East', slogan='今日事 今日毕'),
    '302': dict(kind='classroom', board='West', back='East', slogan='静'),
    '303': dict(kind='classroom', board='West', back='East', slogan='书山有路勤为径 学海无涯苦作舟'),
    '304': dict(kind='classroom', board='West', back='East', slogan='天道酬勤',
                keepout=[((-0.6, 4.0), (-4.0, 4.0))],         # box Box_E304 (all pushes), beam column, red door
                targets=[(2.4375, -2.6), (-0.2, 1.375)]),
    '401': dict(kind='prep', board=None, back=None, slogan='实验前请预习',
                targets=[(0.6, -1.5)]),                       # where the player pushes Box_B401 into the alcove
    '402': dict(kind='lab', board='West', back='East', slogan='实验室安全守则', podium=(-3.6, 0.0),
                lab_rows=[(2.6, 3.8), (5.3, 6.5)]),
    '403': dict(kind='lab', board='East', back='West', slogan='实践出真知', podium=(-3.6, 0.0),
                targets=[(-2.75, -1.6)]),                     # landing under the 503 floor cut
    '404': dict(kind='prep', board=None, back=None, slogan='仪器轻拿轻放',
                targets=[(-2.75, -1.85), (1.2, -0.4)]),        # west of Box_B404 (on the curb), north of the track
    'N301': dict(kind='lab', board='West', back='East', slogan='珍爱生命'),
    'N302': dict(kind='specimen', board=None, back=None, slogan='标本请勿触摸'),
}


def _sixth_floor_plans():
    """601 (a classroom, blackboard east, front door north-east) and the three twins of zone S (identical in their own
    frame: blackboard on the left of the entry, desks; nothing within the box track along the window wall)."""
    from . import sixth_floor as SIX

    def rot_box(short, x, z):
        pts = [SIX.twin_point(short, a, b) for a in x for b in z]
        return ((min(p[0] for p in pts), max(p[0] for p in pts)), (min(p[1] for p in pts), max(p[1] for p in pts)))

    plans = {'601': dict(kind='classroom', board='East', back='West', slogan='更上一层楼')}
    for short in SIX.TWINS:
        plans[short] = dict(kind='classroom', board=SIX.twin_wall(short, 'West'), back=SIX.twin_wall(short, 'East'),
                            slogan='光阴似箭', keepout=[rot_box(short, (-4.0, 4.0), (-4.0, -2.2))])
    return plans


PLANS.update(_sixth_floor_plans())

# Extra items (look, facing wall, (x0, x1), (z0, z1), y0) for the non-generic rooms (room-local, before keep-outs).
EXTRA = {
    '503': [('DeskStack', 'West', (3.45, 4.0), (2.3, 3.5), 0.0)],
    '504': [('DeskStack', 'East', (-4.0, -3.2), z, 0.0) for z in ((-3.8, -2.6), (-2.5, -1.3), (-1.2, 0.0), (0.1, 1.3))]
           + [('DeskStack', 'South', x, (3.2, 4.0), 0.0) for x in ((0.5, 1.7), (1.8, 3.0))],
    '401': [('SchoolCabinet', 'West', (3.5, 4.0), (-3.15, -0.6), 0.0)],
    '404': [('SchoolCabinet', 'West', (3.5, 4.0), (-3.15, -1.05), 0.0),
            ('SchoolCabinet', 'West', (3.5, 4.0), (-0.95, 1.15), 0.0)],
    '403': [('SchoolCabinet', 'East', (-4.0, -3.5), (0.3, 2.4), 0.0)],
    'N302': [('SchoolCabinet', 'East', (-4.0, -3.5), (-2.3, 0.6), 0.0),
             ('SchoolCabinet', 'East', (-4.0, -3.5), (0.7, 3.6), 0.0),
             ('SchoolCabinet', 'West', (3.5, 4.0), (-2.3, 0.6), 0.0),
             ('SchoolCabinet', 'West', (3.5, 4.0), (0.7, 3.6), 0.0),
             ('LabBench', 'South', (-1.2, 1.2), (-0.6, 0.6), 0.0)],
}

def frame(room, wall, d0, d1, v0, v1):
    """Room-local x / z ranges of a strip at distance d0..d1 from `wall` (inner face), v0..v1 along it."""
    hx, hz = room['size']['x'] / 2, room['size']['z'] / 2
    if wall == 'West':
        return (-hx + d0, -hx + d1), (v0, v1)
    if wall == 'East':
        return (hx - d1, hx - d0), (v0, v1)
    if wall == 'South':
        return (v0, v1), (-hz + d0, -hz + d1)
    return (v0, v1), (hz - d1, hz - d0)


def plan_items(short, room):
    """Candidate items (look, facing wall, x-range, z-range, y0) before keep-outs."""
    p = PLANS[short]
    items = []
    board = p.get('board')
    if board:
        pv = p.get('podium', (-2.0, 2.0))
        x, z = frame(room, board, 0.0, LOOKS['SchoolPodium'][0], *pv)
        items.append(('SchoolPodium', OPPOSITE[board], x, z, 0.0))
        mid = (pv[0] + pv[1]) / 2
        x, z = frame(room, board, 0.5, 1.1, mid - 0.6, mid + 0.6)
        items.append(('SchoolLectern', OPPOSITE[board], x, z, LOOKS['SchoolPodium'][1]))
    if p['kind'] == 'classroom':
        for d0, d1 in DESK_ROWS:
            for v in DESK_COLS:
                x, z = frame(room, board, d0, d1, v - 0.6, v + 0.6)
                items.append(('SchoolDesk', board, x, z, 0.0))
    if p['kind'] == 'lab':
        for d0, d1 in p.get('lab_rows', LAB_ROWS):
            for v in LAB_COLS:
                x, z = frame(room, board, d0, d1, v - 1.2, v + 1.2)
                items.append(('LabBench', board, x, z, 0.0))
    items += EXTRA.get(short, [])
    return items


def keepouts(short, room, checkpoints, spawn, height):
    """[(name, x-range, z-range, min item top that the keep-out applies to)] in room-local metres."""
    hx, hz, H = room['size']['x'] / 2, room['size']['z'] / 2, room['size']['y']
    out = []
    for d in room['doors']:
        wall, w = d['wall'], d.get('width', 2.2)
        if wall in ('Floor', 'Ceiling'):
            cx, cz, m = d.get('offset', 0.0), d.get('offsetZ', 0.0), w / 2 + HATCH_MARGIN
            out.append((d['socketId'], (cx - m, cx + m), (cz - m, cz + m), 0.0))
            continue
        off, m = d.get('offset', 0.0), w / 2 + DOOR_SIDE
        x, z = frame(room, wall, 0.0, DOOR_DEPTH, off - m, off + m)
        out.append((d['socketId'], x, z, 0.0))
    for a in room.get('apertures', []):
        if a['wall'] in ('Floor', 'Ceiling'):
            cx, cz, m = a.get('offset', 0.0), a.get('offsetZ', 0.0), a.get('size', 1.2) / 2 + HATCH_MARGIN
            out.append((a['id'], (cx - m, cx + m), (cz - m, cz + m), 0.0))
    for w in room.get('windows', []):
        x, z = frame(room, w['wall'], 0.0, WINDOW_DEPTH, w['offset'] - w['width'] / 2 - 0.1,
                     w['offset'] + w['width'] / 2 + 0.1)
        out.append((f"window {w['wall']} {w['offset']}", x, z, w['elevation'] - 0.05))
    for f in room.get('fixtures', []):
        if f.get('type') == 'Sensor':
            c, m = f['center'], 0.6
            out.append((f['id'], (c['x'] - m, c['x'] + m), (c['z'] - m, c['z'] + m), 0.0))
    for cp in checkpoints:
        c, s = cp['center'], cp['size']
        out.append((cp['id'], (c['x'] - s['x'] / 2, c['x'] + s['x'] / 2), (c['z'] - s['z'] / 2, c['z'] + s['z'] / 2), 0.0))
    if spawn is not None:
        out.append(('spawn', (spawn[0] - SPAWN_CLEAR, spawn[0] + SPAWN_CLEAR),
                    (spawn[1] - SPAWN_CLEAR, spawn[1] + SPAWN_CLEAR), 0.0))
    for i, (x, z) in enumerate(PLANS.get(short, {}).get('keepout', [])):
        out.append((f'plan keep-out {i + 1}', x, z, 0.0))
    return out


def _overlap(a, b):
    return a[0] < b[1] - 1e-9 and b[0] < a[1] - 1e-9


def place(short, room, checkpoints, spawn):
    """(kept fixtures, dropped [(id-less description, reason)]) for one room."""
    kept, dropped = [], []
    ko = keepouts(short, room, checkpoints, spawn, room['size']['y'])
    counters = {}
    for look, facing, x, z, y0 in plan_items(short, room):
        h = LOOKS[look][1]
        hit = next((name for name, kx, kz, top in ko if h + y0 > top and _overlap(x, kx) and _overlap(z, kz)), None)
        if hit:
            dropped.append((look, (round(x[0], 3), round(x[1], 3)), (round(z[0], 3), round(z[1], 3)), hit))
            continue
        key = (look, facing)
        counters[key] = counters.get(key, 0) + 1
        fid = f'{look}_{short}_{FACING[facing]}{counters[key]:02d}'
        kept.append({'id': fid, 'type': 'Block',
                     'center': {'x': round((x[0] + x[1]) / 2, 6), 'y': round(y0 + h / 2, 6), 'z': round((z[0] + z[1]) / 2, 6)},
                     'size': {'x': round(x[1] - x[0], 6), 'y': round(h, 6), 'z': round(z[1] - z[0], 6)}})
    return kept, dropped


def apply(L, checkpoints, spawn):
    """Add the furniture to the level under construction. checkpoints: {zone: [cp dicts]}; spawn: (roomShort, x, z)
    room-local. Returns {room short: dropped list} (for the report)."""
    by_room = {}
    for cps in checkpoints.values():
        for cp in cps:
            by_room.setdefault(cp['roomId'][len('Room_'):], []).append(cp)
    report = {}
    for short in PLANS:
        if short not in L.rooms:
            continue
        room = L.rooms[short]
        sp = (spawn[1], spawn[2]) if spawn and spawn[0] == short else None
        kept, dropped = place(short, room, by_room.get(short, []), sp)
        room['fixtures'].extend(kept)
        report[short] = dropped
    return report


def is_furniture(fid):
    return fid.split('_', 1)[0] in LOOKS


# ------------------------------------------------------------------ checks on the final level JSON
def _room_items(room):
    return [f for f in room.get('fixtures', []) if f.get('type') == 'Block' and is_furniture(f['id'])]


def _aabb(f):
    c, s = f['center'], f['size']
    return [(c[k] - s[k] / 2, c[k] + s[k] / 2) for k in ('x', 'y', 'z')]


def solid_aabbs(level, room):
    """Room-local AABBs of every Block fixture, tray frame (approximated by its outer square) and box in the room."""
    out = []
    for f in room.get('fixtures', []):
        if f.get('type') == 'Block':
            out.append((f['id'], _aabb(f)))
        elif f.get('type') == 'Tray' and f.get('face') == 'Floor':
            c, inner, rim, depth = f['center'], f.get('inner', 1.6), f.get('rim', 0.2), f.get('depth', 0.6)
            m = inner / 2 + rim
            out.append((f['id'], [(c['x'] - m, c['x'] + m), (0.0, depth), (c['z'] - m, c['z'] + m)]))
    for o in level.get('objects', []):
        if o.get('roomId') == room['roomId']:
            p, s = o['position'], o.get('size', 1.0)
            out.append((o['id'], [(p['x'] - s / 2, p['x'] + s / 2), (0.0, s), (p['z'] - s / 2, p['z'] + s / 2)]))
    return out


def walk_components(level, room, step=0.05):
    """Floor cells a standing capsule can occupy (no solid with top > STEP and bottom < CAPSULE_H within RADIUS), and
    their 4-connected component labels. Returns (xs, zs, label grid (-1 = blocked))."""
    import numpy as np
    hx, hz = room['size']['x'] / 2 - RADIUS - 0.01, room['size']['z'] / 2 - RADIUS - 0.01
    xs = np.arange(-hx, hx + 1e-9, step)
    zs = np.arange(-hz, hz + 1e-9, step)
    free = np.ones((len(xs), len(zs)), bool)
    X, Z = np.meshgrid(xs, zs, indexing='ij')
    for _, (bx, by, bz) in solid_aabbs(level, room):
        if by[1] <= STEP + 1e-9 or by[0] >= CAPSULE_H:
            continue
        dx = np.maximum(np.maximum(bx[0] - X, X - bx[1]), 0.0)
        dz = np.maximum(np.maximum(bz[0] - Z, Z - bz[1]), 0.0)
        free &= (dx * dx + dz * dz) >= RADIUS * RADIUS
    label = -np.ones(free.shape, int)
    n = 0
    for i in range(len(xs)):
        for j in range(len(zs)):
            if free[i, j] and label[i, j] < 0:
                stack = [(i, j)]
                label[i, j] = n
                while stack:
                    a, b = stack.pop()
                    for c, d in ((a + 1, b), (a - 1, b), (a, b + 1), (a, b - 1)):
                        if 0 <= c < len(xs) and 0 <= d < len(zs) and free[c, d] and label[c, d] < 0:
                            label[c, d] = n
                            stack.append((c, d))
                n += 1
    return xs, zs, label


def walk_targets(level, short, room):
    """(name, x, z): a point 0.6 m in front of every floor-level wall door, every checkpoint spawn, the plan targets."""
    out = []
    for d in room['doors']:
        if d['wall'] in ('Floor', 'Ceiling') or d.get('elevation', 0.0) > STEP:
            continue
        off = d.get('offset', 0.0)
        x, z = frame(room, d['wall'], 0.6, 0.6, off, off)
        out.append((d['socketId'], x[0], z[0]))
    for zn in level.get('zones', []):
        for cp in zn.get('checkpoints', []):
            if cp['roomId'] == room['roomId']:
                out.append((cp['id'], cp['spawn']['x'], cp['spawn']['z']))
    for i, (x, z) in enumerate(PLANS.get(short, {}).get('targets', [])):
        out.append((f'target {i + 1}', x, z))
    return out


def check(level):
    """Errors (list of str) on the final level dict: placement rules + floor walking. (Beam clearance: tests.)"""
    import numpy as np
    errs = []
    spawn = level['playerSpawn']['position']
    rooms = {r['roomId'][len('Room_'):]: r for r in level['rooms']}
    for short, room in rooms.items():
        items = _room_items(room)
        if not items:
            continue
        if short not in PLANS:
            errs.append(f'{short}: furniture in a room without a plan')
        if room.get('rotation'):
            errs.append(f'{short}: furniture in a rotatable room')
        cps = [cp for z in level.get('zones', []) for cp in z.get('checkpoints', []) if cp['roomId'] == room['roomId']]
        rp = room['position']
        sp = None
        if abs(spawn['y'] - rp['y']) < 0.01 and abs(spawn['x'] - rp['x']) <= room['size']['x'] / 2 \
                and abs(spawn['z'] - rp['z']) <= room['size']['z'] / 2:
            sp = (spawn['x'] - rp['x'], spawn['z'] - rp['z'])
        ko = keepouts(short, dict(room, fixtures=[f for f in room.get('fixtures', []) if not is_furniture(f['id'])]),
                      cps, sp, room['size']['y'])
        hx, hy, hz = room['size']['x'] / 2, room['size']['y'], room['size']['z'] / 2
        for f in items:
            (x0, x1), (y0, y1), (z0, z1) = _aabb(f)
            if x0 < -hx - 1e-6 or x1 > hx + 1e-6 or z0 < -hz - 1e-6 or z1 > hz + 1e-6 or y0 < -1e-6 or y1 > hy:
                errs.append(f'{short}: {f["id"]} is not inside the room')
            for name, kx, kz, top in ko:
                if y1 > top and _overlap((x0, x1), kx) and _overlap((z0, z1), kz):
                    errs.append(f'{short}: {f["id"]} meets keep-out {name}')
        solids = solid_aabbs(level, room)
        for i, (na, a) in enumerate(solids):
            for nb, b in solids[i + 1:]:
                if not (is_furniture(na) or is_furniture(nb)):
                    continue
                if all(_overlap(a[k], b[k]) for k in range(3)):
                    errs.append(f'{short}: {na} overlaps {nb}')
        xs, zs, label = walk_components(level, room)
        comps = set()
        for name, x, z in walk_targets(level, short, room):
            i = int(np.argmin(np.abs(xs - x)))
            j = int(np.argmin(np.abs(zs - z)))
            if label[i, j] < 0:
                errs.append(f'{short}: walk target {name} ({x:.2f}, {z:.2f}) is blocked')
            else:
                comps.add(int(label[i, j]))
        if len(comps) > 1:
            errs.append(f'{short}: the floor-walk targets fall into {len(comps)} separate areas')
    return errs


# ------------------------------------------------------------------ manifest for the art line
def manifest(level):
    rooms = {r['roomId'][len('Room_'):]: r for r in level['rooms']}
    out = {'about': 'Generated by Tools/LevelSolver/gen_c4_school.py (c4_school/furniture.manifest) with Level_C4_School.json; '
                    'see Furniture_v0.1.md. Coordinates are room-local (origin = floor-top centre, x east, z north).',
           'motto': MOTTO, 'looks': {k: {'along': v[0], 'height': v[1], 'across': v[2]} for k, v in LOOKS.items()},
           'rooms': {}}
    for short, p in PLANS.items():
        room = rooms[short]
        items = []
        for f in _room_items(room):
            look, _, tail = f['id'].split('_', 2)
            items.append({'id': f['id'], 'look': look, 'faces': {v: k for k, v in FACING.items()}[tail[0]],
                          'center': f['center'], 'size': f['size']})
        out['rooms'][room['roomId']] = {'kind': p['kind'], 'boardWall': p.get('board'), 'backWall': p.get('back'),
                                        'motto': MOTTO if p.get('board') else None, 'slogan': p['slogan'], 'items': items}
    return out


def characters():
    """Distinct CJK characters used by the motto and the slogans (for the font subset)."""
    text = MOTTO + ''.join(p['slogan'] for p in PLANS.values())
    return ''.join(sorted({c for c in text if ord(c) > 0x2e80}))


if __name__ == '__main__':
    sys.path.insert(0, str(HERE.parent))
    level = json.loads((ROOT / 'Assets/_Project/Data/Levels/Level_C4_School.json').read_text(encoding='utf-8'))
    errs = check(level)
    for e in errs:
        print('  -', e)
    total = 0
    for r in level['rooms']:
        n = len(_room_items(r))
        if n:
            total += n
            print(f"  {r['roomId']:12s} {n:3d}  " + ', '.join(f"{k} {v}" for k, v in sorted(
                {lk: sum(1 for f in _room_items(r) if f['id'].startswith(lk + '_')) for lk in LOOKS}.items()) if v))
    print(f'furniture items {total}; characters ({len(characters())}): {characters()}')
    sys.exit(1 if errs else 0)
