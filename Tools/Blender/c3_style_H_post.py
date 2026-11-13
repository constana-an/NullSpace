"""Post for chapter-3 concept H (cyanotype / architect's blueprint).

  python3 Tools/Blender/c3_style_H_post.py <prefix> <out.png> [--preview]

Same buffers as G (see c3_style_G_room.py). The frame is Prussian-blue sun-print paper; the room is drawn in white
technical line: line-weight hierarchy (silhouettes heavy, creases light, floor joints hairline), pale washes for tone,
section hatching on cut wall thickness, 45-degree hatching for cast shadows, construction lines running past corners,
dimension chains, a title block. The only colour is a red-pencil correction on H-1 and the sensor.
URP notes: lines/washes/hatching are one full-screen pass over depth + normals + id/stencil + shadow attenuation
(hatch = screen-space or triplanar line texture); construction / dimension lines are world-space line meshes.
"""
import math
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage as ndi

from c3_style_G_post import Buffers, downsample2, edge_sets, fbm, hexrgb, thicken

WHITE = hexrgb("#F2F6FB")
RED = hexrgb("#F0503F")
PAPER_DARK, PAPER_LIGHT = hexrgb("#1B3569"), hexrgb("#2D5494")
FONT_TECH = ("/System/Library/Fonts/Avenir Next Condensed.ttc", 0)
FONT_TECH_B = ("/System/Library/Fonts/Avenir Next Condensed.ttc", 2)
FONT_HAND = ("/System/Library/Fonts/Supplemental/Bradley Hand Bold.ttf", 0)


def font(spec, size):
    try:
        return ImageFont.truetype(spec[0], int(size), index=spec[1])
    except Exception:
        return ImageFont.truetype("/System/Library/Fonts/Supplemental/Arial Narrow.ttf", int(size))


class Sheet:
    """Annotation layer: white and red ink masks drawn with PIL in pixel space from 3D world coordinates."""

    def __init__(self, B):
        self.B = B
        self.white = Image.new("L", (B.w, B.h), 0)
        self.red = Image.new("L", (B.w, B.h), 0)
        self.s = B.w / 1920.0   # pixel scale vs 1080p

    def draw(self, red=False):
        return ImageDraw.Draw(self.red if red else self.white)

    def seg(self, a, b, width=1.0, val=255, red=False, dash=None):
        """3D segment, clipped against the near plane, drawn as a 2D line (optionally dashed)."""
        a, b = np.array(a, float), np.array(b, float)
        _, za = self.B.project(a)
        _, zb = self.B.project(b)
        za, zb, near = za[0], zb[0], 0.25
        if za < near and zb < near:
            return None
        if za < near:
            a = a + (b - a) * (near - za) / (zb - za)
        elif zb < near:
            b = b + (a - b) * (near - zb) / (za - zb)
        p, _ = self.B.project([a, b])
        wpx = max(1, int(round(width * self.s)))
        d = self.draw(red)
        if dash:
            L = np.linalg.norm(p[1] - p[0])
            on, off = dash[0] * self.s, dash[1] * self.s
            t = 0.0
            while t < L:
                t1 = min(t + on, L)
                d.line([tuple(p[0] + (p[1] - p[0]) * t / L), tuple(p[0] + (p[1] - p[0]) * t1 / L)], fill=val, width=wpx)
                t = t1 + off
        else:
            d.line([tuple(p[0]), tuple(p[1])], fill=val, width=wpx)
        return p

    def arrowhead(self, tip, tail, size=11, val=255, red=False):
        tip, tail = np.array(tip, float), np.array(tail, float)
        v = tip - tail
        n = np.linalg.norm(v)
        if n < 1e-3:
            return
        v /= n
        q = np.array([-v[1], v[0]])
        L, Wd = size * self.s, size * 0.32 * self.s
        pts = [tuple(tip), tuple(tip - v * L + q * Wd), tuple(tip - v * L - q * Wd)]
        self.draw(red).polygon(pts, fill=val)

    def label(self, text_, at, angle_deg=0.0, size=17, spec=FONT_TECH_B, val=255, red=False, offset=(0, 0), anchor="mm"):
        f = font(spec, size * self.s)
        bb = f.getbbox(text_)
        tw, th = bb[2] - bb[0] + 8, bb[3] - bb[1] + 8
        im = Image.new("L", (int(tw * 1.2) + 8, int(th * 2.2) + 8), 0)
        ImageDraw.Draw(im).text((im.width / 2, im.height / 2), text_, fill=val, font=f, anchor=anchor)
        im = im.rotate(angle_deg, resample=Image.BICUBIC, expand=True)
        x = int(at[0] + offset[0] * self.s - im.width / 2)
        y = int(at[1] + offset[1] * self.s - im.height / 2)
        tgt = self.red if red else self.white
        region = tgt.crop((x, y, x + im.width, y + im.height))
        tgt.paste(Image.fromarray(np.maximum(np.asarray(region), np.asarray(im))), (x, y))

    def dim(self, a, b, text_, ext_from=None, size=17, width=1.6, gap=0.0):
        """Dimension line a-b with arrowheads and the figure above the line (rotated to the line)."""
        p = self.seg(a, b, width)
        if p is None:
            return
        self.arrowhead(p[1], p[0])
        self.arrowhead(p[0], p[1])
        if ext_from:
            for (s, e) in ext_from:
                self.seg(s, e, 1.0, val=200)
        v = p[1] - p[0]
        ang = math.degrees(math.atan2(-v[1], v[0]))
        if ang > 90:
            ang -= 180
        elif ang < -90:
            ang += 180
        mid = (p[0] + p[1]) / 2
        nrm = np.array([math.sin(math.radians(ang)), math.cos(math.radians(ang))]) * -1
        self.label(text_, mid + nrm * (13 + gap) * self.s, ang, size=size)

    def mask(self, red=False):
        return np.asarray(self.red if red else self.white, float) / 255.0


def hand_circle(sheet, center, r, red=True, width=2.6, seed=1):
    """A red-pencil ellipse on the floor: one-and-a-bit turns, wobbling radius, overshooting start."""
    rng = np.random.default_rng(seed)
    n = 90
    a0 = rng.uniform(0, 2 * math.pi)
    pts = []
    for i in range(n + 12):
        a = a0 + 2 * math.pi * i / n * 1.08
        rr = r * (1 + 0.06 * math.sin(3 * a + 1.3) + 0.03 * math.sin(7 * a)) * (1 + 0.04 * i / n)
        pts.append((center[0] + rr * math.cos(a), center[1] + rr * math.sin(a), 0.01))
    p, z = sheet.B.project(pts)
    if (z < 0.3).any():
        return None
    sheet.draw(red).line([tuple(q) for q in p], fill=255, width=max(1, int(width * sheet.s)), joint="curve")
    return p


def post_H(prefix, out, preview):
    B = Buffers(prefix)
    S = B.scene
    h, w = B.h, B.w
    cls = B.cls
    Wr, Dr, Hr, OP, T = S["W"], S["D"], S["H"], S["OPEN"], S["T"]
    yy, xx = np.mgrid[0:h, 0:w]

    # --- cyanotype paper: Prussian blue, uneven sun-print exposure, paper fibre, brushed darker edges
    low = fbm(h, w, [w / 5, w / 14], seed=11, amps=[1.0, 0.5])
    mid = fbm(h, w, [w / 60], seed=12)
    t = np.clip(0.55 + 0.16 * low + 0.05 * mid - 0.12 * (yy / h - 0.5), 0, 1)
    paper = PAPER_DARK + (PAPER_LIGHT - PAPER_DARK) * t[..., None]
    rng = np.random.default_rng(13)
    f1 = ndi.gaussian_filter(rng.standard_normal((h, w)), (0.7, 7 * w / 1920))
    f2 = ndi.gaussian_filter(rng.standard_normal((h, w)), (7 * w / 1920, 0.7))
    fib = (f1 / f1.std() + f2 / f2.std()) * 0.5
    paper *= (1 + 0.035 * fib + 0.02 * fbm(h, w, [0.8], seed=14))[..., None]
    ex, ey = np.minimum(xx, w - 1 - xx) / w, np.minimum(yy, h - 1 - yy) / h
    edge = np.clip(np.minimum(ex * 9, ey * 6), 0, 1) ** 0.6
    brush = 0.82 + 0.18 * edge + 0.05 * fbm(h, w, [w / 90], seed=15) * (1 - edge)
    paper *= brush[..., None]
    img = paper

    def ink(m, a=1.0, col=WHITE):
        nonlocal img
        k = np.clip(m * a, 0, 1)[..., None]
        img = img + (col - img) * k

    ext = cls["ext"] | B.sky
    interior = ~ext
    nz = B.n[..., 2]
    floor = interior & (nz > 0.6)
    ceil = interior & (nz < -0.6)
    wall = interior & ~floor & ~ceil

    # --- washes (tone from light only, never shading gradients): key lamp gives a soft pale wash
    k = np.clip(B.key / 0.25, 0, 1) ** 0.5
    wash = np.zeros((h, w))
    wash[floor] = 0.07 + 0.06 * k[floor]
    wash[wall] = 0.04 + 0.07 * k[wall]
    wash[ceil] = 0.025
    wash[cls["plate"]] = 0.16
    wash[cls["prop"]] = 0.05 + 0.08 * k[cls["prop"]]
    ink(ndi.gaussian_filter(wash, 0.7))

    # --- hatching: cast shadows 45 deg, section cuts cross-hatched (poché), sealed leaf in red
    s2 = w / 1920
    def hatch(period, angle, width=1.0):
        a = math.radians(angle)
        u = xx * math.cos(a) + yy * math.sin(a)
        return (np.mod(u, period * s2) < width * s2).astype(float)
    shadow = interior & (B.key < 0.002) & ~ceil & ~cls["glow"] & ~cls["letter"] & ~cls["cut"]
    shadow = ndi.binary_opening(shadow, iterations=2)
    ink(shadow * hatch(7, 45, 1.1), 0.38)
    cutm = cls["cut"]
    ink(cutm * np.maximum(hatch(4.5, 45, 1.1), hatch(4.5, -45, 1.1)), 0.55)
    seal = cls["seal"]
    ink(seal * hatch(11, 45, 1.1), 0.32, RED)

    # --- sun shaft: translucent white wedge + ray lines + outline
    sh = B.shaft
    ink(ndi.gaussian_filter(sh.astype(float), 1.0), 0.17)
    patch = interior & (B.sun > 0.002) & ~cls["glow"]
    ink(patch, 0.32)
    sheet = Sheet(B)
    sx, sy, half = S["skylight"]
    sun = np.array(S["sun"])
    rays = Sheet(B)
    tL = Hr / -sun[2]
    for i, u in enumerate(np.linspace(-half * 0.9, half * 0.9, 5)):
        for j, v in enumerate(np.linspace(-half * 0.9, half * 0.9, 5)):
            if (i + j) % 2:
                continue
            top = np.array([sx + u, sy + v, Hr])
            rays.seg(top, top + sun * tL, 1.2, dash=(26, 9))
    shm = ndi.binary_dilation(sh, iterations=3)
    ink(rays.mask() * shm, 0.55)
    ink(thicken(sh & ~ndi.binary_erosion(sh), 1), 0.75)

    # --- membrane: the brightest, purest white on the sheet, with a soft bloom
    g = cls["glow"]
    ink(ndi.gaussian_filter(g.astype(float), 14 * s2), 0.45)
    ink(g, 1.0)

    # --- lettering on plates / floor stencil: solid white
    ink(cls["letter"], 0.95)

    # --- line work with weight hierarchy
    E = edge_sets(B)
    floor_joint = E["mat"] & cls["floor"] & ~E["sil"]
    heavy = E["sil"] & ~ext
    light = (E["crease"] | E["mat"]) & ~floor_joint & ~ext & ~E["sil"]
    extl = (E["sil"] | E["crease"] | E["mat"]) & ext & ~B.sky
    it = 0 if preview else 1
    acc = ndi.binary_dilation(cls["accent"] | cls["sensor"] | cls["seal"], iterations=3)
    L_heavy = thicken(heavy, it + 1)
    L_light = thicken(light, it)
    L_joint = thicken(floor_joint, max(it - 1, 0))
    L_ext = thicken(extl, max(it - 1, 0))
    ink(L_joint & ~acc, 0.42)
    ink(L_ext, 0.7)
    ink(L_light & ~acc, 0.78)
    ink(L_heavy & ~acc, 0.95)
    ink((L_heavy | L_light) & acc, 0.95, RED)
    ink(cls["accent"] | cls["sensor"], 0.22, RED)

    # --- construction lines running past the corners (thin, a draughtsman's set-up)
    ov = 0.6
    for x in (-Wr / 2, Wr / 2):
        for y in (0.0, Dr):
            sheet.seg((x, y, -ov), (x, y, Hr + ov), 0.9, val=150)
    for z in (0.0, Hr):
        for x in (-Wr / 2, Wr / 2):
            sheet.seg((x, -ov, z), (x, Dr + ov, z), 0.9, val=150)
        for y in (0.0, Dr):
            sheet.seg((-Wr / 2 - ov, y, z), (Wr / 2 + ov, y, z), 0.9, val=150)
    for xc in (-2.2, 2.2):
        for xe in (xc - OP / 2, xc + OP / 2):
            sheet.seg((xe, Dr - 0.02, -0.35), (xe, Dr - 0.02, OP + 0.45), 0.9, val=150)
        sheet.seg((xc - OP / 2 - 0.45, Dr - 0.02, OP), (xc + OP / 2 + 0.45, Dr - 0.02, OP), 0.9, val=150)
    y0, y1, z0, z1 = S["window"]
    for ye in (y0, y1):
        sheet.seg((-Wr / 2 + 0.02, ye, z0 - 0.4), (-Wr / 2 + 0.02, ye, z1 + 0.4), 0.9, val=150)
    for ze in (z0, z1):
        sheet.seg((-Wr / 2 + 0.02, y0 - 0.4, ze), (-Wr / 2 + 0.02, y1 + 0.4, ze), 0.9, val=150)
    # centre line through the skylight and sensor (chain line)
    sheet.seg((sx, sy, Hr + 0.3), (S["sensor"][0], S["sensor"][1], 0.0), 1.0, val=170, dash=(30, 8))

    # --- dimension chains on the North wall
    yN = Dr - 0.03
    zc, zo = 3.2, 3.5
    xs = [-Wr / 2, -2.2 - OP / 2, -2.2 + OP / 2, 2.2 - OP / 2, 2.2 + OP / 2, Wr / 2]
    for xa, xb in zip(xs[:-1], xs[1:]):
        sheet.dim((xa, yN, zc), (xb, yN, zc), f"{round((xb - xa) * 1000)}")
    for xe in xs:
        sheet.seg((xe, yN, (OP + 0.1) if abs(xe) < Wr / 2 else 2.9), (xe, yN, zo + 0.1), 0.9, val=190)
    sheet.dim((-Wr / 2, yN, zo), (Wr / 2, yN, zo), f"{round(Wr * 1000)}")
    sheet.dim((-3.78, yN, 0.0), (-3.78, yN, Hr), f"{round(Hr * 1000)}")
    sheet.dim((3.75, yN, 0.0), (3.75, yN, OP), f"{round(OP * 1000)}")
    # floor depth along the West wall
    sheet.dim((-Wr / 2 + 0.35, 0.3, 0.01), (-Wr / 2 + 0.35, Dr, 0.01), f"{round(Dr * 1000)}")

    # --- red-pencil corrections: circle the sensor, flag H-1
    sxn, syn = S["sensor"]
    pc = hand_circle(sheet, (sxn, syn), 0.7, seed=3)
    if pc is not None:
        right = pc[np.argmax(pc[:, 0])]
        tip = right + np.array([8, -4]) * sheet.s
        tail = tip + np.array([70, -46]) * sheet.s
        lab = tail + np.array([66, -10]) * sheet.s
        if lab[0] > w * 0.62 and lab[1] > h * 0.7:     # would hit the title block: write it on the left instead
            left = pc[np.argmin(pc[:, 0])]
            tip = left + np.array([-8, -4]) * sheet.s
            tail = tip + np.array([-60, -100]) * sheet.s
            lab = tail + np.array([-66, -12]) * sheet.s
        sheet.draw(True).line([tuple(tail), tuple(tip)], fill=255, width=max(1, int(2.2 * sheet.s)))
        sheet.label("light sensor", lab, -4, size=24, spec=FONT_HAND, red=True)
    pH1, zH1 = B.project([[-2.2 - OP / 2 + 0.2, Dr, 0.35]])
    if zH1[0] > 0.3:
        tip = pH1[0]
        tail = tip + np.array([-80, -70]) * sheet.s
        sheet.draw(True).line([tuple(tail), tuple(tip)], fill=255, width=max(1, int(2.2 * sheet.s)))
        sheet.arrowhead(tip, tail, size=13, red=True)
        sheet.label("sealed!", tail + np.array([-30, -18]) * sheet.s, 4, size=26, spec=FONT_HAND, red=True)
    # sun label on the shaft
    mid3 = np.array([sx, sy, Hr]) + sun * tL * 0.42
    pm, zm = B.project([mid3])
    if zm[0] > 0.3:
        elev = math.degrees(math.asin(-sun[2]))
        tip = pm[0] + np.array([18, 0]) * sheet.s
        tail = tip + np.array([60, -30]) * sheet.s
        sheet.draw().line([tuple(tip), tuple(tail), tuple(tail + np.array([70, 0]) * sheet.s)], fill=230,
                          width=max(1, int(1.2 * sheet.s)))
        sheet.label(f"SUN  {elev:.0f}°", tail + np.array([36, -14]) * sheet.s, 0, size=17)

    # --- sheet border, north arrow, title block (in output-relative units)
    dr = sheet.draw()
    m1, m2 = int(0.018 * w), int(0.024 * w)
    dr.rectangle([m1, m1, w - m1, h - m1], outline=200, width=max(1, int(1.0 * s2)))
    dr.rectangle([m2, m2, w - m2, h - m2], outline=235, width=max(1, int(2.4 * s2)))
    tbw, tbh = int(0.29 * w), int(0.115 * w)
    x1, y1b = w - m2, h - m2
    x0, y0b = x1 - tbw, y1b - tbh
    tb = Image.new("L", (w, h), 0)
    td = ImageDraw.Draw(tb)
    td.rectangle([x0, y0b, x1, y1b], fill=255)
    tbmask = np.asarray(tb, float) / 255
    tbm = tbmask > 0
    img = img * (1 - 0.55 * tbmask[..., None]) + PAPER_DARK * 0.55 * tbmask[..., None]   # block reads as clean paper
    dr.rectangle([x0, y0b, x1, y1b], outline=235, width=max(1, int(2.0 * s2)))
    r1 = y0b + int(tbh * 0.46)
    r2 = y0b + int(tbh * 0.73)
    dr.line([(x0, r1), (x1, r1)], fill=210, width=max(1, int(1.2 * s2)))
    dr.line([(x0, r2), (x1, r2)], fill=210, width=max(1, int(1.2 * s2)))
    c1 = x0 + int(tbw * 0.36)
    c2 = x0 + int(tbw * 0.68)
    dr.line([(c1, r1), (c1, y1b)], fill=210, width=max(1, int(1.2 * s2)))
    dr.line([(c2, r1), (c2, y1b)], fill=210, width=max(1, int(1.2 * s2)))
    pad = int(10 * s2)
    dr.text((x0 + pad, y0b + pad), "NULL SPACE — SHEET C3-H", fill=245, font=font(FONT_TECH_B, 30 * s2))
    shot = "1" if "shot1" in prefix else "2"
    sub = "ROOM H · INTERIOR PERSPECTIVE, LOOKING NORTH" if shot == "1" else "ROOM H · NORTH WALL, DOORS H-1 / H-2"
    dr.text((x0 + pad, y0b + pad + int(38 * s2)), sub, fill=215, font=font(FONT_TECH, 17 * s2))
    small = font(FONT_TECH, 13 * s2)
    big = font(FONT_TECH_B, 18 * s2)
    for cx0, cap, val in ((x0, "SCALE", "1 : 50"), (c1, "DRAWING", f"C3-H / {shot} of 2"), (c2, "DATE", "13.11.2026")):
        dr.text((cx0 + pad, r1 + int(5 * s2)), cap, fill=170, font=small)
        dr.text((cx0 + pad, r1 + int(20 * s2)), val, fill=240, font=big)
    for cx0, cap, val in ((x0, "DIMENSIONS", "MILLIMETRES"), (c1, "LIGHT", "SUN / SENSOR S1"), (c2, "REV.", "B")):
        dr.text((cx0 + pad, r2 + int(5 * s2)), cap, fill=170, font=small)
        dr.text((cx0 + pad, r2 + int(20 * s2)), val, fill=240, font=big)
    # north arrow, bottom-left
    nax, nay, nr = m2 + int(60 * s2), h - m2 - int(64 * s2), int(30 * s2)
    dr.ellipse([nax - nr, nay - nr, nax + nr, nay + nr], outline=220, width=max(1, int(1.6 * s2)))
    dr.polygon([(nax, nay - nr - int(10 * s2)), (nax + int(10 * s2), nay + int(8 * s2)), (nax, nay + int(2 * s2)),
                (nax - int(10 * s2), nay + int(8 * s2))], fill=235)
    dr.text((nax, nay + nr + int(14 * s2)), "N", fill=235, font=font(FONT_TECH_B, 18 * s2), anchor="mm")

    # --- ink the annotation layers (slight bleed: white ink on wet sensitised paper)
    wm = sheet.mask()
    ink(ndi.gaussian_filter(wm, 0.6 * s2), 0.92)
    ink(ndi.gaussian_filter(sheet.mask(True), 0.6 * s2), 0.95, RED)

    # sun-print softness: the whole image very slightly diffused + a little exposure grain
    grain = 1 + 0.025 * fbm(h, w, [0.7], seed=21) * ~(ndi.binary_dilation(cls["glow"], iterations=2) & ~tbm)
    img = img * grain[..., None]
    img = downsample2(img)
    Image.fromarray((np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8)).save(out)
    print("wrote", out)


if __name__ == "__main__":
    post_H(sys.argv[1], sys.argv[2], "--preview" in sys.argv)
