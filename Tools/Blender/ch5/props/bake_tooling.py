"""c5-look3 (H1 mirror dais, user 2026-11-29): a hand-tooled stone surface as a trim map, made in Blender the same way
as the Boullee trim maps (boullee/gen_textures.py): a procedural height (shader nodes) baked with Cycles (EMIT) onto a
unit plane, then turned into a normal + micro AO map.

  Blender -b --factory-startup -P Tools/Blender/ch5/props/bake_tooling.py -- [--out Assets/_Project/Art/Textures/Boullee]

TEX_Boullee_Tooled_N.png  1024, tiles every TOOL_REPEAT metres: RG normal (OpenGL, Y+ = +v), B micro AO, linear data
(imported linear like every *_N.png). The surface: patches (Voronoi cells, about 9 cm) of parallel chisel strokes
about 1.1 cm apart, each patch at its own angle (one of four, around the mason's diagonal), stroke depth broken up by
noise, and a fine peck under it. The stroke directions are integer wave vectors over one repeat, so the map tiles.
Read by SHD_Boullee_Prop on faces with surface mode 3 (build_props.py TOOLED): the geometry stays flat.
"""
import math
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "boullee"))
import gen_textures as GT   # noqa: E402  (NT, bake_socket, box_blur_periodic, save_png)

ROOT = os.path.abspath(os.path.join(HERE, "../../../.."))
RES = 1024
TOOL_REPEAT = 0.6            # metres per repeat (SHD_Boullee_Prop _ToolTile = 1 / this)
DEPTH = 0.0016               # metres between the face and a stroke's bottom
PATCH = 0.09                 # metres across a tooled patch
# stroke wave vectors (cycles per repeat along u, v): |k| ~ 54.5 = 1.1 cm spacing; angles about 35, 55, 75, 100 deg
WAVES = [(45, 31), (31, 45), (14, 53), (-9, 54)]


def voronoi_cells(g, u, v, feature, seed=0.0):
    """Seamless Voronoi over one repeat (4D on a torus): the cell's random colour (r, g)."""
    r = 1.0 / (2 * math.pi * feature)
    cu, su = g.mul(g.m("COSINE", g.mul(u, 2 * math.pi)), r), g.mul(g.m("SINE", g.mul(u, 2 * math.pi)), r)
    cv, sv = g.mul(g.m("COSINE", g.mul(v, 2 * math.pi)), r), g.mul(g.m("SINE", g.mul(v, 2 * math.pi)), r)
    comb = g.nt.nodes.new("ShaderNodeCombineXYZ")
    g._in(comb, 0, cu)
    g._in(comb, 1, su)
    g._in(comb, 2, cv)
    vo = g.nt.nodes.new("ShaderNodeTexVoronoi")
    vo.voronoi_dimensions = "4D"
    vo.inputs["Scale"].default_value = 1.0
    vo.inputs["Randomness"].default_value = 0.9
    g.nt.links.new(comb.outputs[0], vo.inputs["Vector"])
    g._in(vo, vo.inputs.find("W"), g.add(sv, seed))
    sep = g.nt.nodes.new("ShaderNodeSeparateColor")
    g.nt.links.new(vo.outputs["Color"], sep.inputs[0])
    return sep.outputs[0], sep.outputs[1]


def tooled(g):
    u, v = g.u, g.v
    pick, phase = voronoi_cells(g, u, v, PATCH / TOOL_REPEAT)
    groove = 0.0
    n = len(WAVES)
    for k, (i, j) in enumerate(WAVES):
        s = g.fract(g.add(g.add(g.mul(u, float(i)), g.mul(v, float(j))), phase))
        d = g.mn(s, g.sub(1.0, s))                                   # 0 at the stroke's bottom, 0.5 between strokes
        gk = g.sub(1.0, g.sstep(0.05, 0.30, d))
        lo, hi = k / n, (k + 1) / n
        inside = g.mul(g.m("GREATER_THAN", pick, lo - 1e-4), g.m("LESS_THAN", pick, hi))
        groove = g.add(groove, g.mul(gk, inside)) if not isinstance(groove, float) else g.mul(gk, inside)
    # strokes are struck, not ruled: depth varies along them, some fade out
    depth = g.add(0.35, g.mul(0.65, g.sstep(0.35, 0.65, g.torus_noise(u, v, 1.0, 1.0, 0.035 / TOOL_REPEAT, 2.0, 0.5, 3.0))))
    peck = g.torus_noise(u, v, 1.0, 1.0, 0.004 / TOOL_REPEAT, 2.0, 0.6, 7.0)
    h = g.sub(1.0, g.add(g.mul(g.mul(groove, depth), 0.85), g.mul(peck, 0.15)))
    return {"height": h}


def main():
    import numpy as np
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = os.path.abspath(argv[argv.index("--out") + 1]) if "--out" in argv else os.path.join(ROOT, "Assets/_Project/Art/Textures/Boullee")
    os.makedirs(out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.samples = 4
    sc.cycles.use_denoising = False
    bpy.ops.mesh.primitive_plane_add(size=1.0)
    plane = bpy.context.active_object
    mat = bpy.data.materials.new("Tooled")
    mat.use_nodes = True
    g = GT.NT(mat)
    parts = tooled(g)
    plane.data.materials.append(mat)
    hgt = GT.bake_socket(sc, plane, g, mat, parts["height"], RES, "Tooled_z")
    h = hgt * DEPTH
    step = TOOL_REPEAT / RES
    dhx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / (2 * step)
    dhy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / (2 * step)
    nrm_v = np.stack([-dhx, -dhy, np.ones_like(h)], axis=2)
    nrm_v /= np.linalg.norm(nrm_v, axis=2, keepdims=True)
    cav = np.clip(GT.box_blur_periodic(h, 3) - h, 0, None)
    ao = 1.0 - 0.30 * np.clip(cav / (0.4 * DEPTH), 0, 1)
    rgba = np.ones((RES, RES, 4), np.float32)
    rgba[..., 0] = nrm_v[..., 0] * 0.5 + 0.5
    rgba[..., 1] = nrm_v[..., 1] * 0.5 + 0.5
    rgba[..., 2] = ao
    # seam check: the map must tile (first and last columns / rows continue each other)
    seam = float(max(np.abs(hgt[:, 0] - hgt[:, -1]).mean(), np.abs(hgt[0, :] - hgt[-1, :]).mean()))
    inner = float(np.abs(hgt[:, 1:] - hgt[:, :-1]).mean())
    tilt = np.degrees(np.arccos(np.clip(nrm_v[..., 2], -1, 1)))
    path = os.path.join(out, "TEX_Boullee_Tooled_N.png")
    GT.save_png(path, rgba, RES, "Tooled_n")
    print(f"TOOLED {RES}: height {float(hgt.min()):.2f}-{float(hgt.max()):.2f}, tilt mean {float(tilt.mean()):.1f} max "
          f"{float(tilt.max()):.0f} deg, AO min {float(ao.min()):.2f} mean {float(ao.mean()):.3f}, seam {seam:.4f} vs "
          f"neighbour {inner:.4f} -> {path}")


if __name__ == "__main__":
    main()
