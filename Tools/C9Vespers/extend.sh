#!/bin/sh
set -eu
cd "$(dirname "$0")"
dst=../../Assets/ATTReview/P12/Vespers
tmp=$(mktemp -d)
trap 'rm -f "$tmp/bake" "$tmp"/*.bin "$tmp"/*.vespers; rmdir "$tmp"' EXIT
clang++ -std=c++17 -O3 -Wno-c++11-narrowing lane.cpp -o "$tmp/bake"
"$tmp/bake" "$tmp" "${1:-48}" ascent
for piece in Third Turn Terrace Orchard Rise; do
    gzip -nc "$tmp/$piece.bin" > "$tmp/$piece.vespers"
done
mv "$tmp"/*.vespers "$dst/"
