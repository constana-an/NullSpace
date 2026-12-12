#!/usr/bin/env python3
"""Write the Visual12 play-test launchers next to a built NullSpace.app.

    python3 Tools/Visual12/package.py Builds/Visual12/<tag>/NullSpace.app [--dry-run] [--force]
    python3 Tools/Visual12/package.py --selftest

Output, in Builds/Visual12/<tag>/:
    00-从主菜单继续试玩.command          continues one persistent Visual12 save
    01..07-<章节>.command                 start a level on a fresh, time-stamped save
    version.txt                           = CFBundleShortVersionString, which must equal <tag>

The launchers take the same arguments as the V11 ones (-operaCandidateProfile <dir>, optional -level, -logFile),
but every save lives under ~/Library/Application Support/NullSpace-Visual12/, never in the V11 profiles or the
user's own persistentDataPath save. -operaCandidateProfile redirects progress.json and checkpoint.json
(GameProgress.FilePathOverride); PlayerPrefs settings (mouse, FOV, comfort) are still shared with every build.

Checks: the app and its executable exist, the bundle version equals the folder name, every -level id has a level
JSON and is not a Sandbox_* scene (Release builds leave those out), each launcher passes `bash -n` and `zsh -n`,
and version.txt reads back. An existing launcher with different content is an error unless --force.
--selftest runs the generated launchers against a stub app in a temporary folder whose path contains spaces, with
HOME redirected there, and checks the arguments and the profile folders the stub receives.
"""
import argparse
import os
import plistlib
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
LEVELS = REPO / "Assets/_Project/Data/Levels"
PROFILE_ROOT = "NullSpace-Visual12"
EXE = "Contents/MacOS/NULL SPACE"

# (title, profile key, level id or None). Same set and order as Builds/Visual11.
ENTRIES = (
    ("从主菜单继续试玩", "Menu", None),
    ("小屋与大厅", "Hall", "Level_C1M_02_ShedHall"),
    ("阶梯教室", "School", "Level_C4_School"),
    ("歌剧院", "Opera", "Level_C7_Opera"),
    ("双票", "TwoTickets", "Level_C3_T3_TwoTickets"),
    ("光路剪切", "LightCut", "Level_C3_F2_LightCut"),
    ("致牛顿", "Monument", "Level_C5_Monument"),
    ("雪宿", "SnowInn", "Level_C6_SnowInn"),
)


def launcher(title, profile, level):
    lines = [
        "#!/bin/zsh",
        "set -eu",
        # $0 is the full path when Finder opens a .command; works in bash and zsh, with spaces.
        'cd -- "$(dirname -- "$0")"',
        f'profile="$HOME/Library/Application Support/{PROFILE_ROOT}/{profile}"',
        'mkdir -p -- "$profile"',
    ]
    if level:
        lines += [
            'profile="$(mktemp -d "$profile/$(date +%Y%m%d-%H%M%S)-XXXXXX")"',
            f'echo "本次从《{title}》开始，使用独立存档。"',
        ]
    else:
        lines.append('echo "下次用这个入口打开，可以继续上次的进度。"')
    start = f" -level {level}" if level else ""
    lines += [
        'echo "$profile"',
        f'exec "./NullSpace.app/{EXE}" -operaCandidateProfile "$profile"{start} -logFile "$profile/player.log" "$@"',
    ]
    return "\n".join(lines) + "\n"


def outputs(version):
    out = {"version.txt": version + "\n"}
    for index, (title, profile, level) in enumerate(ENTRIES):
        out[f"{index:02d}-{title}.command"] = launcher(title, profile, level)
    return out


def check_levels():
    for _, _, level in ENTRIES:
        if level is None:
            continue
        if level.startswith("Sandbox_"):
            raise ValueError(f"{level}: Release 包不含 Sandbox 场景")
        if not (LEVELS / f"{level}.json").is_file():
            raise ValueError(f"{level}: 找不到关卡 JSON {LEVELS / (level + '.json')}")


def check_syntax(path):
    for shell in ("bash", "zsh"):
        r = subprocess.run([shell, "-n", str(path)], capture_output=True, text=True)
        if r.returncode:
            raise ValueError(f"{shell} -n 失败 {path}: {r.stderr.strip()}")


def bundle_version(app):
    with (app / "Contents/Info.plist").open("rb") as src:
        return plistlib.load(src)["CFBundleShortVersionString"]


def package(app, dry_run=False, force=False, check_version=True, verbose=True):
    app = app.resolve()
    root = app.parent
    exe = app / EXE
    if app.name != "NullSpace.app" or not exe.is_file() or not os.access(exe, os.X_OK):
        raise ValueError(f"缺少可执行的游戏程序 {exe}")
    version = bundle_version(app)
    if check_version and version != root.name:
        raise ValueError(f"包版本 {version!r} 与目录名 {root.name!r} 不符")
    check_levels()

    planned = outputs(version)
    with tempfile.TemporaryDirectory() as tmp:
        for name, text in planned.items():
            if name.endswith(".command"):
                p = Path(tmp) / name
                p.write_text(text, encoding="utf-8")
                check_syntax(p)

    for name, text in planned.items():
        path = root / name
        if path.is_symlink():
            raise ValueError(f"拒绝写入符号链接 {path}")
        if path.exists() and path.read_text(encoding="utf-8") != text and not force:
            raise ValueError(f"已有文件与预期不同（加 --force 覆盖）: {path}")

    for name, text in planned.items():
        path = root / name
        if verbose:
            print(("[dry-run] " if dry_run else "") + str(path))
        if dry_run:
            continue
        path.write_text(text, encoding="utf-8")
        if name.endswith(".command"):
            path.chmod(0o755)
            check_syntax(path)
    if not dry_run:
        if (root / "version.txt").read_text(encoding="utf-8").strip() != version:
            raise ValueError("version.txt 校验失败")
        if verbose:
            print(f"OK {version}: {len(planned) - 1} 个启动器")
    return planned


def selftest():
    """Run every launcher against a stub app under a path with spaces; HOME points into the sandbox."""
    with tempfile.TemporaryDirectory(prefix="ns12 pkg test ") as tmp:
        tmp = Path(tmp)
        root = tmp / "My Builds" / "v12.0-test"
        app = root / "NullSpace.app"
        (app / "Contents/MacOS").mkdir(parents=True)
        with (app / "Contents/Info.plist").open("wb") as f:
            plistlib.dump({"CFBundleShortVersionString": "v12.0-test"}, f)
        stub = app / EXE
        stub.write_text('#!/bin/sh\nfor a in "$@"; do printf "%s\\n" "$a"; done > "$HOME/args-$$.txt"\n'
                        'printf "%s\\n" "$PWD" >> "$HOME/args-$$.txt"\n')
        stub.chmod(0o755)
        home = tmp / "home dir"
        home.mkdir()

        package(app, dry_run=True, verbose=False)
        assert not (root / "version.txt").exists(), "dry-run wrote files"
        package(app, verbose=False)
        package(app, verbose=False)  # idempotent: same content is not an error
        bad = root / "01-小屋与大厅.command"
        bad.write_text(bad.read_text() + "# edited\n")
        try:
            package(app, verbose=False)
            raise AssertionError("changed launcher was overwritten without --force")
        except ValueError:
            pass
        package(app, force=True, verbose=False)

        env = dict(os.environ, HOME=str(home))
        failures = 0
        for name in sorted(p.name for p in root.glob("*.command")):
            for args in ([], ["-screen-fullscreen", "0"]):
                for f in home.glob("args-*.txt"):
                    f.unlink()
                # run from elsewhere, by full path, as Finder does
                r = subprocess.run(["/bin/zsh", str(root / name), *args], cwd="/", env=env,
                                   capture_output=True, text=True, timeout=30)
                got = [l for f in home.glob("args-*.txt") for l in f.read_text().splitlines()]
                index = int(name[:2])
                level = ENTRIES[index][2]
                ok = r.returncode == 0 and got
                if ok:
                    *argv, cwd = got
                    prof = argv[argv.index("-operaCandidateProfile") + 1]
                    base = str(home / "Library/Application Support" / PROFILE_ROOT / ENTRIES[index][1])
                    ok = (cwd == str(root)
                          and (prof == base if level is None else prof.startswith(base + "/"))
                          and Path(prof).is_dir()
                          and argv[argv.index("-logFile") + 1] == prof + "/player.log"
                          and (("-level" in argv and argv[argv.index("-level") + 1] == level) if level else "-level" not in argv)
                          and (argv[len(argv) - len(args):] == args if args else True))
                print(("PASS " if ok else "FAIL ") + name + (" +args" if args else ""))
                if not ok:
                    failures += 1
                    print(r.stdout, r.stderr, got, sep="\n")
        for n in ("Visual11", "NullSpace"):
            assert not (home / "Library/Application Support" / n).exists()
        print("selftest", "OK" if not failures else f"{failures} FAILED")
        return 1 if failures else 0


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("app", type=Path, nargs="?", help="Builds/Visual12/<tag>/NullSpace.app")
    parser.add_argument("--dry-run", action="store_true", help="只校验并列出将写的文件")
    parser.add_argument("--force", action="store_true", help="覆盖内容不同的已有启动器")
    parser.add_argument("--selftest", action="store_true", help="用桩程序在带空格路径的临时目录里实际运行启动器")
    a = parser.parse_args()
    try:
        if a.selftest:
            sys.exit(selftest())
        if a.app is None:
            parser.error("需要 NullSpace.app 路径")
        package(a.app, a.dry_run, a.force)
    except (OSError, ValueError, KeyError, plistlib.InvalidFileException) as error:
        parser.exit(1, f"{error}\n")
