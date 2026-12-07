# 美术任务 C1-F1：第 1 章三个新节拍 + 两轮试玩修复的美术（2026-12-07）

第 1 章两轮资深玩家试玩（`Documentation/Testing/Playtest_Ch1_ExpertReview_v1.md`、`_v2.md`）之后，玩法已经改完，都在 main：

- 1-02 院门改成立在花园里、面朝小屋，花园围上 1.0 m 矮墙加栏杆（到 1.7 m）。
- 1-09 出口改成 3F 台上的立门。
- 三个新节拍（`Documentation/GDD/Ch1_Wing_Impossible_Beats_v0.1.md`）：
  - 翼 B 1-B1：侧躺的滑道 C，压板开舱口，箱子从窗前横飞。
  - 翼 A 1-A2：只许箱子的楼梯电梯。
  - 终章 1-F：外立面顶门通到楼顶上的 1-02 院子复制品，结局镜头先拍院子再拍楼。

这些新几何现在都是灰盒或临时件，需要 dot 做正式美术。用户要求的质量线不变：只拿第 5 章 Boullée 作基准。

lead 在 dot 的 worktree 里切好分支 `art/c1-f1`（从 main），再按 C6 系列的方式用 codex 运行下面的提示词。

## 提示词

~~~text
你是 NULL SPACE 的美术代理（dot）。任务 C1-F1：第 1 章（Art_v2 风格）三个新"不可能空间"节拍和两轮试玩修复的美术。所有文档用中文写。中途不用停下等批准：做完、自检通过、提交、写 HANDOFF 后停止。

==================== 0. 位置和分工 ====================
在 lead 给你的 worktree 里、分支 art/c1-f1 上工作；不切分支，不合并，不推送。看状态用 git status --short -uall。
- 可以改：Data/Styles/ArtParts.json 里下面这些关卡的条目（Level_C1M_02_ShedHall、Level_C1M_09_Penrose、Level_C1M_A2_BoxOnly、Level_C1M_B1_Dump、Level_06_Outside 的 Room_FY 和 Room_O 顶门一带）；Data/Styles/LevelMoods.json 里这些关卡的行；Tools/Blender/ch1_redo/ 下你的包（C1M_ImpossibleFinish、EachInsideTheOther、ImpossibleTrailerKit 等）和新包；Art/Models/Parts/ 下对应 FBX。
- 不能改：关卡 JSON、玩法代码（Scripts/ 下除 Editor 的外观代码以外）、碰撞。外观只加渲染器；ArtParts 的 hide 可以关掉生成零件的渲染器，但要保留它们的碰撞（这是现有做法，比如 1-02 的 Fixture_Garden_Rail_* 就是"碰撞在、渲染器被 hide"）。
- 每次改了某关的外观几何，跑 Tools/Blender/art_bake/bake_all.sh（Editor 必须关闭）重烘那一关，否则会报 [ArtBake] … STALE。

==================== 1. 质量线和约束 ====================
- 参照第 5 章（Documentation/ArtBible/img/c3_comic/ch5_B_1.jpg、ch5_B_2.jpg）和第 1 章已有的好镜头（1-02 小屋、1-09 楼梯间的 SM_TR_PenroseFlights）。前、中、远三层；每间房有一个视觉中心。
- Art_v2 色板（NullSpacePalette：Navy / Peach / Salmon / Ivory / SignalRed）。门膜、门框颜色由运行时按名字改，不要在 FBX 里烘死。
- 每件 ≤ 3000 面；每关新增合计 ≤ 40000 面。
- 门洞前后 1.5 m、压板、舱口、箱子路线、立门前后 1.5 m 一律留空。

==================== 2. 要做的事（按优先级） ====================
1) 终章 1-F（Level_06_Outside）：
   a. 楼顶院子 Room_FY：1-02 院子的复制品，物理上放在楼顶，房间原点约 (−12, 22.3, 12)。
      - 现在用的是 1-02 的 ArtParts 复制件。从结局镜头往下看，院子地面（EachInsideTheOther/SM_IO_Courtyard 的深色条纹）读成一排天窗，整个院子像另一栋楼的屋顶，小屋只是一个小白点（试玩 v2 #4）。
      - 做一套楼顶院子专用的地面和边界：铺地远看要读成地面不读成窗；院墙和楼顶的交接处要有压顶或檐口，不能像直接插在屋顶板上。
      - 远看有一块青色，查清是哪个材质并修掉。
      - 小屋从高处要清楚可认，比如屋顶色块和 1-02 一致、够醒目。
   b. 外立面顶门 Socket_O_02：Room_O 南沿靠顶处（门洞中心约 (3.1, 19.7, 6)，门的"上"是 +X），通到院子的花园门。
      - 要一个和外立面协调的门框。
      - 外立面上的发光路径 Path_O_01 / O_02 已经引到门前，路径的视觉可以加强。外立面没有栏杆，路径就是引导。
   c. 结局镜头：用 Level06Autoplay 或 EndingDirector.CranePose 的位姿拍三张：起势、斜拉到顶、最后一帧（标题在画面下方）。最后一帧里要能同时读出"楼顶有院子、院子里有小屋"。
2) 翼 B 1-B1（Level_C1M_B1_Dump）：
   a. 滑道房间 Room_C：15 × 4 × 6，重力 −X，它自己的"地板"是西端。要一眼读成竖井或滑道，否则箱子横飞会显得滑稽。做法：按它自己的"上"（+X）打光或装灯，门牌、栏杆、踢脚线都按侧躺方向装，东端（它的"天花板"）是入口舱口 C_1，西端（"地板"）是出口舱口 C_2。
   b. Room_U：北墙那扇大窗正前方的压板 Tray_U（玩家站上去看窗），东半边地面舱口 U_h1 上放着箱子。窗、压板、舱口三者的关系要一眼读出来：站上去，下面那扇就开。
   c. 机位：站在压板上看窗，拍箱子飞过的一帧（箱子从东往西，约 0.5 s 横穿窗口）。
3) 翼 A 1-A2（Level_C1M_A2_BoxOnly）：
   a. Room_S 是 1-09 楼梯间的同款（24 × 7.5 × 8，四段 1.5 m 台阶）。复用 ImpossibleTrailerKit 的台阶件和楼层牌（1-09 已有两面楼层牌，ArtPart_PenroseFloor_*，含 _Back），宽度从 4 m 改成 8 m。
   b. BOX ONLY / PLAYER ONLY 门的标识：现在是灰盒文字牌，做成和第 1 章其他门牌同一套的标识。
   c. 两道 0.25 m 矮沿 Curb_4F、Curb_P：挡箱子、人能跨过，外观要像"门槛 / 挡车石"，不能像台阶。
   d. 压板间 Room_P、维修间 Room_M、出口间 Room_X：至少不比第 1 章其他小房间差。
4) 1-02（Level_C1M_02_ShedHall）：
   a. 花园院门 GATE（立门，中心 (8, 0, 3.4)，面朝西）：原来 dot 做的院门件因为位置改了被摘掉，现在是生成的门框。做一个新的院门。
   b. 花园矮墙加栏杆：1.0 m 矮墙，上面是透空栏杆到 1.7 m。碰撞是 Garden_Fence_* 加 Garden_Rail_*；栏杆的渲染器已经被 hide，目前的柱子和扶手在 SM_C1M_YardCoping 里，是 lead 临时加的，可以整体重做。栏杆要看得出是挡人的，不能像可以翻过去。
   c. 大厅 Room_HALL 偏暗（试玩 v1 I4 后半）。用 LevelMoods 或烘焙参数提亮，不改几何的话不用重做件。
5) 1-09（Level_C1M_09_Penrose）：3F 台上的出口立门 EXIT_DOOR（中心 (−2.5, 3.0, 0.7)，面朝东）和它脚下的踏步要有正式门框。从出生点 (9, 0, 0) 朝西看要能读到它（2F 楼层牌已经挪开让出视线）。

==================== 3. 做法和自检 ====================
- 先建机位 Tools/ArtShots/c1_f1.json：每一项至少 2 个机位，包括上面写明的那几张，外加 1-02 出柱子门那一帧和 1-09 出生点那一帧。跑 Tools/art_shots.sh Tools/ArtShots/c1_f1.json --out Screenshots/art_shots/c1_f1/baseline 。
- 做完：Tools/art_shots.sh Tools/ArtShots/c1_f1.json --before-dir Screenshots/art_shots/c1_f1/baseline/after --out Screenshots/art_shots/c1_f1/final ，逐张打开看，不达标就回去改。
- 自检：
  - 资产 QA（Tools/Blender/qa/nullspace_asset_qa.py → 写到你的包目录 AssetQA_c1_f1.json）。
  - python3 Tools/art_check.py --staged 。
  - 碰撞指纹（LevelSceneFingerprint，只比 Collision/ 行）必须和 main 完全一致。
  - 改过的关卡烘焙都是新的，没有 STALE。
- 测试：Tools/verify.sh auto。至少要包括 LevelC1M*PlayTests、Level06PlayTests、ExteriorArtPlayTests 全绿。
- 外部素材可以下载（CC0 优先），规则见 CLAUDE.md「外部素材」。

==================== 4. 交付 ====================
- 在 art/c1-f1 上提交，逐个 git add 明确路径。
- 写 Tools/Blender/ch1_redo/HANDOFF_c1_f1.md：每一项做了什么、前后对照图路径、面数、没做到的和原因、需要 lead 配合的（比如要改碰撞或关卡数据的地方）。
~~~
