"""Zone H night task "catch the moon" (Level_C5_Night_v0.1.md §3.2; Ch5_Night_Amendment.md §2.5, §5.4, §5.5 ②, T4).
Data: Tools/LevelSolver/c5_night/zone_h.py.

Night solution (`--zone H --time night --zone-goal-star Star_H`, from cp_h on the south platform, mirror at rest):
  1. mirror M_H -156.75 -> -114 @Crank_H_Island   (NW moon window [-120.25, -107.5]: the shadow lies across S_HNW)
  2. star Star_H                                  (walk the shadow onto H1_LandingNW)

Night routes the neighbouring zones rely on (each from cp_h at night, mirror at rest):
  H -> W1: reveal F_HW_N (emblem on the island's west edge) | traverse H1_W -> W1_E
  H -> E1: reveal F_HE_N (emblem on the island's east edge) | traverse H1_E -> E1_W
  H -> N1: mirror M_H -156.75 -> 56 @Crank_H_Island (north moon window [45.25, 60], S_HN_N) | traverse H1_N -> N1_S

Proofs: the star needs M_H and S_HNW; every night state (any mirror yaw left over from the day, any bridges revealed,
star lit or not) can still leave through Socket_H1_S and none is dead; every night mirror window is >= 5 degrees or a
transition its neighbour covers (T4 fixed: the WINDOW_PENDING entry is gone); by day the zone solves exactly as before,
reaches neither the NW landing nor any night content, and the --forbid results are unchanged.
Runtime: a few minutes (one M_H window scan, cached on disk by the solver)."""
from pathlib import Path
import copy
import sys
import unittest

import numpy as np

SOLVER = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SOLVER))
import check_ch5 as C  # noqa: E402
import gen_c5_monument as GEN  # noqa: E402
from c5_night import zone_h as ZH  # noqa: E402
from solve import Level, analyze  # noqa: E402
from solver_analysis import explore  # noqa: E402

NIGHT_FIGURES = ('F_HW_N', 'F_HE_N')
NIGHT_SURFACES = ('S_HN_N', 'S_HNW')
TRIVIAL = {'H1_BridgeS', 'H1_Island', 'H1_PlatformS'}   # joined by stone: every lit window has them
PLATFORMS = ('H1_PlatformS', 'H1_LandingW', 'H1_LandingE', 'H1_LandingN', 'H1_LandingNW')

# Day windows of M_H (merged per light) before the night content; they must not change (day geometry is unchanged).
DAY_WINDOWS = [
    (-180.0, -133.25, set()),
    (-133.0, -67.5, {'H1_LandingW'}),
    (-67.25, -38.25, set()),
    (-38.0, 44.0, {'H1_LandingN'}),
    (44.25, 69.25, set()),
    (69.5, 90.0, {'H1_LandingE'}),
]
NIGHT_WINDOWS_BEFORE = [            # base c39ebc3: the [-107, -105.25] sliver broke the 5 degree rule (T4)
    (-180.0, -120.5, None),
    (-120.25, -107.25, set()),
    (-107.0, -105.25, {'H1_LandingN'}),
    (-105.0, 45.0, None),
    (45.25, 60.0, {'H1_LandingN'}),
    (60.25, 90.0, None),
]
NIGHT_WINDOWS_AFTER = [             # S_HN_N + S_HNW: one NW window, a 2 degree transition its neighbour covers, north
    (-180.0, -120.5, None),             # 2026-12-07 moon well (zone D): the grate's lit / dark edge splits the transition
    (-120.25, -107.5, {'H1_LandingNW'}),    # and the north window (45.25..53.5 obelisk shadow on the grate, 53.75..60 lit)
    (-107.25, -106.0, set()),
    (-105.75, -105.25, set()),
    (-105.0, 45.0, None),
    (45.25, 53.5, {'H1_LandingN'}),
    (53.75, 60.0, {'H1_LandingN'}),
    (60.25, 90.0, None),
]
WELL_LIT_WINDOWS = [(-120.25, -107.5), (-107.25, -106.0), (53.75, 60.0)]


def scope(**kw):
    s = dict(zone='H', goal=None, exits=[], powered=[], unpowered=[], assume_links=[], assume_cuts=[], assume_beams=[],
             goal_poses=[], goal_light=[], goal_plates=[], time=None, stars=[], goal_stars=[], night_goal=False)
    s.update(kw)
    return s


LOCKS = frozenset(('Sensor_W4', 'Plate_E5', 'D3_Sensor'))   # rule C: night only after all three locks latched


def night_level(raw, **kw):
    """Zone-H solver at night. The night line starts after the day wings (rule C, timeSwitch.requires.latched), so the
    start state carries the three latched lock sources (solve.py --latched)."""
    return Level(raw, zone_scope=scope(time='Night', latched=sorted(LOCKS), **kw))


WELL_TAG = 'well'   # ch5_model.WELL_TAG: ('well', id, 'lit') marks M_H windows that light the moon well (zone D night)


def well_lit_windows(model):
    return [(lo, hi) for lo, hi, links in model.time_windows('M_H', 'Night')
            if links and any(t == WELL_TAG for t, _, _ in set().union(*links))]


def short_links(links):
    """Non-trivial platforms a window's links reach (None = no light at all)."""
    if not links:
        return None
    return {p for t, a, b in links if t != WELL_TAG for p in (a, b)} - TRIVIAL


def windows(model, time):
    return [(lo, hi, short_links(set().union(*links))) for lo, hi, links in model.time_windows('M_H', time)]


# ---------------------------------------------------------------- accidental alignment (Python port)
# Approximate port of AnamorphAlignmentCheck + AnamorphGameplayBuilder.CheckAlignment (C#; the solver has none) for one
# room of axis-aligned boxes: paint = each bridge stroke sampled every 0.1 m and cast from the eye onto the first opaque
# surface (the room's Block fixtures + its inner shell; shadow surfaces are transparent, as in Unity); stand spots =
# 0.25 m grid, top-down cast, pits skipped, eye 1.65 m up; flagged = within posTolerance of the eye or >= 80 % of the
# paint projecting back into the strokes, outside the 1.5 m stand ring.

EYE_H, GRID, RING, COVER, MARGIN, CELL = 1.65, 0.25, 1.5, 0.8, 0.06, 0.1


def bridge_strokes(a, b, width, bar=0.22, plank=1.0):
    up = np.array([0., 1., 0.])
    along = b - a
    side = np.cross(up, along)
    side /= np.linalg.norm(side)
    half = width / 2
    out = [(a - side * half, along, side * bar), (a + side * (half - bar), along, side * bar)]
    n = max(1, int(round(np.linalg.norm(along) / plank)))
    an = along / np.linalg.norm(along)
    for i in range(n + 1):
        c = a + along * (i / n) - an * (bar * 0.5 * (2 if i == n else 0 if i == 0 else 1))
        out.append((c - side * half, side * width, an * bar))
    return out


def boxes_of(room, fixtures):
    """World AABBs: fixtures (room-local centres) and the room's floor / walls / ceiling as thin slabs."""
    p = np.array([room['position'][k] for k in 'xyz'])
    s = np.array([room['size'][k] for k in 'xyz'])
    out = []
    for fx in fixtures:
        if fx.get('type', 'Block') != 'Block':
            continue
        c = p + np.array([fx['center'][k] for k in 'xyz'])
        h = np.array([fx['size'][k] for k in 'xyz']) / 2
        out.append((c - h, c + h))
    lo, hi = p - np.array([s[0] / 2, 0, s[2] / 2]), p + np.array([s[0] / 2, s[1], s[2] / 2])
    t = 0.05
    out += [(np.array([lo[0], lo[1] - t, lo[2]]), np.array([hi[0], lo[1], hi[2]])),            # floor
            (np.array([lo[0], hi[1], lo[2]]), np.array([hi[0], hi[1] + t, hi[2]])),            # ceiling
            (np.array([lo[0] - t, lo[1], lo[2]]), np.array([lo[0], hi[1], hi[2]])),
            (np.array([hi[0], lo[1], lo[2]]), np.array([hi[0] + t, hi[1], hi[2]])),
            (np.array([lo[0], lo[1], lo[2] - t]), np.array([hi[0], hi[1], lo[2]])),
            (np.array([lo[0], lo[1], hi[2]]), np.array([hi[0], hi[1], hi[2] + t]))]
    return out


def cast(origins, dirs, boxes):
    """First hit distance (t, dir not normalised) of rays against AABBs; inf when none. Rays starting inside a box
    ignore it (the eye stands on a top face)."""
    best = np.full(len(origins), np.inf)
    with np.errstate(divide='ignore', invalid='ignore'):
        inv = 1.0 / dirs
        for lo, hi in boxes:
            t0, t1 = (lo - origins) * inv, (hi - origins) * inv
            tmin = np.nanmax(np.minimum(t0, t1), axis=1)
            tmax = np.nanmin(np.maximum(t0, t1), axis=1)
            hit = (tmax >= tmin) & (tmin > 1e-6)
            best = np.where(hit & (tmin < best), tmin, best)
    return best


def paint(eye, strokes, boxes):
    pts = []
    for o, u, v in strokes:
        nu = max(1, int(np.ceil(np.linalg.norm(u) / CELL)))
        nv = max(1, int(np.ceil(np.linalg.norm(v) / CELL)))
        for i in range(nu):
            for j in range(nv):
                pts.append(o + u * (i + .5) / nu + v * (j + .5) / nv)
    pts = np.array(pts)
    d = pts - eye
    t = cast(np.repeat(eye[None], len(pts), 0), d, boxes)
    ok = np.isfinite(t)
    return eye + d[ok] * t[ok, None]


def coverage(eyes, strokes, samples):
    """Share of the paint samples that project back into a stroke rectangle from each eye (vectorised over eyes)."""
    inside = np.zeros((len(eyes), len(samples)), bool)
    for o, u, v in strokes:
        n = np.cross(u, v)
        lu, lv = np.linalg.norm(u), np.linalg.norm(v)
        d = samples[None] - eyes[:, None]                                  # E x S x 3
        den = d @ n
        t = ((o - eyes) @ n)[:, None] / np.where(np.abs(den) < 1e-9, np.nan, den)
        rel = eyes[:, None] + d * t[..., None] - o
        s, r = rel @ u / lu, rel @ v / lv
        inside |= (t > 0) & (s >= -MARGIN) & (s <= lu + MARGIN) & (r >= -MARGIN) & (r <= lv + MARGIN)
    return inside.mean(axis=1)


def stand_eyes(room, boxes, pits):
    p = np.array([room['position'][k] for k in 'xyz'])
    s = np.array([room['size'][k] for k in 'xyz'])
    top = p[1] + s[1] - 0.05
    xs = np.arange(-s[0] / 2 + .4, s[0] / 2 - .4 + 1e-4, GRID) + p[0]
    zs = np.arange(-s[2] / 2 + .4, s[2] / 2 - .4 + 1e-4, GRID) + p[2]
    X, Z = np.meshgrid(xs, zs)
    o = np.stack([X.ravel(), np.full(X.size, top), Z.ravel()], 1)
    t = cast(o, np.tile([0., -1., 0.], (len(o), 1)), boxes)
    hit = o + np.array([0., -1., 0.]) * t[:, None]
    keep = np.isfinite(t)
    for lo, hi in pits:
        q = hit + [0, .05, 0]
        keep &= ~np.all((q >= lo) & (q <= hi), axis=1)
    eyes = hit[keep] + [0, EYE_H, 0]
    return eyes[eyes[:, 1] <= top]


def alignment_check(room, pits, fig):
    fixtures = room['fixtures']
    pits = [(np.array([p['center'][k] - p['size'][k] / 2 for k in 'xyz']), np.array([p['center'][k] + p['size'][k] / 2 for k in 'xyz']))
            for p in pits]
    a, b = (np.array([fig[k][c] for c in 'xyz']) for k in ('from', 'to'))
    eye = np.array([fig['eye'][c] for c in 'xyz'])
    strokes = bridge_strokes(a, b, fig.get('width', 1.6))
    boxes = boxes_of(room, fixtures)
    samples = paint(eye, strokes, boxes)
    eyes = stand_eyes(room, boxes, pits)
    ground = eye - [0, EYE_H, 0]
    far = np.linalg.norm((eyes - ground)[:, [0, 2]], axis=1) > max(RING, fig.get('posTolerance', 0.35))
    eyes = eyes[far]
    cov = coverage(eyes, strokes, samples)
    dist = np.linalg.norm(eyes - eye, axis=1)
    gameplay = dist <= fig.get('posTolerance', 0.35)
    flagged = gameplay | (cov >= COVER)
    at_eye = coverage(eye[None], strokes, samples)[0]
    return dict(samples=len(samples), spots=len(eyes), flagged=int(flagged.sum()), max_cover=float(cov.max()),
                at_eye=float(at_eye), worst=eyes[int(np.argmax(cov))].round(2).tolist())


class Explorer:
    """solve.explore over a level from a chosen start state."""
    def __init__(self, level, start, goal=None):
        self.level, self.start, self.goal = level, start, goal

    def initial(self):
        return self.start

    def is_goal(self, state):
        return self.goal(state) if self.goal else False

    def moves(self, state):
        return self.level.moves(state)


class ZoneHNightTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.level = GEN.build()
        cls.rooms = {r['roomId']: r for r in cls.level['rooms']}
        cls.h1 = cls.rooms['Room_H1']
        cls.fixtures = {f['id']: f for f in cls.h1['fixtures']}
        cls.surfaces = {s['id']: s for s in cls.level['shadowSurfaces']}
        cls.figures = {f['id']: f for f in cls.level['figures']}
        cls.night = night_level(cls.level, goal_stars=['Star_H'])
        cls.night_result = analyze(cls.night)

    # ---------------------------------------------------------------- data

    def test_generator_self_check_and_check_ch5(self):
        self.assertEqual(GEN.self_check(self.level), [])
        self.assertNotIn(('Level_C5_Monument', 'M_H', 'Night'), getattr(C, 'WINDOW_PENDING', {}))
        C.check(self.level)

    def test_json_in_sync(self):
        import json
        self.assertEqual(json.loads(GEN.LEVEL_PATH.read_text()), json.loads(json.dumps(self.level)))

    def test_landing_nw_is_six_metres_from_west_and_north_platforms(self):
        def rect(fid):
            f = self.fixtures[fid]
            c, s = f['center'], f['size']
            return c['x'] - s['x'] / 2, c['x'] + s['x'] / 2, c['z'] - s['z'] / 2, c['z'] + s['z'] / 2, c['y'] + s['y'] / 2
        nw = rect('H1_LandingNW')
        self.assertEqual(nw, (-16, -10, 10, 16, 9))          # local top 9 = world ring level 0
        w, n = rect('H1_LandingW'), rect('H1_LandingN')
        self.assertGreaterEqual(nw[2] - w[3], 6)              # z gap to the west landing
        self.assertGreaterEqual(n[0] - nw[1], 6)              # x gap to the north landing
        cranks = [c['position'] for m in self.level['mirrors'] if m['id'] == 'M_H' for c in m['cranks']]
        for c in cranks:                                      # no crank on (or within reach of) the NW landing
            self.assertFalse(nw[0] - 1 <= c['x'] <= nw[1] + 1 and nw[2] - 1 <= c['z'] <= nw[3] + 1, c)

    def test_night_surfaces(self):
        hn, hn_n, hnw = self.surfaces['S_HN'], self.surfaces['S_HN_N'], self.surfaces['S_HNW']
        self.assertEqual(hn['area'], {'xMin': -4.0, 'xMax': 4.0, 'zMin': 5.0, 'zMax': 11.0})   # day rectangle unchanged
        self.assertEqual(hn['time'], 'day')
        self.assertEqual((hn_n['time'], hnw['time']), ('night', 'night'))
        for s in ('S_HW', 'S_HE'):
            self.assertNotIn('time', self.surfaces[s])

        def overlap(a, b):
            a, b = a['area'], b['area']
            return a['xMin'] < b['xMax'] and b['xMin'] < a['xMax'] and a['zMin'] < b['zMax'] and b['zMin'] < a['zMax']
        for other in ('S_HN', 'S_HW', 'S_HE', 'S_HN_N'):
            self.assertFalse(overlap(hnw, self.surfaces[other]), other)
        self.assertFalse(overlap(hn_n, self.surfaces['S_HW']) or overlap(hn_n, self.surfaces['S_HE']))

    def test_night_bridges_and_star(self):
        for fid, sign in (('F_HW_N', -1), ('F_HE_N', 1)):
            f = self.figures[fid]
            self.assertEqual((f['shape'], f['time'], f['width'], f['pit']), ('Bridge', 'night', 1.6, 'Pit_H'))
            self.assertEqual((f['from']['x'], f['to']['x']), (5.0 * sign, 11.0 * sign))   # island edge -> landing
            self.assertTrue(4 <= abs(f['eye']['x']) <= 5 and abs(f['eye']['z']) <= 5)    # on the island, near its edge
            self.assertNotIn('requires', f)
        stars = self.level['nightStars']
        mine = [s for s in stars if s['zone'] == 'H']
        self.assertEqual(len(mine), 1)
        t = mine[0]['trigger']
        self.assertEqual(mine[0]['id'], 'Star_H')
        self.assertEqual((t['roomId'], t['center']), ('Room_H1', {'x': -13.0, 'y': 9.0, 'z': 13.0}))

    def test_night_bridges_have_no_accidental_alignment(self):
        """Python port of AnamorphAlignmentCheck over H1's stand spots (paint cast onto H1's opaque geometry)."""
        pits = [p for p in self.level['pits'] if p['roomId'] == 'Room_H1']
        for fid in NIGHT_FIGURES:
            r = alignment_check(self.h1, pits, self.figures[fid])
            self.assertEqual(r['flagged'], 0, (fid, r))
            self.assertGreater(r['at_eye'], 0.99, (fid, r))

    # ---------------------------------------------------------------- windows (T4)

    def test_day_windows_unchanged(self):
        self.assertEqual([(lo, hi, links or set()) for lo, hi, links in windows(self.night.ch5, 'Day')], DAY_WINDOWS)

    def test_night_windows_fixed(self):
        got = windows(self.night.ch5, 'Night')
        self.assertEqual(got, NIGHT_WINDOWS_AFTER)
        self.assertEqual(well_lit_windows(self.night.ch5), WELL_LIT_WINDOWS)
        model = self.night.ch5
        C.check_windows('Level_C5_Monument', 'M_H', model.time_windows('M_H', 'Night'), time='Night')
        for lo, hi, links in got:
            if links:                                       # every window that joins anything is >= 5 degrees
                self.assertGreaterEqual(hi - lo, C.MIN_WINDOW, (lo, hi, links))

    def test_base_night_window_list_breaks_the_rule(self):
        """Before: the T4 sliver (kept here as the reason for S_HN_N)."""
        lo, hi, links = NIGHT_WINDOWS_BEFORE[2]
        self.assertLess(hi - lo, C.MIN_WINDOW)
        self.assertTrue(links - NIGHT_WINDOWS_BEFORE[1][2] - (NIGHT_WINDOWS_BEFORE[3][2] or set()))

    # ---------------------------------------------------------------- night proofs

    def test_night_star_solution(self):
        r = self.night_result
        self.assertTrue(r['solvable'])
        self.assertEqual(r['solutions'][0], NIGHT_STAR_SOLUTION)
        self.assertEqual(r['dead_state_count'], 0)

    def test_star_needs_the_mirror_and_s_hnw(self):
        self.assertFalse(analyze(self.night, forbid='mirror:M_H')['solvable'])
        raw = copy.deepcopy(self.level)
        raw['shadowSurfaces'] = [s for s in raw['shadowSurfaces'] if s['id'] != 'S_HNW']
        self.assertFalse(analyze(night_level(raw, goal_stars=['Star_H']))['solvable'])

    def test_night_routes_to_the_wings(self):
        for exit_, solution, forbid in NIGHT_ROUTES:
            with self.subTest(exit=exit_):
                lv = night_level(self.level, exits=[exit_])
                r = analyze(lv)
                self.assertTrue(r['solvable'])
                self.assertIn(solution, r['solutions'])
                self.assertEqual(r['dead_state_count'], 0)
                self.assertFalse(analyze(lv, forbid=forbid)['solvable'], forbid)

    def test_every_night_state_returns_to_the_south_door(self):
        """§5.5 ②: whatever yaw the day left on M_H and whatever was revealed / lit, at night every reachable state in H1
        (on any platform, the NW landing included) can still leave by Socket_H1_S."""
        lv = night_level(self.level, exits=['Socket_H1_S'])
        s0 = lv.initial()
        seen_platforms = set()
        n_windows = lv.ch5.mirror_count('M_H')
        for k in range(n_windows):
            for revealed in (frozenset(), frozenset(NIGHT_FIGURES)):
                start = s0._replace(mirrors=(k,), revealed=s0.revealed | revealed)
                _, order, succ, _, back = explore(Explorer(lv, start, lv.is_goal))
                dead = [st for st in order if st not in back]
                self.assertEqual(dead, [], (k, sorted(revealed)))
                for st in order:                   # anchors name a component: collect every patch it reaches
                    if st.room == 'Room_H1' and st.time == 'Night':
                        graph, reach = lv.ch5.reachable(st)
                        seen_platforms |= {graph[2][i] for i in reach}
        for p in PLATFORMS:
            self.assertTrue(any(n and (n == p or n.startswith(p + '#')) for n in seen_platforms), (p, seen_platforms))

    # ---------------------------------------------------------------- day unchanged

    def test_day_zone_solve_unchanged(self):
        for exit_, steps in DAY_RESULTS.items():
            with self.subTest(exit=exit_):
                lv = Level(self.level, zone_scope=scope(exits=[exit_]))
                r = analyze(lv)
                self.assertTrue(r['solvable'])
                self.assertEqual(r['dead_state_count'], 0)
                self.assertEqual({len(s) for s in r['solutions']}, {steps})
                for sol in r['solutions']:          # every day solution turns M_H into the same day window as before
                    for mv in sol:
                        if mv.startswith('mirror'):
                            yaw = float(mv.split('->')[1].split()[0])
                            self.assertEqual(day_window(yaw), DAY_TARGET[exit_], mv)
                for forbid in ('mirror', 'mirror:M_H', 'reveal', 'star'):
                    self.assertEqual(analyze(lv, forbid=forbid)['solvable'], exit_ in ('Socket_H1_D', 'Socket_H1_S')
                                     or forbid in ('reveal', 'star'), forbid)

    def test_day_never_reaches_night_content(self):
        lv = Level(self.level, zone_scope=scope(exits=['Socket_H1_S']))
        s0 = lv.initial()
        for k in range(lv.ch5.mirror_count('M_H')):
            _, order, succ, _, _ = explore(Explorer(lv, s0._replace(mirrors=(k,)), lv.is_goal))
            for st in order:
                self.assertEqual(st.time, 'Day')
                self.assertFalse(st.revealed & set(NIGHT_FIGURES))
                self.assertFalse(st.stars)
                if st.room == 'Room_H1':
                    graph, reach = lv.ch5.reachable(st)
                    names = {graph[2][i] for i in reach}
                    self.assertFalse(any(n.startswith('H1_LandingNW') for n in names), (k, names))
                for mv, _ in succ[st]:
                    self.assertNotIn(mv[0], ('star',))
                    self.assertFalse(mv[0].startswith('reveal') and mv[1] in NIGHT_FIGURES, mv)


def day_window(yaw):
    return next(k for k, (lo, hi, _) in enumerate(DAY_WINDOWS) if lo - 1e-6 <= yaw <= hi + 1e-6)


DAY_TARGET = {'Socket_H1_W': 1, 'Socket_H1_N': 3, 'Socket_H1_E': 5}
# exit -> shortest solution length (base c39ebc3: the same; its W solutions turned M_H to -122.25 / -113.75 / -106.25 /
# -92, now -122.25 / -114 / -92: the night content moves the combined-window split points, all inside day window 1)
DAY_RESULTS = {'Socket_H1_W': 2, 'Socket_H1_N': 2, 'Socket_H1_E': 2, 'Socket_H1_D': 1, 'Socket_H1_S': 1}
NIGHT_STAR_SOLUTION = ['mirror M_H -156.75->-114.00 @Crank_H_Island', 'star Star_H']
NIGHT_ROUTES = [  # (exit, a shortest solution, forbid that leaves no solution)
    ('Socket_H1_W', ['reveal F_HW_N', 'traverse H1_W->W1_E'], 'reveal:F_HW_N'),
    ('Socket_H1_E', ['reveal F_HE_N', 'traverse H1_E->E1_W'], 'reveal:F_HE_N'),
    ('Socket_H1_N', ['mirror M_H -156.75->56.75 @Crank_H_Island', 'traverse H1_N->N1_S'], 'mirror:M_H'),
]

if __name__ == '__main__':
    unittest.main()
