#!/usr/bin/env python3
"""Select named reproductions and check the exact NUnit leaves before verify records a green run."""
import argparse
from collections import defaultdict
from fnmatch import fnmatchcase
import json
from pathlib import Path
import re
import sys
from xml.etree import ElementTree as ET

CATALOG = Path(__file__).with_suffix(".json")
MODES = ("EditMode", "PlayMode")
SCOPE = 4


def catalog(path=CATALOG):
    def unique(pairs):
        obj = {}
        for key, value in pairs:
            if key in obj:
                raise ValueError(f"duplicate key {key}")
            obj[key] = value
        return obj
    data = json.loads(path.read_text(encoding="utf-8"), object_pairs_hook=unique)
    if not isinstance(data, dict) or not data or "all" in data:
        raise ValueError("empty regression catalog or reserved key all")
    for key, spec in data.items():
        # The selected keys and class names also go through test_impact's shell output.
        if not re.fullmatch("[a-z0-9][a-z0-9-]*", key) or not isinstance(spec, dict):
            raise ValueError(f"invalid case {key!r}")
        if set(spec) - {"watch", "replay", *MODES} or not str(spec.get("replay") or "").strip():
            raise ValueError(f"{key}: missing reproduction or unknown field")
        watch = spec.get("watch")
        if not isinstance(watch, list) or not watch or not all(isinstance(s, str) and s for s in watch):
            raise ValueError(f"{key}: missing file patterns")
        if not any(spec.get(m) for m in MODES):
            raise ValueError(f"{key}: no required tests")
        for mode in MODES:
            tests = spec.get(mode, [])
            if (not isinstance(tests, list)
                    or not all(isinstance(t, str) and re.fullmatch(r"[A-Za-z_]\w*\.\w+(?:\(.*\))?", t) for t in tests)
                    or len(set(tests)) != len(tests)):
                raise ValueError(f"{key}: invalid {mode} tests")
    return data


def names(data, requested):
    if requested == "all":
        return sorted(data)
    keys = set(requested.split(",")) if requested else set()
    if not keys <= data.keys():
        raise ValueError(f"unknown regression(s): {sorted(keys - data.keys())}")
    return sorted(keys)


def select(data, files, requested, impact, classes):
    """Only widen the existing plan. Keep the full change set, including the built-in smoke set."""
    keys = set(names(data, requested))
    for key, s in data.items():
        if any(fnmatchcase(f, "Assets/_Project/" + pattern) for f in files for pattern in s["watch"]):
            keys.add(key)
    play = {test.split(".", 1)[0] for key in keys for test in data[key].get("PlayMode", [])}
    if play and impact != "play":
        impact, classes = "scoped", sorted(set(classes) | play)
    elif keys and impact == "none":
        impact = "edit"
    return impact, classes, ",".join(sorted(keys))


def check(data, requested, files, since=None):
    selected = names(data, requested)
    if not selected or not files:
        raise ValueError("case and report required")
    results = defaultdict(list)
    for path in files:
        if since is not None and path.stat().st_mtime < since:
            raise ValueError(f"stale report: {path}")
        root = ET.parse(path).getroot()
        leaves = list(root.iter("test-case"))
        if root.tag != "test-run" or not leaves or int(root.get("total", "-1")) != len(leaves):
            raise ValueError(f"empty or incomplete NUnit report: {path}")
        if (int(root.get("failed", "-1")) != 0 or int(root.get("inconclusive", "-1")) != 0
                or root.get("result", "").startswith("Failed")
                or any(t.get("result") not in ("Passed", "Skipped") for t in leaves)):
            raise ValueError(f"report has failures, inconclusive or invalid results: {path}")
        passed = sum(t.get("result") == "Passed" for t in leaves)
        if (not passed or passed != int(root.get("passed", "-1"))
                or len(leaves)-passed != int(root.get("skipped", len(leaves)-passed))):
            raise ValueError(f"no executed passes or inconsistent totals: {path}")
        for test in leaves:
            results[test.get("fullname")].append(test.get("result"))
    issues, count = [], 0
    for key in selected:
        for mode in MODES:
            for test in data[key].get(mode, []):
                full = f"NullSpace.Tests.{mode}.{test}"
                hits = results.get(full)
                if hits != ["Passed"]:
                    issues.append(f"{key}: {full} {hits or 'missing'}")
                count += 1
    if issues:
        raise ValueError(" | ".join(issues))
    return count


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__)
    sub = p.add_subparsers(dest="action", required=True)
    sub.add_parser("list")
    for mode in ["check", "inspect"]:
        sp = sub.add_parser(mode)
        if mode == "check":
            sp.add_argument("--since", type=int, required=True)
        sp.add_argument("cases", help="case-id[,case-id] or all")
        sp.add_argument("reports", type=Path, nargs="+")
    a = p.parse_args(argv)
    try:
        data = catalog()
        if a.action == "list":
            for key, s in data.items():
                print(key, s["replay"])
        else:
            n = check(data, a.cases, a.reports, getattr(a, "since", None))
            state = "required tests passed" if a.action == "check" else "recorded passes (historical only)"
            print(f"[regression] {a.cases}: {n} {state}")
    except (ValueError, OSError, ET.ParseError) as e:
        print(f"[regression] {e}", file=sys.stderr)
        return SCOPE
    return 0


if __name__ == "__main__":
    sys.exit(main())
