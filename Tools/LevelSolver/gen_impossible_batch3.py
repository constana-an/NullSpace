#!/usr/bin/env python3
"""Impossible spaces, batch 3 (Documentation/GDD/Impossible_Spaces_v0.1.md §8): greybox sandboxes 08-13.

    python3 Tools/LevelSolver/gen_impossible_batch3.py           # write the six level JSONs
    python3 Tools/LevelSolver/gen_impossible_batch3.py --check   # exit 1 when a written JSON differs

Change a sandbox here and re-run; do not hand-edit the JSONs (the #12 stairwell alone is ~90 blocks).

    08  #9  Between the Panels      three "comic panels" (fixed doors) onto three identical rooms; the box is in the
                                    second, the high exit in the third
    09  #10 Sun Through the Floor   a floor FOLD carries the skylight's beam into a basement: it rises out of the floor
    10  #11 Next Door All Along     four seamless doors from S to D; a cut in D's wall opens straight back into S
                                    (S's side starts under a blackboard: `cutCover`)
    11  #12 + #8 The Sixth Floor    a 5-storey block; the stair goes on to a door "onto the roof" = a 6th-floor room far
                                    away, whose window looks down on a copy of the yard; the scanner plan draws it over
                                    501 (`planOffset`) and counts "6 / 5"
    12  #13 Every Door Faces North  a cross-shaped hall whose four doors all come out in one yard facing north
    13  #14 The Sideways Chute      a box pushed into a room lying on its side falls "down" = flies west past A's window
"""
import json
import os
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
LEVELS = os.path.join(ROOT, "Assets", "_Project", "Data", "Levels")


def v(x, y, z):
    return {"x": round(float(x), 4), "y": round(float(y), 4), "z": round(float(z), 4)}


def room(rid, pos, size, ceiling=True, doors=(), windows=(), fixtures=(), apertures=(), gravity=None, extra=None):
    r = {"roomId": rid, "position": v(*pos), "size": v(*size), "wallThickness": 0.25, "ceiling": ceiling,
         "doors": list(doors)}
    if gravity:
        r["gravity"] = v(*gravity)
    if windows:
        r["windows"] = list(windows)
    if apertures:
        r["apertures"] = list(apertures)
    if fixtures:
        r["fixtures"] = list(fixtures)
    if extra:
        r.update(extra)
    return r


def door(sid, wall, offset=0.0, kind="Fixed", **kw):
    d = {"socketId": sid, "wall": wall, "offset": round(float(offset), 4), "kind": kind}
    for k, val in kw.items():
        d[k] = round(float(val), 4) if isinstance(val, float) else val
    return d


def window(wall, offset, elevation, width, height, **kw):
    w = {"wall": wall, "offset": offset, "elevation": elevation, "width": width, "height": height}
    w.update(kw)
    return w


def block(fid, center, size, **kw):
    b = {"id": fid, "type": "Block", "center": v(*center), "size": v(*size)}
    b.update(kw)
    return b


def box(oid, rid, pos, size=1.0):
    return {"id": oid, "type": "Box", "roomId": rid, "position": v(*pos), "size": size}


def goal(rid, center, size=(2.0, 1.0, 2.0)):
    return {"roomId": rid, "center": v(*center), "size": v(*size)}


def sign(text, pos, yaw, letter=0.18):
    return {"text": text, "position": v(*pos), "yawDegrees": yaw, "letterHeight": letter}


def level(lid, spawn, yaw, rooms, connections, goal_, abilities=None, objects=(), signs=(), extra=None):
    d = {
        "levelId": lid,
        "hideFixedDoorLinks": True,
        "playerSpawn": {"position": v(*spawn), "yawDegrees": yaw},
        "objectTraversal": True,
        "abilities": abilities or {"scan": True, "rotate": False, "connect": False},
        "hints": [{"on": "LevelStart", "show": "Move"}],
    }
    if extra:
        d.update(extra)
    d["rooms"] = rooms
    d["objects"] = list(objects)
    d["connections"] = [{"a": a, "b": b} for a, b in connections]
    d["goal"] = goal_
    d["signs"] = list(signs)
    d["interactables"] = []
    return d


def exit_room(rid="Room_G", pos=(0, 0, 45)):
    return room(rid, pos, (6, 4, 6), doors=[door("Socket_G_01", "South")])


# ------------------------------------------------------------------ 08: #9 Between the Panels (chapter 3)

def sandbox_08():
    # Gallery W: three panels (fixed doors) side by side on the north wall. P1-P3: the "same" room three times
    # (6 x 4 x 8, door on the south wall flush with the east wall, a desk against the back wall); P2 has the box
    # (flush against the east wall: box projection is exact for things against a wall, §8.10); P3 has the hole
    # (a 1.5 m-sill exit in its north wall).
    panels = [-3.6, 0.0, 3.6]
    gallery = room("Room_W", (0, 0, 0), (12, 4, 8),
                   doors=[door(f"Socket_W_0{i + 1}", "North", x) for i, x in enumerate(panels)])

    def p(n, x, extra_doors=()):
        return room(f"Room_P{n}", (x, 0, 24), (6, 4, 8),
                    doors=[door(f"Socket_P{n}_01", "South", 1.75)] + list(extra_doors),
                    fixtures=[block(f"Desk_P{n}", (-1.5, 0.375, 3.5), (2.0, 0.75, 1.0))])

    rooms = [gallery, p(1, -20), p(2, 0),
             p(3, 20, [door("Socket_P3_02", "North", 1.75, elevation=1.5)]),
             exit_room()]
    signs = [sign(str(i + 1), (x, 3.4, 3.95), 0.0, 0.35) for i, x in enumerate(panels)]
    return level("Sandbox_Impossible_08", (0, 0, -2.5), 0.0, rooms,
                 [("Socket_W_01", "Socket_P1_01"), ("Socket_W_02", "Socket_P2_01"),
                  ("Socket_W_03", "Socket_P3_01"), ("Socket_P3_02", "Socket_G_01")],
                 goal("Room_G", (0, 0, 1)), objects=[box("Box_P2", "Room_P2", (2.25, 0, 0.5))], signs=signs)


# ------------------------------------------------------------------ 09: #10 The Sun Comes Up Through the Floor

def sandbox_09():
    # A (ground) sits right on top of the basement B, which sits right on top of a sealed crawlspace K: so both
    # floor fold panels are light-only (LightOnlyHatch: glass plate, nobody drops through). Sun straight down through
    # A's skylight onto A's floor panel, where the box stands (the blocker is in the beam you can see, §8.10 ①).
    # FOLD A's floor <-> B's floor: the beam goes down into A's floor and comes UP out of B's floor, onto the paper
    # flower on B's ceiling, which powers B's exit. Wrong choice: B's high wall panel turns it into a flat beam.
    a = room("Room_A", (0, 4.5, 0), (8, 4, 8),
             doors=[door("Socket_A_F", "Floor", 0.0, kind="Fold", offsetZ=0.0, up="North"),
                    door("Socket_A_01", "East", 2.0)],
             apertures=[{"id": "Sky_A", "wall": "Ceiling", "offset": 0.0, "offsetZ": 0.0, "size": 1.2}])
    b = room("Room_B", (0, 0, 0), (8, 4, 8),
             doors=[door("Socket_B_F", "Floor", 2.0, kind="Fold", offsetZ=-1.0, up="North"),
                    door("Socket_B_W", "West", 1.0, kind="Fold", elevation=1.5),
                    door("Socket_B_01", "South", -2.0),
                    door("Socket_B_02", "North", -2.0, powered=False)],
             fixtures=[{"id": "Sensor_B", "type": "Sensor", "face": "Ceiling", "center": v(2.0, 4.0, -1.0),
                        "powers": ["Socket_B_02"]}])
    k = room("Room_K", (0, -2.75, 0), (8, 2.25, 8))
    rooms = [a, b, k, exit_room()]
    signs = [sign("B1", (4.2, 4.5 + 3.0, 2.0), 90.0, 0.3)]
    return level("Sandbox_Impossible_09", (-2, 4.5, -2.5), 45.0, rooms,
                 [("Socket_A_01", "Socket_B_01"), ("Socket_B_02", "Socket_G_01")],
                 goal("Room_G", (0, 0, 1)),
                 abilities={"scan": True, "rotate": False, "connect": False, "fold": True},
                 objects=[box("Box_A", "Room_A", (0, 0, 0))], signs=signs,
                 extra={"sun": {"direction": v(0, -1, 0)}, "maxActiveFolds": 1})


# ------------------------------------------------------------------ 10: #11 Next Door All Along

def sandbox_10():
    # S and D are back to back (S's east wall touches D's west wall). The way from S to D is four seamless doors
    # through three far-away rooms that turn you round twice. D's door lands on a 0.5 m dais: the box in D cannot go
    # back that way. Cut D's west wall: behind it is S (the bench is still there); push the box in, under S's high
    # exit. S's side of the cut starts behind a blackboard (cutCover, §8.10): no dashed line, cannot be aimed at.
    s = room("Room_S", (0, 0, 0), (8, 4, 8),
             doors=[door("Socket_S_01", "South", 0.0),
                    door("Socket_S_C", "East", 0.0, kind="Cut", cutCover=True),
                    door("Socket_S_02", "West", 0.0, elevation=1.5)],
             fixtures=[block("Bench_S", (2.4, 0.225, -2.5), (2.0, 0.45, 0.6), look="bench")])
    d = room("Room_D", (8.5, 0, 0), (8, 4, 8),
             doors=[door("Socket_D_C", "West", 0.0, kind="Cut"),
                    door("Socket_D_01", "North", 2.0, elevation=0.65)],
             fixtures=[block("Dais_D", (0, 0.25, 3.0), (8.0, 0.5, 2.0))])
    r1 = room("Room_R1", (-30, 0, 0), (4, 4, 12),
              doors=[door("Socket_R1_01", "South", 0.0), door("Socket_R1_02", "North", 0.0)])
    r2 = room("Room_R2", (-30, 0, 30), (12, 4, 4),
              doors=[door("Socket_R2_01", "East", 0.0), door("Socket_R2_02", "West", 0.0)])
    r3 = room("Room_R3", (-45, 0, 0), (12, 4, 4),
              doors=[door("Socket_R3_01", "West", 0.0), door("Socket_R3_02", "East", 0.0)])
    rooms = [s, d, r1, r2, r3, exit_room("Room_G", (0, 0, 50))]
    return level("Sandbox_Impossible_10", (-1.5, 0, 1.5), 180.0, rooms,
                 [("Socket_S_01", "Socket_R1_01"), ("Socket_R1_02", "Socket_R2_01"),
                  ("Socket_R2_02", "Socket_R3_01"), ("Socket_R3_02", "Socket_D_01"),
                  ("Socket_S_02", "Socket_G_01")],
                 goal("Room_G", (0, 0, 1)),
                 abilities={"scan": True, "rotate": False, "connect": False, "fold": False, "cut": True},
                 objects=[box("Box_D", "Room_D", (0, 0, 0))],
                 extra={"cuts": [{"a": "Socket_S_C", "b": "Socket_D_C"}]})


# ------------------------------------------------------------------ 11: #12 The Sixth Floor (+ #8 the map slips)

STOREY = 4.0          # chapter 4: 3.5 m rooms + slabs
CLASS = (12.0, 3.5, 10.0)
TOWER_X = 9.5         # stairwell east of the classrooms (classroom outer x = 6.25; tower interior 6.5 .. 12.5)
SIXTH = (60.0, 0.0, 0.0)            # where 601 really is
SIXTH_SEEN = (0.0, 5 * STOREY, 0.0)  # where the stair says it is: on the roof of 501
SET_SHIFT = (SIXTH[0] - SIXTH_SEEN[0], SIXTH[1] - SIXTH_SEEN[1], SIXTH[2] - SIXTH_SEEN[2])
DOOR_Z = -3.6


def stair_blocks():
    """Switchback stair in the tower (local x -3..3, z -5..5): per storey a flight up north on the west half, a landing,
    a flight up south on the east half, a landing; 8 steps of 0.25 x 0.5 m per flight. Five storeys (0 -> 20 m)."""
    blocks = []
    for k in range(5):
        y0 = k * STOREY
        for i in range(1, 9):
            top = y0 + 0.25 * i
            blocks.append(block(f"Step_{k}_A{i}", (-1.5, top - 0.125, -2.0 + 0.5 * i - 0.25), (3.0, 0.25, 0.5)))
        blocks.append(block(f"Landing_{k}_N", (0.0, y0 + 2.0 - 0.125, 3.5), (6.0, 0.25, 3.0)))
        for j in range(1, 9):
            top = y0 + 2.0 + 0.25 * j
            blocks.append(block(f"Step_{k}_B{j}", (1.5, top - 0.125, 2.0 - 0.5 * j + 0.25), (3.0, 0.25, 0.5)))
        blocks.append(block(f"Landing_{k}_S", (0.0, y0 + STOREY - 0.125, -3.5), (6.0, 0.25, 3.0)))
    return blocks


def yard(rid, pos, with_door, plan_offset=None):
    doors = [door("Socket_YARD_ST", "North", TOWER_X - 3.0)] if with_door else []
    windows = [window("North", -3.0, 0.9, 6.0, 1.8)] if with_door else []
    prefix = "Yard" if with_door else "Set"
    fixtures = [block(f"{prefix}_Podium", (-3.0, 0.6, -5.0), (6.0, 1.2, 3.0)),
                block(f"{prefix}_BenchW", (-9.0, 0.225, 2.0), (0.6, 0.45, 4.0), look="bench"),
                block(f"{prefix}_BenchE", (9.0, 0.225, 2.0), (0.6, 0.45, 4.0), look="bench"),
                block(f"{prefix}_Post", (6.0, 1.5, -5.0), (0.2, 3.0, 0.2))]
    extra = {"planOffset": v(*plan_offset)} if plan_offset else None
    return room(rid, pos, (26, 3, 16), ceiling=False, doors=doors, windows=windows, fixtures=fixtures, extra=extra)


# A tall classroom window (low sill): standing at the glass you can look steeply down at the yard below.
CLASS_WINDOW = window("South", 0.0, 0.4, 8.0, 2.6)


def sandbox_11():
    classrooms = []
    for n in range(1, 6):
        y = (n - 1) * STOREY
        doors = [door(f"Socket_{n}01_E", "East", DOOR_Z)] if n == 5 else []
        classrooms.append(room(f"Room_{n}01", (0, y, 0), CLASS, doors=doors,
                               windows=[CLASS_WINDOW]))
    tower_doors = [door("Socket_ST_Y", "South", 0.0)]
    for n in range(2, 5):  # the landings' classroom doors are shut (no partner: solid film)
        tower_doors.append(door(f"Socket_ST_{n}", "West", DOOR_Z, elevation=(n - 1) * STOREY))
    tower_doors.append(door("Socket_ST_5", "West", DOOR_Z, elevation=4 * STOREY))
    tower_doors.append(door("Socket_ST_R", "West", DOOR_Z, elevation=5 * STOREY))
    tower = room("Room_ST", (TOWER_X, 0, 0), (6, 23.5, 10), doors=tower_doors, fixtures=stair_blocks())
    sixth = room("Room_601", SIXTH, CLASS, doors=[door("Socket_601_E", "East", DOOR_Z)],
                 windows=[CLASS_WINDOW],
                 extra={"planOffset": v(SIXTH_SEEN[0] - SIXTH[0], SIXTH_SEEN[1] - SIXTH[1], SIXTH_SEEN[2] - SIXTH[2])})
    real_yard = yard("Room_YARD", (3.0, 0, -13.5), True)
    # The set: the yard again, where it would be seen from a sixth floor (601's window, one storey further down
    # than from 501). Drawn on the plan where the yard is (planOffset) and never counted as a storey.
    set_yard = yard("Room_SETYARD", (3.0 + SET_SHIFT[0], SET_SHIFT[1], -13.5 + SET_SHIFT[2]), False,
                    plan_offset=(-SET_SHIFT[0], -SET_SHIFT[1], -SET_SHIFT[2]))
    rooms = [real_yard] + classrooms + [tower, sixth, set_yard]
    zone = {"id": "Z1", "nameKey": "zone.sandbox.z1", "rooms": [r["roomId"] for r in rooms], "maxActiveFolds": 1,
            "checkpoints": [{"id": "cp_yard", "roomId": "Room_YARD", "center": v(-3, 0, 2), "size": v(3, 2.5, 3),
                             "spawn": v(-3, 0, 2), "yaw": 0}]}
    signs = [sign("5F", (TOWER_X - 2.9, 4 * STOREY + 2.8, -1.5), 270.0, 0.3),
             sign("ROOF", (TOWER_X - 2.9, 5 * STOREY + 2.8, -1.5), 270.0, 0.3)]
    return level("Sandbox_Impossible_11", (0, 0, -15), 0.0, rooms,
                 [("Socket_YARD_ST", "Socket_ST_Y"), ("Socket_ST_5", "Socket_501_E"),
                  ("Socket_ST_R", "Socket_601_E")],
                 goal("Room_601", (-3, 0, 2)), signs=signs,
                 extra={"zones": [zone]})


# ------------------------------------------------------------------ 12: #13 Every Door Faces North

def sandbox_12():
    # Cross hall X: one door on each wall. Yard Y: four doors side by side in its south wall, all facing north; X's
    # N / E / S / W door comes out of Y's door 1 / 2 / 3 / 4 (0 / 90 / 180 / 270 degree turns). Y is four lanes
    # (0.5 m curbs: the player hops them, the box cannot cross). The plate is at the north end of lane 2; the box
    # starts in lane 4. South out of lane 4 -> in at X's west door heading east -> on out of X's east door -> lane 2,
    # heading north. The hall is the box's corner.
    lanes = [-4.2, -1.4, 1.4, 4.2]
    x = room("Room_X", (0, 0, 0), (8, 4, 8),
             doors=[door("Socket_X_N", "North"), door("Socket_X_E", "East"),
                    door("Socket_X_S", "South"), door("Socket_X_W", "West")])
    curbs = [block(f"Curb_{i}", (cx, 0.25, 0.0), (0.3, 0.5, 10.4)) for i, cx in enumerate([-2.8, 0.0, 2.8])]
    tray = {"id": "Tray_Y", "type": "Tray", "face": "Floor", "center": v(lanes[1], 0.0, 4.6), "inner": 1.6,
            "rim": 0.1, "depth": 0.02, "plate": {"id": "Plate_Y", "powers": ["Socket_Y_X"]}}
    y = room("Room_Y", (0, 0, 24), (12, 4, 12), ceiling=False,
             doors=[door(f"Socket_Y_{i + 1}", "South", lx) for i, lx in enumerate(lanes)]
             + [door("Socket_Y_X", "North", lanes[2], powered=False)],
             fixtures=curbs + [tray])
    rooms = [x, y, exit_room("Room_G", (0, 0, 45))]
    signs = [sign("N", (0, 3.3, 3.95), 0.0, 0.5), sign("N", (lanes[0], 3.3, 24 + 5.95), 0.0, 0.5)]
    return level("Sandbox_Impossible_12", (0, 0, -2), 0.0, rooms,
                 [("Socket_X_N", "Socket_Y_1"), ("Socket_X_E", "Socket_Y_2"), ("Socket_X_S", "Socket_Y_3"),
                  ("Socket_X_W", "Socket_Y_4"), ("Socket_Y_X", "Socket_G_01")],
                 goal("Room_G", (0, 0, 1)), objects=[box("Box_Y", "Room_Y", (lanes[3], 0, 2.0))], signs=signs)


# ------------------------------------------------------------------ 13: #14 The Sideways Chute (#3's sequel)

def sandbox_13():
    # A: upright, 16 m long, a 0.6 m curb across the middle (the player hops it, the box cannot). B, behind A's long
    # window, lies on its side (gravity -X: its floor is its west end). A's north door at the east end is B's door
    # 11.5 m "up" B: a box pushed in falls "down" B = flies west past A's window, over the curb, and lands on B's
    # floor beside B's other door, which is A's north door at the west end. EXIT: A's west wall, 1.5 m sill.
    a = room("Room_A", (0, 0, 0), (16, 4, 6),
             doors=[door("Socket_A_N", "North", 5.1), door("Socket_A_W", "North", -6.4),
                    door("Socket_A_X", "West", 0.0, elevation=1.5)],
             windows=[window("North", -0.75, 0.6, 7.5, 2.6)],
             fixtures=[block("Curb_A", (0, 0.3, 0), (0.3, 0.6, 6.0))])
    # B stands 1 m clear of A (not wall to wall): a box half-way through A's north door must not touch B's south wall
    # (Issue #43, the space behind a portal).
    b = room("Room_B", (0, 0, 7.5), (15, 4, 6), gravity=(-1, 0, 0),
             doors=[door("Socket_B_1", "South", 5.1, elevation=0.9, up="East"),
                    door("Socket_B_2", "South", -6.4, elevation=0.9, up="East")],
             windows=[window("South", -0.75, 0.6, 7.5, 2.6, frameThickness=0.0)])
    rooms = [a, b, exit_room("Room_G", (0, 0, 50))]
    return level("Sandbox_Impossible_13", (3.0, 0, -1.5), 0.0, rooms,
                 [("Socket_A_N", "Socket_B_1"), ("Socket_A_W", "Socket_B_2"), ("Socket_A_X", "Socket_G_01")],
                 goal("Room_G", (0, 0, 1)), objects=[box("Box_A", "Room_A", (5.1, 0, -1.0))])


SANDBOXES = [sandbox_08, sandbox_09, sandbox_10, sandbox_11, sandbox_12, sandbox_13]


def main():
    check = "--check" in sys.argv
    stale = []
    for make in SANDBOXES:
        data = make()
        path = os.path.join(LEVELS, data["levelId"] + ".json")
        text = json.dumps(data, indent=2, ensure_ascii=False) + "\n"
        old = open(path, encoding="utf-8").read() if os.path.exists(path) else None
        if check:
            if old != text:
                stale.append(data["levelId"])
            continue
        if old != text:
            with open(path, "w", encoding="utf-8") as f:
                f.write(text)
            print("wrote", os.path.relpath(path, ROOT))
    if check and stale:
        print("stale:", ", ".join(stale))
        sys.exit(1)


if __name__ == "__main__":
    main()
