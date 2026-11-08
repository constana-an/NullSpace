# NULL SPACE — 第 3 章 B 翼（SUNDIAL）详细设计 v0.2

| 字段 | 内容 |
|---|---|
| 基线 | `Levels_C3_v0.1.md` §翼 B；`Ch3_Mechanics_Contract.md` 冻结规则；`Levels_C1B_v0.1.md` 格式 |
| 交付 | 同目录 `Level_C3_B1_LightRoute.json`、`Level_C3_B2_ShadowPlay.json`；无箱子，无求解器 sidecar |
| 状态 | 2026-11-08，codex / B 组；Python 求解、光路与视线检查完成；未运行 Unity，未写入正式 Levels / Chapters |
| 时长目标 | B-1 作为本翼引入：熟手 1.5–3 分钟；B-2 熟手 2–3 分钟；两关首次均按 4–6 分钟设计。尚未实测，不能用抽象动作数当计时结果 |

## 0. 共用约定

- 世界太阳方向统一为 **(0.5, −1, 0.5)**，归一化后为 (0.408248, −0.816497, 0.408248)。天窗随壳转，太阳不转。
- 房间原点是地板顶面中心；North = +Z；尺寸为 x×y×z，单位 m。全部重力 −Y、封顶、墙厚 0.25。每关外包围范围均为 x、z 各 22.5 m，远小于 60 m。
- 门洞均为默认 2.2×2.2；未列出的 offset / elevation 为 0。普通框厚默认 0.15。全部 SocketType 为默认 Standard，passes 默认 Both。无箱子，不写 `objectTraversal`。
- 高墙门门槛 1.6 > 可达台面 1.0，也高于跳跃顶点 1.1；没有垫脚物或台阶。4 m 墙上的门框顶部为 1.6+2.2+0.15=3.95，能容纳。高门可到达，不能从地面出发。
- 供电按实时 Sensor 覆盖受控门的 authored power；未受控门保留默认 true。光穿已连接门不依赖供电，玩家不挡光。
- `abilities` 显式填写五个动词。B-1 开 scan / rotate / connect；B-2 开 scan / connect / fold；其余关闭。FOLD 已在本章教学关引入，两关都不重复 `FoldPanelSpotted → Fold`。不使用 Cut 提示。显式非空 hints 避免回落到原型提示。
- 所有数字均来自当前 JSON 和仓库求解器。可达状态、死状态与最短长度是离散房间模型的结果；步行、落地、旋转安全带和 Fold 占用另作几何复核，见 §4。

### 0.1 相对 v0.1 的偏离

| 关卡 | v0.1 概念 | v0.2 | 原因与证据 |
|---|---|---|---|
| B-1 | 默认从采光立方体开始 | 从暗房 D 开始，增加 D_01↔S_01 的固定参观通道；仍是 S / D / X 三房 | 先看未亮的感光板与受控门，再进 S。可旋转房不能开普通窗；先访问 D 也让 D_02 合法进入发现集合，不靠预设 `discovered` |
| B-1 | 玩家另用 FOLD 进 D | 玩家走承载光的 CONNECT 门；关闭 fold | 概念已允许走同一扇门，玩家也不挡光。冗余 FOLD 不形成决策；最短两解都必须旋转并连接，禁 connect / rotate 均不可解 |
| B-1 | 四面各一采光口，尺寸未定 | X 轴周围 South / Ceiling / North / Floor 各一孔，均为 0.6 m | 保留四孔换向。0.6 是合同下限，小于玩家胶囊直径 0.7；转成地面开口时不能整个人掉出去。光柱中心仍准确穿孔；需 Unity 核对脚底在孔边的接触 |
| B-2 | 先 FOLD 过去，再建 CONNECT 回程 | 开局已有 H_f1↔T_f1；T_f1 朝背面、门槛 1.6，必须先走这道折痕才能发现它 | 若开局两端都已发现，过早给光后仍能再折回来，不能构成指定死局。当前唯一致命入口就是访问 T 前替换初始折痕 |
| B-2 | scan / rotate / connect / fold + 箱子 | 太阳与 H 采光口固定，关闭 rotate；删去箱子、感光板 A 与诱饵 | 本关的决定是路与光的先后，不再重复 B-1 调姿态。合同只有 OR 供电，没有“挡 A 才开另一门”的反相逻辑；本稿不引入新规则。22 状态的无箱子模型已经强制共享折痕与 CONNECT 回程；不声称穷举过所有箱子变体 |
| B-2 | 感光板 B 控制一扇红框通关门 | 控制 T_02↔X_01 的 Fixed 门；H_01 / T_01 是独立的红框回程 | 让受控出口与可改连回程各有一个职责，防止直接改连出口端绕过供电。仍必须等光点亮后才能穿 T_02 |
| B-2 | 房间与恢复路径未定 | H / T / B / X 四房；B_01↔H_02 为固定单向返回；H 与 B 有对视窗 | 玩家误走光路进入 B 后可返回，避免新增“进感光房就困死”的第二类陷阱；窗让开局能看见 B_f1 和感光板 |

## 1. B-1 — LIGHT ROUTE（光路）

> 签名转折保留：**光也走门。旋转只把光送到门上，CONNECT 才把光送到暗房。**

### 1.1 世界布局（俯视，+Z 向上）

```text
                    S：8×8×8，(0,0,0)，单轴 X
                    四孔绕 X 排列；无普通窗
                    S_02 初始在顶板 (1, 2.75)
                    X+ 后落在北墙低处，接光
                    S_01 初始在南墙

                 两房外墙间距 5.5 m

 D：8×4×8，(0,0,-14)                  X：8×4×8，(14,0,-14)
 西 D_02 红框，门槛 0.6               西 X_01 Fixed
 地面 Sensor_D → D_03                EXIT 在中央
 东 D_03 Fixed、开局断电 ──连接────── X_01
 南 D_01 Fixed ──连接──── S_01
 出生 D 中央，朝西
```

连接线表示传送拓扑，不要求两扇门在物理上相邻。

### 1.2 房间、采光口与装置

| 房间 | 尺寸 / 原点 | 窗 | 用途 |
|---|---|---|---|
| D 暗房（出生） | 8×4×8 / (0,0,−14) | 无 | 先读 Sensor_D 与受控出口；D_01 可直接去 S |
| S 采光立方体 | 8×8×8 / (0,0,0) | 无 | 单轴 X，初始 q=0，safetyMargin=0.4 |
| X 出口 | 8×4×8 / (14,0,−14) | 无 | 入口 X_01；Goal 底面中心 (0,0,0)，尺寸 2×1×2 |

| S 中采光口 | 面 | offset | elevation / offsetZ | 孔宽 |
|---|---|---:|---:|---:|
| Sky_S_South（主光） | South | −2.4375 | elevation 4.6875 | 0.6 |
| Sky_S_Top | Ceiling | −2 | offsetZ −2 | 0.6 |
| Sky_S_North | North | −2 | elevation 4 | 0.6 |
| Sky_S_Bottom | Floor | −2 | offsetZ 0 | 0.6 |

Sensor_D：D 的 Floor，局部中心 **(−3.275, 0, −0.85)**，直径 0.8，powers = `[Socket_D_03]`。圆盘距西边界还有 0.325 m；不与门 / 采光口重叠。D 自己没有采光口。

### 1.3 Socket 表

| Socket | 面 / 位置 | kind | q=0 类别、门槛 | 初始伙伴 | 发现 |
|---|---|---|---|---|---|
| D_01 | South 0 | Fixed | LowWall，0 | S_01 | 出生自动发现 |
| D_02 | West 0，elevation 0.6 | Reconfigurable | LowWall，0.6 | 无 | 出生自动发现 |
| D_03 | East 0 | Fixed | LowWall，0，**受光供电** | X_01 | 出生自动发现 |
| S_01 | South 0 | Fixed | LowWall，0 | D_01 | 进入 S 自动发现 |
| S_02 | Ceiling，offset 1 / offsetZ 2.75 / up South | Reconfigurable | CeilingHatch，8.125，只能到达 | 无 | 进入 S 自动发现 |
| X_01 | West 0 | Fixed | LowWall，0 | D_03 | 进入 X 自动发现 |

### 1.4 视线与姿态表

本关不靠隔窗发现。D、S、X 之间所有非本地 Socket 对均为 **hidden**；本地 Socket 由进入房间自动发现，不标成注视 `visible`。没有玻璃，所以所有姿态都无法形成要求穿玻璃的注视发现。`physical_model.py` 初始表没有 AMBIGUOUS。

| 玩家所在房间 | 本地自动发现 | 隔窗可发现 |
|---|---|---|
| D | D_01、D_02、D_03 | 无 |
| S | S_01、S_02 | 无 |
| X | X_01 | 无 |

以下门类别由 `physical_model.py` 的 DoorFrame 逻辑计算；光集合由 `solve.Level.beams` 调用 `beam_model.py`。光表保留两条固定连接，对比是否建立 S_02↔D_02；无箱子。

| S 姿态 | pose id | S_01 类别 / 门槛 | S_02 类别 / 门槛 | 未 CONNECT：lit sensors | 已 CONNECT：lit sensors |
|---|---:|---|---|---|---|
| q=0 初始 | 0 | LowWall / 0 | CeilingHatch / 8.125 | ∅ | ∅ |
| q=1，X+ | 1 | CeilingHatch / 8.125 | **LowWall / 0.15** | ∅ | **{Sensor_D}** |
| q=2，X+ X+ | 4 | HighWall / 5.8 | FloorHatch / −0.125 | ∅ | ∅ |
| q=3，X− | 11 | FloorHatch / −0.125 | HighWall / 5.65 | ∅ | ∅ |

唯一命中 Sensor_D 的主光轨迹（世界坐标，模型保留 1 mm 出门偏移）：

```text
(-2.4375, 8.125, 0.6875) → (1, 1.25, 4.125)  [S_02]
(-4.12459, 1.69918, -14.00041) → (-3.279, 0.008, -14.846) [Sensor_D]
door hops = 1
```

第二段落点在感光板平面上距圆心约 5.7 mm，远离圆盘边缘。

### 1.5 初始状态

出生世界 (0,0,−14)，yaw=270。S 为 pose 0。D_01↔S_01、D_03↔X_01 已连接；D_03 authored powered=false，由 Sensor_D 控制。D_02 / S_02 密封。初始已发现只有 D 的三门。Sensor_D 不亮。提示仅 `EnterRotatableRoom → Rotate`。

### 1.6 主解

1. D：扫描 Sensor_D 与它控制的 D_03。地面纸花未亮；D_03 虽有连接，不能通过。旁边 D_02 是未连接红框。
2. 走固定 D_01→S_01，进入 S，自动发现 S_02。把自己移到房间中央再预览旋转。
3. **X+ 一次**：原顶板红框落在北墙低处；Sky_S_South 转成朝天采光口，光斑准确停在 S_02 的密封膜上。此时 D 仍不亮。
4. CONNECT S_02→D_02。光立刻穿门，Sensor_D 亮，D_03 通电。这是本关的 aha。
5. 走同一扇 S_02→D_02。玩家不挡光，不用等光“让路”。再走 D_03→X_01，去中央 EXIT。

抽象主解 5 步：一次旋转、一次连接、三次穿越。两条最短解仅交换旋转与连接的顺序，都保留签名转折。

### 1.7 替代解、错误与恢复

| 路线 / 错误 | 结果 | 恢复 |
|---|---|---|
| 在 S 先连 S_02↔D_02，再 X+ | 同样是最短解；初始红框在顶上也能被瞄准，CONNECT 不要求可出发 | 直接继续 |
| 选 q=2 / q=3；或多转几次 | Sensor_D 不亮；不是死局 | 在 S 转到 q=1 |
| 连接后从固定参观路回 D，但 S 仍为错误姿态 | 出口仍断电 | D_01 回 S，再调到 q=1 |
| 未 CONNECT 就想走出口 | D_03 阻挡 | 去 S 建光路 |
| q=1 时不走红框而想从 S_01 回来 | S_01 已在顶上 | 走红框；或先转回 q=0 后走固定通道，再经固定通道回 S 恢复 q=1（更长） |

**全部致命入口：无。** 完整搜索 16 状态，死状态 0，death frontier 为空。S 各姿态都可在中央继续旋转；D 总能沿固定通道去 S。已经连好的红框不需要再次改连。

### 1.8 不靠文字的教学与所需系统

| 要理解的事 | 空间与反馈 |
|---|---|
| 旋转与连接解决不同问题 | X+ 后光停在灰膜；CONNECT 后光段延伸并点亮感光板 |
| 光和人共享门 | 通电后唯一直接回 D 的低门就是光正在穿的 S_02 |
| 人不挡光 | 玩家走过光柱，Sensor_D 与出口保持亮 |
| 选错姿态可修正 | 所有姿态无致命分支；没有一次性资源 |

所需系统均已在合同内：单轴旋转、采光口、穿 CONNECT 的光束、Sensor 供电、Fixed 门、扫描器与 Reset。无新增规则或箱子逻辑。

## 2. B-2 — SHADOW PLAY（影子）

> 签名转折保留：**折痕只有一道。先让它送自己过去，留下 CONNECT 回程，再把它交给光。**

### 2.1 世界布局（俯视）

```text
 H：8×4×8，(0,0,0)                 B：8×4×8，(14,0,0)
 北 H_f1，低折痕，主光正射它        西 B_f1，高折痕，朝 H
 西 H_01，低红框             窗 ⇄ 窗（B 西窗在 B_f1 南侧）
 南 H_02，高 Fixed                  Floor Sensor_B → T_02
 顶部采光孔；出生朝北               北 B_01，低 Fixed，↔H_02

 外墙间距 5.5 m

 T：8×4×8，(0,0,-14)               X：8×4×8，(14,0,-14)
 南 T_f1，高折痕，背对 H            西 X_01 Fixed
 西 T_01，低红框                    中央 EXIT
 东 T_02，低 Fixed、受 Sensor_B 控制 ───── X_01

 初始唯一折痕 H_f1↔T_f1；H_01 / T_01 未连
```

### 2.2 房间、窗与装置

| 房间 | 尺寸 / 原点 | 窗（面 / offset / elevation / 宽×高） | 用途 |
|---|---|---|---|
| H 采光厅（出生） | 8×4×8 / (0,0,0) | East / −0.5 / 0.6 / 4×2.8 | 看 B_f1 与感光板；同一低折痕先作人路、后作光路 |
| T 回程工位 | 8×4×8 / (0,0,−14) | 无 | 初始折痕的隐藏另一端；回程红框与受控出口 |
| B 感光房 | 8×4×8 / (14,0,0) | West / −2.25 / 0.15 / 1.6×1.8 | Sensor_B 与固定返回 H；窗只看 H / 天空 |
| X 出口 | 8×4×8 / (14,0,−14) | 无 | Goal 底面中心 (0,0,0)，尺寸 2×1×2 |

H 的唯一采光口 Sky_H：Ceiling，offset=−1.5125、offsetZ=2.6125、size=1.2。各房均不可旋转，B / T / X 无采光口。

Sensor_B：B 的 Floor，局部中心 **(−2.775,0,−1.35)**，直径 0.8；powers=`[Socket_T_02]`。没有 Sensor_A、压板或箱子。

### 2.3 Socket 表

| Socket | 面 / 位置 | kind | 类别 / 门槛 | 几何可出发 | 初始伙伴 | 发现 |
|---|---|---|---|---|---|---|
| H_f1 | North 0 | Fold | LowWall / 0 | 是 | T_f1 | 出生 |
| H_01 | West 0 | Reconfigurable | LowWall / 0 | 是 | 无 | 出生 |
| H_02 | South 0，elevation 1.6 | Fixed | HighWall / 1.6 | 否 | B_01 | 出生 |
| T_f1 | South 0，elevation 1.6 | Fold | HighWall / 1.6 | 否 | H_f1 | **只在进入 T 后** |
| T_01 | West 0 | Reconfigurable | LowWall / 0 | 是 | 无 | **只在进入 T 后** |
| T_02 | East 0 | Fixed | LowWall / 0 | 是，需供电 | X_01 | 进入 T；B 的窗也能看见，但无法 CONNECT |
| B_f1 | West 0，elevation 1.6 | Fold | HighWall / 1.6 | 否 | 无 | H 隔窗看见 |
| B_01 | North，offset 2.5 | Fixed | LowWall / 0 | 是 | H_02 | 进入 B；H 有非必要的条件视线 |
| X_01 | West 0 | Fixed | LowWall / 0 | 是 | T_02 | H 可看见；不可改连，不能跳过 T_02 的断电 |

### 2.4 视线表与见证点

`visible` = CLAIM（站立眼高 1.65、膜全密封）已找到；`—` = GUARD（含跳跃 / 高处 / 开膜）仍找不到；`条件` = AMBIGUOUS；`·` = 所在房间自动发现。

| 所在房间 \ 目标 | H_f1 | H_01 | H_02 | T_f1 | T_01 | T_02 | B_f1 | B_01 | X_01 |
|---|---|---|---|---|---|---|---|---|---|
| H | · | · | · | — | — | — | **visible** | 条件 | visible |
| T | — | — | — | · | · | · | — | — | — |
| B | visible | visible | 条件 | — | — | visible | · | · | — |
| X（终点） | 条件 | — | — | — | — | — | — | — | · |

**解法唯一依赖的远端发现 H→B_f1 为 visible**：眼位 (−3.64,1.65,−3.64)，方向约 (0.98,0.01,0.20)，76% 测试射线通过。T_f1 与 T_01 在 H / B / X 都 hidden，初始折痕才是真正的发现桥。T 的窗数为 0。

感光板不是 Socket，注视发现器不为它生成 `visible` 分类；另用 `physical_model.LevelModel.ray_hits` 实测观察线：H 眼位 **(3.2,1.65,−2.3)** → Sensor_B 世界点 **(11.225,0.008,−1.35)**，单位方向 (0.97318,−0.19912,0.11521)。返回 solid=false、membrane=false、glass=true，穿两层窗，无墙 / 膜遮挡。玩家能先看到纸花，再把光送过去。

三条条件视线均不支撑主解：H→B_01 是 Fixed；B→H_02 在出生时就已发现；X→H_f1 在通关终点且早已发现。`solve.py` 的 warnings 列出前两条；独立 `physical_model.py` 还列出终点那条。把三条全部强制按可见重跑，得到 **15 状态 / 最短 6 / 唯一 / 死状态 3 / 同一个致命入口**，不改变解法或陷阱。状态数减少来自更早发现 B_01，合并了原先不同发现集合的状态。

### 2.5 姿态 × 光路表

本关没有可旋转房，所有房间恒为 pose 0。下表穷举三块 Fold 板的全部成对配置，保留两条固定连接；H_01↔T_01 是否已连对光集合没有影响。

| H / T / B / X 姿态 | 唯一活动折痕 | lit sensors | T_02 |
|---|---|---|---|
| (0,0,0,0) | H_f1↔T_f1（初始人路） | ∅ | 断电 |
| (0,0,0,0) | **H_f1↔B_f1（光路）** | **{Sensor_B}** | 通电 |
| (0,0,0,0) | T_f1↔B_f1 | ∅；H_f1 已密封 | 断电 |

命中 Sensor_B 的轨迹（世界坐标）：

```text
(-1.5125, 4.125, 2.6125) → (0, 1.1, 4.125) [H_f1]
(9.87541, 2.69918, -0.00041) → (11.221, 0.008, -1.346) [Sensor_B]
door hops = 1
```

命中点在板平面上距圆心约 5.7 mm。对 baseline 全部 22 状态逐束追踪，成功过门的光束来源只有 **Socket_H_f1**，CONNECT 门的光束 hop 数为 **0**。两扇红框都接不到光，CONNECT 无法代替这道折痕。

### 2.6 初始状态

出生世界 (0,0,−1.5)，朝北。`maxActiveFolds=1`。H_f1↔T_f1 是唯一初始折痕；B_01↔H_02、T_02↔X_01 是固定连接。T_02 authored powered=false，Sensor_B 不亮。H_01 / T_01 未连，B_f1 密封。H 自动发现本地三门，并由窗口发现 B_f1 / X_01；**T_f1 / T_01 没被发现**。提示仅 `RedDoorSpotted → Connect`。

### 2.7 主解（唯一最短，6 个抽象动作）

1. H：看东窗，发现 B_f1；向下能看见 Sensor_B。光现在穿 H_f1 去别处，B 的纸花不亮。先走**已有** H_f1→T_f1。
2. T：从 1.6 m 高门落下，发现 T 的三门。T_f1 已够不到，T_02 断电；只有低红框 T_01 能造回程。CONNECT **T_01→H_01**。
3. 走 T_01→H_01 回 H；离开到达门至少 1 m，再看北墙 H_f1。
4. FOLD **H_f1→B_f1**，替换 H_f1↔T_f1。Sensor_B 亮，T_02 通电；人路已改由 CONNECT 承担。这是本关的 aha。
5. 走已经留下的 **H_01→T_01**；不再动折痕。
6. 走 T_02→X_01，再走上中央 EXIT。

唯一最短解严格按“初始折痕先载人 → CONNECT 留路 → 返回 → 折痕载光 → CONNECT 再载人”的顺序。`--forbid fold` 只禁止新折叠动作，仍允许走初始折痕；即便如此仍不可解。

### 2.8 替代解与可恢复错误

| 情况 | 后果 / 后续 |
|---|---|
| 去过 T 后，回 H 又把折痕改回 T_f1 | 光灭，但 T_f1 / T_01 已发现；回 H 再折给 B 即可，没烧掉发现桥 |
| 在 T 里先折 T_f1↔B_f1，尚未 CONNECT | H_f1 关上；仍能在当前 T 用 T_01→H_01 建回程，再回 H 改光路，不致命 |
| 正确供光后，人也走 H_f1→B_f1 | B_f1 是高门，走不回来；走固定 B_01→H_02 落回 H，再走红框回 T。比主解多两次穿越，无需 Reset |
| 供光后在 B 里把 B_f1 改连 T_f1 | 光灭；B 仍有固定返回。回 H 折 H_f1↔B_f1，继续 |
| 到 T 前没发现 B_f1 | 不致命；T 能建回程，回 H 后看窗即可 |

### 2.9 全部致命错误与 Reset

| 何时 / 动作 | 死局的原因 | 可见反馈 | 恢复 |
|---|---|---|---|
| **首次进入 T 前，在 H 执行 `fold H_f1 B_f1`** | 唯一初始折痕 H_f1↔T_f1 消失；T_f1 与 T_01 都尚未发现，也没有任何窗口能补发现。T_02 即使通电，玩家仍到不了 T | 原折痕伙伴消失；B 的纸花反而亮了。扫描器没有 T 的回程端；“供上电”与“留下人路”是两件事 | **Reset Puzzle**：恢复 H_f1↔T_f1、发现集合、空红框连接与 Sensor_B 未亮状态。最早损失 1 动作 |

这是唯一 fatal family，也是唯一 frontier row：step 1，Room_H，`fold H_f1 B_f1`，1 次 live→dead 转移（state 0→2）。没有 CONNECT 致命入口。

三个死状态只是同一错误之后的位置 / 发现集合不同：state 2 在 H；state 5 经光路到 B；state 8 经 B_01 固定路回 H。三者都没有发现 T_f1 / T_01。走去 B 再回来也救不了这条发现桥。上述表格覆盖完整死亡前沿，不把禁用实验的“开局已经不可解”算成新增错误。

### 2.10 不靠文字的教学与所需系统

| 要理解的事 | 空间与反馈 |
|---|---|
| 一道折痕要在两种用途之间分配 | H_f1 已亮，B_f1 未折；一束主光正对 H_f1，窗外只有一个暗感光板 |
| 先留下回程 | 到 T 后，高处橙框回不去；旁边低红框可建路；受控门断电 |
| 有电不等于人能到 | 过早给光时纸花亮，但工位和出口仍到不了；Reset 恢复已有伙伴 |
| 人可以误走光路，错误不必再加一类死局 | B 有明显的低 Navy 返回门，固定送回 H 的高处 |

所需系统均已存在：单道 FOLD 与替换、进入房间发现、隔窗发现、CONNECT、固定单向返回、高门、光穿 Fold、跨房间 Sensor 供电、Reset。无反相供电、门互斥逻辑或箱子推行模型。

## 3. 精确复现命令与输出

从仓库根目录执行。当前 shell 的 Homebrew `python3` 无 numpy；以下固定使用已安装 numpy 2.3.5 的解释器，不安装依赖，也不运行 Unity。

```bash
export PATH="/opt/miniconda3/bin:$PATH"
export PYTHONDONTWRITEBYTECODE=1
python3 Tools/LevelSolver/check_level_json.py Documentation/GDD/c3/Level_C3_B1_LightRoute.json Documentation/GDD/c3/Level_C3_B2_ShadowPlay.json
python3 Tools/LevelSolver/solve.py Documentation/GDD/c3/Level_C3_B1_LightRoute.json --forbid connect --forbid rotate
python3 Tools/LevelSolver/solve.py Documentation/GDD/c3/Level_C3_B2_ShadowPlay.json --forbid fold --forbid connect
python3 Tools/LevelSolver/physical_model.py Documentation/GDD/c3/Level_C3_B1_LightRoute.json
python3 Tools/LevelSolver/physical_model.py Documentation/GDD/c3/Level_C3_B2_ShadowPlay.json
```

每个 `--forbid` 是独立实验。两条 solve 命令的退出码均为 **3**，表示 baseline 可解、指定禁用实验不可解，属于预期证明结果，不是求解中断。没有使用 cap 或截断最短解列表。不要对本关使用旧 `physical_model.py --solve`：它的图求解入口不包含第 3 章的供电 / FOLD 规则；该脚本这里只负责门类别与视线。

### 3.1 B-1 实际输出

```text
start=Room_D goal=Room_X states=16
solvable=True shortest=5 shortest-solutions=2
  #1: traverse D_01->S_01 | rotate S X+ | connect S_02 D_02 | traverse S_02->D_02 | traverse D_03->X_01
  #2: traverse D_01->S_01 | connect S_02 D_02 | rotate S X+ | traverse S_02->D_02 | traverse D_03->X_01
dead-states=0
--forbid connect:
start=Room_D goal=Room_X states=7
solvable=False shortest=None shortest-solutions=0
dead-states=7
--forbid rotate:
start=Room_D goal=Room_X states=5
solvable=False shortest=None shortest-solutions=0
dead-states=5
```

三次分析的 death frontier 都为空：baseline 无死状态；禁用实验则初始状态就不可解，没有 live→dead 的边。

### 3.2 B-2 实际输出

```text
start=Room_H goal=Room_X states=22
solvable=True shortest=6 shortest-solutions=1
  #1: traverse H_f1->T_f1 | connect T_01 H_01 | traverse T_01->H_01 | fold H_f1 B_f1 | traverse H_01->T_01 | traverse T_02->X_01
    step 4: fold occupancy ignored: manual review
dead-states=3
  death frontier: step 1 in Room_H: fold H_f1 B_f1 (1 transitions; state 0->2)
  model note: AMBIGUOUS gaze Room_H->Socket_B_01 at poses (0, 0, 0, 0): treated as hidden
  model note: AMBIGUOUS gaze Room_B->Socket_H_02 at poses (0, 0, 0, 0): treated as hidden
--forbid fold:
start=Room_H goal=Room_X states=4
solvable=False shortest=None shortest-solutions=0
dead-states=4
  model note: AMBIGUOUS gaze Room_H->Socket_B_01 at poses (0, 0, 0, 0): treated as hidden
  model note: AMBIGUOUS gaze Room_B->Socket_H_02 at poses (0, 0, 0, 0): treated as hidden
--forbid connect:
start=Room_H goal=Room_X states=6
solvable=False shortest=None shortest-solutions=0
dead-states=6
  model note: AMBIGUOUS gaze Room_H->Socket_B_01 at poses (0, 0, 0, 0): treated as hidden
  model note: AMBIGUOUS gaze Room_B->Socket_H_02 at poses (0, 0, 0, 0): treated as hidden
```

两个禁用实验都无 live→dead frontier。它们分别证明：初始折痕只够载人、不重折就不能供光；不建 CONNECT 时，即使某些状态已点亮感光板也不能完成。

### 3.3 光集合、必要性与条件视线的附加穷举

下面直接调用 `solve.py` 的 Level / 状态 / 动作与同一 `beam_model.py`，不修改任何求解器文件。几何投影只供旧 checker 检查它支持的字段；求解和光路始终读取原 JSON。

```bash
python3 -u - <<'PY'
import copy, sys
sys.path.insert(0, 'Tools/LevelSolver')
from solve import Level, analyze, parse_forbid, pair
from solver_analysis import explore
from beam_model import BeamWorld, trace
from pose24 import turn
from check_level_json import check
for code, specs in [('B1_LightRoute', ['connect', 'rotate']),
                    ('B2_ShadowPlay', ['fold', 'connect'])]:
    l = Level('Documentation/GDD/c3/Level_C3_' + code + '.json')
    s = l.initial()
    legacy = copy.deepcopy(l.raw)
    for r in legacy['rooms']:
        for d in r['doors']:
            if d['kind'] == 'Fold': d['kind'] = 'Fixed'
    check(legacy)
    print(code + ': legacy geometry projection PASS')
    for spec in ['baseline'] + specs:
        pred = (lambda m: False) if spec == 'baseline' else parse_forbid(spec, l)
        class Filter:
            goal = l.goal
            initial = l.initial
            def moves(self, s):
                return ((m, t) for m, t in l.moves(s) if not pred(m))
        _, states, _, _, _ = explore(Filter())
        print(spec, 'states', len(states), 'lit-states', sum(
            bool(l.beams.lit(t.poses, l.edges(t), t.cuts, t.boxes)) for t in states))
        if code.startswith('B2') and spec == 'baseline':
            hops = set()
            class Observed(BeamWorld):
                def pass_door(self, sid, point, direction):
                    mapped = super().pass_door(sid, point, direction)
                    if mapped is not None: hops.add(sid)
                    return mapped
            for t in states:
                boxes, doors, sensors, aps = l.beams.geometry(t.poses)
                world = Observed(boxes, doors, l.partners(t), sensors)
                for o in aps: trace(o, l.beams.sun, world)
            assert not any(l.kind[sid] == 'reconfigurable' for sid in hops)
            print('beam hop sources', sorted(hops), 'CONNECT beam hops=0')
    if code.startswith('B1'):
        pose = 0
        i = l.room_index['Room_S']
        for q in range(4):
            ps = list(s.poses); ps[i] = pose
            print('q', q, 'pose', pose, 'unlinked', sorted(l.beams.lit(
                tuple(ps), l.edges(s), s.cuts, s.boxes)), 'linked', sorted(l.beams.lit(
                tuple(ps), l.edges(s) | {pair('Socket_S_02', 'Socket_D_02')}, s.cuts, s.boxes)))
            pose = turn(pose, 'X', 1)
    else:
        for a, b in [('H_f1', 'T_f1'), ('H_f1', 'B_f1'), ('T_f1', 'B_f1')]:
            t = s._replace(folds=(pair('Socket_' + a, 'Socket_' + b),))
            print('fold', a, b, 'lit', sorted(l.beams.lit(t.poses, l.edges(t), t.cuts, t.boxes)))
        print('dead-state ids/rooms', [(r['id'], r['room']) for r in analyze(l)['dead_states']])
        original = l.visible
        extra = {'Room_H': {'Socket_B_01'}, 'Room_B': {'Socket_H_02'},
                 'Room_X': {'Socket_H_f1'}}
        l.visible = lambda rid, poses: original(rid, poses) | extra.get(rid, set())
        r = analyze(l)
        print('AMBIGUOUS-as-visible:', r['states'], r['shortest_length'],
              r['shortest_solution_count'], r['dead_state_count'],
              [(f['room'], f['move'], f['transitions']) for f in r['death_frontier']])
PY
```

实际输出：

```text
B1_LightRoute: legacy geometry projection PASS
baseline states 16 lit-states 3
connect states 7 lit-states 0
rotate states 5 lit-states 0
q 0 pose 0 unlinked [] linked []
q 1 pose 1 unlinked [] linked ['Sensor_D']
q 2 pose 4 unlinked [] linked []
q 3 pose 11 unlinked [] linked []
B2_ShadowPlay: legacy geometry projection PASS
baseline states 22 lit-states 10
beam hop sources ['Socket_H_f1'] CONNECT beam hops=0
fold states 4 lit-states 0
connect states 6 lit-states 3
fold H_f1 T_f1 lit []
fold H_f1 B_f1 lit ['Sensor_B']
fold T_f1 B_f1 lit []
dead-state ids/rooms [(2, 'Room_H'), (5, 'Room_B'), (8, 'Room_H')]
AMBIGUOUS-as-visible: 15 6 1 3 [('Room_H', 'fold H_f1 B_f1', 1)]
```

B-1 不只是“禁 connect 后走不到终点”：禁 connect 的 **全部 7 状态中感光板亮的状态为 0**；禁 rotate 的全部 5 状态同样为 0。

感光板观察线的复现：

```bash
python3 - <<'PY'
import sys, numpy as np
sys.path.insert(0, 'Tools/LevelSolver')
from physical_model import LevelModel
m = LevelModel('Documentation/GDD/c3/Level_C3_B2_ShadowPlay.json')
e = np.array([3.2, 1.65, -2.3]); t = np.array([11.225, .008, -1.35])
v = t - e; distance = np.linalg.norm(v)
result = [bool(a[0]) for a in m.ray_hits(e[None, :], (v/distance)[None, :],
                                      np.array([distance-.02]))]
assert result == [False, False, True]
print('Sensor_B solid/membrane/glass =', result)
PY
```

```text
Sensor_B solid/membrane/glass = [False, False, True]
```

## 4. 校验边界、人工复核与 lead 验收

### 4.1 JSON 与 Validate

原始 `check_level_json.py` 输出：

```text
OK   Documentation/GDD/c3/Level_C3_B1_LightRoute.json  (spawn room Room_D)
     warning: rotate is enabled (wing B levels should set rotate=false).
FAIL Documentation/GDD/c3/Level_C3_B2_ShadowPlay.json: Door 'Socket_H_f1' has unknown kind.
```

这是旧 **C1B** checker 的范围限制：它只认 Fixed / Reconfigurable，把任何 rotate=true 当作第 1 章 B 翼警告。没有修改 checker、没有删真实 JSON 的 Fold。§3.3 的内存副本仅把 Fold 临时投影为 Fixed，继续检查相同门位、窗重叠、房间外壳不重叠、出生点、Goal、连接端点与提示，两关均 PASS；这不代替第 3 章校验。

另逐项对照 `LevelLayout.cs`，并以临时内存断言复核新字段：

| 检查 | 结果 |
|---|---|
| aperture id 唯一；size 在 [0.6,2.2]；面内可容纳；不重叠门 / 窗 / 同面 aperture | 两关通过；S 四孔、H 一孔；采光孔所在面都没有窗 |
| Sensor 在内表面（本稿均 y=0 Floor）、0.8 m 圆盘完整落在面内、不重叠同面门 / 孔 | 两关通过；所有门在墙或 S 顶板，Sensor 在 D / B 地板 |
| powers 指向存在且非 Fold / Cut 的门，感光板 / 孔 / 装置 id 不重复 | Sensor_D→D_03，Sensor_B→T_02；均通过 |
| Fold 尺寸 2.2、powered=true、Both、maxObjectSize=0；只连 Fold；初始计数≤maxActiveFolds | B-2 三块板，一道初始折痕，上限 1，全部满足默认值 |
| 旋转房立方体、封顶、X⊥重力、margin 合法、无普通窗、初始姿态合法 | S 8 m 立方体，X，0.4，q=0；通过 |
| 其余门的框 / 窗 / 高门边界，Fixed 回程，Goal 非旋转且在室内 | 旧几何检查通过；所有 1.6 m 高门顶≤3.95 m；Goal 在 X 中央 |

可预期原 JSON 满足当前 C# Validate；**未运行 C# / JsonUtility，不能声称已经通过 Unity Validate**。

### 4.2 求解器未覆盖处与本稿的检查办法

| 模型限制 | 本稿已作的检查 | lead 在 Unity 需确认 |
|---|---|---|
| ROTATE 不检查安全带 / 胶囊扫掠 | B-1 先走到 S 中央 (0,0,0) 再转。眼高 1.65 距 X 轴 2.35 < 安全半径 3.6；无凸入室内的 Block / Tray，立方体各轴向姿态包络一致 | 中央 X+ 不被拒绝，玩家不跟壳转；四种姿态均可恢复 |
| 不模拟孔边行走 / 掉落 | B-1 四孔收为 0.6，小于 SO_Player_Default.radius=0.35 的直径；主路也不经过这些孔。B-2 孔仅在 4 m 高顶板 | S 地面孔不使胶囊漏出；孔边陷脚可退出；0.3 m 光柱显示不被错误裁掉 |
| 高门到达后的落地与跳跃不模拟 | T_f1、B_f1、H_02 都是 1.6 m 高门，空地落下；没有台阶或箱子，跳高 1.1 到不了。B-1 S_02 的 q=1 门槛 0.15，D_02 为 0.6 | 高门确实只进不出；落地无卡框，D_02 的低台可跳入 |
| Fold 忽略占用 | 主解第 4 步从西墙 H_01 返回后，在 H 中央确认北墙 H_f1；旧伙伴 T_f1 在另一个房间。无箱子，占用范围已避开。最早错误也在远离北墙的出生点发动 | 主解 Fold 成功；若贴门导致拒绝，走开后重试，不能错误消耗旧折痕 |
| 光只算稳定快照，不算旋转中保持 / 门黑帧 / 临时舱口膜 | 正解在旋转提交后再连接；载光段是低墙门，无需依赖舱口瞬态。两关正解穿门都与世界 −Y 重力兼容，求解器无 gravity-first 警告 | 旋转提交重算；玩家穿载光门时 Sensor 不灭；门供电不反馈振荡 |
| Goal 只按到房间，不按精确触发区 | X 无台阶、无隔断、无落坑；入口到中央 Goal 的地面连通 | 真正踩上 Goal 后完成，Reset 恢复 pose / 连接 / Fold 顺序 / 发现与光状态 |
| gaze 为离散采样；Sensor 无发现分类 | 关键 Fold 板为 CLAIM visible；Sensor 另用实射线检查；三条非必要条件视线按全可见再穷举，主解 / frontier 不变 | 从列出的站立见证点确能看见；T_f1 / T_01 不提前发现 |

不扩展求解器，不增加运行时系统。光照、门框、Sensor 的 float32 接触与实际手感仍以 lead 的 Unity 生成 / PlayMode 为准。

### 4.3 交给 lead 的具体检查与开放问题

1. 用原 JSON 运行 `LevelLayout.Validate` 并生成场景，确认没有字段默认值或序列化差异；本稿 JSON 不含求解器字段。
2. 分别走两关列出的全部最短解。B-1 必须是 1 rotate / 1 connect / 3 traverse；B-2 必须先初始 Fold 穿越，再 1 connect / 1 fold / 共 4 traverse。
3. B-1 四姿态各做一次断开 / 接通试验，匹配 §1.4；B-2 三种 Fold 配对匹配 §2.5。玩家站入光柱时不得熄灯。
4. B-2 开局先 `fold H_f1 B_f1`，检查 Sensor 虽亮却到不了 T；进入 B 再走固定回 H 仍不能发现 T_f1 / T_01；Reset 恢复。主解与误走 B 的恢复路线都无需额外 Reset。
5. 核对 §2.4 关键见证点，尤其低窗能看见地面纸花。窗口只露 H / B / X 外墙或天空，不加外部景观揭示。
6. **时长与读图仍待试玩**：最短操作本身很短，设计目标包含识别光停在膜上、理解单道 Fold 与回程规划。B-1 是否作为本翼引入接受 1.5–3 分钟、B-2 的发现桥是否能被玩家归因，需要 lead 计时；若明显过短或死局原因读不出来，应调决策与反馈，不能以拉长步行凑时间。

| 最终数字 | B-1 | B-2 |
|---|---:|---:|
| 可达状态 | 16 | 22 |
| 最短长度 / 最短序列数 | 5 / 2 | 6 / 1 |
| 死状态 / 致命动作族 / frontier rows | 0 / 0 / 0 | 3 / 1 / 1 |
| forbid 证明 | connect：不可解；rotate：不可解 | fold：不可解；connect：不可解 |
| 关键外部发现 | 无；均本地进入发现 | H→B_f1：visible，非 AMBIGUOUS |
