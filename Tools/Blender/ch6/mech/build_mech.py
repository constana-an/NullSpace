"""C6-MECH: chapter 6 mechanism parts in the SnowInn style (crate, power plaque, shoji frames, standing gate,
per-strip ice rails). Headless:

  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 \
      -P Tools/Blender/ch6/mech/build_mech.py [-- --only crate,plaque,shoji,gate,rails] [--fast]

Writes FBX + baked albedo textures to Assets/_Project/Art/Models/Parts/SnowInnMech/, Materials.json (recipes, read by
ArtParts) and Tools/Blender/ch6/mech/mech.blend (all sources, one collection per part) + BuildReport.json.

Coordinates in this file are written in Unity terms (x East, y up, z North) and converted with U(); the FBX export
settings are the SnowInn compilers' (igeom.export_fbx: Blender x = Unity x, Blender y = Unity z, Blender z = Unity y).
No text in any mesh, no collision meshes (collision stays in the level JSON / generator).

Textures: each hero part (crate, plaque, shoji, gate) is smart-unwrapped and gets one baked albedo map: procedural
wood / iron / rope / brass / stone / snow materials baked as DIFFUSE colour, multiplied by a baked AO pass, so the
contact shading travels with the part (the crate moves; the gate stands in a lightmap-free exterior). The ice rails are
thin strips: box-mapped UVs in metres on a tileable wood map.
"""
import json
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", "..", ".."))
PACK = "SnowInnMech"
OUT = os.path.join(ROOT, "Assets", "_Project", "Art", "Models", "Parts", PACK)
TEX = os.path.join(OUT, "Textures")
LEVELS = os.path.join(ROOT, "Assets", "_Project", "Data", "Levels")

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ONLY = set(ARGS[ARGS.index("--only") + 1].split(",")) if "--only" in ARGS else None
FAST = "--fast" in ARGS

REPORT = {"parts": {}}
RECIPES = {}


# ----------------------------------------------------------------------------------------------------------- basics

def U(x, y, z):
    """Unity (x, y up, z north) -> Blender (x, y north, z up)."""
    return Vector((x, z, y))


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.unit_settings.system = "METRIC"
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 4 if FAST else 8
    sc.render.bake.margin = 6


def hexc(h, a=1.0):
    h = h.lstrip("#")
    srgb = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    lin = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in srgb]
    return (*lin, a)


def collection(name):
    col = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(col)
    return col


def link(ob, col):
    for c in ob.users_collection:
        c.objects.unlink(ob)
    col.objects.link(ob)


def box(name, lo, hi, mat, bevel=0.0, seg=1, col=None):
    """Axis-aligned box between Unity-space corners lo / hi, optional bevel (applied)."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    a, b = U(*lo), U(*hi)
    c = (a + b) * 0.5
    s = Vector((abs(b.x - a.x), abs(b.y - a.y), abs(b.z - a.z)))
    for v in bm.verts:
        v.co = Vector((c.x + v.co.x * s.x, c.y + v.co.y * s.y, c.z + v.co.z * s.z))
    if bevel > 0:
        bv = min(bevel, min(s) * 0.45)
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bv, segments=seg, affect="EDGES", profile=0.5)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    (col or bpy.context.scene.collection).objects.link(ob)
    me.materials.append(mat)
    return ob


def prism(name, pts_xy, z0, z1, mat, col=None, axis="x"):
    """Extruded polygon: pts in the (y up, z) plane extruded along Unity x from z0 to z1 (axis='x'), or pts in the
    (x, y) plane extruded along Unity z (axis='z')."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    ring0, ring1 = [], []
    for p in pts_xy:
        if axis == "x":
            ring0.append(bm.verts.new(U(z0, p[0], p[1])))
            ring1.append(bm.verts.new(U(z1, p[0], p[1])))
        else:
            ring0.append(bm.verts.new(U(p[0], p[1], z0)))
            ring1.append(bm.verts.new(U(p[0], p[1], z1)))
    n = len(pts_xy)
    bm.faces.new(ring0[::-1])
    bm.faces.new(ring1)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new([ring0[i], ring0[j], ring1[j], ring1[i]])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    (col or bpy.context.scene.collection).objects.link(ob)
    me.materials.append(mat)
    return ob


def torus_half(name, center, major, minor, axis_normal, mat, col=None, seg=10, ring=6, arc=math.pi):
    """Half torus (rope loop) in Unity space; axis_normal = loop plane normal ('z' or 'x'), opening downwards."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    rings = []
    for i in range(seg + 1):
        t = math.pi * 0.5 - arc * 0.5 + arc * i / seg   # top arc, symmetric around +y
        cx, cy = math.cos(t) * major, math.sin(t) * major
        rr = []
        for k in range(ring):
            a = 2 * math.pi * k / ring
            off = Vector((math.cos(t), math.sin(t))) * (math.cos(a) * minor)
            d = math.sin(a) * minor
            if axis_normal == "z":
                p = (center[0] + cx + off.x, center[1] + cy + off.y, center[2] + d)
            else:
                p = (center[0] + d, center[1] + cy + off.y, center[2] + cx + off.x)
            rr.append(bm.verts.new(U(*p)))
        rings.append(rr)
    for i in range(seg):
        for k in range(ring):
            k2 = (k + 1) % ring
            bm.faces.new([rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]])
    bm.faces.new(rings[0][::-1])
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    (col or bpy.context.scene.collection).objects.link(ob)
    me.materials.append(mat)
    return ob


def join(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = ob.data.name = name
    return ob


def export_fbx(path, objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE", bake_space_transform=True,
                             use_tspace=False, colors_type="SRGB", path_mode="STRIP", use_custom_props=False)


def tris(objs):
    return sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs)


# ----------------------------------------------------------------------------------------- procedural bake materials

def proc_mat(name, kind, c1, c2, scale=1.0, grain="x"):
    """A procedural look used only for baking: wood (bands along `grain`), iron, rope, brass, stone, snow, plain."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = 0.7
    nt.links.new(bsdf.outputs[0], out.inputs[0])
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping")
    nt.links.new(tc.outputs["Object"], mp.inputs["Vector"])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].color = hexc(c1)
    ramp.color_ramp.elements[1].color = hexc(c2)
    nt.links.new(ramp.outputs[0], bsdf.inputs["Base Color"])
    if kind == "wood":
        # bands across the grain direction, wobbled by noise; fine fibre noise stretched along the grain
        sx = {"x": (0.12, 1, 1), "y": (1, 0.12, 1), "z": (1, 1, 0.12)}[grain]   # Blender axes
        mp.inputs["Scale"].default_value = (sx[0] * scale, sx[1] * scale, sx[2] * scale)
        noise = nt.nodes.new("ShaderNodeTexNoise")
        noise.inputs["Scale"].default_value = 3.0
        noise.inputs["Detail"].default_value = 6.0
        nt.links.new(mp.outputs[0], noise.inputs["Vector"])
        wave = nt.nodes.new("ShaderNodeTexWave")
        wave.wave_type = "RINGS"
        wave.inputs["Scale"].default_value = 9.0
        wave.inputs["Distortion"].default_value = 6.0
        wave.inputs["Detail"].default_value = 3.0
        nt.links.new(mp.outputs[0], wave.inputs["Vector"])
        fib = nt.nodes.new("ShaderNodeTexNoise")
        fib.inputs["Scale"].default_value = 60.0
        fib.inputs["Detail"].default_value = 2.0
        nt.links.new(mp.outputs[0], fib.inputs["Vector"])
        mix = nt.nodes.new("ShaderNodeMath")
        mix.operation = "MULTIPLY_ADD"
        nt.links.new(wave.outputs["Fac"], mix.inputs[0])
        mix.inputs[1].default_value = 0.55
        nt.links.new(fib.outputs["Fac"], mix.inputs[2])
        mix2 = nt.nodes.new("ShaderNodeMath")
        mix2.operation = "MULTIPLY"
        mix2.inputs[1].default_value = 0.85
        nt.links.new(mix.outputs[0], mix2.inputs[0])
        nt.links.new(mix2.outputs[0], ramp.inputs["Fac"])
        ramp.color_ramp.elements[0].position = 0.25
        ramp.color_ramp.elements[1].position = 0.85
    elif kind == "rope":
        mp.inputs["Scale"].default_value = (scale, scale, scale)
        wave = nt.nodes.new("ShaderNodeTexWave")
        wave.wave_type = "BANDS"
        wave.bands_direction = "DIAGONAL"
        wave.inputs["Scale"].default_value = 40.0
        nt.links.new(mp.outputs[0], wave.inputs["Vector"])
        nt.links.new(wave.outputs["Fac"], ramp.inputs["Fac"])
    else:
        mp.inputs["Scale"].default_value = (scale, scale, scale)
        noise = nt.nodes.new("ShaderNodeTexNoise")
        noise.inputs["Scale"].default_value = {"iron": 14.0, "brass": 9.0, "stone": 6.0, "snow": 3.0}.get(kind, 5.0)
        noise.inputs["Detail"].default_value = 8.0
        noise.inputs["Roughness"].default_value = 0.65
        nt.links.new(mp.outputs[0], noise.inputs["Vector"])
        nt.links.new(noise.outputs["Fac"], ramp.inputs["Fac"])
        ramp.color_ramp.elements[0].position = 0.35
        ramp.color_ramp.elements[1].position = 0.7
    return m


def export_mat(name, image=None, color="#FFFFFF"):
    """The material that ships in the FBX: an image-textured Principled (the albedo bake), or a plain colour."""
    if image is None and name in bpy.data.materials:
        return bpy.data.materials[name]   # shared plain slot (ShojiCue in both shoji FBX): one name, no ".001"
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = 0.75
    if image is not None:
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = image
        nt.links.new(t.outputs[0], bsdf.inputs["Base Color"])
    else:
        bsdf.inputs["Base Color"].default_value = hexc(color)
    return m


def bake_albedo(ob, size, tex_name, ao_floor=0.42, ao_dist=0.25):
    """Smart-unwrap `ob`, bake its procedural materials' colour and AO into one sRGB map (albedo x AO) and return the
    saved image. Every slot of `ob` gets the bake target node active."""
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.006, area_weight=0.0, scale_to_bounds=True)
    bpy.ops.object.mode_set(mode="OBJECT")
    col_img = bpy.data.images.new(tex_name + "_col", size, size, alpha=False, float_buffer=True)
    ao_img = bpy.data.images.new(tex_name + "_ao", size, size, alpha=False, float_buffer=True)
    sc = bpy.context.scene
    for img, kind in ((col_img, "DIFFUSE"), (ao_img, "AO")):
        for slot in ob.material_slots:
            nt = slot.material.node_tree
            node = nt.nodes.get("BakeTarget") or nt.nodes.new("ShaderNodeTexImage")
            node.name = "BakeTarget"
            node.image = img
            nt.nodes.active = node
        if kind == "DIFFUSE":
            sc.render.bake.use_pass_direct = False
            sc.render.bake.use_pass_indirect = False
            sc.render.bake.use_pass_color = True
            bpy.ops.object.bake(type="DIFFUSE", pass_filter={"COLOR"}, margin=6)
        else:
            sc.cycles.samples = 16 if FAST else 48
            sc.world = sc.world or bpy.data.worlds.new("W")
            sc.world.light_settings.distance = ao_dist
            bpy.ops.object.bake(type="AO", margin=6)
            sc.cycles.samples = 4 if FAST else 8
    import numpy as np
    c = np.array(col_img.pixels[:]).reshape(-1, 4)
    a = np.array(ao_img.pixels[:]).reshape(-1, 4)[:, :1]
    rgb = c[:, :3] * (ao_floor + (1.0 - ao_floor) * a)
    rgb = np.where(rgb <= 0.0031308, rgb * 12.92, 1.055 * np.power(np.clip(rgb, 0, None), 1 / 2.4) - 0.055)
    final = bpy.data.images.new(tex_name, size, size, alpha=False)
    px = np.concatenate([np.clip(rgb, 0, 1), np.ones((rgb.shape[0], 1))], axis=1)
    final.pixels[:] = px.ravel()
    final.filepath_raw = os.path.join(TEX, tex_name + ".png")
    final.file_format = "PNG"
    final.save()
    bpy.data.images.remove(col_img)
    bpy.data.images.remove(ao_img)
    final.colorspace_settings.name = "sRGB"
    return final


def ship(ob, mat_name, image):
    """Replace all slots of `ob` with the single shipping material (the bake)."""
    m = export_mat(mat_name, image)
    ob.data.materials.clear()
    ob.data.materials.append(m)
    RECIPES[mat_name] = {"baseColorSRGB": "#FFFFFF", "smoothness": 0.22, "metallic": 0, "emissionMultiplier": 0,
                         "baseMap": "Textures/" + os.path.basename(image.filepath_raw)}


# ----------------------------------------------------------------------------------------------------------- palette

WOOD_HONEY = ("#A8743F", "#D4A066")     # crate planks: light, warm (lifts off dark floors and tatami)
WOOD_BATTEN = ("#6E4527", "#9A6A40")
WOOD_DARK = ("#2E211B", "#4A3426")      # #3A2A24 Navy-brown family (gate posts, plaque)
WOOD_FRAME = ("#4B3426", "#6B4B38")     # shoji frames, #6B4B38 light-wood family
IRON = ("#1E1D22", "#3A3840")
ROPE = ("#9C8452", "#CDB47C")
BRASS = ("#8E6A34", "#C9A15A")
STONE = ("#5A5C68", "#80828E")
SNOW = ("#C9CCDC", "#EEF0F8")
ROOF = ("#2B2B33", "#40404A")


# ------------------------------------------------------------------------------------------------------------ crate

def build_crate():
    """1.0 m push crate, exactly +-0.5 on every axis (ArtParts objectId swap checks the bounds): honey cedar planks
    with grooves, darker corner battens, iron corner caps, straw-rope grips set into two faces, a lid with two
    battens. One mesh (the swap takes one), one baked map."""
    col = collection("Crate")
    planks = proc_mat("P_CratePlankX", "wood", *WOOD_HONEY, scale=1.4, grain="x")
    planks_y = proc_mat("P_CratePlankY", "wood", *WOOD_HONEY, scale=1.4, grain="y")
    planks_z = proc_mat("P_CratePlankZ", "wood", *WOOD_HONEY, scale=1.4, grain="z")
    batten = proc_mat("P_CrateBatten", "wood", *WOOD_BATTEN, scale=1.6, grain="z")
    iron = proc_mat("P_CrateIron", "iron", *IRON, scale=2.0)
    rope = proc_mat("P_CrateRope", "rope", *ROPE, scale=1.0)
    core = proc_mat("P_CrateCore", "wood", "#3A2618", "#523522", scale=1.0)
    parts = []
    H = 0.5
    parts.append(box("Core", (-0.47, -0.47, -0.47), (0.47, 0.47, 0.47), core, col=col))
    # side planks: three per face, a 12 mm groove between; faces +-x carry rope grips (planks set back)
    for axis in ("x", "z"):
        for sgn in (-1, 1):
            grip = axis == "x"
            outer = 0.478 if grip else 0.488
            for k in range(3):
                y0, y1 = -0.44 + k * 0.296, -0.44 + k * 0.296 + 0.284
                if axis == "x":
                    lo, hi = (sgn * 0.46, y0, -0.44), (sgn * outer, y1, 0.44)
                    m = planks_y   # Blender y = Unity z: grain along the face's width
                else:
                    lo, hi = (-0.44, y0, sgn * 0.46), (0.44, y1, sgn * outer)
                    m = planks
                parts.append(box(f"Plank_{axis}{sgn}_{k}", lo, hi, m, col=col))
    # lid and bottom: three planks along x, two cross battens on the lid
    for sgn in (-1, 1):
        for k in range(3):
            z0, z1 = -0.44 + k * 0.296, -0.44 + k * 0.296 + 0.284
            parts.append(box(f"Lid_{sgn}_{k}", (-0.44, sgn * 0.46, z0), (0.44, sgn * 0.488, z1), planks,
                             col=col))
    for x in (-0.25, 0.25):
        parts.append(box(f"LidBatten_{x}", (x - 0.055, 0.488, -0.43), (x + 0.055, 0.5, 0.43), planks_y,
                         bevel=0.005, col=col))
    # corner battens on the 12 edges (to the bounding box)
    t = 0.07
    for sx in (-1, 1):
        for sz in (-1, 1):
            parts.append(box(f"PostV_{sx}{sz}", (sx * H - (t if sx > 0 else -t), -0.395, sz * H - (t if sz > 0 else -t)),
                             (sx * H, 0.395, sz * H), batten, bevel=0.008, col=col))
        for sy in (-1, 1):
            parts.append(box(f"RailX_{sx}{sy}", (-0.395, sy * H - (t if sy > 0 else -t), sx * H - (t if sx > 0 else -t)),
                             (0.395, sy * H, sx * H), batten, bevel=0.008, col=col))
            parts.append(box(f"RailZ_{sx}{sy}", (sx * H - (t if sx > 0 else -t), sy * H - (t if sy > 0 else -t), -0.395),
                             (sx * H, sy * H, 0.395), batten, bevel=0.008, col=col))
    # iron corner caps: a cube corner of 0.1 m
    c = 0.105
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (-1, 1):
                lo = (sx * H - (c if sx > 0 else -c), sy * H - (c if sy > 0 else -c), sz * H - (c if sz > 0 else -c))
                parts.append(box(f"Corner_{sx}{sy}{sz}", lo, (sx * H, sy * H, sz * H), iron, col=col))
    # rope grips on +-x: a half loop in the face, inside the bounds, and two iron cleats
    for sgn in (-1, 1):
        x = sgn * 0.484
        parts.append(torus_half(f"Rope_{sgn}", (x, 0.08, 0.0), 0.15, 0.016, "x", rope, col=col, seg=10, ring=6))
        for z in (-0.15, 0.15):
            parts.append(box(f"Cleat_{sgn}_{z}", (sgn * 0.476, 0.03, z - 0.035), (sgn * 0.494, 0.13, z + 0.035), iron,
                             col=col))
    ob = join(parts, "SM_SnowInnMech_Crate_100")
    bb = [ob.matrix_world @ Vector(v) for v in ob.bound_box]
    ext = [max(v[i] for v in bb) - min(v[i] for v in bb) for i in range(3)]
    img = bake_albedo(ob, 1024, "T_SnowInnMech_Crate")
    ship(ob, "M_SnowInnMech_Crate", img)
    path = os.path.join(OUT, "SM_SnowInnMech_Crate_100.fbx")
    export_fbx(path, [ob])
    REPORT["parts"]["SM_SnowInnMech_Crate_100"] = {"tris": tris([ob]), "extent_m": [round(e, 4) for e in ext]}


# ------------------------------------------------------------------------------------------------------ power plaque

def build_plaque():
    """The board of the SnowInn power sign (SnowInnLevelStyle.Mech SnowInnPowerLook, in place of the Greybox ivory
    board): a dark cedar plaque with brass nails and an iron bezel round the lamp. The style adds the door glyph
    (Glyph_JambL / JambR / Head, in the target door's frame colour: lacquer red for a reconfigurable door, brass for a
    fixed one) and the lamp lens (PowerIndicator: peach when the door is powered, the same lens as the door-head lamp).
    Sign space: x across, y = the tray's up in its face, +z into the surface (the floor is at z = +0.01)."""
    col = collection("Plaque")
    wood = proc_mat("P_PlaqueWood", "wood", *WOOD_DARK, scale=2.0, grain="x")
    brass = proc_mat("P_PlaqueBrass", "brass", *BRASS, scale=3.0)
    iron = proc_mat("P_PlaqueIron", "iron", *IRON, scale=3.0)
    parts = [box("Board", (-0.32, -0.32, -0.006), (0.32, 0.32, 0.01), wood, bevel=0.01, seg=2, col=col)]
    # the door glyph is built by the style (SnowInnPowerLook: brass, or lacquer red for a reconfigurable target)
    # iron bezel round the lamp (lamp: 0.22 x 0.045, centre y 0.215, z -0.035..-0.005)
    for (lo, hi) in (((-0.15, 0.185, -0.03), (0.15, 0.192, 0.0)), ((-0.15, 0.238, -0.03), (0.15, 0.245, 0.0)),
                     ((-0.15, 0.192, -0.03), (-0.115, 0.238, 0.0)), ((0.115, 0.192, -0.03), (0.15, 0.238, 0.0))):
        parts.append(box("Bezel", lo, hi, iron, bevel=0.003, col=col))
    # four brass nail heads
    for x in (-0.27, 0.27):
        for y in (-0.27, 0.27):
            parts.append(box("Nail", (x - 0.012, y - 0.012, -0.009), (x + 0.012, y + 0.012, -0.006), brass, col=col))
    ob = join(parts, "SM_SnowInnMech_PowerPlaque")
    img = bake_albedo(ob, 512, "T_SnowInnMech_PowerPlaque", ao_dist=0.05)
    ship(ob, "M_SnowInnMech_PowerPlaque", img)
    export_fbx(os.path.join(OUT, "SM_SnowInnMech_PowerPlaque.fbx"), [ob])
    REPORT["parts"]["SM_SnowInnMech_PowerPlaque"] = {"tris": tris([ob])}


# -------------------------------------------------------------------------------------------------------------- shoji

KUMIKO_CELL = (0.25, 2.6 / 6.0)   # also SHD_SnowInn_ShojiPaper _Cell (SnowInnLevelStyle.Mech): bars over the drawn lines


def build_shoji(width, height=2.6):
    """A shoji wall in the panel's frame (x right seen from the room, y up, origin = paper centre, room side = -z;
    the paper renderer spans z -0.03..-0.01): outer frame (kamachi), leaf stiles every 1.5 / 1.75 m, a kumiko grid on
    the KUMIKO_CELL lines in front of the paper, a low kick rail, and `ShojiCueRim`, a separate thin bead round the
    opening that SnowInnShojiPresenter warms when a carried lantern comes near an unlit, lightable panel."""
    name = f"SM_SnowInnMech_Shoji_{int(width * 100)}x{int(height * 100)}"
    col = collection(name)
    frame = proc_mat(f"P_{name}_Frame", "wood", *WOOD_FRAME, scale=1.8, grain="z")
    frame_x = proc_mat(f"P_{name}_FrameX", "wood", *WOOD_FRAME, scale=1.8, grain="x")
    kumiko = proc_mat(f"P_{name}_Kumiko", "wood", "#5E4331", "#7A5A42", scale=2.5, grain="z")
    hw, hh = width * 0.5, height * 0.5
    post, head, sill = 0.08, 0.09, 0.13
    parts = [
        box("PostL", (-hw, -hh, -0.065), (-hw + post, hh, 0.0), frame, bevel=0.008, col=col),
        box("PostR", (hw - post, -hh, -0.065), (hw, hh, 0.0), frame, bevel=0.008, col=col),
        box("Head", (-hw + post, hh - head, -0.07), (hw - post, hh, 0.0), frame_x, bevel=0.008, col=col),
        box("Sill", (-hw + post, -hh, -0.07), (hw - post, -hh + sill, 0.0), frame_x, bevel=0.008, col=col),
    ]
    leaves = 2 if width < 5 else 4
    stiles = [(-hw + width * i / leaves) for i in range(1, leaves)]
    for i, x in enumerate(stiles):
        parts.append(box(f"Stile_{i}", (x - 0.028, -hh + sill + 0.022, -0.058), (x + 0.028, hh - head - 0.022, -0.026), frame,
                         bevel=0.005, col=col))
    cx, cy = KUMIKO_CELL
    k = 1
    while k * cx < hw - post - 0.02:
        for x in (-k * cx, k * cx):
            if all(abs(x - s) > 0.05 for s in stiles):
                parts.append(box(f"KV_{x:.2f}", (x - 0.009, -hh + sill + 0.022, -0.046), (x + 0.009, hh - head - 0.022, -0.03),
                                 kumiko, col=col))
        k += 1
    if all(abs(s) > 0.05 for s in stiles):
        parts.append(box("KV_0", (-0.009, -hh + sill + 0.022, -0.046), (0.009, hh - head - 0.022, -0.03), kumiko, col=col))
    k = -int(hh / cy) + 1
    while k * cy < hh - 0.02:
        y = k * cy
        if -hh + sill + 0.05 < y < hh - head - 0.05:
            parts.append(box(f"KH_{k}", (-hw + post + 0.022, y - 0.009, -0.044), (hw - post - 0.022, y + 0.009, -0.028), kumiko,
                             col=col))
        k += 1
    ob = join(parts, name)
    img = bake_albedo(ob, 1024, f"T_SnowInnMech_Shoji_{int(width * 100)}", ao_dist=0.06)
    ship(ob, "M_SnowInnMech_Shoji_%d" % int(width * 100), img)
    # the cue bead: a 22 mm ring just inside the frame, 6 mm proud of it (its own slot; ArtParts draws it unlit)
    cue = proc_mat("P_Cue", "plain", "#3A2A24", "#3A2A24")
    ring = [
        box("CueL", (-hw + post, -hh + sill, -0.075), (-hw + post + 0.022, hh - head, -0.034), cue, col=col),
        box("CueR", (hw - post - 0.022, -hh + sill, -0.075), (hw - post, hh - head, -0.034), cue, col=col),
        box("CueT", (-hw + post + 0.022, hh - head - 0.022, -0.075), (hw - post - 0.022, hh - head, -0.034), cue, col=col),
        box("CueB", (-hw + post + 0.022, -hh + sill, -0.075), (hw - post - 0.022, -hh + sill + 0.022, -0.034), cue, col=col),
    ]
    cue_ob = join(ring, "ShojiCueRim")
    box_uv(cue_ob)   # solid unlit colour, but every mesh ships a UV map (asset QA)
    cue_ob.data.materials.clear()
    cue_ob.data.materials.append(export_mat("M_SnowInnMech_ShojiCue", color="#3A2A24"))
    RECIPES["M_SnowInnMech_ShojiCue"] = {"baseColorSRGB": "#3A2A24", "smoothness": 0.3, "metallic": 0,
                                       "emissionMultiplier": 0, "baseMap": None}   # ArtParts draws it unlit
    export_fbx(os.path.join(OUT, name + ".fbx"), [ob, cue_ob])
    REPORT["parts"][name] = {"tris": tris([ob, cue_ob])}


# --------------------------------------------------------------------------------------------------------------- gate

def build_gate():
    """A kabuki-mon (冠木門) for the standing doors, in the door's frame (x = tangent, y up, z = facing = front face's
    side; origin = sill midpoint on the centre plane). The 2.2 m opening stays clear: posts start at |x| = 1.10, the
    head rail at y = 2.20. Generated frame halves (colliders 1.10-1.32 x 0..2.42, 0.1 m each side of the plane) sit
    inside the posts. Sub-meshes:
      Gate_Main        back post halves, head rail (nuki), kabuki beam, gable roof + snow, stone footings
      Gate_PostFront   front post halves - for doors whose two faces are both Fixed (frame halves hidden)
      Gate_Backing     wood behind a red (reconfigurable) front frame half instead: it wraps the half's outer face
                       (the side seen edge-on from COURT's entrance) and leaves its lacquer framing the opening
    ArtParts drops the one a door does not use. The door tags (DoorNameplate) are moved by the style into the clear
    band between the head rail and the kabuki beam (y 2.45-3.22), back to back, as the gate's name plaques."""
    col = collection("Gate")
    post_m = proc_mat("P_GatePost", "wood", *WOOD_DARK, scale=1.2, grain="z")
    beam_m = proc_mat("P_GateBeam", "wood", *WOOD_DARK, scale=1.2, grain="x")
    roof_m = proc_mat("P_GateRoof", "iron", *ROOF, scale=1.5)
    snow_m = proc_mat("P_GateSnow", "snow", *SNOW, scale=0.8)
    stone_m = proc_mat("P_GateStone", "stone", *STONE, scale=2.0)
    iron_m = proc_mat("P_GateIron", "iron", *IRON, scale=3.0)
    PI, PO = 1.10, 1.38          # post inner / outer |x|
    D = 0.14                     # post half depth
    TOP = 3.45                   # kabuki beam top
    main, front, backing = [], [], []
    for s in (-1, 1):
        lo_x, hi_x = (PI, PO) if s > 0 else (-PO, -PI)
        main.append(box(f"PostBack_{s}", (lo_x, 0.0, -D), (hi_x, TOP - 0.2, 0.0), post_m, bevel=0.012, col=col))
        front.append(box(f"PostFront_{s}", (lo_x, 0.0, 0.0), (hi_x, TOP - 0.2, D), post_m, bevel=0.012, col=col))
        bx0, bx1 = (1.32, 1.46) if s > 0 else (-1.46, -1.32)
        backing.append(box(f"Backing_{s}", (bx0, 0.004, 0.003), (bx1, TOP - 0.21, D - 0.02), post_m, bevel=0.01, col=col))
        # stone footing and an iron foot band
        fx0, fx1 = (PI + 0.006, PO + 0.07) if s > 0 else (-PO - 0.07, -PI - 0.006)
        main.append(box(f"Footing_{s}", (fx0, -0.02, -D - 0.06), (fx1, 0.10, D + 0.06), stone_m, bevel=0.02, seg=2,
                        col=col))
        bx0b, bx1b = (PI + 0.003, PO + 0.008) if s > 0 else (-PO - 0.008, -PI - 0.003)
        main.append(box(f"FootBand_{s}", (bx0b, 0.10, -D - 0.008), (bx1b, 0.22, D + 0.008), iron_m, bevel=0.004,
                        col=col))
    # head rail (nuki) over the opening, back half (+ front half when both faces are fixed: it is in Gate_PostFront)
    main.append(box("Nuki", (-PO - 0.06, 2.20, -0.11), (PO + 0.06, 2.44, 0.002), beam_m, bevel=0.01, col=col))
    front.append(box("NukiFront", (-PO - 0.06, 2.20, -0.002), (PO + 0.06, 2.44, 0.11), beam_m, bevel=0.01, col=col))
    backing.append(box("NukiCap", (-PO - 0.04, 2.42, 0.003), (PO + 0.04, 2.50, 0.105), beam_m, bevel=0.01, col=col))
    # kabuki beam passing over the posts with a short overhang, iron caps on the ends
    main.append(box("Kabuki", (-1.85, TOP - 0.22, -0.13), (1.85, TOP, 0.13), beam_m, bevel=0.015, seg=2, col=col))
    for s in (-1, 1):
        main.append(box(f"KabukiCap_{s}", (s * 1.835 - (0.03 if s > 0 else -0.03), TOP - 0.23, -0.14),
                        (s * 1.865, TOP + 0.01, 0.14), iron_m, bevel=0.004, col=col))
    # short struts and a ridge beam carrying a small gable roof (ridge along x)
    for s in (-1, 1):
        main.append(box(f"Strut_{s}", (s * 1.25 - 0.06, TOP, -0.06), (s * 1.25 + 0.06, TOP + 0.32, 0.06), post_m,
                        bevel=0.008, col=col))
    main.append(box("Ridge", (-2.05, TOP + 0.3, -0.07), (2.05, TOP + 0.44, 0.07), beam_m, bevel=0.01, col=col))
    eave, rise, run = TOP + 0.02, 0.48, 0.92
    th = 0.06
    for s in (-1, 1):
        # one roof slope: a thin slab from the ridge down to the eave on side s (z), extruded along x
        pts = [(eave, s * run), (eave + th, s * run), (eave + rise + th, 0.0), (eave + rise, 0.0)]
        main.append(prism(f"Roof_{s}", pts, -2.15, 2.15, roof_m, col=col, axis="x"))
        snow_pts = [(eave + th - 0.01, s * (run + 0.04)), (eave + th + 0.10, s * (run + 0.02)),
                    (eave + rise + th + 0.15, 0.0), (eave + rise + th - 0.005, 0.0)]
        main.append(prism(f"Snow_{s}", snow_pts, -2.12, 2.12, snow_m, col=col, axis="x"))
        # drooping snow lip along the eave
        main.append(box(f"SnowLip_{s}", (-2.1, eave - 0.06, s * run - 0.07), (2.1, eave + th + 0.1, s * run + 0.07),
                        snow_m, bevel=0.05, seg=3, col=col))
    main.append(box("SnowRidge", (-2.135, eave + rise + th, -0.16), (2.135, eave + rise + th + 0.2, 0.16), snow_m,
                    bevel=0.08, seg=3, col=col))
    # bargeboards on both gable ends
    for sx in (-1, 1):
        for s in (-1, 1):
            pts = [(eave - 0.08, s * (run + 0.02)), (eave + 0.02, s * (run + 0.02)), (eave + rise + 0.1, s * 0.003),
                   (eave + rise, s * 0.003)]   # apex 3 mm off the roof slabs' apex face (QA z-fighting)
            x0 = sx * 2.15
            main.append(prism(f"Barge_{sx}_{s}", pts, x0 - 0.025, x0 + 0.025, beam_m, col=col, axis="x"))
    allp = main + front + backing
    ob = join(allp, "GateAll")
    img = bake_albedo(ob, 1024, "T_SnowInnMech_Gate", ao_dist=0.4)
    ship(ob, "M_SnowInnMech_Gate", img)
    REPORT["parts"]["SM_SnowInnMech_Gate"] = {"tris": tris([ob])}
    return ob, len(main), len(front), len(backing)


# ---------------------------------------------------------------------------------------------------------- ice rails

EXTERIOR_SKIP = {"Room_YARD", "Room_COURT", "Room_BFRONT"}   # stone channels / a frozen pond: not timber troughs


def rail_specs():
    """(levelId, roomId, ice id, list of rail boxes in room space) for every long interior ice strip: a dark cedar rail on
    each long edge that is not against a wall, cut short where a tray frame begins."""
    out = []
    for level in ("Level_C6_SnowInn", "Sandbox_SnowInn_Ice_01"):
        L = json.load(open(os.path.join(LEVELS, level + ".json")))
        for r in L["rooms"]:
            if r["roomId"] in EXTERIOR_SKIP:
                continue
            sx, sy, sz = r["size"]["x"], r["size"]["y"], r["size"]["z"]
            trays = []
            for f in r.get("fixtures", []) or []:
                if f.get("type") == "Tray" and f.get("face", "Floor") == "Floor":
                    h = f["inner"] * 0.5 + f["rim"]
                    trays.append((f["center"]["x"] - h, f["center"]["x"] + h, f["center"]["z"] - h, f["center"]["z"] + h))
            for ice in r.get("iceFloors", []) or []:
                c, s = ice["center"], ice["size"]
                face = ice.get("face", "Floor")
                boxes = []
                W, Hh = 0.11, 0.055
                if face == "Floor":
                    x0, x1 = c["x"] - s["x"] / 2, c["x"] + s["x"] / 2
                    z0, z1 = c["z"] - s["z"] / 2, c["z"] + s["z"] / 2
                    if min(s["x"], s["z"]) / max(s["x"], s["z"]) > 0.6:
                        continue          # a pad, not a slot: the box may come in from any side
                    along_x = s["x"] > s["z"]
                    if along_x:
                        for zz, sgn in ((z0, -1), (z1, 1)):
                            if abs(abs(zz) - sz / 2) < 0.06:
                                continue
                            a, b = x0, x1
                            for (tx0, tx1, tz0, tz1) in trays:
                                if tz0 - 0.1 < zz < tz1 + 0.1:
                                    if tx0 < b and tx0 > a:
                                        b = min(b, tx0 - 0.02)
                                    if tx1 > a and tx1 < b:
                                        a = max(a, tx1 + 0.02)
                            zlo, zhi = (zz - W, zz) if sgn < 0 else (zz, zz + W)
                            boxes.append(((a, 0.0, zlo), (b, Hh, zhi), "x", -sgn))
                    else:
                        for xx, sgn in ((x0, -1), (x1, 1)):
                            if abs(abs(xx) - sx / 2) < 0.06:
                                continue
                            a, b = z0, z1
                            for (tx0, tx1, tz0, tz1) in trays:
                                if tx0 - 0.1 < xx < tx1 + 0.1:
                                    if tz0 < b and tz0 > a:
                                        b = min(b, tz0 - 0.02)
                                    if tz1 > a and tz1 < b:
                                        a = max(a, tz1 + 0.02)
                            xlo, xhi = (xx - W, xx) if sgn < 0 else (xx, xx + W)
                            boxes.append(((xlo, 0.0, a), (xhi, Hh, b), "z", -sgn))
                elif face == "North":
                    # a wall slot (FLIP): rails up both vertical edges, proud of the wall into the room
                    zw = sz / 2
                    y0, y1 = c["y"] - s["y"] / 2, c["y"] + s["y"] / 2
                    for xx, sgn in ((c["x"] - s["x"] / 2, -1), (c["x"] + s["x"] / 2, 1)):
                        xlo, xhi = (xx - W, xx) if sgn < 0 else (xx, xx + W)
                        boxes.append(((xlo, y0, zw - Hh), (xhi, y1, zw), "y", -sgn))
                if boxes:
                    out.append((level, r["roomId"], ice["id"], boxes))
    return out


def box_uv(ob, scale=1.0):
    """Box-mapped UVs in metres (Unity axes), so the tileable wood keeps one density on every rail."""
    me = ob.data
    uv = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        n = poly.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            if ax == 0:
                u, v = co.y, co.z
            elif ax == 1:
                u, v = co.x, co.z
            else:
                u, v = co.x, co.y
            uv.data[li].uv = (u * scale, v * scale * 4.0)


def build_rails():
    """One FBX per strip (room-local, placed at the room origin): dark cedar rails (frost lip) with a chamfered top and iron staples
    every ~1.2 m. Material: M_SnowInnMech_RailWood (tileable baked map, box UVs)."""
    tile = bake_wood_tile()
    wood = export_mat("M_SnowInnMech_RailWood", tile)
    iron = export_mat("M_SnowInnMech_RailIron", color="#26252B")
    frost = export_mat("M_SnowInnMech_RailFrost", color="#DDE6F2")
    RECIPES["M_SnowInnMech_RailFrost"] = {"baseColorSRGB": "#DDE6F2", "smoothness": 0.6, "metallic": 0,
                                          "emissionMultiplier": 0, "baseMap": None}
    RECIPES["M_SnowInnMech_RailWood"] = {"baseColorSRGB": "#FFFFFF", "smoothness": 0.25, "metallic": 0,
                                         "emissionMultiplier": 0, "baseMap": "Textures/T_SnowInnMech_RailWood.png"}
    RECIPES["M_SnowInnMech_RailIron"] = {"baseColorSRGB": "#2A292F", "smoothness": 0.45, "metallic": 0.3,
                                         "emissionMultiplier": 0, "baseMap": None}
    REPORT["rails"] = []
    for level, room, ice_id, boxes in rail_specs():
        col = collection(f"Rail_{ice_id}")
        objs = []
        for i, (lo, hi, axis, inner) in enumerate(boxes):
            r = box(f"Rail_{i}", lo, hi, wood, bevel=0.012, seg=2, col=col)
            box_uv(r)
            objs.append(r)
            # a frost lip along the rail's inner top edge (the slot side): the line that says "ice" from across a room
            L = 0.035
            if axis == "x":
                z = hi[2] if inner > 0 else lo[2]
                fl = box(f"Frost_{i}", (lo[0] + 0.01, hi[1] - 0.004, min(z, z - inner * L)), (hi[0] - 0.01, hi[1] + 0.008, max(z, z - inner * L)), frost, bevel=0.004, col=col)
            elif axis == "z":
                x = hi[0] if inner > 0 else lo[0]
                fl = box(f"Frost_{i}", (min(x, x - inner * L), hi[1] - 0.004, lo[2] + 0.01), (max(x, x - inner * L), hi[1] + 0.008, hi[2] - 0.01), frost, bevel=0.004, col=col)
            else:
                x = hi[0] if inner > 0 else lo[0]
                fl = box(f"Frost_{i}", (min(x, x - inner * L), lo[1] + 0.01, lo[2] - 0.008), (max(x, x - inner * L), hi[1] - 0.01, lo[2] + 0.004), frost, bevel=0.004, col=col)
            box_uv(fl)
            objs.append(fl)
            length = (hi[0] - lo[0]) if axis == "x" else (hi[2] - lo[2]) if axis == "z" else (hi[1] - lo[1])
            n = max(1, int(round(length / 1.2)))
            for k in range(n + 1):
                t = k / n
                if axis == "x":
                    p = lo[0] + 0.08 + (length - 0.16) * t
                    st = box(f"Staple_{i}_{k}", (p - 0.012, hi[1], lo[2] - 0.004), (p + 0.012, hi[1] + 0.004, hi[2] + 0.004), iron, col=col)
                elif axis == "z":
                    p = lo[2] + 0.08 + (length - 0.16) * t
                    st = box(f"Staple_{i}_{k}", (lo[0] - 0.004, hi[1], p - 0.012), (hi[0] + 0.004, hi[1] + 0.004, p + 0.012), iron, col=col)
                else:
                    p = lo[1] + 0.08 + (length - 0.16) * t
                    st = box(f"Staple_{i}_{k}", (lo[0] - 0.004, p - 0.012, lo[2] - 0.004), (hi[0] + 0.004, p + 0.012, lo[2]), iron, col=col)
                box_uv(st)
                objs.append(st)
        short = "C6" if level == "Level_C6_SnowInn" else "SbIce"
        name = f"SM_SnowInnMech_IceRail_{short}_{ice_id}"
        ob = join(objs, name)
        export_fbx(os.path.join(OUT, name + ".fbx"), [ob])
        REPORT["rails"].append({"level": level, "room": room, "ice": ice_id, "model": name, "tris": tris([ob])})


def bake_wood_tile():
    """A 512 tileable dark cedar map (1 m x 0.25 m of rail per tile): a plane baked from the wood material."""
    me = bpy.data.meshes.new("TilePlane")
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=0.5)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("TilePlane", me)
    bpy.context.scene.collection.objects.link(ob)
    me.uv_layers.new(name="UVMap")
    for li, loop in enumerate(me.loops):
        co = me.vertices[loop.vertex_index].co
        me.uv_layers[0].data[li].uv = (co.x + 0.5, co.y + 0.5)
    m = proc_mat("P_RailWood", "wood", "#2E211B", "#523A2A", scale=1.0, grain="x")
    me.materials.append(m)
    img = bpy.data.images.new("T_SnowInnMech_RailWood_col", 512, 512, alpha=False, float_buffer=True)
    node = m.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = img
    m.node_tree.nodes.active = node
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    sc = bpy.context.scene
    sc.render.bake.use_pass_direct = False
    sc.render.bake.use_pass_indirect = False
    sc.render.bake.use_pass_color = True
    bpy.ops.object.bake(type="DIFFUSE", pass_filter={"COLOR"}, margin=2)
    import numpy as np
    c = np.array(img.pixels[:]).reshape(-1, 4)
    rgb = c[:, :3]
    rgb = np.where(rgb <= 0.0031308, rgb * 12.92, 1.055 * np.power(np.clip(rgb, 0, None), 1 / 2.4) - 0.055)
    final = bpy.data.images.new("T_SnowInnMech_RailWood", 512, 512, alpha=False)
    final.pixels[:] = np.concatenate([np.clip(rgb, 0, 1), np.ones((rgb.shape[0], 1))], axis=1).ravel()
    final.filepath_raw = os.path.join(TEX, "T_SnowInnMech_RailWood.png")
    final.file_format = "PNG"
    final.save()
    bpy.data.objects.remove(ob)
    return final


# ------------------------------------------------------------------------------------------------------------- main

def main():
    os.makedirs(TEX, exist_ok=True)
    reset()
    todo = ONLY or {"crate", "plaque", "shoji", "gate", "rails"}
    if "crate" in todo:
        build_crate()
    if "plaque" in todo:
        build_plaque()
    if "shoji" in todo:
        build_shoji(3.0)
        build_shoji(7.0)
    if "gate" in todo:
        build_gate_parts()
    if "rails" in todo:
        build_rails()
    rec_path = os.path.join(OUT, "Materials.json")
    old = json.load(open(rec_path)).get("materialRecipes", {}) if os.path.exists(rec_path) else {}
    old.update(RECIPES)
    json.dump({"source": "Tools/Blender/ch6/mech/build_mech.py", "materialRecipes": dict(sorted(old.items()))},
              open(rec_path, "w"), indent=1)
    rep_path = os.path.join(HERE, "BuildReport.json")
    rep = json.load(open(rep_path)) if os.path.exists(rep_path) else {"parts": {}}
    rep["parts"].update(REPORT["parts"])
    if "rails" in REPORT:
        rep["rails"] = REPORT["rails"]
    json.dump(rep, open(rep_path, "w"), indent=1)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "mech.blend"))
    print("[build_mech] done", json.dumps(REPORT, indent=1))


def build_gate_parts():
    """Bake the gate as one mesh, then split it into Gate_Main / Gate_PostFront / Gate_Backing (loose parts keep their
    UVs, so all three share the one map) and export them in one FBX."""
    ob, n_main, n_front, n_back = build_gate_tagged()
    pieces = {}
    for grp, val in (("Gate_PostFront", 1), ("Gate_Backing", 2), ("Gate_Main", 0)):
        me = ob.data.copy()
        bm = bmesh.new()
        bm.from_mesh(me)
        layer = bm.faces.layers.int.get("src")
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[layer] != val], context="FACES")
        bm.to_mesh(me)
        bm.free()
        piece = bpy.data.objects.new(grp, me)
        me.name = grp
        bpy.context.scene.collection.objects.link(piece)
        pieces[grp] = piece
    bpy.data.objects.remove(ob)
    ob = pieces["Gate_Main"]
    objs = [ob, pieces["Gate_PostFront"], pieces["Gate_Backing"]]
    export_fbx(os.path.join(OUT, "SM_SnowInnMech_Gate.fbx"), objs)
    REPORT["parts"]["SM_SnowInnMech_Gate"] = {"tris": tris(objs), "sub": {o.name: tris([o]) for o in objs}}


def build_gate_tagged():
    """build_gate with a per-face integer attribute `src` (0 main, 1 front posts, 2 backing) written before the join."""
    global join
    real_join = join
    tagged = {}

    def tagging_join(objs, name):
        if name == "GateAll":
            for o in objs:
                kind = 1 if o.name.startswith(("PostFront", "NukiFront")) else \
                    2 if o.name.startswith(("Backing", "NukiCap")) else 0
                a = o.data.attributes.new("src", "INT", "FACE")
                for d in a.data:
                    d.value = kind
        return real_join(objs, name)

    join = tagging_join
    try:
        res = build_gate()
    finally:
        join = real_join
    return res


main()
