"""Boullee room compiler (chapter 5, Boullee_v1): level JSON + roomId -> a compiled, Cycles-baked room for Unity.

  Blender -b --factory-startup -P Tools/Blender/ch5/boullee/compile_boullee_room.py -- <level.json> <roomId>
        [--density 12] [--samples 512] [--out <dir>]   (default Assets/_Project/Art/CompiledBoullee/<levelId>/<roomId>)

Same architecture as the chapter 3 / 4 compilers (ArtBible/Chapter5_Boullee_Direction.md): the room's form and look
parameters come from Data/Styles/BoulleeRooms.json (<levelId>/<roomId>; a room without an entry is a stone "box"), its
size and openings from the level JSON. Unity (Editor/BoulleeLevelStyle.cs) uses the room only while the manifest hash
matches (bhash.py). Collision is never here.

Writes <out>/ :
  Room.fbx       object "Shell" (room-local metres; Blender x = Unity x, Blender y = Unity z, up = Unity y), vertex
                 layout in bgeom.py; plus "Opening_<socketId>" marker quads and "Axis_X" / "Axis_Z" markers
  Light.exr      half-float irradiance atlas (Cycles: sun through the oculus + sky + the form's fill lights + bounce),
                 linear; SHD_Boullee_Compiled multiplies albedo (texture x tint) by it
  manifest.json  hash, atlas size, texel density, triangle counts, timings, fixture blocks the shell draws
"""
import json
import math
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "../../../.."))
sys.path.insert(0, HERE)

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import bgeom as G  # noqa: E402
import bhash as BH  # noqa: E402
import bpal as P  # noqa: E402
import bshapes as S  # noqa: E402
import blook2 as L2  # noqa: E402  (C5M look pass 2: data-driven parts / lights)

V = Vector

# Light (bake units: Blender W/m2 for the sun, W for area lights). SHD_Boullee_Compiled exposes the result.
SUN_STRENGTH = 22.0
SUN_COLOUR = (1.0, 0.88, 0.70)    # warm: the sun pool reads as late light on stone (sample polish c)
SUN_ANGLE = 0.3   # degrees; a room may soften its sun pool with cfg sunAngle
SKY_COLOUR = (0.55, 0.70, 0.95)
SKY_STRENGTH = 1.0


def load_rooms_cfg(level_id, room_id):
    path = os.path.join(ROOT, BH.ROOMS_DATA)
    if not os.path.exists(path):
        return {"form": "box"}
    with open(path, encoding="utf-8") as f:
        data = json.load(f)
    for entry in data.get("rooms", []):
        if entry.get("levelId") == level_id and entry.get("roomId") == room_id:
            known = {"levelId", "roomId", "form", "floorRadius", "plinthHeight", "tiers", "rise", "tread", "domeRadius",
                     "springing", "columns", "oculusDeg", "bayWidth", "bayCeiling", "segments", "stars", "starSize",
                     "cofferDepth", "seed", "plinthPrefix", "fillHeight", "fillSize", "fillPower", "bounceSize",
                     "bouncePower", "vaultPower", "vaultSize", "lampPower", "floor", "sun", "sunStrength", "skyStrength",
                     "sunAngle", "nosing", "nosingHeight", "oculusSize", "oculusThroat", "pitDepth", "pitLevel", "pitStep",
                     "copingWidth", "pitGlowPower", "diffuseBounces", "corniceHeight", "corniceDepth",
                     # A6 night dome (bshapes.night_hall / night_sky, box rooms' door lamps)
                     "night", "envFloor", "shellSun", "sunColour", "skyColour", "fillColour", "bounceColour", "vaultColour", "slotPower",
                     "skylightStars", "moonDisc", "moonCofferStars", "slotColour", "covePower", "coveColour", "doorLampPower", "doorLamps", "lampColour", "starSeed",
                     "starFaintest", "milkyWayPole", "starField", "starBand", "bandWidthDeg", "starClusters", "tierPower",
                     "tierColour",
                     # A7: stone light pools round the floor, stars kept mostly in the coffer holes, the vault's moon fill
                     "poolPower", "poolSpacing", "poolColour", "ribStars",
                     # A8: the dome closes over the hall as rings; one star per coffer hole, revealed one by one
                     "domeReveal", "cofferStar2", "starRevealSeconds",
                     # A13: the shadow hall's giant order and coffered barrel vault (bshapes.pit_hall)
                     "giantOrder", "giantWidth", "giantProud", "giantPitCount", "solidCoping", "endNiche", "endNicheWidth", "endNicheDepth", "endArchInset", "vault", "vaultCoffer", "vaultBeam",
                     "vaultDepth",
                     # C5M (Level_C5_Monument): box skylights
                     "skylightThroat", "keepFixtures", "sconceSpacing", "sconcePower",
                     # C5M H1 (bshapes.dome_moat)
                     "pitFloor", "springing", "entablature", "giantSpacing", "cofferTop", "apertureCells", "variantDoors", "revealRadius",
                     # C5M D2 (bshapes.crypt_hall)
                     "hatchThroat", "pierJoint",
                     # C5M W1 / E1 (bshapes.gallery_vault)
                     "vaultBays", "ribWidth", "ribDepth", "skylights", "pilasterProud", "vaultFillPower", "vaultFillColour",
                     # C5M S1 (bshapes.approach_court)
                     "grade", "gradins", "gradinRise", "gradinTread", "groundReach", "facadeHalfWidth", "facadeHeight",
                     "stripWidth", "copingDepth", "pierX", "pierWidth", "pierProud", "archSpring", "skyRadius", "fixtureParts",
                     # C5M W2 (bshapes.library_hall / bookcase)
                     "shelfBay", "shelfPitch", "shelfDepth", "uprightWidth", "boardThickness", "shelfPierWidth",
                     "shelfSocle", "shelfCoping", "shelfStep", "friezeHeight", "freeBookcases", "treadStep", "vaultStep", "shelfFillPower", "shelfFillHeight", "shelfDepthBy", "bookLightFloor", "nightLamps", "nightSky",
                     # C5M N5 (bshapes.cenotaph_sphere)
                     "sphereRadius", "sphereCentre", "sphereRings", "clearBoxes", "stoneParts", "headroom", "starCount",
                     "starCone", "pitTop", "pitSurface", "realtimeSun", "fillPos", "sarcophagus", "walkLamps", "walkLampSize",
                     # C5M W2 round 3 (bshapes.library_round3 / library_colonnade / book_blocks / balustrade_bay)
                     "round3", "paintKeep", "nearBooks", "colonnadeFrom", "colonnadeDepth", "colonnadeRadius",
                     "antaWidth", "ladders", "ladderDepth", "caseKeys", "balustradeRail", "balustradeDepth",
                     "balusterRadius", "balusterPitch", "frozenParts",
                     # C5M S1 night (bshapes.approach_court): dome stars, lanterns on the facade piers
                     "starCount", "lanternHeight", "lanternPower", "lanternColour",
                     # C5M N5 night (bshapes.cenotaph_sphere): the moon window
                     "moonWindowCells", "moonWindowThroat", "apertureStars", "moonWindowSky", "moonWindowDisc", "moonWindowStars", "oculusNightSky", "oculusStars",
                     # C5M look pass (2026-11-29): composition lights (any form), N5's star disc glow / star arc
                     "accentLights", "discGlow", "starArc", "boredStars", "crown", "starChart",
                     # E1 deep side windows, E5 back panel
                     "windowSleeves", "sleeveDepth", "sleeveSplay", "backPanel", "court", "paleBlocks",
                     # r3: per-room palette overrides (bpal.apply_palette)
                     "palette"}
            bad = set(entry) - known - L2.KEYS     # look2 keys: blook2.py
            if bad:
                raise ValueError(f"{BH.ROOMS_DATA}: {level_id}/{room_id}: unknown keys {sorted(bad)}")
            if entry.get("form", "box") not in S.FORMS:
                raise ValueError(f"{BH.ROOMS_DATA}: {level_id}/{room_id}: unknown form {entry.get('form')}")
            P.palette_overrides(entry, f"{BH.ROOMS_DATA}: {level_id}/{room_id}")
            return entry
    return {"form": "box"}


# ------------------------------------------------------------------------------------------------ bake

def albedo_material():
    m = bpy.data.materials.new("BakeAlbedo")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    d = nt.nodes.new("ShaderNodeBsdfDiffuse")
    a = nt.nodes.new("ShaderNodeAttribute")
    a.attribute_name = "Alb"
    nt.links.new(a.outputs["Color"], d.inputs["Color"])
    nt.links.new(d.outputs["BSDF"], out.inputs["Surface"])
    return m


def setup_world(sc, strength, colour=SKY_COLOUR):
    w = bpy.data.worlds.new("Sky")
    w.use_nodes = True
    nt = w.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputWorld")
    bg = nt.nodes.new("ShaderNodeBackground")
    bg.inputs["Color"].default_value = (*colour, 1)
    bg.inputs["Strength"].default_value = strength
    nt.links.new(bg.outputs["Background"], out.inputs["Surface"])
    sc.world = w


def setup_cycles(samples, diffuse_bounces=4):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        prefs.compute_device_type = "METAL"
        prefs.get_devices()
        for d in prefs.devices:
            d.use = d.type == "METAL"
        sc.cycles.device = "GPU"
    except Exception:
        sc.cycles.device = "CPU"
    sc.cycles.samples = samples
    sc.cycles.use_denoising = False
    sc.cycles.use_adaptive_sampling = False
    # A4 look-dev rules: >= 4 diffuse bounces; a deep pit gets 6-8 so its falloff is real bounce light, not fog
    sc.cycles.max_bounces = max(6, diffuse_bounces + 2)
    sc.cycles.diffuse_bounces = diffuse_bounces
    sc.cycles.seed = 11
    sc.cycles.sample_clamp_indirect = 1.5    # no fireflies from paths that bounce off the small, 40x brighter sun patch
    return sc


def add_lights(sc, rig, level, cfg, objs):
    if rig.get("sun"):
        sun = bpy.data.lights.new("Sun", "SUN")
        sun.energy = cfg.get("sunStrength", SUN_STRENGTH)
        sun.color = rig.get("sunColour", SUN_COLOUR)
        sun.angle = math.radians(cfg.get("sunAngle", SUN_ANGLE))
        so = bpy.data.objects.new("Sun", sun)
        so.rotation_euler = sun_travel(level, cfg).to_track_quat("-Z", "Y").to_euler()
        sc.collection.objects.link(so)
    for i, P_ in enumerate(rig.get("portals", [])):
        # sky portals over the openings (A4 rules): Cycles samples the sky through them, less noise in the bake
        pd = bpy.data.lights.new(f"Portal{i}", "AREA")
        pd.shape = P_.get("shape", "SQUARE")
        pd.size = P_.get("size_x", P_["size"])
        if pd.shape == "RECTANGLE":
            pd.size_y = P_["size_y"]
        pd.cycles.is_portal = True
        po = bpy.data.objects.new(f"Portal{i}", pd)
        po.location = P_["pos"]
        d = V(P_.get("dir", (0, 0, -1)))     # C5M: window portals look into the room sideways
        po.rotation_euler = d.to_track_quat("-Z", "Z" if abs(d.z) < 0.9 else "Y").to_euler()
        sc.collection.objects.link(po)
    for i, L in enumerate(rig["lights"]):
        if L["kind"] == "point":
            ld = bpy.data.lights.new(f"Fill{i}", "POINT")
            ld.shadow_soft_size = 1.0
        elif L["kind"] == "rect":         # A6: thin strip lights (guide-light slots)
            ld = bpy.data.lights.new(f"Fill{i}", "AREA")
            ld.shape = "RECTANGLE"
            ld.size = L["size"]
            ld.size_y = L["size_y"]
        else:
            ld = bpy.data.lights.new(f"Fill{i}", "AREA")
            ld.shape = "DISK"
            ld.size = L["size"]
        ld.energy = L["power"]
        ld.color = L["colour"]
        lo = bpy.data.objects.new(f"Fill{i}", ld)
        lo.location = L["pos"]
        if "dir" in L:
            lo.rotation_euler = V(L["dir"]).to_track_quat("-Z", "Y").to_euler()
        sc.collection.objects.link(lo)
        if L.get("receivers"):          # lights only the named part, in that part's own vertex pass (bake_vertex_light)
            lo["receivers"] = L["receivers"]
            lo.hide_render = True
    for A in accent_lights(cfg):
        if A.get("spot") is not None:
            ld = bpy.data.lights.new(f"Accent{A['i']}", "SPOT")
            ld.spot_size = math.radians(A["spot"])
            ld.spot_blend = A.get("blend", 0.5)
            ld.shadow_soft_size = A.get("radius", 0.1)
        else:
            ld = bpy.data.lights.new(f"Accent{A['i']}", "AREA")
            if A.get("sizeY"):
                ld.shape = "RECTANGLE"
                ld.size = A.get("size", 0.5)
                ld.size_y = A["sizeY"]
            else:
                ld.shape = "DISK"
                ld.size = A.get("size", 0.5)
            ld.spread = math.radians(A.get("spread", 180.0))
        ld.energy = A["power"]
        ld.color = A.get("colour", (1.0, 0.9, 0.78))
        lo = bpy.data.objects.new(f"Accent{A['i']}", ld)
        lo.location = A["pos"]
        lo.rotation_euler = A["dir"].to_track_quat("-Z", "Y" if abs(A["dir"].z) < 0.9 else "X").to_euler()
        sc.collection.objects.link(lo)


def accent_lights(cfg):
    """C5M look pass (2026-11-29, user: "spend the light where the eye should go"): cfg "accentLights", a list of baked
    composition lights in Unity room-local metres (any form): {"pos": [x, y, z], "aim": [x, y, z] (the point it looks at),
    "power": W, "colour": [r, g, b], "size": m (disk) or "size" + "sizeY" (rectangle, sizeY along the aim's up), "spread":
    degrees (area light spread: 180 = a plain area light, small = a narrow raking beam), "spot": degrees (a spot light
    instead of an area light; "blend" 0..1, "radius" m)}. Rendered by Cycles into the light map like every other lamp."""
    out = []
    for i, a in enumerate(cfg.get("accentLights", []) or []):
        p, q = a["pos"], a.get("aim", [a["pos"][0], a["pos"][1] - 1.0, a["pos"][2]])
        pos = V((p[0], p[2], p[1]))
        d = (V((q[0], q[2], q[1])) - pos).normalized()
        out.append(dict(a, pos=pos, dir=d, i=i))
    return out


def sun_travel(level, cfg):
    """Direction the sunlight travels, Blender axes (cfg sun or level sun.direction, Unity axes)."""
    d = cfg.get("sun") or level.get("sun", {}).get("direction") or {"x": -0.05, "y": -1.0, "z": 0.18}
    return V((d["x"], d["z"], d["y"])).normalized()


def bake_vertex_light(vobjs):
    """Cycles light (direct + indirect, no albedo) to the face corners: red, green -> UV "Light", blue -> UV "VL".
    One pass per object: lights reserved for an object ("receivers") are on only in its pass."""
    import numpy as np
    sc = bpy.context.scene
    bk = sc.render.bake
    bk.target = "VERTEX_COLORS"
    bk.use_pass_direct, bk.use_pass_indirect, bk.use_pass_color = True, True, False
    for o in vobjs:
        for lo in sc.objects:
            if lo.type == "LIGHT" and "receivers" in lo:
                lo.hide_render = lo["receivers"] != o.name
        bpy.ops.object.select_all(action="DESELECT")
        me = o.data
        vl = me.color_attributes.new("VLc", "FLOAT_COLOR", "CORNER")
        me.color_attributes.active_color = vl
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.bake(type="DIFFUSE")
    for lo in sc.objects:
        if lo.type == "LIGHT" and "receivers" in lo:
            lo.hide_render = True
    bk.target = "IMAGE_TEXTURES"
    for o in vobjs:
        me = o.data
        n = len(me.loops)
        c = np.empty(n * 4, np.float32)
        me.color_attributes["VLc"].data.foreach_get("color", c)
        c = np.nan_to_num(c.reshape(n, 4)[:, :3], nan=0.0, posinf=0.0, neginf=0.0)
        me.uv_layers["Light"].data.foreach_set("uv", c[:, :2].ravel())
        b = np.zeros(n * 2, np.float32)
        me.uv_layers["VL"].data.foreach_get("uv", b)     # keep the finish (y) written by bgeom.Buf.build
        b = b.reshape(n, 2)
        b[:, 0] = c[:, 2]
        me.uv_layers["VL"].data.foreach_set("uv", b.ravel())
        me.color_attributes.remove(me.color_attributes["VLc"])
        print(f"BAKE vertex {o.name}: corners {n} mean {float(c.mean()):.4f} max {float(c.max()):.3f}")


def court_light_scale(vx_obj, face_range, s, s_up=None):
    """C5M courtyard: multiply the baked light (UV "Light" xy + UV "VL".x) of the court's faces [a, b) of the
    vertex-lit object by s, faces looking up (normal z > 0.7: the paving, walks, podium tops, in the near-vertical
    noon sun) by s_up (default s): the court sits in E1's full-sun bake, the pavilions' outsides are lit at run time
    far dimmer. Returns the corners changed."""
    me = vx_obj.data
    lt, vl = me.uv_layers["Light"].data, me.uv_layers["VL"].data
    a, b = face_range
    n = 0
    for p in me.polygons[a:b]:
        k = s_up if (s_up is not None and p.normal.z > 0.7) else s
        for li in p.loop_indices:
            u = lt[li].uv
            lt[li].uv = (u[0] * k, u[1] * k)
            w = vl[li].uv
            vl[li].uv = (w[0] * k, w[1])
            n += 1
    return n


def book_light_floor(vx_obj, groups, ratio):
    """C5M (W2 review): each book-row face corner gets at least `ratio` x the baked light of the nearest front-face
    corner of its own bookcase (the frame flush with the gameplay plane). groups: [(front face ranges, book face
    ranges)] in the vertex-lit object's face order (bgeom.Buf keeps it). Returns (book corners, corners raised).
    W2 round 4 (§21.11): `ratio` may be [at the floor, at zTop, zTop] (room-local height of the corner, linear between,
    held above zTop): a low floor near the ground lets the skylight's top-down gradient show."""
    if isinstance(ratio, (list, tuple)):
        r0, r1, zt = ratio
        rfn = lambda z: r0 + (r1 - r0) * min(1.0, max(0.0, z / zt))
    else:
        rfn = lambda z: ratio
    import numpy as np
    from mathutils import kdtree
    me = vx_obj.data
    n = len(me.loops)
    lt = np.empty(n * 2, np.float32)
    me.uv_layers["Light"].data.foreach_get("uv", lt)
    lt = lt.reshape(n, 2)
    vl = np.empty(n * 2, np.float32)
    me.uv_layers["VL"].data.foreach_get("uv", vl)
    vl = vl.reshape(n, 2)
    rgb = np.column_stack([lt[:, 0], lt[:, 1], vl[:, 0]])
    co = [me.vertices[l.vertex_index].co.copy() for l in me.loops]
    total = raised = 0
    for (fronts, books) in groups:
        floops = [li for (a, b) in fronts for fi in range(a, b) for li in me.polygons[fi].loop_indices]
        if not floops:
            continue
        kd = kdtree.KDTree(len(floops))
        for i, li in enumerate(floops):
            kd.insert(co[li], i)
        kd.balance()
        for (a, b) in books:
            for fi in range(a, b):
                for li in me.polygons[fi].loop_indices:
                    _, i, _ = kd.find(co[li])
                    floor = rgb[floops[i]] * rfn(co[li].z)
                    total += 1
                    if (floor > rgb[li]).any():
                        rgb[li] = np.maximum(rgb[li], floor)
                        raised += 1
    lt[:, 0], lt[:, 1], vl[:, 0] = rgb[:, 0], rgb[:, 1], rgb[:, 2]
    me.uv_layers["Light"].data.foreach_set("uv", lt.ravel())
    me.uv_layers["VL"].data.foreach_set("uv", vl.ravel())
    return total, raised


def bake(targets, occluders, vertex_objs, rig, level, cfg, res, samples, objs):
    import numpy as np
    sc = setup_cycles(samples, cfg.get("diffuseBounces", 4))
    setup_world(sc, cfg.get("skyStrength", SKY_STRENGTH) if rig.get("sky") else 0.0, rig.get("skyColour", SKY_COLOUR))
    mat = albedo_material()
    img = bpy.data.images.new("Light", res, res, alpha=False, float_buffer=True)
    texn = mat.node_tree.nodes.new("ShaderNodeTexImage")
    texn.image = img
    mat.node_tree.nodes.active = texn
    for o in targets + occluders + vertex_objs:
        o.data.materials.clear()
        o.data.materials.append(mat)
    add_lights(sc, rig, level, cfg, objs)
    bk = sc.render.bake
    bk.margin = 0
    bk.use_clear = False
    bpy.ops.object.select_all(action="DESELECT")
    for o in targets:
        o.select_set(True)
        o.data.uv_layers.active = o.data.uv_layers["Light"]
    bpy.context.view_layer.objects.active = targets[0]

    def run(pass_direct, pass_indirect):
        img.pixels.foreach_set(np.full(res * res * 4, -1.0, np.float32))   # -1 = not covered by any face
        bk.use_pass_direct, bk.use_pass_indirect, bk.use_pass_color = pass_direct, pass_indirect, False
        bpy.ops.object.bake(type="DIFFUSE")
        px = np.empty(res * res * 4, np.float32)
        img.pixels.foreach_get(px)
        return px.reshape(res, res, 4)[..., :3].copy()
    t0 = time.time()
    light = run(True, True)
    print(f"BAKE atlas {res} x {res}, {samples} samples: {time.time() - t0:.1f} s")
    if vertex_objs:
        t0 = time.time()
        bake_vertex_light(vertex_objs)
        print(f"BAKE vertex light: {time.time() - t0:.1f} s")
        bpy.ops.object.select_all(action="DESELECT")
        for o in targets:
            o.select_set(True)
        bpy.context.view_layer.objects.active = targets[0]
    # validity pass (as the school compiler): texels whose bake point fell just outside their face see back faces;
    # their light is replaced from valid neighbours below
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
    for ob in sc.objects:
        if ob.type == "LIGHT":
            ob.hide_render = True
    sc.world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.0
    sc.cycles.samples = max(32, samples // 8)
    sc.cycles.max_bounces = 1
    back = run(False, True)[..., 0]
    covered = light[..., 0] >= 0
    valid = covered & (back < 0.08)
    out = np.where(valid[..., None], light, 0.0).astype(np.float32)
    # despeckle: fireflies are clusters of <= 5 texels more than twice as bright as their 5 x 5 surroundings (the
    # edge-preserving smoothing below keeps them, they have no similar neighbours). Sun-patch edges have far more
    # bright neighbours and are left alone.
    despeckled = 0
    for _ in range(2):
        lum = out.mean(axis=2)
        nbs, bright = [], np.zeros(lum.shape, np.int32)
        for dy in range(-2, 3):
            for dx in range(-2, 3):
                if dx == 0 and dy == 0:
                    continue
                nl = np.roll(np.roll(lum, dy, 0), dx, 1)
                nv = np.roll(np.roll(valid, dy, 0), dx, 1)
                nbs.append(np.where(nv, nl, np.nan))
                bright += (nv & (nl > lum * 0.5)).astype(np.int32)
        med = np.nanmedian(np.stack(nbs), axis=0)
        spk = valid & np.isfinite(med) & (lum > 2.0 * med + 0.02) & (bright <= 5)
        scale = np.where(spk, med / np.maximum(lum, 1e-6), 1.0)
        out = (out * scale[..., None]).astype(np.float32)
        despeckled += int(spk.sum())
    print(f"BAKE despeckled {despeckled}")
    # edge-preserving smoothing of the Monte Carlo noise (3 passes, 3 x 3, valid texels only)
    lum = out.mean(axis=2)
    for _ in range(3):
        acc = np.zeros_like(out)
        wsum = np.zeros_like(lum)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                nb = np.roll(np.roll(out, dy, 0), dx, 1)
                nv = np.roll(np.roll(valid, dy, 0), dx, 1)
                nl = nb.mean(axis=2)
                wgt = nv * np.exp(-((nl - lum) / (0.15 * lum + 0.01)) ** 2)
                acc += nb * wgt[..., None]
                wsum += wgt
        sm = acc / np.maximum(wsum, 1e-6)[..., None]
        out = np.where(valid[..., None], sm, 0.0).astype(np.float32)
        lum = out.mean(axis=2)
    w = valid.astype(np.float32)
    invalid_in = int((covered & ~valid).sum())
    for _ in range(8):     # dilate valid texels outward: refills invalid edge texels and fills the gutters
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
    print("BAKE " + " ".join(f"{k} {v:.4g}" for k, v in stats.items()))
    return img, stats


def save_exr(img, path):
    sc = bpy.context.scene
    s = sc.render.image_settings
    s.file_format = "OPEN_EXR"
    s.color_mode = "RGB"
    s.color_depth = "16"
    s.exr_codec = "ZIP"
    sc.view_settings.view_transform = "Standard"
    img.save_render(path, scene=sc)


def build_stars(stars, name="Stars"):
    """A6: the night dome's star catalog (bshapes.night_sky) as object "Stars": one 2 cm quad per star (SHD_Boullee_Stars
    draws it 1-3 px wide on screen whatever the distance). Col = star colour (sRGB); UV0 "Tex" = corner (+-1, +-1);
    UV1 "Light" = (flux: m = 0 -> 1, twinkle phase 0..1); UV2 "Id" = (7, mode STAR); UV3 "VL" = (kind: 0 field,
    1 Milky Way band, 2 cluster, reveal: A8 seconds into the star phase, -1 = always on)."""
    verts, faces, corners = [], [], ((-1, -1), (1, -1), (1, 1), (-1, 1))
    stars = [s_ if len(s_) > 5 else (*s_, -1.0) for s_ in stars]
    for (p, flux, c, ph, kind, _) in stars:
        d = V(p).normalized() if V(p).length > 1e-6 else V((0, 0, 1))
        t1 = d.orthogonal().normalized() * 0.01
        t2 = d.cross(t1).normalized() * 0.01
        base = len(verts)
        for (a, b) in corners:
            verts.append(tuple(V(p) + t1 * a + t2 * b))
        faces.append((base, base + 1, base + 2, base + 3))
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.update()
    col = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
    tex, light = me.uv_layers.new(name="Tex"), me.uv_layers.new(name="Light")
    ids, vl = me.uv_layers.new(name="Id"), me.uv_layers.new(name="VL")
    for fi, poly in enumerate(me.polygons):
        p, flux, c, ph, kind, rv = stars[fi]
        for k, li in enumerate(poly.loop_indices):
            vi = me.loops[li].vertex_index - fi * 4
            col.data[li].color_srgb = (*c, 1.0)
            tex.data[li].uv = corners[vi]
            light.data[li].uv = (flux, ph)
            ids.data[li].uv = (7.0, float(P.STAR))
            vl.data[li].uv = (float(kind), float(rv))
    me.color_attributes.active_color = col
    me.materials.append(bpy.data.materials.new("MAT_Boullee_Stars"))
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    print(f"STARS {name} {len(stars)}")
    return ob


def split_rings(vault, rings, centre, parts=None, objs=None):
    """A8: the vault object's faces [start, end) of each ring -> object "DomeRing_<k>" with its origin on the dome centre
    (Unity scales it about that pivot to fold / unfold the ring). Rings share their boundary edges in the vault mesh, so
    the closed dome is seamless; the faces left in the vault (none for a reveal dome) stay in the shell.
    C5M (dome_moat): parts[k] = [(buffer key, start, end), ...] more faces of ring k in other objects (objs[key]: the
    star holes / aperture sky in "fx", the aperture throat in "vx"); they join the ring and leave their object."""
    import bmesh

    def cut(ob, a, b, name):
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[f for i, f in enumerate(bm.faces) if not (a <= i < b)], context="FACES")
        nm = bpy.data.meshes.new(name)
        bm.to_mesh(nm)
        bm.free()
        nm.transform(__import__("mathutils").Matrix.Translation(-V(centre)))
        o = bpy.data.objects.new(nm.name, nm)
        o.location = V(centre)
        bpy.context.scene.collection.objects.link(o)
        return o

    out, drop = [], {}
    for k, (a, b, _, _) in enumerate(rings):
        ob = cut(vault, a, b, f"DomeRing_{k:02d}")
        extra = []
        for (key, pa, pb) in (parts[k] if parts else []):
            extra.append(cut(objs[key], pa, pb, f"DomeRing_{k:02d}_{key}"))
            drop.setdefault(key, set()).update(range(pa, pb))
        if extra:
            bpy.ops.object.select_all(action="DESELECT")
            for o in [ob] + extra:
                o.select_set(True)
            bpy.context.view_layer.objects.active = ob
            bpy.ops.object.join()
            ob = bpy.context.active_object
            ob.name = ob.data.name = f"DomeRing_{k:02d}"
        out.append(ob)
        print(f"RING {ob.name} faces {len(ob.data.polygons)}" + (f" (+{sum(pb - pa for (_, pa, pb) in parts[k])} from "
                                                                  f"{'/'.join(p_[0] for p_ in parts[k])})" if extra else ""))
    lo = min(a for a, _, _, _ in rings)
    hi = max(b for _, b, _, _ in rings)
    drop.setdefault(None, set()).update(range(lo, hi))
    for key, idx in drop.items():
        ob = vault if key is None else objs[key]
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[f for i, f in enumerate(bm.faces) if i in idx], context="FACES")
        bm.to_mesh(ob.data)
        bm.free()
    return out


def split_infills(lm, infills, prefix="Conceal_"):
    """C5M (S1): the light-mapped faces [start, end) of each concealed door's stone infill -> object "Conceal_<socketId>"
    (origin at the room's; same atlas as the shell). Baked with the wall closed; the style draws it on the door's
    ConcealPanel, which the reveal hides. The faces leave the light-mapped object (the shell keeps the opening)."""
    import bmesh
    out = []
    for (sock, a, b) in infills:
        bm = bmesh.new()
        bm.from_mesh(lm.data)
        bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[f for i, f in enumerate(bm.faces) if not (a <= i < b)], context="FACES")
        nm = bpy.data.meshes.new(f"{prefix}{sock}")
        bm.to_mesh(nm)
        bm.free()
        ob = bpy.data.objects.new(nm.name, nm)
        bpy.context.scene.collection.objects.link(ob)
        out.append(ob)
        print(f"INFILL {nm.name} faces {len(nm.polygons)}")
    if infills:
        drop = set(i for (_, a, b) in infills for i in range(a, b))
        bm = bmesh.new()
        bm.from_mesh(lm.data)
        bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[f for i, f in enumerate(bm.faces) if i in drop], context="FACES")
        bm.to_mesh(lm.data)
        bm.free()
    return out


def marker(name, c, n=(0, 0, 1)):
    b = G.Buf(name)
    n = V(n).normalized()
    t1 = n.orthogonal().normalized()
    t2 = n.cross(t1)
    pts = [V(c) + (t1 * math.cos(math.pi / 2 * i) + t2 * math.sin(math.pi / 2 * i)) * 0.02 for i in range(4)]
    b.poly(pts, "sky", [(0, 0)] * 4, n, P.UNLIT)
    return b.build()


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    level_json, room_id = os.path.abspath(argv[0]), argv[1]
    density = float(argv[argv.index("--density") + 1]) if "--density" in argv else 12.0
    samples = int(argv[argv.index("--samples") + 1]) if "--samples" in argv else 512
    t_start = time.time()
    with open(level_json, encoding="utf-8") as f:
        level = json.load(f)
    rooms = {r["roomId"]: r for r in level["rooms"]}
    # C5M: "<roomId>@<variant>" compiles a second look of the same room (its own BoulleeRooms.json entry, folder and
    # hash; e.g. Room_H1@Night, the dome hall entered from the crypt); the gameplay room is the part before the "@"
    base_id = room_id.split("@")[0]
    if base_id not in rooms:
        raise SystemExit(f"no room {base_id} in {level_json}")
    R = S.Room(rooms[base_id])
    R.level = level
    cfg = load_rooms_cfg(level["levelId"], room_id)
    tinted = P.apply_palette(cfg, f"{BH.ROOMS_DATA}: {level['levelId']}/{room_id}")
    if tinted:
        print(f"[boullee] {room_id}: palette overrides {tinted}")
    out = os.path.abspath(argv[argv.index("--out") + 1]) if "--out" in argv else os.path.join(
        ROOT, "Assets/_Project/Art/CompiledBoullee", level["levelId"], room_id)
    os.makedirs(out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    B = {k: G.Buf(k) for k in ("lm", "vx", "vault", "fx", "occ")}
    if R.hatches() and cfg.get("form", "box") not in S.HATCH_FORMS:
        raise ValueError(f"{room_id}: form {cfg.get('form', 'box')} does not cut ceiling hatches")
    if any(a.get("wall") != "Ceiling" for a in R.apertures) and cfg.get("form", "box") not in ("box", "vaultGallery"):
        raise ValueError(f"{R.id}: wall apertures are cut by the box / vaultGallery forms only")
    rig = S.FORMS[cfg.get("form", "box")](B, R, cfg)
    rig = L2.apply(B, R, cfg, rig)
    rects = B["lm"].chart_rects()
    # C5M (N5): a form may put the overhead parts in a separate "Roof" (light-mapped "roof" in the same atlas, unlit /
    # emissive "roof_fx" kept out of the bake like fx); it is exported as its own object, not joined into the shell
    roof_rects = B["roof"].chart_rects() if "roof" in B and not B["roof"].empty() else {}
    if set(roof_rects) & set(rects):
        raise ValueError(f"{room_id}: chart ids shared by the shell and the roof: {sorted(set(roof_rects) & set(rects))[:4]}")
    rects.update(roof_rects)
    res, dens, placement = G.pack_charts(rects, density)
    print(f"ATLAS {res} density {dens:.2f} texels/m, {len(rects)} charts, light-mapped area "
          f"{B['lm'].area() + (B['roof'].area() if roof_rects else 0):.0f} m2, vertex-lit {B['vx'].area():.0f} m2")
    objs = {"lm": B["lm"].build(placement, res)}
    for k in ("vx", "vault", "fx", "occ"):
        if not B[k].empty():
            objs[k] = B[k].build()
    roof = {}
    if roof_rects:
        roof["roof"] = B["roof"].build(placement, res)
    if "roof_fx" in B and not B["roof_fx"].empty():
        roof["roof_fx"] = B["roof_fx"].build()
        roof["roof_fx"].hide_render = True
    for o in [objs.get("vx"), objs.get("vault")]:
        if o is not None:
            o.data.set_sharp_from_angle(angle=math.radians(40))
    tris = {k: sum(len(p.vertices) - 2 for p in o.data.polygons) for k, o in list(objs.items()) + list(roof.items()) if k != "occ"}
    if "fx" in objs:
        objs["fx"].hide_render = True     # stars and the sky disc are not in the bake (the disc would close the oculus)
    tb = time.time()
    img, stats = bake([objs["lm"]] + ([roof["roof"]] if "roof" in roof else []), [objs["occ"]] if "occ" in objs else [],
                      [objs[k] for k in ("vx", "vault") if k in objs], rig, level, cfg, res, samples, objs)
    bake_s = time.time() - tb
    save_exr(img, os.path.join(out, "Light.exr"))
    if "fx" in objs:
        objs["fx"].hide_render = False
    if "roof_fx" in roof:
        roof["roof_fx"].hide_render = False
    if "occ" in objs:
        bpy.data.objects.remove(objs.pop("occ"))
    stars = build_stars(rig["stars"]) if rig.get("stars") else None
    sky_stars = build_stars(rig["sky_stars"], "SkyStars") if rig.get("sky_stars") else None
    cr = getattr(B["vx"], "_court_range", None)
    ls = (cfg.get("court") or {}).get("lightScale", 1.0)
    lu = (cfg.get("court") or {}).get("lightScaleUp", ls)
    if cr and (abs(ls - 1.0) > 1e-6 or abs(lu - 1.0) > 1e-6) and "vx" in objs:
        print(f"BAKE court light x{ls} (up x{lu}): {court_light_scale(objs['vx'], cr, ls, lu)} corners")
    sl = (cfg.get("court") or {}).get("sleeveLightScale", 1.0)
    if abs(sl - 1.0) > 1e-6 and "vx" in objs:
        n_ = sum(court_light_scale(objs["vx"], r_, sl) for r_ in getattr(B["vx"], "_sleeve_ranges", []))
        print(f"BAKE window sleeve light x{sl}: {n_} corners")
    blf = cfg.get("bookLightFloor", 0.0)
    if getattr(B["vx"], "_book_groups", None) and (max(blf[:2]) if isinstance(blf, list) else blf) > 0:
        tot, up = book_light_floor(objs["vx"], B["vx"]._book_groups, blf)
        print(f"BAKE book light floor {cfg['bookLightFloor']}: {up} of {tot} book corners raised")
    if B.get("dome_ring_parts") and any(p_[0] == "vx" for parts in B["dome_ring_parts"] for p_ in parts) \
            and B.get("fixture_parts"):
        raise ValueError(f"{room_id}: dome ring faces taken from vx and Stone_ fixture parts in one room (face ranges)")
    rings = split_rings(objs["vault"], B["dome_rings"], B["dome_centre"], B.get("dome_ring_parts"), objs) \
        if B.get("dome_rings") else []
    rings += split_infills(objs["lm"], B.get("infills", []))
    rings += split_infills(objs["vx"], B.get("fixture_parts", []), prefix="Stone_")
    for o in rings:
        a = o.data.color_attributes.get("Alb")
        if a is not None:
            o.data.color_attributes.remove(a)
        o.data.color_attributes.active_color = o.data.color_attributes["Col"]
        o.data.materials.append(bpy.data.materials.get("MAT_Boullee_Compiled") or bpy.data.materials.new("MAT_Boullee_Compiled"))
    if roof:
        bpy.ops.object.select_all(action="DESELECT")
        for o in roof.values():
            o.select_set(True)
        bpy.context.view_layer.objects.active = roof.get("roof") or roof["roof_fx"]
        if len(roof) > 1:
            bpy.ops.object.join()
        ro = bpy.context.active_object
        ro.name = ro.data.name = "Roof"
        ro.data.materials.clear()
        a = ro.data.color_attributes.get("Alb")
        if a is not None:
            ro.data.color_attributes.remove(a)
        ro.data.color_attributes.active_color = ro.data.color_attributes["Col"]
        ro.data.materials.append(bpy.data.materials.get("MAT_Boullee_Compiled") or bpy.data.materials.new("MAT_Boullee_Compiled"))
        rings.append(ro)
    markers = [marker(f"Opening_{sock}", c, n) for (sock, c, n) in R.openings()]
    markers += [marker("Axis_X", (1.0, 0.0, 0.5)), marker("Axis_Z", (0.0, 1.0, 0.5))]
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
    if not shell.data.materials:   # one slot (Unity assigns SHD_Boullee_Compiled; the importer creates no material)
        shell.data.materials.append(bpy.data.materials.new("MAT_Boullee_Compiled"))
    qa_dir = os.environ.get("BOULLEE_QA_DIR")
    if qa_dir:      # A4 QA gate (asset-qa): a copy of the shell as exported, checked by Tools/Blender/ch5/qa_asset.py
        os.makedirs(qa_dir, exist_ok=True)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(qa_dir, f"{level['levelId']}_{room_id}.blend"), copy=True)
    bpy.ops.object.select_all(action="DESELECT")
    shell.select_set(True)
    for o in markers + rings + [x for x in (stars, sky_stars) if x is not None]:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, "Room.fbx"), use_selection=True,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", bake_space_transform=True, use_tspace=False,
                             colors_type="SRGB", path_mode="STRIP", use_custom_props=False)
    manifest = dict(levelId=level["levelId"], roomId=room_id, hash=BH.input_hash(level_json, room_id),
                    styleVersion=BH.STYLE_VERSION, scriptVersion=BH.script_version(), form=cfg.get("form", "box"),
                    lightmap=res, texelsPerMetre=round(dens, 2), charts=len(rects),
                    lightMappedArea=round(B["lm"].area()), vertexLitArea=round(B["vx"].area()),
                    triangles=sum(tris.values()), partTriangles=tris, hiddenFixtures=rig.get("hidden_fixtures", []),
                    hiddenParts=rig.get("hidden_parts", []),
                    openings=[o[0] for o in R.openings()], size=dict(x=R.sx, y=R.H, z=R.sy),
                    report=rig.get("report", {}), bakeStats=stats,
                    samples=samples, bakeSeconds=round(bake_s, 1), totalSeconds=round(time.time() - t_start, 1))
    if rig.get("realtime_sun"):
        manifest["realtimeSun"] = True
    if cfg.get("night"):
        manifest["night"] = True
    if "shellSun" in cfg:      # C5M N5: the shell's share of the real-time (mirror) sun; the room stays a shadow hall
        manifest["shellSun"] = float(cfg["shellSun"])
    if "envFloor" in cfg:      # C5M N5: per-room probe-reflection floor (default 0.25 day / 0.04 night, BoulleeLevelStyle)
        manifest["envFloor"] = float(cfg["envFloor"])
    if cfg.get("variantDoors"):
        manifest["variantDoors"] = list(cfg["variantDoors"])
    if stars is not None:
        import statistics
        fl = sorted(s_[1] for s_ in rig["stars"])
        manifest["starStats"] = dict(count=len(fl), fluxMedian=round(statistics.median(fl), 5), fluxMax=round(fl[-1], 3),
                                     brighterThanMag2=sum(1 for f_ in fl if f_ > 10 ** -0.8),
                                     band=sum(1 for s_ in rig["stars"] if s_[4] == 1),
                                     clusters=sum(1 for s_ in rig["stars"] if s_[4] == 2))
    if rig.get("sun"):
        t = sun_travel(level, cfg)
        manifest["sunTravel"] = dict(x=round(t.x, 5), y=round(t.z, 5), z=round(t.y, 5))   # Unity axes
    with open(os.path.join(out, "manifest.json"), "w") as f:
        json.dump(manifest, f, indent=1)
    print("COMPILED", json.dumps(manifest))


if __name__ == "__main__":
    main()
