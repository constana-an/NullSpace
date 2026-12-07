"""补充石像的侧光检视，不替代与源剧院灯光相同的对照图。"""
from pathlib import Path
import bpy
from mathutils import Vector
d=Path(__file__).resolve().parent
sc=bpy.data.scenes.new('C7_03｜石雕斜光')
bpy.context.window.scene=sc
asset=bpy.data.collections['SM_C7_NicheStatue_LOD0']
inst=bpy.data.objects.new('Muse',None);sc.collection.objects.link(inst);inst.instance_type='COLLECTION';inst.instance_collection=asset
world=bpy.data.worlds.new('Slate Studio');world.use_nodes=True
bg=world.node_tree.nodes.get('Background');bg.inputs[0].default_value=(.045,.061,.09,1);bg.inputs[1].default_value=.31;sc.world=world
def lamp(n,p,t,w,c,s):
    light=bpy.data.lights.new(n,'AREA');light.energy=w;light.color=c;light.shape='DISK';light.size=s
    o=bpy.data.objects.new(n,light);sc.collection.objects.link(o);o.location=p
    o.rotation_euler=(Vector(t)-o.location).to_track_quat('-Z','Y').to_euler()
lamp('Left Rake',(-.83,-.45,1.68),(0,0,.98),38,(1,.91,.77),.32)
lamp('Soft cool fill',(.78,-1.26,1.35),(0,0,1.00),13,(.71,.82,1),.79)
lamp('Edge',(.45,.26,1.53),(0,0,.93),27,(.78,.84,1),.39)
cam=bpy.data.objects.new('Detail',bpy.data.cameras.new('Detail'));sc.collection.objects.link(cam);sc.camera=cam
sc.render.engine='CYCLES';sc.cycles.samples=12;sc.cycles.use_denoising=True;sc.cycles.max_bounces=4
sc.render.threads_mode='FIXED';sc.render.threads=2;sc.render.use_persistent_data=True
sc.render.resolution_x=640;sc.render.resolution_y=540;sc.render.resolution_percentage=100
sc.render.image_settings.file_format='JPEG';sc.render.image_settings.quality=94
for n,p,t,lens in [('face',(.18,-.64,1.43),(.035,-.007,1.27),53),('lyre',(.36,-1.16,1.36),(.066,-.017,.96),52)]:
    cam.location=p;cam.rotation_euler=(Vector(t)-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.lens=lens
    sc.render.filepath=str(d/'review'/('sculpt_'+n+'.jpg'))
    bpy.ops.render.render(write_still=True)
