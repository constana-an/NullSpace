"""School room layout from a level JSON (chapter 4, School_v1). Pure Python (no bpy): walls, wall openings, floor /
ceiling holes, windows, fixtures of one room, in Blender room-local terms.

Coordinates: Blender x = Unity x, Blender y = Unity z (North), Blender z = Unity y (up). Room-local, origin = floor
centre (the room pivot). Each wall: u runs left -> right as seen from inside, v up from the floor, OUT points out of
the room (same convention as hero/layout.py, which this replaces because that one caps rooms at 16 m).
"""
import json
import os
import math

OPEN = 2.2
WALL_OF = {"North": "N", "East": "E", "South": "S", "West": "W"}
ORDER = ["N", "E", "S", "W"]
# open gallery rooms (v0.3 section 11): their tall bays are drawn WITHOUT glass (parapet + coping + columns)
GALLERIES = {"Room_G1", "Room_G2", "Room_G3", "Room_G4", "Room_G5", "Room_N3G", "Room_BR3"}
# classrooms whose corridor-side high window is a clear window (v0.3 section 11); the others are frosted
CLEAR_HIGH = {"Room_503", "Room_304"}


def add(a, b):
    return (a[0] + b[0], a[1] + b[1], a[2] + b[2])


def mul(a, k):
    return (a[0] * k, a[1] * k, a[2] * k)


class Wall:
    def __init__(self, key, origin, U, OUT, length):
        self.key, self.o, self.U, self.OUT, self.length = key, origin, U, OUT, length

    def P(self, u, v, d=0.0):
        """Point at u along, v up, d OUT of the interior face."""
        return add(add(add(self.o, mul(self.U, u)), (0.0, 0.0, v)), mul(self.OUT, d))


def walls_for(rx, ry):
    hx, hy = rx / 2, ry / 2
    return {
        "N": Wall("N", (-hx, hy, 0.0), (1.0, 0.0, 0.0), (0.0, 1.0, 0.0), rx),
        "E": Wall("E", (hx, hy, 0.0), (0.0, -1.0, 0.0), (1.0, 0.0, 0.0), ry),
        "S": Wall("S", (hx, -hy, 0.0), (-1.0, 0.0, 0.0), (0.0, -1.0, 0.0), rx),
        "W": Wall("W", (-hx, -hy, 0.0), (0.0, 1.0, 0.0), (-1.0, 0.0, 0.0), ry),
    }


def wall_u(walls, key, offset):
    """Data offset (North / South along +X, East / West along +Z, Unity) -> u along our wall."""
    h = walls[key].length / 2
    return {"N": h + offset, "S": h - offset, "W": h + offset, "E": h - offset}[key]


class Room:
    """One room of the level: geometry inputs for the school compiler."""

    def __init__(self, level, room):
        self.level, self.room = level, room
        self.id = room["roomId"]
        s = room["size"]
        self.rx, self.ry, self.H = float(s["x"]), float(s["z"]), float(s["y"])
        self.hx, self.hy = self.rx / 2, self.ry / 2
        self.t = float(room.get("wallThickness", 0.25))
        p = room["position"]
        self.pos = (float(p["x"]), float(p["z"]), float(p["y"]))   # Blender world
        self.rot = bool(room.get("rotation", {}).get("allowedAxes"))
        g = room.get("gravity") or {"x": 0.0, "y": -1.0, "z": 0.0}
        self.gravity = (float(g.get("x", 0.0)), float(g.get("z", 0.0)), float(g.get("y", 0.0)))   # Blender axes
        self.side_gravity = abs(self.gravity[2]) < 0.5
        self.gallery = self.id in GALLERIES
        self.visual_only = []      # boxes of furniture parts that may stand outside their collision block (legs)
        self.walls = walls_for(self.rx, self.ry)
        self.wall_holes = {k: [] for k in ORDER}    # dict(u0, u1, v0, v1, kind, ...)
        self.floor_holes, self.ceil_holes = [], []  # dict(x0, x1, y0, y1, kind, socket)
        self.openings = []                          # (socketId, centre (Blender, room-local), inward normal)
        for d in room["doors"]:
            w = d.get("width", OPEN)
            h = d.get("height", OPEN)
            if d["wall"] in ("Floor", "Ceiling"):
                cx, cy = float(d.get("offset", 0.0)), float(d.get("offsetZ", 0.0))
                hole = dict(x0=cx - w / 2, x1=cx + w / 2, y0=cy - w / 2, y1=cy + w / 2, kind="hatch",
                            door=d.get("kind", "Fixed"), socket=d["socketId"])
                if d["wall"] == "Floor":
                    self.floor_holes.append(hole)
                    self.openings.append((d["socketId"], (cx, cy, 0.0), (0.0, 0.0, 1.0)))
                else:
                    self.ceil_holes.append(hole)
                    self.openings.append((d["socketId"], (cx, cy, self.H), (0.0, 0.0, -1.0)))
                continue
            key = WALL_OF[d["wall"]]
            c = wall_u(self.walls, key, float(d.get("offset", 0.0)))
            e = float(d.get("elevation", 0.0))
            self.wall_holes[key].append(dict(u0=c - w / 2, u1=c + w / 2, v0=e, v1=e + h, kind="door",
                                             door=d.get("kind", "Fixed"), socket=d["socketId"]))
            wl = self.walls[key]
            self.openings.append((d["socketId"], wl.P(c, e + h / 2, 0.0), mul(wl.OUT, -1.0)))
        for i, wd in enumerate(room.get("windows", [])):
            key = WALL_OF[wd["wall"]]
            c = wall_u(self.walls, key, float(wd.get("offset", 0.0)))
            v0 = float(wd["elevation"])
            v1 = v0 + float(wd["height"])
            look = "glazed"
            if self.gallery and wd["height"] >= 2.0 and wd["width"] >= 4.0:
                look = "open"          # gallery bay: parapet + coping + columns, no glass drawn
            elif (not self.gallery and key == "N" and v0 >= 2.0 and self.id not in CLEAR_HIGH):
                look = "frosted"       # blind high window on the corridor side
            self.wall_holes[key].append(dict(u0=c - wd["width"] / 2, u1=c + wd["width"] / 2, v0=v0, v1=v1,
                                             kind="window", look=look, name=window_name(wd)))
        for a in room.get("apertures", []):
            sz = float(a.get("size", 0.6))
            side = a["wall"]
            if side in ("Floor", "Ceiling"):
                cx, cy = float(a.get("offset", 0.0)), float(a.get("offsetZ", 0.0))
                hole = dict(x0=cx - sz / 2, x1=cx + sz / 2, y0=cy - sz / 2, y1=cy + sz / 2, kind="aperture", socket=a["id"])
                (self.floor_holes if side == "Floor" else self.ceil_holes).append(hole)
            else:
                key = WALL_OF[side]
                u = wall_u(self.walls, key, float(a.get("offset", 0.0)))
                v = float(a.get("elevation", self.H / 2))
                self.wall_holes[key].append(dict(u0=u - sz / 2, u1=u + sz / 2, v0=v - sz / 2, v1=v + sz / 2,
                                                 kind="aperture", socket=a["id"]))
        self.fixtures = room.get("fixtures", [])
        self.label_zones = {k: [] for k in ORDER}   # dict(u0, u1, v0, v1, name): Unity's nameplates, signs, lamp rows
        self.floor_no = floor_number(self.pos[2])

    def load_labels(self, path):
        """Label boxes exported by Unity (SchoolObjects.ExportLabels, world Unity axes) -> zones on this room's walls.
        Not hashed: they follow from the level JSON. The turning cube has none (its labels turn with it)."""
        if self.rot or not os.path.exists(path):
            return 0
        with open(path, encoding="utf-8") as f:
            rows = [r for r in json.load(f)["labels"] if r["room"] == self.id]
        n = 0
        for r in rows:
            lo = (r["min"][0] - self.pos[0], r["min"][2] - self.pos[1], r["min"][1] - self.pos[2])
            hi = (r["max"][0] - self.pos[0], r["max"][2] - self.pos[1], r["max"][1] - self.pos[2])
            c = tuple((a + b) / 2 for a, b in zip(lo, hi))
            half = tuple((b - a) / 2 for a, b in zip(lo, hi))
            for key in ORDER:
                w = self.walls[key]
                rel = tuple(c[i] - w.o[i] for i in range(3))
                d_in = -sum(rel[i] * w.OUT[i] for i in range(3))
                u = sum(rel[i] * w.U[i] for i in range(3))
                hu = sum(abs(w.U[i]) * half[i] for i in range(3))
                if -0.08 < d_in < 0.2 and -hu < u < w.length + hu:
                    self.label_zones[key].append(dict(u0=u - hu, u1=u + hu, v0=lo[2], v1=hi[2], name=r["name"]))
                    n += 1
        return n

    def holes_uv(self, key):
        return [(h["u0"], h["u1"], h["v0"], h["v1"]) for h in self.wall_holes[key]]

    def world(self, p):
        return add(self.pos, p)


def window_name(wd):
    """= GreyboxRoomSolver window prefix: Window_<Wall>_<offset:0.##>."""
    off = float(wd.get("offset", 0.0))
    s = f"{off:.2f}".rstrip("0").rstrip(".")
    if s in ("-0", ""):
        s = "0"
    return f"Window_{wd['wall']}_{s}"


def floor_number(y):
    """1-based storey from the floor height (4 m storeys; the 5th floor sits at 16 m)."""
    return max(1, min(5, int(math.floor(y / 4.0 + 0.25)) + 1))


def load(level_path, room_id):
    with open(level_path, encoding="utf-8") as f:
        level = json.load(f)
    rooms = [r for r in level["rooms"] if r["roomId"] == room_id]
    if not rooms:
        raise ValueError(f"{level_path}: no room {room_id}")
    return level, Room(level, rooms[0])
