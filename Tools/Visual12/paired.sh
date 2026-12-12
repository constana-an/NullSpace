#!/bin/zsh
# Paired timing: paired.sh <outroot> <rounds> <tag=exe[::extra args]>...   alternating order per round
O="$1"; R="$2"; shift 2
cd "$(dirname $0)/../.."
for k in $(seq -f %02g 1 $R); do
  specs=("$@"); (( k % 2 == 0 )) && specs=(${(Oa)specs})   # reverse order on even rounds
  for spec in $specs; do
    tag="${spec%%=*}"; rest="${spec#*=}"; exe="${rest%%::*}"; extra=(); [[ "$rest" == *::* ]] && extra=(${=rest#*::})
    Tools/Visual12/ns12_tour.sh "$exe" "$O/$tag-transition-$k" Level_C5_Monument transition $extra
    Tools/Visual12/ns12_tour.sh "$exe" "$O/$tag-opera-$k" Level_C7_Opera opera -tourInput straight $extra
  done
done; echo DONE
