# NULL SPACE — art kit v1 (Sprint 6A, VerticalSlice_v0.2_Plan §4.2 "Blender 模块件").
#
# Headless:  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -P Tools/Blender/build_kit.py
# Optional:  ... -P Tools/Blender/build_kit.py -- --out <folder>      (default Assets/_Project/Art/Models)
#
# Every module is authored in *Unity* coordinates (metres, +X right, +Y up, +Z = the module's "front", i.e. the side
# that faces into the room) and converted to Blender space only when the mesh is created (see U2B). One FBX per
# module, flat shaded, no materials baked in (the importer ignores them; slots only define sub-mesh order).
#
# Module conventions consumed by Assets/_Project/Scripts/Editor/ArtKit.cs:
#   * Every module is centred on its bounding box except the panels, whose front face is z = 0 (body behind it).
#   * Bars (frames) run along +Y; their "opening side" (the edge next to the hole, with the big inner bevel) is +X.
#   * Glyphs are single-sided quads facing +Z, baseline y = 0, cap height 1, left edge x = 0.
#   * Sub-mesh 0 is the body; modules with a second material slot (lamp diffuser, plinth top) put it in sub-mesh 1.
# Sizes snap to the 0.25 m grid; bevels are absolute (ArtKit stretches only the flat middle, so seams stay 2 cm).

import bpy
import bmesh
import math
import os
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "_Project", "Art", "Models")
if "--" in sys.argv:
    extra = sys.argv[sys.argv.index("--") + 1:]
    if "--out" in extra:
        OUT = os.path.abspath(extra[extra.index("--out") + 1])

SEAM_BEVEL = 0.01      # each panel edge: 1 cm wide chamfer -> a 2 cm groove between two panels (C-10)
SEAM_DEPTH = 0.007     # 35° off the face (not 45°: the facet must snap to the face's axis in SHD_Stylized_Flat)
PANEL_DEPTH = SEAM_DEPTH  # the chamfer is the whole panel: the backing slab closes the groove bottoms
FRAME_INNER_BEVEL = 0.035
FRAME_EDGE_BEVEL = 0.01


def U2B(v):
    """Unity (x, y, z) -> Blender (x', y', z') such that the FBX export below lands back on (x, y, z) in Unity.
    Verified on import (ArtKit checks that SM_Panel_2x2 has its body behind z = 0)."""
    x, y, z = v
    return (x, z, y)


# Whether U2B mirrors (det < 0): then Unity-front windings must be reversed to be Blender-front.
U2B_MIRRORS = True


# --------------------------------------------------------------------------------------------- mesh helpers

class MeshData:
    def __init__(self):
        self.verts = []
        self.faces = []   # (indices, material slot)

    def quad(self, a, b, c, d, mat=0):
        """Counter-clockwise when seen from the front (Unity convention: front = the side the normal points to)."""
        base = len(self.verts)
        self.verts += [a, b, c, d]
        self.faces.append(((base, base + 1, base + 2, base + 3), mat))

    def poly(self, pts, mat=0):
        base = len(self.verts)
        self.verts += list(pts)
        self.faces.append((tuple(range(base, base + len(pts))), mat))

    def box(self, mn, mx, mat=0, skip=()):
        x0, y0, z0 = mn
        x1, y1, z1 = mx
        if "+z" not in skip: self.quad((x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1), mat)
        if "-z" not in skip: self.quad((x1, y0, z0), (x0, y0, z0), (x0, y1, z0), (x1, y1, z0), mat)
        if "+x" not in skip: self.quad((x1, y0, z1), (x1, y0, z0), (x1, y1, z0), (x1, y1, z1), mat)
        if "-x" not in skip: self.quad((x0, y0, z0), (x0, y0, z1), (x0, y1, z1), (x0, y1, z0), mat)
        if "+y" not in skip: self.quad((x0, y1, z1), (x1, y1, z1), (x1, y1, z0), (x0, y1, z0), mat)
        if "-y" not in skip: self.quad((x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1), mat)

    def extrude_profile(self, profile, y0, y1, mat=0, caps=True):
        """profile: closed polygon in (x, z), counter-clockwise seen from +Y. Extruded along Y."""
        n = len(profile)
        for i in range(n):
            (ax, az), (bx, bz) = profile[i], profile[(i + 1) % n]
            # outward-facing side quad
            self.quad((bx, y0, bz), (ax, y0, az), (ax, y1, az), (bx, y1, bz), mat)
        if caps:
            self.poly([(x, y1, z) for (x, z) in reversed(profile)], mat)
            self.poly([(x, y0, z) for (x, z) in profile], mat)


def chamfered_rect(x0, x1, z0, z1, c_by_corner):
    """Rectangle (x, z) with a 45° chamfer of size c at each corner; corners: (+x+z, -x+z, -x-z, +x-z).
    Returned counter-clockwise when seen from +Y (i.e. x -> z rotation)."""
    cpp, cmp_, cmm, cpm = c_by_corner
    pts = []
    # going counter-clockwise seen from +Y means: +x-z corner -> +x+z -> -x+z -> -x-z  (x→ -z is clockwise...)
    # Unity is left-handed; seen from +Y looking down, +X right, +Z up on screen: CCW = +x-z, +x+z, -x+z, -x-z.
    pts += [(x1, z0 + cpm), (x1, z1 - cpp)] if cpm or cpp else [(x1, z0), (x1, z1)]
    if cpp: pts += [(x1 - cpp, z1)]
    if cmp_: pts += [(x0 + cmp_, z1), (x0, z1 - cmp_)]
    else: pts += [(x0, z1)]
    if cmm: pts += [(x0, z0 + cmm), (x0 + cmm, z0)]
    else: pts += [(x0, z0)]
    if cpm: pts += [(x1 - cpm, z0)]
    # remove consecutive duplicates
    clean = []
    for p in pts:
        if not clean or (abs(clean[-1][0] - p[0]) > 1e-6 or abs(clean[-1][1] - p[1]) > 1e-6):
            clean.append(p)
    if abs(clean[0][0] - clean[-1][0]) < 1e-6 and abs(clean[0][1] - clean[-1][1]) < 1e-6:
        clean.pop()
    return clean


def to_blender(name, data, slots=1):
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bverts = [bm.verts.new(U2B(v)) for v in data.verts]
    # Authored windings follow the right-hand rule towards the front; keep them unless U2B mirrors.
    for idx, mat in data.faces:
        try:
            f = bm.faces.new([bverts[i] for i in (reversed(idx) if U2B_MIRRORS else idx)])
            f.material_index = mat
            f.smooth = False
        except ValueError:
            pass  # duplicate face
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    for i in range(slots):
        mat = bpy.data.materials.get(f"Slot{i}") or bpy.data.materials.new(f"Slot{i}")
        obj.data.materials.append(mat)
    return obj


def export(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    path = os.path.join(OUT, obj.name + ".fbx")
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"MESH"},
        axis_forward="-Z", axis_up="Y", global_scale=1.0, apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True,
        mesh_smooth_type="FACE", use_mesh_modifiers=True, add_leaf_bones=False,
        bake_anim=False, path_mode="STRIP", embed_textures=False)
    return path


# --------------------------------------------------------------------------------------------- modules

def panel(w, h):
    """Wall / floor / ceiling panel: front face at z = 0 with a SEAM_BEVEL × SEAM_DEPTH chamfer on all four edges, down to
    z = -PANEL_DEPTH. No sides, no back: ArtKit closes it with the part's backing slab."""
    c = SEAM_BEVEL
    d = SEAM_DEPTH
    x0, x1, y0, y1 = -w / 2, w / 2, -h / 2, h / 2
    m = MeshData()
    # front
    m.quad((x0 + c, y0 + c, 0), (x1 - c, y0 + c, 0), (x1 - c, y1 - c, 0), (x0 + c, y1 - c, 0))
    # chamfers
    m.quad((x0, y0, -d), (x1, y0, -d), (x1 - c, y0 + c, 0), (x0 + c, y0 + c, 0))      # bottom
    m.quad((x0 + c, y1 - c, 0), (x1 - c, y1 - c, 0), (x1, y1, -d), (x0, y1, -d))      # top
    m.quad((x0, y0, -d), (x0 + c, y0 + c, 0), (x0 + c, y1 - c, 0), (x0, y1, -d))      # left
    m.quad((x1 - c, y0 + c, 0), (x1, y0, -d), (x1, y1, -d), (x1 - c, y1 - c, 0))      # right
    # No side faces: between two panels they would coincide and z-fight along every groove bottom.
    return m


def frame_bar(width, depth, length, inner_bevel, edge_bevel, flush=False):
    """A bar running along Y. Cross-section in (x, z): width along x (opening side = +x), depth along z (wall normal,
    symmetric front/back). The opening-side edges get the big inner bevel; the others a small edge bevel (none when
    flush, so a hatch ring keeps the slab's exact outer faces)."""
    e = 0.0 if flush else edge_bevel
    hx, hz = width / 2, depth / 2
    prof = chamfered_rect(-hx, hx, -hz, hz, (inner_bevel, e, e, inner_bevel))
    m = MeshData()
    m.extrude_profile(prof, -length / 2, length / 2)
    return m


def door_lining(length):
    """Door frame bar (2026-12-15, ch1 door pass): same 0.15 × 0.35 envelope as before, but stepped like the room's
    cornice: a lining (big bevel on the opening side +x) set 1.5 cm back, with a 4.5 cm fillet along the outer edge
    standing full depth. Under the outline the frame reads as two bands instead of one flat bar. The fillet's outer
    face sits 5 mm outside the lining's, so the two never share a plane (no z-fighting)."""
    return layered([
        (-0.070, 0.075, -0.160, 0.160, (FRAME_INNER_BEVEL, FRAME_EDGE_BEVEL, FRAME_EDGE_BEVEL, FRAME_INNER_BEVEL)),
        (-0.075, -0.030, -0.175, 0.175, (0.008, 0.0, 0.0, 0.008)),
    ], -length / 2, length / 2)


def door_jamb():
    return door_lining(2.35)


def door_head():
    """Lintel between the jambs (2.2 long, opening side +x = downwards once placed) plus a header cap that runs over
    both jambs (2.5 m) and stands 2.5 cm proud of both faces: reads as a lintel, not a fourth frame bar (C-11)."""
    return door_lining(2.2)


def door_head_cap():
    m = MeshData()
    # Runs along Y like every bar (ArtKit lays it along the wall tangent). x = across (top of the head = -x).
    m.extrude_profile(chamfered_rect(-0.035, 0.035, -0.2, 0.2, (0.012, 0.012, 0.012, 0.012)), -1.25, 1.25)
    return m


def door_sill():
    """Threshold strip: 2.2 wide, 1.2 cm proud of the floor, full frame depth; same colour as the frame."""
    m = MeshData()
    m.extrude_profile(chamfered_rect(-0.006, 0.006, -0.175, 0.175, (0.004, 0.004, 0.004, 0.004)), -1.1, 1.1)
    return m


def hatch_bar():
    return frame_bar(0.15, 0.25, 2.5, FRAME_INNER_BEVEL, 0.0, flush=True)


def window_bar():
    return frame_bar(0.1, 0.35, 2.0, 0.025, FRAME_EDGE_BEVEL)


def window_mullion():
    """Glazing bar: 6 cm × 8 cm, runs along Y."""
    m = MeshData()
    m.extrude_profile(chamfered_rect(-0.03, 0.03, -0.04, 0.04, (0.01, 0.01, 0.01, 0.01)), -0.8, 0.8)
    return m


def cylinder(m, radius, y0, y1, segments, mat=0, caps=True):
    pts = [(radius * math.cos(2 * math.pi * i / segments), radius * math.sin(2 * math.pi * i / segments))
           for i in range(segments)]
    m.extrude_profile(pts, y0, y1, mat, caps)


def ring(m, r_in, r_out, y, segments, up=True, mat=0):
    for i in range(segments):
        a0 = 2 * math.pi * i / segments
        a1 = 2 * math.pi * (i + 1) / segments
        p = lambda r, a: (r * math.cos(a), y, -r * math.sin(a))
        quad = [p(r_in, a0), p(r_out, a0), p(r_out, a1), p(r_in, a1)]
        if not up:
            quad.reverse()
        m.quad(*quad, mat=mat)


def tube(m, r_in, r_out, y0, y1, segments, mat=0):
    ring(m, r_in, r_out, y1, segments, True, mat)
    ring(m, r_in, r_out, y0, segments, False, mat)
    for i in range(segments):
        a0 = 2 * math.pi * i / segments
        a1 = 2 * math.pi * (i + 1) / segments
        p = lambda r, a, y: (r * math.cos(a), y, -r * math.sin(a))
        m.quad(p(r_out, a0, y0), p(r_out, a1, y0), p(r_out, a1, y1), p(r_out, a0, y1), mat)   # outside
        m.quad(p(r_in, a1, y0), p(r_in, a0, y0), p(r_in, a0, y1), p(r_in, a1, y1), mat)       # inside


def axis_disc():
    """Ø 1.2 m, 2 cm thick along Y, symmetric: flat disc with a raised outer rim and a hub (§1.3.3 axis marker)."""
    m = MeshData()
    seg = 48
    cylinder(m, 0.58, -0.006, 0.006, seg)
    tube(m, 0.5, 0.6, -0.01, 0.01, seg)
    cylinder(m, 0.12, -0.01, 0.01, 24)
    return m


def lamp():
    """1.2 × 0.06 × 1.2 ceiling lamp: Navy housing (slot 0) with a recessed diffuser (slot 1) on its underside (-Y)."""
    m = MeshData()
    h = 0.6
    t = 0.03
    inset = 0.08
    # housing: top + sides + a rim on the underside
    m.box((-h, -t, -h), (h, t, h), skip=("-y",))
    # underside rim (frame around the diffuser)
    a, b = h - inset, h
    y = -t
    m.quad((-b, y, -b), (b, y, -b), (a, y, -a), (-a, y, -a))
    m.quad((b, y, -b), (b, y, b), (a, y, a), (a, y, -a))
    m.quad((b, y, b), (-b, y, b), (-a, y, a), (a, y, a))
    m.quad((-b, y, b), (-b, y, -b), (-a, y, -a), (-a, y, a))
    # recess walls and the diffuser 1 cm up
    yd = -t + 0.01
    m.quad((-a, y, -a), (a, y, -a), (a, yd, -a), (-a, yd, -a))
    m.quad((a, y, -a), (a, y, a), (a, yd, a), (a, yd, -a))
    m.quad((a, y, a), (-a, y, a), (-a, yd, a), (a, yd, a))
    m.quad((-a, y, a), (-a, y, -a), (-a, yd, -a), (-a, yd, a))
    m.quad((-a, yd, -a), (a, yd, -a), (a, yd, a), (-a, yd, a), mat=1)
    return m


def exit_plinth():
    """2 × 2 m raised EXIT base, 5 cm high with a 2 cm chamfered top edge (slot 0, Navy), and an inset glowing top
    (slot 1) 15 cm in from the edge. Origin on the floor (y = 0) at the centre."""
    m = MeshData()
    h = 1.0
    c = 0.02
    top = 0.05
    m.extrude_profile(chamfered_rect(-h, h, -h, h, (0, 0, 0, 0)), 0.0, top - c, caps=False)
    # chamfer ring from (h, top-c) to (h-c, top)
    o, i = h, h - c
    yl, yt = top - c, top
    q = lambda *pts, mat=0: m.quad(*reversed(pts), mat=mat)
    q((-o, yl, -o), (o, yl, -o), (i, yt, -i), (-i, yt, -i))
    q((o, yl, -o), (o, yl, o), (i, yt, i), (i, yt, -i))
    q((o, yl, o), (-o, yl, o), (-i, yt, i), (i, yt, i))
    q((-o, yl, o), (-o, yl, -o), (-i, yt, -i), (-i, yt, i))
    # top: navy border ring, glowing inset
    g = h - 0.15
    q((-i, yt, -i), (i, yt, -i), (g, yt, -g), (-g, yt, -g))
    q((i, yt, -i), (i, yt, i), (g, yt, g), (g, yt, -g))
    q((i, yt, i), (-i, yt, i), (-g, yt, g), (g, yt, g))
    q((-i, yt, i), (-i, yt, -i), (-g, yt, -g), (-g, yt, g))
    q((-g, yt, -g), (g, yt, -g), (g, yt, g), (-g, yt, g), mat=1)
    return m


def sign_plate(w=1.0, h=1.0):
    """Navy sign plate, 1 × 1 nominal × 2 cm, chamfered front edges; front +Z, back against the wall."""
    m = MeshData()
    c = 0.006
    d = 0.02
    x0, x1, y0, y1 = -w / 2, w / 2, -h / 2, h / 2
    m.quad((x0 + c, y0 + c, d / 2), (x1 - c, y0 + c, d / 2), (x1 - c, y1 - c, d / 2), (x0 + c, y1 - c, d / 2))
    z0 = d / 2 - c
    m.quad((x0, y0, z0), (x1, y0, z0), (x1 - c, y0 + c, d / 2), (x0 + c, y0 + c, d / 2))
    m.quad((x0 + c, y1 - c, d / 2), (x1 - c, y1 - c, d / 2), (x1, y1, z0), (x0, y1, z0))
    m.quad((x0, y0, z0), (x0 + c, y0 + c, d / 2), (x0 + c, y1 - c, d / 2), (x0, y1, z0))
    m.quad((x1 - c, y0 + c, d / 2), (x1, y0, z0), (x1, y1, z0), (x1 - c, y1 - c, d / 2))
    m.box((x0, y0, -d / 2), (x1, y1, z0), skip=("+z",))
    return m


# ---- glyphs: a geometric stroke font on a 4 × 6 grid (cap height 1), single-sided ----------------------------

STROKE = 0.17          # in cap heights
GRID_W, GRID_H = 4.0, 6.0

GLYPHS = {
    # strokes as polylines in grid units (x 0..4, y 0..6)
    "A": [[(0, 0), (0, 4), (2, 6), (4, 4), (4, 0)], [(0, 2.6), (4, 2.6)]],
    "B": [[(0, 0), (0, 6), (3, 6), (4, 5), (4, 4), (3, 3), (0, 3)], [(3, 3), (4, 2), (4, 1), (3, 0), (0, 0)]],
    "C": [[(4, 6), (1, 6), (0, 5), (0, 1), (1, 0), (4, 0)]],
    "D": [[(0, 0), (0, 6), (3, 6), (4, 5), (4, 1), (3, 0), (0, 0)]],
    "E": [[(4, 6), (0, 6), (0, 0), (4, 0)], [(0, 3), (3, 3)]],
    "I": [[(2, 0), (2, 6)], [(0.8, 6), (3.2, 6)], [(0.8, 0), (3.2, 0)]],
    "O": [[(1, 0), (0, 1), (0, 5), (1, 6), (3, 6), (4, 5), (4, 1), (3, 0), (1, 0)]],
    "T": [[(0, 6), (4, 6)], [(2, 6), (2, 0)]],
    "X": [[(0, 0), (4, 6)], [(0, 6), (4, 0)]],
    # The rest of A-Z: room letters and sign text use any of them (Levels_v0.2 has rooms E, H, L, P, R, T, V, Z ...).
    "F": [[(4, 6), (0, 6), (0, 0)], [(0, 3), (3, 3)]],
    "G": [[(4, 5), (3, 6), (1, 6), (0, 5), (0, 1), (1, 0), (3, 0), (4, 1), (4, 2.6), (2.2, 2.6)]],
    "H": [[(0, 0), (0, 6)], [(4, 0), (4, 6)], [(0, 3), (4, 3)]],
    "J": [[(1.2, 6), (4, 6)], [(3, 6), (3, 1), (2, 0), (1, 0), (0, 1)]],
    "K": [[(0, 0), (0, 6)], [(4, 6), (0, 2.4)], [(1.4, 3.4), (4, 0)]],
    "L": [[(0, 6), (0, 0), (4, 0)]],
    "M": [[(0, 0), (0, 6), (2, 3), (4, 6), (4, 0)]],
    "N": [[(0, 0), (0, 6), (4, 0), (4, 6)]],
    "P": [[(0, 0), (0, 6), (3, 6), (4, 5), (4, 4), (3, 3), (0, 3)]],
    "Q": [[(1, 0), (0, 1), (0, 5), (1, 6), (3, 6), (4, 5), (4, 1), (3, 0), (1, 0)], [(2.4, 1.6), (4, 0)]],
    "R": [[(0, 0), (0, 6), (3, 6), (4, 5), (4, 4), (3, 3), (0, 3)], [(1.6, 3), (4, 0)]],
    "S": [[(4, 5), (3, 6), (1, 6), (0, 5), (0, 4), (1, 3), (3, 3), (4, 2), (4, 1), (3, 0), (1, 0), (0, 1)]],
    "U": [[(0, 6), (0, 1), (1, 0), (3, 0), (4, 1), (4, 6)]],
    "V": [[(0, 6), (2, 0), (4, 6)]],
    "W": [[(0, 6), (0.8, 0), (2, 3.4), (3.2, 0), (4, 6)]],
    "Y": [[(0, 6), (2, 3), (4, 6)], [(2, 3), (2, 0)]],
    "Z": [[(0, 6), (4, 6), (0, 0), (4, 0)]],
    "0": [[(1, 0), (0, 1), (0, 5), (1, 6), (3, 6), (4, 5), (4, 1), (3, 0), (1, 0)], [(1, 1.5), (3, 4.5)]],
    "1": [[(1, 5), (2.2, 6), (2.2, 0)], [(1, 0), (3.4, 0)]],
    "2": [[(0, 5), (1, 6), (3, 6), (4, 5), (4, 4), (0, 0), (4, 0)]],
    "3": [[(0, 6), (4, 6), (2, 3.6), (3, 3.6), (4, 2.6), (4, 1), (3, 0), (0, 0)]],
    "4": [[(3, 0), (3, 6), (0, 2), (4, 2)]],
    "5": [[(4, 6), (0, 6), (0, 3.4), (3, 3.4), (4, 2.4), (4, 1), (3, 0), (0, 0)]],
    "6": [[(3.6, 6), (1, 6), (0, 5), (0, 1), (1, 0), (3, 0), (4, 1), (4, 2.4), (3, 3.4), (0, 3.4)]],
    "7": [[(0, 6), (4, 6), (1.4, 0)]],
    "8": [[(1, 3), (0, 4), (0, 5), (1, 6), (3, 6), (4, 5), (4, 4), (3, 3), (1, 3), (0, 2), (0, 1), (1, 0), (3, 0),
           (4, 1), (4, 2), (3, 3)]],
    "9": [[(4, 2.6), (1, 2.6), (0, 3.6), (0, 5), (1, 6), (3, 6), (4, 5), (4, 1), (3, 0), (0.4, 0)]],
    "-": [[(0.8, 3), (3.2, 3)]],
    ">": [[(0.6, 6), (3.6, 3), (0.6, 0)]],
    "<": [[(3.4, 6), (0.4, 3), (3.4, 0)]],
    # Chapter 2 signs ("01 / BOX ONLY", "[BOX] -> PLATE", "MAX 0.5 m"), 2026-11-17.
    "/": [[(0.6, 0), (3.4, 6)]],
    "[": [[(3, 6.2), (1.2, 6.2), (1.2, -0.2), (3, -0.2)]],
    "]": [[(1, 6.2), (2.8, 6.2), (2.8, -0.2), (1, -0.2)]],
    ".": [[(2, 0), (2, 0.05)]],
}


def glyph(ch):
    """Strokes as quads (and square joints) facing +Z. Coordinates: cap height 1, x from 0 to GRID_W/GRID_H."""
    m = MeshData()
    s = 1.0 / GRID_H
    hw = STROKE / 2
    for line in GLYPHS[ch]:
        pts = [((x * s) * (1 - STROKE) + hw, (y * s) * (1 - STROKE) + hw) for (x, y) in line]
        for (ax, ay), (bx, by) in zip(pts, pts[1:]):
            dx, dy = bx - ax, by - ay
            ln = math.hypot(dx, dy)
            if ln < 1e-6:
                continue
            nx, ny = -dy / ln * hw, dx / ln * hw
            # extend each segment by half a stroke so joints are filled
            ex, ey = dx / ln * hw, dy / ln * hw
            a = (ax - ex, ay - ey)
            b = (bx + ex, by + ey)
            quad = [(a[0] + nx, a[1] + ny, 0), (a[0] - nx, a[1] - ny, 0), (b[0] - nx, b[1] - ny, 0), (b[0] + nx, b[1] + ny, 0)]
            # make it face +Z: in Unity's left-handed frame, CCW seen from +Z (looking down -Z)... ArtKit checks
            # glyph normals and flips if needed, but author them consistently here:
            cross = (quad[1][0] - quad[0][0]) * (quad[2][1] - quad[0][1]) - (quad[1][1] - quad[0][1]) * (quad[2][0] - quad[0][0])
            if cross < 0:
                quad.reverse()
            m.quad(*quad)
    return m


GLYPH_NAMES = {"-": "Dash", ">": "Greater", "<": "Less", "/": "Slash", "[": "BracketL", "]": "BracketR", ".": "Period"}


# --------------------------------------------------------------------------------------------- architecture (Art_v2)
#
# Relief modules for the presentation layer (ArtBible_v0.2 §10, S6D). All run along Y (length, stretched by ArtKit) and
# have their back on z = 0 (against the wall / ceiling; ArtKit places them by that origin) with the relief towards +z.
# Profiles are convex (so the end caps triangulate cleanly); stepped pieces are a stack of convex layers. Nothing stands
# more than 0.10 m proud (plan §0 S6D: no collision needed for a 0.35 m capsule).

def layered(layers, y0=-0.5, y1=0.5):
    """layers: list of (x0, x1, z0, z1, chamfers(+x+z, -x+z, -x-z, +x-z)) convex profiles, each extruded along Y with caps."""
    m = MeshData()
    for x0, x1, z0, z1, ch in layers:
        m.extrude_profile(chamfered_rect(x0, x1, z0, z1, ch), y0, y1)
    return m


def arch_pilaster():
    """Pilaster shaft: 0.36 wide (x), 0.08 proud (z), front edges chamfered 2 cm (the facets read as two dark lines)."""
    return layered([(-0.18, 0.18, 0.0, 0.08, (0.02, 0.02, 0.0, 0.0))])


def arch_pilaster_base():
    """Plinth block under a pilaster: 0.44 wide, 0.095 proud, 0.3 tall (y), top front edge chamfered."""
    return layered([(-0.22, 0.22, 0.0, 0.095, (0.015, 0.015, 0.0, 0.0))], -0.15, 0.15)


def arch_cornice():
    """Stepped crown at the wall / ceiling joint. x = up (0.30 tall, centred), z = proud: 3 / 6 / 9 cm steps, each step's
    lower front edge chamfered, so the crown reads as three lines under the outline."""
    return layered([
        (-0.15, 0.15, 0.0, 0.03, (0.0, 0.008, 0.0, 0.0)),
        (-0.02, 0.15, 0.0, 0.06, (0.0, 0.012, 0.0, 0.0)),
        (0.07, 0.15, 0.0, 0.09, (0.0, 0.015, 0.0, 0.0)),
    ])


def arch_belt():
    """Belt course / dado rail: 0.12 tall (x = up), 0.045 proud, chamfered top and bottom front edges."""
    return layered([(-0.06, 0.06, 0.0, 0.045, (0.02, 0.01, 0.0, 0.0))])


def arch_beam():
    """Ceiling beam: 0.22 wide (x), 0.10 deep below the ceiling (z), bottom edges chamfered."""
    return layered([(-0.11, 0.11, 0.0, 0.10, (0.015, 0.015, 0.0, 0.0))])


def arch_architrave():
    """Door / window surround bar: 0.12 across (x, opening side +x), 0.06 proud; big chamfer on the opening side."""
    return layered([(-0.06, 0.06, 0.0, 0.06, (0.025, 0.01, 0.0, 0.0))])


def arch_door_corner_block():
    """Corner block at the top corners of a door surround (2026-12-15): 0.32 square (x across, y up), 0.08 proud
    (above the 0.06 architrave and the 0.075 lintel cap, so their ends die inside the block), front edges chamfered, with a raised 0.14 square
    boss 0.09 proud in the middle. Same Navy as the pilaster plinths that now stand at the foot of the surround."""
    m = MeshData()
    m.extrude_profile(chamfered_rect(-0.16, 0.16, 0.0, 0.08, (0.012, 0.012, 0.0, 0.0)), -0.16, 0.16)
    m.extrude_profile(chamfered_rect(-0.07, 0.07, 0.0, 0.09, (0.012, 0.012, 0.0, 0.0)), -0.07, 0.07)
    return m


def arch_sill():
    """Window ledge: 0.05 thick (x = up), 0.09 proud, chamfered top front edge."""
    return layered([(-0.025, 0.025, 0.0, 0.09, (0.012, 0.006, 0.0, 0.0))])


def arch_trim():
    """Flush edge trim for rotatable rooms: 0.16 wide, 0.02 proud (<= 0.03, every face can become the floor)."""
    return layered([(-0.08, 0.08, 0.0, 0.02, (0.006, 0.006, 0.0, 0.0))])


# --------------------------------------------------------------------------------------------- main

def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(OUT, exist_ok=True)
    modules = []

    for w in (2.0, 1.0, 0.5):
        for h in (2.0, 1.0, 0.5):
            tag = lambda v: "05" if v == 0.5 else str(int(v))
            modules.append((f"SM_Panel_{tag(w)}x{tag(h)}", panel(w, h), 1))

    modules += [
        ("SM_DoorFrame_Jamb", door_jamb(), 1),
        ("SM_DoorFrame_Head", door_head(), 1),
        ("SM_DoorFrame_HeadCap", door_head_cap(), 1),
        ("SM_DoorFrame_Sill", door_sill(), 1),
        ("SM_HatchRing_Bar", hatch_bar(), 1),
        ("SM_WindowFrame_Bar", window_bar(), 1),
        ("SM_WindowFrame_Mullion", window_mullion(), 1),
        ("SM_AxisDisc", axis_disc(), 1),
        ("SM_Lamp", lamp(), 2),
        ("SM_ExitPlinth", exit_plinth(), 2),
        ("SM_SignPlate", sign_plate(), 1),
        ("SM_Arch_Pilaster", arch_pilaster(), 1),
        ("SM_Arch_PilasterBase", arch_pilaster_base(), 1),
        ("SM_Arch_Cornice", arch_cornice(), 1),
        ("SM_Arch_Belt", arch_belt(), 1),
        ("SM_Arch_Beam", arch_beam(), 1),
        ("SM_Arch_Architrave", arch_architrave(), 1),
        ("SM_Arch_DoorCornerBlock", arch_door_corner_block(), 1),
        ("SM_Arch_Sill", arch_sill(), 1),
        ("SM_Arch_Trim", arch_trim(), 1),
    ]
    for ch in GLYPHS:
        modules.append((f"SM_Glyph_{GLYPH_NAMES.get(ch, ch)}", glyph(ch), 1))

    written = []
    for name, data, slots in modules:
        obj = to_blender(name, data, slots)
        written.append(export(obj))
        bpy.data.objects.remove(obj, do_unlink=True)

    print(f"[build_kit] wrote {len(written)} modules to {OUT}")


if __name__ == "__main__":
    main()
