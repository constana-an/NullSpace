#!/bin/bash
# Issue #69 ledge scan: every Ch1–Ch5 sequence level + Sandbox_Platform_01 (or LEVELS=a,b), on the generated scenes.
# Finds standable surfaces 1.05–1.50 m apart (climbable although the design rule says "wall") and wall doors whose sill
# sits 1.05–1.50 m over the floor, over every rotation pose / platform stop / scale level. Output:
#   TestResults/ledge_scan/summary.md  (+ <level>.tsv)
# Takes the same lock as verify.sh. Generates first unless NOGEN=1. Exit 0 = scan ran (findings are data, not failures).
set -u
cd "$(dirname "$0")/.."
export PATH="$HOME/.unity/bin:$PATH" UNITY_NON_INTERACTIVE=1 UNITY_NO_BANNER=1 UNITY_NO_CONSENT_PROMPT=1
t(){ perl -e 'alarm shift; exec @ARGV' "$@" </dev/null; }
LOCK=Logs/.verify.lock
mkdir -p Logs
for i in $(seq 1 360); do mkdir "$LOCK" 2>/dev/null && break; sleep 10; done
[ -d "$LOCK" ] || { echo "[ledge] lock timeout"; exit 3; }
trap 'rm -rf "$LOCK"' EXIT
VER=6000.3.28f1
if [ "${NOGEN:-0}" != 1 ]; then
  t 1500 unity run "$PWD" --editor-version $VER -- -executeMethod NullSpace.EditorTools.LevelSceneGenerator.GenerateAllBatch -logFile Logs/generate.log
  grep -q "Generated [0-9]* scene" Logs/generate.log || { echo "[ledge] generate failed (Logs/generate.log)"; exit 1; }
fi
ARGS=(-executeMethod NullSpace.EditorTools.LedgeScan.ScanBatch -ledgeOut TestResults/ledge_scan -logFile Logs/ledge_scan.log)
[ -n "${LEVELS:-}" ] && ARGS+=(-ledgeLevels "$LEVELS")
t 3000 unity run "$PWD" --editor-version $VER -- "${ARGS[@]}"
grep "\[LedgeScan\]" Logs/ledge_scan.log | tail -n 60
grep -q "\[LedgeScan\] DONE" Logs/ledge_scan.log || { echo "[ledge] scan did not finish (Logs/ledge_scan.log)"; exit 1; }
echo "[ledge] report: TestResults/ledge_scan/summary.md"
