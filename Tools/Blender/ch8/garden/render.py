import bpy,sys,os
from pathlib import Path
P=Path(__file__).resolve().parent
bpy.ops.wm.open_mainfile(filepath=str(P/'Garden_V5_M0.blend'))
args=sys.argv[sys.argv.index('--')+1:]
tasks=['01:Axon','01:Top','01:C8_entry_sill','01:C8_rock_leaf','01:C8_slide','01:C8_under','01:C8_over','01:C8_gap','01:C8_bank','01:C8_ring','01:C8_frame','01:C8_threshold','02:C8_gap','03:C8_frame','04:Valley','05:Night','06:Outer','01:Junction','01:C8_return','01:Bridge_sight','04:Stone_Axon']
for pair in (args or tasks):
    id,cam=pair.split(':')
    s=next(s for s in bpy.data.scenes if s.name.startswith(id))
    bpy.context.window.scene=s;s.camera=bpy.data.objects[cam]
    s.render.resolution_percentage=100
    s.render.resolution_x=1920 if cam=='Axon' else 1280
    s.render.resolution_y=1360 if cam=='Axon' else (990 if cam=='Top' else 720)
    if cam=='Axon':s.camera.data.ortho_scale=81
    s.render.image_settings.file_format='PNG'
    s.render.filepath=str(P/'review'/f'{id}_{cam}.png')
    s.cycles.samples=5 if cam=='Axon' else 3
    bpy.ops.render.render(write_still=True,scene=s.name)

