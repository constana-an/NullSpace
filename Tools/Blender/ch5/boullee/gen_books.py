"""C5M (W2 library): the book-row texture of the Boullee_v1 palette, written with numpy (no bake).

  Blender -b --factory-startup -P Tools/Blender/ch5/boullee/gen_books.py -- [--out Assets/_Project/Art/Textures/Boullee]

TEX_Boullee_Books.png    2048 x 512, tiles along u: one shelf row, BOOK_SPAN metres wide (u), the row's full height (v:
                         0 = the shelf board, 1 = the board above). Books stand on the board, 1.8-6.5 cm wide, 55-92 % of
                         the row tall, in runs of a binding (sets) with odd volumes between; a few lean on their
                         neighbour; the dark back of the case shows above them and in the gaps. Spines carry two pale
                         bands (gilt tooling, sun-faded) and a darker label panel. Leather colours from oxblood, umber,
                         olive and slate to vellum, all muted (the stone palette stays the room's colour).
                         rgb = colour normalised to the palette's mean (TARGET_MEAN, gen_textures.py), a = roughness.
TEX_Boullee_Books_N.png  trim map: RG rounded-spine normal (OpenGL), B AO (the gaps, the shelf's shadow above the books).
Deterministic (seeded).
"""
import os
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "../../../.."))
TARGET_MEAN = 0.62
W, H = 2048, 512
BOOK_SPAN = 2.0            # metres per repeat along the shelf (bpal "books")
SPINE_GAIN = 1.45          # W2 review (user): spines lighter than the leather swatches (the case frame read, the books did not)

LEATHER = ["#5E2622", "#6E3427", "#4A2C1F", "#7A4A2C", "#3E3A26", "#4F5233", "#2F3A3C", "#3A3F4E", "#8C7454",
           "#B9A98A", "#6B5A40", "#55402F", "#742E2A", "#2E2A26", "#9A8462"]


def srgb_to_lin(c):
    c = np.asarray(c, dtype=np.float64)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def lin_to_srgb(c):
    c = np.clip(c, 0.0, 1.0)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055)


def hexc(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])


def make(rng):
    px_m = W / BOOK_SPAN
    col = np.zeros((H, W, 3))
    back = srgb_to_lin(hexc("#3A322A"))
    col[:] = back
    height = np.zeros((H, W))          # spine relief (0 gap .. 1 crown of the spine)
    ao = np.full((H, W), 0.35)
    rough = np.full((H, W), 0.85)
    x = 0
    while x < W:
        # a set (2-9 matching volumes) or a single odd volume
        n_set = int(rng.choice([1, 1, 1, 1, 2, 2, 3, 4, 5, 7]))
        base = srgb_to_lin(hexc(LEATHER[int(rng.integers(len(LEATHER)))]))
        bw = rng.uniform(0.022, 0.055)
        bh = rng.uniform(0.82, 0.96)
        for k in range(n_set):
            if x >= W:
                break
            if rng.random() < 0.03:        # a gap
                x += int(rng.uniform(0.005, 0.02) * px_m)
                continue
            w = int(max(8, (bw * rng.uniform(0.93, 1.07) if n_set > 1 else rng.uniform(0.018, 0.065)) * px_m))
            h = (bh * rng.uniform(0.98, 1.02)) if n_set > 1 else rng.uniform(0.80, 0.97)
            c = base * (rng.uniform(0.85, 1.12) if n_set > 1 else 1.0)
            if n_set == 1:
                c = srgb_to_lin(hexc(LEATHER[int(rng.integers(len(LEATHER)))])) * rng.uniform(0.8, 1.15)
            lean = rng.uniform(-0.18, 0.18) if (rng.random() < 0.06) else 0.0
            x1 = min(W, x + w)
            top = int(h * H)
            ys = np.arange(top)
            for xi in range(x, x1):
                t = (xi - x) / max(1, w - 1)           # 0..1 across the spine
                shift = int(lean * ys.mean()) if lean else 0
                rows = ys
                cols = xi + (lean * rows).astype(int) if lean else np.full_like(rows, xi)
                ok = (cols >= 0) & (cols < W)
                r_, c_ = rows[ok], cols[ok]
                # rounded spine: darker towards the edges
                shade = 0.62 + 0.38 * np.sin(np.pi * np.clip(t, 0.02, 0.98)) ** 0.6
                v = rows[ok] / H
                pix = np.outer(np.ones(len(r_)), c * shade * SPINE_GAIN)
                # gilt bands near the head and tail, a darker label between them
                hb = (np.abs(v - h * 0.88) < 0.012) | (np.abs(v - h * 0.84) < 0.006) | (np.abs(v - h * 0.10) < 0.010)
                lab = (v > h * 0.66) & (v < h * 0.78)
                pix[hb] = pix[hb] * 0.35 + srgb_to_lin(hexc("#B49A62")) * 0.65 * shade
                pix[lab] = pix[lab] * 0.72
                # wear: a faint vertical grain
                pix *= (1.0 + 0.05 * np.sin(rows[ok] * 0.37 + xi * 1.3))[:, None]
                col[r_, c_] = pix
                height[r_, c_] = np.sin(np.pi * np.clip(t, 0.0, 1.0)) ** 0.5
                ao[r_, c_] = 0.88 + 0.12 * np.sin(np.pi * np.clip(t, 0.0, 1.0))
                rough[r_, c_] = 0.62 if not hb.any() else 0.62
                rough[r_[hb], c_[hb]] = 0.45
            x = x1 + (1 if rng.random() < 0.25 else 0)
    # the board above casts a shadow on the top of the row; the board under the books a thin contact line
    v = np.linspace(0.0, 1.0, H)[:, None]
    ao *= np.clip(0.75 + 0.25 * (1.0 - v) / 0.25, 0.75, 1.0) ** 0.8
    ao[:3] *= 0.6
    # (W2 review: the AO lives in the trim map only; the shader multiplies it in, so the colour carries none)
    return col, height, ao, rough


def normals(height):
    gx = np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)
    gy = np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)
    s = 2.5
    n = np.dstack([-gx * s, -gy * s, np.ones_like(height)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n


def save(path, rgba, colorspace):
    img = bpy.data.images.new(os.path.basename(path), W, H, alpha=True, float_buffer=False)
    img.colorspace_settings.name = colorspace
    img.pixels.foreach_set(np.ascontiguousarray(rgba, dtype=np.float32).ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    print("WROTE", path)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = os.path.join(ROOT, argv[argv.index("--out") + 1]) if "--out" in argv else os.path.join(ROOT, "Assets/_Project/Art/Textures/Boullee")
    rng = np.random.default_rng(20261125)
    col, height, ao, rough = make(rng)
    # The books' colour is the texture's own (not a stone grey x tint): stored scaled by f so the brightest spines
    # reach 1; the palette key's tint is then TARGET_MEAN / f (a neutral grey: albedo = tint x tex / TARGET_MEAN = the
    # true colour) and its bake albedo the true mean colour (bpal BAKE_ALBEDO)
    f = 1.0 / np.percentile(col, 99.8)
    mean = col.reshape(-1, 3).mean(axis=0)
    tint = lin_to_srgb(np.full(3, TARGET_MEAN / f))
    print("BOOKS tint #%02X%02X%02X" % tuple(int(round(c * 255)) for c in tint),
          "bake albedo (linear) (%.4f, %.4f, %.4f)" % tuple(mean), f"scale {f:.3f}")
    col = col * f
    # Blender image pixels are bottom-up: row 0 = v 0 (the shelf board); sRGB image -> store sRGB-encoded values
    rgba = np.dstack([lin_to_srgb(col), rough])
    save(os.path.join(out, "TEX_Boullee_Books.png"), rgba, "sRGB")
    n = normals(height)
    nrm = np.dstack([n[:, :, 0] * 0.5 + 0.5, n[:, :, 1] * 0.5 + 0.5, ao, np.ones_like(ao)])
    save(os.path.join(out, "TEX_Boullee_Books_N.png"), nrm, "Non-Color")


main()
