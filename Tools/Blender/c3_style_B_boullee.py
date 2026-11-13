"""Chapter 3 art direction CONCEPT round 3, style B: BOULLEE MONUMENT (Cenotaph for Newton).
Concept stage only (Cycles), not the Unity pipeline.

The game room (8 x 10 x 4 m, flat floor, two 2.2 m doors in the North wall) is the cella at the bottom of a hollow
stone sphere 120 m across. Concentric terraces step up from the room's parapet to the shell; the shell is pierced by
small holes, so daylight reads as stars inside and the sun drives parallel shafts through the hazy air; one designed
hole sends its shaft down into the room onto the floor light sensor. A colossal two-ring armillary hangs at the centre
(the dual-axis rotation metaphor). Tiny figures on the terraces give the scale. One pale stone, deep shadow, one
Signal Red accent (reconfigurable door frame, sensor ring).

Headless:  Blender -b --factory-startup -P Tools/Blender/c3_style_B_boullee.py -- <shot 1|2> <out.png> [--preview]
"""
import math
import os
import sys

import bmesh

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import concept_common as cc  # noqa: E402
from concept_common import box, cyl, flat, hexc, text, wall_with_holes  # noqa: E402
import bpy  # noqa: E402
from mathutils import Euler, Vector  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:]
SHOT, OUT = int(argv[0]), argv[1]
cc.PREVIEW = "--preview" in argv
W, D, H, OPEN, T = cc.W, cc.D, cc.H, cc.OPEN, cc.T
FONT = "/System/Library/Fonts/Supplemental/Times New Roman.ttf"

C = Vector((0.0, 5.0, 38.0))       # sphere centre (above the room)
R = 60.0
SENSOR = Vector((1.2, 6.6, 0.0))
SUN_D = Vector((0.36, -0.30, -1.0)).normalized()      # travel direction of sunlight
RED = "#C8322B"
STAR_EMIT = 60.0
HOLE_R = 1.2
COVE = 0.0
BOUNCE = 900
TIERS, TIER_H, TIER_D = 7, 4.0, 4.5
LAMP = 40000.0


def hole_point():
    """Where the ray from the sensor back toward the sun leaves the sphere."""
    o, d = SENSOR, -SUN_D
    oc = o - C
    b = oc.dot(d)
    c = oc.dot(oc) - R * R
    t = -b + math.sqrt(b * b - c)
    return o + d * t


def stone_mat(name, color, rough=0.85, joints=None):
    """Pale stone; optional ashlar joints (box-projected brick texture, very fine, flush)."""
    m, nt, b = cc.principled(name)
    b.inputs["Base Color"].default_value = hexc(color)
    b.inputs["Roughness"].default_value = rough
    if joints:
        coord = nt.nodes.new("ShaderNodeTexCoord")
        sep = nt.nodes.new("ShaderNodeSeparateXYZ")
        nt.links.new(coord.outputs["Object"], sep.inputs[0])
        geo = nt.nodes.new("ShaderNodeNewGeometry")
        nsep = nt.nodes.new("ShaderNodeSeparateXYZ")
        nt.links.new(geo.outputs["Normal"], nsep.inputs[0])
        # u = x on walls facing y, y on walls facing x; v = z (floors: u=x, v=y)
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
        br.inputs["Mortar Size"].default_value = 0.008
        br.inputs["Brick Width"].default_value = joints[0]
        br.inputs["Row Height"].default_value = joints[1]
        br.inputs["Color1"].default_value = hexc(color)
        br.inputs["Color2"].default_value = hexc(color)
        br.inputs["Mortar"].default_value = hexc("#9A9284")
        nt.links.new(comb.outputs[0], br.inputs["Vector"])
        nt.links.new(br.outputs["Color"], b.inputs["Base Color"])
    return m


def spin_profile(name, prof, mat, steps=160):
    """Lathe a closed (r, z) profile around the vertical axis through the room centre."""
    bm = bmesh.new()
    vs = [bm.verts.new((r, 0.0, z)) for r, z in prof]
    edges = [bm.edges.new((vs[i], vs[(i + 1) % len(vs)])) for i in range(len(vs))]
    bmesh.ops.spin(bm, geom=vs + edges, cent=(0, 0, 0), axis=(0, 0, 1), angle=math.radians(360), steps=steps,
                   use_merge=True)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = cc.link(bpy.data.objects.new(name, me))
    ob.data.materials.append(mat)
    ob.location = (0, 5.0, 0)
    return ob


def shell_material():
    """Sphere shell: pale stone, pierced by small round holes (transparent: daylight + sun pass), plus the designed
    hole over the sensor. Its volume is the hazy air of the whole monument."""
    m = bpy.data.materials.new("sphere")
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = hexc("#CFC6B4")
    b.inputs["Roughness"].default_value = 0.9
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    gsep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(geo.outputs["Position"], gsep.inputs[0])
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs["From Min"].default_value, mr.inputs["From Max"].default_value = 34.0, 80.0
    nt.links.new(gsep.outputs[2], mr.inputs["Value"])
    gmix = nt.nodes.new("ShaderNodeMix"); gmix.data_type = "RGBA"
    gmix.inputs[6].default_value = hexc("#D6CDBB")
    gmix.inputs[7].default_value = hexc("#25272E")
    nt.links.new(mr.outputs[0], gmix.inputs["Factor"])
    nt.links.new(gmix.outputs[2], b.inputs["Base Color"])
    vor = nt.nodes.new("ShaderNodeTexVoronoi")
    vor.inputs["Scale"].default_value = 1 / 4.5
    vor.inputs["Randomness"].default_value = 0.85
    nt.links.new(geo.outputs["Position"], vor.inputs["Vector"])
    lt = nt.nodes.new("ShaderNodeMath"); lt.operation = "LESS_THAN"; lt.inputs[1].default_value = 0.075
    nt.links.new(vor.outputs["Distance"], lt.inputs[0])
    # only above the terraces
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(geo.outputs["Position"], sep.inputs[0])
    hi = nt.nodes.new("ShaderNodeMath"); hi.operation = "GREATER_THAN"; hi.inputs[1].default_value = 30.0
    nt.links.new(sep.outputs[2], hi.inputs[0])
    holes = nt.nodes.new("ShaderNodeMath"); holes.operation = "MULTIPLY"
    nt.links.new(lt.outputs[0], holes.inputs[0])
    nt.links.new(hi.outputs[0], holes.inputs[1])
    # the designed hole
    dist = nt.nodes.new("ShaderNodeVectorMath"); dist.operation = "DISTANCE"
    dist.inputs[1].default_value = tuple(hole_point())
    nt.links.new(geo.outputs["Position"], dist.inputs[0])
    lt2 = nt.nodes.new("ShaderNodeMath"); lt2.operation = "LESS_THAN"; lt2.inputs[1].default_value = HOLE_R
    nt.links.new(dist.outputs["Value"], lt2.inputs[0])
    mx = nt.nodes.new("ShaderNodeMath"); mx.operation = "MAXIMUM"
    nt.links.new(holes.outputs[0], mx.inputs[0])
    nt.links.new(lt2.outputs[0], mx.inputs[1])
    # star holes glow (sky seen through 2 m of stone is a point of light); the designed hole is truly open
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = hexc("#EAF0FF")
    em.inputs["Strength"].default_value = STAR_EMIT
    mix0 = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(holes.outputs[0], mix0.inputs["Fac"])
    nt.links.new(b.outputs[0], mix0.inputs[1])
    nt.links.new(em.outputs[0], mix0.inputs[2])
    tr = nt.nodes.new("ShaderNodeBsdfTransparent")
    mix = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(lt2.outputs[0], mix.inputs["Fac"])
    nt.links.new(mix0.outputs[0], mix.inputs[1])
    nt.links.new(tr.outputs[0], mix.inputs[2])
    out = nt.nodes["Material Output"]
    nt.links.new(mix.outputs[0], out.inputs["Surface"])
    vol = nt.nodes.new("ShaderNodeVolumeScatter")
    vol.inputs["Density"].default_value = 0.007
    vol.inputs["Anisotropy"].default_value = 0.35
    nt.links.new(vol.outputs[0], out.inputs["Volume"])
    return m


def terrace_mat():
    m, nt, b = cc.principled("terrace")
    b.inputs["Roughness"].default_value = 0.85
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(geo.outputs["Normal"], sep.inputs[0])
    gt = nt.nodes.new("ShaderNodeMath"); gt.operation = "GREATER_THAN"; gt.inputs[1].default_value = 0.5
    nt.links.new(sep.outputs[2], gt.inputs[0])
    # risers: pale stone with a dark shadow course at the foot of each 1.6 m step (reads as many tiers)
    pos = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(geo.outputs["Position"], pos.inputs[0])
    ph = nt.nodes.new("ShaderNodeMath"); ph.operation = "MULTIPLY_ADD"
    ph.inputs[1].default_value, ph.inputs[2].default_value = 1 / TIER_H, -4.0 / TIER_H
    nt.links.new(pos.outputs[2], ph.inputs[0])
    fr = nt.nodes.new("ShaderNodeMath"); fr.operation = "FRACT"
    nt.links.new(ph.outputs[0], fr.inputs[0])
    band = nt.nodes.new("ShaderNodeMath"); band.operation = "GREATER_THAN"; band.inputs[1].default_value = 0.8
    nt.links.new(fr.outputs[0], band.inputs[0])
    rmx = nt.nodes.new("ShaderNodeMix"); rmx.data_type = "RGBA"
    rmx.inputs[6].default_value = hexc("#BDB4A3")
    rmx.inputs[7].default_value = hexc("#2E2B27")
    nt.links.new(band.outputs[0], rmx.inputs["Factor"])
    mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = "RGBA"
    nt.links.new(rmx.outputs[2], mx.inputs[6])
    mx.inputs[7].default_value = hexc("#E2DACA")
    nt.links.new(gt.outputs[0], mx.inputs["Factor"])
    nt.links.new(mx.outputs[2], b.inputs["Base Color"])
    return m


def ring(name, center, radius, minor, mat, rot):
    bm = bmesh.new()
    seg, mseg = 160, 10
    rings = []
    for i in range(seg):
        a = 2 * math.pi * i / seg
        row = []
        for j in range(mseg):
            bb = 2 * math.pi * j / mseg
            r = radius + minor * math.cos(bb)
            row.append(bm.verts.new((r * math.cos(a), r * math.sin(a), minor * math.sin(bb))))
        rings.append(row)
    for i in range(seg):
        for j in range(mseg):
            bm.faces.new((rings[i][j], rings[(i + 1) % seg][j], rings[(i + 1) % seg][(j + 1) % mseg], rings[i][(j + 1) % mseg]))
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = cc.link(bpy.data.objects.new(name, me))
    ob.data.materials.append(mat)
    ob.location = center
    ob.rotation_euler = Euler(rot)
    return ob


def figure(name, at, mat, h=1.75):
    cyl(f"{name}_b", (at[0], at[1], at[2] + h * 0.42), 0.2, h * 0.8, mat, verts=10)
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.13, location=(at[0], at[1], at[2] + h * 0.92), segments=12, ring_count=8)
    bpy.context.active_object.data.materials.append(mat)


def build():
    stone = stone_mat("stone", "#D8D0C0", joints=(1.6, 0.8))
    floor_m = stone_mat("floor", "#CEC6B6", rough=0.7, joints=(2.0, 2.0))
    plain = stone_mat("plain", "#D2CABA")
    dark = flat("dark_stone", "#2C2A28", rough=0.6)
    red = flat("red", RED, rough=0.55, emit=RED, strength=0.25)
    font = bpy.data.fonts.load(FONT) if os.path.exists(FONT) else None

    # ---- the room (cella): flat floor, smooth ashlar walls, frieze band and cornice above 3 m
    box("floor", (0, D / 2, -T / 2), (W + 2 * T, D + 2 * T, T), floor_m)
    walls = {"West": ("x", -W / 2, (0, D), -1), "East": ("x", W / 2, (0, D), 1),
             "South": ("y", 0.0, (-W / 2, W / 2), -1), "North": ("y", D, (-W / 2, W / 2), 1)}
    for nm, (plane, coord, urange, out) in walls.items():
        holes = [(o - OPEN / 2, o + OPEN / 2, 0.0, OPEN) for o in ((-2.2, 2.2) if nm == "North" else ())]
        wall_with_holes(f"wall_{nm}", plane, coord, urange, (0, H), holes, stone, outward=out)
    # frieze (recessed dark band 3.25-3.45 m) and a projecting cornice at the top (both above 3 m)
    for nm, c, s in (("N", (0, D - 0.01, 3.35), (W, 0.02, 0.2)), ("S", (0, 0.01, 3.35), (W, 0.02, 0.2)),
                     ("W", (-W / 2 + 0.01, D / 2, 3.35), (0.02, D, 0.2)), ("E", (W / 2 - 0.01, D / 2, 3.35), (0.02, D, 0.2))):
        box(f"frieze_{nm}", c, s, dark)
    for nm, c, s in (("N", (0, D - 0.2, H - 0.15), (W, 0.4, 0.3)), ("S", (0, 0.2, H - 0.15), (W, 0.4, 0.3)),
                     ("W", (-W / 2 + 0.2, D / 2, H - 0.15), (0.4, D, 0.3)), ("E", (W / 2 - 0.2, D / 2, H - 0.15), (0.4, D, 0.3))):
        box(f"cornice_{nm}", c, s, plain)
    # the plaza at z = 4 around the cella, out to the first terrace ring
    for nm, c, s in (("N", (0, D + 4, H - 0.2), (16, 8, 0.4)), ("S", (0, -4, H - 0.2), (16, 8, 0.4)),
                     ("W", (-6, D / 2, H - 0.2), (4, D, 0.4)), ("E", (6, D / 2, H - 0.2), (4, D, 0.4))):
        box(f"plaza_{nm}", (c[0], c[1] + (0 if nm in "WE" else 0), c[2]), s, plain)

    # ---- terraces: concentric steps from r = 7.5 at 4 m up to the shell
    prof = [(7.5, -2.0)]
    r, z = 7.5, H
    prof.append((r, z))
    for i in range(TIERS):
        z += TIER_H
        prof.append((r, z))
        r += TIER_D
        prof.append((r, z))
    prof += [(R + 2, z), (R + 2, -2.0)]
    spin_profile("terraces", prof, terrace_mat(), steps=192)
    # ---- the sphere and the armillary
    bpy.ops.mesh.primitive_uv_sphere_add(radius=R, location=C, segments=192, ring_count=96)
    sph = bpy.context.active_object
    sph.name = "shell"
    for p in sph.data.polygons:
        p.use_smooth = True
    sph.data.materials.append(shell_material())
    bronze = flat("bronze", "#5E5246", rough=0.45, metal=0.7)
    ring("arm_a", (0, 5, C.z + 6), 16.0, 0.35, bronze, (math.radians(90), 0, math.radians(25)))
    ring("arm_b", (0, 5, C.z + 6), 16.0, 0.35, bronze, (math.radians(90), 0, math.radians(115)))
    ring("arm_c", (0, 5, C.z + 6), 16.0, 0.25, bronze, (math.radians(23), 0, 0))
    bpy.ops.mesh.primitive_uv_sphere_add(radius=2.2, location=(0, 5, C.z + 6), segments=48, ring_count=24)
    bpy.context.active_object.data.materials.append(plain)
    cyl("arm_rod", (0, 5, C.z + 6 + 28), 0.12, 44.0, bronze, verts=8)
    # tiny figures on the terraces (scale)
    fig = flat("fig", "#1E1C1A", rough=0.9)
    for i, (ang, step) in enumerate(((100, 1), (104, 1), (75, 2), (122, 3), (58, 4), (95, 5))):
        rr = 7.5 + TIER_D * (step - 1) + 0.6
        zz = H + TIER_H * step
        a = math.radians(ang)
        figure(f"fig{i}", (rr * math.cos(a), 5 + rr * math.sin(a), zz), fig)

    # ---- the doors
    fw = 0.22
    for off, mat in ((-2.2, red), (2.2, dark)):
        nm = "dR" if off < 0 else "dF"
        for s in (-1, 1):
            box(f"{nm}_jamb{s}", (off + s * (OPEN / 2 + fw / 2), D + T / 2 - 0.02, (OPEN + fw) / 2), (fw, T + 0.06, OPEN + fw), mat)
        box(f"{nm}_head", (off, D + T / 2 - 0.02, OPEN + fw / 2), (OPEN + 2 * fw, T + 0.06, fw), mat)
    # sealed: one monolithic slab with an inlaid circle (Boullee's motif); <= 3 cm relief
    slab = stone_mat("slab", "#BDB4A3", rough=0.8)
    box("dR_slab", (-2.2, D + 0.03, OPEN / 2), (OPEN, 0.06, OPEN), slab)
    cyl("dR_disc", (-2.2, D - 0.0, OPEN / 2), 0.62, 0.02, flat("disc", "#A69C8A", rough=0.7), rot=(math.pi / 2, 0, 0), verts=96)
    cyl("dR_dot", (-2.2, D - 0.012, OPEN / 2), 0.09, 0.02, red, rot=(math.pi / 2, 0, 0), verts=48)
    # connected: glowing membrane
    box("dF_film", (2.2, D, OPEN / 2), (OPEN, 0.01, OPEN), flat("film", "#FFF6E2", emit="#FFF3DA", strength=9.0))
    # name plates: black stone tablets with pale capitals
    letters = flat("letters", "#F4EEE2", rough=0.4, emit="#FFF6E6", strength=1.2)
    for off, label in ((-2.2, "H-1"), (2.2, "H-2")):
        z = OPEN + 0.45
        box(f"plate_{label}", (off, D - 0.02, z), (0.8, 0.04, 0.34), dark)
        text(f"plate_t_{label}", label, (off, D - 0.045, z - 0.005), 0.25, letters, rot=(math.pi / 2, 0, 0), font=font)
    # EXIT: capitals cut into the frieze above the right door, lit from within
    box("exit_tab", (2.2, D - 0.03, 3.35), (1.3, 0.04, 0.36), dark)
    text("exit_t", "E X I T", (2.2, D - 0.055, 3.34), 0.26, flat("exit", "#FFF8EA", emit="#FFF1D6", strength=6.0),
         rot=(math.pi / 2, 0, 0), font=font)
    # sensor: a stone disc with a red ring, flush
    cyl("sensor", (SENSOR.x, SENSOR.y, 0.008), 0.34, 0.016, flat("sensor_m", "#3A3733", rough=0.4))
    cyl("sensor_ring", (SENSOR.x, SENSOR.y, 0.0165), 0.24, 0.004, flat("sring", RED, emit="#FF4A3A", strength=6.0), verts=64)
    cyl("sensor_eye", (SENSOR.x, SENSOR.y, 0.017), 0.17, 0.004, flat("seye", "#E9E2D2", rough=0.3), verts=64)


def lights():
    w = bpy.context.scene.world
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = hexc("#D9E2EC")
    bg.inputs["Strength"].default_value = 4.0
    elev = math.degrees(math.asin(-SUN_D.z))
    azim = math.degrees(math.atan2(-SUN_D.x, SUN_D.y))
    s = cc.sun(elev, azim, 70.0, "#FFF1DC")
    s.data.angle = math.radians(0.5)
    # a hidden cove of daylight where the terraces meet the shell: grades the dome from pale (spring) to night (crown)
    if COVE > 0:
        cove = flat("cove", "#FFF4E2", emit="#FFF1DC", strength=COVE)
        ring("cove", (0, 5, 26.2), 55.5, 0.5, cove, (0, 0, 0))
    # light reflected off the sunlit pavement high in the sphere: rakes the tier risers, fades toward the crown
    l = bpy.data.lights.new("lamp", "POINT")
    l.energy, l.shadow_soft_size = LAMP, 4.0
    l.color = hexc("#F4E8D4")[:3]
    ob = cc.link(bpy.data.objects.new("lamp", l))
    ob.location = (0, 5, 30)
    # only the monument receives it (the cella keeps its own low light, so the sun pool stays the brightest thing)
    rc = bpy.data.collections.new("lamp_receivers")
    for o in bpy.data.objects:
        if o.name == "terraces" or o.name.startswith("fig") or o.name.startswith("arm"):
            rc.objects.link(o)
    ob.light_linking.receiver_collection = rc
    # light thrown back up by the sunlit terraces: grades the shell from pale (low) to night (crown)
    l = bpy.data.lights.new("bounce", "AREA")
    l.energy, l.shape, l.size = BOUNCE, "DISK", 70
    ob = cc.link(bpy.data.objects.new("bounce", l))
    ob.location, ob.rotation_euler = (0, 5, 24), Euler((math.pi, 0, 0))
    l.color = hexc("#F2E6D2")[:3]
    # low fill inside the cella (the stone's own bounce); keeps the door wall legible
    l = bpy.data.lights.new("cella", "AREA")
    l.energy, l.shape, l.size, l.size_y = 50, "RECTANGLE", 7, 3
    ob = cc.link(bpy.data.objects.new("cella", l))
    ob.location, ob.rotation_euler = (0, 0.6, 3.7), Euler((math.radians(72), 0, 0))


def main():
    sc = cc.reset()
    sc.view_settings.look = "AgX - High Contrast"
    sc.cycles.volume_step_rate = 2.0
    sc.cycles.max_bounces = 6
    build()
    lights()
    if SHOT == 1:
        cc.camera((-1.4, 0.5, 1.65), (0.5, 10.0, 6.6), lens=10.5)
    else:
        cc.camera((0.2, 3.4, 1.65), (0.0, 10.0, 2.85), lens=16)
    sc.render.filepath = OUT
    bpy.ops.render.render(write_still=True)


main()
