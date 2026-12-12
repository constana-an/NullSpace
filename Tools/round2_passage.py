"""Rehearse the opera desk, both 113 landings and the watercourt in a release player."""

import argparse
import csv
import itertools
from pathlib import Path
import re
import subprocess
import tempfile
import sys

from round1_benchmark import executable


def metrics(text):
    return dict(re.findall(r"([A-Za-z0-9]+)=([^ ]+)", text))


def read_samples(log):
    """One timing row per phase. Loading the street is measured separately from walking."""
    lines = log.splitlines()
    if "[Tour] PASS" not in lines or "[Tour] FAIL" in lines or "Exception:" in log:
        raise ValueError("Passage did not complete cleanly")
    hdr = metrics(next(line for line in lines if line.startswith("[Tour] start ")))
    if hdr["vSync"] != "1" or hdr["target"] != "-1":
        raise ValueError("Run with vsync on and no frame limit")
    fields, phases = {}, []
    for line in lines:
        if line.startswith("[Passage] "):
            fields.update(metrics(line))
        if line.startswith("[Tour] frames phase="):
            phases.append(metrics(line))
            if len(phases) == 5:
                if {p["phase"] for p in phases} != {
                    "go1",
                    "go2",
                    "crossing",
                    "street",
                    "court",
                }:
                    raise ValueError("Unexpected phase set")
                for p in phases:
                    yield {**fields, **p}
                fields, phases = {}, []
    if phases or fields:
        raise ValueError("Missing phases")


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("player", type=Path)
    cli.add_argument("out", type=Path, help="A new output directory")
    cli.add_argument(
        "--native",
        action="store_true",
        help="Fullscreen 2880x1864 on the M3 test display",
    )
    cli.add_argument(
        "--minutes",
        type=int,
        default=0,
        help="Repeat the straight route in one session",
    )
    args = cli.parse_args()
    if not 0 <= args.minutes <= 120:
        cli.error("--minutes must be between 0 and 120")
    player = executable(args.player.resolve())
    if not player.is_file():
        cli.error(f"Player not found: {player}")
    root = args.out.resolve()
    root.mkdir(parents=True, exist_ok=False)
    w, h = (2880, 1864) if args.native else (1920, 1080)
    runs = (
        [("straight", False)]
        if args.minutes
        else itertools.product(["straight", "angle", "stop"], [False, True])
    )
    rows = []
    for route, reduced in runs:
        name = route + ("-reduced" if reduced else "")
        log = root / (name + ".log")
        stats = root / (name + ".txt")
        with tempfile.TemporaryDirectory(prefix="nullspace-113-") as profile:
            cmd = [
                str(player),
                "-frametimes",
                "-level",
                "Level_C7_Opera",
                "-tour",
                "opera",
                "-tourInput",
                route,
                "-tourOut",
                profile,
                "-operaCandidateProfile",
                profile,
                "-tourMinutes",
                str(args.minutes),
                "-screen-fullscreen",
                str(int(args.native)),
                "-screen-width",
                str(w),
                "-screen-height",
                str(h),
                "-logFile",
                str(log),
            ]
            if reduced:
                cmd.append("-tourReduced")
            if sys.platform == "darwin":
                cmd = ["/usr/bin/time", "-l", *cmd]
            with stats.open("w") as out:
                subprocess.run(
                    cmd,
                    check=True,
                    stdout=out,
                    stderr=out,
                    timeout=180 + 60 * args.minutes,
                )
        # Darwin reports process high-water RSS in bytes. Keep this separate from the
        # periodically sampled Unity allocator (which excludes several native pools).
        rss = re.search(
            r"(\d+)\s+maximum resident set size", stats.read_text(errors="replace")
        )
        raw = log.read_text(errors="replace")
        if f"[Tour] start {w}x{h} " not in raw:
            raise ValueError("Unexpected player resolution")
        measurements = list(read_samples(raw))
        if not measurements or (not args.minutes and len(measurements) != 5):
            raise ValueError(f"Incomplete data for {name}")
        if (
            args.minutes
            and float(measurements[-1]["elapsed"].rstrip("s")) < 60 * args.minutes
        ):
            raise ValueError("Endurance test ended early")
        for row in measurements:
            if row["route"] != route or row["reduced"] != str(reduced):
                raise ValueError("Wrong rehearsal mode")
            rows.append(
                {
                    "screen": f"{w}x{h}",
                    "peakRssMiB": round(int(rss[1]) / 1048576, 1) if rss else "",
                    **row,
                }
            )
        with (root / "samples.csv").open("w", newline="") as f:
            writer = csv.DictWriter(f, fieldnames=list(rows[0]))
            writer.writeheader()
            writer.writerows(rows)
        print(f"{name}: {len(measurements) // 5} passes", flush=True)


if __name__ == "__main__":
    main()
