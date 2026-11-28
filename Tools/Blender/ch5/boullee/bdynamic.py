"""C5M (Level_C5_Monument): Boullee forms for the rooms that change at run time (2026-11-27).

The scaling rooms (E2 / E3 / E4 / N4, level JSON "scale") and the rotatable cube (W3, "rotation") move with their
RoomShell, so a static light map is wrong after a scale or a turn. These forms bake only what does not depend on the
pose: the geometry, its UVs and textures (bpal), and ambient occlusion (Cycles AO, light map + per-corner). The light
itself is real time: the manifest lists the room's lamps ("rtLamps", Unity room-local) and an ambient; the style turns
them into shell-object-space lamps of SHD_Boullee_Compiled (_RtRoom), so they follow the shell exactly (scale, turn).

Kept out of bshapes.py on purpose: its hash covers every compiled room; this module, bdynhash.py and
compile_dynamic_room.py are hashed only into the rooms whose form starts with "rt" (bdynhash.py).

Forms:
  rtScaleRoom  bshapes.box_room's stone room (paving, coursed walls, door surrounds, cornice, coffered ceiling, the
               ledges as dressed stone) + a bronze lantern hung from the ceiling's centre (its light is the room's).
               The whole shell scales with the room, stones and all (a room that grows: Alice, not a new room).
  rtTurnCube   a cube whose six faces are all finished stone and lie EXACTLY on the gameplay planes (any face can
               become the floor; nothing proud of a face: the anamorph figure F_W5 is painted on these planes and
               its sight lines must not change): coursed ashlar fields on the four faces that turn round the axis,
               square slabs on the two axis faces (they spin in place), a flush dressed-stone border round every face,
               a flush dark ring round the axis disc on the plain axis face, flush door / aperture cuts (the
               concealed door's infill is split out as Conceal_<socketId>), a flush bronze lamp of the greybox lamp's
               footprint at the ceiling centre. Gameplay markers (safety band, axis discs, sensor) stay on top.
"""
import math

from mathutils import Vector

import bgeom as G
import bpal as P
import bshapes as S

V = Vector

# palette additions (this process only): the lantern's glass by day / by night, a cool reveal for the aperture
P.KEYS.setdefault("lantern_day", (P.FLAT, "#6E5838", None))
P.KEYS.setdefault("lantern_night", (P.FLAT, "#4A3418", None))
P.KEYS.setdefault("lamp_lens_day", (P.FLAT, "#5E5040", None))
P.KEYS.setdefault("lamp_lens_night", (P.FLAT, "#3C2C1A", None))
P.KEYS.setdefault("practical_lens_day", (P.FLAT, "#2A2016", None))    # C5M I4: W3's reading lamps (a soft glow, not a panel)
P.KEYS.setdefault("practical_lens_night", (P.FLAT, "#2A1C10", None))


def accent_key(colour):
    """C5M I4: a flush glazed frieze in the accent colour (emissive, well below the light it stands for: a glazed band
    in the stone, not a lamp tube)."""
    k = "accent_%02x%02x%02x" % tuple(int(round(max(0.0, min(1.0, c)) * 255 * 0.2)) for c in colour)
    P.KEYS.setdefault(k, (P.FLAT, "#" + k[7:], None))
    return k

KEYS = {"levelId", "roomId", "form", "night", "floor", "fieldKey", "axisKey", "borderKey", "ringKey", "border",
        "ringRadius", "ringWidth", "lanternDrop", "lanternSize", "lampIntensity", "lampColour", "lampSoft",
        "nightLampIntensity", "nightLampColour", "doorLampIntensity", "moonSpill", "ambient", "bounce",
        "aoDistance", "corniceHeight", "corniceDepth", "cofferDepth", "fixtureParts", "keepFixtures", "doorLamps",
        "accent", "dayDoorLampIntensity", "practicals", "windowFill"}

# C5M I4 (Playtest_Ch5_ExpertReview_v1 §2 I4: "E1-E4 too dark, the rooms hard to tell apart"): the run-time rooms are lit
# in layers instead of one centre lamp: KEY (the lantern / ceiling lamp), FILL (ambient + the floor's bounce), EDGE /
# PRACTICALS (a warm lens and downlight over every door, day and night: the surrounds and thresholds read) and an ACCENT
# per room (cfg "accent": {"wall", "colour", "intensity"}): a coloured wash from under the cornice onto one wall and a
# flush glazed frieze of the same colour along it (the pavilion's colour: E2 gold, E3 verdigris, E4 rose, N4 silver), so
# each room has a focal wall and its own identity. At most 6 lamps (SHD_Boullee_Compiled).
MAX_LAMPS = 6

DAY_LAMP = (1.0, 0.90, 0.78)
NIGHT_LAMP = (1.0, 0.66, 0.36)       # = box_room's door lamps / BoulleeNightLight's lantern (warm 2000-2400 K)
MOON = (0.62, 0.72, 1.0)             # = BoulleeLevelStyle.VariantMoonColour


def b2u(p):
    """Blender room-local (x east, y north, z up) -> Unity room-local (x, y up, z north)."""
    return [round(float(p[0]), 4), round(float(p[2]), 4), round(float(p[1]), 4)]


def room(data):
    """bshapes.Room of a room that rotates / scales at run time (the compiled shell is the room at its initial pose
    and scale; the style parents it under the shell, which moves it)."""
    d = dict(data)
    rot = d.pop("rotation", None) or {}
    if rot.get("initialQuarterTurns", 0) or rot.get("initialPose", 0):
        raise ValueError(f"{d['roomId']}: a rotatable room must start at pose 0 to be compiled")
    d.pop("scale", None)
    return S.Room(d)


def lamp(pos, colour, intensity, soft=0.5, rng=30.0, direction=None, spot=0.0):
    """One real-time lamp of the manifest (Unity room-local metres; the style converts to shell object space).
    Irradiance = colour x intensity x n.l / (d^2 + soft^2) x a smooth window to 0 at range; spot in [0, 1] mixes a
    cosine lobe round direction in (0 = omni)."""
    out = dict(x=pos[0], y=pos[1], z=pos[2], r=colour[0], g=colour[1], b=colour[2], intensity=float(intensity),
               soft=float(soft), range=float(rng), spot=float(spot))
    d = direction or (0.0, -1.0, 0.0)
    n = math.sqrt(sum(c * c for c in d)) or 1.0
    out.update(dx=d[0] / n, dy=d[1] / n, dz=d[2] / n)
    return out


def _col(cfg, key, default):
    c = cfg.get(key)
    return tuple(c) if c else default


# ------------------------------------------------------------------------------------------------ rtScaleRoom

def lantern(B, cx, cy, top, drop, size, night):
    """A bronze lantern hung on a rod from the ceiling at (cx, cy): rod `drop` m, cage size x size x 1.4 size, glass
    panes emissive (fx). Returns its centre (Blender)."""
    vx, fx = B["vx"], B["fx"]
    h = size * 1.4
    zc = top - drop - h / 2
    r = 0.025
    S._vbox(vx, (cx - r, cy - r, zc + h / 2 + 0.06), (cx + r, cy + r, top), "lamp_bronze", skip=("+z", "-z"))
    # ceiling rose
    S._vbox(vx, (cx - 0.16, cy - 0.16, top - 0.04), (cx + 0.16, cy + 0.16, top), "lamp_bronze", skip=("+z",))
    s = size / 2
    # caps
    S._vbox(vx, (cx - s - 0.04, cy - s - 0.04, zc + h / 2), (cx + s + 0.04, cy + s + 0.04, zc + h / 2 + 0.06), "lamp_bronze")
    S._vbox(vx, (cx - s * 0.6, cy - s * 0.6, zc + h / 2 + 0.06), (cx + s * 0.6, cy + s * 0.6, zc + h / 2 + 0.12), "lamp_bronze", skip=("-z",))
    S._vbox(vx, (cx - s - 0.03, cy - s - 0.03, zc - h / 2 - 0.05), (cx + s + 0.03, cy + s + 0.03, zc - h / 2), "lamp_bronze")
    # corner posts
    b = 0.03
    for sx in (-1, 1):
        for sy in (-1, 1):
            x, y = cx + sx * (s - b / 2), cy + sy * (s - b / 2)
            S._vbox(vx, (x - b / 2, y - b / 2, zc - h / 2), (x + b / 2, y + b / 2, zc + h / 2), "lamp_bronze", skip=("+z", "-z"))
    # glass (emissive), a hair inside the posts
    g = "lantern_night" if night else "lantern_day"
    e = s - b * 0.6
    z0, z1 = zc - h / 2, zc + h / 2
    for (a, c_, n) in (((-e, -e), (e, -e), (0, -1)), ((e, -e), (e, e), (1, 0)), ((e, e), (-e, e), (0, 1)), ((-e, e), (-e, -e), (-1, 0))):
        q = [V((cx + a[0], cy + a[1], z0)), V((cx + c_[0], cy + c_[1], z0)), V((cx + c_[0], cy + c_[1], z1)), V((cx + a[0], cy + a[1], z1))]
        fx.poly(q, g, [(0, 0)] * 4, (n[0], n[1], 0), P.EMISSIVE)
    fx.poly([V((cx - e, cy - e, z0 + 0.002)), V((cx + e, cy - e, z0 + 0.002)), V((cx + e, cy + e, z0 + 0.002)), V((cx - e, cy + e, z0 + 0.002))],
            g, [(0, 0)] * 4, (0, 0, -1), P.EMISSIVE)
    return V((cx, cy, zc))


def door_lamps(B, R, intensity, night, lens=True):
    """C5M I4: a warm lens just under the ceiling 0.55 m out from every wall door and a downlight onto its surround and
    threshold (box_room's night door lamps, also by day). Returns the lamps (Unity room-local)."""
    out = []
    H = R.H
    for wall in ("North", "South", "East", "West"):
        o, U, N, L = R.wall_frame(wall)
        for (u0, u1, v0, v1, d) in R.door_holes(wall):
            c = V(o) + V(U) * ((u0 + u1) / 2) - V(N) * 0.55
            if lens:
                t, n2, z = V(U) * 0.28, V(N) * 0.07, H - 0.012
                B["fx"].poly([c - t - n2 + V((0, 0, z)), c + t - n2 + V((0, 0, z)), c + t + n2 + V((0, 0, z)), c - t + n2 + V((0, 0, z))],
                             "lamp_lens_night" if night else "lamp_lens_day", [(0, 0)] * 4, (0, 0, -1), P.EMISSIVE)
            dn = V(N) * 0.42 + V((0, 0, -1))
            out.append(lamp(b2u(c + V((0, 0, H - 0.06))), NIGHT_LAMP if night else DAY_LAMP, intensity, soft=0.35, rng=9.0,
                            direction=b2u(dn), spot=0.85))
    return out


def accent(B, R, cfg, night):
    """C5M I4: the room's accent (cfg "accent": wall, colour, intensity, frieze height): a coloured wash from under the
    cornice down the wall and a flush glazed frieze along it (skipping doors). Returns its lamp, or None."""
    a = cfg.get("accent")
    if not a:
        return None
    wall, col = a["wall"], tuple(a["colour"])
    H = R.H
    o, U, N, L = R.wall_frame(wall)
    o, U, N = V(o), V(U), V(N)
    zf = H - a.get("friezeDrop", 0.62)
    hf = a.get("friezeHeight", 0.16)
    holes = [(u0 - 0.3, u1 + 0.3) for (u0, u1, v0, v1, d) in R.door_holes(wall) if v1 > zf - 0.3]
    cuts, u = [], 0.5
    for (h0, h1) in sorted(holes):
        if h0 > u:
            cuts.append((u, h0))
        u = max(u, h1)
    if L - 0.5 > u:
        cuts.append((u, L - 0.5))
    key = accent_key(col)
    for (u0, u1) in cuts:
        q = [o + U * u0 + V((0, 0, zf)) - N * 0.004, o + U * u1 + V((0, 0, zf)) - N * 0.004,
             o + U * u1 + V((0, 0, zf + hf)) - N * 0.004, o + U * u0 + V((0, 0, zf + hf)) - N * 0.004]
        B["fx"].poly(q, key, [(0, 0)] * 4, tuple(-N), P.EMISSIVE)
    # the wash: from under the cornice, 1.1 m out from the wall's centre, aimed at the wall 1.6 m above the floor
    src = o + U * (L / 2) - N * 1.1 + V((0, 0, H - 0.45))
    tgt = o + U * (L / 2) + V((0, 0, 1.6))
    k = a.get("nightIntensity", a.get("intensity", 1.2) * 0.8) if night else a.get("intensity", 1.2)
    return lamp(b2u(src), col, k, soft=0.6, rng=10.0, direction=b2u(tgt - src), spot=0.75)


def scale_room(B, R, cfg):
    night = bool(cfg.get("night"))
    c2 = dict(cfg)
    c2["form"] = "box"
    c2["lampPower"] = 0.0         # the bake lights nothing: the light is real time
    c2["bouncePower"] = 0.0
    c2.setdefault("floor", "slab_floor")
    rig = S.box_room(B, R, c2)
    H = R.H
    centre = lantern(B, 0.0, 0.0, H, cfg.get("lanternDrop", 0.75), cfg.get("lanternSize", 0.42), night)
    lamps = []
    if night:
        lamps.append(lamp(b2u(centre), _col(cfg, "nightLampColour", NIGHT_LAMP), cfg.get("nightLampIntensity", 1.3), soft=0.6))
        # box_room's door lamps (lenses under the ceiling in front of each door): their light, real time
        for L in rig["lights"]:
            if tuple(L.get("colour", ())) == (1.0, 0.66, 0.36) and "dir" in L:
                d = L["dir"]
                lamps.append(lamp(b2u(L["pos"]), NIGHT_LAMP, cfg.get("doorLampIntensity", 0.55), soft=0.35, rng=9.0,
                                  direction=b2u(d), spot=0.85))
    else:
        lamps.append(lamp(b2u(centre), _col(cfg, "lampColour", DAY_LAMP), cfg.get("lampIntensity", 3.2),
                          soft=cfg.get("lampSoft", 0.6)))
        # C5M I4: the door lamps by day too (edge layer), when the entry asks for them
        if cfg.get("dayDoorLampIntensity", 0.0) > 0:
            lamps += door_lamps(B, R, cfg["dayDoorLampIntensity"], False)
    acc = accent(B, R, cfg, night)
    if acc:
        lamps.append(acc)
    if len(lamps) > MAX_LAMPS:
        raise ValueError(f"{R.id}: {len(lamps)} run-time lamps (at most {MAX_LAMPS})")
    rig["lights"], rig["portals"], rig["sun"], rig["sky"] = [], [], False, False
    rig["bakeType"] = "AO"
    rig["aoDistance"] = cfg.get("aoDistance", 1.0)
    rig["rtLamps"] = lamps
    rig["rtAmbient"] = list(_col(cfg, "ambient", (0.012, 0.013, 0.018) if night else (0.030, 0.029, 0.027)))
    rig["rtBounce"] = list(_col(cfg, "bounce", (0.010, 0.008, 0.006) if night else (0.028, 0.024, 0.019)))
    rig["report"]["lantern"] = b2u(centre)
    return rig


# ------------------------------------------------------------------------------------------------ rtTurnCube

def _faces(R):
    """The cube's six inner faces: name -> (origin, U, Vax, inward normal, ulen, vlen), Blender room-local. U on the
    four faces that turn round the X axis is +x (the courses run along the axis on every one of them)."""
    hx, hy, H = R.sx / 2, R.sy / 2, R.H
    return {
        "Floor": (V((-hx, -hy, 0)), V((1, 0, 0)), V((0, 1, 0)), V((0, 0, 1)), R.sx, R.sy),
        "Ceiling": (V((-hx, -hy, H)), V((1, 0, 0)), V((0, 1, 0)), V((0, 0, -1)), R.sx, R.sy),
        "North": (V((-hx, hy, 0)), V((1, 0, 0)), V((0, 0, 1)), V((0, -1, 0)), R.sx, H),
        "South": (V((-hx, -hy, 0)), V((1, 0, 0)), V((0, 0, 1)), V((0, 1, 0)), R.sx, H),
        "East": (V((hx, -hy, 0)), V((0, 1, 0)), V((0, 0, 1)), V((-1, 0, 0)), R.sy, H),
        "West": (V((-hx, -hy, 0)), V((0, 1, 0)), V((0, 0, 1)), V((1, 0, 0)), R.sy, H),
    }


def _openings(R, wall):
    """(u0, u1, v0, v1, kind, item) in the face's own (u, v) (doors: concealed ones the greybox ConcealPanel's size)."""
    out = []
    if wall in ("North", "South", "East", "West"):
        for (u0, u1, v0, v1, d) in R.door_holes(wall):
            if d.get("concealed"):
                ft = d.get("frameThickness", 0.15)
                out.append((u0 - ft, u1 + ft, v0, v1 + ft, "conceal", d))
            else:
                out.append((u0, u1, v0, v1, "door", d))
        for (u0, u1, v0, v1, a) in R.aperture_holes(wall):
            out.append((u0, u1, v0, v1, "aperture", a))
    return out


def _clip(holes, u0, u1, v0, v1):
    """Holes (u0, u1, v0, v1) moved into a sub-rectangle's frame, those that touch it."""
    out = []
    for (a, b, c, d) in holes:
        if b <= u0 or a >= u1 or d <= v0 or c >= v1:
            continue
        out.append((a - u0, b - u0, c - v0, d - v0))
    return out


def _ring_panel(lm, o, U, Vax, n, uc, vc, half, r0, r1, field, ring, chart, segs=48):
    """A flush square panel (2 half wide, centred on (uc, vc)) cut by polar segments: the field inside r0, the ring
    r0..r1 (key ring), the field again out to the square's edge (segment ends on the corners: 45 deg + k 90 deg)."""
    def at(r, t):
        return o + U * (uc + r * math.cos(t)) + Vax * (vc + r * math.sin(t))

    def edge(t):
        c, s_ = math.cos(t), math.sin(t)
        k = half / max(abs(c), abs(s_))
        return o + U * (uc + k * c) + Vax * (vc + k * s_)
    for i in range(segs):
        t0, t1 = math.pi / 4 + 2 * math.pi * i / segs, math.pi / 4 + 2 * math.pi * (i + 1) / segs
        G.planar(lm, [o + U * uc + Vax * vc, at(r0, t0), at(r0, t1)], field, n, U, Vax, chart)
        G.planar(lm, [at(r0, t0), at(r1, t0), at(r1, t1), at(r0, t1)], ring, n, U, Vax, chart)
        G.planar(lm, [at(r1, t0), edge(t0), edge(t1), at(r1, t1)], field, n, U, Vax, chart)


def turn_cube(B, R, cfg):
    night = bool(cfg.get("night"))
    if abs(R.sx - R.sy) > 1e-6 or abs(R.sx - R.H) > 1e-6:
        raise ValueError(f"{R.id}: rtTurnCube needs a cube")
    lm, vx, fx = B["lm"], B["vx"], B["fx"]
    hx, hy, H, t = R.sx / 2, R.sy / 2, R.H, R.t
    field, axis_key = cfg.get("fieldKey", "wall"), cfg.get("axisKey", "slab_floor")
    border_key, ring_key = cfg.get("borderKey", "string"), cfg.get("ringKey", "string")
    bw = cfg.get("border", 0.45)
    infill, conceal = [], []
    report = dict(faces={})
    portals = []
    for name, (o, U, Vax, n, ul, vl) in _faces(R).items():
        ops = _openings(R, name)
        holes = [h[:4] for h in ops]
        fk = axis_key if name in ("East", "West") else field
        chart = ("face", name)
        # border (everything outside the field rectangle), then the field
        G.grid_rect(lm, o, U, Vax, ul, vl, holes + [(bw, ul - bw, bw, vl - bw)], border_key, n, chart)
        fo = o + U * bw + Vax * bw
        fu, fv = ul - 2 * bw, vl - 2 * bw
        fh = _clip(holes, bw, ul - bw, bw, vl - bw)
        ring = None
        if name == "West" and not ops:
            r1 = cfg.get("ringRadius", 1.9)
            r0 = r1 - cfg.get("ringWidth", 0.22)
            half = r1 + 0.35
            uc, vc = ul / 2 - bw, vl / 2 - bw
            fh = fh + [(uc - half, uc + half, vc - half, vc + half)]
            ring = (uc, vc, half, r0, r1)
        G.grid_rect(lm, fo, U, Vax, fu, fv, fh, fk, n, chart)
        if ring:
            _ring_panel(lm, fo, U, Vax, n, ring[0], ring[1], ring[2], ring[3], ring[4], fk, ring_key, chart)
        # concealed door: the infill (flush, same chart) leaves the shell as Conceal_<socketId>
        for (u0, u1, v0, v1, kind, item) in ops:
            if kind == "conceal":
                # the infill must read as the wall round it: border stone where it crosses the border, field inside
                a = len(lm.faces)
                hu, hv = u1 - u0, v1 - v0
                hf = _clip([(bw, ul - bw, bw, vl - bw)], u0, u1, v0, v1)
                G.grid_rect(lm, o + U * u0 + Vax * v0, U, Vax, hu, hv, hf, border_key, n, chart)
                for (a0, a1, b0, b1) in hf:
                    a0, a1, b0, b1 = max(a0, 0.0), min(a1, hu), max(b0, 0.0), min(b1, hv)
                    G.grid_rect(lm, o + U * (u0 + a0) + Vax * (v0 + b0), U, Vax, a1 - a0, b1 - b0, [], fk, n, chart)
                infill.append((item["socketId"], a, len(lm.faces)))
                conceal.append(item["socketId"])
            elif kind == "aperture":
                # reveals through the wall (vertex-lit), the sky behind (unlit), no sill: nothing proud of the face
                out = -n
                p = lambda u, v, d: o + U * u + Vax * v + out * d
                S._vq(vx, [p(u0, v0, 0), p(u0, v1, 0), p(u0, v1, t), p(u0, v0, t)], "surround", U)
                S._vq(vx, [p(u1, v0, 0), p(u1, v0, t), p(u1, v1, t), p(u1, v1, 0)], "surround", -U)
                S._vq(vx, [p(u0, v1, 0), p(u1, v1, 0), p(u1, v1, t), p(u0, v1, t)], "surround", -Vax)
                S._vq(vx, [p(u0, v0, 0), p(u0, v0, t), p(u1, v0, t), p(u1, v0, 0)], "sill", Vax)
                m = 0.1
                fx.poly([p(u0 - m, v0 - m, t + 0.06), p(u1 + m, v0 - m, t + 0.06), p(u1 + m, v1 + m, t + 0.06), p(u0 - m, v1 + m, t + 0.06)],
                        "night_sky" if night else "sky", [(0, 0)] * 4, n, P.UNLIT)
                portals.append(item["id"])
        S.door_reveals_and_closets(B, R, name, o, U, -n, [h[:4] + (h[5],) for h in ops if h[4] == "door"]) \
            if name in ("North", "South", "East", "West") else None
        report["faces"][name] = dict(openings=[(h[4], h[5].get("socketId", h[5].get("id"))) for h in ops])
    B["infills"] = infill
    # the ceiling lamp: the greybox lamp's footprint (1.2 x 0.06 x 1.2 under the ceiling centre), bronze, a lens below
    ls, ld = 0.6, 0.06
    S._vbox(vx, (-ls, -ls, H - ld), (ls, ls, H), "lamp_bronze", skip=("+z", "-z"))
    e = 0.45
    for (a0, a1, b0, b1) in ((-ls, ls, -ls, -e), (-ls, ls, e, ls), (-ls, -e, -e, e), (e, ls, -e, e)):
        S._vq(vx, [V((a0, b0, H - ld)), V((a0, b1, H - ld)), V((a1, b1, H - ld)), V((a1, b0, H - ld))], "lamp_bronze", (0, 0, -1))
    fx.poly([V((-e, -e, H - ld)), V((-e, e, H - ld)), V((e, e, H - ld)), V((e, -e, H - ld))],
            "lamp_lens_night" if night else "lamp_lens_day", [(0, 0)] * 4, (0, 0, -1), P.EMISSIVE)
    c2 = dict(cfg)
    c2.setdefault("fixtureParts", True)      # the lectern stays its own object (the paint baker splits at object edges)
    hidden_fixtures = S.stone_fixtures(B, R, c2)
    lamps = []
    lp = b2u((0.0, 0.0, H - 1.0))
    if night:
        lamps.append(lamp(lp, _col(cfg, "nightLampColour", NIGHT_LAMP), cfg.get("nightLampIntensity", 1.6), soft=1.0))
        for a in R.apertures:
            if a.get("wall") in ("North", "South", "East", "West"):
                o, U, N, L = R.wall_frame(a["wall"])
                c = V(o) + V(U) * (a.get("offset", 0.0) + L / 2) + V((0, 0, a.get("elevation", 0.0))) - V(N) * 0.4
                lamps.append(lamp(b2u(c), MOON, cfg.get("moonSpill", 0.35), soft=0.8, rng=10.0,
                                  direction=b2u(-V(N) + V((0, 0, -0.5))), spot=0.6))
    else:
        lamps.append(lamp(lp, _col(cfg, "lampColour", DAY_LAMP), cfg.get("lampIntensity", 4.2), soft=cfg.get("lampSoft", 1.0)))
        # C5M I4: the daylight through the wall aperture as a soft cool fill into the room (cfg windowFill)
        if cfg.get("windowFill", 0.0) > 0:
            for a in R.apertures:
                if a.get("wall") in ("North", "South", "East", "West"):
                    o, U, N, L = R.wall_frame(a["wall"])
                    c = V(o) + V(U) * (a.get("offset", 0.0) + L / 2) + V((0, 0, a.get("elevation", 0.0))) - V(N) * 0.4
                    lamps.append(lamp(b2u(c), (0.86, 0.92, 1.0), cfg["windowFill"], soft=1.0, rng=12.0,
                                      direction=b2u(-V(N) + V((0, 0, -0.6))), spot=0.5))
    # C5M I4: reading lamps (practicals) flush in the plain axis face (cfg practicals: {"face": "West", "u": [...], "v",
    # "intensity", "nightIntensity"}): a bronze-framed warm lens, flush (nothing proud of a face: any face may become
    # the floor), each lighting the face round it and the room in front
    pr = cfg.get("practicals")
    if pr:
        o, U, Vax, n, ul, vl = _faces(R)[pr.get("face", "West")]
        for uu in pr["u"]:
            c = o + U * uu + Vax * pr.get("v", 2.6) + n * 0.004
            a_, b_ = U * 0.16, Vax * 0.22
            fx.poly([c - a_ - b_, c + a_ - b_, c + a_ + b_, c - a_ + b_], "practical_lens_night" if night else "practical_lens_day",
                    [(0, 0)] * 4, tuple(n), P.EMISSIVE)
            lamps.append(lamp(b2u(c + n * 0.25), NIGHT_LAMP if night else DAY_LAMP,
                              pr.get("nightIntensity", 0.7) if night else pr.get("intensity", 0.6), soft=0.5, rng=8.0,
                              direction=b2u(n + V((0, 0, -0.4))), spot=0.4))
    if len(lamps) > MAX_LAMPS:
        raise ValueError(f"{R.id}: {len(lamps)} run-time lamps (at most {MAX_LAMPS})")
    hidden = [f"ApertureFrame_{a['id']}_{x}" for a in R.apertures for x in ("Left", "Right", "Bottom", "Top")] + ["Lamp"]
    report.update(infills=conceal, stoneFixtures=len(hidden_fixtures), apertures=portals)
    rig = dict(lights=[], sky=False, sun=False, portals=[], hidden_fixtures=hidden_fixtures, hidden_parts=hidden, report=report)
    rig["bakeType"] = "AO"
    rig["aoDistance"] = cfg.get("aoDistance", 0.7)     # flat faces: a short reach, so the corners do not read dirty
    rig["rtLamps"] = lamps
    rig["rtAmbient"] = list(_col(cfg, "ambient", (0.012, 0.013, 0.018) if night else (0.030, 0.029, 0.027)))
    rig["rtBounce"] = list(_col(cfg, "bounce", (0.010, 0.008, 0.006) if night else (0.028, 0.024, 0.019)))
    return rig


FORMS = {"rtScaleRoom": scale_room, "rtTurnCube": turn_cube}
