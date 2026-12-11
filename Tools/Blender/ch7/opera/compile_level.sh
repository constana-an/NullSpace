#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/../../../.."
if [[ $# -lt 1 ]]; then
  echo '用法：compile_level.sh <levelId> [roomId ...]' >&2
  exit 2
fi
level="$1"
shift
dir=Tools/Blender/ch7/opera
json="Assets/_Project/Data/Levels/$level.json"
blender="${BLENDER:-/Applications/Blender.app/Contents/MacOS/Blender}"
lock="${TMPDIR:-/tmp}/nullspace-blender.lock"
hashes="$(python3 "$dir/ohash.py" "$json" --all)"
if [[ $# -eq 0 ]]; then
  # 房间 ID 均为单词，每行从 ohash 取第一列。
  set -- $(awk '{print $1}' <<< "$hashes")
fi
for room in "$@"; do
  hash="$(awk -v room="$room" '$1 == room {print $2}' <<< "$hashes")"
  if [[ -z "$hash" ]]; then
    echo "未知房间 $room" >&2
    exit 2
  fi
  out="Assets/_Project/Art/CompiledOpera/$level/$room"
  if [[ "${FORCE:-0}" != 1 && -s "$out/Room.fbx" && -s "$out/Light.exr" && -s "$out/manifest.json" ]]; then
    current="$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1]))["hash"])' "$out/manifest.json" || true)"
    if [[ "$hash" == "$current" ]]; then
      echo "FRESH $room"
      continue
    fi
  fi
  lockf -k "$lock" "$blender" -b --factory-startup --python-exit-code 1 \
    -P "$dir/compile_opera_room.py" -- "$json" "$room" "$hash"
done
