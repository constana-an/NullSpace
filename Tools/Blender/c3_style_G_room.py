"""Chapter 3 art direction CONCEPT, round 4 — shared room + render passes for directions G (ligne claire comic) and
H (cyanotype blueprint). Concept renders only, not the Unity pipeline.

Both directions are drawn entirely in image post (Tools/Blender/c3_style_G_post.py / c3_style_H_post.py) from cheap
buffers this module renders — exactly the buffers a URP renderer feature would have:
  _albedo  flat material colour (unlit)            -> URP: GBuffer0 / an unlit colour target
  _normal  camera-space normals                     -> _CameraNormalsTexture
  _depth   view depth                               -> _CameraDepthTexture
  _id      per-object random colour                 -> an object-id / stencil target
  _cls     semantic class colour (doors, plates...) -> stencil bits
  _light   direct light only, R = interior key lamp, G = sun (both with hard shadows)
                                                    -> main-light shadow map + one additional light
  _shaft   visible mask of the sun-shaft volume      -> a hand-placed beam mesh drawn into its own target
plus <prefix>_scene.json (camera + scene anchors) so the post can project 3D annotations (dimension lines, rays).

Room (same as A–F): interior 8 x 10 x 4 m, North wall doors 2.2 m square at x = -2.2 (H-1, sealed, red frame) and
x = +2.2 (H-2, connected, light membrane), plates H-1 / H-2, EXIT board, floor sensor under a ceiling skylight that
throws a single sun shaft onto it, West window to the outside. Deep forms only above 3 m (beams, pendant lamp) or
outside; wall relief below 3 m <= 2 cm.
"""
import json
import math
import os
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import concept_common as cc  # noqa: E402
import c3_style_passes as sp  # noqa: E402
from concept_common import box, cyl, flat, text  # noqa: E402
import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

W, D, H, OPEN, T = cc.W, cc.D, cc.H, cc.OPEN, cc.T
FONT = "/Library/Fonts/Arial Unicode.ttf"
SCRATCH = "/private/tmp/claude-501/-Users-shijiean-Dev-NullSpace/ec6a3163-28a5-41f0-9022-fc5073cfe0f2/scratchpad"

SENSOR = (-0.1, 8.55)
SUN = Vector((-0.16, -0.2, -1.0)).normalized()   # direction the sunlight travels (from the north-east, high)
SKY_HALF = 0.5                                     # skylight is 1.0 x 1.0 m
WINDOW = (3.4, 6.2, 0.9, 2.5)                      # West wall window: y0, y1, z0, z1
LAMP = (2.0, 8.6, 3.22)

# semantic classes (rgb in {0, .5, 1}); see c3_style_passes.CLS — replaced at runtime for this module only
CLS = {
    "accent": (1, 0, 0),      # H-1 reconfigurable frame
    "glow": (1, 1, 0),        # H-2 membrane
    "plate": (0, 1, 0),       # name plates, EXIT board
    "letter": (0, 0, 1),      # lettering on plates / EXIT
    "cut": (1, 0, 1),         # wall thickness seen in door / window reveals (section cut)
    "seal": (0, 1, 1),        # H-1 sealed leaf
    "sensor": (0.5, 0, 0),    # floor light sensor
    "ext": (0, 0.5, 0),       # outside the room
    "floor": (0, 0, 0.5),     # floor tiles
    "ceil": (0.5, 0.5, 0),    # ceiling + beams
    "prop": (0.5, 0, 0.5),    # crates, bench, plant, lamp
}


def skylight_center():
    t = H / -SUN.z
    return SENSOR[0] - SUN.x * t, SENSOR[1] - SUN.y * t


def cut(target, cutter):
    cutter.hide_render = True
    cutter.hide_viewport = True
    mod = target.modifiers.new("cut", "BOOLEAN")
    mod.operation = "DIFFERENCE"
    mod.solver = "EXACT"
    mod.object = cutter


def cutter_box(name, center, size):
    return box(name, center, size, flat("cutter", "#000000"))


def tag(ob, cls):
    if cls:
        ob["cls"] = cls
    return ob


def hull(name, pts, material):
    bm = bmesh.new()
    for p in pts:
        bm.verts.new(p)
    bmesh.ops.convex_hull(bm, input=bm.verts)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = cc.link(bpy.data.objects.new(name, me))
    ob.data.materials.append(material)
    return ob


def prism(name, poly, z0, z1, material):
    """Vertical extrusion of a 2D polygon (x, y) between z0 and z1 (convex or not)."""
    bm = bmesh.new()
    lo = [bm.verts.new((x, y, z0)) for x, y in poly]
    hi = [bm.verts.new((x, y, z1)) for x, y in poly]
    bm.faces.new(lo[::-1])
    bm.faces.new(hi)
    n = len(poly)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = cc.link(bpy.data.objects.new(name, me))
    ob.data.materials.append(material)
    return ob


# ------------------------------------------------------------------------------------------------ scene

def build(P, font):
    """P = palette dict (hex colours) from the direction script."""
    m = {k: flat(f"m_{k}", v, rough=0.8) for k, v in P.items() if k not in ("membrane",)}
    m["membrane"] = flat("m_membrane", P["membrane"], emit=P["membrane"], strength=3.0)

    # floor: 1 m checker tiles (separate objects -> tile joints become lines)
    box("floor_slab", (0, D / 2, -0.15), (W + 2 * T, D + 2 * T, 0.28), m["floor_a"])
    for i in range(int(W)):
        for j in range(int(D)):
            mat = m["floor_a"] if (i + j) % 2 == 0 else m["floor_b"]
            tag(box(f"tile_{i}_{j}", (-W / 2 + i + 0.5, j + 0.5, -0.005), (1.0, 1.0, 0.01), mat), "floor")

    # ceiling with the skylight, beams below it (3.65–4.0 m)
    sx, sy = skylight_center()
    ceil = tag(box("ceiling", (0, D / 2, H + T / 2), (W + 2 * T, D + 2 * T, T), m["ceiling"]), "ceil")
    cut(ceil, cutter_box("sky_cut", (sx, sy, H + T / 2), (2 * SKY_HALF, 2 * SKY_HALF, 1.0)))
    for y in (1.8, 4.0, 6.1, 8.2):
        tag(box(f"beam_{y}", (0, y, H - 0.17), (W, 0.24, 0.34), m["beam"]), "ceil")
    # skylight lining (reveal through the slab) = section cut
    for (cx, cy, w, d) in ((sx, sy - SKY_HALF - 0.01, 2 * SKY_HALF, 0.02), (sx, sy + SKY_HALF + 0.01, 2 * SKY_HALF, 0.02),
                           (sx - SKY_HALF - 0.01, sy, 0.02, 2 * SKY_HALF), (sx + SKY_HALF + 0.01, sy, 0.02, 2 * SKY_HALF)):
        tag(box(f"sky_rev_{cx:.2f}_{cy:.2f}", (cx, cy, H + T / 2), (w, d, T), m["cut"]), "cut")

    # walls (single objects with boolean holes, so no seams)
    north = box("wall_N", (0, D + T / 2, H / 2), (W + 2 * T, T, H), m["wall_n"])
    south = box("wall_S", (0, -T / 2, H / 2), (W + 2 * T, T, H), m["wall_n"])
    west = box("wall_W", (-W / 2 - T / 2, D / 2, H / 2), (T, D, H), m["wall_side"])
    east = box("wall_E", (W / 2 + T / 2, D / 2, H / 2), (T, D, H), m["wall_side"])
    for x in (-2.2, 2.2):
        cut(north, cutter_box(f"door_cut{x}", (x, D + T / 2, OPEN / 2), (OPEN, T * 3, OPEN)))
    y0, y1, z0, z1 = WINDOW
    cut(west, cutter_box("win_cut", (-W / 2 - T / 2, (y0 + y1) / 2, (z0 + z1) / 2), (T * 3, y1 - y0, z1 - z0)))
    _ = south, east

    # painted dado band (flat paint, 3 mm) on all walls, 0–0.9 m, interrupted by the doors
    dz = 0.9
    tag(box("dado_W1", (-W / 2 + 0.0015, D / 2, dz / 2), (0.003, D, dz), m["dado"]), None)
    box("dado_E", (W / 2 - 0.0015, D / 2, dz / 2), (0.003, D, dz), m["dado"])
    for xa, xb in ((-W / 2, -3.3 - 0.15), (-1.1 + 0.15, 1.1 - 0.15), (3.3 + 0.15, W / 2)):
        box(f"dado_N{xa}", ((xa + xb) / 2, D - 0.0015, dz / 2), (xb - xa, 0.003, dz), m["dado"])

    # doors
    fw = 0.15
    for x, name, frame_m, sealed in ((-2.2, "H-1", m["red"], True), (2.2, "H-2", m["frame"], False)):
        cls = "accent" if sealed else None
        for s in (-1, 1):
            o = box(f"jamb_{name}{s}", (x + s * (OPEN / 2 + fw / 2), D - 0.01, (OPEN + fw) / 2), (fw, 0.02, OPEN + fw), frame_m)
            if cls:
                tag(o, cls)
            # reveal lining = the cut wall thickness
            tag(box(f"reveal_{name}{s}", (x + s * (OPEN / 2 - 0.01), D + T / 2, OPEN / 2), (0.02, T, OPEN), m["cut"]), "cut")
        o = box(f"head_{name}", (x, D - 0.01, OPEN + fw / 2), (OPEN + 2 * fw, 0.02, fw), frame_m)
        if cls:
            tag(o, cls)
        tag(box(f"soffit_{name}", (x, D + T / 2, OPEN - 0.01), (OPEN, T, 0.02), m["cut"]), "cut")
        # name plate + letters
        pz = 2.68
        tag(box(f"plate_{name}", (x, D - 0.01, pz), (0.86, 0.02, 0.4), m["plate"]), "plate")
        tag(text(f"plate_t_{name}", name, (x, D - 0.022, pz - 0.005), 0.27, m["letter"], rot=(math.pi / 2, 0, 0),
                 font=font, extrude=0.002), "letter")
        if sealed:
            tag(box(f"leaf_{name}", (x, D + T / 2, OPEN / 2), (OPEN, 0.06, OPEN), m["seal"]), "seal")
            for zz in (0.75, 1.45):   # two recessed seams on the leaf
                tag(box(f"leaf_seam_{zz}", (x, D + T / 2 - 0.031, zz), (OPEN - 0.3, 0.004, 0.03), m["seal_line"]), "seal")
        else:
            mem = tag(box("membrane", (x, D + T / 2, OPEN / 2), (OPEN, 0.01, OPEN), m["membrane"]), "glow")
            mem.visible_diffuse = mem.visible_glossy = mem.visible_shadow = False

    # EXIT marker: painted on the floor in front of H-2 (flat paint), arrow pointing through the door
    tag(box("exit_board", (2.2, 8.95, 0.002), (1.3, 1.1, 0.004), m["exit"]), "plate")
    tag(text("exit_t", "EXIT", (2.2, 8.7, 0.0045), 0.46, m["exit_letter"], rot=(0, 0, 0), font=font, extrude=0.0005), "letter")
    tag(text("exit_arrow", "→", (2.2, 9.2, 0.0045), 0.9, m["exit_letter"], rot=(0, 0, math.pi / 2), font=font,
             extrude=0.0005), "letter")
    # a poster on the West wall (flat, 1 cm): navy frame, sky, ochre sun, mesa
    px0, py, pz = -W / 2 + 0.005, 8.0, 1.75
    box("poster_frame", (px0, py, pz), (0.01, 1.3, 1.0), m["frame"])
    box("poster_sky", (px0 + 0.006, py, pz + 0.08), (0.004, 1.16, 0.72), m["wall_side"])
    box("poster_ground", (px0 + 0.006, py, pz - 0.36), (0.004, 1.16, 0.14), m["mesa_cap"])
    cyl("poster_sun", (px0 + 0.009, py + 0.25, pz + 0.18), 0.17, 0.004, m["sensor_ring"], rot=(0, math.pi / 2, 0), verts=40)
    box("poster_mesa", (px0 + 0.01, py - 0.2, pz - 0.15), (0.004, 0.5, 0.3), m["mesa"])

    # West window: frame + cross mullion (the opening's own reveals are 'cut')
    tag(box("win_sill", (-W / 2 - T / 2, (y0 + y1) / 2, z0 + 0.01), (T, y1 - y0, 0.02), m["cut"]), "cut")
    tag(box("win_head", (-W / 2 - T / 2, (y0 + y1) / 2, z1 - 0.01), (T, y1 - y0, 0.02), m["cut"]), "cut")
    for yy in (y0 + 0.01, y1 - 0.01):
        tag(box(f"win_rev_{yy}", (-W / 2 - T / 2, yy, (z0 + z1) / 2), (T, 0.02, z1 - z0), m["cut"]), "cut")
    box("win_mull_v", (-W / 2 - T / 2, (y0 + y1) / 2, (z0 + z1) / 2), (0.06, 0.06, z1 - z0), m["frame"])
    box("win_mull_h", (-W / 2 - T / 2, (y0 + y1) / 2, z0 + (z1 - z0) * 0.62), (0.06, y1 - y0, 0.06), m["frame"])
    for (cy, cz, sy_, sz_) in (((y0 + y1) / 2, z0 - 0.06, y1 - y0 + 0.2, 0.12),
                               ((y0 + y1) / 2, z1 + 0.06, y1 - y0 + 0.2, 0.12),
                               (y0 - 0.06, (z0 + z1) / 2, 0.12, z1 - z0),
                               (y1 + 0.06, (z0 + z1) / 2, 0.12, z1 - z0)):
        box(f"win_trim_{cy:.2f}_{cz:.2f}", (-W / 2 + 0.01, cy, cz), (0.02, sy_, sz_), m["frame"])

    # floor light sensor (flush, 1 cm)
    sx0, sy0 = SENSOR
    tag(cyl("sensor_base", (sx0, sy0, 0.004), 0.42, 0.008, m["sensor_base"], verts=64), "sensor")
    tag(cyl("sensor_ring", (sx0, sy0, 0.009), 0.32, 0.004, m["sensor_ring"], verts=64), "sensor")
    tag(cyl("sensor_eye", (sx0, sy0, 0.012), 0.17, 0.004, m["sensor_eye"], verts=64), "sensor")

    # props: crates (box puzzle), a bench under the window, a potted plant, a pendant lamp above 3 m
    for i, (x, y, z, s) in enumerate(((3.2, 5.7, 0.4, 0.8), (3.25, 6.6, 0.35, 0.7), (3.15, 5.85, 1.15, 0.7))):
        tag(box(f"crate_{i}", (x, y, z), (s, s, s), m["crate"]), "prop")
        tag(box(f"crate_band_{i}", (x, y, z), (s + 0.012, s + 0.012, 0.08), m["crate_band"]), "prop")
        tag(box(f"crate_band_v{i}", (x, y, z), (s + 0.014, 0.08, s + 0.014), m["crate_band"]), "prop")
    tag(box("bench", (-3.55, 4.8, 0.45), (0.45, 2.2, 0.08), m["bench"]), "prop")
    for yy in (3.9, 5.7):
        tag(box(f"bench_leg_{yy}", (-3.55, yy, 0.21), (0.38, 0.08, 0.42), m["bench_leg"]), "prop")
    tag(cyl("pot", (3.2, 8.6, 0.3), 0.3, 0.6, m["pot"], verts=40), "prop")
    for k, (dx, dy, dz, r) in enumerate(((0, 0, 0.95, 0.42), (0.22, 0.1, 1.3, 0.3), (-0.2, -0.12, 1.25, 0.28))):
        bpy.ops.mesh.primitive_uv_sphere_add(radius=r, location=(3.2 + dx, 8.6 + dy, dz), segments=40, ring_count=20)
        ob = bpy.context.active_object
        ob.name = f"leaf_ball_{k}"
        bpy.ops.object.shade_smooth()
        ob.data.materials.append(m["leaves"])
        tag(ob, "prop")
    lx, ly, lz = LAMP
    tag(cyl("lamp_cord", (lx, ly, (H + lz + 0.25) / 2), 0.01, H - lz - 0.25, m["frame"], verts=8), "prop")
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=False, segments=40, radius1=0.3, radius2=0.07, depth=0.24)
    me = bpy.data.meshes.new("lamp_shade")
    bm.to_mesh(me)
    bm.free()
    shade = cc.link(bpy.data.objects.new("lamp_shade", me))
    shade.location = (lx, ly, lz + 0.14)
    shade.data.materials.append(m["lamp"])
    tag(shade, "prop")

    # sun-shaft volume (only used for the _shaft mask)
    pts = []
    for ox in (-SKY_HALF, SKY_HALF):
        for oy in (-SKY_HALF, SKY_HALF):
            top = Vector((sx + ox, sy + oy, H))
            pts += [tuple(top), tuple(top + SUN * (H / -SUN.z))]
    shaft = hull("shaft", pts, flat("shaft_m", "#FFFFFF"))
    shaft["beauty_only"] = True

    # outside: sand flats and mesas (west, seen through the window), lit by the sun only
    tag(box("ground", (-300, D / 2, -0.3), (600, 800, 0.4), m["sand"]), "ext")
    tag(box("ground_E", (40, D / 2, -0.3), (80, 120, 0.4), m["sand"]), "ext")
    mesas = [
        # (cx, cy, rx, ry, height, base material key, cap key)
        (-34, 1.0, 5.0, 3.5, 4.2, "mesa", "mesa_cap"),
        (-52, 11.0, 8.0, 4.0, 7.5, "mesa", "mesa_cap"),
        (-28, 13.5, 2.0, 1.6, 3.0, "mesa_b", "mesa_cap"),
        (-110, -8.0, 16.0, 7.0, 13.0, "mesa_far", "mesa_far"),
        (-120, 26.0, 20.0, 7.0, 9.0, "mesa_far", "mesa_far"),
        (-20, 5.6, 1.1, 0.9, 1.2, "mesa_b", "mesa_cap"),
    ]
    for k, (cx, cy, rx, ry, hh, mb, mc) in enumerate(mesas):
        n = 9
        poly = []
        for i in range(n):
            a = 2 * math.pi * i / n + 0.3 * k
            rr = 1.0 + 0.18 * math.sin(3.1 * i + k)
            poly.append((cx + rx * rr * math.cos(a), cy + ry * rr * math.sin(a)))
        tag(prism(f"mesa_{k}", poly, -0.1, hh * 0.82, m[mb]), "ext")
        # a cap ledge, slightly wider (Moebius-like stepped buttes)
        cap = [(cx + (x - cx) * 0.86, cy + (y - cy) * 0.86) for x, y in poly]
        tag(prism(f"mesa_cap_{k}", cap, hh * 0.82, hh, m[mc]), "ext")
    # an odd thin spire, far
    tag(prism("spire", [(-44 + 0.5 * math.cos(a), -3 + 0.5 * math.sin(a)) for a in [i * math.pi / 3 for i in range(6)]],
              0, 9, m["mesa_b"]), "ext")


def lights():
    """Interior key lamp (red channel of _light) + the sun (green channel). Direct light only."""
    pl = bpy.data.lights.new("Key", "POINT")
    pl.energy = 900
    pl.shadow_soft_size = 0.02
    pl.color = (1, 0, 0)
    cc.link(bpy.data.objects.new("Key", pl)).location = LAMP
    s = bpy.data.lights.new("Sun", "SUN")
    s.energy = 6.0
    s.color = (0, 1, 0)
    s.angle = math.radians(0.2)
    ob = cc.link(bpy.data.objects.new("Sun", s))
    ob.rotation_euler = SUN.to_track_quat("-Z", "Y").to_euler()


def render_light(path, res, samples):
    sc = bpy.context.scene
    white = bpy.data.materials.new("light_white")
    white.use_nodes = True
    b = white.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (0.8, 0.8, 0.8, 1)
    b.inputs["Roughness"].default_value = 1.0
    saved = {}
    hidden = []
    for ob in sc.objects:
        if ob.type not in {"MESH", "CURVE", "FONT"}:
            continue
        if ob.get("beauty_only") or ob.get("cls") == "glow":
            if not ob.hide_render:
                hidden.append(ob)
                ob.hide_render = True
            continue
        saved[ob.name] = [s.material for s in ob.material_slots]
        for s in ob.material_slots:
            s.material = white
    bg = sc.world.node_tree.nodes["Background"]
    ws = bg.inputs["Strength"].default_value
    bg.inputs["Strength"].default_value = 0.0
    mb = sc.cycles.max_bounces
    sc.cycles.max_bounces = 0
    try:
        sp.render_png(path, res, samples, False, view="Standard")
    finally:
        sc.cycles.max_bounces = mb
        bg.inputs["Strength"].default_value = ws
        for ob in hidden:
            ob.hide_render = False
        for name, mats in saved.items():
            for s, mm in zip(bpy.data.objects[name].material_slots, mats):
                s.material = mm


def render_shaft(path, res):
    sc = bpy.context.scene
    blk = sp._const_mat("shaft_black", (0, 0, 0))
    wht = sp._const_mat("shaft_white", (1, 1, 1))
    saved = {}
    for ob in sc.objects:
        if ob.type not in {"MESH", "CURVE", "FONT"} or ob.hide_render:
            continue
        saved[ob.name] = [s.material for s in ob.material_slots]
        for s in ob.material_slots:
            s.material = blk
    shaft = bpy.data.objects["shaft"]
    for s in shaft.material_slots:
        s.material = wht
    bg = sc.world.node_tree.nodes["Background"]
    ws = bg.inputs["Strength"].default_value
    bg.inputs["Strength"].default_value = 0.0
    old = (sc.cycles.max_bounces, sc.cycles.filter_width, sc.cycles.device)
    sc.cycles.device = "CPU"
    sc.cycles.max_bounces = 0
    sc.cycles.filter_width = 0.01
    try:
        sp.render_png(path, res, 1, False, view="Standard")
    finally:
        sc.cycles.max_bounces, sc.cycles.filter_width, sc.cycles.device = old
        bg.inputs["Strength"].default_value = ws
        for name, mats in saved.items():
            for s, mm in zip(bpy.data.objects[name].material_slots, mats):
                s.material = mm


def export_scene(path, res):
    sc = bpy.context.scene
    bpy.context.view_layer.update()   # matrix_world is stale right after setting location / rotation
    cam = sc.camera
    mw = cam.matrix_world
    sx, sy = skylight_center()
    data = {
        "res": list(res),
        "cam_loc": list(mw.translation),
        "cam_rot": [list(r) for r in mw.to_3x3()],
        "lens": cam.data.lens, "sensor_width": cam.data.sensor_width,
        "W": W, "D": D, "H": H, "OPEN": OPEN, "T": T,
        "sensor": list(SENSOR), "sun": list(SUN), "skylight": [sx, sy, SKY_HALF], "window": list(WINDOW),
        "lamp": list(LAMP),
    }
    with open(path, "w") as f:
        json.dump(data, f, indent=1)


SHOTS = {
    1: ((1.9, 0.6, 1.65), (-0.7, 9.0, 1.7), 16),
    2: ((0.0, 5.0, 1.65), (0.0, 10.0, 2.05), 17),
}


def run(style, palette, post_script):
    argv = sys.argv[sys.argv.index("--") + 1:]
    shot, out = int(argv[0]), os.path.abspath(argv[1])
    preview = "--preview" in argv
    cc.PREVIEW = preview
    sp.CLS.clear()
    sp.CLS.update(CLS)
    sc = cc.reset()
    font = bpy.data.fonts.load(FONT) if os.path.exists(FONT) else None
    build(palette, font)
    lights()
    loc, at, lens = SHOTS[shot]
    cc.camera(loc, at, lens=lens)
    res = (1920, 1080) if preview else (3840, 2160)   # passes at 2x the output, the post downsamples (anti-aliasing)
    d = os.path.join(SCRATCH, style)
    os.makedirs(d, exist_ok=True)
    prefix = os.path.join(d, f"shot{shot}{'_pv' if preview else ''}")
    export_scene(f"{prefix}_scene.json", res)
    if "--post-only" not in argv:
        render_light(f"{prefix}_light.png", res, 24 if preview else 48)
        render_shaft(f"{prefix}_shaft.png", res)
        sp.render_passes(prefix, res, kinds=("normal", "depth", "id", "cls", "albedo"))
    os.makedirs(os.path.dirname(out), exist_ok=True)
    r = subprocess.run(["python3", post_script, prefix, out] + (["--preview"] if preview else []))
    if r.returncode != 0:
        raise SystemExit(f"post failed: {r.returncode}")
