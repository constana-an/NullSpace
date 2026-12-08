"""Process previews only (not acceptance images): Workbench texture renders of a Production .blend.
Run: Blender -b <file.blend> -P preview_r6.py -- <out_prefix>"""
import sys, math
import bpy
from mathutils import Vector

out = sys.argv[sys.argv.index('--') + 1]
sc = bpy.context.scene
sc.render.engine = 'BLENDER_WORKBENCH'
sc.display.shading.light = 'STUDIO'
sc.display.shading.color_type = 'TEXTURE' if '--material' not in sys.argv else 'MATERIAL'
sc.display.shading.show_cavity = False
sc.render.resolution_x, sc.render.resolution_y = 1200, 900
sc.world = sc.world or bpy.data.worlds.new('W')
o = next(x for x in sc.objects if x.type == 'MESH')
lo = Vector([min(v.co[i] for v in o.data.vertices) for i in range(3)])
hi = Vector([max(v.co[i] for v in o.data.vertices) for i in range(3)])
c = (lo + hi) / 2; r = (hi - lo).length
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam
cam.data.lens = 50
for name, d in (('top', Vector((0.001, 0, 1))), ('teacher', Vector((-1, 0.15, .8))), ('class', Vector((1, -.3, .45))),
                ('low', Vector((.3, -1, .25)))):
    cam.location = c + d.normalized() * r * 1.7
    cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = f'{out}_{name}.png'
    bpy.ops.render.render(write_still=True)
