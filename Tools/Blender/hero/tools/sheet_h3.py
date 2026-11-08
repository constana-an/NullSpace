"""Sheet: Unity real-time compiled room (Screenshots/H3_unity_*.png) next to the Blender hero renders.

python3 Tools/Blender/hero/tools/sheet_h3.py -> Documentation/ArtBible/img/s15/H3_unity_vs_blender.jpg
"""
import os

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "../../../.."))
ROWS = [
    ("Screenshots/H1b_hero_door_wall.png", "Blender hero (a) door wall", "Screenshots/H3_unity_a.png", "Unity real-time (a)"),
    ("Screenshots/H1b_hero_vault_up.png", "Blender hero (b) vault", "Screenshots/H3_unity_b.png", "Unity real-time (b)"),
    ("Screenshots/H1b_hero_vista.png", "Blender hero (c) loggia vista", "Screenshots/H3_unity_c.png", "Unity real-time (c) loggia + compiled vista"),
    ("Screenshots/H1b_hero_through_door.png", "Blender hero (d) through-door (H_01 variant)", "Screenshots/H3_unity_d.png",
     "Unity real-time (d) H_02 through-view (cubemap)"),
]


def font(sz):
    for f in ("/System/Library/Fonts/Supplemental/Arial Bold.ttf", "/System/Library/Fonts/Helvetica.ttc"):
        if os.path.exists(f):
            return ImageFont.truetype(f, sz)
    return ImageFont.load_default()


def tile(path, label):
    img = Image.open(os.path.join(ROOT, path)).convert("RGB").resize((960, 540), Image.LANCZOS)
    d = ImageDraw.Draw(img)
    f = font(22)
    d.rectangle((0, 0, d.textlength(label, font=f) + 20, 34), fill=(30, 31, 35))
    d.text((10, 5), label, fill=(255, 255, 255), font=f)
    return img


def main():
    sheet = Image.new("RGB", (1932, len(ROWS) * 552 + 6), (245, 245, 243))
    for i, (a, la, b, lb) in enumerate(ROWS):
        sheet.paste(tile(a, la), (4, 6 + i * 552))
        sheet.paste(tile(b, lb), (968, 6 + i * 552))
    import sys
    suffix = sys.argv[1] if len(sys.argv) > 1 else ""
    out = os.path.join(ROOT, f"Documentation/ArtBible/img/s15/H3_unity_vs_blender{suffix}.jpg")
    sheet.save(out, quality=90)
    print(out)


if __name__ == "__main__":
    main()
