"""NULL SPACE asset gate, Blender side (Documentation/ArtBible/Blender_Asset_Pipeline.md §5, 2026-12-04).

Runs the blender-asset-qa plugin's qa_check (z-fighting, floating parts, normals, scale, UVs, materials) on each FBX
as Unity will import it, plus the project rules the plugin does not know:
  - no text baked into meshes (FONT objects, text-like names): sign text is runtime UiText (bilingual UI)
  - no collision meshes (UCX_/collider names): collision stays in the level JSON / generator
  - texture use: a part with only flat-colour materials is flagged (quality bar = chapter 5: albedo map or bake)
  - a second UV set when the part is meant for a lightmap bake
  - size / triangle report, and the lowest point vs. the origin (floor parts sit on z = 0)

Usage (one asset per FBX; a pack = several FBX):
  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 \
      -P Tools/Blender/qa/nullspace_asset_qa.py -- --fbx A.fbx B.fbx [--blend Source.blend] \
      [--max-tris 20000] [--eps 0.001] [--expect-lightmap-uv] [--out QA.json]
Exit code 1 when any error is found (plugin errors included). Warnings must be fixed or justified in the handoff.
"""
import argparse
import glob
import json
import os
import re
import sys

import bpy

TEXTY = re.compile(r"(^|[_\-. ])(text|txt|label|letter|glyph|font|caption|sign_?text|lettering)([_\-. 0-9]|$)", re.I)
COLLIDER = re.compile(r"^(UCX|UBX|UCP|USP)_|collider|collision", re.I)


def plugin_qa():
    roots = sorted(glob.glob(os.path.expanduser(
        "~/.claude/plugins/cache/blender-agent-skills/blender-agent-skills/*/skills/blender-asset-qa/scripts")))
    if not roots:
        return None
    sys.path.insert(0, roots[-1])
    import qa_check  # noqa: E402
    return qa_check


def args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--fbx", nargs="+", default=[])
    p.add_argument("--blend")
    p.add_argument("--max-tris", type=int, default=20000)
    p.add_argument("--eps", type=float, default=0.001)
    p.add_argument("--expect-lightmap-uv", action="store_true")
    p.add_argument("--out")
    return p.parse_args(argv)


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def tris(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def textured(mat):
    if not mat or not mat.node_tree:
        return False
    return any(n.type == "TEX_IMAGE" and n.image for n in mat.node_tree.nodes) or \
        any(n.type in {"VERTEX_COLOR", "ATTRIBUTE"} for n in mat.node_tree.nodes)


def check_fbx(path, a, qa):
    clear()
    bpy.ops.import_scene.fbx(filepath=os.path.abspath(path))
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    errors, warnings = [], []
    if not meshes:
        return {"file": path, "pass": False, "errors": ["no mesh objects"], "warnings": []}

    total = sum(tris(o) for o in meshes)
    if total > a.max_tris:
        errors.append(f"{total} triangles > budget {a.max_tris}")
    for o in meshes:
        for n in (o.name, o.data.name):
            if COLLIDER.search(n):
                errors.append(f"{o.name}: collision mesh in a visual part (collision stays in level JSON)")
            if TEXTY.search(n):
                warnings.append(f"{o.name}: name looks like baked text; sign text must be runtime UiText")
        if len(o.data.uv_layers) == 0:
            errors.append(f"{o.name}: no UV")
        elif a.expect_lightmap_uv and len(o.data.uv_layers) < 2:
            warnings.append(f"{o.name}: no second UV set for the lightmap bake")
    mats = {m for o in meshes for m in o.data.materials if m}
    if mats and not any(textured(m) for m in mats):
        warnings.append(f"flat colour only ({len(mats)} material(s), no texture / vertex colour): below the chapter-5 bar")

    lo = min((o.matrix_world @ v.co).z for o in meshes for v in o.data.vertices)
    hi = max((o.matrix_world @ v.co).z for o in meshes for v in o.data.vertices)
    xs = [(o.matrix_world @ v.co).x for o in meshes for v in o.data.vertices]
    ys = [(o.matrix_world @ v.co).y for o in meshes for v in o.data.vertices]

    plugin = None
    if qa is None:
        warnings.append("blender-asset-qa plugin not found: z-fighting / floating / normals NOT checked")
    else:
        plugin = qa.run(objects=[o.name for o in meshes], profile="game", eps=a.eps)
        errors += [f"qa_check: {e}" for e in plugin.get("errors", [])]
        warnings += [f"qa_check: {w}" for w in plugin.get("warnings", [])]

    return {"file": path, "pass": not errors, "triangles": total,
            "size_m": [round(max(xs) - min(xs), 3), round(max(ys) - min(ys), 3), round(hi - lo, 3)],
            "lowest_z": round(lo, 4), "materials": sorted(m.name for m in mats),
            "errors": errors, "warnings": warnings}


def check_blend(path):
    bpy.ops.wm.open_mainfile(filepath=os.path.abspath(path))
    fonts = [o.name for o in bpy.data.objects if o.type == "FONT"]
    return {"file": path, "pass": True, "errors": [],
            "warnings": [f"FONT object '{n}' in the source: it must not be exported (text is runtime UiText)" for n in fonts]}


def main():
    a = args()
    qa = plugin_qa()
    results = []
    if a.blend:
        results.append(check_blend(a.blend))
    for f in a.fbx:
        results.append(check_fbx(f, a, qa))
    ok = all(r["pass"] for r in results)
    for r in results:
        print(f"[asset_qa] {'PASS' if r['pass'] else 'FAIL'} {r['file']}"
              + (f"  tris={r['triangles']} size={r['size_m']} lowest_z={r['lowest_z']}" if "triangles" in r else ""))
        for e in r["errors"]:
            print(f"    ERROR {e}")
        for w in r["warnings"]:
            print(f"    warn  {w}")
    if a.out:
        with open(a.out, "w", encoding="utf-8") as fh:
            json.dump({"pass": ok, "results": results}, fh, indent=2, ensure_ascii=False)
    print(f"[asset_qa] {'ALL PASS' if ok else 'FAILED'} ({len(results)} file(s))")
    sys.exit(0 if ok else 1)


main()
