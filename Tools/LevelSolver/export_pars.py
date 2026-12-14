#!/usr/bin/env python3
"""Export minimum PuzzleDirector moves, rather than the solver's abstract steps."""
import argparse
from collections import deque
import json
from pathlib import Path
import sys

from solve import Level

ROOT = Path(__file__).resolve().parents[2]
OUTPUT = ROOT / 'Assets/_Project/Resources/LevelPars.json'
# Ch5 M4 (user 2026-11-22): a SCALE and a mirror turn are one move each; alignments (reveal) are not.
COUNTED = {'rotate', 'connect', 'fold', 'cut', 'scale', 'mirror'}

# Successful verb commits in the main Run() routes in Scripts/Puzzles/*Autoplay*.cs.
# Walking, pushing, traversing and rejected attempts never increment these counters.
AUTOPLAY = {
    'Level_01_Entry': 0, 'Level_02_Rotation': 1, 'Level_03_Connection': 2,
    'Level_04_Gravity': 3, 'Level_05_Recursion': 2, 'Level_06_Outside': 5,
    'Level_C1_B1_BurnTheBridge': 3, 'Level_C1_B2_TheRelay': 3,
    'Level_C1M_05_Parcel': 2, 'Level_C1M_A2_BoxOnly': 0, 'Level_C1M_B1_Dump': 1, 'Level_C1M_C1_Conveyor': 2,
    'Level_C1M_02_ShedHall': 0, 'Level_C1M_07_WayBack': 0, 'Level_C1M_09_Penrose': 0, 'Level_C1M_C2_ThreeCorners': 0,
    'Level_C2_T1_Parcel': 0, 'Level_C2_T2_Chute': 0, 'Level_C2_T3_Handoff': 2,
    'Level_C2_A1_BoxOnly': 1, 'Level_C2_A2_TwoSizes': 1,
    'Level_C2_B1_Dump': 1, 'Level_C2_B2_TwoTurns': 3,
    'Level_C2_C1_Conveyor': 0, 'Level_C2_C2_DoubleBack': 2,
    'Level_C2_F1_Tipping': 4, 'Level_C2_F2_SortingOffice': 4,
    'Level_C3_T1_FirstCrease': 2, 'Level_C3_T2_SelfFold': 2, 'Level_C3_T3_TwoTickets': 3,
    'Level_C3_A1_Crosswise': 3, 'Level_C3_A2_Gimbal': 5,
    'Level_C3_B1_LightRoute': 2, 'Level_C3_B2_ShadowPlay': 2,
    'Level_C3_C1_MeasureTwice': 3, 'Level_C3_C2_PaperWeight': 2,
    'Level_C4_School': 10, 'Level_C5_Monument': 14, 'Level_C6_SnowInn': 6, 'Level_C7_Opera': 4,
    'Level_ParadoxSanctuary': 0, 'Level_C8_BorrowedScenery': 11,
}

FALLBACK = {
    'Level_ParadoxSanctuary': 'authored walk to the bell; pulling the curtain is not a puzzle move',
    'Level_C8_BorrowedScenery': 'garden autoplay: eight loans, two returns and one miniature turn; '
                                 'the room graph does not model physical projections',
    'Level_C7_Opera': 'the main route commits one rotate and three connects in the theatre; '
                      'the painted door leads to a walking route in a separate scene',
    'Level_C1M_07_WayBack': 'impossible space #5: walk + push only (no verbs); box pushes through standing doors need a '
                            'sidecar the model has no landing for; main route = LevelC1M07Autoplay',
    'Level_C1M_09_Penrose': 'impossible space #2: the goal door is on a ledge in the start room (room state cannot hold '
                            'player height); walk only, no verbs; main route = LevelC1M09Autoplay',
    'Level_C1M_A2_BoxOnly': 'impossible space #2, box version: walk + push only (rotate / connect off); the box rides the '
                            'BOX ONLY loop to the 4F ledge and the player arrives there through M (room state cannot hold '
                            'player or box height); main route = LevelC1MA2Autoplay',
    'Level_C1M_B1_Dump': 'the player holds Plate_U to open the hatch under the box, which falls through the sideways '
                         'chute C onto Plate_E; a player-held plate and the chute fall are outside the ch2 model; '
                         'main route = LevelC1MB1Autoplay (rotate 1)',
    'Level_C1M_C2_ThreeCorners': 'impossible space #4: walk + push only (no verbs); the box route round three corridors '
                                 'is proved by LevelC1MC2Autoplay',
    'Level_04_Gravity': 'pose-dependent pushing and tray capture are outside the legacy model',
    'Level_05_Recursion': 'goal is an elevated ledge in an already reachable room; needs mid-air reconnect',
    'Level_06_Outside': 'exterior goal and side gravity are outside the model '
                        '(Documentation/GDD/c1m/Level_06_Outside.json variant: minimum 5 = rotate 2 + connect 3)',
    'Level_C3_T2_SelfFold': 'self-fold reaches an elevated ledge; room state cannot represent player height',
    'Level_C4_School': 'one big zoned level; proven zone by zone, the whole-level search is outside the budget',
    'Level_C5_Monument': 'one big zoned level (whole-level search > 70 min before the wings); zones proven one by one; '
                         'par = main route: hub mirror 6 + W rotate 1 + E scale 5 / connect 1 + D mirror 2 + N scale 2 / mirror 2',
    'Level_C6_SnowInn': 'one big level in three acts (water, standing doors, ice, boxes outside the room model); acts proven '
                        'one by one by Tools/LevelSolver/c6_snowinn; par = main route: connect HALL_02, COURT_N, BATHG_01, '
                        'LEDGE_01 + FLIP rotate +90 / -90 (valves and the inlet are not moves)',
}


def level_ids():
    chapters = json.loads((ROOT / 'Assets/_Project/Resources/Chapters.json').read_text())
    ids = {level for chapter in chapters['chapters'] for level in chapter['levels']}
    folder = ROOT / 'Assets/_Project/Data/Levels'
    ids.update(p.stem for pattern in ('Level_C2_*.json', 'Level_C3_*.json') for p in folder.glob(pattern))
    return sorted(ids)


def minimum_moves(level, cap=250000):
    """0–1 BFS: verbs cost one; all other model transitions cost zero.

    Counting verbs on an ordinary shortest-step route is insufficient: a longer
    walk/push route may use fewer moves. Stop only when a goal is dequeued at its
    settled minimum cost. Never silently publish a capped search as a minimum.
    """
    start = level.initial()
    costs = {start: 0}
    pending = deque([(start, 0)])
    while pending:
        state, cost = pending.popleft()
        if costs[state] != cost:
            continue
        if state.room == level.goal:
            return cost
        for action, target in level.moves(state):
            weight = int(action[0] in COUNTED)
            candidate = cost + weight
            if candidate >= costs.get(target, sys.maxsize):
                continue
            costs[target] = candidate
            if len(costs) > cap:
                raise ValueError(f'search exceeded {cap} states; minimum unknown')
            item = target, candidate
            if weight:
                pending.append(item)
            else:
                pending.appendleft(item)
    raise ValueError('no solution in the discrete model')


def generate():
    rows = []
    print('level | par | source | solver minimum | autoplay main', flush=True)
    for level_id in level_ids():
        if level_id in FALLBACK:
            par, source, solver = AUTOPLAY[level_id], 'autoplay', 'unmodelled'
        else:
            try:
                par = minimum_moves(Level(ROOT / 'Assets/_Project/Data/Levels' / (level_id + '.json')))
            except ValueError as error:
                raise ValueError(f'{level_id}: {error}') from error
            source, solver = 'solver', str(par)
        rows.append(dict(levelId=level_id, parMoves=par, source=source))
        main = AUTOPLAY.get(level_id)
        finding = '  FEWER THAN AUTOPLAY' if source == 'solver' and main is not None and par < main else ''
        print(f'{level_id} | {par} | {source} | {solver} | {main}{finding}', flush=True)
        if level_id in FALLBACK:
            print(f'  fallback: {FALLBACK[level_id]}', flush=True)
    return json.dumps(dict(levels=rows), indent=2) + '\n'


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check', action='store_true', help='fail if LevelPars.json is missing or stale')
    args = parser.parse_args()
    try:
        content = generate()
    except (ValueError, KeyError) as error:
        print(error, file=sys.stderr)
        return 2
    if args.check:
        if not OUTPUT.exists() or OUTPUT.read_text() != content:
            print('LevelPars.json is stale; run Tools/LevelSolver/export_pars.py', file=sys.stderr)
            return 1
    else:
        OUTPUT.write_text(content)
    return 0


if __name__ == '__main__':
    sys.exit(main())
