"""Look at a baked lightmap (Light.exr): writes a PNG of it (tone-mapped) with near-black texels in red and texels
outside every island in dark blue, and prints the fractions.

  Blender -b --factory-startup -P Tools/Blender/hero/tools/lightmap_diag.py -- <Light.exr> <out.png>

"Near-black" = below 6 % of the median of the lit texels. Lives in tools/ (not part of the compiler hash).
"""
import sys

import bpy
import numpy as np

a = sys.argv[sys.argv.index("--") + 1:]
im = bpy.data.images.load(a[0])
w, h = im.size
px = np.array(im.pixels[:]).reshape(h, w, 4)[:, :, :3]
lum = px.mean(axis=2)
ref = np.percentile(lum[lum > 1e-4], 50)
out = np.clip((px / (ref * 2.5)) ** (1 / 2.2), 0, 1)
dark = (lum > 1e-6) & (lum < ref * 0.06)
empty = lum <= 1e-6
o = np.dstack([out, np.ones((h, w))])
o[dark] = [1, 0, 0, 1]
o[empty] = [0, 0, 0.25, 1]
img = bpy.data.images.new("o", w, h)
img.pixels = o.ravel().tolist()
img.filepath_raw = a[1]
img.file_format = "PNG"
img.save()
print("LIGHTMAP", w, "median %.3f" % ref, "near-black %.3f" % dark.mean(), "outside-islands %.3f" % empty.mean())
