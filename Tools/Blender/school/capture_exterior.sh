#!/bin/bash
# Before / after shots of the chapter 4 exterior polish (Editor/SchoolExteriorCapture.cs) under the Unity verify lock.
#   Tools/Blender/school/capture_exterior.sh -schoolShots Tools/Blender/school/shots/exterior_polish.json -captureOut Screenshots/c4_exterior [-onlyAfter]
# The Editor must be closed. Log: Logs/school-ext-capture.log
set -u
cd "$(dirname "$0")/../../.."
export PATH="$HOME/.unity/bin:$PATH" UNITY_NON_INTERACTIVE=1 UNITY_NO_BANNER=1 UNITY_NO_CONSENT_PROMPT=1
LOCK="Logs/.verify.lock"
mkdir -p Logs
until mkdir "$LOCK" 2>/dev/null; do sleep 10; done
echo "$$ $(date +%H:%M:%S) school-ext-capture" > "$LOCK/owner"
trap 'rm -rf "$LOCK"' EXIT
perl -e 'alarm shift; exec @ARGV' 1800 unity run "$PWD" --editor-version 6000.3.28f1 -- \
  -executeMethod NullSpace.EditorTools.SchoolExteriorCapture.CaptureBatch -logFile Logs/school-ext-capture.log "$@" </dev/null
RC=$?
grep -E "\[SchoolLevelStyle\] Level_C4_School: (exterior|weathering)|\[SchoolExterior\]|\[ExteriorCapture\]|error CS|Exception" Logs/school-ext-capture.log | cut -c1-300 | head -60
exit $RC
