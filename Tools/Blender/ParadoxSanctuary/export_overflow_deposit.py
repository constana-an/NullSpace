"""Run in the V10.3 source blend with Blender -b -P this_file -- output.fbx."""
import sys
from pathlib import Path

import bpy
from mathutils import Vector

source = bpy.data.objects["SM_PS_V10_1_V9_Half_Round_Overflow_Mouth"]
evaluated = source.evaluated_get(bpy.context.evaluated_depsgraph_get())
mesh = evaluated.to_mesh()
mesh.calc_loop_triangles()
stone = "M_PS_V10_2_Light_Wet_Overflow_Ring"
vertices, faces, lookup = [], [], {}
offset = Vector((.0035, 0, .003))
normals = evaluated.matrix_world.to_3x3().inverted().transposed()
for tri in mesh.loop_triangles:
    if mesh.materials[tri.material_index].name != stone:
        continue
    normal = (normals @ tri.normal).normalized()
    points = [evaluated.matrix_world @ mesh.vertices[index].co for index in tri.vertices]
    if normal.dot(offset) < .0015 or min(p.y for p in points) > 1.27:
        continue
    face = []
    for surface_point in points:
        point = surface_point + offset
        key = tuple(round(v, 5) for v in point)
        if key not in lookup:
            lookup[key] = len(vertices)
            vertices.append(key)
        face.append(lookup[key])
    faces.append(face)
evaluated.to_mesh_clear()
assert faces
layer = bpy.data.meshes.new("Overflow mineral skin")
layer.from_pydata(vertices, [], faces)
layer.update()
assert not layer.validate()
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
# The shader uses surveyed world coordinates. Every triangle follows the existing
# stone with a small outward offset, including the upper edge seen from the gallery.
output = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
assert bpy.ops.export_scene.fbx(filepath=str(output), use_selection=True, axis_forward="-Z",
    axis_up="Y", apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True,
    object_types={"MESH"}, bake_anim=False, add_leaf_bones=False) == {"FINISHED"}
print("OVERFLOW_DECAL", len(faces), "triangles")
