"""Blender room compiler v1 (chapter-3 paper rooms): level JSON + roomId -> baked room for Unity.

  Blender -b --factory-startup -P Tools/Blender/hero/compile_room.py -- <level.json> <roomId> [--res auto|N]
        [--density 24] [--samples 128]
        [--frame-samples N (default 4 x samples)] [--out <dir>]   (default Assets/_Project/Art/Compiled/<levelId>/<roomId>; use a scratch dir for tests)

Supported rooms (v3, layout.load raises otherwise): non-rotating, 3.5-8 m high, sides 4-16 m (any x by z), wall doors on
any wall (fixed = charcoal frame, reconfigurable = orange band, fold / cut = plain paper reveal), any number of wall
windows, floor and ceiling hatches. A room with a ceiling hatch, or with another room in the vault space above it,
gets a flat paper ceiling lit by a soft lantern instead of the vault and skylight. A rotatable room (cube) compiles
closed and is baked with its lantern only (no sun / sky / exterior), so the bake stays right as the shell turns.

Writes Assets/_Project/Art/Compiled/<levelId>/<roomId>/ :
  Room.fbx       objects "Shell" + "DoorFrame_<socketId>_Baked" (room-local, metres); UV0 = lightmap atlas;
                 vertex colour (sRGB) = per-face paper albedo (tone)
  Light.exr      lighting only (diffuse direct + indirect, no albedo), linear half float
  manifest.json  hash = sha256(level JSON (LF) + roomId + STYLE_VERSION + script version), stats
Shown in Unity by SHD_PaperCompiled: light x vertex albedo x shared tileable fibre (TEX_PaperFibre).
Collision is never here: LevelGameplayBuilder owns it. Membranes, box, tray, EXIT, lamps stay real-time.
"""
import hashlib
import json
import math
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "../../.."))
sys.path.insert(0, HERE)

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

STYLE_VERSION = "paper-compiled-1"   # = CompiledPaperStyle.StyleVersion

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    LEVEL_JSON, ROOM_ID = os.path.abspath(argv[0]), argv[1]
    # --res N fixes the lightmap size; --res auto (default) picks the smallest of AUTO_SIZES that gives the base
    # surfaces at least --density texels per metre (user decision 2026-11-11: one chapter must not cost 450 MB)
    RES_ARG = argv[argv.index("--res") + 1] if "--res" in argv else "auto"
    RES = 0 if RES_ARG == "auto" else int(RES_ARG)
    DENSITY = float(argv[argv.index("--density") + 1]) if "--density" in argv else 10.0
    # samples: given, or (default) scaled so every atlas size costs the same as 2048 x 128 samples. A small atlas
    # baked with few samples shows the noise as big blotches (one texel covers more paper); 512 x 2048 samples is
    # cleaner than 2048 x 128 (step 3 comparison, Screenshots/c3_paper/res, 2026-11-11)
    SAMPLES = int(argv[argv.index("--samples") + 1]) if "--samples" in argv else 0
    OUT = os.path.abspath(argv[argv.index("--out") + 1]) if "--out" in argv else None
    FRAME_SAMPLES = int(argv[argv.index("--frame-samples") + 1]) if "--frame-samples" in argv else 0
    SUN_ARG = argv[argv.index("--sun") + 1] if "--sun" in argv else "realtime"
    # shading: bake with the tilted facet normals (the hero look, needs ~50 texels/m); flat: bake with each face's own
    # normal, so the lightmap only holds smooth light; the facet look then comes from the per-face albedo tones and the
    # real-time sun, which still uses the tilted normals exported in the FBX
    BAKE_NORMALS = argv[argv.index("--bake-normals") + 1] if "--bake-normals" in argv else "flat"
    # bake rays leaving a surface count as camera rays in Cycles: without this the world's camera-only sky boost
    # (materials.sky camera_strength) would light the bake ~2x brighter and flatten every fold
    sys.argv = [sys.argv[0], "--", "compile", "/tmp/_unused.png", "--skycam", "0.45"]

import build_hero  # noqa: E402
import layout as L  # noqa: E402


def _lf(path):
    with open(path, "rb") as f:
        return f.read().replace(b"\r\n", b"\n")


def script_version():
    h = hashlib.sha256()
    for name in sorted(n for n in os.listdir(HERE) if n.endswith(".py")):
        h.update(name.encode() + b"\n" + _lf(os.path.join(HERE, name)) + b"\n")
    return h.hexdigest()


def room_hash(level_json, room_id):
    h = hashlib.sha256()
    h.update(_lf(level_json) + b"\n" + room_id.encode() + b"\n" + STYLE_VERSION.encode() + b"\n" +
             script_version().encode())
    return h.hexdigest()


def albedo_hex(mat):
    return mat.get("albedo", "#808080")


# lightmap texel density per object (linear, x the smart-project default): the skylight shaft's fill-lit edges and
# the dark charcoal frames (little denoise help on small dark islands) get more texels; everything else 1
TEXEL = (("SkyShaft", 2.6), ("Frame_", 1.7), ("Reveal_", 1.5), ("HatchRing_", 1.6), ("Band_", 1.25),
         ("BandEdge_", 8.0), ("HatchEdge_", 8.0))   # 3-4 mm white ribbons: below one texel at x1 (baked as dark lines)


AUTO_SIZES = (256, 512, 1024, 2048)
MARGIN_PX = 3.0   # texels of padding between islands, whatever the atlas size (the fill pass extends each island into its gap)


def pack(margin_px, res):
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, margin=margin_px / res)
    bpy.ops.object.mode_set(mode="OBJECT")


def base_density_factor(finals, base_faces):
    """Texels per metre per atlas texel on the base (texel weight 1) faces: sqrt(UV area / world area)."""
    import math
    uv_area = world = 0.0
    for o in finals:
        me, idx = o.data, base_faces.get(o.name, [])
        uv = me.uv_layers.active.data
        s = o.matrix_world.to_scale()
        k = abs(s.x * s.y * s.z) ** (2.0 / 3.0)
        for i in idx:
            p = me.polygons[i]
            pts = [uv[li].uv for li in p.loop_indices]
            a = 0.0
            for j in range(1, len(pts) - 1):
                a += abs((pts[j] - pts[0]).cross(pts[j + 1] - pts[0])) / 2
            uv_area += a
            world += p.area * k
    return math.sqrt(uv_area / world) if world > 0 else 0.0


def flatten_fine_grain():
    """The hero materials' fine paper grain is a ~9 mm bump (materials._grain, Distance 0.002): below the ~7 mm
    lightmap texel it bakes into static speckle (the charcoal / orange "noise" of H3 v2). The bake keeps only the
    60 cm cockle; Unity adds the fibre at screen resolution (SHD_PaperCompiled)."""
    for m in bpy.data.materials:
        if m.node_tree:
            for n in m.node_tree.nodes:
                if n.bl_idname == "ShaderNodeBump" and abs(n.inputs["Distance"].default_value - 0.002) < 1e-6:
                    n.inputs["Strength"].default_value = 0.0


KEEP_THICKNESS = ("Vault", "SkyShaft")


def texel_of(name):
    return next((f for p, f in TEXEL if name.startswith(p)), 1.0)


def soften_skylight_fill():
    """The hero's "SkylightFill" area light (2.4 m disk at a fixed 6.9 m) is baked, and at ~10 texels per metre the fairly
    sharp shadows it throws from the skylight shaft came out as blocky dark patches (Screenshots/c3_paper/rooms/
    rtsun_BA.jpg). Compiled rooms get it as a disk the size of the shaft mouth, at the mouth (shifted with the vault for
    taller rooms; at a fixed 6.9 m it sat inside an 8 m room), same power: same light, much softer shadow edges.
    A flat-ceiling room has no shaft: the light would only sit above the ceiling, cost samples and add noise, so it is
    switched off there."""
    fill = bpy.data.objects.get("SkylightFill")
    if fill is None:
        return
    if L.FLAT_CEILING:
        fill.hide_render = True
        fill.data.energy = 0.0
        return
    sm = min(L.RX, L.RY) / L.ROOM
    fill.data.size = 2.0 * 1.55 * sm * 0.95           # vault ring D (the shaft mouth): half 1.55 m x the room's scale
    fill.location = (0.0, 0.0, 6.45 + L.H_SHIFT - 0.05)


def set_face_normals(finals):
    """Replace every corner's custom (tilted) normal by its face's own normal for the bake; returns what to restore."""
    saved = {}
    for o in finals:
        me = o.data
        saved[o.name] = [tuple(l.normal) for l in me.loops]
        flat = [None] * len(me.loops)
        for p in me.polygons:
            for li in p.loop_indices:
                flat[li] = tuple(p.normal)
        me.normals_split_custom_set(flat)
    return saved


def restore_normals(finals, saved):
    for o in finals:
        if o.name in saved:
            o.data.normals_split_custom_set(saved[o.name])


def dark_world(sc):
    """Black world (no sky light): rotatable cubes are lit by their own lantern only."""
    w = bpy.data.worlds.new("Dark")
    w.use_nodes = True
    bg = w.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.0, 0.0, 0.0, 1.0)
    bg.inputs["Strength"].default_value = 0.0
    sc.world = w


def bake_coverage(sc, finals, res):
    """Find which atlas texels lie on a face via a 1-sample NORMAL bake with margin 0.

    Geometry covered by other faces (e.g. wall slabs under the folded vault, floor under
    the wall feet) receives no light and bakes near-black. In the game, bilinear filtering
    and mipmapping pull those black neighbouring texels into visible edges, showing dark
    streaks and smudges along wall tops and feet. Cycles itself marks all face-covered
    texels with non-zero values so covered black texels and gap bleed can be fixed.
    """
    import numpy as np
    cov_img = bpy.data.images.new("Coverage", res, res, alpha=True, float_buffer=True)
    cov_img.pixels.foreach_set([0.0] * (res * res * 4))

    saved_active = {}
    for o in finals:
        for m in o.data.materials:
            if m and m.node_tree and m.node_tree.nodes.active:
                act = m.node_tree.nodes.active
                if act not in saved_active:
                    saved_active[act] = act.image
                act.image = cov_img

    bpy.ops.object.select_all(action="DESELECT")
    for o in finals:
        o.select_set(True)
    bpy.context.view_layer.objects.active = finals[0]

    prev_samples = sc.cycles.samples
    sc.cycles.samples = 1
    bake = sc.render.bake
    prev_margin, prev_clear = bake.margin, bake.use_clear
    bake.margin = 0
    bake.use_clear = False
    bpy.ops.object.bake(type="NORMAL")
    bake.margin, bake.use_clear = prev_margin, prev_clear
    sc.cycles.samples = prev_samples

    for act, orig_img in saved_active.items():
        act.image = orig_img

    cov = np.empty(res * res * 4, dtype=np.float32)
    cov_img.pixels.foreach_get(cov)
    bpy.data.images.remove(cov_img)

    cov = cov.reshape(res, res, 4)
    return (cov[:, :, :3] != 0).any(axis=-1)


def fill_invalid_texels(img, covered, res, iterations=16):
    """Fill invalid texels from valid neighbours to prevent dark in-game streaks.

    Valid texels are face-covered with luminance >= 2% of median covered luminance.
    Invalid texels (covered black texels and outside-island gaps from the bake margin)
    are repeatedly replaced with the average of their valid 8-neighbours using whole-array
    numpy operations. This removes dark rims and black wedges before saving and denoising.
    """
    import numpy as np

    raw = np.empty(res * res * 4, dtype=np.float32)
    img.pixels.foreach_get(raw)
    arr = raw.reshape(res, res, 4)
    rgb = arr[:, :, :3]

    lum = rgb.mean(axis=-1)
    covered_lum = lum[covered]
    med = float(np.median(covered_lum)) if covered_lum.size > 0 else 0.0
    threshold = 0.02 * med

    valid = covered & (lum >= threshold)
    init_valid = valid.copy()

    shifts = [(-1, -1), (-1, 0), (-1, 1),
              ( 0, -1),          ( 0, 1),
              ( 1, -1), ( 1, 0), ( 1, 1)]

    h, w = res, res
    for _ in range(iterations):
        pad_val = np.pad(valid, ((1, 1), (1, 1)), mode="constant", constant_values=False)
        masked_rgb = np.where(valid[..., None], rgb, 0.0)
        pad_rgb = np.pad(masked_rgb, ((1, 1), (1, 1), (0, 0)), mode="constant", constant_values=0.0)

        count = np.zeros((h, w), dtype=np.int32)
        sum_rgb = np.zeros((h, w, 3), dtype=np.float32)
        for dy, dx in shifts:
            count += pad_val[1 + dy : 1 + dy + h, 1 + dx : 1 + dx + w]
            sum_rgb += pad_rgb[1 + dy : 1 + dy + h, 1 + dx : 1 + dx + w]

        update = (~valid) & (count > 0)
        if not update.any():
            break
        rgb[update] = sum_rgb[update] / count[update, None]
        valid[update] = True

    arr[:, :, :3] = rgb
    img.pixels.foreach_set(arr.ravel())
    img.update()

    total = float(res * res)
    cov_frac = float(covered.sum() / total)
    inv_cov_frac = float((covered & ~init_valid).sum() / total)
    filled_frac = float((valid & ~init_valid).sum() / total)
    left_frac = float((covered & ~valid).sum() / total)

    print(f"FILL covered {cov_frac:.2f} invalid-covered {inv_cov_frac:.2f} "
          f"filled {filled_frac:.2f} left {left_frac:.2f}")

    return dict(covered=round(cov_frac, 2), invalidCovered=round(inv_cov_frac, 2),
                filled=round(filled_frac, 2), left=round(left_frac, 2))


def subtract_sun_direct(sc, finals, res, img, samples, sun_ob):
    """Bake and subtract the sun's direct lighting pass from the diffuse lightmap.

    At ~10 texels per metre, sharp sun shadows bake into blocky smears.
    By subtracting sun direct light, the game can draw sharp real-time sun shadows
    while the lightmap retains sky light, fill lights, and all bounce light.
    """
    import numpy as np

    # Every light except the sun disabled (and restored afterwards)
    saved_lights = []
    for ob in bpy.data.objects:
        if ob.type == "LIGHT" and ob != sun_ob:
            saved_lights.append((ob, ob.hide_render, ob.data.energy))
            ob.hide_render = True
            ob.data.energy = 0.0
    saved_sun_hide = sun_ob.hide_render
    sun_ob.hide_render = False

    # World strength 0 (and restored afterwards)
    saved_world_links = []
    saved_world_strength = 0.0
    bg = sc.world.node_tree.nodes.get("Background") if (sc.world and getattr(sc.world, "node_tree", None)) else None
    if bg:
        saved_world_strength = bg.inputs["Strength"].default_value
        for link in list(sc.world.node_tree.links):
            if link.to_socket == bg.inputs["Strength"]:
                saved_world_links.append((link.from_socket, link.to_socket))
                sc.world.node_tree.links.remove(link)
        bg.inputs["Strength"].default_value = 0.0

    # Second pass bake settings
    bake = sc.render.bake
    prev_direct = bake.use_pass_direct
    prev_indirect = bake.use_pass_indirect
    prev_color = bake.use_pass_color
    prev_margin = bake.margin
    prev_samples = sc.cycles.samples

    bake.use_pass_direct = True
    bake.use_pass_indirect = False
    bake.use_pass_color = False
    bake.margin = 16
    sc.cycles.samples = max(64, samples // 8)

    # Float image for sun direct only
    sun_img = bpy.data.images.new("SunDirect", res, res, alpha=False, float_buffer=True)

    unique_mats = {m for o in finals for m in o.data.materials if m and m.node_tree}
    sun_nodes = []
    for m in unique_mats:
        prev_act = m.node_tree.nodes.active
        n = m.node_tree.nodes.new("ShaderNodeTexImage")
        n.image = sun_img
        m.node_tree.nodes.active = n
        sun_nodes.append((m, n, prev_act))

    bpy.ops.object.select_all(action="DESELECT")
    for o in finals:
        o.select_set(True)
    bpy.context.view_layer.objects.active = finals[0]

    bpy.ops.object.bake(type="DIFFUSE")

    # Light = max(full - sunDirect, 0) per channel
    full = np.empty(res * res * 4, dtype=np.float32)
    sun_dir = np.empty(res * res * 4, dtype=np.float32)
    img.pixels.foreach_get(full)
    sun_img.pixels.foreach_get(sun_dir)

    full_arr = full.reshape(res, res, 4)
    sun_arr = sun_dir.reshape(res, res, 4)

    orig_rgb = full_arr[:, :, :3].copy()
    full_arr[:, :, :3] = np.maximum(orig_rgb - sun_arr[:, :, :3], 0.0)
    removed = orig_rgb - full_arr[:, :, :3]
    subtracted_mean = float(removed.mean())

    img.pixels.foreach_set(full_arr.ravel())
    img.update()

    # Restore materials and clean up sun_img
    for m, n, prev_act in sun_nodes:
        m.node_tree.nodes.remove(n)
        if prev_act:
            m.node_tree.nodes.active = prev_act
    bpy.data.images.remove(sun_img)

    # Restore bake settings, world, and lights
    bake.use_pass_direct = prev_direct
    bake.use_pass_indirect = prev_indirect
    bake.use_pass_color = prev_color
    bake.margin = prev_margin
    sc.cycles.samples = prev_samples

    if bg:
        bg.inputs["Strength"].default_value = saved_world_strength
        for from_sock, to_sock in saved_world_links:
            sc.world.node_tree.links.new(from_sock, to_sock)

    for ob, hr, en in saved_lights:
        ob.hide_render = hr
        ob.data.energy = en
    sun_ob.hide_render = saved_sun_hide

    return subtracted_mean


def main():
    global RES, SAMPLES, FRAME_SAMPLES   # RES and the sample counts are settled once the atlas is packed
    t0 = time.time()
    level, room = L.load(LEVEL_JSON, ROOM_ID)
    out = OUT or os.path.join(ROOT, "Assets/_Project/Art/Compiled", level["levelId"], ROOM_ID)
    os.makedirs(out, exist_ok=True)
    bh = build_hero
    sc = bh.common.reset(False)
    sc.cycles.samples = SAMPLES or 128   # set again once the atlas size is known
    P = bh.materials.palette()
    bh.room_shell.build_floor(P)
    _, ringA = bh.room_shell.build_walls(P)
    bh.vault.build_vault(P, ringA)
    import doors
    import vista
    doors.build(P, "compile")
    for i, W in enumerate(L.WINDOWS):
        vista.window(P, W, i)
    if L.ROTATABLE:
        # closed cube baked in its own space: only its lantern (build_ceiling), no sun / sky / exterior, so the bake
        # is right in every pose the shell turns to
        dark_world(sc)
    else:
        bh.lights(sc)
        soften_skylight_fill()
        # the exterior exists in game (near cubes + panorama): bake with it so the sky is occluded the same way.
        # populate() works in level space; the room is built at its own origin, so shift the exterior by -position
        import vista_compile
        before = set(bpy.data.objects)
        vista_compile.populate(level)
        rp = room["position"]
        shift = Vector((-rp["x"], -rp["z"], -rp["y"]))
        for o in set(bpy.data.objects) - before:
            o.location += shift
    sun_ob = bpy.data.objects.get("Sun")
    sun_mode = "baked" if (SUN_ARG == "baked" or L.ROTATABLE or not sun_ob) else "realtime"
    if sun_ob and sun_ob.type == "LIGHT":
        bpy.context.view_layer.update()
        sun_light = sun_ob.data
        irr = [float(sun_light.energy * c / math.pi) for c in sun_light.color[:3]]
        mat = sun_ob.matrix_world.to_3x3()
        tr = (mat @ Vector((0, 0, -1))).normalized()
        travel = [float(tr.x), float(tr.y), float(tr.z)]
    else:
        irr = [0.0, 0.0, 0.0]
        travel = [0.0, 0.0, 0.0]
    occluders = {o for o in bpy.data.objects if o.type == "MESH" and o.data.name.startswith(("VNear", "VFar"))}

    meshes = [o for o in bpy.data.objects if o.type == "MESH" and o not in occluders]
    plugs = [o for o in meshes if o.name.startswith("BakePlug_")]
    groups = {"Shell": []}
    for d in L.DOORS + L.HATCHES + L.CEILING_HATCHES:
        groups[f"DoorFrame_{d['socket']}_Baked"] = []
    allowed = ("Floor", "Walls", "Vault", "CeilingFlat", "SkyShaft", "Band_", "BandEdge_", "Head_", "Sill_", "Frame_", "Reveal_",
               "WindowSplay", "WinFrame_", "HatchRing_", "HatchEdge_")
    stray = [o.name for o in meshes if o not in plugs and not o.name.startswith(allowed)]
    if stray:
        raise RuntimeError(f"compile_room: unexpected objects in the room build: {stray}")
    for o in meshes:
        if o in plugs:
            continue
        key = "Shell"
        for d in L.DOORS:
            if o.name in (f"Band_{d['id']}", f"BandEdge_{d['id']}") or (
                    o.name.startswith("Frame_") and o.name.endswith("_" + d["id"])):
                key = f"DoorFrame_{d['socket']}_Baked"
        for hc in L.HATCHES + L.CEILING_HATCHES:
            if o.name in (f"HatchRing_{hc['id']}", f"HatchEdge_{hc['id']}"):
                key = f"DoorFrame_{hc['socket']}_Baked"
        groups[key].append(o)
    import bmesh
    finals = []
    for name, objs in groups.items():
        if not objs:
            continue
        for o in objs:
            for m in list(o.modifiers):
                # the vault / shaft keep their paper thickness: the fill light's edge glows in the skylight shaft
                # exist only with the thin shell (H3 v2 item 1: baking the single-sided sheets lost them)
                if m.type == "SOLIDIFY" and not o.name.startswith(KEEP_THICKNESS):
                    o.modifiers.remove(m)
            if o.type == "MESH":   # texel density tag (survives convert / join / the bmesh round trip)
                at = o.data.attributes.new("Texel", "FLOAT", "FACE")
                at.data.foreach_set("value", [texel_of(o.name)] * len(o.data.polygons))
        bpy.ops.object.select_all(action="DESELECT")
        for o in objs:
            o.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]
        bpy.ops.object.convert(target="MESH")
        if len(objs) > 1:
            bpy.ops.object.join()
        ob = bpy.context.active_object
        ob.name = ob.data.name = name
        # the shading normals ARE the design (tilted panels, crisp folds): keep them across the face deletion
        # (a bmesh round trip drops custom normals and the bake would see smooth, averaged normals)
        me0 = ob.data
        key = lambda co, c: (round(co.x, 4), round(co.y, 4), round(co.z, 4), round(c.x, 3), round(c.y, 3), round(c.z, 3))
        keep = {}
        for p in me0.polygons:
            for li in p.loop_indices:
                keep[key(me0.vertices[me0.loops[li].vertex_index].co, p.center)] = me0.corner_normals[li].vector.copy()
        bm = bmesh.new()
        bm.from_mesh(me0)
        def in_hatch(c):   # a hatch's reveal goes below the floor on purpose
            g = L.OPEN / 2 + 0.31
            return any(abs(c.x - hc["cx"]) < g and abs(c.y - hc["cy"]) < g for hc in L.HATCHES)
        hidden = [f for f in bm.faces if (f.normal.z < -0.99 and f.calc_center_median().z < 0.05)
                  or (f.calc_center_median().z < -0.001 and not in_hatch(f.calc_center_median()))]
        bmesh.ops.delete(bm, geom=hidden, context="FACES")
        bm.to_mesh(me0)
        bm.free()
        loops = [None] * len(me0.loops)
        for p in me0.polygons:
            p.use_smooth = True
            for li in p.loop_indices:
                loops[li] = keep.get(key(me0.vertices[me0.loops[li].vertex_index].co, p.center), p.normal)
        me0.normals_split_custom_set([tuple(n) for n in loops])
        # per-corner albedo (sRGB bytes): the tone lives in the vertex colour, not in the lightmap
        me = ob.data
        col = me.color_attributes.new("Albedo", "BYTE_COLOR", "CORNER")
        for p in me.polygons:
            hx = albedo_hex(me.materials[p.material_index]).lstrip("#")
            rgb = [int(hx[i:i + 2], 16) / 255 for i in (0, 2, 4)]
            for li in p.loop_indices:
                col.data[li].color_srgb = (*rgb, 1.0)
        while len(me.uv_layers):
            me.uv_layers.remove(me.uv_layers[0])
        me.uv_layers.new(name="Lightmap")
        finals.append(ob)
    # one atlas for all objects
    bpy.ops.object.select_all(action="DESELECT")
    for o in finals:
        o.select_set(True)
    bpy.context.view_layer.objects.active = finals[0]
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(30), island_margin=0.0, area_weight=1.0,
                             correct_aspect=True, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    base_faces = {}
    for o in finals:   # per-object texel density: scale the tagged islands (pack_islands keeps relative sizes)
        me = o.data
        tex = [1.0] * len(me.polygons)
        if "Texel" in me.attributes:
            me.attributes["Texel"].data.foreach_get("value", tex)
        base_faces[o.name] = [i for i, f in enumerate(tex) if abs(f - 1.0) <= 1e-6]
        uv = me.uv_layers.active.data
        for p, f in zip(me.polygons, tex):
            if f > 0 and abs(f - 1.0) > 1e-6:
                for li in p.loop_indices:
                    uv[li].uv = uv[li].uv * f
        if "Texel" in me.attributes:
            me.attributes.remove(me.attributes["Texel"])
    if RES:
        pack(MARGIN_PX, RES)
    else:   # trial pack at 1024, pick the size, repack with that size's padding
        pack(MARGIN_PX, 1024)
        k = base_density_factor(finals, base_faces)
        RES = next((r for r in AUTO_SIZES if r * k >= DENSITY), AUTO_SIZES[-1])
        if RES != 1024:
            pack(MARGIN_PX, RES)
    density = RES * base_density_factor(finals, base_faces)
    explicit = SAMPLES > 0
    if not explicit:
        SAMPLES = int(min(4096, 128 * (2048 / RES) ** 2))
        if L.FLAT_CEILING or L.ROTATABLE:   # no skylight: lantern / window light only, darker and noisier -> 2x
            SAMPLES = int(min(8192, SAMPLES * 2))
    if FRAME_SAMPLES <= 0:
        FRAME_SAMPLES = SAMPLES * 4 if explicit else SAMPLES
    sc.cycles.samples = SAMPLES
    print(f"ATLAS {RES} density {density:.1f} texels/m (target {DENSITY if not RES_ARG.isdigit() else 'fixed'}), "
          f"samples {SAMPLES} / frames {FRAME_SAMPLES}")
    saved_normals = set_face_normals(finals) if BAKE_NORMALS == "flat" else None
    img = bpy.data.images.new("Light", RES, RES, alpha=False, float_buffer=True)
    for o in finals:
        for m in o.data.materials:
            n = m.node_tree.nodes.new("ShaderNodeTexImage")
            n.image = img
            m.node_tree.nodes.active = n
    tb = time.time()
    flatten_fine_grain()
    sc.cycles.use_adaptive_sampling = False   # adaptive stopping left speckle on the small charcoal islands
    bake = sc.render.bake
    bake.use_pass_direct, bake.use_pass_indirect, bake.use_pass_color = True, True, False
    bake.margin = 16
    bpy.ops.object.bake(type="DIFFUSE")
    # second pass: the door frames (orange bands, charcoal frames, hatch rings) at FRAME_SAMPLES. They are lit mostly
    # by bounce light, and at 1024 spp the denoiser still left blotches on them (H3 v2 "charcoal speckle"); they are
    # a small part of the atlas, so 4x samples costs little. Merged by the pass's coverage (alpha); margin 4 px stays
    # inside the 12 px island gaps, so it never overwrites a neighbouring island.
    frames = [o for o in finals if o.name.startswith("DoorFrame_")]
    if frames and FRAME_SAMPLES > SAMPLES:
        img2 = bpy.data.images.new("LightFrames", RES, RES, alpha=True, float_buffer=True)
        img2.pixels.foreach_set([0.0] * (RES * RES * 4))
        for o in frames:
            for m in o.data.materials:
                n = m.node_tree.nodes.new("ShaderNodeTexImage")
                n.image = img2
                m.node_tree.nodes.active = n
        bpy.ops.object.select_all(action="DESELECT")
        for o in frames:
            o.select_set(True)
        bpy.context.view_layer.objects.active = frames[0]
        sc.cycles.samples = FRAME_SAMPLES
        bake.margin = 4
        bpy.ops.object.bake(type="DIFFUSE")
        import numpy as np
        a = np.empty(RES * RES * 4, dtype=np.float32)
        b = np.empty(RES * RES * 4, dtype=np.float32)
        img.pixels.foreach_get(a)
        img2.pixels.foreach_get(b)
        a, b = a.reshape(-1, 4), b.reshape(-1, 4)
        cover = b[:, 3] > 0.5
        a[cover, :3] = b[cover, :3]
        img.pixels.foreach_set(a.ravel())
        img.update()
        sc.cycles.samples = SAMPLES
    if sun_mode == "realtime" and sun_ob:
        subtracted_mean = subtract_sun_direct(sc, finals, RES, img, SAMPLES, sun_ob)
        print(f"SUN realtime irradiance {irr[0]:.4f} {irr[1]:.4f} {irr[2]:.4f} subtracted mean {subtracted_mean:.4f}")
    elif L.ROTATABLE or not sun_ob:
        print("SUN baked (no sun)")
    else:
        print("SUN baked")
    # invalid texel fill: coverage pass + 8-neighbourhood iterative fill
    covered = bake_coverage(sc, finals, RES)
    fill = fill_invalid_texels(img, covered, RES)
    bake_s = time.time() - tb
    ims = sc.render.image_settings
    ims.file_format, ims.color_depth, ims.exr_codec = "OPEN_EXR", "16", "ZIP"
    img.save_render(os.path.join(out, "Light.exr"), scene=sc)
    # Cycles does not denoise bakes: OpenImageDenoise via the compositor in a separate Blender process
    import subprocess
    light = os.path.join(out, "Light.exr")
    td = time.time()
    subprocess.run([bpy.app.binary_path, "-b", "--factory-startup", "-P", os.path.join(HERE, "tools", "denoise_exr.py"),
                    "--", light, light], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    denoise_s = time.time() - td
    if saved_normals is not None:   # the FBX keeps the tilted facet normals (the real-time sun uses them)
        restore_normals(finals, saved_normals)
    # export (room-local metres; Unity's importer axis fix-up is checked by the Unity side against the sockets)
    bpy.ops.object.select_all(action="DESELECT")
    for o in finals:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, "Room.fbx"), use_selection=True,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", bake_space_transform=True, use_tspace=False,
                             colors_type="SRGB", path_mode="STRIP", use_custom_props=False)
    tris = {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in finals}
    manifest = dict(levelId=level["levelId"], roomId=ROOM_ID, hash=room_hash(LEVEL_JSON, ROOM_ID),
                    styleVersion=STYLE_VERSION, scriptVersion=script_version(), lightmap=RES,
                    texelsPerMetre=round(density, 1), bakeNormals=BAKE_NORMALS, samples=SAMPLES, frameSamples=FRAME_SAMPLES,
                    sun=dict(mode=sun_mode, irradiance=[round(c, 4) for c in irr], travel=[round(c, 4) for c in travel]),
                    fill=fill,
                    bakeSeconds=round(bake_s, 1), denoiseSeconds=round(denoise_s, 1), totalSeconds=round(time.time() - t0, 1),
                    triangles=sum(tris.values()), objects=sorted(tris),
                    size=dict(x=L.RX, z=L.RY), texel=dict(TEXEL),
                    windows=[dict(wall=w["wall"], width=w["w"], v0=w["v0"], v1=w["v1"]) for w in L.WINDOWS],
                    hatches=[h["socket"] for h in L.HATCHES])
    with open(os.path.join(out, "manifest.json"), "w") as f:
        json.dump(manifest, f, indent=1)
    print("COMPILED", json.dumps(manifest))


if __name__ == "__main__":
    main()
