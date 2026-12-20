#!/usr/bin/env python3
"""Generates Assets/_Project/Data/Levels/Level_C7_Opera.json, chapter 7 (歌剧院) P2b greybox, built act by act.

Design: Documentation/GDD/c7/Level_C7_Concept_v0.2.md (§4.0 P2b puzzle table is authoritative, §3 map, §4.4 path states,
§4.5 item flow, §4.6 acts / zones). Systems: Architecture/Ch7_Carry_Contract.md, Ch7_Stage_Machinery_Contract.md,
Ch6_Phase2_Systems_Contract.md (acts, zones, checkpoints). The generator owns the JSON: change the level here and re-run,
never edit the JSON by hand. Deviations from the design are written next to the code that makes them ("DEVIATION").

Map frame. Rooms follow the footprint of Tools/Blender/ch7/OperaReference/C7_OperaReference.blend (read only; another
line owns it): Unity x = Blender x (east +), Unity z = Blender y (toward the stage +), Unity y = Blender z (up). Interior
extents are taken from the 99_Collision meshes (inner wall faces) and rounded to 0.05 m; neighbouring rooms keep the
engine's 0.5 m between interiors (two 0.25 m walls). The art builder (C7OperaReferenceBuilder) may mirror x on import
(`lateralSign`); this file uses the .blend's own sign (cloakroom on the west, x < 0).

Acts (built so far):
  act 0 序曲 overture: P1 进池座 (tag 07 -> locker 07 -> ticket -> foyer ticket gate -> stalls door) and
                       P2 上包厢层 (mezzanine red door CONNECT -> box-level corridor LCORR1; arriving there starts act 1).
  act 1 第一幕 act1:   P3 找到 13 号包厢 (the box corridor is cut by a fire door; box 02's partition window shows box
                       03's red back door; CONNECT a box door to it, through box 03's side door into LCORRX, whose box
                       doors start at 13; box 13 hangs over the fly tower: the FLY red door through its window, the 「月」
                       page) and P4 上舞台 (gallery follow spot white on the pit lintel -> pit door powered; the baton
                       from the usher's desk into the podium rest -> the pit lift rises to stage level -> the stage).
  intermission 幕间:   act 1 ends by putting the 「月」 page into its holder by the forestage work door (110), which
                       then opens into WINGR (arriving there starts the intermission). P5 拿到「街」 (the scenery cube's
                       only ROTATE turns its high north door into a floor hatch down to the under-stage) and P6 拿到「门」
                       (the foyer programme into the green salon painting's matching holder opens the hidden door). Both
                       pages on the WINGR page clip open door 406: the fly stair.
  act2: return to box 13, light the moon, then cross the painted door to the foyer.
  finale: release the curtain page, change the prompt book, and walk into the sanctuary street.
Later acts are added as functions (act_tables() returns the list; each act appends its rooms in rooms()).

Door nameplates (user 2026-12-09): every door has an authored `label`, numbers / symbols only, never the destination:
three-digit door numbers by level (1xx ground, 2xx box level, 3xx gallery / fly), box doors 01-13 like real boxes,
the fire door "×" (also on the two sides of box 03's side door, which is the fire door seen from behind).

Usage (repo root):
  /opt/miniconda3/bin/python3 Tools/LevelSolver/gen_c7_opera.py          # write the JSON
  /opt/miniconda3/bin/python3 Tools/LevelSolver/gen_c7_opera.py --check  # exit 1 if the JSON differs
"""
import json
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent

LEVEL_ID = 'Level_C7_Opera'
LEVEL_PATH = ROOT / f'Assets/_Project/Data/Levels/{LEVEL_ID}.json'

MEZZ_Y = 3.2        # mezzanine / box-level floor (COL_99_02_MezzPlatforms, COL_99_04_DressCircle top 3.20)
STEP_RISE = 0.2     # foyer stair: 16 risers of 0.2 m (PlayerTuning.stepHeight 0.3)


def r4(x):
    return round(float(x), 4)


def V(x, y, z):
    return {'x': r4(x), 'y': r4(y), 'z': r4(z)}


def room(rid, x0, x1, z0, z1, y, h, name=None, **extra):
    """A room from its interior extents (world x0..x1, z0..z1), floor y and height."""
    r = {'roomId': rid}
    if name:
        r['nameKey'] = name
    r.update({'position': V((x0 + x1) / 2, y, (z0 + z1) / 2), 'size': V(x1 - x0, h, z1 - z0), 'ceiling': True})
    r.update(extra)
    r.setdefault('doors', [])
    return r


def door(sid, wall, offset, kind='Fixed', **extra):
    d = {'socketId': sid, 'wall': wall, 'offset': r4(offset), 'kind': kind, 'label': LABELS[sid]}
    d.update(extra)
    return d


FIRE = '\u00d7'   # ×: the fire door (in the UI font subset, Tools/subset_ui_font.py SYMBOLS)
# One number per doorway: both sides of a door carry the same plate. Authored labels may repeat (DoorLabels).
LABELS = {
    # act 0
    'Socket_FOY_Main': '101', 'Socket_FOY_W': '102', 'Socket_FOY_E': '103', 'Socket_FOY_N': '104',
    'Socket_FOY_SW': '201', 'Socket_FOY_SE': '202',
    'Socket_MEZZ_SW': '201', 'Socket_MEZZ_SE': '202', 'Socket_MEZZ_NW': '203', 'Socket_MEZZ_NE': '204', 'Socket_MEZZ_R': '205',
    'Socket_WC_E': '102', 'Socket_WC_N': '105', 'Socket_WC_W': '106', 'Socket_CLOAK_S': '105',
    'Socket_STALLS_S': '104', 'Socket_STALLS_PIT': '107',
    'Socket_LC1_S': '203', 'Socket_LC1_R': '206', 'Socket_LC1_N': FIRE, 'Socket_LC1_W': '207',
    'Socket_LC1_01': '01', 'Socket_LC1_02': '02',
    # act 1
    'Socket_L01_B': '01', 'Socket_L02_B': '02', 'Socket_L03_B': '03', 'Socket_L03_N': FIRE,
    'Socket_LX_S': FIRE, 'Socket_LX_13': '13', 'Socket_LX_14': '14',
    'Socket_L13_S': '13', 'Socket_L13_R': '13',
    'Socket_US_E': '207', 'Socket_US_T': '301', 'Socket_GAL_W': '301',
    'Socket_PIT_S': '107', 'Socket_PIT_N': '108',
    'Socket_STAGE_S': '108', 'Socket_STAGE_W': '109', 'Socket_STAGE_E': '110',
    'Socket_FLY_R': '302',
    # intermission (2026-12-09). Backstage at stage level (wings, back corridor, store, cube, fly stair) is 4xx, the
    # under-stage 5xx; the house-side green salon stays on the ground-floor 1xx. The work door keeps its stage number 110.
    'Socket_WR_W': '110', 'Socket_WL_E': '109', 'Socket_WR_N': '401', 'Socket_XC_WR': '401', 'Socket_WL_N': '402',
    'Socket_XC_WL': '402', 'Socket_XC_ST': '403', 'Socket_ST_S': '403', 'Socket_ST_N': '404', 'Socket_CUBE_S': '404',
    'Socket_CUBE_H': '405', 'Socket_UND_C': '405', 'Socket_UND_W': '501', 'Socket_PIT_W': '501',
    'Socket_WL_W': '406', 'Socket_FS_E': '406',
    'Socket_FOY_G': '111', 'Socket_GR_W': '111', 'Socket_GR_P': '112', 'Socket_AL_W': '112',
}


def block(fid, x0, x1, y0, y1, z0, z1):
    """A Block fixture from room-local extents."""
    return {'id': fid, 'type': 'Block', 'center': V((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2),
            'size': V(x1 - x0, y1 - y0, z1 - z0)}


def local_x(r, wx):
    return wx - r['position']['x']


def local_z(r, wz):
    return wz - r['position']['z']


# ---------------------------------------------------------------------------------------------------------------------
# Act 0 · 序曲 overture
# ---------------------------------------------------------------------------------------------------------------------
# FOYER (01_GrandFoyer): inner walls x ±10.25, front 0.23, clock wall 13.78, ceiling 9.92.
# DEVIATION: the foyer room stops at z 10.35, where the mezzanine platform starts (the .blend's mezzanine is a balcony
# inside the foyer volume, y 10.6–14.1; an engine room cannot hold a second floor). Under the mezzanine (z 10.6–14.1,
# y 0–3.2) is no room: the stalls door sits in the foyer's north wall and joins the stalls 4 m further on (a seamless
# Fixed link). Interior x ±10.35 so the walls end at ±10.6 like the .blend's.
FOYER_X, FOYER_Z0, FOYER_Z1, FOYER_H = 10.35, 0.25, 10.35, 9.9
STAIR_X = 6.5        # the two flights' centre lines (COL_99_01_GrandStair±1: x 4.21–8.84)
STAIR_W = 3.0
STAIR_Z0 = 4.25      # foot of the flights (GrandStair y 4.19)
STAIR_LANDING = 1.3  # top landing depth in front of the stair-top doors
PROG_RACK_Z = (0.9, 1.7)   # the programme rack by the main entrance, on the west wall (world z)
PROG_RACK_H = 1.1
PROGRAMME_CODE = 'mss'     # ItemMarks: programme:mss = "◐★★" (moon, star, star), P6's row on the green salon's painting
GREEN_Z = 7.85             # the green salon's door in the foyer's east wall (world z, its centre)

# MEZZ (02_FoyerMezzanine, platforms y 10.6–14.13 at 3.2). It runs on past the foyer's side walls to the box-level
# corridors (x ±14.1) because the box level is reached from its two ends.
MEZZ_X, MEZZ_Z0, MEZZ_Z1, MEZZ_H = 14.1, 10.85, 13.85, 4.2
ROPE_X = 12.6        # the two rope-sealed passages to the box level (concept §4.4: overture = sealed)
GALLERY_X, GALLERY_W = 3.3, 2.8   # the glazed bays between foyer and mezzanine (one each side of the stalls door)
MEZZ_RED_X = -9.5    # P2's red door: north wall, clear of the stalls (x ±7.75) and of LCORR1 (x <= -10.85) behind it

# WCORR / CLOAK (08_PublicAmenities): west lobby x -20.74..-10.60, corridor y 1.29..4.85 (room fronts 4.85–5.07),
# cloakroom x -16.14..-10.60 behind the fronts (services divider at -16.2), north wall 10.5. Door line z 3.48 and the
# cloakroom door x -13.18 are the .blend's walk-check points (C7OperaReferenceBuilder "foyer to cloakroom counter").
WCORR = (-20.5, -10.85, 1.3, 4.85, 3.85)
CLOAK = (-15.95, -10.85, 5.35, 10.35, 3.7)
LOBBY_DOOR_Z = 3.48
CLOAK_DOOR_X = -13.18

# STALLS (03_Stalls: x ±12.47, y 14.08–42.12, roof 11.46).
# DEVIATION: the stalls room is 15 m wide (x ±7.5), not 25 m: the box level (boxes + corridor, act 1) needs its own
# rooms on both sides (the .blend's boxes and dress circle are balconies inside the auditorium volume). It ends at
# z 40.4, short of the pit / apron (act 1). Height 11.4 as in the .blend.
STALLS = (-7.5, 7.5, 14.4, 40.4, 11.4)
# LCORR1: the west box-level corridor (04_PrivateBoxes; the .blend's corridor behind the boxes is x -12.5..-10.6, 1.9 m).
# DEVIATION: 3 m wide at x -14.1..-11.1 (the slice's corridor width, concept §3 "包厢放宽"), 1.6 m outside the house
# shell; the strip x -10.85..-7.75 between it and the stalls is left for the boxes / dress circle of act 1.
LCORR1 = (-14.1, -11.1, 14.4, 26.4, 3.8)   # 3.8 high (2026-12-09): room for door plates above the doors
SPY_Z = 16.9         # the stalls' high west window and LCORR1's east window line up here; LCORR1's red door faces them


def foyer():
    r = room('Room_FOYER', -FOYER_X, FOYER_X, FOYER_Z0, FOYER_Z1, 0.0, FOYER_H, name='c7.room.foyer')
    zc = r['position']['z']
    r['doors'] = [
        # the main entrance (street side). Stage kind already: in act 2 / the finale the prompt book links the painted
        # door to it (slice Socket_FOY_Main). Unlinked = sealed.
        door('Socket_FOY_Main', 'South', 0, 'Stage'),
        door('Socket_FOY_W', 'West', LOBBY_DOOR_Z - zc),
        door('Socket_FOY_E', 'East', LOBBY_DOOR_Z - zc),           # east annex (ECORR), not built yet: sealed
        door('Socket_FOY_N', 'North', 0, powered=False),            # the stalls door: P1's ticket gate powers it
        door('Socket_FOY_SW', 'North', -STAIR_X, elevation=MEZZ_Y),  # stair tops into the mezzanine
        door('Socket_FOY_SE', 'North', STAIR_X, elevation=MEZZ_Y),
        # intermission P6: the green salon (07_SalonsAndService's green salon, east of the foyer). Linked only from the
        # intermission's table: unlinked = sealed in the overture and act 1.
        door('Socket_FOY_G', 'East', GREEN_Z - zc),
    ]
    # the mezzanine above, seen through two glazed bays either side of the stalls door (a window may not share its span
    # along the wall with a door, even far above it)
    r['windows'] = [{'wall': 'North', 'offset': s * GALLERY_X, 'elevation': 4.2, 'width': GALLERY_W, 'height': 2.2} for s in (-1, 1)]
    fx = []
    hz = (FOYER_Z1 - FOYER_Z0) / 2
    z_top = hz - STAIR_LANDING        # local z where the landing starts
    z_foot = STAIR_Z0 - zc
    risers = int(round(MEZZ_Y / STEP_RISE))     # 16; the last riser is the landing
    tread = (z_top - z_foot) / (risers - 1)
    for side, sx in (('W', -STAIR_X), ('E', STAIR_X)):
        x0, x1 = sx - STAIR_W / 2, sx + STAIR_W / 2
        for k in range(1, risers):
            fx.append(block(f'Stair{side}_{k:02d}', x0, x1, 0, STEP_RISE * k, z_foot + tread * (k - 1), z_foot + tread * k))
        # 1 mm under the sill: float32 top == sill counts as overlapping the stair-top door's trigger zone (ch6 note)
        fx.append(block(f'Stair{side}_Landing', x0, x1, 0, MEZZ_Y - 0.001, z_top, hz - 0.001))
    # the ticket gate: a waist-high stand in front of the stalls door, between the flights
    gate_z = 7.6 - zc
    fx.append(block('TicketGate', -0.45, 0.45, 0, 0.95, gate_z - 0.3, gate_z + 0.3))
    # the programme rack by the main entrance (concept §4.5: the programme, P6). A waist-high stand on the west wall.
    rz0, rz1 = PROG_RACK_Z
    rx = -FOYER_X + 0.001
    fx.append(block('ProgrammeRack', rx, rx + 0.5, 0, PROG_RACK_H, rz0 - zc, rz1 - zc))
    r['fixtures'] = fx
    r['itemSlots'] = [
        {'id': 'Gate_Foyer', 'position': V(0, 0.95, gate_z), 'yaw': 180, 'accepts': {'kind': 'ticket'},
         'powers': ['Socket_FOY_N'], 'lock': True, 'nameKey': 'c7.slot.ticketGate', 'size': V(0.5, 0.3, 0.4)},
        {'id': 'Rack_FOY', 'position': V(rx + 0.25, PROG_RACK_H, (rz0 + rz1) / 2 - zc), 'yaw': 90,
         'accepts': {'kind': 'programme'}, 'nameKey': 'c7.slot.programmeRack', 'size': V(0.4, 0.3, 0.5)},
    ]
    return r


def mezz():
    r = room('Room_MEZZ', -MEZZ_X, MEZZ_X, MEZZ_Z0, MEZZ_Z1, MEZZ_Y, MEZZ_H, name='c7.room.mezzanine')
    r['doors'] = [
        door('Socket_MEZZ_SW', 'South', -STAIR_X),
        door('Socket_MEZZ_SE', 'South', STAIR_X),
        # concept §4.4: foyer double stair -> box level is sealed in the overture (rope + enabled:false); act 1 opens it.
        # DEVIATION: no rope fixture yet: fixtures cannot be switched per act, and a rope Block would still stand in
        # act 1. The rope is left to the art pass (or a per-act decoration later).
        door('Socket_MEZZ_NW', 'North', -ROPE_X, enabled=False),
        door('Socket_MEZZ_NE', 'North', ROPE_X, enabled=False),     # east box-level corridor (LCORR2), not built yet
        door('Socket_MEZZ_R', 'North', MEZZ_RED_X, 'Reconfigurable'),
    ]
    r['windows'] = [{'wall': 'South', 'offset': s * GALLERY_X, 'elevation': 1.0, 'width': GALLERY_W, 'height': 2.2} for s in (-1, 1)]
    return r


def wcorr():
    x0, x1, z0, z1, h = WCORR
    r = room('Room_WCORR', x0, x1, z0, z1, 0.0, h, name='c7.room.westLobby')
    r['doors'] = [
        door('Socket_WC_E', 'East', local_z(r, LOBBY_DOOR_Z)),
        door('Socket_WC_N', 'North', local_x(r, CLOAK_DOOR_X)),
        door('Socket_WC_W', 'West', local_z(r, LOBBY_DOOR_Z)),     # SIDE EXIT to the courtyard (YARD), not built: sealed
    ]
    return r


# Cloakroom (§4.0 P1, concept §4.5 / §6.3: the one "open a box, get an item" of the chapter).
# Counter across the front (COL_99_08_CloakroomCounter y 7.13–7.99), open at its east end; behind it, along the north
# wall, a ledge with twelve tag holders (Locker_01..12, each takes only its own number) under twelve lockers. Locker 07
# has a niche closed by a small door (a platform driven by Locker_07): tag 07 on its holder -> the door slides up ->
# the ticket in the niche. Numbers are signs above the lockers (info puzzle: numbers only, concept §0).
LOCKERS = 12
LOCKER_W = 0.42
LOCKER_FACE = 2.0     # local z of the lockers' front face (north wall at +2.5)
LEDGE_TOP = 0.9
NICHE = (1.3, 1.75)   # niche 07 bottom / top (local y)
# side quest N1 (CLOAK-local): compartment 13 on the west wall, behind the counter
L13_X, L13_FACE, L13_Z = -1.85, -2.2, (0.45, 1.25)   # the ledge's front, the panel's face, the case's south / north ends
TICKET_LOCKER = 7


def locker_x(i):
    return -LOCKER_W * LOCKERS / 2 + LOCKER_W * (i - 0.5)


def cloak():
    x0, x1, z0, z1, h = CLOAK
    r = room('Room_CLOAK', x0, x1, z0, z1, 0.0, h, name='c7.room.cloakroom')
    r['doors'] = [door('Socket_CLOAK_S', 'South', local_x(r, CLOAK_DOOR_X))]
    hx, hz = (x1 - x0) / 2 - 0.001, (z1 - z0) / 2 - 0.001   # 1 mm off the walls: float32 must stay inside the room
    xl, xr = locker_x(TICKET_LOCKER) - LOCKER_W / 2, locker_x(TICKET_LOCKER) + LOCKER_W / 2
    top, l13z = 2.2, sum(L13_Z) / 2
    r['fixtures'] = [
        block('CloakCounter', -hx, 1.0, 0, 1.0, -0.72, 0.14),
        block('LockerLedge', -hx, hx, 0, LEDGE_TOP, 1.6, hz),
        block('Lockers_W', -hx, xl, LEDGE_TOP, top, LOCKER_FACE, hz),
        block('Lockers_E', xr, hx, LEDGE_TOP, top, LOCKER_FACE, hz),
        block('Locker07_Below', xl, xr, LEDGE_TOP, NICHE[0], LOCKER_FACE, hz),
        block('Locker07_Above', xl, xr, NICHE[1], top, LOCKER_FACE, hz),
        block('Locker07_Back', xl, xr, NICHE[0], NICHE[1], hz - 0.1, hz),
        # side quest N1: compartment 13, behind a panel of the west wall (no row, no plate: the twelve stay the room's
        # puzzle). A ledge for its tag holder, the niche set back in the middle.
        block('Locker13_Ledge', -hx, L13_X, 0, LEDGE_TOP, L13_Z[0], L13_Z[1]),
        block('Locker13_Below', -hx, L13_FACE, LEDGE_TOP, NICHE[0], L13_Z[0], L13_Z[1]),
        block('Locker13_Above', -hx, L13_FACE, NICHE[1], 2.2, L13_Z[0], L13_Z[1]),
        block('Locker13_S', -hx, L13_FACE, NICHE[0], NICHE[1], L13_Z[0], l13z - LOCKER_W / 2),
        block('Locker13_N', -hx, L13_FACE, NICHE[0], NICHE[1], l13z + LOCKER_W / 2, L13_Z[1]),
    ]
    slots = [{'id': 'Counter_C', 'position': V(-0.8, 1.0, -0.29), 'yaw': 180, 'accepts': {'kind': 'tag'},
              'nameKey': 'c7.slot.counter'}]
    for i in range(1, LOCKERS + 1):
        # lock (2026-12-09): the attendant keeps the tag, the compartment stays open (and the act-1 state stays small)
        slots.append({'id': f'Locker_{i:02d}', 'position': V(locker_x(i), LEDGE_TOP, 1.8), 'yaw': 180,
                      'accepts': {'kind': 'tag', 'code': f'{i:02d}'}, 'nameKey': 'c7.slot.locker', 'size': V(0.3, 0.25, 0.3),
                      'lock': True})
    slots.append({'id': 'Locker07_Niche', 'position': V(locker_x(TICKET_LOCKER), NICHE[0] + 0.01, (LOCKER_FACE + hz - 0.1) / 2),
                  'yaw': 180, 'accepts': {'kind': 'ticket'}, 'nameKey': 'c7.slot.locker', 'size': V(0.3, 0.3, 0.3)})
    # N1: the tray on the counter only takes tag 13 (it waits there when an act starts with it in hand), then compartment
    # 13's holder and niche. 'lock': the attendant keeps the tag, as for the other twelve.
    slots += [{'id': 'Counter_13', 'position': V(0.2, 1.0, -0.29), 'yaw': 180, 'accepts': {'kind': 'tag', 'code': '13'},
               'nameKey': 'c7.slot.counter'},
              {'id': 'Locker_13', 'position': V(L13_X - 0.18, LEDGE_TOP, l13z), 'yaw': 90,
               'accepts': {'kind': 'tag', 'code': '13'}, 'nameKey': 'c7.slot.locker', 'size': V(0.3, 0.25, 0.3), 'lock': True},
              {'id': 'Locker13_Niche', 'position': V((-hx + L13_FACE) / 2, NICHE[0] + 0.01, l13z), 'yaw': 90,
               'accepts': {'kind': 'ticket', 'code': '13'}, 'nameKey': 'c7.slot.locker', 'size': V(0.26, 0.3, 0.3)}]
    r['itemSlots'] = slots
    r['items'] = [
        {'id': 'Ticket_13', 'kind': 'ticket', 'code': '13', 'slot': 'Locker13_Niche', 'keep': True, 'spare': 'Tray_13'},
        {'id': 'Tag_07', 'kind': 'tag', 'code': '07', 'slot': 'Counter_C'},
        {'id': 'Ticket_07', 'kind': 'ticket', 'code': '07', 'slot': 'Locker07_Niche'},
    ]
    # the niche's door: in front of the lockers' face, slides up 0.5 m while tag 07 hangs on its holder
    r['platforms'] = [{'id': 'Locker07_Door', 'center': V(locker_x(TICKET_LOCKER), NICHE[0], LOCKER_FACE - 0.05),
                       'size': V(LOCKER_W, NICHE[1] - NICHE[0], 0.1), 'axis': 'Y', 'stops': [0, 0.5], 'initialStop': 0,
                       'speed': 1.0, 'drivenBy': f'Locker_{TICKET_LOCKER:02d}'},
                      {'id': 'Locker13_Door', 'center': V(L13_FACE + 0.05, NICHE[0], l13z),
                       'size': V(0.1, NICHE[1] - NICHE[0], LOCKER_W), 'axis': 'Y', 'stops': [0, 0.5], 'initialStop': 0,
                       'speed': 1.0, 'drivenBy': 'Locker_13'}]
    return r


# Numbers (user 2026-12-09): no signs above the lockers any more. Each compartment carries its number on its own small
# door (greybox dressing, Editor/C7GreyboxDressing.cs: render-only panels, dividers and numbers cloned from locker 07's
# moving door, whose number rides on it), so the opened door never hides "07".


# ---------------------------------------------------------------------------------------------------------------------
# Box level (act 0 shell, act 1 content)
# ---------------------------------------------------------------------------------------------------------------------
# Boxes (04_PrivateBoxes; the .blend has 22 bays on a horseshoe, this greybox keeps 12 numbered boxes, 6 a side, like
# the house plan). DEVIATION: straight rows in the strip between LCORR1 and the stalls (concept §3 "包厢放宽"):
# interiors x -10.35..-8.0 (west) / 8.0..10.35 (east), 2.35 m deep and 2.8 m along the house. The strip is kept clear
# south of z 18.5: the act-0 spy line (stalls window -> LCORR1 window -> its red door) and MEZZ_R's back need it.
# Between LCORR1's east wall and the boxes' back walls there is 0.25 m (red doors need room behind them, #43).
BOX_Y, BOX_H = MEZZ_Y, 3.8   # 3.8: a door plate fits above a door (GreyboxRoomBuilder: else beside it, in the wall)
BOX_X = (-10.35, -8.0)
BOX03_X = (-11.6, -8.0)       # box 03 is past LCORR1's north end, so it can be wider (its side door needs 2.5 m)
# west boxes 01-06, south to north; box 02 runs to LCORR1's end, box 03 is behind the fire door, 04 keeps 0.8 m off
# box 03's side door (#43)
BOX_Z = [(18.75, 21.55), (22.05, 26.4), (26.9, 29.7), (30.5, 33.3), (33.8, 36.6), (37.1, 39.9)]
BALUSTRADE = (0.9, 1.8)       # box front opening (elevation, height): world y 4.1-5.9
# box 02's front opening sits in its south part: otherwise a line from the stalls through it and both partition panes
# reaches box 03's red back door (solver gaze, 2026-12-09); only box 02's own floor may see it
FRONT_02 = (23.0, 1.6)        # world z centre, width
PARTITION_X = -9.675          # the partition windows between boxes 01/02 and 02/03 (world x centre, 1.1 m wide)
PARTITION = (0.9, 1.6, 1.1)   # elevation, height, width

# LCORR1 (act 1 doors): box doors 01 / 02 on the east wall, the usher's stair (207) on the west wall, the fire door at
# the north end, a lectern with a page clip (the act's free-the-hands place for the 「月」 page).
LC1_DOOR_Z = {1: 20.15, 2: 24.0}
LC1_W_Z = 25.0


SEAT13_Z, SEAT13_POST = 0.98, (-1.18, -0.98)  # N3, STALLS-local: the post stands before row 05's aisle seat (z 0.3-0.9)


def stalls():
    x0, x1, z0, z1, h = STALLS
    r = room('Room_STALLS', x0, x1, z0, z1, 0.0, h, name='c7.room.stalls')
    hz = (z1 - z0) / 2
    r['doors'] = [
        door('Socket_STALLS_S', 'South', 0),
        # act 1 P4: the pit door in the north wall under the stage front; the gallery spot on its lintel powers it
        door('Socket_STALLS_PIT', 'North', 0, powered=False),
    ]
    # high on the west wall: look up through it and across into the box-level corridor (P2's target red door)
    wins = [{'wall': 'West', 'offset': local_z(r, SPY_Z), 'elevation': 2.8, 'width': 2.4, 'height': 2.8}]
    # each box's front (balustrade opening) on the side walls; box 03's curtain is drawn (a Block inside it)
    for i, (a, b) in enumerate(BOX_Z):
        for wall in ('West', 'East'):
            zc, w = front_of(i + 1 if wall == 'West' else 12 - i, a, b)
            wins.append({'wall': wall, 'offset': local_z(r, zc), 'elevation': BOX_Y + BALUSTRADE[0],
                         'width': w, 'height': BALUSTRADE[1]})
    # the gallery (楼座) above the mezzanine looks in high on the south wall, clear of the stalls door's span
    wins.append({'wall': 'South', 'offset': GALLERY_WIN_X, 'elevation': GALLERY_Y + GALLERY_WIN[0], 'width': GALLERY_WIN[2],
                 'height': GALLERY_WIN[1]})
    r['windows'] = wins
    fx = []
    # seat rows either side of a 2.4 m centre aisle (greybox; 0.45 m: step-on height needs a jump, the aisle is clear)
    for k in range(10):
        zc = 20.0 + 1.6 * k - r['position']['z']
        fx.append(block(f'RowW_{k:02d}', -6.8, -1.2, 0, 0.45, zc - 0.3, zc + 0.3))
        fx.append(block(f'RowE_{k:02d}', 1.2, 6.8, 0, 0.45, zc - 0.3, zc + 0.3))
    # the stage front (sealed by the rail, concept §4.4), split by the aisle to the pit door; side rails keep the apron
    # out of reach from the aisle
    ax = (x1 - x0) / 2 - 0.001
    for side, (a, b) in (('W', (-ax, -PIT_AISLE)), ('E', (PIT_AISLE, ax))):
        fx.append(block(f'ApronFront{side}', a, b, 0, 0.85, hz - 1.5, hz - 0.001))
        fx.append(block(f'ApronRail{side}', a, b, 0, 1.9, hz - 1.6, hz - 1.5))
    fx.append(block('ApronRailAisleW', -PIT_AISLE - 0.1, -PIT_AISLE, 0, 1.9, hz - 1.5, hz - 0.001))
    fx.append(block('ApronRailAisleE', PIT_AISLE, PIT_AISLE + 0.1, 0, 1.9, hz - 1.5, hz - 0.001))
    # P4: the pit lintel sensor (white light is enough: no colour), above the pit door
    # latch (user 2026-12-09, decision 2): once the gallery spot has lit it, the pit door keeps its power (until a full
    # restart / the next act's start, Ch7_Stage_Machinery_Contract §8)
    fx.append({'id': 'Sensor_Pit', 'type': 'Sensor', 'face': 'North', 'center': V(0, PIT_SENSOR_Y, hz),
               'powers': ['Socket_STALLS_PIT'], 'latch': True})
    # side quest N3: seat 13 is the aisle seat of west row 05. A slim post just before it carries the ticket clip (the view
    # from the seat is the AudienceSeat component, Editor/OperaBackstage.Seat.cs). The tray inside the foyer door is
    # where ticket 13 waits when an act starts with it in hand: not the clip itself, which counts as having sat down.
    fx.append(block('Seat13_Post', *SEAT13_POST, 0, 0.9, SEAT13_Z - 0.1, SEAT13_Z + 0.1))
    fx.append(block('Tray13_Stand', -2.1, -1.7, 0, 1.0, -hz + 0.1, -hz + 0.5))
    r['fixtures'] = fx
    ticket13 = {'kind': 'ticket', 'code': '13'}
    r['itemSlots'] = [
        {'id': 'Seat13_Clip', 'position': V(sum(SEAT13_POST) / 2, 0.9, SEAT13_Z), 'yaw': 0, 'accepts': ticket13,
         'nameKey': 'c7.slot.seatClip', 'size': V(0.2, 0.25, 0.22)},
        {'id': 'Tray_13', 'position': V(-1.9, 1.0, -hz + 0.3), 'yaw': 180, 'accepts': ticket13,
         'nameKey': 'c7.slot.ticketTray', 'size': V(0.3, 0.25, 0.3)},
    ]
    return r


def box_front_width(a, b):
    return min(2.0, (b - a) - 0.6)


def front_of(i, a, b):
    """(world z centre, width) of box i's front opening."""
    return FRONT_02 if i == 2 else ((a + b) / 2, box_front_width(a, b))


def stalls_signs(r):
    """Box numbers under each box front, on the stalls' side walls (west 01-06 from the back, east 07-12 from the stage)."""
    signs = []
    for i, (a, b) in enumerate(BOX_Z):
        zc = (a + b) / 2
        signs.append({'text': f'{i + 1:02d}', 'position': V(STALLS[0] + 0.03, BOX_Y + BALUSTRADE[0] - 0.3, front_of(i + 1, a, b)[0]),
                      'yawDegrees': -90, 'letterHeight': 0.32})
        signs.append({'text': f'{12 - i:02d}', 'position': V(STALLS[1] - 0.03, BOX_Y + BALUSTRADE[0] - 0.3, zc),
                      'yawDegrees': 90, 'letterHeight': 0.32})
    return signs


def lcorr1():
    x0, x1, z0, z1, h = LCORR1
    r = room('Room_LCORR1', x0, x1, z0, z1, MEZZ_Y, h, name='c7.room.logeCorridor')
    r['doors'] = [
        door('Socket_LC1_S', 'South', 0, enabled=False),             # to the mezzanine (rope-sealed in the overture)
        door('Socket_LC1_R', 'West', local_z(r, SPY_Z), 'Reconfigurable'),
        # the fire door (act 1 P3): Fixed, never linked, so it never opens
        door('Socket_LC1_N', 'North', 0),
        door('Socket_LC1_W', 'West', local_z(r, LC1_W_Z)),            # the usher's stair up to the gallery (act 1)
        # box back doors: red on both sides (concept §4.1 M4); sealed in the overture (enabled false), act 1 opens them
        door('Socket_LC1_01', 'East', local_z(r, LC1_DOOR_Z[1]), 'Reconfigurable', enabled=False),
        door('Socket_LC1_02', 'East', local_z(r, LC1_DOOR_Z[2]), 'Reconfigurable', enabled=False),
    ]
    r['windows'] = [{'wall': 'East', 'offset': local_z(r, SPY_Z), 'elevation': 0.2, 'width': 2.4, 'height': 2.4}]
    hx = (x1 - x0) / 2 - 0.001
    lz = local_z(r, LECTERN_Z)
    r['fixtures'] = [block('Lectern_LC1', -hx, -hx + 0.5, 0, 1.0, lz - 0.3, lz + 0.3)]
    r['itemSlots'] = [{'id': 'Clip_LC1', 'position': V(-hx + 0.25, 1.0, lz), 'yaw': -90, 'accepts': {'kind': 'score'},
                       'nameKey': 'c7.slot.pageClip', 'size': V(0.3, 0.3, 0.4)}]
    return r


LECTERN_Z = 21.9


def box(i):
    """Box i (1-12). West 01-06, east 07-12 (07 nearest the stage). Only 01-03 have doors (the act-1 puzzle); 04-12
    are seen from the stalls only. DEVIATION: they have no back doors (their corridors are not built; a door would put
    them on the scanner plan as discovered rooms, and box 13 is drawn where box 04 is: the plan must not show a 13th
    place)."""
    west = i <= 6
    a, b = BOX_Z[i - 1] if west else BOX_Z[12 - i]
    x0, x1 = (BOX03_X if i == 3 else BOX_X) if west else (-BOX_X[1], -BOX_X[0])
    r = room(f'Room_LOGE{i:02d}', x0, x1, a, b, BOX_Y, BOX_H, name='c7.room.box')
    front = 'East' if west else 'West'
    zc, w = front_of(i, a, b)
    r['windows'] = [{'wall': front, 'offset': local_z(r, zc), 'elevation': BALUSTRADE[0], 'width': w,
                     'height': BALUSTRADE[1]}]
    if i in (1, 2, 3):
        doors = []
        if i in (1, 2):
            doors.append(door(f'Socket_L{i:02d}_B', 'West', local_z(r, LC1_DOOR_Z[i]), 'Reconfigurable', enabled=False))
        else:
            doors.append(door('Socket_L03_B', 'West', 0, 'Reconfigurable', enabled=False))
            # the side door to where box 04 should be: it is the fire door seen from behind (LCORRX's south door)
            doors.append(door('Socket_L03_N', 'North', 0))
        r['doors'] = doors
        # partition windows (low partitions between neighbouring boxes): 01|02 and 02|03
        px = local_x(r, PARTITION_X)
        if i in (1, 2):
            r['windows'].append({'wall': 'North', 'offset': px, 'elevation': PARTITION[0], 'width': PARTITION[2], 'height': PARTITION[1]})
        if i in (2, 3):
            r['windows'].append({'wall': 'South', 'offset': px, 'elevation': PARTITION[0], 'width': PARTITION[2], 'height': PARTITION[1]})
        if i == 3:
            # its curtain is drawn: nobody sees its red back door from the stalls, only from box 02 next door
            hx, hz = (x1 - x0) / 2 - 0.001, (b - a) / 2 - 0.001
            r['fixtures'] = [block('Curtain_L03', hx - 0.35, hx, BALUSTRADE[0] - 0.1, BOX_H - 0.001, -hz, hz)]
    return r


# LCORRX: the corridor behind the fire door, box numbers from 13 (impossible space ①, concept §4.3). It is somewhere
# else entirely (x -45); the scanner plan draws it where LCORR1's continuation would be (planOffset), so the plan still
# shows one corridor and twelve box places. Box 03's side door (north) leads seamlessly into its south door.
LCORRX = (-45.0, -42.0, 26.9, 38.9, 3.8)
LCORRX_DRAWN_X = -13.1        # drawn centre x (between LCORR1's line and box 03)
LX_13_Z, LX_14_Z = 31.9, 35.2  # drawn next to box 04 / 05's places


def lcorrx():
    x0, x1, z0, z1, h = LCORRX
    r = room('Room_LCORRX', x0, x1, z0, z1, MEZZ_Y, h, name='c7.room.logeCorridor')
    r['planOffset'] = V(LCORRX_DRAWN_X - (x0 + x1) / 2, 0, 0)
    r['doors'] = [
        door('Socket_LX_S', 'South', 0),
        door('Socket_LX_13', 'East', local_z(r, LX_13_Z)),
        # sealed: behind it would be box 14. Side quest N2: the 「13」 page opens it onto the stage's painted door (Stage
        # kind, so only the prompt book ever links it; disabled until that cue runs).
        door('Socket_LX_14', 'East', local_z(r, LX_14_Z), 'Stage', enabled=False),
    ]
    r['fixtures'] = [block('Bench_LX', -1.499, -0.9, 0, 0.45, -1.5, 1.5)]
    return r


# LOGE13: the slice's box 13 (Sandbox_Opera_Slice_01, user-approved P2a), unchanged inside: 3.6 x 3.7 x 3.6, the gel
# rack (moon-blue, amber) on the north wall, the follow spot over the ledge with its port under it, the 「月」 page on
# the ledge. It hangs east of the stage tower at the fly gallery's height (stage floor + 6.75); the window in its west
# wall looks through the stage's east window across the stage to the FLY red door. Its own red door (P7, act 2) is
# sealed until then (enabled false; act 2's table opens it).
LOGE13 = (12.5, 16.1, 48.1, 51.7, 7.6, 3.7)

CASE13 = (1.08, 1.74)   # N1's wall case, local x (clear of the red door 13 on the east wall, z < 1.2)


def loge13():
    x0, x1, z0, z1, y, h = LOGE13
    r = room('Room_LOGE13', x0, x1, z0, z1, y, h, name='c7.room.box')
    bx0, bx1 = BOX_X
    bz0, bz1 = BOX_Z[3]
    r['planOffset'] = V((bx0 + bx1) / 2 - (x0 + x1) / 2, BOX_Y - y, (bz0 + bz1) / 2 - (z0 + z1) / 2)
    r['doors'] = [
        door('Socket_L13_S', 'South', 0),
        door('Socket_L13_R', 'East', 0, 'Reconfigurable', enabled=False),
    ]
    r['windows'] = [{'wall': 'West', 'offset': 0, 'elevation': 1.0, 'width': 2.4, 'height': 1.6}]
    r['fixtures'] = [
        {'id': 'LEDGE13', 'type': 'Block', 'center': V(-1.19, 0.45, 1.49), 'size': V(1.18, 0.9, 0.58)},
        {'id': 'RACK13', 'type': 'Block', 'center': V(0.375, 0.5, 1.49), 'size': V(1.15, 1.0, 0.58)},
        # side quest N1: a small case hung in the free north-east corner, over the chair, shut until the prompt book's 「13」 runs
        block('Case13_Base', CASE13[0], CASE13[1], 1.0, 1.1, 1.4, 1.78),
        block('Case13_W', CASE13[0], CASE13[0] + 0.12, 1.1, 1.55, 1.4, 1.78),
        block('Case13_E', CASE13[1] - 0.12, CASE13[1], 1.1, 1.55, 1.4, 1.78),
        block('Case13_Top', CASE13[0], CASE13[1], 1.55, 1.7, 1.4, 1.78),
    ]
    case_x = (CASE13[0] + CASE13[1]) / 2
    r['itemSlots'] = [
        {'id': 'Seat_13', 'position': V(-1.2, 0.9, 1.5), 'yaw': 0, 'accepts': {'kind': 'score'}, 'nameKey': 'c7.slot.shelf'},
        {'id': 'GelPort_13', 'position': V(-0.8, 1.45, 0.6), 'yaw': -90, 'accepts': {'kind': 'gel'}, 'nameKey': 'c7.slot.gel'},
        {'id': 'GelRack_1', 'position': V(0.1, 1.0, 1.5), 'yaw': 0, 'accepts': {'kind': 'gel'}, 'nameKey': 'c7.slot.gelRack'},
        {'id': 'GelRack_2', 'position': V(0.65, 1.0, 1.5), 'yaw': 0, 'accepts': {'kind': 'gel'}, 'nameKey': 'c7.slot.gelRack'},
        {'id': 'Case_13', 'position': V(case_x, 1.11, 1.61), 'yaw': 0, 'accepts': {'kind': 'tag', 'code': '13'},
         'nameKey': 'c7.slot.case', 'size': V(0.3, 0.3, 0.3)},
    ]
    r['platforms'] = [{'id': 'Case13_Door', 'center': V(case_x, 1.1, 1.345), 'size': V(CASE13[1] - CASE13[0] - 0.24, 0.45, 0.1),
                       'axis': 'Y', 'stops': [0, 0.5], 'initialStop': 0, 'speed': 1.0}]
    r['items'] = [
        {'id': 'Tag_13', 'kind': 'tag', 'code': '13', 'slot': 'Case_13', 'keep': True, 'spare': 'Counter_13'},
        {'id': 'Page_Moon', 'kind': 'score', 'code': 'moon', 'slot': 'Seat_13'},
        # DEVIATION: in acts 0-1 the gels wait in the fly gallery's crate (FLY is sealed until act 2, whose table puts
        # them on this rack): act 1 does not use them, and loose gels multiplied the solver's act-1 states by ~12.
        {'id': 'Gel_Moon', 'kind': 'gel', 'code': 'moonblue', 'slot': 'GelCrate_1'},
        {'id': 'Gel_Amber', 'kind': 'gel', 'code': 'amber', 'slot': 'GelCrate_2'},
    ]
    spot = (-1.2, 2.2, 0.6)
    world = (r['position']['x'] + spot[0], y + spot[1], r['position']['z'] + spot[2])
    aims = [{'id': 'rest', 'yaw': 0, 'pitch': -53}]
    for aid, target in (('badge', STAGE_BADGE), ('floor', STAGE_FLOOR_MARK), ('moon', STAGE_MOON)):
        aims.append(aim_at(aid, world, target))
    r['followSpots'] = [{'id': 'Spot_13', 'position': V(*spot), 'aims': aims, 'initialAim': 0, 'gelSlot': 'GelPort_13'}]
    return r


def aim_at(aid, src, dst):
    """SpotAimLayout: direction = Euler(-pitch, yaw, 0) * forward; yaw from +Z toward +X."""
    dx, dy, dz = (dst[i] - src[i] for i in range(3))
    return {'id': aid, 'yaw': round(math.degrees(math.atan2(dx, dz)), 2),
            'pitch': round(math.degrees(math.atan2(dy, math.hypot(dx, dz))), 2)}


# USHER: the usher's stair hall west of LCORR1 (concept §3 "USHER"; the .blend reaches the upper tier by stairs at the
# corridor ends). DEVIATION: a stair room outside the house shell, 0.6 m off LCORR1 (LCORR1's red door needs room behind
# it). 24 risers of 0.196 m up to a landing at the gallery's floor (7.9). DEVIATION: the usher's desk (the baton) is
# just inside the gallery, not on the landing: the solver reaches what is within 4.1 m of a room's floor, and the spot
# needs empty hands (pick the baton up on the way out).
USHER = (-19.85, -14.95, 14.4, 26.4, 7.6)
GALLERY_Y = 7.9
USHER_RISE = GALLERY_Y - MEZZ_Y           # 4.7
USHER_STEPS = 24
USHER_LANDING_Z = 17.0                    # landing z 14.4..17.0
USHER_T_Z = 15.75                         # the top door (east wall) on the landing


def usher():
    x0, x1, z0, z1, h = USHER
    r = room('Room_USHER', x0, x1, z0, z1, MEZZ_Y, h, name='c7.room.usher')
    r['doors'] = [
        door('Socket_US_E', 'East', local_z(r, LC1_W_Z)),
        door('Socket_US_T', 'East', local_z(r, USHER_T_Z), elevation=USHER_RISE),
    ]
    hx, hz = (x1 - x0) / 2 - 0.001, (z1 - z0) / 2 - 0.001
    rise = USHER_RISE / USHER_STEPS
    land = local_z(r, USHER_LANDING_Z)
    fx = []
    sx1 = -hx + 2.5
    for k in range(1, USHER_STEPS):
        # step k (top k * rise) runs north from the landing: step 23 touches the landing, step 1 is the foot
        za = land + 0.3 * (USHER_STEPS - 1 - k)
        fx.append(block(f'StairU_{k:02d}', -hx, sx1, 0, round(rise * k, 3), za, za + 0.3))   # 3 decimals: exact halves
    # 1 mm under the sill (float32 top == sill overlaps the door's trigger zone)
    fx.append(block('StairU_Landing', -hx, hx, 0, USHER_RISE - 0.001, -hz, land))
    r['fixtures'] = fx
    return r


# GALLERY (楼座): the upper tier, above the mezzanine (the .blend's gallery deck is at 6.24 over the stalls' rear; an
# engine room cannot sit inside the stalls' volume). DEVIATION: x -7..7 over the mezzanine, floor 7.9. Its follow spot
# looks through a window in its north wall and the stalls' high south window down the house to the pit lintel.
GALLERY = (-7.0, 7.0, 10.85, 13.85, 3.8)   # 3.8: door plate above door 301
GALLERY_WIN_X = -4.0
GALLERY_WIN = (0.6, 2.0, 2.4)             # elevation, height, width (world y 8.5-10.5)


def gallery():
    x0, x1, z0, z1, h = GALLERY
    r = room('Room_GALLERY', x0, x1, z0, z1, GALLERY_Y, h, name='c7.room.gallery')
    r['doors'] = [door('Socket_GAL_W', 'West', 0)]
    r['windows'] = [{'wall': 'North', 'offset': GALLERY_WIN_X, 'elevation': GALLERY_WIN[0], 'width': GALLERY_WIN[2],
                     'height': GALLERY_WIN[1]}]
    hx, hz = (x1 - x0) / 2 - 0.001, (z1 - z0) / 2 - 0.001
    r['fixtures'] = [block('GalleryRow', -5.5, hx, 0, 0.45, -hz, -hz + 0.6),   # clear of the west door
                     block('UsherDesk', -6.0, -5.0, 0, 0.95, hz - 0.85, hz)]
    r['itemSlots'] = [{'id': 'UsherDesk', 'position': V(-5.5, 0.95, hz - 0.425), 'yaw': 90,
                       'accepts': {'kind': 'baton'}, 'nameKey': 'c7.slot.usherDesk', 'size': V(0.5, 0.3, 0.5)}]
    r['items'] = [{'id': 'Baton', 'kind': 'baton', 'slot': 'UsherDesk'}]
    spot = (GALLERY_WIN_X, 1.6, 0.9)
    world = (spot[0], GALLERY_Y + spot[1], r['position']['z'] + spot[2])
    aims = [{'id': 'rest', 'yaw': 0, 'pitch': -50}, aim_at('floor', world, STALLS_FLOOR_MARK),
            aim_at('lintel', world, (0.0, PIT_SENSOR_Y, STALLS[3]))]
    r['followSpots'] = [{'id': 'Spot_Gallery', 'position': V(*spot), 'aims': aims, 'initialAim': 0}]
    return r


STALLS_FLOOR_MARK = (0.0, 0.0, 27.4)

# PIT: the orchestra pit under the stage front (.blend: x ±7.18, z 40.12-43.82, floor -2.13). Its door from the stalls
# (107) is high in its south wall; a landing and a stair down along the south wall (west of the landing); the lift
# covers the pit's east part (x 1.5..7) and rises 2.8 m to the stage floor (0.85) under the stage door (108); the
# conductor's podium (a 1 m stand) at the lift's west edge holds the podium rest. A player who sends the lift up from
# the floor climbs the stair to the landing and steps up 0.85 m onto it (landing and lift 0.1 m apart).
PIT = (-7.0, 7.0, 40.9, 44.4, -2.15, 5.5)
PIT_AISLE = 1.5                           # half-width of the stalls' aisle to the pit door
PIT_SENSOR_Y = 3.0
STAGE_Y = 0.85
PIT_LIFT_X = (1.5, 7.0)
PIT_STAGE_DOOR_X = 4.25
PIT_W_SILL = 1.8


def pit():
    x0, x1, z0, z1, y, h = PIT
    r = room('Room_PIT', x0, x1, z0, z1, y, h, name='c7.room.pit')
    sill_s, sill_n = -y, STAGE_Y - y          # 2.15, 3.0
    r['doors'] = [
        door('Socket_PIT_S', 'South', 0, elevation=sill_s),
        door('Socket_PIT_N', 'North', PIT_STAGE_DOOR_X, elevation=sill_n),
        # intermission P5: the under-stage's way out (one way). From the pit its sill is 1.8 m up the west wall, far from
        # every stair step (a jump reaches about 1.1 m): nobody climbs into UNDER from here; out of UNDER one drops 1.8 m.
        door('Socket_PIT_W', 'West', 0, elevation=PIT_W_SILL),
    ]
    hx, hz = (x1 - x0) / 2 - 0.001, (z1 - z0) / 2 - 0.001
    fx = [block('PitLanding', -1.4, 1.4, 0, sill_s - 0.001, -hz, -hz + 1.0)]
    steps = 10
    rise = sill_s / (steps + 1)
    for j in range(1, steps + 1):
        fx.append(block(f'PitStair_{j:02d}', -1.4 - 0.3 * j, -1.4 - 0.3 * (j - 1), 0, round(sill_s - rise * j, 3), -hz, -hz + 1.0))
    fx.append(block('Podium', 0.3, 1.3, 0, 1.0, hz - 1.0, hz))
    r['fixtures'] = fx
    r['itemSlots'] = [{'id': 'Podium', 'position': V(0.8, 1.0, hz - 0.5), 'yaw': 90, 'accepts': {'kind': 'baton'},
                       'lock': True, 'nameKey': 'c7.slot.podium'}]
    r['platforms'] = [{'id': 'PitLift', 'center': V((PIT_LIFT_X[0] + hx) / 2, 0, 0), 'size': V(hx - PIT_LIFT_X[0], 0.2, 2 * hz),
                       'axis': 'Y', 'stops': [0, r4(sill_n - 0.2 - 0.001)], 'initialStop': 0, 'speed': 1.0, 'drivenBy': 'Podium'}]
    return r


# STAGE: stage floor 0.85 (.blend 06_BowedStageDeck), 24 x 10 m, 11 m to the grid. DEVIATION: z 44.9-54.9 (the .blend's
# 42.1-51.7 moved 2.8 m upstage: the pit needs its own room in front). Act 1 only: the forestage door from the pit (108);
# the wing doors (109 / 110) stay sealed (concept §4.4); high windows east (box 13) and west (fly gallery); the badge
# (amber) over the proscenium and the moon target (moon blue) on the back wall, both unwired until act 2.
STAGE = (-12.0, 12.0, 44.9, 54.9, 11.0)
STAGE_BADGE = (0.0, 7.0, 44.9)
STAGE_MOON = (3.5, 7.35, 54.9)
STAGE_FLOOR_MARK = (0.0, STAGE_Y, 49.9)
WORK_DOOR_Z = 46.9                        # the work door 110 (east wall)
MOON_STAND = (10.6, 11.4, 44.9, 45.5)     # local x0, x1; world z0, z1 (against the south wall, clear of the door's span)
MOON_STAND_H = 1.0


def stage():
    x0, x1, z0, z1, h = STAGE
    r = room('Room_STAGE', x0, x1, z0, z1, STAGE_Y, h, name='c7.room.stage')
    r['doors'] = [
        door('Socket_STAGE_S', 'South', PIT_STAGE_DOOR_X),
        door('Socket_STAGE_W', 'West', 3.0),
        # the forestage work door into WINGR (110): the act 1 -> intermission switch (concept §4.6). Powered by the
        # 「月」 page holder beside it (user 2026-12-09, decision 1: P3 is mandatory); the intermission's table pins it.
        door('Socket_STAGE_E', 'East', WORK_DOOR_Z - (z0 + z1) / 2, powered=False),
    ]
    zc = r['position']['z']
    r['windows'] = [
        {'wall': 'East', 'offset': local_z(r, (LOGE13[2] + LOGE13[3]) / 2), 'elevation': LOGE13[4] + 1.0 - STAGE_Y,
         'width': 2.4, 'height': 1.6},
        {'wall': 'West', 'offset': local_z(r, (FLY[2] + FLY[3]) / 2), 'elevation': FLY[4] + FLY_WIN[0] - STAGE_Y,
         'width': 2.4, 'height': FLY_WIN[1]},
    ]
    hz = (z1 - z0) / 2
    hx = (x1 - x0) / 2
    mx0, mx1, mz0, mz1 = MOON_STAND
    r['fixtures'] = [
        {'id': 'Sensor_Badge', 'type': 'Sensor', 'face': 'South', 'center': V(STAGE_BADGE[0], STAGE_BADGE[1] - STAGE_Y, -hz),
         'powers': [], 'color': 'amber'},
        {'id': 'Sensor_Moon', 'type': 'Sensor', 'face': 'North', 'center': V(STAGE_MOON[0], STAGE_MOON[1] - STAGE_Y, hz),
         'powers': [], 'color': 'moonblue'},
        # the 「月」 page holder's stand, on the forestage south of the work door (seen on arrival up the pit lift)
        block('MoonStand', mx0, mx1, 0, MOON_STAND_H, local_z(r, mz0) if mz0 > z0 + 0.001 else -hz + 0.001, local_z(r, mz1)),
    ]
    # decision 1 (user 2026-12-09): a lock-free holder that takes only the 「月」 page; it powers the work door. The
    # page can be taken again (the door then loses power in act 1; from the intermission on the door is pinned on).
    r['itemSlots'] = [{'id': 'MoonHolder', 'position': V((mx0 + mx1) / 2, MOON_STAND_H, local_z(r, (mz0 + mz1) / 2)), 'yaw': 0,
                       'accepts': {'kind': 'score', 'code': 'moon'}, 'powers': ['Socket_STAGE_E'],
                       'nameKey': 'c7.slot.pageHolder'}]
    assert mx1 < hx
    assert abs(STAGE_BADGE[2] - (zc - hz)) < 1e-6 and abs(STAGE_MOON[2] - (zc + hz)) < 1e-6
    return r


# FLY: the fly gallery (吊杆天桥) west of the stage tower at box 13's height (.blend FlyGalleryDeck 7.77). Act 1 only
# needs its red door, seen from box 13 across the stage: the door is on its far (west) wall and its window is high,
# so from the stage floor the line through the windows passes above the door (only box 13 sees it, concept §4.3).
# Sealed until act 2 (enabled false; CONNECT FLY <-> box 13 is P7).
FLY = (-16.0, -12.5, 46.9, 52.9, 7.6, 3.5)
FLY_WIN = (1.3, 1.4)


def fly():
    x0, x1, z0, z1, y, h = FLY
    r = room('Room_FLY', x0, x1, z0, z1, y, h, name='c7.room.fly')
    r['doors'] = [door('Socket_FLY_R', 'West', 0, 'Reconfigurable', enabled=False)]
    r['windows'] = [{'wall': 'East', 'offset': 0, 'elevation': FLY_WIN[0], 'width': 2.4, 'height': FLY_WIN[1]}]
    hz = (z1 - z0) / 2 - 0.001
    r['fixtures'] = [block('GelCrate', -1.0, 1.0, 0, 0.8, hz - 0.6, hz)]
    r['itemSlots'] = [{'id': f'GelCrate_{i}', 'position': V(x, 0.8, hz - 0.3), 'yaw': 0, 'accepts': {'kind': 'gel'},
                       'nameKey': 'c7.slot.gelRack'} for i, x in ((1, -0.5), (2, 0.5))]
    return r


# ---------------------------------------------------------------------------------------------------------------------
# Intermission · 幕间 (P5 拿到「街」, P6 拿到「门」; 2026-12-09)
# ---------------------------------------------------------------------------------------------------------------------
# Backstage at stage level (floor 0.85), from the .blend's 07_SalonsAndService / 11_SceneryStore moved 2.8 m upstage
# with the stage: the back corridor (service hall y 51.9-55.8) behind the stage, the scenery store (x -12.5..-2.3,
# y 55.8-61.0) behind it. DEVIATION: the wings are rooms of their own outside the stage (the .blend's wings are part of
# the 25 m stage deck, which this greybox's STAGE already spans): WINGR (prompt side, east, under box 13) and WINGL
# (west, under the fly gallery). The back corridor runs the full width behind stage and wings so it meets both wings'
# north walls (concept §4.4: back corridor <-> both wings open from the intermission). DRESS / CALL (dressing and call
# rooms north of the corridor) are not built yet (S6, act 2). New: CUBE (8 m, the chapter's only ROTATE) north of the
# store, UNDER (under-stage) below the stage, FLYST (the fly stair west of WINGL).
WINGR = (12.5, 18.5, 44.9, 54.9, 4.0)
WINGL = (-18.5, -12.5, 44.9, 54.9, 5.0)   # 5.0: its ceiling stays 1.25 m below the fly gallery (floor 7.6)
# Leave a capsule-width recess behind the painted sill; the back corridor stays continuous.
XCORR = (-18.5, 18.5, 56.15, 59.0, 3.4)
STORE = (-12.0, -2.5, 59.5, 64.5, 3.4)
CUBE = (-11.25, -3.25, 65.0, 73.0, 8.0)   # x centre -7.25 = the store's
CUBE_H_SILL = 5.0                          # the high north door: a HighWall door nobody reaches until it turns into a hatch
UNDER = (-10.0, 10.0, 44.9, 54.9, -3.4, 3.75)   # top 0.35: 0.5 m under the stage floor
FLYST = (-24.5, -19.0, 46.9, 52.9, 4.0)
# GREEN: the green salon (07_SalonsAndService's SalonSides x 10.57-15.10, y 7.06-11.89, h 3.37), east of the foyer.
# DEVIATION: z 5.35-10.35 (the .blend's runs to 11.9, under the mezzanine; an engine room cannot reach under another
# room's floor). The painting hangs on its east wall (the .blend's portrait); the hidden door beside it opens into
# ALCOVE (new), where the 「门」 page is.
GREEN = (10.85, 15.35, 5.35, 10.35, 3.3)
ALCOVE = (15.85, 18.35, 5.45, 8.25, 2.7)
GREEN_DOOR_Z = 6.85                        # the hidden door's centre (east wall)
PAINT_Z = 8.95                             # the painting's centre (east wall), north of the hidden door
PAINT_ROWS = ((2.45, '★◐★'), (1.9, '◐★★'), (1.35, '★★◐'))   # ★◐★ / ◐★★ / ★★◐
PAINT_RIGHT_ROW = 1                        # ◐★★ = the programme's mark (ItemMarks programme:mss)
HOLDER_Z = 9.95                            # the three holders north of the rows (left, facing the painting; world z)
CLIP_CODES = (('moon', '◐'), ('street', '≡'), ('door', '∩'), ('curtain', '♫'))   # ItemMarks
# Side quest N2 (C7_SideQuests_Plan): the 「13」 page hangs under the cube's ceiling at its south edge (cube-local): in
# sight on entering, 7.7 m up. The quarter turn P5 needs (north wall down) lifts it higher still; a half turn lays the
# ceiling down under the player. Clear of hatch 404 (x 0) when the south wall is the floor.
PAGE_13 = (2.6, 7.69, -3.2)


def wingr():
    """WINGR, the prompt side (监督台, concept §3 / §4.5): the work door 110 from the forestage (arriving through it starts
    the intermission), door 401 to the back corridor. Along its east wall the prompt desk: three cue slots in cubbies
    behind a roll front (a platform: closed in the intermission, act 2's table opens it; the solver's covered() rule) and
    the GO lever by the work door. On the north end of the desk the page clip: four clips,
    one per page (◐ ≡ ∩ ♫, ItemMarks), the act's place to leave pages. Clips 「街」 and 「门」 power the two ends of the
    fly-stair door 406 (WINGL): both pages clipped open the way to the fly gallery."""
    x0, x1, z0, z1, h = WINGR
    r = room('Room_WINGR', x0, x1, z0, z1, STAGE_Y, h, name='c7.room.wingR')
    r['doors'] = [door('Socket_WR_W', 'West', local_z(r, WORK_DOOR_Z)), door('Socket_WR_N', 'North', 0)]
    hx, hz = (x1 - x0) / 2 - 0.001, (z1 - z0) / 2 - 0.001
    dx0 = hx - DESK_D                         # desk front (west face)
    fx = [block('PromptDesk', dx0, hx, 0, DESK_H, DESK_Z0, DESK_Z1)]
    # cue cubbies: a shelf over the three cue slots, dividers between them, the desk itself below and the wall behind
    cz = [DESK_Z0 + 0.35 + 0.55 * i for i in range(3)]
    top = DESK_H + CUBBY_H
    fx.append(block('CueShelf', dx0, hx, top, top + 0.06, DESK_Z0, cz[-1] + 0.3))
    for k, b in enumerate([DESK_Z0 + 0.075] + [c + 0.275 for c in cz]):
        fx.append(block(f'CueDivider_{k}', dx0, hx, DESK_H, top, b - 0.025, b + 0.025))
    r['fixtures'] = fx
    slots = []
    for i, zc in enumerate(cz):
        slots.append({'id': f'CueSlot_{i + 1}', 'position': V(dx0 + 0.3, DESK_H, zc), 'yaw': -90, 'accepts': {'kind': 'score'},
                      'nameKey': f'c7.slot.cue{i + 1}', 'size': V(0.34, 0.3, 0.34)})
    for i, (code, _mark) in enumerate(CLIP_CODES):
        slot = {'id': f'Clip_{code.capitalize()}', 'position': V(dx0 + 0.3, DESK_H, CLIP_Z0 + 0.5 * i), 'yaw': -90,
                'accepts': {'kind': 'score', 'code': code}, 'nameKey': 'c7.slot.pageClip', 'size': V(0.34, 0.3, 0.34)}
        if code == 'street':
            slot['powers'] = ['Socket_WL_W']
        elif code == 'door':
            slot['powers'] = ['Socket_FS_E']
        slots.append(slot)
    # side quest N2: the 「13」 page's clip, apart from the four, on the desk between the prompter's folder and them
    slots.append({'id': 'Clip_13', 'position': V(dx0 + 0.3, DESK_H, CLIP_13_Z), 'yaw': -90,
                  'accepts': {'kind': 'score', 'code': '13'}, 'nameKey': 'c7.slot.pageClip', 'size': V(0.34, 0.3, 0.34)})
    r['itemSlots'] = slots
    # the roll front: 0.1 m in front of the cubbies, up 0.6 m when open (act 2), static (stops set by act starts only)
    r['platforms'] = [{'id': 'PromptRoll', 'center': V(dx0 - 0.06, DESK_H + CUBBY_H / 2, (DESK_Z0 + cz[-1] + 0.3) / 2),
                       'size': V(0.1, CUBBY_H, cz[-1] + 0.3 - DESK_Z0), 'axis': 'Y', 'stops': [0, 0.6], 'initialStop': 0,
                       'speed': 1.0}]
    return r


DESK_D, DESK_H = 0.7, 0.9
DESK_Z0, DESK_Z1 = -3.2, 2.6              # WINGR-local: the desk runs along the east wall
CUBBY_H = 0.4
CLIP_Z0 = 0.7                             # the four clips on the desk's north half
CLIP_13_Z = 0.33                          # N2's clip, just south of them: clear of the desk's folder and wall shelf


def wingl():
    """WINGL (west wing, under the fly gallery): stage door 109, back-corridor door 402, and the fly stair's door 406 in
    its west wall, whose two ends are powered by the 「街」 and 「门」 clips (both must be clipped: RoomGraph.IsTraversable
    needs power at both ends)."""
    x0, x1, z0, z1, h = WINGL
    r = room('Room_WINGL', x0, x1, z0, z1, STAGE_Y, h, name='c7.room.wingL')
    r['doors'] = [door('Socket_WL_E', 'East', 3.0), door('Socket_WL_N', 'North', 0),
                  door('Socket_WL_W', 'West', 0, powered=False)]
    return r


def flyst():
    """FLYST, the fly stair leading up to the fly gallery for act 2."""
    x0, x1, z0, z1, h = FLYST
    r = room('Room_FLYST', x0, x1, z0, z1, STAGE_Y, h, name='c7.room.flyStair')
    r['doors'] = [door('Socket_FS_E', 'East', 0, powered=False)]
    return r


def xcorr():
    """XCORR, the back corridor behind stage and wings: 401 (WINGR), 402 (WINGL), 403 to the scenery store."""
    x0, x1, z0, z1, h = XCORR
    r = room('Room_XCORR', x0, x1, z0, z1, STAGE_Y, h, name='c7.room.backCorridor')
    r['doors'] = [door('Socket_XC_WR', 'South', (WINGR[0] + WINGR[1]) / 2), door('Socket_XC_WL', 'South', (WINGL[0] + WINGL[1]) / 2),
                  door('Socket_XC_ST', 'North', (STORE[0] + STORE[1]) / 2)]
    return r


def store():
    """STORE, the scenery store (11_SceneryStore): 403 from the corridor, 404 into the cube. Flats racked along its west
    wall (greybox Blocks, clear of both doors)."""
    x0, x1, z0, z1, h = STORE
    r = room('Room_STORE', x0, x1, z0, z1, STAGE_Y, h, name='c7.room.store')
    r['doors'] = [door('Socket_ST_S', 'South', 0), door('Socket_ST_N', 'North', 0)]
    hx, hz = (x1 - x0) / 2 - 0.001, (z1 - z0) / 2 - 0.001
    r['fixtures'] = [block('FlatRack', -hx, -hx + 0.6, 0, 2.6, -1.6, 1.6), block('Crates', hx - 1.2, hx, 0, 0.8, -1.4, 0.2)]
    return r


def cube():
    """CUBE (P5, concept M8, the chapter's only ROTATE; CLAUDE.md ROTATE rules: an 8 m cube, ceiling, axis X ⟂ gravity,
    no windows). 404 (south wall, low) is the way in from the store; 405 high in the north wall (sill 5 m) is linked to
    the under-stage's ceiling hatch. A quarter turn (+90° about X: the north wall rolls down to the floor) makes 405 a
    floor hatch: step on it and drop into UNDER. Turned back, 404 is a door again (no dead end: turned the wrong way 404
    is the floor hatch and drops one back into the store). The east and west walls stay blank for S12's posters."""
    x0, x1, z0, z1, h = CUBE
    r = room('Room_CUBE', x0, x1, z0, z1, STAGE_Y, h, name='c7.room.cube')
    r['rotation'] = {'allowedAxes': ['X'], 'initialQuarterTurns': 0, 'safetyMargin': 0.4}
    r['doors'] = [door('Socket_CUBE_S', 'South', 0), door('Socket_CUBE_H', 'North', 0, elevation=CUBE_H_SILL)]
    r['itemSlots'] = [{'id': 'Ceil_13', 'position': V(*PAGE_13), 'yaw': 0, 'accepts': {'kind': 'score', 'code': '13'},
                       'nameKey': 'c7.slot.pageClip', 'size': V(0.34, 0.3, 0.34)}]
    r['items'] = [{'id': 'Page_13', 'kind': 'score', 'code': '13', 'slot': 'Ceil_13', 'keep': True, 'spare': 'Clip_13'}]
    return r


def under():
    """UNDER, the under-stage (new): reached only by dropping through the cube's hatch (its ceiling hatch 405 is 3.75 m up);
    the 「街」 page on a trap-room shelf; out through 501 in its west wall, which opens 1.8 m up the pit's west wall."""
    x0, x1, z0, z1, y, h = UNDER
    r = room('Room_UNDER', x0, x1, z0, z1, y, h, name='c7.room.under')
    r['doors'] = [door('Socket_UND_C', 'Ceiling', 0, offsetZ=0, up='North'), door('Socket_UND_W', 'West', 0)]
    hx, hz = (x1 - x0) / 2 - 0.001, (z1 - z0) / 2 - 0.001
    r['fixtures'] = [block('TrapShelf', -2.0, -0.4, 0, 1.0, hz - 0.6, hz)]
    r['itemSlots'] = [{'id': 'Shelf_U', 'position': V(-1.2, 1.0, hz - 0.3), 'yaw': 180, 'accepts': {'kind': 'score'},
                       'nameKey': 'c7.slot.shelf'}]
    r['items'] = [{'id': 'Page_Street', 'kind': 'score', 'code': 'street', 'slot': 'Shelf_U'}]
    return r


def green():
    """GREEN (P6, concept M9): the green salon. On its east wall a painting of three rows of moons and stars (signs), a
    programme holder at the north end (left, facing it) of each row; only the row the programme's mark matches (◐★★, the middle one)
    powers the hidden door 112 beside the painting."""
    x0, x1, z0, z1, h = GREEN
    r = room('Room_GREEN', x0, x1, z0, z1, 0.0, h, name='c7.room.green')
    r['doors'] = [door('Socket_GR_W', 'West', 0), door('Socket_GR_P', 'East', local_z(r, GREEN_DOOR_Z), powered=False)]
    hx = (x1 - x0) / 2 - 0.001
    fx, slots = [], []
    for i, (y, _row) in enumerate(PAINT_ROWS):
        hy = y - 0.15                         # the holder's floor: just below its row
        fx.append(block(f'HolderLedge_{i + 1}', hx - 0.35, hx, hy - 0.05, hy - 0.01, local_z(r, HOLDER_Z) - 0.2, local_z(r, HOLDER_Z) + 0.2))
        slot = {'id': f'Holder_{i + 1}', 'position': V(hx - 0.18, hy, local_z(r, HOLDER_Z)), 'yaw': 90,
                'accepts': {'kind': 'programme'}, 'nameKey': 'c7.slot.programmeHolder', 'size': V(0.3, 0.26, 0.34)}
        if i == PAINT_RIGHT_ROW:
            slot['powers'] = ['Socket_GR_P']
        slots.append(slot)
    # the programme's level slot: the first holder (sealed away until the intermission, whose table puts it in the
    # foyer rack; see act_tables)
    r['items'] = [{'id': 'Programme', 'kind': 'programme', 'code': PROGRAMME_CODE, 'slot': 'Holder_1'}]
    # a settee against the south wall (the .blend's is by the painting; moved off the holders' standing place)
    hz = (z1 - z0) / 2 - 0.001
    fx.append(block('Settee', -1.0, 1.0, 0, 0.45, -hz, -hz + 0.7))
    r['fixtures'] = fx
    r['itemSlots'] = slots
    return r


def alcove():
    """ALCOVE (new), behind the painting's hidden door: a shelf with the 「门」 page."""
    x0, x1, z0, z1, h = ALCOVE
    r = room('Room_ALCOVE', x0, x1, z0, z1, 0.0, h, name='c7.room.alcove')
    r['doors'] = [door('Socket_AL_W', 'West', 0)]
    hx, hz = (x1 - x0) / 2 - 0.001, (z1 - z0) / 2 - 0.001
    r['fixtures'] = [block('AlcoveShelf', hx - 0.5, hx, 0, 1.0, -0.6, 0.6)]
    r['itemSlots'] = [{'id': 'Shelf_A', 'position': V(hx - 0.25, 1.0, 0), 'yaw': 90, 'accepts': {'kind': 'score'},
                       'nameKey': 'c7.slot.shelf'}]
    r['items'] = [{'id': 'Page_Door', 'kind': 'score', 'code': 'door', 'slot': 'Shelf_A'}]
    return r


def intermission_signs():
    """Symbol signs (no words): the painting's rows, the clips' marks, the 「月」 holder's mark, the fly-stair door's two
    marks (which pages open it). Greybox TextMesh; C7GreyboxDressing gives signs with ItemMarks symbols the UI font."""
    out = []
    for y, row in PAINT_ROWS:
        out.append({'text': row, 'position': V(GREEN[1] - 0.03, y, PAINT_Z), 'yawDegrees': 90, 'letterHeight': 0.34})
    wx = WINGR[1] - 0.03
    for i, (_code, mark) in enumerate(CLIP_CODES):
        out.append({'text': mark, 'position': V(wx, STAGE_Y + 1.45, (WINGR[2] + WINGR[3]) / 2 + CLIP_Z0 + 0.5 * i),
                    'yawDegrees': 90, 'letterHeight': 0.26})
    out.append({'text': '13', 'position': V(wx, STAGE_Y + 1.45, (WINGR[2] + WINGR[3]) / 2 + CLIP_13_Z),
                'yawDegrees': 90, 'letterHeight': 0.26})
    out.append({'text': '◐', 'position': V((MOON_STAND[0] + MOON_STAND[1]) / 2, STAGE_Y + 1.7, STAGE[2] + 0.03),
                'yawDegrees': 180, 'letterHeight': 0.4})
    out.append({'text': '≡ ∩', 'position': V(WINGL[0] + 0.03, STAGE_Y + 2.9, (WINGL[2] + WINGL[3]) / 2),
                'yawDegrees': -90, 'letterHeight': 0.3})
    return out


def intermission_rooms():
    return [wingr(), wingl(), flyst(), xcorr(), store(), cube(), under(), green(), alcove()]


def act0_rooms():
    return [foyer(), mezz(), wcorr(), cloak(), stalls(), lcorr1()]


def act1_rooms():
    return [box(i) for i in range(1, 13)] + [lcorrx(), loge13(), usher(), gallery(), pit(), stage(), fly()]


ACT0_LINKS = [('Socket_FOY_W', 'Socket_WC_E'), ('Socket_WC_N', 'Socket_CLOAK_S'), ('Socket_FOY_N', 'Socket_STALLS_S'),
              ('Socket_FOY_SW', 'Socket_MEZZ_SW'), ('Socket_FOY_SE', 'Socket_MEZZ_SE'), ('Socket_MEZZ_NW', 'Socket_LC1_S')]
# act 1 rooms are linked from the start (their doors are sealed in the overture or out of its reach)
ACT1_LINKS = [('Socket_LC1_01', 'Socket_L01_B'), ('Socket_LC1_02', 'Socket_L02_B'), ('Socket_L03_N', 'Socket_LX_S'),
              ('Socket_LX_13', 'Socket_L13_S'), ('Socket_LC1_W', 'Socket_US_E'), ('Socket_US_T', 'Socket_GAL_W'),
              ('Socket_STALLS_PIT', 'Socket_PIT_S'), ('Socket_PIT_N', 'Socket_STAGE_S'),
              ('Socket_STAGE_E', 'Socket_WR_W')]   # the work door (unpowered until the 「月」 page is in its holder)
# intermission links: only in its table (the green salon's door is in the foyer, which the overture uses)
INTER_LINKS = [('Socket_STAGE_W', 'Socket_WL_E'), ('Socket_WR_N', 'Socket_XC_WR'), ('Socket_WL_N', 'Socket_XC_WL'),
               ('Socket_XC_ST', 'Socket_ST_S'), ('Socket_ST_N', 'Socket_CUBE_S'), ('Socket_CUBE_H', 'Socket_UND_C'),
               ('Socket_UND_W', 'Socket_PIT_W'), ('Socket_WL_W', 'Socket_FS_E'), ('Socket_FOY_G', 'Socket_GR_W'),
               ('Socket_GR_P', 'Socket_AL_W')]
# act 1's table opens the rope passage (concept §4.4: the foyer stairs to the box level open in act 1) and the box doors
ACT1_ENABLED = ['Socket_MEZZ_NW', 'Socket_LC1_S', 'Socket_LC1_01', 'Socket_LC1_02', 'Socket_L01_B', 'Socket_L02_B',
                'Socket_L03_B']
ACT1_DISABLED = ['Socket_MEZZ_R', 'Socket_LC1_R']
ACT1_START = (-12.6, 18.6)   # LCORR1, a few steps north of the red door the act starts through, facing the fire door
INTER_START = (15.0, 46.9)   # WINGR, 1.5 m in from the work door the act starts through, facing the prompt desk
# DEVIATION (concept §4.4 says the foyer stairs -> box level stay open from act 1 on): the intermission ropes the
# passage (203) off again. Nothing of the act is upstairs, and the upper floors (the gallery spot's three aims, the
# lectern clip, the box doors' re-linking) would multiply the solver's intermission states about tenfold.
INTER_DISABLED = ACT1_DISABLED + ['Socket_MEZZ_NW', 'Socket_LC1_S']
INTER_ENABLED = [sid for sid in ACT1_ENABLED if sid not in INTER_DISABLED]

SPAWN = (0.0, 1.8)   # foyer, just inside the main entrance, facing the stalls door


def act_tables():
    # act 0 is the level JSON itself (Ch6 phase 2 §1.1). Act 1 starts on arriving through LCORR1's red door (user
    # 2026-12-09: crossing the mezzanine red door into LCORR1; concept §4.6 said the stalls door). Its table keeps the
    # overture's results: tag 07 on its holder, the ticket in the gate (the stalls door powered).
    # The overture's red pair (mezzanine 205 <-> corridor 206) is sealed in act 1: the rope passage (203) is the way
    # back now, and the act's red doors are the box doors only (fewer CONNECT targets: the solver's state space).
    links = ACT0_LINKS + ACT1_LINKS
    act1_items = [{'id': 'Tag_07', 'slot': 'Locker_07'}, {'id': 'Ticket_07', 'slot': 'Gate_Foyer'}]
    # The intermission starts on arriving through the work door into WINGR (concept §4.6). Its table keeps act 1's
    # results: the baton in the podium rest (the pit lift up at the stage), the gallery spot on the pit lintel (the pit
    # door lit, and latched), the 「月」 page in its holder, the work door pinned on (decision 1: the page can be taken
    # on without shutting the way back), and the programme put out in the foyer rack (it waits in the green salon's
    # first holder until then: DEVIATION, programmes come out at the interval; carried around in acts 0-1 it only
    # doubled the solver's states). Backstage, the green salon and the under-stage are linked from now on.
    return [{'id': 'overture', 'nameKey': 'c7.act.overture'},
            {'id': 'act1', 'nameKey': 'c7.act.act1', 'startVia': 'Socket_LC1_R',
             'connections': [{'a': a, 'b': b} for a, b in links],
             'sockets': [{'id': sid, 'enabled': True} for sid in ACT1_ENABLED]
                        + [{'id': sid, 'enabled': False} for sid in ACT1_DISABLED],
             'items': act1_items},
            {'id': 'intermission', 'nameKey': 'c7.act.intermission', 'startVia': 'Socket_WR_W',
             'connections': [{'a': a, 'b': b} for a, b in links + INTER_LINKS],
             'sockets': [{'id': sid, 'enabled': True} for sid in INTER_ENABLED]
                        + [{'id': sid, 'enabled': False} for sid in INTER_DISABLED]
                        + [{'id': 'Socket_STAGE_E', 'powered': True}],
             'items': act1_items + [{'id': 'Baton', 'slot': 'Podium'}, {'id': 'Page_Moon', 'slot': 'MoonHolder'},
                                    {'id': 'Programme', 'slot': 'Rack_FOY'}],
             'spots': [{'id': 'Spot_Gallery', 'aim': 'lintel'}]}]


def add_opera_finale(data):
    """P7–P10 share the moon flat. GO changes its graph partner; the goal sits beyond the street-side sill."""
    from copy import deepcopy
    by_id = {r['roomId']: r for r in data['rooms']}
    stage, wing, stair, gallery = (by_id[i] for i in ('Room_STAGE', 'Room_WINGL', 'Room_FLYST', 'Room_FLY'))
    paint, foyer_end, street_end = 'Socket_STAGE_Paint', 'Socket_FOY_Main', 'Socket_STREET_S'
    def opening(sid, wall, label, **state):
        return dict(socketId=sid, wall=wall, offset=0, kind='Fixed', label=label) | state

    def lift(pid, xyz, size, upper, initial=0, **state):
        return dict(id=pid, center=V(*xyz), size=V(*size), axis='Y', stops=[0, upper],
                    initialStop=initial, speed=2.0) | state

    stair['doors'].append(opening('Socket_FS_N', 'North', '407'))
    gallery['doors'].append(opening('Socket_FLY_S', 'South', '407'))
    stage['doors'].append(opening(paint, 'North', '113', kind='Stage', concealed=True, powered=False))
    moon_sensor = next(f for f in stage['fixtures'] if f['id'] == 'Sensor_Moon')
    moon_sensor.update(powers=[paint], latch=True)
    stage['platforms'] = [lift('Fly_MoonL', (-4, 0, 4.5), (3.6, 4, 0.2), 7, 1),
                          lift('Fly_MoonR', (4, 0, 4.5), (3.6, 4, 0.2), 7, 1),
                          lift('GrandCurtain', (0, 0, 2.8), (6.8, 3.9, 0.16), 5, 1)]
    # The street endpoint needs three independent changes: Moon enables it, Street links it, Curtain reveals it.
    street = room('Room_STREET', -4, 4, -19, -13, 0, 5, name='c7.room.street')
    street['doors'] = [opening(street_end, 'South', '114', kind='Stage', concealed=True, enabled=False, powered=False)]
    data['rooms'].append(street)
    zone = data['zones'][0]
    zone['rooms'].append(street['roomId'])

    # Place the amber follow spot at the wing's open stage door. Its beam clears the frame at door 109.
    sx, sy, sz = -14.1, 2.25, 53.90
    wing['followSpots'] = [{'id': 'Spot_Wing', 'position': V(local_x(wing, sx), sy-STAGE_Y, local_z(wing, sz)),
                            'aims': [{'id': 'rest', 'yaw': 90, 'pitch': -45},
                                     aim_at('badge', (sx, sy, sz), STAGE_BADGE)], 'gelSlot': 'GelPort_Wing'}]
    wing['itemSlots'] = [{'id': 'GelPort_Wing', 'position': V(local_x(wing, sx), 1, local_z(wing, sz)-0.45),
                          'yaw': 0, 'accepts': {'kind': 'gel'}, 'nameKey': 'c7.slot.gel'},
                         {'id': 'WinchShelf', 'position': V(0, 0.96, -4.68), 'yaw': 0,
                          'accepts': {'kind': 'score', 'code': 'curtain'}, 'nameKey': 'c7.slot.shelf'}]
    wing['fixtures'] = [block('WinchBase', -0.6, 0.6, 0, 0.95, -4.99, -4.4),
                        block('WinchTop', -0.6, 0.6, 1.52, 1.64, -4.99, -4.4),
                        block('WinchLeft', -0.6, -0.48, 0.95, 1.52, -4.99, -4.4),
                        block('WinchRight', 0.48, 0.6, 0.95, 1.52, -4.99, -4.4)]
    wing['platforms'] = [lift('WinchCover', (0, 0.95, -4.33), (1.2, 0.57, 0.11), 0.7, drivenBy='Sensor_Badge')]
    wing['items'] = [{'id': 'Page_Curtain', 'kind': 'score', 'code': 'curtain', 'slot': 'WinchShelf'}]
    require_paint = {'powered': paint, 'nameKey': 'c7.thing.paintedDoor'}
    data['cues'] = [
        {'code': 'moon', 'nameKey': 'c7.cue.moon', 'effects': [{'platform': p, 'stop': 0} for p in ('Fly_MoonL','Fly_MoonR')]
         + [{'reveal': paint}, {'enable': street_end}]},
        {'code': 'door', 'nameKey': 'c7.cue.door',
         'requires': [{'revealed': paint, 'nameKey': 'c7.thing.paintedDoor'}, require_paint],
         'effects': [{'connect': [paint, foyer_end]}]},
        {'code': 'street', 'nameKey': 'c7.cue.street', 'requires': [require_paint],
         'effects': [{'connect': [paint, street_end]}]},
        {'code': 'curtain', 'nameKey': 'c7.cue.curtain',
         'effects': [{'platform': 'GrandCurtain', 'stop': 1}, {'reveal': street_end}]},
        # side quest N2: the painted door's third landing, the second-lap corridor's door 14, beside box 13
        {'code': '13', 'nameKey': 'c7.cue.box13',
         'requires': [{'revealed': paint, 'nameKey': 'c7.thing.paintedDoor'}, require_paint],
         'effects': [{'enable': 'Socket_LX_14'}, {'connect': [paint, 'Socket_LX_14']}, {'platform': 'Case13_Door', 'stop': 1}]}]
    data['sideQuests'] = [{'id': 'c7.side.page13', 'nameKey': 'c7.side.page13', 'act': 'intermission', 'eggItem': 'Page_13',
                           'items': ['Page_13'], 'cues': ['13'],
                           'display': {'roomId': 'Room_LOGE13', 'center': V(-1.45, 0, -1.45)}},
                          # N1: tag 13 from box 13's case (cue 「13」 opens it) -> compartment 13 -> ticket 13
                          {'id': 'c7.side.ticket13', 'nameKey': 'c7.side.ticket13', 'act': 'act2', 'eggItem': 'Ticket_13',
                           'items': ['Tag_13', 'Ticket_13'],
                           'display': {'roomId': 'Room_LOGE13', 'center': V(-1.45, 0, -0.95)}},
                          # N3: ticket 13 in seat 13's clip -> the audience's view of the stage as the player left it
                          {'id': 'c7.side.seat13', 'nameKey': 'c7.side.seat13', 'act': 'act2', 'eggSlot': 'Seat13_Clip',
                           'items': ['Ticket_13'], 'display': {'roomId': 'Room_LOGE13', 'center': V(-1.45, 0, -0.45)}}]
    # After the interval each table starts from the earned items; the finale starts through the real foyer door.
    second = deepcopy(data['acts'][-1])
    second.update(id='act2', nameKey='c7.act.act2', startVia='Socket_FLY_S')
    second['connections'].append({'a': 'Socket_FS_N', 'b': 'Socket_FLY_S'})
    for sid in ('Socket_FLY_R', 'Socket_L13_R'):
        second['sockets'].append({'id': sid, 'enabled': True})
    for sid in ('Socket_WL_W','Socket_FS_E'):
        second['sockets'].append({'id': sid, 'powered': True})
    second['items'] += [{'id': i, 'slot': s} for i,s in [('Page_Street','Clip_Street'),('Page_Door','Clip_Door'),
                         ('Gel_Moon','GelRack_1'),('Gel_Amber','GelRack_2')]]
    second['platforms'] = [{'id': 'PromptRoll', 'stop': 1}]
    data['acts'][-1]['connections'].append({'a': 'Socket_FS_N', 'b': 'Socket_FLY_S'})
    finale = deepcopy(second)
    finale.update(id='finale', nameKey='c7.act.finale', startVia=foyer_end)
    finale['connections'] += [{'a': paint, 'b': foyer_end}, {'a':'Socket_FLY_R','b':'Socket_L13_R'}]
    finale['sockets'] += [{'id': paint, 'powered': True, 'revealed': True}, {'id': street_end, 'powered': True}]
    for item in finale['items']:
        item['slot'] = {'Page_Moon':'CueSlot_1','Page_Door':'CueSlot_2','Gel_Moon':'GelPort_13'}.get(item['id'],item['slot'])
    finale['platforms'] += [{'id': p, 'stop': 0} for p in ('Fly_MoonL','Fly_MoonR')]
    finale['platforms'].append({'id': 'GrandCurtain', 'stop': 0})
    finale['spots'].append({'id':'Spot_13','aim':'moon'})
    data['acts'].extend([second, finale])
    zone['checkpoints'].extend([cp('cp_act2', data['rooms'], 'Room_FLY', 'act2', -14.25, 48.4, 0),
                                cp('cp_finale', data['rooms'], 'Room_FOYER', 'finale', 0, 1.8, 0)])
    data['goal'] = {'roomId': 'Room_STREET', 'center': V(0, 0, -2.35), 'size': V(2.6, 3.2, 1.3),
                    'nextScene': 'Level_ParadoxSanctuary'}
    return data


def cp(cid, rooms_, rid, act, wx, wz, yaw):
    r = next(x for x in rooms_ if x['roomId'] == rid)
    lx, lz = local_x(r, wx), local_z(r, wz)
    return {'id': cid, 'roomId': rid, 'act': act, 'center': V(lx, 0, lz), 'size': V(2, 2, 2), 'spawn': V(lx, 0, lz), 'yaw': yaw}


def zones(rooms_):
    return [{'id': 'MAIN', 'rooms': [r['roomId'] for r in rooms_],
             'checkpoints': [cp('cp_overture', rooms_, 'Room_FOYER', 'overture', SPAWN[0], SPAWN[1], 0),
                             cp('cp_act1', rooms_, 'Room_LCORR1', 'act1', ACT1_START[0], ACT1_START[1], 0),
                             cp('cp_intermission', rooms_, 'Room_WINGR', 'intermission', INTER_START[0], INTER_START[1], 90)]}]


def level():
    rooms_ = act0_rooms() + act1_rooms() + intermission_rooms()
    st = next(r for r in rooms_ if r['roomId'] == 'Room_STALLS')
    wr = next(r for r in rooms_ if r['roomId'] == 'Room_WINGR')
    return add_opera_finale({
        'levelId': LEVEL_ID,
        'playerSpawn': {'position': V(SPAWN[0], 0, SPAWN[1]), 'yawDegrees': 0},
        'abilities': {'scan': True, 'rotate': True, 'connect': True},
        'hideFixedDoorLinks': True,
        'hints': [{'on': 'LevelStart', 'show': 'Move'}, {'on': 'RedDoorSpotted', 'show': 'Connect'},
                  {'on': 'DoorSpotted', 'show': 'Scan'}, {'on': 'EnterRotatableRoom', 'show': 'Rotate'}],
        'rooms': rooms_,
        'objects': [],
        'connections': [{'a': a, 'b': b} for a, b in ACT0_LINKS + ACT1_LINKS],
        'zones': zones(rooms_),
        'acts': act_tables(),
        # the prompt desk (P8 / P10, act 2): built now, its cubbies closed (PromptRoll), no cues yet, so GO is inert
        'cueDesk': {'slots': ['CueSlot_1', 'CueSlot_2', 'CueSlot_3'],
                    'go': [{'id': 'Go_Desk', 'roomId': 'Room_WINGR', 'position': V(-1.55, 0, local_z(wr, WORK_DOOR_Z) - 0.80),
                            'yaw': 135}]},
        'signs': stalls_signs(st) + intermission_signs(),
        'interactables': [],
    })


def render():
    return json.dumps(level(), indent=2, ensure_ascii=False) + '\n'


def main(argv):
    text = render()
    if '--check' in argv:
        same = LEVEL_PATH.exists() and LEVEL_PATH.read_text() == text
        print('up to date' if same else f'{LEVEL_PATH.name} differs from the generator')
        return 0 if same else 1
    LEVEL_PATH.write_text(text)
    print(f'wrote {LEVEL_PATH.relative_to(ROOT)}')
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
