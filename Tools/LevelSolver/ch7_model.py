"""Chapter 7 extension of the room-graph solver: carry (Ch7_Carry_Contract.md), the prompt book, Stage doors and follow
spots (Ch7_Stage_Machinery_Contract.md §1-§3, §5, §8). C# truth: Puzzles/CarryRules.cs, CarrySystem.cs, ItemSlot.cs,
CueRules.cs, CueSystem.cs, FollowSpot.cs, LightBeamSystem.cs, Rooms/RoomGraph.cs (SocketKind.Stage).

Switched on by solve.Level when the level has items / item slots / follow spots / a prompt book / a Stage door. Other
levels never reach this module.

State = solve.State plus:
  items     tuple, one entry per item (sorted ids): 'hand' or the id of the item slot it sits in. At most one 'hand'.
            A locking slot is locked exactly while it holds an item (CarrySystem.RecomputeLocks), so locks are derived.
  aims      tuple, one aim index per follow spot (sorted ids).
  stops     tuple, one stop index per platform nothing drives (sorted ids): cue platforms (set by GO) and static ones
            (set only by act starts). `drivenBy` platforms are derived (last stop while their source is active).
  disabled  frozenset of sockets not enabled now (cue enable / disable, act sockets[].enabled).
  concealed frozenset of concealed sockets now (doors authored concealed: true that a cue reveals / conceals).
  act       index of the current act (0 = the level itself, or a level without acts).
  latched   frozenset of `latch: true` sources that have been active (Ch7 §8, 2026-12-09: PowerLatch without a night;
            they keep powering until a full restart or the next act's start, which re-latches what is active there).
Stage links live in State.links like every other link (CONNECT never touches a Stage socket: kind 'stage').

Moves (room abstraction: anything in the player's room is in reach when its box comes within REACH of the floor, and an
item slot is out of reach while a platform at its current stop covers it, covered(); HighWall doors are left over a
chain of Block tops, departable()):
  ('item-take', item, slot)          hands empty, the slot holds the item and is not locked;
  ('item-place', item, slot)         the item in hand, CarryRules.CanPlace == None (accepts, empty, not locked);
  ('item-swap', item, slot, other)   the item in hand, CarryRules.CanSwap (occupied by `other`, not locked, accepts);
  ('spot-aim', spot, aim id)         hands empty (CarrySystem's one-hand override: a spot offers only "hands full"),
                                     the spot turns to its next aim (cycle);
  ('cue-go', lever, codes)           hands empty, a GO lever in the room: CueRules.Resolve over the cue slots' page codes;
                                     refused (no move) when a page is Blocked or the stage would not change
                                     (NoChange / Empty); Busy never happens (platforms arrive at once). Applied: the
                                     declared stage = platform stops, enabled flags, concealment, Stage links (replace).
                                     A revealed socket is discovered (RoomGraph.Reveal), a concealed one undiscovered.
  legacy traverse / rotate / connect (an item in hand travels with the player; CONNECT skips disabled and concealed
  sockets; nothing passes a concealed or disabled socket, as RoomGraph.IsTraversable).
  Arriving through the next act's `startVia` starts that act (PuzzleDirector.ApplyActStart): poses back to initial,
  the act's links / enabled / power pins / undiscovered / revealed, items / platform stops / spot aims, the player in
  the act's start checkpoint room.

Power: an occupied item slot is an active source (CarrySystem.RefreshPower; its `powers` are in Level.sources); a
sensor is active when a sun beam or a follow-spot beam of its colour hits it (LightBeamSystem: a sensor with a colour
takes only a spot beam of that colour; sunlight is white, so it never lights a coloured sensor).

Follow-spot beams are traced with beam_model.trace (the chapter 3 centre ray, the same door hops, sensors and walls)
from the lamp centre + 0.45 m along the aim, through the room geometry at the current poses plus the chapter 7
colliders: item slot boxes, items in slots (pick boxes), follow-spot bodies, GO levers and platforms at their stops.
Light passes linked doors unless an end is concealed (RoomGraph.BlocksLight; power never gates light).

Platforms are stood on only to leave a HighWall door (departable(): the pit lift, act 1); otherwise not modelled
(a goal above 1.0 m is refused), crush checks, GO Busy timing, sun beams blocked by chapter 7 colliders (a warning is
added when a ch7 level also has apertures), side quests.
"""
from collections import namedtuple
import math

import numpy as np

from beam_model import BeamWorld, trace as beam_trace
from check_ch5 import v3, g
from check_ch6_snow import bounds_at_offset
import check_ch7

REACH = 1.65 + 2.5 - 0.05   # PlayerTuning.eyeHeight + interactDistance, a little margin: box height above the floor
SPOT_ORIGIN_STEP = 0.45     # FollowSpot.TryGetBeam
ITEM_LOOK = {'tag': (0.08, 0.012, 0.12), 'programme': (0.15, 0.012, 0.21), 'score': (0.21, 0.008, 0.3),
             'ticket': (0.08, 0.008, 0.16), 'gel': (0.25, 0.025, 0.25), 'baton': (0.035, 0.035, 0.42),
             'prop': (0.2, 0.2, 0.2)}   # LevelGameplayBuilder.s_ItemLook
MIN_ITEM_PICK_SIDE = 0.18
COVER_GAP = 0.15            # covered(): a platform this close to a slot's box closes it (locker door 0.1 m in front)
CH6_OTHER_KEYS = ('ice', 'iceFloors', 'footprints', 'lamps', 'lampSockets', 'shoji', 'snowSources', 'snowBuckets',
                  'pools', 'poolValves', 'poolInlets')

Slot = namedtuple('Slot', 'id room kind code lock powers box')
Spot = namedtuple('Spot', 'id room position dirs aim_ids initial gel')


def has_ch7_model(raw):
    return check_ch7.has_ch7_data(raw)


def short(value):
    return value.removeprefix('Room_').removeprefix('Socket_')


def format_move(move):
    verb, *args = move
    if verb == 'item-take':
        return f'take {args[0]} from {args[1]}'
    if verb == 'item-place':
        return f'place {args[0]} in {args[1]}'
    if verb == 'item-swap':
        return f'swap {args[0]} into {args[1]} (take {args[2]})'
    if verb == 'spot-aim':
        return f'aim {args[0]} -> {args[1]}'
    if verb == 'cue-go':
        return f'GO {args[0]} [{",".join(c or "-" for c in args[1])}]'
    return None


def _box(center, size):
    c, s = np.asarray(center, float), np.asarray(size, float)
    return c - s / 2, c + s / 2


class Ch7Model:
    def __init__(self, level):
        self.L = L = level
        from solve import State
        self.State = namedtuple('Ch7State', State._fields + ('items', 'aims', 'stops', 'disabled', 'concealed', 'act', 'latched'))
        raw = L.raw
        rooms = raw.get('rooms') or []
        if any(r.get(k) for r in rooms for k in CH6_OTHER_KEYS):
            raise ValueError('chapter 7 data do not combine with chapter 6 ice / lanterns / snow / water yet')
        self.warnings = L.warnings
        # ---- item slots and items (sorted ids)
        self.slots = {}
        for r in rooms:
            for s in r.get('itemSlots') or []:
                a = s.get('accepts') or {}
                self.slots[s['id']] = Slot(s['id'], r['roomId'], a.get('kind') or '', a.get('code') or '',
                                           bool(s.get('lock')), tuple(s.get('powers') or ()), check_ch7.slot_bounds(s))
        self.slot_raw = {s['id']: s for r in rooms for s in r.get('itemSlots') or []}
        items = {i['id']: i for r in rooms for i in r.get('items') or []}
        self.item_ids = tuple(sorted(items))
        self.item_kind = {k: items[k].get('kind') for k in self.item_ids}
        self.item_code = {k: items[k].get('code') or '' for k in self.item_ids}
        self.item_authored = tuple(items[k]['slot'] for k in self.item_ids)
        # side-quest items (C7_SideQuests_Plan Q0): kept across act starts, else to their spare (CarrySystem.ApplyAct)
        self.item_keep = tuple(bool(items[k].get('keep')) for k in self.item_ids)
        self.item_spare = tuple(items[k].get('spare') or items[k]['slot'] for k in self.item_ids)
        quests = raw.get('sideQuests') or []
        self.side_items = frozenset(i for q in quests for i in q.get('items') or []) | frozenset(
            q['eggItem'] for q in quests if q.get('eggItem'))
        self.side_slots = frozenset(q['eggSlot'] for q in quests if q.get('eggSlot'))
        self.side_cues = frozenset(c for q in quests for c in q.get('cues') or [])
        for k, slot in zip(self.item_ids, self.item_authored):
            if slot not in self.slots:
                raise ValueError(f'item {k}: unknown slot {slot}')
        # ---- follow spots
        self.spots = {}
        for r in rooms:
            for s in r.get('followSpots') or []:
                aims = s.get('aims') or []
                self.spots[s['id']] = Spot(s['id'], r['roomId'], v3(s.get('position')),
                                           tuple(check_ch7.aim_direction(a) for a in aims),
                                           tuple(a.get('id') for a in aims), int(g(s, 'initialAim', 0)), s.get('gelSlot') or '')
        self.spot_ids = tuple(sorted(self.spots))
        self.colour = {f['id']: f.get('color') or '' for r in rooms for f in r.get('fixtures') or []
                       if str(f.get('type', '')).lower() == 'sensor'}
        from check_ch5 import _sources
        self.latch_sources = frozenset(sid for sid, (_, o, _) in _sources(raw).items() if o.get('latch'))
        # ---- prompt book
        desk = raw.get('cueDesk') or {}
        self.cue_slots = tuple(desk.get('slots') or ())
        self.gos = [(go['id'], go['roomId'], check_ch7.go_bounds(go)) for go in desk.get('go') or []]
        self.cues = {c['code']: c for c in raw.get('cues') or []}
        # ---- platforms: driven (derived), free (state.stops: cue platforms and static ones)
        self.platforms = {p['id']: (r['roomId'], p) for r in rooms for p in r.get('platforms') or []}
        self.driven = {pid: p['drivenBy'] for pid, (_r, p) in self.platforms.items() if p.get('drivenBy')}
        self.free = tuple(sorted(pid for pid in self.platforms if pid not in self.driven))
        self.covering = self._any_cover(rooms)
        self.cue_platforms = frozenset(e['platform'] for c in self.cues.values() for e in c.get('effects') or [] if e.get('platform'))
        for pid in self.cue_platforms & set(self.driven):
            raise ValueError(f'platform {pid} is driven by {self.driven[pid]} and moved by a cue')
        # ---- sockets
        self.stage = frozenset(sid for sid, k in L.kind.items() if k == 'stage')
        self.concealable = frozenset(sid for sid, d in L.doors.items() if d.raw.get('concealed') and self._cue_manages(sid))
        stray = [sid for sid, d in L.doors.items() if d.raw.get('concealed') and sid not in self.concealable]
        if stray:
            raise ValueError(f'concealed sockets no cue reveals (anamorph figures are chapter 5): {sorted(stray)}')
        self.authored_disabled = frozenset(sid for sid, d in L.doors.items() if not d.raw.get('enabled', True))
        # ---- acts (Ch6 phase 2 §1, Ch7 §5)
        self.acts = list(raw.get('acts') or [])
        self.act_index = {a.get('id'): i for i, a in enumerate(self.acts)}
        self.act_room = {}
        for i, act in enumerate(self.acts):
            for key in ('bodies', 'valves', 'inlets', 'frozen'):
                if act.get(key):
                    raise ValueError(f"act {act.get('id')}: '{key}' is not modelled by the chapter 7 solver")
            cp = next((c for z in raw.get('zones') or [] for c in z.get('checkpoints') or [] if c.get('act') == act.get('id')), None)
            if cp is None:
                raise ValueError(f"act {act.get('id')}: no start checkpoint")
            self.act_room[i] = cp['roomId']
        self.via = {act.get('startVia'): i for i, act in enumerate(self.acts) if i > 0}
        self.start_act = 0
        goal = raw.get('goal') or {}
        if float((goal.get('center') or {}).get('y', 0.0)) > 1.0 + 1e-6:
            raise ValueError('a goal above 1.0 m is not modelled by the chapter 7 solver')
        if any(r.get('apertures') for r in rooms):
            self.warnings.append('chapter 7 colliders (slots, spots, platforms) do not block sun beams in the solver')
        self.beam_cache, self.extra_cache, self.reach_cache, self.depart_cache = {}, {}, {}, {}

    def _any_cover(self, rooms):
        """True when some platform passes within COVER_GAP of an item slot of its room (otherwise covered() is skipped)."""
        for r in rooms:
            for p in r.get('platforms') or []:
                for st in p.get('stops') or [0.0]:
                    lo, hi = bounds_at_offset(p, float(st))
                    for s in r.get('itemSlots') or []:
                        slo, shi = check_ch7.slot_bounds(s)
                        if all(lo[i] < shi[i] + COVER_GAP and slo[i] < hi[i] + COVER_GAP for i in range(3)):
                            return True
        return False

    def _cue_manages(self, sid):
        return any(e.get('reveal') == sid or e.get('conceal') == sid
                   for c in (self.L.raw.get('cues') or []) for e in c.get('effects') or [])

    # ------------------------------------------------------------------ acts and the default stage

    def act(self, index):
        return self.acts[index] if 0 < index < len(self.acts) else None

    def set_start_act(self, act_id):
        """--act: solve from the start of act `act_id` (its start checkpoint room, its table)."""
        if act_id not in self.act_index:
            raise ValueError(f'Unknown act: {act_id} (acts: {sorted(self.act_index)})')
        self.start_act = self.act_index[act_id]
        self.L.start = self.act_room[self.start_act]

    def act_socket(self, act, sid):
        return next((s for s in (act or {}).get('sockets') or [] if s.get('id') == sid), None)

    def act_links(self, index):
        act = self.act(index)
        conns = (act or {}).get('connections') or self.L.raw.get('connections') or []
        return frozenset(tuple(sorted((c['a'], c['b']))) for c in conns)

    def defaults(self, index):
        """CueSystem.Defaults(layout, act, links): (platform stops, enabled, concealed, stage partner) of the act start."""
        act = self.act(index)
        platforms = {}
        for pid in self.cue_platforms:
            over = next((p for p in (act or {}).get('platforms') or [] if p.get('id') == pid), None)
            platforms[pid] = int(over['stop']) if over else int(self.platforms[pid][1].get('initialStop', 0) or 0)
        enabled, concealed, links = {}, {}, {}
        for sid, d in self.L.doors.items():
            over = self.act_socket(act, sid)
            enabled[sid] = over['enabled'] if over and over.get('enabled') is not None else d.raw.get('enabled', True)
            if sid in self.concealable:
                concealed[sid] = not (over.get('revealed') if over and over.get('revealed') is not None else False)
            if sid in self.stage:
                links[sid] = None
        for a, b in self.act_links(index):
            if a in links and b in links:
                links[a], links[b] = b, a
        return platforms, enabled, concealed, links

    def start_values(self, index):
        """(items, aims, stops, disabled, concealed) at the start of act `index` (0 = the level)."""
        act = self.act(index) or {}
        over_items = {a['id']: a['slot'] for a in act.get('items') or []}
        items = tuple(over_items.get(k, s) for k, s in zip(self.item_ids, self.item_authored))
        over_aims = {a['id']: a['aim'] for a in act.get('spots') or []}
        aims = tuple(self.spots[s].aim_ids.index(over_aims[s]) if s in over_aims else self.spots[s].initial for s in self.spot_ids)
        over_stops = {a['id']: int(a['stop']) for a in act.get('platforms') or []}
        stops = tuple(over_stops.get(p, int(self.platforms[p][1].get('initialStop', 0) or 0)) for p in self.free)
        disabled = set()
        concealed = set(self.concealable)
        for sid, d in self.L.doors.items():
            over = self.act_socket(act, sid)
            if not (over['enabled'] if over and over.get('enabled') is not None else d.raw.get('enabled', True)):
                disabled.add(sid)
            if over and over.get('revealed') is not None and sid in self.concealable:
                (concealed.discard if over['revealed'] else concealed.add)(sid)
        return items, aims, stops, frozenset(disabled), frozenset(concealed)

    def kept_items(self, before, start):
        """CarrySystem.ApplyAct for kept items: each stays in its slot unless another item starts there (or it is in
        hand); then it goes to its spare."""
        claimed = {place for place, keep in zip(start, self.item_keep) if not keep}
        return tuple((was if was != 'hand' and was not in claimed else spare) if keep else place
                     for place, was, keep, spare in zip(start, before, self.item_keep, self.item_spare))

    def power_override(self, state):
        """Act power pins (sockets[].powered) of the current act: (forced on, forced off)."""
        act = self.act(getattr(state, 'act', 0))
        on = frozenset(s['id'] for s in (act or {}).get('sockets') or [] if s.get('powered') is True)
        off = frozenset(s['id'] for s in (act or {}).get('sockets') or [] if s.get('powered') is False)
        return on, off

    def initial(self, state):
        index = self.start_act
        items, aims, stops, disabled, concealed = self.start_values(index)
        state = self.State(*state, items=items, aims=aims, stops=stops, disabled=disabled, concealed=concealed, act=index,
                           latched=frozenset())
        if index:
            state = self.apply_act(state, index)
        return self.settle(state)

    def apply_act(self, state, index):
        from pose24 import initial
        L = self.L
        items, aims, stops, disabled, concealed = self.start_values(index)
        items = self.kept_items(state.items, items)
        act = self.act(index)
        undiscover = {s['id'] for s in act.get('sockets') or [] if s.get('discovered') is False}
        poses = tuple(initial(r.rotation) if r.axes else 0 for r in L.rooms.values())
        state = state._replace(room=self.act_room[index], links=self.act_links(index), folds=(), cuts=L.open_pairs,
                               poses=poses, boxes=tuple(L.start_spots),
                               discovered=state.discovered - undiscover - concealed,
                               items=items, aims=aims, stops=stops, disabled=disabled, concealed=concealed, act=index,
                               latched=frozenset())   # PuzzleDirector.ApplyActStart: latches released, settle re-latches
        return L.enter(state)

    def settle(self, state):
        """A concealed socket is never discovered (RoomGraph.Reveal / Conceal); a latch source that is active now latches
        (PowerLatch.Observe; Ch7 §8)."""
        hidden = state.discovered & state.concealed
        if hidden:
            state = state._replace(discovered=state.discovered - hidden)
        if self.latch_sources:
            add = (self.L.active_sources(state) & self.latch_sources) - state.latched
            if add:
                state = state._replace(latched=state.latched | add)
        return state

    # ------------------------------------------------------------------ reach

    def reachable(self, state, rid, box):
        """The room-local box comes within REACH of the room's floor at the current pose (shell rotations carry it)."""
        pose = state.poses[self.L.room_index[rid]]
        key = rid, pose, tuple(box[0]), tuple(box[1])
        if key not in self.reach_cache:
            self.reach_cache[key] = self._reachable(rid, pose, box)
        return self.reach_cache[key]

    def _reachable(self, rid, pose, box):
        room = self.L.rooms[rid]
        lo, hi = box
        corners = np.array([[x, y, z] for x in (lo[0], hi[0]) for y in (lo[1], hi[1]) for z in (lo[2], hi[2])])
        world = np.array([room.world_point(c, pose) for c in corners])
        up = -room.gravity
        floor = room.floor_point(pose)
        return float(np.min((world - floor) @ up)) <= REACH

    def covered(self, state, slot):
        """A slot behind a platform's face (P2b act 0: the cloakroom's locker 07 door). The runtime truth is the
        interaction ray: it stops at the nearest non-trigger collider, so a platform standing in front of a slot whose
        other sides are Blocks hides it. Modelled as: some platform of the slot's room, at its current stop, comes within
        COVER_GAP of the slot's box on every axis (validation keeps platform paths out of slot boxes, so 'within' means
        'pressed against its open side'). The level must close the slot's other sides with Blocks."""
        active = self.active_sources(state)
        for pid, (rid, p) in self.platforms.items():
            if rid != slot.room:
                continue
            stop = self.platform_stop(state, pid, active)
            lo, hi = bounds_at_offset(p, float((p.get('stops') or [0.0])[stop]))
            if all(lo[i] < slot.box[1][i] + COVER_GAP and slot.box[0][i] < hi[i] + COVER_GAP for i in range(3)):
                return True
        return False

    def departable(self, state, sid):
        """Like ch6_model.departable: a HighWall door (sill above 1.0 m: the foyer's stair tops, the pit's doors) can be
        left when a chain of tops, each at most SURE_CLIMB above the last, reaches a top within a step of the sill at
        the door's inner edge (physical_model.supported_departure). Tops are the Block fixtures and the room's
        platforms at their current stop (act 1's pit lift, 2026-12-09): a platform counts once its lowest-stop top or
        its current top is within a climb of what is already reached (one rode it up, or steps across onto it), the
        same rule as ch6_model.reach. Static platforms only move with GO / act starts / their source, all in the state."""
        from ch6_water import SURE_CLIMB
        from pose24 import ALL24
        door = self.L.doors[sid]
        room = door.room
        pose = state.poses[self.L.room_index[room.rid]]
        if door.door_class(pose) != 'HighWall' or door.threshold(pose) <= SURE_CLIMB + 1e-6:
            return door.supported_departure(pose, SURE_CLIMB, 0, ())
        plats = []
        active = None
        for pid, (rid, p) in sorted(self.platforms.items()):
            if rid != room.rid:
                continue
            if active is None:
                active = self.active_sources(state)
            stops = p.get('stops') or [0.0]
            plats.append((pid, bounds_at_offset(p, float(stops[self.platform_stop(state, pid, active)])),
                          float(bounds_at_offset(p, float(min(stops)))[1][1])))
        key = sid, pose, tuple((pid, tuple(b[0]), tuple(b[1])) for pid, b, _low in plats)
        if key not in self.depart_cache:
            boxes = [(np.asarray(lo, float), np.asarray(hi, float)) for _k, _n, lo, hi, _s in room.fixture_boxes()]
            boxes += [(np.asarray(b[0], float), np.asarray(b[1], float)) for _pid, b, _low in plats]
            lows = {len(boxes) - len(plats) + i: low for i, (_pid, _b, low) in enumerate(plats)}
            best, changed = 0.0, True
            while changed:   # room-local heights (non-rotating rooms: only a rotatable room changes its floor)
                changed = False
                for i, (_lo, hi) in enumerate(boxes):
                    top = float(hi[1])
                    if top <= best:
                        continue
                    if top <= best + SURE_CLIMB + 1e-6 or (i in lows and lows[i] <= best + SURE_CLIMB + 1e-6):
                        best, changed = top, True
            surfaces = []
            grow = np.array([0.005, 0.0, 0.005])   # blocks are kept 1 mm off the walls (float32 inside-room check)
            for lo, hi in boxes:
                center = room.world_point((lo + hi) / 2, pose)
                half = np.abs(ALL24[pose]) @ ((hi - lo) / 2 + grow)
                surfaces.append((center - half, center + half))
            self.depart_cache[key] = door.supported_departure(pose, SURE_CLIMB, best, surfaces)
        return self.depart_cache[key]

    def spot_box(self, spot):
        return check_ch7.spot_bounds({'position': {'x': spot.position[0], 'y': spot.position[1], 'z': spot.position[2]}})

    # ------------------------------------------------------------------ power and light

    def holder(self, state):
        """slot id -> item id in it."""
        return {place: item for item, place in zip(self.item_ids, state.items) if place != 'hand'}

    def held(self, state):
        return next((item for item, place in zip(self.item_ids, state.items) if place == 'hand'), None)

    def platform_stop(self, state, pid, active=frozenset()):
        if pid in self.driven:
            stops = self.platforms[pid][1].get('stops') or [0.0]
            return len(stops) - 1 if self.driven[pid] in active else int(self.platforms[pid][1].get('initialStop', 0) or 0)
        return state.stops[self.free.index(pid)]

    def power_key(self, state):
        return state.items, state.aims, state.stops, state.concealed, state.act, state.latched

    def light_edges(self, state, edges):
        return frozenset(e for e in edges if e[0] not in state.concealed and e[1] not in state.concealed)

    def extra_boxes(self, state, driven_stops):
        """World boxes of the chapter 7 colliders (beam blockers)."""
        key = state.poses, state.items, state.stops, driven_stops
        if key in self.extra_cache:
            return self.extra_cache[key]
        L = self.L
        local = []   # (room id, name, lo, hi)
        for sid, s in self.slots.items():
            local.append((s.room, 'ItemSlot_' + sid, *s.box))
        for item, place in zip(self.item_ids, state.items):
            if place == 'hand':
                continue   # CarrySystem.Place: a held item's collider is off
            s = self.slot_raw[place]
            look = np.array(ITEM_LOOK.get(self.item_kind[item], (0.15, 0.05, 0.15)))
            pick = np.maximum(look, MIN_ITEM_PICK_SIDE)
            extent = check_ch7.yawed_extent(pick, g(s, 'yaw', 0.0))
            c = v3(s.get('position')) + np.array([0, pick[1] / 2, 0])
            local.append((self.slots[place].room, 'Item_' + item, c - extent / 2, c + extent / 2))
        for spot in self.spots.values():
            local.append((spot.room, 'FollowSpot_' + spot.id, *self.spot_box(spot)))
        for gid, rid, box in self.gos:
            local.append((rid, 'CueGo_' + gid, *box))
        for pid, (rid, p) in self.platforms.items():
            stop = dict(driven_stops)[pid] if pid in self.driven else state.stops[self.free.index(pid)]
            offset = float((p.get('stops') or [0.0])[stop])
            local.append((rid, 'Platform_' + pid, *bounds_at_offset(p, offset)))
        out = []
        for rid, name, lo, hi in local:
            room = L.rooms[rid]
            pose = state.poses[L.room_index[rid]]
            from pose24 import ALL24
            c = room.world_point((np.asarray(lo) + np.asarray(hi)) / 2, pose)
            half = np.abs(ALL24[pose]) @ ((np.asarray(hi) - np.asarray(lo)) / 2)
            out.append(('solid', name, c - half, c + half, None))
        self.extra_cache[key] = out
        return out

    def spot_traces(self, state, driven_stops=None):
        """{spot id: (Trace, colour)} at this state (`driven_stops`: stop of each drivenBy platform; default initial)."""
        if driven_stops is None:
            driven_stops = {pid: self.platform_stop(state, pid) for pid in self.driven}
        L = self.L
        edges = L.light_edges(state)
        dkey = tuple(sorted(driven_stops.items()))
        key = state.poses, edges, state.cuts, state.boxes, state.items, state.aims, state.stops, dkey
        if key in self.beam_cache:
            return self.beam_cache[key]
        time = 'Day'
        boxes, doors, sensors, _ = L.beams.geometry(state.poses, time)
        partners = {a: b for e in edges for a, b in (e, e[::-1])}
        physical = {s for e in state.cuts for s in e}
        world = BeamWorld(boxes + L.box_geometry(state.boxes) + self.extra_boxes(state, dkey),
                          doors, partners, sensors, physical)
        holder = self.holder(state)
        out = {}
        from pose24 import ALL24
        for i, sid in enumerate(self.spot_ids):
            spot = self.spots[sid]
            room = L.rooms[spot.room]
            pose = state.poses[L.room_index[spot.room]]
            direction = ALL24[pose] @ spot.dirs[state.aims[i]]
            direction = direction / np.linalg.norm(direction)
            origin = room.world_point(spot.position, pose) + direction * SPOT_ORIGIN_STEP
            gel = holder.get(spot.gel) if spot.gel else None
            colour = self.item_code[gel] if gel and self.item_kind[gel] == 'gel' else ''
            out[sid] = (beam_trace(origin, direction, world), colour)
        self.beam_cache[key] = out
        return out

    def _lit(self, state, driven_stops):
        lit = set()
        for trace, colour in self.spot_traces(state, driven_stops).values():
            sensor = trace.lit_sensor
            if sensor and (not self.colour.get(sensor) or self.colour[sensor] == colour):
                lit.add(sensor)
        return lit

    def active_sources(self, state, base=frozenset()):
        """Occupied item slots and spot-lit sensors (colour rule). `base`: the other active sources (sun, plates); with
        drivenBy platforms (which may block beams) a short fixed point (at most three passes)."""
        slots = frozenset(place for place in state.items if place != 'hand')
        driven = {pid: self.platform_stop(state, pid, frozenset(base) | slots) for pid in self.driven}
        for _ in range(3):
            lit = self._lit(state, driven)
            new = {pid: self.platform_stop(state, pid, frozenset(base) | slots | lit) for pid in self.driven}
            if new == driven:
                break
            driven = new
        return slots | lit

    def spot_lit_raw(self, state):
        """{spot: (lit sensor or None, colour, end point)} for tests / reports (driven platforms at initial stops)."""
        out = {}
        for sid, (trace, colour) in self.spot_traces(state).items():
            out[sid] = (trace.lit_sensor, colour, trace.segments[-1][1] if trace.segments else None, len(trace.segments))
        return out

    # ------------------------------------------------------------------ cues (CueRules.Resolve)

    def stage_now(self, state):
        partners = self.L.partners(state)
        platforms = {pid: state.stops[self.free.index(pid)] for pid in self.cue_platforms}
        enabled = {sid: sid not in state.disabled for sid in self.L.doors}
        concealed = {sid: sid in state.concealed for sid in self.concealable}
        links = {sid: partners.get(sid) for sid in self.stage}
        return platforms, enabled, concealed, links

    def slot_codes(self, state):
        holder = self.holder(state)
        codes = []
        for slot in self.cue_slots:
            item = holder.get(slot)
            codes.append(self.item_code[item] if item and self.item_kind[item] == 'score' else None)
        return tuple(codes)

    def resolve(self, state):
        """CueRules.Resolve: (target stage, slot states, blocked code or None)."""
        platforms, enabled, concealed, links = (dict(d) for d in self.defaults(state.act))
        stage = dict(p=platforms, e=enabled, c=concealed, l=links)
        owner, owns, slots, blocked = {}, [], [], None
        powered = active = None
        for i, code in enumerate(self.slot_codes(state)):
            owns.append([])
            if code is None:
                slots.append('Empty')
                continue
            cue = self.cues.get(code)
            if cue is None:
                slots.append('Blank')
                continue
            failed = None
            for r in cue.get('requires') or []:
                if r.get('revealed'):
                    sid = r['revealed']
                    ok = not stage['c'][sid] if sid in stage['c'] else sid not in state.concealed
                elif r.get('powered'):
                    powered = self.L.powered(state) if powered is None else powered
                    ok = r['powered'] in powered
                else:
                    active = self.L.active_sources(state) if active is None else active
                    ok = r.get('active') in active
                if not ok:
                    failed = r
                    break
            if failed is not None:
                slots.append('Blocked')
                blocked = blocked or code
                continue
            slots.append('Active')

            def touched(key, i=i):
                owner[key] = i
                owns[i].append(key)
            for e in cue.get('effects') or []:
                self._apply(stage, e, touched)
        for i, st in enumerate(slots):
            if st == 'Active' and owns[i] and not any(owner[k] == i for k in owns[i]):
                slots[i] = 'Overridden'
        return stage, tuple(slots), blocked

    @staticmethod
    def _apply(stage, e, touched):
        if e.get('platform'):
            stage['p'][e['platform']] = int(e.get('stop', 0) or 0)
            touched('p:' + e['platform'])
        elif e.get('enable'):
            stage['e'][e['enable']] = True
            touched('e:' + e['enable'])
        elif e.get('disable'):
            stage['e'][e['disable']] = False
            touched('e:' + e['disable'])
        elif e.get('connect') and len(e['connect']) == 2:
            Ch7Model._link(stage['l'], e['connect'][0], e['connect'][1], touched)
        elif e.get('seal'):
            Ch7Model._link(stage['l'], e['seal'], None, touched)
        elif e.get('reveal'):
            stage['c'][e['reveal']] = False
            touched('c:' + e['reveal'])
        elif e.get('conceal'):
            stage['c'][e['conceal']] = True
            touched('c:' + e['conceal'])

    @staticmethod
    def _link(links, a, b, touched):
        for sid in ((a, b) if b is not None else (a,)):
            old = links.get(sid)
            if old is not None:
                links[old] = None
                touched('l:' + old)
            links[sid] = None
            touched('l:' + sid)
        if b is not None:
            links[a], links[b] = b, a

    def go(self, state):
        """The state after GO, or None when GO is refused (Requires) or changes nothing (NoChange / Empty)."""
        stage, _slots, blocked = self.resolve(state)
        if blocked is not None:
            return None
        platforms, enabled, concealed, links = self.stage_now(state)
        if stage['p'] == platforms and stage['e'] == enabled and stage['c'] == concealed and stage['l'] == links:
            return None
        stops = list(state.stops)
        for pid, stop in stage['p'].items():
            stops[self.free.index(pid)] = stop
        pairs = frozenset(tuple(sorted((a, b))) for a, b in stage['l'].items() if b is not None)
        kept = frozenset(e for e in state.links if not (set(e) & self.stage))
        new_concealed = frozenset(sid for sid, c in stage['c'].items() if c)
        revealed = state.concealed - new_concealed
        nxt = state._replace(stops=tuple(stops), links=kept | pairs,
                             disabled=frozenset(sid for sid, on in stage['e'].items() if not on),
                             concealed=new_concealed, discovered=(state.discovered | revealed) - new_concealed)
        return self.L.enter(nxt)

    # ------------------------------------------------------------------ moves

    def moves(self, state):
        L = self.L
        for move, nxt in L.legacy_moves(state):
            if move[0] == 'traverse' and move[2] in self.via and self.via[move[2]] == state.act + 1:
                nxt = self.apply_act(nxt, state.act + 1)   # arrived through the next act's startVia
            yield move, self.settle(nxt)
        held = self.held(state)
        holder = self.holder(state)
        here = [s for s in self.slots.values() if s.room == state.room and self.reachable(state, s.room, s.box)
                and not (self.covering and self.covered(state, s))]
        if held is None:
            for s in here:
                item = holder.get(s.id)
                if item is not None and not s.lock:   # a locking slot holding an item is locked
                    yield ('item-take', item, s.id), self.settle(self._place(state, item, 'hand'))
            for i, sid in enumerate(self.spot_ids):
                spot = self.spots[sid]
                if spot.room == state.room and len(spot.dirs) > 1 and self.reachable(state, spot.room, self.spot_box(spot)):
                    aims = list(state.aims)
                    aims[i] = (aims[i] + 1) % len(spot.dirs)
                    yield ('spot-aim', sid, spot.aim_ids[aims[i]]), self.settle(state._replace(aims=tuple(aims)))
            lever = next((gid for gid, rid, box in self.gos if rid == state.room and self.reachable(state, rid, box)), None)
            if lever is not None:
                nxt = self.go(state)
                if nxt is not None:
                    yield ('cue-go', lever, self.slot_codes(state)), self.settle(nxt)
            return
        kind, code = self.item_kind[held], self.item_code[held]
        for s in here:
            if (s.kind and s.kind != kind) or (s.code and s.code != code):
                continue
            occupant = holder.get(s.id)
            if occupant is None:
                yield ('item-place', held, s.id), self.settle(self._place(state, held, s.id))
            elif not s.lock:
                nxt = self._place(state, occupant, 'hand')
                yield ('item-swap', held, s.id, occupant), self.settle(self._place(nxt, held, s.id))

    def _place(self, state, item, place):
        items = list(state.items)
        items[self.item_ids.index(item)] = place
        return state._replace(items=tuple(items))


def parse_forbid(parts, level):
    """--forbid item[:ID] / cue[:CODE] / spot[:ID[:AIM]] / go / side (chapter 7)."""
    m = level.ch7
    verb = parts[0].lower()
    if m is None:
        raise ValueError(f'--forbid {verb} needs a chapter 7 level')
    if verb == 'side':   # C7_SideQuests_Plan Q0: every move of a side quest's items, egg slots or cue pages
        if len(parts) > 1:
            raise ValueError('Use side (every side quest)')
        names = m.side_items | m.side_slots
        return lambda move: (move[0] in ('item-take', 'item-place', 'item-swap') and any(n in names for n in move[1:])) or (
            move[0] == 'cue-go' and any(c in m.side_cues for c in move[2]))
    if verb == 'item':
        names = set(m.item_ids) | set(m.slots)
        if len(parts) > 2 or (len(parts) == 2 and parts[1] not in names):
            raise ValueError('Use item or item:ID (an item id, or an item slot id)')
        return lambda move: move[0] in ('item-take', 'item-place', 'item-swap') and (len(parts) == 1 or parts[1] in move[1:])
    if verb in ('cue', 'go'):
        if verb == 'go' and len(parts) > 1:
            raise ValueError('Use go (every GO) or cue:CODE')
        if len(parts) > 2 or (len(parts) == 2 and parts[1] not in m.cues):
            raise ValueError(f'Use cue or cue:CODE (codes: {sorted(m.cues)})')
        return lambda move: move[0] == 'cue-go' and (len(parts) == 1 or parts[1] in move[2])
    if verb == 'spot':
        if len(parts) > 3 or (len(parts) >= 2 and parts[1] not in m.spots):
            raise ValueError(f'Use spot, spot:ID or spot:ID:AIM (spots: {sorted(m.spots)})')
        if len(parts) == 3 and parts[2] not in m.spots[parts[1]].aim_ids:
            raise ValueError(f'Unknown aim {parts[2]} of {parts[1]} (aims: {list(m.spots[parts[1]].aim_ids)})')
        return lambda move: move[0] == 'spot-aim' and (len(parts) == 1 or (move[1] == parts[1]
                                                                          and (len(parts) == 2 or move[2] == parts[2])))
    raise ValueError(f'Unknown forbidden verb: {parts[0]}')
