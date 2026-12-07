#!/bin/bash
# Compile a level's SnowInn_v1 assets (chapter 6): every non-exterior room + the exterior.
#   Tools/Blender/ch6/inn/compile_level.sh <levelId> [roomId|Exterior ...]
# Output: Assets/_Project/Art/CompiledSnowInn/<levelId>/<roomId>/{Room.fbx, Light.exr, manifest.json}
#         Assets/_Project/Art/CompiledSnowInn/<levelId>/Exterior/{Exterior.fbx, Light.exr, manifest.json}
# Env: INN_DENSITY (room texels/m, default 20), INN_EXT_DENSITY (default 12), INN_SAMPLES (rooms, 256),
#      INN_EXT_SAMPLES (exterior, 128), BLENDER, BLENDER_LOCK. Fresh assets (manifest hash = ihash.py) are skipped;
#      FORCE=1 recompiles them. Shared textures: Blender -b --factory-startup -P Tools/Blender/ch6/inn/gen_textures.py
set -euo pipefail
cd "$(dirname "$0")/../../../.."
LEVEL="$1"; shift || true
JSON="Assets/_Project/Data/Levels/$LEVEL.json"
BLENDER="${BLENDER:-/Applications/Blender.app/Contents/MacOS/Blender}"
LOCK="${BLENDER_LOCK:-${TMPDIR:-/tmp}/nullspace-blender.lock}"
run() { lockf -k "$LOCK" perl -e 'alarm 3600; exec @ARGV' "$BLENDER" -b --factory-startup -P "$@"; }
if [ $# -gt 0 ]; then TARGETS="$*"; else
  TARGETS=$(python3 - "$JSON" <<'PY'
import json, sys
level = json.load(open(sys.argv[1]))
rooms = [r["roomId"] for r in level["rooms"] if r.get("type", "Room").lower() != "exterior"]
ext = any(r.get("type", "").lower() == "exterior" for r in level["rooms"])
print(" ".join(rooms + (["Exterior"] if ext else [])))
PY
)
fi
for R in $TARGETS; do
  # 先验可选编译器的源码指纹，不能让缓存掩盖过期配置。
  ROOM_COMPILER=""
  if [ "$LEVEL" = "Level_C6_SnowInn" ] && [ "$R" = "Room_POND" ]; then
    ROOM_COMPILER=$(python3 Tools/Blender/ch6/inn/compile_pond_e4.py --select "$JSON" "$R")
  elif [ "$R" != "Exterior" ]; then
    ROOM_COMPILER=$(python3 Tools/Blender/ch6/inn/compile_inn_room_options.py --select "$JSON" "$R")
  fi
  M="Assets/_Project/Art/CompiledSnowInn/$LEVEL/$R/manifest.json"
  if [ -z "${FORCE:-}" ] && [ -f "$M" ] && [ "$(python3 -c "import json;print(json.load(open('$M'))['hash'])")" = "$(python3 Tools/Blender/ch6/inn/ihash.py "$JSON" "$R")" ]; then
    echo "FRESH $R"; continue
  fi
  LOG="${TMPDIR:-/tmp}/inn_compile_$$.txt"
  if [ "$R" = "Exterior" ]; then
    run Tools/Blender/ch6/inn/compile_inn_exterior.py -- "$JSON" --density "${INN_EXT_DENSITY:-12}" --samples "${INN_EXT_SAMPLES:-128}" 2>&1 \
      | grep -E "^(COMPILED|Error|Traceback)|rror:|  File " | tee "$LOG" || true
  else
    run "Tools/Blender/ch6/inn/$ROOM_COMPILER" -- "$JSON" "$R" --density "${INN_DENSITY:-20}" --samples "${INN_SAMPLES:-256}" 2>&1 \
      | grep -E "^(COMPILED|Error|Traceback)|rror:|  File " | tee "$LOG" || true
  fi
  grep -q "^COMPILED" "$LOG" || { echo "compile failed: $R"; exit 1; }
done
