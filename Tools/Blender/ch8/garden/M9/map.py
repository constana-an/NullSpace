"""Project the Unity motor paths and eye positions into the orthographic overview."""
import bpy,json,sys
from pathlib import Path
from mathutils import Vector
from bpy_extras.object_utils import world_to_camera_view
d=Path(sys.argv[-1])
sc=bpy.context.scene
sc.render.resolution_x=2250;sc.render.resolution_y=1500
bpy.ops.object.camera_add(location=(53,-103,86))
cam=sc.camera=bpy.context.object;cam.data.type='ORTHO';cam.data.ortho_scale=91
cam.rotation_euler=(Vector((0,0,2))-cam.location).to_track_quat('-Z','Y').to_euler()
bpy.context.view_layer.update()
def pos(v):
    p=world_to_camera_view(sc,cam,Vector((v['x'],v['z'],v['y'])))
    return [round(p.x*100,3),round(100-p.y*100,3)]
art=d/'art'
if not art.exists():art=Path(sys.argv[-2])/'Assets/_Project/Art/GardenM9'
paths={p['id']:[pos(v) for v in p['points']] for p in json.loads((art/'GardenM9.json').read_text())['paths'][:4]}
shots={e['name']:pos(e['eye']) for e in json.loads((art/'Views.json').read_text())['shots'] if e['scene'] in [1,2]}
(d/'review/map.json').write_text(json.dumps(dict(paths=paths,shots=shots),indent=2))
