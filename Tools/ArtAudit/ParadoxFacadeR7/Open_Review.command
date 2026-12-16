#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"/../../..
r="$PWD/Builds/SanctuaryCinematicR7"; app="$r/build/SanctuaryR7RevealReview.app"
mode="${1:-terrace}"
case "$mode" in stock|base|bay|loggia|terrace) ;; *) exit 2;; esac
test -d "$app" || { echo "先构建 R7 本机评审包。"; exit 2; }
profile="$r/interactive/$mode"; mkdir -p "$profile"
open -n -a "$app" --args -level Level_ParadoxSanctuary -sanctuaryR7 "$mode" -operaCandidateProfile "$profile" \
 -screen-fullscreen 0 -screen-width 1280 -screen-height 720
