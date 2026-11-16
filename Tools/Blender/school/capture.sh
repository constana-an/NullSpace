#!/bin/bash
# In-engine screenshots of the school level (Editor/SchoolCapture.cs) under the Unity verify lock.
#   Tools/Blender/school/capture.sh [extra Unity args, e.g. -schoolShots shots.json -captureOut Screenshots/x]
# The Editor must be closed. Log: Logs/school-capture.log
set -u
cd "$(dirname "$0")/../../.."
export PATH="$HOME/.unity/bin:$PATH" UNITY_NON_INTERACTIVE=1 UNITY_NO_BANNER=1 UNITY_NO_CONSENT_PROMPT=1
LOCK="Logs/.verify.lock"
mkdir -p Logs
until mkdir "$LOCK" 2>/dev/null; do sleep 10; done
echo "$$ $(date +%H:%M:%S) school-capture" > "$LOCK/owner"
trap 'rm -rf "$LOCK"' EXIT
perl -e 'alarm shift; exec @ARGV' 1800 unity run "$PWD" --editor-version 6000.3.28f1 -- \
  -executeMethod NullSpace.EditorTools.SchoolCapture.CaptureBatch -logFile Logs/school-capture.log "$@" </dev/null
RC=$?
grep -E "\[SchoolLabels\]|\[SchoolLevelStyle\] Level|base room kept|\[SchoolCapture\] [0-9]|\[ComicCapture\] beams|error CS|Exception" Logs/school-capture.log | cut -c1-300 | head -60
exit $RC
