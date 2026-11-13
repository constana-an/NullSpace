"""Chapter 3 art direction CONCEPT, round 4 — I: STAINED-GLASS CHAPEL OF LIGHT (Gothic / Sainte-Chapelle mixed with
modern abstract glass in the spirit of Chagall / Soulages windows). Concept render only (Cycles), not the Unity pipeline.

Picture language: a dark charcoal-violet ashlar room, a deep-blue vault with gold stars and pointed ribs above 3 m,
tall lancet windows of abstract leaded glass (cobalt-dominant, ruby / amber / emerald accents) in the East and West
walls and a rose window between the doors. A low sun behind the East lancets throws long coloured pools across the
polished dark floor; the air is slightly hazy so the coloured rays are visible. The PUZZLE light is different on
purpose: one pure warm-white shaft from a clear oculus (a short light well, so only steep light gets in) onto the
floor sensor, brighter than every coloured pool. H-1 = sealed, glowing Signal Red frame (outlined in gold so it never
drowns among the ruby glass light); H-2 = connected, pale gold-white membrane.

Game rules respected: 8 x 10 x 4 m interior, flat floor, North doors 2.2 m square at x = -2.2 / +2.2, plates, EXIT,
sensor; relief below 3 m <= 2 cm (wall shafts are 2 cm strips, glass is flush), ribs only above 3.3 m.

Headless:  Blender -b --factory-startup -P Tools/Blender/c3_style_I_stainedglass.py -- <shot 1|2> <out.png> [--preview]
"""
import math
import os
import sys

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

STONE = "#4A4354"
STONE_LIGHT = "#544C5E"
VAULT = "#18204A"
GOLD = "#C9A04A"
RED = "#C8322B"
GLASS = ["#1D3FC4", "#2448D8", "#2A57E0", "#14289A", "#1D3FC4", "#3366F0", "#C0142C", "#F0A020", "#14A050", "#1D3FC4", "#F4E6B8", "#2448D8"]

SENSOR = (-1.3, 5.3)
SUN_ELEV, SUN_AZIM = 30.0, 75.0          # low sun behind the East lancets, travelling west and a little north
LANCETS_Y = (1.0, 3.0, 5.0, 7.0, 9.0)
L_SILL, L_SPRING, L_HALF = 1.25, 3.2, 0.36


# ------------------------------------------------------------------------------------------------ helpers

def poly_prism(name, pts, depth, material, plane="y", at=0.0):
    bm = bmesh.new()
    vs = []
    for u, v in pts:
        vs.append(bm.verts.new((u, at, v) if plane == "y" else (at, u, v) if plane == "x" else (u, v, at)))
    f = bm.faces.new(vs)
    vec = {"y": (0, -depth, 0), "x": (depth, 0, 0), "z": (0, 0, depth)}[plane]
    ext = bmesh.ops.extrude_face_region(bm, geom=[f])
    bmesh.ops.translate(bm, vec=vec, verts=[e for e in ext["geom"] if isinstance(e, bmesh.types.BMVert)])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = cc.link(bpy.data.objects.new(name, me))
    ob.data.materials.append(material)
    return ob


def arc(cx, cy, r, a0, a1, n=32):
    return [(cx + r * math.cos(a0 + (a1 - a0) * i / n), cy + r * math.sin(a0 + (a1 - a0) * i / n)) for i in range(n + 1)]


def lancet(u, sill, spring, h):
    """Equilateral pointed arch outline (u along the wall, v up)."""
    right = arc(u - h, spring, 2 * h, 0, math.pi / 3, 24)
    left = arc(u + h, spring, 2 * h, 2 * math.pi / 3, math.pi, 24)
    return [(u - h, sill), (u + h, sill)] + right[:-1] + [(u, spring + math.sqrt(3) * h)] + left[1:]


def cut(target, cutter):
    cutter.hide_render = cutter.hide_viewport = True
    mod = target.modifiers.new("cut", "BOOLEAN")
    mod.operation = "DIFFERENCE"
    mod.solver = "EXACT"
    mod.object = cutter


CUT_M = None


def cutter_m():
    global CUT_M
    CUT_M = CUT_M or flat("cutter", "#000000")
    return CUT_M


def sun_dir():
    e, a = math.radians(SUN_ELEV), math.radians(SUN_AZIM)
    return Vector((-math.sin(a) * math.cos(e), math.cos(a) * math.cos(e), -math.sin(e)))


def mixrgb(nt, blend="MIX"):
    m = nt.nodes.new("ShaderNodeMix")
    m.data_type = "RGBA"
    m.blend_type = blend
    a = [i for i in m.inputs if i.name == "A" and i.type == "RGBA"][0]
    b = [i for i in m.inputs if i.name == "B" and i.type == "RGBA"][0]
    o = [o for o in m.outputs if o.name == "Result" and o.type == "RGBA"][0]
    return m, a, b, o


# ------------------------------------------------------------------------------------------------ materials

def ashlar(name, base, mortar, scale_u=0.9, rough=0.55):
    """Dark ashlar: brick texture (big blocks) with faint per-block tone and a soft bump on the joints."""
    m, nt, b = cc.principled(name)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping")
    # walls are vertical: map (horizontal, z) -> brick (x, y). Use x+y as the horizontal so both wall planes work.
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["Object"], sep.inputs["Vector"])
    addm = nt.nodes.new("ShaderNodeMath")
    addm.operation = "ADD"
    nt.links.new(sep.outputs["X"], addm.inputs[0])
    nt.links.new(sep.outputs["Y"], addm.inputs[1])
    comb = nt.nodes.new("ShaderNodeCombineXYZ")
    nt.links.new(addm.outputs[0], comb.inputs["X"])
    nt.links.new(sep.outputs["Z"], comb.inputs["Y"])
    nt.links.new(comb.outputs[0], mp.inputs["Vector"])
    br = nt.nodes.new("ShaderNodeTexBrick")
    br.inputs["Scale"].default_value = 1.0
    br.inputs["Brick Width"].default_value = scale_u
    br.inputs["Row Height"].default_value = 0.45
    br.inputs["Mortar Size"].default_value = 0.008
    br.inputs["Color1"].default_value = hexc(base)
    br.inputs["Color2"].default_value = hexc(STONE_LIGHT)
    br.inputs["Mortar"].default_value = hexc(mortar)
    br.inputs["Bias"].default_value = -0.4
    nt.links.new(mp.outputs[0], br.inputs["Vector"])
    nt.links.new(br.outputs["Color"], b.inputs["Base Color"])
    bump = nt.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.25
    bump.inputs["Distance"].default_value = 0.004
    nt.links.new(br.outputs["Fac"], bump.inputs["Height"])
    nt.links.new(bump.outputs["Normal"], b.inputs["Normal"])
    b.inputs["Roughness"].default_value = rough
    return m


def floor_mat():
    """Polished dark slate flags (0.9 m), a little glossy so the coloured pools also mirror faintly."""
    m, nt, b = cc.principled("floor")
    tc = nt.nodes.new("ShaderNodeTexCoord")
    br = nt.nodes.new("ShaderNodeTexBrick")
    br.inputs["Scale"].default_value = 1.0
    br.inputs["Brick Width"].default_value = 0.9
    br.inputs["Row Height"].default_value = 0.9
    br.inputs["Mortar Size"].default_value = 0.006
    br.offset = 0.0
    br.inputs["Color1"].default_value = hexc("#625C6A")
    br.inputs["Color2"].default_value = hexc("#6C6574")
    br.inputs["Mortar"].default_value = hexc("#121016")
    nt.links.new(tc.outputs["Object"], br.inputs["Vector"])
    nt.links.new(br.outputs["Color"], b.inputs["Base Color"])
    nz = nt.nodes.new("ShaderNodeTexNoise")
    nz.inputs["Scale"].default_value = 3.0
    nt.links.new(tc.outputs["Object"], nz.inputs["Vector"])
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs["To Min"].default_value = 0.16
    mr.inputs["To Max"].default_value = 0.36
    nt.links.new(nz.outputs["Fac"], mr.inputs["Value"])
    nt.links.new(mr.outputs[0], b.inputs["Roughness"])
    return m


def vault_mat():
    """Sainte-Chapelle vault: deep blue with small gold stars."""
    m, nt, b = cc.principled("vault")
    tc = nt.nodes.new("ShaderNodeTexCoord")
    vo = nt.nodes.new("ShaderNodeTexVoronoi")
    vo.inputs["Scale"].default_value = 3.2
    nt.links.new(tc.outputs["Object"], vo.inputs["Vector"])
    lt = nt.nodes.new("ShaderNodeMath")
    lt.operation = "LESS_THAN"
    lt.inputs[1].default_value = 0.09
    nt.links.new(vo.outputs["Distance"], lt.inputs[0])
    mx, a, bb, o = mixrgb(nt)
    a.default_value = hexc(VAULT)
    bb.default_value = hexc(GOLD)
    nt.links.new(lt.outputs[0], mx.inputs["Factor"])
    nt.links.new(o, b.inputs["Base Color"])
    nt.links.new(lt.outputs[0], b.inputs["Metallic"])
    b.inputs["Roughness"].default_value = 0.45
    b.inputs["Emission Color"].default_value = hexc("#FFD27A")
    nt.links.new(lt.outputs[0], b.inputs["Emission Strength"])
    return m


def stained_glass(name, scale=6.0, glow=2.2, rose=None, seed=0.0):
    """Abstract leaded glass: Voronoi pieces coloured from the palette, black lead along the cell edges.
    Transparent (tinted) so the sun throws coloured pools; plus emission so the window glows from inside."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    tc = nt.nodes.new("ShaderNodeTexCoord")
    vec = tc.outputs["Object"]
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Location"].default_value = (seed, seed * 1.7, 0)
    nt.links.new(vec, mp.inputs["Vector"])
    # gently stretched pieces (taller than wide) read as glass, not as cells
    mp.inputs["Scale"].default_value = (1.0, 1.0, 0.7)
    vo = nt.nodes.new("ShaderNodeTexVoronoi")
    vo.inputs["Scale"].default_value = scale
    nt.links.new(mp.outputs[0], vo.inputs["Vector"])
    ed = nt.nodes.new("ShaderNodeTexVoronoi")
    ed.feature = "DISTANCE_TO_EDGE"
    ed.inputs["Scale"].default_value = scale
    nt.links.new(mp.outputs[0], ed.inputs["Vector"])
    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(vo.outputs["Color"], sep.inputs["Color"])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    cr = ramp.color_ramp
    cr.interpolation = "CONSTANT"
    n = len(GLASS)
    cr.elements[0].position, cr.elements[0].color = 0.0, hexc(GLASS[0])
    cr.elements[1].position, cr.elements[1].color = 1 / n, hexc(GLASS[1])
    for i, c in enumerate(GLASS[2:], start=2):
        cr.elements.new(i / n).color = hexc(c)
    nt.links.new(sep.outputs["Red"], ramp.inputs["Fac"])
    lead = nt.nodes.new("ShaderNodeMath")
    lead.operation = "LESS_THAN"
    lead.inputs[1].default_value = 0.035
    nt.links.new(ed.outputs["Distance"], lead.inputs[0])
    lead_out = lead.outputs[0]
    if rose:  # concentric + radial leads for the rose window
        cx, cz, r = rose
        sepv = nt.nodes.new("ShaderNodeSeparateXYZ")
        nt.links.new(vec, sepv.inputs["Vector"])
        dx = nt.nodes.new("ShaderNodeMath"); dx.operation = "SUBTRACT"; dx.inputs[1].default_value = cx
        dz = nt.nodes.new("ShaderNodeMath"); dz.operation = "SUBTRACT"; dz.inputs[1].default_value = cz
        nt.links.new(sepv.outputs["X"], dx.inputs[0])
        nt.links.new(sepv.outputs["Z"], dz.inputs[0])
        comb = nt.nodes.new("ShaderNodeCombineXYZ")
        nt.links.new(dx.outputs[0], comb.inputs["X"])
        nt.links.new(dz.outputs[0], comb.inputs["Y"])
        ln = nt.nodes.new("ShaderNodeVectorMath"); ln.operation = "LENGTH"
        nt.links.new(comb.outputs[0], ln.inputs[0])
        ring = nt.nodes.new("ShaderNodeMath"); ring.operation = "PINGPONG"; ring.inputs[1].default_value = r / 6
        nt.links.new(ln.outputs["Value"], ring.inputs[0])
        rl = nt.nodes.new("ShaderNodeMath"); rl.operation = "LESS_THAN"; rl.inputs[1].default_value = 0.012
        nt.links.new(ring.outputs[0], rl.inputs[0])
        at = nt.nodes.new("ShaderNodeMath"); at.operation = "ARCTAN2"
        nt.links.new(dz.outputs[0], at.inputs[0])
        nt.links.new(dx.outputs[0], at.inputs[1])
        sc = nt.nodes.new("ShaderNodeMath"); sc.operation = "MULTIPLY"; sc.inputs[1].default_value = 12 / math.pi
        nt.links.new(at.outputs[0], sc.inputs[0])
        fr = nt.nodes.new("ShaderNodeMath"); fr.operation = "PINGPONG"; fr.inputs[1].default_value = 0.5
        nt.links.new(sc.outputs[0], fr.inputs[0])
        spoke = nt.nodes.new("ShaderNodeMath"); spoke.operation = "LESS_THAN"; spoke.inputs[1].default_value = 0.05
        nt.links.new(fr.outputs[0], spoke.inputs[0])
        mx = nt.nodes.new("ShaderNodeMath"); mx.operation = "MAXIMUM"
        nt.links.new(rl.outputs[0], mx.inputs[0])
        nt.links.new(spoke.outputs[0], mx.inputs[1])
        mx2 = nt.nodes.new("ShaderNodeMath"); mx2.operation = "MAXIMUM"
        nt.links.new(mx.outputs[0], mx2.inputs[0])
        nt.links.new(lead_out, mx2.inputs[1])
        lead_out = mx2.outputs[0]
    # slight streaky density inside each piece (hand-made glass)
    nz = nt.nodes.new("ShaderNodeTexNoise")
    nz.inputs["Scale"].default_value = 9.0
    nt.links.new(mp.outputs[0], nz.inputs["Vector"])
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs["To Min"].default_value = 0.65
    mr.inputs["To Max"].default_value = 1.25
    nt.links.new(nz.outputs["Fac"], mr.inputs["Value"])
    em_s = nt.nodes.new("ShaderNodeMath"); em_s.operation = "MULTIPLY"; em_s.inputs[1].default_value = glow
    nt.links.new(mr.outputs[0], em_s.inputs[0])
    tr = nt.nodes.new("ShaderNodeBsdfTransparent")
    nt.links.new(ramp.outputs["Color"], tr.inputs["Color"])
    em = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(ramp.outputs["Color"], em.inputs["Color"])
    nt.links.new(em_s.outputs[0], em.inputs["Strength"])
    add = nt.nodes.new("ShaderNodeAddShader")
    nt.links.new(tr.outputs[0], add.inputs[0])
    nt.links.new(em.outputs[0], add.inputs[1])
    dark = nt.nodes.new("ShaderNodeBsdfDiffuse")
    dark.inputs["Color"].default_value = hexc("#08070A")
    mix = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(lead_out, mix.inputs["Fac"])
    nt.links.new(add.outputs[0], mix.inputs[1])
    nt.links.new(dark.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], nt.nodes["Material Output"].inputs["Surface"])
    return m


def emissive(name, color, strength):
    return flat(name, color, rough=0.5, emit=color, strength=strength)


def volume_mat(name, density, color="#E9E2F2", emit=None, emit_s=0.0, aniso=0.35):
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

def build(font):
    stone = ashlar("stone", STONE, "#17141B")
    gold = flat("gold", GOLD, rough=0.3, metal=1.0)
    rib_m = ashlar("rib", "#3B3546", "#1D1A22", scale_u=0.6, rough=0.6)

    # floor / ceiling
    box("floor", (0, D / 2, -T / 2), (W + 2 * T, D + 2 * T, T), floor_mat())
    ceiling = box("ceiling", (0, D / 2, H + T / 2), (W + 2 * T, D + 2 * T, T), vault_mat())
    ocx, ocy = SENSOR
    cut(ceiling, cyl("oc_cut", (ocx, ocy, H + T / 2), 0.36, 1.0, cutter_m(), verts=96))
    # light well above the oculus (keeps the low sun out: only the steep 'puzzle' light reaches the sensor)
    well = cyl("well", (ocx, ocy, H + 0.9), 0.52, 1.6, stone, verts=96)
    cut(well, cyl("well_cut", (ocx, ocy, H + 0.9), 0.36, 2.0, cutter_m(), verts=96))
    cyl("well_cap", (ocx, ocy, H + 1.72), 0.6, 0.04, stone, verts=64)
    ring = cyl("oc_ring", (ocx, ocy, H - 0.02), 0.56, 0.04, gold, verts=96)
    cut(ring, cyl("oc_ring_cut", (ocx, ocy, H), 0.36, 0.2, cutter_m(), verts=96))

    # walls with lancets / doors / rose
    north = box("wall_N", (0, D + T / 2, H / 2), (W + 2 * T, T, H), stone)
    south = box("wall_S", (0, -T / 2, H / 2), (W + 2 * T, T, H), stone)
    west = box("wall_W", (-W / 2 - T / 2, D / 2, H / 2), (T, D, H), stone)
    east = box("wall_E", (W / 2 + T / 2, D / 2, H / 2), (T, D, H), stone)
    for x in (-2.2, 2.2):
        cut(north, box(f"door_cut{x}", (x, D + T / 2, OPEN / 2), (OPEN, T * 3, OPEN), cutter_m()))
    rose = (0.0, 3.15, 0.74)
    cut(north, cyl("rose_cut", (rose[0], D + T / 2, rose[1]), rose[2], 1.0, cutter_m(), rot=(math.pi / 2, 0, 0), verts=96))
    for i, wx in enumerate((W / 2, -W / 2)):
        for j, y in enumerate(LANCETS_Y):
            c = poly_prism(f"lc_{i}_{j}", lancet(y, L_SILL, L_SPRING, L_HALF), T + 0.3, cutter_m(), plane="x",
                           at=wx - 0.15 if wx > 0 else wx - T - 0.15)
            c.hide_render = c.hide_viewport = True
            cut(east if wx > 0 else west, c)
            g = poly_prism(f"glass_{i}_{j}", lancet(y, L_SILL, L_SPRING, L_HALF), 0.01,
                           stained_glass(f"sg_{i}_{j}", seed=i * 3.1 + j * 1.37, glow=1.6 if wx > 0 else 2.6),
                           plane="x", at=wx + (T / 2 if wx > 0 else -T / 2))
            # gold hairline frame around each lancet (flush strip 1 cm proud)
            fr = poly_prism(f"lframe_{i}_{j}", lancet(y, L_SILL - 0.06, L_SPRING, L_HALF + 0.06), 0.012, gold, plane="x",
                            at=wx - 0.012 if wx > 0 else wx)
            cut(fr, poly_prism(f"lframe_cut_{i}_{j}", lancet(y, L_SILL - 0.01, L_SPRING, L_HALF + 0.005), 0.2, cutter_m(),
                               plane="x", at=wx - 0.1))
    poly_prism("rose_glass", arc(rose[0], rose[1], rose[2], 0, 2 * math.pi, 96)[:-1], 0.01,
               stained_glass("sg_rose", scale=6.0, glow=2.8, rose=rose, seed=5.0), plane="y", at=D + T / 2)
    rr = cyl("rose_ring", (rose[0], D - 0.006, rose[1]), rose[2] + 0.07, 0.012, gold, rot=(math.pi / 2, 0, 0), verts=96)
    cut(rr, cyl("rose_ring_cut", (rose[0], D, rose[1]), rose[2], 0.2, cutter_m(), rot=(math.pi / 2, 0, 0), verts=96))

    # wall shafts: 2 cm proud lighter-stone strips with a gold capital line at 3.3 m (ribs spring from there)
    shaft = ashlar("shaft", "#3D3748", "#1D1A22", scale_u=0.3)
    for y in (2.0, 4.0, 6.0, 8.0):
        for wx, s in ((W / 2, -1), (-W / 2, 1)):
            box(f"shaft_{wx}_{y}", (wx + s * 0.01, y, 1.65), (0.02, 0.16, 3.3), shaft)
            box(f"cap_{wx}_{y}", (wx + s * 0.06, y, 3.33), (0.12, 0.26, 0.06), gold)
    # transverse pointed ribs (3.3 m -> 4.0 m), above 3 m so they may be deep
    for y in (2.0, 4.0, 6.0, 8.0):
        xs = [-W / 2 + W / 2 * i / 40 for i in range(41)]
        pts_r = [(x, 3.3 + 0.7 * (1 - abs(x) / (W / 2)) ** 0.6) for x in xs][:-1]
        pts_r.append((0.0, 4.0))
        pts_r = [p for p in pts_r if p[0] < 0] + [(0.0, 4.0)]
        outer = pts_r + [(-p[0], p[1]) for p in reversed(pts_r[:-1])]
        inner = [(x * 0.985, z - 0.22) for x, z in outer]
        rib = outer + list(reversed(inner))
        poly_prism(f"rib_{y}", rib, 0.18, rib_m, plane="y", at=y + 0.09)
        gl = [(x, z - 0.2) for x, z in outer]
        gl_in = [(x * 0.985, z - 0.235) for x, z in outer]
        poly_prism(f"rib_gold_{y}", gl + list(reversed(gl_in)), 0.2, gold, plane="y", at=y + 0.1)
    # stone cornice / string course at 3.3 m (deep only above 3 m)
    for nm, c, s in (("cor_E", (W / 2 - 0.06, D / 2, 3.38), (0.12, D, 0.1)), ("cor_W", (-W / 2 + 0.06, D / 2, 3.38), (0.12, D, 0.1)),
                     ("cor_S", (0, 0.06, 3.38), (W, 0.12, 0.1))):
        box(nm, c, s, rib_m)

    # ---------------------------------------------------------------- doors
    red = emissive("red", RED, 3.2)
    plate_m = flat("plate", "#141833", rough=0.4)
    letters = emissive("letters", "#FFE0A0", 4.0)
    for x, name, sealed in ((-2.2, "H-1", True), (2.2, "H-2", False)):
        fw = 0.14
        if sealed:
            # gold outline -> red glowing frame -> gold inner line: a 'signal' frame that cannot drown in ruby light
            for s in (-1, 1):
                box(f"gl_o_{name}{s}", (x + s * (OPEN / 2 + fw + 0.02), D - 0.01, (OPEN + fw + 0.04) / 2), (0.04, 0.02, OPEN + fw + 0.04), gold)
                box(f"jamb_{name}{s}", (x + s * (OPEN / 2 + fw / 2), D - 0.01, (OPEN + fw) / 2), (fw, 0.02, OPEN + fw), red)
            box(f"gl_oh_{name}", (x, D - 0.01, OPEN + fw + 0.02), (OPEN + 2 * fw + 0.08, 0.02, 0.04), gold)
            box(f"head_{name}", (x, D - 0.01, OPEN + fw / 2), (OPEN + 2 * fw, 0.02, fw), red)
            # sealed leaf: dark stone with a lead-lined, unlit glass lancet motif (closed, cold)
            box(f"leaf_{name}", (x, D + 0.05, OPEN / 2), (OPEN, 0.1, OPEN), ashlar("leaf", "#24202B", "#111014", scale_u=0.55))
            lf = poly_prism(f"leaf_arch_{name}", lancet(x, 0.25, 1.2, 0.42), 0.012, flat("leaf_inlay", "#3B2230", rough=0.4), plane="y", at=D + 0.0)
        else:
            for s in (-1, 1):
                box(f"jamb_{name}{s}", (x + s * (OPEN / 2 + fw / 2), D - 0.01, (OPEN + fw) / 2), (fw, 0.02, OPEN + fw), gold)
            box(f"head_{name}", (x, D - 0.01, OPEN + fw / 2), (OPEN + 2 * fw, 0.02, fw), gold)
            box(f"membrane_{name}", (x, D + 0.03, OPEN / 2), (OPEN, 0.01, OPEN), emissive("membrane", "#FFF1CF", 3.5))
            # a soft glow spilling into the room from the membrane
            al = bpy.data.lights.new("mem_glow", "AREA")
            al.energy, al.shape, al.size, al.size_y = 90, "RECTANGLE", OPEN, OPEN
            al.color = hexc("#FFEFD0")[:3]
            ob = cc.link(bpy.data.objects.new("mem_glow", al))
            ob.location = (x, D - 0.03, OPEN / 2)
            ob.rotation_euler = (-math.pi / 2, 0, 0)
        pz = OPEN + fw + 0.36
        box(f"plate_{name}", (x, D - 0.012, pz), (0.95, 0.024, 0.4), plate_m, bevel=0.005)
        for s in (-1, 1):
            box(f"plate_g{name}{s}", (x, D - 0.026, pz + s * 0.17), (0.9, 0.006, 0.014), gold)
        text(f"plate_t_{name}", name, (x, D - 0.03, pz - 0.01), 0.27, letters, rot=(math.pi / 2, 0, 0), font=font, extrude=0.003)

    # ---------------------------------------------------------------- EXIT: gilded floor inlay + small lit tablet on the West wall
    ex = (-2.6, 8.3)
    ring_ex = cyl("exit_ring", (ex[0], ex[1], 0.002), 0.62, 0.004, gold, verts=96)
    cut(ring_ex, cyl("exit_ring_cut", (ex[0], ex[1], 0), 0.56, 0.1, cutter_m(), verts=96))
    cyl("exit_disc", (ex[0], ex[1], 0.001), 0.56, 0.002, emissive("exit_disc", "#F4E6C0", 0.6), verts=96)
    exit_l = emissive("exit_l", "#3A2A08", 0.0)
    text("exit_t", "EXIT", (ex[0], ex[1] + 0.08, 0.005), 0.3, exit_l, rot=(0, 0, 0), font=font, extrude=0.001)
    text("exit_t2", "出口", (ex[0], ex[1] - 0.2, 0.005), 0.2, exit_l, rot=(0, 0, 0), font=font, extrude=0.001)
    box("exit_tab", (-W / 2 + 0.012, 9.45, 2.0), (0.024, 0.62, 0.42), plate_m)
    text("exit_tab_t", "EXIT 出口", (-W / 2 + 0.03, 9.45, 2.0), 0.13, letters, rot=(math.pi / 2, 0, math.pi / 2), font=font, extrude=0.003)

    # ---------------------------------------------------------------- sensor: gold ring + white crystal eye (lit by the shaft)
    cyl("sensor", (ocx, ocy, 0.01), 0.32, 0.02, gold, verts=64)
    cyl("sensor_in", (ocx, ocy, 0.021), 0.24, 0.003, flat("sensor_in", "#191526", rough=0.3), verts=64)
    cyl("sensor_eye", (ocx, ocy, 0.024), 0.12, 0.004, emissive("sensor_eye", "#FFF6DE", 8.0), verts=64)

    # ---------------------------------------------------------------- outside: dusky violet sky, low sun beyond the East lancets
    w = bpy.context.scene.world
    w.use_nodes = True
    nt = w.node_tree
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["Generated"], sep.inputs["Vector"])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[0].color = 0.0, hexc("#D9A27A")
    ramp.color_ramp.elements[1].position, ramp.color_ramp.elements[1].color = 0.4, hexc("#33305E")
    nt.links.new(sep.outputs["Z"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], nt.nodes["Background"].inputs["Color"])
    nt.nodes["Background"].inputs["Strength"].default_value = 0.6

    s = cc.sun(SUN_ELEV, SUN_AZIM, 55.0, "#FFF0D8")
    s.data.angle = math.radians(0.4)
    # the puzzle light: a steep warm-white beam down the light well (in game: the level's `sun` + a beam mesh)
    sp = bpy.data.lights.new("puzzle_beam", "SPOT")
    sp.energy = 9000
    sp.color = hexc("#FFF4DE")[:3]
    sp.spot_size = math.radians(9)
    sp.spot_blend = 0.05
    sp.shadow_soft_size = 0.04
    spo = cc.link(bpy.data.objects.new("puzzle_beam", sp))
    spo.location = (ocx, ocy, H + 1.65)
    spo.rotation_euler = (0, 0, 0)
    # dim violet fill so the stone isn't black
    fill = bpy.data.lights.new("fill", "AREA")
    fill.energy, fill.shape, fill.size, fill.size_y = 25, "RECTANGLE", 7.0, 9.0
    fill.color = hexc("#B9A8E0")[:3]
    fo = cc.link(bpy.data.objects.new("fill", fill))
    fo.location = (0, D / 2, H - 0.3)

    # haze: room-wide (coloured rays) + a bright warm core in the puzzle shaft
    box("haze", (0, D / 2, H / 2), (W - 0.05, D - 0.05, H - 0.05), volume_mat("haze", 0.085))
    t = H - 0.03
    cyl("shaft_haze", (ocx, ocy, t / 2 + 0.01), 0.37, t, volume_mat("shaft", 0.12, "#FFF6E6", "#FFE9C0", 0.25, 0.5), verts=96)


def main():
    sc = cc.reset()
    sc.view_settings.view_transform = "Khronos PBR Neutral"
    sc.view_settings.look = "None"
    sc.view_settings.exposure = 0.0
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
