# 美术任务 C1M 第三轮（2026-12-06）

lead 复审了二轮精做（`art/c1m-impossible` 1b36593a），结论是暂不合并。技术面全过；画面上，lead 点名的两处（大厅明暗、北窗和西窗认塔）没达标，彭罗斯还有一处倒退。这一轮只改这几处，其他保持不动。

```bash
cd ~/Dev/NullSpace-art-c1m
codex exec -m gpt-6.2-sol -c model_reasoning_effort=high --dangerously-bypass-approvals-and-sandbox \
  "$(sed -n '/^~~~text$/,/^~~~$/p' Documentation/ArtBible/briefs/C1M_Impossible/Review3_prompt.md | sed '1d;$d')" </dev/null > Logs/codex-c1m-r3.log 2>&1
```

## 提示词

~~~text
你是 NULL SPACE 的美术代理（dot）。这是 C1M 不可能空间美术的第三轮。你上一轮的交付是 art/c1m-impossible 上的 1b36593a，交接在 Tools/Blender/ch1_redo/C1M_Impossible/HANDOFF_review2_finish.md（文件路径以 git show --stat 1b36593a 为准）。原来的 brief 在 Documentation/ArtBible/briefs/C1M_Impossible/*_brief.md，里面的规则继续有效（玩法禁区、不改关卡 JSON / 玩法代码、碰撞不变、资产流程 Documentation/ArtBible/Blender_Asset_Pipeline.md、质量线只对比第 5 章）。所有文档用中文。中途不用停下等批准：做完、自检通过、提交、写交接后停止。

==================== 0. 位置 ====================
cd ~/Dev/NullSpace-art-c1m（分支 art/c1m-impossible）。只在这里读写和提交；不碰主工作区 ~/Dev/NullSpace，不切换分支，不合并，不推送。看状态用 git status --short -uall。

==================== 1. 已经通过的部分（保持不动） ====================
彭罗斯踏步换回奶油 / 桃色并保留扶手（penrose_01）、包裹恢复原箱、回头路恢复 C-2 / K-1 门牌、三个直角拆掉跨门洞的灰条、两条新加的 EditMode 测试。这些不要再改。

==================== 2. 这一轮要解决的 ====================
1) 1-02 小屋大厅（机位 shed_02_hall_entry，以及 shed_01 / shed_03 / shed_04 不能变差）
   问题：地面的"日光"只有几块零碎的白色小斑，看不出是窗投下来的光；大片深蓝地面和均匀的桃色墙之间没有明暗主次。你的交接里自己也写了：18,921 个采样点只有 38 个被直射光照到，而且全在东侧 x≈6.13–7.46 m 的边缘条带，日光基本照不进大厅中部。
   要求：
   - 调整烘焙用的日光方向和高度角，必要时调整高窗的位置或尺寸（高窗是外观件，关卡 JSON 不变），让入门机位 shed_02 的地面中部出现 2–3 块成形的窗光斑：形状能对应窗洞，边缘清楚，尺度参照 Documentation/ArtBible/img/c3_comic/ch5_B_1.jpg 的光斑。
   - 墙角、天花和柱后明显压暗，入门第一眼要有明暗主次。目标是接近第 5 章参照的明暗关系，不是整体调暗。
   - 路线、柱门和花园 EXIT 只要求不被遮挡、可以读清楚，不要求避开光斑；光斑落在路线上没关系。
   - 光照方向要和院子开场的太阳一致（院子里影子朝西北）。如果因此必须改窗的朝向或位置，在交接里写清楚。
   - 在交接里给出新的直射命中统计（命中点数、覆盖范围），证明光进了大厅中部。
2) C2 三个直角：北窗、西窗第一眼要认出塔（机位 corners_02_yard_tower、corners_04_west_window；corners_05 / corners_06 一并检查）
   问题：窗后的塔是一根暗紫色柱子，明度和后面的走廊几乎一样，前面还有窗棂和玻璃反光的斜纹；新加的 SM_C1M_TowerWindowDatum 标记很淡，改前改后几乎看不出区别。第一眼读到的是"对面一条走廊"，不是"一座塔"。
   要求：
   - 塔身要和背景分开：塔身受光、偏亮（Art_v2 的 Ivory / Peach），背后的走廊压暗；或者反过来用深色塔身衬亮背景。总之塔的轮廓要在缩略图大小下一眼可认。
   - 窗棂不要正好挡在塔身中线上（可以调竖棂位置或间距，玻璃件属于外观层；碰撞和门洞不动），玻璃的反光斜纹减弱，不要横穿塔身。
   - 塔身上的标记（基座 / 窗高腰线）对比要拉开，要能看出塔有底、有身。
   - 改前改后要有明显区别；四个窗的同机位对照都要重拍。
3) 1-09 彭罗斯 penrose_03_top_down：这一轮倒退了
   问题：改前楼梯平台上有几块日光斑，改后没了，踏步整体也变暗了。
   要求：恢复平台上的日光斑，踏步不要比改前暗。penrose_01 的奶油 / 桃色踏步保持不变。
4) 截图和交接要整理
   - final2/ 根目录和 final2/engine/ 下有同名的 *_compare.jpg，但内容不一样，lead 分不清哪套是最终版。这一轮的输出放进新目录 Screenshots/art_shots/c1m_impossible/final3/，只保留一套。
   - 上一轮交接里写的 review_sheets/C1M-大厅烘焙对照.jpg 不存在。这一轮的交接只写实际存在的文件。

==================== 3. 做法 ====================
1) 基线就是 1b36593a 的结果。用 review_shots_final2.json 的同一组机位，先把 1b36593a 的画面拍一遍作为 before。
2) 改大厅烘焙和窗件 → 重烘 Room_HALL（Tools/Blender/art_bake/bake_all.sh）；改三个直角的塔身、标记、窗棂、玻璃；修彭罗斯的光。
3) 拍三联图到 final3/（before = 1b36593a，after = 本轮，reference = 第 5 章），并按关卡重做 review_sheets。逐张打开，和第 5 章参照比较；第 2 节 1)–3) 有没解决的就回去改，不要交。
4) 自检：Blender nullspace_asset_qa.py、Tools/art_check.py --staged、烘焙无 [ArtBake] … STALE、LevelSceneFingerprint 五关 Collision/ 行和改前逐行相同、Tools/verify.sh auto 全绿。玩家相机再核一次小屋柱门的门膜不黑。

==================== 4. 交付 ====================
- 在 art/c1m-impossible 上提交，逐个 git add 明确路径，提交前先 rebase 到本地 main 最新提交（git rebase main；只是 rebase，不合并）。
- 交接 Tools/Blender/ch1_redo/C1M_Impossible/HANDOFF_review3.md（一页）：逐条回应第 2 节 1)–4)（做了什么；没做到的写原因）；大厅新的日光参数和直射命中统计；三个直角改了哪些件；彭罗斯怎么恢复的；final3/ 下每张三联图的逐张说明；自检结果。
- 写完停止，等 lead 验收。不合并、不推送。
~~~
