#!/bin/bash
# Fixed-camera before / after / reference triptychs for an art brief (Documentation/ArtBible/Blender_Asset_Pipeline.md §4).
#
#   Tools/art_shots.sh <shots.json> [--before '<ArtParts model regex>' | --before-dir <dir>] [--ref <image>] [--out <dir>]
#
#   shots.json   brief camera file: {"level": "...", "width": 1600, "height": 900, "shots": [
#                  {"name": "bath_door", "room": "Room_BATH", "local": true, "eye": {"x":0,"y":1.6,"z":-3}, "yaw": 0,
#                   "pitch": 0, "ref": "Screenshots/c5_r3/....png"}, ...]}
#                (eye 1.6 m = player eye height; "local" = room frame, origin floor-top centre, yaw 0 = +Z / North)
#   --before     regex of ArtParts `model` values to leave out for the "before" pass (e.g. '^SnowInnEngawa').
#                Without it there is no before column.
#   --before-dir use earlier captures as the before column instead (e.g. a baseline taken with --out <dir>/baseline
#                before any change: <dir>/baseline/after/*.png). For work that is not ArtParts (compiled rooms).
#   --ref        default reference image (chapter-5 bar) for shots without their own "ref".
#   --out        default Screenshots/art_shots/<shots file name>/
#
# Output: <out>/after/<name>.png, <out>/before/<name>.png, <out>/<name>_compare.jpg (before | after | reference).
# Unity must not have this project open. Takes the verify lock (Logs/.verify.lock) like verify.sh.
set -u
cd "$(dirname "$0")/.." || exit 1
export PATH="$HOME/.unity/bin:$PATH" UNITY_NON_INTERACTIVE=1 UNITY_NO_BANNER=1 UNITY_NO_CONSENT_PROMPT=1
t(){ perl -e 'alarm shift; exec @ARGV' "$@" </dev/null; }

SHOTS="${1:-}"; shift || true
[ -f "$SHOTS" ] || { echo "[art_shots] usage: Tools/art_shots.sh <shots.json> [--before regex] [--ref img] [--out dir]"; exit 64; }
BEFORE=""; BEFORE_DIR=""; REF=""; OUT="Screenshots/art_shots/$(basename "$SHOTS" .json)"
while [ $# -gt 0 ]; do
  case "$1" in
    --before) BEFORE="$2"; shift 2 ;;
    --before-dir) BEFORE_DIR="$2"; shift 2 ;;
    --ref) REF="$2"; shift 2 ;;
    --out) OUT="$2"; shift 2 ;;
    *) echo "[art_shots] unknown argument $1"; exit 64 ;;
  esac
done

LOCK=Logs/.verify.lock
mkdir -p Logs
for i in $(seq 1 360); do
  if mkdir "$LOCK" 2>/dev/null; then break; fi
  [ "$i" = 1 ] && echo "[art_shots] waiting for lock $LOCK (owner: $(cat "$LOCK/owner" 2>/dev/null))"
  sleep 10
  [ "$i" = 360 ] && { echo "[art_shots] lock timeout"; exit 3; }
done
echo "$$ $(date +%H:%M:%S) art_shots" > "$LOCK/owner"
# The passes regenerate single scenes with GenerateOne, outside the generation cache: drop the stamp so the next
# verify regenerates for real instead of trusting scenes this script rewrote.
trap 'rm -f Library/NullSpace/generate-stamp*.txt; rm -rf "$LOCK"' EXIT

pass() { # $1 = sub-folder; env decides which parts are placed
  local log="Logs/art_shots-$1.log"
  rm -rf "$OUT/$1"; mkdir -p "$OUT/$1"
  t 1500 unity run "$PWD" --editor-version 6000.3.28f1 -- -executeMethod NullSpace.EditorTools.ArtCapture.CaptureBatch \
    -captureShots "$SHOTS" -captureOut "$OUT/$1" -logFile "$log" >/dev/null 2>&1
  local rc=$?
  local n; n=$(ls "$OUT/$1"/*.png 2>/dev/null | wc -l | tr -d ' ')
  if [ "$rc" != 0 ] || [ "$n" = 0 ]; then
    echo "[art_shots] $1 pass failed (exit $rc, $n image(s)); see $log:"
    grep -E "error CS|Exception|\[ArtParts\]|\[ArtCapture\]" "$log" | head -15
    return 1
  fi
  echo "[art_shots] $1: $n image(s)"
}

if [ -n "$BEFORE" ]; then
  NULLSPACE_ARTPARTS_SKIP="$BEFORE" pass before || exit 1
elif [ -n "$BEFORE_DIR" ]; then
  ls "$BEFORE_DIR"/*.png >/dev/null 2>&1 || { echo "[art_shots] no images in $BEFORE_DIR"; exit 64; }
  rm -rf "$OUT/before"; mkdir -p "$OUT/before"; cp "$BEFORE_DIR"/*.png "$OUT/before/"
fi
pass after || exit 1   # last, so the scenes left on disk are the normal ones
python3 Tools/art_shots.py "$SHOTS" "$OUT" ${REF:+--ref "$REF"} || exit 1
