"""Chapter 7 level-data validation for check_level_json.py (Ch7_Carry_Contract.md §3, Ch7_Stage_Machinery_Contract.md
§1.2 / §2 / §3.2 / §5 / §8), with the C# messages.

Ports (Scripts/Rooms):
  LevelJsonKeys          unknown / duplicate keys of room `items` / `itemSlots` (+ `accepts`) / `followSpots` (+ aims),
                         level `cueDesk` (+ `go`) / `cues` (+ effects / requires), act `items` / `platforms` / `spots`;
  LevelLayout            Stage sockets connect only to Stage sockets (initial connections); sensor `color` (only sensors,
                         amber | moonblue);
  LevelLayoutCh7Carry    ValidateCarry / ValidateItemSlot (ids in one namespace with lamps / lamp sockets / shoji, kinds,
                         accepts, slot box inside the room and clear of fixtures / door trigger zones / lamp sockets /
                         platform paths, powers, items start in a slot that takes them, one item per slot);
  LevelLayoutCh7Cue      ValidateCues (desk slots, GO levers, cue codes, effects, requires);
  LevelLayoutCh7Spot     ValidateSpots (ids, aims, pitch, body inside the room and clear of item slots, gelSlot);
  LevelLayoutCh6Acts     the chapter 7 part of an act table (§5): items / platforms / spots, sockets[].revealed.
Every message is prefixed with "Level '<id>': " the way LevelLayout.Validate does.
"""
import json
import math

import numpy as np

from check_ch5 import Ch5Error, Pairs, _as_pairs, VECTOR, fnum, fvec, g, v3, is_scalable, is_exterior, door_trigger_zone
from check_ch6 import _fixture_bounds
from check_ch6_snow import swept, bounds_at_offset
from check_ch6_shoji import stand_bounds

ITEM_KINDS = ('tag', 'programme', 'score', 'prop', 'ticket', 'gel', 'baton')     # LevelLayout.ItemKinds
DEFAULT_SLOT_SIZE = (0.4, 0.3, 0.4)                                               # LevelLayout.DefaultItemSlotSize
MIN_SLOT_SIDE, MAX_SLOT_SIDE = 0.1, 2.0
CUE_GO_SIZE = (0.35, 1.1, 0.35)                                                   # LevelLayout.CueGoSize
FOLLOW_SPOT_SIZE = (0.5, 0.5, 0.5)                                                # LevelLayout.FollowSpotSize
MAX_SPOT_AIMS = 8
SENSOR_COLOURS = ('amber', 'moonblue')

CH7_KEYS = ('"items"', '"itemSlots"', '"cueDesk"', '"cues"', '"followSpots"', '"acts"')
ITEM_KEYS = ('id', 'kind', 'code', 'slot', 'keep', 'spare')
ITEM_SLOT_KEYS = ('id', 'position', 'yaw', 'accepts', 'powers', 'lock', 'nameKey', 'size')
ITEM_ACCEPTS_KEYS = ('kind', 'code')
CUE_DESK_KEYS = ('slots', 'go')
CUE_GO_KEYS = ('id', 'roomId', 'position', 'yaw')
CUE_KEYS = ('code', 'nameKey', 'effects', 'requires')
CUE_EFFECT_KEYS = ('platform', 'stop', 'enable', 'disable', 'connect', 'seal', 'reveal', 'conceal')
CUE_REQUIRE_KEYS = ('powered', 'active', 'revealed', 'nameKey')
FOLLOW_SPOT_KEYS = ('id', 'position', 'aims', 'initialAim', 'gelSlot')
SPOT_AIM_KEYS = ('id', 'yaw', 'pitch')
ACT_ITEM_KEYS = ('id', 'slot')
ACT_PLATFORM_KEYS = ('id', 'stop')
ACT_SPOT_KEYS = ('id', 'aim')


class Ch7Error(Ch5Error):
    pass


# ---------------------------------------------------------------- helpers

def has_ch7_data(level):
    """Any chapter 7 key: items / item slots / follow spots in a room, a prompt book, or a Stage door."""
    if (level.get('cueDesk') or {}).get('slots') or level.get('cues'):
        return True
    for room in level.get('rooms') or []:
        if room.get('items') or room.get('itemSlots') or room.get('followSpots'):
            return True
        if any(kind_of(d) == 'stage' for d in room.get('doors') or []):
            return True
    return False


def kind_of(door):
    return str(g(door, 'kind', 'Fixed')).lower()


def cue_reveals(level, sid):
    """LevelLayout.CueReveals: some cue page reveals the socket."""
    return any(e.get('reveal') == sid for c in level.get('cues') or [] for e in (c or {}).get('effects') or [])


def overlaps(a, b, eps=1e-4):
    """LevelLayout.Overlaps (strict, touching faces do not count)."""
    (alo, ahi), (blo, bhi) = a, b
    return all(alo[k] < bhi[k] - eps and blo[k] < ahi[k] - eps for k in range(3))


def slot_size(s):
    size = v3(s.get('size'))
    return np.array(DEFAULT_SLOT_SIZE, float) if not np.any(size) else size


def yawed_extent(size, yaw):
    r = math.radians(float(yaw))
    c, n = abs(math.cos(r)), abs(math.sin(r))
    return np.array([size[0] * c + size[2] * n, size[1], size[0] * n + size[2] * c])


def slot_bounds(s):
    """ItemSlotLayout.Bounds: room-local AABB of the interaction box (yawed, then boxed), above the place point."""
    size = slot_size(s)
    extent = yawed_extent(size, g(s, 'yaw', 0.0))
    center = v3(s.get('position')) + np.array([0, size[1] / 2, 0])
    return center - extent / 2, center + extent / 2


def go_bounds(go):
    """The GO lever box (LevelLayout.CueGoSize, bottom centre at the GO position; ValidateCues does not yaw it)."""
    size = np.array(CUE_GO_SIZE)
    center = v3(go.get('position')) + np.array([0, size[1] / 2, 0])
    return center - size / 2, center + size / 2


def spot_bounds(s):
    half = np.array(FOLLOW_SPOT_SIZE) / 2
    p = v3(s.get('position'))
    return p - half, p + half


def accepts(slot, item_kind, code):
    a = slot.get('accepts') or {}
    return (not a.get('kind') or a.get('kind') == item_kind) and (not a.get('code') or a.get('code') == code)


def accepts_text(slot):
    a = slot.get('accepts') or {}
    if not a.get('kind'):
        return 'any item'
    return f"kind {a['kind']}" if not a.get('code') else f"{a['kind']} {a['code']}"


def aim_direction(aim):
    """SpotAimLayout.LocalDirection = Quaternion.Euler(-pitch, yaw, 0) * forward."""
    p, y = math.radians(float(g(aim, 'pitch', 0.0))), math.radians(float(g(aim, 'yaw', 0.0)))
    return np.array([math.cos(p) * math.sin(y), math.sin(p), math.cos(p) * math.cos(y)])


def _inside_room(room, lo, hi, eps=1e-3):
    s = v3(room.get('size'))
    return not (lo[0] < -s[0] / 2 - eps or hi[0] > s[0] / 2 + eps or lo[2] < -s[2] / 2 - eps or hi[2] > s[2] / 2 + eps
                or lo[1] < -eps or hi[1] > s[1] + eps)


def _sockets(level):
    out = {}
    for room in level.get('rooms') or []:
        for d in room.get('doors') or []:
            if d.get('socketId'):
                out[d['socketId']] = (room, d)
    return out


def _zone_of(level):
    return {rid: z.get('id') for z in level.get('zones') or [] for rid in z.get('rooms') or []}


def find_slot(level, sid):
    for room in level.get('rooms') or []:
        for s in room.get('itemSlots') or []:
            if s and s.get('id') == sid:
                return room, s
    return None, None


def find_item(level, iid):
    for room in level.get('rooms') or []:
        for i in room.get('items') or []:
            if i and i.get('id') == iid:
                return room, i
    return None, None


def find_platform(level, pid):
    for room in level.get('rooms') or []:
        for p in room.get('platforms') or []:
            if p and p.get('id') == pid:
                return room, p
    return None, None


def find_spot(level, sid):
    for room in level.get('rooms') or []:
        for s in room.get('followSpots') or []:
            if s and s.get('id') == sid:
                return room, s
    return None, None


def power_source_ids(level):
    """LevelLayout.PowerSourceIds: tray plates, light sensors and item slots."""
    ids = set()
    for room in level.get('rooms') or []:
        for s in room.get('itemSlots') or []:
            if s and s.get('id'):
                ids.add(s['id'])
        for fx in room.get('fixtures') or []:
            if isinstance(fx.get('plate'), dict) and fx['plate'].get('id'):
                ids.add(fx['plate']['id'])
            if str(fx.get('type', '')).lower() == 'sensor' and fx.get('id'):
                ids.add(fx['id'])
    return ids


# ---------------------------------------------------------------- keys (LevelJsonKeys)

def _keys(obj, where, allowed):
    seen = set()
    for key, _ in obj:
        if key not in allowed:
            raise Ch7Error(f"{where} has unknown key '{key}' (allowed: {', '.join(allowed)}).")
        if key in seen:
            raise Ch7Error(f"{where} has duplicate key '{key}'.")
        seen.add(key)


def _vec(obj, key, where):
    v = obj.get(key)
    if isinstance(v, Pairs):
        _keys(v, f"{where} '{key}'", VECTOR)


def check_keys(text_or_level):
    """The chapter 7 part of LevelJsonKeys. Pass the raw JSON text to also catch duplicate keys."""
    if isinstance(text_or_level, str):
        if not any(k in text_or_level for k in CH7_KEYS):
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

    def each(container, array, label, what, allowed, inner):
        items = container.get(array)
        if not isinstance(items, list):
            return
        for i, o in enumerate(items):
            if not isinstance(o, Pairs):
                continue
            oid = o.get('id')
            where = f"{label} {what} '{oid if isinstance(oid, str) and oid else '#' + str(i)}'"
            _keys(o, where, allowed)
            inner(o, where)

    for room in root.get('rooms') or []:
        if not isinstance(room, Pairs):
            continue
        label = f"Level '{level}': room '{room.get('roomId')}'"
        each(room, 'items', label, 'item', ITEM_KEYS, lambda o, where: None)

        def spot(o, where):
            _vec(o, 'position', where)
            aims = o.get('aims')
            if isinstance(aims, list):
                for i, a in enumerate(aims):
                    if isinstance(a, Pairs):
                        _keys(a, f"{where} aim #{i}", SPOT_AIM_KEYS)

        each(room, 'followSpots', label, 'follow spot', FOLLOW_SPOT_KEYS, spot)

        def slot(o, where):
            _vec(o, 'position', where)
            _vec(o, 'size', where)
            if isinstance(o.get('accepts'), Pairs):
                _keys(o.get('accepts'), where + ' accepts', ITEM_ACCEPTS_KEYS)

        each(room, 'itemSlots', label, 'item slot', ITEM_SLOT_KEYS, slot)
    desk = root.get('cueDesk')
    if isinstance(desk, Pairs):
        _keys(desk, f"Level '{level}': cueDesk", CUE_DESK_KEYS)
        each(desk, 'go', f"Level '{level}':", 'cueDesk go', CUE_GO_KEYS, lambda o, where: _vec(o, 'position', where))
    cues = root.get('cues')
    if isinstance(cues, list):
        for i, cue in enumerate(cues):
            if not isinstance(cue, Pairs):
                continue
            code = cue.get('code')
            _keys(cue, f"Level '{level}': cue '{code if isinstance(code, str) and code else '#' + str(i)}'", CUE_KEYS)
        for cue in cues:
            if not isinstance(cue, Pairs):
                continue
            where = f"Level '{level}': cue '{cue.get('code')}'"
            for j, e in enumerate(cue.get('effects') or []):
                if isinstance(e, Pairs):
                    _keys(e, f"{where} effect #{j}", CUE_EFFECT_KEYS)
            for j, r in enumerate(cue.get('requires') or []):
                if isinstance(r, Pairs):
                    _keys(r, f"{where} requires #{j}", CUE_REQUIRE_KEYS)
    for act in root.get('acts') or []:
        if not isinstance(act, Pairs):
            continue
        label = f"Level '{level}': act '{act.get('id')}'"
        each(act, 'items', label, 'item', ACT_ITEM_KEYS, lambda o, where: None)
        each(act, 'platforms', label, 'platform', ACT_PLATFORM_KEYS, lambda o, where: None)
        each(act, 'spots', label, 'spot', ACT_SPOT_KEYS, lambda o, where: None)


# ---------------------------------------------------------------- values

def check(level, warnings=None):
    """The chapter 7 value rules. Raises Ch7Error; every message names the level once (LevelLayout.Validate)."""
    warnings = [] if warnings is None else warnings
    prefix = f"Level '{level.get('levelId')}'"
    try:
        _check(level)
    except Ch7Error as e:
        if str(e).startswith(prefix):
            raise
        raise Ch7Error(f"{prefix}: {e}") from None
    return warnings


def _check(level):
    sockets = _sockets(level)
    _check_connections(level, sockets)
    _check_sensor_colours(level)
    _validate_carry(level, sockets)
    _validate_cues(level, sockets)
    _validate_spots(level)
    _validate_acts(level, sockets)


def _check_connections(level, sockets):
    for c in level.get('connections') or []:
        a, b = sockets.get(c.get('a')), sockets.get(c.get('b'))
        if a and b and (kind_of(a[1]) == 'stage') != (kind_of(b[1]) == 'stage'):
            raise Ch7Error(f"Connection '{c['a']}' <-> '{c['b']}': Stage sockets can only connect to Stage sockets.")


def _check_sensor_colours(level):
    for room in level.get('rooms') or []:
        for fx in room.get('fixtures') or []:
            colour = fx.get('color')
            if not colour:
                continue
            if str(fx.get('type', 'Block')).lower() != 'sensor':
                raise Ch7Error(f"Fixture '{fx.get('id')}' in room '{room['roomId']}' sets color, which only sensors use.")
            if colour not in SENSOR_COLOURS:
                raise Ch7Error(f"Sensor fixture '{fx.get('id')}' in room '{room['roomId']}' has color '{colour}' (amber | moonblue, or none).")


def _validate_carry(level, sockets):
    lid = level.get('levelId')
    rooms = level.get('rooms') or []
    if not any(r.get('items') or r.get('itemSlots') for r in rooms):
        return
    ids = set()
    for room in rooms:
        for key in ('lamps', 'lampSockets', 'shoji'):
            for o in room.get(key) or []:
                if o and o.get('id'):
                    ids.add(o['id'])
    slots = {}
    for room in rooms:
        rs = room.get('itemSlots') or []
        for i, s in enumerate(rs):
            if not s or not s.get('id'):
                raise Ch7Error(f"Level '{lid}' room '{room['roomId']}' item slot '#{i}': is missing 'id'.")
            prefix = f"Level '{lid}' room '{room['roomId']}' item slot '{s['id']}'"
            if s['id'] in ids:
                raise Ch7Error(f"{prefix}: duplicate id '{s['id']}' (items, item slots, lamps, lamp sockets and shoji share one namespace).")
            ids.add(s['id'])
            _validate_item_slot(room, s, sockets, prefix)
            slots[s['id']] = (room, s)
        for i in range(len(rs)):
            for j in range(i + 1, len(rs)):
                if overlaps(slot_bounds(rs[i]), slot_bounds(rs[j])):
                    raise Ch7Error(f"Level '{lid}' room '{room['roomId']}' item slot '{rs[j]['id']}': overlaps item slot '{rs[i]['id']}'.")
    slot_item = {}
    for room in rooms:
        for i, item in enumerate(room.get('items') or []):
            if not item or not item.get('id'):
                raise Ch7Error(f"Level '{lid}' room '{room['roomId']}' item '#{i}': is missing 'id'.")
            prefix = f"Level '{lid}' room '{room['roomId']}' item '{item['id']}'"
            if item['id'] in ids:
                raise Ch7Error(f"{prefix}: duplicate id '{item['id']}' (items, item slots, lamps, lamp sockets and shoji share one namespace).")
            ids.add(item['id'])
            if item.get('kind') not in ITEM_KINDS:
                raise Ch7Error(f"{prefix}: kind '{item.get('kind')}' must be one of {', '.join(ITEM_KINDS)}.")
            if not item.get('slot'):
                raise Ch7Error(f"{prefix}: is missing 'slot' (chapter 7 items always start in a slot).")
            home = slots.get(item['slot'])
            if home is None:
                raise Ch7Error(f"{prefix}: slot '{item['slot']}' is not an item slot of this level.")
            if not accepts(home[1], item.get('kind'), item.get('code')):
                raise Ch7Error(f"{prefix}: slot '{item['slot']}' does not take it ({accepts_text(home[1])}).")
            if item['slot'] in slot_item:
                raise Ch7Error(f"{prefix}: slot '{item['slot']}' already holds item '{slot_item[item['slot']]}'.")
            slot_item[item['slot']] = item['id']
    for room in rooms:   # side-quest items (keep / spare), once every authored slot is known
        for item in room.get('items') or []:
            if not item.get('spare'):
                continue
            prefix = f"Level '{lid}' room '{room['roomId']}' item '{item['id']}'"
            if not item.get('keep'):
                raise Ch7Error(f"{prefix}: 'spare' needs \"keep\": true.")
            spare = slots.get(item['spare'])
            if spare is None:
                raise Ch7Error(f"{prefix}: spare '{item['spare']}' is not an item slot of this level.")
            if not accepts(spare[1], item.get('kind'), item.get('code')):
                raise Ch7Error(f"{prefix}: spare '{item['spare']}' does not take it ({accepts_text(spare[1])}).")
            other = slot_item.get(item['spare'])
            if other is not None and other != item['id']:
                raise Ch7Error(f"{prefix}: spare '{item['spare']}' already holds item '{other}'.")


def _validate_item_slot(room, s, sockets, prefix):
    a = s.get('accepts') or {}
    if is_scalable(room):
        raise Ch7Error(f"{prefix}: item slots need a room that cannot scale.")
    if is_exterior(room):
        raise Ch7Error(f"{prefix}: item slots need an indoor room (not Exterior).")
    if a.get('code') and not a.get('kind'):
        raise Ch7Error(f"{prefix}: accepts.code '{a['code']}' needs accepts.kind as well.")
    if a.get('kind') and a['kind'] not in ITEM_KINDS:
        raise Ch7Error(f"{prefix}: accepts.kind '{a['kind']}' must be one of {', '.join(ITEM_KINDS)}.")
    size = slot_size(s)
    if not all(MIN_SLOT_SIDE <= c <= MAX_SLOT_SIDE for c in size):
        raise Ch7Error(f"{prefix}: size {fvec(size)} must be within [{fnum(MIN_SLOT_SIDE)}, {fnum(MAX_SLOT_SIDE)}] m on each axis.")
    if not math.isfinite(float(g(s, 'yaw', 0.0))):
        raise Ch7Error(f"{prefix}: yaw must be a number.")
    b = slot_bounds(s)
    if not _inside_room(room, *b):
        raise Ch7Error(f"{prefix}: at {fvec(v3(s.get('position')))} its box must lie inside room '{room['roomId']}'.")
    for fx in room.get('fixtures') or []:
        if overlaps(_fixture_bounds(room, fx), b):
            raise Ch7Error(f"{prefix}: overlaps fixture '{fx.get('id')}'.")
    for door in room.get('doors') or []:
        if overlaps(door_trigger_zone(room, door), b):
            raise Ch7Error(f"{prefix}: overlaps door '{door.get('socketId')}' or its trigger zone.")
    for l in room.get('lampSockets') or []:
        if overlaps(stand_bounds(v3(l.get('position'))), b):
            raise Ch7Error(f"{prefix}: overlaps lamp socket '{l.get('id')}'.")
    for p in room.get('platforms') or []:
        if overlaps(swept(p), b):
            raise Ch7Error(f"{prefix}: overlaps the path of platform '{p.get('id')}'.")
    seen = set()
    for target in s.get('powers') or []:
        if not target:
            raise Ch7Error(f"{prefix}: powers lists an empty socket id.")
        if target in seen:
            raise Ch7Error(f"{prefix}: powers lists socket '{target}' twice.")
        seen.add(target)
        if target not in sockets:
            raise Ch7Error(f"{prefix}: powers socket '{target}', which is not a door of this level.")
    name = s.get('nameKey')
    if name and name.strip() != name:
        raise Ch7Error(f"{prefix}: nameKey '{name}' has surrounding spaces.")


def _validate_cues(level, sockets):
    desk = level.get('cueDesk') or {}
    desk_slots, gos, cues = desk.get('slots') or [], desk.get('go') or [], level.get('cues') or []
    if not desk_slots and not cues:
        return
    lv = f"Level '{level.get('levelId')}'"
    if not desk_slots:
        raise Ch7Error(f"{lv}: cues need a cueDesk with at least one slot.")
    if not gos:
        raise Ch7Error(f"{lv}: cueDesk needs at least one GO lever.")
    seen = set()
    for sid in desk_slots:
        prefix = f"{lv} cueDesk slot '{sid}'"
        if (sid or '') in seen:
            raise Ch7Error(f"{prefix}: listed twice.")
        seen.add(sid or '')
        _room, slot = find_slot(level, sid)
        if slot is None:
            raise Ch7Error(f"{prefix}: is not an item slot of this level.")
        a = slot.get('accepts') or {}
        if a.get('kind') != 'score' or a.get('code'):
            raise Ch7Error(f"{prefix}: a cue slot must accept kind 'score' (any code).")
        if slot.get('lock'):
            raise Ch7Error(f"{prefix}: a cue slot cannot lock.")
        if slot.get('powers'):
            raise Ch7Error(f"{prefix}: a cue slot powers nothing (pull GO instead).")
    ids = set()
    for room in level.get('rooms') or []:
        for key in ('items', 'itemSlots'):
            for o in room.get(key) or []:
                if o and o.get('id'):
                    ids.add(o['id'])
    rooms = {r['roomId']: r for r in level.get('rooms') or []}
    for i, go in enumerate(gos):
        if not go or not go.get('id'):
            raise Ch7Error(f"{lv} cueDesk go '#{i}': is missing 'id'.")
        prefix = f"{lv} cueDesk go '{go['id']}'"
        if go['id'] in ids:
            raise Ch7Error(f"{prefix}: duplicate id (GO levers share the item namespace).")
        ids.add(go['id'])
        room = rooms.get(go.get('roomId'))
        if room is None:
            raise Ch7Error(f"{prefix}: room '{go.get('roomId')}' is not a room of this level.")
        if is_scalable(room):
            raise Ch7Error(f"{prefix}: GO levers need a room that cannot scale.")
        b = go_bounds(go)
        if not _inside_room(room, *b):
            raise Ch7Error(f"{prefix}: at {fvec(v3(go.get('position')))} it must stand inside room '{room['roomId']}'.")
        for door in room.get('doors') or []:
            if overlaps(door_trigger_zone(room, door), b):
                raise Ch7Error(f"{prefix}: overlaps door '{door.get('socketId')}' or its trigger zone.")
        for fx in room.get('fixtures') or []:
            if overlaps(_fixture_bounds(room, fx), b):
                raise Ch7Error(f"{prefix}: overlaps fixture '{fx.get('id')}'.")
    sources = power_source_ids(level)
    codes = set()
    driven = {p['id'] for r in level.get('rooms') or [] for p in r.get('platforms') or [] if p.get('drivenBy')}
    zones = _zone_of(level)
    for i, c in enumerate(cues):
        if not c or not c.get('code'):
            raise Ch7Error(f"{lv} cue '#{i}': is missing 'code'.")
        prefix = f"{lv} cue '{c['code']}'"
        if c['code'] in codes:
            raise Ch7Error(f"{prefix}: duplicate code.")
        codes.add(c['code'])
        effects = c.get('effects') or []
        if not effects:
            raise Ch7Error(f"{prefix}: needs at least one effect.")
        for j, e in enumerate(effects):
            e = e or {}
            where = f"{prefix} effect #{j}"
            n = sum(1 for k in ('platform', 'enable', 'disable', 'seal', 'reveal', 'conceal') if e.get(k)) + (1 if e.get('connect') else 0)
            if n != 1:
                raise Ch7Error(f"{where}: needs exactly one of platform, enable, disable, connect, seal, reveal, conceal.")
            for sid in (e.get('reveal'), e.get('conceal')):
                if not sid:
                    continue
                if sid not in sockets:
                    raise Ch7Error(f"{where}: socket '{sid}' is not a door of this level.")
                if not sockets[sid][1].get('concealed'):
                    raise Ch7Error(f"{where}: socket '{sid}' must set \"concealed\": true to be revealed / concealed.")
            if e.get('platform'):
                _r, p = find_platform(level, e['platform'])
                if p is None:
                    raise Ch7Error(f"{where}: platform '{e['platform']}' is not a platform of this level.")
                if p['id'] in driven:
                    raise Ch7Error(f"{where}: platform '{p['id']}' is already drivenBy a power source.")
                stop, stops = int(g(e, 'stop', 0)), len(p.get('stops') or [])
                if stop < 0 or stop >= stops:
                    raise Ch7Error(f"{where}: stop {stop} (platform '{p['id']}' has {stops}).")
            for sid in (e.get('enable'), e.get('disable')):
                if sid and sid not in sockets:
                    raise Ch7Error(f"{where}: socket '{sid}' is not a door of this level.")
            link = e.get('connect') or []
            if link:
                if len(link) != 2 or link[0] == link[1]:
                    raise Ch7Error(f"{where}: connect needs two different Stage sockets.")
                for sid in link:
                    _stage_socket(sockets, sid, where)
                if level.get('zones') and zones.get(sockets[link[0]][0]['roomId']) != zones.get(sockets[link[1]][0]['roomId']):
                    raise Ch7Error(f"{where}: Stage sockets can only link within one zone.")
            if e.get('seal'):
                _stage_socket(sockets, e['seal'], where)
        for j, r in enumerate(c.get('requires') or []):
            r = r or {}
            where = f"{prefix} requires #{j}"
            if sum(1 for k in ('powered', 'active', 'revealed') if r.get(k)) != 1:
                raise Ch7Error(f"{where}: needs exactly one of powered, active, revealed.")
            if r.get('revealed'):
                if r['revealed'] not in sockets:
                    raise Ch7Error(f"{where}: socket '{r['revealed']}' is not a door of this level.")
                if not sockets[r['revealed']][1].get('concealed'):
                    raise Ch7Error(f"{where}: socket '{r['revealed']}' must set \"concealed\": true to be required revealed.")
            if r.get('powered') and r['powered'] not in sockets:
                raise Ch7Error(f"{where}: socket '{r['powered']}' is not a door of this level.")
            if r.get('active') and r['active'] not in sources:
                raise Ch7Error(f"{where}: '{r['active']}' is not a plate, light sensor or item slot of this level.")


def _stage_socket(sockets, sid, where):
    if (sid or '') not in sockets:
        raise Ch7Error(f"{where}: socket '{sid}' is not a door of this level.")
    if kind_of(sockets[sid][1]) != 'stage':
        raise Ch7Error(f"{where}: socket '{sid}' is not a Stage door (kind 'Stage').")


def _validate_spots(level):
    lid = level.get('levelId')
    ids = set()
    for room in level.get('rooms') or []:
        for key in ('items', 'itemSlots'):
            for o in room.get(key) or []:
                if o and o.get('id'):
                    ids.add(o['id'])
    for go in (level.get('cueDesk') or {}).get('go') or []:
        if go and go.get('id'):
            ids.add(go['id'])
    for room in level.get('rooms') or []:
        for i, s in enumerate(room.get('followSpots') or []):
            if not s or not s.get('id'):
                raise Ch7Error(f"Level '{lid}' room '{room['roomId']}' follow spot '#{i}': is missing 'id'.")
            prefix = f"Level '{lid}' room '{room['roomId']}' follow spot '{s['id']}'"
            if s['id'] in ids:
                raise Ch7Error(f"{prefix}: duplicate id (follow spots share the item namespace).")
            ids.add(s['id'])
            if is_scalable(room):
                raise Ch7Error(f"{prefix}: follow spots need a room that cannot scale.")
            aims = s.get('aims') or []
            if not 1 <= len(aims) <= MAX_SPOT_AIMS:
                raise Ch7Error(f"{prefix}: needs 1 to {MAX_SPOT_AIMS} aims (has {len(aims)}).")
            initial = int(g(s, 'initialAim', 0))
            if initial < 0 or initial >= len(aims):
                raise Ch7Error(f"{prefix}: initialAim {initial} (it has {len(aims)} aims).")
            for a in aims:
                if not a or not -89 <= float(g(a, 'pitch', 0.0)) <= 89:
                    raise Ch7Error(f"{prefix}: aim '{(a or {}).get('id')}' pitch must be within [-89, 89] degrees.")
            b = spot_bounds(s)
            if not _inside_room(room, *b):
                raise Ch7Error(f"{prefix}: at {fvec(v3(s.get('position')))} its body must lie inside room '{room['roomId']}'.")
            for other in room.get('itemSlots') or []:
                if other and overlaps(slot_bounds(other), b):
                    raise Ch7Error(f"{prefix}: its body overlaps item slot '{other.get('id')}'.")
            gel = s.get('gelSlot')
            if not gel:
                continue
            slot_room, slot = find_slot(level, gel)
            if slot is None:
                raise Ch7Error(f"{prefix}: gelSlot '{gel}' is not an item slot of this level.")
            if slot_room is not room:
                raise Ch7Error(f"{prefix}: gelSlot '{gel}' must be in room '{room['roomId']}'.")
            if (slot.get('accepts') or {}).get('kind') != 'gel':
                raise Ch7Error(f"{prefix}: gelSlot '{gel}' must accept kind 'gel'.")


def _validate_acts(level, sockets):
    """The chapter 7 part of ValidateActTable / ValidateActStage (acts after the first)."""
    figures = {f.get('socket') for f in level.get('figures') or [] if f and f.get('socket')}
    for i, act in enumerate(level.get('acts') or []):
        if i == 0 or not act:
            continue
        label = f"Act '{act.get('id')}'"
        for s in act.get('sockets') or []:
            if s and s.get('revealed') is not None and s.get('id') in sockets:
                if not sockets[s['id']][1].get('concealed'):
                    raise Ch7Error(f"{label}: socket '{s['id']}' sets revealed but is not a concealed door (\"concealed\": true).")
                if s['id'] in figures:
                    raise Ch7Error(f"{label}: socket '{s['id']}' is revealed by an anamorph figure; an act cannot set its revealed.")
        _validate_act_stage(level, act, label)


def _validate_act_stage(level, act, label):
    slot_of = {i['id']: i.get('slot') or '' for r in level.get('rooms') or [] for i in r.get('items') or [] if i and i.get('id')}
    seen, named = set(), set()
    for a in act.get('items') or []:
        if not a or not a.get('id'):
            raise Ch7Error(f"{label} has an item entry without 'id'.")
        _r, item = find_item(level, a['id'])
        if item is None:
            raise Ch7Error(f"{label}: items names unknown item '{a['id']}'.")
        if item.get('keep'):
            raise Ch7Error(f"{label}: item '{a['id']}' keeps its place across acts (\"keep\": true); an act cannot place it.")
        if a['id'] in seen:
            raise Ch7Error(f"{label}: item '{a['id']}' is listed twice.")
        seen.add(a['id'])
        if not a.get('slot'):
            raise Ch7Error(f"{label}: item '{a['id']}' is missing 'slot' (an act item always starts in a slot).")
        _r, slot = find_slot(level, a['slot'])
        if slot is None:
            raise Ch7Error(f"{label}: item '{a['id']}' names unknown item slot '{a['slot']}'.")
        if not accepts(slot, item.get('kind'), item.get('code')):
            raise Ch7Error(f"{label}: item '{a['id']}': slot '{a['slot']}' does not take it ({accepts_text(slot)}).")
        slot_of[a['id']] = a['slot']
        named.add(a['id'])
    holder = {}
    for iid, slot in slot_of.items():
        if not slot:
            continue
        if slot in holder:
            other = holder[slot]
            first, kept = (iid, other) if iid in named else (other, iid)
            raise Ch7Error(f"{label}: item '{first}' starts in slot '{slot}', which item '{kept}' also starts in this act.")
        holder[slot] = iid
    for r in level.get('rooms') or []:   # a kept item must always have its spare free at an act start
        for i in r.get('items') or []:
            if not i or not i.get('keep') or not i.get('spare') or i['spare'] == i.get('slot'):
                continue
            for a in act.get('items') or []:
                if a and a.get('slot') == i['spare']:
                    raise Ch7Error(f"{label}: item '{a['id']}' starts in slot '{a['slot']}', the spare of kept item '{i['id']}'.")
    seen.clear()
    for a in act.get('platforms') or []:
        if not a or not a.get('id'):
            raise Ch7Error(f"{label} has a platform entry without 'id'.")
        room, p = find_platform(level, a['id'])
        if p is None:
            raise Ch7Error(f"{label}: platforms names unknown platform '{a['id']}'.")
        if a['id'] in seen:
            raise Ch7Error(f"{label}: platform '{a['id']}' is listed twice.")
        seen.add(a['id'])
        stop, stops = int(g(a, 'stop', 0)), len(p.get('stops') or [])
        if stop < 0 or stop >= stops:
            raise Ch7Error(f"{label}: platform '{a['id']}' stop {stop} (it has {stops} stops).")
        if p.get('drivenBy'):
            raise Ch7Error(f"{label}: platform '{a['id']}' is drivenBy '{p['drivenBy']}'; an act cannot set its stop.")
        for b in room.get('snowBuckets') or []:
            if b and b.get('platform') == a['id']:
                raise Ch7Error(f"{label}: platform '{a['id']}' hangs on bucket '{b.get('id')}'; an act cannot set its stop.")
        for pool in room.get('pools') or []:
            if pool and a['id'] in (pool.get('floats') or []):
                raise Ch7Error(f"{label}: platform '{a['id']}' floats in pool '{pool.get('id')}'; an act cannot set its stop (use valves).")
    seen.clear()
    for a in act.get('spots') or []:
        if not a or not a.get('id'):
            raise Ch7Error(f"{label} has a spot entry without 'id'.")
        _r, spot = find_spot(level, a['id'])
        if spot is None:
            raise Ch7Error(f"{label}: spots names unknown follow spot '{a['id']}'.")
        if a['id'] in seen:
            raise Ch7Error(f"{label}: spot '{a['id']}' is listed twice.")
        seen.add(a['id'])
        if not a.get('aim'):
            raise Ch7Error(f"{label}: spot '{a['id']}' is missing 'aim'.")
        if not any(x and x.get('id') == a['aim'] for x in spot.get('aims') or []):
            raise Ch7Error(f"{label}: spot '{a['id']}' names unknown aim '{a['aim']}'.")
