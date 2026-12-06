# 美术任务 C6-04：第 6 章第一、二幕剩余六间（2026-12-06）

第 6 章室内美术分两头做：dot 从前往后，lead 的子代理从后往前（第三幕两条支线 8 间已经做完，C6-B1）。这一批给 dot：主线的 POND、FLIP，第一幕支线的 SIDE、SHED，第二幕支线「无门之间」的 NOMON、CLOSET。子代理同时在做「屋根裏」（LOFT / EAVES / ATTIC / UPPER / NOOK）和 GUESTD / GUESTE / HIDE，两边互不碰对方的房间。

lead 在 main 合入 art/c6-b1 之后，在 dot 的 worktree 里切好分支 art/c6-04（`git -C ~/Dev/NullSpace-art-c6-bath switch -c art/c6-04 main`），再运行：

```bash
cd ~/Dev/NullSpace-art-c6-bath
codex exec -m gpt-6.2-sol -c model_reasoning_effort=high --dangerously-bypass-approvals-and-sandbox \
  "$(sed -n '/^~~~text$/,/^~~~$/p' ~/Dev/NullSpace/Documentation/ArtBible/briefs/C6_04_ActOneTwo_prompt.md | sed '1d;$d')" </dev/null > Logs/codex-c6-04.log 2>&1
```

## 提示词

~~~text
你是 NULL SPACE 的美术代理（dot）。任务 C6-04：给第 6 章「雪宿」关卡 Level_C6_SnowInn 的六间灰盒房间做正式美术：Room_POND、Room_FLIP、Room_SIDE、Room_SHED、Room_NOMON、Room_CLOSET。流程和标准沿用你做过的 C6-02 / C6-03。所有文档用中文写。中途不用停下等批准：做完、自检通过、提交、写 HANDOFF 后停止。

==================== 0. 位置和前置检查 ====================
cd ~/Dev/NullSpace-art-c6-bath，分支 art/c6-04（lead 已从本地 main 切好）。开工前先确认：git log main --oneline 里有 "Merge art/c6-b1"（子代理的第三幕美术，带编译器改动和 33 个新的陈设碰撞盒）。如果没有，停下，告诉 lead，不要在旧编译器上开工；否则合并后你的房间会全部过期。
只在这里读写和提交；不碰主工作区，不碰子代理的 ~/Dev/NullSpace-art-c6-back，不切换分支，不合并，不推送。看状态用 git status --short -uall。

==================== 1. 沿用的规则 ====================
~/Dev/NullSpace/Documentation/ArtBible/briefs/C6_02_MainRooms_prompt.md 第 1–4、6–9 节（必读、质量线、玩法禁区、候选库用法、做法、自检、提交、禁止），以及 C6_03_MainRooms_pass2_prompt.md 第 2 节 1)–2) 的验收标准，全部继续有效：
- 每面长墙（≥ 6 m）至少有一组高件（顶部 ≥ 1.6 m）；每间房至少一个中景组（3–6 件挨在一起，讲一件事）。
- 木地板最多两种木色，亮度差 ≤ 10%。冰面、水面、机制物件必须是地面上最显眼的。
- 每件 ≤ 3000 面，每间房陈设合计 ≤ 25000 面。
- 不加障子那种格子纸面的屏风、板子（第 6 章有纸门机制 ⑦）；不新增运行时灯或发光件；不改关卡 JSON、gen_c6_snowinn.py 和玩法代码。
- 光：这一轮不要求硬边光斑（lead 以后对全章统一做光照），但每间房都要有明暗关系，墙角和天花比地面暗。

==================== 2. 这一批新增的规则 ====================
1) 编译器在 C6-B1 新增了两个房间选项，写在 Data/Styles/SnowInnDressing.json 的房间段里，缺省都是 true：
   - lanternGeometry：false = 编译器不画脚印石灯的模型（灯光和雪堆保留）。凡是 ArtParts.json 已经给这盏灯放了 SM_SnowInn_FootprintLantern_Body 的房间，都必须设 false，否则会叠出两层灯顶。**Room_SIDE 就是这种情况，必须设 false。**
   - windowShoji：false = 不给窗自动加障子板。
   编译器的其他部分仍然只读。确实需要改的话，停下，写进 HANDOFF 交给 lead。
2) SnowInnDressing.json 只新增你这六间房的段落，不动别人的段落。新的陈设源文件用前缀 C604_（Tools/Blender/ch6/inn/props/C604_*.blend）。可以复用已有的 props（Pass2_*、B1_* 等，只读引用）。
3) 碰撞提案新建 Tools/Blender/ch6/inn/briefs/c6_04_collision.json，盒子 id 前缀 Dressing_C604_；由 lead 合并时加进关卡。
4) 机位文件新建 Tools/ArtShots/c6_04.json，每间房 2 个机位（POND 和 FLIP 各 3 个）。

==================== 3. 六间房 ====================
玩法禁区先读 Documentation/GDD/c6/zones/Act1_Dusk_v0.1.md 和 Act2_Night_v0.1.md 里对应的章节，再读 gen_c6_snowinn.py 里这几间房的门、窗、pools、fixtures、箱子路线和机制位置。门洞前后、推箱和滑冰路线、浮台和水面的活动范围、压板、阀门、彩蛋周围，都不能被陈设挡住，也不能放看起来能互动的东西。
- Room_POND（庭池，主线，第一幕 + 第三幕，16×6×14，有水池 / 浮台 / 2.5 m 平台 / 阀门 / 东墙一扇窗）：全章最显眼的房间之一。水面和浮台必须是视觉中心；陈设只放在池边和墙边。叙事是旅馆的室内庭池（石砌池岸、竹或木的围栏、石灯、雪中的植物）。注意：第三幕是清晨，运行时会改色调，烘焙只管亮度。
- Room_FLIP（翻转客房，主线第二幕，8 m 立方体，可旋转）：房间会整体旋转，任何一面都可能变成地板。陈设只能贴在墙面上、很薄（离墙 ≤ 0.3 m），不能有"只有一个方向是对的"的东西挡住门洞的旋转落点；安全带涂装和轴座必须保持清楚。编译器已经支持可旋转房间（compile_inn_room.py 里的 rotation / 轴座），先用一个机位确认旋转前后画面都正确，再做陈设；如果编译器处理不了，就跳过这间写进 HANDOFF，不要改编译器。
- Room_SIDE（侧院，第一幕支线，14×4×12，有脚印）：带 footprints 的房间编译器走庭院模式，不读陈设，所以这间只编译（lanternGeometry: false），不做陈设。在 HANDOFF 里写清楚编译后的效果。
- Room_SHED（小仓库，第一幕支线奖励间，6×6）：小而满的仓库，作为支线奖励要有"找到了"的感觉，可以比别的房间密一点，但彩蛋位置周围留空。
- Room_NOMON（无门之间，第二幕支线，6×6，有障子机制）：这间房的谜题就是纸门 / 剪影，陈设绝对不能和障子、剪影、行灯混淆。宁可少放，房间的"安静、没有门"的感觉比热闹重要。
- Room_CLOSET（押入，第二幕支线，6×6，有第二题的箱子）：被褥、行李、收纳箱的意味；箱子的推动路线和停靠位留空，陈设不能和可推的箱子长得像。

==================== 4. 做法 ====================
1) 基线：Tools/art_shots.sh Tools/ArtShots/c6_04.json --out Screenshots/art_shots/c6_04/baseline
2) 建模、陈设 → Tools/Blender/ch6/inn/compile_level.sh Level_C6_SnowInn Room_POND Room_FLIP Room_SIDE Room_SHED Room_NOMON Room_CLOSET
3) 三联图：Tools/art_shots.sh Tools/ArtShots/c6_04.json --before-dir Screenshots/art_shots/c6_04/baseline/after --out Screenshots/art_shots/c6_04/final
   逐张打开，和第 5 章参照（Documentation/ArtBible/img/c3_comic/ch5_B_1.jpg、ch5_B_2.jpg）比较；不达标就回去改，不要交。
4) 自检四项（nullspace_asset_qa.py → props/AssetQA_c6_04.json、art_check.py --staged、碰撞指纹只比 Collision/ 行且必须一致、三联图）。再确认已经编译的其他 15 间房和外景仍然全部 FRESH。
5) Tools/verify.sh auto 全绿（磁盘紧张时用 SHARDS=1）。

==================== 5. 交付 ====================
- 在 art/c6-04 上提交，逐个 git add 明确路径。
- Tools/Blender/ch6/inn/briefs/HANDOFF_c6_04.md（一页）：每间房新增的陈设和面数、怎么避开玩法禁区、FLIP 旋转后的检查结果、SIDE 编译后的效果、三联图路径和逐张说明、四项自检、碰撞提案、没做到的部分和原因、需要 lead 处理的事。
- 写完停止，等 lead 验收。不合并、不推送。
~~~
