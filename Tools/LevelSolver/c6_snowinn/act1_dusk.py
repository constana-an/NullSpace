#!/usr/bin/env python3
"""Chapter 6 · Act 1 (dusk) solver DRAFT — `Documentation/GDD/c6/zones/Act1_Dusk_v0.1.md` §6.

Builds the act-1 rooms as in-memory level dicts (no JSON is written into Assets; the real `Level_C6_SnowInn.json` does
not exist yet) and runs `solve.analyze`. The solver cannot put ch2 boxes (needed for ice sliding) and chapter-6 water /
footprints in one model, so act 1 is proved as three variants, each assuming the other lines done (doc §6):

  * box   — box on Plate_LANE opens the exit (water assumed solved);
  * water — valve -> Float_B -> gallery (plate assumed held);
  * side  — the side quest zone A1S on its own.

For each: the baseline, each key action forbidden (independent experiments, wide height bound — ch6_model.set_bound),
and the side quest's entry forbidden (main line must stay solvable).

  /opt/miniconda3/bin/python3 Tools/LevelSolver/c6_snowinn/act1_dusk.py
  /opt/miniconda3/bin/python3 Tools/LevelSolver/c6_snowinn/act1_dusk.py --only box
  /opt/miniconda3/bin/python3 Tools/LevelSolver/c6_snowinn/act1_dusk.py --dump /tmp/act1   # writes the variant dicts

Draft status: geometry numbers follow the design doc §2; the box spot list is hand-declared (ch2 model) and only covers
the pushes the doc talks about — free pushing on the yard snow is NOT modelled (doc §6.3, robot review).
"""
import argparse
import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))

import solve  # noqa: E402
import ch6_slide  # noqa: E402

# Solver gap found by this draft (doc §6.4 #1): ch6_slide._thresholds_for_floor iterates every door of the room, and the
# solver lists standing-door faces as doors with wall 'Standing' -> KeyError. C# IceFloorLayout.Thresholds only walks
# room.doors (standing doors live in room.standingDoors), so a standing door never gets an ice threshold patch there.
# Until ch6_slide is fixed, skip those faces here (local patch, the shared module is untouched).
_orig_thresholds = ch6_slide._thresholds_for_floor


class _WallDoorsOnly:
    def __init__(self, room):
        self._room = room
        self.doors = [d for d in room.doors if d.wall in ch6_slide.NORMAL]

    def __getattr__(self, name):
        return getattr(self._room, name)


ch6_slide._thresholds_for_floor = lambda room, c, s: _orig_thresholds(_WallDoorsOnly(room), c, s)

# Solver gap (doc §6.4 #2): the ch2 model lists BOTH faces' membranes of a standing door as colliders for a box. The
# runtime (Ch6 contract §3.4) lets every body collide only with the face on its own side, so a box entering the back face
# is stopped by the front face's (PlayerOnly / sealed) membrane in the solver but not in the game. Local patch: drop the
# membrane of a standing-door face the box is behind (judged from the slide's current centre).
import numpy as _np  # noqa: E402
import ch2_model  # noqa: E402

_orig_slide_from = ch6_slide.SlideHelper.slide_from
_orig_collider_distance = ch6_slide.SlideHelper._collider_distance


def _slide_from(self, state, *args, **kw):
    self._act1_state = state
    return _orig_slide_from(self, state, *args, **kw)


def _collider_distance(self, colliders, center, half, direction, up):
    st = getattr(self, '_act1_state', None)
    kept = []
    for item in colliders:
        kind, sid = item[0], item[4]
        if st is not None and kind == 'membrane' and sid and self.l.doors[sid].wall == 'Standing':
            fr = self.l.frame(st, sid)
            if float(_np.dot(center - fr['center'], fr['normal'])) > 0:
                continue  # the box is behind this face: it only meets the other face's membrane
        kept.append(item)
    return _orig_collider_distance(self, kept, center, half, direction, up)


ch6_slide.SlideHelper.slide_from = _slide_from
ch6_slide.SlideHelper._collider_distance = _collider_distance

V = lambda x, y, z: {'x': x, 'y': y, 'z': z}  # noqa: E731


def block(bid, c, s):
    return {'id': bid, 'type': 'Block', 'center': V(*c), 'size': V(*s)}


def ice(iid, c, s):
    return {'id': iid, 'face': 'Floor', 'center': V(c[0], 0, c[1]), 'size': V(s[0], 0, s[1])}


# ---------------------------------------------------------------------------------------------------------------------
# Main zone
# ---------------------------------------------------------------------------------------------------------------------
GATE = {  # 山门前石阶 (spawn). The gate is a wall door in the north (cliff) wall — NOT a standing door: doc §4.1
    'roomId': 'Room_GATE', 'type': 'Exterior', 'position': V(0, 0, -40), 'size': V(12, 6, 12), 'ceiling': False,
    'doors': [{'socketId': 'Socket_GATE_01', 'wall': 'North', 'offset': 0, 'kind': 'Fixed'}],
}
LEDGE = {  # 山门背后的平台: the gate's other face (act 3 / ending). Its own room, so it is never auto-discovered.
    'roomId': 'Room_LEDGE', 'type': 'Exterior', 'position': V(0, 0, -120), 'size': V(12, 6, 12), 'ceiling': False,
    'doors': [{'socketId': 'Socket_LEDGE_01', 'wall': 'South', 'offset': 0, 'kind': 'Reconfigurable'}],
}

YARD_ZC = 2.0  # z of the yard's ice lane and of the lone gate TF_YARD
YARD = {
    'roomId': 'Room_YARD', 'type': 'Exterior', 'position': V(0, 0, 0), 'size': V(20, 6, 20), 'ceiling': False,
    'doors': [
        {'socketId': 'Socket_YARD_S', 'wall': 'South', 'offset': 0, 'kind': 'Fixed'},
        {'socketId': 'Socket_YARD_W', 'wall': 'West', 'offset': YARD_ZC, 'kind': 'Reconfigurable'},
        {'socketId': 'Socket_YARD_E', 'wall': 'East', 'offset': YARD_ZC, 'kind': 'Reconfigurable'},
        {'socketId': 'Socket_YARD_N', 'wall': 'North', 'offset': 6, 'kind': 'Fixed'},
        {'socketId': 'Socket_YARD_SW', 'wall': 'South', 'offset': -6, 'kind': 'Fixed', 'passes': 'PlayerOnly'},
    ],
    'standingDoors': [{
        'id': 'TF_YARD', 'center': V(0, 0, YARD_ZC), 'facing': 'East',
        'front': {'socketId': 'Socket_YARD_TFF', 'kind': 'Fixed', 'passes': 'PlayerOnly'},  # 暖帘: boxes stop here
        'back': {'socketId': 'Socket_YARD_TFB', 'kind': 'Fixed'},
    }],
    'fixtures': [  # lane curbs stop 1.6 m short of the gate (standing-door clear space)
        # x in [1.6, 8.8]: 1.6 m clear of the gate (standing-door clear space), 1.2 m clear of the yard walls (exit box
        # of YARD_W / YARD_E is 0.05-0.95 m in front of the wall: a curb there blocks every arrival, first draft did)
        block('Curb_YARD_WN', (-5.2, 0.3, YARD_ZC + 0.75), (7.2, 0.6, 0.3)),
        block('Curb_YARD_WS', (-5.2, 0.3, YARD_ZC - 0.75), (7.2, 0.6, 0.3)),
        block('Curb_YARD_EN', (5.2, 0.3, YARD_ZC + 0.75), (7.2, 0.6, 0.3)),
        block('Curb_YARD_ES', (5.2, 0.3, YARD_ZC - 0.75), (7.2, 0.6, 0.3)),
    ],
    'iceFloors': [ice('IceF_YARD_1', (0, YARD_ZC), (20, 1.2))],
}

HALL = {  # 大堂：the box room. HALL_01 is PlayerOnly (暖帘), so the box leaves only through the red door HALL_02
    'roomId': 'Room_HALL', 'position': V(40, 0, 0), 'size': V(10, 4.5, 8), 'ceiling': True,
    'doors': [
        {'socketId': 'Socket_HALL_01', 'wall': 'West', 'offset': 0, 'kind': 'Fixed', 'passes': 'PlayerOnly'},
        {'socketId': 'Socket_HALL_02', 'wall': 'East', 'offset': -2, 'kind': 'Reconfigurable'},
    ],
    'iceFloors': [ice('IceF_HALL_1', (1.5, -2.0), (7.0, 1.2))],
}

LANE = {  # 冰槽回廊：from the lone gate's back face; ice to the plate that powers the act exit
    'roomId': 'Room_LANE', 'position': V(40, 0, 20), 'size': V(14, 4, 6), 'ceiling': True,
    'doors': [{'socketId': 'Socket_LANE_01', 'wall': 'West', 'offset': 0, 'kind': 'Fixed'}],
    'fixtures': [{'id': 'Tray_LANE', 'type': 'Tray', 'face': 'Floor', 'center': V(4.0, 0, 0), 'inner': 1.6,
                  'rim': 0.1, 'depth': 0.02,
                  'plate': {'id': 'Plate_LANE', 'powers': ['Socket_POND_UP', 'Socket_UP_01']}}],
    'iceFloors': [ice('IceF_LANE_1', (-1.75, 0.0), (10.5, 1.2))],
}

POND = {  # 庭池：Sandbox_SnowInn_Water_01 Room_H geometry without the inlet / hatch / screen
    'roomId': 'Room_POND', 'type': 'Exterior', 'position': V(0, 0, 40), 'size': V(16, 6, 14), 'ceiling': False,
    'doors': [
        {'socketId': 'Socket_POND_S', 'wall': 'South', 'offset': -6, 'elevation': 0.9, 'kind': 'Fixed'},
        {'socketId': 'Socket_POND_UP', 'wall': 'North', 'offset': 5.5, 'elevation': 2.5, 'kind': 'Fixed',
         'powered': False},
    ],
    'fixtures': [
        block('Deck_S', (0, 0.45, -5), (16, 0.9, 4)),
        block('Deck_N', (-5.5, 0.45, 5.5), (5, 0.9, 3)),
        block('Deck_C', (0, 0.45, 2), (6, 0.9, 10)),
        block('Deck_E', (5.5, 0.45, -1.25), (5, 0.9, 3.5)),
        block('Gallery', (5.5, 1.25, 5.75), (5, 2.5, 2.5)),
    ],
    'platforms': [{'id': 'Float_B', 'center': V(4.5, 0, 3.15), 'size': V(2.6, 0.9, 2.5), 'axis': 'Y',
                   'stops': [0, 0.7], 'speed': 0.25}],
    'pools': [
        {'id': 'Pool_A', 'center': V(-5.5, 0, 0.5), 'size': V(5, 0.9, 7), 'fullLevel': 0.8},
        {'id': 'Pool_B', 'center': V(5.5, 0, 2.5), 'size': V(5, 0.9, 4), 'fullLevel': 0.8, 'floats': ['Float_B']},
    ],
    'poolValves': [{'id': 'Valve_POND', 'position': V(0, 1.8, -6.6), 'pools': ['Pool_A', 'Pool_B'],
                    'full': 'Pool_A', 'seconds': 4}],
}

UP = {  # 二层回廊：act-2 start; reaching it = leaving act 1 (time change)
    'roomId': 'Room_UP', 'position': V(0, 2.5, 60), 'size': V(10, 4, 6), 'ceiling': True,
    'doors': [{'socketId': 'Socket_UP_01', 'wall': 'South', 'offset': 0, 'kind': 'Fixed', 'powered': False}],
}

# ---------------------------------------------------------------------------------------------------------------------
# Side quest 「石灯之铃（上）」 — its own zone; Sandbox_SnowInn_Footprints_01 Room_Y geometry
# ---------------------------------------------------------------------------------------------------------------------
SIDE = {
    'roomId': 'Room_SIDE', 'position': V(-40, 0, 0), 'size': V(14, 4, 12), 'ceiling': True,
    'doors': [
        # West wall, on the snow: on the north wall the arrival exit box overlapped the 0.1 m veranda (first draft)
        {'socketId': 'Socket_SIDE_01', 'wall': 'West', 'offset': 0, 'kind': 'Fixed', 'passes': 'PlayerOnly'},
        {'socketId': 'Socket_SIDE_02', 'wall': 'South', 'offset': 4, 'kind': 'Fixed', 'powered': False},
    ],
    'fixtures': [
        block('Veranda_SIDE', (0, 0.05, 5), (14, 0.1, 2)),
        {'id': 'Tray_SIDE', 'type': 'Tray', 'face': 'Floor', 'center': V(5, 0, 2.8), 'inner': 1.6, 'rim': 0.1,
         'depth': 0.02, 'plate': {'id': 'Plate_SIDE', 'powers': ['Socket_SIDE_02', 'Socket_SHED_01']}},
    ],
    'footprints': [{'id': 'FP_SIDE_1', 'lantern': V(-5, 0, -4), 'plate': 'Plate_SIDE',
                    'snow': {'center': V(0, 0, -1), 'size': V(14, 0, 10)}}],
}
SHED = {
    'roomId': 'Room_SHED', 'position': V(-36, 0, -14), 'size': V(6, 4, 6), 'ceiling': True,
    'doors': [{'socketId': 'Socket_SHED_01', 'wall': 'North', 'offset': 0, 'kind': 'Fixed', 'powered': False}],
}

MAIN_ROOMS = ['Room_GATE', 'Room_YARD', 'Room_HALL', 'Room_LANE', 'Room_POND', 'Room_UP', 'Room_LEDGE']
SIDE_ROOMS = ['Room_SIDE', 'Room_SHED']


def _strip_water(room):
    """Variant for the box-line proof: same room without pools / float (ch2 boxes and ch6 water cannot share a model)."""
    r = json.loads(json.dumps(room))
    for k in ('platforms', 'pools', 'poolValves'):
        r.pop(k, None)
    return r


def level(variant='box'):
    """variant: 'box'  = main zone, box line only (the exit door is reached from the deck: water assumed done);
                'water' = main zone, water line only (no box; the exit door is assumed powered);
                'side' = the side quest zone on its own (goal Room_SHED)."""
    rooms = json.loads(json.dumps([GATE, YARD, HALL, LANE, POND, UP, LEDGE, SIDE, SHED]))
    objects = [{'id': 'Box_1', 'type': 'Box', 'roomId': 'Room_HALL', 'position': V(-3.0, 0, -2.0), 'size': 1.0}]
    goal = 'Room_UP'
    if variant == 'box':
        pond = _strip_water(POND)
        for d in pond['doors']:
            if d['socketId'] == 'Socket_POND_UP':
                d['elevation'] = 0.9  # water line assumed solved: the exit is level with the deck
        for f in pond['fixtures']:
            if f['id'] == 'Gallery':
                f['center'], f['size'] = V(5.5, 0.45, 5.75), V(5, 0.9, 2.5)
        rooms = json.loads(json.dumps([GATE, YARD, HALL, LANE, pond, UP, LEDGE, SIDE, SHED]))
    elif variant == 'water':
        objects = []
        rooms = [json.loads(json.dumps(r)) for r in rooms]
        for r in rooms:
            r.pop('iceFloors', None)
            for d in r.get('doors', []):
                if d['socketId'] in ('Socket_POND_UP', 'Socket_UP_01'):
                    d['powered'] = True  # plate assumed held by the box (box-line proof)
            r['fixtures'] = [f for f in r.get('fixtures', []) if f['id'] != 'Tray_LANE']
    elif variant == 'side':
        objects, goal = [], 'Room_SHED'
        rooms = [json.loads(json.dumps(r)) for r in rooms]
        for r in rooms:
            r.pop('iceFloors', None)
            r['fixtures'] = [f for f in r.get('fixtures', []) if f['id'] != 'Tray_LANE']
            for d in r.get('doors', []):
                if d['socketId'] in ('Socket_POND_UP', 'Socket_UP_01'):
                    d['powered'] = True
    lv = {
        'levelId': 'Draft_C6_Act1_Dusk',
        'playerSpawn': {'position': V(0, 0, -43), 'yawDegrees': 0},  # GATE landing (world), facing the gate front
        'abilities': {'scan': True, 'rotate': False, 'connect': True},
        'rooms': rooms,
        'zones': [
            {'id': 'A1', 'rooms': MAIN_ROOMS},
            {'id': 'A1S', 'rooms': SIDE_ROOMS},
        ],
        'connections': [
            {'a': 'Socket_GATE_01', 'b': 'Socket_YARD_S'},
            {'a': 'Socket_YARD_TFF', 'b': 'Socket_HALL_01'},
            {'a': 'Socket_YARD_TFB', 'b': 'Socket_LANE_01'},
            {'a': 'Socket_YARD_N', 'b': 'Socket_POND_S'},
            {'a': 'Socket_POND_UP', 'b': 'Socket_UP_01'},
            {'a': 'Socket_YARD_SW', 'b': 'Socket_SIDE_01'},
            {'a': 'Socket_SIDE_02', 'b': 'Socket_SHED_01'},
        ],
        'goal': {'roomId': goal, 'center': V(0, 0, 0), 'size': V(2, 2, 2)},
    }
    if variant == 'water':
        # Solver gap #3 (doc §6.4): a wall door whose sill is 2.5 m up counts as HighWall = never enterable, even from
        # the gallery. Goal = standing on the gallery in front of the exit door instead.
        lv['goal'] = {'roomId': 'Room_POND', 'center': V(5.5, 2.5, 5.75), 'size': V(2, 2, 2)}
    if variant != 'box':  # 'passes' needs objectTraversal (no boxes in these variants)
        for r in lv['rooms']:
            for d in r.get('doors', []):
                d.pop('passes', None)
            for sd in r.get('standingDoors', []):
                for k in ('front', 'back'):
                    sd[k].pop('passes', None)
    if variant == 'box':
        lv.update({'objectTraversal': True, 'slideSpeed': 3.0, 'objects': objects})
        for r in lv['rooms']:
            if r['roomId'] == 'Room_SIDE':
                r.pop('footprints')
    else:
        lv['footprintSpeed'] = 3.0
        if variant == 'water':
            for r in lv['rooms']:
                if r['roomId'] == 'Room_SIDE':
                    r.pop('footprints')
    return lv


def spot(room, x, z, plates=None):
    s = {'room': room, 'center': [x, 0.5, z]}
    if plates:
        s['plates'] = plates
    return s


# Box_1 spots (room-local centres). Only the pushes the design names; see doc §6.3.
SIDECAR = {
    'model': 'ch2',
    'boxSpots': {'Box_1': {
        'start': 'HALL_start',
        'spots': {
            'HALL_start': spot('Room_HALL', -3.0, -2.0),
            'HALL_on_ice': spot('Room_HALL', -2.0, -2.0),
            'HALL_east': spot('Room_HALL', 4.5, -2.0),
            'HALL_west': spot('Room_HALL', -4.0, -2.0),
            'HALL_door_W': spot('Room_HALL', -4.0, 0.0),
            'YARD_east': spot('Room_YARD', 9.5, YARD_ZC),
            'YARD_west': spot('Room_YARD', -9.5, YARD_ZC),
            'LANE_plate': spot('Room_LANE', 4.0, 0.0, ['Plate_LANE']),
        },
        'pushes': [
            {'from': 'HALL_start', 'to': 'HALL_on_ice'},
            {'from': 'HALL_east', 'via': 'Socket_HALL_02'},
            {'from': 'YARD_east', 'via': 'Socket_YARD_E'},
            {'from': 'YARD_west', 'via': 'Socket_YARD_W'},
            {'from': 'HALL_door_W', 'via': 'Socket_HALL_01'},
        ],
    }},
    'notes': 'Draft. HALL trough is walled, so the box leaves HALL only through HALL_02 (or HALL_01 after arriving '
             'through the lone gate front). Free pushing on the yard snow is not modelled.',
}


AUTO_SPOTS = []  # settled positions the slide model produced that the hand list missed (printed; no pushes from them)


def _level_with_auto_spots(lv, sidecar, forbid):
    """Build + analyze; every 'undeclared settled spot' error adds that spot (named AUTO_n) and retries."""
    import re
    for _ in range(40):
        try:
            L = solve.Level(lv, sidecar=sidecar)
            return solve.analyze(L, max_solutions=2, forbid=forbid)
        except ValueError as e:
            m = re.search(r"(\w+): undeclared settled spot in (\w+) at \[([-\d.e]+), ([-\d.e]+), ([-\d.e]+)\]", str(e))
            if not m or sidecar is None:
                raise
            bid, room, x, y, z = m.group(1), m.group(2), *map(float, m.group(3, 4, 5))
            name = f'AUTO_{len(AUTO_SPOTS) + 1}'
            sidecar['boxSpots'][bid]['spots'][name] = {'room': room, 'center': [round(x, 4), round(y, 4), round(z, 4)]}
            AUTO_SPOTS.append((name, room, round(x, 3), round(z, 3)))
    raise RuntimeError('too many undeclared spots')


def run(lv, sidecar, forbid=None, label=''):
    r = _level_with_auto_spots(lv, sidecar, forbid)
    print(f'-- {label or "baseline"}' + (f'  forbid={forbid}' if forbid else ''))
    solve.report(r)
    return r


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--dump', help='write the three variant dicts next to this path and exit')
    ap.add_argument('--only', choices=('box', 'water', 'side'))
    args = ap.parse_args(argv)
    if args.dump:
        for v in ('box', 'water', 'side'):
            Path(f'{args.dump}.{v}.json').write_text(json.dumps(level(v), indent=2))
        Path(f'{args.dump}.box.solver.json').write_text(json.dumps(SIDECAR, indent=2))
        return 0
    if args.only in (None, 'box'):
        lv = level('box')
        run(lv, SIDECAR, label='BOX LINE: box on Plate_LANE opens the exit (water assumed)')
        for f in ('connect', 'box', 'connect:HALL_02:YARD_W', 'box-via:YARD_TFB', 'traverse:YARD_TFB',
                  'traverse:YARD_SW'):
            run(lv, SIDECAR, forbid=f, label='box line necessity / isolation')
        if AUTO_SPOTS:
            print('auto-declared settled spots (no onward pushes modelled):', AUTO_SPOTS)
    if args.only in (None, 'water'):
        lv = level('water')
        run(lv, None, label='WATER LINE: valve -> Float_B -> gallery exit (plate assumed)')
        for f in ('valve', 'traverse:YARD_SW'):
            run(lv, None, forbid=f, label='water line necessity / isolation')
    if args.only in (None, 'side'):
        lv = level('side')
        run(lv, None, label='SIDE QUEST: footprints -> gate -> shed')
        run(lv, None, forbid='ring', label='side quest without the bell')
    return 0


if __name__ == '__main__':
    sys.exit(main())
