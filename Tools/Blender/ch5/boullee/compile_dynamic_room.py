"""Boullee compiler for rooms that change at run time (C5M 2026-11-27: the scaling rooms E2 / E3 / E4 / N4 and the
rotatable cube W3; forms in bdynamic.py, entries in Data/Styles/BoulleeRooms.json with a form starting with "rt").

  Blender -b --factory-startup -P Tools/Blender/ch5/boullee/compile_dynamic_room.py -- <level.json> <roomId>
        [--density 16] [--samples 512] [--out <dir>]          (compile_level.sh picks this script for rt rooms)

Same output as compile_boullee_room.py (Room.fbx: "Shell", Opening_ / Axis_ markers, Conceal_ / Stone_ parts;
Light.exr; manifest.json) with two differences: the light map and the per-corner light hold Cycles AMBIENT OCCLUSION
(pose independent: the room turns / scales with it), not lighting; the manifest lists the real-time lamps
(rtLamps, Unity room-local), rtAmbient / rtBounce and dynamic = true, which SHD_Boullee_Compiled lights in the shell's
object space. The hash is bdynhash.input_hash (bhash + this script, bdynamic.py, bdynhash.py).
Collision is never here.
"""
import json
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "../../../.."))
sys.path.insert(0, HERE)

import bpy  # noqa: E402

import bdynamic as D  # noqa: E402
import bdynhash as DH  # noqa: E402
import bgeom as G  # noqa: E402
import bhash as BH  # noqa: E402
import compile_boullee_room as C  # noqa: E402   (its main() only runs as a script)


def load_cfg(level_id, room_id):
    with open(os.path.join(ROOT, BH.ROOMS_DATA), encoding="utf-8") as f:
        data = json.load(f)
    for entry in data.get("rooms", []):
        if entry.get("levelId") == level_id and entry.get("roomId") == room_id:
            bad = set(entry) - D.KEYS
            if bad:
                raise ValueError(f"{BH.ROOMS_DATA}: {level_id}/{room_id}: unknown keys {sorted(bad)}")
            if entry.get("form") not in D.FORMS:
                raise ValueError(f"{BH.ROOMS_DATA}: {level_id}/{room_id}: form {entry.get('form')} is not a run-time form")
            return entry
    raise SystemExit(f"{level_id}/{room_id}: no BoulleeRooms.json entry (run-time rooms are compiled from their entry only)")


def bake_vertex_ao(vobjs):
    """Cycles AO to the face corners (as compile_boullee_room.bake_vertex_light: r, g -> UV "Light", b -> UV "VL".x)."""
    import numpy as np
    sc = bpy.context.scene
    bk = sc.render.bake
    bk.target = "VERTEX_COLORS"
    for o in vobjs:
        bpy.ops.object.select_all(action="DESELECT")
        me = o.data
        vl = me.color_attributes.new("VLc", "FLOAT_COLOR", "CORNER")
        me.color_attributes.active_color = vl
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.bake(type="AO")
    bk.target = "IMAGE_TEXTURES"
    for o in vobjs:
        me = o.data
        n = len(me.loops)
        c = np.empty(n * 4, np.float32)
        me.color_attributes["VLc"].data.foreach_get("color", c)
        c = np.nan_to_num(c.reshape(n, 4)[:, :3], nan=1.0, posinf=1.0, neginf=0.0)
        me.uv_layers["Light"].data.foreach_set("uv", c[:, :2].ravel())
        b = np.zeros(n * 2, np.float32)
        me.uv_layers["VL"].data.foreach_get("uv", b)
        b = b.reshape(n, 2)
        b[:, 0] = c[:, 2]
        me.uv_layers["VL"].data.foreach_set("uv", b.ravel())
        me.color_attributes.remove(me.color_attributes["VLc"])
        print(f"BAKE vertex AO {o.name}: corners {n} mean {float(c.mean()):.4f} min {float(c.min()):.3f}")


def bake_ao(targets, occluders, vertex_objs, rig, res, samples):
    """AO atlas (+ per-corner AO): coverage / validity / smoothing / dilation as compile_boullee_room.bake."""
    import numpy as np
    sc = C.setup_cycles(samples, 1)
    C.setup_world(sc, 0.0)
    sc.world.light_settings.distance = float(rig.get("aoDistance", 1.2))
    mat = C.albedo_material()
    img = bpy.data.images.new("Light", res, res, alpha=False, float_buffer=True)
    texn = mat.node_tree.nodes.new("ShaderNodeTexImage")
    texn.image = img
    mat.node_tree.nodes.active = texn
    for o in targets + occluders + vertex_objs:
        o.data.materials.clear()
        o.data.materials.append(mat)
    bk = sc.render.bake
    bk.margin = 0
    bk.use_clear = False

    def select_targets():
        bpy.ops.object.select_all(action="DESELECT")
        for o in targets:
            o.select_set(True)
            o.data.uv_layers.active = o.data.uv_layers["Light"]
        bpy.context.view_layer.objects.active = targets[0]

    def run(kind, **kw):
        img.pixels.foreach_set(np.full(res * res * 4, -1.0, np.float32))
        bpy.ops.object.bake(type=kind, **kw)
        px = np.empty(res * res * 4, np.float32)
        img.pixels.foreach_get(px)
        return px.reshape(res, res, 4)[..., :3].copy()
    select_targets()
    t0 = time.time()
    ao = run("AO")
    print(f"BAKE AO atlas {res} x {res}, {samples} samples, distance {sc.world.light_settings.distance}: {time.time() - t0:.1f} s")
    if vertex_objs:
        bake_vertex_ao(vertex_objs)
        select_targets()
    # validity: texels whose bake point fell outside their face (they see back faces)
    bf = bpy.data.materials.new("BakeBackface")
    bf.use_nodes = True
    nt = bf.node_tree
    nt.nodes.clear()
    o_ = nt.nodes.new("ShaderNodeOutputMaterial")
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    mix = nt.nodes.new("ShaderNodeMixShader")
    dif = nt.nodes.new("ShaderNodeBsdfDiffuse")
    dif.inputs["Color"].default_value = (1, 1, 1, 1)
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Strength"].default_value = 1.0
    nt.links.new(geo.outputs["Backfacing"], mix.inputs["Fac"])
    nt.links.new(dif.outputs[0], mix.inputs[1])
    nt.links.new(em.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], o_.inputs["Surface"])
    t2 = nt.nodes.new("ShaderNodeTexImage")
    t2.image = img
    nt.nodes.active = t2
    for o in targets + occluders + vertex_objs:
        o.data.materials.clear()
        o.data.materials.append(bf)
    sc.cycles.samples = max(32, samples // 8)
    sc.cycles.max_bounces = 1
    bk.use_pass_direct, bk.use_pass_indirect, bk.use_pass_color = False, True, False
    back = run("DIFFUSE")[..., 0]
    covered = ao[..., 0] >= 0
    valid = covered & (back < 0.08)
    out = np.where(valid[..., None], ao, 0.0).astype(np.float32)
    lum = out.mean(axis=2)
    for _ in range(3):      # smooth staircase AO contour bands without bleeding across chart seams
        acc = np.zeros_like(out)
        wsum = np.zeros_like(lum)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                nb = np.roll(np.roll(out, dy, 0), dx, 1)
                nv = np.roll(np.roll(valid, dy, 0), dx, 1)
                nl = nb.mean(axis=2)
                spatial = 1.0 if (dx == 0 and dy == 0) else (0.75 if (dx == 0 or dy == 0) else 0.5)
                wgt = nv * spatial * np.exp(-((nl - lum) / (0.38 * lum + 0.06)) ** 2)
                acc += nb * wgt[..., None]
                wsum += wgt
        out = np.where(valid[..., None], acc / np.maximum(wsum, 1e-6)[..., None], 0.0).astype(np.float32)
        lum = out.mean(axis=2)
    w = valid.astype(np.float32)
    invalid_in = int((covered & ~valid).sum())
    for _ in range(8):
        acc = np.zeros_like(out)
        cnt = np.zeros_like(w)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                if dx == 0 and dy == 0:
                    continue
                acc += np.roll(np.roll(out * w[..., None], dy, 0), dx, 1)
                cnt += np.roll(np.roll(w, dy, 0), dx, 1)
        grow = (w == 0) & (cnt > 0)
        out[grow] = acc[grow] / cnt[grow][:, None]
        w = np.where(grow, 1.0, w)
    rgba = np.ones((res, res, 4), np.float32)
    rgba[..., :3] = out
    img.pixels.foreach_set(rgba.ravel())
    lv = out[valid].mean(axis=1)
    stats = dict(max=float(out.max()), p10=float(np.percentile(lv, 10)), p50=float(np.percentile(lv, 50)),
                 p90=float(np.percentile(lv, 90)), p99=float(np.percentile(lv, 99)), invalid=invalid_in)
    print("BAKE AO " + " ".join(f"{k} {v:.4g}" for k, v in stats.items()))
    return img, stats


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    level_json, room_id = os.path.abspath(argv[0]), argv[1]
    density = float(argv[argv.index("--density") + 1]) if "--density" in argv else 16.0
    samples = int(argv[argv.index("--samples") + 1]) if "--samples" in argv else 512
    t_start = time.time()
    with open(level_json, encoding="utf-8") as f:
        level = json.load(f)
    rooms = {r["roomId"]: r for r in level["rooms"]}
    base_id = room_id.split("@")[0]
    if base_id not in rooms:
        raise SystemExit(f"no room {base_id} in {level_json}")
    cfg = load_cfg(level["levelId"], room_id)
    R = D.room(rooms[base_id])
    R.level = level
    out = os.path.abspath(argv[argv.index("--out") + 1]) if "--out" in argv else os.path.join(
        ROOT, "Assets/_Project/Art/CompiledBoullee", level["levelId"], room_id)
    os.makedirs(out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    B = {k: G.Buf(k) for k in ("lm", "vx", "vault", "fx", "occ")}
    if R.hatches():
        raise ValueError(f"{room_id}: run-time forms do not cut ceiling hatches")
    rig = D.FORMS[cfg["form"]](B, R, cfg)
    rects = B["lm"].chart_rects()
    res, dens, placement = G.pack_charts(rects, density)
    print(f"ATLAS {res} density {dens:.2f} texels/m, {len(rects)} charts, light-mapped area {B['lm'].area():.0f} m2, "
          f"vertex-lit {B['vx'].area():.0f} m2")
    objs = {"lm": B["lm"].build(placement, res)}
    for k in ("vx", "vault", "fx", "occ"):
        if not B[k].empty():
            objs[k] = B[k].build()
    for o in [objs.get("vx"), objs.get("vault")]:
        if o is not None:
            o.data.set_sharp_from_angle(angle=C.math.radians(40))
    tris = {k: sum(len(p.vertices) - 2 for p in o.data.polygons) for k, o in objs.items() if k != "occ"}
    if "fx" in objs:
        objs["fx"].hide_render = True
    tb = time.time()
    img, stats = bake_ao([objs["lm"]], [objs["occ"]] if "occ" in objs else [],
                         [objs[k] for k in ("vx", "vault") if k in objs], rig, res, samples)
    bake_s = time.time() - tb
    # C5M look pass (W3's book niches): the recessed rows keep at least bookAoFloor x their case front's AO
    groups = getattr(B["vx"], "_book_groups", None)
    if groups and "vx" in objs:
        tot, up = C.book_light_floor(objs["vx"], groups, cfg.get("bookAoFloor", 0.85))
        print(f"BAKE book AO floor: {up} of {tot} corners raised")
    C.save_exr(img, os.path.join(out, "Light.exr"))
    if "fx" in objs:
        objs["fx"].hide_render = False
    if "occ" in objs:
        bpy.data.objects.remove(objs.pop("occ"))
    parts = C.split_infills(objs["lm"], B.get("infills", []))
    parts += C.split_infills(objs["vx"], B.get("fixture_parts", []), prefix="Stone_") if "vx" in objs else []
    for o in parts:
        a = o.data.color_attributes.get("Alb")
        if a is not None:
            o.data.color_attributes.remove(a)
        o.data.color_attributes.active_color = o.data.color_attributes["Col"]
        o.data.materials.clear()
        o.data.materials.append(bpy.data.materials.get("MAT_Boullee_Compiled") or bpy.data.materials.new("MAT_Boullee_Compiled"))
    markers = [C.marker(f"Opening_{sock}", c, n) for (sock, c, n) in R.openings()]
    markers += [C.marker("Axis_X", (1.0, 0.0, 0.5)), C.marker("Axis_Z", (0.0, 1.0, 0.5))]
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs.values():
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs["lm"]
    bpy.ops.object.join()
    shell = bpy.context.active_object
    shell.name = shell.data.name = "Shell"
    shell.data.materials.clear()
    for o in [shell] + markers:
        a = o.data.color_attributes.get("Alb")
        if a is not None:
            o.data.color_attributes.remove(a)
        o.data.color_attributes.active_color = o.data.color_attributes["Col"]
    shell.data.materials.append(bpy.data.materials.get("MAT_Boullee_Compiled") or bpy.data.materials.new("MAT_Boullee_Compiled"))
    qa_dir = os.environ.get("BOULLEE_QA_DIR")
    if qa_dir:
        os.makedirs(qa_dir, exist_ok=True)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(qa_dir, f"{level['levelId']}_{room_id}.blend"), copy=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in [shell] + markers + parts:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, "Room.fbx"), use_selection=True,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", bake_space_transform=True, use_tspace=False,
                             colors_type="SRGB", path_mode="STRIP", use_custom_props=False)
    manifest = dict(levelId=level["levelId"], roomId=room_id, hash=DH.input_hash(level_json, room_id),
                    styleVersion=BH.STYLE_VERSION, scriptVersion=BH.script_version(), dynamicVersion=DH.dyn_version(),
                    form=cfg["form"], lightmap=res, texelsPerMetre=round(dens, 2), charts=len(rects),
                    lightMappedArea=round(B["lm"].area()), vertexLitArea=round(B["vx"].area()),
                    triangles=sum(tris.values()), partTriangles=tris, hiddenFixtures=rig.get("hidden_fixtures", []),
                    hiddenParts=rig.get("hidden_parts", []),
                    openings=[o[0] for o in R.openings()], size=dict(x=R.sx, y=R.H, z=R.sy),
                    report=rig.get("report", {}), bakeStats=stats, bakeType="AO", dynamic=True,
                    rtLamps=rig["rtLamps"], rtAmbient=rig["rtAmbient"], rtBounce=rig["rtBounce"],
                    rtExterior=rig.get("rtExterior", []),
                    samples=samples, bakeSeconds=round(bake_s, 1), totalSeconds=round(time.time() - t_start, 1))
    if cfg.get("night"):
        manifest["night"] = True
    with open(os.path.join(out, "manifest.json"), "w") as f:
        json.dump(manifest, f, indent=1)
    print("COMPILED", json.dumps(manifest))


if __name__ == "__main__":
    main()
