#!/bin/zsh
set -eu
cd "${0:A:h}"
exe="${1:-$PWD/NullSpace.app}"
size="${2:-}"
if [[ -z "$size" ]]; then
    read "size?请输入主屏原生像素尺寸，例如 2880x1864  "
fi
exec python3 -B retest.py "$exe" "$size" "${3:-probe}"
