#!/usr/bin/env python3
"""Outline width from a line-probe capture (ArtCapture -captureLineProbe draws the outline in pure magenta).
Width = median length of magenta runs measured perpendicular to the line (min of the row and column run through each
line pixel), in pixels. Usage: python3 Tools/ArtAudit/line_width.py lineprobe_*.png"""
import sys
import numpy as np
from PIL import Image


def runs(mask):
    out = np.zeros(mask.shape, dtype=np.int32)
    for y in range(mask.shape[0]):
        row = mask[y]
        padded = np.concatenate([[0], row.astype(np.int8), [0]])
        d = np.diff(padded)
        for s, e in zip(np.where(d == 1)[0], np.where(d == -1)[0]):
            out[y, s:e] = e - s
    return out


for path in sys.argv[1:]:
    rgb = np.asarray(Image.open(path).convert("RGB")).astype(np.int32)
    # Fully covered line pixels are magenta; partly covered (alpha-faded or far) blend towards the scene.
    full = (np.abs(rgb - np.array([255, 0, 255])).max(axis=-1) < 40)
    part = (rgb[..., 0] > 110) & (rgb[..., 2] > 110) & (rgb[..., 1] < 90) & ~full
    mag = full | part
    # Width across a line = full-coverage pixels + 0.5 per partial-coverage pixel, along the shorter of row / column.
    weight = full * 1.0 + part * 0.5
    def wruns(mask, wt):
        out = np.zeros(mask.shape)
        for y in range(mask.shape[0]):
            padded = np.concatenate([[0], mask[y].astype(np.int8), [0]])
            d = np.diff(padded)
            for s, e in zip(np.where(d == 1)[0], np.where(d == -1)[0]):
                out[y, s:e] = wt[y, s:e].sum()
        return out
    h = wruns(mag, weight)
    v = wruns(mag.T, weight.T).T
    perp = np.minimum(h, v)[full]
    perp = perp[perp < 12]
    print(f"{path.split('/')[-1]:<52} line pixels {mag.mean() * 100:4.1f}%  median width {np.median(perp):.2f}px  "
          f"mean {perp.mean():.2f}px")
