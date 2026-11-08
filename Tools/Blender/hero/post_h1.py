"""H1 post: soft bloom (screen blend of blurred highlights) + very light vignette, then the labelled comparison sheet.

python3 Tools/Blender/hero/post_h1.py      (reads Screenshots/h1raw/H1_*.png)
-> Screenshots/H1_hero_<shot>.png and Documentation/ArtBible/img/s15/H1_sheet.jpg
The bloom is the only post effect; it is a URP Bloom equivalent (threshold ~0.8, two radii).
"""
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "../../.."))
TAG = os.environ.get("TAG", "H1b")
RAW = os.path.join(ROOT, os.environ.get("RAW", "Screenshots/h1b_raw"))
REF = os.path.join(ROOT, "Documentation/ArtBible/img/ch3_paper")
SHEET = os.path.join(ROOT, f"Documentation/ArtBible/img/s15/{TAG}_sheet.jpg")
SCORES = {k: os.environ.get("SCORE_" + k.upper(), "") for k in ("a", "b", "c", "d")}
NAMES = {"a": "door_wall", "a_tilt": "door_wall_tilted_floor", "b": "vault_up", "c": "vista", "d": "through_door"}


def post(path):
    im = Image.open(path).convert("RGB")
    a = np.asarray(im).astype(np.float32) / 255.0
    lum = a @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    mask = np.clip((lum - 0.8) / 0.2, 0, 1)[..., None]
    hi = Image.fromarray((a * mask * 255).astype(np.uint8))
    b1 = np.asarray(hi.filter(ImageFilter.GaussianBlur(6))).astype(np.float32) / 255
    b2 = np.asarray(hi.filter(ImageFilter.GaussianBlur(28))).astype(np.float32) / 255
    bloom = b1 * 0.35 + b2 * 0.3
    out = 1 - (1 - a) * (1 - bloom)
    # split tone: warm highlights, cool shadows (= the engine's colour-grading LUT)
    l2 = (out @ np.array([0.2126, 0.7152, 0.0722], np.float32))[..., None]
    warm, cool = np.array([1.035, 1.0, 0.955], np.float32), np.array([0.965, 0.99, 1.04], np.float32)
    out = out * (cool + (warm - cool) * np.clip((l2 - 0.45) / 0.4, 0, 1))
    h, w = lum.shape
    yy, xx = np.mgrid[0:h, 0:w]
    r = np.sqrt(((xx - w / 2) / (w / 2)) ** 2 + ((yy - h / 2) / (h / 2)) ** 2)
    out *= (1 - 0.07 * np.clip(r - 0.6, 0, 1) ** 1.5)[..., None]
    return Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8))


def font(sz):
    for f in ("/System/Library/Fonts/Supplemental/Arial Bold.ttf", "/System/Library/Fonts/Helvetica.ttc"):
        if os.path.exists(f):
            return ImageFont.truetype(f, sz)
    return ImageFont.load_default()


def tile(img, label, w=960):
    img = img.convert("RGB")
    img = img.resize((w, int(img.height * w / img.width)), Image.LANCZOS)
    img = img.crop((0, 0, w, 540)) if img.height >= 540 else img
    d = ImageDraw.Draw(img)
    f = font(22)
    tw = d.textlength(label, font=f)
    d.rectangle((0, 0, tw + 20, 34), fill=(30, 31, 35))
    d.text((10, 5), label, fill=(255, 255, 255), font=f)
    return img


def main():
    outs = {}
    for k, nm in NAMES.items():
        p = os.path.join(RAW, f"H1_{k}.png")
        if os.path.exists(p):
            outs[k] = post(p)
            outs[k].save(os.path.join(ROOT, f"Screenshots/{TAG}_hero_{nm}.png"))
    r1 = Image.open(os.path.join(REF, "D2_paper_1.jpg"))
    r2 = Image.open(os.path.join(REF, "D2_paper_2.jpg"))
    sc = lambda k: f"  [{SCORES[k]}/10]" if SCORES[k] else ""
    rows = [
        (tile(r1, "REFERENCE D2_paper_1 (concept)"), tile(outs["a"], f"{TAG} (a) door wall, flat floor{sc('a')}")),
        (tile(r1.crop((300, 0, 1300, 560)), "REFERENCE vault crop"), tile(outs["b"], f"{TAG} (b) vault{sc('b')}")),
        (tile(r2, "REFERENCE D2_paper_2 (concept)"), tile(outs["c"], f"{TAG} (c) vista (loggia proposal){sc('c')}")),
    ]
    if "d" in outs:
        rows.append((tile(r1.crop((0, 150, 800, 600)), "REFERENCE orange door crop"),
                     tile(outs["d"], f"{TAG} (d) through-door: connected H_01 + nest{sc('d')}")))
    if "a_tilt" in outs:
        rows.append((tile(outs["a"], "(a) flat floor (game-legal)"), tile(outs["a_tilt"], "(a') tilted floor (NOT game-legal)")))
    sheet = Image.new("RGB", (1920 + 12, len(rows) * 552 + 6), (245, 245, 243))
    for i, (l, r) in enumerate(rows):
        sheet.paste(l, (4, 6 + i * 552))
        sheet.paste(r, (968, 6 + i * 552))
    os.makedirs(os.path.dirname(SHEET), exist_ok=True)
    sheet.save(SHEET, quality=90)
    print("sheet", SHEET, sheet.size)


if __name__ == "__main__":
    main()
