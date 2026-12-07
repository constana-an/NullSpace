# 美术任务 C7-03d：整段栏杆改回原剧院的饰面和栏杆柱比例（给 dot，2026-12-07）

C7-03c 已经接进 Unity：12 条整段栏杆都已摆上，扶手连续，原部件全部对上，挂衣和池座也都通过了。剩下一个问题：整段栏杆的**饰面和栏杆柱的样式**和原剧院不一致。引擎里看，楼梯、平台、侧院三处都从“象牙白宝瓶柱 + 金色扶手 / 石材端柱”变成了“深色细木车削柱”，和周围的象牙白、金色、石材装修脱节。

| 区 | 原剧院（被替换的渲染器后缀 = 饰面） | 03c 交付的 |
|---|---|---|
| 01 大楼梯 | 扶手 `_Wood`、底座 `_Ivory`、金线 `_Gold`、栏杆柱 `_Ivory`、端柱 `_StairStone`、端柱箍 `_Brass` | 栏杆柱 Oak（深棕），端柱 Limestone |
| 02 平台 | 扶手 `_LandingGilt`、底座 / 栏杆柱 `_LandingPlaster`、柱座 `_LandingLimestone`、端头 `_LandingGilt`、楼梯口端柱 `_LandingMarble`（方墩 + 金球） | 扶手 Walnut，栏杆柱 Oak，端柱象牙色细柱 + 尖顶 |
| 08 侧院 | 扶手 `_ScenicIron`、底座 / 栏杆柱 `_Ivory`、金线 `_Gold` | 栏杆柱 CastIron（黑） |

引擎内对照（lead 截的，同一机位）：
- `Screenshots/c7dress/c7m_landing_rail_before.png` / `_after.png`
- `Screenshots/c7dress/c7m_foyer_before.png` / `_after.png`
- `Screenshots/c7dress/c7m_court_steps_before.png` / `_after.png`

```bash
cd ~/Dev/NullSpace
codex exec -m gpt-6.2-sol -c model_reasoning_effort=high --dangerously-bypass-approvals-and-sandbox \
  "$(sed -n '/^~~~text C7-03d$/,/^~~~$/p' Documentation/ArtBible/briefs/C7_03d_RailFinish_prompt.md | sed '1d;$d')" </dev/null > Logs/codex-c7-03d.log 2>&1
```

## 提示词

~~~text C7-03d
你是 NULL SPACE 的美术代理（dot）。任务 C7-03d：把 C7-03c 的 12 条整段栏杆改回原剧院的饰面和栏杆柱比例。所有文档用中文写。只用 Blender，不开 Unity，不碰 git。做完、自检、写好 HANDOFF 以后停止。

==================== 0. 边界 ====================
- 工作目录 ~/Dev/NullSpace（main 工作区，别的会话也在用）。只能写 Tools/Blender/ch7/modules/。
- 规则同前几轮：Documentation/ArtBible/briefs/C7_02_03_MorePieces_prompt.md 的「两批共用的规则」，以及你的 HANDOFF_c7_03.md、HANDOFF_c7_03b.md、HANDOFF_c7_03c.md。
- 只改 SM_C7_BalustradeRun_*（12 条 × LOD0 / LOD1）。文件名、ROOT（世界原点、不旋转、缩放 1）、路径、placements.json 的「栏杆整段」条目和「旧渲染器」列表都不变。其他已交付 FBX 逐个 SHA-256 不变。
- 03c 已经在引擎里通过的部分不要退步：扶手从头到尾一张连续网格、转弯和坡道连续、L 形转角斜接、原有的端头和通行开口保留。

==================== 1. 问题 ====================
lead 在 Unity 里用同一机位对比了替换前后，截图在：
  Screenshots/c7dress/c7m_landing_rail_before.png / _after.png
  Screenshots/c7dress/c7m_foyer_before.png / _after.png
  Screenshots/c7dress/c7m_court_steps_before.png / _after.png
先看这三组图。原剧院的栏杆是“象牙白 / 石膏色宝瓶柱 + 木或金扶手 + 石材端柱”，和周围的象牙白、金色、大理石装修一体。03c 交付的整段换成了深色细木车削柱（Oak / Walnut）、黑铁柱，端柱也变了样，放进场景后很突兀。

==================== 2. 饰面：直接用原剧院的材质 ====================
每个被替换渲染器名的最后一段就是它的饰面，对应原剧院 Unity 材质 Assets/_Project/Art/Chapter7/OperaReference/Materials/M_C7R_<饰面>.mat。整段栏杆的每个部件改用**同名材质槽**，引擎会直接套原剧院的材质：
- 01 大楼梯：扶手 M_C7R_Wood，底座 M_C7R_Ivory，金线 M_C7R_Gold，栏杆柱 M_C7R_Ivory，端柱 M_C7R_StairStone，端柱箍 M_C7R_Brass。
- 02 平台：扶手 M_C7R_LandingGilt，底座和栏杆柱 M_C7R_LandingPlaster，柱座 M_C7R_LandingLimestone，端头 M_C7R_LandingGilt，楼梯口端柱 M_C7R_LandingMarble。
- 08 侧院：扶手 M_C7R_ScenicIron，底座和栏杆柱 M_C7R_Ivory，金线 M_C7R_Gold。
- 原部件里没有的小件（比如你加的端柱顶饰）就并进最接近的那个槽，不要另起 M_C7M_* 槽。
- UV：这些材质用的是原剧院的贴图（T_Opera_*），请对照原剧院 FBX（Assets/_Project/Art/Chapter7/OperaReference/C7_OperaReference.fbx、C7_OperaReference_Landings.fbx）里对应部件的 UV，让纹理密度和方向一致。读原 FBX 只读，不要改它。
- 不需要 AO 以外的新贴图。接触 AO 照旧写顶点色 R。
- 在 Materials.json 里不要为 M_C7R_* 新加条目（另一个会话正在那个文件里加沙龙材质）；改了哪些槽写进 HANDOFF，lead 会接。

==================== 3. 栏杆柱和端柱：贴近原剧院的比例 ====================
- 栏杆柱改回原剧院那种较粗的宝瓶柱：用原部件（*Spindles_*）的剖面、高度、间距和最大直径做参照，可以把车削轮廓做得更精致，但剪影和粗细要和原来一致，不要变成细长的木车削柱。
- 02 平台楼梯口的端柱改回原来的方墩 + 金球顶（原 StairNewel_LandingMarble、MezzBalustradeTerminals 一带），01 大楼梯的端柱和端柱箍也按原部件的形状和尺寸做。
- 扶手截面保持 03c 的连续做法，宽和高按原部件（*Cap_*）。
- LOD0 面数可以比 03c 多，但每条不超过 03c 的 1.5 倍；LOD1 保留宝瓶剪影。

==================== 4. 自检和交付 ====================
- asset QA 错误为 0；FBX 回读（轴向、尺寸、面数、材质槽名必须是上面列的 M_C7R_*、UV2、AO 顶点色）。
- 审图：用 03c 的同一批机位（前厅、平台、侧院台阶，以及每条的起点 / 终点 / 转弯近景）出 before（= 03c 交付的版本）和 after，文件名带 _03d，放 modules/review/。再各出一张“原剧院栏杆”参照（不放整段、只显示原部件），三张并排看饰面和柱子粗细是否一致。
- 审图时 M_C7R_* 槽要用原剧院的贴图和颜色（OperaReference 的 Blender 源或 FBX 里带的材质），不要用你自己的木头 / 石头图集，否则看不出差别。
- 写 Tools/Blender/ch7/modules/HANDOFF_c7_03d.md：每条整段改了哪些槽、栏杆柱和端柱的尺寸与原部件的对照表、LOD0 / LOD1 面数、配图链接。
- 写完停止。不运行 git，不打开 Unity。
~~~
