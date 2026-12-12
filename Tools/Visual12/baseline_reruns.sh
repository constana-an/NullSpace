#!/bin/zsh
# Usage: baseline_reruns.sh <player-exe> <outroot> <tag> <n>   (alternates transition / opera straight)
P="$1"; O="$2"; T="$3"; N="${4:-5}"
cd "$(dirname $0)/../.."
for i in $(seq -f %02g 2 $((N+1))); do
  Tools/Visual12/ns12_tour.sh "$P" "$O/$T-transition-$i" Level_C5_Monument transition
  Tools/Visual12/ns12_tour.sh "$P" "$O/$T-opera-$i" Level_C7_Opera opera -tourInput straight
done
echo DONE
