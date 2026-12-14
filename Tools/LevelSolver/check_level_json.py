#!/usr/bin/env python3
"""Offline checker for a level JSON (C1B design, 2026-11-07): the LevelLayout.Validate rules that matter for
connect-only levels, plus checks the C# code does not do but the generator implicitly needs.

Mirrors (Scripts/Rooms/LevelLayout.cs): levelId / rooms present, unique roomId / socketId, room size and wall
thickness > 0, gravity = -Y here (any axis direction in levels with zones), passes/maxObjectSize need objectTraversal, connections (known sockets, no self,
one connection per socket), goal room exists / not rotatable / positive size, hints don't show disabled verbs,
door kind, ceiling door needs a ceiling, hatch fits + 'up' horizontal + at most one per slab, wall-door 'up' in
the wall plane, upright door fits along the wall and below the ceiling, elevated door box inside the wall, doors on
one wall don't overlap, window fits along / between floor and ceiling, window vs door overlap (upright doors: along
only, as in C#), windows on one wall don't overlap (along only), rotatable rooms have no windows.
Extra: room outer boxes (walls included) must not overlap; spawn inside the start room interior; goal box inside
the goal room; all doors Standard type; no Fixed<->Fixed initial link of a red door (warn).
Chapter 4 (ports of LevelLayout.ValidateZones + the level-wide `zones` / `culling` / cut-pair `zone` keys): every room in
exactly one zone; each zone has >= 1 checkpoint, in a non-rotatable -Y room of that zone, volume + spawn inside the room
interior; same-zone red<->red and fold<->fold initial links; cross-zone fixed links PlayerOnly at both ends when
objectTraversal is on; initial folds within each zone's maxActiveFolds; cross-zone cut pairs name their zone; the zone
power graph (plate / sensor in X powering a socket in Y) is acyclic; room outer boxes may touch but not overlap by more than
1 mm. Without zones, `zone` on a connection / cut pair is an error (as in C#). Fold / Cut socket kinds are accepted
(geometry is checked exactly as for Fixed; no projection needed).
Chapter 4 S6: X1 `"open": true` only on cuts pairs (an open doorway may not cross zones); X2 `sun.occlusion` is a bool
and does not support exterior rooms.
Portal-door clearance (zoned `Level_*` levels, portal_clearance.py): a departable teleport door must leave room for
the capsule to reach its trigger plane (another room's shell or a sealable membrane right behind it is an error).
Chapter 5 (check_ch5.py, ports of LevelJsonKeys / RoomScaleLayout.Validate / DoorLayout.concealed / ValidateCh5 with
the same messages): room `scale`, door `concealed`, level `figures` / `pits` / `mirrors` / `shadowSurfaces` / `casters`,
the new hint triggers / verbs and `abilities.scale`. Pass the raw text (main does) to catch duplicate keys too.
Chapter 6 (check_ch6.py, P0 entry): unknown / duplicate keys in room `ice` / `iceFloors` / `standingDoors`; door `steam`
and level `meltSeconds` / `slideSpeed` are accepted. Value rules come with the work packages (W1 / W2 / W3).
Chapter 7 (check_ch7.py): items / item slots / cue desk / cues / follow spots / Stage doors / sensor colours and the
chapter 7 part of act tables, with the C# messages.
Not checked (needs Unity): JsonUtility parsing quirks, LevelStyles/Chapters registration, generator output,
lighting / performance, art presentation contract.
Usage: python3 check_level_json.py <level.json> [...]"""
import json, os, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import check_ch5  # noqa: E402
import check_ch6  # noqa: E402
import check_ch7  # noqa: E402

# In the order of Core/LevelInfo.cs HintTrigger / HintVerb (the C# error lists them in that order).
HINT_TRIGGERS = ('LevelStart', 'DoorSpotted', 'RedDoorSpotted', 'FirstTraversal', 'EnterRotatableRoom',
                 'FoldPanelSpotted', 'CutLineSpotted', 'EnterScalableRoom', 'FigureSpotted', 'MirrorSpotted',
                 'NightFall')  # NightFall: ch5 night line, only with sun.night (check_ch5)
HINT_SHOWS = ('Move', 'Scan', 'Rotate', 'Connect', 'Fold', 'Cut', 'Scale', 'Mirror', 'Figure', 'Night')


def hint_value(level, hint, field, names):
    """LevelHint.Parse: Enum.TryParse ignoring case; the canonical name, or the C# FormatException text."""
    value = hint.get(field)
    if isinstance(value, str):
        for name in names:
            if name.lower() == value.strip().lower():
                return name
    shown = '' if value is None else value
    raise Err(f"Level '{level.get('levelId')}': Hint has unknown '{field}' value '{shown}' ({' | '.join(names)}).")
# Verb -> (abilities key, default). Mirror / Figure / Move have no switch (Core/LevelInfo.cs HintVerb).
HINT_ABILITY = {'Scan': ('scan', True), 'Rotate': ('rotate', True), 'Connect': ('connect', True),
                'Fold': ('fold', False), 'Cut': ('cut', False), 'Scale': ('scale', False)}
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
    if g(door, 'kind', 'Fixed').lower() not in ('fixed', 'reconfigurable', 'fold', 'cut', 'stage'):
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


AXES = ([1, 0, 0], [-1, 0, 0], [0, 1, 0], [0, -1, 0], [0, 0, 1], [0, 0, -1])


def check_room(room, zoned=False, allow_exterior=False):
    rid = room.get('roomId')
    if not rid:
        raise Err("Room is missing 'roomId'.")
    size = vec(room, 'size')
    if min(size) <= 0:
        raise Err(f"Room '{rid}' has non-positive size.")
    if g(room, 'wallThickness', 0.25) <= 0:
        raise Err(f"Room '{rid}' has non-positive wallThickness.")
    grav = vec(room, 'gravity', (0, -1, 0))
    if zoned:
        # Chapter 4 levels (with zones) may have sideways-gravity rooms (the shaft of Sandbox_Shaft_01 / Level_C4_School);
        # LevelLayout accepts any of the six axis directions. Door / window / hatch geometry here is room-local, so it
        # does not depend on gravity; checkpoints still require -Y rooms (checked with the zones).
        if [float(c) for c in grav] not in [[float(c) for c in a] for a in AXES]:
            raise Err(f"Room '{rid}' gravity {grav} must be one of the six axis directions.")
    elif grav != [0, -1, 0] and not room.get('standingDoors'):
        raise Err(f"Room '{rid}': this checker only models gravity -Y (got {grav}).")
    rot = room.get('rotation') or {}
    rotatable = bool(rot.get('allowedAxes'))
    # Chapter 4 (zoned levels) may end outside: Level_C4_School's playground is an Exterior cell reached through an
    # always-open doorway. Its door is a wall door like any other; it has no walls, which only makes this check lenient.
    if g(room, 'type', 'Room') != 'Room' and not ((zoned or allow_exterior) and g(room, 'type', 'Room') == 'Exterior'):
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


def _inside_interior(room, lo, hi):
    """LevelLayout.InsideInterior (eps 1e-4): room-local box lo..hi inside the interior."""
    size, eps = vec(room, 'size'), 1e-4
    return (lo[0] >= -size[0] / 2 - eps and hi[0] <= size[0] / 2 + eps and lo[1] >= -eps and hi[1] <= size[1] + eps
            and lo[2] >= -size[2] / 2 - eps and hi[2] <= size[2] / 2 + eps)


def zone_power_cycle(edges):
    """First cycle in the zone power graph as 'A -> B -> A' (ordinal order, as in LevelLayout.FindCycle), or None."""
    state, stack = {}, []

    def visit(node):
        state[node] = 1
        stack.append(node)
        for nxt in sorted(edges[node]):
            if state.get(nxt, 0) == 1:
                path = stack[stack.index(nxt):] + [nxt]
                return ' -> '.join(path)
            if state.get(nxt, 0) == 0:
                found = visit(nxt)
                if found:
                    return found
        stack.pop()
        state[node] = 2
        return None

    for key in sorted(edges):
        if state.get(key, 0) == 0:
            found = visit(key)
            if found:
                return found
    return None


def check_zones(level, rooms, socks):
    """Ports of LevelLayout.ValidateZones plus the S1 clarifications (>= 1 checkpoint per zone, checkpoint rooms
    non-rotatable and -Y). socks: socketId -> (room, door). Raises Err; messages name the level and the zone."""
    lid = level.get('levelId', '?')
    zones = level.get('zones') or []
    cuts = level.get('cuts') or []
    connections = level.get('connections') or []
    if not zones:
        for c in connections:
            if c.get('zone'):
                raise Err(f"Level '{lid}': Connection '{c['a']}' <-> '{c['b']}' sets 'zone', which only cuts pairs use.")
        for c in cuts:
            if c.get('zone'):
                raise Err(f"Level '{lid}': Cut pair '{c['a']}' <-> '{c['b']}' sets zone '{c['zone']}' but the level has no zones.")
        return
    by_id = {r['roomId']: r for r in rooms}
    zone_ids, zone_of_room, cp_ids = set(), {}, set()
    for z in zones:
        zid = z.get('id')
        if not zid:
            raise Err(f"Level '{lid}': A zone is missing 'id'.")
        if zid in zone_ids:
            raise Err(f"Level '{lid}': Duplicate zone id '{zid}'.")
        zone_ids.add(zid)
        cap = g(z, 'maxActiveFolds', 1)
        if not 1 <= cap <= 4:
            raise Err(f"Level '{lid}': Zone '{zid}': maxActiveFolds {cap} must be in [1, 4].")
        for rid in z.get('rooms') or []:
            if rid not in by_id:
                raise Err(f"Level '{lid}': Zone '{zid}' names unknown room '{rid}'.")
            if rid in zone_of_room:
                other = zone_of_room[rid]
                raise Err(f"Level '{lid}': Zone '{zid}' lists room '{rid}' twice." if other == zid else
                          f"Level '{lid}': Room '{rid}' is in zone '{other}' and zone '{zid}'; every room must be in exactly one zone.")
            zone_of_room[rid] = zid
    for r in rooms:
        if r['roomId'] not in zone_of_room:
            raise Err(f"Level '{lid}': Room '{r['roomId']}' is in no zone; every room must be in exactly one zone.")
    for z in zones:
        zid = z['id']
        if not z.get('checkpoints'):
            raise Err(f"Level '{lid}': Zone '{zid}' has no checkpoint; every zone needs at least one.")
        for cp in z['checkpoints']:
            if not cp.get('id'):
                raise Err(f"Level '{lid}': Zone '{zid}' has a checkpoint without 'id'.")
            label = f"Level '{lid}': Checkpoint '{cp['id']}' in zone '{zid}'"
            if cp['id'] in cp_ids:
                raise Err(f"Level '{lid}': Duplicate checkpoint id '{cp['id']}' (zone '{zid}').")
            cp_ids.add(cp['id'])
            room = by_id.get(cp.get('roomId'))
            if room is None:
                raise Err(f"{label} names unknown room '{cp.get('roomId')}'.")
            if zone_of_room[room['roomId']] != zid:
                raise Err(f"{label} is in room '{room['roomId']}', which belongs to zone '{zone_of_room[room['roomId']]}'.")
            if (room.get('rotation') or {}).get('allowedAxes'):
                raise Err(f"{label}: room '{room['roomId']}' is rotatable; checkpoints need a non-rotatable room.")
            if vec(room, 'gravity', (0, -1, 0)) != [0, -1, 0]:
                raise Err(f"{label}: room '{room['roomId']}' does not have -Y gravity.")
            c, sz = vec(cp, 'center'), vec(cp, 'size')
            if min(sz) <= 0:
                raise Err(f"{label} has non-positive size {sz}.")
            if not _inside_interior(room, [c[0] - sz[0] / 2, c[1], c[2] - sz[2] / 2], [c[0] + sz[0] / 2, c[1] + sz[1], c[2] + sz[2] / 2]):
                raise Err(f"{label}: its volume must be inside room '{room['roomId']}'.")
            p = vec(cp, 'spawn')
            if not _inside_interior(room, p, p):
                raise Err(f"{label}: its spawn {p} must be inside room '{room['roomId']}'.")
    caps = {z['id']: g(z, 'maxActiveFolds', 1) for z in zones}
    folds = {}
    for c in connections:
        (ra, da), (rb, db) = socks[c['a']], socks[c['b']]
        za, zb = zone_of_room[ra['roomId']], zone_of_room[rb['roomId']]
        label = f"Level '{lid}': Connection '{c['a']}' (zone '{za}') <-> '{c['b']}' (zone '{zb}')"
        ka, kb = g(da, 'kind', 'Fixed').lower(), g(db, 'kind', 'Fixed').lower()
        if c.get('zone'):
            raise Err(f"{label} sets 'zone', which only cuts pairs use.")
        if ka == 'fold':
            if za != zb:
                raise Err(f"{label}: Fold sockets can only fold within one zone.")
            folds[za] = folds.get(za, 0) + 1
            if folds[za] > caps[za]:
                raise Err(f"{label}: initial folds in zone '{za}' exceed its maxActiveFolds {caps[za]}.")
        elif ka == 'reconfigurable' and kb == 'reconfigurable':
            if za != zb:
                raise Err(f"{label}: Reconfigurable sockets can only link within one zone.")
        elif za != zb and level.get('objectTraversal') and not all(g(d, 'passes', 'Both').lower() == 'playeronly' for d in (da, db)):
            raise Err(f"{label}: a fixed link between zones must be passes PlayerOnly at both ends (objectTraversal is on).")
    for pr in cuts:
        for sid in (pr['a'], pr['b']):
            if sid not in socks:
                raise Err(f"Level '{lid}': Cut pair '{pr['a']}' <-> '{pr['b']}' names unknown socket '{sid}'.")
        za, zb = zone_of_room[socks[pr['a']][0]['roomId']], zone_of_room[socks[pr['b']][0]['roomId']]
        label = f"Level '{lid}': {'Open doorway' if pr.get('open') else 'Cut pair'} '{pr['a']}' (zone '{za}') <-> '{pr['b']}' (zone '{zb}')"
        zone = pr.get('zone')
        if pr.get('open') and za != zb:
            raise Err(f"{label} crosses zones; an open doorway must join two rooms of one zone.")
        if za != zb:
            if not zone:
                raise Err(f'{label} crosses zones and must set "zone" to \'{za}\' or \'{zb}\'.')
            if zone not in (za, zb):
                raise Err(f"{label} sets zone '{zone}', which must be '{za}' or '{zb}'.")
        elif zone and zone != za:
            raise Err(f"{label} sets zone '{zone}', but both rooms are in zone '{za}'.")
    edges = {z['id']: set() for z in zones}
    for r in rooms:
        for f in r.get('fixtures') or []:
            targets = f.get('powers') if f.get('type', '').lower() == 'sensor' else (f.get('plate') or {}).get('powers')
            for t in targets or []:
                if t not in socks:
                    raise Err(f"Level '{lid}': {f.get('id')} powers unknown socket '{t}'.")
                src, dst = zone_of_room[r['roomId']], zone_of_room[socks[t][0]['roomId']]
                if src != dst:
                    edges[src].add(dst)
    cycle = zone_power_cycle(edges)
    if cycle:
        raise Err(f"Level '{lid}': Power between zones forms a cycle: {cycle}.")


# Portal-door clearance (portal_clearance.py; chapter 4 stage 3 audit, 2026-11-15). Applies to shipped zoned levels
# (`Level_*` with `zones`): a teleport door that is departable but whose opening backs onto another room's shell (or onto
# a membrane that is sealed whenever the door is linked elsewhere) can never be left. Rotatable rooms are reported per
# pose by portal_clearance.table() and are not errors here (a cube door that faces a wall in some poses is a design
# choice, see Zone_C_v0.2.md §4). Sandbox_Scale_01 (a zoned measurement sandbox, no puzzle) is out of scope: its 18 red
# classroom doors back onto the corridor wall, and no test walks them.
#
# PORTAL_CLEARANCE_PENDING: known violations awaiting a design decision (Documentation/Issues.md #43); reported as
# warnings so the generator's self-check stays usable. Remove an entry once its fix lands; a new violation is an error.
# PORTAL_CLEARANCE_ACCEPTED: doors deliberately never left by the player (reason required).
PORTAL_CLEARANCE_PENDING = {}
PORTAL_CLEARANCE_ACCEPTED = {
    # B v0.3: the floor hatch sits on 303's ceiling; only the beam uses it. A dark 403 is left by Box_B404 on Plate_404.
    ('Level_C4_School', 'Socket_403_rF'): 'light-only',
}


def check_portal_clearance(level, warnings):
    """Raises Err for a blocked departure of a non-rotatable room's teleport door in a zoned `Level_*` level."""
    lid = level.get('levelId', '?')
    if not level.get('zones') or not lid.startswith('Level_'):
        return
    import os
    here = os.path.dirname(os.path.abspath(__file__))
    if here not in sys.path:
        sys.path.insert(0, here)
    import portal_clearance as PC   # numpy; only zoned levels need it
    rot = {r['roomId'] for r in level.get('rooms') or [] if (r.get('rotation') or {}).get('allowedAxes')}
    for r in PC.violations(level):
        if r['room'] in rot:
            continue
        key = (lid, r['socket'])
        if key in PORTAL_CLEARANCE_ACCEPTED:
            continue
        if key in PORTAL_CLEARANCE_PENDING:
            warnings.append(f"portal clearance (pending: {PORTAL_CLEARANCE_PENDING[key]}): {PC.describe(lid, r)}")
            continue
        raise Err(PC.describe(lid, r))


def check(level, text=None):
    warnings = []
    try:
        check_ch5.check_keys(text if text is not None else level)
    except check_ch5.Ch5Error as e:
        raise Err(str(e)) from None
    try:
        check_ch6.check_keys(text if text is not None else level)
    except check_ch6.Ch6Error as e:
        raise Err(str(e)) from None
    try:
        check_ch7.check_keys(text if text is not None else level)
    except check_ch7.Ch7Error as e:
        raise Err(str(e)) from None
    if not level.get('levelId'):
        raise Err("Level is missing 'levelId'.")
    rooms = level.get('rooms') or []
    if not rooms:
        raise Err("Level has no rooms.")
    rids, sids, socks = set(), set(), {}
    # Chapter 8 has two fixed outdoor endpoints. The courtyard builder supplies the
    # intervening walkable surfaces from the player's current window choices.
    garden = level['levelId'] == 'Level_C8_BorrowedScenery'
    if garden:
        if {r.get('roomId') for r in rooms} != {'Room_RainGate', 'Room_Tower'} or any(
                r.get('type') != 'Exterior' for r in rooms):
            raise Err("Borrowed Scenery requires the rain gate and tower exterior pads.")
        if (level.get('goal') or {}).get('roomId') != 'Room_Tower':
            raise Err("Borrowed Scenery ends on the tower pad.")
        widths = level.get('frameWidths') or []
        if len(widths) != 3 or not (widths[0] > widths[1] > widths[2] > 0 and level.get('landingWidth',0) > 0):
            raise Err("Invalid garden framing widths.")
        if level.get('abilities') != dict(scan=True, rotate=False, connect=False, fold=False, cut=False, scale=False):
            raise Err("Only scan is enabled in Borrowed Scenery.")
    has_standing = any(r.get('standingDoors') for r in rooms)
    for r in rooms:
        check_room(r, zoned=bool(level.get('zones')), allow_exterior=has_standing or garden)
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
    if check_ch6.has_ch6_data(level):
        try:
            check_ch6.check(level, warnings)
        except check_ch6.Ch6Error as e:
            raise Err(str(e)) from None
    for r in rooms:
        for sd in r.get('standingDoors') or []:
            for face_key in ('front', 'back'):
                face = sd.get(face_key) or {}
                sid = face.get('socketId')
                if sid:
                    sids.add(sid)
                    socks[sid] = (r, face)
                    if g(face, 'type', 'Standard') != 'Standard':
                        warnings.append(f"Door '{sid}' uses SocketType '{face.get('type')}' (not taught in chapter 1).")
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
        ka, kb = (g(socks[x][1], 'kind', 'Fixed').lower() for x in (a, b))
        if 'cut' in (ka, kb):
            raise Err(f"Connection '{a}' <-> '{b}': Cut sockets cannot appear in connections.")
        if c.get('open'):
            raise Err(f"Level '{level.get('levelId')}': Connection '{a}' <-> '{b}' sets 'open', which only cuts pairs use.")
        if (ka == 'fold') != (kb == 'fold'):
            raise Err(f"Connection '{a}' <-> '{b}': Fold sockets can only connect to Fold sockets.")
    if not 1 <= g(level, 'maxActiveFolds', 1) <= 4:
        raise Err(f"Level '{level.get('levelId')}': maxActiveFolds {level.get('maxActiveFolds')} must be in [1, 4].")
    if not isinstance(g(level, 'culling', False), bool):
        raise Err(f"Level '{level.get('levelId')}': 'culling' must be true or false.")
    sun = level.get('sun') or {}
    if not isinstance(g(sun, 'occlusion', False), bool):
        raise Err(f"Level '{level.get('levelId')}': 'sun.occlusion' must be true or false.")
    if g(sun, 'occlusion', False):
        for r in rooms:
            if g(r, 'type', 'Room').lower() == 'exterior' and [float(c) for c in g(r, 'gravity', [0, -1, 0])] != [0.0, -1.0, 0.0]:
                raise Err(f"Level '{level.get('levelId')}': sun.occlusion supports exterior rooms only with gravity -Y ('{r['roomId']}').")
    check_zones(level, rooms, socks)
    check_portal_clearance(level, warnings)
    if check_ch5.has_ch5_data(level) or any(d.get('concealed') for _, d in socks.values()):
        try:
            check_ch5.check(level, warnings)
        except check_ch5.Ch5Error as e:
            raise Err(str(e)) from None
    if check_ch7.has_ch7_data(level) or level.get('acts'):
        try:
            check_ch7.check(level, warnings)
        except check_ch7.Ch7Error as e:
            raise Err(str(e)) from None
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
        hint_value(level, hnt, 'on', HINT_TRIGGERS)
        show = hint_value(level, hnt, 'show', HINT_SHOWS)
        verb, default = HINT_ABILITY.get(show, (None, True))
        if verb and not ab.get(verb, default):
            raise Err(f"Level '{level.get('levelId')}' hints {hnt['show']}, which its abilities disable.")
    # extra: outer boxes must not overlap
    boxes = [(r['roomId'], outer_box(r)) for r in rooms]
    tol = 1e-3 if level.get('zones') else 1e-6  # LevelLayout.RoomOverlapTolerance applies with zones
    for i, (ra, (alo, ahi)) in enumerate(boxes):
        for rb, (blo, bhi) in boxes[i + 1:]:
            if all(alo[k] < bhi[k] - tol and ahi[k] > blo[k] + tol for k in range(3)):
                if level.get('zones'):
                    zo = {rid: z['id'] for z in level['zones'] for rid in z.get('rooms') or []}
                    raise Err(f"Level '{level.get('levelId')}': Rooms '{ra}' (zone '{zo.get(ra)}') and '{rb}' (zone '{zo.get(rb)}') "
                              f"overlap: outer boxes {alo}-{ahi} and {blo}-{bhi}.")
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
            with open(path) as source:
                text = source.read()
            level = json.loads(text)
            home, warnings = check(level, text)
            print(f"OK   {path}  (spawn room {home})")
            for w in warnings:
                print(f"     warning: {w}")
        except (Err, KeyError, ValueError) as e:
            print(f"FAIL {path}: {e}")
            rc = 1
    sys.exit(rc)


if __name__ == '__main__':
    main()
