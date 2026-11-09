#!/bin/bash
# Agent-friendly verification: regenerate scenes from JSON, then run tests, and print a short summary.
# Serialised with a lock so several agents can call it without starting two Unity processes on this project.
#
#   Tools/verify.sh            generate + EditMode
#   Tools/verify.sh play       generate + EditMode + PlayMode
#   Tools/verify.sh play-only  generate + PlayMode
#   FILTER=NullSpace.Tests.PlayMode.ObjectsPlayTests Tools/verify.sh play-only   (narrow the PlayMode run)
#   Tools/verify.sh smoke      generate + EditMode (all) + PlayMode smoke set (~5 min of fast core tests)
#   PLAY=LevelC3A Tools/verify.sh smoke   smoke + the PlayMode classes whose name starts with LevelC3A
#   Tiered policy (CLAUDE.md): new level content -> smoke + its own tests; one mechanic -> smoke + that mechanic's
#   tests; shared runtime (motor, traversal, RoomGraph, flow, generator) or a milestone -> full `play`.
#
# Exit code: 0 = all green; 1 = compile error / generator exception; 2 = test failures; 3 = lock timeout.
# Requires the Unity Editor for this project to be closed.
set -u
cd "$(dirname "$0")/.."
export PATH="$HOME/.unity/bin:$PATH" UNITY_NON_INTERACTIVE=1 UNITY_NO_BANNER=1 UNITY_NO_CONSENT_PROMPT=1
t(){ perl -e 'alarm shift; exec @ARGV' "$@" </dev/null; }
MODE="${1:-edit}"
FILTER="${FILTER:-NullSpace}"
# Fast core PlayMode classes (2026-11-09 timings, ~4 min): movement, traversal, rotation, connect, boxes, each ch3 mechanic.
SMOKE="PlayerMovementTests|InputHygienePlayTests|DoorFrameSlidePlayTests|ConnectTraversalPlayTests|RoomRotationPlayTests|ObjectsPlayTests|FoldPlayTests|DualAxisPlayTests|LightBeamPlayTests|CutPlayTests|ChaptersV2PlayTests|GreyboxScenePlayTests"
PLAY="${PLAY:-}"
LOCK="Logs/.verify.lock"
mkdir -p Logs TestResults

# ---- lock (waits up to 60 min for another agent's run) ----
for i in $(seq 1 360); do
  if mkdir "$LOCK" 2>/dev/null; then break; fi
  if [ "$i" = 1 ]; then echo "[verify] waiting for another verify run (lock $LOCK, owner: $(cat "$LOCK/owner" 2>/dev/null))"; fi
  sleep 10
  [ "$i" = 360 ] && { echo "[verify] lock timeout"; exit 3; }
done
echo "$$ $(date +%H:%M:%S) $MODE" > "$LOCK/owner"
trap 'rm -rf "$LOCK"' EXIT

summary() { # $1 = results xml
  python3 - "$1" <<'EOF'
import sys, xml.etree.ElementTree as ET
try:
    r = ET.parse(sys.argv[1]).getroot()
except Exception as e:
    print(f"[verify] no results file ({e})"); sys.exit(1)
print(f"[verify] {sys.argv[1]}: total {r.get('total')} passed {r.get('passed')} failed {r.get('failed')}")
for c in r.iter('test-case'):
    if c.get('result') == 'Failed':
        m = c.find('.//message'); st = c.find('.//stack-trace')
        print("FAIL", c.get('fullname'))
        print("   ", (m.text if m is not None and m.text else '').strip()[:600].replace('\n', ' | '))
        if st is not None and st.text:
            lines = [l.strip() for l in st.text.splitlines() if '_Project' in l][:3]
            for l in lines: print("      at", l[:200])
sys.exit(0 if r.get('failed') in ('0', None) else 2)
EOF
}

# The timeout above kills only the `unity` CLI; the Editor it started keeps running (outside the lock) and makes every
# later Unity command on this project fail with "already open". Kill this project's leftover batch test Editor, if any.
reap() {
  local pids
  pids=$(pgrep -f "Unity.app/Contents/MacOS/Unity -batchmode -runTests -projectPath $PWD( |$)")
  if [ -n "$pids" ]; then echo "[verify] timed out: killing leftover test Editor $pids"; kill $pids; sleep 5; kill -9 $pids 2>/dev/null; fi
  rm -f Assets/InitTestScene*.unity Assets/InitTestScene*.unity.meta
}

echo "[verify] generate"
t 1500 unity run "$PWD" --editor-version 6000.3.28f1 -- -executeMethod NullSpace.EditorTools.LevelSceneGenerator.GenerateAllBatch -logFile Logs/generate.log >/dev/null 2>&1
GEN=$?
ERRS=$(grep -E "error CS[0-9]+" Logs/generate.log | sed 's/^.*Assets/Assets/' | sort -u | head -30)
EXC=$(grep -nE "^[A-Za-z.]*Exception" Logs/generate.log | head -5)
if [ -n "$ERRS" ]; then echo "[verify] COMPILE ERRORS:"; echo "$ERRS"; exit 1; fi
if [ $GEN -ne 0 ] || [ -n "$EXC" ]; then
  echo "[verify] generator failed (exit $GEN):"; echo "$EXC"
  [ -n "$EXC" ] && grep -A8 -m1 -E "^[A-Za-z.]*Exception" Logs/generate.log | grep "_Project" | head -6
  exit 1
fi
echo "[verify] generate ok"

RC=0
if [ "$MODE" = edit ] || [ "$MODE" = play ] || [ "$MODE" = smoke ]; then
  EFILTER="$FILTER"; [ "$MODE" = smoke ] && EFILTER=NullSpace
  rm -f TestResults/EditMode.xml # never summarise a previous run's results if this one writes none
  t 900 unity test "$PWD" --mode EditMode --filter "$EFILTER" --output TestResults/EditMode.xml >/dev/null 2>&1
  reap
  summary TestResults/EditMode.xml || RC=2
fi
if [ "$MODE" = smoke ]; then
  PF="$SMOKE"; [ -n "$PLAY" ] && PF="$PF|$PLAY[A-Za-z0-9_]*"
  FILTER="^NullSpace\.Tests\.PlayMode\.($PF)\."
fi
if [ "$MODE" = play ] || [ "$MODE" = play-only ] || [ "$MODE" = smoke ]; then
  rm -f TestResults/PlayMode.xml
  t 4800 unity test "$PWD" --mode PlayMode --filter "$FILTER" --output TestResults/PlayMode.xml >/dev/null 2>&1
  reap
  summary TestResults/PlayMode.xml || RC=2
fi
exit $RC
