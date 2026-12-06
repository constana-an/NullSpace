# 雪宿 C6-B1：第三幕两条支线 8 间房（汤之仓库 A3S1 / 石灯之铃 A3S6）

分支 `art/c6-b1`（从 `art/c6-03` 3dc5bc43 切出），worktree `~/Dev/NullSpace-art-c6-back`。只做美术：没改关卡 JSON、`gen_c6_snowinn.py`、玩法代码、共享编译器（`compile_inn_*.py / ihash / igeom / ipal / iparts / compile_level.sh`）和 `SnowInnLevelStyle.cs`；`SnowInnDressing.json` 只新增 6 段（`"source": "C6-B1"`），ArtParts.json 没动。没合并、没推送。

## 做法

- 陈设源：`Tools/Blender/ch6/inn/build_b1_props.py`（可重跑）→ `props/B1_*.blend` 13 件 + 仓库地板 `B1_StoreBoards`。全部只用 ipal 色键，不发光、无文字、无门 / 障子 / 柜门样式，没有 0.7–1.3 m 方箱（桶、米俵、锅都是圆的），地面上没有方托盘 / 垫框。复用 dot 的 4 件（只读）：`Up_LowGameTable`、`Shelf_KyusuTeaTray`、`Guest_IndigoFutonFolded`、`Service_HungStrawMino`。
- 房间类型（编译器只认现有 kind，没加新的）：STOREF `service_gallery`；STORE / STOREIN / STOREK / BVEST `ice_gallery`；BHUT `bath_entry`。这三种都给顺向双色长木板（亮度差 < 10%）、分层腰墙，和两扇磨砂高窗的定向烘焙光。
- STORE 有地面舱口，编译器在有舱口时回落成榻榻米；用一张贴地 3.4 mm 的长板陈设 `B1_StoreBoards` 盖住，给托盘和舱口留了孔（托盘外缘 ±0.91、舱口 ±1.26）。
- 叙事：仓库前室 = 集汽口旁的蒸汽木管、柴墙、换鞋处；仓库 = 桶架、酒桶、米俵；内间 = 隧道顶上码放的米俵和酒桶；蛋室 = 冷铁锅、桶架、腌菜坛。小屋 = 神棚、茶角、柴墙、雪具和换鞋凳；前室 = 雪具（轮樏、菅笠、雪靴）、换鞋凳、蓑衣。
- 光：烘焙沿用编译器的方式（只烘漫反射亮度，颜色由运行时时段处理），所以「清晨冷蓝 + 低角度暖光」的色调要靠第三幕运行时的时段设置，本任务没有改它。没加运行时灯和发光件。

| 房间 | 状态 | 陈设（三角面） | 陈设合计 |
|---|---|---|---:|
| STOREF 前室 | 完成 | 柴墙 2,964、挂绳板 1,064、换鞋凳 640、席卷桶 564、腌菜坛凳 1,092、蒸汽管 748、舀子板 796 | 7,868 |
| STORE 仓库 | 完成 | 长板地 236、桶架 2,352、酒桶 1,360、米俵 792、席卷桶 564、蒸汽管 748、挂绳板 1,064、舀子板 796 | 7,912 |
| STOREIN 内间 | 完成 | 隧道顶：米俵 792、酒桶 1,360；蒸汽管 748、挂绳板 1,064、舀子板 796、腌菜坛凳 1,092 | 5,852 |
| STOREK 蛋室 | 完成 | 冷铁锅 988、桶架 2,352、舀子板 796、蒸汽管 748、腌菜坛凳 1,092 | 5,976 |
| BVEST 前室 | 完成 | 雪具挂杆 1,048、换鞋凳 640、蓑衣 2,212（复用） | 3,900 |
| BHUT 小屋 | 完成 | 神棚 940、矮几 588 + 茶器 2,160（复用）、柴墙 2,964、雪具挂杆 1,048、换鞋凳 640、叠被 1,500（复用）、席卷桶 564×2、腌菜坛凳 1,092、挂绳板 1,064 | 13,124 |
| BFRONT 前院 | 编译（庭院模式），无陈设 | 编译器对有 `footprints` 的房间走庭院模式：雪地、檐、外墙障子窗、石灯；**庭院模式不读陈设**，加不了东西 | — |
| BYARD 后院 | 编译（庭院模式），无陈设，**有重叠问题** | 同上；另外编译器在两盏脚印石灯位置画了石灯，ArtParts 里已有的 `ArtPart_LanternBody_FP_BYARD_1/2` 也在同一位置 → 两套石灯重叠（`byard_2_lantern_west` 能看到双层灯顶） | — |

## 三联图 `Screenshots/art_shots/c6_b1/final/`（基线 = 灰盒 / 本次 / 第 5 章室内全景），13 张均已打开看过

| 机位 | 说明 |
|---|---|
| storef_1_spawn_north | 东墙柴墙（高件）+ 挂绳板（草鞋、绳圈、竹篮）+ 席卷桶；窗下矮凳上腌菜坛。北门、出生点前空。窗边障子是编译器自带的窗饰。 |
| storef_2_east_to_southwest | 南门、红集汽门、集汽口 ArtPart 都清楚；南墙门上方是蒸汽木管，左下换鞋凳。 |
| store_1_south_door_north | 冰座 + 箱子、托盘、舱口、红门 STORE_01 之间全空；北墙挂件、东墙酒桶在边缘。长板地修好后不再是榻榻米。 |
| store_2_west_to_southeast | 东南角桶架 + 酒桶 + 窗下米俵组成中景组；STORE_04 冰封门和红门没有被挡。 |
| storein_1_hatch_southwest | 舱口落点看过去：隧道顶上米俵和酒桶，南墙高处蒸汽管；西墙腌菜坛凳和挂绳板；冰座、红门 STOREIN_02 清楚。 |
| storein_2_west_to_east | 冰道、隧道入口、STOREIN_03、东窗都无遮挡。 |
| storek_1_west_door_east | 冰道、托盘、红门（只过东西）全空；北墙桶架、东北冷铁锅；彩蛋位置周围空。 |
| bfront_1_entry_west | 庭院：冰面、石灯、远处木门；墙面障子窗重复感较强（编译器庭院模式的固定外观）。 |
| byard_1_entry_west / byard_2_lantern_west | 庭院 + 缘侧；石灯重叠见上。 |
| bvest_1_north_to_south | 4 m 小前室：一侧雪具，另一侧换鞋凳 + 蓑衣，中间 2.2 m 通道。 |
| bhut_1_door_south / bhut_2_southwest_to_northeast | 南墙神棚下腌菜坛组、茶角、叠被、柴墙；中间彩蛋区留空。 |

和第 5 章比：结构层次、成组陈设和接触阴影已经接近 dot 的 C6-03 水平；明显差距是光的戏剧性（ch5 有硬边光柱和地面光斑；这里定向高窗光偏柔），以及庭院两间没有陈设。

## 自检

1. **Blender QA**：`props/AssetQA_c6_b1.json`，14 件 FBX 回读，**0 ERROR**，最高 2,964 面。警告：「flat colour only」（第 6 章预期：颜色由编译器色键 + 整房烘焙给出）；若干「hidden back-to-back faces」（零件相贴处的内面，看不见）；墙挂件 / 蒸汽管「lowest point ≠ 0」（挂墙件，原点在挂点，不是落地件）。为消除零件共面 z-fighting 和叠放细缝，`finish()` 给每个零件 1.1–5.5 mm 的不同膨胀量（落地件底面保持 z = 0）。
2. **art_check**：`[art_check] ok: 123 placement(s), 202 file(s) tracked`（本任务不走 ArtParts）。
3. **碰撞指纹**：`LevelSceneFingerprint.GenerateAndDumpBatch` 改前改后各跑一次（改前 = 同一 worktree 临时移走 8 间编译产物、`SnowInnDressing.json` 恢复成 3dc5bc43 版本，Assets 输入与切分支时相同）。77 个场景、11,417 条 `Collision/` 记录，逐场景 diff **为空**；差异只在 Geometry（`SnowInnShell`）、灰盒渲染器隐藏和门牌位置。
4. **verify**：`BASE=3dc5bc43 SHARDS=1 Tools/verify.sh auto` → play 档：EditMode 4361/4361；PlayMode 850 项 753 通过、0 失败、97 跳过（慢档 / 探针）。没跑 `full` 和求解器（关卡 JSON 没改）。
5. **新鲜度**：dot 的 7 间（BATH、BATHG、GUESTC、HALL、LANE、SVC、UP）manifest hash 与 `ihash.py` 一致，全部 FRESH；我的 8 间也 FRESH；生成日志 `stale compiled` = 0。

## 碰撞提案 `briefs/c6_b1_collision.json`（未安装，20 个 `Dressing_B1_*` 盒）

STOREF 4、STORE 4、STOREIN 1、STOREK 3、BVEST 1、BHUT 7；按实际包围盒，只给玩家走得到的落地件。挂墙件、高处蒸汽管、STOREIN 隧道顶上的东西（顶面 1.55 m，跳不上去）不给盒。所有落地件都在脚本里按门内 1.5 m、托盘 / 冰座 / 舱口 +1 m、彩蛋 +0.3 m、存档点 +1.5 m 的禁区做过断言。lead 合并时请让求解器 / 支线机器人确认盒子不挡路（特别是 STORE 东南角酒桶、BHUT 东墙换鞋凳）。

## 需要 lead 处理

1. **BYARD 双石灯**：编译器 `yard_lantern` 和 ArtParts 的 `LanternBody_FP_BYARD_*` 画在同一处。二选一：去掉 BYARD 的 ArtParts 灯身条目，或者给编译器加「这盏灯由 ArtParts 画」的开关。我不能改这两处，所以保留了编译结果（比灰盒好很多）；如果不接受，删掉 `Assets/_Project/Art/CompiledSnowInn/Level_C6_SnowInn/Room_BYARD/` 即回落灰盒。
2. **庭院不读陈设**：BFRONT / BYARD 要加篱笆、雪堆、柴垛等，需要编译器在庭院模式下也调用 `room_dressing_assets`（改共享编译器 → 所有庭院房重编）。
3. **STORE 的地板**：用陈设盖榻榻米是权宜做法；更干净的是编译器在有地面舱口时也能给 `*_gallery` 铺木板。
4. **清晨色调**：烘焙只有亮度；第三幕的冷蓝 + 低角度暖光要在运行时时段里调。`art_shots` 的截图走的是默认（黄昏）时段，所以庭院天空是粉色。
5. 重跑 `build_b1_props.py` 会重存 `.blend`，字节变化 → 8 间房哈希变化要重编（约 4 分钟）。
6. 碰撞盒合入 `DRESSING_BLOCKS` 时会改关卡 JSON；按 C6-03 的新哈希规则 `Dressing_*` 不进室内哈希，不会让已编译房间过期。

没做完整支线试玩（只做了固定机位和碰撞指纹）。

## 复审修改（lead 2026-12-05，在 c15eace4 之后）

1. **BYARD 双石灯**（lead 授权的最小编译器改动）：`compile_inn_room.py` 加两个房间选项，读 `SnowInnDressing.json` 的房间段，缺省都是 true：
   - `lanternGeometry`：false 时，`yard_lantern` 照常算灯光点位和雪堆，但石灯几何画进一个丢弃的 Buf，不进 relief。随机数取值顺序不变，雪堆位置和以前相同。`Room_BYARD` 段设 false（新增段，只有这个选项）。
   - `windowShoji`：false 时，`window_dress` 不加窗边那块拉开的障子板（见第 2 条）。
   - 两个选项都在房间段里，Python `ihash.dressing_for_room` 和 C# `SnowInnCompiledRoom.HashOf` 本来就对整个房间段做规范化哈希（布尔值两边都输出 `true` / `false`），哈希代码不用改。Unity 生成日志 `stale compiled` = 0，说明两边一致。
   - 查过其他带 footprints 的房间：`Sandbox_SnowInn_Footprints_01/Room_Y` 的 ArtParts 只替换铃（`hide` 只有 `_Bell`），不重叠，保持缺省；`Room_E` 没有 footprints。`Level_C6_SnowInn/Room_SIDE` 有 ArtParts 灯身，但还没编译；以后编译它时要在它的房间段里设 `lanternGeometry: false`（这间不是我的房间，没加）。
2. **窗边格子板**：这块板是编译器 `window_dress` 给每扇窗自动加的。STOREF / STORE / STOREIN / STOREK 四段设 `windowShoji: false`，去掉，不换别的件。dot 的 7 间都没有窗，不受影响；沙盒里有窗的 Room_G / P / R / H 保持缺省，外观不变。
3. **重编范围**：改了 `compile_inn_room.py`，所有编译房间的脚本哈希都变了，所以全部重编：第 6 章 15 间（含 dot 的 7 间）+ 沙盒 21 间。两个外景用另一套脚本，仍然 FRESH。dot 的 7 间几何和光照输入没变，只是按新脚本哈希重烘。**合并提醒**：dot 之后如果在旧编译器上重编自己的房间，合并到这个分支以后会过期，需要在合并后的分支上重编一次。
4. **还留着、请 lead 决定**：BFRONT / BYARD 外墙那排亮格窗（`yard_wall` 画的旅馆外立面障子窗）也是格子纸面。它们是庭院模式的固定外观，`Sandbox_SnowInn_Footprints_01` 里早就有，我没改。要去掉的话，可以照第 1 条的方式再加一个房间选项。
5. **三联图**（只拍受影响的机位；前一栏是 c15eace4 的 final）：`Screenshots/art_shots/c6_b1/fix1/`
   - `byard_2_lantern_west`：只剩 ArtParts 一盏灯；地面暖光圈和雪堆还在。
   - `byard_1_entry_west`：两盏石灯都只剩一套。
   - `storef_1_spawn_north`、`store_2_west_to_southeast`、`storein_2_west_to_east`：窗边格子板没了，窗框和窗台还在。
6. **自检**：
   - AssetQA_c6_b1.json：0 ERROR（重跑，陈设几何没变）。
   - art_check：ok。
   - 碰撞指纹：77 个场景、11,417 条，与 c15eace4 逐场景比较 diff 为空。
   - 新鲜度：全部 36 间编译房和 2 个外景 FRESH。
   - verify：`BASE=c15eace4 SHARDS=1 Tools/verify.sh auto`，结果见下一行。
   结果：play 档，EditMode 4361/4361；PlayMode 850 项 753 通过、0 失败、97 跳过。
