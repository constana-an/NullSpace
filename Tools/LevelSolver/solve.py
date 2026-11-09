#!/usr/bin/env python3
"""Chapter-3 room-graph search. See README.md for the abstraction boundary."""
import argparse
from collections import namedtuple
import json
from pathlib import Path
import sys
import numpy as np

from physical_model import LevelModel, NORMAL, inside, v3
from pose24 import turn
from beam_model import BeamModel, gravity_compatible
from solver_analysis import explore, TooManyStates

State = namedtuple('State', 'room links discovered poses folds cuts boxes')


def pair(a, b):
    return tuple(sorted((a, b)))


def short(value):
    return value.removeprefix('Room_').removeprefix('Socket_')


def format_move(move):
    verb, *args = move
    if verb == 'traverse':
        return f'traverse {short(args[0])}->{short(args[1])}'
    if verb == 'rotate':
        return f'rotate {short(args[0])} {args[1]}'
    if verb in ('fold', 'connect'):
        return f'{verb} {short(args[0])} {short(args[1])}'
    if verb == 'box-via':
        return f'box-via {args[0]} {short(args[1])}->{short(args[2]) if args[2] else "<sealed>"}'
    if verb == 'walk':
        return f'walk {args[0]}->{args[1]}'
    if verb == 'box':
        suffix = f' via {short(args[3])}->{short(args[4])}' if len(args) > 3 else ''
        return f'box {args[0]} {args[1]}->{args[2]}' + suffix
    return f'{verb} {short(args[0])}'


class Level:
    def __init__(self, path_or_dict, sidecar=None):
        self.physical = LevelModel(str(path_or_dict) if isinstance(path_or_dict, Path) else path_or_dict)
        self.raw = self.physical.d
        self.rooms = self.physical.by_id
        self.doors = self.physical.doors
        if len(self.rooms) != len(self.physical.rooms):
            raise ValueError('Duplicate room id')
        for r in self.rooms.values():
            if not np.isfinite(r.size).all() or min(r.size) <= 0 or r.t <= 0:
                raise ValueError(f'{r.rid}: invalid room dimensions')
            if np.count_nonzero(np.abs(r.gravity) > 1e-6) != 1:
                raise ValueError(f'{r.rid}: cell gravity must be axis-aligned')
            if r.axes and (len(r.axes) not in (1, 2) or len(set(r.axes)) != len(r.axes)
                           or any(a not in 'XYZ' or abs(r.gravity['XYZ'.index(a)]) > 1e-6 for a in r.axes)
                           or not np.allclose(r.size, r.size[0]) or not r.ceiling or r.windows):
                raise ValueError(f'{r.rid}: invalid rotatable room')
        self.room_order = list(self.rooms)
        self.room_index = {rid: i for i, rid in enumerate(self.rooms)}
        self.goal = self.raw.get('goal', {}).get('roomId')
        if self.goal not in self.rooms:
            raise ValueError('A known goal.roomId is required')
        if any(r.raw.get('type', 'Room').lower() != 'room' for r in self.rooms.values()):
            raise ValueError('Exterior rooms are not modelled')
        if len(self.doors) != sum(len(r.doors) for r in self.rooms.values()):
            raise ValueError('Duplicate socket id')
        spawn = v3(self.raw['playerSpawn']['position'])
        candidates = [r.rid for r in self.rooms.values() if inside(r, spawn)]
        if len(candidates) != 1:
            raise ValueError(f'Spawn belongs to {len(candidates)} rooms')
        self.start = candidates[0]
        self.abilities = dict(rotate=True, connect=True, fold=False, cut=False)
        self.abilities.update(self.raw.get('abilities') or {})
        self.by_room = {r.rid: tuple(sorted(d.sid for d in r.doors)) for r in self.rooms.values()}
        self.kind = {sid: d.kind.lower() for sid, d in self.doors.items()}
        if any(k not in ('fixed', 'reconfigurable', 'fold', 'cut') for k in self.kind.values()):
            raise ValueError('Unknown socket kind')
        for sid, d in self.doors.items():
            if min(d.w, d.h) <= 0 or d.raw.get('frameThickness', .15) < 0:
                raise ValueError(f'{sid}: invalid door dimensions')
            if d.raw.get('passes', 'Both').lower() not in ('', 'both', 'playeronly', 'objectonly'):
                raise ValueError(f'{sid}: unknown pass rule')
            if self.kind[sid] in ('fold', 'cut') and (not np.isclose(d.w, 2.2) or not np.isclose(d.h, 2.2)
                    or not d.raw.get('powered', True) or d.raw.get('passes', 'Both').lower() not in ('', 'both')
                    or d.raw.get('maxObjectSize', 0) != 0):
                raise ValueError(f'{sid}: invalid Fold/Cut properties')
        self.initial_links, self.initial_folds = set(), []
        used = set()
        for c in self.raw.get('connections') or []:
            a, b = c['a'], c['b']
            if a == b or a not in self.doors or b not in self.doors or a in used or b in used:
                raise ValueError(f'Invalid initial connection {a}, {b}')
            used.update((a, b))
            if 'cut' in (self.kind[a], self.kind[b]) or ((self.kind[a] == 'fold') != (self.kind[b] == 'fold')):
                raise ValueError(f'Invalid kinds in initial connection {a}, {b}')
            if self.kind[a] == 'fold':
                self.initial_folds.append(pair(a, b))
            else:
                self.initial_links.add(pair(a, b))
        self.max_folds = self.raw.get('maxActiveFolds', 1)
        if not 1 <= self.max_folds <= 4 or len(self.initial_folds) > self.max_folds:
            raise ValueError('Invalid maxActiveFolds / initial fold count')
        self.cut_pairs = tuple(pair(c['a'], c['b']) for c in self.raw.get('cuts', []))
        cuts_used = set()
        for a, b in self.cut_pairs:
            if a == b or a not in self.doors or b not in self.doors or any(self.kind[s] != 'cut' or s in cuts_used for s in (a, b)):
                raise ValueError(f'Invalid cut pair {a}, {b}')
            cuts_used.update((a, b))
            da, db = self.doors[a], self.doors[b]
            fa, fb = da.frame(0), db.frame(0)
            separation = (da.room.t + db.room.t) / 2
            if da.room.axes or db.room.axes or not np.allclose(da.room.gravity, db.room.gravity):
                raise ValueError(f'{a}, {b}: Cut rooms must be fixed with equal gravity')
            if (np.linalg.norm(fa['normal'] + fb['normal']) > .001
                    or np.linalg.norm(fa['up'] - fb['up']) > .001
                    or np.linalg.norm(fb['center'] - fa['center'] - fa['normal'] * separation) > .001):
                raise ValueError(f'{a}, {b}: Cut panels must be aligned on touching walls')
        if cuts_used != {s for s in self.doors if self.kind[s] == 'cut'}:
            raise ValueError('Each Cut socket must have exactly one cut pair')
        self.warnings = []
        if sidecar is None:
            path = Path(__file__).parent / 'levels' / (self.raw.get('levelId', '') + '.solver.json')
            sidecar = json.loads(path.read_text()) if path.is_file() else {}
        elif isinstance(sidecar, (str, Path)):
            sidecar = json.loads(Path(sidecar).read_text())
        self.sidecar = sidecar
        self.objects = {o['id']: o for o in self.raw.get('objects', [])}
        if len(self.objects) != len(self.raw.get('objects', [])):
            raise ValueError('Duplicate box id')
        if any(o.get('type', 'Box').lower() != 'box' or o.get('size', 1) <= 0 for o in self.objects.values()):
            raise ValueError('Objects must be positive-sized boxes')
        self.box_ids = tuple(sorted(self.objects))
        self.spots, self.start_spots = {}, []
        unknown = set(sidecar.get('boxSpots', {})) - set(self.objects)
        if unknown:
            raise ValueError(f'Unknown sidecar boxes: {sorted(unknown)}')
        for bid in self.box_ids:
            obj = self.objects[bid]
            entry = sidecar.get('boxSpots', {}).get(bid)
            if entry is None:
                center = v3(obj['position']) + np.array([0, obj.get('size', 1) / 2, 0])
                entry = {'start': 'authored', 'spots': {'authored': {'room': obj['roomId'], 'center': center.tolist()}}}
                self.warnings.append(f'{bid}: no sidecar; frozen at authored position (no settling/pushing physics)')
            if entry['start'] not in entry['spots']:
                raise ValueError(f'{bid}: unknown start spot')
            self.start_spots.append(entry['start'])
            self.spots[bid] = entry['spots']
            for spot, data in entry['spots'].items():
                if data.get('room') not in self.rooms or v3(data['center']).shape != (3,) or not np.isfinite(v3(data['center'])).all():
                    raise ValueError(f'{bid}:{spot}: invalid room / center')
        self.sources = {}
        for room in self.rooms.values():
            for f in room.raw.get('fixtures', []):
                source = f if f.get('type', '').lower() == 'sensor' else f.get('plate')
                if source:
                    self.sources[source['id']] = tuple(source.get('powers') or [])
        for pid, data in sidecar.get('plates', {}).items():
            if 'powers' in data:
                self.sources[pid] = tuple(data['powers'])
            if pid not in self.sources:
                raise ValueError(f'Unknown plate {pid}')
            for ref in data.get('spots', []):
                bid, spot = ref.split(':', 1)
                if bid not in self.spots or spot not in self.spots[bid]:
                    raise ValueError(f'Unknown plate spot {ref}')
        for spots in self.spots.values():
            for data in spots.values():
                for pid in data.get('plates', []):
                    if pid not in self.sources:
                        raise ValueError(f'Unknown plate {pid}')
        for source, targets in self.sources.items():
            if any(t not in self.doors or self.kind[t] in ('fold', 'cut') for t in targets):
                raise ValueError(f'{source}: invalid power target')
        self.controlled = frozenset(t for targets in self.sources.values() for t in targets)
        self.beams = BeamModel(self.physical, self.box_geometry)
        self.has_beams = any(r.raw.get('apertures') for r in self.rooms.values())
        self.visibility_cache = {}
        self.frame_cache = {}
        self.collision_cache = {}
        self.power_cache = {}
        self.ch2 = None
        if sidecar.get('model') == 'ch2':
            if set(self.box_ids) - sidecar.get('boxSpots', {}).keys():
                raise ValueError('ch2 requires explicit boxSpots for every box')
            from ch2_model import Ch2Model
            self.ch2 = Ch2Model(self)

    def edges(self, state):
        return state.links | frozenset(state.folds) | state.cuts

    def partners(self, state):
        return {a: b for edge in self.edges(state) for a, b in (edge, edge[::-1])}

    def box_geometry(self, placements):
        boxes = []
        for bid, spot in zip(self.box_ids, placements):
            data = self.spots[bid][spot]
            # Loose boxes stay in the cell/world when the shell turns.
            c = self.rooms[data['room']].pos + v3(data['center'])
            half = self.objects[bid].get('size', 1) / 2
            boxes.append(('solid', bid, c - half, c + half, None))
        return boxes

    def visible(self, rid, poses):
        key = rid, poses
        if key not in self.visibility_cache:
            room = self.rooms[rid]
            visible = set()
            if room.windows and not room.axes:
                for r, pose in zip(self.physical.rooms, poses):
                    r.pose = pose
                # Reuse the legacy claim/guard geometry, including rotated blockers.
                boxes = [b for r in self.rooms.values() for b in r.boxes()]
                self.physical.lo = np.array([b[2] for b in boxes])
                self.physical.hi = np.array([b[3] for b in boxes])
                self.physical.kind = np.array([0 if b[0] == 'solid' else 1 if b[0] == 'glass' else 2 for b in boxes])
                for sid, door in self.doors.items():
                    if door.room is room:
                        continue
                    if self.physical.visible(room, door, False):
                        visible.add(sid)
                    elif self.physical.visible(room, door, True):
                        warning = f'AMBIGUOUS gaze {rid}->{sid} at poses {poses}: treated as hidden'
                        if warning not in self.warnings:
                            self.warnings.append(warning)
            self.visibility_cache[key] = frozenset(visible)
        return self.visibility_cache[key]

    def enter(self, state):
        return state._replace(discovered=state.discovered | frozenset(self.by_room[state.room]) | self.visible(state.room, state.poses))

    def initial(self):
        from pose24 import initial
        poses = tuple(initial(r.rotation) if r.axes else 0 for r in self.rooms.values())
        discovered = frozenset(s for s, d in self.doors.items() if d.raw.get('discovered'))
        state = self.enter(State(self.start, frozenset(self.initial_links), discovered, poses,
                                 tuple(self.initial_folds), frozenset(), tuple(self.start_spots)))
        if self.ch2:
            from ch2_model import Ch2State
            state = Ch2State(*state, tuple(frozenset() for _ in self.box_ids), self.ch2.player_start)
            state = self.ch2.settle(state, [])
        return state

    def frame(self, state, sid):
        d = self.doors[sid]
        pose = state.poses[self.room_index[d.room.rid]]
        key = sid, pose
        if key not in self.frame_cache:
            self.frame_cache[key] = d.frame(pose)
        return self.frame_cache[key]

    def powered(self, state):
        key = state.poses, self.edges(state), state.cuts, state.boxes
        if key not in self.power_cache:
            lit = self.beams.lit(*key) if self.has_beams else frozenset()
            active = set(lit)
            for bid, spot in zip(self.box_ids, state.boxes):
                active.update(self.spots[bid][spot].get('plates', []))
                for pid, data in self.sidecar.get('plates', {}).items():
                    if f'{bid}:{spot}' in data.get('spots', []):
                        active.add(pid)
            if self.ch2:
                active = {pid for pid in active if pid not in self.ch2.plate_frames or self.ch2.plate_up(state, pid)}
            powered = {s for s, d in self.doors.items() if self.kind[s] in ('fold', 'cut')
                       or (s not in self.controlled and d.raw.get('powered', True))}
            powered.update(t for pid in active for t in self.sources.get(pid, ()))
            self.power_cache[key] = frozenset(powered)
        return self.power_cache[key]

    def traversable(self, state, a, b, body='player', size=0, moving_box=None):
        if self.ch2:
            if body == 'player':
                return self.replay(state, ('traverse', a, b)).accepted
            return (self.ch2.pass_reason(state, a, b, body, size) is None
                    and not self.ch2.exit_blockers(state, b, moving_box))
        powered = self.powered(state)
        if a not in powered or b not in powered:
            return False
        d = self.doors[a]
        pose = state.poses[self.room_index[d.room.rid]]
        if not d.departable(pose):
            return False
        for sid in (a, b):
            raw = self.doors[sid].raw
            rule = raw.get('passes', 'Both').lower()
            if (body == 'player' and rule == 'objectonly') or (body == 'object' and rule == 'playeronly'):
                return False
            limit = raw.get('maxObjectSize', 0)
            if body == 'object' and limit > 0 and size > limit + .0001:
                return False
        # Runtime redirects incompatible gravity; incompatibility does not reject
        # arrival. Use the runtime's 5 cm exit-box shrink. Box auto-nudging is
        # conservatively rejected: the room abstraction cannot plan a free nudge.
        target = self.frame(state, b)
        center = target['center'] - target['normal'] * (target['thickness'] / 2 + .5)
        half = (np.abs(target['right']) * max(target['w'] / 2 - .05, .01)
                + np.abs(target['up']) * max(target['h'] / 2 - .05, .01) + np.abs(target['normal']) * .45)
        room = self.doors[b].room
        target_pose = state.poses[self.room_index[room.rid]]
        key = room.rid, target_pose
        if key not in self.collision_cache:
            self.collision_cache[key] = room.boxes(target_pose)
        connected = self.partners(state)
        for kind, name, lo, hi, sid in self.collision_cache[key] + self.box_geometry(state.boxes):
            if name == moving_box or (kind == 'membrane' and sid in connected and sid in powered and connected[sid] in powered):
                continue
            if np.all(center - half < hi - 1e-6) and np.all(center + half > lo + 1e-6):
                return False
        return True

    def replay(self, state, move):
        """Ch2 scene replay, including failed attempts; Reset is never a BFS edge."""
        if not self.ch2:
            raise ValueError('Replay requires model: ch2')
        return self.ch2.attempt(state, move)

    def moves(self, state):
        if self.ch2:
            yield from self.ch2.transitions(state)[0]
        else:
            yield from self.legacy_moves(state)

    def legacy_moves(self, state, graph_only=False):
        partners = self.partners(state)
        if not graph_only:
            for a in self.by_room[state.room]:
                b = partners.get(a)
                if b and self.traversable(state, a, b):
                    yield ('traverse', a, b), self.enter(state._replace(room=self.doors[b].room.rid))
            room = self.rooms[state.room]
            if self.abilities['rotate']:
                i = self.room_index[state.room]
                for axis in room.axes:
                    for direction in (1, -1):
                        poses = list(state.poses)
                        poses[i] = turn(poses[i], axis, direction)
                        yield ('rotate', state.room, axis + ('+' if direction == 1 else '-')), self.enter(state._replace(poses=tuple(poses)))
        for verb, kind in (('connect', 'reconfigurable'), ('fold', 'fold')):
            if not self.abilities[verb]:
                continue
            for a in self.by_room[state.room]:
                if self.kind[a] != kind:
                    continue
                for b in sorted(state.discovered):
                    if b == a or self.kind[b] != kind or partners.get(a) == b:
                        continue
                    if verb == 'connect':
                        da, db = self.doors[a].raw, self.doors[b].raw
                        if not da.get('enabled', True) or not db.get('enabled', True) or da.get('type', 'Standard') != db.get('type', 'Standard'):
                            continue
                        if any(s in partners and self.kind[partners[s]] != 'reconfigurable' for s in (a, b)):
                            continue
                        links = frozenset(e for e in state.links if a not in e and b not in e) | {pair(a, b)}
                        yield (verb, a, b), state._replace(links=links)
                    else:
                        folds = tuple(e for e in state.folds if a not in e and b not in e)
                        folds = (folds + (pair(a, b),))[-self.max_folds:]
                        yield (verb, a, b), state._replace(folds=folds)
        if self.abilities['cut']:
            for edge in self.cut_pairs:
                if edge in state.cuts:
                    continue
                local = [s for s in edge if self.doors[s].room.rid == state.room]
                if local:
                    yield ('cut', local[0]), state._replace(cuts=state.cuts | {edge})
        if graph_only:
            return
        for i, (bid, old) in enumerate(zip(self.box_ids, state.boxes)):
            if self.spots[bid][old]['room'] != state.room:
                continue
            for new, data in sorted(self.spots[bid].items()):
                if new == old:
                    continue
                placements = list(state.boxes)
                placements[i] = new
                if data['room'] == state.room:
                    yield ('box', bid, old, new), state._replace(boxes=tuple(placements))
                elif self.raw.get('objectTraversal'):
                    for a in self.by_room[state.room]:
                        b = partners.get(a)
                        if (b and self.doors[b].room.rid == data['room']
                                and self.traversable(state, a, b, moving_box=bid)
                                and self.traversable(state, a, b, 'object', self.objects[bid].get('size', 1), moving_box=bid)):
                            yield ('box', bid, old, new, a, b), self.enter(state._replace(room=data['room'], boxes=tuple(placements)))


def parse_forbid(spec, level):
    parts = spec.split(':')
    verb = parts[0].lower()
    if verb == 'box-via':
        if len(parts) not in (2, 3):
            raise ValueError('Use box-via:SOCKET or box-via:BOX:SOCKET')
        if short(parts[-1]) not in {short(s) for s in level.doors}:
            raise ValueError(f'Unknown socket: {parts[-1]}')
        if len(parts) == 3 and parts[1] not in level.box_ids:
            raise ValueError(f'Unknown box: {parts[1]}')
        return lambda move: (move[0] == 'box-via' and (len(parts) == 2 or move[1] == parts[1])
                             and short(parts[-1]) in {short(s) for s in move[2:4] if s}) or (
                             move[0] == 'box' and len(move) == 6 and (len(parts) == 2 or move[1] == parts[1])
                             and short(parts[-1]) in {short(s) for s in move[4:6]})
    if verb not in ('traverse', 'rotate', 'fold', 'cut', 'connect', 'box'):
        raise ValueError(f'Unknown forbidden verb: {spec}')
    if verb == 'rotate' and len(parts) > 1:
        if len(parts) != 3 or parts[2].upper() not in ('X', 'Y', 'Z'):
            raise ValueError('Use rotate:ROOM:AXIS')
        if short(parts[1]) not in {short(r) for r in level.rooms}:
            raise ValueError(f'Unknown room: {parts[1]}')
    elif len(parts) > (2 if verb in ('cut', 'box') else 3):
        raise ValueError(f'Invalid forbid: {spec}')
    elif len(parts) > 1:
        names = level.box_ids if verb == 'box' else level.doors
        if any(short(s) not in {short(n) for n in names} for s in parts[1:]):
            raise ValueError(f'Unknown socket / box: {spec}')

    def matches(move):
        if move[0] != verb and not (verb == 'box' and move[0] == 'box-via'):
            return False
        if len(parts) == 1:
            return True
        if verb == 'rotate':
            return short(move[1]) == short(parts[1]) and move[2][0] == parts[2].upper()
        sockets = move[1:3] if verb in ('fold', 'connect', 'traverse') else move[1:2]
        if verb == 'cut':
            sockets = next(e for e in level.cut_pairs if move[1] in e)
        return all(short(s) in {short(n) for n in sockets} for s in parts[1:])
    return matches


def manual_flags(level, solution):
    state, last_arrival, flags = level.initial(), None, []
    for step, move in enumerate(solution, 1):
        if level.ch2:
            outcome = level.replay(state, move)
            next_state = outcome.state
            if move[0] in ('box', 'box-via'):
                flags.append({'step': step, 'reason': 'declared pushing path and push side: robot review required'})
            if move[0] == 'walk':
                flags.append({'step': step, 'reason': 'declared player exit-anchor path: robot review required'})
            if move[0] == 'rotate':
                flags.append({'step': step, 'reason': 'player rotation safety band and doorway occupancy: manual review'})
            if any('arrival' in e or 'nudge' in e for e in outcome.events):
                flags.append({'step': step, 'reason': 'ideal box landing/nudge snapshot: contact and timing require robot review'})
        else:
            next_state = next(ns for mv, ns in level.moves(state) if mv == move)
        if move[0] == 'traverse':
            last_arrival = move[2]
            a, b = move[1:]
            if not gravity_compatible(level.frame(state, a), level.frame(state, b), level.doors[a].room.gravity, level.doors[b].room.gravity):
                flags.append({'step': step, 'reason': 'gravity-first arrival: trajectory/landing requires manual review'})
        if move[0] == 'fold':
            removed = [e for e in state.folds if e not in next_state.folds]
            flags.append({'step': step, 'reason': 'fold occupancy ignored: manual review'})
            if last_arrival and any(last_arrival in e for e in removed):
                flags.append({'step': step, 'reason': f'unfolds last arrival panel {last_arrival}: manual review'})
        state = next_state
    return flags


def analyze(level, max_solutions=None, cap=None, forbid=None):
    predicate = parse_forbid(forbid, level) if forbid else lambda move: False

    rejected_by_state = {}

    class Filtered:
        goal = level.goal
        initial = level.initial

        @staticmethod
        def moves(state):
            if level.ch2:
                accepted, rejected = level.ch2.transitions(state, predicate)
                rejected_by_state[state] = rejected
                return accepted
            return ((mv, ns) for mv, ns in level.moves(state) if not predicate(mv))

    start, order, succ, dist, back = explore(Filtered(), cap)
    shortest = back.get(start)
    # The shortest-path DAG supports exact counts even when listing is limited.
    counts = {}
    for state in sorted(back, key=back.get):
        counts[state] = 1 if back[state] == 0 else sum(counts[ns] for _, ns in succ[state] if back.get(ns) == back[state] - 1)
    solutions = []
    if shortest is not None:
        stack = [(start, [])]
        while stack and (max_solutions is None or len(solutions) < max_solutions):
            state, path = stack.pop()
            if state.room == level.goal:
                solutions.append(path)
                continue
            for mv, ns in reversed(succ[state]):
                if back.get(ns) == back[state] - 1:
                    stack.append((ns, path + [mv]))
    ids = {st: i for i, st in enumerate(order)}
    dead = [st for st in order if st not in back]
    frontier = {}
    for state in order:
        if state not in back:
            continue
        for move, ns in succ[state]:
            if ns not in back:
                key = state.room, move
                row = frontier.setdefault(key, dict(room=state.room, move=format_move(move), earliest_step=dist[state] + 1,
                                                   transitions=0, example_from=ids[state], example_to=ids[ns],
                                                   example_from_state=state_json(state)))
                row['transitions'] += 1
    result = dict(start=level.start, goal=level.goal, initial_state=state_json(start),
                pose_rooms=level.room_order, box_ids=level.box_ids,
                states=len(order), complete=True, solvable=shortest is not None,
                shortest_length=shortest, shortest_solution_count=counts.get(start, 0),
                solutions=[[format_move(m) for m in sol] for sol in solutions],
                solutions_truncated=len(solutions) < counts.get(start, 0),
                manual_review=[dict(solution=i + 1, flags=manual_flags(level, sol)) for i, sol in enumerate(solutions)],
                dead_state_count=len(dead), dead_states=[dict(id=ids[s], **state_json(s)) for s in dead],
                death_frontier=list(frontier.values()), warnings=list(level.warnings))
    if level.ch2:
        result['model'] = 'ch2'
        result['rejections'] = [dict(state=ids[st], move=format_move(row['action']),
                                     **{k: v for k, v in row.items() if k != 'action'})
                                for st, rows in rejected_by_state.items() for row in rows]
    return result


def state_json(state):
    result = dict(room=state.room, links=sorted(state.links), discovered=sorted(state.discovered), poses=state.poses,
                folds=state.folds, cuts=sorted(state.cuts), boxes=state.boxes)
    if hasattr(state, 'disarmed'):
        result.update(disarmed=[sorted(s) for s in state.disarmed], player=state.player)
    return result


def report(result):
    print(f"start={result['start']} goal={result['goal']} states={result['states']}")
    print(f"solvable={result['solvable']} shortest={result['shortest_length']} shortest-solutions={result['shortest_solution_count']}")
    for i, solution in enumerate(result['solutions'], 1):
        print(f'  #{i}: ' + ' | '.join(solution))
        for flag in result['manual_review'][i - 1]['flags']:
            print(f"    step {flag['step']}: {flag['reason']}")
    if result['solutions_truncated']:
        print('  solution listing truncated by --max-solutions (count is exact)')
    print(f"dead-states={result['dead_state_count']}")
    for row in result['death_frontier']:
        print(f"  death frontier: step {row['earliest_step']} in {row['room']}: {row['move']} ({row['transitions']} transitions; state {row['example_from']}->{row['example_to']})")
    for warning in result['warnings']:
        print('  model note: ' + warning)


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('level')
    parser.add_argument('--forbid', action='append', default=[], help='Repeat for independent what-if analyses')
    parser.add_argument('--max-solutions', type=int, default=None, help='Default: list every shortest solution')
    parser.add_argument('--cap', type=int)
    parser.add_argument('--json', dest='output')
    args = parser.parse_args(argv)
    if (args.cap is not None and args.cap < 1) or (args.max_solutions is not None and args.max_solutions < 0):
        parser.error('cap must be positive; max-solutions must be nonnegative')
    try:
        level = Level(args.level)
        result = analyze(level, args.max_solutions, args.cap)
        report(result)
        result['forbid_results'] = {}
        for spec in args.forbid:
            other = analyze(level, args.max_solutions, args.cap, spec)
            result['forbid_results'][spec] = other
            print(f'--forbid {spec}:')
            report(other)
        if args.output:
            Path(args.output).write_text(json.dumps(result, indent=2) + '\n')
        return 0 if result['solvable'] and all(r['solvable'] for r in result['forbid_results'].values()) else 3
    except TooManyStates as exc:
        result = dict(complete=False, states=exc.args[0], solvable=None, error='State cap reached; solvability and dead states are unknown')
        if args.output:
            Path(args.output).write_text(json.dumps(result, indent=2) + '\n')
        print(result['error'], file=sys.stderr)
        return 2
    except (ValueError, KeyError, OSError) as exc:
        print(f'Invalid input: {exc}', file=sys.stderr)
        return 2


if __name__ == '__main__':
    sys.exit(main())
