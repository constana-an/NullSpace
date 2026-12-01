"""Chapter 6 extension of the room-graph solver (Ch6_Mechanics_Contract.md §1.6): steam melt; P2 §6.6 footprints.

Switched on by solve.Level when any room has `ice` or `footprints`. Other levels never reach this module.

State = solve.State plus:
  melted  frozenset of ice ids melted so far (monotone across moves).
  held    frozenset of footprint trail ids whose replay holds their end plate (monotone; Reset is not a BFS edge).

Footprints (room abstraction): in the trail's room the player can walk to the plate (recording), back to the lantern
and ring, so the move ('ring', trail) is offered whenever the player is in that room and the trail is not held yet;
afterwards the trail's plate counts as pressed (Level.pressed_plates) and powers its sockets.

Box ice (`center` / `size`) has no effect on the graph in P1 (boxes on it are frozen without a sidecar).
"""
from collections import namedtuple


def has_ch6_ice(raw):
    return any(r.get('ice') for r in raw.get('rooms') or [])


def has_ch6_model(raw):
    """Levels this model handles: ice (§1) or footprints (P2 §6)."""
    return any(r.get('ice') or r.get('footprints') for r in raw.get('rooms') or [])


class Ch6Model:
    def __init__(self, level):
        self.L = level
        from solve import State
        self.State = namedtuple('Ch6State', State._fields + ('melted', 'held'))
        rooms = level.raw.get('rooms') or []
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
        melted = set(state.melted)
        for iid, melt_from in self.ice_melt_from.items():
            if iid not in melted and (melt_from & flowing):
                melted.add(iid)
        return state if len(melted) == len(state.melted) else state._replace(melted=frozenset(melted))

    def initial(self, state):
        return self.settle(self.State(*state, melted=frozenset(), held=frozenset()))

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
