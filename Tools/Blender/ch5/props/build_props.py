"""Chapter 5 (Boullee_v1) props for the mirror + shadow-bridge mechanic (contract Ch5_Mechanics_Contract.md §3, art
task A2): mirror, crank, shadow casters (piers) and the pit-edge coping kit. Made in Blender, exported as FBX for the
Art/Models importer (ModuleImportPostprocessor: metres 1:1, no materials, authored normals).

  Blender -b --factory-startup -P Tools/Blender/ch5/props/build_props.py -- [--out Assets/_Project/Art/Models/Ch5/Props]
        [--caster 1.6x1.6x9 --caster 1.2x1.2x6 ...] [--pit-depth 8] [--ao-samples 256]
        [--preview <dir>] [--preview-only] [--samples 160]
  One command for everything: Tools/Blender/ch5/props/build_all.sh

Vertex layout = SHD_Boullee_Compiled's (bgeom.py), so the props also draw (unlit by the sun) in the room shader:
  COLOR      tint (sRGB bytes)
  UV0 "Tex"  texture coordinates in repeats (texture ids as bpal.TEXTURES: 0 Ashlar, 1 Smooth, 7 none)
  UV1 "Light" (ao, ao)            ambient occlusion baked in Cycles (prop + a ground plane; never directional light:
  UV3 "VL"    (ao, 0)              the props move / are placed anywhere)
  UV2 "Id"   (texture id, surface mode): 4 stone, 5 bronze (metal), 6 mirror (polished metal)
SHD_Boullee_Prop (Art/Shaders) is the shader written for this layout: texture x tint x (ambient SH + main light x
shadow) x ao, metals with GGX + reflection probe. Axes: Blender x = Unity x, Blender y = Unity z, Blender z = Unity y.
"""
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "../../../.."))
sys.path.insert(0, os.path.join(HERE, "../boullee"))

import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import bgeom as G  # noqa: E402
import bpal as P  # noqa: E402

V = Vector
TAU = 2 * math.pi
STONE, METAL, MIRROR = P.VERTEX, 5, 6
TEXDIR = os.path.join(ROOT, "Assets/_Project/Art/Textures/Boullee")

# Prop keys (added to the room palette at run time; bpal.py itself is unchanged so compiled rooms stay valid).
P.KEYS.update({
    "p_ashlar": (P.TEX["Ashlar"], "#ADA493", (0.8, 0.45)),
    "p_pier": (P.TEX["Ashlar"], "#AFA695", (1.6, 0.8)),
    "p_plinth": (P.TEX["Smooth"], "#A69D8C", 1.5),
    "p_smooth": (P.TEX["Smooth"], "#D4CCBB", 1.5),
    "p_band": (P.FLAT, "#3A3632", None),
    "p_tick": (P.FLAT, "#CDBF9F", None),
    "p_bronze": (P.TEX["Smooth"], "#BCA680", 0.8),        # A7: desaturated brass (hue ~40 deg; A4 #CDB17A)
    "p_bronze_dark": (P.TEX["Smooth"], "#9E8C6A", 0.8),   # A7: A4 #B89E6E
    "p_mirror": (P.FLAT, "#D9DDE0", None),
    "p_signal": (P.TEX["Smooth"], "#C8322B", 0.8),
    "p_post": (P.TEX["Smooth"], "#D0C7B6", 1.5),
    "p_coping": (P.TEX["Smooth"], "#DAD2C2", 2.0),
    "p_pit": (P.TEX["Smooth"], "#4F4941", 3.0),
    "p_pit_course": (P.FLAT, "#2F2B26", None),
    # A4: polished dark stone (prop shader mode 7) and the door frame's bronze / red-lacquered bronze
    "p_dark": (P.TEX["Dark"], "#38342F", 0.9),
    "p_frame_bronze": (P.TEX["Smooth"], "#D4B880", 0.6),
    "p_frame_red": (P.TEX["Smooth"], "#B3312A", 0.6),
    "p_gilt": (P.TEX["Smooth"], "#EAD39A", 0.6),
    # A7 (Ch5_A7_Plan P2.1): the door's state colour is an enamel / coloured-stone LINING of the opening's reveal (the
    # 4-6 cm faces inside the frame), the outer moulding stays brass: Signal Red = reconfigurable, Navy = fixed; a red
    # keystone over a reconfigurable door. Brass desaturated to hue ~40 deg (P3.5).
    "p_lining_red": (P.TEX["Smooth"], "#B8302C", 0.6),
    # A14 (Ch5_A14_Plan P1.6): near, the polished navy read as a saturated royal-blue strip with reflection stripes;
    # a darker, greyer navy enamel, matte (STONE mode, see build_door_frame), larger texture repeat
    "p_lining_navy": (P.TEX["Smooth"], "#303D62", 1.2),
    "p_brass": (P.TEX["Smooth"], "#B9A47E", 0.6),
    "p_brass_dark": (P.TEX["Smooth"], "#9A8866", 0.8),
    # A7 (P2.5): the plaque is dressed limestone with incised letters and a brass fillet (not a polished black board)
    # A11 (Ch5_A11_Plan P2.5): the attic's own stone (bpal surround), so the plaque reads as the inscribed field of the
    # attic, not a pale card in a dark box
    "p_plaque": (P.TEX["Smooth"], "#B4B0A8", 0.9),
    # A7 (P3.8): the casters' dressed limestone (the chapter's stone; detail by grooves, not colour bands)
    "p_caster": (P.TEX["Ashlar"], "#AAA69E", (1.2, 0.6)),
    "p_caster_dressed": (P.TEX["Smooth"], "#B6B2AA", 1.5),
})
POLISH = 7     # prop shader mode: polished dark stone (diffuse + clear-coat reflection)


class TBuf(G.Buf):
    """A bgeom buffer with a current transform (applied to every polygon added)."""

    def __init__(self, name):
        super().__init__(name)
        self.M = Matrix.Identity(4)

    def poly(self, pts, key, uv0, normal=None, mode=P.BAKED, chart=None, luv=None, smooth=False):
        pts = [self.M @ V(p) for p in pts]
        # A4 QA: a lathe segment that reaches the axis (r = 0) gives quads with two coincident corners; drop the
        # duplicate so the fan is made of clean triangles (no zero-length edges / broken winding at the centre)
        if len(pts) > 3:
            keep = [i for i in range(len(pts)) if (pts[i] - pts[i - 1]).length > 1e-7]
            if len(keep) < len(pts):
                if len(keep) < 3:
                    return
                pts = [pts[i] for i in keep]
                uv0 = [uv0[i] for i in keep] if uv0 is not None else None
                luv = [luv[i] for i in keep] if luv is not None else None
        if normal is not None:
            normal = self.M.to_3x3() @ V(normal)
        super().poly(pts, key, uv0, normal, mode, chart, luv, smooth)


def at(buf, M):
    buf.M = M
    return buf


# ------------------------------------------------------------------------------------------------ shapes

def lathe(buf, segs, n=48, mode=STONE):
    G.lathe(buf, segs, n, [(0.0, TAU)], buf.name, mode=mode, smooth=True)


def cyl(buf, r, z0, z1, key, n=48, mode=STONE, top=True, bottom=True):
    segs = [(r, z0, r, z1, key, -1, 0)]
    if top:
        segs.append((0.0, z1, r, z1, key, 1, 0))
    if bottom:
        segs.append((0.0, z0, r, z0, key, -1, 0))
    lathe(buf, segs, n, mode)


def ring(buf, r_in, r_out, z0, z1, key, n=64, mode=STONE, key_out=None):
    lathe(buf, [(r_out, z0, r_out, z1, key_out or key, -1, 0), (r_in, z0, r_in, z1, key, 1, 0),
                (r_in, z1, r_out, z1, key, 1, 0), (r_in, z0, r_out, z0, key, -1, 0)], n, mode)


def box(buf, lo, hi, key, mode=STONE, skip=()):
    lo, hi = V(lo), V(hi)
    G.box(buf, (lo + hi) / 2, hi - lo, key, mode, skip)


def column_box(buf, hx, hy, bands, key_top=None, mode=STONE, bottom=True):
    """A square-section solid (|x| <= hx, |y| <= hy) made of stacked bands [(z0, z1, key)]: every side face is split at
    the band heights (coplanar, so the silhouette is exactly the box); texture v is measured from the base so courses
    run on; the top face takes key_top (default: the last band's key)."""
    z_base = bands[0][0]
    for (z0, z1, key) in bands:
        t = P.tile(key)
        for (n, a, off) in (((1, 0, 0), (0, 1, 0), hx), ((-1, 0, 0), (0, -1, 0), hx),
                            ((0, 1, 0), (-1, 0, 0), hy), ((0, -1, 0), (1, 0, 0), hy)):
            n, a = V(n), V(a)
            half = hy if abs(n.x) > 0.5 else hx
            c = n * off
            pts = [c - a * half + V((0, 0, z0)), c + a * half + V((0, 0, z0)),
                   c + a * half + V((0, 0, z1)), c - a * half + V((0, 0, z1))]
            if t:
                uu = [(-half, z0), (half, z0), (half, z1), (-half, z1)]
                uv = [((u + half) / t[0], (z - z_base) / t[1]) for (u, z) in uu]
            else:
                uv = [(0, 0)] * 4
            buf.poly(pts, key, uv, n, mode)
    ztop = bands[-1][1]
    kt = key_top or bands[-1][2]
    t = P.tile(kt)
    top = [V((-hx, -hy, ztop)), V((hx, -hy, ztop)), V((hx, hy, ztop)), V((-hx, hy, ztop))]
    buf.poly(top, kt, [(p.x / t[0], p.y / t[1]) for p in top] if t else [(0, 0)] * 4, (0, 0, 1), mode)
    if bottom:
        kb = bands[0][2]
        t = P.tile(kb)
        bot = [V((-hx, -hy, z_base)), V((hx, -hy, z_base)), V((hx, hy, z_base)), V((-hx, hy, z_base))]
        buf.poly(bot, kb, [(p.x / t[0], p.y / t[1]) for p in bot] if t else [(0, 0)] * 4, (0, 0, -1), mode)


def rot_x(deg):
    return Matrix.Rotation(math.radians(deg), 4, "X")


def rot_z(deg):
    return Matrix.Rotation(math.radians(deg), 4, "Z")


def tr(x, y, z):
    return Matrix.Translation((x, y, z))


# ------------------------------------------------------------------------------------------------ objects

def make(buf, pivot=(0, 0, 0), parent=None):
    """Mesh object from a buffer built in prop space, with its origin moved to pivot (prop space). A child's local
    position is its pivot minus the parent's pivot (props are built unrotated)."""
    pivot = V(pivot)
    buf.verts = [v - pivot for v in buf.verts]
    ob = buf.build()
    me = ob.data
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.set_sharp_from_angle(angle=math.radians(38))
    me.update()
    ob["pivot"] = tuple(pivot)
    if parent is None:
        ob.location = pivot
    else:
        ob.parent = parent
        ob.matrix_parent_inverse = Matrix.Identity(4)
        ob.location = pivot - V(parent["pivot"])
    return ob


# Mirror (contract §3.2: tilt = elevation of the normal, yaw 0 = facing +Z (Unity); MirrorNormal(t, y))
MIRROR_R = 1.22           # outer radius of the bronze rim (2.44 m disc)
FACE_R = 1.10
YAW_Z = 1.16              # top of the stone pedestal = yaw bearing plane
CENTRE_Z = 2.90           # trunnion axis = mirror centre (clears the fork crossbar at tilt 0)
ARM_X = 1.42


def build_mirror():
    base = TBuf("Mirror_Base")
    # 2026-11-27 playtest: the square two-step plinth (half 1.6 / 1.38 m) went; the drum stands on an octagonal dais
    # (SM_Ch5_MirrorDais_<cm>, build_dais) that reaches the floor, matching the gameplay dais collider
    lathe(base, [(1.0, 0.4, 1.0, 1.02, "p_post", -1, 0), (0.0, 1.02, 0.84, 1.02, "p_smooth", 1, 0)], 64)   # the band ring closes 0.84-1.0
    # the dark band ring: its inner wall closes onto the pedestal's top disc, only its overhang has an underside
    lathe(base, [(1.03, 1.02, 1.03, 1.12, "p_band", -1, 0), (0.84, 1.02, 0.84, 1.12, "p_band", 1, 0),
                 (0.84, 1.12, 1.03, 1.12, "p_band", 1, 0), (1.0, 1.02, 1.03, 1.02, "p_band", -1, 0)], 64)
    # yaw scale: a tick every 5 degrees on the dark band, a long one every 15
    for k in range(72):
        long = k % 3 == 0
        at(base, rot_z(k * 5))
        box(base, (-0.008, 1.025, 1.035 if long else 1.06), (0.008, 1.036, 1.112), "p_tick", skip=("-y",))
        at(base, Matrix.Identity(4))
    ring(base, 0.70, 0.86, 1.12, YAW_Z, "p_bronze_dark", 64, METAL)

    yaw = TBuf("Mirror_Yaw")
    cyl(yaw, 0.82, YAW_Z, YAW_Z + 0.14, "p_bronze", 64, METAL, bottom=False)   # sits on the bearing ring
    # pointer over the tick scale (+Y = Unity +Z = the mirror's yaw-0 facing)
    box(yaw, (-0.03, 0.80, YAW_Z + 0.02), (0.03, 1.06, YAW_Z + 0.08), "p_bronze_dark", METAL)
    box(yaw, (-0.012, 1.04, YAW_Z - 0.05), (0.012, 1.068, YAW_Z + 0.088), "p_bronze_dark", METAL)
    cz0, cz1 = YAW_Z + 0.14, YAW_Z + 0.40
    box(yaw, (-ARM_X - 0.12, -0.20, cz0), (ARM_X + 0.12, 0.20, cz1), "p_bronze_dark", METAL)
    for s in (-1, 1):
        x0, x1 = sorted((s * (ARM_X - 0.12), s * (ARM_X + 0.12)))
        box(yaw, (x0, -0.20, cz1), (x1, 0.20, CENTRE_Z + 0.22), "p_bronze_dark", METAL, skip=("-z",))
        # bearing housing on the trunnion axis, outside the arm
        at(yaw, tr(s * (ARM_X + 0.12), 0, CENTRE_Z) @ Matrix.Rotation(math.radians(90 * s), 4, "Y"))
        cyl(yaw, 0.19, 0.0, 0.06, "p_bronze", 40, METAL, bottom=False)
        cyl(yaw, 0.10, 0.06, 0.10, "p_bronze_dark", 32, METAL, bottom=False)
        at(yaw, Matrix.Identity(4))
    # a dark lintel-like band along the crossbar (Boullee: stone colours on the metal too, no ornament)
    box(yaw, (-ARM_X - 0.132, -0.212, cz1 - 0.07), (ARM_X + 0.132, 0.212, cz1 - 0.04), "p_bronze", METAL)

    tilt = TBuf("Mirror_Tilt")
    # disc axis along +Y (Unity +Z); built round z then turned (+z -> +y)
    at(tilt, tr(0, 0, CENTRE_Z) @ rot_x(-90))
    lathe(tilt, [(FACE_R, 0.04, MIRROR_R, 0.04, "p_bronze", 1, 0),                # front lip
                 (MIRROR_R, -0.10, MIRROR_R, 0.04, "p_bronze", -1, 0),            # rim side
                 (FACE_R, 0.012, FACE_R, 0.04, "p_bronze_dark", 1, 0),            # step down to the glass
                 (0.86, -0.185, MIRROR_R, -0.10, "p_bronze_dark", -1, 0),         # back cone, outer
                 (0.40, -0.30, 0.86, -0.215, "p_bronze_dark", -1, 0),             # back cone, inner
                 (0.0, -0.34, 0.40, -0.30, "p_bronze", -1, 0)], 96, METAL)        # back boss
    # a concentric step ring on the back (reads the disc's turn without ornament)
    lathe(tilt, [(0.86, -0.215, 0.86, -0.185, "p_bronze_dark", -1, 0)], 72, METAL)
    # trunnions along X
    for s in (-1, 1):
        at(tilt, tr(s * (MIRROR_R - 0.04), 0, CENTRE_Z) @ Matrix.Rotation(math.radians(90 * s), 4, "Y"))
        cyl(tilt, 0.075, 0.0, ARM_X - MIRROR_R + 0.14, "p_bronze_dark", 24, METAL, bottom=False)
    at(tilt, Matrix.Identity(4))

    # the polished face (surface mode 6) is part of Mirror_Tilt: the FBX exporter's baked axis conversion breaks a
    # third hierarchy level, and SHD_Boullee_Prop tells the face from the bronze by its mode anyway
    at(tilt, tr(0, 0, CENTRE_Z) @ rot_x(-90))
    lathe(tilt, [(0.0, 0.012, FACE_R, 0.012, "p_mirror", 1, 0)], 72, MIRROR)
    at(tilt, Matrix.Identity(4))

    ob_base = make(base)
    ob_yaw = make(yaw, (0, 0, YAW_Z))
    ob_tilt = make(tilt, (0, 0, CENTRE_Z), ob_yaw)
    return "SM_Ch5_Mirror", [ob_base, ob_yaw, ob_tilt]


# ------------------------------------------------------------------------------------------------ c5-look3 mirrors
# User 2026-11-29: one mechanism, three instruments. The same drum, yaw scale, disc, trunnion axis (CENTRE_Z) and object
# hierarchy (Mirror_Base / Mirror_Yaw / Mirror_Tilt, the face in prop mode 6) as SM_Ch5_Mirror, so the style, the
# planar reflection and BoulleeMirrorArt treat every variant alike; only the yoke differs:
#   _H (H1): a wide bronze yoke with gussets and an altitude quadrant: the hall's public instrument; worn (oxide on
#            the bronze axle and bearings);
#   _D (D2): sunk in a low, thick stone seat cut round the disc (at D_TILT): only the face and the axle show;
#   _N (N5): a thin graduated bronze arc under the disc: the silhouette of an astronomical instrument.
# The cranks keep one handle (SM_Ch5_Crank_Low; H1's is the worn copy, same geometry).
D_TILT = 33.5             # Level_C5_Monument M_D tilt: the seat's sloped back follows the disc at this tilt
OXIDE = "p_oxide"
P.KEYS.update({
    "p_oxide": (P.TEX["Smooth"], "#4C5449", 0.5),        # dark oxidised bronze (matte, read as stone mode)
    "p_brass_worn": (P.TEX["Smooth"], "#E6CF98", 0.5),   # hand-polished brass (the crank's knob and tyre)
    "p_polished": (P.TEX["Dark"], "#D9D4C8", 0.9),       # the obelisk's polished arris (low-roughness texture)
    "p_lit": (P.TEX["Smooth"], "#A8A193", 0.9),           # the west bank's pilaster: pale, below clipping in the mirror's light
    "p_relief": (P.TEX["Smooth"], "#D8D2C4", 0.9),        # the north-west landing's edge and stone moon
    "p_seat": (P.TEX["Ashlar"], "#9C978D", (1.0, 0.5)),  # the crypt mirror's stone seat (a shade darker than the casters)
})


def _hull(buf, pts, key, mode):
    """A convex solid from a bottom polygon and a top polygon of the same corner count (pts = bottom + top)."""
    n = len(pts) // 2
    bot, top = pts[:n], pts[n:]
    c = sum((V(p_) for p_ in pts), V()) / len(pts)
    t = P.tile(key) or (1.0, 1.0)
    def face(q):
        q = [V(p_) for p_ in q]
        fc = sum(q, V()) / len(q)
        nrm = (q[1] - q[0]).cross(q[2] - q[0])
        if nrm.dot(fc - c) < 0:
            nrm = -nrm
        nrm.normalize()
        a = V((1, 0, 0)) if abs(nrm.x) < 0.9 else V((0, 1, 0))
        u_ = nrm.cross(a).normalized()
        w_ = nrm.cross(u_)
        buf.poly(q, key, [(p_.dot(u_) / t[0], p_.dot(w_) / t[1]) for p_ in q], tuple(nrm), mode)
    face(bot)
    face(top)
    for k in range(n):
        face([bot[k], bot[(k + 1) % n], top[(k + 1) % n], top[k]])


def _patch_cyl(buf, axis_o, axis_d, r, a0, a1, l0, l1, key, mode=STONE, seg=3):
    """A thin patch on a cylinder's side (radius r about axis_o + axis_d * l), angles a0..a1 (rad), length l0..l1."""
    axis_d = V(axis_d).normalized()
    e1 = axis_d.orthogonal().normalized()
    e2 = axis_d.cross(e1)
    for k in range(seg):
        b0, b1 = a0 + (a1 - a0) * k / seg, a0 + (a1 - a0) * (k + 1) / seg
        r0 = (e1 * math.cos(b0) + e2 * math.sin(b0)) * r
        r1 = (e1 * math.cos(b1) + e2 * math.sin(b1)) * r
        o = V(axis_o)
        q = [o + axis_d * l0 + r0, o + axis_d * l0 + r1, o + axis_d * l1 + r1, o + axis_d * l1 + r0]
        buf.poly(q, key, [(0, 0)] * 4, tuple((r0 + r1).normalized()), mode)


def _oxide(buf, rng, axis_o, axis_d, r, length, n):
    """n dark oxide spots (2 mm proud) scattered over a bronze cylinder's side."""
    for _ in range(n):
        a = rng.uniform(0, TAU)
        da = rng.uniform(0.25, 0.55)
        l0 = rng.uniform(0.0, max(0.0, length - 0.06))
        _patch_cyl(buf, axis_o, axis_d, r + 0.002, a, a + da, l0, l0 + rng.uniform(0.025, 0.06), OXIDE)


def _mirror_base(oxide=None):
    """SM_Ch5_Mirror's drum, band, yaw scale and bearing ring (unchanged), with optional oxide on the bearing ring."""
    base = TBuf("Mirror_Base")
    lathe(base, [(1.0, 0.4, 1.0, 1.02, "p_post", -1, 0), (0.0, 1.02, 0.84, 1.02, "p_smooth", 1, 0)], 64)
    lathe(base, [(1.03, 1.02, 1.03, 1.12, "p_band", -1, 0), (0.84, 1.02, 0.84, 1.12, "p_band", 1, 0),
                 (0.84, 1.12, 1.03, 1.12, "p_band", 1, 0), (1.0, 1.02, 1.03, 1.02, "p_band", -1, 0)], 64)
    for k in range(72):
        long = k % 3 == 0
        at(base, rot_z(k * 5))
        box(base, (-0.008, 1.025, 1.035 if long else 1.06), (0.008, 1.036, 1.112), "p_tick", skip=("-y",))
        at(base, Matrix.Identity(4))
    ring(base, 0.70, 0.86, 1.12, YAW_Z, "p_bronze_dark", 64, METAL)
    if oxide is not None:
        _oxide(base, oxide, (0, 0, 1.12), (0, 0, 1), 0.86, YAW_Z - 1.12, 14)
    return base


def _mirror_tilt(arm_x, oxide=None):
    """SM_Ch5_Mirror's disc (rim, back cone, polished face) with trunnions out to arm_x + 0.10."""
    tilt = TBuf("Mirror_Tilt")
    at(tilt, tr(0, 0, CENTRE_Z) @ rot_x(-90))
    lathe(tilt, [(FACE_R, 0.04, MIRROR_R, 0.04, "p_bronze", 1, 0),
                 (MIRROR_R, -0.10, MIRROR_R, 0.04, "p_bronze", -1, 0),
                 (FACE_R, 0.012, FACE_R, 0.04, "p_bronze_dark", 1, 0),
                 (0.86, -0.185, MIRROR_R, -0.10, "p_bronze_dark", -1, 0),
                 (0.40, -0.30, 0.86, -0.215, "p_bronze_dark", -1, 0),
                 (0.0, -0.34, 0.40, -0.30, "p_bronze", -1, 0)], 96, METAL)
    lathe(tilt, [(0.86, -0.215, 0.86, -0.185, "p_bronze_dark", -1, 0)], 72, METAL)
    length = arm_x - MIRROR_R + 0.14
    for s in (-1, 1):
        at(tilt, tr(s * (MIRROR_R - 0.04), 0, CENTRE_Z) @ Matrix.Rotation(math.radians(90 * s), 4, "Y"))
        cyl(tilt, 0.075, 0.0, length, "p_bronze_dark", 24, METAL, bottom=False)
        at(tilt, Matrix.Identity(4))
        if oxide is not None:
            _oxide(tilt, oxide, (s * (MIRROR_R - 0.04), 0, CENTRE_Z), (s, 0, 0), 0.075, length, 5)
    at(tilt, tr(0, 0, CENTRE_Z) @ rot_x(-90))
    lathe(tilt, [(0.0, 0.012, FACE_R, 0.012, "p_mirror", 1, 0)], 72, MIRROR)
    at(tilt, Matrix.Identity(4))
    return tilt


def _yaw_pointer(yaw, z0=YAW_Z):
    box(yaw, (-0.03, 0.80, z0 + 0.02), (0.03, 1.06, z0 + 0.08), "p_bronze_dark", METAL)
    box(yaw, (-0.012, 1.04, z0 - 0.05), (0.012, 1.068, z0 + 0.088), "p_bronze_dark", METAL)


def _finish_mirror(name, base, yaw, tilt):
    ob_base = make(base)
    ob_yaw = make(yaw, (0, 0, YAW_Z))
    ob_tilt = make(tilt, (0, 0, CENTRE_Z), ob_yaw)
    return name, [ob_base, ob_yaw, ob_tilt]


def build_mirror_h():
    """H1: the hall's public instrument: a broad bronze yoke (a deep crossbar, tapering arms braced by gussets), big
    bearing housings and an altitude quadrant on the east arm; oxide spots on the axle and the bearing ring."""
    import random
    rng = random.Random(51)
    base = _mirror_base(oxide=rng)
    yaw = TBuf("Mirror_Yaw")
    cyl(yaw, 0.82, YAW_Z, YAW_Z + 0.14, "p_bronze", 64, METAL, bottom=False)
    _yaw_pointer(yaw)
    AX = 1.44
    cz0, cz1 = YAW_Z + 0.14, YAW_Z + 0.46
    box(yaw, (-1.70, -0.34, cz0), (1.70, 0.34, cz1), "p_bronze_dark", METAL)
    box(yaw, (-1.712, -0.352, cz1 - 0.09), (1.712, 0.352, cz1 - 0.05), "p_bronze", METAL)
    for s in (-1, 1):
        x0, x1 = sorted((s * (AX - 0.12), s * (AX + 0.12)))
        zt = CENTRE_Z + 0.26
        _hull(yaw, [(x0, -0.34, cz1), (x1, -0.34, cz1), (x1, 0.34, cz1), (x0, 0.34, cz1),
                    (x0, -0.17, zt), (x1, -0.17, zt), (x1, 0.17, zt), (x0, 0.17, zt)], "p_bronze_dark", METAL)
        # gusset from the crossbar's end up the arm's outer face
        xo, xe = s * (AX + 0.12), s * 1.70
        for gy in (-0.20, 0.20):
            tri = [(xo, cz1), (xe, cz1), (xe, cz1 + 0.02), (xo, cz1 + 0.78)]
            _hull(yaw, [(x, gy - 0.03, z) for (x, z) in tri] + [(x, gy + 0.03, z) for (x, z) in tri],
                  "p_bronze", METAL)
        # bearing housing on the trunnion axis, outside the arm (larger than the A2 mirror's)
        at(yaw, tr(s * (AX + 0.12), 0, CENTRE_Z) @ Matrix.Rotation(math.radians(90 * s), 4, "Y"))
        cyl(yaw, 0.24, 0.0, 0.07, "p_bronze", 40, METAL, bottom=False)
        cyl(yaw, 0.12, 0.07, 0.12, "p_bronze_dark", 32, METAL, bottom=False)
        at(yaw, Matrix.Identity(4))
        _oxide(yaw, rng, (s * (AX + 0.12), 0, CENTRE_Z), (s, 0, 0), 0.24, 0.07, 6)
    # altitude quadrant on the east arm's outer face (a sector plate with a tick every 10 degrees)
    xq = AX + 0.12 + 0.07 + 0.012
    RQ, nq = 0.62, 18
    for k in range(nq):
        a0, a1 = math.radians(-100 + 90 * k / nq), math.radians(-100 + 90 * (k + 1) / nq)
        p0 = V((xq, RQ * math.cos(a0), CENTRE_Z + RQ * math.sin(a0)))
        p1 = V((xq, RQ * math.cos(a1), CENTRE_Z + RQ * math.sin(a1)))
        o = V((xq, 0, CENTRE_Z))
        _hull(yaw, [o + V((-0.012, 0, 0)), p0 + V((-0.012, 0, 0)), p1 + V((-0.012, 0, 0)),
                    o + V((0.004, 0, 0)), p0 + V((0.004, 0, 0)), p1 + V((0.004, 0, 0))], "p_bronze", METAL)
    for k in range(10):
        a = math.radians(-100 + 10 * k)
        c_, s_ = math.cos(a), math.sin(a)
        r0 = RQ - (0.10 if k % 3 == 0 else 0.06)
        p0, p1 = V((xq + 0.006, r0 * c_, CENTRE_Z + r0 * s_)), V((xq + 0.006, (RQ - 0.012) * c_, CENTRE_Z + (RQ - 0.012) * s_))
        tv = V((0, -s_, c_)) * 0.006
        yaw.poly([p0 - tv, p1 - tv, p1 + tv, p0 + tv], "p_tick", [(0, 0)] * 4, (1, 0, 0), STONE)
    return _finish_mirror("SM_Ch5_Mirror_H", base, yaw, _mirror_tilt(AX, oxide=rng))


def build_mirror_d():
    """D2: the crypt's hidden mechanism: a low, thick stone drum (radius SEAT_R: inside the reach of the player's eye
    beside the dais collider) cut by the mirror's own plane (at D_TILT); the disc is sunk in a round well in the cut,
    its face flush with the stone, so only the face and the ends of the axle show."""
    base = _mirror_base()
    yaw = TBuf("Mirror_Yaw")
    _yaw_pointer(yaw)
    R, Z0, ZL, ZT, OFF, WELL, n = 1.28, 1.36, 1.86, 4.02, 0.045, 1.235, 96
    t = math.radians(D_TILT)
    ct, st = math.cos(t), math.sin(t)
    lathe(yaw, [(0.88, YAW_Z + 0.01, R, Z0, "p_caster_dressed", -1, 0)], n)       # a corbel down to the yaw bearing
    at_plane = lambda x, w: V((x, OFF * ct - w * st, CENTRE_Z + OFF * st + w * ct))
    w_of = lambda z: (z - CENTRE_Z - OFF * st) / ct
    wl, wt = w_of(ZL), w_of(ZT)
    def inside(x, w):
        y = OFF * ct - w * st
        return wl <= w <= wt and x * x + y * y <= R * R
    corners = []
    for w in (wl, wt):
        x = math.sqrt(R * R - at_plane(0, w).y ** 2)
        corners += [(x, w), (-x, w)]
    angles = sorted([TAU * k / n for k in range(n)] + [math.atan2(w, x) % TAU for (x, w) in corners])
    outline = []
    for a in angles:
        exact = [c for c in corners if abs(math.atan2(c[1], c[0]) % TAU - a) < 1e-9]
        if exact:
            outline.append(exact[0])
            continue
        lo, hi = 0.0, 3.0
        for _ in range(48):
            m = (lo + hi) / 2
            lo, hi = (m, hi) if inside(m * math.cos(a), m * math.sin(a)) else (lo, m)
        outline.append((lo * math.cos(a), lo * math.sin(a)))
    ts = P.tile("p_seat")
    td = P.tile("p_caster_dressed")
    for k in range(len(angles)):
        j = (k + 1) % len(angles)
        q2 = [(WELL * math.cos(angles[k]), WELL * math.sin(angles[k])), outline[k], outline[j],
              (WELL * math.cos(angles[j]), WELL * math.sin(angles[j]))]
        yaw.poly([at_plane(*q) for q in q2], "p_caster_dressed", [(x / td[0], w / td[1]) for (x, w) in q2],
                 (0, ct, st), STONE)
    # the drum's side: its top edge follows the cut (the same points), flat over the back and the front ledge
    tops = {}
    for (x, w) in outline:
        q = at_plane(x, w)
        if abs(math.hypot(q.x, q.y) - R) < 1e-4:
            tops[round(math.atan2(q.y, q.x) % TAU, 6)] = q.z
    tc = sorted(math.atan2(at_plane(x, w).y, x) % TAU for (x, w) in corners)     # front pair, then back pair
    for (a0, a1, z) in ((tc[0], tc[1], ZL), (tc[2], tc[3], ZT)):
        for k in range(1, 32):
            tops[round(a0 + (a1 - a0) * k / 32, 6)] = z
    th = sorted(tops)
    for k in range(len(th)):
        a0, a1 = th[k], th[(k + 1) % len(th)]
        z0, z1 = tops[a0], tops[a1]
        e1 = a1 if a1 > a0 else a1 + TAU
        e = lambda a, z: V((R * math.cos(a), R * math.sin(a), z))
        yaw.poly([e(a0, Z0), e(e1, Z0), e(e1, z1), e(a0, z0)], "p_seat",
                 [(a0 * R / ts[0], 0), (e1 * R / ts[0], 0), (e1 * R / ts[0], (z1 - Z0) / ts[1]), (a0 * R / ts[0], (z0 - Z0) / ts[1])],
                 (math.cos((a0 + e1) / 2), math.sin((a0 + e1) / 2), 0), STONE)
    for (a0, a1, z) in ((tc[0], tc[1], ZL), (tc[2], tc[3], ZT)):
        arc = [V((R * math.cos(a), R * math.sin(a), z)) for a in [a0] + [x for x in th if a0 + 1e-5 < x < a1 - 1e-5] + [a1]]
        for k in range(1, len(arc) - 1):
            tri = [arc[0], arc[k], arc[k + 1]]
            yaw.poly(tri, "p_caster_dressed", [(p_.x / td[0], p_.y / td[1]) for p_ in tri], (0, 0, 1), STONE)
    at(yaw, tr(0, 0, CENTRE_Z) @ rot_x(D_TILT - 90))
    lathe(yaw, [(WELL, -0.16, WELL, OFF, "p_seat", 1, 0), (0.70, -0.16, WELL, -0.16, "p_band", 1, 0)], n)
    for s in (-1, 1):
        at(yaw, tr(s * (R - 0.06), 0, CENTRE_Z) @ Matrix.Rotation(math.radians(90 * s), 4, "Y"))
        cyl(yaw, 0.17, 0.0, 0.09, "p_bronze_dark", 32, METAL, bottom=False)
        at(yaw, Matrix.Identity(4))
    return _finish_mirror("SM_Ch5_Mirror_D", base, yaw, _mirror_tilt(R - 0.03))


def build_mirror_n():
    """N5: an astronomical instrument: a slender column and a thin graduated bronze arc (a half meridian ring) under
    the disc, the trunnions in collars at its ends."""
    base = _mirror_base()
    yaw = TBuf("Mirror_Yaw")
    cyl(yaw, 0.62, YAW_Z, YAW_Z + 0.08, "p_bronze", 64, METAL, bottom=False)
    cyl(yaw, 0.36, YAW_Z + 0.08, YAW_Z + 0.12, "p_bronze_dark", 48, METAL, bottom=False)
    _yaw_pointer(yaw)
    RA, TH, WY = 1.36, 0.028, 0.032
    zb = CENTRE_Z - RA
    cyl(yaw, 0.055, YAW_Z + 0.12, zb + 0.02, "p_bronze_dark", 24, METAL, bottom=False)
    at(yaw, tr(0, 0, zb - 0.02))
    lathe(yaw, [(0.0, -0.06, 0.07, -0.02, "p_bronze", -1, 0), (0.07, -0.02, 0.0, 0.05, "p_bronze", -1, 0)], 24, METAL)
    at(yaw, Matrix.Identity(4))
    na = 64
    for k in range(na):
        a0, a1 = math.pi + math.pi * k / na, math.pi + math.pi * (k + 1) / na
        ring_pts = lambda a, r: V((r * math.cos(a), 0, CENTRE_Z + r * math.sin(a)))
        pts = []
        for y in (-WY, WY):
            for (a, r) in ((a0, RA - TH), (a0, RA + TH), (a1, RA + TH), (a1, RA - TH)):
                pts.append(ring_pts(a, r) + V((0, y, 0)))
        _hull(yaw, pts, "p_bronze", METAL)
    for k in range(19):
        a = math.pi + math.pi * k / 18
        r0 = RA - TH + 0.004
        r1 = RA + TH - (0.004 if k % 3 == 0 else 0.03)
        c_, s_ = math.cos(a), math.sin(a)
        tv = V((-s_, 0, c_)) * 0.004
        p0, p1 = V((r0 * c_, WY + 0.0015, CENTRE_Z + r0 * s_)), V((r1 * c_, WY + 0.0015, CENTRE_Z + r1 * s_))
        yaw.poly([p0 - tv, p1 - tv, p1 + tv, p0 + tv], "p_tick", [(0, 0)] * 4, (0, 1, 0), STONE)
    for s in (-1, 1):
        at(yaw, tr(s * (RA - 0.05), 0, CENTRE_Z) @ Matrix.Rotation(math.radians(90 * s), 4, "Y"))
        cyl(yaw, 0.075, 0.0, 0.10, "p_bronze", 32, METAL)
        at(yaw, Matrix.Identity(4))
    return _finish_mirror("SM_Ch5_Mirror_N", base, yaw, _mirror_tilt(RA - 0.10))


# Crank: faces +Y (Unity +Z): the player stands in front of it.
AXLE_Z = 0.98
AXLE_Y = 0.30


def build_crank():
    post = TBuf("Crank_Post")
    column_box(post, 0.42, 0.42, [(0.0, 0.16, "p_plinth")])
    column_box(post, 0.30, 0.30, [(0.16, 1.18, "p_post"), (1.18, 1.24, "p_band")], bottom=False)
    column_box(post, 0.38, 0.38, [(1.24, 1.36, "p_smooth")])
    # bronze boss the axle comes out of
    at(post, tr(0, 0.30, AXLE_Z) @ rot_x(-90))
    cyl(post, 0.13, 0.0, 0.03, "p_bronze_dark", 32, METAL, bottom=False)
    cyl(post, 0.07, 0.03, 0.12, "p_bronze", 32, METAL, bottom=False)
    at(post, Matrix.Identity(4))

    wheel = TBuf("Crank_Wheel")
    W = 0.12 + AXLE_Y + 0.02           # wheel plane (y) in front of the boss
    at(wheel, tr(0, W, AXLE_Z) @ rot_x(-90))
    ring(wheel, 0.31, 0.35, -0.022, 0.022, "p_signal", 72, STONE)
    cyl(wheel, 0.075, -0.06, 0.06, "p_bronze", 32, METAL)
    cyl(wheel, 0.05, 0.06, 0.09, "p_bronze_dark", 24, METAL, bottom=False)
    for k in range(6):
        at(wheel, tr(0, W, AXLE_Z) @ rot_x(-90) @ rot_z(30 + 60 * k))
        box(wheel, (0.07, -0.012, -0.012), (0.315, 0.012, 0.012), "p_signal")
    # handle peg at the top of the rim, toward the player (reads the turn)
    at(wheel, tr(0, W, AXLE_Z + 0.325) @ rot_x(-90))
    cyl(wheel, 0.024, 0.0, 0.15, "p_signal", 20, STONE, bottom=False)
    cyl(wheel, 0.042, 0.15, 0.23, "p_bronze", 24, METAL)
    at(wheel, Matrix.Identity(4))
    ob_post = make(post)
    ob_wheel = make(wheel, (0, AXLE_Y, AXLE_Z))
    return "SM_Ch5_Crank", [ob_post, ob_wheel]


# ------------------------------------------------------------------------------------------------ A4 props

# Low hand-wheel (A4: the A2 crank's upright wheel filled the lower half of the view while the player held the preview;
# this one lies flat on a waist-high bollard, so looking at it the chasm stays in the upper half of the screen).
# Fits the gameplay collider (0.6 x 1.1 x 0.6 m, Crank_<id>); the wheel turns about the vertical axis.
LOW_WHEEL_Z = 0.90      # A7 (P3.6): 1.04 -> 0.90, on a stone pier


def build_crank_low(worn=False):
    """worn (c5-look3, H1): the same geometry; the knob and the tyre, where hands go, polished bright, the hub and the
    boss with dark oxide."""
    import random
    rng = random.Random(77)
    hand = "p_brass_worn" if worn else "p_bronze"
    post = TBuf("Crank_Post")
    # A7 (P3.6): a squat dressed-stone pier (the chapter's limestone), not a slim post with a dark collar
    column_box(post, 0.29, 0.29, [(0.0, 0.10, "p_caster_dressed")])
    column_box(post, 0.24, 0.24, [(0.10, 0.70, "p_caster")], bottom=False)
    column_box(post, 0.28, 0.28, [(0.70, 0.81, "p_caster_dressed")], bottom=False)
    at(post, tr(0, 0, 0.81))
    cyl(post, 0.10, 0.0, 0.035, "p_bronze_dark", 32, METAL, bottom=False)
    cyl(post, 0.045, 0.035, 0.08, "p_bronze", 24, METAL, bottom=False)
    at(post, Matrix.Identity(4))

    wheel = TBuf("Crank_Wheel")
    W = LOW_WHEEL_Z
    at(wheel, tr(0, 0, W))
    ring(wheel, 0.255, 0.29, -0.018, 0.018, "p_bronze_dark", 72, METAL)   # A7: brass, not red (red = reconfigurable door)
    lathe(wheel, [(0.30, -0.012, 0.30, 0.012, hand, -1, 0), (0.29, 0.012, 0.30, 0.012, hand, 1, 0),
                  (0.29, -0.012, 0.30, -0.012, hand, -1, 0)], 72, METAL)   # a brass tyre on the rim's outside
    cyl(wheel, 0.06, -0.04, 0.035, "p_bronze", 32, METAL)
    cyl(wheel, 0.03, 0.035, 0.06, "p_bronze_dark", 24, METAL, bottom=False)
    for k in range(5):
        at(wheel, tr(0, 0, W) @ rot_z(90 + 72 * k))
        box(wheel, (0.055, -0.011, -0.011), (0.26, 0.011, 0.011), "p_bronze_dark", METAL)
    # handle knob standing up on the rim (reads the turn), on the side away from the player (+Y = Unity +Z = front)
    at(wheel, tr(0, -0.272, W))
    cyl(wheel, 0.016, 0.018, 0.09, "p_bronze_dark", 20, METAL, bottom=False)
    cyl(wheel, 0.032, 0.09, 0.14, hand, 24, METAL)
    at(wheel, Matrix.Identity(4))
    if worn:
        _oxide(post, rng, (0, 0, 0.81), (0, 0, 1), 0.10, 0.035, 7)
        _oxide(wheel, rng, (0, 0, W - 0.04), (0, 0, 1), 0.06, 0.075, 6)
    ob_post = make(post)
    ob_wheel = make(wheel, (0, 0, W))
    return "SM_Ch5_Crank_Low" + ("_Worn" if worn else ""), [ob_post, ob_wheel]


# Door frame (A4): bronze (Fixed doors) or red-lacquered bronze (Reconfigurable), swept round the opening with a
# rebate: a 2.5 cm stop lip on each side of the membrane's plane, so the membrane's edge is seated in a groove;
# chamfered arrises, a fine groove on the face. Socket space (Blender x = Unity x = socket right, Blender y = socket
# forward = out of the room, z up), origin = the socket (sill centre on the wall's centre plane). Three objects whose
# names the style matches to the gameplay renderers DoorFrame_<socket>_JambL / _JambR / _Head (they keep their names,
# so CONNECT's flash and the RoomGraph's lookups still find them).
FRAME_HALF_DEPTH = 0.175          # wall 0.25 + 2 x 5 cm proud (GreyboxRoomSolver.AddDoorFrame)
FRAME_PROFILE = [(0.015, -0.175), (0.0, -0.16), (0.0, -0.10), (-0.025, -0.10), (-0.025, -0.02), (0.0, -0.02),
                 (0.0, 0.02), (-0.025, 0.02), (-0.025, 0.10), (0.0, 0.10), (0.0, 0.16), (0.015, 0.175),
                 (0.055, 0.175), (0.055, 0.168), (0.075, 0.168), (0.075, 0.175), (0.135, 0.175), (0.15, 0.16),
                 (0.15, -0.16), (0.135, -0.175), (0.015, -0.175)]


def frame_name(w, h, f, red):
    cm = lambda v: str(int(round(v * 100)))
    return f"SM_Ch5_DoorFrame_{cm(w)}x{cm(h)}x{cm(f)}" + ("_Red" if red else "")


def build_door_frame(w=2.2, h=2.2, f=0.15, red=False):
    import bshapes as S
    key = "p_brass"
    lining = "p_lining_red" if red else "p_lining_navy"
    prof = [(s * f / 0.15 if s > 0.0 else s, d) for (s, d) in FRAME_PROFILE]
    parts = {n: TBuf(f"Frame_{n}") for n in ("JambL", "JambR", "Head")}

    class Split:
        """Routes each quad of the sweep to the part it belongs to (by its centre)."""
        name = "Frame"

        def poly(self, pts, key_, uv0, normal=None, mode=P.BAKED, chart=None, luv=None, smooth=False):
            c = sum((V(p) for p in pts), V()) / len(pts)
            part = "Head" if c.z > h - 0.03 else ("JambL" if c.x < 0 else "JambR")
            # A7: faces inside the opening (the reveal, the rebate's stop lips: s <= 1.5 cm from the clear opening)
            # are the enamel lining (dielectric, polished); the rest is brass (metal)
            # A11 (Ch5_A11_Plan P2.6): and the first 4 cm step of the frame's faces round the opening, so the state
            # colour reads from the front at mid distance (the reveal alone is seen edge-on)
            inner = (c.z < h + 0.058) if part == "Head" else (abs(c.x) < w / 2 + 0.058)
            if inner:
                parts[part].poly(pts, lining, uv0, normal, POLISH if red else STONE, None, None, smooth)
            else:
                parts[part].poly(pts, key_, uv0, normal, METAL, None, None, smooth)

    # the sweep writes vertex-lit quads; Split re-targets them to metal mode in the right part
    S.sweep_frame(Split(), lambda u, v, d: V((u, -d, v)), V((1, 0, 0)), V((0, 0, 1)), V((0, 1, 0)),
                  -w / 2, w / 2, 0.0, h, prof, key, step=0.6)
    if red:
        # A7 (P2.1): a red keystone at the head's centre on both faces (a wedge, 2 cm proud of the frame's face)
        hd = parts["Head"]
        for side in (-1.0, 1.0):
            y0, y1 = side * FRAME_HALF_DEPTH, side * (FRAME_HALF_DEPTH + 0.02)
            zb, zt, wb, wt = h + 0.005, h + f - 0.005, 0.075, 0.11
            q = lambda x, z, y: V((x, y, z))
            front = [q(-wb, zb, y1), q(wb, zb, y1), q(wt, zt, y1), q(-wt, zt, y1)]
            back = [q(-wb, zb, y0), q(wb, zb, y0), q(wt, zt, y0), q(-wt, zt, y0)]
            uv = lambda pts_: [G.tex_uv_metric("p_lining_red", p_.x, p_.z) for p_ in pts_]
            ff = front if side > 0 else list(reversed(front))
            hd.poly(ff, "p_lining_red", uv(ff), (0, side, 0), POLISH)
            for i in range(4):
                a_, b_ = front[i], front[(i + 1) % 4]
                c_, d_ = back[(i + 1) % 4], back[i]
                quad = [d_, c_, b_, a_] if side > 0 else [a_, b_, c_, d_]
                mid = sum(quad, V()) / 4
                nrm = (mid - V((0, mid.y, (zb + zt) / 2)))
                nrm.y = 0.0
                hd.poly(quad, "p_lining_red", uv(quad), nrm, POLISH)
    obs = [make(parts[n]) for n in ("JambL", "JambR", "Head")]
    return frame_name(w, h, f, red), obs


# Nameplate plaque (A4): a polished dark stone slab with chamfered edges and an inlaid bronze fillet, made to sit in
# the compiled attic's bed in place of the gameplay board (1.30 x 0.90 m). Plate space (Blender y = into the wall),
# origin = the board's centre; 12 mm thick, so the letters (6 mm further out) stand just proud of it.
def build_plaque(w=1.30, h=0.90, t=0.012):
    buf = TBuf("Plaque")
    hx, hz, ht, c = w / 2, h / 2, t / 2, 0.004
    tex = lambda key, a, b: G.tex_uv_metric(key, a, b)
    front = [V((-hx + c, -ht, -hz + c)), V((hx - c, -ht, -hz + c)), V((hx - c, -ht, hz - c)), V((-hx + c, -ht, hz - c))]
    buf.poly(front, "p_plaque", [tex("p_plaque", p.x, p.z) for p in front], (0, -1, 0), STONE)   # A7: limestone
    rim = [((-hx, -hz), (hx, -hz)), ((hx, -hz), (hx, hz)), ((hx, hz), (-hx, hz)), ((-hx, hz), (-hx, -hz))]
    inner = [((-hx + c, -hz + c), (hx - c, -hz + c)), ((hx - c, -hz + c), (hx - c, hz - c)),
             ((hx - c, hz - c), (-hx + c, hz - c)), ((-hx + c, hz - c), (-hx + c, -hz + c))]
    for (a, b), (ia, ib) in zip(rim, inner):
        q = [V((a[0], -ht + c, a[1])), V((b[0], -ht + c, b[1])), V((ib[0], -ht, ib[1])), V((ia[0], -ht, ia[1]))]
        buf.poly(q, "p_plaque", [tex("p_plaque", p.x + p.z, p.y) for p in q], None, STONE)
        sq = [V((a[0], ht, a[1])), V((b[0], ht, b[1])), V((b[0], -ht + c, b[1])), V((a[0], -ht + c, a[1]))]
        buf.poly(sq, "p_plaque", [tex("p_plaque", p.x + p.z, p.y) for p in sq], None, STONE)
    # the poly() calls above orient by the given normal only; fix the rim faces to look outward
    cen = V((0, 0, 0))
    for fi, f in enumerate(buf.faces):
        pts = [buf.verts[i] for i in f]
        n = (pts[1] - pts[0]).cross(pts[2] - pts[0])
        mid = sum(pts, V()) / len(pts)
        if n.dot(mid - cen) < 0 and abs(mid.y + ht) > 1e-4:
            f.reverse()
            buf.uv0[fi].reverse()
    # inlaid brass fillet: a thin raised bead 4.5 cm in from the edge, 1.2 cm wide, 5.5 mm proud (A4 QA: clear of the
    # slab face by more than the 5 mm z-fight distance)
    fi_, fw, fd = 0.045, 0.012, 0.0055
    # (the side strips butt against the top / bottom ones: their end faces would sit back to back, so they are left out)
    for (x0, z0, x1, z1), skip in (((-hx + fi_, -hz + fi_, hx - fi_, -hz + fi_ + fw), ("+y",)),
                                   ((-hx + fi_, hz - fi_ - fw, hx - fi_, hz - fi_), ("+y",)),
                                   ((-hx + fi_, -hz + fi_ + fw, -hx + fi_ + fw, hz - fi_ - fw), ("+y", "-z", "+z")),
                                   ((hx - fi_ - fw, -hz + fi_ + fw, hx - fi_, hz - fi_ - fw), ("+y", "-z", "+z"))):
        box(buf, (x0, -ht - fd, z0), (x1, -ht, z1), "p_brass", METAL, skip=skip)
    return "SM_Ch5_Plaque_130x90", [make(buf)]


def caster_name(w, d, h):
    cm = lambda v: str(int(round(v * 100)))
    return f"SM_Ch5_Caster_{cm(w)}x{cm(d)}x{cm(h)}"


def _groove_ring(buf, hx, hy, e, z, up, key):
    """The horizontal annulus between the box |x|<=hx,|y|<=hy and its inset by e at height z, facing up or down."""
    n = (0, 0, 1) if up else (0, 0, -1)
    o = [V((-hx, -hy, z)), V((hx, -hy, z)), V((hx, hy, z)), V((-hx, hy, z))]
    i = [V((-hx + e, -hy + e, z)), V((hx - e, -hy + e, z)), V((hx - e, hy - e, z)), V((-hx + e, hy - e, z))]
    t = P.tile(key)
    for k in range(4):
        q = [o[k], o[(k + 1) % 4], i[(k + 1) % 4], i[k]]
        buf.poly(q, key, [(p_.x / t[0], p_.y / t[1]) for p_ in q] if t else [(0, 0)] * 4, n, STONE)


POLISH_W = 0.06


def _polish_arris(buf, hx, hy, z0, z1):
    """c5-look3 (H1's obelisk): the two faces' last POLISH_W m at the corner (+x, -y) (Unity +x, -z) become polished
    stone (mode POLISH) between z0 and z1: the vertical arris toward the mirror. Coplanar, so the outline is unchanged."""
    keep, add = [], []
    for fi, f in enumerate(buf.faces):
        pts = [V(buf.verts[j]) for j in f]
        zs = [p_.z for p_ in pts]
        n = (pts[1] - pts[0]).cross(pts[2] - pts[0]).normalized()
        axis = 1 if n.x > 0.9 else (0 if n.y < -0.9 else None)      # the face's horizontal axis
        if axis is None or len(pts) != 4 or min(zs) < z0 - 1e-4 or max(zs) > z1 + 1e-4:
            keep.append(fi)
            continue
        uv = buf.uv0[fi]
        key = buf.keys[fi]
        ends = [p_[axis] for p_ in pts]
        lo, hi = min(ends), max(ends)
        cut = lo + POLISH_W if axis == 1 else hi - POLISH_W
        def part(a, b):
            q, u = [], []
            for p_, t_ in zip(pts, uv):
                other = next(k for k in range(4) if abs(pts[k].z - p_.z) < 1e-6 and abs(pts[k][axis] - p_[axis]) > 1e-6)
                x = a if abs(p_[axis] - lo) < 1e-6 else b
                f_ = (x - p_[axis]) / (pts[other][axis] - p_[axis])
                r = V(p_)
                r[axis] = x
                q.append(r)
                u.append(tuple(t_[i] + (uv[other][i] - t_[i]) * f_ for i in range(2)))
            return q, u
        body, edge = (part(cut, hi), part(lo, cut)) if axis == 1 else (part(lo, cut), part(cut, hi))
        add.append((body, key, STONE, n))
        add.append((edge, "p_polished", POLISH, n))
    _keep_faces(buf, keep)
    for ((q, u), key, mode, n) in add:
        buf.poly(q, key, u, tuple(n), mode)


def build_caster(w, d, h, arris=False):
    """A square pier whose silhouette is exactly the box: plan w (Unity x) x d (Unity z), height h (Unity y); origin =
    box centre (the level JSON gives casters as center + size).
    A7 (Ch5_A7_Plan P3.8): a Boullee pier in the chapter's limestone instead of A2's colour bands: a dressed plinth and
    a cap (a fascia under a crowning slab) set off from the ashlar shaft by sunk grooves (3.5 cm deep), and faint sunk
    course lines on the shaft. Every detail is cut INTO the box (nothing projects or tapers), so the shadow logic's box
    is still the true outline."""
    buf = TBuf("Caster")
    hx, hy, H = w / 2, d / 2, h
    E, EC = 0.035, 0.012                     # groove depth (plinth / cap), course-line depth
    plinth = min(0.7, 0.08 * H + 0.1)
    cap = min(0.7, 0.07 * H + 0.1)
    g = 0.07 if H >= 4 else 0.05             # groove height
    fascia = cap * 0.45
    # (z0, z1, inset, key)
    bands = [(0.0, plinth, 0.0, "p_caster_dressed"), (plinth, plinth + g, E, "p_caster_dressed")]
    z, shaft_top = plinth + g, H - cap - g
    course = 0.6
    nc = max(1, round((shaft_top - z) / course))
    step = (shaft_top - z) / nc
    for k in range(nc):
        z0, z1 = z + k * step, z + (k + 1) * step
        if k > 0:
            bands.append((z0, z0 + 0.018, EC, "p_caster"))
            z0 += 0.018
        bands.append((z0, z1, 0.0, "p_caster"))
    bands += [(shaft_top, shaft_top + g, E, "p_caster_dressed"), (H - cap, H - cap + fascia, 0.0, "p_caster_dressed"),
              (H - cap + fascia, H - cap + fascia + 0.03, EC, "p_caster_dressed"), (H - cap + fascia + 0.03, H, 0.0, "p_caster_dressed")]
    for i, (z0, z1, e, key) in enumerate(bands):
        column_box(buf, hx - e, hy - e, [(z0, z1, key)], bottom=(i == 0))
        # remove the column_box top face of every band but the last: replaced by the annulus to the next band
    # column_box drew a full top on every band; drop the inner ones (coplanar with the next band's base) and add the
    # groove annuli instead
    keep_faces = []
    for fi, f in enumerate(buf.faces):
        pts = [buf.verts[j] for j in f]
        zs = [p_.z for p_ in pts]
        flat = max(zs) - min(zs) < 1e-6
        nz = (pts[1] - pts[0]).cross(pts[2] - pts[0]).z
        if flat and nz > 0 and abs(zs[0] - H) > 1e-6:
            continue
        keep_faces.append(fi)
    _keep_faces(buf, keep_faces)
    for (za, zb_, ea, _), (zc, zd, eb, key) in zip(bands[:-1], bands[1:]):
        if ea < eb:
            _groove_ring(buf, hx - ea, hy - ea, eb - ea, zb_, True, key)
        elif ea > eb:
            _groove_ring(buf, hx - eb, hy - eb, ea - eb, zb_, False, key)
    if arris:
        _polish_arris(buf, hx, hy, plinth + g, shaft_top)
    return caster_name(w, d, h) + ("_Arris" if arris else ""), [make(buf, (0, 0, H / 2))]


DAIS_APOTHEM = 1.0        # = ShadowBridgeGameplayBuilder.DaisApothem (the collider octagon); nothing may stand out of it
DAIS_TOP = 0.4            # the mirror model's drum stands on z = 0.4 (2.50 m below the centre)


def dais_name(h):
    return f"SM_Ch5_MirrorDais_{int(round(h * 100))}"


def _oct(a):
    """Octagon corners for apothem a, faces normal to +-x, +-y and the diagonals (the collider: a box and the box
    turned 45 deg)."""
    r = a / math.cos(math.pi / 8)
    return [V((r * math.cos(math.pi / 8 + k * math.pi / 4), r * math.sin(math.pi / 8 + k * math.pi / 4), 0)) for k in range(8)]


def _rough_band(buf, a, z0, z1, key, rng):
    """c5-look3 (H1): a tooled shaft: courses of blocks, each face a fan of flat facets cut 0.4-2.8 cm INTO the octagon
    (never proud of it); the block edges stay on it as crisp arrises, so neighbours and corners meet without gaps."""
    t = P.tile(key) or (1.0, 1.0)
    c = _oct(a)
    nc = max(1, round((z1 - z0) / 0.42))
    for k in range(8):
        A0, B0 = c[k], c[(k + 1) % 8]
        L = (B0 - A0).length
        d, n = (B0 - A0) / L, ((A0 + B0) * 0.5).normalized()
        for j in range(nc):
            v0, v1 = z0 + (z1 - z0) * j / nc, z0 + (z1 - z0) * (j + 1) / nc
            cuts = [0.0, L] if (j + k) % 2 else [0.0, L * 0.5, L]
            for u0, u1 in zip(cuts[:-1], cuts[1:]):
                nu, nv = (7, 5) if u1 - u0 > 0.6 else (4, 5)
                g = [[(u0 + (u1 - u0) * i / nu, v0 + (v1 - v0) * m / nv,
                       0.0 if i in (0, nu) or m in (0, nv) else rng.uniform(0.004, 0.028)) for m in range(nv + 1)]
                     for i in range(nu + 1)]
                pos = lambda q: A0 + d * q[0] + V((0, 0, q[1])) - n * q[2]
                for i in range(nu):
                    for m in range(nv):
                        q = [g[i][m], g[i + 1][m], g[i + 1][m + 1], g[i][m + 1]]
                        for tri in (((0, 1, 2), (0, 2, 3)) if rng.random() < 0.5 else ((0, 1, 3), (1, 2, 3))):
                            buf.poly([pos(q[x]) for x in tri], key,
                                     [((k * L + q[x][0]) / t[0], q[x][1] / t[1]) for x in tri], tuple(n), STONE)


def build_dais(h, rough=False):
    """The mirror's dais: an octagonal limestone drum (apothem DAIS_APOTHEM) from the floor (z 0) up to h, where the
    mirror's round drum (r 1.0) stands. Like the casters, every detail is cut INTO the octagon (a dressed plinth and
    cap set off by sunk grooves, an ashlar shaft), so its outline is exactly the gameplay collider's.
    Origin = the base centre on the floor."""
    import random
    rng = random.Random(31)
    buf = TBuf("Dais")
    A, E = DAIS_APOTHEM, 0.03
    g = 0.04
    plinth = min(0.30, 0.10 + 0.08 * h)
    cap = min(0.16, 0.06 + 0.05 * h)
    bands = [(0.0, plinth, 0.0, "p_plinth"), (plinth, plinth + g, E, "p_plinth")]
    if h - cap - g - (plinth + g) > 0.12:
        bands += [(plinth + g, h - cap - g, 0.0, "p_ashlar"), (h - cap - g, h - cap, E, "p_plinth")]
    else:
        cap = h - plinth - g
    bands.append((h - cap, h, 0.0, "p_plinth"))
    perim = 8 * 2 * A * math.tan(math.pi / 8)
    for (z0, z1, e, key) in bands:
        if rough and key == "p_ashlar":
            _rough_band(buf, A - e, z0, z1, key, rng)
            continue
        t = P.tile(key) or (1.0, 1.0)
        c = _oct(A - e)
        s = 0.0
        for k in range(8):
            a_, b_ = c[k], c[(k + 1) % 8]
            L = (b_ - a_).length
            n = ((a_ + b_) * 0.5).normalized()
            pts = [a_ + V((0, 0, z0)), b_ + V((0, 0, z0)), b_ + V((0, 0, z1)), a_ + V((0, 0, z1))]
            uv = [(s / t[0], z0 / t[1]), ((s + L) / t[0], z0 / t[1]), ((s + L) / t[0], z1 / t[1]), (s / t[0], z1 / t[1])]
            buf.poly(pts, key, uv, tuple(n), STONE)
            s += L
    # annuli where the inset changes (groove floors / ceilings), and the top
    for (za, zb, ea, _), (_, _, eb, key) in zip(bands[:-1], bands[1:]):
        if ea == eb:
            continue
        up = ea < eb
        o, i = _oct(A - min(ea, eb)), _oct(A - max(ea, eb))
        t = P.tile(key) or (1.0, 1.0)
        for k in range(8):
            q = [o[k], o[(k + 1) % 8], i[(k + 1) % 8], i[k]]
            if not up:
                q = q[::-1]
            q = [p_ + V((0, 0, zb)) for p_ in q]
            buf.poly(q, key, [(p_.x / t[0], p_.y / t[1]) for p_ in q], (0, 0, 1) if up else (0, 0, -1), STONE)
    top = [p_ + V((0, 0, h)) for p_ in _oct(A)]
    t = P.tile("p_plinth") or (1.0, 1.0)
    buf.poly(top, "p_plinth", [(p_.x / t[0], p_.y / t[1]) for p_ in top], (0, 0, 1), STONE)
    return dais_name(h) + ("_Rough" if rough else ""), [make(buf)]


def moat_dark(z):
    """The dressed stone going down into the moat falls off smoothly (no steps), 1 at the walkway."""
    f = min(1.0, max(0.0, (-0.6 - z) / 4.6))
    return 1.0 - 0.93 * f * f * (3 - 2 * f)


def _stack(buf, lo, hi, key, step, skip=()):
    """A box split into coplanar courses (the AO / moat falloff is per vertex)."""
    n = max(1, round((hi[2] - lo[2]) / step))
    for k in range(n):
        z0, z1 = (lo[2] + (hi[2] - lo[2]) * (k + i) / n for i in (0, 1))
        box(buf, (lo[0], lo[1], z0), (hi[0], hi[1], z1), key,
            skip=tuple(skip) + (("+z",) if k < n - 1 else ()) + (("-z",) if k else ()))


def build_lit_pilaster():
    """c5-look3 (H1's far west bank): a pale dressed face on the compiled giant pilaster (1.2 m wide, 0.45 m proud): it
    takes the mirror's light like a screen, so the obelisk's shadow is seen crossing it before it reaches the landing.
    Origin = on the wall plane at the walkway's height, +y = out of the wall; it falls off into the moat."""
    buf = TBuf("LitPilaster")
    _stack(buf, (-0.63, 0.0, -6.0), (0.63, 0.49, 6.0), "p_lit", 0.5, skip=("-y",))
    return "SM_Ch5_LitPilaster", [make(buf)]


def build_nw_marker():
    """c5-look3 (H1's north-west landing, reached only at night): what makes the player remember it by day. Origin = the
    landing's centre (6 x 6 m, in the corner: walls at x = -3 and y = +3), z = 0 its top. A pale coping and a corner
    quoin on its two exposed sides (over the moat, below the top), and above head height on the north wall a round
    relief, a stone moon in a bronze rim, with no door under it. Never a collider."""
    buf = TBuf("NWMarker")
    e = 0.10
    box(buf, (3.0, -3.0 - e, -0.42), (3.0 + e, 3.0, -0.004), "p_relief", skip=("-x",))
    box(buf, (-3.0, -3.0 - e, -0.42), (3.0, -3.0, -0.004), "p_relief", skip=("+y", "+x"))
    _stack(buf, (2.3, -3.0 - e, -5.2), (3.0 + e, -3.0, -0.42), "p_relief", 0.5, skip=("+y",))
    _stack(buf, (3.0, -3.0, -5.2), (3.0 + e, -2.3, -0.42), "p_relief", 0.5, skip=("-x", "-y"))
    at(buf, tr(0.0, 3.0, 4.4) @ rot_x(90))                        # disc axis: out of the north wall (-y)
    lathe(buf, [(1.32, 0.0, 1.32, 0.16, "p_brass", -1, 0), (1.18, 0.16, 1.32, 0.16, "p_brass", 1, 0),
                (1.18, 0.05, 1.18, 0.16, "p_brass_dark", 1, 0)], 72, METAL)
    prof = [(1.18 * math.sin(math.pi / 2 * k / 8), 0.05 + 0.16 * math.cos(math.pi / 2 * k / 8)) for k in range(9)]
    # facing -1 = away from the axis (lathe()): the convex stone moon
    lathe(buf, [(prof[k][0], prof[k][1], prof[k + 1][0], prof[k + 1][1], "p_relief", -1, 0) for k in range(8)], 72)
    at(buf, Matrix.Identity(4))
    return "SM_Ch5_H1_NWMarker", [make(buf)]


def _keep_faces(buf, keep):
    """Keep only the listed faces of a bgeom buffer (every per-face list is filtered the same way)."""
    keep = set(keep)
    for attr, val in list(vars(buf).items()):
        if isinstance(val, list) and len(val) == len(buf.faces) and attr != "faces":
            setattr(buf, attr, [x for i, x in enumerate(val) if i in keep])
    buf.faces = [f for i, f in enumerate(buf.faces) if i in keep]


# Pit edge kit. Edge line along X at y = 0 (Unity: along x at z = 0), the pit on +Y (Unity +Z), the platform's floor
# top at z = 0; pivot = on the edge line at floor level. The pit wall drops to -depth; it darkens with depth in the
# baked occlusion so the chasm reads deep.
COPE_W, COPE_T, LIP = 0.60, 0.24, 0.06
JOINT = 0.006


def pit_dark(z, depth):
    f = min(1.0, max(0.0, -z / depth))
    return 1.0 - 0.88 * (f ** 0.6)


def pit_wall(buf, x0, x1, depth, y=0.0):
    """Wall face at y (facing +y) from x0 to x1, z 0 down to -depth (under the coping), with dark flush courses."""
    top = -COPE_T
    course = 1.2
    zs = [top]
    z = top
    while z - course > -depth + 1e-6:
        z -= course
        zs.append(z)
    zs.append(-depth)
    t = P.tile("p_pit")
    for i in range(len(zs) - 1):
        za, zb = zs[i + 1], zs[i]
        zc = zb - 0.03 if i > 0 else zb    # a 3 cm dark course line at the top of each course below the first
        pts = [V((x0, y, za)), V((x1, y, za)), V((x1, y, zc)), V((x0, y, zc))]
        buf.poly(pts, "p_pit", [(p.x / t[0], -p.z / t[1]) for p in pts], (0, 1, 0), STONE)
        if zc < zb:
            pts = [V((x0, y, zc)), V((x1, y, zc)), V((x1, y, zb)), V((x0, y, zb))]
            buf.poly(pts, "p_pit_course", [(0, 0)] * 4, (0, 1, 0), STONE)


def coping(buf, x0, x1, joints=True):
    """Coping stone strip from x0 to x1 (edge at y = 0, platform side y < 0), lip overhanging the pit by LIP."""
    j = JOINT / 2 if joints else 0.0
    box(buf, (x0 + j, -COPE_W, -COPE_T), (x1 - j, LIP, 0.0), "p_coping")
    if joints:
        for x in (x0, x1):
            box(buf, (x - j, -COPE_W, -COPE_T), (x + j, LIP, -0.004), "p_band", skip=("-z", "+z"))


def build_pit_straight(length, depth):
    buf = TBuf("PitEdge")
    n = max(1, round(length / 1.0))
    xs = [-length / 2 + length * i / n for i in range(n + 1)]
    for i in range(n):
        coping(buf, xs[i], xs[i + 1])
    pit_wall(buf, -length / 2, length / 2, depth)
    return f"SM_Ch5_PitEdge_Straight_{int(round(length * 100))}", [make(buf)]


def build_pit_corner_out(depth):
    """Convex corner: platform = the quadrant x <= 0, y <= 0; pit on +X and +Y. Covers [-COPE_W, 0] on both axes."""
    buf = TBuf("PitEdge")
    box(buf, (-COPE_W, -COPE_W, -COPE_T), (LIP, LIP, 0.0), "p_coping")
    pit_wall(buf, -COPE_W, 0.0, depth)                                   # face y = 0 toward +Y
    at(buf, rot_z(-90))                                                   # same wall turned to face +X
    pit_wall(buf, 0.0, COPE_W, depth)
    at(buf, Matrix.Identity(4))
    # mitre joint line on the top
    at(buf, rot_z(45))
    box(buf, (-COPE_W * 1.414, -0.003, -0.004), (LIP * 1.414, 0.003, 0.0005), "p_band", skip=("-z",))
    at(buf, Matrix.Identity(4))
    return "SM_Ch5_PitEdge_CornerOut", [make(buf)]


def build_pit_corner_in():
    """Concave corner: the pit is the quadrant x > 0, y > 0; fills the coping square [-COPE_W, 0]^2 between the two
    straight runs (which start at x = 0 / y = 0)."""
    buf = TBuf("PitEdge")
    box(buf, (-COPE_W + JOINT / 2, -COPE_W + JOINT / 2, -COPE_T), (-JOINT / 2, -JOINT / 2, 0.0), "p_coping", skip=("-z",))
    return "SM_Ch5_PitEdge_CornerIn", [make(buf)]


# ------------------------------------------------------------------------------------------------ bake + export

def ground(size=40.0, z=0.0):
    me = bpy.data.meshes.new("Ground")
    h = size / 2
    me.from_pydata([(-h, -h, z), (h, -h, z), (h, h, z), (-h, h, z)], [], [(0, 1, 2, 3)])
    ob = bpy.data.objects.new("Ground", me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def setup_cycles(samples):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = samples
    if sc.world is None:
        sc.world = bpy.data.worlds.new("World")
    return sc


def bake_ao(objs, occluders, samples, distance, depth_dark=None):
    """Ambient occlusion per face corner -> UV1 (ao, ao), UV3 (ao, 0): cosine-weighted hemisphere rays (BVH over the
    prop's parts + occluders, e.g. the ground) from the corner pulled a little into its face (a ray from the exact
    corner sees the neighbouring faces and reads black). Range `distance` metres; unoccluded = 1. depth_dark(z)
    multiplies it (pit walls darken with depth)."""
    import numpy as np
    from mathutils.bvhtree import BVHTree
    dg = bpy.context.evaluated_depsgraph_get()
    verts, polys = [], []
    for o in objs + occluders:
        mw = o.matrix_world
        base = len(verts)
        verts.extend(mw @ v.co for v in o.data.vertices)
        polys.extend([base + i for i in p.vertices] for p in o.data.polygons)
    tree = BVHTree.FromPolygons(verts, polys, epsilon=0.0)
    rng = np.random.default_rng(7)
    # fixed stratified cosine-weighted directions (z up), rotated per corner by a random twist
    k = int(math.sqrt(samples))
    dirs = []
    for i in range(k):
        for j in range(k):
            u1, u2 = (i + 0.5) / k, (j + 0.5) / k
            r, phi = math.sqrt(u1), TAU * u2
            dirs.append(V((r * math.cos(phi), r * math.sin(phi), math.sqrt(max(0.0, 1 - u1)))))
    for o in objs:
        me = o.data
        mw = o.matrix_world
        nm = mw.to_3x3().inverted().transposed()
        out = np.ones(len(me.loops), np.float32)
        zs = np.zeros(len(me.loops), np.float32)
        for p in me.polygons:
            n = (nm @ p.normal).normalized()
            c = mw @ p.center
            t = n.orthogonal().normalized()
            b = n.cross(t)
            for li in p.loop_indices:
                q = mw @ me.vertices[me.loops[li].vertex_index].co
                zs[li] = q.z
                d = c - q
                pull = min(0.12, 0.2 * d.length)
                origin = q + (d.normalized() * pull if d.length > 1e-6 else V((0, 0, 0))) + n * 2e-3
                tw = rng.uniform(0, TAU)
                ct, st = math.cos(tw), math.sin(tw)
                hit = 0.0
                for dv in dirs:
                    x, y = dv.x * ct - dv.y * st, dv.x * st + dv.y * ct
                    ray = t * x + b * y + n * dv.z
                    loc, _, _, dist = tree.ray_cast(origin, ray, distance)
                    if loc is not None:
                        hit += 1.0 - (dist / distance) ** 2 * 0.5   # nearer = darker
                out[li] = 1.0 - hit / len(dirs)
        ao = np.clip(out, 0.0, 1.0)
        if depth_dark is not None:
            ao = ao * np.array([depth_dark(z) for z in zs], np.float32)
        n = len(me.loops)
        me.uv_layers["Light"].data.foreach_set("uv", np.stack([ao, ao], 1).ravel())
        vl = np.zeros((n, 2), np.float32)
        vl[:, 0] = ao
        me.uv_layers["VL"].data.foreach_set("uv", vl.ravel())
        if "Alb" in me.color_attributes:
            me.color_attributes.remove(me.color_attributes["Alb"])
        me.color_attributes.active_color = me.color_attributes["Col"]
        me.materials.clear()
        print(f"AO {o.name}: corners {n} mean {float(ao.mean()):.3f} min {float(ao.min()):.3f}")
    del dg


def triangles(ob):
    ob.data.calc_loop_triangles()
    return len(ob.data.loop_triangles)


def export(name, objs, out):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    path = os.path.join(out, name + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", mesh_smooth_type="OFF", bake_space_transform=True,
                             use_tspace=False, colors_type="SRGB", path_mode="STRIP", use_custom_props=False,
                             object_types={"MESH"}, add_leaf_bones=False)
    return path


def clear_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    for m in list(bpy.data.meshes):
        bpy.data.meshes.remove(m)


def unity_vec(v):
    return {"x": round(v.x, 4), "y": round(v.z, 4), "z": round(v.y, 4)}


# ------------------------------------------------------------------------------------------------ preview

def preview_material(texid, mode):
    key = f"Prev_{texid}_{mode}"
    m = bpy.data.materials.get(key)
    if m is not None:
        return m
    m = bpy.data.materials.new(key)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs[0], out.inputs["Surface"])
    col = nt.nodes.new("ShaderNodeVertexColor")
    col.layer_name = "Col"
    base = col.outputs[0]
    if texid < 7:
        uv = nt.nodes.new("ShaderNodeUVMap")
        uv.uv_map = "Tex"
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(os.path.join(TEXDIR, f"TEX_Boullee_{P.TEXTURES[texid]}.png"), check_existing=True)
        nt.links.new(uv.outputs[0], t.inputs[0])
        mul = nt.nodes.new("ShaderNodeMix")
        mul.data_type = "RGBA"
        mul.blend_type = "MULTIPLY"
        mul.inputs[0].default_value = 1.0
        nt.links.new(t.outputs[0], mul.inputs[6])
        nt.links.new(col.outputs[0], mul.inputs[7])
        sc = nt.nodes.new("ShaderNodeMix")
        sc.data_type = "RGBA"
        sc.blend_type = "MULTIPLY"
        sc.inputs[0].default_value = 1.0
        nt.links.new(mul.outputs[2], sc.inputs[6])
        sc.inputs[7].default_value = (1 / 0.62, 1 / 0.62, 1 / 0.62, 1)
        base = sc.outputs[2]
    nt.links.new(base, bsdf.inputs["Base Color"])
    if mode == METAL:
        bsdf.inputs["Metallic"].default_value = 1.0
        bsdf.inputs["Roughness"].default_value = 0.42
    elif mode == MIRROR:
        bsdf.inputs["Metallic"].default_value = 1.0
        bsdf.inputs["Roughness"].default_value = 0.02
    else:
        bsdf.inputs["Roughness"].default_value = 0.8 if texid != P.TEX["Smooth"] else 0.65
    return m


def apply_preview_materials(ob):
    import numpy as np
    me = ob.data
    me.materials.clear()
    ids = np.empty(len(me.loops) * 2, np.float32)
    me.uv_layers["Id"].data.foreach_get("uv", ids)
    ids = ids.reshape(-1, 2)
    slots = {}
    idx = []
    for p in me.polygons:
        t, md = ids[p.loop_start]
        k = (int(round(t)), int(round(md)))
        if k not in slots:
            slots[k] = len(slots)
            me.materials.append(preview_material(*k))
        idx.append(slots[k])
    me.polygons.foreach_set("material_index", idx)


def preview_world(sc, strength=0.55):
    if sc.world is None:
        sc.world = bpy.data.worlds.new("World")
    w = sc.world
    w.use_nodes = True
    nt = w.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputWorld")
    bg = nt.nodes.new("ShaderNodeBackground")
    sky = nt.nodes.new("ShaderNodeTexGradient")
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["Generated"], sep.inputs[0])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].color = (0.62, 0.58, 0.52, 1)     # warm haze at the horizon
    ramp.color_ramp.elements[1].color = (0.30, 0.42, 0.62, 1)     # dusk blue above
    nt.links.new(sep.outputs[2], ramp.inputs[0])
    nt.links.new(ramp.outputs[0], bg.inputs[0])
    bg.inputs[1].default_value = strength
    nt.links.new(bg.outputs[0], out.inputs[0])
    del sky


def add_sun(sc, travel, strength=4.5, angle=0.6):
    ld = bpy.data.lights.new("Sun", "SUN")
    ld.energy = strength
    ld.angle = math.radians(angle)
    ld.color = (1.0, 0.92, 0.80)
    lo = bpy.data.objects.new("Sun", ld)
    sc.collection.objects.link(lo)
    lo.rotation_euler = V(travel).normalized().to_track_quat("-Z", "Y").to_euler()
    return lo


def render(sc, path, cam_pos, target, lens=35, samples=160, res=(1280, 800)):
    sc.render.engine = "CYCLES"
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.look = "AgX - Medium High Contrast"
    cd = bpy.data.cameras.new("Cam")
    cd.lens = lens
    cd.clip_end = 400
    co = bpy.data.objects.new("Cam", cd)
    sc.collection.objects.link(co)
    co.location = V(cam_pos)
    co.rotation_euler = (V(target) - V(cam_pos)).to_track_quat("-Z", "Y").to_euler()
    sc.camera = co
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(co)
    print("PREVIEW", path)


def stage_floor(sc, size=30.0, z=0.0):
    """Slab floor for previews (room floor material)."""
    buf = TBuf("Stage")
    t = P.tile("slab_floor")
    h = size / 2
    pts = [V((-h, -h, z)), V((h, -h, z)), V((h, h, z)), V((-h, h, z))]
    buf.poly(pts, "slab_floor", [(p.x / t[0], p.y / t[1]) for p in pts], (0, 0, 1), STONE)
    ob = buf.build()
    apply_preview_materials(ob)
    return ob


def pose_mirror(objs, tilt, yaw):
    """Unity: Yaw.localRotation = Euler(0, yaw, 0), Tilt.localRotation = Euler(-tilt, 0, 0). In Blender axes a
    Unity yaw about +Y (clockwise seen from above) is a rotation of -yaw about +Z; Unity Euler(-tilt) about +X
    lifts +Z toward +Y = Blender: lifts +Y toward +Z = rotation +tilt about +X."""
    d = {o.name.split(".")[0]: o for o in objs}
    d["Mirror_Yaw"].rotation_euler = (0, 0, math.radians(-yaw))
    d["Mirror_Tilt"].rotation_euler = (math.radians(tilt), 0, 0)


# ------------------------------------------------------------------------------------------------ main

def parse():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    o = {"out": os.path.join(ROOT, "Assets/_Project/Art/Models/Ch5/Props"), "casters": [], "daises": [], "depth": 8.0,
         "ao": 256, "preview": None, "preview_only": False, "samples": 160, "only": None, "frames": []}
    i = 0
    while i < len(argv):
        a = argv[i]
        if a == "--out":
            o["out"] = argv[i + 1]; i += 1
        elif a == "--caster":
            o["casters"].append(tuple(float(x) for x in argv[i + 1].lower().split("x"))); i += 1
        elif a == "--frame":      # extra door frame WxHxF (clear opening w x h, frame face f; m), ":red" = Reconfigurable
            spec, _, red = argv[i + 1].lower().partition(":")
            o["frames"].append(tuple(float(x) for x in spec.split("x")) + (red == "red",)); i += 1
        elif a == "--dais":       # height of the octagon (floor to the drum's foot), m
            o["daises"].append(float(argv[i + 1])); i += 1
        elif a == "--pit-depth":
            o["depth"] = float(argv[i + 1]); i += 1
        elif a == "--ao-samples":
            o["ao"] = int(argv[i + 1]); i += 1
        elif a == "--preview":
            o["preview"] = argv[i + 1]; i += 1
        elif a == "--samples":
            o["samples"] = int(argv[i + 1]); i += 1
        elif a == "--only":
            o["only"] = set(argv[i + 1].split(",")); i += 1
        elif a == "--preview-only":
            o["preview_only"] = True
        else:
            raise SystemExit(f"unknown argument {a}")
        i += 1
    if not o["daises"]:
        o["daises"] = [1.70, 0.90, 0.40]
    if not o["casters"]:
        o["casters"] = [(1.6, 1.6, 9.0), (1.2, 1.2, 6.0)]
    return o


def build_all(o):
    """(name, builder, ao distance, depth darkening) for every prop."""
    jobs = [("mirror", build_mirror, 0.8, None), ("crank", build_crank, 0.35, None)]
    for (w, d, h) in o["casters"]:          # --caster WxDxH: plan x, plan z (Unity), height
        jobs.append(("caster", (lambda a=w, b=d, c=h: build_caster(a, b, c)), 0.9, None))
    for h in o["daises"]:
        jobs.append(("dais", (lambda h=h: build_dais(h)), 0.6, None))
    depth = o["depth"]
    dark = lambda z: pit_dark(z, depth)
    for L in (2.0, 1.0, 0.5):
        jobs.append(("pit", (lambda L=L: build_pit_straight(L, depth)), 0.6, dark))
    jobs.append(("pit", (lambda: build_pit_corner_out(depth)), 0.6, dark))
    jobs.append(("pit", build_pit_corner_in, 0.6, None))
    # A4
    jobs.append(("crank", build_crank_low, 0.35, None))
    # c5-look3: three instruments, H1's worn pieces, the west bank's pilaster, the north-west landing
    jobs += [("mirror", build_mirror_h, 0.8, None), ("mirror", build_mirror_d, 0.8, None), ("mirror", build_mirror_n, 0.8, None),
             ("crank", lambda: build_crank_low(worn=True), 0.35, None), ("dais", lambda: build_dais(1.7, rough=True), 0.3, None),
             ("caster", lambda: build_caster(1.8, 1.8, 10.0, arris=True), 0.9, None),
             ("free", build_lit_pilaster, 0.4, moat_dark), ("free", build_nw_marker, 0.4, moat_dark)]
    jobs.append(("frame", build_door_frame, 0.25, None))
    jobs.append(("frame", lambda: build_door_frame(red=True), 0.25, None))
    for (w, h, f, red) in o["frames"]:      # --frame WxHxF[:red]: other door sizes (the 2.2 m pair above is always built)
        jobs.append(("frame", (lambda a=w, b=h, c=f, r=red: build_door_frame(a, b, c, r)), 0.25, None))
    jobs.append(("plaque", build_plaque, 0.05, None))
    return jobs



def main():
    o = parse()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(o["out"], exist_ok=True)
    manifest = {"source": "Tools/Blender/ch5/props/build_props.py", "pitDepth": o["depth"], "props": []}
    mpath = os.path.join(o["out"], "props_manifest.json")
    if o["only"] and os.path.exists(mpath):      # partial rebuild: keep the other props' entries
        with open(mpath) as f:
            manifest = json.load(f)
    built = {}
    for (kind, fn, dist, dark) in build_all(o):
        clear_scene()
        name, objs = fn()
        if o["only"] and name not in o["only"]:
            continue
        occ = []
        if kind == "plaque":
            occ.append(ground(z=0.0))                 # the wall behind the plaque (plate space: +y)
            occ[-1].rotation_euler = (math.radians(90), 0, 0)
            occ[-1].location = (0, 0.0075, 0)
        elif kind == "mirror":
            occ.append(ground(z=DAIS_TOP))            # the drum stands on its dais (a separate prop)
        elif kind == "free":
            pass                                      # stands out of a wall over the moat: no ground
        elif kind != "pit":
            occ.append(ground(z=0.0))
        else:
            # platform floor behind the coping (the coping sits flush in it)
            occ.append(ground(z=0.0))
            occ[-1].location.y = -20.6
        bake_ao(objs, occ, o["ao"], dist, dark)
        for g in occ:
            bpy.data.objects.remove(g)
        tris = {ob.name: triangles(ob) for ob in objs}
        for ob in objs:   # one material slot (Unity assigns SHD_Boullee_Prop; the slot keeps engines from a missing slot)
            if not ob.data.materials:
                ob.data.materials.append(bpy.data.materials.get("MAT_Boullee_Prop") or bpy.data.materials.new("MAT_Boullee_Prop"))
        qa_dir = os.environ.get("PROPS_QA_DIR")
        if qa_dir:      # A4 QA gate (asset-qa qa_check.py): the prop as exported, in a throw-away .blend
            os.makedirs(qa_dir, exist_ok=True)
            bpy.ops.wm.save_as_mainfile(filepath=os.path.join(qa_dir, f"{name}.blend"), copy=True)
        if not o["preview_only"]:
            export(name, objs, o["out"])
        entry = {"name": name, "file": f"Assets/_Project/Art/Models/Ch5/Props/{name}.fbx", "triangles": sum(tris.values()),
                 "parts": [{"object": ob.name, "parent": ob.parent.name if ob.parent else None,
                            "pivot": unity_vec(ob.matrix_world.translation), "triangles": tris[ob.name],
                            "boundsMin": unity_vec(V([min((ob.matrix_world @ v.co)[k] for v in ob.data.vertices) for k in range(3)])),
                            "boundsMax": unity_vec(V([max((ob.matrix_world @ v.co)[k] for v in ob.data.vertices) for k in range(3)]))}
                           for ob in objs]}
        manifest["props"] = [e for e in manifest["props"] if e["name"] != name] + [entry]
        print("EXPORTED", name, json.dumps(tris))
        built[name] = True
    if not o["preview_only"]:
        with open(os.path.join(o["out"], "props_manifest.json"), "w") as f:
            json.dump(manifest, f, indent=1)
    if o["preview"]:
        previews(o)


def previews(o):
    out = o["preview"]
    os.makedirs(out, exist_ok=True)
    depth = o["depth"]
    S = o["samples"]

    def fresh():
        clear_scene()
        for l in list(bpy.data.lights):
            bpy.data.lights.remove(l)
        sc = bpy.context.scene
        preview_world(sc)
        return sc

    def baked(objs, dist, occ_z=0.0, dark=None):
        g = ground(z=occ_z)
        bake_ao(objs, [g], 64, dist, dark)
        bpy.data.objects.remove(g)
        for ob in objs:
            apply_preview_materials(ob)

    # mirror: three poses side by side reads the yaw / tilt
    sc = fresh()
    stage_floor(sc, 40)
    for i, (x, tilt, yaw) in enumerate(((-4.2, 25.7, -37.5), (0.0, 25.7, 0.0), (4.2, 60.0, 30.0))):
        _, objs = build_mirror()
        baked(objs, 0.8)
        pose_mirror(objs, tilt, yaw)
        root = bpy.data.objects.new(f"MirrorRoot{i}", None)
        sc.collection.objects.link(root)
        for ob in objs:
            if ob.parent is None:
                ob.parent = root
        root.location = (x, 0, 0)
    add_sun(sc, (0.40, -0.45, -0.80))
    render(sc, os.path.join(out, "a2_mirror_poses.png"), (-5.0, 14.0, 4.4), (0, 0, 2.1), 34, S)
    render(sc, os.path.join(out, "a2_mirror_back.png"), (5.0, -9.0, 3.6), (1.5, 0, 2.4), 36, S)

    # mirror alone, three-quarter close
    sc = fresh()
    stage_floor(sc, 40)
    _, objs = build_mirror()
    baked(objs, 0.8)
    pose_mirror(objs, 25.7, 12.5)
    add_sun(sc, (0.40, -0.45, -0.80))
    render(sc, os.path.join(out, "a2_mirror.png"), (-3.2, 7.0, 2.2), (0, 0, 2.2), 32, S)

    # crank
    sc = fresh()
    stage_floor(sc, 20)
    _, objs = build_crank()
    baked(objs, 0.35)
    add_sun(sc, (0.40, -0.45, -0.80))
    render(sc, os.path.join(out, "a2_crank.png"), (1.5, 2.6, 1.55), (0, 0.15, 0.85), 40, S)

    # casters
    sc = fresh()
    stage_floor(sc, 40)
    for (x, (w, d, h)) in zip((-1.8, 1.8, 5.0), o["casters"] + [(0.8, 0.8, 3.0)]):
        _, objs = build_caster(w, d, h)
        baked(objs, 0.9)
        objs[0].location = (x, 0, h / 2)
    add_sun(sc, (-0.45, 0.35, -0.82))
    render(sc, os.path.join(out, "a2_casters.png"), (-4.5, -14.0, 3.2), (0.8, 0, 4.0), 30, S)

    # pit kit: a convex corner with two runs (platform = x < 0, y < 0; the pit wraps round it)
    sc = fresh()
    pieces = [(build_pit_corner_out(depth)[1], (0, 0, 0), 0)]
    x = -COPE_W
    for L in (2.0, 2.0, 1.0, 0.5):
        pieces.append((build_pit_straight(L, depth)[1], (x - L / 2, 0, 0), 0))
        x -= L
    y = -COPE_W
    for L in (2.0, 2.0):
        pieces.append((build_pit_straight(L, depth)[1], (0, y - L / 2, 0), -90))
        y -= L
    for (objs, loc, rz) in pieces:
        baked(objs, 0.6, dark=lambda z: pit_dark(z, depth))
        for ob in objs:
            ob.location = loc
            ob.rotation_euler = (0, 0, math.radians(rz))
    slab(sc, [(-30, -30, -COPE_W, -COPE_W)])
    pit_floor(sc, (-30, -30, 30, 30), depth)
    add_sun(sc, (-0.45, 0.35, -0.82))
    render(sc, os.path.join(out, "a2_pit_edge.png"), (4.2, 4.6, 3.0), (-1.4, -1.6, -1.4), 28, S)

    group(o, out)


def slab(sc, rects, name="Floor"):
    """Platform floor (room slab texture) over rectangles (x0, y0, x1, y1) at z = 0."""
    buf = TBuf(name)
    t = P.tile("slab_floor")
    for (a, b, c, d) in rects:
        pts = [V((a, b, 0)), V((c, b, 0)), V((c, d, 0)), V((a, d, 0))]
        buf.poly(pts, "slab_floor", [(p.x / t[0], p.y / t[1]) for p in pts], (0, 0, 1), STONE)
    ob = buf.build()
    apply_preview_materials(ob)
    return ob


def pit_floor(sc, rect, depth):
    a, b, c, d = rect
    me = bpy.data.meshes.new("PitFloor")
    me.from_pydata([(a, b, -depth), (c, b, -depth), (c, d, -depth), (a, d, -depth)], [], [(0, 1, 2, 3)])
    pf = bpy.data.objects.new("PitFloor", me)
    sc.collection.objects.link(pf)
    m = bpy.data.materials.get("PitFloorMat") or bpy.data.materials.new("PitFloorMat")
    m.use_nodes = True
    m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.004, 0.0035, 0.003, 1)
    pf.data.materials.append(m)
    return pf


def hull2d(pts):
    pts = sorted(set((round(x, 6), round(y, 6)) for x, y in pts))
    if len(pts) < 3:
        return pts
    cross = lambda o, a, b: (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    lo, hi = [], []
    for p in pts:
        while len(lo) >= 2 and cross(lo[-2], lo[-1], p) <= 0:
            lo.pop()
        lo.append(p)
    for p in reversed(pts):
        while len(hi) >= 2 and cross(hi[-2], hi[-1], p) <= 0:
            hi.pop()
        hi.append(p)
    return lo[:-1] + hi[:-1]


def clip_rect(poly, x0, y0, x1, y1):
    def clip(poly, inside, inter):
        out = []
        for i in range(len(poly)):
            a, b = poly[i - 1], poly[i]
            if inside(b):
                if not inside(a):
                    out.append(inter(a, b))
                out.append(b)
            elif inside(a):
                out.append(inter(a, b))
        return out
    def ix(x):
        return lambda a, b: (x, a[1] + (b[1] - a[1]) * (x - a[0]) / (b[0] - a[0]))
    def iy(y):
        return lambda a, b: (a[0] + (b[0] - a[0]) * (y - a[1]) / (b[1] - a[1]), y)
    for inside, inter in ((lambda p: p[0] >= x0, ix(x0)), (lambda p: p[0] <= x1, ix(x1)),
                          (lambda p: p[1] >= y0, iy(y0)), (lambda p: p[1] <= y1, iy(y1))):
        if not poly:
            break
        poly = clip(poly, inside, inter)
    return poly


def shadow_bridge(sc, centre, half, bottom, top, travel, plane_z, rect):
    """The game's shadow surface for one caster (ShadowBridgeMath.ShadowPolygon): the box's shadow on the plane,
    clipped to the chasm; drawn as dark solid stone (where the player can walk) for the group preview."""
    t = V(travel).normalized()
    pts = []
    for zx in (max(bottom, plane_z), top):
        for sx in (-1, 1):
            for sy in (-1, 1):
                p = V((centre[0] + sx * half[0], centre[1] + sy * half[1], zx))
                k = (plane_z - p.z) / t.z
                pts.append((p.x + t.x * k, p.y + t.y * k))
    poly = clip_rect(hull2d(pts), *rect)
    me = bpy.data.meshes.new("ShadowBridge")
    me.from_pydata([(x, y, plane_z) for x, y in poly], [], [list(range(len(poly)))])
    ob = bpy.data.objects.new("ShadowBridge", me)
    sc.collection.objects.link(ob)
    m = bpy.data.materials.new("ShadowBridgeMat")
    m.use_nodes = True
    pb = m.node_tree.nodes["Principled BSDF"]
    pb.inputs["Base Color"].default_value = (0.035, 0.032, 0.03, 1)
    pb.inputs["Roughness"].default_value = 0.5
    ob.data.materials.append(m)
    return ob


def group(o, out):
    """A pier casting a hard shadow across a chasm strip, the mirror and crank on the near bank."""
    depth = o["depth"]
    clear_scene()
    for l in list(bpy.data.lights):
        bpy.data.lights.remove(l)
    sc = bpy.context.scene
    preview_world(sc, 0.35)
    span, L = 4.0, 12.0          # chasm 4 m wide along X (north bank y > span/2), 12 m long
    hb = span / 2
    slab(sc, [(-20, -20, 20, -hb - COPE_W), (-20, hb + COPE_W, 20, 20),
              (-20, -hb - COPE_W, -L / 2 - COPE_W, hb + COPE_W), (L / 2 + COPE_W, -hb - COPE_W, 20, hb + COPE_W)])

    dark = lambda z: pit_dark(z, depth)
    # south rim (pit toward +y): straight pieces along x; north rim rotated 180; ends rotated +-90
    for side, (ycoord, rz) in (("s", (-hb, 0)), ("n", (hb, 180))):
        x = -L / 2
        while x < L / 2 - 1e-6:
            _, objs = build_pit_straight(2.0, depth)
            bake_ao(objs, [], 32, 0.6, dark)
            for ob in objs:
                apply_preview_materials(ob)
                ob.location = (x + 1.0, ycoord, 0)
                ob.rotation_euler = (0, 0, math.radians(rz))
            x += 2.0
    for (xc, rz) in ((-L / 2, -90), (L / 2, 90)):
        for yc in (-1.0, 1.0):
            _, objs = build_pit_straight(2.0, depth)
            bake_ao(objs, [], 32, 0.6, dark)
            for ob in objs:
                apply_preview_materials(ob)
                ob.location = (xc, yc, 0)
                ob.rotation_euler = (0, 0, math.radians(rz))
    for (cx, cy, rz) in ((-L / 2, -hb, 0), (L / 2, -hb, 90), (L / 2, hb, 180), (-L / 2, hb, -90)):
        _, objs = build_pit_corner_in()
        bake_ao(objs, [], 32, 0.6)
        for ob in objs:
            apply_preview_materials(ob)
            ob.location = (cx, cy, 0)
            ob.rotation_euler = (0, 0, math.radians(rz))
    pit_floor(sc, (-L / 2, -hb, L / 2, hb), depth)
    # the shadow surface: a faint light haze over the lit part of the chasm, solid dark where the pier's shadow is
    me = bpy.data.meshes.new("Haze")
    me.from_pydata([(-L / 2, -hb, -0.03), (L / 2, -hb, -0.03), (L / 2, hb, -0.03), (-L / 2, hb, -0.03)], [], [(0, 1, 2, 3)])
    hz = bpy.data.objects.new("Haze", me)
    sc.collection.objects.link(hz)
    hm = bpy.data.materials.new("HazeMat")
    hm.use_nodes = True
    pb = hm.node_tree.nodes["Principled BSDF"]
    pb.inputs["Base Color"].default_value = (1.0, 0.93, 0.82, 1)
    pb.inputs["Roughness"].default_value = 1.0
    pb.inputs["Alpha"].default_value = 0.035
    hz.data.materials.append(hm)
    hz.visible_shadow = False
    travel = (0.18, 0.62, -0.42)
    br = shadow_bridge(sc, (-1.0, -hb - 2.2), (0.8, 0.8), 0.0, 9.0, travel, -0.02, (-L / 2, -hb, L / 2, hb))
    br.visible_shadow = False
    # pier on the south bank, the light rakes north across the chasm
    _, objs = build_caster(1.6, 1.6, 9.0)
    bake_ao(objs, [ground(z=-4.5)], 64, 0.9)
    for ob in list(bpy.data.objects):
        if ob.name == "Ground":
            bpy.data.objects.remove(ob)
    apply_preview_materials(objs[0])
    objs[0].location = (-1.0, -hb - 2.2, 4.5)
    # mirror and crank on the near (south) bank
    _, mo = build_mirror()
    g = ground()
    bake_ao(mo, [g], 64, 0.8)
    bpy.data.objects.remove(g)
    for ob in mo:
        apply_preview_materials(ob)
    pose_mirror(mo, 25.7, 140.0)
    root = bpy.data.objects.new("MirrorRoot", None)
    sc.collection.objects.link(root)
    for ob in mo:
        if ob.parent is None:
            ob.parent = root
    root.location = (-7.5, -hb - 4.5, 0)
    _, co = build_crank()
    g = ground()
    bake_ao(co, [g], 64, 0.35)
    bpy.data.objects.remove(g)
    croot = bpy.data.objects.new("CrankRoot", None)
    sc.collection.objects.link(croot)
    for ob in co:
        apply_preview_materials(ob)
        if ob.parent is None:
            ob.parent = croot
    croot.location = (-4.4, -hb - 2.6, 0)
    croot.rotation_euler = (0, 0, math.radians(215))
    add_sun(sc, travel, strength=5.0, angle=0.25)
    render(sc, os.path.join(out, "a2_group_shadow.png"), (11.5, -12.5, 8.0), (0.0, -1.2, 0.8), 26, o["samples"])
    render(sc, os.path.join(out, "a2_group_chasm.png"), (6.5, 6.0, 3.6), (-1.0, -1.0, -0.6), 26, o["samples"])


if __name__ == "__main__":
    main()
