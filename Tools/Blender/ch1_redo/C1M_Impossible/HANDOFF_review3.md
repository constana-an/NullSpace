# C1M 不可能空间｜第三轮交接

仅在 `art/c1m-impossible` 本地提交，未合并、未推送。二轮画面对照重新从 `1b36593a` 拍摄；第 5 章只作画面质量参照。关卡 JSON、玩法、门膜与碰撞均未更改。

- **小屋大厅。** 东、西两侧重做高窗及玻璃：外墙仍是 0.55 m 厚，四个窗洞向南重新排布，洞高 5.30–7.80 m，保留深窗台、压边和院子天空同色的玻璃。东南日光水平角仍是东偏南 35°，影子朝西北；只把大厅烘焙高度角从 48° 降为 24°，烘焙日照系数 1.52，向光向量为 `(0.74833, 0.40674, −0.52399)`；院子仍是 48°。入口可见两块完整光斑和远端第三块的窄边。天花几何未改，用烘焙加强遮蔽；不加聚光灯或贴片。大厅光图 2048²／512 采样／22.87 texels/m，`439ba01a7bab600b19d284cebd3569b7`。按烘焙遮挡网格抽样 18,921 点，264 点命中，均在大厅中央 x=−1.4…1.8 m、z=−7.2…9.0 m（约 10.56 m²），四个洞分别 68／165／26／5 点，无非窗漏光；二轮中央 0 点。玩家柱门能透出院墙、地面和 EXIT；花园通路未挡。
- **三个直角。** `SM_C1M_TowerWindowDatum` 改成 2.28 m 宽的分层基座、窗高 Ivory／Salmon 两翼和 Peach 腰线，中心原浮雕及原压顶保留；明亮边翼把北、西面的塔从暗走廊中分出来。新 `SM_C1M_CornerClearWindow` 在八片内外窗面替换可见玻璃和竖棂：竖棂在距中心 ±2.43 m 两端，高光去斜纹，原窗框和玻璃碰撞不变。东、南窗同步检查。
- **彭罗斯。** 重拍二轮基线时确认原天窗已经投下平台光斑；这轮保留原光源和光斑，不加补光或贴片。只抬奶油踏面材质的暗档，保持其基色、亮档、桃色立板和扶手；`penrose_01` 的变化只在极窄踏面边缘。相同俯视实机图样区的背光灰阶 58→91（0–255），光斑本体 213→214。包裹原箱色、回头路原门牌与长凳、三个直角已删的灰条均未回改。

**唯一成片集**：`Screenshots/art_shots/c1m_impossible/final3/`，22 张均为「二轮基线｜第三轮｜第 5 章」，以下文件名均接 `_compare.jpg`；五张按关卡的总图见 `review_sheets/`。玩家柱门实机图独立放在 `evidence/shed_03_pillar_film.png`，不是第二套对照。

| 关卡 | 逐张核对 |
|---|---|
| 大厅 | `shed_01_spawn` 院子开场与影向；`shed_02_hall_entry` 中央落光、暗顶和柱后；`shed_03_pillar_film` 柱门看院子；`shed_04_garden_exit` EXIT 与通路 |
| 彭罗斯 | `penrose_01_spawn` 奶油／桃色与扶手；`penrose_02_loop_film` 膜中递归；`penrose_03_top_down` 平台窗斑与踏面暗档；`penrose_04_top_exit` 门槛和楼层牌 |
| 回头路 | `wayback_01_C_approach` C-2 正向；`wayback_02_K_approach` K-1 正向；`wayback_03_K_reveal` K 无长凳；`wayback_04_C_reverse` C 反向；`wayback_05_K_reverse` K 反向 |
| 三个直角 | `corners_01_north` 北走廊；`corners_02_yard_tower` 北窗塔身和暗背景；`corners_03_east_loop` 东门膜；`corners_04_west_window` 西窗底座及腰线；`corners_05_east_window` 东窗与箱路；`corners_06_south_window` 封闭侧观察机位和圆浮雕 |
| 包裹 | `parcel_01_spawn` 开场；`parcel_02_observation` 观察窗；`parcel_03_store_glass` 侧躺储物间与原箱色 |

**自检**：Blender QA：1 个源文件和 6 个 FBX 均通过，0 错误。大厅新件 4,696 三角面，塔身及八片窗共 1,036 三角面。平铺 UV 故意重叠，由 Unity 单独生成烘焙 UV；高窗与居中挂装的玻璃不落地是预期；墙模少量重顶点和墙／塔接缝背靠背面封在接合内，无可见闪烁。`art_check.py --staged` 通过（215 处放置，254 个文件）。91 关生成成功，五关 433 条 `Collision/` 与二轮逐行一致。Cycles 重烘 1 个大厅，新一轮 `bake_all.sh` 复扫 0 个待烘、0 失败，生成无 `[ArtBake] … STALE`。实际 PlayerCamera 柱门 `view=True / front=True / back=False`，门内可见院子。`verify.sh auto` 通过：EditMode 4486 通过、0 失败、0 跳过；PlayMode 149 通过、0 失败、30 跳过。

请优先验收 `shed_02` 的光影主次和北／西窗缩略图的认塔速度；本轮不决定是否合并。
