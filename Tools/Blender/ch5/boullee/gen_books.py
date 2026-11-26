"""C5M (W2 library): the book-row texture of the Boullee_v1 palette, written with numpy (no bake).

  Blender -b --factory-startup -P Tools/Blender/ch5/boullee/gen_books.py -- [--out DIR] [--variant N] [--preview]

TEX_Boullee_Books.png    2048 x 512, tiles along u: one shelf row, BOOK_SPAN metres wide (u), the row's full height (v:
                         0 = the shelf board, 1 = the board above). Books stand on the board in 0.3-0.6 m runs of one
                         colour family (oxblood, forest/olive green, slate blue, vellum/tan, chestnut brown), 80-97 %
                         of the row tall, with occasional flat stacks (3-6 books) or 1-2 leaning books (10-20 deg).
                         Gilt bands are >= 1.5 cm tall and sparse (some spines plain).
                         rgb = colour normalised to 99.8th percentile = 1 (prints neutral tint & linear bake albedo),
                         a = roughness.
TEX_Boullee_Books_N.png  trim map: RG rounded-spine normal (OpenGL), B AO (the gaps, the shelf's shadow above the books).
Deterministic (seeded).

--variant N   1 (default) = TEX_Boullee_Books.png / _N.png; 2 = TEX_Boullee_Books2.png / _N.png (different seed & run order).
              Odd variants have one flat stack per tile and even variants have one leaning group.
--preview     also write books_preview_v<N>.png: 100 % crop (1024 x 512), 2x tiled u-seam crop (1024 x 512), and the
              whole texture box-downsampled by 4, 8 and 16 upscaled nearest-neighbour.
"""
import math
import os
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "../../../.."))
TARGET_MEAN = 0.62
W, H = 2048, 512
BOOK_SPAN = 2.0            # metres per repeat along the shelf (bpal "books")
ROW_HEIGHT_M = 0.45        # clear row height between shelf boards in bshapes.bookcase (pitch 0.50 - board 0.05)
SPINE_GAIN = 1.45          # W2 review (user): spines lighter than the leather swatches (the case frame read, the books did not)

# Five distinct colour families with internal dark-to-light range so each run reads as a block at x8/x16
# while keeping vertical book-to-book rhythm inside the run.
FAMILY_OXBLOOD = ["#4A1918", "#5E221F", "#6E2A24", "#7C322A", "#521E1C"]
FAMILY_GREEN   = ["#2A3A20", "#384A29", "#465934", "#52663D", "#304024"]
FAMILY_BLUE    = ["#212D3C", "#2B3B4E", "#35495E", "#41576E", "#263546"]
FAMILY_TAN     = ["#7A6648", "#8C7654", "#9E8864", "#AE9974", "#846F4F"]
FAMILY_BROWN   = ["#362319", "#482F22", "#5A3C2B", "#6C4A35", "#41291E"]

COLOUR_FAMILIES = [FAMILY_OXBLOOD, FAMILY_GREEN, FAMILY_BLUE, FAMILY_TAN, FAMILY_BROWN]


def srgb_to_lin(c):
    c = np.asarray(c, dtype=np.float64)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def lin_to_srgb(c):
    c = np.clip(c, 0.0, 1.0)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055)


def hexc(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])


def _choose_gilt_bands(rng, h_frac):
    """Return (gilt_bands, has_label) for a spine.
    Bands are >= 1.5 cm tall (band_hw >= 0.018 in v for ROW_HEIGHT_M = 0.45 m -> >= 1.62 cm).
    Roughly half as many bands per spine as the original 3-band layout (some spines plain).
    """
    p = rng.random()
    if p < 0.24:
        return [], False
    min_hw = 0.018
    max_hw = 0.024
    bands = []
    if p < 0.46:
        # single band (either head or tail)
        bv = h_frac * (rng.uniform(0.85, 0.90) if rng.random() < 0.7 else rng.uniform(0.09, 0.14))
        bands.append((bv, rng.uniform(min_hw, max_hw)))
    else:
        # two bands (head and tail)
        bands.append((h_frac * rng.uniform(0.86, 0.90), rng.uniform(min_hw, max_hw)))
        bands.append((h_frac * rng.uniform(0.09, 0.14), rng.uniform(min_hw, max_hw)))
    has_label = rng.random() < 0.55
    return bands, has_label


def _spine_grain(ys, xs_hash, rng_seed):
    """Subtle organic leather grain (no coherent diagonal stripes)."""
    y_f = ys.astype(np.float64)
    g = 0.016 * np.sin(y_f * 0.17 + rng_seed * 2.1) + 0.014 * np.sin(y_f * 0.43 + xs_hash * 3.7)
    return 1.0 + g


def _paint_spine_coords(col, height, ao, rough, r_, c_, t_u, v_norm, h_frac, base_c, gilt_bands, has_label, seed_phase,
                        top_fade=None, alpha_cov=None, back_c=None):
    """Shade and write pixels for a book spine given pixel coords (r_, c_), across-width t_u in [0, 1],
    and along-spine normalised position v_norm in [0, h_frac].
    """
    curve = np.sin(np.pi * np.clip(t_u, 0.01, 0.99)) ** 0.62
    # Subtle spine hinge creases near left/right edges (t ~ 0.09 and 0.91)
    hinge = 1.0 - 0.09 * (np.exp(-((t_u - 0.09) / 0.035) ** 2) + np.exp(-((t_u - 0.91) / 0.035) ** 2))
    shade = (0.50 + 0.50 * curve) * hinge

    # Subtle leather headcap/tailcap turn-in shading at the very ends of the spine
    end_cap = np.ones_like(v_norm)
    end_cap[v_norm > h_frac - 0.008] *= 0.88
    end_cap[v_norm < 0.006] *= 0.90

    pix = base_c[None, :] * (shade * end_cap * SPINE_GAIN)[:, None]

    hb = np.zeros(len(r_), dtype=bool)
    band_edge = np.zeros(len(r_), dtype=bool)
    for band_v, band_hw in gilt_bands:
        dist = np.abs(v_norm - band_v)
        hb |= (dist < band_hw)
        band_edge |= (dist >= band_hw) & (dist < band_hw + 0.004)
    gilt_col = srgb_to_lin(hexc("#B89C60")) * 1.15
    pix[hb] = pix[hb] * 0.30 + gilt_col[None, :] * (0.70 * shade[hb])[:, None]
    # Faint blind-tooled border right outside gilt bands so bands sit into the leather
    pix[band_edge & (~hb)] *= 0.86

    if has_label:
        lab = (~hb) & (~band_edge) & (v_norm > h_frac * 0.68) & (v_norm < h_frac * 0.79)
        pix[lab] = pix[lab] * 0.78

    grain = _spine_grain(r_, c_ * 0.13 + t_u * 5.0, seed_phase)
    pix *= grain[:, None]

    h_val = (np.sin(np.pi * np.clip(t_u, 0.0, 1.0)) ** 0.52) * hinge
    if top_fade is not None:
        h_val *= top_fade

    if alpha_cov is not None and back_c is not None:
        a = alpha_cov[:, None]
        col[r_, c_] = col[r_, c_] * (1.0 - a) + pix * a
        height[r_, c_] = height[r_, c_] * (1.0 - alpha_cov) + h_val * alpha_cov
        ao[r_, c_] = ao[r_, c_] * (1.0 - alpha_cov) + (0.88 + 0.12 * np.sin(np.pi * np.clip(t_u, 0.0, 1.0))) * alpha_cov
        rough[r_, c_] = rough[r_, c_] * (1.0 - alpha_cov) + np.where(hb, 0.45, 0.62) * alpha_cov
    else:
        col[r_, c_] = pix
        height[r_, c_] = h_val
        ao[r_, c_] = 0.88 + 0.12 * np.sin(np.pi * np.clip(t_u, 0.0, 1.0))
        rough[r_, c_] = 0.62
        rough[r_[hb], c_[hb]] = 0.45


def _draw_upright_book(col, height, ao, rough, x, w, h_frac, c, gilt_bands, has_label, seed_phase):
    """Draw one upright book spine at [x, x + w), wrapping modulo W."""
    top = min(H, max(1, int(round(h_frac * H))))
    if w <= 0:
        return
    ys = np.arange(top)
    v = ys / H
    # Headcap taper in height on top 3 pixels so the normal map catches a top bevel
    top_fade = np.ones(top)
    cap_n = min(3, top)
    top_fade[-cap_n:] = np.linspace(0.85, 0.40, cap_n)

    for di in range(w):
        xi = (x + di) % W
        t = di / max(1, w - 1)
        cols_arr = np.full(top, xi, dtype=np.int32)
        t_u = np.full(top, t, dtype=np.float64)
        _paint_spine_coords(col, height, ao, rough, ys, cols_arr, t_u, v, h_frac, c, gilt_bands, has_label, seed_phase, top_fade)


def _draw_leaning_group(col, height, ao, rough, lean_left, wall_x, books_spec, theta_deg, back_c):
    """Draw 1-2 leaning books tilted by theta_deg (10-20 deg) sitting on v = 0, leaning cleanly against wall_x.
    books_spec: list of (w_m, h_frac, color_lin, gilt_bands, has_label, seed_phase).
    Works in physical metres with anti-aliased edge coverage so tilted spines and normals stay crisp.
    """
    dx_m = BOOK_SPAN / W
    dy_m = ROW_HEIGHT_M / H
    theta = math.radians(theta_deg)
    ct, st = math.cos(theta), math.sin(theta)

    L0 = books_spec[0][1] * ROW_HEIGHT_M
    if lean_left:
        base_x_m = wall_x * dx_m + L0 * st
        ux, uy = -st, ct
        wx, wy = ct, st
        step_sign = 1.0
    else:
        base_x_m = wall_x * dx_m - L0 * st
        ux, uy = st, ct
        wx, wy = -ct, st
        step_sign = -1.0

    cur_base_m = base_x_m
    aa_px = 1.1 * dx_m
    for bw_m, h_frac, c, gilt_bands, has_label, seed_phase in books_spec:
        L_m = h_frac * ROW_HEIGHT_M
        p0 = (cur_base_m, 0.0)
        p1 = (cur_base_m + bw_m * wx, bw_m * wy)
        p2 = (p0[0] + L_m * ux, p0[1] + L_m * uy)
        p3 = (p1[0] + L_m * ux, p1[1] + L_m * uy)
        xs_m = [p0[0], p1[0], p2[0], p3[0]]
        ys_m = [p0[1], p1[1], p2[1], p3[1]]

        x0_px = max(0, int(math.floor(min(xs_m) / dx_m)) - 1)
        x1_px = min(W - 1, int(math.ceil(max(xs_m) / dx_m)) + 1)
        y0_px = max(0, int(math.floor(min(ys_m) / dy_m)))
        y1_px = min(H - 1, int(math.ceil(max(ys_m) / dy_m)) + 1)
        if x1_px <= x0_px or y1_px <= y0_px:
            continue

        gx = np.arange(x0_px, x1_px + 1)
        gy = np.arange(y0_px, y1_px + 1)
        gg_y, gg_x = np.meshgrid(gy, gx, indexing="ij")
        rx_m = (gg_x + 0.5) * dx_m - cur_base_m
        ry_m = (gg_y + 0.5) * dy_m

        s_m = rx_m * ux + ry_m * uy
        w_m = rx_m * wx + ry_m * wy
        # Soft 1-pixel anti-aliasing envelope on the rotated rectangle edges
        cov_s = np.clip(np.minimum(s_m, L_m - s_m) / aa_px + 0.5, 0.0, 1.0)
        cov_w = np.clip(np.minimum(w_m, bw_m - w_m) / aa_px + 0.5, 0.0, 1.0)
        cov = cov_s * cov_w
        mask = cov > 0.01
        if not np.any(mask):
            continue

        r_ = gg_y[mask]
        c_ = gg_x[mask] % W
        t_raw = np.clip(w_m[mask] / bw_m, 0.0, 1.0)
        t_u = t_raw if lean_left else (1.0 - t_raw)
        s_clip = np.clip(s_m[mask], 0.0, L_m)
        v_norm = (s_clip / L_m) * h_frac
        # Smooth 3-px bevel at both ends of the rotated spine so tilted normals don't staircase
        top_fade = np.minimum(np.clip(s_clip / (3.0 * dy_m), 0.25, 1.0),
                              np.clip((L_m - s_clip) / (3.0 * dy_m), 0.25, 1.0))
        _paint_spine_coords(col, height, ao, rough, r_, c_, t_u, v_norm, h_frac, c, gilt_bands, has_label, seed_phase,
                            top_fade, alpha_cov=cov[mask], back_c=back_c)

        cur_base_m += step_sign * (bw_m + 0.001) / ct


def _draw_flat_stack(col, height, ao, rough, x, w_max_px, n_flat, rng, family, px_m):
    """Draw a horizontal stack of n_flat books lying flat, sitting directly on v = 0.
    Each book uses real book-thickness proportions (3.0-5.0 cm -> 34-57 px) so a stack of 3-6
    reaches ~35-55 % of the shelf row rather than a tiny sliver, with subtle per-book offsets,
    rounded horizontal spine profiles, and occasional vertical gilt bands near the spine ends.
    Returns total pixel width consumed along u.
    """
    py_m = H / ROW_HEIGHT_M
    stack_w = min(w_max_px, int(rng.uniform(0.21, 0.27) * px_m))
    stack_w = max(80, stack_w)
    cur_row = 0
    prev_hex_idx = -1
    for i in range(n_flat):
        thick_m = rng.uniform(0.032, 0.050)
        bw = int(stack_w * rng.uniform(0.88 - i * 0.02, 1.00 - i * 0.015))
        bw = max(60, min(bw, stack_w))
        thick_px = max(24, int(round(thick_m * py_m)))
        btop = cur_row + thick_px
        if btop > int(0.70 * H):
            break

        # Pick a different shade in the family than the book directly below so stacked spines read separately
        choices = [idx for idx in range(len(family)) if idx != prev_hex_idx]
        hex_idx = int(rng.choice(choices))
        prev_hex_idx = hex_idx
        bc = srgb_to_lin(hexc(family[hex_idx])) * rng.uniform(0.82, 1.16)
        offset = int((stack_w - bw) * rng.uniform(0.25, 0.75))
        has_bands = rng.random() < 0.65
        band_u0 = rng.uniform(0.09, 0.13)
        band_u1 = rng.uniform(0.87, 0.91)
        band_hw = rng.uniform(0.025, 0.036)
        seed_phase = rng.uniform(0.0, 100.0)

        rows = np.arange(cur_row, btop)
        t_v = (rows - cur_row) / max(1, thick_px - 1)
        curve_v = np.sin(np.pi * np.clip(t_v, 0.015, 0.985)) ** 0.62
        hinge_v = 1.0 - 0.09 * (np.exp(-((t_v - 0.10) / 0.04) ** 2) + np.exp(-((t_v - 0.90) / 0.04) ** 2))
        shade_v = (0.52 + 0.48 * curve_v) * hinge_v
        h_v = (np.sin(np.pi * np.clip(t_v, 0.0, 1.0)) ** 0.52) * hinge_v

        gilt_col = srgb_to_lin(hexc("#B89C60")) * 1.15
        for di in range(bw):
            xi = (x + offset + di) % W
            t_u = di / max(1, bw - 1)
            end_fade = 0.86 + 0.14 * np.sin(np.pi * np.clip(t_u, 0.02, 0.98)) ** 0.35
            d_band = min(abs(t_u - band_u0), abs(t_u - band_u1))
            is_band = has_bands and (d_band < band_hw)
            is_band_edge = has_bands and (not is_band) and (d_band < band_hw + 0.008)
            pix = bc[None, :] * (shade_v * end_fade * SPINE_GAIN)[:, None]
            if is_band:
                pix = pix * 0.30 + gilt_col[None, :] * (0.70 * shade_v * end_fade)[:, None]
            elif is_band_edge:
                pix *= 0.86
            pix *= _spine_grain(rows, xi * 0.13, seed_phase)[:, None]

            col[rows, xi] = pix
            height[rows, xi] = h_v * (0.85 if (di == 0 or di == bw - 1) else 1.0)
            ao[rows, xi] = 0.84 + 0.12 * np.sin(np.pi * t_v)
            rough[rows, xi] = 0.45 if is_band else 0.64

        cur_row = btop
    return stack_w


def _schedule_runs(rng, variant):
    """Build 5 colour runs of 0.30-0.55 m summing exactly to BOOK_SPAN (W pixels),
    keeping brown and oxblood separated, including across the u seam.
    """
    n_fam = len(COLOUR_FAMILIES)
    order = list(range(n_fam))
    fam_rng = np.random.default_rng(101 + variant * 53)
    fam_rng.shuffle(order)
    oxblood = COLOUR_FAMILIES.index(FAMILY_OXBLOOD)
    brown = COLOUR_FAMILIES.index(FAMILY_BROWN)
    while (order.index(brown) - order.index(oxblood)) % n_fam in (1, n_fam - 1):
        fam_rng.shuffle(order)

    raw = rng.uniform(0.32, 0.48, size=n_fam)
    lengths_m = raw * (BOOK_SPAN / raw.sum())
    lengths_m = np.clip(lengths_m, 0.30, 0.58)
    lengths_m *= BOOK_SPAN / lengths_m.sum()

    px_lens = np.round(lengths_m * (W / BOOK_SPAN)).astype(int)
    px_lens[-1] += W - int(px_lens.sum())

    runs = []
    rx = 0
    for fam_idx, plen in zip(order, px_lens):
        runs.append((rx, rx + int(plen), fam_idx))
        rx += int(plen)
    return runs


def _fill_upright_segment(col, height, ao, rough, x_start, x_end, family, rng, px_m, snap_end=True):
    """Fill [x_start, x_end) with sets (2-3 matching volumes) and odd volumes from `family`."""
    x = x_start
    while x < x_end:
        rem = x_end - x
        if rem < 22:
            break
        if x > x_start + 35 and rem > 80 and rng.random() < 0.03:
            gap = int(rng.uniform(0.005, 0.011) * px_m)
            x += gap
            continue

        is_set = rng.random() < 0.38
        n_set = int(rng.integers(2, 4)) if is_set else 1
        set_hex = family[int(rng.integers(len(family)))]
        set_bw_m = rng.uniform(0.022, 0.048)
        set_h = rng.uniform(0.81, 0.95)
        set_gilt = _choose_gilt_bands(rng, set_h)

        for k in range(n_set):
            rem = x_end - x
            if rem < 22:
                break
            if is_set:
                bw_m = set_bw_m * rng.uniform(0.93, 1.07)
                h_frac = float(np.clip(set_h * rng.uniform(0.985, 1.015), 0.80, 0.97))
                c = srgb_to_lin(hexc(set_hex)) * rng.uniform(0.89, 1.11)
                gilt_bands, has_label = set_gilt
            else:
                bw_m = rng.uniform(0.019, 0.056)
                h_frac = float(rng.uniform(0.80, 0.97))
                base_hex = family[int(rng.integers(len(family)))]
                c = srgb_to_lin(hexc(base_hex)) * rng.uniform(0.84, 1.16)
                gilt_bands, has_label = _choose_gilt_bands(rng, h_frac)

            w = int(round(bw_m * px_m))
            w = max(18, min(w, 60))
            if snap_end and x + w > x_end - 22:
                if rem <= 66:
                    w = rem
                else:
                    w = rem // 2
            elif x + w > x_end:
                w = rem

            _draw_upright_book(col, height, ao, rough, x, w, h_frac, c, gilt_bands, has_label, rng.uniform(0, 100))
            crack = 0 if (x + w >= x_end) else (2 if rng.random() < 0.14 else (1 if rng.random() < 0.72 else 0))
            x += w + crack


def make(rng, variant=1):
    px_m = W / BOOK_SPAN
    col = np.zeros((H, W, 3))
    back = srgb_to_lin(hexc("#3A322A"))
    col[:] = back
    height = np.zeros((H, W))          # spine relief (0 gap .. 1 crown of the spine)
    ao = np.full((H, W), 0.35)
    rough = np.full((H, W), 0.85)

    runs = _schedule_runs(rng, variant)
    flat_stack = variant % 2 == 1
    feature_run_idx = 1
    # A lean can use up to 243 px plus 70 px of upright books on each side.
    min_run_w = 341 if flat_stack else 383
    if runs[feature_run_idx][1] - runs[feature_run_idx][0] < min_run_w:
        feature_run_idx = max(range(len(runs)), key=lambda i: runs[i][1] - runs[i][0])

    for r_idx, (run_start, run_end, fam_idx) in enumerate(runs):
        family = COLOUR_FAMILIES[fam_idx]
        run_w = run_end - run_start

        if r_idx != feature_run_idx:
            _fill_upright_segment(col, height, ao, rough, run_start, run_end, family, rng, px_m, snap_end=True)
        elif flat_stack:
            left_w = int(run_w * rng.uniform(0.26, 0.38))
            _fill_upright_segment(col, height, ao, rough, run_start, run_start + left_w, family, rng, px_m, snap_end=True)
            sx = run_start + left_w + 1
            n_flat = int(rng.integers(4, 6))
            sw = _draw_flat_stack(col, height, ao, rough, sx, run_end - sx - 80, n_flat, rng, family, px_m)
            _fill_upright_segment(col, height, ao, rough, sx + sw + 1, run_end, family, rng, px_m, snap_end=True)

        else:
            n_lean = int(rng.integers(1, 3))
            theta_deg = float(rng.uniform(12.0, 17.0))
            theta = math.radians(theta_deg)
            books_spec = []
            for _ in range(n_lean):
                bw_m = float(rng.uniform(0.026, 0.042))
                h_frac = float(rng.uniform(0.80, 0.89))
                c = srgb_to_lin(hexc(family[int(rng.integers(len(family)))])) * rng.uniform(0.88, 1.12)
                gilt_bands, has_label = _choose_gilt_bands(rng, h_frac)
                books_spec.append((bw_m, h_frac, c, gilt_bands, has_label, rng.uniform(0, 100)))

            L0_m = books_spec[0][1] * ROW_HEIGHT_M
            open_gap_m = 0.032
            lean_span_m = L0_m * math.sin(theta) + sum(b[0] / math.cos(theta) for b in books_spec) + open_gap_m
            lean_span_px = int(math.ceil(lean_span_m * px_m))

            gap_end = run_start + (run_w - lean_span_px) // 2
            wall_x = gap_end + lean_span_px
            _fill_upright_segment(col, height, ao, rough, run_start, gap_end, family, rng, px_m, snap_end=True)
            _draw_leaning_group(col, height, ao, rough, False, wall_x, books_spec, theta_deg, back)
            _fill_upright_segment(col, height, ao, rough, wall_x, run_end, family, rng, px_m, snap_end=True)

    # the board above casts a shadow on the top of the row; the board under the books a thin contact line
    v = np.linspace(0.0, 1.0, H)[:, None]
    ao *= np.clip(0.75 + 0.25 * (1.0 - v) / 0.25, 0.75, 1.0) ** 0.8
    ao[:3] *= 0.6
    # (W2 review: the AO lives in the trim map only; the shader multiplies it in, so the colour carries none)
    return col, height, ao, rough


def normals(height):
    # u (axis=1) wraps periodically across the tile seam; v (axis=0) is bounded by the shelf boards above/below.
    gx = np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)
    gy = np.gradient(height, axis=0) * 2.0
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


def box_downsample(arr, factor):
    """Box-downsample a (H, W, C) array by integer factor."""
    h, w = arr.shape[:2]
    nh, nw = h // factor, w // factor
    arr = arr[:nh * factor, :nw * factor]
    return arr.reshape(nh, factor, nw, factor, -1).mean(axis=(1, 3))


def nearest_upsample(arr, factor):
    """Nearest-neighbour upsample a (H, W, C) array by integer factor."""
    return np.repeat(np.repeat(arr, factor, axis=0), factor, axis=1)


def make_preview(col_scaled, col_srgb, out_dir, variant):
    """Write a preview contact sheet (1024 wide, top-to-bottom):
    - 100 % crop (1024 x 512)
    - 2x tiled crop across the u-seam (1024 x 512, seam at x = 512)
    - whole 2048 x 512 texture box-downsampled in linear space by 4, 8, 16, nearest-upscaled to 1024 x 256
    """
    crop = col_srgb[:, :1024, :]

    tiled = np.concatenate([col_srgb, col_srgb], axis=1)
    seam_crop = tiled[:, W - 512:W + 512, :]

    mip4 = nearest_upsample(lin_to_srgb(box_downsample(col_scaled, 4)), 2)
    mip8 = nearest_upsample(lin_to_srgb(box_downsample(col_scaled, 8)), 4)
    mip16 = nearest_upsample(lin_to_srgb(box_downsample(col_scaled, 16)), 8)

    sep = np.zeros((3, 1024, 3))
    sep_seam = np.zeros((3, 1024, 3))
    sep_seam[:, 510:514, 0] = 0.8  # subtle red tick in separator bar marking the u-seam column

    # Blender images are bottom-up: last row in concatenate appears at the top of the PNG
    sheet = np.concatenate([mip16, sep, mip8, sep, mip4, sep_seam, seam_crop, sep_seam, crop], axis=0)

    sh, sw = sheet.shape[:2]
    rgba = np.dstack([sheet, np.ones((sh, sw))])
    img = bpy.data.images.new(f"preview_v{variant}", sw, sh, alpha=True, float_buffer=False)
    img.colorspace_settings.name = "sRGB"
    img.pixels.foreach_set(np.ascontiguousarray(rgba, dtype=np.float32).ravel())
    path = os.path.join(out_dir, f"books_preview_v{variant}.png")
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    print("WROTE", path)
    return path


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = os.path.join(ROOT, argv[argv.index("--out") + 1]) if "--out" in argv else os.path.join(ROOT, "Assets/_Project/Art/Textures/Boullee")
    variant = int(argv[argv.index("--variant") + 1]) if "--variant" in argv else 1
    do_preview = "--preview" in argv

    seed = 20261125 if variant == 1 else 20261125 + variant * 137
    rng = np.random.default_rng(seed)
    col, height, ao, rough = make(rng, variant=variant)
    # The books' colour is the texture's own (not a stone grey x tint): stored scaled by f so the brightest spines
    # reach 1; the palette key's tint is then TARGET_MEAN / f (a neutral grey: albedo = tint x tex / TARGET_MEAN = the
    # true colour) and its bake albedo the true mean colour (bpal BAKE_ALBEDO)
    f = 1.0 / np.percentile(col, 99.8)
    mean = col.reshape(-1, 3).mean(axis=0)
    tint = lin_to_srgb(np.full(3, TARGET_MEAN / f))
    suffix = "" if variant == 1 else str(variant)
    print("BOOKS v%d tint #%02X%02X%02X" % (variant, *(int(round(c * 255)) for c in tint)),
          "bake albedo (linear) (%.4f, %.4f, %.4f)" % tuple(mean), f"scale {f:.3f}")
    col_scaled = col * f
    col_srgb = lin_to_srgb(col_scaled)
    rgba = np.dstack([col_srgb, rough])
    os.makedirs(out, exist_ok=True)
    save(os.path.join(out, f"TEX_Boullee_Books{suffix}.png"), rgba, "sRGB")
    n = normals(height)
    nrm = np.dstack([n[:, :, 0] * 0.5 + 0.5, n[:, :, 1] * 0.5 + 0.5, ao, np.ones_like(ao)])
    save(os.path.join(out, f"TEX_Boullee_Books{suffix}_N.png"), nrm, "Non-Color")

    if do_preview:
        make_preview(col_scaled, col_srgb, out, variant)


main()
