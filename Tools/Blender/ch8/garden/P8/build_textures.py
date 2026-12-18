"""Ch8 借景 P8 material pass: turn CC0 Poly Haven scans into the garden's tone textures.

Run from the repo root:  python3 Tools/Blender/ch8/garden/P8/build_textures.py  [cliff | bronze  = only that map]
Sources: Tools/Blender/third_party/polyhaven_c8/<set>/ (CC0, see Documentation/ThirdPartyLicenses/README.md).

Each tone keeps the chapter's mean colour (measured from the P2-era texture it replaces, recorded below so the
script stays reproducible after those files are overwritten) and takes its detail, wear and seams from the scan:
  out = target_mean + contrast * lerp(grey(dev), dev, chroma),  dev = scan - scan_mean
AO is multiplied in (no occlusion slot on the URP Lit tone materials). Smoothness = 1 - roughness, re-centred on
the old mean so wet/dry balance of the lighting stays where the chapter tuned it.
"""
import os
import numpy as np
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), *[".."] * 5))
SRC = os.path.join(ROOT, "Tools/Blender/third_party/polyhaven_c8")
DST = os.path.join(ROOT, "Assets/_Project/Art/GardenM2")

# tone file prefix -> (scan set, target mean sRGB, contrast, chroma, AO strength, target mean smoothness 0..1)
TONES = {
    "paver":   ("stone_pavers",           (0.474, 0.503, 0.475), 0.95, 0.30, 0.65, 151 / 255),
    "masonry": ("japanese_stone_wall",    (0.479, 0.507, 0.479), 0.95, 0.30, 0.70, 120 / 255),
    "stoneB":  ("granite_tile_04",        (0.464, 0.500, 0.475), 0.85, 0.30, 0.55, 135 / 255),
    "wall":    ("worn_mossy_plasterwall", (0.895, 0.882, 0.808), 0.60, 0.25, 0.45, 46 / 255),
}
SIZE = 2048


def load(path, mode="RGB"):
    return np.asarray(Image.open(path).convert(mode).resize((SIZE, SIZE), Image.LANCZOS)).astype(np.float64) / 255


def build(prefix, spec):
    scan, mean, contrast, chroma, ao_k, smooth = spec
    base = os.path.join(SRC, scan, scan)
    diff = load(base + "_diff_2k.jpg")
    ao = load(base + "_ao_2k.jpg", "L")[..., None]
    rough = load(base + "_rough_2k.jpg", "L")
    dev = diff - diff.reshape(-1, 3).mean(0)
    grey = dev.mean(-1, keepdims=True)
    colour = np.asarray(mean) + contrast * (grey + chroma * (dev - grey))
    colour *= 1 - ao_k * (1 - ao)
    Image.fromarray((np.clip(colour, 0, 1) * 255 + .5).astype(np.uint8), "RGB").save(os.path.join(DST, prefix + "_BC.png"))

    gloss = 1 - rough
    gloss = np.clip(smooth + (gloss - gloss.mean()), 0, 1)
    ms = np.zeros((SIZE, SIZE, 4), np.uint8)
    ms[..., 3] = (gloss * 255 + .5).astype(np.uint8)
    Image.fromarray(ms, "RGBA").save(os.path.join(DST, prefix + "_MS.png"))

    normal = Image.open(base + "_nor_gl_2k.jpg").convert("RGB").resize((SIZE, SIZE), Image.LANCZOS)
    normal.save(os.path.join(DST, prefix + "_N.png"))
    print(f"{prefix}: {scan} -> mean {colour.reshape(-1, 3).mean(0).round(3)} gloss {gloss.mean():.2f}")


# ---- Bluestone slabs (青石板): the scan alone tiles as 0.5 m squares, far too small for a garden floor. ----
# One texture covers SLAB_SPAN metres (material tiling = 1.786 / SLAB_SPAN). Rows of equal width keep it tileable;
# slab lengths are random per row and each slab samples the rock scan with its own offset, so no two read alike.
SLAB_SPAN = 3.572
PX_M = SIZE / SLAB_SPAN


def tile_noise(rng, scale_m, size=SIZE):
    """Tileable smooth noise (gaussian-filtered white noise, done in frequency space), zero mean, unit std."""
    f = np.fft.fftfreq(size)
    k2 = f[None, :] ** 2 + f[:, None] ** 2
    sigma = scale_m * PX_M / size
    spec = np.fft.fft2(rng.standard_normal((size, size))) * np.exp(-2 * (np.pi * sigma) ** 2 * k2 * size * size / 4)
    n = np.real(np.fft.ifft2(spec))
    return (n - n.mean()) / (n.std() + 1e-9)


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def slabs(prefix, mean, rows, length_m, seed, gloss_mean, wet):
    rng = np.random.default_rng(seed)
    rock = os.path.join(SRC, "rock_surface", "rock_surface")
    # rock scan resampled to SIZE/2 so it repeats exactly twice across the texture (1.79 m per repeat)
    half = SIZE // 2
    rd = np.asarray(Image.open(rock + "_diff_2k.jpg").convert("RGB").resize((half, half), Image.LANCZOS)) / 255.
    rh = np.asarray(Image.open(rock + "_disp_2k.jpg").convert("L").resize((half, half), Image.LANCZOS)) / 255.
    rr = np.asarray(Image.open(rock + "_rough_2k.jpg").convert("L").resize((half, half), Image.LANCZOS)) / 255.

    y, x = np.mgrid[0:SIZE, 0:SIZE]
    row_h = SIZE / rows
    r = np.minimum((y / row_h).astype(int), rows - 1)
    slab_id = np.zeros((SIZE, SIZE), int)
    edge_x = np.zeros((SIZE, SIZE))
    sid = 0
    for i in range(rows):
        lens = []
        while sum(lens) < SIZE:
            lens.append(rng.uniform(*length_m) * PX_M)
        lens = np.asarray(lens) * SIZE / sum(lens)
        bounds = np.concatenate([[0], np.cumsum(lens)])
        shift = rng.uniform(0, SIZE)
        m = r == i
        xs = (x[m] - shift) % SIZE
        j = np.searchsorted(bounds, xs, side="right") - 1
        slab_id[m] = sid + j
        edge_x[m] = np.minimum(xs - bounds[j], bounds[j + 1] - xs)
        sid += len(lens)
    edge_y = np.minimum(y - r * row_h, (r + 1) * row_h - y)
    chip = tile_noise(rng, .015) * 1.6 + np.maximum(0, tile_noise(rng, .05)) * 2.5
    edge = np.minimum(edge_x, edge_y) - chip          # px to the nearest joint, ragged
    n_slab = sid
    tone = rng.normal(0, .04, n_slab)[slab_id]
    warm = rng.normal(0, .011, n_slab)[slab_id]
    ox = rng.integers(0, half, n_slab)[slab_id]
    oy = rng.integers(0, half, n_slab)[slab_id]
    tilt_x = rng.normal(0, .0009, n_slab)[slab_id]
    tilt_y = rng.normal(0, .0009, n_slab)[slab_id]
    sx, sy = (x + ox) % half, (y + oy) % half
    detail, height_r, rough_r = rd[sy, sx], rh[sy, sx], rr[sy, sx]

    joint = 1 - smooth(1.2, 3.2, edge)                  # ~4 mm open joint
    bevel = smooth(2.0, .010 * PX_M, edge)               # 1 cm arris
    wear = 1 - smooth(4, .06 * PX_M, edge)              # grime band along joints
    puddle = smooth(.55, 1.6, tile_noise(rng, .35) + .4 * tile_noise(rng, .08)) * wet

    # colour: scan detail around the chapter mean, then per-slab tone, joint grime, damp darkening
    dev = detail - detail.reshape(-1, 3).mean(0)
    grey = dev.mean(-1, keepdims=True)
    col = np.asarray(mean) + .9 * (grey + .3 * (dev - grey))
    col = col * (1 + tone[..., None]) + np.stack([warm, warm * .3, -warm], -1)
    col *= (1 - .16 * wear)[..., None]
    moss = np.clip(tile_noise(rng, .2) - .8, 0, 1)[..., None] * joint[..., None]
    col = col * (1 - .62 * joint[..., None]) + moss * np.asarray([.05, .09, .03])
    col *= (1 - .18 * puddle)[..., None]
    Image.fromarray((np.clip(col, 0, 1) * 255 + .5).astype(np.uint8)).save(os.path.join(DST, prefix + "_BC.png"))

    # smoothness: stone grain from the scan, rough joints, glassy standing water
    g = np.clip(gloss_mean + .35 * ((1 - rough_r) - (1 - rough_r).mean()), 0, 1)
    g = g * (1 - .7 * joint) * (1 - .25 * wear)
    g = g + (0.88 - g) * puddle
    ms = np.zeros((SIZE, SIZE, 4), np.uint8)
    ms[..., 3] = (np.clip(g, 0, 1) * 255 + .5).astype(np.uint8)
    Image.fromarray(ms).save(os.path.join(DST, prefix + "_MS.png"))

    # normal from height (mm): slab bevel + scan relief + slight per-slab tilt; water flattens the relief
    h = 6 * bevel + 1.2 * (height_r - .5) * (1 - .8 * puddle) + (x * tilt_x + y * tilt_y)
    mm_per_px = 1000 / PX_M
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / (2 * mm_per_px)
    gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / (2 * mm_per_px)
    nrm = np.stack([-gx, gy, np.ones_like(h)], -1)        # OpenGL: +Y up in texture space (image rows go down)
    nrm /= np.linalg.norm(nrm, axis=-1, keepdims=True)
    Image.fromarray(((nrm * .5 + .5) * 255 + .5).astype(np.uint8)).save(os.path.join(DST, prefix + "_N.png"))
    print(f"{prefix}: {n_slab} slabs, {rows} rows over {SLAB_SPAN} m, mean {col.reshape(-1, 3).mean(0).round(3)}, gloss {g.mean():.2f}")


def cliff_rock():
    """Cliff.shader reads only _Rock.g, as erosion noise and height, with thresholds tuned on the old stone_BC.
    Build a separate grey map from the rock_surface scan (large forms from disp, grain from diffuse luminance) and
    match its histogram to stone_BC.g so every tuned threshold still lands on the same share of pixels.
    stone_BC itself stays as it is: a dozen other materials use it."""
    ref = np.asarray(Image.open(os.path.join(DST, "stone_BC.png")).convert("RGB"))[..., 1].astype(np.float64)
    n = ref.shape[0]
    rock = os.path.join(SRC, "rock_surface", "rock_surface")
    disp = np.asarray(Image.open(rock + "_disp_2k.jpg").convert("L").resize((n, n), Image.LANCZOS)) / 255.
    lum = np.asarray(Image.open(rock + "_diff_2k.jpg").convert("L").resize((n, n), Image.LANCZOS)) / 255.
    norm = lambda a: (a - a.mean()) / (a.std() + 1e-9)
    v = .62 * norm(disp) + .38 * norm(lum)
    order = np.argsort(v, axis=None)
    out = np.empty(v.size)
    out[order] = np.sort(ref, axis=None)
    g = out.reshape(n, n).round().clip(0, 255).astype(np.uint8)
    # R carries the scan's own light and dark (near-range albedo detail, mean .5, about +-.25), unused before.
    d = np.clip(.5 + .125 * norm(.55 * lum + .45 * disp), 0, 1)
    r = (d * 255 + .5).astype(np.uint8)
    dst = os.path.join(ROOT, "Assets/_Project/Art/GardenP8/cliff_rock.png")
    Image.fromarray(np.stack([r, g, g], -1)).save(dst)
    nor = Image.open(rock + "_nor_gl_2k.jpg").convert("RGB").resize((n, n), Image.LANCZOS)
    nor.save(os.path.join(ROOT, "Assets/_Project/Art/GardenP8/cliff_rock_N.png"))
    print(f"cliff_rock: {n}px, g mean {g.mean() / 255:.3f} (stone_BC {ref.mean() / 255:.3f})")


def bronze():
    """Gilt bronze (鎏金铜) for window frames, moon-gate rings and beam fittings. The P2-era map was a few huge
    green/ochre blotches (read as camouflage on the 8-sided frames, playtest 2026-12-18). Now: worn gilt over dark
    bronze, gilt rubbed through in small patches, verdigris only as sparse fine flecks. R = metallic, A = smoothness."""
    n = 1024
    rng = np.random.default_rng(88)
    f = np.fft.fftfreq(n)
    k2 = f[None, :] ** 2 + f[:, None] ** 2

    def noise(px):  # tileable, zero mean, unit std; px = feature size in pixels
        spec = np.fft.fft2(rng.standard_normal((n, n))) * np.exp(-2 * (np.pi * px / n) ** 2 * k2 * n * n / 4)
        a = np.real(np.fft.ifft2(spec))
        return (a - a.mean()) / (a.std() + 1e-9)

    gilt = np.asarray([.74, .56, .27])
    base = np.asarray([.36, .25, .14])
    verd = np.asarray([.36, .53, .45])
    tone = .045 * noise(60) + .025 * noise(14)
    y = np.arange(n)[:, None] * np.ones((1, n))
    grain = .018 * noise(2) + .012 * np.sin(y * 2 * np.pi * 64 / n + 3 * noise(40))
    rub = .55 * smooth(.6, 2.2, .6 * noise(10) + .5 * noise(3) + .3 * noise(40))  # gilt rubbed thin, soft
    fleck = smooth(1.35, 2.0, .7 * noise(5) + .5 * noise(2)) * smooth(-.2, .6, noise(80))  # sparse verdigris
    tarnish = smooth(-.3, 1.5, noise(90))                              # broad warm-brown dulling
    col = gilt * (1 + tone + grain)[..., None] * (1 - .14 * tarnish)[..., None]
    col = col + (base - col) * rub[..., None]
    col = col + (verd - col) * fleck[..., None]
    Image.fromarray((np.clip(col, 0, 1) * 255 + .5).astype(np.uint8), "RGB").save(os.path.join(DST, "bronze_BC.png"))

    metal = (1 - .35 * rub) * (1 - fleck)
    gloss = (.60 + .06 * noise(10) + .04 * grain / .03) * (1 - .25 * rub)
    gloss = gloss + (.22 - gloss) * fleck
    ms = np.zeros((n, n, 4), np.uint8)
    ms[..., 0] = (np.clip(metal, 0, 1) * 255 + .5).astype(np.uint8)
    ms[..., 3] = (np.clip(gloss, 0, 1) * 255 + .5).astype(np.uint8)
    Image.fromarray(ms, "RGBA").save(os.path.join(DST, "bronze_MS.png"))

    h = .5 * noise(3) + 1.5 * rub + 2.0 * fleck + .3 * noise(20)
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * .06
    gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * .06
    nrm = np.stack([-gx, gy, np.ones_like(h)], -1)
    nrm /= np.linalg.norm(nrm, axis=-1, keepdims=True)
    Image.fromarray(((nrm * .5 + .5) * 255 + .5).astype(np.uint8)).save(os.path.join(DST, "bronze_N.png"))
    print(f"bronze: mean {col.reshape(-1, 3).mean(0).round(3)}, rubbed {rub.mean():.2f}, verdigris {fleck.mean():.3f}, "
          f"metal {metal.mean():.2f}, gloss {gloss.mean():.2f}")


if __name__ == "__main__":
    import sys
    if sys.argv[1:] == ["cliff"]:
        cliff_rock()
        sys.exit()
    if sys.argv[1:] == ["bronze"]:
        bronze()
        sys.exit()
    for k, v in TONES.items():
        if k in ("paver", "stoneB"):
            continue
        build(k, v)
    slabs("paver", (0.474, 0.503, 0.475), rows=6, length_m=(.8, 1.6), seed=8, gloss_mean=151 / 255, wet=1.0)
    slabs("stoneB", (0.47, 0.50, 0.48), rows=5, length_m=(1.1, 2.2), seed=31, gloss_mean=135 / 255, wet=.6)
    cliff_rock()
    bronze()
