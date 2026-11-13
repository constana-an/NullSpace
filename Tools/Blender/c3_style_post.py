"""Post-processing for the round-3 chapter-3 style concepts (system python3 with numpy, scipy, PIL).

  python3 Tools/Blender/c3_style_post.py C <prefix> <out.png>   two-colour dither (Obra Dinn-like)
  python3 Tools/Blender/c3_style_post.py D <prefix> <out.png>   Song-dynasty handscroll

<prefix> is what the Blender script wrote: <prefix>_beauty.png, _nohaze.png, _normal.png, _depth.png, _id.png,
_cls.png, _albedo.png (see c3_style_passes.py). Everything here is per-pixel / small-kernel image math so it maps
onto full-screen URP passes (see the notes at each step).
"""
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage as ndi

DEPTH_SCALE = 100.0


def load(path, linear=False):
    im = Image.open(path)
    a = np.asarray(im).astype(np.float64)
    a = a / (65535.0 if a.max() > 255.5 else 255.0)
    if a.ndim == 2:
        a = a[..., None].repeat(3, -1)
    a = a[..., :3]
    if linear:  # undo the sRGB curve the Standard view transform applied
        a = np.where(a <= 0.04045, a / 12.92, ((a + 0.055) / 1.055) ** 2.4)
    return a


def hexrgb(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])


def lum(a):
    return a[..., 0] * 0.2126 + a[..., 1] * 0.7152 + a[..., 2] * 0.0722


def downsample(a, f):
    h, w = a.shape[0] // f, a.shape[1] // f
    return a[:h * f, :w * f].reshape(h, f, w, f, *a.shape[2:]).mean(axis=(1, 3))


def cls_masks(c):
    r, g, b = c[..., 0] > 0.5, c[..., 1] > 0.5, c[..., 2] > 0.5
    return {"accent": r & ~g & ~b, "solid_light": ~r & g & ~b, "solid_dark": ~r & ~g & b, "glow": r & g & ~b,
            "faint": ~r & g & b, "timber": r & ~g & b, "silk": r & g & b}


def edges(prefix, depth_rel=0.04, normal_cos=0.82, use_id=True):
    """1-pixel geometric edges from the pass images: object id change, normal crease, depth step.
    (URP: a full-screen pass over _CameraDepthTexture / _CameraNormalsTexture + an object-id or stencil target.)"""
    n = load(f"{prefix}_normal.png", linear=True) * 2 - 1
    d = load(f"{prefix}_depth.png", linear=True)[..., 0] * DEPTH_SCALE
    d = np.where(d <= 1e-4, 1e4, d)
    ids = load(f"{prefix}_id.png")
    e = np.zeros(d.shape, bool)
    for ax in (0, 1):
        dn = np.roll(d, -1, ax)
        near = np.minimum(d, dn)
        step = np.abs(d - dn) > depth_rel * near
        cosang = (n * np.roll(n, -1, ax)).sum(-1)
        crease = cosang < normal_cos
        idc = np.abs(ids - np.roll(ids, -1, ax)).sum(-1) > 0.02 if use_id else np.zeros_like(step)
        k = step | crease | idc
        # draw the line on the nearer pixel so silhouettes hug the object, not the background
        e |= k & (d <= dn)
        e |= np.roll(k & (dn < d), 1, ax)
    e[-1, :] = e[:, -1] = False
    return e, d, n


# ------------------------------------------------------------------------------------------------ C: dither

def bayer(n):
    m = np.array([[0, 2], [3, 1]])
    while m.shape[0] < n:
        m = np.block([[4 * m, 4 * m + 2], [4 * m + 3, 4 * m + 1]])
    return (m + 0.5) / m.size


def blue_noise(h, w, seed=7):
    """Cheap blue-ish noise: repeatedly high-passed white noise, rank-equalised to uniform [0, 1).
    (URP: a pre-baked 64x64 or 128x128 blue-noise texture tiled in screen space.)"""
    rng = np.random.default_rng(seed)
    a = rng.random((h, w))
    for _ in range(4):
        a = a - ndi.gaussian_filter(a, 1.2, mode="wrap")
        a = (a.argsort(axis=None).argsort().reshape(h, w) + 0.5) / a.size
    return a


def pool_any(m, f):
    return downsample(m.astype(float), f) > 0.0


BEAM_FULL = 0.12  # beam-pass luminance that dithers to solid paper


def post_C(prefix, out, low=(360, 640)):
    paper, ink, red = hexrgb("#E8E2D0"), hexrgb("#1C1B22"), hexrgb("#C8322B")
    base_rgb = load(f"{prefix}_nohaze.png")
    f = base_rgb.shape[0] // low[0]
    base = lum(downsample(base_rgb, f))
    beam = lum(downsample(load(f"{prefix}_beam.png"), f))
    h, w = base.shape
    clsf = load(f"{prefix}_cls.png")
    cls = {k: downsample(v.astype(float), f) for k, v in cls_masks(clsf).items()}
    e_hi, d_hi, _ = edges(prefix)
    e = downsample(e_hi.astype(float), f) >= 0.25
    sky = downsample((d_hi > 9e3).astype(float), f) > 0.5

    # tone: push most surfaces towards solid fills, keep a narrow dithered mid band
    t = np.clip((base - 0.05) / (0.45 - 0.05), 0, 1)
    t = t * t * (3 - 2 * t)
    bn = blue_noise(h, w)
    by = np.tile(bayer(8), (h // 8 + 1, w // 8 + 1))[:h, :w]
    bits = t > bn
    # the light shaft and the membrane's halo: ordered (Bayer) dither layered on top, a texture of its own
    glow = cls["glow"] > 0.5
    halo = ndi.gaussian_filter(glow.astype(float), 4.5) * 1.2
    s = np.clip(beam / BEAM_FULL, 0, 1) ** 0.9
    bits |= np.maximum(s, halo) > by
    bits |= sky | glow
    sl, sd = cls["solid_light"] > 0.5, cls["solid_dark"] > 0.3
    bits |= sl
    bits &= ~sd

    img = np.where(bits[..., None], paper, ink)
    acc = cls["accent"] > 0.5
    acc_bits = np.clip(t * 3.0 + 0.85, 0, 1) > bn
    img[acc] = np.where(acc_bits[acc][..., None], red, ink)

    # inverted outlines: ink where the surroundings read light, paper where they read dark
    local = ndi.uniform_filter(bits.astype(float), 3)
    solid = ndi.binary_erosion(sl | sd | glow, iterations=1)
    line = e & ~sky & ~solid
    line_col = np.where((local > 0.5)[..., None], ink, paper)
    line_col[acc] = ink
    img[line] = line_col[line]

    big = np.repeat(np.repeat(img, 1920 // w, 0), 1920 // w, 1)
    Image.fromarray((np.clip(big, 0, 1) * 255 + 0.5).astype(np.uint8)).save(out)


# ------------------------------------------------------------------------------------------------ D: Song handscroll

def fbm(h, w, seed, scales=(64, 24, 8), weights=(0.6, 0.3, 0.1)):
    """Smooth value noise in [0, 1] (URP: a tiled noise texture)."""
    rng = np.random.default_rng(seed)
    out = np.zeros((h, w))
    for sc, wt in zip(scales, weights):
        out += wt * ndi.gaussian_filter(rng.random((h, w)), sc / 2, mode="wrap")
    out -= out.min()
    return out / max(out.max(), 1e-6)


def silk(h, w):
    """Aged silk: warm beige, weave (thread-wise jitter), large tea stains, darker worn edges.
    (URP: one tiling silk texture + a screen-space stain/vignette texture.)"""
    rng = np.random.default_rng(3)
    base = hexrgb("#D2BE94")
    rows = ndi.gaussian_filter1d(rng.normal(0, 1, h), 0.6)[:, None]
    cols = ndi.gaussian_filter1d(rng.normal(0, 1, w), 0.6)[None, :]
    weave = 0.012 * rows + 0.008 * cols + 0.01 * rng.normal(0, 1, (h, w))
    stain = fbm(h, w, 5, (300, 120, 40), (0.5, 0.35, 0.15))
    yy, xx = np.mgrid[0:h, 0:w]
    edge = np.minimum(np.minimum(xx, w - 1 - xx) / w, np.minimum(yy, h - 1 - yy) / h)
    vign = np.clip(edge / 0.12, 0, 1) ** 0.5
    tone = 1 + 1.4 * weave - 0.1 * (stain - 0.5) - 0.12 * (1 - vign)
    img = base[None, None, :] * tone[..., None]
    img[..., 2] -= 0.025 * (stain - 0.5)  # stains read slightly yellower
    return np.clip(img, 0, 1)


def soft_levels(x, n):
    """Posterise into n wash levels with soft (wet) transitions."""
    y = x * n
    f = y - np.floor(y)
    f = np.clip((f - 0.35) / 0.3, 0, 1)
    return (np.floor(y) + f * f * (3 - 2 * f)) / n


def brush_lines(e, weight, seed):
    """Variable-width brush line coverage from 1-pixel edges: width wanders along the stroke, dry-brush breaks.
    (URP: edge pass + a jump-flood / small dilation pass, width from a noise texture.)"""
    h, w = e.shape
    dist = ndi.distance_transform_edt(~e)
    wn = fbm(h, w, seed, (90, 30, 10), (0.55, 0.3, 0.15))
    width = (0.35 + 1.7 * wn ** 1.3) * weight
    cov = np.clip(width - dist + 0.5, 0, 1)
    dry = fbm(h, w, seed + 1, (6, 3, 1.5), (0.5, 0.3, 0.2))
    cov *= np.clip(1.25 - 1.1 * np.clip((dry - 0.62) / 0.2, 0, 1), 0, 1)
    return ndi.gaussian_filter(cov, 0.6)


def post_D(prefix, out):
    ink = hexrgb("#221E1B")
    verm = hexrgb("#B8312A")
    beauty = load(f"{prefix}_beauty.png")
    alb = load(f"{prefix}_albedo.png")
    h, w = alb.shape[:2]
    if beauty.shape[0] != h:
        beauty = np.asarray(Image.fromarray((beauty * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)) / 255.0
        light = np.asarray(Image.open(f"{prefix}_light.png").convert("RGB").resize((w, h), Image.BICUBIC)) / 255.0
    else:
        light = load(f"{prefix}_light.png")
    cls = cls_masks(load(f"{prefix}_cls.png"))
    e, d, n = edges(prefix, depth_rel=0.06, normal_cos=0.7)
    sky = d > 9e3
    far = np.clip((d - 18) / 140, 0, 1)
    far[sky] = 1

    paper = silk(h, w)
    grain = fbm(h, w, 21, (3, 1.5, 0.8), (0.5, 0.3, 0.2)) - 0.5  # pigment granulation

    # 1) ink wash value: shading x albedo, posterised into wet washes with darkened edges (pigment pooling)
    shade = lum(beauty)
    shade = shade / np.percentile(shade[~sky], 97)
    dens = np.clip(1.0 - shade, 0, 1) ** 1.15
    dens = soft_levels(dens, 4)
    dens = ndi.gaussian_filter(dens, 1.2)
    pool = np.clip(dens - ndi.gaussian_filter(dens, 5), 0, None)
    dens = np.clip(dens * 0.8 + pool * 2.2 + grain * 0.06, 0, 1)

    # 2) mineral pigments: saturated blue/green albedo (mountains, painted screen, scroll) keep their colour
    a_l = lum(alb)
    mx, mn = alb.max(-1), alb.min(-1)
    sat = (mx - mn) / np.maximum(mx, 1e-4)
    bluegreen = (np.maximum(alb[..., 1], alb[..., 2]) > alb[..., 0] + 0.04) & (sat > 0.2)
    pig_w = np.clip((sat - 0.15) / 0.25, 0, 1) * bluegreen
    pig_w = ndi.gaussian_filter(pig_w.astype(float), 1.0)
    # ochre foothills (赭石) are allowed as the warm partner of the blue-green, but kept pale
    ochre = (alb[..., 0] > alb[..., 2] + 0.12) & (sat > 0.25) & (far > 0.02) & ~cls["accent"] & ~cls["solid_dark"] & ~cls["solid_light"]
    oc_w = ndi.gaussian_filter(ochre.astype(float), 1.0) * 0.55

    # ink = shading wash + the object's own value (dark timber is a darker wash); always neutral grey ink
    tone = soft_levels(np.clip((0.82 - a_l) / 0.75, 0, 1), 3)
    bloom = fbm(h, w, 13, (220, 70, 18), (0.5, 0.35, 0.15))  # uneven wet washes (水渍)
    k = np.clip((dens * 0.75 + tone * 0.55) * (0.72 + 0.56 * bloom) + grain * 0.04, 0, 0.92)[..., None]
    img = paper * (1 - k) + hexrgb("#3E3B37") * k  # washes go to neutral ink grey, not darker silk
    glaze = np.clip(alb * (1.05 + 0.25 * grain[..., None]), 0, 1)
    img = img * (1 - pig_w[..., None]) + (paper * glaze * (1.12 - 0.35 * dens[..., None])) * pig_w[..., None]
    img = img * (1 - oc_w[..., None]) + paper * np.clip(alb * 1.15, 0, 1) * oc_w[..., None]

    # 3) depth: distant mountains dissolve into silk; bands of mist (留白) cross them
    yy = np.mgrid[0:h, 0:w][0] / h
    mistn = fbm(h, w, 33, (160, 60, 20), (0.6, 0.3, 0.1))
    band = 0.5 + 0.5 * np.sin(yy * 38 + mistn * 7)
    mist = np.clip(far * 1.15 + (band > 0.82) * far * 1.5 - 0.05, 0, 1) * 0.92
    mist = ndi.gaussian_filter(mist, 6)
    img = img * (1 - mist[..., None]) + paper * mist[..., None]
    img[sky] = paper[sky]

    # 4) vermilion: frame, seal, sensor ring (mineral red with granulation, darker at the edges)
    acc = ndi.gaussian_filter(cls["accent"].astype(float), 0.7)
    acc_edge = np.clip(acc - ndi.gaussian_filter(acc, 3), 0, 1)
    vcol = verm[None, None, :] * (1 + 0.18 * grain[..., None]) * (1 - 0.35 * acc_edge[..., None]) * (0.75 + 0.25 * shade[..., None].clip(0, 1))
    img = img * (1 - acc[..., None]) + vcol * acc[..., None]
    sil = ndi.gaussian_filter(cls["silk"].astype(float), 0.6)
    img = img * (1 - sil[..., None]) + paper * 1.04 * sil[..., None]

    # 5) plaques: dark indigo-ink ground, pale characters (undithered, high contrast)
    pd = ndi.gaussian_filter(cls["solid_dark"].astype(float), 0.6)
    img = img * (1 - pd[..., None]) + hexrgb("#2A2D33") * (1 + 0.08 * grain[..., None]) * pd[..., None]
    pl = ndi.gaussian_filter(cls["solid_light"].astype(float), 0.5)
    img = img * (1 - pl[..., None]) + hexrgb("#E8D9AE") * pl[..., None]

    # 6) the band of sun: where it lands and where it crosses the air, the silk is lit (pale gold, 泥金 flecks)
    lit = lum(light)
    lit[far > 0.05] = 0
    lit = np.clip(lit / max(np.percentile(lit, 99.6), 1e-3), 0, 1)
    lit = ndi.gaussian_filter(lit, 2.0)
    gold = hexrgb("#F6E7BC")
    img = img * (1 - 0.75 * lit[..., None]) + gold * 0.75 * lit[..., None] * (1.04 + 0.04 * grain[..., None])
    rng = np.random.default_rng(8)
    fleck = (rng.random((h, w)) > 0.9985) & (lit > 0.35)
    fleck = ndi.binary_dilation(fleck, iterations=1)
    img[fleck] = img[fleck] * 0.6 + hexrgb("#C9A24A") * 0.4

    # 7) the connected door: blank luminous silk with a soft halo
    glow = cls["glow"].astype(float)
    halo = np.clip(ndi.gaussian_filter(glow, 28) * 1.6, 0, 1)
    img = img * (1 - 0.65 * halo[..., None]) + hexrgb("#FBF3DE") * 0.65 * halo[..., None]
    gm = ndi.gaussian_filter(glow, 1.5)
    img = img * (1 - gm[..., None]) + hexrgb("#FFF8E8") * gm[..., None]

    # 8) brush lines: ink, heavier on timber, lighter and thinner into the distance, none inside solid fills
    weight = 1.0 + 0.6 * ndi.grey_dilation(cls["timber"].astype(float), size=5)
    weight *= 1.0 - 0.6 * far
    e2 = e & ~ndi.binary_erosion(cls["glow"] | cls["solid_dark"] | cls["solid_light"], iterations=2)
    cov = brush_lines(e2, weight, 41)
    faint = ndi.grey_dilation(cls["faint"].astype(float), size=3)
    dark = (0.85 - 0.55 * far) * (1 - 0.6 * pig_w) * (1 - 0.72 * faint)
    img = img * (1 - (cov * dark)[..., None]) + ink * (cov * dark)[..., None]

    # 9) bleed + a final pass of silk texture on top
    img = ndi.gaussian_filter(img, (0.7, 0.7, 0))
    img *= (silk(h, w) / hexrgb("#D2BE94")).mean(-1, keepdims=True) * 0.5 + 0.5
    img = seals(np.clip(img, 0, 1))
    img = mounting(img)
    Image.fromarray((np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8)).save(out)


def mounting(img):
    """Handscroll mounting: pale blue-grey damask bands top and bottom (天头 / 地头 strips), thin ink rules at the
    silk edge. (In game: a HUD frame, or dropped for gameplay.)"""
    h, w = img.shape[:2]
    bh = int(h * 0.035)
    yy, xx = np.mgrid[0:bh, 0:w]
    damask = 0.5 + 0.5 * np.sin(xx * 0.21) * np.sin(yy * 0.42 + np.sin(xx * 0.05) * 2)
    band = hexrgb("#A9B2A8")[None, None, :] * (0.94 + 0.06 * damask[..., None])
    for y0 in (0, h - bh):
        img[y0:y0 + bh] = band
    for y in (bh, h - bh - 2):
        img[y:y + 2] = img[y:y + 2] * 0.35 + hexrgb("#2A2520") * 0.65
    return img


def seals(img):
    """A collector's seal (虚室生白, "an empty room grows bright") stamped in the lower-left corner."""
    h, w = img.shape[:2]
    s = int(h * 0.105)
    im = Image.new("L", (s, s), 0)
    dr = ImageDraw.Draw(im)
    try:
        font = ImageFont.truetype("/System/Library/Fonts/Songti.ttc", int(s * 0.44), index=0)
    except Exception:
        font = ImageFont.truetype("/Library/Fonts/Arial Unicode.ttf", int(s * 0.4))
    dr.rectangle([0, 0, s - 1, s - 1], fill=255)
    for i, ch in enumerate("虚室生白"):
        col, row = 1 - i // 2, i % 2  # read right column top-down first
        cx, cy = int(s * (0.27 + 0.46 * col)), int(s * (0.27 + 0.46 * row))
        dr.text((cx, cy), ch, fill=0, font=font, anchor="mm")
    m = np.asarray(im, float) / 255
    rng = np.random.default_rng(2)
    wear = ndi.gaussian_filter(rng.random((s, s)), 1.2)
    m *= np.clip((wear - 0.3) / 0.1, 0, 1)
    x0, y0 = int(w * 0.035), h - s - int(h * 0.075)
    patch = img[y0:y0 + s, x0:x0 + s]
    patch[:] = patch * (1 - 0.85 * m[..., None]) + hexrgb("#B8312A") * 0.85 * m[..., None]
    return img


if __name__ == "__main__":
    style, prefix, out = sys.argv[1], sys.argv[2], sys.argv[3]
    {"C": post_C, "D": post_D}[style](prefix, out)
