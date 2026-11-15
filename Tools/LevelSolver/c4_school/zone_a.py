"""Zone A · 五楼 / 5th Floor (rooms 501-504, G5, T5). Design: Documentation/GDD/c4/zones/Zone_A_v0.2.md
(master §2.1, §3 row A; deviation from the master's "cabinets in 502" explained there, §1).

Interface (main generator, do not re-create): Sky_502; high fold panels Socket_502_fH / Socket_503_fH (East / West
wall, offset -2.25, sill 1.5); 503 floor cut Socket_503_cF (cross-zone pair with 403's ceiling, zone A); G5 west door
(sill 1.5, from Q5). Zone cap maxActiveFolds = 1 (generator).

Zone content (this module):
  * 503's corridor door stays locked (sealed Fixed pair, stub A3 kept as the real design).
  * Low fold pair: Socket_502_fL / Socket_503_fL on the 502 / 503 South (exterior) walls, offset +2.0, sill 0, each in
    place of the room's east south window (v0.3, Issue #43: v0.2's 502 West / 503 East panels backed onto 501 / 504
    and could never be left; an exterior wall has nothing behind it, clearance 0.64 m).
  * Partition cut: Socket_502_cE (502 East wall) / Socket_503_cW (503 West wall), offset 1.5 (z 0.4..2.6), sill 0.
    Cuttable from either side (a cut that can be walked through from 502 can always be aimed from 502).
  * The 503 display board (展板, two Blocks): stands 0.85-1.05 m in front of 503's west wall, from 1.0 m above the
    floor to the ceiling, plus a return board at its north end. The beam from the high fold passes under it to the
    floor cut; the player cannot see / aim at Socket_503_fH from anywhere in 503, and nobody can arrive through
    503_fH (its exit box overlaps the board). So the light fold can only be made from 502 (aim proof:
    zone_a_proof.py), and after it the player needs a permanent way into 503: the partition cut.
  * 503's corridor-side window is lowered (sill 1.0) so the low panel and the floor cut can be seen (and the low panel
    discovered) from G5 before entering 503.
  * 504 storeroom: a stack of crates (scenery). T5: washroom (scenery). 501: start classroom (empty).
  * Hints: FoldPanelSpotted -> Fold, CutLineSpotted -> Cut (zone A is where both verbs are first met).

Exit condition (solve.py): --zone A --zone-exit Socket_503_cF --zone-goal-light Socket_503_cF, with the aim rules
of zone_a_proof.AIM_RULES (plain solve.py does not model aiming; see zone_a_proof.py).
Initial-state rule (tracer): the beam stops in Room_502.
"""
from .common import S

ZONE = 'A'
STUBBED = False

SOLVED = {
    'links': [(S('502', 'fH'), S('503', 'fH'))],      # the trunk fold (the low fold is replaced by it)
    'cuts': [(S('502', 'cE'), S('503', 'cW')),        # the partition cut (the player's permanent way into 503)
             (S('503', 'cF'), 'Socket_403_cC')],      # the 503 floor cut (cross-zone)
}

# 503 display board (room-local of 503: origin = floor-top centre, x east, z north; west wall inner face x = -4).
BOARD_FRONT = {'id': 'Board_503_Front', 'type': 'Block', 'center': {'x': -3.05, 'y': 2.5, 'z': -2.125},
               'size': {'x': 0.2, 'y': 3.0, 'z': 3.75}}
BOARD_RETURN = {'id': 'Board_503_Return', 'type': 'Block', 'center': {'x': -3.55, 'y': 2.5, 'z': -0.4},
                'size': {'x': 0.9, 'y': 3.0, 'z': 0.3}}
LOW_OFFSET = 2.0           # low fold panels: 502 / 503 South wall, x local +2.0 (the east south window's place)
PARTITION_Z = 1.5          # partition cut centre along the 502 / 503 wall (z); keeps clear of the high fold z -3.35..-1.15


def apply(z):
    from .common import door, window
    z.lock('503')                                     # 503's corridor door: locked (sealed Fixed pair)
    # Low fold pair on the two classrooms' south (exterior) walls, in place of the east one of each room's two south
    # windows: nothing stands behind an exterior wall, so the capsule can reach the trigger plane (Issue #43; v0.2 had
    # them on the 501 / 504 party walls, which could never be left).
    for rid in ('502', '503'):
        r = z.room(rid)
        r['windows'] = [w for w in r['windows'] if not (w['wall'] == 'South' and w['offset'] == LOW_OFFSET)]
        z.add_door(rid, door(S(rid, 'fL'), 'South', LOW_OFFSET, 'Fold'))
    a = z.add_door('502', door(S('502', 'cE'), 'East', PARTITION_Z, 'Cut'))
    b = z.add_door('503', door(S('503', 'cW'), 'West', PARTITION_Z, 'Cut'))
    z.cut(a, b)
    z.fixture('503', dict(BOARD_FRONT))
    z.fixture('503', dict(BOARD_RETURN))
    # 503 corridor-side window: the generic high window (sill 2.7) becomes a normal one (sill 1.0), same span.
    r503 = z.room('503')
    r503['windows'] = [w for w in r503['windows'] if w['wall'] != 'North']
    z.window('503', 'North', 2.0, 1.0, 2.4, 1.6)
    # ... and the matching pane in G5's south wall (the two walls touch; gaze needs glass in both).
    g5 = z.room('G5')
    z.window('G5', 'South', 17.0 + 2.0 - g5['position']['x'], 1.0, 2.4, 1.6)
    z.fixture('504', {'id': 'Crates_504', 'type': 'Block', 'look': 'crates',
                      'center': {'x': 2.6, 'y': 0.6, 'z': -2.6}, 'size': {'x': 2.0, 'y': 1.2, 'z': 2.0}})
    z.hint('FoldPanelSpotted', 'Fold')
    z.hint('CutLineSpotted', 'Cut')
