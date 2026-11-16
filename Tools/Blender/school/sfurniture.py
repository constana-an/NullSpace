"""School furniture and lettering for the room compiler (chapter 4, School_v1, P1c).

Furniture: level-JSON Block fixtures whose id starts with a look name (`<Look>_<room>_<nn>`, Documentation/GDD/c4/
Furniture_v0.1.md) are drawn INSIDE their block box (the collider; relief rule: at most 5 mm outside), facing the
direction the furniture manifest gives (id -> faces), else toward the room's blackboard wall. Looks:
  SchoolDesk     double desk (wood top, green steel body with a book shelf) + two stools behind it
  SchoolPodium   low teacher's platform (wood top, painted sides, nosing)
  SchoolLectern  teacher's desk (讲桌) standing on the podium
  LabBench       lab bench: black top with a sink and gas taps (flat), white cabinets with door lines
  SchoolCabinet  steel cabinet: glazed upper doors with bottles and shelves seen through, solid lower doors
  DeskStack      two desks stacked (the upper one upside down), stools on the side
Board_* blocks (display boards) stay in compile_school_room.display_boards.

Lettering (contract §2.7): Noto Sans SC Regular / Bold static instances made by font_instances.py from the local
variable font, and the motto 止於至善 from LocalFonts/SEU_Motto/motto_horizontal.svg (the four characters' paths only).
Sources are local only and never copied into Assets; the compiled meshes are. A missing source raises.
Coordinates: Blender room-local (x = Unity x, y = Unity z, z = up), origin = floor centre.
"""
import math
import os

import bpy
from mathutils import Matrix, Vector

import sgeom as G
import spalette as P

V = Vector
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "../../.."))
FONT_DIR = os.path.join(ROOT, "LocalFonts/NotoSansSC/instances")
MOTTO_SVG = os.path.join(ROOT, "LocalFonts/SEU_Motto/motto_horizontal.svg")
FACING = {"North": V((0, 1, 0)), "South": V((0, -1, 0)), "East": V((1, 0, 0)), "West": V((-1, 0, 0))}
LOOKS = ("SchoolDesk", "SchoolPodium", "SchoolLectern", "LabBench", "SchoolCabinet", "DeskStack")


def look_of(fixture_id):
    head = fixture_id.split("_", 1)[0]
    return head if head in LOOKS else None


# ------------------------------------------------------------------------------------------------ frame

class Frame:
    """An item's local frame: u along the facing (front = +u), a across, z up; origin = bottom centre of the box."""

    def __init__(self, base, f, length, width, height):
        self.o, self.f = V(base), V(f).normalized()
        self.a = V((-self.f.y, self.f.x, 0))
        self.L, self.W, self.H = length, width, height
        self.R = Matrix((self.f, self.a, V((0, 0, 1)))).transposed()

    def P(self, u, a, z):
        return self.o + self.f * u + self.a * a + V((0, 0, z))

    def box(self, buf, u0, u1, a0, a1, z0, z1, key, skip=()):
        G.box(buf, self.P((u0 + u1) / 2, (a0 + a1) / 2, (z0 + z1) / 2), (u1 - u0, a1 - a0, z1 - z0), key, rot=self.R, skip=skip)

    def quad_front(self, buf, u, a0, a1, z0, z1, key, sign=1):
        """A flat quad facing +u (sign 1) or -u at depth u."""
        o = self.P(u, a0, z0)
        buf.quad(o, self.a * (a1 - a0), V((0, 0, z1 - z0)), key, self.f * sign)


def item_frame(fixture, faces):
    c, s = fixture["center"], fixture["size"]
    base = V((c["x"], c["z"], c["y"] - s["y"] / 2))
    f = FACING.get(faces or "", V((-1, 0, 0)))
    along_x = abs(f.x) > 0.5
    length = s["x"] if along_x else s["z"]
    width = s["z"] if along_x else s["x"]
    return Frame(base, f, length, width, s["y"])


# ------------------------------------------------------------------------------------------------ looks

def desk(fr, buf, u_back, with_stools=True, z0=0.0, flip=False):
    """A double desk in the front part of the frame (u from u_back to L/2); stools behind it."""
    L, W = fr.L, fr.W
    u1 = L / 2
    ud = u1 - 0.44                                  # desk depth 0.44 m
    hw = W / 2
    top_z = (0.715, 0.75)
    if flip:   # upside down on a stack: top at the bottom
        fr.box(buf, ud, u1, -hw, hw, z0, z0 + 0.035, "desk_wood")
        for s in (-1, 1):
            fr.box(buf, ud + 0.02, u1 - 0.02, s * (hw - 0.015) - 0.012, s * (hw - 0.015) + 0.012, z0 + 0.035, z0 + 0.75, "desk_steel")
        fr.box(buf, u1 - 0.035, u1 - 0.02, -hw + 0.03, hw - 0.03, z0 + 0.035, z0 + 0.45, "desk_steel")
        fr.box(buf, ud + 0.02, u1 - 0.035, -hw + 0.03, hw - 0.03, z0 + 0.18, z0 + 0.2, "desk_steel")
        return
    fr.box(buf, ud, u1, -hw, hw, z0 + top_z[0], z0 + top_z[1], "desk_wood")
    # side frames (legs), front modesty panel, book shelf under the top
    for s in (-1, 1):
        fr.box(buf, ud + 0.02, u1 - 0.02, s * (hw - 0.015) - 0.012, s * (hw - 0.015) + 0.012, z0, z0 + top_z[0], "desk_steel")
        fr.box(buf, ud + 0.02, u1 - 0.02, s * (hw - 0.016) - 0.014, s * (hw - 0.016) + 0.014, z0, z0 + 0.04, "desk_steel")
    fr.box(buf, u1 - 0.035, u1 - 0.02, -hw + 0.03, hw - 0.03, z0 + 0.28, z0 + top_z[0], "desk_steel")
    fr.box(buf, ud + 0.04, u1 - 0.035, -hw + 0.03, hw - 0.03, z0 + 0.57, z0 + 0.59, "desk_steel")
    if with_stools:
        for s in (-1, 1):
            ca = s * W / 4
            us0, us1 = u_back, min(ud - 0.05, u_back + 0.3)
            fr.box(buf, us0 + 0.03, us1 - 0.03, ca - 0.12, ca + 0.12, z0, z0 + 0.42, "desk_steel")
            fr.box(buf, us0, us1, ca - 0.15, ca + 0.15, z0 + 0.42, z0 + 0.45, "desk_wood")


def school_desk(fr, buf):
    desk(fr, buf, -fr.L / 2)


def podium(fr, buf):
    L, W, H = fr.L, fr.W, fr.H
    fr.box(buf, -L / 2, L / 2, -W / 2, W / 2, 0, H - 0.025, "podium_side")
    fr.box(buf, -L / 2, L / 2, -W / 2, W / 2, H - 0.025, H, "podium_top")
    # a steel nosing along the front edge and the two ends
    fr.box(buf, L / 2 - 0.02, L / 2, -W / 2, W / 2, H - 0.06, H, "nosing")


def lectern(fr, buf):
    L, W, H = fr.L, fr.W, fr.H
    fr.box(buf, -L / 2 + 0.03, L / 2 - 0.02, -W / 2 + 0.03, W / 2 - 0.03, 0, H - 0.04, "lectern")
    fr.box(buf, -L / 2, L / 2, -W / 2, W / 2, H - 0.04, H, "lectern_top")
    # front (student side) panel lines; teacher side: a dark knee recess
    for a in (-W / 6, W / 6):
        fr.box(buf, L / 2 - 0.022, L / 2 - 0.018, a - 0.004, a + 0.004, 0.08, H - 0.12, "lectern_line")
    fr.box(buf, -L / 2 + 0.028, -L / 2 + 0.032, -W / 4, W / 4, 0.05, H - 0.2, "lectern_dark")


def lab_bench(fr, buf):
    L, W, H = fr.L, fr.W, fr.H
    fr.box(buf, -L / 2 + 0.04, L / 2 - 0.04, -W / 2 + 0.04, W / 2 - 0.04, 0.08, H - 0.05, "lab_cab")
    fr.box(buf, -L / 2 + 0.07, L / 2 - 0.07, -W / 2 + 0.07, W / 2 - 0.07, 0, 0.08, "lab_plinth")
    fr.box(buf, -L / 2, L / 2, -W / 2, W / 2, H - 0.05, H, "lab_top")
    # sink (dark inset rectangle, flush) and gas tap plates on the top
    s = buf
    o = fr.P(0, W / 2 - 0.45, H + 0.001)
    s.quad(o - fr.f * 0.2 - fr.a * 0.2, fr.f * 0.4, fr.a * 0.4, "lab_sink", (0, 0, 1))
    for a in (-0.6, 0.0):
        o = fr.P(0, a, H + 0.001)
        s.quad(o - fr.f * 0.05 - fr.a * 0.05, fr.f * 0.1, fr.a * 0.1, "nosing", (0, 0, 1))
    # cabinet door lines on both long sides
    n = max(2, round((W - 0.1) / 0.6))
    for side in (-1, 1):
        u = side * (L / 2 - 0.038)
        for k in range(1, n):
            a = -W / 2 + 0.04 + (W - 0.08) * k / n
            fr.box(buf, u - 0.003, u + 0.003, a - 0.004, a + 0.004, 0.12, H - 0.09, "lectern_line")


def cabinet(fr, buf):
    L, W, H = fr.L, fr.W, fr.H
    fr.box(buf, -L / 2, L / 2 - 0.01, -W / 2, W / 2, 0, H, "cabinet")
    front = L / 2 - 0.01
    split = H * 0.42
    ndoor = max(2, round(W / 0.5))
    for k in range(ndoor):
        a0 = -W / 2 + 0.03 + (W - 0.06) * k / ndoor
        a1 = -W / 2 + 0.03 + (W - 0.06) * (k + 1) / ndoor
        # upper: glazed door showing shelves and bottles (painted on the glass plane)
        fr.box(buf, front, front + 0.008, a0 + 0.01, a1 - 0.01, split + 0.04, H - 0.05, "cab_glass")
        for zs in (split + 0.45, split + 0.85):
            if zs < H - 0.1:
                fr.box(buf, front + 0.008, front + 0.009, a0 + 0.02, a1 - 0.02, zs, zs + 0.012, "cabinet")
                for b in range(3):
                    ca = a0 + 0.06 + (a1 - a0 - 0.12) * (b + 0.5) / 3
                    key = ("bottle_brown", "bottle_clear", "bottle_blue")[(k + b) % 3]
                    fr.box(buf, front + 0.008, front + 0.0095, ca - 0.03, ca + 0.03, zs + 0.012, zs + 0.15 + 0.04 * ((k + b) % 2), key)
        # lower: solid door with a handle
        fr.box(buf, front, front + 0.006, a0 + 0.01, a1 - 0.01, 0.06, split, "cabinet_door")
        fr.box(buf, front + 0.006, front + 0.01, (a0 + a1) / 2 - 0.004, (a0 + a1) / 2 + 0.004, split - 0.2, split - 0.08, "nosing")


def desk_stack(fr, buf):
    desk(fr, buf, -fr.L / 2, with_stools=False)
    if fr.H >= 1.5:
        desk(fr, buf, -fr.L / 2, with_stools=False, z0=0.75, flip=True)
    # two stools against the back of the stack
    for s in (-1, 1):
        ca = s * fr.W / 4
        fr.box(buf, -fr.L / 2 + 0.03, -fr.L / 2 + 0.27, ca - 0.12, ca + 0.12, 0, 0.42, "desk_steel")
        fr.box(buf, -fr.L / 2, -fr.L / 2 + 0.3, ca - 0.15, ca + 0.15, 0.42, 0.45, "desk_wood")


BUILDERS = {"SchoolDesk": school_desk, "SchoolPodium": podium, "SchoolLectern": lectern, "LabBench": lab_bench,
            "SchoolCabinet": cabinet, "DeskStack": desk_stack}


def place_furniture(R, buf, manifest_room, report):
    """Draws every look fixture of the room; returns the drawn ids (Unity hides their plain block renderer)."""
    faces = {it["id"]: it.get("faces") for it in (manifest_room or {}).get("items", [])}
    board = (manifest_room or {}).get("boardWall")
    drawn, fallback = [], []
    for f in R.fixtures:
        if f.get("type", "Block") != "Block":
            continue
        look = f.get("look") or look_of(f["id"])
        if look not in BUILDERS:
            continue
        side = faces.get(f["id"])
        if side is None:
            side = board or "West"
            fallback.append(f["id"])
        BUILDERS[look](item_frame(f, side), buf)
        drawn.append(f["id"])
    report["furnitureFacingFallback"] = fallback
    return drawn


# ------------------------------------------------------------------------------------------------ lettering

_FONTS = {}


def font(bold):
    name = "NotoSansSC-Bold.ttf" if bold else "NotoSansSC-Regular.ttf"
    path = os.path.join(FONT_DIR, name)
    if not os.path.exists(path):
        raise FileNotFoundError(f"lettering source missing: {path} (run python3 Tools/Blender/school/font_instances.py; "
                                f"the variable font itself is LocalFonts/NotoSansSC/NotoSansSC-wght.ttf)")
    if name not in _FONTS:
        _FONTS[name] = bpy.data.fonts.load(path, check_existing=True)
    return _FONTS[name]


def _mesh_of(ob):
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    me.calc_loop_triangles()
    return me


def text_tris(text, bold=False):
    """Triangles of a text line in em units (x right, y up), with the line's bounds; raises on missing glyphs."""
    f = font(bold)
    tofu = _glyph_sig("", f)
    missing = sorted(ch for ch in set(text) if not ch.isspace() and _glyph_sig(ch, f) == tofu)
    if missing:
        raise ValueError(f"font {f.name} lacks {''.join(missing)} in {text!r}")
    return _nonzero_tris(text, f)


def _nonzero_tris(text, f):
    """Text fill with the NONZERO rule. The variable font's instances keep overlapping stroke contours, and Blender
    fills curves even-odd (overlaps became holes: strokes went missing). Each contour becomes a thin prism; outer
    contours (clockwise in TrueType) are unioned, counters (counter-clockwise) subtracted, and the top faces kept."""
    cu = bpy.data.curves.new("txt", "FONT")
    cu.body = text
    cu.font = f
    cu.size = 1.0
    cu.align_x = "CENTER"
    cu.resolution_u = 4
    ob = bpy.data.objects.new("txt", cu)
    bpy.context.scene.collection.objects.link(ob)
    curve = bpy.data.curves.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get())) \
        if hasattr(bpy.data.curves, "new_from_object") else None
    contours = []
    if curve is None:
        # convert through the operator (works in background mode with a view layer)
        bpy.ops.object.select_all(action="DESELECT")
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.convert(target="CURVE")
        curve = ob.data
    for sp in curve.splines:
        pts = [(p.co.x, p.co.y) for p in sp.bezier_points] if sp.type == "BEZIER" else [(p.co.x, p.co.y) for p in sp.points]
        if len(pts) < 3:
            continue
        if sp.type == "BEZIER":
            # sample the Bezier segments (resolution 4)
            bp = sp.bezier_points
            pts = []
            n = len(bp)
            for i in range(n):
                p0, p1, p2, p3 = bp[i].co, bp[i].handle_right, bp[(i + 1) % n].handle_left, bp[(i + 1) % n].co
                for k in range(4):
                    t = k / 4
                    q = (1 - t) ** 3 * p0 + 3 * (1 - t) ** 2 * t * p1 + 3 * (1 - t) * t * t * p2 + t ** 3 * p3
                    pts.append((q.x, q.y))
        area = sum(pts[i][0] * pts[(i + 1) % len(pts)][1] - pts[(i + 1) % len(pts)][0] * pts[i][1] for i in range(len(pts))) / 2
        contours.append((pts, area))
    bpy.data.objects.remove(ob)
    if not contours:
        return []
    # orientation of outer contours: the sign of the largest contour
    outer_sign = 1 if max(contours, key=lambda c: abs(c[1]))[1] > 0 else -1

    def prism(pts, name, h):
        me = bpy.data.meshes.new(name)
        n = len(pts)
        verts = [(x, y, 0.0) for x, y in pts] + [(x, y, h) for x, y in pts]
        faces = [list(range(n))[::-1], list(range(n, 2 * n))] + [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)]
        me.from_pydata(verts, [], faces)
        me.update()
        o = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(o)
        return o
    outers = [prism(p, "o", 1.0) for (p, a) in contours if a * outer_sign > 0]
    holes = [prism(p, "h", 1.0) for (p, a) in contours if a * outer_sign <= 0]
    for o in outers + holes:   # consistent outward normals (orientation of the source contour varies)
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True)
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.mesh.normals_make_consistent(inside=False)
        bpy.ops.object.mode_set(mode="OBJECT")
    base = outers[0]
    col_o = bpy.data.collections.new("outers")
    for o in outers[1:]:
        col_o.objects.link(o)
    if outers[1:]:
        m = base.modifiers.new("u", "BOOLEAN")
        m.operation, m.solver, m.operand_type, m.collection = "UNION", "EXACT", "COLLECTION", col_o
    if holes:
        col_h = bpy.data.collections.new("holes")
        for o in holes:
            col_h.objects.link(o)
        m = base.modifiers.new("d", "BOOLEAN")
        m.operation, m.solver, m.operand_type, m.collection = "DIFFERENCE", "EXACT", "COLLECTION", col_h
    me = bpy.data.meshes.new_from_object(base.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    me.calc_loop_triangles()
    tris = []
    for t in me.loop_triangles:
        if t.normal.z > 0.99 and all(abs(me.vertices[i].co.z - 1.0) < 1e-4 for i in t.vertices):
            tris.append([(me.vertices[i].co.x, me.vertices[i].co.y) for i in t.vertices])
    for o in outers + holes:
        bpy.data.objects.remove(o)
    return tris


def _glyph_sig(ch, f):
    cu = bpy.data.curves.new("probe", "FONT")
    cu.body = ch
    cu.font = f
    ob = bpy.data.objects.new("probe", cu)
    bpy.context.scene.collection.objects.link(ob)
    me = _mesh_of(ob)
    sig = (len(me.vertices), tuple(round(sum(v.co[i] for v in me.vertices), 3) for i in range(2)))
    bpy.data.objects.remove(ob)
    return sig


_MOTTO = None


def motto_tris():
    """The four characters 止於至善 from the SEU outline SVG: triangles in a unit-height frame (x centred)."""
    global _MOTTO
    if _MOTTO is not None:
        return _MOTTO
    if not os.path.exists(MOTTO_SVG):
        raise FileNotFoundError(f"motto source missing: {MOTTO_SVG}")
    before = set(bpy.data.objects)
    bpy.ops.import_curve.svg(filepath=MOTTO_SVG)
    new = [o for o in bpy.data.objects if o not in before and o.type == "CURVE"]
    tris = []
    for o in new:
        o.data.fill_mode = "BOTH"
        me = _mesh_of(o)
        mw = o.matrix_world
        for t in me.loop_triangles:
            tris.append([(mw @ me.vertices[i].co).to_2d() for i in t.vertices])
    for o in [o for o in bpy.data.objects if o not in before]:
        bpy.data.objects.remove(o)
    xs = [p.x for t in tris for p in t]
    ys = [p.y for t in tris for p in t]
    x0, x1, y0, y1 = min(xs), max(xs), min(ys), max(ys)
    h = y1 - y0
    _MOTTO = ([[((p.x - (x0 + x1) / 2) / h, (p.y - y0) / h) for p in t] for t in tris], (x1 - x0) / h, len(new))
    return _MOTTO


def put_tris(buf, w, tris, u_centre, v_base, scale, key, depth, y_shift=0.0):
    """Lay 2D triangles (x along the wall, y up) on wall w at `depth` in front of it."""
    n = V(w.OUT) * -1
    for t in tris:
        pts = [V(w.P(u_centre + x * scale, v_base + (y + y_shift) * scale, -depth)) for (x, y) in t]
        buf.poly(pts, key, n, P.BAKED, (V(w.U), V((0, 0, 1))))


def text_on_wall(buf, w, text, u_centre, v_base, cap, key, depth=0.004, bold=False):
    tris = text_tris(text, bold)
    ys = [y for t in tris for (_, y) in t] or [0, 1]
    y0 = min(ys)
    h = max(ys) - y0 or 1.0
    put_tris(buf, w, tris, u_centre, v_base, cap / h, key, depth, y_shift=-y0)
    xs = [x for t in tris for (x, _) in t] or [0, 0]
    return (max(xs) - min(xs)) * cap / h


def motto_on_wall(buf, w, u_centre, v_base, height, key, depth=0.004):
    tris, aspect, paths = motto_tris()
    put_tris(buf, w, tris, u_centre, v_base, height, key, depth)
    return aspect * height, paths
