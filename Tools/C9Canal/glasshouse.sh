#!/bin/sh
set -eu
cd "$(dirname "$0")"
tmp=$(mktemp -d)
trap 'rm -f "$tmp/bake" "$tmp"/*.bin "$tmp"/*.vespers; rmdir "$tmp"' EXIT
clang++ -std=c++17 -O3 -Wno-c++11-narrowing glasshouse.cpp -o "$tmp/bake"
"$tmp/bake" "$tmp" "${1:-48}"
for piece in Curl FloodWalk EbbWalk Prism LanternRoom MarkerWest MarkerMid Belvedere Loggia Conjunction Windlass; do
    gzip -nc "$tmp/$piece.bin" > "$tmp/$piece.vespers"
done
mv "$tmp"/*.vespers ../../Assets/ATTReview/P12/Canal/
