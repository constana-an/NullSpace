"""A6 night-dome metrics (Chapter5_Boullee_Direction.md §11) on 1920x1080 PNG shots.

  /Applications/Blender.app/Contents/Resources/5.2/python/bin/python3.13 Tools/ArtAudit/c5_night_metrics.py <dir> [patches.json]

Eye-level frames: sRGB grey median and fraction < 0.15. Look-up frames (*_up*): stars = local maxima at least 0.06
above the 15 px median background, sizes (pixels >= half the peak above background), peaks; shaft/glow = max of the
31 px box-blurred grey (diffuse light; stars average away) vs the brightest star peaks. Patches (optional JSON
{"file": {"name": [x, y, half]}}): mean linear luminance of square patches, for the A5 state-language ratios.
Needs ffmpeg (PNG decode) and numpy (Blender's Python has it).
"""
import glob, json, os, subprocess, sys
import numpy as np


def load(path):
    raw = subprocess.run(["ffmpeg", "-loglevel", "error", "-i", path, "-f", "rawvideo", "-pix_fmt", "rgb24", "-"],
                         capture_output=True, check=True).stdout
    w, h = 1920, 1080
    return np.frombuffer(raw, np.uint8).reshape(h, w, 3).astype(np.float32) / 255.0


def grey(im):
    return im[..., 0] * 0.299 + im[..., 1] * 0.587 + im[..., 2] * 0.114


def lin(im):
    return np.where(im <= 0.04045, im / 12.92, ((im + 0.055) / 1.055) ** 2.4)


def box(a, r):
    c = np.cumsum(np.cumsum(np.pad(a, ((r + 1, r), (r + 1, r)), mode="edge"), 0), 1)
    k = 2 * r + 1
    return (c[k:, k:] - c[:-k, k:] - c[k:, :-k] + c[:-k, :-k]) / (k * k)


def stars(g):
    """Isolated point lights: a local maximum >= 0.06 above the 31 px box mean, whose surroundings fall back (the mean
    of a ring 9-12 px out is within 0.04 of the background): a lit wall or the shaft is not a star. Size = pixels within
    a 25 px window at >= half the peak above the background (a 1-3 px star -> 1-9 px)."""
    bg = box(g, 15)
    d = g - bg
    peak = d >= 0.06
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            if dx or dy:
                peak &= g >= np.roll(np.roll(g, dy, 0), dx, 1)
    yy, xx = np.mgrid[-12:13, -12:13]
    rr = np.hypot(yy, xx)
    ring = (rr >= 9) & (rr <= 12)
    ys, xs = np.nonzero(peak[12:-12, 12:-12])
    ys, xs = ys + 12, xs + 12
    order = np.argsort(-g[ys, xs])
    taken = np.zeros(g.shape, bool)
    sizes, peaks = [], []
    for i in order:
        y, x = ys[i], xs[i]
        if taken[y, x]:
            continue
        taken[y - 3:y + 4, x - 3:x + 4] = True        # one star per plateau / 7 px
        win = d[y - 12:y + 13, x - 12:x + 13]
        if win[ring].mean() > 0.04:
            continue
        # size: the connected blob at >= half the peak (above background) round the centre
        m = win >= d[y, x] * 0.5
        seen = np.zeros_like(m)
        stack, n = [(12, 12)], 0
        while stack:
            a_, b_ = stack.pop()
            if a_ < 0 or b_ < 0 or a_ > 24 or b_ > 24 or seen[a_, b_] or not m[a_, b_]:
                continue
            seen[a_, b_] = True
            n += 1
            stack += [(a_ + 1, b_), (a_ - 1, b_), (a_, b_ + 1), (a_, b_ - 1)]
        sizes.append(n)
        peaks.append(float(g[y, x]))
    return np.array(sizes), np.array(peaks)


def main():
    folder = sys.argv[1]
    patches = json.load(open(sys.argv[2])) if len(sys.argv) > 2 else {}
    out = {}
    for f in sorted(glob.glob(os.path.join(folder, "*.png"))):
        name = os.path.basename(f)
        im = load(f)
        g = grey(im)
        r = dict(median=round(float(np.median(g)), 3), dark=round(float((g < 0.15).mean()), 3),
                 bright=round(float((g > 0.85).mean()), 4))
        if "_up" in name:
            sz, pk = stars(g)
            blur = box(g, 15)
            r.update(stars=int(len(sz)), pointStars=int((sz <= 9).sum()), starSizeMedian=float(np.median(sz)) if len(sz) else 0,
                     starSizeP95=float(np.percentile(sz, 95)) if len(sz) else 0,
                     starSizeMax=int(sz.max()) if len(sz) else 0,
                     starPeakP50=round(float(np.median(pk)), 3) if len(pk) else 0,
                     starPeakP99=round(float(np.percentile(pk, 99)), 3) if len(pk) else 0,
                     starPeakHist=[int(x) for x in np.histogram(pk, bins=[0, 0.2, 0.4, 0.6, 0.8, 1.01])[0]] if len(pk) else [],
                     glowMax31=round(float(blur.max()), 3))
        L = lin(im)
        Y = L[..., 0] * 0.2126 + L[..., 1] * 0.7152 + L[..., 2] * 0.0722
        for key, (x, y, h) in patches.get(name, {}).items():
            r["patch_" + key] = round(float(Y[y - h:y + h, x - h:x + h].mean()), 4)
        out[name] = r
        print(name, json.dumps(r))
    return out


if __name__ == "__main__":
    main()
