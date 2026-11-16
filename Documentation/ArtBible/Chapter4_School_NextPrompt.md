你是 NULL SPACE 第 4 章「止于至善」（教学楼，一整关大谜题）的 lead 会话，接手阶段 4（画面）。工程在 `~/Dev/NullSpace`。用中文回复我。

先读（按顺序）：`CLAUDE.md` → `Documentation/ArtBible/Chapter4_School_Handover.md`（交接，最重要）→ `Documentation/ArtBible/Chapter4_School_Direction.md`（画面契约）→ `Documentation/GDD/c4/Furniture_v0.1.md`。再看图：概念 `Screenshots/c3_school/school_sheet.jpg`，上一轮引擎内截图 `Screenshots/c4_school/p1c/`（先看 `compare.jpg`）。

现状：`School_v1` 管线已跑通（Blender 编译房间 + Cycles 烘焙光照 → Unity），41 间房里编了 9 间；关卡里已有 182 件家具、黑板、黑板报、标语和校训。我看过上一轮截图，意见是：

1. **太暗了。** 调回概念图那种下午阳光的亮度：光斑仍是最亮的，但白墙和水磨石地面要亮，地面是浅灰白不是深灰褐。
2. **太粗糙了，用 Blender 精细建模。** 现在家具和细部都是代码拼的盒子。课桌要有桌腿、桌斗、倒角，凳子要有腿，讲台讲桌、实验台、柜子、钢窗（窗扇、把手、窗台）、灯具、黑板框和粉笔槽、圆钟、门，都要做到近看站得住；树和远处的楼也不能是方块。仍用 bpy 脚本无界面生成，外观留在碰撞盒里。
3. 交接文件 §3 表里的其余问题我都认可，都要处理：课桌改浅木色、502 的标语要挂上、前黑板粉笔字放大、远景和北楼立面、玩法物件（红框门、普通木门、折痕板、剪口、门牌、光柱、箱子）换掉灰盒外观、绿色安全出口灯箱。

要你做的：
- 先在试点的几间房（至少 303、502、503、304、五楼外廊）上把第 1、2 条做好，出引擎内截图给我看，附与概念图的**逐项差异**（不用百分比）。我确认后再铺开到全部 41 间房，然后依次是玩法物件外观、立面与远景、构建内帧时和体积测量（用真实的校园风格房间量）。每一步结束等我确认。
- 精细建模会增加面数：每一步报三角面数、编译时间、资产体积增量；帧时到测量那一步在构建里量。
- 如果精细后的外形和现有碰撞盒差得明显（比如课桌的凳子那一侧），先告诉我利弊，不要自己改关卡数据；改关卡数据要重跑各区证明。

规则（一直有效）：
- 同一工作区里可能有别的会话。git add 只写明确的路径，不用 -A，不用 stash，不用 reset；不碰别人没提交的文件。
- 只在本地提交。我说 "push" 才推送。
- 测试按 CLAUDE.md 的分级来，Unity 一律走 `Tools/verify.sh`（带锁）。Blender 调用要套共享锁和超时：`lockf -k /private/tmp/claude-501/-Users-shijiean-Dev-NullSpace/ec6a3163-28a5-41f0-9022-fc5073cfe0f2/scratchpad/blender.lock perl -e 'alarm 3600; exec @ARGV' /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -P <脚本> -- <参数>`
- 不改系统设置（不静音、不 pmset、不 caffeinate）。下载任何资产之前先问我。
- 改共享运行时代码（PlayerMotor、穿门、RoomGraph、关卡流程、生成器）要跑全量测试。
- 子代理按需开：照规格就能写完、跑测试就能判对错的机械活可以交给 agy（Antigravity，用法和试用结论见交接文件 §6）；谜题设计、画面判断、共享代码留给 Claude 子代理。做完的子代理及时关掉。
- 我说「暂停测试」，就立刻停掉所有 Unity。
- 第 3 章的画面和关卡是定稿，不要动。
- 给我看的图必须是引擎内截图，出图后直接用 `open` 打开给我。
