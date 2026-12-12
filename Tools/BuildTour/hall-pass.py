"""Emit a smooth, 30 fps BuildTour route. Pass its JSON to -tourShots with -recordFps 30."""
import json
import math

steps = ['face Socket_Y_01 2.5', 'wait .6', 'walkdoor 0 0 0 5', 'expect room Room_HALL',
         'walkto 0 -30 -11', 'wait .4']
yaw, pitch = 0, 0

def pan(x, y, seconds, key=None):
    global yaw, pitch
    if key:
        steps.append('press ' + key)
    n = round(seconds * 30)
    for i in range(1, n+1):
        a = (1 - math.cos(math.pi * i/n)) / 2
        steps.append(f'look {yaw+(x-yaw)*a:.3f} {pitch+(y-pitch)*a:.3f}')
    if key:
        steps.append('release ' + key)
    yaw, pitch = x, y

pan(6, -9, 1.3, 'W')
pan(25, 0, 1.6)
pan(29, 0, 2.0)
pan(67, -18, 1.8, 'W')
pan(91, -6, 1.9)
pan(93, 14, 1.2)
pan(147, 4, 2.3)
pan(186, -4, 1.8)
steps.append('wait .65')
pan(212, 3, 1.1, 'D')
pan(268, -12, 2.4)
pan(328, 2, 2.2)
pan(360, -2, 1.5)
steps += ['wait 1.2','expect room Room_HALL']
print(json.dumps({'steps': steps}, indent=2))
