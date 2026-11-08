#!/bin/bash
# Compiled-room check under the shared verify lock (same lock dir as Tools/verify.sh; Editor must be closed):
# regenerates the levels, renders Sandbox_Paper_01 Room_H from the hero poses -> Screenshots/H3_unity_*.png,
# Logs/compiled_room_capture.json. Extra args go to Unity (e.g. -nogenerate).
set -u
cd "$(dirname "$0")/../../.."
export PATH="$HOME/.unity/bin:$PATH" UNITY_NON_INTERACTIVE=1 UNITY_NO_BANNER=1 UNITY_NO_CONSENT_PROMPT=1
t(){ perl -e 'alarm shift; exec @ARGV' "$@" </dev/null; }
LOCK="Logs/.verify.lock"
mkdir -p Logs
for i in $(seq 1 360); do
  if mkdir "$LOCK" 2>/dev/null; then break; fi
  [ "$i" = 1 ] && echo "[capture] waiting for lock (owner: $(cat "$LOCK/owner" 2>/dev/null))"
  sleep 10
  [ "$i" = 360 ] && { echo "[capture] lock timeout"; exit 3; }
done
echo "$$ $(date +%H:%M:%S) compiled-capture" > "$LOCK/owner"
trap 'rm -rf "$LOCK"' EXIT
start=$(date +%s)
t 1500 unity run "$PWD" --editor-version 6000.3.28f1 -- -executeMethod NullSpace.EditorTools.CompiledRoomCapture.RunBatch "$@" -logFile Logs/compiled_capture.log >/dev/null 2>&1
rc=$?
ERRS=$(grep -E "error CS[0-9]+" Logs/compiled_capture.log | sed 's/^.*Assets/Assets/' | sort -u | head -20)
[ -n "$ERRS" ] && { echo "[capture] COMPILE ERRORS:"; echo "$ERRS"; exit 1; }
grep -E "CompiledRoomCapture|CompiledPaperStyle|Exception|error" Logs/compiled_capture.log | head -8
echo "[capture] unity exit $rc, $(( $(date +%s) - start ))s"
exit $rc
