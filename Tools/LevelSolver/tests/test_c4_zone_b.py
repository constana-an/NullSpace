"""Zone B of Level_C4_School ("让箱子接班", Documentation/GDD/c4/zones/Zone_B_v0.2.md): main solution, necessity of every
mechanic / key object, zero dead states, the light-independent way out, and the trunk rules of master §5.5.
The level is built in memory by gen_c4_school.build() (same bytes as the JSON); the sidecar is the merged zone sidecar."""
from collections import deque
from pathlib import Path
import sys
import unittest

SOLVER = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SOLVER))
import gen_c4_school as GEN  # noqa: E402
from c4_school import zone_b as B  # noqa: E402
from c4_school.sidecar import merged  # noqa: E402
from solve import Level, analyze  # noqa: E402

BEAM = '@14.3316,15.4619,-0.7934'     # B entry point printed by trace_c4_school.py
_LEVEL = None


def level_json():
    global _LEVEL
    if _LEVEL is None:
        _LEVEL = GEN.build()[0]
    return _LEVEL


_LEVELS, _GAZE = {}, {}


def zone_b(goal='Room_G4', beam=True, light_goal=True, reset=False):
    """One shared Level per configuration: gaze / light caches make every later analysis cheap."""
    key = goal, beam, light_goal, reset
    if key not in _LEVELS:
        level = _zone_b(*key)
        # Gaze depends only on (room, poses) and the zone scope (always B here): share it, it is the slow part.
        level.visibility_cache = _GAZE
        _LEVELS[key] = level
    return _LEVELS[key]


def _zone_b(goal, beam, light_goal, reset):
    scope = dict(zone='B', goal=goal, exits=[], powered=[], unpowered=[], assume_links=[], assume_cuts=[],
                 assume_beams=[BEAM] if beam else [], goal_poses=[], goal_light=['Gap_404B'] if light_goal else [])
    return Level(level_json(), sidecar=merged(), zone_scope=scope, zone_reset=reset)


def reachable(level, start):
    seen, queue = {start}, deque([start])
    while queue:
        st = queue.popleft()
        for _, ns in level.moves(st):
            if ns not in seen:
                seen.add(ns)
                queue.append(ns)
    return seen


class ZoneBSolutionTests(unittest.TestCase):
    def test_main_solution(self):
        r = analyze(zone_b())
        self.assertTrue(r['solvable'])
        self.assertEqual(r['shortest_length'], 11)
        self.assertEqual(r['shortest_solution_count'], 4)
        self.assertEqual(r['dead_state_count'], 0)
        for sol in r['solutions']:
            # light to 402 first, box onto the plate, reroute to 404 last, leave through 403's circuit door
            self.assertLess(sol.index('connect 403_rF 402_rC'), sol.index('box Box_B401 mouth->plate'))
            self.assertLess(sol.index('box Box_B401 mouth->plate'), next(i for i, m in enumerate(sol) if '404_rC' in m
                                                                           and m.startswith('connect')))
            self.assertEqual(sol[-1], 'traverse 403_n->G4_s3')

    def test_cut_and_fold_assumption_gives_the_same_result(self):
        scope = dict(zone='B', goal='Room_G4', exits=[], powered=[], unpowered=[], assume_links=['502_fH:503_fH'],
                     assume_cuts=['503_cF:403_cC'], assume_beams=[], goal_poses=[], goal_light=['Gap_404B'])
        r = analyze(Level(level_json(), sidecar=merged(), zone_scope=scope), max_solutions=0)
        self.assertEqual((r['shortest_length'], r['dead_state_count']), (11, 0))

    def test_zone_reset_adds_no_dead_state(self):
        r = analyze(zone_b(reset=True), max_solutions=0)
        self.assertEqual(r['shortest_length'], 11)
        self.assertEqual(r['dead_state_count'], 0)
        self.assertEqual(r['dead_without_zone_reset_count'], 0)


class ZoneBNecessityTests(unittest.TestCase):
    def test_every_key_mechanic_is_needed(self):
        level = zone_b()
        for spec in ('box', 'connect', 'connect:403_rF:402_rC', 'traverse:403_e', 'traverse:403_n'):
            with self.subTest(forbid=spec):
                self.assertFalse(analyze(level, max_solutions=0, forbid=spec)['solvable'])

    def test_light_is_the_only_way_into_the_prep_room(self):
        # Without the beam the sensor never lights: 401 (box, plate) is unreachable.
        self.assertFalse(analyze(zone_b(goal='Room_401', beam=False, light_goal=False), max_solutions=0)['solvable'])

    def test_dropping_through_the_hatch_is_optional(self):
        r = analyze(zone_b(), max_solutions=0, forbid='traverse:403_rF:402_rC')
        self.assertEqual(r['shortest_length'], 12)


class ZoneBSafetyTests(unittest.TestCase):
    def test_the_gallery_is_always_reachable_even_if_the_light_goes(self):
        """From every state reachable with the light, G4 is still reachable with the light (dead count 0 above) and
        without it (zone A changed after the drop)."""
        lit, dark = zone_b(goal='Room_G4', light_goal=False), zone_b(goal='Room_G4', beam=False, light_goal=False)
        states = reachable(lit, lit.initial())
        cache = {}
        for st in states:
            st2 = dark.enter(st)
            if st2 not in cache:
                cache[st2] = any(s.room == 'Room_G4' for s in reachable(dark, st2))
            self.assertTrue(cache[st2], st)

    def test_no_light_escape_is_three_moves(self):
        r = analyze(zone_b(beam=False, light_goal=False))
        self.assertEqual(r['solutions'][0], ['connect 403_rF 402_rC', 'traverse 403_rF->402_rC', 'traverse 402_n->G4_s2'])

    def test_trunk_rules(self):
        d = level_json()
        links = {frozenset((c['a'], c['b'])) for c in d['connections']}
        self.assertNotIn(frozenset(('Socket_403_rF', 'Socket_404_rC')), links)
        self.assertFalse(any('Socket_403_rF' in c for c in links))
        rooms = {r['roomId']: r for r in d['rooms']}
        self.assertEqual([a['id'] for a in rooms['Room_404']['apertures']], ['Gap_404B'])
        self.assertFalse(rooms['Room_404'].get('fixtures'))
        self.assertFalse(B.STUBBED)


if __name__ == '__main__':
    unittest.main()
