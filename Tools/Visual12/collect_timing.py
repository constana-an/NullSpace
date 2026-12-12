#!/usr/bin/env python3
"""Collect RUNBOOK D samples as UTF-8 CSV on stdout. Pass evidence directories or run.log files.

Logs are relative to the repository. runOrder ranks the selected processes by estimated start
(meta.txt completion mtime minus secs, otherwise log creation time or last modification).
isFirst uses the per-route -01/-02/... directory suffix, and stays unknown for unnumbered runs.
An optional meta.txt line build=... or isFirst=true/false overrides inferred metadata.
flags are the runner's extra args. routeHash is SHA-256 of the mode, starting scene, input and
logged tour steps (JSON array), identifying the observed route specification, not game code.
--selftest compares 00-baseline against its summary.csv (written by summarize.py).
--summary groups valid, classified samples by series, build, route, phase, hash and flags.
worst is the maximum of all valid classified samples. Unmeasured fields stay empty.
"""
import argparse
import csv
import hashlib
import json
import os
from pathlib import Path
import re
from statistics import median
import sys

ROOT = Path(__file__).resolve().parents[2]
EVIDENCE = ROOT / "Builds/Visual12/Evidence"
TRANSITION = ("firstFrameMs", "advanceMaxMs", "throughInitialMs", "loadedToCameraMs")
OPERA = ("sceneMs", "inputMs", "crossingMaxMs", "streetP95", "courtP95")
PHASE_TIMES = ("avgMs", "p95Ms", "p99Ms", "maxMs")
TIMES = TRANSITION + OPERA + PHASE_TIMES
GROUP = ("series", "build", "route", "phase", "routeHash", "flags")
FIELDS = (*GROUP, "runOrder", "orderSource", "run", "isFirst", "valid", "invalidReason",
          "log", *TIMES, "frames", "over33", "gpuTiming")


def match(pattern, data):
    found = re.search(pattern, data, re.MULTILINE)
    return found.group(1) if found else ""


def metric(log, prefix, key):
    return match(r"^" + re.escape(prefix) + r"\b[^\n]*?\b" + key + r"=(\d+(?:\.\d+)?)(?=\s|$)", log)


def read_build(log, meta):
    explicit = match(r"^build=(.+)$", meta)
    if explicit:
        return explicit
    relative = match(r"^Mono path\[0\] = '.*/Builds/([^'\n]+)/NullSpace\.app/Contents/", log)
    if relative:
        stamp = ROOT / "Builds" / relative / "version.txt"
        if stamp.is_file():
            return stamp.read_text(encoding="utf-8").strip()
        if relative.startswith("Visual12/"):
            return Path(relative).name
    return ""


def read_run(path):
    folder = path.parent
    log = path.read_text(encoding="utf-8", errors="replace")
    meta_path = folder / "meta.txt"
    meta = meta_path.read_text(encoding="utf-8") if meta_path.is_file() else ""
    seconds = match(r"\bsecs=(\d+)", meta)
    stat = path.stat()
    if seconds:
        start = meta_path.stat().st_mtime - int(seconds)
        source = "meta.mtime-secs"
    elif hasattr(stat, "st_birthtime"):
        start, source = stat.st_birthtime, "log.birthtime"
    else:
        start, source = stat.st_mtime, "log.mtime"

    mode = match(r"^\[Tour\] install mode=(\S+)", log)
    scene = match(r"^\[Tour\] start .*?\bscene=(\S+)", log)
    input_mode = match(r"^\[Tour\] install .*?\binput=(\S+)", log)
    flags = match(r"\bargs=(.*)$", meta) if "args=" in meta else "unknown"
    trial = match(r"-(\d+)$", folder.name)
    first = match(r"^isFirst=(true|false)$", meta)
    if not first:
        first = ("true" if int(trial) == 1 else "false") if trial and int(trial) else "unknown"
    route_spec = [mode, scene, input_mode, *re.findall(r"^\[Tour\] step (.+)$", log, re.M)]
    route_hash = hashlib.sha256(json.dumps(route_spec, ensure_ascii=False).encode()).hexdigest()

    reasons = []
    if not re.search(r"^\[Tour\] PASS\s*$", log, re.M):
        reasons.append("缺少 PASS")
    if not re.search(r"^\[Tour\] start 1920x1080 vSync=1\b", log, re.M):
        reasons.append("分辨率或垂直同步未确认")
    for pattern, reason in (
        (r"reason=paused", "暂停"), (r"focus=(?:False|lost)", "失焦"),
        (r"^\[Tour\] FAIL", "路线失败"), (r"^(?:Shader error|ERROR:|[\w.]+Exception:)", "运行错误"),
        (r"^\[Record\]", "录屏"),
    ):
        if re.search(pattern, log, re.M):
            reasons.append(reason)
    if "录屏" not in reasons and re.search(r"(?:^|\s)-record(?:Fps)?(?:\s|$)", flags):
        reasons.append("录屏参数")
    if not meta_path.is_file():
        reasons.append("未结束或无 meta.txt")
    rc = match(r"\brc=(-?\d+)", meta)
    if rc and rc != "0":
        reasons.append("rc=" + rc)
    if re.search(r"^invalid\b", meta, re.M | re.I):
        reasons.append("采样器标记无效")

    row = dict(build=read_build(log, meta), orderSource=source, run=folder.name, isFirst=first,
               flags=flags, route=mode or "unknown", phase="", routeHash=route_hash,
               series=os.path.relpath(folder.parent, ROOT), log=os.path.relpath(path, ROOT))
    gpu = re.findall(r"^\[FrameTimes\] sec=[^\n]*?\bgpuMs=(\d+(?:\.\d+)?)", log, re.M)
    row["gpuTiming"] = "有有效 GPU 计时" if any(float(v) > 0 for v in gpu) else "没有有效 GPU 计时"
    rows = [row]
    required = ()
    if mode == "transition":
        _, _, snow = log.partition("[LevelFlow] Loading Level_C6_SnowInn")
        row.update(firstFrameMs=metric(log, "[Tour] transition from=Level_C5_Monument to=Level_C6_SnowInn", "firstFrameMs"),
                   advanceMaxMs=metric(log, "[Tour] frames phase=advance", "maxMs"),
                   throughInitialMs=metric(snow, "[FrameTimes] through=initial", "cpuMs"),
                   loadedToCameraMs=metric(snow, "[FrameTimes] firstCamera scene=Level_C6_SnowInn", "loadedToCameraMs"))
        required = [k for k in TRANSITION if k != "throughInitialMs" or "-nothroughview" not in flags.split()]
    elif mode == "opera":
        row.update(sceneMs=metric(log, "[Passage] route", "sceneMs"),
                   inputMs=match(r"^\[Passage\] inputMs=(\d+(?:\.\d+)?)", log),
                   crossingMaxMs=metric(log, "[Tour] frames phase=crossing", "maxMs"),
                   streetP95=metric(log, "[Tour] frames phase=street", "p95Ms"),
                   courtP95=metric(log, "[Tour] frames phase=court", "p95Ms"))
        required = OPERA
    elif mode == "shots" and scene in ("Level_C4_School", "Level_C1M_02_ShedHall"):
        phases = ("mirror_face", "mirror_away", "mirror_face2") if scene == "Level_C4_School" else ("Room_HALL",)
        rows = []
        for phase in phases:
            hall = phase == "Room_HALL"
            prefix = "[FrameTimes] segment=" if hall else "[Tour] frames phase="
            keys = {key: key for key in (*PHASE_TIMES, "over33")}
            keys["frames"] = "frames" if hall else "n"
            values = {col: metric(log, prefix + phase, key) for col, key in keys.items()}
            rows.append(dict(row, phase=phase, **values))
        required = (*PHASE_TIMES, "frames", "over33")
    else:
        reasons.append("不属于 D 节计时路线")

    for sample in rows:
        issues = reasons.copy()
        missing = [k for k in required if sample[k] == ""]
        if missing:
            issues.append("缺少 " + ", ".join(missing))
        sample["valid"] = "false" if issues else "true"
        sample["invalidReason"] = " / ".join(issues)
    return start, str(path), rows


def summaries(rows):
    groups = {}
    for row in rows:
        if row["valid"] != "true" or row["isFirst"] == "unknown":
            continue
        key = tuple(row[k] for k in GROUP)
        groups.setdefault(key, []).append(row)
    for key, samples in groups.items():
        for metric_name in TIMES:
            values = [(r["isFirst"], float(r[metric_name])) for r in samples if r.get(metric_name)]
            if not values:
                continue
            first = [v for f, v in values if f == "true"]
            reruns = [v for f, v in values if f == "false"]
            if len(first) > 1:
                raise ValueError(f"同组有多个首跑，请按实验目录分别汇总 {key}")
            yield dict(zip(GROUP, key), metric=metric_name, first=first[0] if first else "",
                       reruns=len(reruns), rerunMedian=median(reruns) if reruns else "",
                       worst=max(v for _, v in values))


def selftest():
    """Re-read 00-baseline and compare every metric with the summary.csv that summarize.py wrote for it."""
    base = EVIDENCE / "00-baseline"
    expected = {r["run"]: r for r in csv.DictReader((base / "summary.csv").open(encoding="utf-8"))}
    names = {"crossingMaxMs": "crossingMaxMs", "sceneMs": "sceneMs", "inputMs": "inputMs", "streetP95": "streetP95",
             "courtP95": "courtP95", "firstFrameMs": "firstFrameMs", "advanceMaxMs": "advanceMaxMs",
             "throughInitialMs": "throughInitialMs", "loadedToCameraMs": "loadedToCameraMs"}
    failures = checked = 0
    for path in sorted(base.rglob("run.log")):
        _, _, rows = read_run(path)
        row = rows[0]
        want = expected.get(row["run"])
        if want is None:
            continue
        for ours, theirs in names.items():
            a, b = row.get(ours, ""), want.get(theirs, "")
            if (a == "") != (b == "") or (a and abs(float(a) - float(b)) > 1e-6):
                failures += 1
                print(f"FAIL {row['run']} {ours}: {a!r} != {b!r}")
            checked += 1
        if row["valid"] != "true" or row["isFirst"] != ("true" if row["run"].endswith("-01") else "false"):
            failures += 1
            print(f"FAIL {row['run']} valid={row['valid']} isFirst={row['isFirst']} {row['invalidReason']}")
    print(f"selftest {checked} values, {failures} failures")
    return 1 if failures or not checked else 0


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("inputs", type=Path, nargs="*", default=[EVIDENCE])
    parser.add_argument("--summary", action="store_true")
    parser.add_argument("--selftest", action="store_true", help="与 00-baseline/summary.csv 逐值比对")
    args = parser.parse_args()
    if args.selftest:
        sys.exit(selftest())
    paths = set()
    for item in args.inputs:
        found = list(item.rglob("run.log")) if item.is_dir() else [item]
        if not found or any(p.name != "run.log" or not p.is_file() for p in found):
            parser.error(f"找不到 run.log {item}")
        paths.update(p.resolve() for p in found)
    rows = []
    for order, (_, _, samples) in enumerate(sorted(map(read_run, paths)), 1):
        for sample in samples:
            sample["runOrder"] = order
            rows.append(sample)
    fields = (*GROUP, "metric", "first", "reruns", "rerunMedian", "worst") if args.summary else FIELDS
    writer = csv.DictWriter(sys.stdout, fields, lineterminator="\n")
    writer.writeheader()
    writer.writerows(summaries(rows) if args.summary else rows)


if __name__ == "__main__":
    main()
