#!/usr/bin/env python3
"""Room-graph search (chapters 1-5). See README.md for the abstraction boundary; chapter 5 lives in ch5_model.py."""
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
    if verb in ('scale', 'reveal', 'reveal-pass', 'reveal-cross', 'mirror') or (verb == 'rotate' and len(args) == 3):
        from ch5_model import format_move as ch5_format
        return ch5_format(move, short)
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
    if verb == 'ring':
        return f'ring {args[0]}'   # Ch6 P2 §6.6: the footprint bell
    if verb == 'lamp-take':
        return f'lamp-take {args[0]}'   # Ch6 P2 §7.6
    if verb in ('lamp-set', 'lamp-drop'):
        return f'{verb} {args[0]} {args[1]}'
    if verb in ('item-take', 'item-place', 'item-swap', 'spot-aim', 'cue-go'):
        from ch7_model import format_move as ch7_format   # Ch7 carry / stage machinery
        return ch7_format(move)
    if verb == 'box':
        suffix = f' via {short(args[3])}->{short(args[4])}' if len(args) > 3 else ''
        return f'box {args[0]} {args[1]}->{args[2]}' + suffix
    return f'{verb} {short(args[0])}'


class Level:
    def __init__(self, path_or_dict, sidecar=None, zone_scope=None, zone_reset=False):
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
        # Exterior cells (SYS-30) are modelled as walled rooms: reachability through their doors / open doorways is
        # exact, but gaze from them is under-counted (an exterior cell has no walls). Allowed with zones (chapter 4:
        # Level_C4_School's playground) or when the level uses standing doors (chapter 6); anything else is still refused.
        has_standing = any(rm.raw.get('standingDoors') for rm in self.rooms.values())
        for r in self.rooms.values():
            kind = r.raw.get('type', 'Room').lower()
            if kind == 'room':
                continue
            if kind != 'exterior' or (not self.raw.get('zones') and not has_standing):
                raise ValueError('Exterior rooms are not modelled (outside zoned levels)')
        if len(self.doors) != sum(len(r.doors) for r in self.rooms.values()):
            raise ValueError('Duplicate socket id')
        spawn = v3(self.raw['playerSpawn']['position'])
        candidates = [r.rid for r in self.rooms.values() if inside(r, spawn)]
        if len(candidates) != 1:
            raise ValueError(f'Spawn belongs to {len(candidates)} rooms')
        self.start = candidates[0]
        self.abilities = dict(rotate=True, connect=True, fold=False, cut=False, scale=False)
        self.abilities.update(self.raw.get('abilities') or {})
        self.by_room = {r.rid: tuple(sorted(d.sid for d in r.doors)) for r in self.rooms.values()}
        self.kind = {sid: d.kind.lower() for sid, d in self.doors.items()}
        if any(k not in ('fixed', 'reconfigurable', 'fold', 'cut', 'stage') for k in self.kind.values()):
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
            if self.doors[a].standing and b in self.doors[a].standing_sids:
                raise ValueError(f'Invalid initial connection {a}, {b}: front and back of the same standing door')
            used.update((a, b))
            if 'cut' in (self.kind[a], self.kind[b]) or ((self.kind[a] == 'fold') != (self.kind[b] == 'fold')):
                raise ValueError(f'Invalid kinds in initial connection {a}, {b}')
            if c.get('open'):
                raise ValueError(f"Connection {a}, {b} sets 'open', which only cuts pairs use")
            if self.kind[a] == 'fold':
                self.initial_folds.append(pair(a, b))
            else:
                self.initial_links.add(pair(a, b))
        self.max_folds = self.raw.get('maxActiveFolds', 1)
        self.cut_pairs = tuple(pair(c['a'], c['b']) for c in self.raw.get('cuts', []))
        # Ch4 X1: "open": true pairs are open from the start, in every state (initial, zone reset); never a cut action.
        self.open_pairs = frozenset(pair(c['a'], c['b']) for c in self.raw.get('cuts', []) if c.get('open'))
        self._init_zones(zone_scope, zone_reset)
        if not 1 <= self.max_folds <= 4 or (not self.has_zones and len(self.initial_folds) > self.max_folds):
            raise ValueError('Invalid maxActiveFolds / initial fold count')
        if self.has_zones:
            counts = {}
            for a, _ in self.initial_folds:
                zone = self.socket_zone[a]
                counts[zone] = counts.get(zone, 0) + 1
                if counts[zone] > self.zone_cap[zone]:
                    raise ValueError(f'Initial folds in zone {zone} exceed its maxActiveFolds {self.zone_cap[zone]}')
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
            if not path.is_file() and self.raw.get('levelId') == 'Level_C4_School':
                # The school's sidecar is declared per zone module (c4_school/zone_*.py SIDECAR), not in one file;
                # entries for boxes this variant of the level does not have (tests swap zone modules) are dropped.
                from c4_school.sidecar import merged
                sidecar = merged()
                ids = {o['id'] for o in self.raw.get('objects', [])}
                if 'boxSpots' in sidecar:
                    sidecar['boxSpots'] = {k: v for k, v in sidecar['boxSpots'].items() if k in ids}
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
        self.source_room = {}
        for room in self.rooms.values():
            for f in room.raw.get('fixtures', []):
                source = f if f.get('type', '').lower() == 'sensor' else f.get('plate')
                if source:
                    self.sources[source['id']] = tuple(source.get('powers') or [])
                    self.source_room[source['id']] = room.rid
            for slot in room.raw.get('itemSlots') or []:   # Ch7 carry §2.6: an occupied item slot powers its sockets
                self.sources[slot['id']] = tuple(slot.get('powers') or [])
                self.source_room[slot['id']] = room.rid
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
        self.exit_cache, self.depart_cache = {}, {}
        self.power_cache = {}
        self._apply_scope()
        self.ch2 = None
        if sidecar.get('model') == 'ch2':
            if set(self.box_ids) - sidecar.get('boxSpots', {}).keys():
                raise ValueError('ch2 requires explicit boxSpots for every box')
            from ch2_model import Ch2Model
            self.ch2 = Ch2Model(self)
            if self.zone_scope or self.zone_reset:
                raise ValueError('--zone / --zone-reset are not supported with model: ch2 sidecars')
        # Chapter 5 (Ch5_Mechanics_Contract.md section 6): SCALE, ANAMORPH, SHADOW. See ch5_model.py.
        self.ch5 = None
        from ch5_model import has_ch5_data
        if has_ch5_data(self.raw):
            if self.ch2:
                raise ValueError('model: ch2 sidecars do not combine with chapter 5 data')
            from ch5_model import Ch5Model
            self.ch5 = Ch5Model(self)
        from ch6_model import Ch6Model, has_ch6_model
        from ch7_model import Ch7Model, has_ch7_model
        self.ch6 = self.ch7 = None
        if has_ch7_model(self.raw):
            # Chapter 7 (ch7_model.py): carry, prompt book, Stage doors, follow spots; it owns its platforms
            if self.ch2 or self.ch5:
                raise ValueError('chapter 7 data do not combine with ch2 sidecars or chapter 5 data')
            if self.zone_scope or self.zone_reset:
                raise ValueError('--zone / --zone-reset are not supported with chapter 7 data')
            self.ch7 = Ch7Model(self)
            self.physical.opening_cull = True   # exact gaze cull (physical_model._through_openings), 30-room opera
        elif has_ch6_model(self.raw):
            if self.ch2 or self.ch5:
                raise ValueError('chapter 6 ice / footprints do not combine with ch2 or chapter 5 data (P1)')
            self.ch6 = Ch6Model(self)

    # ---- Chapter 4 zones (Ch4_BigLevel_Systems_Design.md section 0; RoomGraph.cs is the reference) ----

    def _init_zones(self, zone_scope, zone_reset):
        zones = self.raw.get('zones') or []
        self.has_zones = bool(zones)
        self.zone_scope = zone_scope
        self.zone_reset = bool(zone_reset)
        self.zone_of_room, self.zone_cap, self.zone_rooms, self.socket_zone = {}, {}, {}, {}
        self.zone_index, self.zone_checkpoints = {}, {}
        if not self.has_zones:
            if zone_scope or zone_reset:
                raise ValueError('--zone / --zone-reset need a level with zones')
            return
        for z in zones:
            zid = z.get('id')
            if not zid or zid in self.zone_index:
                raise ValueError(f'Zone id missing or duplicate: {zid!r}')
            cap = z.get('maxActiveFolds', 1)
            if not 1 <= cap <= 4:
                raise ValueError(f'Zone {zid}: maxActiveFolds {cap} must be in [1, 4]')
            self.zone_index[zid] = len(self.zone_index)
            self.zone_cap[zid] = cap
            self.zone_rooms[zid] = tuple(z.get('rooms') or [])
            self.zone_checkpoints[zid] = list(z.get('checkpoints') or [])
            for rid in self.zone_rooms[zid]:
                if rid not in self.rooms:
                    raise ValueError(f'Zone {zid} names unknown room {rid}')
                if rid in self.zone_of_room:
                    raise ValueError(f'Room {rid} is in zone {self.zone_of_room[rid]} and zone {zid}')
                self.zone_of_room[rid] = zid
        for rid in self.rooms:
            if rid not in self.zone_of_room:
                raise ValueError(f'Room {rid} is in no zone')
        for sid, d in self.doors.items():
            self.socket_zone[sid] = self.zone_of_room[d.room.rid]
        # A cut pair belongs to its explicit zone, else the zone of the room of the pair's (authored) a.
        for c in self.raw.get('cuts', []):
            zone = c.get('zone') or self.socket_zone.get(c['a'])
            if zone not in self.zone_index:
                raise ValueError(f"Cut pair {c['a']}, {c['b']}: unknown zone {zone!r}")
            if c.get('open') and self.zone_of_room[self.doors[c['a']].room.rid] != self.zone_of_room[self.doors[c['b']].room.rid]:
                raise ValueError(f"Open doorway {c['a']}, {c['b']} crosses zones")
            self.socket_zone[c['a']] = self.socket_zone[c['b']] = zone
        if zone_reset:
            for zid, cps in self.zone_checkpoints.items():
                if not cps or cps[0].get('roomId') not in self.zone_rooms[zid]:
                    raise ValueError(f'Zone {zid}: --zone-reset needs a first checkpoint inside the zone')

    def zone_sockets(self, zone):
        return sorted(sid for sid, z in self.socket_zone.items() if z == zone)

    def fold_zone_key(self, edge):
        return self.zone_index[self.socket_zone[edge[0]]]

    def apply_fold(self, folds, a, b):
        """Fold creation order after folding a-b: replaced edges go first, then the oldest-first eviction."""
        if not self.has_zones:
            folds = tuple(e for e in folds if a not in e and b not in e)
            return (folds + (pair(a, b),))[-self.max_folds:]
        zone = self.socket_zone[a]
        folds = [e for e in folds if a not in e and b not in e]
        own = [e for e in folds if self.socket_zone[e[0]] == zone]
        excess = len(own) + 1 - self.zone_cap[zone]
        if excess > 0:
            evicted = set(own[:excess])
            folds = [e for e in folds if e not in evicted]
        folds.append(pair(a, b))
        return self.canonical_folds(folds)

    def canonical_folds(self, folds):
        # Creation order only matters inside a zone, so keep zones grouped (stable): fewer duplicate states.
        return tuple(sorted(folds, key=self.fold_zone_key)) if self.has_zones else tuple(folds)

    def _apply_scope(self):
        self.goal_rooms = {self.goal}
        self.scope_rooms = None
        self.exit_sockets = frozenset()
        self.forced_on = self.forced_off = frozenset()
        self.frozen_boxes = frozenset()
        self.assumed_links, self.assumed_folds, self.assumed_cuts = frozenset(), frozenset(), frozenset()
        self.assumed_beams, self.goal_poses, self.goal_light = (), (), frozenset()
        self.goal_plates = frozenset()
        self.goal_time, self.goal_stars = None, frozenset()
        self.scope_latched = frozenset()
        self.night_goal_box = None
        scope = self.zone_scope
        night = (self.raw.get('sun') or {}).get('night')
        stars = {st['id'] for st in self.raw.get('nightStars') or []}
        if scope:
            for k in ('time', 'stars', 'goal_stars', 'night_goal', 'latched'):
                if scope.get(k) and not night:
                    raise ValueError(f'--{k.replace("_", "-")} needs a level with sun.night')
            if scope.get('time') not in (None, 'Day', 'Night'):
                raise ValueError(f"--time {scope.get('time')}: use day or night")
            for sid in list(scope.get('stars') or ()) + list(scope.get('goal_stars') or ()):
                if sid not in stars:
                    raise ValueError(f'Unknown night star: {sid}')
            self.goal_stars = frozenset(scope.get('goal_stars') or ())
            if scope.get('latched'):
                # --latched: lock sources already latched at the zone start (e.g. the night line starts after the wings,
                # Ch5_Night_Amendment rule C); only sources with "latch": true
                import check_ch5
                sources = {sid for sid, (_, o, _) in check_ch5._sources(self.raw).items() if o.get('latch')}
                for sid in scope['latched']:
                    if sid not in sources:
                        raise ValueError(f"Level '{self.raw.get('levelId')}': --latched {sid} is not a latch source "
                                         f"(latch sources: {sorted(sources)})")
                self.scope_latched = frozenset(scope['latched'])
            if scope.get('night_goal'):
                goal = self.raw.get('nightGoal') or {}
                if not goal.get('roomId'):
                    raise ValueError('--night-goal: the level has no nightGoal')
                self.goal_time = 'Night'
                self.night_goal_box = goal   # the feet must stand inside the box, not just be in its room
        if not scope:
            return
        zone = scope['zone']
        if zone not in self.zone_index:
            raise ValueError(f'Unknown zone: {zone}')
        rooms = set(self.zone_rooms[zone])
        checkpoints = self.zone_checkpoints[zone]
        if not checkpoints or checkpoints[0].get('roomId') not in rooms:
            raise ValueError(f'Zone {zone} has no first checkpoint inside the zone')
        self.start = checkpoints[0]['roomId']
        def resolve(name, universe, what):
            if name in universe:
                return name
            matches = [n for n in universe if short(n) == short(name)]
            if len(matches) != 1:
                raise ValueError(f'Unknown {what}: {name}')
            return matches[0]

        self._apply_goal_conditions(scope, rooms, resolve)
        goal = scope.get('goal') or ((self.raw.get('nightGoal') or {}).get('roomId') if scope.get('night_goal') else None)
        state_goal = bool(self.goal_poses or self.goal_light or self.goal_plates or scope.get('exits') or self.goal_stars)  # exit-only goal: leave through a --zone-exit (README)
        goal = resolve(goal, self.rooms, 'room') if goal else (None if state_goal else self.goal if self.goal in rooms else None)
        if goal is None and not state_goal:
            raise ValueError(f'Level goal {self.goal} is not in zone {zone}: give --zone-goal ROOM')
        if goal is not None and goal not in rooms:
            raise ValueError(f'--zone-goal {goal} is not in zone {zone}')
        self.goal = goal
        self.scope_rooms = frozenset(rooms)
        # None = no room required (only --zone-goal-pose / --zone-goal-light, optionally reached via --zone-exit).
        self.goal_rooms = {goal} if goal else None
        initial_partner = {}
        for edge in self.initial_links | set(self.initial_folds):
            initial_partner.update({edge[0]: edge[1], edge[1]: edge[0]})
        for a, b in self.cut_pairs:
            initial_partner.setdefault(a, b), initial_partner.setdefault(b, a)
        exits = set()
        for sid in scope.get('exits', ()):
            sid = resolve(sid, self.doors, 'socket')
            partner = initial_partner.get(sid)
            if self.doors[sid].room.rid not in rooms or partner is None or self.doors[partner].room.rid in rooms:
                raise ValueError(f'--zone-exit {sid} must be a zone socket whose fixed link / cut partner lies outside zone {zone}')
            exits.add(sid)
        self.exit_sockets = frozenset(exits)
        on = frozenset(resolve(sid, self.doors, 'socket') for sid in scope.get('powered', ()))
        off = frozenset(resolve(sid, self.doors, 'socket') for sid in scope.get('unpowered', ()))
        if on & off:
            raise ValueError(f'--assume lists {sorted(on & off)} as both powered and unpowered')
        self.forced_on, self.forced_off = on, off
        self._apply_assumptions(scope, zone, rooms, resolve)
        self.frozen_boxes = frozenset(i for i, bid in enumerate(self.box_ids)
                                      if self.spots[bid][self.start_spots[i]]['room'] not in rooms)
        # Sockets of the zone controlled by a plate / sensor outside it must be assumed; otherwise they stay unpowered.
        outside = {t for pid, targets in self.sources.items() if self.source_room.get(pid, next(iter(rooms))) not in rooms
                   for t in targets if self.doors[t].room.rid in rooms}
        missing = sorted(outside - on - off)
        if missing:
            self.warnings.append(f'zone {zone}: sockets powered from outside the zone and not named by --assume are '
                                 f'treated as unpowered: {missing}')

    def _apply_goal_conditions(self, scope, rooms, resolve):
        """--zone-goal-pose ROOM:POSE and --zone-goal-light ID (sensor, aperture or socket the light must reach)."""
        from pose24 import ALL24
        poses = []
        for spec in scope.get('goal_poses', ()):
            rid, sep, pose = spec.rpartition(':')
            if not sep or not rid:
                raise ValueError(f'--zone-goal-pose {spec}: use ROOM:POSE (pose index 0-23 or turns like X+,Z+)')
            rid = resolve(rid, self.rooms, 'room')
            if not self.rooms[rid].axes:
                raise ValueError(f'--zone-goal-pose {spec}: {rid} is not rotatable')
            if pose.strip().lstrip('-').isdigit():
                index = int(pose)
            else:
                index = 0
                for t in (x.strip() for x in pose.replace(' ', ',').split(',') if x.strip()):
                    if len(t) != 2 or t[0] not in 'XYZ' or t[1] not in '+-':
                        raise ValueError(f'--zone-goal-pose {spec}: bad turn {t!r}')
                    index = turn(index, t[0], 1 if t[1] == '+' else -1)
            if not 0 <= index < len(ALL24):
                raise ValueError(f'--zone-goal-pose {spec}: pose index must be 0-23')
            poses.append((self.room_index[rid], index))
        self.goal_poses = tuple(poses)
        ids = set()
        sensors = {f['id'] for r in self.rooms.values() for f in r.raw.get('fixtures', [])
                   if f.get('type', '').lower() == 'sensor'}
        apertures = {a['id'] for r in self.rooms.values() for a in r.raw.get('apertures', [])}
        for name in scope.get('goal_light', ()):
            ids.add(resolve(name, sensors | apertures | set(self.doors), 'sensor / aperture / socket'))
        self.goal_light = frozenset(ids)
        plates = {pid for pid in self.sources if pid not in sensors}
        self.goal_plates = frozenset(resolve(name, plates, 'plate') for name in scope.get('goal_plates', ()))

    def _apply_assumptions(self, scope, zone, rooms, resolve):
        """--assume-link A:B, --assume-cut PAIR, --assume-beam ID[@x,y,z] | @x,y,z (zone mode only)."""
        links, folds, cuts = set(), set(), set()
        for spec in scope.get('assume_links', ()):
            a, sep, b = spec.partition(':')
            if not sep:
                raise ValueError(f'--assume-link {spec}: use SOCKET:SOCKET')
            a, b = resolve(a, self.doors, 'socket'), resolve(b, self.doors, 'socket')
            if a == b or any(self.doors[x].room.rid in rooms for x in (a, b)):
                raise ValueError(f'--assume-link {a}:{b}: both sockets must lie outside zone {zone}')
            kinds = {self.kind[a], self.kind[b]}
            if 'cut' in kinds or ('fold' in kinds and kinds != {'fold'}):
                raise ValueError(f'--assume-link {a}:{b}: kinds {sorted(kinds)} cannot be linked (cuts: --assume-cut)')
            (folds if kinds == {'fold'} else links).add(pair(a, b))
        for spec in scope.get('assume_cuts', ()):
            a, sep, b = spec.partition(':')
            a = resolve(a, self.doors, 'socket')
            edge = next((e for e in self.cut_pairs if a in e), None)
            if edge is None or (sep and pair(a, resolve(b, self.doors, 'socket')) != edge):
                raise ValueError(f'--assume-cut {spec}: not a cut pair')
            if self.socket_zone[edge[0]] == zone:
                raise ValueError(f'--assume-cut {spec}: the pair belongs to zone {zone}; cut it in the search instead')
            cuts.add(edge)
        used = [s for e in links | folds for s in e]
        if len(used) != len(set(used)):
            raise ValueError('--assume-link uses a socket twice')
        self.assumed_links, self.assumed_folds, self.assumed_cuts = frozenset(links), frozenset(folds), frozenset(cuts)
        beams = []
        apertures = {a['id']: (r, a) for r in self.rooms.values() for a in r.raw.get('apertures', [])}
        for spec in scope.get('assume_beams', ()):
            name, _, point = spec.partition('@')
            if point:
                try:
                    p = np.array([float(x) for x in point.split(',')])
                except ValueError:
                    p = None
                if p is None or p.shape != (3,):
                    raise ValueError(f'--assume-beam {spec}: point must be @x,y,z (world)')
                beams.append((spec, lambda poses, p=p: p))
            elif name in apertures or any(short(n) == short(name) for n in apertures):
                aid = resolve(name, apertures, 'aperture')
                room, ap = apertures[aid]
                i = self.room_index[room.rid]
                beams.append((spec, lambda poses, room=room, ap=ap, i=i: room.world_point(room.aperture_center(ap), poses[i])))
            else:
                sid = resolve(name, self.doors, 'aperture / socket')
                d = self.doors[sid]
                i = self.room_index[d.room.rid]
                beams.append((spec, lambda poses, d=d, i=i: d.frame(poses[i])['center']))
        self.assumed_beams = tuple(spec for spec, _ in beams)
        if beams:
            self.beams.injected = [f for _, f in beams]
            self.has_beams = True

    def light_reached(self, state):
        if not self.has_beams:
            return frozenset()
        time, factors = self.beam_context(state)
        key = state.poses, self.light_edges(state), state.cuts, state.boxes
        return self.beams.reached(*key, time=time, factors=factors) if factors is not None else self.beams.reached(*key)

    def light_edges(self, state):
        """Edges light can pass: chapter 5 removes links with a concealed or size-locked end (RoomGraph.BlocksLight)."""
        edges = self.edges(state)
        if self.ch7:
            return self.ch7.light_edges(state, edges)
        return self.ch5.light_edges(state, edges) if self.ch5 else edges

    def is_goal(self, state):
        if self.goal_time and state.time != self.goal_time:
            return False
        if self.goal_stars and not self.goal_stars <= state.stars:
            return False
        if self.night_goal_box and not self.feet_in_box(state, self.night_goal_box):
            return False
        if self.goal_poses and any(state.poses[i] != p for i, p in self.goal_poses):
            return False
        if self.goal_light and not self.goal_light <= (self.light_reached(state) | getattr(state, 'latched', frozenset())):
            return False  # a latched source counts as lit (contract §4.4: it keeps powering after the light goes)
        if self.goal_plates and not self.goal_plates <= self.pressed_plates(state):
            return False
        if self.ch6 and not self.ch6.goal_ok(state):
            return False  # Ch6 P2 §8.6: a raised goal needs a raised platform
        if self.scope_rooms is not None and state.room not in self.scope_rooms:
            return True  # left through a --zone-exit door
        if self.goal_rooms is None:
            return not self.exit_sockets  # state goals only: anywhere in the zone, unless an exit is also required
        return state.room in self.goal_rooms

    def feet_in_box(self, state, box):
        """GoalZone semantics (feet inside the box): the player is in box.roomId and some patch reachable from where they
        stand has a standing point inside the box (room-local bottom centre `center`, `size`). Used by --night-goal; the
        day goal stays room-only. Rooms without patches (not modelled by ch5) fall back to the room test."""
        if state.room != box['roomId']:
            return False
        return self.ch5.feet_in_box(state, box) if self.ch5 else True

    def zone_reset_state(self, state, zone):
        """RoomGraph.ResetSockets + the zone's rooms, boxes and player landing; discovery is kept."""
        sockets = set(self.zone_sockets(zone))
        poses = list(state.poses)
        from pose24 import initial as initial_pose
        for rid in self.zone_rooms[zone]:
            room = self.rooms[rid]
            poses[self.room_index[rid]] = initial_pose(room.rotation) if room.axes else 0
        partner = self.partners(state)
        init_partner = {}
        for edge in self.initial_links | set(self.initial_folds):
            init_partner.update({edge[0]: edge[1], edge[1]: edge[0]})
        for sid in sorted(sockets):
            if sid in partner:
                other = partner.pop(sid)
                if partner.get(other) == sid:
                    del partner[other]
        for sid in sorted(sockets):
            other = init_partner.get(sid)
            if other is None:
                continue
            current = partner.get(other)
            if current is not None and current != sid:
                partner.pop(current, None)
                partner.pop(other, None)
            partner[sid], partner[other] = other, sid
        folds = [e for e in self.initial_folds if e[0] in sockets or e[1] in sockets]
        folds += [e for e in state.folds if e[0] not in sockets and e[1] not in sockets and partner.get(e[0]) == e[1]]
        fold_set = set(folds)
        cuts = frozenset(e for e in state.cuts if e[0] not in sockets and e[1] not in sockets) | self.open_pairs
        links = frozenset(pair(a, b) for a, b in partner.items() if a < b and pair(a, b) not in fold_set and pair(a, b) not in cuts)
        boxes = tuple(self.start_spots[i] if self.zone_of_room[self.spots[bid][self.start_spots[i]]['room']] == zone else spot
                      for i, (bid, spot) in enumerate(zip(self.box_ids, state.boxes)))
        landing = self.zone_checkpoints[zone][0]['roomId']
        result = self.enter(state._replace(room=landing, links=links, poses=tuple(poses),
                                           folds=self.canonical_folds(folds), cuts=cuts, boxes=boxes))
        return self.ch5.zone_reset(result, zone) if self.ch5 else result

    def edges(self, state):
        return state.links | frozenset(state.folds) | state.cuts

    def partners(self, state):
        return {a: b for edge in self.edges(state) for a, b in (edge, edge[::-1])}

    def box_geometry(self, placements):
        boxes = []
        for bid, spot in zip(self.box_ids, placements):
            if spot not in self.spots[bid]:  # Circulating boxes have no stationary collision body.
                continue
            data = self.spots[bid][spot]
            # Loose boxes stay in the cell/world when the shell turns.
            c = self.rooms[data['room']].pos + v3(data['center'])
            half = self.objects[bid].get('size', 1) / 2
            boxes.append(('solid', bid, c - half, c + half, None))
        return boxes

    def visible(self, rid, poses):
        key = rid, (self._gaze_poses(rid, poses) if self.ch7 else poses)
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
                    # --zone: only the zone's red / fold sockets can ever be a CONNECT / FOLD target, so discovering any
                    # other socket by gaze cannot change a move; skipping them is a speed-up for big levels.
                    if self.scope_rooms is not None and (door.room.rid not in self.scope_rooms
                                                         or self.kind[sid] not in ('reconfigurable', 'fold')):
                        continue
                    # Chapter 7: the same speed-up (the opera's stage is 14 x 12 x 10 m: gaze to every door took 60 s).
                    if self.ch7 and self.kind[sid] not in ('reconfigurable', 'fold'):
                        continue
                    # Chapter 7 (P2b act 1, 2026-12-09, 30 rooms): exact culls before the ray test. Gaze crosses a pane
                    # of this (fixed) room, so the door must lie beyond the plane of one of its windowed walls, and
                    # within the gaze range of the room's box.
                    if self.ch7 and not self._gaze_possible(room, door, poses):
                        continue
                    if self.physical.visible(room, door, False):
                        visible.add(sid)
                    elif self.physical.visible(room, door, True):
                        warning = f'AMBIGUOUS gaze {rid}->{sid} at poses {poses}: treated as hidden'
                        if warning not in self.warnings:
                            self.warnings.append(warning)
            self.visibility_cache[key] = frozenset(visible)
        return self.visibility_cache[key]

    def _gaze_poses(self, rid, poses):
        """Chapter 7 (2026-12-09, the intermission's cube): the poses the gaze from `rid` can depend on. A ray from the
        room to a red / fold door stays inside the box around the room and those doors' rooms; a rotatable room whose
        bounding sphere (about its pivot, any pose) misses that box can neither block nor carry a target, so its pose is
        dropped from the cache key (exact: the result is the same at every pose of it)."""
        cache = self.__dict__.setdefault('_gaze_rel', {})
        if rid not in cache:
            room = self.rooms[rid]
            pts = [room.pos + np.array([sx * room.size[0] / 2, sy * (room.size[1] + 1), sz * room.size[2] / 2])
                   for sx in (-1, 1) for sy in (0, 1) for sz in (-1, 1)]
            for sid, door in self.doors.items():
                if door.room is not room and self.kind[sid] in ('reconfigurable', 'fold'):
                    r = door.room
                    rad = float(np.linalg.norm(r.size)) / 2 + 1.0
                    c = r.pos + r.pivot
                    pts += [c - rad, c + rad]
            lo, hi = np.min(pts, axis=0), np.max(pts, axis=0)
            keep = []
            for i, r in enumerate(self.physical.rooms):
                if not r.axes:
                    continue
                rad = float(np.linalg.norm(r.size)) / 2 + 1.0
                c = r.pos + r.pivot
                if np.all(c + rad >= lo) and np.all(c - rad <= hi):
                    keep.append(i)
            cache[rid] = tuple(keep)
        keep = cache[rid]
        return tuple(poses[i] for i in keep)

    def _gaze_possible(self, room, door, poses):
        from physical_model import NORMAL, RANGE
        centre = np.asarray(door.frame(poses[self.room_index[door.room.rid]])['center'], float)
        pos, size = np.asarray(room.pos, float), np.asarray(room.size, float)
        lo, hi = pos - np.array([size[0] / 2, 0, size[2] / 2]), pos + np.array([size[0] / 2, size[1], size[2] / 2])
        if np.linalg.norm(np.maximum(np.maximum(lo - centre, centre - hi), 0)) > RANGE + 2.0:   # targets lie within 1.6 m of the centre
            return False
        for w in room.windows:
            n = np.asarray(NORMAL[w.wall], float)
            half = size[0] / 2 if w.wall in ('East', 'West') else size[2] / 2
            if float((centre - pos) @ n) > half:
                return True
        return False

    def enter(self, state):
        seen = frozenset(self.by_room[state.room]) | self.visible(state.room, state.poses)
        if self.ch7:
            # Chapter 7 (P2b act 1, 2026-12-09): only red / Stage sockets' discovery changes a move (CONNECT targets, cue
            # reveal); dropping Fixed ones keeps the visited-room history out of the state (the opera has 30 rooms).
            seen = frozenset(s for s in seen if self.kind[s] != 'fixed')
        if self.ch5 and hasattr(state, 'revealed'):
            seen -= self.ch5.concealed(state)   # a concealed socket is never discovered (RoomGraph.Reveal)
        return state._replace(discovered=state.discovered | seen)

    def initial(self):
        from pose24 import initial
        poses = tuple(initial(r.rotation) if r.axes else 0 for r in self.rooms.values())
        discovered = frozenset(s for s, d in self.doors.items() if d.raw.get('discovered'))
        links, folds = set(self.initial_links), list(self.initial_folds)
        for edge in self.assumed_links | self.assumed_folds:   # --assume-link: replaces the sockets' partners
            links = {e for e in links if not set(e) & set(edge)}
            folds = [e for e in folds if not set(e) & set(edge)]
        links |= self.assumed_links
        folds += sorted(self.assumed_folds)
        state = self.enter(State(self.start, frozenset(links), discovered, poses,
                                 self.canonical_folds(folds), self.open_pairs | self.assumed_cuts, tuple(self.start_spots)))
        if self.ch2:
            from ch2_model import Ch2State
            state = Ch2State(*state, tuple(frozenset() for _ in self.box_ids), self.ch2.player_start)
            state = self.ch2.initial(state)
        if self.ch5:
            state = self.ch5.initial(state)
            if self.zone_scope and self.zone_scope.get('assume_mirrors'):
                state = state._replace(mirrors=self._assumed_mirror_steps(state.mirrors))
            if self.scope_latched:
                state = self.ch5.settle(state._replace(latched=state.latched | self.scope_latched))
        if self.ch6:
            state = self.ch6.initial(state)
        if self.ch7:
            state = self.ch7.initial(state)
        return state

    def _assumed_mirror_steps(self, steps):
        """--assume-mirror ID=YAW (Issue #81): a mirror outside the zone stands at that yaw for the whole search (the
        zone cannot turn it: its cranks are outside). Chapter 5's moon well: zone D at night with M_H fixed."""
        m = self.ch5
        steps = list(steps)
        for spec in self.zone_scope['assume_mirrors']:
            mid, sep, yaw = spec.partition('=')
            try:
                yaw = float(yaw)
            except ValueError:
                sep = ''
            if not sep or mid not in m.mirror_index:
                raise ValueError(f'--assume-mirror {spec}: use MIRROR=YAW with a mirror of the level')
            if self.scope_rooms is not None and m.mirror_raw[mid]['roomId'] in self.scope_rooms:
                raise ValueError(f'--assume-mirror {spec}: {mid} is in zone {self.zone_scope["zone"]}; turn it in the search instead')
            lo, hi = m.mirror_raw[mid]['yawRange']
            if not lo - 1e-6 <= yaw <= hi + 1e-6:
                raise ValueError(f'--assume-mirror {spec}: yaw outside {mid}\'s range [{lo}, {hi}]')
            steps[m.mirror_index[mid]] = m.window_at(mid, yaw)
        return tuple(steps)

    def frame(self, state, sid):
        d = self.doors[sid]
        pose = state.poses[self.room_index[d.room.rid]]
        key = sid, pose
        if key not in self.frame_cache:
            self.frame_cache[key] = d.frame(pose)
        return self.frame_cache[key]

    def beam_context(self, state):
        """(time, room scale factors) the light depends on: ('Day', None) except in chapter 5 levels with a night
        (Ch5_Night_Amendment §4.5: the moon, and per-aperture occlusion by scaled rooms at their current factor)."""
        if self.ch5 and self.ch5.night:
            return state.time, tuple(self.ch5.factor(state, rid) for rid in self.room_order)
        return 'Day', None

    def lit_sensors(self, state):
        time, factors = self.beam_context(state)
        key = state.poses, self.light_edges(state), state.cuts, state.boxes
        if not self.has_beams:
            return frozenset()
        lit = self.beams.lit(*key, time=time, factors=factors) if factors is not None else self.beams.lit(*key)
        if self.ch7 and self.ch7.colour:
            # LightBeamSystem (2026-12-08): sunlight is white, so a sensor that asks for a colour ignores it
            lit = frozenset(s for s in lit if not self.ch7.colour.get(s))
        return lit

    def active_sources(self, state):
        """Lit sensors and pressed plates (each source's own output; latching is on top, see powered)."""
        active = set(self.lit_sensors(state)) | self.pressed_plates(state)
        if self.ch7:
            active |= self.ch7.active_sources(state, frozenset(active))   # Ch7: occupied slots, spot-lit sensors
        if self.scope_rooms is not None:
            # Zone isolation: only plates / sensors inside the zone count; outside influence is assumed.
            active = {pid for pid in active if self.source_room.get(pid, next(iter(self.scope_rooms))) in self.scope_rooms}
        return frozenset(active)

    def powered(self, state):
        key = state.poses, self.light_edges(state), state.cuts, state.boxes
        if self.ch6:
            key = key + (getattr(state, 'held', frozenset()),)   # Ch6 P2 §6.6: footprint replays hold plates
        if self.ch7:
            key = key + self.ch7.power_key(state)
        latched = getattr(state, 'latched', frozenset())
        if latched or (self.ch5 and self.ch5.night):
            key = key + self.beam_context(state) + (latched,)
        if key not in self.power_cache:
            active = set(self.active_sources(state)) | latched
            powered = {s for s, d in self.doors.items() if self.kind[s] in ('fold', 'cut')
                       or (s not in self.controlled and d.raw.get('powered', True))}
            powered.update(t for pid in active for t in self.sources.get(pid, ()))
            if self.ch7:   # act power pins (Ch6 phase 2 §1.1 sockets[].powered)
                on, off = self.ch7.power_override(state)
                powered = (powered | on) - off
            if self.scope_rooms is not None:
                powered.update(s for s, d in self.doors.items() if d.room.rid not in self.scope_rooms)
                powered |= self.forced_on
                powered -= self.forced_off
            self.power_cache[key] = frozenset(powered)
        return self.power_cache[key]

    def pressed_plates(self, state):
        """Plates held down by a box in this state (sidecar spot membership; ch2: the plate faces up)."""
        active = set()
        for bid, spot in zip(self.box_ids, state.boxes):
            if spot not in self.spots[bid]:
                continue
            active.update(self.spots[bid][spot].get('plates', []))
            for pid, data in self.sidecar.get('plates', {}).items():
                if f'{bid}:{spot}' in data.get('spots', []):
                    active.add(pid)
        if self.ch2:
            active = {pid for pid in active if pid not in self.ch2.plate_frames or self.ch2.plate_up(state, pid)}
        if self.ch6:
            active |= self.ch6.held_plates(state)   # Ch6 P2 §6.6
        return frozenset(active)

    def traversable(self, state, a, b, body='player', size=0, moving_box=None):
        if self.ch2:
            if body == 'player':
                return self.replay(state, ('traverse', a, b)).accepted
            return (self.ch2.pass_reason(state, a, b, body, size) is None
                    and not self.ch2.exit_blockers(state, b, moving_box))
        powered = self.powered(state)
        if a not in powered or b not in powered:
            return False
        if not self.socket_enabled(state, a) or not self.socket_enabled(state, b):
            return False   # RoomGraph.IsTraversable (2026-12-08): a disabled end seals the doorway
        if self.ch7 and (a in state.concealed or b in state.concealed):
            return False   # RoomGraph.IsTraversable: nothing passes a concealed end
        d = self.doors[a]
        pose = state.poses[self.room_index[d.room.rid]]
        if self.ch7:
            if not self.ch7.departable(state, a):   # HighWall doors over Block stairs (P2b act 0's foyer stair tops)
                return False
        elif not (self.ch6.departable(state, a) if self.ch6 and body == 'player' else d.departable(pose)):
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
        concealed = state.concealed if self.ch7 else ()
        if self.ch7:
            # Chapter 7: the exit test depends only on these (the BFS asks it ~20 000 times in the opera slice)
            exit_key = (b, moving_box, target_pose, state.boxes,
                        frozenset(s for s in self.by_room[room.rid] if s in connected and s in powered
                                  and connected[s] in powered and s not in concealed))
            if exit_key in self.exit_cache:
                return self.exit_cache[exit_key]
        clear = True
        for kind, name, lo, hi, sid in self.collision_cache[key] + self.box_geometry(state.boxes):
            if name == moving_box or (kind == 'membrane' and sid in connected and sid in powered and connected[sid] in powered
                                      and sid not in concealed):
                continue
            if np.all(center - half < hi - 1e-6) and np.all(center + half > lo + 1e-6):
                clear = False
                break
        if self.ch7:
            self.exit_cache[exit_key] = clear
        return clear

    def replay(self, state, move):
        """Ch2 scene replay, including failed attempts; Reset is never a BFS edge."""
        if not self.ch2:
            raise ValueError('Replay requires model: ch2')
        return self.ch2.attempt(state, move)

    def moves(self, state):
        if self.ch2:
            yield from self.ch2.transitions(state)[0]
        elif self.ch5:
            yield from self.ch5.moves(state)
        elif self.ch6:
            yield from self.ch6.moves(state)
        elif self.ch7:
            yield from self.ch7.moves(state)
        else:
            yield from self.legacy_moves(state)

    def socket_enabled(self, state, sid):
        """The socket's enabled flag now (chapter 7 cues and acts change it; otherwise the authored one)."""
        if self.ch7:
            return sid not in state.disabled
        return self.doors[sid].raw.get('enabled', True)

    def legacy_moves(self, state, graph_only=False):
        partners = self.partners(state)
        if not graph_only:
            for a in self.by_room[state.room]:
                b = partners.get(a)
                if b and self.scope_rooms is not None and self.doors[b].room.rid not in self.scope_rooms and a not in self.exit_sockets:
                    continue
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
                    if self.has_zones and self.socket_zone[a] != self.socket_zone[b]:
                        continue  # RoomGraph OtherZone
                    if verb == 'connect':
                        if self.doors[a].standing and b in self.doors[a].standing_sids:
                            continue
                        da, db = self.doors[a].raw, self.doors[b].raw
                        if not self.socket_enabled(state, a) or not self.socket_enabled(state, b) or da.get('type', 'Standard') != db.get('type', 'Standard'):
                            continue
                        if self.ch7 and (a in state.concealed or b in state.concealed):
                            continue
                        if any(s in partners and self.kind[partners[s]] != 'reconfigurable' for s in (a, b)):
                            continue
                        links = frozenset(e for e in state.links if a not in e and b not in e) | {pair(a, b)}
                        yield (verb, a, b), state._replace(links=links)
                    else:
                        yield (verb, a, b), state._replace(folds=self.apply_fold(state.folds, a, b))
        if self.abilities['cut']:
            for edge in self.cut_pairs:
                if edge in state.cuts:
                    continue
                if self.zone_scope and self.socket_zone[edge[0]] != self.zone_scope['zone']:
                    continue
                local = [s for s in edge if self.doors[s].room.rid == state.room]
                if local:
                    yield ('cut', local[0]), state._replace(cuts=state.cuts | {edge})
        if graph_only:
            return
        for i, (bid, old) in enumerate(zip(self.box_ids, state.boxes)):
            if self.spots[bid][old]['room'] != state.room or i in self.frozen_boxes:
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
                        if self.scope_rooms is not None and data['room'] not in self.scope_rooms and a not in self.exit_sockets:
                            continue
                        if (b and self.doors[b].room.rid == data['room']
                                and self.traversable(state, a, b, moving_box=bid)
                                and self.traversable(state, a, b, 'object', self.objects[bid].get('size', 1), moving_box=bid)):
                            yield ('box', bid, old, new, a, b), self.enter(state._replace(room=data['room'], boxes=tuple(placements)))
        # --zone: only the scoped zone can be reset. After leaving through a --zone-exit without meeting the goal the
        # player stands in another zone, whose reset would land on that zone's checkpoint, outside the model, with no
        # way back (zone C: a reset of L from G1 put the player in the lobby: 88 artefact "dead" states).
        if self.zone_reset and (self.scope_rooms is None or state.room in self.scope_rooms):
            zone = self.zone_of_room[state.room]
            reset = self.zone_reset_state(state, zone)
            if reset != state:
                yield ('zone-reset', zone), reset


def parse_forbid(spec, level):
    parts = spec.split(':')
    verb = parts[0].lower()
    if verb in ('scale', 'reveal', 'mirror') or (verb == 'star' and level.ch5 and level.ch5.night):
        from ch5_model import parse_forbid as ch5_forbid
        return ch5_forbid(parts, level)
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
    if verb == 'ring':   # Ch6 P2 §6.6: ring or ring:TRAIL
        if len(parts) > 2 or (len(parts) == 2 and (not level.ch6 or parts[1] not in level.ch6.trails)):
            raise ValueError('Use ring or ring:TRAIL (a footprints id)')
        return lambda move: move[0] == 'ring' and (len(parts) == 1 or move[1] == parts[1])
    if verb == 'lamp':   # Ch6 P2 §7.6: lamp (every lantern move) or lamp:ID (a lantern or a stand)
        names = set(level.ch6.lamp_ids) | set(level.ch6.stands) if level.ch6 else set()
        if len(parts) > 2 or (len(parts) == 2 and parts[1] not in names):
            raise ValueError('Use lamp or lamp:ID (a lamp id, or a lamp socket id)')
        return lambda move: move[0] in ('lamp-take', 'lamp-set', 'lamp-drop') and (len(parts) == 1 or parts[1] in move[1:])
    if verb == 'dump':   # Ch6 P2 §8.6: dump or dump:BUCKET
        if len(parts) > 2 or (len(parts) == 2 and (not level.ch6 or parts[1] not in level.ch6.buckets)):
            raise ValueError('Use dump or dump:BUCKET (a snow bucket id)')
        return lambda move: move[0] == 'dump' and (len(parts) == 1 or move[1] == parts[1])
    if verb in ('valve', 'inlet'):   # Ch6 P2 §9.8: valve or valve:ID, inlet or inlet:ID
        known = (level.ch6.water.valves if verb == 'valve' else level.ch6.water.inlets) if level.ch6 else {}
        if len(parts) > 2 or (len(parts) == 2 and parts[1] not in known):
            raise ValueError(f'Use {verb} or {verb}:ID (a pool {verb} id)')
        return lambda move: move[0] == verb and (len(parts) == 1 or move[1] == parts[1])
    if verb in ('item', 'cue', 'go', 'spot', 'side'):   # Ch7: item[:ID], cue[:CODE], go, spot[:ID[:AIM]], side
        from ch7_model import parse_forbid as ch7_forbid
        return ch7_forbid(parts, level)
    if verb == 'zone-reset':
        if len(parts) > 2 or (len(parts) == 2 and parts[1] not in level.zone_index):
            raise ValueError('Use zone-reset or zone-reset:ZONE')
        return lambda move: move[0] == 'zone-reset' and (len(parts) == 1 or move[1] == parts[1])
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
            if level.ch5:
                from ch5_model import review_flags
                flags.extend({'step': step, 'reason': r} for r in review_flags(move))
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
    """Chapter 6 heights (ch6_model.set_bound): the main solution with the sure bound, a --forbid proof with the wide one."""
    bounded = getattr(level, 'ch6', None) or getattr(level, 'ch2', None)
    if bounded is None:
        return _analyze(level, max_solutions, cap, forbid)
    bounded.set_bound(forbid is not None)
    try:
        return _analyze(level, max_solutions, cap, forbid)
    finally:
        bounded.set_bound(False)


def _analyze(level, max_solutions=None, cap=None, forbid=None):
    predicate = parse_forbid(forbid, level) if forbid else lambda move: False

    rejected_by_state = {}

    class Filtered:
        goal = level.goal
        initial = level.initial
        is_goal = staticmethod(level.is_goal)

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
            if level.is_goal(state):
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
    if level.zone_reset:
        result.update(zone_reset_analysis(level, start, order, succ, back))
    if level.zone_scope:
        scope = level.zone_scope
        result['zone_scope'] = dict(zone=scope['zone'], rooms=sorted(level.scope_rooms), goal=level.goal,
                                    exits=sorted(level.exit_sockets), assume_powered=sorted(level.forced_on),
                                    assume_unpowered=sorted(level.forced_off), frozen_boxes=[level.box_ids[i] for i in sorted(level.frozen_boxes)],
                                    assume_links=sorted(map(list, level.assumed_links | level.assumed_folds)),
                                    assume_cuts=sorted(map(list, level.assumed_cuts)), assume_beams=list(level.assumed_beams), assume_mirrors=list(scope.get("assume_mirrors") or ()),
                                    goal_poses=[[level.room_order[i], p] for i, p in level.goal_poses],
                                    goal_light=sorted(level.goal_light), goal_plates=sorted(level.goal_plates),
                                    latched=sorted(level.scope_latched))
    if level.ch2:
        result['model'] = 'ch2'
        result['rejections'] = [dict(state=ids[st], move=format_move(row['action']),
                                     **{k: v for k, v in row.items() if k != 'action'})
                                for st, rows in rejected_by_state.items() for row in rows]
    return result


def zone_reset_analysis(level, start, order, succ, back):
    """States dead without any zone reset but alive when resets are allowed ('recoverable by zone reset')."""
    plain = {st: [ns for mv, ns in succ[st] if mv[0] != 'zone-reset'] for st in order}
    reach, queue = {start}, [start]
    while queue:
        st = queue.pop()
        for ns in plain[st]:
            if ns not in reach:
                reach.add(ns)
                queue.append(ns)
    rev = {}
    for st, outs in plain.items():
        for ns in outs:
            rev.setdefault(ns, []).append(st)
    plain_back = {st: 0 for st in order if level.is_goal(st)}
    queue = list(plain_back)
    for st in queue:
        for prev in rev.get(st, ()):
            if prev not in plain_back:
                plain_back[prev] = plain_back[st] + 1
                queue.append(prev)
    dead = [st for st in order if st in reach and st not in plain_back]
    return dict(zone_reset=True, states_without_zone_reset=len(reach),
                solvable_without_zone_reset=start in plain_back,
                shortest_length_without_zone_reset=plain_back.get(start),
                dead_without_zone_reset_count=len(dead),
                recoverable_by_zone_reset_count=sum(1 for st in dead if st in back))


def state_json(state):
    result = dict(room=state.room, links=sorted(state.links), discovered=sorted(state.discovered), poses=state.poses,
                folds=state.folds, cuts=sorted(state.cuts), boxes=state.boxes)
    if hasattr(state, 'revealed'):
        result.update(anchor=state.anchor, scales=state.scales, revealed=sorted(state.revealed), mirrors=state.mirrors)
    if hasattr(state, 'time'):
        result.update(time=state.time, stars=sorted(state.stars), latched=sorted(state.latched))
    if hasattr(state, 'disarmed'):
        from ch6_slide import IceLoop
        result['boxes'] = tuple({'iceLoop': spot.doors()} if isinstance(spot, IceLoop) else spot for spot in state.boxes)
        result.update(disarmed=[sorted(s) for s in state.disarmed], player=state.player)
        if state.region is not None:
            result['region'] = state.region
    if hasattr(state, 'melted'):
        result['melted'] = sorted(state.melted)
    if hasattr(state, 'aims'):   # Ch7
        result.update(items=list(state.items), aims=list(state.aims), stops=list(state.stops),
                      disabled=sorted(state.disabled), concealed=sorted(state.concealed), act=state.act)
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
    if 'zone_scope' in result:
        sc = result['zone_scope']
        print(f"zone-scope: {sc['zone']} rooms={len(sc['rooms'])} goal={sc['goal']} exits={sc['exits']}")
        extra = {k: sc[k] for k in ('goal_poses', 'goal_light', 'goal_plates', 'assume_links', 'assume_cuts', 'assume_beams',
                                     'time', 'stars', 'goal_stars', 'night_goal', 'latched') if sc.get(k)}
        if extra:
            print('zone-scope: ' + ' '.join(f'{k.replace("_", "-")}={v}' for k, v in extra.items()))
    if result.get('zone_reset'):
        print(f"zone-reset: states-without-reset={result['states_without_zone_reset']} "
              f"solvable-without-reset={result['solvable_without_zone_reset']} shortest-without-reset={result['shortest_length_without_zone_reset']} "
              f"dead-without-reset={result['dead_without_zone_reset_count']} recoverable-by-zone-reset={result['recoverable_by_zone_reset_count']}")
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
    parser.add_argument('--zone-reset', action='store_true', help='Allow the zone-reset action (levels with zones)')
    parser.add_argument('--zone', help='Solve one zone in isolation')
    parser.add_argument('--zone-goal', help='Goal room for --zone (default: the level goal if it is in the zone)')
    parser.add_argument('--zone-exit', action='append', default=[], help='Cross-zone door that ends a --zone search successfully')
    parser.add_argument('--assume', action='append', default=[], help='powered=SOCKET,... or unpowered=SOCKET,... (with --zone)')
    parser.add_argument('--assume-link', action='append', default=[], help='A:B link / fold outside the zone, present from the start (with --zone)')
    parser.add_argument('--assume-cut', action='append', default=[], help='Cut pair of another zone (one socket or A:B), open from the start (with --zone)')
    parser.add_argument('--assume-beam', action='append', default=[], help='ID[@x,y,z] or @x,y,z: a sun-direction beam passes there (with --zone)')
    parser.add_argument('--assume-mirror', action='append', default=[], help='MIRROR=YAW: a chapter 5 mirror outside the zone stands at that yaw (with --zone)')
    parser.add_argument('--zone-goal-pose', action='append', default=[], help='ROOM:POSE (index 0-23 or turns X+,Z+) must hold (with --zone)')
    parser.add_argument('--zone-goal-light', action='append', default=[], help='Sensor lit / aperture or socket the light passes (with --zone)')
    parser.add_argument('--zone-goal-plate', action='append', default=[], help='Plate a box must hold down (with --zone)')
    parser.add_argument('--time', choices=('day', 'night'), help='Time at the zone start (with --zone; levels with sun.night)')
    parser.add_argument('--stars', default='', help='Night stars already lit at the zone start, comma separated (with --zone)')
    parser.add_argument('--zone-goal-star', action='append', default=[], help='Night star that must be lit (with --zone)')
    parser.add_argument('--latched', default='', help='Latch sources already latched at the zone start, comma separated (with --zone)')
    parser.add_argument('--night-goal', action='store_true', help='Goal = the nightGoal room, reached at night (with --zone)')
    parser.add_argument('--act', help='Chapter 7 levels with acts: solve from the start of this act')
    parser.add_argument('--physical-doors', action='store_true',
                        help='Refuse player departures that portal_clearance.py finds blocked by a neighbour room in that state')
    args = parser.parse_args(argv)
    if (args.cap is not None and args.cap < 1) or (args.max_solutions is not None and args.max_solutions < 0):
        parser.error('cap must be positive; max-solutions must be nonnegative')
    try:
        scope = None
        if args.zone:
            scope = dict(zone=args.zone, goal=args.zone_goal, exits=list(args.zone_exit), powered=[], unpowered=[],
                         assume_links=list(args.assume_link), assume_cuts=list(args.assume_cut),
                         assume_beams=list(args.assume_beam), assume_mirrors=list(args.assume_mirror),
                         goal_poses=list(args.zone_goal_pose),
                         goal_light=list(args.zone_goal_light), goal_plates=list(args.zone_goal_plate),
                         time=args.time.capitalize() if args.time else None,
                         stars=[x for x in args.stars.split(',') if x], goal_stars=list(args.zone_goal_star),
                         latched=[x for x in args.latched.split(',') if x],
                         night_goal=args.night_goal)
            for item in args.assume:
                key, _, ids = item.partition('=')
                if key not in ('powered', 'unpowered') or not ids:
                    raise ValueError('Use --assume powered=ID,ID or --assume unpowered=ID,ID')
                scope[key].extend(x for x in ids.split(',') if x)
        elif (args.zone_goal or args.zone_exit or args.assume or args.assume_link or args.assume_cut or args.assume_beam
              or args.assume_mirror
              or args.zone_goal_pose or args.zone_goal_light or args.zone_goal_plate or args.time or args.stars or args.latched
              or args.zone_goal_star or args.night_goal):
            raise ValueError('--zone-goal* / --zone-exit / --assume* need --zone')
        level = Level(args.level, zone_scope=scope, zone_reset=args.zone_reset)
        if args.act:
            if not level.ch7:
                raise ValueError('--act needs a chapter 7 level')
            level.ch7.set_start_act(args.act)
        if args.physical_doors:
            if level.ch5:
                raise ValueError('--physical-doors is not supported with chapter 5 data (the door departures are patch-based)')
            import portal_clearance
            portal_clearance.apply_physical_filter(level, json.loads(Path(args.level).read_text()))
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
