# 第 7 章支线美术（N1–N3 与顶画）

- **范围**：票柱 `Seat13_Post`、票盘架 `Tray13_Stand`、13 号包厢挂柜和柜门、衣帽间 13 号格、检修道旁的圆形顶画。
- **灰盒批准**：用户认可灰盒的形状和位置，由主会话转达（2026-12-20），只限本表各件。成品效果尚待用户看。
- **约束**：不改碰撞、插槽、交互框和机关行程。件按灰盒块的包围盒摆放，关卡里挪动灰盒，件跟着走。衣帽间 13 号格不编号、不抢眼。号牌数字由 Unity 放，不进网格和贴图；顶画画面里的数字除外。
- **衣帽间 13 号格（用户 2026-12-20）**：先压低成同排的平柜体，后按「挪进去」移到北墙那排做最后一格（12 号东边）。不再有专门的件：柜体随房间编译（`sets/m2foh_cloak.py` 按关卡里的牌座位置分格、画隔条和台下面板），门是同排的门（`C7GreyboxDressing`，`UnnumberedCodes` 里的 13 不印号）。挂牌座和暗格底板用柜体胡桃木（`OperaBackstage.Side13.WoodPlates`）。最后一个衣钩正对这一格，披肩挪到第三个钩。`OperaSide13ArtTests.CloakCompartment_IsTheRowsLastCell` 检查。`SM_C7_Side13_PanelDoor` 不再使用。
- **源文件**：`Tools/Blender/ch7/opera/side13/`。`render_dome_boxes.py`、`paint_dome.py` 出顶画，`build_side13.py` 出模型和贴图。衣帽间柜列在 `sets/m2foh_cloak.py`，随房间编译。
- **遮罩**：一张图集同时有镀金和木头，`T_Opera_Side13_Mask` 必须保留 R（金属）、G（遮蔽）、A（光滑）。不能套用 OperaKit 的单通道 BC4 设置，否则木头会变成金属。
- **机位**：`Tools/ArtShots/c7_side_art.json`，13 个，参照为第 5 章。
- **验收**：资产 QA（`AssetQA.json`）、`CoplanarFaceTests`、`OperaSide13ArtTests`、碰撞指纹前后对比。
