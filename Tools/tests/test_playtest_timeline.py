import contextlib
import io
import json
import os
import sys
import tempfile
import unittest

TOOLS_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TESTS_DIR = os.path.dirname(os.path.abspath(__file__))
if TOOLS_DIR not in sys.path:
    sys.path.insert(0, TOOLS_DIR)

import playtest_timeline  # noqa: E402

FIXTURE_PATH = os.path.join(TESTS_DIR, "fixture_playtest_c5_night.log")


def _write_temp_log(content: str) -> str:
    fd, path = tempfile.mkstemp(prefix="playtest_timeline_test_", suffix=".log")
    with os.fdopen(fd, "w", encoding="utf-8") as f:
        f.write(content)
    return path


class TestPlaytestTimeline(unittest.TestCase):
    def _run_main(self, argv: list[str]) -> tuple[int, str, str]:
        stdout = io.StringIO()
        stderr = io.StringIO()
        with contextlib.redirect_stdout(stdout), contextlib.redirect_stderr(stderr):
            rc = playtest_timeline.main(argv)
        return rc, stdout.getvalue(), stderr.getvalue()

    def test_fixture_counts_and_report_length(self):
        rc, out, err = self._run_main([FIXTURE_PATH])
        self.assertEqual(rc, 0)
        self.assertEqual(err, "")

        lines = out.strip().splitlines()
        self.assertLessEqual(len(lines), 80, f"Report too long ({len(lines)} lines):\n{out}")

        self.assertIn("Level_C5_Monument", out)
        self.assertIn("664.02s", out)
        self.assertIn("Possible struggle:", out)
        self.assertIn("H1 (11)", out)

        with open(FIXTURE_PATH, encoding="utf-8") as f:
            report = playtest_timeline.parse(f)

        self.assertEqual(report["levels"], ["Level_C5_Monument"])
        self.assertEqual(report["chapters"], ["ch5"])
        self.assertEqual(report["total_seconds"], 664.02)
        self.assertEqual(report["completion_seconds"], 671.72)
        self.assertEqual(report["total_events"], 160)

        counts = report["event_counts"]
        self.assertEqual(counts["traverse"], 62)
        self.assertEqual(counts["beam"], 27)
        self.assertEqual(counts["anamorph"], 16)
        self.assertEqual(counts["checkpoint"], 13)
        self.assertEqual(counts["scale"], 9)
        self.assertEqual(counts["mirror"], 8)
        self.assertEqual(counts["time"], 7)
        self.assertEqual(counts["night_star"], 5)
        self.assertEqual(counts["rotate"], 3)
        self.assertEqual(counts["object_traverse"], 3)
        self.assertEqual(counts["input"], 2)
        self.assertEqual(counts["chapter_start"], 1)
        self.assertEqual(counts["level_start"], 1)
        self.assertEqual(counts["connect"], 1)
        self.assertEqual(counts["chapter_complete"], 1)
        self.assertEqual(counts["level_complete"], 1)

        # Longest gap in the fixture is cp_d (221.14) -> cp_h (409.26) = 188.12s.
        gaps = report["struggle"]["longest_gaps"]
        self.assertGreaterEqual(len(gaps), 1)
        self.assertAlmostEqual(gaps[0]["seconds"], 188.12, places=2)

    def test_malformed_lines_timestamp_prefixes_and_unknown_events(self):
        log = "\n".join([
            "Initialize engine version: 6000.0.0",
            "NullReferenceException: unrelated noise",
            "[Playtest]",
            "[Playtest]   ",
            "[Playtest]not_an_event",
            "2026-11-27T12:00:00.123Z [Playtest] level_start level=Level_C5_Monument",
            "[12:00:01] [Playtest] unknown_custom_event foo=bar =bad_token bare_flag",
            "[12:00:02] [Playtest] traverse level=Level_C5_Monument source=bad target=worse",
            "[12:00:03] [Playtest] checkpoint level=Level_C5_Monument id=cp_1 time=not_a_float",
            "[12:00:04] [Playtest] night_star",
            "[12:00:05] [Playtest] night_refused level=Level_C5_Monument via=Socket_H1_D missing=3/3",
            "[12:00:06] [Playtest] stuck level=Level_C5_Monument room=Room_W3 after=oops held=nan",
            "[12:00:07] [Playtest] reset level=Level_C5_Monument n=bad attemptTime=inf total=nope",
            "[12:00:08] [Playtest] level_complete level=Level_C5_Monument time=bad total=12.5",
        ]) + "\n"

        report = playtest_timeline.parse(log.splitlines())
        self.assertEqual(report["levels"], ["Level_C5_Monument"])
        self.assertEqual(report["event_counts"]["unknown_custom_event"], 1)
        self.assertEqual(report["event_counts"]["night_refused"], 1)
        self.assertEqual(report["total_seconds"], 12.5)
        self.assertEqual(report["struggle"]["night_refused_count"], 1)
        self.assertEqual(len(report["struggle"]["stuck"]), 1)
        self.assertEqual(len(report["struggle"]["resets"]), 1)
        self.assertIsNone(report["struggle"]["stuck"][0]["after"])
        self.assertIsNone(report["struggle"]["stuck"][0]["held"])

    def test_repeat_collapsing_and_struggle_details(self):
        log = "\n".join([
            "[Playtest] level_start level=Level_C5_Monument",
            "[Playtest] traverse level=Level_C5_Monument source=H1_S target=S4_2 result=ok",
            "[Playtest] beam level=Level_C5_Monument sensor=X lit=1",
            "[Playtest] traverse level=Level_C5_Monument source=H1_S target=S4_2 result=ok",
            "[Playtest] traverse level=Level_C5_Monument source=H1_S target=S4_2 result=ok",
            "[Playtest] traverse level=Level_C5_Monument target=S3_1 result=blocked",
            "[Playtest] checkpoint level=Level_C5_Monument id=cp_a zone=A t=10.0",
            "[Playtest] stuck level=Level_C5_Monument room=Room_S4 after=25.00 held=3.00 t=25.0",
            "[Playtest] reset level=Level_C5_Monument n=1 attemptTime=30.00 total=30.00 t=30.0",
            "[Playtest] night_refused level=Level_C5_Monument via=Socket_H1_D missing=2/5 t=45.0",
            "[Playtest] night_refused level=Level_C5_Monument via=Socket_H1_D missing=2/5 t=50.0",
        ]) + "\n"

        path = _write_temp_log(log)
        try:
            rc, out, err = self._run_main([path])
        finally:
            os.remove(path)

        self.assertEqual(rc, 0)
        self.assertEqual(err, "")
        self.assertIn("traverse H1→S4 ×3", out)
        self.assertIn("night_refused via=Socket_H1_D missing=2/5 ×2", out)
        self.assertIn("Stuck prompts: 1", out)
        self.assertIn("Resets: 1", out)
        self.assertIn("Night refused: 2", out)
        self.assertIn("15.00s: checkpoint cp_a (zone A) -> stuck room=Room_S4", out)

        report = playtest_timeline.parse(log.splitlines())
        self.assertEqual(report["struggle"]["room_visits"], {"S4": 3})

    def test_json_round_trip_and_errors(self):
        rc, out, err = self._run_main([FIXTURE_PATH, "--json"])
        self.assertEqual(rc, 0)
        self.assertEqual(err, "")

        parsed = json.loads(out)
        self.assertEqual(parsed["levels"], ["Level_C5_Monument"])
        self.assertEqual(parsed["total_seconds"], 664.02)
        self.assertEqual(parsed["event_counts"]["night_star"], 5)
        self.assertEqual(parsed["event_counts"]["time"], 7)
        self.assertEqual(parsed["struggle"]["night_refused_count"], 0)
        self.assertEqual(parsed["struggle"]["top_rooms"][0], {"room": "H1", "visits": 11})

        # Ensure round-trip serialization matches structure.
        self.assertEqual(json.loads(json.dumps(parsed)), parsed)

        rc_missing, _, err_missing = self._run_main(["/nonexistent/Player.log"])
        self.assertEqual(rc_missing, 2)
        self.assertNotEqual(err_missing, "")

        rc_usage, _, err_usage = self._run_main([])
        self.assertEqual(rc_usage, 2)
        self.assertNotEqual(err_usage, "")


if __name__ == "__main__":
    unittest.main()
