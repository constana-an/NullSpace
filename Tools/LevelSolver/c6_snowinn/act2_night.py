#!/usr/bin/env python3
"""Chapter 6 · Act 2 (night) solver DRAFT — `Documentation/GDD/c6/zones/Act2_Night_v0.1.md` §6.

Act 2 starts from the act-1 exit state (doc §0.2): Box_1 on Plate_LANE, Pool_B frozen at its full level, the player in
Room_UP. Rooms are in-memory dicts (no JSON in Assets). Act-1 rooms are imported from `act1_dusk.py` (which also installs
the local solver patches for standing doors on ice, Issues #70 / #71) and changed only the way the night table says.

Variants (the solver cannot mix ch2 boxes with chapter-6 water / footprints / shoji / snow, nor model a frozen pool —
doc §6):

  * box   — main line: LANE -> flip room (ROTATE, wall ice becomes floor) -> courtyard lane -> stand-door front ->
            bath-entrance slot (powers the act exit). Pool approximated (the frozen B is a block, gallery level with
            the deck: Issue #72).
            The courtyard ice loop (front <-> COURT_W) is met during the search and counted (Issue #75 patch below).
  * pond  — night pond, chapter-6 model: from the gallery across the frozen B (a block at the ice level) to POND_E.
  * shoji — side quest 「无门之间」 puzzle 1 (lantern -> outline -> CONNECT), zone A2S7 on its own.
  * snow  — side quest 「屋根裏」 puzzles 1 + 3 (snow -> bucket -> platform; dump to lower it), zone A2S4 on its own.

  /opt/miniconda3/bin/python3 Tools/LevelSolver/c6_snowinn/act2_night.py
  /opt/miniconda3/bin/python3 Tools/LevelSolver/c6_snowinn/act2_night.py --only box
  /opt/miniconda3/bin/python3 Tools/LevelSolver/c6_snowinn/act2_night.py --dump /tmp/act2
"""
import argparse
import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
sys.path.insert(0, str(HERE))

import act1_dusk as a1  # noqa: E402  (installs the act-1 local solver patches)
import solve  # noqa: E402

V, block, ice, spot = a1.V, a1.block, a1.ice, a1.spot

# Solver gap (Issue #75): ch6_slide raises on an ice-slide cycle. The courtyard loop is a designed cycle (doc §7.2).
# Local patch: a push / pass that ends in a cycle is recorded in LOOPS and refused as 'IceLoop' (the box would circle
# forever; the draft cannot model "on loop L, leaves when a loop door is re-linked"). So the box line below proves the
# routes that do not park the box in the loop; the loop route is argued in doc §3.2 and needs the #75 fix to be proved.
import ch2_model  # noqa: E402

LOOPS = []
_orig_attempt = ch2_model.Ch2Model.attempt


def _attempt(self, state, move, forbid=lambda _: False):
    try:
        return _orig_attempt(self, state, move, forbid)
    except ValueError as e:
        if 'ice slide cycle' not in str(e):
            raise
        LOOPS.append((move, tuple(sorted(self.l.partners(state).items()))))
        return ch2_model.Outcome(state, 'IceLoop', [], str(e))


ch2_model.Ch2Model.attempt = _attempt


def clone(x):
    return json.loads(json.dumps(x))


def door(rooms, sid):
    for r in rooms:
        for d in r.get('doors', []):
            if d['socketId'] == sid:
                return d
    raise KeyError(sid)


# ---------------------------------------------------------------------------------------------------------------------
# Act-1 rooms at night (doc §2.1)
# ---------------------------------------------------------------------------------------------------------------------
UP = clone(a1.UP)  # 二层回廊: act-2 start
UP['doors'] = [
    {'socketId': 'Socket_UP_01', 'wall': 'South', 'offset': 0, 'kind': 'Fixed'},          # night: no plate (§0.2)
    {'socketId': 'Socket_UP_02', 'wall': 'North', 'offset': 0, 'kind': 'Fixed'},          # -> courtyard S half
    {'socketId': 'Socket_UP_03', 'wall': 'East', 'offset': 0, 'kind': 'Fixed', 'passes': 'PlayerOnly'},  # side ⑦
    {'socketId': 'Socket_UP_04', 'wall': 'West', 'offset': 0, 'kind': 'Fixed', 'passes': 'PlayerOnly'},  # side ④
]

LANE = clone(a1.LANE)  # 冰槽回廊: the box starts on the plate; the cargo hatch LANE_02 opens at night
LANE['doors'].append({'socketId': 'Socket_LANE_02', 'wall': 'East', 'offset': 0, 'kind': 'Fixed',
                      'passes': 'ObjectOnly'})
LANE['fixtures'][0]['plate']['powers'] = []  # night table: Plate_LANE powers nothing (§0.2)

POND_NIGHT = clone(a1.POND)  # 庭池 at night: A empty, B frozen flush at its full level (0.8), Float_B frozen at 0.7
for k in ('platforms', 'pools', 'poolValves'):
    POND_NIGHT.pop(k)
POND_NIGHT['fixtures'] += [
    block('IceB_POND', (5.5, 0.4, 2.5), (5, 0.8, 4)),          # the frozen B (approximation: a block; §6.4)
    block('FloatB_POND', (4.5, 1.15, 3.15), (2.6, 0.9, 2.5)),  # frozen in at its high stop, top 1.6
]
door([POND_NIGHT], 'Socket_POND_UP').pop('powered')
POND_NIGHT['doors'].append(  # 浴场门口 door over the frozen B (sealed by day: no partner in the act-1 table)
    {'socketId': 'Socket_POND_E', 'wall': 'East', 'offset': 2.5, 'elevation': 0.8, 'kind': 'Fixed'})

# ---------------------------------------------------------------------------------------------------------------------
# Act-2 rooms (doc §2)
# ---------------------------------------------------------------------------------------------------------------------
LANE_Z = -5.0   # courtyard S-half ice lane (room-local z)
TF_X = 4.0      # stand door on that lane, facing West (the front is entered moving east)
COURT = {  # 中庭: a 2.6 m snow wall splits it into S and N halves; no gap
    'roomId': 'Room_COURT', 'type': 'Exterior', 'position': V(80, 0, 40), 'size': V(20, 6, 20), 'ceiling': False,
    'doors': [
        {'socketId': 'Socket_COURT_S', 'wall': 'South', 'offset': 4, 'kind': 'Fixed'},       # <- UP_02
        {'socketId': 'Socket_COURT_SB', 'wall': 'South', 'offset': -8, 'kind': 'Fixed'},     # <- FLIP_H (box + player)
        {'socketId': 'Socket_COURT_W', 'wall': 'West', 'offset': LANE_Z, 'kind': 'Reconfigurable',
         'passes': 'ObjectOnly'},                                                            # snow chute: loop gate
        {'socketId': 'Socket_COURT_N', 'wall': 'West', 'offset': 5, 'kind': 'Reconfigurable'},  # N half: fold target
        {'socketId': 'Socket_COURT_FL', 'wall': 'North', 'offset': 0, 'kind': 'Fixed'},      # -> FLIP_02
    ],
    'standingDoors': [{
        'id': 'TF_COURT', 'center': V(TF_X, 0, LANE_Z), 'facing': 'West',
        'front': {'socketId': 'Socket_COURT_TFF', 'kind': 'Reconfigurable'},
        'back': {'socketId': 'Socket_COURT_TFB', 'kind': 'Fixed'},  # snowed in: never connected in act 2
    }],
    'fixtures': [
        block('SnowWall_COURT', (0, 1.3, 0), (20, 2.6, 1.0)),
        # north kerb of the lane: catches the box coming up the spur so it rests ON the lane (1.6 m short of the stand
        # door, 1.0 m clear of the west wall's exit box)
        block('Kerb_COURT_N', (-3.3, 0.3, LANE_Z + 0.65), (11.4, 0.6, 0.3)),
    ],
    'iceFloors': [
        ice('IceF_COURT_LANE', (0, LANE_Z), (20, 1.2)),
        ice('IceF_COURT_SPUR', (-8, (LANE_Z - 0.6 - 10) / 2), (2.2, 10 - 0.6 + LANE_Z)),
    ],
}

FLIP = {  # 翻转客房: 8 m cube about X. Pose 0 floor = tatami; the north wall is iced (a leak frozen down the wall)
    'roomId': 'Room_FLIP', 'position': V(80, 0, 80), 'size': V(8, 8, 8), 'ceiling': True,
    'rotation': {'allowedAxes': ['X'], 'initialQuarterTurns': 0, 'safetyMargin': 0.4},
    'doors': [
        {'socketId': 'Socket_FLIP_01', 'wall': 'West', 'offset': 0, 'kind': 'Fixed', 'passes': 'ObjectOnly'},
        {'socketId': 'Socket_FLIP_02', 'wall': 'South', 'offset': 2, 'kind': 'Fixed'},
        {'socketId': 'Socket_FLIP_H', 'wall': 'Ceiling', 'offset': 0, 'offsetZ': 2.9, 'up': 'South', 'kind': 'Fixed',
         'passes': 'ObjectOnly'},
    ],
    # the ice strip on the north wall: x in [-0.6, 0.6], full height; after +90° about X it is a floor strip running
    # south -> north to FLIP_H (then a north-wall door)
    # + (2026-12-04, 待 lead 确认) a floor strip from the delivery hatch FLIP_01 to x = -0.5: the box comes through at
    # slide speed and stops with its trailing edge at the strip's end, i.e. centred under the north-wall strip
    # (FLIP_mid). Without it the box stopped flush against the west wall (x -3.49) and the planned pushes east
    # (FLIP_arr -> w2 -> w1 -> mid) had nowhere for the player to stand; the main-solution robot found it.
    'iceFloors': [{'id': 'IceF_FLIP_N', 'face': 'North', 'center': V(0, 4, 4), 'size': V(1.2, 8, 0)},
                  ice('IceF_FLIP_W', (-2.25, 0), (3.5, 1.2))],
}

BATHG = {  # 浴场门口: the receiving chute BATHG_01 (box only) slides onto the slot plate that powers the act exit
    'roomId': 'Room_BATHG', 'position': V(80, 0, 0), 'size': V(10, 4, 8), 'ceiling': True,
    'doors': [
        {'socketId': 'Socket_BATHG_01', 'wall': 'West', 'offset': -2, 'kind': 'Reconfigurable', 'passes': 'ObjectOnly'},
        {'socketId': 'Socket_BATHG_02', 'wall': 'South', 'offset': -3, 'kind': 'Fixed'},      # <- POND_E
        {'socketId': 'Socket_BATHG_X', 'wall': 'East', 'offset': 2, 'kind': 'Fixed', 'powered': False},
    ],
    'fixtures': [{'id': 'Tray_BATHG', 'type': 'Tray', 'face': 'Floor', 'center': V(2.0, 0, -2), 'inner': 1.6,
                  'rim': 0.1, 'depth': 0.02,
                  'plate': {'id': 'Plate_BATHG', 'powers': ['Socket_BATHG_X', 'Socket_BATH_01']}}],
    'iceFloors': [ice('IceF_BATHG_1', (-1.75, -2), (6.5, 1.2))],  # x from the west wall to 1.5 = plate - half a box
}

BATH = {  # 浴場 (act 3): reaching it = leaving act 2
    'roomId': 'Room_BATH', 'position': V(80, 0, -40), 'size': V(6, 4, 6), 'ceiling': True,
    'doors': [{'socketId': 'Socket_BATH_01', 'wall': 'West', 'offset': 0, 'kind': 'Fixed', 'powered': False}],
}

def split_court():
    """Solver gap (doc §6.4): the ch2 model treats a room as one walkable floor, so the 2.6 m snow wall does not split
    it and the player walks from COURT_S to COURT_FL directly. For the proofs the courtyard is cut along the wall into
    Room_COURT (S half) and Room_COURTN (N half): same doors, same lane; the fold front <-> COURT_N becomes a link to
    another room, which for the player is the same traversal."""
    s_half = clone(COURT)
    s_half['position'], s_half['size'] = V(80, 0, 35), V(20, 6, 10)
    s_half['doors'] = [d for d in s_half['doors'] if d['socketId'] not in ('Socket_COURT_N', 'Socket_COURT_FL')]
    for d in s_half['doors']:
        if d['wall'] == 'West':
            d['offset'] += 5
    s_half['standingDoors'][0]['center'] = V(TF_X, 0, LANE_Z + 5)
    s_half['fixtures'] = [block('Kerb_COURT_N', (-3.3, 0.3, LANE_Z + 5 + 0.65), (11.4, 0.6, 0.3))]
    s_half['iceFloors'] = [ice('IceF_COURT_LANE', (0, LANE_Z + 5), (20, 1.2)),
                           ice('IceF_COURT_SPUR', (-8, (LANE_Z + 5 - 0.6 - 5) / 2), (2.2, 5 - 0.6 + LANE_Z + 5))]
    n_half = {'roomId': 'Room_COURTN', 'type': 'Exterior', 'position': V(80, 0, 47), 'size': V(20, 6, 10),
              'ceiling': False,
              # discovered: in the real (single) courtyard it is auto-discovered with the S half
              'doors': [{'socketId': 'Socket_COURT_N', 'wall': 'West', 'offset': 0, 'kind': 'Reconfigurable',
                         'discovered': True},
                        {'socketId': 'Socket_COURT_FL', 'wall': 'North', 'offset': 0, 'kind': 'Fixed'}]}
    return s_half, n_half


MAIN = [a1.GATE, a1.YARD, a1.HALL, LANE, POND_NIGHT, UP, a1.LEDGE, COURT, FLIP, BATHG, BATH]

NIGHT_CONNECTIONS = [  # the act-2 start table (doc §0.2): act-1 fixed links + act-2 fixed links; every red door open
    ('Socket_GATE_01', 'Socket_YARD_S'), ('Socket_YARD_TFF', 'Socket_HALL_01'), ('Socket_YARD_TFB', 'Socket_LANE_01'),
    ('Socket_YARD_N', 'Socket_POND_S'), ('Socket_POND_UP', 'Socket_UP_01'),
    ('Socket_UP_02', 'Socket_COURT_S'), ('Socket_LANE_02', 'Socket_FLIP_01'), ('Socket_FLIP_02', 'Socket_COURT_FL'),
    ('Socket_FLIP_H', 'Socket_COURT_SB'), ('Socket_POND_E', 'Socket_BATHG_02'), ('Socket_BATHG_X', 'Socket_BATH_01'),
]


def main_level(variant='box'):
    rooms = clone(MAIN)
    if variant == 'box':
        # Issue #72: a wall door with a high sill counts as never enterable. Same workaround as act 1's box variant:
        # gallery level with the deck, POND_UP / POND_E at 0.9 (the water / frozen-pool line is the 'pond' variant).
        for r in rooms:
            if r['roomId'] == 'Room_POND':
                for f in r['fixtures']:
                    if f['id'] == 'Gallery':
                        f['center'], f['size'] = V(5.5, 0.45, 5.75), V(5, 0.9, 2.5)
                    if f['id'] in ('IceB_POND', 'FloatB_POND'):
                        f['center'], f['size'] = V(f['center']['x'], 0.45, f['center']['z']), V(f['size']['x'], 0.9,
                                                                                                f['size']['z'])
                door([r], 'Socket_POND_UP')['elevation'] = 0.9
                door([r], 'Socket_POND_E')['elevation'] = 0.9
    conns = NIGHT_CONNECTIONS
    if variant == 'box':
        rooms = [r for r in rooms if r['roomId'] != 'Room_COURT'] + list(split_court())
        # Keep the state space small: act-1 rooms the night route never needs are left out, and the yard's red doors
        # are switched off (doc §6: they stay in the night table but no act-2 route uses them).
        rooms = [r for r in rooms if r['roomId'] not in ('Room_GATE', 'Room_HALL', 'Room_LEDGE')]
        ids = {d['socketId'] for r in rooms for d in r.get('doors', [])} | {
            sd[k]['socketId'] for r in rooms for sd in r.get('standingDoors', []) for k in ('front', 'back')}
        conns = [(a, b) for a, b in conns if a in ids and b in ids]
        for r in rooms:
            if r['roomId'] == 'Room_YARD':
                r['doors'] = [d for d in r['doors'] if d['socketId'] not in ('Socket_YARD_W', 'Socket_YARD_E',
                                                                             'Socket_YARD_SW', 'Socket_YARD_S')]
    lv = {
        'levelId': 'Draft_C6_Act2_Night',
        'playerSpawn': {'position': V(0, 2.5, 59.5), 'yawDegrees': 0},  # Room_UP, just inside UP_01, facing north
        'abilities': {'scan': True, 'rotate': True, 'connect': True},
        'rooms': rooms,
        'zones': [{'id': 'A2', 'rooms': [r['roomId'] for r in rooms]}],
        'connections': [{'a': a, 'b': b} for a, b in conns],
        'goal': {'roomId': 'Room_BATH', 'center': V(0, 0, 0), 'size': V(2, 2, 2)},
        'objectTraversal': True, 'slideSpeed': 3.0,
        'objects': [{'id': 'Box_1', 'type': 'Box', 'roomId': 'Room_LANE', 'position': V(4.0, 0, 0), 'size': 1.0}],
    }
    return lv


# ---------------------------------------------------------------------------------------------------------------------
# Night pond (chapter-6 model, no boxes): gallery -> frozen B -> POND_E -> bath entrance
# ---------------------------------------------------------------------------------------------------------------------
def pond_level(frozen=True):
    """frozen=True: the night (B a block at the ice level 0.8, Float_B a one-stop platform at 0.7 = frozen in).
    frozen=False: the act-1 exit state left unfrozen (B a full pool) — the comparison of doc §6.2."""
    pond = clone(a1.POND)
    pond.pop('poolValves')
    pond['doors'] = [d for d in pond['doors'] if d['socketId'] != 'Socket_POND_UP']
    pond['doors'].append({'socketId': 'Socket_POND_E', 'wall': 'East', 'offset': 2.5, 'elevation': 0.8,
                          'kind': 'Fixed'})
    if frozen:
        pond['platforms'][0]['stops'] = [0.7]  # frozen in at the high stop
        pond['pools'] = []
        pond['fixtures'].append(block('IceB_POND', (5.5, 0.4, 2.5), (5, 0.8, 4)))
    else:
        pond['pools'] = [p for p in pond['pools'] if p['id'] == 'Pool_B']  # B full, A left out (empty pit)
    bathg = clone(BATHG)
    bathg['fixtures'], bathg['iceFloors'] = [], []
    bathg['doors'] = [d for d in bathg['doors'] if d['socketId'] == 'Socket_BATHG_02']
    return {
        'levelId': 'Draft_C6_Act2_Pond',
        'playerSpawn': {'position': V(5.5, 2.5, 45.75), 'yawDegrees': 180},  # on the gallery, just out of UP_01
        'abilities': {'scan': True, 'rotate': False, 'connect': True},
        'rooms': [pond, bathg],
        'zones': [{'id': 'A2', 'rooms': ['Room_POND', 'Room_BATHG']}],
        'connections': [{'a': 'Socket_POND_E', 'b': 'Socket_BATHG_02'}],
        'goal': {'roomId': 'Room_BATHG', 'center': V(0, 0, 0), 'size': V(2, 2, 2)},
    }


# ---------------------------------------------------------------------------------------------------------------------
# Side quest 「无门之间」 (⑦, zone A2S7) — Sandbox_SnowInn_Shoji_01 geometry: puzzle 1 (+ the box room of puzzle 2)
# ---------------------------------------------------------------------------------------------------------------------
# Three puzzles, lead 定（用户授权）(2026-12-04): the lantern travels with the player through three rooms.
#   ① 客房廊 GUESTC: the lit lantern stands on the entrance stand (lights nothing); on the east stand it shows the
#      next room's red door GUESTD_01 through the paper -> CONNECT GUESTC_01 -> GUESTD_01, carry the lantern through.
#   ② 次の間 GUESTD: east paper = a door (GUESTE_01), north paper = a box in a closet and no door; pick the right
#      stand, CONNECT GUESTD_02 -> GUESTE_01.
#   ③ 奥の間 GUESTE: a box on the floor by an ice strip to the red GUESTE_02, which starts linked to HIDE_01 of the
#      hidden room HIDE behind the north paper. HIDE has two lanes to one plate (it powers NOMON_01): the HIDE_01 lane
#      has an old box sitting in it (a silhouette on the lit paper), the HIDE_02 lane is clear. Read the paper before
#      sending the box (v0.2 §3.4 / ArtBible §5.7 "送箱前把灯放在照出接收区域的灯座上"), re-link GUESTE_02 ->
#      HIDE_02, push: it slides in and stops on the plate (sent along the first link it stops behind the old box:
#      zone reset). The east paper shows NOMON_01; CONNECT GUESTE_03 -> NOMON_01 and walk into 无门之间.
#   HIDE's doors are ObjectOnly (nobody walks into the hidden room); the closet and HIDE have no other doors.
GUESTC = {  # 客房廊: the lit lantern already stands on the entrance stand (doc §5.3)
    'roomId': 'Room_GUESTC', 'position': V(-40, 2.5, 60), 'size': V(8, 4, 8), 'ceiling': True,
    'doors': [{'socketId': 'Socket_GUESTC_01', 'wall': 'South', 'offset': 0, 'kind': 'Reconfigurable'},
              {'socketId': 'Socket_GUESTC_02', 'wall': 'West', 'offset': 0, 'kind': 'Fixed', 'passes': 'PlayerOnly'}],
    # the entrance stand keeps the id LS_GUESTC_N (ArtParts hangs the stand model on it); it lights nothing now
    'lamps': [{'id': 'Lamp_GUESTC', 'socket': 'LS_GUESTC_N'}],
    'lampSockets': [{'id': 'LS_GUESTC_N', 'position': V(-1.6, 0, 2.9)},
                    {'id': 'LS_GUESTC_E', 'position': V(2.9, 0, -2.4), 'shoji': ['Shoji_GUESTC_E']}],
    'shoji': [{'id': 'Shoji_GUESTC_E', 'wall': 'East', 'offset': 0, 'elevation': 0, 'width': 3, 'height': 2.6,
               'depth': 4, 'behind': 'Room_GUESTD'}],
}
GUESTD = {  # 次の間: a door behind the east paper, a box behind the north paper
    'roomId': 'Room_GUESTD', 'position': V(-31, 2.5, 60), 'size': V(8, 4, 8), 'ceiling': True,
    'doors': [{'socketId': 'Socket_GUESTD_01', 'wall': 'West', 'offset': 0, 'kind': 'Reconfigurable'},
              {'socketId': 'Socket_GUESTD_02', 'wall': 'South', 'offset': 0, 'kind': 'Reconfigurable'}],
    'lampSockets': [{'id': 'LS_GUESTD_E', 'position': V(2.9, 0, -2.4), 'shoji': ['Shoji_GUESTD_E']},
                    {'id': 'LS_GUESTD_N', 'position': V(-1.6, 0, 2.9), 'shoji': ['Shoji_GUESTD_N']}],
    'shoji': [{'id': 'Shoji_GUESTD_E', 'wall': 'East', 'offset': 0, 'elevation': 0, 'width': 3, 'height': 2.6,
               'depth': 4, 'behind': 'Room_GUESTE'},
              {'id': 'Shoji_GUESTD_N', 'wall': 'North', 'offset': 0, 'elevation': 0, 'width': 3, 'height': 2.6,
               'depth': 4, 'behind': 'Room_CLOSET'}],
}
CLOSET = {'roomId': 'Room_CLOSET', 'position': V(-31, 2.5, 68), 'size': V(6, 4, 6), 'ceiling': True, 'doors': []}
GUESTE = {  # 奥の间: the box by the ice strip; north paper = the hidden room, east paper = 无门之间
    'roomId': 'Room_GUESTE', 'position': V(-22, 2.5, 60), 'size': V(8, 4, 8), 'ceiling': True,
    'doors': [{'socketId': 'Socket_GUESTE_01', 'wall': 'West', 'offset': 0, 'kind': 'Reconfigurable'},
              {'socketId': 'Socket_GUESTE_02', 'wall': 'East', 'offset': -2, 'kind': 'Reconfigurable'},
              {'socketId': 'Socket_GUESTE_03', 'wall': 'South', 'offset': 1.5, 'kind': 'Reconfigurable'}],
    'iceFloors': [a1.ice('IceF_GUESTE_1', (2.25, -2.0), (3.5, 1.2))],
    'lampSockets': [{'id': 'LS_GUESTE_N', 'position': V(-2.5, 0, 3.4), 'shoji': ['Shoji_GUESTE_N']},
                    {'id': 'LS_GUESTE_E', 'position': V(3.4, 0, 0.0), 'shoji': ['Shoji_GUESTE_E']}],
    'shoji': [{'id': 'Shoji_GUESTE_N', 'wall': 'North', 'offset': 0, 'elevation': 0, 'width': 7, 'height': 2.6,
               'depth': 8, 'behind': 'Room_HIDE'},
              {'id': 'Shoji_GUESTE_E', 'wall': 'East', 'offset': 2, 'elevation': 0, 'width': 3, 'height': 2.6,
               'depth': 4, 'behind': 'Room_NOMON'}],
}
HIDE = {  # 隠し間 (nobody enters): two lanes to one plate; an old box blocks the HIDE_01 lane
    'roomId': 'Room_HIDE', 'position': V(-22, 2.5, 68), 'size': V(6, 4, 6), 'ceiling': True,
    'doors': [{'socketId': 'Socket_HIDE_01', 'wall': 'West', 'offset': 1.5, 'kind': 'Reconfigurable',
               'passes': 'ObjectOnly'},
              {'socketId': 'Socket_HIDE_02', 'wall': 'South', 'offset': 1.5, 'kind': 'Reconfigurable',
               'passes': 'ObjectOnly'}],
    'iceFloors': [a1.ice('IceF_HIDE_1', (-1.05, 1.5), (3.9, 1.2)), a1.ice('IceF_HIDE_2', (1.5, -1.05), (1.2, 3.9))],
    'fixtures': [{'id': 'Tray_HIDE_1', 'type': 'Tray', 'face': 'Floor', 'center': V(1.5, 0, 1.5), 'inner': 1.6,
                  'rim': 0.1, 'depth': 0.02, 'plate': {'id': 'Plate_HIDE_1', 'powers': ['Socket_NOMON_01']}}],
}
NOMON = {  # 无门之间: shoji on four sides, one red door you only find through the paper
    'roomId': 'Room_NOMON', 'position': V(-14, 2.5, 62), 'size': V(6, 4, 6), 'ceiling': True,
    'doors': [{'socketId': 'Socket_NOMON_01', 'wall': 'West', 'offset': 0, 'kind': 'Reconfigurable', 'powered': False}],
}
SHOJI_ROOMS = ['Room_GUESTC', 'Room_GUESTD', 'Room_CLOSET', 'Room_GUESTE', 'Room_HIDE', 'Room_NOMON']
SHOJI_OBJECTS = [
    {'id': 'Box_CLOSET', 'type': 'Box', 'roomId': 'Room_CLOSET', 'position': V(0, 0, -1.5), 'size': 1.0},
    {'id': 'Box_GUESTE', 'type': 'Box', 'roomId': 'Room_GUESTE', 'position': V(0, 0, -2.0), 'size': 1.0},
    {'id': 'Box_HIDE', 'type': 'Box', 'roomId': 'Room_HIDE', 'position': V(-0.6, 0, 1.5), 'size': 1.0},
]
SHOJI_LINKS = [('GUESTE_02', 'HIDE_01')]   # the trap: the old box blocks this lane


def shoji_level(variant='level'):
    """variant 'solver': the room model has no boxes with lanterns (act 2 §5.3): the boxes, ice and the plate's power
    are dropped (the box part of ③ is proved by the PlayMode robot); the paper discoveries are the solver's."""
    up = clone(UP)
    up['doors'] = [d for d in up['doors'] if d['socketId'] == 'Socket_UP_03']
    rooms = [up] + [clone(r) for r in (GUESTC, GUESTD, CLOSET, GUESTE, HIDE, NOMON)]
    lv = {
        'levelId': 'Draft_C6_Act2_Shoji',
        'playerSpawn': {'position': V(0, 2.5, 60), 'yawDegrees': 90},
        'abilities': {'scan': True, 'rotate': False, 'connect': True},
        'objectTraversal': True,
        'slideSpeed': 3.0,
        'rooms': rooms,
        'objects': clone(SHOJI_OBJECTS),
        'zones': [{'id': 'A2', 'rooms': ['Room_UP']}, {'id': 'A2S7', 'rooms': list(SHOJI_ROOMS)}],
        'connections': [{'a': 'Socket_UP_03', 'b': 'Socket_GUESTC_02'}]
                       + [{'a': f'Socket_{a}', 'b': f'Socket_{b}'} for a, b in SHOJI_LINKS],
        'goal': {'roomId': 'Room_NOMON', 'center': V(1.5, 0, 0), 'size': V(2, 2, 2)},
    }
    if variant == 'solver':
        lv['objects'] = []
        lv.pop('slideSpeed')
        for r in rooms:
            r.pop('iceFloors', None)
            r['fixtures'] = [fx for fx in r.get('fixtures', []) if fx.get('type') != 'Tray']
            for d in r['doors']:
                d.pop('powered', None)
    return lv


# ---------------------------------------------------------------------------------------------------------------------
# Side quest 「屋根裏」 (④, zone A2S4) — Sandbox_SnowInn_Snow_01 geometry: puzzle 1 (snow -> bucket -> platform -> attic)
# ---------------------------------------------------------------------------------------------------------------------
LOFT = {  # 屋根裏の下: the bucket hangs under the red ceiling hatch; the attic grating is the 2 m ledge
    'roomId': 'Room_LOFT', 'position': V(40, 2.5, 60), 'size': V(10, 5, 12), 'ceiling': True,
    'doors': [{'socketId': 'Socket_LOFT_01', 'wall': 'Ceiling', 'offset': -2.5, 'offsetZ': -2.5, 'up': 'North',
               'kind': 'Reconfigurable'},
              {'socketId': 'Socket_LOFT_02', 'wall': 'West', 'offset': 0, 'kind': 'Fixed', 'passes': 'PlayerOnly'},
              {'socketId': 'Socket_LOFT_03', 'wall': 'East', 'offset': -3, 'kind': 'Fixed'},
              # puzzles 2-3: the door on the ledge (sill 2.0, only reachable on the raised lift) into the attic
              {'socketId': 'Socket_LOFT_04', 'wall': 'North', 'offset': 2.5, 'elevation': 2.0, 'kind': 'Fixed',
               'passes': 'PlayerOnly'}],
    'fixtures': [block('Attic_LOFT', (0, 1.0, 5), (10, 2.0, 2))],
    'platforms': [{'id': 'Plat_LOFT_1', 'center': V(-2.5, 0, 2.75), 'size': V(2.5, 0.2, 2.5), 'axis': 'Y',
                   'stops': [0, 1.8], 'speed': 1.0}],
    'snowBuckets': [{'id': 'Bucket_LOFT_1', 'position': V(-2.5, 3.6, -2.5), 'from': ['Socket_LOFT_01'],
                     'fillSeconds': 3, 'platform': 'Plat_LOFT_1', 'lever': V(-4.4, 2.9, 2.75)}],
}
EAVES = {  # 屋檐: the snow mouth (floor hatch) on the roof edge
    'roomId': 'Room_EAVES', 'position': V(56, 2.5, 57), 'size': V(6, 4, 6), 'ceiling': True,
    'doors': [{'socketId': 'Socket_EAVES_01', 'wall': 'Floor', 'offset': 0, 'offsetZ': -1, 'up': 'North',
               'kind': 'Reconfigurable'},
              {'socketId': 'Socket_EAVES_02', 'wall': 'West', 'offset': 0, 'kind': 'Fixed'}],
    'snowSources': [{'id': 'Snow_EAVES_1', 'socket': 'Socket_EAVES_01'}],
}


# Puzzles 2-3 (lead 定（用户授权）, 2026-12-04). The engine allows one hatch per ceiling, so the two buckets of puzzle 2
# hang in two rooms (the lower attic ATTIC and the loft above it, UPPER), both fed from the one snow mouth EAVES_01:
# replacement semantics feeds one at a time, the snow stays. Puzzle 3 (concept "a raised platform blocks the door
# below"): a platform may not enter a door trigger (contract §8.0.3), so it blocks the *tunnel* to the door instead
# (Act2 §9 question 4, the recommended answer). ATTIC's lift A stands in the tunnel mouth under the shelf: down, you
# walk over it (2.2 m under the 2.4 m tunnel roof: the roof clears ATTIC_04's frame and
# 0.8 m trigger zone); up (slab 1.6-1.8) you can neither pass under it (1.6 m < the
# 1.8 m capsule) nor over it (0.6 m to the roof). A has to be up to reach the shelf (2.6 m) and the door to UPPER, and
# stays up after the relink: so after puzzle 2 the player has to pull A's rope to get into the tunnel.
# The nook's door NOOK_01 is seen only from UPPER's high shelf (on raised B), down through two windows whose sill is
# above every lower eye and above the door's top (rays from below the sill only rise); its type 'Attic' links only to
# the tunnel's ATTIC_04, so the snow mouth (Standard) cannot be a shortcut into the nook.
ATTIC = {  # 物置 (lower attic): floor = LOFT's ledge; lift A in the tunnel mouth; the shelf over the tunnel
    'roomId': 'Room_ATTIC', 'position': V(40, 4.5, 76), 'size': V(10, 5, 10), 'ceiling': True,
    'doors': [{'socketId': 'Socket_ATTIC_01', 'wall': 'South', 'offset': -3, 'kind': 'Fixed', 'passes': 'PlayerOnly'},
              {'socketId': 'Socket_ATTIC_02', 'wall': 'Ceiling', 'offset': -3, 'offsetZ': -2.5, 'up': 'North',
               'kind': 'Reconfigurable'},
              {'socketId': 'Socket_ATTIC_03', 'wall': 'East', 'offset': 3, 'elevation': 2.6, 'kind': 'Fixed',
               'passes': 'PlayerOnly'},
              {'socketId': 'Socket_ATTIC_04', 'wall': 'North', 'offset': 0, 'kind': 'Reconfigurable',
               'type': 'Attic'}],
    'fixtures': [block('ShelfW_ATTIC', (-3.15, 1.3, 3), (3.7, 2.6, 4)),
                 block('ShelfE_ATTIC', (3.15, 1.3, 3), (3.7, 2.6, 4)),
                 block('TunnelRoof_ATTIC', (0, 2.5, 3), (2.6, 0.2, 4))],
    'platforms': [{'id': 'Plat_ATTIC_A', 'center': V(0, 0, -0.25), 'size': V(2.6, 0.2, 2.5), 'axis': 'Y',
                   'stops': [0, 1.6], 'speed': 1.0}],
    'snowBuckets': [{'id': 'Bucket_ATTIC_A', 'position': V(-3, 3.6, -2.5), 'from': ['Socket_ATTIC_02'],
                     'fillSeconds': 3, 'platform': 'Plat_ATTIC_A', 'lever': V(-2.4, 2.6, -0.5)}],
}
UPPER = {  # 天井裏 (loft above): lift B beside the high shelf; the window over the shelf looks down into the nook
    'roomId': 'Room_UPPER', 'position': V(40, 6.9, 92), 'size': V(8, 4.5, 8), 'ceiling': True,
    'doors': [{'socketId': 'Socket_UPPER_01', 'wall': 'West', 'offset': 0, 'kind': 'Fixed', 'passes': 'PlayerOnly'},
              {'socketId': 'Socket_UPPER_02', 'wall': 'Ceiling', 'offset': -1.5, 'offsetZ': -2, 'up': 'North',
               'kind': 'Reconfigurable'}],
    'windows': [{'wall': 'East', 'offset': 1.5, 'elevation': 2.6, 'width': 1.6, 'height': 1.2}],
    'fixtures': [block('HighShelf_UPPER', (3, 1.0, 1.5), (2, 2.0, 5))],
    'platforms': [{'id': 'Plat_UPPER_B', 'center': V(0.75, 0, 1.5), 'size': V(2.5, 0.2, 2.5), 'axis': 'Y',
                   'stops': [0, 1.8], 'speed': 1.0}],
    'snowBuckets': [{'id': 'Bucket_UPPER_B', 'position': V(-1.5, 3.0, -2), 'from': ['Socket_UPPER_02'],
                     'fillSeconds': 3, 'platform': 'Plat_UPPER_B', 'lever': V(-2.0, 2.5, 1.5)}],
}
NOOK = {  # 小部屋: the egg; one red door (type Attic) and a window facing UPPER's
    'roomId': 'Room_NOOK', 'position': V(48.5, 6.9, 93.5), 'size': V(6, 4, 6), 'ceiling': True,
    'doors': [{'socketId': 'Socket_NOOK_01', 'wall': 'East', 'offset': 0, 'kind': 'Reconfigurable', 'type': 'Attic'}],
    'windows': [{'wall': 'West', 'offset': 0, 'elevation': 2.6, 'width': 1.6, 'height': 1.2}],
}
SNOW_ROOMS = ['Room_LOFT', 'Room_EAVES', 'Room_ATTIC', 'Room_UPPER', 'Room_NOOK']
SNOW_LINKS = [('UP_04', 'LOFT_02'), ('LOFT_03', 'EAVES_02'), ('LOFT_04', 'ATTIC_01'), ('ATTIC_03', 'UPPER_01')]


def attic_level(goal='shelf'):
    """Puzzles 2-3 in the room model (no door sills, no tunnel): goal 'shelf' = ATTIC's 2.6 m shelf (needs lift A),
    'high' = UPPER's 2.0 m high shelf (needs lift B). The tunnel block of puzzle 3 and the window discovery are the
    PlayMode robot's (LevelC6SnowInnSidePlayTests.SideQuest_A2S4_*). The snow mouth starts discovered. The model
    counts a wall door with a high sill as never enterable (Issue #72), so 'high' starts in UPPER, not ATTIC."""
    eaves = clone(EAVES)
    eaves['doors'][0]['discovered'] = True
    goal_at = {'shelf': {'roomId': 'Room_ATTIC', 'center': V(-3.15, 2.6, 3), 'size': V(2, 2, 2)},
               'high': {'roomId': 'Room_UPPER', 'center': V(3, 2.0, 1.5), 'size': V(1.6, 2, 2)}}[goal]
    return {
        'levelId': 'Draft_C6_Act2_Attic',
        'playerSpawn': {'position': V(37, 4.5, 72) if goal == 'shelf' else V(38, 6.9, 92), 'yawDegrees': 0},
        'abilities': {'scan': True, 'rotate': False, 'connect': True},
        'rooms': [clone(ATTIC), clone(UPPER), clone(NOOK), eaves],
        'zones': [{'id': 'A2S4', 'rooms': ['Room_ATTIC', 'Room_UPPER', 'Room_NOOK', 'Room_EAVES']}],
        'connections': [{'a': 'Socket_ATTIC_03', 'b': 'Socket_UPPER_01'}],
        'goal': goal_at,
    }

def snow_level():
    up = clone(UP)
    up['doors'] = [d for d in up['doors'] if d['socketId'] == 'Socket_UP_04']
    return {
        'levelId': 'Draft_C6_Act2_Snow',
        'playerSpawn': {'position': V(0, 2.5, 60), 'yawDegrees': 270},
        'abilities': {'scan': True, 'rotate': False, 'connect': True},
        'rooms': [up, clone(LOFT), clone(EAVES)],
        'zones': [{'id': 'A2', 'rooms': ['Room_UP']}, {'id': 'A2S4', 'rooms': ['Room_LOFT', 'Room_EAVES']}],
        'connections': [{'a': 'Socket_UP_04', 'b': 'Socket_LOFT_02'},
                        {'a': 'Socket_LOFT_03', 'b': 'Socket_EAVES_02'}],
        'goal': {'roomId': 'Room_LOFT', 'center': V(-2.5, 2.0, 5), 'size': V(2, 2, 1.8)},
    }


SIDECAR = {
    'model': 'ch2',
    'boxSpots': {'Box_1': {
        'start': 'LANE_plate',
        'spots': {
            'LANE_plate': spot('Room_LANE', 4.0, 0.0, ['Plate_LANE']),
            'LANE_e1': spot('Room_LANE', 5.5, 0.0),
            'LANE_door': spot('Room_LANE', 6.5, 0.0),
            'BATHG_plate': spot('Room_BATHG', 2.0, -2.0, ['Plate_BATHG']),
            # flip room, pose 0 (tatami floor): arrival from FLIP_01, then east along z = 0 to the ice strip's x
            'FLIP_arr': spot('Room_FLIP', -3.49, 0.0),
            'FLIP_w2': spot('Room_FLIP', -2.5, 0.0),
            'FLIP_w1': spot('Room_FLIP', -1.5, 0.0),
            'FLIP_mid': spot('Room_FLIP', 0.0, 0.0),
            # pose 1 (the iced north wall is the floor): the box has not moved in the world; one push north = slide
            'FLIP_mid_n': spot('Room_FLIP', 0.0, 1.0),
            # courtyard: up the spur, caught by the kerb ON the lane; then a push east (front) or west (COURT_W)
            'COURT_lane': spot('Room_COURT', -8.0, LANE_Z + 5),   # split courtyard (S half, z shifted by 5)
            'COURT_lane_e': spot('Room_COURT', -7.0, LANE_Z + 5),
            'COURT_lane_w': spot('Room_COURT', -9.0, LANE_Z + 5),
        },
        'pushes': [
            # (no pushes from FLIP_arr: flush against the west wall nobody stands behind it; the floor strip slides a
            # delivered box straight to FLIP_mid)
            {'from': 'FLIP_mid', 'to': 'FLIP_mid_n', 'poses': {'Room_FLIP': [1]}},
            {'from': 'COURT_lane', 'to': 'COURT_lane_e'},
            {'from': 'COURT_lane', 'to': 'COURT_lane_w'},
            {'from': 'LANE_plate', 'to': 'LANE_e1'},
            {'from': 'LANE_e1', 'to': 'LANE_door'},
            {'from': 'LANE_door', 'via': 'Socket_LANE_02'},
        ],
    }},
}


def run(lv, sidecar, forbid=None, label=''):
    r = a1._level_with_auto_spots(lv, sidecar, forbid)
    print(f'-- {label or "baseline"}' + (f'  forbid={forbid}' if forbid else ''))
    solve.report(r)
    return r


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--dump')
    ap.add_argument('--forbid', action='append', help='box line: run only these forbids')
    ap.add_argument('--only', choices=('box', 'pond', 'shoji', 'snow'))
    args = ap.parse_args(argv)
    if args.dump:
        Path(f'{args.dump}.box.json').write_text(json.dumps(main_level('box'), indent=2))
        Path(f'{args.dump}.box.solver.json').write_text(json.dumps(SIDECAR, indent=2))
        for name, fn in (('pond', lambda: pond_level(True)), ('shoji', shoji_level), ('snow', snow_level)):
            Path(f'{args.dump}.{name}.json').write_text(json.dumps(fn(), indent=2))
        return 0
    if args.only in (None, 'box'):
        lv = main_level('box')
        run(lv, clone(SIDECAR), label='BOX LINE')
        for f in args.forbid or ('rotate', 'connect:COURT_TFF:COURT_N', 'box-via:BATHG_01', 'box-via:FLIP_H',
                                 'connect:COURT_TFF:COURT_W'):
            run(lv, clone(SIDECAR), forbid=f, label='box line necessity')
        if a1.AUTO_SPOTS:
            print('auto spots:', a1.AUTO_SPOTS)
        if LOOPS:
            mv, links = LOOPS[0]
            print(f'ice loops met: {len(LOOPS)}; first: {mv} with', [p for p in links if 'COURT' in p[0]])
    if args.only in (None, 'pond'):
        run(pond_level(True), None, label='POND (night): gallery -> frozen B -> POND_E')
        run(pond_level(False), None, label='POND (B left as water): comparison')
    if args.only in (None, 'shoji'):
        lv = shoji_level('solver')
        run(lv, None, label='SIDE 无门之间 puzzles 1-3 (room model; the box lanes of ③ are for the robot)')
        for f in ('lamp', 'lamp:LS_GUESTC_E', 'lamp:LS_GUESTD_E', 'lamp:LS_GUESTE_E'):
            run(lv, None, forbid=f, label='side 无门之间 necessity')
        run(lv, None, forbid='lamp:LS_GUESTD_N', label='side 无门之间: the closet stand is not needed')
    if args.only in (None, 'snow'):
        lv = snow_level()
        run(lv, None, label='SIDE 屋根裏 puzzle 1')
        run(lv, None, forbid='connect', label='side 屋根裏 without CONNECT')
        lv = attic_level('shelf')
        run(lv, None, label='SIDE 屋根裏 puzzle 2: the attic shelf (lift A)')
        run(lv, None, forbid='connect:ATTIC_02', label='side 屋根裏 without feeding A')
        lv = attic_level('high')
        run(lv, None, label='SIDE 屋根裏 puzzle 2: the high shelf (lift B)')
        run(lv, None, forbid='connect:UPPER_02', label='side 屋根裏 without feeding B')
    return 0


if __name__ == '__main__':
    sys.exit(main())
