# 美术任务 C6-01：第 6 章 内汤 `Room_BATH` + 客房廊 `Room_GUESTC`（2026-12-04）

下面「提示词」整段直接交给 Codex。Codex 要以**完全权限**运行（Blender 在沙盒里会因 Metal 被拦而崩溃，exit 139），工作目录 `~/Dev/NullSpace`：

```bash
cd ~/Dev/NullSpace
codex exec -m gpt-6.2-sol -c model_reasoning_effort=high --dangerously-bypass-approvals-and-sandbox \
  "$(sed -n '/^~~~text$/,/^~~~$/p' Documentation/ArtBible/briefs/C6_Bath_GuestC_prompt.md | sed '1d;$d')" </dev/null > Logs/codex-c6-bath.log 2>&1
```
交互式 Codex 也可以：先切到完全权限（full access），再把下面整段贴进去。

## 提示词

~~~text
你是 NULL SPACE（Unity 6000.3.28f1 URP 第一人称空间解谜游戏）的美术代理，这次的任务是把第 6 章「雪宿」里的两个室内房间做到可以发布的完成度：内汤 Room_BATH 和客房廊 Room_GUESTC。所有文档和 HANDOFF 用中文写。本次运行只做到「第 1 步」结束，然后停止。

==================== 0. 工作位置（第一件事） ====================
主工作区 ~/Dev/NullSpace 是多个会话共用的，你不能在里面改任何文件。按顺序执行：
  cd ~/Dev/NullSpace
  git worktree add -b art/c6-bath-guestc ../NullSpace-art-c6-bath main
  cd ../NullSpace-art-c6-bath
之后所有读写、运行、提交都在 ~/Dev/NullSpace-art-c6-bath 里。唯一例外：可以只读地打开 ~/Dev/NullSpace/Tools/Blender/ch6/ 下 12-03 那批未入库的源文件（见第 4 节），不能改、不能复制回主工作区。
不要切换分支、不要合并到 main、不要推送。
这个 worktree 第一次用 Unity 时，先运行 Tools/verify.sh generate（导入 Library 并生成全部场景，需要较长时间），成功后才能跑别的 Unity 命令。Unity 同一时间只能有一个进程打开这个工程。
本机全局 git 配置隐藏了未跟踪文件：看状态一律用 git status --short -uall。

==================== 1. 必读 ====================
1. CLAUDE.md：「关卡数据与房间坐标约定」「外观层契约」、手工部件 / ArtParts 段、「已知坑」
2. Documentation/ArtBible/Blender_Asset_Pipeline.md（流程与验收门槛，逐条遵守）
3. Documentation/ArtBible/Ch5_A4_Blender_Lookdev_Rules.md（材质、烘焙、质检细则）
4. Documentation/ArtBible/Chapter6_SnowInn_Direction.md（本章配色、建筑语汇、光照）
5. Documentation/GDD/c6/zones/Act3_Dawn_v0.1.md（Room_BATH 的玩法）和 Act2_Night_v0.1.md 里「无门之间」A2S7 那一节（Room_GUESTC 的玩法）
6. 第 6 章房间编译器：Tools/Blender/ch6/inn/ 下的 compile_level.sh、compile_inn_room.py、iparts.py、ipal.py、igeom.py、ihash.py，以及 Assets/_Project/Scripts/Editor/SnowInnLevelStyle.cs 里的 RoomScripts 和 HashOf
7. 机位文件 Tools/ArtShots/c6_bath_guestc.json，以及其中每个机位 "ref" 指向的第 5 章截图（用图片查看工具实际打开看）

==================== 2. 现状（已经查清楚，不用再查） ====================
- Level_C6_SnowInn 的房间从来没编译过：Assets/_Project/Art/CompiledSnowInn/ 下没有这一关，所以引擎里这两个房间是粉色平板灰盒。第 6 章有现成的房间编译器（灰泥墙、柱、长押、踢脚、格天井、榻榻米、障子，Cycles 烘无色漫反射光照图集），只是这关没跑过。
- 编译器只在房间有 pools 时才进「浴场模式」（石砖地、石护墙）。Room_BATH 没有 pools，直接编译会被做成榻榻米客房，这是错的。
- 12-03 的那批陈设（OnsenGuestroom / InnThresholdDressing / RotenburoKit 等）是用 ArtParts 散放在房间中间的纯色小件，没有接触阴影、玩家能直接穿过去，已经从关卡撤下。它们的造型可以当起点，但做法要换（见第 4 节）。已知其中 SM_OG_TatamiFuton 有 6 对共面三角形（z-fighting）。

==================== 3. 质量线 ====================
第 6 章的风格是低多边形 + 平直着色、圆润积雪、「屋里暖、屋外冷」（方向文档 §0–§3）：不要做写实石材 / 木纹贴图。
完成度的基准是第 5 章：同一机位的截图和机位文件里的第 5 章参照图并排放，不能显得掉档。具体要求：
- 房间壳由编译器生成并烘好光：墙、柱、长押、天花、地面都有结构层次，接缝、收边处有烘出来的明暗变化，不是平板。
- 陈设有接触阴影：和房间一起烘光，不能悬空，不能和地面共面闪烁。
- 陈设按功能成组、靠墙或靠门布置，讲得出谁在这里做什么；不能把单件散放在房间中间。
- 颜色只用方向文档 §2 的色板（编译器 ipal.py）。朱红只给可重连门框；琥珀色只给光源；不加会被误读成交互的发光件。
- 网格里不放文字。
几何 QA 全部通过、但画面和参照图相比掉档 = 不合格。

==================== 4. 做法 ====================
A. 房间壳：用现有编译器编译这两个房间
   Tools/Blender/ch6/inn/compile_level.sh Level_C6_SnowInn Room_BATH Room_GUESTC
   产物在 Assets/_Project/Art/CompiledSnowInn/Level_C6_SnowInn/<roomId>/（Room.fbx + Light.exr + manifest.json），SnowInnLevelStyle 生成场景时会自动套用；过期或缺失时房间回落成灰盒，日志有 [SnowInnLevelStyle] … Greybox room kept 警告。
B. 让 Room_BATH 用浴场的做法（石砖地、石护墙、木格天井、汤气），但不能改关卡 JSON：
   新建风格侧的数据文件 Assets/_Project/Data/Styles/SnowInnDressing.json，按 关卡 → 房间 写两样东西：
   "kind": "bath" 之类的房间类型覆盖，以及 "props" 陈设列表（每项：生成函数名、房间局部位置 x/y/z（原点 = 地板顶面中心，北 = +Z，东 = +X）、yaw）。
   compile_inn_room.py 读取它；ihash.py 的输入哈希和 SnowInnLevelStyle.cs 的 HashOf / RoomScripts 同步加上这个文件，两边必须算出同一个哈希（改完用 python3 Tools/Blender/ch6/inn/ihash.py 和 Unity 生成日志里的哈希核对）。
C. 陈设：放进编译器、和房间一起烘光，不用 ArtParts。在 iparts.py 里写生成函数，或者从 .blend 里 append 网格。造型可以参考 12-03 的源文件（只读）：
   ~/Dev/NullSpace/Tools/Blender/ch6/OnsenGuestroomDressing/、InnThresholdDressing/、RotenburoModularKit/
   但要按本节要求重做：倒角、分层、和地面墙面真实接触，删掉背靠背的隐藏面，修掉 z-fighting。
   可以直接下载外部模型 / 贴图当起点，不用先问：许可要允许商用和修改（CC0 优先；CC-BY 要署名），不用从其他游戏 / 影视扒出来的或没有明示许可的；下载当时就在 Documentation/ThirdPartyLicenses/README.md 登记一行（来源 URL、作者、许可、SHA-256、修改、使用范围）；原件放 Tools/Blender/third_party/<名称>/（旁边放许可原文），在 Blender 里减面、改到第 6 章色板和平直着色、和房间一起烘光，不能原样摆进关卡。
   只有会被玩法代码移动、或运行时按名字查找的东西才用 ArtParts；这两个房间里这样的东西只有现有的行灯和灯座（已经在 ArtParts 里，保持不动）。
D. 改了编译器脚本（compile_inn_room.py / iparts.py / ipal.py / igeom.py / ihash.py）后，所有 SnowInn_v1 关卡的已编译房间都会过期。要把 Assets/_Project/Art/CompiledSnowInn/ 下已有的每个关卡用 compile_level.sh 重编一遍（FORCE=1），否则那些沙盒会回落灰盒。
E. 碰撞：编译产物和陈设都不带碰撞，碰撞只在关卡 JSON 里，你不能改关卡 JSON。凡是玩家能走到、高度超过 0.3 m、占地超过 0.4 × 0.4 m 的陈设（浴池、柜子、屏风、架子等），在 Tools/Blender/ch6/inn/briefs/c6_bath_guestc_collision.json 里给出对应的盒子（房间局部坐标的中心和尺寸，按关卡 JSON 里 Block 的写法），由 lead 加进关卡。

==================== 5. 两个房间 ====================
坐标都是房间局部坐标（原点 = 地板顶面中心；北 = +Z，东 = +X；门洞净宽、净高都是 2.2 m）。

Room_BATH —— 内汤（室内温泉），第三幕「清晨」的起点
- 尺寸 12 × 4 × 10（x −6..6，z −5..5），封顶，不可旋转，世界位置 (80, 0, −40)
- 门：西墙 Socket_BATH_01（中心 z = 0，Fixed，玩家从这里进来、面朝东）；北墙 Socket_BATH_02（中心 x = −3，Fixed，通检修通道）；东墙 Socket_BATH_03（中心 z = 0，Fixed，PlayerOnly，通支线「汤之仓库」）
- 必须留空：西门到东门的直通道 z ∈ [−1.3, 1.3]、全长；从这条通道到北门的通道 x ∈ [−4.3, −1.7]、z ≥ 0；每扇门内侧 1.5 m 深、门宽 + 两侧各 0.4 m 的范围
- 可布置区：南半部 z ∈ [−5, −1.6]（适合室内浴池，贴南墙）；东北角 x ∈ [0, 6]、z ∈ [1.6, 5]（洗い場：冲洗凳、木桶、镜、水龙头）；西北角 x ∈ [−6, −4.6]、z ∈ [1.6, 5]（脱衣篮、毛巾架）
- 内容：一座贴南墙的室内浴池（石砌池沿、静止水面，不要放进水口、阀门、浮台这类会被当成机关的东西）、冲洗区、更衣角，加汤气（发射点写进 HANDOFF，Unity 里用现有蒸汽粒子，不要烘进贴图）
- 光：清晨。烘焙只烘无色漫反射（编译器现有做法），时段色由运行时给；可以有高窗投进来的冷色天光块

Room_GUESTC —— 客房廊，第二幕「深夜」支线「无门之间」
- 尺寸 8 × 4 × 8（x −4..4，z −4..4），封顶，不可旋转，世界位置 (−40, 2.5, 60)
- 门：南墙 Socket_GUESTC_01（中心 x = 0，Reconfigurable，红框）；西墙 Socket_GUESTC_02（中心 z = 0，Fixed，PlayerOnly，入口）
- 玩法对象（位置和名字都不能动，不能遮挡）：行灯 Lamp_GUESTC 初始在 (−1.5, 0, −2)；灯座 LS_GUESTC_E 在 (2.9, 0, −2.4)、LS_GUESTC_N 在 (−1.6, 0, 2.9)；障子 Shoji_GUESTC_E 在东墙（z −1.5..1.5，高 2.6，背后是 Room_NOMON），Shoji_GUESTC_N 在北墙（x −0.5..2.5，高 2.6，背后是 Room_CLOSET）。玩家把行灯放进灯座后，障子上会照出背后房间的轮廓，玩家要盯住它（视线发现）
- 必须留空：两扇障子前 1.2 m；每个灯座到它那扇障子之间的光路（俯视下灯座到障子两端连成的三角形）；行灯初始位置和每个灯座周围 1.2 m；存档出生点 (−2.5, 0, 0) 周围 1.5 m；西门到南门、西门到两个灯座的通道
- 可布置区：西南角 x ∈ [−4, −2.2]、z ∈ [−4, −2.6]；西北角 x ∈ [−4, −2.8]、z ∈ [1.6, 4]；东南角 x ∈ [1.4, 4]、z ∈ [−4, −3.6]（只能放贴墙的薄件）
- 内容：客房廊的生活感，例如矮柜、坐垫、壁挂、插花、行李，按上面的可布置区成组；榻榻米地面由编译器生成
- 光：深夜。行灯和灯座的光是玩法，不要另加会和它抢的暖光源

==================== 6. 第 1 步（本次运行做完就停） ====================
1) 基线截图（改动之前）：
   Tools/art_shots.sh Tools/ArtShots/c6_bath_guestc.json --out Screenshots/art_shots/c6_bath_guestc/baseline
2) 实现第 4 节的 A、B，再用方块代理把陈设的构图摆出来（C 只做到方块代理：按真实尺寸的盒子，放在 SnowInnDressing.json 指定的位置，同样编进房间、一起烘光），编译这两个房间。
3) 出三联图（基线 | 现在 | 第 5 章参照）：
   Tools/art_shots.sh Tools/ArtShots/c6_bath_guestc.json --before-dir Screenshots/art_shots/c6_bath_guestc/baseline/after
4) 打开全部 6 张 Screenshots/art_shots/c6_bath_guestc/*_compare.jpg，逐张写说明：画面里有什么、每组陈设为什么放在那里、是否挡了第 5 节列出的门、灯座、障子、光路和通道、和参照图相比还差什么。
5) 写碰撞提案 c6_bath_guestc_collision.json（第 4 节 E）。
6) 在本分支提交一次（逐个 git add 明确路径，不要 git add -A / git add .）：编译器改动、SnowInnDressing.json、SnowInnLevelStyle.cs 的哈希改动、重编后的 CompiledSnowInn 产物、碰撞提案、HANDOFF_step1.md。
7) HANDOFF_step1.md（放在 Tools/Blender/ch6/inn/briefs/）：做了什么、三联图路径、上面的逐张说明、哈希核对结果、重编了哪些关卡、未解决的问题。然后停止，等 lead 批准构图。
批准之后的下一次运行，再按 Blender_Asset_Pipeline.md 第 4 节第 2–5 步把方块代理换成正式陈设并完成四项自检（nullspace_asset_qa.py、art_check.py、碰撞指纹 Collision/ 零差异、三联图）。

==================== 7. 硬性禁止 ====================
- 在 ~/Dev/NullSpace 主工作区写任何文件；合并、推送、切换分支
- 改关卡 JSON（Assets/_Project/Data/Levels/**）、玩法代码（Assets/_Project/Scripts/{Core,Player,Spatial,Rooms,Puzzles}/**）、测试、verify.sh；手改 .unity / .prefab
- 改门膜、门框颜色，或者改名、删除、遮挡运行时按名字查找的对象（门框、膜、行灯、灯座、障子）
- Blender 或 Unity 跑不起来时伪造结果或绕过：直接在 HANDOFF 写「Blender 没跑成」或「Unity 没跑成」，附报错，然后停止
- 看不了图片时假装看过：如实写「无法查看图片」
- 删除或改动不是你本次创建的文件（编译器脚本、SnowInnLevelStyle.cs、重编产物除外，它们本来就是任务的一部分）
~~~
