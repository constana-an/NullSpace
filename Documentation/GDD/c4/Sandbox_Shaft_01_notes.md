# Sandbox_Shaft_01 — 说明（数据 `Assets/_Project/Data/Levels/Sandbox_Shaft_01.json`）

用途：第 4 章系统设计 §6 的 S6 证明关（X1 常开门洞、X2 天窗遮挡、小孔穿光、侧向重力竖井、掉出关卡回存档点、不站稳不存档）。不在 `Chapters.json`。机器人测试 `Tests/PlayMode/ShaftSandboxPlayTests.cs`，求解器测试 `Tools/LevelSolver/tests/test_ch4_extensions.py`（`ShaftSandboxTests`）。生成脚本留在会话草稿里，以本 JSON 为准。

关卡级：太阳 `(1, −1, 0)`（45°，每下降 1 m 向东 1 m），`sun.occlusion: true`；能力 scan / rotate / connect / cut，fold 关；`objectTraversal` 关（箱子只走真开口）；终点在 SIDE 东北角（局部 (3,0,3)，1.5 m，机器人不会碰到）。墙厚全部 0.25。

## 房间（position = 地板顶面中心，世界系）

| 房间 | 区 | position | size | 要点 |
|---|---|---|---|---|
| Room_ANTE | Z1 | (0, 0, 0) | 8×4×8 | 出生 (0,0,−2.5)，cp_ante；天窗 Sky_Ante（天花板 x = 1.875，1.2 m）；箱子 Box_Ante 局部 (1,0,0) |
| Room_SIDE | Z1 | (8.5, 0, 0) | 8×4×8 | 与 ANTE 贴墙，**常开门洞** Ante_o ↔ Side_o（`cuts` 里 `"open": true`）；感光板 Sensor_Side 局部 (−2.5,0,0) 给 Top_e 供电 |
| Room_SHAFT | Z1 | (−12, 0, 0) | 4×12×4 | **重力 (−1,0,0)**：地面是西墙（世界 x = −14），沿 +Y 走 12 m；门 A（南墙，侧躺 `up: East`，门槛在地面）、门 B（北墙，正立） |
| Room_TOP | Z1 | (−24, 0, 0) | 8×4×8 | 门 B 的另一端；cp_top 紧贴南门（局部 z −4..−1.5） |
| Room_UNDER | Z1 | (0, 0, −20) | 8×4×8 | 天窗 Sky_Under（天花板 x = −2）；感光板 Sensor_Under 局部 (2.125,0,0) 给 Under_e 供电 |
| Room_OVER | Z1 | (0, 4.5, −20) | 8×4×8 | 叠在 UNDER 上；地面开口 Gap_Over（x = −2.25）；西墙剪口 Over_c（门槛 0.2 m） |
| Room_OVERW | Z1 | (−8.5, 4.5, −20) | 8×4×8 | 东墙剪口 OverW_c；天窗 Sky_OverW（天花板 x = 2.0） |
| Room_CUBE | Z2 | (0, 0, 20) | 6×6×6 | 双轴（X、Z）立方体，开局 `X+`；0.6 m 小孔 Sky_CubeT（顶，x −1，z +0.5）、Sky_CubeE（东墙，高 2.0，z +0.5）；没有门 |
| Room_ABOVE | Z2 | (−2, 6.5, 20) | 12×4×8 | 压在立方体上；地面开口 Gap_Above（x 0.75，z 0.5，0.6 m）、天窗 Sky_Above（x −3.5，z 0.5）；cp_above |

连接：Ante_s↔Shaft_a、Shaft_b↔Top_s、Top_e↔Side_e（Sensor_Side 供电）、Ante_u↔Under_n、Under_w↔OverW_s、Under_e↔Over_n（Sensor_Under 供电）、Ante_n↔Above_s（跨区固定门）。剪口：Ante_o↔Side_o（常开）、OverW_c↔Over_c（普通剪口）。

## 每条要证明的事

- **(a) 常开门洞**：开局 Sky_Ante 的光斜穿门洞（门洞处光高 2.0 → 1.5 m，门楣 2.2）落在 Sensor_Side 上；没有纸板、没有剪的交互、扫描器显示"门洞 / OPEN · 直通"。把箱子从 ANTE 推过门洞进 SIDE：途中挡光、过去后光恢复；人跟着走过去，不计穿门次数。
- **(b) 天窗遮挡**：Sky_Under 朝天的直线依次穿过 UNDER 天花板 → OVER 地面开口 → OVER 内部 → OVER 西墙（剪口位置）→ OVERW 东墙（剪口）→ OVERW 天窗。剪口没剪时被挡：Sky_Under 不发光，Sensor_Under 不亮。剪开后不再遮挡，Sensor_Under 亮、Under_e 通电。Sky_OverW 自己的光柱正好沿同一条线往下走，剪开前停在剪口纸板上，剪开后也落到 Sensor_Under（物理上一致）。
- **(c) 小孔穿光**：Sky_Above 的光从 ABOVE 地面开口进立方体顶上的小孔、从东墙小孔出去，只有一个姿态（单位姿态）做得到；两个小孔都偏 z +0.5，打破"绕 (1,1,0) 转 180° 互换两个孔"的对称。开局姿态 `X+` 不通。
- **(d) 侧向重力竖井**：ANTE 西门 → 竖井门 A：刚性映射把 −Y 送到 −X，无缝；站在竖井西墙上沿 +Y 走到门 B；门 B → TOP 重力不兼容，走过渡（遮罩 + 重力优先）；回程同样两种。存档点 cp_ante 在竖井旁的前室（存档点不能在竖井里，S1 澄清）。
- **(e) 掉出关卡**：掉到关卡外包围盒以外 20 m（`CheckpointDirector.FallOutMargin`）回到当前区域最后到过的存档点（没到过就是该区第一个），世界状态不动、当场不写盘。
- **(f) 不站稳不存档**：从门 B 过渡进 TOP 时脚已经在 cp_top 体积里（Busy），落地站稳后才存；从空中掉进 cp_top 体积同理。
