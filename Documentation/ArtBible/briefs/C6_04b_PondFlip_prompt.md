# 美术任务 C6-04b：POND、FLIP 收尾 + SIDE、SHED 返工（2026-12-06）

C6-04 第一轮（`art/c6-04` `e5c212fd`）交了 SHED、NOMON、CLOSET、SIDE 四间。POND 和 FLIP 卡在共享编译器上，dot 在 HANDOFF 里请 lead 改编译器。lead 不自己改，授权 dot 在本轮做下面列出的**窄改动**（和 C6-B1 的 lanternGeometry / windowShoji 同一种做法：新增房间选项，缺省值保持旧输出）。

lead 评审第一轮的结论：
- **NOMON、CLOSET 通过。**
- **SHED 太空。**brief 要求「小而满，有找到了的感觉」，现在只有一个架子、两组挂架和几只罐，读起来像空仓库。
- **SIDE 的庭院立面窗**（庭院模式自带的四格窗，部分发黄光）读成障子，违反「不加障子那种格子纸面」。这是编译器庭院模式的问题，不是陈设问题。
- **POND 试编**（`Logs/c6-04/probe-captures/pond_south.png`）：封了顶，地板和池岸大面积 z-fighting。dot 撤回是对的。

在 dot 的 worktree 里继续用分支 art/c6-04，运行：

```bash
cd ~/Dev/NullSpace-art-c6-bath
codex exec -m gpt-6.2-sol -c model_reasoning_effort=high --dangerously-bypass-approvals-and-sandbox \
  "$(sed -n '/^~~~text$/,/^~~~$/p' ~/Dev/NullSpace/Documentation/ArtBible/briefs/C6_04b_PondFlip_prompt.md | sed '1d;$d')" </dev/null > Logs/codex-c6-04b.log 2>&1
```

## 提示词

~~~text
你是 NULL SPACE 的美术代理（dot）。任务 C6-04b：接着你上一轮的 C6-04（art/c6-04，e5c212fd），把 Room_POND、Room_FLIP 做完，并返工 Room_SIDE、Room_SHED。规则仍按 C6-04 的 brief（~/Dev/NullSpace/Documentation/ArtBible/briefs/C6_04_ActOneTwo_prompt.md 第 1–5 节）。所有文档用中文写。中途不用停下等批准：做完、自检通过、提交、更新 HANDOFF 后停止。

==================== 0. 位置和开工 ====================
cd ~/Dev/NullSpace-art-c6-bath，分支 art/c6-04。先 git merge main（main 已合入子代理的 C6-B2：8 间屋根裏 / 客房和 42 个陈设碰撞盒）。可能只在 Data/Styles/SnowInnDressing.json 冲突：两边的房间段都保留，不要删别人的段。合并后重新编译你的四间房以外不需要；确认 compile_level.sh 的检查里第 6 章所有编译房间都是 FRESH。
只在这里读写和提交；不碰 ~/Dev/NullSpace、~/Dev/NullSpace-art-c6-back、~/Dev/NullSpace-c6merge；不切分支，不推送。看状态用 git status --short -uall。

==================== 1. lead 对第一轮的评审 ====================
- NOMON、CLOSET：通过，不用再动。
- SHED：太空，不像「支线奖励间」。要做到「小而满」：三面墙都有高件（到 1.6 m 以上），至少两个中景组（例如米袋 / 草包堆、木箱叠放、挂着的蓑衣和斗笠、雪具、绳圈、灯笼箱），地面有一两处低的堆放。彩蛋周围 1 m 和北门内 1.5 m 留空。合计仍 ≤ 25000 面。新的陈设不能长得像可推的箱子（第 6 章的箱子是 1 m 立方体，木色）：用草包、袋、竹篓、长条木箱，不要接近 1 m 的方块。
- SIDE：庭院模式自带的立面窗是四格纸窗，部分还发黄光，读成障子（⑦ 纸门机制）。要改编译器，见第 2 节 3)。
- POND：你撤回是对的（封顶 + 大面积 z-fighting）。见第 2 节 1)。
- FLIP：见第 2 节 2)。

==================== 2. 授权的编译器改动（只这三项） ====================
可以改 Tools/Blender/ch6/inn/ 下的编译器（compile_inn_room.py、compile_inn_exterior.py、igeom.py、iparts.py 等），条件：
- 每一项都做成 SnowInnDressing.json 房间段里的新选项，**缺省值 = 现在的输出**。不加选项的房间生成结果必须逐字节不变，hash 不变。用法和现有的 lanternGeometry / windowShoji 一样（compile_inn_room.py 第 60 行附近）。
- 改完以后，第 6 章已编译的其他房间（BATH、GUESTC、C6-02/03 的主线房、B1、B2）全部仍是 FRESH，不重编。如果某项改动不可避免地改了别人的 hash，停下，写进 HANDOFF，交给 lead，不要重编别人的房间。
- 不改关卡 JSON、gen_c6_snowinn.py、C# 玩法代码。

1) POND 无顶（选项名自定，例如 openSky）。Room_POND 在关卡 JSON 里是 ceiling: false，编译器却封了顶，还挂了吊行灯。要求：
   - 不生成天花、梁格和吊灯。天空、第三幕清晨的色调由运行时管。
   - **分层独占**：ArtParts.json 已经给 POND 摆了池岸、甲板、浮台、进水口、阀门（Codex 包）。编译房间不能再画同一个面。先列一张表：POND 的每一类表面（地板、池岸、池壁、池底、甲板、平台、墙、看台）由谁画（编译房间 / ArtParts / 运行时水面），写进 HANDOFF。编译房间跳过 ArtParts 已经画的部分（加选项，例如按 fixture / pool id 跳过），不要去改 ArtParts.json 里别人的件。
   - 验收：南入口、上层平台、中央甲板三个机位都没有闪烁（近处和远处各看一次），水面和浮台仍是画面中心。

2) FLIP 轴墙（选项名自定，例如 axisWallPanels、lampPanels）：现在编译器在可旋转房间的轴墙上无条件生成拟障子格子板和发光灯面，windowShoji 管不到。加两个开关分别关掉它们；轴座、安全带涂装、烘焙亮度保留。然后做 FLIP 的陈设：只贴墙、离墙 ≤ 0.3 m、任何一面当地板时都不挡门洞落点，也不能有「只有一个方向对」的东西（如立着的花瓶）。用你上一轮的 0° / +90° 两个姿态各截一张核对，放进三联图。

3) SIDE 庭院立面窗：庭院模式自带的立面窗换成不像障子的样式。可选：窗格改成木格子（不透光、无纸面），或只留窗框和暗色玻璃。不要发光面（运行时灯会照它）。加选项控制，SIDE 打开；BYARD 等其他庭院模式房间保持原样（不加选项 = 不变）。

如果某项在编译器里做不下来（比如分层独占需要改 ArtParts 的 hide 规则），跳过这项，写清楚原因和你建议的改法，交给 lead。

==================== 3. 自检和交付 ====================
- 机位：沿用 Tools/ArtShots/c6_04.json；POND、FLIP 现在要算成品。基线还用上一轮的 baseline/after。
- 自检四项（资产 QA → props/AssetQA_c6_04.json、art_check.py --staged、碰撞指纹只比 Collision/ 行且必须一致、三联图逐张看过）。
- 编译器改动的证明：一张表，列出第 6 章所有编译房间改前 / 改后的 hash，只有你的四间（POND、FLIP、SIDE、SHED）变了。
- 测试：Tools/verify.sh auto。如果它因为把辅助类 IceLoopRobot / ZoneRobot 当成测试类而退出 4（已知问题，不是你的错），改跑：
  FILTER='LevelC6SnowInnPlayTests|IceLoopBusyPlayTests|SnowInn' SHARDS=1 SOLVER=0 Tools/verify.sh play-only
- 新陈设如果有碰撞，就加进 briefs/c6_04_collision.json，前缀 Dressing_C604_。
- 在 art/c6-04 上提交，逐个 git add 明确路径。更新 HANDOFF_c6_04.md（在后面加「C6-04b」一节：四间各自做了什么、面数、编译器选项和缺省值、hash 表、POND 分层表、FLIP 两个姿态截图、三联图逐张说明、没做到的和原因）。
- 写完停止，等 lead 验收。除了开工时合 main，不做别的合并，不推送。
~~~
