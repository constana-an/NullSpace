"""Package the two local release players with separate progress for menu, chapter and spot checks."""
from pathlib import Path
import argparse
import hashlib
import subprocess
import zipfile

builds = Path(__file__).resolve().parents[2] / 'Builds'
mac = builds / 'Round8'
win = builds / 'Round8-Windows'
entries = [
    ('00', '从主菜单继续试玩', 'Menu', None),
    ('01', '新手教程', 'Tutorial', 'Level_01_Entry'),
    ('02', '折痕', 'Fold', 'Level_C3_T1_FirstCrease'),
    ('03', '止于至善', 'School', 'Level_C4_School'),
    ('04', '致牛顿', 'Monument', 'Level_C5_Monument'),
    ('05', '雪宿', 'SnowInn', 'Level_C6_SnowInn'),
    ('06', '歌剧院', 'Opera', 'Level_C7_Opera'),
    ('A', '重力', 'Gravity', 'Level_04_Gravity'),
    ('B', '递送', 'Parcel', 'Level_C1M_05_Parcel'),
    ('C', '双票', 'TwoTickets', 'Level_C3_T3_TwoTickets'),
    ('D', '光路剪切', 'LightCut', 'Level_C3_F2_LightCut'),
]


def launcher(item, windows):
    index, title, key, level = item
    start = f' -level {level}' if level else ''
    if windows:
        path = win / f'{index}-{key}.cmd'
        text = f'''@echo off
setlocal DisableDelayedExpansion
if not defined LOCALAPPDATA exit /b 1
cd /d "%~dp0" || exit /b 1
set "profile=%LOCALAPPDATA%\\NullSpace-Round8\\{key}"
'''
        if level:
            text += '''set "profile=%profile%\\%RANDOM%-%RANDOM%"
if exist "%profile%" exit /b 1
'''
        text += '''if not exist "%profile%" mkdir "%profile%"
if not exist "%profile%" exit /b 1
echo "%profile%"
''' + f'''"NullSpace\\NullSpace.exe" -operaCandidateProfile "%profile%"{start} -logFile "%profile%\\player.log"
'''
        path.write_bytes(text.replace('\n', '\r\n').encode('ascii'))
    else:
        path = mac / f'{index}-{title}.command'
        text = f'''#!/bin/zsh
set -eu
cd "${{0:A:h}}"
profile="$HOME/Library/Application Support/NullSpace-Round8/{key}"
mkdir -p "$profile"
'''
        if level:
            text += f'''profile="$(mktemp -d "$profile/$(date +%Y%m%d-%H%M%S)-XXXXXX")"
echo "本次从《{title}》开始，使用独立存档。"
'''
        else:
            text += 'echo "下次用这个入口打开，可以继续上次的进度。"\n'
        text += f'''echo "$profile"
exec "./NullSpace.app/Contents/MacOS/NULL SPACE" -operaCandidateProfile "$profile"{start} -logFile "$profile/player.log" "$@"
'''
        path.write_text(text, encoding='utf-8')
        path.chmod(0o755)
        subprocess.run(['zsh', '-n', path], check=True)
    return path


def pack(windows):
    root = win if windows else mac
    player = root / ('NullSpace' if windows else 'NullSpace.app')
    exe = player / ('NullSpace.exe' if windows else 'Contents/MacOS/NULL SPACE')
    if not exe.is_file():
        raise FileNotFoundError(exe)
    if windows:
        for name in ('UnityPlayer.dll', 'NullSpace_Data/boot.config', 'NullSpace_Data/Managed/NullSpace.Runtime.dll'):
            if not (player / name).is_file():
                raise FileNotFoundError(name)
        # Release players use CompressWithLz4HC, so the scenes and global managers live inside this bundle.
        with (player / 'NullSpace_Data/data.unity3d').open('rb') as bundle:
            if bundle.read(8) != b'UnityFS\x00':
                raise ValueError('Invalid Unity scene bundle')
    else:
        subprocess.run(['codesign', '--verify', '--deep', '--strict', player], check=True)
    version = root / 'version.txt'
    if version.read_bytes() != (mac / 'version.txt').read_bytes():
        raise ValueError('Windows and Mac build stamps differ')
    names = [player, version] + [launcher(entry, windows) for entry in entries]
    target = builds / ('NullSpace-Round8-Windows-x64.zip' if windows else 'NullSpace-Round8-macOS.zip')
    if target.exists():
        raise FileExistsError(target)
    subprocess.run(['zip', '-qry', '-y', target, *(p.relative_to(builds) for p in names),
                    '-x', '*DoNotShip*', '*.DS_Store'], cwd=builds, check=True)
    with zipfile.ZipFile(target) as z:
        damaged = z.testzip()
        if damaged or str(exe.relative_to(builds)) not in z.namelist():
            raise ValueError(damaged or exe.name)
    sha = hashlib.sha256()
    with target.open('rb') as f:
        for data in iter(lambda: f.read(1024 * 1024), b''):
            sha.update(data)
    print(sha.hexdigest(), target.name, flush=True)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--only', choices=['mac','windows'])
    target = parser.parse_args().only
    if target != 'windows':
        pack(False)
    if target != 'mac':
        pack(True)
