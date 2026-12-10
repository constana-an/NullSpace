#!/usr/bin/env python3
"""Generates Assets/_Project/Data/Levels/Level_C5_Monument.json, the chapter-5 skeleton (stage 3 part 1).
Design: Documentation/GDD/c5/Level_C5_Monument_v0.2_Master.md (concept: c5/Level_C5_Concept_v0.1.md).
Deterministic: same output bytes on every run.

This file owns the **interface**: room boxes, cross-zone doors and connections, sun, zones, checkpoints, spawn, goal,
and the ×2 envelopes of scalable rooms. Zone content (mirrors, shadow surfaces, figures, scale ledges, boxes, red
doors, plates...) replaces the *stubs* written here (see `STUBS` and the master doc §8): every stub is written in its
**solved** state so the skeleton is walkable end to end (like the ch4 skeleton).

Usage (repo root, numpy interpreter):
  /opt/miniconda3/bin/python3 Tools/LevelSolver/gen_c5_monument.py          # self-check, then write the JSON
  /opt/miniconda3/bin/python3 Tools/LevelSolver/gen_c5_monument.py --check  # exit 1 if the JSON differs

Coordinates (CLAUDE.md): x = east, z = north, y = up; a room's position is its floor-top centre; wall thickness 0.25.
The hub ring / gallery level is y = 0. Rooms are separated by >= GAP metres of air (portal clearance, Issue #43);
all cross-room doors are connected Fixed doors (seamless traversal), not shared walls.
"""
import copy
import json
import sys
from pathlib import Path

import c5_night

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
LEVEL_ID = 'Level_C5_Monument'
LEVEL_PATH = ROOT / f'Assets/_Project/Data/Levels/{LEVEL_ID}.json'

T = 0.25
GAP = 1.5
SUN = {'x': -0.05, 'y': -1.0, 'z': 0.18}      # same as the art sample Sandbox_Boullee_02 (noon, user 2026-11-22)
SCALE3 = ['Half', 'One', 'Double']
MOON = (-0.457, -0.407, 0.791)                # night light, user Q6 (Ch5_Night_Amendment.md §0); normalised below
LATCHES = ('Sensor_W4', 'Plate_E5', 'D3_Sensor')                    # the three lock sources (contract §3, Q2)
# contract §1: enter H1 from the crypt = night, but only once all three locks latched (user 2026-11-27: the night
# line must not route around a day puzzle - e.g. the D night bridge would replace the D mirror puzzle).
# c5-p0 P0-1 (user 2026-11-30): arriving through the west / east wing doors keeps the time (a wing done at night comes
# home at night); only the south door gives Day back. Lived in Resources/TimeSwitchKeepDoors.json until this rebuild.
TIME_SWITCH = {'roomId': 'Room_H1', 'nightDoors': ['Socket_H1_D'], 'keepDoors': ['Socket_H1_W', 'Socket_H1_E'],
               'requires': {'latched': list(LATCHES)}}


def V(x, y, z):
    return {'x': float(x), 'y': float(y), 'z': float(z)}


def door(sid, wall, offset=0.0, elevation=0.0, **kw):
    d = {'socketId': f'Socket_{sid}', 'wall': wall, 'offset': float(offset)}
    if elevation:
        d['elevation'] = float(elevation)
    d.update(kw)
    return d


def block(bid, cx, cy, cz, sx, sy, sz):
    return {'id': bid, 'type': 'Block', 'center': V(cx, cy, cz), 'size': V(sx, sy, sz)}


def room(rid, pos, size, doors, ceiling=True, fixtures=None, **kw):
    r = {'roomId': f'Room_{rid}', 'position': V(*pos), 'size': V(*size), 'wallThickness': T, 'ceiling': ceiling,
         'doors': doors}
    if fixtures:
        r['fixtures'] = fixtures
    r.update(kw)
    return r


# ---------------------------------------------------------------- rooms (interface: boxes + cross-zone doors)

# Level-level chapter-5 data collected from the zone functions (world coordinates, contract §2.2 / §3.2).
EXTRA = {'figures': [], 'pits': [], 'mirrors': [], 'shadowSurfaces': [], 'casters': [], 'objects': [], 'hints': [],
         'moonWells': []}


def zone_s():
    """S entrance (Zone_S_v0.1.md): anamorph teaching.
    S1 yard: the first door is concealed; standing on the emblem at (-4, -6, -90) the carved lines on the north wall
    and two standing stones in the yard line up into its frame (F_S1). S3 stair: the mid landing is cut by a 5 m well
    (not jumpable); from a step lower down the stair the lines on the well walls close into a bridge (F_S2)."""
    # F_S1 carriers (user 2026-11-24, as F_N / F_W1): two slender standing stones on the emblem -> door line take the
    # door's jambs off the north wall, 6 m (left jamb) and 11 m (right jamb) from the eye; the lintel and threshold stay
    # on the wall 20 m away. Three depths, so the frame only closes near the emblem (before: a pier and a low stone by
    # the wall, 17-20 m away, and 405 of 5777 stand spots up to 8.3 m off saw >= 80 % aligned). The player walks round
    # them (0.3 m, the yard is 14 m wide); 2.3 m tall, above a jump.
    yard = [block('S1_SteleL', -3.17, 1.15, 0, 0.3, 2.3, 0.3),    # world (-3.17, -84): the left jamb's rays
            block('S1_SteleR', -1.12, 1.15, 5, 0.3, 2.3, 0.3)]    # world (-1.12, -79): the right jamb's rays
    stair = []
    for k in range(1, 13):                       # lower flight: 12 x 0.25 m, 0.55 m treads, z -10.5 .. -3.9 (local)
        z0 = -10.5 + 0.55 * (k - 1)
        stair.append(block(f'S3_Step{k:02d}', 0, 0.125 * k, z0 + 0.275, 4, 0.25 * k, 0.55))
    stair.append(block('S3_LandingNear', 0, 1.5, -3.2, 4, 3, 1.4))   # z -3.9 .. -2.5, top 3
    stair.append(block('S3_LandingFar', 0, 1.5, 2.9, 4, 3, 0.8))     # z 2.5 .. 3.3 (the well is z -2.5 .. 2.5)
    for k in range(13, 25):                      # upper flight z 3.3 .. 9.9
        z0 = 3.3 + 0.55 * (k - 13)
        stair.append(block(f'S3_Step{k:02d}', 0, 0.125 * k, z0 + 0.275, 4, 0.25 * k, 0.55))
    stair.append(block('S3_Top', 0, 3, 10.95, 4, 6, 2.1))            # top landing z 9.9 .. 12, y 6
    EXTRA['figures'] += [
        {'id': 'F_S1', 'shape': 'Door', 'socket': 'Socket_S1_1',
         'eye': V(-4, -4.35, -90), 'lookAt': V(0, -4.9, -69.9)},
        {'id': 'F_S2', 'shape': 'Bridge', 'from': V(0, -3, -44.5), 'to': V(0, -3, -39.5), 'width': 1.6,
         # eye over Step06 (top -4.5, z -49.75 .. -49.2), 0.38 m from Step07's riser: the r 0.35 capsule stands flat on
         # Step06 (at z -49.4 it rested on Step07's edge, +0.187 m; AnamorphFootingCheck 2026-11-27)
         'pit': 'Pit_S3', 'eye': V(0.8, -2.85, -49.58), 'lookAt': V(0, -3, -42)},
    ]
    EXTRA['pits'].append({'id': 'Pit_S3', 'roomId': 'Room_S3', 'center': V(0, -4.6, -42), 'size': V(4, 2.8, 5),
                          'returnTo': V(0, -3, -45.3)})
    return [
        room('S1', (0, -6, -84), (14, 16, 28), [door('S1_1', 'North', concealed=True)], ceiling=False, fixtures=yard),
        room('S2', (0, -6, -62), (12, 6, 12), [door('S2_1', 'South'), door('S2_2', 'North')]),
        room('S3', (0, -6, -42), (4, 9, 24), [door('S3_1', 'South'), door('S3_2', 'North', elevation=6)],
             fixtures=stair),
        room('S4', (0, 0, -23), (9, 7, 10), [door('S4_1', 'South'), door('S4_2', 'North')]),
    ]


H_TILT = 30.0
# Mirrors turn continuously (Ch5_Mirror_Continuous_Amendment, 2026-11-24): yawRange + initialYaw; the solver scans
# every 0.25 degrees and merges windows (ch5_model.mirror_windows). The window bounds are in each zone doc's review.
H_RANGE = [-180.0, 90.0]                        # south (rest) at the -180 stop, west, north, east at the +90 stop
H_INITIAL = -180.0                              # rest: light south, the obelisk's shadow lies on the south bridge
H_WIDE = True                                   # span 270 > 180: zone H's exception (user, 2026-11-24, amendment §2)


def zone_h():
    """H dome hall (Zone_H_v0.1.md): shadow-bridge teaching and hub. Pit floor y = -9 (world), ring level y = 0.
    One 10 m obelisk stands in the middle of the island; the mirror picks the hour: each step throws the obelisk's
    shadow across exactly one of the three moat strips (W / N / E). The initial step lays it on the fixed south bridge."""
    fx = [block('H1_PlatformS', 0, 4.5, -13.5, 32, 9, 5),
          block('H1_BridgeS', 0, 4.5, -8, 3, 9, 6),
          block('H1_Island', 0, 4.5, 0, 10, 9, 10),
          block('H1_LandingW', -13.5, 4.5, 0, 5, 9, 8),
          block('H1_LandingE', 13.5, 4.5, 0, 5, 9, 8),
          block('H1_LandingN', 0, 4.5, 13.5, 8, 9, 5),
          block('H1_Obelisk', 0, 14, 0, 1.8, 10, 1.8),
          block('H1_MirrorPost', 0, 10.6, -3.5, 0.6, 3.2, 0.6)]
    EXTRA['casters'].append({'id': 'C_H_Obelisk', 'roomId': 'Room_H1', 'center': V(0, 5, 0), 'size': V(1.8, 10, 1.8)})
    EXTRA['mirrors'].append({'id': 'M_H', 'roomId': 'Room_H1', 'position': V(0, 4.2, -3.5), 'tilt': H_TILT,
                             'yawRange': H_RANGE, 'initialYaw': H_INITIAL, 'wideRange': H_WIDE, 'cranks': [
                                 {'id': 'Crank_H_Island', 'position': V(2.5, 0, -3)},
                                 {'id': 'Crank_H_W', 'position': V(-13.5, 0, 2.5)},
                                 {'id': 'Crank_H_E', 'position': V(13.5, 0, -2.5)},
                                 {'id': 'Crank_H_N', 'position': V(2.5, 0, 13.5)}]})
    for sid, (x0, x1, z0, z1) in (('S_HW', (-11, -5, -4, 4)), ('S_HN', (-4, 4, 5, 11)), ('S_HE', (5, 11, -4, 4))):
        EXTRA['shadowSurfaces'].append({'id': sid, 'roomId': 'Room_H1', 'rule': 'Shadow', 'y': 0.0,
                                        'area': {'xMin': float(x0), 'xMax': float(x1), 'zMin': float(z0), 'zMax': float(z1)},
                                        'pitReturn': 'Pit_H', 'mirror': 'M_H'})
    EXTRA['pits'].append({'id': 'Pit_H', 'roomId': 'Room_H1', 'center': V(0, -4.6, 0), 'size': V(32, 8.8, 32),
                          'returnTo': V(-2.5, 0, 2.5)})
    return [room('H1', (0, -9, 0), (32, 26, 32), [
        door('H1_S', 'South', elevation=9),
        door('H1_W', 'West', elevation=9),
        door('H1_E', 'East', elevation=9),
        door('H1_N', 'North', elevation=9),
        door('H1_D', 'South', offset=11, elevation=9),
    ], fixtures=fx)]


def zone_w():
    """W library (Zone_W_v0.1.md): anamorph x ROTATE. W2 hall: 3 m terraces on both long sides (south 3 / 9, north 6 /
    12) joined only by painted bridges seen from emblems on the opposite side (F_W1..F_W3 permanent, F_W4 timed over a
    well). W3 reading cube: its south door is concealed; the frame only closes from the emblem with the cube turned X-
    (south wall down, pose 11, F_W5). In that pose the cube's north-wall skylight admits the sun, the beam falls through
    the revealed floor hatch W3_S, comes out of W4_N and lands on Sensor_W4, which powers the north lock N1_N and the
    shortcut W4_E -> W1_S home. Drop through the hatch with the light."""
    W2_X = -80.0                                 # library hall origin (world x); local x = world x - W2_X
    W3_POSE_SOUTH_DOWN = 11                      # pose24 index of X- (south wall -> floor, north wall -> ceiling)

    def L(x, y, z):                              # W2 local -> world
        return V(x + W2_X, y, z)

    hall = [
        block('W2_TerraceS1', 8, 1.5, -11.5, 32, 3, 7),      # south, top 3: x -8..24, z -15..-8
        block('W2_TerraceN2', -4, 3, 11.5, 32, 6, 7),        # north, top 6: x -20..12, z 8..15
        block('W2_TerraceS3', -21, 4.5, -11.5, 26, 9, 7),    # south, top 9: x -34..-8
        block('W2_BalconyS3', -31, 4.5, -4.5, 6, 9, 7),      # south balcony, top 9: x -34..-28, z -8..-1
        block('W2_TerraceN4', -27, 6, 9.5, 14, 12, 11),      # north, top 12: x -34..-20, z 4..15
        block('W2_WellWall', -27.5, 4.5, 1.5, 1, 9, 5),      # closes the well east side: x -28..-27, z -1..4, top 9
        block('W2_LandingW', -37, 6, 0, 6, 12, 30),          # west landing, top 12: x -40..-34 (door W2_W)
        # F_W1 carrier (user 2026-11-24, as F_N): a 2.4 m bookcase between the emblem and the bridge's foot takes the
        # near fragments of the painted bridge off the floor / terrace plane, so it only assembles within ~5 m of the
        # eye. x 28.8..29.8, z 1.05..1.45 (0.7 m from the emblem -> bridge-start walk, out of the way).
        block('W2_BookcaseF1', 29.3, 1.2, 1.25, 1.0, 2.4, 0.4),
    ]
    EXTRA['figures'] += [
        {'id': 'F_W1', 'shape': 'Bridge', 'from': L(28, 0, -2), 'to': L(18, 3, -8), 'width': 1.6,
         'eye': L(33, 1.65, 4), 'lookAt': L(23, 1.5, -5)},
        {'id': 'F_W2', 'shape': 'Bridge', 'from': L(4, 3, -8), 'to': L(-4, 6, 8), 'width': 1.6,
         'eye': L(10, 4.65, -11.5), 'lookAt': L(0, 4.5, 0)},
        {'id': 'F_W3', 'shape': 'Bridge', 'from': L(-10, 6, 8), 'to': L(-18, 9, -8), 'width': 1.6,
         'eye': L(-4, 7.65, 11.5), 'lookAt': L(-14, 7.5, 0)},
        {'id': 'F_W4', 'shape': 'Bridge', 'from': L(-31, 9, -1), 'to': L(-31, 12, 4), 'width': 1.6, 'pit': 'Pit_W2',
         'timed': True, 'eye': L(-31, 10.65, -4.5), 'lookAt': L(-31, 10.5, 1.5)},
    ]
    EXTRA['pits'].append({'id': 'Pit_W2', 'roomId': 'Room_W2', 'center': L(-31, 4.25, 1.5), 'size': V(6, 8.5, 5),
                          'returnTo': L(-31, 9, -3)})

    # W3 reading cube, authored in pose 0 (local, pivot (0, 4, 0)). Pose 11 maps a pivot-relative point (x, y, z) to
    # (x, z, -y): the south wall is the floor, its door W3_S a floor hatch at world z +1.8..+4 from the cube centre.
    cube = [block('W3_Lectern', 1.2, 3.2, -3.5, 0.8, 0.4, 1.0)]   # pose 11: a 1 m lectern at x .8..1.6, z .6..1 (rel), world x -125.2..-124.4
    cube_world = (-126, 12, 0)
    EXTRA['figures'].append(
        {'id': 'F_W5', 'shape': 'Door', 'socket': 'Socket_W3_S', 'pose': {'roomId': 'Room_W3', 'pose': W3_POSE_SOUTH_DOWN},
         'eye': V(cube_world[0] + 1.5, 13.65, -2.0), 'lookAt': V(cube_world[0], 12.0, 2.9)})
    sensor = {'id': 'Sensor_W4', 'type': 'Sensor', 'face': 'South', 'center': V(-0.4, 0.6, -3),
              'powers': ['Socket_N1_N', 'Socket_W4_E']}
    return [
        room('W1', (-28, 0, 0), (20, 7, 9), [door('W1_E', 'East'), door('W1_W', 'West'), door('W1_S', 'South')]),
        room('W2', (W2_X, 0, 0), (80, 16, 30), [door('W2_E', 'East'), door('W2_W', 'West', elevation=12)],
             fixtures=hall),
        room('W3', cube_world, (8, 8, 8), [door('W3_E', 'East'), door('W3_S', 'South', concealed=True)],
             fixtures=cube, rotation={'allowedAxes': ['X'], 'initialQuarterTurns': 0},
             apertures=[{'id': 'Sky_W3', 'wall': 'North', 'offset': 0.3, 'elevation': 3.2, 'size': 1.2}]),
        room('W4', (-126, 12, -9), (6, 4, 6), [door('W4_N', 'North'), door('W4_E', 'East')], fixtures=[sensor]),
    ]


def zone_e():
    """E pyramid court (Zone_E_v0.1.md): scale teaching and deepening x box x CONNECT. One box, one red pair.
    E2 (pavilion 1): the north door sits on a 1.9 m ledge; at x1/2 the ledge is 0.95 m, jump up, scale back to x1 on it
    and the room carries you up to the door (contract §1.1.2). E4 (pavilion 3): its east door leads to the pyramid
    chamber E5 whose only door is 1.1 m; the two match only with E4 at x1/2, and then nobody but a box fits. E3
    (pavilion 2): the box, and a *small* red door E3_R (1.1 m authored). Connected to E4's red door E4_R (2.2 m) the two
    match only with E3 at x2 (2.2 = 2.2): enlarge the pavilion to make its small door yours. Push the box through, follow,
    align it with E4_E, shrink E4, push it onto the plate in E5 (powers the north lock N2_N)."""
    sc = {'levels': SCALE3, 'initial': 'One'}
    red = {'kind': 'Reconfigurable'}
    e2 = [block('E2_Ledge', 0, 0.95, 2.75, 8, 1.9, 2.5)]                # z 1.5 .. 4, top 1.9 (= Sandbox_Scale_02)
    e3 = [block('E3_Landing', 0, 0.95, -2.75, 8, 1.9, 2.5),            # arrival landing z -4 .. -1.5, top 1.9
          block('E3_Step', -3, 0.475, -1.0, 2, 0.95, 1.0)]             # x -4 .. -2, z -1.5 .. -0.5: floor <-> landing at x1
    e5 = [{'id': 'E5_Tray', 'type': 'Tray', 'face': 'Floor', 'center': V(-4.1, 0, 0), 'inner': 1.6, 'rim': 0.1,
           'depth': 0.02, 'plate': {'id': 'Plate_E5', 'powers': ['Socket_N2_N']}}]
    # The level has no `objects` key in EXTRA yet (shared code); build() clears and re-fills it like the others.
    EXTRA['objects'].append(
        {'id': 'Box_E', 'type': 'Box', 'roomId': 'Room_E3', 'position': V(-1.5, 0, 0.5), 'size': 0.6})
    win_e = {'elevation': 1.4, 'width': 1.6, 'height': 3.0}             # eye-level gallery bays clear of Moon_E1 ([-3.9,-3.3], y<=1.1)
    win_side = {'elevation': 1.1, 'width': 2.4, 'height': 3.2, 'offset': 4.0}  # N / S bay windows revealing E3 & E4
    return [
        room('E1', (28, 0, 0), (20, 7, 9), [door('E1_W', 'West'), door('E1_E', 'East')],
             windows=[dict(wall='East', offset=-2.4, **win_e), dict(wall='East', offset=2.4, **win_e),
                      dict(wall='North', **win_side), dict(wall='South', **win_side)]),
        room('E2', (56, 0, 0), (8, 6, 8), [door('E2_W', 'West'), door('E2_N', 'North', elevation=1.9),
                                           door('E2_S', 'South')], fixtures=e2, scale=dict(sc)),
        room('E3', (56, 0, 24), (8, 6, 8), [door('E3_S', 'South', elevation=1.9),
                                            door('E3_R', 'North', width=1.1, height=1.1, **red)],
             fixtures=e3, scale=dict(sc)),
        room('E4', (56, 0, -24), (8, 6, 8), [door('E4_N', 'North'), door('E4_E', 'East', offset=-1.5),
                                             door('E4_R', 'West', offset=-1.5, **red)], scale=dict(sc)),
        room('E5', (80, 0, -24), (10, 6, 10), [door('E5_W', 'West', 0.0, 0.3, width=1.1, height=1.1)], fixtures=e5),
    ]


D_TILT = 33.5
D_RANGE = [130.0, 230.0]                        # light SE .. S (through the slit) .. SW
D_INITIAL = 135.0                               # light SE (initial)
D_BANK = 4.0                                    # crypt bank top above the crypt floor (world y -16)
D_SLIT = (-5.0, -4.2)                           # the one gap in the screen of piers (x, world), 0.8 m wide
D_PIER_DEPTH = 4.75                             # screen depth along z (z 2.25 .. 7, ending at the far bank): the slit is a
                                                # 4.75 m passage, so light gets through only within ~15 degrees of yaw
                                                # (user 2026-11-24: aiming window 10-15, shallowest depth; support model
                                                # + gap jumps: 14.5 degrees, 4.5 m gave 15.25)
D_BOX = 1.4                                     # the crypt stone: taller than a jump (no riding), wider than the slit
D_SENSOR = (2.45, 0.5)                          # D3-local floor point the D3 sun ray lands on (under the stone)


def zone_d():
    """D crypt (Zone_D_v0.1.md): light-rule bridge x box. Crypt floor y = -20 (world), banks y = -16.
    D2: a screen of stone piers (4.75 m deep) stands in the 14 m chasm along the far bank, with one 0.8 m slit. The mirror (far side,
    high) throws a low, raking light; only around due south (a 14.5 degree window) does the light pass the slit passage and paint a
    walkable strip across the light-rule surface. D3: the end room's sun ray lands on a stone (1.4 m box) standing on
    the sensor in a niche; the stone only moves east, through an object-only chute that drops it from the crypt ceiling
    onto the head of the light strip, where its long shadow cuts the way back. Push it aside behind the piers."""
    ring = [(-3, -3), (-1, -3), (1, -3), (3, -3), (3, -1), (3, 1), (3, 3), (1, 3), (-1, 3), (-3, 3), (-3, 1), (-3, -1)]
    well = []
    for k in range(1, 21):                       # slab k: top at y = k, cycling the 12 ring cells
        cx, cz = ring[k % 12]            # step 20 = ring[8] = (-1, 3), right under the top door
        well.append(block(f'D1_Step{k:02d}', cx, k - 0.25, cz, 2, 0.5, 2))
    # Playtest 2026-12-07 ("~20 jumps in a row repeat one move"): once the stone is out (D3_Sensor, latched) the well's
    # shortcut opens: a door at the foot of the east wall comes out on a ledge by the top door (west wall, y 20), so the
    # 20-slab climb is only ever needed before the puzzle is solved (never, on the main line). The ledge (x -4..-2,
    # z -1..4) meets slab 20 (x -2..0, z 2..4) along x = -2; the only slabs on the west ring cells sit at y 9..11.
    well.append(block('D1_TopLedge', -3, 19.75, 1.5, 2, 0.5, 5))

    # ---- D2 crypt (room-local = world + (0, 20, 0)); chasm z -7..7 between the near (south) and far (north) banks.
    b = D_BANK
    crypt = [block('D2_NearLanding', -7.5, b / 2, -12.5, 15, b, 5),    # x -15..0, z -15..-10 (stair head)
             block('D2_NearBank', 0, b / 2, -8.5, 30, b, 3),            # x -15..15, z -10..-7 (south lip of the chasm)
             block('D2_FarBank', 0, b / 2, 11, 30, b, 8)]               # x -15..15, z 7..15
    for k in range(1, 17):                       # entry floor (x 8..15, z -15..-10) -> stair west, 16 x 0.25 m
        crypt.append(block(f'D2_Step{k:02d}', 8.25 - 0.5 * k, 0.125 * k, -12.5, 0.5, 0.25 * k, 5))
    s0, s1 = D_SLIT
    piers = []
    for x0, x1 in ((-14.999, s0), (s1, 14.999)):  # the screen: contiguous ~2 m piers, floor -> 4 m above the bank
        n = max(1, round((x1 - x0) / 2))          # (1 mm off the walls: Unity rejects fixtures past the interior by float noise)
        w = (x1 - x0) / n
        piers += [(round(x0 + w * i, 3), round(x0 + w * (i + 1), 3)) for i in range(n)]
    for i, (x0, x1) in enumerate(piers, 1):
        cx = round((x0 + x1) / 2, 6)
        pz = 7 - D_PIER_DEPTH / 2
        crypt.append(block(f'D2_Pier{i:02d}', cx, b, pz, round(x1 - x0, 6), 2 * b, D_PIER_DEPTH))
        EXTRA['casters'].append({'id': f'C_D_Pier{i:02d}', 'roomId': 'Room_D2', 'center': V(cx, -14, pz),
                                 'size': V(round(x1 - x0, 6), 4, D_PIER_DEPTH)})
    slit = (s0 + s1) / 2
    crypt.append(block('D2_MirrorPost', slit, b + 1.55, 13.5, 0.6, 3.1, 0.6))
    EXTRA['mirrors'].append({'id': 'M_D', 'roomId': 'Room_D2', 'position': V(slit, -12.6, 13.5), 'tilt': D_TILT,
                             'yawRange': D_RANGE, 'initialYaw': D_INITIAL, 'cranks': [
                                 {'id': 'Crank_D_Near', 'position': V(slit + 2.2, -16, -8.6)},
                                 {'id': 'Crank_D_Far', 'position': V(slit + 3.0, -16, 10)}]})
    EXTRA['shadowSurfaces'].append({'id': 'S_D', 'roomId': 'Room_D2', 'rule': 'Light', 'y': -16.0,
                                    'area': {'xMin': -15.0, 'xMax': 15.0, 'zMin': -7.0, 'zMax': 7.0},
                                    'pitReturn': 'Pit_D', 'mirror': 'M_D'})
    EXTRA['pits'].append({'id': 'Pit_D', 'roomId': 'Room_D2', 'center': V(0, -18.1, 0), 'size': V(30, 3.8, 14),
                          'returnTo': V(slit, -16, -8.5)})

    # ---- D3 end room (room-local = world - (0, -20, 22)): the stone in its niche against the east wall, on the sensor.
    sx, sz = D_SENSOR
    sun = [SUN['x'], SUN['y'], SUN['z']]
    norm = sum(c * c for c in sun) ** 0.5
    t = (4 + T / 2) / (-sun[1] / norm)          # ceiling mid-plane -> floor along the sun
    ap_x, ap_z = round(sx - sun[0] / norm * t, 4), round(sz - sun[2] / norm * t, 4)
    end = [block('D3_NicheN', 1.525, 0.75, sz + 1.25, 1.05, 1.5, 1.0),    # flank the stone's west half: it slides east only
           block('D3_NicheS', 1.525, 0.75, sz - 1.25, 1.05, 1.5, 1.0),
           {'id': 'D3_Sensor', 'type': 'Sensor', 'face': 'Floor', 'center': V(sx, 0, sz), 'powers': ['Socket_N3_N', 'Socket_D1_LiftB', 'Socket_D1_LiftT']}]
    EXTRA['objects'].append(
        {'id': 'Box_D', 'type': 'Box', 'roomId': 'Room_D3', 'position': V(3 - D_BOX / 2, 0, sz), 'size': D_BOX})
    # The stone crosses D3_E 0.4 m below the door centre; the ceiling hatch's up (North) maps that to -0.4 m in z, so
    # the hatch centre sits 0.4 m north of the landing (z 8.0: the stone's south face 0.3 m behind the chasm edge, clear
    # of the light surface's 0.15 m box kerb; at z 7.75 the stone landed on the kerb and hung 0.2 m in the air, Unity
    # 2026-11-24).
    return [
        room('D1', (11, -20, -24), (8, 23, 8),
             [door('D1_N', 'North', offset=-1, elevation=20), door('D1_C', 'North', offset=2.6),
              door('D1_LiftB', 'East', passes='PlayerOnly', powered=False),
              door('D1_LiftT', 'West', offset=1.5, elevation=20, passes='PlayerOnly', powered=False)], fixtures=well),
        room('D2', (0, -20, 0), (30, 9, 30), [
            door('D2_S', 'South', offset=11),
            door('D2_N', 'North', elevation=b, passes='PlayerOnly'),
            door('D2_H', 'Ceiling', offset=slit, offsetZ=8.4, up='North', passes='ObjectOnly'),
        ], fixtures=crypt),
        room('D3', (0, -20, 22), (6, 4, 6), [
            door('D3_S', 'South', passes='PlayerOnly'),
            door('D3_E', 'East', offset=sz, passes='ObjectOnly'),
        ], fixtures=end, apertures=[{'id': 'Sky_D3', 'wall': 'Ceiling', 'offset': ap_x, 'offsetZ': ap_z, 'size': 0.6}]),
    ]


N_TILT = 40.0
N_RANGE = [-80.0, 64.0]                         # WNW (nothing crosses) .. N (straight strip) .. NE (both bridges) .. the strip fades (> 65 the light is too flat)
N_INITIAL = -80.0
N_SLIT = (-5.3, -2.7)                           # the one gap in the south screen (x, N5-local), 2.6 m wide, 1 m deep
N_SCREEN_TOP = 16.5                             # screen piers stand on the south landing (y 12) up to 16.5
N_SARC = (-3.0, -1.0, 3.0, 6.0, 3.0)            # sarcophagus x0, x1, z0, z1, height (on the cenotaph top, y 16)
N5_POS = (0.0, -12.0, 100.0)


def zone_n():
    """N finale (Zone_N_v0.1.md): three lock galleries (each lock powered by one wing) -> scalable antechamber ->
    cenotaph sphere -> out. N4: the north door is a *small* door (1.1 m) on a 1.9 m ledge: shrink to jump on the ledge,
    then grow straight to x2 -- the room carries you up to 3.8 m and the small door becomes 2.2 m, the sphere's size
    (E2's ride-up and E3's enlarge-the-door in one room). N5 (local floor y 0, world -12): one mirror on the south
    landing, three hours. A screen of piers (1 m deep, one 2.2 m slit) stands between the mirror and the south moat, a
    light-rule surface (y 12): WNW lights nothing past the screen; N paints a straight strip to the cenotaph's base; NE
    a thinner, slanted one. Up the cenotaph's stair (y 16) the sarcophagus is the caster of the north moat, a shadow-rule
    surface: at N its shadow points due north into the void, at NE it lands on the gallery in the north-east corner. No
    crank on the cenotaph: find the hour both bridges share (NE). On top of the cenotaph, look up: the star holes close
    into the frame of the concealed north door N5_N (F_N). The gallery stair climbs to it."""
    ox, oy, oz = N5_POS

    def W(x, y, z):                              # N5 local -> world
        return V(x + ox, y + oy, z + oz)

    n4 = [block('N4_Ledge', 0, 0.95, 2.75, 8, 1.9, 2.5)]       # z 1.5 .. 4, top 1.9 (as E2)

    fx = [block('N5_LandingS', 0, 6, -16.5, 40, 12, 7),        # z -20 .. -13, top 12 (door N5_S, cp_n)
          block('N5_Base', 0, 6, 0, 14, 12, 16),                # cenotaph base x -7..7, z -8..8, top 12
          block('N5_Top', 0, 14, 4.7, 10, 4, 6.6),              # cenotaph top x -5..5, z 1.4..8, top 16
          block('N5_Gallery', 12, 8, 17, 16, 16, 6),            # north-east gallery x 4..20, z 14..20, top 16
          block('N5_DoorLanding', 6.3, 18, 18.5, 4.6, 4, 3)]    # x 4..8.6, z 17..20, top 20 (door N5_N)
    for k in range(1, 17):                       # cenotaph stair: base (12) -> top (16), x -1..1, z -7.4 .. 1.4
        z0 = -7.4 + 0.55 * (k - 1)
        fx.append(block(f'N5_Stair{k:02d}', 0, 12 + 0.125 * k, round(z0 + 0.275, 4), 2, 0.25 * k, 0.55))
    for k in range(1, 17):                       # gallery stair: 16 -> 20 along the north wall, rising west
        fx.append(block(f'N5_GStair{k:02d}', round(17.675 - 0.55 * k, 4), 16 + 0.125 * k, 18.5, 0.55, 0.25 * k, 3))
    s0, s1 = N_SLIT
    piers = []
    for x0, x1 in ((-19.999, s0), (s1, 19.999)):  # contiguous ~2 m piers (1 mm off the walls, as D2)
        n = max(1, round((x1 - x0) / 2))
        w = (x1 - x0) / n
        piers += [(round(x0 + w * i, 3), round(x0 + w * (i + 1), 3)) for i in range(n)]
    ph = N_SCREEN_TOP - 12
    for i, (x0, x1) in enumerate(piers, 1):
        cx, wx = round((x0 + x1) / 2, 6), round(x1 - x0, 6)
        fx.append(block(f'N5_Pier{i:02d}', cx, 12 + ph / 2, -13.5, wx, ph, 1))
        EXTRA['casters'].append({'id': f'C_N_Pier{i:02d}', 'roomId': 'Room_N5', 'center': W(cx, 12 + ph / 2, -13.5),
                                 'size': V(wx, ph, 1)})
    a0, a1, b0, b1, sh = N_SARC
    sc = ((a0 + a1) / 2, 16 + sh / 2, (b0 + b1) / 2)
    fx.append(block('N5_Sarcophagus', *sc, a1 - a0, sh, b1 - b0))
    EXTRA['casters'].append({'id': 'C_N_Sarcophagus', 'roomId': 'Room_N5', 'center': W(*sc),
                             'size': V(a1 - a0, sh, b1 - b0)})
    # F_N canvas off the north wall (2026-11-24, user decision): two stone bars span the sphere out of reach above the
    # north moat's shadow surface (y 16): a lintel at z 9.5 carries the threshold and the jambs, a thin cornice at z 8
    # the lintel bar and the jamb tops. The paint now sits 4-6 m from the eye instead of on the wall 14 m away, in two
    # depths, so the outline only closes near the eye (before: 3080 of 9147 stand spots, up to 30 m away, saw >= 80 %
    # of it aligned; after: none apart from the eye itself).
    fx.append(block('N5_Lintel', 0, 18.43, 9.5, 39.998, 0.46, 0.4))     # y 18.2..18.66, z 9.3..9.7: threshold + jambs
    fx.append(block('N5_Cornice', 0, 18.40, 8.0, 39.998, 0.32, 0.1))    # y 18.24..18.56, z 7.95..8.05: lintel bar + jamb tops
    mx = (s0 + s1) / 2
    fx.append(block('N5_MirrorPost', mx, 13.55, -17.5, 0.6, 3.1, 0.6))
    EXTRA['mirrors'].append({'id': 'M_N', 'roomId': 'Room_N5', 'position': W(mx, 15.4, -17.5), 'tilt': N_TILT,
                             'yawRange': N_RANGE, 'initialYaw': N_INITIAL,
                             'cranks': [{'id': 'Crank_N_S', 'position': W(3.0, 12, -17.0)}]})
    EXTRA['shadowSurfaces'] += [
        {'id': 'S_NL', 'roomId': 'Room_N5', 'rule': 'Light', 'y': 12 + oy,
         'area': {'xMin': -9.0, 'xMax': 9.0, 'zMin': -13.0 + oz, 'zMax': -8.0 + oz}, 'pitReturn': 'Pit_NS', 'mirror': 'M_N'},
        {'id': 'S_NN', 'roomId': 'Room_N5', 'rule': 'Shadow', 'y': 16 + oy,
         'area': {'xMin': -20.0, 'xMax': 20.0, 'zMin': 8.0 + oz, 'zMax': 14.0 + oz}, 'pitReturn': 'Pit_NN', 'mirror': 'M_N'}]
    EXTRA['pits'] += [
        {'id': 'Pit_NS', 'roomId': 'Room_N5', 'center': W(0, 5.5, -10), 'size': V(40, 11, 20), 'returnTo': W(mx, 12, -15)},
        {'id': 'Pit_NN', 'roomId': 'Room_N5', 'center': W(0, 5.5, 10), 'size': V(40, 11, 20), 'returnTo': W(2, 16, 5)}]
    EXTRA['figures'].append(
        {'id': 'F_N', 'shape': 'Door', 'socket': 'Socket_N5_N', 'eye': W(2, 17.65, 6), 'lookAt': W(6, 21.1, 19.875)})
    lock = {'powered': False}                    # powered by Sensor_W4 / Plate_E5 / D3_Sensor (one per wing)
    return [
        room('N1', (0, 0, 22), (9, 7, 8), [door('N1_S', 'South'), door('N1_N', 'North', **lock)]),
        room('N2', (0, 0, 32.5), (9, 7, 8), [door('N2_S', 'South'), door('N2_N', 'North', **lock)]),
        room('N3', (0, 0, 43), (9, 7, 8), [door('N3_S', 'South'), door('N3_N', 'North', **lock)]),
        room('N4', (0, 0, 62), (8, 6, 8), [door('N4_S', 'South'),
                                           door('N4_N', 'North', elevation=1.9, width=1.1, height=1.1)],
             fixtures=n4, scale={'levels': SCALE3, 'initial': 'One'}),
        room('N5', N5_POS, (40, 40, 40), [door('N5_S', 'South', elevation=12),
                                          door('N5_N', 'North', offset=6, elevation=20, concealed=True)], fixtures=fx),
        room('N6', (0, 8, 126), (6, 4, 6), [door('N6_S', 'South')]),
    ]


CONNECTIONS = [
    ('S1_1', 'S2_1'), ('S2_2', 'S3_1'), ('S3_2', 'S4_1'), ('S4_2', 'H1_S'),
    ('H1_W', 'W1_E'), ('W1_W', 'W2_E'), ('W2_W', 'W3_E'), ('W3_S', 'W4_N'), ('W4_E', 'W1_S'),
    ('H1_E', 'E1_W'), ('E1_E', 'E2_W'), ('E2_N', 'E3_S'), ('E2_S', 'E4_N'), ('E4_E', 'E5_W'),
    ('H1_D', 'D1_N'), ('D1_C', 'D2_S'), ('D2_N', 'D3_S'), ('D3_E', 'D2_H'),  # D3_E->D2_H: object-only chute
    ('D1_LiftB', 'D1_LiftT'),  # the well's shortcut, open once D3_Sensor is lit (playtest 2026-12-07)
    ('H1_N', 'N1_S'), ('N1_N', 'N2_S'), ('N2_N', 'N3_S'), ('N3_N', 'N4_S'), ('N4_N', 'N5_S'), ('N5_N', 'N6_S'),
]

ZONES = [  # (id, rooms, checkpoint room, local centre)
    ('S', ['S1', 'S2', 'S3', 'S4'], 'S2', (0, 0, -3)),
    ('H', ['H1'], 'H1', (0, 9, -12)),
    ('W', ['W1', 'W2', 'W3', 'W4'], 'W2', (36, 0, 0)),
    ('E', ['E1', 'E2', 'E3', 'E4', 'E5'], 'E1', (6, 0, 0)),
    ('D', ['D1', 'D2', 'D3'], 'D2', (11, 0, -12)),
    ('N', ['N1', 'N2', 'N3', 'N4', 'N5', 'N6'], 'N5', (0, 12, -16)),
]
EARLY_CHECKPOINTS = {'N': ('cp_n1', 'N1', (0, 0, 0))}  # first checkpoint of the zone = zone-reset point (before N4)

STUBS = {}  # every stub of the skeleton is replaced (master doc section 8)


def build():
    for v in EXTRA.values():
        v.clear()
    rooms = zone_s() + zone_h() + zone_w() + zone_e() + zone_d() + zone_n()
    night = {'nightStars': [], 'nightGoal': None}
    c5_night.apply_all({r['roomId']: r for r in rooms}, EXTRA, night)
    set_latches(rooms)
    zone_of = {f'Room_{r}': zid for zid, rids, _, _ in ZONES for r in rids}
    room_of = {d['socketId']: r['roomId'] for r in rooms for d in r['doors']}
    door_of = {d['socketId']: d for r in rooms for d in r['doors']}
    for a, b in CONNECTIONS:                     # boxes never cross zones (zone reset must stay local)
        sa, sb = f'Socket_{a}', f'Socket_{b}'
        if zone_of[room_of[sa]] != zone_of[room_of[sb]]:
            door_of[sa]['passes'] = door_of[sb]['passes'] = 'PlayerOnly'
    zones = []
    for zid, rids, cp_room, (cx, cy, cz) in ZONES:
        cps = [(f'cp_{zid.lower()}', cp_room, (cx, cy, cz))]
        if zid in EARLY_CHECKPOINTS:
            cps.insert(0, EARLY_CHECKPOINTS[zid])
        zones.append({'id': zid, 'rooms': [f'Room_{r}' for r in rids], 'checkpoints': [{
            'id': cid, 'roomId': f'Room_{r}', 'center': V(*c), 'size': V(3, 2.5, 3), 'spawn': V(*c), 'yaw': 0}
            for cid, r, c in cps]})
    # Fresh data on every call: EXTRA's lists and the module-level constants (TIME_SWITCH, SUN, ...) are never handed out,
    # so two builds never share a list or dict.
    return copy.deepcopy({
        'levelId': LEVEL_ID,
        'sun': {'direction': SUN, 'night': {'direction': V(*moon_unit())}},
        'timeSwitch': TIME_SWITCH,
        'playerSpawn': {'position': V(0, -6, -96), 'yawDegrees': 0},
        'abilities': {'scan': True, 'rotate': True, 'connect': True, 'fold': False, 'cut': False, 'scale': True},
        'objectTraversal': True,
        'culling': True,
        'hints': [{'on': 'LevelStart', 'show': 'Move'}, {'on': 'FigureSpotted', 'show': 'Figure'},
                  {'on': 'MirrorSpotted', 'show': 'Mirror'},
                  {'on': 'EnterRotatableRoom', 'show': 'Rotate'},
                  {'on': 'EnterScalableRoom', 'show': 'Scale'},
                  {'on': 'RedDoorSpotted', 'show': 'Connect'},
                  {'on': 'NightFall', 'show': 'Night'}] + EXTRA['hints'],  # first ROTATE of ch5 is W3
        'rooms': rooms,
        'connections': [{'a': f'Socket_{a}', 'b': f'Socket_{b}'} for a, b in CONNECTIONS],
        'goal': {'roomId': 'Room_N6', 'center': V(0, 0, 0), 'size': V(2, 1, 2)},
        'zones': zones,
        **{k: v for k, v in EXTRA.items() if v and k != 'hints'},  # zone hints are appended above
        **({'nightStars': night['nightStars']} if night['nightStars'] else {}),
        **({'nightGoal': night['nightGoal']} if night['nightGoal'] else {}),
    })


def moon_unit():
    n = sum(c * c for c in MOON) ** 0.5
    return tuple(round(c / n, 10) for c in MOON)


def set_latches(rooms):
    """Contract §3 / Q2: each lock source stays powered once powered (until 'restart level')."""
    found = set()
    for r in rooms:
        for fx in r.get('fixtures', []):
            for o in (fx, fx.get('plate') or {}):
                if o.get('id') in LATCHES:
                    o['latch'] = True
                    found.add(o['id'])
    missing = set(LATCHES) - found
    if missing:
        raise SystemExit(f'latch sources not found: {sorted(missing)}')


# ---------------------------------------------------------------- self-check

def outer_box(r, factor=1.0):
    p, s = r['position'], r['size']
    hx, hz, h = s['x'] * factor / 2 + T * factor, s['z'] * factor / 2 + T * factor, s['y'] * factor + T * factor
    return (p['x'] - hx, p['y'] - T * factor, p['z'] - hz), (p['x'] + hx, p['y'] + h, p['z'] + hz)


def gap(a, b):
    """Largest axis separation between two boxes (negative = they intersect)."""
    return max(max(a[0][i] - b[1][i], b[0][i] - a[1][i]) for i in range(3))


def self_check(level):
    errors = []
    rooms = level['rooms']
    for i, a in enumerate(rooms):
        fa = 2.0 if 'Double' in a.get('scale', {}).get('levels', []) else 1.0
        for b in rooms[i + 1:]:
            fb = 2.0 if 'Double' in b.get('scale', {}).get('levels', []) else 1.0
            g = gap(outer_box(a, fa), outer_box(b, fb))
            need = GAP if fa == fb == 1.0 else 0.5
            if g < need:
                errors.append(f"{a['roomId']} / {b['roomId']}: gap {g:.2f} m < {need} (x2 envelopes counted)")
    socket_rooms = {d['socketId']: r['roomId'] for r in rooms for d in r['doors']}
    used = set()
    for c in level['connections']:
        for s in (c['a'], c['b']):
            if s not in socket_rooms:
                errors.append(f'connection to unknown socket {s}')
            if s in used:
                errors.append(f'socket {s} connected twice')
            used.add(s)
    zoned = [r for z in level['zones'] for r in z['rooms']]
    if sorted(zoned) != sorted(r['roomId'] for r in rooms) or len(set(zoned)) != len(zoned):
        errors.append('every room must be in exactly one zone')
    errors += fixture_check(level)
    return errors


def fixture_check(level):
    """Mirror of Unity's FixtureLayout.Validate for Block / Tray fixtures (LevelLayout.cs): inside the interior and
    clear of every wall door's cut + 0.8 m trigger zone (GreyboxRoomSolver.DoorTriggerZone). Hatches not covered."""
    errors, eps = [], 1e-9  # Unity rejected a pier 3e-7 m past the wall
    for r in level['rooms']:
        S, t = r['size'], r.get('wallThickness', T)
        hx, hz, H = S['x'] / 2, S['z'] / 2, S['y']
        zones = []
        for d in r['doors']:
            w = d['wall']
            if w not in ('North', 'South', 'East', 'West'):
                continue
            f, W, h = d.get('frameThickness', 0.15), d.get('width', 2.2), d.get('height', 2.2)
            o, e = d.get('offset', 0.0), d.get('elevation', 0.0)
            a0, a1, v0, v1 = o - W / 2 - f, o + W / 2 + f, e, e + h + f
            n0, n1 = {'North': (hz - t / 2 - 0.8, hz + t / 2), 'South': (-hz - t / 2, -hz + t / 2 + 0.8),
                      'East': (hx - t / 2 - 0.8, hx + t / 2), 'West': (-hx - t / 2, -hx + t / 2 + 0.8)}[w]
            lo, hi = ((a0, v0, n0), (a1, v1, n1)) if w in ('North', 'South') else ((n0, v0, a0), (n1, v1, a1))
            zones.append((d['socketId'], lo, hi))
        for fx in r.get('fixtures', []):
            c = fx['center']
            if fx['type'] == 'Block':
                s = fx['size']
                lo = (c['x'] - s['x'] / 2, c['y'] - s['y'] / 2, c['z'] - s['z'] / 2)
                hi = (c['x'] + s['x'] / 2, c['y'] + s['y'] / 2, c['z'] + s['z'] / 2)
            elif fx['type'] == 'Tray':
                k = fx['inner'] / 2 + fx['rim']
                lo, hi = (c['x'] - k, c['y'], c['z'] - k), (c['x'] + k, c['y'] + 0.1, c['z'] + k)
            else:
                continue
            if max(-hx - lo[0], hi[0] - hx, -lo[1], hi[1] - H, -hz - lo[2], hi[2] - hz) > eps:
                errors.append(f"{r['roomId']}: fixture {fx['id']} not inside the interior")
            for sid, zl, zh in zones:
                if all(lo[i] < zh[i] and hi[i] > zl[i] for i in range(3)):
                    errors.append(f"{r['roomId']}: fixture {fx['id']} overlaps door {sid} trigger zone")
    return errors


def main():
    level = build()
    errors = self_check(level)
    if errors:
        print('\n'.join('ERROR ' + e for e in errors))
        return 1
    text = json.dumps(level, indent=2, ensure_ascii=False) + '\n'
    if '--check' in sys.argv:
        same = LEVEL_PATH.exists() and LEVEL_PATH.read_text(encoding='utf-8') == text
        print('OK' if same else f'DIFF {LEVEL_PATH}')
        return 0 if same else 1
    LEVEL_PATH.write_text(text, encoding='utf-8')
    print(f"wrote {LEVEL_PATH.relative_to(ROOT)}: {len(level['rooms'])} rooms, {len(level['connections'])} connections")
    return 0


if __name__ == '__main__':
    sys.exit(main())
