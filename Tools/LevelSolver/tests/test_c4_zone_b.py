"""Zone B of Level_C4_School ("让箱子接班", Documentation/GDD/c4/zones/Zone_B_v0.2.md, v0.3 content): main solution,
necessity of every mechanic / key object, zero dead states, the way out of a dark 403 (Box_B404 on Plate_404, Issue
#43), the press => block geometry of the 404 track, the portal-clearance audit of B's sockets, and the trunk rules.
Every solver run uses the physical door filter (portal_clearance.apply_physical_filter = solve.py --physical-doors).
The level is built in memory by gen_c4_school.build() (same bytes as the JSON); the sidecar is the merged zone sidecar."""
from collections import deque
import copy
from pathlib import Path
import sys
import unittest

import numpy as np

SOLVER = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SOLVER))
import gen_c4_school as GEN  # noqa: E402
import portal_clearance as PC  # noqa: E402
from c4_school import furniture as F  # noqa: E402
from c4_school import zone_b as B  # noqa: E402
from c4_school.sidecar import merged  # noqa: E402
from solve import Level, analyze  # noqa: E402

BEAM = '@14.3316,15.4619,-0.7934'     # B entry point printed by trace_c4_school.py
B_ROOMS = {'Room_401', 'Room_402', 'Room_403', 'Room_404', 'Room_G4', 'Room_T4'}
_LEVEL = None


def level_json():
    global _LEVEL
    if _LEVEL is None:
        _LEVEL = GEN.build()[0]
    return _LEVEL


def with_gallery_landing(d):
    """The lead's fallback (Issue #43, not applied): B's first checkpoint (= zone-reset landing) at G4's west end,
    cp_b in 403 second."""
    d = copy.deepcopy(d)
    zone = next(z for z in d['zones'] if z['id'] == 'B')
    zone['checkpoints'].insert(0, {'id': 'cp_b0', 'roomId': 'Room_G4', 'center': {'x': -14.5, 'y': 0.0, 'z': 0.0},
                                   'size': {'x': 3.0, 'y': 2.5, 'z': 2.5}, 'spawn': {'x': -14.5, 'y': 0.0, 'z': 0.0},
                                   'yaw': 0})
    return d


_LEVELS, _GAZE, _PROFILES = {}, {}, {}
_blocking_profile = PC.blocking_profile


def _cached_profile(d):
    """portal_clearance.blocking_profile depends only on the level JSON and takes ~30 s: compute it once per JSON."""
    key = id(d)
    if key not in _PROFILES:
        _PROFILES[key] = (d, _blocking_profile(d))
    return _PROFILES[key][1]


PC.blocking_profile = _cached_profile


def zone_b(goal='Room_G4', beam=True, light_goal=True, reset=False, start=None, gallery_landing=False):
    """One shared Level per configuration, always with the physical door filter: gaze / light caches make every later
    analysis cheap."""
    key = goal, beam, light_goal, reset, start, gallery_landing
    if key not in _LEVELS:
        if gallery_landing:
            if 'gallery' not in _PROFILES:
                g = with_gallery_landing(level_json())
                _PROFILES['gallery'] = g
                _PROFILES[id(g)] = (g, _cached_profile(level_json()))    # checkpoints do not change clearance
            d = _PROFILES['gallery']
        else:
            d = level_json()
        scope = dict(zone='B', goal=goal, exits=[], powered=[], unpowered=[], assume_links=[], assume_cuts=[],
                     assume_beams=[BEAM] if beam else [], goal_poses=[],
                     goal_light=['Gap_404B'] if light_goal else [])
        level = Level(d, sidecar=merged(), zone_scope=scope, zone_reset=reset)
        PC.apply_physical_filter(level, d)
        if start:
            level.start = start
        # Gaze depends only on (room, poses) and the zone scope (always B here): share it, it is the slow part.
        level.visibility_cache = _GAZE
        _LEVELS[key] = level
    return _LEVELS[key]


def setUpModule():
    # One-off ~60 s shared setup (clearance profile + gaze of zone B), so no single test carries it.
    zone_b(beam=False, light_goal=False).initial()


def reachable(level, start):
    seen, queue = {start}, deque([start])
    while queue:
        st = queue.popleft()
        for _, ns in level.moves(st):
            if ns not in seen:
                seen.add(ns)
                queue.append(ns)
    return seen


def reaches_gallery(level, state, cache):
    if state not in cache:
        cache[state] = any(s.room == 'Room_G4' for s in reachable(level, state))
    return cache[state]


class ZoneBSolutionTests(unittest.TestCase):
    def test_main_solution(self):
        r = analyze(zone_b())
        self.assertTrue(r['solvable'])
        self.assertEqual(r['shortest_length'], 12)
        self.assertEqual(r['shortest_solution_count'], 4)
        self.assertEqual(r['dead_state_count'], 0)
        for sol in r['solutions']:
            # light to 402 first, box onto the plate, reroute to 404 last, leave through 403's circuit door
            self.assertLess(sol.index('connect 403_rF 402_rC'), sol.index('box Box_B401 mouth->plate'))
            self.assertLess(sol.index('box Box_B401 mouth->plate'), next(i for i, m in enumerate(sol) if '404_rC' in m
                                                                           and m.startswith('connect')))
            self.assertEqual(sol[-1], 'traverse 403_n->G4_s3')
            self.assertFalse(any('Box_B404' in m for m in sol))
            self.assertFalse(any(m.startswith('traverse 403_rF') for m in sol))   # nobody drops through the hatch

    def test_cut_and_fold_assumption_gives_the_same_result(self):
        scope = dict(zone='B', goal='Room_G4', exits=[], powered=[], unpowered=[], assume_links=['502_fH:503_fH'],
                     assume_cuts=['503_cF:403_cC'], assume_beams=[], goal_poses=[], goal_light=['Gap_404B'])
        level = Level(level_json(), sidecar=merged(), zone_scope=scope)
        PC.apply_physical_filter(level, level_json())
        r = analyze(level, max_solutions=0)
        self.assertEqual((r['shortest_length'], r['dead_state_count']), (12, 0))

    def test_zone_reset_adds_no_dead_state(self):
        r = analyze(zone_b(reset=True), max_solutions=0)
        self.assertEqual(r['shortest_length'], 12)
        self.assertEqual(r['dead_state_count'], 0)
        self.assertEqual(r['dead_without_zone_reset_count'], 0)


class ZoneBNecessityTests(unittest.TestCase):
    def test_every_key_mechanic_is_needed(self):
        level = zone_b()
        for spec in ('box:Box_B401', 'connect', 'connect:403_rF:402_rC', 'traverse:403_e', 'traverse:403_n'):
            with self.subTest(forbid=spec):
                self.assertFalse(analyze(level, max_solutions=0, forbid=spec)['solvable'])

    def test_the_404_box_is_never_needed(self):
        r = analyze(zone_b(), max_solutions=0, forbid='box:Box_B404')
        self.assertEqual(r['shortest_length'], 12)

    def test_light_is_the_only_way_into_the_prep_room(self):
        # Without the beam the sensor never lights: 401 (box, plate) is unreachable, Box_B404 or not.
        self.assertFalse(analyze(zone_b(goal='Room_401', beam=False, light_goal=False), max_solutions=0)['solvable'])


class ZoneBDarkTests(unittest.TestCase):
    """No upstream light (zone A changed before / after the drop, or a zone reset while A is unsolved)."""

    def test_dark_escape_is_four_moves_through_the_404_box(self):
        r = analyze(zone_b(beam=False, light_goal=False))
        self.assertEqual(r['shortest_length'], 4)
        self.assertEqual(r['dead_state_count'], 0)
        self.assertEqual(sorted(sol[1] for sol in r['solutions']), ['box Box_B404 west->edge', 'box Box_B404 west->plate'])
        for sol in r['solutions']:
            self.assertEqual([sol[0], sol[2], sol[3]], ['traverse 403_e->404_w', 'traverse 404_w->403_e',
                                                        'traverse 403_n->G4_s3'])

    def test_dark_with_zone_reset_has_no_dead_state(self):
        r = analyze(zone_b(beam=False, light_goal=False, reset=True), max_solutions=0)
        self.assertEqual(r['shortest_length'], 4)
        self.assertEqual((r['dead_state_count'], r['dead_without_zone_reset_count']), (0, 0))

    def test_without_the_404_box_a_dark_403_is_a_trap(self):
        # The defect of Issue #43 without v0.3: no way out of 403 by the player's own moves.
        self.assertFalse(analyze(zone_b(beam=False, light_goal=False), max_solutions=0,
                                 forbid='box:Box_B404')['solvable'])

    def test_the_gallery_is_always_reachable_even_if_the_light_goes(self):
        """From every state reachable with the light, G4 is reachable with the light (dead count 0 above) and without
        it (zone A changed while the player was away)."""
        lit, dark = zone_b(goal='Room_G4', light_goal=False), zone_b(goal='Room_G4', beam=False, light_goal=False)
        cache = {}
        for st in reachable(lit, lit.initial()):
            self.assertTrue(reaches_gallery(dark, dark.enter(st), cache), st)


class ZoneBReentryTests(unittest.TestCase):
    """Coming back from Q4 into G4 with B in its initial state (403 shut): from 402 the player connects 402's own red
    hatch to 403_rF (seen through the partition window), the light opens P1 and P2, and the zone is solved from there."""

    def test_from_the_gallery_with_the_light(self):
        r = analyze(zone_b(start='Room_G4'))
        self.assertEqual((r['shortest_length'], r['dead_state_count']), (11, 0))
        for sol in r['solutions']:
            self.assertEqual(sol[:2], ['traverse G4_s2->402_n', 'connect 402_rC 403_rF'])
        r = analyze(zone_b(start='Room_G4', reset=True), max_solutions=0)
        self.assertEqual((r['shortest_length'], r['dead_state_count'], r['dead_without_zone_reset_count']), (11, 0, 0))

    def test_gallery_landing_fallback_is_harmless_but_not_needed(self):
        """The lead's fallback (B's first checkpoint = reset landing in G4, cp_b second): with the light the zone is
        still solvable from G4 (11 moves, 0 dead); without it a dark 403 is left by one zone reset. v0.3 does not need
        it (the dark escape above is the player's own 4 moves)."""
        r = analyze(zone_b(reset=True, gallery_landing=True), max_solutions=0)
        self.assertEqual((r['shortest_length'], r['dead_state_count']), (11, 0))
        r = analyze(zone_b(beam=False, light_goal=False, reset=True, gallery_landing=True, start='Room_403'),
                    max_solutions=0)
        self.assertEqual((r['shortest_length'], r['dead_state_count']), (1, 0))


class ZoneBTrackGeometryTests(unittest.TestCase):
    def test_pressing_the_404_plate_always_blocks_the_beam(self):
        """Every track position whose box overlaps Plate_404's sense square (runtime: OverlapBox of inner x inner)
        keeps the beam from Gap_404B; the start position does not."""
        import trace_c4_school as T
        import c4_school
        tk = T.Trunk(T.LEVEL) if T.LEVEL.exists() else None
        if tk is None:
            self.skipTest('level JSON not generated')
        base = tk.solved_state(c4_school.load_all())

        def lit(xc):
            st = tk.apply(base, {'boxes': {B.BOX2: ('Room_404', (xc, 0.0, B.TRK_Z))}})
            return tk.run(*st)[1]['Sky_502'].lit_sensor

        half = B.BOX_SIZE / 2 + B.TRAY2_INNER / 2
        for xc in np.arange(B.BOX2_WEST, B.BOX2_PLATE + 1e-9, 0.05):
            with self.subTest(x=round(float(xc), 2)):
                if abs(xc - B.BOX2_PLATE) < half:
                    self.assertIsNone(lit(xc))
        self.assertEqual(lit(B.BOX2_WEST), 'Sensor_LOBBY')
        self.assertGreater(B.BOX2_EDGE, B.BOX2_PLATE - half)        # the "edge" spot really presses


class ZoneBClearanceTests(unittest.TestCase):
    def test_only_the_light_only_hatch_is_blocked(self):
        rows = [r for r in PC.table(level_json()) if r['room'] in B_ROOMS]
        blocked = {r['socket'] for r in rows if r['clearance'] <= 0}
        self.assertEqual(blocked, {'Socket_403_rF'})
        used = {'Socket_403_n', 'Socket_G4_s3', 'Socket_401_e', 'Socket_402_w', 'Socket_G4_w'}
        self.assertTrue(used <= {r['socket'] for r in rows if r['clearance'] > 0})


class ZoneBTrunkTests(unittest.TestCase):
    def test_trunk_rules(self):
        d = level_json()
        links = {frozenset((c['a'], c['b'])) for c in d['connections']}
        self.assertNotIn(frozenset(('Socket_403_rF', 'Socket_404_rC')), links)
        self.assertFalse(any('Socket_403_rF' in c for c in links))
        rooms = {r['roomId']: r for r in d['rooms']}
        self.assertEqual([a['id'] for a in rooms['Room_404']['apertures']], ['Gap_404B'])
        self.assertEqual(sorted(f['id'] for f in rooms['Room_404']['fixtures'] if not F.is_furniture(f['id'])),
                         ['Cabinet_404_S', 'Curb_404_E', 'Curb_404_W', 'Rail_404_N', 'Tray_404'])
        plate = next(f for f in rooms['Room_404']['fixtures'] if f['id'] == 'Tray_404')['plate']
        self.assertEqual(sorted(plate['powers']), ['Socket_403_n', 'Socket_G4_s3'])     # never the prep-room door
        self.assertFalse(B.STUBBED)


if __name__ == '__main__':
    unittest.main()
