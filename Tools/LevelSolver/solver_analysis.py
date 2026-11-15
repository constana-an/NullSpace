#!/usr/bin/env python3
"""Deeper analysis on top of connect_solver.Level (C1B level design, 2026-11-07).

Adds what the paper designs need:
  * forward BFS distances (from the start) and backward distances (to any goal state) for every reachable state;
  * every distinct shortest solution (as action lists);
  * a trap table: for each state on a shortest path and each action available there, whether the action keeps you
    optimal, costs +k actions (recoverable without Reset), or leads to a dead state (Reset needed; cost = actions
    already spent + the move + a fresh optimal run);
  * 'decoy' detection: dead states whose room has no departable door at all;
  * 'burnt' detection: dead states in which some socket that was never discovered lost its only link.

Game rules reminder (RoomGraph.CheckConnect): same-room connects ARE allowed (Level 05's self loop), so designs
should be analysed with allow_self=True; connect_solver keeps False as its default for the old experiments."""
import os, sys
from collections import deque
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from connect_solver import Level  # noqa: E402


class TooManyStates(Exception):
    pass


def explore(level, cap=None):
    s0 = level.initial()
    is_goal = getattr(level, 'is_goal', None) or (lambda st: st[0] == level.goal)
    dist = {s0: 0}
    order = [s0]
    succ = {}
    dq = deque([s0])
    while dq:
        st = dq.popleft()
        if is_goal(st):
            succ[st] = []
            continue
        out = list(level.moves(st))
        succ[st] = out
        for _, ns in out:
            if ns not in dist:
                if cap is not None and len(dist) >= cap:
                    raise TooManyStates(len(dist))
                dist[ns] = dist[st] + 1
                order.append(ns)
                dq.append(ns)
    # backward distances to goal
    rev = {}
    for a, out in succ.items():
        for _, b in out:
            rev.setdefault(b, []).append(a)
    back = {st: 0 for st in order if is_goal(st)}
    dq = deque(back)
    while dq:
        b = dq.popleft()
        for a in rev.get(b, ()):
            if a not in back:
                back[a] = back[b] + 1
                dq.append(a)
    return s0, order, succ, dist, back


def fmt_move(m):
    kind, a, b = m
    return f"go {a}->{b}" if kind == 'go' else f"connect {a}->{b}"


def all_shortest(level, s0, succ, back, limit=200):
    if s0 not in back:
        return []
    out = []

    def rec(st, path):
        if len(out) >= limit:
            return
        if st[0] == level.goal:
            out.append(list(path))
            return
        for mv, ns in succ[st]:
            if back.get(ns, 10 ** 9) == back[st] - 1:
                path.append(mv)
                rec(ns, path)
                path.pop()
    rec(s0, [])
    return out


def analyze(level, name="level", show=True, max_solutions=50, cap=None):
    s0, order, succ, dist, back = explore(level, cap)
    opt = back.get(s0)
    dead = [st for st in order if st not in back]
    sols = all_shortest(level, s0, succ, back, limit=max_solutions)
    # states on some optimal path
    on_opt = {st for st in order if st in back and dist[st] + back[st] == opt}
    traps = []      # (dist_at, state_room, move, outcome, cost)
    for st in sorted(on_opt, key=lambda s: dist[s]):
        if st[0] == level.goal:
            continue
        for mv, ns in succ[st]:
            if ns in back:
                extra = dist[st] + 1 + back[ns] - opt
                if extra > 0:
                    traps.append((dist[st], st[0], mv, 'detour', extra))
            else:
                # Reset: actions spent so far + this move are lost, then a full optimal run
                traps.append((dist[st], st[0], mv, 'dead', dist[st] + 1))
    decoy = sum(1 for st in dead if not any(level.departable(s) for s in level.by_room[st[0]]))
    never = set(level.sockets) - set().union(*[st[2] for st in order]) if order else set()
    res = dict(states=len(order), dead=len(dead), dead_share=len(dead) / max(1, len(order)), optimal=opt,
               solutions=sols, traps=traps, decoy_dead=decoy, on_opt=len(on_opt),
               n_connect=(sum(1 for m in sols[0] if m[0] == 'connect') if sols else None),
               never_discovered=never, dist=dist, back=back, succ=succ, s0=s0, order=order)
    if show:
        report(level, name, res)
    return res


def report(level, name, res):
    print(f"== {name}")
    print(f"states={res['states']}  dead={res['dead']} ({100 * res['dead_share']:.0f}%)  "
          f"dead-in-room-without-exit={res['decoy_dead']}  states-on-optimal-paths={res['on_opt']}")
    if res['optimal'] is None:
        print("UNSOLVABLE")
        return
    print(f"shortest = {res['optimal']} actions, {res['n_connect']} connects; "
          f"distinct shortest solutions = {len(res['solutions'])}")
    for i, sol in enumerate(res['solutions']):
        print(f"  #{i + 1}: " + " | ".join(fmt_move(m) for m in sol))
    if res['never_discovered']:
        print("  sockets never discoverable:", sorted(res['never_discovered']))
    print("  traps / detours from states on optimal paths (step, room, move, outcome, cost):")
    seen = set()
    for d, room, mv, kind, cost in res['traps']:
        key = (room, mv, kind)
        if key in seen:
            continue
        seen.add(key)
        if kind == 'dead':
            print(f"    step {d}: in {room}: {fmt_move(mv):28s} DEAD  (Reset; {cost} actions lost + redo)")
        else:
            print(f"    step {d}: in {room}: {fmt_move(mv):28s} +{cost} actions (recoverable)")


def death_frontier(level, res):
    """Every transition from a live state into a dead state, grouped by (room, move): where the player can make the
    fatal mistake, how early (min actions from the start to the live state) and how many live states allow it."""
    dist, back, succ = res['dist'], res['back'], res['succ']
    groups = {}
    for st in res['order']:
        if st not in back or st[0] == level.goal:
            continue
        for mv, ns in succ[st]:
            if ns not in back:
                key = (st[0], mv)
                g = groups.setdefault(key, [10 ** 9, 0])
                g[0] = min(g[0], dist[st])
                g[1] += 1
    live_moves = sum(len(succ[st]) for st in res['order'] if st in back and st[0] != level.goal)
    fatal = sum(g[1] for g in groups.values())
    return sorted(groups.items(), key=lambda kv: (kv[1][0], kv[0][0])), fatal / max(1, live_moves)


def print_frontier(level, res, limit=40):
    rows, share = death_frontier(level, res)
    print(f"  fatal moves = {100 * share:.0f}% of all moves available in live states; entry points:")
    for (room, mv), (d, n) in rows[:limit]:
        print(f"    earliest step {d:2d}: in {room}: {fmt_move(mv):28s} (fatal in {n} live states)")


def first_moves(level, res):
    """Outcome of every action available in the initial state."""
    s0, succ, back, opt = res['s0'], res['succ'], res['back'], res['optimal']
    rows = []
    for mv, ns in succ[s0]:
        if ns in back:
            rows.append((fmt_move(mv), 'optimal' if 1 + back[ns] == opt else f'+{1 + back[ns] - opt}'))
        else:
            rows.append((fmt_move(mv), 'DEAD'))
    return rows


def random_play_dead_rate(level, res, trials=20000, seed=1):
    """Share of uniformly random action sequences (no Reset, max 40 actions) that fall into a dead state before the
    goal: a crude 'how punishing is it' number to compare designs."""
    import random
    rnd = random.Random(seed)
    succ, back = res['succ'], res['back']
    deadc = goal = 0
    for _ in range(trials):
        st = res['s0']
        for _ in range(40):
            if st[0] == level.goal:
                goal += 1
                break
            if st not in back:
                deadc += 1
                break
            mv, st = rnd.choice(succ[st])
    return deadc / trials, goal / trials
