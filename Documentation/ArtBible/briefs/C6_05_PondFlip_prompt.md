# 美术任务 C6-05：第 6 章 POND、FLIP 两间（含两处编译器开关）（2026-12-06）

C6-04 里 dot 交了 SHED / NOMON / CLOSET / SIDE 四间，POND 和 FLIP 卡在共享编译器上没接（见 `Tools/Blender/ch6/inn/briefs/HANDOFF_c6_04.md` 末段）。这一批授权 dot 在**限定范围内**改编译器，把这两间做完。做完后第 6 章室内房间全部编译完毕（COURT / DESCENT / GATE / LEDGE / YARD 是外景，走 ArtParts，不在本批）。

前置（lead，2026-12-06 已完成）：art/c6-04 已合入 main（`86426b14`），SHED 5 只、NOMON 1 只 `Dressing_C604_*` 碰撞盒已装（`cd9b384a`）；POND 的 4 只等本批。在 dot 的 worktree 切分支：

```bash
git -C ~/Dev/NullSpace-art-c6-bath switch -c art/c6-05 main
cd ~/Dev/NullSpace-art-c6-bath
codex exec -m gpt-6.2-sol -c model_reasoning_effort=high --dangerously-bypass-approvals-and-sandbox \
  "$(sed -n '/^~~~text$/,/^~~~$/p' ~/Dev/NullSpace/Documentation/ArtBible/briefs/C6_05_PondFlip_prompt.md | sed '1d;$d')" </dev/null > Logs/codex-c6-05.log 2>&1
```

## 提示词

~~~text
你是 NULL SPACE 的美术代理（dot）。任务 C6-05：把第 6 章「雪宿」Level_C6_SnowInn 剩下的两间室内 Room_POND（庭池）和 Room_FLIP（翻转客房）做成正式美术。你在 C6-04 里已经查清了它们卡在哪（Tools/Blender/ch6/inn/briefs/HANDOFF_c6_04.md 末段）；这一批 lead 授权你在下面第 2 节的范围内改共享编译器。所有文档用中文写。中途不用停下等批准：做完、自检通过、提交、写 HANDOFF 后停止。

==================== 0. 位置和前置检查 ====================
cd ~/Dev/NullSpace-art-c6-bath，分支 art/c6-05（lead 已从本地 main 切好）。开工前确认 git log main --oneline 里有 art/c6-04 的合并提交（你的 SHED / NOMON / CLOSET / SIDE）。没有就停下告诉 lead。
只在这里读写和提交；不碰主工作区和别的 worktree，不切换分支，不合并，不推送。看状态用 git status --short -uall。

==================== 1. 沿用的规则 ====================
C6_02_MainRooms_prompt.md 第 1–4、6–9 节，C6_03_MainRooms_pass2_prompt.md 第 2 节 1)–2)，C6_04_ActOneTwo_prompt.md 第 1、2 节（都在 ~/Dev/NullSpace/Documentation/ArtBible/briefs/）继续有效：每件 ≤ 3000 面、每间 ≤ 25000 面；木地板最多两种木色；不加障子式格子纸面；不新增运行时灯或发光件；不改关卡 JSON、gen_c6_snowinn.py、玩法代码；SnowInnDressing.json 只新增这两间的段落；新陈设前缀 C605_；碰撞提案 Tools/Blender/ch6/inn/briefs/c6_05_collision.json（id 前缀 Dressing_C605_；C6-04 里 POND 的 4 只提案还没装，按最终摆位重出）；机位 Tools/ArtShots/c6_05.json（每间 3 个）。

==================== 2. 授权的编译器改动（只有这两项） ====================
可以改 Tools/Blender/ch6/inn/compile_inn_room.py（及它 import 的 i*.py），必要时改 Assets/_Project/Scripts/Editor/SnowInnLevelStyle.cs 里对应的房间投影。规则：
- 只加房间选项（写在 SnowInnDressing.json 的房间段里），**缺省值必须让其他房间的输出不变**。不改任何现有缺省、颜色、灯光强度。
- 你在 C6-04 已经在 SnowInnDressing.json 里给 POND / FLIP 预写了 openSky、ownedSurfaces、axisWallPanels、lampPanels（和 SIDE 的 courtyardWindows），编译器现在还不读它们。这一批就用这些名字实现，不要另起一套；compilerOptionsDigest 这个键如果编译器不需要，删掉。
- 改了编译器 = 第 6 章全部已编译房间的哈希都变，必须全部重编（compile_level.sh Level_C6_SnowInn 不带房间名），并证明没受影响：挑 BATH、GUESTC、SHED、BYARD、LOFT 五间，改前改后同机位截图并排，肉眼一致；另外比较这五间 Room.fbx 的三角数和包围盒，必须相同。外景（compile_inn_exterior.py）如果哈希也变了，一样重编并对比。
A) POND（openSky）：保持无顶。房间 JSON 不封顶时，编译器的房间投影（Python 和 C# 两边对称）不能再给它生成天花板和吊行灯；天空、雪、第三幕清晨的水面倒影视线保持现状。
   池岸 / 甲板 / 浮台 / 进水口 / 阀门：**已有的 ArtParts 件是这几样的唯一归属**，编译器让路。用 ownedSurfaces 让编译器不画与 ArtParts 重叠的池岸、甲板、池壁、看台，只出墙、池外地面、池底；任何共面闪烁靠编译器跳过解决，不准挪 ArtParts、不准用微小偏移糊过去。改完从入口和俯拍两个机位确认零闪烁。
B) FLIP：用 axisWallPanels:false、lampPanels:false 分别关掉轴墙上的拟障子格子板和角上发光灯面（连同它们在烘焙里的点光源）。轴座（axis_disc）、安全带、烘焙亮度保持；关掉灯面后如果整间明显变暗，用烘焙里已有的面光源补，不加运行时灯。
如果做到一半发现需要超出 A、B 的编译器改动，停下，写进 HANDOFF，不要扩大范围。

==================== 3. 两间房 ====================
先读 Documentation/GDD/c6/zones/Act1_Dusk_v0.1.md、Act2_Night_v0.1.md、Act3 对应章节，和 gen_c6_snowinn.py 里这两间的门、窗、pools、fixtures、箱子路线。
- Room_POND（16×6×14，主线第一幕 + 第三幕，水池 / 浮台 / 2.5 m 平台 / 阀门 / 东墙窗）：全章最显眼的房间之一，水面和浮台是视觉中心。陈设只在池边、墙边：石砌池岸收边、竹或木围栏、石组、雪中的植物（你 C6-04 已有的竹石、木栏候选可以用）。浮台升降范围、平台边、POND_UP 出口门前、阀门周围、第三幕 POND_R 的垫脚箱路线（站西边往东推到回廊西墙面）全部净空。烘焙只管亮度，第三幕清晨色调由运行时改。
- Room_FLIP（8 m 立方体，可旋转，第二幕主线，冰道 + 天花板舱口 FLIP_H）：任何一面都可能是地板。陈设只贴墙、离墙 ≤ 0.3 m，不能有只在一个方向成立的东西（挂画、倒挂会穿帮的器物都不行），不能挡任何门洞在 0° / +90° 的落点，安全带和轴座必须一眼认得出。0° 和 +90° 两个姿态都要截图（用玩家眼高的 Play 模式探针，参考你 C6-04 的 Logs/c6-04/probe-captures 做法），冰道读得清楚、FLIP_H 门槛齐地。

==================== 4. 做法 ====================
1) 基线：Tools/art_shots.sh Tools/ArtShots/c6_05.json --out Screenshots/art_shots/c6_05/baseline；五间对照房间的基线也先拍。
2) 编译器改动 → 全章重编 → 五间对照一致（第 2 节）。
3) 两间建模、陈设 → compile_level.sh Level_C6_SnowInn Room_POND Room_FLIP。
4) 三联图：Tools/art_shots.sh Tools/ArtShots/c6_05.json --before-dir Screenshots/art_shots/c6_05/baseline/after --out Screenshots/art_shots/c6_05/final。逐张打开，和第 5 章参照（Documentation/ArtBible/img/c3_comic/ch5_B_1.jpg、ch5_B_2.jpg）比较，不达标回去改。
5) 自检：nullspace_asset_qa.py → props/AssetQA_c6_05.json；art_check.py --staged；碰撞指纹只比 Collision/ 行，必须一致；全部第 6 章 manifest FRESH、Unity 生成无 stale compiled。
6) Tools/verify.sh auto 全绿（磁盘紧张用 SHARDS=1）。第 6 章类没被选中时（范围审计把 IceLoopRobot / ZoneRobot 当测试类，退出 4），补跑 FILTER='LevelC6SnowInnPlayTests|IceLoopBusyPlayTests|SnowInn' Tools/verify.sh play-only，两份结果都写进 HANDOFF。

==================== 5. 交付 ====================
- 在 art/c6-05 上提交，逐个 git add 明确路径（编译器改动单独一个提交，重编产物一个提交，两间陈设一个提交）。
- Tools/Blender/ch6/inn/briefs/HANDOFF_c6_05.md（一页）：编译器加了哪些选项、缺省为什么不影响别的房间（五间对照的证据路径和三角数表）；POND 归属划分和零闪烁证据；FLIP 两个姿态的截图和检查结果；每间陈设和面数、怎么避开玩法禁区；三联图路径和逐张说明；自检结果；碰撞提案；没做到的部分和原因。
- 写完停止，等 lead 验收。不合并、不推送。
~~~
