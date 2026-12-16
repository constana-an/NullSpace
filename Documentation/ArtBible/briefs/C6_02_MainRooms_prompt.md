# 美术任务 C6-02：第 6 章主线五个室内房间 + 客房廊北墙（2026-12-04）

按[资产流程](../Blender_Asset_Pipeline.md)核实本轮版本、授权和审阅记录。旧交接仅作对照，沿用仍有效的验收结果。

~~~text
/goal 把 HALL、LANE、UP、BATHG、SVC 五间主线室内和 GUESTC 北墙做完整。核对六处同机位实景、通路、编译哈希及碰撞，交可重建的陈设和逐房证据。
前置为 C6-01 的 BATH 和 GUESTC 成果。核对当前编译器及房间哈希。
在指定独立工作树按 AGENTS.md 和审阅记录复核。只提交本轮路径，不切换分支、不合并、不推送。交中文 HANDOFF。
按 Documentation/ArtBible/briefs/C6_02_MainRooms_prompt.md 核对范围、验收和证据位置。只补本轮缺项，验收后停止。
~~~

## 规格与原始对照

~~~plain
原 C6-01 的 props/qa/*.fbx 只用于质检。另存本轮结果，不把临时质检文件提交。

【1. 对照资料】
1. Documentation/Architecture/Engineering.md：「关卡数据与房间坐标约定」「外观层契约」、手工部件 / ArtParts 段、「已知坑」
2. Documentation/ArtBible/Blender_Asset_Pipeline.md 和 Ch5_A4_Blender_Lookdev_Rules.md
3. Documentation/ArtBible/Chapter6_SnowInn_Direction.md（色板、建筑语汇、光照）
4. Documentation/GDD/c6/zones/Act1_*.md、Act2_*.md、Act3_*.md 里这几个房间的玩法（Room_HALL、Room_LANE、Room_UP、Room_BATHG、Room_SVC）
5. C6-01 的产物：Tools/Blender/ch6/inn/briefs/HANDOFF.md、SnowInnDressing.json 的写法、iparts.py 里从 props/*.blend append 的函数
6. 原候选库：Tools/Blender/ch6/inn/overnight_candidates/ 下的 SELECTION.md、README.md、ASSET_INVENTORY.csv、PROVENANCE.md
7. 机位文件 Tools/ArtShots/c6_02.json（lead 写好，11 个机位），以及每个机位 "ref" 指向的第 5 章截图（用图片查看工具实际打开看）

【2. 质量线（和 C6-01 相同）】
- 低多边形 + 平直着色，颜色只用编译器色板 ipal.py 的键（需要新颜色按方向文档 §2 加键）。
- 房间壳由编译器生成并烘光，陈设放进编译器和房间一起烘光（不用 ArtParts），有接触阴影，不悬空、不和地面共面。
- 陈设按功能成组、靠墙靠门，讲得出谁在这里做什么；不散放在房间中间。
- 同机位和第 5 章参照图并排不掉档。几何 QA 全过但画面掉档 = 不合格。
- 预算：每件 ≤ 3000 三角面；每个房间陈设合计 ≤ 25000。

【3. 第 6 章的玩法禁区（所有房间通用）】
本章玩家靠这些东西解谜，陈设不能长得像它们，否则会被当成线索：
- 不放行灯、灯笼、烛台或任何发光件（行灯是玩法道具，也是夜里唯一的暖光）。
- 不放边长 0.7–1.3 m、方方正正的木箱 / 箱形家具（会被认成可推的 Box_1）。
- 不在地面放方形托盘、垫板、地垫边框（会被认成压板 Tray / Plate）。
- 不铺有光泽的浅色地面块（会被认成冰面 iceFloors）；也不把东西放在冰面上。
- 不做像障子、门、窗、可开柜门的墙面件（客房廊的谜题就是「障子后面有房间」）。
- 朱红只给可重连门框（红框门）。
- 不加水、声音、粒子和动画；不加文字。

【4. 候选库的用法】
- 从候选库的单件 .blend 取模型（不要从图库连灯、墙、底座一起拿），按 C6-01 的方式复制成 Tools/Blender/ch6/inn/props/<名称>.blend（每件一个对象，原点在底面中心，Z 向上、−Y 为正面，米制），在 SnowInnDressing.json 里写 { "id", "source": "props/<名称>.blend", "position", "yaw" }。
- 候选里没有、但房间需要的件（例如下足箱、帐场的矮台、挂衣钩、长凳），自己建模，或按已允许的方式下载（许可允许商用和修改，CC0 优先，CC-BY 要署名；下载当时就在 Documentation/ThirdPartyLicenses/README.md 登记 URL、作者、许可、SHA-256、修改情况、使用范围；原件放 Tools/Blender/third_party/<名称>/）。
- 候选库里的室外件（低篱、枯草、冻土、雪石沿、雨链、手橇、干柿）这次不用，留给之后的室外批次。
- 用到的候选件，在 SELECTION.md 末尾加一节「C6-02 已采用」，写清用在哪个房间。

【5. 六个房间】
坐标都是房间局部坐标：原点 = 地板顶面中心，北 = +Z，东 = +X；门洞净宽、净高都是 2.2 m；墙门的「中心」= 沿墙方向的 offset（南北墙沿 +X，东西墙沿 +Z）。
每个房间通用的留空规则：每扇门内侧 1.5 m 深、门宽两侧各加 0.4 m 的范围；门和门之间的步行通道（宽 ≥ 2.2 m）；关卡 JSON 里的 iceFloors、fixtures（Tray / Plate）四周 1.0 m；存档出生点周围 1.5 m。下面每个房间给出的「必须留空」「可布置区」是这些规则落到具体坐标的结果，以它为准；如果你算出来和关卡 JSON 不一致，以关卡 JSON 为准并在 HANDOFF 里写明。

Room_HALL —— 大堂（第一幕「傍晚」，箱子从这里出发）
- 10 × 4.5 × 8（x −5..5，z −4..4），封顶
- 门：西墙 Socket_HALL_01（z = 0，Fixed，PlayerOnly，从雪院孤门正面进来）；东墙 Socket_HALL_02（z = −2，红框可重连）
- 玩法：箱子 Box_1 初始在 (−3, 0, −2)；冰面 IceF_HALL_1 中心 (1.5, 0, −2)、7 × 1.2（x −2..5，z −2.6..−1.4）；玩家从箱子西侧把它沿冰面推向东门
- 必须留空：南半部 z ∈ [−3.4, −0.6] 全长（箱子、冰面、推箱站位）；西门内 x ∈ [−5, −3.5]、z ∈ [−1.5, 1.5]；东门内 x ∈ [3.5, 5]、z ∈ [−3.5, −0.5]；西门到箱子西侧（约 (−4.2, 0, −2)）的走法
- 可布置区：北半部 z ∈ [1.6, 4]（帐场 / 前台、茶台、休息角）；西门北侧玄关 x ∈ [−5, −3.6]、z ∈ [1.5, 4]（鞋凳、木屐垫、轮雪鞋）；南墙 z ∈ [−4, −3.6] 只放贴墙薄件
- 建议内容：玄关（杉木鞋凳 + 木屐垫，可加一对轮雪鞋）、帐场（合上的线装账册，空间够再加合盖砚台）、窄杉木茶台 + 茶托（和菓子碟可省）。这是玩家进旅馆看到的第一个室内房间，要一眼读出「有人经营的旅馆」。

Room_LANE —— 冰槽回廊（第一幕傍晚、第二幕深夜都会来）
- 14 × 4 × 6（x −7..7，z −3..3），封顶
- 门：西墙 Socket_LANE_01（z = 0，Fixed）；东墙 Socket_LANE_02（z = 0，Fixed，ObjectOnly 送货口）
- 玩法：冰面 IceF_LANE_1 中心 (−1.75, 0, 0)、10.5 × 1.2（x −7..3.5，z −0.6..0.6）；托盘 Tray_LANE / 压板 Plate_LANE 中心 (4, 0, 0)、内径 1.6；箱子沿冰面滑到托盘，第二幕再从托盘推进东边送货口
- 必须留空：z ∈ [−1.6, 1.6] 全长；托盘四周 1.0 m（x ∈ [2.2, 5.8]）；东门内 x ∈ [5.5, 7]
- 可布置区：北墙带 z ∈ [1.9, 3]、南墙带 z ∈ [−3, −1.9]，只放低矮或贴墙的件
- 建议内容：回廊的后勤味道，2–3 组即可（例如墙挂蓑衣、靠墙的木雪箆、草扫帚；后勤和浴区的桶要区分）。房间本身要靠编译器的柱、长押、踢脚和格天井撑起来，陈设不要多。

Room_UP —— 二层回廊（第二幕「深夜」起点）
- 10 × 4 × 6（x −5..5，z −3..3），封顶，世界 y = 2.5
- 门：四面墙正中各一扇：南 Socket_UP_01（x = 0，从庭池上来）、北 Socket_UP_02（x = 0）、东 Socket_UP_03（z = 0，去支线「无门之间」）、西 Socket_UP_04（z = 0，去支线「屋根裏」）
- 存档出生点 (0, 0, −1.5)，朝北
- 必须留空：十字通道 x ∈ [−1.5, 1.5] 全深、z ∈ [−1.5, 1.5] 全宽；出生点周围 1.5 m
- 可布置区：四个角，每角约 x ∈ [2, 5] 或 [−5, −2]、z ∈ [1.8, 3] 或 [−3, −1.8]
- 建议内容：公共休息角（收好的棋具 + 熄着的圆陶火钵，火钵不加煤、光、焰），其余角放矮几、坐垫或收叠的草席卷；保持对称而不呆板。这是第二幕开场第一眼，四扇门都要清楚可读。

Room_BATHG —— 浴场门口（第二幕深夜终点、第三幕清晨经过）
- 10 × 4 × 8（x −5..5，z −4..4），封顶
- 门：西墙 Socket_BATHG_01（z = −2，红框可重连，ObjectOnly，箱子从这里进来）；南墙 Socket_BATHG_02（x = −3，Fixed）；东墙 Socket_BATHG_X（z = 2，Fixed，出口，由压板供电）
- 玩法：冰面 IceF_BATHG_1 中心 (−1.75, 0, −2)、6.5 × 1.2（x −5..1.5，z −2.6..−1.4）；托盘 Tray_BATHG / 压板 Plate_BATHG 中心 (2, 0, −2)、内径 1.6；箱子沿冰面滑进托盘，第三幕当垫脚
- 必须留空：z ∈ [−3.4, −0.6]、x ∈ [−5, 3.8]（冰面、托盘、箱子周围）；南门内 x ∈ [−4.5, −1.5]、z ∈ [−4, −2.5]；东门内 x ∈ [3.5, 5]、z ∈ [0.5, 3.5]；南门、托盘、东门三者之间的走法
- 可布置区：北半部西段 x ∈ [−5, 2]、z ∈ [1.6, 4]；东南角 x ∈ [3.4, 5]、z ∈ [−4, −3.6] 只放贴墙薄件
- 建议内容：浴场前室——下足箱（鞋柜，自建，注意不要做成方箱：做成高而浅的格架，深 ≤ 0.45 m）、长凳、挂衣钩。不要在门上挂暖帘（会遮门）。

Room_SVC —— 检修通道 / 后勤（第三幕「清晨」）
- 4 × 4 × 14（x −2..2，z −7..7），封顶
- 门：南墙 Socket_SVC_01（x = 0）；北墙 Socket_SVC_02（x = 0）；西墙 Socket_SVC_03（z = 3，去支线「石灯之铃（下）」）
- 必须留空：中间步行带 x ∈ [−1.2, 1.2] 全长；三扇门各自的门内区域；西门对面东墙 z ∈ [1.5, 4.5] 也不放（玩家从西门进来正对这里）
- 可布置区：东西两侧墙带 x ∈ [1.4, 2] 和 [−2, −1.4]，只放深 ≤ 0.6 m 的件，避开上面的门区
- 建议内容：旅馆后勤——闭盖腌菜桶、窄搁板上的冬萝卜备菜板、稻草席卷、空竹箕、草扫帚（和 LANE 用的不要重复同一件）。通道长，按「备料段 / 杂物段」分两三组，留出空墙节奏。

Room_GUESTC 北墙 —— 补 C6-01 合并后留下的空白
- 合并后玩法改了：北墙原来的障子 Shoji_GUESTC_N 已经去掉（背后不再有房间），行灯 Lamp_GUESTC 现在一开始就放在北边灯座 LS_GUESTC_N (−1.6, 0, 2.9) 上；东墙障子 Shoji_GUESTC_E 和灯座 LS_GUESTC_E (2.9, 0, −2.4) 不变。lead 合并时已按新关卡重编了 GUESTC，北墙现在是一整面空墙。
- 要做：北墙 x ∈ [−0.2, 4] 这段的墙面处理，让它读成「客房廊的一面墙」而不是「少了东西」。可以用腰板、细柱分间、一件贴墙的薄挂件，或一件低矮的地袋（高 ≤ 0.9 m、深 ≤ 0.45 m）。
- 绝对不能像障子、门、窗、壁橱门（见第 3 节）：玩家会以为后面还有房间。
- 必须留空：灯座 LS_GUESTC_N 周围 1.2 m；你在 C6-01 摆的西北矮柜组保持不动。
- 改完重编 Room_GUESTC。

【6. 做法和顺序】
1) 基线截图（改动之前）：Tools/art_shots.sh Tools/ArtShots/c6_02.json --out Screenshots/art_shots/c6_02/baseline
2) 按第 5 节给每个房间在 SnowInnDressing.json 里加 "kind"（需要新的房间类型就在编译器里加，比如大堂 / 后勤）和 "props"，先选件、摆位，编译：
   Tools/Blender/ch6/inn/compile_level.sh Level_C6_SnowInn Room_HALL Room_LANE Room_UP Room_BATHG Room_SVC Room_GUESTC
3) 出三联图：Tools/art_shots.sh Tools/ArtShots/c6_02.json --before-dir Screenshots/art_shots/c6_02/baseline/after
   打开全部 11 张 *_compare.jpg，和参照图逐张比；构图不对、挡了门或玩法、掉档，就回到 2) 改。这一轮由你自己把关，不用等 lead。
4) 如果改了 compile_inn_room.py / iparts.py / ipal.py / igeom.py / ihash.py：Assets/_Project/Art/CompiledSnowInn/ 下所有已编译的房间都会过期，要 FORCE=1 全部重编（包括 Room_BATH 和各个沙盒），最后全部 FRESH。哈希仍然要 ihash.py 和 SnowInnLevelStyle.cs 的 HashOf 两边一致。
5) 碰撞提案：按实际外形写 Tools/Blender/ch6/inn/briefs/c6_02_collision.json（高于 0.3 m、占地超过 0.4 × 0.4 m、玩家走得到的件都要有盒子，房间局部坐标，按关卡 JSON 里 Block 的写法）。你不能改关卡 JSON，由 lead 加。

【7. 自检（四项结果都写进 HANDOFF）】
1) Blender 质检：每件新用的陈设导出到 Tools/Blender/ch6/inn/props/qa/<名称>.fbx（只用于质检，不提交），运行
   /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/qa/nullspace_asset_qa.py -- \
     --fbx <这次新用的 qa/*.fbx> --max-tris 3000 --out Tools/Blender/ch6/inn/props/AssetQA_c6_02.json
   ERROR 必须清零；「flat colour only」在第 6 章是预期结果，统一说明一次；其余警告要么修，要么逐条写理由。
2) python3 Tools/art_check.py 必须 ok。
3) 碰撞指纹。对照原基线 2353bb4e 或本轮指定的改前版本，独立保存输入，改前改后各跑一次
   unity run "$PWD" --editor-version 6000.3.28f1 -- -executeMethod NullSpace.EditorTools.LevelSceneFingerprint.GenerateAndDumpBatch -fingerprintOut <目录> -logFile Logs/fingerprint.log
   只 diff Collision/ 行，必须为空。
4) 三联图：第 6 节 3) 的最终版，每张写一段说明：画面里有什么、每组陈设为什么在那里、有没有碰第 3 节和第 5 节的禁区、和参照图比还差什么。

【8. 提交与交付】
- 在指定的本地分支提交（可以分两三次），逐个 git add 明确路径。
  要包含：SnowInnDressing.json、props/*.blend、编译器和哈希的改动（如果有）、SnowInnLevelStyle.cs（如果改了）、重编后的 CompiledSnowInn 产物、third_party/ 原件和许可、ThirdPartyLicenses/README.md 的登记、碰撞提案、AssetQA_c6_02.json、SELECTION.md 的「C6-02 已采用」、HANDOFF_c6_02.md。
  不提交 Logs/、Screenshots/、props/qa/*.fbx。
- Tools/Blender/ch6/inn/briefs/HANDOFF_c6_02.md（一页）：每个房间的陈设清单（来源：候选库 / 自建 / 下载 + 许可，三角面数）；三联图路径和逐张说明；四项自检结果；接受的警告及理由；碰撞提案摘要；没做完或拿不准的地方。
- 写完就停止，等 lead 验收。

【9. 禁止】
- 改关卡 JSON（Assets/_Project/Data/Levels/**）、生成脚本 Tools/LevelSolver/gen_c6_snowinn.py、玩法代码（Scripts/{Core,Player,Spatial,Rooms,Puzzles}/**）、测试、verify.sh；手改 .unity / .prefab
- 改门膜、门框颜色；改名、删除、遮挡运行时按名字查找的对象（门框、膜、行灯、灯座、障子、托盘、压板、冰面）
- 用许可不明、不允许商用或修改、或从其他游戏 / 影视扒出来的素材；下载了不登记；把下载的成品原样摆进房间
- Blender 或 Unity 跑不起来时伪造结果或绕过：直接在 HANDOFF 写「Blender 没跑成」或「Unity 没跑成」，附报错，然后停止
- 看不了图片时假装看过：如实写「无法查看图片」
~~~
