#!/bin/zsh
# H1 finals: 1920x1080 Cycles (Metal). Usage: Tools/Blender/hero/render_h1.sh [shots...]
cd "$(dirname "$0")/../../.."
B=/Applications/Blender.app/Contents/MacOS/Blender
OUTDIR=${OUTDIR:-Screenshots/h1b_raw}; mkdir -p $OUTDIR
shots=("$@"); (( ${#shots} )) || shots=(a b c d)
for s in $shots; do
  start=$(date +%s)
  extra=()
  [[ $s == a ]] && extra=(--save-blend Tools/Blender/hero/hero_room.blend)
  $B -b --factory-startup -P Tools/Blender/hero/build_hero.py -- $s $OUTDIR/H1_$s.png $extra > Logs/hero_$s.log 2>&1
  echo "$s $(( $(date +%s) - start ))s" | tee -a Logs/hero_times.txt
done
