# 第七章《悖论圣殿》美术提升计划

**第一轮做水庭长阶，第二轮做北廊双灯和塔门。** 前一段是玩家走出夜街后第一次低头看路的地方，后一段是登顶前最长的直行段。两处各做一小段，先解决近看和远看的不同问题，再把验证过的石作、金属件和布光方法用到全章。

[打开九段实机对照，切换机位或放大细节](../../../Builds/SanctuaryArtPlan/index.html) · [主线与两条绕行](../../../Assets/_Project/Art/ParadoxSanctuary/V10_3/UnityRoute.json) · [章节起止与存档规则](../../Testing/Visual26-Chapters.md)

2026 年 12 月 15 日。代码核对到 main 的 `adbfd936`。52 张图来自 Mac 候选包 `v26.0-r1-m`，默认细节、SMAA High、1280 × 720、视野 75°。脚本拉幕后将玩家放到指定位置拍照。该包早于最新的夜街碰撞修复。开工时在同一版源码上先复拍再改，连续通行、动态画面和帧时另测。

## 开场走廊好在哪里

| [01　拉幕后望向石拱](../../../Builds/SanctuaryArtPlan/frames/01-street.png) | [08　从水边回看长阶](../../../Builds/SanctuaryArtPlan/frames/08.png) |
|---|---|
| ![灯影在石缝处断开，窗台和招牌伸出墙面](../../../Builds/SanctuaryArtPlan/frames/01-street.png) | ![靠墙一侧的踏步中段隐入暗处，水边露出平直的阶端](../../../Builds/SanctuaryArtPlan/frames/08.png) |

夜街给了人三个判断距离的依据。近处有被板缝截断的灯影，伸手可及的窗台、灯架和墙脚都有侧面，远处的石拱里还能看见下一层栏杆。[回头看](../../../Builds/SanctuaryArtPlan/frames/02.png)，门洞里依次是金边、幕褶、扇窗和木门。

圣殿的水帘、侧转中殿和落日门洞已有清楚的轮廓。差距最明显的是走到跟前的最后几米。水庭阶端像整块切平，北廊的灯罩像方盒，塔顶大块檐底压成黑片。**整章统一构件的厚度、接法和受光，保留各处不同的湿度和亮度。** 夜街湿亮，水庭有飞沫，蓄水室潮暗，高渠迎风，塔上干燥。让玩家从石面的干湿判断自己离水有多远。

## 第一轮　从石拱下到水庭再走回来

先在原长阶最下四级、相邻墙脚和第一排平台石板上试做。这里能从上方、正面和水边侧看。旁边的台阶先留原样。每步单独保存画面，区分造型、材质、灯光各自的作用。

| 顺序 | 做法 | 看哪一处决定是否继续 |
|---|---|---|
| 1　石阶 | 踏面前缘做窄倒角，立面略退，临水端露出错缝端石。墙脚顺坡分段，到平台转成压脚石。保持原踏高、净宽和落脚平面。 | [42　侧看](../../../Builds/SanctuaryArtPlan/index.html#42)能看出踏步如何落在平台上。贴墙下行，石边不会像一道新台阶。 |
| 2　干湿 | 中间通行带磨得稍平。靠水端、板缝和墙根分别试飞沫、积水和返潮。沿用水庭石材，先做局部粗糙度变化，避免石面整片发亮。 | [40　俯看](../../../Builds/SanctuaryArtPlan/index.html#40)能分清边石和踏面。侧移时亮斑在缝边断开，水迹不盖住路线嵌条。 |
| 3　明暗 | 先调现有两处楼梯补光的角度和范围，让水侧冷光擦过前沿，顶端路灯只暖最后几级。墙脚保留窄接触阴影。 | [08　仰看](../../../Builds/SanctuaryArtPlan/index.html#08)逐级能辨认前沿。若样板四级仍糊成黑带，或正对水面时反光刺眼，先返修。 |
| 4　连段 | 沿全梯铺开，接上石拱内口、上层灯脚、下层第一跨和格栅。墙脚、台阶和拱柱共用石材尺度，转角单独收口。 | [41　下行](../../../Builds/SanctuaryArtPlan/index.html#41)先看到主拱和支路牌。走到[岔口](../../../Builds/SanctuaryArtPlan/index.html#43)再转身，回阶中段仍清楚，抬头能找回夜街。 |

首轮交同机位改前、改后和夜街参照图，另录从门厅拉幕、下阶、走到检修台路牌、沿长阶返回的一段连续录像。保留正常速度和提示。**只在停住或抬高曝光时看得清台阶，样板就要返修。**

## 第二轮　把北廊双灯和塔门连起来

[北廊近看 29](../../../Builds/SanctuaryArtPlan/index.html#29)与[塔顶回望 37](../../../Builds/SanctuaryArtPlan/index.html#37)必须成对验收。双灯在两处都是同一个物件。先做灯和相邻两段栏杆，再处理通往塔门的长桥。

- 保留双灯的高差、横臂朝向、原位置和通行宽度。灯帽做折边，玻璃退入金属框，横臂下露出托件，灯杆底部做铸座与锚脚。仰看能读出灯底，远看仍是两个高低不同的亮面。
- 栏顶拼缝落在支柱上，桥面边石对齐桥墩，灯下局部磨亮。看向[塔门 31](../../../Builds/SanctuaryArtPlan/index.html#31)，用过梁、门侧进深和首跑暖光标出入口。长桥中段留出看穹顶和水庭的空隙。
- 登顶后从栏边认出双灯，再沿北廊找回中殿。若看不清，先调轮廓和背景明度。保留闸轮、蓝穹顶和落日的视线，不另外排列一串亮灯。

## 第三轮起　按路线补齐其余区域

| 批次与位置 | 具体处理 | 走过以后要能看见什么 |
|---|---|---|
| 3A　[下层拱廊](../../../Builds/SanctuaryArtPlan/index.html#10) | 保留深浅交错的券石。压低右侧壁灯背后的颗粒高光，补灯托、左侧格栅内口和柱脚接缝。 | 近看能区分玻璃、金属和石面。远看暗处还有下一道门。 |
| 3B　[检修台](../../../Builds/SanctuaryArtPlan/index.html#12)与[蓄水室](../../../Builds/SanctuaryArtPlan/index.html#17) | 细做蓝管法兰、固定座、检修盖边和池沿。沿现有水位痕补柱脚湿边，接上溢流槽，保留暗拱顶的暖光。 | 沿蓝线走进支路能认出供水方向。回到主路能看见出口，水痕不会被误认成路径。 |
| 3C　[三跑检修梯](../../../Builds/SanctuaryArtPlan/index.html#20) | 把首跑、折返和出天光的三处平台分别处理。补扶手入墙端、栏脚和梯底边梁，减轻灯下路牌的亮斑。 | 贴内侧转身，看清首级和平台边界。向下走时，铜扶手上的高光连贯、不闪烁。 |
| 4A　[高渠与上层观景台](../../../Builds/SanctuaryArtPlan/index.html#47) | 复用北廊栏杆接法。渠内做水线和拼缝，外沿保持干燥。转角单做压顶端石和排水口。 | 贴渠能分清水面和步道的高差。从观景台能指回剧院街背，折返能找到下楼的拱口。 |
| 4B　[侧转中殿](../../../Builds/SanctuaryArtPlan/index.html#25) | 沿原地坪方向安排磨痕，石面切口露出厚度。补蓝管支座、锚件和楼梯与弧面交接处的暗边。利用高窗光显出曲率。 | 先认出翻到侧面的旧地坪，再分清眼下可走的楼梯。登上北廊前回看，轮盘和蓝管的关系还成立。 |
| 5A　[塔梯、屋面和出口](../../../Builds/SanctuaryArtPlan/index.html#36) | 收住首跑亮斑。给中层桥底、檐口和柱头做出承托，栏杆在转角收头。干石保留哑光，门槛补拼缝。 | 回望窗上下有厚度，透过栏杆看得见来路。走完直廊，夕阳仍落在门洞内。 |
| 5B　[门厅和夜街](../../../Builds/SanctuaryArtPlan/index.html#03)及沿途远景 | 复查票窗侧面、近墙暗斑和拱脚。最后只修从高渠和塔顶看得见的近崖重复纹、街背接缝和远处闪边。 | 开幕第一眼与五米回望保持原构图。经过侧转中殿时，近崖不抢走弧面和蓝管的轮廓。 |

## 每批交付前的美术复核

1. **先看同一版游戏里的开场走廊和水庭长阶。** 用相同画质、视野和分辨率，看灯影能否随石缝断开，石阶侧面有没有厚度，栏杆和柱脚如何落地。各段保留自己的明暗和干湿差别。
2. **沿路走一遍，再停下来挑最容易露出问题的角度。** 贴栏侧移、低头看接口、抬头看承托，走出区域再回望。检查路口、阶边和出口是否清楚，移动时有没有闪边、漏光或突变。改动处和相邻区域都要看。
3. **交付时保留问题最明显的机位。** 正常视角能看出悬空、穿插、明显折面、纹理拉伸或高光遮住结构，就先返修，再按原机位和走法复拍。刻意设计的错视要从来路和去路都能读懂。局部通过只记到该区域。
4. **分别记录美术、通行和帧时结果。** 没测的注明未测。用 `python3 Tools/BuildTour/check_sanctuary_review.py Builds/SanctuaryRidge` 核对前后两版的实机记录和图片，换批次时替换末尾的目录。脚本只核对文件和运行记录，画面质量仍要逐张看，帧时另测。

复拍用[全章 52 个机位](../../../Tools/BuildTour/c7_sanctuary_chapter.json)、[检修台与蓄水室 21 个机位](../../../Tools/BuildTour/c7_sanctuary_review.json)、[水庭拱廊 5 个仰视机位](../../../Tools/BuildTour/c7_sanctuary_crown.json)和[高渠、中殿及塔顶 13 个机位](../../../Tools/BuildTour/c7_waterway_views.json)。沿[高渠到中殿](../../../Tools/BuildTour/c7_waterway_walk.json)走一遍，再从[检修台走到蓄水室](../../../Builds/SanctuaryWaterway/checks/poolwalk.json)。从蓄水室沿[检修梯走到高渠](../../../Tools/BuildTour/c7_service_stair.json)，看转角的首级、路牌和梯底。用[九段计时脚本](../../../Tools/BuildTour/c7_ridge_timing.json)单独测帧时。

[上一轮 91 组实机对照](../../../Builds/SanctuaryWaterway/index.html)保留了[上轮抽查](../../../Builds/SanctuaryArtReview/review.jpg)发现问题的角度。回望时检查柱脚与拱顶的接缝，贴近看蓝管弯头和溢流口，仰头看中殿天窗。

[近崖版 111 组实机对照](../../../Builds/SanctuaryRidge/index.html)增加了[20 个补拍机位](../../../Tools/BuildTour/c7_ridge_views.json)。从高渠和中殿仰看崖顶，再从[中殿平台](../../../Builds/SanctuaryRidge/index.html#ridge-ledge)回望。崖面要退到拱墙外，石肋从地面到天窗都应连贯。进塔抬头看楼板底面，到塔顶再检查山脊和落日门洞。

[峡谷生成器](../../../Tools/Visual20/canyon.py)用 `--terraces 5 --ridge --escarpment --district` 生成战役外景。去掉 `--district` 可复现近崖版数据（202013）。当前加载器读取 202014，包含 26 个区块的顶点数和 768 × 768 的岸线距离场。[入口、检修梯、壁灯与塔桥底](../../../Tools/Blender/ParadoxSanctuary/passage_finish.py)只生成可见构件。检查扶手铜套时一起载入原有立柱，检查塔内斜梁时一起载入折返梯。

## 远处城镇与谷底

[44 组实机对照](../../../Builds/SanctuaryGorge/index.html)沿用近崖版作为改前画面。先看[城镇和参照机位](../../../Tools/BuildTour/c7_town_views.json)，再看[谷底和岸边](../../../Tools/BuildTour/c7_gorge_banks.json)。从北廊看钟楼的拱窗和桥拱分石，从西崖看檐口、窗台和阳台。开场走廊和水庭长阶仍作为近景参照，远景以玩家正常视距下能分辨的细节为准。

按[高渠路线](../../../Tools/BuildTour/c7_gorge_walk.json)走到栏边。三道水流要落到河面，泡沫应贴着岩脚，转头时不能露出旧谷壁。战役载入外景后才关闭两块旧布景的渲染，保留原碰撞。外景按位置拆成 25 块，水面单独绘制，全部共用一个材质。

用[检修梯计时路线](../../../Tools/BuildTour/c7_service_timing.json)单独跑上梯和转身，每轮四次。对照[外景版帧时](../../../Builds/SanctuaryGorge/timing.html)和[检修梯优化前后记录](../../../Builds/SanctuaryStairP0/index.html)，区分上行、仰视、平台回望与室外观景。复核时记下其他游戏和编辑器是否同时在跑，计时期间不录屏。

复测时先跑[六段水面反射检查](../../../Tools/BuildTour/c7_service_reflections.json)。从梯脚往上看，左下角的水面仍应有倒影。到半层实墙后和第一平台，蓄水室反射相机应停止绘制。回到门口和池边，倒影要随视角更新。看日志中的 `[Tour] planar` 和 `SM_PS_Cistern_Water`。旧记录里的 `[Tour] meter` 只统计另一类镜面，不能用它判断水面是否重绘。

再看[检修梯 29 个机位](../../../Tools/BuildTour/c7_service_views.json)，走完三跑楼梯。检查窗外山崖和门洞边缘，离开梯井或从中途续玩后，北廊与塔楼都要可见。

## 检修梯、塔顶长墙与蓄水室

[P1 的 46 组实机对照](../../../Builds/SanctuaryFinish/index.html)左侧是 P0，右侧是 P1。复拍用[沿途 36 个机位](../../../Tools/BuildTour/c7_finishviews.json)和[细部与外景 10 个机位](../../../Tools/BuildTour/c7_finishdetail.json)。

- [检修梯](../../../Builds/SanctuaryFinish/index.html#18)三跑各 23 级。看踏面分缝是否接到前沿，铜条折角在上行和回望时有没有闪烁。铜箍和原有立杆分属两个模型，检查时要合起来看。[并排录像](../../../Builds/SanctuaryFinish/stairs.mp4)按九次起步对齐，[帧时](../../../Builds/SanctuaryFinish/timing.html)单独测量。
- [塔顶长墙](../../../Builds/SanctuaryFinish/index.html#wall)沿用出口罗盘的日轮图案。侧看六座浅拱的锁石、拱肩和柱脚，再回头检查钟楼与落日门洞的视线。
- [蓄水室](../../../Builds/SanctuaryFinish/index.html#16)保留灯光和水面反光的色差。靠近水尺时，旧水位线、刻度和后排石柱都应可辨。从走廊两端看[灯墙](../../../Builds/SanctuaryFinish/index.html#lamp)，检查室外挡墙的压顶是否穿进走廊。挡墙由峡谷生成器生成，内沿要留在墙内，不能越过世界坐标 z = 13.84 米。

## 高渠、上层观景台与侧转中殿

[P2 的 56 组实机对照](../../../Builds/SanctuaryUpper/index.html)左侧是 P1，右侧是 P2。复拍用[沿途 51 个机位](../../../Tools/BuildTour/c7_upperfinal.json)和[补拍 5 个近景](../../../Tools/BuildTour/c7_upperdetail.json)。[并排录像](../../../Builds/SanctuaryUpper/upper.mp4)按九次起步对齐。帧时用[同一条路线](../../../Tools/BuildTour/c7_upperperf.json)另测。

- [高渠](../../../Builds/SanctuaryUpper/index.html#24)的压顶止于格栅，两道石槛保留原高度。贴渠看水线和格栅，再走过石槛，看拱门内侧的楼梯是否清楚。
- 从[观景台](../../../Builds/SanctuaryUpper/index.html#paving)的扇形铺地看向剧院街。折返时，栏杆开口和下楼的拱门都要看得见。
- [侧转中殿](../../../Builds/SanctuaryUpper/index.html#25)有 18 级台阶。仰看蓝管的法兰和斜撑，登顶后回看[栏柱下的托架](../../../Builds/SanctuaryUpper/index.html#postfoot)。旧地坪的低边条要停在[北廊门洞](../../../Builds/SanctuaryUpper/index.html#27)前。

[模型脚本](../../../Tools/Blender/ParadoxSanctuary/upper_waterway.py)在输出目录后加 `waterway` 可单独生成这两组模型，再加 `check` 可回读检查石槛高度、踏面和北廊门洞。检查悬空时，要把原场景的栏杆、拱石、旧地坪和蓝管一起载入。

## 制作与验收

1. **先核对版本。** 用独立存档跑[沿途 40 个机位](../../../Builds/SanctuaryArtPlan/steps.json)和[补拍 12 个机位](../../../Builds/SanctuaryArtPlan/detail.json)。每批保留对应原图和走动录像。整章复核时，按[项目美术规范](../../ArtBible/Blender_Asset_Pipeline.md)再与第五章对照。
2. **模型和场景。** 保留 V10.3 源件，新增构件按[细部导出脚本](../../../Tools/Blender/ParadoxSanctuary/export_walk_details.py)分组，Blender 在沙箱外导出并用新进程回读。通过 [ParadoxWalkFinish](../../../Assets/_Project/Scripts/Editor/ParadoxWalkFinish.cs) 装配，替换重合的可见面。双灯改[战役生成入口](../../../Assets/_Project/Scripts/Editor/ParadoxArcadeLamp.cs)，在正式场景复核。避免手改场景文件。
3. **材质与光照。** [石材配置](../../../Assets/_Project/Scripts/Editor/ParadoxWalkLookdev.cs)里湿石和多数普通石材共用 LandingLimestone 贴图。先分开踏面、墙脚和渠沿的纹理尺度及粗糙度，保留歌剧院共享源图。复用[水庭补光](../../../Assets/_Project/Scripts/Rendering/SanctuaryTerraces.cs)，首轮不加反射相机。改动蓄水室或塔内受光面后，检查[室内烘焙](../../../Assets/_Project/Scripts/Editor/ParadoxInteriorLighting.cs)和[战役场景](../../../Assets/_Project/Scripts/Editor/ParadoxCampaignScene.cs)的灯图绑定。
4. **通行和进度。** 保留主线 44 个路线点及含两条绕行的 58 点走法。比对碰撞指纹，逐条复核 [WalkClipAudit](../../../Assets/_Project/Scripts/Editor/WalkClipAudit.cs) 的穿入、空气墙和脚下悬空记录。走 113 号画门和单独选章两个入口，复测拉幕、途中续玩、登顶钟声、继续探索和进入借景。执行 `EXHAUSTIVE='OperaStreetPassage|Paradox|Sanctuary' Tools/verify.sh play`，核对实跑用例。
5. **动态和性能。** 同一台 Mac、同一画质下新旧版交替各跑三次，录像和计时分开。重点测拉幕、[水庭转身起步](../../Testing/Visual20.md)、拱下转向、高渠贴栏和塔顶环视。比较 P95、P99、超过 33.3 毫秒的帧数和位置。若同处反复变慢，逐项关掉新增几何、湿面和补光查原因，再决定是否推广。

近崖版的[帧时对照](../../../Builds/SanctuaryRidge/timing.html)与[通行检查](../../../Builds/SanctuaryRidge/checks/summary.md)分开记录。后续改动保留本轮机位，按相同路线复核。
