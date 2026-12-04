"""Chapter 6 side quests (concept v0.2 §3.4): every draft in c6_snowinn/act*.py is solvable, and each puzzle's key move
is needed (forbidding it leaves the side quest unsolvable). The real-level geometry is proved by the PlayMode robots
(LevelC6SnowInnSidePlayTests). Room-level model: positional box details are the robots' job."""
import contextlib
import io
import os
import sys
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
SOLVER = os.path.dirname(HERE)
sys.path.insert(0, SOLVER)
sys.path.insert(0, os.path.join(SOLVER, 'c6_snowinn'))

import act1_dusk as a1  # noqa: E402
import act2_night as a2  # noqa: E402
import act3_dawn as a3  # noqa: E402


def solve(lv, forbid=None, sidecar=None):
    with contextlib.redirect_stdout(io.StringIO()):
        if lv['levelId'].startswith('Draft_C6_Act3'):
            return a3.run(lv, sidecar, forbid=forbid)
        return a1._level_with_auto_spots(lv, sidecar, forbid)


class SideQuestDraftTests(unittest.TestCase):
    def assertSolvable(self, lv, sidecar=None):
        r = solve(lv, sidecar=sidecar)
        self.assertTrue(r['solvable'], f"{lv['levelId']} should be solvable")
        return r

    def assertNeeded(self, lv, forbid, sidecar=None):
        r = solve(lv, forbid=forbid, sidecar=sidecar)
        self.assertFalse(r['solvable'], f"{lv['levelId']}: forbidding {forbid} should leave it unsolvable")

    # 石灯之铃（下）(A3S6): ① front yard (ice detour, one lantern), ② back yard (two lanterns, two gates)
    def test_bell_below(self):
        lv = a3.bell_level()
        self.assertSolvable(lv)
        self.assertNeeded(lv, 'ring:FP_BFRONT_1')
        self.assertNeeded(lv, 'ring:FP_BYARD_1')
        self.assertNeeded(lv, 'ring:FP_BYARD_2')


    # 汤之仓库 (A3S1): one outlet, three steam links (① entrance seal, ② seat over the hatch plate, ③ egg-door seal);
    # the box order of ③ (link the tunnel's end before the push) is proved by the PlayMode robot.
    def test_steam_store(self):
        lv = a3.steam_level('solver')
        r = self.assertSolvable(lv)
        self.assertEqual(7, r['shortest_length'])
        for f in ('connect:STOREF_01:STORE_01', 'connect:STOREF_01:STORE_03', 'connect:STOREF_01:STOREIN_05'):
            self.assertNeeded(lv, f)

    # 无门之间 (A2S7): ① the lamp lights the next room's paper, ② the stand chain GUESTC -> GUESTD -> GUESTE,
    # ③ the hidden room is found only through paper; the box lanes of ③ are proved by the PlayMode robot.
    def test_shoji_rooms(self):
        lv = a2.shoji_level('solver')
        r = self.assertSolvable(lv)
        self.assertEqual(13, r['shortest_length'])
        for f in ('lamp', 'lamp:LS_GUESTC_E', 'lamp:LS_GUESTD_E', 'lamp:LS_GUESTE_E'):
            self.assertNeeded(lv, f)

    # 屋根裏 (A2S4): ① the mouth to LOFT's hatch (puzzle-1 draft), ② the same mouth fed to ATTIC's bucket (lift A to the
    # shelf), then UPPER's (lift B to the high shelf). The tunnel block of ③ and the window discovery: PlayMode robot.
    def test_snow_attic(self):
        lv = a2.snow_level()
        self.assertSolvable(lv)
        self.assertNeeded(lv, 'connect')
        for goal, feed in (('shelf', 'connect:ATTIC_02'), ('high', 'connect:UPPER_02')):
            lv = a2.attic_level(goal)
            self.assertSolvable(lv)
            self.assertNeeded(lv, feed)


if __name__ == '__main__':
    unittest.main()
