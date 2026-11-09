#!/bin/bash
# Open one chapter-3 level in the macOS build (ch3 is not in Chapters.json yet, so levels are reached with -level).
#   Tools/playtest_c3.sh 1      -> T1 (see the list below); no argument prints the list.
cd "$(dirname "$0")/.."
LEVELS=(Level_C3_T1_FirstCrease Level_C3_T2_SelfFold Level_C3_T3_TwoTickets
        Level_C3_A1_Crosswise Level_C3_A2_Gimbal
        Level_C3_B1_LightRoute Level_C3_B2_ShadowPlay
        Level_C3_C1_MeasureTwice Level_C3_C2_PaperWeight)
if [ -z "${1:-}" ]; then
  for i in "${!LEVELS[@]}"; do echo "$((i+1))  ${LEVELS[$i]}"; done; exit 0
fi
L="${LEVELS[$(( $1 - 1 ))]}"
echo "open $L"
open -n Builds/macOS/NullSpace.app --args -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -level "$L"
