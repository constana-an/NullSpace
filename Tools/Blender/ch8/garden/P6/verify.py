import bpy,sys,json
from pathlib import Path
from mathutils import Vector
d=Path(sys.argv[-1])
bpy.ops.wm.read_factory_settings(use_empty=True)
rows=json.loads((d/'P6.json').read_text())['geometry']
for group in sorted({r['group'] for r in rows}):
    bpy.ops.import_scene.fbx(filepath=str(d/(group+'.fbx')))
assert len(rows)==len(bpy.data.objects)
for row in rows:
    obj=bpy.data.objects[row['name']]
    m=obj.data
    world=[obj.matrix_world @ Vector(p) for p in obj.bound_box]
    lo,hi=[Vector([fn(p[i] for p in world) for i in range(3)]) for fn in (min,max)]
    c=(hi+lo)/2
    assert (Vector(row['center'])-Vector((c.x,c.z,c.y))).length<.001, obj.name
    assert (hi-lo-Vector(row['size'])).length<.001 and min(obj.scale)>0
    assert len(m.loop_triangles)==row['tris'] and len(m.materials)==1 and len(m.uv_layers)==row['uv']>0
    assert all(f.area>1e-10 for f in m.polygons)
    assert len(m.uv_layers)==2 and not m.validate()
    m.calc_tangents()
    assert all(l.tangent.length>.98 for l in m.loops)
    m.free_tangents()
print('P6 round trip OK:',len(rows),'meshes')
