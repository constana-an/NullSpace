"""Render a cutaway of the main garden, plus test the sightline and passage clearance."""
import bpy,sys,json,math
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
d=Path(sys.argv[-1]);dest=d/'review'
bpy.ops.wm.open_mainfile(filepath=str(d/'Garden_V5_M3.blend'))
s=bpy.context.scene
keep={'Garden','Bamboo','Turns','Banks','Slider','Ring','Joined','Window'}
for c in bpy.data.collections:
    c.hide_viewport=False
    c.hide_render=c.name not in keep
for o in s.objects:
    if o.type=='MESH':o.hide_render='SouthRange' in o.name or not any(c.name in keep for c in o.users_collection)
    if o.type=='LIGHT':o.hide_render=True
verts=[];fs=[]
for o in s.objects:
    if o.type!='MESH' or o.hide_render:continue
    n=len(verts)
    verts.extend(o.matrix_basis@v.co for v in o.data.vertices)
    fs.extend(tuple(n+j for j in f.vertices) for f in o.data.polygons)
tree=BVHTree.FromPolygons(verts,fs)
samples=[]
for x in [-21.5,-18.5,-15.5]:
    v=tree.ray_cast((x,-9.55,1.66),(0,1,0),.98)[0]
    samples.append(dict(x=x,open=v is None))
lanes=[]
for i in range(145):
    x=-14.7+i*.05
    for h in (.06,.16,.25,.5,1,1.55,1.74,1.92,2.1):
        dist=[tree.ray_cast((x,13.09,h),(0,sign,0),2)[3] for sign in (-1,1)]
        if None not in dist:lanes.append((sum(dist),x,h))
print('CHECK',samples,'NARROWEST',min(lanes),flush=True)
(dest/'clearance.json').write_text(json.dumps(dict(windows=samples,rays=len(lanes)*2,minimum=min(lanes)),indent=2))
s.render.engine='CYCLES';s.cycles.device='CPU';s.cycles.samples=6;s.cycles.use_denoising=True
s.render.resolution_x=1900;s.render.resolution_y=1230;s.render.resolution_percentage=100
s.render.image_settings.file_format='PNG';s.render.film_transparent=False
s.render.use_compositing=False
s.world=bpy.data.worlds.new('Paper');s.world.use_nodes=True
n=s.world.node_tree.nodes.get('Background');n.inputs[0].default_value=(.85,.91,1,1);n.inputs[1].default_value=.9
bpy.ops.object.light_add(type='SUN',location=(10,0,20),rotation=(.65,-.45,-.3))
sun=bpy.context.object;sun.data.energy=3.5;sun.data.angle=.12;sun.data.color=(1,.88,.74)
bpy.ops.mesh.primitive_plane_add(size=800,location=(0,0,-2.55))
bpy.ops.object.camera_add(location=(48,-90,82))
cam=bpy.context.object;s.camera=cam
cam.rotation_euler=(Vector((0,0,2))-cam.location).to_track_quat('-Z','Y').to_euler()
cam.data.type='ORTHO';cam.data.ortho_scale=94;cam.data.clip_end=500
s.render.filepath=str(dest/'Axon.png')
bpy.ops.render.render(write_still=True)
assert all(t['open'] for t in samples) and min(lanes)[0]>=2.4
