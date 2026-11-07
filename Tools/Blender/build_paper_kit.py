# NULL SPACE — Paper_v1 kit (chapter 3 "folded paper", ArtBible §16).
#
# Headless:  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -P Tools/Blender/build_paper_kit.py
#
# Same conventions and exporter as build_kit.py (imported from it; Unity coordinates, one FBX per module, flat normals,
# +Z = the module's front, bars run along +Y with the opening side at +X). Written next to the Art_v2 modules in
# Assets/_Project/Art/Models as SM_Paper_*.fbx; no existing module is touched.
#
# Collision honesty (S14 brief): bars and the rosette stay within 3 cm of their base surface (they sit on door-frame /
# wall collision); the ceiling / upper-wall folds are deep (up to 45 cm) and are only placed above 3 m by the style.
#
# Modules
#   SM_Paper_FoldBar     orange Reconfigurable frame bar: a paper strip folded into alternating triangles (ridge 3 cm),
#                        nominal 0.32 (across) x 1.0 (length) x 0.40 (through the wall); symmetric front / back.
#   SM_Paper_FoldFlap    a folded corner flap (triangle, tilted 3 cm), nominal 0.36 x 0.36.
#   SM_Paper_SolidBar    charcoal Fixed frame bar: a heavy flat board with 1 cm paper-thin chamfers, 0.42 x 1.0 x 0.40.
#   SM_Paper_Fold_A/B/C  2 x 2 m folded ceiling tiles (front +Z = towards the room), relief 0.20 / 0.32 / 0.45 m.
#   SM_Paper_WallFold    2 x 0.8 m upper-wall fold band, relief up to 0.25 m.
#   SM_Paper_Rosette     orange pleated rosette (axis disc), radius 1, 16 pleats, 2 cm relief.
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import build_kit as kit  # noqa: E402  (main() only runs when build_kit is the script itself)

OUT = kit.OUT


FACING = [(0, 0, 1)]  # current "front" direction for tri(); build_kit's rule: cross(b - a, c - a) points to the front


def tri(m, a, b, c, mat=0, facing=None):
    f = facing or FACING[0]
    ab = (b[0] - a[0], b[1] - a[1], b[2] - a[2])
    ac = (c[0] - a[0], c[1] - a[1], c[2] - a[2])
    n = (ab[1] * ac[2] - ab[2] * ac[1], ab[2] * ac[0] - ab[0] * ac[2], ab[0] * ac[1] - ab[1] * ac[0])
    if n[0] * f[0] + n[1] * f[1] + n[2] * f[2] < 0:
        b, c = c, b
    m.poly([a, b, c], mat)


def fold_bar(width=0.32, length=1.0, depth=0.40, ridge=0.03, segments=4):
    """Folded strip on both faces of a bar (x across, y along, z through the wall)."""
    m = kit.MeshData()
    x0, x1 = -width / 2, width / 2
    y0, y1 = -length / 2, length / 2
    for side in (1, -1):
        FACING[0] = (0, 0, side)
        zf = side * depth / 2
        pts_in, pts_out = [], []
        for i in range(segments + 1):
            y = y0 + (y1 - y0) * i / segments
            up = ridge if i % 2 == 0 else ridge * 0.35
            pts_in.append((x1, y, zf + side * up))      # opening side: the fold ridge
            pts_out.append((x0, y, zf + side * ridge * (0.15 if i % 2 else 0.6)))
        for i in range(segments):
            a, b, c, d = pts_out[i], pts_out[i + 1], pts_in[i + 1], pts_in[i]
            # two facet families (sub-mesh 0 / 1 = orange / light orange) so the folds read at a glance
            if i % 2 == 0:
                tri(m, a, b, c, 0); tri(m, a, c, d, 1)
            else:
                tri(m, a, b, d, 1); tri(m, b, c, d, 0)
    FACING[0] = (0, 0, 1)
    # paper-thin side walls (opening side and outer side) and end caps
    m.quad((x1, y0, -depth / 2), (x1, y1, -depth / 2), (x1, y1, depth / 2), (x1, y0, depth / 2))
    m.quad((x0, y1, -depth / 2), (x0, y0, -depth / 2), (x0, y0, depth / 2), (x0, y1, depth / 2))
    m.quad((x0, y1, depth / 2), (x1, y1, depth / 2), (x1, y1, -depth / 2), (x0, y1, -depth / 2))
    m.quad((x1, y0, depth / 2), (x0, y0, depth / 2), (x0, y0, -depth / 2), (x1, y0, -depth / 2))
    return m


def fold_flap(size=0.36, tilt=0.03):
    m = kit.MeshData()
    a, b, c = (0, 0, 0), (size, 0, tilt), (0, size, tilt)
    d = (size * 0.45, size * 0.45, tilt * 0.2)
    for f in ((0, 0, 1), (0, 0, -1)):  # both sides: the frame is seen from both rooms
        tri(m, a, b, d, 0, facing=f); tri(m, a, d, c, 1, facing=f); tri(m, d, b, c, 0, facing=f)
    return m


def solid_bar(width=0.42, length=1.0, depth=0.40, chamfer=0.01):
    m = kit.MeshData()
    x0, x1, y0, y1, z = -width / 2, width / 2, -length / 2, length / 2, depth / 2
    c = chamfer
    profile = [(x1, -z + c), (x1, z - c), (x1 - c, z), (x0 + c, z), (x0, z - c), (x0, -z + c), (x0 + c, -z), (x1 - c, -z)]
    # extrude_profile works in (x, z) along Y
    m.extrude_profile(profile, y0, y1)
    return m


def fold_tile(variant):
    """2 x 2 m ceiling tile; the base plane is z = 0, folds hang towards +Z (the room)."""
    m = kit.MeshData()
    h = 1.0
    corners = [(-h, -h, 0), (h, -h, 0), (h, h, 0), (-h, h, 0)]
    if variant == "A":   # off-centre pyramid
        apex = (0.25, -0.15, 0.20)
        for i in range(4):
            tri(m, corners[i], corners[(i + 1) % 4], apex)
    elif variant == "B":  # diagonal ridge with two half-pyramids
        r0, r1 = (-0.55, -0.45, 0.32), (0.5, 0.6, 0.18)
        p = corners
        tri(m, p[0], p[1], r0); tri(m, p[1], r1, r0); tri(m, p[1], p[2], r1)
        tri(m, p[2], p[3], r1); tri(m, p[3], r0, r1); tri(m, p[3], p[0], r0)
    else:                 # C: deep folded star (three apexes)
        e = [(0, -h, 0), (h, 0, 0), (0, h, 0), (-h, 0, 0)]
        apex = (0.1, 0.05, 0.45)
        mids = [(0.45, -0.5, 0.18), (0.5, 0.45, 0.25), (-0.45, 0.5, 0.15), (-0.5, -0.45, 0.28)]
        p = corners
        for i in range(4):
            tri(m, p[i], e[i], mids[i]); tri(m, e[i], p[(i + 1) % 4], mids[i])
            tri(m, p[(i + 1) % 4], e[(i + 1) % 4], mids[i])
            tri(m, mids[i], e[(i + 1) % 4], apex); tri(m, e[i], mids[i], apex)
    return m


def wall_fold(width=2.0, height=0.8, relief=0.25):
    """Upper-wall band: base plane z = 0 from y = 0 (bottom) to height, folds stand out towards +Z."""
    m = kit.MeshData()
    x0, x1 = -width / 2, width / 2
    b0, b1 = (x0, 0, 0), (x1, 0, 0)
    t0, t1 = (x0, height, 0), (x1, height, 0)
    k = (0.15, height * 0.62, relief)
    l = (-0.55, height * 0.8, relief * 0.5)
    tri(m, b0, b1, k); tri(m, b1, t1, k); tri(m, k, t1, l); tri(m, t1, t0, l)
    tri(m, t0, b0, l); tri(m, b0, k, l)
    return m


def rosette(radius=1.0, pleats=16, relief=0.02):
    m = kit.MeshData()
    centre = (0, 0, relief)
    for i in range(pleats):
        a0, a1 = 2 * math.pi * i / pleats, 2 * math.pi * (i + 1) / pleats
        r = radius if i % 2 == 0 else radius * 0.82
        p0 = (radius * math.cos(a0), radius * math.sin(a0), 0)
        p1 = (r * math.cos(a1), r * math.sin(a1), relief * (0.5 if i % 2 else 0))
        tri(m, centre, p0, p1)
    return m


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(OUT, exist_ok=True)
    modules = [
        ("SM_Paper_FoldBar", fold_bar()),
        ("SM_Paper_FoldFlap", fold_flap()),
        ("SM_Paper_SolidBar", solid_bar()),
        ("SM_Paper_Fold_A", fold_tile("A")),
        ("SM_Paper_Fold_B", fold_tile("B")),
        ("SM_Paper_Fold_C", fold_tile("C")),
        ("SM_Paper_WallFold", wall_fold()),
        ("SM_Paper_Rosette", rosette()),
    ]
    written = []
    two_tone = {"SM_Paper_FoldBar", "SM_Paper_FoldFlap"}
    for name, data in modules:
        obj = kit.to_blender(name, data, 2 if name in two_tone else 1)
        written.append(kit.export(obj))
        bpy.data.objects.remove(obj, do_unlink=True)
    print(f"[build_paper_kit] wrote {len(written)} modules to {OUT}")


main()
