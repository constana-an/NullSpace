"""Chapter 7 big level Level_C7_Opera (P2b, concept v0.2 §4.0 / §4.0.1 / §4.0.2).

Act 0 序曲 (goal moved to LCORR1 for these proofs: arriving there starts act 1): the generator is in sync, the act is
solvable (P1 tag 07 -> locker 07 -> ticket -> foyer gate -> stalls; P2 mezzanine red door -> box-level corridor), and
the --forbid proofs: tag 07, the ticket, the gate, the stalls (where the target red door is spotted) and CONNECT are each
necessary; the rope-sealed passage from the mezzanine to the box level is not a bypass.

Act 1 第一幕 (the level's goal, the forestage): solvable from the level start and from act 1's start (--act); P4 needs
the baton, the podium rest, the gallery spot (on the lintel) and the pit door; P3 (goal: the Moon page in hand): the
fire door never opens, box 03's red back door is seen only from box 02, the page is reached only through box 03's side
door into LCORRX and door 13, and CONNECT is needed for it.

One visibility cache for the whole module: gaze (about 100 s for the stalls, foyer, gallery and boxes) is the slow part;
the explorations themselves take seconds."""
import copy
import json
import os
import subprocess
import sys
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
SOLVER = os.path.dirname(HERE)
ROOT = os.path.dirname(os.path.dirname(SOLVER))
sys.path.insert(0, SOLVER)

from solve import Level, analyze  # noqa: E402

PATH = os.path.join(ROOT, 'Assets', '_Project', 'Data', 'Levels', 'Level_C7_Opera.json')
ACT0_ROOMS = ('Room_FOYER', 'Room_MEZZ', 'Room_WCORR', 'Room_CLOAK', 'Room_STALLS')
CACHE = {}


def load():
    with open(PATH) as f:
        return json.load(f)


def level(raw, act=None, goal_room=None):
    """A Level sharing the module's gaze cache (same geometry). goal_room replaces the level's goal (whole room)."""
    raw = copy.deepcopy(raw)
    if goal_room:
        room = next(r for r in raw['rooms'] if r['roomId'] == goal_room)
        raw['goal'] = {'roomId': goal_room, 'center': {'x': 0, 'y': 0, 'z': 0}, 'size': room['size']}
    L = Level(raw)
    L.visibility_cache = CACHE
    if act:
        L.ch7.set_start_act(act)
    return L


def put(level_, state, item, slot):
    items = list(state.items)
    items[level_.ch7.item_ids.index(item)] = slot
    return state._replace(items=tuple(items))


def page_goal(level_):
    """P3's goal: the Moon page in hand."""
    i = level_.ch7.item_ids.index('Page_Moon')
    level_.is_goal = lambda s: s.items[i] == 'hand'
    return level_


class OperaAct0Tests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.raw = load()
        cls.level = level(cls.raw, goal_room='Room_LCORR1')
        cls.main = analyze(cls.level, max_solutions=1)

    def test_generator_in_sync(self):
        r = subprocess.run([sys.executable, os.path.join(SOLVER, 'gen_c7_opera.py'), '--check'], capture_output=True, text=True)
        self.assertEqual(0, r.returncode, r.stdout + r.stderr)

    def test_main_solution_13_steps(self):
        r = self.main
        self.assertTrue(r['solvable'])
        self.assertEqual(13, r['shortest_length'])
        sol = r['solutions'][0]
        order = ['take Tag_07 from Counter_C', 'place Tag_07 in Locker_07', 'take Ticket_07 from Locker07_Niche',
                 'place Ticket_07 in Gate_Foyer', 'traverse FOY_N->STALLS_S', 'connect MEZZ_R LC1_R',
                 'traverse MEZZ_R->LC1_R']
        for a, b in zip(order, order[1:]):
            self.assertLess(sol.index(a), sol.index(b), f'{a} before {b}: {sol}')
        self.assertEqual('traverse MEZZ_R->LC1_R', sol[-1])

    def test_forbid_each_step_is_necessary(self):
        for spec in ('item:Tag_07', 'item:Ticket_07', 'item:Locker_07', 'item:Gate_Foyer', 'traverse:FOY_N', 'connect'):
            self.assertFalse(analyze(self.level, max_solutions=0, forbid=spec)['solvable'], spec)

    def test_ticket_hidden_until_tag_07_is_on_its_holder(self):
        L, m = self.level, self.level.ch7
        s = L.initial()
        niche = m.slots['Locker07_Niche']
        self.assertTrue(m.covering)
        self.assertTrue(m.covered(s, niche), 'the locker door closes the niche')
        self.assertFalse(m.covered(put(L, s, 'Tag_07', 'Locker_07'), niche), 'tag 07 on its holder: the door is up')
        self.assertTrue(m.slots['Locker_07'].lock, 'the holder keeps the tag (2026-12-09)')
        self.assertFalse(m.covered(s, m.slots['Locker_07']), 'the tag holders are in front of the door, never covered')

    def test_stalls_door_needs_the_gate_and_latches(self):
        L = self.level
        s = L.initial()
        self.assertNotIn('Socket_FOY_N', L.powered(s))
        gate = put(L, s, 'Ticket_07', 'Gate_Foyer')
        self.assertIn('Socket_FOY_N', L.powered(gate))
        self.assertTrue(L.ch7.slots['Gate_Foyer'].lock, 'the gate keeps the ticket (latched)')

    def test_target_red_door_is_spotted_only_from_the_stalls(self):
        L = self.level
        s = L.initial()
        for rid in ACT0_ROOMS:
            seen = L.visible(rid, s.poses)
            if rid == 'Room_STALLS':
                self.assertIn('Socket_LC1_R', seen)
            else:
                self.assertNotIn('Socket_LC1_R', seen, rid)

    def test_rope_sealed_passage_is_not_a_bypass(self):
        # in the level as built the sealed doorway never opens in the overture
        r = analyze(self.level, max_solutions=0, forbid='connect')
        self.assertFalse(r['solvable'])
        # control: with the rope gone (both ends enabled) the box level is reached without CONNECT, through the stairs
        raw = copy.deepcopy(self.raw)
        for room in raw['rooms']:
            for d in room.get('doors') or []:
                if d['socketId'] in ('Socket_MEZZ_NW', 'Socket_LC1_S'):
                    d.pop('enabled', None)
        open_level = level(raw, goal_room='Room_LCORR1')
        self.assertTrue(analyze(open_level, max_solutions=0, forbid='connect')['solvable'])

    def test_acts_zone_and_checkpoints(self):
        self.assertEqual(['overture', 'act1'], [a['id'] for a in self.raw['acts']])
        self.assertEqual('Socket_LC1_R', self.raw['acts'][1]['startVia'])
        self.assertEqual(['MAIN'], [z['id'] for z in self.raw['zones']])
        cps = self.raw['zones'][0]['checkpoints']
        self.assertEqual([('cp_overture', 'Room_FOYER', 'overture'), ('cp_act1', 'Room_LCORR1', 'act1')],
                         [(c['id'], c['roomId'], c['act']) for c in cps])

    def test_every_door_has_a_number_or_symbol_label(self):
        for room in self.raw['rooms']:
            for d in room.get('doors') or []:
                label = d.get('label') or ''
                self.assertTrue(label and all(c.isdigit() or c == '×' for c in label), (d['socketId'], label))


class OperaAct1Tests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.raw = load()
        cls.act1 = level(cls.raw, act='act1')
        cls.main = analyze(cls.act1, max_solutions=1)

    def test_whole_level_from_the_overture(self):
        r = analyze(level(self.raw), max_solutions=1)
        self.assertTrue(r['solvable'])
        sol = r['solutions'][0]
        self.assertEqual(26, r['shortest_length'], sol)
        self.assertLess(sol.index('traverse MEZZ_R->LC1_R'), sol.index('place Baton in Podium'))
        self.assertEqual('traverse PIT_N->STAGE_S', sol[-1])
        self.assertEqual(0, r['dead_state_count'])

    def test_act1_from_its_start_13_steps(self):
        r = self.main
        self.assertTrue(r['solvable'])
        self.assertEqual(13, r['shortest_length'])
        sol = r['solutions'][0]
        order = ['aim Spot_Gallery -> lintel', 'take Baton from UsherDesk', 'traverse STALLS_PIT->PIT_S',
                 'place Baton in Podium', 'traverse PIT_N->STAGE_S']
        for a, b in zip(order, order[1:]):
            self.assertLess(sol.index(a), sol.index(b), f'{a} before {b}: {sol}')
        self.assertEqual(0, r['dead_state_count'], 'no dead end in act 1 (red doors can always be re-linked)')

    def test_forbid_p4_each_step_is_necessary(self):
        for spec in ('item:Baton', 'item:Podium', 'spot:Spot_Gallery', 'spot:Spot_Gallery:lintel', 'traverse:STALLS_PIT',
                     'traverse:US_T'):
            self.assertFalse(analyze(self.act1, max_solutions=0, forbid=spec)['solvable'], spec)

    def test_spot_13_cannot_light_the_pit_lintel(self):
        L, m = self.act1, self.act1.ch7
        s = L.initial()
        i = m.spot_ids.index('Spot_13')
        for a in range(len(m.spots['Spot_13'].dirs)):
            aims = list(s.aims)
            aims[i] = a
            self.assertNotIn('Socket_STALLS_PIT', L.powered(s._replace(aims=tuple(aims))), m.spots['Spot_13'].aim_ids[a])

    def test_pit_lift_is_the_only_way_onto_the_stage(self):
        L, m = self.act1, self.act1.ch7
        pit = L.initial()._replace(room='Room_PIT')
        self.assertFalse(m.departable(pit, 'Socket_PIT_N'), 'lift down: door 108 is 3 m up')
        self.assertTrue(m.departable(pit, 'Socket_PIT_S'), 'the pit stair reaches door 107')
        self.assertTrue(m.departable(put(L, pit, 'Baton', 'Podium'), 'Socket_PIT_N'), 'lift up at the door sill')
        self.assertTrue(m.slots['Podium'].lock, 'the podium rest keeps the baton')

    def test_p3_page_reachable(self):
        r = analyze(page_goal(level(self.raw, act='act1')), max_solutions=1)
        self.assertTrue(r['solvable'])
        sol = r['solutions'][0]
        for step in ('traverse L03_N->LX_S', 'traverse LX_13->L13_S', 'take Page_Moon from Seat_13'):
            self.assertIn(step, sol)
        self.assertTrue(any(s.startswith('connect') and 'L03_B' in s for s in sol), sol)

    def test_p3_forbids(self):
        # the page only through box 03's side door into LCORRX and door 13; box 03 only by CONNECT; box 03's back door
        # is seen only from box 02 (forbid entering box 02 = never discovered)
        for spec in ('traverse:L03_N', 'traverse:LX_13', 'connect', 'connect:L03_B', 'traverse:L02_B'):
            self.assertFalse(analyze(page_goal(level(self.raw, act='act1')), max_solutions=0, forbid=spec)['solvable'], spec)

    def test_fire_door_never_opens_and_box_13_has_one_way_in(self):
        L = self.act1
        self.assertEqual('fixed', L.kind['Socket_LC1_N'])
        self.assertFalse(any('Socket_LC1_N' in e for e in L.initial().links), 'the fire door is never linked')
        for act in self.raw['acts']:
            self.assertFalse(any('Socket_LC1_N' in (c['a'], c['b']) for c in act.get('connections') or []), act['id'])
        # box 13: its south door is Fixed to LCORRX's 13; its red door is sealed in acts 0-1; LCORRX's only other way
        # in is box 03's side door (Fixed)
        self.assertEqual('fixed', L.kind['Socket_L13_S'])
        self.assertIn('Socket_L13_R', L.initial().disabled)
        self.assertEqual({'Socket_LX_S', 'Socket_LX_13', 'Socket_LX_14'},
                         {s for s, d in L.doors.items() if d.room.rid == 'Room_LCORRX'})
        self.assertTrue(all(L.kind[s] == 'fixed' for s in ('Socket_LX_S', 'Socket_LX_13', 'Socket_LX_14', 'Socket_L03_N')))

    def test_box_03_back_door_seen_only_from_box_02(self):
        L = self.act1
        s = L.initial()
        seen_from = [rid for rid in L.rooms if 'Socket_L03_B' in L.visible(rid, s.poses)]
        self.assertIn('Room_LOGE02', seen_from)
        self.assertNotIn('Room_STALLS', seen_from)
        self.assertNotIn('Room_LCORR1', seen_from)

    def test_fly_red_door_seen_only_from_box_13(self):
        L = self.act1
        s = L.initial()
        self.assertEqual(['Room_LOGE13'], [rid for rid in L.rooms if 'Socket_FLY_R' in L.visible(rid, s.poses)])


if __name__ == '__main__':
    unittest.main()
