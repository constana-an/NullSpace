#!/usr/bin/env python3
"""Gravity-aware gaze eye points for the offline solver (zone D of Level_C4_School; request to the lead in
Documentation/GDD/c4/zones/Zone_D_v0.2.md: fold this into physical_model.Room.eye_points).

physical_model.Room.eye_points assumes cell gravity -Y: eyes at world height 1.65 m above the room's floor, spread over
the room's x / z extent. In SHAFT (gravity -X, 4 x 20.5 x 4) that puts every eye near the bottom end wall and lets some
of them float next to the "ceiling" (the east wall), so a gaze check from the shaft is wrong in both directions (the
1F landing door looked visible from impossible spots, the 2F landing door looked hidden). The runtime
(SocketGazeDiscovery) simply uses the camera, so in Unity the shaft gaze works with any gravity.

`patch()` replaces Room.eye_points: for an axis-aligned cell gravity g other than -Y the eye grid lies in the plane
1.65 m (CLAIM) / 1.65-3.3 m (GUARD) above the floor face in direction -g, over the room's interior shrunk by the capsule
radius along the two other axes. Rooms with gravity -Y (and rotatable rooms) keep the original method unchanged.
The GUARD set leaves out the "standing in a doorway recess" points for sideways rooms (only used to label a pair
AMBIGUOUS, never to claim a discovery).

Usage (same arguments as solve.py):
  python3 Tools/LevelSolver/c4_school/gravity_gaze.py LEVEL.json --zone D --zone-goal Room_Q2 [...]
"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))

import physical_model  # noqa: E402

_ORIGINAL = physical_model.Room.eye_points


def _eye_points(self, guard):
    g = self.gravity
    axis = int(np.argmax(np.abs(g)))
    if self.axes or (axis == 1 and g[1] < 0) or abs(abs(g[axis]) - 1) > 1e-9:
        return _ORIGINAL(self, guard)
    R = physical_model.RADIUS
    lo = np.array([-self.size[0] / 2, 0.0, -self.size[2] / 2])
    hi = np.array([self.size[0] / 2, self.size[1], self.size[2] / 2])
    step = 0.25 if guard else 0.5
    heights = [1.65, 2.2, 2.75, 3.3] if guard else [physical_model.EYE]
    others = [a for a in range(3) if a != axis]
    grids = []
    for a in others:
        a0, a1 = lo[a] + R + 0.01, hi[a] - R - 0.01
        grids.append(np.unique(np.concatenate([np.arange(a0, a1 + 1e-6, step), [a0, a1]])))
    floor = lo[axis] if g[axis] < 0 else hi[axis]
    up = -np.sign(g[axis])
    pts = []
    for u in grids[0]:
        for v in grids[1]:
            for h in heights:
                p = np.zeros(3)
                p[others[0]], p[others[1]], p[axis] = u, v, floor + up * h
                pts.append(p)
    return np.array(pts) + self.pos


def patch():
    physical_model.Room.eye_points = _eye_points


def unpatch():
    physical_model.Room.eye_points = _ORIGINAL


if __name__ == '__main__':
    patch()
    import solve
    sys.exit(solve.main(sys.argv[1:]))
