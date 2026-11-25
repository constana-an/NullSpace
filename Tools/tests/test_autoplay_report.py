import contextlib
import io
import json
import os
import sys
import tempfile
import unittest

TOOLS_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
if TOOLS_DIR not in sys.path:
    sys.path.insert(0, TOOLS_DIR)

import autoplay_report  # noqa: E402


def _write_temp_log(content: str) -> str:
    fd, path = tempfile.mkstemp(prefix="autoplay_test_", suffix=".log")
    with os.fdopen(fd, "w", encoding="utf-8") as f:
        f.write(content)
    return path


class TestAutoplayReport(unittest.TestCase):
    def _run_main(self, argv: list[str]) -> tuple[int, str, str]:
        stdout = io.StringIO()
        stderr = io.StringIO()
        with contextlib.redirect_stdout(stdout), contextlib.redirect_stderr(stderr):
            rc = autoplay_report.main(argv)
        return rc, stdout.getvalue(), stderr.getvalue()

    def test_all_pass_run(self):
        log = "\n".join([
            "[FrameTimes] start 640x480 vSync=1 target=-1 gpu=Null Device",
            "[FrameTimes] sec=0 frames=100 avgMs=1.0 maxMs=99.9 focus=True",
            "[Playtest] level_start level=Level_01_Entry comfort=Smooth",
            "[FrameTimes] sec=1 frames=60 avgMs=0.5 maxMs=2.4 focus=True",
            "[FrameTimes] sec=2 frames=60 avgMs=0.5 maxMs=4.1 focus=True",
            "[Playtest] level_complete level=Level_01_Entry time=10.60 total=10.59 rotations=0 moves=0 resets=0",
            "[Autoplay] PASS Level_01_Entry in 10.7s",
            "[Playtest] level_start level=Level_02_Rotation comfort=Smooth",
            "[FrameTimes] sec=3 frames=60 avgMs=0.6 maxMs=6.8 focus=True",
            "[Playtest] level_complete level=Level_02_Rotation moves=3 rotations=1 custom_key=foo",
            "[Autoplay] PASS Level_02_Rotation in 7.9s",
            "[Autoplay] PASS all 2 level run(s) (Level_01_Entry, Level_02_Rotation) in 18.6s",
        ]) + "\n"
        path = _write_temp_log(log)
        try:
            rc, out, err = self._run_main([path])
        finally:
            os.remove(path)

        self.assertEqual(rc, 0)
        self.assertEqual(err, "")
        self.assertIn("RESULT OK 2 levels, 0 stuck, 0 exceptions, total 18.6s", out)
        self.assertIn("Level_01_Entry", out)
        self.assertIn("Level_02_Rotation", out)
        self.assertNotIn("99.9", out)

        report = autoplay_report.parse(log.splitlines())
        self.assertTrue(report["summary"]["ok"])
        self.assertEqual(report["levels"][0]["worst_max_ms"], 4.1)
        self.assertEqual(report["levels"][0]["moves"], 0)
        self.assertEqual(report["levels"][1]["worst_max_ms"], 6.8)
        self.assertEqual(report["levels"][1]["moves"], 3)

    def test_fail_level(self):
        log = "\n".join([
            "[Playtest] level_start level=Level_01_Entry comfort=Smooth",
            "[Playtest] level_complete level=Level_01_Entry time=5.00 moves=1",
            "[Autoplay] PASS Level_01_Entry in 5.1s",
            "[Playtest] level_start level=Level_02_Rotation comfort=Smooth",
            "[FrameTimes] sec=1 frames=60 avgMs=1.0 maxMs=12.5 focus=True",
            "[Autoplay] FAIL Level_02_Rotation: goal not reached",
            "[Autoplay] FAIL: Level_02_Rotation failed",
        ]) + "\n"
        path = _write_temp_log(log)
        try:
            rc, out, _ = self._run_main([path])
        finally:
            os.remove(path)

        self.assertEqual(rc, 1)
        self.assertIn("RESULT FAIL", out)
        self.assertIn("Level_02_Rotation", out)

        report = autoplay_report.parse(log.splitlines())
        self.assertFalse(report["summary"]["ok"])
        self.assertEqual(report["levels"][1]["status"], "FAIL")
        self.assertIsNone(report["levels"][1]["robot_seconds"])
        self.assertIsNone(report["levels"][1]["moves"])
        self.assertEqual(report["levels"][1]["worst_max_ms"], 12.5)

    def test_incomplete_mid_level_crash(self):
        log = "\n".join([
            "[Playtest] level_start level=Level_01_Entry comfort=Smooth",
            "[Playtest] level_complete level=Level_01_Entry time=4.00 moves=0",
            "[Autoplay] PASS Level_01_Entry in 4.2s",
            "[Playtest] level_start level=Level_02_Rotation comfort=Smooth",
            "[FrameTimes] sec=1 frames=60 avgMs=1.0 maxMs=8.3 focus=True",
        ]) + "\n"
        path = _write_temp_log(log)
        try:
            rc, out, _ = self._run_main([path])
        finally:
            os.remove(path)

        self.assertEqual(rc, 1)
        self.assertIn("INCOMPLETE", out)
        self.assertIn("RESULT FAIL", out)

        report = autoplay_report.parse(log.splitlines())
        self.assertEqual(report["levels"][1]["status"], "INCOMPLETE")
        self.assertEqual(report["summary"]["incomplete_count"], 1)
        self.assertFalse(report["summary"]["pass_all"])

    def test_stuck_lines_fail_run(self):
        log = "\n".join([
            "[Playtest] level_start level=Level_01_Entry comfort=Smooth",
            "[Playtest] stuck level=Level_01_Entry room=Room_A after=12.00 held=3.00",
            "[Playtest] stuck level=Level_01_Entry room=Room_B after=15.00 held=3.00",
            "[Playtest] level_complete level=Level_01_Entry moves=2",
            "[Autoplay] PASS Level_01_Entry in 18.0s",
            "[Autoplay] PASS all 1 level run(s) (Level_01_Entry) in 18.0s",
        ]) + "\n"
        path = _write_temp_log(log)
        try:
            rc, out, _ = self._run_main([path])
        finally:
            os.remove(path)

        self.assertEqual(rc, 1)
        self.assertIn("RESULT FAIL", out)
        self.assertIn("2 stuck", out)

        report = autoplay_report.parse(log.splitlines())
        self.assertEqual(report["levels"][0]["stuck"], 2)
        self.assertEqual(report["summary"]["total_stuck"], 2)

    def test_exception_counting_and_non_matching_mentions(self):
        log = "\n".join([
            "[Playtest] level_start level=Level_01_Entry comfort=Smooth",
            "[Autoplay] ok: Exception handling verified",
            "Log message mentioning NullReferenceException: should not count",
            "NullReferenceException: Object reference not set to an instance of an object",
            "  InvalidOperationException: Bad state",
            "[12:34:56] ArgumentException: Timestamped exception",
            "[Playtest] level_complete level=Level_01_Entry moves=0",
            "[Autoplay] PASS Level_01_Entry in 3.0s",
            "[Autoplay] PASS all 1 level run(s) (Level_01_Entry) in 3.0s",
        ]) + "\n"
        path = _write_temp_log(log)
        try:
            rc, out, _ = self._run_main([path])
        finally:
            os.remove(path)

        self.assertEqual(rc, 1)
        self.assertIn("RESULT FAIL", out)
        self.assertIn("3 exceptions", out)

        report = autoplay_report.parse(log.splitlines())
        self.assertEqual(report["levels"][0]["exceptions"], 3)
        self.assertEqual(report["summary"]["total_exceptions"], 3)

    def test_frametimes_attribution_per_level(self):
        log = "\n".join([
            "[FrameTimes] sec=1 frames=60 avgMs=1.0 maxMs=50.0 focus=True",
            "[Playtest] level_start level=Level_A comfort=Smooth",
            "[FrameTimes] mirror-turn level=Level_A id=M_1 frames=10 avgMs=2.0 p95Ms=3.0 maxMs=99.0",
            "[FrameTimes] sec=2 frames=60 avgMs=1.0 maxMs=3.2 focus=True",
            "[FrameTimes] sec=3 frames=60 avgMs=1.0 maxMs=7.5 focus=True",
            "[Autoplay] PASS Level_A in 2.0s",
            "[Playtest] level_start level=Level_B comfort=Smooth",
            "[FrameTimes] sec=4 frames=60 avgMs=1.0 maxMs=2.1 focus=True",
            "[FrameTimes] sec=5 frames=60 avgMs=1.0 maxMs=4.4 focus=True",
            "[Autoplay] PASS Level_B in 2.0s",
            "[Autoplay] PASS all 2 level run(s) (Level_A, Level_B) in 4.0s",
        ]) + "\n"
        report = autoplay_report.parse(log.splitlines())
        self.assertEqual(report["levels"][0]["level"], "Level_A")
        self.assertEqual(report["levels"][0]["worst_max_ms"], 7.5)
        self.assertEqual(report["levels"][1]["level"], "Level_B")
        self.assertEqual(report["levels"][1]["worst_max_ms"], 4.4)

    def test_json_output_and_usage_errors(self):
        log = "\n".join([
            "[Playtest] level_start level=Level_01_Entry comfort=Smooth",
            "[FrameTimes] sec=1 frames=60 avgMs=0.5 maxMs=1.9 focus=True",
            "[Playtest] level_complete level=Level_01_Entry moves=1",
            "[Autoplay] PASS Level_01_Entry in 5.5s",
            "[Autoplay] PASS all 1 level run(s) (Level_01_Entry) in 5.5s",
        ]) + "\n"
        path = _write_temp_log(log)
        try:
            rc, out, err = self._run_main([path, "--json"])
        finally:
            os.remove(path)

        self.assertEqual(rc, 0)
        self.assertEqual(err, "")
        parsed = json.loads(out)
        self.assertEqual(parsed["summary"]["result"], "OK")
        self.assertEqual(parsed["summary"]["total_seconds"], 5.5)
        self.assertEqual(parsed["levels"][0]["level"], "Level_01_Entry")
        self.assertEqual(parsed["levels"][0]["moves"], 1)
        self.assertEqual(parsed["levels"][0]["worst_max_ms"], 1.9)

        rc_missing, _, err_missing = self._run_main(["/nonexistent/path/Player.log"])
        self.assertEqual(rc_missing, 2)
        self.assertNotEqual(err_missing, "")

        rc_usage, _, err_usage = self._run_main([])
        self.assertEqual(rc_usage, 2)
        self.assertNotEqual(err_usage, "")


if __name__ == "__main__":
    unittest.main()
