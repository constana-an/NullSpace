set -e
B=/Applications/Blender.app/Contents/MacOS/Blender
"$B" -b .03c/Before.blend -t 3 --python-exit-code 1 -P rework_c7_03c.py -- build
"$B" -b --factory-startup -t 2 --python-exit-code 1 -P rework_c7_03c.py -- verify
"$B" -b --factory-startup -t 2 --python-exit-code 1 -P ../../qa/nullspace_asset_qa.py -- --fbx .03c/export/*.fbx --blend .03c/After.blend --max-tris 45000 --expect-lightmap-uv --out .03c/AssetQA_03c.json
/opt/miniconda3/bin/python3 .03c/handoff.py
touch .03c/qa_done
