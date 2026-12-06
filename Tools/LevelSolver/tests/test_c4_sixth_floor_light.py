"""The sixth floor's light (Level_C4_School zone R / S, split out of test_c4_sixth_floor on 2026-12-05): Sky_601
lights Sensor_504 only through 601_rF -> 504_rC; of the three twins only 604's vent sees the sun, and only with its box
moved. Light tracing over the whole school takes ~400 s alone (~650 s next to other modules), so this is a GIANT module
(Tools/test_impact.py): it runs only with SOLVER=1 (milestones). The zone R / S main line (LevelC4SchoolPlayTests and the
build's -autoplay) still lights both sensors on every `play` run."""
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parent))
from test_c4_sixth_floor import SIX, ZS, Level, level_json, merged  # noqa: E402


class SixthFloorLightTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.level = Level(level_json(), sidecar=merged())
        cls.start = cls.level.initial()

    def _lit(self, links=(), boxes=None):
        level, st = self.level, self.start
        st = st._replace(links=st.links | frozenset(tuple(sorted(e)) for e in links))
        if boxes:
            spots = list(st.boxes)
            for bid, spot in boxes.items():
                i = level.box_ids.index(bid)
                spots[i] = spot
            st = st._replace(boxes=tuple(spots))
        return level.lit_sensors(st)

    def test_sensor_504_is_lit_only_through_the_sixth_floor_hatch(self):
        self.assertNotIn('Sensor_504', self._lit())
        self.assertIn('Sensor_504', self._lit([('Socket_601_rF', 'Socket_504_rC')]))

    def test_twin_sensors(self):
        self.assertFalse({'Sensor_602', 'Sensor_603', 'Sensor_604'} & set(self._lit()), 'every vent starts plugged')
        for short in SIX.TWINS:
            for spot in ('east', 'west'):
                lit = self._lit(boxes={ZS.box_id(short): spot})
                self.assertEqual(f'Sensor_{short}' in lit, short == SIX.SUNNY, (short, spot))


if __name__ == "__main__":
    unittest.main()
