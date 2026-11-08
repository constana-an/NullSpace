#!/usr/bin/env python3
"""S14 Paper_v1 legibility: how well each gameplay object stands off what is behind it (white-on-white risk).

Usage:  python3 Tools/ArtAudit/legibility.py <folder> [--json out.json]

<folder> holds ArtCapture -captureSet paper output: S14paper_<shot>.png and, per target, mask_<shot>__<target>.png
(the same frame with that target's renderers hidden). The pixels that differ (any channel > 8/255) are the object;
in the normal frame they show the object, in the hidden frame what is behind it. Reported per target:
  px      object pixels at 1920x1080
  L_obj / L_bg   median CIE L* of the object / of the background behind it
  dL      |L_obj - L_bg|
  dE      CIEDE2000 between the median Lab colours of object and background
Verdict (fixed before measuring, ArtBible §16): PASS dE >= 20 ("at a glance"), WEAK 10..20, FAIL < 10.
A target that covers fewer than 200 px is reported but not judged (too small to read anyway, say so).
Membranes are judged against what surrounds the opening, not what is behind it: hiding a film reveals the view
through the empty door (sky / the next room), which is not what the player compares it with. For targets starting
with "Membrane" the background is a ring 110..150 px outside the mask in the normal frame: beyond the door frame
(which is itself a legibility target), i.e. the wall the door sits in.
"""
import glob
import json
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from art_metrics import ciede2000, rgb_to_lab  # noqa: E402

PASS, WEAK, MIN_PX = 20.0, 10.0, 200


def dilate(mask, r):
    out = mask.copy()
    step = 6
    for dy in range(-r, r + 1, step):
        for dx in range(-r, r + 1, step):
            if dx * dx + dy * dy > r * r:
                continue
            out |= np.roll(np.roll(mask, dy, axis=0), dx, axis=1)
    return out


def main():
    args = sys.argv[1:]
    out = None
    if "--json" in args:
        i = args.index("--json")
        out = args[i + 1]
        del args[i:i + 2]
    folder = args[0]
    rows = []
    for mask_path in sorted(glob.glob(os.path.join(folder, "mask_*__*.png"))):
        base = os.path.basename(mask_path)[5:-4]
        shot, target = base.split("__", 1)
        normal = np.asarray(Image.open(os.path.join(folder, f"S14paper_{shot}.png")).convert("RGB"), dtype=np.float64)
        hidden = np.asarray(Image.open(mask_path).convert("RGB"), dtype=np.float64)
        diff = np.abs(normal - hidden).max(axis=-1)
        mask = diff > 8
        px = int(mask.sum())
        row = {"shot": shot, "target": target, "px": px}
        if px > 0:
            lab_o = rgb_to_lab(normal[mask])
            if target.startswith("Membrane"):
                ring = dilate(mask, 150) & ~dilate(mask, 110)
                lab_b = rgb_to_lab(normal[ring])
            else:
                lab_b = rgb_to_lab(hidden[mask])
            mo, mb = np.median(lab_o, axis=0), np.median(lab_b, axis=0)
            de = float(ciede2000(mo[None, :], mb[None, :])[0, 0])
            row.update({"L_obj": round(float(mo[0]), 1), "L_bg": round(float(mb[0]), 1),
                        "dL": round(abs(float(mo[0] - mb[0])), 1), "dE": round(de, 1)})
            row["verdict"] = ("n/a (<200 px)" if px < MIN_PX else "PASS" if de >= PASS else "WEAK" if de >= WEAK else "FAIL")
        else:
            row["verdict"] = "not visible"
        rows.append(row)
    print(f"{'shot':18} {'target':28} {'px':>7} {'L_obj':>6} {'L_bg':>6} {'dL':>5} {'dE':>5}  verdict")
    for r in rows:
        print(f"{r['shot']:18} {r['target']:28} {r['px']:7d} {r.get('L_obj', 0):6.1f} {r.get('L_bg', 0):6.1f} "
              f"{r.get('dL', 0):5.1f} {r.get('dE', 0):5.1f}  {r['verdict']}")
    judged = [r for r in rows if r["verdict"] in ("PASS", "WEAK", "FAIL")]
    print(f"\n{sum(r['verdict'] == 'PASS' for r in judged)} PASS, {sum(r['verdict'] == 'WEAK' for r in judged)} WEAK, "
          f"{sum(r['verdict'] == 'FAIL' for r in judged)} FAIL of {len(judged)} judged")
    if out:
        with open(out, "w") as f:
            json.dump(rows, f, indent=2)


if __name__ == "__main__":
    main()
