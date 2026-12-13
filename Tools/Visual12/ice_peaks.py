"""Locate the isolated three-frame peaks of the glaze (Snow Inn ice channel) slow pan (V12 step 03).

    py Tools/Visual12/ice_peaks.py OUT RUN_DIR/glaze [RUN_DIR2/glaze ...]
    py Tools/Visual12/ice_peaks.py --offsets 80,85,86 --window 2 OUT A-ice-0-1/glaze A-ice-0-2/glaze

Same measure as Tools/BuildTour/measure-detail.py isolated_20 (its locate / warp / read are imported, not copied):
a pixel of frame i is a peak when it is brighter (or darker) by more than 20 grey levels than both the reprojected
frame i-1 and the reprojected frame i+1, inside the "glaze" detail crop, reticle excluded. Offsets are
frame - start_frame (start_frame = first measured frame of the pan, as in detail.csv); offset 0 has no peak.

Writes into OUT:
  peaks_by_region.csv   run, frame, offset, region, peaks, pixels, rate (rate of "all" == isolated_20_rate of
                        measure-detail.py for the same row; checked on every run, the script fails if it differs)
  peaks_by_class.csv    run, frame, offset, class, peaks: a colour heuristic on the centre frame (see CLASSES);
                        only a hint, the rectangles stay the reference
  summary.csv           per run and region: mean rate over the 88 triples, and the three highest offsets
  heat_<run>.png        peak count per pixel over the whole pan, over the run's middle frame (log colour scale)
  heat_all.png          the same summed over all runs (when more than one)
  offset_<run>_<k>.png  for each requested offset k (and +-window): the frame with its peaks marked
                        (red = brighter than both neighbours, cyan = darker), crop outline and region rectangles
  offset_points.csv     run, frame, offset, x, y, sign, region, class for every peak at the requested offsets
"""

import argparse
import csv
import importlib.util
from pathlib import Path
import sys

import cv2
import numpy as np

# Screen rectangles (left, top, right, bottom; right/bottom excluded, full 1920x1080 frame coordinates). The pan
# moves the scene ~70-110 px sideways, so these are coarse; edit to taste, the "all" crop is always reported too.
# Defaults are from the V11 glaze recording (ice channel across the middle, wood edge and tatami below it).
REGIONS = {
    "ice_left": (150, 430, 760, 640),
    "ice_mid": (760, 440, 1400, 650),
    "ice_right": (1400, 470, 1880, 720),
    "below_rim": (150, 640, 1880, 755),
}
# Colour classes of a peak pixel in the centre frame (OpenCV HSV, H 0-180). First match wins; else "other".
CLASSES = (
    ("white_frost_crack_glint", lambda h, s, v: (s < 45) & (v >= 150)),
    ("ice_blue", lambda h, s, v: (h >= 95) & (h <= 130) & (s >= 40)),
    ("tatami_olive", lambda h, s, v: (h >= 18) & (h <= 40) & (s >= 60) & (v >= 60)),
    ("dark_wood_gap", lambda h, s, v: v < 60),
)
THRESHOLD = 20  # measure-detail.py isolated_20


def load_measure_detail():
    path = Path(__file__).resolve().parents[1] / "BuildTour" / "measure-detail.py"
    spec = importlib.util.spec_from_file_location("measure_detail", path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


md = load_measure_detail()


def run_name(folder):
    return folder.parent.name or folder.name


def grid():
    left, top, right, bottom = md.ROUTES["glaze"][2]
    y, x = np.mgrid[top:bottom, left:right].astype(np.float32)
    keep = (np.abs(x - 960) > 15) | (np.abs(y - 540) > 15)  # identical to measure()
    return x, y, keep


def peak_masks(previous, current, following, before, after, keep):
    left, top, right, bottom = md.ROUTES["glaze"][2]
    centre = current[top:bottom, left:right].astype(np.int16)

    def residual(image, maps):
        return centre - cv2.remap(image, *maps, cv2.INTER_LINEAR).astype(np.int16)

    delta = residual(following, after)
    back = residual(previous, before)
    bright = (back > THRESHOLD) & (delta > THRESHOLD) & keep
    dark = (back < -THRESHOLD) & (delta < -THRESHOLD) & keep
    return bright, dark


def analyse(folder):
    """Yield (frame, offset, centre_bgr, bright_mask, dark_mask) in full-frame coordinates, plus geometry."""
    if folder.name != "glaze":
        raise ValueError(f"Expected a glaze directory, got {folder}")
    pitch, landmark, (left, top, right, bottom) = md.ROUTES["glaze"]
    frames = sorted((folder / "movie").glob("frame_*.jpg"))
    first, last = md.locate(folder, frames, landmark)
    x, y, keep = grid()
    before = md.warp(x, y, pitch, -0.06)
    after = md.warp(x, y, pitch, 0.06)
    crop = (left, top, right, bottom)

    previous, current = None, md.read(frames[first])
    out = []
    for i in range(first, last):
        following = md.read(frames[i + 1])
        if previous is not None:
            bright, dark = peak_masks(previous, current, following, before, after, keep)
            out.append((i, i - first, bright, dark))
        previous, current = current, following
    return first, last, frames, crop, keep, out


def full(mask, crop):
    left, top, right, bottom = crop
    canvas = np.zeros((1080, 1920), bool)
    canvas[top:bottom, left:right] = mask
    return canvas


def region_masks(crop, keep):
    masks = {"all": full(keep, crop)}
    union = np.zeros((1080, 1920), bool)
    for name, (l, t, r, b) in REGIONS.items():
        m = np.zeros((1080, 1920), bool)
        m[t:b, l:r] = True
        m &= masks["all"]
        masks[name] = m
        union |= m
    masks["outside_regions"] = masks["all"] & ~union
    return masks


def classify(bgr, ys, xs):
    hsv = cv2.cvtColor(bgr, cv2.COLOR_BGR2HSV)[ys, xs].astype(np.int16)
    h, s, v = hsv[:, 0], hsv[:, 1], hsv[:, 2]
    labels = np.full(len(ys), "other", dtype=object)
    free = np.ones(len(ys), bool)
    for name, test in CLASSES:
        hit = test(h, s, v) & free
        labels[hit] = name
        free &= ~hit
    return labels


def heat_image(counts, background):
    base = cv2.cvtColor(cv2.cvtColor(background, cv2.COLOR_BGR2GRAY), cv2.COLOR_GRAY2BGR) // 2
    if counts.max() > 0:
        scaled = np.log1p(counts.astype(np.float32)) / np.log1p(float(counts.max()))
        colour = cv2.applyColorMap((scaled * 255).astype(np.uint8), cv2.COLORMAP_INFERNO)
        hit = counts > 0
        base[hit] = colour[hit]
    cv2.putText(base, f"max {int(counts.max())} peaks/pixel, total {int(counts.sum())}", (20, 1060),
                cv2.FONT_HERSHEY_SIMPLEX, 0.8, (255, 255, 255), 2)
    return base


def draw_frame(image, crop, bright, dark, title):
    out = image.copy()
    l, t, r, b = crop
    cv2.rectangle(out, (l, t), (r - 1, b - 1), (255, 255, 255), 1)
    for name, (rl, rt, rr, rb) in REGIONS.items():
        cv2.rectangle(out, (rl, rt), (rr - 1, rb - 1), (0, 200, 0), 1)
        cv2.putText(out, name, (rl + 4, rt + 16), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (0, 220, 0), 1)
    for mask, colour in ((bright, (0, 0, 255)), (dark, (255, 255, 0))):
        ys, xs = np.nonzero(mask)
        for yy, xx in zip(ys, xs):
            cv2.circle(out, (int(xx), int(yy)), 4, colour, 1)
        out[mask] = colour
    cv2.putText(out, title, (20, 40), cv2.FONT_HERSHEY_SIMPLEX, 1.0, (255, 255, 255), 2)
    return out


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("out", type=Path)
    parser.add_argument("directories", type=Path, nargs="+")
    parser.add_argument("--offsets", default="80,85,86", help="offsets (frame - start_frame) to draw, comma separated")
    parser.add_argument("--window", type=int, default=1, help="also draw offsets within +-window of each")
    args = parser.parse_args()
    args.out.mkdir(parents=True, exist_ok=True)
    wanted = sorted({k + d for k in map(int, args.offsets.split(",")) for d in range(-args.window, args.window + 1)})

    files = {name: open(args.out / name, "w", newline="") for name in
             ("peaks_by_region.csv", "peaks_by_class.csv", "summary.csv", "offset_points.csv")}
    w = {name: csv.writer(f, lineterminator="\n") for name, f in files.items()}
    w["peaks_by_region.csv"].writerow(("run", "frame", "offset", "region", "peaks", "pixels", "rate"))
    w["peaks_by_class.csv"].writerow(("run", "frame", "offset", "class", "peaks"))
    w["summary.csv"].writerow(("run", "region", "pixels", "triples", "mean_rate", "mean_rate_percent",
                               "top1_offset", "top2_offset", "top3_offset"))
    w["offset_points.csv"].writerow(("run", "frame", "offset", "x", "y", "sign", "region", "class"))
    total_heat = np.zeros((1080, 1920), np.int32)
    last_background = None
    used = set()
    for folder in (d.resolve() for d in args.directories):
        run = run_name(folder)
        if run in used:
            run = f"{run}_{len(used)}"
        used.add(run)
        first, last, frames, crop, keep, triples = analyse(folder)
        masks = region_masks(crop, keep)
        pixels = {name: int(np.count_nonzero(m)) for name, m in masks.items()}
        heat = np.zeros((1080, 1920), np.int32)
        rates = {name: [] for name in masks}
        for frame, offset, bright, dark in triples:
            peak = full(bright | dark, crop)
            heat += peak
            for name, m in masks.items():
                count = int(np.count_nonzero(peak & m))
                rates[name].append((offset, count / pixels[name] if pixels[name] else 0.0))
                w["peaks_by_region.csv"].writerow((run, frame, offset, name, count, pixels[name],
                                                  f"{count / pixels[name]:.10f}" if pixels[name] else ""))
            ys, xs = np.nonzero(peak)
            centre = None
            if len(ys) or offset in wanted:
                centre = cv2.imread(str(frames[frame]), cv2.IMREAD_COLOR)
            labels = classify(centre, ys, xs) if len(ys) else np.array([], dtype=object)
            for name, _ in CLASSES + (("other", None),):
                w["peaks_by_class.csv"].writerow((run, frame, offset, name, int(np.count_nonzero(labels == name))))
            if offset in wanted:
                fb, fd = full(bright, crop), full(dark, crop)
                cv2.imwrite(str(args.out / f"offset_{run}_{offset:03d}.png"),
                            draw_frame(centre, crop, fb, fd, f"{run} frame {frame} offset {offset}: "
                                       f"{int(fb.sum())} bright, {int(fd.sum())} dark"))
                for yy, xx, label in zip(ys, xs, labels):
                    region = next((n for n in REGIONS if masks[n][yy, xx]), "outside_regions")
                    w["offset_points.csv"].writerow((run, frame, offset, int(xx), int(yy),
                                                     "+" if fb[yy, xx] else "-", region, label))
        # cross-check against measure-detail.py's own isolated_20_rate (same frames, same crop, same mask)
        ref = check_against_measure_detail(folder)
        mine = [rate for _, rate in rates["all"]]
        if len(ref) != len(mine) or max(abs(a - b) for a, b in zip(ref, mine)) > 1e-9:
            raise SystemExit(f"{folder}: peak rates differ from measure-detail.py, refusing to report")
        for name in masks:
            series = rates[name]
            top = [o for o, _ in sorted(series, key=lambda p: -p[1])[:3]]
            mean = float(np.mean([r for _, r in series]))
            w["summary.csv"].writerow((run, name, pixels[name], len(series), f"{mean:.10f}", f"{mean * 100:.6f}", *top))
        middle = cv2.imread(str(frames[(first + last) // 2]), cv2.IMREAD_COLOR)
        cv2.imwrite(str(args.out / f"heat_{run}.png"), heat_image(heat, middle))
        total_heat += heat
        last_background = middle
        print(f"{run}: frames {first}..{last}, triples={len(triples)}, isolated_20="
              f"{np.mean(mine):.6%} (matches measure-detail.py)", file=sys.stderr, flush=True)
    if len(used) > 1:
        cv2.imwrite(str(args.out / "heat_all.png"), heat_image(total_heat, last_background))
    for f in files.values():
        f.close()


def check_against_measure_detail(folder):
    class Rows:
        def __init__(self):
            self.rows = []

        def writerow(self, row):
            self.rows.append(row)

    sink = Rows()
    md.measure(folder, sink)
    return [float(r[8]) for r in sink.rows if r[8] != ""]


if __name__ == "__main__":
    main()
