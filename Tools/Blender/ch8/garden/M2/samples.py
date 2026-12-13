import bpy,sys,math
from pathlib import Path
from mathutils import Vector
d=Path(sys.argv[-1])
bpy.ops.wm.open_mainfile(filepath=str(d/'Garden_V5_M2.blend'))
s=bpy.context.scene;s.render.engine='CYCLES';s.cycles.samples=6;s.cycles.use_denoising=True
s.render.resolution_percentage=60
s.world.use_nodes=True;s.world.node_tree.nodes['Background'].inputs[0].default_value=(.59,.71,.84,1)
s.world.node_tree.nodes['Background'].inputs[1].default_value=.57
s.render.image_settings.file_format='PNG'
def render(name):
    s.render.filepath=str(d/'review'/(name+'.png'))
    bpy.ops.render.render(write_still=True)
for n in ['court','arch','loft']:
    s.camera=bpy.data.objects[n]
    render('Cycles_'+n)
for c in bpy.data.collections:c.hide_render=True
for ob in list(s.objects):
    if ob.type=='LIGHT':ob.hide_render=True
def light(p,energy,sz,color):
    bpy.ops.object.light_add(type='AREA',location=p)
    sun=bpy.context.object;sun.data.energy=energy;sun.data.shape='DISK';sun.data.size=sz;sun.data.color=color
    sun.rotation_euler=(Vector((0,0,.4))-sun.location).to_track_quat('-Z','Y').to_euler()
light((-3,-4,7),530,5,(1,.93,.83));light((2,2,3),430,2,(.82,.91,1))
light((-5,1,2),220,1,(1,.81,.56))
bpy.ops.mesh.primitive_plane_add(size=100)
bpy.ops.object.camera_add(location=(0,-10,4.7))
cam=bpy.context.object;cam.rotation_euler=(Vector((0,0,.66))-cam.location).to_track_quat('-Z','Y').to_euler()
cam.data.type='ORTHO';cam.data.ortho_scale=9.95;s.camera=cam
s.render.resolution_percentage=100;s.render.resolution_x=1800;s.render.resolution_y=540
s.cycles.samples=24
for i,t in enumerate(['stone','wall','timber','tile','bronze']):
    x=(i-2)*1.92
    bpy.ops.mesh.primitive_cube_add(size=1,location=(x,0,.118))
    ob=bpy.context.object;ob.dimensions=(1.8,1.85,.236)
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    mod=ob.modifiers.new('Fillet','BEVEL');mod.width=.025;mod.segments=4
    ob.data.materials.append(bpy.data.materials['M2_'+t])
    bpy.ops.mesh.primitive_uv_sphere_add(segments=96,ring_count=48,location=(x,0,.967),radius=.736)
    ob=bpy.context.object;ob.data.materials.append(bpy.data.materials['M2_'+t])
    bpy.ops.object.shade_smooth()
render('Surfaces')
