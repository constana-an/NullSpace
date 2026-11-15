"""ZoneContext: what a zone module may do to Level_C4_School, and the check that it did nothing else.

A zone module (zone_a.py ... zone_d.py) defines

    ZONE = 'A'                # its zone id
    STUBBED = True            # the authored initial state still contains solved-state stubs (tracer: "pending")
    SOLVED = {...}            # the zone's solved configuration, for trace_c4_school.py (format below)
    PREVIEW = {...}           # optional, only meaningful while STUBBED: the intended initial state, for a what-if row
    def apply(z): ...         # z = ZoneContext; adds / changes the zone's free content

SOLVED / PREVIEW format (all keys optional; ids are full JSON ids):
    'links':   [(socketA, socketB), ...]   CONNECT / FOLD pairs present (replacing the sockets' authored partners)
    'unlinks': [socket, ...]               sockets with no CONNECT / FOLD partner
    'cuts':    [(socketA, socketB), ...]   cut pairs that are cut
    'poses':   {'Room_LT': 0 | ['X+', 'Z+']}   rotatable-room pose: pose24 index or turns applied from identity
    'boxes':   {'Box_X': None | ('Room_304', (x, y, z))}   box gone from the light's way / at a room-local bottom centre;
                                                          a box not named keeps its authored position

The main generator builds the interface (room boxes, cross-zone doors, trunk openings, sun, checkpoints, zone order)
and the generic building (classroom doorways, shaft doors and links, toilets, bridge); zone modules run after it, in
zone order, and may only add to or change their own zone's rooms. `check_zone` enforces this after every module.
"""
import copy

from .common import S, RID, Level, door, window, V, R


class ZoneError(Exception):
    pass


class ZoneContext:
    """API for one zone module. Room arguments are short ids ('502'); socket arguments are full ids."""

    def __init__(self, level: Level, zone: str, zone_rooms: dict, trunk: dict):
        self.L = level
        self.zone = zone
        self._zone_rooms = zone_rooms          # zone id -> list of short ids (shared with the generator)
        self.tr = trunk                        # trunk points (world, numpy) from gen_c4_school.trunk()

    # ---------------- lookup
    @property
    def rooms(self):
        """Short ids of this zone's rooms."""
        return list(self._zone_rooms[self.zone])

    def room(self, short):
        """The room dict (JSON shape) of one of this zone's rooms."""
        if short not in self._zone_rooms[self.zone]:
            raise ZoneError(f'zone {self.zone}: room {short} is not in this zone')
        return self.L.rooms[short]

    def door_of(self, sid):
        """The door dict of a socket in this zone."""
        short = self.L.room_of_socket(sid)
        return next(d for d in self.room(short)['doors'] if d['socketId'] == sid)

    # ---------------- doors
    def add_door(self, short, d):
        """Append a door dict (use common.door(...)) to one of this zone's rooms; returns its socket id."""
        self.room(short)
        return self.L.add_door(short, d)

    def doorway(self, ra, wa, oa, rb, wb, ob, tag_a='o', tag_b='o', **extra):
        """Always-open doorway (cuts pair, open: true) between two touching rooms of this zone."""
        self.room(ra), self.room(rb)
        return self.L.doorway(ra, wa, oa, rb, wb, ob, tag_a, tag_b, **extra)

    def fixed_pair(self, ra, wa, oa, rb, wb, ob, tag_a, tag_b, connect=True, extra_a=None, extra_b=None):
        """Two Fixed doors (sockets Socket_<ra>_<tag_a>, Socket_<rb>_<tag_b>), linked unless connect=False."""
        self.room(ra), self.room(rb)
        return self.L.fixed_pair(ra, wa, oa, rb, wb, ob, tag_a, tag_b, connect, extra_a, extra_b)

    def link(self, a, b):
        """Initial connection (Fixed / Reconfigurable / Fold pair) between two sockets of this zone."""
        self.door_of(a), self.door_of(b)
        self.L.link(a, b)

    def unlink(self, sid):
        """Remove the initial connection of a socket of this zone (no-op if it has none)."""
        self.door_of(sid)
        self.L.connections = [c for c in self.L.connections if sid not in (c['a'], c['b'])]

    def cut(self, a, b, open=False):
        """Cut pair between two sockets of this zone (open=True: always-open doorway)."""
        self.door_of(a), self.door_of(b)
        self.L.cuts.append({'a': a, 'b': b, 'open': True} if open else {'a': a, 'b': b})

    def remove_door(self, sid):
        """Remove a door of this zone with its connection / cut entries (the partner door stays)."""
        short = self.L.room_of_socket(sid)
        self.room(short)['doors'] = [d for d in self.L.rooms[short]['doors'] if d['socketId'] != sid]
        self.L.connections = [c for c in self.L.connections if sid not in (c['a'], c['b'])]
        self.L.cuts = [c for c in self.L.cuts if sid not in (c['a'], c['b'])]

    def lock(self, short, tag='n'):
        """Turn a generic doorway (Socket_<short>_<tag> and its open-cut partner) into a sealed, unlinked Fixed pair, in
        place (same position in the doors lists): the 'locked door' of a classroom."""
        sid = S(short, tag)
        entry = next((c for c in self.L.cuts if c.get('open') and sid in (c['a'], c['b'])), None)
        if entry is None:
            raise ZoneError(f'zone {self.zone}: {sid} is not an open doorway')
        for s in (entry['a'], entry['b']):
            self.door_of(s)['kind'] = 'Fixed'
        self.L.cuts.remove(entry)

    # ---------------- other content
    def window(self, short, wall, offset, elevation, width, height):
        self.room(short)['windows'].append(window(wall, offset, elevation, width, height))

    def fixture(self, short, f):
        """Append a fixture dict (Block, Tray, Plate, Sensor, ... as in LevelLayout) to one of this zone's rooms."""
        self.room(short)['fixtures'].append(f)

    def box(self, box_id, short, position, size=1.0):
        """A box (level `objects`) at a room-local bottom centre."""
        self.room(short)
        self.L.objects.append({'id': box_id, 'type': 'Box', 'roomId': RID(short), 'position': V(*position),
                               'size': R(size)})

    def sign(self, s):
        """A level `signs` entry; its roomId must be one of this zone's rooms."""
        self.room(s['roomId'][len('Room_'):])
        self.L.signs.append(s)

    def hint(self, on, show):
        self.L.hints.append({'on': on, 'show': show})

    def initial_turns(self, short, turns):
        """Authored start pose of a rotatable room of this zone: rotation.initialTurns (e.g. ['X+', 'Z+'])."""
        rot = self.room(short).get('rotation')
        if not rot:
            raise ZoneError(f'zone {self.zone}: room {short} is not rotatable')
        rot['initialTurns'] = list(turns)

    def add_room(self, short, pos, size, **kw):
        """A new room of this zone (appended to the room list and the zone). Must not overlap any room (self-check)."""
        if short in self.L.rooms:
            raise ZoneError(f'zone {self.zone}: room {short} already exists')
        r = self.L.room(short, pos, size, **kw)
        self._zone_rooms[self.zone].append(short)
        return r


# Room keys a zone module may not change (rotation is checked without initialTurns).
PROTECTED_ROOM_KEYS = ('roomId', 'position', 'size', 'wallThickness', 'ceiling', 'gravity', 'apertures')


def snapshot(level):
    return copy.deepcopy(dict(rooms=level.rooms, order=level.order, connections=level.connections, cuts=level.cuts,
                              objects=level.objects, signs=level.signs, hints=level.hints))


def check_zone(before, level, zone, zone_rooms, interface_sockets, interface_fixtures):
    """Errors (list of str) if the module of `zone` changed anything outside its own zone or any interface value."""
    errs = []
    own = set(zone_rooms[zone])
    socket_room = {d['socketId']: s for s, r in level.rooms.items() for d in r['doors']}
    old_socket_room = {d['socketId']: s for s, r in before['rooms'].items() for d in r['doors']}

    def tag(msg):
        errs.append(f'zone {zone} module: {msg}')

    if level.order[:len(before['order'])] != before['order']:
        tag('reordered or removed rooms')
    for short in level.order[len(before['order']):]:
        if short not in own:
            tag(f'added room {short} outside the zone')
    for short, old in before['rooms'].items():
        new = level.rooms.get(short)
        if short not in own:
            if new != old:
                tag(f'changed room {short}, which is not in zone {zone}')
            continue
        for k in PROTECTED_ROOM_KEYS:
            if new.get(k) != old.get(k):
                tag(f'changed interface value {short}.{k}')
        ro, rn = dict(old.get('rotation') or {}), dict(new.get('rotation') or {})
        ro.pop('initialTurns', None), rn.pop('initialTurns', None)
        if ro != rn:
            tag(f'changed interface value {short}.rotation (only initialTurns is free)')
        old_fx = {f['id']: f for f in old['fixtures'] if f.get('id') in interface_fixtures}
        new_fx = {f['id']: f for f in new['fixtures'] if f.get('id') in interface_fixtures}
        if old_fx != new_fx:
            tag(f'changed interface fixture(s) {sorted(old_fx)} in {short}')
    for sid in interface_sockets:
        short = old_socket_room[sid]
        o = next(d for d in before['rooms'][short]['doors'] if d['socketId'] == sid)
        n = next((d for d in level.rooms[short]['doors'] if d['socketId'] == sid), None)
        if n != o:
            tag(f'changed or removed interface door {sid}')

    def own_pair(c):
        return all(socket_room.get(s, old_socket_room.get(s)) in own for s in (c['a'], c['b']))

    for key in ('connections', 'cuts'):
        old, new = before[key], getattr(level, key)
        for c in old:
            if c not in new and not own_pair(c):
                tag(f'removed {key[:-1]} {c["a"]} / {c["b"]}, which is not inside the zone')
        for c in new:
            if c not in old and not own_pair(c):
                tag(f'added {key[:-1]} {c["a"]} / {c["b"]}, which is not inside the zone')
    for key in ('objects', 'signs'):
        old, new = before[key], getattr(level, key)
        if new[:len(old)] != old:
            tag(f'changed existing {key}')
        for item in new[len(old):]:
            if item.get('roomId', '')[len('Room_'):] not in own:
                tag(f'added {key[:-1]} {item.get("id", "")} outside the zone')
    if level.hints[:len(before['hints'])] != before['hints']:
        tag('changed existing hints')
    return errs


__all__ = ['ZoneContext', 'ZoneError', 'snapshot', 'check_zone', 'S', 'RID', 'door', 'window', 'V', 'R']
