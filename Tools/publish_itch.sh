#!/bin/bash
# Build the Windows play-test player and push it to itch.io with butler (delta upload; the itch app updates
# installed copies automatically). Saves live outside the game folder (%USERPROFILE%\AppData\LocalLow\NullSpace\
# NULL SPACE\ + registry), so an update keeps the player's progress.
#
#   Tools/publish_itch.sh              build (Release, Windows x64) + push
#   Tools/publish_itch.sh --skip-build push the existing Builds/Windows/NullSpace (version from Builds/Windows/version.txt)
#   Tools/publish_itch.sh --dry-run    build (unless --skip-build) and print the butler command without pushing
#
# Needs: butler on PATH (or ~/Library/Application Support/itch/apps/butler/butler) and `butler login` done once;
# Assets/_Project/Resources/ReleaseChannel.json "itchTarget" = "<itch user>/<game slug>". The channel name is
# "windowsChannel" from the same file, so the in-game update check reads the channel this script pushes.
# Uses the verify.sh lock so it never starts a second Unity process on this project.
set -euo pipefail
cd "$(dirname "$0")/.."

SKIP_BUILD=0; DRY_RUN=0
for arg in "$@"; do
  case "$arg" in
    --skip-build) SKIP_BUILD=1 ;;
    --dry-run) DRY_RUN=1 ;;
    *) echo "unknown option: $arg"; exit 64 ;;
  esac
done

CONFIG="Assets/_Project/Resources/ReleaseChannel.json"
read_config() { /usr/bin/python3 -c "import json,sys; print(json.load(open('$CONFIG')).get(sys.argv[1],'').strip())" "$1"; }
TARGET="$(read_config itchTarget)"
CHANNEL="$(read_config windowsChannel)"
if [ -z "$TARGET" ] || [ -z "$CHANNEL" ]; then
  echo "[publish] set itchTarget (user/game) and windowsChannel in $CONFIG first"; exit 1
fi

BUTLER="$(command -v butler || true)"
[ -z "$BUTLER" ] && [ -x "$HOME/Library/Application Support/itch/apps/butler/butler" ] \
  && BUTLER="$HOME/Library/Application Support/itch/apps/butler/butler"
if [ -z "$BUTLER" ] && [ "$DRY_RUN" = 0 ]; then echo "[publish] butler not found (install it and run 'butler login')"; exit 1; fi

export PATH="$HOME/.unity/bin:$PATH" UNITY_NON_INTERACTIVE=1 UNITY_NO_BANNER=1 UNITY_NO_CONSENT_PROMPT=1
t(){ perl -e 'alarm shift; exec @ARGV' "$@" </dev/null; }

if [ "$SKIP_BUILD" = 0 ]; then
  LOCK="Logs/.verify.lock"; mkdir -p Logs
  for i in $(seq 1 360); do
    if mkdir "$LOCK" 2>/dev/null; then break; fi
    [ "$i" = 1 ] && echo "[publish] waiting for the verify lock (owner: $(cat "$LOCK/owner" 2>/dev/null))"
    [ "$i" = 360 ] && { echo "[publish] lock timeout"; exit 3; }
    sleep 10
  done
  echo "$$ $(date +%H:%M:%S) publish" > "$LOCK/owner"
  trap 'rm -rf "$LOCK"' EXIT
  rm -f Builds/Windows/version.txt
  echo "[publish] building Windows x64 (Logs/build-windows.log)"
  if ! t 2400 unity build "$PWD" --target StandaloneWindows64 \
       --execute-method NullSpace.EditorTools.BuildScript.BuildWindows --log-file Logs/build-windows.log; then
    echo "[publish] build failed; see Logs/build-windows.log"; exit 1
  fi
  rm -rf "$LOCK"; trap - EXIT
fi

VERSION_FILE="Builds/Windows/version.txt"
[ -f "$VERSION_FILE" ] || { echo "[publish] $VERSION_FILE missing (build did not finish?)"; exit 1; }
[ -f "Builds/Windows/NullSpace/NullSpace.exe" ] || { echo "[publish] Builds/Windows/NullSpace/NullSpace.exe missing"; exit 1; }
VERSION="$(tr -d '[:space:]' < "$VERSION_FILE")"
case "$VERSION" in *-dirty) echo "[publish] warning: $VERSION was built with uncommitted changes" ;; esac

CMD=("${BUTLER:-butler}" push "Builds/Windows/NullSpace" "$TARGET:$CHANNEL" --userversion "$VERSION"
     --ignore "*_BurstDebugInformation_DoNotShip" --ignore "*_BackUpThisFolder_ButDontShipItWithYourGame")
if [ "$DRY_RUN" = 1 ]; then
  printf '[publish] dry run:'; printf ' %q' "${CMD[@]}"; echo; exit 0
fi
echo "[publish] pushing $VERSION to $TARGET:$CHANNEL"
"${CMD[@]}"
echo "[publish] done. Check processing with: butler status $TARGET:$CHANNEL"
