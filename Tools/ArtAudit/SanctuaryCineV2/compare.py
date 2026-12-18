#!/usr/bin/env python3
"""Side-by-side sheet: compare.py out.jpg dirA dirB [dirC] -- names..."""
import sys, os
from PIL import Image, ImageDraw
args = sys.argv[1:]
out = args[0]; k = args.index("--"); dirs = args[1:k]; names = args[k+1:]
W, H = 640, 360
sheet = Image.new("RGB", (W*len(dirs), H*len(names)))
for i, n in enumerate(names):
    for j, d in enumerate(dirs):
        p = os.path.join(d, n + ".png")
        if not os.path.exists(p): continue
        im = Image.open(p).convert("RGB").resize((W, H), Image.LANCZOS)
        ImageDraw.Draw(im).text((8, 8), f"{os.path.basename(os.path.dirname(d.rstrip('/')))}/{os.path.basename(d.rstrip('/'))} {n}", fill=(255, 255, 0))
        sheet.paste(im, (j*W, i*H))
sheet.save(out, quality=82)
