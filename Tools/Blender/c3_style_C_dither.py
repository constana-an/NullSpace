"""Chapter 3 concept, round 3, direction C: TWO-COLOUR DITHER ("1-bit dither-punk", after Return of the Obra Dinn).
Blender side: builds an austere stone hall (ashlar dado, flagstones, timber beams above 3 m, deep west window
reveals, one skylight slot whose sun shaft lands on the floor sensor) and renders beauty (with and without haze)
plus pass images. The look is made by Tools/Blender/c3_style_post.py (dither + inverted outlines + red accent).

Headless:  Blender -b --factory-startup -P Tools/Blender/c3_style_C_dither.py -- <shot 1|2> <out_prefix> [--preview]
then:      python3 Tools/Blender/c3_style_post.py C <out_prefix> <final.png>
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import concept_common as cc  # noqa: E402
from concept_common import box, cyl, flat, text, wall_with_holes  # noqa: E402
import c3_style_passes as sp  # noqa: E402
from c3_style_passes import tag  # noqa: E402
import bpy  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
SHOT, PREFIX = int(argv[0]), argv[1]
PREVIEW = "--preview" in argv
W, D, H, OPEN, T = cc.W, cc.D, cc.H, cc.OPEN, cc.T
FONT = "/System/Library/Fonts/Supplemental/Arial Black.ttf"  # heavy strokes survive 640 x 360
LOW = (640, 360)          # the internal "screen" resolution the dither lives on
SENSOR = (-0.4, 4.0)
SUN_ELEV, SUN_AZIM = 50.0, 90.0   # light travels toward -x (from the east), 50 deg up


def sun_slot():
    """Ceiling slot centre so the sun shaft lands on the sensor."""
    a = math.radians(SUN_AZIM)
    travel = (-math.sin(a), math.cos(a))
    run = H / math.tan(math.radians(SUN_ELEV))
    return SENSOR[0] - travel[0] * run, SENSOR[1] - travel[1] * run


def noisy(name, c1, c2, scale, rough=0.85, detail=6.0):
    """Two-colour procedural mottling (plaster stains, stone grain) so surfaces carry dither texture."""
    m = flat(name, c1, rough=rough)
    nt = m.node_tree
    tc = nt.nodes.new("ShaderNodeTexCoord")
    nz = nt.nodes.new("ShaderNodeTexNoise")
    nz.inputs["Scale"].default_value = scale
    nz.inputs["Detail"].default_value = detail
    nt.links.new(tc.outputs["Object"], nz.inputs["Vector"])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[1].position = 0.35, 0.7
    ramp.color_ramp.elements[0].color = cc.hexc(c2)
    ramp.color_ramp.elements[1].color = cc.hexc(c1)
    nt.links.new(nz.outputs["Fac"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], nt.nodes["Principled BSDF"].inputs["Base Color"])
    return m


def build():
    font = bpy.data.fonts.load(FONT)
    plaster = noisy("plaster", "#CFC8B8", "#9A9384", 0.9)
    stone = noisy("stone", "#9A9488", "#6E695F", 3.0)
    stone_dk = noisy("stone_dk", "#7E796E", "#57534B", 3.0)
    flag = noisy("flag", "#A8A296", "#7A756A", 1.6)
    joint = flat("joint", "#2A2824", rough=1.0)
    timber = flat("timber", "#4B3B2D", rough=0.7)
    timber_lt = flat("timber_lt", "#7A6248", rough=0.7)
    iron = flat("iron", "#2E2D2C", rough=0.5, metal=0.6)
    red = flat("red", "#C8322B", rough=0.5)

    # --- shell: north doors, west high windows, skylight slot
    sx, sy = sun_slot()
    slot = (sx - 0.42, sx + 0.42, sy - 0.42, sy + 0.42)
    wins = [(y0, y0 + 1.1) for y0 in (1.6, 4.45, 7.3)]
    box("floor_base", (0, D / 2, -0.06), (W + 2 * T, D + 2 * T, 0.1), joint)
    wall_with_holes("ceiling", "z", H, (-W / 2, W / 2), (0, D), [slot], plaster, outward=1)
    for name, (plane, coord, ur, out) in {"East": ("x", W / 2, (0, D), 1), "South": ("y", 0.0, (-W / 2, W / 2), -1)}.items():
        wall_with_holes(f"wall_{name}", plane, coord, ur, (0, H), [], plaster, outward=out)
    wall_with_holes("wall_West", "x", -W / 2, (0, D), (0, H), [(a, b, 2.5, 3.7) for a, b in wins], plaster, outward=-1)
    wall_with_holes("wall_North", "y", D, (-W / 2, W / 2), (0, H), [(o - OPEN / 2, o + OPEN / 2, 0, OPEN) for o in (-2.2, 2.2)],
                    plaster, outward=1)
    # deep, splayed window reveals (outside the room, so free of the 3 cm rule)
    for a, b in wins:
        depth = 1.1
        for s, yy in ((-1, a), (1, b)):
            box(f"rev_{a}_{s}", (-W / 2 - T - depth / 2, yy + s * 0.12, 3.1), (depth, 0.24, 1.2), plaster)
        box(f"rev_sill_{a}", (-W / 2 - T - depth / 2, (a + b) / 2, 2.5 - 0.15), (depth, b - a + 0.5, 0.3), stone)
        box(f"rev_head_{a}", (-W / 2 - T - depth / 2, (a + b) / 2, 3.7 + 0.15), (depth, b - a + 0.5, 0.3), plaster)
        box(f"mull_{a}", (-W / 2 - 0.1, (a + b) / 2, 3.1), (0.06, 0.06, 1.2), timber)
        box(f"transom_{a}", (-W / 2 - 0.1, (a + b) / 2, 3.1), (0.06, b - a, 0.06), timber)

    # --- flagstone floor: 1 m slabs, 1.5 cm dark joints, top flush at z = 0
    g = 0.0075
    for j in range(10):
        off = 0.5 if j % 2 else 0.0
        edges = sorted({-W / 2, W / 2, *[e for e in (-W / 2 + off + i for i in range(9)) if -W / 2 < e < W / 2]})
        for i in range(len(edges) - 1):
            x0, x1 = edges[i], edges[i + 1]
            box(f"flag_{i}_{j}", ((x0 + x1) / 2, j + 0.5, -0.04), (x1 - x0 - 2 * g, 1 - 2 * g, 0.08),
                flag if (i * 3 + j * 7) % 5 else stone)

    # --- ashlar dado (blocks 2 cm proud, 1 cm joints), 3 courses up to 1.0 m
    def dado(plane, coord, inward, u0, u1, skip=()):
        h = 1.0 / 3
        for r in range(3):
            u = u0 - (0.3 if r % 2 else 0.0)
            n = 0
            while u < u1:
                a, b = max(u, u0), min(u + 0.6, u1)
                mid = (a + b) / 2
                if b - a > 0.04 and not any(s0 <= mid <= s1 for s0, s1 in skip):
                    zc, sz = r * h + h / 2, h - 0.01
                    mat = stone if (r + n) % 3 else stone_dk
                    if plane == "x":
                        box(f"ash_{coord}_{r}_{n}", (coord + inward * 0.01, mid, zc), (0.02, b - a - 0.01, sz), mat)
                    else:
                        box(f"ash_{coord}_{r}_{n}", (mid, coord + inward * 0.01, zc), (b - a - 0.01, 0.02, sz), mat)
                u += 0.6
                n += 1
    dado("x", -W / 2, 1, 0, D)
    dado("x", W / 2, -1, 0, D)
    dado("y", 0.0, 1, -W / 2, W / 2)
    dado("y", D, -1, -W / 2, W / 2, skip=[(-2.2 - 1.3, -2.2 + 1.3), (2.2 - 1.3, 2.2 + 1.3)])
    # cornice at 3.0 m and timber beams with corbels (all above 3 m)
    for name, c, s in (("W", (-W / 2 + 0.12, D / 2, 3.08), (0.24, D, 0.16)), ("E", (W / 2 - 0.12, D / 2, 3.08), (0.24, D, 0.16)),
                       ("S", (0, 0.12, 3.08), (W, 0.24, 0.16)), ("N", (0, D - 0.12, 3.08), (W, 0.24, 0.16))):
        box(f"cornice_{name}", c, s, stone_dk)
    for y in (1.0, 3.0, 5.0, 7.0, 9.0):
        box(f"beam_{y}", (0, y, H - 0.24), (W, 0.3, 0.48), timber)
        for s in (-1, 1):
            box(f"corbel_{y}_{s}", (s * (W / 2 - 0.3), y, H - 0.62), (0.6, 0.26, 0.28), timber_lt)
    for x in (-2.0, 0.0, 2.0):
        box(f"purlin_{x}", (x, D / 2, H - 0.06), (0.14, D, 0.12), timber_lt)

    # --- doors
    def frame(name, x, mat, fw=0.16):
        parts = []
        for s in (-1, 1):
            parts.append(box(f"{name}_jamb{s}", (x + s * (OPEN / 2 + fw / 2), D - 0.02 + T / 2, OPEN / 2 + fw / 2), (fw, 0.04 + T, OPEN + fw), mat))
        parts.append(box(f"{name}_head", (x, D - 0.02 + T / 2, OPEN + fw / 2), (OPEN + 2 * fw, 0.04 + T, fw), mat))
        return parts
    for p in frame("dR", -2.2, red):
        tag(p, "accent")
    frame("dF", 2.2, timber)
    # sealed reconfigurable door: vertical planks, two iron straps, a ring pull
    for k in range(6):
        px = -2.2 - OPEN / 2 + OPEN / 12 + k * OPEN / 6
        box(f"plank_{k}", (px, D + 0.02, OPEN / 2), (OPEN / 6 - 0.025, 0.06, OPEN), timber_lt if k % 2 else timber)
    box("plank_back", (-2.2, D + 0.08, OPEN / 2), (OPEN, 0.04, OPEN), timber)
    for z in (0.55, 1.65):
        box(f"strap_{z}", (-2.2, D - 0.02, z), (OPEN - 0.1, 0.02, 0.12), iron)
        for k in range(6):
            cyl(f"rivet_{z}_{k}", (-2.2 - OPEN / 2 + OPEN / 12 + k * OPEN / 6, D - 0.035, z), 0.025, 0.01, iron, rot=(math.pi / 2, 0, 0), verts=12)
    bpy.ops.mesh.primitive_torus_add(major_radius=0.11, minor_radius=0.018, location=(-1.75, D - 0.05, 1.1), rotation=(math.pi / 2, 0, 0))
    bpy.context.active_object.data.materials.append(iron)
    # connected fixed door: glowing membrane
    mem = tag(box("membrane", (2.2, D, OPEN / 2), (OPEN, 0.01, OPEN), flat("membrane_m", "#FFFFFF", emit="#FFF8EC", strength=3.0)), "glow")
    # seen by the camera only: the glow is a post effect, it must not flood the hall and drown the sun shaft
    mem.visible_diffuse = mem.visible_glossy = mem.visible_volume_scatter = mem.visible_shadow = mem.visible_transmission = False
    # name plates (undithered solid fills so they read at 640 x 360)
    for x, t in ((-2.2, "H-1"), (2.2, "H-2")):
        tag(box(f"plate_{t}", (x, D - 0.03, 2.72), (0.72, 0.03, 0.34), flat(f"plate_{t}_m", "#E8E2D0")), "solid_light")
        tag(box(f"plate_rim_{t}", (x, D - 0.02, 2.72), (0.8, 0.02, 0.42), iron), "solid_dark")
        tag(text(f"plate_t_{t}", t, (x, D - 0.05, 2.71), 0.32, flat("ink", "#1C1B22"), rot=(math.pi / 2, 0, 0), font=font), "solid_dark")
    # EXIT board between the doors, arrow pointing at the connected door
    tag(box("exit_board", (0, D - 0.03, 1.55), (0.8, 0.03, 0.72), flat("exit_m", "#E8E2D0")), "solid_light")
    tag(box("exit_rim", (0, D - 0.02, 1.55), (0.88, 0.02, 0.8), iron), "solid_dark")
    tag(text("exit_t", "EXIT", (0, D - 0.05, 1.72), 0.26, flat("ink", "#1C1B22"), rot=(math.pi / 2, 0, 0), font=font), "solid_dark")
    tag(text("exit_arrow", "→", (0, D - 0.05, 1.4), 0.42, flat("ink", "#1C1B22"), rot=(math.pi / 2, 0, 0),
             font=bpy.data.fonts.load("/Library/Fonts/Arial Unicode.ttf")), "solid_dark")

    # --- floor sensor: dark base, red ring, glass eye (accent)
    sx0, sy0 = SENSOR
    cyl("sensor_base", (sx0, sy0, 0.006), 0.34, 0.012, iron, verts=48)
    tag(cyl("sensor_ring", (sx0, sy0, 0.013), 0.26, 0.004, red, verts=48), "accent")
    cyl("sensor_eye", (sx0, sy0, 0.016), 0.15, 0.004, flat("eye", "#D8D4C8", rough=0.2), verts=48)
    tag(cyl("sensor_dot", (sx0, sy0, 0.019), 0.05, 0.004, red, verts=24), "accent")

    # --- props: a trestle table with a lantern and a ledger, a bench, crates, a hanging chain lamp
    box("table_top", (-3.0, 7.0, 0.78), (1.0, 2.6, 0.08), timber_lt)
    for yy in (6.0, 8.0):
        box(f"trestle_{yy}", (-3.0, yy, 0.37), (0.8, 0.08, 0.74), timber)
    box("ledger", (-3.1, 6.6, 0.84), (0.42, 0.32, 0.05), flat("ledger_m", "#D8D0BC"))
    cyl("lantern", (-2.8, 7.6, 0.98), 0.1, 0.32, flat("lantern_m", "#C9C1AE", rough=0.3), verts=12)
    box("bench", (-3.25, 2.5, 0.42), (0.4, 2.0, 0.07), timber_lt)
    for yy in (1.7, 3.3):
        box(f"bench_leg_{yy}", (-3.25, yy, 0.2), (0.34, 0.07, 0.4), timber)
    for i, (x, y, z, s) in enumerate(((3.25, 8.6, 0.35, 0.7), (3.3, 7.8, 0.3, 0.6), (3.2, 8.5, 1.0, 0.6))):
        box(f"crate_{i}", (x, y, z), (s, s, s), timber_lt)
        box(f"crate_band_{i}", (x, y, z), (s + 0.01, s + 0.01, 0.06), timber)
    for z in (3.2, 3.0, 2.8):
        cyl(f"chain_{z}", (1.4, 7.0, z + 0.32), 0.01, 0.2, iron, verts=6)
    cyl("lamp", (1.4, 7.0, 2.7), 0.18, 0.3, iron, verts=8)


def light():
    cc.world(0.8)
    cc.sun(SUN_ELEV, SUN_AZIM, 7.0, "#FFF6E8")
    cc.haze(0.06)
    # soft bounce from the floor patch / sky, so walls sit in the dithered mid band rather than solid ink
    l = bpy.data.lights.new("fill", "AREA")
    l.energy, l.shape, l.size, l.size_y = 45, "RECTANGLE", 7.0, 9.0
    l.color = cc.hexc("#F2EEE6")[:3]
    cc.link(bpy.data.objects.new("fill", l)).location = (0, D / 2, H - 0.7)
    tag(bpy.data.objects["haze"], beauty_only=True)


def main():
    cc.PREVIEW = PREVIEW
    sc = cc.reset()
    build()
    light()
    if SHOT == 1:
        cc.camera((-1.6, 0.7, 1.65), (0.6, 9.6, 1.25), lens=17.5)
    else:
        cc.camera((0.0, 5.0, 1.65), (0.0, 10.0, 1.75), lens=17.5)
    hi = (LOW[0] * 2, LOW[1] * 2)
    spp = 48 if PREVIEW else 256
    sp.render_beam(f"{PREFIX}_beam.png", hi, spp)
    bpy.data.objects["haze"].hide_render = True
    sp.render_png(f"{PREFIX}_nohaze.png", hi, spp, True)
    sp.render_passes(PREFIX, hi, kinds=("normal", "depth", "id", "cls"))

main()
