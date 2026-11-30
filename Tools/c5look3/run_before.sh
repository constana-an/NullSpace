#!/bin/bash
# Night "before" set: back up the current H1 compiled rooms + BoulleeRooms.json (sha256), put BASE's versions in,
# run the night list, restore, and check every file's sha256 against the backup. BASE defaults to c1c64875 (main
# before c5-look3 r3). The night light fix (f453520d) stays in: only the H1 look changes.
set -u
cd "$(git rev-parse --show-toplevel)"
BASE="${BASE:-c1c64875}"
C=Assets/_Project/Art/CompiledBoullee/Level_C5_Monument
FILES=(Assets/_Project/Data/Styles/BoulleeRooms.json)
for r in Room_H1 "Room_H1@Night"; do for f in Light.exr Room.fbx manifest.json; do FILES+=("$C/$r/$f"); done; done
B=Logs/c5look3_before_backup; rm -rf "$B"; mkdir -p "$B"
for f in "${FILES[@]}"; do mkdir -p "$B/$(dirname "$f")"; cp -p "$f" "$B/$f"; done
( for f in "${FILES[@]}"; do shasum -a 256 "$f"; done ) > "$B/sha256.txt"; cat "$B/sha256.txt"
bad=0
for f in "${FILES[@]}"; do
  if [ "$(git check-attr filter -- "$f" | awk '{print $NF}')" = lfs ]; then git show "$BASE:$f" | git lfs smudge -- "$f" > "$f"
  else git show "$BASE:$f" > "$f"; fi
  [ -s "$f" ] || { echo "empty $f"; bad=1; }
done
if [ "$bad" = 0 ]; then Tools/c5look3/run_shots.sh night "${OUT:-Screenshots/c5_look3/int_night_before}"; rc=$?; else rc=4; fi
for f in "${FILES[@]}"; do cp -p "$B/$f" "$f"; done
if shasum -a 256 -c "$B/sha256.txt"; then echo "RESTORED OK"; else echo "RESTORE MISMATCH"; rc=3; fi
git status --short -- "${FILES[@]}"
exit $rc
