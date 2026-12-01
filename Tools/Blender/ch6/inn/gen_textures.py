"""SnowInn_v1 shared textures (made here, in Blender, then imported): shoji paper for the door membranes (a 2.2 m
square: 6 x 5 kumiko cells and a frame), a snow flake and a steam puff for the Unity particles.

  Blender -b --factory-startup -P Tools/Blender/ch6/inn/gen_textures.py
Output: Assets/_Project/Art/Textures/SnowInn/TEX_SnowInn_{Shoji,Flake,Steam,Crate,Detail}.png
"""
import os

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.abspath(os.path.join(HERE, "../../../../Assets/_Project/Art/Textures/SnowInn"))
rng = np.random.default_rng(6)


def save(name, rgba):
    h, w = rgba.shape[:2]
    img = bpy.data.images.new(name, w, h, alpha=True)
    img.pixels.foreach_set(np.ascontiguousarray(rgba[::-1], dtype=np.float32).ravel())   # Blender rows go bottom-up
    img.filepath_raw = os.path.join(OUT, name + ".png")
    img.file_format = "PNG"
    img.save()


def smooth_noise(n, scale, seed):
    r = np.random.default_rng(seed)
    g = r.random((n // scale + 2, n // scale + 2))
    y, x = np.mgrid[0:n, 0:n] / scale
    x0, y0 = x.astype(int), y.astype(int)
    fx, fy = x - x0, y - y0
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    a = g[y0, x0] * (1 - fx) + g[y0, x0 + 1] * fx
    b = g[y0 + 1, x0] * (1 - fx) + g[y0 + 1, x0 + 1] * fx
    return a * (1 - fy) + b * fy


def shoji(n=512):
    """White-ish paper (display values; the material tints it), kumiko bars and a frame, all in one map. sRGB."""
    paper = np.array([0.95, 0.92, 0.85])
    bar = np.array([0.29, 0.20, 0.15])
    fib = 0.06 * (smooth_noise(n, 3, 1) - 0.5) + 0.04 * (smooth_noise(n, 17, 2) - 0.5)
    img = np.ones((n, n, 4))
    img[..., :3] = paper * (1 + fib[..., None])
    y, x = np.mgrid[0:n, 0:n] / n
    frame = 0.045 / 2.2
    cols, rows, w = 6, 5, 0.022 / 2.2
    inner = (x > frame) & (x < 1 - frame) & (y > frame) & (y < 1 - frame)
    u = (x - frame) / (1 - 2 * frame)
    v = (y - frame) / (1 - 2 * frame)
    du = np.abs(((u * cols) + 0.5) % 1 - 0.5) / cols * (1 - 2 * frame)
    dv = np.abs(((v * rows) + 0.5) % 1 - 0.5) / rows * (1 - 2 * frame)
    lattice = inner & ((du < w / 2) | (dv < w / 2))
    img[~inner, :3] = bar
    img[lattice, :3] = bar
    return np.clip(img, 0, 1)


def flake(n=64):
    y, x = (np.mgrid[0:n, 0:n] + 0.5) / n * 2 - 1
    r = np.sqrt(x * x + y * y)
    a = np.clip(1 - r, 0, 1) ** 1.6
    img = np.ones((n, n, 4))
    img[..., 3] = a
    return img


def steam(n=128):
    """A cauliflower puff: 6 overlapping lobes, opaque core, soft rim; top-lit (lighter top, greyer underside) so a
    clump of them reads as a body of vapour, not a glow. The particles keep it upright (little spin)."""
    r = np.random.default_rng(3)
    y, x = (np.mgrid[0:n, 0:n] + 0.5) / n * 2 - 1
    y = -y                                             # +y up in the image
    a = np.zeros((n, n))
    for i in range(6):
        cx, cy = r.uniform(-0.3, 0.3), r.uniform(-0.25, 0.2) + (0.12 if i < 3 else -0.05)
        rad = r.uniform(0.32, 0.48)
        d = np.sqrt((x - cx) ** 2 + (y - cy) ** 2) / rad
        a = np.maximum(a, np.clip(1 - d, 0, 1))
    a = np.clip(a * 1.7, 0, 1) ** 1.3 * (0.85 + 0.15 * smooth_noise(n, 10, 3))
    shade = np.clip(0.72 + 0.28 * (y * 0.5 + 0.5) + 0.06 * (smooth_noise(n, 16, 7) - 0.5), 0, 1)
    img = np.ones((n, n, 4))
    img[..., :3] = shade[..., None]
    img[..., 3] = np.clip(a, 0, 1)
    return img


def crate(n=256):
    """Wooden crate face for the movable boxes: a frame and three planks, grain, nail heads. sRGB."""
    y, x = (np.mgrid[0:n, 0:n] + 0.5) / n
    grain = 0.07 * (smooth_noise(n, 2, 4) - 0.5) + 0.05 * np.sin((x * 3 + smooth_noise(n, 40, 5) * 0.6) * 60)
    base = np.array([0.55, 0.38, 0.25])
    img = np.ones((n, n, 4))
    img[..., :3] = base * (1 + grain[..., None])
    frame = (x < 0.1) | (x > 0.9) | (y < 0.1) | (y > 0.9)
    img[frame, :3] = np.array([0.36, 0.24, 0.16]) * (1 + grain[frame, None])
    for k in (1, 2):                                   # plank seams
        seam = np.abs(y - (0.1 + k * 0.8 / 3)) < 0.006
        img[seam & ~frame, :3] *= 0.45
    edge = (np.abs(x - 0.1) < 0.006) | (np.abs(x - 0.9) < 0.006) | (np.abs(y - 0.1) < 0.006) | (np.abs(y - 0.9) < 0.006)
    img[edge, :3] *= 0.5
    for cx in (0.05, 0.95):
        for cy in (0.05, 0.95):
            img[(x - cx) ** 2 + (y - cy) ** 2 < 0.012 ** 2, :3] = (0.2, 0.2, 0.22)
    return np.clip(img, 0, 1)


def tile_noise(n, f_lo, f_hi, seed, aniso=(1.0, 1.0)):
    """Seamlessly tiling band-limited noise in [0, 1]: white noise filtered in frequency (cycles per tile in
    [f_lo, f_hi], axes scaled by aniso = (x, y) so streaks run along the stretched axis)."""
    r = np.random.default_rng(seed)
    F = np.fft.fft2(r.standard_normal((n, n)))
    fy, fx = np.meshgrid(np.fft.fftfreq(n) * n, np.fft.fftfreq(n) * n, indexing="ij")
    f = np.sqrt((fx * aniso[0]) ** 2 + (fy * aniso[1]) ** 2)
    mask = np.clip((f - f_lo) / max(f_lo, 1e-3), 0, 1) * np.exp(-(f / f_hi) ** 2)
    out = np.real(np.fft.ifft2(F * mask))
    out = (out - out.mean()) / (out.std() * 6 + 1e-9) + 0.5
    return np.clip(out, 0, 1)


def detail(n=1024):
    """Tiling detail map (linear data, review r1 P0-6), read by SHD_SnowInn_Compiled per detail class:
    R = plaster / stone mottling (low + mid frequency), G = tatami rush weave (rows of reeds with stitched cross threads),
    B = wood grain (long streaks along x + faint growth lines), A = snow swell (very low frequency)."""
    img = np.zeros((n, n, 4))
    img[..., 0] = np.clip(tile_noise(n, 2, 10, 11) * 0.7 + tile_noise(n, 12, 48, 12) * 0.3, 0, 1)
    y, x = np.mgrid[0:n, 0:n] / n
    rows = 64                                          # 1 tile = 0.8 m -> 1.25 cm reeds
    reed = 0.5 + 0.5 * np.cos(2 * np.pi * y * rows)
    reed = reed ** 0.6
    stitch = (np.abs(((x * 8) % 1) - 0.5) < 0.012).astype(float)
    jitter = tile_noise(n, 30, 160, 13, aniso=(0.15, 1.0))
    img[..., 1] = np.clip(0.35 + reed * 0.35 + (jitter - 0.5) * 0.5 - stitch * 0.35, 0, 1)
    streak = tile_noise(n, 2, 90, 14, aniso=(0.06, 1.0))
    rings = 0.5 + 0.5 * np.sin(2 * np.pi * (y * 9 + tile_noise(n, 1, 4, 15) * 1.5))
    img[..., 2] = np.clip(streak * 0.75 + rings * 0.25, 0, 1)
    img[..., 3] = tile_noise(n, 1, 5, 16)
    return img


def main():
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    save("TEX_SnowInn_Shoji", shoji())
    save("TEX_SnowInn_Flake", flake())
    save("TEX_SnowInn_Steam", steam())
    save("TEX_SnowInn_Crate", crate())
    save("TEX_SnowInn_Detail", detail())
    print("TEXTURES", OUT)


main()
