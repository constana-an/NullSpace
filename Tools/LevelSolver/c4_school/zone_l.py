"""Zone L · 大厅 / Main Hall (LOBBY, 101-103, G1, GATE). Design: master §2.5, §3 row L.

Interface: LOBBY / GATE boxes, the lobby's west trunk window, Sensor_LOBBY powering Socket_LOBBY_x + Socket_GATE_n
(the exit pair), G1 west door (from Q1), the goal in GATE. Free: furniture, signs, 1F classrooms. Nothing may block the
light between the trunk window and the sensor.

Exit condition (solve.py): --zone L --assume-beam @29.675,4.4,3.1125   (the level goal Room_GATE)
"""

ZONE = 'L'
STUBBED = False

SOLVED = {}


def apply(z):
    pass
