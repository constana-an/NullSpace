# 美术任务 C7-01：第 7 章解谜道具（给 dot，2026-12-06）

dot 刚交了 `Tools/Blender/ch7/OperaPuzzleKit`：真假拱门景片、月景吊幕（行程 2.92 m）、侧台拨杆 + 配重、一对连接门框。lead 已审，结论在下面提示词的第 1 节。这一轮分两件事：先改 OperaPuzzleKit，再做 `C7_01_PuzzleProps_brief.md` 里剩下的道具。

**为什么这一轮只在 Blender 里做、不用 worktree**：磁盘只剩约 12 GB，再开一个 worktree 就要再导入一整份 Library，空间不够。第 7 章的美术文件目前也都没入库，从 main 切出去的 worktree 里看不到。所以这一轮只跑 Blender，不开 Unity，也不碰 git，在 main 工作区里**只写 `Tools/Blender/ch7/` 下面两个目录**。进引擎的接入和截图由 lead 做。

启动方式：Blender 必须在沙箱外跑，见 memory 和 `~/.codex/AGENTS.md`。

```bash
cd ~/Dev/NullSpace
codex exec -m gpt-6.2-sol -c model_reasoning_effort=high --dangerously-bypass-approvals-and-sandbox \
  "$(sed -n '/^~~~text$/,/^~~~$/p' Documentation/ArtBible/briefs/C7_01_PuzzleProps_prompt.md | sed '1d;$d')" </dev/null > Logs/codex-c7-01.log 2>&1
```

## 提示词

~~~text
你是 NULL SPACE 的美术代理（dot）。任务 C7-01：第 7 章歌剧院的解谜道具。所有文档用中文写。这一轮只用 Blender，不开 Unity，也不碰 git。做完、自检、写好 HANDOFF 以后停止。

==================== 0. 位置和边界 ====================
- 工作目录 ~/Dev/NullSpace，这是 main 工作区，别的会话也在用。
- 只能写两个目录：
  - Tools/Blender/ch7/OperaPuzzleKit/（你上一轮的包）
  - Tools/Blender/ch7/props/（本轮新包）
- 其他文件一律只读，特别是：Tools/Blender/ch7/OperaReference/、Assets/**、关卡 JSON、代码、文档。
- 不运行 git add / commit / checkout / stash / reset，不打开 Unity，不跑 Tools/verify.sh。lead 会提交并接入引擎。
- 必读：
  - Documentation/ArtBible/Blender_Asset_Pipeline.md
  - Documentation/ArtBible/briefs/C7_01_PuzzleProps_brief.md（本轮的范围）
  - Documentation/Architecture/Ch7_Carry_Contract.md §1、§5（哪些能拿、外观接口）
  - Tools/Blender/ch7/OperaReference/README.md（地图）
- 地图的源文件是 Tools/Blender/ch7/OperaReference/C7_OperaReference.blend，坐标见 build_reference_opera.py。贴图 Assets/_Project/Art/Chapter7/OperaReference/Textures/ 可以复用；其中 7 张取自参考视频，已经登记授权（Documentation/ThirdPartyLicenses/README.md 末节）。

==================== 1. 先改 OperaPuzzleKit（lead 审图意见） ====================
已经做对的，保持不动：
- 6 个集合各自有 ROOT，活动部件单独做成 PIVOT。
- 配重下降和月景上升都是 2.92 m，拨杆两档。
- 2.92 m 的行程：lead 按源坐标核过。升起后月牙露出；吊幕在桁架后约 0.7 m，扫不到桁架；吊幕顶边约 z 10.27 m，舞台塔顶板在 11.77 m，碰不到。

要改的（按优先级）：
1) 【必须】连接门框 C7_04_Connect_Stage / C7_04_Connect_High 的净口是 1.43 × 2.24 的拱。
   项目规定所有门洞都是 2.2 m × 2.2 m 的正方形（CLAUDE.md「v1.1 Q3」）。运行时的门膜和碰撞就是这个正方形，所以现在的拱框会盖住门洞两侧，玩家看到的门比实际能走的窄。
   改法：门框内沿必须完整包住 2.2 × 2.2 的正方形，框体不能伸进正方形里。
   - 方案 a：拱脚线在 2.2 m，内半径 1.1 m，拱顶约 3.3 m，拱和方口之间的半月形填板做成装饰面；
   - 方案 b：方口门楣在 2.2 m，拱形线脚放在门楣上方。
   两种都做灰模，各渲染一张，lead 来选。月牙牌放在门楣以上。
   Socket 原点在门槛边中点（墙中心面上），把 ROOT 对齐到这里。
2) 【必须】网格里不能有字。拨杆架上的 HOLD / REVEAL / FLY 01 改成空白牌底，文字区尺寸写进自定义属性（text_area_m、text_key），游戏里的文字走 UiText，中英双语。月牙、横杠这类图形符号可以保留。
3) 【必须】所有 _COL 集合改名为 PROPOSAL_COL_*，在 HANDOFF 里写明它们只是提案。项目里的碰撞只来自关卡 JSON 和生成器，FBX 不带碰撞网格。另写一份 collision_proposal.json，记录每个碰撞盒的中心和尺寸（相对 ROOT，米）。
4) 真景片 C7_01_OpenFlat 的净宽 1.31 m：在 HANDOFF 里写清楚它是"人能走过的景片洞"，不是门（Socket）。玩家胶囊直径 0.7 m，走得过。如果它将来要做成门，同样要改成 2.2 m 的正方形，届时 lead 会再派活。
5) UV：新做的木件和金属件现在是盒投影，重叠 100%，第 5 章那种 AO 烘焙会坏。要求：给每件补一套不重叠的 UV2（lightmap / AO 用）；UV1 可以保留重叠的 trim。
6) 手工节点材质在 Unity 里导不进去。改成贴图驱动：反照率 + 粗糙度，或者用 trim sheet，最多 4 张。材质名用 M_C7Puzzle_*，并写一张 Materials.json（材质名 → 贴图 → 颜色说明）。
7) FBX：每个集合导出一个文件，到 Tools/Blender/ch7/OperaPuzzleKit/export/SM_C7_<名>.fbx。米制，用项目 Parts 的导出约定（axis_forward=-Z、axis_up=Y、apply_unit_scale、bake_space_transform、FBX_SCALE_UNITS、use_triangles，见 Tools/Blender/ch1_redo/TrailerKit/build_trailer_kit.py 第 336 行起，那里也有回读校验的写法），导出后在 Blender 里回读一次，核对尺寸。活动部件保持为单独的子物体，名字带 _Pivot 或 _Move。

==================== 2. 再做本轮新道具（Tools/Blender/ch7/props/） ====================
范围以 brief §3 为准（brief 里吊杆已经划掉，不做）：
- 3.1 可拿道具 8 件：号牌、节目单、乐谱页、面具、剑、戏票、色片、指挥棒；
- 3.2 插槽陈设 4 件：寄存格墙（5 格，可拼接，每格有可开关的小门）、检票口、指挥台、道具桌；
- 3.3 原地机关 4 件：舞台监督台、拉绳栏、追光灯、景片车。
要求：
- 舞台监督台和拉绳栏要和你的 C7_03_FlyControl 用同一套语言：胡桃木 + 黑铁 + 黄铜，月牙或横杠这类图形提示。三件放在一起要像同一个舞台机械团队做的。
- 可拿道具的轴心在底面中心，+Z 朝前（导出后）。每件给出手持偏移和查看偏移的建议值，写进 props/CarryLooks_proposal.json，格式按契约 §5。
- 编号、票面、乐谱页码这些地方留空白，并写自定义属性 text_area_m。
- 色片的彩片用单独的材质槽 Gel，颜色到运行时再换。提示灯、插槽生效时会亮的面也用单独的材质槽（*_Emit）。
- 可交互的提示不能靠红色：红色只给可重连门，而剧院本身满墙红绒。
- 面数和材质预算按 brief §4。
- 源文件和生成脚本：props/build_c7_props.py → props/C7_Props.blend + export/*.fbx。用
  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 -P ...
  要能完整重新生成。

==================== 3. 构图审阅（替代引擎内三联图，这一轮不开 Unity） ====================
- 把 Tools/Blender/ch7/OperaReference/C7_OperaReference.blend 里的相关区域以链接方式引入（link，不要改原文件），在下面这些位置摆上你的道具，从玩家眼高 1.6 m 渲染：
  - 西廊衣帽间柜台前 1.5 m：寄存格墙 + 号牌 + 柜台；
  - 右侧台 RIGHT WING 入口：舞台监督台 + 拉绳栏 + FlyControl；
  - 上层楼座前沿：追光灯；
  - 景片周转室门口：景片车；
  - 乐池：指挥台 + 指挥棒；
  - 每件可拿道具：一张手持图（右下）和一张查看图（镜头前 0.35 m）。
- 每个机位同时出一张「只有原场景」的图，前后成对放进 props/review/。灯光尽量接近 OperaReference 的预览灯。
- 参照：第 5 章 Documentation/ArtBible/img/ch5_bar/。这一轮看重的是完成度：倒角、分层、接触阴影、成组摆放。

==================== 4. 自检 ====================
- 资产 QA：Tools/Blender/qa/nullspace_asset_qa.py，两个包分别输出 AssetQA.json。错误数必须是 0；警告逐条说明是不是故意的。
- FBX 回读：尺寸、轴向、子物体名、材质槽。
- 你自己逐张打开 review 图检查：不能有悬空件、穿插、拉伸的 UV，近看边缘不能锯齿。
- 预算核对表：每件的三角面数和材质数。

==================== 5. 交付 ====================
- 写 Tools/Blender/ch7/props/HANDOFF_c7_01.md，内容：
  - 第 1 节每条怎么改的，连接门框 a / b 两个方案各附图；
  - 第 2 节每件的尺寸、面数、活动部件和轴心；
  - CarryLooks_proposal.json、两份 collision_proposal.json 的说明；
  - review 图逐张说明；
  - 自检结果；
  - 没做到的和原因；
  - 需要 lead 处理的事（接入引擎、选门框方案等）。
- 同时更新 OperaPuzzleKit/HANDOFF.md 的「接入注意」。
- 写完停止。不运行 git，不打开 Unity。
~~~
