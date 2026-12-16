"""The catalog is a contract on NUnit leaves, not on suites or a green process exit."""
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import time
import unittest
from xml.etree import ElementTree as ET

TOOLS = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(TOOLS))
import regressions as reg


class RegressionTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.data = reg.catalog()
        self.targets = ["NullSpace.Tests.EditMode." + t for t in self.data["save-recovery"]["EditMode"]]

    def report(self, names, filename="test.xml", skip=(), failed=()):
        r = ET.Element("test-run", total=str(len(names)), failed=str(len(failed)), inconclusive="0",
                       passed=str(len(names)-len(skip)-len(failed)))
        for n in names:
            ET.SubElement(r, "test-case", fullname=n,
                          result="Failed" if n in failed else "Skipped" if n in skip else "Passed")
        path = self.root / filename
        ET.ElementTree(r).write(path)
        return path

    def test_auto_expands_coverage_and_never_narrows_it(self):
        files = ["Assets/_Project/Scripts/Core/GameProgress.cs", "Assets/_Project/Scripts/Editor/LevelGameplayBuilder.Ch7Spot.cs"]
        self.assertEqual(reg.select(self.data, files, "", "play", []), ("play", [], "opera-flicker,save-recovery"))
        self.assertEqual(reg.select(self.data, [], "save-recovery", "none", []), ("edit", [], "save-recovery"))
        self.assertEqual(reg.select(self.data, ["Documentation/GDD/note.md"], "", "none", []), ("none", [], ""))
        self.assertEqual(reg.select(self.data, [], "door-frame", "scoped", ["OtherTests"]),
                         ("scoped", ["DoorFrameSlidePlayTests", "OtherTests"], "door-frame"))

    def test_unknown_and_duplicate_entries_are_refused(self):
        with self.assertRaises(ValueError):
            reg.select(self.data, [], "typo", "none", [])
        for text in ('{"a": {}, "a": {}}', '{}', '{"a": {"watch":["x"],"replay":"ok","Playmode":["A.B"]}}',
                     '{"bad-key\\u0027": {"watch":["x"],"replay":"ok","EditMode":["A.B"]}}'):
            path = self.root / "cases.json"
            path.write_text(text)
            with self.assertRaises(ValueError):
                reg.catalog(path)

    def test_check_all_exact_targets_across_shards(self):
        leaves = ["NullSpace.Tests." + m + "." + t for s in self.data.values() for m in reg.MODES for t in s.get(m, [])]
        paths = [self.report(leaves[i::3], f"{i}.xml") for i in range(3)]
        self.assertEqual(reg.check(self.data, "all", paths), len(leaves))

    def test_missing_exact_target_skip_failure_duplicate_and_empty_fail(self):
        t = self.targets
        for p in [self.report([], "none"), self.report(t[:-1] + [t[-1]+"Similar"], "wrong"),
                  self.report(t, "skipped", skip=[t[0]]), self.report(t+[t[1]], "dup"),
                  self.report(t+["Other"], "failed", failed=["Other"]), self.report(t, "ignored", skip=t)]:
            with self.subTest(p=p.name), self.assertRaises(ValueError):
                reg.check(self.data, "save-recovery", [p])

    def test_stale_or_partial_xml(self):
        p = self.report(self.targets)
        with self.assertRaisesRegex(ValueError, "stale"):
            reg.check(self.data, "save-recovery", [p], time.time()+1)
        p.write_text(p.read_text().replace('total="3"', 'total="4"'))
        with self.assertRaises(ValueError):
            reg.check(self.data, "save-recovery", [p])

    def test_unrelated_skip_allowed(self):
        p = self.report(self.targets+["Other"], skip=["Other"])
        self.assertEqual(reg.check(self.data, "save-recovery", [p]), len(self.targets))

    def test_auto_only_moves_green_after_required_test_executed(self):
        # Run the actual shell and planner on a clean, isolated tree with an inert stand-in for Unity.
        work = self.root
        tools = work / "Tools"
        tools.mkdir()
        for file in ("verify.sh", "test_impact.py", "regressions.py", "regressions.json",
                     "test_filter.py", "test_shards.py"):
            shutil.copyfile(TOOLS / file, tools / file)
        (tools / "art_check.py").write_text("")
        (work / "Logs").mkdir()
        (work / "TestResults").mkdir()
        fake = work / ".unity/bin"
        fake.mkdir(parents=True)
        (fake / "unity").write_text(
            '#!/bin/bash\nset -eu\nif [ "$1" = run ]; then echo fixture > Logs/generate.log; exit 0; fi\n'
            'while [ "$1" != --output ]; do shift; done\ncp fixture.xml "$2"\n')
        (fake / "pgrep").write_text("#!/bin/bash\nexit 1\n")
        (fake / "git").write_text('#!/bin/bash\ncase "$1" in rev-parse) echo abc123 ;; '
                                  'diff) echo Assets/_Project/Tests/EditMode/ReleaseUpdateTests.cs ;; esac\n')
        for binary in fake.iterdir():
            binary.chmod(0o700)
        env = dict(HOME=str(work), PATH=os.pathsep.join((str(Path(sys.executable).parent), "/usr/bin", "/bin")),
                   SHARDS="1", SOLVER="0", PYTHONDONTWRITEBYTECODE="1")
        marker = work / "Logs/verify-last-green"
        marker.write_text("previous\n")
        for names, expected in [(self.targets[:-1], 4), (self.targets, 0)]:
            self.report(names, "fixture.xml")
            p = subprocess.run(["/bin/bash", "Tools/verify.sh", "auto"], env=env, cwd=work, capture_output=True,
                               text=True, timeout=30)
            self.assertEqual(p.returncode, expected, p.stdout+p.stderr)
            self.assertIn("save-recovery", p.stdout+p.stderr)
            self.assertEqual(marker.read_text().split()[0], "previous" if expected else "abc123")
            self.assertFalse((work / "Logs/.verify.lock").exists())


if __name__ == "__main__":
    unittest.main()
