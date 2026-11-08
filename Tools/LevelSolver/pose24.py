"""RoomPose's stable BFS numbering; integer matrices avoid quaternion rounding."""
import numpy as np

QUARTER = {
    'X': np.array(((1, 0, 0), (0, 0, -1), (0, 1, 0))),
    'Y': np.array(((0, 0, 1), (0, 1, 0), (-1, 0, 0))),
    'Z': np.array(((0, -1, 0), (1, 0, 0), (0, 0, 1))),
}


def key(matrix):
    return tuple(matrix.flat)


ALL24 = [np.eye(3, dtype=int)]
INDEX = {key(ALL24[0]): 0}
for pose in ALL24:
    for quarter in QUARTER.values():
        matrix = quarter @ pose
        if key(matrix) not in INDEX:
            INDEX[key(matrix)] = len(ALL24)
            ALL24.append(matrix)
for matrix in ALL24:
    matrix.flags.writeable = False
ALL24 = tuple(ALL24)
TURNS = {(i, axis, direction): INDEX[key((q if direction == 1 else q.T) @ pose)]
         for i, pose in enumerate(ALL24) for axis, q in QUARTER.items() for direction in (1, -1)}


def turn(index, axis, direction=1):
    return TURNS[index, axis.upper(), direction]


def initial(rotation):
    axes = rotation.get('allowedAxes') or []
    steps = rotation.get('initialTurns') or []
    count = rotation.get('initialQuarterTurns', 0)
    if steps and count:
        raise ValueError('initialTurns and nonzero initialQuarterTurns are mutually exclusive')
    if not steps and count:
        steps = [axes[0] + '+'] * (count % 4)
    pose = 0
    for step in steps:
        if len(step) != 2 or step[0].upper() not in [a.upper() for a in axes] or step[1] not in '+-':
            raise ValueError(f'Invalid initial turn {step!r}')
        pose = turn(pose, step[0], 1 if step[1] == '+' else -1)
    return pose
