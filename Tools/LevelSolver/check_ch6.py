"""Chapter 6 level-data validation for check_level_json.py (Ch6_Mechanics_Contract.md §1.3 / §2.3 / §3.3).

P0 entry point (2026-11-27): ports Rooms/LevelJsonKeys.cs for the chapter 6 objects only (unknown / duplicate keys in
a room's `ice`, `iceFloors`, `standingDoors` (+ `front` / `back`) and their vectors, with the same messages). The value
rules (LevelLayoutCh6.ValidateSteamAndIce / ValidateIceFloors / ValidateStandingDoors) are filled by the work packages
W1 / W2 / W3 in both languages; until then `check` accepts every chapter 6 value.
"""

import math
import numpy as np

from check_ch5 import (
    Pairs, _as_pairs, Ch5Error, VECTOR,
    fnum, fvec, g, v3, kind, local_up, outward_normal, opening_center, door_dims,
    SIDES, ROOM_OVERLAP_TOLERANCE, intersects, is_rotatable, door_cut,
)

CH6_KEYS = ('"ice"', '"iceFloors"', '"standingDoors"', '"footprints"', '"lamps"', '"lampSockets"', '"shoji"',
            '"platforms"', '"snowSources"', '"snowBuckets"', '"pools"', '"poolValves"', '"poolInlets"')
ICE_KEYS = ('id', 'seal', 'center', 'size', 'meltFrom')
ICE_FLOOR_KEYS = ('id', 'face', 'center', 'size')
STANDING_DOOR_KEYS = ('id', 'center', 'facing', 'front', 'back')
FOOTPRINT_KEYS = ('id', 'lantern', 'plate', 'snow')          # P2 §6.3
LAMP_KEYS = ('id', 'socket', 'position', 'yaw')              # P2 §7.3
LAMP_SOCKET_KEYS = ('id', 'position', 'shoji')
SHOJI_KEYS = ('id', 'wall', 'offset', 'elevation', 'width', 'height', 'depth', 'behind')
FOOTPRINT_SNOW_KEYS = ('center', 'size')
PLATFORM_KEYS = ('id', 'center', 'size', 'axis', 'stops', 'initialStop', 'speed', 'drivenBy')   # P2 §8.0.3
SNOW_SOURCE_KEYS = ('id', 'socket')                                                           # P2 §8.3
SNOW_BUCKET_KEYS = ('id', 'position', 'from', 'fillSeconds', 'platform', 'lever')
POOL_KEYS = ('id', 'center', 'size', 'fullLevel', 'floats')                                   # P2 §9.3
POOL_VALVE_KEYS = ('id', 'position', 'pools', 'full', 'seconds')
POOL_INLET_KEYS = ('id', 'pool', 'position', 'spout', 'open')
STANDING_DOOR_FACE_KEYS = ('socketId', 'kind', 'type', 'enabled', 'discovered', 'powered', 'passes', 'maxObjectSize')

DEFAULT_MELT_SECONDS = 4.0   # LevelLayout.DefaultMeltSeconds
MIN_MELT_SECONDS = 0.25
MAX_MELT_SECONDS = 5.0
OPENING_EXTRUSION_DEPTH = 0.5
DEFAULT_SLIDE_SPEED = 3.0    # LevelLayout.DefaultSlideSpeed
MIN_SLIDE_SPEED = 1.0
MAX_SLIDE_SPEED = 6.0
ICE_FLOOR_TOUCH = 1e-3
FACE_NAMES = {'floor': 'Floor', 'ceiling': 'Ceiling', 'north': 'North', 'south': 'South', 'east': 'East', 'west': 'West'}


class Ch6Error(Ch5Error):
    pass


def _keys(obj, where, allowed):
    seen = set()
    for key, _ in obj:
        if key not in allowed:
            raise Ch6Error(f"{where} has unknown key '{key}' (allowed: {', '.join(allowed)}).")
        if key in seen:
            raise Ch6Error(f"{where} has duplicate key '{key}'.")
        seen.add(key)


def _vec(obj, key, where):
    v = obj.get(key)
    if isinstance(v, Pairs):
        _keys(v, f"{where} '{key}'", VECTOR)


def check_keys(text_or_level):
    """LevelJsonKeys.CheckCh6Room. Pass the raw JSON text to also catch duplicate keys (json.load keeps only the last)."""
    import json
    if isinstance(text_or_level, str):
        if not any(k in text_or_level for k in CH6_KEYS):
            return
        try:
            root = json.loads(text_or_level, object_pairs_hook=Pairs)
        except ValueError:
            return
    else:
        root = _as_pairs(text_or_level)
    if not isinstance(root, Pairs):
        return
    level = root.get('levelId')
    level = level if isinstance(level, str) else '?'
    rooms = root.get('rooms')
    if not isinstance(rooms, list):
        return
    for room in rooms:
        if not isinstance(room, Pairs):
            continue
        label = f"Level '{level}': room '{room.get('roomId')}'"

        def each(array, what, allowed, inner):
            items = room.get(array)
            if not isinstance(items, list):
                return
            for i, o in enumerate(items):
                if not isinstance(o, Pairs):
                    continue
                oid = o.get('id')
                where = f"{label} {what} '{oid if isinstance(oid, str) and oid else '#' + str(i)}'"
                _keys(o, where, allowed)
                inner(o, where)

        def boxy(o, where):
            _vec(o, 'center', where)
            _vec(o, 'size', where)

        def standing(o, where):
            _vec(o, 'center', where)
            for face in ('front', 'back'):
                if isinstance(o.get(face), Pairs):
                    _keys(o.get(face), f"{where} {face}", STANDING_DOOR_FACE_KEYS)

        each('ice', 'ice', ICE_KEYS, boxy)
        each('iceFloors', 'ice floor', ICE_FLOOR_KEYS, boxy)
        each('standingDoors', 'standing door', STANDING_DOOR_KEYS, standing)

        def footprints(o, where):
            _vec(o, 'lantern', where)
            snow = o.get('snow')
            if isinstance(snow, Pairs):
                _keys(snow, where + ' snow', FOOTPRINT_SNOW_KEYS)
                _vec(snow, 'center', where + ' snow')
                _vec(snow, 'size', where + ' snow')

        each('footprints', 'footprints', FOOTPRINT_KEYS, footprints)
        each('lamps', 'lamp', LAMP_KEYS, lambda o, where: _vec(o, 'position', where))
        each('lampSockets', 'lamp socket', LAMP_SOCKET_KEYS, lambda o, where: _vec(o, 'position', where))
        each('shoji', 'shoji', SHOJI_KEYS, lambda o, where: None)
        each('platforms', 'platform', PLATFORM_KEYS, boxy)
        each('snowSources', 'snow source', SNOW_SOURCE_KEYS, lambda o, where: None)

        def bucket(o, where):
            _vec(o, 'position', where)
            _vec(o, 'lever', where)

        each('snowBuckets', 'snow bucket', SNOW_BUCKET_KEYS, bucket)

        def inlet(o, where):
            _vec(o, 'position', where)
            _vec(o, 'spout', where)

        each('pools', 'pool', POOL_KEYS, boxy)
        each('poolValves', 'pool valve', POOL_VALVE_KEYS, lambda o, where: _vec(o, 'position', where))
        each('poolInlets', 'pool inlet', POOL_INLET_KEYS, inlet)


def has_ch6_data(level):
    """LevelLayout.HasCh6Data: any room with ice / iceFloors / standingDoors, or any steam door."""
    for room in level.get('rooms') or []:
        if (room.get('ice') or room.get('iceFloors') or room.get('standingDoors') or room.get('footprints')
                or room.get('lamps') or room.get('lampSockets') or room.get('shoji')
                or room.get('platforms') or room.get('snowSources') or room.get('snowBuckets')
                or room.get('pools') or room.get('poolValves') or room.get('poolInlets')):
            return True
        if any(d.get('steam') for d in room.get('doors') or []):
            return True
    return False


def check(level, warnings):
    """LevelLayout.ValidateCh6. P0: hooks only (W1 steam + ice, W2 ice floors, W3 standing doors)."""
    check_steam_and_ice(level, warnings)
    check_ice_floors(level, warnings)
    check_standing_doors(level, warnings)
    import check_ch6_footprints   # P2 §6.3 (separate module: the later P2 mechanics add their own)
    check_ch6_footprints.check(level, warnings)
    import check_ch6_shoji   # P2 §7.3
    check_ch6_shoji.check(level, warnings)
    import check_ch6_snow   # P2 §8.0 platforms, §8.3 snow
    check_ch6_snow.check(level, warnings)
    import check_ch6_water   # P2 §9.3 pools, valves, inlets
    check_ch6_water.check(level, warnings)


def check_steam_and_ice(level, warnings):
    """§1.3 (W1): steam doors, ice ids, seal / box geometry and overlaps, meltFrom reachability, meltSeconds range."""
    lid = level.get('levelId', '?')
    ms = level.get('meltSeconds', DEFAULT_MELT_SECONDS)
    if ms is None:
        ms = DEFAULT_MELT_SECONDS
    if isinstance(ms, bool) or not isinstance(ms, (int, float)) or math.isnan(ms) or ms < MIN_MELT_SECONDS or ms > MAX_MELT_SECONDS:
        raise Ch6Error(f"Level '{lid}': meltSeconds {fnum(ms) if isinstance(ms, (int, float)) and not isinstance(ms, bool) else ms} must be in [0.25, 5].")

    rooms = level.get('rooms') or []
    steam_doors = []
    for room in rooms:
        rid = room.get('roomId')
        for door in room.get('doors') or []:
            if not door.get('steam'):
                continue
            dk = kind(door)
            door_prefix = f"Level '{lid}' room '{rid}' door '{door.get('socketId')}'"
            if dk in ('fold', 'cut'):
                raise Ch6Error(f"{door_prefix}: steam door cannot have kind '{door.get('kind')}' (must be Fixed or Reconfigurable).")
            if door.get('concealed'):
                raise Ch6Error(f"{door_prefix}: steam door cannot be concealed.")
            steam_doors.append((room, door))

    zone_of = {}
    zones = level.get('zones') or []
    if zones:
        for z in zones:
            for rid in z.get('rooms') or []:
                zone_of[rid] = z.get('id')

    connections = level.get('connections') or []
    ice_ids = set()
    sealed_doors = set()

    for room in rooms:
        rid = room.get('roomId')
        doors = room.get('doors') or []
        by_sid = {d.get('socketId'): d for d in doors}
        for i, ice in enumerate(room.get('ice') or []):
            if not ice or not ice.get('id'):
                raise Ch6Error(f"Level '{lid}' room '{rid}' ice '#{i}': is missing 'id'.")
            iid = ice['id']
            prefix = f"Level '{lid}' room '{rid}' ice '{iid}'"
            if iid in ice_ids:
                raise Ch6Error(f"{prefix}: duplicate ice id '{iid}'.")
            ice_ids.add(iid)

            seal = ice.get('seal') or ''
            sz = v3(ice.get('size'))
            has_seal = bool(seal)
            has_box = bool(sz[0] != 0.0 or sz[1] != 0.0 or sz[2] != 0.0)
            if has_seal == has_box:
                raise Ch6Error(f"{prefix}: must specify exactly one of 'seal' or non-zero 'size'.")

            if has_seal:
                sdoor = by_sid.get(seal)
                if sdoor is None:
                    raise Ch6Error(f"{prefix}: seal names '{seal}', which is not a door of room '{rid}'.")
                if sdoor.get('steam'):
                    raise Ch6Error(f"{prefix}: cannot seal steam door '{seal}'.")
                if kind(sdoor) in ('fold', 'cut'):
                    raise Ch6Error(f"{prefix}: cannot seal {sdoor.get('kind')} door '{seal}' (must be Fixed or Reconfigurable).")
                if seal in sealed_doors:
                    raise Ch6Error(f"{prefix}: door '{seal}' is already sealed by another ice.")
                sealed_doors.add(seal)
            else:
                _check_ice_box(level, room, ice, prefix)

            melt_from = ice.get('meltFrom') or []
            if not melt_from:
                raise Ch6Error(f"{prefix}: meltFrom must be non-empty.")
            for entry in melt_from:
                edoor = by_sid.get(entry) if entry else None
                if edoor is None:
                    raise Ch6Error(f"{prefix}: meltFrom names '{entry}', which is not a door of room '{rid}'.")
                if kind(edoor) in ('fold', 'cut'):
                    raise Ch6Error(f"{prefix}: meltFrom door '{entry}' cannot have kind '{edoor.get('kind')}' (must be Fixed or Reconfigurable).")
                if not _can_receive_steam(rid, edoor, steam_doors, connections, zones, zone_of):
                    raise Ch6Error(f"{prefix}: meltFrom door '{entry}' can never get steam (no steam door can be linked to it).")


def _inner_center(room, side):
    s = v3(room.get('size'))
    n = np.array(SIDES[side], float)
    return np.array([0.0, s[1] * 0.5, 0.0]) + n * (s * 0.5)


def _door_opening_extrusion(room, door):
    n = outward_normal(door)
    up = local_up(door)
    right = np.cross(up, n)
    w, h, _, _ = door_dims(door)
    c = opening_center(room, door)
    inner = _inner_center(room, door['wall'])
    c = c + n * float(np.dot(inner - c, n))
    half = (np.abs(right) * w + np.abs(up) * h + np.abs(n) * OPENING_EXTRUSION_DEPTH) * 0.5
    mid = c - n * (OPENING_EXTRUSION_DEPTH * 0.5)
    return mid - half, mid + half


def _window_opening_extrusion(room, wd):
    side = wd['wall']
    n = np.array(SIDES[side], float)
    tangent = np.array([1.0, 0.0, 0.0]) if side in ('North', 'South') else np.array([0.0, 0.0, 1.0])
    inner = _inner_center(room, side)
    w, h = g(wd, 'width', 3.0), g(wd, 'height', 1.6)
    off, el = g(wd, 'offset', 0.0), g(wd, 'elevation', 1.0)
    c = np.abs(n) * inner + tangent * off + np.array([0.0, el + h * 0.5, 0.0])
    half = (np.abs(tangent) * w + np.array([0.0, h, 0.0]) + np.abs(n) * OPENING_EXTRUSION_DEPTH) * 0.5
    mid = c - n * (OPENING_EXTRUSION_DEPTH * 0.5)
    return mid - half, mid + half


def _aperture_opening_extrusion(room, ap):
    side = ap['wall']
    n = np.array(SIDES[side], float)
    tangent = np.array([0.0, 0.0, 1.0]) if side in ('East', 'West') else np.array([1.0, 0.0, 0.0])
    vertical = np.array([0.0, 0.0, 1.0]) if abs(n[1]) > 0.5 else np.array([0.0, 1.0, 0.0])
    s = v3(room.get('size'))
    inner = _inner_center(room, side)
    c = (inner + tangent * g(ap, 'offset', 0.0)
         + vertical * (g(ap, 'offsetZ', 0.0) if abs(n[1]) > 0.5 else g(ap, 'elevation', 0.0) - s[1] * 0.5))
    sz = g(ap, 'size', 1.2)
    half = ((1.0 - np.abs(n)) * sz + np.abs(n) * OPENING_EXTRUSION_DEPTH) * 0.5
    mid = c - n * (OPENING_EXTRUSION_DEPTH * 0.5)
    return mid - half, mid + half


def _fixture_bounds(room, fx):
    ftype = str(g(fx, 'type', 'Block')).lower()
    if ftype == 'sensor':
        n = np.array(SIDES[fx['face']], float)
        c = v3(fx.get('center'))
        half = (1.0 - np.abs(n)) * 0.4
        return c - half, c + half
    if ftype == 'block':
        c, sz = v3(fx.get('center')), v3(fx.get('size'))
        return c - sz * 0.5, c + sz * 0.5
    face = fx['face']
    s = v3(room.get('size'))
    raw = v3(fx.get('center'))
    if face == 'North':
        tangent, vertical, inward = np.array([1.0, 0, 0]), np.array([0, 1.0, 0]), np.array([0, 0, -1.0])
        inner_c = np.array([raw[0], raw[1], s[2] * 0.5])
    elif face == 'South':
        tangent, vertical, inward = np.array([1.0, 0, 0]), np.array([0, 1.0, 0]), np.array([0, 0, 1.0])
        inner_c = np.array([raw[0], raw[1], -s[2] * 0.5])
    elif face == 'Ceiling':
        tangent, vertical, inward = np.array([1.0, 0, 0]), np.array([0, 0, 1.0]), np.array([0, -1.0, 0])
        inner_c = np.array([raw[0], s[1], raw[2]])
    elif face == 'Floor':
        tangent, vertical, inward = np.array([1.0, 0, 0]), np.array([0, 0, 1.0]), np.array([0, 1.0, 0])
        inner_c = np.array([raw[0], 0.0, raw[2]])
    elif face == 'East':
        tangent, vertical, inward = np.array([0, 0, 1.0]), np.array([0, 1.0, 0]), np.array([-1.0, 0, 0])
        inner_c = np.array([s[0] * 0.5, raw[1], raw[0]])
    else:
        tangent, vertical, inward = np.array([0, 0, 1.0]), np.array([0, 1.0, 0]), np.array([1.0, 0, 0])
        inner_c = np.array([-s[0] * 0.5, raw[1], raw[0]])
    inner_w, rim, depth = g(fx, 'inner', 1.6), g(fx, 'rim', 0.2), g(fx, 'depth', 0.6)
    fw = inner_w + 2.0 * rim
    c = inner_c + inward * (depth * 0.5)
    half = (np.abs(tangent) * fw + np.abs(vertical) * fw + np.abs(inward) * depth) * 0.5
    return c - half, c + half


def _check_ice_box(level, room, ice, prefix):
    rid = room.get('roomId')
    sz = v3(ice.get('size'))
    rs = v3(room.get('size'))
    if not np.isfinite(sz).all() or any(sz[k] < 0.2 - 1e-6 or sz[k] > rs[k] + 1e-6 for k in range(3)):
        raise Ch6Error(f"{prefix}: size {fvec(sz)} must have each component in [0.2, room size {fvec(rs)}].")
    c = v3(ice.get('center'))
    lo = np.array([c[0] - sz[0] * 0.5, c[1], c[2] - sz[2] * 0.5])
    hi = np.array([c[0] + sz[0] * 0.5, c[1] + sz[1], c[2] + sz[2] * 0.5])
    eps = 1e-4
    if (not np.isfinite(lo).all() or not np.isfinite(hi).all()
            or lo[0] < -rs[0] * 0.5 - eps or hi[0] > rs[0] * 0.5 + eps
            or lo[1] < -eps or hi[1] > rs[1] + eps
            or lo[2] < -rs[2] * 0.5 - eps or hi[2] > rs[2] * 0.5 + eps):
        raise Ch6Error(f"{prefix}: box {fvec(lo)}-{fvec(hi)} must be entirely inside room '{rid}'.")

    ice_box = (lo, hi)
    for door in room.get('doors') or []:
        if intersects(ice_box, _door_opening_extrusion(room, door)):
            raise Ch6Error(f"{prefix}: overlaps door '{door.get('socketId')}' opening.")
    for wd in room.get('windows') or []:
        if intersects(ice_box, _window_opening_extrusion(room, wd)):
            raise Ch6Error(f"{prefix}: overlaps window on {wd.get('wall')} wall.")
    for ap in room.get('apertures') or []:
        if intersects(ice_box, _aperture_opening_extrusion(room, ap)):
            raise Ch6Error(f"{prefix}: overlaps aperture '{ap.get('id')}'.")
    for fx in room.get('fixtures') or []:
        if intersects(ice_box, _fixture_bounds(room, fx)):
            raise Ch6Error(f"{prefix}: overlaps fixture '{fx.get('id')}'.")
    for obj in level.get('objects') or []:
        if not obj or obj.get('roomId') != rid:
            continue
        osz = float(g(obj, 'size', 1.0))
        oc = v3(obj.get('position')) + np.array([0.0, osz * 0.5, 0.0])
        oh = np.array([osz * 0.5, osz * 0.5, osz * 0.5])
        if intersects(ice_box, (oc - oh, oc + oh)):
            raise Ch6Error(f"{prefix}: overlaps object '{obj.get('id')}'.")


def _can_receive_steam(target_rid, entry_door, steam_doors, connections, zones, zone_of):
    entry_sid = entry_door.get('socketId')
    entry_reconf = kind(entry_door) == 'reconfigurable'
    entry_type = g(entry_door, 'type', 'Standard')
    target_zone = zone_of.get(target_rid) if zones else None
    for s_room, s_door in steam_doors:
        s_sid = s_door.get('socketId')
        if s_sid == entry_sid:
            continue
        if any((c.get('a') == s_sid and c.get('b') == entry_sid) or (c.get('a') == entry_sid and c.get('b') == s_sid)
               for c in connections):
            return True
        if (entry_reconf and kind(s_door) == 'reconfigurable'
                and g(s_door, 'type', 'Standard') == entry_type
                and (not zones or zone_of.get(s_room.get('roomId')) == target_zone)):
            return True
    return False


def _face_project(side, center, size):
    c = np.asarray(center, float)
    ext = np.abs(np.asarray(size, float)) * (1.0 - np.abs(np.array(SIDES[side], float)))
    lo = c - ext * 0.5
    hi = c + ext * 0.5
    if side in ('Floor', 'Ceiling'):
        return float(lo[0]), float(lo[2]), float(hi[0]), float(hi[2])
    if side in ('North', 'South'):
        return float(lo[0]), float(lo[1]), float(hi[0]), float(hi[1])
    return float(lo[2]), float(lo[1]), float(hi[2]), float(hi[1])


def _rect_overlaps(a, b):
    return a[2] > b[0] and a[0] < b[2] and a[3] > b[1] and a[1] < b[3]


def check_ice_floors(level, warnings):
    """§2.3 (W2): ids, face, rectangle inside face, no overlap with doors or other ice floors, non-Floor only in rotatable rooms, slideSpeed in [1, 6]."""
    lid = level.get('levelId', '?')
    ss = level.get('slideSpeed', DEFAULT_SLIDE_SPEED)
    if ss is None:
        ss = DEFAULT_SLIDE_SPEED
    if isinstance(ss, bool) or not isinstance(ss, (int, float)) or math.isnan(ss) or ss < MIN_SLIDE_SPEED or ss > MAX_SLIDE_SPEED:
        raise Ch6Error(f"Level '{lid}': slideSpeed {fnum(ss) if isinstance(ss, (int, float)) and not isinstance(ss, bool) else ss} must be in [1, 6].")

    ids = set()
    for room in level.get('rooms') or []:
        if not room:
            continue
        rid = room.get('roomId')
        rs = v3(room.get('size'))
        rotatable = is_rotatable(room)
        placed = []
        for i, floor in enumerate(room.get('iceFloors') or []):
            if not floor or not floor.get('id'):
                raise Ch6Error(f"Level '{lid}' room '{rid}' ice floor '#{i}': is missing 'id'.")
            fid = floor['id']
            prefix = f"Level '{lid}' room '{rid}' ice floor '{fid}'"
            if fid in ids:
                raise Ch6Error(f"{prefix}: duplicate ice floor id '{fid}'.")
            ids.add(fid)

            raw_face = floor.get('face')
            if not raw_face:
                side = 'Floor'
            else:
                side = FACE_NAMES.get(str(raw_face).lower())
                if side is None:
                    raise Ch6Error(f"{prefix}: Ice floor '{fid}' has unknown face '{raw_face}' (Floor | Ceiling | North | South | East | West).")
            if side != 'Floor' and not rotatable:
                raise Ch6Error(f"{prefix}: face '{side}' is never underfoot in a room that cannot rotate (only Floor ice outside rotatable rooms).")
            if side == 'Ceiling' and not room.get('ceiling'):
                raise Ch6Error(f"{prefix}: is on the ceiling, but the room has none.")

            rect = _face_project(side, v3(floor.get('center')), v3(floor.get('size')))
            if not all(math.isfinite(v) for v in rect) or rect[2] - rect[0] <= 0.0 or rect[3] - rect[1] <= 0.0:
                raise Ch6Error(f"{prefix}: size must be positive in the plane of the {side} face.")
            shrunk = (rect[0] + ICE_FLOOR_TOUCH, rect[1] + ICE_FLOOR_TOUCH, rect[2] - ICE_FLOOR_TOUCH, rect[3] - ICE_FLOOR_TOUCH)
            face_bounds = _face_project(side, (0.0, float(rs[1]) * 0.5, 0.0), rs)
            if not (shrunk[0] >= face_bounds[0] and shrunk[2] <= face_bounds[2]
                    and shrunk[1] >= face_bounds[1] and shrunk[3] <= face_bounds[3]):
                raise Ch6Error(f"{prefix}: rectangle must lie inside the {side} face of the room.")
            for door in room.get('doors') or []:
                if door and door.get('wall') == side and _rect_overlaps(shrunk, _face_project(side, *door_cut(room, door))):
                    raise Ch6Error(f"{prefix}: overlaps the opening of door '{door.get('socketId')}' (it may only touch its sill).")
            for other_side, other_rect, other_id in placed:
                if other_side == side and _rect_overlaps(shrunk, other_rect):
                    raise Ch6Error(f"{prefix}: overlaps ice floor '{other_id}' on the {side} face.")
            placed.append((side, rect, fid))


def check_standing_doors(level, warnings):
    """§3.3 (W3): validate rooms[].standingDoors[], plus level rules (no self-link, no sun in P1)."""
    lid = level.get('levelId', '?')
    rooms = level.get('rooms') or []
    used_sids = {
        d.get('socketId')
        for r in rooms
        for d in (r.get('doors') or [])
        if isinstance(d, dict) and d.get('socketId')
    }
    seen_sd_ids = set()
    sd_pairs = {}  # frozenset({front_sid, back_sid}) -> (rid, sd_label)
    facings = {
        'north': (0.0, 0.0, 1.0),
        'south': (0.0, 0.0, -1.0),
        'east': (1.0, 0.0, 0.0),
        'west': (-1.0, 0.0, 0.0),
    }

    def v3(val, default=(0.0, 0.0, 0.0)):
        if val is None:
            return list(default)
        if isinstance(val, dict):
            return [float(val.get('x', 0.0)), float(val.get('y', 0.0)), float(val.get('z', 0.0))]
        return [float(val[0]), float(val[1]), float(val[2])]

    def overlaps(alo, ahi, blo, bhi, eps=1e-4):
        return all(alo[k] < bhi[k] - eps and ahi[k] > blo[k] + eps for k in range(3))

    for room in rooms:
        rid = room.get('roomId', '?')
        sds = room.get('standingDoors') or []
        if not sds:
            continue
        room_sd_boxes = []
        rsize = v3(room.get('size'))
        rot = room.get('rotation') or {}
        rotatable = bool(rot.get('allowedAxes'))
        scalable = isinstance(room.get('scale'), dict)
        grav_raw = room.get('gravity')
        grav = [0.0, -1.0, 0.0] if grav_raw is None else v3(grav_raw)
        bad_gravity = abs(grav[0]) > 1e-6 or abs(grav[1] + 1.0) > 1e-6 or abs(grav[2]) > 1e-6

        for idx, sd in enumerate(sds):
            raw_id = sd.get('id') if isinstance(sd, dict) else None
            sd_label = raw_id if isinstance(raw_id, str) and raw_id else f'#{idx}'
            where = f"Level '{lid}': room '{rid}' standing door '{sd_label}'"

            # 1. id required (non-empty string), unique across all standing doors in the level.
            if not isinstance(raw_id, str) or not raw_id.strip():
                raise Ch6Error(f"{where}: missing 'id'.")
            if raw_id in seen_sd_ids:
                raise Ch6Error(f"{where}: duplicate standing door id '{raw_id}'.")
            seen_sd_ids.add(raw_id)

            # 2. room: not rotatable, not scalable, gravity -Y.
            if rotatable:
                raise Ch6Error(f"{where}: standing door cannot be in a rotatable room.")
            if scalable:
                raise Ch6Error(f"{where}: standing door cannot be in a scalable room.")
            if bad_gravity:
                raise Ch6Error(f"{where}: standing door requires gravity -Y (got {grav}).")

            # 3. facing must be North/South/East/West (case-insensitive).
            facing_raw = sd.get('facing')
            if not isinstance(facing_raw, str) or facing_raw.strip().lower() not in facings:
                raise Ch6Error(f"{where}: invalid facing '{facing_raw}' (expected North | South | East | West).")
            fx, _, fz = facings[facing_raw.strip().lower()]
            tx, tz = abs(fz), abs(fx)

            # 4. center.y must be 0 ("on the floor"), or the top of a Block fixture under the whole frame
            #    (ch1 playtest v1 I1: 1-09's exit stands on the 3F ledge; mirrors LevelLayoutCh6.StandsOnBlock).
            c = v3(sd.get('center'))
            if abs(c[1]) > 1e-6:
                fw_x = 1.25 * tx + 0.1 * abs(fx)
                fw_z = 1.25 * tz + 0.1 * abs(fz)
                on_block = False
                for f in room.get('fixtures') or []:
                    if not isinstance(f, dict) or str(f.get('type', 'Block')).lower() != 'block':
                        continue
                    if f.get('center') is None or f.get('size') is None:
                        continue
                    fc, fs = v3(f['center']), v3(f['size'])
                    if (abs(fc[1] + abs(fs[1]) / 2 - c[1]) <= 1e-3
                            and c[0] - fw_x >= fc[0] - abs(fs[0]) / 2 - 1e-4 and c[0] + fw_x <= fc[0] + abs(fs[0]) / 2 + 1e-4
                            and c[2] - fw_z >= fc[2] - abs(fs[2]) / 2 - 1e-4 and c[2] + fw_z <= fc[2] + abs(fs[2]) / 2 + 1e-4):
                        on_block = True
                        break
                if not on_block:
                    raise Ch6Error(f"{where}: center.y must be 0 (on the floor) or the top of a Block fixture under the frame, got {c[1]}.")

            # 5. frame (2.5 x 0.2) + clearance (2.5 x 1.5 each side) x 2.35 high inside room and non-overlapping.
            hx = 1.25 * tx + 1.6 * abs(fx)
            hz = 1.25 * tz + 1.6 * abs(fz)
            lo = [c[0] - hx, c[1], c[2] - hz]
            hi = [c[0] + hx, c[1] + 2.35, c[2] + hz]
            eps = 1e-4
            if (lo[0] < -rsize[0] / 2 - eps or hi[0] > rsize[0] / 2 + eps
                    or lo[2] < -rsize[2] / 2 - eps or hi[2] > rsize[2] / 2 + eps
                    or hi[1] > rsize[1] + eps):
                raise Ch6Error(f"{where}: frame and clearance boxes ({lo}..{hi}) must lie inside room '{rid}' interior.")

            for f in room.get('fixtures') or []:
                if not isinstance(f, dict):
                    continue
                if f.get('center') is not None and f.get('size') is not None:
                    fc, fs = v3(f['center']), v3(f['size'])
                    flo = [fc[k] - abs(fs[k]) / 2 for k in range(3)]
                    fhi = [fc[k] + abs(fs[k]) / 2 for k in range(3)]
                    if overlaps(lo, hi, flo, fhi):
                        raise Ch6Error(f"{where}: overlaps fixture '{f.get('id')}'.")
                elif str(f.get('type', 'Block')).lower() == 'tray' and f.get('face') in ('North', 'South', 'East', 'West', 'Ceiling', 'Floor'):
                    import physical_model as pm
                    r_copy = dict(room)
                    if 'position' not in r_copy:
                        r_copy['position'] = [0.0, 0.0, 0.0]
                    for _, _, flo, fhi, _ in pm.Room(r_copy).fixture_boxes():
                        if overlaps(lo, hi, flo, fhi):
                            raise Ch6Error(f"{where}: overlaps fixture '{f.get('id')}'.")

            for other_id, olo, ohi in room_sd_boxes:
                if overlaps(lo, hi, olo, ohi):
                    raise Ch6Error(f"{where}: overlaps standing door '{other_id}'.")
            room_sd_boxes.append((sd_label, lo, hi))

            for obj in level.get('objects') or []:
                if obj.get('roomId') != rid:
                    continue
                pos_raw = obj.get('position') if obj.get('position') is not None else obj.get('center')
                if pos_raw is None:
                    continue
                op = v3(pos_raw)
                osz = float(obj.get('size', 1.0))
                olo = [op[0] - osz / 2, op[1], op[2] - osz / 2]
                ohi = [op[0] + osz / 2, op[1] + osz, op[2] + osz / 2]
                if overlaps(lo, hi, olo, ohi):
                    raise Ch6Error(f"{where}: overlaps object '{obj.get('id')}'.")

            # 6. front.socketId / back.socketId required, different, and unique among all socket ids of the level.
            for face_name in ('front', 'back'):
                face = sd.get(face_name)
                if not isinstance(face, dict) or not isinstance(face.get('socketId'), str) or not face['socketId'].strip():
                    raise Ch6Error(f"{where}: {face_name}.socketId is required.")
            fsid = sd['front']['socketId']
            bsid = sd['back']['socketId']
            if fsid == bsid:
                raise Ch6Error(f"{where}: front and back socketId must be different ('{fsid}').")
            for sid in (fsid, bsid):
                if sid in used_sids:
                    raise Ch6Error(f"{where}: duplicate socketId '{sid}'.")
            used_sids.update((fsid, bsid))
            sd_pairs[frozenset((fsid, bsid))] = (rid, sd_label)

            # 7. each face kind in Fixed / Reconfigurable (case-insensitive, default Fixed); Fold / Cut rejected.
            for face_name in ('front', 'back'):
                face = sd[face_name]
                fkind = face.get('kind')
                if fkind is None:
                    fkind = 'Fixed'
                if not isinstance(fkind, str) or fkind.strip().lower() not in ('fixed', 'reconfigurable'):
                    raise Ch6Error(
                        f"{where}: {face_name} face '{face['socketId']}' has invalid kind '{fkind}' "
                        f"(expected Fixed | Reconfigurable)."
                    )

            # 8. faces setting passes != Both or maxObjectSize != 0 need objectTraversal: true.
            if not level.get('objectTraversal'):
                for face_name in ('front', 'back'):
                    face = sd[face_name]
                    passes = face.get('passes', 'Both')
                    if passes is None:
                        passes = 'Both'
                    max_sz = face.get('maxObjectSize', 0)
                    if max_sz is None:
                        max_sz = 0
                    if str(passes).strip().lower() not in ('', 'both') or max_sz != 0:
                        raise Ch6Error(
                            f"{where}: Door '{face['socketId']}' ({face_name}) sets passes / maxObjectSize "
                            f"without objectTraversal."
                        )

    if not sd_pairs:
        return

    # 9. an initial connections entry linking the front and back face of the same standing door is rejected.
    for c in level.get('connections') or []:
        a, b = c.get('a'), c.get('b')
        key = frozenset((a, b))
        if key in sd_pairs:
            rid, sd_label = sd_pairs[key]
            raise Ch6Error(
                f"Level '{lid}': room '{rid}' standing door '{sd_label}': "
                f"front and back of the same standing door cannot be connected ('{a}' <-> '{b}')."
            )

    # 10. a level with any standing door must not use the sun (P1).
    if 'sun' in level:
        raise Ch6Error(f"Level '{lid}': a level with standing doors must not use the sun (P1).")
    if any(r.get('apertures') for r in rooms):
        raise Ch6Error(f"Level '{lid}': a level with standing doors must not use apertures / the sun (P1).")
    if any(str(f.get('type', '')).lower() == 'sensor' for r in rooms for f in (r.get('fixtures') or [])):
        raise Ch6Error(f"Level '{lid}': a level with standing doors must not use Sensor fixtures / the sun (P1).")
