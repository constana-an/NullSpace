import bpy,bmesh,math,sys,random
from mathutils import Vector
from pathlib import Path
d=Path(sys.argv[-1]); scene=bpy.context.scene
bpy.ops.wm.read_factory_settings(use_empty=True)
s=bpy.context.scene;s.render.engine='CYCLES';s.cycles.samples=12
def ell(x,y,z,w,l,h,r=0):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=32,ring_count=20,location=(x,y,z))
    a=bpy.context.object;a.scale=(w,l,h);a.rotation_euler.y=r
    bpy.ops.object.transform_apply(location=True,scale=True,rotation=True)
    return a
for row in [(0,0,.42,.77,.41,.51),(.12,0,1.03,.65,.4,.59,-.36),(-.17,.02,1.66,.49,.33,.53,.15),
            (-.43,.055,1.28,.22,.24,.51,-.44),(.52,.02,1.43,.21,.25,.42,.48),(.39,-.045,.61,.46,.39,.27,-.32),
            (-.56,-.04,.3,.36,.32,.39),(-.62,.02,.95,.16,.24,.39,.53),(-.08,-.045,1.37,.59,.31,.27)]:
    hi=ell(*row)
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.join()
def remesh(size):
    bpy.context.view_layer.objects.active=hi
    hi.data.remesh_voxel_size=size;bpy.ops.object.voxel_remesh()
def apply(typ,**props):
    a=bpy.context.object
    m=a.modifiers.new(typ,typ)
    for k,v in props.items():setattr(m,k,v)
    bpy.ops.object.modifier_apply(modifier=m.name)
remesh(.026)
for row in [(-.12,0,.205,.354,1.3,.26,-.09),(.091,0,1.00,.405,1.5,.278,-.32),(-.156,0,1.723,.169,1.4,.22,.37)]:
    cutter=ell(*row)
    bpy.context.view_layer.objects.active=hi
    apply('BOOLEAN',operation='DIFFERENCE',solver='EXACT',object=cutter)
    bpy.data.objects.remove(cutter,do_unlink=True)
remesh(.012)
apply('SMOOTH',factor=.93,iterations=7)
tex=bpy.data.textures.new('Karst',type='CLOUDS');tex.noise_scale=.31;tex.noise_depth=2
apply('DISPLACE',strength=.152,texture=tex,mid_level=.51)
tex2=bpy.data.textures.new('Pitted',type='VORONOI');tex2.noise_scale=.13
apply('DISPLACE',strength=.048,texture=tex2,mid_level=.55)
remesh(.011)
apply('SMOOTH',factor=.8,iterations=3)
hi.name='A04_Limestone_Sculpt'
for p in hi.data.polygons:p.use_smooth=True
def single(o):
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True);bpy.context.view_layer.objects.active=o
single(hi)
bpy.ops.object.duplicate()
lo=bpy.context.object;lo.name='SM_C8_A04_ThreeBores'
apply('DECIMATE',ratio=10500/(2*len(lo.data.polygons)),use_collapse_triangulate=True)
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.normals_make_consistent(inside=False)
bpy.ops.mesh.quads_convert_to_tris()
bpy.ops.uv.smart_project(angle_limit=1.15,island_margin=.004,scale_to_bounds=True)
bpy.ops.object.mode_set(mode='OBJECT')
for o in (lo,hi):
    o.rotation_euler.z=math.radians(36)
    o.location=(-24.2,-16.92,.023)
    single(o);bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    print(o.name,len(o.data.polygons),flush=True)
mat=bpy.data.materials.new('Limestone');mat.use_nodes=True;lo.data.materials.clear();hi.data.materials.clear();lo.data.materials.append(mat)
tree=mat.node_tree;bs=tree.nodes.get('Principled BSDF')
for mode in ['NORMAL','AO']:
    single(lo);hi.select_set(True)
    image=bpy.data.images.new('Scholar_'+mode,1024,1024,alpha=False)
    image.colorspace_settings.name='Non-Color'
    n=tree.nodes.new('ShaderNodeTexImage');n.image=image;tree.nodes.active=n
    bpy.ops.object.bake(type=mode,use_selected_to_active=True,cage_extrusion=.034,max_ray_distance=.072,margin=6)
    assert max(image.pixels[::4])-min(image.pixels[::4])>.08
    image.filepath_raw=str(d/'art'/('Scholar_'+mode+'.png'));image.file_format='PNG';image.save();image.pack()
    n.location=(-640,90 if mode=='NORMAL' else -370)
    if mode=='NORMAL':
        normal=tree.nodes.new('ShaderNodeNormalMap');normal.location=(-315,100)
        tree.links.new(n.outputs[0],normal.inputs['Color']);tree.links.new(normal.outputs[0],bs.inputs['Normal'])
    else:
        mix=tree.nodes.new('ShaderNodeMixRGB');mix.blend_type='MULTIPLY';mix.inputs[0].default_value=.77;mix.inputs[1].default_value=(.25,.298,.274,1);mix.location=(-290,-295)
        tree.links.new(n.outputs[0],mix.inputs[2]);tree.links.new(mix.outputs[0],bs.inputs['Base Color'])
hi.hide_render=True;hi.hide_viewport=True
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(d/'A04_Sculpt.blend'),compress=True)
