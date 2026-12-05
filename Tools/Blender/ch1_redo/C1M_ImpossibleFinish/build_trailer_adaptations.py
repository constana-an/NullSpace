"""C1M adaptations of the shared TrailerKit PenroseFlights and SidewaysMoveCrate_100.

Keep the original trailer silhouettes and material slots. Fix tread seams/UVs for formal Penrose and
lower the original crate bevel tessellation for Parcel. Never overwrite the sandbox FBX or source.
Run Blender in the background; the single argument after -- is the FBX output folder.
"""
import sys
from pathlib import Path
OUT=Path(sys.argv[sys.argv.index("--")+1]).resolve()
SRC=Path(__file__).resolve().parent
KIT=SRC.parent/"TrailerKit"
# Re-execute the original crate recipe with one chamfer segment; all moulds, dimensions, slots and UV islands remain.
crate_src=KIT/"SidewaysMoveCrate/build_sideways_crate.py"
crate=crate_src.read_text()
assert crate.count("bev.segments=2")==1
crate=crate.replace("bev.segments=2","bev.segments=1").replace(
    "str(out/'Sideways_MoveableCrate.blend')","str(SOURCE/'Sideways_MoveableCrate_C1M.blend')").replace(
    "(out/'RoundtripQA.json').write_text","(SOURCE/'ParcelRoundtrip.json').write_text")
exec(compile(crate,str(crate_src),"exec"),{"__file__":str(crate_src),"SOURCE":SRC})

import bpy,bmesh
from mathutils import Vector
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.unit_settings.system="METRIC"
objects=[]
def mat(name,color):
    m=bpy.data.materials.new("M_TR_"+name)
    m.diffuse_color=(*[v/255 for v in bytes.fromhex(color)],1)
    return m
cast,tread,dark,brass,ivory=[mat(n,c) for n,c in [
    ("WarmMineral","99877B"),("TerrazzoWarm","C9AF91"),("SteelBlue","3F495F"),
    ("MutedBrass","A47D55"),("WarmEnamel","E8D1AF")]]
def mesh(name,verts,faces,material):
    data=bpy.data.meshes.new(name);data.from_pydata(verts,[],faces);data.update()
    bm=bmesh.new();bm.from_mesh(data)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(data);bm.free()
    obj=bpy.data.objects.new(name,data);bpy.context.scene.collection.objects.link(obj)
    obj.data.materials.append(material);objects.append(obj)
    return obj
def box(name,p,d,m,b=0):
    bpy.ops.mesh.primitive_cube_add(size=1,location=p)
    ob=bpy.context.object;ob.name=name;ob.dimensions=d
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    ob.data.materials.append(m);objects.append(ob)
    if b:
        v=ob.modifiers.new("Rolled edge","BEVEL");v.width=b;v.segments=1
        bpy.ops.object.modifier_apply(modifier=v.name)
    return ob

# Same original deck datum, exactly. One closed core eliminates 4 adjacent blocks' overlapping faces.
profile=[(-12,-.175),(12,-.175),(12,-.027),(6,-.027),(6,1.473),(0,1.473),(0,2.973),
         (-6,2.973),(-6,4.473),(-12,4.473)]
k=len(profile)
mesh("Continuous flight core",[(x,y,z) for y in (-1.98,1.98) for x,z in profile],
     [tuple(range(k)),tuple(reversed(range(k,2*k)))]+[((i+1)%k,i,i+k,(i+1)%k+k) for i in range(k)],cast)
for i,(x,h) in enumerate(((-9,4.5),(-3,3),(3,1.5),(9,0))):
    # Seam width 8 mm, bevel coverage flush with (never above) each actual walkable deck.
    for n in range(8):
        cx=x-3+(n+.5)*.75
        box("Tread band",(cx,0,h-.022),(.742,3.943,.044),tread if n%2 else cast)
    if i<3:
        front=x+3
        box("Riser mineral inset",(front-.003,0,h-.775),(.017,3.929,1.44),dark)
        box("Burnished step edge",(front+.003,0,h-.036),(.033,3.955,.060),brass,.004)
        box("Bottom register",(front+.006,0,h-1.424),(.031,3.934,.045),dark)
        for yy in (-1.28,0,1.28):
            for p in (-.052,.052):
                box("Riser grain insert",(front+.009,yy+p,h-.127),(.013,.058,.042),ivory)
    for wall in (-1,1):
        y=1.916*wall
        a,b=x-3+(.79 if i==0 else .22),x+3-(.41 if i<3 else .68)
        spans=[(a,-10.41),(-7.59,b)] if i==0 and wall==1 else [(a,b)]
        for lo,hi in spans:
            if hi-lo<.17: continue
            box("Wall-mounted handrail",((lo+hi)/2,y,h+1.011),(hi-lo,.068,.064),brass,.012)
            for at in (lo+.061,(lo+hi)/2,hi-.061):
                # Single continuous shoe and blade, attached to rail and to the outer deck edge.
                box("Tapered wall shoe",(at,wall*1.968,h+.521),(.076,.051,1.073),dark)
                box("Handrail bracket",(at,wall*1.942,h+.983),(.048,.106,.043),dark)
def prepare(ob):
    bm=bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    bm.to_mesh(ob.data);bm.free()
    ob.data.update()
    for layer in tuple(ob.data.uv_layers):
        ob.data.uv_layers.remove(layer)
    uv=ob.data.uv_layers.new(name="UV0_Architectural")
    for f in ob.data.polygons:
        axis=max(range(3),key=lambda i:abs(f.normal[i]))
        i,j=[i for i in range(3) if i!=axis]
        for l in f.loop_indices:
            pt=ob.matrix_world@ob.data.vertices[ob.data.loops[l].vertex_index].co
            uv.data[l].uv=(pt[i]/1.8,pt[j]/1.8)
    uv.active_render=True
for ob in objects:
    prepare(ob)
bpy.ops.object.select_all(action="SELECT")
bpy.context.view_layer.objects.active=objects[0]
bpy.ops.export_scene.fbx(filepath=str(OUT/"SM_TR_PenroseFlights.fbx"),use_selection=True,object_types={"MESH"},
                         use_triangles=True,apply_scale_options="FBX_SCALE_UNITS",axis_forward="-Z",axis_up="Y",
                         bake_space_transform=True,mesh_smooth_type="FACE",bake_anim=False)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/"Penrose_Flights_C1M.blend"))
