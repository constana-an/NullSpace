"""Zone N night task (design Documentation/GDD/c5/Level_C5_Night_v0.1.md §3.6 "午夜的太阳"; contract
Ch5_Night_Amendment.md §4.6): the hidden ending.

At night the mirror M_N catches the moon only in a narrow window; its light strip crosses the south moat to the
cenotaph base as by day, but the sarcophagus' moon shadow misses the north-east gallery (the day exit is out of reach).
With all five night stars lit, a night figure F_N_N on the cenotaph top assembles into a rising bridge from the top's
north-east corner up to the star-disc platform hung under the sphere's centre; the platform is the night goal.
N has no night star of its own."""

N5_POS = (0.0, -12.0, 100.0)                       # gen_c5_monument.N5_POS
STARS = ['Star_S', 'Star_H', 'Star_W', 'Star_E', 'Star_D']
DISC = (0.0, 19.3, -0.5)                           # N5-local top centre of the star-disc platform (sphere centre y 20)
DISC_SIZE = (3.0, 0.3, 3.0)
BRIDGE_FROM = (4.0, 16.0, 6.6)                     # on the cenotaph top (y 16, x -5..5, z 1.4..8), north-east part
BRIDGE_TO = (1.3, 19.3, 1.0)                       # on the disc's south edge (x -1.5..1.5, z -2..1): no step at the end
EYE = (4.4, 17.65, 7.4)                            # top's north-east corner, behind the bridge's foot; the r 0.35 capsule
                                                   # clears the chasm kerbs (north z 7.85, east x 4.85) by 10 cm


def V(x, y, z):
    return {'x': float(x), 'y': float(y), 'z': float(z)}


def W(p):                                          # N5 local -> world
    return V(p[0] + N5_POS[0], p[1] + N5_POS[1], p[2] + N5_POS[2])


def apply(rooms, extra, night):
    n5 = rooms['Room_N5']
    x, y, z = DISC
    sx, sy, sz = DISC_SIZE
    n5['fixtures'].append({'id': 'N5_StarDisc', 'type': 'Block', 'center': V(x, y - sy / 2, z), 'size': V(sx, sy, sz)})
    mid = tuple((a + b) / 2 for a, b in zip(BRIDGE_FROM, BRIDGE_TO))
    extra['figures'].append({'id': 'F_N_N', 'shape': 'Bridge', 'time': 'night', 'requires': {'nightStars': list(STARS)},
                             'from': W(BRIDGE_FROM), 'to': W(BRIDGE_TO), 'width': 1.6,
                             'eye': W(EYE), 'lookAt': W(mid)})
    night['nightGoal'] = {'roomId': 'Room_N5', 'center': V(x, y, z), 'size': V(sx, 1.0, sz)}
