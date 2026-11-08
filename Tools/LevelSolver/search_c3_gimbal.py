#!/usr/bin/env python3
"""Enumerate Gimbal's 24 poses and search rotation-only routes; solve.py proves the full graph."""
from collections import deque
from copy import deepcopy
import json
from pathlib import Path

from physical_model import LevelModel
from pose24 import turn


def rotation_routes(axes, view_poses, fold_panel):
    queue = deque([(0, False, ())])
    distance = {(0, False): 0}
    routes = []
    while queue:
        pose, knows_exit, path = queue.popleft()
        if routes and len(path) > len(routes[0]):
            break
        if knows_exit and fold_panel.departable(pose):
            routes.append(path)
            continue
        for axis in axes:
            for direction in (1, -1):
                target = turn(pose, axis, direction)
                state = (target, knows_exit or target in view_poses)
                length = len(path) + 1
                if length <= distance.get(state, float('inf')):
                    distance[state] = length
                    queue.append((*state, path + (axis + ('+' if direction == 1 else '-'),)))
    return routes


def main():
    path = Path(__file__).resolve().parents[2] / 'Documentation/GDD/c3/Level_C3_A2_Gimbal.json'
    raw = json.loads(path.read_text())
    model = LevelModel(raw)
    cube = model.by_id['Room_T']
    assert cube.pose == 0 and cube.axes == ('X', 'Z')
    paths = {0: ()}
    iter_order = deque([0])
    while iter_order:
        pose = iter_order.popleft()
        for axis in cube.axes:
            for direction in (1, -1):
                target = turn(pose, axis, direction)
                if target not in paths:
                    paths[target] = paths[pose] + (axis + ('+' if direction == 1 else '-'),)
                    iter_order.append(target)
    assert len(paths) == 24
    print('poses=24')
    seen, witness = model.visible(model.by_id['Room_E'], model.doors['Socket_T_f1'], False, True)
    assert seen
    print('E->T_f1 pose=0 visible; eye=' + str(witness[0].round(3).tolist()))
    view_poses = set()
    for pose in sorted(paths):
        if not model.doors['Socket_T_02'].departable(pose):
            continue
        candidate = deepcopy(raw)
        next(r for r in candidate['rooms'] if r['roomId'] == 'Room_T')['rotation']['initialTurns'] = list(paths[pose])
        posed = LevelModel(candidate)
        observer, exit_panel = posed.by_id['Room_O'], posed.doors['Socket_X_f1']
        claim, witness = posed.visible(observer, exit_panel, False, True)
        status = 'visible' if claim else ('AMBIGUOUS' if posed.visible(observer, exit_panel, True) else 'hidden')
        assert status != 'AMBIGUOUS', (pose, status)
        if claim:
            view_poses.add(pose)
        print(f'pose={pose} T_02=FloorHatch T_f1={posed.doors["Socket_T_f1"].door_class()} O->X_f1={status}')
        if witness:
            print('  eye=' + str(witness[0].round(3).tolist()) + ' dir=' + str(witness[1].round(6).tolist()))
    assert view_poses == {22, 23}
    panel = model.doors['Socket_T_f1']
    routes = rotation_routes(cube.axes, view_poses, panel)
    assert len(routes) == 2 and all(len(route) == 3 for route in routes)
    print(f'shortest-rotations=3 rotation-routes={len(routes)}')
    for route in routes:
        print('  ' + ' '.join(route))
    for forbidden in cube.axes:
        assert not rotation_routes(tuple(a for a in cube.axes if a != forbidden), view_poses, panel)
        print(f'forbid rotate:T:{forbidden}: UNSOLVABLE')


if __name__ == '__main__':
    main()
