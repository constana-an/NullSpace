"""A5 QA gate for compiled Boullee rooms (look-dev rules §3): the asset-qa plugin's qa_check on the exported shell.

  BOULLEE_QA_DIR=<tmp> Tools/Blender/ch5/boullee/compile_level.sh <levelId> [roomId ...]   (saves <tmp>/<level>_<room>.blend)
  Blender -b <tmp>/<level>_<room>.blend -P Tools/Blender/ch5/boullee/qa_room.py -- [--qa <asset-qa scripts dir>]

Two passes, one JSON line each ("QA_GEOMETRY" / "QA_LIGHTMAP"):
  geometry  the whole Shell, --profile game --eps 0.005, without UV checks: UV1 of vertex-lit faces stores their baked
            corner light (red, green), not coordinates, so "zero-area UV" there is by design
  lightmap  a copy of only the light-mapped faces (UV2.y = mode 0) with UV1 (the atlas) active: zero-area / overlap
The temporary .blend files are throw-away (never committed); delete the folder after the run.
"""
import glob
import json
import os
import sys

import bpy

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
qa_dir = argv[argv.index("--qa") + 1] if "--qa" in argv else sorted(glob.glob(os.path.expanduser(
    "~/.claude/plugins/cache/blender-agent-skills/blender-agent-skills/*/skills/blender-asset-qa/scripts")))[-1]
sys.path.insert(0, qa_dir)
import qa_check  # noqa: E402

shell = bpy.data.objects["Shell"]
# A8: a reveal dome's rings are checked in the closed pose, joined into the shell (seams, z-fighting, floating parts)
rings = [o for o in bpy.data.objects if o.name.startswith("DomeRing_")]
if rings:
    bpy.ops.object.select_all(action="DESELECT")
    for o in rings + [shell]:
        o.select_set(True)
    bpy.context.view_layer.objects.active = shell
    bpy.ops.object.join()
    shell = bpy.context.active_object
    print(f"QA_RINGS joined {len(rings)} rings into the shell (closed pose)")
for o in list(bpy.data.objects):
    if o is not shell:
        bpy.data.objects.remove(o)
geo = qa_check.run(objects=["Shell"], profile="game", eps=0.005, uv=False)
tris = sum(len(p.vertices) - 2 for p in shell.data.polygons)
print("QA_GEOMETRY " + json.dumps(dict(passed=geo["pass"], tris=tris, errors=geo["errors"], warnings=geo["warnings"])))

import bmesh  # noqa: E402
lm = shell.copy()
lm.data = shell.data.copy()
lm.name = lm.data.name = "LM"
bpy.context.scene.collection.objects.link(lm)
bm = bmesh.new()
bm.from_mesh(lm.data)
ids = bm.loops.layers.uv["Id"]
bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.loops[0][ids].uv.y > 0.5], context="FACES")
bm.to_mesh(lm.data)
bm.free()
lm.data.uv_layers.active = lm.data.uv_layers["Light"]
bpy.data.objects.remove(shell)
res = qa_check.run(objects=["LM"], profile="game", eps=0.005, uv=True)
uv_err = [e for e in res["errors"] if "UV" in e]
m = res["objects"]["LM"]
print("QA_LIGHTMAP " + json.dumps(dict(passed=not uv_err, faces=len(lm.data.polygons), errors=uv_err,
                                       overlap_pct=m.get("uv_overlap_pct"), coverage_pct=m.get("uv_coverage_pct"))))
