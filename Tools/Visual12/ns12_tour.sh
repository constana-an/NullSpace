#!/bin/zsh
# V12 tour runner (RUNBOOK C). Usage: ns12_tour.sh <player-exe> <outdir> <level> <mode> [extra args...]
# Exit 0 = valid sample; 1 = failed/invalid (log kept in <outdir>).
player="$1" dir="$2" level="$3" mode="$4"; shift 4
[[ -x "$player" ]] || { echo "no player: $player" >&2; exit 1; }
[[ -e "$dir" ]] && { echo "exists: $dir" >&2; exit 1; }
mkdir -p "$dir/profile"
start=$(date +%s)
caffeinate -dims perl -e 'alarm shift; exec @ARGV' 900 "$player" -operaCandidateProfile "$dir/profile" -level "$level" \
  -tour "$mode" -tourOut "$dir" -screen-fullscreen 0 \
  -screen-width 1920 -screen-height 1080 -frametimes \
  -logFile "$dir/run.log" "$@" >"$dir/console.txt" 2>&1 </dev/null
rc=$?
echo "rc=$rc secs=$(( $(date +%s) - start )) args=$*" > "$dir/meta.txt"
grep -Fq '[Tour] PASS' "$dir/run.log" || { echo "NO PASS rc=$rc: $dir" >&2; exit 1; }
if grep -Eq 'reason=paused|focus=False|focus=lost|\[Tour\] FAIL|^Shader error|^ERROR:|^[A-Za-z.]+Exception:' "$dir/run.log"; then
  echo "INVALID (pause/focus/error): $dir" >&2; echo invalid >> "$dir/meta.txt"; exit 1
fi
grep -Fq '[Tour] start 1920x1080 vSync=1' "$dir/run.log" || { echo "WARN: start line differs: $(grep -F '[Tour] start' "$dir/run.log")" >&2; }
echo "Checked $dir"
