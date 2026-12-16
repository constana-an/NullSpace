#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"/../../..
r="$PWD/Builds/SanctuaryCinematicR6"
a="$r/build/SanctuaryR6SummitReview.app"
v="${1:-high}"
case "$v" in base|arcade|high) ;; *) exit 2;; esac
test -d "$a" || { echo "需要先构建 R6 本机评审包。"; exit 2; }
d="$r/interactive/$v";mkdir -p "$d"
open -n -a "$a" --args -level Level_ParadoxSanctuary -operaCandidateProfile "$d" \
 -sanctuaryR6 "$v" -screen-fullscreen 0 -screen-width 1280 -screen-height 720
