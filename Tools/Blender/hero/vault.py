"""H1b vault: a FEW huge planes + a deep stepped twist-fold skylight shaft.

ring A  z = 3.0   wall tops (from room_shell). Fans from ring B onto the straight wall tops are coplanar -> one
                  big calm plane per fan.
ring B  z = 4.35  8 points: corners pushed out on the diagonal, mid-sides; 0.5-0.8 m BEHIND the wall planes
ring C  z = 5.7   square, half 2.7, rotated 24 deg (twist) -> 8 big alternating triangles
ring D  z = 6.45  square, half 1.55, rotated 45 deg -> skylight mouth
shaft   3 steps, each = a horizontal ledge (ring rotated +-25 deg, inset) + a short wall, up to z 7.9, open to sky
Tone per plane (from the face normal), so coplanar fans never show seams.
"""
import math

import layout as L
from common import MeshBuf, V

ROOM_C = V((0, 0, 2.0))


def _ang(p):
    return math.atan2(p.y, p.x)


def _sorted_cw(ring, a0=None):
    a0 = _ang(ring[0]) if a0 is None else a0
    return sorted(ring, key=lambda p: (a0 - _ang(p)) % (2 * math.pi))


def _tone(a, b, c, k):
    n = (b - a).cross(c - a)
    if n.length < 1e-9:
        return 0
    n.normalize()
    h = round(math.degrees(math.atan2(n.y, n.x)) / 15.0) + 7 * round(n.z * 4)
    return (h + k) % 2


def stitch(mb, P, Q, toward, k=0, fixed=None):
    """Loft ring P to ring Q (any counts) by angle. Material = per-plane tone unless `fixed`."""
    a0 = _ang(P[0])
    prog = lambda p: (a0 - _ang(p)) % (2 * math.pi)
    Q = sorted(Q, key=prog)
    n, m = len(P), len(Q)
    tp = [prog(p) for p in P] + [2 * math.pi]
    tq = [prog(q) for q in Q] + [prog(Q[0]) + 2 * math.pi]
    i = j = 0
    while i < n or j < m:
        adv_p = j >= m or (i < n and tp[i + 1] <= tq[j + 1])
        a, b = P[i % n], Q[j % m]
        if adv_p:
            c = P[(i + 1) % n]
            i += 1
        else:
            c = Q[(j + 1) % m]
            j += 1
        mat = fixed if fixed is not None else _tone(a, b, c, k)
        mb.poly([a, b, c], mat, toward=toward(a, b, c))


def square(half, z, rot_deg, n_side=1, dz=None):
    r = math.radians(rot_deg)
    out = []
    corners = [(-half, half), (half, half), (half, -half), (-half, -half)]
    for s in range(4):
        (x0, y0), (x1, y1) = corners[s], corners[(s + 1) % 4]
        for k in range(n_side):
            t = k / n_side
            x, y = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
            zz = z + (dz[(s * n_side + k) % len(dz)] if dz else 0.0)
            out.append(V((x * math.cos(r) - y * math.sin(r), x * math.sin(r) + y * math.cos(r), zz)))
    return out


def _scaled(ring, sx, sy):
    return [V((p.x * sx, p.y * sy, p.z)) for p in ring]


def build_vault(P, ringA):
    """Rings C / D and the shaft are designed for the 8 x 8 hero room and scaled to the room's plan (ring C along
    each axis, the skylight mouth and shaft uniformly by the shorter side, so the shaft stays square). Every height is
    shifted by the room's height - 4 m (layout.H_SHIFT, 0 for 4 m rooms). Flat-ceiling rooms (layout.FLAT_CEILING)
    get room_shell.build_ceiling instead and return (ceiling, None)."""
    if L.FLAT_CEILING:
        import room_shell
        return room_shell.build_ceiling(P), None
    mb = MeshBuf("Vault")
    sx, sy = L.RX / L.ROOM, L.RY / L.ROOM
    sm = min(sx, sy)
    ringB = []
    for wi, key in enumerate(L.ORDER):
        w = L.WALLS[key]
        prev = L.WALLS[L.ORDER[(wi - 1) % 4]]
        ringB.append(w.P(0.0, 4.55 + L.H_SHIFT) + (w.OUT + prev.OUT) * 0.55)       # corner
        n = w.length
        if n < 11.0:
            ringB.append(w.P(n / 2 + (0.6 if wi % 2 else -0.6), 4.2 + L.H_SHIFT, 0.75))   # mid-side, off-centre for asymmetry
        else:   # long wall: two mid points, alternating height
            ringB.append(w.P(n / 3 + (0.4 if wi % 2 else -0.4), 4.25 + L.H_SHIFT, 0.75))
            ringB.append(w.P(2 * n / 3 + (0.4 if wi % 2 else -0.4), 4.4 + L.H_SHIFT, 0.7))
    ringA = _sorted_cw(ringA)
    ringB = _sorted_cw(ringB, _ang(ringA[0]))
    inward = lambda a, b, c: ROOM_C
    stitch(mb, ringA, ringB, inward, 0)
    ringC = _scaled(square(2.75, 5.7 + L.H_SHIFT, 24, 1, dz=(0.0, 0.18, -0.1, 0.12)), sx, sy)
    ringD = _scaled(square(1.55, 6.45 + L.H_SHIFT, 45 + 8), sm, sm)
    look = lambda a, b, c: V((0, 0, 1.5))
    stitch(mb, ringB, _sorted_cw(ringC), look, 1)
    stitch(mb, _sorted_cw(ringC), _sorted_cw(ringD), look, 0)
    # stepped shaft: ledge (horizontal, facing down) + riser (facing the axis), alternate twist
    shaft_mb = MeshBuf("SkyShaft")
    lower = ringD
    z, half, rot = 6.45 + L.H_SHIFT, 1.55 * sm, 53.0
    for step in range(3):
        half_in = half * 0.8
        rot_in = rot + (28 if step % 2 == 0 else -28)
        ledge = square(half_in, z, rot_in)
        stitch(shaft_mb, _sorted_cw(lower), _sorted_cw(ledge), lambda a, b, c: V((0, 0, -5)), step)
        top = square(half_in, z + 0.48, rot_in + (10 if step % 2 else -10))
        axis = lambda a, b, c: V((0, 0, (a.z + b.z + c.z) / 3))
        stitch(shaft_mb, _sorted_cw(ledge), _sorted_cw(top), axis, step + 1)
        lower, z, half, rot = top, z + 0.48, half_in, rot_in
    vault_ob = mb.build(P["vault"], solidify=0.012)
    shaft_mb.build(P["vault"], solidify=0.01)
    return vault_ob, lower
