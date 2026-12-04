"""Chapter 6 P2 footprints validation (Ch6_P2_Mechanics_Contract.md §6.3), called from check_ch6.check.

Mirrors Rooms/LevelLayoutCh6Footprints.cs ValidateFootprints with the same messages (unknown / duplicate keys are
check_ch6.check_keys, which covers `footprints` and its `snow` object).
"""

import math

import numpy as np

from check_ch5 import fnum, fvec, f02, g, v3, is_rotatable, is_scalable, gravity_axis, door_trigger_zone

DEFAULT_FOOTPRINT_SPEED = 3.0   # LevelLayout.DefaultFootprintSpeed
MIN_FOOTPRINT_SPEED = 1.5
MAX_FOOTPRINT_SPEED = 6.0
START_RADIUS = 1.5              # LevelLayout.FootprintStartRadius
LANTERN_BASE = 0.6              # LevelLayout.LanternBase
LANTERN_WALL_CLEARANCE = 0.3    # LevelLayout.LanternWallClearance
EPS = 1e-3


from check_ch6 import Ch6Error, _fixture_bounds  # noqa: E402  (check_ch6 imports this module lazily)


class FootprintsError(Ch6Error):
    pass


def has_footprints(level):
    return any(room.get('footprints') for room in level.get('rooms') or [])


def _has_snow(f):
    snow = f.get('snow') or {}
    s = v3(snow.get('size'))
    return s[0] != 0 or s[2] != 0


def snow_rect(room, f):
    """(xmin, zmin, xmax, zmax), the whole floor without `snow`."""
    rs = v3(room.get('size'))
    if not _has_snow(f):
        return (-rs[0] / 2, -rs[2] / 2, rs[0] / 2, rs[2] / 2)
    c, s = v3(f['snow'].get('center')), v3(f['snow'].get('size'))
    return (c[0] - s[0] / 2, c[2] - s[2] / 2, c[0] + s[0] / 2, c[2] + s[2] / 2)


def plate_rect(tray):
    c, inner = v3(tray.get('center')), g(tray, 'inner', 1.6)
    return (c[0] - inner / 2, c[2] - inner / 2, c[0] + inner / 2, c[2] + inner / 2)


def _inside(inner, outer):
    return (inner[0] >= outer[0] - EPS and inner[2] <= outer[2] + EPS
            and inner[1] >= outer[1] - EPS and inner[3] <= outer[3] + EPS)


def _contains(rect, x, z):
    """Unity Rect.Contains: min inclusive, max exclusive."""
    return rect[0] <= x < rect[2] and rect[1] <= z < rect[3]


def _bounds_intersect(a, b):
    """Unity Bounds.Intersects (touching counts)."""
    (alo, ahi), (blo, bhi) = a, b
    return all(alo[k] <= bhi[k] and blo[k] <= ahi[k] for k in range(3))


def find_plate_tray(room, plate_id):
    for fx in room.get('fixtures') or []:
        plate = fx.get('plate') or {}
        if str(g(fx, 'type', '')).lower() == 'tray' and plate.get('id') and plate.get('id') == plate_id:
            return fx
    return None


def check(level, warnings):
    lid = level.get('levelId', '?')
    speed = level.get('footprintSpeed', DEFAULT_FOOTPRINT_SPEED)
    if speed is None:
        speed = DEFAULT_FOOTPRINT_SPEED
    if (isinstance(speed, bool) or not isinstance(speed, (int, float)) or math.isnan(speed)
            or speed < MIN_FOOTPRINT_SPEED or speed > MAX_FOOTPRINT_SPEED):
        raise FootprintsError(f"Level '{lid}': footprintSpeed {fnum(speed) if isinstance(speed, (int, float)) and not isinstance(speed, bool) else speed} must be in [1.5, 6].")
    ids, end_plates = set(), {}
    for room in level.get('rooms') or []:
        trails = room.get('footprints') or []
        rid = room.get('roomId')
        for i, f in enumerate(trails):
            fid = f.get('id') if isinstance(f, dict) else None
            if not fid:
                raise FootprintsError(f"Level '{lid}' room '{rid}' footprints '#{i}': is missing 'id'.")
            prefix = f"Level '{lid}' room '{rid}' footprints '{fid}'"
            if fid in ids:
                raise FootprintsError(f"{prefix}: duplicate footprints id '{fid}'.")
            ids.add(fid)
            _check_room(room, prefix)
            snow = _check_snow(room, f, prefix)
            _check_lantern(room, f, snow, prefix)
            _check_plate(room, f, snow, prefix, end_plates)
        for i in range(len(trails)):
            for j in range(i + 1, len(trails)):
                a, b = v3(trails[i].get('lantern')), v3(trails[j].get('lantern'))
                if math.hypot(a[0] - b[0], a[2] - b[2]) < 2 * START_RADIUS:
                    raise FootprintsError(
                        f"Level '{lid}' room '{rid}' footprints '{trails[j]['id']}': its start circle overlaps the one of "
                        f"'{trails[i]['id']}' (lanterns must be at least {f02(2 * START_RADIUS)} m apart).")


def _check_room(room, prefix):
    if is_rotatable(room):
        raise FootprintsError(f"{prefix}: footprints need a room that cannot rotate.")
    if is_scalable(room):
        raise FootprintsError(f"{prefix}: footprints need a room that cannot scale.")
    gv = gravity_axis(room)
    if not np.allclose(gv, (0, -1, 0)):
        raise FootprintsError(f"{prefix}: footprints need gravity -Y (room gravity {fvec(gv)}).")


def ice_rects(room):
    """FootprintLayout.IceRects: the room's Floor ice (x0, z0, x1, z1), room-local; no prints there (§6.1, 2026-12-04)."""
    out = []
    for ice in room.get('iceFloors') or []:
        if (ice.get('face') or 'Floor') != 'Floor':
            continue
        c, s = v3(ice.get('center')), np.abs(v3(ice.get('size')))
        out.append((c[0] - s[0] / 2, c[2] - s[2] / 2, c[0] + s[0] / 2, c[2] + s[2] / 2))
    return out


def _check_snow(room, f, prefix):
    rs = v3(room.get('size'))
    floor = (-rs[0] / 2, -rs[2] / 2, rs[0] / 2, rs[2] / 2)
    if not _has_snow(f):
        return floor
    s = v3(f['snow'].get('size'))
    if not (s[0] > 0) or not (s[2] > 0) or math.isinf(s[0]) or math.isinf(s[2]):
        raise FootprintsError(f"{prefix}: snow size {fvec(s)} must be positive in x and z.")
    snow = snow_rect(room, f)
    if not _inside(snow, floor):
        raise FootprintsError(f"{prefix}: snow rectangle must lie on the floor of room '{room.get('roomId')}'.")
    return snow


def _check_lantern(room, f, snow, prefix):
    rid = room.get('roomId')
    lantern = v3(f.get('lantern'))
    if abs(lantern[1]) > EPS:
        raise FootprintsError(f"{prefix}: lantern must stand on the floor (y 0, got {fnum(lantern[1])}).")
    rs = v3(room.get('size'))
    half = LANTERN_BASE / 2 + LANTERN_WALL_CLEARANCE
    if abs(lantern[0]) > rs[0] / 2 - half or abs(lantern[2]) > rs[2] / 2 - half:
        raise FootprintsError(
            f"{prefix}: lantern at {fvec(lantern)} must be at least {f02(LANTERN_WALL_CLEARANCE)} m from the walls of room '{rid}'.")
    if not _contains(snow, lantern[0], lantern[2]):
        raise FootprintsError(f"{prefix}: lantern must stand in the snow rectangle.")
    for ice in ice_rects(room):
        if ice[0] <= lantern[0] < ice[2] and ice[1] <= lantern[2] < ice[3]:
            raise FootprintsError(f"{prefix}: lantern must not stand on ice (no prints on ice).")
    lo = lantern + np.array([-LANTERN_BASE / 2, 0.0, -LANTERN_BASE / 2])
    hi = lantern + np.array([LANTERN_BASE / 2, 1.3, LANTERN_BASE / 2])
    for fx in room.get('fixtures') or []:
        if _bounds_intersect(_fixture_bounds(room, fx), (lo, hi)):
            raise FootprintsError(f"{prefix}: lantern overlaps fixture '{fx.get('id')}'.")
    for door in room.get('doors') or []:
        if _bounds_intersect(door_trigger_zone(room, door), (lo, hi)):
            raise FootprintsError(f"{prefix}: lantern overlaps door '{door.get('socketId')}' or its trigger zone.")


def _check_plate(room, f, snow, prefix, end_plates):
    plate_id = f.get('plate')
    if not plate_id:
        raise FootprintsError(f"{prefix}: is missing 'plate'.")
    tray = find_plate_tray(room, plate_id)
    if tray is None:
        raise FootprintsError(f"{prefix}: plate '{plate_id}' is not a pressure plate of room '{room.get('roomId')}'.")
    if tray.get('face') != 'Floor':
        raise FootprintsError(f"{prefix}: plate '{plate_id}' must be on the floor (tray '{tray.get('id')}' is on the {tray.get('face')}).")
    plate = plate_rect(tray)
    if not _inside(plate, snow):
        raise FootprintsError(f"{prefix}: plate '{plate_id}' must lie inside the snow rectangle.")
    for ice in ice_rects(room):
        if ice[2] > plate[0] and ice[0] < plate[2] and ice[3] > plate[1] and ice[1] < plate[3]:
            raise FootprintsError(f"{prefix}: plate '{plate_id}' must not overlap ice (no prints on ice).")
    lantern = v3(f.get('lantern'))
    min_distance = START_RADIUS + g(tray, 'inner', 1.6) / 2 + 0.5
    cx, cz = (plate[0] + plate[2]) / 2, (plate[1] + plate[3]) / 2
    if math.hypot(cx - lantern[0], cz - lantern[2]) < min_distance:
        raise FootprintsError(f"{prefix}: plate '{plate_id}' is too close to the lantern (centre at least {f02(min_distance)} m away).")
    if plate_id in end_plates:
        raise FootprintsError(f"{prefix}: plate '{plate_id}' already ends footprints '{end_plates[plate_id]}'.")
    end_plates[plate_id] = f.get('id')
