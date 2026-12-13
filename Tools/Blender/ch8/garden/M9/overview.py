"""Review the saved playable footprint as an architectural scale model."""
import bpy,sys,json,math
from pathlib import Path
from mathutils import Vector
d=Path(sys.argv[-1])
bpy.ops.wm.open_mainfile(filepath=str(d/'Garden_V5_M9.blend'))
sc=bpy.context.scene
sc.render.engine='CYCLES';sc.cycles.samples=5;sc.cycles.use_denoising=True
sc.render.threads_mode='FIXED';sc.render.threads=3
sc.cycles.max_bounces=4
sc.render.resolution_x=2250;sc.render.resolution_y=1500;sc.render.resolution_percentage=100
sc.render.image_settings.file_format='PNG'
for c in sc.view_layers[0].layer_collection.children:
    c.exclude=c.name not in ('Fronds','Kiln','Carved','Rain','Blossom','Brook','Eaves','Study','Garden','Banks','Turns','Bamboo','Shore','Slider','Ring','Joined','Window')
bpy.context.view_layer.update()
for o in sc.objects:
    if o.type=='LIGHT':
        o.hide_render=True
    if o.type=='MESH' and max(o.dimensions)>95:
        print('Vista excluded:',o.name,tuple(o.dimensions))
        o.hide_render=True
def surface(name,color,rough):
    mat=bpy.data.materials.new(name);mat.use_nodes=True
    bs=mat.node_tree.nodes.get('Principled BSDF')
    bs.inputs['Base Color'].default_value=(*color,1);bs.inputs['Roughness'].default_value=rough
    return mat
for o in sc.objects:
    if '_D05_' in o.name and o.type=='MESH':
        o.data.materials[0]=surface('Celadon',(.052,.226,.235),.24)
bpy.ops.mesh.primitive_plane_add(size=500,location=(0,0,-2.12))
bpy.context.object.data.materials.append(surface('Plinth',(.81,.775,.683),.87))
sc.world.node_tree.nodes.get('Background').inputs[0].default_value=(.65,.726,.78,1)
bpy.ops.object.light_add(type='SUN',rotation=(.72,.28,-.9))
sun=bpy.context.object.data;sun.energy=3.3;sun.angle=.14;sun.color=(1,.893,.743)
bpy.ops.object.camera_add(location=(53,-103,86))
cam=sc.camera=bpy.context.object;cam.data.type='ORTHO';cam.data.ortho_scale=91
cam.rotation_euler=(Vector((0,0,2))-cam.location).to_track_quat('-Z','Y').to_euler()
sc.render.filepath=str(d/'review/garden.png')
bpy.ops.render.render(write_still=True)
