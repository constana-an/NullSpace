"""Blender headless, open a generated bank and render orthographic asset sheets."""
import bpy
import math
import sys
from pathlib import Path
from mathutils import Vector

out=Path(sys.argv[sys.argv.index("--")+1])
sc=bpy.context.scene
objects=sorted((o for o in sc.objects if o.type=="MESH"), key=lambda o:o.name)
ncol=4
captions=[]
for i,o in enumerate(objects):
    s=2.25/max(o.dimensions)
    o.scale=(s,s,s)
    o.location=((i%ncol-1.5)*3.05,(i//ncol-.5)*3.5,0)
    label=bpy.data.curves.new(o.name+"_label","FONT")
    label.body=o.name.replace("SM_SIN_","").replace("_"," ")
    label.size=.24
    label.align_x="CENTER"
    caption=bpy.data.objects.new("Label",label)
    caption.location=o.location+Vector((0,-1.13,.055))
    caption.rotation_euler.x=math.radians(25)
    caption.color=(.72,.76,.89,1)
    sc.collection.objects.link(caption)
    captions.append((o,caption))
sc.render.engine="BLENDER_WORKBENCH"
sc.render.resolution_x=1340
sc.render.resolution_y=826
sc.render.resolution_percentage=100
style=sc.display.shading
style.light="STUDIO"
style.color_type="MATERIAL"
style.show_cavity=True
style.cavity_type="BOTH"
style.show_shadows=True
style.show_specular_highlight=True
style.background_type="WORLD"
sc.world=bpy.data.worlds.new("Backdrop")
sc.world.color=(.055,.068,.10)
cam=bpy.data.cameras.new("Sheet")
ob=bpy.data.objects.new("Sheet",cam)
sc.collection.objects.link(ob)
cam.type="ORTHO"
cam.ortho_scale=12.7
sc.camera=ob
for n,p in [("Nature_Front",(0,-14,15)),("Nature_Back",(0,14,15))]:
    ob.location=p
    if p[1]>0:
        for anchor, caption in captions:
            caption.location=anchor.location+Vector((0,1.13,.055))
            caption.rotation_euler=(math.radians(25),0,math.pi)
    ob.rotation_euler=(-ob.location+Vector((0,0,.62))).to_track_quat("-Z","Y").to_euler()
    sc.render.filepath=str(out/(n+".png"))
    bpy.ops.render.render(write_still=True)
