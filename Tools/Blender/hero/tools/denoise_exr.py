"""Denoise a baked lightmap EXR with OpenImageDenoise through Blender's compositor (Cycles does not denoise bakes).

Blender -b --factory-startup -P Tools/Blender/hero/tools/denoise_exr.py -- <in.exr> <out.exr>
"""
import sys

import bpy

a = sys.argv[sys.argv.index("--") + 1:]
src, dst = a[0], a[1]
img = bpy.data.images.load(src)
w, h = img.size
sc = bpy.context.scene
sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = w, h, 100
tree = bpy.data.node_groups.new("Denoise", "CompositorNodeTree")
sc.compositing_node_group = tree
tree.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
n_img = tree.nodes.new("CompositorNodeImage")
n_img.image = img
n_dn = tree.nodes.new("CompositorNodeDenoise")
for name, val in (("HDR", True),):
    if name in n_dn.inputs:
        n_dn.inputs[name].default_value = val
out = tree.nodes.new("NodeGroupOutput")
tree.links.new(n_img.outputs["Image"], n_dn.inputs["Image"])
tree.links.new(n_dn.outputs["Image"], out.inputs[0])
ims = sc.render.image_settings
ims.file_format, ims.color_depth, ims.exr_codec = "OPEN_EXR", "16", "ZIP"
sc.render.filepath = dst
# the compositor needs a render pass to run: an empty scene with a camera renders black, the output is the composite
cam = bpy.data.objects.new("C", bpy.data.cameras.new("C"))
sc.collection.objects.link(cam)
sc.camera = cam
sc.render.engine = "CYCLES"
sc.cycles.samples = 1
bpy.ops.render.render(write_still=True)
print("DENOISED", dst, w, h)
