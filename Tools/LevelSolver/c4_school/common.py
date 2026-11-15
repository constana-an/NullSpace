"""Building constants and JSON helpers shared by gen_c4_school.py and the zone modules (zone_*.py).

Coordinates (CLAUDE.md conventions): x = east along the block, z = north, y = up; a room's position is its floor-top
centre; wall thickness T = 0.25 except the cube. Storey k (1..5) has its floor top at Y(k) = 4 (k-1); storeys 1-4 are
3.5 m high, storey 5 is 4.0 m high. Short room ids ('502', 'G4', 'LT') are written to the JSON as 'Room_<short>'.
"""

T = 0.25                    # wall / slab thickness
PITCH = 4.0                 # storey pitch
H = 3.5                     # interior height, storeys 1-4
H5 = 4.0                    # interior height, storey 5 (top floor: room for the one-way ledge door and a longer beam)
BAY = 8.5                   # classroom pitch (8 m interior + 2 walls)
CLASS = 8.0                 # classroom interior width / depth
BAYS = [0.0, 8.5, 17.0, 25.5]   # classroom centres x (bay 0 .. bay 3)
BLOCK_W, BLOCK_E = -4.25, 29.75  # outer x extent of the south block (bays 0-3)
GAL_Z, GAL_D = 6.0, 3.0     # gallery (外廊) centre z and interior depth: outer z [4.25, 7.75]
GAL_X = (BLOCK_W + BLOCK_E) / 2  # gallery centre x (G1..G5)
CORE_X = -6.5               # west core (shaft + anterooms) centre x: outer x [-8.75, -4.25]
SUN = (0.5, -1.0, 0.5)      # afternoon sun: per metre of drop the light goes 0.5 m east and 0.5 m north
CLASS_DOOR_X = -2.5         # classroom north-wall doorway (local x): front door by the blackboard
HIGH_WIN = (2.0, 2.4)       # classroom corridor-side high window (offset, width); sill 2.2
ROOM_PREFIX = 'Room_'


def Y(storey):
    return PITCH * (storey - 1)


def HT(storey):
    return H5 if storey == 5 else H


def V(x=0.0, y=0.0, z=0.0):
    return {'x': round(float(x), 6), 'y': round(float(y), 6), 'z': round(float(z), 6)}


def R(v):
    return round(float(v), 6)


def door(sid, wall, offset=0.0, kind='Fixed', **extra):
    """A door dict in JSON key order: socketId, wall, offset (omitted when 0), kind, extras (floats rounded)."""
    d = {'socketId': sid, 'wall': wall}
    if offset:
        d['offset'] = R(offset)
    d['kind'] = kind
    for k, v in extra.items():
        d[k] = R(v) if isinstance(v, float) else v
    return d


def window(wall, offset, elevation, width, height):
    return {'wall': wall, 'offset': R(offset), 'elevation': R(elevation), 'width': R(width), 'height': R(height)}


def S(room, tag):
    """Socket id: S('502', 'fH') -> 'Socket_502_fH'."""
    return f'Socket_{room}_{tag}'


def RID(short):
    return ROOM_PREFIX + short


def short_of(room_id):
    return room_id[len(ROOM_PREFIX):] if room_id.startswith(ROOM_PREFIX) else room_id


def split_window(wall_len, center, width, avoid, gap=0.25):
    """Pieces of a window (centre, width) on a wall, cut around door spans `avoid` [(lo, hi)] (frames included)."""
    lo, hi = center - width / 2, center + width / 2
    pieces = [(lo, hi)]
    for a, b in avoid:
        nxt = []
        for p, q in pieces:
            if b + gap <= p or a - gap >= q:
                nxt.append((p, q))
                continue
            if a - gap - 0.1 > p + 0.6:
                nxt.append((p, a - gap - 0.1))
            if b + gap + 0.1 < q - 0.6:
                nxt.append((b + gap + 0.1, q))
        pieces = nxt
    return [((p + q) / 2, q - p) for p, q in pieces]


class Level:
    """The level under construction: rooms (by short id, in creation order), connections, cuts, objects, signs, hints."""
    def __init__(self):
        self.rooms = {}
        self.order = []
        self.connections = []
        self.cuts = []
        self.objects = []
        self.signs = []
        self.hints = []

    def room(self, short, pos, size, *, t=T, ceiling=True, gravity=None, rotation=None):
        r = {'roomId': RID(short), 'position': V(*pos), 'size': V(*size), 'wallThickness': t, 'ceiling': ceiling}
        if gravity:
            r['gravity'] = V(*gravity)
        if rotation:
            r['rotation'] = rotation
        r['doors'] = []
        r['windows'] = []
        r['apertures'] = []
        r['fixtures'] = []
        self.rooms[short] = r
        self.order.append(short)
        return r

    def add_door(self, short, d):
        self.rooms[short]['doors'].append(d)
        return d['socketId']

    def link(self, a, b):
        self.connections.append({'a': a, 'b': b})

    def doorway(self, ra, wa, oa, rb, wb, ob, tag_a='o', tag_b='o', **extra):
        """X1 always-open doorway between two touching rooms of one zone (a cuts pair with open:true)."""
        a = self.add_door(ra, door(S(ra, tag_a), wa, oa, 'Cut', **extra))
        b = self.add_door(rb, door(S(rb, tag_b), wb, ob, 'Cut', **extra))
        self.cuts.append({'a': a, 'b': b, 'open': True})
        return a, b

    def fixed_pair(self, ra, wa, oa, rb, wb, ob, tag_a, tag_b, connect=True, extra_a=None, extra_b=None):
        a = self.add_door(ra, door(S(ra, tag_a), wa, oa, 'Fixed', **(extra_a or {})))
        b = self.add_door(rb, door(S(rb, tag_b), wb, ob, 'Fixed', **(extra_b or {})))
        if connect:
            self.link(a, b)
        return a, b

    def room_of_socket(self, sid):
        for short in self.order:
            if any(d['socketId'] == sid for d in self.rooms[short]['doors']):
                return short
        raise KeyError(f'unknown socket {sid}')

    def dump(self):
        out = []
        for short in self.order:
            r = dict(self.rooms[short])
            for k in ('windows', 'apertures', 'fixtures'):
                if not r[k]:
                    del r[k]
            out.append(r)
        return out
