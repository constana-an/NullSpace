"""check_ch7.py (wired into check_level_json.py): the chapter 7 sandboxes pass, and the C# FormatException rules of
LevelLayoutCh7Carry / Ch7Cue / Ch7Spot / the act table (§5) / LevelJsonKeys fail with the same messages."""
import copy
import json
import os
import sys
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
SOLVER = os.path.dirname(HERE)
ROOT = os.path.dirname(os.path.dirname(SOLVER))
sys.path.insert(0, SOLVER)

import check_ch7  # noqa: E402
import check_level_json  # noqa: E402

LEVELS = os.path.join(ROOT, 'Assets', '_Project', 'Data', 'Levels')
SANDBOXES = ('Sandbox_Opera_Carry_01', 'Sandbox_Opera_Slice_01', 'Sandbox_Opera_Acts_01', 'Sandbox_Opera_Sides_01')


def text(name):
    with open(os.path.join(LEVELS, name + '.json')) as f:
        return f.read()


def room(level, rid):
    return next(r for r in level['rooms'] if r['roomId'] == rid)


class Ch7CheckTests(unittest.TestCase):
    def setUp(self):
        self.slice = json.loads(text('Sandbox_Opera_Slice_01'))
        self.carry = json.loads(text('Sandbox_Opera_Carry_01'))
        self.acts = json.loads(text('Sandbox_Opera_Acts_01'))

    def expect(self, level, message):
        with self.assertRaises(check_ch7.Ch7Error) as ctx:
            check_ch7.check(level)
        self.assertEqual(message, str(ctx.exception))

    def test_sandboxes_pass(self):
        for name in SANDBOXES:
            t = text(name)
            check_ch7.check_keys(t)
            check_ch7.check(json.loads(t))
            self.assertTrue(check_ch7.has_ch7_data(json.loads(t)), name)
        # the whole checker too (Carry's rooms share a wall: check_level_json's extra no-overlap rule, not a C# rule)
        for name in ('Sandbox_Opera_Slice_01', 'Sandbox_Opera_Acts_01'):
            t = text(name)
            check_level_json.check(json.loads(t), t)

    def test_unknown_item_kind(self):
        room(self.carry, 'Room_A')['items'][0]['kind'] = 'hat'
        self.expect(self.carry, "Level 'Sandbox_Opera_Carry_01' room 'Room_A' item 'Tag_03': kind 'hat' must be one of "
                                "tag, programme, score, prop, ticket, gel, baton.")

    def test_slot_does_not_take_its_item(self):
        room(self.carry, 'Room_A')['items'][0]['slot'] = 'Locker_01'
        self.expect(self.carry, "Level 'Sandbox_Opera_Carry_01' room 'Room_A' item 'Tag_03': slot 'Locker_01' does not "
                                "take it (tag 01).")

    def test_slot_overlaps_fixture(self):
        room(self.carry, 'Room_A')['itemSlots'][1]['position']['y'] = 1.0
        self.expect(self.carry, "Level 'Sandbox_Opera_Carry_01' room 'Room_A' item slot 'Locker_01': overlaps fixture 'LOCKERS'.")

    def test_slot_powers_unknown_socket(self):
        room(self.carry, 'Room_A')['itemSlots'][3]['powers'] = ['Socket_Nope']
        self.expect(self.carry, "Level 'Sandbox_Opera_Carry_01' room 'Room_A' item slot 'Locker_03': powers socket "
                                "'Socket_Nope', which is not a door of this level.")

    def test_cue_slot_cannot_lock(self):
        room(self.slice, 'Room_WINGR')['itemSlots'][0]['lock'] = True
        self.expect(self.slice, "Level 'Sandbox_Opera_Slice_01' cueDesk slot 'CueSlot_1': a cue slot cannot lock.")

    def test_effect_needs_exactly_one_kind(self):
        self.slice['cues'][0]['effects'][0]['reveal'] = 'Socket_STAGE_Paint'
        self.expect(self.slice, "Level 'Sandbox_Opera_Slice_01' cue 'moon' effect #0: needs exactly one of platform, "
                                "enable, disable, connect, seal, reveal, conceal.")

    def test_connect_needs_stage_sockets(self):
        self.slice['cues'][1]['effects'][0]['connect'] = ['Socket_STAGE_Paint', 'Socket_STAGE_R']
        self.expect(self.slice, "Level 'Sandbox_Opera_Slice_01' cue 'door' effect #0: socket 'Socket_STAGE_R' is not a "
                                "Stage door (kind 'Stage').")

    def test_requires_revealed_on_a_plain_door(self):
        self.slice['cues'][1]['requires'][0]['revealed'] = 'Socket_STAGE_W'
        self.expect(self.slice, "Level 'Sandbox_Opera_Slice_01' cue 'door' requires #0: socket 'Socket_STAGE_W' must set "
                                "\"concealed\": true to be required revealed.")

    def test_platform_stop_out_of_range(self):
        self.slice['cues'][0]['effects'][0]['stop'] = 2
        self.expect(self.slice, "Level 'Sandbox_Opera_Slice_01' cue 'moon' effect #0: stop 2 (platform 'Fly_MoonL' has 2).")

    def test_gel_slot_must_take_gel(self):
        room(self.slice, 'Room_LOGE13')['followSpots'][0]['gelSlot'] = 'Seat_13'
        self.expect(self.slice, "Level 'Sandbox_Opera_Slice_01' room 'Room_LOGE13' follow spot 'Spot_13': gelSlot "
                                "'Seat_13' must accept kind 'gel'.")

    def test_spot_pitch_range(self):
        room(self.slice, 'Room_LOGE13')['followSpots'][0]['aims'][2]['pitch'] = -95
        self.expect(self.slice, "Level 'Sandbox_Opera_Slice_01' room 'Room_LOGE13' follow spot 'Spot_13': aim 'floor' "
                                "pitch must be within [-89, 89] degrees.")

    def test_spot_body_overlaps_slot(self):
        room(self.slice, 'Room_LOGE13')['followSpots'][0]['position']['y'] = 1.6
        self.expect(self.slice, "Level 'Sandbox_Opera_Slice_01' room 'Room_LOGE13' follow spot 'Spot_13': its body "
                                "overlaps item slot 'GelPort_13'.")

    def test_stage_connects_only_to_stage(self):
        self.slice['connections'].append({'a': 'Socket_FOY_Main', 'b': 'Socket_WR_E'})
        self.slice['connections'][2] = {'a': 'Socket_STAGE_W', 'b': 'Socket_STAGE_R'}
        self.expect(self.slice, "Level 'Sandbox_Opera_Slice_01': Connection 'Socket_FOY_Main' <-> 'Socket_WR_E': "
                                "Stage sockets can only connect to Stage sockets.")

    def test_sensor_colour(self):
        room(self.slice, 'Room_STAGE')['fixtures'][0]['color'] = 'red'
        self.expect(self.slice, "Level 'Sandbox_Opera_Slice_01': Sensor fixture 'Sensor_Moon' in room 'Room_STAGE' has "
                                "color 'red' (amber | moonblue, or none).")

    def test_act_spot_unknown_aim_and_item_clash(self):
        bad = copy.deepcopy(self.acts)
        bad['acts'][1]['spots'][0]['aim'] = 'down'
        self.expect(bad, "Level 'Sandbox_Opera_Acts_01': Act 'two': spot 'Spot_A' names unknown aim 'down'.")
        bad = copy.deepcopy(self.acts)
        bad['acts'][1]['items'][0]['slot'] = 'CueSlot_1'
        self.expect(bad, "Level 'Sandbox_Opera_Acts_01': Act 'two': item 'Gel_Amber': slot 'CueSlot_1' does not take "
                         "it (kind score).")
        bad = copy.deepcopy(self.acts)
        room(bad, 'Room_A')['items'].append({'id': 'Gel_Blue', 'kind': 'gel', 'code': 'moonblue', 'slot': 'Shelf_2'})
        self.expect(bad, "Level 'Sandbox_Opera_Acts_01': Act 'two': item 'Gel_Amber' starts in slot 'Shelf_2', which "
                         "item 'Gel_Blue' also starts in this act.")

    def test_kept_side_items(self):
        """C7_SideQuests_Plan Q0: keep / spare, same text as LevelLayout.ValidateCarry / ValidateActStage."""
        sides = json.loads(text('Sandbox_Opera_Sides_01'))
        tag = lambda lv: next(i for i in room(lv, 'Room_A')['items'] if i['id'] == 'Tag_13')
        bad = copy.deepcopy(sides)
        tag(bad)['keep'] = False
        self.expect(bad, "Level 'Sandbox_Opera_Sides_01' room 'Room_A' item 'Tag_13': 'spare' needs \"keep\": true.")
        bad = copy.deepcopy(sides)
        tag(bad)['spare'] = 'Clip_X'
        self.expect(bad, "Level 'Sandbox_Opera_Sides_01' room 'Room_A' item 'Tag_13': spare 'Clip_X' is not an item slot "
                         "of this level.")
        bad = copy.deepcopy(sides)
        tag(bad)['spare'] = 'Shelf_1'
        self.expect(bad, "Level 'Sandbox_Opera_Sides_01' room 'Room_A' item 'Tag_13': spare 'Shelf_1' does not take it "
                         "(kind gel).")
        bad = copy.deepcopy(sides)
        bad['acts'][1]['items'].append({'id': 'Tag_13', 'slot': 'Clip_S'})
        self.expect(bad, "Level 'Sandbox_Opera_Sides_01': Act 'two': item 'Tag_13' keeps its place across acts "
                         "(\"keep\": true); an act cannot place it.")

    def test_keys(self):
        t = text('Sandbox_Opera_Slice_01').replace('"accepts": { "kind": "gel" }, "nameKey": "c7.slot.gelRack"',
                                                   '"accepts": { "kind": "gel", "colour": "x" }, "nameKey": "c7.slot.gelRack"', 1)
        with self.assertRaises(check_ch7.Ch7Error) as ctx:
            check_ch7.check_keys(t)
        self.assertEqual("Level 'Sandbox_Opera_Slice_01': room 'Room_LOGE13' item slot 'GelRack_1' accepts has unknown "
                         "key 'colour' (allowed: kind, code).", str(ctx.exception))
        t = text('Sandbox_Opera_Slice_01').replace('"code": "moon", "nameKey"', '"code": "moon", "code": "moon", "nameKey"', 1)
        with self.assertRaises(check_ch7.Ch7Error) as ctx:
            check_ch7.check_keys(t)
        self.assertIn("has duplicate key 'code'", str(ctx.exception))

    def test_cue_reveal_exempts_the_figure_rule(self):
        # a concealed door no cue reveals needs an anamorph figure (check_ch5, LevelLayoutCh5)
        self.slice['cues'][0]['effects'] = self.slice['cues'][0]['effects'][:2]
        self.slice['cues'][1]['requires'] = self.slice['cues'][1]['requires'][1:]
        t = json.dumps(self.slice)
        with self.assertRaises(check_level_json.Err) as ctx:
            check_level_json.check(self.slice, t)
        self.assertIn("concealed socket 'Socket_STAGE_Paint' (room 'Room_STAGE') has no door figure", str(ctx.exception))


if __name__ == '__main__':
    unittest.main()
