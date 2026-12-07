# Early-R1 返修交接

以后接到小道具需求，先确认要放在哪个正式关卡、真实造型及尺寸、面数预算，并写简报和玩家视角的机位；新的简报交 lead 批准后再做。只在独立 worktree 动手，按该章的造型与用材要求制作，不套别章的脚本。本轮是指定返修，简报明确免去等批准的暂停。交模型前，项目几何/引用校验、碰撞指纹和实机同相机三联图都要单独过，几何通过不能代替画面验收。

范围是前三批 13 件。第 4、5 批只复制与自查，没有返修或接进关卡。8 个 .blend 的 SHA-256 与原件逐个相同。无新增玩法、碰撞或门色；关卡 JSON、编译房壳及共享着色器不入提交。均为自制，未下载第三方素材。

## 返修和摆位

| 道具 | 正式关卡／房间 | 返修 | 三角面 / 预算 | 三联图 | 画面自评 |
|---|---|---|---|---|---|
| 墙脚双列百叶风口 | `Level_01_Entry / Room_A` | 百叶和四个固定点改为一体布局；精简螺帽段数、去旧共面，改 Art_v2 槽色和墙面原点。 | 880 / 900 | [近](../../../Screenshots/art_shots/early_r1_release/Early_C1_ServiceVent_near_compare.jpg) / [远](../../../Screenshots/art_shots/early_r1_release/Early_C1_ServiceVent_far_compare.jpg) | 自评达标。远位改到走廊内，叶片和两列分界可辨。 |
| 旧第二章物流卷线挂架 | `Level_C1M_C1_Conveyor / Room_H` | 固定背板、两跨桥和束紧卷线；归入第 1 章物流翼，不新增按钮、接口或发光。 | 1582 / 2100 | [近](../../../Screenshots/art_shots/early_r1_release/Early_C2_ConveyorCableRack_near_compare.jpg) / [远](../../../Screenshots/art_shots/early_r1_release/Early_C2_ConveyorCableRack_far_compare.jpg) | 自评达标。纠正后贴住西墙，近景看见卷线而不是背板，远处不抢门。 |
| 长凳无字小册 | `Level_C1M_07_WayBack / Room_C` | 封皮、书口和书脊改为同一闭合网格，保留书签；不加字。 | 176 / 750 | [近](../../../Screenshots/art_shots/early_r1_release/Early2_C1_BenchBooklets_near_compare.jpg) / [远](../../../Screenshots/art_shots/early_r1_release/Early2_C1_BenchBooklets_far_compare.jpg) | 仍有问题。近看能读书口，暗凳上的封面远看太弱；只算近景配角。 |
| 屋顶内侧雨水口 | `Level_06_Outside / Room_FY` | 保留真实排水口，错开暗底、前沿、滴口，主视面使用章内色块。 | 276 / 650 | [近](../../../Screenshots/art_shots/early_r1_release/Early3_C1_ParapetScupper_near_compare.jpg) / [远](../../../Screenshots/art_shots/early_r1_release/Early3_C1_ParapetScupper_far_compare.jpg) | 仍有问题。近景能看出开口，远景和浅墙对比偏弱；不加高亮或交互提示。 |
| 漫画仙人掌 | `Level_C3_T1_FirstCrease / Room_H` | 保留形体，对叶团、盆的圆面平滑处理，改纯槽色，不交纹理或 UV2。 | 2464 / 2600 | [近](../../../Screenshots/art_shots/early_r1_release/Early_C3_ComicPricklyPear_near_compare.jpg) / [远](../../../Screenshots/art_shots/early_r1_release/Early_C3_ComicPricklyPear_far_compare.jpg) | 自评达标。平滑叶片暗步，和陶鸟组成窗下小角。 |
| 陶盘和三颗橙子 | `Level_C3_T1_FirstCrease / Room_P` | 改为三颗暖橙圆果、两下一个搭靠，压减面数；画面走漫画槽色和轮廓。 | 2090 / 2200 | [近](../../../Screenshots/art_shots/early_r1_release/Early2_C3_ComicFruitDish_near_compare.jpg) / [远](../../../Screenshots/art_shots/early_r1_release/Early2_C3_ComicFruitDish_far_compare.jpg) | 自评达标。三颗球形成自然堆叠，近景不再像饼干。 |
| 釉陶鸟 | `Level_C3_T1_FirstCrease / Room_H` | 配色、轮廓和比例不改；仅平滑圆面，保留眼、赭黄嘴和深蓝颈纹。 | 900 / 1200 | [近](../../../Screenshots/art_shots/early_r1_release/Early3_C3_CeramicBird_near_compare.jpg) / [远](../../../Screenshots/art_shots/early_r1_release/Early3_C3_CeramicBird_far_compare.jpg) / [3 m](../../../Screenshots/art_shots/early_r1_release/Early3_C3_CeramicBird_check_3m_compare.jpg) | 自评达标。1.55 m / 3 m 能看出墨线、眼、嘴和深蓝颈纹，5.25 m 主要看轮廓。 |
| 讲桌暖水瓶和搪瓷杯 | `Level_C4_School / Room_301` | 保留瓶体比例，独立搪瓷/漆钢掉瓷、金属卷边与刷痕；新增面积 UV2 和 AO 数据。 | 1600 / 2200 | [近](../../../Screenshots/art_shots/early_r1_release/Early_C4_TeacherFlask_near_compare.jpg) / [远](../../../Screenshots/art_shots/early_r1_release/Early_C4_TeacherFlask_far_compare.jpg) | 自评达标。落到实际桌面，杯瓶避开地图和粉笔盒，近景可读。 |
| 军绿斜挎书包 | `Level_C4_School / Room_304` | 军绿织纹、帆布翻盖、扣件与真实平织斜挎带；保留接触关系。 | 860 / 2400 | [近](../../../Screenshots/art_shots/early_r1_release/Early2_C4_CanvasSatchel_near_compare.jpg) / [远](../../../Screenshots/art_shots/early_r1_release/Early2_C4_CanvasSatchel_far_compare.jpg) | 自评达标。翻盖和肩带朝过道，远处不抢已有提示。 |
| 直柄高粱扫帚和长柄簸箕 | `Level_C4_School / Room_503` | 1.21 m 直木柄、扁平高粱束、约 .90 m 长柄簸箕、贴墙双柄；去掉深藏束毛。 | 680 / 2600 | [近](../../../Screenshots/art_shots/early_r1_release/Early3_C4_BroomAndPan_near_compare.jpg) / [远](../../../Screenshots/art_shots/early_r1_release/Early3_C4_BroomAndPan_far_compare.jpg) | 自评达标。柄顶靠墙、簸箕口朝外，靠墙一组不侵占主通路。 |
| 凹槽石样 | `Level_C5_Monument / Room_W1` | 整块石材凹槽，暖浅石与暗底座，按章石纹和粗糙度；取消人为深浅条纹。 | 264 / 2000 | [近](../../../Screenshots/art_shots/early_r1_release/Early_C5_FlutedStoneSample_near_compare.jpg) / [远](../../../Screenshots/art_shots/early_r1_release/Early_C5_FlutedStoneSample_far_compare.jpg) | 自评达标为成组背景。近处能读凹槽；远处只读整组和层次。 |
| 档案与半卷图纸 | `Level_C5_Monument / Room_W1` | 制成书口、纸纤维和无字剖线；档案与低石座一体放在西拱廊，不塞 4 cm 深书架假层。 | 572 / 2000 | [近](../../../Screenshots/art_shots/early_r1_release/Early2_C5_ArchiveFolio_near_compare.jpg) / [远](../../../Screenshots/art_shots/early_r1_release/Early2_C5_ArchiveFolio_far_compare.jpg) | 仍有问题。纸边和卷口可读，暗处墨线不够清晰；不报近景细节完全达标。 |
| 方座石瓮 | `Level_C5_Monument / Room_W1` | 双耳改为厚身几何石瓮、凹口和方座，使用平滑法线与暖磨面石，去掉环状色带。 | 2616 / 3500 | [近](../../../Screenshots/art_shots/early_r1_release/Early3_C5_LimestoneAmphora_near_compare.jpg) / [远](../../../Screenshots/art_shots/early_r1_release/Early3_C5_LimestoneAmphora_far_compare.jpg) | 整体形体达标。无双耳或环状色带；石材近看仍比房壳略斑驳，不算完全同档。 |

## 四项自检

1. 项目 Blender QA：13 件均按件给预算，六件写实件给 `--expect-lightmap-uv`。UV2 用面积比例归一；按 1024 目标留 5 px，面积利用率 36.7–69.5%，面积加权 p95/p5 最坏 1.234，叠岛面积为零。不烘光的七件只交 UV0。贴图为独立 512² PNG，FBX 不嵌入。FBX 回读时的单色告警，对 C1/C3 是本章有意平涂；C4/C5 的独立 base map 走 Materials.json，裸 FBX 本来不带贴图。写实件 UV0 的平铺重叠不用于光照烘焙；UV2 单独校验。墙件的原点在背板中间，负的 lowest_z 不代表悬空。
2. art_check：补拍修正后的暂存引用检查通过：389 组摆位，578 个必需文件。
3. 碰撞指纹：`LevelSceneFingerprint.GenerateAndDumpBatch` 改前/改后各一份；91 个场景、13,383 条 `Collision/` 记录，逐文件完全一致。证据 `Logs/early-r1-fp/collision-diff.txt`。
4. Unity 三联图：`Screenshots/art_shots/early_r1_release/` 有 27 组。逐个看近/远并比对参考；对卷线架、通风格栅和陶鸟看了原分辨率。首轮发现壁挂朝向、讲桌地图、书包朝向和扫帚接墙问题，改后复拍；补拍把通风口远机位移回可站立的走廊。上表明确列出未完全达标的低对比和墨线。

`SOLVER=0 Tools/verify.sh edit`：关卡生成通过，EditMode 4507/4507 通过，0 失败。日志 `Logs/early-r1-verify-edit-final.log`；测试结果 `TestResults/EditMode.xml`。初次自动模式因额外启用不在本任务范围的求解器检查而结束为非零，初次自身的生成和 EditMode 已通过；最后一次用书面任务要求的生成 + EditMode 范围干净复跑。

## 第 4、5 批：只读自查，不返修

共同基线：8 件原来都没有施工 brief、机位、进关画面。原脚本全部 960² 贴图、FBX 嵌入贴图、UV2 一三角一格、平直面；C1/C3 不应提交 UV2，C4/C5 要重展开、用 2 的幂独立贴图。隐藏面栏只报告原 QA 确认的共面状态，零报告不代表被覆盖面一定不存在。

| 批 | 件／原尺寸（米） | 结构、材质、隐藏面和法线自查 | 结论 |
|---|---|---|---|
| 4 | 维修盔与窄架 .35×.27×.17 | 帽宽符合成人作业盔量级；帽壳应平滑，架可硬边；色块可保留，原 QA 无背靠背警告；先定在固定检修墙。 | 可以按本轮方法修。 |
| 4 | 墨水壶和蘸水笔 .31×.17×.16 | 合理桌面尺寸；瓶肩/瓶口平滑，蘸笔金属勿亮成机关；无已报隐藏面对，漫画只用槽色。 | 可以按本轮方法修。 |
| 4 | 空试管架 .24×.13×.18 | 教学架大小合理；孔、管口与空膛要在实机可读。原平涂不表现磨砂玻璃或漆木，改写实贴图与曲面法线；无已报隐藏面对。 | 可以按本轮方法修。 |
| 4 | 石灰岩托座 .24×.20×.29 | 断面尺寸可信，但墙外挂造型要先对到真实承托关系，原纯色色带不支持 Boullée 石层；硬边保留、滚转边修法线；无已报隐藏面对。 | 要重做材料与挂接形体。 |
| 5 | 折边废纸篓 .26×.21×.24 | 室内小篓量级恰当；斜折边保硬边、重复压边去面，内底 1 对背靠背。保持低对比，不像可推容器。 | 可以按本轮方法修。 |
| 5 | 条纹靠垫 .42×.27×.11 | 小靠垫尺寸合理；外轮廓要还是软布，椭圆边和平滑法线；漫画织物以槽色表现，不用噪声；无已报隐藏面对。 | 可以按本轮方法修。 |
| 5 | 双层饭盒与筷套 .27×.20×.09 | 两层叠盖结构可用，但看起来略像大餐盒；拉丝铝、织纹与磨损按学校做，圆角平滑，锁扣保硬边；无已报隐藏面对。 | 可以按本轮方法修，先对年代尺寸。 |
| 5 | 石质莨苕碎件 .34×.23×.12 | 碎片尺度可用，但叶饰会偏离 Boullée 的素面几何；原石纹和曲面法线不达标；无已报隐藏面对。 | 建议不做；若要求保留就改成建筑剖面样块。 |


## main 原件清理位置（只列给 lead，不由本分支删除）

```text
~/Dev/NullSpace/Tools/Blender/EarlyChapterDetails/
~/Dev/NullSpace/Tools/Blender/EarlyChapterDetails2/
~/Dev/NullSpace/Tools/Blender/EarlyChapterDetails3/
~/Dev/NullSpace/Tools/Blender/EarlyChapterDetails4/
~/Dev/NullSpace/Tools/Blender/EarlyChapterDetails5/
```

第 4、5 批在返修 worktree 保留未修改本地副本，清理 main 前请先决定后续保管处，不应误以为这两批已提交。

## 遗留与限制

- 现有 ArtParts 配方能接 base map 和粗糙度/金属度常数，但不读每像素粗糙度图或 FBX 顶点 AO。粗糙度图和 AO 数据随源保留；在不改生成器、不重编房间的限制下，不能把它们算成 Unity 已应用的 AO 或烘焙。最终画面按实际光照判断。
- 远景照片不是给小册、排水口或墨线做辨识拷问；仍有低对比项，不能把 27 张出图当成全数画面通过。详见上表。
- 没有推送或合并；截图和打包文件不入库。
