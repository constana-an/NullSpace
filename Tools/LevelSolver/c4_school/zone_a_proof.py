#!/usr/bin/env python3
"""Zone A proof tool (Level_C4_School, 5F): aim table + room-graph search with aiming and re-entry.

`solve.py` does not model *aiming*: it lets the player FOLD from any panel of the current room and CUT any cut panel of
the current room. Zone A's design depends on two aim facts, which this tool computes from the same box geometry the
solver and the gaze sampler use (`physical_model`), following `Rooms/SocketAim.cs` / `FoldController` / `CutInteraction`:

  * a socket is *aimable* from its room if some standing / jumping eye position in that room has a crosshair ray that
    meets the socket's doorway plane within (width / 2 + 0.3, height / 2 + 0.3) of its centre, closer than the verb's
    range (FOLD 20 m, CUT 3 m), with no collider on the ray up to (distance - wall thickness - 0.05) — any solid,
    glass or membrane box counts (Physics.Raycast with all layers);
  * eye positions: a 0.1 m (default) grid over the room's floor, capsule radius 0.35 / height 1.8 / eye 1.65, standing
    and at two jump heights (eye 2.2, 2.75 = jump apex 1.1 m); a position is valid if its capsule overlaps no solid box
    of the room (fixtures included). Standing on blocks is not sampled: zone A has no block that low (<= 1.0 m) except
    the 504 crates (1.2 m, not climbable).

The search then removes every FOLD whose source panel and every CUT whose local panel is not aimable from its room
(AIM_RULES), and optionally adds the master §4 return route: a player who dropped through the 503 floor cut without the
light walks 403 -> G4 -> Q4 -> shaft -> Q5 and drops the 1.5 m ledge back into G5 (move 'return G5', cost 1).

  python3 Tools/LevelSolver/c4_school/zone_a_proof.py            # aim table + all zone A experiments
  python3 Tools/LevelSolver/c4_school/zone_a_proof.py --aim-step 0.05
"""
import argparse
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))

import solve  # noqa: E402
from physical_model import LevelModel  # noqa: E402

ROOT = HERE.parent.parent.parent
LEVEL = ROOT / 'Assets/_Project/Data/Levels/Level_C4_School.json'
ZONE_ROOMS = ('Room_501', 'Room_502', 'Room_503', 'Room_504', 'Room_G5', 'Room_T5')
AIM_MARGIN = 0.3                    # SocketAim.AimMargin
RANGE = {'fold': 20.0, 'cut': 3.0}  # FoldController.AimRange, CutInteraction.MaxDistance
RADIUS, HEIGHT, EYE, JUMP = 0.35, 1.8, 1.65, 1.1
SCOPE = dict(zone='A', goal=None, exits=['503_cF'], powered=[], unpowered=[], assume_links=[], assume_cuts=[],
             assume_beams=[], goal_poses=[], goal_light=['503_cF'])
RETURN_ROOM = 'Room_G5'
ZONE_CUTS = ('Socket_502_cE', 'Socket_503_cF')     # zone A's real (closed at start) cut pairs, one socket each


def src(path):
    """A level source for LevelModel / solve.Level: a JSON dict (e.g. gen_c4_school.build()[0]) or a path."""
    return path if isinstance(path, dict) else str(path)


def generated_level():
    """The level dict straight from the generator (zone modules included), without writing the JSON."""
    import gen_c4_school
    return gen_c4_school.build()[0]


# ------------------------------------------------------------------ aim table
def eye_points(model, room, step):
    """Eye positions (world) the player can reach in `room`: standing cells whose capsule overlaps no solid box of the
    room, flood-filled (4-neighbour, `step` grid) from the cells in front of the room's floor-level wall doors; plus the
    two jump heights above every reachable cell where the raised capsule is still clear."""
    hx, hz = room.size[0] / 2 - RADIUS - 0.01, room.size[2] / 2 - RADIUS - 0.01
    xs = np.unique(np.concatenate([np.arange(-hx, hx + 1e-9, step), [hx]]))
    zs = np.unique(np.concatenate([np.arange(-hz, hz + 1e-9, step), [hz]]))
    solids = [(lo, hi) for kind, _, lo, hi, _ in room.boxes() if kind == 'solid']

    def clear(x, z, lift):
        p = room.pos + np.array([x, lift, z])                  # capsule bottom (floor top + lift)
        lo = p + np.array([-RADIUS, 0.02, -RADIUS])
        hi = p + np.array([RADIUS, HEIGHT, RADIUS])
        return not any(np.all(lo < bh) and np.all(hi > bl) for bl, bh in solids)

    ok = np.array([[clear(x, z, 0.0) for z in zs] for x in xs])
    seen = np.zeros_like(ok)
    stack = []
    for d in room.doors:
        if d.hatch or d.elevation > 0.3:
            continue
        fr = d.frame()
        p = fr['center'] - fr['normal'] * (fr['thickness'] / 2 + RADIUS + 0.1) - room.pos
        i, k = int(np.argmin(np.abs(xs - p[0]))), int(np.argmin(np.abs(zs - p[2])))
        if ok[i, k] and not seen[i, k]:
            seen[i, k] = True
            stack.append((i, k))
    while stack:
        i, k = stack.pop()
        for di, dk in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            a, b = i + di, k + dk
            if 0 <= a < len(xs) and 0 <= b < len(zs) and ok[a, b] and not seen[a, b]:
                seen[a, b] = True
                stack.append((a, b))
    out = []
    for i, k in zip(*np.nonzero(seen)):
        for lift in (0.0, 2.2 - EYE, JUMP):
            if lift == 0.0 or clear(xs[i], zs[k], lift):
                out.append(room.pos + np.array([xs[i], lift + EYE, zs[k]]))
    return np.array(out)


def recess_eyes(room, sids, step):
    """Eyes of a player standing in the recess of the given floor-level wall openings of `room` (an opened cut: the
    capsule centre may be anywhere in the wall thickness and up to the far wall's centre plane)."""
    out = []
    for d in room.doors:
        if d.sid not in sids:
            continue
        fr = d.frame()
        half = fr['w'] / 2 - RADIUS
        for depth in np.arange(-0.5, fr['thickness'] * 2 + 1e-9, step / 2):   # from 0.5 m inside to the far centre plane
            for a in np.arange(-half, half + 1e-9, step):
                base = fr['center'] + fr['normal'] * depth + fr['right'] * a
                floor_y = room.pos[1]
                for lift in (0.0, 2.2 - EYE, JUMP):
                    out.append(np.array([base[0], floor_y + lift + EYE, base[2]]))
    return np.array(out).reshape(-1, 3)


def aim(model, sid, verb, step=0.1, eyes_cache=None, open_cuts=()):
    """(aimable, best_distance, witness_eye, n_eyes) for socket `sid` from its own room. `open_cuts`: cut sockets whose
    panels are treated as cut (no collider) and whose recesses add eye positions."""
    d = model.doors[sid]
    room = d.room
    key = (room.rid, step)
    if eyes_cache is not None and key in eyes_cache:
        eyes = eyes_cache[key]
    else:
        eyes = eye_points(model, room, step)
        if eyes_cache is not None:
            eyes_cache[key] = eyes
    if open_cuts:
        eyes = np.vstack([eyes, recess_eyes(room, set(open_cuts), step)])
    keep = np.array([b[4] not in open_cuts for b in model.boxes], bool)
    fr = d.frame()
    a = np.linspace(-(fr['w'] / 2 + AIM_MARGIN), fr['w'] / 2 + AIM_MARGIN, 11)
    b = np.linspace(-(fr['h'] / 2 + AIM_MARGIN), fr['h'] / 2 + AIM_MARGIN, 11)
    tgts = np.array([fr['center'] + fr['right'] * x + fr['up'] * y for x in a for y in b])
    n = fr['normal']
    best, witness = None, None
    lo_all, hi_all = model.lo, model.hi
    for i in range(0, len(eyes), 200):
        E0 = eyes[i:i + 200]
        E = np.repeat(E0, len(tgts), axis=0)
        T = np.tile(tgts, (len(E0), 1))
        V = T - E
        dist = np.linalg.norm(V, axis=1)
        D = V / dist[:, None]
        denom = D @ n
        ok = denom > 1e-3                                  # looking out through the socket's own wall
        t = ((fr['center'] - E) @ n) / np.where(ok, denom, 1)
        ok &= (t > 0) & (t < RANGE[verb])
        stop = t - fr['thickness'] - 0.05
        ok &= stop > 0
        if not ok.any():
            continue
        E, D, stop, t = E[ok], D[ok], stop[ok], t[ok]
        hull_lo = np.minimum(E.min(axis=0), tgts.min(axis=0)) - 1e-6
        hull_hi = np.maximum(E.max(axis=0), tgts.max(axis=0)) + 1e-6
        mask = np.all(lo_all <= hull_hi, axis=1) & np.all(hi_all >= hull_lo, axis=1) & keep
        for j in range(0, len(E), 4000):
            solid, mem, glass = model.ray_hits(E[j:j + 4000], D[j:j + 4000], stop[j:j + 4000], mask)
            free = ~(solid | mem | glass)
            if free.any():
                k = np.flatnonzero(free)
                m = k[np.argmin(t[j:j + 4000][k])]
                if best is None or t[j + m] < best:
                    best, witness = float(t[j + m]), E[j + m]
    return best is not None, best, witness, len(eyes)


def aim_table(path=LEVEL, step=0.1):
    """{socket: (verb, room, aimable, best distance, witness eye, eye count)} for every fold / cut socket of zone A."""
    model = LevelModel(src(path))
    cache = {}
    rows = {}
    opened = {s for c in model.d.get('cuts', []) if c.get('open') for s in (c['a'], c['b'])}
    for sid, d in sorted(model.doors.items()):
        kind = d.kind.lower()
        if d.room.rid not in ZONE_ROOMS or kind not in ('fold', 'cut') or sid in opened:
            continue
        ok, dist, wit, n = aim(model, sid, kind, step, cache)
        rows[sid] = (kind, d.room.rid, ok, dist, wit, n)
    return rows


def hood_worst_case(path=LEVEL, step=0.1):
    """503_fH from 503 with the partition cut open: the hole adds standing positions and removes the panels."""
    model = LevelModel(src(path))
    return aim(model, 'Socket_503_fH', 'fold', step, None, open_cuts=('Socket_502_cE', 'Socket_503_cW'))


def aim_rules(table):
    """Sockets that may not be the source of a FOLD / the local panel of a CUT (not aimable from their room)."""
    return frozenset(sid for sid, row in table.items() if not row[2])



# ------------------------------------------------------------------ portal clearance and exit boxes (Issue #43)
def _zone_doors(rooms):
    """portal_clearance._candidate_doors restricted to `rooms` (the full-level audit takes minutes; the search only
    ever departs from zone A's rooms, and the exit cut is a real opening)."""
    import portal_clearance as pc
    full = pc._candidate_doors

    def only(level, model):
        return (d for d in full(level, model) if d.room.rid in rooms)
    return pc, full, only


def apply_physical_filter(level, rooms=ZONE_ROOMS):
    """portal_clearance.apply_physical_filter (= solve.py --physical-doors), profiled for `rooms` only."""
    pc, full, only = _zone_doors(set(rooms))
    pc._candidate_doors = only
    try:
        return pc.apply_physical_filter(level, level.raw)
    finally:
        pc._candidate_doors = full


def clearance_rows(path=LEVEL):
    """portal_clearance.table rows for zone A's teleport doors (departable poses only)."""
    pc, full, only = _zone_doors(set(ZONE_ROOMS))
    pc._candidate_doors = only
    try:
        return pc.table(LevelModel(src(path)).d)
    finally:
        pc._candidate_doors = full


def exit_box_free(path, sid):
    """(free, blockers): is the arrival exit box of socket `sid` (GetExitBox shrunk 5 cm, as solve.py checks it)
    clear of every collider of its room (walls, fixtures, glass; this socket's own membrane aside)?"""
    import physical_model as pm
    model = LevelModel(src(path))
    d = model.doors[sid]
    centre, half = pm.exit_box(d.frame())
    hits = [name for kind, name, lo, hi, s in d.room.boxes()
            if s != sid and np.all(centre - half < hi - 1e-6) and np.all(centre + half > lo + 1e-6)]
    return not hits, hits


# ------------------------------------------------------------------ search with aim rules and re-entry
def make_level(blocked=frozenset(), return_route=False, zone_reset=False, path=LEVEL, physical=True):
    """A zone-A solve.Level whose moves follow the aim rules. Options live in `level.zone_a` and may be changed between
    runs (`configure`); the expensive gaze / light caches are kept. `physical` (default on, = solve.py
    `--physical-doors`): departures through doors that portal_clearance.py finds blocked by a neighbour are refused."""
    level = solve.Level(src(path), zone_scope=dict(SCOPE), zone_reset=zone_reset)
    if physical:
        apply_physical_filter(level)
    base = level.legacy_moves
    scope = level.scope_rooms
    level.zone_a = dict(blocked=frozenset(blocked), return_route=return_route)

    def moves(state, graph_only=False):
        opts = level.zone_a
        if opts['return_route'] and state.room not in scope:
            # Dropped through the floor cut without the light (not a goal): walk back round to the Q5 ledge -> G5.
            yield ('return', RETURN_ROOM), level.enter(state._replace(room=RETURN_ROOM))
            return
        for mv, ns in base(state, graph_only):
            if mv[0] in ('fold', 'cut') and mv[1] in opts['blocked']:
                continue
            yield mv, ns

    level.legacy_moves = moves
    return level


def configure(level, blocked=None, return_route=None, zone_reset=None):
    if blocked is not None:
        level.zone_a['blocked'] = frozenset(blocked)
    if return_route is not None:
        level.zone_a['return_route'] = return_route
    if zone_reset is not None:
        level.zone_reset = zone_reset
    return level


def run(level, forbid=None, max_solutions=20):
    return solve.analyze(level, max_solutions=max_solutions, forbid=forbid)


def dead_families(result):
    """Dead states grouped by (room, folds, cuts): the zone-A part of the state (discovery and the always-open
    doorways aside)."""
    fam = {}
    for d in result['dead_states']:
        key = (solve.short(d['room']), tuple('/'.join(solve.short(s) for s in f) for f in d['folds']),
               tuple('/'.join(solve.short(s) for s in c) for c in d['cuts'] if any(s in ZONE_CUTS for s in c)))
        fam[key] = fam.get(key, 0) + 1
    return fam


def report(title, res, families=False):
    print(f'-- {title}')
    print(f"   states={res['states']} solvable={res['solvable']} shortest={res['shortest_length']} "
          f"solutions={res['shortest_solution_count']} dead={res['dead_state_count']}")
    for i, s in enumerate(res['solutions'][:6], 1):
        print(f'   #{i}: ' + ' | '.join(s))
    if res.get('zone_reset'):
        print(f"   zone-reset: states-without-reset={res['states_without_zone_reset']} "
              f"dead-without-reset={res['dead_without_zone_reset_count']} "
              f"recoverable-by-reset={res['recoverable_by_zone_reset_count']}")
    for row in res['death_frontier']:
        print(f"   death frontier: step {row['earliest_step']} in {solve.short(row['room'])}: {row['move']} "
              f"({row['transitions']} transitions)")
    if families and res['dead_state_count']:
        for key, n in sorted(dead_families(res).items()):
            print(f'   dead family: room={key[0]} folds={list(key[1])} cuts={list(key[2])}  ({n} states)')


EXPERIMENTS = ('fold', 'cut', 'cut:502_cE', 'cut:503_cF', 'fold:502_fH', 'fold:502_fL', 'fold:503_fL',
               'traverse:502_cE')


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('--aim-step', type=float, default=0.1)
    ap.add_argument('--level', default=str(LEVEL))
    ap.add_argument('--generated', action='store_true', help='use gen_c4_school.build() instead of the JSON file')
    args = ap.parse_args(argv)
    if args.generated:
        args.level = generated_level()
    table = aim_table(args.level, args.aim_step)
    print(f'== aim table (eye grid {args.aim_step} m; reachable standing + jump eyes; SocketAim rules)')
    for sid, (verb, rid, ok, dist, wit, n) in table.items():
        w = '' if wit is None else f' e.g. eye ({wit[0]:.2f}, {wit[1]:.2f}, {wit[2]:.2f})'
        print(f'  {sid:18s} {verb:4s} from {solve.short(rid):4s} {"AIMABLE" if ok else "not aimable":11s}'
              f'{"" if dist is None else f" nearest {dist:.2f} m"}{w}  [{n} eyes]')
    blocked = aim_rules(table)
    print(f'  AIM_RULES (never a FOLD source / never CUT from its own room): {sorted(blocked)}')
    ok, dist, wit, n = hood_worst_case(args.level, args.aim_step)
    print(f'  Socket_503_fH with the partition cut open (panels gone, eyes also in the hole): '
          f'{"AIMABLE" if ok else "not aimable"} [{n} eyes]')

    level = make_level(blocked, path=args.level)
    print('\n== 1. zone A with the aim rules (no return route, no zone reset)')
    report('baseline', run(level), families=True)
    for spec in EXPERIMENTS:
        report(f'--forbid {spec}', run(level, spec, 3))

    print('\n== 2. without the aim rules (= plain solve.py; what the 503 display board prevents)')
    configure(level, blocked=frozenset())
    report('baseline, no aim rules', run(level, None, 4))
    report('--forbid cut:502_cE, no aim rules', run(level, 'cut:502_cE', 4))

    print('\n== 3. aim rules + return route (master §4: drop -> 403 -> G4 -> Q4 -> shaft -> Q5 ledge -> G5)')
    configure(level, blocked=blocked, return_route=True)
    report('baseline + return', run(level, None, 4), families=True)

    print('\n== 4. aim rules + return route + zone reset')
    configure(level, zone_reset=True)
    report('baseline + return + zone reset', run(level, None, 2), families=True)
    return 0


if __name__ == '__main__':
    sys.exit(main())
