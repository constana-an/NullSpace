"""Chapter 4 S6 rule extensions in the offline solver (Ch4_BigLevel_Systems_Design.md section 6): X1 always-open
doorways ("open": true cuts pairs) and X2 sun occlusion (sun.occlusion: true, a port of Spatial/SunOcclusion.cs), plus
Sandbox_Shaft_01 end to end. The C# runtime is the reference; the EditMode twin is Ch4ExtensionTests."""
import copy
import json
from pathlib import Path
import sys
import unittest

import numpy as np

SOLVER = Path(__file__).resolve().parents[1]
ROOT = SOLVER.parents[1]
DATA = ROOT / 'Assets/_Project/Data/Levels'
sys.path.insert(0, str(SOLVER))
import check_level_json as CJ
from beam_model import BeamWorld, SunRoom, sun_occluded, trace
from physical_model import Room
from pose24 import ALL24
from solve import Level, analyze, pair

SHAFT = DATA / 'Sandbox_Shaft_01.json'


def v(x, y, z):
    return dict(x=x, y=y, z=z)


def two_rooms(open_pair=True, b_offset=-1.5, zones=False):
    """A at the origin and B east of it (6x4x6, touching), a cut pair through the shared wall; goal in B."""
    a = dict(roomId='Room_A', position=v(0, 0, 0), size=v(6, 4, 6), ceiling=True,
             doors=[dict(socketId='A_O', wall='East', offset=-1.5, kind='Cut')])
    b = dict(roomId='Room_B', position=v(6.5, 0, 0), size=v(6, 4, 6), ceiling=True,
             doors=[dict(socketId='B_O', wall='West', offset=b_offset, kind='Cut')])
    level = dict(levelId='Test_Open', playerSpawn={'position': v(0, 0, 0)}, rooms=[a, b], goal={'roomId': 'Room_B'},
                 cuts=[dict(a='A_O', b='B_O', open=open_pair)])
    if zones:
        cp = lambda rid: [dict(id='cp_' + rid, roomId=rid, center=v(0, 0, 0), size=v(2, 2, 2), spawn=v(0, 0, 0))]
        level['zones'] = [dict(id='ZA', rooms=['Room_A'], checkpoints=cp('Room_A')),
                          dict(id='ZB', rooms=['Room_B'], checkpoints=cp('Room_B'))]
    return level


class OpenDoorwayTests(unittest.TestCase):
    def test_open_from_the_start_without_the_cut_ability(self):
        level = Level(two_rooms())
        self.assertFalse(level.abilities['cut'])
        state = level.initial()
        self.assertEqual(state.cuts, frozenset({pair('A_O', 'B_O')}))
        moves = [m for m, _ in level.moves(state)]
        self.assertIn(('traverse', 'A_O', 'B_O'), moves)
        self.assertFalse(any(m[0] == 'cut' for m in moves))
        result = analyze(level)
        self.assertTrue(result['solvable'])
        self.assertEqual(result['shortest_length'], 1)

    def test_plain_cut_pair_is_closed_and_needs_the_ability(self):
        level = Level(two_rooms(open_pair=False))
        self.assertEqual(level.initial().cuts, frozenset())
        self.assertFalse(analyze(level)['solvable'])
        cut = two_rooms(open_pair=False)
        cut['abilities'] = {'cut': True}
        moves = [m for m, _ in Level(cut).moves(Level(cut).initial())]
        self.assertIn(('cut', 'A_O'), moves)

    def test_never_a_cut_action_even_with_the_ability(self):
        d = two_rooms()
        d['abilities'] = {'cut': True}
        level = Level(d)
        self.assertFalse(any(m[0] == 'cut' for m, _ in level.moves(level.initial())))

    def test_zone_reset_keeps_it_open(self):
        d = two_rooms()
        d['zones'] = [dict(id='Z', rooms=['Room_A', 'Room_B'],
                           checkpoints=[dict(id='cp', roomId='Room_A', center=v(0, 0, 0), size=v(2, 2, 2), spawn=v(0, 0, 0))])]
        level = Level(d, zone_reset=True)
        state = level.initial()
        reset = level.zone_reset_state(state, 'Z')
        self.assertEqual(reset.cuts, frozenset({pair('A_O', 'B_O')}))
        self.assertNotIn(pair('A_O', 'B_O'), reset.links)

    def test_validation_mirrors_layout(self):
        with self.assertRaisesRegex(ValueError, 'crosses zones'):
            Level(two_rooms(zones=True))
        bad = two_rooms(open_pair=False)
        bad['rooms'][0]['doors'].append(dict(socketId='A_X', wall='South'))
        bad['rooms'][1]['doors'].append(dict(socketId='B_X', wall='South'))
        bad['connections'] = [dict(a='A_X', b='B_X', open=True)]
        with self.assertRaisesRegex(ValueError, "sets 'open'"):
            Level(bad)
        with self.assertRaisesRegex(ValueError, 'aligned'):
            Level(two_rooms(b_offset=1.5))

    def test_level_checker(self):
        with self.assertRaisesRegex(CJ.Err, "Open doorway 'A_O' .* crosses zones"):
            CJ.check(two_rooms(zones=True))
        bad = two_rooms(open_pair=False)
        bad['rooms'][0]['doors'].append(dict(socketId='A_X', wall='South'))
        bad['rooms'][1]['doors'].append(dict(socketId='B_X', wall='South'))
        bad['connections'] = [dict(a='A_X', b='B_X', open=True)]
        with self.assertRaisesRegex(CJ.Err, "Test_Open.*'A_X' <-> 'B_X' sets 'open'"):
            CJ.check(bad)
        CJ.check(two_rooms())


def box(rid, pos, size, ceiling=True, **extra):
    return Room(dict(roomId=rid, position=v(*pos), size=v(*size), ceiling=ceiling, **extra))


def stack(over_extra, sun=(0, -1, 0)):
    u = box('Room_U', (0, 0, 0), (8, 4, 8), apertures=[dict(id='Sky_U', wall='Ceiling', size=1.2)])
    o = box('Room_O', (0, 4.5, 0), over_extra.pop('size', (8, 4, 8)), **over_extra)
    return [u, o], np.array(sun, float)


def occluded(rooms, sun, state=lambda sid: 'closed', poses=None):
    u = rooms[0]
    origin = u.world_point(u.aperture_center(u.raw['apertures'][0]), 0)
    return sun_occluded([SunRoom(r, k) for k, r in enumerate(rooms)], 'Room_U', origin, sun, poses or (0,) * len(rooms), state)


class SunOcclusionTests(unittest.TestCase):
    """Same cases as the C# Ch4ExtensionTests.Occlusion_* (identical geometry, identical verdicts)."""

    def test_solid_room_blocks_aperture_chain_or_open_top_passes(self):
        self.assertEqual(occluded(*stack({})), 'Room_O')
        self.assertIsNotNone(occluded(*stack({'apertures': [dict(id='F', wall='Floor', size=1.2)]})))
        self.assertIsNone(occluded(*stack({'apertures': [dict(id='F', wall='Floor', size=1.2),
                                                         dict(id='C', wall='Ceiling', size=0.6)]})))
        self.assertIsNotNone(occluded(*stack({'apertures': [dict(id='F', wall='Floor', size=1.2),
                                                            dict(id='C', wall='Ceiling', offset=1, size=0.6)]})))
        self.assertIsNone(occluded(*stack({'ceiling': False, 'apertures': [dict(id='F', wall='Floor', size=1.2)]})))

    def test_doors_by_state(self):
        below = stack({'doors': [dict(socketId='O_H', wall='Floor', up='North')],
                       'apertures': [dict(id='C', wall='Ceiling', size=0.6)]})
        self.assertIsNotNone(occluded(*below, state=lambda s: 'closed'))
        self.assertIsNotNone(occluded(*below, state=lambda s: 'in'))
        self.assertIsNone(occluded(*below, state=lambda s: 'open'))
        above = stack({'doors': [dict(socketId='O_H', wall='Ceiling', up='North')],
                       'apertures': [dict(id='F', wall='Floor', size=1.2)]})
        self.assertIsNotNone(occluded(*above, state=lambda s: 'closed'))
        self.assertIsNone(occluded(*above, state=lambda s: 'in'))
        self.assertIsNone(occluded(*above, state=lambda s: 'open'))

    def test_oblique_sun_window_and_wall(self):
        sun = (1, -1, 0)
        self.assertIsNotNone(occluded(*stack({}, sun)))
        holes = {'size': (8, 6, 8), 'apertures': [dict(id='F', wall='Floor', offset=-0.25, size=0.8)],
                 'windows': [dict(wall='West', offset=0, elevation=3, width=2, height=1.2)]}
        self.assertIsNone(occluded(*stack(copy.deepcopy(holes), sun)))
        low = copy.deepcopy(holes)
        low['windows'][0]['elevation'] = 0.5
        self.assertIsNotNone(occluded(*stack(low, sun)))
        u = box('Room_U', (0, 0, 0), (8, 4, 8), apertures=[dict(id='Sky_U', wall='Ceiling', size=1.2)])
        beside = [u, box('Room_E', (8.5, 0, 0), (8, 6, 8)), box('Room_N', (0, 4.5, 8.5), (8, 4, 8))]
        self.assertIsNone(occluded(beside, np.array(sun, float)))

    def test_rotatable_room_follows_its_pose(self):
        u = box('Room_U', (0, 0, 0), (8, 4, 8), apertures=[dict(id='Sky_U', wall='Ceiling', offset=1.5, size=1.2)])
        cube = box('Room_O', (0, 4.5, 0), (6, 6, 6), rotation=dict(allowedAxes=['X', 'Z']),
                   apertures=[dict(id='F', wall='Floor', offset=1.5, size=0.6),
                              dict(id='C', wall='Ceiling', offset=1.5, size=0.6)])
        clear = [p for p in range(24) if occluded([u, cube], np.array([0., -1, 0]), poses=(0, p)) is None]
        self.assertIn(0, clear)
        self.assertEqual(len(clear), 2)

    def test_default_is_unchanged(self):
        """Without sun.occlusion the beam model builds no shell models and emits every admitting aperture."""
        d = json.loads(SHAFT.read_text())
        d['sun'].pop('occlusion')
        level = Level(d)
        s = level.initial()
        self.assertFalse(level.beams.occlusion)
        self.assertIn('Sky_Under', level.beams.emitting(s.poses, level.edges(s), s.cuts))
        self.assertIn('Sensor_Under', level.beams.lit(s.poses, level.edges(s), s.cuts, s.boxes))

    def test_level_checker(self):
        d = two_rooms()
        d['sun'] = {'direction': v(1, -1, 0), 'occlusion': 'yes'}
        with self.assertRaisesRegex(CJ.Err, 'sun.occlusion'):
            CJ.check(d)
        d['sun']['occlusion'] = True
        CJ.check(d)


class SidewaysGravityCheckerTests(unittest.TestCase):
    """check_level_json accepts the six axis gravities in levels with zones (as LevelLayout does) and keeps the old
    -Y-only rule for levels without zones. Sandbox_Shaft_01 (a valid level with a -X shaft) used to be rejected."""

    @staticmethod
    def level(gravity, zones=True):
        d = two_rooms(zones=zones)
        for r in d['rooms']:
            r['doors'] = []
        d['cuts'] = []
        d['rooms'][1]['gravity'] = gravity
        if zones:  # checkpoints need a -Y room: one zone, checkpoint in A
            d['zones'] = [dict(d['zones'][0], rooms=['Room_A', 'Room_B'])]
        return d

    def test_shaft_sandbox_passes(self):
        CJ.check(json.loads(SHAFT.read_text()))

    def test_axis_gravity_with_zones_passes(self):
        for g in (v(-1, 0, 0), v(0, 0, 1), v(0, 1, 0)):
            CJ.check(self.level(g))

    def test_without_zones_only_minus_y(self):
        with self.assertRaisesRegex(CJ.Err, 'only models gravity -Y'):
            CJ.check(self.level(v(-1, 0, 0), zones=False))

    def test_non_axis_gravity_fails(self):
        with self.assertRaisesRegex(CJ.Err, 'six axis directions'):
            CJ.check(self.level(v(1, -1, 0)))


class ShaftSandboxTests(unittest.TestCase):
    """Sandbox_Shaft_01 (Documentation/GDD/c4/Sandbox_Shaft_01_notes.md): the facts its PlayMode robots rely on."""

    @classmethod
    def setUpClass(cls):
        cls.level = Level(str(SHAFT))
        cls.start = cls.level.initial()

    def test_open_doorway_carries_the_light(self):
        s = self.start
        self.assertIn(pair('Socket_Ante_o', 'Socket_Side_o'), s.cuts)
        self.assertIn('Sensor_Side', self.level.beams.lit(s.poses, self.level.edges(s), s.cuts, s.boxes))

    def test_skylight_under_a_room_is_dark_until_the_wall_is_cut(self):
        s, beams = self.start, self.level.beams
        self.assertNotIn('Sky_Under', beams.emitting(s.poses, self.level.edges(s), s.cuts))
        self.assertNotIn('Sensor_Under', beams.lit(s.poses, self.level.edges(s), s.cuts, s.boxes))
        cuts = s.cuts | {pair('Socket_OverW_c', 'Socket_Over_c')}
        edges = s.links | frozenset(s.folds) | cuts
        self.assertIn('Sky_Under', beams.emitting(s.poses, edges, cuts))
        self.assertIn('Sensor_Under', beams.lit(s.poses, edges, cuts, s.boxes))

    def test_beam_threads_the_cube_in_one_pose_only(self):
        level, s = self.level, self.start
        i = level.room_index['Room_CUBE']
        edges = level.edges(s)
        partners = {a: b for e in edges for a, b in (e, e[::-1])}
        threading = []
        for p in range(24):
            poses = s.poses[:i] + (p,) + s.poses[i + 1:]
            boxes, doors, sensors, apertures = level.beams.geometry(poses)
            world = BeamWorld(boxes, doors, partners, sensors, {x for e in s.cuts for x in e})
            origin = next(pt for rid, aid, pt in apertures if aid == 'Sky_Above')
            if trace(origin, level.beams.sun, world).segments[-1][1][0] > 3.25:  # past the cube's east outer face
                threading.append(p)
        self.assertEqual(threading, [0])
        self.assertNotEqual(s.poses[i], 0, 'the cube starts in a non-threading pose')

    def test_solvable_with_zone_resets(self):
        result = analyze(Level(str(SHAFT), zone_reset=True))
        self.assertTrue(result['solvable'])


if __name__ == '__main__':
    unittest.main()
