"""C5M (W2 library): the book-row atlas of the Boullee_v1 palette, written with numpy (no bake). W2 round 4 (§21.11).

  Blender -b --factory-startup -P Tools/Blender/ch5/boullee/gen_books.py -- [--out DIR] [--preview DIR] [--layout]

TEX_Boullee_Books.png    2048 x 2048: four book rows ("bands") stacked in v, each BOOK_SPAN metres wide (u, tiles
                         along u) and one shelf row tall (v: the board .. the board above, ROW_HEIGHT_M), with PAD px
                         above and below each band (copies of its edge rows: no colour bleeds between bands in the
                         mips). Bands (bpal.BOOK_BAND_FORMAT): 0 / 1 folios (0.34-0.44 m), 2 quartos (0.26-0.32 m),
                         3 octavos (0.20-0.27 m) under a dark empty space (the board above shades it: trim AO).
                         Eighteenth-century calf: browns / caramel / tan about 70 %, vellum 10-15 %, oxblood <= 10 %,
                         green <= 5 %, almost no blue; 4-5 raised bands, red / black lettering pieces, fine gilt fillets
                         (their spacing differs book to book), leather grain, mottling and worn edges. Sets of 3-12
                         matching volumes mixed with odd volumes; a flat stack, a leaning group, a book laid on top of
                         a set, a bookend and 10-25 cm gaps somewhere in the 8 m of the four bands.
                         rgb = colour normalised so the 99.8th percentile = 1 (bpal "books" tint = TARGET_MEAN / that
                         scale, a neutral grey; the bake uses the true mean, bpal.BAKE_ALBEDO), a = roughness.
TEX_Boullee_Books_N.png  trim map: RG spine normal (OpenGL: rounded spines, raised bands), B AO (the cracks between
                         books, the board above's shadow, the contact on the board).
Deterministic (seeded). layout(b) is the band's book list; books_layout.py exports it as bpal.BOOK_BLOCKS (the near
rows' real books are the texture's books).

--preview DIR  also write books_preview.png (the atlas at 50 %, as shown: albedo x trim AO), books_crop100.png (100 %
               of each band) and books_wall_preview.png (a bookcase wall of 1.48 m cells with bshapes.bookcase's band
               rule at 128 px/m: the repetition check) into DIR.
--layout       print the layout (bpal.BOOK_BLOCKS) instead of writing textures.
"""
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "../../../.."))
TARGET_MEAN = 0.62
W = 2048                     # u: one BOOK_SPAN
NBANDS = 4
ATLAS_H = 2048
BAND_PX = ATLAS_H // NBANDS  # 512
PAD = 16                     # rows above / below each band (copies of the band's edge rows)
BH = BAND_PX - 2 * PAD       # 480: the shelf row
BOOK_SPAN = 2.0              # metres per repeat along the shelf (bpal.BOOK_SPAN)
ROW_HEIGHT_M = 0.45          # clear row height between shelf boards in bshapes.bookcase (pitch 0.50 - board 0.05)
PXU = W / BOOK_SPAN          # 1024 px / m along the shelf
PXV = BH / ROW_HEIGHT_M      # 1067 px / m up the row
SPINE_GAIN = 1.38            # round 4b: x1.2 brighter (round 4: 1.45 -> 1.15, the review's saturated flat colours)
CHROMA = 0.85                # keep 85 % of the (already muted) swatches' chroma
SEED = 20261126

# Eighteenth-century bindings (sRGB swatches; CHROMA applied after). Weights: calf 0.70, vellum 0.14, oxblood 0.09,
# green 0.05, blue 0.02.
CALF = ["#2E1D12", "#3A2516", "#47301C", "#553A22", "#634529", "#70502F", "#7B5A36", "#4F3523", "#3F2A1B", "#5E432D",
        "#6A4C30", "#33241A"]
VELLUM = ["#9C8D70", "#A6977A", "#918266", "#ADA084"]
OXBLOOD = ["#4E1F1A", "#5C2620", "#692E24", "#45211C"]
GREEN = ["#30362A", "#3B4230", "#2C3328"]
BLUE = ["#2E333B"]
FAMILIES = [("calf", CALF, 0.74), ("vellum", VELLUM, 0.12), ("oxblood", OXBLOOD, 0.09), ("green", GREEN, 0.04),
            ("blue", BLUE, 0.01)]
LABEL_RED, LABEL_BLACK, LABEL_GREEN = "#5C1E16", "#2A211B", "#2E3A26"
GILT = "#A8884E"
BACK = "#54473A"            # round 4b: lighter (was #3A322A); the case's back between and above the books (= bpal "book_back")
BOOKEND = "#3B3630"

# per band: format (heights / widths in metres) and its features (kind, position along the band in metres)
BANDS = [
    dict(name="folioA", h=(0.34, 0.44), w=(0.042, 0.074), feats=[("gap", 1.22)]),
    dict(name="folioB", h=(0.34, 0.44), w=(0.040, 0.070), feats=[("lean", 0.62)]),
    dict(name="quarto", h=(0.26, 0.32), w=(0.030, 0.056), feats=[("bookend", 0.38), ("flat", 1.40)]),
    dict(name="octavo", h=(0.20, 0.27), w=(0.022, 0.046), feats=[("lay", 0.78), ("gap", 1.62)]),
]


def srgb_to_lin(c):
    c = np.asarray(c, dtype=np.float64)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def lin_to_srgb(c):
    c = np.clip(c, 0.0, 1.0)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055)


def hexc(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])


LUM = np.array([0.2126, 0.7152, 0.0722])


def lin_col(h, k=CHROMA):
    c = srgb_to_lin(hexc(h))
    y = float(c @ LUM)
    return y + (c - y) * k


# ------------------------------------------------------------------------------------------------------------- layout

def _pick_family(rng, leather=False):
    """A family by weight; leather=True: calf or oxblood only (flat stacks, laid books: no pale vellum dash)."""
    if leather:
        return ("oxblood", OXBLOOD) if rng.random() < 0.15 else ("calf", CALF)
    r, acc = rng.random(), 0.0
    for name, sw, wgt in FAMILIES:
        acc += wgt
        if r < acc:
            return name, sw
    return FAMILIES[0][0], FAMILIES[0][1]


def _binding(rng, fam):
    """A binding style (shared by a set): raised bands, gilt, lettering pieces."""
    vellum = fam == "vellum"
    if vellum:
        nb = 0 if rng.random() < 0.6 else 3
    else:
        nb = 5 if rng.random() < 0.55 else 4
    lo, hi = rng.uniform(0.10, 0.14), rng.uniform(0.82, 0.88)
    bands = [lo + (hi - lo) * k / max(1, nb - 1) for k in range(nb)] if nb else []
    g = rng.random()
    gilt = 0 if g < 0.22 else (1 if g < 0.68 else 2)          # 0 blind, 1 fillets, 2 fillets + panel tools
    if vellum:
        gilt = 0
    labels = []
    if vellum:
        if rng.random() < 0.65:
            labels.append((1, "ink"))
    else:
        r = rng.random()
        if r < 0.35:
            labels.append((1, LABEL_RED))
        elif r < 0.60:
            labels.append((1, LABEL_BLACK))
        elif r < 0.64:
            labels.append((1, LABEL_GREEN))
        if labels and rng.random() < 0.30:
            labels.append((2, LABEL_BLACK if labels[0][1] == LABEL_RED else LABEL_RED))
    return dict(fam=fam, bands=bands, gilt=gilt, gilt_off=rng.uniform(0.0025, 0.008), gilt2=rng.random() < 0.45,
                labels=labels, mottle=rng.uniform(0.04, 0.16) if not vellum else rng.uniform(0.03, 0.08),
                head_fillet=rng.random() < 0.5)


def _book(rng, x0, w, h, colour, style, base=0.0):
    return dict(kind="book", x0=x0, x1=x0 + w, h=h, base=base, c=colour, st=style, ph=rng.uniform(0, 100))


def layout(bi):
    """The band's items in metres: books {kind book, x0, x1, h (top above the board), base, c, st}, flat stacks, leaning
    groups, a laid book, a bookend. Deterministic per band."""
    spec = BANDS[bi]
    rng = np.random.default_rng(SEED + 101 * bi)
    hmin, hmax = spec["h"]
    wmin, wmax = spec["w"]
    items = []
    feats = sorted(spec["feats"], key=lambda f: f[1])
    x, fi = 0.0, 0

    def crack():
        r = rng.random()
        return 0.0 if r < 0.25 else (1.0 / PXU if r < 0.92 else 2.0 / PXU)

    def run(x, limit, force_set=False, min_w=0.0):
        """A set (3-12 matching volumes) or 1-4 odd volumes, up to `limit`. Returns (end, start)."""
        is_set = force_set or rng.random() < 0.5
        fam, sw = _pick_family(rng)
        style = _binding(rng, fam)
        if is_set:
            n = 12 if min_w > 0 else int(min(12, 3 + rng.exponential(2.6)))
            base_c = lin_col(sw[int(rng.integers(len(sw)))]) * rng.uniform(0.78, 1.22)
            h = rng.uniform(hmin, hmax)
            bw = rng.uniform(wmin, wmax)
        else:
            n = int(rng.integers(1, 5))
        start = x
        for k in range(n):
            if is_set:
                c = base_c * rng.uniform(0.94, 1.06)
                hh = h * rng.uniform(0.996, 1.004)
                ww = bw * rng.uniform(0.96, 1.04)
                st = style
            else:
                fam, sw = _pick_family(rng)
                st = _binding(rng, fam)
                c = lin_col(sw[int(rng.integers(len(sw)))]) * rng.uniform(0.72, 1.28)
                hh = rng.uniform(hmin, hmax)
                ww = rng.uniform(wmin * 0.8, wmax * 1.1)
            rem = limit - x
            if rem < 0.016:
                break
            if ww > rem:
                # the run meets the band's end or the next feature: the last book fills what is left
                ww = rem - 0.0005
            if ww < 0.012:
                break
            items.append(_book(rng, x, ww, min(hh, 0.97 * ROW_HEIGHT_M), c, st))
            x += ww + crack()
            if min_w > 0 and x - start >= min_w:
                break
        return x, start

    while x < BOOK_SPAN - 0.016:
        if fi < len(feats) and x >= feats[fi][1] - 0.03:
            kind = feats[fi][0]
            fi += 1
            nxt = BOOK_SPAN if fi >= len(feats) else feats[fi][1]
            if kind == "gap":
                x += rng.uniform(0.10, 0.25)
            elif kind == "bookend":
                eh = min(0.17, hmin * 0.75)
                items.append(dict(kind="bookend", x0=x, x1=x + 0.014, h=eh, base=0.0))
                x += 0.014 + rng.uniform(0.10, 0.20)
            elif kind == "flat":
                x = _flat_stack(rng, items, x)
            elif kind == "lean":
                x = _lean_group(rng, items, x, hmin, hmax, wmin, wmax)
                # the books the group leans against: a set at least as tall as the leaners' top
                x, _ = run(x, nxt, force_set=True)
            elif kind == "lay":
                x, start = run(x, nxt, force_set=True, min_w=0.36)
                tops = [it["h"] for it in items if it["kind"] == "book" and it["x0"] >= start - 1e-9]
                top = max(tops) if tops else hmin
                ln = min(rng.uniform(0.24, 0.30), x - start - 0.01)
                th = rng.uniform(0.030, 0.038)
                fam, sw = _pick_family(rng, leather=True)
                lx = start + rng.uniform(0.0, max(0.0, x - start - ln))
                items.append(dict(kind="lay", x0=lx, x1=lx + ln, h=top + th, base=top,
                                  c=lin_col(sw[int(rng.integers(len(sw)))]) * rng.uniform(0.85, 1.15),
                                  st=_binding(rng, fam), ph=rng.uniform(0, 100)))
            continue
        limit = feats[fi][1] if fi < len(feats) else BOOK_SPAN
        nx, _ = run(x, limit)
        x = nx if nx > x else limit                         # (nothing fitted: a small gap up to the feature)
    return items


def _flat_stack(rng, items, x):
    """3-5 books lying flat on the board (spines out, as horizontal strips), the longest at the bottom."""
    n = int(rng.integers(3, 6))
    lens = sorted([rng.uniform(0.22, 0.31) for _ in range(n)], reverse=True)
    ln0 = lens[0]
    y = 0.0
    books = []
    for i in range(n):
        th = rng.uniform(0.028, 0.046)
        if y + th > 0.20:
            break
        fam, sw = _pick_family(rng, leather=True)
        off = rng.uniform(0.0, ln0 - lens[i]) if i else 0.0
        books.append(dict(x0=x + off, x1=x + off + lens[i], y0=y, y1=y + th,
                          c=lin_col(sw[int(rng.integers(len(sw)))]) * rng.uniform(0.8, 1.2), st=_binding(rng, fam),
                          ph=rng.uniform(0, 100)))
        y += th
    items.append(dict(kind="flat", x0=x, x1=x + ln0, h=y, base=0.0, books=books))
    return x + ln0 + rng.uniform(0.004, 0.012)


def _lean_group(rng, items, x, hmin, hmax, wmin, wmax):
    """1-2 books leaning right (tops toward +u) by 10-18 deg against the next upright book: each rests on its bottom
    right corner; the next book's left face lies on the previous one's right face."""
    n = int(rng.integers(1, 3))
    th = math.radians(rng.uniform(10.0, 18.0))
    gap = rng.uniform(0.02, 0.05)
    books = []
    for i in range(n):
        fam, sw = _pick_family(rng)
        books.append(dict(w=rng.uniform(wmin, wmax), L=rng.uniform(hmin, (hmin + hmax) / 2),
                          c=lin_col(sw[int(rng.integers(len(sw)))]) * rng.uniform(0.8, 1.2), st=_binding(rng, fam),
                          ph=rng.uniform(0, 100)))
    xr = x + gap + books[0]["w"] * math.cos(th)
    for i, b in enumerate(books):
        if i:
            xr += b["w"] / math.cos(th)
        b["xr"] = xr
    wall = xr + books[-1]["L"] * math.sin(th)
    items.append(dict(kind="lean", x0=x, x1=wall, h=0.0, base=0.0, books=books, th=th))
    return wall + 0.0005


# ------------------------------------------------------------------------------------------------------------ painting

def _vnoise(rng, cx, cy, shape):
    """Smooth value noise, periodic along u (columns), cx x cy cells over the band."""
    hh, ww = shape
    g = rng.random((cy + 2, cx))
    ys = np.arange(hh) * cy / hh
    xs = np.arange(ww) * cx / ww
    y0 = np.floor(ys).astype(int)
    x0 = np.floor(xs).astype(int)
    fy, fx = ys - y0, xs - x0
    fy, fx = fy * fy * (3 - 2 * fy), fx * fx * (3 - 2 * fx)
    x1 = (x0 + 1) % cx
    a, b = g[y0][:, x0], g[y0][:, x1]
    c, d = g[y0 + 1][:, x0], g[y0 + 1][:, x1]
    return (a * (1 - fx) + b * fx) * (1 - fy)[:, None] + (c * (1 - fx) + d * fx) * fy[:, None]


class Band:
    def __init__(self, bi):
        self.bi = bi
        rng = np.random.default_rng(SEED + 7 + 31 * bi)
        shape = (BH, W)
        self.col = np.zeros((BH, W, 3))
        self.col[:] = lin_col(BACK, 1.0)
        self.hgt = np.zeros(shape)
        self.ao = np.full(shape, 0.82)
        self.rough = np.full(shape, 0.85)
        self.occ = np.zeros(shape, dtype=bool)
        fine = rng.random(shape)
        self.fine = (fine + np.roll(fine, 1, 1) + np.roll(fine, 1, 0)) / 3.0          # grain (1 px)
        self.med = 0.6 * _vnoise(rng, 400, 90, shape) + 0.4 * _vnoise(rng, 900, 200, shape)   # ~1-5 mm mottling
        self.large = _vnoise(rng, 80, 18, shape)                                     # ~2.5 cm patches (wear)
        self.col *= (0.94 + 0.12 * _vnoise(rng, 60, 6, shape))[:, :, None]

    def spine(self, r, c, t, s, L, wid, b, cov=None):
        """Paint book b at pixels (r, c): t across the spine 0..1 (left..right as seen), s metres from the tail along
        the spine (0..L), wid the spine's width in metres; cov = coverage (anti-aliased edges) or None."""
        st = b["st"]
        vel = st["fam"] == "vellum"
        tt = np.clip(t, 0.0, 1.0)
        curve = np.sin(np.pi * np.clip(tt, 0.01, 0.99)) ** 0.6
        hinge = 1.0 - 0.10 * (np.exp(-((tt - 0.07) / 0.03) ** 2) + np.exp(-((tt - 0.93) / 0.03) ** 2))
        shade = (0.60 + 0.40 * curve) * hinge
        fine, med, large = self.fine[r, c], self.med[r, c], self.large[r, c]
        base = np.asarray(b["c"], dtype=np.float64)
        mott = 1.0 + st["mottle"] * (2.0 * med - 1.0) + 0.5 * st["mottle"] * (2.0 * large - 1.0)
        grain = 1.0 + 0.06 * (2.0 * fine - 1.0)
        pix = base[None, :] * (shade * mott * grain * SPINE_GAIN)[:, None]
        if vel:  # vellum: grime toward the tail and the edges
            grime = np.clip(1.0 - 0.18 * np.exp(-s / 0.06) - 0.10 * (1 - curve) - 0.08 * large, 0.6, 1.0)
            pix *= grime[:, None]
        hgt = (np.sin(np.pi * tt) ** 0.5) * hinge
        rough = np.full(len(r), 0.72 if vel else 0.60)
        # raised bands: a bump with a darker blind line either side
        for f in st["bands"]:
            ds = s - f * L
            d = np.abs(ds)
            g = np.exp(-(d / 0.005) ** 2)
            hgt = hgt + 0.6 * g
            # lit from above: the band's upper half catches light, its lower half and the leather under it shade
            pix *= (1.0 + 0.10 * g + 0.14 * np.tanh(ds / 0.003) * g - 0.22 * np.exp(-((d - 0.0075) / 0.0013) ** 2)
                    - 0.12 * np.exp(-((-ds - 0.008) / 0.004) ** 2))[:, None]
        gilt = np.zeros(len(r))
        gl = lin_col(GILT, 0.8)
        if st["gilt"] >= 1:
            for f in st["bands"]:
                for sg in (-1, 1):
                    q = f * L + sg * (0.0068 + st["gilt_off"])
                    gilt = np.maximum(gilt, np.exp(-((s - q) / 0.0011) ** 2))
                    if st["gilt2"]:
                        gilt = np.maximum(gilt, 0.8 * np.exp(-((s - q - sg * 0.0035) / 0.0008) ** 2))
            if st["head_fillet"]:
                for q in (L - 0.011, 0.009):
                    gilt = np.maximum(gilt, np.exp(-((s - q) / 0.0010) ** 2))
        pans = sorted(st["bands"], reverse=True)
        if st["gilt"] >= 2 and len(pans) >= 2:
            # a small tool in the middle of each panel without a lettering piece: four dots round a centre
            lab = {k for (k, _) in st["labels"]}
            for k in range(len(pans) - 1):
                if k in lab:
                    continue
                pc = (pans[k] + pans[k + 1]) / 2 * L
                du, ds = (tt - 0.5) * wid, s - pc
                for (ou, os_) in ((0, 0), (0.005, 0), (-0.005, 0), (0, 0.007), (0, -0.007)):
                    gilt = np.maximum(gilt, np.exp(-(((du - ou) / 0.0016) ** 2 + ((ds - os_) / 0.0016) ** 2)))
        # lettering pieces: panel k from the head (between bands k and k + 1 counted from the top)
        for (k, lc) in st["labels"]:
            if lc == "ink":
                # vellum: an inked title, a few dark strokes high on the spine
                inside = (s < 0.86 * L) & (s > 0.70 * L) & (tt > 0.22) & (tt < 0.78)
                stroke = inside & ((np.floor(s * 260 + b["ph"]) % 3) == 0) & (fine > 0.35)
                pix[stroke] = pix[stroke] * 0.35
                continue
            if len(pans) < k + 2:
                continue
            top, bot = pans[k] * L - 0.0075, pans[k + 1] * L + 0.0075
            if top - bot < 0.012:
                continue
            inside = (s < top) & (s > bot) & (tt > 0.10) & (tt < 0.90)
            pix[inside] = lin_col(lc, 0.85)[None, :] * ((0.85 + 0.3 * large[inside]) * shade[inside] * 1.1)[:, None]
            rough[inside] = 0.50
            # the title: one or two lines of gilt "letters" (dashes) across the piece
            nl = 2 if top - bot > 0.03 else 1
            for li in range(nl):
                cy = bot + (top - bot) * ((li + 1) / (nl + 1))
                row = np.exp(-((s - cy) / 0.0016) ** 2)
                cell = np.floor((tt - 0.1) * 11 + b["ph"] * (li + 1)).astype(np.int64)
                on = ((cell * 2654435761 + int(b["ph"] * 1000)) % 7) < 5
                mask = inside & on & (tt > 0.2) & (tt < 0.8)
                gilt = np.maximum(gilt, np.where(mask, row, 0.0))
        # gilt, worn in patches
        worn = np.clip(1.4 * (0.35 + 0.65 * med) - 0.25 * large, 0.0, 1.0)
        gm = gilt * worn * 0.95
        pix = pix * (1 - gm)[:, None] + gl[None, :] * ((0.75 + 0.35 * curve) * (0.85 + 0.3 * fine) * gm)[:, None]
        rough = np.where(gm > 0.3, 0.38, rough)
        # worn edges and caps: the leather rubbed lighter and greyer
        ew = np.maximum(np.exp(-(tt / 0.07) ** 2), np.exp(-((1 - tt) / 0.07) ** 2))
        cap = np.maximum(np.exp(-((L - s) / 0.006) ** 2), np.exp(-(s / 0.005) ** 2))
        wear = np.clip((ew * 0.7 + cap) * np.clip(1.8 * large - 0.4, 0, 1) + 0.25 * cap, 0, 1) * (0.25 if vel else 0.55)
        grey = (pix @ LUM)[:, None] * np.array([1.08, 1.0, 0.9])[None, :]
        pix = pix * (1 - wear)[:, None] + (grey * 1.35) * wear[:, None]
        pix *= np.where(L - s < 0.0035, 0.78, 1.0)[:, None]
        pix *= np.where(s < 0.0025, 0.85, 1.0)[:, None]
        hgt = hgt * np.clip(np.minimum((L - s) / 0.003, s / 0.002), 0.3, 1.0)
        ao = 0.90 + 0.10 * np.sin(np.pi * tt)
        if cov is None:
            self.col[r, c] = pix
            self.hgt[r, c] = hgt
            self.ao[r, c] = ao
            self.rough[r, c] = rough
        else:
            a = cov
            self.col[r, c] = self.col[r, c] * (1 - a)[:, None] + pix * a[:, None]
            self.hgt[r, c] = self.hgt[r, c] * (1 - a) + hgt * a
            self.ao[r, c] = self.ao[r, c] * (1 - a) + ao * a
            self.rough[r, c] = self.rough[r, c] * (1 - a) + rough * a
        self.occ[r, c] = True

    def upright(self, it):
        c0, c1 = int(round(it["x0"] * PXU)), int(round(it["x1"] * PXU))
        top = int(round(it["h"] * PXV))
        if c1 <= c0 or top <= 0:
            return
        rr, cc = np.meshgrid(np.arange(top), np.arange(c0, c1), indexing="ij")
        r, c = rr.ravel(), cc.ravel() % W
        t = (cc.ravel() - c0 + 0.5) / (c1 - c0)
        s = (r + 0.5) / PXV
        self.spine(r, c, t, s, it["h"], it["x1"] - it["x0"], it)

    def horizontal(self, b, x0, x1, y0, y1):
        """A book lying flat, spine out: a horizontal strip (the spine's length along u, its width up v)."""
        c0, c1 = int(round(x0 * PXU)), int(round(x1 * PXU))
        r0, r1 = int(round(y0 * PXV)), int(round(y1 * PXV))
        if c1 <= c0 or r1 <= r0:
            return
        rr, cc = np.meshgrid(np.arange(r0, min(r1, BH)), np.arange(c0, c1), indexing="ij")
        r, c = rr.ravel(), cc.ravel() % W
        t = (r1 - rr.ravel() - 0.5) / (r1 - r0)                    # across the spine (top edge = 0)
        s = (cc.ravel() - c0 + 0.5) / PXU                            # along the spine from its tail (left)
        self.spine(r, c, t, s, x1 - x0, y1 - y0, b)

    def bookend(self, it):
        c0, c1 = int(round(it["x0"] * PXU)), int(round(it["x1"] * PXU))
        top = int(round(it["h"] * PXV))
        rr, cc = np.meshgrid(np.arange(top), np.arange(c0, c1), indexing="ij")
        r, c = rr.ravel(), cc.ravel() % W
        t = (cc.ravel() - c0 + 0.5) / (c1 - c0)
        self.col[r, c] = lin_col(BOOKEND, 1.0)[None, :] * ((0.8 + 0.4 * self.med[r, c]) * (0.75 + 0.25 * np.sin(np.pi * t)))[:, None]
        self.hgt[r, c] = 0.35 * np.sin(np.pi * t) ** 0.3
        self.ao[r, c] = 0.9
        self.rough[r, c] = 0.35
        self.occ[r, c] = True

    def lean(self, it):
        th = it["th"]
        ax = np.array([math.sin(th), math.cos(th)])       # along the book (tail -> head)
        bx = np.array([-math.cos(th), math.sin(th)])      # across (right face -> left face)
        aa = 1.0 / PXU
        for b in it["books"]:
            L, w, xr = b["L"], b["w"], b["xr"]
            o = np.array([xr, 0.0])
            pts = [o, o + L * ax, o + w * bx, o + L * ax + w * bx]
            xs, ys = [p[0] for p in pts], [p[1] for p in pts]
            c0, c1 = int(math.floor(min(xs) * PXU)) - 1, int(math.ceil(max(xs) * PXU)) + 1
            r0, r1 = max(0, int(math.floor(min(ys) * PXV))), min(BH - 1, int(math.ceil(max(ys) * PXV)) + 1)
            rr, cc = np.meshgrid(np.arange(r0, r1 + 1), np.arange(c0, c1 + 1), indexing="ij")
            px = (cc + 0.5) / PXU - xr
            py = (rr + 0.5) / PXV
            s = px * ax[0] + py * ax[1]
            q = px * bx[0] + py * bx[1]
            cov = np.clip(np.minimum(s, L - s) / aa + 0.5, 0, 1) * np.clip(np.minimum(q, w - q) / aa + 0.5, 0, 1)
            m = cov > 0.01
            if not m.any():
                continue
            t = 1.0 - np.clip(q[m] / w, 0, 1)            # left face (q = w) -> t = 0
            self.spine(rr[m], cc[m] % W, t, np.clip(s[m], 0, L), L, w, b, cov=cov[m])

    def finish(self):
        # cracks: background pixels with books close on both sides read as the dark gap between two spines
        occ = self.occ
        left = np.zeros_like(occ)
        right = np.zeros_like(occ)
        for k in (1, 2, 3):
            left |= np.roll(occ, k, axis=1)
            right |= np.roll(occ, -k, axis=1)
        crack = (~occ) & left & right
        self.ao[crack] = 0.38
        self.col[crack] *= 0.7
        # the board above shades the top of the row; the board under the books a thin contact line
        v = (np.arange(BH) + 0.5) / BH
        self.ao *= (np.clip(0.72 + 0.28 * (1.0 - v) / 0.22, 0.72, 1.0) ** 0.8)[:, None]
        self.ao[:3] *= 0.65


def make_band(bi):
    b = Band(bi)
    items = layout(bi)
    for it in items:
        if it["kind"] == "book":
            b.upright(it)
        elif it["kind"] == "bookend":
            b.bookend(it)
    for it in items:
        if it["kind"] == "flat":
            for bk in it["books"]:
                b.horizontal(bk, bk["x0"], bk["x1"], bk["y0"], bk["y1"])
        elif it["kind"] == "lean":
            b.lean(it)
        elif it["kind"] == "lay":
            b.horizontal(it, it["x0"], it["x1"], it["base"], it["h"])
    b.finish()
    return b, items


def blocks(items):
    """bpal.BOOK_BLOCKS rows for one band: (u0, u1, top as a fraction of the row, kind, base fraction); kind 0 upright
    book or bookend, 1 flat stack, 2 leaning group (no block: the texture on the cell's back shows it), 3 a book laid on
    top of others (from base to top)."""
    out = []
    for it in items:
        k = {"book": 0, "bookend": 0, "flat": 1, "lean": 2, "lay": 3}[it["kind"]]
        a, b = int(round(it["x0"] * PXU)) / PXU, int(round(it["x1"] * PXU)) / PXU
        top = round(it["h"] * PXV) / BH if k != 2 else 0.0
        base = round(it["base"] * PXV) / BH if k == 3 else 0.0
        out.append((round(a, 4), round(min(b, BOOK_SPAN), 4), round(top, 3), k, round(base, 3)))
    out.sort()
    return out


def normals(height):
    gx = np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)       # u wraps
    gy = np.gradient(height, axis=0)
    s = 2.5
    n = np.dstack([-gx * s, -gy * s, np.ones_like(height)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n


def pad_band(a):
    """(BH, W, ...) -> (BAND_PX, W, ...): the band's bottom row repeated PAD times under it, its top row above it."""
    return np.concatenate([np.repeat(a[:1], PAD, axis=0), a, np.repeat(a[-1:], PAD, axis=0)], axis=0)


def save(path, rgba, colorspace):
    import bpy
    h, w = rgba.shape[:2]
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=True, float_buffer=False)
    img.colorspace_settings.name = colorspace
    img.pixels.foreach_set(np.ascontiguousarray(rgba, dtype=np.float32).ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    print("WROTE", path)


def box_down(a, f):
    h, w = a.shape[:2]
    return a[:h // f * f, :w // f * f].reshape(h // f, f, w // f, f, -1).mean(axis=(1, 3))


def wall_preview(atlas):
    """A wall of bookcase cells (1.48 m bays, 0.5 m pitch) with bshapes.bookcase's band rule (rows 0-1 folios, above
    quartos / octavos), each cell at a hashed u offset and mirror, 128 px/m, dark frame (bottom-up rows)."""
    ppm = 128
    cw, ch = int(1.48 * ppm), int(0.45 * ppm)
    fw, fb = int(0.12 * ppm), int(0.05 * ppm)
    ncol, nrow = 9, 14
    img = np.zeros((nrow * (ch + fb) + fb, ncol * (cw + fw) + fw, 3))
    img[:] = srgb_to_lin(hexc("#4C4239")) * 0.9
    h = 12345
    for i in range(ncol):
        for j in range(nrow):
            h = (h * 1103515245 + 12345) & 0x7FFFFFFF
            uoff = (h % 997) / 997.0
            cand = (0, 1) if j < 2 else (2, 3)
            band = cand[(h >> 16) % len(cand)]
            sg = -1.0 if (h >> 9) & 1 else 1.0
            u = (uoff + sg * (np.arange(cw) / ppm) / BOOK_SPAN) % 1.0
            v = band * BAND_PX + PAD + (np.arange(ch) + 0.5) / ch * BH
            cell = atlas[np.clip(v.astype(int), 0, ATLAS_H - 1)][:, np.clip((u * W).astype(int), 0, W - 1)]
            y0, x0 = fb + j * (ch + fb), fw + i * (cw + fw)
            img[y0:y0 + ch, x0:x0 + cw] = cell
    return img


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if "--layout" in argv:
        for bi in range(NBANDS):
            print("BAND", bi, blocks(layout(bi)))
        return
    out = os.path.join(ROOT, argv[argv.index("--out") + 1]) if "--out" in argv else os.path.join(ROOT, "Assets/_Project/Art/Textures/Boullee")
    col = np.zeros((ATLAS_H, W, 3))
    ao = np.zeros((ATLAS_H, W))
    rough = np.zeros((ATLAS_H, W))
    nrm = np.zeros((ATLAS_H, W, 3))
    for bi in range(NBANDS):
        b, items = make_band(bi)
        r0 = bi * BAND_PX
        col[r0:r0 + BAND_PX] = pad_band(b.col)
        ao[r0:r0 + BAND_PX] = pad_band(b.ao)
        rough[r0:r0 + BAND_PX] = pad_band(b.rough)
        nrm[r0:r0 + BAND_PX] = pad_band(normals(b.hgt))
        print(f"BAND {bi} {BANDS[bi]['name']}: {sum(1 for x in items if x['kind'] == 'book')} books, "
              f"{len(blocks(items))} blocks")
    f = 1.0 / np.percentile(col, 99.8)
    inner = np.concatenate([col[bi * BAND_PX + PAD:(bi + 1) * BAND_PX - PAD] for bi in range(NBANDS)], axis=0)
    mean = inner.reshape(-1, 3).mean(axis=0)
    tint = lin_to_srgb(np.full(3, TARGET_MEAN / f))
    print("BOOKS tint #%02X%02X%02X" % tuple(int(round(c * 255)) for c in tint),
          "bake albedo (linear) (%.4f, %.4f, %.4f)" % tuple(mean), f"scale {f:.3f}")
    os.makedirs(out, exist_ok=True)
    save(os.path.join(out, "TEX_Boullee_Books.png"), np.dstack([lin_to_srgb(col * f), rough]), "sRGB")
    save(os.path.join(out, "TEX_Boullee_Books_N.png"),
         np.dstack([nrm[:, :, 0] * 0.5 + 0.5, nrm[:, :, 1] * 0.5 + 0.5, ao, np.ones_like(ao)]), "Non-Color")
    if "--preview" in argv:
        pv = os.path.join(ROOT, argv[argv.index("--preview") + 1])
        os.makedirs(pv, exist_ok=True)
        shown = col * ao[:, :, None]                                   # as the shader shows it (albedo x trim AO)
        half = lin_to_srgb(box_down(shown, 2))
        save(os.path.join(pv, "books_preview.png"), np.dstack([half, np.ones(half.shape[:2])]), "sRGB")
        cs = lin_to_srgb(np.concatenate([shown[bi * BAND_PX:(bi + 1) * BAND_PX, 0:1400] for bi in range(NBANDS)], axis=0))
        save(os.path.join(pv, "books_crop100.png"), np.dstack([cs, np.ones(cs.shape[:2])]), "sRGB")
        wp = lin_to_srgb(wall_preview(shown))
        save(os.path.join(pv, "books_wall_preview.png"), np.dstack([wp, np.ones(wp.shape[:2])]), "sRGB")


if __name__ == "__main__":
    main()
