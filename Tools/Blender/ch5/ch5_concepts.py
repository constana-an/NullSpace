"""Chapter 5 CONCEPT renders: BOULLEE MONUMENT (Cycles; concept stage only, not the Unity pipeline).

Shot 1  great dome hall: coffered, star-pierced dome on a ring of columns, concentric stone tiers stepping down to a
        polished floor, one sun shaft from the oculus, a portal bay with a Signal Red reconfigurable door (connected,
        glowing membrane) and a navy fixed door (sealed slab) at human scale.
Shot 2  daily connective space: coffered barrel-vault gallery, free colonnade on the sun side, pilastered wall with
        doors on the other, raking low sun through tall windows.
Shot 3  the whole monument from high above: sphere cenotaph, domed hall, stepped pyramid, cylinder library and twin
        towers, linked by long vaulted colonnades, in a vast pale plain.

Headless:  Blender -b --factory-startup -P Tools/Blender/ch5/ch5_concepts.py -- <1|2|3> <out.png> [--preview]
Coordinates: x east, y north, z up, metres.
"""
import math
import os
import random
import sys

import bmesh

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import concept_common as cc  # noqa: E402
from concept_common import box, cyl, flat, hexc, text  # noqa: E402
import bpy  # noqa: E402
from mathutils import Euler, Vector  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
SHOT, OUT = (int(argv[0]), argv[1]) if len(argv) >= 2 and argv[0].isdigit() and int(argv[0]) <= 3 else (0, "")
cc.PREVIEW = "--preview" in argv
OPEN = 2.2
RED = "#C8322B"
NAVY = "#1F2A3C"
FONT = "/System/Library/Fonts/Supplemental/Times New Roman.ttf"
rng = random.Random(5)


# ------------------------------------------------------------------------------------------------ materials

def stone(name, color, rough=0.85, joints=None, mottle=0.06, mortar="#A39A8A"):
    """Pale limestone: low-frequency mottling, optional flush ashlar joints (box-projected brick texture)."""
    m, nt, b = cc.principled(name)
    b.inputs["Roughness"].default_value = rough
    coord = nt.nodes.new("ShaderNodeTexCoord")
    noise = nt.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 0.18
    noise.inputs["Detail"].default_value = 2.5
    nt.links.new(coord.outputs["Object"], noise.inputs["Vector"])
    ramp = nt.nodes.new("ShaderNodeMix"); ramp.data_type = "RGBA"
    c0 = Vector(hexc(color)[:3])
    ramp.inputs[6].default_value = (*(c0 * (1 - mottle)), 1)
    ramp.inputs[7].default_value = (*(c0 * (1 + mottle * 0.6)), 1)
    nt.links.new(noise.outputs["Fac"], ramp.inputs["Factor"])
    base = ramp.outputs[2]
    if joints:
        sep = nt.nodes.new("ShaderNodeSeparateXYZ")
        nt.links.new(coord.outputs["Object"], sep.inputs[0])
        geo = nt.nodes.new("ShaderNodeNewGeometry")
        nsep = nt.nodes.new("ShaderNodeSeparateXYZ")
        nt.links.new(geo.outputs["Normal"], nsep.inputs[0])
        absx = nt.nodes.new("ShaderNodeMath"); absx.operation = "ABSOLUTE"
        nt.links.new(nsep.outputs[0], absx.inputs[0])
        gt = nt.nodes.new("ShaderNodeMath"); gt.operation = "GREATER_THAN"; gt.inputs[1].default_value = 0.5
        nt.links.new(absx.outputs[0], gt.inputs[0])
        mixu = nt.nodes.new("ShaderNodeMix"); mixu.data_type = "FLOAT"
        nt.links.new(gt.outputs[0], mixu.inputs["Factor"])
        nt.links.new(sep.outputs[0], mixu.inputs[2])
        nt.links.new(sep.outputs[1], mixu.inputs[3])
        absz = nt.nodes.new("ShaderNodeMath"); absz.operation = "ABSOLUTE"
        nt.links.new(nsep.outputs[2], absz.inputs[0])
        gz = nt.nodes.new("ShaderNodeMath"); gz.operation = "GREATER_THAN"; gz.inputs[1].default_value = 0.5
        nt.links.new(absz.outputs[0], gz.inputs[0])
        mixv = nt.nodes.new("ShaderNodeMix"); mixv.data_type = "FLOAT"
        nt.links.new(gz.outputs[0], mixv.inputs["Factor"])
        nt.links.new(sep.outputs[2], mixv.inputs[2])
        nt.links.new(sep.outputs[1], mixv.inputs[3])
        comb = nt.nodes.new("ShaderNodeCombineXYZ")
        nt.links.new(mixu.outputs[0], comb.inputs[0])
        nt.links.new(mixv.outputs[0], comb.inputs[1])
        br = nt.nodes.new("ShaderNodeTexBrick")
        br.offset = 0.5
        br.inputs["Scale"].default_value = 1.0
        br.inputs["Mortar Size"].default_value = 0.01
        br.inputs["Brick Width"].default_value = joints[0]
        br.inputs["Row Height"].default_value = joints[1]
        br.inputs["Mortar"].default_value = hexc(mortar)
        nt.links.new(base, br.inputs["Color1"])
        nt.links.new(base, br.inputs["Color2"])
        nt.links.new(comb.outputs[0], br.inputs["Vector"])
        base = br.outputs["Color"]
    nt.links.new(base, b.inputs["Base Color"])
    return m


def floor_mat(name, color, line="#8E8473", ring=None, grid=None, rough=0.35):
    """Polished floor, a shade darker and glossier than the walls: concentric rings (ring = pitch, m) or a square
    grid of large slabs (grid = pitch, m), with dark inlay lines. Reads as floor at a glance."""
    m, nt, b = cc.principled(name)
    b.inputs["Roughness"].default_value = rough
    coord = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(coord.outputs["Object"], sep.inputs[0])

    def stripes(value_socket, pitch, width):
        d = nt.nodes.new("ShaderNodeMath"); d.operation = "DIVIDE"; d.inputs[1].default_value = pitch
        nt.links.new(value_socket, d.inputs[0])
        f = nt.nodes.new("ShaderNodeMath"); f.operation = "PINGPONG"; f.inputs[1].default_value = 0.5
        nt.links.new(d.outputs[0], f.inputs[0])
        lt = nt.nodes.new("ShaderNodeMath"); lt.operation = "LESS_THAN"; lt.inputs[1].default_value = width / pitch
        nt.links.new(f.outputs[0], lt.inputs[0])
        return lt.outputs[0]

    if ring:
        vl = nt.nodes.new("ShaderNodeVectorMath"); vl.operation = "LENGTH"
        cxy = nt.nodes.new("ShaderNodeCombineXYZ")
        nt.links.new(sep.outputs[0], cxy.inputs[0])
        nt.links.new(sep.outputs[1], cxy.inputs[1])
        nt.links.new(cxy.outputs[0], vl.inputs[0])
        mask = stripes(vl.outputs["Value"], ring, 0.04)
    else:
        a = stripes(sep.outputs[0], grid, 0.02)
        bb = stripes(sep.outputs[1], grid, 0.02)
        mx = nt.nodes.new("ShaderNodeMath"); mx.operation = "MAXIMUM"
        nt.links.new(a, mx.inputs[0]); nt.links.new(bb, mx.inputs[1])
        mask = mx.outputs[0]
    noise = nt.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 0.6
    nt.links.new(coord.outputs["Object"], noise.inputs["Vector"])
    base = nt.nodes.new("ShaderNodeMix"); base.data_type = "RGBA"
    c0 = Vector(hexc(color)[:3])
    base.inputs[6].default_value = (*(c0 * 0.93), 1)
    base.inputs[7].default_value = (*(c0 * 1.04), 1)
    nt.links.new(noise.outputs["Fac"], base.inputs["Factor"])
    mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = "RGBA"
    nt.links.new(mask, mix.inputs["Factor"])
    nt.links.new(base.outputs[2], mix.inputs[6])
    mix.inputs[7].default_value = hexc(line)
    nt.links.new(mix.outputs[2], b.inputs["Base Color"])
    return m


def haze_mat(density, color="#FFF4E4", aniso=0.45):
    m = bpy.data.materials.new("haze")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.remove(nt.nodes["Principled BSDF"])
    v = nt.nodes.new("ShaderNodeVolumeScatter")
    v.inputs["Density"].default_value = density
    v.inputs["Color"].default_value = hexc(color)
    v.inputs["Anisotropy"].default_value = aniso
    nt.links.new(v.outputs[0], nt.nodes["Material Output"].inputs["Volume"])
    return m


# ------------------------------------------------------------------------------------------------ geometry

def mesh_object(name, bm, mats, smooth=False):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    if smooth:
        for p in me.polygons:
            p.use_smooth = True
    ob = cc.link(bpy.data.objects.new(name, me))
    for m in mats:
        ob.data.materials.append(m)
    return ob


def lathe(name, prof, mat, loc=(0, 0, 0), steps=192):
    """Closed (r, z) profile spun around the vertical axis -> a solid ring."""
    bm = bmesh.new()
    vs = [bm.verts.new((r, 0.0, z)) for r, z in prof]
    edges = [bm.edges.new((vs[i], vs[(i + 1) % len(vs)])) for i in range(len(vs))]
    bmesh.ops.spin(bm, geom=vs + edges, cent=(0, 0, 0), axis=(0, 0, 1), angle=math.radians(360), steps=steps,
                   use_merge=True)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = mesh_object(name, bm, [mat])
    ob.location = loc
    return ob


def cut(ob, cutter):
    cutter.hide_render = True
    cutter.hide_viewport = True
    mod = ob.modifiers.new("cut", "BOOLEAN")
    mod.operation = "DIFFERENCE"
    mod.object = cutter
    mod.solver = "EXACT"


def coffered(name, grid, out_dir, mats, depth, frac1=0.14, frac2=0.12, plain_rows=(), star_prob=0.0, star_size=0.12):
    """grid[j][i] = Vector (rows j, columns i; columns already closed if the caller repeats the first column).
    Every cell becomes a two-step coffer recessed `depth` along out_dir(p). Rows in plain_rows stay flat.
    Some coffers get a tiny star face (material 1) at their centre: Boullee's pierced vault."""
    bm = bmesh.new()
    vrows = [[bm.verts.new(p) for p in row] for row in grid]
    cells = []
    for j in range(len(vrows) - 1):
        for i in range(len(vrows[j]) - 1):
            f = bm.faces.new((vrows[j][i], vrows[j][i + 1], vrows[j + 1][i + 1], vrows[j + 1][i]))
            cells.append((j, f))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    stars = []
    for j, f in cells:
        if j in plain_rows or not f.is_valid:
            continue
        size = min(e.calc_length() for e in f.edges)
        for frac in (frac1, frac2):
            bmesh.ops.inset_individual(bm, faces=[f], thickness=size * frac, depth=0)
            for v in f.verts:
                v.co += out_dir(v.co) * depth / 2
        if rng.random() < star_prob:
            bmesh.ops.inset_individual(bm, faces=[f], thickness=0.005, depth=0)
            c = f.calc_center_median()
            for v in f.verts:
                v.co = c + (v.co - c).normalized() * star_size
            f.material_index = 1
            stars.append(f)
    return mesh_object(name, bm, mats)


def column(name, at, h, r, mat, cap_mat=None):
    x, y, z = at
    cyl(f"{name}_shaft", (x, y, z + h / 2), r, h, mat, verts=28)
    box(f"{name}_base", (x, y, z + 0.15), (2.5 * r, 2.5 * r, 0.3), cap_mat or mat)
    box(f"{name}_cap", (x, y, z + h - 0.15), (2.5 * r, 2.5 * r, 0.3), cap_mat or mat)


def figure(name, at, mat, h=1.75, yaw=0.0):
    x, y, z = at
    cyl(f"{name}_b", (x, y, z + h * 0.4), 0.21, h * 0.78, mat, verts=12)
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.12, location=(x, y, z + h * 0.9), segments=12, ring_count=8)
    bpy.context.active_object.data.materials.append(mat)


def door(prefix, center, normal_axis, facing, kind, label, wall_t, mats, font):
    """2.2 m square door in a wall. center = sill centre on the wall's room face; normal_axis 'x' or 'y';
    facing = +1/-1 direction from the wall into the room. kind: 'membrane' or 'sealed'. Frame colour from mats."""
    fw = 0.22
    frame, film, slab, disc, dot, plate, letters = mats
    cx, cy, cz = center
    def at(u, n, z):  # u along wall, n into room
        return (cx + u, cy + n * facing, cz + z) if normal_axis == "y" else (cx + n * facing, cy + u, cz + z)
    def sz(su, sn, s_z):
        return (su, sn, s_z) if normal_axis == "y" else (sn, su, s_z)
    for s in (-1, 1):
        box(f"{prefix}_jamb{s}", at(s * (OPEN / 2 + fw / 2), -wall_t / 2 + 0.03, (OPEN + fw) / 2), sz(fw, wall_t + 0.06, OPEN + fw), frame)
    box(f"{prefix}_head", at(0, -wall_t / 2 + 0.03, OPEN + fw / 2), sz(OPEN + 2 * fw, wall_t + 0.06, fw), frame)
    rx = (math.pi / 2, 0, 0) if normal_axis == "y" else (math.pi / 2, 0, -math.pi / 2)
    if facing > 0:
        rx = (math.pi / 2, 0, math.pi) if normal_axis == "y" else (math.pi / 2, 0, math.pi / 2)
    if kind == "membrane":
        box(f"{prefix}_film", at(0, -wall_t / 2, OPEN / 2), sz(OPEN, 0.01, OPEN), film)
    else:
        box(f"{prefix}_slab", at(0, -wall_t * 0.4, OPEN / 2), sz(OPEN, 0.06, OPEN), slab)
        cyl(f"{prefix}_disc", at(0, -wall_t * 0.4 + 0.035, OPEN / 2), 0.62, 0.02, disc, rot=rx, verts=96)
        cyl(f"{prefix}_dot", at(0, -wall_t * 0.4 + 0.045, OPEN / 2), 0.09, 0.02, dot, rot=rx, verts=48)
    z = OPEN + 0.5
    box(f"{prefix}_plate", at(0, 0.02, z), sz(0.8, 0.04, 0.34), plate)
    text(f"{prefix}_label", label, at(0, 0.045, z - 0.005), 0.25, letters, rot=rx, font=font)


def common_mats():
    font = bpy.data.fonts.load(FONT) if os.path.exists(FONT) else None
    red = flat("red", RED, rough=0.5, emit=RED, strength=0.35)
    navy = flat("navy", NAVY, rough=0.5)
    film = flat("film", "#FFF6E2", emit="#FFF3DA", strength=10.0)
    slab = stone("slab", "#BDB4A3", rough=0.8)
    disc = flat("disc", "#A69C8A", rough=0.7)
    dot_red = flat("dot_red", RED, emit="#FF4A3A", strength=2.0)
    dot_navy = flat("dot_navy", NAVY, rough=0.5)
    plate = flat("plate", "#24221F", rough=0.5)
    letters = flat("letters", "#F4EEE2", rough=0.4, emit="#FFF6E6", strength=1.5)
    return font, dict(red=(red, film, slab, disc, dot_red, plate, letters),
                      navy=(navy, film, slab, disc, dot_navy, plate, letters))


def sun_toward(travel, strength, color, angle=0.5):
    d = Vector(travel).normalized()
    elev = math.degrees(math.asin(-d.z))
    azim = math.degrees(math.atan2(-d.x, d.y))
    s = cc.sun(elev, azim, strength, color)
    s.data.angle = math.radians(angle)
    return s


def sky(strength, elev, rot, kind="MULTIPLE_SCATTERING", tint=None, horizon=None):
    w = bpy.context.scene.world
    w.use_nodes = True
    nt = w.node_tree
    s = nt.nodes.new("ShaderNodeTexSky")
    for attr, val in (("sky_type", kind), ("sun_elevation", math.radians(elev)), ("sun_rotation", math.radians(rot)),
                      ("sun_disc", False), ("air_density", 1.0), ("aerosol_density", 2.0)):
        try:
            setattr(s, attr, val)
        except Exception:
            pass
    bg = nt.nodes["Background"]
    if horizon:
        tc = nt.nodes.new("ShaderNodeTexCoord")
        sp = nt.nodes.new("ShaderNodeSeparateXYZ")
        nt.links.new(tc.outputs["Generated"], sp.inputs[0])
        mr = nt.nodes.new("ShaderNodeMapRange")
        mr.inputs["From Min"].default_value, mr.inputs["From Max"].default_value = 0.0, 0.10
        mr.inputs["To Min"].default_value, mr.inputs["To Max"].default_value = 1.0, 0.0
        nt.links.new(sp.outputs[2], mr.inputs["Value"])
        hm = nt.nodes.new("ShaderNodeMix"); hm.data_type = "RGBA"
        nt.links.new(mr.outputs[0], hm.inputs["Factor"])
        nt.links.new(s.outputs["Color"], hm.inputs[6])
        hs = nt.nodes.new("ShaderNodeHueSaturation")
        hs.inputs["Saturation"].default_value = 0.25
        hs.inputs["Value"].default_value = 1.15
        nt.links.new(s.outputs["Color"], hs.inputs["Color"])
        tintm = nt.nodes.new("ShaderNodeMix"); tintm.data_type = "RGBA"; tintm.blend_type = "MULTIPLY"
        tintm.inputs["Factor"].default_value = 1.0
        nt.links.new(hs.outputs["Color"], tintm.inputs[6])
        tintm.inputs[7].default_value = hexc(horizon)
        nt.links.new(tintm.outputs[2], hm.inputs[7])
        nt.links.new(hm.outputs[2], bg.inputs["Color"])
    elif tint:
        mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = "RGBA"; mx.blend_type = "MULTIPLY"
        mx.inputs["Factor"].default_value = 1.0
        nt.links.new(s.outputs["Color"], mx.inputs[6])
        mx.inputs[7].default_value = hexc(tint)
        nt.links.new(mx.outputs[2], bg.inputs["Color"])
    else:
        nt.links.new(s.outputs["Color"], bg.inputs["Color"])
    bg.inputs["Strength"].default_value = strength


def area(name, loc, rot, energy, size, color="#F2E6D2", receivers=None, shape="DISK", size_y=None):
    l = bpy.data.lights.new(name, "AREA")
    l.energy, l.shape, l.size = energy, shape, size
    if size_y:
        l.size_y = size_y
    l.color = hexc(color)[:3]
    ob = cc.link(bpy.data.objects.new(name, l))
    ob.location, ob.rotation_euler = loc, Euler(rot)
    if receivers is not None:
        rc = bpy.data.collections.new(f"{name}_rx")
        for o in receivers:
            rc.objects.link(o)
        ob.light_linking.receiver_collection = rc
    ob.visible_camera = False
    return ob


# ================================================================================================ shot 1: dome hall

def shot_dome_hall(night=False):
    font, dm = common_mats()
    wall = stone("wall", "#D9D1C1", joints=(1.8, 0.9))
    tier = stone("tier", "#D6CEBE", joints=(2.4, 1.0))
    dome_m = stone("dome", "#4A463F" if night else "#CFC7B6", rough=0.9, mottle=0.05)
    star = flat("star", "#EEF2FF", emit="#EAF0FF", strength=300.0 if night else 120.0)
    floor = floor_mat("floor", "#BFB3A0", ring=1.6)
    col_m = stone("col", "#DCD4C4", rough=0.8)
    dark = flat("fig", "#1E1C1A", rough=0.9)

    RF, H0, NT, RISE, TREAD = 10.0, 4.0, 10, 1.0, 1.2
    RT = RF + NT * TREAD                     # top tier radius (22)
    ZT = H0 + NT * RISE                      # top tier level (14)
    RD, ZD = 24.0, 24.5                      # dome radius, springing
    # bowl: plinth riser + tiers (riser up, tread out) + drum wall, one solid lathe
    prof = [(RF, -1.0)]
    r, z = RF, 0.0
    prof.append((r, H0)); z = H0
    for k in range(NT):
        prof.append((r + TREAD, z)); r += TREAD
        prof.append((r, z + RISE)); z += RISE
    ZT = z
    prof += [(RD + 1.0, z), (RD + 1.0, ZD), (RD + 2.0, ZD), (RD + 2.0, -1.0)]
    bowl = lathe("bowl", prof, tier)
    bowl.data.materials.append(wall)
    # portal bay in the north plinth (flat-backed recess 10 x 3 m, 4 m high)
    cutter = box("bay_cut", (0, 10.0, 2.0 - 0.5), (10.0, 4.0, 5.0), wall)
    cut(bowl, cutter)
    back_y = 11.2
    from concept_common import wall_with_holes
    wall_with_holes("bay_back", "y", back_y, (-5.2, 5.2), (0, H0 + 0.01),
                    [(-2.6 - OPEN / 2, -2.6 + OPEN / 2, 0, OPEN), (2.6 - OPEN / 2, 2.6 + OPEN / 2, 0, OPEN)], wall)
    box("bay_floor", (0, 10.0, -0.02), (10.2, 3.2, 0.04), floor)
    # behind the doors: a closed dark passage so nothing leaks
    box("bay_void", (0, back_y + 1.6, 1.5), (10.0, 0.2, 5.0), flat("void", "#151413"))
    door("dR", (-2.6, back_y, 0), "y", -1, "membrane", "H-1", 0.25, dm["red"], font)
    door("dF", (2.6, back_y, 0), "y", -1, "sealed", "H-2", 0.25, dm["navy"], font)
    # lintel inscription band over the bay
    box("bay_band", (0, 8.0 - 0.02, H0 - 0.35), (10.0, 0.04, 0.3), flat("band", "#2A2825", rough=0.6))

    # floor disc with a central sensor ring (Signal Red, flush)
    cyl("floor", (0, 0, -0.1), RF + 0.05, 0.2, floor, verts=192)
    cyl("sensor", (0, 0, 0.004), 0.5, 0.01, flat("sens", "#3A3733", rough=0.35), verts=64)
    cyl("sensor_ring", (0, 0, 0.0095), 0.36, 0.004, flat("sring", RED, emit="#FF4A3A", strength=4.0), verts=64)

    # peristyle on the top tier, entablature ring, dome
    ncol = 40
    for i in range(ncol):
        a = 2 * math.pi * (i + 0.5) / ncol
        column(f"col{i}", ((RT + 0.9) * math.cos(a), (RT + 0.9) * math.sin(a), ZT), ZD - 1.6 - ZT, 0.55, col_m)
    lathe("entab", [(RT - 0.3, ZD - 1.6), (RD + 1.5, ZD - 1.6), (RD + 1.5, ZD + 0.2), (RD, ZD + 0.2), (RD, ZD - 0.4),
                    (RT - 0.3, ZD - 0.4)], wall)
    lathe("entab_band", [(RT - 0.32, ZD - 1.35), (RT - 0.25, ZD - 1.35), (RT - 0.25, ZD - 1.0), (RT - 0.32, ZD - 1.0)],
          flat("band2", "#2A2825", rough=0.6))
    # coffered dome (inside surface), square-ish coffers shrinking upward; plain band, then the oculus
    C = Vector((0, 0, ZD + 0.2))
    n = 40
    phis, phi = [], 0.0
    while phi < math.radians(72):
        phis.append(phi)
        phi += 2 * math.pi * math.cos(phi) / n * 1.05
    plain_from = len(phis)
    phis += [math.radians(78), math.radians(84)]
    grid = [[C + RD * Vector((math.cos(p) * math.cos(2 * math.pi * i / n), math.cos(p) * math.sin(2 * math.pi * i / n),
                              math.sin(p))) for i in range(n + 1)] for p in phis]
    coffered("dome", grid, lambda v: (v - C).normalized(), [dome_m, star], depth=0.9,
             plain_rows=tuple(range(plain_from - 1, len(phis))), star_prob=0.5 if night else 0.33, star_size=0.1 if night else 0.14)
    # outer shell over the dome so the sun only enters by the oculus
    oc_r = RD * math.cos(math.radians(84))
    arc = [math.radians(a) for a in range(0, 84, 2)] + [math.radians(84)]
    sprof = [((RD + 1.0) * math.cos(t), C.z + (RD + 1.0) * math.sin(t)) for t in arc]
    sprof += [((RD + 2.2) * math.cos(t), C.z + (RD + 2.2) * math.sin(t)) for t in reversed(arc)]
    sprof = [(max(r, oc_r + 0.01), z) for r, z in sprof]
    lathe("shell", sprof, dome_m, steps=96)
    lathe("oculus_lip", [(oc_r, C.z + RD * math.sin(math.radians(84)) - 0.2), (oc_r + 0.7, C.z + RD * math.sin(math.radians(84)) - 0.2),
                         (oc_r + 0.7, C.z + RD + 2.5), (oc_r, C.z + RD + 2.5)], wall)

    # people for scale
    figure("fig0", (1.6, 4.6, 0), dark)
    figure("fig1", (-9.0 - 4 * TREAD, 8.5, H0 + 4 * RISE), dark)

    # haze filling the hall
    hz = cyl("haze", (0, 0, (C.z + RD) / 2), RD - 0.2, C.z + RD, haze_mat(0.006 if night else 0.008), verts=64)
    hz.visible_shadow = False

    # light: one sun through the oculus; sky; bounce from the sunlit floor onto the dome; low cool fill
    sun_toward((-0.050, 0.180, -1.0) if night else (-0.041, 0.150, -1.0), 22.0, "#FFF0D8", angle=0.3 if night else 0.4)
    sky(0.2 if night else 0.35, 55, 200)
    area("bounce", (0, 2, 6), (0, 0, 0), 260 if night else 2200, 16, "#F2E2C8",
         receivers=[o for o in bpy.data.objects if o.name in ("dome", "entab", "entab_band") or o.name.startswith("col")])
    area("fill", (0, -4, 3), (math.radians(80), 0, 0), 900, 14, "#D7DDE6",
         receivers=[o for o in bpy.data.objects if o.name.startswith(("bowl", "bay", "dR", "dF", "floor", "fig"))])
    sc = bpy.context.scene
    cc.camera((-1.8, -3.8, 1.6), (0.6, 10.0, 7.8), lens=13)
    return sc


# ================================================================================================ shot 2: gallery

def shot_gallery():
    font, dm = common_mats()
    wall = stone("wall", "#DAD2C2", joints=(1.6, 0.8))
    vault = stone("vault", "#D2CAB9", rough=0.9, mottle=0.04)
    col_m = stone("col", "#DED6C6", rough=0.8)
    floor = floor_mat("floor", "#BBAF9C", grid=2.0)
    band = flat("band", "#2A2825", rough=0.6)
    dark = flat("fig", "#1E1C1A", rough=0.9)

    L0, L1 = -6.0, 62.0
    HW, ZS, BAY = 4.6, 8.0, 4.0
    length = L1 - L0
    box("floor", (-2.3, (L0 + L1) / 2, -0.1), (14.0, length, 0.2), floor)
    # sun side: free columns, entablature, aisle with flat roof and tall windows
    for k in range(int(length / BAY) + 1):
        y = L0 + 2.0 + k * BAY
        if y > L1 - 1:
            break
        column(f"c{k}", (-HW, y, 0), ZS - 0.9, 0.5, col_m)
    box("entab_L", (-HW, (L0 + L1) / 2, ZS - 0.45), (1.4, length, 0.9), wall)
    box("entab_Lb", (-HW + 0.71, (L0 + L1) / 2, ZS - 0.6), (0.02, length, 0.22), band)
    box("aisle_roof", (-HW - 2.4, (L0 + L1) / 2, ZS + 0.2), (5.4, length, 0.4), wall)
    holes = []
    for k in range(int(length / BAY)):
        yc = L0 + 4.0 + k * BAY
        holes.append((yc - 1.0, yc + 1.0, 0.9, 6.6))
    from concept_common import wall_with_holes
    wall_with_holes("aisle_wall", "x", -HW - 4.6, (L0, L1), (0, ZS), holes, wall, outward=-1)
    # outside the windows: bright pale ground so the openings glow
    box("outside", (-40, (L0 + L1) / 2, -0.15), (60, length + 40, 0.1), stone("ground", "#E2D8C4", rough=0.95))
    # wall side: pilasters, doors, entablature
    wy = []
    for k in range(int(length / BAY) + 1):
        y = L0 + 2.0 + k * BAY
        if y > L1 - 1:
            break
        wy.append(y)
        box(f"pil{k}", (HW - 0.15, y, (ZS - 0.9) / 2), (0.3, 1.0, ZS - 0.9), col_m)
    doors = [(10.0, "red", "membrane", "G-2"), (26.0, "navy", "sealed", "G-3")]
    wall_with_holes("wall_E", "x", HW, (L0, L1), (0, ZS),
                    [(yc - OPEN / 2, yc + OPEN / 2, 0, OPEN) for yc, *_ in doors], wall, outward=1)
    for yc, kind_c, kind, label in doors:
        door(f"d{label}", (HW, yc, 0), "x", -1, kind, label, 0.25, dm[kind_c], font)
        box(f"void{label}", (HW + 1.5, yc, 1.5), (0.2, 3.0, 3.0), flat(f"v{label}", "#151413"))
    box("entab_R", (HW - 0.3, (L0 + L1) / 2, ZS - 0.45), (0.9, length, 0.9), wall)
    box("entab_Rb", (HW - 0.76, (L0 + L1) / 2, ZS - 0.6), (0.02, length, 0.22), band)
    # coffered barrel vault (half cylinder, axis y)
    nth = 10
    ys = [L0 + i * BAY / 3 for i in range(int(length / (BAY / 3)) + 1)]
    grid = [[Vector((HW * math.cos(math.pi * i / nth), y, ZS + HW * math.sin(math.pi * i / nth))) for i in range(nth + 1)]
            for y in ys]
    coffered("vault", grid, lambda v: Vector((v.x, 0, v.z - ZS)).normalized(), [vault, vault], depth=0.5, frac1=0.13,
             frac2=0.12)
    lathe_cover = box("vault_cover", (0, (L0 + L1) / 2, ZS + HW / 2 + 0.6), (2 * HW + 1.6, length, HW + 1.4), wall)
    lathe_cover.hide_render = False
    cyl_cut = cyl("vault_cut", (0, (L0 + L1) / 2, ZS), HW - 0.05, length + 2, wall, rot=(math.pi / 2, 0, 0), verts=96)
    cut(lathe_cover, cyl_cut)
    # end wall: door + a great round window (Boullee's motif)
    end_holes = [(-OPEN / 2, OPEN / 2, 0, OPEN)]
    wall_with_holes("wall_N", "y", L1, (-HW, HW), (0, ZS), end_holes, wall, outward=1)
    door("dEnd", (0, L1, 0), "y", -1, "membrane", "G-1", 0.25, dm["navy"], font)
    lun = cyl("lunette", (0, L1 + 0.12, ZS), HW, 0.25, wall, rot=(math.pi / 2, 0, 0), verts=96)
    win = cyl("lun_cut", (0, L1 + 0.12, ZS + 1.4), 1.6, 1.0, wall, rot=(math.pi / 2, 0, 0), verts=64)
    cut(lun, win)
    box("lun_glow", (0, L1 + 0.6, ZS + 1.4), (3.6, 0.05, 3.6), flat("lglow", "#FFF4E0", emit="#FFF1DA", strength=6.0))
    box("start_wall", (0, L0 - 0.12, ZS / 2 + 2), (2 * HW + 10, 0.25, ZS + 6), wall)
    figure("fig0", (-1.2, 26.0, 0), dark)
    figure("fig1", (0.6, 44.0, 0), dark)
    hz = box("haze", (-2.3, (L0 + L1) / 2, (ZS + HW) / 2), (13.8, length, ZS + HW), haze_mat(0.006))
    hz.visible_shadow = False
    sun_toward((0.85, 0.32, -0.40), 9.0, "#FFE9C8", angle=0.5)
    sky(0.45, 24, 250)
    area("bounce", (0, 24, 1.0), (0, 0, 0), 2500, 8, "#F3E3C8", shape="RECTANGLE", size_y=50,
         receivers=[o for o in bpy.data.objects if o.name in ("vault",) or o.name.startswith("entab")])
    sc = bpy.context.scene
    cc.camera((0.6, -3.0, 1.6), (-0.2, 40.0, 5.0), lens=19)
    return sc


# ================================================================================================ shot 3: aerial

def gallery_block(name, a, b, width, height, mat, col_m, spacing=6.0):
    """Long vaulted colonnade between points a and b (axis-aligned): box body + half-cylinder roof + columns."""
    a, b = Vector((*a, 0)), Vector((*b, 0))
    mid, d = (a + b) / 2, b - a
    length = d.length
    along_x = abs(d.x) > abs(d.y)
    core_w = width * 0.62
    sz = (length, core_w, height) if along_x else (core_w, length, height)
    box(f"{name}_core", (mid.x, mid.y, height / 2), sz, mat)
    rot = (0, math.pi / 2, 0) if along_x else (math.pi / 2, 0, 0)
    cyl(f"{name}_roof", (mid.x, mid.y, height), core_w / 2, length, mat, rot=rot, verts=48)
    sz = (length, width, 1.2) if along_x else (width, length, 1.2)
    box(f"{name}_entab", (mid.x, mid.y, height * 0.78), sz, mat)
    box(f"{name}_plinth", (mid.x, mid.y, 0.6), (length, width + 2, 1.2) if along_x else (width + 2, length, 1.2), mat)
    n = int(length / spacing)
    for k in range(n + 1):
        t = k / n
        p = a + d * t
        for s in (-1, 1):
            off = Vector((0, s * width / 2, 0)) if along_x else Vector((s * width / 2, 0, 0))
            q = p + off
            cyl(f"{name}_c{k}_{s}", (q.x, q.y, height * 0.39), 0.9, height * 0.78, col_m, verts=12)


def stepped(name, at, base, steps, h, mat, top_ratio=0.25):
    x, y = at
    for k in range(steps):
        s = base * (1 - (1 - top_ratio) * k / steps)
        box(f"{name}_{k}", (x, y, h * k + h / 2), (s, s, h), mat)


def shot_aerial():
    lime = stone("lime", "#DCD3C2", rough=0.85, mottle=0.08)
    lime2 = stone("lime2", "#D2C8B5", rough=0.85, mottle=0.08)
    col_m = stone("colA", "#E2DACB", rough=0.8)
    ground = stone("ground", "#A69676", rough=1.0, mottle=0.2)
    water = flat("water", "#2C3A44", rough=0.04)
    tree = flat("cypress", "#3C4636", rough=0.9)
    dark = flat("oculus_dark", "#191817", rough=0.9)
    red = flat("redA", RED, rough=0.5, emit=RED, strength=0.6)

    box("ground", (0, 0, -0.5), (400000, 400000, 1.0), ground)
    # paved forecourt / precinct around the axis
    pave = floor_mat("pave", "#BFAF92", line="#A8987C", grid=20.0, rough=0.9)
    for nm, c, sz in (("pN", (0, 170, 0.05), (60, 340, 0.1)), ("pS", (0, -190, 0.05), (70, 300, 0.1)),
                      ("pE", (150, 0, 0.05), (300, 60, 0.1)), ("pW", (-140, 0, 0.05), (280, 60, 0.1)),
                      ("pL", (-260, 0, 0.05), (60, 240, 0.1))):
        box(nm, c, sz, pave)
    cyl("pC", (0, 0, 0.05), 70, 0.1, pave, verts=96)
    cyl("pCeno", (0, 340, 0.05), 125, 0.1, pave, verts=128)
    box("pPyr", (300, 0, 0.05), (200, 200, 0.1), pave)
    cyl("pLib", (-260, 0, 0.05), 80, 0.1, pave, verts=96)
    # avenues of cypresses along the southern axis
    for k in range(24):
        for sx in (-30, 30):
            bpy.ops.mesh.primitive_cone_add(radius1=2.2, radius2=0.2, depth=14, location=(sx, -60 - k * 10.5, 7), vertices=10)
            bpy.context.active_object.data.materials.append(tree)
    # great dome hall (shot 1) at the centre
    lathe("hall_base", [(0, 0), (46, 0), (46, 4), (42, 4), (42, 8), (38, 8), (38, 10), (0, 10)], lime2)
    cyl("hall_drum", (0, 0, 10 + 14), 28, 28, lime, verts=128)
    for i in range(48):
        a = 2 * math.pi * i / 48
        cyl(f"hall_c{i}", (32 * math.cos(a), 32 * math.sin(a), 10 + 11), 1.1, 22, col_m, verts=12)
    lathe("hall_entab", [(26, 32), (34, 32), (34, 35), (26, 35)], lime)
    bpy.ops.mesh.primitive_uv_sphere_add(radius=28, location=(0, 0, 35), segments=96, ring_count=48)
    dome = bpy.context.active_object
    dome.data.materials.append(lime)
    cut(dome, box("dome_low", (0, 0, 35 - 30), (80, 80, 60), lime))
    cut(dome, cyl("hall_oc", (0, 0, 63), 5.5, 10, lime, verts=48))
    cyl("hall_oc_in", (0, 0, 58), 5.4, 0.2, dark, verts=48)
    # sphere cenotaph to the north, ringed by cypresses
    SY = 340
    lathe("ceno_base", [(0, 0), (100, 0), (100, 7), (88, 7), (88, 14), (76, 14), (76, 21), (0, 21)], lime2, loc=(0, SY, 0))
    bpy.ops.mesh.primitive_uv_sphere_add(radius=62, location=(0, SY, 21 + 44), segments=128, ring_count=64)
    s = bpy.context.active_object
    s.data.materials.append(lime)
    for p in s.data.polygons:
        p.use_smooth = True
    for k in range(64):
        a = 2 * math.pi * k / 64
        for rr in (106, 114):
            x, y = rr * math.cos(a + (0.05 if rr > 110 else 0)), SY + rr * math.sin(a + (0.05 if rr > 110 else 0))
            bpy.ops.mesh.primitive_cone_add(radius1=2.4, radius2=0.2, depth=16, location=(x, y, 8), vertices=10)
            bpy.context.active_object.data.materials.append(tree)
    # stepped pyramid to the east
    stepped("pyr", (300, 0), 160, 10, 7.0, lime2, top_ratio=0.18)
    box("pyr_top", (300, 0, 74), (24, 24, 8), lime)
    # cylinder library + twin towers to the west
    cyl("lib", (-260, 0, 20), 60, 40, lime, verts=128)
    lathe("lib_cornice", [(55, 40), (63, 40), (63, 44), (55, 44)], lime2, loc=(-260, 0, 0))
    cyl("lib_court", (-260, 0, 44.05), 54.5, 0.1, stone("court", "#B9AE9A"), verts=96)
    for s_ in (-1, 1):
        cyl(f"tower{s_}", (-260, s_ * 100, 45), 13, 90, lime2, verts=64)
        cyl(f"tower_cap{s_}", (-260, s_ * 100, 91), 14.5, 2.5, lime, verts=64)
    # galleries linking them (the chapter's daily corridors)
    gallery_block("gN", (0, 50), (0, SY - 102), 22, 18, lime, col_m)
    gallery_block("gE", (48, 0), (218, 0), 22, 18, lime, col_m)
    gallery_block("gW", (-48, 0), (-198, 0), 22, 18, lime, col_m)
    gallery_block("gT", (-260, -60), (-260, -86), 16, 14, lime, col_m, spacing=5)
    gallery_block("gT2", (-260, 60), (-260, 86), 16, 14, lime, col_m, spacing=5)
    # triumphal gate to the south, reflecting pool on the axis
    gate = box("gate", (0, -330, 26), (90, 26, 52), lime2)
    cut(gate, cyl("gate_arch", (0, -330, 22), 14, 40, lime, rot=(math.pi / 2, 0, 0), verts=64))
    cut(gate, box("gate_arch2", (0, -330, 11), (28, 40, 22), lime))
    box("gate_attic", (0, -330, 54), (94, 28, 4), lime)
    box("pool", (0, -170, 0.12), (36, 230, 0.05), water)
    box("pool_rim", (0, -170, 0.06), (42, 236, 0.1), lime)
    # a single red accent: the reconfigurable gate of the hall (tiny at this scale, but it should read)
    box("red_gate", (0, -46.2, 3), (8, 0.6, 6), red)
    # far low hills for depth
    for k, (x, y, rx, ry, h) in enumerate(((-4000, 7000, 3500, 1200, 260), (2500, 9000, 4000, 1500, 380),
                                           (7000, 5000, 2500, 1500, 220), (-8000, 3000, 3000, 2000, 300))):
        bpy.ops.mesh.primitive_uv_sphere_add(radius=1, location=(x, y, 0), segments=48, ring_count=24)
        hl = bpy.context.active_object
        hl.scale = (rx, ry, h)
        hl.data.materials.append(ground)
    # aerial haze
    hz = box("haze", (0, 0, 2500), (60000, 60000, 5000), haze_mat(float(os.environ.get("HAZE", "0.00009")), "#F4EEE6", 0.6))
    hz.visible_shadow = False
    sun_toward((0.80, 0.46, -0.15), 16.0, "#FFCF98", angle=0.6)
    sky(0.22, 8.5, 210, horizon="#FFF0DC")
    sc = bpy.context.scene
    cc.camera((520, -620, 130), (-20, 70, 10), lens=31)
    sc.camera.data.clip_end = 6000
    return sc


def main():
    sc = cc.reset()
    sc.view_settings.look = "AgX - High Contrast" if SHOT != 3 else "AgX - Medium High Contrast"
    sc.cycles.volume_step_rate = 2.0 if SHOT != 3 else 4.0
    sc.cycles.max_bounces = 6
    sc.cycles.samples = 24 if cc.PREVIEW else 112
    {1: shot_dome_hall, 2: shot_gallery, 3: shot_aerial}[SHOT]()
    if os.environ.get("CAM"):
        x, y, z, tx, ty, tz, lens = map(float, os.environ["CAM"].split(","))
        cc.camera((x, y, z), (tx, ty, tz), lens=lens)
    exp = os.environ.get("EXPOSURE", "-0.5" if SHOT == 3 else "")
    if exp:
        sc.view_settings.exposure = float(exp)
    sc.render.filepath = OUT
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__" and SHOT:
    main()
