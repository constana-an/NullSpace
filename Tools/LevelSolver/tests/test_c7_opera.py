"""Chapter 7 big level Level_C7_Opera (P2b, concept v0.2 §4.0 / §4.0.1 / §4.0.2).

Act 0 序曲 (goal moved to LCORR1 for these proofs: arriving there starts act 1): the generator is in sync, the act is
solvable (P1 tag 07 -> locker 07 -> ticket -> foyer gate -> stalls; P2 mezzanine red door -> box-level corridor), and
the --forbid proofs: tag 07, the ticket, the gate, the stalls (where the target red door is spotted) and CONNECT are each
necessary; the rope-sealed passage from the mezzanine to the box level is not a bypass.

Act 1 第一幕 (goal moved to WINGR for these proofs: arriving there through the work door starts the intermission):
solvable from the level start and from act 1's start (--act); P4 needs the baton, the podium rest, the gallery spot (on
the lintel) and the pit door; the work door needs the 「月」 page in its holder (2026-12-09 decision 1: P3 is mandatory);
P3 (goal: the Moon page in hand): the fire door never opens, box 03's red back door is seen only from box 02, the page is
reached only through box 03's side door into LCORRX and door 13, and CONNECT is needed for it. The pit lintel sensor
latches (decision 2): the door keeps its power when the spot turns away.

Intermission 幕间 (the level's goal, the fly stair behind door 406): solvable from its start and from the game start,
no dead ends; ROTATE (the cube), the programme, its rack, the painting's middle holder (only that row powers the hidden
door), both pages, both clips, the hatch 405 and the hidden door 112 are each necessary.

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
        self.assertEqual(['overture', 'act1', 'intermission', 'act2', 'finale'], [a['id'] for a in self.raw['acts']])
        self.assertEqual('Socket_LC1_R', self.raw['acts'][1]['startVia'])
        self.assertEqual('Socket_WR_W', self.raw['acts'][2]['startVia'])
        self.assertEqual(['MAIN'], [z['id'] for z in self.raw['zones']])
        cps = self.raw['zones'][0]['checkpoints']
        self.assertEqual([('cp_overture', 'Room_FOYER', 'overture'), ('cp_act1', 'Room_LCORR1', 'act1'),
                          ('cp_intermission', 'Room_WINGR', 'intermission'), ('cp_act2', 'Room_FLY', 'act2'),
                          ('cp_finale', 'Room_FOYER', 'finale')],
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
        cls.act1 = level(cls.raw, act='act1', goal_room='Room_WINGR')
        cls.main = analyze(cls.act1, max_solutions=1)

    def test_overture_and_act1_from_the_level_start(self):
        r = analyze(level(self.raw, goal_room='Room_WINGR'), max_solutions=1)
        self.assertTrue(r['solvable'])
        sol = r['solutions'][0]
        self.assertEqual(46, r['shortest_length'], sol)
        self.assertLess(sol.index('traverse MEZZ_R->LC1_R'), sol.index('place Baton in Podium'))
        self.assertEqual(['place Page_Moon in MoonHolder', 'traverse STAGE_E->WR_W'], sol[-2:])
        self.assertEqual(0, r['dead_state_count'])

    def test_act1_from_its_start_33_steps(self):
        r = self.main
        self.assertTrue(r['solvable'])
        self.assertEqual(33, r['shortest_length'])
        sol = r['solutions'][0]
        order = ['aim Spot_Gallery -> lintel', 'take Baton from UsherDesk', 'traverse STALLS_PIT->PIT_S',
                 'place Baton in Podium', 'take Page_Moon from Seat_13', 'traverse PIT_N->STAGE_S',
                 'place Page_Moon in MoonHolder', 'traverse STAGE_E->WR_W']
        for a, b in zip(order, order[1:]):
            self.assertLess(sol.index(a), sol.index(b), f'{a} before {b}: {sol}')
        self.assertEqual(0, r['dead_state_count'], 'no dead end in act 1 (red doors can always be re-linked)')

    def test_forbid_each_step_is_necessary(self):
        # P4, and P3's page in its holder (decision 1: the work door needs it)
        for spec in ('item:Baton', 'item:Podium', 'spot:Spot_Gallery', 'spot:Spot_Gallery:lintel', 'traverse:STALLS_PIT',
                     'traverse:US_T', 'item:Page_Moon', 'item:MoonHolder', 'connect'):
            self.assertFalse(analyze(self.act1, max_solutions=0, forbid=spec)['solvable'], spec)

    def test_work_door_powered_by_the_moon_page_only(self):
        L, m = self.act1, self.act1.ch7
        s = L.initial()
        self.assertNotIn('Socket_STAGE_E', L.powered(s))
        self.assertIn('Socket_STAGE_E', L.powered(put(L, s, 'Page_Moon', 'MoonHolder')))
        self.assertFalse(m.slots['MoonHolder'].lock, 'the page can be taken on (2026-12-09 decision 1)')
        holder = next(sl for r in self.raw['rooms'] for sl in r.get('itemSlots') or [] if sl['id'] == 'MoonHolder')
        self.assertEqual({'kind': 'score', 'code': 'moon'}, holder['accepts'])

    def test_pit_lintel_latches(self):
        # decision 2 (2026-12-09): once lit, the pit door keeps its power when the gallery spot turns away
        L, m = self.act1, self.act1.ch7
        s = L.initial()
        i = m.spot_ids.index('Spot_Gallery')
        lintel = m.spots['Spot_Gallery'].aim_ids.index('lintel')
        aims = list(s.aims)
        aims[i] = lintel
        lit = m.settle(s._replace(aims=tuple(aims)))
        self.assertIn('Sensor_Pit', lit.latched)
        self.assertIn('Socket_STALLS_PIT', L.powered(lit))
        aims[i] = 0
        away = m.settle(lit._replace(aims=tuple(aims)))
        self.assertIn('Socket_STALLS_PIT', L.powered(away), 'latched: still powered with the spot turned away')
        self.assertNotIn('Socket_STALLS_PIT', L.powered(s._replace(aims=tuple(aims))), 'never lit: no power')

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
        self.assertTrue(all(L.kind[s] == 'fixed' for s in ('Socket_LX_S', 'Socket_LX_13', 'Socket_L03_N')))
        self.assertEqual('stage', L.kind['Socket_LX_14'], 'only the prompt book links it (side quest N2)')
        self.assertIn('Socket_LX_14', L.initial().disabled)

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


class OperaIntermissionTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.raw = load()
        # goal moved to FLYST (behind door 406): crossing from there into the fly gallery starts act 2
        cls.inter = level(cls.raw, act='intermission', goal_room='Room_FLYST')
        cls.main = analyze(cls.inter, max_solutions=1)

    def test_intermission_from_its_start_29_steps(self):
        r = self.main
        self.assertTrue(r['solvable'])
        self.assertEqual(29, r['shortest_length'])
        sol = r['solutions'][0]
        for a, b in (('rotate CUBE X+', 'traverse CUBE_H->UND_C'), ('traverse CUBE_H->UND_C', 'take Page_Street from Shelf_U'),
                     ('take Programme from Rack_FOY', 'place Programme in Holder_2'),
                     ('place Programme in Holder_2', 'take Page_Door from Shelf_A')):
            self.assertLess(sol.index(a), sol.index(b), f'{a} before {b}: {sol}')
        self.assertEqual('traverse WL_W->FS_E', sol[-1])
        self.assertEqual(0, r['dead_state_count'], 'no dead end (the cube turns back; 501 drops into the pit)')

    def test_whole_level_from_the_overture(self):
        r = analyze(level(self.raw, goal_room='Room_FLYST'), max_solutions=1)
        self.assertTrue(r['solvable'])
        self.assertEqual(75, r['shortest_length'])
        self.assertEqual(0, r['dead_state_count'])

    def test_forbid_each_step_is_necessary(self):
        for spec in ('rotate', 'rotate:Room_CUBE:X', 'traverse:CUBE_H', 'item:Page_Street', 'item:Clip_Street',
                     'item:Programme', 'item:Rack_FOY', 'item:Holder_2', 'traverse:GR_P', 'item:Page_Door', 'item:Clip_Door'):
            self.assertFalse(analyze(self.inter, max_solutions=0, forbid=spec)['solvable'], spec)

    def test_only_the_matching_row_opens_the_hidden_door(self):
        L = self.inter
        s = L.initial()
        self.assertNotIn('Socket_GR_P', L.powered(s))
        for holder, opens in (('Holder_1', False), ('Holder_2', True), ('Holder_3', False)):
            self.assertEqual(opens, 'Socket_GR_P' in L.powered(put(L, s, 'Programme', holder)), holder)

    def test_fly_stair_door_needs_both_pages(self):
        L = self.inter
        s = L.initial()
        street = put(L, s, 'Page_Street', 'Clip_Street')
        both = put(L, street, 'Page_Door', 'Clip_Door')
        self.assertFalse({'Socket_WL_W', 'Socket_FS_E'} & L.powered(s))
        self.assertIn('Socket_WL_W', L.powered(street))
        self.assertNotIn('Socket_FS_E', L.powered(street), 'one page powers only one end')
        self.assertTrue({'Socket_WL_W', 'Socket_FS_E'} <= L.powered(both))

    def test_intermission_start_keeps_act_1_results(self):
        L, m = self.inter, self.inter.ch7
        s = L.initial()
        self.assertEqual('Room_WINGR', s.room)
        self.assertEqual('MoonHolder', s.items[m.item_ids.index('Page_Moon')])
        self.assertEqual('Podium', s.items[m.item_ids.index('Baton')])
        self.assertEqual('Rack_FOY', s.items[m.item_ids.index('Programme')])
        self.assertIn('Socket_STAGE_E', L.powered(s), 'the work door is pinned on')
        self.assertIn('Socket_STALLS_PIT', L.powered(s), 'the gallery spot on the pit lintel')

    def test_cube_is_the_only_rotatable_room(self):
        self.assertEqual(['Room_CUBE'], [r['roomId'] for r in self.raw['rooms'] if (r.get('rotation') or {}).get('allowedAxes')])


class OperaSidePage13Tests(unittest.TestCase):
    """Side quest N2 (C7_SideQuests_Plan): the 「13」 page on the cube's ceiling, its clip, and the painted door's third
    landing at corridor door 14. The main line never needs it."""
    @classmethod
    def setUpClass(cls):
        cls.raw = load()
        cls.inter = level(cls.raw, act='intermission', goal_room='Room_FLYST')

    def test_page_needs_the_cube_upside_down(self):
        L, m = self.inter, self.inter.ch7
        take = ('item-take', 'Page_13', 'Ceil_13')
        s = L.initial()._replace(room='Room_CUBE')
        offered = []
        for quarter in range(4):
            offered.append(take in [mv for mv, _ in L.moves(s)])
            s = next(ns for mv, ns in L.moves(s) if mv[0] == 'rotate' and mv[-1] in ('+', 1, 'X+'))
        self.assertFalse(offered[0], 'on entering: 7.7 m up')
        self.assertFalse(offered[1], 'the main line\'s quarter turn does not bring it down')
        self.assertTrue(offered[2], 'upside down: at the feet')
        self.assertEqual('Clip_13', m.item_spare[m.item_ids.index('Page_13')])

    def test_main_line_without_any_side_move(self):
        r = analyze(self.inter, max_solutions=1, forbid='side')
        self.assertTrue(r['solvable'])
        self.assertEqual(29, r['shortest_length'])

    def desk(self, act, second, third=None):
        """At the desk in `act`, the moon lit, 「月」 and these pages in the cue slots."""
        L = level(self.raw, act=act)
        s = L.initial()
        s = put(L, put(L, s, 'Page_Moon', 'CueSlot_1'), 'Gel_Moon', 'GelPort_13')
        home = {'Page_13': 'Clip_13', 'Page_Door': 'Clip_Door', 'Page_Street': 'Clip_Street'}
        for item, slot in home.items():
            s = put(L, s, item, slot)
        for item, slot in ((second, 'CueSlot_2'), (third, 'CueSlot_3')):
            if item:
                s = put(L, s, item, slot)
        aims = list(s.aims)
        aims[L.ch7.spot_ids.index('Spot_13')] = 3
        return L, L.ch7.settle(s._replace(aims=tuple(aims), room='Room_WINGR'))

    def go(self, L, s):
        return next((ns for mv, ns in L.moves(s) if mv[0] == 'cue-go'), None)

    def partner(self, L, s):
        return dict(s.links).get('Socket_STAGE_Paint') if not isinstance(s.links, dict) else s.links.get('Socket_STAGE_Paint')

    def test_thirteen_opens_door_14_and_the_way_back(self):
        for act in ('act2', 'finale'):
            L, s = self.desk(act, 'Page_13')
            s = self.go(L, s)
            self.assertIsNotNone(s, act)
            s = s._replace(room='Room_STAGE')
            there = [ns for mv, ns in L.moves(s) if mv == ('traverse', 'Socket_STAGE_Paint', 'Socket_LX_14')]
            self.assertEqual(1, len(there), act)
            self.assertEqual('Room_LCORRX', there[0].room)
            rooms = {ns.room for mv, ns in L.moves(there[0]) if mv[0] == 'traverse'}
            self.assertLessEqual({'Room_STAGE', 'Room_LOGE13'}, rooms, 'back through 14, or on into box 13')

    def test_the_later_slot_wins_and_the_finale_still_reaches_the_street(self):
        L, s = self.desk('finale', 'Page_13', 'Page_Street')
        s = self.go(L, s)._replace(room='Room_STAGE')
        moves = [mv for mv, _ in L.moves(s)]
        self.assertNotIn(('traverse', 'Socket_STAGE_Paint', 'Socket_LX_14'), moves)
        L, s = self.desk('finale', 'Page_Street', 'Page_Curtain')
        s = self.go(L, s)._replace(room='Room_STAGE')
        self.assertIn(('traverse', 'Socket_STAGE_Paint', 'Socket_STREET_S'), [mv for mv, _ in L.moves(s)])


class OperaSideTag13Tests(OperaSidePage13Tests):
    """Side quest N1: box 13's case opens with the 「13」 cue only; the tag reaches the cloakroom within act 2 and opens the
    compartment that holds ticket 13."""
    test_page_needs_the_cube_upside_down = test_main_line_without_any_side_move = None
    test_thirteen_opens_door_14_and_the_way_back = test_the_later_slot_wins_and_the_finale_still_reaches_the_street = None

    def step(self, L, s, move):
        found = [ns for mv, ns in L.moves(s) if mv == move]
        self.assertEqual(1, len(found), move)
        return found[0]

    def test_case_is_shut_in_act_1(self):
        L = level(self.raw, act='act1')
        s = L.initial()._replace(room='Room_LOGE13')
        self.assertNotIn(('item-take', 'Tag_13', 'Case_13'), [mv for mv, _ in L.moves(s)])

    def test_tag_to_ticket_on_foot_within_act_2(self):
        L, s = self.desk('act2', 'Page_13')
        s = self.step(L, self.go(L, s)._replace(room='Room_LOGE13'), ('item-take', 'Tag_13', 'Case_13'))
        for room in ('LCORRX', 'STAGE', 'PIT', 'STALLS', 'FOYER', 'WCORR', 'CLOAK'):
            s = next(ns for mv, ns in L.moves(s) if mv[0] == 'traverse' and ns.room == 'Room_' + room)
        ticket = ('item-take', 'Ticket_13', 'Locker13_Niche')
        self.assertNotIn(ticket, [mv for mv, _ in L.moves(s)])
        self.step(L, self.step(L, s, ('item-place', 'Tag_13', 'Locker_13')), ticket)


    def test_compartment_is_the_rows_last_cell(self):
        """User 2026-12-20 「挪进去」: 13 is the north row's cell after 12 (same ledge, line and pitch), its door covers its
        niche like 07's until tag 13 hangs on its holder, and nothing of it is left on the west wall."""
        cloak = next(r for r in self.raw['rooms'] if r['roomId'] == 'Room_CLOAK')
        at = {s['id']: s['position'] for s in cloak['itemSlots']}
        pitch = at['Locker_12']['x'] - at['Locker_11']['x']
        for k in ('y', 'z'):
            self.assertAlmostEqual(at['Locker_12'][k], at['Locker_13'][k], 4, k)
        self.assertAlmostEqual(at['Locker_12']['x'] + pitch, at['Locker_13']['x'], 4)
        self.assertAlmostEqual(at['Locker_13']['x'], at['Locker13_Niche']['x'], 4)
        hx = cloak['size']['x'] / 2
        self.assertLess(at['Locker_13']['x'] + pitch / 2, hx, 'inside the room')
        doors = {p['id']: p for p in cloak['platforms']}
        for k in ('y', 'z'):
            self.assertAlmostEqual(doors['Locker07_Door']['center'][k], doors['Locker13_Door']['center'][k], 4)
        self.assertEqual(doors['Locker07_Door']['size'], doors['Locker13_Door']['size'])
        for f in cloak['fixtures']:
            if f['id'].startswith('Locker13_'):
                self.assertGreater(f['center']['z'] - f['size']['z'] / 2, 1.9, f['id'] + ' is in the row, not on the west wall')
        L = level(self.raw, act='act2')
        m = L.ch7
        s = L.initial()
        niche = m.slots['Locker13_Niche']
        self.assertTrue(m.covered(s, niche), 'the door closes the niche')
        self.assertFalse(m.covered(put(L, s, 'Tag_13', 'Locker_13'), niche), 'tag 13 on its holder: the door is up')


class OperaSideSeat13Tests(unittest.TestCase):
    """Side quest N3: ticket 13's clip at seat 13 and the tray by the foyer door, both within reach in act 2 and after."""
    def test_clip_and_tray(self):
        raw = load()
        for act in ('act2', 'finale'):
            L = level(raw, act=act)
            m = L.ch7
            s = put(L, L.initial(), 'Ticket_13', 'Tray_13')._replace(room='Room_STALLS')
            s = next(ns for mv, ns in L.moves(s) if mv == ('item-take', 'Ticket_13', 'Tray_13'))
            placed = [ns for mv, ns in L.moves(s) if mv == ('item-place', 'Ticket_13', 'Seat13_Clip')]
            self.assertEqual(1, len(placed), act)
            self.assertIn(('item-take', 'Ticket_13', 'Seat13_Clip'), [mv for mv, _ in L.moves(placed[0])], 'never locked in')
            self.assertEqual('Tray_13', m.item_spare[m.item_ids.index('Ticket_13')])


if __name__ == '__main__':
    unittest.main()
