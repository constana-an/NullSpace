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
A4: the limestones (Ashlar, Smooth) gain fine pitting (small dark pores) so they read rough next to the polished stone.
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


def ashlar(g):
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
    cloud = g.torus_noise(g.u, g.v, 1.0, 1.0, 0.18, detail=4.0, seed=1.0)  # mottle across blocks
    grain = g.torus_noise(g.u, g.v, 1.0, 1.0, 0.004, detail=2.0, seed=5.0)
    # inside each block: a soft gradient (bedding) shifted per block
    bed = g.sstep(0.0, 1.0, g.add(fv, g.mul(g.sub(tone2, 0.5), 0.6)))
    stone = g.add(0.80, g.mul(g.sub(tone, 0.5), 0.10))
    stone = g.add(stone, g.mul(g.sub(cloud, 0.5), 0.16))
    stone = g.add(stone, g.mul(g.sub(grain, 0.5), 0.07))
    stone = g.add(stone, g.mul(g.sub(bed, 0.5), 0.025))
    stone = g.mul(stone, g.add(0.94, g.mul(arris, 0.06)))                   # worn arrises: a hair darker at edges
    stone = g.mul(stone, g.sub(1.0, g.mul(pores(g, 0.0021, 21.0), 0.22)))   # A4: limestone pitting
    return g.mixf(jm, 0.50, stone)


def pores(g, feature, seed):
    """Small dark pits (limestone): 1 inside a pore. Seamless (torus noise)."""
    n = g.torus_noise(g.u, g.v, 1.0, 1.0, feature, detail=1.0, rough=0.4, seed=seed)
    return g.sstep(0.66, 0.74, n)


def smooth(g):
    cloud = g.torus_noise(g.u, g.v, 1.0, 1.0, 0.22, detail=4.0, seed=2.0)
    fine = g.torus_noise(g.u, g.v, 1.0, 1.0, 0.03, detail=3.0, seed=4.0)
    grain = g.torus_noise(g.u, g.v, 1.0, 1.0, 0.006, detail=2.0, seed=9.0)
    s = g.add(0.80, g.mul(g.sub(cloud, 0.5), 0.14))
    s = g.add(s, g.mul(g.sub(fine, 0.5), 0.06))
    s = g.add(s, g.mul(g.sub(grain, 0.5), 0.05))
    return g.mul(s, g.sub(1.0, g.mul(pores(g, 0.004, 23.0), 0.16)))       # A4: finer pitting on dressed stone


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
    return g.add(s, g.mul(fleck, 0.30))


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
    centre = g.sub(1.0, g.sstep(0.35, 0.5, r))                              # a dark inlaid centre disc
    s = g.add(0.82, g.mul(g.sub(tone, 0.5), 0.06))
    s = g.add(s, g.mul(g.sub(cloud, 0.5), 0.12))
    s = g.add(s, g.mul(g.sub(grain, 0.5), 0.05))
    s = g.mixf(g.mul(joint, 0.5), s, g.mul(s, 0.86))
    s = g.mixf(ring_line, s, 0.36)
    return g.mixf(centre, s, 0.36)


def slab(g):
    n = 2.0
    U, Vv = g.mul(g.u, n), g.mul(g.v, n)
    fu, fv = g.fract(U), g.fract(Vv)
    jm, _ = joints(g, fu, fv, 0.007, 0.007)
    tone = g.white(g.mod(g.floor(U), n), g.mod(g.floor(Vv), n), 13.0)
    cloud = g.torus_noise(g.u, g.v, 1.0, 1.0, 0.2, detail=4.0, seed=6.0)
    grain = g.torus_noise(g.u, g.v, 1.0, 1.0, 0.006, detail=2.0, seed=12.0)
    s = g.add(0.82, g.mul(g.sub(tone, 0.5), 0.07))
    s = g.add(s, g.mul(g.sub(cloud, 0.5), 0.12))
    s = g.add(s, g.mul(g.sub(grain, 0.5), 0.05))
    return g.mixf(jm, 0.36, s)


# A4 look-dev rules §1: roughness lives in each texture's alpha (linear, data). It is derived from the same procedural
# value field: joints, pores and pits (the dark end) are rougher, worn proud faces (the light end) a little smoother,
# so every surface varies by ±0.1-0.2 instead of one flat number. (min, max) per texture:
ROUGHNESS = {"Ashlar": (0.68, 0.88), "Smooth": (0.52, 0.76), "HallFloor": (0.36, 0.58), "Slab": (0.50, 0.72),
             "Dark": (0.24, 0.42)}

TEXTURES = [("Ashlar", 2048, ashlar), ("Smooth", 1024, smooth), ("HallFloor", 2048, hall_floor), ("Slab", 1024, slab), ("Dark", 1024, dark)]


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
        g.emit(fn(g))
        img = bpy.data.images.new(name, res, res, alpha=False, float_buffer=True)
        tn = mat.node_tree.nodes.new("ShaderNodeTexImage")
        tn.image = img
        mat.node_tree.nodes.active = tn
        plane.data.materials.clear()
        plane.data.materials.append(mat)
        bpy.ops.object.select_all(action="DESELECT")
        plane.select_set(True)
        bpy.context.view_layer.objects.active = plane
        sc.render.bake.margin = 0
        bpy.ops.object.bake(type="EMIT")
        px = np.empty(res * res * 4, np.float32)
        img.pixels.foreach_get(px)
        px = px.reshape(res, res, 4)
        val = np.clip(px[..., 0], 0, None)
        # the values above are the stone's lightness on a display scale: treat them as sRGB, normalise in linear
        lin = np.where(val <= 0.04045, val / 12.92, ((val + 0.055) / 1.055) ** 2.4)
        lin *= TARGET_MEAN / max(1e-6, float(lin.mean()))
        lin = np.clip(lin, 0, 1)
        srgb = np.where(lin <= 0.0031308, lin * 12.92, 1.055 * np.power(lin, 1 / 2.4) - 0.055)
        o = bpy.data.images.new(name + "_8", res, res, alpha=True)
        o.alpha_mode = "STRAIGHT"
        rgba = np.ones((res, res, 4), np.float32)
        rgba[..., 0] = rgba[..., 1] = rgba[..., 2] = srgb
        rmin, rmax = ROUGHNESS[name]
        z = (srgb - float(srgb.mean())) / max(1e-4, float(srgb.std()))      # centred on the texture's mean value
        rgba[..., 3] = np.clip((rmin + rmax) * 0.5 - z * (rmax - rmin) * 0.25, rmin, rmax)
        o.pixels.foreach_set(rgba.ravel())   # byte image: values are display (sRGB) encoded
        path = os.path.join(out, f"TEX_Boullee_{name}.png")
        o.filepath_raw = path
        o.file_format = "PNG"
        o.save()
        print(f"ROUGHNESS {name} mean {float(rgba[..., 3].mean()):.3f} range {float(rgba[..., 3].min()):.2f}-{float(rgba[..., 3].max()):.2f}")
        print(f"TEXTURE {name} {res} linear mean {float(lin.mean()):.3f} min {float(lin.min()):.3f} max {float(lin.max()):.3f} -> {path}")


if __name__ == "__main__":
    main()
