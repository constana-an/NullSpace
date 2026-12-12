"""Run the fixed-view player benchmark on a Mac .app or a Windows player and save raw logs plus CSV."""
import argparse
import csv
from pathlib import Path
import plistlib
import re
import subprocess
import tempfile


OPERA = "Level_C7_Opera"
VIEWS = {
    OPERA: ["FOYER", "STALLS", "LOGE03", "LOGE13", "PIT", "STAGE", "CUBE", "STREET"],
    "Level_01_Entry": ["A"],
    "Level_C3_B2_ShadowPlay": ["H"],
    "Level_C4_School": ["501", "401", "LOBBY"],
    "Level_C5_Monument": ["S1", "H1"],
    "Level_C6_SnowInn": ["HALL", "BATH"],
}


def executable(path):
    if path.suffix == ".app":
        with (path / "Contents/Info.plist").open("rb") as plist:
            name = plistlib.load(plist)["CFBundleExecutable"]
        return path / "Contents/MacOS" / name
    return path


def parse(log, level, rooms, vsync):
    lines = [line.split("[CullProbe] ", 1)[1] for line in log.splitlines() if "[CullProbe] " in line]
    if not lines or lines[-1].strip() != "done":
        raise ValueError(f"{level} did not complete")
    def fields(line):
        return dict(re.findall(r"([A-Za-z0-9]+)=([^ ]+)", line))
    settings = fields(lines[0])
    if (settings.get("level") != level or settings.get("editor") != "False" or
            settings.get("dev") != "False" or settings.get("screen") != "1920x1080" or
            settings.get("vSync") != str(int(vsync)) or settings.get("target") != "-1"):
        raise ValueError(f"Unexpected player settings in {lines[0]}")
    modes = ["on", "off"] if settings["table"] == "True" else ["off"]
    rows = [fields(line) for line in lines if line.startswith("vp=")]
    if sorted((r["vp"], r["cull"]) for r in rows) != sorted((room, m) for room in rooms for m in modes):
        raise ValueError(f"Missing or duplicate viewpoints in {level}")
    reload_stats = fields(next(line for line in lines if line.startswith("reload ")))
    for row in rows:
        yield {**settings, **row, **reload_stats}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("player", type=Path)
    parser.add_argument("out", type=Path, help="New directory for the logs and samples.csv")
    parser.add_argument("--opera", action="store_true", help="Only the eight theatre views")
    parser.add_argument("--vsync", action="store_true", help="Check paced presentation (requires vSync on and no FPS cap)")
    args = parser.parse_args()
    app = executable(args.player.resolve())
    if not app.is_file():
        parser.error(f"Player missing: {app}")
    out = args.out.resolve()
    out.mkdir(parents=True, exist_ok=False)
    rows = []
    for level, ids in VIEWS.items():
        if args.opera and level != OPERA:
            continue
        rooms = ["Room_" + name for name in ids]
        log = out / (level + ".log")
        with tempfile.TemporaryDirectory(prefix="nullspace-bench-") as profile:
            cmd = [str(app), "-level", level, "-operaCandidateProfile", profile, "-frametimes",
                   "-screen-fullscreen", "0", "-screen-width", "1920", "-screen-height", "1080",
                   "-cullprobe", "-cullprobeRooms", ",".join(rooms), "-logFile", str(log)]
            if not args.vsync:
                cmd.append("-novsync")
            subprocess.run(cmd, check=True, timeout=240)
        current = list(parse(log.read_text(errors="replace"), level, rooms, args.vsync))
        rows.extend(current)
        with (out / "samples.csv").open("w", newline="") as stream:
            writer = csv.DictWriter(stream, fieldnames=list(rows[0]))
            writer.writeheader()
            writer.writerows(rows)
        print(f"{level}: {len(current)} samples", flush=True)


if __name__ == "__main__":
    main()
