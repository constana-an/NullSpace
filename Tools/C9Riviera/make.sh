#!/bin/sh
set -eu
cd "$(dirname "$0")"
tmp=$(mktemp -d)
trap 'rm -f "$tmp/compile" "$tmp/data" "$tmp/packed"; rmdir "$tmp"' EXIT
clang++ -std=c++17 -O3 -Wno-c++11-narrowing coast.cpp -o "$tmp/compile"
"$tmp/compile" "$tmp/data" "${1:-32}"
gzip -nc "$tmp/data" > "$tmp/packed"
mv "$tmp/packed" ../../Assets/ATTReview/P12/Riviera/Horizon.headland
