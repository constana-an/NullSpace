"""Metric C1M review-2 window embrasures, sun receiver and tower landmarks.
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
for key,hex_color in {
    "ClerestoryGlassTop":"#E9D6C9","ClerestoryGlassLow":"#DFC2B7",
    "TowerIvory":"#F5F0E7","TowerPeach":"#E9A08E","TowerSalmon":"#F0B5A4",
}.items():
    RECIPES["M_SH_"+key]={"baseColorSRGB":hex_color,"baseMap":"Textures/T_SH_Mineral_Base.png","smoothness":.2}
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
# World/art-frame direction comes from official LevelMoods, no independent sun angle.
import math
mood = next(m for m in json.loads((REPO/"Assets/_Project/Data/Styles/LevelMoods.json").read_text())["levels"]
            if m["levelId"] == "Level_C1M_02_ShedHall")
el, az = map(math.radians,(mood["sunElevation"],mood["sunAzimuthFromEast"]))
sun = (math.cos(el)*math.cos(az),math.sin(el),-math.cos(el)*math.sin(az))
assert sun[0]>0 and sun[1]>0 and sun[2]<0
y0,y1=6.15,7.96
windows=(-10.0,-6.0,-2.0,2.0)
# Project all aperture corners onto y=0; the pillar gate is at z=13 and the main walking line x<=3.35.
foot=[(12-p/sun[1]*sun[0],c+q-p/sun[1]*sun[2]) for c in windows for q in (-1.0,1.0) for p in (y0,y1)]
assert all(x>5 and z<8 for x,z in foot),foot
print("SUN_ALIGNMENT",sun,"east reveals; ground feet x/z",[(min(a),max(a)) for a in zip(*foot)])

rows=[]
for side in (-1,1):
    def segment(a,b,lo,hi,mat):
        rows.append(box(side*12.205,(lo+hi)/2,(a+b)/2,.55,hi-lo,b-a,mat))
    segment(-16,16,0,y0,"HallStone")
    segment(-16,16,y1,10,"HallStone")
    prev=-16
    for z in windows:
        segment(prev,z-1.02,y0,y1,"HallAshlar")
        prev=z+1.02
    segment(prev,16,y0,y1,"HallAshlar")
    # Individual wall slabs sit against the core; the original ceiling and ties outside these wall pieces stay put.
    for z in range(-14,15,4):
        for lo,hi,k in ((.18,3.71,"HallAshlar"),(3.745,6.05,"HallStone"),(8.02,9.84,"HallAshlar")):
            rows.append(box(side*11.923,(lo+hi)/2,z,.038,hi-lo,3.966,k))
    rows.append(box(side*11.866,.174,0,.13,.34,31.982,"HallStoneDark"))
    for z in windows:
        rows.extend([
            box(side*12.09,y0+.038,z,.81,.159,2.124,"HallStoneDark"),
            box(side*12.14,y1-.041,z,.69,.131,2.112,"HallStoneDark"),
            box(side*12.43,(y0+y1)/2,z,.153,1.813,.107,"HallStoneDark")])
        for dz in (-.992,.992):
            rows.append(box(side*12.20,(y0+y1)/2,z+dz,.546,1.77,.074,"HallStoneDark"))
for sign,num in ((1,"East"),(-1,"West")):
    asset("SM_Bake_C1M_HallReveal"+num,[p for p in rows if (p[0][0]>0)==(sign>0)],.004)

rows=[box(0,-.066,0,24.10,.086,32.08,"HallTerrazzo")]
xs=(-12.03,-9.5,-6.6,-3.88,-3.80,-1.85,0,1.85,3.80,3.88,6.6,9.5,12.03)
zs=(-16.02,-14,-10,-6,-2,2,6,10,14,16.02)
for i,(x,X) in enumerate(zip(xs,xs[1:])):
    for j,(z,Z) in enumerate(zip(zs,zs[1:])):
        k="HallStoneDark" if X-x<.1 else "HallTerrazzoLight" if abs((x+X)/2)<3.8 or (i+2*j)%7==0 else "HallTerrazzo"
        rows.append(box((x+X)/2,-.013,(z+Z)/2,(X-x)-.008,.026,(Z-z)-.008,k))
asset("SM_Bake_C1M_HallPaving",rows,.0015)

# Glass exterior colour is derived from the C1M Yard peach horizon/sky, not white light.
# Thin continuous backing is at the trim plane and the panes carry a two-value tint.
rows=[]
for side in (-1,1):
    for z in windows:
        for yy,material_key in [(6.62,"ClerestoryGlassLow"),(7.47,"ClerestoryGlassTop")]:
            rows.append(box(side*12.48,yy,z,.021,.85,2.023,material_key))
    # Tie the pane set to one continuous rebate behind the wall faces, not visible within the openings.
    for a,b in ((-11.03,3.03),):
        rows.append(box(side*12.48,6.179,(a+b)/2,.022,.040,b-a,"ClerestoryGlassLow"))
# Left/right glazing must be independent FBX assets or the stand-alone QA flags the two opposing walls as one floating group.
for side,name in ((1,"East"),(-1,"West")):
    subset=[p for p in rows if (p[0][0]>0)==(side>0)]
    asset("SM_C1M_HallGlass"+name,subset,.0)

rows=[box(0,.094,0,2.12,.188,2.12,"TowerPeach"),
      box(0,.203,0,1.69,.08,1.69,"TowerIvory")]
for a in (-1,1):
    # Full-height strips contact the shoulder base; the middle of every face stays free for existing symbols.
    for b in (-1,1):
        rows.append(box(a*.590,1.485,b*.546,.054,2.528,.106,"TowerIvory"))
        rows.append(box(a*.539,1.467,b*.594,.106,2.504,.052,"TowerSalmon"))
asset("SM_C1M_TowerWindowDatum",rows,.003)

for i,ob in enumerate(ASSETS):
    c=bpy.data.collections.new(ob.name)
    bpy.context.scene.collection.children.link(c)
    for owner in tuple(ob.users_collection): owner.objects.unlink(ob)
    c.objects.link(ob)
    c.hide_viewport=(i!=0)
bpy.ops.file.pack_all()
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(Path(__file__).with_name("C1M_Review2_Finish.blend")))
print(json.dumps(REPORT,indent=2))
