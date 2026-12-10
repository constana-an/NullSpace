"""Chapter 5 extension of the room-graph solver (Ch5_Mechanics_Contract.md §6): SCALE, ANAMORPH, SHADOW + mirrors.

Switched on by solve.Level when the level has chapter 5 data (room `scale`, `figures`, `pits`, `mirrors`,
`shadowSurfaces`, `casters`, or a `concealed` door). Levels without it never reach this module.

State = the legacy State plus
  anchor   where the player stands inside the current room: a *patch* name (see below), canonical per state;
  scales   current level of every scalable room ('Half' | 'One' | 'Double'), in level room order;
  revealed permanently revealed anamorph figures (frozenset of ids; timed figures are never stored);
  mirrors  current window index of every mirror, in JSON order (see mirror_windows).

Continuous mirrors (Ch5_Mirror_Continuous_Amendment, 2026-11-24): yawRange is sampled every 0.25 degrees; at each sample
the signature is what every shadow surface of the mirror joins (shadow_links) with no box and with each placement of
the room's boxes; consecutive samples with the same signature form a window, and the window is the state. A grab of
the crank turns to any other window in one move (the turn sweeps the windows between, but the player stands at the
crank, never on the surface). The light of a window is the one at its middle sample, whose signature is the window's.
check_ch5.check_windows applies the >= 5 degree rule to the windows.

Patches (the in-room abstraction the chapter needs; older chapters treat a room as one place). Every room with gravity
-Y (fixed, scalable or rotatable in its current pose) is rasterised on a 0.25 m grid over its interior; each cell keeps
the tops of the solid boxes above it (floor slab, Blocks / Trays, casters, cranks, door frames, hatch membranes) that
have at least the player's 1.8 m of headroom at the room's scale. Cells whose standing point lies in a `pits` box are
void (falling in returns the player to the last firm platform, which is where they came from, so a fall is never a
move). Neighbouring cells within a 0.3 m step (at the room's largest scale) form a patch. Between patches:
  * walking / climbing: a neighbouring patch at most JUMP_UP (1.0 m, DoorTraversalSolver.MaxReachableThreshold) higher
    in world metres at the current scale, or the highest surface below when walking off an edge;
  * gap jumps: a lower or equal patch at most GAP_LEVEL (2.0 m world) away horizontally; gaps up to GAP_MAX are reported
    as review notes (the motor can clear about 3.8 m flat, so 2.0 m is deliberately a lower bound);
  * box tops (riding): a box whose base is on patch P is climbable from P when its size <= 1.0 m; from its top the
    player reaches neighbouring patches up to 1.0 m above it;
  * shadow surfaces: for the current mirror step and the boxes in the room, ShadowBridgeMath on the room footprint
    (platforms = the room's Blocks whose top is at the surface height, chasm = the `area`) joins platforms. Links use
    the support model (ch5_geometry.SUPPORT_RADIUS: any visible shadow under the capsule's bottom sphere holds the
    player, user 2026-11-24); continuous mirrors also record where the stricter body model (a 0.35 m disc entirely on
    shadow) gives the same links and aim there;
  * anamorph bridges that are revealed join the patches under their two ends.
The player's anchor is canonicalised to the smallest patch of its strongly connected component after every move, so
walking is never a move of its own: each action is taken at a chosen reachable patch and leaves the player there.

Doors: a wall door departs from a patch whose cells lie within 1 m of its inner face, across its width, with the sill at
most 1.0 m above the patch and the player's 1.8 m fitting under the lintel; a floor hatch from the patch over it;
never from a ceiling hatch (arrival only, as before). The player passes an opening only if its world size is at least
0.7 m across and 1.8 m tall (so a x1/2 door of 1.1 m lets boxes through but not the player); a link is open only when
both ends are powered, neither is concealed and the two world openings match within 5 cm (size lock). Arrival lands on
the highest patch at or below the sill next to the target door.

Moves added by this module (all legacy verbs stay; CONNECT / FOLD refuse concealed sockets):
  ('scale', room, level, anchor)        abilities.scale, player in the room on a reachable patch (or box top) that keeps
                                        1.8 m of headroom at the target factor; every box of the room must fit at the
                                        target size (BoxBlocked). The player keeps their patch (carry by the floor centre),
                                        a rider keeps its box. Airborne / InDoorway / PlayerBlocked are not modelled.
  ('reveal', figure)                    eye standpoint reachable (a patch within posTolerance of eye - 1.65 m under the
                                        eye, within posTolerance horizontally), bound pose holds; Door figures un-conceal
                                        and discover their socket, Bridge figures join their end patches for good.
  ('reveal-pass', figure, a, b)         timed Door figure: reveal and cross its socket at once (conservative: the socket
                                        stays concealed afterwards; the door must be within the 10 m run budget).
  ('reveal-cross', figure, far)         timed Bridge figure: reveal and run across from the end the player can reach,
                                        eye -> near end -> far end <= 4 m/s x 2.5 s = 10 m; the bridge is never stored.
  ('mirror', id, from, to, crank)       a crank of the mirror within 1.8 m horizontally of a reachable patch, crank height
                                        within [-0.6, +1.2] m of that patch; turns to any other window (`from` / `to`
                                        are the windows' middle yaws, floats). Anchors are platforms, never shadow cells,
                                        so "no turn while on the bridge" holds by construction.
  ('rotate', room, axis, landing)       the player stands on a floor patch (<= 0.3 m) and lands on the floor patch(es)
                                        under the same cells in the new pose.
  ('box', ...) / ('box-via', ...)       as before, plus: a box is pushed only from a reachable patch it rests on, slides
                                        within its patch or drops (never climbs); alone through a door from a patch level
                                        with the sill (objectTraversal, world opening >= box size, `passes` /
                                        `maxObjectSize`). Sidecar spot centres are room-relative in the authored (x1)
                                        frame; in a scalable room the base point is carried by the factor and the box
                                        keeps its size. A spot may declare "via": [socket] to pin the landing of a push
                                        through that socket.
Zones: a zone reset also restores the zone's scales, revealed figures and mirror steps, and puts the player at the
zone's first checkpoint spawn. `--zone` works unchanged (figures / cranks / scalable rooms outside the scope are not
reachable anyway).
"""
from collections import namedtuple, deque
import math

import numpy as np

import ch5_geometry as G
from physical_model import v3
import check_ch5 as C

CELL = 0.25
STEP = 0.3                 # PlayerTuning.stepHeight
JUMP_UP = 1.0              # DoorTraversalSolver.MaxReachableThreshold / contract §1.2 "jumpable 1.0 m"
PLAYER_HEIGHT = 1.8        # PlayerTuning.height
PLAYER_WIDTH = 0.7         # 2 x radius
EYE = 1.65                 # PlayerTuning.eyeHeight
GAP_LEVEL = 2.0            # level / downward gap jump the model accepts (world metres)
GAP_MAX = 4.5              # gaps between GAP_LEVEL and this are reported for review
DOOR_APPROACH = 1.0        # how far from a door's inner face a patch may end and still reach it
CRANK_REACH = 1.8          # horizontal reach to a crank (interactDistance 2.5 m from a 1.65 m eye)
TIMED_LINGER = 2.5         # AnamorphMath.TimedLinger
WALK_SPEED = 4.0           # PlayerTuning walk speed
PLANK_OVERHANG = 0.6       # AnamorphGameplayBuilder.PlankOverhang (0.3 m past each end)
PLATFORM_TOP_TOL = 0.05    # ShadowSurfaceModel.PlatformTopTolerance
HEADROOM_TOL = 0.02


# body = (lo, hi) of the body-model run or None; links = the day's links per box placement; night = the same under the
# moon (None without sun.night). With a night the windows split wherever either light's links change (one state per
# combined window, so the mirror keeps its yaw across a time switch).
MirrorWindow = namedtuple('MirrorWindow', 'lo hi yaw links body night')


def ch5_state_type(State, night=False):
    fields = ('anchor', 'scales', 'revealed', 'mirrors')
    if night:
        # Ch5_Night_Amendment §5.1: time ('Day' | 'Night'), lit night stars, latched power sources
        fields += ('time', 'stars', 'latched')
    return namedtuple('Ch5NightState' if night else 'Ch5State', State._fields + fields)


def has_ch5_data(raw):
    if any(raw.get(k) for k in ('figures', 'pits', 'mirrors', 'shadowSurfaces', 'casters', 'nightStars', 'timeSwitch')):
        return True
    for r in raw.get('rooms') or []:
        if (r.get('scale') or {}).get('levels'):
            return True
        if any(d.get('concealed') and not _cue_managed(raw, d.get('socketId')) for d in r.get('doors') or []):
            return True   # Ch7: a door a cue reveals / conceals is chapter 7's (ch7_model), not an anamorph figure's
    return False


def _cue_managed(raw, sid):
    return any(e.get('reveal') == sid or e.get('conceal') == sid for c in raw.get('cues') or [] for e in (c or {}).get('effects') or [])


class Patches:
    """One room's rasterised walkable surfaces in one pose (frame: world minus room position, authored size)."""

    def __init__(self, room, pose, extra_boxes, pits, max_f):
        self.room = room
        s = room.size
        self.nx = max(1, int(round(s[0] / CELL)))
        self.nz = max(1, int(round(s[2] / CELL)))
        self.cx = -s[0] / 2 + (np.arange(self.nx) + 0.5) * CELL
        self.cz = -s[2] / 2 + (np.arange(self.nz) + 0.5) * CELL
        X, Z = np.meshgrid(self.cx, self.cz)          # [j, i]
        X, Z = X.reshape(-1), Z.reshape(-1)
        boxes = []
        for kind, name, lo, hi, _ in room.boxes(pose):
            if kind == 'glass':
                continue
            boxes.append((name, lo - room.pos, hi - room.pos))
        boxes.extend(extra_boxes)
        t = room.t
        ceiling = s[1] if room.ceiling else math.inf
        top_lo = -t - 1e-6
        nodes = []                                   # (cell, h, clearance, source)
        cover = []
        for name, lo, hi in boxes:
            m = (X > lo[0] + 1e-6) & (X < hi[0] - 1e-6) & (Z > lo[2] + 1e-6) & (Z < hi[2] - 1e-6)
            cover.append(m)
        bottoms = np.array([b[1][1] for b in boxes])
        tops = np.array([b[2][1] for b in boxes])
        for i, (name, lo, hi) in enumerate(boxes):
            top = hi[1]
            if top < top_lo or top >= s[1] - 1e-6:
                continue
            h = max(0.0, top) if top <= 1e-6 else top      # the slab / a hatch membrane in it = floor level
            cells = np.nonzero(cover[i])[0]
            if len(cells) == 0:
                continue
            clear = np.full(len(cells), ceiling - h)
            for k in range(len(boxes)):
                if k == i or tops[k] <= h + 1e-6:
                    continue
                mk = cover[k][cells]
                if mk.any():
                    clear[mk] = np.minimum(clear[mk], bottoms[k] - h)
            for c, cl in zip(cells, clear):
                nodes.append((int(c), float(h), float(cl), name))
        # pits: standing point inside a pit box (Bounds.Contains, inclusive) -> void
        keep = []
        for c, h, cl, name in nodes:
            p = (X[c] + room.pos[0], h + room.pos[1], Z[c] + room.pos[2])
            if any(all(lo[k] - 1e-6 <= p[k] <= hi[k] + 1e-6 for k in range(3)) for lo, hi in pits):
                continue
            if cl * max_f < PLAYER_HEIGHT - HEADROOM_TOL:
                continue
            keep.append((c, h, cl, name))
        # dedupe (cell, height)
        uniq = {}
        for c, h, cl, name in keep:
            key = (c, round(h, 4))
            if key not in uniq or cl < uniq[key][2]:
                uniq[key] = (c, h, cl, name if key not in uniq else uniq[key][3])
        self.nodes = sorted(uniq.values(), key=lambda n: (n[0], n[1]))
        self.by_cell = {}
        for idx, (c, h, cl, name) in enumerate(self.nodes):
            self.by_cell.setdefault(c, []).append(idx)
        for c in self.by_cell:
            self.by_cell[c].sort(key=lambda i: self.nodes[i][1])
        # merge into patches
        parent = list(range(len(self.nodes)))

        def find(a):
            while parent[a] != a:
                parent[a] = parent[parent[a]]
                a = parent[a]
            return a
        merge_tol = STEP / max_f
        self.adj = []
        for c, idxs in self.by_cell.items():
            i, j = c % self.nx, c // self.nx
            for di, dj in ((1, 0), (0, 1)):
                ii, jj = i + di, j + dj
                if ii >= self.nx or jj >= self.nz:
                    continue
                c2 = ii + jj * self.nx
                for a in idxs:
                    for b in self.by_cell.get(c2, ()):
                        if abs(self.nodes[a][1] - self.nodes[b][1]) <= merge_tol + 1e-6:
                            ra, rb = find(a), find(b)
                            if ra != rb:
                                parent[max(ra, rb)] = min(ra, rb)
                self.adj.append((c, c2))
        roots = {}
        self.node_patch = []
        for idx in range(len(self.nodes)):
            r = find(idx)
            if r not in roots:
                roots[r] = len(roots)
            self.node_patch.append(roots[r])
        n = len(roots)
        self.patch_nodes = [[] for _ in range(n)]
        for idx, p in enumerate(self.node_patch):
            self.patch_nodes[p].append(idx)
        names, used = [], {}
        for p in range(n):
            src = self.nodes[self.patch_nodes[p][0]][3]
            base = 'floor' if src in ('Floor', 'mem', 'hframe') else src[len('Fixture_'):] if src.startswith('Fixture_') else src
            used[base] = used.get(base, 0) + 1
            names.append(base if used[base] == 1 else f'{base}#{used[base]}')
        self.names = names
        self.index = {nm: p for p, nm in enumerate(names)}
        self.top = [max(self.nodes[i][1] for i in nodes_) for nodes_ in self.patch_nodes]
        self.low = [min(self.nodes[i][1] for i in nodes_) for nodes_ in self.patch_nodes]
        self.X, self.Z = X, Z
        self._edges()

    def _edges(self):
        """Patch-level edges: rise[(a, b)] = smallest authored rise from a to b over shared cell borders (<= 0: a drop)."""
        rise = {}
        for c1, c2 in self.adj:
            for ca, cb in ((c1, c2), (c2, c1)):
                A, B = self.by_cell.get(ca, ()), self.by_cell.get(cb, ())
                if not A or not B:
                    continue
                for a in A:
                    ha = self.nodes[a][1]
                    pa = self.node_patch[a]
                    below = [b for b in B if self.nodes[b][1] <= ha + 1e-6]
                    targets = [b for b in B if self.nodes[b][1] > ha + 1e-6]
                    if below:
                        targets.append(max(below, key=lambda b: self.nodes[b][1]))
                    for b in targets:
                        pb = self.node_patch[b]
                        if pa == pb:
                            continue
                        dh = self.nodes[b][1] - ha
                        if (pa, pb) not in rise or dh < rise[pa, pb]:
                            rise[pa, pb] = dh
        self.rise = rise
        # gap distances between patches without a shared border (min centre distance minus one cell)
        self.gap = {}
        pts = [np.stack([self.X[[self.nodes[i][0] for i in nodes_]], self.Z[[self.nodes[i][0] for i in nodes_]]], 1)
               for nodes_ in self.patch_nodes]
        n = len(pts)
        for a in range(n):
            for b in range(n):
                if a == b or (a, b) in rise:
                    continue
                d = _min_dist(pts[a], pts[b]) - CELL
                if d <= GAP_MAX / 0.5:
                    self.gap[a, b] = max(0.0, d)

    def cells_near(self, x, z, radius):
        m = (self.X - x) ** 2 + (self.Z - z) ** 2 <= radius * radius + 1e-9
        return set(np.nonzero(m)[0].tolist())

    def cell_of(self, x, z):
        i = min(max(int(math.floor((x + self.room.size[0] / 2) / CELL)), 0), self.nx - 1)
        j = min(max(int(math.floor((z + self.room.size[2] / 2) / CELL)), 0), self.nz - 1)
        return i + j * self.nx

    def node_at(self, x, z, y, tol, radius=0.0):
        """Patch whose surface is within `tol` of local height y at (x, z) (or within `radius` of it); None if none."""
        cells = {self.cell_of(x, z)} | (self.cells_near(x, z, radius) if radius > 0 else set())
        best = None
        for c in cells:
            for i in self.by_cell.get(c, ()):
                d = abs(self.nodes[i][1] - y)
                if d <= tol + 1e-6 and (best is None or d < best[0]):
                    best = (d, self.node_patch[i])
        return None if best is None else best[1]


def _min_dist(a, b):
    try:
        from scipy.spatial import cKDTree
        d, _ = cKDTree(b).query(a, k=1)
        return float(np.min(d))
    except ImportError:  # pragma: no cover
        best = math.inf
        for k in range(0, len(a), 512):
            diff = a[k:k + 512, None, :] - b[None, :, :]
            best = min(best, float(np.sqrt((diff ** 2).sum(-1)).min()))
        return best


class Ch5Model:
    def __init__(self, level):
        self.L = level
        raw = level.raw
        self.raw = raw
        from solve import State
        # Night (Ch5_Night_Amendment): only levels with sun.night have a time; others keep the plain Ch5State.
        self.night = C.has_night(raw)
        self.State = ch5_state_type(State, self.night)
        self.times = C.TIMES if self.night else ('Day',)
        ts = raw.get('timeSwitch') or {}
        self.time_room = ts.get('roomId')
        self.night_doors = frozenset(ts.get('nightDoors') or ())
        self.keep_doors = frozenset(C.keep_doors(raw))   # c5-p0 P0-1: arriving through these keeps the time
        self.switch_latches = frozenset((ts.get('requires') or {}).get('latched') or ())   # night only after these
        self.stars = {st['id']: st for st in raw.get('nightStars') or []}
        self.latch_sources = frozenset(sid for sid, (_, o, _) in C._sources(raw).items() if o.get('latch'))
        # rule C review §1.6: solve.py loads a level without check_ch5.check; a bad "requires" must not be proved as
        # "no gate" (empty) or "never night" (a source that cannot latch). Same messages as check_ch5.
        lid = raw.get('levelId')
        if 'requires' in ts and not self.switch_latches:
            raise C.Ch5Error(f"Level '{lid}': timeSwitch.requires.latched must list at least one latch source.")
        for sid in sorted(self.switch_latches - self.latch_sources, key=str):
            raise C.Ch5Error(f"Level '{lid}': timeSwitch requires source '{sid}', which is unknown or does not latch.")
        rooms = level.rooms
        self.scale_rooms = tuple(rid for rid in level.room_order if (rooms[rid].raw.get('scale') or {}).get('levels'))
        self.scale_index = {rid: i for i, rid in enumerate(self.scale_rooms)}
        self.scale_levels, self.scale_initial = {}, {}
        for rid in self.scale_rooms:
            sc = rooms[rid].raw['scale']
            levels = [G.parse_level(n) for n in sc['levels']]
            if None in levels or len(levels) < 2 or len(set(levels)) != len(levels):
                raise ValueError(f'{rid}: invalid scale levels {sc["levels"]}')
            init = G.parse_level(sc.get('initial') or 'One')
            if init not in levels:
                raise ValueError(f'{rid}: scale.initial not in levels')
            if rooms[rid].axes:
                raise ValueError(f'{rid}: a scalable room cannot rotate (O2)')
            self.scale_levels[rid], self.scale_initial[rid] = tuple(levels), init
        self.max_f = {rid: max(G.factor(lv) for lv in self.scale_levels.get(rid, ('One',))) for rid in rooms}
        self.figures = {f['id']: f for f in raw.get('figures') or []}
        self.figure_room = {}
        for fid, f in self.figures.items():
            self.figure_room[fid] = self._figure_room(f)
        self.concealable = frozenset(sid for sid, d in level.doors.items() if d.raw.get('concealed'))
        self.socket_figure = {f['socket']: fid for fid, f in self.figures.items() if str(f.get('shape', '')).lower() == 'door'}
        missing = self.concealable - set(self.socket_figure)
        if missing:
            raise ValueError(f'concealed sockets without a door figure: {sorted(missing)}')
        self.mirrors = tuple(m['id'] for m in raw.get('mirrors') or [])
        self.mirror_raw = {m['id']: m for m in raw.get('mirrors') or []}
        self.mirror_index = {mid: i for i, mid in enumerate(self.mirrors)}
        self.surfaces = {}
        for s in raw.get('shadowSurfaces') or []:
            self.surfaces.setdefault(s['roomId'], []).append(s)
        self.pits = {}
        for p in raw.get('pits') or []:
            c, sz = v3(p['center']), v3(p['size'])
            # PitZone.Box = Bounds(center, size); feet inside it = a fall
            self.pits.setdefault(p['roomId'], []).append((c - sz / 2, c + sz / 2))
        self.casters = {}
        for c in raw.get('casters') or []:
            self.casters.setdefault(c['roomId'], []).append(c)
        self.surface_model_cache = {}
        self.mirror_windows_cache = {}
        # Zone_D_Night_MoonRelay §3 (scheme B): moon wells. A catch mirror's night window signature carries a pseudo
        # link WELL_TAG per lit well, so its windows split where the grate's state changes and the 5 degree rule /
        # dominance cover the grate too; a fed mirror's night links are those with its well lit (gated per state).
        self.wells = {w['id']: w for w in C.moon_wells(raw)}
        self.well_of_fed = {w['feeds']: wid for wid, w in self.wells.items()}
        self.wells_of_catch = {}
        for wid, w in self.wells.items():
            self.wells_of_catch.setdefault(w['catch']['mirror'], []).append(wid)
        self.cranks = {}
        for m in raw.get('mirrors') or []:
            for k in m.get('cranks') or []:
                p = v3(k['position'])
                rid = self._room_containing(p)
                self.cranks.setdefault(rid, []).append((m['id'], k['id'], p))
        self.patch_cache, self.graph_cache, self.shadow_cache = {}, {}, {}
        self.exit_cache = {}
        self.notes = level.warnings
        for mid in self.mirrors:
            for time in self.times:
                C.check_windows(raw.get('levelId'), mid, self.time_windows(mid, time), time=time)
        if any(r.raw.get('apertures') for r in rooms.values()) and self.scale_rooms:
            self.note('beams with scalable rooms: shells / boxes are traced at x1 (beam x scale is not modelled)')
        if self.night:
            self._check_boxes_off_timed_surfaces()

    def _check_boxes_off_timed_surfaces(self):
        """Ch5_Night_Amendment §10 B: no box may rest on a surface that exists at one time only (a time-gated shadow
        surface, a night figure's bridge plank), or the time switch would drop it. Checked on every sidecar spot."""
        L = self.L
        for bid in L.box_ids:
            size = L.objects[bid].get('size', 1)
            for spot, data in L.spots[bid].items():
                room = L.rooms[data['room']]
                c = room.pos + v3(data['center'])
                base = c[1] - size / 2
                for sf in self.surfaces.get(room.rid, ()):
                    if C.surface_time(sf) == 'both':
                        continue
                    a = sf['area']
                    if abs(base - sf['y']) <= 0.05 and a['xMin'] - size / 2 < c[0] < a['xMax'] + size / 2 \
                            and a['zMin'] - size / 2 < c[2] < a['zMax'] + size / 2:
                        raise ValueError(f"{bid}:{spot} rests on shadow surface {sf['id']} (time {sf['time']}); "
                                         f"a box may not stand on a time-gated surface (Ch5_Night_Amendment §10 B)")
                for fid, f in self.figures.items():
                    if C.figure_time(f) != 'night' or not self._is_bridge(fid):
                        continue
                    a, b = v3(f['from']), v3(f['to'])
                    d = b - a
                    t = float(np.clip(np.dot(c - a, d) / max(1e-9, float(np.dot(d, d))), 0.0, 1.0))
                    p = a + d * t
                    side = np.linalg.norm((c - p)[[0, 2]])
                    if side < f.get('width', 1.6) / 2 + size / 2 and abs(base - p[1]) <= 0.3:
                        raise ValueError(f"{bid}:{spot} rests on night bridge {fid}; a box may not stand on a "
                                         f"time-gated surface (Ch5_Night_Amendment §10 B)")

    # ------------------------------------------------------------------ helpers

    def note(self, text):
        if text not in self.notes:
            self.notes.append(text)

    def _room_containing(self, p):
        from check_ch5 import is_inside, is_rotatable
        rooms = [r.raw for r in self.L.rooms.values()]
        for r in rooms:
            if not is_rotatable(r) and is_inside(r, p):
                return r['roomId']
        for r in rooms:
            if is_inside(r, p):
                return r['roomId']
        return None

    def _figure_room(self, f):
        if str(f.get('shape', '')).lower() == 'door' and f.get('socket') in self.L.doors:
            return self.L.doors[f['socket']].room.rid
        return self._room_containing(v3(f.get('eye')))

    def factor(self, state, rid):
        i = self.scale_index.get(rid)
        return 1.0 if i is None else G.factor(state.scales[i])

    def pose(self, state, rid):
        return state.poses[self.L.room_index[rid]]

    def concealed(self, state):
        """Sockets concealed right now: every figure socket whose (permanent) figure has not been revealed."""
        day = getattr(state, 'time', 'Day') == 'Day'
        return frozenset(s for s in self.concealable if self.socket_figure[s] not in state.revealed
                         or (day and not C.figure_present(self.figures[self.socket_figure[s]], 'Day')))

    def modelled(self, rid):
        r = self.L.rooms[rid]
        return not r.exterior and np.allclose(r.gravity, (0, -1, 0))

    def patches(self, rid, pose):
        key = rid, pose
        if key not in self.patch_cache:
            room = self.L.rooms[rid]
            extra = []
            for c in self.casters.get(rid, ()):
                ctr, sz = v3(c['center']) - room.pos, v3(c['size'])
                extra.append((f"caster:{c['id']}", ctr - sz / 2, ctr + sz / 2))
            for mid, kid, p in self.cranks.get(rid, ()):
                q = p - room.pos
                extra.append((f'crank:{kid}', q - np.array([.3, 0, .3]), q + np.array([.3, 1.1, .3])))
            self.patch_cache[key] = Patches(room, pose, extra, self.pits.get(rid, ()), self.max_f[rid])
        return self.patch_cache[key]

    # ------------------------------------------------------------------ boxes in a room

    def box_spots_in(self, state, rid):
        out = []
        for i, (bid, spot) in enumerate(zip(self.L.box_ids, state.boxes)):
            data = self.L.spots[bid][spot]
            if data['room'] == rid:
                out.append((bid, spot, v3(data['center']), self.L.objects[bid].get('size', 1)))
        return tuple(out)

    def box_world(self, state, bid, spot):
        """Box centre (world) and size: sidecar centres are authored (x1) room-relative; scalable rooms carry the base."""
        data = self.L.spots[bid][spot]
        room = self.L.rooms[data['room']]
        size = self.L.objects[bid].get('size', 1)
        f = self.factor(state, room.rid)
        c = v3(data['center'])
        base = np.array([c[0], c[1] - size / 2, c[2]]) * f
        return room.pos + base + np.array([0, size / 2, 0]), size

    # ------------------------------------------------------------------ the in-room graph

    def graph(self, state, rid):
        """(Patches, succ: list of sets over nodes 0..n-1 (patches) + box nodes, node names)."""
        pose = self.pose(state, rid)
        f = self.factor(state, rid)
        boxes = self.box_spots_in(state, rid)
        time = getattr(state, 'time', 'Day')
        surf_key = tuple((s['id'], state.mirrors[self.mirror_index[self._mirror_of(s)]]) for s in self.surfaces.get(rid, ()))
        bridges = tuple(sorted(fid for fid in state.revealed if self._is_bridge(fid) and self.figure_room[fid] == rid
                               and C.figure_present(self.figures[fid], time)))
        wells = tuple(self.fed_lit(state, self._mirror_of(s)) for s in self.surfaces.get(rid, ())) if self.wells else ()
        key = rid, pose, f, tuple((b[0], b[1]) for b in boxes), surf_key, bridges, time, wells
        if key in self.graph_cache:
            return self.graph_cache[key]
        P = self.patches(rid, pose)
        n = len(P.names)
        names = list(P.names)
        succ = [set() for _ in range(n)]
        for (a, b), dh in P.rise.items():
            if dh * f <= JUMP_UP + 1e-6:
                succ[a].add(b)
        for (a, b), d in P.gap.items():
            if P.top[b] <= P.top[a] + 1e-6:
                if d * f <= GAP_LEVEL + 1e-6:
                    succ[a].add(b)
                elif d * f <= GAP_MAX:
                    self.note(f'{rid}: gap of {d * f:.2f} m from {P.names[a]} to {P.names[b]} treated as not jumpable (review)')
        # box tops
        for bid, spot, c, size in boxes:
            base = c[1] - size / 2                  # authored local
            p = P.node_at(c[0], c[2], base, 0.05)
            k = len(names)
            names.append(f'box:{bid}')
            succ.append(set())
            if p is None:
                continue
            if size <= JUMP_UP + 1e-6:
                succ[p].add(k)
            succ[k].add(p)
            top = base * f + size                   # world, room-relative
            ring = P.cells_near(c[0], c[2], size / (2 * f) + CELL * 1.5)
            for cell in ring:
                for i in P.by_cell.get(cell, ()):
                    q = P.node_patch[i]
                    if q != p and P.nodes[i][1] * f - top <= JUMP_UP + 1e-6:
                        succ[k].add(q)
        # shadow surfaces
        for s in self.surfaces.get(rid, ()):
            for a, b in self.shadow_links(state, s, boxes):
                for pa in self.platform_patches(P, a):
                    for pb in self.platform_patches(P, b):
                        if pa != pb:
                            succ[pa].add(pb)
        # revealed (permanent) bridges
        for fid in bridges:
            ends = self.bridge_ends(rid, pose, fid)
            if ends:
                a, b = ends
                succ[a].add(b)
                succ[b].add(a)
        reach = [None] * len(names)
        result = (P, succ, names, reach)
        self.graph_cache[key] = result
        return result

    @staticmethod
    def reach_from(graph, node):
        P, succ, names, reach = graph
        if reach[node] is None:
            seen, q = {node}, deque([node])
            while q:
                a = q.popleft()
                for b in succ[a]:
                    if b not in seen:
                        seen.add(b)
                        q.append(b)
            reach[node] = frozenset(seen)
        return reach[node]

    def canonical(self, graph, node):
        r = self.reach_from(graph, node)
        return min(v for v in r if node in self.reach_from(graph, v))

    def anchor_node(self, graph, name):
        return graph[2].index(name)

    def _is_bridge(self, fid):
        return str(self.figures[fid].get('shape', '')).lower() == 'bridge'

    def bridge_ends(self, rid, pose, fid):
        f = self.figures[fid]
        room = self.L.rooms[rid]
        P = self.patches(rid, pose)
        a, b = v3(f['from']) - room.pos, v3(f['to']) - room.pos
        along = (b - a) / max(1e-9, float(np.linalg.norm(b - a)))
        pa = P.node_at(a[0] - along[0] * 0.15, a[2] - along[2] * 0.15, a[1], STEP, radius=0.5)
        pb = P.node_at(b[0] + along[0] * 0.15, b[2] + along[2] * 0.15, b[1], STEP, radius=0.5)
        if pa is None or pb is None or pa == pb:
            self.note(f'bridge figure {fid}: no distinct patches under its ends (from {P.names[pa] if pa is not None else None}, '
                      f'to {P.names[pb] if pb is not None else None})')
            return None
        return pa, pb

    @staticmethod
    def platform_patches(P, block_id):
        """Patches made of a platform Block's top. Patches are named after one fixture that forms them; a platform
        merged into a patch named after another fixture (a stair flush with it) is found through its own top cells."""
        named = {i for i, n in enumerate(P.names) if n == block_id or n.startswith(block_id + '#')}
        named |= {P.node_patch[i] for i, node in enumerate(P.nodes) if node[3] in (block_id, 'Fixture_' + block_id)}
        return sorted(named)

    def _mirror_of(self, surface):
        if surface.get('mirror'):
            return surface['mirror']
        ms = [m for m in self.mirrors if self.mirror_raw[m]['roomId'] == surface['roomId']]
        return ms[0]

    def yaw_of(self, mid, step):
        """Yaw of a mirror window state: the middle sample of the window."""
        return self.mirror_windows(mid)[step].yaw

    def mirror_count(self, mid):
        return len(self.mirror_windows(mid))

    def mirror_initial(self, mid):
        return self.window_at(mid, C.initial_yaw(self.mirror_raw[mid]))

    def window_at(self, mid, yaw):
        """Index of the window holding a yaw (the nearest sample's window)."""
        ws = self.mirror_windows(mid)
        best = min(range(len(ws)), key=lambda k: 0.0 if ws[k].lo - 1e-6 <= yaw <= ws[k].hi + 1e-6
                   else min(abs(yaw - ws[k].lo), abs(yaw - ws[k].hi)))
        return best

    def light(self, surface, step, time='Day'):
        return self.light_at(surface, self.yaw_of(self._mirror_of(surface), step), time)

    def light_at(self, surface, yaw, time='Day'):
        """The mirror's reflected light (None = no light: night only, Ch5_Night_Amendment §2.2). A fed mirror's night
        light is its well's (as if lit: the windows' night links; shadow_links gates them on the well's state)."""
        return C.light_at(self.raw, self.mirror_raw[self._mirror_of(surface)], yaw, time, well_lit=True)

    WELL_TAG = 'well'

    def well_lit(self, state, wid):
        """The moon well is lit in this state: night, and its catch mirror's window carries the well's pseudo link."""
        if getattr(state, 'time', 'Day') != 'Night':
            return False
        mid = self.wells[wid]['catch']['mirror']
        w = self.mirror_windows(mid)[state.mirrors[self.mirror_index[mid]]]
        return bool(w.night) and (self.WELL_TAG, wid, 'lit') in w.night[0]

    def fed_lit(self, state, mid):
        """None for a mirror no well feeds; else whether its well is lit in this state."""
        wid = self.well_of_fed.get(mid)
        return None if wid is None else self.well_lit(state, wid)

    def shadow_links(self, state, surface, boxes):
        """Pairs of platform centres (room-local x, z, y) joined by the surface in this state (ShadowBridgeMath).
        A surface absent at the state's time, or without light, joins nothing (§2.3: all fog)."""
        time = getattr(state, 'time', 'Day')
        if not C.surface_present(surface, time):
            return ()
        mid = self._mirror_of(surface)
        if time == 'Night' and self.fed_lit(state, mid) is False:
            return ()                                   # moon well dark: the fed mirror has no light (all fog)
        step = state.mirrors[self.mirror_index[mid]]
        room = self.L.rooms[surface['roomId']]
        box_world = tuple((tuple(np.round(room.pos + c, 6)), size) for _, _, c, size in boxes)
        key = surface['id'], step, box_world, time
        if key not in self.shadow_cache:
            self.shadow_cache[key] = self._shadow_links(surface, step, box_world, time)
        return self.shadow_cache[key]

    def time_windows(self, mid, time):
        """[(lo, hi, links)] of one light: the combined windows merged where that light's links do not change
        (the windows a player sees at that time; check_ch5.check_windows applies the width rule to them)."""
        out = []
        for w in self.mirror_windows(mid):
            links = w.links if time == 'Day' else w.night
            if out and out[-1][2] == links:
                out[-1] = (out[-1][0], w.hi, links)
            else:
                out.append((w.lo, w.hi, links))
        return out

    # ------------------------------------------------------------------ continuous mirrors: windows

    def mirror_box_configs(self, mid):
        """Box placements that can shade the mirror's surfaces: () plus every combination of the room's boxes at their
        sidecar spots in that room (each box absent or at one of its spots there)."""
        rid = self.mirror_raw[mid]['roomId']
        room = self.L.rooms[rid]
        options = []
        for bid in self.L.box_ids:
            size = self.L.objects[bid].get('size', 1)
            here = [(tuple(np.round(room.pos + v3(d['center']), 6)), size)
                    for _, d in sorted(self.L.spots[bid].items()) if d['room'] == rid]
            if here:
                options.append([None] + here)
        configs = [()]
        for opts in options:
            configs = [c + ((o,) if o is not None else ()) for c in configs for o in opts]
        if len(configs) > 64:
            raise ValueError(f'mirror {mid}: {len(configs)} box placements in its room; the window scan is not built for that')
        return configs

    def _window_inputs(self, mid):
        m = self.mirror_raw[mid]
        rid = m['roomId']
        room = self.L.rooms[rid]
        surfaces = [s for s in self.surfaces.get(rid, ()) if self._mirror_of(s) == mid]
        return dict(sun=list(map(float, C.sun_direction(self.raw))), mirror={k: m.get(k) for k in ('tilt', 'yawRange')},
                    surfaces=surfaces, casters=self.casters.get(rid, []),
                    fixtures=room.raw.get('fixtures') or [], pos=list(map(float, room.pos)), size=list(map(float, room.size)),
                    boxes=[[list(c), s] for cfg in self.mirror_box_configs(mid) for c, s in cfg], sample=C.YAW_SAMPLE,
                    version=6, support=G.SUPPORT_RADIUS, clearance=G.PLAYER_RADIUS, jump=G.JUMP_GAP,
                    **(dict(wells=[self.wells[w] for w in sorted(set(self.wells_of_catch.get(mid, ()))
                                                                 | ({self.well_of_fed[mid]} if mid in self.well_of_fed else set()))],
                            well_version=1, mirrors={k: self.mirror_raw[k] for k in sorted(self.mirror_raw)})
                       if mid in self.wells_of_catch or mid in self.well_of_fed else {}),
                    **(dict(night=list(map(float, C.night_direction(self.raw))), night_version=1) if self.night else {}))

    def mirror_windows(self, mid):
        """Windows of a continuous mirror: [MirrorWindow(lo, hi, yaw, links)] in yaw order. lo / hi are the first and
        last samples with the window's signature, yaw its middle sample, links the set of (surface, platform, platform)
        the surfaces join there, one set per box placement (mirror_box_configs order; [0] = no box). Cached on disk (__pycache__/ch5_windows) by a hash of every
        input, so the 0.25 degree scan runs once per change of the mirror's room."""
        if mid in self.mirror_windows_cache:
            return self.mirror_windows_cache[mid]
        import hashlib, json, os
        inputs = self._window_inputs(mid)
        digest = hashlib.sha1(json.dumps(inputs, sort_keys=True, default=str).encode()).hexdigest()[:16]
        cache_dir = os.path.join(os.path.dirname(os.path.abspath(__file__)), '__pycache__', 'ch5_windows')
        path = os.path.join(cache_dir, f'{mid}_{digest}.json')
        rows = None
        if os.environ.get('CH5_WINDOW_CACHE', '1') != '0' and os.path.exists(path):
            try:
                with open(path) as f:
                    rows = json.load(f)
            except (OSError, ValueError):
                rows = None
        if rows is None:
            rows = self._scan_windows(mid)
            try:
                os.makedirs(cache_dir, exist_ok=True)
                tmp = path + f'.{os.getpid()}.tmp'
                with open(tmp, 'w') as f:
                    json.dump(rows, f)
                os.replace(tmp, path)
            except OSError:
                pass
        def links(rows_):
            return tuple(frozenset(tuple(l) for l in per) for per in rows_)
        ws = [MirrorWindow(r['lo'], r['hi'], r['yaw'], links(r['links']), tuple(r['body']) if r.get('body') else None,
                           links(r['night']) if r.get('night') is not None else None)
              for r in rows]
        self.mirror_windows_cache[mid] = ws
        return ws

    def _scan_windows(self, mid):
        m = self.mirror_raw[mid]
        rid = m['roomId']
        surfaces = [s for s in self.surfaces.get(rid, ()) if self._mirror_of(s) == mid]
        configs = self.mirror_box_configs(mid)
        samples = C.yaw_samples(m)
        sigs, body = [], []

        catches = self.wells_of_catch.get(mid, ())

        def sig(yaw, support):
            tags = frozenset((self.WELL_TAG, wid, 'lit') for wid in catches if C.grate_lit(self.raw, self.wells[wid], yaw))
            return tuple(tuple(frozenset((s['id'], a, b) for s in surfaces if C.surface_present(s, time)
                                         for a, b in self._shadow_links_at(s, yaw, cfg, support=support, time=time))
                               | (tags if time == 'Night' else frozenset())
                               for cfg in configs) for time in self.times)
        for yaw in samples:
            sigs.append(sig(yaw, G.SUPPORT_RADIUS))
            body.append(sig(yaw, None))
        rows = []
        start = 0
        for k in range(1, len(samples) + 1):
            if k == len(samples) or sigs[k] != sigs[start]:
                # aim at the middle of the longest run where the body model gives every link too (the robot walks the bridge's middle
                # there, not a strip only the capsule's edge can hold); the support window's middle when there is none
                best, run = None, None
                for i in range(start, k + 1):
                    same = i < k and all(a <= b for st, bt in zip(sigs[i], body[i]) for a, b in zip(st, bt))   # the body model holds every link too
                    if same and run is None:
                        run = i
                    if not same and run is not None:
                        if best is None or i - run > best[1] - best[0] + 1:
                            best = (run, i - 1)
                        run = None
                mid_k = (best[0] + best[1]) // 2 if best else (start + k - 1) // 2
                rows.append(dict(lo=samples[start], hi=samples[k - 1], yaw=samples[mid_k],
                                 links=[sorted(list(t) for t in per) for per in sigs[start][0]],
                                 body=[samples[best[0]], samples[best[1]]] if best else None,
                                 **(dict(night=[sorted(list(t) for t in per) for per in sigs[start][1]]) if self.night else {})))
                start = k
        return rows

    def dominated_windows(self, mid):
        """Narrow windows (< check_ch5.MIN_WINDOW) whose links are within a neighbour's for every box placement: turning
        there is never better than turning to that neighbour, so the solver does not offer it (check_windows guarantees
        every narrow window is one of these)."""
        key = ('dominated', mid)
        if key not in self.mirror_windows_cache:
            ws = self.mirror_windows(mid)
            out = set()
            for k, w in enumerate(ws):
                if w.hi - w.lo >= C.MIN_WINDOW - 1e-6:
                    continue
                for j in (k - 1, k + 1):
                    if 0 <= j < len(ws) and all(set(a) <= set(b) for a, b in zip(w.links, ws[j].links)) \
                            and (w.night is None or all(set(a) <= set(b) for a, b in zip(w.night, ws[j].night))):
                        out.add(k)
            self.mirror_windows_cache[key] = frozenset(out)
        return self.mirror_windows_cache[key]

    def shadow_platform_reach_at(self, surface_id, yaw, start_platform):
        """Design helper: platforms reachable from one platform with the mirror at a yaw (authored casters only)."""
        surface = next(s for ss in self.surfaces.values() for s in ss if s['id'] == surface_id)
        return {start_platform} | {b for a, b in self._shadow_links_at(surface, yaw, ()) if a == start_platform}

    def window_report(self, mid):
        """Text lines: every window of a continuous mirror with its bounds, width and what it joins."""
        out = []
        for k, w in enumerate(self.mirror_windows(mid)):
            parts = []
            for c, per in enumerate(w.links):
                joins = sorted({f'{a}~{b}' if a < b else f'{b}~{a}' for _, a, b in per})
                if c == 0 or set(per) != set(w.links[0]):
                    parts.append(('' if c == 0 else f'box#{c} ') + (', '.join(joins) if joins else '-'))
            body = f' body [{w.body[0]:.2f}, {w.body[1]:.2f}]' if w.body else ' body -'
            if w.night is not None:
                joins = sorted({f'{a}~{b}' if a < b else f'{b}~{a}' for t, a, b in w.night[0] if t != self.WELL_TAG})
                parts.append('night ' + (', '.join(joins) if joins else '-'))
                lit = sorted(a for t, a, _ in w.night[0] if t == self.WELL_TAG)
                if lit:
                    parts.append('well lit ' + ', '.join(lit))
            out.append(f'{mid} w{k} [{w.lo:.2f}, {w.hi:.2f}] width {w.hi - w.lo:.2f} mid {w.yaw:.2f}{body}: ' + ' | '.join(parts))
        return out

    def surface_model(self, surface):
        """(area grid, footprint grid, platforms) of a surface, as ShadowSurfaceModel + the runtime-test footprint grid."""
        if surface['id'] not in self.surface_model_cache:
            self.surface_model_cache[surface['id']] = self._surface_model(surface)
        return self.surface_model_cache[surface['id']]

    def _surface_model(self, surface):
        room = self.L.rooms[surface['roomId']]
        y = surface['y']
        plats, blockers = [], []
        for k, fx in enumerate(room.raw.get('fixtures') or []):
            if str(fx.get('type', 'Block')).lower() != 'block':
                continue
            c, sz = room.pos + v3(fx['center']), v3(fx['size'])
            rect = G.Rect(c[0] - sz[0] / 2, c[2] - sz[2] / 2, sz[0], sz[2])
            top, bottom = c[1] + sz[1] / 2, c[1] - sz[1] / 2
            if abs(top - y) <= PLATFORM_TOP_TOL:
                plats.append((fx.get('id') or f'Block_{k}', rect))
            elif top > y + STEP and bottom < y + PLAYER_HEIGHT:
                blockers.append(rect)            # a pier / post in the body's way (support model keeps clear of it)
        a = surface['area']
        area = G.ShadowGrid(a['xMin'], a['zMin'], a['xMax'], a['zMax'], G.CELL_SIZE, plats)
        x0, z0 = room.pos[0] - room.size[0] / 2, room.pos[2] - room.size[2] / 2
        foot = G.ShadowGrid(x0, z0, x0 + room.size[0], z0 + room.size[2], G.CELL_SIZE, plats)
        foot.blockers = blockers
        return area, foot, plats

    def surface_solid(self, surface, step, box_world=(), time='Day'):
        return self.surface_solid_at(surface, self.yaw_of(self._mirror_of(surface), step), box_world, time)

    def surface_solid_at(self, surface, yaw, box_world=(), time='Day'):
        area, foot, plats = self.surface_model(surface)
        light = self.light_at(surface, yaw, time)
        if light is None or not C.surface_present(surface, time):     # §2.3: no light / absent = all fog
            return area, foot, plats, np.zeros_like(G.solid_cells(area, [], False))
        shadows = [G.box_shadow(v3(c['center']), v3(c['size']), light, surface['y'])
                   for c in self.casters.get(surface['roomId'], ())]
        shadows += [G.box_shadow(c, (size, size, size), light, surface['y']) for c, size in box_world]
        rule = str(surface.get('rule') or 'Shadow').lower() == 'light'
        return area, foot, plats, G.solid_cells(area, shadows, rule)

    def _shadow_links(self, surface, step, box_world, time='Day'):
        return self._shadow_links_at(surface, self.yaw_of(self._mirror_of(surface), step), box_world, time=time)

    def _shadow_links_at(self, surface, yaw, box_world, support=G.SUPPORT_RADIUS, time='Day'):
        if self.light_at(surface, yaw, time) is None or not C.surface_present(surface, time):
            return ()
        area, foot, plats, solid = self.surface_solid_at(surface, yaw, box_world, time)
        fs = G.map_cells(area, solid, foot)   # the area's cells on the footprint grid (ShadowBridgeRuntimeTests.Reach)
        reach = G.Reach(foot, fs, support=support)
        labels = reach.platform_labels()     # platforms sharing a walkable region (not from each centre: a post or a
        links = []                           # wall's clearance may cover a centre, and links stay symmetric)
        for pid, _ in plats:
            for qid, _ in plats:
                if qid != pid and labels.get(pid, set()) & labels.get(qid, set()):
                    links.append((pid, qid))
        return tuple(sorted(set(links)))

    def shadow_platform_reach(self, surface_id, step, start_platform):
        """Design helper: platforms reachable from one platform at a mirror step (authored casters only)."""
        surface = next(s for ss in self.surfaces.values() for s in ss if s['id'] == surface_id)
        return {start_platform} | {b for a, b in self._shadow_links(surface, step, ()) if a == start_platform}

    # ------------------------------------------------------------------ doors

    def door_geometry(self, state, sid):
        """Frame of a door at its room's current pose and scale, in the room frame (world minus position)."""
        d = self.L.doors[sid]
        room = d.room
        f = self.factor(state, room.rid)
        fr = self.L.frame(state, sid)
        c = (fr['center'] - room.pos) * f
        return dict(center=c, normal=fr['normal'], up=fr['up'], right=fr['right'], w=fr['w'] * f, h=fr['h'] * f,
                    thickness=fr['thickness'] * f, f=f)

    @staticmethod
    def door_class(fr):
        facing = float(np.dot(fr['normal'], (0, -1, 0)))
        return 'FloorHatch' if facing > 0.5 else 'CeilingHatch' if facing < -0.5 else 'Wall'

    @staticmethod
    def vertical_extent(fr):
        return abs(fr['up'][1]) * fr['h'] + abs(fr['right'][1]) * fr['w']

    def player_fits(self, state, sid):
        fr = self.door_geometry(state, sid)
        if self.door_class(fr) == 'Wall':
            vert = self.vertical_extent(fr)
            across = fr['w'] + fr['h'] - vert
            return vert >= PLAYER_HEIGHT - 1e-6 and across >= PLAYER_WIDTH - 1e-6
        return min(fr['w'], fr['h']) >= PLAYER_WIDTH - 1e-6

    def object_fits(self, state, sid, size):
        fr = self.door_geometry(state, sid)
        return min(fr['w'], fr['h']) >= size - 1e-6

    def attachments(self, state, sid, arrival=False):
        """Patches the player can leave by door `sid` (or, arrival=True, the one they land on)."""
        rid = self.L.doors[sid].room.rid
        if not self.modelled(rid):
            return [0] if arrival or self.L.doors[sid].departable(self.pose(state, rid)) else []
        f = self.factor(state, rid)
        P = self.patches(rid, self.pose(state, rid))
        fr = self.door_geometry(state, sid)
        cls = self.door_class(fr)
        out = []
        if cls == 'Wall':
            vert = self.vertical_extent(fr)
            sill = fr['center'][1] - vert / 2
            top = sill + vert
            inner = fr['center'] - fr['normal'] * fr['thickness'] / 2
            n = np.array([fr['normal'][0], 0, fr['normal'][2]])
            right = np.cross(n, (0, 1, 0))
            across = fr['w'] + fr['h'] - vert
            cand = []
            for c, idxs in P.by_cell.items():
                q = np.array([P.X[c] * f, 0, P.Z[c] * f])
                dep = float(np.dot(inner - q, n))
                lat = abs(float(np.dot(q - inner, right)))
                if -1e-6 <= dep <= DOOR_APPROACH + CELL and lat <= across / 2:
                    for i in idxs:
                        h = P.nodes[i][1] * f
                        if P.nodes[i][2] * f < PLAYER_HEIGHT - HEADROOM_TOL:
                            continue
                        cand.append((h, P.node_patch[i]))
            if arrival:
                below = [(h, p) for h, p in cand if h <= sill + STEP]
                return [max(below)[1]] if below else []
            for h, p in cand:
                if sill - h <= JUMP_UP + 1e-6 and h + PLAYER_HEIGHT <= top + 1e-3 and p not in out:
                    out.append(p)
            return out
        # hatches: the cells under the opening
        half_x = (abs(fr['right'][0]) * fr['w'] + abs(fr['up'][0]) * fr['h']) / 2
        half_z = (abs(fr['right'][2]) * fr['w'] + abs(fr['up'][2]) * fr['h']) / 2
        cx, cz = fr['center'][0], fr['center'][2]
        cand = []
        for c, idxs in P.by_cell.items():
            x, z = P.X[c] * f, P.Z[c] * f
            if abs(x - cx) <= half_x and abs(z - cz) <= half_z:
                for i in idxs:
                    if P.nodes[i][2] * f >= PLAYER_HEIGHT - HEADROOM_TOL:
                        cand.append((P.nodes[i][1] * f, P.node_patch[i]))
        if cls == 'FloorHatch':
            floor = [(h, p) for h, p in cand if h <= STEP]
            if arrival:
                return [min(floor)[1]] if floor else []
            return sorted({p for _, p in floor})
        # ceiling hatch: arrival only (DoorFrame.CeilingHatch, as the legacy model); land on the highest patch below
        if arrival:
            return [max(cand)[1]] if cand else []
        return []

    def link_open(self, state, a, b, concealed=None):
        concealed = self.concealed(state) if concealed is None else concealed
        powered = self.L.powered(state)
        if a not in powered or b not in powered or a in concealed or b in concealed:
            return False
        return not self.size_locked(state, a, b)

    def size_locked(self, state, a, b):
        """RoomGraph.IsSizeLocked: only when an end's room scales; world openings differ by more than 5 cm."""
        if self.L.doors[a].room.rid not in self.scale_index and self.L.doors[b].room.rid not in self.scale_index:
            return False
        fa, fb = self.door_geometry(state, a), self.door_geometry(state, b)
        return not G.openings_match((fa['w'], fa['h']), (fb['w'], fb['h']))

    def light_edges(self, state, edges):
        concealed = self.concealed(state)
        return frozenset(e for e in edges if e[0] not in concealed and e[1] not in concealed and not self.size_locked(state, *e))

    def pass_rule_ok(self, a, b, body, size=0):
        for sid in (a, b):
            raw = self.L.doors[sid].raw
            rule = str(raw.get('passes', 'Both')).lower()
            if (body == 'player' and rule == 'objectonly') or (body == 'object' and rule == 'playeronly'):
                return False
            limit = raw.get('maxObjectSize', 0)
            if body == 'object' and limit > 0 and size > limit + 1e-4:
                return False
        return True

    def exit_clear(self, state, b, moving_box=None, concealed=None):
        """Legacy exit-box check (5 cm shrink, 0.45 m deep) with the target room scaled about its position."""
        d = self.L.doors[b]
        room = d.room
        f = self.factor(state, room.rid)
        fr = self.L.frame(state, b)
        center_w = room.pos + (fr['center'] - room.pos) * f
        t = fr['thickness'] * f
        center = center_w - fr['normal'] * (t / 2 + .5)
        half = (np.abs(fr['right']) * max(fr['w'] * f / 2 - .05, .01) + np.abs(fr['up']) * max(fr['h'] * f / 2 - .05, .01)
                + np.abs(fr['normal']) * .45)
        pose = self.pose(state, room.rid)
        key = room.rid, pose, f
        if key not in self.exit_cache:
            self.exit_cache[key] = [(k, n, room.pos + (lo - room.pos) * f, room.pos + (hi - room.pos) * f, s)
                                    for k, n, lo, hi, s in room.boxes(pose)]
        partners = self.L.partners(state)
        boxes = []
        for i, (bid, spot) in enumerate(zip(self.L.box_ids, state.boxes)):
            if bid == moving_box:
                continue
            c, size = self.box_world(state, bid, spot)
            boxes.append(('solid', bid, c - size / 2, c + size / 2, None))
        for kind, name, lo, hi, sid in self.exit_cache[key] + boxes:
            if kind == 'membrane' and sid in partners and self.link_open(state, sid, partners[sid], concealed):
                continue
            if np.all(center - half < hi - 1e-6) and np.all(center + half > lo + 1e-6):
                return False
        return True

    # ------------------------------------------------------------------ states

    def initial(self, base):
        scales = tuple(self.scale_initial[r] for r in self.scale_rooms)
        mirrors = tuple(self.mirror_initial(m) for m in self.mirrors)
        extra = {}
        if self.night:
            time = (self.L.zone_scope or {}).get('time') or 'Day'
            extra = dict(time=time, stars=frozenset(self.L.zone_scope.get('stars') or ()) if self.L.zone_scope else frozenset(),
                         latched=frozenset())
        state = self.State(*base, anchor=None, scales=scales, revealed=frozenset(), mirrors=mirrors, **extra)
        state = state._replace(discovered=state.discovered - self.concealed(state))
        spawn = v3(self.raw['playerSpawn']['position'])
        if self.L.zone_scope:
            return self.settle(self.at_checkpoint(state, self.L.zone_checkpoints[self.L.zone_scope['zone']][0]))
        return self.settle(self.locate(state, state.room, spawn))

    # ------------------------------------------------------------------ night (Ch5_Night_Amendment)

    def time_after_arrival(self, state, b):
        """§1.2: the only switch - arriving in the timeSwitch room through socket b."""
        if not self.night or self.L.doors[b].room.rid != self.time_room:
            return getattr(state, 'time', 'Day')
        if b in self.keep_doors:
            return getattr(state, 'time', 'Day')   # c5-p0 P0-1 (user 2026-11-30): a wing done at night comes home at night
        if b in self.night_doors and self.switch_latches <= getattr(state, 'latched', frozenset()):
            return 'Night'
        return 'Day'   # a day door, or the night door before every required lock latched (user 2026-11-27)

    def active_sources(self, state):
        """Sensors lit and plates pressed in this state (their own output, before latching)."""
        return self.L.active_sources(state)

    def settle(self, state):
        """§4.4: latch every latch source that is active now (a latched source stays powered until a full restart)."""
        if not self.night or not self.latch_sources:
            return state
        add = (self.active_sources(state) & self.latch_sources) - state.latched
        return state._replace(latched=state.latched | add) if add else state

    def sensor_stars(self, before, after):
        """§10 A (user 2026-11-26): a sensor star lights when, at night, the player's move turns its sensor into the
        wanted state (when lit: dark -> lit; when dark: lit -> dark). Never for the time switch itself."""
        if before.time != 'Night' or after.time != 'Night':
            return frozenset()
        sensors = [(sid, st) for sid, st in self.stars.items() if st.get('sensor') and sid not in after.stars]
        if not sensors:
            return frozenset()
        a, b = self.active_sources(before), self.active_sources(after)
        out = set()
        for sid, st in sensors:
            was, now = st['sensor'] in a, st['sensor'] in b
            if (st['when'] == 'lit' and not was and now) or (st['when'] == 'dark' and was and not now):
                out.add(sid)
        return frozenset(out)

    def star_moves(self, state, gr, reach):
        """('star', id): at night, a reachable patch stands inside the star's trigger box. The trigger is written like
        `goal`: room-local, center = the box's bottom centre (GoalZone), size = full extent; the feet point decides."""
        if not self.night or state.time != 'Night' or gr is None:
            return
        rid = state.room
        room = self.L.rooms[rid]
        f = self.factor(state, rid)
        P = gr[0]
        for sid in sorted(self.stars):
            st = self.stars[sid]
            trig = st.get('trigger')
            if sid in state.stars or not trig or trig['roomId'] != rid:
                continue
            c, half = v3(trig['center']), v3(trig['size']) / 2
            hit = None
            for p in sorted(reach):
                if p >= len(P.names):
                    continue
                for i in P.patch_nodes[p]:
                    cell, h, _, _ = P.nodes[i]
                    q = np.array([P.X[cell], h, P.Z[cell]]) * f      # feet, room-local at the current scale
                    if abs(q[0] - c[0]) <= half[0] + 1e-6 and abs(q[2] - c[2]) <= half[2] + 1e-6 \
                            and c[1] - 0.05 <= q[1] <= c[1] + 2 * half[1] + 1e-6:
                        hit = p
                        break
                if hit is not None:
                    break
            if hit is not None:
                ns = state._replace(stars=state.stars | {sid})
                yield ('star', sid), self.with_anchor(ns, rid, hit)

    def at_checkpoint(self, state, cp):
        """CheckpointLayout.spawn is room-local feet position."""
        rid = cp['roomId']
        return self.locate(state._replace(room=rid), rid, self.L.rooms[rid].pos + v3(cp.get('spawn') or [0, 0, 0]))

    def locate(self, state, rid, world, name_hint=None):
        """State with the anchor at the patch under a world point of room rid."""
        if not self.modelled(rid):
            return state._replace(anchor='room')
        gr = self.graph(state, rid)
        P = gr[0]
        room = self.L.rooms[rid]
        f = self.factor(state, rid)
        q = (np.asarray(world, float) - room.pos) / f
        p = P.node_at(q[0], q[2], q[1], STEP / f, radius=0.6)
        if p is None:
            # highest patch below the point
            cands = [(P.nodes[i][1], P.node_patch[i]) for i in P.by_cell.get(P.cell_of(q[0], q[2]), ()) if P.nodes[i][1] <= q[1] + STEP]
            if not cands:
                raise ValueError(f'{rid}: no walkable surface under {list(np.round(world, 3))}')
            p = max(cands)[1]
        return state._replace(anchor=gr[2][self.canonical(gr, p)])

    def with_anchor(self, state, rid, node):
        gr = self.graph(state, rid)
        return state._replace(anchor=gr[2][self.canonical(gr, node)])

    def feet_in_box(self, state, box):
        """Some patch reachable from the player's anchor has a cell whose standing point (cell centre, surface height,
        authored room-local frame like the box) lies inside the box: x / z within size/2 of center, height within
        [center.y, center.y + size.y]. Unmodelled rooms: True (the caller has already checked the room)."""
        gr, reach = self.reachable(state)
        if gr is None:
            return True
        P = gr[0]
        key = (box['roomId'],) + tuple(float(box[k][c]) for k in ('center', 'size') for c in 'xyz')
        cache = P.__dict__.setdefault('_box_patches', {})
        if key not in cache:
            c, s = v3(box['center']), v3(box['size'])
            eps = 1e-6
            inside = set()
            for i, (cell, h, _, _) in enumerate(P.nodes):
                if (abs(P.X[cell] - c[0]) <= s[0] / 2 + eps and abs(P.Z[cell] - c[2]) <= s[2] / 2 + eps
                        and c[1] - eps <= h <= c[1] + s[1] + eps):
                    inside.add(P.node_patch[i])
            cache[key] = frozenset(inside)
        return bool(cache[key] & set(reach))

    def reachable(self, state):
        """(graph, set of reachable node indices) for the player's current room and anchor."""
        rid = state.room
        if not self.modelled(rid):
            return None, {0}
        gr = self.graph(state, rid)
        node = gr[2].index(state.anchor)
        return gr, self.reach_from(gr, node)

    def enter(self, state):
        L = self.L
        concealed = self.concealed(state)
        seen = (frozenset(L.by_room[state.room]) | L.visible(state.room, state.poses)) - concealed
        return state._replace(discovered=state.discovered | seen)

    def arrive(self, state, b):
        """Player arrives through socket b: room, anchor, discovery (and, with a night, the time switch)."""
        rid = self.L.doors[b].room.rid
        st = state._replace(room=rid)
        if self.night:
            st = st._replace(time=self.time_after_arrival(state, b))
        if not self.modelled(rid):
            return self.enter(st._replace(anchor='room'))
        land = self.attachments(st, b, arrival=True)
        if not land:
            return None
        return self.enter(self.with_anchor(st, rid, land[0]))

    # ------------------------------------------------------------------ moves

    def moves(self, state):
        if not self.night:
            yield from self._moves(state)
            return
        for mv, ns in self._moves(state):
            if mv[0] != 'zone-reset':
                stars = self.sensor_stars(state, ns)
                if stars:
                    ns = ns._replace(stars=ns.stars | stars)
            yield mv, self.settle(ns)
        # --zone without the time room: a player who stepped out into it at night can walk out of one of its day doors
        # and come back in = Day. Zone H proves that walk (contract §5.5 ②: at night every H platform reaches
        # Socket_H1_S); without this move every early exit through a night door is an artefact dead state (zone D: 228).
        L = self.L
        if (L.scope_rooms is not None and self.time_room not in L.scope_rooms and state.room == self.time_room
                and state.time == 'Night'):
            day_doors = sorted(s for s in L.by_room[self.time_room] if s not in self.night_doors)
            if day_doors:
                yield ('day-via', day_doors[0]), self.settle(state._replace(time='Day'))

    def _moves(self, state):
        L = self.L
        gr, reach = self.reachable(state)
        rid = state.room
        concealed = self.concealed(state)
        partners = L.partners(state)
        in_scope = L.scope_rooms
        # traverse
        for a in L.by_room[rid]:
            b = partners.get(a)
            if not b:
                continue
            if in_scope is not None and L.doors[b].room.rid not in in_scope and a not in L.exit_sockets:
                continue
            if self.can_traverse(state, a, b, reach, concealed):
                ns = self.arrive(state, b)
                if ns is not None:
                    yield ('traverse', a, b), ns
        # rotate (legacy verb; the player stands on the floor and lands on the floor patch(es) under them)
        room = L.rooms[rid]
        if L.abilities.get('rotate', True) and room.axes:
            yield from self.rotate_moves(state, gr, reach)
        # scale
        if L.abilities.get('scale', False) and rid in self.scale_index:
            yield from self.scale_moves(state, gr, reach)
        # anamorph figures
        yield from self.figure_moves(state, gr, reach, concealed)
        # night stars (trigger boxes)
        yield from self.star_moves(state, gr, reach)
        # mirrors
        yield from self.mirror_moves(state, gr, reach)
        # CONNECT / FOLD / CUT (legacy graph moves; concealed sockets cannot be chosen)
        for mv, ns in L.legacy_moves(state, graph_only=True):
            if mv[0] in ('connect', 'fold') and (mv[1] in concealed or mv[2] in concealed):
                continue
            yield mv, ns
        # boxes
        yield from self.box_moves(state, gr, reach, partners, concealed)
        if L.zone_reset and (in_scope is None or rid in in_scope):
            zone = L.zone_of_room[rid]
            reset = L.zone_reset_state(state, zone)
            if reset != state:
                yield ('zone-reset', zone), reset

    def can_traverse(self, state, a, b, reach, concealed):
        if not self.link_open(state, a, b, concealed) or not self.pass_rule_ok(a, b, 'player'):
            return False
        if not (self.player_fits(state, a) and self.player_fits(state, b)):
            return False
        if not any(p in reach for p in self.attachments(state, a)):
            return False
        return self.exit_clear(state, b, concealed=concealed)

    def rotate_moves(self, state, gr, reach):
        L = self.L
        rid = state.room
        i = L.room_index[rid]
        from pose24 import turn
        P = gr[0] if gr else None
        floors = [p for p in reach if p < len(P.names) and P.low[p] <= STEP] if P else []
        if P is not None and not floors:
            return
        for axis in L.rooms[rid].axes:
            for direction in (1, -1):
                poses = list(state.poses)
                poses[i] = turn(poses[i], axis, direction)
                ns0 = L.enter(state._replace(poses=tuple(poses)))
                tag = axis + ('+' if direction == 1 else '-')
                if P is None:
                    yield ('rotate', rid, tag), ns0
                    continue
                Q = self.patches(rid, poses[i])
                landed = set()
                for p in floors:
                    for node in P.patch_nodes[p]:
                        c, h = P.nodes[node][0], P.nodes[node][1]
                        if h > STEP:
                            continue
                        for j in Q.by_cell.get(c, ()):
                            if Q.nodes[j][1] <= STEP:
                                landed.add(Q.node_patch[j])
                names = set()
                for q in sorted(landed):
                    ns = self.with_anchor(ns0, rid, q)
                    if ns.anchor not in names:
                        names.add(ns.anchor)
                        yield ('rotate', rid, tag, ns.anchor), ns

    def scale_moves(self, state, gr, reach):
        rid = state.room
        room = self.L.rooms[rid]
        cur = state.scales[self.scale_index[rid]]
        P, succ, names, _ = gr
        for level in self.scale_levels[rid]:
            if level == cur:
                continue
            f = G.factor(level)
            st = state._replace(scales=tuple(level if r == rid else s for r, s in zip(self.scale_rooms, state.scales)))
            if not self.boxes_fit(st, rid, f):
                continue
            seen = set()
            for p in sorted(reach):
                if not self.can_stand(P, names, p, state, rid, f):
                    continue
                g2 = self.graph(st, rid)
                if p >= len(g2[2]) or g2[2][p] != names[p]:
                    continue
                ns = self.with_anchor(st, rid, p)
                if ns.anchor in seen:
                    continue
                seen.add(ns.anchor)
                yield ('scale', rid, level, ns.anchor), ns

    def can_stand(self, P, names, p, state, rid, f):
        if p < len(P.names):
            return any(P.nodes[i][2] * f >= PLAYER_HEIGHT - HEADROOM_TOL for i in P.patch_nodes[p])
        bid = names[p][len('box:'):]
        spot = state.boxes[self.L.box_ids.index(bid)]
        c = v3(self.L.spots[bid][spot]['center'])
        size = self.L.objects[bid].get('size', 1)
        room = self.L.rooms[rid]
        top = (c[1] - size / 2) * f + size
        return room.size[1] * f - top >= PLAYER_HEIGHT - HEADROOM_TOL

    def boxes_fit(self, state, rid, f):
        """§1.1.3 BoxBlocked: every box of the room at the target size stays inside the room and clear of fixtures."""
        room = self.L.rooms[rid]
        P = self.patches(rid, 0)
        boxes = self.box_spots_in(state, rid)
        fixtures = [(lo - room.pos, hi - room.pos) for k, n, lo, hi, s in room.boxes(0) if n.startswith('Fixture_')]
        placed = []
        for bid, spot, c, size in boxes:
            half = size / (2 * f)                       # in authored units
            lo = np.array([c[0] - half, c[1] - size / 2, c[2] - half])
            hi = np.array([c[0] + half, c[1] - size / 2 + size / f, c[2] + half])
            s = room.size
            if lo[0] < -s[0] / 2 - 1e-6 or hi[0] > s[0] / 2 + 1e-6 or lo[2] < -s[2] / 2 - 1e-6 or hi[2] > s[2] / 2 + 1e-6 \
                    or hi[1] > s[1] + 1e-6:
                return False
            for flo, fhi in fixtures + placed:
                if np.all(lo < fhi - 0.015) and np.all(hi > flo + 0.015):
                    return False
            placed.append((lo, hi))
        return True

    def stand_node(self, state, fid, gr):
        """Patch the figure's eye is seen from (room-local), or None."""
        f = self.figures[fid]
        rid = state.room
        room = self.L.rooms[rid]
        P = gr[0]
        eye = v3(f['eye']) - room.pos
        tol = f.get('posTolerance', 0.35)
        return P.node_at(eye[0], eye[2], eye[1] - EYE, tol, radius=tol)

    def figure_moves(self, state, gr, reach, concealed):
        L = self.L
        rid = state.room
        if gr is None:
            return
        for fid in sorted(self.figures):
            f = self.figures[fid]
            if fid in state.revealed:
                continue
            if not C.figure_present(f, getattr(state, 'time', 'Day')):
                continue      # §4.1: a night figure is shown and judged only at night
            need = (f.get('requires') or {}).get('nightStars') or ()
            if need and not set(need) <= state.stars:
                continue      # §4.1: until every required star is lit the figure shows only some of its pieces
            if self._room_containing(v3(f['eye'])) != rid:
                continue
            pose = f.get('pose') or {}
            if pose.get('roomId') and self.pose(state, pose['roomId']) != int(pose.get('pose', 0)):
                continue
            stand = self.stand_node(state, fid, gr)
            if stand is None or stand not in reach:
                continue
            timed = bool(f.get('timed'))
            if not self._is_bridge(fid):
                sid = f['socket']
                if not timed:
                    ns = state._replace(revealed=state.revealed | {fid}, discovered=state.discovered | {sid})
                    yield ('reveal', fid), self.with_anchor(ns, rid, stand)
                    continue
                # timed door: only an immediately following crossing from the standpoint is modelled
                b = L.partners(state).get(sid)
                if L.doors[sid].room.rid != rid or not b:
                    self.note(f'timed door figure {fid}: only a crossing of its own room\'s socket right after it is modelled')
                    continue
                st = self.with_anchor(state, rid, stand)
                _, r2 = self.reachable(st)
                c2 = concealed - {sid}
                eye = v3(f['eye'])
                dist = float(np.linalg.norm((eye - L.frame(state, sid)['center'])[[0, 2]]))
                if dist > WALK_SPEED * TIMED_LINGER:
                    self.note(f'timed door figure {fid}: door {dist:.1f} m from the eye, beyond the {WALK_SPEED * TIMED_LINGER:.0f} m run budget')
                    continue
                if self.can_traverse(st, sid, b, r2, c2):
                    ns = self.arrive(st._replace(discovered=st.discovered | {sid}), b)
                    if ns is not None:
                        yield ('reveal-pass', fid, sid, b), ns
                continue
            ends = self.bridge_ends(rid, self.pose(state, rid), fid)
            if not ends:
                continue
            if not timed:
                ns = state._replace(revealed=state.revealed | {fid})
                yield ('reveal', fid), self.with_anchor(ns, rid, stand)
                continue
            # timed bridge: one crossing right after it becomes real, within the linger run budget
            P = gr[0]
            room = L.rooms[rid]
            eye = v3(f['eye']) - room.pos
            pts = {ends[0]: v3(f['from']) - room.pos, ends[1]: v3(f['to']) - room.pos}
            st = self.with_anchor(state, rid, stand)
            _, r2 = self.reachable(st)
            for near, far in (ends, ends[::-1]):
                if near not in r2:
                    continue
                run = float(np.linalg.norm((pts[near] - eye)[[0, 2]]) + np.linalg.norm((pts[far] - pts[near])[[0, 2]]))
                if run > WALK_SPEED * TIMED_LINGER + 1e-6:
                    self.note(f'timed bridge {fid}: {run:.1f} m run exceeds the {WALK_SPEED * TIMED_LINGER:.0f} m linger budget')
                    continue
                yield ('reveal-cross', fid, P.names[far]), self.with_anchor(state, rid, far)

    def crank_nodes(self, state, gr, crank_pos):
        P = gr[0]
        room = self.L.rooms[state.room]
        q = crank_pos - room.pos
        out = set()
        for c in P.cells_near(q[0], q[2], CRANK_REACH):
            for i in P.by_cell.get(c, ()):
                h = P.nodes[i][1]
                if h - 0.6 <= q[1] <= h + 1.2:
                    out.add(P.node_patch[i])
        return out

    def mirror_moves(self, state, gr, reach):
        if gr is None:
            return
        for mid, kid, pos in self.cranks.get(state.room, ()):
            nodes = sorted(self.crank_nodes(state, gr, pos) & set(reach))
            if not nodes:
                continue
            i = self.mirror_index[mid]
            step = state.mirrors[i]
            # §3.1.4 "refused while standing on the bridge": anchors are platforms, never bridge cells.
            for new in range(self.mirror_count(mid)):
                if new == step or new in self.dominated_windows(mid):
                    continue
                st = state._replace(mirrors=tuple(new if k == i else s for k, s in enumerate(state.mirrors)))
                yield (('mirror', mid, self.yaw_of(mid, step), self.yaw_of(mid, new), kid),
                       self.with_anchor(st, state.room, nodes[0]))

    def box_moves(self, state, gr, reach, partners, concealed):
        L = self.L
        rid = state.room
        for i, (bid, old) in enumerate(zip(L.box_ids, state.boxes)):
            data = L.spots[bid][old]
            if data['room'] != rid or i in L.frozen_boxes:
                continue
            size = L.objects[bid].get('size', 1)
            c = v3(data['center'])
            if gr is not None:
                P = gr[0]
                base = P.node_at(c[0], c[2], c[1] - size / 2, 0.05)
                if base is None or base not in reach:
                    continue
            else:
                base = 0
            for new, nd in sorted(L.spots[bid].items()):
                if new == old:
                    continue
                placements = list(state.boxes)
                placements[i] = new
                if nd['room'] == rid:
                    if gr is not None:
                        c2 = v3(nd['center'])
                        tgt = P.node_at(c2[0], c2[2], c2[1] - size / 2, 0.05)
                        if tgt is None or not self.box_path(P, base, tgt, self.factor(state, rid)):
                            continue
                    ns = state._replace(boxes=tuple(placements))
                    yield ('box', bid, old, new), (self.with_anchor(ns, rid, base) if gr is not None else ns)
            if not L.raw.get('objectTraversal'):
                continue
            # box alone through a door (the player stays): spots of the target room declaring `via` that door, else any
            # spot on the patch the box lands on
            for a in L.by_room[rid]:
                b = partners.get(a)
                if not b:
                    continue
                trid = L.doors[b].room.rid
                if L.scope_rooms is not None and trid not in L.scope_rooms and a not in L.exit_sockets:
                    continue
                if not (self.link_open(state, a, b, concealed) and self.pass_rule_ok(a, b, 'object', size)
                        and self.object_fits(state, a, size) and self.object_fits(state, b, size)):
                    continue
                if gr is not None and base not in self.box_door_patches(state, a):
                    continue
                if not self.exit_clear(state, b, moving_box=bid, concealed=concealed):
                    continue
                targets = [(s, d) for s, d in sorted(L.spots[bid].items()) if d['room'] == trid and b in (d.get('via') or ())]
                if not targets:
                    land = self.attachments(state._replace(room=trid), b, arrival=True)
                    if not land or not self.modelled(trid):
                        continue
                    Q = self.patches(trid, self.pose(state, trid))
                    targets = [(s, d) for s, d in sorted(L.spots[bid].items()) if d['room'] == trid
                               and Q.node_at(v3(d['center'])[0], v3(d['center'])[2], v3(d['center'])[1] - size / 2, 0.05) == land[0]]
                    if targets:
                        self.note(f'{bid}: arrival spot through {b} chosen by patch (declare "via": ["{b}"] to pin it)')
                for new, nd in targets:
                    placements = list(state.boxes)
                    placements[i] = new
                    ns = state._replace(boxes=tuple(placements))
                    yield ('box-via', bid, a, b), (self.with_anchor(ns, rid, base) if gr is not None else ns)

    def box_door_patches(self, state, sid):
        """Patches a box can be pushed through door sid from: a wall door whose sill is level with the patch (cells within
        DOOR_APPROACH of its inner face, across its width), or the patch over a floor hatch. No player headroom needed."""
        rid = self.L.doors[sid].room.rid
        if not self.modelled(rid):
            return {0}
        f = self.factor(state, rid)
        P = self.patches(rid, self.pose(state, rid))
        fr = self.door_geometry(state, sid)
        cls = self.door_class(fr)
        out = set()
        if cls == 'CeilingHatch':
            return out
        if cls == 'FloorHatch':
            return set(self.attachments(state, sid))
        vert = self.vertical_extent(fr)
        sill = fr['center'][1] - vert / 2
        inner = fr['center'] - fr['normal'] * fr['thickness'] / 2
        n = np.array([fr['normal'][0], 0, fr['normal'][2]])
        right = np.cross(n, (0, 1, 0))
        across = fr['w'] + fr['h'] - vert
        for c, idxs in P.by_cell.items():
            q = np.array([P.X[c] * f, 0, P.Z[c] * f])
            dep = float(np.dot(inner - q, n))
            lat = abs(float(np.dot(q - inner, right)))
            if -1e-6 <= dep <= DOOR_APPROACH + CELL and lat <= across / 2:
                for k in idxs:
                    if abs(P.nodes[k][1] * f - sill) <= 0.05:
                        out.add(P.node_patch[k])
        return out

    @staticmethod
    def box_path(P, a, b, f):
        """A box slides on its patch and drops off edges (never climbs)."""
        seen, q = {a}, deque([a])
        while q:
            x = q.popleft()
            if x == b:
                return True
            for (u, v), dh in P.rise.items():
                if u == x and v not in seen and dh * f <= 0.05:
                    seen.add(v)
                    q.append(v)
        return False

    # ------------------------------------------------------------------ zones

    def zone_reset(self, state, zone):
        """After the legacy zone reset: the zone's scales, figures and mirrors return to their initial values and the
        player stands at the zone's first checkpoint spawn."""
        L = self.L
        rooms = set(L.zone_rooms[zone])
        scales = tuple(self.scale_initial[r] if r in rooms else s for r, s in zip(self.scale_rooms, state.scales))
        revealed = frozenset(fid for fid in state.revealed if self.figure_room[fid] not in rooms)
        mirrors = tuple(self.mirror_initial(m) if self.mirror_raw[m]['roomId'] in rooms else s
                        for m, s in zip(self.mirrors, state.mirrors))
        st = state._replace(scales=scales, revealed=revealed, mirrors=mirrors)
        st = st._replace(discovered=st.discovered - self.concealed(st))
        return self.at_checkpoint(st, L.zone_checkpoints[zone][0])


FORBID_VERBS = ('scale', 'reveal', 'mirror', 'star')


def parse_forbid(parts, level):
    """--forbid scale | scale:ROOM | scale:ROOM:LEVEL | reveal | reveal:FIGURE | mirror | mirror:ID."""
    from solve import short
    verb = parts[0].lower()
    if verb == 'scale':
        if len(parts) > 3:
            raise ValueError('Use scale, scale:ROOM or scale:ROOM:LEVEL')
        room = level_ = None
        if len(parts) >= 2:
            matches = [r for r in level.rooms if short(r) == short(parts[1])]
            if len(matches) != 1:
                raise ValueError(f'Unknown room: {parts[1]}')
            room = matches[0]
            if not level.ch5 or room not in level.ch5.scale_index:
                raise ValueError(f'{room} does not scale')
        if len(parts) == 3:
            level_ = G.parse_level(parts[2])
            if level_ is None:
                raise ValueError(f'Unknown scale level: {parts[2]} (Half | One | Double)')
        return lambda mv: mv[0] == 'scale' and (room is None or mv[1] == room) and (level_ is None or mv[2] == level_)
    if verb == 'reveal':
        if len(parts) > 2:
            raise ValueError('Use reveal or reveal:FIGURE')
        fid = parts[1] if len(parts) == 2 else None
        if fid is not None and (not level.ch5 or fid not in level.ch5.figures):
            raise ValueError(f'Unknown figure: {fid}')
        return lambda mv: mv[0] in ('reveal', 'reveal-pass', 'reveal-cross') and (fid is None or mv[1] == fid)
    if verb == 'mirror':
        if len(parts) > 2:
            raise ValueError('Use mirror or mirror:ID')
        mid = parts[1] if len(parts) == 2 else None
        if mid is not None and (not level.ch5 or mid not in level.ch5.mirror_index):
            raise ValueError(f'Unknown mirror: {mid}')
        return lambda mv: mv[0] == 'mirror' and (mid is None or mv[1] == mid)
    if verb == 'star':
        if len(parts) > 2:
            raise ValueError('Use star or star:ID')
        sid = parts[1] if len(parts) == 2 else None
        if sid is not None and (not level.ch5 or sid not in level.ch5.stars):
            raise ValueError(f'Unknown night star: {sid}')
        return lambda mv: mv[0] == 'star' and (sid is None or mv[1] == sid)
    raise ValueError(f'Unknown forbidden verb: {":".join(parts)}')


def format_move(move, short):
    verb, *args = move
    if verb == 'scale':
        return f'scale {short(args[0])} ->{args[1]} @{args[2]}'
    if verb == 'reveal':
        return f'reveal {args[0]}'
    if verb == 'reveal-pass':
        return f'reveal-pass {args[0]} {short(args[1])}->{short(args[2])}'
    if verb == 'reveal-cross':
        return f'reveal-cross {args[0]} ->{args[1]}'
    if verb == 'mirror':
        if isinstance(args[1], float):
            return f'mirror {args[0]} {args[1]:.2f}->{args[2]:.2f} @{args[3]}'
        return f'mirror {args[0]} {args[1]}->{args[2]} @{args[3]}'
    if verb == 'rotate' and len(args) == 3:
        return f'rotate {short(args[0])} {args[1]} @{args[2]}'
    if verb == 'star':
        return f'star {args[0]}'
    return None


def review_flags(move):
    verb = move[0]
    if verb == 'scale':
        return ['scale: carry / riding, player and box overlap at the target size and the doorway rule: robot review']
    if verb == 'reveal-pass':
        return ['timed door: reveal and cross within the linger (2.5 s): robot review']
    if verb == 'reveal-cross':
        return ['timed bridge: cross within the linger (2.5 s run budget): robot review']
    if verb == 'reveal':
        return ['anamorph: standpoint reached and view held 0.5 s (paint visibility not modelled): robot review']
    if verb == 'mirror':
        return [f'mirror: shadow cells exact on the 0.0625 m grid; walking uses the support model (any shadow within {G.SUPPORT_RADIUS} m of the body centre holds it)']
    return []
