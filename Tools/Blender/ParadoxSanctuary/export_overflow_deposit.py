"""Run in the V10.3 source blend with Blender -b -P this_file -- output.fbx."""
import sys
from pathlib import Path

import bpy
from mathutils import Vector

arch = "SM_PS_V10_1_V9_Half_Round_Overflow_Mouth"
platform = "SM_PS_V9_Platform_Floor_And_Bearings"
ring_material = "M_PS_V10_2_Light_Wet_Overflow_Ring"
plinth_material = "M_PS_V6_Waterline_Basalt"
pavers = {"M_PS_WetPaving", "M_PS_WetPavingPale", "M_PS_WetPavingSlate"}

vertices, faces, lookup, floor_mask = [], [], {}, []
deps = bpy.context.evaluated_depsgraph_get()
for name, floor in [(arch, False), (platform, True)]:
    obj = bpy.data.objects[name].evaluated_get(deps)
    mesh = obj.to_mesh()
    mesh.calc_loop_triangles()
    normals = obj.matrix_world.to_3x3().inverted().transposed()
    offset = Vector((0, 0, .004)) if floor else Vector((.0035, 0, .003))
    for tri in mesh.loop_triangles:
        material = mesh.materials[tri.material_index].name
        normal = (normals @ tri.normal).normalized()
        points = [obj.matrix_world @ mesh.vertices[index].co for index in tri.vertices]
        if floor:
            # Only the top surfaces of pavers between the arch and the drain.
            if material not in pavers or normal.z < .98:
                continue
            if (max(p.x for p in points) < 23.40 or min(p.x for p in points) > 25.95 or
                    max(p.y for p in points) < -.30 or min(p.y for p in points) > 1.45):
                continue
        elif (material not in {ring_material, plinth_material} or normal.dot(offset) < .0015
              or min(p.y for p in points) > 1.56):
            continue
        face = []
        for surface_point in points:
            pos = tuple(round(v, 5) for v in surface_point + offset)
            key = (pos, floor)
            if key not in lookup:
                lookup[key] = len(vertices)
                vertices.append(pos)
                floor_mask.append(floor)
            face.append(lookup[key])
        faces.append(face)
    obj.to_mesh_clear()

assert any(floor_mask) and not all(floor_mask)
layer = bpy.data.meshes.new("Overflow mineral skin")
layer.from_pydata(vertices, [], faces)
layer.update()
assert not layer.validate()
mask = layer.color_attributes.new(name="Pavement", type="BYTE_COLOR", domain="POINT")
for color, floor in zip(mask.data, floor_mask):
    color.color = (float(floor), 0, 0, 1)
overlay = bpy.data.objects.new(layer.name, layer)
bpy.context.scene.collection.objects.link(overlay)
bpy.ops.object.select_all(action="DESELECT")
overlay.select_set(True)
bpy.context.view_layer.objects.active = overlay
layer.materials.append(bpy.data.materials.new("Overflow mineral deposit"))
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(island_margin=.025)
bpy.ops.object.mode_set(mode="OBJECT")
output = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
assert bpy.ops.export_scene.fbx(filepath=str(output), use_selection=True, axis_forward="-Z",
    axis_up="Y", apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True,
    colors_type="LINEAR", object_types={"MESH"}, bake_anim=False, add_leaf_bones=False) == {"FINISHED"}
print("OVERFLOW_DECAL", len(faces), "triangles")
