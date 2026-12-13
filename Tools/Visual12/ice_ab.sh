#!/bin/zsh
# V12 03: ice_ab.sh <player> <outroot> <tag> <rounds> <mask...>   (mask "A" = no -iceDiag arg)
# ICE_ROUTE=control records a stationary hold and a lateral translation instead of the normal glaze pan.
set -eu
P="$1"; O="$2"; T="$3"; R="$4"; shift 4
cd "$(dirname "$0")/../.."
case ${ICE_ROUTE:-pan} in
  pan) route=(Tools/BuildTour/detail-motion.py glaze) ;;
  control) route=(Tools/Visual12/ice_control.py) ;;
  *) echo "expected ICE_ROUTE=pan or control" >&2; exit 1 ;;
esac
for k in $(seq -f %02g 1 "$R"); do for m in "$@"; do
  g="$O/$T-$m-$k"
  mkdir -p "$O"
  mkdir "$g"  # never overwrite an earlier route, even after a failed capture
  python3 "${route[@]}" > "$g/glaze.json"
  extra=()
  if [[ "$m" == nopm ]]; then extra=(-noplanarmirror)
  elif [[ "$m" != A ]]; then extra=(-iceDiag "$m"); fi
  Tools/Visual12/ns12_tour.sh "$P" "$g/glaze" Level_C6_SnowInn shots -tourShots "$g/glaze.json" -aa smaa-high ${=ICE_EXTRA:-} -recordClean \
    -record "$g/glaze/movie" -recordFps 30 -recordQuality 98 "${extra[@]}"
done; done; echo DONE
