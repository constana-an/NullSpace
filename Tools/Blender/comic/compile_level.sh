#!/bin/bash
# Compile every room of a level with the comic room compiler (chapter 3, Comic_v2), plus the level's exterior.
#   Tools/Blender/comic/compile_level.sh <levelId> [roomId ...]
# Output: Assets/_Project/Art/CompiledComic/<levelId>/<roomId>/{Room.fbx, Light.png, manifest.json}, .../Exterior/.
# Select the look with NULLSPACE_STYLE_OVERRIDE=<levelId>=Comic_v2 when generating scenes.
set -euo pipefail
cd "$(dirname "$0")/../../.."
LEVEL="$1"; shift || true
JSON="Assets/_Project/Data/Levels/$LEVEL.json"
BLENDER="${BLENDER:-/Applications/Blender.app/Contents/MacOS/Blender}"
LOCK="${BLENDER_LOCK:-/private/tmp/claude-501/-Users-shijiean-Dev-NullSpace/ec6a3163-28a5-41f0-9022-fc5073cfe0f2/scratchpad/blender.lock}"
run() { lockf -k "$LOCK" perl -e 'alarm 3600; exec @ARGV' "$BLENDER" -b --factory-startup -P "$@"; }
if [ $# -gt 0 ]; then ROOMS="$*"; else
  ROOMS=$(python3 -c "import json,sys; print(' '.join(r['roomId'] for r in json.load(open(sys.argv[1]))['rooms'] if str(r.get('type','')).lower() != 'exterior'))" "$JSON")
fi
for R in $ROOMS; do
  run Tools/Blender/comic/compile_comic_room.py -- "$JSON" "$R" 2>&1 | grep -E "^(COMPILED|ATLAS|Error|Traceback)|rror:" || { echo "compile failed: $R"; exit 1; }
done
if [ -f Tools/Blender/comic/compile_comic_exterior.py ]; then
  run Tools/Blender/comic/compile_comic_exterior.py -- "$JSON" 2>&1 | grep -E "^(COMPILED|Error|Traceback)|rror:" || { echo "exterior failed"; exit 1; }
fi
