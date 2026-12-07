# 美术任务 C7-03c：引擎内复查后的三处修改（给 dot，2026-12-07）

C7-02、C7-03、C7-03b 已经接进 Unity（提交 `7a5a85d6`，`Editor/C7OperaDressing.cs` 按 `Tools/Blender/ch7/sync_dressing.py` 生成的表摆放）。lead 在引擎里按 dot 的审图机位截了图，下面三处要改。

| 件 | 引擎里看到的问题 |
|---|---|
| 池座椅 | 从观众席后方看（玩家进场的方向），整片是木头背壳，红绒只在正面。观众厅还是偏棕偏暗 |
| 挂衣 | 下摆边缘有一圈发蓝发白的锯齿，像里衬或背面露出来 |
| 栏杆 | 直段按 `placements.json` 缩放拼起来，接缝处有楔形缺口，扶手不连续；dot 审图时是逐段弯过去贴合的，交付的只是直段 |

包厢栏板这一轮**不做**：歌剧院底图那条线正在重做包厢正面（`ContinuousBoxFascia` 已经拆成 `BoxFasciaDress / BoxFasciaUpper / BoxParapet*`），等它落地再对。

```bash
cd ~/Dev/NullSpace
codex exec -m gpt-6.2-sol -c model_reasoning_effort=high --dangerously-bypass-approvals-and-sandbox \
  "$(sed -n '/^~~~text C7-03c$/,/^~~~$/p' Documentation/ArtBible/briefs/C7_03c_Fixes_prompt.md | sed '1d;$d')" </dev/null > Logs/codex-c7-03c.log 2>&1
```

## 提示词

~~~text C7-03c
你是 NULL SPACE 的美术代理（dot）。任务 C7-03c：按 lead 在 Unity 里的复查，改三处。所有文档用中文写。只用 Blender，不开 Unity，不碰 git。做完、自检、写好 HANDOFF 以后停止。

==================== 0. 边界 ====================
- 工作目录 ~/Dev/NullSpace（main 工作区，别的会话也在用）。只能写 Tools/Blender/ch7/modules/。
- 规则同前几轮：读 Documentation/ArtBible/briefs/C7_02_03_MorePieces_prompt.md 的「两批共用的规则」，以及你自己的 HANDOFF_c7_03.md、HANDOFF_c7_03b.md。
- 你的模型现在已经在引擎里：Tools/Blender/ch7/sync_dressing.py 把 modules/export/*.fbx、Textures/*.png、placements.json、Materials.json 同步进 Unity。所以：
  - 已有 FBX 的文件名、ROOT 轴心、活动子物体名（Seat_1_Pivot 等）、材质槽名不要变；
  - placements.json 只能增加字段或新增条目，已有字段的含义不要变；
  - 新文件、新字段都写进 HANDOFF，lead 会改同步脚本。
- Unity 里的材质：SHD_C7_Prop（URP Lit），反照率 = BaseColor 贴图 × 颜色，粗糙度 = 单独贴图，接触阴影 = 顶点色 R。没有 Sheen、没有透明、没有背面双面。你在 Blender 里用 Sheen 做出的起绒，在引擎里看不到，要靠贴图本身的明暗表达。审图请在这个前提下判断。

==================== 1. 池座椅：背壳包红绒 ====================
SM_C7_StallSeat / SM_C7_StallSeat_Double（LOD0 / LOD1）。
- 椅背外侧（观众从后面看到的那一面）改成红绒软包，用 T_C7M_StallVelvet。木头只留一圈 2–3 cm 的胡桃木包边和扶手；铸铁侧板不变。
- 铜牌保留在椅背外侧上沿，钉在红绒上。
- 红绒的起绒感直接做进 BaseColor 贴图（纤维方向的亮暗、接缝和扣压处变暗），不要依赖 Sheen。
- 面数上限不变（单座 1200、双座 1200），翻座 Seat_1_Pivot 不变。
- 审图：c7m_stalls 机位（从后方看）重出 after，再加一张从舞台方向回看观众厅的远景。成片看上去要是"满场红绒座椅"，不是棕色木椅。

==================== 2. 挂衣：下摆锯齿 ====================
SM_C7_HangingCoat_*（6 个变体 + 3 个不带后缀的 A 副本，LOD0 / LOD1）。
- 在 Unity 里，每件下摆边缘都有一圈发蓝发白的锯齿边。可能的原因：下摆里衬或背面的 UV 落在图集的浅色区；锯齿形的下摆轮廓；AO 顶点色在下摆边缘接近 1。逐一查清，在 HANDOFF 里写明是哪一个。
- 要求：下摆是一条连续、柔和的边（可以有起伏，不要锯齿）；里衬用深色（比面料暗），背面不能露浅色；下摆内侧的 AO 要压暗。
- 文件名、Fabric 槽、placements.json 里的变体和颜色都不变。
- 审图：c7m_cloak 机位，按 placements.json 的 sRGB 把颜色乘到 Fabric 上再渲染（引擎里就是这样上色的），下摆近景单独出一张。

==================== 3. 栏杆：整段导出贴合好的栏杆 ====================
现在的 Balustrade_* 是 1 m 直段，靠 placements.json 的位置、朝向和缩放拼接。引擎里拼出来接缝有楔形缺口，扶手断开。你审图时是逐段弯曲贴合的，这一步要变成交付物。
- 按原栏杆的路径，每一段完整栏杆导出一个 FBX，网格已经按曲线、坡度和端点切向贴合好，扶手连续不断：
  - 01 区：大楼梯两侧（原 GrandStair-1*、GrandStair1*）；
  - 02 区：东西两侧平台的外栏和内栏（原 MezzBalustrade*、MezzInner*；注意这些部件在 C7_OperaReference_Landings.fbx 里，名字是 SM_02_LandingEast_<部件>_<材质> 或 SM_02_LandingWest_…）；
  - 08 区：侧院的 StreetSideBalustrade*；
  - 端柱（Newel）和转角可以并进所在那一段。
- 命名：SM_C7_BalustradeRun_<区>_<名字>_LOD0 / _LOD1.fbx，放 modules/export/。坐标直接用歌剧院 Blender 世界坐标（ROOT 在世界原点、不旋转、不缩放），这样引擎里不用再摆。
- 每段的 LOD0 面数写进面数表；LOD1 去掉栏杆柱的车削细节，保留剪影。
- 在 placements.json 新增一个顶层字段「栏杆整段」：列出每个文件、它替换的原部件（区 + 部件名，按原场景的真实渲染器名写，平台那几段要带 LandingEast / LandingWest）。原来的 Balustrade_* 直段条目保留不动，lead 改用整段后会忽略它们。
- 碰撞照旧只写提案；栏杆的防跌落碰撞以原场景为准，不要改原场景。
- 审图：c7m_foyer 机位，加一张平台层沿栏杆看的机位，再加一张侧院台阶。每段的起点、终点、转弯处各出一张近景，确认没有缝、没有重叠、扶手连续。

==================== 4. 自检和交付 ====================
- asset QA 错误为 0；FBX 回读（尺寸、轴向、材质槽、UV2、AO 顶点色）；改动件 before / after 成对出图，文件名带 _03c，放 modules/review/。
- 清单之外的已交付 FBX 逐个核对 SHA-256，不能有变化。
- 写 Tools/Blender/ch7/modules/HANDOFF_c7_03c.md：三节逐条写改了什么、配图、面数；第 2 节写明锯齿的原因；第 3 节列出每个整段 FBX 和它替换的原部件；有没有改名或新增字段。
- 写完停止。不运行 git，不打开 Unity。
~~~
