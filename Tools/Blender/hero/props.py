"""Gameplay props in the paper language: folded box, tray + orange plate, EXIT inlay, power lamp + cable."""
import math

import layout as L
from common import MeshBuf, V, box, text
from doors import wbox


def folded_box(P):
    """1 m cube, every face folded once along a diagonal (2 tones), 1.5 cm charcoal edge tape."""
    cx, cy, cz = L.BOX["center"]
    s = L.BOX["size"] / 2
    c = V((cx, cy, cz + s))
    mb = MeshBuf("Box_01")
    corners = [V((x, y, z)) for x in (-s, s) for y in (-s, s) for z in (-s, s)]
    faces = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    for fi, f in enumerate(faces):
        q = [c + corners[i] for i in f]
        mid = (q[0] + q[2]) / 2
        n = (q[1] - q[0]).cross(q[2] - q[0]).normalized()
        if n.dot(mid - c) < 0:
            n = -n
        crease = mid - n * 0.025          # valley fold 2.5 cm
        a, b = (0, 2) if fi % 2 else (1, 3)
        o1, o2 = [i for i in range(4) if i not in (a, b)]
        mb.poly([q[a], q[o1], crease], 0, away=c)
        mb.poly([q[o1], q[b], crease], 1, away=c)
        mb.poly([q[b], q[o2], crease], 0, away=c)
        mb.poly([q[o2], q[a], crease], 1, away=c)
    mb.build(P["boxp"])
    e, t = 2 * s + 0.01, 0.022
    for ax in range(3):
        for u in (-s, s):
            for v in (-s, s):
                pos = [0, 0, 0]
                o = [k for k in range(3) if k != ax]
                pos[o[0]], pos[o[1]] = u, v
                size = [t, t, t]
                size[ax] = e
                box("BoxEdge", c + V(pos), size, P["charcoal"][0])


def tray(P):
    w = L.WALLS[L.TRAY["wall"]]
    u, v, inner, rim, dep = L.TRAY["c"], L.TRAY["v"], L.TRAY["inner"], L.TRAY["rim"], L.TRAY["depth"]
    hi = inner / 2
    ch, chl = P["charcoal"]
    wbox("Tray_T", w, u - hi - rim, u + hi + rim, v + hi, v + hi + rim, -dep, 0, ch)
    wbox("Tray_B", w, u - hi - rim, u + hi + rim, v - hi - rim, v - hi, -dep, 0, ch)
    wbox("Tray_L", w, u - hi - rim, u - hi, v - hi, v + hi, -dep, 0, chl)
    wbox("Tray_R", w, u + hi, u + hi + rim, v - hi, v + hi, -dep, 0, chl)
    # folded orange plate: a shallow 4-facet pyramid (3 cm), pressed look
    mb = MeshBuf("Plate_H_01")
    a = hi - 0.06
    q = [w.P(u - a, v - a, -0.012), w.P(u + a, v - a, -0.012), w.P(u + a, v + a, -0.012), w.P(u - a, v + a, -0.012)]
    apex = w.P(u + 0.08, v - 0.05, -0.04)
    for k in range(4):
        mb.poly([q[k], q[(k + 1) % 4], apex], k % 2, toward=w.P(u, v, -2))
    mb.build(P["orange"])
    # power lamp above H_03 (offline: dark lens) and cable along the wall under the cornice
    d3 = next(d for d in L.DOORS if d["id"] == "H_03")
    lu = d3["c"] + 1.1 + d3["wr1"] + 0.22
    wbox("Lamp_H_03", w, lu - 0.11, lu + 0.11, 2.62, 2.84, -0.07, 0, ch)
    wbox("LampLens_H_03", w, lu - 0.07, lu + 0.07, 2.66, 2.80, -0.075, -0.07, P["slab"])
    zc = 2.73
    wbox("Cable_a", w, lu + 0.11, u - hi - rim, zc - 0.012, zc + 0.012, -0.024, 0, ch)
    wbox("Cable_b", w, u - hi - rim - 0.024, u - hi - rim, v + hi * 0.4, zc + 0.012, -0.024, 0, ch)


def exit_pad(P):
    x, y, _ = L.EXIT["center"]
    s = L.EXIT["size"] / 2
    box("Exit_base", (x, y, 0.006), (2 * s, 2 * s, 0.012), P["charcoal"][0])
    mb = MeshBuf("Exit_glow")
    a = s - 0.12
    q = [V((x - a, y - a, 0.0125)), V((x + a, y - a, 0.0125)), V((x + a, y + a, 0.0125)), V((x - a, y + a, 0.0125))]
    mb.poly(q, 0, normal_dir=(0, 0, 1))
    mb.build([P["exit"]])
    text("Exit_text", "EXIT", (x, y - 0.05, 0.016), (0, 0, 0), 0.42, P["charcoal"][0])


def build(P, shot):
    folded_box(P)
    tray(P)
    exit_pad(P)
