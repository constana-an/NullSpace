#!/bin/bash
# Open one chapter-2 level in the macOS build (ch2 is not in Chapters.json yet, so levels are reached with -level).
#   Tools/playtest_c2.sh 1      -> T1 (see the list below); no argument prints the list.
cd "$(dirname "$0")/.."
LEVELS=(Level_C2_T1_Parcel Level_C2_T2_Chute Level_C2_T3_Handoff
        Level_C2_A1_BoxOnly Level_C2_A2_TwoSizes
        Level_C2_B1_Dump Level_C2_B2_TwoTurns
        Level_C2_C1_Conveyor Level_C2_C2_DoubleBack
        Level_C2_F1_Tipping Level_C2_F2_SortingOffice)
if [ -z "${1:-}" ]; then
  for i in "${!LEVELS[@]}"; do echo "$((i+1))  ${LEVELS[$i]}"; done; exit 0
fi
L="${LEVELS[$(( $1 - 1 ))]}"
[ -f "Assets/_Project/Data/Levels/$L.json" ] || { echo "no such level: $L"; exit 1; }
echo "open $L"
open -n Builds/macOS/NullSpace.app --args -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -level "$L"
