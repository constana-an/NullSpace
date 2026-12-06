# 美术任务 C6-E2：第 6 章外景第二轮（2026-12-06）

C6-E1（dot，`2e2a6bf3`）和全章光照 C6-L1（子代理，`0d8771c4`）都已合入 main（`1edbb59b`），四盏石灯的碰撞也已接入关卡。E1 解决了「从室外看得到别的房间外壳」，COURT 从灰盒变成了雪庭，DESCENT 北向也修好了。lead 验收时记下的问题如下，本轮处理：

- **COURT 的雪墙**（`SnowWall_COURT`，20 × 2.6 × 1 m，玩法墙）还是一整块平的紫色板，只有模糊的颗粒纹理，像纸板。它是 COURT 最大的面，必须做成雪。
- **COURT 冰道北侧的路缘**（`Kerb_COURT_N`，11.4 × 0.6 × 0.3 m）还是暗红平板（ext_court_1 前景那条长红块）。
- **雪地几乎是平的**：COURT 和 YARD 的地面只有淡淡的方块，没有起伏，墙脚没有积雪。YARD 地上的新压雪带在主机位里读成两道黑色笔触。
- **近景雪坡太近、太硬**：GATE 南 / 西、LEDGE 北 / 西 的雪坡离玩家只有几米，大块平面三角形加平光，读成紫色岩壁或纸板，不像雪坡。需要分层：近处低矮的雪肩，中间一层松林或围栏，远处才是山。
- **POND 的竹子还是小**：两丛竹在角落花坛里，远看几乎看不见。种植要成组、够高、在雪里看得清。
- **光照已经变了**：C6-L1 加了分幕观感（黄昏 / 夜 / 清晨），外景也用 SHD_SnowInn_Compiled，会跟着变色。E1 的图都是黄昏。本轮每个主机位都要看三幕。

在 dot 的 worktree 里，lead 已从 main 切好分支 art/c6-e2，运行：

```bash
cd ~/Dev/NullSpace-art-c6-bath
codex exec -m gpt-6.2-sol -c model_reasoning_effort=high --dangerously-bypass-approvals-and-sandbox \
  "$(sed -n '/^~~~text$/,/^~~~$/p' ~/Dev/NullSpace/Documentation/ArtBible/briefs/C6_E2_Exteriors2_prompt.md | sed '1d;$d')" </dev/null > Logs/codex-c6-e2.log 2>&1
```

## 提示词

~~~text
你是 NULL SPACE 的美术代理（dot）。任务 C6-E2：第 6 章「雪宿」关卡 Level_C6_SnowInn 外景第二轮，接着你的 C6-E1（2e2a6bf3，已合入 main）。所有文档用中文写。中途不用停下等批准：做完、自检通过、提交、写 HANDOFF 后停止。

==================== 0. 位置和分工 ====================
cd ~/Dev/NullSpace-art-c6-bath，分支 art/c6-e2（lead 从 main 1edbb59b 切好）。只在这里读写和提交；不碰 ~/Dev/NullSpace、~/Dev/NullSpace-art-c6-back、~/Dev/NullSpace-c6merge；不切分支，不合并，不推送。看状态用 git status --short -uall。
main 现在包含：
- 你的 C6-E1；
- 全章光照 C6-L1：compile_inn_room.py 改了打光，29 间重烘，新增 Scripts/Rendering/SnowInnActLook.cs（按幕切观感）；ArtCapture 的机位多了可选字段 "act": "dusk" | "night" | "dawn"；
- 你提的四盏石灯碰撞：gen_c6_snowinn.py 的 DRESSING_BLOCKS 里的 Dressing_E1_*。
先读 Tools/Blender/ch6/inn/briefs/HANDOFF_c6_l1.md 第 1–3 节，了解分幕观感怎么影响外景。

文件分工和 E1 相同：
- 你可以改：ArtParts.json 里 Room_GATE / YARD / LEDGE / COURT / DESCENT / POND 的条目；Tools/Blender/ch6/ 下你的包，包括 ExteriorE1 和新包；compile_inn_exterior.py；iparts.py 只能新增函数；SnowInnDressing.json 里 POND 的段。
- 你不能改：
  - compile_inn_room.py，igeom.py / ipal.py 里已有的函数，ihash.py 的 STYLE_VERSION；
  - SnowInnActLook.cs、SHD_SnowInn_Compiled.shader、SHD_SnowInn_Sky.shader；
  - 运行时的太阳 / 月光、环境光、雾、各幕色调。
  外景在某一幕里不对（比如夜里灰泥发蓝、雪发紫），先用你自己的材质配方（Materials.json）解决。解决不了的写进 HANDOFF，交给 lead。
- 不改关卡 JSON、gen_c6_snowinn.py、玩法代码，不加碰撞体。新的可接触大件写成提案 briefs/c6_e2_collision.json（前缀 Dressing_E2_）。

==================== 1. 质量线 ====================
- 参照不变：第 5 章（Documentation/ArtBible/img/c3_comic/ch5_B_1.jpg、ch5_B_2.jpg），本章 GATE 主机位 ext_gate_1，以及 DESCENT 的 ext_descent_1 / ext_descent_2（E1 修好以后是本章最好的外景）。
- 雪要读成雪：
  - 柔和的圆滑曲面，不是大块平面三角形；
  - 顶面亮，侧面和背光面暗、偏冷；
  - 墙脚、石灯脚、台阶边有堆积；
  - 迎风面和背风面形状不同。
  低模可以，但要用平滑着色或足够的分段，不要让每个三角面各自一个亮度。
- 色板按 Documentation/ArtBible/Chapter6_SnowInn_Direction.md §2–§4。
- 机制禁区和 E1 完全相同：冰道和路缘、孤门前后 1.5 m、脚印雪地、压板、阀门、浮台和水面的活动范围、所有门洞前后，以及 #73 卡区（YARD 局部 x 0–1.2、z 0.9–3.1）只能保持原样。做之前再读一遍 gen_c6_snowinn.py 和 Tools/LevelSolver/c6_snowinn/act{1,2,3}_*.py 里这几间房的数据。
- 面数线不变：每件 ≤ 3000 面；每间室外房间本轮加 E1 新增合计 ≤ 40000 面；整关外景合计 ≤ 250000 面。

==================== 2. 要做的事（按优先级） ====================
1) COURT 雪墙 SnowWall_COURT（act2_night.py：中心 (0, 1.3, 0)，尺寸 20 × 2.6 × 1，房间局部坐标）。它是玩法墙：把中庭分成南北两半，中间没有缺口。
   要求：
   - 用 ArtParts 把它包成一道堆起来的雪墙：
     - 顶部是圆滑、高低起伏的雪脊，起伏 ±0.25 m 以内；
     - 两侧是向外鼓的雪坡，坡脚落到地面，向外伸出 0.3–0.6 m；
     - 可以露出几处被雪埋了一半的竹篱或木栅，说明它原来是围栏。
   - 视觉上不能比碰撞矮：碰撞顶在 2.6 m，雪脊最低处不低于 2.5 m。
   - 视觉上不能出现缺口或可以爬的台阶。
   - 坡脚不能伸进冰道（IceF_COURT_LANE、IceF_COURT_SPUR）和孤门 TF_COURT 前后 1.5 m。
   - 原来的平板用 hide 关掉（生成零件名先在场景里查清）。
   - 两端接墙的地方要收好，不能露出平板角。
2) COURT 路缘 Kerb_COURT_N（中心 (-3.3, 0.3, LANE_Z + 0.65)，尺寸 11.4 × 0.6 × 0.3）：暗红平板换成和 YARD 路缘（SM_YD_YardGround 那套）同一语言的石路缘，加积雪顶。尺寸和位置不变，顶面高度不变。
3) 雪地起伏（COURT、YARD 为主，GATE、LEDGE 顺手）：
   - 墙脚一圈积雪（高 0.1–0.4 m，向内伸出 ≤ 0.8 m）；
   - 远离路线的地方加缓坡和雪包；
   - 踏石半埋在雪里。
   限制：
   - 玩家走的地方（门洞之间的连线、冰道两侧 1 m、孤门、压板、石灯碰撞盒周围 0.5 m）保持平地，视觉高度 ≤ 0.05 m，不能让人以为要跳。
   - YARD 的压雪带（SM_E1_Yard_SweptTrack）在主机位里读成两道黑笔触：改成浅一点、边缘柔和的压实雪，或者删掉。
4) 近景雪坡分层（GATE 南 / 西、LEDGE 北 / 西，以及 E1 四向图里任何「近处一整面坡」的方向）：
   - 最近的那层压低、推远，或改成矮雪肩（≤ 1.5 m）；
   - 中间加一层：松林（成组，3–7 株，高矮不一）、竹篱、石垣或旅馆附属屋顶；
   - 远山留在最后。
   仍然必须挡住别的房间外壳：改完以后，E1 的 20 个四向机位再全部看一遍，不能有任何外壳回来。
   雪坡的着色按第 1 节「雪要读成雪」。
5) POND 种植：
   - 竹子成丛，高 2.5–4 m，至少两组，放在看台、低窗、门洞、阀门、浮台路线都不占的位置（C6-04b / E1 的分层表继续有效）；
   - 加一组雪松或石组，让庭院在南入口机位里有一个高的竖向元素；
   - 植物的叶子不能是纯黑剪影：在三幕里都要读得出是绿色或深青绿。
6) 三幕检查：c6_e1.json 里每间室外房间的主机位（ext_gate_1、ext_yard_1、ext_court_1、ext_ledge_1、ext_descent_1、ext_descent_2）和 POND 三个机位，各加 "act": "night" 和 "act": "dawn" 两个版本，放进新的 Tools/ArtShots/c6_e2.json。
   要求：
   - 夜里灯笼和石灯是暖点，雪是冷灰蓝，不是紫黑一片；
   - 晨里雪偏白，不能过曝；
   - 灰泥墙在三幕里都读成白墙。
   某一幕整体不对，而且是运行时色调造成的，写进 HANDOFF 交给 lead，不要去改观感代码。

==================== 3. 做法和自检 ====================
- 机位：
  - c6_e2.json = c6_e1.json 的 29 个机位 + 第 2 节 6) 的夜 / 晨机位；
  - COURT 雪墙另加 2 个机位：从南半看北、从北半看南，都要能看到整道墙和两端。
- 基线（这一轮的「前」就是 main 现在的样子）：Tools/art_shots.sh Tools/ArtShots/c6_e2.json --out Screenshots/art_shots/c6_e2/baseline
- 做完：Tools/art_shots.sh Tools/ArtShots/c6_e2.json --before-dir Screenshots/art_shots/c6_e2/baseline/after --out Screenshots/art_shots/c6_e2/final ，逐张打开看，不达标就回去改。
- 自检：
  - 资产 QA（Tools/Blender/qa/nullspace_asset_qa.py → 你的包目录 AssetQA_c6_e2.json）；
  - python3 Tools/art_check.py --staged；
  - 碰撞指纹只比 Collision/ 行，必须一致；
  - 第 6 章 29 间编译房间仍是 FRESH。compile_level.sh 没有只检查的模式，不要用它；逐间比 manifest.json 的 hash 和 python3 Tools/Blender/ch6/inn/ihash.py <关卡 JSON> <roomId> 的输出。
- 测试：Tools/verify.sh auto。如果它因为辅助类 IceLoopRobot / ZoneRobot 退出 4（已知问题），改跑：
  FILTER='LevelC6|IceLoopBusyPlayTests|SnowInn' SHARDS=1 SOLVER=0 Tools/verify.sh play-only
- 外部素材可以下载（CC0 优先，比如竹、松的低模），规则见 CLAUDE.md「外部素材」：许可、Documentation/ThirdPartyLicenses/README.md 登记、改成本章风格。

==================== 4. 交付 ====================
- 在 art/c6-e2 上提交，逐个 git add 明确路径。
- 写 Tools/Blender/ch6/inn/briefs/HANDOFF_c6_e2.md，内容：
  - 第 2 节每一项做了什么；
  - COURT 雪墙的视觉包络和碰撞的对照：最低雪脊高度、坡脚伸出、离冰道和孤门的距离；
  - 每间房的面数；
  - 禁区怎么避开；
  - 三联图路径和逐张说明，三幕分开写；
  - 自检结果；
  - 碰撞提案；
  - 没做到的和原因；
  - 需要 lead 处理的事。
- 写完停止，等 lead 验收。不合并、不推送。
~~~
