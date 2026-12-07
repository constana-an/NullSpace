"""Writes Tools/ArtShots/c6_mech.json: C6-MECH cameras (player eye 1.6 m), every main shot in all three acts,
plus one shot per sandbox that shows the same parts (dusk only: sandboxes have no acts)."""
import json, os
REF = "Documentation/ArtBible/img/c3_comic/ch5_B_1.jpg"
MAIN = [
    # name, room, eye, yaw, pitch
    ("box_hall", "Room_HALL", (-0.2, 1.6, 1.2), 232, -18),
    ("box_gueste", "Room_GUESTE", (-2.4, 1.6, 1.0), 140, -18),
    ("box_store", "Room_STORE", (1.5, 1.6, -1.2), 312, -8),
    ("ice_hall", "Room_HALL", (-4.4, 1.6, 1.2), 112, -14),
    ("ice_lane", "Room_LANE", (-6.2, 1.6, -2.0), 80, -12),
    ("ice_bathg", "Room_BATHG", (-4.2, 1.6, 1.6), 118, -14),
    ("ice_yard", "Room_YARD", (8.0, 1.6, -1.5), 290, -8),
    ("ice_court", "Room_COURT", (-6.0, 1.6, -8.0), 72, -10),
    ("ice_storek", "Room_STOREK", (2.4, 1.6, 2.2), 236, -22),
    ("shoji_guestc", "Room_GUESTC", (-2.2, 1.6, 0.6), 96, -2),
    ("shoji_gueste", "Room_GUESTE", (0.4, 1.6, -2.6), 350, -2),
    ("shoji_guestd", "Room_GUESTD", (-1.6, 1.6, -2.2), 40, -2),
    ("tf_yard_front", "Room_YARD", (7.0, 1.6, 0.4), 278, 2),
    ("tf_yard_far", "Room_YARD", (5.5, 1.6, -7.0), 330, 3),
    ("tf_yard_back", "Room_YARD", (-6.5, 1.6, 3.2), 96, 2),
    ("tf_court_entry", "Room_COURT", (4.0, 1.6, -8.6), 0, 0),
    ("tf_court_front", "Room_COURT", (-1.5, 1.6, -7.5), 64, 2),
    ("icewall_store", "Room_STORE", (1.6, 1.6, 0.2), 250, -6),
    ("icewall_storein", "Room_STOREIN", (2.2, 1.6, 0.4), 240, -10),
]
SANDBOX = [
    ("sb_ice_tray", "Sandbox_SnowInn_Ice_01", "Room_B", (-2.6, 1.6, 1.6), 112, -18),
    ("sb_ice_box", "Sandbox_SnowInn_Ice_01", "Room_A", (-5.0, 1.6, 0.2), 70, -14),
    ("sb_shoji", "Sandbox_SnowInn_Shoji_01", "Room_A", (-1.0, 1.6, -2.4), 40, -2),
    ("sb_twoface", "Sandbox_SnowInn_TwoFace_01", "Room_Y", (4.5, 1.6, 5.0), 222, 3),
    ("sb_melt", "Sandbox_SnowInn_Melt_01", "Room_R", (1.2, 1.6, -1.6), 315, -14),
]
shots = []
for name, room, eye, yaw, pitch in MAIN:
    for act in ("dusk", "night", "dawn"):
        shots.append({"name": f"{name}_{act}", "room": room, "local": True, "act": act,
                      "eye": dict(zip("xyz", eye)), "yaw": yaw, "pitch": pitch, "ref": REF})
for name, level, room, eye, yaw, pitch in SANDBOX:
    shots.append({"name": name, "level": level, "room": room, "local": True,
                  "eye": dict(zip("xyz", eye)), "yaw": yaw, "pitch": pitch, "ref": REF})
out = os.path.join(os.path.dirname(__file__), "..", "..", "..", "ArtShots", "c6_mech.json")
json.dump({"level": "Level_C6_SnowInn", "width": 1600, "height": 900, "shots": shots}, open(out, "w"), indent=1)
print(len(shots), "shots ->", os.path.normpath(out))
