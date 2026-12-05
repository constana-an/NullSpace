#!/usr/bin/env python3
"""Traces the chapter-4 light trunk of Level_C4_School with beam_model (port of LightBeamSolver + SunOcclusion) and prints
the evidence quoted in Documentation/GDD/c4/Level_C4_School_v0.2_Master.md section 5:

  1. the solved trunk: every segment, the room it starts in, hops, total length, the lit sensor;
  2. the margin from the beam to the edge of every opening it passes (on both faces of a slab / wall);
  3. per light zone (A, B, E, C): that zone as authored with every other zone solved -> where the beam stops; it must
     not reach a downstream zone (nor the sensor). Stubbed zones also show their PREVIEW (the intended start);
  4. the authored initial state (every zone as authored): only Sky_502 emits and the beam stops in Room_502;
  5. the cube's 24 poses (all other state solved): emitting apertures, lit sensor, where the beam ends.

"Solved" = the JSON plus every zone module's declared SOLVED configuration (c4_school/zone_*.py: links, unlinks, cuts,
poses, boxes; format in c4_school/context.py). Rows 3 and 4 fail hard only for zones whose module says STUBBED = False;
while a zone is stubbed its rows report "pending".
Usage: /opt/miniconda3/bin/python3 Tools/LevelSolver/trace_c4_school.py [level.json]
Exit 0 if the solved trunk lights Sensor_LOBBY with <= 4 hops, <= 60 m, only Sky_502 emitting in every cube pose,
exactly one cube pose threading, and no unstubbed zone fails rows 3 / 4; else 1."""
import json
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
sys.path.insert(0, str(HERE))
from beam_model import BeamModel, BeamWorld, trace, MAX_DOOR_HOPS, MAX_LENGTH  # noqa: E402
from physical_model import LevelModel, NORMAL, v3  # noqa: E402
from pose24 import ALL24, turn  # noqa: E402
import c4_school  # noqa: E402
from c4_school import sixth_floor as _SIX  # noqa: E402

SIDE_APERTURES = frozenset(['Sky_601'] + [f'Vent_{t}' for t in _SIX.TWINS])

LEVEL = ROOT / 'Assets/_Project/Data/Levels/Level_C4_School.json'
LIGHT_ZONES = ('A', 'B', 'E', 'C')     # zones with an initial-state obligation, in light order (L is the end)
LIGHT_ORDER = ('A', 'B', 'E', 'C', 'L')
FIRST_STOP = 'Room_502'
SENSOR = 'Sensor_LOBBY'
CUBE = 'Room_LT'


def pair(a, b):
    return tuple(sorted((a, b)))


class Trunk:
    """State = (poses, links, cuts, boxes): links = CONNECT / FOLD pairs, cuts = physical openings (open doorways and cut
    pairs), boxes = {box id: (lo, hi)} world AABBs of loose boxes (they block light)."""

    def __init__(self, path):
        self.d = json.loads(Path(path).read_text())
        self.model = LevelModel(self.d)
        self.beams = BeamModel(self.model, lambda placements: [])
        self.rooms = self.model.rooms
        self.index = {r.rid: i for i, r in enumerate(self.rooms)}
        self.poses0 = tuple(r.pose for r in self.rooms)
        self.links = frozenset(pair(c['a'], c['b']) for c in self.d['connections'])
        self.open_cuts = frozenset(pair(c['a'], c['b']) for c in self.d['cuts'] if c.get('open'))
        self.box_size = {o['id']: o.get('size', 1.0) for o in self.d.get('objects', []) if o.get('type', 'Box') == 'Box'}
        self.boxes0 = {o['id']: self.box_aabb(o['roomId'], v3(o['position']), o.get('size', 1.0))
                       for o in self.d.get('objects', []) if o.get('type', 'Box') == 'Box'}
        self.zone_rooms = {z['id']: set(z['rooms']) for z in self.d.get('zones', [])}

    def box_aabb(self, rid, bottom_local, size):
        c = self.model.by_id[rid].pos + np.asarray(bottom_local, float)
        h = size / 2
        return c + np.array([-h, 0, -h]), c + np.array([h, size, h])

    def authored(self):
        return self.poses0, self.links, self.open_cuts, dict(self.boxes0)

    def apply(self, state, cfg):
        """State with one zone configuration (SOLVED / PREVIEW dict) applied."""
        poses, links, cuts, boxes = state
        links, boxes, poses = set(links), dict(boxes), list(poses)
        for sid in cfg.get('unlinks', ()):
            links = {e for e in links if sid not in e}
        for a, b in cfg.get('links', ()):
            links = {e for e in links if a not in e and b not in e} | {pair(a, b)}
        cuts = frozenset(cuts) | {pair(a, b) for a, b in cfg.get('cuts', ())}
        for rid, p in cfg.get('poses', {}).items():
            if not isinstance(p, int):
                q = 0
                for t in p:
                    q = turn(q, t[0], 1 if t[1] == '+' else -1)
                p = q
            poses[self.index[rid]] = p
        for bid, where in cfg.get('boxes', {}).items():
            if where is None:
                boxes.pop(bid, None)
            else:
                rid, bottom = where
                boxes[bid] = self.box_aabb(rid, bottom, self.box_size.get(bid, 1.0))
        return tuple(poses), frozenset(links), frozenset(cuts), boxes

    def solved_state(self, mods, authored_zone=None, preview=False):
        """Authored JSON + every zone's SOLVED, except `authored_zone` (left as authored, or + its PREVIEW)."""
        st = self.authored()
        for z, m in mods.items():
            if z == authored_zone:
                if preview:
                    st = self.apply(st, getattr(m, 'PREVIEW', {}))
            else:
                st = self.apply(st, m.SOLVED)
        return st

    def run(self, poses, links, cuts, boxes=None):
        boxes = boxes or {}
        geo, doors, sensors, apertures = self.beams.geometry(poses)
        edges = frozenset(links) | frozenset(cuts)
        partners = {a: b for e in edges for a, b in (e, e[::-1])}
        extra = [('solid', bid, lo, hi, None) for bid, (lo, hi) in sorted(boxes.items())]
        world = BeamWorld(list(geo) + extra, doors, partners, sensors, {s for e in cuts for s in e})
        # The sixth floor's own suns (zones R / S, impossible spaces: Sky_601, the twins' vents) are not on the trunk and
        # can never reach it (copy space, 1 km east); their puzzles are checked by tests/test_c4_sixth_floor.py.
        emitting = frozenset(a for a in self.beams.emitting(poses, edges, cuts) if a not in SIDE_APERTURES)
        traces = {}
        for rid, aid, origin in apertures:
            if aid in emitting:
                traces[aid] = trace(origin, self.beams.sun, world)
        return emitting, traces, doors

    def entry_points(self, segments, poses):
        """{zone: a point on the solved beam for solve.py --zone Z --assume-beam @x,y,z}: the first 0.05 m sample in the
        interior of one of the zone's rooms; when that room is rotatable (the cube), the last sample before it that is
        outside every collider, so the zone's own shell (its holes) is still tested in every pose."""
        out = {}
        zone_of = {rid: z for z, rooms in self.zone_rooms.items() for rid in rooms}
        geo = self.beams.geometry(poses)[0]
        lo = np.array([g[2] for g in geo])
        hi = np.array([g[3] for g in geo])
        pts = []
        for a, b in segments:
            n = max(1, int(np.linalg.norm(b - a) / 0.05))
            pts += [a + (b - a) * (k / n) for k in range(n + 1)]
        for i, p in enumerate(pts):
            for r in self.rooms:
                z = zone_of.get(r.rid)
                inner_lo = r.pos + np.array([-r.size[0] / 2, 0, -r.size[2] / 2])
                inner_hi = r.pos + np.array([r.size[0] / 2, r.size[1], r.size[2] / 2])
                if z in out or z is None or r.axes or not (np.all(p > inner_lo) and np.all(p < inner_hi)):
                    if z and z not in out and r.axes and np.all(p > inner_lo - r.t) and np.all(p < inner_hi + r.t):
                        j = i - 1
                        while j > 0 and np.any(np.all((pts[j] >= lo) & (pts[j] <= hi), axis=1)):
                            j -= 1
                        out[z] = pts[j]
                    continue
                out[z] = p
        return out

    def zone_row(self, mods, zone, preview=False):
        """Zone authored (or its PREVIEW), every other zone solved: where the beam stops and whether that is legal."""
        e, trs, _ = self.run(*self.solved_state(mods, zone, preview))
        t = trs.get('Sky_502')
        stop = t.segments[-1][1] if t else None
        stop_room = self.room_at(stop) if t else None
        downstream = set().union(*(self.zone_rooms[z] for z in LIGHT_ORDER[LIGHT_ORDER.index(zone) + 1:]))
        lit = t.lit_sensor if t else None
        ok = sorted(e) == ['Sky_502'] and lit is None and stop_room not in downstream
        if zone == LIGHT_ORDER[0]:
            ok = ok and stop_room == FIRST_STOP          # master §13: the authored start holds the light in 502
        return dict(zone=zone, emit=sorted(e), stop=stop, stop_room=stop_room, lit=lit, ok=ok)

    def initial_check(self, mods):
        """Authored initial state: only Sky_502 emits, the beam stops in Room_502; per-zone rows for unstubbed zones."""
        e, trs, _ = self.run(*self.authored())
        t = trs.get('Sky_502')
        stop = t.segments[-1][1] if t else None
        stop_room = self.room_at(stop) if t else None
        emit_ok = sorted(e) == ['Sky_502']
        beam_ok = stop_room == FIRST_STOP
        pending = [z for z in LIGHT_ZONES if mods[z].STUBBED]
        failed = [z for z in LIGHT_ZONES if not mods[z].STUBBED and not self.zone_row(mods, z)['ok']]
        hard = (not emit_ok) or bool(failed) or (not beam_ok and not pending)
        return dict(emit=sorted(e), emit_ok=emit_ok, stop=stop, stop_room=stop_room, beam_ok=beam_ok,
                    pending=pending, failed_zones=failed, hard_fail=hard)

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
    mods = c4_school.load_all()
    ok = True
    solved = tk.solved_state(mods)
    poses, links, cuts, boxes = solved
    emitting, traces, doors = tk.run(*solved)
    print(f'== 1. solved trunk ({Path(path).name}; authored + every zone module\'s SOLVED)')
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

    entries = tk.entry_points(tr.segments, poses)
    print('  zone entry points (solve.py --zone Z --assume-beam @x,y,z):')
    for z in LIGHT_ORDER:
        if z in entries:
            p = entries[z]
            print(f'    {z}: --assume-beam @{p[0]:.4f},{p[1]:.4f},{p[2]:.4f}')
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

    print('== 3. per light zone: the zone as authored, every other zone solved (must not light downstream zones)')
    for z in LIGHT_ZONES:
        rows = [('authored', tk.zone_row(mods, z))]
        if mods[z].STUBBED and getattr(mods[z], 'PREVIEW', None):
            rows.append(('PREVIEW', tk.zone_row(mods, z, preview=True)))
        for label, row in rows:
            if row['ok']:
                status = 'ok'
            elif label == 'PREVIEW':
                status = 'preview leaks (the intended start would not hold the light)'
            else:
                status = 'pending (stubbed)' if mods[z].STUBBED else 'FAIL'
            print(f'  {z} {label:<8} emit {row["emit"]}  stops {fmt(row["stop"])} in {row["stop_room"]:<11} '
                  f'lit {row["lit"]}  {status}')
            if label == 'authored' and not row['ok'] and not mods[z].STUBBED:
                ok = False

    print('== 4. authored initial state (every zone as authored): only Sky_502 emits, the beam stops in Room_502')
    init = tk.initial_check(mods)
    print(f'  emit {init["emit"]}  stops {fmt(init["stop"])} in {init["stop_room"]}')
    if init['hard_fail']:
        ok = False
        why = []
        if not init['emit_ok']:
            why.append('apertures other than Sky_502 emit')
        if init['failed_zones']:
            why.append(f'unstubbed zone(s) {", ".join(init["failed_zones"])} let the light through (row 3)')
        if not init['beam_ok'] and not init['pending']:
            why.append('the beam does not stop in Room_502')
        print('  FAILED: ' + '; '.join(why))
    elif not init['beam_ok']:
        print(f'  pending: zones {", ".join(init["pending"])} still stubbed')
    else:
        print('  ok' + (f' (zones {", ".join(init["pending"])} still flagged STUBBED)' if init['pending'] else ''))

    print('== 5. cube poses (all other state solved)')
    threading = []
    cube_i = tk.index[CUBE]
    for p in range(24):
        ps = poses[:cube_i] + (p,) + poses[cube_i + 1:]
        e, trs, _ = tk.run(ps, links, cuts, boxes)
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
    pend = f' (pending: zones {", ".join(init["pending"])} still stubbed)' if init['pending'] and ok else ''
    print('RESULT', ('OK' + pend) if ok else 'FAILED')
    sys.exit(0 if ok else 1)


if __name__ == '__main__':
    main()
