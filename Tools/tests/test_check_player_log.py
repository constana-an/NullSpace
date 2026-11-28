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

import check_player_log  # noqa: E402


def _write_temp_log(content: str) -> str:
    fd, path = tempfile.mkstemp(prefix="check_player_log_test_", suffix=".log")
    with os.fdopen(fd, "w", encoding="utf-8") as f:
        f.write(content)
    return path


class TestCheckPlayerLog(unittest.TestCase):
    def _run_main(self, argv: list[str]) -> tuple[int, str, str]:
        stdout = io.StringIO()
        stderr = io.StringIO()
        with contextlib.redirect_stdout(stdout), contextlib.redirect_stderr(stderr):
            rc = check_player_log.main(argv)
        return rc, stdout.getvalue(), stderr.getvalue()

    def test_autoplay_pass_all_and_concise_output(self):
        log = "\n".join([
            "[Playtest] level_start level=Level_01_Entry comfort=Smooth",
            "[Autoplay] PASS Level_01_Entry in 10.7s",
            "[Playtest] level_start level=Level_C5_Monument comfort=Smooth",
            "[Autoplay] PASS Level_C5_Monument in 372.5s",
            "[Autoplay] PASS all 2 level run(s) (Level_01_Entry, Level_C5_Monument) in 383.2s",
        ]) + "\n"
        path = _write_temp_log(log)
        try:
            rc, out, err = self._run_main([path, "--expect-pass-all"])
        finally:
            os.remove(path)

        self.assertEqual(rc, 0)
        self.assertEqual(err, "")
        self.assertIn("OK", out)
        self.assertIn("pass=2 fail=0 incomplete=0 pass_all=yes(2,383.2s)", out)
        # Passing level names should not be spammed line-by-line.
        self.assertNotIn("Level_01_Entry", out)
        self.assertNotIn("Level_C5_Monument", out)

    def test_expect_pass_all_fails_when_missing(self):
        log = "\n".join([
            "[Playtest] level_start level=Level_01_Entry comfort=Smooth",
            "[Autoplay] PASS Level_01_Entry in 10.7s",
        ]) + "\n"
        path = _write_temp_log(log)
        try:
            rc, out, _ = self._run_main([path, "--expect-pass-all"])
        finally:
            os.remove(path)

        self.assertEqual(rc, 1)
        self.assertIn("FAIL:", out)
        self.assertIn("PASS all", out)

    def test_autoplay_fail_and_stuck_and_grouped_exceptions(self):
        log = "\n".join([
            "[Playtest] level_start level=Level_01_Entry comfort=Smooth",
            "NullReferenceException: Object reference not set to an instance of an object",
            "[Playtest] stuck level=Level_01_Entry room=Room_A after=12.00 held=3.00",
            "Log message mentioning NullReferenceException: ignore me",
            "System.InvalidOperationException: Bad state",
            "NullReferenceException: Second null ref",
            "[12:34:56] Exception: Generic failure",
            "[Autoplay] FAIL Level_01_Entry: goal not reached",
            "[Autoplay] FAIL: Level_01_Entry failed",
        ]) + "\n"
        path = _write_temp_log(log)
        try:
            rc, out, _ = self._run_main([path])
        finally:
            os.remove(path)

        self.assertEqual(rc, 1)
        self.assertIn("FAIL:", out)
        self.assertIn("pass=0 fail=1", out)
        self.assertIn("stuck=1 exceptions=4", out)
        self.assertIn("NullReferenceException x2 (first line 2)", out)
        self.assertIn("System.InvalidOperationException x1 (first line 5)", out)
        self.assertIn("Exception x1 (first line 7)", out)

    def test_build_log_greybox_dome_and_stale(self):
        log = "\n".join([
            "[BoulleeDoorStyle] Room_E5/Socket_E5_W: no SM_Ch5_DoorFrame_110x110x15.fbx (build_props.py); greybox frame kept.",
            "[BoulleeShadowHallStyle] Level_C5_Monument: caster C_H_Obelisk: no SM_Ch5_Caster_180x180x1000.fbx (Tools/Blender/ch5/props/build_all.sh with CASTERS=); greybox kept.",
            "[BoulleeShadowHallStyle] Level_C5_Monument: mirror M_H: props missing; greybox kept.",
            "[BoulleeLevelStyle] Sandbox_Boullee_02: dome reveal over Room_H (11 rings)",
            "[BoulleeLevelStyle] Room_H1: Room.fbx has no DomeRing_00; dome reveal off.",
            "[BoulleeLevelStyle] Level_C5_Monument/Room_H1: STALE compiled room (manifest aaa, inputs bbb): re-run compile_level.sh; base room kept.",
            "[ArtBake] Level_C2_A2_TwoSizes/Room_A: 12 charts, 512², 4.0 texels/m, input deadbeef, STALE",
        ]) + "\n"
        path = _write_temp_log(log)
        try:
            rc_fail, out_fail, _ = self._run_main([
                path,
                "--max-greybox", "0",
                "--expect-dome", "Level_C5_Monument",
            ])
            rc_allow, out_allow, _ = self._run_main([
                path,
                "--max-greybox", "5",
                "--max-stale", "2",
                "--expect-dome", "Sandbox_Boullee_02",
            ])
        finally:
            os.remove(path)

        self.assertEqual(rc_fail, 1)
        self.assertIn("3 greybox kept (max 0)", out_fail)
        self.assertIn("missing dome reveal for Level_C5_Monument", out_fail)
        self.assertIn("2 STALE (max 0)", out_fail)
        self.assertIn("Room_E5/Socket_E5_W (frame)", out_fail)
        self.assertIn("caster C_H_Obelisk", out_fail)
        self.assertIn("mirror M_H", out_fail)
        self.assertIn("Sandbox_Boullee_02 / Room_H (11 rings)", out_fail)

        self.assertEqual(rc_allow, 0)
        self.assertIn("OK", out_allow)

    def test_json_and_missing_file(self):
        log = "\n".join([
            "[BoulleeLevelStyle] Level_C5_Monument: dome reveal over Room_H1 (12 rings)",
            "[Playtest] level_start level=Level_C5_Monument comfort=Smooth",
            "[Autoplay] PASS Level_C5_Monument in 100.0s",
            "[Autoplay] PASS all 1 level run(s) (Level_C5_Monument) in 100.0s",
        ]) + "\n"
        path = _write_temp_log(log)
        try:
            rc, out, err = self._run_main([
                path,
                "--expect-pass-all",
                "--max-greybox", "0",
                "--expect-dome", "Level_C5_Monument",
                "--json",
            ])
        finally:
            os.remove(path)

        self.assertEqual(rc, 0)
        self.assertEqual(err, "")
        parsed = json.loads(out)
        self.assertTrue(parsed["evaluation"]["ok"])
        self.assertEqual(parsed["build"]["dome_reveal_count"], 1)
        self.assertEqual(parsed["build"]["dome_reveals"][0]["rings"], 12)

        rc_missing, _, err_missing = self._run_main(["/nonexistent/Player.log"])
        self.assertEqual(rc_missing, 2)
        self.assertNotEqual(err_missing, "")


if __name__ == "__main__":
    unittest.main()
