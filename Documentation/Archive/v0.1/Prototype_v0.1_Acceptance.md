# NULL SPACE — 首个原型 v0.1 验收记录

| 字段 | 内容 |
|---|---|
| 对象 | `Prototype_01`（THE FIRST ANOMALY，GDD v1.1 §4），Sprint 4 |
| 日期 | 2026-11-04 |
| 验收人 | AI（自动化验证）；人工试玩待做，见 `Documentation/Archive/v0.1/Playtest/Playtest_Kit_v0.1.md` |
| 构建 | `Builds/macOS/NullSpace.app`（Universal，Mono，115.1 MB，0 errors），Unity 6000.3.28f1 |
| 测试 | 批处理 EditMode **92 / 92 通过**，PlayMode **44 / 44 通过**（`--filter NullSpace`，结果在 `TestResults/`） |
| 构建通关 | `-autoplay` 在构建版本里按 §4.7 主解走完全程并 Reset：**PASS**（12.8 s），Player.log 无 error / exception / warning |

判定：**通过** = 有自动化证据；**通过（待人工）** = 自动化通过，但手感、可读性要靠试玩确认；**未通过** = 有缺口。

## GDD 9.5 首个原型验收清单

| # | 验收项（v1.1 修订后的表述） | 结果 | 证据 | 备注 |
|---|---|---|---|---|
| 1 | macOS 上可以正常启动并进入 Prototype_01 | **通过** | 构建默认场景（Build Settings 按字母序，`level0` = Prototype_01）；普通启动 20 s，Player.log 29 行、0 错误；`-autoplay` 运行在构建内完成通关 | 第一次构建时 `level0` 损坏、启动即崩溃，原因是主工程的 `Library` 缓存脏了（见下方"构建事故"）。清掉缓存重建后正常 |
| 2 | 第一人称移动、鼠标视角和交互正常 | **通过（待人工）** | `PlayerMovementTests`（WASD、手柄摇杆、鼠标视角、跳跃、台阶、E 交互）；原型测试全程用模拟键盘操作 | 构建里的真人键鼠手感还需试玩确认。上台阶的前向跳变已在镜头层消除（Issue #1） |
| 3 | 扫描器可以识别 DoorSocket | **通过** | `Tab_TogglesScannerWithRoomSocketsAndLinks`；主解测试：隔窗发现 C_01 后扫描器列出 `C_01 … SEALED`；陷阱 3 测试：旋转后扫描器显示 `B_02 RED WALL … SEALED`；截图 `Screenshots/s4_scanner.png`（表格列对齐） | 扫描器改为固定列宽表格，不再依赖等宽字体 |
| 4 | Room 可以准确旋转 90°，连续旋转四次恢复初始状态 | **通过** | EditMode `FourCommittedTurns_ReturnToInitialPose(±1)`、`RoomB_FourPoses_MatchTheSection45Table`（四个姿态的门类别/门槛与 §4.5 一致，第四次回到 0）；PlayMode 陷阱 1 实际经历 −90° → 0° → +90° | |
| 5 | 玩家位置、朝向和速度在旋转后**在世界系中保持不变，并正确站上或落到新地面**（§1.7 修订） | **通过** | 主解测试：旋转前后脚的位置差 < 0.05 m、仍着地；`RoomRotationPlayTests`（Stasis、视角、站上新地面） | |
| 6 | 至少两个轴向的局部重力状态（修订为"同一重力下，至少两个房间局部的下方向"，§4.10） | **通过** | `LocalDown_FollowsTheTurnWhileGravityStays`；Room B 在 0°/+90°/180°/−90° 下"地板"分别是四个不同的面（§4.5 测试）；另外 6 轴玩家重力（Q2 = b）有 `PlayerMovementTests` 墙面行走测试 | 原型内容只用世界向下的重力（按 Q2） |
| 7 | DoorConnection 可以正确修改 RoomGraph | **通过** | `RoomGraphTests`（替换语义、拒绝不改图、Snapshot/Restore）；主解按键 CONNECT B_02 → C_01；陷阱 2：从固定门 B_01 发起被拒（"FIXED DOOR: CANNOT BE RECONFIGURED"），图不变，B_01 也不会出现在目标列表 | |
| 8 | 穿越门后玩家出现在目标门正确一侧，方向正确 | **通过** | `DoorTraversalSolverTests`（§2.5 每种组合）；`ConnectTraversalPlayTests`；原型：A→B 面朝北、B→C 兼容穿越进入 C、180° 地舱口→墙门（不兼容，速度 ≤ 6 m/s）、陷阱 1 地舱口→A_01 | |
| 9 | 玩家可以完成 Room A → Room B → Room C 的谜题 | **通过** | `MainSolution_ByInput_...`（全程键盘，含隔窗发现、Tab、C、Q、R）；`Alternative_TwoTurnsTo180_...`；陷阱 1、3 也都继续走到通关（验证"不按顺序也能解"，GDD 3.7）；构建内 `-autoplay` PASS | |
| 10 | Reset Puzzle 可以恢复初始房间状态、连接关系和出生点 | **通过** | 每个原型测试结束都 Reset 后断言起始状态（B 回到 0°、壳位姿、A_01↔B_01、B_02/C_01 密封、发现状态、出生点、朝向、重力、俯仰）；暂停菜单 Reset；旋转中请求 Reset 会等旋转结束；完成画面"再玩一次" | 按键 Backspace / 手柄 L3 / 暂停菜单 |
| 11 | 无明显卡墙、掉出地图或无法恢复的状态 | **通过（待人工）** | §4.8 四条错误路线都验证了"走不通但还能动"（`AssertCanMove`）且可 Reset；陷阱 1 的完整自救路线测试通过；穿门后的重叠检查（`AssertNoOverlap`）在 Sprint 3 测试里；掉出关卡有 `PlayerRespawn` 兜底 | 自动化只覆盖设计内的路线；随意乱走的边角要靠试玩发现 |
| 12 | 可以构建独立运行的 macOS 版本 | **通过** | `unity build … BuildMacOS`：Succeeded，0 errors；构建内通关 PASS | Windows 构建未在 Windows 机器实测（Issue #9） |

## GDD 9.4 Definition of Done

| 项 | 结果 |
|---|---|
| 目标 Mac 上可运行，不依赖 Editor 特殊状态 | 通过（独立构建 + `-autoplay`） |
| 关键逻辑有明确的输入、输出和失败处理 | 通过：Reset 在旋转/穿门中延后执行、不留半状态；拒绝都有 HUD 文字和图标 |
| 核心空间数学有 EditMode 单测 | 通过：新增窗户求解、§4.5 四姿态表、`ResetPose` |
| PlayMode 覆盖真实操作流程 | 通过：机器人玩家主解 + 替代解 + 4 条错误路线 + 暂停菜单 + 构建 autoplay |
| 已知问题记录在 Issue | `Documentation/Issues.md`（仓库无远端，暂记在文件里） |

## 构建事故（已解决）

第一次 Sprint 4 构建报 "Succeeded" 但有 10937 条 `TypeDB: Class '…' was already registered`。生成的 `level0` 损坏，构建版本启动即崩溃（`level0 is corrupted … Position out of bounds`，macOS 弹出"NULL SPACE quit unexpectedly"）。

- 排查：清掉设置改动、`Library/Bee`、`Library/PlayerDataCache` 都无效。把**同一份 Assets** 放到一个干净 Library 的 git worktree 里构建，结果 0 errors。所以原因是主工程 `Library` 的缓存状态，不是代码。
- 处理：把主工程的 `Library` 移到 `Library.stale-sprint4`（未删除），重新导入后构建 0 errors。但第一次导入直接用的是 `unity build`，之后的 `unity test` 出现 URP / ShaderGraph 编辑器程序集丢失（CLAUDE.md 已记录的同类问题）。于是把它也移到 `Library.broken-reimport`，按"先跑生成器、再测试、再构建"的顺序重新导入：EditMode 92/92、PlayMode 44/44、构建 0 errors、构建内通关 PASS（12.5 s），Player.log 0 条 error。
- 防护：`BuildScript` 现在把 `totalErrors > 0` 当失败（退出码 1）。
- 教训（已写入 CLAUDE.md 已知坑）：构建报告里 `totalErrors` 不为 0 时，即使 `Succeeded` 也要当失败处理，必须实际启动一次构建版本看 Player.log。

## 未覆盖 / 需要人工

- 修订案 §7 假设 1–5（晕动、"世界不动房间转"的理解、竖井速度手感、正方形门辨识度、轴带宽度）：见试玩包。
- GDD 1.6 第 1、2 条（无需口头解释即可理解；靠推理而不是乱试）：只能靠试玩验证。
