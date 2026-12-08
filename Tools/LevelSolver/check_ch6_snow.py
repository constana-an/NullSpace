"""Chapter 6 P2 §8.0 platforms and §8.3 snow counterweights validation (Ch6_P2_Mechanics_Contract.md), called from
check_ch6.check.

Mirrors Rooms/LevelLayoutCh6Platforms.cs ValidatePlatforms and Rooms/LevelLayoutCh6Snow.cs ValidateSnow with the same
messages (unknown / duplicate keys are check_ch6.check_keys).
"""

import numpy as np

from check_ch5 import fnum, g, v3, is_rotatable, is_scalable, gravity_axis, door_trigger_zone, kind

DEFAULT_PLATFORM_SPEED = 1.0   # LevelLayout.DefaultPlatformSpeed
MIN_PLATFORM_SPEED = 0.25
MAX_PLATFORM_SPEED = 4.0
MIN_PLATFORM_STOP_GAP = 0.05
MIN_PLATFORM_SIZE = 0.1
DEFAULT_BUCKET_FILL_SECONDS = 3.0
MIN_BUCKET_FILL_SECONDS = 0.5
MAX_BUCKET_FILL_SECONDS = 30.0
BUCKET_SIDE = 0.8
BUCKET_HEIGHT = 0.7
BUCKET_DROP = 0.8
BUCKET_MIN_CLEARANCE = 2.0
SNOW_LEVER_SIZE = 0.24
SNOW_LEVER_MIN_HEIGHT = 2.2
SNOW_LEVER_RIDER_HEADROOM = 2.0
SNOW_LEVER_RIDER_MARGIN = 0.4
AXES = {'X': (1.0, 0.0, 0.0), 'Y': (0.0, 1.0, 0.0), 'Z': (0.0, 0.0, 1.0)}

from check_ch6 import Ch6Error, _fixture_bounds  # noqa: E402  (check_ch6 imports this module lazily)


class SnowError(Ch6Error):
    pass


def has_platforms_or_snow(level):
    return any(r.get('platforms') or r.get('snowSources') or r.get('snowBuckets') for r in level.get('rooms') or [])


def strictly_overlap(a, b, eps=1e-3):
    """LevelLayout.StrictlyOverlap: more than 1 mm of depth on every axis."""
    (alo, ahi), (blo, bhi) = a, b
    return all(alo[k] < bhi[k] - eps and blo[k] < ahi[k] - eps for k in range(3))


def axis_vector(p):
    return np.array(AXES.get(str(g(p, 'axis', 'Y')).upper(), AXES['Y']), float)


def bounds_at_offset(p, offset):
    c, s = v3(p.get('center')), v3(p.get('size'))
    mid = c + np.array([0.0, s[1] / 2, 0.0]) + axis_vector(p) * offset
    return mid - s / 2, mid + s / 2


def swept(p):
    stops = p.get('stops') or [0.0]
    a, b = bounds_at_offset(p, stops[0]), bounds_at_offset(p, stops[-1])
    return np.minimum(a[0], b[0]), np.maximum(a[1], b[1])


def power_source_ids(level):
    ids = set()
    for room in level.get('rooms') or []:
        for fx in room.get('fixtures') or []:
            if isinstance(fx.get('plate'), dict) and fx['plate'].get('id'):
                ids.add(fx['plate']['id'])
            if str(fx.get('type', '')).lower() == 'sensor' and fx.get('id'):
                ids.add(fx['id'])
        for slot in room.get('itemSlots') or []:  # Ch7 carry §2.6: an occupied item slot drives a platform too
            if isinstance(slot, dict) and slot.get('id'):
                ids.add(slot['id'])
    return ids


def check(level, warnings):
    check_platforms(level)
    check_snow(level)


# ---------------------------------------------------------------- §8.0 platforms

def check_platforms(level):
    lid = level.get('levelId', '?')
    ids, driven, sources = set(), {}, None
    for room in level.get('rooms') or []:
        rid = room.get('roomId')
        plats = room.get('platforms') or []
        for i, p in enumerate(plats):
            if not isinstance(p, dict) or not p.get('id'):
                raise SnowError(f"Level '{lid}' room '{rid}' platform '#{i}': is missing 'id'.")
            prefix = f"Level '{lid}' room '{rid}' platform '{p['id']}'"
            if p['id'] in ids:
                raise SnowError(f"{prefix}: duplicate platform id '{p['id']}'.")
            ids.add(p['id'])
            if is_scalable(room):
                raise SnowError(f"{prefix}: platforms need a room that cannot scale.")
            _check_platform_shape(room, p, prefix)
            by = p.get('drivenBy')
            if by:
                if sources is None:
                    sources = power_source_ids(level)
                if by not in sources:
                    raise SnowError(f"{prefix}: drivenBy '{by}' is not a plate, light sensor or item slot of this level.")
                if len(p['stops']) != 2:
                    raise SnowError(f"{prefix}: a platform driven by '{by}' needs exactly 2 stops (off, on).")
                if g(p, 'initialStop', 0) != 0:
                    raise SnowError(f"{prefix}: a platform driven by '{by}' starts at stop 0.")
                if by in driven:
                    raise SnowError(f"{prefix}: '{by}' already drives platform '{driven[by]}'.")
                driven[by] = p['id']
        for i in range(len(plats)):
            for j in range(i + 1, len(plats)):
                if strictly_overlap(swept(plats[i]), swept(plats[j])):
                    raise SnowError(f"Level '{lid}' room '{rid}' platform '{plats[j]['id']}': its path overlaps the path of "
                                    f"platform '{plats[i]['id']}'.")
    for o in level.get('objects') or []:
        room = next((r for r in level.get('rooms') or [] if r.get('roomId') == o.get('roomId')), None)
        if room is None:
            continue
        size = float(g(o, 'size', 1.0))
        pos = v3(o.get('position'))
        box = (pos - np.array([size / 2, 0, size / 2]), pos + np.array([size / 2, size, size / 2]))
        for p in room.get('platforms') or []:
            if strictly_overlap(box, bounds_at_offset(p, p['stops'][int(g(p, 'initialStop', 0))])):
                raise SnowError(f"Level '{lid}' room '{room.get('roomId')}' platform '{p['id']}': overlaps box '{o.get('id')}' "
                                f"at its initial stop.")


def _check_platform_shape(room, p, prefix):
    s = v3(p.get('size'))
    if not all(np.isfinite(s)) or min(s) < MIN_PLATFORM_SIZE:
        raise SnowError(f"{prefix}: size must be at least {fnum(MIN_PLATFORM_SIZE)} m on every axis.")
    if str(g(p, 'axis', 'Y')).upper() not in AXES:
        raise SnowError(f"{prefix}: axis '{p.get('axis')}' must be X, Y or Z.")
    stops = p.get('stops')
    if not isinstance(stops, list) or len(stops) < 2:
        raise SnowError(f"{prefix}: needs at least 2 stops.")
    for i in range(1, len(stops)):
        if stops[i] - stops[i - 1] < MIN_PLATFORM_STOP_GAP - 1e-6:
            raise SnowError(f"{prefix}: stops must increase by at least {fnum(MIN_PLATFORM_STOP_GAP)} m (stop {i}).")
    init = g(p, 'initialStop', 0)
    if init < 0 or init >= len(stops):
        raise SnowError(f"{prefix}: initialStop {init} is not one of its {len(stops)} stops.")
    speed = g(p, 'speed', DEFAULT_PLATFORM_SPEED)
    if not MIN_PLATFORM_SPEED <= speed <= MAX_PLATFORM_SPEED:
        raise SnowError(f"{prefix}: speed {fnum(speed)} must be in [{fnum(MIN_PLATFORM_SPEED)}, {fnum(MAX_PLATFORM_SPEED)}] m/s.")
    lo, hi = swept(p)
    half = v3(room.get('size')) / 2
    eps = 1e-3
    if (lo[0] < -half[0] - eps or hi[0] > half[0] + eps or lo[2] < -half[2] - eps or hi[2] > half[2] + eps
            or lo[1] < -eps or hi[1] > 2 * half[1] + eps):
        raise SnowError(f"{prefix}: its path (every stop) must lie inside room '{room.get('roomId')}'.")
    for fx in room.get('fixtures') or []:
        if strictly_overlap(_fixture_bounds(room, fx), (lo, hi)):
            raise SnowError(f"{prefix}: its path overlaps fixture '{fx.get('id')}'.")
    for door in room.get('doors') or []:
        if strictly_overlap(door_trigger_zone(room, door), (lo, hi)):
            raise SnowError(f"{prefix}: its path overlaps door '{door.get('socketId')}' or its trigger zone.")


# ---------------------------------------------------------------- §8.3 snow

def _side(door):
    return str(door.get('wall', ''))


def snow_can_flow(source, exit_):
    """LevelLayout.SnowCanFlow: wall -> wall, or floor hatch -> ceiling hatch."""
    s, e = _side(source), _side(exit_)
    s_wall, e_wall = s not in ('Ceiling', 'Floor'), e not in ('Ceiling', 'Floor')
    return (s_wall and e_wall) or (s == 'Floor' and e == 'Ceiling')


def _initially_linked(level, a, b):
    return any({c.get('a'), c.get('b')} == {a, b} for c in level.get('connections') or [])


def _zone_of(level, rid):
    for z in level.get('zones') or []:
        if rid in (z.get('rooms') or []):
            return z.get('id')
    return None


def check_snow(level):
    lid = level.get('levelId', '?')
    rooms = level.get('rooms') or []
    ids, used, sources = set(), set(), []
    for room in rooms:
        rid = room.get('roomId')
        for i, s in enumerate(room.get('snowSources') or []):
            if not isinstance(s, dict) or not s.get('id'):
                raise SnowError(f"Level '{lid}' room '{rid}' snow source '#{i}': is missing 'id'.")
            prefix = f"Level '{lid}' room '{rid}' snow source '{s['id']}'"
            if s['id'] in ids:
                raise SnowError(f"{prefix}: duplicate snow id '{s['id']}'.")
            ids.add(s['id'])
            if is_rotatable(room) or is_scalable(room):
                raise SnowError(f"{prefix}: snow sources need a room that cannot rotate or scale.")
            if tuple(gravity_axis(room)) != (0.0, -1.0, 0.0):
                raise SnowError(f"{prefix}: snow sources need gravity -Y.")
            sock = s.get('socket')
            door = next((d for d in room.get('doors') or [] if d.get('socketId') == sock), None) if sock else None
            if door is None:
                raise SnowError(f"{prefix}: socket '{sock}' is not a door of room '{rid}'.")
            if kind(door) in ('cut', 'fold'):
                raise SnowError(f"{prefix}: socket '{sock}' cannot have kind '{door.get('kind')}' (must be Fixed or Reconfigurable).")
            if door.get('steam'):
                raise SnowError(f"{prefix}: socket '{sock}' is already a steam door.")
            if door.get('concealed'):
                raise SnowError(f"{prefix}: socket '{sock}' cannot be concealed.")
            if _side(door) == 'Ceiling':
                raise SnowError(f"{prefix}: socket '{sock}' is a ceiling hatch; snow only falls down (use a wall door or a floor hatch).")
            if sock in used:
                raise SnowError(f"{prefix}: socket '{sock}' already has a snow source.")
            used.add(sock)
            sources.append((room, door))

    hung = {}
    for room in rooms:
        rid = room.get('roomId')
        for i, b in enumerate(room.get('snowBuckets') or []):
            if not isinstance(b, dict) or not b.get('id'):
                raise SnowError(f"Level '{lid}' room '{rid}' snow bucket '#{i}': is missing 'id'.")
            prefix = f"Level '{lid}' room '{rid}' snow bucket '{b['id']}'"
            if b['id'] in ids:
                raise SnowError(f"{prefix}: duplicate snow id '{b['id']}'.")
            ids.add(b['id'])
            if is_rotatable(room) or is_scalable(room):
                raise SnowError(f"{prefix}: snow buckets need a room that cannot rotate or scale.")
            if tuple(gravity_axis(room)) != (0.0, -1.0, 0.0):
                raise SnowError(f"{prefix}: snow buckets need gravity -Y.")
            _check_bucket_box(room, b, prefix)
            _check_bucket_from(level, room, b, prefix, sources)
            fs = g(b, 'fillSeconds', DEFAULT_BUCKET_FILL_SECONDS)
            if not MIN_BUCKET_FILL_SECONDS <= fs <= MAX_BUCKET_FILL_SECONDS:
                raise SnowError(f"{prefix}: fillSeconds {fnum(fs)} must be in [{fnum(MIN_BUCKET_FILL_SECONDS)}, "
                                f"{fnum(MAX_BUCKET_FILL_SECONDS)}].")
            plat = _check_bucket_platform(room, b, prefix, hung)
            _check_bucket_lever(room, b, prefix)
            del plat


def _check_bucket_box(room, b, prefix):
    p, rs = v3(b.get('position')), v3(room.get('size'))
    half = BUCKET_SIDE / 2
    if abs(p[0]) > rs[0] / 2 - half or abs(p[2]) > rs[2] / 2 - half or p[1] + BUCKET_HEIGHT > rs[1] + 1e-3:
        raise SnowError(f"{prefix}: the bucket must hang inside room '{room.get('roomId')}'.")
    if p[1] - BUCKET_DROP < BUCKET_MIN_CLEARANCE - 1e-3:
        raise SnowError(f"{prefix}: a full bucket must hang at least {fnum(BUCKET_MIN_CLEARANCE)} m above the floor.")


def _check_bucket_from(level, room, b, prefix, sources):
    rid = room.get('roomId')
    froms = b.get('from') or []
    if not froms:
        raise SnowError(f"{prefix}: from must be non-empty.")
    for entry in froms:
        door = next((d for d in room.get('doors') or [] if d.get('socketId') == entry), None) if entry else None
        if door is None:
            raise SnowError(f"{prefix}: from names '{entry}', which is not a door of room '{rid}'.")
        if kind(door) in ('cut', 'fold'):
            raise SnowError(f"{prefix}: from door '{entry}' cannot have kind '{door.get('kind')}' (must be Fixed or Reconfigurable).")
        ok = False
        for s_room, s_door in sources:
            if s_door.get('socketId') == entry or not snow_can_flow(s_door, door):
                continue
            if _initially_linked(level, s_door.get('socketId'), entry) or (
                    kind(s_door) == 'reconfigurable' and kind(door) == 'reconfigurable'
                    and g(s_door, 'type', 'Standard') == g(door, 'type', 'Standard')
                    and (not level.get('zones') or _zone_of(level, s_room.get('roomId')) == _zone_of(level, rid))):
                ok = True
                break
        if not ok:
            raise SnowError(f"{prefix}: from door '{entry}' can never get snow (no snow source can be linked to it so that "
                            f"the snow falls: wall → wall, floor hatch → ceiling hatch).")


def _check_bucket_platform(room, b, prefix, hung):
    rid = room.get('roomId')
    pid = b.get('platform')
    if not pid:
        raise SnowError(f"{prefix}: is missing 'platform'.")
    p = next((x for x in room.get('platforms') or [] if x.get('id') == pid), None)
    if p is None:
        raise SnowError(f"{prefix}: platform '{pid}' is not a platform of room '{rid}' (the rope needs both in one room).")
    if p.get('drivenBy'):
        raise SnowError(f"{prefix}: platform '{pid}' is already driven by '{p['drivenBy']}'.")
    if len(p.get('stops') or []) != 2 or g(p, 'initialStop', 0) != 0:
        raise SnowError(f"{prefix}: platform '{pid}' needs exactly 2 stops and to start at stop 0 (empty bucket = stop 0).")
    if pid in hung:
        raise SnowError(f"{prefix}: platform '{pid}' already hangs on bucket '{hung[pid]}'.")
    hung[pid] = b['id']
    return p


def _check_bucket_lever(room, b, prefix):
    l, rs = v3(b.get('lever')), v3(room.get('size'))
    half = SNOW_LEVER_SIZE / 2
    if abs(l[0]) > rs[0] / 2 - half - 0.2 or abs(l[2]) > rs[2] / 2 - half - 0.2 or l[1] + half > rs[1] - 0.1:
        raise SnowError(f"{prefix}: the pull handle must hang inside room '{room.get('roomId')}', at least 0.2 m from the walls.")
    if l[1] - half < SNOW_LEVER_MIN_HEIGHT - 1e-3:
        raise SnowError(f"{prefix}: the pull handle must hang at least {fnum(SNOW_LEVER_MIN_HEIGHT)} m above the floor, so it is "
                        f"never a foothold.")
    handle = (l - half, l + half)
    for fx in room.get('fixtures') or []:
        if strictly_overlap(_fixture_bounds(room, fx), handle):
            raise SnowError(f"{prefix}: the pull handle overlaps fixture '{fx.get('id')}'.")
    for p in room.get('platforms') or []:
        lo, hi = swept(p)
        lo = lo - np.array([SNOW_LEVER_RIDER_MARGIN, 0, SNOW_LEVER_RIDER_MARGIN])
        hi = hi + np.array([SNOW_LEVER_RIDER_MARGIN, SNOW_LEVER_RIDER_HEADROOM, SNOW_LEVER_RIDER_MARGIN])
        if strictly_overlap((lo, hi), handle):
            raise SnowError(f"{prefix}: the pull handle hangs over the path of platform '{p['id']}' (keep "
                            f"{fnum(SNOW_LEVER_RIDER_MARGIN)} m beside it, or {fnum(SNOW_LEVER_RIDER_HEADROOM)} m above its top stop).")
