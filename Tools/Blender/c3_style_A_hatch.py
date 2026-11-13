"""Post-process for style A (Piranesi etching): turns the Blender passes written by c3_style_A_piranesi.py into a
copper-plate etching.  Run with system python3 (numpy, scipy, PIL):

    python3 Tools/Blender/c3_style_A_hatch.py <passdir> <shot> <out.png> [caption]

Technique (each step maps onto a URP full-screen pass reading depth / normals / an id buffer):
  * tone = beauty luminance (Cycles: sun shaft in haze, bounce light);
  * hatching in WORLD space: line families follow the surfaces (horizontal courses on walls, lines across the floor,
    then the perpendicular family, then two diagonals), added one family at a time as the tone darkens;
    line spacing is chosen per pixel from the screen-space derivative of the world coordinate and blended between two
    octaves (a "tonal art map" LOD), so lines stay ~4.5 px apart at any distance and never alias;
  * masonry joints drawn in world space on class-0 surfaces; outlines from depth / normal / object-id edges;
  * paper ground, sepia-black ink with bite variation, plate mark and an engraved caption;
  * one Signal Red (#C8322B) accent: class 1 hatched over a red wash, class 4 a glowing red.
"""
import json
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage as ndi

PASSDIR, SHOT, OUT = sys.argv[1], int(sys.argv[2]), sys.argv[3]
CAPTION = sys.argv[4] if len(sys.argv) > 4 else ""
pre = os.path.join(PASSDIR, f"A{SHOT}_")
rng = np.random.default_rng(7)

PAPER = np.array([0.937, 0.905, 0.835])
INK = np.array([0.105, 0.078, 0.060])
RED = np.array([0xC8, 0x32, 0x2B]) / 255.0
SPACING_PX = 9.0        # line period at 2x resolution (= 4.5 px in the final image)


def smooth_noise(shape, sigma, amp=1.0):
    n = rng.standard_normal((shape[0] // 4 + 1, shape[1] // 4 + 1)).astype(np.float32)
    n = ndi.gaussian_filter(n, sigma / 4)
    n /= n.std() + 1e-6
    n = ndi.zoom(n, 4, order=1)[:shape[0], :shape[1]]
    return n * amp


cam = json.load(open(pre + "cam.json"))
pos = np.load(pre + "pos.npy")
nrm = np.load(pre + "nrm.npy")
ids = np.load(pre + "id.npy")
beauty = np.load(pre + "beauty.npy")
nohaze = np.load(pre + "nohaze.npy")
sunhaze = np.load(pre + "sunhaze.npy")
H2, W2 = pos.shape[:2]

P = (pos * 2.0 - 1.0) * cam["pos_r"] + np.array(cam["pos_c"])
N = nrm * 2.0 - 1.0
nlen = np.linalg.norm(N, axis=2)
bg = nlen < 0.5
N /= np.maximum(nlen, 1e-6)[..., None]
cls = np.rint(ids[..., 0] * 10).astype(int)
obj = np.rint(ids[..., 1] * 4095).astype(int)
camp = np.array(cam["loc"])
depth = np.linalg.norm(P - camp, axis=2)
pix_angle = (cam["sensor"] / cam["lens"]) / W2           # world metres per pixel per metre of distance

# ---- tone from the beauty (upsampled to 2x)
lum = beauty[..., 0] * 0.2126 + beauty[..., 1] * 0.7152 + beauty[..., 2] * 0.0722
lum = np.asarray(Image.fromarray((lum * 65535).astype(np.uint16).astype(np.int32)).resize((W2, H2), Image.BILINEAR),
                 dtype=np.float32) / 65535.0
# local contrast (etchers exaggerate the light / dark masses) then a tone curve
lum = ndi.gaussian_filter(lum, 1.5)
hi = np.percentile(lum, 97.0)
lum = np.clip(lum / hi, 0, 1)
base = ndi.gaussian_filter(lum, 40)
lum = np.clip(lum + 0.35 * (lum - base), 0, 1)
tone = np.clip((0.95 - lum) / 0.85, 0, 1) ** 1.6      # darkness 0..1 (paper white from 0.95)

# ---- world-space coordinates for the line families
ax = np.argmax(np.abs(N), axis=2)
X, Y, Z = P[..., 0], P[..., 1], P[..., 2]
c1 = np.where(ax == 2, Y, Z)                         # walls: horizontal courses; floors: lines across
c2 = np.where(ax == 0, Y, X)                         # walls facing x: along y; others: along x
c2 = np.where(ax == 2, X, c2)
c3 = (c1 + c2) * 0.7071
c4 = (c1 - c2) * 0.7071

edge_obj = np.zeros((H2, W2), bool)
for sh in ((0, 1), (1, 0)):
    o2 = np.roll(obj, sh, axis=(0, 1))
    d2 = np.roll(depth, sh, axis=(0, 1))
    n2 = np.roll(N, sh, axis=(0, 1))
    edge_obj |= (o2 != obj) | (np.abs(d2 - depth) > 0.02 * depth) | ((n2 * N).sum(2) < 0.8)
edge_obj[:, 0] = edge_obj[0, :] = True
est = depth * pix_angle


def grad_mag(c):
    gy, gx = np.gradient(c)
    g = np.hypot(gx, gy)
    g = np.where(edge_obj | ndi.binary_dilation(edge_obj, iterations=1), est, g)
    return np.clip(g, est * 0.15, est * 8.0)


wob = smooth_noise((H2, W2), 30, 1.0)
wob2 = smooth_noise((H2, W2), 6, 1.0)


def family(c, width, seed_shift=0.0):
    """Coverage of one line family with fractional width `width` (0..1 of the period)."""
    g = grad_mag(c)
    want = SPACING_PX * g
    k = np.log2(np.maximum(want, 1e-5) / 0.004)
    k0 = np.floor(k)
    t = k - k0
    cov = np.zeros_like(c)
    for kk, wgt in ((k0, 1 - t), (k0 + 1, t)):
        sp = 0.004 * 2.0 ** kk
        cc_ = c / sp + seed_shift + 0.18 * wob + 0.05 * wob2
        dist = np.abs(cc_ - np.round(cc_)) * sp / g                 # px to nearest line centre
        half = 0.5 * width * sp / g
        cov += wgt * np.clip(half - dist + 0.6, 0, 1) * (width > 0.02)
    return cov


def ramp(x, a, b):
    return np.clip((x - a) / (b - a), 0, 1)


w1 = ramp(tone, 0.08, 0.55) * 0.68
w2 = ramp(tone, 0.45, 0.80) * 0.38
w3 = ramp(tone, 0.72, 0.95) * 0.32
w4 = ramp(tone, 0.92, 1.00) * 0.25
ink = 1 - (1 - family(c1, w1)) * (1 - family(c2, w2, 0.37)) * (1 - family(c3, w3, 0.21)) * (1 - family(c4, w4, 0.63))

# ---- the light shaft: where the haze adds light, the plate is wiped clean
air = np.clip(sunhaze - nohaze, 0, None).mean(2)
air = np.asarray(Image.fromarray(air.astype(np.float32)).resize((W2, H2), Image.BILINEAR), np.float32)
air = ndi.gaussian_filter(air, 2.0)
shaft = np.clip((air - 0.03) / (np.percentile(air, 99.7) * 0.7 - 0.03 + 1e-6), 0, 1)
shaft = shaft * shaft * (3 - 2 * shaft)
shaft = np.clip((shaft - 0.15) / 0.35, 0, 1)                # crisp beam edges, like a wiped plate
ink *= 1 - np.where(cls == 5, 0.35, 0.8) * shaft          # wood / iron stay dark inside the beam
# engraved light: fine ruled lines inside the shaft, converging on the sun direction's vanishing point
R = np.array(cam["rot"])
dcam = R.T @ np.array(cam["sun"])                      # camera space (x right, y up, -z forward)
f_px = cam["lens"] / cam["sensor"] * W2
vp = np.array([W2 / 2 + f_px * dcam[0] / -dcam[2], H2 / 2 - f_px * dcam[1] / -dcam[2]])
yy2, xx2 = np.mgrid[0:H2, 0:W2].astype(np.float32)
theta = np.arctan2(yy2 - vp[1], xx2 - vp[0])
rdist = np.hypot(yy2 - vp[1], xx2 - vp[0])
r_med = float(np.median(rdist[shaft > 0.3])) if (shaft > 0.3).any() else 1000.0
ang = 7.0 / r_med                                      # angular period: ~7 px apart (2x) across the shaft
ph = theta / ang
dist_r = np.abs(ph - np.round(ph)) * ang * rdist        # px to the nearest ray line
rays = np.clip(0.6 - dist_r + 0.5, 0, 1) * 0.5
ink = np.maximum(ink, rays * np.clip(shaft * 2.2, 0, 1) * (1 - shaft ** 3))

# ---- masonry joints (class 0): courses 0.6 m, blocks 1.2 m staggered; flagstones on floors
course, block = 0.9, 1.8
v = np.where(ax == 2, Y, Z)
u = c2
row = np.floor(v / course)
gv, gu = grad_mag(v), grad_mag(u)
dv = np.abs(v / course - np.round(v / course)) * course / gv
uu = u + (row % 2) * block / 2
du = np.abs(uu / block - np.round(uu / block)) * block / gu
jw = 1.25
joint = np.maximum(np.clip(jw - dv + 0.5, 0, 1), np.clip(jw - du + 0.5, 0, 1))
joint *= np.clip((course / gv - 7) / 10, 0, 1) * 0.9               # fade where courses get tiny
joint *= (cls == 0)
ink = np.maximum(ink, joint)

# ---- outlines
edge = np.zeros((H2, W2), bool)
for sh in ((0, 1), (1, 0), (1, 1), (1, -1)):
    o2 = np.roll(obj, sh, axis=(0, 1))
    d2 = np.roll(depth, sh, axis=(0, 1))
    n2 = np.roll(N, sh, axis=(0, 1))
    edge |= (np.abs(d2 - depth) > 0.03 * np.minimum(depth, d2)) | ((n2 * N).sum(2) < 0.6)
    edge |= (o2 != obj) & ((cls == 2) | (np.roll(cls, sh, axis=(0, 1)) == 2) | (cls == 1) | (cls == 3))
edge_w = ndi.binary_dilation(edge, iterations=1)
outline = ndi.gaussian_filter(edge_w.astype(np.float32), 0.7)
outline = np.clip(outline * 1.6, 0, 1) * np.clip(1.2 - ramp(est, 0.004, 0.03), 0.35, 1)
ink = np.maximum(ink, outline)

# ---- classes
ink = np.where(cls == 3, np.maximum(outline * 0.9, 0), ink)            # paper / glow: no hatching
ink = np.where(cls == 2, 1.0, ink)                                     # letters: solid ink
ink = np.where(cls == 4, 0.0, ink)
ink = np.where(bg, 0.0, ink)

# bite variation: lines are not uniformly black
bite = 0.82 + 0.18 * np.clip(smooth_noise((H2, W2), 3, 0.5) + 0.5, 0, 1)
ink = np.clip(ink * bite, 0, 1)

# ---- compose on paper
fiber = smooth_noise((H2, W2), 1.2, 0.012) + smooth_noise((H2, W2), 25, 0.02)
ground = PAPER[None, None, :] * (1 + fiber[..., None])
glow = ndi.gaussian_filter(np.clip(lum - 0.85, 0, 1) * (cls == 3), 18) * 0.0
red_mask = ndi.gaussian_filter((cls == 1).astype(np.float32), 0.8)
ground = ground * (1 - red_mask[..., None] * 0.85) + (RED * 1.05)[None, None, :] * red_mask[..., None] * 0.85
eye = (cls == 4).astype(np.float32)
halo = np.clip(ndi.gaussian_filter(eye, 14) * 3.0, 0, 0.8)
ground = ground * (1 - halo[..., None]) + RED[None, None, :] * halo[..., None]
ground = np.where(eye[..., None] > 0.5, np.array([0.98, 0.42, 0.33])[None, None, :], ground)
film = ndi.gaussian_filter((cls == 3).astype(np.float32) * (lum > 0.97), 1.0)
halo_f = np.clip(ndi.gaussian_filter((cls == 3).astype(np.float32) * (lum > 0.97), 30) * 1.4, 0, 0.6)
ink = np.where(cls == 2, ink, ink * (1 - halo_f))
ground = ground * (1 - film[..., None]) + np.array([1.0, 0.99, 0.955])[None, None, :] * film[..., None]
ink_col = np.where(red_mask[..., None] > 0.5, (INK * 0.6 + RED * 0.25)[None, None, :], INK[None, None, :])
img = ground * (1 - ink[..., None]) + ink_col * ink[..., None]

# ---- down to 1x, plate mark, margins, caption
im = Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).resize((W2 // 2, H2 // 2), Image.LANCZOS)
W, H = im.size
mx, mt, mb = 34, 28, 58
plate = im.resize((W - 2 * mx, H - mt - mb), Image.LANCZOS)
page = np.ones((H, W, 3), np.float32) * (PAPER * 1.025)[None, None, :]
page *= 1 + smooth_noise((H, W), 1.0, 0.01)[..., None]
pa = np.asarray(plate, np.float32) / 255.0
# plate tone: a faint film of ink left by wiping, heavier toward the edges
yy, xx = np.mgrid[0:pa.shape[0], 0:pa.shape[1]]
vig = ((xx / pa.shape[1] - 0.5) ** 2 + (yy / pa.shape[0] - 0.5) ** 2) * 2
pa *= (1 - 0.06 - 0.10 * vig)[..., None]
page[mt:mt + pa.shape[0], mx:mx + pa.shape[1]] = pa
# plate mark (the bevelled edge pressed into the paper)
for d, a in ((0, 0.55), (1, 0.35), (2, 0.15)):
    page[mt - 6 - d, mx - 6:W - mx + 6] *= 1 - a * 0.5
    page[mt + pa.shape[0] + 5 + d, mx - 6:W - mx + 6] *= 1 - a * 0.6
    page[mt - 6:mt + pa.shape[0] + 6, mx - 6 - d] *= 1 - a * 0.5
    page[mt - 6:mt + pa.shape[0] + 6, W - mx + 5 + d] *= 1 - a * 0.6
out = Image.fromarray((np.clip(page, 0, 1) * 255).astype(np.uint8))
if CAPTION:
    dr = ImageDraw.Draw(out)
    f = ImageFont.truetype("/System/Library/Fonts/Supplemental/BigCaslon.ttf", 22)
    col = tuple(int(c * 255) for c in INK)
    dr.text((mx + 4, H - mb + 16), CAPTION, font=f, fill=col)
    dr.text((W - mx - 4, H - mb + 16), "Null Space  inv. et sculp.", font=f, fill=col, anchor="ra")
out.save(OUT)
print("wrote", OUT)
