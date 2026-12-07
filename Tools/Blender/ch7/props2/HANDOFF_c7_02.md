# C7-02 · 歌剧院机关与线索件

## 交付状态

`C7_Props2.blend` 是独立 Blender 源资产包，`export/` 有 21 个 FBX。首轮构建的 21 件都在面数预算内，Blender FBX 导出后回读 21/21 通过（包围盒、三角面、材质名、节点名、两套 UV 及正向/根点）；各件面数见 `Budget.json`，回读明细见 `FBX_RoundTrip.json`。所有模型均有图集纹理和变化粗糙度，接触阴影烘到线性顶点颜色 `AO`，而非写进大场景；Unity 接入时请用顶点色乘反照率。两张图集和首批包有同文件名但为本批独立内容，接入时保留 props2 独立路径，不按材质同名自动复用上一批的纹理或覆盖 GUID。UV2 每面独立打包，按各面投影比例分配空间。未做 Unity 实机导入。未访问 git，未改旧资产目录或原剧院。

灯柜已经采用授权原剧院 `T_Opera_ScenicGlass`。审图及质检完成情况见文末。不要把下面的摆放或碰撞推断当成游戏中验收。主幕两个状态在同一 FBX；运行时根据状态只启用一组。首批 Lead 已验收的旧包保持不变，本包给出可替换 FBX。

## 放置与原件替换表

坐标皆为原剧院 Blender 世界系，米，+Z 朝上，新资产局部 -Y 朝前。原件列是 `build_reference_opera.py` 的 area/part，不是 Unity Hierarchy 标签。

| 资产 | 建议根点坐标或分布 | 原件与操作 | 面数 |
|---|---|---|---:|
| FoyerClock | (0,12.72,7.32) | `ga/ClockHanger, Clock, ClockGold, ClockDial, ClockMarkers, ClockHands, ClockPivot`；保留钟墙与灯；图形定位竖上/右下/左下 | 3744 |
| ServiceBell | 衣帽间 (-12.65,7.313,1.079)；售票窗 (8.28,2.22,1.101)，酒水吧台 (19.35,9.15,1.162) | 衣帽间替换 `pu/CloakroomServiceBell, CloakroomBellButton`；另两处落在 `fo/TicketCounterTop` 与 `an/IntervalBuffetMarbleTop` | 536 |
| Chandelier | (0,28.50,8.45) | `ro/ChandelierStem, ChandelierBowlBoss, ChandelierFinial, ChandelierMounts, ChandelierBasket*, ChandelierCrown*, ChandelierCandle*, ChandelierTeardrops`；灯轨独立、原件光照按需要换到灯体 | 9320 |
| LightCabinet | (4.72,46.83,.867) | `st/StageCabinetPlinth, Crown, Back, Sides, Frame, Glazing, Pull`（后六项同样以 StageCabinet 开头）；同步重建 `ph/06_StageCabinet` 的互动阻挡 | 1500 |
| VanityMirror | x=3.70,5.02,6.34，y=60.643，z=1.713 | `se/VanityMirrorFrame, VanityMirrors, VanityMirrorBeads, VanityBulbHolders, VanityBulbs`；保留桌、抽屉与台面道具 | 1508 |
| CourtGate | (-28.30,3.582,-.501)，绕 Z +90° | `pu/CourtyardGateCrest, CourtyardGatePostFinials, CourtyardGatePiers, CourtyardGatePierCaps, CourtyardGateBars, CourtyardGateRails`。原墙口约 1.52 m，需扩到 y=2.482–4.682，并同步更新 `CourtyardFarWall` 与 `CourtyardWallCap`、移除原 `ph/08_CourtyardGate`。只替换门本体无法得到净宽 2.2 m | 2420 |
| MainCurtain | (0,42.88,.867) | `st/MainCurtain, CurtainTwistedTie, CurtainTieKnot, CurtainTasselCords, CurtainTasselCaps, CurtainTasselSkirts, CurtainTasselThreads, CurtainGoldHem, CurtainHemButtons`；保留大台口、装饰拱和翼室墙体 | 7028 |
| StageTrap | (0,45.38,.867) | 新件；从中央台沿 y≈42.38 往后台 3 m，需在 `st/BowedStageDeck` 及 `ph/06_BowedStageDeck` 开洞，禁止只把框压在旧台板上 | 1060 |
| PromptBox | (0,42.57,.867) | 新件；台口中心保留窥缝朝 +Y。审图在台沿中央切孔，并仅去掉 `st/ApronGuard*`、`ApronStanchionShoe`、`ApronFootlight*` 被门罩替换的 x≈±.64 m 片段。运行时同步处理 `ph/06_ApronGuard` 中央开口；不删整排 | 552 |
| WindMachine | (8.95,59.35,.85) | 新件；`se/HoldingCallBoard` 候场区附近，保留过道 | 1076 |
| ThunderSheet | (10.60,59.70,.85) | 新件；与风声鼓同区，避免压住 `se/WaitingBench*` | 1028 |
| Metronome | (-.15,42.22,-.857)，绕 Z≈-1.25 rad | 新件；`hh/ConductorPodium` 指挥台。试摆使用首批 `ConductorDesk`（根点 0,42.44,-1.90，Z=-90°）台面的空位。旧谱架隐藏区沿用首批，只裁中间这一架 | 328 |
| LockerWall_RackBay | (-13.38,10.087,0) | 只换三号衣架段：`pu/CloakroomShelf, CloakroomCoatRails, CloakroomCoatHooks, CloakroomHookBases, CoatHangers, CloakroomCoats` 在 x=-13.837…-12.923 的第三格子集，已有左右接缝柱尽量保留。隐藏 `pu/CoatBay03` 全部牌面及字，保留 01/02/04/05。新牌及文字定位面积已留空，可用「03-X」等体系而非重复 01–05 | 1600 |
| Item_Mask | 手持、查看偏移见 `CarryLooks_proposal.json` | 替换上一批同名 FBX；杏仁孔有真开口，薄缘及锦带为几何 | 732 |
| Programme、Ticket、Tag、Score、Gel 的 Patina 版本 | 沿 C7-01 位置和使用方式 | 均重新做纸纹/饰线或金属细节，Gel 仍叫 `Gel`，深色划痕与压条不变交互材质；原物替换在接入时做 | 248/44/308/100/360 |
| StageManagerDesk_Patina | (11.24,52.58,.852)，Z 旋转 π | 换 C7-01 版本；四盏个人灯、布线、接线箱、提词本与空铭牌 | 2568 |
| SceneryWagon_Patina | (-6.55,58.60,.85)，朝向选让背部朝观众 | 换 C7-01 版本；木立框、交叉支撑、画布背面与铸铁轮架 | 1760 |

## 净空复查

- **吊灯：**本包吊灯待机轴心 z=8.45 m，整体下移 6.00 m 后最低点约 z=1.33 m。灯横向最大半宽约 1.47 m。此处池座轴线 x=0，座椅最近中心 |x|=1.67 m，背顶约 z=1.142 m，留约 **0.19 m 垂向**；椅面/扶手更低。此高度可低过站立玩家头部，检修状态应阻止玩家从正下方穿越。两侧包厢远在灯横向包络之外；原 `ContinuousBoxFascia` 曲线仍建议审图时复查，不把估算当物理证据。
- **活门：**舱口 x=[-1.10,1.10]、y=[44.28,46.48]；井壁外缘约 x=±1.205、y=[44.175,46.585]；舞台 z=.867 m，井深最底约 z=-2.31，活动平台到位顶面约 z=-1.86，乐池地板 z=-2.13。虽然在相近高程，乐池后界 y=43.82，井壁前缘 y≈44.175，平面净距约 **.36 m**，不会切进乐池地板；没有自然连通，若要玩家从乐池进井，需另开连廊并核结构厚度。后台房间从 y=55.80 开始、地板 z=.85，无平面交叠。原舞台壳及靠前的乐池围护需由关卡接入时检查。
- **铁门：**门框内 x=±1.1、净高 2.2，格条实体宽 0.026 m；原门洞必须先按表扩。门轴藏在两侧柱内 x=±1.22，门扇完全打开时不得在轴侧叠留碰撞。建议门两边的 clearance/collision 在最终地图复查。
- **动作：**1 帧待机、50 帧终点；FBX 不包含动作动画。帧 50 是降下吊灯/开幕/翻盖/升降等动作到位。活门在 Blender 源文件中先降平台，到帧 24 后再掀盖；接入运行时沿用这个顺序以避免两个活动件相撞；ContractQA 在 1–50 帧选取十个点复核，舱盖与平台都没有相交。动态碰撞仅参见 `collision_proposal.json`。接入可按相同材质合并锁定的木、铜装配以减少 draw call；吊灯在灯体活动节点内合并，吊索仍独立，两层发光材质保持分开。不合并需要逐盏点亮的镜灯/监督台灯，也不合并幕布的两个状态或铁门两扇。钥匙形物件、纸件无实体碰撞。

## 重出包与审图（只读链接原图）

```sh
cd ~/Dev/NullSpace
d=Tools/Blender/ch7/props2
b=/Applications/Blender.app/Contents/MacOS/Blender
"$b" -b -t 4 --python-exit-code 11 --python "$d/build.py" > "$d/Build.log" 2>&1
"$b" -b "$d/C7_Props2.blend" -t 4 --python-exit-code 12 --python "$d/review.py" > "$d/Review.log" 2>&1
```

`C7_ONLY` 用逗号选机位。原件仅在审图时隐藏或裁出开口，不写回地图。建议先试跑 `c7p_cloak`、 `c7p2_trap`、`c7p2_cabinet`：确认衣物没有穿柜、台板切口和灯柜纹理正确后，再批量渲染。手持、披挂、纸类特写、侧台、景片车都引用 C7-01 的 after 作为精修前的对照。


## 审图后的摆放修正

- **钟与铃：**前厅仰视保留原拱和眼高，钟盘是独立清晰的齿刻钟面；衣帽间铃挪到原服务铃位置，旁边的寄存牌托盘不动。
- **吊灯、幕布和铁门：**从降下状态复核大厅座椅、两侧包厢；幕布正反两套不同时显示。门内外对照以及动作图使用相同原场景和扩洞方案。
- **灯柜、镜和后台：**灯柜玻璃与两门把手可读，开启后能看见灯胆；原场景中柜前的装饰尖头在原图中同样存在，不是新灯柜零件。化妆镜各个灯泡是独立子网格；风声鼓、雷声板不挤走候场长椅。材质图验收时把雷声板的 UV1 从木纹图块改到黑铁图块，重新导出与回读；[最后单件官方复检](ThunderTrimAssetQA.json) 零错误。
- **活门和提词箱：**活门盖静置齐平；从井道回看顶口。提词箱从里面对窥缝看，中央旧栏杆/脚灯需在正式接入时按表裁短。审图开洞不改原文件。
- **乐池、衣帽间与手持：**节拍器改到上一批指挥台台面而非压到原灯上。寄存柜替换第三个开间、一旁仍有挂衣；手持和检查镜头分别看半脸轮廓及杏仁眼洞。纸类几何图不显示图集版面，改前与精修后纸纹应看 Cycles。

## 当前检验

- 面数：21/21；回读：21/21；项目资产 QA：22/22 文件通过，错误共 0 项。参见 [AssetQA.json](AssetQA.json) 和 [警告明细](QA_警告说明.md)。
- UV2 / AO：实际源网格合计 17675 个面，报告异常 0 项；净空：CourtGate 0/1681 射线被挡、StageTrap 0/1681 射线被挡。如有阻挡，记录在 [ContractQA.json](ContractQA.json)，不要将该位置直接认定为可走。
- [Review 图片目录](review/INDEX.md)：此更新时实际有 55 张 `geometry/` 几何/材质色览图和 55 张 Cycles 材质光照图。几何览图和 Cycles 不等价，前者优先确认轮廓、装配和通行，后者确认材质磨损与照明。
