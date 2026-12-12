"""Emit BuildTour JSON. Use in the 60 Hz player without -record, with -frametimes.
Read [FrameTimes] segment=Room_HALL, not ALL. Three passes approach the same
windows from the doorway, the west side and the middle. Reset feet between passes.
"""
import json
import math

steps = ['face Socket_Y_01 2.5', 'wait .6', 'walkdoor 0 0 0 5', 'expect room Room_HALL',
         'walkto 0 -30 -11', 'wait .5']


def pan(yaw, pitch, target, tilt, duration, key=None):
    if key:
        steps.append('press ' + key)
    frames = round(duration * 60)
    for n in range(1, frames + 1):
        weight = (1 - math.cos(math.pi * n / frames)) * .5
        steps.append(f'look {yaw + (target-yaw)*weight:.3f} {pitch + (tilt-pitch)*weight:.3f}')
    if key:
        steps.append('release ' + key)


for offset in (0, -5, -2):
    steps.extend([f'feet {offset} -29.98 -11.1 0', 'settle'])
    pan(0, 0, 6, -9, 1.25, 'W')
    pan(6, -9, 25, 0, 1.75)
    pan(25, 0, 29, 0, 3)
    pan(29, 0, 67, -18, 1.7, 'W')
    pan(67, -18, 91, -6, 2.5)
    pan(91, -6, 93, 14, 1.5)
    pan(93, 14, 147, 4, 2.4)
    pan(147, 4, 186, -4, 2.3)
    pan(186, -4, 212, 3, 1.1, 'D')
    pan(212, 3, 268, -12, 2.8)
    pan(268, -12, 328, 2, 2.6)
    pan(328, 2, 360, -2, 2.2)
    pan(360, -2, 393, 0, 3.6)
    steps.append('expect room Room_HALL')

print(json.dumps({'steps': steps}, indent=2))
