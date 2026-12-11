#!/usr/bin/env python3
"""Chapter 6 · Act 3 (dawn) solver DRAFT — `Documentation/GDD/c6/zones/Act3_Dawn_v0.1.md` §6.

Act 3 starts from the act-2 exit state (doc §0.2 "晨表"): Box_1 on Plate_BATHG, the player just through BATHG_X in
Room_BATH, Pool_B melted back to full, the eaves thawed (Inlet_A open). Rooms are in-memory dicts (no JSON in Assets);
act-1 / act-2 rooms come from `act1_dusk.py` / `act2_night.py` and change only as the dawn table says.

Variants (the solver cannot mix ch2 boxes with chapter-6 water / steam / footprints in one model — doc §6):

  * water  — main line: bath (温泉) -> service passage -> open-air bath (the dusk pond at dawn): inlet off -> A full ->
             reflection finds the mountain gate's back face -> CONNECT the A floor hatch under water -> drain A ->
             down the hatch -> out of the gate's back face (Room_LEDGE).
  * dusk   — the same rooms with the act-1 table (A full, inlet open, hatch disabled, LEDGE in its own zone): the gate's
             back face must stay out of reach before act 3 (doc §7.2).
  * box    — optional: the act-2 box from the bath entrance chute to the deck beside the gallery (a step, doc §3.2).
  * steam  — side quest 「汤之仓库」 puzzle 1 + 2 (Sandbox_SnowInn_Melt_01 geometry), zone A3S1.
  * bell   — side quest 「石灯之铃（下）」 puzzle 2 (two lanterns, two plates, two gates in series), zone A3S6.

  /opt/miniconda3/bin/python3 Tools/LevelSolver/c6_snowinn/act3_dawn.py
  /opt/miniconda3/bin/python3 Tools/LevelSolver/c6_snowinn/act3_dawn.py --only water
  /opt/miniconda3/bin/python3 Tools/LevelSolver/c6_snowinn/act3_dawn.py --dump /tmp/act3
"""
import argparse
import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
sys.path.insert(0, str(HERE))

import act1_dusk as a1  # noqa: E402  (installs the act-1 local solver patches)
import act2_night as a2  # noqa: E402  (installs the act-2 ice-loop patch)
import solve  # noqa: E402

V, block, ice, spot, clone = a1.V, a1.block, a1.ice, a1.spot, a2.clone
SEAT_H = 1.9      # 汤之仓库 ice seats: the box sits above the player's head (nobody pushes it off before the melt)
SEAT_BASE = 0.03  # the store's seat stands in the plate's tray (depth 0.02)

# ---------------------------------------------------------------------------------------------------------------------
# The open-air bath = Room_POND. Additions that exist in every act (static geometry; the act tables decide their state):
# the A floor hatch POND_H (enabled only at dawn), the low west window, the gallery inlet + screen (Sandbox Water_01),
# the west door POND_W to the service passage (unconnected = sealed before dawn), POND_R (act-2 box chute target).
# ---------------------------------------------------------------------------------------------------------------------
POND_ALL = clone(a1.POND)
door_pond_up = a2.door([POND_ALL], 'Socket_POND_UP')
door_pond_up.pop('powered', None)
POND_ALL['doors'] += [
    {'socketId': 'Socket_POND_E', 'wall': 'East', 'offset': 2.5, 'elevation': 0.8, 'kind': 'Fixed'},
    # 汤之竖井口 (A pool floor). type 'Gate': links only to the gate's back face — the box chute BATHG_01 (Standard)
    # can never be linked into the pool (a box in the empty A would stall every refill: doc §4 E7)
    {'socketId': 'Socket_POND_H', 'wall': 'Floor', 'offset': -5.5, 'offsetZ': 0.5, 'up': 'West',
     'kind': 'Reconfigurable', 'type': 'Gate'},
    {'socketId': 'Socket_POND_W', 'wall': 'West', 'offset': -5.5, 'elevation': 0.9, 'kind': 'Fixed'},
    {'socketId': 'Socket_POND_R', 'wall': 'North', 'offset': 1.5, 'elevation': 0.9, 'kind': 'Reconfigurable',
     'passes': 'ObjectOnly'},                                                   # box chute onto Deck_C
]
POND_ALL['windows'] = [{'wall': 'West', 'offset': 0.5, 'elevation': 0.85, 'width': 3, 'height': 0.5}]
POND_ALL['fixtures'].append(block('Screen', (7.25, 3.6, 5.4), (1.5, 2.2, 0.2)))  # x 6.5-8: clear of POND_UP (4.4-6.6)
POND_ALL['poolInlets'] = [{'id': 'Inlet_A', 'pool': 'Pool_A', 'position': V(7.05, 3.8, 5.08),
                           'spout': V(-3.6, 1.3, 3.6), 'open': True}]

# 山门背面的平台: physically just west of the bath's low window (the reflection shows the gate's back face "behind the
# bath" — an impossible view, doc §1). Water_01 Room_U geometry relative to Room_H.
LEDGE3 = {
    'roomId': 'Room_LEDGE', 'type': 'Exterior', 'position': V(-13.5, 1.6, 40.5), 'size': V(6, 4, 8), 'ceiling': False,
    'doors': [{'socketId': 'Socket_LEDGE_01', 'wall': 'East', 'offset': 0, 'kind': 'Reconfigurable', 'type': 'Gate'},
              {'socketId': 'Socket_LEDGE_02', 'wall': 'South', 'offset': 0, 'kind': 'Fixed'}],  # -> 后山石阶 (ending)
}

BATH = {  # 温泉（内湯）: act-3 start (act 2 ended through BATHG_X -> BATH_01)
    'roomId': 'Room_BATH', 'position': V(80, 0, -40), 'size': V(12, 4, 10), 'ceiling': True,
    'doors': [
        {'socketId': 'Socket_BATH_01', 'wall': 'West', 'offset': 0, 'kind': 'Fixed'},        # <- BATHG_X (always on)
        {'socketId': 'Socket_BATH_02', 'wall': 'North', 'offset': -3, 'kind': 'Fixed'},      # -> service passage
        {'socketId': 'Socket_BATH_03', 'wall': 'East', 'offset': 0, 'kind': 'Fixed', 'passes': 'PlayerOnly'},  # ①
    ],
}
SVC = {  # 检修通道: bath -> open-air bath; the side door to the back yard (⑥)
    'roomId': 'Room_SVC', 'position': V(40, 0, -60), 'size': V(4, 4, 14), 'ceiling': True,
    'doors': [
        {'socketId': 'Socket_SVC_01', 'wall': 'South', 'offset': 0, 'kind': 'Fixed'},
        {'socketId': 'Socket_SVC_02', 'wall': 'North', 'offset': 0, 'kind': 'Fixed'},
        {'socketId': 'Socket_SVC_03', 'wall': 'West', 'offset': 3, 'kind': 'Fixed', 'passes': 'PlayerOnly'},  # ⑥
    ],
}
DESCENT = {  # 后山石阶: the ending walk (reaching it = chapter end)
    'roomId': 'Room_DESCENT', 'type': 'Exterior', 'position': V(-40, 0, 140), 'size': V(6, 6, 20), 'ceiling': False,
    'doors': [{'socketId': 'Socket_DESCENT_01', 'wall': 'North', 'offset': 0, 'kind': 'Fixed'}],
}

DAWN_CONNECTIONS = [
    ('Socket_BATHG_X', 'Socket_BATH_01'), ('Socket_BATH_02', 'Socket_SVC_01'), ('Socket_SVC_02', 'Socket_POND_W'),
    ('Socket_LEDGE_02', 'Socket_DESCENT_01'),
]


def pond(table):
    """table: 'dawn' (A empty, B full, float up, inlet open, hatch on) or 'dusk' (act-1 start: A full, hatch off)."""
    p = clone(POND_ALL)
    v = p['poolValves'][0]
    if table == 'dawn':
        v['full'] = 'Pool_B'
    else:
        v['full'] = 'Pool_A'
        a2.door([p], 'Socket_POND_H')['enabled'] = False
    return p


def water_level(table='dawn'):
    rooms = [clone(BATH), clone(SVC), pond(table), clone(LEDGE3), clone(DESCENT)]
    zones = [{'id': 'A3', 'rooms': ['Room_BATH', 'Room_SVC', 'Room_POND', 'Room_LEDGE', 'Room_DESCENT']}]
    if table == 'dusk':
        zones = [{'id': 'A1', 'rooms': ['Room_BATH', 'Room_SVC', 'Room_POND', 'Room_DESCENT']},
                 {'id': 'END', 'rooms': ['Room_LEDGE']}]
    return {
        'levelId': f'Draft_C6_Act3_{table}',
        'playerSpawn': {'position': V(74.5, 0, -40), 'yawDegrees': 90},   # Room_BATH, just inside BATH_01
        'abilities': {'scan': True, 'rotate': False, 'connect': True},
        'rooms': rooms,
        'zones': zones,
        'connections': [{'a': a, 'b': b} for a, b in DAWN_CONNECTIONS if a != 'Socket_BATHG_X'],
        'goal': {'roomId': 'Room_DESCENT', 'center': V(0, 0, 0), 'size': V(2, 2, 2)},
    }


# ---------------------------------------------------------------------------------------------------------------------
# Optional box line (ch2): BATHG plate -> west onto the ice -> BATHG_01 -> POND_R -> Deck_C beside the gallery
# ---------------------------------------------------------------------------------------------------------------------
def box_level():
    p = clone(POND_ALL)
    for k in ('platforms', 'pools', 'poolValves', 'poolInlets'):
        p.pop(k, None)
    p.pop('windows', None)
    p['doors'] = [d for d in p['doors'] if d['socketId'] in ('Socket_POND_W', 'Socket_POND_R')]
    p['doors'].append({'socketId': 'Socket_POND_T', 'wall': 'South', 'offset': 6, 'elevation': 0.9, 'kind': 'Fixed',
                       'powered': False})
    # proof-only plate: pressed exactly when the box stands on the deck against the gallery (spot POND_step). A tray
    # must sit on a floor face, so it is put on the room floor under the spot's footprint (Deck_C is a block above it);
    # the plate is driven by the sidecar spot declaration, not by contact.
    p['fixtures'].append({'id': 'Tray_STEP', 'type': 'Tray', 'face': 'Floor', 'center': V(-6, 0, -1), 'inner': 1.6,
                          'rim': 0.1, 'depth': 0.02,
                          'plate': {'id': 'Plate_STEP', 'powers': ['Socket_POND_T', 'Socket_TEST_01']}})
    bathg = clone(a2.BATHG)
    for d in bathg['doors']:
        d.pop('powered', None)
    bathg['fixtures'][0]['plate']['powers'] = []   # dawn table: the act-2 plate powers nothing
    test = {'roomId': 'Room_TEST', 'position': V(0, 0, 0), 'size': V(4, 4, 4), 'ceiling': True,
            'doors': [{'socketId': 'Socket_TEST_01', 'wall': 'North', 'offset': 0, 'kind': 'Fixed', 'powered': False}]}
    rooms = [clone(BATH), clone(SVC), p, bathg, test]
    return {
        'levelId': 'Draft_C6_Act3_Box',
        'playerSpawn': {'position': V(74.5, 0, -40), 'yawDegrees': 90},
        'abilities': {'scan': True, 'rotate': False, 'connect': True},
        'rooms': rooms,
        'zones': [{'id': 'A3', 'rooms': [r['roomId'] for r in rooms]}],
        'connections': [{'a': a, 'b': b} for a, b in DAWN_CONNECTIONS if 'LEDGE' not in a]
                       + [{'a': 'Socket_POND_T', 'b': 'Socket_TEST_01'}],
        'goal': {'roomId': 'Room_TEST', 'center': V(0, 0, 0), 'size': V(2, 2, 2)},
        'objectTraversal': True, 'slideSpeed': 3.0,
        'objects': [{'id': 'Box_1', 'type': 'Box', 'roomId': 'Room_BATHG', 'position': V(2.0, 0, -2), 'size': 1.0}],
    }


BOX_SIDECAR = {
    'model': 'ch2',
    'boxSpots': {'Box_1': {
        'start': 'BATHG_plate',
        'spots': {
            'BATHG_plate': spot('Room_BATHG', 2.0, -2.0),
            'BATHG_on_ice': spot('Room_BATHG', 0.0, -2.0),  # clear of the tray rim
            'POND_arr': {'room': 'Room_POND', 'center': [1.5, 1.4, 6.49]},
            # Issue #87: POND_R drops the box against the north wall (0.01 m), so nobody can stand north of it to
            # push it south. One push east from the deck west of it runs it into the gallery's west face instead.
            'POND_step': {'room': 'Room_POND', 'center': [2.5, 1.4, 6.49], 'plates': ['Plate_STEP']},
        },
        'pushes': [
            {'from': 'BATHG_plate', 'to': 'BATHG_on_ice'},
            {'from': 'POND_arr', 'to': 'POND_step'},
        ],
    }},
}


# ---------------------------------------------------------------------------------------------------------------------
# Side quest 「汤之仓库」 (①, zone A3S1) — Sandbox_SnowInn_Melt_01: steam -> the sealed hatch + the box's ice seat
# ---------------------------------------------------------------------------------------------------------------------
def steam_level(variant='level'):
    """汤之仓库, three puzzles (v0.2 §3.4; layout lead 定（用户授权）, 2026-12-04). One steam outlet (STOREF_01) feeds one
    door at a time (replacement semantics); melted ice stays melted.

    ① 前室 → 仓库: the store's entrance STORE_04 is sealed; steam into the store at STORE_01 (seen through the two
       windows) melts it.
    ② 仓库: a box frozen on a tall ice seat (1.9 m: out of reach, nobody pushes it off) above the tray whose plate
       powers the floor hatch STORE_02 to the cellar. Steam re-linked to STORE_03 melts the seat; the box drops onto
       the plate.
    ③ 地窖: two ices, one outlet. A second box on a tall seat (steam at STOREIN_02) at the head of an ice lane that
       runs through a low tunnel (1.25 m: a box fits, a player does not) to the red door STOREIN_03; the egg room's
       door STOREIN_04 is sealed (steam at STOREIN_05) and powered by the plate in the egg room, which only a box
       sliding in through STOREK_01 (ObjectOnly; seen through the cellar's east window) reaches. Link STOREIN_03 ↔
       STOREK_01 BEFORE pushing the box into the tunnel: pushed early it stops at the sealed membrane in the tunnel's
       tail, where nobody can reach it (zone reset). The box drops off its seat straight down (no slide), so the
       player pushes it once: concept "落到冰面上会接着滑" becomes "pushed onto the ice it keeps sliding".

    variant 'solver': the room model has no boxes on ice seats; the seat of ② is stood in for by an ice seal on the
    hatch (meltFrom STORE_03) and the box route of ③ is left to the PlayMode robot (its door keeps only the seal).
    """
    bath = clone(BATH)
    bath['doors'] = [d for d in bath['doors'] if d['socketId'] == 'Socket_BATH_03']
    fore = {  # 仓库前室: the steam outlet (red, steam); the store's door is sealed from the store side
        'roomId': 'Room_STOREF', 'position': V(100, 0, -40), 'size': V(6, 4, 6), 'ceiling': True,
        # Review v2 §2-2 (2026-12-10): the two windows line up with STORE_01 on the store's far (north) wall, and are
        # 2.2 m wide (x 100.0..102.2): from anywhere within 1 m of the anteroom's entrance the red door is in plain
        # sight through both panes (it was on the store's east wall, seen only along the inner window's edge).
        'windows': [{'wall': 'North', 'offset': 1.1, 'elevation': 1.0, 'width': 2.2, 'height': 1.4}],
        'doors': [{'socketId': 'Socket_STOREF_01', 'wall': 'West', 'offset': 0, 'kind': 'Reconfigurable', 'steam': True,
                   'passes': 'ObjectOnly'},   # a steam grate: nobody walks through the outlet (so ① needs the melt)
                  {'socketId': 'Socket_STOREF_02', 'wall': 'North', 'offset': -1.6, 'kind': 'Fixed'},
                  {'socketId': 'Socket_STOREF_03', 'wall': 'South', 'offset': 0, 'kind': 'Fixed',
                   'passes': 'PlayerOnly'}],
    }
    store = {  # 汤之仓库 (8 x 8: the box seat in the NW corner, the cellar hatch NE of the middle)
        'roomId': 'Room_STORE', 'position': V(100, 0, -31), 'size': V(8, 4, 8), 'ceiling': True,
        'windows': [{'wall': 'South', 'offset': 1.1, 'elevation': 1.0, 'width': 2.2, 'height': 1.4}],
        'doors': [{'socketId': 'Socket_STORE_01', 'wall': 'North', 'offset': 1.2, 'kind': 'Reconfigurable'},
                  {'socketId': 'Socket_STORE_02', 'wall': 'Floor', 'offset': 1.5, 'offsetZ': 1.5, 'up': 'North',
                   'kind': 'Fixed', 'powered': False},
                  {'socketId': 'Socket_STORE_03', 'wall': 'West', 'offset': -1.5, 'kind': 'Reconfigurable'},
                  {'socketId': 'Socket_STORE_04', 'wall': 'South', 'offset': -1.6, 'kind': 'Fixed'}],
        'fixtures': [{'id': 'Tray_STORE_1', 'type': 'Tray', 'face': 'Floor', 'center': V(-2.5, 0, 2.5), 'inner': 1.6,
                      'rim': 0.1, 'depth': 0.02, 'plate': {'id': 'Plate_STORE_1', 'powers': ['Socket_STORE_02']}}],
        'ice': [{'id': 'Ice_STORE_1', 'seal': 'Socket_STORE_04', 'meltFrom': ['Socket_STORE_01']},
                {'id': 'Ice_STORE_2', 'center': V(-2.5, SEAT_BASE, 2.5), 'size': V(1.2, SEAT_H, 1.2),
                 'meltFrom': ['Socket_STORE_03']}],
    }
    cellar = {  # 地窖 (below the store): ice lane along the south wall, low tunnel, the egg room's sealed door north
        'roomId': 'Room_STOREIN', 'position': V(100, -4.5, -31), 'size': V(8, 4, 8), 'ceiling': True,
        'windows': [{'wall': 'East', 'offset': 2, 'elevation': 1.0, 'width': 2.0, 'height': 1.4}],
        'doors': [{'socketId': 'Socket_STOREIN_01', 'wall': 'Ceiling', 'offset': 1.5, 'offsetZ': 1.5, 'up': 'North',
                   'kind': 'Fixed'},
                  {'socketId': 'Socket_STOREIN_02', 'wall': 'West', 'offset': 2, 'kind': 'Reconfigurable'},
                  {'socketId': 'Socket_STOREIN_03', 'wall': 'East', 'offset': -2.5, 'kind': 'Reconfigurable'},
                  {'socketId': 'Socket_STOREIN_04', 'wall': 'North', 'offset': 2, 'kind': 'Fixed', 'powered': False},
                  {'socketId': 'Socket_STOREIN_05', 'wall': 'North', 'offset': -2, 'kind': 'Reconfigurable'}],
        'iceFloors': [ice('IceF_STOREIN_1', (0.4, -2.5), (7.2, 1.2))],
        'fixtures': [block('TunnelRoof_STOREIN', (1.0, 1.25 + 0.15, -2.65), (4.0, 0.3, 2.7)),
                     block('TunnelWall_STOREIN', (1.5, 0.8, -1.05), (5.0, 1.6, 0.3))],
        'ice': [{'id': 'Ice_STOREIN_2', 'center': V(-2.6, 0, -2.5), 'size': V(1.2, SEAT_H, 1.2),
                 'meltFrom': ['Socket_STOREIN_02']},
                {'id': 'Ice_STOREIN_4', 'seal': 'Socket_STOREIN_04', 'meltFrom': ['Socket_STOREIN_05']}],
    }
    keep = {  # 内间 (egg room, east of the cellar): the box comes in through STOREK_01 and slides onto the plate
        'roomId': 'Room_STOREK', 'position': V(109, -4.5, -31), 'size': V(6, 4, 6), 'ceiling': True,
        'windows': [{'wall': 'West', 'offset': 2, 'elevation': 1.0, 'width': 1.6, 'height': 1.4}],
        'doors': [{'socketId': 'Socket_STOREK_01', 'wall': 'East', 'offset': 0, 'kind': 'Reconfigurable',
                   'passes': 'ObjectOnly'},
                  {'socketId': 'Socket_STOREK_02', 'wall': 'West', 'offset': -1.5, 'kind': 'Fixed'}],
        'iceFloors': [ice('IceF_STOREK_1', (1.5, 0), (3.0, 1.2))],
        'fixtures': [{'id': 'Tray_STOREK_1', 'type': 'Tray', 'face': 'Floor', 'center': V(-0.5, 0, 0), 'inner': 1.6,
                      'rim': 0.1, 'depth': 0.02, 'plate': {'id': 'Plate_STOREK_1', 'powers': ['Socket_STOREIN_04']}}],
    }
    objects = [{'id': 'Box_STORE', 'type': 'Box', 'roomId': 'Room_STORE', 'position': V(-2.5, SEAT_BASE + SEAT_H, 2.5),
                'size': 1.0},
               {'id': 'Box_STOREIN', 'type': 'Box', 'roomId': 'Room_STOREIN', 'position': V(-2.6, SEAT_H, -2.5),
                'size': 1.0}]
    lv = {
        'levelId': 'Draft_C6_Act3_Steam',
        'playerSpawn': {'position': V(85, 0, -40), 'yawDegrees': 90},
        'abilities': {'scan': True, 'rotate': False, 'connect': True},
        'objectTraversal': True,
        'slideSpeed': 3.0,
        'meltSeconds': 4.0,
        'rooms': [bath, fore, store, cellar, keep],
        'objects': objects,
        'zones': [{'id': 'A3', 'rooms': ['Room_BATH']},
                  {'id': 'A3S1', 'rooms': ['Room_STOREF', 'Room_STORE', 'Room_STOREIN', 'Room_STOREK']}],
        'connections': [{'a': 'Socket_BATH_03', 'b': 'Socket_STOREF_03'},
                        {'a': 'Socket_STOREF_02', 'b': 'Socket_STORE_04'},
                        {'a': 'Socket_STORE_02', 'b': 'Socket_STOREIN_01'},
                        {'a': 'Socket_STOREIN_04', 'b': 'Socket_STOREK_02'}],
        'goal': {'roomId': 'Room_STOREK', 'center': V(1.6, 0, -2.0), 'size': V(2, 2, 1.8)},
    }
    if variant == 'solver':
        lv['objects'] = []
        lv.pop('slideSpeed')
        for r in lv['rooms']:
            r.pop('iceFloors', None)
            r['fixtures'] = [fx for fx in r.get('fixtures', []) if fx.get('type') != 'Tray']
        st, ce = lv['rooms'][2], lv['rooms'][3]
        sock = {d['socketId']: d for r in lv['rooms'] for d in r['doors']}
        sock['Socket_STORE_02'].pop('powered')
        st['ice'][1] = {'id': 'Ice_STORE_2', 'seal': 'Socket_STORE_02', 'meltFrom': ['Socket_STORE_03']}
        sock['Socket_STOREIN_04'].pop('powered')
        ce['ice'] = [i for i in ce['ice'] if 'seal' in i]
    return lv


# ---------------------------------------------------------------------------------------------------------------------
# Side quest 「石灯之铃（下）」 (⑥, zone A3S6) — two lanterns, two plates, two gates in series (plates OR per door, so
# "both plates" = one gate each)
# ---------------------------------------------------------------------------------------------------------------------
def bell_level():
    svc = clone(SVC)
    svc['doors'] = [d for d in svc['doors'] if d['socketId'] == 'Socket_SVC_03']
    snow = {'center': V(0, 0, -1), 'size': V(16, 0, 10)}
    yard = {  # 后院
        'roomId': 'Room_BYARD', 'position': V(10, 0, -60), 'size': V(16, 4, 12), 'ceiling': True,
        'doors': [{'socketId': 'Socket_BYARD_01', 'wall': 'East', 'offset': 1.5, 'kind': 'Fixed', 'passes': 'PlayerOnly'},
                  {'socketId': 'Socket_BYARD_02', 'wall': 'South', 'offset': 5, 'kind': 'Fixed', 'powered': False}],
        'fixtures': [block('Veranda_BYARD', (0, 0.05, 5), (16, 0.1, 2)),
                     {'id': 'Tray_BYARD_1', 'type': 'Tray', 'face': 'Floor', 'center': V(-5, 0, 2.5), 'inner': 1.6,
                      'rim': 0.1, 'depth': 0.02,
                      'plate': {'id': 'Plate_BYARD_1', 'powers': ['Socket_BYARD_02', 'Socket_BVEST_01']}},
                     {'id': 'Tray_BYARD_2', 'type': 'Tray', 'face': 'Floor', 'center': V(5, 0, 2.5), 'inner': 1.6,
                      'rim': 0.1, 'depth': 0.02,
                      'plate': {'id': 'Plate_BYARD_2', 'powers': ['Socket_BVEST_02', 'Socket_BHUT_01']}}],
        'footprints': [{'id': 'FP_BYARD_1', 'lantern': V(-6, 0, -4.5), 'plate': 'Plate_BYARD_1', 'snow': snow},
                       {'id': 'FP_BYARD_2', 'lantern': V(6, 0, -4.5), 'plate': 'Plate_BYARD_2', 'snow': snow}],
    }
    vest = {'roomId': 'Room_BVEST', 'position': V(15, 0, -74), 'size': V(4, 4, 4), 'ceiling': True,
            'doors': [{'socketId': 'Socket_BVEST_01', 'wall': 'North', 'offset': 0, 'kind': 'Fixed', 'powered': False},
                      {'socketId': 'Socket_BVEST_02', 'wall': 'South', 'offset': 0, 'kind': 'Fixed',
                       'powered': False}]}
    # Puzzle 1 (v0.2 §3.4, added 2026-12-04, lead 定（用户授权）): 前院 — plate and gate far apart with an ice field
    # between the lantern and the plate. Ice is not snow (contract §6.1, 2026-12-04): the straight line breaks the trail
    # at the ice's edge (the ghost stops there, the gate stays shut); the walk round the ice (south, then up the east
    # side) records. The gate is on the far west wall, 12 m from the plate.
    front = {
        'roomId': 'Room_BFRONT', 'position': V(10, 0, -103), 'size': V(14, 4, 12), 'ceiling': True,
        'doors': [{'socketId': 'Socket_BFRONT_01', 'wall': 'East', 'offset': -3, 'kind': 'Fixed', 'passes': 'PlayerOnly'},
                  {'socketId': 'Socket_BFRONT_02', 'wall': 'West', 'offset': 3.5, 'kind': 'Fixed', 'powered': False}],
        'iceFloors': [ice('IceF_BFRONT_1', (0, 0), (7, 6))],
        'fixtures': [{'id': 'Tray_BFRONT_1', 'type': 'Tray', 'face': 'Floor', 'center': V(5, 0, 4), 'inner': 1.6,
                      'rim': 0.1, 'depth': 0.02, 'plate': {'id': 'Plate_BFRONT_1', 'powers': ['Socket_BFRONT_02']}}],
        'footprints': [{'id': 'FP_BFRONT_1', 'lantern': V(-5, 0, -4), 'plate': 'Plate_BFRONT_1'}],
    }
    hut = {'roomId': 'Room_BHUT', 'position': V(15, 0, -84), 'size': V(6, 4, 6), 'ceiling': True,
           'doors': [{'socketId': 'Socket_BHUT_01', 'wall': 'North', 'offset': 0, 'kind': 'Fixed', 'powered': False}]}
    return {
        'levelId': 'Draft_C6_Act3_Bell',
        'playerSpawn': {'position': V(40, 0, -57), 'yawDegrees': 270},
        'abilities': {'scan': True, 'rotate': False, 'connect': True},
        'footprintSpeed': 3.0,
        'rooms': [svc, front, yard, vest, hut],
        'zones': [{'id': 'A3', 'rooms': ['Room_SVC']},
                  {'id': 'A3S6', 'rooms': ['Room_BFRONT', 'Room_BYARD', 'Room_BVEST', 'Room_BHUT']}],
        'connections': [{'a': 'Socket_SVC_03', 'b': 'Socket_BFRONT_01'},
                        {'a': 'Socket_BFRONT_02', 'b': 'Socket_BYARD_01'},
                        {'a': 'Socket_BYARD_02', 'b': 'Socket_BVEST_01'},
                        {'a': 'Socket_BVEST_02', 'b': 'Socket_BHUT_01'}],
        'goal': {'roomId': 'Room_BHUT', 'center': V(0, 0, 0), 'size': V(2, 2, 2)},
    }


def _strip_passes(lv):
    """'passes' needs objectTraversal (act 1 §6.4); levels without boxes drop it (it only matters for boxes)."""
    if not lv.get('objectTraversal'):
        for r in lv['rooms']:
            for d in r.get('doors', []):
                d.pop('passes', None)
    return lv


def run(lv, sidecar, forbid=None, label=''):
    lv = _strip_passes(clone(lv))
    r = a1._level_with_auto_spots(lv, sidecar, forbid)
    print(f'-- {label or "baseline"}' + (f'  forbid={forbid}' if forbid else ''))
    solve.report(r)
    return r


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--dump')
    ap.add_argument('--only', choices=('water', 'dusk', 'box', 'steam', 'bell'))
    args = ap.parse_args(argv)
    if args.dump:
        for name, fn in (('water', water_level), ('dusk', lambda: water_level('dusk')), ('box', box_level),
                         ('steam', steam_level), ('bell', bell_level)):
            Path(f'{args.dump}.{name}.json').write_text(json.dumps(fn(), indent=2))
        Path(f'{args.dump}.box.solver.json').write_text(json.dumps(BOX_SIDECAR, indent=2))
        return 0
    if args.only in (None, 'water'):
        lv = water_level('dawn')
        run(lv, None, label='WATER LINE (dawn table): reflection -> gate back -> descent')
        for f in ('inlet', 'valve', 'connect:POND_H:LEDGE_01', 'traverse:SVC_03', 'traverse:BATH_03'):
            run(lv, None, forbid=f, label='water line necessity / isolation')
    if args.only in (None, 'dusk'):
        run(water_level('dusk'), None, label='DUSK TABLE: the gate back stays out of reach before act 3')
    if args.only in (None, 'box'):
        lv = box_level()
        run(lv, clone(BOX_SIDECAR), label='OPTIONAL BOX: bath entrance -> deck beside the gallery')
        run(lv, clone(BOX_SIDECAR), forbid='connect', label='box without CONNECT')
    if args.only in (None, 'steam'):
        lv = steam_level('solver')
        run(lv, None, label='SIDE 汤之仓库 puzzles 1-3 (room model; the box order of ③ is for the robot)')
        for f in ('connect', 'connect:STOREF_01:STORE_01', 'connect:STOREF_01:STORE_03', 'connect:STOREF_01:STOREIN_05'):
            run(lv, None, forbid=f, label='side 汤之仓库 necessity')
    if args.only in (None, 'bell'):
        lv = bell_level()
        run(lv, None, label='SIDE 石灯之铃（下） puzzles 1 + 2')
        run(lv, None, forbid='ring:FP_BFRONT_1', label='side bell without the front-yard lantern (puzzle 1)')
        run(lv, None, forbid='ring:FP_BYARD_2', label='side bell without the second lantern')
    return 0


if __name__ == '__main__':
    sys.exit(main())
