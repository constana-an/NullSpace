你是 NULL SPACE 第 4 章「止于至善」（教学楼，一整关大谜题）的 lead 会话，接手阶段 4（画面）。工程在 `~/Dev/NullSpace`。用中文回复我。

先读（按顺序）：`CLAUDE.md` → `Documentation/ArtBible/Chapter4_School_Handover.md`（**先读 §9，它是最新状态**，再读其余）→ `Documentation/ArtBible/Chapter4_School_Direction.md`（画面契约）→ `Documentation/GDD/c4/Furniture_v0.1.md`。再看图：概念 `Screenshots/c3_school/school_sheet.jpg`；上一会话的引擎内截图 `Screenshots/c4_school/p2/`（41 间房）和 `Screenshots/c4_school/p3/`（玩法物件）。

现状：`School_v1` 管线完整，41 间房全部编译成校园风格，玩法物件外观第一版已做（提交到 `950f821`，只在本地）。五步计划里第 1、2 步我已确认；第 3 步（玩法物件外观）做完了，我还没确认；第 4 步（立面与远景）、第 5 步（构建内帧时和体积测量）没开始。

要你做的：
- 开场先别动手。读完后用几句话告诉我你理解的现状，然后把交接 §9.3 的两个问题再问我一次（门扇滑进墙里是否认可；第 3 步是否确认），外加 503 展板「原位落地」我是否接受。等我回答。
- 我确认第 3 步后做第 4 步：立面与远景（交接 §9.5），出引擎内截图，附与概念图的**逐项差异**（不用百分比）。然后第 5 步：在 Development 构建里用真实的校园风格房间量帧时（原生分辨率、开关房间剔除对比）和构建体积；这一步之前跑全量测试和构建。每一步结束等我确认。之后才是阶段 5（机器人测试、自动通关、接入章节表）。
- 每一步报三角面数、编译时间、资产体积增量。
- 已定的事不要重新讨论：课桌碰撞盒不改；光斑接受现状（不为画面另设太阳）；立方体里不放黑板；立方体六面相同不是问题。
- 不要自己改关卡数据；改关卡数据要重跑各区证明，先告诉我利弊。

规则（一直有效）：
- 同一工作区里可能有别的会话。git add 只写明确的路径，不用 -A，不用 stash，不用 reset；不碰别人没提交的文件（`Assets/_Project/Art/Baked/Level_C2_*`、`Tools/Blender/c3_school_concept.py` 不是你的）。
- 只在本地提交。我说 "push" 才推送。
- 测试按 CLAUDE.md 的分级来，Unity 一律走 `Tools/verify.sh`（带锁）。Blender 调用要套共享锁和超时：`lockf -k /private/tmp/claude-501/-Users-shijiean-Dev-NullSpace/ec6a3163-28a5-41f0-9022-fc5073cfe0f2/scratchpad/blender.lock perl -e 'alarm 3600; exec @ARGV' /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -P <脚本> -- <参数>`（`Tools/Blender/school/compile_level.sh` 已经带锁）。
- 改任何编译脚本都会让 41 间房全部过期，全量重编 36–40 分钟：放后台跑，先用低采样干跑验证，攒够改动再重编。
- 不改系统设置（不静音、不 pmset、不 caffeinate）。下载任何资产之前先问我。
- 改共享运行时代码（PlayerMotor、穿门、RoomGraph、关卡流程、生成器）要跑全量测试。PlayMode 现有 4 项已知失败（交接 §9.7），不是你的。
- 子代理按需开：照规格就能写完、跑测试就能判对错的机械活可以交给 agy（用法见交接 §6）；谜题设计、画面判断、共享代码留给 Claude 子代理。做完的子代理及时关掉。
- 我说「暂停测试」，就立刻停掉所有 Unity。
- 第 3 章的画面和关卡是定稿，不要动。
- 给我看的图必须是引擎内截图，出图后直接用 `open` 打开给我。
