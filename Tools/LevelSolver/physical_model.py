#!/usr/bin/env python3
"""Physical model of a level JSON for the abstract solver (C1B design, 2026-11-07).

Mirrors (for non-rotatable, non-exterior rooms with gravity -Y):
  * GreyboxRoomSolver: collision boxes (walls cut around openings, slabs cut around hatches, door / window frames,
    glass panes, membranes);
  * DoorFrame.Class: LowWall if the sill (threshold) <= 1.0 m, HighWall otherwise; Floor hatch departable, Ceiling
    hatch arrival-only;
  * SocketGazeDiscovery.FindGazedSocket: from an eye point in room R, a door D of another room is discovered if the
    ray hits D's plane within (w/2 + 0.2, h/2 + 0.2) of its centre and the segment up to t - thickness - 0.05 crosses
    at least one Glass box and no other collider (membranes of sealed doors are colliders; connected ones are not).

Visibility is computed twice, so the table is conservative in both directions:
  * CLAIM ('visible'): eye at standing height 1.65 m, interior positions only, target points inside the clear
    opening (shrunk 0.15 m), every membrane treated as SOLID (sealed) -> the sight line works whatever is linked;
  * GUARD ('not visible'): eye at 1.65 / 2.2 / 2.75 / 3.3 m (jump apex, falling out of a high door), interior
    positions plus the recess of every wall doorway (standing in an open door), target points over the whole aim
    region (+0.2 margin), every membrane treated as OPEN -> if even this finds no line, the pair is invisible in
    every link state.
A pair seen by CLAIM is 'visible'; not seen by GUARD is 'hidden'; anything else is 'AMBIGUOUS' (must be fixed in
the layout, never fed to the solver as a guess).
Usage: python3 physical_model.py <level.json> [--start H --goal X] [--solve]"""
import json, math, sys, os, argparse
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

MAX_REACHABLE_THRESHOLD = 1.0
AIM_MARGIN = 0.2
RANGE = 40.0
MEMBRANE_T = 0.05
GLASS_T = 0.03
EYE = 1.65
RADIUS = 0.35


def v3(d):
    return np.array([d.get('x', 0.0), d.get('y', 0.0), d.get('z', 0.0)], float)


TANGENT = {'North': (1, 0, 0), 'South': (1, 0, 0), 'East': (0, 0, 1), 'West': (0, 0, 1)}
NORMAL = {'North': (0, 0, 1), 'South': (0, 0, -1), 'East': (1, 0, 0), 'West': (-1, 0, 0),
          'Ceiling': (0, 1, 0), 'Floor': (0, -1, 0)}
UPVEC = {'North': (0, 0, 1), 'South': (0, 0, -1), 'East': (1, 0, 0), 'West': (-1, 0, 0),
         'Ceiling': (0, 1, 0), 'Floor': (0, -1, 0)}


class Door:
    def __init__(self, d, room):
        self.sid = d['socketId']
        self.wall = d['wall']
        self.offset = d.get('offset', 0.0)
        self.offsetZ = d.get('offsetZ', 0.0)
        self.elevation = d.get('elevation', 0.0)
        self.up = d.get('up')
        self.kind = d.get('kind', 'Fixed')
        self.w = d.get('width', 2.2)
        self.h = d.get('height', 2.2)
        self.f = d.get('frameThickness', 0.15)
        self.room = room
        self.hatch = self.wall in ('Ceiling', 'Floor')

    @property
    def red(self):
        return self.kind.lower() == 'reconfigurable'

    def local_up(self):
        if self.hatch:
            return np.array(UPVEC[self.up], float)
        if not self.up:
            return np.array([0, 1, 0], float)
        return np.array(UPVEC[self.up], float)

    def upright_floor(self):
        return (not self.hatch) and self.elevation == 0.0 and np.allclose(self.local_up(), [0, 1, 0])

    def wall_opening_box(self):
        u = self.local_up()
        tangent = np.array(TANGENT[self.wall], float)
        vertical_up = abs(u[1]) > 0.5
        along = self.w if vertical_up else self.h
        vert = self.h if vertical_up else self.w
        f = self.f
        mn_a, mx_a = self.offset - along / 2 - f, self.offset + along / 2 + f
        mn_v, mx_v = self.elevation - f, self.elevation + vert + f
        if u[1] > 0.5:
            mn_v += f
        elif u[1] < -0.5:
            mx_v -= f
        elif np.dot(u, tangent) > 0.5:
            mn_a += f
        else:
            mx_a -= f
        return mn_a, mx_a, mn_v, mx_v

    # --- DoorFrame (world) ---
    def frame(self):
        r = self.room
        t = r.t
        n = np.array(NORMAL[self.wall], float)
        if self.hatch:
            y = r.size[1] + t / 2 if self.wall == 'Ceiling' else -t / 2
            c = np.array([self.offset, y, self.offsetZ])
            up = self.local_up()
        else:
            tangent = np.array(TANGENT[self.wall], float)
            nd = (r.size[2] / 2 + t / 2) if self.wall in ('North', 'South') else (r.size[0] / 2 + t / 2)
            u = self.local_up()
            vext = self.h if abs(u[1]) > 0.5 else self.w
            c = tangent * self.offset + n * nd + np.array([0, self.elevation + vext / 2, 0])
            up = u
        right = np.cross(up, n)
        return dict(center=c + r.pos, normal=n, up=up, right=right, w=self.w, h=self.h, thickness=t)

    def door_class(self):
        """DoorFrame.Class with gravity -Y (non-rotatable rooms)."""
        if self.wall == 'Floor':
            return 'FloorHatch'
        if self.wall == 'Ceiling':
            return 'CeilingHatch'
        fr = self.frame()
        # lowest point of the opening = centre + gravity * vertical half extent; threshold above the floor (y = 0)
        vhalf = abs(fr['up'][1]) * self.h / 2 + abs(fr['right'][1]) * self.w / 2
        lowest = fr['center'][1] - vhalf - self.room.pos[1]
        return 'LowWall' if lowest <= MAX_REACHABLE_THRESHOLD + 1e-6 else 'HighWall'

    def threshold(self):
        if self.hatch:
            return None
        fr = self.frame()
        vhalf = abs(fr['up'][1]) * self.h / 2 + abs(fr['right'][1]) * self.w / 2
        return fr['center'][1] - vhalf - self.room.pos[1]

    def departable(self):
        return self.door_class() in ('LowWall', 'FloorHatch')


class Window:
    def __init__(self, d):
        self.wall = d['wall']
        self.offset = d.get('offset', 0.0)
        self.elevation = d.get('elevation', 1.0)
        self.w = d.get('width', 3.0)
        self.h = d.get('height', 1.6)
        self.f = d.get('frameThickness', 0.1)

    @property
    def mn(self):
        return self.offset - self.w / 2 - self.f

    @property
    def mx(self):
        return self.offset + self.w / 2 + self.f

    @property
    def bottom(self):
        return self.elevation - self.f

    @property
    def top(self):
        return self.elevation + self.h + self.f


class Room:
    def __init__(self, d):
        self.rid = d['roomId']
        self.pos = v3(d['position'])
        self.size = v3(d['size'])
        self.t = d.get('wallThickness', 0.25)
        self.ceiling = d.get('ceiling', False)
        self.doors = [Door(x, self) for x in d.get('doors', [])]
        self.windows = [Window(x) for x in d.get('windows', [])]
        self.raw = d

    def outer_bounds(self):
        t = self.t
        lo = self.pos + np.array([-self.size[0] / 2 - t, -t, -self.size[2] / 2 - t])
        hi = self.pos + np.array([self.size[0] / 2 + t, self.size[1] + (t if self.ceiling else 0), self.size[2] / 2 + t])
        return lo, hi

    # ---- collision boxes, room-local then world: list of (kind, name, lo, hi); kind solid|glass|membrane
    def boxes(self):
        out = []
        t, s = self.t, self.size

        def add(kind, name, center, size, sid=None):
            c = np.asarray(center, float)
            z = np.abs(np.asarray(size, float))
            out.append((kind, name, c - z / 2 + self.pos, c + z / 2 + self.pos, sid))

        def axis_size(tangent, normal, a_t, height, a_n):
            return np.abs(tangent) * a_t + np.array([0, height, 0]) + np.abs(normal) * a_n

        # slabs
        for side in ('Floor', 'Ceiling'):
            if side == 'Ceiling' and not self.ceiling:
                continue
            y = -t / 2 if side == 'Floor' else s[1] + t / 2
            hx, hz = s[0] / 2 + t, s[2] / 2 + t
            hatch = next((d for d in self.doors if d.wall == side), None)
            if hatch is None:
                add('solid', side, (0, y, 0), (2 * hx, t, 2 * hz))
            else:
                u = hatch.local_up()
                ax = (hatch.h if abs(u[0]) > 0.5 else hatch.w) / 2
                az = (hatch.h if abs(u[2]) > 0.5 else hatch.w) / 2
                f = hatch.f
                x0, x1 = hatch.offset - ax - f, hatch.offset + ax + f
                z0, z1 = hatch.offsetZ - az - f, hatch.offsetZ + az + f
                for (a, b, c, d) in ((-hx, hx, -hz, z0), (-hx, hx, z1, hz), (-hx, x0, z0, z1), (x1, hx, z0, z1)):
                    if b - a > 1e-3 and d - c > 1e-3:
                        add('solid', side, ((a + b) / 2, y, (c + d) / 2), (b - a, t, d - c))
                # ring frame, flush with slab
                cx, cz = hatch.offset, hatch.offsetZ
                add('solid', 'hframe', (cx, y, cz - az - f / 2), (2 * (ax + f), t, f))
                add('solid', 'hframe', (cx, y, cz + az + f / 2), (2 * (ax + f), t, f))
                add('solid', 'hframe', (cx - ax - f / 2, y, cz), (f, t, 2 * az))
                add('solid', 'hframe', (cx + ax + f / 2, y, cz), (f, t, 2 * az))
                add('membrane', 'mem', (cx, y, cz), (2 * ax, MEMBRANE_T, 2 * az), hatch.sid)
        # walls
        h = s[1]
        for side in ('North', 'South', 'East', 'West'):
            tangent = np.array(TANGENT[side], float)
            normal = np.array(NORMAL[side], float)
            if side in ('North', 'South'):
                nd, length = s[2] / 2 + t / 2, s[0] + 2 * t
            else:
                nd, length = s[0] / 2 + t / 2, s[2]
            wc = normal * nd
            openings = []
            for d in self.doors:
                if d.wall != side:
                    continue
                if d.upright_floor():
                    half = d.w / 2 + d.f
                    openings.append((d.offset - half, d.offset + half, 0.0, d.h + d.f, d, None))
                else:
                    a, b, c, e = d.wall_opening_box()
                    openings.append((a, b, c, e, d, None))
            for w in self.windows:
                if w.wall == side:
                    openings.append((w.mn, w.mx, w.bottom, w.top, None, w))
            openings.sort(key=lambda o: (o[0], o[2]))

            def seg(fr, to, bot, top):
                if to - fr < 1e-3 or top - bot < 1e-3:
                    return
                c = wc + tangent * ((fr + to) / 2) + np.array([0, (bot + top) / 2, 0])
                add('solid', f'Wall_{side}', c, axis_size(tangent, normal, to - fr, top - bot, t))

            cursor = -length / 2
            i = 0
            while i < len(openings):
                cmax = openings[i][1]
                j = i + 1
                while j < len(openings) and openings[j][0] < cmax:
                    cmax = max(cmax, openings[j][1]); j += 1
                cmin = openings[i][0]
                seg(cursor, cmin, 0, h)
                holes = sorted(openings[i:j], key=lambda o: o[2])
                for k, hole in enumerate(holes):
                    if k == 0:
                        seg(cmin, cmax, 0, hole[2])
                    above = holes[k + 1][2] if k + 1 < len(holes) else h
                    seg(cmin, cmax, hole[3], above)
                    if hole[4] is not None:
                        self._door_frame(hole[4], wc, tangent, normal, add, axis_size)
                    else:
                        self._window(hole[5], wc, tangent, normal, add, axis_size)
                cursor = cmax
                i = j
            seg(cursor, length / 2, 0, h)
        return out

    def _door_frame(self, d, wc, tangent, normal, add, axis_size):
        f, t = d.f, self.t
        depth = t + 0.1
        if d.upright_floor():
            jh = d.h + f
            hc = d.w / 2
            add('solid', 'jamb', wc + tangent * (d.offset - hc - f / 2) + [0, jh / 2, 0], axis_size(tangent, normal, f, jh, depth))
            add('solid', 'jamb', wc + tangent * (d.offset + hc + f / 2) + [0, jh / 2, 0], axis_size(tangent, normal, f, jh, depth))
            add('solid', 'head', wc + tangent * d.offset + [0, d.h + f / 2, 0], axis_size(tangent, normal, d.w, f, depth))
            c = tangent * d.offset + wc + [0, d.h / 2, 0]
            add('membrane', 'mem', c, axis_size(tangent, normal, d.w, d.h, MEMBRANE_T), d.sid)
            return
        u = d.local_up()
        v = tangent if abs(u[1]) > 0.5 else np.array([0, 1.0, 0])
        jl = d.h + f
        vext = d.h if abs(u[1]) > 0.5 else d.w
        oc = wc + tangent * d.offset + np.array([0, d.elevation + vext / 2, 0])
        A = np.abs
        add('solid', 'jamb', oc + u * (f / 2) + v * (-(d.w / 2 + f / 2)), A(u) * jl + A(v) * f + A(normal) * depth)
        add('solid', 'jamb', oc + u * (f / 2) + v * (d.w / 2 + f / 2), A(u) * jl + A(v) * f + A(normal) * depth)
        add('solid', 'head', oc + u * (d.h / 2 + f / 2), A(u) * f + A(v) * d.w + A(normal) * depth)
        add('membrane', 'mem', oc, A(u) * d.h + A(v) * d.w + A(normal) * MEMBRANE_T, d.sid)

    def _window(self, w, wc, tangent, normal, add, axis_size):
        f = w.f
        depth = self.t + 0.1
        mid = w.elevation + w.h / 2

        def C(a, up):
            return wc + tangent * a + np.array([0, up, 0])
        if f > 0:
            add('solid', 'wframe', C(w.offset - w.w / 2 - f / 2, mid), axis_size(tangent, normal, f, w.h + 2 * f, depth))
            add('solid', 'wframe', C(w.offset + w.w / 2 + f / 2, mid), axis_size(tangent, normal, f, w.h + 2 * f, depth))
            add('solid', 'wframe', C(w.offset, w.elevation - f / 2), axis_size(tangent, normal, w.w, f, depth))
            add('solid', 'wframe', C(w.offset, w.elevation + w.h + f / 2), axis_size(tangent, normal, w.w, f, depth))
        add('glass', 'glass', C(w.offset, mid), axis_size(tangent, normal, w.w, w.h, GLASS_T))

    def eye_points(self, guard):
        hx, hz = self.size[0] / 2 - RADIUS - 0.01, self.size[2] / 2 - RADIUS - 0.01
        step = 0.25 if guard else 0.5
        xs = np.arange(-hx, hx + 1e-6, step)
        zs = np.arange(-hz, hz + 1e-6, step)
        xs = np.unique(np.concatenate([xs, [-hx, hx]]))
        zs = np.unique(np.concatenate([zs, [-hz, hz]]))
        heights = [1.65, 2.2, 2.75, 3.3] if guard else [EYE]
        pts = [(x, y, z) for x in xs for z in zs for y in heights]
        if guard:
            # standing in the recess of a wall doorway (capsule centre may reach the wall centre plane)
            for d in self.doors:
                if d.hatch or not d.upright_floor():
                    continue
                tangent = np.array(TANGENT[d.wall], float)
                normal = np.array(NORMAL[d.wall], float)
                half_in = (self.size[2] if d.wall in ('North', 'South') else self.size[0]) / 2
                for depth in (half_in - 0.2, half_in, half_in + self.t / 2 - 0.01):
                    for a in np.linspace(d.offset - d.w / 2 + RADIUS, d.offset + d.w / 2 - RADIUS, 4):
                        for y in heights[:3]:
                            p = tangent * a + normal * depth + np.array([0, y, 0])
                            pts.append(tuple(p))
        return np.array(pts) + self.pos


class LevelModel:
    def __init__(self, path_or_dict):
        d = json.load(open(path_or_dict)) if isinstance(path_or_dict, str) else path_or_dict
        self.d = d
        self.rooms = [Room(r) for r in d['rooms']]
        self.by_id = {r.rid: r for r in self.rooms}
        self.doors = {dr.sid: dr for r in self.rooms for dr in r.doors}
        self.boxes = []
        for r in self.rooms:
            self.boxes.extend(r.boxes())
        self.lo = np.array([b[2] for b in self.boxes])
        self.hi = np.array([b[3] for b in self.boxes])
        self.kind = np.array([0 if b[0] == 'solid' else (1 if b[0] == 'glass' else 2) for b in self.boxes])

    def ray_hits(self, O, D, L):
        """O, D: (N,3); L: (N,). Returns (blocked_solid, blocked_membrane, glass) boolean arrays: does the segment
        [0, L] hit any solid / membrane / glass box."""
        with np.errstate(divide='ignore', invalid='ignore'):
            inv = 1.0 / D
        t1 = (self.lo[None, :, :] - O[:, None, :]) * inv[:, None, :]
        t2 = (self.hi[None, :, :] - O[:, None, :]) * inv[:, None, :]
        # parallel axes: inside slab -> (-inf, inf), outside -> empty
        par = (D[:, None, :] == 0)
        inside = (O[:, None, :] >= self.lo[None]) & (O[:, None, :] <= self.hi[None])
        tmin_ax = np.where(par, np.where(inside, -np.inf, np.inf), np.minimum(t1, t2))
        tmax_ax = np.where(par, np.where(inside, np.inf, -np.inf), np.maximum(t1, t2))
        tmin = tmin_ax.max(axis=2)
        tmax = tmax_ax.min(axis=2)
        hit = (tmin <= tmax) & (tmax >= 0) & (tmin <= L[:, None])
        solid = (hit & (self.kind[None] == 0)).any(axis=1)
        mem = (hit & (self.kind[None] == 2)).any(axis=1)
        glass = (hit & (self.kind[None] == 1)).any(axis=1)
        return solid, mem, glass

    def target_points(self, door, guard):
        fr = door.frame()
        if guard:
            a = np.linspace(-(fr['w'] / 2 + AIM_MARGIN), fr['w'] / 2 + AIM_MARGIN, 7)
            b = np.linspace(-(fr['h'] / 2 + AIM_MARGIN), fr['h'] / 2 + AIM_MARGIN, 7)
        else:
            a = np.linspace(-(fr['w'] / 2 - 0.15), fr['w'] / 2 - 0.15, 5)
            b = np.linspace(-(fr['h'] / 2 - 0.15), fr['h'] / 2 - 0.15, 5)
        return np.array([fr['center'] + fr['right'] * x + fr['up'] * y for x in a for y in b]), fr

    def visible(self, room, door, guard, want_witness=False):
        """Can a player in `room` discover `door` (in another room) by gaze?"""
        eyes = room.eye_points(guard)
        tgts, fr = self.target_points(door, guard)
        n = fr['normal']
        E = np.repeat(eyes, len(tgts), axis=0)
        T = np.tile(tgts, (len(eyes), 1))
        V = T - E
        dist = np.linalg.norm(V, axis=1)
        D = V / dist[:, None]
        denom = D @ n
        ok = np.abs(denom) >= 1e-3
        t = ((fr['center'] - E) @ n) / np.where(ok, denom, 1)
        ok &= (t > 0) & (t < RANGE)
        stop = t - fr['thickness'] - 0.05
        ok &= stop > 0
        if not ok.any():
            return (False, None) if want_witness else False
        E, D, stop = E[ok], D[ok], stop[ok]
        good = np.zeros(len(E), bool)
        CH = 4000
        for i in range(0, len(E), CH):
            solid, mem, glass = self.ray_hits(E[i:i + CH], D[i:i + CH], stop[i:i + CH])
            blocked = solid | (mem if not guard else False)
            good[i:i + CH] = glass & ~blocked
        if want_witness:
            if good.any():
                k = int(np.argmax(good))
                eye_ok = good.reshape(-1)
                return True, (E[k], D[k], float(eye_ok.mean()))
            return False, None
        return bool(good.any())

    def visibility_table(self, verbose=True):
        table = {}
        for r in self.rooms:
            for sid, d in self.doors.items():
                if d.room is r:
                    continue
                claim, wit = self.visible(r, d, guard=False, want_witness=True)
                guard = claim or self.visible(r, d, guard=True)
                status = 'visible' if claim else ('hidden' if not guard else 'AMBIGUOUS')
                table[(r.rid, sid)] = (status, wit)
        if verbose:
            print_table(self, table)
        return table

    def solver_level(self, start, goal, table, ambiguous='error'):
        from connect_solver import Level
        socks = {}
        for sid, d in self.doors.items():
            socks[sid] = (d.room.rid, 'red' if d.red else 'fixed', d.departable())
        sees = {}
        for (rid, sid), (status, _) in table.items():
            if status == 'AMBIGUOUS' and self.doors[sid].room.rid == start:
                continue  # start-room doors are discovered at level start anyway
            if status == 'AMBIGUOUS' and ambiguous == 'error':
                raise SystemExit(f"AMBIGUOUS sight line {rid} -> {sid}: fix the layout before solving")
            if status == 'visible' or (status == 'AMBIGUOUS' and ambiguous == 'visible'):
                sees.setdefault(rid, set()).add(sid)
        # doors flagged "discovered": true in the JSON start discovered: model as seen from the start room
        for sid, d in self.doors.items():
            for raw in d.room.raw.get('doors', []):
                if raw['socketId'] == sid and raw.get('discovered'):
                    sees.setdefault(start, set()).add(sid)
        links = [(c['a'], c['b']) for c in self.d.get('connections', [])]
        rooms = [r.rid for r in self.rooms]
        return Level(rooms, socks, links, sees, start, goal, allow_self=True), sees


def print_table(model, table):
    print("Door classes (DoorFrame logic, gravity -Y):")
    for sid, d in model.doors.items():
        th = d.threshold()
        print(f"  {sid:14s} room={d.room.rid:8s} wall={d.wall:8s} kind={d.kind:15s} "
              f"threshold={'-' if th is None else f'{th:.2f}'} class={d.door_class():12s} departable={d.departable()}")
    print("Gaze visibility (room -> door in another room):")
    rows = {}
    for (rid, sid), (status, wit) in table.items():
        rows.setdefault(rid, []).append((sid, status, wit))
    for rid, items in rows.items():
        vis = [f"{s}" for s, st, _ in items if st == 'visible']
        amb = [s for s, st, _ in items if st == 'AMBIGUOUS']
        print(f"  {rid:8s} sees: {', '.join(vis) or '-'}" + (f"   AMBIGUOUS: {', '.join(amb)}" if amb else ""))
        for s, st, wit in items:
            if st == 'visible' and wit is not None:
                e, dvec, share = wit
                print(f"      {s}: witness eye ({e[0]:.2f}, {e[1]:.2f}, {e[2]:.2f}) dir ({dvec[0]:.2f}, {dvec[1]:.2f}, {dvec[2]:.2f})"
                      f"; {100 * share:.0f}% of tested (eye, target) rays clear")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('json')
    ap.add_argument('--start', default=None)
    ap.add_argument('--goal', default=None)
    ap.add_argument('--solve', action='store_true')
    ap.add_argument('--ambiguous', default='error', choices=['error', 'visible', 'hidden'],
                    help="how to feed AMBIGUOUS pairs to the solver (start-room doors are always skipped)")
    ap.add_argument('--table-cache', default=None, help='pickle file to reuse a computed visibility table')
    a = ap.parse_args()
    m = LevelModel(a.json)
    import pickle
    if a.table_cache and os.path.exists(a.table_cache):
        table = pickle.load(open(a.table_cache, 'rb'))
        print_table(m, table)
    else:
        table = m.visibility_table()
        if a.table_cache:
            pickle.dump(table, open(a.table_cache, 'wb'))
    if a.solve:
        from solver_analysis import analyze, first_moves, print_frontier
        start = a.start or next(r.rid for r in m.rooms if inside(r, v3(m.d['playerSpawn']['position'])))
        goal = a.goal or m.d['goal']['roomId']
        L, sees = m.solver_level(start, goal, table, a.ambiguous)
        print("solver sees =", {k: sorted(v) for k, v in sees.items()})
        res = analyze(L, os.path.basename(a.json))
        print("  first moves:", first_moves(L, res))
        print_frontier(L, res)


def inside(room, p):
    lo, hi = room.outer_bounds()
    return bool(np.all(p >= lo - 1e-6) and np.all(p <= hi + 1e-6))


if __name__ == '__main__':
    main()
