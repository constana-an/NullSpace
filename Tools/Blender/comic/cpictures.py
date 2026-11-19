"""Framed pictures that name rooms (chapter 3 polish, 2026-11-19 playtest: "T1 and A1 both hang the same desert picture";
the picture should be how a player recognises a room they keep coming back to).

The rooms are listed in Assets/_Project/Data/Styles/ComicPictures.json ({levelId, roomId, picture}); every picture
appears once in the chapter (checked). Rooms not listed hang no picture (a picture on the wall = a room you will be back
in); a rotating cube that is not listed keeps the old desert poster (its one wall landmark after a turn).

Same frame and comic drawing as the desert poster (cprops.poster): a navy frame 1.3 x 1.0 m, flat fills, at most ~2 cm
proud of the wall (cube faces carry only flat things). Every shape is convex (the FBX is triangulated by Unity).
New colours are added to the palette here (not in cpalette.py, whose text is part of the exterior hash) with outline ids
borrowed from keys that never touch them; neighbouring regions inside a picture have different ids, so the comic edge
pass inks between them.
"""
import json
import math
import os

from mathutils import Vector

import cgeom as G
import cpalette as P

V = Vector

HERE = os.path.dirname(os.path.abspath(__file__))
TABLE = os.path.join(HERE, "..", "..", "..", "Assets/_Project/Data/Styles/ComicPictures.json")

# new colours: (hex, outline id borrowed from)
_NEW = {
    "pic_night": ("#34407A", "poster_sky"),
    "pic_dusk": ("#F6B98A", "poster_sky"),
    "pic_pale": ("#F7EBB8", "poster_sky"),
    "pic_rain": ("#8FA7C9", "poster_sky"),
    "pic_sea": ("#3F8FB8", "poster_ground"),
    "pic_grass": ("#7DB85A", "poster_ground"),
    "pic_sea_b": ("#2F6F9A", "crate"),
    "pic_white": ("#FBF5E4", "clock_face"),
    "pic_grey": ("#9AA0B4", "vent"),
    "pic_brown": ("#8E5A2E", "crate_band"),
    "pic_green": ("#4E8A3E", "leaves"),
    "pic_pink": ("#E98FA8", "pot"),
    "pic_purple": ("#7E6CB6", "pipe"),
    "pic_navy": ("#27406F", "frame"),
}
for _k, (_hex, _like) in _NEW.items():
    P.PAL[_k] = _hex
    P.ID[_k] = P.ID[_like]

W, H = 1.3, 1.0                 # frame (same as the desert poster)
IW, IH = W - 0.14, H - 0.14     # picture inside the frame
D0 = 0.004
DEPTH = (0.015, 0.0163, 0.0176, 0.0188, 0.0199)   # background, shapes, details, top details, topmost (m into the room)


def load_table():
    with open(TABLE, encoding="utf-8") as f:
        rows = json.load(f)["pictures"]
    seen = {}
    for r in rows:
        name = r["picture"]
        if name not in PICTURES:
            raise ValueError(f"ComicPictures.json: {r['levelId']}/{r['roomId']}: unknown picture '{name}' ({', '.join(sorted(PICTURES))})")
        if name in seen:
            raise ValueError(f"ComicPictures.json: picture '{name}' used twice ({seen[name]} and {r['levelId']}/{r['roomId']}): one per chapter")
        seen[name] = f"{r['levelId']}/{r['roomId']}"
    return rows


def picture_for(level_id, room_id):
    for r in load_table():
        if r["levelId"] == level_id and r["roomId"] == room_id:
            return r["picture"]
    return None


class Canvas:
    """Picture space: x, y in [-0.5, 0.5] across the inside of the frame (y up), layer = DEPTH index."""

    def __init__(self, buf, sp, u, vc):
        self.buf, self.sp, self.u, self.vc = buf, sp, u, vc
        self.n = -sp.wall.OUT

    def p(self, x, y, layer):
        return self.sp.P(self.u + x * IW, self.vc + y * IH, DEPTH[layer])

    def poly(self, pts, key, layer=1):
        self.buf.poly([self.p(x, y, layer) for (x, y) in pts], key, self.n)

    def rect(self, x0, y0, x1, y1, key, layer=1):
        self.poly([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], key, layer)

    def ellipse(self, cx, cy, rx, ry, key, layer=1, segments=28, a0=0.0, a1=2 * math.pi):
        """A filled ellipse (rx, ry in picture units of the width / height); a0..a1 < 2 pi = a convex sector."""
        full = abs(a1 - a0 - 2 * math.pi) < 1e-6
        pts = []
        n = segments if full else max(3, int(segments * (a1 - a0) / (2 * math.pi)) + 1)
        for i in range(n if full else n + 1):
            a = a0 + (a1 - a0) * i / (n if full else n)
            pts.append((cx + math.cos(a) * rx, cy + math.sin(a) * ry))
        if not full:
            pts.append((cx, cy))
        self.poly(pts, key, layer)

    def circle(self, cx, cy, r, key, layer=1, segments=28):
        """A round disc: r in picture-width units (the y radius is scaled to stay round on the 1.16 x 0.86 picture)."""
        self.ellipse(cx, cy, r, r * IW / IH, key, layer, segments)

    def line(self, x0, y0, x1, y1, width, key, layer=2):
        """A straight stroke `width` wide (picture-width units)."""
        ax, ay, bx, by = x0 * IW, y0 * IH, x1 * IW, y1 * IH
        d = math.hypot(bx - ax, by - ay)
        if d < 1e-6:
            return
        nx, ny = -(by - ay) / d * width * IW / 2, (bx - ax) / d * width * IW / 2
        self.poly([((ax + nx) / IW, (ay + ny) / IH), ((bx + nx) / IW, (by + ny) / IH),
                   ((bx - nx) / IW, (by - ny) / IH), ((ax - nx) / IW, (ay - ny) / IH)], key, layer)

    def sky(self, key, horizon=-0.5, ground=None):
        self.rect(-0.5, horizon, 0.5, 0.5, key, 0)
        if ground:
            self.rect(-0.5, -0.5, 0.5, horizon, ground, 0)


def frame(buf, sp, u, vc):
    from cprops import _wall_rot
    G.box(buf, sp.P(u, vc, D0 + 0.004), (W, 0.008, H), "frame", rot=_wall_rot(sp), skip=("+y",))


# ------------------------------------------------------------------------------------------------ the pictures

def windmill(c):
    c.sky("poster_sky", -0.18, "pic_grass")
    c.ellipse(0.0, -0.18, 0.5, 0.14, "pic_green", 1, a0=0, a1=math.pi)        # hill
    c.circle(0.36, 0.3, 0.07, "poster_sun", 1)
    c.poly([(-0.22, -0.2), (0.02, -0.2), (-0.03, 0.12), (-0.17, 0.12)], "pic_white", 2)   # tower
    c.poly([(-0.2, 0.12), (0.0, 0.12), (-0.1, 0.22)], "pic_brown", 2)                # cap
    for a in (35, 125, 215, 305):                                                     # four sails
        r = math.radians(a)
        c.line(-0.1, 0.17, -0.1 + math.cos(r) * 0.22, 0.17 + math.sin(r) * 0.22 * IW / IH, 0.05, "pic_navy", 3)
    c.circle(-0.1, 0.17, 0.02, "pic_brown", 4, segments=10)                            # hub
    c.rect(-0.12, -0.2, -0.07, -0.08, "pic_brown", 3)                                  # door


def balloon(c):
    c.sky("pic_dusk")
    c.ellipse(-0.3, -0.3, 0.16, 0.06, "pic_white", 1)                                 # clouds
    c.ellipse(0.32, 0.32, 0.12, 0.05, "pic_white", 1)
    # envelope: three vertical stripes inside an ellipse (orange / yellow / orange)
    cx, cy, rx, ry = 0.0, 0.12, 0.2, 0.3
    c.ellipse(cx, cy, rx, ry, "poster_mesa", 1)
    c.ellipse(cx, cy, rx * 0.42, ry, "poster_sun", 2)
    c.poly([(-0.06, -0.17), (0.06, -0.17), (0.035, -0.27), (-0.035, -0.27)], "poster_mesa", 1)
    c.line(-0.04, -0.27, -0.035, -0.33, 0.01, "pic_navy", 2)
    c.line(0.04, -0.27, 0.035, -0.33, 0.01, "pic_navy", 2)
    c.rect(-0.05, -0.42, 0.05, -0.33, "pic_brown", 2)                                 # basket


def sailboat(c):
    c.sky("poster_sky", -0.18, "pic_sea")
    c.circle(-0.33, 0.3, 0.08, "poster_sun", 1)
    for x in (-0.35, -0.05, 0.25):                                                    # waves
        c.ellipse(x, -0.36, 0.08, 0.03, "pic_sea_b", 1, a0=0, a1=math.pi)
    c.poly([(-0.2, -0.12), (0.24, -0.12), (0.17, -0.24), (-0.13, -0.24)], "pic_brown", 2)   # hull
    c.rect(0.01, -0.12, 0.025, 0.36, "pic_navy", 2)                                   # mast
    c.poly([(0.0, -0.08), (0.0, 0.34), (-0.18, -0.08)], "pic_white", 2)               # main sail
    c.poly([(0.035, -0.08), (0.035, 0.28), (0.2, -0.08)], "pic_white", 2)              # jib
    c.poly([(0.035, 0.36), (0.12, 0.33), (0.035, 0.3)], "poster_mesa", 3)              # pennant


def rocket(c):
    c.sky("pic_night")
    for (x, y) in ((-0.38, 0.32), (-0.2, 0.12), (0.3, 0.38), (0.4, -0.05), (-0.36, -0.2), (0.18, -0.3), (-0.1, 0.4)):
        c.circle(x, y, 0.012, "pic_white", 1, segments=8)
    c.circle(0.3, 0.24, 0.09, "poster_sun", 1)
    c.circle(0.34, 0.27, 0.07, "pic_night", 2)                                          # crescent
    c.poly([(-0.07, -0.18), (0.07, -0.18), (0.07, 0.18), (-0.07, 0.18)], "pic_white", 1)   # body
    c.poly([(-0.07, 0.18), (0.07, 0.18), (0.0, 0.36)], "poster_mesa", 1)               # nose
    c.poly([(-0.07, -0.18), (-0.07, -0.02), (-0.15, -0.2)], "poster_mesa", 2)         # fins
    c.poly([(0.07, -0.18), (0.15, -0.2), (0.07, -0.02)], "poster_mesa", 2)
    c.circle(0.0, 0.06, 0.035, "pic_sea", 2)                                           # window
    c.poly([(-0.05, -0.18), (0.05, -0.18), (0.0, -0.36)], "poster_sun", 1)             # flame


def whale(c):
    c.sky("poster_sky", 0.1, "pic_sea")
    c.ellipse(-0.05, -0.12, 0.34, 0.2, "pic_navy", 1)                                  # body
    c.ellipse(-0.05, -0.2, 0.28, 0.1, "pic_white", 2, a0=math.pi, a1=2 * math.pi)       # belly
    c.poly([(0.26, -0.08), (0.44, 0.06), (0.4, -0.12)], "pic_navy", 1)                  # tail
    c.poly([(0.26, -0.14), (0.4, -0.12), (0.44, -0.3)], "pic_navy", 1)
    c.circle(-0.24, -0.07, 0.018, "pic_white", 3, segments=10)                          # eye
    c.line(-0.12, 0.08, -0.16, 0.3, 0.02, "pic_white", 2)                               # spout
    c.line(-0.12, 0.08, -0.06, 0.28, 0.02, "pic_white", 2)
    c.circle(0.33, 0.33, 0.06, "poster_sun", 1)


def kite(c):
    c.sky("poster_sky", -0.36, "pic_grass")
    c.ellipse(-0.3, 0.3, 0.13, 0.05, "pic_white", 1)
    c.poly([(0.05, 0.4), (0.22, 0.12), (0.05, -0.12), (-0.12, 0.12)], "poster_sun", 1)   # diamond
    c.poly([(0.05, 0.4), (0.05, 0.12), (-0.12, 0.12)], "poster_mesa", 2)                 # one quarter
    c.poly([(0.05, -0.12), (0.22, 0.12), (0.05, 0.12)], "poster_mesa", 2)
    prev = (0.05, -0.12)
    for i, (x, y) in enumerate(((0.0, -0.22), (0.06, -0.3), (0.0, -0.38))):            # tail with bows
        c.line(prev[0], prev[1], x, y, 0.008, "pic_navy", 2)
        c.poly([(x - 0.04, y + 0.025), (x, y), (x - 0.04, y - 0.025)], "pic_pink", 3)
        c.poly([(x + 0.04, y + 0.025), (x + 0.04, y - 0.025), (x, y)], "pic_pink", 3)
        prev = (x, y)
    c.line(0.05, -0.12, -0.38, -0.42, 0.006, "pic_navy", 2)                             # string


def clocktower(c):
    c.sky("pic_dusk", -0.4, "pic_grass")
    c.rect(-0.12, -0.4, 0.12, 0.18, "pic_white", 1)                                     # tower
    c.poly([(-0.15, 0.18), (0.15, 0.18), (0.0, 0.44)], "pic_navy", 1)                  # spire
    c.circle(0.0, 0.03, 0.09, "pic_navy", 2)                                            # face rim
    c.circle(0.0, 0.03, 0.075, "clock_face", 3)
    c.line(0.0, 0.03, 0.0, 0.1, 0.012, "ink", 4)                                       # hands at three
    c.line(0.0, 0.03, 0.05, 0.03, 0.012, "ink", 4)
    c.rect(-0.04, -0.4, 0.04, -0.26, "pic_brown", 2)                                    # door
    c.circle(-0.34, 0.3, 0.06, "poster_sun", 1)


def tree(c):
    c.sky("pic_pale", -0.34, "pic_grass")
    c.rect(-0.035, -0.36, 0.035, 0.0, "pic_brown", 1)                                   # trunk
    c.circle(0.0, 0.12, 0.2, "pic_green", 1)                                            # crown
    c.circle(-0.14, 0.02, 0.12, "pic_green", 1)
    c.circle(0.14, 0.02, 0.12, "pic_green", 1)
    for (x, y) in ((-0.06, 0.16), (0.08, 0.06), (-0.12, 0.0), (0.12, 0.2)):              # fruit
        c.circle(x, y, 0.022, "poster_mesa", 2, segments=10)


def bridge(c):
    c.sky("poster_sky", -0.22, "pic_sea")
    c.rect(-0.5, -0.22, 0.5, 0.06, "poster_mesa", 1)                                    # bridge body
    c.rect(-0.5, 0.06, 0.5, 0.1, "pic_brown", 1)                                        # deck rail
    for x in (-0.3, 0.0, 0.3):                                                          # three arches
        c.ellipse(x, -0.22, 0.11, 0.2, "poster_sky", 2, a0=0, a1=math.pi)
    for x in (-0.3, 0.0, 0.3):                                                          # their reflections
        c.ellipse(x, -0.22, 0.11, 0.08, "pic_sea_b", 1, a0=math.pi, a1=2 * math.pi)
    c.circle(0.36, 0.32, 0.07, "poster_sun", 1)


def castle(c):
    c.sky("poster_sky", -0.36, "pic_grass")
    c.rect(-0.26, -0.36, 0.26, 0.06, "pic_grey", 1)                                     # wall
    for x in (-0.3, 0.22):                                                              # two towers
        c.rect(x, -0.36, x + 0.08, 0.2, "pic_grey", 2)
        c.poly([(x - 0.01, 0.2), (x + 0.09, 0.2), (x + 0.04, 0.32)], "pic_navy", 2)
    for i in range(5):                                                                  # battlements
        x = -0.22 + i * 0.1
        c.rect(x, 0.06, x + 0.05, 0.11, "pic_grey", 1)
    c.ellipse(0.0, -0.36, 0.07, 0.2, "pic_brown", 2, a0=0, a1=math.pi)                  # gate
    c.line(-0.26, 0.32, -0.26, 0.42, 0.008, "pic_navy", 3)                               # flag
    c.poly([(-0.255, 0.42), (-0.17, 0.39), (-0.255, 0.36)], "poster_mesa", 3)


def moon(c):
    c.sky("pic_night", -0.42, "pic_navy")
    for (x, y) in ((-0.4, 0.36), (-0.1, 0.4), (0.12, 0.3), (0.42, 0.1), (-0.3, 0.1)):
        c.circle(x, y, 0.012, "pic_white", 1, segments=8)
    c.circle(0.24, 0.22, 0.12, "pic_pale", 1)                                           # full moon
    c.poly([(-0.5, -0.42), (-0.22, 0.02), (0.06, -0.42)], "pic_purple", 1)             # mountains
    c.poly([(-0.08, -0.42), (0.2, -0.06), (0.5, -0.42)], "pic_purple", 1)
    c.poly([(-0.28, -0.07), (-0.22, 0.02), (-0.16, -0.07)], "pic_white", 2)            # snow cap


def volcano(c):
    c.sky("pic_pale", -0.42, "pic_grass")
    c.poly([(-0.36, -0.42), (-0.08, 0.12), (0.08, 0.12), (0.36, -0.42)], "pic_brown", 1)
    c.poly([(-0.08, 0.12), (0.08, 0.12), (0.03, 0.02), (-0.03, 0.02)], "poster_mesa", 2)   # lava
    c.poly([(-0.02, 0.02), (0.03, 0.02), (0.05, -0.18)], "poster_mesa", 2)
    for (x, y, r) in ((-0.02, 0.24, 0.07), (0.08, 0.33, 0.06), (-0.06, 0.4, 0.05)):      # smoke
        c.circle(x, y, r, "pic_grey", 1)


def lighthouse(c):
    c.sky("pic_night", -0.22, "pic_sea")
    c.poly([(0.04, 0.27), (0.5, 0.42), (0.5, 0.18)], "pic_pale", 1)                      # light rays
    c.poly([(-0.04, 0.27), (-0.5, 0.42), (-0.5, 0.18)], "pic_pale", 1)
    c.ellipse(0.0, -0.3, 0.3, 0.1, "pic_grey", 1, a0=0, a1=math.pi)                      # rock
    c.poly([(-0.09, -0.3), (0.09, -0.3), (0.05, 0.22), (-0.05, 0.22)], "pic_white", 2)     # tower
    for (y0, y1) in ((-0.2, -0.1), (0.0, 0.1)):                                          # stripes (tapered)
        def x_at(y):
            return 0.09 - (y + 0.3) / 0.52 * 0.04
        c.poly([(-x_at(y0), y0), (x_at(y0), y0), (x_at(y1), y1), (-x_at(y1), y1)], "poster_mesa", 3)
    c.rect(-0.05, 0.22, 0.05, 0.31, "poster_sun", 2)                                     # lamp room
    c.poly([(-0.07, 0.31), (0.07, 0.31), (0.0, 0.38)], "pic_navy", 2)                    # roof


def umbrella(c):
    c.sky("pic_rain", -0.4, "pic_grass")
    for i in range(14):                                                                   # rain
        x = -0.44 + (i * 0.37) % 0.88
        y = -0.3 + (i * 0.53) % 0.7
        if abs(x) < 0.3 and y > -0.05:
            continue
        c.line(x, y, x - 0.025, y - 0.08, 0.012, "pic_white", 1)
    c.ellipse(0.0, 0.0, 0.3, 0.3, "pic_pink", 1, a0=0, a1=math.pi)                       # canopy
    for x in (-0.15, 0.15):                                                              # ribs
        c.line(0.0, 0.3, x, 0.0, 0.008, "pic_navy", 2)
    c.line(0.0, 0.0, 0.0, -0.3, 0.014, "pic_navy", 2)                                     # handle
    c.ellipse(0.04, -0.3, 0.04, 0.05, "pic_navy", 2, a0=math.pi, a1=2 * math.pi, segments=10)
    c.line(0.0, 0.38, 0.0, 0.42, 0.012, "pic_navy", 2)                                    # tip


PICTURES = {
    "windmill": windmill, "balloon": balloon, "sailboat": sailboat, "rocket": rocket, "whale": whale, "kite": kite,
    "clocktower": clocktower, "tree": tree, "bridge": bridge, "castle": castle, "moon": moon, "volcano": volcano,
    "lighthouse": lighthouse, "umbrella": umbrella,
}


def draw(buf, sp, u, vc, name):
    """Frame + picture `name` centred at (u, vc) on the wall space sp."""
    frame(buf, sp, u, vc)
    PICTURES[name](Canvas(buf, sp, u, vc))


def where(sp, u, vc, name):
    """Manifest record: the picture's centre and the direction into the room, Unity room-local (x, y up, z north)."""
    c, n = sp.P(u, vc, 0.0), -sp.wall.OUT
    return dict(name=name, center=[round(c.x, 3), round(c.z, 3), round(c.y, 3)], normal=[round(n.x, 3), round(n.z, 3), round(n.y, 3)])
