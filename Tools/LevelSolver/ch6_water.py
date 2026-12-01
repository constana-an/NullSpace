"""Chapter 6 P2 §9.8 the water part of the room-graph solver (used by ch6_model.Ch6Model).

State: valves = frozenset of valves turned away from their start, inlets = frozenset of inlets switched from their start.
A transfer is instantaneous here (one move), so "refused while it moves" needs no state.

Reach inside a room (the room abstraction does not know where in a room the player stands): the highest surface
reachable by steps of at most CLIMB — fixture tops and platform tops at their current stops, plus the total height of the
room's boxes as one more lift — ignoring horizontal gaps. A handle can be used when some eye point, anywhere in the room
up to a jump above that surface with the body clear of solids, is within 2.5 m of it with a free line. This
over-estimates what a player can do, except that it does not remember a place reached earlier with another water level
(no handle here needs that: the valve is not in reach from any place that needs a float). A room with a ceiling hatch
counts as reachable everywhere (one can fall onto anything).

Reflections: a calm pool (full, no open inlet) of the player's room; eyes on the reachable surfaces (standing, and at
half and full jump height), the same folded path as WaterSystem.FindReflected / SocketGazeDiscovery.FindReflectedSocket.
Sampled (grid), so it proves what it finds and is evidence, not proof, for what it does not find.
"""
import numpy as np

from check_ch5 import g, v3
from check_ch6_snow import bounds_at_offset
from check_ch6_water import POOL_HANDLE_SIZE, pool_hatches

# What a player can climb, not what levels may rely on (1.0 m): the capsule's round bottom catches the edge at the apex and
# is lifted on. Measured 2026-12-01 in PlayMode at 60 steps/s, four approaches: 1.40 m up, 1.45 m not; apex 1.15 m.
CLIMB = 1.45
JUMP = 1.15
EYE = 1.65
BODY = 0.3           # a little under the capsule radius
REACH = 2.5
RANGE = 40.0


class WaterModel:
    def __init__(self, level):
        self.L = level
        self.pools, self.valves, self.inlets, self.hatch_pool, self.float_pool = {}, {}, {}, {}, {}
        for r in level.raw.get('rooms') or []:
            rid = r['roomId']
            for p in r.get('pools') or []:
                self.pools[p['id']] = (rid, p)
                for sid in pool_hatches(r, p):
                    self.hatch_pool[sid] = p['id']
                for f in p.get('floats') or []:
                    self.float_pool[f] = p['id']
            for v in r.get('poolValves') or []:
                self.valves[v['id']] = (rid, v)
            for n in r.get('poolInlets') or []:
                self.inlets[n['id']] = (rid, n)
        self.valve_of = {pid: vid for vid, (_rid, v) in self.valves.items() for pid in v['pools']}
        self.handle_cache, self.reflection_cache = {}, {}

    # ---- water

    def is_full(self, state, pid):
        vid = self.valve_of.get(pid)
        if vid is None:
            return True
        starts_full = self.valves[vid][1]['full'] == pid
        return starts_full != (vid in state.valves)

    def is_calm(self, state, pid):
        return self.is_full(state, pid) and not any(
            n['pool'] == pid and bool(g(n, 'open', True)) != (nid in state.inlets)
            for nid, (_rid, n) in self.inlets.items())

    def is_submerged(self, state, sid):
        pid = self.hatch_pool.get(sid)
        return pid is not None and self.is_full(state, pid)

    # ---- geometry of a room with its platforms where they stand now

    def _platforms(self, state, rid):
        out = []
        for pid, (room, p) in self.L.ch6.platforms.items():
            if room == rid:
                out.append((pid, self.L.ch6.platform_stop(state, pid), p))
        return out

    def _key(self, state, rid):
        return rid, state.poses, state.boxes, tuple((pid, stop) for pid, stop, _ in self._platforms(state, rid))

    def _surfaces(self, state, rid):
        """Local (lo, hi) boxes one can stand on: fixtures and platforms, plus the floor."""
        room = self.L.rooms[rid]
        size = np.asarray(room.size, float)
        out = [(np.array([-size[0] / 2, -1, -size[2] / 2]), np.array([size[0] / 2, 0, size[2] / 2]))]
        for _kind, _name, lo, hi, _sid in room.fixture_boxes():
            out.append((np.asarray(lo, float) - room.pos, np.asarray(hi, float) - room.pos))
        for _pid, stop, p in self._platforms(state, rid):
            out.append(bounds_at_offset(p, p['stops'][stop]))
        return out

    def top_reach(self, state, rid):
        """Height (room-local) of the highest reachable surface."""
        tops = sorted(float(hi[1]) for _lo, hi in self._surfaces(state, rid))
        raw = next(r for r in self.L.raw['rooms'] if r['roomId'] == rid)
        if any(str(d.get('wall', '')).lower() == 'ceiling' for d in raw.get('doors') or []):
            return tops[-1]
        best = 0.0
        spawn = v3((self.L.raw.get('playerSpawn') or {}).get('position')) - self.L.rooms[rid].pos
        size = np.asarray(self.L.rooms[rid].size, float)
        if abs(spawn[0]) <= size[0] / 2 and abs(spawn[2]) <= size[2] / 2 and 0 <= spawn[1] <= size[1]:
            best = float(spawn[1])
        lift = sum(float(g(o, 'size', 1.0)) for o in self.L.raw.get('objects') or [])
        for top in tops:
            if top <= best + CLIMB + lift + 1e-6:
                best = max(best, top)
        return best

    def _solids(self, state, rid):
        """World boxes (lo, hi, kind) as physical_model.ray_hits wants them, platforms of the room included."""
        boxes = [b for room in self.L.physical.rooms for b in room.boxes(state.poses[self.L.room_index[room.rid]])]
        boxes += self.L.box_geometry(state.boxes)
        pos = self.L.rooms[rid].pos
        for pid, stop, p in self._platforms(state, rid):
            lo, hi = bounds_at_offset(p, p['stops'][stop])
            boxes.append(('solid', pid, lo + pos, hi + pos, None))
        lo = np.array([b[2] for b in boxes], float)
        hi = np.array([b[3] for b in boxes], float)
        kinds = np.array([0 if b[0] == 'solid' else 1 if b[0] == 'glass' else 2 for b in boxes])
        return lo, hi, kinds

    def _rays(self, solids, origins, dirs, lengths):
        physical = self.L.physical
        saved = [getattr(physical, k, None) for k in ('lo', 'hi', 'kind')]
        physical.lo, physical.hi, physical.kind = solids
        try:
            parts = [physical.ray_hits(origins[i:i + 4000], dirs[i:i + 4000], lengths[i:i + 4000])
                     for i in range(0, len(origins), 4000)]
        finally:
            physical.lo, physical.hi, physical.kind = saved
        return [np.concatenate(x) for x in zip(*parts)]

    def can_use(self, state, rid, position):
        key = self._key(state, rid), tuple(position)
        if key not in self.handle_cache:
            self.handle_cache[key] = self._can_use(state, rid, np.asarray(position, float))
        return self.handle_cache[key]

    def _can_use(self, state, rid, handle):
        room = self.L.rooms[rid]
        half = POOL_HANDLE_SIZE / 2
        top = self.top_reach(state, rid) + EYE + JUMP
        size = np.asarray(room.size, float)
        step = 0.2
        xs = np.arange(max(-size[0] / 2 + BODY, handle[0] - REACH - half), min(size[0] / 2 - BODY, handle[0] + REACH + half) + step / 2, step)
        zs = np.arange(max(-size[2] / 2 + BODY, handle[2] - REACH - half), min(size[2] / 2 - BODY, handle[2] + REACH + half) + step / 2, step)
        ys = np.append(np.arange(EYE, top, step), top)
        ys = ys[np.abs(ys - handle[1]) <= REACH + half]
        eyes = np.array([(x, y, z) for x in xs for y in ys for z in zs])
        if not len(eyes):
            return False
        # The nearest point of the handle (it is what the crosshair has to touch), and its centre.
        clear = np.ones(len(eyes), bool)
        for lo, hi in self._surfaces(state, rid):
            clear &= ~((eyes[:, 0] + BODY > lo[0]) & (eyes[:, 0] - BODY < hi[0]) & (eyes[:, 2] + BODY > lo[2])
                       & (eyes[:, 2] - BODY < hi[2]) & (eyes[:, 1] - EYE < hi[1] - 1e-3) & (eyes[:, 1] + 0.15 > lo[1]))
        eyes = eyes[clear]
        solids = self._solids(state, rid)
        for target in (np.clip(eyes, handle - half, handle + half), np.repeat(handle[None], len(eyes), axis=0)):
            d = target - eyes
            length = np.linalg.norm(d, axis=1)
            ok = (length > 1e-3) & (length <= REACH + (half if target is not None and np.allclose(target, handle) else 0.0))
            if not ok.any():
                continue
            solid, membrane, _glass = self._rays(solids, eyes[ok] + room.pos, d[ok] / length[ok, None], length[ok] - 1e-3)
            if (~solid & ~membrane).any():
                return True
        return False

    # ---- reflections

    def reflected(self, state, rid):
        seen = set()
        for pid, (room, _pool) in self.pools.items():
            if room == rid and self.is_calm(state, pid):
                key = self._key(state, rid), pid
                if key not in self.reflection_cache:
                    self.reflection_cache[key] = frozenset(
                        sid for sid, door in self.L.doors.items()
                        if door.room.rid != rid and self._reflects(state, rid, pid, door))
                seen |= self.reflection_cache[key]
        return seen

    def eyes(self, state, rid, step=0.3):
        """World eye points over every reachable surface (standing, half and full jump)."""
        room, reach = self.L.rooms[rid], self.top_reach(state, rid)
        size, surfaces = np.asarray(room.size, float), self._surfaces(state, rid)
        out = []
        for x in np.arange(-size[0] / 2 + 0.35, size[0] / 2 - 0.34, step):
            for z in np.arange(-size[2] / 2 + 0.35, size[2] / 2 - 0.34, step):
                h = max(float(hi[1]) for lo, hi in surfaces if lo[0] <= x <= hi[0] and lo[2] <= z <= hi[2])
                if h <= reach + 1e-6:
                    out += [(x, h + EYE + dy, z) for dy in (0.0, JUMP / 2, JUMP)]
        return np.array(out) + room.pos

    def _reflects(self, state, rid, pid, door):
        room = self.L.rooms[rid]
        pool = self.pools[pid][1]
        surface = room.pos[1] + v3(pool['center'])[1] + float(pool['fullLevel'])
        centre, half = v3(pool['center']) + room.pos, v3(pool['size']) / 2
        for r, pose in zip(self.L.physical.rooms, state.poses):
            r.pose = pose
        targets, frame = self.L.physical.target_points(door, True)
        normal = frame['normal']
        if targets[:, 1].max() <= surface:
            return False
        eyes = self.eyes(state, rid)
        eyes = eyes[eyes[:, 1] > surface + 0.01]
        if not len(eyes):
            return False
        E = np.repeat(eyes, len(targets), axis=0)
        virtual = E * np.array([1.0, -1.0, 1.0]) + np.array([0.0, 2 * surface, 0.0])
        D = np.tile(targets, (len(eyes), 1)) - virtual
        D /= np.linalg.norm(D, axis=1)[:, None]
        facing = D @ normal
        with np.errstate(divide='ignore', invalid='ignore'):
            t = ((frame['center'] - virtual) @ normal) / facing
            s = (surface - virtual[:, 1]) / D[:, 1]
        bounce = virtual + D * np.where(np.isfinite(s), s, 0.0)[:, None]
        stop = t - s - frame['thickness'] - 0.05
        ok = ((np.abs(facing) > 1e-3) & (D[:, 1] > 1e-4) & (s > 0) & (t < RANGE) & (stop > 0)
              & (np.abs(bounce[:, 0] - centre[0]) <= half[0]) & (np.abs(bounce[:, 2] - centre[2]) <= half[2]))
        if not ok.any():
            return False
        E, D, bounce, stop = E[ok], D[ok], bounce[ok], stop[ok]
        leg = bounce - E
        length = np.linalg.norm(leg, axis=1)
        solids = self._solids(state, rid)
        s1, m1, g1 = self._rays(solids, E, leg / length[:, None], length - 0.01)
        s2, m2, g2 = self._rays(solids, bounce, D, stop)
        return bool((~s1 & ~m1 & ~s2 & ~m2 & (g1 | g2)).any())

    # ---- moves

    def moves(self, state):
        for vid, (rid, valve) in sorted(self.valves.items()):
            if state.room == rid and self.can_use(state, rid, v3(valve['position'])):
                yield ('valve', vid), state._replace(valves=state.valves ^ {vid})
        for nid, (rid, inlet) in sorted(self.inlets.items()):
            if state.room == rid and self.can_use(state, rid, v3(inlet['position'])):
                yield ('inlet', nid), state._replace(inlets=state.inlets ^ {nid})
