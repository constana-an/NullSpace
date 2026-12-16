# 美术任务 C6-E3：第 6 章 POND 池厅重做 + 院子陈设（2026-12-06）

按[资产流程](../Blender_Asset_Pipeline.md)核实本轮版本、授权和审阅记录。旧交接仅作对照，沿用仍有效的验收结果。

~~~text
/goal 按 C6-04b、E1、E2 的成果重做 POND 池厅和院落陈设。对照三幕同机位，水面、机关和支撑路线可辨。只改 E3 负责的文件和数据段。
在指定独立工作树按 AGENTS.md 和审阅记录复核。只提交本轮路径，不切换分支、不合并、不推送。交中文 HANDOFF。
按 Documentation/ArtBible/briefs/C6_E3_PondYards_prompt.md 核对范围、验收和证据位置。只补本轮缺项，验收后停止。
~~~

## 规格与原始对照

用户 2026-12-06 让负责人把 c6-playtest 合进 main（31b26f31），然后做室内三幕对比、机关件造型、窗光、POND 重做、院子陈设。三条线并行：L2 光照（子代理 c6-light2，art/c6-l2）、MECH 机关件（子代理 c6-mech-art，art/c6-mech）、E3 = 本单（制作方）。

~~~plain
【公共规则（三条线相同）】
背景：第 6 章「雪宿」Level_C6_SnowInn 已能完整通关（主解机器人、四条支线、测试全绿），29 间室内都已编译烘焙，外景做过 E1/E2，全章光照 C6-L1 和分幕观感 SnowInnActLook 已在。资深玩家评审 Documentation/Testing/Playtest_Ch6_ExpertReview_v1.md 和 agy 纸面评审 Playtest_Ch6_PaperReview_agy_v1.md 是这一轮的问题来源，先读它们的 §0–§2。
原交接中三条线的边界如下。
- L2 光照负责室内三幕明暗对比和窗光 / 光柱。
- MECH 机关造型负责纸拉门、冰面、冰墙、立门、箱子。
- E3 只负责 POND 池厅（水面、阀门、进水口、浮台可读性）和院子（SIDE / BFRONT / BYARD，YARD / COURT 补陈设）。原基线 31b26f31。
三条都从 31b26f31 切出。

规则：
- 先读 AGENTS.md（项目入口）、Documentation/ArtBible/Chapter6_SnowInn_Direction.md、Documentation/ArtBible/Blender_Asset_Pipeline.md、Tools/Blender/ch6/inn/briefs/HANDOFF_c6_l1.md、HANDOFF_c6_e2.md。
- 质量线：只和第 5 章 Boullée 比（Documentation/ArtBible/img/c3_comic/ch5_B_1.jpg、ch5_B_2.jpg）。给 lead 看的图必须是引擎内带光影的截图。
- 不改关卡 JSON、Tools/LevelSolver/gen_c6_snowinn.py、Scripts/Puzzles 里的玩法逻辑；不加碰撞体。新的可接触大件写成碰撞提案 Tools/Blender/ch6/inn/briefs/c6_<线>_collision.json。机制禁区（冰道、压板、阀门、浮台和水面活动范围、孤门前后 1.5 m、门洞前后、脚印雪地、#73 卡区）保持原样。
- 碰撞指纹：LevelSceneFingerprint 前后只比 Collision/ 行，必须一致（Documentation/Architecture/Engineering.md「生成器分两层」）。
- 编译房间新鲜度：改了会进房间 hash 的东西就要重编对应房间；交付时第 6 章 29 间编译房间全部 FRESH（逐间比 manifest.json 的 hash 和 python3 Tools/Blender/ch6/inn/ihash.py <关卡 JSON> <roomId>）。
- ArtParts.json 三条线都会改：只动属于自己的条目，新条目放成一整段连续的块，块里每条的 note 以 "[C6-L2]" / "[C6-MECH]" / "[C6-E3]" 开头，方便 lead 合并。
- 外部素材可以直接下载（CC0 优先），按 Documentation/ArtBible/Blender_Asset_Pipeline.md 外部素材登记 Documentation/ThirdPartyLicenses/README.md。
- 原磁盘预算要求 SHARDS=1，复用现有工作树与 Library，对比图用 JPG。交付前 df -h ~ 可用空间应 ≥ 8 GB，不够先报告。
- 同一工作树只跑一个 Unity 实例。批处理须独占 Logs/.verify.lock。不要列出完整进程命令或批量终止进程。
- 测试：Tools/verify.sh（生成 + EditMode）和 FILTER='LevelC6|IceLoopBusyPlayTests|SnowInn' SHARDS=1 SOLVER=0 Tools/verify.sh play-only，都要绿。python3 Tools/art_check.py --staged 通过。
- 截图：Tools/art_shots.sh <机位 json> --out Screenshots/art_shots/<线>/baseline 先拍基线；做完用 --before-dir 拍前后三联图，逐张打开看，不达标就回去改。机位支持 "act": "dusk" | "night" | "dawn"，每个主机位三幕都要看。
- 做完、自检通过、提交、写 HANDOFF（Tools/Blender/ch6/inn/briefs/HANDOFF_c6_<线>.md，中文）后停止。HANDOFF 写：每项做了什么、前后图路径和逐张说明（三幕分开）、自检结果、碰撞提案、没做到的和原因、需要 lead 处理的事。

【文件分工】
你可以改：ArtParts.json 里 Room_POND / SIDE / BFRONT / BYARD / YARD / COURT / GATE / LEDGE / DESCENT 的条目（新条目 note 以 [C6-E3] 开头）；Tools/Blender/ch6/ 下你的包和新包；compile_inn_exterior.py；compile_inn_room_options.py 里 POND / SIDE / BFRONT / BYARD 的条目；iparts.py 只能新增函数；SnowInnDressing.json 里 POND / SIDE / BFRONT / BYARD 的段；Scripts/Rendering/SnowInnWaterPresenter.cs（只改外观）。
不能改：compile_inn_room.py、igeom.py / ipal.py 已有函数、ihash.py STYLE_VERSION、SnowInnActLook.cs、SHD_SnowInn_Compiled / Sky（L2 在做光照）；纸拉门 / 冰面 / 冰墙 / 立门 / 箱子（MECH 在做）。
POND 是编译房间：改了它的 SnowInnDressing 段或房间选项就重编 POND（compile_level.sh），交付时它必须 FRESH。

【1. POND 池厅重做】
评审 §0 POND 行、§2 第 11 条 + lead：
- 灰泥贴图贴近看又大又糊（B18_POND_door、B19_POND_W_door）。
- 门牌白细字写在灰泥上，几乎看不见（POND-5）。
- 高低两层平台挡视线，从 POND-1 进门看不到全貌，不知道哪扇门在哪一层（B20_POND_E_in 被黑色台子挡住大半）。
- 整体主要是 ArtParts 表面拼起来的，弱于本章其他房间；池水是深色平面。
- 第三幕的倒影发现（静水里看到 LEDGE_01 的红门）是本关最好的时刻之一，水面质感必须为它服务：静水能清楚映出门，涟漪时打散。
要求：
- 做成一间可信的露天 / 半露天温泉池厅：石砌池沿、木平台与栏杆、屋檐和柱子、灯笼、雪落在开口边。参照第 5 章的材质密度。
- 层次可读：从 POND-1 进门，一眼看出上下两层和每扇门在哪一层（用台阶、栏杆、灯、材质区分层，不用文字）；被挡视线的黑色台子换成通透的木构（栏杆 / 格栅），不改碰撞。
- 门牌改成和本章其他房间一样的小木牌（深色字或刻字），远处可读。
- 灰泥换成合适尺度的贴图（有 texel 密度数字）。
- 水面：三幕下都像温泉水（黄昏暖反光、夜里深青带灯的倒影、清晨淡雾）；水位变化（阀门）、结冰（第二幕冻住的 B 池可以走）、静水 / 涟漪都要跟着正确显示——先读 WaterSystem / SnowInnWaterPresenter 搞清楚状态，再改外观。阀门、进水口、浮台已有部件（SM_SnowInn_BathValveWheel 等）检查是否需要重做。
- 机位：POND 至少 6 个（四个入口、上层俯视、倒影机位 = 第三幕主解里看 LEDGE_01 倒影的机位），三幕都拍；倒影机位再加「静水」「涟漪」两个状态。

【2. 院子陈设】
- SIDE / BFRONT / BYARD 是编译房间里的「院子模式」，编译器的院子模式忽略 SnowInnDressing（所以现在是空雪院，评审 §0：BYARD 是空雪院，地上有几块深色方块）。用 ArtParts 给它们陈设：雪覆盖的灌木、石组、竹篱、木桶、雪铲、晾架、柴堆、小石灯等，让三个院子各有一个主题（例如 SIDE = 小铜铃的灯笼庭、BFRONT = 结冰池边的前庭、BYARD = 柴房后院），和支线彩蛋呼应。
- 脚印雪地（footprints）、虚线圆、石灯（脚印起点）、冰池是机制，保持可读，不能被陈设挡住或混淆；BYARD「深色方块」查清是什么（脚印？），是机制就让它读成脚印，不是就去掉。
- YARD / COURT：E2 之后仍空的角落补陈设（不进禁区）。
- 三幕都拍：每个院子 2 个机位。

【3. 自检和交付】
~~~
