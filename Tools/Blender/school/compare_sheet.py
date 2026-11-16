"""Side-by-side: the approved concept sheet (left) next to in-engine shots (right, 2 x N grid).
  python3 Tools/Blender/school/compare_sheet.py <out.jpg> <concept.jpg> <shot.png> [<shot.png> ...]"""
import sys

from PIL import Image, ImageDraw, ImageFont

out, concept, shots = sys.argv[1], sys.argv[2], sys.argv[3:]
H = 1215
c = Image.open(concept).convert("RGB")
c = c.resize((round(c.width * H / c.height), H))
rows = (len(shots) + 1) // 2
cell_h = H // rows
cell_w = round(cell_h * 16 / 9)
sheet = Image.new("RGB", (c.width + 12 + 2 * cell_w, H + 44), (24, 26, 30))
sheet.paste(c, (0, 44))
for i, s in enumerate(shots):
    im = Image.open(s).convert("RGB").resize((cell_w, cell_h))
    sheet.paste(im, (c.width + 12 + (i % 2) * cell_w, 44 + (i // 2) * cell_h))
d = ImageDraw.Draw(sheet)
try:
    f = ImageFont.truetype("/System/Library/Fonts/Supplemental/Arial Bold.ttf", 26)
except OSError:
    f = ImageFont.load_default()
d.text((10, 8), "Concept (Cycles, school_sheet.jpg)", fill=(235, 235, 235), font=f)
d.text((c.width + 22, 8), "Unity, School_v1 P1b+P1c (in-engine captures)", fill=(235, 235, 235), font=f)
sheet.save(out, quality=88)
print(out, sheet.size)
