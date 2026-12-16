#!/bin/sh
set -eu
cd "$(dirname "$0")"
tmp=$(mktemp -d)
trap 'rm -f "$tmp/bake" "$tmp"/*.bin "$tmp"/*.vespers; rmdir "$tmp"' EXIT
clang++ -std=c++17 -O3 -Wno-c++11-narrowing noon.cpp -o "$tmp/bake"
"$tmp/bake" "$tmp" "${1:-36}" "${2:-all}"
for file in "$tmp"/*.bin; do
    gzip -nc "$file" > "${file%.bin}.vespers"
done
mv "$tmp"/*.vespers ../../Assets/ATTReview/P12/Canal/
