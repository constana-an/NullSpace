#!/usr/bin/env python3
"""Summarise [Playtest] lines from a Unity Player.log into a human playtest report."""

from __future__ import annotations

import argparse
import json
import math
import sys
from collections import Counter
from typing import Iterable

_PLAYTEST_MARKER = "[Playtest]"


def _parse_float(value: str | None) -> float | None:
    if value is None:
        return None
    try:
        num = float(value)
    except ValueError:
        return None
    return num if math.isfinite(num) else None


def _parse_int(value: str | None) -> int | None:
    if value is None:
        return None
    try:
        return int(value)
    except ValueError:
        return None


def _room_from_socket(socket_id: str | None) -> str | None:
    if not socket_id or socket_id == "-":
        return None
    name = socket_id[len("Socket_"):] if socket_id.startswith("Socket_") else socket_id
    if not name:
        return None
    if "_" in name:
        return name.rsplit("_", 1)[0] or name
    return name


def _extract_time(kv: dict[str, str]) -> float | None:
    for key in ("t", "time", "after", "total"):
        val = _parse_float(kv.get(key))
        if val is not None:
            return val
    return None


def _parse_playtest_line(raw_line: str) -> tuple[str, dict[str, str], list[str]] | None:
    line = raw_line.rstrip("\r\n")
    idx = line.find(_PLAYTEST_MARKER)
    if idx < 0:
        return None
    rest = line[idx + len(_PLAYTEST_MARKER):]
    if not rest or not rest[0].isspace():
        return None
    tokens = rest.split()
    if not tokens:
        return None
    event = tokens[0]
    kv: dict[str, str] = {}
    flags: list[str] = []
    for tok in tokens[1:]:
        if "=" in tok:
            k, v = tok.split("=", 1)
            if k:
                kv[k] = v
        else:
            flags.append(tok)
    return event, kv, flags


def _add_unique(items: list[str], value: str | None) -> None:
    if value and value != "-" and value not in items:
        items.append(value)


def _collapse_milestones(raw: list[dict]) -> list[dict]:
    collapsed: list[dict] = []
    for item in raw:
        if (
            collapsed
            and collapsed[-1]["event"] == item["event"]
            and collapsed[-1]["label"] == item["label"]
        ):
            prev = collapsed[-1]
            prev["count"] += 1
            if item["t"] is not None:
                if prev["t"] is None:
                    prev["t"] = item["t"]
                prev["t_end"] = item["t"]
        else:
            collapsed.append({
                "event": item["event"],
                "label": item["label"],
                "count": 1,
                "t": item["t"],
                "t_end": item["t"],
                "details": item["details"],
            })
    return collapsed


def _compute_longest_gaps(raw_milestones: list[dict], limit: int = 5) -> list[dict]:
    gaps: list[dict] = []
    prev_item: dict | None = None
    for item in raw_milestones:
        if item["t"] is None:
            continue
        if prev_item is not None:
            dt = item["t"] - prev_item["t"]
            if dt >= 0:
                gaps.append({
                    "seconds": round(dt, 2),
                    "from": prev_item["label"],
                    "to": item["label"],
                    "from_t": prev_item["t"],
                    "to_t": item["t"],
                })
        prev_item = item
    gaps.sort(key=lambda g: (-g["seconds"], g["from_t"]))
    return gaps[:limit]


def parse(lines: Iterable[str]) -> dict:
    """Parse Player.log lines into a structured playtest timeline report."""
    levels: list[str] = []
    chapters: list[str] = []
    event_counts: Counter[str] = Counter()
    room_visits: Counter[str] = Counter()
    raw_milestones: list[dict] = []

    stuck_list: list[dict] = []
    reset_list: list[dict] = []
    zone_reset_list: list[dict] = []
    night_refused_list: list[dict] = []

    level_total_times: list[float] = []
    level_completion_times: list[float] = []
    chapter_completion_times: list[float] = []
    last_t: float | None = None

    for raw_line in lines:
        parsed = _parse_playtest_line(raw_line)
        if parsed is None:
            continue
        event, kv, flags = parsed
        event_counts[event] += 1

        _add_unique(levels, kv.get("level"))
        _add_unique(chapters, kv.get("chapter"))

        t_val = _extract_time(kv)
        if t_val is not None:
            last_t = t_val

        if event == "traverse":
            result = kv.get("result", "")
            if result != "blocked":
                from_room = _room_from_socket(kv.get("source"))
                to_room = _room_from_socket(kv.get("target"))
                if from_room and to_room:
                    room_visits[to_room] += 1
                    raw_milestones.append({
                        "event": "traverse",
                        "label": f"traverse {from_room}→{to_room}",
                        "t": _parse_float(kv.get("t")),
                        "details": {"from_room": from_room, "to_room": to_room},
                    })

        elif event == "checkpoint":
            cp_id = kv.get("id", "?")
            zone = kv.get("zone")
            label = f"checkpoint {cp_id}" + (f" (zone {zone})" if zone else "")
            raw_milestones.append({
                "event": "checkpoint",
                "label": label,
                "t": t_val,
                "details": {"id": cp_id, "zone": zone},
            })

        elif event == "time":
            to_phase = kv.get("to", "?")
            via = kv.get("via")
            label = f"time →{to_phase}" + (f" via {via}" if via else "")
            raw_milestones.append({
                "event": "time",
                "label": label,
                "t": _parse_float(kv.get("t")),
                "details": {"to": to_phase, "via": via},
            })

        elif event == "night_star":
            star_id = kv.get("id")
            count = _parse_int(kv.get("count"))
            parts = ["night_star"]
            if star_id:
                parts.append(star_id)
            if count is not None:
                parts.append(f"(count={count})")
            raw_milestones.append({
                "event": "night_star",
                "label": " ".join(parts),
                "t": _parse_float(kv.get("t")),
                "details": {"id": star_id, "count": count},
            })

        elif event == "night_refused":
            via = kv.get("via")
            missing = kv.get("missing")
            parts = ["night_refused"]
            if via:
                parts.append(f"via={via}")
            if missing:
                parts.append(f"missing={missing}")
            label = " ".join(parts)
            entry = {
                "level": kv.get("level"),
                "via": via,
                "missing": missing,
                "t": t_val,
            }
            night_refused_list.append(entry)
            raw_milestones.append({
                "event": "night_refused",
                "label": label,
                "t": t_val,
                "details": entry,
            })

        elif event == "anamorph":
            if "real" in flags or kv.get("state") == "real":
                fig_id = kv.get("id", "?")
                raw_milestones.append({
                    "event": "anamorph",
                    "label": f"anamorph {fig_id} real",
                    "t": _parse_float(kv.get("t")),
                    "details": {"id": fig_id, "state": "real"},
                })

        elif event == "stuck":
            room = kv.get("room")
            after = _parse_float(kv.get("after"))
            held = _parse_float(kv.get("held"))
            parts = ["stuck"]
            if room:
                parts.append(f"room={room}")
            if after is not None:
                parts.append(f"after={after:.2f}s")
            if held is not None:
                parts.append(f"held={held:.2f}s")
            entry = {
                "level": kv.get("level"),
                "room": room,
                "after": after,
                "held": held,
                "t": t_val,
            }
            stuck_list.append(entry)
            raw_milestones.append({
                "event": "stuck",
                "label": " ".join(parts),
                "t": t_val,
                "details": entry,
            })

        elif event == "reset":
            n = _parse_int(kv.get("n"))
            attempt = _parse_float(kv.get("attemptTime"))
            total = _parse_float(kv.get("total"))
            parts = ["reset"]
            if n is not None:
                parts.append(f"#{n}")
            if attempt is not None:
                parts.append(f"attempt={attempt:.2f}s")
            entry = {
                "level": kv.get("level"),
                "n": n,
                "attempt_time": attempt,
                "total": total,
                "t": t_val,
            }
            reset_list.append(entry)
            raw_milestones.append({
                "event": "reset",
                "label": " ".join(parts),
                "t": t_val,
                "details": entry,
            })

        elif event == "zone_reset":
            zone = kv.get("zone")
            n = _parse_int(kv.get("n"))
            parts = ["zone_reset"]
            if zone:
                parts.append(f"zone={zone}")
            if n is not None:
                parts.append(f"#{n}")
            entry = {
                "level": kv.get("level"),
                "zone": zone,
                "n": n,
                "time": _parse_float(kv.get("time")),
                "total": _parse_float(kv.get("total")),
                "t": t_val,
            }
            zone_reset_list.append(entry)
            raw_milestones.append({
                "event": "zone_reset",
                "label": " ".join(parts),
                "t": t_val,
                "details": entry,
            })

        elif event == "chapter_complete":
            chap = kv.get("chapter", "?")
            lvls = kv.get("levels")
            comp_t = _parse_float(kv.get("time"))
            if comp_t is not None:
                chapter_completion_times.append(comp_t)
            label = f"chapter_complete {chap}" + (f" (levels={lvls})" if lvls else "")
            raw_milestones.append({
                "event": "chapter_complete",
                "label": label,
                "t": t_val,
                "details": {"chapter": chap, "levels": _parse_int(lvls)},
            })

        elif event == "level_complete":
            lvl = kv.get("level", "?")
            comp_t = _parse_float(kv.get("time"))
            scene_t = _parse_float(kv.get("total"))
            if comp_t is not None:
                level_completion_times.append(comp_t)
            if scene_t is not None:
                level_total_times.append(scene_t)
            elif comp_t is not None:
                level_total_times.append(comp_t)
            extras = [f"{k}={kv[k]}" for k in ("ending", "stars", "resets") if k in kv]
            suffix = f" ({' '.join(extras)})" if extras else ""
            raw_milestones.append({
                "event": "level_complete",
                "label": f"level_complete {lvl}{suffix}",
                "t": t_val,
                "details": {
                    "level": lvl,
                    "time": comp_t,
                    "total": scene_t,
                    "ending": kv.get("ending"),
                    "stars": _parse_int(kv.get("stars")),
                    "resets": _parse_int(kv.get("resets")),
                },
            })

    total_seconds: float | None = None
    if level_total_times:
        total_seconds = round(sum(level_total_times), 2)
    elif chapter_completion_times:
        total_seconds = round(sum(chapter_completion_times), 2)

    completion_seconds: float | None = None
    if level_completion_times:
        completion_seconds = round(sum(level_completion_times), 2)
    elif chapter_completion_times:
        completion_seconds = round(sum(chapter_completion_times), 2)

    sorted_counts = dict(sorted(event_counts.items(), key=lambda kv_pair: (-kv_pair[1], kv_pair[0])))
    top_rooms = [
        {"room": room, "visits": visits}
        for room, visits in sorted(room_visits.items(), key=lambda kv_pair: (-kv_pair[1], kv_pair[0]))[:5]
    ]

    timeline = _collapse_milestones(raw_milestones)
    longest_gaps = _compute_longest_gaps(raw_milestones, limit=3)

    return {
        "levels": levels,
        "chapters": chapters,
        "total_seconds": total_seconds,
        "completion_seconds": completion_seconds,
        "last_t": last_t,
        "total_events": sum(event_counts.values()),
        "event_counts": sorted_counts,
        "timeline": timeline,
        "struggle": {
            "top_rooms": top_rooms,
            "room_visits": dict(sorted(room_visits.items(), key=lambda kv_pair: (-kv_pair[1], kv_pair[0]))),
            "stuck": stuck_list,
            "resets": reset_list,
            "zone_resets": zone_reset_list,
            "night_refused": night_refused_list,
            "night_refused_count": len(night_refused_list),
            "longest_gaps": longest_gaps,
        },
    }


def _format_event_counts(event_counts: dict[str, int], total_events: int) -> list[str]:
    if not event_counts:
        return ["Events (0): none"]
    items = [f"{k}={v}" for k, v in event_counts.items()]
    lines: list[str] = []
    prefix = f"Events ({total_events}): "
    current = prefix
    for i, item in enumerate(items):
        sep = "" if current == prefix or current == "  " else ", "
        candidate = f"{current}{sep}{item}"
        if len(candidate) > 96 and current not in (prefix, "  "):
            lines.append(current + ",")
            current = f"  {item}"
        else:
            current = candidate
    if current:
        lines.append(current)
    return lines


def _format_timeline_lines(timeline: list[dict]) -> list[str]:
    if not timeline:
        return ["  (no milestones)"]

    lines: list[str] = []
    i = 0
    while i < len(timeline):
        item = timeline[i]
        # Chain consecutive single untimed traverses when connected (A->B + B->C => A->B->C).
        if (
            item["event"] == "traverse"
            and item["count"] == 1
            and item["t"] is None
        ):
            chain = [item["details"]["from_room"], item["details"]["to_room"]]
            j = i + 1
            while j < len(timeline):
                nxt = timeline[j]
                if (
                    nxt["event"] == "traverse"
                    and nxt["count"] == 1
                    and nxt["t"] is None
                    and nxt["details"]["from_room"] == chain[-1]
                ):
                    chain.append(nxt["details"]["to_room"])
                    j += 1
                else:
                    break
            lines.append(f"  traverse {'→'.join(chain)}")
            i = j
            continue

        # Group consecutive untimed single anamorph real events onto one line.
        if (
            item["event"] == "anamorph"
            and item["count"] == 1
            and item["t"] is None
        ):
            ids = [item["details"]["id"]]
            j = i + 1
            while j < len(timeline):
                nxt = timeline[j]
                if (
                    nxt["event"] == "anamorph"
                    and nxt["count"] == 1
                    and nxt["t"] is None
                ):
                    ids.append(nxt["details"]["id"])
                    j += 1
                else:
                    break
            if len(ids) > 1:
                lines.append(f"  anamorph real: {', '.join(ids)}")
            else:
                lines.append(f"  {item['label']}")
            i = j
            continue

        suffix = f" ×{item['count']}" if item["count"] > 1 else ""
        if item["t"] is not None:
            if item["count"] > 1 and item["t_end"] is not None and item["t_end"] != item["t"]:
                ts = f" [{item['t']:.2f}s..{item['t_end']:.2f}s]"
            else:
                ts = f" [{item['t']:.2f}s]"
        else:
            ts = ""
        lines.append(f"  {item['label']}{suffix}{ts}")
        i += 1
    return lines


def format_report(report: dict) -> str:
    """Render the parsed report as a concise plain-text summary."""
    levels_str = ", ".join(report["levels"]) if report["levels"] else "(none)"
    chapters_str = f" ({', '.join(report['chapters'])})" if report["chapters"] else ""
    total_s = report["total_seconds"]
    comp_s = report["completion_seconds"]
    if total_s is not None:
        if comp_s is not None and comp_s != total_s:
            time_str = f"{total_s:.2f}s (completion {comp_s:.2f}s)"
        else:
            time_str = f"{total_s:.2f}s"
    elif report["last_t"] is not None:
        time_str = f"unknown (last t={report['last_t']:.2f}s)"
    else:
        time_str = "unknown"

    lines = [
        f"Playtest Timeline: {levels_str}{chapters_str} | Total time: {time_str}",
        *_format_event_counts(report["event_counts"], report["total_events"]),
        "",
        "Timeline:",
        *_format_timeline_lines(report["timeline"]),
        "",
        "Possible struggle:",
    ]

    struggle = report["struggle"]
    if struggle["top_rooms"]:
        rooms_text = ", ".join(f"{r['room']} ({r['visits']})" for r in struggle["top_rooms"])
    else:
        rooms_text = "none"
    lines.append(f"  Most visited rooms: {rooms_text}")

    stuck_n = len(struggle["stuck"])
    reset_n = len(struggle["resets"])
    zone_reset_n = len(struggle["zone_resets"])
    refused_n = struggle["night_refused_count"]

    if stuck_n == 0 and reset_n == 0 and zone_reset_n == 0 and refused_n == 0:
        lines.append("  Stuck: 0 | Resets: 0 | Night refused: 0")
    else:
        lines.append(f"  Stuck prompts: {stuck_n}")
        for s in struggle["stuck"]:
            room = s["room"] or "?"
            after = f"{s['after']:.2f}s" if s["after"] is not None else "?"
            held = f"{s['held']:.2f}s" if s["held"] is not None else "?"
            lines.append(f"    - room={room} after={after} held={held}")

        reset_summary = f"{reset_n}" + (f" (zone resets: {zone_reset_n})" if zone_reset_n else "")
        lines.append(f"  Resets: {reset_summary}")
        for r in struggle["resets"]:
            n = f"#{r['n']}" if r["n"] is not None else "#?"
            att = f"{r['attempt_time']:.2f}s" if r["attempt_time"] is not None else "?"
            lines.append(f"    - reset {n} attempt={att}")
        for zr in struggle["zone_resets"]:
            zone = zr["zone"] or "?"
            n = f"#{zr['n']}" if zr["n"] is not None else "#?"
            lines.append(f"    - zone_reset zone={zone} {n}")

        lines.append(f"  Night refused: {refused_n}")
        for nr in struggle["night_refused"]:
            via = nr["via"] or "?"
            missing = nr["missing"] or "?"
            lines.append(f"    - via={via} missing={missing}")

    gaps = struggle["longest_gaps"]
    if gaps:
        lines.append("  Longest milestone gaps:")
        for g in gaps:
            lines.append(
                f"    - {g['seconds']:.2f}s: {g['from']} -> {g['to']} ({g['from_t']:.2f}s -> {g['to_t']:.2f}s)"
            )
    else:
        lines.append("  Longest milestone gaps: n/a (no timestamps)")

    return "\n".join(lines)


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        prog="playtest_timeline.py",
        description="Summarise [Playtest] lines from a Unity Player.log.",
    )
    parser.add_argument("logfile", help="Path to the Unity Player.log file")
    parser.add_argument("--json", action="store_true", help="Output JSON instead of plain text")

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
        print(format_report(report))

    return 0


if __name__ == "__main__":
    sys.exit(main())
