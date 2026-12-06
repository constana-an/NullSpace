"""Step 2A: Cycles lightmap for one Art-style room exported by ArtBake (Unity, NULLSPACE_ART_BAKE_EXPORT=<dir>).

  Blender -b --factory-startup -P Tools/Blender/art_bake/bake_room.py -- <export.json> <out dir> [--samples 512]

The export holds the room's visible faces with their lightmap UVs (unwrapped in Unity, so the texture drops straight
onto the generated meshes), every opaque triangle of the level as occluders / bouncers with its albedo, the sun, the
sky gradient and the lamps. Baked: sky light + all indirect light, WITHOUT the sun's and lamps' direct light (those
stay real-time and banded in SHD_Stylized_Flat) = (diffuse direct + indirect) - (direct with the sky off).
Output: <out dir>/Light.exr (half float; value / the room's mean per channel, so 1 = typical surface, neutral colour)
and manifest.json (hash = the input hash Unity computed; Unity shows the bake only while its own hash still matches).
Driver for every stale room: Tools/Blender/art_bake/bake_all.sh.
"""
import json
import math
import os
import subprocess
import sys
import time

import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
argv = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT = os.path.abspath(argv[0]), os.path.abspath(argv[1])
SAMPLES = int(argv[argv.index("--samples") + 1]) if "--samples" in argv else 512


def u2b(x, y, z):
    """Unity (left-handed, Y up) -> Blender (right-handed, Z up)."""
    return (x, z, y)


def diffuse(name, rgb):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    d = nt.nodes.new("ShaderNodeBsdfDiffuse")
    d.inputs["Color"].default_value = (*rgb, 1.0)
    nt.links.new(d.outputs["BSDF"], out.inputs["Surface"])
    return m


def main():
    t0 = time.time()
    data = json.load(open(SRC))
    res = data["res"]
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    try:
        prefs.compute_device_type = "METAL"
        prefs.get_devices()
        for d in prefs.devices:
            d.use = True
        sc.cycles.device = "GPU"
    except Exception as e:   # CPU fallback
        print("GPU unavailable:", e)
    sc.cycles.samples = SAMPLES
    sc.cycles.use_adaptive_sampling = False
    sc.cycles.max_bounces = 6
    sc.cycles.diffuse_bounces = 4
    sc.cycles.seed = 7
    sc.view_settings.view_transform = "Standard"

    # occluders / bouncers: one object per albedo. The mirror (y <-> z) flips the winding: reverse each triangle.
    for i, soup in enumerate(data["occluders"]):
        v = np.array(soup["v"], dtype=np.float64).reshape(-1, 3)
        verts = [u2b(*p) for p in v]
        faces = [(k + 2, k + 1, k) for k in range(0, len(verts), 3)]
        me = bpy.data.meshes.new(f"Occ{i}")
        me.from_pydata(verts, [], faces)
        me.materials.append(diffuse(f"Occ{i}", soup["albedo"]))
        ob = bpy.data.objects.new(f"Occ{i}", me)
        sc.collection.objects.link(ob)

    # the bake target: the room's visible faces, coincident with their copies in the occluder soup. The target is
    # hidden from every ray (it only receives), the copies do the blocking and bouncing.
    verts, faces, uvs = [], [], []
    for o in data["targets"]:
        base = len(verts)
        for x, y, z, u, v in o["v"]:
            verts.append(u2b(x, y, z))
            uvs.append((u, v))
        faces += [(base + c, base + b, base + a) for a, b, c in o["t"]]
    me = bpy.data.meshes.new("Target")
    me.from_pydata(verts, [], faces)
    uv = me.uv_layers.new(name="Lightmap")
    for poly in me.polygons:
        for li in poly.loop_indices:
            uv.data[li].uv = uvs[me.loops[li].vertex_index]
    # 1 mm proud of the copies: a ray leaving the target must not start exactly on the coincident copy
    me.update()
    for vert in me.vertices:
        vert.co = vert.co + vert.normal * 0.001
    tm = diffuse("Target", (0.8, 0.8, 0.8))
    img = bpy.data.images.new("Light", res, res, alpha=True, float_buffer=True)
    n = tm.node_tree.nodes.new("ShaderNodeTexImage")
    n.image = img
    tm.node_tree.nodes.active = n
    me.materials.append(tm)
    target = bpy.data.objects.new("Target", me)
    sc.collection.objects.link(target)
    for flag in ("visible_diffuse", "visible_glossy", "visible_transmission", "visible_volume_scatter", "visible_shadow"):
        setattr(target, flag, False)

    # sun (strength = irradiance on a perpendicular surface), sky gradient, lamps
    sun = data["sun"]
    irr = sun["irradiance"]
    strength = max(irr)   # 0 in a rotatable room: only its own lamps light it
    ld = bpy.data.lights.new("Sun", "SUN")
    ld.energy = strength
    ld.color = [c / strength for c in irr] if strength > 0 else (1, 1, 1)
    ld.angle = math.radians(0.5)
    so = bpy.data.objects.new("Sun", ld)
    so.rotation_euler = (-Vector(u2b(*sun["toSun"]))).to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(so)
    lamps = [so]
    for i, l in enumerate(data["lamps"]):
        col = l["color"]
        inten = max(col)
        if inten <= 0:
            continue
        ld = bpy.data.lights.new(f"Lamp{i}", "SPOT" if l["isSpot"] else "POINT")
        ld.energy = inten * 4 * math.pi * math.pi   # W such that the radiant intensity matches the Unity-side model
        ld.color = [c / inten for c in col]
        ld.shadow_soft_size = 0.05
        if l["isSpot"]:
            ld.spot_size = math.radians(l["spot"])
            ld.spot_blend = max(0.0, 1.0 - l["inner"] / max(l["spot"], 1e-3))
        lo = bpy.data.objects.new(f"Lamp{i}", ld)
        lo.location = u2b(*l["pos"])
        lo.rotation_euler = Vector(u2b(*l["dir"])).to_track_quat("-Z", "Y").to_euler()
        sc.collection.objects.link(lo)
        lamps.append(lo)

    world = bpy.data.worlds.new("Sky")
    world.use_nodes = True
    sc.world = world
    nt = world.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputWorld")
    bg = nt.nodes.new("ShaderNodeBackground")
    geo = nt.nodes.new("ShaderNodeNewGeometry")   # Incoming = direction towards the camera/surface; -Incoming = sky direction
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(geo.outputs["Incoming"], sep.inputs[0])

    def math_node(op, a, b=None):
        m = nt.nodes.new("ShaderNodeMath")
        m.operation = op
        for k, x in enumerate((a, b)):
            if x is None:
                continue
            if isinstance(x, (int, float)):
                m.inputs[k].default_value = x
            else:
                nt.links.new(x, m.inputs[k])
        return m.outputs[0]

    z = math_node("MULTIPLY", sep.outputs["Z"], -1.0)
    up = math_node("SQRT", math_node("MAXIMUM", z, 0.0))
    down = math_node("SQRT", math_node("MAXIMUM", math_node("MULTIPLY", z, -1.0), 0.0))
    sky = data["sky"]

    def mix(fac, a, b):
        m = nt.nodes.new("ShaderNodeMix")
        m.data_type = "RGBA"
        nt.links.new(fac, m.inputs["Factor"])
        for sock, val in ((m.inputs["A"], a), (m.inputs["B"], b)):
            if isinstance(val, (list, tuple)):
                sock.default_value = (*val, 1.0)
            else:
                nt.links.new(val, sock)
        return m.outputs["Result"]

    col = mix(down, mix(up, sky["horizon"], sky["zenith"]), sky["ground"])
    nt.links.new(col, bg.inputs["Color"])
    bg.inputs["Strength"].default_value = 1.0
    nt.links.new(bg.outputs["Background"], out.inputs["Surface"])

    bpy.context.view_layer.objects.active = target
    for o in bpy.data.objects:
        o.select_set(o == target)
    bake = sc.render.bake
    bake.use_pass_color = False
    bake.margin = 4
    bake.use_clear = True
    bake.target = "IMAGE_TEXTURES"

    def run(direct, indirect):
        bake.use_pass_direct, bake.use_pass_indirect = direct, indirect
        bpy.ops.object.bake(type="DIFFUSE")
        px = np.empty(res * res * 4, dtype=np.float32)
        img.pixels.foreach_get(px)
        return px.reshape(res, res, 4).copy()

    tb = time.time()
    full = run(True, True)
    bg.inputs["Strength"].default_value = 0.0
    if data.get("keepDirectSun", False):
        # Subtract direct lamps only: retain physical sunlight cast through the modeled embrasure.
        so.data.energy = 0.0
    direct = run(True, False)
    bake_s = time.time() - tb
    light = np.maximum(full[..., :3] - direct[..., :3], 0.0)
    cover = full[..., 3] > 0.5
    raw = os.path.join(OUT, "Light_raw.exr")
    final = os.path.join(OUT, "Light.exr")

    def save(arr, path):
        px = np.concatenate([arr, np.ones((res, res, 1), dtype=np.float32)], axis=2)
        im = bpy.data.images.new("Out", res, res, alpha=False, float_buffer=True)
        im.pixels.foreach_set(px.ravel())
        ims = sc.render.image_settings
        ims.file_format, ims.color_depth, ims.exr_codec = "OPEN_EXR", "16", "ZIP"
        im.save_render(path, scene=sc)
        bpy.data.images.remove(im)

    save(light, raw)
    td = time.time()
    subprocess.run([bpy.app.binary_path, "-b", "--factory-startup", "-P", os.path.join(HERE, "..", "hero", "tools", "denoise_exr.py"),
                    "--", raw, raw], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    denoise_s = time.time() - td
    dn = bpy.data.images.load(raw)
    px = np.empty(res * res * 4, dtype=np.float32)
    dn.pixels.foreach_get(px)
    light = px.reshape(res, res, 4)[..., :3].copy()
    # texel density is uniform, so the mean over covered texels is the area mean (island margins excluded)
    inner = cover
    mean = light[inner].mean(axis=0) if inner.any() else np.ones(3)
    light = light / np.maximum(mean, 1e-6)
    save(light.astype(np.float32), final)
    os.remove(raw)
    manifest = dict(level=data["level"], room=data["room"], hash=data["hash"], version=data["version"], lightmap=res, samples=SAMPLES,
                    texelsPerMetre=data["texelsPerMetre"], mean=[float(x) for x in mean], coverage=float(inner.mean()),
                    bakeSeconds=round(bake_s, 1), denoiseSeconds=round(denoise_s, 1), totalSeconds=round(time.time() - t0, 1),
                    targetTriangles=len(faces), occluderTriangles=sum(len(s["v"]) // 9 for s in data["occluders"]))
    with open(os.path.join(OUT, "manifest.json"), "w") as f:
        json.dump(manifest, f, indent=1)
    print("BAKED", json.dumps(manifest))


main()
