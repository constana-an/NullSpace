#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
test -f .03c/qa_done
export C7_03B_SAMPLES=5 C7_03B_THREADS=3 C7_03C_KEEP=1
B=/Applications/Blender.app/Contents/MacOS/Blender
if ! test -f .03c/seat_close_done; then
    env -u C7_03C_KEEP /bin/bash .03c/seat_close.sh >> .03c/resume_c7_close.log 2>&1
fi
C7_03B_METAL=1 "$B" -b .03c/After.blend -t 3 --python-exit-code 1 -P review_c7_03c.py -- after >> .03c/resume_c7_after.log 2>&1 ||
"$B" -b .03c/After.blend -t 3 --python-exit-code 1 -P review_c7_03c.py -- after >> .03c/resume_c7_after.log 2>&1
C7_03B_METAL=1 "$B" -b .03c/Before.blend -t 3 --python-exit-code 1 -P review_c7_03c.py -- before >> .03c/resume_c7_before.log 2>&1 ||
"$B" -b .03c/Before.blend -t 3 --python-exit-code 1 -P review_c7_03c.py -- before >> .03c/resume_c7_before.log 2>&1
touch .03c/render_done
