"""Room forms of the Boullee compiler: the dome hall (concept ch5_04_dome_night) and a plain stone box room.

Every form fills three buffers: "lm" (light-mapped faces, each in a chart), "vx" (faces lit per corner: coffers,
columns, fine parts) and "fx" (emissive stars, the unlit sky in the oculus), plus "occ" (bake-only occluders: the dark
closet behind each door opening). It returns the opening markers, the bake's light rigs and the fixture blocks the
shell draws. Room data is the level JSON (Unity axes, converted here); look parameters are Data/Styles/BoulleeRooms.json.
"""
import math

from mathutils import Vector

import bgeom as G
import bpal as P

V = Vector
OPEN_MARGIN = 0.01


class Room:
    """A level JSON room in Blender axes (x east, y north, z up), room-local."""

    def __init__(self, data):
        self.id = data["roomId"]
        s = data["size"]
        self.sx, self.sy, self.H = s["x"], s["z"], s["y"]
        p = data.get("position", {"x": 0, "y": 0, "z": 0})
        self.pos = (p["x"], p["z"], p["y"])
        self.t = data.get("wallThickness", 0.25)
        self.ceiling = bool(data.get("ceiling", False))
        self.doors = data.get("doors", [])
        self.fixtures = data.get("fixtures", [])
        self.windows = data.get("windows", [])
        g = data.get("gravity", {"x": 0, "y": -1, "z": 0})
        rot = data.get("rotation", {}) or {}
        if rot.get("allowedAxes"):
            raise ValueError(f"{self.id}: rotatable rooms are not compiled (the bake would be wrong after a turn)")
        if abs(g.get("y", -1) + 1) > 1e-3:
            raise ValueError(f"{self.id}: only rooms with gravity -Y are compiled")
        # C5M (Level_C5_Monument): wall windows and ceiling skylights (apertures) are cut by the box form
        self.apertures = data.get("apertures", []) or []
        for a in self.apertures:
            if a.get("wall") not in ("Ceiling", "North", "South", "East", "West"):
                raise ValueError(f"{self.id}: aperture {a.get('id')} on {a.get('wall')}: only ceiling skylights and wall holes are supported")
        for w in self.windows:
            if w.get("wall") not in ("North", "South", "East", "West"):
                raise ValueError(f"{self.id}: window on {w.get('wall')}: only wall windows are supported")
        for d in self.doors:
            # C5M (D2): ceiling hatches are cut by the forms in HATCH_FORMS only (compile_boullee_room checks)
            if d.get("wall") not in ("North", "South", "East", "West", "Ceiling"):
                raise ValueError(f"{self.id}: door {d.get('socketId')} on {d.get('wall')}: only wall doors and ceiling hatches are supported")

    def wall_frame(self, wall):
        """(inner-face origin at the wall's -U end on the floor, U along the wall (offset axis), outward normal, length)."""
        hx, hy = self.sx / 2, self.sy / 2
        if wall == "North":
            return V((-hx, hy, 0)), V((1, 0, 0)), V((0, 1, 0)), self.sx
        if wall == "South":
            return V((-hx, -hy, 0)), V((1, 0, 0)), V((0, -1, 0)), self.sx
        if wall == "East":
            return V((hx, -hy, 0)), V((0, 1, 0)), V((1, 0, 0)), self.sy
        return V((-hx, -hy, 0)), V((0, 1, 0)), V((-1, 0, 0)), self.sy

    def door_holes(self, wall, origin_u=0.0):
        """(u0, u1, v0, v1) per door on the wall, u measured from the wall's -U end minus origin_u."""
        L = self.wall_frame(wall)[3]
        out = []
        for d in self.doors:
            if d["wall"] != wall:
                continue
            w, h, e = d.get("width", 2.2), d.get("height", 2.2), d.get("elevation", 0.0)
            c = d.get("offset", 0.0) + L / 2 - origin_u
            out.append((c - w / 2, c + w / 2, e, e + h, d))
        return out

    def window_holes(self, wall):
        """(u0, u1, v0, v1, window) per window on the wall, u from the wall's -U end (same axis as door offsets)."""
        L = self.wall_frame(wall)[3]
        out = []
        for w in self.windows:
            if w["wall"] != wall:
                continue
            c = w.get("offset", 0.0) + L / 2
            e = w.get("elevation", 1.0)
            out.append((c - w["width"] / 2, c + w["width"] / 2, e, e + w["height"], w))
        return out

    def aperture_holes(self, wall):
        """C5M night (E1's Moon_E1): (u0, u1, v0, v1, aperture) per square wall aperture, u from the wall's -U end;
        elevation is the hole's centre (ApertureLayout.FaceRect)."""
        L = self.wall_frame(wall)[3]
        out = []
        for a in self.apertures:
            if a.get("wall") != wall:
                continue
            c, e, h = a.get("offset", 0.0) + L / 2, a.get("elevation", 0.0), a["size"] / 2
            out.append((c - h, c + h, e - h, e + h, a))
        return out

    def skylights(self):
        """(x0, x1, y0, y1, aperture) per ceiling aperture, Blender room-local (offset = +x, offsetZ = +y)."""
        out = []
        for a in self.apertures:
            if a.get("wall") != "Ceiling":
                continue
            cx, cy, h = a.get("offset", 0.0), a.get("offsetZ", 0.0), a["size"] / 2
            out.append((cx - h, cx + h, cy - h, cy + h, a))
        return out

    def hatches(self):
        """(x0, x1, y0, y1, door) per ceiling hatch opening (inside the frame), Blender room-local: offset = +x, offsetZ = +y
        is the opening's centre (GreyboxRoomSolver.HatchCenter); width runs across the hatch's up, height along it."""
        out = []
        for d in self.doors:
            if d["wall"] != "Ceiling":
                continue
            w, h = d.get("width", 2.2), d.get("height", 2.2)
            along_x = d.get("up", "North") in ("East", "West")
            hx_, hy_ = (h / 2, w / 2) if along_x else (w / 2, h / 2)
            cx, cy = d.get("offset", 0.0), d.get("offsetZ", 0.0)
            out.append((cx - hx_, cx + hx_, cy - hy_, cy + hy_, d))
        return out

    def openings(self):
        """Opening markers: (socketId, centre 1 cm inside the inner face, inward normal)."""
        out = []
        for (x0, x1, y0, y1, d) in self.hatches():
            out.append((d["socketId"], V(((x0 + x1) / 2, (y0 + y1) / 2, self.H - OPEN_MARGIN)), V((0, 0, -1))))
        for d in self.doors:
            if d["wall"] == "Ceiling":
                continue
            o, U, N, L = self.wall_frame(d["wall"])
            c = o + U * (d.get("offset", 0.0) + L / 2) + V((0, 0, d.get("elevation", 0.0) + d.get("height", 2.2) / 2)) - N * OPEN_MARGIN
            out.append((d["socketId"], c, -N))
        return out


def door_reveals_and_closets(B, R, wall, origin, U, N, holes):
    """A dark closet behind each opening (bake occluder). A4: no reveal faces any more: the Blender door frame
    (SM_Ch5_DoorFrame, drawn by the style over the gameplay frame) lines the opening through the wall, and the
    threshold (door_niche) closes its floor; reveal faces here would z-fight the frame's inner faces."""
    for (u0, u1, v0, v1, d) in holes:
        a, b = origin + U * u0, origin + U * u1
        Z = V((0, 0, 1))
        t = R.t
        c = (a + b) / 2 + N * (t + 1.0) + Z * ((v0 + v1) / 2)
        size = V((abs(U.x) * (u1 - u0 + 0.4) + abs(N.x) * 2.0, abs(U.y) * (u1 - u0 + 0.4) + abs(N.y) * 2.0, v1 - v0 + 0.4))
        G.box(B["occ"], c, size, "band", mode=P.VERTEX)


# Door surround (A4, user feedback "real inlay / insetting"): stone set INTO the wall, all vertex-lit (fine parts):
#   threshold   polished dark stone slab through the opening and 0.22 m into the room (the membrane stands on it)
#   socles      dark stone blocks the surround's legs stand on (0.40 m)
#   architrave  a two-fascia limestone moulding swept round the opening (chamfered arrises, a 2.5 cm shadow channel
#               between it and the bronze frame), mitred at the head
#   attic       a raised limestone panel on the lintel with the nameplate BED cut into it (13 cm deep, chamfered lip):
#               the gameplay board (1.30 x 0.90 m, 0.35 m over the frame: GreyboxRoomBuilder.AddNameplate) sits at the
#               bottom of the bed, so the plaque reads inlaid; a cornice caps the attic
# Never a collider (the presentation layer adds none; collision is the level JSON's).
ARCH_PROFILE = [(0.025, 0.0), (0.025, 0.075), (0.04, 0.09), (0.10, 0.09), (0.10, 0.115), (0.115, 0.13), (0.245, 0.13),
                (0.26, 0.115), (0.26, 0.0)]       # (s outward from the frame's outer edge, depth into the room)
ARCH_W = ARCH_PROFILE[-1][0]
SOCLE_H, SOCLE_D, SOCLE_OVER = 0.40, 0.16, 0.012
SILL_H, SILL_IN = 0.025, 0.22
# A7 (P2.5): the style scales the nameplate by PLATE_SCALE about its origin (the board's bottom, 0.35 m over the
# frame): a 0.78 x 0.54 m plaque instead of 1.30 x 0.90 (BoulleeDoorStyle.PlaqueScale = this)
PLATE_SCALE = 0.6
PLATE_HALF_W, PLATE_LO, PLATE_HI = 0.65 * PLATE_SCALE, 0.35, 0.35 + 0.90 * PLATE_SCALE   # board, relative to the frame's top (v1 + ft)
BED_GAP = 0.015
ATTIC_SIDE, ATTIC_TOP, ATTIC_D, ATTIC_CH = 0.14, 0.07, 0.12, 0.015
CORNICE_H, CORNICE_D, CORNICE_OVER = 0.055, 0.17, 0.07
VX_STEP = 0.35


def _quad(buf, p, du, dv, key, normal, chart):
    """Rectangle p, p+du, p+du+dv, p+dv (chart axes du, dv)."""
    if du.length < 1e-6 or dv.length < 1e-6:
        return
    G.planar(buf, [p, p + du, p + du + dv, p + dv], key, normal, du, dv, chart)


def _vq(buf, pts, key, normal, step=VX_STEP):
    """A vertex-lit quad (corners p0..p3, p0->p1 = u, p0->p3 = v), cut into cells <= step so the per-corner light keeps
    contact shadows; metric texture coordinates along its own edges."""
    p0, p1, p2, p3 = [V(p) for p in pts]
    lu, lv = max((p1 - p0).length, (p2 - p3).length), max((p3 - p0).length, (p2 - p1).length)
    if lu < 1e-6 or lv < 1e-6:
        return
    nu, nv = max(1, math.ceil(lu / step - 1e-6)), max(1, math.ceil(lv / step - 1e-6))
    ua, va = (p1 - p0).normalized(), (p3 - p0).normalized()
    t = P.tile(key)
    at = lambda i, j: (p0.lerp(p1, i / nu)).lerp(p3.lerp(p2, i / nu), j / nv)
    for i in range(nu):
        for j in range(nv):
            q = [at(i, j), at(i + 1, j), at(i + 1, j + 1), at(i, j + 1)]
            uv = [G.tex_uv_metric(key, x.dot(ua), x.dot(va)) for x in q] if t else [(0, 0)] * 4
            buf.poly(q, key, uv, normal, P.VERTEX)


def _cbox(buf, pt, U, Z, N, u0, u1, v0, v1, d0, d1, key, faces=("front", "top", "bottom", "left", "right"), c=0.0):
    """Vertex-lit box in a wall frame (pt(u, v, d); d into the room): the listed faces, front arrises chamfered by c
    on the listed sides (mitred at the corners)."""
    cl, cr = (c if "left" in faces else 0.0), (c if "right" in faces else 0.0)
    cb, ct = (c if "bottom" in faces else 0.0), (c if "top" in faces else 0.0)
    nF, nT, nB, nL, nR = -N, Z, -Z, -U, U
    if "front" in faces:
        _vq(buf, [pt(u0 + cl, v0 + cb, d1), pt(u1 - cr, v0 + cb, d1), pt(u1 - cr, v1 - ct, d1), pt(u0 + cl, v1 - ct, d1)], key, nF)
    if "left" in faces:
        _vq(buf, [pt(u0, v0, d0), pt(u0, v0, d1 - cl), pt(u0, v1, d1 - cl), pt(u0, v1, d0)], key, nL)
        if cl > 0:
            _vq(buf, [pt(u0, v0, d1 - cl), pt(u0 + cl, v0 + cb, d1), pt(u0 + cl, v1 - ct, d1), pt(u0, v1, d1 - cl)], key, (nL + nF))
    if "right" in faces:
        _vq(buf, [pt(u1, v0, d0), pt(u1, v0, d1 - cr), pt(u1, v1, d1 - cr), pt(u1, v1, d0)], key, nR)
        if cr > 0:
            _vq(buf, [pt(u1, v0, d1 - cr), pt(u1 - cr, v0 + cb, d1), pt(u1 - cr, v1 - ct, d1), pt(u1, v1, d1 - cr)], key, (nR + nF))
    if "top" in faces:
        _vq(buf, [pt(u0, v1, d0), pt(u1, v1, d0), pt(u1, v1, d1 - ct), pt(u0, v1, d1 - ct)], key, nT)
        if ct > 0:
            _vq(buf, [pt(u0, v1, d1 - ct), pt(u1, v1, d1 - ct), pt(u1 - cr, v1 - ct, d1), pt(u0 + cl, v1 - ct, d1)], key, (nT + nF))
    if "bottom" in faces:
        _vq(buf, [pt(u0, v0, d0), pt(u1, v0, d0), pt(u1, v0, d1 - cb), pt(u0, v0, d1 - cb)], key, nB)
        if cb > 0:
            _vq(buf, [pt(u0, v0, d1 - cb), pt(u1, v0, d1 - cb), pt(u1 - cr, v0 + cb, d1), pt(u0 + cl, v0 + cb, d1)], key, (nB + nF))


def sweep_frame(buf, pt, U, Z, N, a0, a1, vb, vt, profile, key, step=VX_STEP):
    """Sweep a profile [(s, d)] (s outward from the rectangle a0..a1 x ..vt, d into the room) up the left leg, across
    the head and down the right leg, mitred at the two top corners. Faces look to the left of the profile's direction."""
    for (s0, d0), (s1, d1) in zip(profile[:-1], profile[1:]):
        ds, dd = s1 - s0, d1 - d0
        if math.hypot(ds, dd) < 1e-6:
            continue
        ns, nd = -dd, ds                                # profile normal (s, d)
        legs = [(-U, lambda s: (a0 - s, vb), lambda s: (a0 - s, vt + s)),
                (Z, lambda s: (a0 - s, vt + s), lambda s: (a1 + s, vt + s)),
                (U, lambda s: (a1 + s, vt + s), lambda s: (a1 + s, vb))]
        for sdir, start, end in legs:
            p0, p1 = pt(*start(s0), d0), pt(*end(s0), d0)
            p2, p3 = pt(*end(s1), d1), pt(*start(s1), d1)
            _vq(buf, [p0, p1, p2, p3], key, sdir * ns - N * nd, step)


def door_niche(B, R, wall, origin, U, N, holes, top_limit):
    """Threshold, socles, architrave, attic with the nameplate bed and cornice round each opening of a wall (frame:
    origin on the inner face at the wall's -U end on the floor, U along the wall, N outward). top_limit: nothing may
    rise above it (a soffit or a band); the attic and cornice are left out when they would."""
    Z = V((0, 0, 1))
    U, N = V(U), V(N)
    vx = B["vx"]
    P0 = V(origin)
    pt = lambda u, v, d: P0 + U * u + Z * v - N * d
    for (u0, u1, v0, v1, d) in holes:
        ft = d.get("frameThickness", 0.15)
        a0, a1, vt = u0 - ft, u1 + ft, v1 + ft
        c = (u0 + u1) / 2
        # threshold: through the wall (to its outer face) and into the room, nose chamfered
        _cbox(vx, pt, U, Z, N, u0 - ft - 0.02, u1 + ft + 0.02, v0, v0 + SILL_H, -R.t, SILL_IN, "sill",
              ("front", "top", "left", "right"), c=0.008)
        # socles under the architrave's legs (cover its 2.5 cm channel too)
        for (s0, s1) in ((a0 - ARCH_W - SOCLE_OVER, a0), (a1, a1 + ARCH_W + SOCLE_OVER)):
            left_side = s0 < a0 - 1e-6 and s1 <= a0 + 1e-6
            faces = ("front", "top", "left") if left_side else ("front", "top", "right")
            _cbox(vx, pt, U, Z, N, s0, s1, v0, v0 + SOCLE_H, 0.0, SOCLE_D, "darkstone", faces, c=0.012)
        # architrave
        sweep_frame(vx, pt, U, Z, N, a0, a1, v0 + SOCLE_H, vt, ARCH_PROFILE, "surround")
        # attic + nameplate bed + cornice
        at0, at1 = vt + ARCH_W, vt + PLATE_HI + ATTIC_TOP
        if at1 + CORNICE_H > top_limit:
            continue
        w0, w1 = c - PLATE_HALF_W - ATTIC_SIDE, c + PLATE_HALF_W + ATTIC_SIDE
        b0, b1 = c - PLATE_HALF_W - BED_GAP, c + PLATE_HALF_W + BED_GAP
        e0, e1 = vt + PLATE_LO - BED_GAP, vt + PLATE_HI + BED_GAP
        k, D = ATTIC_CH, ATTIC_D
        # outer sides, top (bottom sits on the lintel), chamfered outer arrises
        _vq(vx, [pt(w0, at0, 0), pt(w0, at0, D - k), pt(w0, at1, D - k), pt(w0, at1, 0)], "surround", -U)
        _vq(vx, [pt(w1, at0, 0), pt(w1, at0, D - k), pt(w1, at1, D - k), pt(w1, at1, 0)], "surround", U)
        _vq(vx, [pt(w0, at1, 0), pt(w1, at1, 0), pt(w1, at1, D - k), pt(w0, at1, D - k)], "surround", Z)
        _vq(vx, [pt(w0, at0, D - k), pt(w0 + k, at0, D), pt(w0 + k, at1 - k, D), pt(w0, at1, D - k)], "surround", -U - N)
        _vq(vx, [pt(w1, at0, D - k), pt(w1 - k, at0, D), pt(w1 - k, at1 - k, D), pt(w1, at1, D - k)], "surround", U - N)
        _vq(vx, [pt(w0, at1, D - k), pt(w1, at1, D - k), pt(w1 - k, at1 - k, D), pt(w0 + k, at1 - k, D)], "surround", Z - N)
        # front: a frame round the bed, the bed's lip chamfered (k), its reveals down to the wall face
        fx0, fx1, fy0, fy1 = w0 + k, w1 - k, at0, at1 - k
        bx0, bx1, by0, by1 = b0 - k, b1 + k, e0 - k, e1 + k
        _vq(vx, [pt(fx0, fy0, D), pt(bx0, fy0, D), pt(bx0, fy1, D), pt(fx0, fy1, D)], "surround", -N)
        _vq(vx, [pt(bx1, fy0, D), pt(fx1, fy0, D), pt(fx1, fy1, D), pt(bx1, fy1, D)], "surround", -N)
        _vq(vx, [pt(bx0, fy0, D), pt(bx1, fy0, D), pt(bx1, by0, D), pt(bx0, by0, D)], "surround", -N)
        _vq(vx, [pt(bx0, by1, D), pt(bx1, by1, D), pt(bx1, fy1, D), pt(bx0, fy1, D)], "surround", -N)
        lip = [(pt(bx0, by0, D), pt(bx1, by0, D), pt(b1, e0, D - k), pt(b0, e0, D - k), Z),
               (pt(bx1, by0, D), pt(bx1, by1, D), pt(b1, e1, D - k), pt(b1, e0, D - k), -U),
               (pt(bx1, by1, D), pt(bx0, by1, D), pt(b0, e1, D - k), pt(b1, e1, D - k), -Z),
               (pt(bx0, by1, D), pt(bx0, by0, D), pt(b0, e0, D - k), pt(b0, e1, D - k), U)]
        for q0, q1, q2, q3, n in lip:
            _vq(vx, [q0, q1, q2, q3], "surround", n - N)
        _vq(vx, [pt(b0, e0, D - k), pt(b1, e0, D - k), pt(b1, e0, 0), pt(b0, e0, 0)], "surround", Z)
        _vq(vx, [pt(b1, e0, D - k), pt(b1, e1, D - k), pt(b1, e1, 0), pt(b1, e0, 0)], "surround", -U)
        _vq(vx, [pt(b1, e1, D - k), pt(b0, e1, D - k), pt(b0, e1, 0), pt(b1, e1, 0)], "surround", -Z)
        _vq(vx, [pt(b0, e1, D - k), pt(b0, e0, D - k), pt(b0, e0, 0), pt(b0, e1, 0)], "surround", U)
        # the bed's back in the wall face itself (the wall grid leaves this rectangle out: bed_rects, A4 QA - no
        # coplanar faces). A11 (Ch5_A11_Plan P2.5): the attic's stone; A4's dark polished bed round the pale plaque
        # was the "hotel key card"
        _vq(vx, [pt(b0, e0, 0.0), pt(b1, e0, 0.0), pt(b1, e1, 0.0), pt(b0, e1, 0.0)], "surround", -N, step=2.0)
        # cornice: a corona with a crisp underside (shadow line)
        _cbox(vx, pt, U, Z, N, w0 - CORNICE_OVER, w1 + CORNICE_OVER, at1, at1 + CORNICE_H, 0.0, CORNICE_D, "surround",
              ("front", "top", "bottom", "left", "right"), c=0.01)


def bed_rects(holes, top_limit):
    """The nameplate beds door_niche puts in the wall face (u0, u1, v0, v1): holes for the wall grid."""
    out = []
    for (u0, u1, v0, v1, d) in holes:
        ft = d.get("frameThickness", 0.15)
        vt, c = v1 + ft, (u0 + u1) / 2
        if vt + PLATE_HI + ATTIC_TOP + CORNICE_H > top_limit:
            continue
        out.append((c - PLATE_HALF_W - BED_GAP, c + PLATE_HALF_W + BED_GAP, vt + PLATE_LO - BED_GAP, vt + PLATE_HI + BED_GAP))
    return out


def rect_minus(r, holes):
    """Rectangle r = (u0, u1, v0, v1) minus non-overlapping holes inside it, as rectangles (column slices)."""
    xs = sorted({r[0], r[1]} | {x for h in holes for x in (h[0], h[1]) if r[0] < x < r[1]})
    out = []
    for xa, xb in zip(xs[:-1], xs[1:]):
        xm = (xa + xb) / 2
        spans = sorted((h[2], h[3]) for h in holes if h[0] < xm < h[1])
        v = r[2]
        for (h0, h1) in spans:
            if h0 > v + 1e-6:
                out.append((xa, xb, v, h0))
            v = max(v, h1)
        if r[3] > v + 1e-6:
            out.append((xa, xb, v, r[3]))
    return out


def niche_top(holes):
    """Highest point of the niches of these openings (to keep bands and soffits clear)."""
    return max((h[3] + h[4].get("frameThickness", 0.15) + PLATE_HI + ATTIC_TOP + CORNICE_H for h in holes), default=0.0)


# ------------------------------------------------------------------------------------------------ A5 architecture
# Review ③: architectural hierarchy for the box rooms and the shadow hall: a crown cornice swept round the room, a
# coffered ceiling, pilasters and a proud dark string course. All vertex-lit detail (no light-map charts), never a
# collider, inside the room box or in the ceiling slab's thickness (above the gameplay ceiling plane).

def cornice_profile(h, d):
    """Crown cornice (d = projection into the room, z = height above its foot), scaled to h tall, d deep: a bead, a
    cove, a corona with a drip (crisp shadow line) and a fascia under the ceiling."""
    pts = [(0.0, 0.0), (0.12, 0.10), (0.12, 0.22), (0.30, 0.30), (0.52, 0.44), (0.62, 0.52), (0.62, 0.56),
           (0.58, 0.58), (0.86, 0.66), (0.86, 0.80), (1.0, 0.86), (1.0, 1.0)]
    return [(px * d, pz * h) for (px, pz) in pts]


def ring_sweep(buf, hx, hy, z0, profile, key, step=VX_STEP, ox=0.0, oy=0.0, skip=()):
    """Sweep a profile [(d, z)] (d into the room from the walls of the box |x| <= hx, |y| <= hy centred at ox, oy) round
    all four walls, mitred at the corners. Faces look into the room (the profile's left side, walking up)."""
    for (d0, z_0), (d1, z_1) in zip(profile[:-1], profile[1:]):
        dd, dz = d1 - d0, z_1 - z_0
        L = math.hypot(dd, dz)
        if L < 1e-6:
            continue
        nd, nz = dz / L, -dd / L          # normal in (d, z): into the room for a rising face, down for an overhang
        for (wx, wy) in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            if (wx, wy) in skip:
                continue
            # wall outward normal (wx, wy); corners along the wall
            def corner(d, z, side):
                if wy != 0:
                    return V((ox + side * (hx - d), oy + wy * (hy - d), z0 + z))
                return V((ox + wx * (hx - d), oy + side * (hy - d), z0 + z))
            q = [corner(d0, z_0, -1), corner(d0, z_0, 1), corner(d1, z_1, 1), corner(d1, z_1, -1)]
            n = V((-wx * nd, -wy * nd, nz))
            _vq(buf, q, key, n, step)


def coffered_ceiling(B, x0, x1, y0, y1, H, n_x, n_y, beam, depth, holes=(), chart="ceiling"):
    """Coffered ceiling over [x0, x1] x [y0, y1] at height H (beam soffits, light-mapped), n_x x n_y coffers recessed
    `depth` in two steps (a 45-degree chamfered first step, a vertical second, a back panel). Coffers that would touch a
    hole (u0, u1, v0, v1 in absolute x, y) are left flat; the holes are cut from the soffit grid. Returns coffer count."""
    lm, vx = B["lm"], B["vx"]
    cw, ch = (x1 - x0 - beam) / n_x, (y1 - y0 - beam) / n_y
    cuts, made = [], 0
    for i in range(n_x):
        for j in range(n_y):
            a0, a1 = x0 + beam + i * cw, x0 + (i + 1) * cw
            b0, b1 = y0 + beam + j * ch, y0 + (j + 1) * ch
            if any(a0 < h1 + beam and a1 > h0 - beam and b0 < k1 + beam and b1 > k0 - beam for (h0, h1, k0, k1) in holes):
                continue
            cuts.append((a0, a1, b0, b1))
            c1 = min(0.05, depth * 0.35)
            rings = [(a0, a1, b0, b1, H), (a0 + c1, a1 - c1, b0 + c1, b1 - c1, H + c1), (a0 + c1, a1 - c1, b0 + c1, b1 - c1, H + depth)]
            for (p0, p1) in zip(rings[:-1], rings[1:]):
                (pa0, pa1, pb0, pb1, pz), (qa0, qa1, qb0, qb1, qz) = p0, p1
                sides = [((pa0, pb0), (pa1, pb0), (qa1, qb0), (qa0, qb0), (0, 1, -1)),
                         ((pa1, pb0), (pa1, pb1), (qa1, qb1), (qa1, qb0), (-1, 0, -1)),
                         ((pa1, pb1), (pa0, pb1), (qa0, qb1), (qa1, qb1), (0, -1, -1)),
                         ((pa0, pb1), (pa0, pb0), (qa0, qb0), (qa0, qb1), (1, 0, -1))]
                for (u, v, w, t, n) in sides:
                    _vq(vx, [V((u[0], u[1], pz)), V((v[0], v[1], pz)), V((w[0], w[1], qz)), V((t[0], t[1], qz))], "coffer",
                        V(n) if qz - pz < depth * 0.5 else V((n[0], n[1], 0)))
            bk = rings[-1]
            _vq(vx, [V((bk[0], bk[2], bk[4])), V((bk[1], bk[2], bk[4])), V((bk[1], bk[3], bk[4])), V((bk[0], bk[3], bk[4]))],
                "coffer_back", (0, 0, -1), step=0.6)
            made += 1
    rel = [(a0 - x0, a1 - x0, b0 - y0, b1 - y0) for (a0, a1, b0, b1) in cuts + list(holes)]
    G.grid_rect(lm, (x0, y0, H), (1, 0, 0), (0, 1, 0), x1 - x0, y1 - y0, rel, "ceiling", (0, 0, -1), chart)
    return made


def pilaster(vx, pt, U, Z, N, u, v0, v1, w=0.6, proud=0.12, base_h=0.45, cap_h=0.22, base_key="string", cap_key="cornice"):
    """A flat pilaster on a wall frame pt(u, v, d): base block, dressed shaft with chamfered arrises, a capital
    that steps out under whatever sits above it."""
    _cbox(vx, pt, U, Z, N, u - w / 2 - 0.04, u + w / 2 + 0.04, v0, v0 + base_h, 0.0, proud + 0.04, base_key,
          ("front", "top", "left", "right"), c=0.012)
    _cbox(vx, pt, U, Z, N, u - w / 2, u + w / 2, v0 + base_h, v1 - cap_h, 0.0, proud, "pilaster", ("front", "left", "right"), c=0.015)
    _cbox(vx, pt, U, Z, N, u - w / 2 - 0.06, u + w / 2 + 0.06, v1 - cap_h, v1, 0.0, proud + 0.06, cap_key,
          ("front", "top", "bottom", "left", "right"), c=0.012)


# ------------------------------------------------------------------------------------------------ C5M vaulted gallery

def _vpt(H, a, s, rr):
    """A point of a barrel vault along x: angle a about the axis (0 = +y side at the springing, pi/2 = crown), x = s."""
    return V((s, rr * math.cos(a), H + rr * math.sin(a)))


def _varc(buf, H, a0, a1, s0, s1, rr, key, inward=-1.0, step=0.5):
    """A curved strip of the gallery vault (angles a0..a1, x s0..s1, radius rr), facing the axis (inward = -1)."""
    n = max(1, math.ceil(abs(a1 - a0) * rr / step))
    for k in range(n):
        t0, t1 = a0 + (a1 - a0) * k / n, a0 + (a1 - a0) * (k + 1) / n
        tc = (t0 + t1) / 2
        nrm = V((0.0, math.cos(tc), math.sin(tc))) * inward
        _vq(buf, [_vpt(H, t0, s0, rr), _vpt(H, t1, s0, rr), _vpt(H, t1, s1, rr), _vpt(H, t0, s1, rr)], key, nrm, step=step)


def _vring(buf, H, a0, a1, s, r0, r1, key, nx, step=0.5):
    """A flat annular band of the vault at x = s between radii r0 and r1 (a rib side or a coffer end), facing nx."""
    n = max(1, math.ceil(abs(a1 - a0) * r1 / step))
    for k in range(n):
        t0, t1 = a0 + (a1 - a0) * k / n, a0 + (a1 - a0) * (k + 1) / n
        _vq(buf, [_vpt(H, t0, s, r0), _vpt(H, t1, s, r0), _vpt(H, t1, s, r1), _vpt(H, t0, s, r1)], key, V((nx, 0, 0)), step=step)


def gallery_coffer(vx, H, r, a0, a1, b0, b1, beam, depth, step=None):
    """One coffer of the gallery vault in the cell a0..a1 x b0..b1: beam soffits round it (radius r), a chamfer step,
    straight sides and a back at r + depth (the shadow-bridge hall's coffer, along x). step: cell size (None = W1's
    0.5 / 0.35 / 0.6; W2's 3 m coffers on a 15 m vault use larger cells)."""
    sa, sq, sb = (0.5, VX_STEP, 0.6) if step is None else (step, step, step * 1.2)
    ea, eb = (beam / 2) / r, beam / 2
    c1 = min(0.05, depth * 0.35)
    ea2 = ea + c1 / r
    _varc(vx, H, a0, a1, b0, b0 + eb, r, "ceiling", step=sa)
    _varc(vx, H, a0, a1, b1 - eb, b1, r, "ceiling", step=sa)
    _varc(vx, H, a0, a0 + ea, b0 + eb, b1 - eb, r, "ceiling", step=sa)
    _varc(vx, H, a1 - ea, a1, b0 + eb, b1 - eb, r, "ceiling", step=sa)
    P_ = lambda a, s, rr: _vpt(H, a, s, rr)
    ac = (a0 + a1) / 2
    nin = V((0.0, -math.cos(ac), -math.sin(ac)))
    for (ra, rb, ia, ib) in ((r, r + c1, ea, ea2), (r + c1, r + depth, ea2, ea2)):
        ya, yb = (b0 + eb, b1 - eb) if ia == ea else (b0 + eb + c1, b1 - eb - c1)
        yc, yd = b0 + eb + c1, b1 - eb - c1
        for (aa, ab, nsign) in ((a0 + ia, a0 + ib, 1.0), (a1 - ia, a1 - ib, -1.0)):
            tang = V((0.0, -math.sin(aa), math.cos(aa))) * nsign
            _vq(vx, [P_(aa, ya, ra), P_(aa, yb, ra), P_(ab, yd, rb), P_(ab, yc, rb)], "coffer",
                (tang + nin).normalized() if ra == r else tang, step=sq)
        for (y_a, y_b, ny) in ((ya, yc, 1.0), (yb, yd, -1.0)):
            n_s = max(1, math.ceil((a1 - a0) * r / sa))
            for k in range(n_s):
                t0 = a0 + ia + (a1 - a0 - 2 * ia) * k / n_s
                t1 = a0 + ia + (a1 - a0 - 2 * ia) * (k + 1) / n_s
                u0 = a0 + ib + (a1 - a0 - 2 * ib) * k / n_s
                u1 = a0 + ib + (a1 - a0 - 2 * ib) * (k + 1) / n_s
                tc = (t0 + t1) / 2
                nr = V((0.0, -math.cos(tc), -math.sin(tc)))
                n = (V((ny, 0, 0)) + nr).normalized() if ra == r else V((ny, 0, 0))
                _vq(vx, [P_(t0, y_a, ra), P_(t1, y_a, ra), P_(u1, y_b, rb), P_(u0, y_b, rb)], "coffer", n, step=sq)
    _varc(vx, H, a0 + ea2, a1 - ea2, b0 + eb + c1, b1 - eb - c1, r + depth, "coffer_back", step=sb)


def skylight_stars(cfg, x0, x1, y0, y1, z, k):
    """C5M W2 night look: a star field just under a skylight's sky plane (x0..x1 x y0..y1 at height z, Blender axes),
    in build_stars' format [(pos, flux, sRGB colour, twinkle phase, kind, reveal)]: field-star magnitudes (many faint,
    a few bright), colours 3500-11000 K desaturated; density `skylightStars` per m2 (default 4). Seeded per skylight."""
    import random
    rng = random.Random(cfg.get("starSeed", 23) * 101 + k)
    n = int(round((x1 - x0) * (y1 - y0) * cfg.get("skylightStars", 4.0)))
    lo, hi, kk = 0.5, cfg.get("starFaintest", 6.5), 0.42
    out = []
    for _ in range(n):
        a, b = 10 ** (kk * lo), 10 ** (kk * hi)
        m = math.log10(a + (b - a) * rng.random()) / kk
        t = rng.random()
        c = (0.82 + 0.18 * t, 0.86 + 0.08 * t, 1.0) if rng.random() < 0.6 else (1.0, 0.90 + 0.06 * t, 0.78 + 0.12 * t)
        p = (x0 + 0.1 + (x1 - x0 - 0.2) * rng.random(), y0 + 0.1 + (y1 - y0 - 0.2) * rng.random(), z)
        out.append((p, 10 ** (-0.4 * m), c, rng.random(), 0, -1.0))
    return out


def gallery_vault(B, R, cfg, H, cd):
    """C5M (W1 / E1): a coffered semicircular barrel vault along the room's long axis (x), springing from the top of
    the cornice (radius = half the width less the cornice's projection), divided into bays by plain transverse ribs
    over the wall pilasters; the crown coffer of each bay is opened as a skylight (a vertical stone throat and the sky
    above it: Boullee's library vault). Lunettes close the two ends. Everything is above the gameplay ceiling plane
    (the ceiling's collider stays where it is; the shell has none). Returns (report, portals, rib x positions)."""
    vx, fx, occ = B["vx"], B["fx"], B["occ"]
    if R.sx < R.sy:
        raise ValueError(f"{R.id}: vaultGallery runs along x (the room must be longer in x than in z)")
    hx, hy = R.sx / 2, R.sy / 2
    r = hy - cd
    nb = cfg.get("vaultBays", max(1, round(R.sx / 4.0)))
    rib_w, rib_d = cfg.get("ribWidth", 0.7), cfg.get("ribDepth", 0.22)
    beam, depth = cfg.get("vaultBeam", 0.22), cfg.get("vaultDepth", 0.3)
    throat = cfg.get("skylightThroat", 1.0)
    n_a = max(5, round(math.pi * r / cfg.get("vaultCoffer", 1.6)))
    if n_a % 2 == 0:
        n_a += 1                                   # an odd count: one coffer row on the crown
    da = math.pi / n_a
    crown = n_a // 2
    ribs = [-hx + k * R.sx / nb for k in range(nb + 1)]
    portals, made, slots = [], 0, []
    for k, xr in enumerate(ribs):
        # transverse rib: the two end ones sit against the lunette walls (one side only)
        s0 = xr if k == 0 else xr - rib_w / 2
        s1 = xr if k == nb else xr + rib_w / 2
        if k == 0:
            s1 = xr + rib_w / 2
        if k == nb:
            s0 = xr - rib_w / 2
        _varc(vx, H, 0.0, math.pi, s0, s1, r - rib_d, "pilaster")
        for y in (r, -r):          # the rib's feet on the cornice (seen from below: closed, not a black slot)
            y_in = y - math.copysign(rib_d, y)
            _vq(vx, [V((s0, y_in, H)), V((s1, y_in, H)), V((s1, y, H)), V((s0, y, H))], "pilaster", (0, 0, -1))
        if k > 0:
            _vring(vx, H, 0.0, math.pi, s0, r - rib_d, r, "pilaster", -1.0)
        if k < nb:
            _vring(vx, H, 0.0, math.pi, s1, r - rib_d, r, "pilaster", 1.0)
    bay_len = R.sx / nb - rib_w
    n_x = max(1, round(bay_len / cfg.get("vaultCoffer", 1.6)))
    for b in range(nb):
        b0, b1 = ribs[b] + rib_w / 2, ribs[b + 1] - rib_w / 2
        dy = (b1 - b0) / n_x
        for i in range(n_a):
            a0, a1 = i * da, (i + 1) * da
            if i == crown and cfg.get("skylights", True):
                continue
            for j in range(n_x):
                gallery_coffer(vx, H, r, a0, a1, b0 + j * dy, b0 + (j + 1) * dy, beam, depth, cfg.get("vaultStep"))
                made += 1
        if not cfg.get("skylights", True):
            continue
        # the crown skylight of this bay: beam soffits round it, a vertical throat, the sky
        a0, a1 = crown * da, (crown + 1) * da
        ea, eb = (beam / 2) / r, beam / 2
        _varc(vx, H, a0, a1, b0, b0 + eb, r, "ceiling")
        _varc(vx, H, a0, a1, b1 - eb, b1, r, "ceiling")
        _varc(vx, H, a0, a0 + ea, b0 + eb, b1 - eb, r, "ceiling")
        _varc(vx, H, a1 - ea, a1, b0 + eb, b1 - eb, r, "ceiling")
        oa0, oa1, ob0, ob1 = a0 + ea, a1 - ea, b0 + eb, b1 - eb
        zt = H + r + throat
        yN, yS = r * math.cos(oa0), r * math.cos(oa1)         # oa0 < pi/2: the +y (north) side
        zN, zS = H + r * math.sin(oa0), H + r * math.sin(oa1)
        _vq(vx, [V((ob0, yN, zN)), V((ob1, yN, zN)), V((ob1, yN, zt)), V((ob0, yN, zt))], "surround", V((0, -1, 0)))
        _vq(vx, [V((ob0, yS, zS)), V((ob1, yS, zS)), V((ob1, yS, zt)), V((ob0, yS, zt))], "surround", V((0, 1, 0)))
        n_e = 6
        for (s, nx) in ((ob0, 1.0), (ob1, -1.0)):
            for q in range(n_e):
                t0, t1 = oa0 + (oa1 - oa0) * q / n_e, oa0 + (oa1 - oa0) * (q + 1) / n_e
                p0, p1 = _vpt(H, t0, s, r), _vpt(H, t1, s, r)
                _vq(vx, [p0, p1, V((s, p1.y, zt)), V((s, p0.y, zt))], "surround", V((nx, 0, 0)))
        night = bool(cfg.get("night"))
        fx.poly([V((ob0, yS, zt)), V((ob1, yS, zt)), V((ob1, yN, zt)), V((ob0, yN, zt))], "night_sky" if night else "sky",
                [(0, 0)] * 4, (0, 0, -1), P.UNLIT)
        if night:   # C5M W2 night look (user 2026-11-26: stars in the skylights, not a blue sky)
            B.setdefault("skylight_stars", []).extend(skylight_stars(cfg, ob0, ob1, yS, yN, zt - 0.03, len(slots)))
        portals.append(dict(pos=((ob0 + ob1) / 2, 0.0, zt + 0.02), size=max(ob1 - ob0, yN - yS), dir=(0, 0, -1)))
        slots.append((round(ob0, 3), round(ob1, 3), round(yS, 3), round(yN, 3)))
    # lunettes: the end walls above the cornice, under the vault (plain dressed stone, light-mapped: vertex light on
    # a flat 9 m wall read as patches)
    n_l = 40
    for (x, nx) in ((-hx, 1.0), (hx, -1.0)):
        for k in range(n_l):
            t0, t1 = math.pi * k / n_l, math.pi * (k + 1) / n_l
            y0, y1 = hy * math.cos(t0) if k == 0 else r * math.cos(t0), hy * math.cos(t1) if k == n_l - 1 else r * math.cos(t1)
            G.planar(B["lm"], [V((x, y0, H)), V((x, y1, H)), V((x, r * math.cos(t1), H + r * math.sin(t1))),
                               V((x, r * math.cos(t0), H + r * math.sin(t0)))], "wall", V((nx, 0, 0)),
                     V((0, -nx, 0)), V((0, 0, 1)), ("lunette", nx))
    # the cornice's top (a ledge between the wall and the springing, seen from nowhere but closed for the bake)
    for (y0, y1) in ((r, hy), (-hy, -r)):
        _vq(vx, [V((-hx, y0, H)), V((hx, y0, H)), V((hx, y1, H)), V((-hx, y1, H))], "cornice", (0, 0, 1), step=2.0)
    # bake-only skin behind the vault and the lunettes (the coffer pieces meet in hairline T-junctions; A13)
    ro = r + depth + 0.1
    for b in range(nb):
        s0 = -hx - 0.3 if b == 0 else ribs[b]
        s1 = hx + 0.3 if b == nb - 1 else ribs[b + 1]
        for i in range(n_a):
            if i == crown and cfg.get("skylights", True):
                bb0, bb1 = ribs[b] + rib_w / 2 + beam / 2, ribs[b + 1] - rib_w / 2 - beam / 2
                if bb0 > s0:
                    _varc(occ, H, i * da, (i + 1) * da, s0, bb0, ro, "band", step=2.0)
                if s1 > bb1:
                    _varc(occ, H, i * da, (i + 1) * da, bb1, s1, ro, "band", step=2.0)
                continue
            _varc(occ, H, i * da, (i + 1) * da, s0, s1, ro, "band", step=2.0)
    for (x, nx) in ((-hx - 0.3, 1.0), (hx + 0.3, -1.0)):
        for k in range(32):
            t0, t1 = math.pi * k / 32, math.pi * (k + 1) / 32
            _vq(occ, [V((x, 0, H)), V((x, ro * math.cos(t0), H + ro * math.sin(t0))),
                      V((x, ro * math.cos(t1), H + ro * math.sin(t1))), V((x, 0, H))], "band", V((nx, 0, 0)), step=4.0)
    report = dict(vault=dict(radius=round(r, 3), crown=round(H + r, 3), bays=nb, coffers=made), skylights=slots)
    return report, portals, ribs


def gallery_pilasters(B, R, cfg, ribs, cz):
    """C5M: a pilaster under each interior rib on the two long walls (from the floor to the cornice), skipped where a
    door's surround would meet it. Returns the count."""
    vx = B["vx"]
    w, proud = cfg.get("ribWidth", 0.7), cfg.get("pilasterProud", 0.16)
    n = 0
    for wall in ("North", "South"):
        o, U, N, L = R.wall_frame(wall)
        Z = V((0, 0, 1))
        P0, U_, N_ = V(o), V(U), V(N)
        pt = lambda u, v, d, P0=P0, U_=U_, N_=N_: P0 + U_ * u + Z * v - N_ * d
        holes = R.door_holes(wall)
        for xr in ribs[1:-1]:
            u = xr - P0.x
            clear = w / 2 + 0.12
            if any(u + clear > h[0] - h[4].get("frameThickness", 0.15) - ARCH_W and
                   u - clear < h[1] + h[4].get("frameThickness", 0.15) + ARCH_W for h in holes):
                continue
            pilaster(vx, pt, U_, Z, N_, u, 0.0, cz, w=w, proud=proud, base_h=0.4, cap_h=0.24)
            n += 1
    return n


# ------------------------------------------------------------------------------------------------ C5M approach court

def approach_court(B, R, cfg):
    """C5M (S1): the open processional court in front of the monument, sunk one storey below the outer ground. Within
    reach everything stands on the gameplay planes (floor, the three walls, the facade): the walls rise to the grade
    (cfg grade, 6 m) under a coping, then step back above reach as gradins (stepped terraces) up to the outer ground,
    which runs off to the horizon (vertex-lit, never reached: the collision walls stay where they are). The north wall
    is the monument's facade, wider and taller than the court: a giant arch outline on two piers (kept clear of the
    door figure's sight lines: the door zone stays a plain wall on the gameplay plane), a crowning entablature.
    A concealed door (Ch5 §2.3) is cut as a real opening with a stone infill flush with the wall (same light-map chart)
    that the compiler splits into "Conceal_<socketId>" (the style puts it on the ConcealPanel, which the reveal hides).
    No surround / nameplate bed: the door must read as wall until the figure is real. Returns the rig."""
    lm, vx = B["lm"], B["vx"]
    if R.ceiling:
        raise ValueError(f"{R.id}: an approach court is open to the sky")
    hx, hy, H = R.sx / 2, R.sy / 2, R.H
    G0 = cfg.get("grade", 6.0)
    n_st, rise, tread = cfg.get("gradins", 3), cfg.get("gradinRise", 1.0), cfg.get("gradinTread", 1.4)
    out_w = cfg.get("groundReach", 40.0)
    FW, FH = cfg.get("facadeHalfWidth", 22.0), cfg.get("facadeHeight", 21.0)
    for d in R.doors:
        if d["wall"] != "North":
            raise ValueError(f"{R.id}: an approach court has doors only in its north facade ({d['socketId']})")
    Z = V((0, 0, 1))
    # floor: paving, with a darker processional strip down the axis to the facade
    strip = cfg.get("stripWidth", 3.0) / 2
    G.grid_rect(lm, (-hx, -hy, 0), (1, 0, 0), (0, 1, 0), R.sx, R.sy, [(hx - strip, hx + strip, 0, R.sy)], "slab_floor",
                (0, 0, 1), "floor")
    G.grid_rect(lm, (-strip, -hy, 0), (1, 0, 0), (0, 1, 0), 2 * strip, R.sy, [], "bank_floor", (0, 0, 1), "floor")
    # the three court walls up to the grade
    for wall in ("East", "West", "South"):
        o, U, N, L = R.wall_frame(wall)
        G.grid_rect(lm, o, U, Z, L, G0, [], "wall", -N, ("wall", wall))
    # coping cornice round the court at the grade (the facade's string course on the north side)
    cd = cfg.get("copingDepth", 0.35)
    ring_sweep(vx, hx, hy, G0 - 0.5, cornice_profile(0.5, cd), "cornice", step=0.5, skip=((0, 1),))
    # gradins: ring k (E, W, S strips) - riser on the plane k*tread out, tread at G0 + (k+1) rise
    for k in range(n_st + 1):
        off, z0 = k * tread, G0 + k * rise
        if k < n_st:
            z1 = z0 + rise
            # risers (face the court)
            G.grid_rect(lm, (hx + off, -hy - off, z0), (0, 1, 0), Z, R.sy + off, rise, [], "riser", (-1, 0, 0), ("riser", k, "E"))
            G.grid_rect(lm, (-hx - off, hy, z0), (0, -1, 0), Z, R.sy + off, rise, [], "riser", (1, 0, 0), ("riser", k, "W"))
            G.grid_rect(lm, (-hx - off, -hy - off, z0), (1, 0, 0), Z, R.sx + 2 * off, rise, [], "riser", (0, 1, 0), ("riser", k, "S"))
            # treads
            o2 = off + tread
            G.grid_rect(lm, (hx + off, -hy - o2, z1), (1, 0, 0), (0, 1, 0), tread, R.sy + o2, [], "tread", (0, 0, 1), ("tread", k, "E"))
            G.grid_rect(lm, (-hx - o2, -hy - o2, z1), (1, 0, 0), (0, 1, 0), tread, R.sy + o2, [], "tread", (0, 0, 1), ("tread", k, "W"))
            G.grid_rect(lm, (-hx - off, -hy - o2, z1), (1, 0, 0), (0, 1, 0), R.sx + 2 * off, tread, [], "tread", (0, 0, 1), ("tread", k, "S"))
    # the outer ground (vertex-lit: seen only at a grazing angle over the top gradin, never reached)
    og, zg = n_st * tread, G0 + n_st * rise
    for (x0, x1, y0, y1) in ((hx + og, hx + out_w, -hy - out_w, hy), (-hx - out_w, -hx - og, -hy - out_w, hy),
                             (-hx - og, hx + og, -hy - out_w, -hy - og)):
        _vq(vx, [V((x0, y0, zg)), V((x1, y0, zg)), V((x1, y1, zg)), V((x0, y1, zg))], "bank_floor", (0, 0, 1), step=4.0)
    # ---- the facade (north): a plane wider and taller than the court, the door cut through it
    o = V((-FW, hy, 0))
    U = V((1, 0, 0))
    Nf = V((0, 1, 0))
    holes = [(h[0] - hx + FW, h[1] - hx + FW, h[2], h[3]) for h in R.door_holes("North")]
    G.grid_rect(lm, o, U, Z, 2 * FW, FH, holes, "wall", -Nf, ("wall", "North"))
    infill = []
    for (u0, u1, v0, v1, d) in R.door_holes("North"):
        if not d.get("concealed"):
            continue
        a = len(lm.faces)
        x0, x1 = u0 - hx, u1 - hx
        G.planar(lm, [V((x0, hy, v0)), V((x1, hy, v0)), V((x1, hy, v1)), V((x0, hy, v1))], "wall", -Nf, U, Z, ("wall", "North"))
        infill.append((d["socketId"], a, len(lm.faces)))
    B["infills"] = infill
    door_reveals_and_closets(B, R, "North", *R.wall_frame("North")[:3], R.door_holes("North"))
    pt = lambda u, v, d: V((u, hy - d, v))
    # giant arch outline: two piers and a semicircular band (clear of the door figure's strokes: |x| >= pierX)
    px, pw, pp = cfg.get("pierX", 5.6), cfg.get("pierWidth", 1.2), cfg.get("pierProud", 0.25)
    spring = cfg.get("archSpring", 10.0)
    for sx in (-1, 1):
        pilaster(vx, pt, U, Z, Nf, sx * px, 0.0, spring, w=pw, proud=pp, base_h=0.6, cap_h=0.35)
    ri, ro = px - pw / 2, px + pw / 2
    n_a = 48
    for k in range(n_a):
        t0, t1 = math.pi * k / n_a, math.pi * (k + 1) / n_a
        c0, s0, c1, s1 = math.cos(t0), math.sin(t0), math.cos(t1), math.sin(t1)
        P_ = lambda r, c, s_, d: V((r * c, hy - d, spring + r * s_))
        _vq(vx, [P_(ri, c0, s0, pp), P_(ro, c0, s0, pp), P_(ro, c1, s1, pp), P_(ri, c1, s1, pp)], "pilaster", -Nf)
        _vq(vx, [P_(ri, c0, s0, 0), P_(ri, c1, s1, 0), P_(ri, c1, s1, pp), P_(ri, c0, s0, pp)], "pilaster",
            V((-(c0 + c1) / 2, 0, -(s0 + s1) / 2)))
        _vq(vx, [P_(ro, c0, s0, 0), P_(ro, c0, s0, pp), P_(ro, c1, s1, pp), P_(ro, c1, s1, 0)], "pilaster",
            V(((c0 + c1) / 2, 0, (s0 + s1) / 2)))
    # crowning entablature across the facade: architrave, a dark frieze, a deep cornice
    for (z0, z1, dp, key) in ((FH - 2.6, FH - 1.9, 0.30, "entab"), (FH - 1.9, FH - 0.8, 0.18, "band"),
                              (FH - 0.8, FH - 0.35, 0.55, "cornice"), (FH - 0.35, FH, 0.75, "cornice")):
        _cbox(vx, pt, U, Z, Nf, -FW, FW, z0, z1, 0.0, dp, key, ("front", "top", "bottom"))
    # the sky: an unlit dome over the court (the style's camera background is the interiors' near-black), banded from
    # the horizon to the zenith; a skirt down to the floor level closes it under the outer ground's edge
    SR = cfg.get("skyRadius", 160.0)
    night = bool(cfg.get("night"))
    sky_pre = "nsky_g" if night else "sky_g"
    n_s, n_r = 64, 32
    ring = lambda e: [V((SR * math.cos(e) * math.cos(2 * math.pi * i / n_s), SR * math.cos(e) * math.sin(2 * math.pi * i / n_s),
                         SR * math.sin(e))) for i in range(n_s)]
    for j in range(n_r):
        e0, e1 = (math.pi / 2) * j / n_r, (math.pi / 2) * (j + 1) / n_r
        r0, r1 = ring(e0), ring(e1)
        key = f"{sky_pre}{min(31, int(32 * (j + 0.5) / n_r))}"
        for i in range(n_s):
            q = [r0[i], r0[(i + 1) % n_s], r1[(i + 1) % n_s], r1[i]]
            B["fx"].poly(q, key, [(0, 0)] * 4, -(q[0] + q[2]) / 2, P.UNLIT)
    r0 = ring(0.0)
    for i in range(n_s):
        a, b = r0[i], r0[(i + 1) % n_s]
        B["fx"].poly([a - V((0, 0, SR * 0.2)), b - V((0, 0, SR * 0.2)), b, a], sky_pre + "0", [(0, 0)] * 4, -(a + b) / 2, P.UNLIT)
    hidden_fixtures = stone_fixtures(B, R, cfg)
    lights = []
    if cfg.get("bouncePower", 0.0) > 0:        # the sunlit paving's warm bounce on the shaded walls
        lights.append(dict(kind="area", pos=(0, 0, 0.3), dir=(0, 0, 1), size=min(R.sx, R.sy) * 0.7,
                           power=cfg["bouncePower"], colour=_col(cfg, "bounceColour", (1.0, 0.90, 0.78))))
    report = dict(grade=G0, gradins=n_st, outerGround=round(zg, 3), facade=dict(halfWidth=FW, height=FH),
                  infills=[i[0] for i in infill], stoneFixtures=len(hidden_fixtures))
    rig = dict(lights=lights, sky=True, sun=True, portals=[], hidden_fixtures=hidden_fixtures, hidden_parts=[],
               report=report)
    if night:
        # C5M night (S1): stars and the moon on the dome, a bronze lantern on each facade pier (the court never goes
        # black: the lanterns light the door zone and the paving in front of it)
        rig["stars"] = court_stars(cfg, SR * 0.97)
        report["stars"] = len(rig["stars"])
        mt = cfg.get("sun")
        if mt and cfg.get("moonDisc", 1.6) > 0:
            md = -V((mt["x"], mt["z"], mt["y"])).normalized()          # Unity travel -> Blender, towards the moon
            if md.z > 0.05:
                c = md * SR * 0.96
                r_ = SR * 0.96 * math.tan(math.radians(cfg.get("moonDisc", 1.6)))
                t1 = md.orthogonal().normalized()
                t2 = md.cross(t1).normalized()
                disc = [c + (t1 * math.cos(2 * math.pi * k / 24) + t2 * math.sin(2 * math.pi * k / 24)) * r_ for k in range(24)]
                B["fx"].poly(disc, "moon", [(0, 0)] * 24, tuple(-md), P.EMISSIVE)
                report["moon"] = [round(v, 2) for v in c]
        lz, lp = cfg.get("lanternHeight", 3.4), cfg.get("lanternPower", 90.0)
        for sx in (-1, 1):
            x = sx * px
            f = hy - pp - 0.004                                         # the pier's front face
            a, b = V((0.16, 0, 0)), V((0, 0, 0.26))
            c = V((x, f, lz))
            B["fx"].poly([c - a - b, c + a - b, c + a + b, c - a + b], "lens", [(0, 0)] * 4, (0, -1, 0), P.EMISSIVE)
            _cbox(vx, pt, U, Z, Nf, x - 0.24, x + 0.24, lz + 0.26, lz + 0.36, pp, pp + 0.16, "brass",
                  ("front", "top", "bottom", "left", "right"))
            lights.append(dict(kind="area", pos=(x, f - 0.3, lz), dir=(0, -0.6, -1), size=0.5, power=lp,
                               colour=_col(cfg, "lanternColour", (1.0, 0.62, 0.32))))
        report["lanterns"] = 2
        report["night"] = True
        if cfg.get("sunColour"):
            rig["sunColour"] = tuple(cfg["sunColour"])
        if cfg.get("skyColour"):
            rig["skyColour"] = tuple(cfg["skyColour"])
    return rig


def court_stars(cfg, radius):
    """C5M (S1 night): field stars over the court's sky dome (Blender axes, the court's centre), elevations 5-90 deg,
    in build_stars' format; magnitudes and colours as skylight_stars; cfg starCount (default 900), seeded."""
    import random
    rng = random.Random(cfg.get("starSeed", 23) * 7919)
    lo, hi, kk = 0.5, cfg.get("starFaintest", 6.0), 0.42
    out = []
    for _ in range(int(cfg.get("starCount", 900))):
        z = math.sin(math.radians(5.0)) + (1 - math.sin(math.radians(5.0))) * rng.random()   # uniform on the cap
        az = 2 * math.pi * rng.random()
        rr = math.sqrt(max(0.0, 1 - z * z))
        p = (radius * rr * math.cos(az), radius * rr * math.sin(az), radius * z)
        a, b = 10 ** (kk * lo), 10 ** (kk * hi)
        m = math.log10(a + (b - a) * rng.random()) / kk
        t = rng.random()
        c = (0.82 + 0.18 * t, 0.86 + 0.08 * t, 1.0) if rng.random() < 0.6 else (1.0, 0.90 + 0.06 * t, 0.78 + 0.12 * t)
        out.append((p, 10 ** (-0.4 * m), c, rng.random(), 0, -1.0))
    return out


# ------------------------------------------------------------------------------------------------ box room

def box_room(B, R, cfg):
    hx, hy, H = R.sx / 2, R.sy / 2, R.H
    floor_key = cfg.get("floor", "slab_floor")
    G.grid_rect(B["lm"], (-hx, -hy, 0), (1, 0, 0), (0, 1, 0), R.sx, R.sy, [], floor_key, (0, 0, 1), "floor")
    # A5 (review ③): a crown cornice under the ceiling instead of A4's thin dark band, kept above the door niches
    all_holes = [h for w in ("North", "South", "East", "West") for h in R.door_holes(w)]
    cz = H - cfg.get("corniceHeight", 0.24)
    # C5M: a high door (S3's at 6 m, D1's at 20 m) may lose its attic + nameplate bed (door_niche drops them when they
    # would reach the cornice); only the architrave itself must stay under the cornice
    arch_top = max((h[3] + h[4].get("frameThickness", 0.15) + ARCH_W for h in all_holes), default=0.0)
    if arch_top > cz - 0.02:
        raise ValueError(f"{R.id}: a door surround reaches the cornice (surround top {arch_top:.2f} m, cornice {cz:.2f} m)")
    cd = cfg.get("corniceDepth", 0.18)
    portals, wins = [], 0
    for wall in ("North", "South", "East", "West"):
        o, U, N, L = R.wall_frame(wall)
        holes = R.door_holes(wall)
        whs = R.window_holes(wall)
        ahs = R.aperture_holes(wall)
        if any(w[3] > cz - 0.02 for w in whs + ahs):
            raise ValueError(f"{R.id}: a {wall} window / aperture reaches the cornice")
        Zv = V((0, 0, 1))
        G.grid_rect(B["lm"], o, U, Zv, L, cz, [h[:4] for h in holes + whs + ahs] + bed_rects(holes, cz - 0.01), "wall", -N, ("wall", wall))
        door_reveals_and_closets(B, R, wall, o, U, N, holes)
        door_niche(B, R, wall, o, U, N, holes, cz - 0.01)
        for wh in whs:
            portals.append(window_reveal(B, R, o, U, N, wh))
            if wall in cfg.get("windowSleeves", ()):
                a_ = len(B["vx"].faces)
                window_sleeve(B, R, o, U, N, wh, cfg.get("sleeveDepth", 0.7), cfg.get("sleeveSplay", 0.12), portals[-1])
                # C5M courtyard: the sleeve stands outside the wall in the noon sun; court sleeveLightScale tames it
                B["vx"].__dict__.setdefault("_sleeve_ranges", []).append((a_, len(B["vx"].faces)))
            wins += 1
        for ah in ahs:
            portals.append(window_reveal(B, R, o, U, N, ah, frame=False))
    n_court = 0
    if cfg.get("court"):
        a_ = len(B["vx"].faces)
        n_court = court(B, R, dict(cfg["court"], _night=bool(cfg.get("night"))))
        # C5M courtyard: the court's faces as a range of the vertex-lit object, so the compiler can scale their baked
        # light (court lightScale) to sit with the pavilions' run-time-lit outsides
        B["vx"]._court_range = (a_, len(B["vx"].faces))
    bp = cfg.get("backPanel")
    if bp:
        # C5M look pass (E5): a low pale panel behind the plate on a set-back dark foot; the light under its edge is the
        # run-time BoulleePlateGlow (same x / half width). The player cannot enter this room: no collider needed.
        x_, h_, t_ = bp["x"], bp["half"], bp.get("thick", 0.28)
        _vbox(B["vx"], V((x_ + 0.06, -h_ + 0.06, 0)), V((x_ + t_ - 0.06, h_ - 0.06, 0.09)), "darkstone", skip=("-z", "+z"))
        _vbox(B["vx"], V((x_, -h_, 0.09)), V((x_ + t_, h_, bp.get("height", 0.95))), "coping", skip=())
    ring_sweep(B["vx"], hx, hy, cz, cornice_profile(H - cz, cd), "cornice", step=0.3)
    if not R.ceiling:
        raise ValueError(f"{R.id}: box rooms need a ceiling (open rooms have no sky model yet)")
    sky = R.skylights()
    vault = cfg.get("form") == "vaultGallery"
    if vault:
        # C5M (W1 / E1): the barrel vault above the gameplay ceiling instead of the flat coffered ceiling
        if sky:
            raise ValueError(f"{R.id}: a vaulted gallery has its own crown skylights (no ceiling apertures)")
        vreport, vportals, ribs = gallery_vault(B, R, cfg, H, cd)
        portals += vportals
        coffers = vreport["vault"]["coffers"]
        pilasters = gallery_pilasters(B, R, cfg, ribs, cz)
    else:
        # coffered (panelled) ceiling inside the cornice: about 1.9 m coffers, 0.22 m beams, 0.14 m deep
        n_x, n_y = max(1, round((R.sx - 2 * cd) / 1.9)), max(1, round((R.sy - 2 * cd) / 1.9))
        coffers = coffered_ceiling(B, -hx + cd, hx - cd, -hy + cd, hy - cd, H, n_x, n_y, 0.22, cfg.get("cofferDepth", 0.14),
                                   holes=[k[:4] for k in sky])
    for k in sky:
        portals.append(skylight_shaft(B, H, k, cfg.get("skylightThroat", 1.2), cfg))
    # C5M: a long room gets a row of ceiling lamps along its long axis (one per square bay; a square room keeps one)
    n_l = max(1, round(max(R.sx, R.sy) / min(R.sx, R.sy)))
    along = V((1, 0, 0)) if R.sx >= R.sy else V((0, 1, 0))
    span = max(R.sx, R.sy)
    lights = [dict(kind="area", pos=tuple(along * (span * ((k + 0.5) / n_l - 0.5)) + V((0, 0, H - 0.05))), dir=(0, 0, -1),
                   size=min(R.sx, R.sy) * 0.5, power=cfg.get("lampPower", 260.0) / n_l, colour=(1.0, 0.92, 0.80))
              for k in range(n_l)] if cfg.get("lampPower", 0.0 if vault else 260.0) > 0 else []
    if vault and cfg.get("vaultFillPower", 0.0) > 0:
        # the sunlit floor's glow up into the vault (the coffers' lower steps read as lit rims, as in the bridge hall)
        lights.append(dict(kind="area", pos=(0, 0, 1.0), dir=(0, 0, 1), size=min(R.sx, R.sy) * 0.8,
                           power=cfg["vaultFillPower"], colour=_col(cfg, "vaultFillColour", (1.0, 0.92, 0.80))))
    lights += wall_sconces(B, R, cfg)
    hidden_fixtures = stone_fixtures(B, R, cfg)
    n_lamps = 0
    if vault and cfg.get("nightLamps"):
        # C5M night look (W1 / E1): a bronze lantern on each pilaster, as in the W2 library
        lamp_lights, n_lamps = library_night_lamps(B["vx"], R, cfg, [], hx, hy, cz, ribs,
                                                   proud=cfg.get("pilasterProud", 0.16))
        lights += lamp_lights
    if cfg.get("bouncePower", 0.0) > 0:       # the lit floor's warm bounce, so the cornice and coffers are not dead black
        lights.append(dict(kind="area", pos=(0, 0, 0.3), dir=(0, 0, 1), size=min(R.sx, R.sy) * 0.6,
                           power=cfg["bouncePower"], colour=(1.0, 0.90, 0.78)))
    report = dict(coffers=coffers, windows=wins, skylights=[k[4]["id"] for k in sky])
    if n_court:
        report["court"] = n_court
    wall_aps = [a["id"] for a in R.apertures if a.get("wall") != "Ceiling"]
    if wall_aps:
        report["wallApertures"] = wall_aps
    if vault:
        report.update(vreport)
        report["pilasters"] = pilasters
    if cfg.get("night"):
        # A6: the room is dark; each door gets a warm downlight (a lens just under the ceiling, 0.55 m out from the
        # wall) that lights its surround, threshold and the floor in front; doorLamps {socketId: W} picks the one
        # that leads on (brighter) from the others
        lamp = cfg.get("doorLampPower", 12.0)
        for wall in ("North", "South", "East", "West"):
            o, U, N, L = R.wall_frame(wall)
            for (u0, u1, v0, v1, d) in R.door_holes(wall):
                c = V(o) + V(U) * ((u0 + u1) / 2) - V(N) * 0.55
                t = V(U) * 0.28
                n2 = V(N) * 0.07
                z = H - 0.012
                lens = [c - t - n2 + V((0, 0, z)), c + t - n2 + V((0, 0, z)), c + t + n2 + V((0, 0, z)), c - t + n2 + V((0, 0, z))]
                B["fx"].poly(lens, "lens", [(0, 0)] * 4, (0, 0, -1), P.EMISSIVE)
                dn = V(N) * 0.42 + V((0, 0, -1))
                lights.append(dict(kind="area", pos=tuple(c + V((0, 0, H - 0.06))), dir=tuple(dn), size=0.5,
                                   power=cfg.get("doorLamps", {}).get(d["socketId"], lamp), colour=(1.0, 0.66, 0.36)))
        report["night"] = True
    # C5M: daylight only through skylights / windows (the sun pool under a skylight is baked: the movable stone that
    # may stand in it is not part of the bake, and the gameplay beam is drawn at run time)
    lit = bool(portals)
    hidden = [f"Window_{w['wall']}_{_fmt(w.get('offset', 0.0))}_Frame{e}" for w in R.windows for e in ("L", "R", "Bottom", "Top")]
    hidden += [f"ApertureFrame_{a['id']}_{e}" for a in R.apertures for e in ("Left", "Right", "Bottom", "Top")]
    report["stoneFixtures"] = len(hidden_fixtures)
    if n_lamps:
        report["nightLamps"] = n_lamps
    rig = dict(lights=lights, sky=lit, sun=lit, portals=portals, hidden_fixtures=hidden_fixtures, hidden_parts=hidden,
               report=report)
    if B.get("skylight_stars"):
        rig["stars"] = B["skylight_stars"]
        report["skylightStars"] = len(B["skylight_stars"])
    if cfg.get("sunColour"):
        rig["sunColour"] = tuple(cfg["sunColour"])
    if cfg.get("skyColour"):
        rig["skyColour"] = tuple(cfg["skyColour"])
    return rig


def stone_fixtures(B, R, cfg):
    """C5M: the room's Block fixtures (stairs, slabs, niches) as dressed stone in the shell (vertex-lit; treads pale,
    risers and sides darker). Their greybox renderers are hidden by the style (manifest hiddenFixtures); the colliders
    stay. cfg keepFixtures lists ids left to the greybox / another renderer. Faces against a wall, the floor or the
    ceiling are left out."""
    vx = B["vx"]
    hx, hy, H = R.sx / 2, R.sy / 2, R.H
    keep = set(cfg.get("keepFixtures", []))
    out = []
    E = 0.005
    parts = cfg.get("fixtureParts", False)
    for f in R.fixtures:
        if f.get("type") != "Block" or f["id"] in keep:
            continue
        first = len(vx.faces)
        c, sz = _u2b(f["center"]), _u2b(f["size"])
        lo, hi = c - sz / 2, c + sz / 2
        x0, y0, z0 = lo
        x1, y1, z1 = hi
        if z1 < H - E:
            _vq(vx, [V((x0, y0, z1)), V((x1, y0, z1)), V((x1, y1, z1)), V((x0, y1, z1))], "tread", (0, 0, 1))
        if z0 > E:
            _vq(vx, [V((x0, y0, z0)), V((x0, y1, z0)), V((x1, y1, z0)), V((x1, y0, z0))], "riser", (0, 0, -1))
        if y0 > -hy + E:
            _vq(vx, [V((x0, y0, z0)), V((x1, y0, z0)), V((x1, y0, z1)), V((x0, y0, z1))], "riser", (0, -1, 0))
        if y1 < hy - E:
            _vq(vx, [V((x1, y1, z0)), V((x0, y1, z0)), V((x0, y1, z1)), V((x1, y1, z1))], "riser", (0, 1, 0))
        if x0 > -hx + E:
            _vq(vx, [V((x0, y1, z0)), V((x0, y0, z0)), V((x0, y0, z1)), V((x0, y1, z1))], "riser", (-1, 0, 0))
        if x1 < hx - E:
            _vq(vx, [V((x1, y0, z0)), V((x1, y1, z0)), V((x1, y1, z1)), V((x1, y0, z1))], "riser", (1, 0, 0))
        if parts:
            # C5M (S1): the block's stone leaves the shell as "Stone_<id>", drawn on the block's own greybox renderer
            # (so it stays a separate object: the anamorph paint baker splits paint at object edges, and a stele in
            # the shell let a paint cell bridge from its face to the facade behind it)
            B.setdefault("fixture_parts", []).append((f["id"], first, len(vx.faces)))
            continue
        out.append(f["id"])
    return out


def wall_sconces(B, R, cfg):
    """C5M: a tall room (cfg sconceSpacing > 0, e.g. D1's 23 m stair well) gets lamps set flush into its walls every
    sconceSpacing metres up, turning round the walls and skipping door openings: a warm lens in the wall (emissive, no
    relief, so nothing pokes into the stairs that run along the walls) and an area light just in front of it."""
    sp = cfg.get("sconceSpacing", 0.0)
    if sp <= 0:
        return []
    out = []
    walls = ["East", "South", "West", "North"]
    z, k = sp, 0
    while z < R.H - 1.0:
        for tries in range(4):
            wall = walls[(k + tries) % 4]
            o, U, N, L = R.wall_frame(wall)
            u = L / 2
            if not any(h[0] - 0.6 < u < h[1] + 0.6 and h[2] - 0.6 < z < h[3] + 0.6 for h in R.door_holes(wall)):
                break
        o, U, N = V(o), V(U), V(N)
        c = o + U * u + V((0, 0, z)) - N * 0.003
        a, b = U * 0.22, V((0, 0, 0.12))
        # look2 (D1 rhythm): sconceGains scales each sconce (bottom up); a turned-down one keeps a barely warm lens
        gains = cfg.get("sconceGains", [])
        g = gains[k] if k < len(gains) else 1.0
        B["fx"].poly([c - a - b, c + a - b, c + a + b, c - a + b], "lens" if g >= 0.3 else "lens_dim", [(0, 0)] * 4, tuple(-N), P.EMISSIVE)
        if g > 0:
            out.append(dict(kind="area", pos=tuple(c - N * 0.25), dir=tuple(-N * 0.5 + V((0, 0, -1))), size=0.6,
                            power=cfg.get("sconcePower", 40.0) * g, colour=(1.0, 0.70, 0.42)))
        z += sp
        k += 1
    return out


def _fmt(x):
    """C# float.ToString("0.##") (GreyboxRoomSolver.AddWindow names its frames with it)."""
    s = f"{round(x, 2):.2f}".rstrip("0").rstrip(".")
    return "0" if s in ("-0", "") else s


def window_reveal(B, R, o, U, N, wh, frame=True):
    """C5M: a window through the wall: stone reveals (vertex-lit) from the inner face to the outer, a dark polished
    sill, and a slim dark frame set back in the middle of the wall round the gameplay glass. Returns its sky portal.
    frame=False: an open wall aperture (no glass, so no frame bars), still with its reveals and sill."""
    u0, u1, v0, v1, w = wh
    Z = V((0, 0, 1))
    U, N, P0 = V(U), V(N), V(o)
    t = R.t
    pt = lambda u, v, d: P0 + U * u + Z * v - N * d          # d into the room; -t = the outer face
    vx = B["vx"]
    _vq(vx, [pt(u0, v0, 0), pt(u0, v1, 0), pt(u0, v1, -t), pt(u0, v0, -t)], "surround", U)
    _vq(vx, [pt(u1, v0, 0), pt(u1, v0, -t), pt(u1, v1, -t), pt(u1, v1, 0)], "surround", -U)
    _vq(vx, [pt(u0, v1, 0), pt(u1, v1, 0), pt(u1, v1, -t), pt(u0, v1, -t)], "surround", -Z)
    _cbox(vx, pt, U, Z, N, u0 - 0.06, u1 + 0.06, v0 - 0.05, v0, -t, 0.06, "sill", ("front", "top", "left", "right"), c=0.008)
    f, fd = 0.05, 0.04                                         # frame bars round the pane (centre plane of the wall)
    dm = -t / 2
    for (a0, a1, b0, b1) in ((u0, u0 + f, v0, v1), (u1 - f, u1, v0, v1), (u0, u1, v0, v0 + f), (u0, u1, v1 - f, v1)) if frame else ():
        _cbox(vx, pt, U, Z, N, a0, a1, b0, b1, dm - fd, dm + fd, "band", ("front", "top", "bottom", "left", "right"))
    c = pt((u0 + u1) / 2, (v0 + v1) / 2, -t - 0.05)
    return dict(pos=tuple(c), size=max(u1 - u0, v1 - v0), shape="RECTANGLE", size_x=u1 - u0, size_y=v1 - v0, dir=tuple(-N))


def court(B, R, c):
    """C5M look pass (Ch5_Study_v1 §7, user chose A): what E1's east windows look out on. A ground plane, and under
    each pavilion a fixed two-tier podium (it never scales: the pavilion grows and shrinks on it) with the footprints of
    its three sizes cut into the upper tier as dark lines (outer wall faces at x1/2, x1, x2), so the change of size reads
    against something that stays. cfg court {"ground": [x0, x1, z0, z1] Unity room-local, "groundY", "pavilions":
    [[x, z], ...] room-local floor centres, "size": interior m at x1, "wall": m, "tiers": [[half, top y], ...], "line": m}.
    Vertex-lit (the bake's own near-vertical sun); never a collider. Returns the pavilion count."""
    vx = B["vx"]
    gy = c.get("groundY", -0.65)
    x0, x1, z0, z1 = c["ground"]
    _vq(vx, [V((x0, z0, gy)), V((x1, z0, gy)), V((x1, z1, gy)), V((x0, z1, gy))], "court_ground", (0, 0, 1), step=3.0)
    size, wall, lw = c.get("size", 8.0), c.get("wall", 0.25), c.get("line", 0.07)
    tiers = c.get("tiers", [[10.5, -0.35], [9.5, -0.05]])
    for (px, pz) in c["pavilions"]:
        lo_y = gy
        for (h, top) in tiers:
            _vbox(vx, (px - h, pz - h, lo_y), (px + h, pz + h, top), "court_riser", skip=("-z", "+z"), step=1.0)
            _vq(vx, [V((px - h, pz - h, top)), V((px + h, pz - h, top)), V((px + h, pz + h, top)), V((px - h, pz + h, top))],
                "court_podium", (0, 0, 1), step=1.0)
            lo_y = top
        top = tiers[-1][1]
        kerb = c.get("kerb", 0.12)     # raised dark kerbs: a flat line vanishes from E1's eye height at 10-20 m
        for k in (0.5, 1.0, 2.0):
            o_, i_ = (size / 2 + wall) * k, (size / 2 + wall) * k - lw
            for (a0, a1, b0, b1) in ((-o_, o_, -o_, -i_), (-o_, o_, i_, o_), (-o_, -i_, -i_, i_), (i_, o_, -i_, i_)):
                _vbox(vx, (px + a0, pz + b0, top), (px + a1, pz + b1, top + kerb), "court_line", skip=("-z",), step=2.0)
    for (wx0, wx1, wz0, wz1) in c.get("walks", ()):
        _court_walk(vx, wx0, wx1, wz0, wz1, gy, c.get("walkRise", 0.04))
    for st in c.get("steps", ()):
        _vbox(vx, (st[0], st[2], gy), (st[1], st[3], st[4]), "court_walk", skip=("-z",), step=1.0)
    for sh in c.get("shells", ()):
        _court_shell(vx, sh, gy)
    if c.get("enclosure"):
        _court_enclosure(vx, c["enclosure"], gy)
    if c.get("sky"):
        _court_sky(B, c, gy, bool(c.get("_night")))
    return len(c["pavilions"])


# C5M E-zone courtyard (brief Documentation/ArtBible/briefs/C5_E_Courtyard.md, user approved the blockout 2026-12-05):
# what E1's four windows look out on. All in E1's frame (Unity room-local x, z -> Blender x, y), vertex-lit with E1's
# own bake (sun + sky), never a collider; the sky box is unlit fx (out of the bake).

def _court_walk(vx, x0, x1, z0, z1, gy, rise):
    """A pale walk between two fixed things (a podium's edge, a door): a slab `rise` proud of the paving with a dark
    kerb line along both long sides (reads at 10-40 m from E1's eye where a flat change of tone would not)."""
    _vbox(vx, (x0, z0, gy), (x1, z1, gy + rise), "court_walk", skip=("-z",), step=1.5)
    kw = 0.16
    if x1 - x0 >= z1 - z0:
        for (a, b) in ((z0 - kw, z0), (z1, z1 + kw)):
            _vbox(vx, (x0, a, gy), (x1, b, gy + rise + 0.02), "court_kerb", skip=("-z",), step=1.5)
    else:
        for (a, b) in ((x0 - kw, x0), (x1, x1 + kw)):
            _vbox(vx, (a, z0, gy), (b, z1, gy + rise + 0.02), "court_kerb", skip=("-z",), step=1.5)


def _court_wall_face(vx, p0, U, N, L, z0, z1, holes, key, step):
    """The face of a court wall: [0, L] along U x [z0, z1] up, minus holes (u0, u1, v0, v1 absolute heights), cut into
    the fewest rectangles (_uncovered) and then into vertex-lit cells."""
    Z = V((0, 0, 1))
    for (a, b, c, d) in _uncovered(0.0, L, z0, z1, holes):
        _vq(vx, [p0 + U * a + Z * c, p0 + U * b + Z * c, p0 + U * b + Z * d, p0 + U * a + Z * d], key, N, step=step)


def _court_recess(vx, p0, U, N, u0, u1, v0, v1, depth, key, back_key):
    """A rectangular recess (blind niche) `depth` into the face at p0 + U u + Z v: back, sides, head (soffit), sill."""
    Z = V((0, 0, 1))
    P_ = lambda u, v, d: p0 + U * u + Z * v - N * d
    _vq(vx, [P_(u0, v0, depth), P_(u1, v0, depth), P_(u1, v1, depth), P_(u0, v1, depth)], back_key, N, step=1.2)
    _vq(vx, [P_(u0, v0, 0), P_(u0, v0, depth), P_(u0, v1, depth), P_(u0, v1, 0)], key, U, step=0.6)
    _vq(vx, [P_(u1, v0, depth), P_(u1, v0, 0), P_(u1, v1, 0), P_(u1, v1, depth)], key, -U, step=0.6)
    _vq(vx, [P_(u0, v1, 0), P_(u0, v1, depth), P_(u1, v1, depth), P_(u1, v1, 0)], key, -Z, step=0.6)
    _vq(vx, [P_(u0, v0, depth), P_(u0, v0, 0), P_(u1, v0, 0), P_(u1, v0, depth)], key, Z, step=0.6)


def _court_enclosure(vx, e, gy):
    """The 12 m wall round the court, inner faces only (nobody stands outside it): a dark plinth with a wash, the
    coursed body with a row of tall blind niches (the long, unbroken Boullee wall given a slow rhythm and the sun's
    shadow lines), a proud string course, a plain frieze and a deep crown cornice. enclosure {"inner": [x0, x1, z0, z1]
    Unity room-local, "top", "plinth", "string", "cornice", "corniceDepth", "niche": {"width", "spacing", "top",
    "depth"}, "skip": [[wall, u0, u1], ...] spans with no niche (e.g. behind E1)}."""
    x0, x1, z0, z1 = e["inner"]
    ox, oy, hx, hy = (x0 + x1) / 2, (z0 + z1) / 2, (x1 - x0) / 2, (z1 - z0) / 2
    top = e.get("top", 12.0)
    ph = e.get("plinth", 1.25)
    zs, sh = e.get("string", 8.4), 0.38
    ch = e.get("cornice", 1.4)
    zc = top - ch
    zp = gy + ph + 0.1
    ring_sweep(vx, hx, hy, gy, [(0.16, 0.0), (0.16, ph), (0.0, ph + 0.1)], "court_plinth", step=1.0, ox=ox, oy=oy)
    ring_sweep(vx, hx, hy, zs, [(0.0, 0.0), (0.12, 0.0), (0.12, 0.30), (0.0, sh)], "court_string", step=1.0, ox=ox, oy=oy)
    ring_sweep(vx, hx, hy, zc, cornice_profile(ch, e.get("corniceDepth", 0.8)), "court_cornice", step=1.0, ox=ox, oy=oy)
    nc = e.get("niche", {})
    nw, sp, nt, nd = nc.get("width", 2.6), nc.get("spacing", 6.4), nc.get("top", 7.6), nc.get("depth", 0.32)
    walls = {"North": (V((x0, z1, 0)), V((1, 0, 0)), V((0, -1, 0)), x1 - x0),
             "South": (V((x1, z0, 0)), V((-1, 0, 0)), V((0, 1, 0)), x1 - x0),
             "East": (V((x1, z1, 0)), V((0, -1, 0)), V((-1, 0, 0)), z1 - z0),
             "West": (V((x0, z0, 0)), V((0, 1, 0)), V((1, 0, 0)), z1 - z0)}
    skips = e.get("skip", [])
    n_niches = 0
    for wall, (p0, U, N, L) in walls.items():
        n = max(0, int((L - 2 * sp) // sp) + 1)
        first = (L - (n - 1) * sp) / 2
        niches = []
        for k in range(n):
            u = first + k * sp
            a, b = u - nw / 2, u + nw / 2
            if any(s[0] == wall and a < s[2] and b > s[1] for s in skips):
                continue
            niches.append((a, b, zp + 0.25, nt))
        _court_wall_face(vx, p0, U, N, L, zp, zs, niches, "court_wall", 1.5)
        _court_wall_face(vx, p0, U, N, L, zs + sh, zc, [], "court_wall", 1.5)
        for (a, b, c_, d) in niches:
            _court_recess(vx, p0, U, N, a, b, c_, d, nd, "court_wall", "court_niche")
        n_niches += len(niches)
    return n_niches


def _court_shell(vx, s, gy):
    """The outside of a room the compiler draws only from within (E5): four coursed walls just outside its own, a dark
    plinth, a cornice and a roof cap, the door cut through with a dark stone surround and reveals back to the room's
    wall. s {"box": [x0, x1, z0, z1] Unity room-local outer faces, "top": roof height, "reveal": m, "doors": [[wall,
    u0, u1, v0, v1], ...] (u along the face as walls run below, v absolute height)}."""
    x0, x1, z0, z1 = s["box"]
    top = s.get("top", 6.9)
    reveal = s.get("reveal", 0.3)
    walls = {"North": (V((x1, z1, 0)), V((-1, 0, 0)), V((0, 1, 0)), x1 - x0),
             "South": (V((x0, z0, 0)), V((1, 0, 0)), V((0, -1, 0)), x1 - x0),
             "East": (V((x1, z0, 0)), V((0, 1, 0)), V((1, 0, 0)), z1 - z0),
             "West": (V((x0, z1, 0)), V((0, -1, 0)), V((-1, 0, 0)), z1 - z0)}
    zp, zk = gy + 1.0, top - 0.55
    Z = V((0, 0, 1))
    for wall, (p0, U, N, L) in walls.items():
        doors = [tuple(d[1:]) for d in s.get("doors", ()) if d[0] == wall]
        surrounds = [(a - 0.55, b + 0.55, gy, d + 0.6) for (a, b, c, d) in doors]
        _court_wall_face(vx, p0, U, N, L, gy, zp, surrounds, "court_plinth", 1.0)
        _court_wall_face(vx, p0, U, N, L, zp, zk, surrounds, "court_wall", 1.0)
        for (sa, sb, sc, sd), (a, b, c, d) in zip(surrounds, doors):
            for (ra, rb, rc, rd) in _uncovered(sa, sb, sc, sd, [(a, b, c, d)]):
                _vq(vx, [p0 + U * ra + Z * rc, p0 + U * rb + Z * rc, p0 + U * rb + Z * rd, p0 + U * ra + Z * rd], "court_door", N, step=0.6)
            P_ = lambda u, v, dd: p0 + U * u + Z * v - N * dd
            _vq(vx, [P_(a, c, 0), P_(a, c, reveal), P_(a, d, reveal), P_(a, d, 0)], "court_door", U, step=0.6)
            _vq(vx, [P_(b, c, reveal), P_(b, c, 0), P_(b, d, 0), P_(b, d, reveal)], "court_door", -U, step=0.6)
            _vq(vx, [P_(a, d, 0), P_(a, d, reveal), P_(b, d, reveal), P_(b, d, 0)], "court_door", -Z, step=0.6)
            _vq(vx, [P_(a, c, reveal), P_(a, c, 0), P_(b, c, 0), P_(b, c, reveal)], "court_door", Z, step=0.6)
    _ring_out(vx, x0, x1, z0, z1, zk, [(0.0, 0.0), (0.12, 0.08), (0.12, 0.25), (0.35, 0.33), (0.35, 0.55)], "court_cornice")
    _vq(vx, [V((x0 - 0.35, z0 - 0.35, top)), V((x1 + 0.35, z0 - 0.35, top)), V((x1 + 0.35, z1 + 0.35, top)), V((x0 - 0.35, z1 + 0.35, top))],
        "court_cornice", (0, 0, 1), step=2.0)


def _ring_out(vx, x0, x1, z0, z1, zb, profile, key, step=0.8):
    """ring_sweep's mirror for a free-standing block: a profile [(d, z)] with d OUT from the faces of the box
    [x0, x1] x [z0, z1] (Blender x, y), swept round it from height zb, mitred, faces looking out."""
    for (d0, h0), (d1, h1) in zip(profile[:-1], profile[1:]):
        dd, dz = d1 - d0, h1 - h0
        L = math.hypot(dd, dz)
        if L < 1e-6:
            continue
        nd, nz = dz / L, -dd / L          # out for a rising face, down for an overhang
        for (wx, wy) in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            def corner(d, h, side):
                if wy != 0:
                    x = (x0 - d) if side < 0 else (x1 + d)
                    return V((x, (z1 + d) if wy > 0 else (z0 - d), zb + h))
                y = (z0 - d) if side < 0 else (z1 + d)
                return V(((x1 + d) if wx > 0 else (x0 - d), y, zb + h))
            q = [corner(d0, h0, -1), corner(d0, h0, 1), corner(d1, h1, 1), corner(d1, h1, -1)]
            _vq(vx, q, key, V((wx * nd, wy * nd, nz)), step)


def _court_sky(B, c, gy, night):
    """An unlit box of sky fitted over the court walls (what the windows see instead of S1's 160 m dome or the
    camera's black): walls from just under the cornice top up to `height`, and a lid; each cell takes the sky band of
    its elevation seen from `eye` (E1's windows), so the box reads as a dome. Night: the moonlit bands and field stars
    (bshapes.court_stars, moved onto the box). sky {"box": [x0, x1, z0, z1], "from", "height", "eye": [x, z, y],
    "cell", "stars", "starFloorDeg"}."""
    s = c["sky"]
    x0, x1, z0, z1 = s["box"]
    y0, y1 = s.get("from", 11.9), s.get("height", 80.0)
    ex, ez, ey = s.get("eye", [6.0, 0.0, 1.6])
    eye = V((ex, ez, ey))
    pre = "nsky_g" if night else "sky_g"
    cell = s.get("cell", 6.0)

    def band(p):
        d = p - eye
        el = math.degrees(math.atan2(d.z, math.hypot(d.x, d.y)))
        return f"{pre}{max(0, min(31, int(32 * el / 90.0)))}"

    def grid(p0, du, dv, nrm):
        nu, nv = max(1, math.ceil(du.length / cell)), max(1, math.ceil(dv.length / cell))
        for i in range(nu):
            for j in range(nv):
                q = [p0 + du * (i / nu) + dv * (j / nv), p0 + du * ((i + 1) / nu) + dv * (j / nv),
                     p0 + du * ((i + 1) / nu) + dv * ((j + 1) / nv), p0 + du * (i / nu) + dv * ((j + 1) / nv)]
                B["fx"].poly(q, band(sum(q, V()) / 4), [(0, 0)] * 4, nrm, P.UNLIT)

    up = V((0, 0, y1 - y0))
    grid(V((x0, z1, y0)), V((x1 - x0, 0, 0)), up, (0, -1, 0))
    grid(V((x1, z0, y0)), V((x0 - x1, 0, 0)), up, (0, 1, 0))
    grid(V((x1, z1, y0)), V((0, z0 - z1, 0)), up, (-1, 0, 0))
    grid(V((x0, z0, y0)), V((0, z1 - z0, 0)), up, (1, 0, 0))
    grid(V((x0, z0, y1)), V((x1 - x0, 0, 0)), V((0, z1 - z0, 0)), (0, 0, -1))
    if night and s.get("stars", True):
        lo, hi = V((x0, z0, y0)), V((x1, z1, y1))
        out = []
        for (p, flux, col, ph, kind, rv) in court_stars(c, 1.0):
            d = V(p)
            if d.z < math.sin(math.radians(s.get("starFloorDeg", 18.0))):
                continue                     # under the wall tops from the windows: hidden anyway
            ts = [((hi[k] if d[k] > 0 else lo[k]) - eye[k]) / d[k] for k in range(3) if abs(d[k]) > 1e-6]
            t = min(x for x in ts if x > 0) * 0.985
            out.append((tuple(eye + d * t), flux, col, ph, kind, rv))
        B.setdefault("skylight_stars", []).extend(out)


def window_sleeve(B, R, o, U, N, wh, depth, splay, portal):
    """C5M look pass (E1): the window's reveals carried on outside the wall as a deep, slightly splayed embrasure. The
    window's sky portal moves to its outer end."""
    u0, u1, v0, v1, w = wh
    Z, U, N, P0, t = V((0, 0, 1)), V(U), V(N), V(o), R.t
    I = [P0 + U * u + Z * v + N * t for (u, v) in ((u0, v0), (u1, v0), (u1, v1), (u0, v1))]
    O = [P0 + U * u + Z * v + N * (t + depth) for (u, v) in ((u0 - splay, v0), (u1 + splay, v0), (u1 + splay, v1 + splay), (u0 - splay, v1 + splay))]
    for k, (n, key) in enumerate(((Z, "plinth"), (-U, "riser"), (-Z, "riser"), (U, "riser"))):    # darker than the room: depth
        _vq(B["vx"], [I[k], I[(k + 1) % 4], O[(k + 1) % 4], O[k]], key, n)
    portal["pos"] = tuple(sum(O, V()) / 4 + N * 0.05)
    portal["size_x"], portal["size_y"] = u1 - u0 + 2 * splay, v1 - v0 + splay


def skylight_shaft(B, H, k, throat, cfg=None):
    """C5M: a square skylight through the ceiling: a stone throat `throat` m tall (light-mapped: the sun lights one side)
    and the unlit sky at its top (a night look: the night sky and a few stars). Returns its sky portal."""
    night = bool(cfg and cfg.get("night") and cfg.get("nightSky"))
    x0, x1, y0, y1, a = k
    lm, fx = B["lm"], B["fx"]
    z0, z1 = H, H + throat
    # c5-look2 (D3): "skylightLean" {"South": m, "East": m, ...} leans that face's top edge outwards by m over the
    # throat (a deeper throat that still clears the sun's path; the faces stay planar trapezoids)
    ln = (cfg or {}).get("skylightLean", {}) or {}
    lS, lN, lE, lW = (ln.get(w, 0.0) for w in ("South", "North", "East", "West"))
    X0, X1, Y0, Y1 = x0 - lW, x1 + lE, y0 - lS, y1 + lN
    sides = [((x0, y0, X0, Y0), (x1, y0, X1, Y0), (0, 1, 0)), ((x1, y0, X1, Y0), (x1, y1, X1, Y1), (-1, 0, 0)),
             ((x1, y1, X1, Y1), (x0, y1, X0, Y1), (0, -1, 0)), ((x0, y1, X0, Y1), (x0, y0, X0, Y0), (1, 0, 0))]
    for i, ((ax, ay, AX, AY), (bx, by, BX, BY), n) in enumerate(sides):
        if not ln:
            _quad(lm, V((ax, ay, z0)), V((bx - ax, by - ay, 0)), V((0, 0, throat)), "surround", n, ("sky", a["id"], i))
            continue
        q = [V((ax, ay, z0)), V((bx, by, z0)), V((BX, BY, z1)), V((AX, AY, z1))]
        du = (q[1] - q[0]).normalized()
        nn = du.cross(q[3] - q[0]).normalized()
        if nn.dot(V(n)) < 0:
            nn = -nn
        G.planar(lm, q, "surround", tuple(nn), du, nn.cross(du), ("sky", a["id"], i))
    fx.poly([V((X0, Y0, z1)), V((X0, Y1, z1)), V((X1, Y1, z1)), V((X1, Y0, z1))], "night_sky" if night else "sky",
            [(0, 0)] * 4, (0, 0, -1), P.UNLIT)
    if night:
        B.setdefault("skylight_stars", []).extend(skylight_stars(cfg, X0, X1, Y0, Y1, z1 - 0.03, sum(map(ord, a["id"]))))
    return dict(pos=((X0 + X1) / 2, (Y0 + Y1) / 2, z1 + 0.02), size=max(X1 - X0, Y1 - Y0), dir=(0, 0, -1))


# ------------------------------------------------------------------------------------------------ dome hall

def dome_hall(B, R, cfg):
    RF = cfg.get("floorRadius", 10.0)
    H0 = cfg.get("plinthHeight", 4.0)
    NT = cfg.get("tiers", 10)
    RISE = cfg.get("rise", 1.0)
    TREAD = cfg.get("tread", 1.2)
    RD = cfg.get("domeRadius", 24.0)
    ZD = cfg.get("springing", 24.5)
    NCOL = cfg.get("columns", 40)
    OC = math.radians(cfg.get("oculusDeg", 84.0))
    BAYW = cfg.get("bayWidth", 10.0)
    BAYH = cfg.get("bayCeiling", 3.75)
    N = cfg.get("segments", 192)
    star_prob = cfg.get("stars", 0.5)
    star_size = cfg.get("starSize", 0.1)
    depth = cfg.get("cofferDepth", 0.9)
    seed = cfg.get("seed", 5)
    night = bool(cfg.get("night", False))      # A6: the night dome (stars as a sky, low guide light, moon)
    if night:
        star_prob = 0.0                         # no lamp-like hole per coffer: the stars are night_sky()'s catalog
    lm, vx, fx, vault = B["lm"], B["vx"], B["fx"], B["vault"]
    back_y = R.sy / 2
    if R.H > H0 + 1e-3:
        raise ValueError(f"{R.id}: room height {R.H} above the plinth {H0}")
    if R.ceiling:
        raise ValueError(f"{R.id}: a dome hall has no gameplay ceiling")
    if back_y < RF or R.sx / 2 < RF:
        raise ValueError(f"{R.id}: room box smaller than the floor disc")
    for d in R.doors:
        w = d.get("width", 2.2)
        if d["wall"] != "North" or abs(d.get("offset", 0)) + w / 2 > BAYW / 2 - 0.3 or d.get("height", 2.2) > BAYH - 0.6:
            raise ValueError(f"{R.id}: door {d['socketId']} must open in the north bay ({BAYW} m wide)")
        # the gameplay nameplate block sits 0.5 m over the door and is 0.9 m tall (GreyboxRoomBuilder.AddNameplate)
        if d.get("height", 2.2) + 0.5 + 0.9 + 0.1 > BAYH:
            raise ValueError(f"{R.id}: bayCeiling {BAYH} m cuts door {d['socketId']}'s nameplate (needs >= "
                             f"{d.get('height', 2.2) + 1.5:.2f} m)")
    dt = 2 * math.pi / N
    half = math.asin(BAYW / 2 / RF)
    k_lo, k_hi = round((math.pi / 2 - half) / dt), round((math.pi / 2 + half) / dt)
    if abs(RF * math.cos(k_lo * dt) - BAYW / 2) > 1e-3:
        raise ValueError(f"{R.id}: bay edge {BAYW / 2} m is not on a lathe segment (pick segments / width)")
    t_lo, t_hi = k_lo * dt, k_hi * dt
    yb = RF * math.sin(t_lo)

    # floor: polar disc + bay floor, one chart; texture = the hall floor (rings round the centre)
    span = P.HALL_FLOOR_SPAN
    fuv = lambda p: (p.x / span + 0.5, p.y / span + 0.5)
    # one square grid from the south edge of the disc to the bay's back wall (corners outside r = RF lie under the
    # plinth, never seen): even cells bake cleanly where a polar fan's slivers at the centre did not
    n_u, n_v = int(round(2 * RF)), int(math.ceil(RF + back_y))
    for i in range(n_u):
        for j in range(n_v):
            x0, x1 = -RF + 2 * RF * i / n_u, -RF + 2 * RF * (i + 1) / n_u
            y0, y1 = -RF + (RF + back_y) * j / n_v, -RF + (RF + back_y) * (j + 1) / n_v
            if math.hypot(min(abs(x0), abs(x1)) if x0 * x1 > 0 else 0, min(abs(y0), abs(y1)) if y0 * y1 > 0 else 0) > RF \
                    and not (abs(x0) <= BAYW / 2 + 1e-6 and abs(x1) <= BAYW / 2 + 1e-6 and y0 > 0):
                continue      # entirely behind the plinth
            pts = [V((x0, y0, 0)), V((x1, y0, 0)), V((x1, y1, 0)), V((x0, y1, 0))]
            G.planar(lm, pts, "hall_floor", (0, 0, 1), (1, 0, 0), (0, 1, 0), "floor", uv_fn=fuv)
    for k in range(k_lo, k_hi):
        a, b = k * dt, (k + 1) * dt
        pa, pb = V((RF * math.cos(a), RF * math.sin(a), 0)), V((RF * math.cos(b), RF * math.sin(b), 0))
        pts = [pa, pb, V((pb.x, back_y, 0)), V((pa.x, back_y, 0))]
        # bay ceiling (the lintel slab's soffit)
        G.planar(lm, [q + V((0, 0, BAYH)) for q in pts], "wall", (0, 0, -1), (1, 0, 0), (0, 1, 0), "bay_ceiling")

    # plinth: full height outside the bay; over the bay only the lintel, with the dark band
    out_ranges = [(t_hi, t_lo + 2 * math.pi)]
    # A7 (P1.4): no continuous glow slot at the plinth's foot any more (it read as a warm LED strip); night halls get
    # separate stone light pools (night_hall: pools) with dark plinth between them
    G.lathe(lm, [(RF, 0.0, RF, H0, "plinth", 1, 0)], N, out_ranges, "plinth")
    # the dark band is the lintel's face (0.3 m, or what is left above a high soffit, never under 0.12 m)
    band_lo = min(H0 - 0.45, BAYH)
    lintel = [(RF, BAYH, RF, band_lo, "plinth", 1, 0)] if band_lo > BAYH + 1e-6 else []
    lintel += [(RF, band_lo, RF, H0 - 0.12, "band", 1, 0), (RF, H0 - 0.12, RF, H0, "plinth", 1, 0)]
    G.lathe(lm, lintel, N, [(t_lo, t_hi)], "lintel")
    # bay sides (x = +-BAYW/2) and the back wall with the door openings
    Z = V((0, 0, 1))
    for s in (-1, 1):
        x = s * BAYW / 2
        pts = [V((x, yb, 0)), V((x, back_y, 0)), V((x, back_y, BAYH)), V((x, yb, BAYH))]
        G.planar(lm, pts, "wall", (-s, 0, 0), (0, 1, 0), Z, ("bay_side", s))
    holes = R.door_holes("North", origin_u=R.sx / 2 - BAYW / 2)
    o = V((-BAYW / 2, back_y, 0))
    G.grid_rect(lm, o, (1, 0, 0), Z, BAYW, BAYH, [h[:4] for h in holes] + bed_rects(holes, BAYH - 0.02), "wall", (0, -1, 0), "bay_back")
    door_reveals_and_closets(B, R, "North", o, V((1, 0, 0)), V((0, 1, 0)), holes)
    door_niche(B, R, "North", o, V((1, 0, 0)), V((0, 1, 0)), holes, BAYH - 0.02)

    # tiers: tread out, riser up; the top platform; the drum wall; the entablature ring
    # each riser ends under a small nosing (NO proud, NH deep) whose underside catches a dark baked line: the tiers read
    # as separate treads at eye level (sample polish b)
    NO, NH = cfg.get("nosing", 0.06), cfg.get("nosingHeight", 0.08)
    segs = []
    r, z = RF, H0
    for k in range(NT):
        segs.append((r, z, r + TREAD, z, "tread", 1, k))
        if NO > 0:
            segs.append((r + TREAD, z, r + TREAD, z + RISE - NH, "riser", 1, k))
            segs.append((r + TREAD, z + RISE - NH, r + TREAD - NO, z + RISE - NH, "riser", -1, k))
            segs.append((r + TREAD - NO, z + RISE - NH, r + TREAD - NO, z + RISE, "tread", 1, k))
            segs.append((r + TREAD - NO, z + RISE, r + TREAD, z + RISE, "tread", 1, k))
        else:
            segs.append((r + TREAD, z, r + TREAD, z + RISE, "riser", 1, k))
        r, z = r + TREAD, z + RISE
    RT, ZT = r, z
    RW = RD + 1.0
    segs.append((RT, ZT, RW, ZT, "tread", 1, NT))
    E0, E1 = ZD - 1.6, ZD + 0.2
    segs.append((RW, ZT, RW, E0, "drum", 1, 0))
    segs += [(RT - 0.3, E0, RW, E0, "entab", -1, 0),
             (RT - 0.3, E0, RT - 0.3, ZD - 1.35, "entab", 1, 0),
             (RT - 0.3, ZD - 1.35, RT - 0.3, ZD - 1.0, "band", 1, 0),
             (RT - 0.3, ZD - 1.0, RT - 0.3, ZD - 0.4, "entab", 1, 0),
             (RT - 0.3, ZD - 0.4, RD, ZD - 0.4, "entab", 1, 0),
             (RD, ZD - 0.4, RD, E1, "entab", 1, 0)]
    G.lathe(lm, segs, N, [(0.0, 2 * math.pi)], "bowl")

    # peristyle: columns on the top platform (lit per vertex: round, many small faces)
    col_h = E0 - ZT
    rc = RT + 0.9
    for i in range(NCOL):
        a = 2 * math.pi * (i + 0.5) / NCOL
        cx, cy = rc * math.cos(a), rc * math.sin(a)
        column(vx, V((cx, cy, ZT)), col_h, 0.55)

    # coffered dome (inside surface), star holes; plain band; oculus lip; sky disc
    C = V((0, 0, E1))
    phis, phi = [], 0.0
    while phi < math.radians(72):
        phis.append(phi)
        phi += 2 * math.pi * math.cos(phi) / NCOL * 1.05
    plain_from = len(phis)
    phis += [math.radians(78), OC]
    grid = [[C + RD * V((math.cos(p) * math.cos(2 * math.pi * i / NCOL), math.cos(p) * math.sin(2 * math.pi * i / NCOL),
                         math.sin(p))) for i in range(NCOL)] for p in phis]
    import random
    rng = random.Random(seed)
    stars = 0
    # A8 (Ch5_A8_Plan P0): the dome closes over the hall as concentric rings. Each coffer row is one ring and the plain
    # band + oculus lip the last; the faces of each ring are a contiguous range of the vault buffer, split into
    # "DomeRing_<k>" objects after the bake (compile_boullee_room.split_rings)
    reveal = night and bool(cfg.get("domeReveal", False))
    rings = []
    for j in range(len(phis) - 1):
        if reveal and j < plain_from:
            rings.append([len(vault.faces), None, phis[j], phis[j + 1] if j < plain_from - 1 else OC])
        for i in range(NCOL):
            q = [grid[j][i], grid[j][(i + 1) % NCOL], grid[j + 1][(i + 1) % NCOL], grid[j + 1][i]]
            if j >= plain_from - 1:
                dome_face(vault, q, C)
                continue
            stars += coffer(vault, fx, q, C, depth, rng.random() < star_prob, star_size, occ=B["occ"],
                            backs=B.setdefault("coffer_backs", []))
        if reveal and j < plain_from - 1:
            rings[-1][1] = len(vault.faces)
    oc_r, oc_z = RD * math.cos(OC), C.z + RD * math.sin(OC)
    lip_top = C.z + RD + 2.5
    # A7 (P1.7): at night the lip is part of the vault's own pass (the cool vault fill lights the whole ring evenly);
    # in A6 only the moon reached it and it read as a stray crescent
    G.lathe(vault if night else vx, [(oc_r, oc_z, oc_r, lip_top, "dome" if night else "entab", 1, 0)], 64,
            [(0.0, 2 * math.pi)], "lip", mode=P.VERTEX)
    if reveal:
        rings[-1][1] = len(vault.faces)       # the plain band rows + the lip: the last ring (the oculus stays open)
        B["dome_rings"] = [tuple(r_) for r_ in rings]
        B["dome_centre"] = V(C)
    sky = [V((oc_r * 1.3 * math.cos(2 * math.pi * i / 48), oc_r * 1.3 * math.sin(2 * math.pi * i / 48), lip_top))
           for i in range(48)]
    fx.poly(sky, "night_sky" if night else "sky", [(0, 0)] * 48, (0, 0, -1), P.UNLIT)

    hidden = [f["id"] for f in R.fixtures if f.get("type") == "Block" and f["id"].startswith(cfg.get("plinthPrefix", "Plinth_"))]
    lights = [dict(kind="area", pos=(0, 0, cfg.get("fillHeight", 20.0)), dir=(0, 0, -1), size=cfg.get("fillSize", 30.0),
                   power=cfg.get("fillPower", 1800.0), colour=(0.93, 0.92, 0.90)),
              dict(kind="area", pos=(0, 0, 0.6), dir=(0, 0, 1), size=cfg.get("bounceSize", 16.0),
                   power=cfg.get("bouncePower", 2600.0), colour=(0.97, 0.90, 0.80)),
              # the concept lights the vault with a fill only it receives: an upward glow from the hall (the sunlit floor,
              # exaggerated) baked in the vault's own pass, so the coffers' downward-facing steps read as lit rims and
              # the upward-facing ones stay dark, without brightening anything else
              dict(kind="area", pos=(0, 0, 2.0), dir=(0, 0, 1), size=cfg.get("vaultSize", 18.0),
                   power=cfg.get("vaultPower", 6000.0), colour=(0.97, 0.90, 0.80), receivers="vault")]
    report = dict(stars=stars, cofferRows=plain_from - 1, tiersTop=ZT, oculus=dict(r=round(oc_r, 3), z=round(oc_z, 3)))
    portals = [dict(pos=(0, 0, lip_top - 0.05), size=2 * oc_r, shape="DISK")]
    rig = dict(lights=lights, sky=True, sun=True, hidden_fixtures=hidden, report=report, portals=portals)
    if night:
        night_hall(B, R, cfg, rig, N, out_ranges, RF, ZT, RW, rc, NCOL, back_y, BAYH, (NT, H0, TREAD, RISE, NO, NH))
        if reveal:
            rig["stars"], rig["sky_stars"] = reveal_sky(cfg, vault, C, RD, OC, oc_r, lip_top, B.get("coffer_backs"))
            report["skyStars"] = len(rig["sky_stars"])
            report["dome"] = dict(centre=round(C.z, 4), radius=RD, oculus=round(math.degrees(OC), 3), floorRadius=RF,
                                  rings=[dict(name=f"DomeRing_{k:02d}", phiLo=round(math.degrees(a_), 4),
                                              phiHi=round(math.degrees(b_), 4))
                                         for k, (_, _, a_, b_) in enumerate(B["dome_rings"])])
        else:
            rig["stars"] = night_sky(cfg, vault, C, RD, OC, oc_r, lip_top, B.get("coffer_backs"))
        report["stars"] = len(rig["stars"])
        report["night"] = True
    return rig


# ------------------------------------------------------------------------------------------------ A6 night dome

def _col(cfg, key, default):
    c = cfg.get(key)
    return tuple(c) if c else default


def night_hall(B, R, cfg, rig, N, out_ranges, RF, ZT, RW, rc, NCOL, back_y, BAYH, tiers):
    """A6 light rig of the night dome (replaces the day rig's lights): a weak cool fill from the sky, a weak warm
    bounce, the vault's own faint cool pass, the guide-light slot round the floor (area lights in the slot), a cove of
    cool light behind the colonnade (the drum glows, the columns stand dark against it) and a warm downlight over each
    door of the bay (lens in the bay soffit)."""
    fx = B["fx"]
    cool = (0.62, 0.72, 0.95)
    # A7 (P1.4): ~2700 K at half saturation (A6 was ~2000 K, read as a modern LED strip)
    warm = (1.0, 0.83, 0.66)
    L = [dict(kind="area", pos=(0, 0, cfg.get("fillHeight", 20.0)), dir=(0, 0, -1), size=cfg.get("fillSize", 30.0),
              power=cfg.get("fillPower", 40.0), colour=_col(cfg, "fillColour", cool)),
         dict(kind="area", pos=(0, 0, 0.6), dir=(0, 0, 1), size=cfg.get("bounceSize", 16.0),
              power=cfg.get("bouncePower", 20.0), colour=_col(cfg, "bounceColour", (0.95, 0.85, 0.72))),
         dict(kind="area", pos=(0, 0, 2.0), dir=(0, 0, 1), size=cfg.get("vaultSize", 18.0),
              power=cfg.get("vaultPower", 300.0), colour=_col(cfg, "vaultColour", cool), receivers="vault")]
    # A7 (P1.4) light pools: a small stone lamp hood at the plinth's foot every poolSpacing metres round the open
    # ring; under its overhang a warm slit (fx, emissive) and one rect light aimed down and inward, so each hood lays
    # a pool on the floor and the plinth between the pools stays dark (A6's continuous slot read as an LED strip)
    dt = 2 * math.pi / N
    pool_w = cfg.get("poolPower", 0.0)
    if pool_w > 0:
        vx = B["vx"]
        Zv = V((0, 0, 1))
        sp = cfg.get("poolSpacing", 2.6)
        for (ta, tb) in out_ranges:
            n_pool = max(1, round((tb - ta) * RF / sp))
            for i in range(n_pool):
                a = ta + (tb - ta) * (i + 0.5) / n_pool
                c, s_ = math.cos(a), math.sin(a)
                Nw = V((c, s_, 0))                     # outward (into the plinth)
                Uw = V((-s_, c, 0))
                P0 = Nw * (RF * math.cos(dt / 2))       # on the lathe's chord (the plinth face)
                pt = lambda u, v, d, P0=P0, Uw=Uw, Nw=Nw: P0 + Uw * u + Zv * v - Nw * d
                HW, HD, H_LO, H_HI = 0.24, 0.17, 0.10, 0.34
                # the hood: a dressed block proud of the plinth, open underneath; two cheeks frame the slit
                # A10 (P2.8): the hood is the plinth's own darker stone (A7's pale surround read as a row of white boxes)
                _cbox(vx, pt, Uw, Zv, Nw, -HW, HW, H_LO, H_HI, -0.02, HD, "plinth",
                      ("front", "top", "bottom", "left", "right"), c=0.012)
                for (u0, u1, side) in ((-HW, -HW + 0.05, "left"), (HW - 0.05, HW, "right")):
                    _cbox(vx, pt, Uw, Zv, Nw, u0, u1, 0.0, H_LO, -0.02, HD - 0.02, "plinth", ("front", side), c=0.006)
                # the slit's warm back (on the plinth face, shielded by the hood) and the light it throws
                # a shallow emissive block sunk into the plinth (front 8 mm proud, sides 2 cm deep): one part with the
                # plinth for the QA gate (a free quad 4 mm off the face was "floating" and z-fought it, A7 QA)
                g0, g1, h0, h1, gd, gb = -HW + 0.05, HW - 0.05, 0.015, H_LO - 0.005, 0.008, -0.02
                for quad, nrm in (([pt(g0, h0, gd), pt(g1, h0, gd), pt(g1, h1, gd), pt(g0, h1, gd)], -Nw),
                                  ([pt(g0, h1, gb), pt(g0, h1, gd), pt(g1, h1, gd), pt(g1, h1, gb)], Zv),
                                  ([pt(g0, h0, gb), pt(g1, h0, gb), pt(g1, h0, gd), pt(g0, h0, gd)], -Zv),
                                  ([pt(g0, h0, gb), pt(g0, h0, gd), pt(g0, h1, gd), pt(g0, h1, gb)], -Uw),
                                  ([pt(g1, h0, gb), pt(g1, h1, gb), pt(g1, h1, gd), pt(g1, h0, gd)], Uw)):
                    fx.poly(quad, "glow", [(0, 0)] * 4, nrm, P.EMISSIVE)
                L.append(dict(kind="rect", pos=tuple(pt(0.0, H_LO - 0.02, 0.06)), dir=(-0.55 * c, -0.55 * s_, -1.0),
                              size=2 * (HW - 0.06), size_y=0.05, power=pool_w, colour=_col(cfg, "poolColour", warm)))
    # step lights: a faint strip tucked under each tier's nosing, washing the riser below it, so the tiers read as
    # lines of light-and-shadow at eye level (the nosing stays a dark edge over a lit band)
    tier_w = cfg.get("tierPower", 0.0)
    NT, H0, TREAD, RISE, NO, NH = tiers
    if tier_w > 0 and NO > 0:
        for k in range(NT):
            rr = RF + (k + 1) * TREAD
            z = H0 + k * RISE + RISE - NH - 0.015
            for j in range(0, N, 2):
                a = (j + 1) * dt
                c, s_ = math.cos(a), math.sin(a)
                L.append(dict(kind="rect", pos=(c * (rr - 0.03), s_ * (rr - 0.03), z), dir=(0.25 * c, 0.25 * s_, -1.0),
                              size=2 * rr * dt * 0.95, size_y=0.03, power=tier_w, colour=_col(cfg, "tierColour", (1.0, 0.74, 0.48))))
    # cove behind the colonnade: hidden from the floor by the top platform's edge, washes the drum wall upward.
    # A7 (P1.4): an even, continuous wash (two strip lights per column bay, end to end, half of them between the
    # columns) instead of A6's one small disc behind each column (a fan of separate light spots)
    cove = cfg.get("covePower", 8.0)
    if cove > 0:
        rcv = min(rc + 0.9, RW - 0.25)
        n_cove = 2 * NCOL
        for i in range(n_cove):
            a = 2 * math.pi * i / n_cove
            c, s_ = math.cos(a), math.sin(a)
            L.append(dict(kind="rect", pos=(c * rcv, s_ * rcv, ZT + 0.15), dir=(c * 0.55, s_ * 0.55, 0.83),
                          size=2 * math.pi * rcv / n_cove, size_y=0.25, power=cove, colour=_col(cfg, "coveColour", cool)))
    # a warm downlight over each door of the bay: lens flush under the soffit, light on the surround and threshold
    lamp = cfg.get("doorLampPower", 30.0)
    for d in R.doors:
        x = d.get("offset", 0.0)
        y = back_y - 0.55
        lens = [V((x - 0.28, y - 0.07, BAYH - 0.012)), V((x + 0.28, y - 0.07, BAYH - 0.012)),
                V((x + 0.28, y + 0.07, BAYH - 0.012)), V((x - 0.28, y + 0.07, BAYH - 0.012))]
        fx.poly(lens, "lens", [(0, 0)] * 4, (0, 0, -1), P.EMISSIVE)
        L.append(dict(kind="area", pos=(x, y, BAYH - 0.05), dir=(0, 0.42, -1), size=0.5,
                      power=cfg.get("doorLamps", {}).get(d["socketId"], lamp), colour=_col(cfg, "lampColour", warm)))
    rig["lights"] = L
    rig["sunColour"] = _col(cfg, "sunColour", (0.70, 0.80, 1.0))
    rig["skyColour"] = _col(cfg, "skyColour", (0.10, 0.16, 0.32))


def _blackbody(k):
    """Approximate sRGB of a black body at k kelvin (Tanner Helland's fit), 0..1."""
    t = k / 100.0
    r = 1.0 if t <= 66 else min(1.0, max(0.0, 329.698727446 * (t - 60) ** -0.1332047592 / 255))
    g = (99.4708025861 * math.log(t) - 161.1195681661) / 255 if t <= 66 else 288.1221695283 * (t - 60) ** -0.0755148492 / 255
    b = 1.0 if t >= 66 else (0.0 if t <= 19 else (138.5177312231 * math.log(t - 10) - 305.0447927307) / 255)
    return tuple(min(1.0, max(0.0, x)) for x in (r, g, b))


def night_sky(cfg, vault, C, RD, OC, oc_r, lip_top, backs=None, catalogue=None):
    """A6 star catalog for the night dome. Returns [(position, flux, sRGB colour, phase, kind)] in room-local Blender
    metres: a star is a point a few centimetres in front of the vault surface a ray from the dome centre hits (or in
    the oculus sky). Magnitudes follow the field-star count law (N(<m) ~ 10^(0.42 m): many faint, a few bright),
    flux = 10^(-0.4 m) (m = 0 -> 1); a tilted Milky Way band (more, fainter stars, a dark dust rift) and a few open
    clusters; colour temperatures 3200-12000 K, desaturated. SHD_Boullee_Stars draws every star 1-3 px wide."""
    import random
    from mathutils import noise
    from mathutils.bvhtree import BVHTree
    rng = random.Random(cfg.get("starSeed", 23))
    bvh = BVHTree.FromPolygons([tuple(v) for v in vault.verts], vault.faces)
    # A7 (P1.1): "a stone dome pretending to be the sky": a star whose direction meets a coffer's back panel sits on that
    # panel (in the coffer's hole, 3 cm proud); one that meets a rib is kept only with probability ribStars (A6 put every
    # star on a sphere in front of the ribs, so the dome read as open sky)
    back_bvh = None
    if backs:
        bv, bf = [], []
        for q in backs:
            bf.append(list(range(len(bv), len(bv) + 4)))
            bv += [tuple(p) for p in q]
        back_bvh = BVHTree.FromPolygons(bv, bf)
    rib_keep = cfg.get("ribStars", 0.12)
    m_lo, m_hi, k = -1.0, cfg.get("starFaintest", 7.0), 0.42

    def mag(lo=m_lo, hi=m_hi):
        a, b = 10 ** (k * lo), 10 ** (k * hi)
        return math.log10(a + (b - a) * rng.random()) / k

    def colour(m):
        u = rng.random()
        if m < 2.5 and u < 0.25:
            t = rng.uniform(3300, 4600)          # a few orange giants among the bright ones
        elif u < 0.12:
            t = rng.uniform(9500, 13000)         # blue-white
        else:
            t = rng.uniform(5200, 8500)
        c = _blackbody(t)
        sat = 0.55
        g = sum(c) / 3
        return tuple(g + (x - g) * sat for x in c)

    def uniform_dir():
        z = rng.uniform(math.sin(math.radians(4)), 1.0)
        a = rng.uniform(0, 2 * math.pi)
        r = math.sqrt(1 - z * z)
        return V((r * math.cos(a), r * math.sin(a), z))

    pole = V(cfg.get("milkyWayPole", (0.30, -0.62, 0.72))).normalized()
    e1 = pole.orthogonal().normalized()
    e2 = pole.cross(e1)
    out = []

    def place(d):
        d = d.normalized()
        if d.z <= 0.02:
            return None
        # on a sphere just inside the coffer ribs (not on the coffer faces a ray hits: faces seen edge-on from the
        # floor squeeze their stars into lines along the ribs); the oculus directions go to the sky disc
        hit = bvh.ray_cast(C, d, RD * 3)
        if hit[0] is not None and math.asin(min(1.0, d.z)) < OC - math.radians(1.0):
            if back_bvh is not None:
                bh = back_bvh.ray_cast(C, d, RD * 3)
                if bh[0] is not None:
                    return bh[0] - d * 0.03
                if rng.random() > rib_keep:
                    return None
            return C + d * (RD - 0.08)
        t = (lip_top - 0.03 - C.z) / d.z      # through the oculus: in the sky disc
        p = C + d * t
        return p if math.hypot(p.x, p.y) < oc_r * 1.25 else None

    def add(d, m, kind=0):
        if catalogue is not None:              # A8: the open sky (every direction, at infinity in SHD_Boullee_Stars)
            if d.normalized().z > 0.02:
                catalogue.append((C + d.normalized() * 100.0, 10 ** (-0.4 * m), colour(m), rng.random(), kind, -1.0))
            return
        p = place(d)
        if p is not None:
            out.append((p, 10 ** (-0.4 * m), colour(m), rng.random(), kind))

    for _ in range(cfg.get("starField", 2600)):
        add(uniform_dir(), mag())
    # Milky Way: stars concentrated on a tilted great circle (gaussian in galactic latitude), thinned by a dust rift
    n_band, width = cfg.get("starBand", 5200), math.radians(cfg.get("bandWidthDeg", 7.0))
    made = 0
    while made < n_band:
        lon = rng.uniform(0, 2 * math.pi)
        lat = rng.gauss(0, width)
        d = (e1 * math.cos(lon) + e2 * math.sin(lon)) * math.cos(lat) + pole * math.sin(lat)
        if d.z < 0.05:
            d = -d
        made += 1
        rift = noise.noise(d * 3.1) + 0.5 * noise.noise(d * 7.3)
        if lat > -0.4 * width and rift > 0.05 and rng.random() < 0.85:
            continue                       # the dark rift along one side of the band
        add(d, mag(2.5, m_hi + 0.6), 1)
    # open clusters
    for ci in range(cfg.get("starClusters", 6)):
        c0 = uniform_dir()
        if c0.z < 0.3:
            c0 = (c0 + V((0, 0, 0.6))).normalized()
        spread = math.radians(rng.uniform(0.5, 1.4))
        t1 = c0.orthogonal().normalized()
        t2 = c0.cross(t1)
        for _ in range(rng.randint(14, 38)):
            d = c0 + t1 * rng.gauss(0, spread) + t2 * rng.gauss(0, spread)
            add(d, mag(1.8, 6.8), 2)
    return out


def reveal_sky(cfg, vault, C, RD, OC, oc_r, lip_top, backs):
    """A8 (Ch5_A8_Plan P0): two star sets for the dome that closes over the hall.
    sky: the A6 catalogue (field + Milky Way band + clusters) as directions from the dome centre: the real sky over the
         open hall (SHD_Boullee_Stars _SkyMode draws it at infinity), always on; the closed dome hides it, the oculus
         disc and the gaps between moving rings show it.
    main: the artificial night sky: ONE star per coffer hole (a second, fainter one in some), at a random spot of the
         coffer's back panel, magnitudes -0.5..5; each has a reveal time (seconds into the star phase): brightest first,
         sparse to dense (t = T (i / n)^0.55), and the oculus disc keeps the catalogue stars seen through it (always on,
         reveal -1). Tuples (position, flux, sRGB colour, phase, kind, reveal); A7's clustered coffer stars are gone."""
    import random
    sky = []
    night_sky(cfg, vault, C, RD, OC, oc_r, lip_top, None, catalogue=sky)
    rng = random.Random(cfg.get("starSeed", 23) + 101)
    k = 0.42

    def mag(lo, hi):
        a, b = 10 ** (k * lo), 10 ** (k * hi)
        return math.log10(a + (b - a) * rng.random()) / k

    def colour(m):
        u = rng.random()
        t = rng.uniform(3400, 4600) if (m < 2.0 and u < 0.2) else (rng.uniform(9500, 13000) if u < 0.12 else rng.uniform(5200, 8500))
        c = _blackbody(t)
        g = sum(c) / 3
        return tuple(g + (x - g) * 0.55 for x in c)

    # A10 (Ch5_A10_Plan P2.11): 0-4 stars per coffer (A8's 1-2 at fixed spots read as a grid of pairs), jittered over
    # the whole back panel with a minimum spacing (no look-alike doubles), more of them along the Milky Way band (the
    # A6 catalogue's pole), magnitudes spread wider (-1.5..5: a few bright ones the shader haloes, a fine faint dust)
    pole = V(cfg.get("milkyWayPole", (0.30, -0.62, 0.72))).normalized()
    weights = [0.22, 0.34, 0.24, 0.13, 0.07]
    main = []
    for q in backs or []:
        mid = sum(q, V()) / 4
        band = max(0.0, 1.0 - abs((mid - C).normalized().dot(pole)) / 0.28)     # 1 on the band's centre line
        w = [weights[0] * (1 - 0.8 * band)] + weights[1:3] + [weights[3] * (1 + 1.5 * band), weights[4] * (1 + 3.0 * band)]
        r, n = rng.random() * sum(w), 0
        while n < 4 and r > w[n]:
            r -= w[n]
            n += 1
        spots = []
        for _ in range(n):
            for _try in range(12):
                u, v = rng.uniform(0.1, 0.9), rng.uniform(0.1, 0.9)
                if all((u - a) ** 2 + (v - b) ** 2 > 0.3 ** 2 for (a, b) in spots):
                    break
            else:
                continue
            spots.append((u, v))
            p = (q[0] * (1 - u) + q[1] * u) * (1 - v) + (q[3] * (1 - u) + q[2] * u) * v
            p = p + (C - p).normalized() * 0.03
            m = mag(-1.5, 5.0) if band < 0.5 else mag(0.5, 5.2)
            main.append([p, 10 ** (-0.4 * m), colour(m), rng.random(), 1 if band >= 0.5 else 0, 0.0])
        # A11 (Ch5_A11_Plan P3.7): the Milky Way as a dense band of faint pinholes: coffers on the band get 3-12 more
        # faint holes (m 4.2-6.2, no spacing rule: a fine dust), so the band reads across the vault as a river of
        # light, not as a few more 1-4 star coffers (they come in last: the reveal goes brightest first)
        if band > 0.15:
            for _ in range(int(round(band * rng.uniform(3, 12)))):
                u, v = rng.uniform(0.06, 0.94), rng.uniform(0.06, 0.94)
                p = (q[0] * (1 - u) + q[1] * u) * (1 - v) + (q[3] * (1 - u) + q[2] * u) * v
                p = p + (C - p).normalized() * 0.03
                m = mag(4.2, 6.2)
                main.append([p, 10 ** (-0.4 * m), colour(m), rng.random(), 1, 0.0])
    # reveal order: brightest first (with jitter), sparse to dense
    T = cfg.get("starRevealSeconds", 8.0)
    order = sorted(range(len(main)), key=lambda i: -(math.log10(main[i][1]) + rng.gauss(0, 0.35)))
    for rank, i in enumerate(order):
        main[i][5] = round(T * (rank / max(1, len(order) - 1)) ** 0.55, 4)
    main = [tuple(m_) for m_ in main]
    # the oculus disc: the sky stars whose direction passes through the oculus, at the disc (as A6), always on
    for (p, flux, c, ph, kind, _) in sky:
        d = (p - C).normalized()
        if math.asin(min(1.0, d.z)) < OC + math.radians(0.5):
            continue
        t = (lip_top - 0.03 - C.z) / d.z
        pd = C + d * t
        if math.hypot(pd.x, pd.y) < oc_r * 1.25:
            main.append((pd, flux, c, ph, kind, -1.0))
    return main, sky


def column(buf, base, h, r, sides=24):
    """Shaft (smooth, rings about every metre) between a square base and capital (2.5 r wide, 0.3 m)."""
    bw = 2.5 * r
    G.box(buf, base + V((0, 0, 0.15)), V((bw, bw, 0.3)), "column", skip=("-z",))
    G.box(buf, base + V((0, 0, h - 0.15)), V((bw, bw, 0.3)), "column", skip=("+z",))
    z0, z1 = 0.3, h - 0.3
    nr = max(2, round((z1 - z0) / 1.0))
    t = P.tile("column")
    for k in range(sides):
        a, b = 2 * math.pi * k / sides, 2 * math.pi * (k + 1) / sides
        for j in range(nr):
            za, zb = z0 + (z1 - z0) * j / nr, z0 + (z1 - z0) * (j + 1) / nr
            pa, pb = V((r * math.cos(a), r * math.sin(a), 0)), V((r * math.cos(b), r * math.sin(b), 0))
            pts = [base + pa + V((0, 0, za)), base + pb + V((0, 0, za)), base + pb + V((0, 0, zb)), base + pa + V((0, 0, zb))]
            ua, ub = a * r / t[0], b * r / t[0]
            uv = [(ua, (base.z + za) / t[1]), (ub, (base.z + za) / t[1]), (ub, (base.z + zb) / t[1]), (ua, (base.z + zb) / t[1])]
            buf.poly(pts, "column", uv, (pa + pb) / 2, P.VERTEX, smooth=True)


def _dome_uv(p, C):
    d = (p - C).normalized()
    t = P.tile("dome")
    return (math.atan2(d.y, d.x) * 24.0 / t[0], math.asin(max(-1, min(1, d.z))) * 24.0 / t[1])


def dome_face(buf, q, C):
    buf.poly(q, "dome", [_dome_uv(p, C) for p in q], C - sum(q, V()) / 4, P.VERTEX)


def _inset(q, t):
    """Corners of quad q moved inward so every edge moves t (in the quad's plane, convex quads)."""
    n = (q[1] - q[0]).cross(q[3] - q[0]).normalized()
    out = []
    for i in range(4):
        p, a, b = q[i], q[i - 1], q[(i + 1) % 4]
        e1, e2 = (p - a).normalized(), (b - p).normalized()
        n1, n2 = n.cross(e1).normalized(), n.cross(e2).normalized()
        c = (q[0] + q[1] + q[2] + q[3]) / 4
        if n1.dot(c - p) < 0:
            n1, n2 = -n1, -n2
        m = n1 + n2
        out.append(p + m * (t / max(0.2, 1 + n1.dot(n2))))
    return out


def coffer(vx, fx, q, C, depth, star, star_size, f1=0.14, f2=0.12, occ=None, backs=None):
    """Two-step coffer: two sloped rings, each pushed depth/2 away from the hall centre, then the coffer's back face,
    with a tiny emissive square (a star hole) at its centre when `star`. Returns 1 when a star was made.
    The stars are hidden in the bake, so each hole also gets a bake-only plug in `occ`: an open hole is a pinhole
    camera that projects a round sky spot onto the floor and the tiers."""
    size = min((q[1] - q[0]).length, (q[2] - q[1]).length, (q[3] - q[2]).length, (q[0] - q[3]).length)
    rings = [q]
    for f in (f1, f2):
        nxt = _inset(rings[-1], size * f)
        nxt = [p + (p - C).normalized() * depth / 2 for p in nxt]
        rings.append(nxt)
    inward = lambda pts: C - sum(pts, V()) / len(pts)
    for a, b in zip(rings[:-1], rings[1:]):
        for i in range(4):
            face = [a[i], a[(i + 1) % 4], b[(i + 1) % 4], b[i]]
            vx.poly(face, "dome", [_dome_uv(p, C) for p in face], inward(face), P.VERTEX)
    back = rings[-1]
    if backs is not None:
        backs.append([V(p) for p in back])
    if not star:
        vx.poly(back, "dome", [_dome_uv(p, C) for p in back], inward(back), P.VERTEX)
        return 0
    c = sum(back, V()) / 4
    sq = [c + (p - c).normalized() * star_size for p in back]
    for i in range(4):
        face = [back[i], back[(i + 1) % 4], sq[(i + 1) % 4], sq[i]]
        vx.poly(face, "dome", [_dome_uv(p, C) for p in face], inward(face), P.VERTEX)
    fx.poly(sq, "star", [(0, 0)] * 4, inward(sq), P.EMISSIVE)
    if occ is not None:
        occ.poly(sq, "band", [(0, 0)] * 4, inward(sq), P.VERTEX)
    return 1


# ------------------------------------------------------------------------------------------------ shadow (pit) hall

def _u2b(v):
    """Unity (x, y, z) dict -> Blender Vector (x, z, y)."""
    return V((v["x"], v["z"], v["y"]))


def giant_spots(o, U, L, wall, yS, yN, cfg):
    """A13 giant order: pilaster positions (u along the wall frame, deep?) - on the long walls a few deep ones over the
    chasm (between the banks' edges yS, yN) and shallow ones over the banks; near the corners on the short walls."""
    if wall in ("North", "South"):
        n_p = max(2, round((L - 1.6) / 3.2) + 1)
        return [(0.8 + (L - 1.6) * i / (n_p - 1), False) for i in range(n_p)]
    uy = U.y
    to_u = lambda y: (y - o.y) / uy
    out = []
    n_d = cfg.get("giantPitCount", 3)
    for i in range(n_d):
        out.append((to_u(yS + (yN - yS) * (i + 0.5) / n_d), True))
    ends = sorted([o.y, o.y + uy * L])
    for (a, b) in ((ends[0] + 0.8, yS - 1.2), (yN + 1.2, ends[1] - 0.8)):
        if b - a < 0.5:
            continue
        n_s = max(1, round((b - a) / 3.2) + 1)
        for i in range(n_s):
            y = a + (b - a) * (i / (n_s - 1) if n_s > 1 else 0.5)
            out.append((to_u(y), False))
    return out


def arc(buf, a0, a1, y0, y1, rr, key, inward, step=0.5, H=None):
    """A13: a curved strip of the barrel vault (angles a0..a1 about the vault axis, y0..y1, radius rr), one quad per
    <= 0.5 m of arc, facing the axis (inward = -1)."""
    H = ARC_H[0] if H is None else H
    n = max(1, math.ceil(abs(a1 - a0) * rr / 0.5))
    for k in range(n):
        t0, t1 = a0 + (a1 - a0) * k / n, a0 + (a1 - a0) * (k + 1) / n
        tc = (t0 + t1) / 2
        p = lambda t, y: V((rr * math.cos(t), y, H + rr * math.sin(t)))
        nrm = V((math.cos(tc), 0.0, math.sin(tc))) * inward
        _vq(buf, [p(t0, y0), p(t1, y0), p(t1, y1), p(t0, y1)], key, nrm, step=step)


ARC_H = [0.0]


def barrel_vault(B, r, H, y0, y1, m, sun, THROAT, cfg):
    """A13: a coffered semicircular barrel vault along y (radius r about x = 0, springing at z = H, from y0 to y1) with
    the coffer the sun crosses on its way to the mirror's centre m opened as the oculus: a throat sheared along the sun
    (the ray through the hole is never cut by it) and the graded sky above. Lunettes close the two ends. Returns
    (report, portals) as the flat ceiling does."""
    vx, fx = B["vx"], B["fx"]
    ARC_H[0] = H
    n_a = max(4, round(math.pi * r / cfg.get("vaultCoffer", 2.6)))
    n_y = max(2, round((y1 - y0) / cfg.get("vaultCoffer", 2.6)))
    da, dy = math.pi / n_a, (y1 - y0) / n_y
    beam, depth = cfg.get("vaultBeam", 0.6), cfg.get("vaultDepth", 0.32)
    up = -sun
    # where the ray from the mirror toward the sun meets the vault
    px, pz = m.x, m.z - H
    qa = up.x ** 2 + up.z ** 2
    qb = 2 * (px * up.x + pz * up.z)
    qc = px * px + pz * pz - r * r
    t = (-qb + math.sqrt(max(0.0, qb * qb - 4 * qa * qc))) / (2 * qa)
    hit = m + up * t
    ang = math.atan2(hit.z - H, hit.x)
    hi_ = min(n_a - 1, max(0, int(ang / da)))
    hj = min(n_y - 1, max(0, int((hit.y - y0) / dy)))
    P_ = lambda a, y, rr=r: V((rr * math.cos(a), y, H + rr * math.sin(a)))
    made = 0
    report, portals = {}, []
    for i in range(n_a):
        a0, a1 = i * da, (i + 1) * da
        ac = (a0 + a1) / 2
        nin = V((-math.cos(ac), 0.0, -math.sin(ac)))
        for j in range(n_y):
            b0, b1 = y0 + j * dy, y0 + (j + 1) * dy
            O = [P_(a0, b0), P_(a1, b0), P_(a1, b1), P_(a0, b1)]
            C = P_(ac, (b0 + b1) / 2)
            if (i, j) == (hi_, hj):
                zt = max(p.z for p in O) + THROAT
                T = [p + up * ((zt - p.z) / up.z) for p in O]
                for k in range(4):
                    p, q = O[k], O[(k + 1) % 4]
                    inward = C - (p + q) / 2
                    inward.z = 0.0
                    _vq(vx, [p, q, T[(k + 1) % 4], T[k]], "entab", inward.normalized(), step=0.5)
                sx, sy = -sun.x, -sun.y
                sl = math.hypot(sx, sy) or 1.0
                sx, sy = sx / sl, sy / sl
                n_g = 8
                bil = lambda u, w: (T[0].lerp(T[1], u)).lerp(T[3].lerp(T[2], u), w)
                for gi in range(n_g):
                    for gj in range(n_g):
                        u0, u1, w0, w1 = gi / n_g, (gi + 1) / n_g, gj / n_g, (gj + 1) / n_g
                        cu, cw = (u0 + u1) - 1.0, (w0 + w1) - 1.0
                        tt = 0.5 + 0.5 * max(-1.0, min(1.0, (cu * sx + cw * sy) / 0.86))
                        key = "sky_hi" if tt > 0.72 else ("sky" if tt > 0.4 else "sky_lo")
                        fx.poly([bil(u0, w0), bil(u1, w0), bil(u1, w1), bil(u0, w1)], key, [(0, 0)] * 4, (0, 0, -1), P.UNLIT)
                mid = (sum(O, V()) + sum(T, V())) / 8
                half = min(r * da, dy) / 2
                report["shaft"] = dict(x=round(mid.x, 3), y=round(mid.z, 3), z=round(mid.y, 3), half=round(half, 3))
                tc = sum(T, V()) / 4
                portals.append(dict(pos=(tc.x, tc.y, tc.z - 0.05), size=max(r * da, dy), shape="SQUARE"))
                continue
            # A13 review: curved soffit strips and coffer backs (a chord per coffer read as a faceted greenhouse frame)
            ea, eb = (beam / 2) / r, beam / 2
            c1 = min(0.05, depth * 0.35)
            ea2 = ea + c1 / r
            arc(vx, a0, a1, b0, b0 + eb, r, "ceiling", -1)
            arc(vx, a0, a1, b1 - eb, b1, r, "ceiling", -1)
            arc(vx, a0, a0 + ea, b0 + eb, b1 - eb, r, "ceiling", -1)
            arc(vx, a1 - ea, a1, b0 + eb, b1 - eb, r, "ceiling", -1)
            # recess: a chamfer step then straight sides (radial planes on the angle edges, curved bands on the y edges)
            for (ra, rb, ia, ib) in ((r, r + c1, ea, ea2), (r + c1, r + depth, ea2, ea2)):
                ya, yb = (b0 + eb, b1 - eb) if ia == ea else (b0 + eb + c1, b1 - eb - c1)
                yc, yd = b0 + eb + c1, b1 - eb - c1
                for (aa, ab, nsign) in ((a0 + ia, a0 + ib, 1.0), (a1 - ia, a1 - ib, -1.0)):
                    tang = V((-math.sin(aa), 0.0, math.cos(aa))) * nsign
                    _vq(vx, [P_(aa, ya, ra), P_(aa, yb, ra), P_(ab, yd, rb), P_(ab, yc, rb)], "coffer",
                        (tang + nin).normalized() if ra == r else tang)
                for (y_a, y_b, ny) in ((ya, yc, 1.0), (yb, yd, -1.0)):
                    n_s = max(1, math.ceil((a1 - a0) * r / 0.5))
                    for k in range(n_s):
                        t0 = a0 + ia + (a1 - a0 - 2 * ia) * k / n_s
                        t1 = a0 + ia + (a1 - a0 - 2 * ia) * (k + 1) / n_s
                        u0 = a0 + ib + (a1 - a0 - 2 * ib) * k / n_s
                        u1 = a0 + ib + (a1 - a0 - 2 * ib) * (k + 1) / n_s
                        tc = (t0 + t1) / 2
                        nr = V((-math.cos(tc), 0.0, -math.sin(tc)))
                        n = (V((0, ny, 0)) + nr).normalized() if ra == r else V((0, ny, 0))
                        _vq(vx, [P_(t0, y_a, ra), P_(t1, y_a, ra), P_(u1, y_b, rb), P_(u0, y_b, rb)], "coffer", n)
            arc(vx, a0 + ea2, a1 - ea2, b0 + eb + c1, b1 - eb - c1, r + depth, "coffer_back", -1, step=0.6)
            made += 1
    # lunettes: the end walls above the cornice, under the vault
    n_l = 32
    for (y, ny) in ((y0, 1.0), (y1, -1.0)):
        for k in range(n_l):
            t0, t1 = math.pi * k / n_l, math.pi * (k + 1) / n_l
            x0, x1 = r * math.cos(t0), r * math.cos(t1)
            z0, z1 = H + r * math.sin(t0), H + r * math.sin(t1)
            _vq(vx, [V((x0, y, H)), V((x1, y, H)), V((x1, y, z1)), V((x0, y, z0))], "wall", V((0, ny, 0)), step=0.6)
    # bake-only skin behind the vault and the lunettes: the coffer pieces meet in hairline T-junctions, and a corner on
    # one saw the open sky through it (7.5 % of the vault's corners baked > 3 x the median, read as lit crescents)
    occ = B["occ"]
    ro = r + depth + 0.1
    ye0, ye1 = y0 - 0.3, y1 + 0.3
    for i in range(n_a):
        for j in range(n_y):
            if (i, j) == (hi_, hj):
                continue
            jb0 = ye0 if j == 0 else y0 + j * dy
            jb1 = ye1 if j == n_y - 1 else y0 + (j + 1) * dy
            arc(occ, i * da, (i + 1) * da, jb0, jb1, ro, "band", -1, step=2.0)
    for (y, ny) in ((ye0, 1.0), (ye1, -1.0)):
        for k in range(n_l):
            t0, t1 = math.pi * k / n_l, math.pi * (k + 1) / n_l
            _vq(occ, [V((0, y, H)), V((ro * math.cos(t0), y, H + ro * math.sin(t0))),
                      V((ro * math.cos(t1), y, H + ro * math.sin(t1))), V((0, y, H))], "band", V((0, ny, 0)), step=4.0)
    report["coffers"] = made
    report["vault"] = dict(radius=round(r, 3), crown=round(H + r, 3))
    return report, portals


def flat_oculus_ceiling(B, R, cfg, oc, OS, THROAT, sun, ix0, ix1, iy0, iy1, H, extra_holes=()):
    """The pit hall's flat coffered ceiling with a square oculus (A5 - A12; unchanged), returns (report, portals).
    C5M: extra_holes (x0, x1, y0, y1) are cut too (D2's ceiling hatch)."""
    lm, fx = B["lm"], B["fx"]
    Z = V((0, 0, 1))
    night_sky = bool(cfg.get("night") and cfg.get("nightSky"))
    # A5: a coffered ceiling inside the cornice (about 2.6 m coffers); the coffers round the oculus stay flat
    holes = ([(oc.x - OS / 2, oc.x + OS / 2, oc.y - OS / 2, oc.y + OS / 2)] if oc else []) + list(extra_holes)
    report = dict(coffers=coffered_ceiling(B, ix0, ix1, iy0, iy1, H, max(1, round((ix1 - ix0) / 2.6)),
                                           max(1, round((iy1 - iy0) / 2.6)), 0.34, 0.32, holes))
    if oc:
        a = OS / 2
        corners = [V((oc.x - a, oc.y - a, H)), V((oc.x + a, oc.y - a, H)), V((oc.x + a, oc.y + a, H)), V((oc.x - a, oc.y + a, H))]
        for i in range(4):
            p, q = corners[i], corners[(i + 1) % 4]
            inward = V((oc.x, oc.y, H)) - (p + q) / 2
            _quad(lm, p, q - p, Z * THROAT, "entab", (inward.x, inward.y, 0), ("throat", i))
        # A7 (P3.7): the sky is a graded field, not one flat white panel (it read as a fluorescent ceiling light):
        # rings of quads from a pale zone on the sun's side to a deeper blue at the far side, seen past a deeper throat
        # whose sunlit side is baked (oculusThroat)
        sx, sy = -sun.x, -sun.y
        sl = math.hypot(sx, sy) or 1.0
        sx, sy = sx / sl, sy / sl
        n_g = 8
        for gi in range(n_g):
            for gj in range(n_g):
                u0, u1 = -1.4 + 2.8 * gi / n_g, -1.4 + 2.8 * (gi + 1) / n_g
                w0, w1 = -1.4 + 2.8 * gj / n_g, -1.4 + 2.8 * (gj + 1) / n_g
                cu, cw = (u0 + u1) / 2, (w0 + w1) / 2
                t = 0.5 + 0.5 * max(-1.0, min(1.0, (cu * sx + cw * sy) / 1.2))     # 1 toward the sun
                key = "sky_hi" if t > 0.72 else ("sky" if t > 0.4 else "sky_lo")
                if night_sky:
                    key = "night_sky"
                q = [V((oc.x + a * u0, oc.y + a * w0, H + THROAT)), V((oc.x + a * u1, oc.y + a * w0, H + THROAT)),
                     V((oc.x + a * u1, oc.y + a * w1, H + THROAT)), V((oc.x + a * u0, oc.y + a * w1, H + THROAT))]
                fx.poly(q, key, [(0, 0)] * 4, (0, 0, -1), P.UNLIT)
        if night_sky:          # C5M night (D2): a few stars just under the oculus' night sky
            B.setdefault("skylight_stars", []).extend(
                skylight_stars(cfg, oc.x - a, oc.x + a, oc.y - a, oc.y + a, H + THROAT - 0.03, 2))
            report["night"] = True
        # Unity axes, room-local: where the style's shaft starts (oculus throat) and its half size
        report["shaft"] = dict(x=round(oc.x, 3), y=round(H + THROAT * 0.5, 3), z=round(oc.y, 3), half=round(a, 3))

    portals = [dict(pos=(oc.x, oc.y, H + THROAT - 0.05), size=OS, shape="SQUARE")] if oc else []
    return report, portals


def pit_hall(B, R, cfg):
    """A tall stone hall over a chasm crossed by a shadow bridge (contract §3; sample Sandbox_Boullee_02).

    Gameplay data from the level JSON (R.level): the room's shadow surface (its height = the banks' tops), Block
    fixtures (banks = tops at the surface height; others, e.g. the mirror's dais, are stone pedestals), the mirror (the
    oculus is cut where the level sun passes on its way to the mirror's centre), casters and cranks (bake-only
    occluders: the Blender props are drawn by the style at run time). Static light is baked (sky + sun through the
    oculus + a dim fill); the mirror's reflected light is real time (BoulleeMirrorLight + the shell's _RealtimeSun).
    The banks' chasm faces are bake-only too: the A2 pit-edge kit (coping + deep pit wall) is placed over them."""
    level = R.level
    hx, hy, H = R.sx / 2, R.sy / 2, R.H
    ox, oy, oz = R.pos
    rel = lambda w: w - V((ox, oy, oz))
    surf = [s for s in level.get("shadowSurfaces", []) if s.get("roomId") == R.id]
    if len(surf) != 1:
        raise ValueError(f"{R.id}: a pit hall needs exactly one shadow surface")
    ys = surf[0]["y"] - oz
    lm, vx, fx, occ = B["lm"], B["vx"], B["fx"], B["occ"]
    Z = V((0, 0, 1))

    blocks = []
    for f in R.fixtures:
        if f.get("type") != "Block":
            continue
        c, sz = _u2b(f["center"]), _u2b(f["size"])
        lo, hi = c - sz / 2, c + sz / 2
        blocks.append((f["id"], lo, hi, abs(hi.z - ys) < 0.05))
    banks = [b for b in blocks if b[3]]
    if not banks:
        raise ValueError(f"{R.id}: no bank (Block whose top is the shadow surface at local y {ys})")
    E = 0.01

    # A4 deep pit (user feedback: "a deep stone pit with readable depth, not a brown water surface"): the chasm between
    # the banks drops pitDepth below the shadow surface (far under the gameplay floor at y 0, which only the PitZone
    # trigger ever reaches: the player is returned long before). Coursed walls step in every pitLevel metres, so lit
    # ledges recede downward; a dark polished drip course rings the rim under the coping; the floor is faint far below.
    # The light falling off with depth is the bake (the only light comes from above), not a fog plane.
    near = [b for b in banks if b[2].y < 0]
    far = [b for b in banks if b[1].y > 0]
    if len(near) != 1 or len(far) != 1 or any(abs(b[1].x + hx) > 0.01 or abs(b[2].x - hx) > 0.01 for b in near + far):
        raise ValueError(f"{R.id}: the pit hall form needs one near (south) and one far (north) bank spanning the room's width")
    yS, yN = near[0][2].y, far[0][1].y
    depth = cfg.get("pitDepth", 20.0)
    level_h = cfg.get("pitLevel", 4.0)
    step_in = cfg.get("pitStep", 0.16)
    zb = ys - depth
    # A13 (Ch5_A13_Plan, massing option C "giant order"): no ring round the chasm (the fillet + drip course read as a
    # pool's edge from above); the long walls drop flush into the pit, cut by deep pilasters rising out of it
    giant = cfg.get("giantOrder", False)
    rim = [] if giant else [(ys - 0.06, ys, "pit_ledge"), (ys - 0.30, ys - 0.06, "band")]     # a fillet, the drip course
    z = ys if giant else ys - 0.30
    k = 0
    while z > zb + 1e-6:
        z1 = max(zb, z - (level_h - (0.30 if k == 0 and not giant else 0.0)))
        rim.append((z1, z, ("pit" if k == 0 else "pit_low", k)))      # A5: large ashlar under the rim, brick below
        z, k = z1, k + 1
    for (za, zt, key) in rim:
        lvl = key[1] if isinstance(key, tuple) else 0
        kk = key[0] if isinstance(key, tuple) else key
        i = lvl * step_in
        x0, x1, y0, y1 = -hx + i, hx - i, yS + i, yN - i
        h = zt - za
        sides = [(V((x0, y0, za)), V((0, 1, 0)), V((1, 0, 0)), y1 - y0, "W"), (V((x1, y1, za)), V((0, -1, 0)), V((-1, 0, 0)), y1 - y0, "E"),
                 (V((x1, y0, za)), V((-1, 0, 0)), V((0, 1, 0)), x1 - x0, "S"), (V((x0, y1, za)), V((1, 0, 0)), V((0, -1, 0)), x1 - x0, "N")]
        for (o, ax, n, L, nm) in sides:
            G.grid_rect(lm, o, ax, Z, L, h, [], kk, n, ("pitwall", nm, lvl, round(za, 3)))
        if isinstance(key, tuple) and za > zb + 1e-6 and step_in > 1e-6:
            # (A7, P3.3: pitStep 0 = flush walls; the stepped ledges read as nested thin frames, an "infinity mirror")
            # the ledge where the next level steps in (faces up, catches the light from above)
            ring = [((x0, y0), (x1, y0 + step_in)), ((x0, y1 - step_in), (x1, y1)),
                    ((x0, y0 + step_in), (x0 + step_in, y1 - step_in)), ((x1 - step_in, y0 + step_in), (x1, y1 - step_in))]
            for ri, ((ax0, ay0), (ax1, ay1)) in enumerate(ring):
                G.planar(lm, [V((ax0, ay0, za)), V((ax1, ay0, za)), V((ax1, ay1, za)), V((ax0, ay1, za))], "pit_ledge",
                         (0, 0, 1), (1, 0, 0), (0, 1, 0), ("ledge", lvl, ri))
    fi = (k - 1) * step_in
    G.grid_rect(lm, (-hx + fi, yS + fi, zb), (1, 0, 0), (0, 1, 0), 2 * (hx - fi), (yN - yS) - 2 * fi, [], "pit_floor", (0, 0, 1), "pitfloor")

    # coping along the two bank edges: honed limestone blocks (1 m, 5 mm open joints), top flush with the bank,
    # a 6 cm lip over the pit with a chamfered nose and an undercut; the bank top is cut under it
    COPE_W, COPE_T, COPE_LIP, COPE_J = cfg.get("copingWidth", 0.5), 0.24, 0.06, 0.005
    # A14 (Ch5_A14_Plan P1.1): seen at a grazing angle the 5 mm open joints (geometry) and the 1.2 cm nose chamfer
    # were sub-pixel and broke into dotted lines, and the seam where the coping meets the cut bank floor showed a
    # dotted crack; "solidCoping": one strip (the joints are the texture's, mip-filtered), a 3 cm chamfer, the top
    # 3 mm proud of the bank and lapped 1.5 cm over the cut edge (art only: no collider)
    solid_cope = cfg.get("solidCoping", False)
    if solid_cope:
        COPE_J = 0.0
    CC = 0.03 if solid_cope else 0.012
    PROUD, LAP = (0.003, 0.015) if solid_cope else (0.0, 0.0)
    vxb = B["vx"]
    cope_holes = {}
    for (bank, edge_y, outward) in ((near[0], yS, 1.0), (far[0], yN, -1.0)):
        y_in = edge_y - outward * COPE_W
        cope_holes[bank[0]] = (min(edge_y, y_in), max(edge_y, y_in))
        n_blocks = max(1, round(2 * hx / 1.0))
        bw = 2 * hx / n_blocks
        Pq = V((0, edge_y, ys - COPE_T))
        Nq = V((0, -outward, 0))         # the wall frame's "outward" = into the bank; d runs toward the pit
        ptq = lambda u, v, d, Pq=Pq, Nq=Nq: Pq + V((1, 0, 0)) * u + Z * v - Nq * d
        c = CC
        if solid_cope:
            n_blocks, bw = 1, 2 * hx
        for bi in range(n_blocks):
            bx0 = -hx + bi * bw + (COPE_J / 2 if bi > 0 else 0.0)
            bx1 = -hx + (bi + 1) * bw - (COPE_J / 2 if bi < n_blocks - 1 else 0.0)
            _vq(vxb, [ptq(bx0, COPE_T + PROUD, -COPE_W - LAP), ptq(bx1, COPE_T + PROUD, -COPE_W - LAP), ptq(bx1, COPE_T + PROUD, COPE_LIP - c), ptq(bx0, COPE_T + PROUD, COPE_LIP - c)], "pit_coping", Z)
            if solid_cope:     # the 3 mm back edge of the proud top, facing into the bank
                _vq(vxb, [ptq(bx1, COPE_T, -COPE_W - LAP), ptq(bx0, COPE_T, -COPE_W - LAP), ptq(bx0, COPE_T + PROUD, -COPE_W - LAP), ptq(bx1, COPE_T + PROUD, -COPE_W - LAP)], "pit_coping", Nq)
            _vq(vxb, [ptq(bx0, COPE_T + PROUD, COPE_LIP - c), ptq(bx1, COPE_T + PROUD, COPE_LIP - c), ptq(bx1, COPE_T - c, COPE_LIP), ptq(bx0, COPE_T - c, COPE_LIP)], "pit_coping", Z - Nq)
            _vq(vxb, [ptq(bx0, COPE_T - c, COPE_LIP), ptq(bx1, COPE_T - c, COPE_LIP), ptq(bx1, 0.06, COPE_LIP), ptq(bx0, 0.06, COPE_LIP)], "pit_coping", -Nq)
            _vq(vxb, [ptq(bx0, 0.06, COPE_LIP), ptq(bx1, 0.06, COPE_LIP), ptq(bx1, 0.0, 0.0), ptq(bx0, 0.0, 0.0)], "pit_coping", -Z - Nq)
            for ux, sgn in ((bx0, -1.0), (bx1, 1.0)):
                if not solid_cope and ((sgn < 0 and bi > 0) or (sgn > 0 and bi < n_blocks - 1)):   # joint faces (the gap's sides)
                    _vq(vxb, [ptq(ux, 0.0, 0.0), ptq(ux, 0.06, COPE_LIP), ptq(ux, COPE_T, COPE_LIP), ptq(ux, COPE_T, -COPE_W)],
                        "pit_coping", V((sgn, 0, 0)), step=1.0)

    # walls (A5, review ③): ashlar above the banks; pilasters from the banks to a proud matte dark string course over
    # the niches (A4's thin polished bands read as blue tape); plain upper wall; a crown cornice under the ceiling
    door_top = 0.0
    for wall in ("North", "South", "East", "West"):
        door_top = max(door_top, niche_top(R.door_holes(wall)))
    course = max(ys + 3.0, door_top + 0.08)
    # A10 (Ch5_A10_Plan P0.2): A5's 34 x 14 cm string course and 60 cm x 12 cm pilasters with a dark base and a pale
    # capital read as a pool's handrail and trim strips; a deep stone course (56 x 30 cm, it throws a band of shadow)
    # and broad pilasters of one stone (base and capital the shaft's own key, reading by their steps only)
    SC_H, SC_D = 0.56, 0.30
    CH, CD = cfg.get("corniceHeight", 0.62), cfg.get("corniceDepth", 0.42)
    stripes = [(ys, H - CH, "wall")]
    # A14 (Ch5_A14_Plan P0.4): the end wall the bridge walks toward read bright and flat; a deep blind niche over its
    # door (above the door's attic, below the cornice) throws a block of shadow and gives the wall a depth
    niche_wall = cfg.get("endNiche")
    # A15 P1 (user): the framed square niche read as a second door / window over the door; now one shallow round-
    # arched recess the width of the wall, from the platform to the cornice, the door in a wall-flush block at its
    # foot: shaped only by the set-back and the arch's shadow (Boullee's small door under a giant arch)
    ARCH_INSET, NICHE_D = cfg.get("endArchInset", 1.2), cfg.get("endNicheDepth", 0.5)
    ARCH_SEG = 32
    for wall in ("North", "South", "East", "West"):
        o, U, N, L = R.wall_frame(wall)
        doors = R.door_holes(wall)
        cut = [h[:4] for h in doors] + bed_rects(doors, course - 0.01)
        niche = None
        if wall == niche_wall and doors:
            au0, au1 = ARCH_INSET, L - ARCH_INSET
            crown = H - CH - 0.35
            spring = crown - (au1 - au0) / 2
            d0 = doors[0]
            # the door stays in the wall plane on two wall-flush blocks hidden behind its own surround: the
            # architrave's outline, then the narrower attic with its cornice
            ft = d0[4].get("frameThickness", 0.15)
            vt, dc = d0[3] + ft, (d0[0] + d0[1]) / 2
            lower = (d0[0] - ft - ARCH_W, d0[1] + ft + ARCH_W, ys, vt + ARCH_W)
            aw = PLATE_HALF_W + ATTIC_SIDE + CORNICE_OVER
            upper = (dc - aw, dc + aw, vt + ARCH_W, vt + PLATE_HI + ATTIC_TOP + CORNICE_H)
            blk = (lower, upper)
            half = max(abs(lower[0] - (au0 + au1) / 2), abs(lower[1] - (au0 + au1) / 2))
            if spring > ys + 1.0 and upper[3] < spring + math.sqrt(max(0.0, ((au1 - au0) / 2) ** 2 - half ** 2)) - 0.8:
                niche = (au0, au1, ys, crown, spring, blk)
                # the recess's bounding box minus the door blocks (the spandrels above the arch are drawn back)
                cut += rect_minus((au0, au1, ys, crown), list(blk))
        for (_, lo, hi, _) in blocks:      # the parts of the wall hidden inside a block that touches it
            if wall == "North" and hi.y > hy - E or wall == "South" and lo.y < -hy + E:
                cut.append((lo.x + hx, hi.x + hx, lo.z, hi.z))
            if wall == "East" and hi.x > hx - E or wall == "West" and lo.x < -hx + E:
                cut.append((lo.y + hy, hi.y + hy, lo.z, hi.z))
        for (a, b, key) in stripes:
            if b - a < 1e-6:
                continue
            local = [(u0, u1, max(v0, a) - a, min(v1, b) - a) for (u0, u1, v0, v1) in cut if v1 > a + 1e-6 and v0 < b - 1e-6]
            G.grid_rect(lm, o + Z * a, U, Z, L, b - a, local, key, -N, ("wall", wall, key, round(a, 3)))
        door_reveals_and_closets(B, R, wall, o, U, N, doors)
        door_niche(B, R, wall, o, U, N, doors, course - 0.01)
        # pilasters: about every 3.2 m along the long walls, near the corners of the short ones, clear of door niches
        P0 = V(o)
        ptw = lambda u, v, d, P0=P0, U=U, N=N: P0 + U * u + Z * v - N * d
        clear = [(h[0] - 0.75, h[1] + 0.75) for h in doors]
        if niche is not None:
            nu0, nu1, nv0, crown, spring, blk = niche
            D, R_ = NICHE_D, (nu1 - nu0) / 2
            uc = (nu0 + nu1) / 2
            clear.append((nu0 - 0.9, nu1 + 0.9))
            Uv, Nv = V(U), V(N)
            nm = ("niche", wall)
            # the recess back: one light-mapped panel behind the whole arch (its part above the curve is behind the
            # spandrels), the door blocks cut out; its courses sit half a course off the front wall's (review: two
            # planes must read as two layers, not one wall with a line drawn on it)
            half = P.ASHLAR_MODULE[1] / 2
            G.grid_rect(lm, ptw(nu0, nv0, -D), Uv, Z, nu1 - nu0, crown - nv0,
                        [(b[0] - nu0, b[1] - nu0, b[2] - nv0, b[3] - nv0) for b in blk], "niche_back", -Nv, nm + ("back",),
                        uv_fn=lambda p: G.tex_uv_metric("niche_back", p.dot(Uv) + P.ASHLAR_MODULE[0] / 2, p.z + half))
            arc = [(uc - R_ * math.cos(math.pi * k / ARCH_SEG), spring + R_ * math.sin(math.pi * k / ARCH_SEG))
                   for k in range(ARCH_SEG + 1)]
            # the spandrels: light-mapped fans from the upper corners (A15 review: vertex-lit strips stepped)
            mid_k = ARCH_SEG // 2
            for corner, rng in (((nu0, crown), range(0, mid_k)), ((nu1, crown), range(mid_k, ARCH_SEG))):
                for k in rng:
                    (ua, va), (ub, vb) = arc[k], arc[k + 1]
                    G.planar(lm, [ptw(*corner, 0), ptw(ua, va, 0), ptw(ub, vb, 0)], "wall", -Nv, Uv, Z, nm + ("spandrel",))
            # the soffit (intrados), light-mapped on one chart unrolled along the arc: it takes the bounce light
            s_len = 0.0
            for (ua, va), (ub, vb) in zip(arc[:-1], arc[1:]):
                seg = math.hypot(ub - ua, vb - va)
                mid = V(((ua + ub) / 2 - uc, (va + vb) / 2 - spring))
                inward = -(Uv * mid.x + Z * mid.y).normalized()
                pts = [ptw(ua, va, 0), ptw(ua, va, -D), ptw(ub, vb, -D), ptw(ub, vb, 0)]
                luv = [(s_len, 0.0), (s_len, D), (s_len + seg, D), (s_len + seg, 0.0)]
                uv = [G.tex_uv_metric("wall", a, b) for (a, b) in luv]
                lm.poly(pts, "wall", uv, inward, P.BAKED, nm + ("soffit",), luv)
                s_len += seg
            for (u, sgn) in ((nu0, 1.0), (nu1, -1.0)):           # the jambs under the springing
                G.planar(lm, [ptw(u, nv0, 0), ptw(u, spring, 0), ptw(u, spring, -D), ptw(u, nv0, -D)], "wall", Uv * sgn,
                         Nv, Z, nm + ("jamb", sgn))
            lo_b = blk[0]
            _vq(vx, [ptw(nu0, nv0, 0), ptw(nu0, nv0, -D), ptw(lo_b[0], nv0, -D), ptw(lo_b[0], nv0, 0)], "bank_floor", Z)
            _vq(vx, [ptw(lo_b[1], nv0, 0), ptw(lo_b[1], nv0, -D), ptw(nu1, nv0, -D), ptw(nu1, nv0, 0)], "bank_floor", Z)
            # the door blocks' sides and tops (their faces are the wall itself)
            for (b0, b1, bv0, bv1) in blk:
                _vq(vx, [ptw(b0, bv0, 0), ptw(b0, bv1, 0), ptw(b0, bv1, -D), ptw(b0, bv0, -D)], "wall", -Uv)
                _vq(vx, [ptw(b1, bv0, 0), ptw(b1, bv0, -D), ptw(b1, bv1, -D), ptw(b1, bv1, 0)], "wall", Uv)
                _vq(vx, [ptw(b0, bv1, 0), ptw(b1, bv1, 0), ptw(b1, bv1, -D), ptw(b0, bv1, -D)], "wall", Z)
            # bake-only: closes the recess from outside (no sky through the cut's edges)
            G.box(occ, (ptw(nu0, nv0, -D - 0.15) + ptw(nu1, crown, -D - 0.15)) / 2,
                  V((abs(Uv.x) * (nu1 - nu0 + 0.4) + abs(Nv.x) * 0.3, abs(Uv.y) * (nu1 - nu0 + 0.4) + abs(Nv.y) * 0.3, crown - nv0 + 0.4)),
                  "band", mode=P.VERTEX)
        if giant:
            # A13: a giant order up to the cornice. Over the banks (where the player walks: no collider on the art) the
            # pilasters stay shallow; over the chasm they are deep and wide and rise from far down in the pit
            top = H - CH
            for (u, deep) in giant_spots(o, U, L, wall, yS, yN, cfg):
                if any(c0 < u < c1 for (c0, c1) in clear):
                    continue
                if deep:
                    pilaster(vx, ptw, U, Z, N, u, zb + 2.0, top, w=cfg.get("giantWidth", 1.5), proud=cfg.get("giantProud", 0.9),
                             base_h=0.6, cap_h=0.55, base_key="pilaster", cap_key="pilaster")
                else:
                    pilaster(vx, ptw, U, Z, N, u, ys, top, w=0.9, proud=0.26, base_h=0.55, cap_h=0.45,
                             base_key="pilaster", cap_key="pilaster")
            continue
        n_p = max(2, round((L - 1.6) / 3.2) + 1)
        spots = [0.8 + (L - 1.6) * i / (n_p - 1) for i in range(n_p)]
        for u in spots:
            if any(c0 < u < c1 for (c0, c1) in clear):
                continue
            pilaster(vx, ptw, U, Z, N, u, ys, course, w=0.9, proud=0.26, base_h=0.55, cap_h=0.30,
                     base_key="pilaster", cap_key="pilaster")
    # the string course and the crown cornice, swept round the hall (mitred corners)
    sc_prof = [(0.0, 0.0), (SC_D - 0.02, 0.0), (SC_D, 0.02), (SC_D, SC_H - 0.06), (SC_D + 0.03, SC_H - 0.04),
               (SC_D + 0.03, SC_H), (0.0, SC_H)]
    if not giant:
        ring_sweep(vx, hx, hy, course, sc_prof, "string", step=0.5)
    ring_sweep(vx, hx, hy, H - CH, cornice_profile(CH, CD), "cornice", step=0.5)

    # blocks: banks (stone top, chasm faces bake-only under the kit) and pedestals (ashlar, dark band, slab top)
    for (bid, lo, hi, is_bank) in blocks:
        if is_bank and bid in cope_holes:
            cy0, cy1 = cope_holes[bid]
            G.grid_rect(lm, (lo.x, lo.y, hi.z), (1, 0, 0), (0, 1, 0), hi.x - lo.x, hi.y - lo.y,
                        [(0.0, hi.x - lo.x, cy0 - lo.y, cy1 - lo.y)], "bank_floor", (0, 0, 1), ("top", bid))
        else:
            top = [V((lo.x, lo.y, hi.z)), V((hi.x, lo.y, hi.z)), V((hi.x, hi.y, hi.z)), V((lo.x, hi.y, hi.z))]
            G.planar(lm, top, "bank_floor", (0, 0, 1), (1, 0, 0), (0, 1, 0), ("top", bid))
        c, sz = (lo + hi) / 2, hi - lo
        sides = {"+x": hi.x > hx - E, "-x": lo.x < -hx + E, "+y": hi.y > hy - E, "-y": lo.y < -hy + E}
        if is_bank:
            continue
        band_lo = hi.z - 0.42
        for nm, (n, ax) in {"+x": ((1, 0, 0), (0, 1, 0)), "-x": ((-1, 0, 0), (0, 1, 0)),
                             "+y": ((0, 1, 0), (1, 0, 0)), "-y": ((0, -1, 0), (1, 0, 0))}.items():
            if sides[nm]:
                continue
            n, ax = V(n), V(ax)
            ext = abs(ax.dot(sz)) / 2
            fc = c + V((n.x * sz.x / 2, n.y * sz.y / 2, 0))
            p0 = V((fc.x, fc.y, lo.z)) - ax * ext
            for (a, b, key) in ((0.0, band_lo - lo.z, "plinth"), (band_lo - lo.z, band_lo - lo.z + 0.12, "band"),
                                (band_lo - lo.z + 0.12, sz.z, "plinth")):
                _quad(lm, p0 + Z * a, ax * (2 * ext), Z * (b - a), key, n, ("ped", bid, nm, key))

    # ceiling with a square oculus where the sun passes on its way to the mirror, a throat and the sky above it
    sun = level.get("sun", {}).get("direction") or {"x": -0.05, "y": -1.0, "z": 0.18}
    sun = _u2b(sun).normalized()
    mirrors = [m for m in level.get("mirrors", []) if m.get("roomId") == R.id]
    OS = cfg.get("oculusSize", 2.8)
    THROAT = cfg.get("oculusThroat", 1.6)
    oc = None
    if mirrors:
        m = rel(_u2b(mirrors[0]["position"]))
        rise = (H - m.z) / max(0.05, -sun.z)
        e = m - sun * rise
        oc = V((min(max(e.x, -hx + OS / 2 + 0.3), hx - OS / 2 - 0.3), min(max(e.y, -hy + OS / 2 + 0.3), hy - OS / 2 - 0.3), H))
    ix0, ix1, iy0, iy1 = -hx + CD, hx - CD, -hy + CD, hy - CD
    if cfg.get("vault", False) and mirrors:
        # A13: a coffered barrel vault springing from the cornice, one coffer opened as the oculus over the mirror
        m = rel(_u2b(mirrors[0]["position"]))
        report, portals = barrel_vault(B, ix1, H, iy0, iy1, m, sun, THROAT, cfg)
    else:
        report, portals = flat_oculus_ceiling(B, R, cfg, oc, OS, THROAT, sun, ix0, ix1, iy0, iy1, H)

    # bake-only stand-ins for the run-time props: mirror (on its dais), casters, cranks
    for mm in mirrors:
        m = rel(_u2b(mm["position"]))
        G.box(occ, V((m.x, m.y, m.z - 2.9 + 1.0)), V((2.9, 2.9, 2.0)), "band", mode=P.VERTEX)
        G.box(occ, V((m.x, m.y, m.z)), V((2.4, 0.5, 2.4)), "band", mode=P.VERTEX)
        for k in mm.get("cranks", []):
            kp = rel(_u2b(k["position"]))
            G.box(occ, V((kp.x, kp.y, kp.z + 0.68)), V((0.8, 0.8, 1.36)), "band", mode=P.VERTEX)
    for cst in level.get("casters", []):
        if cst.get("roomId") == R.id:
            G.box(occ, rel(_u2b(cst["center"])), _u2b(cst["size"]), "band", mode=P.VERTEX)

    lights = [dict(kind="area", pos=(0, 0, H - 0.3), dir=(0, 0, -1), size=min(R.sx, R.sy) * 0.6,
                   power=cfg.get("fillPower", 900.0), colour=(0.92, 0.92, 0.95)),
              dict(kind="area", pos=(0, 0, ys + 0.3), dir=(0, 0, 1), size=cfg.get("bounceSize", min(R.sx, R.sy) * 0.5),
                   power=cfg.get("bouncePower", 500.0), colour=(1.0, 0.88, 0.72))]
    if cfg.get("pitGlowPower", 0.0) > 0:     # a faint floor far below: a weak cool skylight-like bounce on the
        # floor and the lowest courses only (it faces down from a few metres up, so the upper pit stays dark)
        lights.append(dict(kind="area", pos=(0, (yS + yN) / 2, zb + 3.0), dir=(0, 0, -1), size=min(2 * hx, yN - yS) * 0.6,
                           power=cfg["pitGlowPower"], colour=(0.80, 0.84, 0.95)))
    report["pit"] = dict(compiled=True, bottom=round(zb, 3), surface=round(ys, 3))
    hidden = [b[0] for b in blocks]
    return dict(lights=lights, sky=True, sun=True, hidden_fixtures=hidden, report=report, realtime_sun=True,
                portals=portals)


# ------------------------------------------------------------------------------------------------ C5M dome over a moat

def _face_minus(lo, hi, axis, side, others, E=0.01):
    """Rectangles (in the face's (u, z) coordinates) a vertical block face leaves uncovered by touching blocks.
    axis 0: face at x = lo.x / hi.x (u along y); axis 1: face at y (u along x). side -1 = the lo face, +1 = the hi face."""
    plane = (lo if side < 0 else hi)[axis]
    ua, ub = (lo.y, hi.y) if axis == 0 else (lo.x, hi.x)
    holes = []
    for (_, olo, ohi) in others:
        oplane = (ohi if side < 0 else olo)[axis]
        if abs(oplane - plane) > E:
            continue
        oa, ob = (olo.y, ohi.y) if axis == 0 else (olo.x, ohi.x)
        a, b = max(ua, oa), min(ub, ob)
        if b - a > E:
            holes.append((a - ua, b - ua))
    return ua, ub, holes


def dome_moat(B, R, cfg):
    """C5M (Level_C5_Monument H1): a square stone hall whose walls drop into a dark moat round a central island, under a
    coffered hemisphere. Gameplay data from the level JSON: banks = Block fixtures whose tops are the room's shadow
    surfaces' height (platforms, bridge, island, landings); the mirror (the coffer the sun crosses on its way to the
    mirror's centre is opened as the sun aperture: a throat along the sun and the sky); casters and cranks are bake-only
    stand-ins (their props are drawn at run time). Day: star holes pierce the coffers ("stars at noon").
    The pit's art floor stays pitDepth under the banks but never deeper than pitFloor (room-local; H1's crypt D2 lies
    right under it). Collision is never here: the banks' and walls' colliders stay; their greybox renderers are hidden."""
    level = R.level
    hx, hy, H = R.sx / 2, R.sy / 2, R.H
    ox, oy, oz = R.pos
    rel = lambda w: w - V((ox, oy, oz))
    lm, vx, fx, occ, vault = B["lm"], B["vx"], B["fx"], B["occ"], B["vault"]
    Z = V((0, 0, 1))
    surfs = [s_ for s_ in level.get("shadowSurfaces", []) if s_.get("roomId") == R.id]
    if not surfs:
        raise ValueError(f"{R.id}: a dome moat hall needs shadow surfaces (their height = the banks' tops)")
    zp = surfs[0]["y"] - oz
    blocks, others = [], []
    for f in R.fixtures:
        if f.get("type") != "Block":
            continue
        c, sz = _u2b(f["center"]), _u2b(f["size"])
        lo, hi = c - sz / 2, c + sz / 2
        (blocks if abs(hi.z - zp) < 0.05 and lo.z < 0.05 else others).append((f["id"], lo, hi))
    if not blocks:
        raise ValueError(f"{R.id}: no bank (Block from the floor to the shadow surface height {zp})")
    zb = max(zp - cfg.get("pitDepth", 20.0), cfg.get("pitFloor", 0.0))
    zs = zp + cfg.get("springing", 8.0)
    cd = cfg.get("corniceDepth", 0.6)
    ent = cfg.get("entablature", 1.4)
    cz = zs - ent
    RD = min(hx, hy) - cd
    if RD <= 4:
        raise ValueError(f"{R.id}: room too small for a dome")

    # walls: from the pit floor to the entablature, door openings at their elevations
    for wall in ("North", "South", "East", "West"):
        o, U, N, L = R.wall_frame(wall)
        o, U, N = V(o), V(U), V(N)
        holes = R.door_holes(wall)
        if any(h[3] + h[4].get("frameThickness", 0.15) + ARCH_W > cz - 0.02 for h in holes):
            raise ValueError(f"{R.id}: a {wall} door surround reaches the entablature")
        rects = [(h[0], h[1], h[2] - zb, h[3] - zb) for h in holes] + [(a, b, c_ - zb, d - zb) for (a, b, c_, d) in bed_rects(holes, cz - 0.01)]
        G.grid_rect(lm, o + Z * zb, U, Z, L, cz - zb, rects, "wall", -N, ("wall", wall))
        door_reveals_and_closets(B, R, wall, o, U, N, holes)
        door_niche(B, R, wall, o, U, N, holes, cz - 0.01)
        # giant order: pilasters from the pit floor to the entablature where the wall stands over the pit (§18.4 ②),
        # kept clear of the banks against this wall
        pt = lambda u, v, d, o=o, U=U, N=N: o + U * u + Z * v - N * d
        cover = []
        for (_, lo, hi) in blocks:
            if wall == "North" and hi.y >= hy - 0.01:
                cover.append((lo.x + hx, hi.x + hx))
            elif wall == "South" and lo.y <= -hy + 0.01:
                cover.append((lo.x + hx, hi.x + hx))
            elif wall == "East" and hi.x >= hx - 0.01:
                cover.append((lo.y + hy, hi.y + hy))
            elif wall == "West" and lo.x <= -hx + 0.01:
                cover.append((lo.y + hy, hi.y + hy))
        free, u = [], 0.0
        for (a, b) in sorted(cover):
            if a > u:
                free.append((u, a))
            u = max(u, b)
        if u < L:
            free.append((u, L))
        pw, pp, clear = cfg.get("giantWidth", 1.2), cfg.get("giantProud", 0.45), 1.0
        for (a, b) in free:
            a2, b2 = a + clear + pw / 2, b - clear - pw / 2
            if b2 < a2 - 1e-6:
                continue
            n_p = max(1, int((b2 - a2) / cfg.get("giantSpacing", 4.0)) + 1)
            for k in range(n_p):
                uu = a2 + (b2 - a2) * (k / (n_p - 1) if n_p > 1 else 0.5)
                pilaster(vx, pt, U, Z, N, uu, zb, cz, w=pw, proud=pp, base_h=0.6, cap_h=0.4)
    # entablature: a crown moulding round the four walls, then the flat ring soffit (square -> circle) at the springing
    ring_sweep(vx, hx, hy, cz, cornice_profile(ent, cd), "cornice", step=0.4)
    NS = cfg.get("segments", 128)
    for k in range(NS):
        a, b = 2 * math.pi * k / NS, 2 * math.pi * (k + 1) / NS
        def on_square(t, h=hx - cd):
            c_, s_ = math.cos(t), math.sin(t)
            m = h / max(abs(c_), abs(s_))
            return V((m * c_, m * s_, zs))
        pa, pb = V((RD * math.cos(a), RD * math.sin(a), zs)), V((RD * math.cos(b), RD * math.sin(b), zs))
        qa, qb = on_square(a), on_square(b)
        if (qa - pa).length < 0.02 and (qb - pb).length < 0.02:
            continue
        quad = 8 * k // NS
        G.planar(lm, [pa, pb, qb, qa], "ceiling", (0, 0, -1), (1, 0, 0), (0, 1, 0), ("soffit", quad))
    # springing ring: a dark band and a moulding on the circle, the dome rises from it
    G.lathe(vx, [(RD, zs, RD - 0.25, zs, "string", -1, 0), (RD - 0.25, zs, RD - 0.25, zs + 0.35, "string", 1, 0),
                 (RD - 0.25, zs + 0.35, RD, zs + 0.45, "string", 1, 0)], NS, [(0.0, 2 * math.pi)], "spring", mode=P.VERTEX)

    # dome: coffer rows (square coffers: row height ~ the row's arc width), a plain band and a closed crown
    # (C5M night look: the room's own "sun" = the moon, so the aperture opens where the moon reaches the mirror:
    # Ch5_Night_Amendment Q6, a low coffer on the south side of the dome)
    sun = cfg.get("sun") or (level.get("sun", {}) or {}).get("direction") or {"x": -0.05, "y": -1.0, "z": 0.18}
    sun = _u2b(sun).normalized()
    up = -sun
    C = V((0, 0, zs))
    NCOL = cfg.get("columns", 40)
    depth = cfg.get("cofferDepth", 0.6)
    phis, phi = [], 0.0
    while phi < math.radians(cfg.get("cofferTop", 70)):
        phis.append(phi)
        phi += 2 * math.pi * math.cos(phi) / NCOL * 1.05
    plain_from = len(phis)
    phis += [math.radians(80), math.radians(89.5)]
    grid = [[C + RD * V((math.cos(p_) * math.cos(2 * math.pi * i / NCOL), math.cos(p_) * math.sin(2 * math.pi * i / NCOL),
                         math.sin(p_))) for i in range(NCOL)] for p_ in phis]
    # the sun aperture: the coffer the ray from the mirror toward the sun crosses
    mirrors = [m_ for m_ in level.get("mirrors", []) if m_.get("roomId") == R.id]
    hit_ij, report, portals = None, {}, []
    if mirrors:
        mc = rel(_u2b(mirrors[0]["position"]))
        d0 = mc - C
        qb_ = 2 * d0.dot(up)
        qc_ = d0.dot(d0) - RD * RD
        t_ = (-qb_ + math.sqrt(max(0.0, qb_ * qb_ - 4 * qc_))) / 2
        hit = mc + up * t_
        hp = math.asin(max(-1.0, min(1.0, (hit.z - C.z) / RD)))
        ht = math.atan2(hit.y, hit.x) % (2 * math.pi)
        # an n x n block of coffers centred on the hit (one coffer high on the dome is narrower than the mirror)
        na = cfg.get("apertureCells", 2)
        fj = next((j + (hp - phis[j]) / (phis[j + 1] - phis[j]) for j in range(len(phis) - 1) if phis[j] <= hp < phis[j + 1]),
                  plain_from - 1.0)
        hj = max(0, min(plain_from - 1 - na, int(round(fj - na / 2))))
        hi_ = int(round(ht / (2 * math.pi / NCOL) - na / 2)) % NCOL
        hit_ij = (hj, hi_)
        ap_cells = {(hj + a, (hi_ + b) % NCOL) for a in range(na) for b in range(na)}
        report["sunAperture"] = dict(row=hj, column=hi_, cells=na, phi=round(math.degrees(hp), 2))
    import random
    rng = random.Random(cfg.get("seed", 7))
    star_prob = cfg.get("stars", 0.35)      # day and night: the coffers' pierced stars (Boullée's "stars at noon")
    stars = 0
    THROAT = cfg.get("oculusThroat", 2.0)
    # A8 for C5M (2026-11-27, user: the dome closing in chapter 5's hall too): each coffer row is one ring (its coffers
    # in the vault buffer, its star holes and, in the aperture's row, the sun / moon coffer's throat, sky, moon and
    # stars: the parts that would hang in the open sky), the plain band and the closed crown the last ring ("cap": it
    # closes from the axis outward, BoulleeDomeReveal.RingScale). The faces are split into "DomeRing_<k>" objects after
    # the bake (compile_boullee_room.split_rings); the day and the night look have the same rows, so the rings match.
    # The emissive star holes / moon fade in one by one after the dome has closed (UV "VL".x = 1 + reveal seconds,
    # SHD_Boullee_Compiled + the reveal's _BoulleeHoleClock)
    reveal = bool(cfg.get("domeReveal", True))
    rings, ring_parts, lit = [], [], []
    for j in range(len(phis) - 1):
        if reveal and j < plain_from:
            rings.append([len(vault.faces), None, phis[j], phis[j + 1] if j < plain_from - 1 else 90.0 * math.pi / 180])
            ring_parts.append([len(fx.faces), len(vx.faces)])
        for i in range(NCOL):
            q = [grid[j][i], grid[j][(i + 1) % NCOL], grid[j + 1][(i + 1) % NCOL], grid[j + 1][i]]
            if j >= plain_from - 1:
                dome_face(vault, q, C)
                continue
            if hit_ij and (j, i) in ap_cells and (j, i) != hit_ij:
                continue
            if (j, i) == hit_ij:
                fx0 = len(fx.faces)
                O = [grid[j][i], grid[j][(i + na) % NCOL], grid[j + na][(i + na) % NCOL], grid[j + na][i]]
                cc = sum(O, V()) / 4
                zt = max(p_.z for p_ in O) + THROAT
                T = [p_ + up * ((zt - p_.z) / up.z) for p_ in O]
                for k in range(4):
                    p_, q_ = O[k], O[(k + 1) % 4]
                    inward = cc - (p_ + q_) / 2
                    _vq(vx, [p_, q_, T[(k + 1) % 4], T[k]], "entab", inward.normalized(), step=0.5)
                bil = lambda u, w: (T[0].lerp(T[1], u)).lerp(T[3].lerp(T[2], u), w)
                n_g = 6
                for gi in range(n_g):
                    for gj in range(n_g):
                        u0, u1, w0, w1 = gi / n_g, (gi + 1) / n_g, gj / n_g, (gj + 1) / n_g
                        key = "night_sky" if cfg.get("night") else ("sky_hi" if (gi + gj) > n_g else "sky")
                        fx.poly([bil(u0, w0), bil(u1, w0), bil(u1, w1), bil(u0, w1)], key, [(0, 0)] * 4, sun, P.UNLIT)
                if cfg.get("night"):
                    # C5M H1 night: the moon (a pale emissive disc) and a few stars in the moon coffer's sky
                    ea, eb = (T[1] - T[0]), (T[3] - T[0])
                    ca, cb = ea.normalized(), eb.normalized()
                    tcen = sum(T, V()) / 4 - up * 0.03
                    rm = min(ea.length, eb.length) * cfg.get("moonDisc", 0.22)
                    disc = [tcen + (ca * math.cos(2 * math.pi * k / 24) + cb * math.sin(2 * math.pi * k / 24)) * rm
                            for k in range(24)]
                    fx.poly(disc, "moon", [(0, 0)] * 24, sun, P.EMISSIVE)
                    srng = random.Random(cfg.get("starSeed", 23) + 5)
                    for _ in range(cfg.get("moonCofferStars", 10)):
                        u_, w_ = 0.08 + 0.84 * srng.random(), 0.08 + 0.84 * srng.random()
                        p_s = bil(u_, w_) - up * 0.02
                        if (p_s - tcen).length < rm * 1.8:
                            continue
                        e_ = 0.025 + 0.02 * srng.random()
                        fx.poly([p_s - ca * e_ - cb * e_, p_s + ca * e_ - cb * e_, p_s + ca * e_ + cb * e_, p_s - ca * e_ + cb * e_],
                                "star", [(0, 0)] * 4, sun, P.EMISSIVE)
                if cfg.get("night"):
                    lit += [fi_ for fi_ in range(fx0, len(fx.faces)) if fx.modes[fi_] == P.EMISSIVE]
                mid = (sum(O, V()) + sum(T, V())) / 8
                half = min((O[1] - O[0]).length, (O[3] - O[0]).length) / 2
                report["shaft"] = dict(x=round(mid.x, 3), y=round(mid.z, 3), z=round(mid.y, 3), half=round(half, 3))
                tc = sum(T, V()) / 4
                portals.append(dict(pos=tuple(tc + up * 0.05), size=2 * half, shape="SQUARE", dir=tuple(sun)))
                continue
            s_ = coffer(vault, fx, q, C, depth, rng.random() < star_prob, cfg.get("starSize", 0.07), occ=occ,
                        backs=B.setdefault("coffer_backs", []))
            if s_:
                lit.append(len(fx.faces) - 1)
            stars += s_
        if reveal and j < plain_from - 1:
            rings[-1][1] = len(vault.faces)
            ring_parts[-1] = [("fx", ring_parts[-1][0], len(fx.faces)), ("vx", ring_parts[-1][1], len(vx.faces))]
    crown = C + V((0, 0, RD))
    ring_top = grid[-1]
    for i in range(NCOL):
        vault.poly([ring_top[i], ring_top[(i + 1) % NCOL], crown], "dome", [(0, 0)] * 3, C - crown, P.VERTEX)
    if reveal:
        rings[-1][1] = len(vault.faces)        # the plain band rows + the crown: the last ring (the cap)
        ring_parts[-1] = []
        B["dome_rings"] = [tuple(r_) for r_ in rings]
        B["dome_ring_parts"] = [[p_ for p_ in parts if p_[2] > p_[1]] for parts in ring_parts]
        B["dome_centre"] = V(C)
        # reveal order of the emissive stars (and the night moon): the moon first, then sparse to dense
        # (t = T (rank / n)^0.55, as the A8 coffer stars); a dedicated seed keeps the dome's own random draws unchanged
        T_ = cfg.get("starRevealSeconds", 8.0)
        rr_ = random.Random(cfg.get("starSeed", 23) + 202)
        moon_faces = [fi_ for fi_ in lit if fx.keys[fi_] == "moon"]
        rest = [fi_ for fi_ in lit if fx.keys[fi_] != "moon"]
        rr_.shuffle(rest)
        for fi_ in moon_faces:
            fx.vlx[fi_] = 1.0
        for rank, fi_ in enumerate(rest):
            fx.vlx[fi_] = 1.0 + round(T_ * (rank / max(1, len(rest) - 1)) ** 0.55, 4)

    # pit floor (dark, never lit from below: §18.4 ⑤) outside the banks
    G.grid_rect(lm, V((-hx, -hy, zb)), (1, 0, 0), (0, 1, 0), R.sx, R.sy,
                [(lo.x + hx, hi.x + hx, lo.y + hy, hi.y + hy) for (_, lo, hi) in blocks], "pit_floor", (0, 0, 1), "pit_floor")
    # banks: tops (the walks; the island gets the hall floor's rings) and their sides down to the pit floor
    span = P.HALL_FLOOR_SPAN
    fuv = lambda p_: (p_.x / span + 0.5, p_.y / span + 0.5)
    for (bid, lo, hi) in blocks:
        top = [V((lo.x, lo.y, hi.z)), V((hi.x, lo.y, hi.z)), V((hi.x, hi.y, hi.z)), V((lo.x, hi.y, hi.z))]
        island = lo.x > -hx + 0.01 and hi.x < hx - 0.01 and lo.y > -hy + 0.01 and hi.y < hy - 0.01 and (hi.x - lo.x) > 6
        if island:
            n_c = int(round(hi.x - lo.x))
            for a in range(n_c):
                for b in range(n_c):
                    x0 = lo.x + (hi.x - lo.x) * a / n_c
                    x1 = lo.x + (hi.x - lo.x) * (a + 1) / n_c
                    y0 = lo.y + (hi.y - lo.y) * b / n_c
                    y1 = lo.y + (hi.y - lo.y) * (b + 1) / n_c
                    G.planar(lm, [V((x0, y0, hi.z)), V((x1, y0, hi.z)), V((x1, y1, hi.z)), V((x0, y1, hi.z))], "hall_floor",
                             (0, 0, 1), (1, 0, 0), (0, 1, 0), ("top", bid), uv_fn=fuv)
        else:
            G.grid_rect(lm, top[0], (1, 0, 0), (0, 1, 0), hi.x - lo.x, hi.y - lo.y, [], "slab_floor", (0, 0, 1), ("top", bid))
        rest = [(o_[0], o_[1], o_[2]) for o_ in blocks if o_[0] != bid]
        for axis in (0, 1):
            for side in (-1, 1):
                plane = (lo if side < 0 else hi)[axis]
                lim = hx if axis == 0 else hy
                if abs(abs(plane) - lim) < 0.01:
                    continue                  # against a wall
                ua, ub, holes = _face_minus(lo, hi, axis, side, rest)
                n = V((side, 0, 0)) if axis == 0 else V((0, side, 0))
                if axis == 0:
                    o_ = V((plane, ua, zb))
                    Uax = V((0, 1, 0))
                else:
                    o_ = V((ua, plane, zb))
                    Uax = V((1, 0, 0))
                G.grid_rect(lm, o_, Uax, Z, ub - ua, hi.z - zb, [(a, b, 0.0, hi.z - zb) for (a, b) in holes], "pit", n,
                            ("side", bid, axis, side))
    # other blocks (the mirror's post): dressed stone; the obelisk is the caster prop (it must cast the real-time shadow)
    keep = set(cfg.get("keepFixtures", []))
    stone = []
    for (bid, lo, hi) in others:
        if bid in keep:
            continue
        # 3 cm proud of the gameplay block: its hidden renderer still casts the real-time shadow, and a face on the
        # caster's own surface caught it as acne
        x0, y0, z0 = lo - V((0.03, 0.03, 0.0))
        x1, y1, z1 = hi + V((0.03, 0.03, 0.03))
        _vq(vx, [V((x0, y0, z1)), V((x1, y0, z1)), V((x1, y1, z1)), V((x0, y1, z1))], "tread", (0, 0, 1))
        for (a, b_, n) in (((x0, y0), (x1, y0), (0, -1, 0)), ((x1, y0), (x1, y1), (1, 0, 0)), ((x1, y1), (x0, y1), (0, 1, 0)),
                           ((x0, y1), (x0, y0), (-1, 0, 0))):
            _vq(vx, [V((a[0], a[1], z0)), V((b_[0], b_[1], z0)), V((b_[0], b_[1], z1)), V((a[0], a[1], z1))], "pilaster", n)
        stone.append(bid)

    # bake-only stand-ins for the run-time props (they shade the bake as they will stand)
    for mm in mirrors:
        m_ = rel(_u2b(mm["position"]))
        G.box(occ, V((m_.x, m_.y, m_.z)), V((2.4, 0.5, 2.4)), "band", mode=P.VERTEX)
        for k in mm.get("cranks", []):
            kp = rel(_u2b(k["position"]))
            G.box(occ, V((kp.x, kp.y, kp.z + 0.68)), V((0.8, 0.8, 1.36)), "band", mode=P.VERTEX)
    for cst in level.get("casters", []):
        if cst.get("roomId") == R.id:
            G.box(occ, rel(_u2b(cst["center"])), _u2b(cst["size"]), "band", mode=P.VERTEX)
    # bake-only skin above the soffit and behind the dome (the coffers meet in T-junctions; the aperture stays open)
    G.grid_rect(occ, V((-hx - 0.5, -hy - 0.5, zs + 0.05)), (1, 0, 0), (0, 1, 0), R.sx + 1, R.sy + 1,
                [(hx + 0.5 - RD * 0.999, hx + 0.5 + RD * 0.999, hy + 0.5 - RD * 0.999, hy + 0.5 + RD * 0.999)], "band", (0, 0, -1),
                "occ", mode=P.VERTEX)

    lights = [dict(kind="area", pos=(0, 0, zs + RD * 0.45), dir=(0, 0, -1), size=RD * 1.2,
                   power=cfg.get("fillPower", 2500.0), colour=_col(cfg, "fillColour", (0.95, 0.93, 0.90))),
              dict(kind="area", pos=(0, 0, zp + 0.4), dir=(0, 0, 1), size=cfg.get("bounceSize", 14.0),
                   power=cfg.get("bouncePower", 1500.0), colour=_col(cfg, "bounceColour", (1.0, 0.90, 0.78))),
              dict(kind="area", pos=(0, 0, zp + 1.5), dir=(0, 0, 1), size=cfg.get("vaultSize", 16.0),
                   power=cfg.get("vaultPower", 5000.0), colour=_col(cfg, "vaultColour", (0.97, 0.90, 0.80)), receivers="vault")]
    report.update(stars=stars, cofferRows=plain_from - 1, stoneFixtures=len(stone),
                  pit=dict(compiled=True, bottom=round(zb, 3), surface=round(zp, 3)),
                  dome=dict(centre=round(zs, 3), radius=round(RD, 3)))
    if reveal:
        # floorRadius: the moment starts DomeTriggerInset (2.5 m) inside it, room-local from the hall's centre (H1: 7.5 m,
        # half-way along the south bridge; the island's corners are 7.1 m out)
        report["dome"].update(oculus=90.0, floorRadius=cfg.get("revealRadius", 10.0),
                              rings=[dict(name=f"DomeRing_{k:02d}", phiLo=round(math.degrees(a_), 4),
                                          phiHi=round(math.degrees(b_), 4))
                                     for k, (_, _, a_, b_) in enumerate(B["dome_rings"])],
                              litStars=len(lit))
    rig = dict(lights=lights, sky=True, sun=True, report=report, realtime_sun=True, portals=portals)
    if cfg.get("night"):
        # C5M night (the hall entered from the crypt): the level's sun direction carries a cool moon, a deep blue sky,
        # and a small warm lamp over each door's landing so the way on reads in the dark
        report["night"] = True
        rig["sunColour"] = _col(cfg, "sunColour", (0.62, 0.72, 1.0))
        rig["skyColour"] = _col(cfg, "skyColour", (0.10, 0.14, 0.26))
        for (sock, c, n) in R.openings():
            c, n = V(c), V(n)
            lights.append(dict(kind="area", pos=tuple(c + n * 1.2 + Z * 1.6), dir=(0, 0, -1), size=1.2,
                               power=cfg.get("doorLampPower", 30.0), colour=_col(cfg, "lampColour", (1.0, 0.78, 0.52))))
        if reveal:
            # A8: the real night sky over the open hall (the A6 catalogue as directions, drawn at infinity)
            sky = []
            night_sky(cfg, vault, C, RD, math.radians(89.5), 0.0, zs + RD, None, catalogue=sky)
            rig["sky_stars"] = sky
            report["skyStars"] = len(sky)
    rig["hidden_fixtures"] = [b_[0] for b_ in blocks] + stone
    return rig

# ------------------------------------------------------------------------------------------------ C5M crypt over a chasm

def _merge_runs(blocks, E=0.01):
    """Blocks [(ids, lo, hi, flags)] whose y and z extents match and that touch along x are merged into one run (D2's
    pier screens: 15 piers, two runs either side of the slit). Returns [(ids, lo, hi, flags, joints_x)]."""
    rows = sorted(blocks, key=lambda b: (round(b[1].y, 2), round(b[2].y, 2), round(b[1].z, 2), round(b[2].z, 2), b[1].x))
    out = []
    for (ids, lo, hi, fl) in rows:
        if out:
            pids, plo, phi, pfl, pj = out[-1]
            if (abs(plo.y - lo.y) < E and abs(phi.y - hi.y) < E and abs(plo.z - lo.z) < E and abs(phi.z - hi.z) < E
                    and abs(phi.x - lo.x) < E and pfl == fl):
                out[-1] = (pids + ids, plo, V((hi.x, phi.y, phi.z)), pfl, pj + [lo.x])
                continue
        out.append((list(ids), V(lo), V(hi), fl, []))
    return out


def crypt_hall(B, R, cfg):
    """C5M (Level_C5_Monument D2, "light is the way"): a low dark stone crypt over a chasm. Gameplay data from the level
    JSON: the room's shadow surface (its area = the chasm, its height = the banks' tops), Block fixtures (banks from
    the floor to the surface; the pier screen, the stair, the mirror's post), the mirror (a square oculus in the flat
    coffered ceiling where the sun passes on its way to it, a short throat: H1's moat floor is 2 m above), casters and
    cranks (bake-only stand-ins) and the ceiling hatch the tomb stone drops through (a stone-lined hole; the greybox
    frame is hidden). The chasm's art floor is pitDepth under the banks (nothing lies under D2; the pit trigger returns
    the player long before); the walls, the banks' chasm faces and the piers go down to it. Piers that are casters are
    drawn 3 cm proud of the gameplay block (their hidden renderers still cast the real-time shadow). The chasm is never
    lit from below (§18.4 ⑤); the only daylight is the oculus. Collision is never here."""
    level = R.level
    hx, hy, H = R.sx / 2, R.sy / 2, R.H
    ox, oy, oz = R.pos
    rel = lambda w: w - V((ox, oy, oz))
    lm, vx, fx, occ = B["lm"], B["vx"], B["fx"], B["occ"]
    Z = V((0, 0, 1))
    E = 0.01
    surfs = [s_ for s_ in level.get("shadowSurfaces", []) if s_.get("roomId") == R.id]
    if len(surfs) != 1:
        raise ValueError(f"{R.id}: a crypt hall needs exactly one shadow surface")
    sf = surfs[0]
    zp = sf["y"] - oz
    ar = sf["area"]
    ch = (ar["xMin"] - ox, ar["xMax"] - ox, ar["zMin"] - oy, ar["zMax"] - oy)       # the chasm (x0, x1, y0, y1)
    zb = zp - cfg.get("pitDepth", 12.0)
    in_ch = lambda x, y: ch[0] - E < x < ch[1] + E and ch[2] < y < ch[3]
    casters = [(rel(_u2b(c_["center"])), _u2b(c_["size"])) for c_ in level.get("casters", []) if c_.get("roomId") == R.id]

    def is_caster(lo, hi):
        for (c_, sz) in casters:
            a, b = c_ - sz / 2, c_ + sz / 2
            if all(min(hi[i], b[i]) - max(lo[i], a[i]) > E for i in range(3)):
                return True
        return False

    raw = []
    keep = set(cfg.get("keepFixtures", []))      # left to the greybox / the style (e.g. the mirror's post, 2026-11-27)
    for f in R.fixtures:
        if f.get("type") != "Block" or f["id"] in keep:
            continue
        c_, sz = _u2b(f["center"]), _u2b(f["size"])
        lo, hi = c_ - sz / 2, c_ + sz / 2
        bank = abs(hi.z - zp) < 0.05 and lo.z < 0.05
        pit = lo.z < 0.05 and in_ch((lo.x + hi.x) / 2, (lo.y + hi.y) / 2)     # stands in the chasm: drawn down to zb
        raw.append(([f["id"]], lo, hi, ("bank" if bank else ("caster" if is_caster(lo, hi) else "stone"), pit)))
    if not any(b[3][0] == "bank" for b in raw):
        raise ValueError(f"{R.id}: no bank (Block from the floor to the shadow surface height {zp})")
    blocks = _merge_runs([b for b in raw if b[3][0] == "caster"]) + [(b[0], b[1], b[2], b[3], []) for b in raw if b[3][0] != "caster"]

    # every vertical face of every block, with the z range it is drawn over: a face that looks into the chasm (or
    # belongs to a block standing in it) goes down to the art pit floor
    faces = []        # (block index, axis, side, plane, ua, ub, z0, z1)
    for bi, (ids, lo, hi, (kind, pit), _) in enumerate(blocks):
        for axis in (0, 1):
            for side in (-1, 1):
                plane = (lo if side < 0 else hi)[axis]
                lim = hx if axis == 0 else hy
                if abs(abs(plane) - lim) < E:
                    continue                                    # against a wall
                ua, ub = (lo.y, hi.y) if axis == 0 else (lo.x, hi.x)
                mid = (ua + ub) / 2
                ox_, oy_ = (plane + side * 0.05, mid) if axis == 0 else (mid, plane + side * 0.05)
                down = pit or in_ch(ox_, oy_)
                faces.append((bi, axis, side, plane, ua, ub, zb if down else lo.z, hi.z))

    def face_holes(fi):
        bi, axis, side, plane, ua, ub, z0, z1 = faces[fi]
        holes = []
        for (bj, ax2, sd2, pl2, ua2, ub2, z02, z12) in faces:
            if bj == bi or ax2 != axis or sd2 != -side or abs(pl2 - plane) > E:
                continue
            a, b = max(ua, ua2), min(ub, ub2)
            c0, c1 = max(z0, z02), min(z1, z12)
            if b - a > E and c1 - c0 > E:
                holes.append((a - ua, b - ua, c0 - z0, c1 - z0))
        return holes

    # room floor (outside the chasm and the blocks) and the chasm's art floor far below
    foot = lambda b: (b[1].x + hx, b[2].x + hx, b[1].y + hy, b[2].y + hy)
    G.grid_rect(lm, V((-hx, -hy, 0)), (1, 0, 0), (0, 1, 0), R.sx, R.sy,
                [foot(b) for b in blocks if b[1].z < E] + [(ch[0] + hx, ch[1] + hx, ch[2] + hy, ch[3] + hy)],
                cfg.get("floor", "slab_floor"), (0, 0, 1), "floor")
    G.grid_rect(lm, V((ch[0], ch[2], zb)), (1, 0, 0), (0, 1, 0), ch[1] - ch[0], ch[3] - ch[2],
                [(b[1].x - ch[0], b[2].x - ch[0], b[1].y - ch[2], b[2].y - ch[2]) for b in blocks if b[3][1]],
                "pit_floor", (0, 0, 1), "pit_floor")

    # walls: 0 .. the cornice, and down to the art pit floor where they stand over the chasm; giant pilasters from
    # whatever is under them (the pit floor over the chasm, the floor, a bank) to the cornice, clear of blocks and doors
    CH, CD = cfg.get("corniceHeight", 0.62), cfg.get("corniceDepth", 0.42)
    cz = H - CH
    for wall in ("North", "South", "East", "West"):
        o, U, N, L = R.wall_frame(wall)
        o, U, N = V(o), V(U), V(N)
        holes = R.door_holes(wall)
        if any(h[3] + h[4].get("frameThickness", 0.15) + ARCH_W > cz - 0.02 for h in holes):
            raise ValueError(f"{R.id}: a {wall} door surround reaches the cornice")
        # the wall's u range over the chasm
        if wall in ("East", "West"):
            cu0, cu1 = ch[2] + hy, ch[3] + hy
            touches = (lambda b: b[2].x > hx - E) if wall == "East" else (lambda b: b[1].x < -hx + E)
            span = lambda b: (b[1].y + hy, b[2].y + hy)
            reach = abs(ch[1] if wall == "East" else ch[0]) > hx - E
        else:
            cu0, cu1 = ch[0] + hx, ch[1] + hx
            touches = (lambda b: b[2].y > hy - E) if wall == "North" else (lambda b: b[1].y < -hy + E)
            span = lambda b: (b[1].x + hx, b[2].x + hx)
            reach = abs(ch[3] if wall == "North" else ch[2]) > hy - E
        cut = [h[:4] for h in holes] + bed_rects(holes, cz - 0.01)
        on_wall = [b for b in blocks if touches(b)]
        for b in on_wall:
            u0, u1 = span(b)
            cut.append((u0, u1, b[1].z, min(b[2].z, cz)))
        G.grid_rect(lm, o, U, Z, L, cz, cut, "wall", -N, ("wall", wall))
        if reach:
            strip = [(u0 - cu0, u1 - cu0, 0.0, -zb) for b in on_wall if b[3][1] for (u0, u1) in [span(b)]]
            G.grid_rect(lm, o + U * cu0 + Z * zb, U, Z, cu1 - cu0, -zb, strip, "pit_low", -N, ("pitwall", wall))
        door_reveals_and_closets(B, R, wall, o, U, N, holes)
        door_niche(B, R, wall, o, U, N, holes, cz - 0.01)
        # what stands under each metre of the wall: the highest block against it, else the pit floor / the floor
        def base(u):
            top = None
            for b in on_wall:
                a0, a1 = span(b)
                if a0 - E < u < a1 + E:
                    top = max(top or -1e9, b[2].z)
            if top is not None:
                return round(top, 3)
            return round(zb, 3) if reach and cu0 < u < cu1 else 0.0
        step_u = 0.05
        runs, u = [], 0.0
        while u < L - 1e-6:
            bz = base(u + step_u / 2)
            if runs and runs[-1][2] == bz:
                runs[-1][1] = u + step_u
            else:
                runs.append([u, u + step_u, bz])
            u += step_u
        pt = lambda uu, v, d, o=o, U=U, N=N: o + U * uu + Z * v - N * d
        clear = [(h[0] - 0.9, h[1] + 0.9) for h in holes]
        for (a, b_, bz) in runs:
            if cz - bz < 2.0:
                continue
            walk = bz > zb + E          # over a floor or a bank: shallow; over the chasm: the giant order
            pw = cfg.get("giantWidth", 1.2) if not walk else 0.9
            pp = cfg.get("giantProud", 0.45) if not walk else 0.2
            a2, b2 = a + 1.0 + pw / 2, b_ - 1.0 - pw / 2
            if b2 < a2 - 1e-6:
                continue
            n_p = max(1, int((b2 - a2) / cfg.get("giantSpacing", 3.6)) + 1)
            for k in range(n_p):
                uu = a2 + (b2 - a2) * (k / (n_p - 1) if n_p > 1 else 0.5)
                if any(c0 < uu < c1 for (c0, c1) in clear):
                    continue
                pilaster(vx, pt, U, Z, N, uu, bz, cz, w=pw, proud=pp, base_h=0.55, cap_h=0.4,
                         base_key="pilaster", cap_key="pilaster")
    ring_sweep(vx, hx, hy, cz, cornice_profile(CH, CD), "cornice", step=0.4)

    # blocks: tops and the visible parts of their sides; piers proud and jointed; below the floor = dark pit stone
    GROOVE, GD = cfg.get("pierJoint", 0.24), cfg.get("pierJoint", 0.24) / 2
    stone_ids = []
    for fi, (bi, axis, side, plane, ua, ub, z0, z1) in enumerate(faces):
        ids, lo, hi, (kind, pit), joints = blocks[bi]
        inf = 0.03 if kind == "caster" else 0.0
        n = V((side, 0, 0)) if axis == 0 else V((0, side, 0))
        Uax = V((0, 1, 0)) if axis == 0 else V((1, 0, 0))
        pl = plane + side * inf
        ua_i, ub_i = ua - inf, ub + inf
        o_ = V((pl, ua_i, z0)) if axis == 0 else V((ua_i, pl, z0))
        holes = [(a + inf, b + inf, c0, c1) for (a, b, c0, c1) in face_holes(fi)]
        top = z1 + inf - z0
        grooves = [(j - ua + inf - GROOVE / 2, j - ua + inf + GROOVE / 2) for j in joints] if axis == 1 else []
        holes += [(g0, g1, 0.0, top) for (g0, g1) in grooves]
        # a face that drops into the chasm reads as the pit's coursed wall; piers their own stone; stair and the
        # banks' faces onto the floor as risers
        key_hi = "plinth" if kind == "caster" else ("pit" if z0 < -E else "riser")
        # above the floor: the block's own stone; below it (in the chasm) the dark pit courses
        lo_part = max(0.0, min(top, 0.0 - z0))
        if lo_part > E:
            G.grid_rect(lm, o_, Uax, Z, ub_i - ua_i, lo_part, [h for h in holes if h[2] < lo_part - E], "pit_low", n,
                        ("side", fi, "low"))
        if top - lo_part > E:
            G.grid_rect(lm, o_ + Z * lo_part, Uax, Z, ub_i - ua_i, top - lo_part,
                        [(a, b, max(0.0, c0 - lo_part), c1 - lo_part) for (a, b, c0, c1) in holes if c1 > lo_part + E],
                        key_hi, n, ("side", fi))
        for (g0, g1) in grooves:        # a V joint between two piers: two 45-degree chamfers (each pier reads whole)
            # only where the face shows (not where a bank covers it: the recess would open a slot into the bank)
            gz = max([0.0] + [c1 for (a, b, c0, c1) in holes if a < g1 - E and b > g0 + E and (b - a) > GROOVE + E])
            if top - gz < E:
                continue
            p0, p1 = o_ + Uax * g0 + Z * gz, o_ + Uax * g1 + Z * gz
            pm = o_ + Uax * ((g0 + g1) / 2) - n * GD + Z * gz
            h_ = top - gz
            _vq(vx, [p0, pm, pm + Z * h_, p0 + Z * h_], key_hi, (n + Uax).normalized())
            _vq(vx, [pm, p1, p1 + Z * h_, pm + Z * h_], key_hi, (n - Uax).normalized())
    for (ids, lo, hi, (kind, pit), joints) in blocks:
        inf = 0.03 if kind == "caster" else 0.0
        x0, y0 = lo.x - inf, lo.y - inf
        x1, y1 = hi.x + inf, hi.y + inf
        zt = hi.z + inf
        key = "slab_floor" if kind == "bank" else "tread"
        G.grid_rect(lm, V((x0, y0, zt)), (1, 0, 0), (0, 1, 0), x1 - x0, y1 - y0, [], key, (0, 0, 1), ("top", ids[0]))
        stone_ids += ids

    # the ceiling hatch the tomb stone drops through: a stone lining through the slab and a frame flush with the
    # ceiling where the greybox frame was (hidden); a dark closet above it for the bake
    hatches = R.hatches()
    hidden_parts = []
    hatch_holes = []
    for (x0, x1, y0, y1, d) in hatches:
        f_ = d.get("frameThickness", 0.15)
        hatch_holes.append((x0 - f_, x1 + f_, y0 - f_, y1 + f_))
        lin = cfg.get("hatchThroat", 0.6)
        for (a, b_, n) in (((x0, y0), (x1, y0), (0, 1, 0)), ((x1, y0), (x1, y1), (-1, 0, 0)), ((x1, y1), (x0, y1), (0, -1, 0)),
                           ((x0, y1), (x0, y0), (1, 0, 0))):
            _vq(vx, [V((a[0], a[1], H)), V((b_[0], b_[1], H)), V((b_[0], b_[1], H + lin)), V((a[0], a[1], H + lin))], "surround", n)
        ring = [((x0 - f_, y0 - f_), (x1 + f_, y0)), ((x0 - f_, y1), (x1 + f_, y1 + f_)), ((x0 - f_, y0), (x0, y1)), ((x1, y0), (x1 + f_, y1))]
        for ((a0, b0), (a1, b1)) in ring:
            _vq(vx, [V((a0, b0, H)), V((a0, b1, H)), V((a1, b1, H)), V((a1, b0, H))], "darkstone", (0, 0, -1))
        G.box(occ, V(((x0 + x1) / 2, (y0 + y1) / 2, H + lin + 0.6)), V((x1 - x0 + 0.6, y1 - y0 + 0.6, 1.2)), "band", mode=P.VERTEX)
        hidden_parts += [f"DoorFrame_{d['socketId']}_{e}" for e in ("South", "North", "West", "East")]

    # flat coffered ceiling with a square oculus over the mirror (pit_hall's), clear of the cornice and the hatch
    sun = (level.get("sun", {}) or {}).get("direction") or {"x": -0.05, "y": -1.0, "z": 0.18}
    sun = _u2b(sun).normalized()
    mirrors = [m_ for m_ in level.get("mirrors", []) if m_.get("roomId") == R.id]
    OS = cfg.get("oculusSize", 2.6)
    THROAT = cfg.get("oculusThroat", 1.2)
    oc = None
    m_off = CD + 0.12
    if mirrors:
        m_ = rel(_u2b(mirrors[0]["position"]))
        rise = (H - m_.z) / max(0.05, -sun.z)
        e = m_ - sun * rise
        oc = V((min(max(e.x, -hx + OS / 2 + m_off), hx - OS / 2 - m_off), min(max(e.y, -hy + OS / 2 + m_off), hy - OS / 2 - m_off), H))
        for (a0, a1, b0, b1) in hatch_holes:
            if oc.x - OS / 2 < a1 and oc.x + OS / 2 > a0 and oc.y - OS / 2 < b1 and oc.y + OS / 2 > b0:
                raise ValueError(f"{R.id}: the oculus over the mirror overlaps the ceiling hatch")
    report, portals = flat_oculus_ceiling(B, R, cfg, oc, OS, THROAT, sun, -hx + CD, hx - CD, -hy + CD, hy - CD, H,
                                          extra_holes=hatch_holes)
    if oc is not None:
        report["oculusMiss"] = round(math.hypot(oc.x - e.x, oc.y - e.y), 3)     # sun pool off the mirror's centre

    # bake-only stand-ins for the run-time props: the mirror, its cranks (the casters are the piers themselves)
    for mm in mirrors:
        m_ = rel(_u2b(mm["position"]))
        G.box(occ, V((m_.x, m_.y, m_.z)), V((2.4, 0.5, 2.4)), "band", mode=P.VERTEX)
        for k in mm.get("cranks", []):
            kp = rel(_u2b(k["position"]))
            G.box(occ, V((kp.x, kp.y, kp.z + 0.68)), V((0.8, 0.8, 1.36)), "band", mode=P.VERTEX)

    lights = [dict(kind="area", pos=(0, 0, H - 0.4), dir=(0, 0, -1), size=min(R.sx, R.sy) * 0.5,
                   power=cfg.get("fillPower", 260.0), colour=_col(cfg, "fillColour", (0.86, 0.88, 0.95))),
              dict(kind="area", pos=(0, 0, zp + 0.3), dir=(0, 0, 1), size=cfg.get("bounceSize", 12.0),
                   power=cfg.get("bouncePower", 90.0), colour=_col(cfg, "bounceColour", (1.0, 0.90, 0.78)))]
    # a small warm lamp in front of each wall door, so the way in and on reads in the dark
    for (sock, c_, n) in R.openings():
        c_, n = V(c_), V(n)
        if abs(n.z) > 0.5:
            continue
        lights.append(dict(kind="area", pos=tuple(c_ + n * 1.0 + Z * 1.5), dir=(0, 0, -1), size=0.9,
                           power=cfg.get("doorLamps", {}).get(sock, cfg.get("doorLampPower", 25.0)),
                           colour=_col(cfg, "lampColour", (1.0, 0.74, 0.46))))
    report.update(pit=dict(compiled=True, bottom=round(zb, 3), surface=round(zp, 3)), stoneFixtures=len(stone_ids),
                  pierRuns=sum(1 for b in blocks if b[3][0] == "caster"), hatches=[h[4]["socketId"] for h in hatches])
    rig = dict(lights=lights, sky=True, sun=True, report=report, realtime_sun=True, portals=portals,
               hidden_fixtures=stone_ids, hidden_parts=hidden_parts)
    if B.get("skylight_stars"):
        rig["stars"] = B["skylight_stars"]
    for k in ("sunColour", "skyColour"):
        if cfg.get(k):
            rig[k] = tuple(cfg[k])
    return rig


# ------------------------------------------------------------------------------------------------ C5M library hall

def _vq_uv(buf, pts, key, normal, uvs, step):
    """_vq with given corner texture coordinates (bilinear inside), for keys laid by hand (book rows)."""
    p0, p1, p2, p3 = [V(p) for p in pts]
    lu, lv = max((p1 - p0).length, (p2 - p3).length), max((p3 - p0).length, (p2 - p1).length)
    if lu < 1e-6 or lv < 1e-6:
        return
    nu, nv = max(1, math.ceil(lu / step - 1e-6)), max(1, math.ceil(lv / step - 1e-6))
    t0, t1, t2, t3 = [V((u, v, 0)) for (u, v) in uvs]
    at = lambda a, b, c, d, i, j: (a.lerp(b, i / nu)).lerp(d.lerp(c, i / nu), j / nv)
    for i in range(nu):
        for j in range(nv):
            q = [at(p0, p1, p2, p3, i + di, j + dj) for (di, dj) in ((0, 0), (1, 0), (1, 1), (0, 1))]
            uv = [tuple(at(t0, t1, t2, t3, i + di, j + dj)[:2]) for (di, dj) in ((0, 0), (1, 0), (1, 1), (0, 1))]
            buf.poly(q, key, uv, normal, P.VERTEX)


def _uncovered(u0, u1, v0, v1, covers, E=0.01):
    """Rectangles of [u0, u1] x [v0, v1] not covered by the rectangles `covers` (a, b, c, d): cut on all their edges,
    merged into runs along u per band, then bands with the same runs merged up."""
    us = sorted({u0, u1} | {x for (a, b, c, d) in covers for x in (a, b) if u0 + E < x < u1 - E})
    vs = sorted({v0, v1} | {x for (a, b, c, d) in covers for x in (c, d) if v0 + E < x < v1 - E})
    bands = []
    for j in range(len(vs) - 1):
        cv = (vs[j] + vs[j + 1]) / 2
        runs, cur = [], None
        for i in range(len(us) - 1):
            cu = (us[i] + us[i + 1]) / 2
            free = not any(a < cu < b and c < cv < d for (a, b, c, d) in covers)
            if free and cur is None:
                cur = us[i]
            if not free and cur is not None:
                runs.append((cur, us[i]))
                cur = None
        if cur is not None:
            runs.append((cur, us[-1]))
        bands.append((vs[j], vs[j + 1], runs))
    out, open_ = [], {}
    for (va, vb, runs) in bands:
        nxt = {}
        for r in runs:
            nxt[r] = open_.pop(r, va)
        for r, vs0 in open_.items():
            out.append((r[0], r[1], vs0, va))
        open_ = nxt
        last = vb
    for r, vs0 in open_.items():
        out.append((r[0], r[1], vs0, last))
    return [o for o in out if o[1] - o[0] > E and o[3] - o[2] > E]


def bookcase(vx, pt, n, U, Z, u0, u1, v0, v1, cfg, rng_seed, piers=(), top_band=None, bottom_band=None, opts=None):
    """C5M (W2): a bookcase in the face rectangle [u0, u1] x [v0, v1] of a frame pt(u, v, d) (d along n, the face's
    outward normal; d = 0 is the gameplay plane). The frame (socle, coping, uprights, shelf boards) is flush with the
    plane; the books stand in bays recessed shelfDepth behind it (never in front of a collider). Uprights fall on the
    absolute grid u = k x shelfBay (cases on different faces and storeys line up); `piers` (absolute u) are wider
    stone strips (under the vault's ribs). Returns the number of book cells.

    W2 round 3 (§21.10), `opts` (None = the round-1 case, face for face): a dict with
      frozen(p) -> bool   cells (and top bands) whose centre p (on the plane) is frozen keep the round-1 geometry
                          exactly (the anamorph paint lands there: its targets must not move);
      near(p) -> bool     cells built as real books (book_blocks) with a near-black back;
      balustrade          the top row and the coping become a balustrade (the terrace's edge) where not frozen;
      ladders             u positions: that bay is recessed ladderDepth from the socle to the coping and a library
                          ladder stands in it, flush with the plane;
      keys                (front, reveal, socle[, pier, coping]) palette keys of the frame (round 4: the 0.9 m piers
                          under the ribs, the coping and the socle in light stone, the uprights and boards dark).

    Book rows (round 4, §21.11): each cell picks one of the atlas' four bands (bpal.BOOK_BAND_FORMAT) by a hash, by its
    row: the two lowest rows of a case folios, the rows above quartos / octavos (near rows: folios / quartos), at a
    hashed u offset, mirrored for half the cells; near rows build the same band's books (book_blocks) before the same
    texture on the cell's back."""
    o = opts or {}
    keys = tuple(o.get("keys", ("case", "case_in", "plinth")))
    kf, ki, ks = keys[:3]
    kp = keys[3] if len(keys) > 3 else kf
    kc = keys[4] if len(keys) > 4 else kf
    frozen, near = o.get("frozen", lambda p: False), o.get("near", lambda p: False)
    bay, pitch = cfg.get("shelfBay", 1.6), cfg.get("shelfPitch", 0.5)
    rd, uw, bt = cfg.get("_depth", cfg.get("shelfDepth", 0.14)), cfg.get("uprightWidth", 0.12), cfg.get("boardThickness", 0.05)
    pw = cfg.get("shelfPierWidth", 0.7)
    sb = cfg.get("shelfSocle", 0.32) if bottom_band is None else bottom_band
    sc = cfg.get("shelfCoping", 0.28) if top_band is None else top_band
    step = cfg.get("shelfStep", 1.6)
    ld = cfg.get("ladderDepth", 0.11)
    rail = cfg.get("balustradeRail", 0.12)
    rs = 4.0          # reveals: one cell (thin; corner light at their ends is enough)
    fronts, books = [], []
    report = o.get("report", {})

    def front(a, b, c, d, key=None, off=0.0):
        f0 = len(vx.faces)
        _vq(vx, [pt(a, c, off), pt(b, c, off), pt(b, d, off), pt(a, d, off)], key or kf, n, step)
        fronts.append((f0, len(vx.faces)))
    a_, b_ = v0 + sb, v1 - sc
    if u1 - u0 < 2 * uw + 0.3 or b_ - a_ < pitch * 0.6:
        front(u0, u1, v0, v1)
        return 0
    # uprights: the two ends, the grid lines between (not too close to an end), piers
    posts = [(u0, u0 + uw), (u1 - uw, u1)]
    for (pu) in piers:
        if u0 + pw / 2 + 0.3 < pu < u1 - pw / 2 - 0.3:
            posts.append((pu - pw / 2, pu + pw / 2))
    k0, k1 = math.ceil((u0 + 0.5) / bay), math.floor((u1 - 0.5) / bay)
    for k in range(k0, k1 + 1):
        g = k * bay
        if all(g + uw / 2 < a - 0.4 or g - uw / 2 > b + 0.4 for (a, b) in posts):
            posts.append((g - uw / 2, g + uw / 2))
    posts.sort()
    nr = max(1, round((b_ - a_) / pitch))
    rows = [a_ + (b_ - a_) * j / nr for j in range(nr + 1)]
    bays = [(pa, pb) for (pa, pb) in zip(posts[:-1], posts[1:]) if pb[0] - pa[1] >= 0.05]
    # round 3: per bay, a ladder (not frozen anywhere up its height) and the balustrade (its top row not frozen)
    lad = [any(pa[1] + 0.3 < lu < pb[0] - 0.3 for lu in o.get("ladders", ())) and
           not any(frozen(pt((pa[1] + pb[0]) / 2, v, 0)) for v in rows) for (pa, pb) in bays]
    bal = [bool(o.get("balustrade")) and nr >= 2 and sc > 0 and not lad[i] and
           not frozen(pt((pa[1] + pb[0]) / 2, (rows[-2] + v1) / 2, 0)) for i, (pa, pb) in enumerate(bays)]
    lad_iv = [(pa[1], pb[0]) for i, (pa, pb) in enumerate(bays) if lad[i]]
    bal_iv = _merge_iv([(pa[0], pb[1]) for i, (pa, pb) in enumerate(bays) if bal[i]])

    def plain(a, b, ivs):
        """[a, b] minus the intervals ivs."""
        out, x = [], a
        for (p, q) in sorted(ivs):
            if q <= x or p >= b:
                continue
            if p > x:
                out.append((x, p))
            x = max(x, q)
        if x < b:
            out.append((x, b))
        return out
    def band(c, d, ivs, key=None):
        """A full-width front [u0, u1] x [c, d] with the intervals ivs left out: the round-1 cells (the anamorph paint
        is clipped at their triangles) except those whose centre is in ivs, and the rest of those filled in."""
        if not ivs:
            front(u0, u1, c, d, key)
            return [(u0, u1)]
        inside = lambda u: any(p - 1e-6 <= u <= q + 1e-6 for (p, q) in ivs)
        f0 = len(vx.faces)
        _vq(_Clip(vx, U, lambda u: not inside(u)), [pt(u0, c, 0), pt(u1, c, 0), pt(u1, d, 0), pt(u0, d, 0)], key or kf, n, step)
        fronts.append((f0, len(vx.faces)))
        ncell = max(1, math.ceil((u1 - u0) / step - 1e-6))
        kept = []
        for i in range(ncell):
            ca, cb = u0 + (u1 - u0) * i / ncell, u0 + (u1 - u0) * (i + 1) / ncell
            if inside((ca + cb) / 2):
                for (a, b) in plain(ca, cb, ivs):
                    front(a, b, c, d, key)
            else:
                kept.append((ca, cb))
        return _merge_iv(kept)
    if sb > 0:
        band(v0, a_, lad_iv, ks)
    kept = []
    if sc > 0:
        kept = band(b_, v1, bal_iv, kc)
        if not bal_iv:
            kept = []                                       # (no balustrade: nothing to trim)
        for (a, b) in bal_iv:
            for (p, q) in plain(a, b, kept):
                front(p, q, v1 - rail, v1, kc)              # the balustrade's hand rail (not over a kept coping cell)
    for (a, b) in posts:
        kpost = kp if b - a > uw + 0.05 else kf             # round 4: a pier (wider than an upright) in light stone
        front(a, b, a_, b_, kpost)
        if any(a < q + 1e-6 and b > p - 1e-6 for (p, q) in bal_iv):
            for (p, q) in plain(a, b, kept):
                front(p, q, b_, v1 - rail, kpost)           # the upright goes on up as the balustrade's pedestal
    cells = 0
    h = rng_seed
    for i, (pa, pb) in enumerate(bays):
        ua, ub = pa[1], pb[0]
        off = -ld if lad[i] else 0.0
        if lad[i]:
            # the ladder's bay: the socle, the boards and the books all set back ld; the posts' sides and the coping's
            # soffit close the step, the floor runs in under the ladder; the ladder stands in front, flush with the plane
            vlo = v0 if sb > 0 else a_
            if sb > 0:
                front(ua, ub, v0, a_, ks, off)
            _vq(vx, [pt(ua, vlo, 0), pt(ua, b_, 0), pt(ua, b_, off), pt(ua, vlo, off)], ki, U, rs)
            _vq(vx, [pt(ub, vlo, 0), pt(ub, b_, 0), pt(ub, b_, off), pt(ub, vlo, off)], ki, -U, rs)
            _vq(vx, [pt(ua, b_, 0), pt(ub, b_, 0), pt(ub, b_, off), pt(ua, b_, off)], ki, -Z, rs)
            if o.get("ladderFloor") is not None and abs(vlo - o["ladderFloor"]) < 0.01:
                _vq(vx, [pt(ua, vlo, 0), pt(ub, vlo, 0), pt(ub, vlo, off), pt(ua, vlo, off)], o.get("floorKey", "slab_floor"), Z, rs)
            library_ladder(vx, pt, U, Z, (ua + ub) / 2, vlo, b_ - 0.03, off)
            report["ladders"] = report.get("ladders", 0) + 1
        for j in range(nr):
            va = rows[j] + (bt / 2 if j > 0 else 0.0)
            vb = rows[j + 1] - (bt / 2 if j < nr - 1 else 0.0)
            if j > 0:
                front(ua, ub, rows[j] - bt / 2, va, None, off)
            h = (h * 1103515245 + 12345) & 0x7FFFFFFF
            uoff = (h % 997) / 997.0
            c_mid = pt((ua + ub) / 2, (va + vb) / 2, 0)
            is_near = not lad[i] and not frozen(c_mid) and near(c_mid)
            cand = (0, 1) if j < 2 else ((2,) if is_near else (2, 3))
            bnd = cand[(h >> 16) % len(cand)]
            sgn = -1.0 if (h >> 9) & 1 else 1.0             # half the cells mirrored
            bv0, bv1 = P.book_band_v(bnd)
            tu = lambda u, uoff=uoff, sgn=sgn: uoff + sgn * u / P.BOOK_SPAN
            if bal[i] and j == nr - 1:
                balustrade_bay(vx, pt, U, Z, ua, ub, va, v1 - rail, cfg)
                report["balustradeBays"] = report.get("balustradeBays", 0) + 1
                continue
            # the bay: four reveals and the book row at the back
            _vq(vx, [pt(ua, va, off), pt(ua, vb, off), pt(ua, vb, off - rd), pt(ua, va, off - rd)], ki, U, rs)
            _vq(vx, [pt(ub, va, off), pt(ub, vb, off), pt(ub, vb, off - rd), pt(ub, va, off - rd)], ki, -U, rs)
            _vq(vx, [pt(ua, vb, off), pt(ub, vb, off), pt(ub, vb, off - rd), pt(ua, vb, off - rd)], ki, -Z, rs)
            _vq(vx, [pt(ua, va, off), pt(ub, va, off), pt(ub, va, off - rd), pt(ua, va, off - rd)], kf, Z, rs)
            f0 = len(vx.faces)
            uvs = [(tu(ua), bv0), (tu(ub), bv0), (tu(ub), bv1), (tu(ua), bv1)]
            if is_near:
                # round 4: the back of a near cell carries the same band's texture (gaps, leaning books)
                _vq_uv(vx, [pt(ua, va, -rd), pt(ub, va, -rd), pt(ub, vb, -rd), pt(ua, vb, -rd)], "books", n, uvs, step)
                book_blocks(vx, pt, n, U, Z, ua, ub, va, vb, rd, uoff, h, band=bnd, sgn=sgn)
                report["nearCells"] = report.get("nearCells", 0) + 1
            else:
                _vq_uv(vx, [pt(ua, va, off - rd), pt(ub, va, off - rd), pt(ub, vb, off - rd), pt(ua, vb, off - rd)], "books", n,
                       uvs, step)
            books.append((f0, len(vx.faces)))
            cells += 1
    # W2 review: the books' baked light may not fall below bookLightFloor x the light on the case's front next to them
    # (compile_boullee_room.book_light_floor, after the vertex bake): the recess otherwise reads as a black hole
    B_ = getattr(vx, "_book_groups", None)
    if B_ is None:
        vx._book_groups = B_ = []
    B_.append((fronts, books))
    return cells


def _merge_iv(ivs, E=1e-6):
    out = []
    for (a, b) in sorted(ivs):
        if out and a <= out[-1][1] + E:
            out[-1] = (out[-1][0], max(out[-1][1], b))
        else:
            out.append((a, b))
    return out


def _book_groups(band, tol=0.035):
    """bpal.BOOK_BLOCKS[band] with touching upright books of (almost) one height merged into one block (the sets the
    texture draws: their heights differ by < 3.5 %; the texture still draws each spine): fewer triangles."""
    out = []
    for (a, b, h, k, base) in P.BOOK_BLOCKS[band]:
        if out and k == 0 and out[-1][3] == 0 and a - out[-1][1] < 0.004 and abs(h - out[-1][5]) <= tol:
            out[-1] = (out[-1][0], b, max(out[-1][2], h), 0, 0.0, out[-1][5])
        else:
            out.append((a, b, h, k, base, h))
    return [o[:5] for o in out]


def book_blocks(vx, pt, n, U, Z, ua, ub, va, vb, rd, uoff, seed, band=0, sgn=1.0):
    """W2 round 3 / 4: one shelf row [ua, ub] x [va, vb] as real books: the blocks of the atlas band (bpal.BOOK_BLOCKS
    [band], the same widths and heights the texture draws, mapped with the cell's own texture offset uoff and mirror
    sgn: texture u = uoff + sgn x u / span) stand on the board, each a front (the texture's spine), a top (page edges)
    and the sides a neighbour leaves open; fronts are set back by runs (sets of 2-6 books share a depth, a few books
    stand proud), never past the plane. A book laid on top of others (kind 3) lies a little behind the books under it.
    Returns the block count."""
    span = P.BOOK_SPAN
    tex = lambda u: uoff + sgn * u / span
    bv0, bv1 = P.book_band_v(band)
    out = []
    t0, t1 = sorted((tex(ua), tex(ub)))
    for k in range(math.floor(t0) - 1, math.floor(t1) + 2):
        for (a, b, hf, kind, base) in _book_groups(band):
            if kind == 2:
                continue
            # wall u of the texture's [k + a / span, k + b / span]: u = (t - uoff) x span x sgn
            wa, wb = sorted((((k + a / span) - uoff) * span * sgn, ((k + b / span) - uoff) * span * sgn))
            wa, wb = max(wa, ua + 0.003), min(wb, ub - 0.003)
            if wb - wa < 0.012:
                continue
            out.append((wa, wb, hf, kind, base))
    out.sort()
    if not out:
        return 0
    rh = vb - va
    hsh = seed
    depth, left = 0.0, 0
    dims = []
    for (wa, wb, hf, kind, base) in out:
        if kind == 3:
            continue
        hsh = (hsh * 1103515245 + 12345) & 0x7FFFFFFF
        r = (hsh >> 8) % 1000 / 1000.0
        if left <= 0:                                       # a new run: its depth and length
            depth = 0.012 + 0.07 * r * r
            left = 2 + (hsh >> 4) % 5
        left -= 1
        d = depth
        if kind == 0 and (hsh >> 12) % 23 == 0:
            d = 0.004                                       # a book pulled forward
        if kind == 1:
            d = 0.03 + 0.03 * r                            # a flat stack sits a little back
        dims.append((wa, wb, va + rh * min(hf, 0.985), d, va))
    nup = len(dims)
    for (wa, wb, hf, kind, base) in out:
        if kind != 3:
            continue
        under = [q[3] for q in dims[:nup] if q[0] < wb and q[1] > wa]
        dims.append((wa, wb, va + rh * min(hf, 0.985), (max(under) if under else 0.02) + 0.012, va + rh * base))
    vt = lambda v: bv0 + (bv1 - bv0) * (v - va) / rh
    for q, (wa, wb, top, d, bot) in enumerate(dims):
        ta, tb = tex(wa), tex(wb)
        f = -d
        vx.poly([pt(wa, bot, f), pt(wb, bot, f), pt(wb, top, f), pt(wa, top, f)], "books",
                [(ta, vt(bot)), (tb, vt(bot)), (tb, vt(top)), (ta, vt(top))], n, P.VERTEX)
        vx.poly([pt(wa, top, f), pt(wb, top, f), pt(wb, top, -rd), pt(wa, top, -rd)], "book_top",
                [(0, 0), ((wb - wa) / 0.6, 0), ((wb - wa) / 0.6, (rd - d) / 0.6), (0, (rd - d) / 0.6)], Z, P.VERTEX)
        tm, vm = (ta + tb) / 2, vt((bot + top) / 2)
        upright = q < nup
        for side, nb, sg in ((wa, dims[q - 1] if upright and q > 0 else None, -1),
                             (wb, dims[q + 1] if upright and q + 1 < nup else None, 1)):
            # a side shows where the neighbour is set further back, is lower, or leaves a gap
            if nb is not None and abs((nb[1] if sg < 0 else nb[0]) - side) < 0.004 and nb[3] <= d + 0.003 and nb[2] >= top - 0.004:
                continue
            vx.poly([pt(side, bot, f), pt(side, top, f), pt(side, top, -rd), pt(side, bot, -rd)], "books",
                    [(tm, vt(bot)), (tm, vm), (tm, vm), (tm, vt(bot))], U * sg, P.VERTEX)
    return len(dims)


def balustrade_bay(vx, pt, U, Z, ua, ub, va, vb, cfg):
    """W2 round 3: the terrace's edge as a balustrade, sunk into the face's top band (nothing above the tread, nothing
    in front of the plane): an opening [ua, ub] x [va, vb] (between the board under it and the hand rail) with a dark
    back balustradeDepth deep and square balusters (a swelling under the middle, a neck under the rail) standing in it."""
    db = cfg.get("balustradeDepth", 0.3)
    br = cfg.get("balusterRadius", 0.05)
    n_b = max(2, round((ub - ua) / cfg.get("balusterPitch", 0.28)))
    N = -(pt(0, 0, 1) - pt(0, 0, 0))                        # into the solid
    _vq(vx, [pt(ua, va, 0), pt(ua, vb, 0), pt(ua, vb, -db), pt(ua, va, -db)], "case_dark_in", U, 4.0)
    _vq(vx, [pt(ub, va, 0), pt(ub, vb, 0), pt(ub, vb, -db), pt(ub, va, -db)], "case_dark_in", -U, 4.0)
    _vq(vx, [pt(ua, vb, 0), pt(ub, vb, 0), pt(ub, vb, -db), pt(ua, vb, -db)], "loggia_soffit", -Z, 4.0)
    _vq(vx, [pt(ua, va, 0), pt(ub, va, 0), pt(ub, va, -db), pt(ua, va, -db)], "coping", Z, 4.0)
    _vq(vx, [pt(ua, va, -db), pt(ub, va, -db), pt(ub, vb, -db), pt(ua, vb, -db)], "loggia", -N, 1.6)
    dc = -(br * 1.5 + 0.02)
    h = vb - va
    prof = [(0.0, 0.85), (0.34, 1.3), (0.8, 0.62), (1.0, 0.9)]
    for i in range(n_b):
        uc = ua + (i + 0.5) * (ub - ua) / n_b
        c = pt(uc, va, dc)
        for (s0, r0), (s1, r1) in zip(prof[:-1], prof[1:]):
            for k in range(4):
                a0, a1 = 2 * math.pi * (k + 0.5) / 4, 2 * math.pi * (k + 1.5) / 4
                e0, e1 = U * math.cos(a0) + N * math.sin(a0), U * math.cos(a1) + N * math.sin(a1)
                q = [c + Z * (h * s0) + e0 * (br * r0), c + Z * (h * s0) + e1 * (br * r0),
                     c + Z * (h * s1) + e1 * (br * r1), c + Z * (h * s1) + e0 * (br * r1)]
                vx.poly(q, "baluster", [(0, 0)] * 4, (e0 + e1), P.VERTEX)


def library_ladder(vx, pt, U, Z, uc, v0, v1, off):
    """W2 round 3: a library ladder parked in its recessed bay: two oak rails and round-ish rungs every 0.3 m, brass
    hooks over the coping's soffit; all of it between the recessed shelves (d = off) and the plane (d = 0)."""
    hw, rw, rdp = 0.24, 0.05, -off - 0.015                 # half width, rail width, rail depth
    for s in (-1, 1):
        u = uc + s * hw
        _cbox(vx, pt, U, Z, -(pt(0, 0, 1) - pt(0, 0, 0)), u - rw / 2, u + rw / 2, v0, v1, off + 0.005, off + 0.005 + rdp,
              "ladder", faces=("front", "left", "right", "top"))
        _cbox(vx, pt, U, Z, -(pt(0, 0, 1) - pt(0, 0, 0)), u - rw / 2 - 0.006, u + rw / 2 + 0.006, v1 - 0.12, v1,
              off + 0.004, -0.004, "brass", faces=("front", "left", "right", "bottom"))
    nr = int((v1 - v0 - 0.3) / 0.3)
    for k in range(1, nr + 1):
        v = v0 + 0.3 * k
        _cbox(vx, pt, U, Z, -(pt(0, 0, 1) - pt(0, 0, 0)), uc - hw + rw / 2, uc + hw - rw / 2, v - 0.018, v + 0.018,
              off + 0.03, off + 0.03 + 0.045, "ladder", faces=("front", "top", "bottom"))


def _block_faces(R, f, others, walls, E=0.01):
    """The vertical faces of a Block fixture (Blender axes) not lying on a wall: [(axis, side, plane, ua, ub, z0, z1,
    covers)], covers = the parts other blocks touching it hide, in the face's (u, z) coordinates (u = absolute y for an
    x face, absolute x for a y face)."""
    c, sz = _u2b(f["center"]), _u2b(f["size"])
    lo, hi = c - sz / 2, c + sz / 2
    out = []
    for axis in (0, 1):
        for side in (-1, 1):
            plane = (lo if side < 0 else hi)[axis]
            if any(abs(plane - w) < E for w in walls[axis]):
                continue
            ua, ub = (lo.y, hi.y) if axis == 0 else (lo.x, hi.x)
            covers = []
            for (olo, ohi) in others:
                if abs((ohi if side < 0 else olo)[axis] - plane) > E:
                    continue
                oa, ob = (olo.y, ohi.y) if axis == 0 else (olo.x, ohi.x)
                a, b = max(ua, oa), min(ub, ob)
                zc, zd = max(lo.z, olo.z), min(hi.z, ohi.z)
                if b - a > E and zd - zc > E:
                    covers.append((a, b, zc, zd))
            out.append((axis, side, plane, ua, ub, lo.z, hi.z, covers))
    return lo, hi, out


class _Clip:
    """W2 round 3: a Buf stand-in that passes on only the faces whose centre's coordinate along `axis` is kept
    (keep(u) -> bool); the rest of the Buf (faces, the book groups) is the real one's."""

    def __init__(self, buf, axis, keep):
        object.__setattr__(self, "_buf", buf)
        object.__setattr__(self, "_axis", V(axis))
        object.__setattr__(self, "_keep", keep)

    def poly(self, pts, *a, **k):
        c = sum((V(p) for p in pts), V((0, 0, 0))) / len(pts)
        if self._keep(c.dot(self._axis)):
            self._buf.poly(pts, *a, **k)

    def __getattr__(self, name):
        return getattr(self._buf, name)

    def __setattr__(self, name, value):
        setattr(self._buf, name, value)


def library_round3(R, cfg, blocks, hx, hy):
    """W2 round 3 (§21.10, BoulleeRooms.json "round3": true): what the cases of library_hall need to know.
      paintKeep      boxes [x0, y0, z0, x1, y1, z1] (room-local, Blender axes): the anamorph paint lands in them (taken
                     from the baked paint, see §21.10); cases there keep their round-1 geometry exactly and nothing
                     stands there;
      nearBooks      [lo, hi]: a cell whose centre is lo..hi m above the walkable ground in front of it is real books
                     (no ground = the well's pit: never);
      colonnadeFrom  the long walls' top case from this height up is a colonnade;
      ladders        [{"face": "North" | "South" | <block id>, "u": x}] library ladders (u along the face, absolute)."""
    keep = [(V(b[:3]), V(b[3:])) for b in cfg.get("paintKeep", [])]
    frozen = lambda p: any(lo.x <= p.x <= hi.x and lo.y <= p.y <= hi.y and lo.z <= p.z <= hi.z for (lo, hi) in keep)
    ox, oy, oz = R.pos
    pits = []
    for p in (R.level or {}).get("pits", []):
        if p.get("roomId") != R.id:
            continue
        c, s = _u2b(p["center"]) - V((ox, oy, oz)), _u2b(p["size"])
        pits.append((c - s / 2, c + s / 2))
    tops = [(lo, hi) for (f, lo, hi) in blocks if f["id"] not in cfg.get("freeBookcases", [])]

    def ground(p):
        if any(lo.x <= p.x <= hi.x and lo.y <= p.y <= hi.y for (lo, hi) in pits):
            return None
        g = 0.0
        for (lo, hi) in tops:
            if lo.x - 1e-3 <= p.x <= hi.x + 1e-3 and lo.y - 1e-3 <= p.y <= hi.y + 1e-3:
                g = max(g, hi.z)
        return g
    nlo, nhi = cfg.get("nearBooks", [0.5, 2.4])
    rep = {}
    keys = tuple(cfg.get("caseKeys", ["case_dark", "case_dark_in", "case_socle"]))
    ladders = cfg.get("ladders", [])

    def opts(face, pt, n, v0, balustrade, frozen_all=False):
        def near(p):
            g = ground(p + V(n) * 0.4)
            return g is not None and nlo <= p.z - g <= nhi and p.z > g
        return dict(keys=keys, frozen=(lambda p: True) if frozen_all else frozen, near=near, balustrade=balustrade,
                    ladders=[l["u"] for l in ladders if l["face"] == face and v0 < 1e-3], ladderFloor=0.0 if v0 < 1e-3 else None,
                    floorKey=cfg.get("floor", "slab_floor"), report=rep)
    return dict(opts=opts, frozen=frozen, report=rep, colonnade_from=cfg.get("colonnadeFrom"))


def library_colonnade(B, R, cfg, wall, pt, n, u0, u1, v0, v1, seed, ribs, top_band, r3):
    """W2 round 3: the long wall's top case [u0, u1] x [v0, v1] as Boullee's colonnade: an unbroken row of columns on
    the shelfBay grid standing on the case's socle (the stylobate) in a loggia colonnadeDepth deep, before a darker
    wall, under the entablature (the case's frieze band, flush with the plane). Nothing stands in front of the plane
    (the columns' abaci are 1 cm behind it). Where the anamorph paint lands (r3 frozen) the round-1 case stays, face
    for face, between antae."""
    lm, vx = B["lm"], B["vx"]
    U, Z = V((1, 0, 0)), V((0, 0, 1))
    Nn = -V(n)                                              # into the solid
    bay = cfg.get("shelfBay", 1.6)
    sb = cfg.get("shelfSocle", 0.32)
    fh = top_band
    D = cfg.get("colonnadeDepth", 1.4)
    r = cfg.get("colonnadeRadius", 0.21)
    aw = cfg.get("antaWidth", 0.45)
    frozen = r3["frozen"]
    rep = r3["report"]
    # frozen intervals: whole grid bays whose band holds paint
    fiv = []
    k0, k1 = math.floor(u0 / bay), math.ceil(u1 / bay)
    for k in range(k0, k1):
        a, b = max(u0, k * bay), min(u1, (k + 1) * bay)
        if any(frozen(pt((a + b) / 2, v0 + (v1 - v0) * t / 12, 0)) or frozen(pt(a + 0.05, v0 + (v1 - v0) * t / 12, 0)) or
               frozen(pt(b - 0.05, v0 + (v1 - v0) * t / 12, 0)) for t in range(13)):
            fiv.append((a, b))
    fiv = _merge_iv(fiv)
    if fiv:
        clip = _Clip(vx, U, lambda u: any(a - 1e-6 <= u < b - 1e-6 for (a, b) in fiv))
        bookcase(clip, pt, n, U, Z, u0, u1, v0, v1, cfg, seed, piers=ribs[1:-1], top_band=top_band,
                 opts=dict(keys=r3["opts"](wall, pt, n, v0, False)["keys"]))
        rep["colonnadeKept"] = rep.get("colonnadeKept", []) + [[round(a, 2), round(b, 2)] for (a, b) in fiv]
    spans, x = [], u0
    for (a, b) in fiv:
        if a > x + 1e-6:
            spans.append((x, a))
        x = b
    if x < u1 - 1e-6:
        spans.append((x, u1))
    vs, ve = v0 + sb, v1 - fh
    uw = cfg.get("uprightWidth", 0.12)
    for si, (a, b) in enumerate(spans):
        # stylobate (the case's socle) and entablature (architrave + frieze, the case's frieze band) across the span;
        # antae at its ends: flush with an end wall, or meeting a kept case's end upright (it stops 6 cm short of b)
        _vq(vx, [pt(a, v0, 0), pt(b, v0, 0), pt(b, vs, 0), pt(a, vs, 0)], "plinth", n, 1.6)
        _vq(vx, [pt(a, ve, 0), pt(b, ve, 0), pt(b, ve + 0.3, 0), pt(a, ve + 0.3, 0)], "cornice", n, 1.6)
        _vq(vx, [pt(a, ve + 0.3, 0), pt(b, ve + 0.3, 0), pt(b, v1, 0), pt(a, v1, 0)], "entab", n, 1.6)
        lo_a = a if abs(a - u0) < 1e-6 else a - uw / 2
        hi_b = b if abs(b - u1) < 1e-6 else b - uw / 2
        ia, ib = lo_a + aw, hi_b - aw
        _vq(vx, [pt(lo_a, vs, 0), pt(ia, vs, 0), pt(ia, ve, 0), pt(lo_a, ve, 0)], "pilaster", n, 1.6)
        _vq(vx, [pt(ib, vs, 0), pt(hi_b, vs, 0), pt(hi_b, ve, 0), pt(ib, ve, 0)], "pilaster", n, 1.6)
        _vq(vx, [pt(ia, vs, 0), pt(ia, ve, 0), pt(ia, ve, -D), pt(ia, vs, -D)], "pilaster", U, 1.6)
        _vq(vx, [pt(ib, vs, 0), pt(ib, ve, 0), pt(ib, ve, -D), pt(ib, vs, -D)], "pilaster", -U, 1.6)
        # the loggia: floor, soffit (vertex-lit), the dark back wall light-mapped (the columns' shadows), by bays
        _vq(vx, [pt(ia, vs, 0), pt(ib, vs, 0), pt(ib, vs, -D), pt(ia, vs, -D)], "tread", Z, 0.8)
        _vq(vx, [pt(ia, ve, 0), pt(ib, ve, 0), pt(ib, ve, -D), pt(ia, ve, -D)], "loggia_soffit", -Z, 0.8)
        nseg = max(1, math.ceil((ib - ia) / 8.0))
        for q in range(nseg):
            sa, sb_ = ia + (ib - ia) * q / nseg, ia + (ib - ia) * (q + 1) / nseg
            G.grid_rect(lm, pt(sa, vs, -D), U, Z, sb_ - sa, ve - vs, [], "loggia", n, ("loggia", wall, si, q))
        # the columns on the grid, clear of the antae
        dc = -(r + 0.09)
        for k in range(math.ceil((ia + r + 0.25) / bay), math.floor((ib - r - 0.25) / bay) + 1):
            colonnade_column(vx, pt(k * bay, vs, dc), U, Nn, Z, ve - vs, r)
            rep["columns"] = rep.get("columns", 0) + 1


def colonnade_column(vx, base, U, N, Z, h, r, sides=12):
    """W2 round 3: an unfluted column (Boullee's Doric without base mouldings, a plinth, an echinus and an abacus): a
    square plinth 0.1 m, a torus, the shaft tapering to 0.86 r, the echinus and the abacus (square, r + 0.08)."""
    b = V(base)
    pl, ab, ec = 0.10, 0.08, 0.10
    _cbox(vx, lambda u, v, d: b + U * u + Z * v - N * d, U, Z, N, -(r + 0.06), r + 0.06, 0.0, pl, -(r + 0.06), r + 0.06,
          "column", faces=("front", "left", "right", "top"))
    _cbox(vx, lambda u, v, d: b + U * u + Z * v - N * d, U, Z, N, -(r + 0.08), r + 0.08, h - ab, h, -(r + 0.08), r + 0.08,
          "column", faces=("front", "left", "right", "bottom"))
    prof = [(pl, r + 0.035), (pl + 0.07, r), (h - ab - ec, r * 0.86), (h - ab, r + 0.07)]
    for (z0, r0), (z1, r1) in zip(prof[:-1], prof[1:]):
        nz = 1
        for j in range(nz):
            za, zb = z0 + (z1 - z0) * j / nz, z0 + (z1 - z0) * (j + 1) / nz
            ra, rb = r0 + (r1 - r0) * j / nz, r0 + (r1 - r0) * (j + 1) / nz
            for k in range(sides):
                a0, a1 = 2 * math.pi * k / sides, 2 * math.pi * (k + 1) / sides
                e0, e1 = U * math.cos(a0) + N * math.sin(a0), U * math.cos(a1) + N * math.sin(a1)
                vx.poly([b + Z * za + e0 * ra, b + Z * za + e1 * ra, b + Z * zb + e1 * rb, b + Z * zb + e0 * rb], "column",
                        [(k / sides * 2, za / 2), ((k + 1) / sides * 2, za / 2), ((k + 1) / sides * 2, zb / 2),
                         (k / sides * 2, zb / 2)], (e0 + e1), P.VERTEX)


def library_hall(B, R, cfg):
    """C5M (W2, Boullee's Bibliotheque du Roi): the long hall's terraces and walls lined with bookcases, a coffered
    barrel vault with crown skylights over the gameplay ceiling. Gameplay data from the level JSON: the Block fixtures
    (terraces, the balcony, the well's wall, the west landing, the freestanding bookcase W2_BookcaseF1), the doors.
    Every case's frame is flush with its gameplay plane and the books are recessed behind it, so nothing stands in
    front of a collider. Each block is drawn as its own part (Stone_<id> on the block's renderer: the anamorph paint
    baker splits paint at object edges, as in greybox: a terrace's face and the wall behind it never share a target).
    East / west end walls: dressed stone with the door surrounds; lunettes above the cornice."""
    hx, hy, H = R.sx / 2, R.sy / 2, R.H
    lm, vx = B["lm"], B["vx"]
    if not R.ceiling:
        raise ValueError(f"{R.id}: libraryHall needs a ceiling (the vault stands over it)")
    if R.skylights() or R.windows:
        raise ValueError(f"{R.id}: libraryHall has its own crown skylights (no ceiling apertures or windows)")
    for d in R.doors:
        if d["wall"] not in ("East", "West"):
            raise ValueError(f"{R.id}: libraryHall doors go in the end walls (door {d['socketId']} on {d['wall']})")
    blocks = [(f, *(lambda c, s: (c - s / 2, c + s / 2))(_u2b(f["center"]), _u2b(f["size"])))
              for f in R.fixtures if f.get("type") == "Block"]
    E = 0.01
    for (f, lo, hi) in blocks:
        if lo.z > E:
            raise ValueError(f"{R.id}: {f['id']} does not stand on the floor (libraryHall blocks do)")
    cz = H - cfg.get("corniceHeight", 0.24)
    cd = cfg.get("corniceDepth", 0.18)
    # floor (light-mapped) minus the blocks' footprints
    holes = [(max(lo.x, -hx) + hx, min(hi.x, hx) + hx, max(lo.y, -hy) + hy, min(hi.y, hy) + hy) for (f, lo, hi) in blocks]
    G.grid_rect(lm, (-hx, -hy, 0), (1, 0, 0), (0, 1, 0), R.sx, R.sy, holes, cfg.get("floor", "slab_floor"), (0, 0, 1), "floor")
    walls = ((-hx, hx), (-hy, hy))
    nb = cfg.get("vaultBays", max(1, round(R.sx / 8.0)))
    ribs = [-hx + k * R.sx / nb for k in range(nb + 1)]
    cells = 0
    seed = 1
    r3 = library_round3(R, cfg, blocks, hx, hy) if cfg.get("round3") else None
    # the two end walls: dressed stone, door surrounds (the parts a block hides are left out)
    for wall in ("East", "West"):
        o, U, N, L = R.wall_frame(wall)
        dh = R.door_holes(wall)
        x = o.x
        cov = []
        for (f, lo, hi) in blocks:
            if abs((hi.x if x > 0 else lo.x) - x) < E:
                cov.append((lo.y - o.y, hi.y - o.y, 0.0, hi.z))
        G.grid_rect(lm, o, U, V((0, 0, 1)), L, cz, [h[:4] for h in dh] + cov + bed_rects(dh, cz - 0.01), "wall", -N, ("wall", wall))
        door_reveals_and_closets(B, R, wall, o, U, N, dh)
        door_niche(B, R, wall, o, U, N, dh, cz - 0.01)
    # the two long walls: bookcases wherever no block hides them, piers under the ribs
    for wall in ("North", "South"):
        o, U, N, L = R.wall_frame(wall)
        y = o.y
        cov = [(lo.x, hi.x, 0.0, hi.z) for (f, lo, hi) in blocks if abs((hi.y if y > 0 else lo.y) - y) < E]
        n_in = -V(N)
        pt = lambda u, v, d, y=y, n_in=n_in: V((u, y, v)) + n_in * d
        for (a, b, c, d) in _uncovered(-hx, hx, 0.0, cz, cov):
            seed += 17
            # the top case on the wall closes under the cornice with a deeper frieze
            top_band = cfg.get("friezeHeight", 0.9) if d > cz - E else None
            if r3 is not None and r3["colonnade_from"] is not None and d > cz - E and c > r3["colonnade_from"] - E:
                # round 3: above the top terrace a colonnade instead of books (Boullee's Bibliotheque du Roi)
                library_colonnade(B, R, cfg, wall, pt, n_in, a, b, c, d, seed, ribs, top_band, r3)
                continue
            if r3 is not None and r3["colonnade_from"] is not None and c < r3["colonnade_from"] - E < d - 2 * E and d > cz - E:
                raise ValueError(f"{R.id}: the {wall} wall's top case {c:.2f}..{d:.2f} straddles colonnadeFrom")
            cells += bookcase(vx, pt, n_in, V((1, 0, 0)), V((0, 0, 1)), a, b, c, d, cfg, seed, piers=ribs[1:-1],
                              top_band=top_band, opts=None if r3 is None else r3["opts"](wall, pt, n_in, c, False))
    # the blocks, each its own part
    parts = []
    for i, (f, lo, hi) in enumerate(blocks):
        first = len(vx.faces)
        others = [(olo, ohi) for j, (g, olo, ohi) in enumerate(blocks) if j != i]
        _, _, faces = _block_faces(R, f, others, walls)
        free_case = f["id"] in cfg.get("freeBookcases", [])
        # the tread (walkable top), a pale honed stone; small cells keep the vault's sun pools
        ck = "case" if r3 is None else r3["opts"](f["id"], None, (0, 0, 1), 0.0, False)["keys"][0]
        if hi.z < H - E:
            _vq(vx, [V((lo.x, lo.y, hi.z)), V((hi.x, lo.y, hi.z)), V((hi.x, hi.y, hi.z)), V((lo.x, hi.y, hi.z))],
                ck if free_case else "tread", (0, 0, 1), step=cfg.get("treadStep", 0.5))
        for (axis, side, plane, ua, ub, z0, z1, covers) in faces:
            n = V((side, 0, 0)) if axis == 0 else V((0, side, 0))
            U = V((0, 1, 0)) if axis == 0 else V((1, 0, 0))
            if axis == 0:
                pt = lambda u, v, d, plane=plane, n=n: V((plane, u, v)) + n * d
            else:
                pt = lambda u, v, d, plane=plane, n=n: V((u, plane, v)) + n * d
            for (a, b, c, d) in _uncovered(ua, ub, z0, z1, covers):
                if free_case and (ub - ua) < 0.6:
                    _vq(vx, [pt(a, c, 0), pt(b, c, 0), pt(b, d, 0), pt(a, d, 0)], ck, n, 0.7)
                    continue
                seed += 17
                fcfg = dict(cfg, _depth=cfg["shelfDepthBy"][f["id"]]) if f["id"] in cfg.get("shelfDepthBy", {}) else cfg
                opts = None
                if r3 is not None:
                    # the free bookcase (F_W1's paint carrier) only changes colour; terrace faces reaching the tread get
                    # the balustrade
                    whole = free_case or f["id"] in cfg.get("frozenParts", [])
                    opts = r3["opts"](f["id"], pt, n, c, (not whole) and abs(d - hi.z) < E, frozen_all=whole)
                cells += bookcase(vx, pt, n, U, V((0, 0, 1)), a, b, c, d, fcfg, seed,
                                  bottom_band=0.12 if free_case else None, top_band=0.12 if free_case else None, opts=opts)
        B.setdefault("fixture_parts", []).append((f["id"], first, len(vx.faces)))
        parts.append(f["id"])
    ring_sweep(vx, hx, hy, cz, cornice_profile(H - cz, cd), "cornice", step=0.5)
    vreport, portals, _ = gallery_vault(B, R, cfg, H, cd)
    lights = []
    if cfg.get("vaultFillPower", 0.0) > 0:
        lights.append(dict(kind="area", pos=(0, 0, 1.0), dir=(0, 0, 1), size=min(R.sx, R.sy) * 0.8,
                           power=cfg["vaultFillPower"], colour=_col(cfg, "vaultFillColour", (1.0, 0.92, 0.80))))
    if cfg.get("bouncePower", 0.0) > 0:
        lights.append(dict(kind="area", pos=(0, 0, 0.3), dir=(0, 0, 1), size=min(R.sx, R.sy) * 0.6,
                           power=cfg["bouncePower"], colour=(1.0, 0.90, 0.78)))
    if cfg.get("shelfFillPower", 0.0) > 0:
        # the sunlit floor and vault seen from the cases: soft lights down the nave facing each long wall
        k_n = max(1, round(R.sx / 20.0))
        for k in range(k_n):
            x = -hx + R.sx * (k + 0.5) / k_n
            for sy in (1, -1):
                lights.append(dict(kind="area", pos=(x, 0.0, cfg.get("shelfFillHeight", 8.0)), dir=(0, sy, 0),
                                   size=R.sx / k_n * 0.8, power=cfg["shelfFillPower"] / (2 * k_n),
                                   colour=_col(cfg, "vaultFillColour", (1.0, 0.92, 0.80))))
    report = dict(bookCells=cells, blockParts=parts)
    if cfg.get("nightLamps"):
        lamp_lights, n_lamps = library_night_lamps(vx, R, cfg, blocks, hx, hy, cz, ribs)
        lights += lamp_lights
        report["nightLamps"] = n_lamps
    if r3 is not None:
        report["round3"] = r3["report"]
    report.update(vreport)
    rig = dict(lights=lights, sky=True, sun=True, portals=portals, hidden_fixtures=[], hidden_parts=[], report=report)
    if B.get("skylight_stars"):
        rig["stars"] = B["skylight_stars"]
        report["skylightStars"] = len(B["skylight_stars"])
    if cfg.get("sunColour"):
        rig["sunColour"] = tuple(cfg["sunColour"])
    if cfg.get("skyColour"):
        rig["skyColour"] = tuple(cfg["skyColour"])
    return rig


def library_night_lamps(vx, R, cfg, blocks, hx, hy, cz, ribs, proud=0.0):
    """C5M W2 night look (user 2026-11-26: night rooms are never fully dark): a bronze wall lantern on each stone pier
    of the two long walls, one per storey: wherever a storey's wall is uncovered (the band above a terrace tread or the
    floor) at `height` above the band's foot and at least `clear` below its top. Render only (no collider); lanterns
    inside a `paintKeep` box (grown by `keepMargin`) are left out (the anamorph paint and its sight lines). Each lantern
    gets a small warm point light just in front of its glass (the glass reads as lit; the light is not trapped in the
    box). cfg nightLamps = {height, clear, power, colour, every}. `proud`: the lanterns hang on pilasters this far out
    of the wall (W1 / E1); no lantern within 0.6 m of a door surround. Returns (lights, count)."""
    nl = cfg["nightLamps"]
    h_up, clear = nl.get("height", 3.0), nl.get("clear", 0.6)
    power, colour, every = nl.get("power", 60.0), tuple(nl.get("colour", (1.0, 0.62, 0.30))), nl.get("every", 1)
    margin = nl.get("keepMargin", 0.6)
    keeps = [(V(k[0:3]) - V((margin,) * 3), V(k[3:6]) + V((margin,) * 3)) for k in cfg.get("paintKeep", [])]
    E = 0.01
    lights, n = [], 0
    piers = ribs[1:-1][::every]
    for wall in ("North", "South"):
        o, U, N, L = R.wall_frame(wall)
        s_in = -1.0 if o.y > 0 else 1.0                     # into the room along y
        y = o.y + s_in * proud
        doors = [(V(o).x + h[0] - h[4].get("frameThickness", 0.15) - ARCH_W - 0.6,
                  V(o).x + h[1] + h[4].get("frameThickness", 0.15) + ARCH_W + 0.6, h[3]) for h in R.door_holes(wall)]
        cov = [(lo.x, hi.x, 0.0, hi.z) for (f, lo, hi) in blocks if abs((hi.y if y > 0 else lo.y) - y) < E]
        for (a, b, c, d) in _uncovered(-hx, hx, 0.0, cz, cov):
            z = c + h_up
            if z > d - clear:
                continue
            for x in piers:
                if not (a + 0.5 < x < b - 0.5):
                    continue
                if any(min(d0, d1) < x < max(d0, d1) and z - 0.3 < top + 0.9 for (d0, d1, top) in doors):
                    continue
                def box(d0, d1, w, z0, z1, key):
                    ya, yb = y + s_in * d0, y + s_in * d1
                    _vbox(vx, (x - w, min(ya, yb), z0), (x + w, max(ya, yb), z1), key, step=0.5)
                lo_, hi_ = V((x - 0.2, min(y, y + s_in * 0.5), z - 0.25)), V((x + 0.2, max(y, y + s_in * 0.5), z + 0.45))
                if any(all(lo_[i] < khi[i] and hi_[i] > klo[i] for i in range(3)) for (klo, khi) in keeps):
                    continue
                box(0.0, 0.03, 0.08, z - 0.22, z + 0.12, "lamp_bronze")          # wall plate
                box(0.03, 0.24, 0.025, z - 0.04, z + 0.0, "lamp_bronze")         # arm
                box(0.20, 0.42, 0.11, z - 0.05, z - 0.02, "lamp_bronze")         # tray
                box(0.22, 0.40, 0.09, z - 0.02, z + 0.22, "lamp_glass")          # glass
                box(0.20, 0.42, 0.11, z + 0.22, z + 0.26, "lamp_bronze")         # cap
                box(0.27, 0.35, 0.03, z + 0.26, z + 0.34, "lamp_bronze")         # finial
                lights.append(dict(kind="point", pos=(x, y + s_in * 0.55, z + 0.10), power=power, colour=colour))
                n += 1
    return lights, n


# ------------------------------------------------------------------------------------------------ C5M cenotaph sphere
# N5 (Boullee's Cenotaph for Newton): a great dark sphere inside the 40 m gameplay cube. The cube's corners hold the
# walks (the south landing, the NE gallery with its stair and the exit's landing), so the sphere cannot simply be
# inscribed: the air the player may occupy is (the sphere U the clear boxes) n the cube, and the shell is the boundary
# of that air: the sphere's surface outside the clear boxes, the clear boxes' faces outside the sphere (the cube's walls
# where a box meets them, flat soffits over the corner walks) and every gameplay block's faces where they face the air.
# Planar faces are cut by the sphere with an inscribed polygon of the circle (0.3 m chords, shared by every face on a
# plane) and overlap it by SPHERE_SEAM, so no crack opens between the tessellated sphere and the flat faces.


SPHERE_SEAM = 0.03


def _clip_half(poly, n, d):
    """The part of convex polygon `poly` (Vectors) with n . p <= d."""
    out = []
    m = len(poly)
    for i in range(m):
        a, b = poly[i], poly[(i + 1) % m]
        da, db = n.dot(a) - d, n.dot(b) - d
        if da <= 0.0:
            out.append(a)
        if (da < 0.0 < db) or (db < 0.0 < da):
            out.append(a.lerp(b, da / (da - db)))
    return out if len(out) >= 3 else []


def _minus_box(poly, lo, hi):
    """Convex polygon minus an axis-aligned box (lo, hi): the convex pieces outside it."""
    for k in range(3):
        if min(p[k] for p in poly) >= hi[k] - 1e-9 or max(p[k] for p in poly) <= lo[k] + 1e-9:
            return [poly]
    pieces, rest = [], poly
    for k in range(3):
        for (sgn, val) in ((1.0, hi[k]), (-1.0, -lo[k])):
            n = V((0, 0, 0))
            n[k] = sgn
            out = _clip_half(rest, -n, -val)
            if out:
                pieces.append(out)
            rest = _clip_half(rest, n, val)
            if not rest:
                return pieces
    return pieces


def _poly_area(poly):
    a = V((0, 0, 0))
    for k in range(1, len(poly) - 1):
        a += (poly[k] - poly[0]).cross(poly[k + 1] - poly[0])
    return a.length / 2


class _Disk:
    """A circle in a face's (u, w) coordinates as an inscribed polygon: h(u) = the half-chord, piecewise linear between
    the polygon's vertices (about 0.3 m apart), so every face on one plane cuts it along the same chords."""

    def __init__(self, cu, cw, r):
        self.cu, self.cw, self.r = cu, cw, r
        n = max(24, int(math.ceil(math.pi * r / 0.3)))
        pts = [(cu + r * math.cos(math.pi * k / n), r * math.sin(math.pi * k / n)) for k in range(n + 1)]
        pts.sort()
        self.us = [p[0] for p in pts]
        self.hs = [p[1] for p in pts]

    def h(self, u):
        if u < self.us[0] - 1e-9 or u > self.us[-1] + 1e-9:
            return None
        import bisect
        i = min(max(bisect.bisect_right(self.us, u) - 1, 0), len(self.us) - 2)
        a, b = self.us[i], self.us[i + 1]
        t = 0.0 if b - a < 1e-12 else (u - a) / (b - a)
        return self.hs[i] + (self.hs[i + 1] - self.hs[i]) * min(max(t, 0.0), 1.0)


def _disk_pieces(ua, ub, wa, wb, disk, inside):
    """Rectangle [ua, ub] x [wa, wb] intersected with (inside) or minus (not inside) the disk: 2D polygons."""
    if disk is None or ub <= disk.us[0] or ua >= disk.us[-1]:
        return [] if inside else [[(ua, wa), (ub, wa), (ub, wb), (ua, wb)]]
    br = sorted({ua, ub} | {u for u in disk.us if ua < u < ub})
    cuts = set(br)
    for s0, s1 in zip(br[:-1], br[1:]):
        h0, h1 = disk.h(s0), disk.h(s1)
        if h0 is None or h1 is None:
            continue
        for sgn in (-1.0, 1.0):
            f0, f1 = disk.cw + sgn * h0, disk.cw + sgn * h1
            for wl in (wa, wb):
                if (f0 - wl) * (f1 - wl) < 0.0:
                    cuts.add(s0 + (s1 - s0) * (wl - f0) / (f1 - f0))
    br = sorted(cuts)
    out = []
    for s0, s1 in zip(br[:-1], br[1:]):
        if s1 - s0 < 1e-7:
            continue
        h0, h1 = disk.h(s0), disk.h(s1)
        if h0 is None or h1 is None:
            if not inside:
                out.append([(s0, wa), (s1, wa), (s1, wb), (s0, wb)])
            continue
        lo0, lo1, hi0, hi1 = disk.cw - h0, disk.cw - h1, disk.cw + h0, disk.cw + h1
        spans = []
        if inside:
            spans.append((max(wa, lo0), max(wa, lo1), min(wb, hi0), min(wb, hi1)))
        else:
            spans.append((wa, wa, min(wb, lo0), min(wb, lo1)))
            spans.append((max(wa, hi0), max(wa, hi1), wb, wb))
        for (b0, b1, t0, t1) in spans:
            if t0 - b0 < 1e-6 and t1 - b1 < 1e-6:
                continue
            t0, t1 = max(t0, b0), max(t1, b1)
            out.append([(s0, b0), (s1, b1), (s1, t1), (s0, t0)])
    return out


def _box_in(p, lo, hi, E=1e-7):
    return all(lo[k] - E < p[k] < hi[k] + E for k in range(3))


def bored_stars(cfg, level, R, rel, C, RS, in_clear, in_solid, *axes):
    """C5M look pass (N5): a dozen star holes as real bores (cfg boredStars {"count", "aim": [x, y, z] Unity room-local:
    the point on the stair they are drilled toward, "az": [lo, hi] / "el": [lo, hi] degrees from aim (0 = +z), "radius",
    "depth", "core", "gap": degrees between them}). Returns [(centre, axis out, side planes, radius)]."""
    b = cfg.get("boredStars")
    if not b:
        return []
    import random
    rng = random.Random(cfg.get("starSeed", 5) + 41)
    aim = V((b["aim"][0], b["aim"][2], b["aim"][1]))
    cone = math.cos(math.radians(cfg.get("starCone", 16.0)))
    cones = []
    for fg in level.get("figures", []):
        eye = rel(_u2b(fg["eye"]))
        if abs(eye.x) < R.sx / 2 and abs(eye.y) < R.sy / 2 and 0 < eye.z < R.H:
            cones.append((eye, (rel(_u2b(fg["lookAt"])) - eye).normalized()))
    r, out = b.get("radius", 0.18), []
    gap = math.cos(math.radians(b.get("gap", 6.0)))
    for _ in range(4000):
        if len(out) >= b.get("count", 14):
            break
        a, e = math.radians(rng.uniform(*b["az"])), math.radians(rng.uniform(*b["el"]))
        d = V((math.sin(a) * math.cos(e), math.cos(a) * math.cos(e), math.sin(e)))
        m = aim - C
        q = m.dot(d)
        c = aim + d * (-q + math.sqrt(q * q - m.dot(m) + RS * RS))
        nd = (c - C).normalized()
        if in_clear(c) or in_solid(c) or any(nd.dot(x) > math.cos(math.radians(11.0)) for ax in axes for x in ax):
            continue
        if any((c - ey).normalized().dot(v) > cone for (ey, v) in cones) or any(d.dot(o[1]) > gap for o in out):
            continue
        t1 = d.orthogonal().normalized()
        t2 = d.cross(t1)
        planes = []
        for k in range(8):
            th = 2 * math.pi * (k + 0.5) / 8
            m_ = t1 * math.cos(th) + t2 * math.sin(th)
            planes.append((m_, m_.dot(c) + r * math.cos(math.pi / 8)))
        out.append((c, d, planes, r))
    if len(out) < b.get("count", 14):
        raise ValueError(f"{R.id}: only {len(out)} bored stars fit")
    return out


def draw_bore(vx, rfx, c, d, r, C, RS, b):
    """One bored star: its dark octagonal wall and back, and a small bright core near the back (the rim hides a little of
    it as the player climbs the stair)."""
    depth, core = b.get("depth", 0.5), b.get("core", 0.06)
    t1 = d.orthogonal().normalized()
    t2 = d.cross(t1)
    ring = lambda rad, off: [c + (t1 * math.cos(2 * math.pi * k / 8) + t2 * math.sin(2 * math.pi * k / 8)) * rad + d * off for k in range(8)]
    front = []
    for p_ in ring(r, 0.0):                      # the mouth follows the sphere
        m = p_ - C
        q = m.dot(d)
        front.append(p_ + d * (-q + math.sqrt(max(0.0, q * q - m.dot(m) + RS * RS)) - 0.01))
    back = ring(r, depth)
    for k in range(8):
        k2 = (k + 1) % 8
        _vq(vx, [front[k], front[k2], back[k2], back[k]], "bore", (c - (front[k] + front[k2]) / 2).normalized())
    vx.poly(back, "bore", [(0, 0)] * 8, -d, P.VERTEX)
    rfx.poly(ring(core, depth - 0.02), "star", [(0, 0)] * 8, -d, P.EMISSIVE)


def sphere_crown(roof, vx, C, RS, phi0, n):
    """C5M look pass (N5): the pole's last courses as one round stone with a thin dark joint round it. Its texture and its
    light-map chart are the plan projection, so nothing converges on the pole."""
    th1 = math.pi / 2 - phi0
    joint = 0.035 / RS
    at = lambda th, i, rad=RS: C + V((math.sin(th) * math.cos(2 * math.pi * i / n), math.sin(th) * math.sin(2 * math.pi * i / n), math.cos(th))) * rad
    span = P.tile("crown")[0]
    uvf = lambda p_: ((p_.x - C.x) / span, (p_.y - C.y) / span)
    rows = 5
    for k in range(rows):
        ta, tb = (th1 - joint) * k / rows, (th1 - joint) * (k + 1) / rows
        for i in range(n):
            pts = [at(tb, i), at(tb, i + 1), at(ta, i + 1), at(ta, i)] if k else [at(tb, i), at(tb, i + 1), at(0.0, 0)]
            roof.poly(pts, "crown", [uvf(p_) for p_ in pts], (C - pts[0]).normalized(), P.BAKED, ("crown",),
                      [(p_.x - C.x, p_.y - C.y) for p_ in pts])
    deep = RS + 0.10
    for i in range(n):
        for (pts, nrm) in (([at(th1, i, deep), at(th1, i + 1, deep), at(th1 - joint, i + 1, deep), at(th1 - joint, i, deep)], (C - at(th1, i)).normalized()),
                           ([at(th1, i), at(th1, i + 1), at(th1, i + 1, deep), at(th1, i, deep)], (at(0.0, 0) - at(th1, i)).normalized()),
                           ([at(th1 - joint, i), at(th1 - joint, i + 1), at(th1 - joint, i + 1, deep), at(th1 - joint, i, deep)], (at(th1, i) - at(0.0, 0)).normalized())):
            vx.poly(pts, "bore", [(0, 0)] * 4, nrm, P.VERTEX)


def star_chart(vx, lo, hi, sc):
    """C5M look pass (N5): a tilted brass star map in relief at the far (-z) edge of the star disc's top: a dark plate,
    raised rings, meridians and the lines between the five stars, a raised boss at each star (the lights are run-time:
    Rendering/BoulleeStarChart). cfg starChart {"block", "width", "height", "tilt", "inset", "stars": [[u, v], ...] in the
    level's nightStars order, "lines": [[i, j], ...]}. Returns the stars' positions and the normal, Unity room-local."""
    W, Hh, tilt = sc.get("width", 2.4), sc.get("height", 1.7), math.radians(sc.get("tilt", 25.0))
    U = V((-1, 0, 0))                                     # to the right as seen from the bridge (looking toward -z)
    Up = V((0, -math.sin(tilt), math.cos(tilt)))
    n = V((0, math.cos(tilt), math.sin(tilt)))
    O = V(((lo.x + hi.x) / 2, lo.y + sc.get("inset", 0.75), hi.z))
    at = lambda u, v, d=0.0: O + U * u + Up * v + n * d
    th = 0.14
    quad = lambda pts, key, nrm: _vq(vx, pts, key, nrm, 0.4)
    quad([at(-W / 2, 0), at(W / 2, 0), at(W / 2, Hh), at(-W / 2, Hh)], "brass_dark", n)
    quad([at(-W / 2, 0, -th), at(W / 2, 0, -th), at(W / 2, Hh, -th), at(-W / 2, Hh, -th)], "brass_dark", -n)
    quad([at(-W / 2, Hh), at(W / 2, Hh), at(W / 2, Hh, -th), at(-W / 2, Hh, -th)], "brass_bright", Up)
    for sgn in (-1, 1):
        x = sgn * W / 2
        quad([at(x, 0), at(x, Hh), at(x, Hh, -th), at(x, 0, -th)], "brass_dark", U * sgn)

    def ribbon(a, b, w, h):
        a, b = V((a[0], a[1], 0)), V((b[0], b[1], 0))
        s_ = (b - a).normalized()
        s_ = V((-s_.y, s_.x, 0)) * w / 2
        A, B_, C_, D_ = a - s_, b - s_, b + s_, a + s_
        quad([at(q.x, q.y, h) for q in (A, B_, C_, D_)], "brass_bright", n)
        for (p_, q_, sg) in ((A, B_, -1), (D_, C_, 1)):
            quad([at(p_.x, p_.y, 0), at(q_.x, q_.y, 0), at(q_.x, q_.y, h), at(p_.x, p_.y, h)], "brass_bright",
                 (U * s_.x + Up * s_.y).normalized() * sg)

    cu, cv = 0.0, Hh / 2
    for rad in (0.34, 0.58, 0.80):
        k_ = 48
        ring = [(cu + rad * math.cos(2 * math.pi * i / k_), cv + rad * math.sin(2 * math.pi * i / k_)) for i in range(k_)]
        for i in range(k_):
            ribbon(ring[i], ring[(i + 1) % k_], 0.022, 0.018)
    for i in range(12):
        a = 2 * math.pi * i / 12
        ribbon((cu + 0.34 * math.cos(a), cv + 0.34 * math.sin(a)), (cu + 0.80 * math.cos(a), cv + 0.80 * math.sin(a)), 0.010, 0.010)
    for (x0, y0, x1, y1) in ((-1, 0, 1, 0), (1, 0, 1, 1), (1, 1, -1, 1), (-1, 1, -1, 0)):
        m_ = 0.06
        f = lambda sx_, sy_: (sx_ * (W / 2 - m_), m_ if sy_ == 0 else Hh - m_)
        ribbon(f(x0, y0), f(x1, y1), 0.035, 0.022)
    stars = sc["stars"]
    for (i, j) in sc.get("lines", []):
        ribbon(stars[i], stars[j], 0.016, 0.026)
    pts = []
    for (u, v) in stars:
        k_ = 10
        for (rad, h, rad2, h2) in ((0.085, 0.0, 0.065, 0.034),):
            lo_ = [at(u + rad * math.cos(2 * math.pi * i / k_), v + rad * math.sin(2 * math.pi * i / k_), h) for i in range(k_)]
            hi_ = [at(u + rad2 * math.cos(2 * math.pi * i / k_), v + rad2 * math.sin(2 * math.pi * i / k_), h2) for i in range(k_)]
            for i in range(k_):
                a = 2 * math.pi * (i + 0.5) / k_
                quad([lo_[i], lo_[(i + 1) % k_], hi_[(i + 1) % k_], hi_[i]], "brass_bright",
                     (U * math.cos(a) + Up * math.sin(a) + n).normalized())
            vx.poly(hi_, "brass_bright", [(0, 0)] * k_, n, P.VERTEX)
        q = at(u, v, 0.036)
        pts += [round(q.x, 4), round(q.z, 4), round(q.y, 4)]
    return dict(points=pts, normal=[round(n.x, 5), round(n.z, 5), round(n.y, 5)])


def cenotaph_sphere(B, R, cfg):
    """C5M (Level_C5_Monument N5, Boullee's Cenotaph for Newton): a dark stone sphere filling the 40 m gameplay cube,
    pierced by small star holes and one bright oculus (the gameplay light: the coffer the sun crosses on its way to the
    mirror). Gameplay data from the level JSON: the Block fixtures (landing, pier screen, base, stair, top, sarcophagus,
    gallery and its stair, the exit's landing, the figure's lintel and cornice, the mirror's post), the doors (the
    concealed exit is cut as a real opening with its stone infill split out as Conceal_<socketId>), the mirror, the
    casters, the figure F_N (no star near its outline seen from its eye). Look parameters (BoulleeRooms.json):
    sphereRadius / sphereCentre, clearBoxes [[x0, x1, z0, z1, y0, y1] room-local Unity metres] = the corner walks the
    sphere is opened for (checked: every walkable top plus headroom must lie in the sphere or a clear box), stoneParts
    (blocks drawn as their own Stone_<id> part on the block's renderer: the figure's paint carriers keep their object).
    Everything overhead (the sphere's upper half, the soffits, the oculus throat, its sky and the stars) goes to the
    separate part "Roof": it is not a floor, so the anamorph stand-spot check (rays cast down from the room's top) must
    not take it for one (the style gives it its own material, render queue 2450, which the paint baker skips).
    Collision is never here: the blocks' and walls' colliders stay; their greybox renderers are hidden."""
    level = R.level
    hx, hy, H = R.sx / 2, R.sy / 2, R.H
    ox, oy, oz = R.pos
    rel = lambda w: w - V((ox, oy, oz))
    lm, vx, occ = B["lm"], B["vx"], B["occ"]
    B["roof"] = roof = G.Buf("roof")
    B["roof_fx"] = rfx = G.Buf("roof_fx")
    Z = V((0, 0, 1))
    E = 0.005
    if not R.ceiling:
        raise ValueError(f"{R.id}: the cenotaph sphere is a closed room")
    RS = cfg.get("sphereRadius", min(hx, hy) - 0.25)
    C = V((0, 0, cfg.get("sphereCentre", H / 2)))
    if RS > min(hx, hy) - 0.05 or C.z - RS < -1e-6 or C.z + RS > H:
        raise ValueError(f"{R.id}: the sphere (r {RS}, centre {C.z}) must stay inside the cube")
    in_sphere = lambda p, r=RS: (V(p) - C).length < r

    def ubox(b):
        x0, x1, z0, z1, y0, y1 = b
        return V((x0, z0, y0)), V((x1, z1, y1))
    clears = [ubox(b) for b in cfg.get("clearBoxes", [])]
    for (lo, hi) in clears:
        if lo.x < -hx - 1e-6 or hi.x > hx + 1e-6 or lo.y < -hy - 1e-6 or hi.y > hy + 1e-6 or hi.z > H + 1e-6:
            raise ValueError(f"{R.id}: a clear box leaves the room: {tuple(lo)} {tuple(hi)}")
    in_clear = lambda p: any(_box_in(p, lo, hi) for (lo, hi) in clears)
    in_air = lambda p: (in_sphere(p) or in_clear(p)) and abs(p.x) < hx and abs(p.y) < hy and 0 < p.z < H

    # blocks: casters 3 cm proud (their greybox caster renderers stay and must be covered), the mirror's post too;
    # stone parts exact (the figure's paint lands on them, as on the greybox block)
    casters = [(rel(_u2b(c_["center"])) - _u2b(c_["size"]) / 2, rel(_u2b(c_["center"])) + _u2b(c_["size"]) / 2)
               for c_ in level.get("casters", []) if c_.get("roomId") == R.id]
    mirrors = [m_ for m_ in level.get("mirrors", []) if m_.get("roomId") == R.id]
    posts = set()
    for mm in mirrors:
        mc = rel(_u2b(mm["position"]))
        for f in R.fixtures:
            if f.get("type") != "Block":
                continue
            c_, sz = _u2b(f["center"]), _u2b(f["size"])
            if abs(c_.x - mc.x) < 0.05 and abs(c_.y - mc.y) < 0.05 and c_.z + sz.z / 2 <= mc.z + 0.05:
                posts.add(f["id"])
    stone_parts = set(cfg.get("stoneParts", []))
    blocks = []      # (id, lo, hi, kind)  kind: walk | caster | post | part
    keep = set(cfg.get("keepFixtures", []))      # left to the greybox / the style (e.g. the mirror's post, 2026-11-27)
    for f in R.fixtures:
        if f.get("type") != "Block" or f["id"] in keep:
            continue
        c_, sz = _u2b(f["center"]), _u2b(f["size"])
        lo, hi = c_ - sz / 2, c_ + sz / 2
        if f["id"] in stone_parts:
            kind = "part"
        elif any(all(min(hi[k], b[k]) - max(lo[k], a[k]) > 0.01 for k in range(3)) for (a, b) in casters):
            kind = "caster"
        elif f["id"] in posts:
            kind = "post"
        else:
            kind = "walk"
        if kind in ("caster", "post"):
            lo, hi = lo - V((0.03, 0.03, 0.0)), hi + V((0.03, 0.03, 0.03))
        blocks.append((f["id"], lo, hi, kind))
    for sid in stone_parts:
        if not any(b[0] == sid for b in blocks):
            raise ValueError(f"{R.id}: stoneParts names {sid}, which is not a Block of the room")
    solids = [(b[1], b[2]) for b in blocks]
    in_solid = lambda p: any(_box_in(p, lo, hi, -1e-7) for (lo, hi) in solids)

    # headroom check: every walkable top (and the light / shadow walks the level declares) plus the player's height
    # and a jump must be air, with the sphere's surface at least 0.35 m away (the camera's near plane, the capsule)
    head = cfg.get("headroom", 2.95)
    bad = []

    def check(p):
        if in_clear(p) or in_sphere(p, RS - 0.35) or in_solid(p):
            return
        bad.append(tuple(round(c, 2) for c in p))
    for (bid, lo, hi, kind) in blocks:
        if kind != "walk":
            continue
        for x in _steps(lo.x + 0.3, hi.x - 0.3, 0.5):
            for y in _steps(lo.y + 0.3, hi.y - 0.3, 0.5):
                if any(_box_in(V((x, y, hi.z + 0.05)), a, b) for (a, b) in solids):
                    continue        # under another block (the stair on the base)
                for dz in (0.05, 1.0, 2.0, head):
                    check(V((x, y, hi.z + dz)))
    for s_ in level.get("shadowSurfaces", []):
        if s_.get("roomId") != R.id:
            continue
        a = s_["area"]
        x0, x1, y0, y1 = a["xMin"] - ox, a["xMax"] - ox, a["zMin"] - oy, a["zMax"] - oy
        zs = s_["y"] - oz
        if s_.get("rule") == "Shadow":
            # the walk is the casters' shadows over the mirror's whole yaw range, plus the 0.34 m support radius
            pts = _shadow_walk(level, s_, R, rel, zs)
        else:
            pts = [(x, y) for x in _steps(x0 + 0.3, x1 - 0.3, 0.5) for y in _steps(y0 + 0.3, y1 - 0.3, 0.5)]
        for (x, y) in pts:
            if not (x0 <= x <= x1 and y0 <= y <= y1):
                continue
            for dz in (0.05, 1.0, 2.0, head):
                check(V((x, y, zs + dz)))
    if bad:
        raise ValueError(f"{R.id}: {len(bad)} walk / headroom points are neither in the sphere nor in a clear box, "
                         f"e.g. {bad[:6]}")

    # --- planar faces of the air's boundary
    def plane_rects(origin, U, W, n, off, boxes):
        """Boxes containing the plane's points moved off along n, as (u0, u1, w0, w1) on the face."""
        out = []
        q = origin + n * off
        ax = max(range(3), key=lambda k: abs(n[k]))
        for (lo, hi) in boxes:
            if not (lo[ax] < q[ax] < hi[ax]):
                continue
            a0, a1 = (lo - origin).dot(U), (hi - origin).dot(U)
            b0, b1 = (lo - origin).dot(W), (hi - origin).dot(W)
            out.append((min(a0, a1), max(a0, a1), min(b0, b1), max(b0, b1)))
        return out

    def plane_disk(origin, U, W, n, r):
        d = (C - origin).dot(n)
        if abs(d) >= r:
            return None
        return _Disk((C - origin).dot(U), (C - origin).dot(W), math.sqrt(r * r - d * d))

    def face(buf, origin, U, W, ulen, wlen, n, key, chart, kind, holes=(), uv_fn=None):
        """Draw the rectangle origin + U u + W w (n = the side it faces) where it bounds the air.
        kind "solid": a block's face (keep where the side it faces is air, no other block there);
        kind "clear": a clear box's face (n into the box; keep where the far side is neither sphere nor another box)."""
        origin, U, W, n = V(origin), V(U), V(W), V(n)
        if kind == "solid":
            labels = [("air", r) for r in plane_rects(origin, U, W, n, E, clears)]
            labels += [("solid", r) for r in plane_rects(origin, U, W, n, E, solids)]
            disk = plane_disk(origin, U, W, n, RS + SPHERE_SEAM)
        else:
            labels = [("other", r) for r in plane_rects(origin, U, W, n, -E, clears)]
            labels += [("solid", r) for r in plane_rects(origin, U, W, n, E, solids)]
            disk = plane_disk(origin, U, W, n, RS - SPHERE_SEAM)
        labels += [("hole", h) for h in holes]
        us, ws = {0.0, ulen}, {0.0, wlen}
        for (_, (a, b, c_, d)) in labels:
            us.update(x for x in (a, b) if 0 < x < ulen)
            ws.update(x for x in (c_, d) if 0 < x < wlen)
        us, ws = sorted(us), sorted(ws)
        drawn = 0
        for i in range(len(us) - 1):
            for j in range(len(ws) - 1):
                ua, ub, wa, wb = us[i], us[i + 1], ws[j], ws[j + 1]
                cu, cw = (ua + ub) / 2, (wa + wb) / 2
                tags = {t for (t, (a, b, c_, d)) in labels if a < cu < b and c_ < cw < d}
                if "hole" in tags or "solid" in tags:
                    continue
                if kind == "solid":
                    k_in, k_out = True, "air" in tags
                else:
                    k_in, k_out = False, "other" not in tags
                if k_in and k_out:
                    polys = [[(ua, wa), (ub, wa), (ub, wb), (ua, wb)]]
                elif not k_in and not k_out:
                    continue
                else:
                    polys = _disk_pieces(ua, ub, wa, wb, disk, k_in)
                for pl in polys:
                    pts = [origin + U * u + W * w for (u, w) in pl]
                    if _poly_area(pts) < 1e-5:
                        continue
                    G.planar(buf, pts, key, n, U, W, chart, uv_fn=uv_fn)
                    drawn += 1
        return drawn

    # --- the cube's walls and the soffits: the clear boxes' faces (bottoms stand on blocks: not drawn)
    door_holes = {w: R.door_holes(w) for w in ("North", "South", "East", "West")}
    walls_used = set()
    infill = []
    for bi, (lo, hi) in enumerate(clears):
        for k in range(3):
            for side in (-1, 1):
                if k == 2 and side < 0:
                    continue
                plane = (lo if side < 0 else hi)[k]
                n = V((0, 0, 0))
                n[k] = -side                     # into the box
                a_, b_ = [j for j in range(3) if j != k]
                U = V((0, 0, 0))
                U[a_] = 1.0
                W = V((0, 0, 0))
                W[b_] = 1.0
                origin = V((0, 0, 0))
                origin[k] = plane
                origin[a_], origin[b_] = lo[a_], lo[b_]
                ulen, wlen = hi[a_] - lo[a_], hi[b_] - lo[b_]
                holes = []
                wall = None
                if k == 0 and abs(abs(plane) - hx) < 1e-6:
                    wall = "East" if plane > 0 else "West"
                elif k == 1 and abs(abs(plane) - hy) < 1e-6:
                    wall = "North" if plane > 0 else "South"
                if wall:
                    walls_used.add(wall)
                    wo, wU, wN, wL = R.wall_frame(wall)
                    # wall frame u (from the wall's -U end) -> this face's u (along +axis a_ from lo)
                    for (u0, u1, v0, v1, d) in door_holes[wall]:
                        x0, x1 = (wo + wU * u0)[a_], (wo + wU * u1)[a_]
                        holes.append((min(x0, x1) - lo[a_], max(x0, x1) - lo[a_], v0 - lo.z, v1 - lo.z))
                    for (b0, b1, c0, c1) in bed_rects([h for h in door_holes[wall] if not h[4].get("concealed")], hi.z - 0.01):
                        x0, x1 = (wo + wU * b0)[a_], (wo + wU * b1)[a_]
                        holes.append((min(x0, x1) - lo[a_], max(x0, x1) - lo[a_], c0 - lo.z, c1 - lo.z))
                key = "ceiling" if k == 2 else "wall"
                buf = roof if k == 2 else lm
                face(buf, origin, U, W, ulen, wlen, n, key, ("clear", bi, k, side), "clear", holes)
                if wall:
                    for (u0, u1, v0, v1, d) in door_holes[wall]:
                        if not d.get("concealed"):
                            continue
                        x0, x1 = (wo + wU * u0)[a_], (wo + wU * u1)[a_]
                        if (min(x0, x1) < lo[a_] - 1e-6 or max(x0, x1) > hi[a_] + 1e-6 or v0 < lo.z - 1e-6 or v1 > hi.z + 1e-6
                                or any(s_[0] == d["socketId"] for s_ in infill)):
                            continue
                        a = len(lm.faces)
                        pts = [origin + U * (min(x0, x1) - lo[a_]) + W * (v0 - lo.z), origin + U * (max(x0, x1) - lo[a_]) + W * (v0 - lo.z),
                               origin + U * (max(x0, x1) - lo[a_]) + W * (v1 - lo.z), origin + U * (min(x0, x1) - lo[a_]) + W * (v1 - lo.z)]
                        G.planar(lm, pts, "wall", n, U, W, ("clear", bi, k, side))
                        infill.append((d["socketId"], a, len(lm.faces)))
    for d in R.doors:
        if d["wall"] not in walls_used and d["wall"] != "Ceiling":
            raise ValueError(f"{R.id}: door {d['socketId']} is on the {d['wall']} wall, which no clear box opens")
    B["infills"] = infill
    for wall in walls_used:
        wo, wU, wN, wL = R.wall_frame(wall)
        holes = door_holes[wall]
        door_reveals_and_closets(B, R, wall, wo, wU, wN, holes)
        top = min(hi.z for (lo, hi) in clears if any(_box_in(wo + wU * ((h[0] + h[1]) / 2) + Z * (h[2] + 0.1) - wN * 0.1, lo, hi)
                                                       for h in holes)) if holes else H
        door_niche(B, R, wall, wo, wU, wN, [h for h in holes if not h[4].get("concealed")], top - 0.01)

    # --- the blocks' faces (walks, piers, post): light-mapped; tops of walks paved, faces into the pits dark
    span = P.HALL_FLOOR_SPAN
    rings_uv = lambda p_: (p_.x / span + 0.5, p_.y / span + 0.5)
    hidden = []
    for bi, (bid, lo, hi, kind) in enumerate(blocks):
        if kind == "part":
            continue
        is_stair = (hi - lo).y < 0.6 or (hi - lo).x < 0.6
        central = kind == "walk" and lo.x < 0 < hi.x and lo.y < 0 < hi.y and lo.z < 0.01
        if bid == cfg.get("sarcophagus"):
            continue            # its own dressed model below
        top_key = ("hall_floor" if central else ("tread" if is_stair else ("coping" if kind == "caster" else
                   ("tread" if kind == "post" else "bank_floor"))))
        side_key = "riser" if is_stair else ("plinth" if kind in ("caster", "post") else "pit")
        if bid in cfg.get("paleBlocks", ()):
            # C5M look pass (N5 by day): the star disc read as a black board hanging over the stair; it is a pale
            # honed canopy stone like the crown (the night look keeps the dark stone: its own entry)
            top_key, side_key = "coping", "crown"
        uvf = rings_uv if top_key == "hall_floor" else None
        sz = hi - lo
        # top
        face(lm, V((lo.x, lo.y, hi.z)), (1, 0, 0), (0, 1, 0), sz.x, sz.y, (0, 0, 1), top_key, ("top", bid), "solid", uv_fn=uvf)
        # bottom (the lintel-like spans only: blocks off the floor)
        if lo.z > 0.01:
            face(lm, V((lo.x, lo.y, lo.z)), (1, 0, 0), (0, 1, 0), sz.x, sz.y, (0, 0, -1), side_key, ("bot", bid), "solid")
        for axis in (0, 1):
            for side in (-1, 1):
                plane = (lo if side < 0 else hi)[axis]
                lim = hx if axis == 0 else hy
                if abs(abs(plane) - lim) < 0.04 and plane * side > 0:
                    continue                  # against a wall
                n = V((side, 0, 0)) if axis == 0 else V((0, side, 0))
                U = V((0, 1, 0)) if axis == 0 else V((1, 0, 0))
                o_ = V((plane, lo.y, lo.z)) if axis == 0 else V((lo.x, plane, lo.z))
                ulen = sz.y if axis == 0 else sz.x
                # the part below the walkway - 1 m reads as the pit's coursed wall
                key = side_key
                face(lm, o_, U, Z, ulen, sz.z, n, key, ("side", bid, axis, side), "solid")
        hidden.append(bid)

    # the sarcophagus (a caster): plinth, body with a sunk panel band, a moulded lid; 3 cm proud of the gameplay box
    for (bid, lo, hi, kind) in blocks:
        if bid != cfg.get("sarcophagus"):
            continue
        x0, y0, z0 = lo
        x1, y1, z1 = hi
        _vbox(vx, V((x0 - 0.06, y0 - 0.06, z0)), V((x1 + 0.06, y1 + 0.06, z0 + 0.32)), "darkstone", skip=("-z",))
        _vbox(vx, V((x0, y0, z0 + 0.32)), V((x1, y1, z1 - 0.42)), "entab", skip=("-z", "+z"))
        _vbox(vx, V((x0 - 0.02, y0 - 0.02, z1 - 0.95)), V((x1 + 0.02, y1 + 0.02, z1 - 0.80)), "band", skip=("-z",))
        _vbox(vx, V((x0 - 0.08, y0 - 0.08, z1 - 0.42)), V((x1 + 0.08, y1 + 0.08, z1 - 0.12)), "cornice", skip=())
        _vbox(vx, V((x0 + 0.05, y0 + 0.05, z1 - 0.12)), V((x1 - 0.05, y1 - 0.05, z1)), "cornice", skip=("-z",))
        hidden.append(bid)

    # the stone parts (the figure's lintel and cornice): exact boxes, each its own Stone_<id> part
    for (bid, lo, hi, kind) in blocks:
        if kind != "part":
            continue
        first = len(vx.faces)
        key = "entab" if (hi - lo).z > 0.4 else "cornice"
        _vbox(vx, lo, hi, key, skip=(), step=0.5)
        B.setdefault("fixture_parts", []).append((bid, first, len(vx.faces)))

    # --- the sphere: light-mapped latitude rings of ashlar (two courses a ring), cut by the clear boxes; the lower half
    # in the shell (pit stone below the walks), the upper half in the roof
    NS = cfg.get("segments", 128)
    NR = cfg.get("sphereRings", max(8, round(math.pi * RS / 1.2)))
    ring_h = math.pi * RS / NR
    t_u = P.tile("sphere")[0]
    sun = (level.get("sun", {}) or {}).get("direction") or {"x": -0.05, "y": -1.0, "z": 0.18}
    sun = _u2b(sun).normalized()
    up = -sun
    phi = lambda j: -math.pi / 2 + math.pi * j / NR
    sp = lambda j, i: C + RS * V((math.cos(phi(j)) * math.cos(2 * math.pi * i / NS),
                                  math.cos(phi(j)) * math.sin(2 * math.pi * i / NS), math.sin(phi(j))))
    # the oculus: an n x n block of cells round the point where the ray from the mirror toward the sun leaves the sphere
    report, portals = {}, []
    hole = set()
    hit_ij = None
    night = bool(cfg.get("night"))

    def sphere_aperture(upd, na):
        """(hit, (j0, i0, na), cells): the n x n cells round where the ray from the mirror along upd leaves the sphere."""
        mc = rel(_u2b(mirrors[0]["position"]))
        d0 = mc - C
        qb_ = 2 * d0.dot(upd)
        qc_ = d0.dot(d0) - RS * RS
        t_ = (-qb_ + math.sqrt(max(0.0, qb_ * qb_ - 4 * qc_))) / 2
        hit_ = mc + upd * t_
        hp_ = math.asin(max(-1.0, min(1.0, (hit_.z - C.z) / RS)))
        ht_ = math.atan2(hit_.y, hit_.x) % (2 * math.pi)
        j0_ = int(round((hp_ + math.pi / 2) / (math.pi / NR) - na / 2))
        i0_ = int(round(ht_ / (2 * math.pi / NS) - na / 2)) % NS
        return hit_, hp_, (j0_, i0_, na), {(j0_ + a, (i0_ + b) % NS) for a in range(na) for b in range(na)}

    moon_ij = None
    if mirrors:
        na = cfg.get("apertureCells", 3)
        hit, hp, hit_ij, hole = sphere_aperture(up, na)
        j0, i0 = hit_ij[0], hit_ij[1]
        report["sunAperture"] = dict(row=j0, column=i0, cells=na, phi=round(math.degrees(hp), 2),
                                     hit=[round(hit.x, 3), round(hit.z, 3), round(hit.y, 3)])
        if night and cfg.get("sun"):
            # C5M night (N5): the moon window, an art-only opening where the moonlight on its way to the mirror crosses
            # the sphere (Level_C5_Night §2.2 4: the gameplay moon is not occluded; the window makes it read)
            mt = cfg["sun"]
            mup = -V((mt["x"], mt["z"], mt["y"])).normalized()
            mhit, mhp, moon_ij, mcells = sphere_aperture(mup, cfg.get("moonWindowCells", 3))
            if mcells & hole:
                raise ValueError(f"{R.id}: the moon window overlaps the sun oculus")
            hole |= mcells
            report["moonWindow"] = dict(row=moon_ij[0], column=moon_ij[1], cells=moon_ij[2],
                                        phi=round(math.degrees(mhp), 2),
                                        hit=[round(mhit.x, 3), round(mhit.z, 3), round(mhit.y, 3)])
    bores = bored_stars(cfg, level, R, rel, C, RS, in_clear, in_solid,
                        [(hit - C).normalized()] if hit_ij else [], [(mhit - C).normalized()] if moon_ij else [])
    report["boredStars"] = len(bores)
    crown_rows = int(cfg.get("crown", 0))
    if crown_rows and any(j >= NR - crown_rows for (j, _) in hole):
        raise ValueError(f"{R.id}: the crown meets an opening")
    cut = 0
    lower = upper = 0
    for j in range(NR - crown_rows):
        pm = (phi(j) + phi(j + 1)) / 2
        rm = RS * math.cos(pm)
        n_rep = max(1, round(2 * math.pi * rm / t_u))
        per_chart = max(1, int(12.0 / max(rm * 2 * math.pi / NS, 1e-3)))
        for i in range(NS):
            if (j, i) in hole:
                continue
            q = [sp(j, i), sp(j, i + 1), sp(j + 1, i + 1), sp(j + 1, i)]
            if all(in_solid(p_ + (C - p_).normalized() * 0.02) for p_ in q):
                continue
            pieces = [q]
            for (lo, hi) in clears:
                nxt = []
                for pc in pieces:
                    nxt += _minus_box(pc, lo, hi)
                pieces = nxt
                if not pieces:
                    break
            for (bc, ba, planes, br) in bores:
                if (bc - sum(q, V()) / 4).length > br + 1.5:
                    continue
                nxt = []
                for pc in pieces:
                    rest = pc
                    for (m_, d_m) in planes:
                        out_ = _clip_half(rest, -m_, -d_m)
                        if out_:
                            nxt.append(out_)
                        rest = _clip_half(rest, m_, d_m)
                        if not rest:
                            break
                pieces = nxt
            if len(pieces) != 1 or len(pieces[0]) != 4:
                cut += 1
            cz_ = sum((p_.z for p_ in q), 0.0) / 4
            buf = roof if cz_ >= C.z else lm
            key = "pit" if cz_ < cfg.get("pitTop", 11.0) else "sphere"
            th0 = 2 * math.pi * i / NS
            for pc in pieces:
                if _poly_area(pc) < 1e-5:
                    continue
                uv, luv = [], []
                for p_ in pc:
                    d_ = p_ - C
                    th = th0 + ((math.atan2(d_.y, d_.x) - th0 + math.pi) % (2 * math.pi) - math.pi)
                    ph = math.asin(max(-1.0, min(1.0, d_.z / max(d_.length, 1e-9))))
                    uv.append((th / (2 * math.pi) * n_rep, (ph + math.pi / 2) * RS / (2 * ring_h)))
                    luv.append((th * rm, (ph - phi(j)) * RS))
                buf.poly(pc, key, uv, C - sum(pc, V()) / len(pc), P.BAKED, ("sph", j, i // per_chart), luv)
                if buf is roof:
                    upper += 1
                else:
                    lower += 1
    for (bc, ba, planes, br) in bores:
        draw_bore(vx, rfx, bc, ba, br, C, RS, cfg["boredStars"])
    if crown_rows:
        sphere_crown(roof, vx, C, RS, phi(NR - crown_rows), NS)
        report["crown"] = crown_rows
    # the oculus' throat (along the sun) and its sky; at night the moon window's too (shorter: it opens low on the
    # south, toward the cube's wall)
    apertures_ = []
    if hit_ij:
        apertures_.append((hit_ij, up, cfg.get("oculusThroat", 2.0), "sun"))
    if moon_ij:
        apertures_.append((moon_ij, mup, cfg.get("moonWindowThroat", 0.6), "moon"))
    for (ap_ij, upd, THROAT, which) in apertures_:
        j0, i0, na = ap_ij
        up_ = upd
        O = [sp(j0, i0), sp(j0, i0 + na), sp(j0 + na, i0 + na), sp(j0 + na, i0)]
        cc = sum(O, V()) / 4
        zt = max(p_.z for p_ in O) + THROAT
        T = [p_ + up_ * ((zt - p_.z) / up_.z) for p_ in O]
        for k in range(4):
            p_, q_ = O[k], O[(k + 1) % 4]
            inward = (cc - (p_ + q_) / 2).normalized()
            Uq = (q_ - p_).normalized()
            Wq = (T[k] - p_) - Uq * (T[k] - p_).dot(Uq)
            G.planar(roof, [p_, q_, T[(k + 1) % 4], T[k]], ("darkstone" if night else "entab"), inward, Uq, Wq.normalized(), ("throat", which, k))
        bil = lambda u, w: (T[0].lerp(T[1], u)).lerp(T[3].lerp(T[2], u), w)
        n_g = 6
        for gi in range(n_g):
            for gj in range(n_g):
                u0, u1, w0, w1 = gi / n_g, (gi + 1) / n_g, gj / n_g, (gj + 1) / n_g
                if which == "moon":
                    # the low moon window: the court's night gradient (darker than night_sky, which read as a plaque)
                    key = f"nsky_g{cfg.get('moonWindowSky', 6) + gj}"
                elif night:
                    # the oculus at night: the deep end of the same gradient (night_sky read as a grey plaque)
                    key = f"nsky_g{cfg.get('oculusNightSky', 20) + gj}"
                else:
                    key = "sky_hi" if (gi + gj) > n_g else "sky"
                rfx.poly([bil(u0, w0), bil(u1, w0), bil(u1, w1), bil(u0, w1)], key, [(0, 0)] * 4, -up_, P.UNLIT)
        if night and which == "sun":
            # a few real star quads on the oculus' plate (the screen-space aperture stars alone were lost at this depth)
            import random as _rnd
            srng_ = _rnd.Random(cfg.get("starSeed", 5) + 29)
            for _ in range(int(cfg.get("oculusStars", 14))):
                p_s = bil(0.06 + 0.88 * srng_.random(), 0.06 + 0.88 * srng_.random()) - up_ * 0.03
                e_ = 0.025 + 0.035 * srng_.random() ** 2
                ca_, cb_ = (T[1] - T[0]).normalized(), (T[3] - T[0]).normalized()
                rfx.poly([p_s + (ca_ * a + cb_ * b) * e_ for (a, b) in ((-1, -1), (1, -1), (1, 1), (-1, 1))],
                         "star", [(0, 0)] * 4, -up_, P.EMISSIVE)
        if which == "moon":
            # the moon itself in the window, and a few stars round it: drawn on the (level) sky plate but projected along
            # the moonlight, so the disc is round as seen from the mirror / along the window's axis
            import random as _rnd
            onto = lambda p_: p_ + up_ * ((zt - p_.z) / up_.z) - up_ * 0.03
            t1_ = up_.orthogonal().normalized()
            t2_ = up_.cross(t1_).normalized()
            tcen_ = onto(sum(T, V()) / 4 - up_ * 0.5)
            rm_ = min((O[1] - O[0]).length, (O[3] - O[0]).length) * cfg.get("moonWindowDisc", 0.16)
            disc_ = [onto(tcen_ + (t1_ * math.cos(2 * math.pi * k / 24) + t2_ * math.sin(2 * math.pi * k / 24)) * rm_)
                     for k in range(24)]
            rfx.poly(disc_, "moon", [(0, 0)] * 24, -up_, P.EMISSIVE)
            srng_ = _rnd.Random(cfg.get("starSeed", 5) + 17)
            n_ms = 0
            for _ in range(200):
                if n_ms >= cfg.get("moonWindowStars", 9):
                    break
                p_s = onto(bil(0.08 + 0.84 * srng_.random(), 0.08 + 0.84 * srng_.random()))
                if (p_s - tcen_).length < rm_ * 2.2:
                    continue
                e_ = 0.02 + 0.025 * srng_.random() ** 2
                rfx.poly([onto(p_s + (t1_ * a + t2_ * b) * e_) for (a, b) in ((-1, -1), (1, -1), (1, 1), (-1, 1))],
                         "star", [(0, 0)] * 4, -up_, P.EMISSIVE)
                n_ms += 1
            report["moonWindowDisc"] = dict(radius=round(rm_, 3), stars=n_ms)
        elif night:
            # a few stars just inside the night sky of the opening (build_stars' format, in the roof's frame)
            import random as _rnd
            rr_ = _rnd.Random(cfg.get("starSeed", 5) * 31 + len(apertures_) + j0)
            sky_stars_ = B.setdefault("aperture_stars", [])
            for _ in range(int(cfg.get("apertureStars", 24))):
                q_ = bil(0.1 + 0.8 * rr_.random(), 0.1 + 0.8 * rr_.random()) - up_ * 0.03
                m_ = 0.5 + 3.5 * rr_.random() ** 0.6
                sky_stars_.append((tuple(q_), 10 ** (-0.4 * m_), (0.9, 0.93, 1.0), rr_.random(), 0, -1.0))
        mid = (sum(O, V()) + sum(T, V())) / 8
        half = min((O[1] - O[0]).length, (O[3] - O[0]).length) / 2
        if which == "sun":
            report["shaft"] = dict(x=round(mid.x, 3), y=round(mid.z, 3), z=round(mid.y, 3), half=round(half, 3))
        else:
            report["moonShaft"] = dict(x=round(mid.x, 3), y=round(mid.z, 3), z=round(mid.y, 3), half=round(half, 3))
        tc = sum(T, V()) / 4
        portals.append(dict(pos=tuple(tc + up_ * 0.05), size=2 * half, shape="SQUARE", dir=tuple(-up_)))
        # the throat's outside: a bake-only sleeve so no sky leaks round it
        for k in range(4):
            p_, q_ = O[k], O[(k + 1) % 4]
            out_ = ((p_ + q_) / 2 - cc).normalized()
            occ.poly([p_ + out_ * 0.3, q_ + out_ * 0.3, T[(k + 1) % 4] + out_ * 0.3, T[k] + out_ * 0.3], "band", [(0, 0)] * 4, out_, P.VERTEX)

    # --- star holes: small emissive squares on the upper sphere (in the roof), none near the oculus, none near the
    # figure F_N's door outline seen from its eye (they must neither complete nor fake it), none in a clear box
    import random
    rng = random.Random(cfg.get("starSeed", 5))
    cones = []
    for fg in level.get("figures", []):
        eye = rel(_u2b(fg["eye"]))
        if not (abs(eye.x) < hx and abs(eye.y) < hy and 0 < eye.z < H):
            continue
        look = rel(_u2b(fg["lookAt"]))
        cones.append((eye, (look - eye).normalized()))
    cone = math.cos(math.radians(cfg.get("starCone", 16.0)))
    n_star = cfg.get("starCount", 420)
    s_lo, s_hi = cfg.get("starSize", [0.05, 0.13])
    stars = tries = 0
    oc_dir = (hit - C).normalized() if hit_ij else None
    while stars < n_star and tries < n_star * 40:
        tries += 1
        z_ = rng.uniform(-0.1, 1.0)              # uniform on the sphere's area above a little below the equator
        a_ = rng.uniform(0, 2 * math.pi)
        r_ = math.sqrt(max(0.0, 1 - z_ * z_))
        d_ = V((r_ * math.cos(a_), r_ * math.sin(a_), z_))
        p_ = C + d_ * (RS - 0.012)
        if in_clear(p_ + d_ * 0.05) or in_solid(p_):
            continue
        if oc_dir is not None and d_.dot(oc_dir) > math.cos(math.radians(9.0)):
            continue
        if moon_ij and d_.dot((mhit - C).normalized()) > math.cos(math.radians(9.0)):
            continue
        if any((p_ - e).normalized().dot(v) > cone for (e, v) in cones):
            continue
        s_ = s_lo + (s_hi - s_lo) * rng.random() ** 3
        t1 = d_.orthogonal().normalized()
        t2 = d_.cross(t1).normalized()
        sq = [p_ + (t1 * a + t2 * b) * s_ / 2 for (a, b) in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        rfx.poly(sq, "star", [(0, 0)] * 4, -d_, P.EMISSIVE)
        stars += 1

    # C5M look pass (2026-11-29, user: "walking to the crank you see a lit lid, then the star holes bending over it"):
    # cfg starArc {"from": [x, y, z], "to": [x, y, z] (Unity room-local points the arc starts / ends toward, seen from
    # the sphere's centre), "count", "size": [lo, hi], "jitter": degrees}: a band of star holes along the great circle
    # from above the sarcophagus over toward the entrance (same exclusions as the field above)
    arc = cfg.get("starArc")
    if arc:
        arng = random.Random(cfg.get("starSeed", 5) + 17)
        d0 = (V((arc["from"][0], arc["from"][2], arc["from"][1])) - C).normalized()
        d1 = (V((arc["to"][0], arc["to"][2], arc["to"][1])) - C).normalized()
        a_lo, a_hi = arc.get("size", [0.07, 0.15])
        jit = math.radians(arc.get("jitter", 2.5))
        n_arc = arc.get("count", 60)
        om = math.acos(max(-1.0, min(1.0, d0.dot(d1))))
        placed = 0
        for k in range(n_arc * 3):
            if placed >= n_arc:
                break
            t = (k + arng.random()) / (n_arc * 3)
            d_ = (d0 * math.sin((1 - t) * om) + d1 * math.sin(t * om)) / max(math.sin(om), 1e-6)
            t1 = d_.orthogonal().normalized()
            t2 = d_.cross(t1).normalized()
            d_ = (d_ + t1 * arng.gauss(0, jit) + t2 * arng.gauss(0, jit)).normalized()
            if arng.random() > 0.4:
                continue
            p_ = C + d_ * (RS - 0.012)
            if in_clear(p_ + d_ * 0.05) or in_solid(p_):
                continue
            if oc_dir is not None and d_.dot(oc_dir) > math.cos(math.radians(9.0)):
                continue
            if moon_ij and d_.dot((mhit - C).normalized()) > math.cos(math.radians(9.0)):
                continue
            if any((p_ - e).normalized().dot(v) > cone for (e, v) in cones):
                continue
            s_ = a_lo + (a_hi - a_lo) * arng.random() ** 2
            t1 = d_.orthogonal().normalized()
            t2 = d_.cross(t1).normalized()
            sq = [p_ + (t1 * a + t2 * b) * s_ / 2 for (a, b) in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
            rfx.poly(sq, "star", [(0, 0)] * 4, -d_, P.EMISSIVE)
            placed += 1
        report["starArc"] = placed

    # C5M look pass: cfg discGlow {"block": id, "ring": m, "count", "size", "rim": m}: the night's brightest point, the
    # star disc the last bridge climbs to: a ring of star points under it and a thin glowing rim round its top (flush
    # emissive, 3 mm off its faces; the block's collider is the level's)
    dg = cfg.get("discGlow")
    if dg:
        for (bid, lo, hi, kind) in blocks:
            if bid != dg["block"]:
                continue
            c_ = (lo + hi) / 2
            n_d, rr, sz = dg.get("count", 24), dg.get("ring", 1.1), dg.get("size", 0.08)
            for k in range(n_d):
                a = 2 * math.pi * k / n_d
                q = V((c_.x + rr * math.cos(a), c_.y + rr * math.sin(a), lo.z - 0.003))
                h_ = sz / 2 * (1.0 if k % 3 else 1.6)
                B["fx"].poly([q + V((-h_, -h_, 0)), q + V((-h_, h_, 0)), q + V((h_, h_, 0)), q + V((h_, -h_, 0))],
                             "star", [(0, 0)] * 4, (0, 0, -1), P.EMISSIVE)
            rim = dg.get("rim", 0.0)
            if rim > 0:
                z_ = hi.z + 0.003
                for (a0, a1, b0, b1) in ((lo.x, hi.x, lo.y, lo.y + rim), (lo.x, hi.x, hi.y - rim, hi.y),
                                         (lo.x, lo.x + rim, lo.y + rim, hi.y - rim), (hi.x - rim, hi.x, lo.y + rim, hi.y - rim)):
                    B["fx"].poly([V((a0, b0, z_)), V((a1, b0, z_)), V((a1, b1, z_)), V((a0, b1, z_))], "star",
                                 [(0, 0)] * 4, (0, 0, 1), P.EMISSIVE)
            report["discGlow"] = dg["block"]

    sc = cfg.get("starChart")
    if sc:
        (lo, hi), = [(lo, hi) for (bid, lo, hi, kind) in blocks if bid == sc["block"]]
        report["starChart"] = star_chart(vx, lo, hi, sc)

    # bake-only stand-ins for the run-time props: the mirror and its crank
    for mm in mirrors:
        m_ = rel(_u2b(mm["position"]))
        G.box(occ, V((m_.x, m_.y, m_.z)), V((2.4, 0.5, 2.4)), "band", mode=P.VERTEX)
        for k_ in mm.get("cranks", []):
            kp = rel(_u2b(k_["position"]))
            G.box(occ, V((kp.x, kp.y, kp.z + 0.68)), V((0.8, 0.8, 1.36)), "band", mode=P.VERTEX)

    # light: the sun through the oculus only (+ the sky in it); a faint cool glow up the shell from the walks so the
    # sphere reads in the dark; a small warm lamp in front of each open door
    lights = []
    if cfg.get("fillPower", 0.0) > 0:
        fp = cfg.get("fillPos", [0.0, -10.5, 12.5])            # room-local Unity (x, z, y)
        lights.append(dict(kind="area", pos=(fp[0], fp[1], fp[2]), dir=(0, 0, 1), size=cfg.get("fillSize", 12.0),
                           power=cfg["fillPower"], colour=_col(cfg, "fillColour", (0.80, 0.84, 0.95))))
    if cfg.get("bouncePower", 0.0) > 0:
        lights.append(dict(kind="area", pos=(0, 0, C.z + RS * 0.6), dir=(0, 0, -1), size=cfg.get("bounceSize", 14.0),
                           power=cfg["bouncePower"], colour=_col(cfg, "bounceColour", (1.0, 0.90, 0.78))))
    for (sock, c_, n) in R.openings():
        c_, n = V(c_), V(n)
        d = next(d for d in R.doors if d["socketId"] == sock)
        if abs(n.z) > 0.5 or d.get("concealed"):
            continue
        lights.append(dict(kind="area", pos=tuple(c_ + n * 1.0 + Z * 1.5), dir=(0, 0, -1), size=0.9,
                           power=cfg.get("doorLamps", {}).get(sock, cfg.get("doorLampPower", 25.0)),
                           colour=_col(cfg, "lampColour", (1.0, 0.74, 0.46))))
    # lamps under the corner walks' soffits (the gallery to the concealed exit, the landing's ends): room-local Unity
    # [x, z, y, power], small warm squares facing down
    for (lx, lz, ly, lp) in cfg.get("walkLamps", []):
        lights.append(dict(kind="area", pos=(lx, lz, ly), dir=(0, 0, -1), size=cfg.get("walkLampSize", 1.2), power=lp,
                           colour=_col(cfg, "lampColour", (1.0, 0.74, 0.46))))
    report.update(stars=stars, sphere=dict(radius=round(RS, 3), centre=round(C.z, 3), rings=NR, segments=NS,
                                           cellsCut=cut, lowerFaces=lower, upperFaces=upper),
                  clearBoxes=len(clears), stoneFixtures=len(hidden), stoneParts=sorted(stone_parts),
                  pit=dict(compiled=True, bottom=round(C.z - RS, 3), surface=cfg.get("pitSurface", 12.0)),
                  infills=[i[0] for i in infill])
    rig = dict(lights=lights, sky=True, sun=True, report=report, realtime_sun=cfg.get("realtimeSun", True),
               portals=portals, hidden_fixtures=hidden, hidden_parts=[])
    if B.get("aperture_stars"):
        rig["stars"] = B["aperture_stars"]
    if night:
        report["night"] = True
        for k in ("sunColour", "skyColour"):
            if cfg.get(k):
                rig[k] = tuple(cfg[k])
    return rig


def _shadow_walk(level, surf, R, rel, zs, support=0.34):
    """Sample points (x, y Blender, room-local) of every caster shadow a Shadow-rule surface can show over its mirror's
    yaw range (2 degree steps; ShadowBridgeMath: n = (cos t sin y, sin t, cos t cos y), light = d - 2 (d.n) n)."""
    m = next((m_ for m_ in level.get("mirrors", []) if m_["id"] == surf.get("mirror")), None)
    if m is None:
        return []
    sd = (level.get("sun", {}) or {}).get("direction") or {"x": -0.05, "y": -1.0, "z": 0.18}
    d = V((sd["x"], sd["y"], sd["z"])).normalized()
    yr = m.get("yawRange") or [min(m.get("yawSteps", [0])), max(m.get("yawSteps", [0]))]
    t = math.radians(m.get("tilt", 0.0))
    out = []
    casters = [c_ for c_ in level.get("casters", []) if c_.get("roomId") == surf["roomId"]]
    yaw = yr[0]
    while yaw <= yr[1] + 1e-6:
        y_ = math.radians(yaw)
        n = V((math.cos(t) * math.sin(y_), math.sin(t), math.cos(t) * math.cos(y_)))
        L = (d - n * (2 * d.dot(n))).normalized()          # Unity axes
        yaw += 2.0
        if L.y > -0.05:
            continue
        for c_ in casters:
            c0 = rel(_u2b(c_["center"]))
            sz = _u2b(c_["size"])
            top = c0.z + sz.z / 2
            if top <= zs:
                continue
            k = (top - zs) / -L.y
            for u in _steps(c0.x - sz.x / 2, c0.x + sz.x / 2, 0.5):
                for v in _steps(c0.y - sz.y / 2, c0.y + sz.y / 2, 0.5):
                    for s in _steps(0.0, 1.0, 0.04):
                        px, py = u + L.x * k * s, v + L.z * k * s
                        for (dx, dy) in ((0, 0), (support, 0), (-support, 0), (0, support), (0, -support)):
                            out.append((px + dx, py + dy))
    return out


def _steps(a, b, step):
    if b < a:
        return [(a + b) / 2]
    n = max(1, int(math.ceil((b - a) / step)))
    return [a + (b - a) * k / n for k in range(n + 1)]


def _vbox(vx, lo, hi, key, skip=(), step=VX_STEP):
    """A vertex-lit box lo..hi (Blender axes), faces cut into cells <= step; skip: "+x", "-x", "+y", "-y", "+z", "-z"."""
    x0, y0, z0 = lo
    x1, y1, z1 = hi
    F = {"+z": ([V((x0, y0, z1)), V((x1, y0, z1)), V((x1, y1, z1)), V((x0, y1, z1))], (0, 0, 1)),
         "-z": ([V((x0, y0, z0)), V((x0, y1, z0)), V((x1, y1, z0)), V((x1, y0, z0))], (0, 0, -1)),
         "+x": ([V((x1, y0, z0)), V((x1, y1, z0)), V((x1, y1, z1)), V((x1, y0, z1))], (1, 0, 0)),
         "-x": ([V((x0, y1, z0)), V((x0, y0, z0)), V((x0, y0, z1)), V((x0, y1, z1))], (-1, 0, 0)),
         "+y": ([V((x1, y1, z0)), V((x0, y1, z0)), V((x0, y1, z1)), V((x1, y1, z1))], (0, 1, 0)),
         "-y": ([V((x0, y0, z0)), V((x1, y0, z0)), V((x1, y0, z1)), V((x0, y0, z1))], (0, -1, 0))}
    for k_, (pts, n) in F.items():
        if k_ in skip:
            continue
        _vq(vx, pts, key, n, step=step)


FORMS = {"domeHall": dome_hall, "box": box_room, "vaultGallery": box_room, "approachCourt": approach_court, "libraryHall": library_hall, "pitHall": pit_hall, "domeMoat": dome_moat, "cryptHall": crypt_hall,
         "cenotaphSphere": cenotaph_sphere}
# C5M: the forms that cut ceiling hatches (any other form refuses a room with one)
HATCH_FORMS = {"cryptHall"}
