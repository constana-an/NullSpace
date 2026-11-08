"""Ablation: hero shot as rendered vs the same with diffuse-only paper (no specular / sheen / SSS).
Blender -b --factory-startup -P Tools/Blender/hero/tools/diffuse_only_test.py -- <shot> <out.png> <full|diffuse>"""
import os, sys
HERE = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
sys.path.insert(0, HERE)
a = sys.argv[sys.argv.index("--") + 1:]
shot, out, mode = a[0], a[1], a[2]
sys.argv = [sys.argv[0], "--", shot, out, "--preview", "--samples", "96"]
import bpy, build_hero, materials
orig = materials.palette
def patched():
    P = orig()
    if mode == "diffuse":
        for m in bpy.data.materials:
            if m.use_nodes and "Principled BSDF" in m.node_tree.nodes:
                b = m.node_tree.nodes["Principled BSDF"]
                b.inputs["Specular IOR Level"].default_value = 0.0
                b.inputs["Sheen Weight"].default_value = 0.0
                b.inputs["Subsurface Weight"].default_value = 0.0
    return P
materials.palette = patched
build_hero.materials.palette = patched
build_hero.main()
