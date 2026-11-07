#!/usr/bin/env python3
"""NULL SPACE art acceptance metrics (VerticalSlice_v0.2_Plan §4.3, S2 / S3 / S4 line width).

Usage:  python3 Tools/ArtAudit/art_metrics.py <shot.png> [...] [--json out.json]

S2 (value range): CIE L* of every pixel; the darkest 10 % (10th percentile) must be <= L*(Navy) + 10 and the
    brightest 10 % (90th percentile) >= L*(Ivory) - 10.
S3 (palette): share of pixels within CIEDE2000 dE <= 10 of the palette ramps: each of the five GDD 5.2 colours mixed in
    sRGB towards Navy, Navy-violet and Ivory in 5 % steps (the "色阶" the shaders produce). Must be >= 90 %.
Lines: median run length (px) of Navy outline pixels across horizontal/vertical scanlines, a rough width estimate.
Needs numpy + Pillow only.

--palette DARK,SHADE,LIGHT[,OTHER...]  (hex, e.g. 12202A,1E4B57,E8E0CC,6F8A8C,F2A541,E34E5B): judge against another
    palette (S12 style samples): DARK replaces Navy (S2 dark end, ramp target, outline colour for line width), SHADE
    replaces Navy-violet (ramp target), LIGHT replaces Ivory (S2 light end, ramp target); all colours are ramp bases.
"""
import json
import sys

import numpy as np
from PIL import Image

PALETTE = {
    "Navy": (0x20, 0x24, 0x3A), "Peach": (0xE9, 0xA0, 0x8E), "Salmon": (0xF0, 0xB5, 0xA4),
    "Ivory": (0xF5, 0xF0, 0xE7), "SignalRed": (0xE3, 0x4E, 0x5B),
}
NAVY_VIOLET = (0x2C, 0x25, 0x46)


def srgb_to_linear(c):
    c = c / 255.0
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def rgb_to_lab(rgb):
    lin = srgb_to_linear(np.asarray(rgb, dtype=np.float64))
    m = np.array([[0.4124564, 0.3575761, 0.1804375], [0.2126729, 0.7151522, 0.0721750], [0.0193339, 0.1191920, 0.9503041]])
    xyz = lin @ m.T
    xyz /= np.array([0.95047, 1.0, 1.08883])
    f = np.where(xyz > 216 / 24389, np.cbrt(xyz), (24389 / 27 * xyz + 16) / 116)
    L = 116 * f[..., 1] - 16
    a = 500 * (f[..., 0] - f[..., 1])
    b = 200 * (f[..., 1] - f[..., 2])
    return np.stack([L, a, b], -1)


def ciede2000(lab1, lab2):
    """lab1: (N,3), lab2: (M,3) -> (N,M)."""
    L1, a1, b1 = [lab1[:, None, i] for i in range(3)]
    L2, a2, b2 = [lab2[None, :, i] for i in range(3)]
    C1, C2 = np.hypot(a1, b1), np.hypot(a2, b2)
    Cb = (C1 + C2) / 2
    G = 0.5 * (1 - np.sqrt(Cb ** 7 / (Cb ** 7 + 25 ** 7)))
    a1p, a2p = (1 + G) * a1, (1 + G) * a2
    C1p, C2p = np.hypot(a1p, b1), np.hypot(a2p, b2)
    h1p = np.degrees(np.arctan2(b1, a1p)) % 360
    h2p = np.degrees(np.arctan2(b2, a2p)) % 360
    dLp = L2 - L1
    dCp = C2p - C1p
    dh = h2p - h1p
    dh = np.where(C1p * C2p == 0, 0, np.where(dh > 180, dh - 360, np.where(dh < -180, dh + 360, dh)))
    dHp = 2 * np.sqrt(C1p * C2p) * np.sin(np.radians(dh / 2))
    Lbp = (L1 + L2) / 2
    Cbp = (C1p + C2p) / 2
    hsum = h1p + h2p
    hbp = np.where(C1p * C2p == 0, hsum, np.where(np.abs(h1p - h2p) <= 180, hsum / 2,
                                                   np.where(hsum < 360, (hsum + 360) / 2, (hsum - 360) / 2)))
    T = (1 - 0.17 * np.cos(np.radians(hbp - 30)) + 0.24 * np.cos(np.radians(2 * hbp))
         + 0.32 * np.cos(np.radians(3 * hbp + 6)) - 0.20 * np.cos(np.radians(4 * hbp - 63)))
    dtheta = 30 * np.exp(-(((hbp - 275) / 25) ** 2))
    Rc = 2 * np.sqrt(Cbp ** 7 / (Cbp ** 7 + 25 ** 7))
    Sl = 1 + 0.015 * (Lbp - 50) ** 2 / np.sqrt(20 + (Lbp - 50) ** 2)
    Sc = 1 + 0.045 * Cbp
    Sh = 1 + 0.015 * Cbp * T
    Rt = -np.sin(np.radians(2 * dtheta)) * Rc
    return np.sqrt((dLp / Sl) ** 2 + (dCp / Sc) ** 2 + (dHp / Sh) ** 2 + Rt * (dCp / Sc) * (dHp / Sh))


def ramp_colours():
    targets = [PALETTE["Navy"], NAVY_VIOLET, PALETTE["Ivory"]]
    out = []
    for p in PALETTE.values():
        for t in targets:
            for k in np.linspace(0, 1, 21):
                out.append(tuple(np.array(p) * (1 - k) + np.array(t) * k))
    return np.unique(np.round(np.array(out), 1), axis=0)


def line_width(rgb):
    """Median run length of near-Navy pixels along rows and columns (outline width estimate)."""
    navy = np.array(PALETTE["Navy"], dtype=np.float64)
    mask = np.linalg.norm(rgb.astype(np.float64) - navy, axis=-1) < 28
    runs = []
    for arr in (mask, mask.T):
        for row in arr[::7]:
            padded = np.concatenate([[0], row.astype(np.int8), [0]])
            d = np.diff(padded)
            starts, ends = np.where(d == 1)[0], np.where(d == -1)[0]
            runs.extend((ends - starts).tolist())
    runs = [r for r in runs if r <= 8]  # longer runs are Navy surfaces (frames, plates), not lines
    return float(np.median(runs)) if runs else 0.0


def measure(path):
    img = Image.open(path).convert("RGB")
    full = np.asarray(img)
    small = np.asarray(img.resize((480, 270), Image.BILINEAR)).reshape(-1, 3)
    lab = rgb_to_lab(small)
    L = lab[:, 0]
    lab_navy = rgb_to_lab(np.array([PALETTE["Navy"]]))[0, 0]
    lab_ivory = rgb_to_lab(np.array([PALETTE["Ivory"]]))[0, 0]
    p10, p90 = np.percentile(L, 10), np.percentile(L, 90)
    ramps = rgb_to_lab(ramp_colours())
    best = np.full(len(lab), np.inf)
    for i in range(0, len(lab), 4096):
        best[i:i + 4096] = ciede2000(lab[i:i + 4096], ramps).min(axis=1)
    within = float((best <= 10).mean())
    return {
        "shot": path.split("/")[-1],
        "L_p10": round(float(p10), 1), "L_navy_plus10": round(float(lab_navy + 10), 1),
        "L_p90": round(float(p90), 1), "L_ivory_minus10": round(float(lab_ivory - 10), 1),
        "S2": bool(p10 <= lab_navy + 10 and p90 >= lab_ivory - 10),
        "palette_share": round(within * 100, 1), "S3": bool(within >= 0.9),
        "line_px": line_width(full),
    }


def use_palette(spec):
    global PALETTE, NAVY_VIOLET
    cols = [tuple(int(h.strip().lstrip("#")[i:i + 2], 16) for i in (0, 2, 4)) for h in spec.split(",")]
    if len(cols) < 3:
        raise SystemExit("--palette needs at least DARK,SHADE,LIGHT")
    dark, shade, light = cols[0], cols[1], cols[2]
    PALETTE = {"Navy": dark, "Ivory": light}
    for i, c in enumerate(cols[3:]):
        PALETTE[f"C{i}"] = c
    NAVY_VIOLET = shade


def main():
    args = sys.argv[1:]
    out = None
    if "--palette" in args:
        i = args.index("--palette")
        use_palette(args[i + 1])
        args = args[:i] + args[i + 2:]
    if "--json" in args:
        i = args.index("--json")
        out = args[i + 1]
        args = args[:i] + args[i + 2:]
    results = [measure(p) for p in args]
    for r in results:
        print(f"{r['shot']:<34} L*p10 {r['L_p10']:5.1f} (<= {r['L_navy_plus10']})  L*p90 {r['L_p90']:5.1f} "
              f"(>= {r['L_ivory_minus10']})  S2 {'PASS' if r['S2'] else 'FAIL'}   palette {r['palette_share']:5.1f}% "
              f"S3 {'PASS' if r['S3'] else 'FAIL'}   line ~{r['line_px']:.1f}px")
    if out:
        with open(out, "w") as f:
            json.dump(results, f, indent=2)


if __name__ == "__main__":
    main()
