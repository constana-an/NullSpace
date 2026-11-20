"""Chapter 5 CONCEPT renders, round 2 (Boullee monument): five more spaces so the range of the style can be judged.

4  dome hall v2, night-sky dome (closer to ch5_B_1): dark coffered dome, crisp star holes, the oculus in frame,
   the sun shaft on the floor in front of the portal, camera standing on the tiers.
5  inside the Newton cenotaph sphere: vast hollow star-pierced sphere, sarcophagus on a stepped dais, a door.
6  library / basilica: coffered barrel vault with a crown skylight slot, stepped terraces on both sides,
   red-framed door on a terrace.
7  threshold / exterior approach at ground level at dusk: huge plain facade, deep portal, colonnades, figures.
8  transition: a narrow stair between massive walls (sky slit above) descending into a dim pier hall with a light slot.

Headless:  Blender -b --factory-startup -P Tools/Blender/ch5/ch5_more.py -- <4..8> <out.png> [--preview]
Env: CAM=x,y,z,tx,ty,tz,lens (camera override), EXPOSURE.
Reuses the helpers of ch5_concepts.py (same folder).
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ch5_concepts as B  # noqa: E402  (also puts Tools/Blender on sys.path, sets cc.PREVIEW)
import concept_common as cc  # noqa: E402
from concept_common import box, cyl, flat, hexc, wall_with_holes  # noqa: E402
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
SHOT, OUT = int(argv[0]), argv[1]
cc.PREVIEW = "--preview" in argv
OPEN = B.OPEN
RED = B.RED


def shelf_mat(name, color, pitch=0.5):
    """Stone whose vertical faces carry thin dark horizontal grooves (reads as shelving / courses); treads plain."""
    m, nt, b = cc.principled(name)
    b.inputs["Roughness"].default_value = 0.85
    coord = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(coord.outputs["Object"], sep.inputs[0])
    d = nt.nodes.new("ShaderNodeMath"); d.operation = "DIVIDE"; d.inputs[1].default_value = pitch
    nt.links.new(sep.outputs[2], d.inputs[0])
    f = nt.nodes.new("ShaderNodeMath"); f.operation = "FRACT"
    nt.links.new(d.outputs[0], f.inputs[0])
    lt = nt.nodes.new("ShaderNodeMath"); lt.operation = "LESS_THAN"; lt.inputs[1].default_value = 0.06
    nt.links.new(f.outputs[0], lt.inputs[0])
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    ns = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(geo.outputs["Normal"], ns.inputs[0])
    ab = nt.nodes.new("ShaderNodeMath"); ab.operation = "ABSOLUTE"
    nt.links.new(ns.outputs[2], ab.inputs[0])
    vert = nt.nodes.new("ShaderNodeMath"); vert.operation = "LESS_THAN"; vert.inputs[1].default_value = 0.5
    nt.links.new(ab.outputs[0], vert.inputs[0])
    mk = nt.nodes.new("ShaderNodeMath"); mk.operation = "MULTIPLY"
    nt.links.new(lt.outputs[0], mk.inputs[0]); nt.links.new(vert.outputs[0], mk.inputs[1])
    noise = nt.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 0.18
    noise.inputs["Detail"].default_value = 2.5
    nt.links.new(coord.outputs["Object"], noise.inputs["Vector"])
    base = nt.nodes.new("ShaderNodeMix"); base.data_type = "RGBA"
    c0 = Vector(hexc(color)[:3])
    base.inputs[6].default_value = (*(c0 * 0.94), 1)
    base.inputs[7].default_value = (*(c0 * 1.03), 1)
    nt.links.new(noise.outputs["Fac"], base.inputs["Factor"])
    mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = "RGBA"
    nt.links.new(mk.outputs[0], mix.inputs["Factor"])
    nt.links.new(base.outputs[2], mix.inputs[6])
    mix.inputs[7].default_value = hexc("#6E665A")
    nt.links.new(mix.outputs[2], b.inputs["Base Color"])
    return m


def ground_mat(name, color):
    """Packed sand / gravel: colour mottling at two scales and a pebble bump."""
    m, nt, b = cc.principled(name)
    b.inputs["Roughness"].default_value = 0.95
    coord = nt.nodes.new("ShaderNodeTexCoord")
    n1 = nt.nodes.new("ShaderNodeTexNoise"); n1.inputs["Scale"].default_value = 0.02; n1.inputs["Detail"].default_value = 4
    n2 = nt.nodes.new("ShaderNodeTexNoise"); n2.inputs["Scale"].default_value = 0.6; n2.inputs["Detail"].default_value = 6
    for n in (n1, n2):
        nt.links.new(coord.outputs["Object"], n.inputs["Vector"])
    c0 = Vector(hexc(color)[:3])
    m1 = nt.nodes.new("ShaderNodeMix"); m1.data_type = "RGBA"
    m1.inputs[6].default_value = (*(c0 * 0.8), 1)
    m1.inputs[7].default_value = (*(c0 * 1.15), 1)
    nt.links.new(n1.outputs["Fac"], m1.inputs["Factor"])
    m2 = nt.nodes.new("ShaderNodeMix"); m2.data_type = "RGBA"; m2.blend_type = "MULTIPLY"
    m2.inputs["Factor"].default_value = 0.35
    nt.links.new(m1.outputs[2], m2.inputs[6])
    nt.links.new(n2.outputs["Color"], m2.inputs[7])
    nt.links.new(m2.outputs[2], b.inputs["Base Color"])
    vor = nt.nodes.new("ShaderNodeTexVoronoi"); vor.inputs["Scale"].default_value = 9.0
    nt.links.new(coord.outputs["Object"], vor.inputs["Vector"])
    bump = nt.nodes.new("ShaderNodeBump"); bump.inputs["Strength"].default_value = 0.8
    nt.links.new(vor.outputs["Distance"], bump.inputs["Height"])
    nt.links.new(bump.outputs["Normal"], b.inputs["Normal"])
    return m


def solid_box(name, x0, x1, y0, y1, z0, z1, mat):
    return box(name, ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, y1 - y0, z1 - z0), mat)


def door_hole(ob, axis, at, depth):
    """Boolean a 2.2 m opening (+ frame) through a solid at sill centre `at`, wall normal along `axis`."""
    x, y, z = at
    w, h = OPEN + 0.44, OPEN + 0.22
    size = (depth, w, h) if axis == "x" else (w, depth, h)
    B.cut(ob, box(f"{ob.name}_hole", (x, y, z + h / 2), size, flat("cutter", "#000000")))


# ================================================================================================ 4 dome hall v2

def shot4():
    B.shot_dome_hall(night=True)
    cc.camera((0.6, -17.8, 11.6), (0.4, -8.4, 15.1), lens=9.0)


# ================================================================================================ 5 cenotaph sphere

def sphere_shell_mat(zmin, hole_scale=1 / 5.0, hole_r=0.07, emit=60.0, aperture=None, ap_r=1.6):
    m = bpy.data.materials.new("sphere")
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = hexc("#4C4841")
    b.inputs["Roughness"].default_value = 0.9
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    vor = nt.nodes.new("ShaderNodeTexVoronoi")
    vor.inputs["Scale"].default_value = hole_scale
    vor.inputs["Randomness"].default_value = 0.9
    nt.links.new(geo.outputs["Position"], vor.inputs["Vector"])
    lt = nt.nodes.new("ShaderNodeMath"); lt.operation = "LESS_THAN"; lt.inputs[1].default_value = hole_r
    nt.links.new(vor.outputs["Distance"], lt.inputs[0])
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(geo.outputs["Position"], sep.inputs[0])
    hi = nt.nodes.new("ShaderNodeMath"); hi.operation = "GREATER_THAN"; hi.inputs[1].default_value = zmin
    nt.links.new(sep.outputs[2], hi.inputs[0])
    holes = nt.nodes.new("ShaderNodeMath"); holes.operation = "MULTIPLY"
    nt.links.new(lt.outputs[0], holes.inputs[0]); nt.links.new(hi.outputs[0], holes.inputs[1])
    # star holes: daylight seen through the stone = points of light (emission; no light transport, low noise)
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = hexc("#EAF0FF")
    em.inputs["Strength"].default_value = emit
    mix = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(holes.outputs[0], mix.inputs["Fac"])
    nt.links.new(b.outputs[0], mix.inputs[1]); nt.links.new(em.outputs[0], mix.inputs[2])
    last = mix
    if aperture is not None:  # the one designed opening: truly open, the sun comes through
        dist = nt.nodes.new("ShaderNodeVectorMath"); dist.operation = "DISTANCE"
        dist.inputs[1].default_value = tuple(aperture)
        nt.links.new(geo.outputs["Position"], dist.inputs[0])
        lt2 = nt.nodes.new("ShaderNodeMath"); lt2.operation = "LESS_THAN"; lt2.inputs[1].default_value = ap_r
        nt.links.new(dist.outputs["Value"], lt2.inputs[0])
        tr = nt.nodes.new("ShaderNodeBsdfTransparent")
        mix2 = nt.nodes.new("ShaderNodeMixShader")
        nt.links.new(lt2.outputs[0], mix2.inputs["Fac"])
        nt.links.new(mix.outputs[0], mix2.inputs[1]); nt.links.new(tr.outputs[0], mix2.inputs[2])
        last = mix2
    out = nt.nodes["Material Output"]
    nt.links.new(last.outputs[0], out.inputs["Surface"])
    vol = nt.nodes.new("ShaderNodeVolumeScatter")
    vol.inputs["Density"].default_value = 0.006
    vol.inputs["Anisotropy"].default_value = 0.5
    nt.links.new(vol.outputs[0], out.inputs["Volume"])
    return m


def shot5():
    font, dm = B.common_mats()
    R, CZ = 45.0, 27.0
    RF = math.sqrt(R * R - CZ * CZ)        # floor radius (36)
    bpy.ops.mesh.primitive_uv_sphere_add(radius=R, location=(0, 0, CZ), segments=256, ring_count=128)
    s = bpy.context.active_object
    s.name = "sphere"
    for p in s.data.polygons:
        p.use_smooth = True
    sun_d = Vector((0.22, 0.30, -1.0)).normalized()
    o, dd = Vector((0, 0, 2.3)), -sun_d
    oc = o - Vector((0, 0, CZ))
    bq = oc.dot(dd)
    t = -bq + math.sqrt(bq * bq - (oc.dot(oc) - R * R))
    s.data.materials.append(sphere_shell_mat(zmin=14.0, hole_scale=1 / 4.0, hole_r=0.085, emit=90.0, aperture=o + dd * t))
    floor = B.floor_mat("floor", "#8F877A", line="#5E574D", ring=3.0, rough=0.3)
    cyl("floor", (0, 0, -0.1), RF + 1.0, 0.2, floor, verts=192)
    wall = B.stone("wall", "#BEB5A4", joints=(1.8, 0.9))
    ring = B.lathe("ring", [(RF - 1.4, -0.2), (RF + 1.5, -0.2), (RF + 1.5, 5.0), (RF - 1.4, 5.0)], wall)
    B.lathe("ring_cap", [(RF - 1.6, 5.0), (RF + 1.5, 5.0), (RF + 1.5, 5.4), (RF - 1.6, 5.4)], flat("cap", "#2A2825", rough=0.6))
    yd = math.sqrt((RF - 1.4) ** 2 - 1.5 ** 2)
    door_hole(ring, "y", (0, yd + 1.0, 0), 4.0)
    box("void", (0, yd + 3.2, 1.5), (4, 0.2, 4), flat("void", "#151413"))
    B.door("dN", (0, yd, 0), "y", -1, "membrane", "C-1", 1.6, dm["navy"], font)
    # dais + sarcophagus
    dais = B.stone("dais", "#C9C0AE", joints=(1.4, 0.5))
    for k, (r, h) in enumerate(((7.0, 0.5), (5.2, 1.0), (3.6, 1.5))):
        cyl(f"dais{k}", (0, 0, h / 2), r, h, dais, verts=128)
    box("sarc", (0, 0, 1.5 + 0.55), (1.3, 2.8, 1.1), B.stone("sarc", "#9D9483", rough=0.6), bevel=0.04)
    box("sarc_lid", (0, 0, 1.5 + 1.15), (1.5, 3.0, 0.14), B.stone("lid", "#A89F8D", rough=0.6))
    dark = flat("fig", "#1E1C1A", rough=0.9)
    B.figure("fig0", (1.6, yd - 2.5, 0), dark)
    B.figure("fig1", (-4.5, -4.0, 0), dark)
    B.sun_toward((0.22, 0.30, -1.0), 45.0, "#FFF2DC", angle=0.4)
    # light thrown back up off the floor: grades the shell from dusk-blue (low) to black (crown)
    B.area("upbounce", (0, 0, 1.0), (0, 0, 0), 14000, 50, "#9FB0C8", receivers=[s])
    B.sky(1.2, 60, 200)
    B.area("fill", (0, 0, 12), (0, 0, 0), 1400, 40, "#C9D2E0",
           receivers=[o for o in bpy.data.objects if o.name.startswith(("floor", "ring", "dais", "sarc", "dN", "fig"))])
    cc.camera((-15, -10, 1.6), (-1, 30, 19), lens=12)


# ================================================================================================ 6 library

def shot6():
    font, dm = B.common_mats()
    L = 100.0
    NAVE, TD, TH, NTR = 7.0, 2.5, 3.0, 4
    ZT = TH * NTR                      # 12
    XW = NAVE + TD * NTR               # 17
    ZS, RV = 19.0, 17.6                # vault springing, radius
    wall = B.stone("wall", "#D8D0C0", joints=(1.8, 0.9))
    shelf = shelf_mat("shelf", "#D3CBBA")
    vault = B.stone("vault", "#D0C8B7", rough=0.9, mottle=0.04)
    col_m = B.stone("col", "#DED6C6", rough=0.8)
    floor = B.floor_mat("floor", "#B6AA96", grid=2.5)
    band = flat("band", "#2A2825", rough=0.6)
    box("floor", (0, L / 2, -0.1), (2 * NAVE + 0.2, L, 0.2), floor)
    tiers = {}
    for s in (-1, 1):
        for k in range(NTR):
            x0 = NAVE + TD * k
            ob = solid_box(f"tier{s}_{k}", *sorted((s * x0, s * (XW + 1.0))), 0, L, 0, TH * (k + 1), shelf)
            tiers[(s, k)] = ob
            # parapet at the front edge of the tread below this riser (k >= 1) and of the floor edge? only treads
            if k >= 1:
                xp = s * (NAVE + TD * (k - 1) + 0.15)
                box(f"par{s}_{k}", (xp, L / 2, TH * k + 0.5), (0.3, L, 1.0), wall)
        xp = s * (NAVE + TD * (NTR - 1) + 0.15)
        box(f"par{s}_top", (xp, L / 2, ZT + 0.5), (0.3, L, 1.0), wall)
        # colonnade on the top terrace, wall and entablature behind
        for j in range(26):
            B.column(f"c{s}_{j}", (s * (XW - 0.6), 2.0 + j * 4.0, ZT), ZS - 1.2 - ZT, 0.45, col_m)
        solid_box(f"backwall{s}", *sorted((s * (XW + 0.2), s * (XW + 1.0))), 0, L, ZT, ZS, wall)
        solid_box(f"entab{s}", *sorted((s * (XW - 1.4), s * (XW + 1.0))), 0, L, ZS - 1.2, ZS, wall)
        box(f"entab_b{s}", (s * (XW - 1.41), L / 2, ZS - 0.8), (0.02, L, 0.25), band)
    # red door in the riser of tier 1, on the left, reached along tread 0
    yd = 22.0
    door_hole(tiers[(-1, 1)], "x", (-(NAVE + TD) - 0.7, yd, TH), 1.6)
    box("void", (-(NAVE + TD) - 2.0, yd, TH + 1.5), (0.2, 3.5, 3.5), flat("void", "#151413"))
    B.door("dR", (-(NAVE + TD), yd, TH), "x", 1, "membrane", "L-3", 1.4, dm["red"], font)
    # coffered barrel vault, open along the crown (skylight slot)
    gap = 0.075
    nth = 10
    nrow = 34
    ys = [L * i / nrow for i in range(nrow + 1)]
    for side, (t0, t1) in (("E", (0.0, math.pi / 2 - gap)), ("W", (math.pi / 2 + gap, math.pi))):
        grid = [[Vector((RV * math.cos(t0 + (t1 - t0) * i / nth), y, ZS + RV * math.sin(t0 + (t1 - t0) * i / nth)))
                 for i in range(nth + 1)] for y in ys]
        B.coffered(f"vault{side}", grid, lambda v: Vector((v.x, 0, v.z - ZS)).normalized(), [vault, vault], depth=1.2,
                   frac1=0.12, frac2=0.12)
    cover = box("cover", (0, L / 2, ZS + RV / 2 + 1.0), (2 * RV + 3, L, RV + 2.0), wall)
    B.cut(cover, cyl("cover_cut", (0, L / 2, ZS), RV - 0.02, L + 2, wall, rot=(math.pi / 2, 0, 0), verts=128))
    B.cut(cover, box("slot_cut", (0, L / 2, ZS + RV), (2 * RV * math.sin(gap) - 0.05, L + 2, 8), wall))
    # end walls: far one with a great opening onto bright air; near one closed
    wall_with_holes("endN", "y", L, (-XW - 1, XW + 1), (0, ZS + RV + 1), [(-5, 5, 0, 15)], wall, outward=1)
    box("endN_glow", (0, L + 3, 8), (12, 0.1, 18), flat("glow", "#FFF3E0", emit="#FFF0DA", strength=5.0))
    box("endS", (0, -0.15, (ZS + RV) / 2), (2 * XW + 3, 0.3, ZS + RV + 2), wall)
    dark = flat("fig", "#1E1C1A", rough=0.9)
    B.figure("fig0", (-(NAVE + 1.0), 26.0, TH), dark)
    B.figure("fig1", (1.0, 30.0, 0), dark)
    B.figure("fig2", (XW - 2.5, 40.0, ZT), dark)
    hz = box("haze", (0, L / 2, (ZS + RV) / 2), (2 * XW, L - 0.4, ZS + RV), B.haze_mat(0.006))
    hz.visible_shadow = False
    B.sun_toward((0.30, 0.12, -1.0), 16.0, "#FFF0D8", angle=0.4)
    B.sky(0.4, 70, 200)
    B.area("bounce", (10, 50, 6.0), (0, math.radians(-35), 0), 4000, 6, "#F3E3C8", shape="RECTANGLE", size_y=90,
           receivers=[o for o in bpy.data.objects if o.name.startswith(("vault", "entab", "c-", "c1"))])
    B.area("fill", (0, 4, 8), (math.radians(80), 0, 0), 1400, 20, "#D7DDE6",
           receivers=[o for o in bpy.data.objects if o.name.startswith(("tier", "par", "dR", "floor", "fig"))])
    cc.camera((10.6, 2.0, 7.6), (-5.0, 50.0, 8.0), lens=17)


# ================================================================================================ 7 threshold, dusk

def dusk_world(strength=0.5):
    w = bpy.context.scene.world
    w.use_nodes = True
    nt = w.node_tree
    sky = nt.nodes.new("ShaderNodeTexSky")
    for attr, val in (("sky_type", "MULTIPLE_SCATTERING"), ("sun_elevation", math.radians(4.0)),
                      ("sun_rotation", math.radians(float(os.environ.get("SUNROT", "90")))), ("sun_disc", False), ("aerosol_density", 3.0)):
        try:
            setattr(sky, attr, val)
        except Exception:
            pass
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (1.6, 1.6, 9.0)
    nt.links.new(tc.outputs["Generated"], mp.inputs["Vector"])
    nz = nt.nodes.new("ShaderNodeTexNoise")
    nz.inputs["Scale"].default_value = 2.2
    nz.inputs["Detail"].default_value = 7.0
    nz.inputs["Roughness"].default_value = 0.62
    nt.links.new(mp.outputs["Vector"], nz.inputs["Vector"])
    cr = nt.nodes.new("ShaderNodeMapRange")
    cr.inputs["From Min"].default_value, cr.inputs["From Max"].default_value = 0.40, 0.62
    nt.links.new(nz.outputs["Fac"], cr.inputs["Value"])
    # clouds only in a band above the horizon
    sp = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["Generated"], sp.inputs[0])
    band = nt.nodes.new("ShaderNodeMapRange")
    band.interpolation_type = "SMOOTHSTEP"
    band.inputs["From Min"].default_value, band.inputs["From Max"].default_value = 0.03, 0.12
    nt.links.new(sp.outputs[2], band.inputs["Value"])
    top = nt.nodes.new("ShaderNodeMapRange")
    top.interpolation_type = "SMOOTHSTEP"
    top.inputs["From Min"].default_value, top.inputs["From Max"].default_value = 0.45, 0.2
    nt.links.new(sp.outputs[2], top.inputs["Value"])
    m1 = nt.nodes.new("ShaderNodeMath"); m1.operation = "MULTIPLY"
    nt.links.new(cr.outputs[0], m1.inputs[0]); nt.links.new(band.outputs[0], m1.inputs[1])
    m2 = nt.nodes.new("ShaderNodeMath"); m2.operation = "MULTIPLY"
    nt.links.new(m1.outputs[0], m2.inputs[0]); nt.links.new(top.outputs[0], m2.inputs[1])
    # cloud colour: underlit salmon toward the sun side, violet-grey elsewhere
    sun_side = nt.nodes.new("ShaderNodeVectorMath"); sun_side.operation = "DOT_PRODUCT"
    nt.links.new(tc.outputs["Generated"], sun_side.inputs[0])
    d = Vector((0.99, -0.10, 0)).normalized()
    sun_side.inputs[1].default_value = tuple(d)
    sm = nt.nodes.new("ShaderNodeMapRange")
    sm.inputs["From Min"].default_value, sm.inputs["From Max"].default_value = -0.2, 1.0
    nt.links.new(sun_side.outputs["Value"], sm.inputs["Value"])
    cc_ = nt.nodes.new("ShaderNodeMix"); cc_.data_type = "RGBA"
    cc_.inputs[6].default_value = (0.20, 0.17, 0.24, 1)
    cc_.inputs[7].default_value = (1.6, 0.62, 0.36, 1)
    nt.links.new(sm.outputs[0], cc_.inputs["Factor"])
    # horizon glow
    hz = nt.nodes.new("ShaderNodeMapRange")
    hz.inputs["From Min"].default_value, hz.inputs["From Max"].default_value = 0.0, 0.08
    hz.inputs["To Min"].default_value, hz.inputs["To Max"].default_value = 1.0, 0.0
    nt.links.new(sp.outputs[2], hz.inputs["Value"])
    hm = nt.nodes.new("ShaderNodeMix"); hm.data_type = "RGBA"
    nt.links.new(hz.outputs[0], hm.inputs["Factor"])
    nt.links.new(sky.outputs["Color"], hm.inputs[6])
    hm.inputs[7].default_value = (1.3, 0.75, 0.5, 1)
    mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = "RGBA"
    nt.links.new(m2.outputs[0], mx.inputs["Factor"])
    nt.links.new(hm.outputs[2], mx.inputs[6])
    nt.links.new(cc_.outputs[2], mx.inputs[7])
    bg = nt.nodes["Background"]
    nt.links.new(mx.outputs[2], bg.inputs["Color"])
    bg.inputs["Strength"].default_value = strength


def shot7():
    font, dm = B.common_mats()
    wall = B.stone("wall", "#D6CCB8", joints=(3.2, 1.6), mortar="#ADA290")
    col_m = B.stone("col", "#DAD0BD", rough=0.8)
    dark = flat("fig", "#1E1C1A", rough=0.9)
    band = flat("band", "#3A3530", rough=0.7)
    G = -3.0                            # ground level; building platform at z = 0
    box("ground", (0, 0, G - 0.5), (6000, 6000, 1.0), ground_mat("ground", "#B29B78"))
    box("causeway", (0, -160, G + 0.03), (24, 290, 0.06), B.floor_mat("cause", "#B3A58C", line="#8D8170", grid=3.0, rough=0.8))
    # stepped plinth: 5 steps up to the platform
    for k in range(5):
        front = -12.0 - (4 - k) * 1.2
        solid_box(f"step{k}", -120 + k, 120 - k, front, 18, G, G + 0.6 * (k + 1), wall)
    # facade: plain wall 40 m, deep central portal, frieze band, cornice
    fac = solid_box("facade", -110, 110, 0, 18, 0, 40, wall)
    B.cut(fac, box("portal_cut", (0, 7.0, 15.5), (28, 14.2, 31), wall))
    box("portal_back", (0, 14.1, 15), (28, 0.2, 30), wall)
    box("portal_floor", (0, 7, 0.02), (28, 14, 0.04), B.floor_mat("pfl", "#B9AD98", grid=2.0, rough=0.5))
    box("frieze", (0, -0.03, 33.5), (220, 0.06, 1.2), band)
    box("cornice", (0, -0.8, 40.4), (224, 2.0, 0.8), wall)
    box("lintel_band", (0, -0.03, 30.6), (28.2, 0.06, 0.5), band)
    # the human-scale door at the back of the portal (Signal Red: the way in)
    wall_with_holes("pdoor_wall", "y", 13.6, (-3, 3), (0, 3.4), [(-OPEN / 2, OPEN / 2, 0, OPEN)], wall, outward=1)
    B.door("pd", (0, 13.6, 0), "y", -1, "membrane", "M-1", 0.25, dm["red"], font)
    # colonnades left and right of the portal, roofed back to the wall
    for s in (-1, 1):
        for j in range(12):
            x = s * (24 + j * 7.0)
            B.column(f"col{s}_{j}", (x, -6.0, 0), 22, 1.2, col_m)
        solid_box(f"cent{s}", *sorted((s * 20.0, s * 106.0)), -8.5, 0, 22, 25, wall)
        box(f"cband{s}", (s * 63, -8.53, 23.3), (86, 0.06, 0.7), band)
    # figures on the approach and steps (scale)
    for i, (x, y, z) in enumerate(((-6, -44, G), (-4.8, -45, G), (5, -30, G), (2, -15.5, -0.6), (-1, -2, 0), (0.5, 6, 0),
                                   (-44, -36, G), (-42.8, -37.5, G), (-30, -30, G))):
        B.figure(f"fig{i}", (x, y, z), dark)
    hz = box("haze", (0, 0, 1500), (3000, 3000, 3000), B.haze_mat(0.0002, "#F0DCC8", 0.6))
    hz.visible_shadow = False
    B.sun_toward((-0.99, 0.10, -0.07), 12.0, "#FF9E58", angle=0.8)
    dusk_world(0.35)
    cc.camera((-62, -48, G + 1.6), (40, 0, 21), lens=24)


# ================================================================================================ 8 stair -> hall

def shot8():
    font, dm = B.common_mats()
    wall = B.stone("wall", "#CFC6B5", joints=(1.6, 0.8))
    step_m = B.floor_mat("steps", "#C4B9A6", line="#9E9381", grid=50.0, rough=0.55)
    floor = B.floor_mat("floor", "#A79C89", line="#7D7465", grid=4.0, rough=0.3)
    pier_m = B.stone("pier", "#C9C0AE", joints=(2.0, 1.0))
    dark = flat("fig", "#1E1C1A", rough=0.9)
    W2 = 1.8
    # top landing, flight 1, landing, flight 2
    solid_box("top", -W2, W2, -8, 0, -14, 0, step_m)
    for i in range(16):
        solid_box(f"s1_{i}", -W2, W2, 0.5 * i, 0.5 * (i + 1), -14, -(i + 1) * 0.25, step_m)
    solid_box("land", -W2, W2, 8, 10.6, -14, -4, step_m)
    for i in range(16):
        solid_box(f"s2_{i}", -W2, W2, 10.6 + 0.5 * i, 10.6 + 0.5 * (i + 1), -14, -4 - (i + 1) * 0.25, step_m)
    YH = 18.6
    # massive corridor walls, open slit above
    left = solid_box("wallL", -6, -W2, -8, YH, -14, 10, wall)
    right = solid_box("wallR", W2, 6, -8, YH, -14, 10, wall)
    solid_box("roofL", -6, -0.25, -8, YH, 10, 11.5, wall)
    solid_box("roofR", 0.25, 6, -8, YH, 10, 11.5, wall)
    solid_box("back", -6, 6, -9, -8, -14, 11.5, wall)
    # red door on the landing, right wall

    # the hall: 48 x 52 m, 22 m high, piers, one light slot across the ceiling
    Z0, ZC, YE = -8.0, 14.0, 70.0
    solid_box("hfloor", -24, 24, YH, YE, -9, Z0, floor)
    solid_box("hfrontL", -24, -W2, YH - 1, YH, Z0, ZC, wall)
    solid_box("hfrontR", W2, 24, YH - 1, YH, Z0, ZC, wall)
    solid_box("hfrontT", -W2, W2, YH - 1, YH, 10, ZC, wall)
    solid_box("hwallE", 24, 25, YH - 1, YE, Z0, ZC + 1, wall)
    solid_box("hwallW", -25, -24, YH - 1, YE, Z0, ZC + 1, wall)
    wall_with_holes("hwallN", "y", YE, (-25, 25), (Z0, ZC + 1), [(-9, 9, 6.0, 12.0)], wall, outward=1)
    box("hwin_glow", (0, YE + 3, 9), (20, 0.1, 8), flat("hglow", "#FFF1DC", emit="#FFEED6", strength=1.5))
    YS = 40.0
    solid_box("ceilS", -25, 25, YH - 1, YS - 1.2, ZC, ZC + 1, wall)
    solid_box("ceilN", -25, 25, YS + 1.2, YE + 1, ZC, ZC + 1, wall)
    solid_box("ceilCap", -25, 25, YS - 1.3, YS + 1.3, ZC + 7.6, ZC + 8.0, wall)
    # a stone cube on the hall axis carrying the red door, facing the stair
    cube = solid_box("cube", -2.4, 2.4, 34.0, 38.8, Z0, Z0 + 4.0, pier_m)
    door_hole(cube, "y", (0, 34.8, Z0), 1.6)
    box("cvoid", (0, 36.2, Z0 + 1.5), (3.0, 0.2, 3.0), flat("void", "#151413"))
    B.door("dR", (0, 34.0, Z0), "y", -1, "membrane", "S-2", 1.6, dm["red"], font)
    for x in (-18, -6, 6, 18):
        for y in (28, 38, 52, 62):
            solid_box(f"pier{x}_{y}", x - 1, x + 1, y - 1, y + 1, Z0, ZC, pier_m)
    B.figure("fig0", (-9.0, 46.0, Z0), dark)
    B.figure("fig1", (3.4, 31.0, Z0), dark)
    hz = box("haze", (0, (YH + YE) / 2, (Z0 + ZC) / 2), (47.8, YE - YH - 0.2, ZC - Z0 - 0.1), B.haze_mat(0.005))
    hz.visible_shadow = False
    hz2 = box("haze2", (0, (YH - 8) / 2, 0), (2.7, YH + 8 - 1.2, 21), B.haze_mat(0.006))
    hz2.visible_shadow = False
    B.sun_toward((0.04, 0.25, -1.0), 20.0, "#FFF0D8", angle=0.35)
    # the hall's slot: a leaning blade of sunlight (fake: a narrow area light with a tight spread above the slot)
    blade = B.area("blade", (0, YS + 2.2, ZC + 4.0), (math.radians(-28), 0, 0), 22000, 46, "#FFF0D8", shape="RECTANGLE", size_y=2.2)
    blade.data.spread = math.radians(3)
    blade.visible_camera = False
    B.sky(0.6, 65, 200)
    B.area("fill", (0, 2, 9), (0, 0, 0), 90, 2, "#D7DDE6", shape="RECTANGLE", size_y=20,
           receivers=[o for o in bpy.data.objects if o.name.startswith(("wall", "s1", "s2", "land", "top", "dR", "fig1"))])
    cc.camera((-0.4, 8.4, -2.4), (0.2, 40.0, -6.5), lens=20)


def main():
    sc = cc.reset()
    sc.view_settings.look = "AgX - High Contrast"
    sc.cycles.volume_step_rate = 2.0
    sc.cycles.max_bounces = 6
    sc.cycles.samples = 24 if cc.PREVIEW else int(os.environ.get("SAMPLES", "128"))
    {4: shot4, 5: shot5, 6: shot6, 7: shot7, 8: shot8}[SHOT]()
    if os.environ.get("CAM"):
        x, y, z, tx, ty, tz, lens = map(float, os.environ["CAM"].split(","))
        cc.camera((x, y, z), (tx, ty, tz), lens=lens)
    exp = os.environ.get("EXPOSURE")
    if exp:
        sc.view_settings.exposure = float(exp)
    sc.render.filepath = OUT
    bpy.ops.render.render(write_still=True)


main()
