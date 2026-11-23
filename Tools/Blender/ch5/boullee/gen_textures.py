"""Boullee_v1 stone textures, made in Blender: procedural shader nodes baked (Cycles, EMIT) onto a unit plane, then
normalised to a common mean so the tint alone sets each surface's colour (bpal.py).

  Blender -b --factory-startup -P Tools/Blender/ch5/boullee/gen_textures.py -- [--out Assets/_Project/Art/Textures/Boullee]

TEX_Boullee_Ashlar.png    2048, tiles: 4 blocks x 4 rows running bond; per-block tone, cloudy mottle, grain, flush joints
TEX_Boullee_Smooth.png    1024, tiles: dressed stone without joints (dome, columns, entablature, ceilings)
TEX_Boullee_HallFloor.png 2048, NOT tiling: 24 m square centred on the hall; concentric dark inlay rings every 1.6 m,
                          ring bands cut into staggered slabs (about 2.4 m), polished-stone mottle
TEX_Boullee_Slab.png      1024, tiles: 2 x 2 floor slabs of 2 m with dark inlay joints
TEX_Boullee_Dark.png      1024, tiles: polished dark stone (A4): near-uniform body, faint cloud, fine pale flecks and
                          a few hairline veins (the tint makes it near-black; the shader adds the polish)
TEX_Boullee_Brick.png     1024, tiles (A5): small rough stone, 4 x 4 running bond, sunk mortar: LOWER pit walls only
TEX_Boullee_<name>_N.png  (A5) the trim map of each: RG normal (OpenGL), B micro AO, linear; from the same height field
A5 (review ③): one ashlar module (1.2 x 0.6 m), joints only 13 % darker, rounded 1.5 cm bevels in the trim map, per-block
+-5 % value and a faint hue shift, worn lighter arrises, sparse low-contrast pores (speckle < 1 %, printed per texture).
Tileable noise is 4D noise on a torus (x = cos u, y = sin u, z = cos v, w = sin v), so every repeat is seamless.
"""
import math
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "../../../.."))
TARGET_MEAN = 0.62     # linear mean every texture is scaled to (SHD_Boullee_Compiled divides by it: _TexMean)


class NT:
    """Tiny node-graph builder: every call returns an output socket."""

    def __init__(self, mat):
        self.nt = mat.node_tree
        self.nt.nodes.clear()
        self.out = self.nt.nodes.new("ShaderNodeOutputMaterial")
        tc = self.nt.nodes.new("ShaderNodeTexCoord")
        sep = self.nt.nodes.new("ShaderNodeSeparateXYZ")
        self.nt.links.new(tc.outputs["UV"], sep.inputs[0])
        self.u, self.v = sep.outputs[0], sep.outputs[1]

    def _in(self, node, i, x):
        if isinstance(x, (int, float)):
            node.inputs[i].default_value = x
        else:
            self.nt.links.new(x, node.inputs[i])

    def m(self, op, a, b=None, c=None):
        n = self.nt.nodes.new("ShaderNodeMath")
        n.operation = op
        self._in(n, 0, a)
        if b is not None:
            self._in(n, 1, b)
        if c is not None:
            self._in(n, 2, c)
        return n.outputs[0]

    def add(self, a, b): return self.m("ADD", a, b)
    def mul(self, a, b): return self.m("MULTIPLY", a, b)
    def sub(self, a, b): return self.m("SUBTRACT", a, b)
    def floor(self, a): return self.m("FLOOR", a)
    def fract(self, a): return self.m("FRACT", a)
    def mod(self, a, b): return self.m("FLOORED_MODULO", a, b)
    def mn(self, a, b): return self.m("MINIMUM", a, b)
    def mx(self, a, b): return self.m("MAXIMUM", a, b)
    def sstep(self, e0, e1, x):
        """smoothstep(e0, e1, x) (Map Range, clamped)."""
        n = self.nt.nodes.new("ShaderNodeMapRange")
        n.interpolation_type = "SMOOTHSTEP"
        n.clamp = True
        self._in(n, n.inputs.find("Value"), x)
        self._in(n, n.inputs.find("From Min"), e0)
        self._in(n, n.inputs.find("From Max"), e1)
        n.inputs["To Min"].default_value = 0.0
        n.inputs["To Max"].default_value = 1.0
        return n.outputs["Result"]

    def mixf(self, f, a, b):
        return self.add(a, self.mul(f, self.sub(b, a)))

    def torus_noise(self, u, v, period_u, period_v, feature, detail=3.0, rough=0.5, seed=0.0):
        """Seamless noise over one repeat: features about `feature` texture units across."""
        r_u = period_u / (2 * math.pi * feature)
        r_v = period_v / (2 * math.pi * feature)
        cu, su = self.mul(self.m("COSINE", self.mul(u, 2 * math.pi / period_u)), r_u), self.mul(self.m("SINE", self.mul(u, 2 * math.pi / period_u)), r_u)
        cv, sv = self.mul(self.m("COSINE", self.mul(v, 2 * math.pi / period_v)), r_v), self.mul(self.m("SINE", self.mul(v, 2 * math.pi / period_v)), r_v)
        comb = self.nt.nodes.new("ShaderNodeCombineXYZ")
        self._in(comb, 0, cu)
        self._in(comb, 1, su)
        self._in(comb, 2, cv)
        n = self.nt.nodes.new("ShaderNodeTexNoise")
        n.noise_dimensions = "4D"
        self.nt.links.new(comb.outputs[0], n.inputs["Vector"])
        self._in(n, n.inputs.find("W"), self.add(sv, seed))
        n.inputs["Scale"].default_value = 1.0
        n.inputs["Detail"].default_value = detail
        n.inputs["Roughness"].default_value = rough
        return n.outputs["Fac"]

    def plain_noise(self, x, y, scale, detail=3.0, seed=0.0):
        comb = self.nt.nodes.new("ShaderNodeCombineXYZ")
        self._in(comb, 0, x)
        self._in(comb, 1, y)
        self._in(comb, 2, seed)
        n = self.nt.nodes.new("ShaderNodeTexNoise")
        self.nt.links.new(comb.outputs[0], n.inputs["Vector"])
        n.inputs["Scale"].default_value = scale
        n.inputs["Detail"].default_value = detail
        return n.outputs["Fac"]

    def white(self, a, b, seed=0.0):
        comb = self.nt.nodes.new("ShaderNodeCombineXYZ")
        self._in(comb, 0, a)
        self._in(comb, 1, b)
        self._in(comb, 2, seed)
        n = self.nt.nodes.new("ShaderNodeTexWhiteNoise")
        n.noise_dimensions = "3D"
        self.nt.links.new(comb.outputs[0], n.inputs["Vector"])
        return n.outputs["Value"]

    def emit(self, value):
        e = self.nt.nodes.new("ShaderNodeEmission")
        comb = self.nt.nodes.new("ShaderNodeCombineColor")
        for i in range(3):
            self._in(comb, i, value)
        self.nt.links.new(comb.outputs[0], e.inputs["Color"])
        e.inputs["Strength"].default_value = 1.0
        self.nt.links.new(e.outputs[0], self.out.inputs["Surface"])


def joints(g, fu, fv, width_u, width_v):
    """1 inside a block, falling to 0 in a thin joint (soft 1-2 px edge) at the block border."""
    du = g.mn(fu, g.sub(1.0, fu))
    dv = g.mn(fv, g.sub(1.0, fv))
    ju = g.sstep(width_u * 0.5, width_u * 1.6, du)
    jv = g.sstep(width_v * 0.5, width_v * 1.6, dv)
    return g.mn(ju, jv), g.mn(g.sstep(width_u, width_u * 6, du), g.sstep(width_v, width_v * 6, dv))


def bevel_height(g, fu, fv, bw_u, bw_v, jw_u, jw_v, recess=0.3):
    """A5 trim height (0 = joint bottom, 1 = block face): a recessed joint (jw, fractions of the block) and a rounded
    1-2 cm bevel (bw) from the joint up to the face. Distances in block fractions (u, v scaled separately)."""
    du = g.mn(fu, g.sub(1.0, fu))
    dv = g.mn(fv, g.sub(1.0, fv))
    # rounded arris: quarter-circle-ish ramp (smoothstep) from the joint's edge over the bevel width
    hu = g.sstep(jw_u, jw_u + bw_u, du)
    hv = g.sstep(jw_v, jw_v + bw_v, dv)
    h = g.mn(hu, hv)
    return g.add(recess, g.mul(h, 1.0 - recess))


def ashlar(g):
    """A5 (review ③): large dressed ashlar, one module for the chapter (bpal ASHLAR_MODULE = 1.2 x 0.6 m, 4 x 4 per
    repeat, running bond). Joints only 10-15 % darker than the face (they read by the baked bevel normal / AO, not by
    paint), per-block value +-4-6 % and a faint warm / cool hue shift, lighter worn arrises (+3-5 %, broken by noise),
    pores < 1 % and low contrast."""
    n = 4.0
    U, Vv = g.mul(g.u, n), g.mul(g.v, n)
    row = g.floor(Vv)
    off = g.mul(g.mod(row, 2.0), 0.5)
    bu = g.add(U, off)
    col = g.floor(bu)
    fu, fv = g.fract(bu), g.fract(Vv)
    jm, arris = joints(g, fu, fv, 0.0055, 0.011)
    tone = g.white(g.mod(col, n), g.mod(row, n), 3.0)                      # per block (periodic over the tile)
    tone2 = g.white(g.mod(col, n), g.mod(row, n), 7.0)
    hue = g.white(g.mod(col, n), g.mod(row, n), 17.0)
    cloud = g.torus_noise(g.u, g.v, 1.0, 1.0, 0.18, detail=4.0, seed=1.0)  # mottle across blocks
    grain = g.torus_noise(g.u, g.v, 1.0, 1.0, 0.004, detail=2.0, seed=5.0)
    wear_n = g.torus_noise(g.u, g.v, 1.0, 1.0, 0.012, detail=3.0, seed=41.0)
    bed = g.sstep(0.0, 1.0, g.add(fv, g.mul(g.sub(tone2, 0.5), 0.6)))
    stone = g.add(0.80, g.mul(g.sub(tone, 0.5), 0.085))                     # +-5 % per block
    stone = g.add(stone, g.mul(g.sub(cloud, 0.5), 0.09))
    stone = g.add(stone, g.mul(g.sub(grain, 0.5), 0.05))
    stone = g.add(stone, g.mul(g.sub(bed, 0.5), 0.02))
    # worn arrises: a little lighter where the edge is chipped / handled (arris = 0 at the edge -> 1 inside)
    wear = g.mul(g.sub(1.0, arris), g.sstep(0.42, 0.62, wear_n))
    # A7 (P3.1): no lighter arrises any more (the joints must never read lighter than the face)
    stone = g.mul(stone, g.add(1.0, g.mul(wear, 0.0)))
    stone = g.mul(stone, g.sub(1.0, g.mul(pores(g, 0.0021, 21.0, 0.80, 0.86), 0.10)))
    value = g.mixf(jm, g.mul(stone, 0.86), stone)                            # joint 14 % darker (A7: 10-15 %)
    height = bevel_height(g, fu, fv, 0.0125, 0.025, 0.0035, 0.007)           # 1.5 cm bevel, ~4 mm joint
    height = g.add(height, g.mul(g.sub(cloud, 0.5), 0.04))                  # a faint dressed-face undulation
    return dict(value=value, height=height, hue=hue)


def brick(g):
    """A5: small rough brick-stone for the LOWER pit walls only (bpal BRICK_MODULE): 4 x 4 per repeat, running bond,
    wider sunk mortar, rough split faces, stronger per-brick variation (top solemn, bottom coarse)."""
    n = 4.0
    U, Vv = g.mul(g.u, n), g.mul(g.v, n)
    row = g.floor(Vv)
    off = g.mul(g.mod(row, 2.0), 0.5)
    bu = g.add(U, off)
    col = g.floor(bu)
    fu, fv = g.fract(bu), g.fract(Vv)
    jm, arris = joints(g, fu, fv, 0.022, 0.044)
    tone = g.white(g.mod(col, n), g.mod(row, n), 51.0)
    hue = g.white(g.mod(col, n), g.mod(row, n), 53.0)
    cloud = g.torus_noise(g.u, g.v, 1.0, 1.0, 0.05, detail=4.0, seed=55.0)
    rough = g.torus_noise(g.u, g.v, 1.0, 1.0, 0.012, detail=4.0, seed=57.0)
    stone = g.add(0.78, g.mul(g.sub(tone, 0.5), 0.16))
    stone = g.add(stone, g.mul(g.sub(cloud, 0.5), 0.10))
    stone = g.add(stone, g.mul(g.sub(rough, 0.5), 0.08))
    value = g.mixf(jm, g.mul(stone, 0.70), stone)
    height = bevel_height(g, fu, fv, 0.03, 0.06, 0.012, 0.024, recess=0.0)
    height = g.add(height, g.mul(g.sub(rough, 0.5), 0.15))                  # split, uneven faces
    return dict(value=value, height=height, hue=hue)


def pores(g, feature, seed, lo=0.66, hi=0.74):
    """Small dark pits (limestone): 1 inside a pore. Seamless (torus noise)."""
    n = g.torus_noise(g.u, g.v, 1.0, 1.0, feature, detail=1.0, rough=0.4, seed=seed)
    return g.sstep(lo, hi, n)


def smooth(g):
    cloud = g.torus_noise(g.u, g.v, 1.0, 1.0, 0.22, detail=4.0, seed=2.0)
    fine = g.torus_noise(g.u, g.v, 1.0, 1.0, 0.03, detail=3.0, seed=4.0)
    grain = g.torus_noise(g.u, g.v, 1.0, 1.0, 0.006, detail=2.0, seed=9.0)
    s = g.add(0.80, g.mul(g.sub(cloud, 0.5), 0.10))
    s = g.add(s, g.mul(g.sub(fine, 0.5), 0.05))
    s = g.add(s, g.mul(g.sub(grain, 0.5), 0.04))
    s = g.mul(s, g.sub(1.0, g.mul(pores(g, 0.004, 23.0, 0.80, 0.86), 0.08)))   # A5: sparse, low-contrast pores
    return dict(value=s, height=g.add(0.5, g.mul(g.sub(fine, 0.5), 0.3)), hue=None)


def dark(g):
    """Polished dark stone: a calm body (it is the polish that reads), slow cloud, fine pale flecks, hairline veins."""
    cloud = g.torus_noise(g.u, g.v, 1.0, 1.0, 0.25, detail=3.0, seed=31.0)
    fine = g.torus_noise(g.u, g.v, 1.0, 1.0, 0.02, detail=2.0, seed=33.0)
    fleck = g.sstep(0.70, 0.76, g.torus_noise(g.u, g.v, 1.0, 1.0, 0.0028, detail=1.0, rough=0.3, seed=35.0))
    vn = g.torus_noise(g.u, g.v, 1.0, 1.0, 0.3, detail=4.0, rough=0.5, seed=37.0)
    vein = g.sub(1.0, g.sstep(0.0, 0.0035, g.m("ABSOLUTE", g.sub(vn, 0.5))))   # thin lines on the noise's 0.5 contour
    s = g.add(0.55, g.mul(g.sub(cloud, 0.5), 0.10))
    s = g.add(s, g.mul(g.sub(fine, 0.5), 0.05))
    s = g.add(s, g.mul(vein, 0.14))
    return dict(value=g.add(s, g.mul(fleck, 0.18)), height=None, hue=None)


def hall_floor(g, span=24.0, ring=1.6, inlay=0.05, slab=2.4):
    x, y = g.mul(g.sub(g.u, 0.5), span), g.mul(g.sub(g.v, 0.5), span)
    r = g.m("SQRT", g.add(g.mul(x, x), g.mul(y, y)))
    band = g.floor(g.m("DIVIDE", r, ring))
    fr = g.fract(g.m("DIVIDE", r, ring))
    dr = g.mul(g.mn(fr, g.sub(1.0, fr)), ring)                              # metres to the nearest ring line
    ring_line = g.sub(1.0, g.sstep(inlay * 0.35, inlay * 0.65, dr))          # 1 on the inlay
    theta = g.m("ARCTAN2", y, x)
    rmid = g.mul(g.add(band, 0.5), ring)
    nseg = g.mx(1.0, g.m("ROUND", g.m("DIVIDE", g.mul(rmid, 2 * math.pi), slab)))
    a = g.add(g.mul(g.add(g.m("DIVIDE", theta, 2 * math.pi), 0.5), nseg), g.mul(g.mod(band, 2.0), 0.5))
    fa = g.fract(a)
    da = g.mul(g.m("DIVIDE", g.mn(fa, g.sub(1.0, fa)), nseg), g.mul(rmid, 2 * math.pi))   # metres to a radial joint
    joint = g.sub(1.0, g.sstep(0.004, 0.012, da))
    seg = g.floor(a)
    tone = g.white(band, g.mod(seg, nseg), 11.0)
    cloud = g.plain_noise(x, y, 0.45, detail=4.0, seed=3.0)
    grain = g.plain_noise(x, y, 18.0, detail=2.0, seed=8.0)
    # A7 (P1.7): the centre is an intentional emblem, not a dark "drain" disc: a paler stone medallion (r 0.55 m) with
    # a thin dark ring at 0.62 m and eight fine rays (a compass rose inlaid flush)
    disc = g.sub(1.0, g.sstep(0.54, 0.56, r))
    ring0 = g.sub(1.0, g.sstep(0.010, 0.018, g.m("ABSOLUTE", g.sub(r, 0.62))))
    fa8 = g.fract(g.add(g.mul(g.m("DIVIDE", theta, 2 * math.pi), 8.0), 0.5))
    dray = g.mul(g.mn(fa8, g.sub(1.0, fa8)), g.mul(r, 2 * math.pi / 8.0))
    rays = g.mul(g.sub(1.0, g.sstep(0.006, 0.012, dray)), g.mul(g.sstep(0.10, 0.14, r), g.sub(1.0, g.sstep(0.50, 0.54, r))))
    s = g.add(0.82, g.mul(g.sub(tone, 0.5), 0.06))
    s = g.add(s, g.mul(g.sub(cloud, 0.5), 0.10))
    s = g.add(s, g.mul(g.sub(grain, 0.5), 0.04))
    s = g.mixf(g.mul(joint, 0.5), s, g.mul(s, 0.88))
    s = g.mixf(ring_line, s, 0.36)
    s = g.mixf(disc, s, g.mul(s, 1.10))
    s = g.mixf(ring0, s, 0.36)
    s = g.mixf(rays, s, g.mul(s, 0.62))
    # height: slab joints sunk (3 cm wide arris at 12 mm/px reads only as a soft groove), inlays flush
    h = g.sstep(0.004, 0.03, da)
    return dict(value=s, height=g.add(0.4, g.mul(h, 0.6)), hue=None)


def slab(g):
    n = 2.0
    U, Vv = g.mul(g.u, n), g.mul(g.v, n)
    fu, fv = g.fract(U), g.fract(Vv)
    jm, _ = joints(g, fu, fv, 0.007, 0.007)
    tone = g.white(g.mod(g.floor(U), n), g.mod(g.floor(Vv), n), 13.0)
    hue = g.white(g.mod(g.floor(U), n), g.mod(g.floor(Vv), n), 19.0)
    cloud = g.torus_noise(g.u, g.v, 1.0, 1.0, 0.2, detail=4.0, seed=6.0)
    grain = g.torus_noise(g.u, g.v, 1.0, 1.0, 0.006, detail=2.0, seed=12.0)
    s = g.add(0.82, g.mul(g.sub(tone, 0.5), 0.08))
    s = g.add(s, g.mul(g.sub(cloud, 0.5), 0.10))
    s = g.add(s, g.mul(g.sub(grain, 0.5), 0.04))
    value = g.mixf(jm, g.mul(s, 0.82), s)
    height = bevel_height(g, fu, fv, 0.006, 0.006, 0.0035, 0.0035)          # 1.2 cm arris on 2 m slabs
    return dict(value=value, height=height, hue=hue)


# A4 look-dev rules §1: roughness lives in each texture's alpha (linear, data). It is derived from the same procedural
# value field: joints, pores and pits (the dark end) are rougher, worn proud faces (the light end) a little smoother,
# so every surface varies by ±0.1-0.2 instead of one flat number. (min, max) per texture:
ROUGHNESS = {"Ashlar": (0.66, 0.86), "Smooth": (0.52, 0.76), "HallFloor": (0.36, 0.58), "Slab": (0.50, 0.72),
             "Dark": (0.24, 0.42), "Brick": (0.80, 0.95)}

# A5 trim maps (review ③): every texture also gets TEX_Boullee_<name>_N.png, baked from the same procedural height:
# RG = tangent-space normal (OpenGL, Y+ = +v), B = micro AO (joints / bevel feet), linear data. Real-world size of one
# texture repeat (metres along u, v: bpal tile of the keys that use it) and of one height unit (metres), so the bevel
# normal has its true slope: 1-2 cm bevels without a single extra triangle (Room_H is already 50 k).
TRIM = {"Ashlar": ((4.8, 2.4), 0.017), "Brick": ((1.6, 0.8), 0.02), "Smooth": ((2.0, 2.0), 0.004),
        "HallFloor": ((24.0, 24.0), 0.01), "Slab": ((4.0, 4.0), 0.012), "Dark": ((1.2, 1.2), 0.0)}

TEXTURES = [("Ashlar", 2048, ashlar), ("Smooth", 1024, smooth), ("HallFloor", 2048, hall_floor), ("Slab", 1024, slab),
            ("Dark", 1024, dark), ("Brick", 1024, brick)]


def bake_socket(sc, plane, g, mat, socket, res, name):
    import numpy as np
    e = g.nt.nodes.new("ShaderNodeEmission")
    comb = g.nt.nodes.new("ShaderNodeCombineColor")
    for i in range(3):
        g._in(comb, i, socket)
    g.nt.links.new(comb.outputs[0], e.inputs["Color"])
    g.nt.links.new(e.outputs[0], g.out.inputs["Surface"])
    img = bpy.data.images.new(name, res, res, alpha=False, float_buffer=True)
    tn = mat.node_tree.nodes.new("ShaderNodeTexImage")
    tn.image = img
    mat.node_tree.nodes.active = tn
    bpy.ops.object.select_all(action="DESELECT")
    plane.select_set(True)
    bpy.context.view_layer.objects.active = plane
    sc.render.bake.margin = 0
    bpy.ops.object.bake(type="EMIT")
    px = np.empty(res * res * 4, np.float32)
    img.pixels.foreach_get(px)
    return px.reshape(res, res, 4)[..., 0].copy()


def box_blur_periodic(a, r):
    import numpy as np
    for axis in (0, 1):
        acc = np.zeros_like(a)
        for k in range(-r, r + 1):
            acc += np.roll(a, k, axis)
        a = acc / (2 * r + 1)
    return a


def save_png(path, rgba, res, name):
    o = bpy.data.images.new(name, res, res, alpha=True)
    o.alpha_mode = "STRAIGHT"
    o.pixels.foreach_set(rgba.ravel())
    o.filepath_raw = path
    o.file_format = "PNG"
    o.save()


def main():
    import numpy as np
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = os.path.abspath(argv[argv.index("--out") + 1]) if "--out" in argv else os.path.join(ROOT, "Assets/_Project/Art/Textures/Boullee")
    only = [a for a in argv if not a.startswith("--") and a != out]
    os.makedirs(out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.samples = 4
    sc.cycles.use_denoising = False
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        prefs.compute_device_type = "METAL"
        prefs.get_devices()
        for d in prefs.devices:
            d.use = d.type == "METAL"
        sc.cycles.device = "GPU"
    except Exception:
        pass
    bpy.ops.mesh.primitive_plane_add(size=1.0)
    plane = bpy.context.active_object
    for name, res, fn in TEXTURES:
        if only and name not in only:
            continue
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        g = NT(mat)
        parts = fn(g)
        plane.data.materials.clear()
        plane.data.materials.append(mat)
        val = np.clip(bake_socket(sc, plane, g, mat, parts["value"], res, name + "_v"), 0, None)
        hue = bake_socket(sc, plane, g, mat, parts["hue"], res, name + "_h") if parts.get("hue") is not None else None
        hgt = bake_socket(sc, plane, g, mat, parts["height"], res, name + "_z") if parts.get("height") is not None else None
        # the values above are the stone's lightness on a display scale: treat them as sRGB, normalise in linear
        lin = np.where(val <= 0.04045, val / 12.92, ((val + 0.055) / 1.055) ** 2.4)
        lin *= TARGET_MEAN / max(1e-6, float(lin.mean()))
        lin = np.clip(lin, 0, 1)
        rgb_lin = np.repeat(lin[..., None], 3, axis=2)
        if hue is not None:      # A5: a faint per-block warm / cool shift (+-1.5 % R vs B, luminance kept)
            hshift = (hue - 0.5) * 0.03
            rgb_lin[..., 0] *= 1.0 + hshift
            rgb_lin[..., 2] *= 1.0 - hshift
        rgb_lin = np.clip(rgb_lin, 0, 1)
        srgb = np.where(rgb_lin <= 0.0031308, rgb_lin * 12.92, 1.055 * np.power(rgb_lin, 1 / 2.4) - 0.055)
        grey = srgb.mean(axis=2)
        rgba = np.ones((res, res, 4), np.float32)
        rgba[..., :3] = srgb
        rmin, rmax = ROUGHNESS[name]
        z = (grey - float(grey.mean())) / max(1e-4, float(grey.std()))      # centred on the texture's mean value
        rgba[..., 3] = np.clip((rmin + rmax) * 0.5 - z * (rmax - rmin) * 0.25, rmin, rmax)
        path = os.path.join(out, f"TEX_Boullee_{name}.png")
        save_png(path, rgba, res, name + "_8")
        # speckle check (review: black pits < 1 %): pixels 18 % darker than their 9 x 9 neighbourhood, joints excluded
        nb = box_blur_periodic(grey, 4)
        spk = float(((grey < nb * 0.82) & (nb > np.percentile(grey, 20))).mean())
        print(f"ROUGHNESS {name} mean {float(rgba[..., 3].mean()):.3f} range {float(rgba[..., 3].min()):.2f}-{float(rgba[..., 3].max()):.2f}")
        print(f"TEXTURE {name} {res} linear mean {float(lin.mean()):.3f} min {float(lin.min()):.3f} max {float(lin.max()):.3f} speckle {spk * 100:.2f} % -> {path}")
        # trim map: normal from the height's slope in metres, micro AO from cavities
        (mu, mv), unit = TRIM[name]
        nrm = np.ones((res, res, 4), np.float32)
        nrm[..., 0] = nrm[..., 1] = 0.5
        if hgt is not None and unit > 0:
            h = hgt * unit
            dhx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / (2 * mu / res)
            dhy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / (2 * mv / res)
            n = np.stack([-dhx, -dhy, np.ones_like(h)], axis=2)
            n /= np.linalg.norm(n, axis=2, keepdims=True)
            cav = np.clip(box_blur_periodic(h, 5) - h, 0, None)
            ao = 1.0 - 0.35 * np.clip(cav / (0.35 * unit), 0, 1)
            nrm[..., 0] = n[..., 0] * 0.5 + 0.5
            nrm[..., 1] = n[..., 1] * 0.5 + 0.5
            nrm[..., 2] = ao
            tilt = np.degrees(np.arccos(np.clip(n[..., 2], -1, 1)))
            print(f"TRIM {name}: bevel/joint pixels {float((tilt > 8).mean()) * 100:.1f} %, max tilt {float(tilt.max()):.0f} deg, "
                  f"AO min {float(ao.min()):.2f} mean {float(ao.mean()):.3f}")
        save_png(os.path.join(out, f"TEX_Boullee_{name}_N.png"), nrm, res, name + "_n")


if __name__ == "__main__":
    main()
