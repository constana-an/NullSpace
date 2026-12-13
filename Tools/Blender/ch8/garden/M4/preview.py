"""Render the two linked Blender presentation scenes without simulation or the Unity shaders."""
import bpy,sys
from pathlib import Path
d=Path(sys.argv[-1])
bpy.ops.wm.open_mainfile(filepath=str(d/'Garden_V5_M4.blend'))
for name,key in [('01 Night garden','night_blender'),('02 Stone valley','stone_blender')]:
    sc=bpy.data.scenes[name];bpy.context.window.scene=sc
    sc.render.filepath=str(d/'review'/(key+'.png'))
    sc.cycles.samples=5;sc.cycles.device='CPU'
    print(name,sc.camera.name,flush=True)
    bpy.ops.render.render(write_still=True,scene=name)
