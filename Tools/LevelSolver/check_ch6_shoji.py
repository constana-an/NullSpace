"""Chapter 6 P2 shoji validation (Ch6_P2_Mechanics_Contract.md §7.3), called from check_ch6.check.

Mirrors Rooms/LevelLayoutCh6Shoji.cs ValidateShoji with the same messages (unknown / duplicate keys are
check_ch6.check_keys, which covers `lamps`, `lampSockets` and `shoji`).
"""

import math

import numpy as np

from check_ch5 import fnum, fvec, f02, g, v3, is_rotatable, is_scalable, gravity_axis, door_trigger_zone, door_cut, is_hatch

DEFAULT_SHOJI_DEPTH = 4.0       # LevelLayout.DefaultShojiDepth
MIN_SHOJI_DEPTH = 0.5
MAX_SHOJI_DEPTH = 12.0
DEFAULT_SHOJI_WIDTH = 3.0
DEFAULT_SHOJI_HEIGHT = 2.6
MIN_SHOJI_SIZE = 0.5
LAMP_SOCKET_SIDE = 0.5          # LevelLayout.LampSocketSide
LAMP_SOCKET_HEIGHT = 0.15
LAMP_SOCKET_WALL_CLEARANCE = 0.1
LAMP_SIDE = 0.32
LAMP_HEIGHT = 0.5
LAMP_WALL_CLEARANCE = 0.2
FOOTPRINT_LANTERN_BASE = 0.6    # check_ch6_footprints: the stone lantern box
FOOTPRINT_LANTERN_HEIGHT = 1.3
EPS = 1e-3

WALLS = ('North', 'South', 'East', 'West')
TANGENT = {'North': (1, 0, 0), 'South': (1, 0, 0), 'East': (0, 0, 1), 'West': (0, 0, 1)}
NORMAL = {'North': (0, 0, 1), 'South': (0, 0, -1), 'East': (1, 0, 0), 'West': (-1, 0, 0)}

from check_ch6 import Ch6Error, _fixture_bounds  # noqa: E402  (check_ch6 imports this module lazily)


class ShojiError(Ch6Error):
    pass


def has_shoji(level):
    return any(room.get('lamps') or room.get('lampSockets') or room.get('shoji') for room in level.get('rooms') or [])


def _wall(s):
    w = s.get('wall')
    if not isinstance(w, str):
        return None
    for side in WALLS:
        if side.lower() == w.lower():
            return side
    return None


def _half(room, side):
    rs = v3(room.get('size'))
    return rs[2] / 2 if side in ('North', 'South') else rs[0] / 2


def dims(s):
    return (g(s, 'width', DEFAULT_SHOJI_WIDTH), g(s, 'height', DEFAULT_SHOJI_HEIGHT), g(s, 'depth', DEFAULT_SHOJI_DEPTH),
            g(s, 'offset', 0.0), g(s, 'elevation', 0.0))


def local_frame(room, s):
    """ShojiLayout.LocalFrame: (centre on the interior face, outward normal, viewer's right, up), room-local."""
    side = _wall(s)
    w, h, _, offset, elevation = dims(s)
    tangent, normal = np.array(TANGENT[side], float), np.array(NORMAL[side], float)
    up = np.array([0.0, 1.0, 0.0])
    right = np.cross(up, normal)
    center = tangent * offset + normal * _half(room, side) + up * (elevation + h / 2)
    return center, normal, right, up


def world_frame(room, s):
    c, n, r, u = local_frame(room, s)
    return v3(room.get('position')) + c, n, r, u


def wall_cut(room, s):
    side = _wall(s)
    w, h, _, offset, elevation = dims(s)
    t = g(room, 'wallThickness', 0.25)
    tangent, normal = np.array(TANGENT[side], float), np.array(NORMAL[side], float)
    c = tangent * offset + normal * (_half(room, side) + t / 2) + np.array([0.0, elevation + h / 2, 0.0])
    size = np.abs(tangent) * w + np.array([0.0, h, 0.0]) + np.abs(normal) * t
    return c - size / 2, c + size / 2


def lit_volume_world(room, s):
    c, n, r, u = world_frame(room, s)
    w, h, depth, _, _ = dims(s)
    center = c + n * (depth / 2)
    size = np.abs(r) * w + np.abs(u) * h + np.abs(n) * depth
    return center - size / 2, center + size / 2


def stand_bounds(p):
    hh = LAMP_SOCKET_HEIGHT + LAMP_HEIGHT
    return p + np.array([-LAMP_SOCKET_SIDE / 2, 0.0, -LAMP_SOCKET_SIDE / 2]), p + np.array([LAMP_SOCKET_SIDE / 2, hh, LAMP_SOCKET_SIDE / 2])


def lamp_bounds(p):
    return p + np.array([-LAMP_SIDE / 2, 0.0, -LAMP_SIDE / 2]), p + np.array([LAMP_SIDE / 2, LAMP_HEIGHT, LAMP_SIDE / 2])


def _overlaps(a, b, eps=1e-4):
    """LevelLayout.Overlaps: strict (touching faces do not count)."""
    (alo, ahi), (blo, bhi) = a, b
    return all(alo[k] < bhi[k] - eps and blo[k] < ahi[k] - eps for k in range(3))


def _bounds(c_s):
    c, s = c_s
    return c - s / 2, c + s / 2


def check(level, warnings):
    lid = level.get('levelId', '?')
    rooms = level.get('rooms') or []
    ids = set()

    def take(prefix, oid):
        if oid in ids:
            raise ShojiError(f"{prefix}: duplicate id '{oid}' (lamps, lamp sockets and shoji share one namespace).")
        ids.add(oid)

    for room in rooms:
        rid = room.get('roomId')
        for i, s in enumerate(room.get('shoji') or []):
            if not isinstance(s, dict) or not s.get('id'):
                raise ShojiError(f"Level '{lid}' room '{rid}' shoji '#{i}': is missing 'id'.")
            prefix = f"Level '{lid}' room '{rid}' shoji '{s['id']}'"
            take(prefix, s['id'])
            _check_panel(level, room, s, prefix)
    sockets = {}
    for room in rooms:
        rid = room.get('roomId')
        stands = room.get('lampSockets') or []
        for i, s in enumerate(stands):
            if not isinstance(s, dict) or not s.get('id'):
                raise ShojiError(f"Level '{lid}' room '{rid}' lamp socket '#{i}': is missing 'id'.")
            prefix = f"Level '{lid}' room '{rid}' lamp socket '{s['id']}'"
            take(prefix, s['id'])
            _check_socket(room, s, prefix)
            sockets[s['id']] = (room, s)
        for i in range(len(stands)):
            for j in range(i + 1, len(stands)):
                if _overlaps(stand_bounds(v3(stands[i].get('position'))), stand_bounds(v3(stands[j].get('position')))):
                    raise ShojiError(f"Level '{lid}' room '{rid}' lamp socket '{stands[j]['id']}': overlaps lamp socket '{stands[i]['id']}'.")
    socket_lamp = {}
    for room in rooms:
        rid = room.get('roomId')
        for i, l in enumerate(room.get('lamps') or []):
            if not isinstance(l, dict) or not l.get('id'):
                raise ShojiError(f"Level '{lid}' room '{rid}' lamp '#{i}': is missing 'id'.")
            prefix = f"Level '{lid}' room '{rid}' lamp '{l['id']}'"
            take(prefix, l['id'])
            on_socket = bool(l.get('socket'))
            if on_socket == ('position' in l):
                raise ShojiError(f"{prefix}: needs exactly one of 'socket' or 'position'.")
            if on_socket:
                if l['socket'] not in sockets:
                    raise ShojiError(f"{prefix}: socket '{l['socket']}' is not a lamp socket of this level.")
                if l['socket'] in socket_lamp:
                    raise ShojiError(f"{prefix}: socket '{l['socket']}' already holds lamp '{socket_lamp[l['socket']]}'.")
                socket_lamp[l['socket']] = l['id']
            else:
                _check_floor_lamp(room, l, prefix)


def _check_panel(level, room, s, prefix):
    rid = room.get('roomId')
    if is_rotatable(room):
        raise ShojiError(f"{prefix}: shoji need a room that cannot rotate.")
    if is_scalable(room):
        raise ShojiError(f"{prefix}: shoji need a room that cannot scale.")
    side = _wall(s)
    if side is None:
        raise ShojiError(f"{prefix}: wall '{s.get('wall')}' must be North, South, East or West.")
    w, h, depth, offset, elevation = dims(s)
    if not (w >= MIN_SHOJI_SIZE) or not (h >= MIN_SHOJI_SIZE) or math.isinf(w) or math.isinf(h):
        raise ShojiError(f"{prefix}: width and height must be at least {MIN_SHOJI_SIZE:g} m.")
    rs = v3(room.get('size'))
    length = rs[0] if side in ('North', 'South') else rs[2]
    if abs(offset) + w / 2 > length / 2 + EPS or elevation < -EPS or elevation + h > rs[1] + EPS:
        raise ShojiError(f"{prefix}: the paper must lie inside the {side} wall of room '{rid}'.")
    if math.isnan(depth) or depth < MIN_SHOJI_DEPTH or depth > MAX_SHOJI_DEPTH:
        raise ShojiError(f"{prefix}: depth {fnum(depth)} must be in [0.5, 12].")
    panel = wall_cut(room, s)
    for door in room.get('doors') or []:
        if is_hatch(door) or door.get('wall') != side:
            continue
        if _overlaps(panel, _bounds(door_cut(room, door))):
            raise ShojiError(f"{prefix}: overlaps door '{door.get('socketId')}' on the {side} wall.")
    for wd in room.get('windows') or []:
        if wd.get('wall') != side:
            continue
        wo, ww = g(wd, 'offset', 0.0), g(wd, 'width', 0.0)
        we, wh = g(wd, 'elevation', 0.0), g(wd, 'height', 0.0)
        if offset - w / 2 < wo + ww / 2 - 1e-4 and wo - ww / 2 < offset + w / 2 - 1e-4 and elevation < we + wh - 1e-4 and we < elevation + h - 1e-4:
            raise ShojiError(f"{prefix}: overlaps a window on the {side} wall.")
    panels = room.get('shoji') or []
    mine = next(i for i, o in enumerate(panels) if o is s)
    for other in panels[:mine]:
        if _wall(other) == side and _overlaps(panel, wall_cut(room, other)):
            raise ShojiError(f"{prefix}: overlaps shoji '{other.get('id')}' on the {side} wall.")
    behind_id = s.get('behind')
    if not behind_id:
        raise ShojiError(f"{prefix}: is missing 'behind' (the room the shoji looks into).")
    behind = next((r for r in level.get('rooms') or [] if r.get('roomId') == behind_id), None)
    if behind is None:
        raise ShojiError(f"{prefix}: behind '{behind_id}' is not a room of this level.")
    if behind is room:
        raise ShojiError(f"{prefix}: behind must be another room, not '{rid}' itself.")
    bs, bp = v3(behind.get('size')), v3(behind.get('position'))
    interior = (bp + np.array([-bs[0] / 2, 0.0, -bs[2] / 2]), bp + np.array([bs[0] / 2, bs[1], bs[2] / 2]))
    if not _overlaps(lit_volume_world(room, s), interior):
        raise ShojiError(f"{prefix}: behind room '{behind_id}' is not within the lit depth ({depth:g} m behind the {side} wall).")


def _check_floor_clear(room, b, prefix):
    for fx in room.get('fixtures') or []:
        if _overlaps(_fixture_bounds(room, fx), b):
            raise ShojiError(f"{prefix}: overlaps fixture '{fx.get('id')}'.")
    for door in room.get('doors') or []:
        if _overlaps(door_trigger_zone(room, door), b):
            raise ShojiError(f"{prefix}: overlaps door '{door.get('socketId')}' or its trigger zone.")
    for f in room.get('footprints') or []:
        p = v3(f.get('lantern'))
        half = FOOTPRINT_LANTERN_BASE / 2
        if _overlaps((p + np.array([-half, 0.0, -half]), p + np.array([half, FOOTPRINT_LANTERN_HEIGHT, half])), b):
            raise ShojiError(f"{prefix}: overlaps the stone lantern of footprints '{f.get('id')}'.")


def _on_floor_gravity(room, prefix, what):
    gv = gravity_axis(room)
    if not np.allclose(gv, (0, -1, 0)):
        raise ShojiError(f"{prefix}: {what} gravity -Y (room gravity {fvec(gv)}).")


def _check_socket(room, s, prefix):
    rid = room.get('roomId')
    if is_scalable(room):
        raise ShojiError(f"{prefix}: lamp sockets need a room that cannot scale.")
    _on_floor_gravity(room, prefix, 'lamp sockets need')
    p, rs = v3(s.get('position')), v3(room.get('size'))
    if abs(p[1]) > EPS:
        raise ShojiError(f"{prefix}: position must be on the floor (y 0, got {fnum(p[1])}).")
    half = LAMP_SOCKET_SIDE / 2 + LAMP_SOCKET_WALL_CLEARANCE
    if abs(p[0]) > rs[0] / 2 - half or abs(p[2]) > rs[2] / 2 - half:
        raise ShojiError(f"{prefix}: at {fvec(p)} the stand must be at least {f02(LAMP_SOCKET_WALL_CLEARANCE)} m from the walls of room '{rid}'.")
    _check_floor_clear(room, stand_bounds(p), prefix)
    seen = set()
    own = {x.get('id') for x in room.get('shoji') or []}
    for sid in s.get('shoji') or []:
        if sid in seen:
            raise ShojiError(f"{prefix}: lists shoji '{sid}' twice.")
        seen.add(sid)
        if sid not in own:
            raise ShojiError(f"{prefix}: shoji '{sid}' is not a shoji of room '{rid}'.")


def _check_floor_lamp(room, l, prefix):
    rid = room.get('roomId')
    if is_rotatable(room):
        raise ShojiError(f"{prefix}: a lamp on the floor needs a room that cannot rotate (use a lamp socket there).")
    if is_scalable(room):
        raise ShojiError(f"{prefix}: a lamp on the floor needs a room that cannot scale.")
    _on_floor_gravity(room, prefix, 'a lamp on the floor needs')
    p, rs = v3(l.get('position')), v3(room.get('size'))
    if abs(p[1]) > EPS:
        raise ShojiError(f"{prefix}: position must be on the floor (y 0, got {fnum(p[1])}).")
    half = LAMP_SIDE / 2 + LAMP_WALL_CLEARANCE
    if abs(p[0]) > rs[0] / 2 - half or abs(p[2]) > rs[2] / 2 - half:
        raise ShojiError(f"{prefix}: at {fvec(p)} the lamp must be at least {f02(LAMP_WALL_CLEARANCE)} m from the walls of room '{rid}'.")
    b = lamp_bounds(p)
    _check_floor_clear(room, b, prefix)
    for s in room.get('lampSockets') or []:
        if _overlaps(b, stand_bounds(v3(s.get('position')))):
            raise ShojiError(f"{prefix}: overlaps lamp socket '{s.get('id')}'.")
