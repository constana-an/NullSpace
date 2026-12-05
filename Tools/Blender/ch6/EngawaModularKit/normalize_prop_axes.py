"""Bake up-axis into FBX mesh vertices for ArtParts, which intentionally replaces imported root rotation."""
from pathlib import Path
import bpy,json,sys
from mathutils import Vector
base=Path(__file__).resolve().parent.parents[3]
art=base/'Assets/_Project/Art/Models/Parts'
packs=('SnowInnTrailDressing','SnowInnThresholdDressing','SnowInnOnsenGuestroom','SnowInnRotenburoKit')
out=art/'SnowInnEngawaFitted'/'Normalized'
out.mkdir(parents=True,exist_ok=True)
checks={}
bpy.ops.wm.read_factory_settings(use_empty=True)
def measure():
    vv=[]; n=0
    for ob in bpy.context.scene.objects:
        if ob.type!='MESH':continue
        ob.data.calc_loop_triangles();n+=len(ob.data.loop_triangles)
        vv.extend(ob.matrix_world@v.co for v in ob.data.vertices)
    return n,[[min(p[i] for p in vv) for i in range(3)],[max(p[i] for p in vv) for i in range(3)]]
def clean():
    for ob in list(bpy.context.scene.objects):bpy.data.objects.remove(ob,do_unlink=True)
    for ob in list(bpy.data.meshes):
        if not ob.users:bpy.data.meshes.remove(ob)
    for m in list(bpy.data.materials):
        if not m.users:bpy.data.materials.remove(m)
for pack in packs:
    dest=out/pack;dest.mkdir(exist_ok=True)
    for path in sorted((art/pack).glob('SM_*.fbx')):
        clean()
        assert bpy.ops.import_scene.fbx(filepath=str(path))=={'FINISHED'}
        a,b=measure()
        pivot=Vector((0,0,0));bpy.context.scene.cursor.location=pivot
        bpy.ops.object.select_all(action='SELECT')
        # Round-trip from Blender-native coordinates. Apply all helper transforms before writing a mesh-only FBX.
        bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
        dest_path=dest/path.name
        assert bpy.ops.export_scene.fbx(filepath=str(dest_path),use_selection=True,object_types={'MESH'},
            axis_forward='-Z',axis_up='Y',bake_space_transform=True,apply_scale_options='FBX_SCALE_UNITS',
            use_triangles=True,bake_anim=False)=={'FINISHED'}
        clean()
        assert bpy.ops.import_scene.fbx(filepath=str(dest_path))=={'FINISHED'}
        c,d=measure();assert a==c and all(abs(x-y)<.002 for r,s in zip(b,d) for x,y in zip(r,s)),(path,b,d)
        checks[path.stem]={'triangleCount':a,'boundsMetres':b,'roundTripBoundsMetres':d}
(out/'AxisBakeQA.json').write_text(json.dumps(checks,indent=2)+'\n')
print('Normalized',len(checks),'original FBX files without replacing them.')
