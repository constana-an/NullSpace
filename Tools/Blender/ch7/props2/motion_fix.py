"""只改源 Blender 的动作审图：先下降平台，确认安全，再向下翻盖。FBX 和静置形状不变。"""
import bpy
s=bpy.context.scene
for name,prop,value in (('Hatch_Pivot','rotation_euler',(0.,0.,0.)),('Lift_Platform_Move','location',(0.,0.,-2.76))):
    ob=bpy.data.objects[name];s.frame_set(24);setattr(ob,prop,value);ob.keyframe_insert(prop,frame=24)
s.frame_set(1)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath,compress=True)
