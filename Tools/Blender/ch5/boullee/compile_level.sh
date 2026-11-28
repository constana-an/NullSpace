#!/bin/bash
# Compile rooms of a level with the Boullee room compiler (chapter 5, Boullee_v1).
#   Tools/Blender/ch5/boullee/compile_level.sh <levelId> [roomId ...]      (no rooms: a sandbox = every room that neither rotates nor scales; a level = its BoulleeRooms.json entries)
# Output: Assets/_Project/Art/CompiledBoullee/<levelId>/<roomId>/{Room.fbx, Light.exr, manifest.json}.
# Env: BOULLEE_DENSITY (texels/m, default 16), BOULLEE_SAMPLES (default 512), BLENDER, BLENDER_LOCK.
#      Rooms whose manifest hash already matches their inputs (bhash.py; run-time rooms bdynhash.py) are skipped ("FRESH <room>"); FORCE=1
#      recompiles them anyway (e.g. after changing BOULLEE_SAMPLES / density, which are not hashed).
# Textures (shared, not per room): Tools/Blender/ch5/boullee/gen_textures.sh.
set -euo pipefail
cd "$(dirname "$0")/../../../.."
LEVEL="$1"; shift || true
JSON="Assets/_Project/Data/Levels/$LEVEL.json"
BLENDER="${BLENDER:-/Applications/Blender.app/Contents/MacOS/Blender}"
LOCK="${BLENDER_LOCK:-${TMPDIR:-/tmp}/nullspace-blender.lock}"
run() { lockf -k "$LOCK" perl -e 'alarm 3600; exec @ARGV' "$BLENDER" -b --factory-startup -P "$@"; }
if [ $# -gt 0 ]; then ROOMS="$*"; else
  # sandboxes: every room that neither rotates nor scales (+ entries); a real level (C5M, made room by room): only the
  # rooms with an entry in BoulleeRooms.json, including <roomId>@<variant> looks (e.g. Room_H1@Night)
  ROOMS=$(python3 - "$JSON" "$LEVEL" <<'PY'
import json, sys
level = json.load(open(sys.argv[1]))
entries = [e["roomId"] for e in json.load(open("Assets/_Project/Data/Styles/BoulleeRooms.json"))["rooms"] if e.get("levelId") == sys.argv[2]]
rooms = [] if not sys.argv[2].startswith("Sandbox_") else [
    r["roomId"] for r in level["rooms"] if not (r.get("rotation") or {}).get("allowedAxes") and not r.get("scale")]
print(" ".join(rooms + [e for e in entries if e not in rooms]))
PY
)
fi
fresh() {  # $1 = room: true when its manifest's hash equals the current input hash
  python3 - "$JSON" "$LEVEL" "$1" <<'PY'
import json, os, sys
sys.path.insert(0, "Tools/Blender/ch5/boullee")
import bdynhash
level_json, level, room = sys.argv[1:4]
m = f"Assets/_Project/Art/CompiledBoullee/{level}/{room}/manifest.json"
ok = os.path.exists(m) and json.load(open(m)).get("hash") == bdynhash.input_hash(level_json, room)
sys.exit(0 if ok else 1)
PY
}
for R in $ROOMS; do
  if [ -z "${FORCE:-}" ] && fresh "$R"; then echo "FRESH $R"; continue; fi
  # C5M (2026-11-27): rooms whose entry has a run-time form ("rt...": scaling / rotatable rooms) -> bdynamic.py
  SCRIPT=compile_boullee_room.py
  python3 -c "import sys; sys.path.insert(0, 'Tools/Blender/ch5/boullee'); import bdynhash; sys.exit(0 if bdynhash.dynamic_form('$LEVEL', '$R') else 1)" && SCRIPT=compile_dynamic_room.py
  run Tools/Blender/ch5/boullee/$SCRIPT -- "$JSON" "$R" --density "${BOULLEE_DENSITY:-16}" --samples "${BOULLEE_SAMPLES:-512}" 2>&1 \
    | grep -E "^(COMPILED|ATLAS|BAKE|Error|Traceback)|rror:|  File " | tee "${TMPDIR:-/tmp}/boullee_compile_$$.txt" || true
  grep -q "^COMPILED" "${TMPDIR:-/tmp}/boullee_compile_$$.txt" || { echo "compile failed: $R"; exit 1; }
done
