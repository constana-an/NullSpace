"""Night line x --zone scopes (Level_C5_Monument): a zone that does not contain the time room (H1) models
'step out into the hall at night, walk out of a day door and back' as one `day-via` move, and a latched source
counts as lit for goal_light. Both keep the day zone solves free of artefact dead states (zone D had 228)."""
from pathlib import Path
import sys
import unittest

SOLVER = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SOLVER))
import gen_c5_monument as GEN  # noqa: E402
from solve import Level  # noqa: E402

SCOPE_D = dict(zone='D', goal=None, exits=['Socket_D1_N'], powered=[], unpowered=[], assume_links=[], assume_cuts=[],
               assume_beams=[], goal_poses=[], goal_light=['D3_Sensor'])


class NightScopeTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.level = Level(GEN.build(), zone_scope=SCOPE_D)

    def find(self, pred):
        """Breadth-first over real moves from the start until a move/state matches."""
        seen, frontier = set(), [self.level.initial()]
        while frontier:
            nxt = []
            for st in frontier:
                for mv, ns in self.level.moves(st):
                    if pred(mv, ns):
                        return st, mv, ns
                    if ns not in seen:
                        seen.add(ns)
                        nxt.append(ns)
            frontier = nxt
        self.fail('not found')

    def test_early_exit_through_the_crypt_door_stays_day(self):
        """User 2026-11-27: night only after all three locks latched. Leaving D through the crypt door before that
        lands in a day hall, so no night route (the moon well) can replace the D mirror puzzle."""
        _, _, hall = self.find(lambda mv, ns: mv == ('traverse', 'Socket_D1_N', 'Socket_H1_D'))
        self.assertEqual((hall.room, hall.time), ('Room_H1', 'Day'))
        self.assertFalse([mv for mv, _ in self.level.moves(hall) if mv[0] == 'day-via'])
        self.assertFalse(self.level.is_goal(hall))                       # sensor never lit: not a goal

    def test_crypt_door_is_night_once_all_locks_latched(self):
        ch5 = self.level.ch5
        st = self.level.initial()
        some = st._replace(latched=frozenset({'Sensor_W4', 'D3_Sensor'}))
        every = st._replace(latched=frozenset({'Sensor_W4', 'Plate_E5', 'D3_Sensor'}))
        self.assertEqual(ch5.time_after_arrival(some, 'Socket_H1_D'), 'Day')
        self.assertEqual(ch5.time_after_arrival(every, 'Socket_H1_D'), 'Night')
        self.assertEqual(ch5.time_after_arrival(every, 'Socket_H1_S'), 'Day')
        self.assertTrue(self.level.is_goal(every._replace(room='Room_H1', time='Night')))   # latched = lit

    def test_day_via_when_in_the_hall_at_night_outside_the_scope(self):
        """('day-via', door): the zone-H proof (every platform reaches Socket_H1_S at night) stands in for the walk."""
        _, _, hall = self.find(lambda mv, ns: mv == ('traverse', 'Socket_D1_N', 'Socket_H1_D'))
        night = hall._replace(time='Night')
        day = [(mv, ns) for mv, ns in self.level.moves(night) if mv[0] == 'day-via']
        self.assertEqual(len(day), 1)
        self.assertNotEqual(day[0][0][1], 'Socket_H1_D')
        self.assertEqual((day[0][1].room, day[0][1].time), ('Room_H1', 'Day'))

    def test_no_day_via_inside_the_scope(self):
        st = self.level.initial()
        self.assertNotEqual(st.room, 'Room_H1')
        self.assertFalse([mv for mv, _ in self.level.moves(st) if mv[0] == 'day-via'])

class TimeSwitchRequiresValidationTests(unittest.TestCase):
    def check(self, mutate):
        import copy
        import check_ch5 as C
        level = copy.deepcopy(GEN.build())
        mutate(level['timeSwitch'])
        with self.assertRaises(C.Ch5Error) as e:
            C.check(level)
        self.assertIn("Level 'Level_C5_Monument'", str(e.exception))
        return str(e.exception)

    def test_empty(self):
        self.assertIn('at least one latch source', self.check(lambda ts: ts.update(requires={'latched': []})))

    def test_null(self):
        # parity with C# (LevelJsonKeys + LevelLayout.Validate): a written "requires": null is not "no gate"
        self.assertIn('at least one latch source', self.check(lambda ts: ts.update(requires=None)))

    def test_missing_latched(self):
        self.assertIn('at least one latch source', self.check(lambda ts: ts.update(requires={})))

    def test_duplicate(self):
        self.assertIn('twice', self.check(lambda ts: ts.update(requires={'latched': ['D3_Sensor', 'D3_Sensor']})))

    def test_unknown(self):
        self.assertIn("unknown source 'Nope'", self.check(lambda ts: ts.update(requires={'latched': ['Nope']})))

    def test_not_latching(self):
        self.assertIn("'Moon_W3', which does not latch",
                      self.check(lambda ts: ts.update(requires={'latched': ['Moon_W3']})))

    def test_unknown_key(self):
        import check_ch5 as C
        text = GEN.LEVEL_PATH.read_text().replace('"latched": [', '"latchd": [', 1)
        with self.assertRaises(C.Ch5Error):
            C.check_keys(text) if hasattr(C, 'check_keys') else C.check(__import__('json').loads(text))


if __name__ == '__main__':
    unittest.main()
