#!/bin/zsh
# Reuse only validated samples. The first run must have exited before launching replacements.
set -eu
T="${0:a:h}"
cd "$T/../.."
[[ $# == 2 || ($# == 3 && "$3" == --check) ]] || { echo 'retry.zsh player evidence [--check]' >&2; exit 64; }
python3 -B "$T/retry.py" "$@"
