"""Chapter 3 art direction CONCEPT, round 4 — J: ISLAMIC GEOMETRIC / MASHRABIYA LIGHT (after the Alhambra,
Nasir-ol-Molk, and the light-diaphragm walls of the Institut du Monde Arabe). Concept render only (Cycles).

Picture language: ivory / sand plaster, a zellige tile dado (flush, 8-point star-and-cross pattern in turquoise,
deep blue and white), a three-tier muqarnas cornice above 3.2 m, and carved geometric screens (mashrabiya) in the
East / West walls and two ceiling lanterns that throw crisp star-patterned sunlight across floor and walls: the room
is "drawn" by light. The PUZZLE light is the one unpatterned thing in the room: a clean round shaft from a plain
oculus onto the floor sensor (with a soft glowing core), so it never reads as decoration.
H-1 = sealed door framed in red-glazed tile (Signal Red); H-2 = connected, bright white-gold membrane.

Game rules respected: 8 x 10 x 4 m interior, flat floor, North doors 2.2 m square at x = -2.2 / +2.2, plates H-1 / H-2,
EXIT, sensor; below 3 m everything is flush (tile / screen planes / <= 2 cm), deep muqarnas only above 3.2 m.

The star patterns are generated here with numpy (no downloads): one 2 x 2 cell image for the screen mask and one for
the zellige colours; in Unity both are a single small texture (or an analytic SDF in the shader).

Headless:  Blender -b --factory-startup -P Tools/Blender/c3_style_J_mashrabiya.py -- <shot 1|2> <out.png> [--preview]
"""
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import concept_common as cc  # noqa: E402
from concept_common import box, cyl, flat, hexc, text  # noqa: E402
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
SHOT, OUT = int(argv[0]), argv[1]
cc.PREVIEW = "--preview" in argv
W, D, H, OPEN, T = cc.W, cc.D, cc.H, cc.OPEN, cc.T
FONT = "/Library/Fonts/Arial Unicode.ttf"

PLASTER = "#EAE0CC"
SAND = "#DCC7A2"
COBALT = "#1C3F8E"
TURQ = "#1E9C98"
WHITE = "#F3EEE2"
RED = "#C8322B"
CEDAR = "#7A4A2A"

SUN_ELEV, SUN_AZIM = 58.0, 65.0         # light travels west and a little north
SENSOR = (-2.4, 5.6)
LANTERNS = ((1.6, 2.6, 2.0), (1.6, 6.6, 2.0), (1.0, 9.05, 1.5))     # ceiling screen centres (2 x 2 m)


# ------------------------------------------------------------------------------------------------ pattern images

def star_fields(n_px, cells):
    """Signed distances of the 8-point star (outer), an inner star, and the corner rhombus, per pixel (cell units)."""
    s = (np.arange(n_px) + 0.5) / n_px * cells
    U, V = np.meshgrid(s, s)
    ci, cj = np.floor(U), np.floor(V)
    u, v = U - ci - 0.5, V - cj - 0.5
    au, av = np.abs(u), np.abs(v)

    def star(R):
        return np.minimum(np.maximum(au, av) - R / math.sqrt(2), (au + av - R) / math.sqrt(2))
    outer, inner = star(0.5), star(0.3)
    cu, cv = 0.5 - au, 0.5 - av                  # distance to the nearest cell corner
    rh = (cu + cv - 0.2) / math.sqrt(2)
    checker = ((ci + cj) % 2).astype(bool)
    return outer, inner, rh, checker


def make_image(name, rgba):
    h, w = rgba.shape[:2]
    img = bpy.data.images.new(name, w, h, alpha=True, float_buffer=False)
    img.pixels.foreach_set(rgba.astype(np.float32).ravel())
    img.pack()
    return img


def screen_mask_image():
    """1 = solid lattice, 0 = open. Bars ~ 4 cm on a 0.3 m cell."""
    o, i, r, _ = star_fields(1024, 2)
    w = 0.05
    solid = (np.abs(o) < w) | (np.abs(i) < w * 0.8) | (np.abs(r) < w * 0.8)
    a = solid.astype(np.float32)
    rgba = np.stack([a, a, a, np.ones_like(a)], -1)
    return make_image("screen_mask", rgba)


def zellige_image():
    o, i, r, chk = star_fields(1024, 2)
    lin = lambda h: np.array(hexc(h)[:3])
    out = np.zeros(o.shape + (3,))
    out[:] = lin(WHITE)                                      # crosses / background
    star_a = np.where(chk[..., None], lin(COBALT), lin(TURQ))
    star_b = np.where(chk[..., None], lin(TURQ), lin(COBALT))
    out = np.where((o < 0)[..., None], star_a, out)
    out = np.where((i < 0)[..., None], star_b, out)
    out = np.where((r < 0)[..., None], lin("#C79A3A"), out)  # honey rhombus at the corners
    grout = (np.abs(o) < 0.018) | (np.abs(i) < 0.014) | (np.abs(r) < 0.014)
    out = np.where(grout[..., None], lin("#FBF8F0"), out)
    rgba = np.concatenate([out, np.ones(o.shape + (1,))], -1)
    return make_image("zellige", rgba), make_image("zellige_grout", np.stack([grout.astype(float)] * 3 + [np.ones(o.shape)], -1))


# ------------------------------------------------------------------------------------------------ helpers

def poly_prism(name, pts, depth, material, plane="y", at=0.0, bm=None):
    own = bm is None
    bm = bm or bmesh.new()
    vs = [bm.verts.new((u, at, v) if plane == "y" else (at, u, v) if plane == "x" else (u, v, at)) for u, v in pts]
    f = bm.faces.new(vs)
    vec = {"y": (0, -depth, 0), "x": (depth, 0, 0), "z": (0, 0, depth)}[plane]
    ext = bmesh.ops.extrude_face_region(bm, geom=[f])
    bmesh.ops.translate(bm, vec=vec, verts=[e for e in ext["geom"] if isinstance(e, bmesh.types.BMVert)])
    if not own:
        return None
    return finish(name, bm, material)


def finish(name, bm, material):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = cc.link(bpy.data.objects.new(name, me))
    ob.data.materials.append(material)
    return ob


def arc(cx, cy, r, a0, a1, n=24):
    return [(cx + r * math.cos(a0 + (a1 - a0) * i / n), cy + r * math.sin(a0 + (a1 - a0) * i / n)) for i in range(n + 1)]


def pointed(u, base, spring, h, n=16):
    right = arc(u - h, spring, 2 * h, 0, math.pi / 3, n)
    left = arc(u + h, spring, 2 * h, 2 * math.pi / 3, math.pi, n)
    return [(u - h, base), (u + h, base)] + right[:-1] + [(u, spring + math.sqrt(3) * h)] + left[1:]


CUT_M = None


def cutter_m():
    global CUT_M
    CUT_M = CUT_M or flat("cutter", "#000000")
    return CUT_M


def cut(target, cutter):
    cutter.hide_render = cutter.hide_viewport = True
    mod = target.modifiers.new("cut", "BOOLEAN")
    mod.operation = "DIFFERENCE"
    mod.solver = "EXACT"
    mod.object = cutter


def sun_dir():
    e, a = math.radians(SUN_ELEV), math.radians(SUN_AZIM)
    return Vector((-math.sin(a) * math.cos(e), math.cos(a) * math.cos(e), -math.sin(e)))


def wall_uv(nt, scale):
    """Object coords -> (x + y, z) / scale, so one material works on walls facing either axis (and floors via x, y)."""
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["Object"], sep.inputs["Vector"])
    add = nt.nodes.new("ShaderNodeMath")
    add.operation = "ADD"
    nt.links.new(sep.outputs["X"], add.inputs[0])
    nt.links.new(sep.outputs["Y"], add.inputs[1])
    comb = nt.nodes.new("ShaderNodeCombineXYZ")
    nt.links.new(add.outputs[0], comb.inputs["X"])
    nt.links.new(sep.outputs["Z"], comb.inputs["Y"])
    sc = nt.nodes.new("ShaderNodeVectorMath")
    sc.operation = "SCALE"
    sc.inputs["Scale"].default_value = 1 / scale
    nt.links.new(comb.outputs[0], sc.inputs[0])
    return sc.outputs[0], tc


# ------------------------------------------------------------------------------------------------ materials

def plaster(name, color, rough=0.85, noise=0.05):
    m, nt, b = cc.principled(name)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    nz = nt.nodes.new("ShaderNodeTexNoise")
    nz.inputs["Scale"].default_value = 1.4
    nz.inputs["Detail"].default_value = 6
    nt.links.new(tc.outputs["Object"], nz.inputs["Vector"])
    mx = nt.nodes.new("ShaderNodeMix")
    mx.data_type = "RGBA"
    mx.blend_type = "OVERLAY"
    mx.inputs["Factor"].default_value = noise
    a = [i for i in mx.inputs if i.name == "A" and i.type == "RGBA"][0]
    bb = [i for i in mx.inputs if i.name == "B" and i.type == "RGBA"][0]
    out = [o for o in mx.outputs if o.name == "Result" and o.type == "RGBA"][0]
    a.default_value = hexc(color)
    nt.links.new(nz.outputs["Color"], bb)
    nt.links.new(out, b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = rough
    return m


def zellige_mat(img, grout, cell=0.25):
    m, nt, b = cc.principled("zellige")
    uv, _ = wall_uv(nt, cell * 2)
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = img
    t.interpolation = "Closest"
    nt.links.new(uv, t.inputs["Vector"])
    nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
    g = nt.nodes.new("ShaderNodeTexImage")
    g.image = grout
    g.image.colorspace_settings.name = "Non-Color"
    nt.links.new(uv, g.inputs["Vector"])
    bump = nt.nodes.new("ShaderNodeBump")
    bump.invert = True
    bump.inputs["Strength"].default_value = 0.6
    bump.inputs["Distance"].default_value = 0.003
    nt.links.new(g.outputs["Color"], bump.inputs["Height"])
    nt.links.new(bump.outputs["Normal"], b.inputs["Normal"])
    # glazed: each tile slightly wavy (zellige is hand-cut), glossy
    nz = nt.nodes.new("ShaderNodeTexNoise")
    nz.inputs["Scale"].default_value = 18
    nt.links.new(uv, nz.inputs["Vector"])
    b2 = nt.nodes.new("ShaderNodeBump")
    b2.inputs["Strength"].default_value = 0.08
    nt.links.new(nz.outputs["Fac"], b2.inputs["Height"])
    nt.links.new(b2.outputs["Normal"], bump.inputs["Normal"])
    b.inputs["Roughness"].default_value = 0.18
    b.inputs["Coat Weight"].default_value = 0.4
    return m


def screen_mat(name, mask, cell=0.3, color=CEDAR, plane="xz"):
    """Pierced screen: opaque lattice where mask = 1, fully transparent (to camera AND sun) elsewhere."""
    m, nt, b = cc.principled(name)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["Object"], sep.inputs["Vector"])
    comb = nt.nodes.new("ShaderNodeCombineXYZ")
    a_, b_ = {"xz": ("X", "Z"), "yz": ("Y", "Z"), "xy": ("X", "Y")}[plane]
    nt.links.new(sep.outputs[a_], comb.inputs["X"])
    nt.links.new(sep.outputs[b_], comb.inputs["Y"])
    sc = nt.nodes.new("ShaderNodeVectorMath")
    sc.operation = "SCALE"
    sc.inputs["Scale"].default_value = 1 / (2 * cell)
    nt.links.new(comb.outputs[0], sc.inputs[0])
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = mask
    t.image.colorspace_settings.name = "Non-Color"
    nt.links.new(sc.outputs[0], t.inputs["Vector"])
    gt = nt.nodes.new("ShaderNodeMath")
    gt.operation = "GREATER_THAN"
    gt.inputs[1].default_value = 0.5
    nt.links.new(t.outputs["Color"], gt.inputs[0])
    nt.links.new(gt.outputs[0], b.inputs["Alpha"])
    b.inputs["Base Color"].default_value = hexc(color)
    b.inputs["Roughness"].default_value = 0.7
    return m


def emissive(name, color, strength):
    return flat(name, color, rough=0.5, emit=color, strength=strength)


def volume_mat(name, density, color="#FFF6EA", emit=None, emit_s=0.0, aniso=0.4):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    v = nt.nodes.new("ShaderNodeVolumePrincipled")
    v.inputs["Density"].default_value = density
    v.inputs["Color"].default_value = hexc(color)
    v.inputs["Anisotropy"].default_value = aniso
    if emit:
        v.inputs["Emission Color"].default_value = hexc(emit)
        v.inputs["Emission Strength"].default_value = emit_s
    nt.links.new(v.outputs["Volume"], nt.nodes["Material Output"].inputs["Volume"])
    return m


# ------------------------------------------------------------------------------------------------ scene

def muqarnas(mat):
    """Three corbelled tiers (3.25 -> 4.0 m) on all four walls, each with a row of pointed niches, offset by half a
    cell per tier so the cells stagger like honeycomb."""
    tiers = 3
    th = 0.25
    step = 0.27
    for k in range(tiers):
        z0 = 3.25 + k * th
        dk = 0.1 + 0.11 * k
        off = (k % 2) * step / 2
        for wall in ("N", "S", "E", "W"):
            length = W if wall in "NS" else D
            if wall == "N":
                band = box(f"mq_{wall}{k}", (0, D - dk / 2, z0 + th / 2), (W, dk, th), mat)
            elif wall == "S":
                band = box(f"mq_{wall}{k}", (0, dk / 2, z0 + th / 2), (W, dk, th), mat)
            elif wall == "E":
                band = box(f"mq_{wall}{k}", (W / 2 - dk / 2, D / 2, z0 + th / 2), (dk, D, th), mat)
            else:
                band = box(f"mq_{wall}{k}", (-W / 2 + dk / 2, D / 2, z0 + th / 2), (dk, D, th), mat)
            bm = bmesh.new()
            u0 = (-W / 2 if wall in "NS" else 0.0)
            nc = int(length / step) + 2
            for c in range(nc):
                u = u0 + off + c * step
                pts = pointed(u, z0 - 0.02, z0 + 0.03, 0.105)
                if wall == "N":
                    poly_prism("", pts, 0.3, None, plane="y", at=D - dk + 0.09, bm=bm)
                elif wall == "S":
                    poly_prism("", pts, 0.3, None, plane="y", at=dk + 0.21, bm=bm)
                elif wall == "E":
                    poly_prism("", pts, 0.3, None, plane="x", at=W / 2 - dk - 0.21, bm=bm)
                else:
                    poly_prism("", pts, 0.3, None, plane="x", at=-W / 2 + dk - 0.09, bm=bm)
            cut(band, finish(f"mq_cut_{wall}{k}", bm, cutter_m()))


def build(font):
    mask = screen_mask_image()
    zimg, zgrout = zellige_image()
    wall_m = plaster("plaster", PLASTER)
    ceil_m = plaster("ceil", "#EFE4CC", noise=0.03)
    mq_m = plaster("muqarnas", "#F1E6CF", rough=0.9, noise=0.02)
    zel = zellige_mat(zimg, zgrout)
    blue_tile = flat("blue_tile", COBALT, rough=0.2, coat=0.4)
    turq_tile = flat("turq_tile", TURQ, rough=0.2, coat=0.4)

    # floor: honed limestone flags with a thin turquoise / white border inlay
    fm, fnt, fb = cc.principled("floor")
    tc = fnt.nodes.new("ShaderNodeTexCoord")
    br = fnt.nodes.new("ShaderNodeTexBrick")
    br.inputs["Scale"].default_value = 1.0
    br.inputs["Brick Width"].default_value = 0.8
    br.inputs["Row Height"].default_value = 0.8
    br.inputs["Mortar Size"].default_value = 0.005
    br.offset = 0.0
    br.inputs["Color1"].default_value = hexc("#E2D1B0")
    br.inputs["Color2"].default_value = hexc("#DCC9A6")
    br.inputs["Mortar"].default_value = hexc("#B9A47F")
    fnt.links.new(tc.outputs["Object"], br.inputs["Vector"])
    fnt.links.new(br.outputs["Color"], fb.inputs["Base Color"])
    fb.inputs["Roughness"].default_value = 0.4
    box("floor", (0, D / 2, -T / 2), (W + 2 * T, D + 2 * T, T), fm)
    for nm, c, s in (("bord_N", (0, D - 0.35, 0.001), (W - 0.6, 0.08, 0.002)), ("bord_S", (0, 0.35, 0.001), (W - 0.6, 0.08, 0.002)),
                     ("bord_E", (W / 2 - 0.35, D / 2, 0.001), (0.08, D - 0.6, 0.002)), ("bord_W", (-W / 2 + 0.35, D / 2, 0.001), (0.08, D - 0.6, 0.002))):
        box(nm, c, s, turq_tile)

    # ceiling with two lantern openings (mashrabiya screens) and a plain round oculus for the puzzle shaft
    d = sun_dir()
    tt = H / -d.z
    ocx, ocy = SENSOR[0] - d.x * tt, SENSOR[1] - d.y * tt
    ceiling = box("ceiling", (0, D / 2, H + T / 2), (W + 2 * T, D + 2 * T, T), ceil_m)
    cut(ceiling, cyl("oc_cut", (ocx, ocy, H + T / 2), 0.36, 1.0, cutter_m(), verts=96))
    lan_m = screen_mat("lantern_screen", mask, cell=0.33, color="#EEE2C8", plane="xy")
    for i, (lx, ly, ls) in enumerate(LANTERNS):
        cut(ceiling, box(f"lan_cut{i}", (lx, ly, H + T / 2), (ls, ls, 1.0), cutter_m()))
        box(f"lan_screen{i}", (lx, ly, H + 0.03), (ls, ls, 0.02), lan_m)
        # blue tile frame around each lantern
        for s in (-1, 1):
            box(f"lan_fx{i}{s}", (lx + s * (ls / 2 + 0.06), ly, H - 0.01), (0.12, ls + 0.24, 0.02), blue_tile)
            box(f"lan_fy{i}{s}", (lx, ly + s * (ls / 2 + 0.06), H - 0.01), (ls + 0.24, 0.12, 0.02), blue_tile)
    oring = cyl("oc_ring", (ocx, ocy, H - 0.01), 0.5, 0.02, turq_tile, verts=96)
    cut(oring, cyl("oc_ring_cut", (ocx, ocy, H), 0.36, 0.2, cutter_m(), verts=96))
    # short light well above the oculus (smooth white plaster, keeps the shaft round and clean)
    well = cyl("well", (ocx, ocy, H + 0.6), 0.5, 1.0, wall_m, verts=96)
    cut(well, cyl("well_cut", (ocx, ocy, H + 0.6), 0.36, 1.4, cutter_m(), verts=96))

    # walls
    north = box("wall_N", (0, D + T / 2, H / 2), (W + 2 * T, T, H), wall_m)
    box("wall_S", (0, -T / 2, H / 2), (W + 2 * T, T, H), wall_m)
    west = box("wall_W", (-W / 2 - T / 2, D / 2, H / 2), (T, D, H), wall_m)
    east = box("wall_E", (W / 2 + T / 2, D / 2, H / 2), (T, D, H), wall_m)
    for x in (-2.2, 2.2):
        cut(north, box(f"door_cut{x}", (x, D + T / 2, OPEN / 2), (OPEN, T * 3, OPEN), cutter_m()))
    # pierced screens in East / West walls: pointed-arch windows (sill 1.3, top 3.05), screen plane flush in the wall
    scr_e = screen_mat("screen_E", mask, cell=0.3, color="#E8DAB8", plane="yz")
    for wx, wall in ((W / 2, east), (-W / 2, west)):
        for j, y in enumerate((2.3, 5.0, 7.7)):
            outline = pointed(y, 1.3, 2.35, 0.6)
            at = wx - 0.2 if wx > 0 else wx - T - 0.2
            c = poly_prism(f"win_cut_{wx}_{j}", outline, T + 0.4, cutter_m(), plane="x", at=at)
            c.hide_render = c.hide_viewport = True
            cut(wall, c)
            poly_prism(f"win_screen_{wx}_{j}", outline, 0.03, scr_e, plane="x", at=wx + (T / 2 if wx > 0 else -T / 2) - 0.015)
            # glazed tile outline (flush, 1 cm)
            fr = poly_prism(f"win_frame_{wx}_{j}", pointed(y, 1.22, 2.35, 0.68), 0.01, blue_tile, plane="x",
                            at=wx - 0.01 if wx > 0 else wx)
            cc_ = poly_prism(f"win_frame_cut_{wx}_{j}", outline, 0.2, cutter_m(), plane="x", at=wx - 0.1)
            cut(fr, cc_)

    # zellige dado (0 - 1.15 m, flush 5 mm) + cobalt border band, on all walls (gaps at the doors)
    dz = 1.15
    for nm, c, s in (("dado_E", (W / 2 - 0.0025, D / 2, dz / 2), (0.005, D, dz)), ("dado_W", (-W / 2 + 0.0025, D / 2, dz / 2), (0.005, D, dz)),
                     ("dado_S", (0, 0.0025, dz / 2), (W, 0.005, dz))):
        box(nm, c, s, zel)
        bc = list(c)
        bc[2] = dz + 0.04
        bs = list(s)
        bs[2] = 0.08
        bs = [v + 0.004 if v < 0.01 else v for v in bs]
        box(nm + "_band", tuple(bc), tuple(bs), blue_tile)
    for x0, x1 in ((-W / 2, -3.3 - 0.2), (-1.1 + 0.2, 1.1 - 0.2), (3.3 + 0.2, W / 2)):
        box(f"dado_N{x0}", ((x0 + x1) / 2, D - 0.0025, dz / 2), (x1 - x0, 0.005, dz), zel)
        box(f"dado_Nb{x0}", ((x0 + x1) / 2, D - 0.004, dz + 0.04), (x1 - x0, 0.008, 0.08), blue_tile)
    # carved stucco (yeseria) frieze 2.7 - 3.05 m: a lattice relief band (bump only, flush)
    frz, fnt2, fb2 = cc.principled("frieze")
    uv, _ = wall_uv(fnt2, 0.3)
    t2 = fnt2.nodes.new("ShaderNodeTexImage")
    t2.image = mask
    nt_uv = uv
    fnt2.links.new(nt_uv, t2.inputs["Vector"])
    bump = fnt2.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.9
    bump.inputs["Distance"].default_value = 0.01
    fnt2.links.new(t2.outputs["Color"], bump.inputs["Height"])
    fnt2.links.new(bump.outputs["Normal"], fb2.inputs["Normal"])
    fb2.inputs["Base Color"].default_value = hexc("#EFE3C9")
    fb2.inputs["Roughness"].default_value = 0.85
    for nm, c, s in (("frz_E", (W / 2 - 0.01, D / 2, 3.08), (0.02, D, 0.3)), ("frz_W", (-W / 2 + 0.01, D / 2, 3.08), (0.02, D, 0.3)),
                     ("frz_S", (0, 0.01, 3.08), (W, 0.02, 0.3)), ("frz_N", (0, D - 0.01, 3.08), (W, 0.02, 0.3))):
        box(nm, c, s, frz)
    muqarnas(mq_m)

    # ---------------------------------------------------------------- doors
    red_tile = flat("red_tile", RED, rough=0.15, coat=0.6, emit=RED, strength=0.5)
    ivory_tile = flat("ivory_tile", "#F6F0E2", rough=0.2, coat=0.4)
    letters = flat("letters", COBALT, rough=0.3)
    for x, name, sealed in ((-2.2, "H-1", True), (2.2, "H-2", False)):
        fw = 0.16
        frame = red_tile if sealed else ivory_tile
        for s in (-1, 1):
            box(f"jamb_{name}{s}", (x + s * (OPEN / 2 + fw / 2), D - 0.01, (OPEN + fw) / 2), (fw, 0.02, OPEN + fw), frame)
            box(f"jl_{name}{s}", (x + s * (OPEN / 2 + fw + 0.02), D - 0.008, (OPEN + fw + 0.04) / 2), (0.04, 0.016, OPEN + fw + 0.04), blue_tile)
        box(f"head_{name}", (x, D - 0.01, OPEN + fw / 2), (OPEN + 2 * fw, 0.02, fw), frame)
        box(f"hl_{name}", (x, D - 0.008, OPEN + fw + 0.02), (OPEN + 2 * fw + 0.08, 0.016, 0.04), blue_tile)
        # tympanum above the door: flush pointed arch of zellige in a blue line (2.4 - 3.0 m)
        ty = poly_prism(f"tymp_{name}", [(x - 1.0, OPEN + 0.24), (x + 1.0, OPEN + 0.24), (x + 1.0, 2.65), (x - 1.0, 2.65)], 0.006, zel, plane="y", at=D)
        if sealed:
            # sealed leaf: cedar panel carved with the same star lattice (closed, darker)
            box(f"leaf_{name}", (x, D + 0.06, OPEN / 2), (OPEN, 0.1, OPEN), flat("leaf", "#5E3A22", rough=0.6))
            box(f"leaf_scr_{name}", (x, D - 0.002, OPEN / 2), (OPEN - 0.1, 0.02, OPEN - 0.1), screen_mat("leaf_scr", mask, cell=0.22, color="#8A5A34"))
        else:
            box(f"membrane_{name}", (x, D + 0.03, OPEN / 2), (OPEN, 0.01, OPEN), emissive("membrane", "#FFF6E2", 4.0))
            al = bpy.data.lights.new("mem_glow", "AREA")
            al.energy, al.shape, al.size, al.size_y = 40, "RECTANGLE", OPEN, OPEN
            al.color = hexc("#FFF0D6")[:3]
            ob = cc.link(bpy.data.objects.new("mem_glow", al))
            ob.location = (x, D - 0.03, OPEN / 2)
            ob.rotation_euler = (-math.pi / 2, 0, 0)
        pz = OPEN + 0.45
        box(f"plate_{name}", (x, D - 0.014, pz), (0.9, 0.02, 0.36), ivory_tile, bevel=0.004)
        box(f"plate_b_{name}", (x, D - 0.008, pz), (0.98, 0.012, 0.44), red_tile if sealed else blue_tile)
        text(f"plate_t_{name}", name, (x, D - 0.026, pz - 0.01), 0.25, letters, rot=(math.pi / 2, 0, 0), font=font, extrude=0.003)
    # between the doors: a tall blind arch of zellige with a carved star screen glowing from behind (flush)
    poly_prism("mid_arch_band", pointed(0.0, 0.0, 1.9, 0.66), 0.006, blue_tile, plane="y", at=D)
    poly_prism("mid_arch", pointed(0.0, 0.0, 1.9, 0.58), 0.008, zel, plane="y", at=D)

    # ---------------------------------------------------------------- EXIT: turquoise 8-point star floor inlay + tile sign on the East wall
    ex = (2.5, 8.6)
    star_pts = []
    for i in range(16):
        r = 0.75 if i % 2 == 0 else 0.5
        a = i * math.pi / 8
        star_pts.append((ex[0] + r * math.cos(a), ex[1] + r * math.sin(a)))
    poly_prism("exit_star", star_pts, 0.004, turq_tile, plane="z", at=0.0)
    poly_prism("exit_star_in", [(ex[0] + 0.86 * (p[0] - ex[0]), ex[1] + 0.86 * (p[1] - ex[1])) for p in star_pts], 0.002,
               emissive("exit_in", "#E9FFF8", 0.8), plane="z", at=0.004)
    text("exit_t", "EXIT", (ex[0], ex[1] + 0.07, 0.007), 0.28, letters, rot=(0, 0, 0), font=font, extrude=0.001)
    text("exit_t2", "出口", (ex[0], ex[1] - 0.2, 0.007), 0.18, letters, rot=(0, 0, 0), font=font, extrude=0.001)
    box("exit_sign", (W / 2 - 0.012, 9.35, 1.9), (0.016, 0.8, 0.4), turq_tile)
    box("exit_sign_in", (W / 2 - 0.022, 9.35, 1.9), (0.006, 0.72, 0.32), ivory_tile)
    text("exit_sign_t", "EXIT 出口", (W / 2 - 0.03, 9.35, 1.9), 0.15, letters, rot=(math.pi / 2, 0, -math.pi / 2), font=font, extrude=0.002)

    # ---------------------------------------------------------------- sensor: brass ring + white eye (the only round, unpatterned light)
    brass = flat("brass", "#C49A4A", rough=0.3, metal=1.0)
    cyl("sensor", (SENSOR[0], SENSOR[1], 0.01), 0.32, 0.02, brass, verts=64)
    cyl("sensor_in", (SENSOR[0], SENSOR[1], 0.021), 0.24, 0.003, blue_tile, verts=64)
    cyl("sensor_eye", (SENSOR[0], SENSOR[1], 0.024), 0.12, 0.004, emissive("sensor_eye", "#FFF7E4", 6.0), verts=64)

    # ---------------------------------------------------------------- outside: warm sky; garden wall beyond the screens
    w = bpy.context.scene.world
    w.use_nodes = True
    nt = w.node_tree
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["Generated"], sep.inputs["Vector"])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[0].color = 0.0, hexc("#E9E4DA")
    ramp.color_ramp.elements[1].position, ramp.color_ramp.elements[1].color = 0.45, hexc("#8FB6DA")
    nt.links.new(sep.outputs["Z"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], nt.nodes["Background"].inputs["Color"])
    nt.nodes["Background"].inputs["Strength"].default_value = 1.0
    box("ground", (0, D / 2, -0.4), (80, 80, 0.4), plaster("ground", SAND))

    s = cc.sun(SUN_ELEV, SUN_AZIM, 13.0, "#FFF1DA")
    s.data.angle = math.radians(0.35)
    fill = bpy.data.lights.new("fill", "AREA")
    fill.energy, fill.shape, fill.size, fill.size_y = 4, "RECTANGLE", 7.0, 9.0
    fill.color = hexc("#DCE6F2")[:3]
    fo = cc.link(bpy.data.objects.new("fill", fill))
    fo.location = (0, D / 2, H - 0.25)

    # faint room haze (patterned rays barely visible) + the clean glowing core of the puzzle shaft
    box("haze", (0, D / 2, H / 2), (W - 0.05, D - 0.05, H - 0.05), volume_mat("haze", 0.008))
    mid = Vector((SENSOR[0], SENSOR[1], 0.0)) - d * (tt / 2)
    bo = cyl("shaft_haze", tuple(mid), 0.36, tt - 0.04, volume_mat("shaft", 0.09, "#FFF8EC", "#FFEFD2", 0.55, 0.5), verts=96)
    bo.rotation_euler = d.to_track_quat("Z", "Y").to_euler()


def main():
    sc = cc.reset()
    sc.view_settings.view_transform = "Khronos PBR Neutral"
    sc.view_settings.look = "None"
    sc.view_settings.exposure = -0.35
    sc.cycles.max_bounces = 8
    sc.cycles.volume_bounces = 1
    sc.cycles.transparent_max_bounces = 16
    font = bpy.data.fonts.load(FONT) if os.path.exists(FONT) else None
    build(font)
    if SHOT == 1:
        cc.camera((1.9, 0.6, 1.65), (-0.7, 9.0, 1.9), lens=16)
    else:
        cc.camera((0.0, 5.0, 1.65), (0.0, 10.0, 2.05), lens=17)
    sc.render.filepath = OUT
    bpy.ops.render.render(write_still=True)


main()
