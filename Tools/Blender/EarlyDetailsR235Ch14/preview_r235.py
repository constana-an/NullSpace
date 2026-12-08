"""Process previews only (not acceptance): Workbench/EEVEE renders of each Production .blend from two angles."""
import bpy, sys, math
from pathlib import Path
from mathutils import Vector
D = Path(__file__).resolve().parent / 'Production'
OUTD = Path(sys.argv[sys.argv.index('--') + 1])
for f in sorted(D.glob('*.blend')):
    bpy.ops.wm.open_mainfile(filepath=str(f))
    sc = bpy.context.scene; o = [x for x in sc.objects if x.type == 'MESH'][0]
    size = max(o.dimensions); c = Vector((0, 0, o.dimensions.z / 2))
    bpy.ops.mesh.primitive_plane_add(size=size * 8); pl = bpy.context.object
    pm = bpy.data.materials.new('floor'); pm.diffuse_color = (.35, .3, .28, 1); pl.data.materials.append(pm)
    sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN')); sc.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(50), 0, math.radians(30)); sun.data.energy = 3
    sc.world = bpy.data.worlds.new('w'); sc.world.color = (.5, .5, .55)
    sc.render.engine = 'BLENDER_EEVEE'; sc.render.resolution_x = 900; sc.render.resolution_y = 700
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.lens = 50
    for k, (az, el) in enumerate([(35, 40), (200, 25)]):
        d = size * 2.4; a = math.radians(az); e = math.radians(el)
        cam.location = c + Vector((d * math.cos(a) * math.cos(e), d * math.sin(a) * math.cos(e), d * math.sin(e)))
        cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = str(OUTD / f'{f.stem}_{k}.png'); bpy.ops.render.render(write_still=True)
