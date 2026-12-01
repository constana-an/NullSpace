#!/usr/bin/env python3
"""Keeps Tools/verify.sh's PlayMode filters narrow and reports what really ran (2026-11-30).

  test_filter.py smoke SMOKE PLAY        print the anchored smoke filter; every '|' item of PLAY is a class-name prefix
  test_filter.py preflight FILTER        refuse a filter that would select the whole suite
  test_filter.py check XML FILTER [PLAY] list the classes that ran; fail on cases outside FILTER or a PLAY item with none

Why: the Unity Test Framework matches a filter as an unanchored regex against the full name of every node of the test
tree, not only test cases. 'Language' matched the [SetUpFixture] NullSpace.Tests.PlayMode.TestLanguageSetUp, the parent
of every PlayMode test, and the "narrow" run became all 689 tests.

preflight sees the [SetUpFixture] classes in the sources and the namespaces above them: the known cause, not every
possible one (Python's regex dialect is not .NET's, and it never sees the real test tree). `check` is the backstop, but
it only reports: by then the tests have run.

Exit code: 0 = fine; 4 = what ran is not what was asked for (check); 64 = refused, nothing started (smoke, preflight).
"""
import collections
import glob
import os
import re
import sys
import xml.etree.ElementTree as ET

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TESTS = os.path.join(ROOT, "Assets", "_Project", "Tests", "PlayMode")
NAMESPACE = "NullSpace.Tests.PlayMode"
LEGACY_SUFFIX = "[A-Za-z0-9_]*"   # PLAY items used to need it after the first one; still accepted
SCOPE, REFUSED = 4, 64


class Refused(Exception):
    pass


def sources(tests=TESTS):
    for path in sorted(glob.glob(os.path.join(tests, "**", "*.cs"), recursive=True)):
        with open(path, encoding="utf-8-sig") as f:
            yield f.read()


def classes(tests=TESTS):
    return {m for src in sources(tests) for m in re.findall(r"^\s*(?:[a-z]+\s+)*class\s+(\w+)", src, re.M)}


def containers(tests=TESTS):
    """Full names of the nodes that are parents of the whole suite."""
    parts = NAMESPACE.split(".")
    names = {".".join(parts[:i]) for i in range(1, len(parts) + 1)} | {NAMESPACE + ".dll"}
    for src in sources(tests):
        ns = re.search(r"^\s*namespace\s+([\w.]+)", src, re.M)
        for m in re.finditer(r"\[[^\]]*\bSetUpFixture\b[^\]]*\].*?\bclass\s+(\w+)", src, re.S):
            names.add((ns.group(1) + "." if ns else "") + m.group(1))
    return sorted(names)


def play_items(play):
    items = []
    for raw in play.split("|"):
        item = raw.strip()
        if item.endswith(LEGACY_SUFFIX):
            item = item[:-len(LEGACY_SUFFIX)]
        if not re.fullmatch(r"[A-Za-z_]\w*", item, re.A):
            raise Refused(f"PLAY item '{raw}' is not a class-name prefix (use PLAY='LevelC5|Boullee')")
        items.append(item)
    return items


def smoke_filter(smoke, play, tests=TESTS):
    parts = [smoke]
    if play:
        known = classes(tests)
        for item in play_items(play):
            if not any(c.startswith(item) for c in known):
                raise Refused(f"PLAY item '{item}' is not the start of any class in Tests/PlayMode")
            parts.append(item + LEGACY_SUFFIX)
    return r"^NullSpace\.Tests\.PlayMode\.(" + "|".join(parts) + r")\."


def compiled(pattern):
    if pattern.startswith("!") or ";" in pattern:
        raise Refused(f"FILTER '{pattern}': '!' and ';' cannot be checked; use one regex with '|'")
    try:
        return re.compile(pattern)
    except re.error as e:
        raise Refused(f"FILTER '{pattern}' is not a valid regex ({e})")


def preflight(pattern, tests=TESTS):
    regex = compiled(pattern)
    hits = [c for c in containers(tests) if regex.search(c)]
    if hits:
        raise Refused(f"FILTER '{pattern}' matches {', '.join(hits)}, a parent of every PlayMode test, so the WHOLE "
                      f"suite would run. Anchor it: FILTER='^NullSpace\\.Tests\\.PlayMode\\.(ClassA|ClassB)\\.' "
                      f"(to run everything on purpose, leave FILTER unset)")


def check(xml_path, pattern, play="", out=print):
    try:
        cases = [c.get("fullname") or "" for c in ET.parse(xml_path).getroot().iter("test-case")]
    except (OSError, ET.ParseError) as e:
        out(f"[verify] SCOPE: no readable results in {xml_path} ({e}): cannot tell what ran")
        return SCOPE
    prefix = NAMESPACE + "."
    count = collections.Counter(
        n[len(prefix):].split(".")[0] if n.startswith(prefix) else n.split("(")[0].rpartition(".")[0] or n for n in cases)
    out(f"[verify] {xml_path}: {len(cases)} test(s) in {len(count)} class(es)")
    for name in sorted(count):
        out(f"[verify]   {count[name]:4d}  {name}")
    rc = 0
    regex = compiled(pattern)
    outside = [n for n in cases if not regex.search(n)]
    if outside:
        out(f"[verify] !!!! SCOPE: {len(outside)} of {len(cases)} tests that ran do NOT match the filter themselves "
            f"(a parent node did): {pattern}")
        for n in outside[:5]:
            out(f"[verify] !!!!   e.g. {n}")
        rc = SCOPE
    for item in play_items(play) if play else []:
        if not any(name.startswith(item) for name in count):
            out(f"[verify] !!!! SCOPE: PLAY item '{item}' ran no test class")
            rc = SCOPE
    return rc


def main(argv):
    try:
        if len(argv) == 3 and argv[0] == "smoke":
            print(smoke_filter(argv[1], argv[2]))
            return 0
        if len(argv) == 2 and argv[0] == "preflight":
            preflight(argv[1])
            return 0
        if len(argv) in (3, 4) and argv[0] == "check":
            return check(*argv[1:])
    except Refused as e:
        print(f"[verify] REFUSED: {e}", file=sys.stderr)
        return REFUSED
    print(__doc__, file=sys.stderr)
    return REFUSED


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
