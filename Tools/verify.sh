#!/bin/bash
# Agent-friendly verification: regenerate scenes from JSON, then run tests, and print a short summary.
# Serialised with a lock so several agents can call it without starting two Unity processes on this project.
#
#   Tools/verify.sh            generate + EditMode
#   Tools/verify.sh generate   generate only (same lock): no EditMode / PlayMode / solver tests -> Logs/generate-graphics.log
#   NULLSPACE_NOGRAPHICS=1 Tools/verify.sh generate   the same with Unity's -nographics (what `unity build` uses)
#                                                     -> Logs/generate-nographics.log
#       Each run replaces only its own log (other modes write Logs/generate.log); both overwrite the same scenes, so
#       keep what you want to compare before the second run. Fails (1) without the generator's "Generated N scene(s)"
#       line, or when the log's graphics device is not the one asked for. NULLSPACE_NOGRAPHICS is refused (64) in every
#       other mode: the tests render.
#   Tools/verify.sh play       generate + EditMode + PlayMode without the [Exhaustive] robot tests (core + main solutions)
#   Tools/verify.sh full       the same with every [Exhaustive] test: the release gate (milestones, shared runtime)
#   Tools/verify.sh play-only  generate + PlayMode
#   FILTER='^NullSpace\.Tests\.PlayMode\.(ObjectsPlayTests|UndoPlayTests)\.' Tools/verify.sh play-only   (narrow run)
#       FILTER is a regex that Unity matches, unanchored, against the full name of EVERY node of the test tree, parents
#       included: 'Language' matched [SetUpFixture] TestLanguageSetUp and ran all 689 tests (2026-11-30). Anchor it.
#   EXHAUSTIVE=LevelC2 Tools/verify.sh play   also run the [Exhaustive] tests of classes matching that regex (a chapter)
#   Tools/verify.sh smoke      generate + EditMode (all) + PlayMode smoke set (fast core tests)
#   PLAY='LevelC5|Boullee' Tools/verify.sh smoke   smoke + the PlayMode classes whose name starts with any '|' item
#       (a trailing [A-Za-z0-9_]* on an item is accepted and not needed; no other regex syntax)
#   Scope guard (Tools/test_filter.py), for smoke and for a given FILTER:
#     before anything starts (no lock, no Unity): refuses a FILTER that matches a known parent of the whole suite (a
#       [SetUpFixture] in Tests/PlayMode, the namespaces, the dll) or that it cannot check ('!', ';', bad regex), a
#       PLAY item that starts no class, and SHARDS > 1 (the shard plan ignores the filter). It knows those causes
#       only: it reads the sources, not Unity's real test tree, and Python's regex dialect is not .NET's.
#     after the run: lists every class that ran with its test count; fails if a test that ran does not match the
#       filter by its own full name, or a PLAY item ran no class. This only REPORTS a too-wide run: it already ran.
#     Not covered: EditMode (FILTER also narrows it in edit / play), and runs with no FILTER (the whole suite, on purpose).
#   Tiered policy (CLAUDE.md): new level content -> smoke + its own tests; one mechanic -> smoke + that mechanic's
#   tests; shared runtime (motor, traversal, RoomGraph, flow, generator) -> `play`; a milestone -> `full`.
#
# Speed (Issue #35):
#   NULLSPACE_TEST_FPS (default 60)  PlayMode runs fixed-step: every frame is 1/60 s of game time, as fast as the
#                                    machine steps it (Tests/PlayMode/TestRunClock.cs). 0 = real time.
#   SHARDS (default 3 for play/full with no FILTER, else 1)  PlayMode is split by class into balanced shards
#                                    (Tools/test_shards.py) that run in parallel, shard 1 here and the others in
#                                    sibling copies ../NullSpace-shardN (rsync of this tree + their own Library).
#   Every run also runs the level solver's Python tests (wrong routes are proved there, not walked by robots).
#
# Exit code: 0 = all green; 1 = compile error / generator exception; 2 = test failures; 3 = lock timeout;
#            4 = tests green, but what ran is not what was asked for; 64 = bad arguments or refused, nothing started.
# Requires the Unity Editor for this project to be closed.
set -u
cd "$(dirname "$0")/.."
export PATH="$HOME/.unity/bin:$PATH" UNITY_NON_INTERACTIVE=1 UNITY_NO_BANNER=1 UNITY_NO_CONSENT_PROMPT=1
t(){ perl -e 'alarm shift; exec @ARGV' "$@" </dev/null; }
MODE="${1:-edit}"
FILTER_GIVEN="${FILTER:-}"
FILTER="${FILTER:-NullSpace}"
# Fast core PlayMode classes (2026-11-09 timings, ~4 min): movement, traversal, rotation, connect, boxes, each ch3 mechanic.
SMOKE="PlayerMovementTests|InputHygienePlayTests|DoorFrameSlidePlayTests|ConnectTraversalPlayTests|RoomRotationPlayTests|ObjectsPlayTests|FoldPlayTests|DualAxisPlayTests|LightBeamPlayTests|CutPlayTests|ChaptersV2PlayTests|GreyboxScenePlayTests"
PLAY="${PLAY:-}"
export NULLSPACE_TEST_FPS="${NULLSPACE_TEST_FPS:-60}"
EXHAUSTIVE="${EXHAUSTIVE:-}"
case "$MODE" in
  edit|play|play-only|smoke|full|generate) ;;
  *) echo "[verify] unknown mode '$MODE' (edit | play | play-only | smoke | full | generate)"; exit 64 ;;
esac
NOGFX="${NULLSPACE_NOGRAPHICS:-0}"
case "$NOGFX:$MODE" in
  0:*|1:generate) ;;
  *) echo "[verify] REFUSED: NULLSPACE_NOGRAPHICS='$NOGFX' with '$MODE' (only 1, and only with generate)"; exit 64 ;;
esac
if [ "$MODE" = full ]; then MODE=play; EXHAUSTIVE='.*'; fi
export NULLSPACE_TEST_EXHAUSTIVE="$EXHAUSTIVE"
if [ -z "${SHARDS:-}" ]; then
  SHARDS=1; [ "$MODE" = play ] && [ "$FILTER" = NullSpace ] && SHARDS=3
fi
# ---- scope guard, before the lock: a refused run starts nothing ----
SCOPED=""   # the PlayMode filter to hold the run to; empty = the whole suite was asked for
case "$MODE" in
  smoke) SCOPED=$(python3 Tools/test_filter.py smoke "$SMOKE" "$PLAY") || exit 64 ;;
  play|play-only) SCOPED="$FILTER_GIVEN" ;;
esac
if [ -n "$SCOPED" ]; then
  python3 Tools/test_filter.py preflight "$SCOPED" || exit 64
  if [ "$SHARDS" -gt 1 ]; then
    echo "[verify] REFUSED: SHARDS=$SHARDS ignores the filter and would run the whole suite; unset SHARDS"; exit 64
  fi
fi
LOCK="Logs/.verify.lock"
mkdir -p Logs TestResults

# ---- lock (waits up to 60 min for another agent's run) ----
for i in $(seq 1 360); do
  if mkdir "$LOCK" 2>/dev/null; then break; fi
  if [ "$i" = 1 ]; then echo "[verify] waiting for another verify run (lock $LOCK, owner: $(cat "$LOCK/owner" 2>/dev/null))"; fi
  sleep 10
  [ "$i" = 360 ] && { echo "[verify] lock timeout"; exit 3; }
done
echo "$$ $(date +%H:%M:%S) $MODE" > "$LOCK/owner"
trap 'rm -rf "$LOCK"' EXIT

summary() { # $1 = results xml, $2 = exit code of the `unity test` that wrote it (0 all passed, 6 failures)
  python3 - "$1" "${2:-0}" <<'EOF'
import sys, xml.etree.ElementTree as ET
try:
    r = ET.parse(sys.argv[1]).getroot()
except Exception as e:
    print(f"[verify] no results file ({e})"); sys.exit(1)
rc = int(sys.argv[2])
if int(r.get('total') or 0) == 0:
    print(f"[verify] {sys.argv[1]}: ZERO tests ran (filter matched nothing, or the run aborted; test command exit {rc})"); sys.exit(1)
if rc not in (0, 6) and r.get('failed') in ('0', None):
    print(f"[verify] {sys.argv[1]}: test command exited {rc} although no test failed (aborted or timed out?)"); sys.exit(1)
print(f"[verify] {sys.argv[1]}: total {r.get('total')} passed {r.get('passed')} failed {r.get('failed')} skipped {r.get('skipped')} ({float(r.get('duration') or 0):.0f} s)")
for c in r.iter('test-case'):
    if c.get('result') == 'Failed':
        m = c.find('.//message'); st = c.find('.//stack-trace')
        print("FAIL", c.get('fullname'))
        print("   ", (m.text if m is not None and m.text else '').strip()[:600].replace('\n', ' | '))
        if st is not None and st.text:
            lines = [l.strip() for l in st.text.splitlines() if '_Project' in l][:3]
            for l in lines: print("      at", l[:200])
sys.exit(0 if r.get('failed') in ('0', None) else 2)
EOF
}

# The timeout above kills only the `unity` CLI; the Editor it started keeps running (outside the lock) and makes every
# later Unity command on this project fail with "already open". Kill this project's leftover batch test Editor, if any.
reap() {
  local pids
  pids=$(pgrep -f "Unity.app/Contents/MacOS/Unity -batchmode -runTests -projectPath $PWD( |$)")
  if [ -n "$pids" ]; then echo "[verify] timed out: killing leftover test Editor $pids"; kill $pids; sleep 5; kill -9 $pids 2>/dev/null; fi
  rm -f Assets/InitTestScene*.unity Assets/InitTestScene*.unity.meta
}

# ---- level solver tests (pure Python): run beside Unity, reported at the end ----
# Only when level data / the solver changed in the working tree, or with SOLVER=1 (milestones). The whole suite
# is 486 tests / ~86 min single-threaded (2026-11-27) and the run waits for it.
SOLVER_PID=""
RUN_SOLVER="${SOLVER:-}"
[ "$MODE" = generate ] && RUN_SOLVER=0
if [ -z "$RUN_SOLVER" ]; then
  # --untracked-files=all: this repo sets status.showUntrackedFiles=no, so a new level JSON would not count (#52).
  if [ -n "$(git status --porcelain --untracked-files=all -- Assets/_Project/Data/Levels Tools/LevelSolver 2>/dev/null)" ]; then RUN_SOLVER=1
  # Not on every full play run any more (#53): the whole suite takes ~90 min (2026-11-27); milestones use SOLVER=1.
  else RUN_SOLVER=0; fi
fi
# The solver needs numpy: Homebrew python3 has none, so prefer an interpreter that imports it (SOLVER_PYTHON overrides).
if [ -z "${SOLVER_PYTHON:-}" ]; then
  for p in python3 /opt/miniconda3/bin/python3; do
    if "$p" -c 'import numpy' >/dev/null 2>&1; then SOLVER_PYTHON=$p; break; fi
  done
fi
if [ "$RUN_SOLVER" = 1 ] && [ -z "${SOLVER_PYTHON:-}" ]; then
  echo "[verify] solver: no python3 with numpy found (set SOLVER_PYTHON)"; exit 1
fi
if [ "$RUN_SOLVER" = 1 ] && ls Tools/LevelSolver/tests/test_*.py >/dev/null 2>&1; then
  (cd Tools/LevelSolver && "$SOLVER_PYTHON" -m unittest discover -s tests -q) >Logs/solver-tests.log 2>&1 & SOLVER_PID=$!
fi
solver_report() {
  [ -z "$SOLVER_PID" ] && return 0
  # Import errors / zero tests must not pass silently (#52).
  if wait "$SOLVER_PID" && grep -qE '^Ran [1-9]' Logs/solver-tests.log && ! grep -qE '^(ERROR|FAIL):' Logs/solver-tests.log; then
    echo "[verify] solver tests: $(grep -E '^Ran ' Logs/solver-tests.log) ($SOLVER_PYTHON)"; return 0
  fi
  echo "[verify] SOLVER TESTS FAILED (Logs/solver-tests.log):"; grep -E "^(FAIL|ERROR):|^Ran |^FAILED" Logs/solver-tests.log | head -20; return 2
}

GENLOG=Logs/generate.log
RUN_OPTS=(--editor-version 6000.3.28f1)
GEN_ARGS=(-executeMethod NullSpace.EditorTools.LevelSceneGenerator.GenerateAllBatch)
if [ "$MODE" = generate ]; then
  GENLOG=Logs/generate-graphics.log
  # t() below would kill only the CLI and leave its Editor running after the lock is released: let the CLI stop it first.
  RUN_OPTS+=(--timeout 1440)
  if [ "$NOGFX" = 1 ]; then GENLOG=Logs/generate-nographics.log; GEN_ARGS=(-nographics "${GEN_ARGS[@]}"); fi
fi
echo "[verify] generate ($GENLOG)"
rm -f "$GENLOG" # never read a previous run's log if this one writes none
t 1500 unity run "$PWD" "${RUN_OPTS[@]}" -- "${GEN_ARGS[@]}" -logFile "$GENLOG" >/dev/null 2>&1
GEN=$?
if [ ! -f "$GENLOG" ]; then echo "[verify] generator failed (exit $GEN): no log $GENLOG"; exit 1; fi
ERRS=$(grep -E "error CS[0-9]+" "$GENLOG" | sed 's/^.*Assets/Assets/' | sort -u | head -30)
EXC=$(grep -nE "^[A-Za-z.]*Exception" "$GENLOG" | head -5)
if [ -n "$ERRS" ]; then echo "[verify] COMPILE ERRORS:"; echo "$ERRS"; exit 1; fi
if [ $GEN -ne 0 ] || [ -n "$EXC" ]; then
  echo "[verify] generator failed (exit $GEN):"; echo "$EXC"
  [ -n "$EXC" ] && grep -A8 -m1 -E "^[A-Za-z.]*Exception" "$GENLOG" | grep "_Project" | head -6
  exit 1
fi
if [ "$MODE" = generate ]; then
  if ! grep -qE "^\[LevelSceneGenerator\] Generated [1-9][0-9]* scene" "$GENLOG"; then
    echo "[verify] generator failed: no 'Generated N scene(s)' line in $GENLOG"; exit 1
  fi
  GOT=0; grep -qE "Forcing GfxDevice: Null|NullGfxDevice" "$GENLOG" && GOT=1
  if [ "$GOT" != "$NOGFX" ]; then
    echo "[verify] generator failed: wrong graphics device (no-graphics asked $NOGFX, log says $GOT): $GENLOG"; exit 1
  fi
fi
echo "[verify] generate ok"

RC=0
if [ "$MODE" = edit ] || [ "$MODE" = play ] || [ "$MODE" = smoke ]; then
  EFILTER="$FILTER"; [ "$MODE" = smoke ] && EFILTER=NullSpace
  rm -f TestResults/EditMode.xml # never summarise a previous run's results if this one writes none
  t 900 unity test "$PWD" --mode EditMode --filter "$EFILTER" --output TestResults/EditMode.xml >/dev/null 2>&1
  ERC=$?
  reap
  summary TestResults/EditMode.xml $ERC || RC=2
fi
[ "$MODE" = smoke ] && FILTER="$SCOPED"
# One PlayMode shard: $1 = project dir, $2 = filter, $3 = results xml (absolute or relative to this tree).
run_play() {
  rm -f "$3.rc"
  rm -f "$3"
  t 4800 unity test "$1" --mode PlayMode --filter "$2" --output "$3" >/dev/null 2>&1
  echo $? > "$3.rc"
}
# Sibling copy of this working tree for shard $1 (uncommitted changes included). Its Library starts as an APFS clone.
sync_shard() {
  local dir="$PWD-shard$1"
  mkdir -p "$dir"
  if [ ! -d "$dir/Library" ]; then echo "[verify] shard $1: cloning Library to $dir"; cp -cR Library "$dir/Library"; fi
  rsync -a --delete --exclude 'InitTestScene*' --exclude '__pycache__' Assets Packages ProjectSettings Tools Documentation "$dir/" || return 1
  mkdir -p "$dir/Logs"
}

if [ "$MODE" = play ] || [ "$MODE" = play-only ] || [ "$MODE" = smoke ]; then
  START=$(date +%s)
  if [ "$SHARDS" -le 1 ]; then
    run_play "$PWD" "$FILTER" TestResults/PlayMode.xml
    reap
    summary TestResults/PlayMode.xml "$(cat TestResults/PlayMode.xml.rc 2>/dev/null || echo 1)" || RC=2
    if [ -n "$SCOPED" ]; then
      ITEMS=""; [ "$MODE" = smoke ] && ITEMS="$PLAY"
      python3 Tools/test_filter.py check TestResults/PlayMode.xml "$SCOPED" "$ITEMS" || { [ "$RC" = 0 ] && RC=4; }
    fi
  else
    PLAN=$(python3 Tools/test_shards.py plan "$SHARDS" 2>Logs/shard-plan.log) || { echo "[verify] shard plan failed"; exit 1; }
    echo "[verify] PlayMode in $SHARDS shards ($(cat Logs/shard-plan.log)); fixed step fps=$NULLSPACE_TEST_FPS; exhaustive='$EXHAUSTIVE'"
    PIDS=""; N=0; RESULTS=""
    while IFS= read -r F; do
      N=$((N+1)); OUT="$PWD/TestResults/PlayMode-shard$N.xml"; RESULTS="$RESULTS $OUT"
      if [ "$N" = 1 ]; then F1="$F"; OUT1="$OUT"; continue; fi
      sync_shard "$N" || { echo "[verify] shard $N sync failed"; exit 1; }
      run_play "$PWD-shard$N" "$F" "$OUT" & PIDS="$PIDS $!"
    done <<< "$PLAN"
    run_play "$PWD" "$F1" "$OUT1"
    wait $PIDS
    reap
    for N in $(seq 2 "$SHARDS"); do (cd "$PWD-shard$N" && reap); done
    for R in $RESULTS; do summary "$R" "$(cat "$R.rc" 2>/dev/null || echo 1)" || RC=2; done
    [ "$RC" = 0 ] && [ "$EXHAUSTIVE" = '.*' ] && python3 Tools/test_shards.py record $RESULTS
  fi
  echo "[verify] PlayMode wall time $(( $(date +%s) - START )) s"
fi
solver_report || RC=2
exit $RC
