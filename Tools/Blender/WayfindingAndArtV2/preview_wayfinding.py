"""Show the backing finishes and live lettering safe area without baking names into the assets."""
from pathlib import Path
import math,sys
import bpy
from mathutils import Vector
out=Path(sys.argv[sys.argv.index("--")+1])
sc=bpy.context.scene
obs=sorted((o for o in sc.objects if o.type=="MESH"),key=lambda o:o.name)
plate=[o for o in obs if o.get("keep_runtime_text")]
props=[o for o in obs if not o.get("keep_runtime_text")]
ink=(.055,.074,.105,1); ivory=(.82,.79,.72,1)
def text(label,x,y,z,size,color):
    font=bpy.data.curves.new("Preview text","FONT")
    font.body=label;font.size=size;font.align_x="CENTER";font.align_y="CENTER"
    ob=bpy.data.objects.new(label,font);sc.collection.objects.link(ob)
    ob.location=(x,y,z);ob.rotation_euler.x=math.pi/2;ob.color=color
    m=bpy.data.materials.new("Preview lettering");m.diffuse_color=color;font.materials.append(m)
for i,o in enumerate(plate):
    x=(i%3-1)*2.15;z=(1-i//3)*1.15
    o.location=(x,0,z)
    n=["GALLERY B","SORTING","FOLD STUDY","LIBRARY →","EAST VAULT","SNOW INN"][i]
    text(n,x,-o.dimensions.y-.017,z,min(.117,o["text_window_width_m"]/(len(n)*.62)),ink if i in (0,2,3) else ivory)
    if i==5:
        text("CONNECTED",x,-o.dimensions.y-.018,z-.15,.052,ivory)
    text(["01 · Architecture","02 · Logistics","03 · Paper","04 · School","05 · Monument","06 · Snow Inn"][i],x,-.1,z-.435,.116,ivory)
for i,o in enumerate(props):
    x=(i-1.5)*1.73;z=-.97
    o.location=(x,0,z);o.scale=(.84,.84,.84)
    text(o.name.split("_")[-1].replace("RecessedWallLamp","Wall lamp").replace("ServiceConduit","Conduit").replace("FloorJoint","Floor seam").replace("ReturnVent","Return vent"),x,-.1,z-.27,.103,ivory)
style=sc.display.shading
sc.render.engine="BLENDER_WORKBENCH"
style.light="STUDIO";style.color_type="MATERIAL";style.show_cavity=True
style.cavity_type="BOTH";style.show_shadows=True;style.background_type="WORLD"
sc.world=bpy.data.worlds.new("Dark Studio")
sc.world.color=(.055,.068,.10)
sc.render.resolution_x=1480;sc.render.resolution_y=780
sc.render.resolution_percentage=100
d=bpy.data.cameras.new("Plate view")
d.type="ORTHO";d.ortho_scale=7.05
cam=bpy.data.objects.new("Plate view",d);sc.collection.objects.link(cam);sc.camera=cam
for filename,loc in (("Wayfinding_Front",(0,-12,.65)),("Wayfinding_Oblique",(2,-12,2))):
    cam.location=loc
    cam.rotation_euler=(Vector((0,0,.03))-cam.location).to_track_quat("-Z","Y").to_euler()
    sc.render.filepath=str(out/(filename+".png"))
    bpy.ops.render.render(write_still=True)
