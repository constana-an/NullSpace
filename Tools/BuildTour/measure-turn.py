"""Measure the printed wall or ornamental bath during a 0.06 deg/frame pan. See paper-motion.py / bath-motion.py.
Run with a 1920x1080 player (75 deg vertical FOV), -recordFps 30 -recordQuality 98.
Use a new tour output directory for each take. Needs NumPy and OpenCV.
"""

import csv
import math
from pathlib import Path
import sys
import cv2
import numpy as np


def read(path):
    img = cv2.imread(str(path), cv2.IMREAD_GRAYSCALE)
    if img is None or img.shape != (1080, 1920):
        raise ValueError(f"Expected a 1080p capture at {path}")
    return img


def landmark(img, bath):
    if bath:
        # Window frame, well above the steam.
        return img[12:225, 186:840]
    # Scissors and top rail, outside the measurement window.
    return img[500:660, 824:1432]


def measure(folder, out, bath, single):
    first = "slow" if bath else "start"
    x0, y0, w, h = (408, 540, 336, 84) if bath else (850, 370, 600, 96)
    markers = [
        landmark(read(folder / (name + ".png")), bath) for name in (first, "end")
    ]
    matches = [[], []]
    frames = sorted((folder / "movie").glob("frame_*.jpg"))
    samples, motion = [], []
    prev = None
    for i, path in enumerate(frames):
        if path.name != f"frame_{i:06d}.jpg":
            raise ValueError(f"Frame missing before {path.name}")
        img = read(path)
        region = landmark(img, bath)
        motion.append(0 if prev is None else cv2.mean(cv2.absdiff(prev, region))[0])
        prev = region.copy()
        for j, mark in enumerate(markers):
            if cv2.mean(cv2.absdiff(mark, region))[0] < 0.95:
                matches[j].append(i)
        # Above the cue or inside the pool. Leave a margin for reprojection.
        samples.append(img[y0 - 30 : y0 + h + 30, x0 - 30 : x0 + w + 30].copy())
    if min(map(len, matches)) < 2:
        raise ValueError("Check the marker screenshots and FOV")
    a, b = max(matches[0]) + 1, min(matches[1])
    if bath:
        # Steam can change the window even when the camera is stationary.
        # Within the two marked holds, snap to the first and last actual pan
        # steps. Reject interruptions inside the pan below, as for paper.
        while a < b and motion[a] < 1:
            a += 1
        while b > a and motion[b] < 1:
            b -= 1
    # Shot() resumes at EndOfFrame. The first two look commands can fall
    # in one rendered frame. Always use steps 2..91 including the endpoint.
    if b - a not in (89, 90):
        raise ValueError(f"Camera alignment failed: {a=} {b=}")
    a, b = b - 89, b + 1
    edges = motion[a + 1 : b]
    typical = np.median(edges)
    if typical < 2 or min(edges) < 0.58 * typical or max(edges) > 1.55 * typical:
        raise ValueError("Unexpected repeat or dropped camera step")

    # Reproject a viewing ray into the next frame. Both camera poses have the
    # same pitch per shot. Pure yaw changes do not require depth.
    f = 540 / math.tan(math.radians(75 / 2))
    y, x = np.mgrid[y0 : y0 + h, x0 : x0 + w].astype(np.float32)
    alpha, beta = (
        math.radians(-24 if bath else 4),
        math.radians(-0.06 if bath else 0.06),
    )
    c, s = math.cos(alpha), math.sin(alpha)
    u, v = (x + 0.5 - 960) / f, (540 - y - 0.5) / f
    t = c - v * s
    x1 = math.cos(beta) * u - math.sin(beta) * t
    z1 = math.sin(beta) * u + math.cos(beta) * t
    y1 = c * v + s
    gain = f / (s * y1 + c * z1)
    mapx = x1 * gain + (959.5 - x0 + 30)
    mapy = 539.5 - (c * y1 - s * z1) * gain - (y0 - 30)
    deltas = []
    for i in range(a, b - 1):
        current = samples[i][30 : 30 + h, 30 : 30 + w]
        aligned = cv2.remap(samples[i + 1], mapx, mapy, cv2.INTER_LINEAR)
        error = cv2.absdiff(current, aligned)
        deltas.append(error)
        out.writerow(
            [
                folder.name if single else folder.parent.name,
                i,
                i + 1,
                round(float(current.mean()), 4),
                round(float(current.std()), 4),
                round(float(error.mean()), 4),
                np.percentile(error, 99),
                error.max(),
                np.count_nonzero(error > 30),
            ]
        )
    print(
        folder,
        a,
        b,
        "mean abs error",
        round(float(np.mean(deltas)), 3),
        "p99",
        np.percentile(deltas, 99),
        "max",
        np.max(deltas),
        "over30",
        np.count_nonzero(np.array(deltas) > 30),
        file=sys.stderr,
    )


if __name__ == "__main__":
    import argparse

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--bath",
        action="store_true",
        help="measure the C6 ornamental pool instead of C3",
    )
    parser.add_argument("directories", nargs="+", type=Path)
    args = parser.parse_args()
    csv_out = csv.writer(sys.stdout)
    csv_out.writerow(
        [
            "run",
            "frame",
            "next_frame",
            "mean_luma",
            "std_luma",
            "mean_abs_delta",
            "p99_abs_delta",
            "max_abs_delta",
            "over_30_pixels",
        ]
    )
    for folder in args.directories:
        measure(folder.resolve(), csv_out, args.bath, len(args.directories) == 1)
