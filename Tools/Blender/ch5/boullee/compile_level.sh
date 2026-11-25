#!/bin/bash
# Compile rooms of a level with the Boullee room compiler (chapter 5, Boullee_v1).
#   Tools/Blender/ch5/boullee/compile_level.sh <levelId> [roomId ...]      (no rooms = every room that neither rotates nor scales)
# Output: Assets/_Project/Art/CompiledBoullee/<levelId>/<roomId>/{Room.fbx, Light.exr, manifest.json}.
# Env: BOULLEE_DENSITY (texels/m, default 16), BOULLEE_SAMPLES (default 512), BLENDER, BLENDER_LOCK.
# Textures (shared, not per room): Tools/Blender/ch5/boullee/gen_textures.sh.
set -euo pipefail
cd "$(dirname "$0")/../../../.."
LEVEL="$1"; shift || true
JSON="Assets/_Project/Data/Levels/$LEVEL.json"
BLENDER="${BLENDER:-/Applications/Blender.app/Contents/MacOS/Blender}"
LOCK="${BLENDER_LOCK:-${TMPDIR:-/tmp}/nullspace-blender.lock}"
run() { lockf -k "$LOCK" perl -e 'alarm 3600; exec @ARGV' "$BLENDER" -b --factory-startup -P "$@"; }
if [ $# -gt 0 ]; then ROOMS="$*"; else
  ROOMS=$(python3 -c "import json,sys; print(' '.join(r['roomId'] for r in json.load(open(sys.argv[1]))['rooms'] if not (r.get('rotation') or {}).get('allowedAxes') and not r.get('scale')))" "$JSON")
fi
for R in $ROOMS; do
  run Tools/Blender/ch5/boullee/compile_boullee_room.py -- "$JSON" "$R" --density "${BOULLEE_DENSITY:-16}" --samples "${BOULLEE_SAMPLES:-512}" 2>&1 \
    | grep -E "^(COMPILED|ATLAS|BAKE|Error|Traceback)|rror:|  File " || { echo "compile failed: $R"; exit 1; }
done
