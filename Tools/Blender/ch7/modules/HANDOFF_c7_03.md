# C7-03｜歌剧院标准模块与近景重做

**交付状态：24 种 Blender 模型、两档 LOD、48 个 FBX，全部通过 Blender 技术门禁。已输出 9 组同机位审图；Unity 实机接入、碰撞指纹及最终效果仍需 lead 验收。**

交付目录中的 `C7_Modules.blend` 是本次实际导出的编辑源；`export/` 为交接用 FBX。独立审图工程 `C7_Modules_Review.blend` 链接只读原场景。所有模型自制，无第三方下载，未动 Unity、Git、源剧院、ArtParts 或游戏碰撞。

## 替换与摆放

唯一精确定位表是 [placements.json](placements.json)（原 Blender 世界坐标，米，Z 向上；旋转为绕 Z 弧度）。每例都列原区域、部件名、位置和朝向。下方数量是源脚本的实例，不是按合并后的网格对象数猜测。

| 模块 | 数量与旧部件 | 接入建议 |
|---|---|---|
| 池座椅 | 03 池座 208 把（两侧各 13×8），04 楼座后排另 48 把（两侧各 4×6）；`SeatFrames/SeatSeats/SeatBacks/SeatBackWood/SeatArmrests/SeatArmSupports`、池座 `StallsSeatBackNumberPlates` | 单椅依原排弧点逐把布置；连续且同切向时可用两连版（中心距 .81 m），不跨过道，也不把楼座 .714 m 默认间距硬替成双椅。铜牌留空，座面转轴可翻起。 |
| 灯 | 61 单烛（含 12 个只有旧布光、没有旧灯具的位置；实际替换旧网格 49 盏）、6 三烛、3 顶灯 | 区域 01 / 02 / 03 / 04 / 08 / 12 / 13。按墙 / 顶定位；替换原 `FoyerSconce`、`LandingSconce*`、`BoxSconce*`、`WestLobbySconces`、`WestLobbyCeilingPendants`、`PassageSconce*` 等网格，保留原照明对象并在 Unity 内决定是否调强度。独立 `_Bulb_n` 子网格使用 `_Emit`。 |
| 栏杆 | 196 柱、8 端柱、18 水平段、80 斜段、2 可选转角摆位；`GrandStair±1*`、`MezzBalustrade*`、`MezzInner*`、`StairNewel`、`StreetSideBalustrade*` | 1 m 手扶栏按源栏路径切线裁段拼，斜段名义坡 0.459 m/m（约 24.7°）；靠近楼梯转弯时按边线的实际坡度调整，不能用中线坡度套两边；定位表给出段端点和拼缝切向。转角块可选，连续短段审图不重复叠加。保留原碰撞。 |
| 包厢栏板 | 04 两层各 22 开间，共 44：直段 26、紧弧 6、中弧 8、宽弧 4；`ContinuousBoxFascia`、`BoxCartouche*` 等旧饰件 | 标称弦长 2.4 m，名义半径 3.4 / 8.1 / 12.5 m；每开间用定位表实测端点与弓高，审图贴回原弧线与共享切向（有反弧），不能只靠固定半径的独立直弦硬拼。保留栏板防跌落碰撞。 |
| 拱门套和门牌 | 08 西廊 3 扇 + 3 牌；`CloakroomDoor` / `WashroomDoor` / `WestExitDoor` 及对应指引牌的底板、外缘和旧文字 | 资产标称方形通行净空 2.20 m × 2.20 m，上方浅拱；三扇旧门洞宽、起拱高不同，按源记录贴合。现有关卡开口不变。牌 `text_area_m = [1.06, .135]`，运行时文字锚点 `TextPlane_Anchor`。 |
| 乐手椅、谱架夹灯 | 03 `OrchestraChair*` 18 把；`PitDeskLight*` 19 盏（18 乐手＋1 指挥）。brief 的「20 套」是约数 | 取源脚点与夹口，灯罩宽 .12 m，只换夹灯，保留乐谱、谱架与原布光。 |
| 沙发 | 07 `SetteeBase/Cushion/Back/Arms/ArmInlay/Feet/Buttons` 1 套 | 保留原摆位 (14.33, 9.42, 0) 和 −X 朝向，背靠挂画墙，画、沙发中轴对齐。若把「正对挂画」解释成坐着面对画，会把原靠墙沙发反过来并只剩很窄的入座空间，本版不改动家具朝向。 |
| 衣挂 | 08 `CloakroomCoats` / `CoatHangers` 10 套，4 大衣＋3 披风＋3 礼服 | 沿原两挂钩的间距布置，root 对挂钩，保留衣架、墙板与号牌。若接入 C7-02 的嵌入式寄存格，按该包待定 bay 隐藏该 bay 两件衣服即可，避免重叠。 |
| 花钵 | 08 `SideLandingUrns`、`CourtyardStoneUrns` / `CourtyardEvergreen` 4 套 | 侧院两大件登地坪基准，侧出口两小件沿用定位表缩放，夜景枝叶使用亮暗两色；碰撞只覆盖石钵体。 |
| 壁龛缪斯 | 02 `NicheHeroSculpture` / `NicheSculptedHeads` / `NicheNeck` / `NicheSculptedDrapery` / `NicheSleeves` / `NicheHands` 4 处 | 保留壁龛石架和基座，原位摆新持琴缪斯。半浅进深，新版为连续五官、束垂衣褶及竖琴，采用 M_C7M_CarvedMarble 浅石纹。 |

## 性能与验证

- [Auditorium_Triangles.json](Auditorium_Triangles.json)：观众厅 03/04/05 可见网格原为 **475,557 三角**；旧替换子集 236,212。按原位全用单椅时，新子集 **388,234 LOD0 / 103,690 LOD1**，合计 **627,579 LOD0（+32.0%）/ 343,035 LOD1（−27.9%）**。这只是 Blender 静态估算，不代表 Unity draw calls、帧时或遮挡剔除。建议近排 LOD0、远排和对侧包厢 LOD1。双椅以三条共享侧板、一个合并固定结构、独立两块活动座面降低重复对象；材质槽仍会拆分相关绘制。
- 后附预算与 QA 表。每件使用两套 UV：UV1 走材质图集，UV2 用每个网格内部不重叠的独立岛。近接 AO 烘至 `AO` 顶点色，接入时由材质读取（当前 Blender 审图由场景光照体现接触阴影）；材质使用独立 BaseColor / 粗糙度图集，发光槽不与结构共用。FBX 约定 −Z/Y、米、三角化，不带动画；源场景 1/50 帧展示座面转起。
- [collision_proposal.json](collision_proposal.json) 仅建议，无导出碰撞网格；没有跑 Unity 场景或碰撞指纹检查，不宣称已入库或通过实机审查。
- 审图 / 原场景保持单独；所有替换按旧 region / part 并应用定位表。机位涵盖池座（208+48 把均换）、包厢、楼梯、石像、西廊、乐池、绿休息室、衣帽间、侧院。眼高 1.6 m（池下、楼座及侧院按各自地坪）。已留双场景可编辑工程和审图脚本。
- 复现：从仓库根在 Blender 5.2.3 后台运行 `-b --factory-startup -t 3 --python-exit-code 1 -P Tools/Blender/ch7/modules/build_c7_modules.py`；再运行 `review_c7_modules.py`。不依赖改动的原场景或外部素材。审图脚本使用 C7 原场景的色彩、灯光和材质，不等同 Unity 最终画面。

## 面数与导出核对

| SM_C7_ 后缀 | LOD0 / 上限 | LOD1 |
|---|---:|---:|
| StallSeat | 878 / 1200 | 224 |
| StallSeat_Double | 1188 / 1200 | 300 |
| Sconce_Single | 412 / 800 | 118 |
| Sconce_Triple | 916 / 1500 | 263 |
| CeilingLantern | 474 / 1200 | 135 |
| Balustrade_Spindle | 468 / 600 | 134 |
| Balustrade_Newel | 440 / 600 | 126 |
| Balustrade_Handrail | 84 / 600 | 24 |
| Balustrade_Slope | 84 / 600 | 24 |
| Balustrade_Corner | 228 / 600 | 66 |
| BoxFascia_Straight | 2970 / 3000 | 836 |
| BoxFascia_Tight | 2970 / 3000 | 836 |
| BoxFascia_Mid | 2970 / 3000 | 836 |
| BoxFascia_Broad | 2970 / 3000 | 836 |
| ArchCasing | 744 / 1500 | 214 |
| SignPlate | 228 / 300 | 66 |
| MusicianChair | 604 / 800 | 174 |
| MusicStandLamp | 286 / 600 | 90 |
| SalonSofa | 4914 / 6000 | 1387 |
| HangingCoat_Overcoat | 1072 / 1500 | 294 |
| HangingCoat_Cloak | 780 / 1500 | 226 |
| HangingCoat_Dress | 1202 / 1500 | 348 |
| Urn | 2952 / 3000 | 855 |
| NicheStatue | 5720 / 8000 | 1653 |

- [FBX_RoundTrip.json](FBX_RoundTrip.json)：**48/48** 回读通过。核对轴向、米制、根点、子物体、材质、三角面和 UV 数。初版 LOD1 退化面已在展开前删净，不再依赖导入端修补。
- [UV2_AO_QA.json](UV2_AO_QA.json)：逐三角检查 48 个实际 FBX 内的 66 张网格，核对 UV2 越界、退化、占面重叠及 AO 顶点色。UV1 的 trim 复用是有意的，不拿它烘光。
- [AssetQA.json](AssetQA.json)：源 .blend + 48 个 FBX 共 **49/49 通过，0 错误**。曾报告的浮动装饰、截面近共面和折叠 UV1 已逐项修复；最终直段金边用独立复验合回报告。保留警告：UV1纹理有意叠放（UV2另经全量验证）（56 条）；墙面 / 顶面 / 挂钩安装轴或轻微埋入的地坪接触位置（36 条）；实体装配遮蔽的背靠背内面（18 条）；材质接缝与独立部件的重合顶点，无游离顶点（4 条）；被包住的五金和嵌件（6 条）。
- [审图页](review/index.html)：9 组同机位 before/after 和第 5 章参考、座面翻起第 50 帧，以及独立石像斜光检查；[四张代表图](review/highlights.jpg)。审图主要查替换节奏、尺度、接缝、材质与构图，不代替 Unity 画质验收。

## 审图观察与接入顺序

- 池座以可见的铸铁侧板和木背替代沉重方块；成排检查显示铜牌、座间空隙和扶手都能维持重复节奏。推荐先接单椅，不改过道。
- 包厢的深蓝椭圆饰牌和起伏铜边能从对侧读到。审图用同一原曲线截面两侧的端点与共享切向解决楔形接缝；楼梯斜段同取端点、升高与切向。这两处不要只按默认局部缩放硬贴。
- 乐池亮面缩到 12 cm，近景道具中挂衣轮廓、沙发扶手与靠背、石钵的土腔及绿色枝条均可与源物件区分。壁龛正面照明较亮，斜光补图用于检查低模服装褶线、连贯五官和竖琴，并非新场景布光。
- 先导入 LOD、材质和 AO，再按定位 JSON 隐藏原部件；原识别文字由中英 UiText 接回。完成 Unity 显示、穿行、LOD 跳变及运行性能检查后再正式合入。
