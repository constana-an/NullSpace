"""Direction A 「光匣」 round 2 — the ROTATABLE CUBE as an instrument, lit only by lights fixed to its shell.

Light design (all cube-fixed, so a bake in cube space stays correct after any ROTATE):
  * two continuous light lines in brass channels flank the safety band on all four band faces (floor, E, ceiling,
    W) -> two closed rings of light around the axis; they graze the concrete and leave the corners dark;
  * each axis end carries a machined bearing: red lacquer outer race, a glowing inner race, a bronze hub with a
    bolt circle and four engraved quarter marks (0 / 90 / 180 / 270 deg);
  * the twelve cube edges are framed with blackened-steel angles (it reads as one machined object).
The only other light is the warm spill from the hall through the connected Navy door behind the camera.

  --tilt DEG   render the shell mid-rotation (rotated about the axis; the camera / player stays level).
Headless: Blender -b --factory-startup -P Tools/Blender/ch1_redo/ch1r_A2_cube.py -- <out.png> [--preview] [--samples N] [--tilt DEG]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ch1r_common as C  # noqa: E402
from ch1r_common import box, cc, hexc, math_, mixrgb, node, ws_uv  # noqa: E402
from ch1r_A_concrete import concrete  # noqa: E402
from ch1r_A2_spawn import chevron_band  # noqa: E402
import bpy  # noqa: E402
from mathutils import Euler, Vector  # noqa: E402

S = 8.0
T = 0.3
AXZ = S / 2              # axis at x = 0, z = 4, along Y
D_S = (-1.1, 1.1)        # connected Navy door on the S face (behind the camera)
D_N = (1.5, 3.7)         # red corner door on the N face
TILT = float(C.argv[C.argv.index("--tilt") + 1]) if "--tilt" in C.argv else 0.0


def build():
    sc = C.reset()
    shell = []
    cw = concrete("MAT_Concrete_Cube", base="#9A9893")
    band = chevron_band("MAT_Band", 0.0, AXZ)
    red = cc.flat("MAT_Red_Lacquer", C.RED, rough=0.2, coat=0.8)
    navy = cc.flat("MAT_Steel_Navy", "#1E2236", rough=0.36, metal=0.6)
    steel = cc.flat("MAT_Steel_Black", "#1A1B1D", rough=0.42, metal=0.7)
    brass = cc.flat("MAT_Brass", "#C9A266", rough=0.28, metal=1.0)
    bronze = cc.flat("MAT_Bronze", "#8C6A44", rough=0.35, metal=1.0)
    light = cc.flat("MAT_LightLine", "#FFFFFF", emit="#FFEBD2", strength=9.0)
    race = cc.flat("MAT_LightRace", "#FFFFFF", emit="#FFE2C2", strength=9.0)
    sealed = concrete("MAT_Sealed", base="#8E8F92", panel=(2.2, 2.2), holes=False)

    def add(ob):
        shell.append(ob)
        return ob

    # faces (y from 0 to S); doors cut through S and N
    add(box("F", (0, S / 2, -T / 2), (S + 2 * T, S, T), cw))
    add(box("Cl", (0, S / 2, S + T / 2), (S + 2 * T, S, T), cw))
    add(box("W", (-S / 2 - T / 2, S / 2, S / 2), (T, S, S), cw))
    add(box("E", (S / 2 + T / 2, S / 2, S / 2), (T, S, S), cw))
    before = set(bpy.data.objects)
    cc.wall_with_holes("Sw", "y", 0.0, (-S / 2 - T, S / 2 + T), (-T, S + T), [(D_S[0], D_S[1], 0, 2.2)], cw, outward=-1, thickness=T)
    cc.wall_with_holes("Nw", "y", S, (-S / 2 - T, S / 2 + T), (-T, S + T), [(D_N[0], D_N[1], 0, 2.2)], cw, outward=1, thickness=T)
    shell += [o for o in bpy.data.objects if o not in before]
    # safety band (2 m) on floor / ceiling / E / W, flanked by light lines in brass channels
    add(box("Band_F", (0, S / 2, 0.002), (2.0, S, 0.004), band))
    add(box("Band_C", (0, S / 2, S - 0.002), (2.0, S, 0.004), band))
    for nm, x, sg in (("W", -S / 2, 1), ("E", S / 2, -1)):
        add(box(f"Band_{nm}", (x + sg * 0.002, S / 2, AXZ), (0.004, S, 2.0), band))
    for side in (-1, 1):
        o = 1.0 + 0.09
        # floor / ceiling lines run along Y at x = +-o
        for nm, z, sz in (("F", 0.0, 1), ("C", S, -1)):
            add(box(f"Chan_{nm}{side}", (side * o, S / 2, z + sz * 0.003), (0.12, S, 0.006), brass))
            add(box(f"Line_{nm}{side}", (side * o, S / 2, z + sz * 0.007), (0.05, S, 0.006), light))
        # wall lines run along Y at z = AXZ +- o
        for nm, x, sx in (("W", -S / 2, 1), ("E", S / 2, -1)):
            add(box(f"Chan_{nm}{side}", (x + sx * 0.003, S / 2, AXZ + side * o), (0.006, S, 0.12), brass))
            add(box(f"Line_{nm}{side}", (x + sx * 0.007, S / 2, AXZ + side * o), (0.006, S, 0.05), light))
    # bearings at both axis ends
    for nm, y, sg in (("S", 0.0, 1), ("N", S, -1)):
        if nm == "S":
            zc = AXZ
        else:
            zc = AXZ
        add(C.ring(f"Race_{nm}", (0, y, zc), 1.15, 0.86, 0.05 * sg, red, axis="y"))
        add(C.ring(f"Glow_{nm}", (0, y + sg * 0.01, zc), 0.86, 0.78, 0.035 * sg, race, axis="y"))
        add(C.ring(f"Inner_{nm}", (0, y, zc), 0.78, 0.42, 0.06 * sg, steel, axis="y"))
        add(C.cyl(f"Hub_{nm}", (0, y + sg * 0.08, zc), 0.42, 0.12, bronze, rot=(math.radians(90), 0, 0), verts=96))
        add(C.cyl(f"HubCap_{nm}", (0, y + sg * 0.15, zc), 0.16, 0.04, brass, rot=(math.radians(90), 0, 0), verts=64))
        for k in range(8):
            a = 2 * math.pi * k / 8
            add(C.cyl(f"Bolt_{nm}{k}", (0.3 * math.cos(a), y + sg * 0.145, zc + 0.3 * math.sin(a)), 0.03, 0.02, steel, rot=(math.radians(90), 0, 0), verts=16))
        for k in range(4):
            a = math.pi / 2 * k
            r = 1.32
            add(box(f"Quarter_{nm}{k}", (r * math.cos(a), y + sg * 0.004, zc + r * math.sin(a)), (0.05, 0.008, 0.28), brass,
                    rot=(0, -a + math.pi / 2, 0)))
    # blackened-steel angle on all 12 edges
    e = 0.14
    for x in (-S / 2, S / 2):
        for z in (0.0, S):
            add(box(f"EdgeY_{x}_{z}", (x - math.copysign(e / 2, x) + math.copysign(0, x), S / 2, z + (e / 2 if z == 0 else -e / 2)), (e, S, e), steel))
    for y in (0.0, S):
        for z in (0.0, S):
            add(box(f"EdgeX_{y}_{z}", (0, y + (e / 2 if y == 0 else -e / 2), z + (e / 2 if z == 0 else -e / 2)), (S, e, e), steel))
        for x in (-S / 2, S / 2):
            add(box(f"EdgeZ_{y}_{x}", (x - math.copysign(e / 2, x), y + (e / 2 if y == 0 else -e / 2), S / 2), (e, e, S), steel))
    # doors
    before = set(bpy.data.objects)
    C.door_frame("DF_S", "y", 0.0 - T / 2, D_S[0], D_S[1], 0, 1, navy, depth=T + 0.06, face=0.1)
    C.door_frame("DF_N", "y", S + T / 2, D_N[0], D_N[1], 0, -1, red, depth=T + 0.06, face=0.1)
    box("Mem_N", ((D_N[0] + D_N[1]) / 2, S + 0.06, 1.1), (2.2, 0.04, 2.2), sealed)
    box("Mem_S", (0, -T + 0.01, 1.1), (2.2, 0.01, 2.2), C.membrane_lit())
    shell += [o for o in bpy.data.objects if o not in before]
    # hall spill through the connected door (stays with the world, i.e. NOT on the shell)
    C.area("HallSpill", (0, -0.5, 1.1), (0, 1, 0.15), 160, 2.0, size_y=2.0, color="#FFD8A8")
    C.sky_world(0.0, color="#000000")
    # mid-rotation: rotate every shell object about the axis (Y through x=0, z=AXZ)
    if TILT:
        piv = Vector((0, 0, AXZ))
        rot = Euler((0, math.radians(TILT), 0)).to_matrix().to_4x4()
        from mathutils import Matrix
        M = Matrix.Translation(piv) @ rot @ Matrix.Translation(-piv)
        bpy.context.view_layer.update()
        for o in set(shell):
            o.matrix_world = M @ o.matrix_world
    C._camera((-2.6, 1.0, 1.65), (0.5, 8.0, 3.0), 15.5)
    C.render(sc, exposure=0.0)


if __name__ == "__main__":
    build()
