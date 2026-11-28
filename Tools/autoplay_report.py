#!/usr/bin/env python3
"""Summarise a Unity Player.log produced by an in-build -autoplay run."""

from __future__ import annotations

import argparse
import json
import re
import sys
from typing import Iterable

_TIMESTAMP_PREFIX = (
    r"(?:\[\d{4}-\d{2}-\d{2}[T ]\d{2}:\d{2}:\d{2}(?:\.\d+)?Z?\]\s*"
    r"|\[\d{2}:\d{2}:\d{2}(?:\.\d+)?\]\s*"
    r"|\d{4}-\d{2}-\d{2}[T ]\d{2}:\d{2}:\d{2}(?:\.\d+)?Z?\s+)"
)
_LINE_PREFIX = rf"^\s*(?:{_TIMESTAMP_PREFIX})?"

PASS_ALL_RE = re.compile(
    rf"{_LINE_PREFIX}\[Autoplay\]\s+PASS\s+all\s+(\d+)\s+level\s+run\(s\)\s*\(([^)]*)\)\s+in\s+([\d.]+)s\b"
)
PASS_LEVEL_RE = re.compile(
    rf"{_LINE_PREFIX}\[Autoplay\]\s+PASS\s+(\S+)\s+in\s+([\d.]+)s\b"
)
FAIL_SESSION_RE = re.compile(
    rf"{_LINE_PREFIX}\[Autoplay\]\s+FAIL:\s*(.*)"
)
FAIL_LEVEL_RE = re.compile(
    rf"{_LINE_PREFIX}\[Autoplay\]\s+FAIL\s+([^\s:]+):?(?:\s+(.*))?"
)
PLAYTEST_RE = re.compile(
    rf"{_LINE_PREFIX}\[Playtest\]\s+(\S+)(?:\s+(.*))?"
)
FRAMETIMES_RE = re.compile(
    rf"{_LINE_PREFIX}\[FrameTimes\]\s+(.*)"
)
EXCEPTION_RE = re.compile(
    rf"{_LINE_PREFIX}((?:[A-Za-z_]\w*\.)*\w*Exception)\b:"
)
KV_RE = re.compile(r"([^\s=]+)=(\S+)")


def _parse_kv(text: str) -> dict[str, str]:
    """Parse space-separated key=value tokens generically."""
    return dict(KV_RE.findall(text)) if text else {}


def _ensure_level(levels: dict[str, dict], level_id: str) -> dict:
    """Return the per-level record for level_id, creating it on first sight."""
    entry = levels.get(level_id)
    if entry is None:
        entry = {
            "level": level_id,
            "status": "INCOMPLETE",
            "robot_seconds": None,
            "moves": None,
            "stuck": 0,
            "exceptions": 0,
            "worst_max_ms": None,
            "fail_reason": None,
        }
        levels[level_id] = entry
    return entry


def _parse_int_or_str(value: str) -> int | str:
    try:
        return int(value)
    except ValueError:
        return value


def parse(lines: Iterable[str]) -> dict:
    """Parse Player.log lines from an -autoplay run into a structured report."""
    levels: dict[str, dict] = {}
    current_level: str | None = None
    total_stuck = 0
    total_exceptions = 0
    unattributed_exceptions = 0
    exception_groups: dict[str, dict] = {}
    pass_all = False
    pass_all_count: int | None = None
    total_seconds: float | None = None
    session_fail: str | None = None

    for lineno, raw_line in enumerate(lines, start=1):
        line = raw_line.rstrip("\r\n")
        if not line:
            continue

        m = PASS_ALL_RE.match(line)
        if m:
            pass_all = True
            pass_all_count = int(m.group(1))
            total_seconds = float(m.group(3))
            continue

        m = PASS_LEVEL_RE.match(line)
        if m:
            level_id = m.group(1)
            entry = _ensure_level(levels, level_id)
            if entry["status"] != "FAIL":
                entry["status"] = "PASS"
            entry["robot_seconds"] = float(m.group(2))
            continue

        m = FAIL_SESSION_RE.match(line)
        if m:
            session_fail = m.group(1).strip() or "session failed"
            continue

        m = FAIL_LEVEL_RE.match(line)
        if m:
            level_id = m.group(1)
            reason = (m.group(2) or "").strip() or None
            entry = _ensure_level(levels, level_id)
            entry["status"] = "FAIL"
            if reason:
                entry["fail_reason"] = reason
            continue

        m = PLAYTEST_RE.match(line)
        if m:
            event = m.group(1)
            kv = _parse_kv(m.group(2) or "")
            if event == "level_start":
                level_id = kv.get("level")
                if level_id:
                    _ensure_level(levels, level_id)
                    current_level = level_id
            elif event == "level_complete":
                level_id = kv.get("level") or current_level
                if level_id:
                    entry = _ensure_level(levels, level_id)
                    if "moves" in kv:
                        entry["moves"] = _parse_int_or_str(kv["moves"])
            elif event == "stuck":
                total_stuck += 1
                level_id = kv.get("level") or current_level
                if level_id:
                    entry = _ensure_level(levels, level_id)
                    entry["stuck"] += 1
            continue

        m = FRAMETIMES_RE.match(line)
        if m:
            if current_level is not None:
                kv = _parse_kv(m.group(1))
                if "sec" in kv and "maxMs" in kv:
                    try:
                        max_ms = float(kv["maxMs"])
                    except ValueError:
                        continue
                    entry = _ensure_level(levels, current_level)
                    prev = entry["worst_max_ms"]
                    if prev is None or max_ms > prev:
                        entry["worst_max_ms"] = max_ms
            continue

        m = EXCEPTION_RE.match(line)
        if m:
            exc_type = m.group(1)
            total_exceptions += 1
            group = exception_groups.get(exc_type)
            if group is None:
                exception_groups[exc_type] = {
                    "type": exc_type,
                    "count": 1,
                    "first_line": lineno,
                }
            else:
                group["count"] += 1
            if current_level is not None:
                entry = _ensure_level(levels, current_level)
                entry["exceptions"] += 1
            else:
                unattributed_exceptions += 1

    level_list = list(levels.values())
    fail_levels = [e["level"] for e in level_list if e["status"] == "FAIL"]
    incomplete_levels = [e["level"] for e in level_list if e["status"] == "INCOMPLETE"]
    pass_count = sum(1 for e in level_list if e["status"] == "PASS")

    reasons: list[str] = []
    if session_fail:
        reasons.append(f"session fail ({session_fail})")
    if not pass_all:
        reasons.append("no final PASS all line")
    if not level_list:
        reasons.append("0 levels")
    if fail_levels:
        reasons.append(f"{len(fail_levels)} FAIL ({', '.join(fail_levels)})")
    if incomplete_levels:
        reasons.append(f"{len(incomplete_levels)} INCOMPLETE ({', '.join(incomplete_levels)})")
    if total_stuck > 0:
        reasons.append(f"{total_stuck} stuck")
    if total_exceptions > 0:
        reasons.append(f"{total_exceptions} exceptions")

    ok = (
        pass_all
        and session_fail is None
        and len(level_list) > 0
        and not fail_levels
        and not incomplete_levels
        and total_stuck == 0
        and total_exceptions == 0
    )

    summary = {
        "result": "OK" if ok else "FAIL",
        "ok": ok,
        "reasons": reasons,
        "level_count": len(level_list),
        "pass_count": pass_count,
        "fail_count": len(fail_levels),
        "incomplete_count": len(incomplete_levels),
        "total_stuck": total_stuck,
        "total_exceptions": total_exceptions,
        "unattributed_exceptions": unattributed_exceptions,
        "exception_types": list(exception_groups.values()),
        "pass_all": pass_all,
        "pass_all_count": pass_all_count,
        "total_seconds": total_seconds,
        "session_fail": session_fail,
    }
    return {"levels": level_list, "summary": summary}


def _fmt_float(value: float | None) -> str:
    return "" if value is None else str(value)


def format_table(report: dict) -> str:
    """Render the parsed report as a fixed-width table plus final RESULT line."""
    headers = ["Level", "Status", "Time(s)", "Moves", "Stuck", "Exceptions", "WorstMs"]
    align_right = [False, False, True, True, True, True, True]

    rows: list[list[str]] = []
    for entry in report["levels"]:
        rows.append([
            entry["level"],
            entry["status"],
            _fmt_float(entry["robot_seconds"]),
            "" if entry["moves"] is None else str(entry["moves"]),
            str(entry["stuck"]),
            str(entry["exceptions"]),
            _fmt_float(entry["worst_max_ms"]),
        ])

    widths = [len(h) for h in headers]
    for row in rows:
        for i, cell in enumerate(row):
            if len(cell) > widths[i]:
                widths[i] = len(cell)

    def _fmt_row(cols: list[str]) -> str:
        parts = []
        for i, cell in enumerate(cols):
            parts.append(cell.rjust(widths[i]) if align_right[i] else cell.ljust(widths[i]))
        return "  ".join(parts).rstrip()

    lines = [
        _fmt_row(headers),
        _fmt_row(["-" * w for w in widths]),
    ]
    for row in rows:
        lines.append(_fmt_row(row))

    summary = report["summary"]
    if summary["ok"]:
        total_s = _fmt_float(summary["total_seconds"])
        lines.append(
            f"RESULT OK {summary['level_count']} levels, 0 stuck, 0 exceptions, total {total_s}s"
        )
    else:
        reasons_text = "; ".join(summary["reasons"]) or "unknown failure"
        lines.append(f"RESULT FAIL: {reasons_text}")

    return "\n".join(lines)


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        prog="autoplay_report.py",
        description="Summarise a Unity Player.log produced by -autoplay.",
    )
    parser.add_argument("logfile", help="Path to the Unity Player.log file")
    parser.add_argument("--json", action="store_true", help="Output JSON instead of a table")

    try:
        args = parser.parse_args(argv)
    except SystemExit as exc:
        return exc.code if isinstance(exc.code, int) else 2

    try:
        with open(args.logfile, encoding="utf-8", errors="replace") as f:
            report = parse(f)
    except OSError as exc:
        print(f"error: cannot read {args.logfile}: {exc}", file=sys.stderr)
        return 2

    if args.json:
        print(json.dumps(report, indent=2))
    else:
        print(format_table(report))

    return 0 if report["summary"]["ok"] else 1


if __name__ == "__main__":
    sys.exit(main())
