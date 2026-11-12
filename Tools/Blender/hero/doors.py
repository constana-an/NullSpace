"""H1b doors. Proud sculptural frames (user decision 2026-11-07: frames may stand ~0.3 m off the wall; the
opening stays 2.2 m clear). Numbers the engine collider needs are in FRAME_SPEC (reported to the lead).

Orange band (reconfigurable): per side a big sloped face from the wall (outer edge, paper edge 1.2 cm) up to a
ridge, a flat lip at the ridge depth back to the opening edge, then the jamb face straight into the wall. Ridge
depth varies per corner (twisted look), a tab folds out at the top-left corner, bright 4 mm ribbons on the folds.
Charcoal frame (fixed): 0.42 m wide, 0.32 m proud block frame, bevelled edges, deep charcoal reveal.
"""
import math

import bpy

import layout as L
from common import MeshBuf, V, box, link, text

H = L.OPEN / 2
FRAME_SPEC = {
    "band": dict(proud_min=0.26, proud_max=0.34, widths="per door (layout.DOORS wl0/wl1/wr0/wr1/hl/hr)",
                 solid="each jamb/head = a box from the wall plane to the lip (width = band width, depth = proud)"),
    "heavy": dict(width=0.42, head=0.42, proud=0.32, solid="full block frame (3 boxes)"),
    "plain": dict(width="layout.PLAIN_W", proud=0.012, solid="none beyond the wall (fold panel / cut line own the opening)"),
    "opening_clear": 2.2,
}


def wbox(name, w, u0, u1, v0, v1, d0, d1, mat, bevel=0.0):
    c = w.P((u0 + u1) / 2, (v0 + v1) / 2, (d0 + d1) / 2)
    au, ao = V([abs(x) for x in w.U]), V([abs(x) for x in w.OUT])
    size = au * abs(u1 - u0) + V((0, 0, abs(v1 - v0))) + ao * abs(d1 - d0)
    ob = box(name, c, V([max(s, 1e-4) for s in size]), mat)
    if bevel:
        m = ob.modifiers.new("bevel", "BEVEL")
        m.width, m.segments, m.harden_normals = bevel, 2, True
    return ob


def label(w, d, P, u, v, dd=-0.012):
    wbox(f"Label_{d['id']}", w, u - 0.19, u + 0.19, v - 0.075, v + 0.075, dd, dd + 0.012, P["charcoal"][0])
    rot = (math.pi / 2, 0, math.atan2(w.U.y, w.U.x))
    text(f"LabelT_{d['id']}", d["id"].replace("_", "-"), w.P(u, v, dd - 0.003), rot, 0.085, P["edge"])


def ribbon(mb, a, b, side, mat, wdt=0.004, lift=0.0008, toward=None):
    """Bright paper edge: a thin strip from edge a-b toward `side` (a point on the face it lies on)."""
    mid = (a + b) / 2
    t = (b - a).normalized()
    s = side - mid
    s = (s - t * s.dot(t)).normalized() * wdt
    n = t.cross(s).normalized() * lift
    if toward is not None and n.dot(toward - mid) < 0:
        n = -n
    mb.poly([a + n, b + n, b + s + n, a + s + n], 0, toward=toward)


def band(P, w, d):
    c, D = d["c"], L.BAND_DEPTH
    front = w.P(c, 1.1, -3.0)
    o = [V(p) for p in L.door_outline(d)]                                  # BL, BR, TR, TL
    inner = [V((c - H, 0)), V((c + H, 0)), V((c + H, L.OPEN)), V((c - H, L.OPEN))]
    pr = d.get("proud", (0.26, 0.30, 0.34, 0.30))                         # ridge depth per corner
    f = 0.68
    R = [o[i].lerp(inner[i], f) for i in range(4)]
    mb, edges = MeshBuf(f"Band_{d['id']}"), MeshBuf(f"BandEdge_{d['id']}")
    Pq = lambda q, dd: w.P(q.x, q.y, dd)
    for si, (a, b) in enumerate(((3, 0), (2, 3), (1, 2))):                 # left, head, right
        OA, OB = Pq(o[a], -0.012), Pq(o[b], -0.012)
        RA, RB = Pq(R[a], -pr[a]), Pq(R[b], -pr[b])
        IA, IB = Pq(inner[a], -pr[a]), Pq(inner[b], -pr[b])
        mb.poly([OA, OB, RB], si % 2, toward=front)                        # sloped face, folded on OA-RB
        mb.poly([OA, RB, RA], 1 - si % 2 if si != 1 else 2, toward=front)
        mb.poly([RA, RB, IB, IA], 1, toward=front)                         # flat lip
        mb.poly([IA, IB, Pq(inner[b], D + 0.3), Pq(inner[a], D + 0.3)], 2, toward=w.P(c, 1.1, 0.0))   # jamb
        mb.poly([OA, OB, Pq(o[b], 0.0), Pq(o[a], 0.0)], 2, away=w.P(c, 1.1, 0.0))                     # paper edge
        ribbon(edges, RA, RB, (IA + IB) / 2, P["edge"], toward=front)
        ribbon(edges, OA, RB, (OB + RB) / 2, P["edge"], wdt=0.003, toward=front)
    for i in (0, 1):                                                       # bottom caps (sit on the floor)
        mb.poly([Pq(o[i], 0.0), Pq(o[i], -0.012), Pq(R[i], -pr[i]), Pq(inner[i], -pr[i]), Pq(inner[i], 0.0)], 2,
                normal_dir=(0, 0, -1))
    # tab folded out over the top-left corner
    tl = o[3]
    T0, T1 = Pq(tl, -0.012), Pq(R[3], -pr[3])
    tip = w.P(tl.x - 0.28, tl.y + 0.12, -0.16)
    mb.poly([T0, T1, tip], 0, toward=front)
    mb.poly([T0, tip, w.P(tl.x + 0.1, tl.y - 0.55, -0.01)], 2, toward=front)
    ribbon(edges, T1, tip, T0, P["edge"], toward=front)
    mb.build(P["orange"])
    edges.build([P["edge_hi"]])
    # reveal sill + head inside the wall
    D2 = D + 0.3
    sill = MeshBuf(f"Sill_{d['id']}")
    sill.poly([w.P(c - H, 0, -0.3), w.P(c + H, 0, -0.3), w.P(c + H, 0, D2), w.P(c - H, 0, D2)], 0, normal_dir=(0, 0, 1))
    sill.build(P["floor"])
    head = MeshBuf(f"Head_{d['id']}")
    head.poly([w.P(c - H, L.OPEN, -0.3), w.P(c + H, L.OPEN, -0.3), w.P(c + H, L.OPEN, D2), w.P(c - H, L.OPEN, D2)], 0,
              normal_dir=(0, 0, -1))
    head.build(P["orange"][2:])
    return D, D2


def plug(P, w, c, dm, state, did):
    """Bake-only stand-in for the membrane (not exported): grey slab, or a softly lit vellum when connected."""
    mat = P["plug_lit"] if state == "connected" else P["plug"]
    mem = MeshBuf(f"BakePlug_{did}")
    mem.poly([w.P(c - H, 0, dm), w.P(c + H, 0, dm), w.P(c + H, L.OPEN, dm), w.P(c - H, L.OPEN, dm)], 0,
             toward=w.P(c, 1.1, -2))
    mem.build([mat])


def build_band_door(P, w, d, state, compile_mode=False):
    D, D2 = band(P, w, d)
    c = d["c"]
    dm = D + 0.16
    if compile_mode:
        plug(P, w, c, dm, state, d["id"])
        return
    if state == "sealed":
        wbox(f"Slab_{d['id']}", w, c - H, c + H, 0, L.OPEN, dm, dm + 0.04, P["slab"], bevel=0.004)
    elif state == "connected":
        import nest
        membrane(P, w, c, dm, P["vellum_clear"], f"Membrane_{d['id']}")
        nest.build(P, w, c, D2)
    else:
        wbox(f"Back_{d['id']}", w, c - H - 0.2, c + H + 0.2, -0.1, L.OPEN + 0.2, D2 + 0.6, D2 + 0.62, P["wall"][2])
        membrane(P, w, c, dm, P["vellum_off"], f"Membrane_{d['id']}", glow=False)
        ink = MeshBuf(f"Ink_{d['id']}")
        for k in range(-3, 5):
            u0, s, dash = c - H + k * 0.55, 0.0, True
            while s < 3.2:
                ln = 0.26 if dash else 0.05
                pa, pb = V((u0 + s * 0.7, s * 0.7)), V((u0 + (s + ln) * 0.7, (s + ln) * 0.7))
                if all(c - H < p.x < c + H and 0 < p.y < L.OPEN for p in (pa, pb)):
                    n = V((-0.7, 0.7)).normalized() * 0.012
                    ink.poly([w.P(*(pa - n), dm - 0.003), w.P(*(pb - n), dm - 0.003), w.P(*(pb + n), dm - 0.003),
                              w.P(*(pa + n), dm - 0.003)], 0, toward=w.P(c, 1.1, -2))
                s += ln + 0.07
                dash = not dash
        ink.build([P["charcoal"][0]])
    label(w, d, P, c, 2.2 + max(d["hl"], d["hr"]) + 0.12 if d["id"] != "H_01" else 2.95)


def membrane(P, w, c, dm, mat, name, glow=True):
    mem = MeshBuf(name)
    mem.poly([w.P(c - H, 0, dm), w.P(c + H, 0, dm), w.P(c + H, L.OPEN, dm), w.P(c - H, L.OPEN, dm)], 0,
             toward=w.P(c, 1.1, -2))
    mem.build([mat])
    if glow:
        g = 0.03
        for nm, u0, u1, v0, v1 in (("L", c - H, c - H + g, 0, L.OPEN), ("R", c + H - g, c + H, 0, L.OPEN),
                                   ("T", c - H, c + H, L.OPEN - g, L.OPEN), ("B", c - H, c + H, 0, g * 0.6)):
            wbox(f"Glow_{name}_{nm}", w, u0, u1, v0, v1, dm - 0.01, dm + 0.005, P["glow"])


def build_heavy_door(P, w, d, compile_mode=False):
    c = d["c"]
    fw, pr = FRAME_SPEC["heavy"]["width"], FRAME_SPEC["heavy"]["proud"]
    ch, chl = P["charcoal"]
    wbox(f"Frame_L_{d['id']}", w, c - H - fw, c - H, 0, L.OPEN + fw, -pr, 0.02, ch, bevel=0.008)
    wbox(f"Frame_R_{d['id']}", w, c + H, c + H + fw, 0, L.OPEN + fw, -pr, 0.02, ch, bevel=0.008)
    wbox(f"Frame_T_{d['id']}", w, c - H, c + H, L.OPEN, L.OPEN + fw, -pr, 0.02, chl, bevel=0.008)
    R = 1.2
    wbox(f"Reveal_L_{d['id']}", w, c - H - 0.04, c - H, 0, L.OPEN, 0.0, R, chl)
    wbox(f"Reveal_R_{d['id']}", w, c + H, c + H + 0.04, 0, L.OPEN, 0.0, R, chl)
    wbox(f"Reveal_T_{d['id']}", w, c - H - 0.04, c + H + 0.04, L.OPEN, L.OPEN + 0.04, 0.0, R, ch)
    sill = MeshBuf(f"Sill_{d['id']}")
    sill.poly([w.P(c - H, 0, -pr), w.P(c + H, 0, -pr), w.P(c + H, 0, R), w.P(c - H, 0, R)], 0, normal_dir=(0, 0, 1))
    sill.build(P["floor"])
    if compile_mode:
        plug(P, w, c, 0.5, d.get("state", "connected"), d["id"])
        return
    membrane(P, w, c, 0.5, P["vellum"], "Membrane_H_02")
    import nest
    nest.proxy_room_r(P, w, c, R)
    label(w, d, P, c, L.OPEN + fw + 0.14)


def build_plain_door(P, w, d, compile_mode=False):
    """Chapter 3 fold / cut door: no frame of its own (the engine draws the fold panel or the cut marks in the
    opening). A thin paper reveal round the opening, 1.2 cm proud, and the jambs / head lining the wall thickness,
    so the hole reads as cut into the paper. Same object names as the heavy frame (Frame_* group into the baked
    DoorFrame_<socket>_Baked object the engine aligns on)."""
    c, fw, pr, R = d["c"], d["w"], FRAME_SPEC["plain"]["proud"], 0.25
    edge = P["edge"]
    wbox(f"Frame_L_{d['id']}", w, c - H - fw, c - H, 0, L.OPEN + fw, -pr, 0.0, edge)
    wbox(f"Frame_R_{d['id']}", w, c + H, c + H + fw, 0, L.OPEN + fw, -pr, 0.0, edge)
    wbox(f"Frame_T_{d['id']}", w, c - H, c + H, L.OPEN, L.OPEN + fw, -pr, 0.0, edge)
    wall = P["wall"][1] if isinstance(P["wall"], list) else P["wall"]
    wbox(f"Reveal_L_{d['id']}", w, c - H - 0.02, c - H, 0, L.OPEN, 0.0, R, wall)
    wbox(f"Reveal_R_{d['id']}", w, c + H, c + H + 0.02, 0, L.OPEN, 0.0, R, wall)
    wbox(f"Reveal_T_{d['id']}", w, c - H - 0.02, c + H + 0.02, L.OPEN, L.OPEN + 0.02, 0.0, R, wall)
    if compile_mode:
        plug(P, w, c, 0.125, d.get("state", "sealed"), d["id"])


HATCH_RING, HATCH_REVEAL = 0.3, 0.3


def build_hatch(P, hc, compile_mode=True):
    """Floor hatch (compiler v2): a flush frame ring (top 4 mm above the floor, inside the +-3 cm rule) round the
    2.2 m opening and a short reveal down to the membrane plane. Orange ring with a centre fold (shading normals
    tilted toward the opening, the floor stays flat) for reconfigurable hatches, charcoal ring for fixed ones."""
    from mathutils import Matrix
    x, y, h, g = hc["cx"], hc["cy"], H, H + HATCH_RING
    top = 0.004
    band = hc["kind"] == "band"
    mats = P["orange"] if band else P["charcoal"]
    dark = 2 if band else 1
    ring, edge = MeshBuf(f"HatchRing_{hc['id']}"), MeshBuf(f"HatchEdge_{hc['id']}")
    inner = [V((x - h, y - h, top)), V((x + h, y - h, top)), V((x + h, y + h, top)), V((x - h, y + h, top))]
    outer = [V((x - g, y - g, top)), V((x + g, y - g, top)), V((x + g, y + g, top)), V((x - g, y + g, top))]
    mid = [a.lerp(b, 0.55) for a, b in zip(inner, outer)]
    c = V((x, y, 0.0))
    for k in range(4):
        a, b = k, (k + 1) % 4
        side = ((inner[a] + inner[b]) / 2 - c)
        side.z = 0
        side.normalize()
        if band:   # two facets per side: the inner one dips toward the hole, the outer one toward the room
            n_in = (Matrix.Rotation(math.radians(-14), 3, side.cross(V((0, 0, 1)))) @ V((0, 0, 1))).normalized()
            n_out = (Matrix.Rotation(math.radians(9), 3, side.cross(V((0, 0, 1)))) @ V((0, 0, 1))).normalized()
            ring.poly([inner[a], inner[b], mid[b], mid[a]], k % 2, normal_dir=(0, 0, 1), shade=n_in)
            ring.poly([mid[a], mid[b], outer[b], outer[a]], 1 - k % 2 if k != 1 else 2, normal_dir=(0, 0, 1), shade=n_out)
            ribbon(edge, mid[a], mid[b], (inner[a] + inner[b]) / 2, P["edge"], toward=V((x, y, 2.0)))
        else:
            ring.poly([inner[a], inner[b], outer[b], outer[a]], 0 if k % 2 else 1, normal_dir=(0, 0, 1))
        # paper edge round the outside, and the reveal down to the membrane plane
        ring.poly([outer[a], outer[b], V((outer[b].x, outer[b].y, 0)), V((outer[a].x, outer[a].y, 0))], dark,
                  away=V((x, y, 0.0)))
        ring.poly([inner[a], inner[b], V((inner[b].x, inner[b].y, -HATCH_REVEAL)),
                   V((inner[a].x, inner[a].y, -HATCH_REVEAL))], dark, toward=V((x, y, -0.1)))
    ring.build(mats)
    if band:
        edge.build([P["edge_hi"]])
    if compile_mode:
        mem = MeshBuf(f"BakePlug_{hc['id']}")
        z = -0.125
        mem.poly([V((x - h, y - h, z)), V((x + h, y - h, z)), V((x + h, y + h, z)), V((x - h, y + h, z))], 0,
                 normal_dir=(0, 0, 1))
        mem.build([P["plug_lit"] if hc["state"] == "connected" else P["plug"]])


def build(P, shot):
    cm = shot == "compile"
    for hc in getattr(L, "HATCHES", []):
        build_hatch(P, hc, cm)
    for d in L.DOORS:
        w = L.WALLS[d["wall"]]
        if d["kind"] == "band":
            state = "connected" if (d["id"] == "H_01" and shot.startswith("d")) else d["state"]
            build_band_door(P, w, d, state, cm)
        elif d["kind"] == "plain":
            build_plain_door(P, w, d, cm)
        else:
            build_heavy_door(P, w, d, cm)
