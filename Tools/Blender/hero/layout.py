"""Room H as in Data/Levels/Sandbox_Paper_01.json, in wall-local (u, v, d) terms.

Each wall: u runs left->right as seen from inside, v up, d = depth INTO the wall (positive = behind the collision
plane, away from the room). Collision planes are the box faces of the 8 x 4 x 8 room; nothing here sits more than
3 cm in front of a plane below 3 m (door frame lip: 5 cm inside the 0.15 m frame-collider band only).
"""
from common import V

ROOM = 8.0
H_COLL = 4.0
WALL_TOP = 3.0          # walls are flat (<= 2.5 cm relief) up to here; above, everything may go deep
OPEN = 2.2


class Wall:
    def __init__(self, key, origin, U, OUT):
        self.key, self.o, self.U, self.OUT = key, V(origin), V(U), V(OUT)

    def P(self, u, v, d=0.0):
        return self.o + self.U * u + V((0, 0, v)) + self.OUT * d

    @property
    def inward(self):
        return -self.OUT


WALLS = {
    "N": Wall("N", (-4, 4, 0), (1, 0, 0), (0, 1, 0)),
    "E": Wall("E", (4, 4, 0), (0, -1, 0), (1, 0, 0)),
    "S": Wall("S", (4, -4, 0), (-1, 0, 0), (0, -1, 0)),
    "W": Wall("W", (-4, -4, 0), (0, 1, 0), (-1, 0, 0)),
}
ORDER = ["N", "E", "S", "W"]          # perimeter loop; wall k ends where wall k+1 starts

# corner fold: recessed vertical crease at each corner, half-width along each wall (bottom, top) and apex depth
CORNER_W0, CORNER_W1 = 0.12, 0.30
CORNER_D0, CORNER_D1 = 0.10, 0.34

# doors. kind: band = orange folded reconfigurable band; heavy = charcoal fixed frame.
# band widths: left bottom/top, right bottom/top, head height above the opening at left/right (slanted trapezoid)
DOORS = [
    dict(id="H_01", wall="N", c=2.0, kind="band", state="sealed",
         wl0=0.30, wl1=0.44, wr0=0.58, wr1=0.36, hl=0.60, hr=0.40),
    dict(id="H_02", wall="N", c=6.0, kind="heavy", state="connected", w=0.46, head=0.46),
    dict(id="H_03", wall="W", c=2.0, kind="band", state="offline",
         wl0=0.52, wl1=0.36, wr0=0.30, wr1=0.46, hl=0.38, hr=0.62),
]
BAND_DEPTH = 0.34       # band inner edge recessed this far behind the plane (into the reveal)
WINDOW = dict(wall="E", c=4.0, v0=1.0, v1=2.6, w=3.0, splay=(0.36, 0.30, 0.26, 0.30), depth=0.30)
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


def window_outline():
    w = WINDOW
    sl, sb, sr, st = w["splay"]
    h = w["w"] / 2
    c = w["c"]
    return [(c - h - sl, w["v0"] - sb), (c + h + sr, w["v0"] - sb - 0.06),
            (c + h + sr * 0.8, w["v1"] + st), (c - h - sl * 1.2, w["v1"] + st - 0.05)]


def slit_outline(s):
    u, apex, hw, _ = s
    return [(u, apex), (u + hw, WALL_TOP), (u - hw, WALL_TOP)]


def holes(key):
    out = [door_outline(d) for d in DOORS if d["wall"] == key]
    if WINDOW["wall"] == key:
        out.append(window_outline())
    out += [slit_outline(s) for s in SLITS.get(key, [])]
    return out


# ------------------------------------------------------------------------------------------ room compiler input
BAND_PRESETS = [dict(wl0=0.30, wl1=0.44, wr0=0.58, wr1=0.36, hl=0.60, hr=0.40),
                dict(wl0=0.52, wl1=0.36, wr0=0.30, wr1=0.46, hl=0.38, hr=0.62)]
WALL_OF = {"North": "N", "East": "E", "South": "S", "West": "W"}


def wall_u(wall_key, offset):
    """Data offset (North/South along +X, East/West along +Z, Unity) -> u along our wall (left->right inside)."""
    h = ROOM / 2
    return {"N": h + offset, "S": h - offset, "W": h + offset, "E": h - offset}[wall_key]


def load(level_path, room_id):
    """Replace DOORS / WINDOW / TRAY / SLITS from the level JSON (compiler v1: 8 x 4 x 8 rooms, wall doors only)."""
    import json
    global WINDOW, TRAY
    with open(level_path) as f:
        level = json.load(f)
    room = next(r for r in level["rooms"] if r["roomId"] == room_id)
    s = room["size"]
    if (s["x"], s["y"], s["z"]) != (8.0, 4.0, 8.0) or room.get("rotation", {}).get("allowedAxes"):
        raise ValueError(f"compiler v1 supports non-rotating 8x4x8 rooms only, got {room_id} {s}")
    connected = {c[k] for c in level.get("connections", []) for k in ("a", "b")}
    DOORS.clear()
    bands = 0
    for d in room["doors"]:
        if d["wall"] not in WALL_OF:
            raise ValueError(f"{d['socketId']}: hatches are not supported by compiler v1")
        door = dict(id=d["socketId"].replace("Socket_", ""), socket=d["socketId"], wall=WALL_OF[d["wall"]],
                    c=wall_u(WALL_OF[d["wall"]], d.get("offset", 0.0)),
                    state="connected" if d["socketId"] in connected else
                    ("offline" if d.get("powered", True) is False else "sealed"))
        if d.get("kind", "Fixed") == "Reconfigurable":
            door.update(kind="band", **BAND_PRESETS[bands % 2])
            bands += 1
        else:
            door.update(kind="heavy", w=0.46, head=0.46)
        DOORS.append(door)
    wins = room.get("windows", [])
    if len(wins) > 1:
        raise ValueError("compiler v1: one window per room")
    if wins:
        w = wins[0]
        v0, v1 = w["elevation"], w["elevation"] + w["height"]
        side = 0.42 if w["width"] > 4.0 else 0.36
        WINDOW = dict(wall=WALL_OF[w["wall"]], c=wall_u(WALL_OF[w["wall"]], w.get("offset", 0.0)),
                      v0=v0, v1=v1, w=w["width"],
                      splay=(side, max(0.0, min(0.30, v0 - 0.12)), side * 0.85, max(0.0, min(0.30, WALL_TOP - 0.06 - v1))),
                      depth=0.30)
    else:
        WINDOW = dict(wall=None, c=0, v0=0, v1=0, w=0, splay=(0, 0, 0, 0), depth=0)
    # slits: keep the hand-placed ones that stay clear of every opening (+0.35 m), else none on that wall
    for key in list(SLITS):
        keep = []
        for sl in SLITS[key]:
            u, hw = sl[0], sl[2]
            clear = True
            for poly in [door_outline(d) for d in DOORS if d["wall"] == key] + (
                    [window_outline()] if WINDOW["wall"] == key else []):
                lo, hi = min(p[0] for p in poly), max(p[0] for p in poly)
                if u + hw > lo - 0.35 and u - hw < hi + 0.35:
                    clear = False
            if clear:
                keep.append(sl)
        SLITS[key] = keep
    return level, room
