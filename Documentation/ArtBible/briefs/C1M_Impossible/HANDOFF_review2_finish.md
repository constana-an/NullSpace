# C1M 不可能空间 · 二轮精做交付

分支：`art/c1m-impossible`。仅提交本地美术工作树；没有合 main，没有推送。
验收提交基于最终核对时的本地 main `23835c24`。开工后的 main 更新只调整 C4 的测试级别和测试耗时表，不改变生成资源。
brief 和原机位已先行提交 `fd2dbc14`，本轮扩展机位见 `review_shots_final2.json`。

## 改动件

| 关卡 | 正式改动 | 对照图前缀 |
| --- | --- | --- |
| 1-02 小屋大厅 | `SM_Bake_C1M_HallRevealEast/West`、`SM_Bake_C1M_HallPaving`、`SM_C1M_HallGlassEast/West`；撤掉旧窗饰及旧聚光灯，重烘 Room_HALL。原天花未改、花园 EXIT 地垫未遮。 | `shed_01–04` |
| 1-09 彭罗斯 | `SM_TR_PenroseFlights` 改为 Art_v2 奶油踏面、暖桃结构和较深的桃色踢面，保留扶手；楼层牌继续沿用 ImpossibleTrailerKit。 | `penrose_01–04` |
| 1-07 回头路 | 恢复 C-2 / K-1 原门牌字；正式长凳 `SM_C1M_WayBackBench` 仍只在 C，未改其碰撞或给 K 增件。 | `wayback_01–05` |
| C2 三个直角 | 删 N/E/W 三个跨视线的旧灰条；`SM_C1M_TowerWindowDatum` 加窗高塔身和基座的 Art_v2 Ivory、Salmon、Peach 标记，保留各面原符号。 | `corners_01–06` |
| 1-05 包裹 | 撤掉本关 `SM_TR_SidewaysMoveCrate_100` 换皮与本关专属源文件；原 `Crate_Box_01`、Navy 框和桃色本体恢复；不影响 Sandbox 共用件。 | `parcel_01–03` |

大厅采光：院子和大厅南门同向；现场日光来自东南，影子朝西北。窗洞有 0.55 m 墙厚、窗台和暖灰桃两阶玻璃，不再是贴墙亮条。地面使用 Cycles 烘焙，不使用贴片。异房间远景板的位置只是编辑器里的房间排布，不属于大厅外墙；窗光用大厅自身不透明几何做遮挡，不让远景误遮整排窗。原天花和南墙提前加载给烘焙，视觉和模型都没变。大厅地面全域 18,921 点的直射光路采样只命中东侧高窗：38 点，其他开口或顶面漏光零点。按窗洞计算，直射投影包络在大厅局部 x≈6.13–7.46 m、z≈−7.82–7.11 m，避开中心路线及 z=13 m 的柱门；花园 EXIT 是另一房间。天花沿用旧几何，与第 5 章并排时如实标注。地面的光照 UV 随场景网格保存，独立保留纹理 UV；不修改源 FBX 在内存中的共享网格。

着色器：`uv0`、`partUV` 声明与赋值都在 `_PART_DETAIL` 宏内。补了 `ObjectSkin_PreservesRendererAndPhysics` 和 `ArchitecturalLight_BindsRoomAndHonoursLocalPose` 两条 EditMode 测试，覆盖 objectId 单件换皮/原物理和灯具房间归属/局部姿态。未改玩法或关卡 JSON。

## 截图入口

根目录：`Screenshots/art_shots/c1m_impossible/final2/`，每张 `*_compare.jpg` 左中右依次是审查前、精做后、第 5 章构图匹配参照。按关卡排好的大图在 `review_sheets/`；南侧为被封死走廊的观察机位，不代表玩家可到达。

## 验收

- Blender `nullspace_asset_qa.py`：新旧清单合计 13 个 FBX 通过。分项报告在 `Tools/Blender/ch1_redo/C1M_ImpossibleFinish/`。
- `art_check.py --staged`：207 条美术摆放、252 个受检查文件，通过。
- `LevelSceneFingerprint.GenerateAndDumpBatch`：生成 91 关；五个目标关卡合计 433 条 `Collision/` 与审查前逐行相同，`Logs/c1m-final2/Collision.diff` 为空。Data/Levels 与玩法不变。
- `Tools/Blender/art_bake/bake_all.sh`：1 个变动房间重烘成功，0 失败；大厅 2048² / 512 samples / 22.87 texels/m，哈希 `47d2cd4726f664b66a989e4e5a279058`。最终 91 关生成日志没有 `[ArtBake] … STALE`。
- `[verify] auto -> smoke (+ BoulleeNightLightTimePlayTests, BoulleeNightRoomsPlayTests, C5Look3ShotsPlayTests, C5LookR3Shots, ChaptersPlayTests, Level05PlayTests, LevelC4ExteriorPropsPlayTests, LevelC5FlowPlayTests, RoomVisibilityPlayTests, SandboxImpossible10PlayTests, SeamlessTraversalPlayTests, SnowInnArtPartsBucketPlayTests, SnowInnArtPartsWaterPlayTests, WayDecorPlayTests)`：EditMode 4486 通过 / 0 失败 / 0 跳过；PlayMode 149 通过 / 0 失败 / 30 跳过。两条新增 EditMode 测试均通过。玩家取证 6 条通过。
- 小屋柱门：玩家镜头可看见院子和 EXIT，未见黑屏，门膜未改。取证：`[C1MPlayer] shed_03_pillar_film camera=PlayerCamera eye=(3.350, -28.350, 13.000) facing=(0.000, 90.000, 0.000) actorRoom=Room_HALL view=True front=True back=False`。
- 包裹实际推动：玩家在 Room_H 用原物理推 Box_01，原来的 Navy／桃色材质不变，普通推动没有额外染色。截图 `after/parcel_actual_push.png`；日志 `[C1MPlayer] parcel_actual_push room=Room_H renderer=Box_01 mesh=Crate_Box_01 pushed=0.082 speed=2.000 tintOverride=False`。
- 重拍原 20 张，并追加东窗、南窗，共 22 张。四个方向看塔的同机位对照是 `corners_02_yard_tower_compare.jpg`（北）、`corners_04_west_window_compare.jpg`、`corners_05_east_window_compare.jpg`、`corners_06_south_window_compare.jpg`。大厅补充明暗参照见 `review_sheets/C1M-大厅烘焙对照.jpg`。

## Lead 复审
重点看大厅实机入门和侧廊窗光，以及北、西窗能否第一眼认出塔。天花留原样，门膜没有改动。这次不提全章箱子升级方案，也不自行决定是否合 main。
