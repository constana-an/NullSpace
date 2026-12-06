# C1M 不可能空间｜精做交接

工作区 `~/Dev/NullSpace-art-c1m` / `art/c1m-impossible`。构图与机位先行单独提交 `67432a28`。这轮保持 Art_v2，只更新外观、表面光照与相应的生成工具。没有新增碰撞体，未改关卡 JSON、门膜及玩法，不推送、不合 main。未引入第三方资产。

| 关卡 | 交付改动 | 三联图（`Screenshots/art_shots/c1m_impossible/final/`） | 三角面 |
|---|---|---|---:|
| 小屋大厅 | 院墙与花园墙压顶、露天铺地；室内嵌入的高窗分格与暖光、地缝和柱脚 | `shed_01_spawn_compare.jpg`、`shed_02_hall_entry_compare.jpg`、`shed_03_pillar_film_compare.jpg`、`shed_04_garden_exit_compare.jpg` | 10,868 |
| 彭罗斯楼梯 | TrailerKit 台阶与扶手的低面数、去重叠/C1M UV 适配；复用四块空白楼层牌配原 1F–4F 字样；4F 北出口留断开的扶手 | `penrose_{01_spawn,02_loop_film,03_top_down,04_top_exit}_compare.jpg` | 4,908 |
| 回头路 | 仅 C 侧保留辨识用长凳，ArtParts 替换原灰盒外观；保留 1.60 × 0.50 × 0.60 m 碰撞，K 不增加陈设；两边去掉身份门牌字，保留几何和玩法差异 | `wayback_{01_C_approach,02_K_approach,03_K_reveal,04_C_reverse,05_K_reverse}_compare.jpg` | 264 |
| 三个直角 | 同一座塔的压顶、接地基座和院子铺地；三条走廊收边，留出 C2 字样、窗和门 | `corners_{01_north,02_yard_tower,03_east_loop,04_west_window}_compare.jpg` | 2,068 |
| 包裹 | `Box_01` 用同名 `SM_TR_SidewaysMoveCrate_100` 的 C1M 减面版，保留 0.998 m 等轴外形，原移动体/碰撞/反馈，只换其 MeshFilter 与 Renderer 材料 | `parcel_{01_spawn,02_observation,03_store_glass}_compare.jpg` | 2,244 |

全部 20 个镜头分别配对第 5 章的建筑尺度、门口、长视线、窗框或材质景别；不取第 1–4 章作质量参照。所有 FBX 与材料配方在 `Assets/_Project/Art/Models/Parts/C1M_ImpossibleFinish/`，源文件、再生成脚本及两份 QA 在 `Tools/Blender/ch1_redo/C1M_ImpossibleFinish/`。共享 TrailerKit 与现有 Sandbox 不变。

**两处构图条件。** 小屋 02 左墙原两根灰条是高窗光口的占位，墙外浮条未进入正式版。小屋 04 在原 EXIT 垫边界外处理铺地，不改垫、字样或通路。小屋 03 原玩家相机在 Room_HALL 局部眼位 (3.35, 1.65, 13)、yaw 90° 时能见院子和 EXIT；日志 `view=True front=True back=False`。正式版复查路径与验收见下。

## 验收结果

- Blender 资产 QA：10 件新造件、2 件 TrailerKit 适配网格、1 件复用楼层牌全部通过；无错误。两个 QA JSON 随源入库。
- `python3 Tools/art_check.py --staged`：207 个摆放、252 个所需文件有效。
- `LevelSceneFingerprint`：91 个场景、13,205 条 `Collision/` 行零差异。最后调整铺地后又比对五个目标关的 433 行，零差异。Parcel 根对象的 1 m 盒、位置、Rigidbody 与 MovableBody 也完全相同。
- `bake_all.sh` 导出后重烘大厅 2048² / 512 samples（`f6e309fc90b4c30e32a8f520dfd9717a`）；完整 driver 复跑 0 待烘、0 失败；引擎确实应用新光图，生成的 `[ArtBake] … STALE` 大小写合计 0。
- 最终 `Tools/verify.sh auto`：EditMode 4,471 通过、0 跳过；PlayMode 149 通过、30 跳过。五关专项 PlayMode 16 通过、1 跳过，包括 Parcel 推箱主解；回头路一项只在穷举模式运行。
- 玩家相机拍完前后 20 组，最终补拍小屋 1 通过、0 跳过。柱门实拍 `Screenshots/art_shots/c1m_impossible/player/after/shed_03_pillar_film.png`；记录在 `Logs/c1m-impossible/player-after.xml`。门膜行为未改。

**QA 警告说明。** 墙镶件/压顶及中心原点的箱子、楼层牌不在 z=0 起步；用于在场景中准确安装，不是悬空。相接的层板会报告隐藏背靠背面，摄像机可见侧无共面闪烁。踏步 UV0 重复投影用于平铺矿物/水磨石，不作光图集。复用 FBX 的部分平色槽由 Unity 材料配方接入图集，不改原 Sandbox FBX；Art_v2 壳体光照仍独立由 Cycles 烘焙。

**Lead 验收：** 请对照第 5 章核定小屋明暗、楼层牌对比与三个直角的塔轮廓；玩家相机无黑门则无需改门膜。
