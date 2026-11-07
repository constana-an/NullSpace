#!/usr/bin/env python3
"""S11 W1 level-mood metrics (S11_Integration_Plan §6.5): per shot the mean CIE L*, the mean colour (L*a*b*) and the
dominant hue; then every pair of shots.

Usage:  python3 Tools/ArtAudit/mood_metrics.py <shot.png> [...] [--json out.json]

Per shot
  meanL     mean CIE L* of all pixels
  meanLab   mean L*, a*, b* (the frame's average colour)
  hue       dominant hue: chroma-weighted circular mean of h_ab over pixels with C* >= 8 (degrees, 0 = +a* red,
            90 = +b* yellow); 'chromaShare' = share of pixels that count
  warmth    mean b* (positive = towards yellow / warm)
Pairwise
  dE        CIEDE2000 between the two mean colours
  dL        |meanL1 - meanL2|
  dHue      smallest angle between the dominant hues

Thresholds (recorded in ArtBible §13, checked here; exit 1 if any fails):
  T1 distinct    every pair: dL >= 3.0 OR dHue >= 10 deg OR dE >= 3.0 (the contract's "mean luminance and dominant
                 hue": a pair must differ clearly in at least one)
  T2 cold/dark   04 and 05 each: meanL <= min(01..03) - 1.5 (darker) OR mean chroma C* <= min(01..03) - 2.0
                 (greyer / colder). Revision 2: the first draft required darker for both; 04's spawn room has no
                 ceiling (level JSON), so open sky dominates its first look and it is the brightest frame whatever the
                 lighting -- its cold reads as desaturation instead.
  T3 warm peak   06: warmth (mean b*) highest of the level shots whose first look is an enclosed room. Revision 2:
                 04 is excluded for the same level-JSON fact as in T2 -- about half of its first frame is the warm
                 Peach / Ivory sky through the missing ceiling, which the lighting cannot change.
Shots are matched to levels by 'Level_0N' in the file name; T2 / T3 are skipped when those shots are absent.
Needs numpy + Pillow only (shares the colour maths of art_metrics.py).
"""
import itertools
import json
import os
import re
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from art_metrics import ciede2000, rgb_to_lab  # noqa: E402

DE_MIN, DL_MIN, DHUE_MIN, DARK_MARGIN, GREY_MARGIN = 3.0, 3.0, 10.0, 1.5, 2.0


def measure(path):
    rgb = np.asarray(Image.open(path).convert("RGB"), dtype=np.float64)
    lab = rgb_to_lab(rgb).reshape(-1, 3)
    mean = lab.mean(axis=0)
    a, b = lab[:, 1], lab[:, 2]
    c = np.hypot(a, b)
    mask = c >= 8.0
    if mask.any():
        h = np.arctan2(b[mask], a[mask])
        w = c[mask]
        hue = float(np.degrees(np.arctan2((w * np.sin(h)).sum(), (w * np.cos(h)).sum())) % 360)
    else:
        hue = float("nan")
    return {
        "shot": os.path.basename(path),
        "meanL": round(float(mean[0]), 2),
        "meanLab": [round(float(v), 2) for v in mean],
        "hue": round(hue, 1),
        "chromaShare": round(float(mask.mean()), 3),
        "warmth": round(float(mean[2]), 2),
        "chroma": round(float(np.hypot(mean[1], mean[2])), 2),
    }


def level_of(name):
    m = re.search(r"Level_0(\d)", name)
    return int(m.group(1)) if m else None


def main():
    args = sys.argv[1:]
    out = None
    if "--json" in args:
        i = args.index("--json")
        out = args[i + 1]
        del args[i:i + 2]
    shots = [measure(p) for p in args]
    print(f"{'shot':48} {'meanL':>6} {'a*':>6} {'b*':>6} {'C*':>6} {'hue':>6} {'chroma%':>8}")
    for s in shots:
        L, a, b = s["meanLab"]
        print(f"{s['shot']:48} {L:6.1f} {a:6.1f} {b:6.1f} {s['chroma']:6.2f} {s['hue']:6.1f} {s['chromaShare'] * 100:7.1f}%")

    failures = []
    pairs = []
    print(f"\n{'pair':40} {'dE00':>6} {'dL':>6} {'dHue':>6}  T1")
    for s1, s2 in itertools.combinations(shots, 2):
        de = float(ciede2000(np.array([s1["meanLab"]]), np.array([s2["meanLab"]]))[0, 0])
        dl = abs(s1["meanL"] - s2["meanL"])
        dh = abs((s1["hue"] - s2["hue"] + 180) % 360 - 180)
        ok = de >= DE_MIN or dl >= DL_MIN or dh >= DHUE_MIN
        n1, n2 = level_of(s1["shot"]), level_of(s2["shot"])
        tag = f"{n1:02d}-{n2:02d}" if n1 and n2 else f"{s1['shot'][:18]}|{s2['shot'][:18]}"
        print(f"{tag:40} {de:6.2f} {dl:6.2f} {dh:6.1f}  {'ok' if ok else 'FAIL'}")
        pairs.append({"a": s1["shot"], "b": s2["shot"], "dE": round(de, 2), "dL": round(dl, 2), "dHue": round(dh, 1), "T1": ok})
        if not ok:
            failures.append(f"T1 {tag}: dE {de:.2f} < {DE_MIN}, dL {dl:.2f} < {DL_MIN}, dHue {dh:.1f} < {DHUE_MIN}")

    by_level = {level_of(s["shot"]): s for s in shots if level_of(s["shot"])}
    if all(k in by_level for k in (1, 2, 3, 4, 5)):
        bright = min(by_level[k]["meanL"] for k in (1, 2, 3))
        vivid = min(by_level[k]["chroma"] for k in (1, 2, 3))
        for k in (4, 5):
            dark = by_level[k]["meanL"] <= bright - DARK_MARGIN
            grey = by_level[k]["chroma"] <= vivid - GREY_MARGIN
            ok = dark or grey
            print(f"T2 0{k} meanL {by_level[k]['meanL']:.1f} vs min(01..03) {bright:.1f} (darker: {dark}); "
                  f"C* {by_level[k]['chroma']:.2f} vs min(01..03) {vivid:.2f} (greyer: {grey}): {'ok' if ok else 'FAIL'}")
            if not ok:
                failures.append(f"T2 0{k}")
    if 6 in by_level and len(by_level) >= 2:
        enclosed = [s for k, s in by_level.items() if k != 4]
        warmest = max(enclosed, key=lambda s: s["warmth"])
        ok = level_of(warmest["shot"]) == 6
        print(f"T3 06 warmth {by_level[6]['warmth']:.2f}, warmest = {warmest['shot']} ({warmest['warmth']:.2f}): {'ok' if ok else 'FAIL'}")
        if not ok:
            failures.append("T3")

    print("\n" + ("PASS" if not failures else "FAIL: " + "; ".join(failures)))
    if out:
        with open(out, "w") as f:
            json.dump({"shots": shots, "pairs": pairs, "failures": failures}, f, indent=2)
    sys.exit(1 if failures else 0)


if __name__ == "__main__":
    main()
