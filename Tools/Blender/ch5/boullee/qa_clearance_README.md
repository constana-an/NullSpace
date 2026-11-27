# Boullee art clearance check

Run this command from the repository root.

```sh
/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup \
  -P Tools/Blender/ch5/boullee/qa_clearance.py -- <levelId> [roomId ...] \
  [--tol 0.01] [--reach 3.0] [--door-margin 0.6] [--json <out.json>]
```

Omit room IDs to check every compiled room in the level. A variant such as
`Room_H1@Night` uses the base room's gameplay layout. Relative JSON output paths
are resolved from the repository root. Pass `-- --selftest` after the script path
to run the in-memory test by itself. The checker returns 1 for intrusions, 0 for
a clean run, and 2 for errors.

## What it measures

The room-local Blender axes are x east, y north, and z up. Solid space is the
exterior of the room box and the interior of every Block fixture. The box spans
half the room width and depth on either side of the origin, starting at floor
z = 0, with an upper boundary when the room has a ceiling. Free space is the
rest. Depth is the shortest distance to solid space and is zero on or in solid.

The checker samples each vertex and each face centroid of `Shell`, `Stone_*`, and
`Conceal_*` after applying object transforms. A sample counts as an intrusion
when its depth exceeds `--tol` and its height above the highest floor or Block
top directly below it is at most `--reach`. A separate door count covers samples
from the plane of each opening inward by `--door-margin`, with the same margin
added to each edge of the opening. These samples are excluded from intrusion
clusters. Clusters link intrusion samples at most 0.5 m apart and report the
object names, XYZ bounds, maximum depth, and sample count.

## Results

Below: the first run (by codex, whose sandbox could not start Blender, so it used Blender's bundled Python + FBX parser).
The lead re-ran `--selftest` and Room_D1 / N1 / W2 / H1 in real Blender 5.2.3 (2026-11-25): SELFTEST OK and the same clusters.

### Self-test

Fallback process exit code `0`.

```text
SELFTEST OK
```

### Level_C5_Monument

Fallback process exit code `1`.

```text
CLEARANCE Level_C5_Monument/Room_D1: 3 intrusion cluster(s), max depth 0.1200 m, 2436 door samples skipped, 23325 samples
  cluster 1: Shell, bbox (2.07, 3.88, 2.82) to (2.20, 3.95, 2.97), max depth 0.1200 m, 18 samples
  cluster 2: Shell, bbox (3.01, 3.88, 2.82) to (3.13, 3.95, 2.97), max depth 0.1200 m, 18 samples
  cluster 3: Shell, bbox (-1.95, 3.38, 22.81) to (0.00, 3.98, 22.99), max depth 0.1116 m, 320 samples
CLEARANCE Level_C5_Monument/Room_D2: 94 intrusion cluster(s), max depth 0.4500 m, 2668 door samples skipped, 96735 samples
  cluster 1: Shell, bbox (-14.89, -6.00, 0.09) to (-14.55, -4.80, 2.84), max depth 0.4500 m, 404 samples
  cluster 2: Shell, bbox (-14.89, 0.05, 0.09) to (-14.55, 1.25, 2.84), max depth 0.4500 m, 404 samples
  cluster 3: Shell, bbox (14.55, -6.00, 0.09) to (14.89, -4.80, 2.84), max depth 0.4500 m, 404 samples
  cluster 4: Shell, bbox (14.55, 0.05, 0.09) to (14.89, 1.25, 2.84), max depth 0.4500 m, 404 samples
  cluster 5: Shell, bbox (-14.97, 2.36, 8.41) to (-14.58, 6.99, 8.96), max depth 0.2604 m, 612 samples
  cluster 6: Shell, bbox (14.58, 2.36, 8.41) to (14.97, 6.99, 8.96), max depth 0.2604 m, 612 samples
  cluster 7: Shell, bbox (-6.30, 14.76, 4.13) to (-5.32, 14.91, 6.95), max depth 0.2400 m, 303 samples
  cluster 8: Shell, bbox (-5.64, -14.91, 4.13) to (-4.66, -14.76, 6.95), max depth 0.2400 m, 303 samples
  cluster 9: Shell, bbox (14.76, -12.99, 0.13) to (14.91, -12.01, 2.91), max depth 0.2400 m, 303 samples
  cluster 10: Shell, bbox (-14.91, -14.04, 4.13) to (-14.76, -13.06, 6.95), max depth 0.2400 m, 303 samples
  cluster 11: Shell, bbox (-14.91, -8.94, 4.13) to (-14.76, -7.96, 6.95), max depth 0.2400 m, 303 samples
  cluster 12: Shell, bbox (-14.91, 7.96, 4.13) to (-14.76, 8.94, 6.95), max depth 0.2400 m, 303 samples
  cluster 13: Shell, bbox (-14.91, 13.06, 4.13) to (-14.76, 14.04, 6.95), max depth 0.2400 m, 303 samples
  cluster 14: Shell, bbox (-14.04, -14.91, 4.13) to (-13.06, -14.76, 6.95), max depth 0.2400 m, 303 samples
  cluster 15: Shell, bbox (-14.04, 14.76, 4.13) to (-13.06, 14.91, 6.95), max depth 0.2400 m, 303 samples
  cluster 16: Shell, bbox (-10.17, 14.76, 4.13) to (-9.19, 14.91, 6.95), max depth 0.2400 m, 303 samples
  cluster 17: Shell, bbox (-9.84, -14.91, 4.13) to (-8.86, -14.76, 6.95), max depth 0.2400 m, 303 samples
  cluster 18: Shell, bbox (-1.44, -14.91, 4.13) to (-0.46, -14.76, 6.95), max depth 0.2400 m, 303 samples
  cluster 19: Shell, bbox (5.32, 14.76, 4.13) to (6.30, 14.91, 6.95), max depth 0.2400 m, 303 samples
  cluster 20: Shell, bbox (9.19, 14.76, 4.13) to (10.17, 14.91, 6.95), max depth 0.2400 m, 303 samples
  cluster 21: Shell, bbox (13.06, -14.91, 0.13) to (14.04, -14.76, 2.91), max depth 0.2400 m, 303 samples
  cluster 22: Shell, bbox (13.06, 14.76, 4.13) to (14.04, 14.91, 6.95), max depth 0.2400 m, 303 samples
  cluster 23: Shell, bbox (14.76, -8.99, 4.13) to (14.91, -8.01, 6.95), max depth 0.2400 m, 303 samples
  cluster 24: Shell, bbox (14.76, 7.96, 4.13) to (14.91, 8.94, 6.95), max depth 0.2400 m, 303 samples
  cluster 25: Shell, bbox (14.76, 13.06, 4.13) to (14.91, 14.04, 6.95), max depth 0.2400 m, 303 samples
  cluster 26: Shell, bbox (-0.53, 14.88, 6.82) to (-0.40, 14.95, 6.97), max depth 0.1200 m, 18 samples
  cluster 27: Shell, bbox (0.40, 14.88, 6.82) to (0.53, 14.95, 6.97), max depth 0.1200 m, 18 samples
  cluster 28: Shell, bbox (10.47, -14.95, 2.82) to (10.59, -14.88, 2.97), max depth 0.1200 m, 18 samples
  cluster 29: Shell, bbox (11.41, -14.95, 2.82) to (11.53, -14.88, 2.97), max depth 0.1200 m, 18 samples
  cluster 30: Shell, bbox (-4.98, 7.03, 6.01) to (-4.98, 7.03, 6.01), max depth 0.0335 m, 1 samples
  cluster 31: Shell, bbox (-4.21, 7.03, 6.01) to (-4.21, 7.03, 6.01), max depth 0.0335 m, 1 samples
  cluster 32: Shell, bbox (-13.12, 7.03, 4.34) to (-12.88, 7.03, 6.69), max depth 0.0300 m, 32 samples
  cluster 33: Shell, bbox (-11.12, 7.03, 4.34) to (-10.88, 7.03, 6.69), max depth 0.0300 m, 32 samples
  cluster 34: Shell, bbox (-9.12, 7.03, 4.34) to (-8.88, 7.03, 6.69), max depth 0.0300 m, 32 samples
  cluster 35: Shell, bbox (-7.12, 7.03, 4.34) to (-6.88, 7.03, 6.69), max depth 0.0300 m, 32 samples
  cluster 36: Shell, bbox (-2.40, 7.03, 4.34) to (-2.16, 7.03, 6.69), max depth 0.0300 m, 32 samples
  cluster 37: Shell, bbox (-0.48, 7.03, 4.34) to (-0.24, 7.03, 6.69), max depth 0.0300 m, 32 samples
  cluster 38: Shell, bbox (1.44, 7.03, 4.34) to (1.68, 7.03, 6.69), max depth 0.0300 m, 32 samples
  cluster 39: Shell, bbox (3.36, 7.03, 4.34) to (3.60, 7.03, 6.69), max depth 0.0300 m, 32 samples
  cluster 40: Shell, bbox (5.28, 7.03, 4.34) to (5.52, 7.03, 6.69), max depth 0.0300 m, 32 samples
  cluster 41: Shell, bbox (7.20, 7.03, 4.34) to (7.44, 7.03, 6.69), max depth 0.0300 m, 32 samples
  cluster 42: Shell, bbox (9.12, 7.03, 4.34) to (9.36, 7.03, 6.69), max depth 0.0300 m, 32 samples
  cluster 43: Shell, bbox (11.04, 7.03, 4.34) to (11.28, 7.03, 6.69), max depth 0.0300 m, 32 samples
  cluster 44: Shell, bbox (12.96, 7.03, 4.34) to (13.20, 7.03, 6.69), max depth 0.0300 m, 32 samples
  cluster 45: Shell, bbox (-13.00, 2.34, 8.03) to (-13.00, 2.34, 8.03), max depth 0.0300 m, 2 samples
  cluster 46: Shell, bbox (-13.00, 6.91, 8.03) to (-13.00, 6.91, 8.03), max depth 0.0300 m, 2 samples
  cluster 47: Shell, bbox (-11.00, 2.34, 8.03) to (-11.00, 2.34, 8.03), max depth 0.0300 m, 2 samples
  cluster 48: Shell, bbox (-11.00, 6.91, 8.03) to (-11.00, 6.91, 8.03), max depth 0.0300 m, 2 samples
  cluster 49: Shell, bbox (-9.00, 2.34, 8.03) to (-9.00, 2.34, 8.03), max depth 0.0300 m, 2 samples
  cluster 50: Shell, bbox (-9.00, 6.91, 8.03) to (-9.00, 6.91, 8.03), max depth 0.0300 m, 2 samples
  cluster 51: Shell, bbox (-7.00, 2.34, 8.03) to (-7.00, 2.34, 8.03), max depth 0.0300 m, 2 samples
  cluster 52: Shell, bbox (-7.00, 6.91, 8.03) to (-7.00, 6.91, 8.03), max depth 0.0300 m, 2 samples
  cluster 53: Shell, bbox (-2.28, 2.34, 8.03) to (-2.28, 2.34, 8.03), max depth 0.0300 m, 2 samples
  cluster 54: Shell, bbox (-2.28, 6.91, 8.03) to (-2.28, 6.91, 8.03), max depth 0.0300 m, 2 samples
  cluster 55: Shell, bbox (-0.36, 2.34, 8.03) to (-0.36, 2.34, 8.03), max depth 0.0300 m, 2 samples
  cluster 56: Shell, bbox (-0.36, 6.91, 8.03) to (-0.36, 6.91, 8.03), max depth 0.0300 m, 2 samples
  cluster 57: Shell, bbox (1.56, 2.34, 8.03) to (1.56, 2.34, 8.03), max depth 0.0300 m, 2 samples
  cluster 58: Shell, bbox (1.56, 6.91, 8.03) to (1.56, 6.91, 8.03), max depth 0.0300 m, 2 samples
  cluster 59: Shell, bbox (5.40, 2.34, 8.03) to (5.40, 2.34, 8.03), max depth 0.0300 m, 2 samples
  cluster 60: Shell, bbox (5.40, 6.91, 8.03) to (5.40, 6.91, 8.03), max depth 0.0300 m, 2 samples
  cluster 61: Shell, bbox (7.32, 2.34, 8.03) to (7.32, 2.34, 8.03), max depth 0.0300 m, 2 samples
  cluster 62: Shell, bbox (7.32, 6.91, 8.03) to (7.32, 6.91, 8.03), max depth 0.0300 m, 2 samples
  cluster 63: Shell, bbox (13.08, 2.34, 8.03) to (13.08, 2.34, 8.03), max depth 0.0300 m, 2 samples
  cluster 64: Shell, bbox (13.08, 6.91, 8.03) to (13.08, 6.91, 8.03), max depth 0.0300 m, 2 samples
  cluster 65: Shell, bbox (-14.06, 7.03, 6.01) to (-14.06, 7.03, 6.01), max depth 0.0300 m, 1 samples
  cluster 66: Shell, bbox (-10.00, 7.03, 6.01) to (-10.00, 7.03, 6.01), max depth 0.0300 m, 1 samples
  cluster 67: Shell, bbox (-5.94, 7.03, 6.01) to (-5.94, 7.03, 6.01), max depth 0.0300 m, 1 samples
  cluster 68: Shell, bbox (-3.30, 7.03, 6.01) to (-3.30, 7.03, 6.01), max depth 0.0300 m, 1 samples
  cluster 69: Shell, bbox (-1.32, 7.03, 6.01) to (-1.32, 7.03, 6.01), max depth 0.0300 m, 1 samples
  cluster 70: Shell, bbox (0.60, 7.03, 6.01) to (0.60, 7.03, 6.01), max depth 0.0300 m, 1 samples
  cluster 71: Shell, bbox (2.52, 7.03, 6.01) to (2.52, 7.03, 6.01), max depth 0.0300 m, 1 samples
  cluster 72: Shell, bbox (4.44, 7.03, 6.01) to (4.44, 7.03, 6.01), max depth 0.0300 m, 1 samples
  cluster 73: Shell, bbox (6.36, 7.03, 6.01) to (6.36, 7.03, 6.01), max depth 0.0300 m, 1 samples
  cluster 74: Shell, bbox (8.28, 7.03, 6.01) to (8.28, 7.03, 6.01), max depth 0.0300 m, 1 samples
  cluster 75: Shell, bbox (10.20, 7.03, 6.01) to (10.20, 7.03, 6.01), max depth 0.0300 m, 1 samples
  cluster 76: Shell, bbox (12.12, 7.03, 6.01) to (12.12, 7.03, 6.01), max depth 0.0300 m, 1 samples
  cluster 77: Shell, bbox (14.10, 7.03, 6.01) to (14.10, 7.03, 6.01), max depth 0.0300 m, 1 samples
  cluster 78: Shell, bbox (-12.00, 7.03, 6.01) to (-12.00, 7.03, 6.01), max depth 0.0300 m, 1 samples
  cluster 79: Shell, bbox (-8.00, 7.03, 6.01) to (-8.00, 7.03, 6.01), max depth 0.0300 m, 1 samples
  cluster 80: Shell, bbox (-13.12, 2.22, 0.02) to (-12.88, 2.22, 2.80), max depth 0.0300 m, 36 samples
  cluster 81: Shell, bbox (-11.12, 2.22, 0.02) to (-10.88, 2.22, 2.80), max depth 0.0300 m, 36 samples
  cluster 82: Shell, bbox (-9.12, 2.22, 0.02) to (-8.88, 2.22, 2.80), max depth 0.0300 m, 36 samples
  cluster 83: Shell, bbox (-7.12, 2.22, 0.02) to (-6.88, 2.22, 2.80), max depth 0.0300 m, 36 samples
  cluster 84: Shell, bbox (-2.40, 2.22, 0.02) to (-2.16, 2.22, 2.80), max depth 0.0300 m, 36 samples
  cluster 85: Shell, bbox (-0.48, 2.22, 0.02) to (-0.24, 2.22, 2.80), max depth 0.0300 m, 36 samples
  cluster 86: Shell, bbox (1.44, 2.22, 0.02) to (1.68, 2.22, 2.80), max depth 0.0300 m, 36 samples
  cluster 87: Shell, bbox (3.36, 2.22, 0.02) to (3.60, 2.22, 2.80), max depth 0.0300 m, 36 samples
  cluster 88: Shell, bbox (5.28, 2.22, 0.02) to (5.52, 2.22, 2.80), max depth 0.0300 m, 36 samples
  cluster 89: Shell, bbox (7.20, 2.22, 0.02) to (7.44, 2.22, 2.80), max depth 0.0300 m, 36 samples
  cluster 90: Shell, bbox (9.12, 2.22, 0.02) to (9.36, 2.22, 2.80), max depth 0.0300 m, 36 samples
  cluster 91: Shell, bbox (11.04, 2.22, 0.02) to (11.28, 2.22, 2.80), max depth 0.0300 m, 36 samples
  cluster 92: Shell, bbox (12.96, 2.22, 0.02) to (13.20, 2.22, 2.80), max depth 0.0300 m, 36 samples
  cluster 93: Shell, bbox (-10.00, 4.62, 8.03) to (-10.00, 4.62, 8.03), max depth 0.0300 m, 1 samples
  cluster 94: Shell, bbox (5.40, 4.62, 8.03) to (5.40, 4.62, 8.03), max depth 0.0300 m, 1 samples
CLEARANCE Level_C5_Monument/Room_D3: 4 intrusion cluster(s), max depth 0.1200 m, 2294 door samples skipped, 10410 samples
  cluster 1: Shell, bbox (-0.53, -2.95, 2.82) to (-0.40, -2.88, 2.97), max depth 0.1200 m, 18 samples
  cluster 2: Shell, bbox (0.40, -2.95, 2.82) to (0.53, -2.88, 2.97), max depth 0.1200 m, 18 samples
  cluster 3: Shell, bbox (2.88, -0.03, 2.82) to (2.95, 0.10, 2.97), max depth 0.1200 m, 18 samples
  cluster 4: Shell, bbox (2.88, 0.90, 2.82) to (2.95, 1.03, 2.97), max depth 0.1200 m, 18 samples
CLEARANCE Level_C5_Monument/Room_E1: 12 intrusion cluster(s), max depth 0.2000 m, 2298 door samples skipped, 50070 samples
  cluster 1: Shell, bbox (-6.39, -4.43, 0.10) to (-5.61, -4.30, 2.95), max depth 0.2000 m, 272 samples
  cluster 2: Shell, bbox (-6.39, 4.30, 0.10) to (-5.61, 4.43, 2.95), max depth 0.2000 m, 272 samples
  cluster 3: Shell, bbox (-2.39, -4.43, 0.10) to (-1.61, -4.30, 2.95), max depth 0.2000 m, 272 samples
  cluster 4: Shell, bbox (-2.39, 4.30, 0.10) to (-1.61, 4.43, 2.95), max depth 0.2000 m, 272 samples
  cluster 5: Shell, bbox (1.61, -4.43, 0.10) to (2.39, -4.30, 2.95), max depth 0.2000 m, 272 samples
  cluster 6: Shell, bbox (1.61, 4.30, 0.10) to (2.39, 4.43, 2.95), max depth 0.2000 m, 272 samples
  cluster 7: Shell, bbox (5.61, -4.43, 0.10) to (6.39, -4.30, 2.95), max depth 0.2000 m, 272 samples
  cluster 8: Shell, bbox (5.61, 4.30, 0.10) to (6.39, 4.43, 2.95), max depth 0.2000 m, 272 samples
  cluster 9: Shell, bbox (-9.95, -0.53, 2.82) to (-9.88, -0.41, 2.97), max depth 0.1200 m, 18 samples
  cluster 10: Shell, bbox (-9.95, 0.41, 2.82) to (-9.88, 0.53, 2.97), max depth 0.1200 m, 18 samples
  cluster 11: Shell, bbox (9.88, -0.53, 2.82) to (9.95, -0.41, 2.97), max depth 0.1200 m, 18 samples
  cluster 12: Shell, bbox (9.88, 0.41, 2.82) to (9.95, 0.53, 2.97), max depth 0.1200 m, 18 samples
CLEARANCE Level_C5_Monument/Room_E5: 1 intrusion cluster(s), max depth 0.1700 m, 767 door samples skipped, 15105 samples
  cluster 1: Shell, bbox (-4.95, -0.60, 2.02) to (-4.83, 0.60, 2.57), max depth 0.1700 m, 233 samples
CLEARANCE Level_C5_Monument/Room_H1: 27 intrusion cluster(s), max depth 0.4900 m, 5775 door samples skipped, 87540 samples
  cluster 1: Shell, bbox (-15.89, -8.14, 0.15) to (-15.51, -6.86, 2.86), max depth 0.4900 m, 430 samples
  cluster 2: Shell, bbox (-15.89, 4.96, 0.15) to (-15.51, 6.24, 2.86), max depth 0.4900 m, 430 samples
  cluster 3: Shell, bbox (-15.89, 9.36, 0.15) to (-15.51, 10.64, 2.86), max depth 0.4900 m, 430 samples
  cluster 4: Shell, bbox (-15.89, 13.76, 0.15) to (-15.51, 15.04, 2.86), max depth 0.4900 m, 430 samples
  cluster 5: Shell, bbox (-15.04, 15.51, 0.15) to (-13.76, 15.89, 2.86), max depth 0.4900 m, 430 samples
  cluster 6: Shell, bbox (-10.64, 15.51, 0.15) to (-9.36, 15.89, 2.86), max depth 0.4900 m, 430 samples
  cluster 7: Shell, bbox (-6.24, 15.51, 0.15) to (-4.96, 15.89, 2.86), max depth 0.4900 m, 430 samples
  cluster 8: Shell, bbox (4.96, 15.51, 0.15) to (6.24, 15.89, 2.86), max depth 0.4900 m, 430 samples
  cluster 9: Shell, bbox (9.36, 15.51, 0.15) to (10.64, 15.89, 2.86), max depth 0.4900 m, 430 samples
  cluster 10: Shell, bbox (13.76, 15.51, 0.15) to (15.04, 15.89, 2.86), max depth 0.4900 m, 430 samples
  cluster 11: Shell, bbox (15.51, -8.14, 0.15) to (15.89, -6.86, 2.86), max depth 0.4900 m, 430 samples
  cluster 12: Shell, bbox (15.51, 4.96, 0.15) to (15.89, 6.24, 2.86), max depth 0.4900 m, 430 samples
  cluster 13: Shell, bbox (15.51, 9.36, 0.15) to (15.89, 10.64, 2.86), max depth 0.4900 m, 430 samples
  cluster 14: Shell, bbox (15.51, 13.76, 0.15) to (15.89, 15.04, 2.86), max depth 0.4900 m, 430 samples
  cluster 15: Shell, bbox (-15.95, -0.53, 11.82) to (-15.88, -0.40, 11.97), max depth 0.1200 m, 20 samples
  cluster 16: Shell, bbox (-15.95, 0.41, 11.82) to (-15.88, 0.53, 11.97), max depth 0.1200 m, 20 samples
  cluster 17: Shell, bbox (-0.53, -15.95, 11.82) to (-0.40, -15.88, 11.97), max depth 0.1200 m, 20 samples
  cluster 18: Shell, bbox (-0.53, 15.88, 11.82) to (-0.40, 15.95, 11.97), max depth 0.1200 m, 20 samples
  cluster 19: Shell, bbox (0.41, -15.95, 11.82) to (0.53, -15.88, 11.97), max depth 0.1200 m, 20 samples
  cluster 20: Shell, bbox (0.41, 15.88, 11.82) to (0.53, 15.95, 11.97), max depth 0.1200 m, 20 samples
  cluster 21: Shell, bbox (10.47, -15.95, 11.82) to (10.59, -15.88, 11.97), max depth 0.1200 m, 20 samples
  cluster 22: Shell, bbox (11.41, -15.95, 11.82) to (11.53, -15.88, 11.97), max depth 0.1200 m, 20 samples
  cluster 23: Shell, bbox (15.88, -0.53, 11.82) to (15.95, -0.40, 11.97), max depth 0.1200 m, 20 samples
  cluster 24: Shell, bbox (15.88, 0.41, 11.82) to (15.95, 0.53, 11.97), max depth 0.1200 m, 20 samples
  cluster 25: Shell, bbox (-0.33, -3.83, 9.16) to (0.33, -3.17, 12.23), max depth 0.0424 m, 368 samples
  cluster 26: Shell, bbox (-0.93, -0.93, 9.17) to (0.93, 0.93, 11.94), max depth 0.0424 m, 984 samples
  cluster 27: Shell, bbox (-0.77, -0.77, 19.03) to (0.77, 0.77, 19.03), max depth 0.0300 m, 136 samples
CLEARANCE Level_C5_Monument/Room_H1@Night: 27 intrusion cluster(s), max depth 0.4900 m, 5775 door samples skipped, 88580 samples
  cluster 1: Shell, bbox (-15.89, -8.14, 0.15) to (-15.51, -6.86, 2.86), max depth 0.4900 m, 430 samples
  cluster 2: Shell, bbox (-15.89, 4.96, 0.15) to (-15.51, 6.24, 2.86), max depth 0.4900 m, 430 samples
  cluster 3: Shell, bbox (-15.89, 9.36, 0.15) to (-15.51, 10.64, 2.86), max depth 0.4900 m, 430 samples
  cluster 4: Shell, bbox (-15.89, 13.76, 0.15) to (-15.51, 15.04, 2.86), max depth 0.4900 m, 430 samples
  cluster 5: Shell, bbox (-15.04, 15.51, 0.15) to (-13.76, 15.89, 2.86), max depth 0.4900 m, 430 samples
  cluster 6: Shell, bbox (-10.64, 15.51, 0.15) to (-9.36, 15.89, 2.86), max depth 0.4900 m, 430 samples
  cluster 7: Shell, bbox (-6.24, 15.51, 0.15) to (-4.96, 15.89, 2.86), max depth 0.4900 m, 430 samples
  cluster 8: Shell, bbox (4.96, 15.51, 0.15) to (6.24, 15.89, 2.86), max depth 0.4900 m, 430 samples
  cluster 9: Shell, bbox (9.36, 15.51, 0.15) to (10.64, 15.89, 2.86), max depth 0.4900 m, 430 samples
  cluster 10: Shell, bbox (13.76, 15.51, 0.15) to (15.04, 15.89, 2.86), max depth 0.4900 m, 430 samples
  cluster 11: Shell, bbox (15.51, -8.14, 0.15) to (15.89, -6.86, 2.86), max depth 0.4900 m, 430 samples
  cluster 12: Shell, bbox (15.51, 4.96, 0.15) to (15.89, 6.24, 2.86), max depth 0.4900 m, 430 samples
  cluster 13: Shell, bbox (15.51, 9.36, 0.15) to (15.89, 10.64, 2.86), max depth 0.4900 m, 430 samples
  cluster 14: Shell, bbox (15.51, 13.76, 0.15) to (15.89, 15.04, 2.86), max depth 0.4900 m, 430 samples
  cluster 15: Shell, bbox (-15.95, -0.53, 11.82) to (-15.88, -0.40, 11.97), max depth 0.1200 m, 20 samples
  cluster 16: Shell, bbox (-15.95, 0.41, 11.82) to (-15.88, 0.53, 11.97), max depth 0.1200 m, 20 samples
  cluster 17: Shell, bbox (-0.53, -15.95, 11.82) to (-0.40, -15.88, 11.97), max depth 0.1200 m, 20 samples
  cluster 18: Shell, bbox (-0.53, 15.88, 11.82) to (-0.40, 15.95, 11.97), max depth 0.1200 m, 20 samples
  cluster 19: Shell, bbox (0.41, -15.95, 11.82) to (0.53, -15.88, 11.97), max depth 0.1200 m, 20 samples
  cluster 20: Shell, bbox (0.41, 15.88, 11.82) to (0.53, 15.95, 11.97), max depth 0.1200 m, 20 samples
  cluster 21: Shell, bbox (10.47, -15.95, 11.82) to (10.59, -15.88, 11.97), max depth 0.1200 m, 20 samples
  cluster 22: Shell, bbox (11.41, -15.95, 11.82) to (11.53, -15.88, 11.97), max depth 0.1200 m, 20 samples
  cluster 23: Shell, bbox (15.88, -0.53, 11.82) to (15.95, -0.40, 11.97), max depth 0.1200 m, 20 samples
  cluster 24: Shell, bbox (15.88, 0.41, 11.82) to (15.95, 0.53, 11.97), max depth 0.1200 m, 20 samples
  cluster 25: Shell, bbox (-0.33, -3.83, 9.16) to (0.33, -3.17, 12.23), max depth 0.0424 m, 368 samples
  cluster 26: Shell, bbox (-0.93, -0.93, 9.17) to (0.93, 0.93, 11.94), max depth 0.0424 m, 984 samples
  cluster 27: Shell, bbox (-0.77, -0.77, 19.03) to (0.77, 0.77, 19.03), max depth 0.0300 m, 136 samples
CLEARANCE Level_C5_Monument/Room_N1: 4 intrusion cluster(s), max depth 0.1200 m, 2294 door samples skipped, 14400 samples
  cluster 1: Shell, bbox (-0.53, -3.95, 2.82) to (-0.41, -3.88, 2.97), max depth 0.1200 m, 18 samples
  cluster 2: Shell, bbox (-0.53, 3.88, 2.82) to (-0.41, 3.95, 2.97), max depth 0.1200 m, 18 samples
  cluster 3: Shell, bbox (0.41, -3.95, 2.82) to (0.53, -3.88, 2.97), max depth 0.1200 m, 18 samples
  cluster 4: Shell, bbox (0.41, 3.88, 2.82) to (0.53, 3.95, 2.97), max depth 0.1200 m, 18 samples
CLEARANCE Level_C5_Monument/Room_N2: 4 intrusion cluster(s), max depth 0.1200 m, 2294 door samples skipped, 14400 samples
  cluster 1: Shell, bbox (-0.53, -3.95, 2.82) to (-0.41, -3.88, 2.97), max depth 0.1200 m, 18 samples
  cluster 2: Shell, bbox (-0.53, 3.88, 2.82) to (-0.41, 3.95, 2.97), max depth 0.1200 m, 18 samples
  cluster 3: Shell, bbox (0.41, -3.95, 2.82) to (0.53, -3.88, 2.97), max depth 0.1200 m, 18 samples
  cluster 4: Shell, bbox (0.41, 3.88, 2.82) to (0.53, 3.95, 2.97), max depth 0.1200 m, 18 samples
CLEARANCE Level_C5_Monument/Room_N3: 4 intrusion cluster(s), max depth 0.1200 m, 2294 door samples skipped, 14400 samples
  cluster 1: Shell, bbox (-0.53, -3.95, 2.82) to (-0.41, -3.88, 2.97), max depth 0.1200 m, 18 samples
  cluster 2: Shell, bbox (-0.53, 3.88, 2.82) to (-0.41, 3.95, 2.97), max depth 0.1200 m, 18 samples
  cluster 3: Shell, bbox (0.41, -3.95, 2.82) to (0.53, -3.88, 2.97), max depth 0.1200 m, 18 samples
  cluster 4: Shell, bbox (0.41, 3.88, 2.82) to (0.53, 3.95, 2.97), max depth 0.1200 m, 18 samples
CLEARANCE Level_C5_Monument/Room_N6: 2 intrusion cluster(s), max depth 0.1200 m, 1147 door samples skipped, 8320 samples
  cluster 1: Shell, bbox (-0.53, -2.95, 2.82) to (-0.40, -2.88, 2.97), max depth 0.1200 m, 18 samples
  cluster 2: Shell, bbox (0.40, -2.95, 2.82) to (0.53, -2.88, 2.97), max depth 0.1200 m, 18 samples
CLEARANCE Level_C5_Monument/Room_S1: 3 intrusion cluster(s), max depth 0.2900 m, 17 door samples skipped, 41436 samples
  cluster 1: Shell, bbox (-6.24, 13.71, 0.15) to (-4.96, 13.88, 2.86), max depth 0.2900 m, 328 samples
  cluster 2: Shell, bbox (4.96, 13.71, 0.15) to (6.24, 13.88, 2.86), max depth 0.2900 m, 328 samples
  cluster 3: Shell, bbox (-6.99, -13.99, 2.52) to (6.99, 13.98, 3.00), max depth 0.1800 m, 7420 samples
CLEARANCE Level_C5_Monument/Room_S2: 4 intrusion cluster(s), max depth 0.1200 m, 2294 door samples skipped, 21350 samples
  cluster 1: Shell, bbox (-0.53, -5.95, 2.82) to (-0.41, -5.88, 2.97), max depth 0.1200 m, 18 samples
  cluster 2: Shell, bbox (-0.53, 5.88, 2.82) to (-0.41, 5.95, 2.97), max depth 0.1200 m, 18 samples
  cluster 3: Shell, bbox (0.41, -5.95, 2.82) to (0.53, -5.88, 2.97), max depth 0.1200 m, 18 samples
  cluster 4: Shell, bbox (0.41, 5.88, 2.82) to (0.53, 5.95, 2.97), max depth 0.1200 m, 18 samples
CLEARANCE Level_C5_Monument/Room_S3: 3 intrusion cluster(s), max depth 0.1200 m, 2401 door samples skipped, 53065 samples
  cluster 1: Shell, bbox (-0.53, -11.95, 2.82) to (-0.40, -11.88, 2.97), max depth 0.1200 m, 18 samples
  cluster 2: Shell, bbox (0.40, -11.95, 2.82) to (0.53, -11.88, 2.97), max depth 0.1200 m, 18 samples
  cluster 3: Shell, bbox (-1.99, 9.36, 8.77) to (1.99, 11.99, 8.99), max depth 0.1116 m, 1475 samples
CLEARANCE Level_C5_Monument/Room_S4: 4 intrusion cluster(s), max depth 0.1200 m, 2294 door samples skipped, 16410 samples
  cluster 1: Shell, bbox (-0.53, -4.95, 2.82) to (-0.41, -4.88, 2.97), max depth 0.1200 m, 18 samples
  cluster 2: Shell, bbox (-0.53, 4.88, 2.82) to (-0.41, 4.95, 2.97), max depth 0.1200 m, 18 samples
  cluster 3: Shell, bbox (0.41, -4.95, 2.82) to (0.53, -4.88, 2.97), max depth 0.1200 m, 18 samples
  cluster 4: Shell, bbox (0.41, 4.88, 2.82) to (0.53, 4.95, 2.97), max depth 0.1200 m, 18 samples
CLEARANCE Level_C5_Monument/Room_W1: 14 intrusion cluster(s), max depth 0.2000 m, 3675 door samples skipped, 50065 samples
  cluster 1: Shell, bbox (-6.39, -4.43, 0.10) to (-5.61, -4.30, 2.95), max depth 0.2000 m, 272 samples
  cluster 2: Shell, bbox (-6.39, 4.30, 0.10) to (-5.61, 4.43, 2.95), max depth 0.2000 m, 272 samples
  cluster 3: Shell, bbox (-2.39, 4.30, 0.10) to (-1.61, 4.43, 2.95), max depth 0.2000 m, 272 samples
  cluster 4: Shell, bbox (1.61, 4.30, 0.10) to (2.39, 4.43, 2.95), max depth 0.2000 m, 272 samples
  cluster 5: Shell, bbox (5.61, -4.43, 0.10) to (6.39, -4.30, 2.95), max depth 0.2000 m, 272 samples
  cluster 6: Shell, bbox (5.61, 4.30, 0.10) to (6.39, 4.43, 2.95), max depth 0.2000 m, 272 samples
  cluster 7: Shell, bbox (-2.39, -4.43, 0.10) to (-1.65, -4.30, 2.95), max depth 0.2000 m, 179 samples
  cluster 8: Shell, bbox (1.65, -4.43, 0.10) to (2.39, -4.30, 2.95), max depth 0.2000 m, 179 samples
  cluster 9: Shell, bbox (-9.95, -0.53, 2.82) to (-9.88, -0.41, 2.97), max depth 0.1200 m, 18 samples
  cluster 10: Shell, bbox (-9.95, 0.41, 2.82) to (-9.88, 0.53, 2.97), max depth 0.1200 m, 18 samples
  cluster 11: Shell, bbox (-0.53, -4.45, 2.82) to (-0.40, -4.38, 2.97), max depth 0.1200 m, 18 samples
  cluster 12: Shell, bbox (0.40, -4.45, 2.82) to (0.53, -4.38, 2.97), max depth 0.1200 m, 18 samples
  cluster 13: Shell, bbox (9.88, -0.53, 2.82) to (9.95, -0.41, 2.97), max depth 0.1200 m, 18 samples
  cluster 14: Shell, bbox (9.88, 0.41, 2.82) to (9.95, 0.53, 2.97), max depth 0.1200 m, 18 samples
CLEARANCE Level_C5_Monument/Room_W2: 4 intrusion cluster(s), max depth 0.1200 m, 2348 door samples skipped, 256740 samples
  cluster 1: Shell, bbox (-39.95, -0.53, 14.82) to (-39.88, -0.40, 14.97), max depth 0.1200 m, 20 samples
  cluster 2: Shell, bbox (-39.95, 0.40, 14.82) to (-39.88, 0.53, 14.97), max depth 0.1200 m, 20 samples
  cluster 3: Shell, bbox (39.88, -0.53, 2.82) to (39.95, -0.40, 2.97), max depth 0.1200 m, 18 samples
  cluster 4: Shell, bbox (39.88, 0.40, 2.82) to (39.95, 0.53, 2.97), max depth 0.1200 m, 18 samples
CLEARANCE Level_C5_Monument/Room_W4: 4 intrusion cluster(s), max depth 0.1200 m, 2294 door samples skipped, 9870 samples
  cluster 1: Shell, bbox (-0.53, 2.88, 2.82) to (-0.40, 2.95, 2.97), max depth 0.1200 m, 18 samples
  cluster 2: Shell, bbox (0.40, 2.88, 2.82) to (0.53, 2.95, 2.97), max depth 0.1200 m, 18 samples
  cluster 3: Shell, bbox (2.88, -0.53, 2.82) to (2.95, -0.40, 2.97), max depth 0.1200 m, 18 samples
  cluster 4: Shell, bbox (2.88, 0.40, 2.82) to (2.95, 0.53, 2.97), max depth 0.1200 m, 18 samples
```

### Sandbox_Boullee_02

Fallback process exit code `1`.

```text
CLEARANCE Sandbox_Boullee_02/Room_A: 6 intrusion cluster(s), max depth 0.1200 m, 3441 door samples skipped, 11420 samples
  cluster 1: Shell, bbox (-2.95, -0.53, 2.82) to (-2.88, -0.40, 2.97), max depth 0.1200 m, 18 samples
  cluster 2: Shell, bbox (-2.95, 0.40, 2.82) to (-2.88, 0.53, 2.97), max depth 0.1200 m, 18 samples
  cluster 3: Shell, bbox (-0.53, 2.88, 2.82) to (-0.40, 2.95, 2.97), max depth 0.1200 m, 18 samples
  cluster 4: Shell, bbox (0.40, 2.88, 2.82) to (0.53, 2.95, 2.97), max depth 0.1200 m, 18 samples
  cluster 5: Shell, bbox (2.88, -0.53, 2.82) to (2.95, -0.40, 2.97), max depth 0.1200 m, 18 samples
  cluster 6: Shell, bbox (2.88, 0.40, 2.82) to (2.95, 0.53, 2.97), max depth 0.1200 m, 18 samples
CLEARANCE Sandbox_Boullee_02/Room_B: 24 intrusion cluster(s), max depth 0.9000 m, 2383 door samples skipped, 104715 samples
  cluster 1: Shell, bbox (-6.85, -3.92, 0.04) to (-6.10, -2.42, 2.84), max depth 0.9000 m, 536 samples
  cluster 2: Shell, bbox (6.10, -3.92, 0.04) to (6.85, -2.42, 2.84), max depth 0.9000 m, 536 samples
  cluster 3: Shell, bbox (-6.85, -0.25, 0.04) to (-6.10, 1.25, 2.84), max depth 0.9000 m, 536 samples
  cluster 4: Shell, bbox (-6.85, 3.42, 0.04) to (-6.10, 4.92, 2.84), max depth 0.9000 m, 536 samples
  cluster 5: Shell, bbox (6.10, -0.25, 0.04) to (6.85, 1.25, 2.84), max depth 0.9000 m, 536 samples
  cluster 6: Shell, bbox (6.10, 3.42, 0.04) to (6.85, 4.92, 2.84), max depth 0.9000 m, 536 samples
  cluster 7: Shell, bbox (-6.88, -12.88, 8.13) to (-5.71, -11.71, 10.99), max depth 0.3000 m, 606 samples
  cluster 8: Shell, bbox (5.71, -12.88, 8.13) to (6.88, -11.71, 10.99), max depth 0.3000 m, 606 samples
  cluster 9: Shell, bbox (-6.88, -9.69, 8.13) to (-6.70, -8.71, 10.99), max depth 0.3000 m, 303 samples
  cluster 10: Shell, bbox (-6.88, -6.69, 8.13) to (-6.70, -5.71, 10.99), max depth 0.3000 m, 303 samples
  cluster 11: Shell, bbox (-6.88, 6.71, 8.13) to (-6.70, 7.69, 10.99), max depth 0.3000 m, 303 samples
  cluster 12: Shell, bbox (-6.88, 9.21, 8.13) to (-6.70, 10.19, 10.99), max depth 0.3000 m, 303 samples
  cluster 13: Shell, bbox (-6.88, 11.71, 8.13) to (-6.70, 12.69, 10.99), max depth 0.3000 m, 303 samples
  cluster 14: Shell, bbox (-0.49, -12.88, 8.13) to (0.49, -12.70, 10.99), max depth 0.3000 m, 303 samples
  cluster 15: Shell, bbox (2.61, -12.88, 8.13) to (3.59, -12.70, 10.99), max depth 0.3000 m, 303 samples
  cluster 16: Shell, bbox (6.70, -9.69, 8.13) to (6.88, -8.71, 10.99), max depth 0.3000 m, 303 samples
  cluster 17: Shell, bbox (6.70, -6.69, 8.13) to (6.88, -5.71, 10.99), max depth 0.3000 m, 303 samples
  cluster 18: Shell, bbox (6.70, 6.71, 8.13) to (6.88, 7.69, 10.99), max depth 0.3000 m, 303 samples
  cluster 19: Shell, bbox (6.70, 9.21, 8.13) to (6.88, 10.19, 10.99), max depth 0.3000 m, 303 samples
  cluster 20: Shell, bbox (6.70, 11.71, 8.13) to (6.88, 12.69, 10.99), max depth 0.3000 m, 303 samples
  cluster 21: Shell, bbox (-4.53, -12.95, 10.82) to (-4.40, -12.88, 10.97), max depth 0.1200 m, 20 samples
  cluster 22: Shell, bbox (-3.60, -12.95, 10.82) to (-3.47, -12.88, 10.97), max depth 0.1200 m, 20 samples
  cluster 23: Shell, bbox (0.97, 12.88, 10.82) to (1.10, 12.95, 10.97), max depth 0.1200 m, 20 samples
  cluster 24: Shell, bbox (1.90, 12.88, 10.82) to (2.03, 12.95, 10.97), max depth 0.1200 m, 20 samples
CLEARANCE Sandbox_Boullee_02/Room_E: 4 intrusion cluster(s), max depth 0.1200 m, 2294 door samples skipped, 9870 samples
  cluster 1: Shell, bbox (-0.53, -2.95, 2.82) to (-0.40, -2.88, 2.97), max depth 0.1200 m, 18 samples
  cluster 2: Shell, bbox (-0.53, 2.88, 2.82) to (-0.40, 2.95, 2.97), max depth 0.1200 m, 18 samples
  cluster 3: Shell, bbox (0.40, -2.95, 2.82) to (0.53, -2.88, 2.97), max depth 0.1200 m, 18 samples
  cluster 4: Shell, bbox (0.40, 2.88, 2.82) to (0.53, 2.95, 2.97), max depth 0.1200 m, 18 samples
CLEARANCE Sandbox_Boullee_02/Room_H: 25 intrusion cluster(s), max depth 2.4602 m, 2292 door samples skipped, 84699 samples
  cluster 1: Shell, bbox (-11.19, -11.19, 5.00) to (11.19, 11.19, 6.80), max depth 2.4602 m, 13742 samples
  cluster 2: Shell, bbox (-9.22, -3.77, 0.05) to (-9.08, -3.54, 0.34), max depth 0.1259 m, 43 samples
  cluster 3: Shell, bbox (-9.22, 3.54, 0.05) to (-9.08, 3.77, 0.34), max depth 0.1259 m, 43 samples
  cluster 4: Shell, bbox (-3.77, -9.22, 0.05) to (-3.54, -9.08, 0.34), max depth 0.1259 m, 43 samples
  cluster 5: Shell, bbox (3.54, -9.22, 0.05) to (3.77, -9.08, 0.34), max depth 0.1259 m, 43 samples
  cluster 6: Shell, bbox (9.08, -3.77, 0.05) to (9.22, -3.54, 0.34), max depth 0.1259 m, 43 samples
  cluster 7: Shell, bbox (9.08, 3.54, 0.05) to (9.22, 3.77, 0.34), max depth 0.1259 m, 43 samples
  cluster 8: Shell, bbox (-3.13, 11.08, 2.82) to (-3.01, 11.15, 2.97), max depth 0.1200 m, 18 samples
  cluster 9: Shell, bbox (-2.19, 11.08, 2.82) to (-2.07, 11.15, 2.97), max depth 0.1200 m, 18 samples
  cluster 10: Shell, bbox (2.07, 11.08, 2.82) to (2.20, 11.15, 2.97), max depth 0.1200 m, 18 samples
  cluster 11: Shell, bbox (3.01, 11.08, 2.82) to (3.13, 11.15, 2.97), max depth 0.1200 m, 18 samples
  cluster 12: Shell, bbox (-7.96, -6.24, 0.05) to (-7.66, -5.80, 0.34), max depth 0.1071 m, 62 samples
  cluster 13: Shell, bbox (-7.96, 5.80, 0.05) to (-7.66, 6.24, 0.34), max depth 0.1071 m, 62 samples
  cluster 14: Shell, bbox (-6.24, -7.96, 0.05) to (-5.80, -7.66, 0.34), max depth 0.1071 m, 62 samples
  cluster 15: Shell, bbox (-6.24, 7.66, 0.05) to (-5.80, 7.96, 0.34), max depth 0.1071 m, 62 samples
  cluster 16: Shell, bbox (5.80, -7.96, 0.05) to (6.24, -7.66, 0.34), max depth 0.1071 m, 62 samples
  cluster 17: Shell, bbox (5.80, 7.66, 0.05) to (6.24, 7.96, 0.34), max depth 0.1071 m, 62 samples
  cluster 18: Shell, bbox (7.66, -6.24, 0.05) to (7.96, -5.80, 0.34), max depth 0.1071 m, 62 samples
  cluster 19: Shell, bbox (7.66, 5.80, 0.05) to (7.96, 6.24, 0.34), max depth 0.1071 m, 62 samples
  cluster 20: Shell, bbox (-9.74, -1.52, 0.05) to (-9.71, -1.40, 0.34), max depth 0.0352 m, 25 samples
  cluster 21: Shell, bbox (-9.74, 1.40, 0.05) to (-9.71, 1.52, 0.34), max depth 0.0352 m, 25 samples
  cluster 22: Shell, bbox (-1.52, -9.74, 0.05) to (-1.40, -9.71, 0.34), max depth 0.0352 m, 25 samples
  cluster 23: Shell, bbox (1.40, -9.74, 0.05) to (1.52, -9.71, 0.34), max depth 0.0352 m, 25 samples
  cluster 24: Shell, bbox (9.71, -1.52, 0.05) to (9.74, -1.40, 0.34), max depth 0.0352 m, 25 samples
  cluster 25: Shell, bbox (9.71, 1.40, 0.05) to (9.74, 1.52, 0.34), max depth 0.0352 m, 25 samples
```
