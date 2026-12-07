# C1-F1 第 1 章外观交接

> 实机截图已核对。针对新版 B1 的最终碰撞和 PlayMode 验收见下。

| 关卡 | 外观改动 | 保护的玩法与构图 |
| --- | --- | --- |
| 1-F | 暖石板和花园土色面替换楼顶条纹；基座、檐线与压顶分层；小屋改用与地面版一致的暗红双坡屋盖；庭院栏杆、新立门外框、外立面顶门外框和两段窄光带。 | 保留门膜、原通行位置和游戏主运镜；没有新增碰撞。 |
| 1-B1 | 滑道侧墙采用沿 X 轴排列的肋板和灯；U 窗内缘、压板导线用同一暖色提示。 | 窗保持透空，箱子飞行轴不被白色框件切断；舱口和压板保持原尺寸／位置。 |
| 1-A2 | 复用两面楼层牌及台阶件，楼梯件 Z 向加宽 2 倍；低挡沿换成深色石芯和窄铜嵌条；压板间、维修间、出口间加沿墙构件。 | 门牌不烘字；通行规则和挡箱子高度不变。 |
| 1-02 | 庭院立门外框、压顶和密竖栏；大厅提高间接光，不改原几何。 | 直杆不画成梯子，保留生成的围栏碰撞；保留原小屋取景。 |
| 1-09 | 三楼立门套、石门槛与铜嵌条。 | 不扩大受碰撞约束的踏步；从出生点检查立门和楼层牌无遮挡。 |

## 审图与实机
- 固定机位：`Screenshots/art_shots/c1_f1/final/` 共 28 组三联。B1 补灯后的取景另见 `Screenshots/art_shots/c1_f1/b1_recheck/`；其静态“改前”是最初的留档阶段，比较中包含 lead 后续 B1 玩法迭代，不把它归为美术修改。
- `Screenshots/art_shots/c1_f1/live/b1_01_on_plate_hatch_opens.jpg` 到 `b1_06_landed_on_plateE.jpg`：实际 Unity 运行截图。推荐看 `b1_03_box_mid_window.jpg`；另有对应箱子世界位置与窗内投影的 `b1_flight_log.txt`。
- 同目录 `ending_01_roof_yard.jpg`、`ending_02_rise.jpg`、`ending_05_title.jpg` 来自实际结局流程，最后一张有原版标题及选择按钮；院子和红屋盖均可辨认。未把静帧相机当作实机。
- 原暖灰石铺地已替换。旧 `Y_RivenPavers` 配方含偏青色 `#788F90/#879D9E/#95A8A7`，新版改暖石；三张旧机位未复现报告中的独立青块，不能精确确认那一块的来源。移除另外一层生成窗纹只隐藏装饰渲染，不隐藏碰撞。

## 技术验收
- Blender：22 个新 FBX、8,652 三角面，单件最高 1,188。1-F 4,620；1-02 2,548；1-09 556；1-A2 新件 1,308，复用台阶另计；1-B1 2,120。源文件与 QA 在 `Tools/Blender/ch1_redo/C1_F1_NewBeats/`；纹理自制，无新增外部素材。
- B1 运行于 lead 已提交到 main 的 `0191b250` 配置。关卡 JSON、自动通路代码和 PlayMode 测试与该提交完全相同，不属于本轮美术改动。复制主线之后，重新以同一新版 B1 比较碰撞。
- 新版 lead `0191b250` 对照：91 场景、13,381 行碰撞逐行相同；五关烘焙无 STALE。
- `Tools/verify.sh auto`：4,501 EditMode 通过；793 PlayMode 通过、105 跳过、0 失败；solver 200 通过、2 跳过、0 失败。
- 新版 B1 再跑 `LevelC1M.*PlayTests|Level06PlayTests|ExteriorArtPlayTests`：35 通过、0 失败，1 个因为默认层级跳过。随后带 Exhaustive 的第一章定向复测 72/72 通过、无跳过，覆盖同一条用例。
- `git diff --cached --check`、`python3 Tools/art_check.py --staged` 检查通过。
- 不需要 lead 改碰撞或关卡数据；如需把分支合入更新的主线，按照 lead 工作流处理。本次不推送、不合并。

## 收尾验收（2026-12-07，lead 的后台子代理接手）

### 0. 基线问题：1-B1 关卡数据（代理定）
- 分支 `art/c1-f1` 从 main `2e323524` 切出，而 1-B1 的玩法重做（压板 Tray_U 开舱口、箱子沿滑道 C 横飞过窗）在 main 的下一个提交 `0191b250`。本包的 1-B1 件（`SM_C1F1_TrayCompass` 正好套在新 Tray_U 上，`ChuteNorth/South` 让开 C 的东西两端舱口）是按新布局做的，但分支里还是旧 JSON，旧烘焙也是按旧 JSON 烘的。
- 处理：先用 `git checkout 0191b250 -- …` 把 main 的 4 个文件原样取进来（`Level_C1M_B1_Dump.json`、`LevelC1MAutoplays.cs`、`LevelC1MPlayTests.cs`、brief `C1_F1_NewBeats_prompt.md`），再按新 JSON + 新件重烘 1-B1 的 6 间房。
- 收尾期间（02:58）有人在本 worktree 把分支 reset 到 `0191b250`（保留索引），03:41 又以「Finish the Chapter One ending and new beats art」提交了 `20c8c5a6`：内容就是本代理暂存的那一套（加旧版 HANDOFF 草稿），已逐文件核对，与工作区只差本节 HANDOFF 和纯空白 `.meta`。不是本代理做的；当时本 worktree 没有其他进程在跑。
- 结果：分支现在基于 `0191b250`，上面那 4 个文件与 main 一致；1-B1 烘焙是在 `0191b250` 之上的后续改动，合并时不冲突。

### 1. 碰撞对比（LevelSceneFingerprint，只比 `/Collision/` 行）
- 放件后、B1 数据更新前：before vs after，91 个场景 13389 行完全一致（`Logs/c1_f1_bake_and_final.log`）。
- B1 数据更新后：after2 和旧 before 相比只有 `Level_C1M_B1_Dump` 不同（来自 main 的关卡 JSON，不是美术造成的）；after2 和 `NULLSPACE_ARTPARTS_SKIP='^C1_F1_NewBeats/'`（去掉本包所有件）相比，91 个场景 13381 行**完全一致**；碰撞行里没有任何 ArtPart / C1F1 名字。结论：本包没有加碰撞，hide 掉的生成零件碰撞都保留着。
- 生成日志 `[ArtBake] … STALE` 为 0。

### 2. 已烘房间（Art_v2 烘焙，`Art/Baked/`）
- Level_C1M_02_ShedHall：Room_HALL
- Level_C1M_A2_BoxOnly：Room_M、Room_P、Room_S、Room_X
- Level_C1M_B1_Dump：Room_C、Room_D、Room_E、Room_P、Room_U、Room_X（按 main 的新 JSON 重烘）
- Level_06_Outside、Level_C1M_09_Penrose：只有 ArtParts（Art_v2 的 ArtParts 不进烘焙输入），没有过期房间。

### 3. 回归
- `Tools/verify.sh auto`（磁盘 11 GB，自动单分片）→ 判定 `play`：EditMode 4501/4501 通过；PlayMode 共 898 项，793 通过、0 失败、105 跳过（慢档）；求解器 202 项通过；art_check 通过（331 处放置）。audit 报 1 条与本任务无关的慢测试（`LevelC6ExteriorWallsPlayTests.CourtEastWall_HoldForward_StaysInCourt` 84 s，应标 `[Exhaustive]`，属第 6 章）。
- 第 1 章慢档：`EXHAUSTIVE=FILTER='(Level0[1-6]|LevelC1|ExteriorArt)[A-Za-z0-9]*PlayTests' Tools/verify.sh play-only` → 17 个类 72/72 通过（含 LevelC1MB1PlayTests 3/3、Level06PlayTests 8/8、ExteriorArtPlayTests 2/2）。
- `python3 Tools/art_check.py --staged` 通过。

### 4. 实机画面（`Screenshots/art_shots/c1_f1/live/`）
Editor Play 模式实时运行（磁盘不够做构建，代理定）：探针 `AgentScripts/C1F1Live.cs` 挂上关卡自己的机器人 `LevelC1MB1Autoplay`，在 30 fps 固定步长下逐帧截屏；不是静态相机。逐帧轨迹在 `b1_flight_log.txt`。
- `b1_01_on_plate_hatch_opens.jpg`：机器人刚站上 Tray_U，箱子开始从右侧舱口 U_h1 下落（此刻箱子在画面外右侧，这是设计机位：站压板就面朝窗）。
- `b1_02_box_enters_east.jpg`：箱子从 C 的东端进入，出现在窗右沿。
- `b1_03_box_mid_window.jpg`：箱子水平飞到窗中部，背后是新的肋板和暖灯，没有白色框件切过飞行轴（只有 U 原有的两根深色立柱在玻璃前）。
- `b1_04_box_past_centre.jpg`：过窗中线，高度不变（全程 y 恒为 10.00）。
- `b1_05_box_exits_west.jpg`：箱子到 C 的西端（它的"地板"）出口舱口前。
- `b1_06_landed_on_plateE.jpg`：飞行结束后把玩家放到 E 里看落点：箱子停在 Plate_E 上，正上方是 E_c 舱口（Plate_E 已压下）。
- `ending_01_roof_yard.jpg` → `ending_04_overview.jpg`：06 真实结局镜头（玩家站到终点触发 EndingDirector）：楼顶院子、暗红小屋、新压顶和栏杆从高处清楚可认，没有青色块；拉远后整栋楼在画面中上。
- `ending_05_title.jpg`：标题 NULL SPACE + 统计 + 「继续第 2 章 / 主菜单」完整可见，在建筑下方，不压建筑。统计里"用时 0:04"是因为探针直接传送到终点。
- 存档：Editor 里的运行只写 `progress-editor.json`，没碰构建存档。

### 5. final 三联图审查（`Screenshots/art_shots/c1_f1/final/`，B1 另见 `final_b1_redo/`）
- 28 张逐张看过：没有新件穿模、没有挡门洞 / 压板 / 舱口。
- `final/b_*` 4 张是旧 B1 布局下拍的，**以 `final_b1_redo/` 为准**（新布局，before = 去掉本包件，after = 加上）：窗、压板（TrayCompass 罗盘框）、舱口三者同框；滑道肋板和灯按 C 的侧躺方向排开。
- 1-02 大厅 `y_hall_reverse`：地面明显提亮，右侧深色墙仍偏暗（只调了 LevelMoods，没改几何）。
- 1-09 `p_spawn_read_exit`：从出生点能读到 3F 立门的新门框；2F 楼层牌没挡住它。
- 楼顶青色来源：`EachInsideTheOther` 包的 `M_SH_CourtPaving*` / `M_SH_CourtCast`（#879D9E、#95A8A7、#788F90、#A6B5B4，偏青灰）。06 的 Room_FY 已不再放 `SM_IO_Courtyard` / `SM_C1M_YardCoping`，换成本包的 `RoofCourtGround`；实机结局帧里看不到青色。小屋仍用 `SM_IO_Shed`。

### 6. 面数（三角面，`BuildReport.json`；每件 ≤ 3000）
- 单件最大 `SM_C1F1_ChuteNorth` 1188；22 件全部 ≤ 1188。
- 按关加总（只算本包件）：Level_06_Outside 4620、Level_C1M_02_ShedHall 2548、Level_C1M_B1_Dump 2120、Level_C1M_A2_BoxOnly 1308（另复用 `SM_TR_PenroseFlights`）、Level_C1M_09_Penrose 556。都远低于每关 40000。
- 资产 QA（`AssetQA_c1_f1.json`）pass。

### 7. 没做到的 / 留给 lead
- `SM_C1F1_AccessPlaque` 已导出但没摆进关卡：1-A2 的 BOX ONLY / PLAYER ONLY 牌改用 `ArtLevelStyle.DressC1F1Access` 的网格字牌（与其他门牌同一套）。可以删或以后用。
- 1-02 大厅只调亮度，深色墙面没重做。
- 没做构建内 `-autoplay` / `-tour ending`（磁盘一度只剩 7.8 GB，构建风险大），实机画面用 Editor Play 模式代替。里程碑时请照常跑构建内验收。
- `Assets/_Project/Art/Chapter7.meta`（未跟踪）和 49 个 Unity 重导入的纯空白 `.meta` 改动不属于本任务，没提交。
- 合并：`ArtParts.json` 在 06 / 1-02 删了 `SM_C1M_YardCoping`、`SM_IO_Courtyard` 两条并在文件尾部追加了本包条目；main 之后也有别的会话在尾部追加（C6 等），合并时大概率是文本冲突，两边保留即可。分支基于 `0191b250`，B1 文件不会冲突（见 §0）。
