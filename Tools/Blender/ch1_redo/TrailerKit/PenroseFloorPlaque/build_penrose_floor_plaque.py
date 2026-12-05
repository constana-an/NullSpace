"""A blank wall-mounted, pressed slate-and-bronze floor plaque. Unity supplies the existing live floor glyphs."""
import json,sys
from pathlib import Path
import bpy,bmesh

out=Path(sys.argv[sys.argv.index('--')+1]).resolve()
out.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.unit_settings.system='METRIC'
objects=[]
def srgb(n):return n/12.92 if n<.04045 else ((n+.055)/1.055)**2.4
def mat(label,h,metal,rough):
    m=bpy.data.materials.new('M_PFP_'+label)
    m.diffuse_color=tuple(srgb(int(h[i:i+2],16)/255.) for i in (0,2,4))+(1,)
    b=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value=m.diffuse_color
    b.inputs['Metallic'].default_value=metal;b.inputs['Roughness'].default_value=rough
    return m
backer=mat('Frame','212B3A',.32,.65)
matrix=mat('Enamel','394453',.12,.75)
bronze=mat('Bronze','9A7754',.58,.57)
fast=mat('Fastener','8F9397',.66,.62)
def box(n,x,z,w,h,front,back,bevel,material):
    bpy.ops.mesh.primitive_cube_add(size=1,location=(x,-(front+back)/2,z))
    ob=bpy.context.object; ob.name=n; ob.dimensions=(w,front-back,h)
    ob.data.materials.append(material)
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if bevel:
       m=ob.modifiers.new('Rolled edge','BEVEL');m.width=bevel;m.segments=2
       bpy.ops.object.modifier_apply(modifier=m.name)
    objects.append(ob)
box('Backer, rolled corners',0,0,.96,.54,.025,0,.006,backer)
box('Blank enamel letterfield',0,0,.877,.467,.037,.017,.003,matrix)
box('Bronze register under letterfield',0,-.206,.66,.013,.046,.031,.002,bronze)
for x in (-.416,.416):
  for z in (-.175,.175):
    box('Pressed fastener',x,z,.019,.021,.046,.030,.002,fast)
bpy.ops.object.select_all(action='DESELECT')
for o in objects:o.select_set(True)
bpy.context.view_layer.objects.active=objects[0]
bpy.ops.object.join();o=bpy.context.object
o.name='SM_TR_PenroseFloorPlaque';o.data.name=o.name
bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(island_margin=.02)
bpy.ops.object.mode_set(mode='OBJECT')
bm=bmesh.new();bm.from_mesh(o.data)
bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
assert all(e.is_manifold for e in bm.edges)
bmesh.ops.triangulate(bm,faces=list(bm.faces))
bm.to_mesh(o.data);bm.free()
o.asset_mark()
o['keep_runtime_text']=True
p=out/(o.name+'.fbx'); count=len(o.data.polygons)
bpy.ops.export_scene.fbx(filepath=str(p),use_selection=True,object_types={'MESH'},
    use_triangles=True,axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
    bake_space_transform=True,bake_anim=False)
prior=set(bpy.data.objects);bpy.ops.import_scene.fbx(filepath=str(p));new=set(bpy.data.objects)-prior
assert len(new)==1;rt=new.pop();rt.data.calc_loop_triangles()
assert len(rt.data.loop_triangles)==count and len(rt.data.materials)==4
assert all(abs(a-b)<.001 for a,b in zip(sorted(o.dimensions),sorted(rt.dimensions)))
bpy.data.objects.remove(rt,do_unlink=True)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Penrose_FloorPlaque.blend'))
(out/'RoundtripQA.json').write_text(json.dumps({'dimensions_WDH':list(o.dimensions),'triangles':count,'material_slots':4},indent=2))
