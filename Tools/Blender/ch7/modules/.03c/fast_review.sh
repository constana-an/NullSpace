#!/bin/bash
set -euo pipefail
export C7_03B_METAL=1 C7_03B_SAMPLES=5 C7_03B_THREADS=4 C7_03C_KEEP=1
B=/Applications/Blender.app/Contents/MacOS/Blender
"$B" -b ".03c/$1.blend" -t 4 --python-exit-code 1 -P review_c7_03c.py -- "$2"
touch ".03c/fast_$2_done"
