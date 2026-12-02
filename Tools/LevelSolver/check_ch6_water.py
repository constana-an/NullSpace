"""Chapter 6 P2 §9.3 pools, valves and inlets validation (Ch6_P2_Mechanics_Contract.md), called from check_ch6.check.

Mirrors Rooms/LevelLayoutCh6Water.cs ValidateWater with the same messages (unknown / duplicate keys are
check_ch6.check_keys)."""

import math

import numpy as np

from check_ch5 import fnum, g, v3, is_rotatable, is_scalable, gravity_axis, door_trigger_zone, kind
from check_ch6 import Ch6Error, _fixture_bounds
from check_ch6_snow import axis_vector, bounds_at_offset, strictly_overlap, swept

DEEP_WATER_DEPTH = 0.6       # LevelLayout.DeepWaterDepth
WATER_SOLID_INSET = 0.05
SUBMERGED_DEPTH = 0.05
DEFAULT_POOL_SECONDS = 4.0
MIN_POOL_SECONDS = 1.0
MAX_POOL_SECONDS = 30.0
MIN_POOL_SIDE = 1.0
FLOAT_FREEBOARD = 0.1
POOL_HANDLE_SIZE = 0.36
EPS = 1e-3


class WaterError(Ch6Error):
    pass


def pool_bounds(pool):
    c, s = v3(pool.get('center')), v3(pool.get('size'))
    return c - np.array([s[0] / 2, 0, s[2] / 2]), c + np.array([s[0] / 2, s[1], s[2] / 2])


def hatch_bounds(door):
    c = np.array([g(door, 'offset', 0.0), 0.0, g(door, 'offsetZ', 0.0)])
    half = np.array([g(door, 'width', 2.2) / 2, 0.05, g(door, 'height', 2.2) / 2])
    return c - half, c + half


def is_floor(door):
    return str(door.get('wall', '')).lower() == 'floor'


def pool_hatches(room, pool):
    """LevelLayout.PoolHatches: floor hatches that open inside the pool."""
    return [d['socketId'] for d in room.get('doors') or []
            if is_floor(d) and strictly_overlap(hatch_bounds(d), pool_bounds(pool))]


def in_rect(pool, p):
    c, s = v3(pool.get('center')), v3(pool.get('size'))
    return abs(p[0] - c[0]) <= s[0] / 2 and abs(p[2] - c[2]) <= s[2] / 2


def check(level, warnings):
    lid = level.get('levelId', '?')
    rooms = level.get('rooms') or []
    ids, valve_of, float_of = set(), {}, {}

    def prefix_of(room, what, i, o):
        rid = room.get('roomId')
        if not isinstance(o, dict) or not o.get('id'):
            raise WaterError(f"Level '{lid}' room '{rid}' {what} '#{i}': is missing 'id'.")
        prefix = f"Level '{lid}' room '{rid}' {what} '{o['id']}'"
        if o['id'] in ids:
            raise WaterError(f"{prefix}: duplicate water id '{o['id']}'.")
        ids.add(o['id'])
        if is_rotatable(room) or is_scalable(room):
            raise WaterError(f"{prefix}: water needs a room that cannot rotate or scale.")
        if tuple(gravity_axis(room)) != (0.0, -1.0, 0.0):
            raise WaterError(f"{prefix}: water needs gravity -Y.")
        return prefix

    for room in rooms:
        pools = room.get('pools') or []
        for i, pool in enumerate(pools):
            prefix = prefix_of(room, 'pool', i, pool)
            _check_shape(level, room, pool, prefix)
            for other in pools[:i]:
                if strictly_overlap(pool_bounds(other), pool_bounds(pool)):
                    raise WaterError(f"{prefix}: overlaps pool '{other['id']}'.")
    for room in rooms:
        names = [p['id'] for p in room.get('pools') or []]
        for i, valve in enumerate(room.get('poolValves') or []):
            prefix = prefix_of(room, 'pool valve', i, valve)
            pair = valve.get('pools') or []
            if len(pair) != 2 or pair[0] == pair[1]:
                raise WaterError(f"{prefix}: pools must name exactly 2 different pools.")
            for pid in pair:
                if pid not in names:
                    raise WaterError(f"{prefix}: '{pid}' is not a pool of room '{room.get('roomId')}'.")
                if pid in valve_of:
                    raise WaterError(f"{prefix}: pool '{pid}' already belongs to valve '{valve_of[pid]['id']}'.")
                valve_of[pid] = valve
            if valve.get('full') not in pair:
                raise WaterError(f"{prefix}: full '{valve.get('full') or ''}' must be one of its two pools.")
            seconds = g(valve, 'seconds', DEFAULT_POOL_SECONDS)
            if math.isnan(seconds) or not MIN_POOL_SECONDS <= seconds <= MAX_POOL_SECONDS:
                raise WaterError(f"{prefix}: seconds {fnum(seconds)} must be in [{fnum(MIN_POOL_SECONDS)}, {fnum(MAX_POOL_SECONDS)}].")
            _check_handle(room, v3(valve.get('position')), prefix)
    spawn_world = v3((level.get('playerSpawn') or {}).get('position'))
    for room in rooms:
        for pool in room.get('pools') or []:
            prefix = f"Level '{lid}' room '{room.get('roomId')}' pool '{pool['id']}'"
            valve = valve_of.get(pool['id'])
            full = valve is None or valve['full'] == pool['id']
            spawn = spawn_world - v3(room.get('position'))
            if full and in_rect(pool, spawn) and spawn[1] < _surface(pool):
                raise WaterError(f"{prefix}: the player spawn is under its water.")
            _check_floats(room, pool, valve, full, prefix, float_of)
    for room in rooms:
        for i, inlet in enumerate(room.get('poolInlets') or []):
            prefix = prefix_of(room, 'pool inlet', i, inlet)
            pool = next((p for p in room.get('pools') or [] if p['id'] == inlet.get('pool')), None)
            if pool is None:
                raise WaterError(f"{prefix}: pool '{inlet.get('pool') or ''}' is not a pool of room '{room.get('roomId')}'.")
            spout = v3(inlet.get('spout'))
            if not in_rect(pool, spout) or spout[1] < _surface(pool) or spout[1] > v3(room.get('size'))[1]:
                raise WaterError(f"{prefix}: the spout at ({', '.join(f'{x:.2f}' for x in spout)}) must be over pool "
                                 f"'{pool['id']}', above its full surface.")
            _check_handle(room, v3(inlet.get('position')), prefix)


def _surface(pool):
    return v3(pool.get('center'))[1] + g(pool, 'fullLevel', 0.0)


def _check_shape(level, room, pool, prefix):
    rid, s = room.get('roomId'), v3(pool.get('size'))
    if not np.all(np.isfinite(s)) or s[0] < MIN_POOL_SIDE or s[2] < MIN_POOL_SIDE or s[1] <= 0:
        raise WaterError(f"{prefix}: size ({', '.join(f'{x:.2f}' for x in s)}) must be at least {fnum(MIN_POOL_SIDE)} m wide "
                         f"and deep, with a positive depth.")
    full = g(pool, 'fullLevel', 0.0)
    if not full > DEEP_WATER_DEPTH or full > s[1] + 1e-4:
        raise WaterError(f"{prefix}: fullLevel {fnum(full)} must be deeper than {fnum(DEEP_WATER_DEPTH)} m and at most the "
                         f"pool's depth {fnum(s[1])}.")
    lo, hi = box = pool_bounds(pool)
    size = v3(room.get('size'))
    if (lo[0] < -size[0] / 2 - EPS or hi[0] > size[0] / 2 + EPS or lo[2] < -size[2] / 2 - EPS
            or hi[2] > size[2] / 2 + EPS or lo[1] < -EPS or hi[1] > size[1] + EPS):
        raise WaterError(f"{prefix}: must lie inside room '{rid}'.")
    for fx in room.get('fixtures') or []:
        if strictly_overlap(_fixture_bounds(room, fx), box):
            raise WaterError(f"{prefix}: overlaps fixture '{fx.get('id')}'.")
    for o in level.get('objects') or []:
        side, pos = g(o, 'size', 1.0), v3(o.get('position'))
        half = np.array([side / 2, 0, side / 2])
        if o.get('roomId') == rid and strictly_overlap((pos - half, pos + half + np.array([0, side, 0])), box):
            raise WaterError(f"{prefix}: overlaps box '{o.get('id')}'.")
    for door in room.get('doors') or []:
        sid = door.get('socketId')
        if not is_floor(door):
            if strictly_overlap(door_trigger_zone(room, door), box):
                raise WaterError(f"{prefix}: overlaps door '{sid}' or its trigger zone (only floor hatches may be under water).")
            continue
        hlo, hhi = hatch = hatch_bounds(door)
        if not strictly_overlap(hatch, box):
            continue
        if kind(door) in ('cut', 'fold'):
            raise WaterError(f"{prefix}: hatch '{sid}' cannot have kind '{door.get('kind')}' (must be Fixed or Reconfigurable).")
        if (lo[1] > EPS or hlo[0] < lo[0] - EPS or hhi[0] > hi[0] + EPS or hlo[2] < lo[2] - EPS or hhi[2] > hi[2] + EPS):
            raise WaterError(f"{prefix}: hatch '{sid}' must lie completely inside the pool, on its bottom.")


def _check_floats(room, pool, valve, full, prefix, float_of):
    for fid in pool.get('floats') or []:
        p = next((x for x in room.get('platforms') or [] if x.get('id') == fid), None)
        if p is None:
            raise WaterError(f"{prefix}: float '{fid}' is not a platform of room '{room.get('roomId')}'.")
        if valve is None:
            raise WaterError(f"{prefix}: float '{fid}' needs a valve that moves the pool's water.")
        if fid in float_of:
            raise WaterError(f"{prefix}: float '{fid}' already floats in pool '{float_of[fid]}'.")
        float_of[fid] = pool['id']
        if p.get('drivenBy'):
            raise WaterError(f"{prefix}: float '{fid}' is already driven by '{p['drivenBy']}'.")
        for bucket in room.get('snowBuckets') or []:
            if bucket.get('platform') == fid:
                raise WaterError(f"{prefix}: float '{fid}' already hangs on bucket '{bucket['id']}'.")
        stops = p.get('stops') or []
        if tuple(axis_vector(p)) != (0.0, 1.0, 0.0) or len(stops) != 2 or stops[0] != 0:
            raise WaterError(f"{prefix}: float '{fid}' must move along Y between exactly 2 stops, the first at 0.")
        if g(p, 'initialStop', 0) != int(full):
            raise WaterError(f"{prefix}: float '{fid}' must start at stop {int(full)} "
                             f"(the pool starts {'full' if full else 'empty'}).")
        (llo, lhi), (blo, bhi) = bounds_at_offset(p, 0.0), pool_bounds(pool)
        if (llo[0] < blo[0] - EPS or lhi[0] > bhi[0] + EPS or llo[2] < blo[2] - EPS or lhi[2] > bhi[2] + EPS
                or llo[1] < blo[1] - EPS):
            raise WaterError(f"{prefix}: float '{fid}' must stand inside the pool.")
        if lhi[1] < _surface(pool) + FLOAT_FREEBOARD - EPS:
            raise WaterError(f"{prefix}: the deck of float '{fid}' must stay at least {fnum(FLOAT_FREEBOARD)} m above the "
                             f"full surface, even at stop 0.")
        if bounds_at_offset(p, stops[1])[0][1] > _surface(pool) + EPS:
            raise WaterError(f"{prefix}: float '{fid}' must touch the full pool's water at stop 1.")
        if g(p, 'speed', 1.0) < stops[1] / g(valve, 'seconds', DEFAULT_POOL_SECONDS) - 1e-4:
            raise WaterError(f"{prefix}: float '{fid}' must be at least as fast as the water (travel / valve seconds).")


def _check_handle(room, position, prefix):
    half = POOL_HANDLE_SIZE / 2
    lo, hi = handle = (position - half, position + half)
    size = v3(room.get('size'))
    if (lo[0] < -size[0] / 2 or hi[0] > size[0] / 2 or lo[2] < -size[2] / 2 or hi[2] > size[2] / 2
            or lo[1] < 0 or hi[1] > size[1]):
        raise WaterError(f"{prefix}: the handle at ({', '.join(f'{x:.2f}' for x in position)}) must lie inside room "
                         f"'{room.get('roomId')}'.")
    for fx in room.get('fixtures') or []:
        if strictly_overlap(_fixture_bounds(room, fx), handle):
            raise WaterError(f"{prefix}: the handle overlaps fixture '{fx.get('id')}'.")
    for pool in room.get('pools') or []:
        if strictly_overlap(pool_bounds(pool), handle):
            raise WaterError(f"{prefix}: the handle is inside pool '{pool['id']}'.")
    for p in room.get('platforms') or []:
        if strictly_overlap(swept(p), handle):
            raise WaterError(f"{prefix}: the handle is in the path of platform '{p['id']}'.")
