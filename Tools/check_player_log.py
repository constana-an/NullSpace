#!/usr/bin/env python3
"""Check Unity Player.log (-autoplay) and build logs for milestone acceptance."""

from __future__ import annotations

import argparse
import json
import os
import re
import sys
from collections import OrderedDict
from typing import Iterable

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import autoplay_report  # noqa: E402

_LINE_PREFIX = autoplay_report._LINE_PREFIX

GREYBOX_KEPT_RE = re.compile(
    rf"{_LINE_PREFIX}(?:\[(?P<tag>[^\]]+)\]\s+)?(?P<before>.*?)\bgreybox(?:\s+(?P<kind>\w+))?\s+kept\b"
)
DOME_REVEAL_RE = re.compile(
    rf"{_LINE_PREFIX}(?:\[(?P<tag>[^\]]+)\]\s+)?(?P<level>\S+):\s+dome reveal over\s+(?P<room>\S+)\s+\((?P<rings>\d+)\s+rings?\)"
)
DOME_REVEAL_OFF_RE = re.compile(
    rf"{_LINE_PREFIX}(?:\[(?P<tag>[^\]]+)\]\s+)?(?P<room>\S+):\s+(?P<reason>.*?);\s*dome reveal off\b"
)
STALE_RE = re.compile(
    rf"{_LINE_PREFIX}(?P<text>.*\bSTALE\b.*)"
)


def _extract_greybox_info(before: str, kind: str | None) -> tuple[str | None, str]:
    """Extract (scope/level, room/object name) from text preceding 'greybox ... kept'."""
    head = before.split(";", 1)[0].strip().rstrip(":")
    head = re.sub(r"\s+missing$", "", head).strip()
    parts = [p.strip() for p in head.split(":") if p.strip()]

    filtered = [p for p in parts if not p.startswith("no ") and p != "props"]
    if not filtered and parts:
        first = parts[0]
        if first.startswith("no "):
            first = first[3:].strip()
        filtered = [first] if first else ["unknown"]

    scope: str | None = None
    if len(filtered) >= 2:
        scope = filtered[0]
        name = ": ".join(filtered[1:])
    elif filtered:
        name = filtered[0]
    else:
        name = "unknown"

    if kind and kind != "kept":
        name = f"{name} ({kind})"
    return scope, name


def parse(lines: Iterable[str]) -> dict:
    """Parse autoplay + build log lines in a single pass."""
    greybox_kept: list[dict] = []
    dome_reveals: list[dict] = []
    dome_reveal_off: list[dict] = []
    stale_lines: list[dict] = []

    def _scan_and_forward() -> Iterable[str]:
        for lineno, raw_line in enumerate(lines, start=1):
            line = raw_line.rstrip("\r\n")
            if line:
                mg = GREYBOX_KEPT_RE.match(line)
                if mg:
                    scope, name = _extract_greybox_info(mg.group("before"), mg.group("kind"))
                    greybox_kept.append({
                        "line": lineno,
                        "scope": scope,
                        "name": name,
                        "kind": mg.group("kind") or "kept",
                    })
                else:
                    md = DOME_REVEAL_RE.match(line)
                    if md:
                        dome_reveals.append({
                            "line": lineno,
                            "level": md.group("level"),
                            "room": md.group("room"),
                            "rings": int(md.group("rings")),
                        })
                    else:
                        moff = DOME_REVEAL_OFF_RE.match(line)
                        if moff:
                            dome_reveal_off.append({
                                "line": lineno,
                                "room": moff.group("room"),
                                "reason": moff.group("reason").strip(),
                            })

                ms = STALE_RE.match(line)
                if ms:
                    stale_lines.append({
                        "line": lineno,
                        "text": ms.group("text").strip(),
                    })
            yield raw_line

    ap = autoplay_report.parse(_scan_and_forward())
    build = {
        "greybox_kept_count": len(greybox_kept),
        "greybox_kept": greybox_kept,
        "dome_reveal_count": len(dome_reveals),
        "dome_reveals": dome_reveals,
        "dome_reveal_off_count": len(dome_reveal_off),
        "dome_reveal_off": dome_reveal_off,
        "stale_count": len(stale_lines),
        "stale": stale_lines,
    }
    return {
        "levels": ap["levels"],
        "summary": ap["summary"],
        "build": build,
    }


def evaluate(
    report: dict,
    *,
    expect_pass_all: bool = False,
    max_greybox: int | None = None,
    expect_dome: list[str] | tuple[str, ...] = (),
    max_stuck: int = 0,
    max_exceptions: int = 0,
    max_stale: int = 0,
    expect_levels: list[str] | tuple[str, ...] = (),
) -> dict:
    """Evaluate parsed report against acceptance thresholds."""
    summary = report["summary"]
    build = report["build"]
    failures: list[str] = []

    if summary["session_fail"]:
        failures.append(f"session fail ({summary['session_fail']})")
    if summary["fail_count"] > 0:
        failed = [
            f"{lv['level']} ({lv['fail_reason']})" if lv.get("fail_reason") else lv["level"]
            for lv in report["levels"]
            if lv["status"] == "FAIL"
        ]
        failures.append(f"{summary['fail_count']} FAIL ({', '.join(failed)})")
    if summary["incomplete_count"] > 0:
        inc = [lv["level"] for lv in report["levels"] if lv["status"] == "INCOMPLETE"]
        failures.append(f"{summary['incomplete_count']} INCOMPLETE ({', '.join(inc)})")

    if expect_pass_all:
        if summary["level_count"] == 0:
            failures.append("expected PASS all, found 0 autoplay levels")
        elif not summary["pass_all"]:
            failures.append("missing '[Autoplay] PASS all N level run(s)' line")

    level_status = {lv["level"]: lv["status"] for lv in report["levels"]}
    for lvl in expect_levels:
        st = level_status.get(lvl)
        if st != "PASS":
            failures.append(f"expected level {lvl} PASS (got {st or 'missing'})")

    if summary["total_stuck"] > max_stuck:
        failures.append(f"{summary['total_stuck']} stuck (max {max_stuck})")

    if summary["total_exceptions"] > max_exceptions:
        failures.append(f"{summary['total_exceptions']} exceptions (max {max_exceptions})")

    if build["stale_count"] > max_stale:
        failures.append(f"{build['stale_count']} STALE (max {max_stale})")

    if max_greybox is not None and build["greybox_kept_count"] > max_greybox:
        failures.append(f"{build['greybox_kept_count']} greybox kept (max {max_greybox})")

    dome_levels = {d["level"] for d in build["dome_reveals"] if d["rings"] > 0}
    for lvl in expect_dome:
        if lvl not in dome_levels:
            failures.append(f"missing dome reveal for {lvl}")

    return {
        "ok": len(failures) == 0,
        "failures": failures,
    }


def _format_greybox_lines(items: list[dict], *, limit: int = 100) -> list[str]:
    grouped: OrderedDict[str, list[str]] = OrderedDict()
    shown = items[:limit]
    for item in shown:
        scope = item["scope"] or "(global)"
        grouped.setdefault(scope, []).append(item["name"])

    out: list[str] = []
    for scope, names in grouped.items():
        # Wrap names concisely so terminal output stays readable.
        prefix = f"  {scope} ({len(names)}): "
        line = prefix
        for idx, name in enumerate(names):
            sep = "" if idx == 0 else ", "
            if len(line) + len(sep) + len(name) > 110 and line != prefix:
                out.append(line + ",")
                line = "    " + name
            else:
                line += sep + name
        out.append(line)
    if len(items) > limit:
        out.append(f"  ... (+{len(items) - limit} more; use --verbose to list all)")
    return out


def format_summary(report: dict, evaluation: dict, *, label: str = "", verbose: bool = False) -> str:
    """Format concise counts and failures only (no passing-level spam)."""
    summary = report["summary"]
    build = report["build"]
    prefix = f"[{label}] " if label else ""

    lines: list[str] = []
    if evaluation["ok"]:
        lines.append(f"{prefix}OK")
    else:
        lines.append(f"{prefix}FAIL: {'; '.join(evaluation['failures'])}")

    pass_all_str = (
        f"yes({summary['pass_all_count']},{summary['total_seconds']}s)"
        if summary["pass_all"]
        else "no"
    )
    lines.append(
        "  counts: "
        f"pass={summary['pass_count']} fail={summary['fail_count']} "
        f"incomplete={summary['incomplete_count']} pass_all={pass_all_str} "
        f"stuck={summary['total_stuck']} exceptions={summary['total_exceptions']} "
        f"greybox_kept={build['greybox_kept_count']} "
        f"dome_reveal={build['dome_reveal_count']} stale={build['stale_count']}"
    )

    if summary["exception_types"]:
        exc_parts = [
            f"{e['type']} x{e['count']} (first line {e['first_line']})"
            for e in summary["exception_types"]
        ]
        lines.append(f"  exceptions: {', '.join(exc_parts)}")

    if build["dome_reveals"]:
        dome_parts = [
            f"{d['level']} / {d['room']} ({d['rings']} rings)"
            for d in build["dome_reveals"]
        ]
        lines.append(f"  dome reveal ({build['dome_reveal_count']}): {'; '.join(dome_parts)}")

    if build["dome_reveal_off"]:
        off_parts = [
            f"{d['room']} (line {d['line']})"
            for d in build["dome_reveal_off"]
        ]
        lines.append(f"  dome reveal off ({build['dome_reveal_off_count']}): {', '.join(off_parts)}")

    if build["greybox_kept"]:
        lines.append(f"  greybox kept ({build['greybox_kept_count']}):")
        limit = len(build["greybox_kept"]) if verbose else 100
        lines.extend(_format_greybox_lines(build["greybox_kept"], limit=limit))

    if build["stale"]:
        limit = len(build["stale"]) if verbose else 20
        lines.append(f"  STALE ({build['stale_count']}):")
        for item in build["stale"][:limit]:
            lines.append(f"    L{item['line']}: {item['text']}")
        if build["stale_count"] > limit:
            lines.append(f"    ... (+{build['stale_count'] - limit} more)")

    return "\n".join(lines)


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        prog="check_player_log.py",
        description="Check a Unity Player.log or build log for milestone acceptance.",
    )
    parser.add_argument("logfile", help="Path to the Unity Player.log or build log")
    parser.add_argument(
        "--expect-pass-all",
        action="store_true",
        help="Require '[Autoplay] PASS all N level run(s)' and >= 1 level",
    )
    parser.add_argument(
        "--max-greybox",
        type=int,
        default=None,
        metavar="N",
        help="Fail if 'greybox kept' count exceeds N",
    )
    parser.add_argument(
        "--expect-dome",
        action="append",
        default=[],
        metavar="LEVEL",
        help="Require a 'dome reveal over <room> (N rings)' line for LEVEL (repeatable)",
    )
    parser.add_argument(
        "--expect-level",
        action="append",
        default=[],
        metavar="LEVEL",
        help="Require LEVEL to have [Autoplay] PASS status (repeatable)",
    )
    parser.add_argument(
        "--max-stuck",
        type=int,
        default=0,
        metavar="N",
        help="Maximum allowed '[Playtest] stuck' lines (default: 0)",
    )
    parser.add_argument(
        "--max-exceptions",
        type=int,
        default=0,
        metavar="N",
        help="Maximum allowed exception lines (default: 0)",
    )
    parser.add_argument(
        "--max-stale",
        type=int,
        default=0,
        metavar="N",
        help="Maximum allowed STALE lines (default: 0)",
    )
    parser.add_argument("--verbose", action="store_true", help="Do not truncate long item lists")
    parser.add_argument("--json", action="store_true", help="Output JSON report")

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

    evaluation = evaluate(
        report,
        expect_pass_all=args.expect_pass_all,
        max_greybox=args.max_greybox,
        expect_dome=args.expect_dome,
        max_stuck=args.max_stuck,
        max_exceptions=args.max_exceptions,
        max_stale=args.max_stale,
        expect_levels=args.expect_level,
    )

    if args.json:
        payload = {**report, "evaluation": evaluation}
        print(json.dumps(payload, indent=2))
    else:
        print(format_summary(report, evaluation, label=os.path.basename(args.logfile), verbose=args.verbose))

    return 0 if evaluation["ok"] else 1


if __name__ == "__main__":
    sys.exit(main())
