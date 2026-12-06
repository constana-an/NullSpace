# 美术任务 C6-E1：第 6 章外景（2026-12-06）

第 6 章 29 间室内编译房间已全部合入 main（C6-02 … C6-04b、C6-B1、C6-B2）。用户定：试玩前先把**光照和外景**做完。两头并行：

- **dot：外景（本任务）**。五间室外房间 GATE、YARD、LEDGE、COURT、DESCENT，加 POND 的观感返工。这几间的 ArtParts 包（SnowInnC6 的 YD / FD / SD / PG 系列、SnowInnNatureProduction、SnowInnGateFlanks）和外景编译器 `compile_inn_exterior.py` 原本就是 dot 做的。
- **lead 的子代理：全章光照（C6-L1）**。改室内编译器 `compile_inn_room.py` 的打光，重烘 29 间，调运行时的天光、环境光和各幕色调。

lead 在引擎里拍了现状（机位 `Tools/ArtShots/c6_overview.json`，图在 `~/Dev/NullSpace-c6merge/Screenshots/art_shots/c6_overview/after/`）：

- **COURT 完全是灰盒**：平雪地，四面平板墙，没有任何 ArtParts。
- **从室外看得到别的房间的外壳**：GATE、LEDGE、YARD 的远景里飘着黑盒子和暗红墙。关卡里各房间按 40 m 网格散开，靠门洞相连，并不在一栋真实的房子里。从室外看出去必须是连续的景：雪地、远山、旅馆楼体。
- **YARD 的围墙**还是暗红色平板，雪地单调。
- **GATE 和 DESCENT 第一个机位**已经像样，可以当这一章室外的标准。DESCENT 往北看（`ext_descent_2`）全黑，先查清是机位在地形里，还是真有问题。
- **POND**：C6-04b 解决了封顶和闪烁，但还是偏暗偏空。墙是暗红平板，植物又小又暗，不像全章最显眼的房间之一。

lead 在 dot 的 worktree 里切好分支 art/c6-e1（`git -C ~/Dev/NullSpace-art-c6-bath switch -c art/c6-e1 main`），再运行：

```bash
cd ~/Dev/NullSpace-art-c6-bath
codex exec -m gpt-6.2-sol -c model_reasoning_effort=high --dangerously-bypass-approvals-and-sandbox \
  "$(sed -n '/^~~~text$/,/^~~~$/p' ~/Dev/NullSpace/Documentation/ArtBible/briefs/C6_E1_Exteriors_prompt.md | sed '1d;$d')" </dev/null > Logs/codex-c6-e1.log 2>&1
```

## 提示词

~~~text
你是 NULL SPACE 的美术代理（dot）。任务 C6-E1：第 6 章「雪宿」关卡 Level_C6_SnowInn 的外景。所有文档用中文写。中途不用停下等批准：做完、自检通过、提交、写 HANDOFF 后停止。

==================== 0. 位置和分工 ====================
cd ~/Dev/NullSpace-art-c6-bath，分支 art/c6-e1（lead 从 main 切好）。只在这里读写和提交；不碰 ~/Dev/NullSpace、~/Dev/NullSpace-art-c6-back（子代理在那里做光照）、~/Dev/NullSpace-c6merge；不切分支，不合并，不推送。看状态用 git status --short -uall。

和子代理（C6-L1 光照）的文件分工，**不要越界**：
- 你可以改：Data/Styles/ArtParts.json 里 Room_GATE / YARD / LEDGE / COURT / DESCENT / POND 的条目；Tools/Blender/ch6/ 下你的各个包（SnowInnOpening、MountainGateDescent、PondToMountainGate、SnowInnNatureProduction、FinishDetails、InnThresholdDressing 等）和新包；Tools/Blender/ch6/inn/compile_inn_exterior.py；iparts.py 只能**新增**函数；Editor/SnowInnLevelStyle.cs 里只改外景部分（ApplyExterior 及它调用的代码）；Data/Styles/SnowInnDressing.json 里 POND 的段。
- 你不能改：compile_inn_room.py、igeom.py / ipal.py 里已有的函数、ihash.py 的 STYLE_VERSION、运行时的太阳 / 月光方向和颜色（SnowInnLevelStyle 的 MoonDirection 等光照常量）、环境光、各幕色调。这些是子代理的。需要光照配合（比如某处要一盏灯），写进 HANDOFF 交给 lead。
- 不改关卡 JSON、gen_c6_snowinn.py、玩法代码。外景只是外观，不加碰撞体；需要碰撞的大件写成提案 briefs/c6_e1_collision.json（前缀 Dressing_E1_），lead 合并时接入。

==================== 1. 质量线 ====================
- 参照：第 5 章（Documentation/ArtBible/img/c3_comic/ch5_B_1.jpg、ch5_B_2.jpg），以及本章自己的 GATE（ext_gate_1/2）和 DESCENT（ext_descent_1）。外景要做到和它们同一水准：前、中、远三层，有一个视觉中心，雪地有起伏和踏痕，不是一张平板。
- 色板和光照方向按 Documentation/ArtBible/Chapter6_SnowInn_Direction.md §2–§4：黄昏低角度冷光、灯笼暖点光、远山冷紫。
- 第 6 章机制的禁区一律留空：冰道和路缘、孤门（standing door）前后 1.5 m、脚印雪地、压板、阀门、浮台和水面的活动范围、所有门洞前后。先读 Documentation/GDD/c6/zones/Act{1,2,3}_*.md 对应章节，以及 gen_c6_snowinn.py 里这几间房的门、fixtures、ice、standingDoors、footprints。
- 每件 ≤ 3000 面；每间室外房间的新增陈设合计 ≤ 40000 面；远景（远山、旅馆楼体）可以另算，但整关外景合计 ≤ 250000 面。
- 不加障子那种格子纸面（第 6 章有纸门机制 ⑦）。旅馆立面的窗用木格加暖光玻璃时，不能和关卡里可互动的障子长得一样（参考已有 SM_SD_InnVista 的处理）。

==================== 2. 要做的事（按优先级） ====================
1) 从室外看不到别的房间的外壳。先查清那些黑盒子和暗红墙是什么：别的房间的外壳？关卡剔除（"culling": true，RoomVisibility）漏掉的？还是 ArtParts 远景件的背面？在 HANDOFF 里写清结论。修法优先用外观层：远景件挡住视线（旅馆楼体、雪坡、松林、围墙），或给室外房间配一圈远景环。只有确实要改剔除或生成器时，写进 HANDOFF 交给 lead，不要自己改玩法代码。验收：五间室外房间各自往四个方向看（每间加 4 个机位），都看不到灰盒或别的房间外壳。
2) COURT 正式美术。它是 20 × 20 的室外庭院（读 Act2 / Act3 细设里 COURT 的作用），现在完全是灰盒。做成和 GATE 同水准的雪庭：围墙（白灰墙 + 雪帽 + 瓦顶）、石灯、松、踏脚石（大小、间距不规则，不能读成脚印）、雪堆，远处能看到旅馆楼体和山。冰道、门洞、红门前留空。
3) YARD 返工：围墙从暗红平板换成和 GATE 同一套的围墙；雪地加起伏、踏痕、雪堆、石灯；保留冰道、路缘（Curb_YARD_*，SM_YD_YardGround 画的那套）和孤门。注意 #73：孤门正面那一段（雪院局部 x 0–1.2、z 0.9–3.1）只能保持原样，不放任何东西。
4) LEDGE、DESCENT：远景背后不能露出别的房间；DESCENT 北向机位查清全黑的原因并修好。
5) POND 观感返工：用 ArtParts（不要回到编译器封顶）把墙从暗红平板换成庭院围墙或回廊；种植改成成组、够大、在雪里看得清（松、竹、石组）；水面和浮台仍是画面中心，阀门、进水口、浮台路线、看台边缘留空。C6-04b 定下的分层表继续有效：不要两层画同一个面。
6) 外景编译器 compile_inn_exterior.py 现在只认关卡里第一间室外房间（SnowInnLevelStyle.ApplyExterior: FirstOrDefault）。如果你的方案需要它，可以让它支持多间室外房间（每间一个 Exterior_<roomId> 或一个合并资产）；如果用 ArtParts 远景件更合适，就不用它。二选一，写清理由。

==================== 3. 做法和自检 ====================
- 基线：先建 Tools/ArtShots/c6_e1.json：每间室外房间 4 个方向 + 1 个主视角（GATE、DESCENT 也要，用来证明没变差），POND 3 个（沿用 c6_04.json 的三个机位）。跑 Tools/art_shots.sh Tools/ArtShots/c6_e1.json --out Screenshots/art_shots/c6_e1/baseline
- 做完：Tools/art_shots.sh Tools/ArtShots/c6_e1.json --before-dir Screenshots/art_shots/c6_e1/baseline/after --out Screenshots/art_shots/c6_e1/final ，逐张打开看，不达标就回去改。
- 自检：资产 QA（Tools/Blender/qa/nullspace_asset_qa.py → 写到你的包目录 AssetQA_c6_e1.json）、python3 Tools/art_check.py --staged、碰撞指纹只比 Collision/ 行且必须一致、第 6 章所有编译房间仍是 FRESH（Tools/Blender/ch6/inn/compile_level.sh Level_C6_SnowInn 只检查，不重编别人的房间）。
- 测试：Tools/verify.sh auto；如果因为辅助类 IceLoopRobot / ZoneRobot 退出 4（已知问题），改跑 FILTER='LevelC6|IceLoopBusyPlayTests|SnowInn' SHARDS=1 SOLVER=0 Tools/verify.sh play-only 。
- 外部素材可以下载（CC0 优先），规则见 CLAUDE.md「外部素材」：许可、Documentation/ThirdPartyLicenses/README.md 登记、改成本章风格。

==================== 4. 交付 ====================
- 在 art/c6-e1 上提交，逐个 git add 明确路径。
- Tools/Blender/ch6/inn/briefs/HANDOFF_c6_e1.md：第 2 节每一项做了什么（外壳问题的原因和修法、COURT、YARD、LEDGE、DESCENT、POND）；每间房的面数；禁区怎么避开；三联图路径和逐张说明；自检结果；碰撞提案；没做到的和原因；需要 lead 或光照子代理处理的事。
- 写完停止，等 lead 验收。不合并、不推送。
~~~
