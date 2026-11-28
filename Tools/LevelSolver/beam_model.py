"""Centre-ray port of LightBeamSolver and PhysicsBeamWorld (no Unity dependency)."""
from dataclasses import dataclass
import numpy as np
from physical_model import NORMAL, TANGENT, UPVEC, v3
from pose24 import ALL24

MAX_DOOR_HOPS = 4
MAX_LENGTH = 60.0
FACING_THRESHOLD = .2


def unit(vector):
    vector = np.asarray(vector, float)
    length = np.linalg.norm(vector)
    return vector / length if length else vector


def rigid_rotation(source, target):
    """L_target * Flip(local Y, 180) * inverse(L_source)."""
    def basis(frame):
        return np.column_stack([frame['right'], frame['up'], frame['normal']])
    return basis(target) @ np.diag([-1, 1, -1]) @ basis(source).T


def gravity_compatible(source, target, source_gravity, target_gravity):
    return float(np.dot(rigid_rotation(source, target) @ source_gravity, target_gravity)) > .99


@dataclass
class Sensor:
    id: str
    center: np.ndarray
    normal: np.ndarray
    radius: float = .4


@dataclass
class Hit:
    kind: str
    id: str
    point: np.ndarray
    normal: np.ndarray
    distance: float


@dataclass
class Trace:
    segments: list
    lit_sensor: str = None
    hops: int = 0
    passed: tuple = ()      # door socket ids the beam passed through (entry and exit side)


class BeamWorld:
    """boxes: (kind, name, lo, hi, socket); glass/player never block.

    Frames are world-space Door.frame dictionaries; physical contains opened Cut
    socket ids. All connected membranes are skipped, regardless of power.
    """
    def __init__(self, boxes=(), doors=None, partners=None, sensors=(), physical=()):
        self.doors = doors or {}
        self.partners = partners or {}
        self.sensors = sensors
        self.physical = frozenset(physical)
        boxes = [b for b in boxes if b[0] not in ('glass', 'player')
                 and not (b[0] == 'membrane' and b[4] in self.partners)]
        self.lo = np.array([b[2] for b in boxes], float).reshape(-1, 3)
        self.hi = np.array([b[3] for b in boxes], float).reshape(-1, 3)

    def raycast(self, origin, direction, distance):
        nearest, hit = distance + 1, None
        if len(self.lo):
            parallel = np.abs(direction) < 1e-12
            inverse = np.divide(1., direction, out=np.zeros(3), where=~parallel)
            a, b = (self.lo - origin) * inverse, (self.hi - origin) * inverse
            inside = (origin >= self.lo) & (origin <= self.hi)
            lower = np.where(parallel, np.where(inside, -np.inf, np.inf), np.minimum(a, b))
            upper = np.where(parallel, np.where(inside, np.inf, -np.inf), np.maximum(a, b))
            near, far = lower.max(axis=1), upper.min(axis=1)
            # Physics.Raycast ignores colliders containing the ray origin.
            valid = (near >= 0) & (near <= far) & (near <= distance)
            if valid.any():
                nearest = float(np.min(near[valid]))
                hit = Hit('blocker', None, origin + direction * nearest, -direction, nearest)
        for sid, frame in self.doors.items():
            facing = np.dot(direction, frame['normal'])
            if facing <= 1e-6:
                continue
            t = np.dot(frame['center'] - origin, frame['normal']) / facing
            if t <= .0001 or t > distance or t >= nearest:
                continue
            offset = origin + direction * t - frame['center']
            if abs(np.dot(offset, frame['right'])) > frame['w'] / 2 or abs(np.dot(offset, frame['up'])) > frame['h'] / 2:
                continue
            nearest = float(t)
            hit = Hit('door', sid, origin + direction * t, frame['normal'], nearest)
        for sensor in self.sensors:
            dot = np.dot(direction, sensor.normal)
            if abs(dot) < 1e-6:
                continue
            t = np.dot(sensor.center - origin, sensor.normal) / dot
            if t <= .0001 or t > distance or t >= nearest:
                continue
            point = origin + direction * t
            if np.dot(point - sensor.center, point - sensor.center) > sensor.radius ** 2:
                continue
            nearest = float(t)
            hit = Hit('sensor', sensor.id, point, sensor.normal, nearest)
        return hit

    def pass_door(self, sid, point, direction):
        if sid not in self.partners:
            return None
        if sid in self.physical:
            return point + direction * .001, direction
        source, target = self.doors[sid], self.doors[self.partners[sid]]
        matrix = rigid_rotation(source, target)
        out_dir = unit(matrix @ direction)
        return target['center'] + matrix @ (point - source['center']) + out_dir * .001, out_dir


def aperture_admits(normal, sun):
    return float(np.dot(unit(normal), -unit(sun))) > FACING_THRESHOLD


def trace(origin, direction, world):
    origin, direction = np.asarray(origin, float), unit(direction)
    remaining, hops, segments, passed = MAX_LENGTH, 0, [], []
    while remaining > 0 and np.dot(direction, direction) > 0:
        hit = world.raycast(origin, direction, remaining)
        distance = min(max(hit.distance, 0), remaining) if hit else remaining
        segments.append((origin.copy(), hit.point if hit else origin + direction * distance))
        remaining -= distance
        if not hit or hit.distance > distance:
            break
        if hit.kind == 'sensor':
            lit = hit.id if np.dot(unit(hit.normal), -direction) > FACING_THRESHOLD else None
            return Trace(segments, lit, hops, tuple(passed))
        if remaining <= 0 or hit.kind != 'door' or hops >= MAX_DOOR_HOPS:
            break
        mapped = world.pass_door(hit.id, hit.point, direction)
        if mapped is None:
            break
        hops += 1
        passed.extend((hit.id, world.partners[hit.id]))
        origin, direction = mapped
    return Trace(segments, None, hops, tuple(passed))


# ---- Ch4 X2: sun occlusion (port of Spatial/SunOcclusion.cs) ----
SUN_EPS = 1e-4


def _clip(lo, hi, origin, direction):
    """Slab clip of the infinite line origin + t*direction against [lo, hi]: (t0, t1) or None."""
    t0, t1 = -np.inf, np.inf
    for k in range(3):
        o, d = origin[k], direction[k]
        if abs(d) < 1e-9:
            if o < lo[k] or o > hi[k]:
                return None
            continue
        a, b = (lo[k] - o) / d, (hi[k] - o) / d
        if a > b:
            a, b = b, a
        t0, t1 = max(t0, a), min(t1, b)
        if t0 > t1:
            return None
    return t0, t1


class SunRoom:
    """A room's shell in its own frame: outer box, interior (open top without a ceiling) and opening prisms
    (socket id or None, lo, hi, outward normal): apertures, windows, doors (clear opening x wall depth)."""
    def __init__(self, room, index):
        t, s = room.t, room.size
        self.rid, self.room, self.index = room.rid, room, index     # index = position in the level's room list
        self.outer = (np.array([-s[0] / 2 - t, -t, -s[2] / 2 - t]),
                      np.array([s[0] / 2 + t, s[1] + (t if room.ceiling else 0), s[2] / 2 + t]))
        # Without a ceiling the outer box ends at the wall tops (= the interior top), so the top is open.
        self.inner = (np.array([-s[0] / 2, 0., -s[2] / 2]), np.array([s[0] / 2, s[1], s[2] / 2]))
        self.openings = []

        def add(sid, center, size, normal):
            half = np.abs(np.asarray(size, float)) / 2
            self.openings.append((sid, center - half, center + half, np.asarray(normal, float)))
        for a in room.raw.get('apertures', []):
            n = np.array(NORMAL[a['wall']], float)
            add(None, room.aperture_center(a), (1 - np.abs(n)) * a.get('size', 1.2) + np.abs(n) * t, n)
        for w in room.windows:
            n, tangent = np.array(NORMAL[w.wall], float), np.array(TANGENT[w.wall], float)
            nd = (s[2] / 2 + t / 2) if w.wall in ('North', 'South') else (s[0] / 2 + t / 2)
            add(None, tangent * w.offset + n * nd + np.array([0, w.elevation + w.h / 2, 0]),
                tangent * w.w + np.array([0, w.h, 0]) + np.abs(n) * t, n)
        for d in room.doors:
            if d.standing:
                continue
            n, up = np.array(NORMAL[d.wall], float), d.local_up()
            if d.hatch:
                c = np.array([d.offset, s[1] + t / 2 if d.wall == 'Ceiling' else -t / 2, d.offsetZ])
            else:
                tangent = np.array(TANGENT[d.wall], float)
                nd = (s[2] / 2 + t / 2) if d.wall in ('North', 'South') else (s[0] / 2 + t / 2)
                c = tangent * d.offset + n * nd + np.array([0, d.elevation + (d.h if abs(up[1]) > .5 else d.w) / 2, 0])
            right = np.cross(up, n)
            add(d.sid, c, np.abs(right) * d.w + np.abs(up) * d.h + np.abs(n) * t, n)

    def _covered(self, origin, direction, a, b, door_state):
        pa, pb = origin + direction * a, origin + direction * b
        for sid, lo, hi, normal in self.openings:
            if not (np.all(pa >= lo - SUN_EPS) and np.all(pa <= hi + SUN_EPS)
                    and np.all(pb >= lo - SUN_EPS) and np.all(pb <= hi + SUN_EPS)):
                continue
            if sid is None:
                return True
            state = door_state(sid)
            if state == 'open' or (state == 'in' and np.dot(direction, normal) > 0):
                return True
        return False

    def blocks(self, origin, direction, door_state):
        """Ray already local (unit direction toward the sun)."""
        outer = _clip(*self.outer, origin, direction)
        if outer is None:
            return False
        t0, t1 = max(outer[0], 0.), outer[1]
        if t1 - t0 <= SUN_EPS:
            return False
        inner = _clip(*self.inner, origin, direction)
        if inner is None or inner[1] - inner[0] <= SUN_EPS:
            return not self._covered(origin, direction, t0, t1, door_state)
        s0, s1 = max(inner[0], t0), max(inner[1], t0)
        if s0 - t0 > SUN_EPS and not self._covered(origin, direction, t0, s0, door_state):
            return True
        return t1 - s1 > SUN_EPS and not self._covered(origin, direction, s1, t1, door_state)


def sun_occluded(sun_rooms, aperture_rid, origin, sun, poses, door_state, factors=None):
    """First room (level order) whose shell blocks the line from origin toward the sun, or None.
    door_state(sid) -> 'open' (physical) | 'in' (connected: open where the line leaves the room) | 'closed'.
    factors: current scale factor per level room (None = all x1). A scaled room's whole shell, openings included, is
    scaled about its position (the floor-top pivot, as RoomShell scaling), so the line is tested in the x1 frame with
    the offset from the position divided by the factor (Ch5_Night_Amendment §4.5)."""
    toward = -unit(sun)
    for sr in sun_rooms:
        if sr.rid == aperture_rid:
            continue
        r = sr.room
        # poses / factors are per level room; sun_rooms skips exterior cells, so index by the room's own position
        # (zipping the two lists misaligned the rooms after an exterior cell; harmless so far: none of them rotates)
        matrix = ALL24[poses[sr.index]]
        f = 1.0 if factors is None else factors[sr.index]
        local = r.pivot + matrix.T @ ((np.asarray(origin, float) - r.pos) / f - r.pivot)
        if sr.blocks(local, unit(matrix.T @ toward), door_state):
            return sr.rid
    return None


class BeamModel:
    def __init__(self, physical, box_geometry):
        self.model = physical
        self.box_geometry = box_geometry
        self.cache = {}
        self.geometry_cache = {}
        self.sun = unit(v3((physical.d.get('sun') or {}).get('direction', [0, -1, 0])))
        if not np.any(self.sun):
            self.sun = np.array([0., -1., 0.])
        # Ch4 X2: only levels with sun.occlusion build shell models; others trace exactly as before.
        self.occlusion = bool((physical.d.get('sun') or {}).get('occlusion', False))
        # Ch5_Night_Amendment §4.5: apertures[].occlusion = that aperture alone is tested (never with sun.occlusion).
        self.occluding = frozenset(a['id'] for r in physical.rooms for a in r.raw.get('apertures', []) if a.get('occlusion'))
        # Night: the moon (sun.night.direction) replaces the sun for every beam when the state's time is Night.
        night = (physical.d.get('sun') or {}).get('night')
        self.moon = unit(v3(night.get('direction'))) if night else None
        # exterior cells (gravity -Y, validated) are a ground slab only: they never block a line rising to the sun
        self.sun_rooms = [SunRoom(r, k) for k, r in enumerate(physical.rooms)
                          if not r.exterior] if self.occlusion or self.occluding else []
        # Solver assumption (--assume-beam): extra beam origins, each a function poses -> world point. They are traced
        # in the sun direction from that point with fresh hop / length budgets and no occlusion test.
        self.injected = []
        self.reached_cache = {}

    def light(self, time):
        return self.sun if time == 'Day' else self.moon

    def tests_occlusion(self, aid):
        return self.occlusion or aid in self.occluding

    def geometry(self, poses, time='Day'):
        key = poses if time == 'Day' else (poses, time)
        if key not in self.geometry_cache:
            boxes, doors, sensors, apertures = [], {}, [], []
            for room, pose in zip(self.model.rooms, poses):
                matrix = ALL24[pose]
                boxes.extend(room.boxes(pose))
                doors.update((d.sid, d.frame(pose)) for d in room.doors)
                for f in room.raw.get('fixtures', []):
                    if f.get('type', '').lower() == 'sensor':
                        normal = matrix @ -np.array(NORMAL[f['face']], float)
                        sensors.append(Sensor(f['id'], room.world_point(v3(f['center']), pose) + normal * .008, normal))
                for a in room.raw.get('apertures', []):
                    normal = matrix @ np.array(NORMAL[a['wall']], float)
                    if aperture_admits(normal, self.light(time)):
                        apertures.append((room.rid, a['id'], room.world_point(room.aperture_center(a), pose)))
            self.geometry_cache[key] = boxes, doors, sensors, apertures
        return self.geometry_cache[key]

    def lit(self, poses, edges, cuts, placements, time='Day', factors=None):
        key = poses, frozenset(edges), frozenset(cuts), placements
        if time != 'Day' or factors is not None:
            key = key + (time, factors)
        if key not in self.cache:
            boxes, doors, sensors, apertures = self.geometry(poses, time)
            partners = {a: b for edge in edges for a, b in (edge, edge[::-1])}
            physical = {s for edge in cuts for s in edge}
            world = BeamWorld(boxes + self.box_geometry(placements), doors, partners, sensors, physical)
            self.cache[key] = frozenset(t.lit_sensor for t in self._traces(poses, partners, physical, world, apertures,
                                                                            time, factors)
                                        if t.lit_sensor is not None)
        return self.cache[key]

    def _traces(self, poses, partners, physical, world, apertures, time='Day', factors=None):
        origins = [p for rid, aid, p in apertures
                   if not self.tests_occlusion(aid) or self.occluded(poses, partners, physical, rid, p, time, factors) is None]
        origins += [f(poses) for f in self.injected]
        return [trace(origin, self.light(time), world) for origin in origins]

    def reached(self, poses, edges, cuts, placements, time='Day', factors=None):
        """Ids the light reaches: lit sensors, door sockets it passes (both sides) and apertures it crosses (emitting
        apertures included). Used by solve.py's --zone-goal-light."""
        key = poses, frozenset(edges), frozenset(cuts), placements
        if time != 'Day' or factors is not None:
            key = key + (time, factors)
        if key not in self.reached_cache:
            boxes, doors, sensors, apertures = self.geometry(poses, time)
            partners = {a: b for edge in edges for a, b in (edge, edge[::-1])}
            physical = {s for edge in cuts for s in edge}
            world = BeamWorld(boxes + self.box_geometry(placements), doors, partners, sensors, physical)
            ids = set()
            planes = self.aperture_planes(poses)
            for t in self._traces(poses, partners, physical, world, apertures, time, factors):
                if t.lit_sensor:
                    ids.add(t.lit_sensor)
                ids.update(t.passed)
                for aid, c, n, axes, half in planes:
                    for a, b in t.segments:
                        da, db = np.dot(a - c, n), np.dot(b - c, n)
                        if da * db > 0 or abs(da - db) < 1e-12 and abs(da) > 1e-6:
                            continue
                        p = a if abs(da - db) < 1e-12 else a + (b - a) * (da / (da - db))
                        if all(abs(np.dot(p - c, ax)) <= half + 1e-6 for ax in axes):
                            ids.add(aid)
                            break
            self.reached_cache[key] = frozenset(ids)
        return self.reached_cache[key]

    def aperture_planes(self, poses):
        """(id, world centre, world normal, two in-plane axes, half size) of every aperture at these poses."""
        out = []
        for room, pose in zip(self.model.rooms, poses):
            matrix = ALL24[pose]
            for a in room.raw.get('apertures', []):
                n_local = np.array(NORMAL[a['wall']], float)
                axes = [matrix @ e for e in np.eye(3) if abs(np.dot(e, n_local)) < .5]
                out.append((a['id'], room.world_point(room.aperture_center(a), pose), matrix @ n_local, axes,
                            a.get('size', 1.2) / 2))
        return out

    def occluded(self, poses, partners, physical, rid, origin, time='Day', factors=None):
        """X2: the blocking room for an admitting aperture of room rid at origin, or None."""
        def state(sid):
            return 'open' if sid in physical else 'in' if sid in partners else 'closed'
        return sun_occluded(self.sun_rooms, rid, origin, self.light(time), poses, state, factors)

    def emitting(self, poses, edges, cuts, time='Day', factors=None):
        """Ids of the apertures that emit a beam (admit the light and, with occlusion, see it)."""
        _, _, _, apertures = self.geometry(poses, time)
        partners = {a: b for edge in edges for a, b in (edge, edge[::-1])}
        physical = {s for edge in cuts for s in edge}
        return [aid for rid, aid, p in apertures
                if not self.tests_occlusion(aid) or self.occluded(poses, partners, physical, rid, p, time, factors) is None]
