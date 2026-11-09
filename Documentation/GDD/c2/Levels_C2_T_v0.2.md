# NULL SPACE — 第 2 章教学关详细设计 v0.2

| 字段 | 内容 |
|---|---|
| 分组 | T：2-01 PARCEL 包裹、2-02 CHUTE 落井、2-03 HANDOFF 交接 |
| 日期与状态 | 2026-11-09；三份游戏 JSON 草案、三份 ch2 sidecar、离线证明完成；未运行 Unity，未生成场景，未计时试玩 |
| 基线 | `CLAUDE.md`；`Levels_C2_v0.1.md` 用户确认的 11 关骨架与教学零死局；`Ch2_ObjectTraversal_Design.md` 机制契约；`LevelLayout.cs` 校验规则；`Tools/LevelSolver/README.md` |
| 交付位置 | 游戏 JSON 仅放本目录，sidecar 放 `Tools/LevelSolver/levels/`；本稿不注册章节、不写 Assets、不改求解器 |
| 证明范围 | 完整搜索命名点位、连接、发现、箱子再武装及玩家出口锚点；三关 `complete:true`、`dead_state_count:0`、`death_frontier:[]`。连续推行、接触与落地仍需机器人验证 |

## 0. 共用规则与验证口径

### 0.1 动词、坐标与尺寸

三关都设 `objectTraversal:true`、`scan:true`、`rotate:false`、`fold:false`、`cut:false`。T1/T2 `connect:false`，T3 `connect:true`。没有可旋转房间、自环、光束、剪口，也没有 `passes` / `maxObjectSize` 字段。全部门为默认 Both、Standard、enabled；没有新增动词或提箱能力。

房间原点是地板顶面中心，表中位置均为世界坐标；North=+Z、East=+X。墙厚 0.25 m，封顶，重力 `(0,-1,0)`；净门洞统一 2.2×2.2 m，门框厚 0.15 m。墙门 offset：南北墙沿 +X、东西墙沿 +Z；舱口 offset/offsetZ 分别沿 +X/+Z，up 均为 North。未列的 elevation/offset 为 0。

每关只有一只 `Box_01`，边长 1 m。游戏 JSON 的 object position 是箱底中心；sidecar center 是箱心，底面箱子 y=0.5。所有普通推行边沿 X 或 Z，逐条声明双向；跨房移动只用 `via` 或地面舱口自动结算。箱子可以通过已连接门，玩家随后另走，不把人箱合并成一步。

玩家走 4 m/s，跳跃顶点 1.1 m，可登台面 ≤1.0 m，台阶 0.3 m；不要求站箱子够门。箱子的越沿上限按现有 0.1 m 口径复核。Floor Tray 的 inner=1.6、rim=0.1、depth=0.02 m；0.02 m 盘沿在可推范围内。板面是地板平面，箱子在内框中央落稳，不站在框条上。

上下层仅用于 T2：上层地板 y=4，下层净高 3.5 m、地板 y=0；上层地板板心 y=3.875，下层天花板板心 y=3.625，外表面在 y=3.75 相接。不是两个净高 4 m 的相交房间。舱口是固定传送连接，仍按刚性映射与出口盒结算，不当作 Cut 真开口。

### 0.2 搜索、占用与零死局的含义

每次 CONNECT、traverse、普通推行、显式 box-via、登记的 walk 均计 1 步。舱口自动落箱和玩家入场 nudge 不另计步；房内自由行走、注视 0.3 s、推行距离与落地等待不对应时长。最短解数是完整动作序列数。Goal-room 到达即终止，实际仍要走到无障碍的中央 2×2×2 m Goal。

三份 sidecar 都是 `"model":"ch2"`，按 JSON 内 **levelId** 从 `Tools/LevelSolver/levels/<levelId>.solver.json` 查找（`solve.py` 第 125 行），不按游戏 JSON 所在目录找；无需复制、改名或写入 Assets。所有门都有 playerArrivals，playerStart 对应出生锚点。步行边用于走离出口和占用检查；它们可绕箱行走，并非承诺从两个坐标之间直线穿箱。

墙门的玩家到达锚点在门内侧 0.5 m，默认半尺寸 `(0.35,0.9,0.35)`；clear 点远离出口盒。推行侧仍由路径声明承诺，锚点不是逐帧玩家位置。T2 天花板到达映射到地面安全点：从舱口下落时向 +X 让开 1.5 m，机器人必须验证；不把玩家锚点放在压板上的箱子内部。U/V 地板舱口的反向到达不可达（源是不能出发的天花板），其 arrival 仅登记同房间 clear。U 的 1.6 m 高位返程锚点只声明走离门槛落地，不声明从地面爬回去。

**三关零死局指完整离散图不借 Reset 也均可到 Goal。** 没有删去反向推行来藏死局；T2 下层两房能互送箱子，玩家能返回上层。求解器不穷举任意连续墙角顶箱、PhysX 瞬态或任意站位，所以本稿不声称已经证明所有连续物理状态都可恢复。机器人若发现命名路线以外的卡箱，需要调整几何/补充点位后重算，不能用 Reset 冒充零死局。

### 0.3 发现与画面引导

没有门写 `discovered:true`。T1/T2 的连接固定，门在进入本房间时发现；使用固定连接不要求先发现远端。T3 两个必需远端 `K_r`、`X_r` 均从 H 得到 CLAIM visible，不能靠 AMBIGUOUS 解锁。CLAIM 使用站立眼高 1.65 m，全部膜密封；GUARD 独有的可见项只列为 AMBIGUOUS，不参与证明。

T1/T2 hints：`LevelStart → Move`、`DoorSpotted → Scan`；T3：`LevelStart → Scan`、`RedDoorSpotted → Connect`。不写按键，不加机制说明墙；既有门膜、供电图牌、压板灯与玻璃窗承担反馈。风格由外观层指定，不进入 JSON。

### 0.4 相对 v0.1 的偏离

| 关卡 | 概念稿 | v0.2 | 原因与保留的意图 |
|---|---|---|---|
| T2 | U 同一房间有两个地面舱口 | 拆为固定墙门相连的 U/V 两个上层投递间；各一舱口，仍分别到 L/P；加 X 门厅后共 5 间 | `RoomLayout.Validate` 限每块板最多一舱口。保留直达板和绕远可补救两条选择；第二口需先经墙门送箱到 V |
| T2 | L 有回 U 的门，高度未定 | L_return 门槛 0.8 m，空手可跳上；U_return 门槛 1.6 m，只作高位到达，走离门槛落地 | 低位双向墙门会让箱子绕过落井，无法证明本关新点必需；两端门槛均挡地面箱子，不要求站箱 |
| T2 | “窗里看得见下面”，观察位置未定 | U 东窗看 P 空地面；先到 V 西窗看 L 压板，再回 U 投递 | 上下叠房不能透过完整地板直视脚下，使用 5.5 m 侧隙斜看对面下层；增加一次安全观察往返 |
| T2（r1 修复偏离） | v0.2 假定落箱在舱口中心 z=1.5，L 托盘也在此处 | L 托盘向南移 0.6 m 至 z=0.9；U_drop、V_drop、L_plate、P_drop 同步为 z=0.9，舱口和玩家到达锚点不变 | 1 m 箱子从南侧完整入洞时已失去支撑，停止水平推行；兼容映射保留实际 X/Z，旧落点使箱子压在盘框上。保留先箱后人、整箱入盘和错投可恢复的主线 |
| T1/T3 | 压板位置未定；K 板可在出口盒里或附近 | T1 板在 H `(2,0,0)`；T3 板在 K `(0,0,0.5)`，先入场再推离门口压板 | Tray 是 fixture，不能与门的 0.8 m 触发区重叠。T3 箱子先停在出口盒，玩家跟进时 nudge 1 m，再推 1.99 m；保留改连后箱子留下 |
| T3 | 主解回 H 改连；K 内改连为替代解 | 回 H 演示线保留为 7 步；两条最短解都是 K 内改连，6 步，允许压板通电前先接线 | 运行时只验目标状态，CONNECT 不要求目标已供电；不为强迫演示线而加锁 |
| 三关 | 熟手 2–3 分钟、首次 4–6 分钟，教学可短 | T1 预算 1–2 / 2–4 分钟；T2 2–3 / 4–6；T3 1.5–2.5 / 3–5 | 保留教学可短的例外，均为待试玩预算。已知答案的纯执行会短于预算，不用等待补时长 |

## 1. T1 — PARCEL（包裹）

> 签名转折：箱子能穿过这章的墙门；去储物间把它送回来，压住出生房的板。

文件：`Level_C2_T1_Parcel.json`、`Level_C2_T1_Parcel.solver.json`。

### 1.1 世界布局

```text
俯视（+Z ↑，非比例；连线表示传送连接）
      +---------+
      | S  箱子 |
      +S_store--+
          ⇅ 固定
      +H_store--+        +---------+
      | ↓落点   |        | X  EXIT |
      |   → 板  |H_exit⇄X_entry   |
      | spawn   |        +---------+
      +---------+
```

### 1.2 房间表

| 房间 | 尺寸 | 世界原点 | 门窗与用途 |
|---|---|---|---|
| H | 8×4×8 | (0,0,0) | 北墙储物门；东墙出口门 offset −2；无窗，地面板在 (2,0,0) |
| S | 8×4×8 | (0,0,14) | 南墙固定门，箱子居中，四周能走到推行侧 |
| X | 8×4×8 | (14,0,0) | 西墙固定入口，中央 Goal，无障碍 |

`Tray_H` 的内框覆盖 x=[1.2,2.8]、z=[−0.8,0.8]，`Plate_H` 同时供电 H_exit/X_entry。箱子主路线不经过出口门触发区。

### 1.3 Socket 表

Socket 均省略 `Socket_` 前缀，Fixed，未标供电者为 true。

| Socket | 所在面 / offset | 门槛、类别 | 初始连接 | 发现与电源 |
|---|---|---|---|---|
| H_store | H North / 0 | 0，LowWall | S_store | 出生发现 |
| S_store | S South / 0 | 0，LowWall | H_store | 入 S 发现 |
| H_exit | H East / −2 | 0，LowWall | X_entry | 出生发现；powered:false，Plate_H |
| X_entry | X West / 0 | 0，LowWall | H_exit | 入 X 发现；powered:false，Plate_H |

### 1.4 视线表

| 观察 | 结果 | 对主解的作用 |
|---|---|---|
| H 内 H_store/H_exit；S 内 S_store | 本房发现 | 无必需远端发现；膜密封也不影响固定连接 |
| 所有跨房注视 | 无窗，CLAIM 无 | 不依赖穿门洞发现；T1 不教远程连接 |

箱子在 S 中心，入门后直接能看见；门膜连接状态及穿箱相位反馈说明新规则。这里不要求额外观察窗。

### 1.5 初始状态与箱位

出生 `(2,0,−2)`，朝北。箱子底面 S `(0,0,0)`。两对固定门已连接，H/X 出口双方断电。

| spot | 房间、箱心 | 作用 |
|---|---|---|
| S_store（start） | S (0,0.5,0) | 初始储物点、对齐 South 门 |
| S_exit / S_clear | S (0,0.5,−3.49) / (0,0.5,−2.49) | 箱子送回 S 的出口和 nudge 点 |
| H_exit / H_clear | H (0,0.5,3.49) / (0,0.5,2.49) | 从 S 入 H 的出口与 nudge 点 |
| H_turn | H (0,0.5,0) | 换推行侧，沿 +X 去板 |
| H_plate | H (2,0.5,0) | 唯一 Plate_H 点 |

普通边：`S_exit↔S_clear↔S_store`、`H_exit↔H_clear↔H_turn↔H_plate`。via：S_store/S_clear 经 S_store 到 H_store，H_clear 经 H_store 到 S_store。到达目标门后先解除武装，移到 clear 点后距离开口满足再武装，不依赖在原出口直接推回。

### 1.6 主解（唯一最短，6 步）

1. `traverse H_store->S_store`：进 S，绕到箱子北侧。
2. `box-via Box_01 S_store->H_store`：向 −Z 推入 S 南门，箱子独自到 H_exit，玩家仍在 S。
3. `traverse S_store->H_store`：玩家跟回 H；出口占箱时按运行时 nudge，把箱子从 H_exit 推至 H_clear（1 m，不另计步）。
4. `box Box_01 H_clear->H_turn`：沿 −Z 推 2.49 m，离开门区。
5. `box Box_01 H_turn->H_plate`：换到西侧，沿 +X 推 2 m，停推等板灯与出口灯亮。
6. `traverse H_exit->X_entry`：进 X，走到中央 Goal。

认知预算：在 H 找电源、进 S 看见唯一箱子、试穿膜、回 H 确认供电，各 15–30 s。首次可反复试门；没有限时段。

### 1.7 替代解、错误路线与死局边界

| 尝试 | 结果与恢复 | frontier |
|---|---|---|
| 未放箱先碰 H_exit | Unpowered，箱子不动；回 S 取箱 | 非致命 |
| 把 H 的箱子重新送回 S | 从门口推至 S_clear 重新武装，再经 S_store 送回 | 非致命 |
| 把箱子推离板 | 门重新断电，沿 H_turn 路线推回板 | 非致命 |
| 玩家先回 H，留箱在 S | 再进 S 继续推即可 | 非致命 |
| 全部 live→dead 转移 | **空集**；dead=0，frontier=[]，不使用 Reset | 无致命入口 |

可多走一步手动把箱子从出口推离，再跟进；最短解利用现有玩家入场 nudge。夹具将玩家放在目标出口盒、直接驱动源箱跨门时，应拒绝送箱；走到 clear 即恢复。这是夹具反馈测试，普通单人主解不会同时站在目标房间推源箱。

### 1.8 forbid 证明

`--forbid box-via:S_store` 覆盖此门任一端的独立搬运：不可解，17 状态、0 解，起点已经不可达 Goal；不能把这次禁令下的 17 个死状态混作基准死局。基准为 **6 步 / 1 解 / 42 状态 / 0 死状态**，complete=true。

### 1.9 教学要点与所需系统

同一条门路先给人去取箱，再给箱子回程，箱子成功过膜就是“想明白”的反馈。只需已有固定连接、物体墙门穿越、轴向推箱、Floor Tray、双端供电、nudge、扫描、Goal 与 Reset。

### 1.10 机器人测试要点

- 从 S `(0,0,0)` 沿 −Z 推到门平面，横向居中；无 fixtures、台阶或转弯障碍。确认 object_traverse 日志、玩家留在 S。
- H 落点箱心理想为 `(0,0.5,3.49)`，到达瞬间位于 H_store 出口盒内；同 up 墙门无需额外高落。玩家跟门应 nudge 到 `(0,0.5,2.49)`，误差按运行时接触容差验收。
- 后续路线是两段轴向直线，唯一低沿为板框 0.02 m；箱底最终在地面，箱体完整落入 1.6 m 内框，每边余量 0.3 m。验证玩家离开后持续供电，不能靠自己踩板后冲门（离板到门远大于 0.1 s debounce）。
- 出口占用夹具测试：把玩家放 H_store 出口盒，直接驱动 S 的箱子跨门，应拒绝并闪膜；让开后应能重试。普通主解玩家在源房间，不会无意占目标出口。
- 往返箱子时先移至 clear 再反推，检查目标门解除武装与再武装。推过门槛箱子可离地一两帧，等待落稳与供电，不在该瞬间断言 grounded。
- 箱子留在 S、H_exit、H_plate 三处分别 Reset：箱子回 S 原位，连接与开局发现快照恢复；不得保留上次扫描发现的 X。用连续推偏与贴墙操作检查点位外卡箱。

## 2. T2 — CHUTE（落井）

> 签名转折：箱子能从地面舱口落到下层压板；投到空侧室也能救，但要在下层多送一次墙门。

文件：`Level_C2_T2_Chute.json`、`Level_C2_T2_Chute.solver.json`。

### 2.1 世界布局

```text
看向北的分层示意；+X →，墙门传送线非物理走廊

上层 y=4   +-----U-----+ 固定墙门 +-----V-----+
           | Box → h1 ↓| ⇄ U_side |  → h2 ↓  |
           |  东观察窗|  5.5m 隙 |西观察窗  |
           +----------+          +----------+
                  ↓ U_h1/L_c            ↓ V_h2/P_c
下层 y=0 +---X---+ +-----L-----+ 固定墙门 +-----P-----+
         | EXIT  |⇄| 板在落点  | ⇄ L_side | 空落点    |
         +-------+ |return ↗ U|          |可推回 L  |
                   +----------+          +----------+
L_return(0.8m 墙门) → U_return(1.6m 高位到达)，空手跳门后走离门槛。
U 东窗斜看 P；V 西窗斜看 L。地板本身没有额外玻璃或第二个开洞。
```

### 2.2 房间表

| 房间 | 尺寸 | 原点 | 窗（面 / offset / 窗台 / 净宽×高） | 用途 |
|---|---|---|---|---|
| U | 8×4×8 | (0,4,0) | East / 1.5 / 0.3 / 2×3 | 出生、箱子、直投口、上层返程到达 |
| V | 8×4×8 | (14,4,0) | West / 1.5 / 0.3 / 2×3 | 第二投口，观察 L |
| L | 8×3.5×8 | (0,0,0) | East / 1.5 / 0.3 / 2×2.8 | 压板、出口、返 U 门、侧室连接 |
| P | 8×3.5×8 | (14,0,0) | West / 1.5 / 0.3 / 2×2.8 | 无板侧室，有低墙门可把箱子送 L |
| X | 8×3.5×8 | (−14,0,0) | 无 | 中央 Goal |

L 的 `Tray_L` 中心 `(0,0,0.9)`，内框 x=[−0.8,0.8]、z=[0.1,1.7]；Plate_L 给 L_exit 与 X_entry 双端供电。与墙门触发区分离，位于本路线实际天花板到达点的重力投影正下方。

r1 物理复核：U/V 舱口中心 z=1.5、南缘 z=0.4。1 m 箱子沿 +Z 推到箱心 z=0.9 后完整入洞并下落；`MovableBody.TryPush` 要求着地，不能继续推到洞口中心。两端 `DoorTraversalSolver.RigidRotation` 为恒等映射；`ObjectTraversal.ExitPosition` 保留 z=0.9，沿目标内法线放在 y=3.5−0.51=2.99。旧托盘南框覆盖 z=[0.6,0.7]，与箱体 z=[0.4,1.4] 相交；日志箱心 y=0.52505 是 0.02 m 盘框加接触间隙，不能通过放宽高度容差处理。托盘移至 z=0.9 后，箱体距内框各边仍有 0.3 m。

### 2.3 Socket 表

均 Fixed。舱口 offset=0、offsetZ=1.5、up North。

| Socket | 面 / offset（墙门） | 门槛、类别 | 初始连接 | 电源、发现 |
|---|---|---|---|---|
| U_h1 | U Floor | −0.125，FloorHatch | L_c | true，出生 |
| U_side | U East / −2.3 | 0，LowWall | V_side | true，出生 |
| U_return | U South / 0，elevation 1.6 | 1.6，HighWall | L_return | true，出生；到达后走离门槛 |
| V_h2 | V Floor | −0.125，FloorHatch | P_c | true，入 V |
| V_side | V West / −2.3 | 0，LowWall | U_side | true，入 V |
| L_c | L Ceiling | 3.625，CeilingHatch | U_h1 | true，入 L；不能由地面出发 |
| L_side | L East / −2.3 | 0，LowWall | P_side | true，入 L |
| L_return | L West / −2.3，elevation 0.8 | 0.8，LowWall | U_return | true，入 L；玩家空手跳，箱子上不去 |
| L_exit | L North / −2 | 0，LowWall | X_entry | false，Plate_L，入 L |
| P_c | P Ceiling | 3.625，CeilingHatch | V_h2 | true，入 P；不能出发 |
| P_side | P West / −2.3 | 0，LowWall | L_side | true，入 P |
| X_entry | X East / 0 | 0，LowWall | L_exit | false，Plate_L，入 X |

0.8 m 返程门不供箱子直达 L；箱心 y=0.5、箱底 y=0，不能越 0.8 m 门槛。上层 U_return 更高，同样不能送箱。这里不使用 ObjectOnly/PlayerOnly 或尺寸限制。

### 2.4 视线表

| 观察 | CLAIM / 静态站立射线证据 | 作用 |
|---|---|---|
| U→P 空落点 | 眼位 (3.36,5.65,1.5)，目标 (14,0.025,0.9)，solid=false / membrane=false / glass=true | 看见第二口下方没有板；不是藏死路 |
| V→L 压板 | 眼位 (10.36,5.65,1.5)，目标 (0,0.025,0.9)，同上 | 看清主投口下面的板；眼位在 V 地板上，不站箱、不跳 |
| 各房自己的门 | 进入即发现 | 固定连接无需远端注视解锁；主解没有必需的远程发现 |

压板不是 Socket，上述两条用与 CLAIM 同样的密封膜碰撞射线单独验证，命令见 §4.3；不能把射线检查写成 Socket 的采样可见率。

求解器保守隐藏的 AMBIGUOUS：U→P_c；L→V_h2；V→U_return/L_c；P→U_h1/U_return。它们全部不用于接线或主解。完整源/目标已经初始连接，玩家进入相应房间即可发现本地门。

| 所在房间 | 他房门 CLAIM visible（完整清单） |
|---|---|
| U | P_side、V_h2、V_side |
| V | L_exit、L_return、L_side、U_h1、U_side |
| L | P_c、P_side、V_side |
| P | L_c、L_exit、L_return、L_side、U_side |
| X | 无窗，无 |


### 2.5 初始状态与推行图

出生 `(2,4,0)`，朝东，位于清空安全点。箱子底面 U `(0,0,−1.5)`。两条舱口连接、上下层侧门、返程门和出口连接均已存在；只有出口两端断电。

| spot | 房间、箱心 | 含义 |
|---|---|---|
| U_store（start） | U (0,0.5,−1.5) | 初始箱子 |
| U_drop | U (0,0.5,0.9) | 从南侧完整进入 h1，立即自动落入 L，不能停留 |
| U_turn | U (0,0.5,−2.3) | 送第二口前先对齐侧门 |
| U_e_exit / U_e_clear | U (3.49,0.5,−2.3) / (2.49,0.5,−2.3) | 从 V 返回 U 的出口/nudge 点 |
| V_exit / V_clear | V (−3.49,0.5,−2.3) / (−2.49,0.5,−2.3) | 从 U 进入 V 的出口/nudge 点 |
| V_turn / V_drop | V (0,0.5,−2.3) / (0,0.5,0.9) | 转向、投 h2；V_drop 立即落 P |
| L_plate / L_turn | L (0,0.5,0.9) / (0,0.5,−2.3) | 板点、与 P 互送时的换向点 |
| L_e_exit / L_e_clear | L (3.49,0.5,−2.3) / (2.49,0.5,−2.3) | 从 P 进入 L 的出口/nudge 点 |
| P_drop / P_turn | P (0,0.5,0.9) / (0,0.5,−2.3) | 空落点、回 L 时的换向点 |
| P_exit / P_clear | P (−3.49,0.5,−2.3) / (−2.49,0.5,−2.3) | 从 L 进入 P 的出口/nudge 点 |

双向普通边：U_store↔U_drop、U_store↔U_turn↔U_e_clear↔U_e_exit；V_exit↔V_clear↔V_turn↔V_drop；L_plate↔L_turn↔L_e_clear↔L_e_exit；P_drop↔P_turn↔P_clear↔P_exit。via：U_e_clear→U_side、V_clear→V_side、L_e_clear→L_side、P_clear→P_side。没有返程门送箱边，原因是实体门槛，不能当作隐形禁令。

普通边的逆向若从 U_drop/V_drop 出发不会可达，因为箱子在同一次结算已落到下层；不是可把箱子倒抽回上层的路线。L/P 间可多次互送；必须先从出口推进 clear 再反推，解除目标门再武装限制。

### 2.6 主解（唯一最短，3 步）

观察不计抽象动作：可以先空手到 V 西窗看 L 板，再回 U；此观察往返多两次 traverse，不改变最短动作证明。

1. `box Box_01 U_store->U_drop`：沿 +Z 推 2.4 m，箱体从南侧完整进入 U_h1；同一步自动 `U_h1→L_c`，到达箱心理想 `(0,2.99,0.9)` 在出口盒内，落稳为 L_plate `(0,0.5,0.9)`（高度另留接触间隙容差）；玩家仍在 U。
2. `traverse U_h1->L_c`：确认板灯亮，再下落。向 +X 让开，落在 L 局部 `(1.5,0,1.5)` 的安全地面，避开箱顶；没有必须站箱的步骤。
3. `traverse L_exit->X_entry`：绕开箱子走北墙已供电门，再到 X 中央 Goal。

熟手 2–3 分钟、首次 4–6 分钟预算主要给上下层辨认与可逆的试走；只执行这三步很短，尚未计时证明达到预算。

### 2.7 替代解、错误路线与死局边界

保留概念稿的“送错不死”：将箱子经 U_side 送 V，跟进并推到 V_h2；下到 P 后，先沿 −Z 把箱子从 P_drop 推到 P_turn，再沿 −X 到 P_clear，经 P_side 送 L；玩家跟门 nudge 后，从 L_e_clear 沿 −X 到 L_turn、沿 +Z 到板。只禁 U_h1 时，这条路线最短 **14 步 / 1 解**，仍然 dead=0。

```text
box Box_01 U_store->U_turn | box Box_01 U_turn->U_e_clear |
box-via Box_01 U_side->V_side | traverse U_side->V_side |
box Box_01 V_clear->V_turn | box Box_01 V_turn->V_drop |
traverse V_h2->P_c | box Box_01 P_drop->P_turn |
box Box_01 P_turn->P_clear | box-via Box_01 P_side->L_side |
traverse P_side->L_side | box Box_01 L_e_clear->L_turn |
box Box_01 L_turn->L_plate | traverse L_exit->X_entry
```


| 尝试 | 可预判的画面与恢复路线 | frontier |
|---|---|---|
| 箱子投 h2 | 先能从 U 东窗看见 P 是空地面；到 P 后墙门在低处可达，把箱子送 L | 非致命 |
| 玩家先跳 h1、箱子留 U | L 板空、出口 OFFLINE；空手跳上 0.8 m 的 L_return，进 U 高门后走离门槛，回去送箱 | 非致命 |
| 玩家先跳 h2 | P 低门到 L，再经返程门回 U；不要求从天花板爬回 | 非致命 |
| 箱子已压板，却再送 P | L/P 均有低门与明确落点；把它从 P 再送回 L、推上板 | 非致命 |
| 对返程门推箱 | 0.8 m 门槛高于箱子越沿能力；门洞下缘可见，失败不传送；停在接近点可回主线 | 接近点非致命；顶到墙面的连续卡箱未证明 |
| 全部 live→dead 转移 | **空集**；dead=0，frontier=[]，Reset 不参与可达性 | 无致命入口 |

箱子确实不能沿天花板返回上层；教学的单向代价是“不能撤销落箱、只能在下层补救”，不是失败惩罚。画面里的窗与低墙回收门让玩家在投递前能看出后果。

### 2.8 forbid 证明

基准 **3 步 / 1 解 / 278 状态 / 0 死状态**，complete=true。

| 禁令 | 可解 | 最短 / 解数 / 状态 / 死状态 | 说明 |
|---|---|---|---|
| `box-via:U_h1` | 是 | 14 / 1 / 272 / 0 | 直投不是唯一正确选择，绕路可救 |
| `box-via:V_h2` | 是 | 3 / 1 / 274 / 0 | 主路不依赖第二口 |
| `box` | 否 | 无 / 0 / 19 / 19 | 无箱子移动则不能持续供电 |
| 同时禁止两条 `box-via` | 否 | 无 / 0 / 151 / 151 | 删除全部落箱后不可解，证明地面舱口投递必需 |

r1 托盘与点位修复前后均重新穷举，结果与本节表格一致：基准 3 / 1 / 278 / 0；单禁 U_h1 为 14 / 1 / 272 / 0；单禁 V_h2 为 3 / 1 / 274 / 0；禁 box 为无 / 0 / 19 / 19；双舱口组合禁令为无 / 0 / 151 / 151。全部 complete=true，基准 frontier=[]。移动托盘没有引入教学死状态；连续物理仍由 Unity 机器人验收。

CLI 多个 `--forbid` 是**独立实验**，不能用两个单独“可解”结果证明组合禁令。§4.2 用现有 `parse_forbid`、`Ch2Model.transitions`、`solver_analysis.explore` 组合两个谓词，覆盖显式和自动穿越，不修改工具代码。返程门两端实体门槛确保没有送箱旁路。

### 2.9 教学要点与所需系统

从上层看清投递目标，箱子先下、人再下；空室仍有回收路径。需要既有 Floor/Ceiling 固定门、重力落地、Floor Tray、跨房供电、墙门穿箱与 nudge、跳跃、窗、Goal、Reset。没有旋转教学或通行限制教学。

### 2.10 机器人测试要点

- U→h1 的 2.4 m 直线、V_turn→h2 的 3.2 m 直线均无障碍；U/V 侧门路线固定在 z=−2.3，与洞的 z=[0.4,2.6] 分离。不能斜向直接投箱来代替 sidecar 的两段轴向路线。
- 两次自动穿越必须匹配 `U_h1→L_c`、`V_h2→P_c`；出口瞬间箱心分别为 L/P 局部 `(0,2.99,0.9)`，在天花板 1 m 深出口盒内，随后落地。最终分别是 L `(0,0.5,0.9)` 和 P `(0,0.5,0.9)`（高度另留接触间隙容差）；L 箱体完整落板，每边余量 0.3 m。板不在天花板出口盒本体内，而在重力投影落点；不可误验为箱子直接停在空中。
- 玩家沿舱口中心 z=1.5 从西向东半速进入，下落时向 +X 侧移 1.5 m，落地锚点仍为 `(1.5,0,1.5)`，不得穿箱或站在其内部。穿门计数增加时，`RoomGraphManager` 的本帧房间缓存可能仍为 `(none)`，兼容映射后的胶囊中心也可能短暂高于下层净高 3.5 m；先按游戏时间等到目标房间与穿门结束，再侧移、等落稳，不能在映射同帧断言房间。若空中侧移不稳定，可先落箱顶再自然走下，但不能将此当作唯一通路；需实测空投与有箱两种到达。
- P 到 L 的恢复路线分三段：沿 −Z 3.2 m、沿 −X 2.49 m、推门；L 门口玩家跟进 nudge 1 m，再沿 −X 2.49 m、沿 +Z 3.2 m 压板。板沿仅 0.02 m；门槛离地一两帧时先等落稳。
- 从 L 空手跳 0.8 m 门槛进入 L_return；到 U 后实际站在 1.6 m 门槛上，必须走离门槛再判定落地。验证不用箱顶能返 U、箱子不能越任一返程门。不能以“到达 U”就断言已站地板。
- 步行可绕盘与箱子；从 L 安全点到北门可经 x=1.5、z=2.7 再横移到 x=−2，避免直线穿过板上箱子。各 clear 点均不在别的出口盒中。
- 先人后箱、走第二口、把板上箱子重送 P 三种路线都应能无 Reset 通关；这是零死局最关键的运行时验收。
- 在 L/P 落稳和 U 高门槛处分别 Reset：箱子回 U `(0,0,−1.5)`、玩家回 `(2,4,0)`，固定连接和开局发现快照恢复，出口断电。无房间旋转；若用公共夹具，地面高度仍应按实际姿态计算。

## 3. T3 — HANDOFF（交接）

> 签名转折：把唯一的门改接出口，送走的箱子仍留在钥匙间压板上，电源不会跟门一起搬走。

文件：`Level_C2_T3_Handoff.json`、`Level_C2_T3_Handoff.solver.json`。

### 3.1 世界布局

```text
俯视 +Z ↑（红框都在各房北墙；H/K/X 无物理步行连接）
 +---K_r---+        +---H_r---+        +---X_r---+
 | K  ↓箱 |东窗  西窗| H 箱↑  |东窗  西窗| X EXIT  |
 |    板  | ║    ║ |  spawn | ║    ║ |         |
 +--------+        +--------+        +---------+
第一时刻：H_r ↔ K_r，箱子送 K 并压板；X_r 通电。
第二时刻：H_r ↔ X_r，K_r 断开，箱子和电留在 K。
```

### 3.2 房间表

| 房间 | 尺寸 | 原点 | 窗（面 / offset / 窗台 / 净宽×高） | 用途 |
|---|---|---|---|---|
| H | 8×4×8 | (0,0,0) | West 与 East / 0 / 0.3 / 3.6×3 | 出生、箱子、唯一 H_r |
| K | 8×4×8 | (−12,0,0) | East / 0 / 0.3 / 3.6×3 | 唯一 K_r、板在 (0,0,0.5) |
| X | 8×4×8 | (12,0,0) | West / 0 / 0.3 / 3.6×3 | 唯一 X_r、中央 Goal |

`Tray_K` 内框 x=[−0.8,0.8]、z=[−0.3,1.3]，Plate_K 仅控制 X_r。H_r/K_r 恒通电，箱子推离板时也能恢复原连接。

### 3.3 Socket 表

| Socket | 面、offset | kind / 门槛 | 初始连接、电源 | 发现 |
|---|---|---|---|---|
| H_r | H North / 0 | Reconfigurable，0 LowWall | 未连，true | 出生 |
| K_r | K North / 0 | Reconfigurable，0 LowWall | 未连，true | H 西窗 CLAIM 或入 K |
| X_r | X North / 0 | Reconfigurable，0 LowWall | 未连，false；Plate_K | H 东窗 CLAIM 或入 X |

三间各仅一门，因此无同房间自环可接。连接始终按替换语义；未供电 X_r 可以被 CONNECT，穿越仍需板持续供电。

### 3.4 视线表

| 观察 | 结果 | 世界眼位、方向与样本率 |
|---|---|---|
| H→K_r | **CLAIM visible，必需** | (−3.64,1.65,−1.64)，(−0.8423,−0.1357,0.5216)，9.61% |
| H→X_r | **CLAIM visible，必需** | (−3.14,1.65,−3.64)，(0.8975,−0.0837,0.4331)，10.08% |
| K→H_r | CLAIM visible，可恢复接线 | (−15.14,1.65,−3.64)，(0.8975,−0.0837,0.4331)，10.08% |
| K→X_r | CLAIM 无 | 不依赖此视线；X_r 在离 H 前已发现，改连替代解仍成立 |
| H→K 板面 | 静态站立射线清晰、穿玻璃 | 眼 (−3.36,1.65,0.5)，目标 (−12,0.025,0.5)，solid=false / membrane=false / glass=true |

两条必需射线眼位都在平地；H 的初始箱子在 z=1.5，不遮这些射线。基准 warnings=[]，没有 AMBIGUOUS 接线。主解前应先看两侧窗；不把“跟进 K 后才想发现 X”写成必需流程。

### 3.5 初始状态与箱位

出生 `(2,0,−2)`，朝西，先看 K。箱底 H `(0,0,1.5)`；所有门未连接，只有 X_r 断电。

| spot | 房间、箱心 | 用途 |
|---|---|---|
| H_store（start） | H (0,0.5,1.5) | 初始送箱侧 |
| H_exit / H_clear | H (0,0.5,3.49) / (0,0.5,2.49) | 箱子退回 H 的出口/nudge 点 |
| K_exit / K_clear | K (0,0.5,3.49) / (0,0.5,2.49) | 初次投递出口/nudge 点 |
| K_plate | K (0,0.5,0.5) | 唯一 Plate_K 点 |

普通边：H_store↔H_clear↔H_exit；K_exit↔K_clear↔K_plate。via：H_store/H_clear→H_r、K_clear→K_r。K_plate 没有直接 via：从板到北门必须先推离板，X_r 随即断电，不能把“仍在板上”的电源快照用于把同一只箱子送进 X。也没有把 K_plate 当门口落点。

### 3.6 主解（概念演示线，7 步）

1. 在 H 两侧窗发现 K_r/X_r，`connect H_r K_r`。
2. `box-via Box_01 H_r->K_r`，沿 +Z 送箱；K_exit 在目标出口盒内，玩家留 H。
3. `traverse H_r->K_r`；跟进使箱子 nudge 至 K_clear。
4. `box Box_01 K_clear->K_plate`；沿 −Z 推 1.99 m，板亮、X_r 通电。
5. `traverse K_r->H_r`；箱子不动。
6. `connect H_r X_r`；H↔K 拆掉，K 密封，Box_01 仍为 K_plate，X_r 仍通电。隔窗确认。
7. `traverse H_r->X_r`，走上中央 Goal。

已用 replay 逐步检查 accepted；第 4–7 步的 box 均为 K_plate，改连后仍在 powered 集合中的 X_r 使出口可走。熟手 1.5–2.5、首次 3–5 分钟预算，等试玩复核。

### 3.7 替代解、错误路线与死局边界

两条最短解均 6 步，精确序列：

```text
#1 connect H_r K_r | box-via Box_01 H_r->K_r | traverse H_r->K_r |
   connect K_r X_r | box Box_01 K_clear->K_plate | traverse K_r->X_r
#2 connect H_r K_r | box-via Box_01 H_r->K_r | traverse H_r->K_r |
   box Box_01 K_clear->K_plate | connect K_r X_r | traverse K_r->X_r
```

第一条先接线后通电，第二条先通电后接线。都体现旧连接断开时箱子仍在 K；不能把第一个正确顺序写成错误路线。

| 尝试 | 后果与恢复 | frontier |
|---|---|---|
| 开局 H_r 先接 X_r | 允许接线，但 X_r 未供电，人箱过不去；改接 K_r | 非致命 |
| 人先到 K，箱子留 H | K_r 恒通电，改回 H_r 即可取箱；H_r 已在出生发现 | 非致命 |
| 箱子进 K 后先断开 | 可改回 K_r，跟进继续推；箱子未被拉回 | 非致命 |
| 箱子推离 K 板 | X_r 断电；K 内随时可把箱子推回板 | 非致命 |
| 从 K 退箱回 H | 先到 K_clear 重新武装，回 H 后可再次送 K | 非致命 |
| 全部 live→dead 转移 | **空集**；dead=0，frontier=[]，没有借 Reset 逃出 K | 无致命入口 |

### 3.8 forbid 与状态不变量证明

基准 **6 最短步 / 2 最短解 / 59 状态 / 0 死状态**，complete=true。`--forbid box-via:K_r` 无解（27 状态、27 死状态）；`--forbid connect` 无解（5 状态、5 死状态）。前者证明必须送箱进 K，后者证明必须改连；单禁 H_r/X_r 这对不能证明连接必要，因为 K_r/X_r 替代解合法。

另遍历全部 2 个 Goal 状态：均 `boxes=('K_plate',)`，且 H_r↔K_r 已不在 links。X 的唯一红门须占用 H_r 或 K_r，因此完成时必定拆掉送箱旧连接，箱子却仍压板；这条不变量与 7 步 replay 共同证明签名转折。Reset replay 精确恢复初始状态，未把 reset 加入默认 BFS。

### 3.9 教学要点与所需系统

门膜换接与窗内不动的箱子同时可见；板灯持续亮给出因果反馈。所需系统都是已有的 CONNECT 替换、注视发现、物体墙门穿越、Floor Tray、跨房供电、nudge、Goal、Reset；不需要额外连接锁或一次性触发器。

### 3.10 机器人测试要点

- 主解前站在 H 的两处 CLAIM 眼位分别发现 K_r/X_r，扫描器应同时列出；不能依赖 K→X 的隐藏视线。重置后应恢复“只有 H 本房门已发现”的快照，再次注视仍能发现 K/X。
- H 送箱路线 x=0、从 z=1.5 向 +Z，无障碍；K 出口瞬间理想箱心 `(0,0.5,3.49)` 在 K_r 出口盒内。玩家跟进 nudge 至 z=2.49；再沿 −Z 1.99 m 到 z=0.5，箱体完整落板。
- K 板与 K_r 触发区留开；不能把板贴回 z≈3.49 去省步。玩家改连时在源门内侧交互位置，箱子在深处板上，不占源门或 X_r 出口盒。
- 第 6 步改连后拍连接图、K 箱体房间归属和 Plate_K/Socket_X_r 电源；至少再等压板 debounce 后仍亮。隔窗看箱子不动，确认不是瞬时残留电。
- 两条 6 步替代解都跑；尤其先连 K_r/X_r、再推箱压板应成功。箱子从 K_plate 向北推离时先断电，不能利用同帧快照把箱子送进 X 后困住玩家；这项时序是连续物理最需复核的边界之一。
- 在未连、箱子 K_exit、K_plate 且 H↔X 已连时分别 Reset；恢复箱子 H 原位、所有连接清空、X_r 断电、开局发现快照。门槛接触的离地一两帧不算失败，需等待落稳再验位置。

## 4. 复现、校验与交付边界

### 4.1 官方 CLI 命令与结果

从仓库根目录运行（`/opt/miniconda3/bin/python3` 已有 numpy）。退出码 3 表示至少一个 forbid 无解，是预期证据，不是输入错误；只跑基准时退出码 0。`--max-solutions` 只截断列举，不截断穷举和精确计数。

```sh
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 Tools/LevelSolver/solve.py Documentation/GDD/c2/Level_C2_T1_Parcel.json --forbid box-via:S_store --json /tmp/Level_C2_T1_Parcel.proof.json
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 Tools/LevelSolver/solve.py Documentation/GDD/c2/Level_C2_T2_Chute.json --forbid box-via:U_h1 --forbid box-via:V_h2 --forbid box --max-solutions 2 --json /tmp/Level_C2_T2_Chute.proof.json
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 Tools/LevelSolver/solve.py Documentation/GDD/c2/Level_C2_T3_Handoff.json --forbid box-via:K_r --forbid connect --json /tmp/Level_C2_T3_Handoff.proof.json
```

| 关 | 房间数 | 最短步数 | 最短解数 | 可达状态数 | 死状态数 | frontier |
|---|---:|---:|---:|---:|---:|---|
| T1 PARCEL | 3 | 6 | 1 | 42 | 0 | [] |
| T2 CHUTE | 5 | 3 | 1 | 278 | 0 | [] |
| T3 HANDOFF | 3 | 6（演示主线 7） | 2 | 59 | 0 | [] |

### 4.2 T2 组合禁令与 T3 不变量的补充复现

CLI 的两个 `--forbid` 独立运行，缺少组合禁令语法。复现命令是 §4.1 T2 命令；期望若有组合模式，应同时去掉 U_h1/V_h2 的全部箱子穿越，得到无解；实际该 CLI 分别给两次可解结果。这里按文档约定使用现有接口组合谓词，不修改求解器、不引入新搜索规则：

```sh
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 - <<'PY'
import sys
sys.path.insert(0, 'Tools/LevelSolver')
from solve import Level, parse_forbid
from solver_analysis import explore
l = Level('Documentation/GDD/c2/Level_C2_T2_Chute.json')
predicates = [parse_forbid('box-via:'+s, l) for s in ['U_h1', 'V_h2']]
class BothChutesForbidden:
    goal = l.goal
    initial = l.initial
    def moves(self, state):
        return l.ch2.transitions(state, lambda m: any(p(m) for p in predicates))[0]
start, order, succ, dist, back = explore(BothChutesForbidden())
print('complete=True', 'solvable='+str(start in back), 'states='+str(len(order)),
      'dead='+str(len(order)-len(back)))
assert start not in back
l = Level('Documentation/GDD/c2/Level_C2_T3_Handoff.json')
start, order, succ, dist, back = explore(l)
goals = [s for s in order if s.room == l.goal]
assert goals and all(s.boxes == ('K_plate',) and
    ('Socket_H_r', 'Socket_K_r') not in s.links for s in goals)
print('T3 goal states:', len(goals), 'all K_plate; all delivery links replaced')
PY
```

结果：`complete=True solvable=False states=151 dead=151`；T3 `goal states: 2`，断言均通过。工具本体没有改动；未发现阻断这三关证明的求解器 bug。

### 4.3 视线复现

T3 必需门 CLAIM 见证及 T2/T3 板面观察可用以下命令复现。膜保持密封，玻璃不挡视线；`ray_hits` 不把箱子当观察证据，所列板面是空板准备阶段。

```sh
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 - <<'PY'
import sys, numpy as np
sys.path.insert(0, 'Tools/LevelSolver')
from physical_model import LevelModel
m = LevelModel('Documentation/GDD/c2/Level_C2_T3_Handoff.json')
for sid in ['Socket_K_r', 'Socket_X_r']:
    ok, witness = m.visible(m.by_id['Room_H'], m.doors[sid], False, True)
    print(sid, ok, witness)
    assert ok
for level, eye, target in [
    ('Level_C2_T2_Chute', [10.36,5.65,1.5], [0,.025,.9]),
    ('Level_C2_T2_Chute', [3.36,5.65,1.5], [14,.025,.9]),
    ('Level_C2_T3_Handoff', [-3.36,1.65,.5], [-12,.025,.5])]:
    m = LevelModel('Documentation/GDD/c2/'+level+'.json')
    o = np.array([eye]); d = np.array([target])-o
    length = np.linalg.norm(d, axis=1)
    solid, membrane, glass = m.ray_hits(o, d/length[:,None], length-.025)
    print(level, bool(solid[0]), bool(membrane[0]), bool(glass[0]))
    assert not solid[0] and not membrane[0] and glass[0]
PY
```

### 4.4 数据校验与未验证项

```sh
PYTHONDONTWRITEBYTECODE=1 /opt/miniconda3/bin/python3 Tools/LevelSolver/check_level_json.py Documentation/GDD/c2/Level_C2_T1_Parcel.json Documentation/GDD/c2/Level_C2_T2_Chute.json Documentation/GDD/c2/Level_C2_T3_Handoff.json
```

三关均 OK；旧检查器的 `Level has objects (boxes): not part of wing B` 只是 C1B 定位遗留警告，不是本章错误。另逐项对照 `LevelLayout.Validate`：唯一 room/socket/object/plate ID；正尺寸；重力轴；固定房封顶；门窗含框适配、同面互斥；每板 ≤1 舱口；连接存在且无重复占端；Tray 全部在室内且不碰门触发区；初始箱体在室内且不碰 fixture；供电目标存在；Goal 正尺寸、位于非旋转房且在室内；提示动词启用。省略的 sun/maxActiveFolds/cuts 使用合法默认值；没有被忽略的非默认通行规则。AABB 另查三只 Tray 的完整包围盒、门的 0.8 m 触发区、初始箱体与房间外包围盒，均通过。

未执行 C# Validate、Unity 碰撞、生成、构建和计时。机器人优先验：**T2 有箱/无箱天花板到达后的安全落地、0.8 m 返程跳门与 1.6 m 高门槛离开；T3 推离压板与改连的逐帧供电；各墙门的 nudge、再武装与连续推偏恢复。** 所有旋转相关公共夹具按实际姿态算地面高度，本组本身禁止旋转。不增加资产、运行时代码或额外测试文件；机器人要点作为 lead 下一轮验收清单。
