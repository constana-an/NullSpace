"""把 render_dome_boxes.py 的底稿融进穹顶原画：油画笔触、做旧、调色、边缘过渡。

python3 paint_dome.py <原画.png> <底稿.png> <out.png>
原画 1536 见方，画芯（原来的空白放射纹）圆心 (770, 765)、白金圈内缘约 330 px；成品 2048 见方。
"""
import sys

import numpy as np
from PIL import Image, ImageFilter

source, plate, out = sys.argv[1:4]
SIZE, K = 2048, 2048 / 1536
CX, CY, R = 770 * K, 764 * K, 326 * K


def kuwahara(a, r):
    """四象限最小方差滤波：保边、出笔触。"""
    pad = np.pad(a, ((r, r), (r, r), (0, 0)), mode="edge")
    lum = pad.mean(2)

    def integral(x):
        return np.pad(x.cumsum(0).cumsum(1), ((1, 0), (1, 0)))
    n, m = (r + 1) ** 2, a.shape[:2]
    si, sq = integral(lum), integral(lum ** 2)
    sc = [integral(pad[:, :, c]) for c in range(3)]

    def block(s, dy, dx):
        y, x = np.mgrid[:m[0], :m[1]]
        y0, x0 = y + dy, x + dx
        return s[y0 + r + 1, x0 + r + 1] - s[y0, x0 + r + 1] - s[y0 + r + 1, x0] + s[y0, x0]
    best, result = None, None
    for dy in (0, r):
        for dx in (0, r):
            mean = block(si, dy, dx) / n
            var = block(sq, dy, dx) / n - mean ** 2
            col = np.stack([block(s, dy, dx) / n for s in sc], 2)
            if best is None:
                best, result = var, col
            else:
                w = var < best
                result[w] = col[w]
                best = np.minimum(best, var)
    return result


base = np.asarray(Image.open(source).convert("RGB").resize((SIZE, SIZE), Image.LANCZOS), dtype=np.float64) / 255
d = int(round(2 * R))
over = np.asarray(Image.open(plate).convert("RGBA").resize((d, d), Image.LANCZOS), dtype=np.float64) / 255
art = over[:, :, :3]
art = .60 * kuwahara(art, 2) + .40 * art
# 与原画同一套色：压高光，金色偏橙褐，暗部偏靛
lum = art.mean(2, keepdims=True)
art = np.clip(art, 0, 1) ** 1.12 * np.array([.93, .80, .74]) + (1 - lum) ** 3 * np.array([.012, .020, .052])
rng = np.random.default_rng(1313)
noise = np.asarray(Image.fromarray((rng.random((d, d)) * 255).astype("uint8")).filter(ImageFilter.GaussianBlur(1.1)), dtype=np.float64) / 255 - .5
cloud = np.asarray(Image.fromarray((rng.random((18, 18)) * 255).astype("uint8")).resize((d, d), Image.BICUBIC), dtype=np.float64) / 255 - .5
art = np.clip(art * (1 + .40 * noise[:, :, None] + .55 * cloud[:, :, None]), 0, 1)
y, x = np.mgrid[:d, :d]
r = np.hypot(x - d / 2 + .5, y - d / 2 + .5) / (d / 2)
alpha = np.clip((.985 - r) / .022, 0, 1) * over[:, :, 3]
x0, y0 = int(round(CX - d / 2)), int(round(CY - d / 2))
win = base[y0:y0 + d, x0:x0 + d]
base[y0:y0 + d, x0:x0 + d] = win * (1 - alpha[:, :, None]) + art * alpha[:, :, None]
Image.fromarray((np.clip(base, 0, 1) * 255 + .5).astype("uint8")).save(out, optimize=True)
