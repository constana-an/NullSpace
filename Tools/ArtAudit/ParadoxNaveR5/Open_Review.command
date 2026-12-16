#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"/../../..
r="$PWD/Builds/SanctuaryCinematicR5"
app="$r/build/SanctuaryR5FinalReview.app"
mode="${1:-door-open}"
test -d "$app" || { echo "先构建 R5 本机评审包。"; exit 2; }
case "$mode" in base|door|door-open|roll|roll-open|reveal|gap-wide|gap-soft) ;; *) exit 2;; esac
data="$r/interactive/$mode"
mkdir -p "$data"
open -n -a "$app" --args -level Level_ParadoxSanctuary -sanctuaryR5 "$mode" \
  -operaCandidateProfile "$data" -screen-fullscreen 0 -screen-width 1280 -screen-height 720
