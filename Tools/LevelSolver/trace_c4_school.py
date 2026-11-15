#!/usr/bin/env python3
"""Traces the chapter-4 light trunk of Level_C4_School with beam_model (port of LightBeamSolver + SunOcclusion) and prints
the evidence quoted in Documentation/GDD/c4/Level_C4_School_v0.2_Master.md section 5:

  1. the solved trunk: every segment, the room it starts in, hops, total length, the lit sensor;
  2. the margin from the beam to the edge of every opening it passes (on both faces of a slab / wall);
  3. which apertures emit (with sun.occlusion only Sky_502 may);
  4. where the beam stops when one stub at a time is put back to its unsolved state;
  5. the cube's 24 poses: emitting apertures, lit sensor, where the beam ends.

"Solved" = the JSON as generated (its stubs are already in the solved configuration) plus the one action the JSON cannot
pre-apply: cutting the cross-zone pair 503 floor / 403 ceiling (an open doorway may not cross zones, rule X1).
Usage: /opt/miniconda3/bin/python3 Tools/LevelSolver/trace_c4_school.py [level.json]
Exit 0 if the solved trunk lights Sensor_LOBBY with <= 4 hops, <= 60 m, only Sky_502 emitting in every cube pose
reachable, and exactly one cube pose threading; else 1."""
import json
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
sys.path.insert(0, str(HERE))
from beam_model import BeamModel, BeamWorld, trace, MAX_DOOR_HOPS, MAX_LENGTH  # noqa: E402
from physical_model import LevelModel, NORMAL  # noqa: E402
from pose24 import ALL24, turn  # noqa: E402

LEVEL = ROOT / 'Assets/_Project/Data/Levels/Level_C4_School.json'
TRUNK_CUT = ('Socket_503_cF', 'Socket_403_cC')
SENSOR = 'Sensor_LOBBY'
CUBE = 'Room_LT'


def pair(a, b):
    return tuple(sorted((a, b)))


class Trunk:
    def __init__(self, path):
        self.d = json.loads(Path(path).read_text())
        self.model = LevelModel(self.d)
        self.beams = BeamModel(self.model, lambda placements: [])
        self.rooms = self.model.rooms
        self.index = {r.rid: i for i, r in enumerate(self.rooms)}
        self.poses0 = tuple(r.pose for r in self.rooms)
        self.links = {pair(c['a'], c['b']) for c in self.d['connections']}
        self.open_cuts = {pair(c['a'], c['b']) for c in self.d['cuts'] if c.get('open')}

    def state(self, *, cut=True, drop_links=(), poses=None):
        cuts = set(self.open_cuts) | ({pair(*TRUNK_CUT)} if cut else set())
        links = {e for e in self.links if not any(s in e for s in drop_links)}
        return (poses or self.poses0), frozenset(links | cuts), frozenset(cuts)

    def run(self, poses, edges, cuts, extra_boxes=()):
        boxes, doors, sensors, apertures = self.beams.geometry(poses)
        partners = {a: b for e in edges for a, b in (e, e[::-1])}
        world = BeamWorld(list(boxes) + list(extra_boxes), doors, partners, sensors, {s for e in cuts for s in e})
        emitting = self.beams.emitting(poses, edges, cuts)
        traces = {}
        for rid, aid, origin in apertures:
            if aid in emitting:
                traces[aid] = trace(origin, self.beams.sun, world)
        return emitting, traces, doors

    def room_at(self, p):
        for r in self.rooms:
            lo, hi = r.outer_bounds()
            if np.all(p >= lo - 1e-6) and np.all(p <= hi + 1e-6):
                inner_lo = r.pos + np.array([-r.size[0] / 2, 0, -r.size[2] / 2])
                inner_hi = r.pos + np.array([r.size[0] / 2, r.size[1], r.size[2] / 2])
                if np.all(p >= inner_lo - r.t / 2 - 0.003) and np.all(p <= inner_hi + r.t / 2 + 0.003):
                    return r.rid
        return '(outside)'


def crossings(segments, plane_point, normal, room=None):
    """Points where the beam meets a plane (segment ends lying on it included), kept only inside `room`'s outer box."""
    out = []
    for a, b in segments:
        da, db = np.dot(a - plane_point, normal), np.dot(b - plane_point, normal)
        if da * db <= 0 and abs(da - db) > 1e-12:
            out.append(a + (b - a) * (da / (da - db)))
        elif abs(da) < 2e-3:
            out.append(a)
        elif abs(db) < 2e-3:
            out.append(b)
    if room is not None:
        lo, hi = room.outer_bounds()
        out = [p for p in out if np.all(p >= lo - 0.01) and np.all(p <= hi + 0.01)]
    return out


def aperture_margin(room, ap, segments, pose):
    """Beam distance to the aperture's edge on both faces of the slab / wall (min over faces and both in-plane axes)."""
    m = ALL24[pose]
    n_local = np.array(NORMAL[ap['wall']], float)
    c = room.world_point(room.aperture_center(ap), pose)
    n = m @ n_local
    axes = [m @ e for e in np.eye(3) if abs(np.dot(e, n_local)) < .5]
    best = None
    for side in (-1, 1):
        face = c + n * side * room.t / 2
        pts = crossings(segments, face, n, room)
        if not pts:
            return None
        for p in pts:
            mg = min(ap['size'] / 2 - abs(np.dot(p - face, ax)) for ax in axes)
            best = mg if best is None else min(best, mg)
    return best


def door_margin(frame, segments, room):
    pts = crossings(segments, frame['center'], frame['normal'], room)
    if not pts:
        return None
    return min(min(frame['w'] / 2 - abs(np.dot(p - frame['center'], frame['right'])),
                   frame['h'] / 2 - abs(np.dot(p - frame['center'], frame['up']))) for p in pts)


def window_margin(room, w, segments):
    t, s = room.t, room.size
    n = np.array(NORMAL[w.wall], float)
    tangent = np.array((1, 0, 0) if w.wall in ('North', 'South') else (0, 0, 1), float)
    nd = (s[2] / 2) if w.wall in ('North', 'South') else (s[0] / 2)
    best = None
    for depth in (nd, nd + t):
        face = room.pos + n * depth
        for p in crossings(segments, face, n, room):
            along = np.dot(p - room.pos, tangent) - w.offset
            up = p[1] - room.pos[1] - w.elevation
            mg = min(w.w / 2 - abs(along), up, w.h - up)
            best = mg if best is None else min(best, mg)
    return best


def fmt(p):
    return '(' + ', '.join(f'{c:7.3f}' for c in p) + ')'


def main():
    path = sys.argv[1] if len(sys.argv) > 1 else LEVEL
    tk = Trunk(path)
    ok = True
    poses, edges, cuts = tk.state()
    emitting, traces, doors = tk.run(poses, edges, cuts)
    print(f'== 1. solved trunk ({Path(path).name}; stubs as authored + cut {TRUNK_CUT[0]} / {TRUNK_CUT[1]})')
    print(f'emitting apertures: {sorted(emitting)}')
    tr = traces.get('Sky_502')
    if tr is None:
        print('Sky_502 does not emit')
        sys.exit(1)
    total = 0.0
    for i, (a, b) in enumerate(tr.segments):
        length = float(np.linalg.norm(b - a))
        total += length
        print(f'  seg {i + 1}: {fmt(a)} -> {fmt(b)}  {length:6.3f} m  starts in {tk.room_at(a + (b - a) * 1e-4)}')
    print(f'  hops {tr.hops} (limit {MAX_DOOR_HOPS}), length {total:.3f} m (limit {MAX_LENGTH:.0f}), lit {tr.lit_sensor}')
    if tr.lit_sensor != SENSOR or tr.hops > MAX_DOOR_HOPS or total > MAX_LENGTH:
        ok = False
    if sorted(emitting) != ['Sky_502']:
        print('  !! apertures other than Sky_502 emit'); ok = False
    end = tr.segments[-1][1]
    lob = tk.model.by_id['Room_LOBBY']
    sensor = next(f for f in lob.raw['fixtures'] if f['id'] == SENSOR)
    sc = lob.pos + np.array([sensor['center']['x'], 0, sensor['center']['z']])
    print(f'  sensor centre {fmt(sc)}, beam lands {fmt(end)}, miss {np.linalg.norm((end - sc)[[0, 2]]):.3f} m (radius 0.4)')

    print('== 2. margins: beam to the nearest edge of each opening it passes (both faces)')
    segs = tr.segments
    rows = []
    for r in tk.rooms:
        pose = poses[tk.index[r.rid]]
        for ap in r.raw.get('apertures', []):
            mg = aperture_margin(r, ap, segs, pose)
            if mg is not None:
                rows.append((ap['id'], r.rid, 'aperture', mg))
        for w in r.windows:
            mg = window_margin(r, w, segs)
            if mg is not None:
                rows.append((f'window {w.wall} {w.offset:+.2f}', r.rid, 'window', mg))
    for sid in ('Socket_502_fH', 'Socket_503_fH', 'Socket_503_cF', 'Socket_403_cC', 'Socket_403_rF', 'Socket_404_rC'):
        mg = door_margin(doors[sid], segs, tk.model.doors[sid].room)
        rows.append((sid, tk.model.doors[sid].room.rid, 'door', mg))
    for name, rid, kind, mg in rows:
        flag = '' if mg is not None and mg > 0.04 else '  !!'
        print(f'  {name:<26} {rid:<12} {kind:<8} {"-" if mg is None else f"{mg:6.3f} m"}{flag}')
        if mg is not None and mg <= 0.0:
            ok = False
    named = {row[0] for row in rows}
    crossed = []
    for sid, f in doors.items():
        if sid in named:
            continue
        mg = door_margin(f, segs, tk.model.doors[sid].room)
        if mg is not None and mg > -0.3:
            crossed.append(f'{sid} ({mg:+.2f})')
    print(f'  other door planes the beam meets within 0.3 m of their opening: {crossed or "none"}')

    print('== 3/4. one stub at a time back to its unsolved state: where the beam stops')
    cube_i = tk.index[CUBE]
    cases = [
        ('A1 fold 502/503 not folded', dict(drop_links=('Socket_502_fH',))),
        ('A2 floor 503/403 not cut', dict(cut=False)),
        ('B1 red 403/404 not connected', dict(drop_links=('Socket_403_rF',))),
        ('C1 cube in pose X+ Z+', dict(poses=poses[:cube_i] + (turn(turn(0, 'X', 1), 'Z', 1),) + poses[cube_i + 1:])),
    ]
    g = next(a for a in tk.model.by_id['Room_304'].raw['apertures'] if a['id'] == 'Gap_304B')
    r304 = tk.model.by_id['Room_304']
    gc = r304.world_point(r304.aperture_center(g), 0)
    box = ('solid', 'Box_E_stub', gc + np.array([-.5, .125, -.5]), gc + np.array([.5, 1.125, .5]), None)
    cases.insert(3, ('E1 1 m box on Gap_304B', dict(extra=[box])))
    for label, kw in cases:
        extra = kw.pop('extra', ())
        e, trs, _ = tk.run(*tk.state(**kw), extra_boxes=extra)
        t = trs.get('Sky_502')
        stop = t.segments[-1][1] if t else None
        print(f'  {label:<32} emit {sorted(e)}  stops {fmt(stop)} in {tk.room_at(stop)}  lit {t.lit_sensor if t else None}')

    print('== 5. cube poses (all other state solved)')
    threading = []
    for p in range(24):
        ps = poses[:cube_i] + (p,) + poses[cube_i + 1:]
        e, trs, _ = tk.run(ps, edges, cuts)
        t = trs.get('Sky_502')
        lit = {aid: tt.lit_sensor for aid, tt in trs.items() if tt.lit_sensor}
        stop = t.segments[-1][1]
        if lit.get('Sky_502') == SENSOR:
            threading.append(p)
        if sorted(e) != ['Sky_502']:
            ok = False
        print(f'  pose {p:2d}: emit {sorted(e)}  Sky_502 stops {fmt(stop)} in {tk.room_at(stop):<11} lit {lit or "-"}')
    print(f'  threading poses: {threading}')
    if len(threading) != 1:
        ok = False
    print('RESULT', 'OK' if ok else 'FAILED')
    sys.exit(0 if ok else 1)


if __name__ == '__main__':
    main()
