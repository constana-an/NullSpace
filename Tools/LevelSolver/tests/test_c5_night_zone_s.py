"""Zone S night proof, from the H1_S arrival at Socket_S4_2 with all three locks
latched and F_S1/F_S2 revealed on the daytime trip:

    traverse S4_1->S3_2
    traverse S3_1->S2_2
    traverse S2_1->S1_1
    reveal F_S3             (from just inside S1's north door, facing south)
    star Star_S             (walk up the ramp onto S1_MoonLedge)
"""

import copy
import json
import math
import unittest

import numpy as np

from test_c5_night_zone_h import COVER, RING, boxes_of, bridge_strokes, cast, coverage, paint, stand_eyes

import check_ch5 as C
import gen_c5_monument as GEN
from ch5_model import JUMP_UP
from solve import Level, analyze
from solver_analysis import explore

BRIDGE, LEDGE, STAR = 'F_S3', 'S1_MoonLedge', 'Star_S'
LOCKS = frozenset({'Sensor_W4', 'Plate_E5', 'D3_Sensor'})
DAY_FIGURES = frozenset({'F_S1', 'F_S2'})
# Day checkpoint and exit from Zone_S_v0.1.md §3.
DAY_SCOPE = dict(zone='S', exits=['Socket_S4_2'])
DAY_SOLUTION = ['traverse S2_2->S3_1', 'reveal F_S2', 'traverse S3_2->S4_1', 'traverse S4_2->H1_S']
NIGHT_SOLUTION = ['traverse S4_1->S3_2', 'traverse S3_1->S2_2', 'traverse S2_1->S1_1',
                  'reveal F_S3', 'star Star_S']


def by_id(rows, key):
    return {row[key]: row for row in rows}


class ZoneSNightTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.text = GEN.LEVEL_PATH.read_text()
        cls.raw = json.loads(cls.text)
        cls.yard = by_id(cls.raw['rooms'], 'roomId')['Room_S1']
        cls.figures = by_id(cls.raw['figures'], 'id')

    def test_layout(self):
        self.assertEqual(GEN.self_check(self.raw), [])
        C.check_keys(self.text)
        C.check(self.raw)
        self.assertEqual(json.loads(json.dumps(GEN.build())), self.raw)
        self.assertEqual([s['id'] for s in self.raw['nightStars'] if s['zone'] == 'S'], [STAR])

        f = self.figures[BRIDGE]
        self.assertEqual((f['shape'], f['time'], f['width']), ('Bridge', 'night', 1.6))
        eye, a, b = (C.v3(f[k]) for k in ('eye', 'from', 'to'))
        for p in (eye, a, b, C.v3(f['lookAt'])):
            self.assertIs(C.room_containing(self.raw['rooms'], p), self.yard)
        horizontal = np.linalg.norm((b - a)[[0, 2]])
        self.assertLessEqual(math.degrees(math.atan2(b[1] - a[1], horizontal)), 42)
        local_eye = eye - C.v3(self.yard['position'])
        trigger_min, _ = C.door_trigger_zone(self.yard, self.yard['doors'][0])
        self.assertGreater(trigger_min[2] - local_eye[2], C.DEFAULT_POS)

    def test_star_solution_and_required_reveal(self):
        lv = Level(self.raw, zone_scope=dict(zone='S', time='Night', goal_stars=[STAR]))
        base = lv.initial()._replace(latched=LOCKS, revealed=DAY_FIGURES)
        start = lv.ch5.arrive(base, 'Socket_S4_2')
        self.assertEqual((start.room, start.time, start.latched), ('Room_S4', 'Night', LOCKS))
        lv.start = start.room
        lv.initial = lambda *_: start
        result = analyze(lv)
        self.assertEqual(result['solutions'], [NIGHT_SOLUTION])
        self.assertEqual(result['dead_state_count'], 0)
        self.assertFalse(analyze(lv, forbid=f'reveal:{BRIDGE}')['solvable'])

    def test_day_graph_and_forbids_match_the_base(self):
        base = copy.deepcopy(self.raw)
        base_yard = by_id(base['rooms'], 'roomId')['Room_S1']
        base_yard['fixtures'] = [f for f in base_yard['fixtures'] if f['id'] != LEDGE]
        base['figures'] = [f for f in base['figures'] if f['id'] != BRIDGE]
        base['nightStars'] = [s for s in base['nightStars'] if s['id'] != STAR]
        before, after = (Level(raw, zone_scope=DAY_SCOPE) for raw in (base, self.raw))
        for from_spawn in (False, True):
            with self.subTest(from_spawn=from_spawn):
                if from_spawn:
                    for lv in (before, after):
                        spawn = C.v3(lv.raw['playerSpawn']['position'])
                        start = lv.initial()._replace(room='Room_S1', discovered=frozenset())
                        start = lv.ch5.enter(lv.ch5.locate(start, start.room, spawn))
                        lv.start = start.room
                        lv.initial = lambda *_, state=start: state
                self.assertEqual(explore(before), explore(after))
                prefix = ['reveal F_S1', 'traverse S1_1->S2_1'] if from_spawn else []
                result = analyze(after)
                self.assertEqual(result['solutions'], [prefix + DAY_SOLUTION])
                self.assertEqual(result['dead_state_count'], 0)
                for forbid, solvable in (('reveal:F_S1', not from_spawn), ('reveal:F_S2', False)):
                    self.assertEqual(analyze(before, forbid=forbid)['solvable'], solvable)
                    self.assertEqual(analyze(after, forbid=forbid)['solvable'], solvable)
                self.assertEqual(analyze(after, forbid=f'reveal:{BRIDGE}'), result)
                self.assertEqual(analyze(after, forbid=f'star:{STAR}'), result)

        day = after.initial()
        for revealed in (day.revealed, day.revealed | {BRIDGE}):
            graph, reach = after.ch5.reachable(day._replace(revealed=revealed))
            ledge = set(after.ch5.platform_patches(graph[0], LEDGE))
            self.assertTrue(ledge)
            self.assertTrue(ledge.isdisjoint(reach))
        self.assertGreater(min(graph[0].nodes[i][1] for p in ledge for i in graph[0].patch_nodes[p]), JUMP_UP)

    def test_fragments_and_day_sightlines(self):
        day, night = (self.figures[f] for f in ('F_S1', BRIDGE))
        eyes = C.v3(day['eye']), C.v3(night['eye'])
        self.assertGreater(np.linalg.norm(eyes[0] - eyes[1]), 2)
        views = [C.v3(f['lookAt']) - e for f, e in zip((day, night), eyes)]
        self.assertLess(np.dot(*views) / np.prod([np.linalg.norm(v) for v in views]), 0)

        # Frame strokes use the inward paint plane and DoorBar from AnamorphGameplayBuilder.
        origin = C.v3(self.yard['position'])
        door = self.yard['doors'][0]
        width = C.door_dims(door)[0]
        right, up = np.array([1., 0., 0.]), np.array([0., 1., 0.])
        bar, half = 0.28, width / 2
        sill = origin + C.opening_center(self.yard, door) - up * half
        sill -= C.outward_normal(door) * (self.yard['wallThickness'] / 2 + .01)
        frame = [(sill - right * (half + bar), up * (width + bar), right * bar),
                 (sill + right * half, up * (width + bar), right * bar),
                 (sill - right * half + up * width, right * width, up * bar),
                 (sill - right * (half + bar), right * (width + 2 * bar), up * (bar * .4))]
        fixtures = self.yard['fixtures']
        boxes = boxes_of(self.yard, fixtures)
        ledge = next(f for f in fixtures if f['id'] == LEDGE)
        center = origin + C.v3(ledge['center'])
        half_size = C.v3(ledge['size']) / 2
        sightlines = [f for f in self.figures.values() if C.figure_time(f) == 'day']
        origins = np.array([C.v3(f['eye']) for f in sightlines])
        targets = np.array([C.v3(f['lookAt']) for f in sightlines])
        self.assertTrue(np.all(cast(origins, targets - origins, [(center - half_size, center + half_size)]) > 1))
        day_paint = paint(eyes[0], frame, boxes)
        self.assertGreater(len(day_paint), 0)
        np.testing.assert_array_equal(day_paint, paint(eyes[0], frame, boxes_of(
            self.yard, [f for f in fixtures if f['id'] != LEDGE])))

        a, b = (C.v3(night[k]) for k in ('from', 'to'))
        ramp = bridge_strokes(a, b, night['width'])
        night_paint = paint(eyes[1], ramp, boxes)
        self.assertGreater(len(night_paint), 0)
        self.assertGreater(coverage(eyes[1][None], ramp, night_paint)[0], .99)
        self.assertLess(night_paint[:, 2].max(), day_paint[:, 2].min())
        for eye, strokes, other_paint in ((eyes[0], frame, night_paint), (eyes[1], ramp, day_paint)):
            self.assertEqual(coverage(eye[None], strokes, other_paint)[0], 0)
        self.assertLess(coverage(eyes[0][None], ramp, night_paint)[0], COVER)
        # F_S2 is in S3. Its eye and both ends are behind a separate room shell.
        f2 = self.figures['F_S2']
        for k in ('eye', 'from', 'to'):
            self.assertEqual(C.room_containing(self.raw['rooms'], C.v3(f2[k]))['roomId'], 'Room_S3')

        # Same stand grid, exclusion ring and coverage threshold as Zone H.
        stand = stand_eyes(self.yard, boxes, [])
        dist = np.linalg.norm((stand - eyes[1])[:, [0, 2]], axis=1)
        off_ring = stand[dist > RING]
        cov = coverage(off_ring, ramp, night_paint)
        distances = np.linalg.norm(off_ring - eyes[1], axis=1)
        flags = distances[cov >= COVER]
        farthest = flags.max(initial=0)
        worst_far_coverage = cov[distances > 5].max(initial=0)
        report = (f'F_S3 alignment: {len(night_paint)} paint samples, {len(off_ring)} off-ring stand spots, '
                  f'{len(flags)} visual findings, farthest {farthest:.2f} m, '
                  f'worst coverage beyond 5 m {worst_far_coverage:.2%}')
        print(report)
        self.assertLessEqual(len(flags), 50, report)
        self.assertLessEqual(farthest, 4.0, report)
