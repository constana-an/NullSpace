#!/bin/bash
# Step 2A: (re)bake the lightmap of every Art-style room whose bake is missing or stale.
#   Tools/Blender/art_bake/bake_all.sh [--samples 512]
# 1. Unity (batch, under the verify lock) generates every scene with NULLSPACE_ART_BAKE_EXPORT set: ArtBake writes
#    the bake input of each room without a matching bake.
# 2. Blender (Cycles) bakes each one into Assets/_Project/Art/Baked/<level>/<room>/{Light.exr, manifest.json}.
# Afterwards generate again (Tools/verify.sh does) so the scenes pick the bakes up. The Editor must be closed.
set -u
cd "$(dirname "$0")/../../.."
export PATH="$HOME/.unity/bin:$PATH" UNITY_NON_INTERACTIVE=1 UNITY_NO_BANNER=1 UNITY_NO_CONSENT_PROMPT=1
BLENDER="${BLENDER:-/Applications/Blender.app/Contents/MacOS/Blender}"
EXPORT="$(mktemp -d "${TMPDIR:-/tmp}/nullspace-artbake.XXXXXX")"
LOCK="Logs/.verify.lock"
mkdir -p Logs
until mkdir "$LOCK" 2>/dev/null; do sleep 10; done
echo "$$ $(date +%H:%M:%S) art-bake-export" > "$LOCK/owner"
NULLSPACE_ART_BAKE_EXPORT="$EXPORT" perl -e 'alarm shift; exec @ARGV' 1500 unity run "$PWD" --editor-version 6000.3.28f1 -- \
  -executeMethod NullSpace.EditorTools.LevelSceneGenerator.GenerateAllBatch -logFile Logs/art-bake-export.log </dev/null
RC=$?
rm -rf "$LOCK"
[ $RC -ne 0 ] && { echo "[bake_all] export failed (rc $RC), see Logs/art-bake-export.log"; exit 1; }
N=0; FAIL=0
for J in "$EXPORT"/*.json; do
  [ -e "$J" ] || break
  B="$(basename "$J" .json)"; LEVEL="${B%%__*}"; ROOM="${B##*__}"
  OUT="$PWD/Assets/_Project/Art/Baked/$LEVEL/$ROOM"
  if "$BLENDER" -b --factory-startup -P Tools/Blender/art_bake/bake_room.py -- "$J" "$OUT" "$@" 2>&1 | grep -E "^BAKED|Error|Traceback" | cut -c1-400 | grep -q "^BAKED"; then
    N=$((N+1)); echo "[bake_all] $LEVEL/$ROOM ok"
  else
    FAIL=$((FAIL+1)); echo "[bake_all] $LEVEL/$ROOM FAILED"
  fi
done
rm -rf "$EXPORT"
echo "[bake_all] baked $N room(s), $FAIL failed"
[ $FAIL -eq 0 ]
