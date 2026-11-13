"""Chapter 3 concept, round 3, direction D: SONG-DYNASTY HANDSCROLL (宋画手卷 / 青绿山水), "the chapter happens inside
a painting". Blender side: an austere Song-style hall (timber posts flush with lime walls, architrave, bracket sets
and a coffered ceiling above 3 m), east wall opened in four bays onto blue-green mountains, a six-leaf folding
screen (FOLD), an unrolled handscroll on a low table, a ceiling slit whose band of sun lands on the floor sensor.
The look is made by Tools/Blender/c3_style_post.py D (silk, wash, brush lines, mineral pigments, vermilion).

Headless:  Blender -b --factory-startup -P Tools/Blender/c3_style_D_scroll.py -- <shot 1|2> <out_prefix> [--preview]
then:      python3 Tools/Blender/c3_style_post.py D <out_prefix> <final.png>
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import concept_common as cc  # noqa: E402
from concept_common import box, cyl, flat, hexc, text, wall_with_holes  # noqa: E402
import c3_style_passes as sp  # noqa: E402
from c3_style_passes import tag  # noqa: E402
import bmesh  # noqa: E402
import bpy  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
SHOT, PREFIX = int(argv[0]), argv[1]
PREVIEW = "--preview" in argv
W, D, H, OPEN, T = cc.W, cc.D, cc.H, cc.OPEN, cc.T
SONG = "/System/Library/Fonts/Songti.ttc"
SENSOR = (0.9, 4.4)
SUN_ELEV, SUN_AZIM = 55.0, 270.0      # light travels toward +x (from the west)
BAYS = [(0.45, 2.25), (2.75, 4.75), (5.25, 7.25), (7.75, 9.55)]   # east wall openings (y ranges), z 0.55 .. 3.0


def mountains_mat():
    """Blue-green landscape: ochre foot -> malachite slopes -> azurite peaks, by world height (albedo pass keeps it)."""
    m, nt, b = cc.principled("mountain")
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(geo.outputs["Position"], sep.inputs[0])
    nz = nt.nodes.new("ShaderNodeTexNoise")
    nz.inputs["Scale"].default_value = 0.08
    add = nt.nodes.new("ShaderNodeMath")
    add.operation = "MULTIPLY_ADD"
    add.inputs[1].default_value = 6.0
    nt.links.new(nz.outputs["Fac"], add.inputs[0])
    nt.links.new(sep.outputs["Z"], add.inputs[2])
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs["From Min"].default_value = -2.0
    mr.inputs["From Max"].default_value = 34.0
    nt.links.new(add.outputs[0], mr.inputs["Value"])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    els = ramp.color_ramp.elements
    els[0].position, els[0].color = 0.0, hexc("#B8955C")
    els[1].position, els[1].color = 0.95, hexc("#1F5A82")
    for pos, col in ((0.2, "#7FA06A"), (0.42, "#3E8A6E"), (0.68, "#2E7488")):
        e = els.new(pos)
        e.color = hexc(col)
    nt.links.new(mr.outputs[0], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.9
    return m


def mountain_range(name, x0, x1, y0, y1, peaks, mat, res=90, seed=1):
    rnd = random.Random(seed)
    pk = [(rnd.uniform(x0, x1), rnd.uniform(y0, y1), rnd.uniform(*peaks[0]), rnd.uniform(*peaks[1])) for _ in range(peaks[2])]
    bm = bmesh.new()
    nx, ny = res, int(res * (y1 - y0) / (x1 - x0)) + 2
    verts = []
    for j in range(ny):
        row = []
        for i in range(nx):
            x = x0 + (x1 - x0) * i / (nx - 1)
            y = y0 + (y1 - y0) * j / (ny - 1)
            z = -3.0
            for (px, py, hgt, rad) in pk:
                r2 = ((x - px) ** 2 + (y - py) ** 2) / (rad * rad)
                z = max(z, -3.0 + hgt * math.exp(-r2) ** 0.55 * (1 + 0.08 * math.sin(x * 1.7 + y * 0.9)))
            z += 0.6 * math.sin(x * 0.9) * math.sin(y * 1.1)
            row.append(bm.verts.new((x, y, z)))
        verts.append(row)
    for j in range(ny - 1):
        for i in range(nx - 1):
            bm.faces.new((verts[j][i], verts[j][i + 1], verts[j + 1][i + 1], verts[j + 1][i]))
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = cc.link(bpy.data.objects.new(name, me))
    ob.data.materials.append(mat)
    return ob


def landscape():
    mat = mountains_mat()
    # three ranges east of the hall, receding (the far ones dissolve into silk in post)
    mountain_range("mtn_near", 24, 48, -4, 60, ((9, 20), (2.6, 4.5), 14), mat, res=120, seed=3)
    mountain_range("mtn_mid", 55, 105, -30, 120, ((16, 32), (4.5, 8), 16), mat, res=130, seed=11)
    mountain_range("mtn_far", 120, 220, -80, 240, ((30, 55), (9, 15), 14), mat, res=110, seed=5)
    water = flat("water", "#DCE3DA", rough=0.9)
    box("water", (60, D / 2, -2.6), (200, 300, 0.1), water)
    # a terrace outside the openings (pale stone balustrade line)
    box("terrace", (W / 2 + 1.5, D / 2, -0.15), (3.0, D + 2, 0.3), flat("terrace_m", "#CFC6B2", rough=0.9))
    for y in [0.0 + k * 0.9 for k in range(12)]:
        box(f"baluster_{y}", (W / 2 + 2.9, y, 0.35), (0.08, 0.08, 0.7), flat("rail", "#6A5440", rough=0.8))
    box("rail_top", (W / 2 + 2.9, D / 2, 0.72), (0.1, D + 1, 0.06), flat("rail", "#6A5440", rough=0.8))


def build():
    song = bpy.data.fonts.load(SONG) if os.path.exists(SONG) else bpy.data.fonts.load("/Library/Fonts/Arial Unicode.ttf")
    lime = flat("lime", "#EEE7D6", rough=0.95)
    brick = flat("floor_brick", "#C9C2B2", rough=0.9)
    timber = flat("timber", "#5A4535", rough=0.8)
    timber_lt = flat("timber_lt", "#8C6E52", rough=0.8)
    paper = flat("screen_paper", "#F1EBDA", rough=0.95)
    verm = flat("vermilion", "#B8312A", rough=0.7)

    # --- shell: north doors, east bays, a long ceiling slit for the band of sun
    run = H / math.tan(math.radians(SUN_ELEV))
    sx = SENSOR[0] - run
    slit = (sx - 0.34, sx + 0.34, 1.4, 7.8)
    box("floor_base", (0, D / 2, -0.06), (W + 2 * T, D + 2 * T, 0.1), flat("grout", "#9A9384", rough=1.0))
    # square floor bricks (方砖) 0.6 m, 1 cm joints
    n = int(W / 0.6) + 1
    for i in range(n):
        for j in range(int(D / 0.6) + 1):
            x0, x1 = max(-W / 2, -W / 2 + i * 0.6), min(W / 2, -W / 2 + (i + 1) * 0.6)
            y0, y1 = j * 0.6, min(D, (j + 1) * 0.6)
            if x1 - x0 > 0.02 and y1 - y0 > 0.02:
                tag(box(f"fb_{i}_{j}", ((x0 + x1) / 2, (y0 + y1) / 2, -0.04), (x1 - x0 - 0.01, y1 - y0 - 0.01, 0.08), brick), "faint")
    wall_with_holes("ceiling", "z", H, (-W / 2, W / 2), (0, D), [slit], lime, outward=1)
    wall_with_holes("wall_West", "x", -W / 2, (0, D), (0, H), [], lime, outward=-1)
    wall_with_holes("wall_South", "y", 0.0, (-W / 2, W / 2), (0, H), [], lime, outward=-1)
    wall_with_holes("wall_East", "x", W / 2, (0, D), (0, H), [(a, b, 0.55, 3.0) for a, b in BAYS], lime, outward=1)
    wall_with_holes("wall_North", "y", D, (-W / 2, W / 2), (0, H), [(o - OPEN / 2, o + OPEN / 2, 0, OPEN) for o in (-2.2, 2.2)],
                    lime, outward=1)

    # --- timber frame: posts flush (2 cm proud) at bay lines, architrave at 3.0-3.35, brackets + coffers above
    posts_y = [0.08, 2.5, 5.0, 7.5, D - 0.08]
    for y in posts_y:
        for s in (-1, 1):
            tag(box(f"post_{s}_{y}", (s * (W / 2 - 0.01), y, 1.5), (0.04, 0.28, 3.0), timber), "timber")
    for x in (-W / 2 + 0.08, -0.0, W / 2 - 0.08):
        tag(box(f"postN_{x}", (x, D - 0.01, 1.5), (0.28, 0.04, 3.0), timber), "timber")
        tag(box(f"postS_{x}", (x, 0.01, 1.5), (0.28, 0.04, 3.0), timber), "timber")
    for name, c, sz in (("W", (-W / 2 + 0.15, D / 2, 3.18), (0.3, D, 0.36)), ("E", (W / 2 - 0.15, D / 2, 3.18), (0.3, D, 0.36)),
                        ("S", (0, 0.15, 3.18), (W, 0.3, 0.36)), ("N", (0, D - 0.15, 3.18), (W, 0.3, 0.36))):
        tag(box(f"architrave_{name}", c, sz, timber), "timber")
    # bracket sets (斗拱, stylised): stacked blocks + arms on the architrave, every 1.25 m
    def bracket(x, y, along_x):
        for k, (w_, h_) in enumerate(((0.26, 0.14), (0.6, 0.1), (0.3, 0.12), (0.9, 0.1))):
            z = 3.36 + 0.07 + sum(hh for _, hh in ((0.26, 0.14), (0.6, 0.1), (0.3, 0.12), (0.9, 0.1))[:k]) + h_ / 2 - 0.07
            size = (w_, 0.24, h_) if along_x else (0.24, w_, h_)
            box(f"br_{x}_{y}_{k}", (x, y, z), size, timber_lt if k % 2 else timber)
    for y in [0.6 + 1.25 * k for k in range(8)]:
        bracket(-W / 2 + 0.2, y, False)
        bracket(W / 2 - 0.2, y, False)
    for x in (-2.5, -1.25, 0.0, 1.25, 2.5):
        bracket(x, D - 0.2, True)
        bracket(x, 0.2, True)
    # coffered ceiling (平棊): a timber grid just under the 4 m ceiling
    for x in [-W / 2 + 0.5 + k * 1.0 for k in range(8)]:
        if not (slit[0] - 0.1 < x < slit[1] + 0.1):
            tag(box(f"cof_x_{x}", (x, D / 2, 3.93), (0.08, D, 0.14), timber), "timber")
    for y in [0.5 + k * 1.0 for k in range(10)]:
        for (a, b) in ((-W / 2, slit[0]), (slit[1], W / 2)):
            tag(box(f"cof_y_{y}_{a}", ((a + b) / 2, y, 3.93), (b - a, 0.08, 0.14), timber), "timber")
    # east bays: thin lattice transoms above 2.6 (horizontal 'scroll' frames)
    for a, b in BAYS:
        box(f"bay_head_{a}", (W / 2 - 0.02, (a + b) / 2, 2.62), (0.06, b - a, 0.05), timber)
        for k in range(1, 6):
            yy = a + (b - a) * k / 6
            box(f"bay_lat_{a}_{k}", (W / 2 - 0.02, yy, 2.81), (0.04, 0.03, 0.36), timber)

    # --- north doors
    def frame(name, x, mat, fw=0.14):
        parts = [box(f"{name}_jamb{s}", (x + s * (OPEN / 2 + fw / 2), D - 0.02 + T / 2, OPEN / 2 + fw / 2), (fw, 0.04 + T, OPEN + fw), mat)
                 for s in (-1, 1)]
        parts.append(box(f"{name}_head", (x, D - 0.02 + T / 2, OPEN + fw / 2), (OPEN + 2 * fw, 0.04 + T, fw), mat))
        return parts
    for p in frame("dR", -2.2, verm):
        tag(p, "accent")
    for p in frame("dF", 2.2, timber):
        tag(p, "timber")
    # sealed: four lattice leaves (格扇), square lattice over paper, solid lower panel
    xl = -2.2 - OPEN / 2
    for k in range(4):
        cx = xl + OPEN / 8 + k * OPEN / 4
        lw = OPEN / 4 - 0.03
        box(f"leaf_paper_{k}", (cx, D + 0.03, OPEN / 2), (lw, 0.02, OPEN), paper)
        box(f"leaf_panel_{k}", (cx, D + 0.0, 0.42), (lw, 0.05, 0.7), timber_lt)
        for s in (-1, 1):
            box(f"leaf_stile_{k}_{s}", (cx + s * (lw / 2 - 0.03), D - 0.01, OPEN / 2), (0.06, 0.06, OPEN), timber)
        for z in (0.06, 0.8, OPEN - 0.04):
            box(f"leaf_rail_{k}_{z}", (cx, D - 0.01, z), (lw, 0.06, 0.07), timber)
        for i in range(1, 4):
            box(f"lat_v_{k}_{i}", (cx - lw / 2 + 0.03 + (lw - 0.06) * i / 4, D, 1.5), (0.02, 0.03, 1.36), timber)
        for i in range(1, 8):
            box(f"lat_h_{k}_{i}", (cx, D, 0.82 + 1.36 * i / 8), (lw - 0.06, 0.03, 0.02), timber)
    # connected: the membrane (camera-only; its glow is a post effect)
    mem = tag(box("membrane", (2.2, D, OPEN / 2), (OPEN, 0.01, OPEN), flat("membrane_m", "#FFFFFF", emit="#FFF6E2", strength=2.5)), "glow")
    mem.visible_diffuse = mem.visible_glossy = mem.visible_volume_scatter = mem.visible_shadow = mem.visible_transmission = False
    # plaques (匾): dark indigo-ink ground, light characters
    for x, t in ((-2.2, "H-1"), (2.2, "H-2")):
        tag(box(f"plaque_{t}", (x, D - 0.03, 2.68), (0.74, 0.04, 0.36), flat("plaque_m", "#262A30", rough=0.6)), "solid_dark")
        tag(text(f"plaque_t_{t}", t, (x, D - 0.06, 2.67), 0.27, flat("plaque_t_m", "#E9DDB8", rough=0.6), rot=(math.pi / 2, 0, 0),
                 font=song, extrude=0.004), "solid_light")
    # EXIT: a vermilion seal (出口, characters left as bare silk) with a small EXIT beneath, between the doors
    tag(box("seal", (0, D - 0.03, 1.6), (0.62, 0.03, 0.62), verm), "accent")
    for i, ch in enumerate("出口"):
        tag(text(f"seal_t{i}", ch, (0, D - 0.05, 1.745 - i * 0.29), 0.26, flat("silk_m", "#EFE6CF"), rot=(math.pi / 2, 0, 0),
                 font=song, extrude=0.003), "silk")
    tag(text("seal_exit", "EXIT →", (0, D - 0.04, 1.13), 0.15, flat("ink_m", "#2A2520"), rot=(math.pi / 2, 0, 0),
             font=bpy.data.fonts.load("/Library/Fonts/Arial Unicode.ttf")), "solid_dark")

    # --- floor sensor: bronze disc, vermilion seal ring
    cyl("sensor_base", (SENSOR[0], SENSOR[1], 0.006), 0.32, 0.012, flat("bronze", "#5B5245", rough=0.5, metal=0.4), verts=64)
    tag(cyl("sensor_ring", (SENSOR[0], SENSOR[1], 0.013), 0.25, 0.004, verm, verts=64), "accent")
    cyl("sensor_eye", (SENSOR[0], SENSOR[1], 0.016), 0.17, 0.004, flat("eye", "#EDE4CC", rough=0.4), verts=64)
    tag(cyl("sensor_dot", (SENSOR[0], SENSOR[1], 0.019), 0.06, 0.004, verm, verts=32), "accent")

    # --- FOLD: a six-leaf folding screen (屏风) along the west wall, painted blue-green, two leaves folded shut
    screen_img = painted_landscape("screen_paint", 1024, 384)
    leaf_w, leaf_h = 0.82, 2.1
    x, y, ang = -3.6, 3.4, math.radians(30)
    for k in range(6):
        a = ang if k % 2 == 0 else -ang
        if k >= 4:
            a = math.radians(78) * (1 if k % 2 == 0 else -1)  # the last two leaves nearly folded
        dx, dy = leaf_w * math.sin(a), leaf_w * math.cos(a)
        cxk, cyk = x + dx / 2, y + dy / 2
        leaf = box(f"screen_leaf_{k}", (cxk, cyk, 0.12 + leaf_h / 2), (0.03, leaf_w, leaf_h), screen_mat(screen_img, k, 6, size=(leaf_w, leaf_h)))
        leaf.rotation_euler = (0, 0, -a)
        frm = box(f"screen_frame_{k}", (cxk, cyk, 0.12 + leaf_h / 2), (0.05, leaf_w + 0.06, leaf_h + 0.06), timber)
        frm.rotation_euler = (0, 0, -a)
        frm.scale = (0.6, 1, 1)
        tag(frm, "timber")
        for s in (-1, 1):
            foot = box(f"screen_foot_{k}_{s}", (cxk, cyk, 0.06), (0.16, 0.06, 0.12), timber)
            foot.rotation_euler = (0, 0, -a)
        x, y = x + dx, y + dy

    # --- a low table with an unrolled handscroll (the chapter's own image)
    box("table", (0.2, 1.7, 0.36), (2.6, 0.6, 0.05), timber_lt)
    for sx_ in (-1, 1):
        box(f"table_leg_{sx_}", (0.2 + sx_ * 1.2, 1.7, 0.17), (0.08, 0.5, 0.34), timber)
    scroll_img = painted_landscape("scroll_paint", 1024, 160, seed=9)
    sm = screen_mat(scroll_img, 0, 1, size=(2.2, 0.32), flat_xy=True)
    box("scroll", (0.2, 1.7, 0.389), (2.2, 0.32, 0.004), sm).rotation_euler = (0, 0, 0)
    for sx_ in (-1, 1):
        cyl(f"roller_{sx_}", (0.2 + sx_ * 1.12, 1.7, 0.41), 0.035, 0.4, timber, rot=(math.pi / 2, 0, 0), verts=16)
    return song


def painted_landscape(name, w, h, seed=4):
    """A small blue-green landscape image (layered peaks, mist bands) for the screen leaves and the scroll."""
    rnd = random.Random(seed)
    import numpy as np
    xs = np.linspace(0, 1, w)
    img = np.zeros((h, w, 4))
    img[..., :3] = np.array(hexc("#E9DDBE")[:3])
    img[..., 3] = 1
    layers = [("#9DB08A", 0.62, 0.18), ("#4F9278", 0.48, 0.3), ("#2F6E8C", 0.34, 0.38)]
    rows = np.linspace(1, 0, h)[:, None]
    for col, base, amp in layers:
        prof = np.full(w, base)
        for _ in range(7):
            c, s_, a_ = rnd.random(), rnd.uniform(0.03, 0.09), rnd.uniform(0.3, 1.0) * amp
            prof = np.maximum(prof, base + a_ * np.exp(-((xs - c) / s_) ** 2) ** 0.6)
        mask = rows < prof[None, :]
        fade = np.clip((prof[None, :] - rows) / 0.25, 0, 1)
        c3 = np.array(hexc(col)[:3])
        img[..., :3] = np.where(mask[..., None], img[..., :3] * (1 - 0.85 * fade[..., None]) + c3 * 0.85 * fade[..., None],
                                img[..., :3])
        mist = np.abs(rows - (base + 0.02)) < 0.035
        img[..., :3] = np.where(mist[..., None], np.array(hexc("#E9DDBE")[:3]), img[..., :3])
    im = bpy.data.images.new(name, w, h)
    im.pixels = img[::-1].ravel().tolist()  # Blender images are bottom-up
    return im


def screen_mat(img, k, n, size=(0.82, 2.1), flat_xy=False):
    """Leaf k of n shows its slice of the painting: object coords (leaf box: y across, z up; flat scroll: x, y)."""
    m, nt, b = cc.principled(f"{img.name}_{k}")
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["Object"], sep.inputs[0])
    comb = nt.nodes.new("ShaderNodeCombineXYZ")
    for axis, out, scale, offset in ((("X" if flat_xy else "Y"), "X", 1 / (size[0] * n), (k + 0.5) / n),
                                     (("Y" if flat_xy else "Z"), "Y", 1 / size[1], 0.5)):
        ma = nt.nodes.new("ShaderNodeMath")
        ma.operation = "MULTIPLY_ADD"
        ma.inputs[1].default_value = scale
        ma.inputs[2].default_value = offset
        nt.links.new(sep.outputs[axis], ma.inputs[0])
        nt.links.new(ma.outputs[0], comb.inputs[out])
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = img
    t.extension = "EXTEND"
    nt.links.new(comb.outputs[0], t.inputs["Vector"])
    nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.95
    return m


def light():
    w = bpy.context.scene.world
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = hexc("#EDE6D6")
    bg.inputs["Strength"].default_value = 1.6
    cc.sun(SUN_ELEV, SUN_AZIM, 5.0, "#FFF2D8")
    cc.haze(0.03)
    tag(bpy.data.objects["haze"], beauty_only=True)
    l = bpy.data.lights.new("fill", "AREA")
    l.energy, l.shape, l.size, l.size_y = 120, "RECTANGLE", 7.0, 9.0
    cc.link(bpy.data.objects.new("fill", l)).location = (0, D / 2, H - 0.2)


def main():
    cc.PREVIEW = PREVIEW
    cc.reset()
    build()
    landscape()
    light()
    if SHOT == 1:
        cc.camera((-1.0, 0.4, 1.65), (1.6, 9.6, 1.5), lens=17)
    else:
        cc.camera((0.0, 5.0, 1.65), (0.0, 10.0, 1.8), lens=17.5)
    full, half = (1920, 1080), (960, 540)
    spp = 32 if PREVIEW else 160
    sp.render_beam(f"{PREFIX}_light.png", half, spp, surface=(0.8, 0.8, 0.8))
    bpy.data.objects["haze"].hide_render = True
    sp.render_png(f"{PREFIX}_beauty.png", half, spp, True)
    sp.render_passes(PREFIX, full, kinds=("normal", "depth", "id", "cls", "albedo"))


main()
