"""1 m modular puzzle crate. Uses original collider volume, centered pivot and no signal-red materials."""
import json,sys,math,itertools
from pathlib import Path
import bpy,bmesh
from mathutils import Vector, Matrix
out=Path(sys.argv[sys.argv.index('--')+1]).resolve()
out.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene;sc.name='Sideways Gravity — graphite and warm mineral crate';sc.unit_settings.system='METRIC'
obj=[]
def srgb(x): return x/12.92 if x<.04045 else ((x+.055)/1.055)**2.4
def mat(n,h,metal,rough):
    m=bpy.data.materials.new('M_TRBC_'+n)
    m.diffuse_color=tuple(srgb(int(h[i:i+2],16)/255) for i in (0,2,4))+(1,)
    p=next(n for n in m.node_tree.nodes if n.type=="BSDF_PRINCIPLED")
    p.inputs["Base Color"].default_value=m.diffuse_color
    p.inputs["Metallic"].default_value=metal
    p.inputs["Roughness"].default_value=rough
    return m
shell=mat('Graphite','303A4C',.08,.72)
mineral=mat('IvoryMineral','D0B49B',.02,.71)
ink=mat('Strap','514F59',.22,.69)
rim=mat('Guard','667481',.24,.57)
inlay=mat('Emboss','967957',.11,.69)
def box(name,p,d,m,b=.003,basis=None):
    bpy.ops.mesh.primitive_cube_add(size=1,location=p)
    o=bpy.context.object;o.name=name;o.dimensions=d
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if basis is not None:o.rotation_euler=basis.to_euler()
    o.data.materials.append(m)
    if b>0:
        bev=o.modifiers.new('Tool radius','BEVEL');bev.width=b;bev.segments=2
        bev.limit_method='ANGLE';bev.affect='EDGES';bev.harden_normals=True
        bpy.ops.object.modifier_apply(modifier=bev.name)
    obj.append(o)
box('Pressure-molded body',(0,0,0),(.943,.943,.943),shell,.017)
for a,b,c in itertools.product((-1,1),repeat=3):
    box('Protective corner',(a*.444,b*.444,c*.444),(.110,.110,.110),rim,.009)
for i,(axis,sgn) in enumerate(itertools.product(range(3),(-1,1))):
    N=Vector((0,0,0));N[axis]=sgn
    U=Vector((0,0,0));U[(axis+1)%3]=1
    V=N.cross(U);basis=Matrix((U,V,N)).transposed()
    def face(label,u,v,depth,w,h,t,m,b=.003):
        box(label, U*u+V*v+N*depth,(w,h,t),m,b,basis)
    face('Mineral panel, upper',0,.212,.477,.721,.30,.033,mineral,.007)
    face('Mineral panel, lower',0,-.212,.477,.721,.30,.033,mineral,.007)
    face('Recessed center grip',0,0,.474,.71,.073,.024,ink,.004)
    for j in (-1,1):
        face('Raised grip end',j*.265,0,.483,.068,.065,.026,rim,.005)
        face('Short neutral alignment groove',j*.145,.23,.491,.105,.014,.013,inlay,.002)
bpy.ops.object.select_all(action="DESELECT")
for o in obj:o.select_set(True)
bpy.context.view_layer.objects.active=obj[0]
bpy.ops.object.join();o=bpy.context.object;o.name='SM_TR_SidewaysMoveCrate_100';o.data.name=o.name
bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(island_margin=.014)
bpy.ops.object.mode_set(mode='OBJECT')
bm=bmesh.new();bm.from_mesh(o.data)
bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
assert all(e.is_manifold for e in bm.edges)
bmesh.ops.triangulate(bm,faces=list(bm.faces))
bm.to_mesh(o.data);bm.free()
o.asset_mark()
o['preserve_puzzle_feedback']='Assign to original Box_B render mesh only; preserve object/control/collider and MaterialPropertyBlock.'
o['collider_nominal_size_m']=1.0
bpy.context.view_layer.update()
assert all(abs(x-.998)<.001 for x in o.dimensions),o.dimensions
p=out/(o.name+'.fbx')
bpy.ops.export_scene.fbx(filepath=str(p),use_selection=True,object_types={'MESH'},use_triangles=True,
    axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,bake_anim=False)
old=set(bpy.data.objects);bpy.ops.import_scene.fbx(filepath=str(p));new=set(bpy.data.objects)-old
assert len(new)==1;rt=new.pop();rt.data.calc_loop_triangles()
assert len(rt.data.loop_triangles)==len(o.data.polygons)
assert all(abs(a-b)<.001 for a,b in zip(sorted(o.dimensions),sorted(rt.dimensions)))
assert len(rt.data.materials)==len(o.data.materials)==5
bpy.data.objects.remove(rt,do_unlink=True)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Sideways_MoveableCrate.blend'))
(out/'RoundtripQA.json').write_text(json.dumps({'dimensions_m':list(o.dimensions),'triangles':len(o.data.polygons),'material_slots':5},indent=2))
