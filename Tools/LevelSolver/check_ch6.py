"""Chapter 6 level-data validation for check_level_json.py (Ch6_Mechanics_Contract.md §1.3 / §2.3 / §3.3).

P0 entry point (2026-11-27): ports Rooms/LevelJsonKeys.cs for the chapter 6 objects only (unknown / duplicate keys in
a room's `ice`, `iceFloors`, `standingDoors` (+ `front` / `back`) and their vectors, with the same messages). The value
rules (LevelLayoutCh6.ValidateSteamAndIce / ValidateIceFloors / ValidateStandingDoors) are filled by the work packages
W1 / W2 / W3 in both languages; until then `check` accepts every chapter 6 value.
"""

from check_ch5 import Pairs, _as_pairs, Ch5Error, VECTOR

CH6_KEYS = ('"ice"', '"iceFloors"', '"standingDoors"')
ICE_KEYS = ('id', 'seal', 'center', 'size', 'meltFrom')
ICE_FLOOR_KEYS = ('id', 'face', 'center', 'size')
STANDING_DOOR_KEYS = ('id', 'center', 'facing', 'front', 'back')
STANDING_DOOR_FACE_KEYS = ('socketId', 'kind', 'type', 'enabled', 'discovered', 'powered', 'passes', 'maxObjectSize')

DEFAULT_MELT_SECONDS = 1.5   # LevelLayout.DefaultMeltSeconds
DEFAULT_SLIDE_SPEED = 3.0    # LevelLayout.DefaultSlideSpeed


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
    """§1.3 (W1). P0: accepts everything."""


def check_ice_floors(level, warnings):
    """§2.3 (W2). P0: accepts everything."""


def check_standing_doors(level, warnings):
    """§3.3 (W3). P0: accepts everything."""
