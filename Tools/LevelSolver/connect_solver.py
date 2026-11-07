#!/usr/bin/env python3
"""Abstract CONNECT-only solver prototype (phase 0 of the level solvability checker, ChallengeLevels_Plan section 4).

Model (mirrors RoomGraph.Connect, GDD v1.1 section 2):
  * sockets belong to rooms; red = Reconfigurable, fixed = Fixed;
  * partner map (symmetric); a player can traverse socket s if partner[s] exists;
  * discovered sockets: all sockets of a room the player has stood in, plus those the room's windows 'see'
    (optimistic: the player always looks);
  * connect(s, t): s in the player's room and red, t discovered, red, in another room (or the same room if allow_self),
    t != s, not already partners; the old partners of s and t must not be Fixed; applying it removes both old links.
  * goal: the player stands in the goal room.
The state is (room, frozenset(links), frozenset(discovered)). Reports shortest solutions, state counts and dead states.
No rotation, no objects, no power (those come in later phases)."""
import sys, json, itertools
from collections import deque

class Level:
    def __init__(self, rooms, sockets, init_links, sees, start, goal, allow_self=False):
        self.rooms = rooms                       # list of room ids
        self.sockets = sockets                   # {sid: (room, 'red'|'fixed')}
        self.init_links = init_links             # list of (a, b)
        self.sees = sees                         # {room: set(sids visible via windows)}
        self.start, self.goal, self.allow_self = start, goal, allow_self
        self.by_room = {r: {s for s, v in sockets.items() if v[0] == r} for r in rooms}

    def departable(self, s):
        v = self.sockets[s]
        return v[2] if len(v) > 2 else True   # HighWall / CeilingHatch doors are arrival-only (GDD v1.1 section 2.2)

    def initial(self):
        links = frozenset(frozenset(l) for l in self.init_links)
        return self.enter(self.start, links, frozenset())

    def enter(self, room, links, disc):
        disc = disc | frozenset(self.by_room[room]) | frozenset(self.sees.get(room, ()))
        return (room, links, disc)

    def partner(self, links, s):
        for l in links:
            if s in l:
                (o,) = [x for x in l if x != s] or [s]
                return o
        return None

    def moves(self, st):
        room, links, disc = st
        for s in self.by_room[room]:
            p = self.partner(links, s)
            if p is not None and self.departable(s):
                yield ('go', s, p), self.enter(self.sockets[p][0], links, disc)
        for s in self.by_room[room]:
            if self.sockets[s][1] != 'red':
                continue
            for t in disc:
                if t == s or self.sockets[t][1] != 'red':
                    continue
                if self.sockets[t][0] == room and not self.allow_self:
                    continue
                if frozenset((s, t)) in links:
                    continue
                ps, pt = self.partner(links, s), self.partner(links, t)
                if ps is not None and self.sockets[ps][1] == 'fixed':
                    continue
                if pt is not None and self.sockets[pt][1] == 'fixed':
                    continue
                nl = {l for l in links if s not in l and t not in l}
                nl.add(frozenset((s, t)))
                yield ('connect', s, t), (room, frozenset(nl), disc)

    def solve(self):
        s0 = self.initial()
        seen = {s0: None}
        order = [s0]
        dq = deque([s0])
        goals = []
        while dq:
            st = dq.popleft()
            if st[0] == self.goal:
                goals.append(st)
                continue
            for mv, ns in self.moves(st):
                if ns not in seen:
                    seen[ns] = (st, mv)
                    order.append(ns)
                    dq.append(ns)
        # reverse reachability for dead states
        succ = {}
        for st in order:
            succ[st] = [] if st[0] == self.goal else [ns for _, ns in self.moves(st)]
        good = set(g for g in order if g[0] == self.goal)
        changed = True
        rev = {}
        for a, ns in succ.items():
            for b in ns:
                rev.setdefault(b, []).append(a)
        dq = deque(good)
        while dq:
            b = dq.popleft()
            for a in rev.get(b, ()):
                if a not in good:
                    good.add(a)
                    dq.append(a)
        dead = [st for st in order if st not in good]
        def path(st):
            p = []
            while seen[st] is not None:
                prev, mv = seen[st]
                p.append(mv)
                st = prev
            return p[::-1]
        best = min((path(g) for g in goals), key=len) if goals else None
        return dict(states=len(order), solvable=bool(goals), dead=len(dead), best=best,
                    n_connect=(sum(1 for m in best if m[0] == 'connect') if best else None),
                    n_goal_states=len(goals), dead_states=dead, seen=seen, path=path)

def describe(level, res, show_dead=0):
    print(f"states={res['states']} dead={res['dead']} ({100*res['dead']/max(1,res['states']):.0f}%) solvable={res['solvable']}")
    if res['best']:
        print(f"shortest: {len(res['best'])} actions, {res['n_connect']} connects")
        for m in res['best']:
            print("   ", m)
    for st in res['dead_states'][:show_dead]:
        print("  dead:", st[0], sorted(tuple(sorted(l)) for l in st[1]))
