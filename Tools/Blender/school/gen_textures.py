"""Procedural texture generator for Chinese school teaching building art style.

Generates sRGB 8-bit seamless tileable textures for Unity / Blender materials.
"""

import argparse
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFont


def pnoise(size, decay, seed, scale_x=1.0, scale_y=1.0):
    """Generate 2D periodic (toroidal) continuous noise via Fourier synthesis."""
    rng = np.random.default_rng(seed)
    kx = np.fft.fftfreq(size)[:, None]
    ky = np.fft.fftfreq(size)[None, :]
    d2 = (kx / scale_y) ** 2 + (ky / scale_x) ** 2
    d2[0, 0] = 1.0
    amp = 1.0 / (d2 ** (decay / 2.0))
    amp[0, 0] = 0.0
    ph = rng.standard_normal((size, size)) + 1j * rng.standard_normal((size, size))
    raw = np.fft.ifft2(ph * np.sqrt(amp)).real
    std = np.std(raw)
    return raw / std if std > 1e-8 else raw


def gen_terrazzo(size):
    """TEX_School_Terrazzo.png: 1m x 1m terrazzo floor with angular stone chips 3-20 mm."""
    rng = np.random.default_rng(101)
    base = np.array([200.0, 197.0, 188.0], dtype=np.float32)
    grain = pnoise(size, 1.0, 102) * 2.0
    base_img = np.clip(base + grain[:, :, None], 0, 255).astype(np.uint8)
    im = Image.fromarray(base_img)
    draw = ImageDraw.Draw(im)

    s = size / 256.0
    tiers = [
        (int(200 * s**1.4), max(2.5, 0.005 * size), max(4.8, 0.010 * size)),   # Large (10-20 mm)
        (int(800 * s**1.4), max(1.8, 0.0025 * size), max(3.0, 0.005 * size)),  # Medium (5-10 mm)
        (int(1500 * s**1.4), max(1.2, 0.0015 * size), max(1.8, 0.0025 * size)), # Small (3-5 mm)
    ]
    palettes = [
        np.array([244.0, 240.0, 232.0], dtype=np.float32),  # off-white
        np.array([175.0, 120.0, 65.0], dtype=np.float32),   # warm ochre/brown
        np.array([80.0, 80.0, 82.0], dtype=np.float32),     # dark grey
        np.array([36.0, 36.0, 38.0], dtype=np.float32),     # near-black
    ]
    p_w = [0.45, 0.25, 0.18, 0.12]

    for count, r_min, r_max in tiers:
        for _ in range(count):
            cx = rng.uniform(0, size)
            cy = rng.uniform(0, size)
            r = rng.uniform(r_min, r_max)
            k = rng.integers(4, 8)
            angs = np.sort(rng.uniform(0, 2 * np.pi, k))
            rads = r * rng.uniform(0.65, 1.35, k)
            c_idx = rng.choice(4, p=p_w)
            col = tuple(np.clip(palettes[c_idx] + rng.uniform(-6, 6, 3), 0, 255).astype(int))
            pts = [(cx + rads[i] * np.cos(a), cy + rads[i] * np.sin(a)) for i, a in enumerate(angs)]
            margin = 1.4 * r
            sx = [0]
            if cx - margin < 0:
                sx.append(size)
            if cx + margin >= size:
                sx.append(-size)
            sy = [0]
            if cy - margin < 0:
                sy.append(size)
            if cy + margin >= size:
                sy.append(-size)
            for dx in sx:
                for dy in sy:
                    draw.polygon([(x + dx, y + dy) for x, y in pts], fill=col)
    return im


def gen_plaster(size):
    """TEX_School_Plaster.png: 2m off-white matte wall paint with fine roller stipple."""
    mottling = pnoise(size, 2.2, 201)
    stipple = pnoise(size, 0.6, 202)
    noise = 2.0 * mottling + 1.2 * stipple
    base = np.array([236.0, 233.0, 224.0])
    img = np.clip(base + noise[:, :, None], 0, 255).astype(np.uint8)
    return Image.fromarray(img)


def gen_dado(size):
    """TEX_School_DadoPaint.png: 2m neutral grey semi-gloss oil paint with brush streaks."""
    rng = np.random.default_rng(301)
    streaks = pnoise(size, 0.8, 302, scale_x=1.5, scale_y=0.15)
    val = 238.0 + streaks * 3.5

    n_scuffs = int(16 * (size / 256.0))
    for _ in range(n_scuffs):
        cx = rng.integers(0, size)
        cy = rng.integers(0, size)
        rx = rng.integers(1, 3)
        ry = rng.integers(2, 5)
        depth = rng.uniform(25, 45)
        for dx in range(-rx, rx + 1):
            for dy in range(-ry, ry + 1):
                if (dx / rx) ** 2 + (dy / ry) ** 2 <= 1.0:
                    val[(cy + dy) % size, (cx + dx) % size] -= depth * (
                        1.0 - np.sqrt((dx / rx) ** 2 + (dy / ry) ** 2)
                    )

    val_u8 = np.clip(val, 0, 255).astype(np.uint8)
    img = np.stack([val_u8, val_u8, val_u8], axis=-1)
    return Image.fromarray(img)


def gen_facade(size):
    """TEX_School_FacadeTile.png: 0.6m white ceramic facade tiles (6x12) in running bond."""
    rng = np.random.default_rng(401)
    w = size / 6.0
    h = size / 12.0
    grout_w = (4.0 / 600.0) * size
    tile_var = rng.uniform(-6, 6, (12, 6))

    # Offset coordinates by 0.5*h and 0.25*w to keep border rows/cols in smooth tile interiors
    y = (np.arange(size, dtype=np.float32) + 0.5 * h) % size
    x = (np.arange(size, dtype=np.float32) + 0.25 * w) % size
    y = y[:, None]
    x = x[None, :]

    row_idx = (y / h).astype(int) % 12
    y_in_row = y % h
    dist_y = np.minimum(y_in_row, h - y_in_row)

    shift_x = (row_idx % 2) * (0.5 * w)
    x_shifted = (x - shift_x) % size
    col_idx = (x_shifted / w).astype(int) % 6
    x_in_col = x_shifted % w
    dist_x = np.minimum(x_in_col, w - x_in_col)

    dist_edge = np.minimum(dist_x, dist_y)
    half_g = grout_w / 2.0
    t = np.clip((dist_edge - half_g + 0.5) / 1.0, 0.0, 1.0)

    bevel = max(1.5, (3.0 / 600.0) * size)
    pillow = np.clip((dist_edge - half_g) / bevel, 0.0, 1.0)
    pillow_factor = 0.95 + 0.05 * np.sqrt(pillow)

    t_var = tile_var[row_idx, col_idx, None]
    dirt = pnoise(size, 0.8, 402, scale_x=1.2, scale_y=0.1) * 2.5 - 1.0

    base_tile = np.array([238.0, 238.0, 235.0])
    base_grout = np.array([182.0, 182.0, 182.0])

    tile_rgb = (base_tile + t_var) * pillow_factor[:, :, None] + dirt[:, :, None]
    grout_grain = pnoise(size, 0.5, 403) * 2.0
    grout_rgb = base_grout + grout_grain[:, :, None]

    img = t[:, :, None] * tile_rgb + (1.0 - t[:, :, None]) * grout_rgb
    return Image.fromarray(np.clip(img, 0, 255).astype(np.uint8))


def gen_ceiling(size):
    """TEX_School_Ceiling.png: 2m white painted concrete ceiling with formwork board lines."""
    rng = np.random.default_rng(501)
    base = np.array([240.0, 240.0, 236.0])
    n_boards = 10
    bh = size / float(n_boards)
    y = (np.arange(size, dtype=np.float32) + 0.5 * bh) % size
    board_idx = (y / bh).astype(int) % n_boards
    y_in_board = y % bh
    dist_seam = np.minimum(y_in_board, bh - y_in_board)[:, None]

    b_vars = rng.uniform(-2.0, 2.0, n_boards)
    board_var = b_vars[board_idx, None, None]

    seam_w = max(1.0, 0.004 * size)
    seam_dark = np.exp(-0.5 * (dist_seam / seam_w) ** 2) * 3.5

    grain = pnoise(size, 0.7, 502, scale_x=0.2, scale_y=1.0) * 1.5
    fine = pnoise(size, 0.5, 503) * 1.2

    val = base + board_var - seam_dark[:, :, None] + grain[:, :, None] + fine[:, :, None]
    return Image.fromarray(np.clip(val, 0, 255).astype(np.uint8))


def gen_wood(size):
    """TEX_School_DeskWood.png: 1m light honey beech / plywood desk top with straight grain along x."""
    fine_grain = pnoise(size, 0.8, 601, scale_x=0.015, scale_y=3.0)

    y = np.arange(size, dtype=np.float32)[:, None]
    drift = pnoise(size, 1.8, 602, scale_x=0.04, scale_y=0.2) * 2.0
    y_norm = (y + drift) / size

    bands = 0.0
    for freq, weight in [(3, 1.0), (5, 0.7), (8, 0.4)]:
        phase = (y_norm * freq) % 1.0
        ring = np.sin(2.0 * np.pi * phase) + 0.3 * np.sin(4.0 * np.pi * phase)
        bands = bands + weight * ring
    bands = bands / np.std(bands)

    color_var = pnoise(size, 2.2, 603, scale_x=0.2, scale_y=0.4)
    wood_pattern = 0.55 * fine_grain + 0.35 * bands + 0.25 * color_var
    wood_pattern = wood_pattern / np.std(wood_pattern)

    base = np.array([226.0, 192.0, 140.0])
    val = base + wood_pattern[:, :, None] * np.array([11.0, 11.0, 9.0])
    return Image.fromarray(np.clip(val, 0, 255).astype(np.uint8))


def gen_blackboard(size):
    """TEX_School_Blackboard.png: 2m dark green chalkboard with horizontal wipe smears."""
    base = np.array([40.0, 62.0, 50.0])
    smear_broad = pnoise(size, 1.8, 701, scale_x=0.08, scale_y=0.8)
    smear_fine = pnoise(size, 1.2, 702, scale_x=0.04, scale_y=1.5)

    y = np.arange(size, dtype=np.float32)[:, None] * (2.0 * np.pi / size)
    warp = pnoise(size, 1.5, 703, scale_x=0.1, scale_y=0.4) * 0.3
    strokes = np.sin(10.0 * (y + warp)) * np.cos(5.0 * (y + warp))

    chalk = 0.5 * smear_broad + 0.3 * smear_fine + 0.3 * strokes
    chalk = np.clip(chalk + 0.2, 0.0, None)
    chalk = (chalk / np.std(chalk)) * 4.5

    fine = pnoise(size, 0.7, 704) * 1.5
    chalk_color = np.array([1.2, 1.3, 1.25])
    val = base + chalk[:, :, None] * chalk_color + fine[:, :, None]
    return Image.fromarray(np.clip(val, 0, 255).astype(np.uint8))


def make_contact_sheet(textures, out_path):
    """Generate sheet.png showing each texture tiled 2x2 at 256 px per tile with its filename."""
    font = ImageFont.load_default()
    cols, rows = 4, 2
    tile_p = 256
    disp_w, disp_h = tile_p * 2, tile_p * 2
    pad = 20
    text_h = 24
    cell_w = disp_w + pad
    cell_h = disp_h + text_h + pad

    sheet_w = cols * cell_w + pad
    sheet_h = rows * cell_h + pad
    sheet = Image.new("RGB", (sheet_w, sheet_h), (30, 32, 36))
    draw = ImageDraw.Draw(sheet)

    for idx, (name, img) in enumerate(textures):
        r, c = divmod(idx, cols)
        x = pad + c * cell_w
        y = pad + r * cell_h

        tile = img if img.size == (tile_p, tile_p) else img.resize((tile_p, tile_p), Image.Resampling.LANCZOS)

        tiled_2x2 = Image.new("RGB", (disp_w, disp_h))
        tiled_2x2.paste(tile, (0, 0))
        tiled_2x2.paste(tile, (tile_p, 0))
        tiled_2x2.paste(tile, (0, tile_p))
        tiled_2x2.paste(tile, (tile_p, tile_p))

        sheet.paste(tiled_2x2, (x, y + text_h))
        draw.text((x + 4, y + 4), name, fill=(235, 235, 235), font=font)

    sheet.save(out_path)


GENERATORS = [
    ("TEX_School_Terrazzo.png", gen_terrazzo),
    ("TEX_School_Plaster.png", gen_plaster),
    ("TEX_School_DadoPaint.png", gen_dado),
    ("TEX_School_FacadeTile.png", gen_facade),
    ("TEX_School_Ceiling.png", gen_ceiling),
    ("TEX_School_DeskWood.png", gen_wood),
    ("TEX_School_Blackboard.png", gen_blackboard),
]


def generate_all(outdir, size=1024):
    """Generate all 7 procedural textures and sheet.png into outdir."""
    os.makedirs(outdir, exist_ok=True)
    textures = []
    for filename, gen_fn in GENERATORS:
        img = gen_fn(size)
        path = os.path.join(outdir, filename)
        img.save(path)
        textures.append((filename, img))
    sheet_path = os.path.join(outdir, "sheet.png")
    make_contact_sheet(textures, sheet_path)


def main():
    parser = argparse.ArgumentParser(
        description="Generate procedural textures for Chinese school building art style."
    )
    parser.add_argument("outdir", help="Output directory for generated textures")
    parser.add_argument(
        "--size",
        type=int,
        default=1024,
        help="Texture size in pixels (default: 1024)",
    )
    args = parser.parse_args()
    generate_all(args.outdir, size=args.size)


if __name__ == "__main__":
    main()
