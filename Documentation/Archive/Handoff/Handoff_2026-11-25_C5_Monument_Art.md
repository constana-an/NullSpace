# 交接 2026-11-25：第 5 章整关套 Boullée 美术（`Level_C5_Monument`）

给新开的会话（以下称"美术会话"）。用户指挥、试玩、做决定；美术会话自己开发、自己验证。回复用户一律中文。

## 0. 先读

1. `CLAUDE.md`（全部规矩；尤其"并行开发的文件归属"、"已知坑"、命令）。
2. `Documentation/ArtBible/Chapter5_Boullee_Direction.md`：§1 管线、§2 烘焙 vs 实时、§18.4 **比例经验**（影桥厅不像泳池的六条）、§19.5 / §20 遗留与性能。
3. `Documentation/GDD/c5/Level_C5_Concept_v0.1.md` §11（各区对应哪张概念图）+ `Screenshots/ch5_concept/`（概念图 2 长廊、4 穹顶夜、5 衣冠冢球、6 图书馆、7 立面黄昏、8 暗厅）。
4. `Documentation/GDD/c5/Level_C5_Monument_v0.2_Master.md`（总图；§"风险" M2 方玩法盒 + 圆美术、M3 大空间帧时）和 `zones/Zone_{S,H,W,E,D,N}_v0.1.md`（每区的玩法与复核）。
5. `Documentation/Architecture/Ch5_Mechanics_Contract.md` §7.1（Blender 优先）+ `Ch5_Mirror_Continuous_Amendment.md`（镜子现在连续转动）。
6. `Documentation/Handoff/Handoff_2026-11-25.md` §6（美术线合并进 main 时的跨线改动）。

## 1. 现状（2026-11-25，main = origin/main = `c95f8f1`，已推送）

- `ch5-art`（A1–A15）已合并进 main（`7a94581`），美术线冻结，**之后的美术改动都在 main 系上做**。合并后画面核对：26 个机位与合并前一致（`Screenshots/ch5_beauty/merge_check/`）。
- 风格 `Boullee_v1` 只登记了两个样板：`Data/Styles/LevelStyles.json` 里 `Sandbox_Boullee_01`、`Sandbox_Boullee_02`。
- `Level_C5_Monument` 在 `Resources/Chapters.json` 的 ch5 里，**风格 = `Greybox`**。整关验证：构建内整链 autoplay 30/30 PASS（本关 364 s）。
- 编译器支持的房间形体（`Data/Styles/BoulleeRooms.json` 的 `form`）：`box`、`domeHall`（星空穹顶圆厅 + 圆形基座碰撞块 `plinth_blocks.py`）、`pitHall`（影桥厅：巨柱式 + 藻井筒拱，A13–A15）。
- `compile_level.sh` 缺省编译**所有不可旋转的房间**；编译输入哈希 = 关卡 JSON 全文 + roomId + 编译脚本 + `BoulleeRooms.json`，任何一项变了该房间报 `[BoulleeLevelStyle] … STALE` 并**回落灰盒**（玩法不受影响）。关卡线一改 `Level_C5_Monument.json`，所有编译房间都会过期，要重编。

## 2. 整关的 23 间房（玩法盒尺寸 x×y×z，m）

| 区 | 房间 | 尺寸 | 特殊 | 概念图 / 可能的形体 |
|---|---|---|---|---|
| S 入口 | S1 | 14×16×28 | **无顶**（室外台阶 / 立面） | 7 立面；新形体 |
|  | S2 / S3 / S4 | 12×6×12 / 4×9×24 / 9×7×10 | S 区影子桥、F_S1 立石 | box / pitHall 变体 |
| H 中枢 | H1 | 32×26×32 | 穹顶厅、镜子 M_H（wideRange） | 4；domeHall（样板 `Sandbox_Boullee_02` Room_H） |
| W 图书馆 | W1 | 20×7×9 | 连廊 | 2 拱顶长廊 |
|  | W2 | **80×16×30** | 图书馆、F_W1 书架 | 6；新形体 |
|  | W3 | 8×8×8 | **可旋转** | 编译器不支持，保持灰盒 / 实时外观 |
|  | W4 | 6×4×6 | 小间 | box |
| E 庭院 | E1 | 20×7×9 | 连廊 | 2 |
|  | E2 / E3 / E4 | 8×6×8 | **可缩放**（立方体墓亭） | 契约 §11：不烘焙，实时光 |
|  | E5 | 10×6×10 |  | box |
| D 暗厅 | D1 | 8×**23**×8 | 竖井 | 8 |
|  | D2 | 30×9×30 | 暗厅、镜子 M_D、0.8 m 石缝 + 4.75 m 墩柱 | 8；pitHall 经验 |
|  | D3 | 6×4×6 |  | box |
| N 衣冠冢 | N1 / N2 / N3 | 9×7×8 | 三道锁门（供电 = 三翼完成） | box |
|  | N4 | 8×6×8 | **可缩放** | 实时 |
|  | N5 | **40×40×40** | 衣冠冢球、F_N 星孔碎片在门楣石 / 檐口 | 5；新形体（球壳） |
|  | N6 | 6×4×6 |  | box |

关卡还有：`sun`（一个，接近天顶 (−0.05,−1,0.18)）、`mirrors`（H / D / N 三面）、`shadowSurfaces`、`pits`、`casters`、`figures`（视角对齐的碎片）、`culling: true`。

## 3. 硬约束（违反就是回归）

1. **不改关卡 JSON、不改碰撞**。关卡 JSON 归关卡线（`Tools/LevelSolver/gen_c5_monument.py` 生成）。需要改玩法数据时写清理由交给 lead / 用户。外观层**不加碰撞体**（`PresentationContractTests`）。用指纹证明：`LevelSceneFingerprint.GenerateAndDumpBatch -fingerprintOut <dir>`，`Level_C5_Monument` 的 `Collision/` 行必须与改动前逐字节相同，其他场景全部不变。
2. **视角对齐（figures）不能被美术破坏**：碎片的外观可以做，但美术外壳 / 装饰**不得遮挡**任何 figure 从眼点看过去的视线，也不得新造"远处就拼上"的意外对齐（关卡线已把 F_N 3080 → 0、F_W1 168 → 0、F_S1 405 → 6，判据见总图"第二轮"）。加了大件装饰后跑一次意外对齐检查（问 lead 命令或看 `Tools/LevelSolver/README.md`）。
3. **影子桥 / 光规则**：影子面的形状由玩法层算（`ShadowSurfaceModel`），美术只能读同一张遮罩、不能改形状；镜子光路（天窗 → 镜子 → 影子）在画面里要读得出（§18.4 第 4 条：只留一条日光，不加第二道光抢桥）。
4. **可缩放房间（E2–E4、N4）和可旋转房间（W3）**：编译器不支持，按契约 §11 用实时光 / 灰盒升级外观，不烘焙。四周 ×2 包络里不放美术件。
5. **门洞背后空间**（Issue #43）：美术件不得进入门洞外的通行空间。
6. 第 1 节里的"比例经验"（§18.4）：大厅不做连续水平线脚的坑口、竖向元素穿过坑口、顶比墙高一个量级且有曲面、坑底不补光。

## 4. 建议做法（先给用户一份计划，用户点头后再大做）

- **阶段 0 审计（不动代码）**：逐房间判断能用现有形体（box / domeHall / pitHall）直接编、要参数调、要新形体（S1 立面、W2 图书馆、N5 球壳、D1 竖井、长廊）。先试编一间 box 房间看管线在整关上能不能跑通（玩法盒尺寸、门的数量、舱口、多窗）。列出给用户的决定点：先做哪几区、新形体的取舍、大空间的帧时目标。
- **登记风格**：`LevelStyles.json` 加 `Level_C5_Monument → Boullee_v1`（Chapters.json 的 ch5 style 也要对应改；先确认"整关登记、未编译的房间回落灰盒"是否成立——缺资产与 STALE 是否同样回落，要看 `BoulleeLevelStyle` 实现并在 Editor 里看一眼）。
- **推荐顺序**：H（有样板）→ D（pitHall 经验最多）→ 两条连廊 + 小房间（box）→ S / W / N 新形体 → E / N4 / W3 实时外观。每区一轮：编译 → Editor 截图 → 只读评审 subagent → 给用户看对比图。
- **性能**：M3 Air（无风扇、会降频）。验收口径：开垂直同步 60 帧、p95 ≤ 17.7 ms、无 30 帧长帧。80 m 图书馆、40 m 球、32 m 穹顶都要在构建内 `-tour shots … -frametimes` 量（Development 构建，输出到自己的 `--output-path`，别覆盖 `Builds/macOS`）。SSAO 已全局关（用户定）。

## 5. 协作规矩（本机同时有别的会话）

- **建议在自己的 worktree 工作**：`git worktree add -b c5-monument-art ../NullSpace-c5-monument-art main`（第一次导入先跑生成器 `GenerateAllBatch`，见 CLAUDE.md 已知坑）。收尾时 rebase 到 main、本线测试全绿后由 lead 合并。
- **Unity 互斥**：跑测试用 `Tools/verify.sh`（带锁、自动排队）；直接开 Editor / 跑构建前确认没有别的 Unity 进程在同一工程（`pgrep -fl "^/Applications/Unity/Hub/Editor/.*Unity"`）。Blender 编译器自带 `BLENDER_LOCK`。
- **占屏 / 帧时测量**要先问用户（或 lead）"可以测"再跑，用户离开电脑、开盖、插电；合盖用电池会睡眠，`caffeinate` 拦不住。
- **全量 PlayMode 会放声音 5–10 分钟**，开跑前告诉用户。
- **并行中的改动**：清理镜子旧的 `yawSteps` 离散路径（改了 `Rendering/BoulleeMirrorArt.cs`、`BoulleeMirrorLight.cs`、`MirrorController` 等）已在 main 上完成（`4239583`，2026-11-25 验收），美术会话从当前 main 开分支即可。
- 提交：逐个路径 `git add`，**不要 `git add -A`**；提交信息说明目的，结尾 `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`；**不推送**（用户点头才推）。
- 用户的规矩：美术 Blender 优先（建模、UV、贴图、烘焙都在 Blender），Unity 只做玩法和实时光；给用户看的图必须是引擎内带光影的渲染；不用百分比自评；不改系统设置。
- 文档：每轮写进 `Chapter5_Boullee_Direction.md` 新节（§21 起），被打断前把进度写进去。
