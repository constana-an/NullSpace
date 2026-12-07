set -euo pipefail
cd "$HOME/Dev/NullSpace/Tools/Blender/ch7/modules"
while ! test -f .03d/render_done; do sleep 7; done
if ! test .03d/After.blend -nt rework_c7_03d.py || ! test .03d/AssetQA_03d.json -nt .03d/After.blend; then exit 2; fi
grep -q 'ALL PASS (25 file(s))' .03d/qa.log
B=/Applications/Blender.app/Contents/MacOS/Blender
C7_03D_VIEWS=c7m_foyer,c7m_landing_rail,02_,Outer_end,Inner_end C7_03B_METAL=1 C7_03B_SAMPLES=5 C7_03B_THREADS=3 \
    "$B" -b .03d/After.blend -t 3 --python-exit-code 1 -P review_c7_03d.py -- after > .03d/refresh_after.log 2>&1
/opt/miniconda3/bin/python3 deliver_c7_03d.py prepare
touch .03d/final_render_done
