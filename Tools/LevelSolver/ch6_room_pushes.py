"""Exhaustive box pushes in one room (Ch6 sandbox, lead 2026-11-28): can a box that enters the room through one door be
left anywhere it cannot be brought back out of that door?

Unlike the declared-push solver (ch6_slide / ch2_model sidecars), this enumerates every push the player can make in the
room: all four room axes, any distance (0.05 m steps, plus exactly up to contact), slides on ice, the player stopping a
slide anywhere, the auto-nudge of a player arriving through the door. Room-local 2D (x, z); the room must not rotate and
its gravity must be −Y. Box: a 1 m cube (SYS-11: pushed along room axes, no step-up over more than 0.1 m).

Two player models make the answer sound:
  - reachable states use the LIBERAL player (stands anywhere that is not a room wall, a tall fixture or the box, and
    stops slides anywhere): a superset of what the game can do;
  - recovery uses the CONSERVATIVE player (only on the floor, never on any fixture, reaches the room only through its
    doors' exit boxes, never stops a slide): a subset.
  dead = reachable − recoverable (recovered = the box crosses the door's centre plane while open and armed for it).

CLI: python3 ch6_room_pushes.py <level.json> <roomId> <socketId>
"""
import json
import math
import sys
from collections import deque

GRID = 0.05
BOX = 1.0
HALF = BOX * 0.5
RADIUS = 0.35            # PlayerTuning.radius
PLAYER_CLIMB = 1.0       # liberal: the player jumps onto anything up to 1 m (jump apex 1.1 m, tested in PlayerMovementTests)
BOX_STEP_OVER = 0.1      # MovableBody.MaxStepOver
PUSH_GAP = 0.02          # player surface to box face while pushing
LATERAL = 0.45           # player centre within this of the box face's middle still pushes squarely (PlayerMotor 0.9 dot)
# Conservative: the player's centre within the face span less 0.1 m, so the capsule meets the face itself (a robot test
# pushes a box from 0.35 m off its middle).
LATERAL_SURE = 0.4
REARM = 0.5              # ObjectTraversal.RearmMargin
EXIT_DEPTH = 1.0         # DoorTraversalSolver.ExitBoxDepth
EXIT_SHRINK = 0.05
ARRIVAL_DEPTH = HALF + 0.01   # ObjectTraversal.ExitPosition minimum depth
NUDGE_STEP, NUDGE_MAX = 0.25, 1.5
OPENING = 2.2
EPS = 1e-6

AXES = {'+x': (1.0, 0.0), '-x': (-1.0, 0.0), '+z': (0.0, 1.0), '-z': (0.0, -1.0)}
WALL_NORMAL = {'East': (1.0, 0.0), 'West': (-1.0, 0.0), 'North': (0.0, 1.0), 'South': (0.0, -1.0)}


def _r(v):
    return round(v, 4)


class Room:
    def __init__(self, level, room_id, socket_id):
        rooms = {r['roomId']: r for r in level['rooms']}
        room = rooms[room_id]
        if room.get('rotation', {}).get('allowedAxes'):
            raise ValueError(f'{room_id}: rotatable rooms are not supported')
        g = room.get('gravity')
        if g and (abs(g.get('x', 0)) > 1e-6 or abs(g.get('z', 0)) > 1e-6 or g.get('y', -1) >= 0):
            raise ValueError(f'{room_id}: gravity must be -Y')
        self.id = room_id
        self.hx, self.hz = room['size']['x'] * 0.5, room['size']['z'] * 0.5
        self.t = room.get('wallThickness', 0.25)
        self.fixtures = []   # (x0, x1, z0, z1, top)
        for f in room.get('fixtures') or []:
            if f.get('type', 'Block') != 'Block':
                raise ValueError(f'{room_id}: fixture {f.get("id")} type {f.get("type")} is not supported')
            c, s = f['center'], f['size']
            self.fixtures.append((c['x'] - s['x'] / 2, c['x'] + s['x'] / 2, c['z'] - s['z'] / 2, c['z'] + s['z'] / 2,
                                  c['y'] + s['y'] / 2))
        self.ice = []        # (x0, x1, z0, z1)
        for fl in room.get('iceFloors') or []:
            if (fl.get('face') or 'Floor').lower() != 'floor':
                continue
            c, s = fl['center'], fl['size']
            self.ice.append((c['x'] - s['x'] / 2, c['x'] + s['x'] / 2, c['z'] - s['z'] / 2, c['z'] + s['z'] / 2))
        self.doors = []
        for d in room['doors']:
            if d.get('wall') not in WALL_NORMAL or d.get('elevation', 0):
                continue
            self.doors.append(d)
        door = next((d for d in self.doors if d['socketId'] == socket_id), None)
        if door is None:
            raise ValueError(f'{room_id}: no floor-level wall door {socket_id}')
        self.door = door
        self.n = WALL_NORMAL[door['wall']]
        self.lat = (abs(self.n[1]), abs(self.n[0]))   # along the wall (+x for N/S, +z for E/W)
        self.door_lat = door.get('offset', 0.0)
        self.limit_n = (self.hx if self.n[0] else self.hz)           # interior half along the normal
        self.plane = self.limit_n + self.t * 0.5                    # wall centre plane along n

    # ---- geometry helpers ----
    def along(self, p):
        return p[0] * self.n[0] + p[1] * self.n[1]

    def across(self, p):
        return p[0] * self.lat[0] + p[1] * self.lat[1]

    def box_ok(self, c):
        x, z = c
        if abs(x) > self.hx - HALF + EPS or abs(z) > self.hz - HALF + EPS:
            return False
        for x0, x1, z0, z1, top in self.fixtures:
            if top <= BOX_STEP_OVER:
                continue
            if x + HALF > x0 + EPS and x - HALF < x1 - EPS and z + HALF > z0 + EPS and z - HALF < z1 - EPS:
                return False
        return True

    def fits_door(self, c):
        return abs(self.across(c) - self.door_lat) <= OPENING * 0.5 - HALF + 1e-3

    def on_ice(self, c):
        x, z = c
        return any(x + HALF - x0 > 1e-4 and x1 - (x - HALF) > 1e-4 and z + HALF - z0 > 1e-4 and z1 - (z - HALF) > 1e-4
                   for x0, x1, z0, z1 in self.ice)

    def limit(self, c, d, armed):
        """How far the box can move along axis d from c before contact (inf never), and whether it leaves through the
        door (crossing its centre plane open and armed) at that distance."""
        best = math.inf
        x, z = c
        dx, dz = d
        # room walls (the door's wall opens into the tunnel while the box fits the opening and the door is open for it)
        if dx:
            wall = self.hx - HALF - dx * x
        else:
            wall = self.hz - HALF - dz * z
        door_axis = (dx, dz) == self.n
        if door_axis and armed and self.fits_door(c):
            leave = self.plane - self.along(c)
        else:
            leave = None
        if leave is None:
            best = min(best, wall)
        # reaching into the door's wall (the tunnel): the jambs hold it within the opening sideways
        if self.along(c) > self.limit_n - HALF + 1e-4 and abs(dx * self.lat[0] + dz * self.lat[1]) > 0.5:
            sign = dx * self.lat[0] + dz * self.lat[1]
            best = min(best, max(0.0, OPENING * 0.5 - HALF - sign * (self.across(c) - self.door_lat)))
        for x0, x1, z0, z1, top in self.fixtures:
            if top <= BOX_STEP_OVER:
                continue
            if dx:
                if not (z + HALF > z0 + EPS and z - HALF < z1 - EPS):
                    continue
                gap = (x0 - (x + HALF)) if dx > 0 else ((x - HALF) - x1)
            else:
                if not (x + HALF > x0 + EPS and x - HALF < x1 - EPS):
                    continue
                gap = (z0 - (z + HALF)) if dz > 0 else ((z - HALF) - z1)
            if gap >= -EPS:
                best = min(best, max(0.0, gap))
        if leave is not None and leave <= best + EPS:
            return leave, True
        return max(0.0, best), False

    def ice_distance(self, c, d):
        """IceSlideMath.DistanceOnIce on this room's rects: travel until the footprint leaves the ice (0 = not on ice)."""
        if not self.on_ice(c):
            return 0.0
        s = 0.0
        for _ in range(len(self.ice) + 2):
            at = (c[0] + d[0] * s, c[1] + d[1] * s)
            reach = s
            for x0, x1, z0, z1 in self.ice:
                if not self.on_ice_rect(at, (x0, x1, z0, z1)):
                    continue
                if d[0]:
                    exit_d = (x1 + HALF - at[0]) if d[0] > 0 else (at[0] - (x0 - HALF))
                else:
                    exit_d = (z1 + HALF - at[1]) if d[1] > 0 else (at[1] - (z0 - HALF))
                reach = max(reach, s + exit_d)
            if reach <= s + 1e-4:
                return s
            s = reach - 5e-5
        return s

    @staticmethod
    def on_ice_rect(c, r):
        x0, x1, z0, z1 = r
        return c[0] + HALF - x0 > 1e-4 and x1 - (c[0] - HALF) > 1e-4 and c[1] + HALF - z0 > 1e-4 and z1 - (c[1] - HALF) > 1e-4

    def armed_at(self, c):
        """ObjectTraversal.UpdateArming: re-armed once the box is more than REARM from the opening."""
        dn = self.plane - self.along(c)
        dl = max(0.0, abs(self.across(c) - self.door_lat) - OPENING * 0.5)
        return math.hypot(dn, dl) - HALF > REARM

    # ---- player ----
    def player_ok(self, p, box, conservative):
        x, z = p
        if abs(x) > self.hx - RADIUS + EPS or abs(z) > self.hz - RADIUS + EPS:
            return False
        if box is not None and _circle_rect(p, (box[0] - HALF, box[0] + HALF, box[1] - HALF, box[1] + HALF)):
            return False
        for x0, x1, z0, z1, top in self.fixtures:
            if (conservative or top > PLAYER_CLIMB) and _circle_rect(p, (x0, x1, z0, z1)):
                return False
        return True

    def entries(self):
        """Player arrival points: the middle of each door's exit box (1 m deep inside the door)."""
        out = []
        for d in self.doors:
            n = WALL_NORMAL[d['wall']]
            lim = self.hx if n[0] else self.hz
            depth = lim - EXIT_DEPTH * 0.5
            off = d.get('offset', 0.0)
            out.append((n[0] * depth + abs(n[1]) * off, n[1] * depth + abs(n[0]) * off))
        return out

    def exit_box_hit(self, c):
        """The box overlaps the (shrunk) player exit box of the door."""
        dn = self.limit_n - self.along(c)            # box centre depth from the inner wall surface
        lo, hi = dn - HALF, dn + HALF
        if hi <= EXIT_SHRINK or lo >= EXIT_DEPTH - EXIT_SHRINK:
            return False
        return abs(self.across(c) - self.door_lat) < OPENING * 0.5 - EXIT_SHRINK + HALF


def _circle_rect(p, r):
    x0, x1, z0, z1 = r
    cx = min(max(p[0], x0), x1)
    cz = min(max(p[1], z0), z1)
    return (p[0] - cx) ** 2 + (p[1] - cz) ** 2 < RADIUS * RADIUS - 1e-6


class Pushes:
    def __init__(self, room):
        self.room = room
        self._reach = {}

    def region(self, box, conservative):
        """Player cells (0.05 m grid) reachable from the room's door entries with the box at `box`."""
        key = (box, conservative)
        if key in self._reach:
            return self._reach[key]
        room = self.room
        nx, nz = int(round(room.hx / GRID)), int(round(room.hz / GRID))
        seen = set()
        q = deque()
        for e in room.entries():
            cell = (int(round(e[0] / GRID)), int(round(e[1] / GRID)))
            if room.player_ok((cell[0] * GRID, cell[1] * GRID), box, conservative):
                seen.add(cell)
                q.append(cell)
        if not conservative:
            # liberal: anywhere connected to any free cell (the player also gets about by jumping, climbing, CONNECT)
            for i in range(-nx, nx + 1):
                for j in range(-nz, nz + 1):
                    if (i, j) not in seen and room.player_ok((i * GRID, j * GRID), box, False):
                        seen.add((i, j))
            self._reach[key] = seen
            return seen
        while q:
            i, j = q.popleft()
            for di, dj in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                c = (i + di, j + dj)
                if c in seen or abs(c[0]) > nx or abs(c[1]) > nz:
                    continue
                if room.player_ok((c[0] * GRID, c[1] * GRID), box, conservative):
                    seen.add(c)
                    q.append(c)
        self._reach[key] = seen
        return seen

    def can_push(self, box, d, conservative):
        """The lateral offsets (m, along the face) at which the player can stand pushing face d (empty = none)."""
        reach = self.region(box, conservative)
        back = HALF + RADIUS + PUSH_GAP
        lat = LATERAL if not conservative else LATERAL_SURE
        steps = int(round(lat / GRID))
        perp = (abs(d[1]), abs(d[0]))
        found = []
        for k in range(-steps, steps + 1):
            p = (box[0] - d[0] * back + perp[0] * k * GRID, box[1] - d[1] * back + perp[1] * k * GRID)
            cell = (int(round(p[0] / GRID)), int(round(p[1] / GRID)))
            if cell in reach and self.room.player_ok(p, box, conservative):
                found.append(k * GRID)
        return found

    def slide(self, c, d, armed, liberal):
        """Results of a slide from c along d: [(state or 'OUT')]. Liberal: also every stop on the way (player stopper)."""
        room = self.room
        out = []
        ice = room.ice_distance(c, d)
        lim, leaves = room.limit(c, d, armed)
        dist = min(ice, lim)
        if leaves and lim <= ice + EPS:
            out.append('OUT')
        else:
            end = (_r(c[0] + d[0] * dist), _r(c[1] + d[1] * dist))
            out.append((end, armed or room.armed_at(end)))
        if liberal:
            s = GRID
            top = min(ice, lim)
            while s < top - EPS:
                p = (_r(c[0] + d[0] * s), _r(c[1] + d[1] * s))
                out.append((p, armed or room.armed_at(p)))
                s += GRID
        return out

    def successors(self, state, conservative):
        (c, armed) = state
        room = self.room
        out = []
        for d in AXES.values():
            offsets = self.can_push(c, d, conservative)
            if not offsets:
                continue
            perp = (abs(d[1]), abs(d[0]))
            lim, leaves = room.limit(c, d, armed)
            s = 0.0
            while True:
                step = min(GRID, lim - s)
                if step <= EPS:
                    break
                s += step
                if leaves and s >= lim - EPS:
                    out.append('OUT')
                    break
                p = (_r(c[0] + d[0] * s), _r(c[1] + d[1] * s))
                a = armed or room.armed_at(p)
                if conservative:
                    back = HALF + RADIUS + PUSH_GAP
                    offsets = [o for o in offsets
                               if room.player_ok((p[0] - d[0] * back + perp[0] * o, p[1] - d[1] * back + perp[1] * o), p, True)]
                    if not offsets:
                        break   # the player cannot follow
                if room.on_ice(p):
                    out.extend(self.slide(p, d, a, liberal=not conservative))
                    break   # the first frame on ice starts the slide; a sliding box ignores pushes
                out.append((p, a))
        # auto-nudge: a player arriving through the door pushes the box 1 m (0.25 m steps) inward
        if room.exit_box_hit(c):
            inward = (-room.n[0], -room.n[1])
            lim, _ = room.limit(c, inward, armed)
            k = NUDGE_STEP
            while k <= NUDGE_MAX + EPS:
                p = (_r(c[0] + inward[0] * k), _r(c[1] + inward[1] * k))
                if k > lim + EPS:
                    break
                if not room.exit_box_hit(p):
                    out.append((p, armed or room.armed_at(p)))
                    break
                k += NUDGE_STEP
        return out

    def arrivals(self):
        """The box comes in through the door (from the far side's slot, centred within ±0.1 m of the opening's middle)
        and slides on if it lands on ice (its velocity points into the room)."""
        room = self.room
        inward = (-room.n[0], -room.n[1])
        depth = room.limit_n - ARRIVAL_DEPTH
        out = []
        for k in (-2, -1, 0, 1, 2):
            lat = room.door_lat + k * GRID
            c = (_r(room.n[0] * depth + room.lat[0] * lat), _r(room.n[1] * depth + room.lat[1] * lat))
            if not room.box_ok(c):
                continue
            if room.on_ice(c):
                out.extend(s for s in self.slide(c, inward, False, liberal=True) if s != 'OUT')
            else:
                out.append((c, False))
        return out

    def analyse(self):
        start = self.arrivals()
        reach = set(start)
        q = deque(start)
        while q:
            s = q.popleft()
            for t in self.successors(s, conservative=False):
                if t != 'OUT' and t not in reach:
                    reach.add(t)
                    q.append(t)
        good = set()
        changed = True
        succ = {s: self.successors(s, conservative=True) for s in reach}
        while changed:
            changed = False
            for s in reach:
                if s in good:
                    continue
                if any(t == 'OUT' or t in good for t in succ[s]):
                    good.add(s)
                    changed = True
        dead = sorted(reach - good)
        return dict(reachable=len(reach), recoverable=len(good), dead=dead)


def check(level, room_id, socket_id):
    return Pushes(Room(level, room_id, socket_id)).analyse()


def main(argv):
    if len(argv) != 4:
        print(__doc__.strip().splitlines()[-1])
        return 2
    with open(argv[1]) as f:
        level = json.load(f)
    r = check(level, argv[2], argv[3])
    print(f'{argv[2]} via {argv[3]}: reachable box states={r["reachable"]} recoverable={r["recoverable"]} '
          f'dead={len(r["dead"])}')
    for (c, armed) in r['dead'][:20]:
        print(f'  dead: box ({c[0]:.2f}, {c[1]:.2f}) armed={armed}')
    return 0 if not r['dead'] else 1


if __name__ == '__main__':
    sys.exit(main(sys.argv))
