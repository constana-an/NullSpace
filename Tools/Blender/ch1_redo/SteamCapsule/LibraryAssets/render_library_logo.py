"""Use the existing released-format wordmark mesh, not a retyped font."""
import bpy, sys, math
from pathlib import Path
from mathutils import Vector

source, output = sys.argv[sys.argv.index('--')+1:][:2]
out=Path(output).resolve()
out.mkdir(parents=True,exist_ok=False)
bpy.ops.wm.open_mainfile(filepath=source)
sc=bpy.context.scene
word=bpy.data.objects.get('NULL SPACE')
assert word is not None and word.type=='MESH'
for obj in list(sc.objects):
    if obj != word: bpy.data.objects.remove(obj,do_unlink=True)
word.parent=None
word.location=(0,0,0)
word.rotation_euler=(0,0,0)
word.scale=(1,1,1)
bbox=[Vector(v) for v in word.bound_box]
x0,x1=min(v.x for v in bbox),max(v.x for v in bbox)
y0,y1=min(v.y for v in bbox),max(v.y for v in bbox)
w,h=x1-x0,y1-y0
assert w > h > 0
word.location=(-(x0+x1)/2,-(y0+y1)/2,0)
def srgb(v): return v/12.92 if v < .04045 else ((v+.055)/1.055)**2.4
cream=tuple(srgb(x/255) for x in (246,235,217))+(1,)
m=bpy.data.materials.new('NULL SPACE · brand ivory')
n=m.node_tree.nodes; n.clear()
emit=n.new('ShaderNodeEmission'); emit.inputs['Color'].default_value=cream
m.node_tree.links.new(emit.outputs[0],n.new('ShaderNodeOutputMaterial').inputs['Surface'])
word.data.materials.clear()
word.data.materials.append(m)
camdata=bpy.data.cameras.new('Steam Library Logo Camera')
camdata.type='ORTHO'
camdata.ortho_scale=w/0.95
cam=bpy.data.objects.new(camdata.name,camdata)
sc.collection.objects.link(cam)
cam.location=(0,0,5)
sc.camera=cam
sc.render.resolution_x=1280
sc.render.resolution_y=2*math.ceil((1280*0.95*h/w)/1.82)
sc.render.resolution_percentage=100
sc.render.engine='CYCLES'
sc.cycles.samples=6
sc.render.film_transparent=True
sc.render.image_settings.file_format='PNG'
sc.render.image_settings.color_mode='RGBA'
sc.render.image_settings.color_depth='8'
sc.view_settings.view_transform='Standard'
sc.view_settings.exposure=0
sc.view_settings.gamma=1.0
sc.render.filepath=f'//NULL_SPACE_Library_Logo_1280x{sc.render.resolution_y}.png'
sc.name='NULL SPACE transparent Steam Library wordmark'
for image in list(bpy.data.images):
    if image.users==0: bpy.data.images.remove(image)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(out/'NULL_SPACE_Library_Logo.blend'))
bpy.ops.render.render(write_still=True)
