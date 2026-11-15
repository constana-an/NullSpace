#!/usr/bin/env python3
"""Zone E gaze table: from which rooms of the whole Level_C4_School can Socket_304_r be discovered by gaze?
physical_model CLAIM (eye 1.65 m, shrunk door, membranes solid) -> VISIBLE; GUARD (eyes 1.65 / 2.2 / 2.75 / 3.3 m, door
+ 0.2 aim margin, membranes open) -> AMBIGUOUS if only GUARD sees it; otherwise hidden. Then G3 is re-checked with eyes
restricted to the reachable part west of the hoarding (capsule radius 0.35 m). Takes about 3 minutes.
Usage: /opt/miniconda3/bin/python3 Tools/LevelSolver/sight_c4_zone_e.py [SOCKET]"""
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import physical_model as pm  # noqa: E402
from c4_school import zone_e as E  # noqa: E402

LEVEL = HERE.parent.parent / 'Assets/_Project/Data/Levels/Level_C4_School.json'


def main():
    target = sys.argv[1] if len(sys.argv) > 1 else E.R304
    m = pm.LevelModel(str(LEVEL))
    door = m.doors[target]
    print('target', target, 'opening centre', np.round(door.frame()['center'], 3))
    hidden = []
    for r in m.rooms:
        if r is door.room:
            continue
        if r.raw.get('rotation'):
            print(f'  {r.rid:10s} rotatable: no windows, skipped')
            continue
        claim, wit = m.visible(r, door, guard=False, want_witness=True)
        guard = claim or m.visible(r, door, guard=True)
        if claim:
            print(f'  {r.rid:10s} VISIBLE   witness eye {np.round(wit[0], 2)}')
        elif guard:
            print(f'  {r.rid:10s} AMBIGUOUS (GUARD only)')
        else:
            hidden.append(r.rid)
    print(f'  hidden from the other {len(hidden)} rooms')
    # G3, reachable part only
    g3 = m.by_id['Room_G3']
    west = E.HOARD_X0 - 0.35
    tgts, fr = m.target_points(door, True)
    n, seen = fr['normal'], 0
    hx, hz = g3.size[0] / 2 - 0.36, g3.size[2] / 2 - 0.36
    for x in np.arange(-hx, hx + 1e-6, 0.25):
        if g3.pos[0] + x > west:
            continue
        for z in np.arange(-hz, hz + 1e-6, 0.25):
            for h in (1.65, 2.2, 2.75, 3.3):
                e = g3.pos + np.array([x, h, z])
                Ee = np.repeat(e[None], len(tgts), 0)
                D = (tgts - Ee) / np.linalg.norm(tgts - Ee, axis=1)[:, None]
                t = ((fr['center'] - Ee) @ n) / (D @ n)
                stop = t - fr['thickness'] - 0.05
                ok = (t > 0) & (stop > 0)
                if ok.any():
                    solid, _, glass = m.ray_hits(Ee[ok], D[ok], stop[ok])
                    seen += int((glass & ~solid).any())
    print(f'  Room_G3 west of x = {west:.2f} (reachable), GUARD eyes 1.65-3.3 m every 0.25 m: {seen} eye(s) see it')


if __name__ == '__main__':
    main()
