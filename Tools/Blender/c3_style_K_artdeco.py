"""Chapter 3 art direction CONCEPT, round 4 — K: ART DECO MACHINE AGE (1920s-30s skyscraper lobbies, ocean-liner
salons). Concept render only (Cycles), not the Unity pipeline.

Picture language: polished black marble and black lacquer walls framed by thin brass inlay lines, ivory fluted
pilasters with stepped gold capitals, stepped ziggurat pediments with gold sunburst fans over the doors, a stepped
coffered ceiling (above 3.5 m) washed by hidden cove lights, a round sunburst skylight with radial brass fins whose
sun shaft lands on a brass-ringed sensor, cream terrazzo floor with a black-marble border, brass strips and a jade
chevron inlay, brass-ringed portholes onto a dusk sea. Symmetrical, glossy. Signal-red lacquer only on the
Reconfigurable door frame (gold is decoration, red is game-critical).

Game rules respected: 8 x 10 x 4 m interior (the coffers rise above it), North wall doors 2.2 m square at x = -2.2
(sealed, red frame) and x = +2.2 (connected, ivory light membrane in a brass frame), plates H-1 / H-2, flat floor
(inlays 2 mm), wall relief <= 2 cm below 3 m, deep forms (capitals, pediment tops, soffits, coffers) above 3 m,
EXIT marker, floor sensor.

Headless:  Blender -b --factory-startup -P Tools/Blender/c3_style_K_artdeco.py -- <shot 1|2> <out.png> [--preview]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import concept_common as cc  # noqa: E402
from concept_common import box, cyl, flat, hexc, text  # noqa: E402
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
SHOT, OUT = int(argv[0]), argv[1]
cc.PREVIEW = "--preview" in argv
W, D, H, OPEN, T = cc.W, cc.D, cc.H, cc.OPEN, cc.T
FONT = "/System/Library/Fonts/Supplemental/Futura.ttc"

GOLD = "#D9AE5B"
BRASS = "#B98A3E"
IVORY = "#EFE4CC"
BLACK = "#0B0B0D"
JADE = "#1F5A4C"
RED = "#C8322B"

SUN_ELEV, SUN_AZIM = 60.0, -90.0          # light travels east (+x), steeply down
SKY_C = (-1.28, 7.33)                        # skylight centre (x, y) in the top coffer
Z_SOFFIT = 3.5                             # perimeter soffit underside
Z_C1 = 4.3                                 # first ceiling tier
Z_C2 = 4.85                                # top coffer with the skylight


def sun_dir():
    e, a = math.radians(SUN_ELEV), math.radians(SUN_AZIM)
    return Vector((-math.sin(a) * math.cos(e), math.cos(a) * math.cos(e), -math.sin(e)))


_d = sun_dir()
SENSOR = (SKY_C[0] + _d.x * Z_C2 / -_d.z, SKY_C[1] + _d.y * Z_C2 / -_d.z)


# ------------------------------------------------------------------------------------------------ materials

def _rgba_io(mix):
    a = [i for i in mix.inputs if i.name == "A" and i.type == "RGBA"][0]
    b = [i for i in mix.inputs if i.name == "B" and i.type == "RGBA"][0]
    o = [o for o in mix.outputs if o.name == "Result" and o.type == "RGBA"][0]
    return a, b, o


def marble(name, base, vein, scale=0.55, rough=0.14, vein_w=0.035, coat=1.0, coat_rough=0.09):
    """Polished marble: distorted wave bands -> thin veins over a near-uniform base, glossy coat."""
    m, nt, b = cc.principled(name)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    wave = nt.nodes.new("ShaderNodeTexWave")
    wave.inputs["Scale"].default_value = scale
    wave.inputs["Distortion"].default_value = 14.0
    wave.inputs["Detail"].default_value = 6.0
    wave.inputs["Detail Roughness"].default_value = 0.6
    nt.links.new(tc.outputs["Object"], wave.inputs["Vector"])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    cr = ramp.color_ramp
    cr.elements[0].position, cr.elements[0].color = 0.0, hexc(base)
    cr.elements[1].position, cr.elements[1].color = 0.5 - vein_w, hexc(base)
    e = cr.elements.new(0.5)
    e.color = hexc(vein)
    e = cr.elements.new(0.5 + vein_w)
    e.color = hexc(base)
    nt.links.new(wave.outputs["Fac"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = rough
    b.inputs["Coat Weight"].default_value = coat
    b.inputs["Coat Roughness"].default_value = coat_rough
    return m


def terrazzo(name, base, chips, scale=70.0):
    m, nt, b = cc.principled(name)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    vor = nt.nodes.new("ShaderNodeTexVoronoi")
    vor.inputs["Scale"].default_value = scale
    nt.links.new(tc.outputs["Object"], vor.inputs["Vector"])
    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(vor.outputs["Color"], sep.inputs["Color"])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    cr = ramp.color_ramp
    cr.interpolation = "CONSTANT"
    cr.elements[0].position, cr.elements[0].color = 0.0, hexc(base)
    cr.elements[1].position, cr.elements[1].color = 0.62, hexc(chips[0])
    for i, c in enumerate(chips[1:]):
        e = cr.elements.new(0.62 + 0.38 * (i + 1) / len(chips))
        e.color = hexc(c)
    nt.links.new(sep.outputs["Red"], ramp.inputs["Fac"])
    lt = nt.nodes.new("ShaderNodeMath")
    lt.operation = "LESS_THAN"
    lt.inputs[1].default_value = 0.33
    nt.links.new(vor.outputs["Distance"], lt.inputs[0])
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    a, bb, o = _rgba_io(mix)
    a.default_value = hexc(base)
    nt.links.new(lt.outputs[0], mix.inputs["Factor"])
    nt.links.new(ramp.outputs["Color"], bb)
    nt.links.new(o, b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.25
    b.inputs["Coat Weight"].default_value = 0.8
    b.inputs["Coat Roughness"].default_value = 0.05
    return m


def metal(name, color, rough=0.2):
    return flat(name, color, rough=rough, metal=1.0)


def lacquer(name, color, rough=0.12, emit=None, strength=0.0):
    m = flat(name, color, rough=rough, coat=1.0, emit=emit, strength=strength)
    m.node_tree.nodes["Principled BSDF"].inputs["Coat Roughness"].default_value = 0.02
    return m


def emissive(name, color, strength):
    return flat(name, color, rough=0.5, emit=color, strength=strength)


def flutes(name, base, groove, period=0.07, axis="X"):
    """Ivory stone with shallow vertical flutes (bump only, 0 mm geometry) and dark groove lines."""
    m, nt, b = cc.principled(name)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["Object"], sep.inputs["Vector"])
    # the pilaster object is rotated so its local X runs across the face
    mul = nt.nodes.new("ShaderNodeMath")
    mul.operation = "MULTIPLY"
    mul.inputs[1].default_value = 1.0 / period
    nt.links.new(sep.outputs[axis], mul.inputs[0])
    fr = nt.nodes.new("ShaderNodeMath")
    fr.operation = "PINGPONG"
    fr.inputs[1].default_value = 0.5
    nt.links.new(mul.outputs[0], fr.inputs[0])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[0].color = 0.0, hexc(groove)
    ramp.color_ramp.elements[1].position, ramp.color_ramp.elements[1].color = 0.18, hexc(base)
    nt.links.new(fr.outputs[0], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], b.inputs["Base Color"])
    bump = nt.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.6
    bump.inputs["Distance"].default_value = 0.01
    nt.links.new(fr.outputs[0], bump.inputs["Height"])
    nt.links.new(bump.outputs["Normal"], b.inputs["Normal"])
    b.inputs["Roughness"].default_value = 0.3
    b.inputs["Coat Weight"].default_value = 0.4
    return m


# ------------------------------------------------------------------------------------------------ geometry

def prism(name, pts, depth, material, plane="y", at=0.0, sign=-1):
    """Extrude a 2D outline. plane 'y': (u, v) -> (x, z) extruded along sign*y from y=at; 'x': (u, v) -> (y, z)
    along sign*x from x=at; 'z': (u, v) -> (x, y) along sign*z from z=at."""
    bm = bmesh.new()
    vs = []
    for u, v in pts:
        vs.append(bm.verts.new({"y": (u, at, v), "x": (at, u, v), "z": (u, v, at)}[plane]))
    f = bm.faces.new(vs)
    vec = {"y": (0, sign * depth, 0), "x": (sign * depth, 0, 0), "z": (0, 0, sign * depth)}[plane]
    ext = bmesh.ops.extrude_face_region(bm, geom=[f])
    bmesh.ops.translate(bm, vec=vec, verts=[e for e in ext["geom"] if isinstance(e, bmesh.types.BMVert)])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = cc.link(bpy.data.objects.new(name, me))
    ob.data.materials.append(material)
    return ob


def cut(target, cutter):
    cutter.hide_render = True
    cutter.hide_viewport = True
    mod = target.modifiers.new("cut", "BOOLEAN")
    mod.operation = "DIFFERENCE"
    mod.solver = "EXACT"
    mod.object = cutter


def ring_z(name, cx, cy, z, r_out, r_in, h, mat, n=96):
    o = cyl(name, (cx, cy, z), r_out, h, mat, verts=n)
    cut(o, cyl(name + "_c", (cx, cy, z), r_in, h * 4, mat, verts=n))
    return o


def ring_y(name, cx, y, cz, r_out, r_in, depth, mat, n=96):
    o = cyl(name, (cx, y, cz), r_out, depth, mat, rot=(math.pi / 2, 0, 0), verts=n)
    cut(o, cyl(name + "_c", (cx, y, cz), r_in, depth * 4, mat, rot=(math.pi / 2, 0, 0), verts=n))
    return o


def frame_y(name, cx, y, cz, w, h, bar, depth, mat):
    """Rectangular frame in a north/south wall plane (outer size w x h)."""
    box(name + "_t", (cx, y, cz + h / 2 - bar / 2), (w, depth, bar), mat)
    box(name + "_b", (cx, y, cz - h / 2 + bar / 2), (w, depth, bar), mat)
    box(name + "_l", (cx - w / 2 + bar / 2, y, cz), (bar, depth, h), mat)
    box(name + "_r", (cx + w / 2 - bar / 2, y, cz), (bar, depth, h), mat)


def frame_x(name, x, cy, cz, w, h, bar, depth, mat):
    box(name + "_t", (x, cy, cz + h / 2 - bar / 2), (depth, w, bar), mat)
    box(name + "_b", (x, cy, cz - h / 2 + bar / 2), (depth, w, bar), mat)
    box(name + "_l", (x, cy - w / 2 + bar / 2, cz), (depth, bar, h), mat)
    box(name + "_r", (x, cy + w / 2 - bar / 2, cz), (depth, bar, h), mat)


def rect_ring_z(name, x0, x1, y0, y1, inset, z, h, mat):
    """Horizontal rectangular ring: outer rect (x0..x1, y0..y1), inner inset; z = centre height."""
    box(name + "_s", ((x0 + x1) / 2, y0 + inset / 2, z), (x1 - x0, inset, h), mat)
    box(name + "_n", ((x0 + x1) / 2, y1 - inset / 2, z), (x1 - x0, inset, h), mat)
    box(name + "_w", (x0 + inset / 2, (y0 + y1) / 2, z), (inset, y1 - y0 - 2 * inset, h), mat)
    box(name + "_e", (x1 - inset / 2, (y0 + y1) / 2, z), (inset, y1 - y0 - 2 * inset, h), mat)


def fan(name, cx, y, base_z, r, n, mat_a, mat_b, depth=0.012, r_in=0.0):
    """Half sunburst fan on a north-facing wall plane: alternating wedges, apex at (cx, base_z)."""
    for i in range(n):
        a0, a1 = math.pi * i / n, math.pi * (i + 1) / n
        pts = [(cx + r_in * math.cos(a0), base_z + r_in * math.sin(a0))] if r_in else [(cx, base_z)]
        pts += [(cx + r * math.cos(a0 + (a1 - a0) * k / 4), base_z + r * math.sin(a0 + (a1 - a0) * k / 4)) for k in range(5)]
        if r_in:
            pts.append((cx + r_in * math.cos(a1), base_z + r_in * math.sin(a1)))
        prism(f"{name}_{i}", pts, depth, mat_a if i % 2 == 0 else mat_b, plane="y", at=y)


# ------------------------------------------------------------------------------------------------ scene

def build(font):
    black_marble = marble("black_marble", "#0A0A0C", "#6E6A66", scale=0.45)
    wall_marble = marble("wall_marble", "#0A0A0C", "#6E6A66", scale=0.45, rough=0.3, coat=0.5, coat_rough=0.2)
    black_lac = lacquer("black_lacquer", BLACK, rough=0.1)
    gold = metal("gold", GOLD, rough=0.18)
    brass = metal("brass", BRASS, rough=0.3)
    ivory_flute = flutes("ivory_flute", IVORY, "#A8977A")
    ivory_flute_y = flutes("ivory_flute_y", IVORY, "#A8977A", axis="Y")
    ivory = lacquer("ivory", IVORY, rough=0.35)
    red = lacquer("red_lacquer", RED, rough=0.14, emit=RED, strength=0.35)
    jade = marble("jade", JADE, "#7FB7A2", scale=0.8, vein_w=0.02)
    terr = terrazzo("terrazzo", "#E8DCC3", ["#1A1A1A", "#8C8273", "#C49A52", "#2F5E52"])
    ceil_black = lacquer("ceil_black", "#121114", rough=0.2)
    ceil_cream = flat("ceil_cream", "#E9DCC0", rough=0.55)

    # ---------------------------------------------------------------- floor: cream terrazzo, black border, brass, jade
    box("floor", (0, D / 2, -T / 2), (W + 2 * T, D + 2 * T, T), terr)
    rect_ring_z("floor_border", -W / 2, W / 2, 0, D, 0.55, 0.001, 0.002, black_marble)
    for k, ins in enumerate((0.55, 0.63)):
        x0, x1, y0, y1 = -W / 2 + ins, W / 2 - ins, ins, D - ins
        rect_ring_z(f"floor_brass{k}", x0 - 0.012, x1 + 0.012, y0 - 0.012, y1 + 0.012, 0.024, 0.0025, 0.003, brass)
    # diagonal brass-strip lattice in the terrazzo field, black / jade diamonds at the nodes
    fx0, fx1, fy0, fy1 = -W / 2 + 0.67, W / 2 - 0.67, 0.67, D - 0.67
    step = 1.4
    def clip_line(px, py, dx, dy):
        ts = []
        for (p0, dd, lo, hi) in ((px, dx, fx0, fx1), (py, dy, fy0, fy1)):
            ts.append(((lo - p0) / dd, (hi - p0) / dd))
        t0 = max(min(ts[0]), min(ts[1]))
        t1 = min(max(ts[0]), max(ts[1]))
        return (t0, t1) if t1 > t0 else None
    k = 0
    for sgn in (1, -1):
        for i in range(-12, 13):
            px, py = i * step, D / 2
            seg = clip_line(px, py, 1.0, sgn * 1.0)
            if not seg:
                continue
            t0, t1 = seg
            mx, my = px + (t0 + t1) / 2, py + sgn * (t0 + t1) / 2
            box(f"lat{k}", (mx, my, 0.0015), ((t1 - t0) * math.sqrt(2), 0.014, 0.003), brass, rot=(0, 0, sgn * math.pi / 4))
            k += 1
    for i in range(-6, 7):
        for j in range(-6, 7):
            nx, ny = (i + j) * step / 2, D / 2 + (j - i) * step / 2
            if fx0 + 0.3 < nx < fx1 - 0.3 and fy0 + 0.3 < ny < fy1 - 0.3:
                dm = cyl(f"node{i}_{j}", (nx, ny, 0.001), 0.2, 0.002, jade if (i + j) % 2 == 0 else black_marble, verts=4)
                dm.rotation_euler = (0, 0, 0)

    # ---------------------------------------------------------------- walls: black marble, height to the first tier
    hw = Z_C1 + 0.2
    cc.wall_with_holes("wall_N", "y", D, (-W / 2 - T, W / 2 + T), (0, hw),
                       [(x - OPEN / 2, x + OPEN / 2, 0, OPEN) for x in (-2.2, 2.2)], wall_marble, outward=1)
    box("wall_S", (0, -T / 2, hw / 2), (W + 2 * T, T, hw), wall_marble)
    box("wall_W", (-W / 2 - T / 2, D / 2, hw / 2), (T, D, hw), wall_marble)
    east = box("wall_E", (W / 2 + T / 2, D / 2, hw / 2), (T, D, hw), wall_marble)
    PORTS = (3.0, 7.0)
    for y in PORTS:
        cut(east, cyl(f"port_cut{y}", (W / 2 + T / 2, y, 1.75), 0.48, 1.0, gold, rot=(0, math.pi / 2, 0), verts=96))

    # ---------------------------------------------------------------- wall ornament (<= 2 cm below 3 m)
    # lacquer dado 0-0.9 m with a brass cap line, on all walls (flush 1 cm)
    def dado_x(x, sgn, y0, y1):
        box(f"dado_{x}_{y0}", (x + sgn * 0.005, (y0 + y1) / 2, 0.45), (0.01, y1 - y0, 0.9), black_lac)
        box(f"dadoL_{x}_{y0}", (x + sgn * 0.008, (y0 + y1) / 2, 0.91), (0.016, y1 - y0, 0.025), brass)
    for x, s in ((-W / 2, 1), (W / 2, -1)):
        dado_x(x, s, 0, D)
    for x0, x1 in ((-W / 2, -3.3), (-1.1, 1.1), (3.3, W / 2)):
        box(f"dadoN{x0}", ((x0 + x1) / 2, D - 0.005, 0.45), (x1 - x0, 0.01, 0.9), black_lac)
        box(f"dadoNL{x0}", ((x0 + x1) / 2, D - 0.008, 0.91), (x1 - x0, 0.016, 0.025), brass)

    # side walls: fluted ivory pilasters with stepped gold capitals (capitals above 3 m), lacquer panels with brass
    # inlay and stepped glass sconces between them
    def pilaster_x(x, sgn, y):
        box(f"pil_{x}_{y}", (x + sgn * 0.01, y, 1.75), (0.02, 0.42, 3.5), ivory_flute_y)
        for k, (w, dz, dep) in enumerate(((0.56, 0.12, 0.06), (0.7, 0.12, 0.12), (0.86, 0.14, 0.2))):
            box(f"cap_{x}_{y}_{k}", (x + sgn * dep / 2, y, 3.0 + 0.06 + k * 0.13), (dep, w, dz), gold)
        box(f"base_{x}_{y}", (x + sgn * 0.015, y, 0.06), (0.03, 0.5, 0.12), gold)
    pil_y = (0.5, 5.0, 9.5)
    for x, s in ((-W / 2, 1), (W / 2, -1)):
        for y in pil_y:
            pilaster_x(x, s, y)
    # panels on the West wall: brass double frame + stepped sconce; East wall: portholes
    for (y0, y1) in ((0.75, 4.75), (5.25, 9.25)):
        yc = (y0 + y1) / 2
        frame_x(f"panW{y0}", -W / 2 + 0.006, yc, 1.95, y1 - y0 - 0.3, 1.8, 0.02, 0.012, brass)
        frame_x(f"panW2{y0}", -W / 2 + 0.006, yc, 1.95, y1 - y0 - 0.5, 1.6, 0.012, 0.012, gold)
        if y0 < 5:
            # stepped ziggurat sconce (flush frosted glass, glowing)
            glass = emissive("sconce", "#FFE7BE", 6.0)
            for k, (w, zc, hh) in enumerate(((0.5, 1.95, 0.7), (0.34, 2.45, 0.3), (0.18, 2.72, 0.24))):
                box(f"sconce{y0}_{k}", (-W / 2 + 0.012, yc, zc), (0.016, w, hh), glass)
                frame_x(f"sconceF{y0}_{k}", -W / 2 + 0.016, yc, zc, w + 0.04, hh + 0.04, 0.02, 0.008, gold)
    for y in PORTS:
        o = cyl(f"port_ring{y}", (W / 2 - 0.01, y, 1.75), 0.6, 0.02, brass, rot=(0, math.pi / 2, 0), verts=96)
        cut(o, cyl(f"port_ring_c{y}", (W / 2, y, 1.75), 0.48, 1.0, brass, rot=(0, math.pi / 2, 0), verts=96))
        o = cyl(f"port_ring2{y}", (W / 2 - 0.02, y, 1.75), 0.53, 0.02, gold, rot=(0, math.pi / 2, 0), verts=96)
        cut(o, cyl(f"port_ring2c{y}", (W / 2, y, 1.75), 0.48, 1.0, gold, rot=(0, math.pi / 2, 0), verts=96))
        for k in range(8):  # rivets
            a = k * math.pi / 4
            cyl(f"rivet{y}{k}", (W / 2 - 0.02, y + 0.565 * math.cos(a), 1.75 + 0.565 * math.sin(a)), 0.018, 0.02,
                gold, rot=(0, math.pi / 2, 0), verts=12)
        box(f"port_glass{y}", (W / 2 + T / 2, y, 1.75), (0.01, 0.98, 0.98), cc.window_glass("pglass", "#E8E2D8"))
    # chevron frieze 2.75-2.95 m on the side walls (flush gold zig-zag)
    for x, s in ((-W / 2, 1), (W / 2, -1)):
        n = 40
        for i in range(n):
            y = 0.1 + (D - 0.2) * i / n
            dy = (D - 0.2) / n
            for k, zz in enumerate((2.8, 2.92)):
                p0, p1 = (y, zz - 0.04) if i % 2 == 0 else (y, zz + 0.04), (y + dy, zz + 0.04) if i % 2 == 0 else (y + dy, zz - 0.04)
                mid = ((p0[0] + p1[0]) / 2, (p0[1] + p1[1]) / 2)
                ang = math.atan2(p1[1] - p0[1], p1[0] - p0[0])
                box(f"frieze{x}{i}{k}", (x + s * 0.006, mid[0], mid[1]), (0.012, math.hypot(dy, 0.08) + 0.01, 0.016),
                    gold, rot=(ang, 0, 0))

    # ---------------------------------------------------------------- north wall: doors, pediments, fans, plates
    for x, name, sealed in ((-2.2, "H-1", True), (2.2, "H-2", False)):
        fw = 0.17
        fmat = red if sealed else brass
        for s in (-1, 1):
            box(f"jamb_{name}{s}", (x + s * (OPEN / 2 + fw / 2), D - 0.01, (OPEN + fw) / 2), (fw, 0.02, OPEN + fw), fmat)
        box(f"head_{name}", (x, D - 0.01, OPEN + fw / 2), (OPEN + 2 * fw, 0.02, fw), fmat)
        # thin gold outline around the frame (decoration stays thinner than the red)
        frame_y(f"gline_{name}", x, D - 0.004, (OPEN + fw) / 2 + 0.02, OPEN + 2 * fw + 0.07, OPEN + fw + 0.07, 0.018, 0.008, gold)
        if sealed:
            box(f"leaf_{name}", (x, D + 0.05, OPEN / 2), (OPEN, 0.06, OPEN), flat("leaf", "#0D0C0E", rough=0.6))
            for k in range(7):  # flat vertical flutes on the sealed leaf
                box(f"leafl_{name}{k}", (x - 0.9 + k * 0.3, D + 0.018, OPEN / 2), (0.012, 0.004, OPEN - 0.3), brass)
        else:
            box(f"membrane_{name}", (x, D + 0.03, OPEN / 2), (OPEN, 0.01, OPEN), emissive("membrane", "#FFF5E2", 10.0))
        # stepped ziggurat pediment 2.45-3.0 (flat, 2 cm), stepping deeper above 3 m
        zb = OPEN + fw + 0.08
        for k, (w, hh, dep) in enumerate(((2.9, 0.85, 0.02), (2.2, 0.42, 0.06), (1.5, 0.36, 0.12), (0.8, 0.3, 0.18))):
            z0 = zb + sum((0.85, 0.42, 0.36, 0.3)[:k])
            mat = black_lac if k == 0 else (gold if k % 2 else black_lac)
            if z0 + hh > 3.0 or k == 0:
                box(f"ped_{name}{k}", (x, D - dep / 2, z0 + hh / 2), (w, dep, hh), mat)
                frame_y(f"ped_line_{name}{k}", x, D - dep - 0.004, z0 + hh / 2, w, hh, 0.016, 0.008, gold if mat == black_lac else brass)
        # sunburst fan rising from the plate up into the pediment
        fan(f"fan_{name}", x, D - 0.024, zb + 0.02, 0.8, 14, gold, black_lac, depth=0.006, r_in=0.2)
        # plate: ivory plaque, black Futura letters, gold rim
        pz = zb + 0.24
        box(f"plate_{name}", (x, D - 0.03, pz), (0.62, 0.012, 0.3), ivory)
        frame_y(f"plate_rim_{name}", x, D - 0.036, pz, 0.66, 0.34, 0.025, 0.006, gold)
        text(f"plate_t_{name}", name, (x, D - 0.038, pz - 0.005), 0.22, lacquer("ink", "#101010", rough=0.3),
             rot=(math.pi / 2, 0, 0), font=font, extrude=0.002)
    # between the doors: tall jade-and-gold panel with a stack of chevrons (flat)
    box("mid_panel", (0, D - 0.008, 1.6), (1.1, 0.016, 2.9), jade)
    frame_y("mid_frame", 0, D - 0.017, 1.6, 1.16, 2.96, 0.03, 0.006, gold)
    for i in range(7):
        z = 0.55 + i * 0.36
        for s in (-1, 1):
            box(f"mid_chev{i}{s}", (s * 0.22, D - 0.02, z), (0.52, 0.006, 0.035), gold, rot=(0, s * math.radians(28), 0))
    # north-wall pilasters at the outer corners and between doors/panel
    for xp in (-3.75, 3.75):
        p = box(f"pilN{xp}", (xp, D - 0.01, 1.75), (0.42, 0.02, 3.5), ivory_flute)
        for k, (w, dz, dep) in enumerate(((0.56, 0.12, 0.06), (0.7, 0.12, 0.12), (0.86, 0.14, 0.2))):
            box(f"capN{xp}{k}", (xp, D - dep / 2, 3.06 + k * 0.13), (w, dep, dz), gold)

    # ---------------------------------------------------------------- ceiling: soffit + stepped coffers + coves
    # perimeter soffit (3.5 m, black lacquer underside, gold stepped fascia) with a hidden cove light on top
    ins1 = 0.95
    rect_ring_z("soffit", -W / 2, W / 2, 0, D, ins1, Z_SOFFIT + 0.08, 0.16, ceil_black)
    for k, (dz, dd) in enumerate(((0.0, 0.0), (-0.07, 0.07), (-0.13, 0.13))):
        # fascia steps (the ziggurat edge seen from below)
        x0, x1, y0, y1 = -W / 2 + ins1 - dd, W / 2 - ins1 + dd, ins1 - dd, D - ins1 + dd
        rect_ring_z(f"fascia{k}", x0 - 0.02, x1 + 0.02, y0 - 0.02, y1 + 0.02, 0.04, Z_SOFFIT + 0.2 + dz, 0.12 + (0.0 if k == 0 else 0.0), gold)
    cove = emissive("cove", "#FFD39A", 9.0)
    rect_ring_z("cove1", -W / 2 + ins1 - 0.05, W / 2 - ins1 + 0.05, ins1 - 0.05, D - ins1 + 0.05, 0.06, Z_SOFFIT + 0.2, 0.02, cove)
    rect_ring_z("cove1_lip", -W / 2 + ins1, W / 2 - ins1, ins1, D - ins1, 0.02, Z_SOFFIT + 0.27, 0.14, gold)
    # first tier ceiling (4.3 m), cream, washed by the cove
    ins2 = 1.9
    rect_ring_z("ceil1", -W / 2 - T, W / 2 + T, -T, D + T, ins2 + T, Z_C1 + 0.08, 0.16, ceil_cream)
    # gold sunburst ribs on tier 1 pointing outward from the coffer (flat)
    # coffer well: gold band 4.3-4.58, a ledge, then a black band 4.62-4.85 with a hidden cove on the ledge
    ins3 = ins2 + 0.18
    def rr(name, ins, width, zc, h, mat):
        rect_ring_z(name, -W / 2 + ins, W / 2 - ins, ins, D - ins, width, zc, h, mat)
    rr("well0", ins2 - 0.05, 0.05, (Z_C1 + 4.58) / 2, 4.58 - Z_C1, gold)
    rr("shelf2", ins2, 0.43, 4.60, 0.04, ceil_black)
    rr("well1", ins3 - 0.05, 0.05, (4.62 + Z_C2) / 2, Z_C2 - 4.62, ceil_black)
    rr("cove2", ins3 + 0.12, 0.05, 4.63, 0.02, cove)
    rr("cove2_lip", ins3 + 0.23, 0.02, 4.68, 0.1, gold)
    # top coffer slab with the round skylight
    top = box("ceil2", (0, D / 2, Z_C2 + 0.08), (W - 2 * ins3 + 0.2, D - 2 * ins3 + 0.2, 0.16), ceil_cream)
    SR = 0.62
    cut(top, cyl("sky_cut", (SKY_C[0], SKY_C[1], Z_C2), SR, 1.0, gold, verts=96))
    # coffer grid: gold ribs across the top slab (avoiding the skylight disc)
    x0, x1, y0, y1 = -W / 2 + ins3, W / 2 - ins3, ins3, D - ins3
    nx, ny = 3, 5
    for i in range(1, nx):
        xx = x0 + (x1 - x0) * i / nx
        box(f"ribx{i}", (xx, (y0 + y1) / 2, Z_C2 - 0.05), (0.06, y1 - y0, 0.1), gold)
    for j in range(1, ny):
        yy = y0 + (y1 - y0) * j / ny
        box(f"riby{j}", ((x0 + x1) / 2, yy, Z_C2 - 0.05), (x1 - x0, 0.06, 0.1), gold)
    # the skylight sits in a black octagonal medallion with a gold sunburst around it
    sky_med = cyl("sky_med", (SKY_C[0], SKY_C[1], Z_C2 - 0.12), 1.12, 0.04, ceil_black, verts=8)
    sky_med.rotation_euler = (0, 0, math.pi / 8)
    cut(sky_med, cyl("sky_med_c", (SKY_C[0], SKY_C[1], Z_C2), SR, 1.0, gold, verts=96))
    nr = 24
    for i in range(nr):
        a = 2 * math.pi * i / nr
        L = 0.5 if i % 2 == 0 else 0.32
        r0 = SR + 0.04
        mid = (SKY_C[0] + (r0 + L / 2) * math.cos(a), SKY_C[1] + (r0 + L / 2) * math.sin(a))
        ray = prism(f"sun_ray{i}", [(-L / 2, -0.035), (L / 2, -0.004), (L / 2, 0.004), (-L / 2, 0.035)], 0.01, gold,
                    plane="z", at=Z_C2 - 0.141, sign=-1)
        ray.matrix_world = Matrix.Translation((mid[0], mid[1], 0)) @ Matrix.Rotation(a, 4, "Z")
    ring_z("sky_ring", SKY_C[0], SKY_C[1], Z_C2 - 0.14, SR + 0.05, SR - 0.01, 0.06, gold)
    # radial brass fins inside the skylight (they stripe the shaft = sunburst on the floor)
    for i in range(12):
        a = math.pi * i / 12
        box(f"fin{i}", (SKY_C[0], SKY_C[1], Z_C2 + 0.1), (2 * SR, 0.025, 0.12), brass, rot=(0, 0, a))
    cyl("fin_hub", (SKY_C[0], SKY_C[1], Z_C2 + 0.1), 0.05, 0.14, gold, verts=32)
    # glazing over the skylight, outside
    box("sky_glass", (SKY_C[0], SKY_C[1], Z_C2 + 0.3), (1.6, 1.6, 0.01), cc.window_glass("sky_glass", "#FFF3DE"))

    # ---------------------------------------------------------------- shaft + sensor
    d = sun_dir()
    t = Z_C2 / -d.z
    tube = bpy.data.materials.new("shaft_haze")
    tube.use_nodes = True
    tnt = tube.node_tree
    tnt.nodes.remove(tnt.nodes["Principled BSDF"])
    vv = tnt.nodes.new("ShaderNodeVolumePrincipled")
    vv.inputs["Density"].default_value = 0.28
    vv.inputs["Color"].default_value = hexc("#FFEFD2")
    vv.inputs["Anisotropy"].default_value = 0.45
    vv.inputs["Emission Color"].default_value = hexc("#FFE2B0")
    vv.inputs["Emission Strength"].default_value = 0.0
    tnt.links.new(vv.outputs["Volume"], tnt.nodes["Material Output"].inputs["Volume"])
    mid = Vector((SENSOR[0], SENSOR[1], 0.0)) - d * (t / 2)
    bo = cyl("shaft_haze", tuple(mid), SR + 0.08, t - 0.1, tube, verts=96)
    bo.rotation_euler = d.to_track_quat("Z", "Y").to_euler()
    # sensor: black marble disc in a stepped brass ring, gold sunburst inlay, a glowing amber lens
    sx, sy = SENSOR
    cyl("sensor_base", (sx, sy, 0.003), 0.62, 0.006, black_marble, verts=96)
    ring_z("sensor_ring", sx, sy, 0.006, 0.66, 0.58, 0.012, brass)
    ring_z("sensor_ring2", sx, sy, 0.009, 0.44, 0.40, 0.012, gold)
    for i in range(16):
        a = 2 * math.pi * i / 16
        r0, r1 = 0.2, 0.39 if i % 2 == 0 else 0.31
        box(f"sensor_ray{i}", (sx + (r0 + r1) / 2 * math.cos(a), sy + (r0 + r1) / 2 * math.sin(a), 0.008),
            (r1 - r0, 0.016, 0.004), gold, rot=(0, 0, a))
    cyl("sensor_lens", (sx, sy, 0.01), 0.16, 0.008, emissive("sensor_lens", "#FFC56A", 5.0), verts=64)
    ring_z("sensor_lens_ring", sx, sy, 0.012, 0.19, 0.16, 0.01, gold)

    # ---------------------------------------------------------------- EXIT: wall plaque + floor medallion (West)
    ey = 7.6
    plaque = emissive("exit_glass", "#FFF1D6", 4.0)
    box("exit_plaque", (-W / 2 + 0.012, ey, 2.3), (0.012, 0.95, 0.36), plaque)
    frame_x("exit_plaque_f", -W / 2 + 0.016, ey, 2.3, 1.01, 0.42, 0.03, 0.01, gold)
    text("exit_t", "EXIT", (-W / 2 + 0.022, ey, 2.29), 0.24, lacquer("exit_ink", JADE, rough=0.3),
         rot=(math.pi / 2, 0, math.pi / 2), font=font, extrude=0.002)
    for k, zz in enumerate((2.62, 2.7, 2.78)):  # stepped crest above the plaque
        box(f"exit_crest{k}", (-W / 2 + 0.01, ey, zz), (0.014, 0.6 - k * 0.18, 0.06), gold)
    ex = (-2.45, 7.6)
    med = cyl("exit_med", (ex[0], ex[1], 0.002), 0.75, 0.004, jade, verts=8)
    med.rotation_euler = (0, 0, math.pi / 8)
    o = cyl("exit_med_ring", (ex[0], ex[1], 0.003), 0.78, 0.004, brass, verts=8)
    o.rotation_euler = (0, 0, math.pi / 8)
    o2 = cyl("exit_med_ring_c", (ex[0], ex[1], 0.003), 0.74, 0.02, brass, verts=8)
    o2.rotation_euler = (0, 0, math.pi / 8)
    cut(o, o2)
    text("exit_floor_t", "EXIT", (ex[0], ex[1], 0.005), 0.3, gold, rot=(0, 0, 0), font=font, extrude=0.002)

    # ---------------------------------------------------------------- outside: dusk sea through the portholes
    sea = flat("sea", "#0E2433", rough=0.08, coat=0.5)
    box("sea", (60, D / 2, -1.6), (100, 200, 0.2), sea)
    w = bpy.context.scene.world
    w.use_nodes = True
    nt = w.node_tree
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["Generated"], sep.inputs["Vector"])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    cr = ramp.color_ramp
    cr.elements[0].position, cr.elements[0].color = 0.0, hexc("#F2B98A")
    cr.elements[1].position, cr.elements[1].color = 0.25, hexc("#3A3F66")
    e = cr.elements.new(0.06)
    e.color = hexc("#E88F6A")
    nt.links.new(sep.outputs["Z"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], nt.nodes["Background"].inputs["Color"])
    nt.nodes["Background"].inputs["Strength"].default_value = 1.0

    # ---------------------------------------------------------------- lights
    s = cc.sun(SUN_ELEV, SUN_AZIM, 12.0, "#FFE7C2")
    s.data.angle = math.radians(0.4)
    fill = bpy.data.lights.new("fill", "AREA")
    fill.energy, fill.shape, fill.size, fill.size_y = 25, "RECTANGLE", 5.0, 8.0
    fill.color = hexc("#FFE2B8")[:3]
    ob = cc.link(bpy.data.objects.new("fill", fill))
    ob.location = (0, D / 2, Z_SOFFIT - 0.05)
    ob.visible_glossy = False      # a soft bounce stand-in; must not mirror as a white slab in the marble
    ob.visible_camera = False


def main():
    sc = cc.reset()
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.look = "AgX - Medium High Contrast"
    sc.view_settings.exposure = -0.2
    sc.cycles.max_bounces = 10
    sc.cycles.volume_bounces = 1
    font = bpy.data.fonts.load(FONT) if os.path.exists(FONT) else None
    build(font)
    if SHOT == 1:
        cc.camera((1.9, 0.6, 1.65), (-0.7, 9.0, 2.15), lens=16)
    else:
        cc.camera((0.0, 5.0, 1.65), (0.0, 10.0, 2.15), lens=17)
    sc.render.filepath = OUT
    bpy.ops.render.render(write_still=True)


main()
