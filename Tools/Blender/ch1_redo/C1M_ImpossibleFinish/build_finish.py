"""Metric, presentation-only finishes for the approved C1M room-local shots.
Run from anywhere: Blender -b --factory-startup --python-exit-code 1 -P this_script.py -- <FBX output>.
Unity axes are authored as (x, z, y) here. ArtParts supplies placement; collision remains generated.
"""
import json
import sys
from pathlib import Path
import bpy

REPO = next(p for p in Path(__file__).resolve().parents if (p / "Assets/_Project/Data/Levels").is_dir())
OUT = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
OUT.mkdir(parents=True, exist_ok=True)
RECIPE_DIR = REPO / "Assets/_Project/Art/Models/Parts/EachInsideTheOther"
RECIPES = json.loads((RECIPE_DIR / "Materials.json").read_text())["materialRecipes"]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.unit_settings.system = "METRIC"

def material(key):
    name = "M_SH_" + key
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    hexcol = RECIPES[name]["baseColorSRGB"].lstrip("#")
    srgb = [int(hexcol[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    lin = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in srgb]
    bsdf = m.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (*lin, 1)
    bsdf.inputs["Roughness"].default_value = 1 - RECIPES[name]["smoothness"]
    rel = RECIPES[name].get("baseMap")
    if rel:
        tex = m.node_tree.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(str(RECIPE_DIR / rel), check_existing=True)
        m.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    return m


def box_mesh(name, parts, bevel=0.0):
    """Closed boxes with metric face-aligned tiling UVs (1.8 m repeat, as the #18 pack)."""
    verts, faces, keys = [], [], []
    for (x, y, z), size, key in parts:
        u, v, w = (s / 2 for s in size)
        n = len(verts)
        verts.extend(((x-u, y-v, z-w), (x+u, y-v, z-w), (x+u, y+v, z-w), (x-u, y+v, z-w),
                      (x-u, y-v, z+w), (x+u, y-v, z+w), (x+u, y+v, z+w), (x-u, y+v, z+w)))
        faces.extend(tuple(n + i for i in f) for f in
                     ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)))
        keys.extend([key] * 6)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    slots = list(dict.fromkeys(keys))
    for k in slots:
        mesh.materials.append(material(k))
    uv = mesh.uv_layers.new(name="UV0_Tile")
    for poly, key in zip(mesh.polygons, keys):
        poly.material_index = slots.index(key)
        a, b = (0, 1) if abs(poly.normal.z) > .5 else ((1, 2) if abs(poly.normal.x) > .5 else (0, 2))
        for li in poly.loop_indices:
            p = verts[mesh.loops[li].vertex_index]
            uv.data[li].uv = (p[a] / 1.8, p[b] / 1.8)
    if bevel:
        m = obj.modifiers.new("Edge highlights", "BEVEL")
        m.width, m.segments, m.affect, m.harden_normals = bevel, 1, "EDGES", True
        obj.modifiers.new("Face-weighted normals", "WEIGHTED_NORMAL").keep_sharp = True
    return obj


REPORT = {}
ASSETS = []
def asset(name, rows, bevel=.004):
    ob = box_mesh(name, [((p[0],p[2],p[1]), (d[0],d[2],d[1]), k) for p,d,k in rows], bevel)
    ob.data.name = name
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    evaluated = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).data
    evaluated.calc_loop_triangles()
    REPORT[name] = {"triangles": len(evaluated.loop_triangles), "slots":[m.name for m in ob.data.materials]}
    bpy.ops.export_scene.fbx(filepath=str(OUT/f"{name}.fbx"),use_selection=True,object_types={"MESH"},
                             use_triangles=True, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             mesh_smooth_type="FACE", use_mesh_modifiers=True, bake_anim=False, add_leaf_bones=False,
                             path_mode="COPY", embed_textures=True)
    ASSETS.append(ob)

def box(x,y,z,w,h,l,k):
    return ((x,y,z),(w,h,l),k)
a=[]
for s in (-1,1):
    for y,w,h,k in [(2.217,.315,.032,"Graphite"),(2.251,.365,.035,"CourtCast")]:
        a.extend([box(0,y,s*9.84,19.985,h,w,k),box(s*9.84,y,0,w,h,19.34,k)])
# Garden fences (ch1 playtest v1 B1, 2026-12-06): the gate stands free in the garden facing the shed; the garden is
# closed by two fences: a 1.0 m wall with an open railing on top to 1.7 m (seen through, not climbed; the player gets
# up ~1.4 m, so blocking needs >= 1.6 m). The railing's collider is the level fixture Garden_Rail_* (renderer Fixture_Garden_Rail_* hidden
# by ArtParts); the posts and handrail here show where it is. Was: 2.2 m gate walls, then a 1.3 m fence (climbable).
for x,z,w,l in [(5.0,4.845,.245,9.69),(7.395,0.0,4.59,.245)]:
    a.append(box(x,1.036,z,w,.073,l,"CourtCast"))
    a.append(box(x,1.685,z,min(w,.07) if w<l else w,.05,min(l,.07) if l<w else l,"Graphite"))
    n=max(2,round(max(w,l)/1.2)+1)
    for i in range(n):
        u=-max(w,l)/2+0.04+(max(w,l)-0.08)*i/(n-1)
        px,pz=(x,z+u) if l>w else (x+u,z)
        a.append(box(px,1.385,pz,.05,.65,.05,"Graphite"))
asset("SM_C1M_YardCoping",a,.011)

a=[box(0,-.058,0,19.8,.099,19.8,"CourtPaving")]
for s in (-1,1):
    for i in range(11):
        for j in range(2):
            a.append(box(s*(2.87+j*.62),.003,-2.8+(i+.5)*.55,.61,.031,.537,
                         "CourtPaving"))
# East strip stays at z > 7.34; the EXIT pad ends at z=7.20.
for i in range(6):
    a.append(box(6.58+i*.45,.003,7.64,.438,.031,.54,"CourtPaving"))
asset("SM_C1M_YardPaving",a,.0018)

a=[box(0,.459,0,1.6,.082,.6,"HallSlat"),box(0,.382,0,1.54,.072,.543,"Graphite")]
for x in (-.67,.67):
    a.extend([box(x,.190,0,.235,.364,.565,"CourtCast"),box(x,.0375,0,.25,.075,.58,"Graphite")])
# The bevel means the seat reaches exactly the extents on its long, flat faces, not only at corners.
asset("SM_C1M_WayBackBench",a,.009)

a=[box(0,-.038,0,9.8,.111,9.8,"CourtPaving")]
for s in (-1,1):
    for i in range(9):
        a.append(box(s*3.58,.026,-3.9+i*.975,.59,.021,.958,
                     "CourtPaving" if i%3 else "CourtPavingLight"))
    a.extend([box(s*.75,.068,0,.22,.13,1.7,"Graphite"),box(0,.068,s*.75,1.27,.13,.22,"Graphite")])
# A dark drip below the 4 m tower cap keeps the north and west views of the same landmark consistent.
asset("SM_C1M_CornerTowerCourt",a,.006)
asset("SM_C1M_CornerTowerCrown",[box(0,3.863,0,1.226,.125,1.226,"Graphite"),box(0,3.955,0,1.272,.091,1.272,"CourtCast")],.006)

for index, ob in enumerate(ASSETS):
    # Separated collections make the source easy to inspect without all room-local parts overlapping.
    col=bpy.data.collections.new(ob.name)
    bpy.context.scene.collection.children.link(col)
    for old in tuple(ob.users_collection):
        old.objects.unlink(ob)
    col.objects.link(ob)
    if index:
        col.hide_viewport=True
bpy.ops.file.pack_all()
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(Path(__file__).with_name("C1M_ImpossibleFinish.blend")))
print(json.dumps(REPORT,indent=2))
