#!/usr/bin/env python3
"""Art_v2 (S6D) sheets for ArtBible_v0.2 §10 from ArtCapture output (-captureSet all).

python3 Tools/ArtAudit/make_sheets_v2.py --shots Screenshots/v2_final --before Screenshots/v1_before \
    --refs Documentation/ArtBible/img/refs --out Documentation/ArtBible/img/v2

Writes: compare_v2.jpg (every fixed camera of Prototype_01 and levels 01-03 next to its Appendix C references),
before_after_v2.jpg (Art_v1 | Art_v2, same cameras) and a 960 px JPEG of every Art_v2 shot (v2_<name>.jpg).
"""
import argparse
import os

from PIL import Image, ImageDraw, ImageFont

SHOTS = {  # shot -> Appendix C figures it is judged against
    "1_A_spawn": ["C-6"],
    "2_A_window_to_C": ["C-13", "C-1"],
    "3_B_ceiling_door": ["C-11", "C-10"],
    "4_B_mid_rotation": ["C-7", "C-1"],
    "5_C_exit": ["C-14"],
    "L01_1_A_spawn": ["C-7"],
    "L01_2_A_window_to_B": ["C-13", "C-1"],
    "L01_3_B_exit": ["C-6"],
    "L02_1_A_spawn": ["C-6"],
    "L02_2_R_ceiling_door": ["C-11", "C-10"],
    "L02_3_R_mid_rotation": ["C-7", "C-1"],
    "L02_4_X_exit": ["C-14"],
    "L03_1_H_window_to_L": ["C-13", "C-1"],
    "L03_2_L_window_to_X": ["C-13", "C-7"],
    "L03_3_X_exit": ["C-6"],
    "L03_4_L_window_vista": ["C-13", "C-1"],
    "P6_A_skylight_vista": ["C-6", "C-1"],
}
W, H = 800, 450
NAVY = (32, 36, 58)
IVORY = (245, 240, 231)


def font(size):
    for path in ["/System/Library/Fonts/Supplemental/Arial.ttf", "/System/Library/Fonts/Helvetica.ttc"]:
        if os.path.exists(path):
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def fit(img, w, h):
    img = img.convert("RGB")
    s = min(w / img.width, h / img.height)
    img = img.resize((max(1, int(img.width * s)), max(1, int(img.height * s))), Image.LANCZOS)
    canvas = Image.new("RGB", (w, h), NAVY)
    canvas.paste(img, ((w - img.width) // 2, (h - img.height) // 2))
    return canvas


def label(img, text):
    d = ImageDraw.Draw(img)
    f = font(20)
    box = d.textbbox((0, 0), text, font=f)
    d.rectangle((0, 0, box[2] + 18, box[3] + 12), fill=NAVY)
    d.text((9, 5), text, font=f, fill=IVORY)
    return img


def grid(rows, w):
    sheet = Image.new("RGB", (w, sum(r.height + 10 for r in rows)), NAVY)
    y = 0
    for r in rows:
        sheet.paste(r, (0, y))
        y += r.height + 10
    return sheet


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--shots", required=True)
    ap.add_argument("--before")
    ap.add_argument("--refs", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--tag", default="Art_v2")
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    shots = [s for s in SHOTS if os.path.exists(f"{a.shots}/{s}.png")]

    for s in shots:
        fit(Image.open(f"{a.shots}/{s}.png"), 960, 540).save(f"{a.out}/v2_{s}.jpg", quality=88)

    rows = []
    for s in shots:
        row = Image.new("RGB", (W * 2 + 10, H), NAVY)
        row.paste(label(fit(Image.open(f"{a.shots}/{s}.png"), W, H), f"{a.tag}  {s}"), (0, 0))
        refs = SHOTS[s]
        x = W + 10
        for r in refs:
            rw = W // len(refs)
            row.paste(label(fit(Image.open(f"{a.refs}/{r}.jpg"), rw, H), r), (x, 0))
            x += rw
        rows.append(row)
    grid(rows, W * 2 + 10).save(f"{a.out}/compare_v2.jpg", quality=84)

    if a.before:
        rows = []
        for s in shots:
            p = f"{a.before}/{s}.png"
            if not os.path.exists(p):
                continue
            row = Image.new("RGB", (W * 2 + 10, H), NAVY)
            row.paste(label(fit(Image.open(p), W, H), f"before (Art_v1)  {s}"), (0, 0))
            row.paste(label(fit(Image.open(f"{a.shots}/{s}.png"), W, H), f"after ({a.tag})  {s}"), (W + 10, 0))
            rows.append(row)
        grid(rows, W * 2 + 10).save(f"{a.out}/before_after_v2.jpg", quality=84)
    print("sheets written to", a.out)


if __name__ == "__main__":
    main()
