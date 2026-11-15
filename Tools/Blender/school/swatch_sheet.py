"""Assemble the dado swatch renders (school_swatches.py) into one sheet: rows = colour sets, columns = 1F..5F.
  python3 Tools/Blender/school/swatch_sheet.py <swatch dir> <out.jpg>"""
import os
import sys

from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import spalette as P  # noqa: E402

src, out = sys.argv[1], sys.argv[2]
w, h, pad, top, left = 480, 360, 8, 40, 190
sets = list(P.DADO_SETS)
sheet = Image.new("RGB", (left + 5 * (w + pad), top + len(sets) * (h + pad)), (28, 30, 34))
d = ImageDraw.Draw(sheet)
try:
    font = ImageFont.truetype("/System/Library/Fonts/Supplemental/Arial Bold.ttf", 26)
    small = ImageFont.truetype("/System/Library/Fonts/Supplemental/Arial.ttf", 18)
except OSError:
    font = small = ImageFont.load_default()
for f in range(1, 6):
    d.text((left + (f - 1) * (w + pad) + w // 2 - 15, 8), f"{f}F", fill=(235, 235, 235), font=font)
for r, s in enumerate(sets):
    y = top + r * (h + pad)
    label = f"Set {s}" + ("\n(default)" if s == P.DADO_SET else "")
    d.text((12, y + h // 2 - 30), label, fill=(235, 235, 235), font=font)
    for f in range(1, 6):
        x = left + (f - 1) * (w + pad)
        sheet.paste(Image.open(os.path.join(src, f"swatch_{s}_{f}.png")).convert("RGB"), (x, y))
        d.text((x + 10, y + h - 28), P.DADO_SETS[s][f], fill=(255, 255, 255), font=small)
sheet.save(out, quality=90)
print(out, sheet.size)
