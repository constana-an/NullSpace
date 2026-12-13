#!/bin/zsh
# A study player built with --review. Tour saves live under each shot directory.
set -eu
T="${0:a:h}"
cd "$T/../.."
P="${1:A}"
out="${2:A}"
[[ -x "$P" && ! -e "$out/boxes" && -s "$out/ridge.bin" && -s "$out/terraces.bin" ]]
function review_take {
    local label="$1" mesh="$2" input="$3"
    shift 3
    [[ ! -e "$out/$label" ]]
    while [[ -e Logs/.verify.lock || -e Temp/UnityLockfile ]]; do sleep 3; done
    caffeinate -dimsu zsh Tools/Visual12/ns12_tour.sh "$P" "$out/$label" Level_C7_Opera opera \
        -aa smaa-high -monitor 1 -v20Landscape "$out/$mesh.bin" -tourInput "$input" -tourPhotos -v20Review "$@"
}
for name in ridge terraces;do
    caffeinate -dimsu zsh Tools/Visual12/ns12_tour.sh "$P" "$out/$name" Level_ParadoxSanctuary shots \
        -aa smaa-high -monitor 1 -v20Landscape "$out/$name.bin" -tourShots "$T/inspect.json"
done
review_take boxes ridge straight -v20Boxes
review_take return ridge angle -v20Resume -v20Repeat
review_take quiet ridge straight -tourReduced -v20Repeat
review_take previous terraces angle -v20Resume -v20Repeat
