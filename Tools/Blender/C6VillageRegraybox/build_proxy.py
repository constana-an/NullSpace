"""Chapter 6 (Snow Inn) village details: graybox re-do of four of dot's proxies (lead brief 2026-12-07).

GRAYBOX ONLY. Composition / silhouette / colour proxies for the lead's review, placed through *uncommitted*
ArtParts rows. Finals go through Data/Styles/SnowInnDressing.json + room compile, not through this script.

  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup \
      --python Tools/Blender/C6VillageRegraybox/build_proxy.py -- <out dir>

Writes <out>/SM_C6Regray_<Name>.blend + .fbx + ProxyReport.json. Blender Z-up, origin = bottom centre of the
prop's footprint (the ArtParts row's position is the support surface: cabinet top, veranda, cauldron lid).

1. MikanTeaTray   GUESTC: guest's tea tray on the northwest cabinet, four mikan in a sometsuke dish + kyusu +
                  two yunomi + one peel left open. Deeper orange, calyx on each, leaf on the top one.
2. DryingSieve    SIDE: wide shallow woven zaru (radial spokes + rings) on an upturned tub, round daikon slices
                  and flattened dried persimmons laid out to dry. West end of the veranda, far from Plate_SIDE.
3. StumpAxeGloves BYARD: tall bark-sided splitting stump, axe bitten into the top with the handle low and
                  angled, one cotton work glove draped over the handle, the other hanging over the stump edge,
                  two split billets leaning on it. No disc silhouette.
4. SuribachiOnLid STOREK: footed suribachi (dark glaze outside, ochre combed inside) with the pestle leaning in
                  it, set on the west board of the iron cauldron's wooden lid. No floor board.
"""
import json, math, sys
from pathlib import Path
import bpy, bmesh
from mathutils import Vector, Matrix, Euler

out = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
out.mkdir(parents=True, exist_ok=True)

# ch6 palette (Tools/Blender/ch6/inn/ipal.py) + the few prop colours this round needs.
HEX = {
    'wood': '#3A2A24', 'wood_l': '#6B4B38', 'wood_m': '#4E3A2E', 'coffer': '#8A6A4C', 'hinoki': '#B48F66',
    'work_oak': '#896747', 'scroll': '#E8E0CC', 'indigo': '#2F3566', 'indigo_l': '#3D4C96', 'iron': '#2B3140',
    'bark': '#33241E',
    'mikan': '#E8781E',        # deep mikan orange (dot's ochre read as buns / eggs)
    'mikan_in': '#F2A54A',     # peel inside / pith
    'leaf': '#3E6B2C',         # mikan leaf + calyx
    'bamboo': '#C9AC6E',       # zaru floor
    'bamboo_d': '#8C7044',     # zaru rim + weave
    'daikon': '#EEE8D6',       # sliced radish
    'kaki': '#A8622E',         # dried persimmon: brown-orange, darker than mikan
    'endgrain': '#C29A68',     # fresh stump top
    'ring': '#94704A',         # end-grain growth ring
    'glove': '#DCCFB2',        # ecru cotton work glove (gunte)
    'glaze': '#3B2620',        # suribachi outer glaze
    'clay': '#C0875A',         # suribachi unglazed combed inside
    'comb': '#8E5A38',         # comb grooves
}


def srgb2lin(x):
    return x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4


PREFIX = 'M_C6Regray_'


def mat(k):
    tag = PREFIX + k
    m = bpy.data.materials.get(tag)
    if m is None:
        h = HEX[k]
        rgb = tuple(srgb2lin(int(h[i:i + 2], 16) / 255) for i in (1, 3, 5))
        m = bpy.data.materials.new(tag)
        m.diffuse_color = (*rgb, 1)
        m.use_nodes = True
        p = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
        p.inputs['Base Color'].default_value = (*rgb, 1)
        p.inputs['Roughness'].default_value = .85
    return m


def obj_from_bm(name, bm, key):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    if isinstance(key, str):
        o.data.materials.append(mat(key))
    else:  # per-face keys
        for k in dict.fromkeys(key):
            o.data.materials.append(mat(k))
        for p, k in zip(o.data.polygons, key):
            p.material_index = o.data.materials.find(mat(k).name)
    return o


def place(o, loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1)):
    o.location = loc
    o.rotation_euler = rot
    o.scale = scale
    return o


def lathe(name, prof, n=16, keys=None, cap_bottom=True, cap_top=True, top_key=None, bottom_key=None):
    """prof = [(z, r)] bottom to top; keys = colour per band (len(prof)-1) + caps."""
    bm = bmesh.new()
    rings = []
    for z, r in prof:
        rings.append([bm.verts.new((r * math.cos(math.tau * i / n), r * math.sin(math.tau * i / n), z)) for i in range(n)])
    fk = []
    for j in range(len(rings) - 1):
        for i in range(n):
            a, b = rings[j][i], rings[j][(i + 1) % n]
            c, d = rings[j + 1][(i + 1) % n], rings[j + 1][i]
            bm.faces.new((a, b, c, d))
            fk.append(keys[j] if keys else 'scroll')
    if cap_bottom:
        bm.faces.new(list(reversed(rings[0])))
        fk.append(bottom_key or (keys[0] if keys else 'scroll'))
    if cap_top:
        bm.faces.new(rings[-1])
        fk.append(top_key or (keys[-1] if keys else 'scroll'))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return obj_from_bm(name, bm, fk if keys else 'scroll')


def box(name, size, key, loc=(0, 0, 0), rot=(0, 0, 0)):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    return place(obj_from_bm(name, bm, key), loc, rot)


def ellipsoid(name, r, key, loc=(0, 0, 0), rot=(0, 0, 0), seg=10, rings=6):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=1)
    bmesh.ops.scale(bm, vec=r, verts=bm.verts)
    return place(obj_from_bm(name, bm, key), loc, rot)


def cyl(name, r, h, key, loc=(0, 0, 0), rot=(0, 0, 0), n=10, r2=None):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=n, radius1=r, radius2=r if r2 is None else r2, depth=h)
    bmesh.ops.translate(bm, vec=(0, 0, h / 2), verts=bm.verts)  # base at z=0
    return place(obj_from_bm(name, bm, key), loc, rot)


def slab_path(name, pts, w, t, key):
    """A bent cloth strip: centre points (x,z) in the XZ plane, width w along Y, thickness t."""
    bm = bmesh.new()
    rows = []
    for i, (x, z) in enumerate(pts):
        a = Vector(pts[max(i - 1, 0)]); b = Vector(pts[min(i + 1, len(pts) - 1)])
        d = (b - a).normalized(); nrm = Vector((-d.y, d.x)) * (t / 2)
        row = []
        for sy in (-w / 2, w / 2):
            for s in (-1, 1):
                row.append(bm.verts.new((x + nrm.x * s, sy, z + nrm.y * s)))
        rows.append(row)  # [y-,out-],[y-,out+],[y+,out-],[y+,out+]
    for j in range(len(rows) - 1):
        A, B = rows[j], rows[j + 1]
        for q in ((0, 1), (1, 3), (3, 2), (2, 0)):
            bm.faces.new((A[q[0]], A[q[1]], B[q[1]], B[q[0]]))
    bm.faces.new((rows[0][0], rows[0][2], rows[0][3], rows[0][1]))
    bm.faces.new((rows[-1][0], rows[-1][1], rows[-1][3], rows[-1][2]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return obj_from_bm(name, bm, key)


# --------------------------------------------------------------------------------------------------- 1 GUESTC
def mikan(name, loc, top_leaf=False, tilt=(0, 0, 0)):
    m = ellipsoid(name, (.037, .037, .031), 'mikan', loc, tilt, seg=10, rings=6)
    cz = loc[2] + .031
    cyl(name + '_Calyx', .009, .004, 'leaf', (loc[0], loc[1], cz - .001), n=6)
    if top_leaf:
        # one leaf, flat, pointing out from the calyx
        bm = bmesh.new()
        vs = [bm.verts.new(p) for p in ((0, 0, 0), (.022, -.011, .004), (.052, 0, .002), (.022, .011, .004))]
        bm.faces.new(vs)
        f2 = bmesh.ops.extrude_face_region(bm, geom=bm.faces[:])
        bmesh.ops.translate(bm, vec=(0, 0, -.003), verts=[v for v in f2['geom'] if isinstance(v, bmesh.types.BMVert)])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        place(obj_from_bm(name + '_Leaf', bm, 'leaf'), (loc[0] + .004, loc[1], cz + .001), (0, -.25, .6))
    return m


def build_mikan_tray():
    # lacquered dark tray 0.44 x 0.27 (long side = X)
    box('Tray_Base', (.44, .27, .012), 'wood', (0, 0, .006))
    for nm, s, l in (('N', (.44, .014, .022), (0, .128, .023)), ('S', (.44, .014, .022), (0, -.128, .023)),
                     ('E', (.014, .242, .022), (.213, 0, .023)), ('W', (.014, .242, .022), (-.213, 0, .023))):
        box('Tray_Rim' + nm, s, 'wood', l)
    # sometsuke dish: ivory with an indigo rim band, shallow
    dx, dy = -.105, .005
    d = lathe('Dish', [(0, .045), (.008, .05), (.024, .08), (.032, .088), (.032, .079), (.012, .058)], 14,
              ['scroll', 'scroll', 'indigo_l', 'indigo_l', 'scroll'], top_key='scroll')
    place(d, (dx, dy, .012))
    base = .012 + .012 + .031  # dish floor + mikan half height
    for i, a in enumerate((0.3, 2.4, 4.5)):
        mikan('Mikan_%d' % i, (dx + .040 * math.cos(a), dy + .040 * math.sin(a), base - .002), tilt=(.15 * math.cos(a), .15 * math.sin(a), 0))
    mikan('Mikan_Top', (dx, dy, base + .045), top_leaf=True)
    # one peeled open on the tray: five-petal peel star, pith up, with the peeled fruit beside it
    bm = bmesh.new()
    c = bm.verts.new((0, 0, 0))
    ring = []
    for i in range(10):
        a = math.tau * i / 10
        r = .045 if i % 2 == 0 else .018
        ring.append(bm.verts.new((r * math.cos(a), r * math.sin(a), .006 if i % 2 == 0 else 0)))
    for i in range(10):
        bm.faces.new((c, ring[i], ring[(i + 1) % 10]))
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=.004)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    place(obj_from_bm('Peel', bm, 'mikan_in'), (.0, -.075, .0125), (0, 0, .3))
    ellipsoid('Mikan_Peeled', (.030, .030, .025), 'mikan_in', (.0, -.075, .0125 + .004 + .025))
    # kyusu (side-handled teapot) in indigo glaze
    tx, ty = .125, .055
    body = lathe('Kyusu', [(0, .035), (.012, .052), (.035, .058), (.058, .045), (.066, .028)], 12, ['indigo_l'] * 5)
    place(body, (tx, ty, .012))
    cyl('Kyusu_Lid', .03, .008, 'indigo_l', (tx, ty, .012 + .066), n=12)
    cyl('Kyusu_Knob', .008, .012, 'indigo', (tx, ty, .012 + .074), n=6)
    cyl('Kyusu_Spout', .011, .05, 'indigo_l', (tx - .05, ty, .012 + .028), (0, -1.0, 0), n=8, r2=.007)
    cyl('Kyusu_Handle', .011, .075, 'wood_m', (tx, ty - .05, .012 + .035), (1.4, 0, -.35), n=8, r2=.009)
    # two yunomi, ivory with indigo band; one on the tray's south edge near the peel
    for i, (x, y) in enumerate(((.085, -.072), (.165, -.06))):
        place(lathe('Yunomi_%d' % i, [(0, .025), (.006, .03), (.05, .033), (.062, .034), (.072, .034)], 12,
                    ['scroll', 'scroll', 'indigo_l', 'scroll', 'scroll'], cap_top=False), (x, y, .012))
        cyl('Tea_%d' % i, .031, .001, 'work_oak', (x, y, .012 + .058), n=12)


# --------------------------------------------------------------------------------------------------- 2 SIDE
def zaru(R, base_z, tag):
    """Wide shallow woven bamboo tray, floor at base_z; returns its objects."""
    floor = place(lathe(tag + '_Floor', [(0, .14 * R / .32), (.02, .26 * R / .32), (.035, R - .012)], 20,
                        ['bamboo', 'bamboo', 'bamboo'], cap_top=False), (0, 0, base_z))
    sol = floor.modifiers.new('Woven floor has two faces', 'SOLIDIFY')  # seen from below / behind when leaning
    sol.thickness = .006
    bpy.context.view_layer.objects.active = floor
    bpy.ops.object.modifier_apply(modifier=sol.name)
    objs = [floor]
    objs.append(place(lathe(tag + '_Rim', [(.03, R - .014), (.055, R), (.062, R + .004), (.062, R - .016), (.03, R - .03)],
                            24, ['bamboo_d'] * 5, cap_bottom=False, cap_top=False), (0, 0, base_z)))
    objs.append(cyl(tag + '_Centre', .14 * R / .32, .004, 'bamboo', (0, 0, base_z), n=20))
    for rr, zz in ((.1, .004), (.19, .012), (.26, .022)):
        rr *= R / .32
        objs.append(place(lathe(tag + '_Ring', [(0, rr - .006), (.004, rr - .006), (.004, rr + .006), (0, rr + .006)],
                                20, ['bamboo_d'] * 4, cap_bottom=False, cap_top=False), (0, 0, base_z + zz)))
    for i in range(16):
        a = math.tau * i / 16
        L = R - .03
        o = box(tag + '_Spoke', (L, .008, .004), 'bamboo_d', (math.cos(a) * L / 2, math.sin(a) * L / 2, base_z + .012))
        o.rotation_euler = Euler((0, -0.09, a), 'XYZ')
        objs.append(o)
    return objs


def build_drying_sieve():
    # short upturned wooden tub as the stand
    tub = lathe('Tub', [(0, .19), (.05, .2), (.2, .205), (.36, .19), (.38, .18)], 14, ['coffer'] * 5)
    for z in (.05, .30):
        place(lathe('Hoop', [(0, .207), (.03, .209)], 14, ['bamboo_d', 'bamboo_d'], cap_bottom=False, cap_top=False),
              (0, 0, z))
    top = .38
    R = .33
    tray = zaru(R, top, 'Zaru')
    # contents: daikon rounds on one half, dried persimmons (flattened, brown-orange, four-lobed calyx) on the other
    import random
    rnd = random.Random(6)
    k = 0
    for ring_r, cnt in ((.07, 4), (.15, 7), (.23, 9)):
        for i in range(cnt):
            a = math.pi * (i + .5) / cnt + .1 + rnd.uniform(-.08, .08)
            x, y = ring_r * math.cos(a), ring_r * math.sin(a)
            z = top + .006 + .09 * ring_r * ring_r * 1.2
            r = rnd.uniform(.03, .038)
            tray.append(cyl('Daikon_%d' % k, r, .008, 'daikon', (x, y, z),
                            (rnd.uniform(-.12, .12), rnd.uniform(-.12, .12), 0), n=10))
            k += 1
    for i, (ring_r, a) in enumerate(((.085, 4.0), (.16, 3.55), (.165, 4.4), (.16, 5.25), (.245, 3.6), (.25, 4.3),
                                     (.245, 5.0), (.1, 5.3))):
        x, y = ring_r * math.cos(a), ring_r * math.sin(a)
        z = top + .006 + .09 * ring_r * ring_r * 1.2
        tray.append(ellipsoid('Kaki_%d' % i, (.044, .038, .017), 'kaki', (x, y, z + .015), (0, 0, a), seg=9, rings=5))
        for j in range(2):
            tray.append(box('Kaki_Calyx_%d_%d' % (i, j), (.03, .008, .005), 'wood', (x, y, z + .032), (0, 0, a + j * math.pi / 2)))
    # tilt the loaded tray ~9 degrees toward the yard (set out to catch the light, not a table top)
    bpy.context.view_layer.update()
    T = Matrix.Translation((0, .12, top)) @ Matrix.Rotation(math.radians(-9), 4, 'X') @ Matrix.Translation((0, -.12, -top))
    for o in tray:
        o.matrix_world = T @ o.matrix_world
    # a second, empty zaru leaning against the tub on the wall side (+Y): the woven face reads in profile
    lean = zaru(.27, 0, 'ZaruLean')
    bpy.context.view_layer.update()
    T2 = Matrix.Translation((.08, .33, .0)) @ Matrix.Rotation(math.radians(68), 4, 'X') @ Matrix.Translation((0, .27, 0))
    for o in lean:
        o.matrix_world = T2 @ o.matrix_world


# --------------------------------------------------------------------------------------------------- 3 BYARD
def build_stump():
    H = .44
    n = 11
    prof = [(0, .27), (.05, .245), (.12, .232), (.38, .228), (H - .02, .23), (H, .225)]
    st = lathe('Stump', prof, n, ['bark'] * 5 + ['endgrain'])
    # bark irregularity
    for v in st.data.vertices:
        a = math.atan2(v.co.y, v.co.x)
        s = 1 + .05 * math.sin(3 * a + 1) + .03 * math.sin(7 * a)
        v.co.x *= s; v.co.y *= s
    # growth rings on the top, a hair proud
    for rr in (.07, .15):
        place(lathe('GrowthRing', [(0, rr - .006), (.0015, rr - .006), (.0015, rr + .006), (0, rr + .006)], n,
                    ['ring'] * 4, cap_bottom=False, cap_top=False), (0, 0, H))
    # axe bitten into the top: head mostly above the wood, handle low and angled (not a lever)
    yaw = .35
    handle_len = .72
    elev = math.radians(28)
    hx, hz = -.02, H + .085
    # head: poll-to-edge axis perpendicular to the handle, eye at the handle's foot, blade 7 cm into the wood
    perp = Vector((math.sin(elev), 0, math.cos(elev)))
    eye = Vector((hx - .04, 0, hz))
    head = box('AxeHead', (.10, .03, .16), 'iron')
    place(head, tuple(eye - perp * .045), (0, elev, 0))
    hnd = cyl('AxeHandle', .019, handle_len, 'work_oak', (0, 0, 0), n=8, r2=.016)
    hnd.location = (hx - .04, 0, hz)
    hnd.rotation_euler = (0, -(math.pi / 2 - elev), 0)  # cylinder +Z rotated toward -X, rising at elev
    # gloves: glove A folded over the handle near its end (fold line along the handle, palm one side,
    # fingers hanging on the other); glove B tucked over the stump rim
    t = handle_len * .74
    gx = hx - .04 - t * math.cos(elev); gz = hz + t * math.sin(elev) + .019
    M = Matrix.Translation((gx, 0, gz)) @ Matrix.Rotation(elev, 4, 'Y') @ Matrix.Rotation(math.pi / 2, 4, 'Z')
    pts = [(-.075, -.12), (-.05, -.035), (-.022, .0), (.0, .011), (.022, .0), (.05, -.04), (.062, -.10)]
    a = slab_path('GloveA', pts, .095, .02, 'glove')
    a.matrix_world = M
    cuffA = slab_path('GloveA_Cuff', [(-.075, -.115), (-.09, -.17)], .10, .024, 'indigo')
    cuffA.matrix_world = M
    for i in range(4):
        f = cyl('GloveA_Finger%d' % i, .011, .065, 'glove', (0, 0, 0), n=6, r2=.009)
        f.matrix_world = M @ Matrix.Translation((.063, -.033 + .022 * i, -.095)) @ Matrix.Rotation(math.pi, 4, 'Y')
    # glove B over the rim on the front side: palm on the top edge, fingers hanging down the bark
    r_rim = .232
    phi = 1.75
    ptsB = [(-.10, .0), (-.03, .0), (-.005, -.008), (.012, -.035), (.018, -.13)]
    b = slab_path('GloveB', ptsB, .10, .022, 'glove')
    place(b, (r_rim * math.cos(phi), r_rim * math.sin(phi), H + .011), (0, 0, phi))
    cuffB = slab_path('GloveB_Cuff', [(-.15, .0), (-.095, .0)], .105, .026, 'indigo')
    cuffB.parent = b
    for i in range(4):
        f = cyl('GloveB_Finger%d' % i, .011, .06, 'glove', (0, 0, 0), n=6, r2=.009)
        f.parent = b
        f.location = (.02, -.034 + .022 * i, -.125)
        f.rotation_euler = (0, math.pi, 0)
    # two split billets leaning on the stump's far side
    for i, (a_, lean) in enumerate(((-.45, .35), (.25, .28))):
        bm = bmesh.new()
        L = .34
        tri = [(0, 0), (.13, 0), (.0, .11)]
        vs0 = [bm.verts.new((x, y, 0)) for x, y in tri]
        vs1 = [bm.verts.new((x, y, L)) for x, y in tri]
        bm.faces.new(list(reversed(vs0)))
        bm.faces.new(vs1)
        for j in range(3):
            bm.faces.new((vs0[j], vs0[(j + 1) % 3], vs1[(j + 1) % 3], vs1[j]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        keys = []
        o = obj_from_bm('Billet_%d' % i, bm, ['endgrain', 'endgrain', 'endgrain', 'bark', 'endgrain'])
        rr = .33
        place(o, (rr * math.cos(a_), rr * math.sin(a_), 0), (0, -lean, a_ + math.pi))
    # turn the whole group a little so the handle points along the veranda
    bpy.context.view_layer.update()
    for o in bpy.context.scene.objects:
        if o.parent is None:
            o.matrix_world = Matrix.Rotation(yaw, 4, 'Z') @ o.matrix_world


# --------------------------------------------------------------------------------------------------- 4 STOREK
def build_suribachi():
    # 8-sun suribachi (~24 cm), footed; dark glaze outside, unglazed ochre inside with comb grooves.
    # The bowl is the read: wide open mouth, combed inside facing up at the player's eye; the pestle is short and
    # thick and leans on the rim so it does not read as a spoon handle.
    outer = [(0, .058), (.013, .058), (.015, .066), (.05, .1), (.085, .118), (.092, .12)]
    lathe('Suribachi_Out', outer, 20, ['glaze'] * 5 + ['glaze'], cap_top=False)
    inner = [(.092, .12), (.092, .111), (.08, .101), (.045, .068), (.024, .045)]
    lathe('Suribachi_In', inner, 20, ['glaze', 'clay', 'clay', 'clay', 'clay'], cap_bottom=False)
    for i in range(20):
        a = math.tau * i / 20
        rmid = .074
        o = box('Comb', (.056, .005, .003), 'comb', (rmid * math.cos(a), rmid * math.sin(a), .064))
        o.rotation_euler = Euler((0, -math.atan2(.056, .056), a), 'XYZ')
    # pestle: foot in the bowl bottom, resting on the far rim, sticking out over it
    p = cyl('Surikogi', .019, .24, 'hinoki', (0, 0, 0), n=8, r2=.015)
    p.location = (.045, .0, .03)
    p.rotation_euler = (0, -math.radians(66), 0)


BUILDS = [
    ('MikanTeaTray', build_mikan_tray, 2400),
    ('DryingSieve', build_drying_sieve, 4000),
    ('StumpAxeGloves', build_stump, 2000),
    ('SuribachiOnLid', build_suribachi, 1200),
]

only = sys.argv[sys.argv.index('--') + 2:] if len(sys.argv) > sys.argv.index('--') + 2 else None
report = {}
for key, builder, budget in BUILDS:
    if only and key not in only:
        continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    builder()
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action='SELECT')
    for o in bpy.context.scene.objects:
        if o.parent:
            mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw
    bpy.context.view_layer.objects.active = next(iter(bpy.context.scene.objects))
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.object.join()
    o = bpy.context.object; m = o.data; tag = 'SM_C6Regray_' + key
    o.name = m.name = tag
    bm = bmesh.new(); bm.from_mesh(m)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bm.to_mesh(m); bm.free()
    lo = [min(v.co[i] for v in m.vertices) for i in range(3)]
    hi = [max(v.co[i] for v in m.vertices) for i in range(3)]
    for p in m.polygons:
        p.use_smooth = False
    if not m.uv_layers:
        m.uv_layers.new(name='UV0')
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=1.1, island_margin=.003)
    bpy.ops.object.mode_set(mode='OBJECT')
    m.update(); m.calc_loop_triangles()
    slots = {s.name: HEX[s.name.removeprefix(PREFIX)] for s in m.materials}
    tris = len(m.loop_triangles)
    assert tris <= budget, (key, tris, budget)
    report[key] = dict(tris=tris, budget=budget, min_m=[round(x, 3) for x in lo], max_m=[round(x, 3) for x in hi], slots=slots)
    bpy.context.scene.unit_settings.system = 'METRIC'
    bpy.ops.wm.save_as_mainfile(filepath=str(out / (tag + '.blend')), compress=True)
    bpy.ops.export_scene.fbx(filepath=str(out / (tag + '.fbx')), use_selection=True, axis_forward='-Z', axis_up='Y',
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
                             use_triangles=True, mesh_smooth_type='FACE', add_leaf_bones=False, path_mode='STRIP',
                             embed_textures=False, bake_anim=False)
    print('[regray]', key, report[key])
(out / 'ProxyReport.json').write_text(json.dumps(report, indent=2) + '\n')
