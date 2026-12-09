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
PLAYER_STEP_HEIGHT = 0.3  # PlayerTuning.stepHeight
AIM_MARGIN = 0.2
RANGE = 40.0
MEMBRANE_T = 0.05
GLASS_T = 0.03
EYE = 1.65
RADIUS = 0.35


def v3(d):
    if not isinstance(d, dict):
        return np.asarray(d, float)
    return np.array([d.get('x', 0.0), d.get('y', 0.0), d.get('z', 0.0)], float)


TANGENT = {'North': (1, 0, 0), 'South': (1, 0, 0), 'East': (0, 0, 1), 'West': (0, 0, 1)}
NORMAL = {'North': (0, 0, 1), 'South': (0, 0, -1), 'East': (1, 0, 0), 'West': (-1, 0, 0),
          'Ceiling': (0, 1, 0), 'Floor': (0, -1, 0)}
UPVEC = {'North': (0, 0, 1), 'South': (0, 0, -1), 'East': (1, 0, 0), 'West': (-1, 0, 0),
         'Ceiling': (0, 1, 0), 'Floor': (0, -1, 0)}


def opening_fits(frame, center, size):
    """ObjectTraversal.Fits: lateral 1 mm tolerance, separate from pass-rule slack."""
    d = np.asarray(center) - frame['center']
    return (abs(np.dot(d, frame['right'])) <= frame['w'] / 2 - size / 2 + .001
            and abs(np.dot(d, frame['up'])) <= frame['h'] / 2 - size / 2 + .001)


def object_exit_position(source, target, center, size):
    """ObjectTraversal.ExitPosition, including the 1 cm inward skin."""
    from beam_model import rigid_rotation
    mapped = target['center'] + rigid_rotation(source, target) @ (np.asarray(center) - source['center'])
    inner = target['center'] - target['normal'] * target['thickness'] / 2
    d, half = mapped - inner, size / 2
    a = np.clip(np.dot(d, target['right']), -max(0., target['w'] / 2 - half), max(0., target['w'] / 2 - half))
    b = np.clip(np.dot(d, target['up']), -max(0., target['h'] / 2 - half), max(0., target['h'] / 2 - half))
    depth = np.clip(np.dot(d, -target['normal']), half + .01, max(half + .01, 1. - half))
    return inner + target['right'] * a + target['up'] * b - target['normal'] * depth


def distance_to_opening(frame, center):
    """DoorTraversalSolver.DistanceToOpening for a point (the box centre)."""
    d = np.asarray(center) - frame['center']
    x = max(0., abs(np.dot(d, frame['right'])) - frame['w'] / 2)
    y = max(0., abs(np.dot(d, frame['up'])) - frame['h'] / 2)
    return float(np.sqrt(x * x + y * y + np.dot(d, frame['normal']) ** 2))


def exit_box(frame):
    """World AABB of GetExitBox, shrunk 5 cm on each door-local axis."""
    center = frame['center'] - frame['normal'] * (frame['thickness'] / 2 + .5)
    half = (np.abs(frame['right']) * max(.01, frame['w'] / 2 - .05)
            + np.abs(frame['up']) * max(.01, frame['h'] / 2 - .05) + np.abs(frame['normal']) * .45)
    return center, half


class Door:
    def __init__(self, d, room, standing=None):
        self.raw = d
        self.sid = d['socketId']
        self.room = room
        self.kind = d.get('kind') or 'Fixed'
        if standing is not None:
            sd, sign = standing
            facing = str(sd['facing']).strip().capitalize()
            self.standing = True
            self.standing_id = sd.get('id')
            self.standing_center = v3(sd.get('center', (0.0, 0.0, 0.0)))
            self.standing_facing = facing
            self.standing_f = np.array(NORMAL[facing], float)
            self.standing_normal = sign * self.standing_f
            self.standing_sids = (sd['front']['socketId'], sd['back']['socketId'])
            self.standing_thickness = 0.2
            self.wall = 'Standing'
            self.offset = 0.0
            self.offsetZ = 0.0
            self.elevation = 0.0
            self.up = None
            self.w = 2.2
            self.h = 2.2
            self.f = 0.15
            self.hatch = False
        else:
            self.standing = False
            self.standing_sids = ()
            self.wall = d['wall']
            self.offset = d.get('offset', 0.0)
            self.offsetZ = d.get('offsetZ', 0.0)
            self.elevation = d.get('elevation', 0.0)
            self.up = d.get('up')
            self.w = d.get('width', 2.2)
            self.h = d.get('height', 2.2)
            self.f = 0.0 if self.kind.lower() in ('fold', 'cut') else d.get('frameThickness', 0.15)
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
    def frame(self, pose=None):
        r = self.room
        if self.standing:
            c = self.standing_center + np.array([0.0, self.h / 2, 0.0])
            n = self.standing_normal
            up = np.array([0.0, 1.0, 0.0])
            thickness = self.standing_thickness
        else:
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
            thickness = t
        from pose24 import ALL24
        matrix = ALL24[r.pose if pose is None else pose]
        up, n = matrix @ up, matrix @ n
        right = np.cross(up, n)
        return dict(center=r.world_point(c, pose), normal=n, up=up, right=right, w=self.w, h=self.h, thickness=thickness)

    def door_class(self, pose=None):
        """DoorFrame.Class from the current world frame and the cell gravity."""
        fr = self.frame(pose)
        facing = np.dot(fr['normal'], self.room.gravity)
        if facing > 0.5:
            return 'FloorHatch'
        if facing < -0.5:
            return 'CeilingHatch'
        return 'LowWall' if self.threshold(pose) <= MAX_REACHABLE_THRESHOLD else 'HighWall'

    def threshold(self, pose=None):
        fr = self.frame(pose)
        g = self.room.gravity
        vhalf = abs(np.dot(fr['up'], g)) * self.h / 2 + abs(np.dot(fr['right'], g)) * self.w / 2
        return float(np.dot(fr['center'] + g * vhalf - self.room.floor_point(pose), -g))

    def departable(self, pose=None):
        return self.door_class(pose) in ('LowWall', 'FloorHatch')

    def supported_departure(self, pose, climb, highest, surfaces):
        """A raised wall opening needs a reachable top at its interior edge."""
        fr = self.frame(pose)
        down = self.room.gravity
        facing = float(np.dot(fr['normal'], down))
        if abs(facing) > 0.5:
            return facing > 0
        sill = self.threshold(pose)
        if sill <= climb + 1e-6:
            return True
        if sill > highest + PLAYER_STEP_HEIGHT + 1e-6:
            return False
        inward = fr['center'] - fr['normal'] * fr['thickness'] / 2
        lateral = np.cross(fr['normal'], down)
        half_width = (abs(np.dot(fr['right'], lateral)) * fr['w']
                      + abs(np.dot(fr['up'], lateral)) * fr['h']) / 2
        floor = self.room.floor_point(pose)
        for lo, hi in surfaces:
            center, half = (lo + hi) / 2, (hi - lo) / 2
            top = float(np.dot(center - floor, -down) + np.dot(half, np.abs(down)))
            if not sill - PLAYER_STEP_HEIGHT - 1e-6 <= top <= min(highest, sill) + 1e-6:
                continue
            if (abs(np.dot(center - inward, fr['normal'])) <= np.dot(half, np.abs(fr['normal'])) + 1e-6
                    and abs(np.dot(center - inward, lateral)) < np.dot(half, np.abs(lateral)) + half_width - 1e-6):
                return True
        return False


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
        self.exterior = str(d.get('type', 'Room')).lower() == 'exterior'   # Ch4: the playground (open cell, ground slab only)
        self.pos = v3(d['position'])
        self.size = v3(d['size'])
        self.t = d.get('wallThickness', 0.25)
        self.ceiling = d.get('ceiling', False)
        from pose24 import initial
        self.rotation = d.get('rotation') or {}
        self.axes = tuple(a.upper() for a in self.rotation.get('allowedAxes', []))
        self.pose = initial(self.rotation) if self.axes else 0
        self.gravity = v3(d.get('gravity', [0, -1, 0]))
        if not np.isfinite(self.gravity).all() or np.linalg.norm(self.gravity) == 0:
            raise ValueError(f'{self.rid}: invalid cell gravity')
        self.gravity = self.gravity / np.linalg.norm(self.gravity)
        self.doors = [Door(x, self) for x in d.get('doors', [])]
        for sd in d.get('standingDoors', []):
            for face_name, sign in (('front', -1.0), ('back', 1.0)):
                self.doors.append(Door(sd[face_name], self, standing=(sd, sign)))
        self.windows = [Window(x) for x in d.get('windows', [])]
        self.raw = d

    @property
    def pivot(self):
        return np.array([0, self.size[1] / 2, 0])

    def world_point(self, local, pose=None):
        from pose24 import ALL24
        return self.pos + self.pivot + ALL24[self.pose if pose is None else pose] @ (np.asarray(local) - self.pivot)

    def floor_point(self, pose=None):
        from pose24 import ALL24
        down = ALL24[self.pose if pose is None else pose].T @ self.gravity
        return self.pos + self.pivot + self.gravity * (np.abs(down) @ self.size / 2)

    def outer_bounds(self):
        t = self.t
        lo = self.pos + np.array([-self.size[0] / 2 - t, -t, -self.size[2] / 2 - t])
        hi = self.pos + np.array([self.size[0] / 2 + t, self.size[1] + (t if self.ceiling else 0), self.size[2] / 2 + t])
        return lo, hi

    # ---- collision boxes, room-local then world: list of (kind, name, lo, hi); kind solid|glass|membrane
    def boxes(self, pose=None):
        out = []
        t, s = self.t, self.size

        def add(kind, name, center, size, sid=None):
            c = np.asarray(center, float)
            z = np.abs(np.asarray(size, float))
            if np.any(z <= 0):
                return
            out.append((kind, name, c - z / 2, c + z / 2, sid))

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
        # Greybox's frame CollisionSize is flush with the wall. Fold frames and
        # aperture rims are visual only; Cut panels have the full wall thickness.
        for door in self.doors:
            if not door.standing and door.kind.lower() == 'cut':
                for i, (kind, name, lo, hi, sid) in enumerate(out):
                    if sid == door.sid:
                        c = (lo + hi) / 2
                        z = hi - lo + np.abs(NORMAL[door.wall]) * (t - MEMBRANE_T)
                        out[i] = (kind, name, c - z / 2, c + z / 2, sid)
        # Standing doors (Ch6 §3): two posts + lintel (0.2 deep) + two single-sided membranes (±0.01 m).
        for door in self.doors:
            if not door.standing:
                continue
            f, depth = door.f, door.standing_thickness
            F = door.standing_f
            T = np.array(TANGENT[door.standing_facing], float)
            c = door.standing_center
            if np.dot(door.standing_normal, F) < 0:  # add panel posts + lintel once per standing door (on front face)
                jh = door.h + f
                hc = door.w / 2
                add('solid', 'jamb', c - T * (hc + f / 2) + [0, jh / 2, 0], axis_size(T, F, f, jh, depth))
                add('solid', 'jamb', c + T * (hc + f / 2) + [0, jh / 2, 0], axis_size(T, F, f, jh, depth))
                add('solid', 'head', c + [0, door.h + f / 2, 0], axis_size(T, F, door.w, f, depth))
            mc = c - door.standing_normal * 0.01 + [0, door.h / 2, 0]
            add('membrane', 'mem', mc, axis_size(T, F, door.w, door.h, 0.02), door.sid)
        out.extend(self.fixture_boxes())
        out = self._cut_apertures(out)
        from pose24 import ALL24
        matrix = ALL24[self.pose if pose is None else pose]
        result = []
        for kind, name, lo, hi, sid in out:
            c = self.world_point((lo + hi) / 2, pose)
            half = np.abs(matrix) @ ((hi - lo) / 2)
            result.append((kind, name, c - half, c + half, sid))
        return result

    def _door_frame(self, d, wc, tangent, normal, add, axis_size):
        f, t = d.f, self.t
        depth = t
        if d.kind.lower() in ('fold', 'cut') or f <= 0:
            fr = d.frame(0)
            c = fr['center'] - self.pos
            z = np.abs(fr['right']) * d.w + np.abs(fr['up']) * d.h + np.abs(normal) * MEMBRANE_T
            add('membrane', 'mem', c, z, d.sid)
            return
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

    def fixture_boxes(self):
        """GreyboxRoomSolver.AddFixture/GetTrayGeometry; sensor paint has no collider."""
        out = []
        for f in self.raw.get('fixtures', []):
            kind = f.get('type', 'Block').lower()
            if kind == 'sensor':
                continue
            if kind == 'block':
                c, size = v3(f['center']), v3(f['size'])
                out.append(('solid', 'Fixture_' + f['id'], c - size / 2, c + size / 2, None))
                continue
            if kind != 'tray':
                raise ValueError(f"Unknown fixture type {kind}")
            side = f['face']
            n = -np.array(NORMAL[side], float)
            a = np.array(TANGENT.get(side, (1, 0, 0)), float)
            b = np.array((0, 0, 1) if side in ('Floor', 'Ceiling') else (0, 1, 0), float)
            raw = v3(f['center'])
            c = self.pivot + np.array(NORMAL[side]) * self.size / 2
            c += a * raw[0] + b * (raw[2] if side in ('Floor', 'Ceiling') else raw[1] - self.size[1] / 2)
            inner, rim, depth = f.get('inner', 1.6), f.get('rim', .2), f.get('depth', .6)
            for axis, across, length in ((b, a, inner + 2 * rim), (a, b, inner)):
                size = np.abs(axis) * rim + np.abs(across) * length + np.abs(n) * depth
                for sign in (-1, 1):
                    center = c + n * depth / 2 + sign * axis * (inner + rim) / 2
                    out.append(('solid', 'Fixture_' + f['id'], center - size / 2, center + size / 2, None))
        return out

    def aperture_center(self, aperture):
        side = aperture['wall']
        n = np.array(NORMAL[side], float)
        a = np.array(TANGENT.get(side, (1, 0, 0)), float)
        b = np.array((0, 0, 1) if side in ('Floor', 'Ceiling') else (0, 1, 0), float)
        return (self.pivot + n * (self.size + self.t) / 2 + a * aperture.get('offset', 0)
                + b * (aperture.get('offsetZ', 0) if side in ('Floor', 'Ceiling')
                       else aperture.get('elevation', 0) - self.size[1] / 2))

    def _cut_apertures(self, boxes):
        for aperture in self.raw.get('apertures', []):
            normal = np.abs(NORMAL[aperture['wall']])
            center = self.aperture_center(aperture)
            half = ((1 - normal) * aperture.get('size', 1.2) + normal * (self.t + .2)) / 2
            h0, h1 = center - half, center + half
            axes = [i for i in range(3) if not normal[i]]
            a, b = axes
            out = []
            for kind, name, lo, hi, sid in boxes:
                if name not in ('Floor', 'Ceiling') and not name.startswith(('Wall_', 'Aperture_')):
                    out.append((kind, name, lo, hi, sid))
                    continue
                if np.any(hi < h0) or np.any(lo > h1):
                    out.append((kind, name, lo, hi, sid))
                    continue
                x0, x1 = max(lo[a], h0[a]), min(hi[a], h1[a])
                y0, y1 = max(lo[b], h0[b]), min(hi[b], h1[b])
                if x1 - x0 < .001 or y1 - y0 < .001:
                    out.append((kind, name, lo, hi, sid))
                    continue
                for l, r, bottom, top in ((lo[a], x0, lo[b], hi[b]), (x1, hi[a], lo[b], hi[b]),
                                           (x0, x1, lo[b], y0), (x0, x1, y1, hi[b])):
                    if r - l < .001 or top - bottom < .001:
                        continue
                    low, high = lo.copy(), hi.copy()
                    low[a], high[a], low[b], high[b] = l, r, bottom, top
                    out.append((kind, 'Aperture_' + name, low, high, sid))
            boxes = out
        return boxes

    def eye_points(self, guard):
        g = np.asarray(self.gravity, float)
        axis = int(np.argmax(np.abs(g)))
        if not self.axes and not (axis == 1 and g[1] < 0) and abs(abs(g[axis]) - 1) < 1e-9:
            # Fixed room with sideways (or +Y) cell gravity, e.g. the chapter 4 shaft: the eye grid lies above the face
            # the player stands on, not above the room's -Y floor (first written as c4_school/gravity_gaze.py).
            lo = np.array([-self.size[0] / 2, 0.0, -self.size[2] / 2])
            hi = np.array([self.size[0] / 2, self.size[1], self.size[2] / 2])
            step = 0.25 if guard else 0.5
            heights = [1.65, 2.2, 2.75, 3.3] if guard else [EYE]
            others = [a for a in range(3) if a != axis]
            grids = []
            for a in others:
                a0, a1 = lo[a] + RADIUS + 0.01, hi[a] - RADIUS - 0.01
                grids.append(np.unique(np.concatenate([np.arange(a0, a1 + 1e-6, step), [a0, a1]])))
            floor = lo[axis] if g[axis] < 0 else hi[axis]
            up = -np.sign(g[axis])
            pts = []
            for u in grids[0]:
                for v in grids[1]:
                    for h in heights:
                        q = np.zeros(3)
                        q[others[0]], q[others[1]], q[axis] = u, v, floor + up * h
                        pts.append(q)
            return np.array(pts) + self.pos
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
                if d.hatch or d.standing or not d.upright_floor():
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
        if isinstance(path_or_dict, (str, os.PathLike)):
            with open(path_or_dict) as source:
                d = json.load(source)
        else:
            d = path_or_dict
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

    def ray_hits(self, O, D, L, mask=None):
        """O, D: (N,3); L: (N,). Returns (blocked_solid, blocked_membrane, glass) boolean arrays: does the segment
        [0, L] hit any solid / membrane / glass box. `mask` restricts the boxes considered (exact when every box it
        drops lies outside the segments' bounding box)."""
        lo, hi, kind = (self.lo, self.hi, self.kind) if mask is None else (self.lo[mask], self.hi[mask], self.kind[mask])
        with np.errstate(divide='ignore', invalid='ignore'):
            inv = 1.0 / D
        t1 = (lo[None, :, :] - O[:, None, :]) * inv[:, None, :]
        t2 = (hi[None, :, :] - O[:, None, :]) * inv[:, None, :]
        # parallel axes: inside slab -> (-inf, inf), outside -> empty
        par = (D[:, None, :] == 0)
        inside = (O[:, None, :] >= lo[None]) & (O[:, None, :] <= hi[None])
        tmin_ax = np.where(par, np.where(inside, -np.inf, np.inf), np.minimum(t1, t2))
        tmax_ax = np.where(par, np.where(inside, np.inf, -np.inf), np.maximum(t1, t2))
        tmin = tmin_ax.max(axis=2)
        tmax = tmax_ax.min(axis=2)
        hit = (tmin <= tmax) & (tmax >= 0) & (tmin <= L[:, None])
        solid = (hit & (kind[None] == 0)).any(axis=1)
        mem = (hit & (kind[None] == 2)).any(axis=1)
        glass = (hit & (kind[None] == 1)).any(axis=1)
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
        if getattr(self, 'opening_cull', False) and not room.axes:
            # Chapter 7 (2026-12-09, opt-in): a sight line from inside a fixed room leaves it through one of its windows
            # or door openings (a membrane only blocks the claim, guard rays may pass it), so a ray that crosses none of
            # them is blocked by a wall: dropped before the box test (exact). Eyes outside the interior (doorway
            # recess points) are kept.
            keep = self._through_openings(room, E, D, stop + fr['thickness'] + 0.05)
            if not keep.any():
                return (False, None) if want_witness else False
            E, D, stop = E[keep], D[keep], stop[keep]
        # Only boxes overlapping the bounding box of all eye and target points can meet a sight segment (exact cull).
        cull = getattr(self, 'opening_cull', False)
        hull_lo = np.minimum((E if cull else eyes).min(axis=0), tgts.min(axis=0)) - 1e-6
        hull_hi = np.maximum((E if cull else eyes).max(axis=0), tgts.max(axis=0)) + 1e-6
        mask = np.all(self.lo <= hull_hi, axis=1) & np.all(self.hi >= hull_lo, axis=1)
        good = np.zeros(len(E), bool)
        CH = 4000
        for i in range(0, len(E), CH):
            solid, mem, glass = self.ray_hits(E[i:i + CH], D[i:i + CH], stop[i:i + CH], mask)
            blocked = solid | (mem if not guard else False)
            good[i:i + CH] = glass & ~blocked
            if cull and not want_witness and good[i:i + CH].any():
                return True   # chapter 7 (opt-in): the first clear line settles the claim
        if want_witness:
            if good.any():
                k = int(np.argmax(good))
                eye_ok = good.reshape(-1)
                return True, (E[k], D[k], float(eye_ok.mean()))
            return False, None
        return bool(good.any())

    def _through_openings(self, room, E, D, L):
        lo = room.pos + np.array([-room.size[0] / 2, 0.0, -room.size[2] / 2])
        hi = room.pos + np.array([room.size[0] / 2, room.size[1], room.size[2] / 2])
        keep = ~np.all((E >= lo - 1e-6) & (E <= hi + 1e-6), axis=1)
        rects = []
        for w in room.windows:
            n, tan = np.array(NORMAL[w.wall], float), np.array(TANGENT[w.wall], float)
            half_in = (room.size[0] if w.wall in ('East', 'West') else room.size[2]) / 2
            c = room.pos + n * (half_in + room.t / 2) + tan * w.offset + np.array([0, w.elevation + w.h / 2, 0])
            rects.append((c, n, tan, np.array([0.0, 1.0, 0.0]), w.w / 2 + 0.02, w.h / 2 + 0.02))
        for d in room.doors:
            fr = d.frame(room.pose)
            rects.append((np.asarray(fr['center'], float), np.asarray(fr['normal'], float), np.asarray(fr['right'], float),
                          np.asarray(fr['up'], float), fr['w'] / 2 + 0.02, fr['h'] / 2 + 0.02))
        for c, n, r, u, hw, hh in rects:
            denom = D @ n
            with np.errstate(divide='ignore', invalid='ignore'):
                t = ((c - E) @ n) / denom
            p = E + D * t[:, None]
            keep |= (denom > 1e-9) & (t > 0) & (t <= L) & (np.abs((p - c) @ r) <= hw) & (np.abs((p - c) @ u) <= hh)
        return keep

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
            if d.raw.get('discovered'):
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
