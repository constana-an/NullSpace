"""C5M look pass 2 (2026-11-29, c5-look2): data-driven additions to a compiled Boullee room, read from the room's
BoulleeRooms.json entry, applied by compile_boullee_room.py right after the room's form (any form). Everything here is
vertex-lit stone in the shell ("vx", baked with the room's own lights) or an extra baked light; nothing is a collider and
nothing leaves the room box.

Entry keys (coordinates are Unity room-local: x east, y up, z north; converted to Blender axes here):
  "look2": [part, ...]
     {"type": "lintel", "door": "<socketId>", "motif": "books" | "squares" | "slit", "y0": 3.55, "w": 2.4, "h": 0.86}
         a carved stone tablet on the door's wall above it (N1-N3: each locked door names the wing that opens it);
         the tablet's face rectangle goes to report.look2 (Rendering/BoulleeLightWash lights it when the lock latches)
     {"type": "box", "id": "...", "lo": [x, y, z], "hi": [x, y, z], "key": "coping", "skip": ["-y", ...], "chamfer": 0.0}
         a dressed stone box (S1's moonlit coping); "chamfer" bevels its top front arrises (+ the "front" face named by
         "front": "+z" etc.)
     {"type": "lattice", "id": "...", "wall": "West", "u": [u0, u1], "v": [v0, v1], "cells": [nu, nv], "bar": 0.06,
      "depth": 0.09}  dark oak joinery set in the wall face (W1: the library's woodwork seen before the library); u is
         measured along the wall's offset axis from its centre (as door offsets), v up from the floor
     {"type": "floorMarks", "id": "...", "lines": [[x0, z0, x1, z1], ...], "width": 0.05, "key": "worn"}
         worn scrape lines 2 mm over the floor (D3: where the tomb stone was dragged into the passage)
     {"type": "dial", "id": "...", "wall": "South", "centre": [u, v], "radii": [...], "deg": [a0, a1], "width": 0.024,
      "ticks": [r0, r1, stepDeg], "lit": index}  shallow carved arcs round a wall plate (W4: the sensor as a dial);
         arc "lit" goes to report.look2 (lit when the sensor latches)
     {"type": "wash", "id": "...", "door": "<socketId>"}  only a report entry: the door surround's rectangle for a
         run-time wash (W4: the side door lights when the light lands)
  "look2Lights": [{"pos": [x, y, z], "dir": [x, y, z], "size": 0.6, "size_y": 0.1 (rect), "power": 20,
                   "colour": [r, g, b]}, ...]   extra baked lights (S2's strip of daylight, S3's nosing graze, D1's
                   rhythm, W2's view through the W1 door)
  "sconceGains": [g0, g1, ...]   handled in bshapes.wall_sconces (one gain per wall sconce, bottom up)
Keys registered here (bpal stays untouched): strip_floor (W1), worn (D3), lens_dim (D1's dimmed sconces).
"""
import math

from mathutils import Vector

import bgeom as G
import bpal as P
import bshapes as S

V = Vector

# W1 (look2 §7): long narrow paving strips in the chapter's ashlar bond (1.5 m x 0.3 m courses running along the
# gallery), a step warmer than the 2 m slabs elsewhere; D3: the stone floor polished pale where the tomb stone slid
P.KEYS.setdefault("strip_floor", (P.TEX["Ashlar"], "#ADA89E", (1.5, 0.3)))
P.KEYS.setdefault("worn", (P.TEX["Smooth"], "#CFCAC0", 0.6))
P.KEYS.setdefault("relief", (P.TEX["Smooth"], "#C9C5BC", 1.2))      # carved relief: the surround's stone, a touch lighter
P.KEYS.setdefault("relief_field", (P.TEX["Smooth"], "#8E8A82", 1.2))  # the sunk field behind it, one step darker
P.KEYS.setdefault("lens_dim", (P.FLAT, "#0A0806", None))               # a sconce turned down (its lens barely warm)
P.FINISH.setdefault("worn", P.HONED)


def _u2b(p):
    return V((p[0], p[2], p[1]))


def _b2u(p):
    return [round(p[0], 4), round(p[2], 4), round(p[1], 4)]


def _wall(R, wall):
    o, U, N, L = R.wall_frame(wall)
    o, U, N = V(o), V(U), V(N)
    Z = V((0, 0, 1))
    return o, U, N, L, Z, (lambda u, v, d: o + U * u + Z * v - N * d)


def _door(R, sid):
    for d in R.doors:
        if d["socketId"] == sid:
            return d
    raise ValueError(f"{R.id}: look2 names door {sid}, not in the room")


def _wash(kind, pid, c, n, u, w, h, **extra):
    out = dict(id=pid, kind=kind, c=_b2u(c), n=_b2u(n), u=_b2u(u), w=round(w, 4), h=round(h, 4))
    out.update(extra)
    return out


def lintel(B, R, spec, report):
    d = _door(R, spec["door"])
    o, U, N, L, Z, pt = _wall(R, d["wall"])
    vx = B["vx"]
    c = d.get("offset", 0.0) + L / 2
    w, h, y0 = spec.get("w", 2.4), spec.get("h", 0.86), spec.get("y0", 3.55)
    u0, u1, v0, v1 = c - w / 2, c + w / 2, y0, y0 + h
    rim, D, F = 0.085, 0.11, 0.065          # border width, tablet face depth, sunk field depth (into the room)
    # border: four bars, outer arrises chamfered; their inner reveals down to the field
    S._cbox(vx, pt, U, Z, N, u0, u1, v1 - rim, v1, 0.0, D, "surround", ("front", "top", "left", "right"), c=0.012)
    S._cbox(vx, pt, U, Z, N, u0, u1, v0, v0 + rim, 0.0, D, "surround", ("front", "bottom", "left", "right"), c=0.012)
    S._cbox(vx, pt, U, Z, N, u0, u0 + rim, v0 + rim, v1 - rim, 0.0, D, "surround", ("front", "left"), c=0.012)
    S._cbox(vx, pt, U, Z, N, u1 - rim, u1, v0 + rim, v1 - rim, 0.0, D, "surround", ("front", "right"), c=0.012)
    fu0, fu1, fv0, fv1 = u0 + rim, u1 - rim, v0 + rim, v1 - rim
    for (a, b, nrm) in ((pt(fu0, fv0, F), pt(fu0, fv1, F), U), (pt(fu1, fv1, F), pt(fu1, fv0, F), -U)):
        S._vq(vx, [a, b, b - N * (D - F), a - N * (D - F)], "surround", nrm)
    S._vq(vx, [pt(fu1, fv0, F), pt(fu0, fv0, F), pt(fu0, fv0, D), pt(fu1, fv0, D)], "surround", Z)
    S._vq(vx, [pt(fu0, fv1, F), pt(fu1, fv1, F), pt(fu1, fv1, D), pt(fu0, fv1, D)], "surround", -Z)
    motif = spec["motif"]
    holes = []
    if motif == "slit":
        # the crypt: one vertical cut through the field, dark inside (a slot of shadow, like the light-slit in D2)
        sw, sh = 0.075, (fv1 - fv0) * 0.86
        su, sv = (fu0 + fu1) / 2, (fv0 + fv1) / 2
        holes.append((su - sw / 2, su + sw / 2, sv - sh / 2, sv + sh / 2))
        hu0, hu1, hv0, hv1 = holes[0]
        S._vq(vx, [pt(hu0, hv0, 0.004), pt(hu1, hv0, 0.004), pt(hu1, hv1, 0.004), pt(hu0, hv1, 0.004)], "case_dark_in", -N)
        S._vq(vx, [pt(hu0, hv0, 0.004), pt(hu0, hv1, 0.004), pt(hu0, hv1, F), pt(hu0, hv0, F)], "relief_field", U)
        S._vq(vx, [pt(hu1, hv1, 0.004), pt(hu1, hv0, 0.004), pt(hu1, hv0, F), pt(hu1, hv1, F)], "relief_field", -U)
        S._vq(vx, [pt(hu1, hv0, 0.004), pt(hu0, hv0, 0.004), pt(hu0, hv0, F), pt(hu1, hv0, F)], "case_dark_in", Z)
        S._vq(vx, [pt(hu0, hv1, 0.004), pt(hu1, hv1, 0.004), pt(hu1, hv1, F), pt(hu0, hv1, F)], "relief_field", -Z)
    for (a0, a1, b0, b1) in S.rect_minus((fu0, fu1, fv0, fv1), holes):
        S._vq(vx, [pt(a0, b0, F), pt(a1, b0, F), pt(a1, b1, F), pt(a0, b1, F)], "relief_field", -N, step=0.3)
    R2 = F + 0.026                           # relief face (proud of the field, below the border)
    if motif == "books":
        # the library: a row of book spines on a shelf line, varied widths and heights, two leaning at the end
        import random
        rng = random.Random(51)
        base = fv0 + 0.07
        S._cbox(vx, pt, U, Z, N, fu0 + 0.05, fu1 - 0.05, base - 0.03, base, F, R2, "relief", ("front", "top", "bottom", "left", "right"), c=0.006)
        u = fu0 + 0.12
        n = 0
        while u < fu1 - 0.2:
            bw = rng.uniform(0.055, 0.11)
            bh = (fv1 - base - 0.06) * rng.uniform(0.62, 0.97)
            S._cbox(vx, pt, U, Z, N, u, u + bw, base, base + bh, F, R2 - rng.uniform(0.0, 0.008), "relief",
                    ("front", "top", "left", "right"), c=0.006)
            # two bands across the spine (the lettering panels), cut in as thin dark lines
            for t in (0.18, 0.74):
                vb = base + bh * t
                S._vq(vx, [pt(u + 0.008, vb, R2 + 0.0012), pt(u + bw - 0.008, vb, R2 + 0.0012),
                           pt(u + bw - 0.008, vb + 0.012, R2 + 0.0012), pt(u + 0.008, vb + 0.012, R2 + 0.0012)], "relief_field", -N)
            u += bw + rng.uniform(0.008, 0.018)
            n += 1
        report.setdefault("look2Books", n)
    elif motif == "squares":
        # the pavilions: one large and one small square frame (the same form at two scales), side by side on a ground line
        def frame(cu, cv, s, bar):
            S._cbox(vx, pt, U, Z, N, cu - s / 2, cu + s / 2, cv + s / 2 - bar, cv + s / 2, F, R2, "relief", ("front", "top", "bottom", "left", "right"), c=0.006)
            S._cbox(vx, pt, U, Z, N, cu - s / 2, cu + s / 2, cv - s / 2, cv - s / 2 + bar, F, R2, "relief", ("front", "top", "bottom", "left", "right"), c=0.006)
            S._cbox(vx, pt, U, Z, N, cu - s / 2, cu - s / 2 + bar, cv - s / 2 + bar, cv + s / 2 - bar, F, R2, "relief", ("front", "left", "right"), c=0.006)
            S._cbox(vx, pt, U, Z, N, cu + s / 2 - bar, cu + s / 2, cv - s / 2 + bar, cv + s / 2 - bar, F, R2, "relief", ("front", "left", "right"), c=0.006)
        gl = fv0 + 0.06
        big, small = (fv1 - fv0) - 0.12, ((fv1 - fv0) - 0.12) * 0.5
        mid = (fu0 + fu1) / 2
        frame(mid - 0.2 - big / 2 + 0.02, gl + big / 2, big, 0.05)
        frame(mid + 0.2 + small / 2 - 0.02, gl + small / 2, small, 0.05 * 0.5 + 0.01)
    elif motif != "slit":
        raise ValueError(f"{R.id}: lintel motif {motif}")
    cc = (pt(u0, v0, D) + pt(u1, v1, D)) / 2
    report.setdefault("look2", []).append(_wash("rect", f"Lintel_{spec['door']}", cc, -N, U, w, h, motif=motif))


def box(B, R, spec, report):
    lo, hi = _u2b(spec["lo"]), _u2b(spec["hi"])
    lo2, hi2 = V((min(lo.x, hi.x), min(lo.y, hi.y), min(lo.z, hi.z))), V((max(lo.x, hi.x), max(lo.y, hi.y), max(lo.z, hi.z)))
    # Unity skip names -> Blender (y <-> z)
    sk = {"+x": "+x", "-x": "-x", "+y": "+z", "-y": "-z", "+z": "+y", "-z": "-y"}
    S._vbox(B["vx"], lo2, hi2, spec.get("key", "coping"), skip=tuple(sk[s] for s in spec.get("skip", ())), step=0.3)


def lattice(B, R, spec, report):
    o, U, N, L, Z, pt = _wall(R, spec["wall"])
    vx = B["vx"]
    u0, u1 = [L / 2 + x for x in spec["u"]]
    v0, v1 = spec["v"]
    nu, nv = spec.get("cells", [6, 4])
    bar, D = spec.get("bar", 0.06), spec.get("depth", 0.09)
    frame = spec.get("frame", 0.12)
    back = 0.02
    # dark back (the joinery's shadow), a frame of the same oak and the muntins proud of it
    S._vq(vx, [pt(u0, v0, back), pt(u1, v0, back), pt(u1, v1, back), pt(u0, v1, back)], "case_dark_in", -N, step=0.5)
    S._cbox(vx, pt, U, Z, N, u0 - frame, u1 + frame, v1, v1 + frame, 0.0, D + 0.02, "case_dark", ("front", "top", "bottom", "left", "right"), c=0.008)
    S._cbox(vx, pt, U, Z, N, u0 - frame, u1 + frame, v0 - frame, v0, 0.0, D + 0.02, "case_dark", ("front", "top", "bottom", "left", "right"), c=0.008)
    S._cbox(vx, pt, U, Z, N, u0 - frame, u0, v0, v1, 0.0, D + 0.02, "case_dark", ("front", "left", "right"), c=0.008)
    S._cbox(vx, pt, U, Z, N, u1, u1 + frame, v0, v1, 0.0, D + 0.02, "case_dark", ("front", "left", "right"), c=0.008)
    for i in range(1, nu):
        u = u0 + (u1 - u0) * i / nu
        S._cbox(vx, pt, U, Z, N, u - bar / 2, u + bar / 2, v0, v1, back, D, "case_dark", ("front", "left", "right"), c=0.006)
    for j in range(1, nv):
        v = v0 + (v1 - v0) * j / nv
        cuts = [u0] + [u0 + (u1 - u0) * i / nu for i in range(1, nu)] + [u1]
        for a, b in zip(cuts[:-1], cuts[1:]):
            a2 = a + (bar / 2 if a > u0 + 1e-6 else 0.0)
            b2 = b - (bar / 2 if b < u1 - 1e-6 else 0.0)
            S._cbox(vx, pt, U, Z, N, a2, b2, v - bar / 2, v + bar / 2, back, D - 0.01, "case_dark", ("front", "top", "bottom"), c=0.005)


def floor_marks(B, R, spec, report):
    w = spec.get("width", 0.05)
    key = spec.get("key", "worn")
    for (x0, z0, x1, z1) in spec["lines"]:
        y = spec.get("y", 0.0) + 0.002
        a, b = V((x0, z0, y)), V((x1, z1, y))
        t = (b - a)
        if t.length < 1e-6:
            continue
        s = V((-t.y, t.x, 0)).normalized() * (w / 2)
        # tapered ends (a drag starts and stops softly): three cells, the end ones half as wide
        pts = [a, a + t * 0.12, b - t * 0.12, b]
        wid = [0.35, 1.0, 1.0, 0.35]
        for i in range(3):
            p, q = pts[i], pts[i + 1]
            S._vq(B["vx"], [p - s * wid[i], q - s * wid[i + 1], q + s * wid[i + 1], p + s * wid[i]], key, (0, 0, 1), step=0.25)


def dial(B, R, spec, report):
    o, U, N, L, Z, pt = _wall(R, spec["wall"])
    vx = B["vx"]
    cu, cv = spec["centre"]
    cu += L / 2
    a0, a1 = [math.radians(a) for a in spec.get("deg", [10, 170])]
    w = spec.get("width", 0.024)
    d = 0.004
    seg = 40
    for r in spec["radii"]:
        for i in range(seg):
            t0, t1 = a0 + (a1 - a0) * i / seg, a0 + (a1 - a0) * (i + 1) / seg
            p = lambda t, rr: pt(cu + rr * math.cos(t), cv + rr * math.sin(t), d)
            S._vq(vx, [p(t0, r - w / 2), p(t1, r - w / 2), p(t1, r + w / 2), p(t0, r + w / 2)], "case_dark_in", -N, step=1.0)
    if spec.get("ticks"):
        r0, r1, step = spec["ticks"]
        k = 0
        t = math.radians(math.ceil(math.degrees(a0) / step) * step)
        while t <= a1 + 1e-6:
            rr1 = r1 if k % 3 == 0 else r0 + (r1 - r0) * 0.55
            dt = (w * 0.45) / max(r0, 0.1)
            p = lambda tt, rr: pt(cu + rr * math.cos(tt), cv + rr * math.sin(tt), d)
            S._vq(vx, [p(t - dt, r0), p(t + dt, r0), p(t + dt, rr1), p(t - dt, rr1)], "case_dark_in", -N, step=1.0)
            t += math.radians(step)
            k += 1
    lit = spec.get("lit")
    if lit is not None:
        r = spec["radii"][lit]
        rmax = max(spec["radii"]) + 0.2
        c = pt(cu, cv, d + 0.006)
        report.setdefault("look2", []).append(_wash("arc", spec.get("id", "Dial"), c, -N, U, rmax * 2, rmax * 2,
                                                    r=round(r, 4), rw=round(w * 2.2, 4), a0=round(math.degrees(a0), 2),
                                                    a1=round(math.degrees(a1), 2)))


def wash(B, R, spec, report):
    d = _door(R, spec["door"])
    o, U, N, L, Z, pt = _wall(R, d["wall"])
    c = d.get("offset", 0.0) + L / 2
    w, h, e = d.get("width", 2.2), d.get("height", 2.2), d.get("elevation", 0.0)
    ft = d.get("frameThickness", 0.15)
    outer = ft + S.ARCH_W + 0.08
    cc = pt(c, e + (h + outer) / 2, S.ARCH_PROFILE[-1][1] + 0.02)
    report.setdefault("look2", []).append(_wash("frame", spec.get("id", f"Door_{spec['door']}"), cc, -N, U,
                                                w + 2 * outer, h + outer, iw=round(w, 4), ih=round(h, 4)))


KEYS = {"look2", "look2Lights", "sconceGains"}   # entry keys this module (and bshapes.wall_sconces) reads

PARTS = {"lintel": lintel, "box": box, "lattice": lattice, "floorMarks": floor_marks, "dial": dial, "wash": wash}


def apply(B, R, cfg, rig):
    """The entry's look2 parts and look2Lights, after the form built the room (rig: the form's light rig)."""
    report = rig.setdefault("report", {})
    for spec in cfg.get("look2", []):
        if spec["type"] not in PARTS:
            raise ValueError(f"{R.id}: look2 part type {spec['type']}")
        PARTS[spec["type"]](B, R, spec, report)
    for L in cfg.get("look2Lights", []):
        pos, dn = _u2b(L["pos"]), _u2b(L.get("dir", [0, -1, 0]))
        light = dict(kind="rect" if "size_y" in L else ("point" if L.get("point") else "area"), pos=tuple(pos),
                     dir=tuple(dn.normalized()), size=L.get("size", 0.6), power=L["power"],
                     colour=tuple(L.get("colour", (1.0, 0.86, 0.68))))
        if "size_y" in L:
            light["size_y"] = L["size_y"]
        rig.setdefault("lights", []).append(light)
    if cfg.get("look2") or cfg.get("look2Lights"):
        report["look2Parts"] = len(cfg.get("look2", []))
        report["look2Lights"] = len(cfg.get("look2Lights", []))
    return rig
