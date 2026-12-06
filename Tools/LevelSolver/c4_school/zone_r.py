"""Zone R · 六楼 / 6th Floor (Room_504 storeroom, Room_601). Impossible spaces #12 不存在的六楼 + #8 地图说漏嘴
(Documentation/GDD/Impossible_Spaces_v0.1.md §8.4, §11; geometry: sixth_floor.py).

Interface (main generator): 601's box in copy space, its windows (south x2 = the yard one storey further down, west =
along the school's own roof), Sky_601, its plan offset; the shaft's far end Socket_SHAFT_6 <-> Socket_601_n (Fixed,
seamless: the stair that goes one floor too far); 504's corridor door (linked Fixed pair to G5, since 504 left zone A)
and 504's east door Socket_504_e <-> Socket_H6_w (zone S), powered by Sensor_504.

The puzzle ("用上六楼"): 504 is the dark storeroom at the end of the fifth floor (zone A walks past it). Its red
ceiling hatch 504_rC is out of reach, a sun sensor lies on the floor under it, and its east door is dead ("本门由感光板供电"). Above 504 there is only the roof. The shaft goes one floor too far, into 601, whose floor has a red hatch with
the sun spot of its skylight on it. The plan, only now, says "storey 6 / 5" and draws 601 over 504; the hatch in 601's
floor is over the hatch in 504's ceiling. CONNECT 601_rF -> 504_rC: the light falls through the floor of a storey
that does not exist onto the sensor in the one below, 504's east door wakes up. Drop through the hatch (or walk back
round through zone A) and take it: zone S.

Exit condition (solve.py): --zone R --zone-goal-light Sensor_504.
"""
from .common import S, V, door
from . import sixth_floor as SIX

ZONE = 'R'
STUBBED = False

SENSOR = 'Sensor_504'
POWERS = [S('504', 'e'), S('H6', 'w')]

SOLVED = {'links': [(S('601', 'rF'), S('504', 'rC'))]}


def sign(room, text, x, y, z, yaw, h=0.16):
    return {'roomId': f'Room_{room}', 'text': text, 'position': V(x, y, z), 'yawDegrees': yaw, 'letterHeight': h}


def apply(z):
    z.add_door('601', door(S('601', 'rF'), 'Floor', SIX.HATCH601[0], 'Reconfigurable', offsetZ=SIX.HATCH601[1],
                           up='North'))
    z.add_door('504', door(S('504', 'rC'), 'Ceiling', SIX.HATCH504[0], 'Reconfigurable', offsetZ=SIX.HATCH504[1],
                           up='North'))
    z.fixture('504', {'id': SENSOR, 'type': 'Sensor', 'face': 'Floor', 'center': V(SIX.SENSOR504[0], 0.0, SIX.SENSOR504[1]),
                      'powers': list(POWERS)})
    z.fixture('504', {'id': 'Crates_504', 'type': 'Block', 'look': 'crates',
                      'center': V(2.6, 0.6, -2.6), 'size': V(2.0, 1.2, 2.0)})
    # 504 (world x 21.5 .. 29.5, y 16, z -4 .. 4): east door (z +2) and its dead lamp label; read looking east.
    z.sign(sign('504', '本门由感光板供电\nPOWERED BY THE SUN SENSOR', 29.45, 18.85, 2.0, 90.0, 0.12))
    # 601 (physical: x 1021.5 .. 1029.5, y 20.5): the room number over the blackboard (east wall), read looking east.
    px, py, pz = SIX.P601
    z.sign(sign('601', '601', px + 3.95, py + 2.95, pz, 90.0, 0.2))
