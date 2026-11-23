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

def zone_s():
    """S entrance: yard (open sky) -> vestibule -> stair (rises 6 m to the ring level) -> south gallery."""
    stair = []
    for k in range(1, 25):                       # 24 steps x 0.25 m, 0.75 m treads, z -10 .. 8 (local)
        z0 = -10 + 0.75 * (k - 1)
        stair.append(block(f'S3_Step{k:02d}', 0, 0.125 * k, z0 + 0.375, 4, 0.25 * k, 0.75))
    stair.append(block('S3_Top', 0, 3, 10, 4, 6, 4))          # top landing z 8..12, y 6
    return [
        room('S1', (0, -6, -84), (14, 16, 28), [door('S1_1', 'North', concealed=False)], ceiling=False),
        room('S2', (0, -6, -62), (12, 6, 12), [door('S2_1', 'South'), door('S2_2', 'North')]),
        room('S3', (0, -6, -42), (4, 9, 24), [door('S3_1', 'South'), door('S3_2', 'North', elevation=6)],
             fixtures=stair),
        room('S4', (0, 0, -23), (9, 7, 10), [door('S4_1', 'South'), door('S4_2', 'North')]),
    ]


def zone_h():
    """H dome hall (hub). Pit floor y = -9, ring level y = 0 (doors at elevation 9). Stub: the moat is filled."""
    return [room('H1', (0, -9, 0), (32, 26, 32), [
        door('H1_S', 'South', elevation=9),
        door('H1_W', 'West', elevation=9),
        door('H1_E', 'East', elevation=9),
        door('H1_N', 'North', elevation=9),
        door('H1_D', 'South', offset=11, elevation=9),
    ], fixtures=[block('H1_StubFloor', 0, 4.5, 0, 32, 9, 32)])]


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


def zone_d():
    """D crypt under the hall: spiral well (1 m slabs, 20 m down) -> crypt -> end room."""
    ring = [(-3, -3), (-1, -3), (1, -3), (3, -3), (3, -1), (3, 1), (3, 3), (1, 3), (-1, 3), (-3, 3), (-3, 1), (-3, -1)]
    fx = []
    for k in range(1, 21):                       # slab k: top at y = k, cycling the 12 ring cells
        cx, cz = ring[k % 12]            # step 20 = ring[8] = (-1, 3), right under the top door
        fx.append(block(f'D1_Step{k:02d}', cx, k - 0.25, cz, 2, 0.5, 2))
    return [
        room('D1', (11, -20, -24), (8, 23, 8),
             [door('D1_N', 'North', offset=-1, elevation=20), door('D1_C', 'North', offset=2.6)], fixtures=fx),
        room('D2', (0, -20, 0), (30, 9, 30), [door('D2_S', 'South', offset=11), door('D2_N', 'North')]),
        room('D3', (0, -20, 22), (6, 4, 6), [door('D3_S', 'South')]),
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
    'S1_1 concealed=false': 'S: first anamorph door (concealed + figure F_S1)',
    'S3 continuous stair': 'S: mid-landing gap + pit + bridge figure F_S2',
    'H1_StubFloor': 'H: island, moat (4 shadow surfaces), mirror + cranks, obelisks, south fixed bridge, box',
    'W2_Stub*': 'W: terraces (3 m) + bridge figures + timed bridge; W3 pose figure; W4 sensor -> powers N1_N',
    'E2..E4 empty': 'E: ledges, red doors, box, size-lock route; E5 plate -> powers N2_N',
    'D2 empty': 'D: light-rule surface + mirror, piers, two plates, box; D3 sensor -> powers N3_N',
    'N1_N/N2_N/N3_N powered': 'N: locks powered:false, powered by W4 / E5 / D3',
    'N5_Stub*': 'N: light bridge + shadow bridge + star-hole door figure on N5_N (concealed); N4 scale puzzle',
}


def build():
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
        'rooms': rooms,
        'connections': [{'a': f'Socket_{a}', 'b': f'Socket_{b}'} for a, b in CONNECTIONS],
        'goal': {'roomId': 'Room_N6', 'center': V(0, 0, 0), 'size': V(2, 1, 2)},
        'zones': zones,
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
