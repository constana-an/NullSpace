"""Opt-in finite Chapter 2 motion graph; C# ObjectTraversal is the reference."""
from collections import namedtuple
from dataclasses import dataclass, field
import math
import numpy as np

from physical_model import (v3, NORMAL, object_exit_position, opening_fits,
                            distance_to_opening, exit_box)
from pose24 import ALL24, turn
from walk_regions import WalkRegions
from ch6_slide import IceLoop, SlideHelper, has_ice_floors, snap_axis

Ch2State = namedtuple('Ch2State', 'room links discovered poses folds cuts boxes disarmed player region', defaults=(None,))
SPOT_TOLERANCE = .001
MAX_STEP_OVER = 0.1  # MovableBody.MaxStepOver
PLAYER_RADIUS = .35  # PlayerTuning / SO_Player_Default
PLAYER_HEIGHT = 1.8
PLAYER_GROUND_GAP = .01  # PlayerMotor settles half of skinWidth above the ground.


def overlaps(center, half, lo, hi):
    return bool(np.all(center - half < hi - 1e-6) and np.all(center + half > lo + 1e-6))


def cast_distance(center, half, down, lo, hi):
    """Axis-aligned box cast; touching lateral surfaces do not obstruct."""
    k = int(np.argmax(np.abs(down)))
    lateral = [i for i in range(3) if i != k]
    if not all(center[i] - half < hi[i] - 1e-6 and center[i] + half > lo[i] + 1e-6 for i in lateral):
        return math.inf
    d = lo[k] - center[k] - half if down[k] > 0 else center[k] - half - hi[k]
    if d >= -1e-6:
        return max(0., float(d))
    return 0. if overlaps(center, half, lo, hi) else math.inf


@dataclass
class Outcome:
    state: object
    reason: str = None
    events: list = field(default_factory=list)
    detail: str = None

    @property
    def accepted(self):
        return self.reason is None


class Ch2Model:
    def __init__(self, level):
        self.l = l = level
        self.wide = False
        self.departure_cache = {}
        self.walk_cache = {}
        if any(not np.isfinite(o.get('size', 1)) for o in l.objects.values()):
            raise ValueError('ch2 box sizes must be finite')
        self.pushes = {bid: l.sidecar['boxSpots'][bid].get('pushes', []) for bid in l.box_ids}
        for sid, door in l.doors.items():
            limit = door.raw.get('maxObjectSize', 0)
            if not isinstance(limit, (int, float)) or not np.isfinite(limit) or not 0 <= limit <= 2.2:
                raise ValueError(f'{sid}: maxObjectSize must be 0 (unlimited) or in (0, 2.2]')
            if not l.raw.get('objectTraversal') and (door.raw.get('passes', 'Both').lower() not in ('', 'both') or limit != 0):
                raise ValueError(f'{sid}: passes / maxObjectSize require objectTraversal=true')
        for bid, rows in self.pushes.items():
            for row in rows:
                if row.get('from') not in l.spots[bid] or ('to' in row) == ('via' in row):
                    raise ValueError(f'{bid}: push needs from and exactly one of to / via')
                rid = l.spots[bid][row['from']]['room']
                if 'to' in row and (row['to'] not in l.spots[bid] or l.spots[bid][row['to']]['room'] != rid):
                    raise ValueError(f'{bid}: ordinary pushes must stay in one room; cross via a door')
                if 'via' in row and (row['via'] not in l.doors or l.doors[row['via']].room.rid != rid):
                    raise ValueError(f'{bid}: unknown / nonlocal push socket')
                self.validate_conditions(row)
        self.player_spots = l.sidecar.get('playerSpots', {})
        self.player_start = l.sidecar.get('playerStart')
        self.player_arrivals = l.sidecar.get('playerArrivals', {})
        self.walks = l.sidecar.get('playerMoves', [])
        for name, data in self.player_spots.items():
            half = v3(data.get('half', [.35, .9, .35]))
            if (data.get('room') not in l.rooms or v3(data['center']).shape != (3,)
                    or not np.isfinite(v3(data['center'])).all() or half.shape != (3,)
                    or not np.isfinite(half).all() or min(half) <= 0):
                raise ValueError(f'{name}: invalid player spot')
        if self.player_start is not None and (self.player_start not in self.player_spots or self.player_spots[self.player_start]['room'] != l.start):
            raise ValueError('playerStart must name a spawn-room player spot')
        for sid, name in self.player_arrivals.items():
            if sid not in l.doors or name not in self.player_spots or self.player_spots[name]['room'] != l.doors[sid].room.rid:
                raise ValueError('playerArrivals must map target sockets to same-room player spots')
        for row in self.walks:
            if any(row.get(k) not in self.player_spots for k in ('from', 'to')) or self.player_spots[row['from']]['room'] != self.player_spots[row['to']]['room']:
                raise ValueError('playerMoves must connect same-room player spots')
            self.validate_conditions(row)
        for rows in self.pushes.values():
            for row in rows:
                if any(p not in self.player_spots for p in row.get('playerSpots', [])):
                    raise ValueError('Unknown push-side player spot')
        self.plate_frames = {}
        for room in l.rooms.values():
            for fixture in room.raw.get('fixtures', []):
                if fixture.get('plate'):
                    self.plate_frames[fixture['plate']['id']] = (room.rid, -np.array(NORMAL[fixture['face']], float))
        for pid, data in l.sidecar.get('plates', {}).items():
            if 'room' in data or 'normal' in data:
                normal = v3(data['normal'])
                if data['room'] not in l.rooms or normal.shape != (3,) or not np.isfinite(normal).all() or not np.isclose(np.linalg.norm(normal), 1):
                    raise ValueError(f'{pid}: invalid plate room / unit normal')
                self.plate_frames[pid] = (data['room'], normal)
        memberships = {p for spots in l.spots.values() for data in spots.values() for p in data.get('plates', [])}
        memberships.update(pid for pid, data in l.sidecar.get('plates', {}).items() if data.get('spots'))
        if memberships - self.plate_frames.keys():
            raise ValueError(f'Ch2 plates need a fixture face or sidecar room/normal: {sorted(memberships - self.plate_frames.keys())}')
        if self.player_start is None or set(l.doors) - self.player_arrivals.keys():
            l.warnings.append('ch2: player exit occupancy is unverified where playerStart/playerArrivals are absent; room-only player is assumed clear. Declare playerSpots for occupancy proofs.')
        self.slide = SlideHelper(self) if has_ice_floors(l.raw) else None

    def validate_conditions(self, row):
        for rid, poses in row.get('poses', {}).items():
            if rid not in self.l.rooms or not poses or any(type(p) is not int or not 0 <= p < 24 for p in poses):
                raise ValueError('poses must map known rooms to nonempty pose24 index lists')

    def enabled(self, state, row):
        return all(state.poses[self.l.room_index[r]] in poses for r, poses in row.get('poses', {}).items()) and (not row.get('playerSpots') or state.player in row['playerSpots'])

    def plate_up(self, state, pid):
        rid, normal = self.plate_frames[pid]
        return float(np.dot(ALL24[state.poses[self.l.room_index[rid]]] @ normal, -self.l.rooms[rid].gravity)) > .99

    def position(self, bid, spot):
        data = self.l.spots[bid][spot]
        return self.l.rooms[data['room']].pos + v3(data['center'])

    def match(self, bid, rid, center):
        distances = sorted((float(np.linalg.norm(self.position(bid, spot) - center)), spot)
                           for spot, data in self.l.spots[bid].items() if data['room'] == rid)
        if not distances or distances[0][0] > SPOT_TOLERANCE:
            raise ValueError(f'{bid}: undeclared settled spot in {rid} at {(center - self.l.rooms[rid].pos).tolist()} (tolerance {SPOT_TOLERANCE} m)')
        if len(distances) > 1 and distances[1][0] <= SPOT_TOLERANCE:
            raise ValueError(f'{bid}: ambiguous settled spots in {rid}')
        return distances[0][1]

    def shell(self, state, rid):
        pose = state.poses[self.l.room_index[rid]]
        key = rid, pose
        if key not in self.l.collision_cache:
            self.l.collision_cache[key] = self.l.rooms[rid].boxes(pose)
        return self.l.collision_cache[key]

    def set_bound(self, wide):
        self.wide = wide

    @property
    def climb(self):
        from ch6_water import CLIMB, SURE_CLIMB
        return CLIMB if self.wide else SURE_CLIMB

    def fixtures(self, state, rid):
        return [(lo, hi) for _, name, lo, hi, _ in self.shell(state, rid) if name.startswith('Fixture_')]

    def walk_regions(self, state, rid):
        pose = state.poses[self.l.room_index[rid]]
        key = rid, pose, self.wide
        if key not in self.walk_cache:
            self.walk_cache[key] = WalkRegions(self.l.rooms[rid], pose, self.fixtures(state, rid), self.climb)
        return self.walk_cache[key]

    def door_region(self, state, sid):
        rid = self.l.doors[sid].room.rid
        walk = self.walk_regions(state, rid)
        if not walk.labels:
            return None
        fr = self.l.frame(state, sid)
        return walk.at(fr['center'] - fr['normal'] * (fr['thickness'] / 2 + .01))

    def player_point(self, name):
        data = self.player_spots[name]
        return self.l.rooms[data['room']].pos + v3(data['center'])

    def initial(self, state):
        point = self.player_point(state.player) if state.player else v3(self.l.raw['playerSpawn']['position'])
        return self.settle(state._replace(region=self.walk_regions(state, state.room).at(point)), [])

    def departable(self, state, sid):

        door = self.l.doors[sid]
        rid = door.room.rid
        pose = state.poses[self.l.room_index[rid]]
        key = sid, pose, self.wide, state.region
        if key not in self.departure_cache:
            walk = self.walk_regions(state, rid)
            if walk.labels and (state.region is None or state.region != self.door_region(state, sid)):
                self.departure_cache[key] = False
                return False
            surfaces = walk.surfaces[state.region] if walk.labels else self.fixtures(state, rid)
            down = door.room.gravity
            floor = door.room.floor_point(pose)
            heights = sorted(max(np.dot(lo - floor, -down), np.dot(hi - floor, -down)) for lo, hi in surfaces)
            highest = 0.0
            for top in heights:
                if top > highest + self.climb + 1e-6 and not walk.labels:
                    break
                highest = max(highest, top)
            self.departure_cache[key] = door.supported_departure(pose, self.climb, highest, surfaces)
        return self.departure_cache[key]

    def pass_reason(self, state, a, b, body='object', size=0):
        l = self.l
        if not b or l.partners(state).get(a) != b:
            return 'NotConnected'
        if a not in l.powered(state) or b not in l.powered(state):
            return 'Unpowered'
        # C# PassRules.Why checks BOTH type rules before either size rule.
        rules = [l.doors[s].raw.get('passes', 'Both').lower() for s in (a, b)]
        if (body == 'object' and 'playeronly' in rules) or (body == 'player' and 'objectonly' in rules):
            return 'TypeBlocked'
        if body == 'object' and any(l.doors[s].raw.get('maxObjectSize', 0) > 0 and size > l.doors[s].raw['maxObjectSize'] + .0001 for s in (a, b)):
            return 'TooLarge'
        return None

    def open_for_box(self, state, bid, sid, disarmed=None):
        if not self.l.raw.get('objectTraversal'):
            return False
        disarmed = state.disarmed[self.l.box_ids.index(bid)] if disarmed is None else disarmed
        return sid not in disarmed and self.pass_reason(state, sid, self.l.partners(state).get(sid), size=self.l.objects[bid].get('size', 1)) is None

    def on_door_side(self, state, sid, center):
        door = self.l.doors[sid]
        if not door.standing:
            return True
        fr = self.l.frame(state, sid)
        signed = float(np.dot(center - fr['center'], fr['normal']))
        return signed < 0 or (signed == 0 and sid == door.standing_sids[0])

    def box_crossing(self, state, sid, center, size):
        """Project onto the opening, lifting a box over a small horizontal sill if needed."""
        fr = self.l.frame(state, sid)
        normal = fr['normal']
        crossing = center - normal * np.dot(center - fr['center'], normal)
        if opening_fits(fr, crossing, size):
            return crossing
        up = -self.l.doors[sid].room.gravity
        if abs(np.dot(up, normal)) > 1e-6:
            return None
        height = abs(np.dot(up, fr['up'])) * fr['h'] + abs(np.dot(up, fr['right'])) * fr['w']
        rise = float(np.dot(fr['center'] - crossing, up) - (height - size) / 2)
        if 0 < rise <= MAX_STEP_OVER + 1e-6:
            crossing += up * rise
            if opening_fits(fr, crossing, size):
                return crossing
        return None

    def colliders(self, state, rid, bid=None, player=True, disarmed=None, center=None):
        for item in self.shell(state, rid):
            kind, _, _, _, sid = item
            if kind == 'membrane':
                if bid and not self.on_door_side(state, sid, center):
                    continue
                if bid and self.open_for_box(state, bid, sid, disarmed):
                    continue
                if not bid and self.pass_reason(state, sid, self.l.partners(state).get(sid), 'player') is None:
                    continue
            yield item
        for item in self.l.box_geometry(state.boxes):
            if item[1] != bid:
                yield item
        if player and state.player is not None:
            data = self.player_spots[state.player]
            c = self.l.rooms[data['room']].pos + v3(data['center'])
            half = v3(data.get('half', [.35, .9, .35]))
            yield ('player', 'player', c - half, c + half, None)

    def can_stand_to_push(self, state, bid, center, direction):
        """Find a supported capsule position at the back of the pushed face."""
        rid = state.room
        room = self.l.rooms[rid]
        pose = state.poses[self.l.room_index[rid]]
        up = -room.gravity
        vertical = int(np.argmax(np.abs(up)))
        # Legacy named steps can include a small lateral or support-height change.
        axis = snap_axis(direction, ALL24[pose], up)
        if axis is None:
            return False
        push = int(np.argmax(np.abs(axis)))
        side = 3 - vertical - push
        half = self.l.objects[bid].get('size', 1) / 2
        radius = PLAYER_RADIUS
        feet = center.copy()
        feet[push] -= axis[push] * (half + radius)
        room_center = room.pos + room.pivot
        extent = np.abs(ALL24[pose]) @ (room.size / 2)
        if abs(feet[push] - room_center[push]) > extent[push] + 1e-6:
            return False
        left = max(center[side] - half, room_center[side] - extent[side])
        right = min(center[side] + half, room_center[side] + extent[side])
        if left >= right:
            return False

        walk = self.walk_regions(state, rid)
        sign = up[vertical]
        floor = room.floor_point(pose)[vertical] * sign
        supports = {}
        obstacles = []
        for _, name, lo, hi, sid in self.colliders(state, rid, player=False):
            if name == bid:
                continue
            bot, top = (lo[vertical], hi[vertical]) if sign > 0 else (-hi[vertical], -lo[vertical])
            if name not in self.l.objects and lo[push] <= feet[push] <= hi[push]:
                supports.setdefault(top, []).append((lo[side], hi[side]))
            dx = max(lo[push] - feet[push], feet[push] - hi[push], 0.)
            if dx < radius and lo[side] - radius < right and hi[side] + radius > left:
                obstacles.append((bot, top, dx, lo[side], hi[side], sid))

        # As with high door departures, tops above the floor need a reachable
        # climb sequence. WalkRegions tracks which side of a room split we occupy.
        highest = floor
        surfaces = walk.surfaces.get(state.region, []) if walk.labels else self.fixtures(state, rid)
        tops = sorted(max(sign * lo[vertical], sign * hi[vertical]) for lo, hi in surfaces)
        for top in tops:
            if top > highest + self.climb + 1e-6:
                break
            highest = max(highest, top)

        box_height = center[vertical] * sign
        for height, support in supports.items():
            feet_height = height + PLAYER_GROUND_GAP
            low, high = feet_height + radius, feet_height + PLAYER_HEIGHT - radius
            if height > highest + 1e-6 or low >= box_height + half or high <= box_height - half:
                continue
            # Intersect the capsule spine with each obstacle's radius-expanded
            # cross section. The interval endpoints partition the usable face.
            blocked = []
            for bot, top, dx, a, b, sid in obstacles:
                dy = max(bot - high, low - top, 0.)
                reach_sq = radius ** 2 - dx ** 2 - dy ** 2
                if reach_sq <= 1e-10:
                    continue
                reach = math.sqrt(reach_sq)
                a, b = a - reach, b + reach
                if sid and self.l.doors[sid].standing:
                    fr = self.l.frame(state, sid)
                    normal = fr['normal'][side]
                    if normal > .5:
                        b = min(b, fr['center'][side])
                    elif normal < -.5:
                        a = max(a, fr['center'][side])
                    elif not self.on_door_side(state, sid, feet):
                        continue
                if a < b:
                    blocked.append((a, b))
            edges = {left, right}
            edges.update(x for pair in support + blocked for x in pair if left < x < right)
            if walk.labels:
                edges.update(x for x in walk.edges[list(walk.axes).index(side)] if left < x < right)
            edges = sorted(edges)
            feet[vertical] = feet_height * sign
            for a, b in zip(edges, edges[1:]):
                x = feet[side] = (a + b) / 2
                if (any(lo <= x <= hi for lo, hi in support) and not any(lo < x < hi for lo, hi in blocked)
                        and (not walk.labels or (state.region is not None and walk.at(feet) == state.region))):
                    return True
        return False

    def exit_blockers(self, state, sid, bid=None, body='object'):
        c, half = exit_box(self.l.frame(state, sid))
        rid = self.l.doors[sid].room.rid
        return [item for item in self.colliders(state, rid, bid, player=body == 'object', center=c)
                if overlaps(c, half, item[2], item[3])]

    def rearm(self, state, bid, center, disarmed):
        half = self.l.objects[bid].get('size', 1) / 2
        return frozenset(s for s in disarmed if distance_to_opening(self.l.frame(state, s), center) - half <= .5)

    def place(self, state, bid, spot, disarmed=None):
        i = self.l.box_ids.index(bid)
        boxes, arming = list(state.boxes), list(state.disarmed)
        if isinstance(spot, IceLoop):
            arming[i] = frozenset()
        elif spot != boxes[i]:
            arming[i] = self.rearm(state, bid, self.position(bid, spot), arming[i] if disarmed is None else disarmed)
        elif disarmed is not None:
            arming[i] = frozenset(disarmed)
        boxes[i] = spot
        return state._replace(boxes=tuple(boxes), disarmed=tuple(arming))

    def landing(self, state, bid, rid, center, disarmed):
        """Next support or floor crossing. Closed/nonfitting/blocked hatches support at the interior plane."""
        l, size = self.l, self.l.objects[bid].get('size', 1)
        room, half = l.rooms[rid], size / 2
        down = room.gravity
        floor_distance = max(0., float(np.dot(room.floor_point(state.poses[l.room_index[rid]]) - center, down)) - half)
        hatch = None
        refusal = None
        for sid in l.by_room[rid]:
            fr = l.frame(state, sid)
            if np.dot(fr['normal'], down) < .5 or not opening_fits(fr, center, size):
                continue
            if not self.open_for_box(state, bid, sid, disarmed):
                continue
            b = l.partners(state)[sid]
            target = l.frame(state, b)
            if size > min(target['w'], target['h']) + .002:
                continue
            if self.exit_blockers(state, b, bid):
                refusal = dict(box=bid, source=sid, target=b, reason='ExitBlocked', automatic=True)
                continue
            hatch = sid
            floor_distance = math.inf
            break
        support = floor_distance
        for kind, _, lo, hi, _ in self.colliders(state, rid, bid, disarmed=disarmed, center=center):
            if kind != 'membrane':  # room boundary above models solid membranes at the inner face
                support = min(support, cast_distance(center, half, down, lo, hi))
        if hatch:
            crossing = float(np.dot(l.frame(state, hatch)['center'] - center, down))
            if crossing >= -1e-6 and crossing < support:
                return center + down * max(0., crossing), hatch, None
        if not math.isfinite(support):
            raise ValueError(f'{bid}: no declared-room support in {rid}')
        return center + down * support, None, refusal

    def settle_box(self, state, bid, rid, center, disarmed, events):
        seen = set()
        while True:
            # A rotated opening can move away from a world-stationary box.
            disarmed = self.rearm(state, bid, center, disarmed)
            key = rid, tuple(np.round(center, 6)), frozenset(disarmed)
            if key in seen:
                raise ValueError(f'{bid}: automatic fall cycle has no settled state')
            seen.add(key)
            landed, sid, refusal = self.landing(state, bid, rid, center, disarmed)
            if refusal:
                events.append(refusal)
            if sid is None:
                disarmed = self.rearm(state, bid, landed, disarmed)
                return self.place(state, bid, self.match(bid, rid, landed), disarmed)
            b = self.l.partners(state)[sid]
            target = self.l.frame(state, b)
            center = object_exit_position(self.l.frame(state, sid), target, landed, self.l.objects[bid].get('size', 1))
            rid = self.l.doors[b].room.rid
            disarmed = self.rearm(state, bid, center, set(disarmed) | {b})
            events.append(dict(box=bid, source=sid, target=b, automatic=True, arrival=center.tolist()))

    def settle(self, state, events):
        # Iterate until both box placements and plate-controlled hatch power are stable.
        # ponytail: ID-ordered snapshots; simultaneous contacts need robot validation.
        seen = set()
        while True:
            if state in seen:
                raise ValueError('Automatic box settlement has no fixed point')
            seen.add(state)
            previous = state
            for bid, spot in zip(self.l.box_ids, state.boxes):
                if isinstance(spot, IceLoop):
                    continue
                i = self.l.box_ids.index(bid)
                state = self.settle_box(state, bid, self.l.spots[bid][spot]['room'], self.position(bid, spot), state.disarmed[i], events)
            if state == previous:
                return state

    def nudge(self, state, bid, sid):
        l = self.l
        i = l.box_ids.index(bid)
        old = state.boxes[i]
        rid = l.spots[bid][old]['room']
        room, c, half = l.rooms[rid], self.position(bid, old), l.objects[bid].get('size', 1) / 2
        fr = l.frame(state, sid)
        down = room.gravity
        inward = -fr['normal'] - down * np.dot(-fr['normal'], down)
        directions = [inward] if np.dot(inward, inward) > .25 else [fr['up'], -fr['up'], fr['right'], -fr['right']]
        ec, eh = exit_box(fr)
        landed, hatch, _ = self.landing(state, bid, rid, c, state.disarmed[i])
        grounded = hatch is None and np.linalg.norm(landed - c) <= .06
        for direction in directions:
            direction = direction - down * np.dot(direction, down)
            if np.linalg.norm(direction) < .5:
                continue
            direction = direction / np.linalg.norm(direction)
            reach = np.dot(ec - c, direction) + np.dot(eh, np.abs(direction))
            min_shift = reach + half + .01
            for step in range(math.ceil(min_shift / .25 - 1e-4), 7):
                distance = step * .25
                if distance <= 0:
                    continue
                start = c - down * .02 if grounded else c
                obstacles = self.colliders(state, rid, bid, center=c)
                if any(cast_distance(start, max(.005, half - .005), direction, lo, hi) <= distance + .01 for _, _, lo, hi, _ in obstacles):
                    break
                candidate = c + direction * distance
                local = ALL24[state.poses[l.room_index[rid]]].T @ (candidate - room.pos - room.pivot)
                if np.any(np.abs(local) > room.size / 2 - half + 1e-4):
                    break
                support, hatch, _ = self.landing(state, bid, rid, candidate, state.disarmed[i])
                if grounded and (hatch or np.linalg.norm(support - candidate) > .06):
                    continue
                try:
                    spot = self.match(bid, rid, candidate)
                except ValueError as exc:
                    return None, f'nudge target missing: {exc}'
                return self.place(state, bid, spot), None
        return None, f'{bid}: no supported nudge within 1.5 m in 0.25 m steps'

    def candidates(self, state):
        l = self.l
        partners = l.partners(state)
        for a in l.by_room[state.room]:
            if a in partners:
                yield ('traverse', a, partners[a])
        room = l.rooms[state.room]
        if l.abilities['rotate']:
            for axis in room.axes:
                for sign in '+-':
                    yield ('rotate', state.room, axis + sign)
        # Keep legacy graph editing rules as the single source of truth.
        walk = self.walk_regions(state, state.room)
        for move, _ in l.legacy_moves(state, graph_only=True):
            if not walk.labels or (state.region is not None and self.door_region(state, move[1]) == state.region):
                yield move
        for bid, old in zip(l.box_ids, state.boxes):
            if isinstance(old, IceLoop):
                continue
            if l.spots[bid][old]['room'] == state.room:
                for row in self.pushes[bid]:
                    if row['from'] == old and self.enabled(state, row):
                        yield ('box', bid, old, row['to']) if 'to' in row else ('box-via', bid, row['via'], partners.get(row['via']))
        for row in self.walks:
            if (row['from'] == state.player and self.enabled(state, row)
                    and (not walk.labels or walk.at(self.player_point(row['to'])) == state.region)):
                yield ('walk', row['from'], row['to'])

    def attempt(self, state, move, forbid=lambda _: False):
        l, events = self.l, []
        original = state
        def rejected(reason, detail=None):
            return Outcome(original, reason, events, detail)
        if move == ('reset',):
            return Outcome(l.initial())
        if move not in self.candidates(state):
            return rejected('Unavailable')
        if forbid(move):
            return rejected('Forbidden')
        verb = move[0]
        if verb == 'traverse':
            a, b = move[1:]
            why = self.pass_reason(state, a, b, 'player')
            if why:
                return rejected(why)
            if not self.departable(state, a):
                return rejected('NotDepartable')
            blockers = self.exit_blockers(state, b, body='player')
            if any(item[1] not in l.box_ids for item in blockers):
                return rejected('ExitBlocked')
            for _, bid, *_ in blockers:
                if not l.raw.get('objectTraversal'):
                    return rejected('ExitBlocked')
                nudged, detail = self.nudge(state, bid, b)
                if nudged is None:
                    return rejected('ExitBlocked', detail)
                events.append(dict(box=bid, nudge=[state.boxes[l.box_ids.index(bid)], nudged.boxes[l.box_ids.index(bid)]]))
                state = nudged
            rid, player = l.doors[b].room.rid, self.player_arrivals.get(b)
            region = (self.walk_regions(state, rid).at(self.player_point(player)) if player else self.door_region(state, b))
            state = l.enter(state._replace(room=rid, player=player, region=region))
        elif verb == 'rotate':
            _, rid, direction = move
            poses = list(state.poses)
            poses[l.room_index[rid]] = turn(poses[l.room_index[rid]], direction[0], 1 if direction[1] == '+' else -1)
            target = state._replace(poses=tuple(poses))
            for bid, spot in zip(l.box_ids, state.boxes):
                if isinstance(spot, IceLoop):
                    continue
                if l.spots[bid][spot]['room'] != rid:
                    continue
                c, half = self.position(bid, spot), max(.005, l.objects[bid].get('size', 1) / 2 - .015)
                if any(overlaps(c, half, lo, hi) for _, _, lo, hi, _ in self.shell(target, rid)):
                    return rejected('ObjectBlocked', bid)
            before, after = self.walk_regions(state, rid), self.walk_regions(target, rid)
            if before.labels or after.labels:
                point = (self.player_point(state.player) if state.player else
                         before.anchor(state.region) if state.region is not None else l.rooms[rid].pos)
                target = target._replace(region=after.at(point))
            state = l.enter(target)
        elif verb == 'box':
            _, bid, old, new = move
            c = self.position(bid, new)
            rid = l.spots[bid][new]['room']
            old_center = self.position(bid, old)
            if any(overlaps(c, l.objects[bid].get('size', 1) / 2, lo, hi)
                   for _, _, lo, hi, _ in self.colliders(state, rid, bid, center=old_center)):
                return rejected('ExitBlocked', 'push destination occupied')
            if not self.can_stand_to_push(state, bid, old_center, c - old_center):
                return rejected('NoStandingRoom')
            state = self.place(state, bid, new)
            if self.slide:
                state, slide_events = self.slide.after_push(state, bid, old, new)
                events.extend(slide_events)
        elif verb == 'box-via':
            _, bid, a, b = move
            if not l.raw.get('objectTraversal'):
                return rejected('ObjectTraversalDisabled')
            why = self.pass_reason(state, a, b, size=l.objects[bid].get('size', 1))
            if why:
                return rejected(why)
            i = l.box_ids.index(bid)
            if a in state.disarmed[i]:
                return rejected('Disarmed')
            source, target = l.frame(state, a), l.frame(state, b)
            c = self.position(bid, state.boxes[i])
            if not self.on_door_side(state, a, c):
                return rejected('WrongSide')
            crossing = self.box_crossing(state, a, c, l.objects[bid].get('size', 1))
            if crossing is None:
                return rejected('DoesNotFit')
            if l.objects[bid].get('size', 1) > min(target['w'], target['h']) + .002:
                return rejected('DoesNotFit')
            if self.exit_blockers(state, b, bid):
                return rejected('ExitBlocked')
            if not self.can_stand_to_push(state, bid, c, source['normal']):
                return rejected('NoStandingRoom')
            arrival = object_exit_position(source, target, crossing, l.objects[bid].get('size', 1))
            events.append(dict(box=bid, source=a, target=b, automatic=False, arrival=arrival.tolist()))
            slid = None
            if self.slide:
                slid, slide_events = self.slide.after_box_via(state, bid, a, b, arrival)
                events.extend(slide_events)
            state = slid if slid is not None else self.settle_box(state, bid, l.doors[b].room.rid, arrival, set(state.disarmed[i]) | {b}, events)
        elif verb == 'walk':
            data = self.player_spots[move[2]]
            center = l.rooms[data['room']].pos + v3(data['center'])
            half = v3(data.get('half', [.35, .9, .35]))
            if any(overlaps(center, half, lo, hi) for _, _, lo, hi, _ in self.colliders(state, state.room, player=False)):
                return rejected('ExitBlocked', 'player destination occupied')
            state = state._replace(player=move[2])
        else:
            state = next(ns for mv, ns in l.legacy_moves(state, graph_only=True) if mv == move)
            if verb == 'connect' and self.slide:
                state = self.slide.after_connect(state, events)
        state = self.settle(state, events)
        for event in events:
            if 'source' in event and 'reason' not in event and forbid(('box-via', event['box'], event['source'], event['target'])):
                return rejected('Forbidden', 'automatic box traversal excluded')
        for bid, old, new in zip(l.box_ids, original.boxes, state.boxes):
            if old != new and forbid(('box', bid)):
                return rejected('Forbidden', 'box movement excluded')
        return Outcome(state, events=events)

    def transitions(self, state, forbid=lambda _: False):
        accepted, rejections = [], []
        for move in self.candidates(state):
            result = self.attempt(state, move, forbid)
            if result.accepted:
                accepted.append((move, result.state))
            elif result.reason != 'Forbidden':
                rejections.append(dict(action=move, reason=result.reason, detail=result.detail))
            rejections.extend(dict(action=move, **e) for e in result.events if 'reason' in e)
        return accepted, rejections
