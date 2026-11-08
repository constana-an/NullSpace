"""Bake Blender's exact view transform (AgX, look "Medium High Contrast", exposure 0) into a 32^3 LUT for Unity.

Blender -b --factory-startup -P Tools/Blender/hero/tools/agx_lut.py -- <out.png>
Layout: 1024 x 32 strip, 32 slices along blue; texel (r + 32 b, g). Input shaper: x = (log2(linear) - MIN_EV) /
(MAX_EV - MIN_EV), MIN_EV = -12, MAX_EV = 6 (must match PaperLut.hlsl). Output: 16-bit PNG, display-encoded (sRGB),
imported in Unity as an sRGB texture so sampling returns linear values ready for the sRGB target.
"""
import sys

import bpy

out = sys.argv[sys.argv.index("--") + 1]
N, MIN_EV, MAX_EV = 32, -12.0, 6.0
w, h = N * N, N
img = bpy.data.images.new("LutIn", w, h, alpha=False, float_buffer=True)
px = [0.0] * (w * h * 4)
for b in range(N):
    for g in range(N):
        for r in range(N):
            i = (g * w + (r + b * N)) * 4
            px[i:i + 4] = [2.0 ** (MIN_EV + (r / (N - 1)) * (MAX_EV - MIN_EV)),
                           2.0 ** (MIN_EV + (g / (N - 1)) * (MAX_EV - MIN_EV)),
                           2.0 ** (MIN_EV + (b / (N - 1)) * (MAX_EV - MIN_EV)), 1.0]
img.pixels = px
sc = bpy.context.scene
sc.view_settings.view_transform = "AgX"
sc.view_settings.look = "AgX - Medium High Contrast"
sc.view_settings.exposure = 0.0
sc.view_settings.gamma = 1.0
ims = sc.render.image_settings
ims.file_format, ims.color_depth, ims.color_mode = "PNG", "16", "RGB"
img.save_render(out, scene=sc)
print("LUT", out, w, h)
