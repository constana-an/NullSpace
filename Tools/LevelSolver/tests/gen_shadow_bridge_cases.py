#!/usr/bin/env python3
"""Writes tests/fixtures/shadow_bridge_cases.json: shared C# <-> Python cases for the shadow-bridge grid algorithm.

Consumers: tests/test_ch5_geometry.py (Python, ch5_geometry.py) and
Assets/_Project/Tests/EditMode/ShadowBridgeCrossValidationTests.cs (C#, NullSpace.Spatial.ShadowBridgeMath / ShadowGrid /
ShadowMask). Expected values come from the Python port.

float32 vs float64: a slanted shadow edge passes arbitrarily close to some grid corners (the Sandbox_Shadow_01 hall has
corners 2e-5 m from an edge), so the two sides may legitimately disagree there. Every chasm cell with a corner closer
than MARGIN to a shadow edge is listed in `uncertain`; consumers compare all other cells exactly, the solid count within
the number of uncertain cells, the merged rectangles only when nothing is uncertain, and a reach result only when it is
`robust` (the same with every uncertain cell solid and with every one open).

Usage: python3 tests/gen_shadow_bridge_cases.py [--check]   (--check: exit 1 if the file on disk differs)
"""
import json
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import ch5_geometry as G  # noqa: E402

OUT = os.path.join(HERE, 'fixtures', 'shadow_bridge_cases.json')
MARGIN = 1e-4   # float32 rounding at |coordinate| <= 20 m is ~1e-6 m

HALL_PLATFORMS = [('Bank_Near', -10, -16, 20, 10), ('Island', 0.5, -1, 5, 4), ('Bank_Far', -10, 8, 8, 8)]
HALL_CASTERS = [((-3, 16.5, -8.5), (1.6, 9, 1.6)), ((3.5, 16.5, 1), (1.6, 9, 1.6))]
HALL = dict(sun=(0, -1, 0), tilt=25.67, surfaceY=12, area=(-10, 10, -6, 16), bounds=(-10, 10, -16, 16),
            platforms=HALL_PLATFORMS, casters=HALL_CASTERS,
            starts=[(0, -11), (3, 1)])

CASES = [dict(HALL, name=f'hall_step{i}', yaw=yaw, light=False) for i, yaw in enumerate((-37.5, -12.5, 12.5, 37.5))]
CASES += [dict(HALL, name='hall_light_step3', yaw=37.5, light=True)]
# Continuous mirrors (Ch5_Mirror_Continuous_Amendment §4): Sandbox_Shadow_02 is the hall with yawRange [-45, 45]; the
# solver's 0.25-degree windows are [-45, -24.75] (island <-> far bank), [-24.5, 13.75] (nothing), [14, 45] (near bank
# <-> island). One sample on each side of both window edges: the reach from the banks must change exactly there.
CASES += [dict(HALL, name=f'hall_yaw{yaw:g}', yaw=yaw, light=False) for yaw in (-24.75, -24.5, 13.75, 14.0)]
CASES += [dict(name='oblique_two_casters', sun=(0.35, -1, 0.2), tilt=30, yaw=15, surfaceY=4, light=False,
               area=(-4, 4, -3, 3), bounds=(-6, 6, -5, 5),
               platforms=[('West', -6, -5, 2, 10), ('East', 4, -5, 2, 10)],
               casters=[((-1.3, 7.1, 0.4), (1.2, 4, 2.2)), ((1.7, 6.2, -0.9), (2.1, 3, 1.1))],
               starts=[(-5, 0), (5, 0)])]
CASES += [dict(name='box_straddles_plane', sun=(-0.2, -1, 0.1), tilt=20, yaw=-30, surfaceY=2, light=False,
               area=(-2, 2, -2, 2), bounds=(-3, 3, -2, 2),
               platforms=[('L', -3, -2, 1, 4), ('R', 2, -2, 1, 4)],
               casters=[((0.13, 2.3, 0.07), (1.3, 1.0, 1.3)), ((-0.9, 4.4, -0.3), (0.9, 2.2, 3.03))],
               starts=[(-2.5, 0)])]
CASES += [dict(name='oblique_light_rule', sun=(0.35, -1, 0.2), tilt=30, yaw=15, surfaceY=4, light=True,
               area=(-4, 4, -3, 3), bounds=(-6, 6, -5, 5),
               platforms=[('West', -6, -5, 2, 10), ('East', 4, -5, 2, 10)],
               casters=[((-1.3, 7.1, 0.4), (1.2, 4, 2.2)), ((1.7, 6.2, -0.9), (2.1, 3, 1.1))],
               starts=[(-5, 0)])]


def vec(v):
    return dict(x=float(v[0]), y=float(v[1]), z=float(v[2]))


def build(case):
    plats = [(pid, G.Rect(x, z, w, d)) for pid, x, z, w, d in case['platforms']]
    ax0, ax1, az0, az1 = case['area']
    area = G.ShadowGrid(ax0, az0, ax1, az1, G.CELL_SIZE, plats)
    light = G.step_light(np.array(case['sun'], float), case['tilt'], case['yaw'])
    shadows = [G.box_shadow(np.array(c, float), np.array(s, float), light, case['surfaceY']) for c, s in case['casters']]
    # float32 safety: every corner of the area grid far enough from every shadow edge
    X, Z = np.meshgrid(area.x0 + np.arange(area.nx + 1) * area.cell, area.z0 + np.arange(area.nz + 1) * area.cell)
    near = np.zeros(X.shape, bool)
    worst = np.inf
    for poly in shadows:
        if len(poly) >= 3:
            m = G.edge_margin_many(poly, X, Z)
            near |= m < MARGIN
            worst = min(worst, float(m.min()))
    near = near.reshape(-1)
    cx = area.nx + 1
    uncertain = [i + j * area.nx for j in range(area.nz) for i in range(area.nx) if area.is_chasm[i + j * area.nx]
                 and (near[i + j * cx] or near[i + 1 + j * cx] or near[i + (j + 1) * cx] or near[i + 1 + (j + 1) * cx])]
    solid = G.solid_cells(area, shadows, case['light'])
    rects = G.merge_rects(solid, area.nx, area.nz)
    bx0, bx1, bz0, bz1 = case['bounds']
    foot = G.ShadowGrid(bx0, bz0, bx1, bz1, G.CELL_SIZE, plats)
    reach = G.Reach(foot, G.map_cells(area, solid, foot))
    lo, hi = solid.copy(), solid.copy()
    lo[uncertain], hi[uncertain] = False, True
    reach_lo, reach_hi = G.Reach(foot, G.map_cells(area, lo, foot)), G.Reach(foot, G.map_cells(area, hi, foot))
    return dict(
        name=case['name'], sun=vec(case['sun']), tilt=case['tilt'], yaw=case['yaw'], surfaceY=case['surfaceY'],
        lightIsSolid=case['light'],
        area=dict(xMin=ax0, xMax=ax1, zMin=az0, zMax=az1), bounds=dict(xMin=bx0, xMax=bx1, zMin=bz0, zMax=bz1),
        platforms=[dict(id=pid, x=x, z=z, width=w, depth=d) for pid, x, z, w, d in case['platforms']],
        casters=[dict(center=vec(c), size=vec(s)) for c, s in case['casters']],
        radius=G.PLAYER_RADIUS,
        expectedLight=dict(x=round(float(light[0]), 6), y=round(float(light[1]), 6), z=round(float(light[2]), 6)),
        nx=area.nx, nz=area.nz, solidCount=int(np.count_nonzero(solid)),
        rects=[dict(x=r[0], y=r[1], w=r[2], h=r[3]) for r in rects],
        uncertain=uncertain,
        reach=[dict(start=dict(x=float(s[0]), y=float(s[1])), platforms=sorted(reach.platforms(s)),
                    robust=reach_lo.platforms(s) == reach_hi.platforms(s) == reach.platforms(s)) for s in case['starts']],
        minCornerMargin=float(f'{worst:.3g}'))


def generate():
    return dict(comment='Generated by Tools/LevelSolver/tests/gen_shadow_bridge_cases.py; do not edit by hand.',
                cases=[build(c) for c in CASES])


def main(argv):
    text = json.dumps(generate(), indent=1) + '\n'
    if '--check' in argv:
        with open(OUT) as f:
            same = f.read() == text
        print('up to date' if same else f'{OUT} is stale; rerun without --check')
        return 0 if same else 1
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, 'w') as f:
        f.write(text)
    print(f'wrote {OUT}')
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
