"""Tests for Tools/test_filter.py. Run: cd Tools && python3 -m unittest discover -s tests -p 'test_test_filter.py'"""
import os
import re
import sys
import tempfile
import unittest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import test_filter as tf  # noqa: E402

NS = "NullSpace.Tests.PlayMode."
FLOW = ("LevelC5Flow|Chapters|ChaptersV2|LevelFlow|ZoneCheckpoint|HudCinematic.*|ScaleScanner|Language|"
        "ConnectTraversal|Objects|RoomRotation|Undo|Prototype|Level06")   # the 2026-11-30 run that became the full suite


class FilterTests(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.TemporaryDirectory()
        self.addCleanup(self.dir.cleanup)
        for name, attribute in (("TestLanguageSetUp", "[SetUpFixture]"), ("LevelC5FlowPlayTests", ""),
                                ("LevelC5NightPlayTests", ""), ("BoulleeSamplePlayTests", ""), ("UndoPlayTests", "")):
            with open(os.path.join(self.dir.name, name + ".cs"), "w") as f:
                f.write(f"namespace NullSpace.Tests.PlayMode\n{{\n    {attribute}\n    public class {name}\n    {{\n    }}\n}}\n")

    def xml(self, *names):
        path = os.path.join(self.dir.name, "r.xml")
        with open(path, "w") as f:
            f.write("<test-run>" + "".join(f'<test-case fullname="{NS}{n}"/>' for n in names) + "</test-run>")
        return path

    def check(self, *args):
        lines = []
        return tf.check(*args, out=lines.append), "\n".join(lines)

    def test_every_play_item_is_an_anchored_prefix(self):
        for play in ("LevelC5|Boullee", "LevelC5[A-Za-z0-9_]*|Boullee", "LevelC5 | Boullee[A-Za-z0-9_]*"):
            f = tf.smoke_filter("UndoPlayTests", play, self.dir.name)
            for name in ("LevelC5FlowPlayTests.A", "LevelC5NightPlayTests.A", "BoulleeSamplePlayTests.A", "UndoPlayTests.A"):
                self.assertTrue(re.search(f, NS + name), (play, name))
            self.assertFalse(re.search(f, NS + "MyBoulleePlayTests.A"), "anchored at the class name")
            self.assertFalse([c for c in tf.containers(self.dir.name) if re.search(f, c)])

    def test_bad_play_items_are_refused(self):
        for play in ("Nope", "LevelC5|Nope", "LevelC5||Boullee", "LevelC5|", "Level(C5|C4)", ".*"):
            with self.assertRaises(tf.Refused, msg=play):
                tf.smoke_filter("UndoPlayTests", play, self.dir.name)

    def test_preflight_refuses_filters_that_match_a_parent(self):
        for f in (FLOW, "Language", "PlayMode", ".*", "^NullSpace", "(?!Foo)", "!Undo", "Undo;Boullee", "("):
            with self.assertRaises(tf.Refused, msg=f):
                tf.preflight(f, self.dir.name)

    def test_preflight_accepts_narrow_filters(self):
        for f in (NS + "UndoPlayTests", "(Boullee|LevelC5)", r"^NullSpace\.Tests\.PlayMode\.(Undo\w*)\."):
            tf.preflight(f, self.dir.name)

    def test_every_setup_fixture_in_the_repo_is_caught(self):
        fixtures = [c for c in tf.containers() if c.startswith(NS) and c != NS + "dll"]   # whatever they are called
        self.assertTrue(fixtures)
        for fixture in fixtures:
            with self.assertRaises(tf.Refused, msg=fixture):
                tf.preflight(fixture.rpartition(".")[2])

    def test_check_lists_classes_and_accepts_a_narrow_run(self):
        rc, out = self.check(self.xml("UndoPlayTests.A", "UndoPlayTests.B(1.5f)", "BoulleeSamplePlayTests.C"), "Undo|Boullee")
        self.assertEqual(0, rc, out)
        self.assertRegex(out, r"2  UndoPlayTests")
        self.assertRegex(out, r"1  BoulleeSamplePlayTests")

    def test_check_reports_cases_only_a_parent_matched(self):
        rc, out = self.check(self.xml("UndoPlayTests.A", "BoulleeSamplePlayTests.C"), "Undo|Language")
        self.assertEqual(tf.SCOPE, rc)
        self.assertIn("1 of 2 tests", out)
        self.assertIn("BoulleeSamplePlayTests.C", out)

    def test_check_reports_a_play_item_without_classes(self):
        path = self.xml("LevelC5FlowPlayTests.A")
        self.assertEqual(0, self.check(path, "LevelC5", "LevelC5[A-Za-z0-9_]*")[0])
        rc, out = self.check(path, "LevelC5", "LevelC5|Boullee")
        self.assertEqual(tf.SCOPE, rc)
        self.assertIn("'Boullee' ran no test class", out)

    def test_check_fails_without_results(self):
        self.assertEqual(tf.SCOPE, self.check(os.path.join(self.dir.name, "missing.xml"), "Undo")[0])


if __name__ == "__main__":
    unittest.main()
