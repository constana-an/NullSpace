"""Run via Blender in a clean process. Axes here are east, north, height."""
import bpy
import bmesh
from mathutils import Matrix
import json
import sys
from mathutils import Vector
from pathlib import Path

root, out = map(Path, sys.argv[-2:])
source = root/'Tools/Blender/ch8/garden/M9/Garden_V5_M9.blend'
index = json.loads((root/'Assets/_Project/Art/GardenM9/GardenM9.json').read_text())
out.mkdir(exist_ok=True, parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
# Filter connected islands rather than clip triangles. Keep the original corner UVs and wash.
def isolate(mesh, inside):
    bm = bmesh.new()
    bm.from_mesh(mesh)
    discard = []
    for v in bm.verts:
        if v.tag:
            continue
        component = [v]
        v.tag = True
        for vertex in component:
            for edge in vertex.link_edges:
                other = edge.other_vert(vertex)
                if not other.tag:
                    component.append(other)
                    other.tag = True
        if not inside(*(sum((p.co for p in component), Vector())/len(component))):
            discard.extend(component)
    bmesh.ops.delete(bm, geom=discard, context='VERTS')
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()

records = []
def take(label, match, pivot, inside=None):
    rows = {e['name']:e for e in index['geometry'] if match(e['name'], e['tone'])}
    assert rows, label
    with bpy.data.libraries.load(str(source)) as (_, loaded):
        loaded.objects = list(rows)
    for obj, row in zip(loaded.objects, rows.values()):
        mesh = obj.data
        mesh.transform(obj.matrix_world)
        obj.matrix_world = Matrix.Identity(4)
        if inside:
            isolate(mesh, inside)
        if not mesh.polygons:
            bpy.data.objects.remove(obj, do_unlink=True)
            continue
        mesh.transform(Matrix.Translation(-Vector(pivot)))
        mesh.update()
        bpy.context.scene.collection.objects.link(obj)
        obj.name = mesh.name = 'SM_C8_'+label+'_'+row['tone']+'_'+str(len(records))
        records.append(dict(name=obj.name,source=row['name'],piece=label,tone=row['tone'],
                            tris=len(mesh.loop_triangles),uv=len(mesh.uv_layers)))

take('Roof', lambda n,t:'C02_TileRoof' in n or 'A01_Kiln' in n, (-21,-16,3.2),
     lambda x,y,z: -23.8<x<-18.2 and -17.8<y<-14.2 and z>3)
take('Grass', lambda n,t:'A04_Fronds' in n or 'A04_Rain' in n, (-17.9,-17,0),
     lambda x,y,z:x>-21)
take('Bamboo', lambda n,t:'B04_Rain' in n, (-26.27,-7.6,0),
     lambda x,y,z:x<-23 and -10.4<y<-5.2)
take('Plum', lambda n,t:'D08_Blossom' in n, (2.84,-12.48,0),
     lambda x,y,z: -2<x<7 and y<-8)
take('Willow', lambda n,t:'D08_Brook' in n, (-8.43,-11.42,0),
     lambda x,y,z: -12<x<-5 and y<-8.6)
take('Desk', lambda n,t:'H03_Desk' in n, (21.38,21,8), lambda x,y,z:x<22.1 and y>20)
take('Terrace', lambda n,t:'I02_PeakTerrace' in n and t in ('paver','stone','masonry'),
     (23.4,69.6,8), lambda x,y,z:y>61.6 and (7.91<z<7.93 or 7.55<z<7.57))
bpy.context.view_layer.update()
for rec in records:
    o=bpy.data.objects[rec['name']]
    mn,mx = [Vector([fn(c[i] for c in o.bound_box) for i in range(3)]) for fn in (min,max)]
    c=(mn+mx)*.5
    rec.update(group=rec['piece'],center=[c.x,c.z,c.y],size=list(mx-mn))
    print(rec['name'], rec['tris'], mn, mx)
# Unity binds library materials by tone. Keep the source maps in the blend.
for im in bpy.data.images:
    path=root/'Assets/_Project/Art/GardenM2'/Path(im.filepath).name
    if im.filepath and path.is_file():
        im.filepath=str(path)
        im.pack()
bpy.ops.wm.save_as_mainfile(filepath=str(out/'P5.blend'),compress=True)
for label in sorted({r['piece'] for r in records}):
    bpy.ops.object.select_all(action='DESELECT')
    for rec in records:
        if rec['piece']==label:
            o=bpy.data.objects[rec['name']]
            o.select_set(True)
            bpy.context.view_layer.objects.active=o
    assert 'FINISHED' in bpy.ops.export_scene.fbx(filepath=str(out/(label+'.fbx')),object_types={'MESH'},use_selection=True,
    axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,
    mesh_smooth_type='FACE',use_tspace=True,bake_anim=False,path_mode='COPY',embed_textures=True,colors_type='SRGB')
(out/'P5.json').write_text(json.dumps(dict(geometry=records),indent=2)+'\n')
