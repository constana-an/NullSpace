set -e
export C7_03C_VIEWS=stalls_rear_close C7_03B_SAMPLES=7 C7_03B_THREADS=3
B=/Applications/Blender.app/Contents/MacOS/Blender
"$B" -b .03c/Before.blend -t 3 --python-exit-code 1 -P review_c7_03c.py -- before
"$B" -b .03c/After.blend -t 3 --python-exit-code 1 -P review_c7_03c.py -- after
touch .03c/seat_close_done
