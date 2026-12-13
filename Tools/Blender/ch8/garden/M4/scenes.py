"""Reset inherited collection render flags for scene-linked variants."""
import bpy,sys
from pathlib import Path
d=Path(sys.argv[-1])
path=str(d/'Garden_V5_M4.blend')
bpy.ops.wm.open_mainfile(filepath=path)
bpy.context.preferences.filepaths.save_version=0
for c in bpy.data.collections:
    if c.name in ('Summit','Outer','Broken'):continue
    print(c.name,c.hide_render,c.hide_viewport,flush=True)
    c.hide_render=False;c.hide_viewport=False
    for o in c.objects:
        if o.type=='MESH':
            o.hide_render=False;o.hide_viewport=False
for scene in bpy.data.scenes:
    layer=scene.view_layers[0]
    for c in layer.layer_collection.children:
        if scene.name=='01 Night garden':c.exclude=c.name not in ('Night','Moon','Glow')
        else:c.exclude=False
        c.hide_viewport=False
    layer.update()
    print(scene.name,[c.name for c in layer.layer_collection.children if not c.exclude])
bpy.ops.wm.save_as_mainfile(filepath=path,compress=True)
