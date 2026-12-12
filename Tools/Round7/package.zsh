#!/bin/zsh
# Usage: zsh Tools/Round7/package.zsh /path/to/Round6
set -eu
here=${0:A:h}
root=${here:h:h}
src="${1:A}"
[[ "$(<"$src/version.txt")" == '2026.12.12.1127-f148a337-dirty' ]] || { print -u2 'Wrong reference build'; exit 2; }
app="$src/NullSpace.app"
codesign --verify --deep --strict "$app"
mkdir -p "$root/Builds"
stage=$(mktemp -d "$root/Builds/ns7.XXXXXXXX")
out="$stage/Round7"
mkdir -p "$out/运行文件"
ditto "$app" "$out/运行文件/NullSpace.app"
cp "$here/给玩家.txt" "$out/"
cp "$here/events.awk" "$src/version.txt" "$out/运行文件/"
for id in P01 P02 P03 P04; do
  cp "$here/player.command" "$out/$id.command"
  chmod 755 "$out/$id.command"
  zsh -n "$out/$id.command"
done
codesign --verify --deep --strict "$out/运行文件/NullSpace.app"
(cd "$stage" && /usr/bin/zip -qry -y NullSpace-Round7-macOS.zip Round7)
unzip -tq "$stage/NullSpace-Round7-macOS.zip"
mv -n "$stage/NullSpace-Round7-macOS.zip" "$root/Builds/"
if [[ -f "$stage/NullSpace-Round7-macOS.zip" ]]; then
  print -u2 "An existing archive was preserved. New package in $stage"
  exit 2
fi
print "Staged in $stage"
shasum -a 256 "$root/Builds/NullSpace-Round7-macOS.zip"
