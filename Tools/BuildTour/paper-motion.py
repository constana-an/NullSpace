"""Print a BuildTour route for C3 F2. Record at 30 fps. The 90 intermediate views
of the same printed wall are 0.06 degrees apart. Hold E to test the scissors.
"""

import json
import math

steps = ["settle", "look 90 0", "wait .5", "shot door"]
yaw, pitch = 90, 0


def sweep(x, y, count, key=None):
    global yaw, pitch
    if key:
        steps.append("press " + key)
    for i in range(1, count + 1):
        t = 0.5 - 0.5 * math.cos(math.pi * i / count)
        steps.append(f"look {yaw + (x - yaw) * t:.3f} {pitch + (y - pitch) * t:.3f}")
    if key:
        steps.append("release " + key)
    yaw, pitch = x, y


sweep(61, -9, 52)
sweep(56, 6, 45)
sweep(74, 4, 51)
steps += ["wait .45", "shot start"]
for i in range(1, 92):
    steps.append(f"look {74 + i * 0.06:.3f} 4")
yaw = 74 + 91 * 0.06
steps += ["wait .5", "shot end"]
sweep(92, -4, 53)
sweep(90, -7, 19, "W")
sweep(90, -11, 22)
steps += [
    "wait .4",
    "shot close",
    "press E",
    *["look 90 -11"] * 12,
    "shot halfway",
    *["look 90 -11"] * 22,
    "release E",
    "wait .9",
    "shot done",
    "expect room Room_H",
]
print(json.dumps({"steps": steps}, indent=2))
