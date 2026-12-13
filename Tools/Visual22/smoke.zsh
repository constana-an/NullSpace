#!/bin/zsh
# Check in a separate directory first, before selecting which launchers to offer.
set -eu
set -C
cd "${0:a:h}/../.."
O="${1:A}"
base="$PWD/Builds/Visual22"
mkdir "$O"
for n in 1 2;do
    mkdir "$O/$n"
    ln -s "$base/v22.0-parallel$n/NullSpace.app" "$O/$n/NullSpace.app"
done
echo '{"steps":["settle","wait .45","probe ready","shot start"]}' > "$O/check.json"
for name in 22-量两次 22-两张票 22-光剪 22-折纸 21-学校走廊 23-夜厅门牌 24-雪宿门槛;do
    n=1
    if [[ "$name" == 22-* ]];then n=2;fi
    path22="$O/$n/$name.command"
    install -m 755 Tools/Visual22/play.command "$path22"
    for attempt in {1..3};do
        if [[ "${2:-}" == --during-editor ]];then
            [[ -s Logs/.verify.lock/owner && ! -e "$base/Evidence/parallel-fb8b2cd2/levels/27" ]] || exit 2
        fi
        out="$O/$name-$attempt"
        mkdir "$out"
        rc=0
        caffeinate -dimsu perl -e 'alarm shift; exec @ARGV' 100 "$path22" -tour shots -tourShots "$O/check.json" \
            -tourOut "$out" -monitor 1 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -frametimes \
            </dev/null > "$out/console.txt" 2>&1 || rc=$?
        profile="$(head -1 "$out/console.txt" | cut -d ' ' -f2-)"
        log="$profile/player.log"
        echo "$(date) $name $attempt $rc $profile"
        if [[ "$rc" == 0 && -s "$out/start.png" && -s "$log" ]] && grep -Fq '[Tour] PASS' "$log" &&
           ! grep -Eq 'focus=False|focus=lost|reason=paused|^Shader error|Exception:' "$log";then
            echo "$log" > "$O/$name.ok"
            break
        fi
    done
done
