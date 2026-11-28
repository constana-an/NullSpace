#!/bin/bash
# Rebuild every chapter 5 mirror / shadow-bridge prop (A2) and, optionally, the Cycles previews.
#   Tools/Blender/ch5/props/build_all.sh                    FBX -> Assets/_Project/Art/Models/Ch5/Props (+ props_manifest.json)
#   PREVIEW=1 Tools/Blender/ch5/props/build_all.sh          also renders Screenshots/ch5_art/a2/*.png (Cycles, ~5 min)
#   CASTERS="1.6x1.6x9 1.2x1.2x6 2x1x4" ...                 shadow-caster piers to build (plan x, plan z, height; m;
#                                                            default = every size the Boullee_v1 levels use)
#   FRAMES="1.1x1.1x0.15 1.1x1.1x0.15:red" ...              extra door frames (clear w x h, frame face; m; :red = Reconfigurable)
#   DAISES="1.7 0.9 0.4" ...                                 mirror daises to build (octagon height, floor to drum foot; m)
# Env: PIT_DEPTH (default 8), AO_SAMPLES (default 256), SAMPLES (preview, default 256), PREVIEW_DIR, BLENDER, BLENDER_LOCK.
set -euo pipefail
cd "$(dirname "$0")/../../../.."
BLENDER="${BLENDER:-/Applications/Blender.app/Contents/MacOS/Blender}"
LOCK="${BLENDER_LOCK:-${TMPDIR:-/tmp}/nullspace-blender.lock}"
ARGS=(--pit-depth "${PIT_DEPTH:-8}" --ao-samples "${AO_SAMPLES:-256}")
for c in ${CASTERS:-1.6x1.6x9 1.2x1.2x6 2x2x6 1.8x1.8x10 1.92x4.75x4 2x4.75x4 2x3x3 2.064x1x4.5 2.1x1x4.5}; do ARGS+=(--caster "$c"); done
for fr in ${FRAMES:-1.1x1.1x0.15 1.1x1.1x0.15:red}; do ARGS+=(--frame "$fr"); done
for h in ${DAISES:-1.7 0.9 0.4}; do ARGS+=(--dais "$h"); done
if [ -n "${PREVIEW:-}" ]; then
  ARGS+=(--preview "${PREVIEW_DIR:-$HOME/Dev/NullSpace/Screenshots/ch5_art/a2}" --samples "${SAMPLES:-256}")
fi
lockf -k "$LOCK" perl -e 'alarm 3600; exec @ARGV' "$BLENDER" -b --factory-startup -P Tools/Blender/ch5/props/build_props.py -- "${ARGS[@]}" 2>&1 \
  | grep -E "^(EXPORTED|AO |PREVIEW)|Error|Traceback|rror:|  File " || true
test -s Assets/_Project/Art/Models/Ch5/Props/props_manifest.json
