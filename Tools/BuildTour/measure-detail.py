"""Measure mirror, ice and skyline detail in 1080p BuildTour pans (NumPy, OpenCV).

    python3 measure-detail.py Logs/base/{glass,glaze,sky} > base.csv
    python3 measure-detail.py --glare Logs/{base,new}/glass > glare.csv

Use a 75 degree vertical FOV and the same recording quality for each take.
Each route holds for start.png, turns +0.06 degrees/frame for 91 steps, then
holds for end.png. Frame numbers are zero-based, inclusive movie JPEG indices.
Rates are fractions of the measured pixels. The first row has no preceding
frame in the pan and therefore no isolated-peak measurement. JPEG compression,
real animation and changes in shading also contribute to these residuals.
"""

import argparse
import csv
import math
from pathlib import Path
import sys

import cv2
import numpy as np


# BuildTour "look" pitch (positive up), stationary alignment landmark, detail
# crop. Rectangles are (left, top, right, bottom), right/bottom excluded.
ROUTES = {
    "glass": (0, (1430, 430, 1820, 790), (460, 350, 1640, 845)),  # mirror and taps
    "glaze": (-34, (36, 8, 565, 366), (150, 400, 1880, 755)),  # frozen channel
    "sky": (5, (710, 406, 1260, 831), (30, 18, 1890, 548)),  # skyline above courtyard
}
HEADER = (
    "run",
    "route",
    "start_frame",
    "end_frame",
    "frame",
    "next_frame",
    "mean_abs_delta",
    "over_30_rate",
    "isolated_20_rate",
)


def read(path):
    image = cv2.imread(str(path), cv2.IMREAD_GRAYSCALE)
    if image is None or image.shape != (1080, 1920):
        raise ValueError(f"Expected a readable 1920x1080 capture at {path}")
    return image


def locate(folder, frames, landmark, *, strafe=False):
    # The V12 lateral control can pass every pan length/motion check below.
    if folder.name == "glaze" and (folder / "still.png").exists() != strafe:
        raise ValueError(f"{folder}: wrong motion model, analyse controls with ice_calibrate.py")
    left, top, right, bottom = landmark

    def patch(path):
        return read(path)[top:bottom, left:right].copy()

    marks = [patch(folder / name) for name in ("start.png", "end.png")]
    matches = [[], []]
    motion = []
    previous = None
    for i, path in enumerate(frames):
        if path.name != f"frame_{i:06d}.jpg":
            raise ValueError(f"Missing or misnumbered frame before {path}")
        region = patch(path)
        for mark, indices in zip(marks, matches):
            if cv2.mean(cv2.absdiff(mark, region))[0] < 0.95:
                indices.append(i)
        motion.append(
            0 if previous is None else cv2.mean(cv2.absdiff(previous, region))[0]
        )
        previous = region
    if min(map(len, matches)) < 2:
        raise ValueError(
            f"{folder}: no stationary start/end holds, check route and quality"
        )
    first, last = matches[0][-1] + 1, matches[1][0]
    if last - first not in (89, 90):
        raise ValueError(f"{folder}: unexpected pan length ({first}..{last})")
    # Shot() can consume the first look step in the same rendered frame.
    # Compare exactly steps 2..91 in both cases, never the stationary holds.
    first = last - 89
    steps = motion[first + 1 : last + 1]
    median = np.median(steps)
    if median < 0.8 or min(steps) < 0.58 * median or max(steps) > 1.55 * median:
        raise ValueError(f"{folder}: repeated or skipped yaw steps in {first}..{last}")
    return first, last


def warp(x, y, pitch, yaw):
    """Return full-frame coordinates of the same rays in a neighboring pose."""
    f = 540 / math.tan(math.radians(75 / 2))
    u, v = (x - 959.5) / f, (539.5 - y) / f
    a, b = math.radians(pitch), math.radians(yaw)
    c, s = math.cos(a), math.sin(a)
    t, y1 = c - s * v, c * v + s
    x1 = math.cos(b) * u - math.sin(b) * t
    z1 = math.sin(b) * u + math.cos(b) * t
    gain = f / (s * y1 + c * z1)
    return 959.5 + x1 * gain, 539.5 - (c * y1 - s * z1) * gain


def measure(folder, out):
    route = folder.name
    if route not in ROUTES:
        raise ValueError(f"Expected a glass, glaze or sky directory, got {folder}")
    pitch, landmark, (left, top, right, bottom) = ROUTES[route]
    frames = sorted((folder / "movie").glob("frame_*.jpg"))
    first, last = locate(folder, frames, landmark)
    y, x = np.mgrid[top:bottom, left:right].astype(np.float32)
    # Exclude the fixed reticle and the shed silhouette throughout the pan.
    keep = (np.abs(x - 960) > 15) | (np.abs(y - 540) > 15)
    if route == "sky":
        keep &= (y < 300) | (x < 590) | (x > 1320)
    pixels = np.count_nonzero(keep)
    before = warp(x, y, pitch, -0.06)
    after = warp(x, y, pitch, 0.06)
    previous, current = None, read(frames[first])
    means, tails, peaks = [], [], []
    for i in range(first, last):
        following = read(frames[i + 1])
        centre = current[top:bottom, left:right][keep].astype(np.int16)

        def residual(image, maps):
            # Signed subtraction is essential for both dark and bright peaks.
            return centre - cv2.remap(image, *maps, cv2.INTER_LINEAR)[keep]

        delta = residual(following, after)
        error = np.abs(delta)
        means.append(error.mean())
        tails.append(np.count_nonzero(error > 30) / pixels)
        peak = ""
        if previous is not None:
            back = residual(previous, before)
            isolated = ((back > 20) & (delta > 20)) | ((back < -20) & (delta < -20))
            peaks.append(np.count_nonzero(isolated) / pixels)
            peak = f"{peaks[-1]:.10f}"
        out.writerow(
            (
                folder.parent.name,
                route,
                first,
                last,
                i,
                i + 1,
                f"{means[-1]:.7f}",
                f"{tails[-1]:.10f}",
                peak,
            )
        )
        previous, current = current, following
    print(
        f"{folder.parent.name}/{route} frames={first}..{last} (inclusive) "
        f"pixels={pixels} pairs={len(means)} triples={len(peaks)} "
        f"mean_abs_delta={np.mean(means):.6f} over_30={np.mean(tails):.6%} "
        f"isolated_20={np.mean(peaks):.6%}",
        file=sys.stderr,
        flush=True,
    )


def highlights(folder, out):
    """Fixed screen regions covering the upper frame glint and the tap/pipe run."""
    if folder.name != "glass":
        raise ValueError("--glare expects the glass route")
    frames = sorted((folder / "movie").glob("frame_*.jpg"))
    first, last = locate(folder, frames, ROUTES["glass"][1])
    for i in range(first, last + 1):
        image = read(frames[i])
        areas = {"mirror": image[380:423, 960:1180], "taps": image[701:818, 590:1600]}
        for area, region in areas.items():
            out.writerow(
                (
                    folder.parent.name,
                    area,
                    i,
                    int(region.max()),
                    np.count_nonzero(region >= 245),
                    np.count_nonzero(region >= 230),
                )
            )


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directories", type=Path, nargs="+")
    parser.add_argument(
        "--glare", action="store_true", help="Count bright pixels in the washroom"
    )
    args = parser.parse_args()
    writer = csv.writer(sys.stdout, lineterminator="\n")
    writer.writerow(
        ("run", "area", "frame", "max_luma", "pixels_ge_245", "pixels_ge_230")
        if args.glare
        else HEADER
    )
    for directory in args.directories:
        (highlights if args.glare else measure)(directory.resolve(), writer)
