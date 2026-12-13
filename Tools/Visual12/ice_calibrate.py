"""Run ice_peaks on native pans, stationary holds, lateral controls and a known-static synthetic pan.

python3 Tools/Visual12/ice_calibrate.py OUT RUN*/glaze
Use ICE_ROUTE=control with ice_ab.sh for the hold/strafe pair. The frozen pan resamples a single
PNG independently for each yaw. It measures susceptibility to resampling, not a noise floor to subtract.
The extra 'outside' count requires a peak beyond *every* enclosing texel of both neighbours.
This conservative diagnostic also rejects genuine changes near edges. Keep the original rate.
rim.csv and near.csv track the far and near timber/frost edges in vertical pixels. Blank = low contrast.
positions.csv is the median displacement from the projected reference per frame, positive down.
Compare only matching poses. A constant inset and temporal jitter are different measurements.
"""
import argparse
import csv
import json
import math
import re
from pathlib import Path

import cv2
import numpy as np

import ice_control
from ice_peaks import THRESHOLD, grid, md, peak_masks, region_masks

PITCH, LANDMARK, CROP = md.ROUTES["glaze"]
L, T, R, B = CROP
ANCHOR = 85


def strafe_pixels(y, distance):
    # Camera-right translation preserves depth. Ray/plane intersection at the ice top:
    # feet + eyeHeight - (IceFloorLift + SnowInnLevelStyle.IceFloorThickness).
    height = .01 + 1.65 - (.002 + .02)
    pitch = math.radians(PITCH)
    f = 540 / math.tan(math.radians(75 / 2))
    return distance * ((y - 539.5) * math.cos(pitch) - f * math.sin(pitch)) / height


def frozen_pan(still):
    # Inverse map from each target pose back to the offset-85 pose. Include the remap halo.
    y, x = np.mgrid[T-4:B+4, L-4:R+4].astype(np.float32)
    for offset in range(90):
        u, v = md.warp(x, y, PITCH, (ANCHOR - offset) * .06)
        if u.min() < 0 or u.max() > 1919 or v.min() < 0 or v.max() > 1079:
            raise ValueError("frozen pan exceeds source image")
        frame = np.zeros_like(still)
        frame[T-4:B+4, L-4:R+4] = cv2.remap(still, u, v, cv2.INTER_LINEAR)
        yield frame


def outside(previous, current, following, maps, bright, dark):
    y, x = np.nonzero(bright | dark)
    centre = current[y + T, x + L].astype(np.int16)
    sign = np.where(bright[y, x], 1, -1)
    strong = np.ones(len(y), bool)
    for image, (u, v) in zip((previous, following), maps):
        for xx in (np.floor(u[y, x]), np.ceil(u[y, x])):
            for yy in (np.floor(v[y, x]), np.ceil(v[y, x])):
                strong &= sign * (centre - image[yy.astype(int), xx.astype(int)]) > THRESHOLD
    result = np.zeros_like(bright)
    result[y[strong], x[strong]] = True
    return result


def check_mask(meta, log):
    """Reject a requested experiment that silently ran with default or different settings."""
    args = meta.split()
    flags = [i for i, token in enumerate(args) if token.lower() == "-icediag"]
    if len(flags) > 1 or (flags and flags[0] + 1 == len(args)) or "[IceDiag] ignoring" in log:
        raise ValueError("invalid or duplicate -iceDiag")
    value = args[flags[0] + 1] if flags else "0"
    expected = int(value, 16 if value.lower().startswith("0x") else 10)
    actual = [int(n) for n in re.findall(r"^\[IceDiag\] mask=(\d+)\b", log, re.M)]
    if actual != ([expected] if expected else []):
        raise ValueError(f"-iceDiag expected {expected}, logged {actual}")


def sequences(folder, x, y):
    if folder.name != "glaze":
        raise ValueError(f"Expected a glaze directory, got {folder}")
    control = (folder / "still.png").exists()
    frames = sorted((folder / "movie").glob("frame_*.jpg"))
    log = (folder / "run.log").read_text()
    required = ("[Tour] PASS", "[Tour] start 1920x1080 vSync=1", " fov=75 ",
                "30 fps (fixed step), quality 98", f"[Record] {len(frames)} frame(s) written")
    meta = (folder / "meta.txt").read_text()
    if (not all(token in log for token in required) or not meta.startswith("rc=0 ") or "invalid" in meta
            or control != ("[Tour] step shot still" in log)):
        raise ValueError(f"{folder}: invalid or incomplete capture")
    check_mask(meta, log)
    first, last = md.locate(folder, frames, LANDMARK, strafe=control)
    pan = [md.warp(x, y, PITCH, a) for a in (-.06, .06)]
    if not control:
        yield "pan", first, map(md.read, frames[first:last+1]), pan
        return
    if json.loads((folder.parent / "glaze.json").read_text())["steps"] != ice_control.route():
        raise ValueError(f"{folder}: unexpected control route")
    still, end = (md.read(folder / name) for name in ("still.png", "end.png"))
    # Step 1 can share a frame with shot start. Leave two frames before step 2.
    hold = first - 92
    l, t, r, b = LANDMARK

    def stationary():
        for path in frames[hold:hold+90]:
            image = md.read(path)
            if cv2.absdiff(image[t:b, l:r], still[t:b, l:r]).mean() >= .95:
                raise ValueError(f"not stationary: {path}")
            yield image

    # Check the far rail across all 91 steps, independently of the three-frame peaks.
    dx = strafe_pixels(y, 91 * ice_control.STEP)
    rail = (slice(442-T, 502-T), slice(450-L, 1700-L))
    ref = still[T:B, L:R][rail]
    errors = [cv2.absdiff(ref, cv2.remap(end, (x - k * dx)[rail], y[rail], cv2.INTER_LINEAR)).mean()
              for k in (0, .95, 1, 1.05)]
    print(folder.parent.name, "rail MAE at 0/95/100/105%:", *(f"{e:.4f}" for e in errors))
    if hold < 0 or errors[2] >= min(errors[0], errors[1], errors[3]):
        raise ValueError(f"{folder}: check hold and strafe projection")
    yield "still", hold, stationary(), [(x, y), (x, y)]
    step = strafe_pixels(y, ice_control.STEP)
    yield "strafe", first, map(md.read, frames[first:last+1]), [(x + step, y), (x - step, y)]
    yield "frozen_pan", None, frozen_pan(still), pan


def rim_trace(image, mode, offset, *, near=False):
    # Lines through the timber/frost transitions in still.png, away from the corner.
    # Follow the same 290 rays in the pan (or points on the ice plane for the strafe).
    x = np.arange(1410., 1700.)
    y = 651.25 + (x - 1410) * .04412 if near else 481.65 + (x - 1400) * .03137
    if mode == "strafe":
        x -= strafe_pixels(y, (offset + 2) * ice_control.STEP)
    elif mode != "still":
        x, y = md.warp(x, y, PITCH, (offset - ANCHOR) * .06)

    # Estimate subpixel edge height from the area on the dark side of an 8-row
    # profile. Interpolate horizontally only. The first/last two rows set contrast.
    rows = np.floor(y).astype(int)[:, None] + np.arange(-3, 5)
    cols = x.astype(int)[:, None]
    fraction = x[:, None] - cols
    profile = image[rows, cols] * (1 - fraction) + image[rows, cols + 1] * fraction
    # The near edge has light ice above dark timber. Invert luminance, not
    # the row order, so both tracks use positive screen y for downward motion.
    if near:
        profile = 255 - profile
    low = profile[:, :2].mean(axis=1)
    contrast = profile[:, -2:].mean(axis=1) - low
    light = np.clip((profile - low[:, None]) / np.maximum(1, contrast[:, None]), 0, 1)
    edge = rows[:, 0] - .5 + (1 - light).sum(axis=1)
    return edge - y, contrast.min()


def rim_report(writer, run, mode, track):
    positions, contrast = zip(*track)
    # Absolute distance from the mean of the two neighbours, after camera motion.
    jitter = np.abs(np.diff(positions, n=2, axis=0)) / 2
    for i, values in enumerate([jitter, *jitter]):
        minimum = min(contrast[i-1:i+2]) if i else min(contrast)
        # Reject low-contrast profiles rather than comparing a different edge.
        stats = np.percentile(values, (50, 95, 100)) if minimum >= 60 else [None] * 3
        writer.writerow([run, mode, i or "all", minimum, *stats])


def measure(run, mode, first, images, maps, keep, masks, out, rows, summary, rims, positions):
    prev, mid = next(images), next(images)
    tracks = {near: [rim_trace(prev, mode, 0, near=near), rim_trace(mid, mode, 1, near=near)]
              for near in rims}
    totals = {name: np.zeros(2, dtype=int) for name in masks}
    offset = 0
    for offset, following in enumerate(images, 1):
        for near, track in tracks.items():
            track.append(rim_trace(following, mode, offset + 1, near=near))
        bright, dark = peak_masks(prev, mid, following, *maps, keep)
        strong = outside(prev, mid, following, maps, bright, dark)
        peaks = bright | dark
        for name, mask in masks.items():
            counts = (np.count_nonzero(peaks & mask), np.count_nonzero(strong & mask))
            totals[name] += counts
            rows.writerow([run, mode, "" if first is None else first + offset, offset, name, *counts])
        if offset in (80, 85, 86):
            image = cv2.cvtColor(mid[T:B, L:R], cv2.COLOR_GRAY2BGR)
            image[bright], image[dark], image[strong] = (0, 0, 255), (255, 255, 0), (0, 255, 0)
            if not cv2.imwrite(str(out / f"{run}_{mode}_{offset}.png"), image):
                raise OSError("failed to write calibration image")
        prev, mid = mid, following
    if offset != 88:
        raise ValueError(f"{run}: expected 88 triples")
    for near, track in tracks.items():
        rim_report(rims[near], run, mode, track)
        for i, (displacement, contrast) in enumerate(track):
            positions.writerow([run, mode, "near" if near else "far", i, contrast,
                                np.median(displacement) if contrast >= 60 else ""])
    for name, (raw, strong) in totals.items():
        pixels = np.count_nonzero(masks[name])
        rates = [f"{100 * n / (88 * pixels):.6f}" for n in (raw, strong)]
        summary.writerow([run, mode, first, 88, name, pixels, raw, strong, *rates])
        if name in ("all", "ice_right"):
            print(run, mode, name, *rates, flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("out", type=Path)
    parser.add_argument("directories", type=Path, nargs="+")
    args = parser.parse_args()
    args.out.mkdir(parents=True, exist_ok=False)
    x, y, keep = grid()
    masks = {name: mask[T:B, L:R] for name, mask in region_masks(CROP, keep).items()}
    # Fixed screen bands in the right ROI, not material IDs.
    masks["right_upper"] = masks["ice_right"] & (y < 540)
    masks["right_middle"] = masks["ice_right"] & (y >= 540) & (y < 620)
    masks["right_lower"] = masks["ice_right"] & (y >= 620)
    with ((args.out / "frames.csv").open("w", newline="") as f,
          (args.out / "summary.csv").open("w", newline="") as s,
          (args.out / "rim.csv").open("w", newline="") as r,
          (args.out / "near.csv").open("w", newline="") as n,
          (args.out / "positions.csv").open("w", newline="") as p):
        positions = csv.writer(p, lineterminator="\n")
        positions.writerow("run mode edge offset min_contrast median_y_error_px".split())
        rims = {False: csv.writer(r, lineterminator="\n"), True: csv.writer(n, lineterminator="\n")}
        for writer in rims.values():
            writer.writerow("run mode offset min_contrast median_px p95_px max_px".split())
        rows, summary = csv.writer(f, lineterminator="\n"), csv.writer(s, lineterminator="\n")
        rows.writerow("run mode frame offset region peaks outside".split())
        summary.writerow("run mode first triples region pixels peaks outside percent outside_percent".split())
        for folder in args.directories:
            for mode, first, images, maps in sequences(folder, x, y):
                measure(folder.parent.name, mode, first, images, maps, keep, masks, args.out, rows, summary, rims, positions)


if __name__ == "__main__":
    main()
