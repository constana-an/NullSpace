"""Sanctuary side quests R2, batch 1 (A–F), approved 2026-12-20: Documentation/GDD/c7/Review_SanctSides_R2_Graybox.md.

  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 \
    -P Tools/Blender/ch7/SanctuarySides/build_sanct_sides.py

Every piece is modelled in the local frame of the runtime group it dresses (SanctuarySides.cs), in Unity metres,
and exported to Assets/_Project/Resources/Sanctuary/Sides/<name>.fbx; SanctuarySidesArt instantiates it with an
identity local transform and swaps the slots by name for scene / runtime materials:
  M_PS_Side_Stone  -> scene M_PS_CopingStone (masonry shader)      M_PS_Side_Bronze -> scene M_PS_Bronze
  M_PS_Side_Iron   -> dark cast iron / slate                         M_PS_Side_Canvas -> T_PS_Side_StagePainting
  M_PS_Side_Timber -> lacquered red timber (far pavilion only)  M_PS_Side_Rock -> plain weathered rock (pavilion crag)
Batch 2 (G vault walk, user 2026-12-21): medallion ring, guide-line link, skylight grille bar; pavilion crag redone.
Numbers (13, 113, 114, the staff figures) stay runtime labels; the models only carry blank grounds for them.
Also writes the stage painting texture and build_info.json (tris and bounds per piece).
"""
import bpy, bmesh, json, math, pathlib, random
from collections import Counter
from mathutils import Vector, Matrix

ROOT = pathlib.Path(__file__).resolve().parents[4]
HERE = pathlib.Path(__file__).resolve().parent
OUT = ROOT / "Assets/_Project/Resources/Sanctuary/Sides"
OUT.mkdir(parents=True, exist_ok=True)
SLOTS = ["M_PS_Side_Stone", "M_PS_Side_Bronze", "M_PS_Side_Iron", "M_PS_Side_Canvas", "M_PS_Side_Timber", "M_PS_Side_Rock"]
STONE, BRONZE, IRON, CANVAS, TIMBER, ROCK = range(6)

def U2B(p): return Vector((-p[0], -p[2], p[1]))

class Piece:
    def __init__(self, name):
        self.name, self.bm, self.xf, self.used = name, bmesh.new(), Matrix.Identity(4), set()
        self.uvfix = []          # (face, uv list) for faces with explicit UVs

    def v(self, p):
        return self.bm.verts.new(U2B(self.xf @ Vector(p)))

    def face(self, vs, mat):
        f = self.bm.faces.new(vs); f.material_index = mat; self.used.add(mat); return f

    # ---- closed primitives (each its own island; normals fixed per island at the end) ----
    def box(self, x0, x1, y0, y1, z0, z1, mat):
        v = {(i, j, k): self.v(((x0, x1)[i], (y0, y1)[j], (z0, z1)[k])) for i in (0, 1) for j in (0, 1) for k in (0, 1)}
        for ids in ([(0,0,0),(0,0,1),(0,1,1),(0,1,0)], [(1,0,0),(1,1,0),(1,1,1),(1,0,1)], [(0,0,0),(1,0,0),(1,0,1),(0,0,1)],
                    [(0,1,0),(0,1,1),(1,1,1),(1,1,0)], [(0,0,0),(0,1,0),(1,1,0),(1,0,0)], [(0,0,1),(1,0,1),(1,1,1),(0,1,1)]):
            self.face([v[i] for i in ids], mat)

    def boxc(self, c, s, mat):
        self.box(c[0] - s[0] / 2, c[0] + s[0] / 2, c[1] - s[1] / 2, c[1] + s[1] / 2, c[2] - s[2] / 2, c[2] + s[2] / 2, mat)

    def loft(self, rings, mat, cap0=True, cap1=True):
        """rings: list of equal-length point loops (closed); quads between consecutive rings, n-gon caps."""
        vr = [[self.v(p) for p in r] for r in rings]
        n = len(rings[0])
        for a, b in zip(vr, vr[1:]):
            for i in range(n):
                j = (i + 1) % n
                self.face([a[i], a[j], b[j], b[i]], mat)
        if cap0: self.face(list(reversed(vr[0])), mat)
        if cap1: self.face(vr[-1], mat)

    def cyl(self, a, b, r0, r1=None, seg=12, mat=STONE, rot=0.0):
        """Cylinder (or cone) from point a to point b."""
        a, b = Vector(a), Vector(b)
        ax = (b - a).normalized()
        t = ax.orthogonal().normalized(); u = ax.cross(t)
        r1 = r0 if r1 is None else r1
        ring = lambda c, r: [c + (t * math.cos(rot + 2 * math.pi * i / seg) + u * math.sin(rot + 2 * math.pi * i / seg)) * r for i in range(seg)]
        self.loft([ring(a, r0), ring(b, r1)], mat)

    def prism(self, outline, z0, z1, mat):
        """Outline in local XY (counter-clockwise), extruded along z."""
        self.loft([[(x, y, z0) for x, y in outline], [(x, y, z1) for x, y in outline]], mat)

    def torus(self, c, R, r, seg, sides, mat, sx=1.0, sz=1.0):
        """Ring in the local XY plane round c; section r (scaled sx radially, sz along z)."""
        vr = []
        for i in range(seg):
            a = 2 * math.pi * i / seg
            d = Vector((math.cos(a), math.sin(a), 0))
            vr.append([self.v(Vector(c) + d * (R + r * sx * math.cos(2 * math.pi * k / sides)) + Vector((0, 0, r * sz * math.sin(2 * math.pi * k / sides)))) for k in range(sides)])
        for i in range(seg):
            for k in range(sides):
                i2, k2 = (i + 1) % seg, (k + 1) % sides
                self.face([vr[i][k], vr[i2][k], vr[i2][k2], vr[i][k2]], mat)

    def annulus(self, c, r0, r1, z0, z1, seg, mat, a0=0.0, a1=2 * math.pi):
        """Flat ring (or ring segment a0..a1) in local XY, depth z0..z1; closed."""
        full = abs(a1 - a0 - 2 * math.pi) < 1e-6
        n = seg if full else seg + 1
        pts = [(math.cos(a0 + (a1 - a0) * i / seg), math.sin(a0 + (a1 - a0) * i / seg)) for i in range(n)]
        if full:
            for z in (z0, z1):
                pass
            rings_o = [[(c[0] + x * r1, c[1] + y * r1, z) for x, y in pts] for z in (z0, z1)]
            rings_i = [[(c[0] + x * r0, c[1] + y * r0, z) for x, y in pts] for z in (z0, z1)]
            vo = [[self.v(p) for p in r] for r in rings_o]; vi = [[self.v(p) for p in r] for r in rings_i]
            for i in range(n):
                j = (i + 1) % n
                self.face([vo[0][i], vo[0][j], vo[1][j], vo[1][i]], mat)
                self.face([vi[0][j], vi[0][i], vi[1][i], vi[1][j]], mat)
                self.face([vi[0][i], vi[0][j], vo[0][j], vo[0][i]], mat)
                self.face([vo[1][i], vo[1][j], vi[1][j], vi[1][i]], mat)
        else:
            outline = [(c[0] + x * r1, c[1] + y * r1) for x, y in pts] + [(c[0] + x * r0, c[1] + y * r0) for x, y in reversed(pts)]
            self.prism(outline, z0, z1, mat)

    def finish(self, smooth_mats=()):
        bm = self.bm
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        self.moved = resolve_coplanar(bm)
        me = bpy.data.meshes.new(self.name)
        bm.to_mesh(me); bm.free()
        for s in SLOTS: me.materials.append(bpy.data.materials.get(s) or bpy.data.materials.new(s))
        uv = me.uv_layers.new(name="UVMap")
        for poly in me.polygons:
            n = poly.normal
            for li in poly.loop_indices:
                co = me.vertices[me.loops[li].vertex_index].co
                a = (co.y, co.z) if abs(n.x) >= max(abs(n.y), abs(n.z)) else ((co.x, co.z) if abs(n.y) >= abs(n.z) else (co.x, co.y))
                uv.data[li].uv = (a[0] / 2, a[1] / 2)
            poly.use_smooth = poly.material_index in smooth_mats
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob

def resolve_coplanar(bm, eps=.001, push=.0015, passes=8):
    """Same-facing faces of two different parts closer than eps that overlap (QA: z-fighting): push the face of the
    smaller part out along its normal by `push`. Moving a whole face of a box keeps it a box. Returns faces moved."""
    from mathutils.bvhtree import BVHTree
    bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
    # vertex islands by union-find over edges
    parent = list(range(len(bm.verts)))
    def find(i):
        while parent[i] != i: parent[i] = parent[parent[i]]; i = parent[i]
        return i
    for e in bm.edges:
        a, b = find(e.verts[0].index), find(e.verts[1].index)
        if a != b: parent[a] = b
    size = Counter(find(v.index) for v in bm.verts)
    fisl = lambda f: find(f.verts[0].index)
    def inside(q, f):
        n = f.normal; vs = [v.co for v in f.verts]
        for k in range(1, len(vs) - 1):
            a, b, c = vs[0], vs[k], vs[k + 1]
            if all((y - x).cross(q - x).dot(n) >= -1e-9 for x, y in ((a, b), (b, c), (c, a))): return True
        return False
    moved = 0
    for _ in range(passes):
        bm.normal_update()
        bvh = BVHTree.FromBMesh(bm)
        hit = set()
        for f in bm.faces:
            if f.calc_area() < 1e-10: continue
            g = fisl(f); vs = [v.co for v in f.verts]; samples = []
            for k in range(1, len(vs) - 1):                 # per fan triangle, as the QA samples triangles
                c = (vs[0] + vs[k] + vs[k + 1]) / 3
                samples += [c, c.lerp(vs[0], .6), c.lerp(vs[k], .6), c.lerp(vs[k + 1], .6)]
            for p in samples:
                for _, _, j, _ in bvh.find_nearest_range(p, eps):
                    if j is None or j == f.index: continue
                    o = bm.faces[j]
                    if fisl(o) == g or f.normal.dot(o.normal) < .999: continue
                    q = p - o.normal * o.normal.dot(p - o.verts[0].co)
                    if not inside(q, o): continue
                    small = f if (size[g], g) < (size[fisl(o)], fisl(o)) else o
                    hit.add(small.index)
        if not hit: break
        for i in hit:
            f = bm.faces[i]; n = f.normal.copy()
            for v in f.verts: v.co += n * push
        moved += len(hit)
    return moved

PIECES = []
def piece(name):
    p = Piece(name); PIECES.append(p); return p

# =========================================================================================== A gauge staffs
# Frame: foot at the origin, +z towards the reader. Labels sit at x = -.1 - digits, z .02, every .5 m.
def staff(name, first, last, height, digits, top):
    p = piece(name)
    left = -.1 - 2 * digits - .06
    p.box(left, .12, -.02 if top == "collar" else -.3, height, -.13, 0, STONE)        # slim stone pier carrying the figures
    p.box(left - .02, .14, height - .02 if top == "cap" else height - .34, height + (.05 if top == "cap" else 0), -.15, .02, STONE)  # cap / collar
    p.box(-.08, .08, 0, height - .04, -.012, .011, IRON)                                  # dark enamel board
    for sx in (-1, 1):                                                                    # bronze edge beads
        p.box(sx * .08 - (.012 if sx > 0 else 0), sx * .08 + (0 if sx > 0 else .012), 0, height - .04, -.015, .018, BRONZE)
    n, y = first, StaffStep
    while y < height - .1 and n <= last:
        p.box(-.068, .03, y - .0125, y + .0125, .009, .021, BRONZE)                           # whole-number tick
        if y + StaffStep / 2 < height - .1:
            p.box(-.068, -.02, y + StaffStep / 2 - .008, y + StaffStep / 2 + .008, .009, .019, BRONZE)   # half tick
        n += 1; y += StaffStep
    if top == "cap":   # aqueduct: a footing stone under the channel water
        p.box(left - .04, .16, -.3, .06, -.17, .05, STONE)
    return p
StaffStep = .5
staff("SM_PS_Side_GaugeCistern", 1, 9, 3.95, .11, "collar")   # SanctuarySides.CisternStaffHeight: into the vault at y -1.58
staff("SM_PS_Side_GaugeChannel", 10, 13, 4.6 * StaffStep, .17, "cap")

# =========================================================================================== B handwheel
# Post frame: +z = towards the cascade; the wheel turns at (0, 1.05, -.14), on the player's side (-z).
p = piece("SM_PS_Side_HandwheelPost")
p.box(-.22, .22, -.02, .1, -.22, .22, STONE)                                     # plinth
p.box(-.17, .17, .09, .16, -.17, .17, IRON)                                      # cast base
p.cyl((0, .15, 0), (0, .9, 0), .085, .065, 8, IRON, rot=math.pi / 8)            # fluted column (octagonal)
p.cyl((0, .2, 0), (0, .26, 0), .1, .1, 8, IRON, rot=math.pi / 8)                 # collar ring
p.box(-.11, .11, .89, 1.2, -.1, .1, IRON)                                        # bearing head
p.box(-.125, .125, 1.19, 1.23, -.115, .115, IRON)                                # head cap
p.cyl((0, 1.05, .02), (0, 1.05, -.13), .035, None, 10, BRONZE)                   # spindle to the wheel
p.cyl((0, 1.05, .09), (0, 1.05, .25), .045, None, 10, BRONZE)                    # drive shaft out of the back (towards the cascade)
p.box(-.09, .09, .96, 1.14, .24, .32, IRON)                                      # bevel box at the back
p.cyl((0, .96, .28), (0, -.02, .28), .03, None, 8, BRONZE)                       # rod down into the paving (the linkage runs under)
p.box(-.07, .07, -.02, .03, .21, .35, BRONZE)                                    # floor gland

p = piece("SM_PS_Side_Handwheel")   # Spin frame: wheel in XY, axis z, player at -z
p.torus((0, 0, 0), .28, .028, 28, 8, BRONZE)
for i in range(6):
    a = 2 * math.pi * i / 6 + math.pi / 6
    p.cyl((math.cos(a) * .045, math.sin(a) * .045, 0), (math.cos(a) * .27, math.sin(a) * .27, 0), .013, .011, 6, BRONZE)
p.cyl((0, 0, .05), (0, 0, -.05), .055, None, 12, BRONZE)                        # hub
p.cyl((0, 0, -.05), (0, 0, -.07), .035, None, 12, BRONZE)                       # hub nut
p.cyl((.28, 0, -.02), (.28, 0, -.15), .02, .024, 8, IRON)                       # grip knob (dark wood)

# Gate leaf: modelled at unit scale round the leaf centre (runtime undoes the greybox cube's scale).
p = piece("SM_PS_Side_GateLeaf")
p.box(-1.2, 1.2, -1.39, 1.39, -.055, .045, IRON)                                 # plate
for y in (-1.15, -.4, .4, 1.15):                                                  # straps with rivets
    p.box(-1.19, 1.19, y - .06, y + .06, .044, .062, IRON)
    for k in range(9):
        x = -1.05 + k * 2.1 / 8
        p.cyl((x, y, .06), (x, y, .075), .016, .011, 6, BRONZE)
for x in (-1.12, 1.12):                                                           # side stiles
    p.box(x - .05, x + .05, -1.38, 1.38, .044, .06, IRON)
p.box(-.18, .18, -1.36, -1.25, .04, .1, BRONZE)                                  # lifting lug (sunk into the plate)

# Niche: frame at the gate's bottom centre, room behind (-z). Colliders stay the greybox boxes.
p = piece("SM_PS_Side_Niche")
J = .008   # joint reveal between ashlar blocks
for sx in (-1, 1):
    x0, x1 = sorted((sx * 1.2, sx * 1.52))
    for k, (y0, y1) in enumerate(((0, .72), (.72, 1.4), (1.4, 2.1), (2.1, 2.8))):
        g = .02 if k % 2 else 0
        p.box(x0 - (g if sx < 0 else 0), x1 + (g if sx > 0 else 0), y0 + J, y1 - J, -.2, .21 + g, STONE)
    p.box(x0 - .03, x1 + .03, -.02, .08, -.22, .25, STONE)                    # jamb plinth
    # gate guides on the jamb faces
    gx = sx * 1.2
    p.box(min(gx, gx - sx * .05), max(gx, gx - sx * .05), 0, 2.8, .115, .15, BRONZE)
    p.box(min(gx, gx - sx * .05), max(gx, gx - sx * .05), 0, 2.8, -.08, -.045, BRONZE)
# segmental arch over the opening: 9 voussoirs round a circle through (+-1.5, 2.8) and (0, 3.05)
R = (1.5 ** 2 + .25 ** 2) / (2 * .25); cy = 3.05 - R
half = math.asin(1.52 / R)
for i in range(9):
    a0 = math.pi / 2 + half - 2 * half * i / 9 - .002; a1 = math.pi / 2 + half - 2 * half * (i + 1) / 9 + .002
    pts = [(math.cos(a) * R, cy + math.sin(a) * R) for a in (a0, a1)] + [(math.cos(a) * (R + (.42 if i == 4 else .34)), cy + math.sin(a) * (R + (.42 if i == 4 else .34))) for a in (a1, a0)]
    pts = [(x, max(y, 2.8)) for x, y in pts]
    p.prism(pts, -.19, .25 if i == 4 else .23, STONE)
p.box(-1.6, 1.6, 2.8, 3.42, -.2, .2, STONE)                                     # spandrel wall
p.box(-1.68, 1.68, 3.4, 3.5, -.24, .27, STONE)                                   # cornice
p.box(-1.62, 1.62, 3.49, 3.56, -.21, .24, STONE)
# room: ashlar coursing on the inner faces, flags on the floor, two stone ribs under the roof
for sx in (-1, 1):
    xi = sx * 1.2
    for r, (y0, y1) in enumerate(((0, .62), (.62, 1.24), (1.24, 1.86), (1.86, 2.48), (2.48, 3.1))):
        zs = (-.2, -1.0, -1.8, -2.6) if r % 2 == 0 else (-.2, -.6, -1.4, -2.2, -2.6)
        for z0, z1 in zip(zs[1:], zs):
            p.box(min(xi, xi + sx * .3), max(xi, xi + sx * .3) - (.0 if sx > 0 else 0), y0 + J, y1 - J, z0 + J, z1 - J, STONE)
            # the inner face is the block's xi side; blocks stand .3 deep into the wall like the collider
for r, (y0, y1) in enumerate(((0, .62), (.62, 1.24), (1.24, 1.86), (1.86, 2.48), (2.48, 3.1))):
    xs = (-1.2, -.4, .4, 1.2) if r % 2 == 0 else (-1.2, -.8, 0, .8, 1.2)
    for x0, x1 in zip(xs, xs[1:]):
        p.box(x0 + J, x1 - J, y0 + J, y1 - J, -2.7, -2.6, STONE)
for i in range(4):
    for j in range(3):
        p.box(-1.2 + i * .6 + J, -1.2 + (i + 1) * .6 - J, -.08, .012, -2.6 + j * .8 + J, -2.6 + (j + 1) * .8 - J, STONE)
for sx in (-1, 1):
    p.box(*sorted((sx * 1.21, sx * 1.5)), 0, 3.1, -2.6, -.2, STONE)                # wall backing, 1 cm behind the blocks
    p.box(*sorted((sx * 1.21, sx * 1.51)), J, 2.8 - J, -.19, .2, STONE)           # jamb core
p.box(-1.2, 1.2, 0, 3.1, -2.72, -2.61, STONE)                                    # back wall backing
p.box(-1.2, 1.2, -.1, .002, -2.6, -.2, STONE)                                    # floor bed
p.box(-1.2, 1.2, 3.1, 3.2, -2.7, -.2, STONE)                                     # roof slab
for z in (-.9, -1.9):
    p.box(-1.2, 1.2, 2.92, 3.11, z - .12, z + .12, STONE)                        # roof ribs

# Stage painting on the back wall (z -2.6): gilt frame, canvas with the painted stage.
p = piece("SM_PS_Side_StagePainting")
cx, cy0, cw, ch = 0, 1.45, 1.7, 1.2
for k, (x0, x1, y0, y1) in enumerate(((-.95, .95, 2.05, 2.15), (-.95, .95, .75, .85), (-.95, -.85, .84, 2.06), (.85, .95, .84, 2.06))):
    p.box(x0, x1, y0, y1, -2.6, -2.545 - (.003 if k > 1 else 0), BRONZE)      # side bars 3 mm lower: no coplanar corners
for k, (x0, x1, y0, y1) in enumerate(((-.93, .93, 2.08, 2.13), (-.93, .93, .77, .82), (-.93, -.88, .83, 2.07), (.88, .93, .83, 2.07))):
    p.box(x0, x1, y0, y1, -2.55, -2.53 - (.003 if k > 1 else 0), BRONZE)
p.box(-.08, .08, 2.12, 2.22, -2.6, -2.53, BRONZE)                                # crest
p.box(-.85, .85, .85, 2.05, -2.57, -2.562, CANVAS)                               # canvas
p.box(-.86, .86, .84, 2.06, -2.6, -2.567, IRON)                                  # stretcher behind the canvas

# =========================================================================================== C attic 13
# Root frame: +z towards the reader (north). Panes stay runtime (lamp materials) at z .04..0.08, x = 3.25 - 1.3 i.
p = piece("SM_PS_Side_Attic")
p.box(-4.2, 4.2, -1.45, 1.0, -3.0, 0.0, STONE)                                   # attic wall
for x in (-3.9, -2.6, -1.3, 0, 1.3, 2.6, 3.9):                                  # pilasters between the windows
    w = .3 if abs(x) > 3.5 else .2
    p.box(x - w / 2, x + w / 2, -1.45, .95, -.01, .12, STONE)
for i in range(6):
    x = 3.25 - 1.3 * i
    p.box(x - .44, x + .44, -.85, -.75, -.01, .1, STONE)                         # sill
    p.box(x - .46, x + .46, -.88, -.84, -.01, .14, STONE)
    for sx in (-1, 1):
        p.box(*sorted((x + sx * .34, x + sx * .42)), -.76, .8, -.01, .1, STONE)
    p.box(x - .42, x + .42, .75, .86, -.01, .1, STONE)                           # lintel
    p.prism([(x - .48, .86), (x + .48, .86), (x, 1.02)], -.01, .13, STONE)      # small pediment
p.box(-4.35, 4.35, -1.55, -1.42, -3.05, .16, STONE)                              # string course
p.box(-4.32, 4.32, 1.0, 1.1, -3.05, .22, STONE)                                   # cornice, two steps
p.box(-4.4, 4.4, 1.1, 1.22, -3.08, .3, STONE)
# mansard: front slope from the cornice back and up, hipped ends
mans = [(-4.15, 1.21, .12), (4.15, 1.21, .12), (3.4, 2.25, -1.0), (-3.4, 2.25, -1.0)]
back = [(-4.15, 1.21, -2.95), (4.15, 1.21, -2.95), (3.4, 2.25, -2.0), (-3.4, 2.25, -2.0)]
vs = [p.v(q) for q in mans] + [p.v(q) for q in back]
for ids in ((0, 1, 2, 3), (4, 7, 6, 5), (0, 3, 7, 4), (1, 5, 6, 2), (3, 2, 6, 7), (0, 4, 5, 1)):
    p.face([vs[i] for i in ids], IRON)
p.box(-3.45, 3.45, 2.24, 2.32, -2.05, -.95, BRONZE)                              # ridge flashing
# central gable for the 13: blank plaque at y 1.6..2.4, label at z .03
p.box(-1.3, 1.3, 1.2, 2.5, -1.5, -.05, STONE)
p.prism([(-1.45, 2.48), (1.45, 2.48), (0, 3.05)], -1.5, .0, STONE)
p.box(-1.4, 1.4, 2.42, 2.5, -1.52, .04, STONE)                                    # pediment base moulding
for sx in (-1, 1):
    p.box(sx * 1.3 - .09, sx * 1.3 + .09, 1.2, 2.44, -.08, .02, STONE)           # gable pilasters
p.box(-.62, .62, 1.58, 2.42, -.06, .005, BRONZE)                                 # blank bronze plaque for "13"
p.box(-.66, .66, 1.54, 1.6, -.06, .015, STONE)
p.cyl((0, 3.05, -.75), (0, 3.4, -.75), .05, .02, 8, BRONZE)                      # finial

# =========================================================================================== E valve 114
# Plate frame: +z towards the reader; label at z .015.
p = piece("SM_PS_Side_ValvePlate")
p.box(-.21, .21, -.1, .1, -.012, .004, BRONZE)                                    # plate
for (x0, x1, y0, y1) in ((-.21, .21, .085, .1), (-.21, .21, -.1, -.085), (-.21, -.195, -.085, .085), (.195, .21, -.085, .085)):
    p.box(x0, x1, y0, y1, .003, .011, BRONZE)                                     # raised border
for x in (-.18, .18):
    for y in (-.065, .065):
        p.cyl((x, y, .004), (x, y, .014), .009, .006, 6, BRONZE)                 # rivets
p.box(-.17, .17, .1, .13, -.04, -.005, IRON)                                     # hanger strap over the top
for x in (-.15, .15):
    p.box(x - .012, x + .012, .1, .16, -.06, -.03, IRON)

# =========================================================================================== F round window
# Window frame: ring in local XY round the origin, facing the pavilion (+z). Post stays a world collider box.
p = piece("SM_PS_Side_RoundWindow")
p.annulus((0, 0), .4, .55, -.07, .07, 40, STONE)
p.torus((0, 0, 0), .4, .018, 40, 6, BRONZE, sz=4.0)                               # bronze bead on the inner arris
p.annulus((0, 0), .55, .6, -.05, .05, 40, STONE)                                 # outer fillet
for a in (math.pi / 2, 0, math.pi):
    c = Vector((math.cos(a), math.sin(a), 0))
    t = Vector((-c.y, c.x, 0))
    q = [c * .5 + t * .07, c * .5 - t * .07, c * .68 - t * .09, c * .68 + t * .09]
    q = q if (q[1] - q[0]).cross(q[2] - q[1]).z > 0 else list(reversed(q))
    p.prism([(v.x, v.y) for v in q], -.09, .09, STONE)                           # keystones
p.box(-.09, .09, -.66, -.5, -.09, .09, STONE)                                    # foot block onto the post

p = piece("SM_PS_Side_RoundWindowPost")   # world frame (root at the origin); post collider at y 7.5..8.68
RW = (-54.3 + .69 * 1.05, 7.5 + 1.65, -4.4 + .72 * 1.05)
p.box(RW[0] - .2, RW[0] + .2, 7.48, 7.6, RW[2] - .2, RW[2] + .2, STONE)
p.cyl((RW[0], 7.6, RW[2]), (RW[0], 8.5, RW[2]), .085, .065, 12, STONE)
p.cyl((RW[0], 7.62, RW[2]), (RW[0], 7.72, RW[2]), .12, .1, 12, STONE)
p.box(RW[0] - .12, RW[0] + .12, 8.48, 8.56, RW[2] - .12, RW[2] + .12, STONE)

# Pavilion silhouette (pav frame, scaled x3 at runtime; podium top at y .5, eave at 2.8, apex about 4).
p = piece("SM_PS_Side_Pavilion")
# The crag: weathered rock, not dressed stone (agent playtest 12-21 #11: a masonry drum with a flat top read as a plinth).
# Fissures run down the face (radial noise per bearing, slowly varying with height); two ledges break the strata.
random.seed(13)
N = 14
bearing = [random.uniform(-.16, .16) for _ in range(N)]
rings = []
for y, r, j in ((-10, 3.25, .05), (-7.5, 3.05, .06), (-5.2, 2.8, .07), (-4.3, 3.0, .05), (-4.0, 2.6, .05), (-2.2, 2.45, .07),
                (-1.5, 2.62, .05), (-1.25, 2.3, .06), (-.55, 2.28, .05), (-.08, 2.42, .03), (0.0, 2.36, 0.0)):
    ring = []
    for i in range(N):
        a = 2 * math.pi * (i + random.uniform(-.2, .2) * (y < -.1)) / N
        k = 1 + bearing[i] * (1 if y < -.1 else .25) + random.uniform(-j, j)
        dy = random.uniform(-.25, .25) if -9.5 < y < -.1 else 0
        ring.append((math.cos(a) * r * k, y + dy, math.sin(a) * r * k))
    rings.append(ring)
p.loft(rings, ROCK)
for a, d, h, w in ((.4, 2.25, .55, .7), (2.1, 2.2, .4, .55), (3.6, 2.3, .65, .8), (5.0, 2.15, .35, .5)):   # boulders on the rim
    c = (math.cos(a) * d, -.15, math.sin(a) * d)
    p.loft([[(c[0] + math.cos(t) * w * (1 + .2 * math.sin(3 * t + a)), c[1] - .2, c[2] + math.sin(t) * w * .8) for t in [2 * math.pi * q / 7 for q in range(7)]],
            [(c[0] + math.cos(t) * w * .8, c[1] + h * .7, c[2] + math.sin(t) * w * .65) for t in [2 * math.pi * q / 7 for q in range(7)]],
            [(c[0] + math.cos(t) * w * .35, c[1] + h, c[2] + math.sin(t) * w * .3) for t in [2 * math.pi * q / 7 for q in range(7)]]], ROCK)
p.box(-1.85, 1.85, -.05, .22, -1.85, 1.85, STONE)                                 # podium, two steps
p.box(-1.7, 1.7, .2, .5, -1.7, 1.7, STONE)
for i in range(4):
    x, z = (-1 if i % 2 == 0 else 1) * 1.3, (-1 if i < 2 else 1) * 1.3
    p.cyl((x, .5, z), (x, 2.72, z), .1, .09, 8, TIMBER)
for (x0, x1, z0, z1) in ((-1.3, 1.3, -1.36, -1.24), (-1.3, 1.3, 1.24, 1.36), (-1.36, -1.24, -1.3, 1.3), (1.24, 1.36, -1.3, 1.3)):
    p.box(x0, x1, 2.45, 2.7, z0, z1, TIMBER)                                      # lintels
for (x0, x1, z0, z1) in ((-1.3, 1.3, 1.25, 1.35), (-1.35, -1.25, -1.3, 1.3), (1.25, 1.35, -1.3, 1.3)):
    p.box(x0, x1, .85, .95, z0, z1, TIMBER)                                       # bench rails on three sides (front open)
    p.box(x0, x1, .5, .58, z0, z1, TIMBER)
def roof_ring(h, y, lift):
    # square ring with corners lifted (upturned eaves), 3 points a side
    pts = []
    for side in range(4):
        for k in range(3):
            t = -1 + k * 2 / 3
            x, z = [(t, -1), (1, t), (-t, 1), (-1, -t)][side]
            corner = 1 if k == 0 else 0
            pts.append((x * h, y + lift * corner, z * h))
    return pts
p.loft([roof_ring(2.05, 2.72, .32), roof_ring(2.05, 2.86, .36), roof_ring(1.45, 3.2, .12), roof_ring(.75, 3.62, .03), roof_ring(.18, 3.85, 0)], IRON)
p.cyl((0, 3.8, 0), (0, 4.35, 0), .12, .04, 8, BRONZE)

# =========================================================================================== D moon rig
# World frame. The crescent pieces stay runtime meshes (SanctuarySides.Slab, exact on the sight lines); this is the
# fly rig they hang from: a bronze mast on the aqueduct's south parapet (top y 8.30, z -14.62), a boom back over the
# pieces, one batten per piece and a wire down to the piece's highest front corner. Same maths as BuildMoon.
MoonEye, MoonLook = Vector((-34.3, 12.15, -34.03)), Vector((-24, 15.5, -14))
MoonDistance, MoonRadius = 11.0, 1.9
MoonDepths = [.62, 1.55, .8, 1.9, 1.1, .7, 1.35, 2.05, .9, 1.7, .75, 1.25]
fw = (MoonLook - MoonEye).normalized()
rt = Vector((fw.z, 0, -fw.x)).normalized()          # Unity LookRotation: x = cross(up, forward)
upv = fw.cross(rt) * -1 if fw.cross(rt).y < 0 else fw.cross(rt)
centre = MoonEye + fw * MoonDistance
def inner(a):
    d = Vector((math.cos(a), math.sin(a))); c = Vector((.42, .18))
    b = d.dot(c); disc = b * b - (c.length_squared - .74 * .74)
    t = b + math.sqrt(disc) if disc > 0 else 0
    t = max(0, min(t, .98)); return d * t
tops = []
for i, depth in enumerate(MoonDepths):
    n = len(MoonDepths)
    a0 = math.radians(78 + (328 - 78) * i / n); a1 = math.radians(78 + (328 - 78) * (i + 1) / n)
    pts = [Vector((math.cos(a0 + (a1 - a0) * k / 3), math.sin(a0 + (a1 - a0) * k / 3))) for k in range(4)]
    pts += [inner(a0 + (a1 - a0) * k / 3) for k in range(3, -1, -1)]
    world = [centre + (rt * q.x + upv * q.y) * MoonRadius for q in pts]
    front = [MoonEye + (w - MoonEye) * depth for w in world]
    tops.append(max(front, key=lambda v: v.y))
p = piece("SM_PS_Side_MoonRig")
base = Vector((-26.5, 8.30, -14.62))
BOOM_Y, TOP_Y = 19.6, 21.2
p.box(base.x - .3, base.x + .3, base.y - .02, base.y + .06, base.z - .2, base.z + .2, BRONZE)      # base plate on the parapet
p.cyl(base, (base.x, TOP_Y, base.z), .13, .1, 12, BRONZE)                                          # mast
for y in range(10, 21, 2):
    p.cyl((base.x, y, base.z), (base.x, y + .12, base.z), .16, .16, 12, BRONZE)                   # collars
p.cyl((base.x, TOP_Y, base.z), (base.x, TOP_Y + .25, base.z), .14, .05, 12, BRONZE)               # cap
near = sum((tops[k] for k in (0, 2, 5, 10)), Vector()) / 4
dirb = Vector((near.x - base.x, 0, near.z - base.z)); L = dirb.length + 1.2; dirb.normalize()
root = Vector((base.x, BOOM_Y, base.z)); tip = root + dirb * L
p.cyl(root, tip, .075, .05, 10, BRONZE)                                                            # boom
p.cyl((base.x, BOOM_Y - 2.5, base.z), root + dirb * 3.5, .04, None, 8, BRONZE)                    # knee brace
p.cyl((base.x, TOP_Y, base.z), tip, .012, None, 6, IRON)                                           # stays
p.cyl((base.x, TOP_Y, base.z), root + dirb * (L * .55), .012, None, 6, IRON)
back = Vector((base.x, base.y + .05, base.z)) - dirb * 3.0
p.cyl((base.x, TOP_Y, base.z), back, .014, None, 6, IRON)                                          # backstay to the parapet
p.box(back.x - .1, back.x + .1, back.y - .05, back.y + .05, back.z - .1, back.z + .1, BRONZE)
side = Vector((-dirb.z, 0, dirb.x))
for t in tops:
    rel = Vector((t.x - root.x, 0, t.z - root.z))
    s_along = max(.4, min(L - .1, rel.dot(dirb)))
    on = root + dirb * s_along
    off = rel.dot(side)
    end = on + side * off
    hw = abs(off) + .35
    # From the boom out to just past the wire: an overhang on the far side of the boom read as a stray bar (playtest 12-21).
    a_ = on - side * (.06 if off >= 0 else -.06); b_ = on + side * (off + (.1 if off >= 0 else -.1))
    p.cyl(a_ + Vector((0, -.09, 0)), b_ + Vector((0, -.09, 0)), .028, None, 6, BRONZE)            # batten under the boom
    p.cyl(on + Vector((0, -.12, 0)), on + Vector((0, .06, 0)), .045, None, 8, BRONZE)              # clamp
    p.cyl(end + Vector((0, -.09, 0)), t + Vector((0, .02, 0)), .006, None, 4, IRON)                # wire
    p.cyl(t + Vector((0, .1, 0)), t + Vector((0, -.02, 0)), .02, .02, 6, BRONZE)                    # shackle on the piece


# =========================================================================================== G vault walk (batch 2)
# Medallion ring: frame of the runtime group "Medallion ring" (LookRotation(right)): local XY lies on the old floor,
# +z goes into the stone, the floor face is at z +.01. A bronze inlay band round the existing medallion, a bead inside,
# twelve hour ticks outside and a terminal where the guide line comes in (world z -26.7: local x -1.16, top).
p = piece("SM_PS_Side_MedallionRing")
p.annulus((0, 0), 2.5, 2.7, -.028, .02, 64, BRONZE)
p.annulus((0, 0), 2.38, 2.53, -.016, .015, 64, BRONZE)              # bead, set into the band's inner edge
for i in range(12):
    a = 2 * math.pi * i / 12 + math.pi / 2
    d = Vector((math.cos(a), math.sin(a), 0)); t = Vector((-d.y, d.x, 0))
    L = .34 if i % 3 == 0 else .2
    w = .05 if i % 3 == 0 else .035
    q = [d * 2.66 + t * w, d * 2.66 - t * w, d * (2.72 + L) - t * w * .35, d * (2.72 + L) + t * w * .35]
    p.loft([[(v.x, v.y, -.022) for v in q], [(v.x, v.y, .018) for v in q]], BRONZE)
ga = math.atan2(math.sqrt(2.6 ** 2 - 1.16 ** 2), -1.16)                # where the guide line meets the ring
d = Vector((math.cos(ga), math.sin(ga), 0)); t = Vector((-d.y, d.x, 0))
tip = [d * 2.64, d * 3.05 + t * .16, d * 2.98, d * 3.05 - t * .16]
p.loft([[(v.x, v.y, -.032) for v in reversed(tip)], [(v.x, v.y, .017) for v in reversed(tip)]], BRONZE)

# Guide-line link: frame of SanctuaryVaultWalk.Slab (x along the arc, y out of the stone, z along the nave), origin
# on the stone face. A bevelled bronze inlay .34 long (marks are .38 m or more apart: no overlap) with two rivets.
p = piece("SM_PS_Side_GuideLink")
hw, hz = .17, .055
p.loft([[(-hw, -.012, -hz), (hw, -.012, -hz), (hw, -.012, hz), (-hw, -.012, hz)],
        [(-hw, .006, -hz), (hw, .006, -hz), (hw, .006, hz), (-hw, .006, hz)],
        [(-hw + .012, .014, -hz + .012), (hw - .012, .014, -hz + .012), (hw - .012, .014, hz - .012), (-hw + .012, .014, hz - .012)]], BRONZE)
for x in (-.12, .12):
    p.cyl((x, .013, 0), (x, .024, 0), .016, .008, 8, BRONZE, rot=.3)

# Skylight grille bar: same Slab frame, 17.9 m along z. A wrought bar with collars, square sockets at both ends.
p = piece("SM_PS_Side_GrilleBar")
p.cyl((0, 0, -8.95), (0, 0, 8.95), .026, None, 8, IRON, rot=math.pi / 8)
for k in range(1, 12):
    z = -8.95 + 17.9 * k / 12
    p.cyl((0, 0, z - .03), (0, 0, z + .03), .04, None, 8, IRON)
for z0, z1 in ((-8.95, -8.8), (8.8, 8.95)):
    p.box(-.06, .06, -.06, .06, z0, z1, IRON)

# ===================================================================================================== out
bpy.ops.wm.read_factory_settings(use_empty=True)
for s in SLOTS: bpy.data.materials.new(s)
info = {}
for pc in PIECES:
    ob = pc.finish()
    me = ob.data
    if pc.name == "SM_PS_Side_StagePainting":
        uv = me.uv_layers[0]
        for poly in me.polygons:
            if poly.material_index != CANVAS or poly.normal.y > -.9: continue   # front face (Unity +z = Blender -y)
            for li in poly.loop_indices:
                co = me.vertices[me.loops[li].vertex_index].co   # Blender (-x, -z, y)
                ux, uy = -co.x, co.z
                uv.data[li].uv = ((ux + .85) / 1.7, (uy - .85) / 1.2)
    cs = [Vector((-v.co.x, v.co.z, -v.co.y)) for v in me.vertices]
    info[pc.name] = {"tris": sum(len(q.vertices) - 2 for q in me.polygons),
                     "slots": sorted({SLOTS[q.material_index] for q in me.polygons}),   # before the remap below
                     "unity_min": [round(min(c[i] for c in cs), 3) for i in range(3)],
                     "unity_max": [round(max(c[i] for c in cs), 3) for i in range(3)], "coplanar_faces_pushed": pc.moved}
    # keep only used slots, in SLOTS order, so the FBX carries no empty materials
    idx = [q.material_index for q in me.polygons]
    used = sorted(set(idx))
    remap = {old: new for new, old in enumerate(used)}
    me.materials.clear()                       # clearing slots resets every face's index: write them back after
    for i in used: me.materials.append(bpy.data.materials[SLOTS[i]])
    for q, i in zip(me.polygons, idx): q.material_index = remap[i]

# stage painting texture: proscenium, red curtains with folds, boards, the painted door with a blank plate
W, H = 512, 362
img = bpy.data.images.new("T_PS_Side_StagePainting", W, H, alpha=False)
px = [0.0] * (W * H * 4)
def put(x, y, c):
    i = (y * W + x) * 4; px[i:i + 4] = [c[0], c[1], c[2], 1.0]
def lerp(a, b, t): return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))
random.seed(113)
for y in range(H):
    v = y / (H - 1)                      # 0 bottom .. 1 top (canvas y .85 .. 2.05)
    wy = .85 + v * 1.2
    for x in range(W):
        u = x / (W - 1); wx = -.85 + u * 1.7
        c = lerp((.05, .05, .08), (.11, .09, .12), v)                              # dark stage
        if wy < 1.06:                                                              # boards in perspective
            plank = (wx * (1.3 - (wy - .85) * 2)) * 9
            c = lerp((.32, .2, .1), (.42, .28, .15), .5 + .5 * math.sin(plank * 2))
            if abs(((wy - .85) * 40) % 1 - .5) > .46: c = lerp(c, (.12, .07, .04), .6)
        door = abs(wx) < .19 and 1.05 <= wy <= 1.72
        if door:
            c = (.22, .13, .08)
            if abs(wx) > .16 or wy > 1.69: c = (.75, .58, .28)                     # gilt door frame
            elif abs(abs(wx) - .08) < .006 or abs(wy - 1.38) < .006: c = (.13, .07, .04)   # panel lines
            if (wx - .1) ** 2 + (wy - 1.37) ** 2 < .0004: c = (.85, .7, .35)       # knob
        if abs(wx) < .11 and 1.74 <= wy <= 1.82: c = (.7, .55, .28)                # blank number plate
        side = abs(wx) - .56                                                       # side curtains
        if side > 0:
            fold = .5 + .5 * math.sin((abs(wx)) * 70)
            c = lerp((.32, .03, .04), (.62, .08, .07), fold * (1 - side * .6))
        if wy > 1.86 - .03 * math.sin(wx * 26) ** 2:                               # valance with scallops
            fold = .5 + .5 * math.sin(wx * 40)
            c = lerp((.4, .04, .05), (.66, .1, .08), fold)
            if wy > 1.98: c = (.72, .55, .26)                                       # gilt proscenium edge
        if wy < 1.06 and abs(wx) > .56: c = lerp(c, (.3, .2, .1), .5)
        n = random.uniform(-.025, .025)
        vig = 1 - .35 * (abs(wx) / .85) ** 3
        put(x, y, tuple(max(0, min(1, (ch + n) * vig)) for ch in c))
img.pixels[:] = px
img.filepath_raw = str(OUT / "T_PS_Side_StagePainting.png"); img.file_format = 'PNG'; img.save()
mat = bpy.data.materials["M_PS_Side_Canvas"]; mat.use_nodes = True
tex = mat.node_tree.nodes.new("ShaderNodeTexImage"); tex.image = img
mat.node_tree.links.new(tex.outputs["Color"], mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"])

bpy.ops.wm.save_as_mainfile(filepath=str(HERE / "SanctuarySides.blend"))
for ob in list(bpy.context.scene.objects):
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=str(OUT / f"{ob.name}.fbx"), use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
                             mesh_smooth_type='FACE', use_triangles=True, embed_textures=False, add_leaf_bones=False)
info["_total_tris"] = sum(v["tris"] for k, v in info.items() if not k.startswith("_"))
(HERE / "build_info.json").write_text(json.dumps(info, indent=1))
print("SANCT_SIDES", json.dumps(info))
