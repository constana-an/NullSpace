# Sandbox_Zones_01 — 说明与路线（数据 `Assets/_Project/Data/Levels/Sandbox_Zones_01.json`）

用途：第 4 章系统设计 §1.4 / §2.5 的 PlayMode 测试关（存档点读档、区域重置）。3 个区域、9 间房，重力 −Y，全部带天花板，能力全开（scan / rotate / connect / fold / cut），`objectTraversal: true`，`maxActiveFolds` 关卡级 1、每区 1。
**状态：只用 Python 离线检查器和 `gen_c4_scale_sandbox.self_check` 验证过，没有经过 Unity 的 `LevelLayout.Validate`（`zones` 代码尚不存在）。**

向量编码：与现有关卡一致，用对象 `{"x":..,"y":..,"z":..}`（`JsonUtility` 解不了数组）。存档点的 `center` / `size` / `spawn` 取**房间局部坐标**（与 `goal.center` 同一约定：原点 = 地板顶面中心，center = 底面中心）；`yaw` 为度。

## 房间表（position = 地板顶面中心，世界系；size = 室内宽 x × 高 y × 深 z；wallThickness 全部 0.25）

| 房间 | 区 | position | size | 备注 |
|---|---|---|---|---|
| Room_Hub | Z1 | (0, 0, 0) | 10×4×10 | 出生点 (0,0,−3)，北墙窗（offset 0）对着 Room_Lab 南墙窗，cp_z1 |
| Room_Gate | Z2 | (-8.5, 0, 14) | 8×4×8 | Z2 入口，cp_z2 |
| Room_Lab | Z2 | (0, 0, 14) | 8×4×8 | 南窗（隔窗可见 Socket_Lab_r1）；与 Annex 贴墙（剪口） |
| Room_Annex | Z2 | (8.5, 0, 14) | 8×4×8 | 箱子 + 压板；地板剪口（正下方是 Room_Pit） |
| Room_Cube | Z2 | (0, 0, 26) | 8×8×8 | 双轴旋转立方体（X、Z） |
| Room_Entry | Z3 | (18, 0, 0) | 8×4×8 | Z3 入口，cp_z3 |
| Room_Beam | Z3 | (18, 0, -10) | 8×4×8 | 天窗 + 感光板；供电给 Socket_Beam_x / Socket_Goal_in |
| Room_Pit | Z3 | (8.5, -4, 14) | 8×3.5×8 | 在 Annex 正下方（高 3.5，叠放精确贴合） |
| Room_Goal | Z3 | (26.5, 0, -10) | 8×4×8 | 终点 goal：center (0,0,0) size (2,2,2) |

## Socket 表

世界坐标 = 门洞中心（门槛上 `height/2` 处，舱口在板中心面）。

| Socket | 房间 | 墙 / offset | kind | 其他 | 世界中心 | 对端 |
|---|---|---|---|---|---|---|
| Socket_Hub_z2 | Room_Hub | West @0 | Fixed | PlayerOnly | (-5.125, 1.100, 0.000) | Socket_Gate_in |
| Socket_Hub_z3 | Room_Hub | East @0 | Fixed | PlayerOnly | (5.125, 1.100, 0.000) | Socket_Entry_in |
| Socket_Gate_in | Room_Gate | West @0 | Fixed | PlayerOnly | (-12.625, 1.100, 14.000) | Socket_Hub_z2 |
| Socket_Gate_out | Room_Gate | East @0 | Fixed |  | (-4.375, 1.100, 14.000) | Socket_Lab_in |
| Socket_Gate_p | Room_Gate | South @0 | Fixed | 初始断电 | (-8.500, 1.100, 9.875) | Socket_Annex_p |
| Socket_Lab_in | Room_Lab | West @0 | Fixed |  | (-4.125, 1.100, 14.000) | Socket_Gate_out |
| Socket_Lab_c | Room_Lab | East @-2 | Cut |  | (4.125, 1.100, 12.000) | Socket_Annex_c (剪口对) |
| Socket_Lab_r1 | Room_Lab | North @0 | Reconfigurable |  | (0.000, 1.100, 18.125) | Socket_Cube_r1 |
| Socket_Lab_f | Room_Lab | South @2.75 | Fold | elevation 1.6 | (2.750, 2.700, 9.875) | — |
| Socket_Annex_c | Room_Annex | West @-2 | Cut |  | (4.375, 1.100, 12.000) | Socket_Lab_c (剪口对) |
| Socket_Annex_r1 | Room_Annex | North @0 | Reconfigurable |  | (8.500, 1.100, 18.125) | — |
| Socket_Annex_p | Room_Annex | East @0 | Fixed | 初始断电 | (12.625, 1.100, 14.000) | Socket_Gate_p |
| Socket_Annex_f | Room_Annex | South @0 | Fold | elevation 1.6 | (8.500, 2.700, 9.875) | — |
| Socket_Annex_fc | Room_Annex | Floor @(0.35,2.75) | Cut | offsetZ 2.75, up North | (8.850, -0.125, 16.750) | Socket_Pit_cc (剪口对) |
| Socket_Cube_r1 | Room_Cube | South @0 | Reconfigurable |  | (0.000, 1.100, 21.875) | Socket_Lab_r1 |
| Socket_Entry_in | Room_Entry | West @0 | Fixed | PlayerOnly | (13.875, 1.100, 0.000) | Socket_Hub_z3 |
| Socket_Entry_lab | Room_Entry | South @0 | Fixed |  | (18.000, 1.100, -4.125) | Socket_Beam_in |
| Socket_Entry_r | Room_Entry | East @2.75 | Reconfigurable |  | (22.125, 1.100, 2.750) | — |
| Socket_Entry_pit | Room_Entry | East @-2.75 | Fixed |  | (22.125, 1.100, -2.750) | Socket_Pit_out |
| Socket_Entry_f | Room_Entry | North @0 | Fold | elevation 1.6 | (18.000, 2.700, 4.125) | — |
| Socket_Beam_in | Room_Beam | North @0 | Fixed |  | (18.000, 1.100, -5.875) | Socket_Entry_lab |
| Socket_Beam_x | Room_Beam | East @0 | Fixed | 初始断电 | (22.125, 1.100, -10.000) | Socket_Goal_in |
| Socket_Beam_r | Room_Beam | West @0 | Reconfigurable |  | (13.875, 1.100, -10.000) | — |
| Socket_Beam_f | Room_Beam | South @0 | Fold | elevation 1.6 | (18.000, 2.700, -14.125) | — |
| Socket_Pit_cc | Room_Pit | Ceiling @(0.35,2.75) | Cut | offsetZ 2.75, up North | (8.850, -0.375, 16.750) | Socket_Annex_fc (剪口对) |
| Socket_Pit_out | Room_Pit | West @0 | Fixed |  | (4.375, -2.900, 14.000) | Socket_Entry_pit |
| Socket_Goal_in | Room_Goal | West @0 | Fixed | 初始断电 | (22.375, 1.100, -10.000) | Socket_Beam_x |

`Socket_Annex_fc` ↔ `Socket_Pit_cc` 的剪口对写了 `"zone":"Z2"`（`ConnectionLayout` 目前没有 `zone` 字段，`JsonUtility` 会忽略；等 S1 加上）。
其余额外内容：`Plate_Annex`（Annex 地板托盘，局部中心 (−1.5, 0, −2) = 世界 (7, 0, 12)）给 `Socket_Annex_p` 和 `Socket_Gate_p` 供电；`Sensor_Beam`（Beam 地板局部 (1,0,1) = 世界 (19, 0, −9)）在天窗 `Sky_Beam`（天花板 offset (1,1)）正下方，太阳 (0,−1,0)，开局即亮，给 `Socket_Beam_x`、`Socket_Goal_in` 供电；`Box_Annex` 在 Annex 局部 (2.5, 0, −2) = 世界 (11, 0, 12)，边长 1。

## 初始连接
Hub_z2↔Gate_in、Hub_z3↔Entry_in（跨区，两端 PlayerOnly）；Gate_out↔Lab_in；**Lab_r1↔Cube_r1（红门，Z2）**；Annex_p↔Gate_p（压板供电的门）；Entry_lab↔Beam_in；Beam_x↔Goal_in（感光板供电的门）；Pit_out↔Entry_pit。未连接的红门：Annex_r1（Z2）、Entry_r 与 Beam_r（Z3，可以互连）。折痕板：Z2 = Lab_f、Annex_f；Z3 = Entry_f、Beam_f（初始都没折）。剪口对：Lab_c↔Annex_c（Z2，两间贴墙房）、Annex_fc↔Pit_cc（Z2 的地板 ↔ Z3 的天花板）。除两条 Hub 的跨区门外，没有任何连接 / 折痕跨区。

## 主路线（通关）
1. 出生 Room_Hub (0,0,−3)，cp_z1 就在这里（局部 (0,0,−3)，size 3×2.5×3）。
2. 走东墙门 `Socket_Hub_z3`（世界 (5.125, 1.1, 0) 附近）→ 到 Room_Entry（cp_z3，局部 (0,0,0)）。
3. Entry 南墙门 `Socket_Entry_lab` → Room_Beam（感光板已亮，`Socket_Beam_x` 已通电）。
4. 走 Beam 东墙门 `Socket_Beam_x` → Room_Goal，走进 goal（Goal 局部 (0,0,0)，2×2×2）。完成。

## 其他房间都能走到（简单已知路线）
- **Z2**：Hub 西墙门 `Socket_Hub_z2` → Gate（cp_z2）→ `Socket_Gate_out` → Lab → 红门 `Socket_Lab_r1`（已连 Cube_r1）→ Room_Cube。
- **隔窗发现**：站在 Hub (0,0,1.5) 朝北看（yaw 0，视线高度约 1.7），穿过 Hub 北窗和 Lab 南窗，看见 Lab 北墙的红门 `Socket_Lab_r1`（世界约 (0, 1.1, 18.125)）0.3 s 即发现。注意 Lab_r1 要在没进过 Lab 时才能证明"是隔窗发现的"。
- **Annex**：在 Lab 里对准东墙剪口 `Socket_Lab_c`（世界 (4.125, 1.1, 12)，局部 Lab 东墙 offset −2），按住交互 0.8 s 剪开，走进 Annex（`Socket_Annex_c`，世界 (4.375, 1.1, 12)）。
- **Pit**：在 Annex 里站在地板剪口 `Socket_Annex_fc`（世界 (8.85, −0.125, 16.75)）旁，剪开，跳进去；Pit 的 `Socket_Pit_out`（西墙）经 `Socket_Entry_pit` 回到 Z3 的 Entry（这条路是 Pit 回得来的唯一方式，剪口洞在 3.5 m 高的天花板上爬不回去）。
- **Gate ← Annex**：箱子压到压板上 → `Socket_Annex_p` / `Socket_Gate_p` 通电，Annex 东墙门通到 Gate 南墙门。

## 怎么把 Z2 弄乱（机器人测试用；坐标是世界系，Annex = (8.5,0,14)，Lab = (0,0,14)，Cube = (0,0,26)，Cube 旋转中心 (0,4,26)）
全部在 Z2 内完成；顺序保证每一步的前置条件已满足。
1. **剪**：Lab 里站 (3,0,12)（面朝东），对准 `Socket_Lab_c` 按住交互 0.8 s → 剪开。走进 Annex（发现 `Socket_Annex_r1`、`Socket_Annex_p`、`Socket_Annex_f` 等）。
2. **旋转双轴立方体**：进 Room_Cube（经 `Socket_Lab_r1` → `Socket_Cube_r1`，落点在 Cube 南墙内），站在轴附近（世界 (0,0,26)，安全带内），Q 进入预览：先 **X+**（滚轮 / D 到 +90°，R 确认），再 V 切到 Z 轴，**Z−**（A 到 −90°，R 确认）。结果姿态 = `initialTurns` 写法的 `["X+","Z-"]`。（旋转前玩家必须不在门触发区 / 在安全带内。）
3. **CONNECT 改线**：回到 Lab（Cube_r1 已随旋转移动，旋转后的世界位置由 `RoomShell` 给出，请用 `RoomGraphManager.TryConnect` 或站在 Lab 里操作 Lab 侧），在 Lab 里对准 `Socket_Lab_r1`，C 选源，目标选 `Socket_Annex_r1`（步骤 1 已发现），R 连接。替换语义：`Lab_r1↔Cube_r1` 断开，Cube_r1 变密封，新连接 `Lab_r1↔Annex_r1`。
4. **FOLD**：Lab 里站 (2.75,0,12)（面朝南，抬头）对准 `Socket_Lab_f`（世界 (2.75, 2.7, 9.875)）按 F，再选 `Socket_Annex_f`（世界 (8.5, 2.7, 9.875)）确认 → 一道折痕（`maxActiveFolds` 1：同区只能一道）。
5. **箱子压板**：箱子在世界 (11,0,12)（局部 (2.5,0,−2)），玩家站它东侧世界 (12, 0, 12)（局部 (3.5,0,−2)，在 `Socket_Annex_p` 触发区外：门洞局部 z∈[−1.25, 1.25]）朝西推（−X）4 m 到世界 (7,0,12)（局部 (−1.5,0,−2)）压在 `Plate_Annex` 上 → `Socket_Annex_p`、`Socket_Gate_p` 通电。
6. **箱子推下地板剪口**：先在 Annex 剪开 `Socket_Annex_fc`（站世界 (8.85, 0, 15.25)，面朝南看地板；世界洞心 (8.85, −0.125, 16.75)，洞范围 x∈[7.75, 9.95]，z∈[15.65, 17.85]）。再把箱子从压板（局部 (−1.5, 0, −2)）沿 +Z（玩家站它南侧世界 (7, 0, 10.5)）推到局部 (−1.5, 0, 2.75) = 世界 (7, 0, 16.75)（此时 x∈[6.5,7.5] 离洞 0.25 m），再沿 +X（玩家站它西侧世界 (6, 0, 16.75)）推到局部 x = 0.35（世界 (8.85, 0, 16.75)），箱子掉进 Z3 的 Room_Pit（落在世界 (8.85, −4, 16.75) 附近的地面）。压板随之断电，`Annex_p` 关闭。
7. 弄乱后的 Z2 状态 = 立方体姿态 `X+,Z−`、连接 `Lab_r1↔Annex_r1`（Cube_r1 密封）、折痕 `Lab_f↔Annex_f`、已剪 `Lab_c↔Annex_c` 与 `Annex_fc↔Pit_cc`、箱子在 Z3（家在 Z2）。**区域重置后**应全部回到初始：立方体姿态 identity、连接 `Lab_r1↔Cube_r1`、无折痕、两个剪口都合上、箱子回 Annex 局部 (2.5,0,−2)。`Z1`、`Z3` 的状态不动（Z3 自己的扰动：`Beam_r↔Entry_r` 连接，`Entry_f↔Beam_f` 折痕）。

## 离线检查输出
见提交说明：`gen_c4_scale_sandbox.self_check`（outer 盒不相交、每间房恰一个区域、socket id 唯一、连接引用存在、跨区连接 = Fixed + 两端 PlayerOnly、跨区剪口带 `zone`、剪口对几何贴合 + 法线相反 + up 相同、感光板在天窗正下方）+ `check_level_json`（Fold/Cut→Fixed 投影、去掉 `zones`）+ `check_c3_extra`：全部 OK。
