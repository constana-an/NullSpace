set -euo pipefail
cd "$HOME/Dev/NullSpace/Tools/Blender/ch7/modules"
B=/Applications/Blender.app/Contents/MacOS/Blender
export C7_03B_METAL=1 C7_03B_SAMPLES=5 C7_03B_THREADS=3 C7_03D_KEEP=1
"$B" -b .03d/After.blend -t 3 --python-exit-code 1 -P review_c7_03d.py -- after > .03d/after.log 2>&1
"$B" -b .03d/Before.blend -t 3 --python-exit-code 1 -P review_c7_03d.py -- reference > .03d/reference.log 2>&1
/opt/miniconda3/bin/python3 deliver_c7_03d.py prepare
touch .03d/render_done
