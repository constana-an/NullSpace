#!/bin/bash
# Agent-friendly verification: regenerate scenes from JSON, then run tests, and print a short summary.
# Serialised with a lock so several agents can call it without starting two Unity processes on this project.
#
#   Tools/verify.sh auto       THE DEFAULT FOR AGENTS (testing policy 2026-12-03, CLAUDE.md "测试分级"): picks what to run
#                              from the change set since the last green run (Tools/test_impact.py): nothing (docs, Blender
#                              sources), EditMode only, EditMode + smoke + the PlayMode classes the change names (sharded
#                              when it is big), or the whole `play` tier (shared runtime). Never the [Exhaustive] tier.
#                              BASE=<rev> overrides the base; the decision and its reasons are printed first.
#   Tools/verify.sh            generate + EditMode
#   Tools/verify.sh generate   generate only (same lock): no EditMode / PlayMode / solver tests -> Logs/generate-graphics.log
#   NULLSPACE_NOGRAPHICS=1 Tools/verify.sh generate   the same with Unity's -nographics (what `unity build` uses)
#                                                     -> Logs/generate-nographics.log
#       Each run replaces only its own log (other modes write Logs/generate.log); both overwrite the same scenes, so
#       keep what you want to compare before the second run. Fails (1) without the generator's "Generated N scene(s)"
#       line, or when the log's graphics device is not the one asked for. NULLSPACE_NOGRAPHICS is refused (64) in every
#       other mode: the tests render.
#   Tools/verify.sh play       generate + EditMode + PlayMode without the [Exhaustive] robot tests (core + main solutions)
#   Tools/verify.sh full       the same with every [Exhaustive] test: the release gate (milestones) and the daily full run
#                              (every auto / play run says when the last green full is more than 24 h old)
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
#   SHARDS (default 3 for play/full with no FILTER and for auto runs planned over 300 s, else 1; 1 whenever the disk
#                                    has under 15 GB free)  PlayMode is split by class into balanced shards
#                                    (Tools/test_shards.py, timings per tier in Tools/test_timings.json, recorded after
#                                    every green run) that run in parallel, shard 1 here and the others in sibling
#                                    copies ../NullSpace-shardN (rsync of this tree + their own Library).
#   Scene generation is cached (Editor/GenerateCache.cs): the PlayMode / EditMode prebuild steps no longer regenerate
#                                    every scene when nothing changed. NULLSPACE_GENERATE_FORCE=1 forces it.
#   Every run also runs the level solver's Python tests the change set can affect (wrong routes are proved there, not
#   walked by robots); SOLVER=1 runs all of them (milestones), SOLVER=0 none.
#
# Exit code: 0 = all green; 1 = compile error / generator exception; 2 = test failures; 3 = lock timeout;
#            4 = tests green, but what ran is not what was asked for; 64 = bad arguments or refused, nothing started.
# Requires the Unity Editor for this project to be closed.
set -u
cd "$(dirname "$0")/.."
export PATH="$HOME/.unity/bin:$PATH" UNITY_NON_INTERACTIVE=1 UNITY_NO_BANNER=1 UNITY_NO_CONSENT_PROMPT=1
t(){ perl -e 'alarm shift; exec @ARGV' "$@" </dev/null; }
# auto enforces the regressions affected by the change. REGRESSION=case-id[,case-id] also
# covers fixes outside the watched paths. Unfiltered play/full require the complete fast catalog.
MODE="${1:-edit}"
REQUIRED_CASES=""
if [ -n "${REGRESSION:-}" ] && [ "$MODE" != auto ]; then
  echo "[verify] REGRESSION is for auto only"; exit 64
fi
ORIG_MODE="$MODE"
FILTER_GIVEN="${FILTER:-}"
FILTER="${FILTER:-NullSpace}"
# Fast core PlayMode classes (2026-11-09 timings, ~4 min): movement, traversal, rotation, connect, boxes, each ch3 mechanic.
SMOKE="PlayerMovementTests|InputHygienePlayTests|DoorFrameSlidePlayTests|ConnectTraversalPlayTests|RoomRotationPlayTests|ObjectsPlayTests|FoldPlayTests|DualAxisPlayTests|LightBeamPlayTests|CutPlayTests|ChaptersV2PlayTests|GreyboxScenePlayTests"
PLAY="${PLAY:-}"
export NULLSPACE_TEST_FPS="${NULLSPACE_TEST_FPS:-60}"
EXHAUSTIVE="${EXHAUSTIVE:-}"
case "$MODE" in
  auto|edit|play|play-only|smoke|full|generate) ;;
  *) echo "[verify] unknown mode '$MODE' (auto | edit | play | play-only | smoke | full | generate)"; exit 64 ;;
esac
LAST_GREEN=Logs/verify-last-green; LAST_FULL=Logs/verify-last-full
full_due() { # prints a reminder when no green full run in this tree is younger than 24 h
  local t=0; [ -f "$LAST_FULL" ] && t=$(awk '{print $2}' "$LAST_FULL")
  local age=$(( $(date +%s) - ${t:-0} ))
  if [ "$age" -gt 86400 ]; then
    if [ "$t" = 0 ]; then echo "[verify] DAILY FULL DUE: no green 'Tools/verify.sh full' recorded in this tree"
    else echo "[verify] DAILY FULL DUE: last green full $(( age / 3600 )) h ago ($(awk '{print $1}' "$LAST_FULL" | cut -c1-10))"; fi
    echo "[verify]   run 'Tools/verify.sh full' when the current work is done (CLAUDE.md 测试分级)"
  fi
}
AUTO_SCOPED=""
if [ "$MODE" = auto ]; then
  [ -n "$FILTER_GIVEN" ] && { echo "[verify] REFUSED: auto picks its own filter; use play-only for a FILTER"; exit 64; }
  DECISION=$(python3 Tools/test_impact.py ${BASE:+--base "$BASE"}) || { echo "[verify] test_impact.py failed"; exit 1; }
  eval "$DECISION"
  full_due
  case "$IMPACT" in
    none) echo "[verify] auto: nothing to test"; exit 0 ;;
    edit) MODE=edit ;;
    play) MODE=play ;;
    scoped) MODE=smoke; PLAY="$CLASSES"; AUTO_SCOPED=1 ;;
    *) echo "[verify] auto: bad decision '$IMPACT'"; exit 1 ;;
  esac
  echo "[verify] auto -> $MODE${PLAY:+ (+ ${PLAY//|/, })}"
elif [ "$MODE" = play ] || [ "$MODE" = smoke ]; then
  full_due
fi
NOGFX="${NULLSPACE_NOGRAPHICS:-0}"
case "$NOGFX:$MODE" in
  0:*|1:generate) ;;
  *) echo "[verify] REFUSED: NULLSPACE_NOGRAPHICS='$NOGFX' with '$MODE' (only 1, and only with generate)"; exit 64 ;;
esac
if [ "$MODE" = full ]; then MODE=play; EXHAUSTIVE='.*'; fi
export NULLSPACE_TEST_EXHAUSTIVE="$EXHAUSTIVE"
TIER=""; [ -z "$EXHAUSTIVE" ] && TIER=play; [ "$EXHAUSTIVE" = '.*' ] && TIER=full   # timings are recorded per tier
FREE_GB=$(df -g . | awk 'NR==2 {print $4}')
if [ -z "${SHARDS:-}" ]; then
  SHARDS=1; [ "$MODE" = play ] && [ "$FILTER" = NullSpace ] && SHARDS=3
  if [ -n "$AUTO_SCOPED" ]; then
    # a big scoped run (a chapter's classes) is sharded too: the plan below covers only the picked classes
    PLANNED=$(python3 Tools/test_shards.py weight "${TIER:-play}" "$SMOKE|$PLAY") && [ "${PLANNED%.*}" -gt 300 ] && SHARDS=3
  fi
  if [ "$SHARDS" -gt 1 ] && [ "${FREE_GB:-0}" -lt 15 ]; then
    echo "[verify] only ${FREE_GB} GB free: one PlayMode process instead of $SHARDS shards"; SHARDS=1
  fi
fi
# ---- scope guard, before the lock: a refused run starts nothing ----
SCOPED=""   # the PlayMode filter to hold the run to; empty = the whole suite was asked for
case "$MODE" in
  smoke) SCOPED=$(python3 Tools/test_filter.py smoke "$SMOKE" "$PLAY") || exit 64 ;;
  play|play-only) SCOPED="$FILTER_GIVEN" ;;
esac
SHARD_CLASSES=""   # '|' class-name prefixes the shard plan is limited to; empty = every class
if [ -n "$SCOPED" ]; then
  python3 Tools/test_filter.py preflight "$SCOPED" || exit 64
  if [ "$SHARDS" -gt 1 ]; then
    if [ "$MODE" = smoke ]; then SHARD_CLASSES="$SMOKE${PLAY:+|$PLAY}"
    else echo "[verify] REFUSED: SHARDS=$SHARDS ignores a FILTER and would run the whole suite; unset SHARDS"; exit 64; fi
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

# ---- art gate: ArtParts must not place models that are missing or not in git (2026-12-03 main broke on 23 untracked FBX) ----
python3 Tools/art_check.py || { echo "[verify] ART CHECK FAILED (Tools/art_check.py; ART_CHECK=warn to report only)"; exit 1; }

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
# Scoped to the change set since the last green run (Tools/test_impact.py --solver): the cheap all-level checks for any
# level JSON, a chapter's modules for its levels, all of them for solver code. The whole suite took 4.5 h on 2026-12-03
# and every verify waited for it; SOLVER=1 (milestones) runs everything, SOLVER=0 nothing.
SOLVER_PID=""
RUN_SOLVER="${SOLVER:-}"
SOLVER_MODULES=""
[ "$MODE" = generate ] && RUN_SOLVER=0
if [ -z "$RUN_SOLVER" ]; then
  eval "$(python3 Tools/test_impact.py --solver ${BASE:+--base "$BASE"})" || SOLVER_MODULES=""
  if [ -n "$SOLVER_MODULES" ]; then RUN_SOLVER=1; else RUN_SOLVER=0; fi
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
  (cd Tools/LevelSolver && "$SOLVER_PYTHON" run_tests.py ${SOLVER_MODULES:+-m "$SOLVER_MODULES"}) >Logs/solver-tests.log 2>&1 & SOLVER_PID=$!
  echo "[verify] solver tests in the background: ${SOLVER_MODULES:-all modules} (Logs/solver-tests.log)"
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
  export NULLSPACE_GENERATE_FORCE=1   # this mode compares real generations; never a cache hit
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
if [ "$MODE" = play ] && [ "$FILTER" = NullSpace ]; then REQUIRED_CASES=all; fi
REGRESSION_START=$(date +%s)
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
  # same Assets as here, so this tree's scene-generation stamp holds there too (otherwise every shard regenerates once
  # per generator change: ~7 min each, 2026-12-03)
  mkdir -p "$dir/Library/NullSpace"; cp -p Library/NullSpace/generate-stamp*.txt "$dir/Library/NullSpace/" 2>/dev/null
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
    PLAN=$(python3 Tools/test_shards.py plan "$SHARDS" "${TIER:-play}" "$SHARD_CLASSES" 2>Logs/shard-plan.log) || { echo "[verify] shard plan failed"; exit 1; }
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
    if [ -n "$SCOPED" ]; then
      for R in $RESULTS; do python3 Tools/test_filter.py check "$R" "$SCOPED" "" || { [ "$RC" = 0 ] && RC=4; }; done
    fi
    PLAYXML="$RESULTS"
  fi
  # keep the shard plan honest: every green run updates the timings of the classes it ran, in its tier
  if [ "$RC" = 0 ] && [ -n "$TIER" ]; then python3 Tools/test_shards.py record "$TIER" ${PLAYXML:-TestResults/PlayMode.xml}; fi
  # policy check (20 s rule, method-level [Explicit], tests of deleted levels): reported, it does not fail the run
  [ "$RC" = 0 ] && python3 Tools/test_shards.py audit ${PLAYXML:-TestResults/PlayMode.xml} | grep -v " 0 violation" 
  echo "[verify] PlayMode wall time $(( $(date +%s) - START )) s"
fi
solver_report || RC=2
# The lock still belongs to this run. Only pass XML paths that were cleared and rewritten above.
if [ "$RC" = 0 ] && [ -n "$REQUIRED_CASES" ]; then
  reports=(TestResults/EditMode.xml)
  if [ "$MODE" != edit ]; then
    for r in ${PLAYXML:-TestResults/PlayMode.xml}; do reports+=("$r"); done
  fi
  python3 -B Tools/regressions.py check --since "$REGRESSION_START" "$REQUIRED_CASES" "${reports[@]}" || RC=4
fi
if [ "$RC" = 0 ] && { [ "$ORIG_MODE" = auto ] || { [ "$MODE" = play ] && [ "$FILTER" = NullSpace ]; }; }; then
  # the base of the next auto run: only runs that covered the whole change set (auto, play, full) move it
  echo "$(git rev-parse HEAD) $(date +%s) $ORIG_MODE" > "$LAST_GREEN"
  if [ "$MODE" = play ] && [ "$EXHAUSTIVE" = '.*' ] && [ "$FILTER" = NullSpace ] && [ "$ORIG_MODE" = full ]; then
    echo "$(git rev-parse HEAD) $(date +%s)" > "$LAST_FULL"; echo "[verify] green full run recorded ($LAST_FULL)"
  fi
fi
exit $RC
