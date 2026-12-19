"""blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/ch8/garden/P8/study.py

借景 P8: the right turn into the study lane and the study furnishings (approved blockout, Documentation/GDD/c8/Latest/
P8_Review.md). Same kit as P6/passage.py: bevelled boxes in player metres (x, y up, z), one mesh per group and tone.

  StudyDress   soft or overhead pieces: door hood roof and lintel, plaque, lanterns, hanging lattice friezes,
               rolled blinds, rug, partition dado and blind lattice windows, the hanging lantern, orchid leaves.
  BambooWall   bamboo court retaining wall where borrowed stair B lands (approved blockout, P8_Review.md §3):
               battered rubble flanks, dressed plinth, pilasters, coping, the recessed stair bay with jambs, lintel
               and threshold, weep holes, moss, planting strips and the worn foot slab. Visual only, no colliders;
               replaces the procedural "Bamboo retaining courses".
  StudyFurnish solid furniture that the campaign gives colliders (C8PropCollision "StudyFurnish/"): the two hood
               posts, bookcase with books, curio shelf, flower stand and pot.
  PavStair     round 2 (还亭登塔): cheek stringers, cap strips and solid soffit for the borrowed pavilion's stair,
               plus the landing beam under the column feet. Piece-local; installed under each copy of the piece.
  PavPodium    round 2: dressed podium replacing the plain masonry block under the source pavilion.
  PavShaft     round 2: ashlar shaft with quoins, string courses and corbel table under the return terrace.
  NightGate    round 2: carved pier at the east abutment where stair F lands.
  IslandCourt  round 2: kerb band and mirror-lake medallion inlaid over the island flags.
  GorgePierD / GorgePierGate  round 2: dressed buttresses (plinth, quoins, corbels, cutwaters) in the gorge stream.
Nothing here touches a support plane, the octagon window, the shortcut leaf or the dial.
"""
import bpy, bmesh, json, math, random
from mathutils import Vector, Matrix
from pathlib import Path
from collections import defaultdict

root = Path(__file__).resolve().parents[5]
out = root/'Assets/_Project/Art/GardenP8'
out.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1
rng = random.Random(817)
parts = defaultdict(list)
lamps = []
wood, red, dark, trim = 'timber', 'lacquer', 'tile', 'bronze'
ash, block, pale = 'stone', 'masonry', 'Limewash'
cloth, paper, pot, leaf, moss = 'silk', 'paper', 'clay', 'leaf', 'moss'
zone = 'StudyDress'


def box(t, x, y, z, w, h, d, yaw=0.0, pitch=0.0, roll=0.0):
    """Box centred at game (x, y, z), size w (x) × h (y) × d (z). yaw about game Y, pitch about game X (degrees)."""
    assert min(w, h, d) > .003, (t, w, h, d)
    m = (Matrix.Translation((x, z, y)) @ Matrix.Rotation(math.radians(-yaw), 4, 'Z')
         @ Matrix.Rotation(math.radians(pitch), 4, 'X') @ Matrix.Rotation(math.radians(roll), 4, 'Y')
         @ Matrix.Diagonal((w, d, h, 1)))
    parts[zone, t].append(m)


def lantern(x, y, z, hang=0.0):
    """Hexagon-read paper lantern: two timber caps, six ribs, paper body, bronze finial. Light at its centre."""
    if hang > 0:
        box(trim, x, y + .225 + hang / 2, z, .012, hang + .01, .012)
    for dy in (-.25, .25):
        box(wood, x, y + dy, z, .30, .045, .30)
        box(trim, x, y + dy * 1.12, z, .20, .02, .20)
    box(paper, x, y, z, .26, .47, .26)
    for k in range(6):
        a = k * 60
        box(wood, x + .138 * math.cos(math.radians(a)), y, z + .138 * math.sin(math.radians(a)), .018, .48, .018)
    box(red, x, y - .31, z, .05, .09, .05)
    lamps.append(dict(x=round(x, 3), y=round(y, 3), z=round(z, 3)))


# ---------------------------------------------------------------- N: door hood at the study lane (BackLane mouth)
zone = 'StudyFurnish'
for x in (26.86, 29.50):
    box(ash, x, 8.09, 9.22, .28, .18, .28)                  # stone shoe
    box(dark, x, 8.20, 9.22, .24, .04, .24)
    box(red, x, 9.43, 9.22, .19, 2.42, .19)                 # lacquer post
    box(trim, x, 8.27, 9.22, .205, .03, .205)
    box(trim, x, 10.60, 9.22, .205, .03, .205)
zone = 'StudyDress'
box(red, 28.18, 10.73, 9.22, 2.84, .2, .18)                 # lintel between the posts
box(wood, 28.18, 10.86, 9.22, 3.12, .07, .26)
for s in (-1, 1):                                           # carved brackets (雀替) under the lintel ends
    x = 28.18 + s * 1.18
    box(wood, x, 10.55, 9.22, .44, .16, .1)
    box(wood, x + s * .07, 10.43, 9.22, .28, .1, .09)
    box(trim, x - s * .12, 10.49, 9.17, .06, .06, .012)
# blank plaque on the lintel face (text later through UiText; text area 1.18 × 0.28 m)
box(wood, 28.18, 10.72, 9.115, 1.40, .40, .035)
box(dark, 28.18, 10.72, 9.095, 1.24, .30, .012)
for dy in (-.19, .19):
    box(trim, 28.18, 10.72 + dy, 9.092, 1.36, .012, .012)
# hood: joists, boarding, tiled skin pitched down toward the gallery, eaves tiles, ridge
for i in range(15):
    box(wood, 26.98 + i * .172, 10.93, 9.05, .05, .06, 1.08)
box(wood, 28.18, 10.975, 9.05, 3.06, .03, 1.1)
box(dark, 28.18, 11.02, 9.02, 3.36, .06, 1.22, pitch=9)
for i in range(18):                                         # roll tiles
    box(dark, 26.68 + i * .177, 11.07, 9.02, .07, .045, 1.2, pitch=9)
for i in range(18):                                         # eaves end tiles (瓦当)
    box(trim, 26.68 + i * .177, 10.95, 8.45, .085, .085, .08)
box(dark, 28.18, 11.11, 9.52, 3.42, .09, .14)
lantern(27.35, 10.35, 8.82, hang=.33)
lantern(29.01, 10.35, 8.82, hang=.33)

# ---------------------------------------------------------------- S: the study terrace
def frieze(a, b, fixed, along_z, y0=10.55, y1=11.30):
    """Hanging lattice (挂落): rails, stiles and a stepped fret between them, bottom edge above head height."""
    L = b - a
    c = (a + b) / 2

    def M(t, u, y, w, h, d=.045):
        if along_z: box(t, fixed, y, u, d, h, w)
        else: box(t, u, y, fixed, w, h, d)
    M(wood, c, y1 - .025, L, .05, .06)
    M(wood, c, y0 + .02, L, .04, .05)
    M(red, c, y1 - .07, L, .03, .03)
    n = max(2, round(L / .26))
    for i in range(n + 1):
        M(wood, a + i * L / n, (y0 + y1) / 2, .025, y1 - y0 - .04)
    for i in range(n):
        u = a + (i + .5) * L / n
        step = .09 if i % 2 else .16
        M(wood, u, y0 + .19, L / n - .02, .018, .03)
        M(wood, u, y0 + .19 + step, (L / n) * .46, .018, .03)
        M(wood, u - L / n * .23, y0 + .19 + step / 2, .018, step, .022)
        M(wood, u + L / n * .23, y0 + .19 + step / 2, .018, step, .022)

frieze(16.90, 17.95, 20.30, True)
frieze(18.19, 21.11, 20.30, True)
frieze(21.35, 22.20, 20.30, True)
frieze(20.42, 26.48, 16.88, False)

# rolled bamboo blinds tied up under the west frieze
for z in (17.42, 19.65, 21.78):
    for k in range(5):
        box(wood, 20.36, 10.47 + (k - 2) * .022, z, .03 + .02 * (2 - abs(k - 2)), .026,
            (1.1 if z != 19.65 else 2.4) - .03 * abs(k - 2) - .007 * k)
    for dz in (-.4, .4):
        box(red, 20.36, 10.47, z + dz * (2 if z == 19.65 else 1), .19, .16, .018)

# rug: field, lacquer border and a thin bronze key line, all lifted off the flags (no shared plane)
box(dark, 23.6, 8.008, 19.4, 3.0, .012, 2.1)
for dz in (-1.0, 1.0):
    box(red, 23.6, 8.016, 19.4 + dz, 3.0, .006, .1)
for dx in (-1.45, 1.45):
    box(red, 23.6 + dx, 8.0155, 19.4, .1, .006, 1.9)  # stops short of the cross strips: no shared top face
for dz in (-.86, .86):
    box(trim, 23.6, 8.0155, 19.4 + dz, 2.7, .004, .02)

lantern(23.6, 10.45, 19.4, hang=.85)

# partition outer face (seen from the terrace, south of the study): stone dado with coping, blind lattice windows
box(block, 26.575, 8.40, 12.75, .04, .78, 7.7)
box(ash, 26.565, 8.82, 12.75, .07, .07, 7.76)
for zc in (12.4, 15.1):
    box(dark, 26.59, 9.55, zc, .02, 1.1, 1.1)
    for d in (-.53, .53):
        box(wood, 26.555, 9.55 + d, zc, .05, .08, 1.14)
        box(wood, 26.556, 9.55, zc + d, .048, .98, .08)
    for k in range(-3, 4):
        box(wood, 26.565, 9.55 + k * .14, zc, .03, .022, 1.0)
        box(wood, 26.568, 9.55, zc + k * .14, .024, 1.0, .022)
    box(ash, 26.56, 8.95, zc, .08, .06, 1.26)

# ---------------------------------------------------------------- furniture with colliders
zone = 'StudyFurnish'
def shelf(x, z0, z1, y0, y1, rows, depth=.34):
    zc = (z0 + z1) / 2
    W = z1 - z0
    box(red, x + depth / 2 - .015, (y0 + y1) / 2 + .01, zc, .02, y1 - y0 - .03, W - .04)       # back panel
    for zz in (z0 + .025, z1 - .025):
        box(wood, x, (y0 + y1) / 2, zz, depth, y1 - y0, .05)
    for i in range(rows + 1):
        box(wood, x + .005, y0 + .06 + i * (y1 - y0 - .12) / rows, zc, depth - .03, .04, W - .06)
    box(wood, x, y1 + .03, zc, depth + .06, .06, W + .06)
    box(dark, x + .005, y0 + .031, zc, depth - .05, .058, W - .12)
    return [y0 + .08 + i * (y1 - y0 - .12) / rows for i in range(rows)], (y1 - y0 - .12) / rows

levels, pitch = shelf(26.42, 16.86, 18.24, 8.0, 10.2, 5)
for k, y in enumerate(levels):
    z = 16.93
    while z < 18.15:
        if rng.random() < .22 and k % 2 and z + .26 < 18.19:   # a lying stack, kept inside the side panels
            n = rng.randint(2, 4)
            for j in range(n):
                box(rng.choice([dark, cloth, red]), 26.43, y + .01 + j * .022, z + .12, .22 - .012 * j, .024, .24 - .015 * j)
            z += .30
            continue
        t = .035 + rng.random() * .03
        h = pitch * (.55 + .35 * rng.random())
        box(rng.choice([dark, dark, red, red, cloth]), 26.44, y + h / 2 - .002, z + t / 2, .2 + .06 * rng.random(), h, t,
            yaw=0, pitch=0)
        z += t + .006
        if rng.random() < .06: z += .1

levels, pitch = shelf(26.42, 20.84, 22.22, 8.0, 10.1, 4)
for k, y in enumerate(levels):                               # curio: one object per bay, asymmetric dividers
    split = 21.25 if k % 2 else 21.78
    box(wood, 26.42, y + pitch / 2 - .02, split, .30, pitch - .04, .03)
    zc_a, zc_b = (20.88 + split) / 2, (split + 22.18) / 2
    if k == 0:
        box(pot, 26.43, y + .13, zc_a, .16, .26, .16); box(pot, 26.43, y + .27, zc_a, .08, .05, .08)
        box(trim, 26.43, y + .07, zc_b, .2, .14, .14)
    elif k == 1:
        box(ash, 26.43, y + .1, zc_a, .18, .2, .12, yaw=14)
        for j in range(3): box((dark, red, cloth)[j], 26.43, y + .011 + j * .022, zc_b, .2 - .012 * j, .026, .3 - .02 * j)
    elif k == 2:
        box(trim, 26.43, y + .11, zc_a, .12, .22, .12); box(trim, 26.43, y + .24, zc_a, .06, .05, .06)
        box(pot, 26.43, y + .06, zc_b, .24, .12, .24)
    else:
        box(cloth, 26.43, y + .16, zc_b, .06, .32, .06, pitch=12); box(cloth, 26.44, y + .15, zc_b + .07, .05, .3, .06, pitch=-9)
        box(pot, 26.43, y + .09, zc_b, .14, .18, .14)

# flower stand and pot (SE corner); the orchid leaves stay soft
box(wood, 25.95, 8.86, 17.25, .42, .04, .42)
box(wood, 25.95, 8.81, 17.25, .38, .06, .38)
for sx in (-1, 1):
    for sz in (-1, 1):
        box(wood, 25.95 + sx * .162, 8.416, 17.25 + sz * .162, .04, .828, .04)
box(wood, 25.95, 8.16, 17.25, .36, .025, .36)
box(pot, 25.95, 8.97, 17.25, .26, .18, .26)
zone = 'StudyDress'
box(dark, 25.95, 9.05, 17.25, .22, .016, .22)     # soil: roots the leaves, sunk 2 mm below the rim
for k in range(11):
    a = k * 33
    L = .28 + .18 * rng.random()
    r = .03 + .04 * rng.random()
    box(leaf, 25.95 + math.cos(math.radians(a)) * r, 9.035 + L / 2, 17.25 + math.sin(math.radians(a)) * r,
        .022, L, .006, yaw=-a, pitch=0)


# ---------------------------------------------------------------- ② bamboo court retaining wall (stair B lands here)
# Fixed by the game: court floor y 0, upper deck top y 3.6 with its slab front at x 19.8, stair B x 15.0-19.8,
# z +-0.8, head against the wall. Nothing may stand proud of x 19.8 inside |z| < 0.95 above the plinth.
zone = 'BambooWall'
FACE, HALF = 19.79, 2.94
batter = math.degrees(math.atan2(.05, 2.8))
box(ash, 19.85, .225, 0, .22, .45, 2 * HALF - .08)                       # dressed plinth, front 19.74
for sgn in (-1, 1):
    z0, z1 = 1.07, 2.70
    zc, zw = sgn * (z0 + z1) / 2, z1 - z0
    # battered rubble flank: front 19.79 at the plinth, 19.84 under the coping
    box(block, FACE + .125 + .025, 1.85, zc, .25, 2.8, zw, roll=batter)
    box(ash, 19.84, 1.611, sgn * 2.78, .22, 3.218, .32)                   # end pilaster, front 19.73, under the coping
    box(ash, 19.76, 3.41, sgn * (1.07 + (HALF - 1.07) / 2), .12, .38, HALF - 1.07)      # coping fascia, front 19.70
    box(ash, 19.875, 3.6125, sgn * (1.07 + (HALF + .04 - 1.07) / 2), .35, .025, HALF + .04 - 1.07)  # coping lip
    box(dark, 19.795, .62, sgn * 1.6, .02, .1, .1)                        # weep holes
    box(dark, 19.795, .62, sgn * 2.3, .02, .1, .1)
    # (moss on ledges read as flat green strokes from the deck; edge moss belongs in the material pass)
    # jamb of the stair bay
    box(ash, 19.86, 1.835, sgn * 1.01, .12, 2.77, .12)
# the bay: recessed bluestone panel, lintel, threshold stone flush with the deck edge
box(ash, 19.95, 1.70, 0, .1, 2.5, 1.9)
box(ash, 19.905, 3.10, 0, .15, .30, 2.16)
box(ash, 19.80, 3.439, 0, .04, .318, 2.14)
# planting strips at the wall foot either side of the stair: 3 cm curb, moss bed, ferns, bamboo shoots
for sgn in (-1, 1):
    za, zb = 1.25, 2.55
    box(ash, 18.98, .01, sgn * (za + zb) / 2, .06, .045, zb - za + .06)
    for zz in (za, zb):
        box(ash, 19.36, .0105, sgn * zz, .70, .046, .06)
    box(moss, 19.36, .006, sgn * (za + zb) / 2, .72, .024, zb - za - .02)
    for f in range(3):
        fx, fz = 19.2 + .2 * f, sgn * (1.5 + .42 * f)
        for k in range(9):
            a = k * 40 + 13 * f
            L = .35 + .2 * rng.random()
            tilt = 38 + 18 * rng.random()
            # frond rooted in the bed, leaning out from the crown
            rx = math.cos(math.radians(a)) * math.sin(math.radians(tilt)) * L / 2
            rz = math.sin(math.radians(a)) * math.sin(math.radians(tilt)) * L / 2
            r0 = .025 + .004 * k                     # roots spread round the crown, never sharing an end face
            rx += math.cos(math.radians(a)) * r0
            rz += math.sin(math.radians(a)) * r0
            box(leaf, fx + rx, .011 - .0013 * k + math.cos(math.radians(tilt)) * L / 2, fz + rz, .07, L, .006,
                yaw=-(a + 90), pitch=tilt)
    for k in range(4):
        hgt = 1.1 + .9 * rng.random()
        cx, cz = 19.45 + .08 * k, sgn * (1.38 + .33 * k)
        box(leaf, cx, hgt / 2 + .005, cz, .035, hgt, .035)
        for n in range(1, int(hgt / .32)):
            box(wood, cx, .005 + n * .32, cz, .045, .015, .045)
# worn foot slab where the stair comes down (flags top y -0.01); its own group, it stands alone
zone = 'BambooFoot'
box(ash, 14.85, .0, 0, .9, .022, 1.9)

# ---------------------------------------------------------------- round 2: 还亭登塔 (P8_R2_Pavilion.md, blockout)
# PavStair is in the borrowed pavilion's own frame (origin at the stair foot, +x up the run, z across); the campaign
# installs it under every copy of the piece. Treads: 18 × (.27 run, .20 rise), 1.6 wide; nosing line y = .7407x + .2.
zone = 'PavStair'
SLOPE = .2 / .27
ANG = math.degrees(math.atan(SLOPE))
L = 4.86 / math.cos(math.radians(ANG))
for sgn in (-1, 1):
    # cheek stringer (formal): its top edge follows the treads' inner corners (y = .7407x + .02), so the sawtooth of
    # the flight still reads from window G; flush outside the tread ends, never above the walking line
    cx, cy = 2.43, SLOPE * 2.43 + .02 - .30
    box(ash, cx, cy, sgn * .86, L + .30, .60, .12, roll=-ANG)
    # cap strip on the cheek, a second depth so the two never share a face
    box(dark, cx, cy + .31, sgn * .862, L + .26, .045, .145, roll=-ANG)
    # raised mouldings along the outer face, top and bottom, standing 2 cm proud
    for dy, t in ((.20, ash), (-.22, ash)):
        box(t, cx, cy + dy, sgn * .93, L + .18, .07, .04, roll=-ANG)
# solid soffit under the treads, inside the cheeks; its top sits 5 cm into the treads' inner corners
box(ash, 2.43, SLOPE * 2.43 + .05 - .25, 0, L, .50, 1.58, roll=-ANG)
# landing beam carrying the two pavilion column feet (columns at x 4.59, z ±1.08, foot y 3.09)
box(block, 4.59, 3.03, 0, .30, .16, 2.42)
for sgn in (-1, 1):
    box(ash, 4.59, 3.12, sgn * 1.08, .34, .10, .34)

# PavPodium replaces the plain masonry block under the source pavilion (old box x 97.5–106.5, y -.5–7.2,
# z -15.5–-10.5, no collider). Top stays at 7.2 where tread 1 starts.
zone = 'PavPodium'
X0, X1, Z0, Z1 = 97.5, 106.5, -15.5, -10.5
XC, ZC, W, D = (X0 + X1) / 2, (Z0 + Z1) / 2, X1 - X0, Z1 - Z0
box(ash, XC, -.10, ZC, W + .30, .80, D + .30)                    # plinth
box(block, XC, 3.35, ZC, W - .10, 6.10, D - .10)                 # body, battered by the courses below
for y0 in (1.55, 3.35, 5.15):                                    # three dressed courses, alternating depth
    box(ash, XC, y0, ZC, W + .02, .14, D + .02)
box(ash, XC, 6.60, ZC, W + .10, .44, D + .10)                    # frieze course, seated on the body
box(ash, XC, 7.00, ZC, W + .26, .40, D + .26)                    # coping, top 7.20, seated on the frieze
for cx in (X0, X1):                                              # corner quoins, long and short in turn
    for cz in (Z0, Z1):
        for k in range(6):
            long = k % 2 == 0
            sx = .62 if long else .36
            sz = .36 if long else .62
            box(ash, cx + (sx / 2 - .05) * (1 if cx == X0 else -1), .55 + k * 1.0 + .45, cz + (sz / 2 - .05) * (1 if cz == Z0 else -1),
                sx, .86, sz)
box(moss, XC, .31, Z1 + .12, W - .6, .05, .05)                   # moss line along the plinth, south and west
box(moss, X0 - .12, .32, ZC, .05, .05, D - .6)
for k in range(4):                                               # weep spouts under the coping, south face
    box(dark, X0 + 1.4 + k * 2.1, 6.25, Z1 - .02, .16, .12, .26)

# PavShaft replaces "Pavilion retaining courses" under the stone terrace where the pavilion is returned
# (old craft x 102.9–106.3, y -.9–10.45, z ±1.96; terrace slab x 103.8–106.5 from y 10.44).
zone = 'PavShaft'
SX0, SX1, SZ = 103.95, 106.30, 1.90
SXC, SW = (SX0 + SX1) / 2, SX1 - SX0
box(ash, SXC, -.30, 0, SW + .40, 1.20, 2 * SZ + .40)             # footing
box(block, SXC, 4.80, 0, SW, 9.00, 2 * SZ)                       # shaft
for y0 in (2.60, 5.20, 7.20):                                    # string courses; 7.20 lines up with the gallery floor
    box(ash, SXC - .02, y0, 0, SW + .10, .16, 2 * SZ + .10)
for cz in (-SZ, SZ):                                             # quoins on the west corners (the face seen from G)
    for k in range(9):
        long = k % 2 == 0
        box(ash, SX0 + (.55 if long else .32) / 2 - .04, .40 + k * 1.05 + .45, cz - math.copysign(((.32 if long else .55) / 2 - .04), cz),
            .55 if long else .32, .92, .32 if long else .55)
box(moss, SX0 - .21, .31, 0, .05, .05, 2 * SZ - .3)              # moss on the footing ledge, west face
box(ash, SXC - .05, 9.72, 0, SW + .26, .24, 2 * SZ + .26)        # drip course
for k in range(5):                                               # corbel table under the terrace slab, west face
    z = -1.5 + k * .75
    box(ash, SX0 - .12, 10.06, z, .30, .40, .26)
    box(ash, SX0 - .07, 9.92, z, .22, .16, .30)
box(ash, SXC - .10, 10.32, 0, SW + .48, .22, 2 * SZ + .48)       # cornice under the slab (slab underside 10.44)

# ---------------------------------------------------------------- round 2: 夜园门墙 / 镜湖广场 (P8_R2_Night.md)
# NightGate: the plain pier between the two bronze doors of the east abutment (face x 91.82, where borrowed stair F
# lands). Everything stays within 12 cm of the face; nothing reaches the stair's walking line. (The lamp posts at
# x 92.18 stand behind the wall face and are not seen from the island, so they are left alone.)
zone = 'NightGate'
FX = 91.82


def face(t, back, front, y, z, h, d, pitch=0.0):
    """Ornament on the pier: x from front to back (back stays inside the facing slab, each back at its own depth)."""
    box(t, (back + front) / 2, y, z, back - front, h, d, pitch=pitch)


box(ash, FX - .002, 5.32, 0, .026, 3.36, 1.81)                     # facing slab x 91.805–91.831, carries every ornament
face(ash, 91.826, 91.736, 3.80, 0, .40, 1.86)                      # plinth (须弥座 lower course)
face(ash, 91.822, 91.752, 4.07, 0, .14, 1.78)                      # plinth waist
for y0 in (4.20, 6.42):                                            # frame rails
    face(ash, 91.818, 91.742, y0, 0, .08, 1.62)
for sgn in (-1, 1):                                                # frame stiles
    face(ash, 91.815, 91.745, 5.31, sgn * .77, 2.14, .08)
face(dark, 91.810, 91.792, 5.31, 0, 2.16, 1.47)                    # dark field recessed 5 cm behind the frame
for k in range(16):                                                # bronze roundel, 16 segments
    a = k * 22.5
    face(trim, 91.812, 91.770, 5.31 + math.sin(math.radians(a)) * .50, math.cos(math.radians(a)) * .50, .215, .10,
         pitch=a)
for k in range(4):                                                 # bronze lattice cross inside the roundel
    face(trim, 91.808, 91.780, 5.31, 0, .90, .055, pitch=k * 45)
face(trim, 91.806, 91.752, 5.31, 0, .20, .20, pitch=45)            # boss
face(ash, 91.824, 91.722, 6.60, 0, .22, 1.88)                      # frieze
face(dark, 91.828, 91.708, 6.80, 0, .16, 1.92)                     # cap course, under the stair's top tread

# IslandCourt: inlays over the island flags (flags top 3.60): a dark kerb band round three edges and the mirror-lake
# medallion between the silk screen (x 83.6) and the moon dial. Tops 4–7 mm proud, staggered by ≥1 mm.
zone = 'IslandCourt'
IX0, IX1, IZ = 81.0, 91.8, 3.0
for sgn in (-1, 1):
    box(dark, (IX0 + IX1) / 2 - .05, 3.584, sgn * (IZ - .17), IX1 - IX0 - .30, .04, .30)
box(dark, IX0 + .17, 3.5865, 0, .30, .04, 2 * IZ - .50)            # end band laps under the side bands
MX, MZ = 85.55, 0.0
for k in range(24):                                              # bronze ring
    a = k * 15
    box(trim, MX + math.cos(math.radians(a)) * 1.02, 3.587, MZ + math.sin(math.radians(a)) * 1.02, .28, .04, .07, yaw=-(a + 90))
for k in range(8):                                               # eight stone petals
    a = k * 45 + 22.5
    box(ash, MX + math.cos(math.radians(a)) * .56, 3.5855 + .0012 * (k % 2), MZ + math.sin(math.radians(a)) * .56,
        .62, .04, .30, yaw=-a)
box(dark, MX, 3.583, MZ, 1.30, .04, 1.30, yaw=45)                # dark ground under the petals
box(trim, MX, 3.589, MZ, .26, .04, .26, yaw=45)                  # centre boss

# ---------------------------------------------------------------- round 2: 雨庭水面 / 峡谷 (P8_R2_Canyon.md)
# The two masonry buttresses that stand in the gorge stream (window D at x 40, the arch gate at x 61): box colliders
# 3.74 × 4.68 × 5.76 (y -1.42..3.26) under a 3.94 × 5.98 cornice at y 2.945–3.155. A skin 12 mm proud carries a
# battered water plinth, moss line, quoins, a string course and a corbel table; the stream gets cutwaters where the
# buttress stands free. All render-only; the walk is on the slab above (top 3.60).
def gorge_pier(name, cx, cut_ends):
    global zone
    zone = name
    hx, hz = 1.87, 2.88

    def shell(t, y0, y1, out):
        box(t, cx, (y0 + y1) / 2, 0, 2 * (hx + out), y1 - y0, 2 * (hz + out))
    shell(block, -.62, 2.95, .012)                                 # dressed skin over the whole buttress
    shell(ash, -1.36, -.56, .10)                                   # battered water plinth, two steps
    shell(ash, -.555, -.16, .06)
    shell(moss, -1.02, -.80, .106)                                 # waterline moss on the lower step
    shell(ash, 1.55, 1.67, .045)                                   # string course
    shell(ash, 2.62, 2.72, .055)                                   # band under the corbel table
    for k in range(5):                                             # long-and-short quoins on all four corners
        y0 = -.15 + k * .56
        wx, wz = (.70, .40) if k % 2 == 0 else (.40, .70)
        o = .03 + .002 * k
        for sx in (-1, 1):
            for sz in (-1, 1):
                box(ash, cx + sx * (hx + o - wx / 2), y0 + .26, sz * (hz + o - wz / 2), wx, .52, wz)
    for sz in (-1, 1):                                             # corbels on the long faces
        for i in range(7):
            box(ash, cx - 1.56 + i * .52, 2.83, sz * (hz + .052), .20, .18, .11)
    for sx in (-1, 1):                                             # and on the stream faces
        for i in range(9):
            box(ash, cx + sx * (hx + .052), 2.83, -2.48 + i * .62, .11, .18, .20)
    for sx in cut_ends:                                            # cutwaters, pointed into the stream
        # Round 3 (P8_R3.md, frame 01380): the single smooth block read as a grey box standing in the water. Four
        # courses step back over a recessed core (2 cm joints), under a stepped cap; the moss stays at the waterline.
        x = cx + sx * hx
        box(ash, x, -.315, 0, 1.40, 2.03, 1.40, yaw=45)            # core, y -1.33..0.70
        for k, w in enumerate((1.62, 1.56, 1.50, 1.44)):
            box(ash, x, -1.11 + k * .50, 0, w, .48, w, yaw=45)
        for k, w in enumerate((1.54, 1.20, .84)):
            box(ash, x, .71 + k * .08, 0, w, .10, w, yaw=45)
        box(moss, x, -.905, 0, 1.66, .19, 1.66, yaw=45)


gorge_pier('GorgePierD', 40.0, (-1, 1))
gorge_pier('GorgePierGate', 61.0, (-1,))

# ---------------------------------------------------------------- round 3: 塔前收尾 (P8_R3.md)
# TowerFront: the blank gilt board over the tower door (imported tower, Peak.fbx; board face at z 67.421, 1.11 × 0.24 m
# centred x 23.4, y 10.642) gets a black field 8 mm proud and raised gilt characters 云外孤塔, cut from a static Noto
# Serif SC instance (OFL; local only, see ThirdPartyLicenses). Two paper lanterns hang from the eave soffit (10.967)
# outside the door bay; their centres become warm point lights. Lantern bottoms stay 2.15 m above the terrace (8.0).
zone = 'TowerFront'
glyphs = defaultdict(list)                                      # (group, tone) -> mesh objects in Blender space
PZ = 67.4206
box(dark, 23.4, 10.642, PZ - .003, 1.05, .19, .010)              # field: z PZ-.008..PZ+.002, front 8 mm proud
font_path = next((p for p in (root/'LocalFonts/NotoSerifSC/instances/NotoSerifSC-Plaque.ttf',
                              Path.home()/'Dev/NullSpace/LocalFonts/NotoSerifSC/instances/NotoSerifSC-Plaque.ttf')
                  if p.exists()), None)
assert font_path, 'missing LocalFonts/NotoSerifSC/instances/NotoSerifSC-Plaque.ttf (see Documentation/GDD/c8/Latest/P8_R3.md)'
font = bpy.data.fonts.load(str(font_path))
for k, ch in enumerate('云外孤塔'):
    curve = bpy.data.curves.new(f'glyph{k}', 'FONT')
    curve.body = ch
    curve.font = font
    curve.size = .165
    curve.align_x = 'CENTER'
    curve.extrude = .0035                                       # 7 mm deep
    obj = bpy.data.objects.new(f'glyph{k}', curve)
    scene.collection.objects.link(obj)
    bpy.context.view_layer.update()
    mesh = bpy.data.meshes.new_from_object(obj.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    lo = Vector([min(v.co[i] for v in mesh.vertices) for i in range(3)])
    hi = Vector([max(v.co[i] for v in mesh.vertices) for i in range(3)])
    mid = (lo + hi) / 2
    # glyph plane XY facing +Z -> game plane facing -z (Blender -y). Back 2 mm into the field, face 5 mm proud.
    gx, gy = 23.4 + (k - 1.5) * .235, 10.642
    m = (Matrix.Translation((gx, PZ - .0095, gy)) @ Matrix.Rotation(math.radians(90), 4, 'X')
         @ Matrix.Translation(-mid))
    mesh.transform(m)
    bpy.data.objects.remove(obj)
    glyphs[zone, trim].append(mesh)
for sx in (-1, 1):
    lantern(23.4 + sx * 1.464, 10.50, 67.47, hang=.25)

# ---------------------------------------------------------------- round 3: the two blank walls (approved 2026-12-18, P8_R3.md §7)
# BambooRelief: a carved landscape in the stair bay's bluestone panel (face x 19.90, y 0.45..2.95, z +-0.95). Every
# piece stands at most 12 mm proud (front >= 19.888), so nothing reaches x 19.8 where stair B heads into the bay.
zone = 'BambooRelief'
RX = 19.90
carved = [0]
def relief(t, y, z, w, h, proud, angle=0.0):
    """Slab on the panel face: w along z, h along y, front `proud` metres in front of the face. Overlapping fronts
    differ by >= 1.2 mm; each back sits at its own depth inside the 10 cm panel (QA coplanar tolerance is 1 mm)."""
    back = .0045 + .0012 * carved[0]
    carved[0] += 1
    box(t, RX + (back - proud) / 2, y, z, proud + back, h, w, pitch=angle)
# Dark ground inside the border, 2.5 mm proud, so the carving reads light on dark. Every carved piece stands at
# least 1 mm in front of it (the shallowest far slope is 4 mm proud of the panel).
box(dark, RX + .00075, 1.70, 0, .0045, 2.14, 1.55)               # x 19.8985..19.903, inside the fillets
for sz in (-1, 1):                                                # sunk border: two fillets
    relief(ash, 1.70, sz * .86, .05, 2.36, .010)
    relief(ash, 1.70, sz * .80, .02, 2.24, .006)
for sy in (-1, 1):
    relief(ash, 1.70 + sy * 1.15, 0, 1.70, .05, .0115)              # laps the side fillets 1.5 mm proud of them
    relief(ash, 1.70 + sy * 1.09, 0, 1.60, .02, .0075)
for k in range(3):                                                # moon, top right
    relief(ash, 2.42, .42, .20, .20, .005 + .0012 * k, angle=k * 30)
for z, peak, half, d in ((-.45, 2.10, .38, .004), (.05, 2.30, .46, .007), (.48, 1.95, .34, .0033)):
    for sz in (-1, 1):                                            # far peaks: two slopes each
        L = math.hypot(half, peak - 1.20)
        ang = math.degrees(math.atan2(peak - 1.20, half))
        relief(ash, (peak + 1.20) / 2, z + sz * half / 2, L, .07, d + .0012 * (sz > 0), angle=-sz * ang)
for k in range(5):                                                # near ridge, nearer and deeper
    relief(ash, .95 + .06 * (k % 2), -.62 + .31 * k, .34, .30 + .08 * (k % 3), .0095 + .0012 * k, angle=(-1) ** k * 14)
relief(ash, .70, 0, 1.49, .06, .008)                              # water line
for k in range(4):                                                # pine bough reaching in from the left
    relief(ash, 1.62 - .05 * k, -.70 + .16 * k, .22, .045, .008 + .0012 * k, angle=-18 + 9 * k)

# CorridorPanels: framed hanging panels (挂屏) on the plaster band of the study corridor's east wall (inner face
# x 29.6035, band y 8.98..10.28), either side of the posts at z 13.62 and 17.14; no openings, sightlines unchanged.
zone = 'CorridorPanels'
WX = 29.6035
for zc in (13.62, 17.14):
    for sz in (-1, 1):
        z = zc + sz * .43
        box(wood, WX - .014, 9.63, z, .034, 1.00, .56)               # frame, 3 mm into the plaster
        box(cloth, WX - .033, 9.63, z, .008, .86, .44)                # painted field 3.7 cm proud
        box(trim, WX - .012, 10.15, z, .03, .05, .03)                 # hook, seated on the frame head
        for dy in (-.43, .43):
            box(wood, WX - .038, 9.63 + dy, z, .012, .03, .52)        # rails over the field
        # Inlaid lacquer pictures on the silk (刻漆挂屏, face x 29.5665): the outer pair are landscapes, the inner pair
        # (beside each post) bamboo. Pieces that cross step 1.2 mm in depth (QA coplanar tolerance 1 mm).
        def ink(y, zz, w, h, angle=0.0, k=0, tone=dark):
            f, bk = WX - .041 - .0012 * k, WX - .027 + .0012 * k      # inlay: fronts and backs 1.2 mm apart, backs in the frame
            box(tone, (f + bk) / 2, y, z + zz, bk - f, h, w, pitch=angle)
        landscape = (zc == 13.62) == (sz < 0)
        if landscape:
            for n, (zz, peak, half) in enumerate(((-.07, 9.92, .12), (.08, 10.02, .14))):
                L = math.hypot(half, peak - 9.62)
                ang = math.degrees(math.atan2(peak - 9.62, half))
                for sgn in (-1, 1):
                    ink((peak + 9.62) / 2, zz + sgn * half / 2, L, .022, -sgn * ang, k=2 * n + (sgn > 0))
            for k in range(3):                                         # sun, upper corner of the silk (top 10.06)
                ink(9.95, -.13, .07, .07, k * 30, k=k, tone=red)
            ink(9.50, 0, .30, .012, k=4)                               # far shore
            ink(9.40, -.06, .10, .016, k=5)                            # boat
            ink(9.43, -.06, .006, .06, k=6)
        else:
            for n, zz in enumerate((-.06, .05)):                       # two stems with nodes
                ink(9.63, zz, .014, .74, 3 - 6 * n, k=n)
                for j in range(5):
                    ink(9.33 + j * .15, zz, .03, .006, k=2 + n)
            for j in range(7):                                         # leaves hanging from the upper nodes
                ink(9.95 - .07 * (j % 3), -.02 + .05 * (j % 4) - .06, .12, .016, -30 + 22 * (j % 3), k=4 + j)

# ---------------------------------------------------------------- export (same contract as P6/passage.py)
records = []
for (group, tone) in list(parts) + [k for k in glyphs if k not in parts]:
    members = parts.get((group, tone), [])
    name = f'SM_C8_P8_{group}_{tone}'
    bm = bmesh.new()
    for source in glyphs.get((group, tone), []):
        g = bmesh.new()
        g.from_mesh(source)
        bmesh.ops.remove_doubles(g, verts=g.verts, dist=1e-6)
        bmesh.ops.triangulate(g, faces=g.faces)                    # outline fill leaves 0.1 mm slivers
        bmesh.ops.dissolve_degenerate(g, edges=g.edges, dist=2e-4)
        for _ in range(50):                                        # collapse remaining long slivers
            bad = [f for f in g.faces if f.is_valid and f.calc_area() <= 2e-9]
            if not bad: break
            bmesh.ops.collapse(g, edges=[min(bad[0].edges, key=lambda e: e.calc_length())])
        g.verts.index_update()
        index = [bm.verts.new(v.co) for v in g.verts]
        for f in g.faces:
            bm.faces.new([index[v.index] for v in f.verts])
        g.free()
    for matrix in members:
        verts = bmesh.ops.create_cube(bm, size=1, matrix=matrix)['verts']
        width = min(matrix.to_scale())
        edges = list({e for v in verts for e in v.link_edges})
        bmesh.ops.bevel(bm, geom=edges + verts, offset=min(.012, .14 * width), segments=1, affect='EDGES')
    bm.normal_update()
    uv = bm.loops.layers.uv.new('Metres')
    uv1 = bm.loops.layers.uv.new('Detail')
    for f in bm.faces:
        n = f.normal
        tangent = max(f.edges, key=lambda e: e.calc_length())
        u = (tangent.verts[1].co - tangent.verts[0].co).normalized()
        if tone in (pale, block, ash, dark):
            u = Vector((1, 0, 0)) if abs(n.x) < .8 else Vector((0, 1, 0))
            u = (u - n * u.dot(n)).normalized()
        v = n.cross(u).normalized()
        offset = Vector((rng.random(), rng.random())) if tone != pale else Vector((0, 0))
        for l in f.loops:
            co = l.vert.co
            st = Vector((co.dot(u), co.dot(v))) * (.48 if tone != wood else .68) + offset
            l[uv].uv = st
            l[uv1].uv = st
    assert all(e.is_manifold for e in bm.edges), name
    assert all(f.calc_area() > 1e-9 for f in bm.faces), name
    bmesh.ops.triangulate(bm, faces=list(bm.faces))
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    assert not mesh.validate()
    obj = bpy.data.objects.new(name, mesh)
    scene.collection.objects.link(obj)
    mesh.materials.append(bpy.data.materials.get(tone) or bpy.data.materials.new(tone))
    mesh.update()
    bpy.context.view_layer.update()
    lo, hi = [Vector([op(p[i] for p in obj.bound_box) for i in range(3)]) for op in (min, max)]
    mid = (lo + hi) * .5
    records.append(dict(name=name, group=group, tone=tone, center=[mid.x, mid.z, mid.y],
                        size=list(hi - lo), tris=len(mesh.polygons), uv=len(mesh.uv_layers)))
for group in sorted(set(r['group'] for r in records)):
    for obj in scene.objects:
        obj.select_set(obj.name.startswith('SM_C8_P8_' + group + '_'))
    assert 'FINISHED' in bpy.ops.export_scene.fbx(filepath=str(out/(group + '.fbx')), object_types={'MESH'},
        use_selection=True, axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_UNITS',
        bake_space_transform=True, mesh_smooth_type='FACE', use_tspace=True, bake_anim=False)
bpy.ops.wm.save_as_mainfile(filepath=str(Path(__file__).with_name('study.blend')))
(out/'P8.json').write_text(json.dumps(dict(geometry=records, lights=lamps, solids=[]), indent=2) + '\n')
print('P8', len(records), 'meshes', sum(r['tris'] for r in records), 'triangles', len(lamps), 'lamps')
