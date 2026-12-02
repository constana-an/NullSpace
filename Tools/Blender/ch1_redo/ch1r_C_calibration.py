"""Direction C — 「校准所」 CALIBRATION WORKS: a quiet precision-instrument institute — birch-plywood panelling,
an anodised-aluminium ruler dado (ticks every 0.1 m, numbers every metre), grey-green linoleum with a painted
1 m survey grid, perforated-aluminium ceiling with linear luminaires, brass plumb bobs.

Language: the whole building is a measuring instrument.  The grid and the ruler make lengths / heights legible
(jump height 1.0 m sits exactly on the dado line), and a plumb bob hanging in every room ALWAYS points to the
world's down — in the rotatable cube it keeps pointing down while the room turns round you (v1.1 Q1 told
without UI).  Navy powder-coat on fixed frames, Signal Red powder-coat only on reconfigurable frames / axis hubs.
The cube's safety band is painted enamel (Navy / Ivory chevrons) like a calibration target.

Headless: Blender -b --factory-startup -P Tools/Blender/ch1_redo/ch1r_C_calibration.py -- <out.png> [--preview] [--samples N]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ch1r_common as C  # noqa: E402
from ch1r_common import box, cc, hexc, math_, mixrgb, node, ws_uv  # noqa: E402
import bpy  # noqa: E402

DADO = 1.0


def _is_wall(nt):
    geo = node(nt, "ShaderNodeNewGeometry")
    n = node(nt, "ShaderNodeSeparateXYZ"); nt.links.new(geo.outputs["Normal"], n.inputs[0])
    return math_(nt, "LESS_THAN", math_(nt, "ABSOLUTE", n.outputs[2]), 0.5)


def birch_wall(name, base="#CDB48E", dado=True):
    """Birch ply panels 1.2 x 1.5 m above an aluminium ruler dado (walls); plain ply on non-wall faces."""
    m, nt, b = cc.principled(name)
    uv = ws_uv(nt)
    sep = node(nt, "ShaderNodeSeparateXYZ"); nt.links.new(uv, sep.inputs[0])
    u, v = sep.outputs[0], sep.outputs[1]
    vv = math_(nt, "SUBTRACT", v, DADO)
    vec = node(nt, "ShaderNodeCombineXYZ"); nt.links.new(u, vec.inputs[0]); nt.links.new(vv, vec.inputs[1])
    br = node(nt, "ShaderNodeTexBrick", _offset=0.0)
    br.inputs["Scale"].default_value = 1.0
    br.inputs["Mortar Size"].default_value = 0.007
    br.inputs["Mortar Smooth"].default_value = 0.1
    br.inputs["Brick Width"].default_value = 1.2
    br.inputs["Row Height"].default_value = 1.5
    c0 = hexc(base)
    br.inputs["Color1"].default_value = tuple(x * 0.94 for x in c0[:3]) + (1,)
    br.inputs["Color2"].default_value = tuple(min(1, x * 1.05) for x in c0[:3]) + (1,)
    br.inputs["Mortar"].default_value = hexc("#2A2622")
    nt.links.new(vec.outputs[0], br.inputs["Vector"])
    mp = node(nt, "ShaderNodeMapping"); mp.inputs["Scale"].default_value = (0.25, 3.0, 1.0)
    nt.links.new(uv, mp.inputs["Vector"])
    wv = node(nt, "ShaderNodeTexWave", Scale=1.0, Distortion=7.0, Detail=5.0)
    wv.wave_type = "BANDS"; wv.bands_direction = "Y"
    nt.links.new(mp.outputs[0], wv.inputs["Vector"])
    col = mixrgb(nt, 0.14, br.outputs["Color"], wv.outputs["Fac"], blend="OVERLAY")
    nz = node(nt, "ShaderNodeTexNoise", Scale=0.7, Detail=3)
    nt.links.new(uv, nz.inputs["Vector"])
    col = mixrgb(nt, 0.10, col, nz.outputs["Fac"], blend="OVERLAY")
    # screws: 4 per panel, 40 mm in from the corners
    lu = math_(nt, "FLOORED_MODULO", u, 1.2)
    lv = math_(nt, "FLOORED_MODULO", vv, 1.5)
    dx = math_(nt, "MINIMUM", math_(nt, "ABSOLUTE", math_(nt, "SUBTRACT", lu, 0.045)), math_(nt, "ABSOLUTE", math_(nt, "SUBTRACT", lu, 1.155)))
    dy = math_(nt, "MINIMUM", math_(nt, "ABSOLUTE", math_(nt, "SUBTRACT", lv, 0.045)), math_(nt, "ABSOLUTE", math_(nt, "SUBTRACT", lv, 1.455)))
    d = math_(nt, "SQRT", math_(nt, "ADD", math_(nt, "MULTIPLY", dx, dx), math_(nt, "MULTIPLY", dy, dy)))
    screw = math_(nt, "LESS_THAN", d, 0.007)
    col = mixrgb(nt, screw, col, "#9A9C9E")
    metal = math_(nt, "MULTIPLY", screw, 1.0)
    rough = math_(nt, "ADD", 0.48, math_(nt, "MULTIPLY", wv.outputs["Fac"], 0.12))
    height = math_(nt, "SUBTRACT", 1.0, br.outputs["Fac"])
    if dado:
        # aluminium dado below 1.0 m on walls, with a black ruler scale along its top edge
        wall = _is_wall(nt)
        below = math_(nt, "MULTIPLY", math_(nt, "LESS_THAN", v, DADO), wall)
        cm = math_(nt, "FLOORED_MODULO", u, 0.1)
        tick = math_(nt, "LESS_THAN", cm, 0.006)
        half = math_(nt, "LESS_THAN", math_(nt, "FLOORED_MODULO", u, 0.5), 0.008)
        metre = math_(nt, "LESS_THAN", math_(nt, "FLOORED_MODULO", u, 1.0), 0.012)
        tick_len = math_(nt, "ADD", 0.04, math_(nt, "ADD", math_(nt, "MULTIPLY", half, 0.04), math_(nt, "MULTIPLY", metre, 0.10)))
        in_len = math_(nt, "GREATER_THAN", v, math_(nt, "SUBTRACT", DADO - 0.02, tick_len))
        ticks = math_(nt, "MULTIPLY", math_(nt, "MAXIMUM", tick, math_(nt, "MAXIMUM", half, metre)), in_len)
        top_line = math_(nt, "GREATER_THAN", v, DADO - 0.02)
        mark = math_(nt, "MULTIPLY", math_(nt, "MAXIMUM", ticks, math_(nt, "MULTIPLY", top_line, 0.0)), below)
        brushed = node(nt, "ShaderNodeTexNoise", Scale=1.0, Detail=2)
        mpb = node(nt, "ShaderNodeMapping"); mpb.inputs["Scale"].default_value = (2.0, 300.0, 1.0)
        nt.links.new(uv, mpb.inputs["Vector"]); nt.links.new(mpb.outputs[0], brushed.inputs["Vector"])
        alu = mixrgb(nt, 0.12, "#C9CDCF", brushed.outputs["Fac"], blend="OVERLAY")
        alu = mixrgb(nt, math_(nt, "LESS_THAN", v, 0.10), alu, "#3A3D40")       # dark kick plate
        col = mixrgb(nt, below, col, alu)
        col = mixrgb(nt, mark, col, "#1A1B1D")
        metal = math_(nt, "MAXIMUM", metal, math_(nt, "MULTIPLY", math_(nt, "MULTIPLY", below, 0.35), math_(nt, "SUBTRACT", 1.0, mark)))
        fm = node(nt, "ShaderNodeMix"); fm.data_type = "FLOAT"
        nt.links.new(below, fm.inputs["Factor"]); nt.links.new(rough, fm.inputs[2]); fm.inputs[3].default_value = 0.32
        rough = fm.outputs[0]
        # shadow gap between dado and ply
        gap = math_(nt, "MULTIPLY", math_(nt, "LESS_THAN", math_(nt, "ABSOLUTE", math_(nt, "SUBTRACT", v, DADO)), 0.006), wall)
        col = mixrgb(nt, gap, col, "#141414")
        height = math_(nt, "SUBTRACT", height, gap)
    nt.links.new(col, b.inputs["Base Color"])
    nt.links.new(metal, b.inputs["Metallic"])
    nt.links.new(rough, b.inputs["Roughness"])
    bm = node(nt, "ShaderNodeBump", Strength=0.4, Distance=0.004)
    nt.links.new(height, bm.inputs["Height"]); nt.links.new(bm.outputs["Normal"], b.inputs["Normal"])
    return m


def lino(name, base="#5E6B65"):
    """Grey-green linoleum with a painted 1 m survey grid and 0.5 m crosses."""
    m, nt, b = cc.principled(name)
    uv = ws_uv(nt)
    sep = node(nt, "ShaderNodeSeparateXYZ"); nt.links.new(uv, sep.inputs[0])
    u, v = sep.outputs[0], sep.outputs[1]
    nz = node(nt, "ShaderNodeTexNoise", Scale=3.0, Detail=8, Roughness=0.7)
    nt.links.new(uv, nz.inputs["Vector"])
    col = mixrgb(nt, 0.18, base, nz.outputs["Fac"], blend="OVERLAY")
    fleck = node(nt, "ShaderNodeTexVoronoi", Scale=55.0)
    nt.links.new(uv, fleck.inputs["Vector"])
    col = mixrgb(nt, math_(nt, "MULTIPLY", math_(nt, "LESS_THAN", fleck.outputs["Distance"], 0.08), 0.4), col, "#8C9690")
    du = math_(nt, "ABSOLUTE", math_(nt, "SUBTRACT", math_(nt, "FLOORED_MODULO", math_(nt, "ADD", u, 0.5), 1.0), 0.5))
    dv = math_(nt, "ABSOLUTE", math_(nt, "SUBTRACT", math_(nt, "FLOORED_MODULO", math_(nt, "ADD", v, 0.5), 1.0), 0.5))
    line = math_(nt, "MAXIMUM", math_(nt, "LESS_THAN", du, 0.009), math_(nt, "LESS_THAN", dv, 0.009))
    # crosses at the half-metre points
    hu = math_(nt, "ABSOLUTE", math_(nt, "SUBTRACT", math_(nt, "FLOORED_MODULO", u, 1.0), 0.5))
    hv = math_(nt, "ABSOLUTE", math_(nt, "SUBTRACT", math_(nt, "FLOORED_MODULO", v, 1.0), 0.5))
    cross = math_(nt, "MAXIMUM", math_(nt, "MULTIPLY", math_(nt, "LESS_THAN", hu, 0.006), math_(nt, "LESS_THAN", hv, 0.06)),
                  math_(nt, "MULTIPLY", math_(nt, "LESS_THAN", hv, 0.006), math_(nt, "LESS_THAN", hu, 0.06)))
    paint = math_(nt, "MAXIMUM", line, cross)
    wear = node(nt, "ShaderNodeTexNoise", Scale=9.0, Detail=4)
    nt.links.new(uv, wear.inputs["Vector"])
    paint = math_(nt, "MULTIPLY", paint, math_(nt, "ADD", 0.55, math_(nt, "MULTIPLY", wear.outputs["Fac"], 0.5)))
    col = mixrgb(nt, paint, col, "#E9E4D8")
    nt.links.new(col, b.inputs["Base Color"])
    nt.links.new(math_(nt, "ADD", 0.36, math_(nt, "MULTIPLY", nz.outputs["Fac"], 0.12)), b.inputs["Roughness"])
    return m


def perforated(name):
    """Perforated anodised-aluminium ceiling tiles 0.6 m with 3 mm holes on a 12 mm pitch."""
    m, nt, b = cc.principled(name)
    uv = ws_uv(nt)
    sep = node(nt, "ShaderNodeSeparateXYZ"); nt.links.new(uv, sep.inputs[0])
    vec = node(nt, "ShaderNodeCombineXYZ"); nt.links.new(sep.outputs[0], vec.inputs[0]); nt.links.new(sep.outputs[1], vec.inputs[1])
    br = node(nt, "ShaderNodeTexBrick", _offset=0.0)
    br.inputs["Scale"].default_value = 1.0
    br.inputs["Mortar Size"].default_value = 0.006
    br.inputs["Brick Width"].default_value = 0.6
    br.inputs["Row Height"].default_value = 0.6
    br.inputs["Color1"].default_value = hexc("#5A5F63")
    br.inputs["Color2"].default_value = hexc("#565B5F")
    br.inputs["Mortar"].default_value = hexc("#2A2D30")
    nt.links.new(vec.outputs[0], br.inputs["Vector"])
    hu = math_(nt, "SUBTRACT", math_(nt, "FLOORED_MODULO", sep.outputs[0], 0.012), 0.006)
    hv = math_(nt, "SUBTRACT", math_(nt, "FLOORED_MODULO", sep.outputs[1], 0.012), 0.006)
    hole = math_(nt, "LESS_THAN", math_(nt, "ADD", math_(nt, "MULTIPLY", hu, hu), math_(nt, "MULTIPLY", hv, hv)), 0.0000025)
    col = mixrgb(nt, math_(nt, "MULTIPLY", hole, 0.85), br.outputs["Color"], "#151719")
    nt.links.new(col, b.inputs["Base Color"])
    b.inputs["Metallic"].default_value = 0.6
    b.inputs["Roughness"].default_value = 0.45
    return m


def band_mat(name):
    """Painted enamel calibration chevrons, Navy / Ivory, pointing along the axis."""
    m, nt, b = cc.principled(name)
    uv = ws_uv(nt)
    sep = node(nt, "ShaderNodeSeparateXYZ"); nt.links.new(uv, sep.inputs[0])
    s = math_(nt, "ADD", sep.outputs[0], math_(nt, "ABSOLUTE", math_(nt, "SUBTRACT", sep.outputs[1], C.RCZ)))
    s2 = math_(nt, "ADD", sep.outputs[1], math_(nt, "ABSOLUTE", math_(nt, "SUBTRACT", sep.outputs[0], (C.RX0 + C.RX1) / 2)))
    geo = node(nt, "ShaderNodeNewGeometry")
    nz = node(nt, "ShaderNodeSeparateXYZ"); nt.links.new(geo.outputs["Normal"], nz.inputs[0])
    isfloor = math_(nt, "GREATER_THAN", math_(nt, "ABSOLUTE", nz.outputs[2]), 0.5)
    mx = node(nt, "ShaderNodeMix"); mx.data_type = "FLOAT"
    nt.links.new(isfloor, mx.inputs["Factor"]); nt.links.new(s, mx.inputs[2]); nt.links.new(s2, mx.inputs[3])
    fr = math_(nt, "FRACT", math_(nt, "DIVIDE", mx.outputs[0], 0.6))
    stripe = math_(nt, "LESS_THAN", fr, 0.5)
    col = mixrgb(nt, stripe, C.NAVY, "#EFE9DC")
    wear = node(nt, "ShaderNodeTexNoise", Scale=12.0, Detail=5)
    nt.links.new(uv, wear.inputs["Vector"])
    col = mixrgb(nt, 0.08, col, wear.outputs["Fac"], blend="OVERLAY")
    nt.links.new(col, b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.3
    b.inputs["Coat Weight"].default_value = 0.5
    return m


def plumb_bob(name, x, y, z_top, length, brass, cord, k=1.0):
    C.cyl(f"{name}_cord", (x, y, z_top - length / 2), 0.003 * k, length, cord, verts=8)
    z = z_top - length
    # bob: cone + cylinder body
    import bmesh
    from mathutils import Vector
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=48, radius1=0.0, radius2=0.055 * k, depth=0.11 * k)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = cc.link(bpy.data.objects.new(name, me)); ob.data.materials.append(brass)
    ob.location = Vector((x, y, z - (0.055 + 0.09) * k))
    C.cyl(f"{name}_body", (x, y, z - 0.045 * k), 0.055 * k, 0.09 * k, brass, verts=48)
    C.cyl(f"{name}_cap", (x, y, z + 0.005 * k), 0.02 * k, 0.012 * k, brass, verts=24)


def luminaire(name, x0, x1, y, z, lum, alu):
    box(f"{name}_housing", ((x0 + x1) / 2, y, z - 0.03), (x1 - x0, 0.14, 0.06), alu, bevel=0.004)
    box(f"{name}_diffuser", ((x0 + x1) / 2, y, z - 0.061), (x1 - x0 - 0.04, 0.10, 0.004), lum)


def build():
    sc = C.reset()
    wall = birch_wall("MAT_Birch_Dado")
    cube = birch_wall("MAT_Birch_Cube", base="#D5B98F", dado=False)
    floor_ = lino("MAT_Lino_Grid")
    ceil = perforated("MAT_Perforated_Alu")
    navy = cc.flat("MAT_Powder_Navy", C.NAVY, rough=0.42)
    red = cc.flat("MAT_Powder_Red", C.RED, rough=0.35, coat=0.3)
    sealed = cc.flat("MAT_Sealed_Panel", "#A9ADAD", rough=0.5)
    alu = cc.flat("MAT_Alu", "#C4C8CA", rough=0.3, metal=1.0)
    brass = cc.flat("MAT_Brass", "#C59C55", rough=0.22, metal=1.0)
    cord = cc.flat("MAT_Cord", "#2A2A2A", rough=0.7)
    lum = cc.flat("MAT_Lum", "#FFFFFF", emit="#FFF2E4", strength=6.0)
    glass = cc.window_glass("MAT_Glass", tint="#E6ECEC")
    S = dict(wall=wall, floor=floor_, ceiling=ceil, r_wall=cube, r_floor=cube, r_ceiling=cube,
             frame_navy=navy, frame_red=red, membrane_sealed=sealed, band=band_mat("MAT_Band_Enamel"), hub=red,
             reveal=alu, frame_face=0.12, skylight_A=[(-3.0, 3.0, 1.8, 3.4)])

    def hub(nm, y, sgn, mat, S_):
        cx = (C.RX0 + C.RX1) / 2
        C.ring(f"Hub_{nm}", (cx, y, C.RCZ), 0.95, 0.55, 0.03 * sgn, red, axis="y")
        C.cyl(f"HubCore_{nm}", (cx, y + sgn * 0.03, C.RCZ), 0.2, 0.06, alu, rot=(math.radians(90), 0, 0), verts=48)
        # degree ticks round the hub (a protractor)
        for k in range(24):
            a = 2 * math.pi * k / 24
            ln = 0.16 if k % 6 == 0 else 0.08
            r = 1.02 + ln / 2
            box(f"HubTick_{nm}_{k}", (cx + r * math.cos(a), y + sgn * 0.002, C.RCZ + r * math.sin(a)), (0.018, 0.004, ln), navy,
                rot=(0, -a + math.pi / 2, 0))
    S["hub_builder"] = hub
    C.build_shells(S)
    C.build_doors(S)
    C.build_band(S)
    C.exit_pad(S)
    # frame height marks on the D1 jamb (every 0.1 m) — doors are instruments too
    for k in range(1, 22):
        ln = 0.06 if k % 5 else 0.12
        box(f"JambTick_{k}", (C.D1[0] - 0.12 + ln / 2 - 0.0, C.AY1 - 0.035, k * 0.1), (ln, 0.004, 0.006), cc.flat(f"MAT_TickIvory{k}", "#EFE9DC", rough=0.4))
    # luminaires (ceiling) in A and in the cube (fixed to the shell)
    for i, y in enumerate((-3.2, 0.4)):
        luminaire(f"Lum_A{i}", -3.0, 3.0, y, C.AH, lum, alu)
    # roof monitor over the opening: sloped glazing facing north + perforated sides + aluminium glazing bars
    import math as _m
    mon_h = 1.1
    for i, x in enumerate((-3.0, 3.0)):
        box(f"Mon_side{i}", (x + (0.125 if x > 0 else -0.125), 2.6, C.AH + mon_h / 2), (0.25, 1.6, mon_h), ceil)
    box("Mon_back", (0, 3.4 + 0.125, C.AH + mon_h / 2), (6.5, 0.25, mon_h), ceil)
    box("Mon_roof", (0, 3.0, C.AH + mon_h + 0.1), (6.5, 1.0, 0.2), ceil)
    box("Mon_glass", (0, 2.15, C.AH + mon_h / 2 + 0.05), (6.0, 0.01, mon_h + 0.4), glass, rot=(_m.radians(25), 0, 0))
    for k in range(7):
        box(f"Mon_bar{k}", (-3.0 + k, 2.15, C.AH + mon_h / 2 + 0.05), (0.04, 0.05, mon_h + 0.4), alu, rot=(_m.radians(25), 0, 0))
    for i, y in enumerate((1.8, 3.4)):
        box(f"Mon_trim{i}", (0, y, C.AH - 0.02), (6.0, 0.05, 0.04), alu)

    # plumb bobs: one in A (foreground), one hanging at the centre of the cube (seen through D1)
    plumb_bob("Plumb_A", -2.75, 1.6, C.AH, 2.25, brass, cord, k=1.3)
    plumb_bob("Plumb_R", (C.RX0 + C.RX1) / 2 + 0.4, C.RCY + 1.0, C.RS, 6.2, brass, cord, k=2.2)
    # numeral: painted Navy stencil above the doors
    font = bpy.data.fonts.load("/System/Library/Fonts/Supplemental/DIN Alternate Bold.ttf") if os.path.exists("/System/Library/Fonts/Supplemental/DIN Alternate Bold.ttf") else None
    cc.text("Numeral", "01", (0.6, C.AY1 - 0.004, 3.0), 0.7, navy, (math.radians(90), 0, 0), extrude=0.002, font=font)
    y0, y1, z0, z1 = C.WIN
    box("Win_glass", (C.AX1 + C.T / 2, (y0 + y1) / 2, (z0 + z1) / 2), (0.012, y1 - y0, z1 - z0), glass)
    # light: luminaires carry the room (neutral 4000K) + a warm low lamp near the spawn; cube area lights
    C.sky_world(0.9, elev=40, rot=30)
    for i, y in enumerate((-3.2, 0.4)):
        C.area(f"LumA_{i}", (0, y, C.AH - 0.08), (0, 0, -1), 55, 6.0, size_y=0.1, color="#FFEEDC")
    C.sun((-0.28, 0.42, -0.86), 14.0, "#FFE4BE", angle=1.2)
    for i, x in enumerate((C.RX0 + 1.5, C.RX1 - 1.5)):
        C.area(f"LumR_{i}", (x, C.RCY, C.RS - 0.08), (0, 0, -1), 220, 0.1, size_y=6.0, color="#F4F1EA")
    C.point("B_exit_glow", (8.5, 3.3, 0.6), 60, "#FFC9A8", radius=0.6)
    C.camera()
    C.render(sc, exposure=0.0)


build()
