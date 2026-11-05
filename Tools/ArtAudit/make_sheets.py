#!/usr/bin/env python3
"""Builds the S1 comparison sheets for ArtBible_v0.2 from ArtCapture output.

python3 Tools/ArtAudit/make_sheets.py --shots Screenshots/art_final --before Screenshots/before \
    --refs Documentation/ArtBible/img/refs --out Documentation/ArtBible/img

Writes: compare_S1.jpg (5 shots next to their Appendix C references), variants_<shot>.jpg (2 outline widths x 2
shadow colours), before_after.jpg, and a 960 px JPEG of every shot (shot_<name>.jpg, before_<name>.jpg).
"""
import argparse
import os

from PIL import Image, ImageDraw, ImageFont

SHOTS = ["1_A_spawn", "2_A_window_to_C", "3_B_ceiling_door", "4_B_mid_rotation", "5_C_exit"]
REFS = {  # shot -> Appendix C figures it is judged against (plan §4.3 S1)
    "1_A_spawn": ["C-6"],
    "2_A_window_to_C": ["C-13", "C-1"],
    "3_B_ceiling_door": ["C-11", "C-10"],
    "4_B_mid_rotation": ["C-7", "C-1"],
    "5_C_exit": ["C-14"],
}
W, H = 960, 540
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
    f = font(22)
    box = d.textbbox((0, 0), text, font=f)
    d.rectangle((0, 0, box[2] + 20, box[3] + 14), fill=NAVY)
    d.text((10, 6), text, font=f, fill=IVORY)
    return img


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--shots", required=True)
    ap.add_argument("--before")
    ap.add_argument("--refs", required=True)
    ap.add_argument("--out", required=True)
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)

    for s in SHOTS:
        fit(Image.open(f"{a.shots}/{s}.png"), W, H).save(f"{a.out}/shot_{s}.jpg", quality=88)
        if a.before:
            fit(Image.open(f"{a.before}/{s}.png"), W, H).save(f"{a.out}/before_{s}.jpg", quality=88)

    # S1: shot | reference(s)
    rows = []
    for s in SHOTS:
        shot = label(fit(Image.open(f"{a.shots}/{s}.png"), W, H), f"Art_v1  {s}")
        refs = [label(fit(Image.open(f"{a.refs}/{r}.jpg"), W // 2 if len(REFS[s]) > 1 else W, H if len(REFS[s]) == 1 else H // 1), r)
                for r in REFS[s]]
        row = Image.new("RGB", (W * 2 + 12, H), NAVY)
        row.paste(shot, (0, 0))
        x = W + 12
        for r in refs:
            row.paste(r, (x, 0))
            x += r.width
        rows.append(row)
    sheet = Image.new("RGB", (W * 2 + 12, len(rows) * (H + 12)), NAVY)
    for i, r in enumerate(rows):
        sheet.paste(r, (0, i * (H + 12)))
    sheet.save(f"{a.out}/compare_S1.jpg", quality=86)

    # Variants: 2 widths x 2 shadow colours
    tags = [("w2.0_navy", "outline 2.0 px / shadow Navy"), ("w2.0_violet", "outline 2.0 px / shadow Navy-violet"),
            ("w2.5_navy", "outline 2.5 px / shadow Navy"), ("w2.5_violet", "outline 2.5 px / shadow Navy-violet")]
    for s in ["1_A_spawn", "2_A_window_to_C", "5_C_exit"]:
        grid = Image.new("RGB", (W * 2 + 12, H * 2 + 12), NAVY)
        for i, (t, text) in enumerate(tags):
            path = f"{a.shots}/variant_{t}_{s}.png"
            if not os.path.exists(path):
                continue
            # Crop the centre third so the line width is visible at sheet scale.
            img = Image.open(path)
            cw, ch = img.width // 2, img.height // 2
            crop = img.crop(((img.width - cw) // 2, (img.height - ch) // 2, (img.width + cw) // 2, (img.height + ch) // 2))
            grid.paste(label(fit(crop, W, H), f"{chr(65 + i)}  {text}"), ((i % 2) * (W + 12), (i // 2) * (H + 12)))
        grid.save(f"{a.out}/variants_{s}.jpg", quality=88)

    if a.before:
        ba = Image.new("RGB", (W * 2 + 12, len(SHOTS) * (H // 2 + 8)), NAVY)
        for i, s in enumerate(SHOTS):
            b = label(fit(Image.open(f"{a.before}/{s}.png"), W, H // 2 * 2).resize((W, H // 2 * 2)), f"before (greybox)  {s}")
            n = label(fit(Image.open(f"{a.shots}/{s}.png"), W, H // 2 * 2), f"after (Art_v1)  {s}")
            ba.paste(b.resize((W // 1, H // 2)), (0, i * (H // 2 + 8)))
            ba.paste(n.resize((W // 1, H // 2)), (W + 12, i * (H // 2 + 8)))
        ba.save(f"{a.out}/before_after.jpg", quality=86)
    print("sheets written to", a.out)


if __name__ == "__main__":
    main()
