"""Generic labelled comparison sheet (rows x columns, same tile size).

python3 Tools/Blender/hero/tools/sheet.py <out.jpg> [--tile 960x540] --row "label|path" "label|path" ... --row ...
"""
import os
import sys

from PIL import Image, ImageDraw, ImageFont


def font(sz):
    for f in ("/System/Library/Fonts/Supplemental/Arial Bold.ttf", "/System/Library/Fonts/Helvetica.ttc"):
        if os.path.exists(f):
            return ImageFont.truetype(f, sz)
    return ImageFont.load_default()


def tile(path, label, w, h):
    img = Image.open(path).convert("RGB").resize((w, h), Image.LANCZOS)
    d = ImageDraw.Draw(img)
    f = font(max(14, h // 25))
    d.rectangle((0, 0, d.textlength(label, font=f) + 20, f.size + 12), fill=(30, 31, 35))
    d.text((10, 5), label, fill=(255, 255, 255), font=f)
    return img


def main():
    a = sys.argv[1:]
    out = a.pop(0)
    w, h = 960, 540
    if a and a[0] == "--tile":
        w, h = (int(x) for x in a[1].split("x"))
        a = a[2:]
    rows, cur = [], None
    for x in a:
        if x == "--row":
            cur = []
            rows.append(cur)
        else:
            cur.append(x.split("|", 1))
    cols = max(len(r) for r in rows)
    g = 6
    sheet = Image.new("RGB", (cols * (w + g) + g, len(rows) * (h + g) + g), (245, 245, 243))
    for ri, r in enumerate(rows):
        for ci, (label, path) in enumerate(r):
            sheet.paste(tile(path, label, w, h), (g + ci * (w + g), g + ri * (h + g)))
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    sheet.save(out, quality=90)
    print(out)


if __name__ == "__main__":
    main()
