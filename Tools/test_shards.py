#!/usr/bin/env python3
"""Split the PlayMode suite into balanced shards for Tools/verify.sh (Issue #35).

  test_shards.py plan N            print N filter regexes, one per line (shard 1..N)
  test_shards.py record a.xml ...  update Tools/test_timings.json from NUnit result files
  test_shards.py slowest [K] a.xml ...   print the K slowest classes / tests of a run

Shards are packed by class from the last recorded durations (longest first, into the lightest shard). A class with no
recorded time counts as the median. Every class declared in any Tests/PlayMode/*.cs file is assigned to a shard, so a
new fixture runs without being recorded first. (A negative-lookahead "everything else" shard does not work: the test
filter matched every test with it, 2026-11-10.)
"""
import glob, json, os, re, statistics, sys
import xml.etree.ElementTree as ET

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TIMINGS = os.path.join(ROOT, "Tools", "test_timings.json")
TESTS = os.path.join(ROOT, "Assets", "_Project", "Tests", "PlayMode")
PREFIX = r"^NullSpace\.Tests\.PlayMode\."


def load():
    try:
        with open(TIMINGS) as f:
            return json.load(f)
    except FileNotFoundError:
        return {}


def classes_on_disk():
    names = set()
    for path in glob.glob(os.path.join(TESTS, "*.cs")):
        with open(path, encoding="utf-8") as f:
            src = f.read()
        for m in re.finditer(r"\bclass\s+([A-Za-z_][A-Za-z0-9_]*)", src):
            names.add(m.group(1))
    return names


def cases(xml_path):
    for c in ET.parse(xml_path).getroot().iter("test-case"):
        parts = c.get("fullname", "").split(".")
        if len(parts) < 5 or parts[:3] != ["NullSpace", "Tests", "PlayMode"]:
            continue
        yield parts[3], c.get("fullname"), float(c.get("duration") or 0), c.get("result")


def plan(n):
    timings = load()
    names = classes_on_disk() | set(timings)
    median = statistics.median(timings.values()) if timings else 1.0
    weight = {k: timings.get(k, median) for k in names}
    bins = [[] for _ in range(n)]
    load_ = [0.0] * n
    for name in sorted(weight, key=lambda k: (-weight[k], k)):
        i = min(range(n), key=lambda j: load_[j])
        bins[i].append(name)
        load_[i] += weight[name]
    order = sorted(range(n), key=lambda j: load_[j])
    for i in order:
        print(f"{PREFIX}({'|'.join(sorted(bins[i]))})\\.")
    print("planned seconds per shard: " + ", ".join(f"{load_[i]:.0f}" for i in order), file=sys.stderr)


def record(paths):
    timings = load()
    seen = {}
    for p in paths:
        for cls, _, dur, result in cases(p):
            if result in ("Passed", "Failed"):
                seen[cls] = seen.get(cls, 0.0) + dur
    timings.update({k: round(v, 1) for k, v in seen.items()})
    with open(TIMINGS, "w") as f:
        json.dump(dict(sorted(timings.items())), f, indent=1)
        f.write("\n")
    print(f"[shards] recorded {len(seen)} classes, {sum(seen.values()):.0f} s of tests -> Tools/test_timings.json")


def slowest(k, paths):
    per_class, per_case = {}, []
    for p in paths:
        for cls, full, dur, _ in cases(p):
            per_class[cls] = per_class.get(cls, 0.0) + dur
            per_case.append((dur, full.split("PlayMode.", 1)[1]))
    print(f"total {sum(per_class.values()):.0f} s in {len(per_case)} tests")
    for cls, v in sorted(per_class.items(), key=lambda kv: -kv[1])[:k]:
        print(f"{v:7.0f} s  {cls}")
    for dur, name in sorted(per_case, reverse=True)[:k]:
        print(f"{dur:7.1f} s  {name}")


if __name__ == "__main__":
    cmd = sys.argv[1] if len(sys.argv) > 1 else ""
    if cmd == "plan":
        plan(int(sys.argv[2]))
    elif cmd == "record":
        record(sys.argv[2:])
    elif cmd == "slowest":
        rest = sys.argv[2:]
        k = int(rest.pop(0)) if rest and rest[0].isdigit() else 10
        slowest(k, rest)
    else:
        print(__doc__)
        sys.exit(2)
