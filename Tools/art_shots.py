#!/usr/bin/env python3
"""Composes Tools/art_shots.sh output into one image per shot: before | after | reference (chapter-5 bar).

  python3 Tools/art_shots.py <shots.json> <out dir> [--ref <default reference image>]
"""
import argparse
import json
import os
import sys

from PIL import Image, ImageDraw, ImageFont

H = 540  # row height of each panel


def font(size):
    for p in ("/System/Library/Fonts/Helvetica.ttc", "/System/Library/Fonts/Supplemental/Arial.ttf"):
        if os.path.exists(p):
            return ImageFont.truetype(p, size)
    return ImageFont.load_default()


def panel(path, label):
    if path and os.path.exists(path):
        im = Image.open(path).convert("RGB")
        im = im.resize((round(im.width * H / im.height), H), Image.LANCZOS)
    else:
        im = Image.new("RGB", (round(H * 16 / 9), H), (40, 40, 48))
        label += " (none)"
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, im.width, 34], fill=(0, 0, 0))
    d.text((10, 6), label, fill=(255, 255, 255), font=font(22))
    return im


def main():
    p = argparse.ArgumentParser()
    p.add_argument("shots")
    p.add_argument("out")
    p.add_argument("--ref")
    a = p.parse_args()
    spec = json.load(open(a.shots, encoding="utf-8"))
    made = 0
    for s in spec.get("shots", []):
        name = s["name"]
        cols = []
        before = os.path.join(a.out, "before", name + ".png")
        if os.path.isdir(os.path.join(a.out, "before")):
            cols.append(panel(before, "BEFORE"))
        cols.append(panel(os.path.join(a.out, "after", name + ".png"), "AFTER"))
        ref = s.get("ref") or a.ref
        cols.append(panel(ref, s.get("refLabel") or "REFERENCE (ch5 bar)"))  # refLabel: name a chapter's own reference
        sheet = Image.new("RGB", (sum(c.width for c in cols) + 8 * (len(cols) - 1), H), (12, 12, 16))
        x = 0
        for c in cols:
            sheet.paste(c, (x, 0))
            x += c.width + 8
        dst = os.path.join(a.out, name + "_compare.jpg")
        sheet.save(dst, quality=88)
        print(f"[art_shots] {dst}")
        made += 1
    if made == 0:
        print("[art_shots] no shots composed")
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
