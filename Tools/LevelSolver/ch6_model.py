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
        self.State = namedtuple('Ch6State', State._fields + ('melted', 'held', 'lamps'))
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
        # P2 §6: trail id -> (room id, end plate id)
        self.trails = {}
        for r in rooms:
            for f in r.get('footprints') or []:
                self.trails[f['id']] = (r['roomId'], f['plate'])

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
        partners = self.L.partners(state)
        powered = self.L.powered(state)
        flowing = set()
        for sid in self.steam_sockets:
            partner = partners.get(sid)
            if (partner is not None and sid in powered and partner in powered
                    and self.L.doors[sid].raw.get('enabled', True)
                    and self.L.doors[partner].raw.get('enabled', True)):
                flowing.add(partner)
        state = self.shoji_discover(state)
        melted = set(state.melted)
        for iid, melt_from in self.ice_melt_from.items():
            if iid not in melted and (melt_from & flowing):
                melted.add(iid)
        return state if len(melted) == len(state.melted) else state._replace(melted=frozenset(melted))

    def initial(self, state):
        return self.settle(self.State(*state, melted=frozenset(), held=frozenset(), lamps=self.lamp_start))

    def is_sealed(self, state, sid):
        iid = self.sealed_by.get(sid)
        return iid is not None and iid not in state.melted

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
