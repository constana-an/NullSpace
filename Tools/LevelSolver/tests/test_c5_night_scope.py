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

    def test_early_exit_through_the_crypt_door_is_night_and_offers_day_via(self):
        _, _, hall = self.find(lambda mv, ns: mv == ('traverse', 'Socket_D1_N', 'Socket_H1_D'))
        self.assertEqual((hall.room, hall.time), ('Room_H1', 'Night'))
        back = dict(self.level.moves(hall))
        day = [(mv, ns) for mv, ns in back.items() if mv[0] == 'day-via']
        self.assertEqual(len(day), 1)
        self.assertNotEqual(day[0][0][1], 'Socket_H1_D')
        self.assertEqual((day[0][1].room, day[0][1].time), ('Room_H1', 'Day'))
        self.assertFalse([mv for mv, _ in self.level.moves(day[0][1]) if mv[0] == 'day-via'])   # not by day
        self.assertFalse(self.level.is_goal(hall))                       # sensor never lit: not a goal
        self.assertTrue(self.level.is_goal(hall._replace(latched=frozenset({'D3_Sensor'}))))   # latched = lit

    def test_no_day_via_inside_the_scope(self):
        st = self.level.initial()
        self.assertNotEqual(st.room, 'Room_H1')
        self.assertFalse([mv for mv, _ in self.level.moves(st) if mv[0] == 'day-via'])

if __name__ == '__main__':
    unittest.main()
