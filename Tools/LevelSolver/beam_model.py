"""Centre-ray port of LightBeamSolver and PhysicsBeamWorld (no Unity dependency)."""
from dataclasses import dataclass
import numpy as np
from physical_model import NORMAL, v3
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
    remaining, hops, segments = MAX_LENGTH, 0, []
    while remaining > 0 and np.dot(direction, direction) > 0:
        hit = world.raycast(origin, direction, remaining)
        distance = min(max(hit.distance, 0), remaining) if hit else remaining
        segments.append((origin.copy(), hit.point if hit else origin + direction * distance))
        remaining -= distance
        if not hit or hit.distance > distance:
            break
        if hit.kind == 'sensor':
            lit = hit.id if np.dot(unit(hit.normal), -direction) > FACING_THRESHOLD else None
            return Trace(segments, lit, hops)
        if remaining <= 0 or hit.kind != 'door' or hops >= MAX_DOOR_HOPS:
            break
        mapped = world.pass_door(hit.id, hit.point, direction)
        if mapped is None:
            break
        hops += 1
        origin, direction = mapped
    return Trace(segments, None, hops)


class BeamModel:
    def __init__(self, physical, box_geometry):
        self.model = physical
        self.box_geometry = box_geometry
        self.cache = {}
        self.geometry_cache = {}
        self.sun = unit(v3((physical.d.get('sun') or {}).get('direction', [0, -1, 0])))
        if not np.any(self.sun):
            self.sun = np.array([0., -1., 0.])

    def geometry(self, poses):
        if poses not in self.geometry_cache:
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
                    if aperture_admits(normal, self.sun):
                        apertures.append(room.world_point(room.aperture_center(a), pose))
            self.geometry_cache[poses] = boxes, doors, sensors, apertures
        return self.geometry_cache[poses]

    def lit(self, poses, edges, cuts, placements):
        key = poses, frozenset(edges), frozenset(cuts), placements
        if key not in self.cache:
            boxes, doors, sensors, apertures = self.geometry(poses)
            partners = {a: b for edge in edges for a, b in (edge, edge[::-1])}
            physical = {s for edge in cuts for s in edge}
            world = BeamWorld(boxes + self.box_geometry(placements), doors, partners, sensors, physical)
            self.cache[key] = frozenset(t.lit_sensor for origin in apertures
                                        if (t := trace(origin, self.sun, world)).lit_sensor is not None)
        return self.cache[key]
