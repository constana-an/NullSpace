#!/bin/zsh
# Continuous-mirror amendment §5: frame time while a crank turns a mirror (live mask redraw), in the Release build,
# vSync on, native fullscreen. Runs the Level_C5_Monument autoplay (5 mirror turns: M_H x3, M_D, M_N) with
#   * the build's own per-turn log  [FrameTimes] mirror-turn ... frames= avgMs= p95Ms= maxMs= wallBegin= wallEnd=
#   * the per-second log           [FrameTimes] sec=N frames=... (frames per second)
#   * ioreg -c IOAccelerator "Device Utilization %" every 0.5 s (wall-clock stamped)
#   * the Metal HUD log (MTL_HUD_ENABLED=1 MTL_HUD_LOG_ENABLED=1) from the unified log
# and prints, per turn: frames, fps, p95 / max frame ms, GPU utilization median / max during the turn.
#
# Needs: the screen awake and nobody using the machine (takes the foreground, fullscreen); a current Release build
# (Builds/macOS/NullSpace.app, BuildScript.BuildMacOS). Takes about 8-10 minutes (the level's robot runs ~6 min real
# time, the five turns are ~25 s of it). Writes Logs/mirror_ft/<stamp>/{player.log, ioreg.tsv, metalhud.log, summary.txt}.
# Pass -novsync as $1 to see headroom instead of the display rate.
# Acceptance (amendment §5): turning stays at 60 fps; the art line's ruler: p95 <= 17 ms, GPU utilization median ~<= 50 %.
set -u
cd "$(dirname "$0")/.."
ROOT=$PWD
APP="$ROOT/Builds/macOS/NullSpace.app/Contents/MacOS/NULL SPACE"
[ -x "$APP" ] || { echo "no build at $APP"; exit 1; }
OUT="$ROOT/Logs/mirror_ft/$(date +%Y%m%d-%H%M%S)"
mkdir -p "$OUT"
EXTRA=("${@}")

# GPU utilization sampler (no sudo): wall-clock seconds <tab> Device Utilization %
python3 - "$OUT/ioreg.tsv" <<'PY' &
import re, subprocess, sys, time
out = open(sys.argv[1], 'w', buffering=1)
while True:
    text = subprocess.run(['ioreg', '-r', '-d', '1', '-c', 'IOAccelerator'], capture_output=True, text=True).stdout
    m = re.search(r'"Device Utilization %"\s*=\s*(\d+)', text)
    out.write(f'{time.time():.3f}\t{m.group(1) if m else "nan"}\n')
    time.sleep(0.5)
PY
SAMPLER=$!
log stream --style compact --predicate 'eventMessage CONTAINS "metal-HUD"' > "$OUT/metalhud.log" 2>/dev/null &
HUDLOG=$!
trap 'kill $SAMPLER $HUDLOG 2>/dev/null' EXIT

echo "running the C5 autoplay in the build (about 6-8 min); logs in $OUT"
MTL_HUD_ENABLED=1 MTL_HUD_LOG_ENABLED=1 caffeinate -i -u perl -e 'alarm shift; exec @ARGV' 1500 "$APP" \
    -screen-fullscreen 1 -autoplay -level Level_C5_Monument -frametimes ${EXTRA[@]+"${EXTRA[@]}"} \
    -logFile "$OUT/player.log" </dev/null
RC=$?
kill $SAMPLER $HUDLOG 2>/dev/null

python3 - "$OUT" "$RC" <<'PY' | tee "$OUT/summary.txt"
import re, statistics, sys
out, rc = sys.argv[1], sys.argv[2]
log = open(f'{out}/player.log', errors='replace').read()
gpu = []
for line in open(f'{out}/ioreg.tsv'):
    t, v = line.split('\t')
    if v.strip() != 'nan': gpu.append((float(t), float(v)))
print(f'exit code {rc}; ' + ('; '.join(re.findall(r'\[Autoplay\] (PASS[^\n]*|FAIL[^\n]*)', log)[-1:]) or 'no autoplay result'))
start = re.search(r'\[FrameTimes\] start ([^\n]*)', log)
print('display:', start.group(1) if start else '?')
turns = re.findall(r'\[FrameTimes\] mirror-turn level=\S+ id=(\S+) frames=(\d+) avgMs=([\d.]+) p95Ms=([\d.]+) maxMs=([\d.]+) '
                   r'wallBegin=([\d.]+) wallEnd=([\d.]+)', log)
if not turns: print('no mirror-turn lines (old build?)')
for mid, frames, avg, p95, mx, b, e in turns:
    b, e = float(b), float(e)
    g = [v for t, v in gpu if b <= t <= e + 0.25]
    gs = f'GPU util median {statistics.median(g):.0f} % max {max(g):.0f} % ({len(g)} samples)' if g else 'GPU util: no sample'
    print(f'{mid}: {e - b:.1f} s, {frames} frames ({int(frames) / max(e - b, 1e-3):.1f} fps), avg {avg} ms, p95 {p95} ms, '
          f'max {mx} ms; {gs}')
hud = sum(1 for _ in open(f'{out}/metalhud.log')) if True else 0
print(f'Metal HUD log lines: {hud} ({out}/metalhud.log; per-frame GPU time, match by wall time)')
seg = re.findall(r'\[FrameTimes\] segment=ALL [^\n]*', log)
print(seg[-1] if seg else '')
PY
