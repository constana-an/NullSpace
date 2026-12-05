"""Chapter 6 extension of the room-graph solver (Ch6_Mechanics_Contract.md §1.6): steam melt; P2 §6.6 footprints;
P2 §7.6 warm-lit shoji.

Switched on by solve.Level when any room has `ice`, `footprints`, `lamps`, `lampSockets` or `shoji`. Other levels never
reach this module.

State = solve.State plus:
  melted  frozenset of ice ids melted so far (monotone across moves).
  held    frozenset of footprint trail ids whose replay holds their end plate (monotone; Reset is not a BFS edge).

Footprints (room abstraction): in the trail's room the player can walk to the plate (recording), back to the lantern
and ring, so the move ('ring', trail) is offered whenever the player is in that room and the trail is not held yet;
afterwards the trail's plate counts as pressed (Level.pressed_plates) and powers its sockets.

  lamps   tuple, one entry per lantern (sorted ids): 'hand' | 'socket:<id>' | 'floor:<roomId>' (room abstraction:
          where on the floor does not matter, a floor lantern lights nothing).

Shoji (room abstraction, an upper estimate of gaze): a lantern on a stand lights the stand's shoji; while the player is
in that room every door of another room whose frame projects onto a lit paper within its depth is discovered
(ShojiOutlineMath.Project: orthographic along the paper normal, no occlusion, nearest point <= depth, clipped to the
paper; boxes are outlined too but discover nothing). Moves:
  ('lamp-take', lamp)          nothing in hand, the lantern on a stand / the floor of the player's room;
  ('lamp-set', lamp, socket)   the lantern in hand, an empty stand of the player's room;
  ('lamp-drop', lamp, room)    the lantern in hand, the player's room cannot rotate / scale and has gravity -Y.
The lantern in hand travels with the player (every traversal, ROTATE, CONNECT), so no other move changes `lamps`.

  buckets frozenset of snow bucket ids that are full (P2 §8.6).

Snow counterweights (P2 §8.6, room abstraction): snow falls out of the open partner of a snow source door when the pair
is wall -> wall or floor hatch -> ceiling hatch (static walls: source and bucket rooms cannot rotate and have gravity -Y);
a bucket one of whose `from` doors snow falls out of becomes full on the next settle (the 3 s fill is not modelled) and
stays full when the snow stops. Move ('dump', bucket) in the bucket's room empties it (it refills on the same settle if
snow still falls). Platforms (P2 §8.0): a platform is at its last stop while its bucket is full or its `drivenBy` source
is active, otherwise at `initialStop`.

Heights (P2 §8.6 / §9.6) have two bounds; `set_bound(wide)` picks one, and solve.analyze picks the wide one for every
`--forbid` analysis. 1.0 m is what every player can surely climb, not where climbing stops: 1.40 m was climbed, 1.45 m
not (PlayMode, 60 steps/s), so a rise that must keep the player out is at least 1.6 m.
  sure (main solution, default): a goal above 1.0 m needs a platform of the goal room whose top is within 1.0 m below
          it (unchanged since §8.6); reach() climbs at most 1.0 m per surface.
  wide (proofs that something is needed): the goal must be at most reach(), which climbs CLIMB (1.45 m) per real
          surface height (floor, fixture tops, platform tops at their stops; a platform whose lowest-stop top is
          reachable counts at its current stop too: one may have ridden it up), plus the room's boxes as one more lift,
          plus anything under a ceiling hatch (one may drop in). Horizontal gaps are ignored, so this over-estimates.

  valves, inlets   frozensets of pool valves / inlets switched away from their start (P2 §9.8, see ch6_water.py): floats,
          drowned hatches (neither end passable, connecting still allowed) and doors discovered in calm water follow.
          Moves ('valve', id) and ('inlet', id), when the handle is in reach.

Box ice (`center` / `size`) has no effect on the graph in P1 (boxes on it are frozen without a sidecar).
"""
from collections import namedtuple

import numpy as np

SHOJI_MIN_THICKNESS = 0.08   # ShojiOutlineMath.MinThickness
SHOJI_BEHIND_EPSILON = 0.01  # ShojiOutlineMath.BehindEpsilon


def has_ch6_ice(raw):
    return any(r.get('ice') for r in raw.get('rooms') or [])


def has_ch6_model(raw):
    """Levels this model handles: ice (§1), footprints (P2 §6) or shoji lanterns (P2 §7)."""
    return any(r.get('ice') or r.get('footprints') or r.get('lamps') or r.get('lampSockets') or r.get('shoji')
               or r.get('platforms') or r.get('snowSources') or r.get('snowBuckets')
               or r.get('pools')
               for r in raw.get('rooms') or [])


def project_outline(center, normal, right, up, w, h, depth, corners):
    """ShojiOutlineMath.Project: (u0, v0, u1, v1, distance) on the paper, or None."""
    rel = np.asarray(corners, float) - center
    u, v, d = rel @ right, rel @ up, rel @ normal
    if d.max() <= SHOJI_BEHIND_EPSILON:
        return None
    near = max(0.0, float(d.min()))
    if near > depth + 1e-4:
        return None
    u0, u1, v0, v1 = float(u.min()), float(u.max()), float(v.min()), float(v.max())
    if u1 - u0 < SHOJI_MIN_THICKNESS:
        c = (u0 + u1) / 2
        u0, u1 = c - SHOJI_MIN_THICKNESS / 2, c + SHOJI_MIN_THICKNESS / 2
    if v1 - v0 < SHOJI_MIN_THICKNESS:
        c = (v0 + v1) / 2
        v0, v1 = c - SHOJI_MIN_THICKNESS / 2, c + SHOJI_MIN_THICKNESS / 2
    x0, x1 = max(u0, -w / 2), min(u1, w / 2)
    y0, y1 = max(v0, -h / 2), min(v1, h / 2)
    if x1 - x0 <= 1e-4 or y1 - y0 <= 1e-4:
        return None
    return x0, y0, x1, y1, near


class Ch6Model:
    def __init__(self, level):
        self.L = level
        from solve import State
        self.State = namedtuple('Ch6State', State._fields + ('melted', 'held', 'lamps', 'buckets', 'valves', 'inlets'))
        rooms = level.raw.get('rooms') or []
        self._init_shoji(rooms)
        self.steam_sockets = tuple(
            d['socketId'] for r in rooms for d in r.get('doors') or [] if d.get('steam')
        )
        self.ice_melt_from = {}
        self.sealed_by = {}
        for r in rooms:
            for ice in r.get('ice') or []:
                iid = ice['id']
                self.ice_melt_from[iid] = frozenset(ice.get('meltFrom') or ())
                if ice.get('seal'):
                    self.sealed_by[ice['seal']] = iid
        self._init_snow(rooms)
        from ch6_water import WaterModel
        self.water = WaterModel(level)   # P2 §9.8
        self.wide = False                # set_bound
        # P2 §6: trail id -> (room id, end plate id)
        self.trails = {}
        for r in rooms:
            for f in r.get('footprints') or []:
                self.trails[f['id']] = (r['roomId'], f['plate'])

    def _init_snow(self, rooms):
        # P2 §8: snow source socket ids; bucket id -> (room id, from doors, platform id); platform id -> (room id, layout)
        self.snow_sources = tuple(s['socket'] for r in rooms for s in r.get('snowSources') or [])
        self.door_wall = {d['socketId']: str(d.get('wall', '')) for r in rooms for d in r.get('doors') or []}
        self.buckets = {b['id']: (r['roomId'], frozenset(b.get('from') or ()), b.get('platform'))
                        for r in rooms for b in r.get('snowBuckets') or []}
        self.platforms = {p['id']: (r['roomId'], p) for r in rooms for p in r.get('platforms') or []}
        self.bucket_of_platform = {plat: bid for bid, (_r, _f, plat) in self.buckets.items()}
        goal = self.L.raw.get('goal') or {}
        self.goal_room = goal.get('roomId')
        self.goal_height = float((goal.get('center') or {}).get('y', 0.0))

    def snow_falls(self, source, exit_):
        s, e = self.door_wall.get(source, ''), self.door_wall.get(exit_, '')
        s_wall, e_wall = s not in ('Ceiling', 'Floor'), e not in ('Ceiling', 'Floor')
        return (s_wall and e_wall) or (s == 'Floor' and e == 'Ceiling')

    def _open_partners(self, state, sockets, admits=None):
        """ConnectionFlow.Exits: the open (linked, enabled, powered) partner of each socket, filtered by admits."""
        partners = self.L.partners(state)
        powered = self.L.powered(state)
        out = set()
        for sid in sockets:
            partner = partners.get(sid)
            if (partner is not None and sid in powered and partner in powered
                    and self.L.doors[sid].raw.get('enabled', True)
                    and self.L.doors[partner].raw.get('enabled', True)
                    and (admits is None or admits(sid, partner))):
                out.add(partner)
        return out

    def platform_stop(self, state, pid):
        _room, p = self.platforms[pid]
        stops = p.get('stops') or [0.0]
        if pid in self.water.float_pool:   # P2 §9: a float follows its pool
            return int(self.water.is_full(state, self.water.float_pool[pid]))
        bucket = self.bucket_of_platform.get(pid)
        if bucket is not None and bucket in getattr(state, 'buckets', ()):
            return len(stops) - 1
        if p.get('drivenBy') and p['drivenBy'] in self.L.active_sources(state):
            return len(stops) - 1
        return int(p.get('initialStop', 0) or 0)

    def set_bound(self, wide):
        """Sure (False, main solutions) or wide (True, proofs that a forbidden move is needed) heights."""
        self.wide = bool(wide)
        self.water.wide = self.wide

    def reach(self, state, rid):
        """Room-local height of the highest surface of room `rid` the player can stand on (current bound)."""
        from ch6_water import CLIMB, SURE_CLIMB
        from check_ch5 import g, v3
        from check_ch6_snow import bounds_at_offset
        import numpy as np
        room = self.L.rooms[rid]
        size = np.asarray(room.size, float)
        tops = [float(hi[1]) for _k, _n, _lo, hi, _s in room.fixture_boxes()]   # room-local
        rides = []
        for pid, (prid, p) in self.platforms.items():
            if prid != rid:
                continue
            stops = p.get('stops') or [0.0]
            now = float(bounds_at_offset(p, stops[self.platform_stop(state, pid)])[1][1])
            low = float(bounds_at_offset(p, min(stops))[1][1])
            rides.append((low if self.wide else now, now))
        best = 0.0
        spawn = v3((self.L.raw.get('playerSpawn') or {}).get('position')) - room.pos
        if abs(spawn[0]) <= size[0] / 2 and abs(spawn[2]) <= size[2] / 2 and 0 <= spawn[1] <= size[1]:
            best = float(spawn[1])
        climb = CLIMB if self.wide else SURE_CLIMB
        if self.wide:
            climb += sum(float(g(o, 'size', 1.0)) for o in self.L.raw.get('objects') or [])
            raw = next(r for r in self.L.raw['rooms'] if r['roomId'] == rid)
            for d in raw.get('doors') or []:
                if str(d.get('wall', '')).lower() != 'ceiling':
                    continue
                cx, cz = float(g(d, 'offset', 0.0)), float(g(d, 'offsetZ', 0.0))
                half = float(g(d, 'width', 2.2)) / 2 + 1.0   # the opening plus 1 m of drift
                for _k, _n, lo, hi, _s in room.fixture_boxes():
                    if lo[0] < cx + half and hi[0] > cx - half and lo[2] < cz + half and hi[2] > cz - half:
                        best = max(best, float(hi[1]))
        changed = True
        while changed:
            changed = False
            for top in tops:
                if best < top <= best + climb + 1e-6:
                    best, changed = top, True
            for low, now in rides:
                if now > best and (low <= best + climb + 1e-6 or now <= best + climb + 1e-6):
                    best, changed = now, True
        return best

    def goal_ok(self, state):
        """Sure bound: a goal above 1.0 m needs a platform of the goal room whose top is within 1.0 m below it. Wide bound:
        the goal is at most reach() of its room."""
        if self.wide:
            return self.goal_room is None or self.goal_height <= self.reach(state, self.goal_room) + 1e-6
        if self.goal_height <= 1.0 + 1e-6:
            return True
        for pid, (room, p) in self.platforms.items():
            if room != self.goal_room or str(p.get('axis', 'Y')).upper() != 'Y':
                continue
            top = float((p.get('center') or {}).get('y', 0.0)) + float((p.get('size') or {}).get('y', 0.0)) \
                + float((p.get('stops') or [0.0])[self.platform_stop(state, pid)])
            if top >= self.goal_height - 1.0 - 1e-6:
                return True
        return False

    def departable(self, state, sid):
        from ch6_water import CLIMB, SURE_CLIMB
        from pose24 import ALL24
        import numpy as np

        door = self.L.doors[sid]
        room = door.room
        pose = state.poses[self.L.room_index[room.rid]]
        climb = CLIMB if self.wide else SURE_CLIMB
        if door.door_class(pose) != 'HighWall' or door.threshold(pose) <= climb + 1e-6:
            return door.supported_departure(pose, climb, 0, ())
        surfaces = []
        for lo, hi in self.water._surfaces(state, room.rid):
            center = room.world_point((lo + hi) / 2, pose)
            half = np.abs(ALL24[pose]) @ ((hi - lo) / 2)
            surfaces.append((center - half, center + half))
        return door.supported_departure(pose, climb, self.reach(state, room.rid), surfaces)

    def _init_shoji(self, rooms):
        """P2 §7: lantern ids (sorted), their start places, stands (id -> room, shoji ids), panels (id -> room, frame)."""
        from check_ch6_shoji import world_frame, dims
        from check_ch5 import is_rotatable, is_scalable, gravity_axis
        self.lamp_ids, start, self.stands, self.panels, self.drop_rooms = [], {}, {}, {}, set()
        stand_room = {}
        for r in rooms:
            for st in r.get('lampSockets') or []:
                stand_room[st['id']] = r['roomId']
                self.stands[st['id']] = (r['roomId'], tuple(st.get('shoji') or ()))
            for p in r.get('shoji') or []:
                c, n, rt, u = world_frame(r, p)
                w, h, depth, _, _ = dims(p)
                self.panels[p['id']] = (r['roomId'], c, n, rt, u, w, h, depth)
            if not is_rotatable(r) and not is_scalable(r) and np.allclose(gravity_axis(r), (0, -1, 0)):
                self.drop_rooms.add(r['roomId'])
        for r in rooms:
            for lamp in r.get('lamps') or []:
                self.lamp_ids.append(lamp['id'])
                start[lamp['id']] = f"socket:{lamp['socket']}" if lamp.get('socket') else f"floor:{r['roomId']}"
        self.lamp_ids.sort()
        self.lamp_start = tuple(start[i] for i in self.lamp_ids)
        self.outline_cache = {}

    def lit_shoji(self, state):
        """Shoji lit by a lantern on one of their stands."""
        lit = set()
        for place in getattr(state, 'lamps', ()):
            if place.startswith('socket:'):
                lit.update(self.stands[place[7:]][1])
        return lit

    def shoji_doors(self, state, panel):
        """Doors of other rooms whose frame shows on the lit paper (cached per room poses)."""
        key = panel, state.poses
        if key not in self.outline_cache:
            room, c, n, rt, u, w, h, depth = self.panels[panel]
            seen = set()
            for sid, door in self.L.doors.items():
                if door.room.rid == room:
                    continue
                f = self.L.frame(state, sid)
                fc, fr, fu = np.asarray(f['center'], float), np.asarray(f['right'], float), np.asarray(f['up'], float)
                corners = [fc + fr * (sx * f['w'] / 2) + fu * (sy * f['h'] / 2) for sx in (-1, 1) for sy in (-1, 1)]
                if project_outline(c, n, rt, u, w, h, depth, corners) is not None:
                    seen.add(sid)
            self.outline_cache[key] = frozenset(seen)
        return self.outline_cache[key]

    def shoji_discover(self, state):
        if not self.panels:
            return state
        seen = set()
        for panel in self.lit_shoji(state):
            if self.panels[panel][0] == state.room:
                seen |= self.shoji_doors(state, panel)
        if self.L.ch5 and hasattr(state, 'revealed'):
            seen -= self.L.ch5.concealed(state)
        new = frozenset(seen) - state.discovered
        return state._replace(discovered=state.discovered | new) if new else state

    def reflection_discover(self, state):
        if not self.water.pools:
            return state
        seen = self.water.reflected(state, state.room)
        if self.L.ch5 and hasattr(state, 'revealed'):
            seen -= self.L.ch5.concealed(state)
        new = frozenset(seen) - state.discovered
        return state._replace(discovered=state.discovered | new) if new else state

    def lamp_moves(self, state):
        lamps = state.lamps
        held = [i for i, p in enumerate(lamps) if p == 'hand']
        if held:
            i = held[0]
            lamp = self.lamp_ids[i]
            taken = {p[7:] for p in lamps if p.startswith('socket:')}
            for sock, (room, _panels) in sorted(self.stands.items()):
                if room == state.room and sock not in taken:
                    yield ('lamp-set', lamp, sock), self._place(state, i, f'socket:{sock}')
            if state.room in self.drop_rooms:
                yield ('lamp-drop', lamp, state.room), self._place(state, i, f'floor:{state.room}')
            return
        for i, place in enumerate(lamps):
            here = place == f'floor:{state.room}' or (place.startswith('socket:') and self.stands[place[7:]][0] == state.room)
            if here:
                yield ('lamp-take', self.lamp_ids[i]), self._place(state, i, 'hand')

    def _place(self, state, i, place):
        lamps = list(state.lamps)
        lamps[i] = place
        return self.settle(state._replace(lamps=tuple(lamps)))

    def held_plates(self, state):
        """Plates held down by a footprint replay."""
        return frozenset(self.trails[t][1] for t in getattr(state, 'held', ()) if t in self.trails)

    def settle(self, state):
        """Melt every unmelted ice whose meltFrom contains an open partner of any steam door."""
        flowing = self._open_partners(state, self.steam_sockets)
        state = self.shoji_discover(state)
        state = self.reflection_discover(state)
        if self.buckets:
            falling = self._open_partners(state, self.snow_sources, self.snow_falls)
            full = set(state.buckets)
            for bid, (_room, froms, _plat) in self.buckets.items():
                if froms & falling:
                    full.add(bid)
            if len(full) != len(state.buckets):
                state = state._replace(buckets=frozenset(full))
        melted = set(state.melted)
        for iid, melt_from in self.ice_melt_from.items():
            if iid not in melted and (melt_from & flowing):
                melted.add(iid)
        return state if len(melted) == len(state.melted) else state._replace(melted=frozenset(melted))

    def initial(self, state):
        return self.settle(self.State(*state, melted=frozenset(), held=frozenset(), lamps=self.lamp_start,
                                     buckets=frozenset(), valves=frozenset(), inlets=frozenset()))

    def is_sealed(self, state, sid):
        """Behind ice (§1) or under water (P2 §9.4): neither the player nor a box can pass."""
        iid = self.sealed_by.get(sid)
        return (iid is not None and iid not in state.melted) or self.water.is_submerged(state, sid)

    def moves(self, state):
        for move, nxt in self.L.legacy_moves(state):
            if move[0] == 'traverse' and (self.is_sealed(state, move[1]) or self.is_sealed(state, move[2])):
                continue
            if move[0] == 'box' and len(move) == 6 and (self.is_sealed(state, move[4]) or self.is_sealed(state, move[5])):
                continue
            yield move, self.settle(nxt)
        for trail, (room, _plate) in sorted(self.trails.items()):
            if state.room == room and trail not in state.held:
                yield ('ring', trail), self.settle(state._replace(held=state.held | {trail}))
        yield from self.lamp_moves(state)
        for bid, (room, _froms, _plat) in sorted(self.buckets.items()):
            if state.room == room and bid in state.buckets:
                yield ('dump', bid), self.settle(state._replace(buckets=state.buckets - {bid}))
        for move, nxt in self.water.moves(state):
            yield move, self.settle(nxt)
