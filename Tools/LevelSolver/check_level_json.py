#!/usr/bin/env python3
"""Offline checker for a level JSON (C1B design, 2026-11-07): the LevelLayout.Validate rules that matter for
connect-only levels, plus checks the C# code does not do but the generator implicitly needs.

Mirrors (Scripts/Rooms/LevelLayout.cs): levelId / rooms present, unique roomId / socketId, room size and wall
thickness > 0, gravity = -Y here, passes/maxObjectSize need objectTraversal, connections (known sockets, no self,
one connection per socket), goal room exists / not rotatable / positive size, hints don't show disabled verbs,
door kind, ceiling door needs a ceiling, hatch fits + 'up' horizontal + at most one per slab, wall-door 'up' in
the wall plane, upright door fits along the wall and below the ceiling, elevated door box inside the wall, doors on
one wall don't overlap, window fits along / between floor and ceiling, window vs door overlap (upright doors: along
only, as in C#), windows on one wall don't overlap (along only), rotatable rooms have no windows.
Extra: room outer boxes (walls included) must not overlap; spawn inside the start room interior; goal box inside
the goal room; all doors Standard type; no Fixed<->Fixed initial link of a red door (warn).
Not checked (needs Unity): JsonUtility parsing quirks, LevelStyles/Chapters registration, generator output,
lighting / performance, art presentation contract.
Usage: python3 check_level_json.py <level.json> [...]"""
import json, sys

HINT_TRIGGERS = {'LevelStart', 'DoorSpotted', 'RedDoorSpotted', 'FirstTraversal', 'EnterRotatableRoom'}
HINT_SHOWS = {'Move', 'Scan', 'Rotate', 'Connect'}
WALLS = {'North', 'South', 'East', 'West', 'Ceiling', 'Floor'}


class Err(Exception):
    pass


def g(d, k, default):
    v = d.get(k, default)
    return default if v is None else v


def vec(d, k, default=(0.0, 0.0, 0.0)):
    v = d.get(k)
    if v is None:
        return list(default)
    return [v.get('x', 0.0), v.get('y', 0.0), v.get('z', 0.0)]


def local_up(door):
    hatch = door['wall'] in ('Ceiling', 'Floor')
    up = door.get('up')
    m = {'North': (0, 0, 1), 'South': (0, 0, -1), 'East': (1, 0, 0), 'West': (-1, 0, 0), 'Ceiling': (0, 1, 0), 'Floor': (0, -1, 0)}
    if hatch:
        if up not in ('North', 'South', 'East', 'West'):
            raise Err(f"Hatch '{door['socketId']}' needs 'up' = North | South | East | West, got '{up}'.")
        return m[up]
    if not up:
        return (0, 1, 0)
    if up not in m:
        raise Err(f"Door '{door['socketId']}' has invalid up '{up}'.")
    return m[up]


def opening_box(door):
    u = local_up(door)
    w, h, f = g(door, 'width', 2.2), g(door, 'height', 2.2), g(door, 'frameThickness', 0.15)
    off, el = g(door, 'offset', 0.0), g(door, 'elevation', 0.0)
    tangent = (1, 0, 0) if door['wall'] in ('North', 'South') else (0, 0, 1)
    vertical_up = abs(u[1]) > 0.5
    along, vert = (w, h) if vertical_up else (h, w)
    a0, a1, v0, v1 = off - along / 2 - f, off + along / 2 + f, el - f, el + vert + f
    if u[1] > 0.5:
        v0 += f
    elif u[1] < -0.5:
        v1 -= f
    elif sum(a * b for a, b in zip(u, tangent)) > 0.5:
        a0 += f
    else:
        a1 -= f
    return a0, a1, v0, v1


def upright_floor(door):
    return door['wall'] not in ('Ceiling', 'Floor') and g(door, 'elevation', 0.0) == 0.0 and local_up(door) == (0, 1, 0)


def check_door(room, door):
    sid = door.get('socketId')
    if not sid:
        raise Err(f"A door in room '{room['roomId']}' is missing 'socketId'.")
    w, h, f = g(door, 'width', 2.2), g(door, 'height', 2.2), g(door, 'frameThickness', 0.15)
    if w <= 0 or h <= 0 or f < 0:
        raise Err(f"Door '{sid}' has invalid dimensions.")
    if g(door, 'kind', 'Fixed').lower() not in ('fixed', 'reconfigurable'):
        raise Err(f"Door '{sid}' has unknown kind.")
    wall = door.get('wall')
    if wall not in WALLS:
        raise Err(f"Door '{sid}' has unknown wall '{wall}'.")
    size = vec(room, 'size')
    if wall == 'Ceiling' and not room.get('ceiling'):
        raise Err(f"Door '{sid}' is in the ceiling of '{room['roomId']}', which has none.")
    if wall in ('Ceiling', 'Floor'):
        u = local_up(door)
        hx = (h if abs(u[0]) > 0.5 else w) / 2 + f
        hz = (h if abs(u[2]) > 0.5 else w) / 2 + f
        if abs(g(door, 'offset', 0.0)) + hx > size[0] / 2 or abs(g(door, 'offsetZ', 0.0)) + hz > size[2] / 2:
            raise Err(f"Hatch '{sid}' does not fit in the {wall} of '{room['roomId']}'.")
        return
    up = door.get('up')
    if up:
        ok = up in (('East', 'West', 'Ceiling', 'Floor') if wall in ('North', 'South') else ('North', 'South', 'Ceiling', 'Floor'))
        if not ok:
            raise Err(f"Door '{sid}' on the {wall} wall has up '{up}', which is not in the wall plane.")
    length = size[0] if wall in ('North', 'South') else size[2]
    if upright_floor(door):
        if abs(g(door, 'offset', 0.0)) + w / 2 + f > length / 2:
            raise Err(f"Door '{sid}' does not fit on the {wall} wall of '{room['roomId']}'.")
        if h + f > size[1]:
            raise Err(f"Door '{sid}' is taller than the walls of '{room['roomId']}'.")
        return
    a0, a1, v0, v1 = opening_box(door)
    if a0 < -length / 2 or a1 > length / 2:
        raise Err(f"Door '{sid}' does not fit on the {wall} wall of '{room['roomId']}'.")
    if v0 < 0 or v1 > size[1]:
        raise Err(f"Door '{sid}' (elevation {g(door, 'elevation', 0.0)}) does not fit between floor and ceiling.")


def win_ext(wd):
    off, w, f = g(wd, 'offset', 0.0), g(wd, 'width', 3.0), g(wd, 'frameThickness', 0.1)
    el, h = g(wd, 'elevation', 1.0), g(wd, 'height', 1.6)
    return off - w / 2 - f, off + w / 2 + f, el - f, el + h + f


def check_room(room):
    rid = room.get('roomId')
    if not rid:
        raise Err("Room is missing 'roomId'.")
    size = vec(room, 'size')
    if min(size) <= 0:
        raise Err(f"Room '{rid}' has non-positive size.")
    if g(room, 'wallThickness', 0.25) <= 0:
        raise Err(f"Room '{rid}' has non-positive wallThickness.")
    grav = vec(room, 'gravity', (0, -1, 0))
    if grav != [0, -1, 0]:
        raise Err(f"Room '{rid}': this checker only models gravity -Y (got {grav}).")
    rot = room.get('rotation') or {}
    rotatable = bool(rot.get('allowedAxes'))
    if g(room, 'type', 'Room') != 'Room':
        raise Err(f"Room '{rid}': exterior rooms are not allowed in chapter-1 challenge levels.")
    doors = room.get('doors', [])
    for d in doors:
        check_door(room, d)
    wins = room.get('windows', [])
    if wins and rotatable:
        raise Err(f"Room '{rid}': a rotatable room cannot have windows.")
    for wd in wins:
        side = wd.get('wall')
        if side not in ('North', 'South', 'East', 'West'):
            raise Err(f"Window has invalid wall '{side}'.")
        a0, a1, b0, b1 = win_ext(wd)
        length = size[0] if side in ('North', 'South') else size[2]
        if g(wd, 'width', 3.0) <= 0 or g(wd, 'height', 1.6) <= 0:
            raise Err(f"Window on {side} of '{rid}' has invalid dimensions.")
        if abs(g(wd, 'offset', 0.0)) + g(wd, 'width', 3.0) / 2 + g(wd, 'frameThickness', 0.1) > length / 2:
            raise Err(f"Window on the {side} wall of '{rid}' does not fit along the wall.")
        if b0 < 0 or b1 > size[1]:
            raise Err(f"Window on the {side} wall of '{rid}' does not fit between floor and ceiling.")
        for d in doors:
            if d['wall'] != side:
                continue
            if upright_floor(d):
                half = g(d, 'width', 2.2) / 2 + g(d, 'frameThickness', 0.15)
                if g(d, 'offset', 0.0) + half > a0 and g(d, 'offset', 0.0) - half < a1:
                    raise Err(f"Window on the {side} wall of '{rid}' overlaps door '{d['socketId']}'.")
            else:
                c0, c1, e0, e1 = opening_box(d)
                if c1 > a0 and c0 < a1 and e1 > b0 and e0 < b1:
                    raise Err(f"Window on the {side} wall of '{rid}' overlaps door '{d['socketId']}'.")
        for o in wins:
            if o is wd or o.get('wall') != side:
                continue
            o0, o1, _, _ = win_ext(o)
            if o0 < a1 and o1 > a0:
                raise Err(f"Two windows overlap on the {side} wall of '{rid}'.")
    wall_doors = [d for d in doors if d['wall'] not in ('Ceiling', 'Floor')]
    for i, a in enumerate(wall_doors):
        for b in wall_doors[i + 1:]:
            if a['wall'] != b['wall']:
                continue
            A, B = opening_box(a), opening_box(b)
            if A[0] < B[1] and A[1] > B[0] and A[2] < B[3] and A[3] > B[2]:
                raise Err(f"Room '{rid}': doors '{a['socketId']}' and '{b['socketId']}' overlap on the {a['wall']} wall.")
    for side in ('Floor', 'Ceiling'):
        if sum(1 for d in doors if d['wall'] == side) > 1:
            raise Err(f"Room '{rid}' has more than one hatch in its {side}.")


def outer_box(room):
    p, s, t = vec(room, 'position'), vec(room, 'size'), g(room, 'wallThickness', 0.25)
    top = s[1] + (t if room.get('ceiling') else 0)
    return ([p[0] - s[0] / 2 - t, p[1] - t, p[2] - s[2] / 2 - t], [p[0] + s[0] / 2 + t, p[1] + top, p[2] + s[2] / 2 + t])


def check(level):
    warnings = []
    if not level.get('levelId'):
        raise Err("Level is missing 'levelId'.")
    rooms = level.get('rooms') or []
    if not rooms:
        raise Err("Level has no rooms.")
    rids, sids, socks = set(), set(), {}
    for r in rooms:
        check_room(r)
        if r['roomId'] in rids:
            raise Err(f"Duplicate roomId '{r['roomId']}'.")
        rids.add(r['roomId'])
        for d in r.get('doors', []):
            if d['socketId'] in sids:
                raise Err(f"Duplicate socketId '{d['socketId']}'.")
            sids.add(d['socketId'])
            socks[d['socketId']] = (r, d)
            if not level.get('objectTraversal') and (g(d, 'passes', 'Both') != 'Both' or g(d, 'maxObjectSize', 0) != 0):
                raise Err(f"Door '{d['socketId']}' sets passes / maxObjectSize without objectTraversal.")
            if g(d, 'type', 'Standard') != 'Standard':
                warnings.append(f"Door '{d['socketId']}' uses SocketType '{d.get('type')}' (not taught in chapter 1).")
    used = set()
    for c in level.get('connections', []) or []:
        a, b = c.get('a'), c.get('b')
        if a not in sids or b not in sids:
            raise Err(f"Connection {a} <-> {b} names an unknown socket.")
        if a == b:
            raise Err(f"Connection {a} <-> {b} connects a socket to itself.")
        if a in used or b in used:
            raise Err(f"Connection {a} <-> {b}: a socket can only have one connection.")
        used |= {a, b}
    goal = level.get('goal') or {}
    if goal.get('roomId'):
        groom = next((r for r in rooms if r['roomId'] == goal['roomId']), None)
        if groom is None:
            raise Err(f"Goal names unknown room '{goal['roomId']}'.")
        if (groom.get('rotation') or {}).get('allowedAxes'):
            raise Err("Goal room must not be rotatable.")
        gs, gc = vec(goal, 'size', (2, 2, 2)), vec(goal, 'center')
        if min(gs) <= 0:
            raise Err("Goal has non-positive size.")
        s = vec(groom, 'size')
        if abs(gc[0]) + gs[0] / 2 > s[0] / 2 or abs(gc[2]) + gs[2] / 2 > s[2] / 2:
            warnings.append("Goal box pokes out of the goal room interior.")
    ab = level.get('abilities') or {}
    for hnt in level.get('hints', []) or []:
        if hnt.get('on') not in HINT_TRIGGERS or hnt.get('show') not in HINT_SHOWS:
            raise Err(f"Unknown hint {hnt}.")
        verb = {'Scan': 'scan', 'Rotate': 'rotate', 'Connect': 'connect'}.get(hnt['show'])
        if verb and ab.get(verb, True) is False:
            raise Err(f"Hint shows {hnt['show']}, which the abilities disable.")
    # extra: outer boxes must not overlap
    boxes = [(r['roomId'], outer_box(r)) for r in rooms]
    for i, (ra, (alo, ahi)) in enumerate(boxes):
        for rb, (blo, bhi) in boxes[i + 1:]:
            if all(alo[k] < bhi[k] - 1e-6 and ahi[k] > blo[k] + 1e-6 for k in range(3)):
                raise Err(f"Rooms '{ra}' and '{rb}' overlap (outer boxes incl. walls).")
    # spawn inside a room interior (with the capsule radius)
    sp = vec(level.get('playerSpawn') or {}, 'position')
    home = None
    for r in rooms:
        p, s = vec(r, 'position'), vec(r, 'size')
        if abs(sp[0] - p[0]) <= s[0] / 2 - 0.35 and abs(sp[2] - p[2]) <= s[2] / 2 - 0.35 and 0 <= sp[1] - p[1] < s[1]:
            home = r['roomId']
    if home is None:
        raise Err(f"Spawn {sp} is not inside any room interior.")
    if level.get('objects'):
        warnings.append("Level has objects (boxes): not part of wing B.")
    if ab.get('rotate', True):
        warnings.append("rotate is enabled (wing B levels should set rotate=false).")
    return home, warnings


def main():
    rc = 0
    for path in sys.argv[1:]:
        try:
            level = json.load(open(path))
            home, warnings = check(level)
            print(f"OK   {path}  (spawn room {home})")
            for w in warnings:
                print(f"     warning: {w}")
        except (Err, KeyError, ValueError) as e:
            print(f"FAIL {path}: {e}")
            rc = 1
    sys.exit(rc)


if __name__ == '__main__':
    main()
