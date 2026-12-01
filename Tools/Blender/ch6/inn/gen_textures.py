"""SnowInn_v1 shared textures (made here, in Blender, then imported): shoji paper for the door membranes (a 2.2 m
square: 6 x 5 kumiko cells and a frame), a snow flake and a steam puff for the Unity particles.

  Blender -b --factory-startup -P Tools/Blender/ch6/inn/gen_textures.py
Output: Assets/_Project/Art/Textures/SnowInn/TEX_SnowInn_{Shoji,Flake,Steam}.png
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
    y, x = (np.mgrid[0:n, 0:n] + 0.5) / n * 2 - 1
    r = np.sqrt(x * x + y * y)
    a = np.clip(1 - r, 0, 1) ** 2.2 * (0.65 + 0.35 * smooth_noise(n, 12, 3))
    img = np.ones((n, n, 4))
    img[..., 3] = np.clip(a, 0, 1)
    return img


def main():
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    save("TEX_SnowInn_Shoji", shoji())
    save("TEX_SnowInn_Flake", flake())
    save("TEX_SnowInn_Steam", steam())
    print("TEXTURES", OUT)


main()
