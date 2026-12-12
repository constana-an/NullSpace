"""Print a 30 fps BuildTour route for the ornamental bath in Level_C6_SnowInn.

Enter the yard and hall before moving the camera into the bath. The final
slow pan uses the opposite direction from paper-motion.py and a -24° pitch.
"""

import math
import json

steps = [
    "face Socket_GATE_01 2",
    "walkdoor 0 0 -32 4",
    "wait .9",
    "expect room Room_YARD",
    "face Socket_YARD_TFF 2",
    "walkdoor -1.7 0 2 4",
    "wait 1",
    "expect room Room_HALL",
    "feet 78.9 .04 -41 197 -12",
    "settle",
    "wait .55",
    "expect room Room_BATH",
    "shot start",
]
yaw, pitch = 197, -12


def sweep(y, p, n):
    global yaw, pitch
    for k in range(1, n + 1):
        t = (1 - math.cos(k * math.pi / n)) * 0.5
        steps.append(f"look {yaw + t * (y - yaw):.4f} {pitch + t * (p - pitch):.4f}")
    yaw, pitch = y, p


sweep(212, -21, 60)
steps += ["shot window"]
sweep(232, -38, 68)
steps += ["shot close"]
sweep(215, -24, 58)
steps += ["wait .45", "shot slow"]
for i in range(1, 92):
    steps.append(f"look {215 - 0.06 * i:.4f} -24")
steps += ["wait .5", "shot end", "expect room Room_BATH"]
print(json.dumps({"steps": steps}, indent=2))
