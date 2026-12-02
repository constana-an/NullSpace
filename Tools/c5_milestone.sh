#!/bin/bash
# Chapter 5 milestone acceptance runner (uses existing macOS build; does NOT build).
# Ties together Documentation/Archive/Handoff/Handoff_2026-11-27b_Main.md §4.
set -euo pipefail

cd "$(dirname "$0")/.."

APP_BUNDLE="Builds/macOS/NullSpace.app"
APP_BIN="$APP_BUNDLE/Contents/MacOS/NULL SPACE"
LOG_DIR="Logs"
VIDEO_DIR="Screenshots/c5_video"

CHAIN_LOG="$LOG_DIR/autoplay-chain.log"
NIGHT_LOG="$LOG_DIR/autoplay-night-record.log"
DAY_LOG="$LOG_DIR/autoplay-day-record.log"
BUILD_LOG="$LOG_DIR/build-macos.log"

NIGHT_FRAMES="$LOG_DIR/frames_night"
DAY_FRAMES="$LOG_DIR/frames_day"
NIGHT_MP4="$VIDEO_DIR/Ch5_Monument_DayNight.mp4"
DAY_MP4="$VIDEO_DIR/Ch5_Monument_DayEnding.mp4"

MIN_FREE_GB=10

usage() {
  cat <<'EOF'
Usage: Tools/c5_milestone.sh <command> [args...]

Commands (each step can run independently; does NOT run Unity build):
  chain                          Headless full-chain -autoplay -> Logs/autoplay-chain.log
  night-record                   Windowed 1080p60 -autoplay -night -record -> Logs/frames_night/
  day-record                     Windowed 1080p60 -autoplay -level Level_C5_Monument -record -> Logs/frames_day/
  encode <frames_dir> <out.mp4>  Encode frames to mp4 via ffmpeg; delete frames_dir only after
                                 ffprobe confirms duration > 0
  check [logfile...]             Run Tools/check_player_log.py on step logs (or given logfiles)
  all                            Run chain -> night-record -> encode -> day-record -> encode -> check
  --help, -h                     Show this help message
EOF
}

require_app() {
  if [ ! -d "$APP_BUNDLE" ] || [ ! -x "$APP_BIN" ]; then
    echo "error: macOS build not found at '$APP_BIN'. Build first before running $0." >&2
    exit 1
  fi
}

require_disk_space() {
  local target_dir="$1"
  mkdir -p "$target_dir"
  python3 - "$target_dir" "$MIN_FREE_GB" <<'EOF'
import shutil, sys
path = sys.argv[1]
min_gb = float(sys.argv[2])
free_bytes = shutil.disk_usage(path).free
free_gb = free_bytes / (1024 ** 3)
if free_gb < min_gb:
    print(
        f"error: insufficient disk space in {path}: {free_gb:.2f} GB free (< {min_gb:.0f} GB required)",
        file=sys.stderr,
    )
    sys.exit(1)
print(f"[c5_milestone] disk check ok: {free_gb:.2f} GB free (>= {min_gb:.0f} GB)")
EOF
}

cmd_chain() {
  require_app
  mkdir -p "$LOG_DIR"
  echo "[c5_milestone] running headless full-chain autoplay -> $CHAIN_LOG"
  caffeinate -i "$APP_BIN" -batchmode -nographics -autoplay -logFile "$PWD/$CHAIN_LOG"
}

run_record() {
  local frames_dir="$1"
  local log_file="$2"
  shift 2
  require_app
  require_disk_space "$LOG_DIR"
  # Never silently discard an earlier recording that was not encoded yet.
  if [ -d "$frames_dir" ] && [ -n "$(ls -A "$frames_dir" 2>/dev/null)" ]; then
    echo "error: $frames_dir is not empty (unencoded frames from an earlier run?). Encode or remove it first." >&2
    exit 1
  fi
  mkdir -p "$frames_dir" "$LOG_DIR"
  echo "[c5_milestone] recording -> $frames_dir (log: $log_file)"
  caffeinate -i -u open -W -g -n "$APP_BUNDLE" --args \
    -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 \
    "$@" -record "$PWD/$frames_dir" -recordFps 60 -recordQuality 85 \
    -logFile "$PWD/$log_file"
}

cmd_night_record() {
  run_record "$NIGHT_FRAMES" "$NIGHT_LOG" -autoplay -night
}

cmd_day_record() {
  run_record "$DAY_FRAMES" "$DAY_LOG" -autoplay -level Level_C5_Monument
}

cmd_encode() {
  if [ "$#" -ne 2 ]; then
    echo "usage: Tools/c5_milestone.sh encode <frames_dir> <out.mp4>" >&2
    exit 2
  fi
  local frames_dir="$1"
  local out_mp4="$2"

  if [ ! -d "$frames_dir" ]; then
    echo "error: frames directory not found: $frames_dir" >&2
    exit 1
  fi
  # FrameRecorder numbers frames from frame_000000.jpg.
  if [ ! -f "$frames_dir/frame_000000.jpg" ]; then
    echo "error: no frame_000000.jpg found in $frames_dir" >&2
    exit 1
  fi

  mkdir -p "$(dirname "$out_mp4")"
  echo "[c5_milestone] encoding $frames_dir -> $out_mp4"
  local frame_count
  frame_count="$(find "$frames_dir" -name 'frame_*.jpg' | wc -l | tr -d ' ')"
  ffmpeg -y -framerate 60 -start_number 0 -i "$frames_dir/frame_%06d.jpg" \
    -c:v libx264 -crf 21 -pix_fmt yuv420p -movflags +faststart "$out_mp4"

  local duration
  duration="$(ffprobe -v error -show_entries format=duration -of default=noprint_wrappers=1:nokey=1 "$out_mp4")"
  python3 - "$out_mp4" "$duration" "$frame_count" <<'EOF'
import sys
path = sys.argv[1]
raw = sys.argv[2].strip()
frames = int(sys.argv[3])
try:
    dur = float(raw)
except ValueError:
    print(f"error: ffprobe returned invalid duration '{raw}' for {path}", file=sys.stderr)
    sys.exit(1)
if dur <= 0.0:
    print(f"error: encoded mp4 has non-positive duration ({dur}s): {path}", file=sys.stderr)
    sys.exit(1)
expected = frames / 60.0
if abs(dur - expected) > 1.0:
    print(f"error: {path} is {dur:.2f}s but {frames} frames @60 fps = {expected:.2f}s; keeping frames", file=sys.stderr)
    sys.exit(1)
print(f"[c5_milestone] verified {path} duration={dur:.2f}s ({frames} frames)")
EOF

  echo "[c5_milestone] deleting frames directory: $frames_dir"
  rm -rf "$frames_dir"
}

cmd_check() {
  local rc=0
  if [ "$#" -gt 0 ]; then
    for logfile in "$@"; do
      if ! python3 Tools/check_player_log.py "$logfile"; then
        rc=1
      fi
    done
    return "$rc"
  fi

  local any_autoplay=0
  for logfile in "$CHAIN_LOG" "$NIGHT_LOG" "$DAY_LOG"; do
    if [ -f "$logfile" ]; then
      any_autoplay=1
      if ! python3 Tools/check_player_log.py "$logfile" --expect-pass-all; then
        rc=1
      fi
    else
      echo "[check] MISSING: $logfile" >&2
      rc=1
    fi
  done

  if [ -f "$BUILD_LOG" ]; then
    if ! python3 Tools/check_player_log.py "$BUILD_LOG" --max-greybox 0 --expect-dome Level_C5_Monument; then
      rc=1
    fi
  fi

  if [ "$any_autoplay" -eq 0 ]; then
    echo "error: no milestone autoplay logs found in $LOG_DIR/" >&2
    return 1
  fi
  return "$rc"
}

cmd="${1:-}"
case "$cmd" in
  ""|-h|--help|help)
    usage
    exit 0
    ;;
  chain)
    shift
    cmd_chain "$@"
    ;;
  night-record)
    shift
    cmd_night_record "$@"
    ;;
  day-record)
    shift
    cmd_day_record "$@"
    ;;
  encode)
    shift
    cmd_encode "$@"
    ;;
  check)
    shift
    cmd_check "$@"
    ;;
  all)
    cmd_chain
    cmd_night_record
    cmd_encode "$NIGHT_FRAMES" "$NIGHT_MP4"
    cmd_day_record
    cmd_encode "$DAY_FRAMES" "$DAY_MP4"
    cmd_check
    ;;
  *)
    echo "error: unknown command '$cmd'" >&2
    usage >&2
    exit 2
    ;;
esac
