"""Zone E · 三楼与北楼 / 3rd Floor & North Wing (301-304, G3, T3, BR3, N3G, N301, N302). Design: master §2.3, §3 row E;
detail: Documentation/GDD/c4/zones/Zone_E_v0.2.md.

Interface: Gap_304T / Gap_304B (0.6 grilles), 304's position / ceiling / floor, G3 west door (from Q3). Free: 304's red
door, the north-block / bridge red doors, the box (must start on Gap_304B), whether 304's door is locked, 3F classroom
doors and windows (no low window in 304's north wall). The gallery parapet openings (G3 north, N3G south) are cut
around doors by the main generator after this module runs.

Design ("回头看"):
  * 304 is locked (its corridor door is a sealed Fixed pair). Its only other door is the red door Socket_304_r on the
    SOUTH wall, sill 1.0 m, opposite the corridor-side high window. Sight lines from the south block cannot reach it
    (G3's east end, in front of 304's high window, is closed by a full-height hoarding Block, Hoarding_G3: 东头卫生间
    维修); from the north gallery N3G the line through N3G's opening, G3's parapet opening and 304's high window rises
    onto the top half of that door (gaze discovery needs glass; three panes).
  * The bridge's far end is a red pair (the bridge stops 0.5 m short of N3G since 2026-11-15, Issue #43: back to back,
    the sealed film of one door blocked leaving through the other): Socket_BR3_rN (bridge north wall) <-> Socket_N3G_rS (north gallery south wall),
    linked at the start. To make a door into 304 the player must re-link one end of the bridge (CONNECT replaces): from
    the north gallery (then the bridge is cut until re-linked) or from the bridge (then the north wing is cut off, which
    is no longer needed).
  * A 1 m box Box_E304 sits on Gap_304B and holds the light. Pushed off along any room axis, the light falls on.

Exit condition (solve.py): --zone E --assume-beam @<E entry point> --zone-goal Room_304 --zone-goal-light Gap_304B
Stronger goal used by the design doc / tests: --zone-goal Room_G3 (back in the south block with the light through).
Initial-state rule (tracer): with zones A and B solved, the beam stops in a zone-E room (on the box in 304).
"""
from .common import S, RID, door, BAYS, GAL_X, HIGH_WIN

ZONE = 'E'
STUBBED = False

BOX = 'Box_E304'
BOX_START = (2.4375, 0.0, 1.375)          # 304-local bottom centre = Gap_304B centre (the grille under the box)
BOX_OFF = (2.4375, 0.0, 3.375)            # pushed 2 m north (towards the high window): off the beam

SOLVED = {'boxes': {BOX: (RID('304'), BOX_OFF)}}

R304 = S('304', 'r')                      # red door, 304 south wall
R304_OFFSET, R304_SILL = 2.0, 1.0
RB = S('BR3', 'rN')                       # red door, bridge north wall
RN = S('N3G', 'rS')                       # red door, north gallery south wall (bridge end)
NG_X = (4.25 + 29.75) / 2                 # north gallery centre x (as in gen_c4_school.NG_X)
BR_X = 6.5                                # bridge centre x

# Hoarding across G3 between 304's corridor door (x 21.9-24.1) and 304's high window (x 26.3-28.7), world x.
HOARD_X0, HOARD_X1 = 24.6, 24.85
G3_H, G3_D = 3.5, 3.0

# Solver sidecar (legacy model): box centres, room-relative, world axes. Shared via each module's SIDECAR.
SIDECAR = {
    'boxSpots': {
        BOX: {
            'start': 'grille',
            'spots': {
                'grille': {'room': RID('304'), 'center': [2.4375, 0.5, 1.375]},
                'north': {'room': RID('304'), 'center': [2.4375, 0.5, 3.375]},
                'east': {'room': RID('304'), 'center': [3.4375, 0.5, 1.375]},
                'west': {'room': RID('304'), 'center': [0.4375, 0.5, 1.375]},
                'south': {'room': RID('304'), 'center': [2.4375, 0.5, -1.625]},
                'door': {'room': RID('304'), 'center': [2.4375, 0.5, -3.5]},
            },
        },
    },
}


def apply(z):
    z.lock('304')                                       # 304's corridor door: sealed Fixed pair (锁着)

    # 304: red door on the south wall (replaces the east one of the two south windows), sill 1.0 m.
    r = z.room('304')
    r['windows'] = [w for w in r['windows'] if not (w['wall'] == 'South' and w['offset'] > 0)]
    z.add_door('304', door(R304, 'South', R304_OFFSET, 'Reconfigurable', elevation=R304_SILL))

    # G3's own south wall is a separate 0.25 m layer in front of 304's north wall: give it the matching opening, or the
    # high window is blind from the gallery side (the generic building does not do this for any classroom).
    hw_off, hw_w = HIGH_WIN
    hw = next(w for w in r['windows'] if w['wall'] == 'North')
    z.window('G3', 'South', BAYS[3] + hw_off - GAL_X, hw['elevation'], hw_w, hw['height'])

    # G3: hoarding (full height, full depth) east of 304's corridor door; behind it 304's high window and T3.
    cx = (HOARD_X0 + HOARD_X1) / 2 - GAL_X
    z.fixture('G3', {'id': 'Hoarding_G3', 'type': 'Block', 'center': {'x': round(cx, 6), 'y': G3_H / 2, 'z': 0.0},
                     'size': {'x': round(HOARD_X1 - HOARD_X0, 6), 'y': G3_H, 'z': G3_D}})

    # Bridge far end: the generic open doorway becomes a linked red pair.
    z.remove_door(S('BR3', 'n'))
    z.remove_door(S('N3G', 'br'))
    z.add_door('BR3', door(RB, 'North', 0.0, 'Reconfigurable'))
    z.add_door('N3G', door(RN, 'South', BR_X - NG_X, 'Reconfigurable'))
    z.link(RB, RN)

    z.box(BOX, '304', BOX_START)
