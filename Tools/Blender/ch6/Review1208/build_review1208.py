"""Chapter 6 review 2026-12-08 (user playtest notes): gate-foot snow drifts (GATE, dusk first look), a second stone
lantern east of the LEDGE exit gate (the south rock screen is dropped in ArtParts), two landing lanterns on the descent
and a lit stone threshold that replaces the amber exit mat at the goal.

Room-local exports (Blender x / y / z = Unity x / z / y; origin = the room's floor-top centre; DESCENT's floor is the
bottom landing, 3.06 m below the descent pack's art origin). Materials reuse the M_SD_* recipes already in
Assets/_Project/Art/Models/Parts/SnowInnC6/Materials.json, so the FBX go into that folder with no new recipes.

    /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 \
        -P Tools/Blender/ch6/Review1208/build_review1208.py -- Assets/_Project/Art/Models/Parts/SnowInnC6
"""
from pathlib import Path
import math
import random
import sys

import bpy
from mathutils import Vector

ROOT = next(p for p in Path(__file__).resolve().parents if (p / "Assets/_Project/Data/Levels").is_dir())
sys.path.insert(0, str(ROOT / "Tools/Blender/ch6/inn"))
import igeom as geo  # noqa: E402
import ipal  # noqa: E402

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = Path(ARGS[0]).resolve() if ARGS else ROOT / "Assets/_Project/Art/Models/Parts/SnowInnC6"
HERE = Path(__file__).resolve().parent
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o, do_unlink=True)
rng = random.Random(1208)

# Same keys / colours / textures as MountainGateDescent (M_SD_*); recipes come from SnowInnC6/Materials.json.
TEX = ROOT / "Tools/Blender/ch6/PondToMountainGate/Textures"
KEYS = {"Snow": ("E6E9F3", .82, "Plaster"), "BlueSnow": ("B0BCCD", .87, "Plaster"), "LidSnow": ("EAEAF4", .85, "Plaster"),
        "TrailStone": ("777F8B", .63, "VolcanicStone"), "RoughBasalt": ("424756", .78, "VolcanicStone"),
        "FaceStone": ("656B7B", .73, "VolcanicStone"), "DarkCedar": ("4C352D", .72, "Cedar"), "Lamp": ("FFD49A", .52, None)}
materials = {}


def lin(h):
    s = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4 for v in s)


for key, (h, rough, tex) in KEYS.items():
    ipal.HEX[key] = "#" + h
    m = bpy.data.materials.new("M_SD_" + key)
    m.use_nodes = True
    m.diffuse_color = (*lin(h), 1)
    sh = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    sh.inputs["Base Color"].default_value = m.diffuse_color
    sh.inputs["Roughness"].default_value = rough
    if key == "Lamp":
        sh.inputs["Emission Color"].default_value = m.diffuse_color
        sh.inputs["Emission Strength"].default_value = 2.15
    if tex:
        im = m.node_tree.nodes.new("ShaderNodeTexImage")
        im.image = bpy.data.images.load(str(TEX / f"T_PG_{tex}.png"))
        mix = m.node_tree.nodes.new("ShaderNodeMixRGB")
        mix.blend_type, mix.inputs[0].default_value = "MULTIPLY", 1
        mix.inputs[2].default_value = m.diffuse_color
        m.node_tree.links.new(im.outputs["Color"], mix.inputs[1])
        m.node_tree.links.new(mix.outputs[0], sh.inputs["Base Color"])
    materials[key] = m


def build(buf, bevel=0.0):
    o = buf.build()
    index = list(dict.fromkeys(buf.keys))
    for k in index:
        o.data.materials.append(materials[k])
    o.data.uv_layers.remove(o.data.uv_layers["Detail"])
    uv = o.data.uv_layers["Light"]
    uv.name = "UV0_Tile"
    for poly, k in zip(o.data.polygons, buf.keys):
        poly.material_index = index.index(k)
        ax = max(range(3), key=lambda i: abs(poly.normal[i]))
        a, b = ((1, 2), (0, 2), (0, 1))[ax]
        s = 2.35 if k == "DarkCedar" else .72
        for li in poly.loop_indices:
            v = o.data.vertices[o.data.loops[li].vertex_index].co
            uv.data[li].uv = (v[a] * s, v[b] * s)
    if bevel:
        mod = o.modifiers.new("Soft edges", "BEVEL")
        mod.width, mod.segments, mod.harden_normals = bevel, 1, True
        o.modifiers.new("Weighted normals", "WEIGHTED_NORMAL").keep_sharp = True
    return o


def boxes(name, items, bevel=0.0):
    b = geo.Buf(name)
    for c, s, k in items:
        geo.box(b, c, s, k)
    return build(b, bevel)


def lantern(name, x, y, z, zscale=1.0):
    """MountainGateDescent's stone toro (same stack, so the new ones match the three already on the walk)."""
    items = []
    for a, h, w, k in ((.07, .14, .39, "RoughBasalt"), (.36, .47, .13, "FaceStone"), (.643, .101, .32, "TrailStone"),
                       (.76, .20, .192, "Lamp"), (.887, .12, .43, "RoughBasalt"), (.977, .091, .367, "LidSnow")):
        items.append(((x, y, z + a * zscale), (w, w, h * zscale), k))
    for sx in (-1, 1):
        for sy in (-1, 1):
            items.append(((x + sx * .112, y + sy * .112, z + .774 * zscale), (.034, .033, .19 * zscale), "DarkCedar"))
    # a little snow heaped round the foot so it stands in the snow, not on it
    o = boxes(name, items, .012)
    return o


def drift(buf, cx, cy, rx, ry, h, rot=0.0, lean=(0.0, 0.0), segs=16, rings=5, base=-0.045, key="Snow"):
    """A wind-packed snow mound: elliptical footprint, crest pushed toward `lean` (a steep lee face against whatever it
    is piled on), faceted like the rest of the chapter. Its rim sinks under the ground snow so no seam shows."""
    c, s = math.cos(rot), math.sin(rot)

    def world(u, v, z):
        return (cx + u * c - v * s, cy + u * s + v * c, z)

    def jitter():
        return 1 + rng.uniform(-.08, .08)

    ring_pts = []
    for i in range(1, rings + 1):
        t = i / rings
        pts = []
        for j in range(segs):
            a = 2 * math.pi * j / segs
            r = t * jitter()
            u, v = math.cos(a) * rx * r, math.sin(a) * ry * r
            u += lean[0] * rx * (1 - t) * .55
            v += lean[1] * ry * (1 - t) * .55
            z = base + (h - base) * (1 - t * t) ** 1.25 * (1 + rng.uniform(-.06, .06)) if i < rings else base
            pts.append(world(u, v, z))
        ring_pts.append(pts)
    top = world(lean[0] * rx * .55, lean[1] * ry * .55, h)
    for j in range(segs):
        buf.poly([top, ring_pts[0][j], ring_pts[0][(j + 1) % segs]], key, (0, 0, 1))
    for i in range(rings - 1):
        for j in range(segs):
            k = (j + 1) % segs
            buf.poly([ring_pts[i][j], ring_pts[i + 1][j], ring_pts[i + 1][k], ring_pts[i][k]], key, (0, 0, 1))


exports = {}

# ---------------------------------------------------------------- GATE: drifts at the gate foot (dusk first look)
# Gate posts at x +-1.29, y 6.125; boulder row y 5.9-6.7 (SnowInnOpening rockset, NatureRock replacements); path
# flags |x| < 1.12; path toro at (2.69,-4.7) (2.69,-0.12) (-2.69,3.72); side rocks (+-5.23,-0.26) (+-4.5,-3.73).
g = geo.Buf("GATE_FootDrifts")
for sx in (-1, 1):
    drift(g, sx * 1.72, 5.62, .56, .62, .46, lean=(sx * -.2, .9))                 # against the gate post + first rock
    drift(g, sx * 2.75, 5.18, 1.05, .52, .36, rot=sx * .08, lean=(0, .85))
    drift(g, sx * 3.95, 5.42, .82, .48, .30, rot=sx * -.12, lean=(0, .8))
    drift(g, sx * 5.75, 5.15, .95, .5, .33, rot=sx * .1, lean=(0, .8))
    drift(g, sx * 7.05, 5.75, 1.1, .55, .38, lean=(0, .8))
    drift(g, sx * 4.42, -.3, .48, .95, .26, lean=(sx * .85, 0))                   # side rocks, path-facing side
    drift(g, sx * 3.78, -3.72, .42, .72, .2, lean=(sx * .85, 0))
for (x, y) in ((2.69, -4.7), (2.69, -.12), (-2.69, 3.72)):
    drift(g, x + .08, y + .06, .46, .42, .13, segs=12, rings=3, lean=(.3, .4))   # lantern feet (the stack reads through)
# Low wind ridges (sastrugi) across the open snow: catch the low dusk light and break the even white field.
for (x, y, L, rot) in ((-3.7, -1.9, 2.3, .42), (3.6, 1.7, 2.0, .38), (-3.4, 1.0, 1.6, .5), (3.9, -2.4, 1.7, .4),
                       (-4.6, -4.7, 1.4, .45), (4.8, 3.3, 1.3, .35), (-1.9, -4.9, .9, .45), (1.95, 2.9, .85, .4)):
    drift(g, x, y, L, .24, .085, rot=rot, segs=12, rings=3, lean=(0, .9))
exports["SM_R8_GateFootDrifts"] = [build(g)]

# ---------------------------------------------------------------- LEDGE: the exit gate gets a lantern on both sides
exports["SM_R8_LedgeGateToro"] = [lantern("LEDGE_Toro_East", 1.37, -2.92, -.01, .87)]

# ---------------------------------------------------------------- DESCENT (room floor = bottom landing, art z + 3.06)
D = 3.06
exports["SM_R8_DescentLandingLamps"] = [lantern("DESCENT_LandingToro_1", -1.46, 4.55, -.9 + D, .7),
                                        lantern("DESCENT_LandingToro_2", 1.46, -.25, -1.98 + D, .7)]

# The exit: a stone threshold the walk crosses, flagged floor beyond it, a lantern each side (the bend lantern at
# (-1.61, -5.79) is already there; its pair goes opposite). Goal zone centre (0, -7.5), 4 x 3.
items = [((0, -6.12, .028), (2.86, .34, .056), "FaceStone"),          # the sill: 5.6 cm, a step you read, not climb
         ((0, -6.12, .006), (3.02, .44, .02), "RoughBasalt")]         # its bedding course, a dark line under it
for r in range(3):
    for col in (-1, 1):
        w = 1.17 + rng.uniform(-.03, .03)
        items.append(((col * .605 + rng.uniform(-.012, .012), -6.72 - r * .8, .004), (w, .76, .022),
                      "TrailStone" if (r + (col > 0)) % 2 else "FaceStone"))
thr = boxes("DESCENT_ExitThreshold", items, .01)
s = geo.Buf("DESCENT_ExitThresholdSnow")
for sx in (-1, 1):
    drift(s, sx * 1.55, -6.05, .3, .26, .1, segs=10, rings=3, lean=(sx * .4, 0))   # snow lips at the sill ends
    drift(s, sx * 1.36, -8.0, .2, 1.1, .06, segs=10, rings=3, lean=(sx * .7, 0))   # banked along the flag edges
exports["SM_R8_ExitThreshold"] = [thr, build(s), lantern("DESCENT_ExitToro_East", 1.61, -5.79, -.08, .73)]

# ---------------------------------------------------------------- export (axis conversion as the other ch6 packs)
OUT.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=str(HERE / "Review1208.blend"))
for name, objs in exports.items():
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    out = OUT / f"{name}.fbx"
    bpy.ops.export_scene.fbx(filepath=str(out), use_selection=True, object_types={"MESH"}, use_triangles=True,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, mesh_smooth_type="FACE", use_mesh_modifiers=True,
                             bake_anim=False, add_leaf_bones=False, path_mode="STRIP")
    tris = 0
    for o in objs:
        dg = o.evaluated_get(bpy.context.evaluated_depsgraph_get())
        me = dg.to_mesh()
        me.calc_loop_triangles()
        tris += len(me.loop_triangles)
        dg.to_mesh_clear()
    print(f"[R8] {out.name}: {len(objs)} mesh(es), {tris} tris")
