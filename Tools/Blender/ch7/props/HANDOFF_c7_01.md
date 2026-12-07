# C7-01 · 第七章歌剧院解谜道具交接

原包已按 brief 修订，新包供 lead 接入。只在指定两目录工作；没有开 Unity、没有开 worktree、没有改游戏数据或 Git 状态。

## 1. 原包

1. Stage 和 High 的净孔改为 2.20 × 2.20 m 方口，ROOT 位于门槛边中点（墙中心面），月牙移到门楣上。灰模：[A 高拱填板](../OperaPuzzleKit/Review_C7_01/A_2p2m.png) · [B 方门楣加浅拱](../OperaPuzzleKit/Review_C7_01/B_2p2m.png)。暂导出 B，未替 lead 定稿。
2. 去掉三处拨杆文字网格，保留月牙、横杠和空白牌底，UiText 对应文字区尺寸和键均写在模型。
3. 原碰撞集合重命名为 PROPOSAL_COL_*，独立 JSON 记各盒中心、尺寸及随动；无碰撞网格导出。
4. 1.31 m 的真景片只是步行开孔，不是门。2.92 m 的月景与配重行程不变。
5. 每个外观网格有 UVMap 与 UV2_Lightmap；UV1 用 trim，UV2 面岛分离。原包贴图为反照率、粗糙度加授权月景。
6. 每个集合独立 FBX，米制和项目轴向、三角化口径；活动件保持子物体。Blender 5.2 原生多级 EMPTY 烘焙会重复旋转，本包只在导出调用内使用等价的矩阵变换，不动 Blender 安装。回读校验了整体尺寸、根点、轴向、节点名与材质槽。

## 2. 十六件新道具

C7_Props.blend 和 export/SM_C7_*.fbx。下表尺寸顺序为 Blender X × Y × Z，单位米。可拿物根点底面中心，Blender −Y 正面在项目导入后为 +Z。活动部件按 Pivot／Move 分开；第 1 帧待机，第 50 帧看开门、拉动或灯头转向。FBX 静态，不含玩法动画。

| 道具 | 尺寸（m） | 三角面／上限 | 材质槽数（去重） | 活动轴心 |
| --- | --- | --- | --- | --- |
| Item_Tag | 0.060 × 0.007 × 0.106 | 308 / 600 | 3 | 固定 |
| Item_Programme | 0.147 × 0.015 × 0.207 | 260 / 400 | 4 | 固定 |
| Item_Score | 0.208 × 0.011 × 0.279 | 100 / 300 | 1 | 固定 |
| Item_Mask | 0.177 × 0.037 × 0.088 | 1232 / 1500 | 4 | 固定 |
| Item_Sword | 0.215 × 0.048 × 0.899 | 476 / 1200 | 4 | 固定 |
| Item_Ticket | 0.070 × 0.002 × 0.150 | 176 / 200 | 3 | 固定 |
| Item_Gel | 0.250 × 0.012 × 0.250 | 300 / 400 | 3 | 固定 |
| Item_Baton | 0.025 × 0.024 × 0.400 | 196 / 300 | 3 | 固定 |
| LockerWall | 2.265 × 0.399 × 1.000 | 2576 / 4000 | 4 | Locker_Door_1_Pivot、Locker_Door_2_Pivot、Locker_Door_3_Pivot、Locker_Door_4_Pivot、Locker_Door_5_Pivot |
| TicketGate | 1.220 × 0.388 × 1.058 | 1828 / 4000 | 5 | 固定 |
| ConductorDesk | 1.040 × 0.614 × 1.310 | 1188 / 4000 | 4 | ConductorDesk_ScoreSupport_Pivot |
| PropTable | 1.550 × 0.675 × 0.942 | 1548 / 4000 | 3 | 固定 |
| StageManagerDesk | 1.235 × 0.641 × 1.527 | 4304 / 6000 | 4 | StageDesk_Lever_1_Pivot、StageDesk_Lever_2_Pivot、StageDesk_Lever_3_Pivot、StageDesk_Lever_4_Pivot |
| PinRail | 1.315 × 0.430 × 2.373 | 4664 / 6000 | 4 | PinRail_Line_1_Pivot、PinRail_Line_2_Pivot、PinRail_Line_3_Pivot、PinRail_Line_4_Pivot、PinRail_Line_5_Pivot |
| FollowSpot | 1.066 × 0.943 × 2.021 | 2468 / 6000 | 5 | FollowSpot_Yaw_Pivot、FollowSpot_Head |
| SceneryWagon | 1.245 × 1.195 × 1.421 | 2180 / 6000 | 4 | SceneryWagon_Wheel_Pivot、SceneryWagon_Wheel_Pivot.001、SceneryWagon_Wheel_Pivot.002、SceneryWagon_Wheel_Pivot.003 |

可拿八件合计 3048 三角面；新包 8 个材质。Gel / Peach_Emit 各自独立。剧务台、拉绳栏和 FlyControl 沿用胡桃木、黑铁、黄铜和月牙，有操作提示但不靠红色。票面、页码和编号留给 UiText。

## 3. 接口建议

- [CarryLooks_proposal.json](CarryLooks_proposal.json)：按 kind 或 kind:code 的外观、手持位、查看位与文字区；查看深度 0.35 m，长件按建议缩放。未经运行时注册。
- [新包碰撞提案](collision_proposal.json) · [原包碰撞提案](../OperaPuzzleKit/collision_proposal.json)：两份都是 ROOT 局部米制，供 lead 写入关卡数据，不随 FBX 生成碰撞。
- [新包材质](Materials.json) · [原包材质](../OperaPuzzleKit/Materials.json)：图集目录各自独立，虽同名不能交叉引用；新包五线谱和道具桌轮廓来自图集，不嵌字形。

## 4. Blender 审图

环境从原剧院只读链接。固定机位眼高约 1.60 m，前后共用机位和光。看第 5 章完成度选样，不把审图当引擎验收。

| 原场景 | 加道具 | 审点 |
| --- | --- | --- |
| [原图](review/c7p_cloak_before.png) | [摆位](review/c7p_cloak_after.png) | 原台面和服务铃 → 号牌和五格柜组 |
| [原图](review/c7p_wing_before.png) | [摆位](review/c7p_wing_after.png) | 侧台入口 → 监督台退到门洞侧边，拉绳架与配重成组 |
| [原图](review/c7p_fly_before.png) | [摆位](review/c7p_fly_after.png) | 原检修走道 → 仰视拉绳和配重的剪影 |
| [原图](review/c7p_circle_before.png) | [摆位](review/c7p_circle_after.png) | 上层前沿 → 追光灯在落脚平台，查看色片槽 |
| [原图](review/c7p_store_before.png) | [摆位](review/c7p_store_after.png) | 周转室原木箱和立架 → 方底推车、可换景片面 |
| [原图](review/c7p_pit_before.png) | [摆位](review/c7p_pit_after.png) | 旧谱架 → 新指挥台与棒托；只在 after 隐去冲突旧谱架，不改原文件 |

| 手持件 | 手持对照 | 查看对照 | 审点 |
| --- | --- | --- | --- |
| tag | [原景](review/c7p_hand_tag_held_before.png) / [手持](review/c7p_hand_tag_held_after.png) | [原景](review/c7p_hand_tag_inspect_before.png) / [查看](review/c7p_hand_tag_inspect_after.png) | 留白编号与吊绳 |
| programme | [原景](review/c7p_hand_programme_held_before.png) / [手持](review/c7p_hand_programme_held_after.png) | [原景](review/c7p_hand_programme_inspect_before.png) / [查看](review/c7p_hand_programme_inspect_after.png) | 折页与空白题区 |
| score | [原景](review/c7p_hand_score_held_before.png) / [手持](review/c7p_hand_score_held_after.png) | [原景](review/c7p_hand_score_inspect_before.png) / [查看](review/c7p_hand_score_inspect_after.png) | 微弯纸面、五线及页码留白 |
| mask | [原景](review/c7p_hand_mask_held_before.png) / [手持](review/c7p_hand_mask_held_after.png) | [原景](review/c7p_hand_mask_inspect_before.png) / [查看](review/c7p_hand_mask_inspect_after.png) | 两只镂空眼、鼻梁、金边 |
| sword | [原景](review/c7p_hand_sword_held_before.png) / [手持](review/c7p_hand_sword_held_after.png) | [原景](review/c7p_hand_sword_inspect_before.png) / [查看](review/c7p_hand_sword_inspect_after.png) | 钝头、木柄和护手 |
| ticket | [原景](review/c7p_hand_ticket_held_before.png) / [手持](review/c7p_hand_ticket_held_after.png) | [原景](review/c7p_hand_ticket_inspect_before.png) / [查看](review/c7p_hand_ticket_inspect_after.png) | 撕线、票根和座位留白 |
| gel | [原景](review/c7p_hand_gel_held_before.png) / [手持](review/c7p_hand_gel_held_after.png) | [原景](review/c7p_hand_gel_inspect_before.png) / [查看](review/c7p_hand_gel_inspect_after.png) | 透明内片和金属边 |
| baton | [原景](review/c7p_hand_baton_held_before.png) / [手持](review/c7p_hand_baton_held_after.png) | [原景](review/c7p_hand_baton_inspect_before.png) / [查看](review/c7p_hand_baton_inspect_after.png) | 握把和白杆 |

## 5. 自检和后续

- 正式项目 QA：原包 0 错误／127 警告；新包 0 错误／154 警告。图集 UV1 重复、隐藏装配接触及最低点警告已按件逐条写入两份 QA_警告说明.md。
- 回读：原包 6/6，新包 16/16。最大尺寸误差 0.0000006 m，活动节点、材质槽和轴向通过。
- UV2 共抽查 30273 面，重叠 0。两扇 B 门各 841 条净空射线均无遮挡。
- 审图文件 44/44；缺少：无。
- 未做引擎接入、灯光烘焙、碰撞指纹或试玩。交付 UV2 和布置图，不代表 Unity 内正常通关。lead 先选门框，再接 ArtParts、UiText、灯槽和门连接，最后复核玩家胶囊、推车、落脚及正式关卡视线。

重建：Blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/ch7/props/build_c7_props.py。C7_NO_REVIEW=1 只做模型。C7_REVIEW_SET 可逗号分隔选择复拍。
