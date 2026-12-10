# 第 5 章机制契约：房间缩放、视角对齐、影子桥与镜子（lead，2026-11-21 用户确认后冻结；改动需经 lead）

依据：`Ch5_Prototypes_Plan.md`（Boullée 风格、一整关大谜题、三个原型）；用户 2026-11-21 拍板：**三个原型全部作为第 5 章的主机制**。原型报告（不在 main，在存档 tag 上，如 `git show archive/ch5-proto-all:Documentation/Architecture/Ch5_Proto_RoomScale.md`；正式做以它们为输入）：

| 机制 | 报告 | 存档 tag（分支与 worktree 已于 2026-12-09 删除） | 原型估计 |
|---|---|---|---|
| 房间缩放 | `Ch5_Proto_RoomScale.md` | `archive/ch5-proto-scale` | M（偏 L） |
| 视角对齐 | `Ch5_Proto_Anamorph.md` | `archive/ch5-proto-anamorph` | M |
| 影子桥 + 镜子 | `Ch5_Proto_ShadowBridge.md` | `archive/ch5-proto-shadow` | S–M（机制）+ M（美术） |
| 三者合并 + 穹顶厅试样 | `Ch5_RoomSample_Dome.md` | `archive/ch5-proto-all` | — |

总原则（沿用第 3 章契约）：
- **全部加法式**：新字段都有缺省值，现有关卡（第 1–4 章、沙盒、Prototype_01）的场景指纹逐字节不变（`LevelSceneFingerprint`）；新能力开关缺省 **false**。
- **原型代码不直接合入**：正式代码按本契约重写到正式目录（`Scripts/{Rooms,Spatial,Puzzles}/`、正式命名空间），原型里经过测试的纯数学可以搬（连同测试）；原型的反射取巧、硬编码键位、英文 HUD、`Ch5Proto` 钩子都不进正式代码。
- **复用现有系统**：门仍是 Socket + RoomGraph（缩放的“尺寸锁”和对齐的“封堵”都是 Socket 状态），存档点 / 区域重置走 `WorldSnapshot`，困死走 `StuckSolver`（**上估**），太阳沿用第 3 章关卡级 `sun`（世界系不动）。
- 纯逻辑放在无 GameObject 的类里（EditMode 可测）；运行时组件只做编排与表现。
- **美术先在 Blender 做完（用户 2026-11-21）**：建筑、道具、模型细节、UV、材质贴图、能预烘焙的光照都优先在 Blender（无界面 bpy 脚本）里完成，再经项目现有管线（编译房间 / 烘焙图集 / `Art/Models` 导入器，Git LFS）进 Unity；Unity 只负责玩法、交互和**实时变化的光影**（影子桥的光与影、镜子转动、对齐的碎片状态、缩放后的光照、膜、灯的开关）。Unity 里用代码拼盒子的外观只允许作为灰盒占位。见 §7.1。
- 第 5 章是**一整关大谜题**（同第 4 章：`zones`、存档点、区域重置、房间剔除）。三个机制都必须能进区域快照、区域重置、困死判定和 Python 求解器，否则不能用于正式关卡。

---

## 1. 房间缩放（SCALE）

### 1.1 规则（玩家视角）
1. 在**可缩放房间**里（站在地上，不在门口区）进入缩放模式，选 ×½ / ×1 / ×2（只列出该房间允许的档位），确认后整间房缩放；玩家大小不变。
2. **锚点 = 每个物体自己的脚下**（原型的 AROUND YOU）：房间绕地板中心缩放，玩家和箱子的底点按同一比例被带走（保持在房间里的相对位置）。所以“×½ 跳上台子 → 站在台上 ×1”会把人带上原来跳不上的高度。原型的 ROOM CENTRE 不做。
3. **事务**（同 ROTATE）：验证（在房间内 → 着地 → 不在门口区 → 目标尺寸下玩家不与房间重叠 → 每只箱子不与房间重叠 → 玩家与箱子互不重叠）→ 锁定 + 玩家 Stasis + 箱子 Stasis → 动画（几何插值 + smoothstep，缺省 1.0 s）→ 精确提交 + `Physics.SyncTransforms` + 重新探地 / 回滚。被拒时什么都不动，HUD 说明原因（“离墙太近”“箱子挡住”）。
4. **骑乘**：站在箱子上缩放时，玩家跟着支撑物（箱顶）走，而不是按地板比例走（原型的问题 2）。
5. **门 = 尺寸锁**：门洞随房间缩放（×½ = 1.1 m，×2 = 4.4 m）。一条连接只有两端门洞的**世界尺寸相同**时打开（亮膜、可穿、光可过）；不同时两端都是实心膜（连接保留，回到对的尺寸自动重开）。缩放动画期间该房间所有连接关闭。→ 开放点 O1。
6. **箱子**：按底点被带走、尺寸不变；×½ 时 1.1 m 的门人过不去，0.8 m 的箱子能过（关卡 `objectTraversal: true` 时）。
7. **缩小不自动推人**：第一版直接拒绝 + 说明原因（“推到合法点”方向不可预期，留作试玩后再议）。
8. 舒适档：平滑 1.0 s / 快速 0.5 s / 减少运动 = 0.25 s 淡黑 + 瞬切 + 0.25 s 淡入（沿用 `ComfortSettings.Rotation`）。
9. Reset：回初始档位；Undo：一次缩放 = 一步撤销（进 `PuzzleDirector` 历史，不再用原型的“深度跟踪”）。

### 1.2 数据（关卡 JSON，房间级）
```json
"scale": { "levels": ["Half", "One", "Double"], "initial": "One" }
```
校验（报错带关卡 id + 房间 id）：
- `levels` 至少 2 档、不重复，`initial` 在其中；有 `scale` 的房间**不能有 `rotation`**（→ 开放点 O2）、不能开窗（窗玻璃随缩放的可读性未验证，第一版禁止）、不能有 `cuts`（剪口要求紧贴不变的邻居）。
- **×2 包络**：房间在最大档位下的外包围盒（含墙厚）不得与任何其他房间、`Block`、室外房间的几何相交（一座连续建筑里给它留出空间；最小档位同理检查门口出口盒）。
- 门口：每扇门在每个档位下都要有出口盒（求解器 / 校验复用 `portal_clearance.py`）。

### 1.3 API（冻结）
- `Rooms/RoomShell`：`ScaleLevel CurrentScale`、`float ScaleFactor`、`DoorOpening WorldOpening(int doorIndex)`（门洞世界尺寸 = 生成尺寸 × 倍率；**原型的反射改私有列表不进正式代码**）。`Contains` / `FloorPoint` / `DoorFrame` 按倍率换算（墙厚也换算）。
- `Spatial/RoomScaleMath`（纯）：携带点、逆映射、几何插值、尺寸匹配（从原型搬，带测试）。
- `Rooms/RoomScaleTransaction`：`Begin(shell, target) → Result`（拒绝原因枚举：`NotInRoom / Airborne / InDoorway / PlayerBlocked / BoxBlocked / BoxHitsPlayer / Locked`）、`SetProgress`、`Commit`、`Rollback`。
- `RoomGraph`：新增“尺寸锁”作为**派生状态**（不改连接）：`bool IsOpen(connection)` 同时看 `enabled`、供电、尺寸匹配；`RoomGraphManager` 在缩放提交后重算膜；扫描器显示门的世界尺寸与“尺寸不符”。
- `Puzzles/RoomScaleController`：Idle → Preview → Scaling；在 `PlayerInputController` 的状态优先级里与 ROTATE 同级（Transitioning > ROTATE / SCALE 预览与动画 > CONNECT > Idle）；被禁用时回滚；输入卫生走 `Suspend(reason)`。
- `WorldSnapshot`：`version 2`，加 `List<RoomScaleData> scales`（roomId + level）；v1 文件读入时缺省 ×1。
- 日志：`[Playtest] scale level= room= from= to= comfort= ok|rejected reason=`。

### 1.4 表现契约
- 预览：目标尺寸下房间轮廓（`SHD_PreviewLine`）+ 门洞尺寸数字；门上方的“尺寸锁”标识（正式外观由美术线做，灰盒先用门牌第二行）。
- **可缩放房间不烘焙**（`ArtBake` 跳过并在生成日志里说明），用实时光；穿门膜的立方体贴图在缩放提交后重拍。
- 声音：程序合成的低频“石块滑动”（占位）。

---

## 2. 视角对齐（ANAMORPH）

### 2.1 规则（玩家视角）
1. 墙、柱、横梁、坑底、可旋转房间的壳上画着碎片；从某个站位、朝某个方向看，碎片拼成一个完整的**门框**或一座**桥**。位置（眼点 3D 距离 ≤ 0.35 m）与朝向（≤ 12°）都在容差内并保持 0.5 s → 变成真的。
2. **发现**：地面站位标记（灰盒 = 青色圆环 + 箭头；正式外观 = 地面纹章，美术线做）+ 碎片“热冷”变亮（3 m / 40° 内开始变亮，在容差内闪烁读条）。
3. **永久**：变真后保持到 Reset / 区域重置（主规则）。原型的“仅对准时”作为个别图形的可选材料 `"timed": true`（离开容差后 2.5 s 消失，最后 1.2 s 闪烁；门在玩家身上或玩家在门后房间时不关）→ 开放点 O3。
4. **门**：那扇门在变真前是“封堵”的（看起来是墙，人、箱子、光、准星都过不去，扫描器不列出）；变真 = 解除封堵。**桥**：一块可走的桥板出现在设计位置。
5. **与 ROTATE**：图形可绑定房间姿态（`pose`，单轴 `quarterTurns` 或双轴 24 姿态之一）；姿态不对时拼不起来（碎片亮度上限 25%）。站位标记若画在壳上，姿态不对时出现在墙上 / 天花板上（本身就是“该转哪面”的提示）。
6. 掉进图形下方的坑：放回近岸（`pits`，不用 Reset），同影子桥 §3.1.7。

### 2.2 数据（关卡 JSON，关卡级）
```json
"figures": [{ "id": "F_A1", "shape": "Door", "socket": "Socket_X_02",
              "eye": {...}, "lookAt": {...}, "posTolerance": 0.35, "angleTolerance": 12, "hold": 0.5,
              "pose": { "roomId": "Room_R", "pose": 6 }, "timed": false },
            { "id": "F_B1", "shape": "Bridge", "from": {...}, "to": {...}, "width": 1.6, "pit": "Pit_B" }],
"pits": [{ "id": "Pit_B", "roomId": "...", "center": {...}, "size": {...}, "returnTo": {...} }]
```
- 坐标世界系（与第 3 章 `sun` 一致）；`pose` 图形按目标姿态写。门图形引用的 Socket 必须带 `"concealed": true`（新的门字段，缺省 false）。
- 校验（报错带关卡 id + 图形 id）：未知键；站位可达（站位地面点在某个房间地面上、不在门口区）；门图形的 Socket 存在且 `concealed`；`pose` 引用可旋转房间且姿态合法；容差范围（0.15–0.6 m、4–20°）。
- **意外对齐检查**（编辑器工具，生成时跑）：在站位所在房间的可站立网格上采样，除站位圆内外不得有其他点满足容差（否则报警告并列出点）。

### 2.3 API（冻结）
- `Spatial/AnamorphMath`（纯，从原型搬）：眼点 / 视线容差判定、热冷亮度、绕壳姿态的世界变换。
- `RoomGraph`：Socket 新状态 `Concealed`（数据 `concealed`，运行时 `Reveal(socketId)`）：封堵的 Socket 不能穿、不透光、不被注视发现、不被 CONNECT 选中、扫描器不列出；进 `SnapshotData`（Reset / 区域快照 / 存档点）。原型的“墙色封堵块 + `open` 剪口对”方案不进正式代码（报告问题 4、5）。
- `Puzzles/AnamorphFigure`（运行时：判定、状态、表现、日志 `[Playtest] anamorph level= id= real|gone dist= angle=`）、`AnamorphSystem`（场景对象，持有所有图形，`RevealedIds` 进 `WorldSnapshot`）。
- 碎片烘焙（编辑器）：从眼点穿过图形轮廓打射线，落在被画物体上；**正式版投到渲染网格**（不是 BoxCollider），按被画物体分组挂在其房间的 `Geometry` 下（随壳转）。可移动画布（箱子）第一版不做。
- `StuckSolver`：上估 = 所有图形都已变真（所有 `concealed` Socket 视为已揭示、所有桥都在）。

### 2.4 表现契约
- 碎片外观（美术线，**风险最高的一项**）：Boullée 石面上的刻线 / 嵌金线，侧面看必须“像装饰而不像漏了一笔”；变真时的动画（线条闭合 + 一次亮光）；变真后的门框外观 = 正式门框（红 / 深蓝规则不变）。
- 灰盒先用原型的青色线 + Navy 桥板。

---

## 3. 影子桥 + 镜子（SHADOW）

### 3.1 规则（玩家视角）
1. 阳光（关卡 `sun`，世界系不动）经**镜子**反射进大厅；镜子每次交互转到下一档（离散档位，循环）。
2. **影子面**（沟上的一层特殊面）：被**投影体**的影子覆盖的部分能踩，被照亮的部分是空的。投影体 = 声明为投影体的长方体（方柱 / 方尖碑 / 墙段）和**箱子**。
3. 光规则（“光才是实体”）作为**第二种材料**：只在光稀缺的暗厅里用，镜子送进一束有截面的光，光斑才是桥（“瞄准造路”）；与影子规则分开教学 → 开放点 O4。
4. **站在桥上时转镜子 → 拒绝**（开始和提交前各查一次，曲柄闪红，HUD 说明）。原型的“掉下去”模式不进正式版。
5. 转镜子动画 0.45 s，光在动画中间变暗，提交那一帧同时换光、影子、碰撞（不做“影子扫过去”的连续碰撞）。
6. 预览：准星对准曲柄时按住交互键 0.4 s，显示下一档的影子轮廓（不转）→ 原型没做，正式版做（报告风险“玩家很难预测影子落点”）。
7. 掉进坑：回到最后一次站稳的平台（`pits` 同 §2.1.6），日志 `[Playtest] shadow_fall`。
8. **箱子**：箱子是投影体（推箱子补一段影子）；箱子**不能**被推上影子面（影子面边缘对箱子有挡板碰撞），第一版不定义“箱子站在影子上”。

### 3.2 数据（关卡 JSON，房间级 `shadowSurfaces`、关卡级 `mirrors`）
```json
"mirrors": [{ "id": "M_1", "roomId": "Room_H", "position": {...}, "tilt": 25.7,
              "yawSteps": [-37.5, -12.5, 12.5, 37.5], "initial": 0,
              "cranks": [{ "id": "Crank_H1", "position": {...} }] }],
"shadowSurfaces": [{ "id": "S_1", "roomId": "Room_H", "rule": "Shadow", "y": 4.0,
                    "area": { "xMin": ..., "xMax": ..., "zMin": ..., "zMax": ... }, "pitReturn": "..." }],
"casters": [{ "id": "P1", "roomId": "Room_H", "center": {...}, "size": {...} }]
```
- 光方向 = `sun` 经镜子法线反射（`Reflect(d, n)`）。一个影子面只认**一面镜子**（`mirror` 字段，或房间里唯一的那面）。
- 校验：未知键；影子面所在房间**不可旋转、不可缩放**（第一版）；投影体是长方体；每档至少有一点光照进影子面（否则档位无意义，警告）。

### 3.3 API（冻结）
- `Spatial/ShadowBridgeMath`（纯，从原型搬，带 9 项测试）：反射、投影凸包、网格实体格（四角都在影子里才算实体，格子 **0.0625 m**）、矩形合并、连通性。
- `Puzzles/ShadowSurface`（运行时）：当前档位 → 碰撞矩形（BoxCollider，0.3 m 厚）+ 遮罩纹理；`IsSolidAt(point)`。
- `Puzzles/MirrorController`：`int Step`、`TryTurn() → Result(Refused: OnBridge)`、预览；曲柄是 `IInteractable`。档位进 `WorldSnapshot`（`mirrors`：id + step）。
- **画面不读阴影贴图**：影子面着色器读 CPU 算好的多边形遮罩纹理（与碰撞同源，任何距离都精确）；场景里真实的阴影只是装饰。这样一个场景里多个影子厅各自用自己的光方向，也不受 URP 只有一盏主光投影的限制。
- `StuckSolver`：上估 = 每个影子面的实体区域取**所有档位的并集**的连通性；箱子可达则视为可补任何缺口。Python 求解器：按镜子档位组合精确枚举（档位数 × 镜子数小）。
- 日志：`[Playtest] mirror level= id= step= ok|rejected reason=on_bridge at=start|commit`、`shadow_fall`。

### 3.4 表现契约
- 影子面：影子处 = 深色实心 + 细网格（“能走”），亮处 = 极淡的光雾 + 能看见深坑（坑要真的深、有雾；报告问题 2）。
- 镜子 / 曲柄 / 方尖碑的 Boullée 模型（美术线）；光柱复用 `SHD_LightBeam`，穹顶厅试样的光柱要加体积感（`Ch5_RoomSample_Dome.md` 差距 3）。

---

## 4. 机制之间的交互（都要有测试）

| 组合 | 规则（第一版） |
|---|---|
| 缩放 × ROTATE | 不组合：有 `scale` 的房间不能有 `rotation`（校验）→ O2 |
| 缩放 × CONNECT | 红门可以连任何同型红门；只在两端世界尺寸相同时打开（§1.1.5）→ O1 |
| 缩放 × 箱子 | 箱子按底点带走；×½ 的小门只让箱子过（`objectTraversal`） |
| 缩放 × 光束（第 3 章）/ 影子 | 影子面所在房间不可缩放；第 3 章光束穿已打开的门照常 |
| 对齐 × ROTATE | 图形可绑定姿态（§2.1.5），双轴房间可用 24 姿态 |
| 对齐 × CONNECT | 封堵的门变真后才能 CONNECT（变真的红门） |
| 对齐 × 缩放 | 第一版不组合：图形的被画物体不能在可缩放房间里（校验） |
| 对齐 × 箱子 | 箱子挡视线是自然发生的；箱子当画布第一版不做 |
| 影子 × 箱子 | 箱子是投影体；不能推上影子面 |
| 影子 × 第 3 章光束 | 第一版不连：镜子反射的是关卡 `sun`，不穿门；“光穿门照进另一厅的影子面”留到 P4 |
| Reset / 区域重置 / 存档点 | 一次恢复：壳姿态 + 倍率 + 连接 / 封堵 / 发现 / 供电 + 镜子档位 + 箱子；`WorldSnapshot` v2 |
| 困死提示 | 三个机制都按上估接入 `StuckSolver`（§1.3 / §2.3 / §3.3）；原型的 `StuckOptOut` 全部去掉 |

## 5. 输入与文案

| 动作 | 键盘 / 鼠标 | 手柄 |
|---|---|---|
| `ScaleMode`（新） | X 进入 / 退出；A·D 或滚轮选档；R / 左键确认；Esc / 右键取消 | LB（按所在房间区分：可缩放房里是 SCALE，可旋转房里仍是 ROTATE；两者不会同在一间房，见 O2）；十字键左右；RB；B |
| 镜子 | 准星对准曲柄按 E（下一档）；按住 E 0.4 s 预览 | X；按住 X |
| 对齐 | 无新键 | — |

- 键盘 X 在现有动作表里无绑定（Q/R/T/C/F/V/Z/E/G/Tab/Backspace/F3/F8 已占）；手柄所有按键都已占用（LT = 撤销、RT = 确认），所以手柄复用 LB；`InputBindings` 可改键表加 `ScaleMode`。原型的 1/2/3、B、M 键不进正式版。
- 能力开关：`abilities.scale`（缺省 false，关掉时 HUD 锁形图标，同现有）。对齐和镜子不需要开关（没有新动词）。
- 首次提示：`hints` 增加 `on: "EnterScalableRoom"` → `show: "Scale"`、`on: "FigureSpotted"`（站位标记进入视野）、`on: "MirrorSpotted"`；文案走 `UiText`（中英），按键名从绑定取；新增中文后重建字体子集，`NoHardcodedUiTextTests` / `FontCoverageTests` 不回归。

## 6. 求解器（`Tools/LevelSolver/`）
- 缩放：每间可缩放房 × 档位数进状态；“够得着”按抽象高度（台面高 × 倍率 ≤ 可跳高度 1.0 m）+ 携带规则；门尺寸锁。
- 对齐：图形 = 一次性“揭示”动作（前提：站位可达 + 姿态满足）。
- 影子：镜子档位组合 × 每档影子面连通性（Python 端移植 `ShadowBridgeMath` 的网格算法，C# 与 Python 用同一组测试数据交叉验证）。
- `check_level_json.py` 加 §1.2 / §2.2 / §3.2 的校验（与 C# 同步，报错信息一致）。

## 7. 分阶段与分工（确认后执行）

| 阶段 | 内容 | 谁 | 验收 |
|---|---|---|---|
| P1 纯逻辑 | §1.2 / §2.2 / §3.2 数据字段与校验；`RoomScaleMath`、`AnamorphMath`、`ShadowBridgeMath` 搬入正式命名空间（连同测试）；`RoomShell` 倍率 API 的纯部分；`RoomGraph` 的尺寸锁（派生）+ `Concealed`；`WorldSnapshot` v2（v1 兼容）；`StuckSolver` 三项上估 + EditMode 测试 | Claude subagent（codex 额度已用完；agy 可做小块，不能跑 Unity） | `Tools/verify.sh`；现有场景指纹不变 |
| P2a 影子 + 镜子 | `ShadowSurface` / `MirrorController` / 遮罩着色器 / 预览 / 坑回岸 / 生成器 / 灰盒 / 文案 / 日志、`Sandbox_Shadow_01` | subagent | `verify.sh play` 全绿；沙盒交用户试玩 |
| P2b 对齐 | 封堵 Socket 的运行时、`AnamorphSystem` / 图形 / 碎片烘焙（投到渲染网格）/ 意外对齐检查 / 姿态图形、`Sandbox_Anamorph_02` | subagent | 同上 |
| P2c 缩放 | `RoomShell` 倍率、事务、控制器、预览、骑乘、尺寸锁表现、动作表 / 手柄 / 改键、`Sandbox_Scale_02` | subagent | 同上 |
| P3 求解器 | §6 | subagent | 每个沙盒有解；致命路线列表 |
| 美术线（并行，§7.1） | Blender 先行：Boullée 房间编译器（建筑 + UV + 石材贴图 + Cycles 烘焙光照，从穹顶厅起步）、道具 FBX（镜子 / 曲柄 / 方尖碑）、碎片刻线；Unity 端只接 `ILevelStyle`、实时光影（影子面、光柱、碎片状态）| Claude subagent | 用户看图 |
| 关卡设计 | 一整关的总图（分区、每区教哪个机制、组合）→ 各区细设 → 求解器 → 落地 | lead + subagent | 用户确认总图 |

顺序理由：影子桥风险最低、与 Boullée 风格契合最高，先做出完整的一条线；对齐的美术风险最高，运行时先做、外观与美术线同步；缩放改共享运行时最多（`RoomShell`、穿门门洞尺寸），放最后并在做完后跑全量 PlayMode。

### 7.1 美术管线（Blender 优先，用户 2026-11-21）

| 内容 | 在哪里做 | 进 Unity 的方式 |
|---|---|---|
| 建筑（墙、穹顶、石阶、柱廊、凹格、门龛、门框外观）、道具（镜子、曲柄、方尖碑、石棺等）、模型细节 | Blender（bpy 脚本，`Tools/Blender/ch5/`） | 不可动的房间：按房间编译（同第 3 章 Comic / 第 4 章 School 的 `compile_level.sh` 路线，输出到 `Art/Compiled<风格>/`，关卡 JSON 或编译脚本改了就重编）；可动 / 可交互的物体：单独 FBX（`Art/Models/Ch5/`） |
| UV、材质贴图（石材、砌缝、斑驳、刻线） | Blender（展 UV、程序纹理烘成贴图） | 贴图 + 手写 HLSL 材质（不用 Shader Graph） |
| 能预烘焙的光照（间接光、天光、穹顶凹格的反弹光、不变的太阳光斑） | Blender Cycles 烘焙（同 Art_v2 路线 b / School） | 光照图集（EXR / PNG，LFS），房间改了报 STALE 并回落 |
| 实时变化的光影：影子桥的光方向与影子面、镜子、对齐碎片的状态与变真动画、膜、灯 / 光柱开关 | Unity | 运行时组件 + 手写着色器 |
| 可缩放房间 | Blender 建模 + 贴图；**不烘焙**光照（倍率会变） | 编译壳 + 实时光 |

- 关卡碰撞仍由玩法层（关卡 JSON → 生成器）给出；编译出来的外观**不带碰撞体**（外观层契约不变）。Blender 模型必须和关卡 JSON 的尺寸对齐（编译脚本读同一份 JSON）。
- 给用户看的图一律是 Blender 带光影的渲染或引擎截图（不交平涂示意图）。

### 文件归属（P1 / P2 期间）
| 线 | 可写 |
|---|---|
| 玩法 | `Scripts/{Core,Spatial,Rooms,Puzzles,UI,Player}/**`、`Editor/LevelGameplayBuilder.cs`、`Editor/GreyboxRoom*`、`Rooms/LevelLayout.cs`、`Data/Levels/Sandbox_{Shadow_01,Anamorph_02,Scale_02}.json`、`Settings/NullSpaceControls.inputactions`、`UI/*.uxml`、`Resources/UiStrings.json`、`Tests/**`、`Tools/LevelSolver/**` |
| 美术 | `Art/**`、`Scripts/Rendering/**`、`Editor/LevelPresentationBuilder.cs` 与新的 Boullée 风格类、`Tools/Blender/**`、`Data/Styles/**` |
| 只读 | 现有关卡 JSON（指纹逐字节不变）、`Resources/Chapters.json`（第 5 章关卡落地时再改；届时第 4 章通关画面加“继续第 5 章”，交接 2026-11-19 §5） |

## 8. 验收（lead，每阶段）
`Tools/verify.sh`（P1）/ `Tools/verify.sh play` 全绿（P2 起，缩放阶段必须全量）；现有场景指纹逐字节不变；macOS Release 构建 0 错误；构建内整链 `-autoplay` 29/29 仍 PASS；新沙盒在 Development 构建里 `-level` 能打开，并由 PlayMode 测试走通一次真实操作；困死提示在沙盒主解里不误报（`AutoplayRunner` / `LevelRobotFixture` 护栏）；截图给用户看外观。

## 9. 不在本契约内
- 原型里放弃的方案：缩放的 ROOM CENTRE 锚点、影子桥的“掉下去”模式、对齐的墙色封堵块。
- 缩放 × ROTATE、影子面在可动房间里、跨门影子、箱子当对齐画布、缩小时自动推人：第一版不做，关卡设计证明需要时再议。
- 转动天球 / 太阳位置、球内行走（计划 §0 已排除）。

## 10. 开放点（2026-11-21 已确认，全部按推荐）

| # | 问题 | 推荐 | 备选 |
|---|---|---|---|
| O1 | 缩放后门的规则 | **连接随便连，只有两端同尺寸时才开**（原型做法；不用先调尺寸再连） | 计划原文：只有同尺寸的门才能 CONNECT |
| O2 | 缩放能不能和 ROTATE 用在同一间房 | **第一版不能**（原型报告：要改格数据 + 体心缩放，L 级工作量） | 能（体心缩放，地板会移动） |
| O3 | 对齐的“仅对准时”模式 | **保留为少数“计时桥”材料**，永久是主规则 | 去掉，只有永久 |
| O4 | 影子桥的“光才是实体”规则 | **保留为第二种材料，在暗厅里用光束造桥，和影子规则分开教** | 去掉，只有影子规则 |
| O5 | 缩放的操作方式 | **X 进入模式 → A/D 选档 → R 确认**（同 ROTATE；手柄复用 LB，按房间区分） | 原型的 1/2/3 直接切；或键盘也复用 Q |
| O6 | 正式代码落在哪里 | **每个阶段验收通过后本地提交到 main**（同第 3 章；不推送） | 一直留在 `ch5-main` 分支，整章做完再合 |

## 用户确认记录
- 2026-11-21：三个原型（房间缩放、视角对齐、影子桥 + 镜子）全部作为第 5 章主机制。
- 2026-11-21：O1–O6 全部按推荐方案：O1 连接随便连、两端同尺寸才开；O2 缩放与 ROTATE 第一版不组合；O3 “仅对准时”保留为少数计时桥材料，永久是主规则；O4 “光才是实体”保留为第二种材料、分开教；O5 X 进入缩放模式 → A/D 选档 → R 确认（手柄复用 LB、按房间区分）；O6 每阶段验收后本地提交到 main（不推送）。**契约冻结。**
- 2026-11-21：新增制作要求——美术尽可能先在 Blender 做完（建筑、道具、模型细节、UV、材质贴图、可预烘焙的光照），再经现有管线导入 Unity；玩法、交互、实时变化的光影在 Unity 接入和验证（§7.1）。
- 2026-11-24：镜子改为**连续转动 + 角度窗口**（站在桥上仍拒绝），见 `Ch5_Mirror_Continuous_Amendment.md`，与本文冲突处以它为准。
