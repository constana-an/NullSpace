#!/usr/bin/env python3
"""Generates Assets/_Project/Data/Levels/Sandbox_Scale_01.json (chapter-4 scale / frame-time stress level, design
Ch4_BigLevel_Systems_Design.md section 4.1) and Documentation/GDD/c4/Sandbox_Scale_01_route.json.
Deterministic: no randomness. The output is byte-identical on every run.

Synthetic school block, 60 rooms, 6 zones (Z1..Z6 = floors 1..6):
  per floor: 1 corridor (59 x 3.5 x 4, north side), 7 classrooms (8 x 3.5 x 8, side by side, outer walls touching),
  1 shaft (4 x 3.5 x 4, west end of the corridor) and 1 rotatable cube (8 m, outside the block, south of it).
Geometry arithmetic (GreyboxRoomSolver / LevelLayout cut-pair rule): wallThickness t = 0.25, every room has a
ceiling, so the outer box of a room is x/z +- (size/2 + t) and y in [pos.y - t, pos.y + size.y + t]. Interior height
3.5 + 2t = 4.0 = floor pitch, so stacked floors touch exactly; classrooms at pitch 8 + 2t = 8.5 touch side by side.

Usage: /opt/miniconda3/bin/python3 Tools/LevelSolver/gen_c4_scale_sandbox.py   (run from the repo root)
The offline checker (`check_level_json.py`) understands `zones` / `culling` / cut-pair `zone` itself: the self-check calls it on the level as is.
`self_check` is importable (Sandbox_Zones_01 was validated with it too)."""
import copy
import json
import os
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
sys.path.insert(0, str(HERE))

LEVEL_PATH = ROOT / 'Assets/_Project/Data/Levels/Sandbox_Scale_01.json'
ROUTE_PATH = ROOT / 'Documentation/GDD/c4/Sandbox_Scale_01_route.json'

T = 0.25            # wall thickness
H = 3.5             # interior height of every room of the block
PITCH_Y = H + 2 * T  # 4.0
CLASS = 8.0
PITCH_X = CLASS + 2 * T  # 8.5
FLOORS = 6
CLASSES = 7
COR_X = CLASSES * PITCH_X - 2 * T      # 59.0 interior length
COR_D = 4.0
COR_CX = (CLASSES - 1) * PITCH_X / 2   # 25.5
COR_CZ = CLASS / 2 + T + T + COR_D / 2   # 4 + .25 + .25 + 2 = 6.5
SHAFT = 4.0
# Shaft outer east face = -4.25 (classroom 0's west outer face = corridor west outer face):
SHAFT_CX = -4.25 - T - SHAFT / 2    # -6.5: interior [-8.5, -4.5], outer [-8.75, -4.25]
FOLD_ELEV = 1.1      # fold panel sill: 1.1 + 2.2 + 0.15 = 3.45 <= 3.5 (rooms are only 3.5 high); 1.1 > jump height 1.0
CUBE_Z = -16.0
CUBE_PITCH = 10.0


def V(x=0.0, y=0.0, z=0.0):
    return {'x': x, 'y': y, 'z': z}


def door(sid, wall, offset=0.0, kind='Fixed', passes=None, powered=None, elevation=None, **extra):
    d = {'socketId': sid, 'wall': wall}
    if offset:
        d['offset'] = offset
    if elevation:
        d['elevation'] = elevation
    d['kind'] = kind
    if powered is False:
        d['powered'] = False
    if passes:
        d['passes'] = passes
    d.update(extra)
    return d


def window(wall, offset, elevation=1.0, width=2.0, height=1.6):
    return {'wall': wall, 'offset': offset, 'elevation': elevation, 'width': width, 'height': height}


def room(rid, pos, size, doors, windows=None, apertures=None, fixtures=None, rotation=None, name_key=None):
    r = {'roomId': rid}
    if name_key:
        r['nameKey'] = name_key   # Ch4 S5: display name in the scanner location line (UiStrings.json)
    r.update({'position': pos, 'size': size, 'wallThickness': T, 'ceiling': True})
    if rotation:
        r['rotation'] = rotation
    r['doors'] = doors
    if windows:
        r['windows'] = windows
    if apertures:
        r['apertures'] = apertures
    if fixtures:
        r['fixtures'] = fixtures
    return r


# ---------------------------------------------------------------- build

def rid(f, tag):
    return f'Room_F{f}{tag.upper()}'   # door labels must match [A-Z0-9]+ (DoorLabelsTests)


def sid(f, tag):
    return f'Socket_F{f}_{tag}'


def build():
    rooms, connections, zones = [], [], []
    boxes = []
    sun_cls = [0, 1, 2, 3]          # F6 classrooms with an aperture + sensor under it
    cube_aperture_floors = [3, 4, 5, 6]   # cubes of these floors get an aperture (no sensor)
    # corridor north wall slots (offset, role)
    north_slots = [(-24.0, 'red'), (-16.0, 'fold'), (-8.0, 'fold'), (0.0, 'red'), (8.0, 'fold'), (16.0, 'fold'), (24.0, 'red')]

    for f in range(1, FLOORS + 1):
        y = (f - 1) * PITCH_Y
        zone_rooms = []

        # --- classrooms
        for k in range(CLASSES):
            cx = k * PITCH_X
            doors = [door(sid(f, f'C{k}_n'), 'North', 0.0)]
            if k in (1, 3, 5):
                doors.append(door(sid(f, f'C{k}_r'), 'North', 2.75, kind='Reconfigurable'))
            apertures, fixtures = None, None
            if f == FLOORS and k in sun_cls:
                doors[0]['powered'] = False   # powered by the sensor under the skylight (lit from the start)
                apertures = [{'id': f'Sky_F{f}_C{k}', 'wall': 'Ceiling', 'offset': 0.0, 'offsetZ': 0.0, 'size': 0.6}]
                fixtures = [{'id': f'Sensor_F{f}_C{k}', 'type': 'Sensor', 'face': 'Floor', 'center': V(0.0, 0.0, 0.0),
                             'powers': [sid(f, f'C{k}_n'), sid(f, f'Cor_s{k}')]}]
            rooms.append(room(rid(f, f'C{k}'), V(cx, y, 0.0), V(CLASS, H, CLASS), doors,
                              windows=[window('South', -2.4), window('South', 2.4)],
                              apertures=apertures, fixtures=fixtures))
            zone_rooms.append(rid(f, f'C{k}'))
            connections.append({'a': sid(f, f'C{k}_n'), 'b': sid(f, f'Cor_s{k}')})
            if k == 2 or k == 4:
                boxes.append({'id': f'Box_F{f}_{"ab"[0 if k == 2 else 1]}', 'type': 'Box', 'roomId': rid(f, f'C{k}'),
                              'position': V(-2.0 if k == 2 else 2.0, 0.0, 1.0 if k == 2 else -1.0), 'size': 1})

        # --- corridor
        cdoors = []
        for k in range(CLASSES):
            sensed = f == FLOORS and k in sun_cls   # both ends of a sensor-powered link start unpowered
            cdoors.append(door(sid(f, f'Cor_s{k}'), 'South', k * PITCH_X - COR_CX, powered=False if sensed else None))
        cdoors.append(door(sid(f, 'Cor_w'), 'West', 0.0))
        red_n = 0
        for off, role in north_slots:
            if role == 'red':
                cdoors.append(door(sid(f, f'Cor_r{red_n}'), 'North', off, kind='Reconfigurable'))
                red_n += 1
            else:
                cdoors.append(door(sid(f, f'Cor_f{len([d for d in cdoors if d["socketId"].startswith(sid(f, "Cor_f"))])}'),
                                   'North', off, kind='Fold', elevation=FOLD_ELEV))
        corr_apertures = None
        rooms.append(room(rid(f, 'Cor'), V(COR_CX, y, COR_CZ), V(COR_X, H, COR_D), cdoors, apertures=corr_apertures,
                          name_key=f'room.scale.f{f}cor'))
        zone_rooms.append(rid(f, 'Cor'))

        # --- shaft
        sdoors = [door(sid(f, 'Sh_e'), 'East', 0.0)]
        if f > 1:
            sdoors.append(door(sid(f, 'Sh_d'), 'South', 0.0, passes='PlayerOnly'))
        if f < FLOORS:
            sdoors.append(door(sid(f, 'Sh_u'), 'North', 0.0, passes='PlayerOnly'))
        rooms.append(room(rid(f, 'Sh'), V(SHAFT_CX, y, COR_CZ), V(SHAFT, H, SHAFT), sdoors, name_key=f'room.scale.f{f}sh'))
        zone_rooms.append(rid(f, 'Sh'))
        connections.append({'a': sid(f, 'Sh_e'), 'b': sid(f, 'Cor_w')})
        if f < FLOORS:
            connections.append({'a': sid(f, 'Sh_u'), 'b': sid(f + 1, 'Sh_d')})

        # --- cube (rotatable, outside the block, south of it)
        cube_apertures = None
        if f in cube_aperture_floors:
            cube_apertures = [{'id': f'Sky_F{f}_Cube', 'wall': 'Ceiling', 'offset': 0.0, 'offsetZ': 0.0, 'size': 0.6}]
        rooms.append(room(rid(f, 'Cube'), V(CUBE_PITCH * (f - 1) + 4.0, y, CUBE_Z), V(8.0, 8.0, 8.0),
                          [door(sid(f, 'Cube_r0'), 'South', 0.0, kind='Reconfigurable'),
                           door(sid(f, 'Cube_r1'), 'North', 0.0, kind='Reconfigurable')],
                          apertures=cube_apertures,
                          rotation={'allowedAxes': ['X'], 'initialQuarterTurns': 0, 'safetyMargin': 0.4},
                          name_key=f'room.scale.f{f}cube'))
        zone_rooms.append(rid(f, 'Cube'))
        # initial red links: cube <-> corridor, cube <-> classroom 1, corridor <-> classroom 3; Cor_r2 / C5_r stay open
        connections.append({'a': sid(f, 'Cube_r0'), 'b': sid(f, 'Cor_r0')})
        connections.append({'a': sid(f, 'Cube_r1'), 'b': sid(f, 'C1_r')})
        connections.append({'a': sid(f, 'Cor_r1'), 'b': sid(f, 'C3_r')})

        zones.append({'id': f'Z{f}', 'nameKey': f'zone.scale.f{f}', 'rooms': zone_rooms, 'maxActiveFolds': 1,
                      'checkpoints': [{'id': f'cp_z{f}', 'roomId': rid(f, 'Cor'), 'center': V(-4.0, 0.0, 0.0),
                                       'size': V(3.0, 2.5, 3.0), 'spawn': V(-4.0, 0.0, 0.0), 'yaw': 0}]})

    level = {
        'levelId': 'Sandbox_Scale_01',
        'sun': {'direction': V(0.0, -1.0, 0.0)},
        'maxActiveFolds': 1,
        'objectTraversal': True,
        'culling': True,
        'objects': boxes,
        'signs': [],
        'playerSpawn': {'position': V(COR_CX - 4.0, 0.0, COR_CZ), 'yawDegrees': 90},
        'abilities': {'scan': True, 'rotate': True, 'connect': True, 'fold': True, 'cut': False},
        'hints': [],
        'rooms': rooms,
        'connections': connections,
        'cuts': [],
        'goal': {'roomId': rid(1, 'C6'), 'center': V(0.0, 0.0, 0.0), 'size': V(2.0, 1.0, 2.0)},
        'zones': zones,
    }
    return level


def build_route():
    """Walk route for a frame-time probe: up through the shafts, visit one corridor + classroom per floor,
    back down, then to the goal classroom on floor 1. Every entry = leave `roomId` through `socketId`."""
    steps = []

    def step(f, tag, sock):
        steps.append({'roomId': rid(f, tag), 'leave': sid(f, sock)})

    step(1, 'Cor', 'Cor_w')
    step(1, 'Sh', 'Sh_u')
    visit = {2: 2, 3: 4, 4: 2, 5: 4, 6: 5}
    for f in range(2, FLOORS + 1):
        step(f, 'Sh', 'Sh_e')
        k = visit[f]
        step(f, 'Cor', f'Cor_s{k}')
        step(f, f'C{k}', f'C{k}_n')
        step(f, 'Cor', 'Cor_w')
        if f < FLOORS:
            step(f, 'Sh', 'Sh_u')
    for f in range(FLOORS, 1, -1):
        step(f, 'Sh', 'Sh_d')
    step(1, 'Sh', 'Sh_e')
    step(1, 'Cor', 'Cor_s6')
    return {'levelId': 'Sandbox_Scale_01', 'start': {'roomId': rid(1, 'Cor')},
            'note': 'Leave each room through the listed socket; the door connects to the next entry (the arrival '
                    'room is the next step\'s roomId). Final arrival = goal room Room_F1C6.',
            'goalRoomId': rid(1, 'C6'), 'steps': steps}


# ---------------------------------------------------------------- self-check

DIRS = {'North': (0, 0, 1), 'South': (0, 0, -1), 'East': (1, 0, 0), 'West': (-1, 0, 0), 'Ceiling': (0, 1, 0), 'Floor': (0, -1, 0)}


def _v(d, k, default=(0.0, 0.0, 0.0)):
    x = d.get(k)
    return list(default) if x is None else [x.get('x', 0.0), x.get('y', 0.0), x.get('z', 0.0)]


def outer_box(r):
    p, s, t = _v(r, 'position'), _v(r, 'size'), r.get('wallThickness', 0.25)
    top = s[1] + (t if r.get('ceiling') else 0)
    return ([p[0] - s[0] / 2 - t, p[1] - t, p[2] - s[2] / 2 - t], [p[0] + s[0] / 2 + t, p[1] + top, p[2] + s[2] / 2 + t])


def _up(d):
    up = d.get('up')
    if not up:
        return (0, 1, 0)
    return DIRS[up]


def opening_center_world(r, d):
    """World centre of a door opening on the wall / slab centre plane (GreyboxRoomSolver.OpeningCenter)."""
    p, s, t = _v(r, 'position'), _v(r, 'size'), r.get('wallThickness', 0.25)
    w = d['wall']
    if w in ('Ceiling', 'Floor'):
        y = s[1] + t / 2 if w == 'Ceiling' else -t / 2
        return [p[0] + d.get('offset', 0.0), p[1] + y, p[2] + d.get('offsetZ', 0.0)]
    n = DIRS[w]
    dist = (s[2] if w in ('North', 'South') else s[0]) / 2 + t / 2
    tan = (1, 0, 0) if w in ('North', 'South') else (0, 0, 1)
    up = _up(d)
    vert = d.get('height', 2.2) if abs(up[1]) > 0.5 else d.get('width', 2.2)
    return [p[0] + tan[0] * d.get('offset', 0.0) + n[0] * dist,
            p[1] + d.get('elevation', 0.0) + vert / 2,
            p[2] + tan[2] * d.get('offset', 0.0) + n[2] * dist]


def self_check(level, label='level', quiet=False):
    """Returns a list of error strings (empty = OK). Mirrors the LevelLayout rules that matter here plus the
    zone rules of Ch4_BigLevel_Systems_Design.md section 0.2, then runs the offline checkers on the level as is
    (check_level_json understands zones / culling / cut `zone` and the Fold / Cut socket kinds)."""
    errs = []
    rooms = level['rooms']
    by_room = {r['roomId']: r for r in rooms}
    # unique ids
    if len(by_room) != len(rooms):
        errs.append('duplicate roomId')
    socks, sock_room = {}, {}
    for r in rooms:
        for d in r['doors']:
            if d['socketId'] in socks:
                errs.append(f"duplicate socketId {d['socketId']}")
            socks[d['socketId']] = d
            sock_room[d['socketId']] = r['roomId']
    ids = [a['id'] for r in rooms for a in r.get('apertures', [])]
    if len(ids) != len(set(ids)):
        errs.append('duplicate aperture id')
    # outer boxes: touching allowed
    boxes = [(r['roomId'], outer_box(r)) for r in rooms]
    for i, (ra, (alo, ahi)) in enumerate(boxes):
        for rb, (blo, bhi) in boxes[i + 1:]:
            if all(alo[k] < bhi[k] - 1e-6 and ahi[k] > blo[k] + 1e-6 for k in range(3)):
                errs.append(f'rooms {ra} / {rb}: outer boxes intersect')
    # zones
    zone_of = {}
    for z in level.get('zones', []):
        for rm in z['rooms']:
            if rm not in by_room:
                errs.append(f"zone {z['id']}: unknown room {rm}")
            if rm in zone_of:
                errs.append(f"room {rm} is in zones {zone_of[rm]} and {z['id']}")
            zone_of[rm] = z['id']
        for cp in z.get('checkpoints', []):
            if cp['roomId'] not in z['rooms']:
                errs.append(f"checkpoint {cp['id']}: room {cp['roomId']} is not in zone {z['id']}")
            r = by_room.get(cp['roomId'])
            if r:
                s = _v(r, 'size')
                for lo, hi, ax in ((cp['spawn'], None, 'spawn'),):
                    sp = [lo['x'], lo['y'], lo['z']]
                    if abs(sp[0]) > s[0] / 2 - 0.35 or abs(sp[2]) > s[2] / 2 - 0.35 or not 0 <= sp[1] < s[1]:
                        errs.append(f"checkpoint {cp['id']}: spawn outside room interior")
    for rm in by_room:
        if level.get('zones') and rm not in zone_of:
            errs.append(f'room {rm} is in no zone')
    # connections
    used = set()
    objtrav = level.get('objectTraversal')
    for c in level['connections']:
        a, b = c['a'], c['b']
        if a not in socks or b not in socks:
            errs.append(f'connection {a}<->{b}: unknown socket')
            continue
        if a in used or b in used:
            errs.append(f'connection {a}<->{b}: socket used twice')
        used |= {a, b}
        da, db = socks[a], socks[b]
        if da['kind'] in ('Cut', 'Fold') or db['kind'] in ('Cut', 'Fold'):
            errs.append(f'connection {a}<->{b}: Cut/Fold in initial connections')
        if (da['kind'] == 'Reconfigurable') != (db['kind'] == 'Reconfigurable'):
            errs.append(f'connection {a}<->{b}: Reconfigurable / Fixed mix is not allowed by the design (same kinds only)')
        za, zb = zone_of.get(sock_room[a]), zone_of.get(sock_room[b])
        if level.get('zones') and za != zb:
            if da['kind'] != 'Fixed' or db['kind'] != 'Fixed':
                errs.append(f'connection {a}<->{b} crosses zones {za}/{zb} but is not Fixed')
            if da.get('passes') != 'PlayerOnly' or db.get('passes') != 'PlayerOnly':
                errs.append(f'connection {a}<->{b} crosses zones {za}/{zb} but is not PlayerOnly on both ends')
    for sk, d in socks.items():
        if (d.get('passes') or d.get('maxObjectSize')) and not objtrav:
            errs.append(f'{sk}: passes/maxObjectSize need objectTraversal')
    # power targets must exist
    for r in rooms:
        for f in r.get('fixtures', []):
            for tgt in list(f.get('powers', [])) + list((f.get('plate') or {}).get('powers', [])):
                if tgt not in socks:
                    errs.append(f"{f['id']} powers unknown socket {tgt}")
                elif socks[tgt]['kind'] in ('Fold', 'Cut'):
                    errs.append(f"{f['id']} powers Fold/Cut socket {tgt}")
    # cut pairs
    paired = set()
    for pr in level.get('cuts', []):
        a, b = pr['a'], pr['b']
        da, db = socks.get(a), socks.get(b)
        if not da or not db or da['kind'] != 'Cut' or db['kind'] != 'Cut':
            errs.append(f'cut {a}<->{b}: both must be Cut sockets')
            continue
        paired |= {a, b}
        ra, rb = by_room[sock_room[a]], by_room[sock_room[b]]
        if ra.get('rotation', {}).get('allowedAxes') or rb.get('rotation', {}).get('allowedAxes'):
            errs.append(f'cut {a}<->{b}: rotatable room')
        na, nb = DIRS[da['wall']], DIRS[db['wall']]
        if any(abs(na[i] + nb[i]) > 1e-3 for i in range(3)):
            errs.append(f'cut {a}<->{b}: normals not opposite')
        ua, ub = _up(da), _up(db)
        if da['wall'] in ('Ceiling', 'Floor'):
            ua, ub = DIRS[da.get('up')], DIRS[db.get('up')]
        if ua != ub:
            errs.append(f'cut {a}<->{b}: up differs')
        ca, cb = opening_center_world(ra, da), opening_center_world(rb, db)
        dist = (ra.get('wallThickness', .25) + rb.get('wallThickness', .25)) / 2
        for i in range(3):
            if abs(cb[i] - ca[i] - na[i] * dist) > 1e-3:
                errs.append(f'cut {a}<->{b}: openings misaligned ({ca} -> {cb})')
                break
        za, zb = zone_of.get(sock_room[a]), zone_of.get(sock_room[b])
        if level.get('zones') and za != zb and pr.get('zone') not in (za, zb):
            errs.append(f'cut {a}<->{b} crosses zones {za}/{zb} without "zone"')
    for sk, d in socks.items():
        if d['kind'] == 'Cut' and sk not in paired:
            errs.append(f'cut socket {sk} not in a pair')
    # sensors sit under an aperture for a straight-down sun
    sun = _v(level.get('sun', {}), 'direction', (0, -1, 0))
    for r in rooms:
        p = _v(r, 'position')
        for f in r.get('fixtures', []):
            if f['type'] == 'Sensor' and r.get('apertures') and sun == [0.0, -1.0, 0.0] and not r.get('rotation'):
                if not any(abs(a.get('offset', 0) - f['center']['x']) < 1e-6 and abs(a.get('offsetZ', 0) - f['center']['z']) < 1e-6
                           for a in r['apertures'] if a['wall'] == 'Ceiling'):
                    errs.append(f"{f['id']}: no ceiling aperture straight above it")
    # spawn + goal
    sp = _v(level['playerSpawn'], 'position')
    home = [r['roomId'] for r in rooms
            if abs(sp[0] - r['position']['x']) <= r['size']['x'] / 2 - 0.35 and abs(sp[2] - r['position']['z']) <= r['size']['z'] / 2 - 0.35
            and 0 <= sp[1] - r['position']['y'] < r['size']['y']]
    if len(home) != 1:
        errs.append(f'spawn is in rooms {home}')
    # offline checkers on the level as is
    try:
        import check_level_json as CJ
        import check_c3_extra as CX
        try:
            home_c, warns = CJ.check(level)
        except Exception as e:  # check_level_json.Err
            errs.append(f'check_level_json: {e}')
            warns = []
        for e in CX.check(level):
            errs.append(f'check_c3_extra: {e}')
        if not quiet:
            print(f'  {label}: check_level_json OK (zones / culling / cut zone included), spawn room {home_c if not errs else "?"}')
            for w in warns:
                print(f'     warning: {w}')
            print(f'  {label}: check_c3_extra {"OK" if not any(e.startswith("check_c3_extra") for e in errs) else "FAILED"}')
    except ImportError as e:
        errs.append(f'cannot import offline checkers: {e}')
    return errs


def summary(level):
    zones = level['zones']
    zone_of = {rm: z['id'] for z in zones for rm in z['rooms']}
    rows = {z['id']: dict(rooms=0, doors=0, red=0, fold=0, cut=0, boxes=0, apertures=0, sensors=0, cp=len(z.get('checkpoints', []))) for z in zones}
    for r in level['rooms']:
        z = rows[zone_of[r['roomId']]]
        z['rooms'] += 1
        z['doors'] += len(r['doors'])
        z['red'] += sum(d['kind'] == 'Reconfigurable' for d in r['doors'])
        z['fold'] += sum(d['kind'] == 'Fold' for d in r['doors'])
        z['cut'] += sum(d['kind'] == 'Cut' for d in r['doors'])
        z['apertures'] += len(r.get('apertures', []))
        z['sensors'] += sum(f['type'] == 'Sensor' for f in r.get('fixtures', []))
    for o in level.get('objects', []):
        rows[zone_of[o['roomId']]]['boxes'] += 1
    return rows


def print_summary(level):
    rows = summary(level)
    cols = ['rooms', 'doors', 'red', 'fold', 'cut', 'boxes', 'apertures', 'sensors', 'cp']
    print('zone  ' + ' '.join(f'{c:>9}' for c in cols))
    tot = {c: 0 for c in cols}
    for zid, z in rows.items():
        print(f'{zid:<5} ' + ' '.join(f'{z[c]:>9}' for c in cols))
        for c in cols:
            tot[c] += z[c]
    print('total ' + ' '.join(f'{tot[c]:>9}' for c in cols))


def main():
    level = build()
    route = build_route()
    errs = self_check(level, 'Sandbox_Scale_01')
    # route check: every step leaves through an existing socket of that room; consecutive rooms follow connections
    conn = {}
    for c in level['connections']:
        conn[c['a']] = c['b']
        conn[c['b']] = c['a']
    sock_room = {d['socketId']: r['roomId'] for r in level['rooms'] for d in r['doors']}
    cur = route['start']['roomId']
    floors_seen = set()
    for i, st in enumerate(route['steps']):
        if st['roomId'] != cur:
            errs.append(f"route step {i}: expected to be in {cur}, step says {st['roomId']}")
        if sock_room.get(st['leave']) != st['roomId']:
            errs.append(f"route step {i}: socket {st['leave']} is not in {st['roomId']}")
        floors_seen.add(st['roomId'][5:7])
        nxt = conn.get(st['leave'])
        if nxt is None:
            errs.append(f"route step {i}: socket {st['leave']} is not connected")
            break
        cur = sock_room[nxt]
    if cur != route['goalRoomId']:
        errs.append(f'route ends in {cur}, not the goal room {route["goalRoomId"]}')
    if len(floors_seen) != FLOORS:
        errs.append(f'route visits floors {sorted(floors_seen)}')
    if len(level['rooms']) != 60:
        errs.append(f"room count {len(level['rooms'])} != 60")
    if errs:
        print('SELF-CHECK FAILED:')
        for e in errs:
            print('  -', e)
        sys.exit(1)
    print_summary(level)
    print(f"rooms {len(level['rooms'])}, boxes {len(level['objects'])}, "
          f"apertures {sum(len(r.get('apertures', [])) for r in level['rooms'])}, "
          f"connections {len(level['connections'])}, zones {len(level['zones'])}")
    print(f"WALK ROUTE ({len(route['steps'])} steps, floors visited {sorted(floors_seen)}):")
    for st in route['steps']:
        print(f"  {st['roomId']:<14} -> {st['leave']}")
    print(f'  arrive: {route["goalRoomId"]} (goal)')
    LEVEL_PATH.write_text(json.dumps(level, indent=2) + '\n', encoding='utf-8')
    ROUTE_PATH.parent.mkdir(parents=True, exist_ok=True)
    ROUTE_PATH.write_text(json.dumps(route, indent=2) + '\n', encoding='utf-8')
    print(f'wrote {LEVEL_PATH.relative_to(ROOT)} and {ROUTE_PATH.relative_to(ROOT)}')


if __name__ == '__main__':
    main()
