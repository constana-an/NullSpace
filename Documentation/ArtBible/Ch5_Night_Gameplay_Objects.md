# 第 5 章「致牛顿」夜线玩法对象参考表（美术线用）

> 由 `Tools/LevelSolver/c5_night/dump_art_sheet.py` 从 `c5-night-p3`（commit `2d70fa4`）的 `Assets/_Project/Data/Levels/Level_C5_Monument.json` 自动生成。在 P3 各区几何合并完成前，本表中的数值与对象清单可能继续调整。

## 坐标与规则约定

- **世界坐标换算**：房间 `position` 为**地板顶面中心**（Room 局部 `(0, 0, 0)`）；非旋转/初始倍率房间满足 `world = room.position + local`。房间尺寸 `size = (x 宽, y 高, z 深)`，North=+Z、South=-Z、East=+X、West=-X、Up=+Y。
- **可旋转房间**（仅 `Room_W3`：`allowedAxes: ["X"]`，`initialQuarterTurns: 0`）：表中给出 **pose 0 局部坐标** 与对应的 **pose 0 世界坐标**，并明确标注。
- **JSON 内自带世界坐标的字段**：`figures`（`eye`、`lookAt`、`from`、`to`）与 `shadowSurfaces`（`y`、`area`）在关卡 JSON 中本身即为世界坐标。
- **契约与设计参考**：`Documentation/Architecture/Ch5_Night_Amendment.md` §7；`Documentation/GDD/c5/Level_C5_Night_v0.1.md` §3、§6。

## 全局（Global）

### 光源、时间切换与夜结局

| 项 | JSON 字段 | 值 / 位置（世界坐标） | 美术说明 |
|---|---|---|---|
| 白天太阳方向 | `sun.direction` | `(-0.05, -1, 0.18)` | 昼光源（未归一化；运行时归一化） |
| 夜间月亮方向 | `sun.night.direction` | `(-0.456959104, -0.4069635784, 0.790929215)` | 单位向量；南偏东约 30°、仰角约 24°，光向北偏西下行；H1 等房间夜版烘焙与月光柱对齐此方向 |
| 时间切换房 / 入夜门 | `timeSwitch` | 房间 `Room_H1`；入夜门 `Socket_H1_D`（`Room_H1` x [9.9, 12.1], y [0, 2.2], z = -16 (South)） | 仅穿门落地在 `Room_H1` 时切换：从 `nightDoors` 进入且满足锁存条件 → 夜；从 H1 其他门进入 → 昼 |
| 入夜前置锁存 | `timeSwitch.requires.latched` | `Sensor_W4`、`Plate_E5`、`D3_Sensor` | 规则 C：三道锁源头全部锁存（`latch: true`）后，经 `Socket_H1_D` 回 H1 才入夜；此前一律为昼 |
| 夜结局终点 | `nightGoal` | **待定（P3 进行中，当前 JSON 未写入）** | 预计位于 N5 球心下方星盘台（`Level_C5_Night_v0.1.md` §3.6） |
| 首次入夜提示 | `hints` | `on=NightFall` → `show=Night` | 首次切换至夜时弹出 `UiText` 提示 |

### 影子面与光规则面总览（`shadowSurfaces`）

> 规则（契约 §2.3、§4.2）：`time = "day"` 仅昼存在，夜里完全消失（无碰撞、不渲染）；`time = "night"` 仅夜存在；`time = "both"`（缺省）昼夜均有，但夜里当对应镜子接不到月光时，**整片转为雾面**（无碰撞、淡冷雾、不画网格）。当前 JSON 共 6 片，均为缺省 `both`（尚无 `day` 专用面或 `night` 专用面）。

| ID | 所属区 | 房间 | `time` | 规则 | 镜子 | 世界坐标（`y` 与 `area`） | 房间局部（相对地板中心） | 夜间说明 |
|---|---|---|---|---|---|---|---|---|
| `S_HW` | H | `Room_H1` | `both（缺省）` | Shadow | `M_H` | y = 0, x [-11, -5], z [-4, 4] | y = 9, x [-11, -5], z [-4, 4] | 有月光时按规则切面；无光整片为雾 |
| `S_HN` | H | `Room_H1` | `both（缺省）` | Shadow | `M_H` | y = 0, x [-4, 4], z [5, 11] | y = 9, x [-4, 4], z [5, 11] | 有月光时按规则切面；无光整片为雾 |
| `S_HE` | H | `Room_H1` | `both（缺省）` | Shadow | `M_H` | y = 0, x [5, 11], z [-4, 4] | y = 9, x [5, 11], z [-4, 4] | 有月光时按规则切面；无光整片为雾 |
| `S_D` | D | `Room_D2` | `both（缺省）` | Light | `M_D` | y = -16, x [-15, 15], z [-7, 7] | y = 4, x [-15, 15], z [-7, 7] | `M_D` 在 `[130°, 230°]` 全角背光/平光，夜里恒为全雾面 |
| `S_NL` | N | `Room_N5` | `both（缺省）` | Light | `M_N` | y = 0, x [-9, 9], z [87, 92] | y = 12, x [-9, 9], z [-13, -8] | 有月光时按规则切面；无光整片为雾 |
| `S_NN` | N | `Room_N5` | `both（缺省）` | Shadow | `M_N` | y = 4, x [-20, 20], z [108, 114] | y = 16, x [-20, 20], z [8, 14] | 有月光时按规则切面；无光整片为雾 |

## S 区（入口庭院 / 阶梯）

- **夜线数据状态**：**待定（P3 进行中）**
- **包含房间**：`Room_S1`, `Room_S2`, `Room_S3`, `Room_S4`
  - `Room_S1`：position `(0, -6, -84)`，size `(14, 16, 28)`，固定房
  - `Room_S2`：position `(0, -6, -62)`，size `(12, 6, 12)`，固定房
  - `Room_S3`：position `(0, -6, -42)`，size `(4, 9, 24)`，固定房
  - `Room_S4`：position `(0, 0, -23)`，size `(9, 7, 10)`，固定房

> 本区夜线专属几何与机关：**待定（P3 进行中）**（仍在对应分区分支制作，合入后重跑脚本自动填入）。

## H 区（穹顶大厅）

- **夜线数据状态**：**待定（P3 进行中）**
- **包含房间**：`Room_H1`
  - `Room_H1`：position `(0, -9, 0)`，size `(32, 26, 32)`，固定房

> 本区夜线专属几何与机关：**待定（P3 进行中）**（仍在对应分区分支制作，合入后重跑脚本自动填入）。

### 影子面 / 光规则面（本区）

| ID | 房间 | `time` | 规则 | 镜子 | 世界坐标（`y` 与 `area`） | 局部坐标 | 说明 |
|---|---|---|---|---|---|---|---|
| `S_HW` | `Room_H1` | `both（缺省）` | Shadow | `M_H` | y = 0, x [-11, -5], z [-4, 4] | y = 9, x [-11, -5], z [-4, 4] | 无月光时整片为雾 |
| `S_HN` | `Room_H1` | `both（缺省）` | Shadow | `M_H` | y = 0, x [-4, 4], z [5, 11] | y = 9, x [-4, 4], z [5, 11] | 无月光时整片为雾 |
| `S_HE` | `Room_H1` | `both（缺省）` | Shadow | `M_H` | y = 0, x [5, 11], z [-4, 4] | y = 9, x [5, 11], z [-4, 4] | 无月光时整片为雾 |

### H1 昼夜切换门（`timeSwitch`）

- 入夜门：`Socket_H1_D`（South 墙 `offset = 11, elevation = 9`，世界门洞 x [9.9, 12.1], y [0, 2.2], z = -16 (South)），需先锁存 `Sensor_W4`、`Plate_E5`、`D3_Sensor`。
- 切回白天：`Socket_H1_S` / `Socket_H1_W` / `Socket_H1_E` / `Socket_H1_N` 任意一扇进 H1 即切回 Day。

## W 区（图书馆）

- **夜线数据状态**：已实现（已写入 JSON）
- **包含房间**：`Room_W1`, `Room_W2`, `Room_W3`, `Room_W4`
  - `Room_W1`：position `(-28, 0, 0)`，size `(20, 7, 9)`，固定房
  - `Room_W2`：position `(-80, 0, 0)`，size `(80, 16, 30)`，固定房
  - `Room_W3`：position `(-126, 12, 0)`，size `(8, 8, 8)`，可旋转轴 X，初始 pose 0（下表局部/世界按 pose 0）
  - `Room_W4`：position `(-126, 12, -9)`，size `(6, 4, 6)`，固定房

### 夜星（`nightStars`）

| ID | 判定方式 | 房间 / 机关 | 局部坐标 | 世界坐标 / 世界触发盒 |
|---|---|---|---|---|
| `Star_W` | 感光板边沿（`sensor=Moon_W3`, `when=lit`） | `Room_W3` | West 面，center (-4, 7.04, -3.3)（直径 0.8 m）（pose 0） | center (-130, 19.04, -3.3)（直径 0.8 m）（pose 0） |

### 固定物（夜线新增 / 锁存源 / 关键词匹配）与孔洞（`apertures`）

| ID | 类型 / 类别 | 房间 | 局部坐标（含姿态说明） | 世界坐标 | 补充属性 |
|---|---|---|---|---|---|
| `Moon_W3` | Sensor / 夜星传感器（夜线新增） | `Room_W3` | West 面，center (-4, 7.04, -3.3)（直径 0.8 m）（pose 0） | center (-130, 19.04, -3.3)（直径 0.8 m）（pose 0） | 点亮 `Star_W`（`when: lit`） |
| `Sensor_W4` | Sensor / 昼锁存源（`latch: true`） | `Room_W4` | South 面，center (-0.4, 0.6, -3)（直径 0.8 m） | center (-126.4, 12.6, -12)（直径 0.8 m） | powers: `Socket_N1_N`, `Socket_W4_E`；`latch: true` |
| `Sky_W3` | Aperture / 昼已有天窗/孔（夜线复用） | `Room_W3` | North 墙中心，offset=0.3, elevation=3.2, size=1.2；center `(0.3, 3.2, 4.125)`（pose 0） | center `(-125.7, 15.2, 4.125)`（pose 0） | pose 4（翻转 180°）时进月光照射 `Moon_W3` |

## E 区（金字塔庭院）

- **夜线数据状态**：已实现（已写入 JSON）
- **包含房间**：`Room_E1`, `Room_E2`, `Room_E3`, `Room_E4`, `Room_E5`
  - `Room_E1`：position `(28, 0, 0)`，size `(20, 7, 9)`，固定房
  - `Room_E2`：position `(56, 0, 0)`，size `(8, 6, 8)`，可缩放（当前按初始倍率 One）
  - `Room_E3`：position `(56, 0, 24)`，size `(8, 6, 8)`，可缩放（当前按初始倍率 One）
  - `Room_E4`：position `(56, 0, -24)`，size `(8, 6, 8)`，可缩放（当前按初始倍率 One）
  - `Room_E5`：position `(80, 0, -24)`，size `(10, 6, 10)`，固定房

### 夜星（`nightStars`）

| ID | 判定方式 | 房间 / 机关 | 局部坐标 | 世界坐标 / 世界触发盒 |
|---|---|---|---|---|
| `Star_E` | 感光板边沿（`sensor=Sensor_E1_Moon`, `when=dark`） | `Room_E1` | Floor 面，center (9.23, 0, -2.05)（直径 0.8 m） | center (37.23, 0, -2.05)（直径 0.8 m） |

### 固定物（夜线新增 / 锁存源 / 关键词匹配）与孔洞（`apertures`）

| ID | 类型 / 类别 | 房间 | 局部坐标（含姿态说明） | 世界坐标 | 补充属性 |
|---|---|---|---|---|---|
| `Sensor_E1_Moon` | Sensor / 夜星传感器（夜线新增） | `Room_E1` | Floor 面，center (9.23, 0, -2.05)（直径 0.8 m） | center (37.23, 0, -2.05)（直径 0.8 m） | 点亮 `Star_E`（`when: dark`） |
| `E2_Ledge` | Block / 昼已有挑台（名称含 Ledge） | `Room_E2` | center (0, 0.95, 2.75), size (8, 1.9, 2.5)（×1） | center (56, 0.95, 2.75)；x [52, 60], y [0, 1.9], z [1.5, 4]（×1） | — |
| `E5_Tray` / `Plate_E5` | Tray / 昼锁存源（`latch: true`） | `Room_E5` | Floor 面，center (-4.1, 0, 0)（内框 1.6×1.6，框宽 0.1，深 0.02） | center (75.9, 0, -24)；压板 x [75.1, 76.7], y = 0, z [-24.8, -23.2] | plate `Plate_E5`；powers: `Socket_N2_N`；`latch: true` |
| `Moon_E1` | Aperture / 夜线新增月光孔 | `Room_E1` | East 墙中心，offset=-3.6, elevation=0.8, size=0.6；center `(10.125, 0.8, -3.6)` | center `(38.125, 0.8, -3.6)` | `occlusion: true`（按孔做遮挡查询，含缩放房实时包围盒）；夜里月光穿孔照 `Sensor_E1_Moon`；E4 放大至 ×2 时遮挡变暗触发 `Star_E` |

## D 区（地下墓室）

- **夜线数据状态**：已实现（已写入 JSON）
- **包含房间**：`Room_D1`, `Room_D2`, `Room_D3`
  - `Room_D1`：position `(11, -20, -24)`，size `(8, 23, 8)`，固定房
  - `Room_D2`：position `(0, -20, 0)`，size `(30, 9, 30)`，固定房
  - `Room_D3`：position `(0, -20, 22)`，size `(6, 4, 6)`，固定房

### 夜间对齐图形（`figures` 中 `"time": "night"`）

| ID | 形状 | 房间 | `eye`（世界） | `lookAt`（世界） | 桥板 / 门洞矩形（世界） | `requires` | 备注 |
|---|---|---|---|---|---|---|---|
| `F_D_N` | Bridge | `Room_D2` | `(-4.6, -14.35, -8.75)` | `(-4.6, -16, 0)` | x [-5, -4.2], y = -16, z [-7, 6.8]（Unity 桥板含悬伸（±0.3 m）：x [-5, -4.2], y [-16.25, -16], z [-7.3, 7.1]） | 无 | pit `Pit_D` |

### 夜星（`nightStars`）

| ID | 判定方式 | 房间 / 机关 | 局部坐标 | 世界坐标 / 世界触发盒 |
|---|---|---|---|---|
| `Star_D` | 触发区（`trigger`） | `Room_D3` | 底心 (0.4, 0, 2.3), size (1.2, 2, 1.4) | 底心 (0.4, -20, 24.3)；x [-0.2, 1], y [-20, -18], z [23.6, 25] |

### 影子面 / 光规则面（本区）

| ID | 房间 | `time` | 规则 | 镜子 | 世界坐标（`y` 与 `area`） | 局部坐标 | 说明 |
|---|---|---|---|---|---|---|---|
| `S_D` | `Room_D2` | `both（缺省）` | Light | `M_D` | y = -16, x [-15, 15], z [-7, 7] | y = 4, x [-15, 15], z [-7, 7] | 夜里恒为全雾面（`M_D` 无月光） |

### 固定物（夜线新增 / 锁存源 / 关键词匹配）与孔洞（`apertures`）

| ID | 类型 / 类别 | 房间 | 局部坐标（含姿态说明） | 世界坐标 | 补充属性 |
|---|---|---|---|---|---|
| `D3_Sensor` | Sensor / 昼锁存源（`latch: true`） | `Room_D3` | Floor 面，center (2.45, 0, 0.5)（直径 0.8 m） | center (2.45, -20, 22.5)（直径 0.8 m） | powers: `Socket_N3_N`；`latch: true` |
| `Sky_D3` | Aperture / 昼已有天窗/孔（夜线复用） | `Room_D3` | Ceiling 墙/板中心，offset=2.6562, offsetZ=-0.2425, size=0.6；center `(2.6562, 4.125, -0.2425)` | center `(2.6562, -15.875, 21.7575)` | 夜里斜月光漏入 D3 北墙约 y=2.5 m 处（`Star_D` 位置标记） |

## N 区（衣冠冢终章）

- **夜线数据状态**：**待定（P3 进行中）**
- **包含房间**：`Room_N1`, `Room_N2`, `Room_N3`, `Room_N4`, `Room_N5`, `Room_N6`
  - `Room_N1`：position `(0, 0, 22)`，size `(9, 7, 8)`，固定房
  - `Room_N2`：position `(0, 0, 32.5)`，size `(9, 7, 8)`，固定房
  - `Room_N3`：position `(0, 0, 43)`，size `(9, 7, 8)`，固定房
  - `Room_N4`：position `(0, 0, 62)`，size `(8, 6, 8)`，可缩放（当前按初始倍率 One）
  - `Room_N5`：position `(0, -12, 100)`，size `(40, 40, 40)`，固定房
  - `Room_N6`：position `(0, 8, 126)`，size `(6, 4, 6)`，固定房

> 本区夜线专属几何与机关：**待定（P3 进行中）**（仍在对应分区分支制作，合入后重跑脚本自动填入）。

### 影子面 / 光规则面（本区）

| ID | 房间 | `time` | 规则 | 镜子 | 世界坐标（`y` 与 `area`） | 局部坐标 | 说明 |
|---|---|---|---|---|---|---|---|
| `S_NL` | `Room_N5` | `both（缺省）` | Light | `M_N` | y = 0, x [-9, 9], z [87, 92] | y = 12, x [-9, 9], z [-13, -8] | 无月光时整片为雾 |
| `S_NN` | `Room_N5` | `both（缺省）` | Shadow | `M_N` | y = 4, x [-20, 20], z [108, 114] | y = 16, x [-20, 20], z [8, 14] | 无月光时整片为雾 |

### 固定物（夜线新增 / 锁存源 / 关键词匹配）与孔洞（`apertures`）

| ID | 类型 / 类别 | 房间 | 局部坐标（含姿态说明） | 世界坐标 | 补充属性 |
|---|---|---|---|---|---|
| `N4_Ledge` | Block / 昼已有挑台（名称含 Ledge） | `Room_N4` | center (0, 0.95, 2.75), size (8, 1.9, 2.5)（×1） | center (0, 0.95, 64.75)；x [-4, 4], y [0, 1.9], z [63.5, 66]（×1） | — |
