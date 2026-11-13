"""Post for chapter-3 concept G (ligne claire comic). Also holds the buffer helpers used by c3_style_H_post.py.

  python3 Tools/Blender/c3_style_G_post.py <prefix> <out.png> [--preview]

Reads the buffers written by c3_style_G_room.py (<prefix>_albedo/_normal/_depth/_id/_cls/_light/_shaft.png and
<prefix>_scene.json). Every step is per-pixel or a small-kernel screen-space operation, i.e. one full-screen URP pass
(notes inline).
"""
import json
import sys

import cv2
import numpy as np
from PIL import Image
from scipy import ndimage as ndi

DEPTH_SCALE = 100.0
CLS = {
    "accent": (1, 0, 0), "glow": (1, 1, 0), "plate": (0, 1, 0), "letter": (0, 0, 1), "cut": (1, 0, 1),
    "seal": (0, 1, 1), "sensor": (0.5, 0, 0), "ext": (0, 0.5, 0), "floor": (0, 0, 0.5), "ceil": (0.5, 0.5, 0),
    "prop": (0.5, 0, 0.5),
}


# ------------------------------------------------------------------------------------------------ buffers

def load(path, linear=False):
    raw = cv2.imread(path, cv2.IMREAD_UNCHANGED)          # PIL truncates 48-bit PNGs to 8 bit
    if raw.ndim == 3:
        raw = raw[..., ::-1]
    a = raw.astype(np.float64) / (65535.0 if raw.dtype == np.uint16 else 255.0)
    if a.ndim == 2:
        a = a[..., None].repeat(3, -1)
    a = a[..., :3]
    if linear:
        a = np.where(a <= 0.04045, a / 12.92, ((a + 0.055) / 1.055) ** 2.4)
    return a


def to_srgb(a):
    a = np.clip(a, 0, 1)
    return np.where(a <= 0.0031308, a * 12.92, 1.055 * a ** (1 / 2.4) - 0.055)


def hexrgb(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])


class Buffers:
    def __init__(self, prefix):
        self.scene = json.load(open(f"{prefix}_scene.json"))
        self.albedo = to_srgb(load(f"{prefix}_albedo.png", linear=True))
        nc = (load(f"{prefix}_normal.png", linear=True) * 2 - 1) * np.array([1, 1, -1])  # Cycles camera space is +Z forward
        R = np.array(self.scene["cam_rot"])
        self.n_cam = nc
        self.n = nc @ R.T                       # world-space normal (URP: normal buffer * camera-to-world)
        d = load(f"{prefix}_depth.png", linear=True)[..., 0] * DEPTH_SCALE
        self.sky = d <= 1e-4
        self.depth = np.where(self.sky, 1e4, d)
        self.ids = load(f"{prefix}_id.png")
        c = load(f"{prefix}_cls.png", linear=True)
        names = list(CLS)
        vals = np.array([CLS[k] for k in names], float)
        dist = ((c[..., None, :] - vals[None, None]) ** 2).sum(-1)
        idx = dist.argmin(-1)
        ok = dist.min(-1) < 0.04
        self.cls = {k: ok & (idx == i) for i, k in enumerate(names)}
        li = load(f"{prefix}_light.png", linear=True)
        self.key, self.sun = li[..., 0], li[..., 1]
        self.shaft = load(f"{prefix}_shaft.png")[..., 0] > 0.5
        self.h, self.w = self.depth.shape

    # camera helpers -----------------------------------------------------------------------------------
    def focal(self):
        return self.scene["lens"] / self.scene["sensor_width"] * self.w

    def project(self, P):
        """World points (N, 3) -> pixel (N, 2) and view depth (N,). Blender camera looks along -Z."""
        P = np.atleast_2d(np.asarray(P, float))
        R = np.array(self.scene["cam_rot"])
        pc = (P - np.array(self.scene["cam_loc"])) @ R
        z = -pc[:, 2]
        f = self.focal()
        x = self.w / 2 + f * pc[:, 0] / np.maximum(z, 1e-6)
        y = self.h / 2 - f * pc[:, 1] / np.maximum(z, 1e-6)
        return np.stack([x, y], -1), z

    def view_dirs(self):
        R = np.array(self.scene["cam_rot"])
        f = self.focal()
        yy, xx = np.mgrid[0:self.h, 0:self.w]
        v = np.stack([(xx - self.w / 2) / f, -(yy - self.h / 2) / f, -np.ones_like(xx, float)], -1)
        v = v @ R.T
        return v / np.linalg.norm(v, axis=-1, keepdims=True)


def edge_sets(B, depth_rel=0.03, normal_cos=0.8):
    """Per-kind 1-px edges: 'sil' depth steps (silhouettes), 'crease' normal breaks, 'mat' id / class changes.
    URP: one full-screen pass sampling depth, normals and an id target at +1 px in x and y."""
    d, n, ids = B.depth, B.n_cam, B.ids
    cl = np.zeros(d.shape, int)
    for i, k in enumerate(CLS):
        cl[B.cls[k]] = i + 1
    out = {k: np.zeros(d.shape, bool) for k in ("sil", "crease", "mat")}
    for ax in (0, 1):
        dn = np.roll(d, -1, ax)
        near = np.minimum(d, dn)
        tests = {
            "sil": np.abs(d - dn) > depth_rel * near,
            "crease": (n * np.roll(n, -1, ax)).sum(-1) < normal_cos,
            "mat": (np.abs(ids - np.roll(ids, -1, ax)).sum(-1) > 0.02) | (cl != np.roll(cl, -1, ax)),
        }
        for k, t in tests.items():
            out[k] |= t & (d <= dn)
            out[k] |= np.roll(t & (dn < d), 1, ax)
    for k in out:
        out[k][-1, :] = out[k][:, -1] = False
        out[k][0, :] = out[k][:, 0] = False
    return out


def thicken(m, it):
    return ndi.binary_dilation(m, ndi.generate_binary_structure(2, 1), iterations=it) if it > 0 else m


def downsample2(a):
    h, w = a.shape[0] // 2 * 2, a.shape[1] // 2 * 2
    return a[:h, :w].reshape(h // 2, 2, w // 2, 2, *a.shape[2:]).mean(axis=(1, 3))


def fbm(h, w, scales, seed=0, amps=None):
    rng = np.random.default_rng(seed)
    out = np.zeros((h, w))
    for i, s in enumerate(scales):
        n = ndi.gaussian_filter(rng.standard_normal((h, w)), s, mode="wrap")
        n /= n.std() + 1e-9
        out += n * (amps[i] if amps else 1.0)
    return out


# ------------------------------------------------------------------------------------------------ G

INK = hexrgb("#1D1B20")


def post_G(prefix, out, preview):
    B = Buffers(prefix)
    h, w = B.h, B.w
    c = B.albedo.copy()
    cls = B.cls
    ext = cls["ext"] | B.sky
    interior = ~ext
    nx, ny, nz = B.n[..., 0], B.n[..., 1], B.n[..., 2]

    # --- one shade step + flat cast shadows (URP: shadow attenuation and N·L, both thresholded to 0/1)
    key_vis = B.key > 0.002
    face_shade = (nx < -0.6) | (nz < -0.6)
    lit = np.where(interior, key_vis & ~face_shade, B.sun > 0.002)
    lit |= cls["glow"] | cls["letter"] | cls["plate"]
    shade_mul = np.array([0.79, 0.80, 0.93])
    c = np.where(lit[..., None], c, c * shade_mul)
    # --- membrane: two flat tones, a pale-cyan rim and a white core (URP: distance-to-edge from the door's UV)
    g = cls["glow"]
    if g.any():
        dist = ndi.distance_transform_edt(g)
        core = dist > 0.22 * dist.max()
        c = np.where(g[..., None], hexrgb("#BFEDEB"), c)
        c = np.where(core[..., None], hexrgb("#FFFFF4"), c)
        ring = core & ~ndi.binary_erosion(core, iterations=max(1, w // 960))
    else:
        ring = np.zeros((h, w), bool)

    # --- sky: flat two-band Moebius sky + a few outlined flat clouds
    v = B.view_dirs()
    el = np.clip(v[..., 2], 0, 1)
    az = np.arctan2(v[..., 1], v[..., 0])
    t = np.clip((el - 0.02) / 0.16, 0, 1)
    sky_col = (1 - t[..., None]) * hexrgb("#F6E2B0") + t[..., None] * hexrgb("#79C6E2")
    band = (el > 0.05) & (el < 0.075)                   # a thin pale horizon band
    sky_col[band] = hexrgb("#F9EDCC")
    clouds = np.zeros((h, w), bool)
    for (a0, e0, ra, re) in ((2.95, 0.20, 0.10, 0.025), (3.12, 0.27, 0.07, 0.018), (2.80, 0.14, 0.06, 0.014),
                             (-3.05, 0.23, 0.09, 0.02)):
        da = np.angle(np.exp(1j * (az - a0)))
        clouds |= (da / ra) ** 2 + ((el - e0) / re) ** 2 < 1
    clouds &= B.sky
    sky_col[clouds] = hexrgb("#FFFBF0")
    c = np.where(B.sky[..., None], sky_col, c)

    # --- the shaft: flat pale-yellow wedge, outlined
    sh = B.shaft
    c = np.where(sh[..., None], 0.58 * c + 0.42 * hexrgb("#FFF09A"), c)

    # sun patch: flat pale yellow, no gradient
    patch = interior & (B.sun > 0.002) & ~cls["glow"]
    c = np.where(patch[..., None], 0.25 * c + 0.75 * hexrgb("#FFE47A"), c)


    # --- glass hint on the window: two comic glint strokes (projected onto the window plane)
    S = B.scene
    y0, y1, z0, z1 = S["window"]
    x = -S["W"] / 2 - S["T"] / 2
    glint = np.zeros((h, w), bool)
    from PIL import ImageDraw
    gi = Image.new("L", (w, h), 0)
    gd = ImageDraw.Draw(gi)
    lw = max(2, int(w / 640))
    for (ya, za, yb, zb) in ((y0 + 0.35, z1 - 0.15, y0 + 0.75, z1 - 0.55), (y0 + 0.55, z1 - 0.15, y0 + 1.05, z1 - 0.65),
                             (y1 - 0.5, z0 + 0.45, y1 - 0.25, z0 + 0.2)):
        p, zz = B.project([[x, ya, za], [x, yb, zb]])
        if (zz > 0.1).all():
            gd.line([tuple(p[0]), tuple(p[1])], fill=255, width=lw * 3)
    glint = np.asarray(gi) > 128
    glint &= (ext | B.sky) & ~ndi.binary_dilation(~(ext | B.sky), iterations=3)
    c = np.where(glint[..., None], 0.35 * c + 0.65 * hexrgb("#FFFFFF"), c)

    # --- contours: one uniform black line everywhere (URP: edge pass over depth / normals / id)
    E = edge_sets(B)
    floor_joint = E["mat"] & cls["floor"] & ~E["sil"]
    main = (E["sil"] | E["crease"] | E["mat"]) & ~floor_joint
    # cloud and shaft outlines
    main |= clouds & ~ndi.binary_erosion(clouds)
    main |= sh & ~ndi.binary_erosion(sh)
    c = np.where(ring[..., None], hexrgb("#8FD6D6"), c)
    it = 1 if preview else 2
    far = B.depth > 25
    lines = thicken(main & ~far, it) | thicken(main & far, max(it - 1, 0))
    joints = thicken(floor_joint, max(it - 1, 0))
    c = np.where(joints[..., None], 0.55 * c + 0.45 * hexrgb("#7A5426"), c)
    c = np.where(lines[..., None], INK, c)

    # --- printed paper: faint large-scale unevenness + fine grain (URP: a tiled paper texture multiply)
    paper = 1 - 0.018 * fbm(h, w, [w / 30], seed=3) - 0.012 * fbm(h, w, [0.8], seed=4)
    c = c * paper[..., None]
    c = downsample2(c)
    # comic panel: thin ink border and a narrow paper gutter (printed page)
    H2, W2 = c.shape[:2]
    gut, bw = int(W2 * 0.012), max(2, int(W2 / 640))
    c[:gut], c[-gut:], c[:, :gut], c[:, -gut:] = hexrgb("#F7F0DE"), hexrgb("#F7F0DE"), hexrgb("#F7F0DE"), hexrgb("#F7F0DE")
    c[gut:gut + bw, gut:-gut] = c[-gut - bw:-gut, gut:-gut] = INK
    c[gut:-gut, gut:gut + bw] = c[gut:-gut, -gut - bw:-gut] = INK
    Image.fromarray((np.clip(c, 0, 1) * 255 + 0.5).astype(np.uint8)).save(out)
    print("wrote", out)


if __name__ == "__main__":
    post_G(sys.argv[1], sys.argv[2], "--preview" in sys.argv)
