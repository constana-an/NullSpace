#!/bin/zsh
# C5M art-change check (2026-11-26, user: cut the hour-long loop). Run from anywhere; Editor of this worktree closed.
#   Tools/Blender/ch5/boullee/art_check.sh <name> [--base <fpdir>] [--sandboxes] [--shots <beauty_args.txt>] [--smoke auto|always|never]
# 1. compile Level_C5_Monument rooms whose inputs changed (compile_level.sh skips FRESH rooms; each room's hash covers
#    only its own BoulleeRooms.json entry + the shared scripts); --sandboxes also Sandbox_Boullee_01/02 (merges and
#    milestones: they only fall back with a warning when stale, chapter 5 does not use them).
# 2. fingerprint -> Logs/fp_<name>: STALE count, /Collision/ vs Logs/fp_base, every file and the accidental-alignment
#    ("figure '...'") lines vs --base (default: the newest other Logs/fp_* dir).
# 3. --shots: BeautyShots in the Editor with the given args file (line 1 = output dir).
# 4. smoke (PLAY=Boullee Tools/verify.sh smoke): auto = only when a fingerprint file differs from the base or a .cs file
#    is changed / untracked in the worktree; always for merges and C# work.
# Output: one line per check; exit 1 when a check fails (compile, stale, collision, alignment, smoke).
set -u
cd "$(dirname "$0")/../../../.."
export PATH="$HOME/.unity/bin:$PATH" UNITY_NON_INTERACTIVE=1 UNITY_NO_BANNER=1 UNITY_NO_CONSENT_PROMPT=1
export NULLSPACE_STYLE_OVERRIDE=Level_C5_Monument=Boullee_v1
t(){ perl -e 'alarm shift; exec @ARGV' "$@" </dev/null; }
NAME="$1"; shift
BASE=""; SANDBOXES=0; SHOTS=""; SMOKE=auto
while [ $# -gt 0 ]; do
  case "$1" in
    --base) BASE="$2"; shift 2;;
    --sandboxes) SANDBOXES=1; shift;;
    --shots) SHOTS="$2"; shift 2;;
    --smoke) SMOKE="$2"; shift 2;;
    *) echo "unknown option $1"; exit 2;;
  esac
done
FP="Logs/fp_$NAME"
[ -z "$BASE" ] && BASE=$(ls -dt Logs/fp_*/ 2>/dev/null | sed 's#/$##' | grep -v "^$FP\$" | grep -v "^Logs/fp_base\$" | head -1)
fail=0; T0=$(date +%s)
step() { echo "[art_check] $1 ($(( $(date +%s) - T0 )) s)"; }

LEVELS=(Level_C5_Monument); [ $SANDBOXES = 1 ] && LEVELS+=(Sandbox_Boullee_01 Sandbox_Boullee_02)
nc=0; nf=0
for L in $LEVELS; do
  Tools/Blender/ch5/boullee/compile_level.sh $L > Logs/compile_$NAME.$L.log 2>&1 || { echo "compile FAIL $L"; fail=1; }
  nc=$((nc + $(grep -c '^COMPILED' Logs/compile_$NAME.$L.log))); nf=$((nf + $(grep -c '^FRESH' Logs/compile_$NAME.$L.log)))
done
step "compiled $nc, fresh $nf"
[ $fail = 1 ] && exit 1

rm -rf $FP
t 2400 unity run "$PWD" --editor-version 6000.3.28f1 -- -executeMethod NullSpace.EditorTools.LevelSceneFingerprint.GenerateAndDumpBatch -fingerprintOut $FP -logFile $FP.log > $FP.out 2>&1
[ $? = 0 ] || { echo "fingerprint FAIL (see $FP.log)"; exit 1; }
ns=$(grep -c "STALE" $FP.log); ns=${ns:-0}
step "fingerprint ok, stale $ns"; [ "$ns" != 0 ] && { grep STALE $FP.log | sed 's/^.*STALE/  STALE/' | head -5; fail=1; }
cd_=0; for f in Logs/fp_base/*.txt; do b=$(basename $f); [ -f $FP/$b ] || continue
  diff <(grep /Collision/ $f) <(grep /Collision/ $FP/$b) >/dev/null || { echo "  COLLISION DIFF $b"; cd_=1; }; done
[ $cd_ = 0 ] && echo "[art_check] collision identical to Logs/fp_base" || fail=1
nd=0
if [ -n "$BASE" ] && [ -d "$BASE" ]; then
  for f in $BASE/*.txt; do b=$(basename $f); cmp -s $f $FP/$b || { echo "  fp differs: $b"; nd=$((nd + 1)); }; done
  echo "[art_check] fingerprint files differing from $BASE: $nd"
  if diff <(grep "figure '" $BASE.log | sed 's/^.*figure/figure/') <(grep "figure '" $FP.log | sed 's/^.*figure/figure/') > $FP.align.diff; then
    echo "[art_check] alignment lines identical to $BASE"
  else echo "[art_check] ALIGNMENT DIFFERS (see $FP.align.diff)"; fail=1; fi
else nd=1; echo "[art_check] no base fingerprint: smoke forced in auto"; fi

if [ -n "$SHOTS" ]; then
  cp "$SHOTS" AgentScripts/beauty_args.txt; rm -f Logs/beauty_status.txt
  t 60 unity open "$PWD" >/dev/null 2>&1; t 600 unity status --until-ready >/dev/null 2>&1
  P=$(t 30 unity status 2>&1 | grep "$PWD" | awk '{print $1}' | head -1)
  t 30 unity command --port $P editor set_auto_tick --enabled true >/dev/null 2>&1
  t 60 unity command --port $P scene open --path Assets/_Project/Scenes/Level_C5_Monument.unity >/dev/null 2>&1
  t 30 unity command --port $P editor.playmode start >/dev/null 2>&1
  for i in $(seq 1 20); do r=$(t 60 unity command --port $P script run --file AgentScripts/BeautyShots.cs --entry BeautyShots.Main 2>&1 | grep result); case "$r" in *started*) break;; esac; perl -e 'select(undef,undef,undef,3)'; done
  for i in $(seq 1 150); do [ -f Logs/beauty_status.txt ] && grep -q "done" Logs/beauty_status.txt && break; perl -e 'select(undef,undef,undef,5)'; done
  t 30 unity command --port $P editor.playmode stop >/dev/null 2>&1
  ce=$(t 30 unity command --port $P console status 2>&1 | grep -o '"consoleErrors":[0-9]*')
  t 150 unity projects close "$PWD" --timeout 120 >/dev/null 2>&1
  step "shots: $(tail -1 Logs/beauty_status.txt | tr -d '\n' | cut -c1-200) $ce -> $(head -1 "$SHOTS")"
fi

cs=$(git status --porcelain -- '*.cs' | wc -l | tr -d ' ')
if [ "$SMOKE" = always ] || { [ "$SMOKE" = auto ] && { [ $nd -gt 0 ] || [ $cs -gt 0 ]; }; }; then
  step "smoke (fp differing $nd, changed .cs $cs)"
  PLAY=Boullee Tools/verify.sh smoke 2>&1 | grep -E "TestResults|FAIL|fail|error" | head -20
  [ ${pipestatus[1]} = 0 ] || fail=1
else step "smoke skipped (fingerprint identical to base, no .cs change)"; fi
step "done, fail=$fail"
exit $fail
