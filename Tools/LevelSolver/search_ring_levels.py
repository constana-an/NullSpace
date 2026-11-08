#!/usr/bin/env python3
"""Ring-constrained random search for 1B-2 THE RELAY (C1B design, 2026-11-07).

Generator (all abstract; physical feasibility is checked later by physical_model.py on the real JSON):
  * n rooms on a ring around an open courtyard, ring order S, R1, ..., with the exit X at a random ring position >= 2;
  * every room has 2 red doors (X has 1-2); each door faces the courtyard ('court', can be seen across it) or the
    outside ('out', can never be seen through a window); departable with p = 0.65 (else HighWall / CeilingHatch);
  * initial links only along ring edges (room i <-> room i+1), each edge present with p = 0.6 — the 'relay chain';
  * sight: S has the atrium window and sees every court door of the non-adjacent rooms; ring room i sees the court
    doors of rooms at ring distance >= 2 with p = 0.5; nobody sees an 'out' door.
Ring constraint / acceptance:
  * solvable, 3-5 connects, 8-14 actions, 15-60 % dead states;
  * the optimal solution visits >= 3 ring rooms besides S and X, in ring order (the relay);
  * at least one FATAL connect at step <= 4 on an optimal path that cuts an initial ring link before its far room
    was entered ('closing / cutting the ring too early');
  * at least one recoverable connect detour costing +2..+6 (the recovery path).
Mode v2 (gen_chutes): ring edges are Fixed one-way chutes (35 %), initial red links through outward doors (40 %)
or gaps; every room has exactly one red courtyard door. Fewer red doors -> the exact solver stays tractable.
Usage: python3 search_ring_levels.py [seed] [trials] [n_rooms] [v1|v2]"""
import os, sys, random, collections
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from connect_solver import Level  # noqa: E402
from solver_analysis import analyze, death_frontier, fmt_move, TooManyStates  # noqa: E402
CAP = 6000


def gen(rnd, n):
    ring = ['S'] + [f'R{i}' for i in range(1, n - 1)]
    xpos = rnd.randrange(2, n)            # exit position on the ring
    ring.insert(xpos, 'X')
    ring = ring[:n]
    socks, face = {}, {}
    for r in ring:
        k = rnd.choice([1, 2]) if r == 'X' else 2
        for i in range(k):
            sid = f"{r.lower()}{i + 1}"
            socks[sid] = (r, 'red', rnd.random() < 0.65)
            face[sid] = 'court' if rnd.random() < 0.5 else 'out'
    socks['s1'] = ('S', 'red', True)
    links, used = [], set()
    for i in range(n):
        a, b = ring[i], ring[(i + 1) % n]
        if rnd.random() < 0.6:
            fa = [s for s in socks if socks[s][0] == a and s not in used]
            fb = [s for s in socks if socks[s][0] == b and s not in used]
            if fa and fb:
                x, y = rnd.choice(fa), rnd.choice(fb)
                links.append((x, y)); used |= {x, y}
    sees = {}
    for i, r in enumerate(ring):
        vis = set()
        for j, o in enumerate(ring):
            d = min((i - j) % n, (j - i) % n)
            if d < 2:
                continue
            for s in socks:
                if socks[s][0] == o and face[s] == 'court' and (r == 'S' or rnd.random() < 0.5):
                    vis.add(s)
        sees[r] = vis
    return ring, socks, face, links, sees


def gen_chutes(rnd, n):
    """v2: ring edges are Fixed one-way chutes, initial red links, or gaps; every room adds one red courtyard door."""
    ring = ['S'] + [f'R{i}' for i in range(1, n - 1)]
    ring.insert(rnd.randrange(2, n), 'X')
    ring = ring[:n]
    socks, face, links = {}, {}, []
    cnt = collections.Counter()

    def new(room, kind, dep, f):
        cnt[room] += 1
        sid = f"{room.lower()}{cnt[room]}"
        socks[sid] = (room, kind, dep)
        face[sid] = f
        return sid
    for r in ring:
        new(r, 'red', rnd.random() < 0.5, 'court')
    socks['s1'] = ('S', 'red', True)
    for i in range(n):
        a, b = ring[i], ring[(i + 1) % n]
        roll = rnd.random()
        if roll < 0.35:      # fixed chute a -> b (departable in a, arrival-only in b)
            x = new(a, 'fixed', True, 'out'); y = new(b, 'fixed', False, 'out'); links.append((x, y))
        elif roll < 0.75:    # initial red link through outward (never visible) doors
            x = new(a, 'red', rnd.random() < 0.6, 'out'); y = new(b, 'red', rnd.random() < 0.6, 'out'); links.append((x, y))
    sees = {}
    for i, r in enumerate(ring):
        vis = set()
        for j, o in enumerate(ring):
            d = min((i - j) % n, (j - i) % n)
            if d < 2:
                continue
            for sid in socks:
                if socks[sid][0] == o and face[sid] == 'court' and (r == 'S' or rnd.random() < 0.5):
                    vis.add(sid)
        sees[r] = vis
    return ring, socks, face, links, sees


def ring_order_visits(sol, socks, ring):
    rooms = ['S']
    for m in sol:
        if m[0] == 'go':
            rooms.append(socks[m[2]][0])
    inner = [r for r in dict.fromkeys(rooms) if r not in ('S', 'X')]
    idx = [ring.index(r) for r in inner]
    in_order = idx == sorted(idx) or idx == sorted(idx, reverse=True)
    return len(inner), in_order


def evaluate(ring, socks, face, links, sees):
    L = Level(ring, socks, links, sees, 'S', 'X', allow_self=True)
    res = analyze(L, show=False, max_solutions=10, cap=CAP)
    if res['optimal'] is None:
        return None
    nc, na, dp = res['n_connect'], res['optimal'], 100 * res['dead_share']
    if not (3 <= nc <= 5 and 8 <= na <= 14 and 15 <= dp <= 60):
        return None
    nvis, ordered = ring_order_visits(res['solutions'][0], socks, ring)
    if nvis < 3 or not ordered:
        return None
    init = {frozenset(l) for l in links}
    early_cut = False
    for d, room, mv, kind, cost in res['traps']:
        if kind == 'dead' and mv[0] == 'connect' and d <= 4:
            # does the fatal connect cut an initial ring link?
            cut = [l for l in init if (mv[1] in l or mv[2] in l)]
            if cut:
                early_cut = True
    recover = any(kind == 'detour' and mv[0] == 'connect' and 2 <= cost <= 6 for _, _, mv, kind, cost in res['traps'])
    if not (early_cut and recover):
        return None
    return L, res


def main():
    seed = int(sys.argv[1]) if len(sys.argv) > 1 else 1
    trials = int(sys.argv[2]) if len(sys.argv) > 2 else 20000
    n = int(sys.argv[3]) if len(sys.argv) > 3 else 6
    mode = sys.argv[4] if len(sys.argv) > 4 else 'v1'
    generator = gen_chutes if mode == 'v2' else gen
    rnd = random.Random(seed)
    stats = collections.Counter()
    found = []
    for _ in range(trials):
        ring, socks, face, links, sees = generator(rnd, n)
        L = Level(ring, socks, links, sees, 'S', 'X', allow_self=True)
        try:
            res0 = analyze(L, show=False, max_solutions=1, cap=CAP)
        except TooManyStates:
            stats['skipped: > %d states' % CAP] += 1
            continue
        if res0['optimal'] is None:
            stats['unsolvable'] += 1
            continue
        stats[f"connects={res0['n_connect']}"] += 1
        r = evaluate(ring, socks, face, links, sees)  # within CAP (checked above)
        if r:
            found.append((r[1]['dead_share'], ring, socks, face, links, sees, r[1]))
    print(f"seed={seed} trials={trials} n={n} mode={mode}")
    print("  ", dict(sorted(stats.items())))
    print(f"  accepted by the ring constraint: {len(found)}")
    found.sort(key=lambda f: (len(f[6]['solutions']), f[0]))
    for dp, ring, socks, face, links, sees, res in found[:5]:
        print(f"-- ring={ring} dead={100 * dp:.0f}% optimal={res['optimal']} connects={res['n_connect']} "
              f"solutions={len(res['solutions'])} states={res['states']}")
        print("   sockets:", {s: (v[0], 'dep' if v[2] else 'arr', face[s]) for s, v in socks.items()})
        print("   links:", links)
        print("   sees:", {k: sorted(v) for k, v in sees.items() if v})
        print("   best:", " | ".join(fmt_move(m) for m in res['solutions'][0]))


if __name__ == '__main__':
    main()
