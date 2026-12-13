"""Two front elevations, isolated from the scene to inspect the bore correspondence."""
import bpy,sys,bmesh,json
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
d=Path(sys.argv[-1]);dest=d/'review'
bpy.ops.wm.open_mainfile(filepath=str(d/'Garden_V5_M4.blend'))
s=bpy.context.scene
for c in bpy.data.collections:c.hide_viewport=False
for o in s.objects:o.hide_render=True
s.render.engine='CYCLES';s.cycles.device='CPU';s.cycles.samples=2;s.cycles.use_denoising=False
s.render.resolution_x=700;s.render.resolution_y=800;s.render.resolution_percentage=100
s.render.image_settings.file_format='PNG';s.render.film_transparent=False;s.view_settings.view_transform='Standard'
s.world=bpy.data.worlds.new('White');s.world.use_nodes=True
bg=s.world.node_tree.nodes.get('Background');bg.inputs[0].default_value=(.975,.952,.884,1);bg.inputs[1].default_value=1
ink=bpy.data.materials.new('Ink');ink.use_nodes=True
nodes=ink.node_tree.nodes;em=nodes.new('ShaderNodeEmission');em.inputs[0].default_value=(.012,.041,.052,1)
ink.node_tree.links.new(em.outputs[0],nodes.get('Material Output').inputs['Surface'])
bpy.ops.object.camera_add(location=(0,-68,0));cam=bpy.context.object;s.camera=cam
cam.data.type='ORTHO';cam.data.clip_end=300
r=bpy.data.objects['SM_C8_A04_ThreeBores']
mountain=bpy.data.objects['SM_C8_M4_G01_Karst_karst']
record=[]
for name,src in [('stone_profile',r),('cliff_profile',mountain)]:
    me=src.data.copy();bm=bmesh.new();bm.from_mesh(me)
    if src==mountain:
        # First island in the batch is the named mountain, the others are the distant ranges.
        bm.verts.ensure_lookup_table()
        seed=bm.verts[0];part={seed};queue=[seed]
        while queue:
            u=queue.pop()
            for e in u.link_edges:
                v=e.other_vert(u)
                if v not in part:queue.append(v);part.add(v)
        bmesh.ops.delete(bm,geom=[v for v in bm.verts if v not in part],context='VERTS')
    assert len(bm.verts)==len(r.data.vertices)
    record.append(dict(subject=name,vertices=len(bm.verts),euler=len(bm.verts)-len(bm.edges)+len(bm.faces)))
    bm.to_mesh(me);bm.free()
    if src==mountain:
        bvh=BVHTree.FromPolygons([v.co.copy() for v in me.vertices],[tuple(p.vertices) for p in me.polygons])
        eye=Vector((0,0,1.65))
        openings=[]
        for x,h in [(-.12,.205),(.091,1.0),(-.156,1.723)]:
            target=Vector((16*x,22,15*h-.91))
            openings.append(bvh.ray_cast(eye,(target-eye).normalized())[0] is None)
        print('FROM BRIDGE',openings)
        record[-1]['open_from_bridge']=openings
        assert all(openings)
    me.materials.clear();me.materials.append(ink)
    o=bpy.data.objects.new(name,me);s.collection.objects.link(o);bpy.context.view_layer.update()
    center=sum((Vector(v) for v in o.bound_box),Vector())/8
    cam.location=center+(Vector((35.2671,-48.541,0)) if src==r else Vector((0,-60,0)));cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.ortho_scale=max(o.dimensions.z*1.11,o.dimensions.x*1.31)
    s.render.filepath=str(dest/(name+'.png'));bpy.ops.render.render(write_still=True)
    o.hide_render=True
print(record)
(dest/'profiles.json').write_text(json.dumps(record,indent=2))
