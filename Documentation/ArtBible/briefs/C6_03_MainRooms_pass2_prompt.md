# 美术任务 C6-03：第 6 章主线五间 + 客房廊北墙，第二遍（2026-12-05）

C6-02 已合进 main：五间房从灰盒变成了正式房间，技术自检全过；但画面还没到第 5 章的水平。这一遍只改画面，范围相同。沿用同一个 worktree；lead 已从 main 切出 `art/c6-03`。Codex 以**完全权限**运行：

```bash
cd ~/Dev/NullSpace-art-c6-bath
codex exec -m gpt-6.2-sol -c model_reasoning_effort=high --dangerously-bypass-approvals-and-sandbox \
  "$(sed -n '/^~~~text$/,/^~~~$/p' ~/Dev/NullSpace/Documentation/ArtBible/briefs/C6_03_MainRooms_pass2_prompt.md | sed '1d;$d')" </dev/null > Logs/codex-c6-03.log 2>&1
```

## 提示词

~~~text
你是 NULL SPACE 的美术代理。这是任务 C6-02（第 6 章雪宿主线五间 Room_HALL / Room_LANE / Room_UP / Room_BATHG / Room_SVC + Room_GUESTC 北墙）的第二遍。C6-02 已经合进 main，你上一份提示词 ~/Dev/NullSpace/Documentation/ArtBible/briefs/C6_02_MainRooms_prompt.md 的第 1–5、7–9 节全部继续有效（必读、质量线、玩法禁区、候选库用法、六个房间的留空和可布置区、自检、提交、禁止），只有下面写明的地方例外。所有文档和 HANDOFF 用中文写。中途不用停下等批准：做完、自检通过、提交、写 HANDOFF 后停止。

==================== 0. 位置 ====================
cd ~/Dev/NullSpace-art-c6-bath（分支 art/c6-03，lead 已从 main 切好，Library 已导入）。只在这里读写和提交；不碰主工作区，不切换分支，不合并，不推送。看状态用 git status --short -uall。

==================== 1. 这一遍之前已经变了的东西 ====================
- 关卡里现在有陈设的碰撞：lead 把你在 c6_bath_guestc_collision.json 和 c6_02_collision.json 里提的 16 个盒子，加进了关卡生成脚本 Tools/LevelSolver/gen_c6_snowinn.py 的 DRESSING_BLOCKS（关卡 JSON 里是 Dressing_* 的 Block fixtures）。你仍然不能改关卡 JSON 或这个脚本。
  所以：这一遍移动、换掉或新增的陈设，碰撞提案要跟着更新（同一个 c6_02_collision.json，写全量，不是增量），lead 合并时同步进脚本。已有盒子对应的件如果没动，提案里保持原样。
- 机位文件 Tools/ArtShots/c6_02.json 的参照图换了：原来指向的第 5 章图是地面特写，没法比房间。现在都指向 Documentation/ArtBible/img/c3_comic/ch5_B_1.jpg / ch5_B_2.jpg（第 5 章室内全景）。先打开这两张看清楚：墙有分层的石砌和深色腰线，天花有退台，光从顶部斜射下来，地面有明显的光斑，墙角和顶部偏暗。这就是要对齐的完成度。

==================== 2. lead 对 C6-02 的验收意见（这一遍要解决的） ====================
1) 太空。陈设小、矮、缩在墙角，墙面大面积空白灰泥；大堂读不出「有人在经营的旅馆」，客房廊北墙只有约 0.7 m 高的一条腰板，仍然像缺了东西。
   要求：
   - 每个房间的每一面长墙（≥ 6 m）至少有一组「高件」（顶部 ≥ 1.6 m）：高而浅的格架 / 吊柜（深 ≤ 0.45 m，不能是方箱，见上一份提示词第 3 节）、挂轴、壁挂架、衣桁、屏风（实心画面板，不能有障子那样的格子纸面）、空白的木招牌（不写字）。
   - 每个房间至少一处「中景组」：3–6 件大小不同的东西挨在一起，讲一件事（例如帐场：矮台 + 账册 + 砚 + 算盘形的木件 + 背后的格架和招牌；后勤：搁板上下两层的桶、箕、席卷 + 墙上挂的工具）。
   - 大堂是重点：进门第一眼（机位 hall_1_entry_east）要看到帐场整组，而不是一张孤立的桌子。
   - 客房廊北墙 x ∈ [−0.2, 4]：腰板做满这一段，再加一件挂轴或挂饰，和一个贴墙的低搁板（高 ≤ 0.9 m、深 ≤ 0.35 m）上放两三件小器物。不能像门、障子、窗、壁橱门。
   - 预算不变：每件 ≤ 3000 面，每房陈设合计 ≤ 25000 面（C6-02 用到的最多是 7004 面，空间很大）。
2) 木地板太花。冰槽回廊、浴场门口、检修通道的木板颜色深浅差得太大，像拼布，还和冰面抢视线。
   要求：最多两种木色，亮度差 ≤ 10%；板子加长、走向统一；接缝只用细暗线。冰面必须仍然是地面上最显眼的条带。
3) 光太平。整个房间亮度均匀，几乎没有明暗关系；大堂东门上方还有一块很亮的光斑。
   要求：
   - 烘焙里加有方向的光：用编译器能烘的高窗 / 天窗 / 磨砂高窗（参考你在 Room_BATH 做的 NorthClerestory：贴墙高处的磨砂窗件，不是真开口，关卡 JSON 不变），让每个房间地面上有一两块明确的光斑，墙角、天花和柱后明显更暗。
   - 只改烘焙（Light.exr）和陈设；不新增运行时灯具、不加发光件（上一份第 3 节仍然有效）。
   - 查一下大堂东门上方那块亮斑是哪来的（运行时门牌灯、烘焙还是运行时房间点光源）。如果来自 Unity 运行时的灯，只在 HANDOFF 里写清楚原因和建议，不要改玩法代码，lead 来处理。
4) 编译器哈希：现在房间的哈希包含整份关卡 JSON，玩法上随便改一个别的房间（这次 lead 只加了碰撞盒），7 个已编译房间就全部过期、要重烘。
   要求：查清 compile_inn_room.py 对一个房间到底读了关卡 JSON 的哪些部分（本房间条目、邻房？门、窗、pools、fixtures……），让 ihash.py 和 SnowInnLevelStyle.cs 的 HashOf 只哈希这些部分（规范化后），两边仍然必须一致。如果编译时读了 fixtures，Block 类的 Dressing_* 碰撞盒不应影响烘焙结果，可以排除。改完后所有已编译房间按新哈希重编，全部 FRESH；在 HANDOFF 里写清楚现在哈希包含什么。

==================== 3. 做法 ====================
1) 基线：Tools/art_shots.sh Tools/ArtShots/c6_02.json --out Screenshots/art_shots/c6_03/baseline（基线就是 C6-02 的结果）。
2) 改编译器 / 哈希（第 2 节 3）、4)）→ 改陈设（1)、2)）→ 编译：
   Tools/Blender/ch6/inn/compile_level.sh Level_C6_SnowInn Room_HALL Room_LANE Room_UP Room_BATHG Room_SVC Room_GUESTC
   改了编译器脚本的话，按上一份第 6 节 4) 把 CompiledSnowInn/ 下所有已编译房间 FORCE=1 重编（包括 Room_BATH 和各沙盒），全部 FRESH。
3) 三联图：Tools/art_shots.sh Tools/ArtShots/c6_02.json --before-dir Screenshots/art_shots/c6_03/baseline/after --out Screenshots/art_shots/c6_03/final
   打开全部 11 张 *_compare.jpg，和新的第 5 章参照逐张比；没解决第 2 节 1)–3) 的就回去改，不要交。
4) 自检四项（上一份第 7 节），QA 结果写到 Tools/Blender/ch6/inn/props/AssetQA_c6_03.json；碰撞指纹的「改前」用 lead 切分支时的提交（git merge-base HEAD main）。
5) 碰撞提案更新 c6_02_collision.json（全量）。

==================== 4. 交付 ====================
- 在 art/c6-03 上提交，逐个 git add 明确路径。
- Tools/Blender/ch6/inn/briefs/HANDOFF_c6_03.md（一页）：逐条回应第 2 节 1)–4)（做了什么，没做到的写原因）；每个房间新增 / 换掉的陈设和面数；新的哈希包含什么；大堂东门亮斑的原因；三联图路径和逐张说明；四项自检；碰撞提案相对 C6-02 改了哪些盒子。
- 写完停止，等 lead 验收。
~~~
