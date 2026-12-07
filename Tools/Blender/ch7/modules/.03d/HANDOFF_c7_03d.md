# C7-03d · 整段栏杆饰面与比例交接

只修改 12 条连续栏杆（两档 LOD，共 24 个 FBX）和 Blender 栏杆源零件。没有运行 Unity，没有用 Git，也没有修改 placements.json、Materials.json、原剧院、碰撞、其他道具或其他 FBX。文件名、世界原点 ROOT、旋转和缩放、原路径及原渲染器清单保持不变。

## 原饰面与规格

| 区 | 还原的原材质后缀（槽前缀均为 M_C7R_） | 扶手宽／中心高 | 宝瓶柱最大直径与原件 | 端柱对照 |
|---|---|---:|---|---|
| 01 大楼梯 | 扶手 Wood、底／宝瓶柱 Ivory、饰边 Gold、石端柱 StairStone、箍 Brass | 0.172 m／1.026 m | 新旧 0.158 m；沿原约 0.32 m 采样节奏 | 原石柱最大直径 0.442 m；新版沿同剖面，箍最大直径 0.354 m、顶标高 1.021 m |
| 02 平台 | 扶手／端头 LandingGilt、底／宝瓶柱 LandingPlaster、柱座 LandingLimestone、方墩 LandingMarble（仅 OuterNear/Far） | 0.190 m／1.010 m | 新旧 0.164 m；柱座 0.178 m | 0.29 × 0.34 × 0.89 m 石质方墩，恢复倒角和 Ø0.17 m 金球；原同区 Gilt 小端头另留 |
| 08 侧院 | 扶手 ScenicIron、底／宝瓶柱 Ivory、饰边 Gold | 0.210 m／1.000 m | 新旧 0.158 m；两条 L 形连续斜接 | 原路径无石端柱；原墙接头和台阶开口保留 |

原剧院世界坐标 UV 投影：木顺纹 1.27/0.34（顶面 1.40/0.25），平台饰面为 1.18 重复／米，其他材料 0.37 重复／米。已读回两份原 FBX，42 个旧渲染器名称全部匹配。UV2 按三角形布局，不复制重叠的 UV1；AO 写顶点色红通道。

## 每段面数、材质槽和对照

| Run | LOD0（旧版） | LOD1（旧版） | LOD0 上限比例 | 使用的原材质槽 | 局部审图 |
|---|---:|---:|---:|---|---|
| 01_WestOuter | 7,464（9,944） | 4,004（2,708） | 75.1% | Wood、Ivory、Gold、StairStone、Brass | [start 前](review/01_WestOuter_start_before_03d.jpg)／[后](review/01_WestOuter_start_after_03d.jpg) · [end 前](review/01_WestOuter_end_before_03d.jpg)／[后](review/01_WestOuter_end_after_03d.jpg) · [turn 前](review/01_WestOuter_turn_before_03d.jpg)／[后](review/01_WestOuter_turn_after_03d.jpg) |
| 01_WestInner | 5,280（6,640） | 2,884（1,924） | 79.5% | Wood、Ivory、Gold、StairStone、Brass | [start 前](review/01_WestInner_start_before_03d.jpg)／[后](review/01_WestInner_start_after_03d.jpg) · [end 前](review/01_WestInner_end_before_03d.jpg)／[后](review/01_WestInner_end_after_03d.jpg) · [turn 前](review/01_WestInner_turn_before_03d.jpg)／[后](review/01_WestInner_turn_after_03d.jpg) |
| 02_WestInner | 2,904（2,432） | 1,094（600） | 119.4% | LandingGilt、LandingPlaster、LandingLimestone | [start 前](review/02_WestInner_start_before_03d.jpg)／[后](review/02_WestInner_start_after_03d.jpg) · [end 前](review/02_WestInner_end_before_03d.jpg)／[后](review/02_WestInner_end_after_03d.jpg) |
| 02_WestOuterNear | 1,336（924） | 578（292） | 144.6% | LandingGilt、LandingPlaster、LandingLimestone、LandingMarble | [start 前](review/02_WestOuterNear_start_before_03d.jpg)／[后](review/02_WestOuterNear_start_after_03d.jpg) · [end 前](review/02_WestOuterNear_end_before_03d.jpg)／[后](review/02_WestOuterNear_end_after_03d.jpg) |
| 02_WestOuterFar | 1,720（1,160） | 740（348） | 148.3% | LandingGilt、LandingPlaster、LandingLimestone、LandingMarble | [start 前](review/02_WestOuterFar_start_before_03d.jpg)／[后](review/02_WestOuterFar_start_after_03d.jpg) · [end 前](review/02_WestOuterFar_end_before_03d.jpg)／[后](review/02_WestOuterFar_end_after_03d.jpg) |
| 01_EastInner | 5,280（6,640） | 2,884（1,924） | 79.5% | Wood、Ivory、Gold、StairStone、Brass | [start 前](review/01_EastInner_start_before_03d.jpg)／[后](review/01_EastInner_start_after_03d.jpg) · [end 前](review/01_EastInner_end_before_03d.jpg)／[后](review/01_EastInner_end_after_03d.jpg) · [turn 前](review/01_EastInner_turn_before_03d.jpg)／[后](review/01_EastInner_turn_after_03d.jpg) |
| 01_EastOuter | 7,464（9,944） | 4,004（2,708） | 75.1% | Wood、Ivory、Gold、StairStone、Brass | [start 前](review/01_EastOuter_start_before_03d.jpg)／[后](review/01_EastOuter_start_after_03d.jpg) · [end 前](review/01_EastOuter_end_before_03d.jpg)／[后](review/01_EastOuter_end_after_03d.jpg) · [turn 前](review/01_EastOuter_turn_before_03d.jpg)／[后](review/01_EastOuter_turn_after_03d.jpg) |
| 02_EastInner | 2,904（2,432） | 1,094（600） | 119.4% | LandingGilt、LandingPlaster、LandingLimestone | [start 前](review/02_EastInner_start_before_03d.jpg)／[后](review/02_EastInner_start_after_03d.jpg) · [end 前](review/02_EastInner_end_before_03d.jpg)／[后](review/02_EastInner_end_after_03d.jpg) |
| 02_EastOuterNear | 1,336（924） | 578（292） | 144.6% | LandingGilt、LandingPlaster、LandingLimestone、LandingMarble | [start 前](review/02_EastOuterNear_start_before_03d.jpg)／[后](review/02_EastOuterNear_start_after_03d.jpg) · [end 前](review/02_EastOuterNear_end_before_03d.jpg)／[后](review/02_EastOuterNear_end_after_03d.jpg) |
| 02_EastOuterFar | 1,720（1,160） | 740（348） | 148.3% | LandingGilt、LandingPlaster、LandingLimestone、LandingMarble | [start 前](review/02_EastOuterFar_start_before_03d.jpg)／[后](review/02_EastOuterFar_start_after_03d.jpg) · [end 前](review/02_EastOuterFar_end_before_03d.jpg)／[后](review/02_EastOuterFar_end_after_03d.jpg) |
| 08_StreetSouth | 2,196（3,180） | 1,148（792） | 69.1% | ScenicIron、Ivory、Gold | [start 前](review/08_StreetSouth_start_before_03d.jpg)／[后](review/08_StreetSouth_start_after_03d.jpg) · [end 前](review/08_StreetSouth_end_before_03d.jpg)／[后](review/08_StreetSouth_end_after_03d.jpg) · [turn 前](review/08_StreetSouth_turn_before_03d.jpg)／[后](review/08_StreetSouth_turn_after_03d.jpg) |
| 08_StreetNorth | 2,196（3,180） | 1,148（792） | 69.1% | ScenicIron、Ivory、Gold | [start 前](review/08_StreetNorth_start_before_03d.jpg)／[后](review/08_StreetNorth_start_after_03d.jpg) · [end 前](review/08_StreetNorth_end_before_03d.jpg)／[后](review/08_StreetNorth_end_after_03d.jpg) · [turn 前](review/08_StreetNorth_turn_before_03d.jpg)／[后](review/08_StreetNorth_turn_after_03d.jpg) |

## 同机位三联（原剧院 → 03c → 03d）

- [大楼梯](review/c7m_foyer_compare_03d.jpg)
- [平台](review/c7m_landing_rail_compare_03d.jpg)
- [侧院台阶](review/c7m_court_steps_compare_03d.jpg)

改前复用 03c 实际整段 Blender 渲染，不用旧短件拼装图；03d 和原剧院参照使用同一套 T_Opera 贴图与颜色。未做 Unity 实装。

## 自检

- 24 个 FBX 及 Blender 源的正式资产 QA 共 25 项，错误 0；通过 FBX 回读、原点／轴向、尺寸、材质槽、UV2 和 AO。面数明细与原件 UV 回读见同目录 JSON。
- 每个成品回读后与 03c 比较 ROOT 矩阵完全相同；扶手是经过原路径各截面的闭合连通网格。资产离地提示来自世界坐标；部分原演出材质贴图由 Unity 按 M_C7R_ 槽合入，UV1 叠放不用于烘焙。
- 60 个未列 FBX 的 SHA-256 逐件一致；摆位文件也与基线哈希相同。
- 原有独立路径与通行开口不强行互接；交付 33 组前后图、三张原剧院参照及三组总览三联。
