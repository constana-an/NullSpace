#!/usr/bin/env python3
"""Art asset gate (Documentation/ArtBible/Blender_Asset_Pipeline.md, 2026-12-04).

Checks that what `Data/Styles/ArtParts.json` places can be generated from a clean checkout:
every referenced model (`<PartsFolder><model>.fbx`), its `.meta`, every `recipes` file and every texture a recipe names
exists and is in git. On 2026-12-03 a commit put 23 entries for untracked FBX into main; ArtParts throws on a missing
model, so every other worktree failed to generate the chapter-6 level and four sandboxes.

  python3 Tools/art_check.py            working tree: files on disk AND tracked or staged (Tools/verify.sh runs this)
  python3 Tools/art_check.py --staged   the index as it would be committed (run right before `git commit`)
  ART_CHECK=warn                        report but exit 0 (only to unblock a shared tree; fix the cause)

Exit 0 = clean, 1 = problems (each printed with the `git add` / fix it needs).
"""
import json
import os
import re
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MANIFEST = "Assets/_Project/Data/Styles/ArtParts.json"
PARTS = "Assets/_Project/Art/Models/Parts/"


def git(*args):
    return subprocess.run(["git", *args], cwd=ROOT, capture_output=True, text=True)


def in_index(path):
    return git("cat-file", "-e", f":{path}").returncode == 0


def read(path, staged):
    if staged:
        r = git("show", f":{path}")
        return r.stdout if r.returncode == 0 else None
    full = os.path.join(ROOT, path)
    return open(full, encoding="utf-8").read() if os.path.exists(full) else None


def models_and_recipes(node, models, recipes):
    if isinstance(node, dict):
        where = node.get("levelId") or node.get("style") or "?"
        if isinstance(node.get("model"), str):
            models.append((node["model"], where))
        if isinstance(node.get("recipes"), str):
            recipes.append((node["recipes"], where))
        for v in node.values():
            models_and_recipes(v, models, recipes)
    elif isinstance(node, list):
        for v in node:
            models_and_recipes(v, models, recipes)


def main():
    staged = "--staged" in sys.argv[1:]
    text = read(MANIFEST, staged)
    if text is None:
        print(f"[art_check] no {MANIFEST}{' in the index' if staged else ''}: nothing to check")
        return 0
    try:
        manifest = json.loads(text)
    except json.JSONDecodeError as e:
        print(f"[art_check] {MANIFEST}: invalid JSON ({e})")
        return 1

    models, recipes = [], []
    models_and_recipes(manifest, models, recipes)
    needed = {}  # path -> first entry that needs it
    for m, where in models:
        fbx = f"{PARTS}{m}.fbx"
        needed.setdefault(fbx, f"{where}: model {m}")
        needed.setdefault(fbx + ".meta", f"{where}: model {m}")
    for r, where in recipes:
        needed.setdefault(r, f"{where}: recipes")
        needed.setdefault(r + ".meta", f"{where}: recipes")
        body = read(r, staged)
        if body is None:
            continue
        for tex in sorted(set(re.findall(r'"baseMap"\s*:\s*"([^"]+)"', body))):
            p = os.path.normpath(os.path.join(os.path.dirname(r), tex)).replace(os.sep, "/")
            needed.setdefault(p, f"{where}: texture in {r}")
            needed.setdefault(p + ".meta", f"{where}: texture in {r}")

    missing, untracked = [], []
    for path, why in sorted(needed.items()):
        if staged:
            if not in_index(path):
                (untracked if os.path.exists(os.path.join(ROOT, path)) else missing).append((path, why))
        elif not os.path.exists(os.path.join(ROOT, path)):
            missing.append((path, why))
        elif not in_index(path):
            untracked.append((path, why))

    if not missing and not untracked:
        print(f"[art_check] ok: {len(models)} placement(s), {len(needed)} file(s) {'staged' if staged else 'tracked'}")
        return 0
    if missing:
        print(f"[art_check] MISSING ({len(missing)}): the generator throws on these (ArtParts: model missing)")
        for path, why in missing[:40]:
            print(f"  {path}   <- {why}")
    if untracked:
        print(f"[art_check] NOT IN GIT ({len(untracked)}): a commit of {MANIFEST} without them breaks every other checkout")
        for path, why in untracked[:40]:
            print(f"  {path}   <- {why}")
        print("  fix: git add these paths together with ArtParts.json (one commit), or remove the entries")
    if len(missing) + len(untracked) > 80:
        print("  (list truncated)")
    if os.environ.get("ART_CHECK") == "warn":
        print("[art_check] ART_CHECK=warn: not failing")
        return 0
    return 1


if __name__ == "__main__":
    sys.exit(main())
