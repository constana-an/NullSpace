"""Chapter 5 level-data validation for check_level_json.py (Ch5_Mechanics_Contract.md §1.2 / §2.2 / §3.2).

Port of the C# reference, rule for rule and message for message:
  * Rooms/LevelJsonKeys.cs      unknown / duplicate keys inside chapter 5 objects (room `scale`, `figures`, `pits`,
                                `mirrors` (+ cranks), `shadowSurfaces` (+ area), `casters`, their vectors);
  * RoomScaleLayout.Validate    room `scale` (levels, initial, no rotation / exterior / windows / Cut sockets);
  * DoorLayout.Validate         `concealed` only on Fixed / Reconfigurable doors;
  * LevelLayoutCh5.ValidateCh5  scalable rooms (cuts, x2 envelope, door exit clearance at every level), pits, figures
                                (tolerances, pose, standpoint, scale exclusion, door / bridge rules, every concealed
                                socket has one figure), mirrors, shadow surfaces, casters.
Message text: the C# LevelLayout.Validate adds "Level '<id>': " to a message that does not already start with it,
and room messages also carry "Room '<id>': " (the room loop). Python prints each prefix once: level-level messages
exactly as the C# `throw` text (they already start with the level id), room-level ones as "Level '<id>': " + the C#
text. Only the first error is reported; when a level breaks several rules
the C# and Python may name different ones first (the C# validates the zones before chapter 5, Python after).
Not ported (Editor warning only): §3.2's "this mirror lets no light onto the surface" (`unlit_steps` returns them).
"""

import json
import math

import numpy as np

import ch5_geometry as G
from pose24 import ALL24, turn, initial as initial_pose

MIN_POS, MAX_POS = 0.15, 0.6          # AnamorphMath
MIN_ANGLE, MAX_ANGLE = 4.0, 20.0
DEFAULT_POS, DEFAULT_ANGLE, DEFAULT_HOLD = 0.35, 12.0, 0.5
ROOM_OVERLAP_TOLERANCE = 1e-3         # LevelLayout.RoomOverlapTolerance
PLAYER_CLEARANCE_RADIUS, PLAYER_CLEARANCE_SKIN = 0.35, 0.01
DOOR_TRIGGER_ZONE_DEPTH = 0.8         # GreyboxRoomSolver.DoorTriggerZoneDepth


class Ch5Error(Exception):
    pass


# ---------------------------------------------------------------- formatting (C# / Unity ToString)

def fnum(v):
    """C# float.ToString(): shortest round-trip of the float32 value ('0.35', '12', '-37.5')."""
    s = str(np.float32(v))
    if 'e' in s or 'E' in s:
        return s
    return s[:-2] if s.endswith('.0') else s


def fvec(v):
    """Unity 6 Vector3.ToString(): '(x.xx, y.yy, z.zz)'."""
    return '(' + ', '.join(f'{float(c):.2f}' for c in v) + ')'


def f02(v):
    """C# '{x:0.##}'."""
    s = f'{float(v):.2f}'.rstrip('0').rstrip('.')
    return s if s not in ('-0', '') else '0'


# ---------------------------------------------------------------- unknown / duplicate keys (LevelJsonKeys.cs)

CH5_KEYS = ('"scale"', '"figures"', '"pits"', '"mirrors"', '"shadowSurfaces"', '"casters"', '"nightStars"', '"timeSwitch"',
            '"nightGoal"', '"night"', '"moonWells"')
VECTOR = ('x', 'y', 'z')
SCALE_KEYS = ('levels', 'initial')
FIGURE_KEYS = ('id', 'shape', 'socket', 'eye', 'lookAt', 'posTolerance', 'angleTolerance', 'hold', 'pose', 'timed',
               'from', 'to', 'width', 'pit', 'time', 'requires')
REQUIRES_KEYS = ('nightStars',)
POSE_KEYS = ('roomId', 'pose')
PIT_KEYS = ('id', 'roomId', 'center', 'size', 'returnTo')
MIRROR_KEYS = ('id', 'roomId', 'position', 'tilt', 'yawRange', 'initialYaw', 'wideRange', 'cranks')
CRANK_KEYS = ('id', 'position')
SURFACE_KEYS = ('id', 'roomId', 'rule', 'y', 'area', 'pitReturn', 'mirror', 'time')
AREA_KEYS = ('xMin', 'xMax', 'zMin', 'zMax')
CASTER_KEYS = ('id', 'roomId', 'center', 'size')
# Ch5_Night_Amendment §3
NIGHT_SUN_KEYS = ('direction',)
TIME_SWITCH_KEYS = ('roomId', 'nightDoors', 'keepDoors', 'requires')
TIME_SWITCH_REQUIRES_KEYS = ('latched',)
STAR_KEYS = ('id', 'zone', 'trigger', 'sensor', 'when')
TRIGGER_KEYS = ('roomId', 'center', 'size')
# Zone_D_Night_MoonRelay_v0.1.md §3.2 (user 2026-12-02, scheme B): a moon well
WELL_KEYS = ('id', 'time', 'catch', 'feeds', 'direction')
WELL_CATCH_KEYS = ('mirror', 'roomId', 'center', 'size', 'planeY')
WELL_CENTER_KEYS = ('x', 'z')


def keep_doors(level):
    """The keep doors of the level's timeSwitch (c5-p0 P0-1, user 2026-11-30): arriving through one leaves the time as
    it is. Chapter 5 writes them since its 2026-12-07 JSON rebuild (Resources/TimeSwitchKeepDoors.json is gone)."""
    return list((level.get('timeSwitch') or {}).get('keepDoors') or [])


NIGHT_GOAL_KEYS = ('roomId', 'center', 'size')


class Pairs(list):
    """A JSON object that keeps key order and duplicates (json object_pairs_hook)."""

    def get(self, key, default=None):
        for k, v in self:
            if k == key:
                return v
        return default


def _as_pairs(value):
    if isinstance(value, dict):
        return Pairs((k, _as_pairs(v)) for k, v in value.items())
    if isinstance(value, Pairs):
        return Pairs((k, _as_pairs(v)) for k, v in value)
    if isinstance(value, list):
        return [_as_pairs(v) for v in value]
    return value


def _keys(obj, where, allowed):
    seen = set()
    for key, _ in obj:
        if key not in allowed:
            raise Ch5Error(f"{where} has unknown key '{key}' (allowed: {', '.join(allowed)}).")
        if key in seen:
            raise Ch5Error(f"{where} has duplicate key '{key}'.")
        seen.add(key)


def _vec(obj, key, where):
    v = obj.get(key)
    if isinstance(v, Pairs):
        _keys(v, f"{where} '{key}'", VECTOR)


def check_keys(text_or_level):
    """LevelJsonKeys.Check. Pass the raw JSON text to also catch duplicate keys (json.load keeps only the last)."""
    import json
    if isinstance(text_or_level, str):
        if not any(k in text_or_level for k in CH5_KEYS):
            return
        try:
            root = json.loads(text_or_level, object_pairs_hook=Pairs)
        except ValueError:
            return
    else:
        root = _as_pairs(text_or_level)
        if not isinstance(root, Pairs):
            return
    if not isinstance(root, Pairs):
        return
    level = root.get('levelId')
    level = level if isinstance(level, str) else '?'
    rooms = root.get('rooms')
    if isinstance(rooms, list):
        for room in rooms:
            if isinstance(room, Pairs) and isinstance(room.get('scale'), Pairs):
                _keys(room.get('scale'), f"Level '{level}': room '{room.get('roomId')}' scale", SCALE_KEYS)

    def each(array, what, allowed, inner):
        items = root.get(array)
        if not isinstance(items, list):
            return
        for i, o in enumerate(items):
            if not isinstance(o, Pairs):
                continue
            oid = o.get('id')
            where = f"Level '{level}': {what} '{oid if isinstance(oid, str) and oid else '#' + str(i)}'"
            if what == 'mirror' and any(k == 'yawSteps' for k, _ in o):
                raise Ch5Error(f"{where}: yawSteps is no longer supported; use yawRange + initialYaw.")
            _keys(o, where, allowed)
            inner(o, where)

    def figure(o, where):
        for v in ('eye', 'lookAt', 'from', 'to'):
            _vec(o, v, where)
        if isinstance(o.get('requires'), Pairs):
            _keys(o.get('requires'), where + ' requires', REQUIRES_KEYS)
        if isinstance(o.get('pose'), Pairs):
            _keys(o.get('pose'), where + ' pose', POSE_KEYS)

    def pit(o, where):
        for v in ('center', 'size', 'returnTo'):
            _vec(o, v, where)

    def mirror(o, where):
        _vec(o, 'position', where)
        cranks = o.get('cranks')
        if isinstance(cranks, list):
            for c in cranks:
                if isinstance(c, Pairs):
                    cw = f"{where} crank '{c.get('id')}'"
                    _keys(c, cw, CRANK_KEYS)
                    _vec(c, 'position', cw)

    def surface(o, where):
        if isinstance(o.get('area'), Pairs):
            _keys(o.get('area'), where + ' area', AREA_KEYS)

    def caster(o, where):
        _vec(o, 'center', where)
        _vec(o, 'size', where)

    each('figures', 'figure', FIGURE_KEYS, figure)
    each('pits', 'pit', PIT_KEYS, pit)
    each('mirrors', 'mirror', MIRROR_KEYS, mirror)
    each('shadowSurfaces', 'shadow surface', SURFACE_KEYS, surface)
    each('casters', 'caster', CASTER_KEYS, caster)

    def star(o, where):
        if isinstance(o.get('trigger'), Pairs):
            _keys(o.get('trigger'), where + ' trigger', TRIGGER_KEYS)
            _vec(o.get('trigger'), 'center', where + ' trigger')
            _vec(o.get('trigger'), 'size', where + ' trigger')

    each('nightStars', 'night star', STAR_KEYS, star)

    def well(o, where):
        c = o.get('catch')
        if isinstance(c, Pairs):
            _keys(c, where + ' catch', WELL_CATCH_KEYS)
            if isinstance(c.get('center'), Pairs):
                _keys(c.get('center'), where + ' catch center', WELL_CENTER_KEYS)
        _vec(o, 'direction', where)

    each('moonWells', 'moon well', WELL_KEYS, well)
    sun = root.get('sun')
    if isinstance(sun, Pairs) and isinstance(sun.get('night'), Pairs):
        _keys(sun.get('night'), f"Level '{level}': sun night", NIGHT_SUN_KEYS)
        _vec(sun.get('night'), 'direction', f"Level '{level}': sun night")
    if isinstance(root.get('timeSwitch'), Pairs):
        _keys(root.get('timeSwitch'), f"Level '{level}': timeSwitch", TIME_SWITCH_KEYS)
        if isinstance(root.get('timeSwitch').get('requires'), Pairs):
            _keys(root.get('timeSwitch').get('requires'), f"Level '{level}': timeSwitch requires", TIME_SWITCH_REQUIRES_KEYS)
    if isinstance(root.get('nightGoal'), Pairs):
        _keys(root.get('nightGoal'), f"Level '{level}': nightGoal", NIGHT_GOAL_KEYS)
        for v in ('center', 'size'):
            _vec(root.get('nightGoal'), v, f"Level '{level}': nightGoal")


# ---------------------------------------------------------------- level model helpers (LevelLayout / GreyboxRoomSolver)

def v3(d, default=(0.0, 0.0, 0.0)):
    if d is None:
        return np.array(default, float)
    if isinstance(d, dict):
        return np.array([d.get('x', 0.0), d.get('y', 0.0), d.get('z', 0.0)], float)
    return np.asarray(d, float)


def g(d, k, default):
    v = d.get(k, default)
    return default if v is None else v


def kind(door):
    return str(g(door, 'kind', 'Fixed')).lower()


def is_hatch(door):
    return door.get('wall') in ('Ceiling', 'Floor')


def is_rotatable(room):
    return bool((room.get('rotation') or {}).get('allowedAxes'))


def is_exterior(room):
    return str(g(room, 'type', 'Room')).lower() == 'exterior'


def scale_levels(room):
    """RoomScaleLayout.Levels (None entries for unknown names)."""
    sc = room.get('scale') or {}
    return [G.parse_level(n) for n in (sc.get('levels') or [])]


def is_scalable(room):
    sc = room.get('scale') or {}
    return bool(sc.get('levels'))


def max_factor(room):
    return max([1.0] + [G.factor(lv) for lv in scale_levels(room) if lv])


SIDES = {'North': (0, 0, 1), 'South': (0, 0, -1), 'East': (1, 0, 0), 'West': (-1, 0, 0), 'Ceiling': (0, 1, 0), 'Floor': (0, -1, 0)}


def local_up(door):
    up = door.get('up')
    if is_hatch(door):
        if isinstance(up, str) and up.capitalize() in ('North', 'South', 'East', 'West'):
            return np.array(SIDES[up.capitalize()], float)
        raise Ch5Error(f"Hatch '{door.get('socketId')}' needs 'up' = North | South | East | West, got '{up}'.")
    if not up:
        return np.array([0.0, 1.0, 0.0])
    return np.array(SIDES.get(str(up).capitalize(), (0, 1, 0)), float)


def outward_normal(door):
    return np.array(SIDES[door['wall']], float)


def wall_frame(room, side):
    t, s = g(room, 'wallThickness', 0.25), v3(room.get('size'))
    if side in ('North', 'South'):
        return np.array([1.0, 0, 0]), np.array(SIDES[side], float), s[2] / 2 + t / 2, s[0] + 2 * t
    return np.array([0, 0, 1.0]), np.array(SIDES[side], float), s[0] / 2 + t / 2, s[2]


def door_dims(door):
    f = 0.0 if kind(door) in ('fold', 'cut') else g(door, 'frameThickness', 0.15)
    return g(door, 'width', 2.2), g(door, 'height', 2.2), f, g(door, 'frameThickness', 0.15)


def opening_center(room, door):
    """GreyboxRoomSolver.OpeningCenter, room-local."""
    t, s = g(room, 'wallThickness', 0.25), v3(room.get('size'))
    if is_hatch(door):
        y = s[1] + t / 2 if door['wall'] == 'Ceiling' else -t / 2
        return np.array([g(door, 'offset', 0.0), y, g(door, 'offsetZ', 0.0)])
    tangent, normal, nd, _ = wall_frame(room, door['wall'])
    w, h, _, _ = door_dims(door)
    vext = h if abs(local_up(door)[1]) > 0.5 else w
    return tangent * g(door, 'offset', 0.0) + normal * nd + np.array([0, g(door, 'elevation', 0.0) + vext / 2, 0])


def is_upright_floor(door):
    return not is_hatch(door) and g(door, 'elevation', 0.0) == 0.0 and np.allclose(local_up(door), (0, 1, 0))


def wall_opening_box(door):
    """DoorLayout.WallOpeningBox (frameThickness is the authored one, as in C#)."""
    u = local_up(door)
    tangent = np.array([1.0, 0, 0]) if door['wall'] in ('North', 'South') else np.array([0, 0, 1.0])
    w, h, _, f = door_dims(door)
    vertical = abs(u[1]) > 0.5
    along, vert = (w, h) if vertical else (h, w)
    off, el = g(door, 'offset', 0.0), g(door, 'elevation', 0.0)
    a0, a1, v0, v1 = off - along / 2 - f, off + along / 2 + f, el - f, el + vert + f
    if u[1] > 0.5:
        v0 += f
    elif u[1] < -0.5:
        v1 -= f
    elif float(np.dot(u, tangent)) > 0.5:
        a0 += f
    else:
        a1 -= f
    return a0, a1, v0, v1


def door_cut(room, door):
    """GreyboxRoomSolver.DoorCut: (centre, size), room-local."""
    t = g(room, 'wallThickness', 0.25)
    w, h, f, _ = door_dims(door)
    A = np.abs
    if is_hatch(door):
        u = local_up(door)
        ax = (h if abs(u[0]) > 0.5 else w) / 2
        az = (h if abs(u[2]) > 0.5 else w) / 2
        return opening_center(room, door), np.array([2 * (ax + f), t, 2 * (az + f)])
    tangent, normal, nd, _ = wall_frame(room, door['wall'])
    if is_upright_floor(door):
        top = h + f
        c = tangent * g(door, 'offset', 0.0) + normal * nd + np.array([0, top / 2, 0])
        return c, A(tangent) * (w + 2 * f) + np.array([0, top, 0]) + A(normal) * t
    if kind(door) in ('fold', 'cut'):
        up = local_up(door)
        across = np.cross(up, normal)
        return opening_center(room, door), A(up) * h + A(across) * w + A(normal) * t
    a0, a1, v0, v1 = wall_opening_box(door)
    c = tangent * g(door, 'offset', 0.0) + normal * nd + np.array([0, (v0 + v1) / 2, 0])
    return c, A(tangent) * (a1 - a0) + np.array([0, v1 - v0, 0]) + A(normal) * t


def door_trigger_zone(room, door):
    c, s = door_cut(room, door)
    lo, hi = c - s / 2, c + s / 2
    inward = -outward_normal(door)
    for k in range(3):
        if inward[k] > 0:
            hi[k] += DOOR_TRIGGER_ZONE_DEPTH
        elif inward[k] < 0:
            lo[k] -= DOOR_TRIGGER_ZONE_DEPTH
    return lo, hi


def gravity_axis(room):
    gv = v3(room.get('gravity'), (0, -1, 0))
    return snap(gv)


def snap(d):
    d = np.asarray(d, float)
    if float(np.dot(d, d)) < 1e-8:
        return np.array([0, -1.0, 0])
    ax, ay, az = abs(d[0]), abs(d[1]), abs(d[2])
    if ay >= ax and ay >= az:
        return np.array([0, 1.0 if d[1] > 0 else -1.0, 0])
    if ax >= az:
        return np.array([1.0 if d[0] > 0 else -1.0, 0, 0])
    return np.array([0, 0, 1.0 if d[2] > 0 else -1.0])


def outer_bounds(room):
    """LevelLayout.OuterBounds (lo, hi), world."""
    t, s, p = g(room, 'wallThickness', 0.25), v3(room.get('size')), v3(room.get('position'))
    if is_exterior(room):
        gv = gravity_axis(room)
        ag = np.abs(gv)
        grow = (1 - ag) * t
        lo = np.array([-s[0] / 2, 0, -s[2] / 2]) - grow
        hi = np.array([s[0] / 2, s[1], s[2] / 2]) + grow
        slab = gv * t
        lo, hi = np.minimum(lo, lo + slab), np.maximum(hi, hi + slab)
    else:
        lo = np.array([-s[0] / 2 - t, -t, -s[2] / 2 - t])
        hi = np.array([s[0] / 2 + t, s[1] + (t if room.get('ceiling') else 0.0), s[2] / 2 + t])
    return p + lo, p + hi


def scaled_outer_bounds(room, f):
    lo, hi = outer_bounds(room)
    return G.scale_bounds(lo, hi, v3(room.get('position')), f)


def exterior_slab_bounds(room):
    t, s = g(room, 'wallThickness', 0.25), v3(room.get('size'))
    gv = gravity_axis(room)
    ag = np.abs(gv)
    size = (1 - ag) * (s + 2 * t) + ag * t
    cell = v3(room.get('position')) + np.array([0, s[1] / 2, 0])
    centre = cell + gv * s / 2 + gv * (t / 2)
    return centre - size / 2, centre + size / 2


def intersects(a, b):
    tol = ROOM_OVERLAP_TOLERANCE
    (alo, ahi), (blo, bhi) = a, b
    return all(alo[k] < bhi[k] - tol and blo[k] < ahi[k] - tol for k in range(3))


def door_clearance_box(room, door, f):
    """LevelLayout.DoorClearanceBox, world (lo, hi)."""
    t = g(room, 'wallThickness', 0.25) * f
    n = outward_normal(door)
    pos = v3(room.get('position'))
    centre = G.carry(pos, pos + opening_center(room, door), f)
    depth = max(0.0, PLAYER_CLEARANCE_RADIUS - t / 2) + PLAYER_CLEARANCE_SKIN
    up = local_up(door)
    right = np.cross(n, up)
    w, h, _, _ = door_dims(door)
    size = np.abs(n) * depth + np.abs(up) * (h * f) + np.abs(right) * (w * f)
    c = centre + n * (t / 2 + depth / 2)
    return c - size / 2, c + size / 2


def is_inside(room, world):
    local = np.asarray(world, float) - v3(room.get('position'))
    s = v3(room.get('size'))
    return abs(local[0]) <= s[0] / 2 and local[1] >= -0.01 and local[1] <= s[1] and abs(local[2]) <= s[2] / 2


def room_containing(rooms, world):
    for r in rooms:
        if not is_rotatable(r) and is_inside(r, world):
            return r
    for r in rooms:
        if is_inside(r, world):
            return r
    return None


def local_pivot(room):
    return np.array([0, v3(room.get('size'))[1] / 2, 0])


def cell_center(room):
    return v3(room.get('position')) + local_pivot(room)


def authored_local(room, world, pose):
    return local_pivot(room) + ALL24[pose].T @ (np.asarray(world, float) - cell_center(room))


def ground_point(room, local, down):
    c = local - local_pivot(room)
    a = np.abs(down)
    half = float(np.dot(a, v3(room.get('size')))) / 2
    on_face = c - a * c + down * half
    return local_pivot(room) + on_face


def reachable_poses(room):
    rot = room.get('rotation') or {}
    start = initial_pose(rot)
    seen, todo = {start}, [start]
    axes = [a.upper() for a in rot.get('allowedAxes') or []]
    while todo:
        p = todo.pop()
        for axis in axes:
            for d in (1, -1):
                q = turn(p, axis, d)
                if q not in seen:
                    seen.add(q)
                    todo.append(q)
    return seen


def mirror_of(level, surface):
    mirrors = level.get('mirrors') or []
    if surface.get('mirror'):
        return next((m for m in mirrors if m and m.get('id') == surface['mirror']), None)
    only = None
    for m in mirrors:
        if not m or m.get('roomId') != surface.get('roomId'):
            continue
        if only is not None:
            return None
        only = m
    return only


def sun_direction(level):
    sun = level.get('sun') or {}
    d = v3(sun.get('direction'))
    return d if float(np.dot(d, d)) > 0 else np.array([0, -1.0, 0])


YAW_SAMPLE = 0.25          # Ch5_Mirror_Continuous_Amendment §4: continuous mirrors are scanned every 0.25 degrees
MIN_WINDOW = 5.0           # §3: every window the puzzle may use is at least 5 degrees wide


def yaw_samples(mirror):
    """Every yaw the validation and the solver look at: yawRange sampled every YAW_SAMPLE degrees
    (both ends included; an end off the 0.25 grid is added as its own sample)."""
    lo, hi = (float(v) for v in mirror['yawRange'])
    n = int(math.floor((hi - lo) / YAW_SAMPLE + 1e-6))
    out = [round(lo + k * YAW_SAMPLE, 6) for k in range(n + 1)]
    if hi - out[-1] > 1e-6:
        out.append(hi)
    return out


def initial_yaw(mirror):
    return float(mirror.get('initialYaw', 0.0))      # JsonUtility: a missing float is 0 (the C# cannot tell)


def light_at(level, mirror, yaw, time='Day', well_lit=False):
    """Reflected light of a mirror at a yaw. Day: the sun, always a light (validation keeps it falling). Night
    (Ch5_Night_Amendment §2.2): the moon, or None when the mirror catches no moonlight - it hits the mirror's back
    (dot(moon, normal) >= 0) or the reflection is (nearly) flat or rising (L.y > NO_LIGHT_Y). A mirror a moon well
    feeds (Zone_D_Night_MoonRelay §3) reflects the well's light instead of the moon: none while the well is dark
    (`well_lit` False), the well's axis while it is lit."""
    if time == 'Day':
        return G.step_light(sun_direction(level), g(mirror, 'tilt', 25.0), yaw)
    well = well_feeding(level, mirror.get('id'))
    if well is not None:
        return well_light(level, well, mirror, yaw) if well_lit else None
    moon = night_direction(level)
    if moon is None:
        raise ValueError(f"Level '{level.get('levelId')}' has no sun.night")
    n = G.mirror_normal(g(mirror, 'tilt', 25.0), yaw)
    if float(np.dot(moon, n)) >= 0.0:
        return None
    light = G.reflect(moon, n)
    return None if light[1] > NO_LIGHT_Y else light


# ---------------------------------------------------------------- night (Ch5_Night_Amendment)

TIMES = ('Day', 'Night')
NO_LIGHT_Y = -0.2          # §2.2: a reflection with L.y above this is no light (the day rule's flat limit, §3.2)
APERTURE_MARGIN = 0.05     # §10 T2: an aperture's facing (dot) may not sit this close to the 0.2 threshold
# (levelId, aperture id, pose, time) -> why a facing within APERTURE_MARGIN of the threshold cannot matter
APERTURE_MARGIN_ACCEPTED = {
    # Contract T2, lead ruling 2026-11-27 (§10): the facing is fixed by the wall normal, so moving / resizing the slit
    # cannot change it (zone W, codex trace). In pose 4 (180 deg) the day sun meets the slit at 0.177 < 0.2: no light,
    # and even forced in, the day ray misses Moon_W3 by 9.07 m and lights nothing else in W3. Same 0.2 constant in C#
    # (LightBeamSolver.FacingThreshold); mirrored in LevelLayoutCh5Night.ApertureMarginAccepted.
    ('Level_C5_Monument', 'Sky_W3', 4, 'Day'): 'T2: wall normal fixes the facing; day ray misses Moon_W3 by 9.07 m',
}


def night_direction(level):
    night = (level.get('sun') or {}).get('night')
    if not night:
        return None
    d = v3(night.get('direction'))
    n = float(np.linalg.norm(d))
    return d / n if n > 1e-9 else None


def has_night(level):
    """C# SunLayout.HasNight: sun.night with a non-zero direction (JsonUtility gives an unwritten sun.night as an all-zero
    instance, so a zero direction cannot mean "night" there; a zero direction here is no night either)."""
    return night_direction(level) is not None


def light_direction(level, time):
    """Unit light direction at a time (the authored sun need not be unit: Monument's has length 1.014)."""
    d = sun_direction(level) if time == 'Day' else night_direction(level)
    return d / float(np.linalg.norm(d))


def figure_time(figure):
    """'day' (default: valid at any time, the existing figures) or 'night' (shown, judged and solid only at night)."""
    return str(figure.get('time') or 'day').lower()


def figure_present(figure, time):
    return figure_time(figure) != 'night' or time == 'Night'


def surface_time(surface):
    return str(surface.get('time') or 'both').lower()


def surface_present(surface, time):
    t = surface_time(surface)
    return t == 'both' or t == time.lower()


def surface_times(level, surface):
    return [t for t in (TIMES if has_night(level) else ('Day',)) if surface_present(surface, t)]


def check_windows(level_id, mirror_id, windows, min_width=MIN_WINDOW, time='Day'):
    """§3 width rule over the solver's merged windows [(lo, hi, links)] in yaw order; `links` is one set per box
    placement of what the mirror's surfaces join there. A window narrower than `min_width` (hi - lo between its first
    and last sample: the conservative width) may only offer what one of its neighbours already offers for every
    placement (a transition); anything new there is a window the player can hardly stop in, intended or not."""
    def within(a, b):
        return all(set(x) <= set(y) for x, y in zip(a, b))

    for k, (lo, hi, links) in enumerate(windows):
        if hi - lo >= min_width - 1e-6:
            continue
        near = [windows[j][2] for j in (k - 1, k + 1) if 0 <= j < len(windows)]
        if any(within(links, n) for n in near):
            continue
        new = sorted(set().union(*links) - set().union(*(set().union(*n) for n in near)))
        raise Ch5Error(f"Level '{level_id}': mirror '{mirror_id}'{' at night' if time == 'Night' else ''}: window [{fnum(lo)}, {fnum(hi)}] is "
                       f"{fnum(hi - lo)} degrees wide (< {fnum(min_width)}) but offers what neither neighbour does"
                       + (f": {new[:4]}" if new else " (a new combination)") + '.')


def caster_shadows_at(level, surface, yaw):
    mirror = mirror_of(level, surface)
    light = light_at(level, mirror, yaw)
    return [G.box_shadow(v3(c.get('center')), v3(c.get('size')), light, surface.get('y', 0.0))
            for c in level.get('casters') or [] if c.get('roomId') == surface.get('roomId')]


def unlit_steps(level, surface):
    """§3.2 Editor warning: sampled yaws in which no light reaches the surface (C#: Debug.LogWarning only)."""
    a = surface.get('area') or {}
    grid = G.ShadowGrid(a.get('xMin', 0), a.get('zMin', 0), a.get('xMax', 0), a.get('zMax', 0))
    mirror = mirror_of(level, surface)
    return [y for y in yaw_samples(mirror) if not G.any_lit_cell(grid, caster_shadows_at(level, surface, y))]


# ---------------------------------------------------------------- room- and door-level rules (RoomLayout.Validate)

def check_room_scale(room):
    """RoomScaleLayout.Validate; messages are the C# text ("Room 'R': ...")."""
    rid = room.get('roomId')
    sc = room.get('scale') or {}
    levels = sc.get('levels') or []
    initial = sc.get('initial', 'One')
    if not levels:
        if initial and str(initial).lower() != 'one':
            raise Ch5Error(f"Room '{rid}': scale.initial '{initial}' needs scale.levels.")
        return
    parsed = []
    for name in levels:
        lv = G.parse_level(name)
        if lv is None:
            raise Ch5Error(f"Room '{rid}': scale: Unknown scale level '{name}' (Half | One | Double).")
        parsed.append(lv)
    if len(parsed) < 2:
        raise Ch5Error(f"Room '{rid}': scale.levels needs at least two levels.")
    if len(set(parsed)) != len(parsed):
        raise Ch5Error(f"Room '{rid}': scale.levels lists a level twice.")
    start = G.parse_level(initial or 'One')
    if start is None:
        raise Ch5Error(f"Room '{rid}': scale.initial: Unknown scale level '{initial}' (Half | One | Double).")
    if start not in parsed:
        raise Ch5Error(f"Room '{rid}': scale.initial '{start}' is not one of scale.levels.")
    if is_rotatable(room):
        raise Ch5Error(f"Room '{rid}': a scalable room cannot have rotation (O2).")
    if is_exterior(room):
        raise Ch5Error(f"Room '{rid}': an exterior room cannot scale.")
    if room.get('windows'):
        raise Ch5Error(f"Room '{rid}': a scalable room cannot have windows.")
    for door in room.get('doors') or []:
        if kind(door) == 'cut':
            raise Ch5Error(f"Room '{rid}': a scalable room cannot have Cut socket '{door.get('socketId')}'.")


def check_door_concealed(door):
    if door.get('concealed') and kind(door) in ('fold', 'cut'):
        raise Ch5Error(f"Door '{door.get('socketId')}': only Fixed / Reconfigurable doors can be concealed.")


# ---------------------------------------------------------------- level-level rules (LevelLayoutCh5.ValidateCh5)

class _Ctx:
    def __init__(self, level):
        self.level = level
        self.lid = level.get('levelId')
        self.rooms = level.get('rooms') or []
        self.by_id = {r.get('roomId'): r for r in self.rooms}
        self.sockets = {}
        for r in self.rooms:
            for d in r.get('doors') or []:
                self.sockets[d.get('socketId')] = (r, d)

    def room(self, rid):
        return self.by_id.get(rid) if rid is not None else None


def _obstacles(other):
    if is_exterior(other):
        yield exterior_slab_bounds(other), f"the slab of exterior room '{other['roomId']}'"
        for fx in other.get('fixtures') or []:
            if str(g(fx, 'type', 'Block')).lower() == 'block':
                c, s = v3(other.get('position')) + v3(fx.get('center')), v3(fx.get('size'))
                yield (c - s / 2, c + s / 2), f"block '{fx.get('id')}' of room '{other['roomId']}'"
        return
    yield (scaled_outer_bounds(other, max_factor(other)) if is_scalable(other) else outer_bounds(other)), f"room '{other['roomId']}'"


def _permanent_partner_room(ctx, door):
    for c in ctx.level.get('connections') or []:
        other = c.get('b') if c.get('a') == door.get('socketId') else c.get('a') if c.get('b') == door.get('socketId') else None
        if other is None:
            continue
        proom, pdoor = ctx.sockets[other]
        fixed_a = kind(door) not in ('reconfigurable', 'fold', 'cut')
        fixed_b = kind(pdoor) not in ('reconfigurable', 'fold', 'cut')
        return proom['roomId'] if fixed_a and fixed_b else None
    return None


def _validate_scalable_rooms(ctx):
    for room in ctx.rooms:
        if not is_scalable(room):
            continue
        label = f"Level '{ctx.lid}': scalable room '{room['roomId']}'"
        for pr in ctx.level.get('cuts') or []:
            if ctx.sockets[pr['a']][0] is room or ctx.sockets[pr['b']][0] is room:
                raise Ch5Error(f"{label} cannot be part of a cuts pair ('{pr['a']}' <-> '{pr['b']}').")
        mf = max_factor(room)
        env = scaled_outer_bounds(room, mf)
        for other in ctx.rooms:
            if other is room:
                continue
            for box, what in _obstacles(other):
                if intersects(env, box):
                    raise Ch5Error(f"{label}: its x{f02(mf)} envelope {fvec(env[0])}-{fvec(env[1])} meets {what} "
                                   f"{fvec(box[0])}-{fvec(box[1])}.")
        for door in room.get('doors') or []:
            for lv in scale_levels(room):
                exit_box = door_clearance_box(room, door, G.factor(lv))
                partner = _permanent_partner_room(ctx, door)
                for other in ctx.rooms:
                    if other is room or other['roomId'] == partner:
                        continue
                    for box, what in _obstacles(other):
                        if intersects(exit_box, box):
                            raise Ch5Error(f"{label}: door '{door['socketId']}' at {lv} has no exit clearance; {what} is in the way.")


def _validate_pits(ctx):
    ids = set()
    for pit in ctx.level.get('pits') or []:
        if not pit or not pit.get('id'):
            raise Ch5Error(f"Level '{ctx.lid}': a pit is missing 'id'.")
        label = f"Level '{ctx.lid}': pit '{pit['id']}'"
        if pit['id'] in ids:
            raise Ch5Error(f"Level '{ctx.lid}': duplicate pit id '{pit['id']}'.")
        ids.add(pit['id'])
        room = ctx.room(pit.get('roomId'))
        if room is None:
            raise Ch5Error(f"{label} names unknown room '{pit.get('roomId')}'.")
        if is_rotatable(room) or is_scalable(room):
            raise Ch5Error(f"{label} is in room '{room['roomId']}', which must be neither rotatable nor scalable.")
        size = v3(pit.get('size'))
        if size[0] <= 0 or size[1] <= 0 or size[2] <= 0:
            raise Ch5Error(f"{label} has non-positive size {fvec(size)}.")
        if not is_inside(room, v3(pit.get('center'))):
            raise Ch5Error(f"{label}: its center {fvec(v3(pit.get('center')))} must be inside room '{room['roomId']}'.")
        if not is_inside(room, v3(pit.get('returnTo'))):
            raise Ch5Error(f"{label}: its returnTo {fvec(v3(pit.get('returnTo')))} must be inside room '{room['roomId']}'.")


def figure_shape(figure):
    s = str(figure.get('shape') or '').lower()
    return 'Door' if s == 'door' else 'Bridge' if s == 'bridge' else None


def _validate_figures(ctx):
    ids, figure_of_socket = set(), {}
    pits = ctx.level.get('pits') or []
    for fig in ctx.level.get('figures') or []:
        if not fig or not fig.get('id'):
            raise Ch5Error(f"Level '{ctx.lid}': a figure is missing 'id'.")
        label = f"Level '{ctx.lid}': figure '{fig['id']}'"
        if fig['id'] in ids:
            raise Ch5Error(f"Level '{ctx.lid}': duplicate figure id '{fig['id']}'.")
        ids.add(fig['id'])
        shape = figure_shape(fig)
        if shape is None:
            raise Ch5Error(f"{label} has unknown shape '{fig.get('shape')}' (Door | Bridge).")
        pos_tol, ang_tol, hold = g(fig, 'posTolerance', DEFAULT_POS), g(fig, 'angleTolerance', DEFAULT_ANGLE), g(fig, 'hold', DEFAULT_HOLD)
        if pos_tol < MIN_POS - 1e-4 or pos_tol > MAX_POS + 1e-4:
            raise Ch5Error(f"{label}: posTolerance {fnum(pos_tol)} must be in [{fnum(MIN_POS)}, {fnum(MAX_POS)}].")
        if ang_tol < MIN_ANGLE - 1e-4 or ang_tol > MAX_ANGLE + 1e-4:
            raise Ch5Error(f"{label}: angleTolerance {fnum(ang_tol)} must be in [{fnum(MIN_ANGLE)}, {fnum(MAX_ANGLE)}].")
        if hold <= 0 or hold > 10:
            raise Ch5Error(f"{label}: hold {fnum(hold)} must be in (0, 10] seconds.")
        eye, look = v3(fig.get('eye')), v3(fig.get('lookAt'))
        if float(np.linalg.norm(look - eye)) < 0.1:
            raise Ch5Error(f"{label}: lookAt must be at least 0.1 m from eye.")

        pose_room, pose = None, 0
        pose_raw = fig.get('pose') or {}
        if pose_raw.get('roomId'):
            pose_room = ctx.room(pose_raw['roomId'])
            if pose_room is None:
                raise Ch5Error(f"{label}: pose names unknown room '{pose_raw['roomId']}'.")
            if not is_rotatable(pose_room):
                raise Ch5Error(f"{label}: pose room '{pose_room['roomId']}' is not rotatable.")
            pose = int(pose_raw.get('pose', 0))
            if pose < 0 or pose >= len(ALL24):
                raise Ch5Error(f"{label}: pose {pose} of room '{pose_room['roomId']}' is out of range (0-23).")
            if pose not in reachable_poses(pose_room):
                axes = ', '.join(pose_room['rotation']['allowedAxes'])
                raise Ch5Error(f"{label}: pose {pose} cannot be reached by room '{pose_room['roomId']}' with axes {axes}.")

        stand = room_containing(ctx.rooms, eye)
        if stand is None:
            raise Ch5Error(f"{label}: its eye {fvec(eye)} is not inside any room.")
        stand_pose = pose if stand is pose_room else initial_pose(stand.get('rotation') or {}) if is_rotatable(stand) else 0
        down = snap(ALL24[stand_pose].T @ gravity_axis(stand))
        ground = ground_point(stand, authored_local(stand, eye, stand_pose), down)
        for door in stand.get('doors') or []:
            lo, hi = door_trigger_zone(stand, door)
            if np.all(ground >= lo) and np.all(ground <= hi):
                raise Ch5Error(f"{label}: its standpoint in room '{stand['roomId']}' is inside the doorway zone of '{door['socketId']}'.")

        seen = room_containing(ctx.rooms, look)
        for r in (stand, seen, pose_room):
            if r is not None and is_scalable(r):
                raise Ch5Error(f"{label} involves scalable room '{r['roomId']}'; figures and scale do not combine (§4).")

        if shape == 'Door':
            sid = fig.get('socket')
            if not sid or sid not in ctx.sockets:
                raise Ch5Error(f"{label}: door figure names unknown socket '{sid}'.")
            sroom, sdoor = ctx.sockets[sid]
            if not sdoor.get('concealed'):
                raise Ch5Error(f"{label}: socket '{sid}' must set \"concealed\": true.")
            if is_scalable(sroom):
                raise Ch5Error(f"{label}: socket '{sid}' is in scalable room '{sroom['roomId']}' (§4).")
            if sid in figure_of_socket:
                raise Ch5Error(f"{label}: socket '{sid}' is already revealed by figure '{figure_of_socket[sid]}'.")
            figure_of_socket[sid] = fig['id']
        else:
            if fig.get('socket'):
                raise Ch5Error(f"{label}: a Bridge figure cannot name a socket.")
            if float(np.linalg.norm(v3(fig.get('to')) - v3(fig.get('from')))) < 0.1:
                raise Ch5Error(f"{label}: bridge 'from' and 'to' must be at least 0.1 m apart.")
            width = g(fig, 'width', 1.6)
            if width <= 0 or width > 4:
                raise Ch5Error(f"{label}: bridge width {fnum(width)} must be in (0, 4].")
            if fig.get('pit') and not any(p.get('id') == fig['pit'] for p in pits):
                raise Ch5Error(f"{label} names unknown pit '{fig['pit']}'.")
    for sid, (room, door) in ctx.sockets.items():
        if door.get('concealed') and sid not in figure_of_socket and not _cue_reveals(ctx.level, sid):   # Ch7: or a cue reveals it
            raise Ch5Error(f"Level '{ctx.lid}': concealed socket '{sid}' (room '{room['roomId']}') has no door figure.")


def _cue_reveals(level, sid):
    """LevelLayout.CueReveals (Ch7 stage machinery): some cue page reveals the socket."""
    return any(e.get('reveal') == sid for c in level.get('cues') or [] for e in (c or {}).get('effects') or [])


def _validate_mirrors(ctx):
    ids, crank_ids = set(), set()
    for m in ctx.level.get('mirrors') or []:
        if not m or not m.get('id'):
            raise Ch5Error(f"Level '{ctx.lid}': a mirror is missing 'id'.")
        label = f"Level '{ctx.lid}': mirror '{m['id']}'"
        if m['id'] in ids:
            raise Ch5Error(f"Level '{ctx.lid}': duplicate mirror id '{m['id']}'.")
        ids.add(m['id'])
        room = ctx.room(m.get('roomId'))
        if room is None:
            raise Ch5Error(f"{label} names unknown room '{m.get('roomId')}'.")
        if is_rotatable(room) or is_scalable(room):
            raise Ch5Error(f"{label} is in room '{room['roomId']}', which must be neither rotatable nor scalable.")
        if not is_inside(room, v3(m.get('position'))):
            raise Ch5Error(f"{label}: its position {fvec(v3(m.get('position')))} must be inside room '{room['roomId']}'.")
        tilt = g(m, 'tilt', 25.0)
        if tilt <= 0 or tilt >= 90:
            raise Ch5Error(f"{label}: tilt {fnum(tilt)} must be in (0, 90) degrees.")
        if 'yawSteps' in m:
            raise Ch5Error(f"{label}: yawSteps is no longer supported; use yawRange + initialYaw.")
        r = m.get('yawRange')
        if not isinstance(r, list) or len(r) != 2:
            raise Ch5Error(f"{label}: yawRange must be [min, max].")
        lo, hi = float(r[0]), float(r[1])
        if not lo < hi:
            raise Ch5Error(f"{label}: yawRange [{fnum(lo)}, {fnum(hi)}] needs min < max.")
        span = 360 if m.get('wideRange') else 180     # amendment §2 (user, 2026-11-24): <= 180 unless wideRange
        if hi - lo > span + 1e-6:
            raise Ch5Error(f"{label}: yawRange [{fnum(lo)}, {fnum(hi)}] spans more than {span} degrees"
                           + ("." if span == 360 else " (set wideRange for up to 360)."))
        y0 = initial_yaw(m)
        if y0 < lo - 1e-6 or y0 > hi + 1e-6:
            raise Ch5Error(f"{label}: initialYaw {fnum(y0)} is outside yawRange [{fnum(lo)}, {fnum(hi)}].")
        cranks = m.get('cranks') or []
        if not cranks:
            raise Ch5Error(f"{label} needs at least one crank.")
        for c in cranks:
            if not c or not c.get('id'):
                raise Ch5Error(f"{label} has a crank without 'id'.")
            if c['id'] in crank_ids:
                raise Ch5Error(f"{label}: duplicate crank id '{c['id']}'.")
            crank_ids.add(c['id'])
            if room_containing(ctx.rooms, v3(c.get('position'))) is None:
                raise Ch5Error(f"{label}: crank '{c['id']}' at {fvec(v3(c.get('position')))} is not inside any room.")


def surface_rule(surface):
    r = surface.get('rule')
    if not r or str(r).lower() == 'shadow':
        return 'Shadow'
    return 'Light' if str(r).lower() == 'light' else None


def _validate_surfaces(ctx, warnings):
    ids, surface_rooms = set(), set()
    pits = ctx.level.get('pits') or []
    for s in ctx.level.get('shadowSurfaces') or []:
        if not s or not s.get('id'):
            raise Ch5Error(f"Level '{ctx.lid}': a shadow surface is missing 'id'.")
        label = f"Level '{ctx.lid}': shadow surface '{s['id']}'"
        if s['id'] in ids:
            raise Ch5Error(f"Level '{ctx.lid}': duplicate shadow surface id '{s['id']}'.")
        ids.add(s['id'])
        room = ctx.room(s.get('roomId'))
        if room is None:
            raise Ch5Error(f"{label} names unknown room '{s.get('roomId')}'.")
        if is_rotatable(room) or is_scalable(room):
            raise Ch5Error(f"{label} is in room '{room['roomId']}', which must be neither rotatable nor scalable (§3.2).")
        if surface_rule(s) is None:
            raise Ch5Error(f"{label} has unknown rule '{s.get('rule')}' (Shadow | Light).")
        a = s.get('area') or {}
        x0, x1, z0, z1 = (float(a.get(k, 0.0)) for k in ('xMin', 'xMax', 'zMin', 'zMax'))
        if x1 <= x0 or z1 <= z0:
            raise Ch5Error(f"{label}: area must be non-empty (xMin < xMax, zMin < zMax).")
        for v in (x0, x1, z0, z1):
            # float32 like the C# (an edge such as 48.03 is off the grid; 31 is on it)
            q = float(np.float32(v)) / G.CELL_SIZE
            if abs(q - round(q)) > 1e-3:
                raise Ch5Error(f"{label}: area edge {fnum(v)} is not on the {fnum(G.CELL_SIZE)} m grid.")
        pos, size = v3(room.get('position')), v3(room.get('size'))
        y = float(s.get('y', 0.0))
        local_y = y - pos[1]
        if local_y <= 0 or local_y >= size[1]:
            raise Ch5Error(f"{label}: y {fnum(y)} must be strictly between the floor and the top of room '{room['roomId']}'.")
        h, eps = size / 2, 1e-3
        if x0 < pos[0] - h[0] - eps or x1 > pos[0] + h[0] + eps or z0 < pos[2] - h[2] - eps or z1 > pos[2] + h[2] + eps:
            raise Ch5Error(f"{label}: area must lie inside room '{room['roomId']}'.")
        if s.get('pitReturn'):
            pit = next((p for p in pits if p.get('id') == s['pitReturn']), None)
            if pit is None:
                raise Ch5Error(f"{label}: pitReturn names unknown pit '{s['pitReturn']}'.")
            if pit.get('roomId') != room['roomId']:
                raise Ch5Error(f"{label}: pit '{pit['id']}' is in room '{pit.get('roomId')}', not '{room['roomId']}'.")
        mirror = mirror_of(ctx.level, s)
        if mirror is None:
            raise Ch5Error(f"{label}: room '{room['roomId']}' must hold exactly one mirror, or the surface must name one ('mirror')."
                           if not s.get('mirror') else f"{label} names unknown mirror '{s['mirror']}'.")
        for yaw in yaw_samples(mirror) if surface_present(s, 'Day') else ():
            if light_at(ctx.level, mirror, yaw)[1] > -0.2:
                raise Ch5Error(f"{label}: mirror '{mirror['id']}' yaw {fnum(yaw)} sends the sun (nearly) flat or upward; "
                               f"the light must fall onto the surface.")
        surface_rooms.add(room['roomId'])
        unlit = unlit_steps(ctx.level, s) if surface_present(s, 'Day') else []
        if unlit:
            warnings.append(f"Level '{ctx.lid}': shadow surface '{s['id']}': mirror '{mirror['id']}' lets no light onto it "
                            f"at {len(unlit)} sampled yaws ({fnum(unlit[0])} .. {fnum(unlit[-1])}).")
    caster_ids = set()
    for c in ctx.level.get('casters') or []:
        if not c or not c.get('id'):
            raise Ch5Error(f"Level '{ctx.lid}': a caster is missing 'id'.")
        label = f"Level '{ctx.lid}': caster '{c['id']}'"
        if c['id'] in caster_ids:
            raise Ch5Error(f"Level '{ctx.lid}': duplicate caster id '{c['id']}'.")
        caster_ids.add(c['id'])
        room = ctx.room(c.get('roomId'))
        if room is None:
            raise Ch5Error(f"{label} names unknown room '{c.get('roomId')}'.")
        if room['roomId'] not in surface_rooms:
            raise Ch5Error(f"{label} is in room '{room['roomId']}', which has no shadow surface.")
        size = v3(c.get('size'))
        if size[0] <= 0 or size[1] <= 0 or size[2] <= 0:
            raise Ch5Error(f"{label} has non-positive size {fvec(size)}.")
        pos, rs = v3(room.get('position')), v3(room.get('size'))
        lo, hi = v3(c.get('center')) - size / 2 - pos, v3(c.get('center')) + size / 2 - pos
        h, eps = rs / 2, 1e-3
        if lo[0] < -h[0] - eps or hi[0] > h[0] + eps or lo[2] < -h[2] - eps or hi[2] > h[2] + eps or lo[1] < -eps or hi[1] > rs[1] + eps:
            raise Ch5Error(f"{label} must be entirely inside room '{room['roomId']}'.")


def has_ch5_data(level):
    if any(level.get(k) for k in ('figures', 'pits', 'mirrors', 'shadowSurfaces', 'casters', 'nightStars', 'timeSwitch',
                                  'nightGoal', 'moonWells')):
        return True
    # night fields that may appear alone (C# LevelLayout.Validate always runs ValidateNight): sun.night, a latch, a
    # night hint, a per-aperture occlusion (Ch5_Night_Amendment §3)
    if (level.get('sun') or {}).get('night') is not None:
        return True
    if any('latch' in o for _, o, _ in _sources(level).values()):
        return True
    if any(is_night_hint(h) for h in level.get('hints') or []):
        return True
    rooms = level.get('rooms') or []
    if any(a.get('occlusion') for r in rooms for a in r.get('apertures') or []):
        return True
    return any(is_scalable(r) for r in rooms)


def is_night_hint(hint):
    """C# IsNightFallHint / IsNightVerbHint: Enum.TryParse ignoring case."""
    on, show = hint.get('on'), hint.get('show')
    return (isinstance(on, str) and on.strip().lower() == 'nightfall') or \
           (isinstance(show, str) and show.strip().lower() == 'night')


def check(level, warnings=None):
    """Room / door rules first (as RoomLayout.Validate), then ValidateCh5. Raises Ch5Error."""
    warnings = [] if warnings is None else warnings
    lid = level.get('levelId')
    for room in level.get('rooms') or []:
        try:
            check_room_scale(room)
            for door in room.get('doors') or []:
                check_door_concealed(door)
        except Ch5Error as e:
            msg = str(e)
            prefix = f"Room '{room.get('roomId')}': "
            raise Ch5Error(f"Level '{lid}': " + (msg if msg.startswith(prefix) else prefix + msg)) from None
    ctx = _Ctx(level)
    _validate_scalable_rooms(ctx)
    _validate_pits(ctx)
    _validate_figures(ctx)
    _validate_mirrors(ctx)
    _validate_surfaces(ctx, warnings)
    _validate_night(ctx)
    return warnings


def _sources(level):
    """{id: (room, fixture or plate dict, 'sensor' | 'plate')} of every power source (LevelLayout fixtures)."""
    out = {}
    for room in level.get('rooms') or []:
        for f in room.get('fixtures') or []:
            if str(f.get('type', '')).lower() == 'sensor' and f.get('id'):
                out[f['id']] = (room, f, 'sensor')
            elif isinstance(f.get('plate'), dict) and f['plate'].get('id'):
                out[f['plate']['id']] = (room, f['plate'], 'plate')
    return out


def _validate_night(ctx):
    """Ch5_Night_Amendment §3: every night field, and none of them without sun.night."""
    level, lid = ctx.level, ctx.lid
    sources = _sources(level)
    night = has_night(level)
    figures = level.get('figures') or []
    surfaces = level.get('shadowSurfaces') or []
    stars = level.get('nightStars') or []
    sun = level.get('sun') or {}
    for room in level.get('rooms') or []:
        for a in room.get('apertures') or []:
            if a.get('occlusion') and sun.get('occlusion'):
                raise Ch5Error(f"Level '{lid}': aperture '{a.get('id')}' has occlusion, which cannot be combined with "
                               f"the level's sun.occlusion (§3).")
    # a figure's time is checked on every level (a day level too: "dusk" is no time), C# the same
    for f in figures:
        if figure_time(f) not in ('day', 'night'):
            raise Ch5Error(f"Level '{lid}': figure '{f.get('id')}' has unknown time '{f.get('time')}' (day | night).")
    if not night:
        used = [k for k in ('timeSwitch', 'nightStars', 'nightGoal', 'moonWells') if level.get(k)]
        used += [f"figure '{f.get('id')}' time night" for f in figures if figure_time(f) == 'night']
        # C# FigureLayout.HasRequires: stars listed (an empty "requires" is the all-default instance)
        used += [f"figure '{f.get('id')}' requires" for f in figures if (f.get('requires') or {}).get('nightStars')]
        used += [f"shadow surface '{s.get('id')}' time {s.get('time')}" for s in surfaces if s.get('time')]
        # Ch7 §8 (2026-12-09): chapter 7 levels latch without a night (C# LevelLayout.IsCh7Level)
        import check_ch7
        if not check_ch7.has_ch7_data(level):
            used += [f"source '{sid}' latch" for sid, (_, o, _) in sources.items() if o.get('latch')]
        used += [f"hint on {h.get('on')}" for h in level.get('hints') or [] if is_night_hint(h)]
        if used:
            raise Ch5Error(f"Level '{lid}': {used[0]} needs sun.night (a level without night may not use night fields).")
        return
    d = v3((sun.get('night') or {}).get('direction'))
    if abs(float(np.linalg.norm(d)) - 1.0) > 1e-3 or d[1] >= 0:
        raise Ch5Error(f"Level '{lid}': sun.night.direction {fvec(d)} must be a unit vector pointing down (y < 0).")
    ts = level.get('timeSwitch') or {}
    if not ts:
        raise Ch5Error(f"Level '{lid}': a level with sun.night needs timeSwitch.")
    room = ctx.room(ts.get('roomId'))
    if room is None:
        raise Ch5Error(f"Level '{lid}': timeSwitch names unknown room '{ts.get('roomId')}'.")
    if is_rotatable(room) or is_scalable(room):
        raise Ch5Error(f"Level '{lid}': timeSwitch room '{room['roomId']}' must be neither rotatable nor scalable.")
    own = {d.get('socketId') for d in room.get('doors') or []}
    doors = ts.get('nightDoors') or []
    if not doors:
        raise Ch5Error(f"Level '{lid}': timeSwitch.nightDoors must name at least one door of '{room['roomId']}'.")
    for sid in doors:
        if sid not in own:
            raise Ch5Error(f"Level '{lid}': timeSwitch night door '{sid}' is not a door of room '{room['roomId']}'.")
    if len(set(doors)) != len(doors):
        raise Ch5Error(f"Level '{lid}': timeSwitch.nightDoors lists a door twice.")
    keep = keep_doors(level)   # c5-p0 P0-1 (user 2026-11-30): same checks and messages as LevelLayoutCh5Night
    for sid in keep:
        if sid not in own:
            raise Ch5Error(f"Level '{lid}': timeSwitch keep door '{sid}' is not a door of room '{room['roomId']}'.")
        if sid in doors:
            raise Ch5Error(f"Level '{lid}': timeSwitch door '{sid}' is both a night door and a keep door.")
    if len(set(keep)) != len(keep):
        raise Ch5Error(f"Level '{lid}': timeSwitch.keepDoors lists a door twice.")
    req = ts.get('requires')
    if 'requires' in ts:  # user 2026-11-27: night only after the day locks (no night route around a day puzzle);
        # a written "requires": null is an error like an empty one (C# LevelJsonKeys / LevelLayout.Validate)
        need = req.get('latched') if isinstance(req, dict) else None
        if not isinstance(need, list) or not need:
            raise Ch5Error(f"Level '{lid}': timeSwitch.requires.latched must list at least one latch source.")
        # JsonUtility reads a non-string entry of a List<string> (null, an object) as "": same message as the C#
        need = [sid if isinstance(sid, str) else '' for sid in need]
        if len(set(need)) != len(need):
            raise Ch5Error(f"Level '{lid}': timeSwitch.requires.latched lists a source twice.")
        srcs = _sources(level)
        for sid in need:
            if sid not in srcs:
                raise Ch5Error(f"Level '{lid}': timeSwitch requires unknown source '{sid}'.")
            if not srcs[sid][1].get('latch'):
                raise Ch5Error(f"Level '{lid}': timeSwitch requires source '{sid}', which does not latch.")
    zones = {z.get('id'): set(z.get('rooms') or []) for z in level.get('zones') or []}
    star_ids, star_zones = set(), {}
    for k, st in enumerate(stars):
        sid = st.get('id')
        if not sid:
            raise Ch5Error(f"Level '{lid}': night star #{k} is missing 'id'.")
        label = f"Level '{lid}': night star '{sid}'"
        if sid in star_ids:
            raise Ch5Error(f"Level '{lid}': duplicate night star id '{sid}'.")
        star_ids.add(sid)
        if zones:
            z = st.get('zone')
            if z not in zones:
                raise Ch5Error(f"{label} names unknown zone '{z}'.")
            if z in star_zones:
                raise Ch5Error(f"{label}: zone '{z}' already has night star '{star_zones[z]}' (at most one per zone).")
            star_zones[z] = sid
        trig, sensor = st.get('trigger'), st.get('sensor')
        if bool(trig) == bool(sensor):
            raise Ch5Error(f"{label} needs exactly one of 'trigger' and 'sensor'.")
        if trig:
            tr = ctx.room(trig.get('roomId'))
            if tr is None:
                raise Ch5Error(f"{label}: trigger names unknown room '{trig.get('roomId')}'.")
            if min(v3(trig.get('size'))) <= 0:
                raise Ch5Error(f"{label}: trigger size must be positive.")
            if zones and tr['roomId'] not in zones[st.get('zone')]:
                raise Ch5Error(f"{label}: trigger room '{tr['roomId']}' is not in zone '{st.get('zone')}'.")
            if st.get('when'):
                raise Ch5Error(f"{label}: 'when' is only for sensor stars.")
        else:
            src = sources.get(sensor)
            if src is None or src[2] != 'sensor':
                raise Ch5Error(f"{label} names unknown sensor '{sensor}'.")
            if st.get('when') not in ('lit', 'dark'):
                raise Ch5Error(f"{label}: when must be 'lit' or 'dark'.")
            if zones and src[0]['roomId'] not in zones[st.get('zone')]:
                raise Ch5Error(f"{label}: sensor '{sensor}' is not in zone '{st.get('zone')}'.")
    for f in figures:
        label = f"Level '{lid}': figure '{f.get('id')}'"
        if figure_time(f) not in ('day', 'night'):
            raise Ch5Error(f"{label} has unknown time '{f.get('time')}' (day | night).")
        req = f.get('requires') or {}
        if req.get('nightStars'):
            if figure_time(f) != 'night':
                raise Ch5Error(f"{label}: requires is only for night figures.")
            for star in req.get('nightStars') or []:
                if star not in star_ids:
                    raise Ch5Error(f"{label} requires unknown night star '{star}'.")
    for s in surfaces:
        if surface_time(s) not in ('both', 'day', 'night'):
            raise Ch5Error(f"Level '{lid}': shadow surface '{s.get('id')}' has unknown time '{s.get('time')}' (both | day | night).")
    for sid, (_, o, kind) in sources.items():
        if 'latch' in o and not isinstance(o['latch'], bool):
            raise Ch5Error(f"Level '{lid}': source '{sid}' latch must be true or false.")
    goal = level.get('nightGoal')
    if goal:
        gr = ctx.room(goal.get('roomId'))
        if gr is None:
            raise Ch5Error(f"Level '{lid}': nightGoal names unknown room '{goal.get('roomId')}'.")
        if is_rotatable(gr):
            raise Ch5Error(f"Level '{lid}': nightGoal room '{gr['roomId']}' must not be rotatable.")
        if min(v3(goal.get('size'))) <= 0:
            raise Ch5Error(f"Level '{lid}': nightGoal size must be positive.")
    _validate_wells(ctx)
    check_aperture_margins(level)


WELL_MIN_SIZE, WELL_MAX_SIZE = 0.6, 2.2     # §3.2: the grate's side (m)
WELL_MAX_Y = -0.5                           # §3.2: the well's light falls at least this steeply (direction.y)


def _validate_wells(ctx):
    """Zone_D_Night_MoonRelay_v0.1.md §3.2: each moon well. Same messages as C# LevelLayout.ValidateWells."""
    level, lid = ctx.level, ctx.lid
    mirrors = {m.get('id'): m for m in level.get('mirrors') or []}
    ids, fed = set(), {}
    catchers = {(w.get('catch') or {}).get('mirror') for w in level.get('moonWells') or []}
    for k, w in enumerate(level.get('moonWells') or []):
        wid = w.get('id')
        if not wid:
            raise Ch5Error(f"Level '{lid}': moon well #{k} is missing 'id'.")
        label = f"Level '{lid}': moon well '{wid}'"
        if wid in ids:
            raise Ch5Error(f"Level '{lid}': duplicate moon well id '{wid}'.")
        ids.add(wid)
        if str(w.get('time') or '').lower() != 'night':
            raise Ch5Error(f"{label}: time must be 'night'.")
        c = w.get('catch') or {}
        up = mirrors.get(c.get('mirror'))
        if up is None:
            raise Ch5Error(f"{label}: catch names unknown mirror '{c.get('mirror')}'.")
        room = ctx.room(c.get('roomId'))
        if room is None:
            raise Ch5Error(f"{label}: catch names unknown room '{c.get('roomId')}'.")
        if up.get('roomId') != room['roomId']:
            raise Ch5Error(f"{label}: catch mirror '{up['id']}' is not in room '{room['roomId']}'.")
        size = c.get('size')
        size = 0.0 if isinstance(size, bool) or not isinstance(size, (int, float)) else float(size)   # JsonUtility: 0
        if not WELL_MIN_SIZE <= size <= WELL_MAX_SIZE:
            raise Ch5Error(f"{label}: catch size {fnum(size)} must be in [{fnum(WELL_MIN_SIZE)}, {fnum(WELL_MAX_SIZE)}].")
        cx, cz = well_center(w)
        pos, rs = v3(room.get('position')), v3(room.get('size'))
        h = size / 2
        if not (pos[0] - rs[0] / 2 <= cx - h and cx + h <= pos[0] + rs[0] / 2
                and pos[2] - rs[2] / 2 <= cz - h and cz + h <= pos[2] + rs[2] / 2):
            raise Ch5Error(f"{label}: the grate at ({fnum(cx)}, {fnum(cz)}) is not inside room '{room['roomId']}'.")
        for f in room.get('fixtures') or []:
            if str(f.get('type', 'Block')).lower() != 'block':
                continue
            fc, fs = pos + v3(f.get('center')), v3(f.get('size'))
            if abs(cx - fc[0]) < fs[0] / 2 + h and abs(cz - fc[2]) < fs[2] / 2 + h:
                raise Ch5Error(f"{label}: the grate overlaps block '{f.get('id')}' of room '{room['roomId']}'.")
        down = mirrors.get(w.get('feeds'))
        if down is None:
            raise Ch5Error(f"{label} feeds unknown mirror '{w.get('feeds')}'.")
        if down.get('roomId') == up.get('roomId'):
            raise Ch5Error(f"{label}: fed mirror '{down['id']}' is in the catch mirror's room.")
        if down['id'] in fed:
            raise Ch5Error(f"{label}: mirror '{down['id']}' is already fed by moon well '{fed[down['id']]}'.")
        if down['id'] in catchers:
            raise Ch5Error(f"{label}: fed mirror '{down['id']}' may not catch for a moon well (no chains).")
        fed[down['id']] = wid
        d = v3(w.get('direction'))
        if abs(float(np.linalg.norm(d)) - 1.0) > 1e-3 or d[1] > WELL_MAX_Y:
            raise Ch5Error(f"{label}: direction {fvec(d)} must be a unit vector with y <= {fnum(WELL_MAX_Y)}.")


# ---------------------------------------------------------------- moon wells (Zone_D_Night_MoonRelay_v0.1.md, scheme B)

def moon_wells(level):
    return list(level.get('moonWells') or [])


def well_feeding(level, mirror_id):
    """The moon well that feeds mirror_id, or None."""
    return next((w for w in moon_wells(level) if w.get('feeds') == mirror_id), None)


def wells_caught_by(level, mirror_id):
    return [w for w in moon_wells(level) if (w.get('catch') or {}).get('mirror') == mirror_id]


def well_center(well):
    c = (well.get('catch') or {}).get('center') or {}
    return float(c.get('x', 0.0)), float(c.get('z', 0.0))


def grate_lit(level, well, yaw):
    """Night: the catch mirror at `yaw` catches the moon and none of the grate's four corners is in the shadow of a
    caster of the catch room on the light plane (catch.planeY). C# MoonWellMath.GrateLit."""
    c = well.get('catch') or {}
    mirror = next(m for m in level.get('mirrors') or [] if m.get('id') == c.get('mirror'))
    light = light_at(level, mirror, yaw, 'Night')
    if light is None:
        return False
    plane = float(c.get('planeY', 0.0))
    polys = [G.box_shadow(v3(k.get('center')), v3(k.get('size')), light, plane)
             for k in level.get('casters') or [] if k.get('roomId') == c.get('roomId')]
    cx, cz = well_center(well)
    h = float(c.get('size', 1.0)) / 2
    corners = [np.array([cx + sx * h, cz + sz * h]) for sx in (-1, 1) for sz in (-1, 1)]
    return not any(G.inside(p, q) for p in polys for q in corners)


def well_light(level, well, mirror, yaw):
    """The fed mirror's reflected light at `yaw` while its well is lit: the night rule applied to the well's axis."""
    w = v3(well.get('direction'))
    n = G.mirror_normal(g(mirror, 'tilt', 25.0), yaw)
    if float(np.dot(w, n)) >= 0.0:
        return None
    light = G.reflect(w, n)
    return None if light[1] > NO_LIGHT_Y else light


def check_aperture_margins(level):
    """§10 T2: in every reachable pose of its room and under each light, an aperture's facing dot(-light, normal)
    keeps APERTURE_MARGIN from LightBeamSolver.FacingThreshold (0.2), unless APERTURE_MARGIN_ACCEPTED explains it.
    Only levels with sun.night (the rule came with the moon)."""
    if not has_night(level):
        return
    from pose24 import ALL24
    from physical_model import NORMAL
    lid = level.get('levelId')
    for room in level.get('rooms') or []:
        apertures = room.get('apertures') or []
        if not apertures:
            continue
        for pose in reachable_poses(room):
            m = ALL24[pose]
            for a in apertures:
                n = m @ np.array(NORMAL[a['wall']], float)
                for time in TIMES:
                    dot = float(np.dot(-light_direction(level, time), n))
                    if abs(dot - 0.2) < APERTURE_MARGIN and (lid, a.get('id'), pose, time) not in APERTURE_MARGIN_ACCEPTED:
                        raise Ch5Error(f"Level '{lid}': aperture '{a.get('id')}' of room '{room['roomId']}' in pose {pose} "
                                       f"faces the {'sun' if time == 'Day' else 'moon'} at {dot:.3f}, within "
                                       f"{APERTURE_MARGIN} of the 0.2 threshold; move it or explain it in "
                                       f"APERTURE_MARGIN_ACCEPTED.")
