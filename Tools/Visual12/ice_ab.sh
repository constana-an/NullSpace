#!/bin/zsh
# V12 03: glaze recordings with -iceDiag masks. Usage: ice_ab.sh <player> <outroot> <tag> <rounds> <mask...>   (mask "A" = no -iceDiag arg)
P="$1"; O="$2"; T="$3"; R="$4"; shift 4
cd "$(dirname $0)/../.."
py=python3; $py -c 'import cv2' 2>/dev/null || py="$HOME/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/bin/python3"
for k in $(seq -f %02g 1 $R); do for m in "$@"; do
  g="$O/$T-$m-$k"; mkdir -p "$g"; "$py" Tools/BuildTour/detail-motion.py glaze > "$g/glaze.json"
  extra=(); [[ "$m" == nopm ]] && extra=(-noplanarmirror) || { [[ "$m" != A ]] && extra=(-iceDiag $m); }
  Tools/Visual12/ns12_tour.sh "$P" "$g/glaze" Level_C6_SnowInn shots -tourShots "$g/glaze.json" -aa smaa-high ${=ICE_EXTRA:-} -recordClean \
    -record "$g/glaze/movie" -recordFps 30 -recordQuality 98 $extra
done; done; echo DONE
