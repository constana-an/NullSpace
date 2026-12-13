set -e
B=/Applications/Blender.app/Contents/MacOS/Blender
export C7_03B_SAMPLES=8 C7_03B_THREADS=4
if [[ ! -f .03c/qa_done ]]; then echo '先等最终 QA'; exit 1; fi
if [[ -f .03c/render_done ]]; then mv .03c/render_done .03c/old_render_done; fi
# 已验两张前期座椅图与最终模型使用同一 LOD0、同一贴图。
C7_03C_KEEP=1 "$B" -b .03c/Before.blend -t 4 --python-exit-code 1 -P review_c7_03c.py -- before
C7_03C_VIEWS=stalls C7_03C_KEEP=1 "$B" -b .03c/After.blend -t 4 --python-exit-code 1 -P review_c7_03c.py -- after
C7_03C_VIEWS=cloak,foyer,landing_rail,court,01_,02_,08_ "$B" -b .03c/After.blend -t 4 --python-exit-code 1 -P review_c7_03c.py -- after
touch .03c/render_done
