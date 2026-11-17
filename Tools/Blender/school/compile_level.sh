#!/bin/bash
# Compile rooms of a level with the school room compiler (chapter 4, School_v1), plus the level's exterior.
#   Tools/Blender/school/compile_level.sh <levelId> [roomId ...]      (no rooms = every room)
# Output: Assets/_Project/Art/CompiledSchool/<levelId>/<roomId>/{Room.fbx, Light.exr, manifest.json}, .../Exterior/.
# Env: SCHOOL_DENSITY (texels/m, default 16), SCHOOL_SAMPLES (default 512), SCHOOL_NO_EXTERIOR=1.
set -euo pipefail
cd "$(dirname "$0")/../../.."
LEVEL="$1"; shift || true
JSON="Assets/_Project/Data/Levels/$LEVEL.json"
BLENDER="${BLENDER:-/Applications/Blender.app/Contents/MacOS/Blender}"
LOCK="${BLENDER_LOCK:-/private/tmp/claude-501/-Users-shijiean-Dev-NullSpace/ec6a3163-28a5-41f0-9022-fc5073cfe0f2/scratchpad/blender.lock}"
run() { lockf -k "$LOCK" perl -e 'alarm 3600; exec @ARGV' "$BLENDER" -b --factory-startup -P "$@"; }
if [ $# -gt 0 ]; then ROOMS="$*"; else
  # exterior cells (the playground) are drawn by the exterior compiler, not as rooms
  ROOMS=$(python3 -c "import json,sys; print(' '.join(r['roomId'] for r in json.load(open(sys.argv[1]))['rooms'] if r.get('type', 'Room').lower() != 'exterior'))" "$JSON")
fi
python3 Tools/Blender/school/font_instances.py || { echo "lettering sources missing (LocalFonts/)"; exit 1; }
ARGS=(--density "${SCHOOL_DENSITY:-16}" --samples "${SCHOOL_SAMPLES:-4096}")
for R in $ROOMS; do
  run Tools/Blender/school/compile_school_room.py -- "$JSON" "$R" "${ARGS[@]}" 2>&1 | grep -E "^(COMPILED|ATLAS|BAKE|Error|Traceback)|rror:" || { echo "compile failed: $R"; exit 1; }
done
if [ -z "${SCHOOL_NO_EXTERIOR:-}" ] && [ -f Tools/Blender/school/compile_school_exterior.py ]; then
  run Tools/Blender/school/compile_school_exterior.py -- "$JSON" 2>&1 | grep -E "^(COMPILED|Error|Traceback)|rror:" || { echo "exterior failed"; exit 1; }
fi
