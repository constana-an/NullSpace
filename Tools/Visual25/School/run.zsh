#!/bin/zsh
set -eu
[[ $# == 2 ]] || { echo 'run.zsh player evidence' >&2; exit 64; }
python3 -B "${0:a:h}/run.py" "$1" "$2"
