#!/bin/sh
set -eu
cd "$(dirname "$0")"
dst=../../Assets/ATTReview/P12/Vespers/Arcade.vespers
tmp=$(mktemp -d)
trap 'rm -f "$tmp/bake" "$tmp/lane.bin" "$tmp/packed"; rmdir "$tmp"' EXIT
clang++ -std=c++17 -O3 -Wno-c++11-narrowing lane.cpp -o "$tmp/bake"
"$tmp/bake" "$tmp/lane.bin" "${1:-48}"
gzip -nc "$tmp/lane.bin" > "$tmp/packed"
mv "$tmp/packed" "$dst"
