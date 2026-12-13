"""Emit a V14 30 fps film route, or its unrecorded 60 Hz timing counterpart."""
import argparse
import json
import math
from pathlib import Path
import subprocess
import sys

HERE = Path(__file__).resolve().parent


def hall(timing):
    source = subprocess.check_output([sys.executable, str(HERE / 'hall-pass.py')])
    steps = []
    for step in json.loads(source)['steps']:
        steps.append(step)
        # hall-pass advances a frame per angle. Preserve the original path at 60 Hz.
        if timing and step.startswith('look '):
            steps.append(step)
    return steps


def school(timing):
    fps = 60 if timing else 30
    steps = json.loads((HERE / 'v14_turn.json').read_text())['steps']
    steps = steps[:steps.index('shot afterX') + 1]
    if timing:
        steps = [step for step in steps if not step.startswith('shot ')]

    def pan(yaw, pitch, end, tilt, seconds):
        n = round(seconds * fps)
        for i in range(1, n + 1):
            a = .5 - .5 * math.cos(math.pi * i / n)
            steps.append(f'look {yaw + (end-yaw)*a:.3f} {pitch + (tilt-pitch)*a:.3f}')

    def hold(key):
        steps.append('probe ' + key)
        if timing:
            steps.append('frames ' + key + ' 1.5')
        else:
            steps.extend(['wait .5', 'shot ' + key, 'wait 1'])

    steps.extend(['look 270 15', 'wait .65'])
    pan(270, 15, 350, 14, 3)
    hold('signs')
    pan(350, 14, 376, -3, 2.1)
    steps.extend(['walkto 27.18 -.1 .96 5', 'look 56 0', 'wait .35'])
    pan(56, 0, -61, -6, 3.9)
    hold('wood')
    pan(-61, -6, -110, -6, 1.4)
    steps.extend(['walkto 24.1 -.1 1.22 6', 'look 275 0', 'wait .35'])
    pan(275, 0, 365, 29, 3.1)
    hold('rail')
    pan(365, 29, 467, -3, 3.5)
    hold('chalk')
    steps.append('expect room Room_LT')
    return steps


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('room', choices=['hall', 'school'])
    parser.add_argument('--timing', action='store_true')
    args = parser.parse_args()
    route = hall if args.room == 'hall' else school
    print(json.dumps({'steps': route(args.timing)}, indent=2))
