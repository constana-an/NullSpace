"""Export the V10.3 walk test's presentation mesh with projected surface UVs."""
import bpy
import bmesh
import json
import math
import sys
from pathlib import Path
from mathutils import Matrix, Vector

out = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
out.mkdir(parents=True, exist_ok=True)
scene = bpy.context.scene
layer = scene.view_layers['Main Map']
bpy.context.window.view_layer = layer
objects = [
    ob for ob in layer.objects if ob.type in {'FONT', 'MESH'} and ob.visible_get(view_layer=layer)
    and not ob.hide_render and ob.name.startswith(('SM_PS_', 'FT_PS_'))
    and ob.name not in {'SM_PS_Nave_Transverse_Water_Study', 'SM_PS_V6_Courtyard_Impact_Foam'}
]
rounded = {
    'Street_Paving_And_Stairs', 'V3_Opera_Portal_Archivolt_And_Street_Trim',
    'V7_Tower_Open_Exit_Portal', 'V10_1_Inverted_Portal_Window_And_Stair',
    'V10_1_V9_Half_Round_Overflow_Mouth', 'V9_B_Portal_Stonework',
    'V2_Cistern_Vaults_And_Carved_Stones',
}

def style(name):
    label = name.removeprefix('M_PS_').lower()
    if 'brick' in label:
        return 'brick'
    if label.startswith('wetpaving') or label.endswith(('inspection_paving', 'wet_seam', 'wet_stone', 'wet_overflow_stone')):
        return 'wet'
    if any(k in label for k in ('limestone', 'calcite', 'travertine', 'tread', 'coping', 'ashlar', 'threshold_stone')):
        return 'limestone'
    if any(k in label for k in ('basalt', 'slate', 'foundation', 'substructure', 'drain_bed', 'mortar')):
        return 'slate'
    return ''

materials = {mat.name: style(mat.name) for ob in objects for mat in ob.data.materials if mat}
styles = {name: kind for name, kind in materials.items() if kind}
(out/'SurfaceStyles.json').write_text(json.dumps({'materials':[{'name':n,'style':s} for n,s in sorted(styles.items())]}, indent=2))
for ob in objects:
    for modifier in ob.modifiers:
        if modifier.type == 'BEVEL':
            modifier.segments = min(modifier.segments, 2 if ob.name.removeprefix('SM_PS_') in rounded else 1)
        modifier.show_viewport = True
layer.update()
dg = bpy.context.evaluated_depsgraph_get()

def project_uv(mesh, matrix):
    slots = {i for i, m in enumerate(mesh.materials) if m and m.name in styles}
    if not slots:
        return
    uv = mesh.uv_layers.active or mesh.uv_layers.new(name='UVMap')
    points = [matrix @ v.co for v in mesh.vertices]
    direction = matrix.to_3x3().inverted().transposed()
    for face in mesh.polygons:
        if face.material_index not in slots:
            continue
        normal = direction @ face.normal
        axis = max(range(3), key=lambda i: abs(normal[i]))
        # Match U/V handedness to the face to keep projected normal detail consistent.
        u, v = [(1,2), (0,2), (0,1)][axis]
        sign = (-1 if normal[axis] < 0 else 1) * (-1 if axis == 1 else 1)
        tile = 1.55 if styles[mesh.materials[face.material_index].name] == 'brick' else 2.05
        for index in face.loop_indices:
            p = points[mesh.loops[index].vertex_index]
            uv.data[index].uv = (sign * p[u]/tile, p[v]/tile)

def seat_nave_stairs(mesh, matrix):
    """Saw a pocket for the foot of the stair in the individual curved vault stones."""
    # Work on intersecting stones separately. Adjacent courses overlap under the floor.
    low = Vector((79.24,27.97,7.35))
    high = Vector((83.282,28.98,8.52))
    bpy.ops.mesh.primitive_cube_add(size=1, location=(low+high)*.5)
    cutter = bpy.context.object
    cutter.dimensions = high-low
    bm = bmesh.new()
    bm.from_mesh(mesh)
    remaining = set(bm.verts)
    stones = []
    for seed in bm.verts:
        if seed not in remaining:
            continue
        remaining.remove(seed)
        stone, queue = [seed], [seed]
        while queue:
            v = queue.pop()
            for edge in v.link_edges:
                other = edge.other_vert(v)
                if other in remaining:
                    remaining.remove(other)
                    queue.append(other)
                    stone.append(other)
        coords = [matrix @ v.co for v in stone]
        if all(max(p[i] for p in coords)>low[i] and min(p[i] for p in coords)<high[i] for i in range(3)):
            stones.append(stone)
    for stone in stones:
        points = {v:i for i,v in enumerate(stone)}
        faces = sorted({f for v in stone for f in v.link_faces}, key=lambda f:f.index)
        part = bpy.data.meshes.new('Stair bedding stone')
        part.from_pydata([v.co for v in stone], [], [[points[v] for v in f.verts] for f in faces])
        for mat in mesh.materials:
            part.materials.append(mat)
        for poly, face in zip(part.polygons, faces):
            poly.material_index = face.material_index
        obj = bpy.data.objects.new(part.name, part)
        scene.collection.objects.link(obj)
        obj.matrix_world = matrix
        cut = obj.modifiers.new('Stair pocket','BOOLEAN')
        cut.operation, cut.solver, cut.object = 'DIFFERENCE', 'EXACT', cutter
        layer.update()
        evaluated = obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
        clipped = evaluated.to_mesh()
        # Only this stone's faces change. All tiling UVs are projected after the cut.
        bmesh.ops.delete(bm, geom=stone, context='VERTS')
        verts = [bm.verts.new(v.co) for v in clipped.vertices]
        for face in clipped.polygons:
            bm.faces.new([verts[i] for i in face.vertices]).material_index = face.material_index
        evaluated.to_mesh_clear()
        bpy.data.objects.remove(obj,do_unlink=True)
        bpy.data.meshes.remove(part)
    cutter_mesh = cutter.data
    bpy.data.objects.remove(cutter,do_unlink=True)
    bpy.data.meshes.remove(cutter_mesh)
    bm.to_mesh(mesh)
    bm.free()


converted = []
checks = {}
for ob in objects:
    mesh = bpy.data.meshes.new_from_object(ob.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    matrix = ob.matrix_world.copy()
    if ob.name == 'SM_PS_Sideways_Nave_Vault_Stone_Rings':
        seat_nave_stairs(mesh, matrix)
    if 'V9_B_Cistern' in ob.name:
        # Tuck the existing B sign toward its approach. Keep every face oriented the same way.
        matrix.translation += Vector((0, .49, 0))
        if ob.name.endswith('Plaque_Hangers'):
            inv = matrix.inverted()
            for vert in mesh.vertices:
                point = matrix @ vert.co
                point.z += .34 * max(0, min(1, (-.29-point.z)/1.96))
                vert.co = inv @ point
        else:
            matrix.translation += Vector((0, 0, .34))
    if ob.name == 'SM_PS_V4_Court_Arrival_Guide_Stones':
        # The dashed brass line was decorative. The lanterns and step remain as the entrance landmarks.
        mesh_bm = bmesh.new()
        mesh_bm.from_mesh(mesh)
        dashes = [face for face in mesh_bm.faces if all(
            -5.0 < (matrix @ v.co).x < 1.6 and -8.98 < (matrix @ v.co).y < -8.87
            for v in face.verts)]
        bmesh.ops.delete(mesh_bm, geom=dashes, context='FACES')
        mesh_bm.to_mesh(mesh)
        mesh_bm.free()
    if ob.name == 'SM_PS_V7_Tower_Exit_Bronze_And_Beacons':
        # The circle above the arch is a keystone medallion. Seat it against the archivolt.
        inv = matrix.inverted()
        for vert in mesh.vertices:
            point = matrix @ vert.co
            if point.z > 19.12:
                point.y = 47.015 + .28*(point.y-46.87)
                vert.co = inv @ point
    mesh.update()
    project_uv(mesh, matrix)
    # BVH import keeps the exact Blender names the test runner and materials reference.
    name = ob.name + ('_Mesh' if ob.type == 'FONT' else '')
    ob.name = name + '_Source'
    copy = bpy.data.objects.new(name, mesh)
    scene.collection.objects.link(copy)
    copy.matrix_world = matrix
    converted.append(copy)
    if name.removeprefix('SM_PS_') in rounded or 'V9_B_Cistern' in name or 'Exit_Bronze_And_Beacons' in name:
        mesh.calc_loop_triangles()
        checks[name] = {'triangles':len(mesh.loop_triangles),'zeroArea':sum(t.area < 1e-11 for t in mesh.loop_triangles)}
        if name.removeprefix('SM_PS_') in rounded:
            checks[name]['projectedUV'] = bool(mesh.uv_layers.active)

# A recessed mortar bed stops skylight through the block joints. Keep the true clerestory openings.
def vault_backing():
    vertices, faces = [], []
    for bay in range(20):
        for step in range(32):
            if bay in range(1,16,2) and step in (9,10,23,24):
                continue
            offset = len(vertices)
            for angle, depth in ((step,bay),(step,bay+1),(step+1,bay+1),(step+1,bay)):
                theta = math.pi*angle/32
                vertices.append((75.6 + 18.29*math.sin(theta), 19.10 + depth*.988, 14.62 + 8.11*math.cos(theta)))
            faces.append((offset,offset+1,offset+2,offset+3))
    mesh = bpy.data.meshes.new('Nave mortar backing')
    mesh.from_pydata(vertices, [], faces)
    mesh.materials.append(bpy.data.materials['M_PS_MortarShadow'])
    mesh.update()
    project_uv(mesh, Matrix.Identity(4))
    obj = bpy.data.objects.new('SM_PS_Nave_Mortar_Backing', mesh)
    scene.collection.objects.link(obj)
    converted.append(obj)
    mesh.calc_loop_triangles()
    checks[obj.name] = {'triangles':len(mesh.loop_triangles),'zeroArea':sum(t.area < 1e-11 for t in mesh.loop_triangles)}

vault_backing()

for name, p in [('Origin',(0,0,0)),('X',(1,0,0)),('Y',(0,1,0)),('Z',(0,0,1))]:
    ob = bpy.data.objects.new('PS_Axis_'+name, None)
    scene.collection.objects.link(ob)
    ob.location = p
    converted.append(ob)
bpy.ops.object.select_all(action='DESELECT')
for ob in converted:
    ob.select_set(True)
layer.objects.active = converted[0]
scene.unit_settings.system='METRIC'
scene.unit_settings.scale_length=1
result=bpy.ops.export_scene.fbx(filepath=str(out/'ParadoxV103_Lookdev.fbx'), use_selection=True,
    axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
    object_types={'MESH','EMPTY'}, bake_anim=False, add_leaf_bones=False, mesh_smooth_type='FACE',
    use_triangles=True, use_mesh_modifiers=False, use_tspace=False, path_mode='STRIP')
assert result == {'FINISHED'}
(out/'PresentationMesh_QA.json').write_text(json.dumps(checks,indent=2))
print('PARADOX_LOOKDEV', len(converted)-4, len(styles), checks, flush=True)
