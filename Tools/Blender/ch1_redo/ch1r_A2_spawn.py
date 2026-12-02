"""Direction A 「光匣」 round 2 — the SPAWN HALL (1-01) with a memorable architectural feature.

Feature: a 9 m tall, 8 m wide concrete hall (scale contrast with the 2.2 m doors), a deep square skylight
(2.4 m, 2 m-deep throat) that drops ONE raking sun shaft onto a raised concrete landing in front of the two
doors, and a 1.2 m-deep window in the thick east wall that frames the twin hall (01's "the exit is right there
behind the glass").  Key light = the shaft; everything else is bounce, so the hall falls off into dark layers.

Doors on the landing's back wall: D1 Navy fixed, CONNECTED (membrane shows the rotatable cube behind it),
D2 Signal Red reconfigurable, SEALED.  All openings 2.2 m.  Everything here is static -> bakeable.

Headless: Blender -b --factory-startup -P Tools/Blender/ch1_redo/ch1r_A2_spawn.py -- <out.png> [--preview] [--samples N]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ch1r_common as C  # noqa: E402
from ch1r_common import box, cc, hexc, math_, mixrgb, node, ws_uv  # noqa: E402
from ch1r_A_concrete import concrete, oak  # noqa: E402
import bpy  # noqa: E402

T = 0.3
X0, X1, Y0, Y1, H = -4.0, 4.0, -7.0, 7.0, 9.0
LAND = 0.3                     # landing height (one 0.3 m step = PlayerMotor stepHeight)
LAND_Y = 4.2                   # landing front edge
D1 = (-3.0, -0.8)
D2 = (1.0, 3.2)
SKY = (-1.6, 1.6, 0.6, 3.8)   # skylight x0, x1, y0, y1
THROAT = 2.2
WIN = (-5.2, -1.6, 1.0, 3.4)   # east window y0, y1, z0, z1
EAST_T = 1.2                   # thick east wall (deep reveal)
# cube behind D1 (axis Y, floor at landing level)
RCX = (D1[0] + D1[1]) / 2
RS = 8.0
RY0, RY1 = Y1 + T + 0.0, Y1 + T + RS
RZ0 = LAND


def chevron_band(name, axis_c, centre_z):
    m, nt, b = cc.principled(name)
    uv = ws_uv(nt)
    sep = node(nt, "ShaderNodeSeparateXYZ"); nt.links.new(uv, sep.inputs[0])
    s = math_(nt, "ADD", sep.outputs[0], math_(nt, "ABSOLUTE", math_(nt, "SUBTRACT", sep.outputs[1], centre_z)))
    s2 = math_(nt, "ADD", sep.outputs[1], math_(nt, "ABSOLUTE", math_(nt, "SUBTRACT", sep.outputs[0], axis_c)))
    geo = node(nt, "ShaderNodeNewGeometry")
    nz = node(nt, "ShaderNodeSeparateXYZ"); nt.links.new(geo.outputs["Normal"], nz.inputs[0])
    isfloor = math_(nt, "GREATER_THAN", math_(nt, "ABSOLUTE", nz.outputs[2]), 0.5)
    mx = node(nt, "ShaderNodeMix"); mx.data_type = "FLOAT"
    nt.links.new(isfloor, mx.inputs["Factor"]); nt.links.new(s, mx.inputs[2]); nt.links.new(s2, mx.inputs[3])
    stripe = math_(nt, "LESS_THAN", math_(nt, "FRACT", math_(nt, "DIVIDE", mx.outputs[0], 0.6)), 0.22)
    bas = node(nt, "ShaderNodeTexNoise", Scale=8.0, Detail=6)
    nt.links.new(uv, bas.inputs["Vector"])
    col = mixrgb(nt, stripe, mixrgb(nt, 0.25, "#2A2B2E", bas.outputs["Fac"], blend="OVERLAY"), "#C9A266")
    nt.links.new(col, b.inputs["Base Color"])
    nt.links.new(stripe, b.inputs["Metallic"])
    nt.links.new(math_(nt, "ADD", 0.36, math_(nt, "MULTIPLY", stripe, -0.1)), b.inputs["Roughness"])
    return m


def build():
    sc = C.reset()
    sc.cycles.volume_step_rate = 1.5
    wall = concrete("MAT_Concrete")
    floor_ = oak("MAT_Oak", base="#B88A5C")
    land = concrete("MAT_Concrete_Landing", base="#9C9B97", panel=(1.2, 1.2), holes=False)
    navy = cc.flat("MAT_Steel_Navy", "#1E2236", rough=0.38, metal=0.55)
    red = cc.flat("MAT_Red_Lacquer", C.RED, rough=0.22, coat=0.8)
    brass = cc.flat("MAT_Brass", "#C9A266", rough=0.3, metal=1.0)
    sealed = concrete("MAT_Sealed", base="#8E8F92", panel=(2.2, 2.2), holes=False)
    glass = cc.window_glass("MAT_Glass", tint="#E8EEEC")
    lit = C.membrane_lit()

    # ---- hall shell
    box("Floor", (0, 0, -T / 2), (X1 - X0 + 2 * T, Y1 - Y0 + 2 * T, T), floor_)
    cc.wall_with_holes("Ceil", "z", H, (X0 - T, X1 + EAST_T), (Y0 - T, Y1 + T), [SKY], wall, outward=1, thickness=T)
    cc.wall_with_holes("N", "y", Y1, (X0 - T, X1 + EAST_T), (0, H), [(D1[0], D1[1], LAND, LAND + 2.2), (D2[0], D2[1], LAND, LAND + 2.2)], wall, outward=1, thickness=T)
    cc.wall_with_holes("S", "y", Y0, (X0 - T, X1 + EAST_T), (0, H), [], wall, outward=-1, thickness=T)
    cc.wall_with_holes("W", "x", X0, (Y0, Y1), (0, H), [], wall, outward=-1, thickness=T)
    cc.wall_with_holes("E", "x", X1, (Y0, Y1), (0, H), [WIN], wall, outward=1, thickness=EAST_T)
    # skylight throat (2.2 m deep concrete well above the roof)
    x0, x1, y0, y1 = SKY
    for nm, c, s in (("TW", (x0 - 0.15, (y0 + y1) / 2), (0.3, y1 - y0 + 0.6)), ("TE", (x1 + 0.15, (y0 + y1) / 2), (0.3, y1 - y0 + 0.6)),
                     ("TS", ((x0 + x1) / 2, y0 - 0.15), (x1 - x0, 0.3)), ("TN", ((x0 + x1) / 2, y1 + 0.15), (x1 - x0, 0.3))):
        box(f"Throat_{nm}", (c[0], c[1], H + THROAT / 2), (s[0], s[1], THROAT), wall)
    # landing: raised concrete platform with one 0.3 m step, a brass nosing
    box("Landing", (0, (LAND_Y + Y1) / 2, LAND / 2), (X1 - X0, Y1 - LAND_Y, LAND), land, bevel=0.01)
    box("Nosing", (0, LAND_Y + 0.02, LAND - 0.01), (X1 - X0, 0.04, 0.02), brass)
    # deep east window: steel liner on the outer face, glass, oak sill
    wy0, wy1, wz0, wz1 = WIN
    box("Win_glass", (X1 + EAST_T - 0.15, (wy0 + wy1) / 2, (wz0 + wz1) / 2), (0.012, wy1 - wy0, wz1 - wz0), glass)
    box("Win_sill", (X1 + EAST_T / 2, (wy0 + wy1) / 2, wz0 + 0.02), (EAST_T, wy1 - wy0, 0.04), floor_)
    # twin hall B beyond the window (lit, with the EXIT pad)
    BX0 = X1 + EAST_T + 0.5
    box("B_floor", (BX0 + 4, 0, -T / 2), (8.6, 14.6, T), floor_)
    cc.wall_with_holes("B_W", "x", BX0, (Y0, Y1), (0, H), [WIN], wall, outward=-1, thickness=T)
    cc.wall_with_holes("B_E", "x", BX0 + 8, (Y0, Y1), (0, H), [], wall, outward=1, thickness=T)
    cc.wall_with_holes("B_N", "y", Y1, (BX0 - T, BX0 + 8 + T), (0, H), [], wall, outward=1, thickness=T)
    cc.wall_with_holes("B_S", "y", Y0, (BX0 - T, BX0 + 8 + T), (0, H), [], wall, outward=-1, thickness=T)
    cc.wall_with_holes("B_C", "z", H, (BX0 - T, BX0 + 8 + T), (Y0 - T, Y1 + T), [(BX0 + 2.8, BX0 + 5.2, -3.0, -0.6)], wall, outward=1, thickness=T)
    box("ExitPad", (BX0 + 4, -3.4, 0.02), (2.0, 2.0, 0.04), cc.flat("MAT_Exit", C.PEACH, emit=C.PEACH, strength=4.0), bevel=0.01)
    box("Gap_bot", (X1 + EAST_T + 0.25, (wy0 + wy1) / 2, wz0 - 0.05), (0.6, wy1 - wy0 + 0.4, 0.1), wall)
    box("Gap_top", (X1 + EAST_T + 0.25, (wy0 + wy1) / 2, wz1 + 0.05), (0.6, wy1 - wy0 + 0.4, 0.1), wall)
    # ---- doors (liners through the wall) + membranes
    C.door_frame("DF_D1", "y", Y1 + T / 2, D1[0], D1[1], LAND, -1, navy, depth=T + 0.06, face=0.1)
    C.door_frame("DF_D2", "y", Y1 + T / 2, D2[0], D2[1], LAND, -1, red, depth=T + 0.06, face=0.1)
    box("Membrane_D1", (RCX, Y1 + T - 0.01, LAND + 1.1), (2.2, 0.01, 2.2), lit)
    box("Membrane_D2", ((D2[0] + D2[1]) / 2, Y1 + 0.06, LAND + 1.1), (2.2, 0.04, 2.2), sealed)
    # numeral: large cast-brass 01 high on the north wall
    font = bpy.data.fonts.load("/System/Library/Fonts/Supplemental/Futura.ttc") if os.path.exists("/System/Library/Fonts/Supplemental/Futura.ttc") else None
    cc.text("Numeral", "01", (0.1, Y1 - 0.006, 4.4), 1.25, brass, (math.radians(90), 0, 0), extrude=0.012, font=font)
    # spawn mark
    C.cyl("Spawn", (1.4, -5.0, 0.002), 0.35, 0.004, brass, verts=64)
    # ---- cube behind D1 (as seen through the membrane): concrete, chevron band, lit by its own cove lines
    cw = concrete("MAT_Concrete_R", base="#A9A7A0")
    box("R_floor", (RCX, (RY0 + RY1) / 2, RZ0 - T / 2), (RS + 2 * T, RS, T), cw)
    box("R_ceil", (RCX, (RY0 + RY1) / 2, RZ0 + RS + T / 2), (RS + 2 * T, RS, T), cw)
    box("R_W", (RCX - RS / 2 - T / 2, (RY0 + RY1) / 2, RZ0 + RS / 2), (T, RS, RS), cw)
    box("R_E", (RCX + RS / 2 + T / 2, (RY0 + RY1) / 2, RZ0 + RS / 2), (T, RS, RS), cw)
    box("R_N", (RCX, RY1 + T / 2, RZ0 + RS / 2), (RS + 2 * T, T, RS), cw)
    cc.wall_with_holes("R_S", "y", RY0, (RCX - RS / 2 - T, RCX + RS / 2 + T), (RZ0 - T, RZ0 + RS + T), [(D1[0], D1[1], LAND, LAND + 2.2)], cw, outward=-1, thickness=0.05)
    band = chevron_band("MAT_Band", RCX, RZ0 + RS / 2)
    box("R_band_F", (RCX, (RY0 + RY1) / 2, RZ0 + 0.002), (2.0, RS, 0.004), band)
    for nm, x in (("W", RCX - RS / 2 + 0.002), ("E", RCX + RS / 2 - 0.002)):
        box(f"R_band_{nm}", (x, (RY0 + RY1) / 2, RZ0 + RS / 2), (0.004, RS, 2.0), band)
    C.ring("R_hub", (RCX, RY1 - 0.01, RZ0 + RS / 2), 0.95, 0.7, -0.04, red, axis="y")
    for nm, x in (("W", RCX - 1.05), ("E", RCX + 1.05)):
        box(f"R_lightline_{nm}", (x, (RY0 + RY1) / 2, RZ0 + 0.004), (0.05, RS, 0.008), cc.flat(f"MAT_LL{nm}", "#FFFFFF", emit="#FFE9CF", strength=5))
    C.area("R_fill", (RCX, (RY0 + RY1) / 2, RZ0 + RS - 0.2), (0, 0, -1), 14, 6.0, size_y=6.0, color="#F2F4FF")
    # ---- light: the sun shaft is the key; very low sky so the hall falls off into layered darks
    C.sky_world(1.3, elev=58, rot=190)
    C.sun((-0.14, -0.40, -0.90), 32.0, "#FFDDB0", angle=0.55)
    C.area("B_sky", (BX0 + 4, -1.8, H - 0.3), (0, 0, -1), 300, 2.4, size_y=2.4, color="#EAF0FF")
    C.point("B_exit_glow", (BX0 + 4, -3.4, 0.6), 80, "#FFC9A8", radius=0.6)
    # haze only along the shaft (a box aligned with the sun) -> clean darks elsewhere, no volume speckle
    from mathutils import Vector
    sd = Vector((-0.14, -0.40, -0.90)).normalized()
    top = Vector(((SKY[0] + SKY[1]) / 2, (SKY[2] + SKY[3]) / 2, H - 0.05))
    L = (H - 0.1) / -sd.z
    hz = C.haze_box("Haze", top + sd * (L / 2), (3.6, 3.6, L), 0.02, "#FFF1DE", 0.55)
    hz.rotation_euler = sd.to_track_quat("Z", "Y").to_euler()
    C._camera((0.6, -6.4, 1.65), (-0.6, 6.0, 3.4), 15.5)
    C.render(sc, exposure=0.5)


if __name__ == "__main__":
    build()
