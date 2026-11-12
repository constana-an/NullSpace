"""Room layout from a level JSON (Data/Levels/*.json), in wall-local (u, v, d) terms.

Each wall: u runs left->right as seen from inside, v up, d = depth INTO the wall (positive = behind the collision
plane, away from the room). Collision planes are the box faces of the room; nothing here sits more than
3 cm in front of a plane below WALL_TOP (door frame lip: 5 cm inside the 0.15 m frame-collider band only).

Compiler v3 supports: non-rotating rooms, height 3.5-8 m, sides 4-16 m (any x by z), wall doors on any wall
(fixed = charcoal frame, reconfigurable = orange band, fold/cut = plain paper reveal), any number of wall windows,
floor hatches (flush ring + short reveal) and ceiling hatches (flush ring + short reveal + bake plug).

When the room has a ceiling hatch, or when the vault space above is blocked by another room, the room gets a flat
paper ceiling (no vault, no skylight shaft) with a ceiling lantern for bake lighting. Otherwise the room gets the
standard folded vault + skylight shaft.

Walls are flat (relief <= 2.5 cm) up to WALL_TOP = height - 1.0 (3.0 for a 4 m room); above, geometry may go
behind the wall planes. The vault / shaft ring heights are shifted up by (height - 4.0) from the hero room's
values. Rotatable rooms (cubes only) compile closed and self-lit (see load).
"""
from common import V

ROOM = 8.0
H_COLL = 4.0
WALL_TOP = 3.0          # walls are flat (<= 2.5 cm relief) up to here; above, everything may go deep
H_SHIFT = 0.0           # height shift: H_COLL - 4.0 (zero for the hero 4 m room)
FLAT_CEILING = False    # True when the room gets a flat ceiling instead of the vault
ROTATABLE = False       # rotatable cube: closed (flat ceiling, no slits / windows), lit only by its own lantern
OPEN = 2.2


class Wall:
    def __init__(self, key, origin, U, OUT, length=8.0):
        self.key, self.o, self.U, self.OUT, self.length = key, V(origin), V(U), V(OUT), length

    def P(self, u, v, d=0.0):
        return self.o + self.U * u + V((0, 0, v)) + self.OUT * d

    @property
    def inward(self):
        return -self.OUT


class Raised:
    """A wall seen from a door whose threshold is `e` metres above the floor (JSON `elevation`): the door builders
    keep working with v = 0 at the threshold."""

    def __init__(self, wall, e):
        self.wall, self.e = wall, e

    def P(self, u, v, d=0.0):
        return self.wall.P(u, v + self.e, d)

    def __getattr__(self, name):
        return getattr(self.wall, name)


RX, RY = 8.0, 8.0       # interior extents along Blender x (= Unity x) and Blender y (= Unity z, North)
WALLS = {}
ORDER = ["N", "E", "S", "W"]          # perimeter loop; wall k ends where wall k+1 starts


def set_size(rx, ry):
    """Room interior rx (x) by ry (North) metres; the walls run left->right as seen from inside."""
    global RX, RY
    RX, RY = float(rx), float(ry)
    hx, hy = RX / 2, RY / 2
    WALLS.clear()
    WALLS.update({
        "N": Wall("N", (-hx, hy, 0), (1, 0, 0), (0, 1, 0), RX),
        "E": Wall("E", (hx, hy, 0), (0, -1, 0), (1, 0, 0), RY),
        "S": Wall("S", (hx, -hy, 0), (-1, 0, 0), (0, -1, 0), RX),
        "W": Wall("W", (-hx, -hy, 0), (0, 1, 0), (-1, 0, 0), RY),
    })


set_size(ROOM, ROOM)

# corner fold: recessed vertical crease at each corner, half-width along each wall (bottom, top) and apex depth
CORNER_W0, CORNER_W1 = 0.12, 0.30
CORNER_D0, CORNER_D1 = 0.10, 0.34

# doors. kind: band = orange folded reconfigurable band; heavy = charcoal fixed frame; plain = fold / cut door
# (chapter 3): opening with a thin paper reveal only.
# band widths: left bottom/top, right bottom/top, head height above the opening at left/right (slanted trapezoid)
DOORS = [
    dict(id="H_01", wall="N", c=2.0, kind="band", state="sealed",
         wl0=0.30, wl1=0.44, wr0=0.58, wr1=0.36, hl=0.60, hr=0.40),
    dict(id="H_02", wall="N", c=6.0, kind="heavy", state="connected", w=0.46, head=0.46),
    dict(id="H_03", wall="W", c=2.0, kind="band", state="offline",
         wl0=0.52, wl1=0.36, wr0=0.30, wr1=0.46, hl=0.38, hr=0.62),
]
PLAIN_W = 0.07          # chapter 3 fold / cut doors: paper reveal width round the opening
BAND_DEPTH = 0.34       # band inner edge recessed this far behind the plane (into the reveal)
WINDOW = dict(wall="E", c=4.0, v0=1.0, v1=2.6, w=3.0, splay=(0.36, 0.30, 0.26, 0.30), depth=0.30)
WINDOWS = [WINDOW]      # compiler v2: any number of wall windows (WINDOW = the first, kept for the hero scripts)
HATCHES = []            # compiler v2: floor hatches, dict(id, socket, kind band|heavy, cx, cy, up)
CEILING_HATCHES = []    # compiler v3: ceiling hatches, dict(id, socket, kind band|heavy|plain, cx, cy, up)
HATCH_RING_W = {"band": 0.3, "heavy": 0.3, "plain": 0.07}   # frame ring width round a 2.2 m hatch opening, by kind
TRAY = dict(wall="W", c=6.0, v=1.6, inner=1.6, rim=0.2, depth=0.6)
BOX = dict(center=(-2.0, 1.5, 0.0), size=1.0)
EXIT = dict(center=(2.6, 1.0, 0.0), size=1.6)

# V slits: u, apex height, top half width, crease depth at top (deep, narrow < 0.5 m)
SLITS = {
    "N": [(4.05, 0.85, 0.17, 0.36)],
    "E": [(1.05, 0.55, 0.19, 0.38), (6.95, 1.1, 0.18, 0.34)],
    "S": [(1.7, 0.35, 0.2, 0.38), (4.1, 1.25, 0.18, 0.34), (6.35, 0.6, 0.2, 0.38)],
    "W": [(4.35, 0.9, 0.17, 0.36)],
}


def door_outline(d):
    """Outer outline of the door's surround on the wall plane (u, v), counter-clockwise from bottom-left."""
    c, h = d["c"], OPEN / 2
    if d["kind"] == "band":
        return [(c - h - d["wl0"], 0.0), (c + h + d["wr0"], 0.0),
                (c + h + d["wr1"], OPEN + d["hr"]), (c - h - d["wl1"], OPEN + d["hl"])]
    w, hd = d["w"], d["head"]
    return [(c - h - w, 0.0), (c + h + w, 0.0), (c + h + w, OPEN + hd), (c - h - w, OPEN + hd)]


def window_outline(w=None):
    w = WINDOW if w is None else w
    sl, sb, sr, st = w["splay"]
    h = w["w"] / 2
    c = w["c"]
    return [(c - h - sl, w["v0"] - sb), (c + h + sr, w["v0"] - sb - 0.06),
            (c + h + sr * 0.8, w["v1"] + st), (c - h - sl * 1.2, w["v1"] + st - 0.05)]


def slit_outline(s):
    u, apex, hw, _ = s
    return [(u, apex), (u + hw, WALL_TOP), (u - hw, WALL_TOP)]


def holes(key):
    out = [[(u, v + d.get("e", 0.0)) for u, v in door_outline(d)] for d in DOORS if d["wall"] == key]
    out += [window_outline(w) for w in WINDOWS if w["wall"] == key]
    out += [slit_outline(s) for s in SLITS.get(key, [])]
    return out


# ------------------------------------------------------------------------------------------ room compiler input
BAND_PRESETS = [dict(wl0=0.30, wl1=0.44, wr0=0.58, wr1=0.36, hl=0.60, hr=0.40),
                dict(wl0=0.52, wl1=0.36, wr0=0.30, wr1=0.46, hl=0.38, hr=0.62)]
WALL_OF = {"North": "N", "East": "E", "South": "S", "West": "W"}
# hand-placed V slits of the 8 m hero walls (u, apex, top half width, crease depth); scaled to other wall lengths
HERO_SLITS = {k: list(v) for k, v in SLITS.items()}
MIN_SIDE, MAX_SIDE = 4.0, 16.0
MIN_HEIGHT, MAX_HEIGHT = 3.5, 8.0
# the vault rises to ~7.9 m above the floor and ~0.8 m outside the wall planes: nothing may sit there
VAULT_TOP, VAULT_OUT = 8.0, 0.9


def wall_u(wall_key, offset):
    """Data offset (North/South along +X, East/West along +Z, Unity) -> u along our wall (left->right inside)."""
    h = WALLS[wall_key].length / 2
    return {"N": h + offset, "S": h - offset, "W": h + offset, "E": h - offset}[wall_key]


def _window_from(w):
    v0, v1 = w["elevation"], w["elevation"] + w["height"]
    side = 0.42 if w["width"] > 4.0 else 0.36
    key = WALL_OF[w["wall"]]
    return dict(wall=key, c=wall_u(key, w.get("offset", 0.0)), v0=v0, v1=v1, w=w["width"],
                splay=(side, max(0.0, min(0.30, v0 - 0.12)), side * 0.85, max(0.0, min(0.30, WALL_TOP - 0.06 - v1))),
                depth=0.30)


def _check_clear_above(level, room):
    """The vault needs the space above the room (to VAULT_TOP + H_SHIFT) and a VAULT_OUT margin around the walls.
    Returns True if clear, False if blocked (instead of raising, so the caller can fall back to a flat ceiling)."""
    p, s = room["position"], room["size"]
    vault_top = VAULT_TOP + H_SHIFT
    lo = (p["x"] - s["x"] / 2 - VAULT_OUT, p["y"] + s["y"], p["z"] - s["z"] / 2 - VAULT_OUT)
    hi = (p["x"] + s["x"] / 2 + VAULT_OUT, p["y"] + vault_top, p["z"] + s["z"] / 2 + VAULT_OUT)
    for o in level["rooms"]:
        if o is room:
            continue
        q, t = o["position"], o["size"]
        olo = (q["x"] - t["x"] / 2, q["y"], q["z"] - t["z"] / 2)
        ohi = (q["x"] + t["x"] / 2, q["y"] + t["y"], q["z"] + t["z"] / 2)
        if all(olo[i] < hi[i] - 1e-3 and ohi[i] > lo[i] + 1e-3 for i in range(3)):
            return False
    return True


def _door_top(d):
    """Highest point of a wall door's surround above the floor (threshold + opening + head; band tab included)."""
    head = max(d["hl"], d["hr"]) + 0.12 if d["kind"] == "band" else d["head"]
    return d.get("e", 0.0) + OPEN + head


def _fit_raised_doors():
    """A raised door (elevation) can reach above WALL_TOP, where a vault room's walls fold back. Raise the flat wall
    band to clear it (up to just under the vault's ring B, 4.2 m + H_SHIFT), and if the head still does not fit, clip
    it (`head_clip`; band doors also drop the corner tab). Rooms without raised doors are untouched."""
    global WALL_TOP
    raised = [d for d in DOORS if d.get("e", 0.0) > 0.0]
    if not raised:
        return
    cap = H_COLL if FLAT_CEILING else min(H_COLL, 4.2 + H_SHIFT) - 0.05
    need = max(_door_top(d) for d in raised) + 0.05
    if need > WALL_TOP:
        WALL_TOP = min(cap, need)
    for d in raised:
        room = WALL_TOP - (d["e"] + OPEN) - 0.03
        if _door_top(d) > WALL_TOP - 0.02:
            d["head_clip"] = max(0.05, room)
            if d["kind"] == "band":
                d["hl"], d["hr"] = min(d["hl"], room), min(d["hr"], room)
            else:
                d["head"] = min(d["head"], room)
                d["w"] = d["w"] if d["kind"] != "plain" else min(d["w"], room)


def load(level_path, room_id):
    """Replace size / DOORS / WINDOWS / HATCHES / CEILING_HATCHES / SLITS from the level JSON.

    Compiler v3 supports: non-rotating rooms, height 3.5-8 m, sides 4-16 m (any x by z), wall doors on any wall,
    any number of wall windows, floor hatches (with plain ring for Fold/Cut kinds), ceiling hatches (flat ceiling
    with ceiling lantern). Rotatable rooms must be cubes; they compile closed (flat ceiling, no slits) and are baked in the shell's own
    space with only their lantern, so the bake turns with the shell. Not supported (raises): heights outside 3.5-8 m."""
    import json
    global WINDOW, TRAY, H_COLL, WALL_TOP, H_SHIFT, FLAT_CEILING, ROTATABLE
    with open(level_path) as f:
        level = json.load(f)
    room = next(r for r in level["rooms"] if r["roomId"] == room_id)
    s = room["size"]
    ROTATABLE = bool(room.get("rotation", {}).get("allowedAxes"))
    if ROTATABLE and not (abs(s["x"] - s["y"]) < 1e-6 and abs(s["x"] - s["z"]) < 1e-6):
        raise ValueError(f"compiler: {room_id} is rotatable but not a cube ({s['x']} x {s['y']} x {s['z']} m)")
    if not (MIN_HEIGHT - 1e-6 <= s["y"] <= MAX_HEIGHT + 1e-6):
        raise ValueError(f"compiler: {room_id} height {s['y']} m; only {MIN_HEIGHT}-{MAX_HEIGHT} m rooms are supported")
    if not (MIN_SIDE <= s["x"] <= MAX_SIDE and MIN_SIDE <= s["z"] <= MAX_SIDE):
        raise ValueError(f"compiler: {room_id} sides {s['x']} x {s['z']} m outside {MIN_SIDE}-{MAX_SIDE} m")
    H_COLL = s["y"]
    WALL_TOP = H_COLL - 1.0
    H_SHIFT = H_COLL - 4.0
    set_size(s["x"], s["z"])
    connected = {c[k] for c in level.get("connections", []) for k in ("a", "b")}
    DOORS.clear()
    HATCHES.clear()
    CEILING_HATCHES.clear()
    bands = 0
    has_ceiling_hatch = False
    for d in room["doors"]:
        state = ("connected" if d["socketId"] in connected else
                 ("offline" if d.get("powered", True) is False else "sealed"))
        raw_kind = d.get("kind", "Fixed")
        kind = "band" if raw_kind == "Reconfigurable" else "heavy"
        # chapter 3: a fold panel / cut line is the door itself (orange marks drawn in the engine); the wall only
        # gets a clean opening with a thin paper reveal. A charcoal frame would read as "fixed door".
        plain_wall = raw_kind in ("Fold", "Cut") and d["wall"] not in ("Floor", "Ceiling")
        plain_hatch = raw_kind in ("Fold", "Cut")
        if d["wall"] == "Ceiling":
            has_ceiling_hatch = True
            hatch_kind = "plain" if plain_hatch else kind
            up = {"North": (0, 1), "South": (0, -1), "East": (1, 0), "West": (-1, 0)}[d.get("up", "North")]
            CEILING_HATCHES.append(dict(id=d["socketId"].replace("Socket_", ""), socket=d["socketId"],
                                        kind=hatch_kind, state=state,
                                        cx=d.get("offset", 0.0), cy=d.get("offsetZ", 0.0), up=up))
            continue
        if d["wall"] == "Floor":
            hatch_kind = "plain" if plain_hatch else kind
            up = {"North": (0, 1), "South": (0, -1), "East": (1, 0), "West": (-1, 0)}[d.get("up", "North")]
            HATCHES.append(dict(id=d["socketId"].replace("Socket_", ""), socket=d["socketId"], kind=hatch_kind,
                                state=state, cx=d.get("offset", 0.0), cy=d.get("offsetZ", 0.0), up=up))
            continue
        key = WALL_OF[d["wall"]]
        door = dict(id=d["socketId"].replace("Socket_", ""), socket=d["socketId"], wall=key,
                    c=wall_u(key, d.get("offset", 0.0)), state=state)
        if d.get("elevation", 0.0):
            door["e"] = float(d["elevation"])   # threshold above the floor
        if plain_wall:
            door.update(kind="plain", w=PLAIN_W, head=PLAIN_W)
        elif kind == "band":
            door.update(kind="band", **BAND_PRESETS[bands % 2])
            bands += 1
        else:
            door.update(kind="heavy", w=0.46, head=0.46)
        DOORS.append(door)
    # Vault or flat ceiling: flat if the room has a ceiling hatch, or if another room sits in the vault space.
    # A flat-ceiling room has flat walls (and its V slits) all the way up to the ceiling.
    # A rotatable cube is always closed: any face may end up as the floor, and it carries its own lamp.
    FLAT_CEILING = ROTATABLE or has_ceiling_hatch or not _check_clear_above(level, room)
    if FLAT_CEILING:
        WALL_TOP = H_COLL
    _fit_raised_doors()
    WINDOWS.clear()
    WINDOWS.extend(_window_from(w) for w in room.get("windows", []))
    WINDOW = WINDOWS[0] if WINDOWS else dict(wall=None, c=0, v0=0, v1=0, w=0, splay=(0, 0, 0, 0), depth=0)
    # slits: the hero's hand-placed ones, scaled along longer / shorter walls; keep those clear of every opening
    for key in ORDER:
        k = WALLS[key].length / ROOM
        keep = []
        for (u, apex, hw, dtop) in HERO_SLITS.get(key, []):
            u = u * k
            clear = 0.6 < u - hw and u + hw < WALLS[key].length - 0.6
            for poly in [door_outline(d) for d in DOORS if d["wall"] == key] + [
                    window_outline(w) for w in WINDOWS if w["wall"] == key]:
                lo, hi = min(p[0] for p in poly), max(p[0] for p in poly)
                if u + hw > lo - 0.35 and u - hw < hi + 0.35:
                    clear = False
            if clear:
                keep.append((u, apex, hw, dtop))
        SLITS[key] = [] if ROTATABLE else keep   # a cube face may become the floor: no deep slits
    return level, room
