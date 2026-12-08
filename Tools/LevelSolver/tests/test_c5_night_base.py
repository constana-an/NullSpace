"""Ch5 night P3: the base night data of Level_C5_Monument as produced by gen_c5_monument.build().

Pins the night skeleton the zone modules must keep (Ch5_Night_Amendment.md contract §1-§3): the moon direction, the
time switch and its night door, exactly the three latch sources, the NightFall hint, the committed JSON staying in
sync with build(), and check_ch5.check passing on the built level. Runs in seconds (build() only)."""
import contextlib
import io
import math
from pathlib import Path
import sys
import unittest
from unittest import mock

SOLVER = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SOLVER))
import check_ch5  # noqa: E402
import gen_c5_monument as GEN  # noqa: E402

MOON = (-0.457, -0.407, 0.791)                    # night light, user Q6 (Ch5_Night_Amendment.md §0)
LATCHES = {'Sensor_W4': True, 'Plate_E5': True, 'D3_Sensor': True}
NIGHT_HINT = {'on': 'NightFall', 'show': 'Night'}
TIME_SWITCH = {'roomId': 'Room_H1', 'nightDoors': ['Socket_H1_D'],
               'keepDoors': ['Socket_H1_W', 'Socket_H1_E'],                       # c5-p0 P0-1, in the JSON since 2026-12-07
               'requires': {'latched': ['Sensor_W4', 'Plate_E5', 'D3_Sensor']}}   # rule C (user 2026-11-27)


def moon_unit():
    n = math.sqrt(sum(c * c for c in MOON))
    return tuple(c / n for c in MOON)


class C5NightBaseTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.level = GEN.build()
        cls.rooms = {r['roomId']: r for r in cls.level['rooms']}

    def test_moon_direction_is_the_unit_vector_of_the_amendment_moon(self):
        d = self.level['sun']['night']['direction']
        for axis, want in zip('xyz', moon_unit()):
            self.assertAlmostEqual(d[axis], want, delta=1e-9, msg=axis)
        self.assertLess(d['y'], 0)

    def test_time_switch_contract(self):
        self.assertEqual(self.level['timeSwitch'], TIME_SWITCH)
        h1 = self.rooms['Room_H1']
        self.assertNotIn('rotation', h1)
        self.assertNotIn('scale', h1)
        self.assertIn('Socket_H1_D', {d['socketId'] for d in h1['doors']})

    def test_exactly_the_three_lock_sources_latch(self):
        latched = {}
        for r in self.level['rooms']:
            for fx in r.get('fixtures', []):
                for o in (fx, fx.get('plate') or {}):
                    if 'latch' in o:
                        latched[o['id']] = o['latch']
        self.assertEqual(latched, LATCHES)
        # Plate_E5 is the nested 'plate' of the E5_Tray fixture, not a fixture of its own.
        tray = next(f for f in self.rooms['Room_E5']['fixtures'] if f['id'] == 'E5_Tray')
        self.assertNotIn('latch', tray)
        self.assertIs(tray['plate']['latch'], True)

    def test_night_hint_exactly_once(self):
        self.assertEqual(self.level['hints'].count(NIGHT_HINT), 1)

    def test_committed_json_matches_build(self):
        out = io.StringIO()
        with mock.patch.object(sys, 'argv', ['gen_c5_monument.py', '--check']):
            with contextlib.redirect_stdout(out):
                self.assertEqual(GEN.main(), 0)
        self.assertIn('OK', out.getvalue())

    def test_check_ch5_passes(self):
        warnings = check_ch5.check(self.level)
        self.assertIsInstance(warnings, list)


if __name__ == '__main__':
    unittest.main()
