#!/bin/sh
set -eu
cd "$(dirname "$0")"
tmp=$(mktemp -d)
trap 'rm -f "$tmp/bake" "$tmp"/*.bin "$tmp"/*.vespers; rmdir "$tmp"' EXIT
clang++ -std=c++17 -O3 -Wno-c++11-narrowing canal.cpp -o "$tmp/bake"
"$tmp/bake" "$tmp" "${1:-48}" outer
for piece in Pharos Sluice Bob Beacon Garden Chart; do
    gzip -nc "$tmp/$piece.bin" > "$tmp/$piece.vespers"
done
mv "$tmp"/*.vespers ../../Assets/ATTReview/P12/Canal/
