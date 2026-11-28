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

CH6_KEYS = ('"ice"', '"iceFloors"', '"standingDoors"')
ICE_KEYS = ('id', 'seal', 'center', 'size', 'meltFrom')
ICE_FLOOR_KEYS = ('id', 'face', 'center', 'size')
STANDING_DOOR_KEYS = ('id', 'center', 'facing', 'front', 'back')
STANDING_DOOR_FACE_KEYS = ('socketId', 'kind', 'type', 'enabled', 'discovered', 'powered', 'passes', 'maxObjectSize')

DEFAULT_MELT_SECONDS = 1.5   # LevelLayout.DefaultMeltSeconds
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


def has_ch6_data(level):
    """LevelLayout.HasCh6Data: any room with ice / iceFloors / standingDoors, or any steam door."""
    for room in level.get('rooms') or []:
        if room.get('ice') or room.get('iceFloors') or room.get('standingDoors'):
            return True
        if any(d.get('steam') for d in room.get('doors') or []):
            return True
    return False


def check(level, warnings):
    """LevelLayout.ValidateCh6. P0: hooks only (W1 steam + ice, W2 ice floors, W3 standing doors)."""
    check_steam_and_ice(level, warnings)
    check_ice_floors(level, warnings)
    check_standing_doors(level, warnings)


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
    """§3.3 (W3). P0: accepts everything."""
