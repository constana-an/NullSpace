"""Zone L · 大厅 / Main Hall (LOBBY, 101-103, G1, GATE). Design: Documentation/GDD/c4/zones/Zone_L_v0.2.md
(master §2.5, §3 row L).

Interface: LOBBY / GATE boxes, the lobby's west trunk window, Sensor_LOBBY powering Socket_LOBBY_x + Socket_GATE_n
(the exit pair), G1 west door (from Q1), the goal in GATE. Free: furniture, signs, 1F classrooms. Nothing may block the
light between the trunk window and the sensor.

No puzzle ("合上"): furniture and signs only, all of it at least 2 m from the beam's last segment (window -> sensor,
LOBBY-local x -6.0 .. -4.1, z 0.45 .. 2.31, y 3.7 .. 0); trace_c4_school.py proves the beam still lands. No optional
last step (zone doc §5). No box can reach the hall (objectTraversal is off and no zone puts a box in L), so nothing in
the hall can be done wrong.

Exit condition (solve.py): --zone L --assume-beam @<L entry point>   (the level goal Room_GATE)
"""

ZONE = 'L'
STUBBED = False

SOLVED = {}


def block(fid, center, size, look=None):
    f = {'id': fid, 'type': 'Block', 'center': {'x': center[0], 'y': center[1], 'z': center[2]},
         'size': {'x': size[0], 'y': size[1], 'z': size[2]}}
    if look:
        f['look'] = look
    return f


def sign(room, text, x, y, z, yaw, h=0.18):
    return {'roomId': f'Room_{room}', 'text': text, 'position': {'x': x, 'y': y, 'z': z}, 'yawDegrees': yaw,
            'letterHeight': h}


DIRECTORY = ('教学楼 楼层索引 / DIRECTORY\n'
             '5F  五年级 501-503 · 杂物间\n'
             '4F  实验室 401-404\n'
             '3F  三年级 301-304 · 连廊→北楼\n'
             '2F  二年级 201-203 · 阶梯教室\n'
             '1F  一年级 102-103 · 传达室 · 大厅\n'
             '楼梯间放学后上锁 · 竖井在西端')


def apply(z):
    # ---------------- hall (LOBBY-local; interior x [-6, 6], z [-7, 7]; G1 doorway west wall z [1.9, 4.1];
    # exit door south wall x [-1.1, 1.1]; beam window west wall z 0.31, y 3.25-4.75; sensor (-4.125, 0, 2.3125))
    z.fixture('LOBBY', block('Bench_LOBBY_1', (5.55, 0.225, -0.5), (0.7, 0.45, 2.4), 'bench'))    # east wall, under the directory
    z.fixture('LOBBY', block('Bench_LOBBY_2', (5.55, 0.225, 5.9), (0.7, 0.45, 1.8), 'bench'))     # east wall, north end
    z.fixture('LOBBY', block('Plant_LOBBY_SE', (5.35, 0.6, -6.35), (0.8, 1.2, 0.8), 'plant'))
    z.fixture('LOBBY', block('Plant_LOBBY_SW', (-5.35, 0.6, -6.35), (0.8, 1.2, 0.8), 'plant'))
    z.fixture('LOBBY', block('Shelf_LOBBY_N', (1.0, 1.0, 6.65), (3.0, 2.0, 0.6), 'shelf'))       # trophy cabinet
    # ---------------- 101 传达室 (porter's room): desk under the corridor window, key shelf on the west wall
    z.fixture('101', block('Desk_101', (2.0, 0.4, 3.2), (2.4, 0.8, 0.9)))
    z.fixture('101', block('Shelf_101', (-3.65, 1.0, -1.0), (0.6, 2.0, 2.4), 'shelf'))

    # ---------------- signs
    # green exit signs in the 1F gallery (G1 interior x [-4, 29.5], z [4.5, 7.5]), read walking east
    for gx in (-1.0, 12.75, 26.0):
        z.sign(sign('G1', '安全出口 EXIT →', gx, 2.95, 6.0, 90.0, 0.2))
    # above the exit door, below the progress-lamp row (lamps y 3.05-3.35), read looking south
    z.sign(sign('LOBBY', '安全出口 EXIT', 36.0, 2.7, -3.95, 180.0, 0.2))
    # building directory on the east wall between the windows, above the bench, read looking east
    z.sign(sign('LOBBY', DIRECTORY, 41.95, 2.4, 2.5, 90.0, 0.14))
    # door plate of the porter's room, on the gallery side above its door (101 door at world x -2.5), read looking south
    z.sign(sign('G1', '传达室 101', -2.5, 2.65, 4.55, 180.0, 0.16))
    # plate above the lecture theatre's front door F (cross-zone Fixed link LT_f <-> G1_lt, G1 south wall at world
    # x 27.75, frame top y 2.35), read looking south; tells a player who reaches G1 from the hall where it leads
    z.sign(sign('G1', '阶梯教室 前门', 27.75, 2.65, 4.55, 180.0, 0.16))
