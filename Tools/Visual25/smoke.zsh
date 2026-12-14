#!/bin/zsh
set -eu
set -C
cd "${0:A:h}/../.."
D="$PWD/Builds/Visual25/v25.0-r2"
Z="$PWD/Tools/Visual25"
O="${1:A}"
mkdir "$O"
codesign --verify --deep --strict "$D/NullSpace.app"
for src in retest.command retest.cmd retest.py device.py routes.json bench.py; do
    [[ ! -e "$D/$src" ]]
    cp -p "$Z/$src" "$D/"
done
echo '{"steps":["settle","wait .4","probe ready","shot start"]}' > "$O/steps.json"
for key in 01-折纸拉远 02-折纸原版 03-歌剧院原生 04-歌剧院85 05-两张票原生 06-两张票85;do
    launcher="$D/$key.command"
    [[ ! -e "$launcher" ]]
    install -m 755 "$Z/play.command" "$launcher"
    for attempt in 1 2 3;do
        dest="$O/$key-$attempt"
        mkdir "$dest"
        rc=0
        caffeinate -dimsu perl -e 'alarm shift; exec @ARGV' 100 "$launcher" -tour shots -tourShots "$O/steps.json" -tourOut "$dest" -frametimes </dev/null > "$dest/log" 2>&1 || rc=$?
        profile="$(head -1 "$dest/log" | cut -d ' ' -f2-)"
        log="$profile/player.log"
        target=2880x1864
        case "$key" in
            0[12]-*) target=1920x1080;;
            *85) target=2448x1584;;
        esac
        echo "$(date) $key $attempt $rc $profile"
        if [[ "$rc" == 0 && -s "$dest/start.png" && -s "$log" ]] && grep -Fq '[Tour] PASS' "$log" &&
              grep -Fq "target=$target " "$log" && ! grep -Eq 'focus=False|focus=lost|reason=paused|^Shader error|Exception:' "$log";then
            cp -p "$log" "$dest/player.log"
            echo "$dest" > "$O/$key.ok"
            break
        fi
    done
done
hits=("$O"/*.ok(N))
[[ ${#hits} == 6 ]]
codesign --verify --deep --strict "$D/NullSpace.app"
