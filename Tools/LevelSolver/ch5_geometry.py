"""Chapter 5 pure geometry, ported line for line from the C# reference (Ch5_Mechanics_Contract.md §1.3 / §3.3).

* ShadowBridgeMath.cs + ShadowGrid.cs: mirror normal, reflection, step light, shadow polygon (projected convex hull of an
  axis-aligned box), Andrew's monotone chain, point-in-convex-polygon (1e-5 slack), the 0.0625 m solid-cell grid (a cell
  is solid when all four corners are shadowed -- rule Shadow -- or none is -- rule Light), union of steps, greedy rectangle
  merge and platform reachability for a body of a given radius.
* RoomScaleMath.cs: factors, opening size match (5 cm), carry about the floor centre.

C# works in float32, this port in float64. The shared fixture (tests/fixtures/shadow_bridge_cases.json) only contains
cases whose grid corners are at least FIXTURE_MARGIN from every shadow edge, so both precisions give the same cells.
Unity's Rect.Contains is half-open ([min, max)); ShadowGrid.Contains is closed; Mathf.RoundToInt rounds half to even
(Python's round does too).
"""
import math
from collections import deque

import numpy as np

CELL_SIZE = 0.0625              # ShadowBridgeMath.CellSize
PLAYER_RADIUS = 0.35            # ShadowBridgeRuntimeTests.PlayerRadius / physical_model.RADIUS
# Support model (user, 2026-11-24: "a visible shadow can be stepped on", the runtime does not filter thin strips): the
# motor's capsule (cast radius 0.35 - skin / 2 = 0.34) rests on any floor edge under its bottom sphere, so a body centre
# is held up wherever a walkable cell lies within SUPPORT_RADIUS of it: strips of any width carry the player, and lit
# gaps narrower than ~2 x SUPPORT_RADIUS are stepped across. Checked against the motor by ThinShadowStripPlayTests.
SUPPORT_RADIUS = 0.34
# Gap jumps on a shadow surface (support model only): two held-up regions whose centres come within JUMP_GAP of each
# other across open chasm are one region (ch5_model.GAP_LEVEL, the lower bound the patch model accepts for level jumps;
# the motor clears about 3.8 m flat). ThinShadowStripPlayTests: a 0.8 m lit gap is walked across.
JUMP_GAP = 2.0
SIZE_TOLERANCE = 0.05           # RoomScaleMath.SizeTolerance
FACTORS = {'Half': 0.5, 'One': 1.0, 'Double': 2.0}
LEVEL_ORDER = ('Half', 'One', 'Double')


# ---------------------------------------------------------------- RoomScaleMath

def parse_level(name):
    """RoomScaleMath.TryParse: case-insensitive enum name, or None."""
    if not isinstance(name, str) or not name:
        return None
    for level in LEVEL_ORDER:
        if name.lower() == level.lower():
            return level
    return None


def factor(level):
    return FACTORS.get(level, 1.0)


def sizes_match(a, b):
    return abs(a - b) <= SIZE_TOLERANCE


def openings_match(a, b):
    """§1.1.5 size lock: two world openings (width, height) match when both dimensions match."""
    return sizes_match(a[0], b[0]) and sizes_match(a[1], b[1])


def carry(pivot, point, ratio):
    pivot = np.asarray(pivot, float)
    return pivot + (np.asarray(point, float) - pivot) * ratio


def scale_bounds(lo, hi, pivot, f):
    return carry(pivot, lo, f), carry(pivot, hi, f)


# ---------------------------------------------------------------- ShadowBridgeMath

def mirror_normal(tilt_degrees, yaw_degrees):
    t, y = math.radians(tilt_degrees), math.radians(yaw_degrees)
    return np.array([math.cos(t) * math.sin(y), math.sin(t), math.cos(t) * math.cos(y)])


def _normalized(v):
    v = np.asarray(v, float)
    n = float(np.linalg.norm(v))
    return v / n if n > 1e-12 else np.zeros(3)


def reflect(incoming, normal):
    d, n = _normalized(incoming), _normalized(normal)
    return _normalized(d - 2.0 * float(np.dot(d, n)) * n)


def step_light(sun, tilt_degrees, yaw_degrees):
    return reflect(sun, mirror_normal(tilt_degrees, yaw_degrees))


def _cross(o, a, b):
    return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])


def convex_hull(points):
    pts = sorted((float(p[0]), float(p[1])) for p in points)
    if len(pts) < 3:
        return pts
    hull = [None] * (len(pts) * 2)
    k = 0
    for p in pts:
        while k >= 2 and _cross(hull[k - 2], hull[k - 1], p) <= 0.0:
            k -= 1
        hull[k] = p
        k += 1
    t = k + 1
    for i in range(len(pts) - 2, -1, -1):
        p = pts[i]
        while k >= t and _cross(hull[k - 2], hull[k - 1], p) <= 0.0:
            k -= 1
        hull[k] = p
        k += 1
    return hull[:k - 1]


def shadow_polygon(center, half, bottom, top, light, plane_y):
    """Shadow of an axis-aligned box (centre / half extents in x, z) on y = plane_y under directional light."""
    if light[1] >= -1e-4:
        raise ValueError('Light must travel downward.')
    lo = max(bottom, plane_y)
    if top <= lo:
        return []
    points = []
    for y in (lo, top):
        for sx in (-half[0], half[0]):
            for sz in (-half[1], half[1]):
                k = (plane_y - y) / light[1]
                points.append((center[0] + sx + light[0] * k, center[1] + sz + light[2] * k))
    return convex_hull(points)


def box_shadow(center3, size3, light, plane_y):
    """ShadowSurfaceModel.ShadowOf: an axis-aligned box given by world centre and size."""
    c, s = np.asarray(center3, float), np.asarray(size3, float)
    return shadow_polygon((c[0], c[2]), (s[0] / 2, s[2] / 2), c[1] - s[1] / 2, c[1] + s[1] / 2, light, plane_y)


def inside(poly, p):
    if len(poly) < 3:
        return False
    n = len(poly)
    for i in range(n):
        if _cross(poly[i], poly[(i + 1) % n], p) < -1e-5:
            return False
    return True


def _inside_many(poly, xs, ys):
    """Vectorised `inside` over arrays of points (same expression and slack)."""
    ok = np.ones(xs.shape, bool)
    if len(poly) < 3:
        return np.zeros(xs.shape, bool)
    n = len(poly)
    for i in range(n):
        o, a = poly[i], poly[(i + 1) % n]
        ok &= ((a[0] - o[0]) * (ys - o[1]) - (a[1] - o[1]) * (xs - o[0])) >= -1e-5
    return ok


def edge_margin(poly, p):
    """Smallest |distance| from p to the polygon's edge lines (fixture generation: ambiguity guard)."""
    if len(poly) < 3:
        return float('inf')
    best = float('inf')
    n = len(poly)
    for i in range(n):
        o, a = np.array(poly[i]), np.array(poly[(i + 1) % n])
        e = a - o
        length = float(np.linalg.norm(e))
        if length < 1e-12:
            continue
        # distance to the segment, not the infinite line (only the boundary matters)
        t = min(1.0, max(0.0, float(np.dot(np.array(p) - o, e)) / (length * length)))
        best = min(best, float(np.linalg.norm(np.array(p) - (o + t * e))))
    return best


class Rect:
    """UnityEngine.Rect subset: x, y, width, height; Contains is half-open."""
    __slots__ = ('x', 'y', 'w', 'h')

    def __init__(self, x, y, w, h):
        self.x, self.y, self.w, self.h = float(x), float(y), float(w), float(h)

    @staticmethod
    def min_max(x0, y0, x1, y1):
        return Rect(x0, y0, x1 - x0, y1 - y0)

    @property
    def x_max(self):
        return self.x + self.w

    @property
    def y_max(self):
        return self.y + self.h

    def contains(self, p):
        return self.x <= p[0] < self.x_max and self.y <= p[1] < self.y_max

    def __repr__(self):
        return f'Rect({self.x}, {self.y}, {self.w}, {self.h})'


class ShadowGrid:
    """ShadowGrid.cs: cells over (x, z); platforms are named rects that are always walkable (the rest is chasm)."""

    def __init__(self, x0, z0, x1, z1, cell=CELL_SIZE, platforms=None):
        self.x0, self.z0, self.cell = float(x0), float(z0), float(cell)
        self.nx = int(round((x1 - x0) / cell))
        self.nz = int(round((z1 - z0) / cell))
        self.platforms = list(platforms or [])
        cx = self.x0 + (np.arange(self.nx) + 0.5) * self.cell
        cz = self.z0 + (np.arange(self.nz) + 0.5) * self.cell
        X, Z = np.meshgrid(cx, cz)               # [j, i]
        self.platform_index = np.full((self.nz, self.nx), -1, int)
        for k in range(len(self.platforms) - 1, -1, -1):   # first match wins, as in PlatformAt
            r = self.platforms[k][1]
            m = (X >= r.x) & (X < r.x_max) & (Z >= r.y) & (Z < r.y_max)
            self.platform_index[m] = k
        self.is_chasm = (self.platform_index < 0).reshape(-1)   # index i + j * nx

    def center_of(self, i, j):
        return (self.x0 + (i + 0.5) * self.cell, self.z0 + (j + 0.5) * self.cell)

    def cell_of(self, p):
        i = min(max(int(math.floor((p[0] - self.x0) / self.cell)), 0), self.nx - 1)
        j = min(max(int(math.floor((p[1] - self.z0) / self.cell)), 0), self.nz - 1)
        return i, j

    def contains(self, p):
        return self.x0 <= p[0] <= self.x0 + self.nx * self.cell and self.z0 <= p[1] <= self.z0 + self.nz * self.cell

    def platform_at(self, p):
        for pid, r in self.platforms:
            if r.contains(p):
                return pid
        return None


def corner_shadow(grid, shadows):
    """(nz + 1, nx + 1) booleans: grid corner inside any shadow polygon."""
    cx = grid.x0 + np.arange(grid.nx + 1) * grid.cell
    cz = grid.z0 + np.arange(grid.nz + 1) * grid.cell
    X, Z = np.meshgrid(cx, cz)
    corner = np.zeros(X.shape, bool)
    for poly in shadows:
        if len(poly) < 3:
            continue
        corner |= _inside_many(poly, X, Z)
    return corner


def solid_cells(grid, shadows, light_is_solid):
    """ShadowBridgeMath.SolidCells (== ShadowMask.SolidCells); flat bool array, index i + j * nx."""
    c = corner_shadow(grid, shadows)
    a, b, cc, d = c[:-1, :-1], c[:-1, 1:], c[1:, :-1], c[1:, 1:]
    solid = ~(a | b | cc | d) if light_is_solid else (a & b & cc & d)
    return solid.reshape(-1) & grid.is_chasm


def union_cells(steps):
    if not steps:
        raise ValueError('At least one step is needed.')
    out = np.zeros(len(steps[0]), bool)
    for s in steps:
        if len(s) != len(out):
            raise ValueError('Steps of different grids.')
        out |= np.asarray(s, bool)
    return out


def any_lit_cell(grid, shadows):
    return bool(solid_cells(grid, shadows, True).any())


def merge_rects(cells, nx, nz):
    """Greedy merge (x, z, width, depth in cells), same scan order as the C#."""
    cells = np.asarray(cells, bool)
    used = np.zeros(len(cells), bool)
    rects = []
    for j in range(nz):
        for i in range(nx):
            k = i + j * nx
            if not cells[k] or used[k]:
                continue
            w = 1
            while i + w < nx and cells[i + w + j * nx] and not used[i + w + j * nx]:
                w += 1
            h = 1
            while j + h < nz:
                row = slice(i + (j + h) * nx, i + w + (j + h) * nx)
                if not (cells[row].all() and not used[row].any()):
                    break
                h += 1
            for b in range(h):
                used[i + (j + b) * nx: i + w + (j + b) * nx] = True
            rects.append((i, j, w, h))
    return rects


def _fits(grid, solid, radius):
    walk = (~grid.is_chasm | np.asarray(solid, bool)).reshape(grid.nz, grid.nx)
    r = int(math.ceil(radius / grid.cell))
    pad = np.zeros((grid.nz + 2 * r, grid.nx + 2 * r), bool)
    pad[r:r + grid.nz, r:r + grid.nx] = walk
    fits = np.ones_like(walk)
    lim = radius * radius + 1e-6
    for b in range(-r, r + 1):
        for a in range(-r, r + 1):
            if (a * a + b * b) * grid.cell * grid.cell <= lim:
                fits &= pad[r + b:r + b + grid.nz, r + a:r + a + grid.nx]
    return fits


def _support_disc(cell, radius):
    """Structuring element: neighbour cells whose rectangle is within `radius` of a cell centre."""
    r = int(math.ceil(radius / cell)) + 1
    disc = np.zeros((2 * r + 1, 2 * r + 1), bool)
    lim = radius * radius + 1e-9
    for b in range(-r, r + 1):
        for a in range(-r, r + 1):
            dx = max(abs(a) - 0.5, 0.0) * cell       # centre -> nearest point of the neighbour cell
            dz = max(abs(b) - 0.5, 0.0) * cell
            disc[b + r, a + r] = dx * dx + dz * dz <= lim
    return disc


def _body_room(grid):
    """Centres with room for the body: at least PLAYER_RADIUS from the grid's edge (the room walls) and from every
    blocking fixture (grid.blockers: rects of piers / posts standing above the surface). Cached on the grid."""
    room = getattr(grid, '_body_room', None)
    if room is None:
        cx = grid.x0 + (np.arange(grid.nx) + 0.5) * grid.cell
        cz = grid.z0 + (np.arange(grid.nz) + 0.5) * grid.cell
        X, Z = np.meshgrid(cx, cz)
        rr = PLAYER_RADIUS - 1e-6
        room = (X >= grid.x0 + rr) & (X <= grid.x0 + grid.nx * grid.cell - rr)
        room &= (Z >= grid.z0 + rr) & (Z <= grid.z0 + grid.nz * grid.cell - rr)
        for rect in getattr(grid, 'blockers', ()) or ():
            dx = np.maximum(np.maximum(rect.x - X, X - rect.x_max), 0.0)
            dz = np.maximum(np.maximum(rect.y - Z, Z - rect.y_max), 0.0)
            room &= dx * dx + dz * dz >= rr * rr
        grid._body_room = room
    return room


def _supported(grid, solid, radius):
    """Centres held up by a walkable cell (platform or solid) whose rectangle is within `radius` of them, with room
    for the body (_body_room)."""
    walk = (~grid.is_chasm | np.asarray(solid, bool)).reshape(grid.nz, grid.nx)
    disc = _support_disc(grid.cell, radius)
    try:
        from scipy import ndimage
        out = ndimage.binary_dilation(walk, structure=disc)
    except ImportError:                      # pragma: no cover
        r = disc.shape[0] // 2
        pad = np.zeros((grid.nz + 2 * r, grid.nx + 2 * r), bool)
        pad[r:r + grid.nz, r:r + grid.nx] = walk
        out = np.zeros_like(walk)
        for b in range(-r, r + 1):
            for a in range(-r, r + 1):
                if disc[b + r, a + r]:
                    out |= pad[r + b:r + b + grid.nz, r + a:r + a + grid.nx]
    return out & _body_room(grid)


def _jump_join(grid, held, gap):
    """`held` grown by gap / 2 through the body's room (open chasm, not walls or blockers): two held regions whose
    centres are within `gap` of each other touch. Octagonal growth (alternating 4- / 8-neighbour steps), a lower bound
    on the Euclidean reach like the patch model's level jumps."""
    from scipy import ndimage
    room = _body_room(grid)
    cross = ndimage.generate_binary_structure(2, 1)
    square = ndimage.generate_binary_structure(2, 2)
    out = held.copy()
    for k in range(int(round(gap / 2 / grid.cell))):
        out = ndimage.binary_dilation(out, structure=square if k % 2 else cross) & (room | held)
    return out


def _label(fits):
    try:
        from scipy import ndimage
        labels, _ = ndimage.label(fits)      # 4-connectivity by default, as the C# flood fill
        return labels
    except ImportError:                      # pragma: no cover - plain BFS fallback
        nz, nx = fits.shape
        labels = np.zeros(fits.shape, int)
        n = 0
        for j0 in range(nz):
            for i0 in range(nx):
                if not fits[j0, i0] or labels[j0, i0]:
                    continue
                n += 1
                labels[j0, i0] = n
                q = deque([(j0, i0)])
                while q:
                    j, i = q.popleft()
                    for dj, di in ((0, 1), (0, -1), (1, 0), (-1, 0)):
                        jj, ii = j + dj, i + di
                        if 0 <= jj < nz and 0 <= ii < nx and fits[jj, ii] and not labels[jj, ii]:
                            labels[jj, ii] = n
                            q.append((jj, ii))
        return labels


class Reach:
    """ShadowBridgeMath.ReachablePlatforms for many start points over one solid-cell configuration."""

    def __init__(self, grid, solid, radius=PLAYER_RADIUS, support=None, jump=True):
        """support=None: the body model (a disc of `radius` entirely on walkable cells, the C# ShadowBridgeMath rule);
        support=r: the support model (any walkable cell within r of the centre, see SUPPORT_RADIUS)."""
        self.grid = grid
        if support is None:
            self.labels = _label(_fits(grid, solid, radius))
        else:
            held = _supported(grid, solid, support)
            self.labels = _label(_jump_join(grid, held, JUMP_GAP)) * held if jump else _label(held)
        self._platforms = {}

    def platform_labels(self):
        """{platform id: labels of the walkable regions its cells belong to} (a platform split by a post or a wall's
        clearance is still one top: the player walks round)."""
        out = {}
        for k, (pid, _) in enumerate(self.grid.platforms):
            labs = set(np.unique(self.labels[self.grid.platform_index == k]).tolist()) - {0}
            out.setdefault(pid, set()).update(labs)
        return out

    def connected(self, a, b):
        """True when body centres a and b (x, z) are in one walkable region."""
        ia, ja = self.grid.cell_of(a)
        ib, jb = self.grid.cell_of(b)
        la, lb = int(self.labels[ja, ia]), int(self.labels[jb, ib])
        return la != 0 and la == lb

    def platforms(self, start):
        i, j = self.grid.cell_of(start)
        lab = int(self.labels[j, i])
        if lab == 0:
            return set()
        if lab not in self._platforms:
            idx = np.unique(self.grid.platform_index[self.labels == lab])
            self._platforms[lab] = {self.grid.platforms[k][0] for k in idx if k >= 0}
        return set(self._platforms[lab])


def reachable_platforms(grid, solid, start, radius=PLAYER_RADIUS):
    return Reach(grid, solid, radius).platforms(start)


def map_cells(src, src_cells, dst):
    """Solid cells of grid `src` seen on grid `dst` (ShadowBridgeRuntimeTests.Reach: a dst cell takes the value of the src
    cell its centre falls in when src.Contains(centre), else False). Used to walk a surface's `area` together with the
    platforms of the whole room footprint."""
    cx = dst.x0 + (np.arange(dst.nx) + 0.5) * dst.cell
    cz = dst.z0 + (np.arange(dst.nz) + 0.5) * dst.cell
    X, Z = np.meshgrid(cx, cz)
    X, Z = X.reshape(-1), Z.reshape(-1)
    inside_ = (X >= src.x0) & (X <= src.x0 + src.nx * src.cell) & (Z >= src.z0) & (Z <= src.z0 + src.nz * src.cell)
    ii = np.clip(np.floor((X - src.x0) / src.cell).astype(int), 0, src.nx - 1)
    jj = np.clip(np.floor((Z - src.z0) / src.cell).astype(int), 0, src.nz - 1)
    out = np.zeros(dst.nx * dst.nz, bool)
    out[inside_] = np.asarray(src_cells, bool)[(ii + jj * src.nx)[inside_]]
    return out


def edge_margin_many(poly, X, Z):
    """Vectorised edge_margin over arrays of points (fixture generation)."""
    X, Z = np.asarray(X, float), np.asarray(Z, float)
    best = np.full(X.shape, np.inf)
    n = len(poly)
    if n < 3:
        return best
    for i in range(n):
        ox, oz = poly[i]
        ax, az = poly[(i + 1) % n]
        ex, ez = ax - ox, az - oz
        ll = ex * ex + ez * ez
        if ll < 1e-24:
            continue
        t = np.clip(((X - ox) * ex + (Z - oz) * ez) / ll, 0.0, 1.0)
        best = np.minimum(best, np.hypot(X - (ox + t * ex), Z - (oz + t * ez)))
    return best
