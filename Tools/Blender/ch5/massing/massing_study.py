"""A13 massing study for the shadow-bridge hall (ArtBible/Ch5_A13_Plan.md step 1): quick lit renders of 2-3 massing
options from the same three cameras (overhead, eye level on the start bank, mid bridge). Throw-away primitives, not the
compiler: the chosen option is then built in bshapes.pit_hall.

  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -P Tools/Blender/ch5/massing/massing_study.py -- <outDir> [A B C]

Room-local Blender axes (x = Unity x, y = Unity z, z up), Sandbox_Boullee_02 Room_B gameplay kept in every option:
banks' tops at z 8 (near y -13..-5, far 6..13, full width +-7), the pit between them, doors (2.2 m) at z 8 in the south
wall (x -4) and the north wall (x 1.5), the mirror on its dais at (1.5, -10.3, 13.9), the pier (caster) at (1.5, -7.2,
11) 2 x 2 x 6, the shadow bridge across the pit. Everything above about 10 m is out of the player's reach (bank 8 m +
1.1 m jump), so the art there may leave the 14 x 18 x 26 gameplay box.
"""
import math
import os
import sys

import bpy
from mathutils import Vector as V

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else "/tmp/massing"
OPTIONS = argv[1:] or ["A", "B", "C"]
os.makedirs(OUT, exist_ok=True)

HX, Y0, Y1 = 7.0, -13.0, 13.0          # gameplay walls
YS, PIT_LO, PIT_HI, DEEP = 8.0, -5.0, 6.0, -34.0
SUN = V((-0.05, 0.18, -1.0)).normalized()
MIRROR = V((1.5, -10.3, 13.9))
PIER_C, PIER_S = V((1.5, -7.2, 11.0)), V((2.0, 2.0, 6.0))


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.samples = 64
    sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = 1280, 720
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.look = "AgX - Medium High Contrast"
    sc.view_settings.exposure = 0.3
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        prefs.compute_device_type = "METAL"
        prefs.get_devices()
        for d in prefs.devices:
            d.use = True
        sc.cycles.device = "GPU"
    except Exception:
        pass
    w = bpy.data.worlds.new("W")
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.65, 0.85, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.12
    sc.world = w
    return sc


MATS = {}


def mat(name, rgb, rough=0.85, emit=None):
    if name in MATS:
        return MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    p = nt.nodes["Principled BSDF"]
    p.inputs["Base Color"].default_value = (*rgb, 1)
    p.inputs["Roughness"].default_value = rough
    if emit:
        p.inputs["Emission Color"].default_value = (*emit, 1)
        p.inputs["Emission Strength"].default_value = 6.0
    else:
        # coursed stone: a darker joint every 0.6 m (z) and 1.2 m (x, y) in world space, so scale reads
        tc = nt.nodes.new("ShaderNodeTexCoord")
        sep = nt.nodes.new("ShaderNodeSeparateXYZ")
        nt.links.new(tc.outputs["Object"], sep.inputs[0])
        def joint(axis, period):
            mod = nt.nodes.new("ShaderNodeMath"); mod.operation = "PINGPONG"; mod.inputs[1].default_value = period / 2
            nt.links.new(sep.outputs[axis], mod.inputs[0])
            st = nt.nodes.new("ShaderNodeMath"); st.operation = "GREATER_THAN"; st.inputs[1].default_value = 0.015
            nt.links.new(mod.outputs[0], st.inputs[0])
            return st
        jz, jx, jy = joint("Z", 2.4), joint("X", 6.0), joint("Y", 6.0)
        m1 = nt.nodes.new("ShaderNodeMath"); m1.operation = "MULTIPLY"
        nt.links.new(jz.outputs[0], m1.inputs[0]); nt.links.new(jx.outputs[0], m1.inputs[1])
        m2 = nt.nodes.new("ShaderNodeMath"); m2.operation = "MULTIPLY"
        nt.links.new(m1.outputs[0], m2.inputs[0]); nt.links.new(jy.outputs[0], m2.inputs[1])
        mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = "RGBA"
        mix.inputs[6].default_value = (rgb[0] * 0.55, rgb[1] * 0.55, rgb[2] * 0.55, 1)
        mix.inputs[7].default_value = (*rgb, 1)
        nt.links.new(m2.outputs[0], mix.inputs[0])
        nt.links.new(mix.outputs[2], p.inputs["Base Color"])
    MATS[name] = m
    return m


def mesh(name, verts, faces, m):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], faces)
    me.update()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.data.materials.append(m)
    return ob


def box(name, lo, hi, m):
    x0, y0, z0 = lo
    x1, y1, z1 = hi
    v = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
    f = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    return mesh(name, v, f, m)


def wall_with_door(name, y, sign, door_x, z0, z1, xs, m, thick=0.6):
    """A short wall (south / north) spanning xs = (x0, x1), z0..z1, with a 2.2 m door at door_x, z 8..10.2."""
    x0, x1 = xs
    yo = y + sign * thick
    lo_y, hi_y = min(y, yo), max(y, yo)
    d0, d1 = door_x - 1.1, door_x + 1.1
    box(name + "_L", (x0, lo_y, z0), (d0, hi_y, z1), m)
    box(name + "_R", (d1, lo_y, z0), (x1, hi_y, z1), m)
    box(name + "_B", (d0, lo_y, z0), (d1, hi_y, YS), m)
    box(name + "_T", (d0, lo_y, YS + 2.2), (d1, hi_y, z1), m)
    # the doorway: a deep reveal and a warm membrane behind
    box(name + "_Glow", (d0, hi_y + 0.4 if sign > 0 else lo_y - 0.45, YS), (d1, hi_y + 0.45 if sign > 0 else lo_y - 0.4, YS + 2.2),
        mat("membrane", (1.0, 0.9, 0.75), emit=(1.0, 0.86, 0.66)))


def vault(name, cx, half, spring, y0, y1, slit, m, segs=48, thick=0.6, open_y=None):
    """A semicircular barrel vault along y over x = cx +- half, springing at z = spring, open at the crown in a slit of
    half width `slit` (metres) - along its whole length, or only over open_y = (ya, yb) (an oculus)."""
    spans = [(y0, y1, slit)] if open_y is None else [(y0, open_y[0], 0.0), (open_y[0], open_y[1], slit), (open_y[1], y1, 0.0)]
    for n, (ya, yb, sl) in enumerate(spans):
        verts, faces, idx = [], [], []
        for i in range(segs + 1):
            ang = math.pi * i / segs
            x, z = cx + half * math.cos(ang), spring + half * math.sin(ang)
            if sl > 0 and abs(x - cx) < sl:
                idx.append(None)
                continue
            idx.append(len(verts))
            verts += [(x, ya, z), (x, yb, z)]
        for i in range(segs):
            p, q = idx[i], idx[i + 1]
            if p is not None and q is not None:
                faces.append((p, q, q + 1, p + 1))
        ob = mesh(f"{name}_{n}", verts, faces, m)
        ob.modifiers.new("solid", "SOLIDIFY").thickness = thick


def side_box(name, sgn, x_in, x_out, y0, y1, z0, z1, m):
    """A box on the east (sgn +1) or west (-1) side between |x| = x_in and x_out."""
    if sgn > 0:
        return box(name, (x_in, y0, z0), (x_out, y1, z1), m)
    return box(name, (-x_out, y0, z0), (-x_in, y1, z1), m)


def common(H_wall_top):
    stone = mat("stone", (0.62, 0.60, 0.56))
    floor = mat("bank", (0.50, 0.49, 0.46))
    dark = mat("pitfloor", (0.10, 0.10, 0.10))
    # banks (solid down to the pit floor) and the pit floor
    box("Bank_Near", (-HX, Y0, DEEP), (HX, PIT_LO, YS), floor)
    box("Bank_Far", (-HX, PIT_HI, DEEP), (HX, Y1, YS), floor)
    box("PitFloor", (-HX, PIT_LO, DEEP - 0.5), (HX, PIT_HI, DEEP), dark)
    # the mirror on its dais, the pier, the crank, a 1.8 m figure for scale
    box("Dais", (MIRROR.x - 1.6, MIRROR.y - 1.6, YS), (MIRROR.x + 1.6, MIRROR.y + 1.6, YS + 3.0), stone)
    bpy.ops.mesh.primitive_cylinder_add(radius=1.2, depth=0.12, location=(MIRROR.x, MIRROR.y, MIRROR.z),
                                        rotation=(math.radians(50), 0, 0))
    bpy.context.object.data.materials.append(mat("mirror", (0.9, 0.9, 0.92), rough=0.05))
    box("Pier", tuple(PIER_C - PIER_S / 2), tuple(PIER_C + PIER_S / 2), stone)
    bpy.ops.mesh.primitive_cylinder_add(radius=0.25, depth=1.8, location=(-4.0, -7.0, YS + 0.9))
    bpy.context.object.data.materials.append(mat("figure", (0.15, 0.15, 0.18)))
    # the shadow bridge: a slab where the pier's shadow crosses the pit (the run-time shadow surface)
    box("Bridge", (0.5, PIT_LO, YS - 0.05), (2.5, PIT_HI, YS), floor)
    # doors
    wall_with_door("SouthWall", Y0, -1, -4.0, YS, H_wall_top, (-HX - 4.5, HX + 4.5), stone)
    wall_with_door("NorthWall", Y1, +1, 1.5, YS, H_wall_top, (-HX - 4.5, HX + 4.5), stone)
    return stone


def sun_and_beam(slit_center):
    sc = bpy.context.scene
    # the sun through the skylight (a narrow beam: the light the mirror catches)
    bpy.ops.object.light_add(type="SUN", location=(0, 0, 50))
    s = bpy.context.object
    s.data.energy = 14.0
    s.data.angle = math.radians(1.0)
    s.data.color = (1.0, 0.93, 0.82)
    s.rotation_euler = SUN.to_track_quat("-Z", "Y").to_euler()
    # the mirror's reflected beam toward the far bank across the pit (the pier shades the bridge strip)
    tgt = V((1.5, 8.5, YS))
    d = (tgt - MIRROR).normalized()
    bpy.ops.object.light_add(type="SPOT", location=MIRROR + d * 0.3)
    b = bpy.context.object
    b.data.energy = 60000
    b.data.spot_size = math.radians(38)
    b.data.spot_blend = 0.4
    b.data.shadow_soft_size = 0.2
    b.data.color = (1.0, 0.86, 0.66)
    b.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    # a little bounce so the shade is not black
    bpy.ops.object.light_add(type="AREA", location=(0, 0, YS + 0.5))
    a = bpy.context.object
    a.data.energy = 250
    a.data.size = 10
    a.rotation_euler = (math.pi, 0, 0)
    a.data.color = (1.0, 0.9, 0.78)


def option_A():
    """A 'vaulted gorge' (concept 06): sheer walls straight out of the abyss to 12 m, then three deep tiers stepping
    back (2 m out, 3 m up) like a stepped canyon to a colonnade at 21 m; a barrel vault with a slit along its crown."""
    stone = common(40.0)
    for sgn in (-1, 1):
        side_box(f"Wall_{sgn}", sgn, HX, HX + 0.8, Y0, Y1, DEEP, 12.0, stone)
        for k in range(3):
            side_box(f"Tier_{sgn}_{k}", sgn, HX, HX + 2.0 * (k + 1) + 0.8, Y0, Y1, 12.0 + 3.0 * k, 12.0 + 3.0 * k + 0.6, stone)
            side_box(f"Riser_{sgn}_{k}", sgn, HX + 2.0 * (k + 1), HX + 2.0 * (k + 1) + 0.8, Y0, Y1, 12.0 + 3.0 * k, 15.0 + 3.0 * k, stone)
        xc = sgn * (HX + 7.6)
        for i in range(9):
            y = Y0 + 1.0 + i * (Y1 - Y0 - 2.0) / 8
            bpy.ops.mesh.primitive_cylinder_add(radius=0.55, depth=5.0, location=(xc, y, 21.0 + 2.5))
            bpy.context.object.data.materials.append(stone)
        side_box(f"Back_{sgn}", sgn, HX + 9.2, HX + 10.0, Y0, Y1, 21.0, 27.0, stone)
        side_box(f"Ent_{sgn}", sgn, HX + 6.6, HX + 10.0, Y0, Y1, 26.0, 27.0, stone)
    vault("Vault", 0.0, HX + 10.0, 27.0, Y0 - 0.6, Y1 + 0.6, 0.9, stone)
    for nm, y, sg in (("S", Y0, -1), ("N", Y1, 1)):
        lo, hi = (y - 0.6, y) if sg < 0 else (y, y + 0.6)
        box(f"EndHi_{nm}", (-HX - 10.6, lo, 12.0), (HX + 10.6, hi, 44.5), stone)
    sun_and_beam(0.0)


def option_B():
    """B 'canyon' (concept 08): sheer walls 32 m tall straight out of the abyss with three deep rusticated bands, a flat
    roof with one long slit, a massive stone mass round each door (the start and arrival 'altars')."""
    stone = common(32.0)
    for sgn in (-1, 1):
        side_box(f"Wall_{sgn}", sgn, HX, HX + 0.8, Y0, Y1, DEEP, 32.0, stone)
        for z in (14.0, 20.0, 26.0):
            side_box(f"Band_{sgn}_{z}", sgn, HX - 0.35, HX, Y0, Y1, z, z + 0.9, MATS["bank"])
    box("Roof_W", (-HX - 0.8, Y0 - 0.6, 32.0), (-0.8, Y1 + 0.6, 32.8), stone)
    box("Roof_E", (0.8, Y0 - 0.6, 32.0), (HX + 0.8, Y1 + 0.6, 32.8), stone)
    box("Block_S", (-7.0, Y0, YS + 2.2), (HX, Y0 + 2.2, YS + 7.0), stone)
    box("Block_S_L", (-7.0, Y0, YS), (-5.1, Y0 + 2.2, YS + 2.2), stone)
    box("Block_S_R", (-2.9, Y0, YS), (-0.6, Y0 + 2.2, YS + 2.2), stone)
    box("Block_N", (-HX, Y1 - 1.0, YS + 2.2), (HX, Y1, YS + 5.5), stone)
    box("Block_N_L", (-HX, Y1 - 1.0, YS), (0.4, Y1, YS + 2.2), stone)
    box("Block_N_R", (2.6, Y1 - 1.0, YS), (HX, Y1, YS + 2.2), stone)
    sun_and_beam(0.0)


def option_C():
    """C 'giant order': deep pilasters rising from far down in the abyss to an entablature at 22 m, a coffered barrel
    vault, a square oculus over the mirror where the sun comes in."""
    stone = common(32.0)
    for sgn in (-1, 1):
        side_box(f"Wall_{sgn}", sgn, HX, HX + 0.8, Y0, Y1, DEEP, 24.0, stone)
        n = 7
        for i in range(n):
            y = Y0 + 2.0 + i * (Y1 - Y0 - 4.0) / (n - 1)
            side_box(f"Pil_{sgn}_{i}", sgn, HX - 0.9, HX, y - 0.8, y + 0.8, DEEP + 6, 22.0, stone)
            side_box(f"Cap_{sgn}_{i}", sgn, HX - 1.2, HX, y - 1.1, y + 1.1, 21.2, 22.0, stone)
        side_box(f"Ent_{sgn}", sgn, HX - 1.3, HX, Y0, Y1, 22.0, 24.0, stone)
    vault("Vault", 0.0, HX - 1.3, 24.0, Y0 - 0.6, Y1 + 0.6, 1.4, stone, open_y=(Y0 - 0.6, Y0 + 2.2))
    for j in range(1, 9):
        y = Y0 + 2.2 + j * (Y1 - Y0 - 2.2) / 9
        for i in range(0, 25):
            ang = math.pi * i / 24
            r = HX - 1.3 - 0.35
            box(f"Rib_{j}_{i}", (r * math.cos(ang) - 0.3, y - 0.25, 24.0 + r * math.sin(ang) - 0.3),
                (r * math.cos(ang) + 0.3, y + 0.25, 24.0 + r * math.sin(ang) + 0.3), stone)
    for nm, y, sg in (("S", Y0, -1), ("N", Y1, 1)):
        lo, hi = (y - 0.6, y) if sg < 0 else (y, y + 0.6)
        box(f"EndHi_{nm}", (-HX - 1, lo, 12.0), (HX + 1, hi, 31.0), stone)
    sun_and_beam(0.0)


CAMS = {
    "overhead": (V((-0.5, 11.8, 16.5)), V((0.0, -6.0, 6.0)), 70),
    "start": (V((-1.5, -9.5, YS + 1.65)), V((0.5, 12.0, YS + 3.0)), 70),
    "bridge": (V((1.5, 0.5, YS + 1.65)), V((1.5, 13.0, YS + 5.0)), 70),
}


def render(opt):
    sc = reset()
    {"A": option_A, "B": option_B, "C": option_C}[opt]()
    for name, (pos, tgt, fov) in CAMS.items():
        cam = bpy.data.cameras.new(name)
        cam.angle = math.radians(fov)
        ob = bpy.data.objects.new(name, cam)
        sc.collection.objects.link(ob)
        ob.location = pos
        ob.rotation_euler = (tgt - pos).to_track_quat("-Z", "Y").to_euler()
        sc.camera = ob
        sc.render.filepath = os.path.join(OUT, f"massing_{opt}_{name}.png")
        bpy.ops.render.render(write_still=True)
        print("RENDERED", sc.render.filepath)


for o in OPTIONS:
    render(o)
