"""The sixth floor of Level_C4_School (impossible spaces #12 + #8 = zone R, #17 = zone S; c4_school/sixth_floor.py,
zone_r.py, zone_s.py; Documentation/GDD/Impossible_Spaces_v0.1.md §11).

Pins: the copy-space placement and plan offsets (601 drawn right over 504, its floor hatch over 504's ceiling hatch;
the twins over 501-503), the interface doors and power wiring (R -> S -> D / C / L, acyclic), the light (Sky_601 lights
Sensor_504 only through 601_rF -> 504_rC; of the three twins only 604's vent sees the sun, and only with its box moved),
the twins' sameness in their own frames, and the zone solutions (solve.py, physical door filter, zone reset: no dead
state)."""
import copy
from pathlib import Path
import sys
import unittest

SOLVER = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SOLVER))
import gen_c4_school as GEN  # noqa: E402
import portal_clearance as PC  # noqa: E402
from c4_school import sixth_floor as SIX  # noqa: E402
from c4_school import zone_s as ZS  # noqa: E402
from c4_school.sidecar import merged  # noqa: E402
from solve import Level, analyze  # noqa: E402

_LEVEL = None
_PROFILE = {}
_blocking_profile = PC.blocking_profile


def _cached_profile(d):
    """portal_clearance.blocking_profile depends only on room / door geometry (~30 s): one per test module (the copies
    below only flip a socket's discovered flag)."""
    if 'p' not in _PROFILE:
        _PROFILE['p'] = _blocking_profile(d)
    return _PROFILE['p']


PC.blocking_profile = _cached_profile


def level_json():
    global _LEVEL
    if _LEVEL is None:
        _LEVEL = GEN.build()[0]
    return _LEVEL


def rooms():
    return {r['roomId']: r for r in level_json()['rooms']}


def doors():
    return {d['socketId']: (r, d) for r in level_json()['rooms'] for d in r['doors']}


def scope(zone, goal, light):
    return dict(zone=zone, goal=goal, exits=[], powered=[], unpowered=[], assume_links=[], assume_cuts=[],
                assume_beams=[], goal_poses=[], goal_light=light)


def solve(d, sc):
    level = Level(d, sidecar=merged(), zone_scope=sc, zone_reset=True)
    PC.apply_physical_filter(level, d)
    return analyze(level, max_solutions=None)


def drawn(room, local=(0.0, 0.0, 0.0)):
    p, o = room['position'], room.get('planOffset', {'x': 0, 'y': 0, 'z': 0})
    return tuple(p[k] + o[k] + local[i] for i, k in enumerate('xyz'))


class SixthFloorLayoutTests(unittest.TestCase):
    def test_zones_and_dark_lamps(self):
        zones = {z['id']: set(z['rooms']) for z in level_json()['zones']}
        self.assertEqual(zones['R'], {'Room_504', 'Room_601'})
        self.assertEqual(zones['S'], {'Room_H6', 'Room_602', 'Room_603', 'Room_604'})
        self.assertNotIn('Room_504', zones['A'])
        for lamp in level_json()['progressLamps']:
            self.assertFalse({'D', 'R', 'S'} & set(lamp['zones']), 'no progress lamp for the shaft / the sixth floor')

    def test_601_is_drawn_right_over_504_and_its_hatch_over_504s(self):
        r = rooms()
        self.assertEqual(drawn(r['Room_601'])[0], r['Room_504']['position']['x'])
        self.assertEqual(drawn(r['Room_601'])[2], r['Room_504']['position']['z'])
        self.assertAlmostEqual(drawn(r['Room_601'])[1], 20.5)        # one storey pitch (4 m) over the fifth floor (16)
        top504 = r['Room_504']['position']['y'] + r['Room_504']['size']['y'] + 0.25
        self.assertAlmostEqual(drawn(r['Room_601'])[1], top504 + 0.25, msg='601 sits on 504\'s ceiling slab')
        dx = SIX.HATCH601[0] - SIX.HATCH504[0]
        dz = SIX.HATCH601[1] - SIX.HATCH504[1]
        self.assertLess((dx * dx + dz * dz) ** 0.5, 1.0, 'the floor hatch is (nearly) over the ceiling hatch')

    def test_copy_space_is_far_from_everything_real(self):
        for short in ('601', 'H6', '602', '603', '604'):
            self.assertGreaterEqual(SIX.physical(short)[0], 1000.0)
        for rid, room in rooms().items():
            if room.get('planOffset') and rid != 'Room_Q5':
                continue
            self.assertLess(room['position']['x'], 100.0, rid)

    def test_twins_are_drawn_over_the_fifth_floor_classrooms(self):
        r = rooms()
        for twin, real in (('602', '501'), ('603', '502'), ('604', '503')):
            p = drawn(r[f'Room_{twin}'])
            q = r[f'Room_{real}']['position']
            self.assertEqual((p[0], p[2]), (q['x'], q['z']))
            self.assertAlmostEqual(p[1], SIX.Y6)
        self.assertEqual(r['Room_Q5']['planOffset'], {'x': 0.0, 'y': -1.5, 'z': 0.0})

    def test_interface_doors_and_power(self):
        d = doors()
        links = {frozenset((c['a'], c['b'])) for c in level_json()['connections']}
        for a, b in (('Socket_SHAFT_6', 'Socket_601_n'), ('Socket_504_e', 'Socket_H6_w'), ('Socket_H6_x', 'Socket_Q5_n'),
                     ('Socket_504_n', 'Socket_G5_s4')):
            self.assertIn(frozenset((a, b)), links)
            self.assertEqual((d[a][1]['kind'], d[b][1]['kind']), ('Fixed', 'Fixed'))
        self.assertEqual(d['Socket_SHAFT_6'][1]['wall'], 'Ceiling')
        unpowered = {s for s, (_, x) in d.items() if x.get('powered') is False}
        sources = {}
        for r in level_json()['rooms']:
            for f in r.get('fixtures', []):
                for s in f.get('powers', []) + f.get('plate', {}).get('powers', []):
                    sources.setdefault(s, set()).add(f.get('id') if 'powers' in f else f['plate']['id'])
        self.assertEqual(sources['Socket_504_e'], {'Sensor_504'})
        self.assertEqual(sources['Socket_H6_w'], {'Sensor_504'})
        for s in ('Socket_H6_x', 'Socket_Q5_n', 'Socket_Q1_e', 'Socket_G1_w', 'Socket_Q2_e', 'Socket_G2_w'):
            self.assertIn(s, unpowered)
            self.assertEqual(sources[s], {'Sensor_602', 'Sensor_603', 'Sensor_604'})

    def test_twins_are_the_same_room_in_their_own_frames(self):
        r = rooms()

        def canon(short):
            inv = {'South': lambda x, z: (x, z), 'East': lambda x, z: (z, -x), 'North': lambda x, z: (-x, -z)}
            f = inv[SIX.TWINS[short][0]]
            room = r[f'Room_{short}']
            fx = sorted((x['id'].split('_')[0], *(round(v, 3) for v in f(x['center']['x'], x['center']['z'])),
                         round(x['center']['y'], 3)) for x in room['fixtures'])
            box = next(o for o in level_json()['objects'] if o['roomId'] == f'Room_{short}')
            return fx, tuple(round(v, 3) for v in f(box['position']['x'], box['position']['z'])), len(room['windows'])
        self.assertEqual(canon('602'), canon('604'))
        self.assertEqual(canon('603'), canon('604'))

    def test_only_604_faces_the_sun(self):
        self.assertEqual([s for s in SIX.TWINS if SIX.sun_faces(SIX.TWINS[s][0])], [SIX.SUNNY])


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


class SixthFloorSolutionTests(unittest.TestCase):
    def test_zone_r(self):
        d = copy.deepcopy(level_json())
        for r in d['rooms']:
            for x in r['doors']:
                if x['socketId'] == 'Socket_504_rC':
                    x['discovered'] = True          # the player has been in 504 (it is on the fifth floor, zone A's)
        res = solve(d, scope('R', 'Room_504', ['Sensor_504']))
        self.assertTrue(res['solvable'])
        self.assertEqual(res['solutions'], [['connect 601_rF 504_rC', 'traverse 601_rF->504_rC']])
        self.assertEqual(res['dead_state_count'], 0)

    def test_zone_r_needs_504s_hatch_discovered(self):
        res = solve(level_json(), scope('R', 'Room_504', ['Sensor_504']))
        self.assertFalse(res['solvable'], 'from 601 alone nothing to connect to: the target is found in 504')

    def test_zone_s(self):
        res = solve(level_json(), scope('S', 'Room_H6', ['Sensor_604']))
        self.assertTrue(res['solvable'])
        self.assertEqual(res['shortest_length'], 3)
        self.assertEqual(sorted(s[1] for s in res['solutions']), ['box Box_S604 vent->east', 'box Box_S604 vent->west'])
        self.assertEqual(res['dead_state_count'], 0)


if __name__ == '__main__':
    unittest.main()
