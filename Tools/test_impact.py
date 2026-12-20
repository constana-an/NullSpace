#!/usr/bin/env python3
"""Picks the PlayMode tests a change set needs, for `Tools/verify.sh auto` (testing policy 2026-12-03).

  test_impact.py [--base REV]   print the decision as shell assignments on stdout, the reasoning on stderr:
                                  IMPACT=none|edit|scoped|play   CLASSES=A|B|...   (CLASSES only for scoped)

Change set = files changed from the base to the working tree, untracked files included. The base is, in order: --base,
the commit of the last green verify run in this tree (Logs/verify-last-green), the merge base with main, HEAD.

Per changed file (a .meta counts as its asset), first rule that applies:
  ignore    docs, Blender sources, the solver (verify runs its tests itself when it changed), logs, builds   -> nothing
  shared    motor, gravity, traversal, rooms, core, flow / puzzle directors, generator, PlayMode test infrastructure,
            asmdefs, packages, project settings, input actions                                             -> play
  test      a PlayMode test file -> the classes declared in it; an EditMode test file -> EditMode only
  level     Data/Levels/<id>.json -> the PlayMode classes whose source names <id> (none: smoke only)
  code/data any other file -> the PlayMode classes whose source names its stem (the class or file name); if none do,
            one hop through Scripts/: the classes that name a script that names the stem. None at all: smoke only.
Every scoped run also gets the smoke set (verify.sh adds it). When the picked classes weigh more than ESCALATE of the
whole play tier (Tools/test_timings.json), the decision is `play`: the scoped run would not be much shorter.
EditMode always runs whole (5 min) unless the decision is `none`.

SOLVER_MODULES (also alone with --solver): the level-solver test modules this change can affect — the cheap all-level
checks for any level JSON, plus the chapter's modules for a ch4 / ch5 / ch6 / ch7 level, the module itself for a changed test
module, everything for solver code. The GIANT modules (two ch5 night modules, the ch4 sixth-floor light) never run here: SOLVER=1 only.
"""
import argparse, glob, json, os, re, subprocess, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PLAY_TESTS = "Assets/_Project/Tests/PlayMode"
LAST_GREEN = os.path.join(ROOT, "Logs", "verify-last-green")
ESCALATE = 0.6

IGNORE = [r"^Documentation/", r"\.md$", r"^Tools/Blender/", r"^Tools/LevelSolver/", r"^Screenshots/", r"^Logs/",
          r"^Builds/", r"^AgentScripts/", r"^TestResults/", r"^\.git", r"^Tools/publish_itch", r"\.DS_Store$",
          r"^Tools/test_timings\.json$", r"^Tools/art_check\.py$", r"^Tools/art_shots\.(sh|py)$", r"^ProjectSettings/URPProjectSettings\.asset$"]  # Unity rewrites the last one
SHARED = [r"^Assets/_Project/Scripts/(Core|Player|Spatial|Rooms)/",
          r"^Assets/_Project/Scripts/Puzzles/(PuzzleDirector|LevelFlowDirector|AutoplayRunner|AutoplaySession|"
          r"StuckDetector|StuckSolver|CheckpointDirector|GoalZone|ZoneProgress|PlayerHands|CarrySystem|WorldSnapshot|UndoHistory)\.cs$",
          r"^Assets/_Project/Scripts/Editor/(LevelSceneGenerator|LevelGameplayBuilder|LevelPresentationBuilder|"
          r"GreyboxRoom\w*|PlayerRigBuilder|GenerateCache)\.cs$",
          r"\.asmdef$", r"^Packages/", r"^ProjectSettings/", r"^Assets/Settings/.*\.inputactions$",
          r"^Assets/_Project/Prefabs/Player/", r"^Assets/_Project/ScriptableObjects/SO_Player_Default",
          r"^Assets/_Project/Resources/Chapters\.json$",
          r"^Tools/(verify\.sh|test_shards\.py|test_filter\.py|test_impact\.py)$"]


def sh(*args):
    return subprocess.run(args, cwd=ROOT, capture_output=True, text=True).stdout


def base_rev(given):
    if given:
        return given
    try:
        rev = open(LAST_GREEN).read().split()[0]
        if sh("git", "cat-file", "-t", rev).strip() == "commit":
            return rev
    except (FileNotFoundError, IndexError):
        pass
    mb = sh("git", "merge-base", "HEAD", "main").strip()
    return mb or "HEAD"


def changed(base):
    files = set(sh("git", "diff", "--name-only", base).split("\n"))
    for line in sh("git", "status", "--porcelain", "--untracked-files=all").split("\n"):
        if len(line) > 3:
            files.add(line[3:].split(" -> ")[-1].strip('"'))
    out = set()
    for f in files:
        f = f.strip()
        if f:
            out.add(f[:-5] if f.endswith(".meta") else f)
    return sorted(out)


def read(path):
    try:
        with open(os.path.join(ROOT, path), encoding="utf-8-sig") as f:
            return f.read()
    except (FileNotFoundError, IsADirectoryError, UnicodeDecodeError):
        return ""


def test_classes():
    """{class name: source} for PlayMode fixtures (classes that hold tests or are fixtures named *Tests); infra files,
    helper / nested classes and class-level [Explicit] probes are left out."""
    sys.path.insert(0, os.path.join(ROOT, "Tools"))
    import test_shards
    explicit = test_shards.explicit_classes()
    out = {}
    for path in glob.glob(os.path.join(ROOT, PLAY_TESTS, "*.cs")):
        src = read(os.path.relpath(path, ROOT))
        if not re.search(r"\[(UnityTest|Test)\b", src):
            continue
        decls = list(re.finditer(r"^    (?:\[[^\n]*\]\s*)*public\s+(?:sealed\s+)?class\s+(\w+)", src, re.M))
        for i, m in enumerate(decls):
            if m.group(1) in explicit:
                continue
            # the class's own text (up to the next top-level class): several fixtures often share one file
            body = src[m.start():decls[i + 1].start() if i + 1 < len(decls) else len(src)]
            # a helper next to a fixture (e.g. IceLoopRobot in IceLoopBusyPlayTests.cs) holds no tests: picking it
            # makes the run "ran no test class" (exit 4)
            if not m.group(1).endswith("Tests") and not re.search(r"\[(UnityTest|Test)\b", body):
                continue
            out[m.group(1)] = (body, src)
    return out


def naming(token, classes):
    """Classes whose own text names the token; failing that, every class of a file that names it (a shared base)."""
    pat = re.compile(r"(?<![A-Za-z0-9_])" + re.escape(token) + r"(?![A-Za-z0-9_])")
    own = {c for c, (body, _) in classes.items() if pat.search(body)}
    return own or {c for c, (_, src) in classes.items() if pat.search(src)}


def scripts_naming(token):
    pat = re.compile(r"(?<![A-Za-z0-9_])" + re.escape(token) + r"(?![A-Za-z0-9_])")
    out = set()
    for path in glob.glob(os.path.join(ROOT, "Assets/_Project/Scripts/**/*.cs"), recursive=True):
        stem = os.path.splitext(os.path.basename(path))[0]
        if stem != token and pat.search(read(os.path.relpath(path, ROOT))):
            out.add(stem)
    return out


def decide(files):
    classes = test_classes()
    picked, notes, impact = set(), [], "none"

    def bump(level):
        nonlocal impact
        order = ["none", "edit", "scoped", "play"]
        if order.index(level) > order.index(impact):
            impact = level

    for f in files:
        if any(re.search(p, f) for p in IGNORE):
            notes.append(f"ignore  {f}")
            continue
        if any(re.search(p, f) for p in SHARED):
            notes.append(f"shared  {f}")
            bump("play")
            continue
        if f.startswith("Assets/_Project/Tests/EditMode/"):
            notes.append(f"edit    {f}")
            bump("edit")
            continue
        if f.startswith(PLAY_TESTS + "/"):
            src = read(f)
            if not src or not re.search(r"\[(UnityTest|Test)\b", src):
                notes.append(f"shared  {f} (PlayMode infrastructure)")
                bump("play")
                continue
            here = set(re.findall(r"^\s*(?:\[[^\n]*\]\s*)*(?:[a-z]+\s+)*class\s+(\w+)", src, re.M)) & set(classes)
            notes.append(f"test    {f} -> {', '.join(sorted(here))}")
            picked |= here
            bump("scoped")
            continue
        stem = os.path.splitext(os.path.basename(f))[0]
        hits = naming(stem, classes)
        how = "names it"
        if not hits and f.endswith((".cs", ".json", ".uxml", ".uss", ".shader", ".hlsl")):
            for user in scripts_naming(stem):
                hits |= naming(user, classes)
            how = "via the scripts that name it"
        if hits:
            notes.append(f"scoped  {f} -> {len(hits)} class(es) {how}: {', '.join(sorted(hits)[:6])}"
                         + (" ..." if len(hits) > 6 else ""))
            picked |= hits
        else:
            notes.append(f"smoke   {f} (no PlayMode test names it)")
        bump("scoped")

    if impact == "scoped" and picked:
        try:
            with open(os.path.join(ROOT, "Tools", "test_timings.json")) as fh:
                t = json.load(fh)
            play = t.get("play", t) if isinstance(t.get("play", t), dict) else {}
            total = sum(v for v in play.values() if isinstance(v, (int, float)))
            mine = sum(play.get(c, 0) for c in picked)
            if total and mine > ESCALATE * total:
                notes.append(f"escalate: the picked classes weigh {mine:.0f} s of {total:.0f} s -> play")
                impact = "play"
        except (FileNotFoundError, ValueError):
            pass
    return impact, sorted(picked), notes


# Level solver (Tools/LevelSolver/tests): the whole suite took 4.5 h on 2026-12-03 (test_c5_night_zone_d alone 62 min)
# and verify waits for it, so a change runs only what it can affect. GIANT modules run only with SOLVER=1 (milestones).
SOLVER_GENERIC = r"test_(solver|zones|portal_clearance|export_pars|ch2|ch4_extensions|ch\d_check)"
SOLVER_CHAPTER = [(r"C4", r"test_c4_\w+"), (r"C5", r"test_(c5|ch5)_\w+"), (r"SnowInn|C6", r"test_ch6_\w+"),
                  (r"Opera|C7", r"test_(c7|ch7)_\w+")]
SOLVER_CORE = r"^Tools/LevelSolver/(?!tests/)"
GIANT = ["test_c5_night_zone_d", "test_c5_night_crosstime", "test_c4_sixth_floor_light"]  # last: ~400-650 s (2026-12-05)


def solver_modules(files):
    """Regex of solver test modules to run for this change set; empty = none."""
    picked = set()
    for f in files:
        if re.search(SOLVER_CORE, f):
            picked.add(r"test_\w+")
        elif f.startswith("Tools/LevelSolver/tests/") and f.endswith(".py"):
            picked.add(re.escape(os.path.splitext(os.path.basename(f))[0]))
        elif f.startswith("Tools/Blender/ch7/opera/side13/") or "OperaKit/side13/T_Opera_DomeFresco13" in f:
            picked.add("test_c7_dome_numbers")   # the painted box numbers follow the level's boxes
        elif f.startswith("Assets/_Project/Data/Levels/") and f.endswith(".json"):
            picked.add(SOLVER_GENERIC)
            stem = os.path.basename(f)
            picked |= {mods for key, mods in SOLVER_CHAPTER if re.search(key, stem)}
    if not picked:
        return ""
    giant = "".join(f"(?!{g}$)" for g in GIANT)
    return f"^{giant}({'|'.join(sorted(picked))})$"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--base")
    ap.add_argument("--solver", action="store_true", help="print only SOLVER_MODULES (for the other verify modes)")
    a = ap.parse_args()
    base = base_rev(a.base)
    files = changed(base)
    if a.solver:
        mods = solver_modules(files)
        print(f"[impact] solver modules: {mods or 'none'}", file=sys.stderr)
        print(f"SOLVER_MODULES='{mods}'")
        return
    impact, picked, notes = decide(files)
    import regressions
    try:
        impact, picked, required = regressions.select(
            regressions.catalog(), files, os.environ.get("REGRESSION", ""), impact, picked)
    except (OSError, ValueError) as exc:
        raise SystemExit(f"[impact] invalid regression plan: {exc}")
    print(f"REQUIRED_CASES='{required}'")
    if required:
        notes.insert(0, f"required regressions: {required}")
    print(f"[impact] base {base[:10]}, {len(files)} changed file(s)", file=sys.stderr)
    for n in notes[:60]:
        print(f"[impact]   {n}", file=sys.stderr)
    if len(notes) > 60:
        print(f"[impact]   ... {len(notes) - 60} more", file=sys.stderr)
    print(f"[impact] decision: {impact}" + (f" ({len(picked)} class(es) + smoke)" if impact == "scoped" else ""),
          file=sys.stderr)
    print(f"IMPACT={impact}")
    print(f"SOLVER_MODULES='{solver_modules(files)}'")
    print(f"CLASSES='{'|'.join(picked)}'")


if __name__ == "__main__":
    main()
