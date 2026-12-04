#!/usr/bin/env python3
"""Split the PlayMode suite into balanced shards for Tools/verify.sh (Issue #35).

  test_shards.py plan N [TIER [ITEMS]]   print N filter regexes, one per line (shard 1..N); TIER play (default) | full;
                                         ITEMS = '|' class-name prefixes to plan over (default: every class)
  test_shards.py weight TIER ITEMS       planned seconds of those classes (verify.sh auto decides on sharding with it)
  test_shards.py record TIER a.xml ...   update Tools/test_timings.json[TIER] from NUnit result files
  test_shards.py slowest [K] a.xml ...   print the K slowest classes / tests of a run
  test_shards.py audit a.xml ...         testing-policy check of a run (CLAUDE.md "测试分级"): default-tier tests of 20 s or
                                         more, method-level [Explicit]; notes tests naming levels that have no JSON.
                                         Exit 1 on a violation. Run it on the result files of every full run.

Timings are kept per tier: a `play` run skips the [Exhaustive] tests, a `full` run has them, so one class can weigh
very differently in the two. verify.sh records the tier it ran after every green sharded run (the table was stale for
three weeks when only `full` recorded it, 2026-12-03). Classes marked [Explicit] at class level are left out of the
plan: they never run unless a filter names them. A method-level [Explicit] in a PlayMode class is a policy violation
(`audit`): the shard filter names the class, so such a test runs in every sharded run (ZzC5IntegrationProbe did).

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


TIERS = ("play", "full")


def load_all():
    try:
        with open(TIMINGS) as f:
            data = json.load(f)
    except FileNotFoundError:
        return {t: {} for t in TIERS}
    if not all(isinstance(v, dict) for v in data.values()):  # legacy flat table (one tier)
        data = {t: dict(data) for t in TIERS}
    for t in TIERS:
        data.setdefault(t, {})
    return data


def load(tier="play"):
    return load_all()[tier]


CLASS_RE = re.compile(r"((?:^[ \t]*\[[^\n]*\][^\n]*\n)*)[ \t]*(?:public|internal|sealed|abstract|static|partial|\s)*class\s+([A-Za-z_][A-Za-z0-9_]*)", re.M)


def sources():
    for path in sorted(glob.glob(os.path.join(TESTS, "*.cs"))):
        with open(path, encoding="utf-8") as f:
            yield path, f.read()


def explicit_classes():
    """Classes with [Explicit] among the attributes right above their declaration."""
    out = set()
    for _, src in sources():
        for m in CLASS_RE.finditer(src):
            if re.search(r"\[(?:[^\]]*[,\s])?Explicit\b", m.group(1)):
                out.add(m.group(2))
    return out


def classes_on_disk():
    names = set()
    for _, src in sources():
        for m in re.finditer(r"\bclass\s+([A-Za-z_][A-Za-z0-9_]*)", src):
            names.add(m.group(1))
    return names - explicit_classes()


def cases(xml_path):
    for c in ET.parse(xml_path).getroot().iter("test-case"):
        parts = c.get("fullname", "").split(".")
        if len(parts) < 5 or parts[:3] != ["NullSpace", "Tests", "PlayMode"]:
            continue
        yield parts[3], c.get("fullname"), float(c.get("duration") or 0), c.get("result")


def selected(names, prefixes):
    """Classes named by a '|' list of class-name prefixes (verify.sh's SMOKE / PLAY items); empty = all."""
    items = [re.sub(r"\[A-Za-z0-9_\]\*$", "", i.strip()) for i in (prefixes or "").split("|") if i.strip()]
    return {k for k in names if not items or any(k.startswith(i) for i in items)}


def weight(tier, prefixes):
    timings = load(tier)
    names = selected(classes_on_disk(), prefixes)
    median = statistics.median(timings.values()) if timings else 1.0
    return sum(timings.get(k, median) for k in names)


def plan(n, tier="play", prefixes=""):
    timings = load(tier)
    names = selected(classes_on_disk() | (set(timings) - explicit_classes()), prefixes)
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


def record(tier, paths):
    data = load_all()
    timings = data[tier]
    seen = {}
    for p in paths:
        for cls, _, dur, result in cases(p):
            # a class whose tests were all skipped (its slow tier, an ignored shot) weighs 0, not the median
            seen[cls] = seen.get(cls, 0.0) + (dur if result in ("Passed", "Failed") else 0.0)
    timings.update({k: round(v, 1) for k, v in seen.items()})
    for gone in set(timings) - classes_on_disk():
        del timings[gone]  # deleted / explicit classes must not keep weighing the plan
    data[tier] = dict(sorted(timings.items()))
    with open(TIMINGS, "w") as f:
        json.dump({t: data[t] for t in TIERS}, f, indent=1)
        f.write("\n")
    print(f"[shards] recorded {len(seen)} classes, {sum(seen.values()):.0f} s of tests -> Tools/test_timings.json [{tier}]")


RULE = 20.0  # seconds: the policy — a default-tier test this slow on a quiet machine gets [Exhaustive]
SLOW = 25.0  # what audit flags: runs share the machine with the solver and other shards, timings swing by ~30%
MAIN = re.compile(r"^(MainSolution|Autoplay_Main)")


def exhaustive_tests():
    """{file text: set of method names tagged [Exhaustive]} plus classes tagged as a whole. Methods are matched by file,
    not by tracking class scope (nested helper classes would confuse that)."""
    by_file, classes = [], set()
    for _, src in sources():
        lines = src.split("\n")
        tagged = set()
        for i, line in enumerate(lines):
            if line.lstrip().startswith("//"):
                continue
            cm = re.search(r"\bclass\s+([A-Za-z_][A-Za-z0-9_]*)", line)
            mm = None if cm else re.search(r"\bpublic\s+[\w<>\[\]]+\s+([A-Za-z_][A-Za-z0-9_]*)\s*\(", line)
            if not cm and not mm:
                continue
            j = i - 1
            while j >= 0 and lines[j].strip().startswith("["):
                if re.search(r"\bExhaustive\b", lines[j]):
                    if cm: classes.add(cm.group(1))
                    else: tagged.add(mm.group(1))
                j -= 1
        by_file.append((src, tagged))
    return by_file, classes


def is_exhaustive(cls, meth, by_file, classes):
    if cls in classes:
        return True
    pat = re.compile(r"\bclass\s+" + re.escape(cls) + r"\b")
    return any(meth in tagged for src, tagged in by_file if pat.search(src))


def audit(paths):
    bad = 0
    for path, src in sources():
        for m in re.finditer(r"^[ \t]*\[[^\n]*\bExplicit\b[^\n]*\]\s*\n(?:[ \t]*\[[^\n]*\n)*[ \t]*public\s+(?!class)", src, re.M):
            bad += 1
            print(f"[audit] method-level [Explicit] in {os.path.basename(path)} line {src[:m.start()].count(chr(10)) + 1}: "
                  "move it to the class (the shard filter runs it otherwise)")
    by_file, classes = exhaustive_tests()
    explicit = explicit_classes()
    per = {}
    for p in paths:
        for c in ET.parse(p).getroot().iter("test-case"):
            if c.get("result") not in ("Passed", "Failed"):
                continue
            key = (c.get("classname", "").split(".")[-1], c.get("methodname"))
            per[key] = per.get(key, 0.0) + float(c.get("duration") or 0)
    for (cls, meth), d in sorted(per.items(), key=lambda kv: -kv[1]):
        if d < SLOW or MAIN.match(meth or "") or cls in explicit or is_exhaustive(cls, meth, by_file, classes):
            continue
        bad += 1
        print(f"[audit] {d:5.0f} s default-tier test: {cls}.{meth} -> tag [Exhaustive] (or make it faster)")
    # tests of levels that no longer exist: retire them with the level (CLAUDE.md 测试分级, rule 7)
    levels = {os.path.splitext(os.path.basename(p))[0]
              for p in glob.glob(os.path.join(ROOT, "Assets", "_Project", "Data", "Levels", "*.json"))}
    for path, src in sources():
        gone = sorted({m for m in re.findall(r'"((?:Level|Sandbox)_[A-Za-z0-9_]+)"', src)
                       if m not in levels and not m.endswith("_")})
        if gone and re.search(r"\[(UnityTest|Test)\b", src):
            print(f"[audit] note: {os.path.basename(path)} names level id(s) with no JSON: {', '.join(gone[:6])} "
                  "(a deleted level's tests go with it; ignore if these are test-made ids)")
    print(f"[audit] {len(per)} tests checked, {bad} violation(s)")
    return 1 if bad else 0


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
        plan(int(sys.argv[2]), sys.argv[3] if len(sys.argv) > 3 else "play", sys.argv[4] if len(sys.argv) > 4 else "")
    elif cmd == "weight":
        print(f"{weight(sys.argv[2], sys.argv[3] if len(sys.argv) > 3 else ''):.0f}")
    elif cmd == "record":
        if len(sys.argv) < 3 or sys.argv[2] not in TIERS:
            print("record TIER a.xml ...  (TIER: play | full)"); sys.exit(2)
        record(sys.argv[2], sys.argv[3:])
    elif cmd == "audit":
        sys.exit(audit(sys.argv[2:]))
    elif cmd == "slowest":
        rest = sys.argv[2:]
        k = int(rest.pop(0)) if rest and rest[0].isdigit() else 10
        slowest(k, rest)
    else:
        print(__doc__)
        sys.exit(2)
